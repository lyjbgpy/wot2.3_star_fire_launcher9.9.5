// MainForm.Log.cs - 内嵌运行日志
//
// 底部按钮栏上面一条可折叠的日志带，记录关键操作：
// 部署、应用配置、切换方案、写存档、启动游戏、以及捕获到的异常。
// 出问题时不用去翻 offhangar2.log，这里先看一眼。

using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        Panel _logPanel;
        TextBox _logBox;
        Button _btnLogToggle;
        Label _barNote;

        const int LogPanelHeight = 150;
        const int LogMaxLines = 400;

        bool _logVisible;

        void InitLogPanel()
        {
            _logPanel = new Panel();
            _logPanel.Dock = DockStyle.Bottom;
            _logPanel.Height = 0;
            _logPanel.Visible = false;
            _logPanel.BackColor = Color.FromArgb(24, 27, 33);
            _logPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(70, 76, 86)))
                    e.Graphics.DrawLine(pen, 0, 0, _logPanel.Width, 0);
            };

            _logBox = new TextBox();
            _logBox.Dock = DockStyle.Fill;
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.WordWrap = false;
            _logBox.BorderStyle = BorderStyle.None;
            _logBox.BackColor = Color.FromArgb(24, 27, 33);
            _logBox.ForeColor = Color.FromArgb(198, 206, 218);
            _logBox.Font = new Font("Consolas", 8.5f, FontStyle.Regular);
            _logBox.TabStop = false;
            _logPanel.Controls.Add(_logBox);

            // 先加 Fill 再加按钮，按钮才会画在日志上面
            var btnClear = new Button();
            btnClear.Text = "清空";
            btnClear.Size = new Size(56, 22);
            btnClear.FlatStyle = FlatStyle.Flat;
            btnClear.ForeColor = Color.FromArgb(198, 206, 218);
            btnClear.BackColor = Color.FromArgb(40, 45, 54);
            btnClear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClear.Location = new Point(_logPanel.Width - 64, 6);
            btnClear.Click += delegate { ClearLog(); };
            _logPanel.Controls.Add(btnClear);

            _btnReport = new Button();
            _btnReport.Text = "汇报错误";
            _btnReport.Size = new Size(80, 22);
            _btnReport.FlatStyle = FlatStyle.Flat;
            _btnReport.ForeColor = Color.FromArgb(255, 214, 140);
            _btnReport.BackColor = Color.FromArgb(40, 45, 54);
            _btnReport.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnReport.Location = new Point(_logPanel.Width - 150, 6);
            _btnReport.Click += delegate { OnReportError(); };
            _logPanel.Controls.Add(_btnReport);

            var btnCrashFolder = new Button();
            btnCrashFolder.Text = "崩溃报告";
            btnCrashFolder.Size = new Size(80, 22);
            btnCrashFolder.FlatStyle = FlatStyle.Flat;
            btnCrashFolder.ForeColor = Color.FromArgb(200, 210, 225);
            btnCrashFolder.BackColor = Color.FromArgb(40, 45, 54);
            btnCrashFolder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCrashFolder.Location = new Point(_logPanel.Width - 240, 6);
            btnCrashFolder.Click += delegate { OpenCrashFolder(); };
            _logPanel.Controls.Add(btnCrashFolder);
            _logPanel.Resize += delegate
            {
                btnClear.Location = new Point(_logPanel.Width - 64, 6);
                if (_btnReport != null) _btnReport.Location = new Point(_logPanel.Width - 150, 6);
            };

            LogLine("启动器已启动");
        }

        /// <summary>写一行日志。带时分秒前缀。</summary>
        void LogLine(string message)
        {
            if (_logBox == null) return;
            try
            {
                string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + (message ?? "");
                if (_logBox.Lines.Length >= LogMaxLines)
                {
                    // 太多了，砍掉前半段，免得越滚越慢
                    var keep = new StringBuilder();
                    string[] lines = _logBox.Lines;
                    int start = lines.Length - LogMaxLines / 2;
                    for (int i = start; i < lines.Length; i++)
                        keep.AppendLine(lines[i]);
                    _logBox.Text = keep.ToString();
                }
                _logBox.AppendText(line + "\r\n");
            }
            catch { }
        }

        /// <summary>记一条错误，并把日志区展开。</summary>
        void LogError(string where, Exception ex)
        {
            string msg = ex == null ? "未知错误" : ex.Message;
            LogLine("! " + where + " 失败：" + msg);
            ShowLog(true);
        }

        void ClearLog()
        {
            if (_logBox != null) _logBox.Text = "";
        }

        void ShowLog(bool visible)
        {
            if (_logPanel == null) return;
            _logVisible = visible;
            _logPanel.Visible = visible;
            _logPanel.Height = visible ? LogPanelHeight : 0;
            if (_btnLogToggle != null)
                _btnLogToggle.Text = _lang.T(visible ? "log.hide" : "log.show");
        }

        void ToggleLog()
        {
            ShowLog(!_logVisible);
        }

        void OpenCrashFolder()
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "崩溃报告");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

    }
}
