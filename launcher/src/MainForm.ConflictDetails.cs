// MainForm.ConflictDetails.cs - mod 冲突详情 + 一键禁用
//
// 冲突来源：
//   1. 两个 mod 的 meta.xml 里 id 相同
//   2. 两个 mod 打包了同一个内部路径的文件
// 这里把「谁和谁冲突、冲突在哪个文件」列出来，并允许把其中一个移到 disabled_mods。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        /// <summary>mod 文件名 → 冲突原因列表。没有冲突的 mod 不在结果里。</summary>
        static Dictionary<string, List<string>> ComputeConflictDetails(string modsDir)
        {
            var details = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(modsDir) || !Directory.Exists(modsDir)) return details;

            var paths = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var ids = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (string p in Directory.GetFiles(modsDir, "*.wotmod"))
            {
                string name = Path.GetFileName(p);
                try
                {
                    using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                    {
                        foreach (var e in zip.Entries)
                        {
                            if (e.FullName.EndsWith("/")) continue;
                            string key = e.FullName.ToLowerInvariant();
                            if (key == "meta.xml")
                            {
                                using (var s = e.Open())
                                using (var ms = new MemoryStream())
                                {
                                    s.CopyTo(ms);
                                    string txt = Encoding.UTF8.GetString(ms.ToArray());
                                    var m = Regex.Match(txt, "<id>([^<]+)</id>");
                                    if (m.Success)
                                    {
                                        string id = m.Groups[1].Value.Trim();
                                        if (!ids.ContainsKey(id)) ids[id] = new List<string>();
                                        ids[id].Add(name);
                                    }
                                }
                                continue;
                            }
                            if (!paths.ContainsKey(key)) paths[key] = new List<string>();
                            paths[key].Add(name);
                        }
                    }
                }
                catch { }
            }

            foreach (var kv in ids)
            {
                if (kv.Value.Count < 2) continue;
                foreach (string n in kv.Value)
                {
                    var others = new List<string>();
                    foreach (string o in kv.Value) if (!string.Equals(o, n, StringComparison.OrdinalIgnoreCase)) others.Add(o);
                    AddReason(details, n, "meta id 重复：" + kv.Key + "（与 " + string.Join("、", others.ToArray()) + "）");
                }
            }

            foreach (var kv in paths)
            {
                if (kv.Value.Count < 2) continue;
                foreach (string n in kv.Value)
                {
                    var others = new List<string>();
                    foreach (string o in kv.Value) if (!string.Equals(o, n, StringComparison.OrdinalIgnoreCase)) others.Add(o);
                    AddReason(details, n, "文件重复：" + kv.Key + "（与 " + string.Join("、", others.ToArray()) + "）");
                }
            }

            return details;
        }

        static void AddReason(Dictionary<string, List<string>> dict, string mod, string reason)
        {
            List<string> list;
            if (!dict.TryGetValue(mod, out list))
            {
                list = new List<string>();
                dict[mod] = list;
            }
            if (list.Count < 6 && !list.Contains(reason)) list.Add(reason);
        }

        void ShowConflictDetails()
        {
            string dir = WotmodDir;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            while (true)
            {
                var details = ComputeConflictDetails(dir);
                if (details.Count == 0)
                {
                    MessageBox.Show(this, _lang.T("modrepo.conflictNone"), _lang.T("modrepo.conflicts"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshModRepoList();
                    return;
                }

                var dlg = new Form();
                dlg.Text = _lang.T("modrepo.conflicts");
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ClientSize = new Size(760, 480);
                dlg.BackColor = Color.White;

                var hint = new Label();
                hint.Text = _lang.T("modrepo.conflictHint");
                hint.Location = new Point(14, 10);
                hint.Size = new Size(732, 38);
                hint.ForeColor = Color.Gray;
                dlg.Controls.Add(hint);

                var list = new ListView();
                list.Location = new Point(14, 52);
                list.Size = new Size(732, 356);
                list.View = View.Details;
                list.FullRowSelect = true;
                list.MultiSelect = false;
                list.GridLines = false;
                list.Columns.Add(_lang.T("modrepo.conflictColMod"), 300);
                list.Columns.Add(_lang.T("modrepo.conflictColReason"), 420);
                foreach (var kv in details)
                {
                    var row = new ListViewItem(kv.Key);
                    row.SubItems.Add(string.Join("；", kv.Value.ToArray()));
                    row.Tag = kv.Key;
                    list.Items.Add(row);
                }
                dlg.Controls.Add(list);

                var btnDisable = new Button();
                btnDisable.Text = _lang.T("modrepo.disable");
                btnDisable.Location = new Point(14, 424);
                btnDisable.Size = new Size(150, 32);
                btnDisable.Click += delegate
                {
                    if (list.SelectedItems.Count == 0) return;
                    string name = Convert.ToString(list.SelectedItems[0].Tag);
                    if (MessageBox.Show(dlg, _lang.T("modrepo.disableAsk", name), _lang.T("dialog.warn"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    if (DisableModFile(dir, name)) dlg.Close();
                };
                dlg.Controls.Add(btnDisable);

                var btnBackup = new Button();
                btnBackup.Text = _lang.T("modrepo.openDisabled");
                btnBackup.Location = new Point(172, 424);
                btnBackup.Size = new Size(150, 32);
                btnBackup.Click += delegate
                {
                    string target = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "disabled_mods");
                    Directory.CreateDirectory(target);
                    try { System.Diagnostics.Process.Start("explorer.exe", "\"" + target + "\""); } catch { }
                };
                dlg.Controls.Add(btnBackup);

                var btnClose = new Button();
                btnClose.Text = _lang.T("map.cancel");
                btnClose.Location = new Point(656, 424);
                btnClose.Size = new Size(90, 32);
                btnClose.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(btnClose);
                dlg.CancelButton = btnClose;

                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    // 窗口被关闭：刷新列表后退出
                    RefreshModRepoList();
                    return;
                }
            }
        }

        bool DisableModFile(string modsDir, string name)
        {
            try
            {
                string src = Path.Combine(modsDir, name);
                if (!File.Exists(src)) return false;
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "disabled_mods");
                Directory.CreateDirectory(dir);
                string dst = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + name);
                File.Move(src, dst);
                Deployer.ClearWgpc(GameDir);
                LogLine("禁用 mod：" + name);
                RefreshModRepoList();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
    }
}
