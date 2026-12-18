// MainForm.About.cs - 说明页（读取 exe 旁边的 说明.txt）
//
// 说明文字不写死在程序里了，改成读外部的 说明.txt：
//   文件存在 → 显示文件内容
//   文件不存在 → 显示内置的一小段兜底文字
// 这样改说明不用重新编译。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        TextBox _txtAbout;

        string AboutTextPath
        {
            get
            {
                string dir = AppDir;
                return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "说明.txt");
            }
        }

        Panel BuildAboutPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(780, 860);
            int width = 780;

            var card = AddCard(page, "group.about", 0, 0, width, 864);

            var title = new Label();
            title.Location = new Point(20, 44);
            title.Size = new Size(width - 40, 34);
            title.Font = new Font(Font.FontFamily, 16f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(30, 36, 46);
            title.Text = _lang.T("app.title");
            card.Controls.Add(title);

            var version = new Label();
            version.Location = new Point(22, 80);
            version.Size = new Size(width - 44, 20);
            version.ForeColor = Color.Gray;
            version.Text = _lang.T("about.version") + "   ·   OFFHANGAR2 11.4   ·   WOT 2.3.1.2";
            card.Controls.Add(version);

            var author = new Label();
            author.Location = new Point(22, 100);
            author.Size = new Size(width - 44, 20);
            author.ForeColor = Color.FromArgb(90, 90, 96);
            author.Text = _lang.T("about.author");
            card.Controls.Add(author);

            var line = new Label();
            line.Location = new Point(22, 126);
            line.Size = new Size(width - 44, 1);
            line.BorderStyle = BorderStyle.Fixed3D;
            card.Controls.Add(line);

            _txtAbout = new TextBox();
            _txtAbout.Location = new Point(22, 136);
            _txtAbout.Size = new Size(width - 44, 712);
            _txtAbout.Multiline = true;
            _txtAbout.ReadOnly = true;
            // 滚动条只留外层页面那一条：文本框高度按内容自适应，自己不再滚
            _txtAbout.ScrollBars = ScrollBars.None;
            _txtAbout.WordWrap = true;
            _txtAbout.BackColor = Color.White;
            _txtAbout.BorderStyle = BorderStyle.None;
            _txtAbout.TabStop = false;      // 不用 Tab 焦点，避免进入页面时整段文字被全选变蓝
            _txtAbout.Font = new Font(Font.FontFamily, 9f, FontStyle.Regular);

            // 鼠标滚轮转发给外层页面：文本框自己不吃滚轮，否则在说明上滚不动
            MouseEventHandler aboutWheel = delegate(object sender, MouseEventArgs e)
            {
                try
                {
                    int cur = -page.AutoScrollPosition.Y;
                    int next = cur - e.Delta / 2;
                    if (next < 0) next = 0;
                    page.AutoScrollPosition = new Point(0, next);
                }
                catch { }
            };
            _txtAbout.MouseWheel += aboutWheel;
            card.MouseWheel += aboutWheel;
            page.MouseWheel += aboutWheel;
            _txtAbout.ForeColor = Color.FromArgb(45, 50, 58);
            card.Controls.Add(_txtAbout);

            LoadAboutText();
            _txtAbout.Select(0, 0);         // 光标归零，别整段选中
            FitAboutBox(page, card, width);
            return page;
        }

        /// <summary>按文字实际高度把文本框和卡片撑开，避免出现第二条滚动条。</summary>
        void FitAboutBox(Panel page, Panel card, int width)
        {
            if (_txtAbout == null || card == null) return;
            int textWidth = width - 44;
            Size measured = TextRenderer.MeasureText(
                _txtAbout.Text, _txtAbout.Font,
                new Size(textWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int boxHeight = Math.Max(240, measured.Height + 16);
            _txtAbout.Width = textWidth;
            _txtAbout.Height = boxHeight;
            card.Height = _txtAbout.Top + boxHeight + 24;
            if (page != null)
                page.AutoScrollMinSize = new Size(width, card.Height + 20);
        }

        void LoadAboutText()
        {
            if (_txtAbout == null) return;
            try
            {
                string path = AboutTextPath;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    _txtAbout.Text = StripAboutHeader(File.ReadAllText(path, Encoding.UTF8));
                    return;
                }
            }
            catch { }
            // 兜底：文件不在或读不出来
            _txtAbout.Text = _lang.T("about.version") + "\r\n\r\n"
                + _lang.T("about.based") + "\r\n\r\n"
                + _lang.T("about.highlights") + "\r\n\r\n"
                + _lang.T("about.fallbackHint");
        }

        /// <summary>
        /// 掐掉说明.txt 开头的标题区（分隔线 + 标题 + 作者），
        /// 上面页面本身已经有标题和版本了，留着会重复。
        /// </summary>
        static string StripAboutHeader(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;

            string[] lines = raw.Replace("\r\n", "\n").Split('\n');
            int start = 0;

            // 找到「作者：」那一行
            for (int i = 0; i < lines.Length && i < 12; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("作者") || t.StartsWith("By ") || t.StartsWith("by "))
                {
                    start = i + 1;      // 从「作者」下一行开始，跳过它本身
                    break;
                }
            }

            // 再往下跳过剩余的分隔线和空行
            while (start < lines.Length)
            {
                string t = lines[start].Trim();
                if (t.Length == 0 || t.StartsWith("═") || t.StartsWith("=") || t.StartsWith("─"))
                {
                    start++;
                    continue;
                }
                break;
            }

            if (start >= lines.Length) return raw;   // 兜底：别把整页清空
            return string.Join("\r\n", lines, start, lines.Length - start).TrimStart();
        }
    }
}
