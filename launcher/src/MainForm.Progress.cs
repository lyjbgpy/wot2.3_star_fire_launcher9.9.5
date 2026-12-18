// MainForm.Progress.cs - 部署进度条与后台部署
//
// 部署要复制几千个文件，同步做会让窗口卡死（Windows 认为无响应）。
// 这里改成后台线程 + 进度条，界面始终能响应。

using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ProgressBar _deployBar;
        Label _deployLabel;

        /// <summary>在主窗口底部创建进度条（初始隐藏）。</summary>
        void CreateDeployProgress()
        {
            if (_deployBar != null) return;

            _deployBar = new ProgressBar();
            _deployBar.Size = new Size(320, 16);
            _deployBar.Style = ProgressBarStyle.Continuous;
            _deployBar.Visible = false;
            _deployBar.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _deployBar.Location = new Point(14, ClientSize.Height - 78);
            Controls.Add(_deployBar);

            _deployLabel = new Label();
            _deployLabel.AutoSize = false;
            _deployLabel.Size = new Size(420, 18);
            _deployLabel.Visible = false;
            _deployLabel.Font = new Font(Font.FontFamily, 8.25f, FontStyle.Regular);
            _deployLabel.ForeColor = Color.FromArgb(60, 64, 70);
            _deployLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _deployLabel.Location = new Point(340, ClientSize.Height - 77);
            Controls.Add(_deployLabel);
        }

        /// <summary>后台部署：进度回主线程，完成后回调。</summary>
        void DeployAsync(Action<DeployResult> onDone)
        {
            CreateDeployProgress();

            var result = new DeployResult();
            string root = _game != null ? _game.Root : null;

            _deployBar.Value = 0;
            _deployBar.Visible = true;
            _deployLabel.Text = _lang.T("deploy.progress.start");
            _deployLabel.Visible = true;
            _statusLabel.Text = _lang.T("deploy.progress.running");

            var ui = SynchronizationContext.Current;

            Task.Run(delegate
            {
                try
                {
                    result = Deployer.Deploy(root, delegate(int done, int total, string rel)
                    {
                        if (ui == null || total <= 0) return;
                        int pct = (int)(done * 100L / total);
                        if (pct > 100) pct = 100;
                        ui.Post(delegate
                        {
                            try
                            {
                                _deployBar.Value = pct;
                                _deployLabel.Text = string.Format("{0}  {1}/{2}", rel, done, total);
                            }
                            catch { }
                        }, null);
                    });
                    // 部署会把 payload\mods\configs\oh2_chat_lines.txt 拷进去；
                    // 再用启动器里当前编辑的版本覆盖一次，保证玩家改过的词条生效。
                    try { SyncChatLinesToGame(); } catch { }
                }
                catch (Exception ex)
                {
                    result.Message = ex.Message;
                }

                if (ui != null)
                {
                    ui.Post(delegate
                    {
                        try
                        {
                            _deployBar.Visible = false;
                            _deployLabel.Visible = false;
                        }
                        catch { }
                        if (onDone != null) onDone(result);
                    }, null);
                }
            });
        }
    }
}
