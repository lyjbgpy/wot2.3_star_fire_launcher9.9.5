// MainForm.Thanks.cs - 「致谢名单」页
//
// 内容读 exe 同级的「致谢名单.txt」，不写死在代码里。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        TextBox _txtThanks;
        Label _lblThanksPath;

        Panel BuildThanksPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.thanks", 0, 0, width, 860);

            _lblThanksPath = AddRawLabel(card, "", 20, 46, width - 140, Color.Gray, null);
            _lblThanksPath.AutoSize = false;
            _lblThanksPath.Height = 18;

            var btnReload = new Button();
            btnReload.Location = new Point(width - 130, 42);
            btnReload.Size = new Size(110, 28);
            btnReload.Text = _lang.T("fixes.reload");
            btnReload.Click += delegate { LoadThanksList(); };
            card.Controls.Add(btnReload);

            _txtThanks = new TextBox();
            _txtThanks.Location = new Point(20, 74);
            _txtThanks.Size = new Size(width - 40, 760);
            _txtThanks.Multiline = true;
            _txtThanks.ReadOnly = true;
            _txtThanks.ScrollBars = ScrollBars.Vertical;
            _txtThanks.WordWrap = true;
            _txtThanks.BackColor = Color.White;
            _txtThanks.BorderStyle = BorderStyle.None;
            _txtThanks.Font = new Font("微软雅黑", 9f, FontStyle.Regular);
            _txtThanks.Text = _lang.T("fixes.loading");
            card.Controls.Add(_txtThanks);

            LoadThanksList();
            return page;
        }

        void LoadThanksList()
        {
            if (_txtThanks == null) return;

            string path = FindThanksFile();
            if (path == null)
            {
                _txtThanks.Text = _lang.T("thanks.missing");
                if (_lblThanksPath != null)
                    _lblThanksPath.Text = _lang.T("thanks.pathHint");
                return;
            }

            try
            {
                string text = File.ReadAllText(path, Encoding.UTF8);
                text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                _txtThanks.Text = text;
            }
            catch (Exception ex)
            {
                _txtThanks.Text = _lang.T("fixes.readError") + " " + ex.Message;
                return;
            }

            if (_lblThanksPath != null)
                _lblThanksPath.Text = _lang.T("fixes.source") + " " + path;
        }

        static string FindThanksFile()
        {
            string[] names = new string[]
            {
                "致谢名单.txt",
                "Thanks.txt",
                "Credits.txt"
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
