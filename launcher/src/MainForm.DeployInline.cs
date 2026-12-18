// MainForm.DeployInline.cs - 三个部署按钮的窄按钮 + 右侧进度条
//
// 立即部署 / 重新部署 / 部署mod 三条，按钮缩窄，右侧各放一条进度条。
// 部署走后台线程，进度条实时更新。

using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ProgressBar _barDeployState, _barRedeploy, _barDeployAllMods, _barCleanAppData;

        /// <summary>给某个部署按钮配一条右侧进度条。</summary>
        ProgressBar AddInlineBar(Control card, Button button)
        {
            var bar = new ProgressBar();
            bar.Style = ProgressBarStyle.Continuous;
            bar.Location = new Point(button.Right + 8, button.Top + 5);
            bar.Size = new Size(Math.Max(80, card.Width - button.Right - 40), 16);
            bar.Visible = false;
            card.Controls.Add(bar);
            return bar;
        }


        /// <summary>三个按钮排布，每个按钮右侧预留一条进度条。</summary>
        void LayoutDeployButtons(Control card, Button a, Button b, Button c)
        {
            int btnW = Math.Max(120, (int)(card.Width * 0.20));
            int cellW = (card.Width - 40) / 2;
            int barW = Math.Max(60, cellW - btnW - 8);

            Button[] buttons = new Button[] { a, b, c };
            ProgressBar[] bars = new ProgressBar[3];

            for (int i = 0; i < buttons.Length; i++)
            {
                var btn = buttons[i];
                if (btn == null) continue;

                int col = i % 2;
                int row = i / 2;
                int x = 16 + col * (cellW + 8);
                int y = 108 + row * 40;

                btn.Location = new Point(x, y);
                btn.Size = new Size(btnW, 26);
                btn.AutoEllipsis = true;

                var bar = new ProgressBar();
                bar.Style = ProgressBarStyle.Continuous;
                bar.Location = new Point(x + btnW + 8, y + 5);
                bar.Size = new Size(barW, 16);
                bar.Visible = false;
                card.Controls.Add(bar);
                bars[i] = bar;
            }

            _barDeployState = bars[0];
            _barRedeploy = bars[1];
            _barCleanAppData = bars[2];
        }

        /// <summary>三个按钮都改成窄的，并配进度条。</summary>
        void NarrowDeployButtons(Control card, Button state, Button redeploy, Button allMods)
        {
            const int narrow = 240;

            if (state != null)
            {
                state.Size = new Size(narrow, 26);
                _barDeployState = AddInlineBar(card, state);
            }
            if (redeploy != null)
            {
                redeploy.Size = new Size(narrow, 26);
                _barRedeploy = AddInlineBar(card, redeploy);
            }
            if (allMods != null)
            {
                allMods.Size = new Size(narrow, 26);
                _barDeployAllMods = AddInlineBar(card, allMods);
            }
        }

        /// <summary>用某条进度条后台跑一次部署。</summary>
        void DeployWithBar(ProgressBar bar, Action<DeployResult> onDone)
        {
            DeployWithBar(bar, onDone, false);
        }

        void DeployWithBar(ProgressBar bar, Action<DeployResult> onDone, bool wipe)
        {
            if (bar == null) { if (onDone != null) onDone(new DeployResult()); return; }

            bar.Value = 0;
            bar.Visible = true;
            _statusLabel.Text = _lang.T("deploy.progress.start");

            var ui = SynchronizationContext.Current;
            string root = _game != null ? _game.Root : null;
            var result = new DeployResult();

            Task.Run(delegate
            {
                try
                {
                    Action<int, int, string> cb = delegate(int done, int total, string rel)
                    {
                        if (ui == null || total <= 0) return;
                        int pct = (int)(done * 100L / total);
                        if (pct > 100) pct = 100;
                        ui.Post(delegate
                        {
                            try
                            {
                                bar.Value = pct;
                                _statusLabel.Text = string.Format("{0}  {1}/{2}", rel, done, total);
                            }
                            catch { }
                        }, null);
                    };

                    result = wipe ? Deployer.Redeploy(root, cb) : Deployer.Deploy(root, cb);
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
                        try { bar.Visible = false; } catch { }
                        if (onDone != null) onDone(result);
                    }, null);
                }
            });
        }
        /// <summary>部署结束后的统一收尾。</summary>
        void RemoveObsoleteBundledMods()
        {
            try
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return;
                string dir = Path.Combine(Path.Combine(root, "mods"), "2.3.1.2");
                if (!Directory.Exists(dir)) return;
                string[] old = {
                    "功能_战斗补给_1.0.0.wotmod",
                    "功能_战斗补给_1.1.0.wotmod",
                    "功能_修理急救_1.1.1.wotmod",
                    "功能_行驶里程_1.5.1.wotmod",
                    "功能_行驶里程_1.5.2.wotmod",
                    "功能_视野外显示_1.0.0.wotmod",
                    "修复_11级战绩追踪器_1.0.0.wotmod",
                    "修复_11级战绩追踪器_1.0.1.wotmod",
                    "功能_狗牌系统_2.1.13.wotmod",
                    "功能_狗牌素材包_1.5.2.wotmod",
                    "功能_商城购车到账_1.1.0.wotmod",
                    "修复_屏蔽崩溃车辆_1.0.0.wotmod",
                    "修复_屏蔽崩溃车辆_1.0.1.wotmod",
                    "星火_修复_屏蔽崩溃车辆_1.0.0.wotmod",
                    "加强_欧服巨响车辆图标_修正等级显示.wotmod",
                    "星火_加强_欧服巨响车辆图标_修正等级显示.wotmod",
                    "星火_cdy_oh2_bill.wotmod",
                    "星火_cdy_oh2_collection.wotmod",
                    "星火_cdy_oh2_crewrec.wotmod",
                    "星火_cdy_oh2_dogtag.wotmod",
                    "星火_cdy_oh2_medalfix.wotmod",
                    "星火_cdy_oh2_medalpack.wotmod",
                    "星火_cdy_oh2_pm3fix.wotmod",
                    "星火_cdy_oh2_postmortem_ui.wotmod",
                    "星火_cdy_oh2_prestigefix.wotmod",
                    "星火_cdy_oh2_sessionstats.wotmod",
                    "星火_cdy_oh2_src_assets.wotmod"
                };
                foreach (string name in old)
                {
                    string path = Path.Combine(dir, name);
                    if (File.Exists(path)) File.Delete(path);
                }
            }
            catch { }
        }

        void AfterDeploy(DeployResult result)
        {
            if (result == null) return;
            RemoveObsoleteBundledMods();
            if (result.Errors.Count > 0 || result.Message.Length > 0)
            {
                string detail = result.Message;
                if (result.Errors.Count > 0)
                    detail += (detail.Length > 0 ? "\r\n" : "") + string.Join("\r\n", result.Errors.ToArray());
                LogLine("! 部署失败：" + detail.Replace("\r\n", " | "));
                MessageBox.Show(this, _lang.T("status.deployFailed", detail), _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                _statusLabel.Text = _lang.T("status.deployDone", result.Copied + result.Overwritten);
                LogLine("部署完成：新增 " + result.Copied + " 个，覆盖 " + result.Overwritten + " 个");

                if (result.Missing > 0)
                {
                    string sample = string.Join("\r\n", result.MissingSample.ToArray());
                    LogLine("! 部署不完整，缺 " + result.Missing + " 个文件，例如：" + sample.Replace("\r\n", " | "));
                    MessageBox.Show(this, _lang.T("status.deployMissing", result.Missing, sample),
                        _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            if (_game != null && _game.IsUsable) SetGame(_game.Root);
        }
    }
}
