// MainForm.Toast.cs - 右下角气泡提示
//
// 5 秒自动消失，鼠标点一下也消失。不抢焦点，不挡操作。
// 「成员来信」和「离线金币」都用它。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        static readonly List<ToastForm> _openToasts = new List<ToastForm>();

        void ToastSaved(string what)
        {
            ShowToast("保存成功", what + "已保存。", Color.FromArgb(70, 160, 90), 2);
        }

        /// <summary>在右下角弹一个气泡，10 秒后自动关闭，点击立即关闭。</summary>
        void ShowToast(string title, string body, Color accent, int seconds = 10)
        {
            var toast = new ToastForm(title, body, accent, seconds);
            toast.FormClosed += delegate
            {
                _openToasts.Remove(toast);
                RelayoutToasts();
            };
            _openToasts.Add(toast);
            RelayoutToasts();
            toast.ShowToastForm();
        }

        static void RelayoutToasts()
        {
            // 最新的放最下面，旧的依次往上；下面的关掉后，上面的自动落下来
            int offset = 0;
            for (int i = _openToasts.Count - 1; i >= 0; i--)
            {
                var t = _openToasts[i];
                if (t == null || t.IsDisposed) continue;
                t.PlaceAt(offset);
                offset += t.Height + 8;
            }
        }
    }

    /// <summary>无边框、不抢焦点的气泡窗口，右下方从下往上叠。</summary>
    class ToastForm : Form
    {
        readonly int _seconds;
        readonly Timer _timer;
        readonly int _jitter;
        static readonly Random _toastRnd = new Random();

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW，不显示在 Alt+Tab
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }

        public ToastForm(string title, string body, Color accent, int seconds = 10)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(255, 252, 240);
            Width = 380;
            _jitter = _toastRnd.Next(-45, 46);
            _seconds = Math.Max(1, seconds);

            var root = new Panel();
            root.Dock = DockStyle.Fill;
            root.BackColor = BackColor;
            root.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(accent, 2))
                    e.Graphics.DrawRectangle(pen, 1, 1, root.Width - 3, root.Height - 3);
            };
            root.Padding = new Padding(14, 10, 14, 10);
            root.Cursor = Cursors.Hand;
            Controls.Add(root);

            var titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.Font = new Font("微软雅黑", 10.5f, FontStyle.Bold);
            titleLabel.ForeColor = Color.FromArgb(90, 70, 40);
            titleLabel.AutoSize = false;
            titleLabel.Dock = DockStyle.Top;
            titleLabel.Height = 24;
            titleLabel.Cursor = Cursors.Hand;
            root.Controls.Add(titleLabel);

            var bodyLabel = new Label();
            bodyLabel.Text = body;
            bodyLabel.Font = new Font("微软雅黑", 9.25f, FontStyle.Regular);
            bodyLabel.ForeColor = Color.FromArgb(70, 60, 45);
            bodyLabel.AutoSize = true;
            bodyLabel.MaximumSize = new Size(Width - 28, 0);
            bodyLabel.Dock = DockStyle.Top;   // 放在标题下面
            bodyLabel.Padding = new Padding(0, 2, 0, 0);
            bodyLabel.Cursor = Cursors.Hand;
            root.Controls.Add(bodyLabel);
            bodyLabel.BringToFront();

            Height = Math.Max(80, 40 + bodyLabel.PreferredHeight + 20);

            root.Click += delegate { Close(); };
            titleLabel.Click += delegate { Close(); };
            bodyLabel.Click += delegate { Close(); };
            Click += delegate { Close(); };

            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);

            _timer = new Timer();
            _timer.Interval = _seconds * 1000;
            _timer.Tick += delegate { _timer.Stop(); Close(); };
            FormClosing += delegate { _timer.Stop(); _timer.Dispose(); };
        }

        public void PlaceAt(int offset)
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            int y = area.Bottom - Height - 24 - offset;
            int x = area.Right - Width - 24 + _jitter;
            if (x < 0) x = 0;
            Location = new Point(x, y);
        }

        public void ShowToastForm()
        {
            Show();
            _timer.Start();
        }
    }
}
