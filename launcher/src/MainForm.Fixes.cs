// MainForm.Fixes.cs - 「已修复的清单」页
//
// 内容不放代码里：读 exe 同级的「修复清单.txt」。
// 想加/改条目直接改那个文本文件，重新打开页面即可（点「重新读取」也行）。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        TextBox _txtFixes;
        Label _lblFixesPath;

        Panel BuildFixesPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.fixes", 0, 0, width, 860);

            _lblFixesPath = AddRawLabel(card, "", 20, 46, width - 140, Color.Gray, null);
            _lblFixesPath.AutoSize = false;
            _lblFixesPath.Height = 18;

            var btnReload = new Button();
            btnReload.Location = new Point(width - 130, 42);
            btnReload.Size = new Size(110, 28);
            btnReload.Text = _lang.T("fixes.reload");
            btnReload.Click += delegate { LoadFixList(); };
            card.Controls.Add(btnReload);

            _txtFixes = new TextBox();
            _txtFixes.Location = new Point(20, 74);
            _txtFixes.Size = new Size(width - 40, 760);
            _txtFixes.Multiline = true;
            _txtFixes.ReadOnly = true;
            _txtFixes.ScrollBars = ScrollBars.Vertical;
            _txtFixes.WordWrap = true;
            _txtFixes.BackColor = Color.White;
            _txtFixes.BorderStyle = BorderStyle.None;
            _txtFixes.Font = new Font("微软雅黑", 9f, FontStyle.Regular);
            _txtFixes.Text = _lang.T("fixes.loading");
            card.Controls.Add(_txtFixes);

            LoadFixList();
            return page;
        }

        void LoadFixList()
        {
            if (_txtFixes == null) return;

            string path = FindFixListFile();
            if (path == null)
            {
                _txtFixes.Text = _lang.T("fixes.missing");
                if (_lblFixesPath != null)
                    _lblFixesPath.Text = _lang.T("fixes.pathHint");
                return;
            }

            try
            {
                string text = File.ReadAllText(path, Encoding.UTF8);
                // TextBox 只认 CRLF，文件里若是 LF 会挤成一大段
                text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                _txtFixes.Text = text;
            }
            catch (Exception ex)
            {
                _txtFixes.Text = _lang.T("fixes.readError") + " " + ex.Message;
                return;
            }

            if (_lblFixesPath != null)
                _lblFixesPath.Text = _lang.T("fixes.source") + " " + path;
        }

        static string FindFixListFile()
        {
            string[] names = new string[]
            {
                "修复清单.txt",
                "FixList.txt",
                "已修复的清单.txt"
            };

            string[] dirs = new string[]
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang")
            };

            foreach (string dir in dirs)
            {
                foreach (string name in names)
                {
                    try
                    {
                        string p = Path.Combine(dir, name);
                        if (File.Exists(p)) return p;
                    }
                    catch { }
                }
            }
            return null;
        }
    }
}
