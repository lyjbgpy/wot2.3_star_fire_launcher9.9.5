// MainForm.DeployAll.cs - 一键部署 mod 仓库
//
// 遍历仓库里所有 mod，跳过已部署的，把剩下的装进 <游戏>\mods\2.3.1.2。
// 单个部署时的弹窗全部静音，最后一次性汇总。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {

        /// <summary>准星包单独放，自动部署时跳过（手动装）。</summary>
        static bool IsCrosshairMod(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return n.Contains("准星") || n.Contains("crosshair") || n.Contains("reticle");
        }

        void DeployAllMods()
        {
            if (_game == null || !_game.IsUsable)
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<RepoMod> mods;
            try { mods = ScanModRepo(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (mods.Count == 0)
            {
                MessageBox.Show(this, _lang.T("modrepo.noSource"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var pending = new List<RepoMod>();
            foreach (var m in mods)
            {
                if (m.Deployed) continue;
                if (IsCrosshairMod(m.Name)) continue;   // 准星包不自动部署
                pending.Add(m);
            }

            if (pending.Count == 0)
            {
                MessageBox.Show(this, _lang.T("deployAll.alreadyDone"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _statusLabel.Text = _lang.T("deployAll.running", pending.Count);

            var bar = _barDeployAllMods;
            if (bar != null) { bar.Value = 0; bar.Visible = true; }

            var ui = System.Threading.SynchronizationContext.Current;
            int total = pending.Count;
            var list = new List<RepoMod>(pending);

            System.Threading.Tasks.Task.Run(delegate
            {
                int ok = 0, failed = 0;
                var failedNames = new List<string>();

                for (int i = 0; i < list.Count; i++)
                {
                    bool done;
                    try { done = DeploySingleMod(list[i].Path, true); }
                    catch { done = false; }
                    if (done) ok++;
                    else { failed++; failedNames.Add(list[i].Name); }

                    int finished = i + 1;
                    int pct = total > 0 ? finished * 100 / total : 100;
                    if (pct > 100) pct = 100;
                    string name = list[i].Name;
                    if (ui != null)
                    {
                        int capturedPct = pct;
                        int capturedFin = finished;
                        ui.Post(delegate
                        {
                            try
                            {
                                if (bar != null) bar.Value = capturedPct;
                                _statusLabel.Text = string.Format("{0}  {1}/{2}", name, capturedFin, total);
                            }
                            catch { }
                        }, null);
                    }
                }

                int okFinal = ok, failedFinal = failed;
                var namesFinal = failedNames;
                if (ui != null)
                {
                    ui.Post(delegate
                    {
                        try { if (bar != null) bar.Visible = false; } catch { }

                        RefreshModRepoList();
                        RefreshPlayerData();

                        string detail = _lang.T("deployAll.result", okFinal, failedFinal);
                        if (namesFinal.Count > 0)
                            detail += "\r\n\r\n" + string.Join("\r\n", namesFinal.ToArray());

                        _statusLabel.Text = detail;
                        MessageBox.Show(this, detail,
                            failedFinal > 0 ? _lang.T("dialog.warn") : _lang.T("dialog.info"),
                            MessageBoxButtons.OK,
                            failedFinal > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                    }, null);
                }
            });
        }
    }
}
