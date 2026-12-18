// MainForm.Backups.cs - 存档备份列表
//
// 备份就是 backups/ 下的一个个时间戳子目录（OnBackupSaves 建的）。
// 这里负责把它们列出来、统计数量、以及删除选中的那条。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ListView _backupList;
        Label _lblBackupCount;

        /// <summary>backups 目录的绝对路径（跟 exe 同级）。</summary>
        static string BackupsRoot
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups"); }
        }

        /// <summary>一条备份：目录名、时间、文件数、总字节。</summary>
        class BackupItem
        {
            public string Path;
            public string Name;
            public DateTime When;
            public int Files;
            public long Bytes;
            public long Vehicles = -1, Gold = -1, Credits = -1, FreeXp = -1;
        }

        /// <summary>扫描 backups 目录，按时间倒序（最新在上）。</summary>
        List<BackupItem> ScanBackups()
        {
            var list = new List<BackupItem>();
            try
            {
                if (!Directory.Exists(BackupsRoot)) return list;

                foreach (string dir in Directory.GetDirectories(BackupsRoot))
                {
                    var item = new BackupItem();
                    item.Path = dir;
                    item.Name = Path.GetFileName(dir);

                    // 目录名就是 yyyyMMdd_HHmmss；解析失败就退到目录的写入时间
                    DateTime when;
                    if (!DateTime.TryParseExact(item.Name, "yyyyMMdd_HHmmss",
                            System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out when))
                    {
                        try { when = Directory.GetLastWriteTime(dir); }
                        catch { when = DateTime.MinValue; }
                    }
                    item.When = when;

                    try
                    {
                        foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                        {
                            item.Files++;
                            try { item.Bytes += new FileInfo(file).Length; } catch { }
                        }
                    }
                    catch { }

                    try
                    {
                        string meta = Path.Combine(dir, "meta.json");
                        if (File.Exists(meta))
                        {
                            string text = File.ReadAllText(meta, Encoding.UTF8);
                            item.Vehicles = ReadJsonNumber(text, "vehicles", -1);
                            item.Gold = ReadJsonNumber(text, "gold", -1);
                            item.Credits = ReadJsonNumber(text, "credits", -1);
                            item.FreeXp = ReadJsonNumber(text, "freeXP", -1);
                        }
                    }
                    catch { }

                    list.Add(item);
                }
            }
            catch { }

            list.Sort(delegate(BackupItem a, BackupItem b) { return b.When.CompareTo(a.When); });
            return list;
        }

        /// <summary>重新读一遍备份目录，刷新列表和数量。</summary>
        void RefreshBackupList()
        {
            if (_backupList == null) return;

            var items = ScanBackups();

            _backupList.BeginUpdate();
            try
            {
                _backupList.Items.Clear();
                foreach (var item in items)
                {
                    var row = new ListViewItem(item.When == DateTime.MinValue
                        ? item.Name
                        : item.When.ToString("yyyy-MM-dd HH:mm:ss"));
                    row.SubItems.Add(item.Files + " 个文件");
                    row.SubItems.Add(FormatBytes(item.Bytes));
                    row.SubItems.Add(item.Vehicles >= 0 ? item.Vehicles.ToString() : "—");
                    row.SubItems.Add(item.Gold >= 0 ? item.Gold.ToString("N0") : "—");
                    row.SubItems.Add(item.Credits >= 0 ? item.Credits.ToString("N0") : "—");
                    row.SubItems.Add(item.FreeXp >= 0 ? item.FreeXp.ToString("N0") : "—");
                    row.Tag = item.Path;
                    _backupList.Items.Add(row);
                }
            }
            finally
            {
                _backupList.EndUpdate();
            }

            if (_lblBackupCount != null)
            {
                _lblBackupCount.Text = _lang.T("saves.count", items.Count);
                _lblBackupCount.ForeColor = items.Count > 0
                    ? Color.FromArgb(20, 120, 40)
                    : Color.Gray;
            }
        }

        static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }

        /// <summary>删除列表里选中的那条备份（要确认）。</summary>
        void OnDeleteBackup()
        {
            if (_backupList == null || _backupList.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, _lang.T("saves.pickOne"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string path = _backupList.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(path)) return;

            if (MessageBox.Show(this, _lang.T("saves.deleteAsk", Path.GetFileName(path)),
                    _lang.T("dialog.warn"), MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            try
            {
                Directory.Delete(path, true);
                RefreshBackupList();
                _statusLabel.Text = _lang.T("saves.deleted");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>在资源管理器里打开备份根目录。</summary>
        void OnOpenBackupsFolder()
        {
            try
            {
                if (!Directory.Exists(BackupsRoot)) Directory.CreateDirectory(BackupsRoot);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + BackupsRoot + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>游戏退出后自动备份一份存档，只保留最近 5 份自动备份。</summary>
        void AutoBackupOnGameExit()
        {
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string saveDir = Path.Combine(Path.Combine(Path.Combine(Path.Combine(appData,
                    "Wargaming.net"), "WorldOfTanks"), "offhangar2"));
                if (!Directory.Exists(saveDir)) return;

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_自动";
                string dest = Path.Combine(BackupsRoot, stamp);
                string target = Path.Combine(dest, "offhangar2");
                Directory.CreateDirectory(target);
                CopyTree(saveDir, target, 5000);
                File.WriteAllText(Path.Combine(dest, "还原说明.txt"),
                    "游戏退出时自动备份的存档。\r\n\r\n还原：把 offhangar2 里的文件复制回\r\n" +
                    "%APPDATA%\\Wargaming.net\\WorldOfTanks\\offhangar2\\ 即可。\r\n",
                    new System.Text.UTF8Encoding(false));

                WriteBackupMeta(dest);

                // 只留最近 5 份自动备份
                var autos = new List<string>();
                foreach (string d in Directory.GetDirectories(BackupsRoot))
                    if (Path.GetFileName(d).EndsWith("_自动")) autos.Add(d);
                autos.Sort(StringComparer.OrdinalIgnoreCase);
                while (autos.Count > 5)
                {
                    try { Directory.Delete(autos[0], true); } catch { }
                    autos.RemoveAt(0);
                }

                LogLine("游戏退出，已自动备份存档：" + stamp);
                RefreshBackupList();
            }
            catch { }
        }


        /// <summary>选中的备份和上一份（或下一份）做文件级对比。</summary>
        void OnCompareBackups()
        {
            if (_backupList == null || _backupList.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, "先在列表里选一条备份。", _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string a = _backupList.SelectedItems[0].Tag as string;
            string b = null;
            var items = ScanBackups();
            for (int i = 0; i < items.Count; i++)
            {
                if (!string.Equals(items[i].Path, a, StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 < items.Count) b = items[i + 1].Path;      // 更早的一份
                else if (i > 0) b = items[i - 1].Path;               // 没有更早的就跟更新的比
                break;
            }

            if (string.IsNullOrEmpty(b))
            {
                MessageBox.Show(this, "只有一份备份，没法对比。", _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var left = BackupFileMap(a);
            var right = BackupFileMap(b);
            var lines = new List<string>();
            lines.Add("对比：" + Path.GetFileName(a) + "  ↔  " + Path.GetFileName(b));
            lines.Add("");

            foreach (var kv in left)
            {
                long other;
                if (!right.TryGetValue(kv.Key, out other))
                    lines.Add("只在较新的一份里：" + kv.Key);
                else if (other != kv.Value)
                    lines.Add("大小变化：" + kv.Key + "   " + other + " → " + kv.Value);
            }
            foreach (var kv in right)
                if (!left.ContainsKey(kv.Key))
                    lines.Add("只在较早的一份里：" + kv.Key);

            if (lines.Count <= 2) lines.Add("文件完全一致。");

            var f = new Form();
            f.Text = "备份对比";
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(660, 420);
            var box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Dock = DockStyle.Fill;
            box.Font = new Font("微软雅黑", 9f);
            box.Text = string.Join("\r\n", lines.ToArray());
            f.Controls.Add(box);
            f.ShowDialog(this);
        }

        static Dictionary<string, long> BackupFileMap(string dir)
        {
            var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string rel = file.Substring(dir.Length).TrimStart('\\', '/');
                    try { map[rel] = new FileInfo(file).Length; } catch { }
                }
            }
            catch { }
            return map;
        }


        /// <summary>把当前存档的钱/车数写进备份目录，备份列表直接显示。</summary>
        void WriteBackupMeta(string dest)
        {
            try
            {
                long gold = 0, credits = 0, freeXp = 0, vehicles = 0;

                string p = PlayerDataPath;
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                {
                    string text = File.ReadAllText(p, Encoding.UTF8);
                    gold = ReadJsonNumber(text, "gold", 0);
                    credits = ReadJsonNumber(text, "credits", 0);
                    freeXp = ReadJsonNumber(text, "freeXP", 0);
                }

                string root = GameDir;
                if (!string.IsNullOrEmpty(root))
                {
                    string vp = Path.Combine(root, "oh2_vehicles.json");
                    if (File.Exists(vp))
                    {
                        var o = Json.Parse(File.ReadAllText(vp, Encoding.UTF8)) as System.Collections.Generic.IDictionary<string, object>;
                        if (o != null && o.ContainsKey("owned"))
                        {
                            var arr = o["owned"] as System.Collections.IList;
                            if (arr != null) vehicles = arr.Count;
                        }
                    }
                }

                string json = "{\"vehicles\":" + vehicles + ",\"gold\":" + gold +
                              ",\"credits\":" + credits + ",\"freeXP\":" + freeXp + "}";
                File.WriteAllText(Path.Combine(dest, "meta.json"), json, new UTF8Encoding(false));
            }
            catch { }
        }

    }
}
