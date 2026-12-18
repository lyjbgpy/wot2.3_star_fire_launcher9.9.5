// MainForm.Slots.cs - 多套命名存档
//
// 离线进度全在游戏目录的 oh2_playtest_account.dat 里（车库、银币、乘员都在
// 这一个 pickle 文件里）。所以"一套存档"就是一个命名槽，槽里放这个文件的副本：
//
//     exe\存档槽\正常号\oh2_playtest_account.dat
//     exe\存档槽\全解锁测试号\oh2_playtest_account.dat
//
// 切换槽 = 把槽里的 dat 覆盖回游戏目录。游戏必须关着，否则客户端会把它
// 自己的内存状态写回去，覆盖掉刚换进去的文件。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ListView _slotList;
        Label _lblSlotInfo;

        const string AccountFileName = @"Wargaming.net\WorldOfTanks\offhangar2\account.dat";
        const string CurrentSlotFile = "_当前槽.txt";

        class SlotItem
        {
            public string Name;
            public string Dir;
            public DateTime When;
            public long Bytes;
            public bool IsCurrent;
        }

        static string SlotsRoot
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "存档槽"); }
        }

        /// <summary>
        /// 真正的账号文件。OH2 5.24.7 把它放在 %APPDATA% 下，
        /// 游戏目录里的 oh2_playtest_account.dat 是旧版本遗留的文件，游戏根本不再读写它。
        /// </summary>
        string AccountPath
        {
            get
            {
                string app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string real = Path.Combine(app, AccountFileName);
                if (File.Exists(real)) return real;

                // 万一哪天 OH2 改回放游戏目录，这里还能兜住
                string root = null;
                if (_game != null && _game.IsUsable) root = _game.Root;
                if (string.IsNullOrEmpty(root) && !string.IsNullOrEmpty(_settings.GamePath))
                    root = _settings.GamePath;
                if (string.IsNullOrEmpty(root)) return null;
                string legacy = Path.Combine(root, "oh2_playtest_account.dat");
                if (File.Exists(legacy)) return legacy;
                return real;
            }
        }

        // ---------------- 列表 ----------------

        string CurrentSlotName()
        {
            try
            {
                string path = Path.Combine(SlotsRoot, CurrentSlotFile);
                if (!File.Exists(path)) return "";
                return File.ReadAllText(path, Encoding.UTF8).Trim();
            }
            catch { return ""; }
        }

        void MarkCurrentSlot(string name)
        {
            try
            {
                if (!Directory.Exists(SlotsRoot)) Directory.CreateDirectory(SlotsRoot);
                File.WriteAllText(Path.Combine(SlotsRoot, CurrentSlotFile), name ?? "", new UTF8Encoding(false));
            }
            catch { }
        }

        List<SlotItem> ScanSlots()
        {
            var list = new List<SlotItem>();
            string current = CurrentSlotName();
            try
            {
                if (!Directory.Exists(SlotsRoot)) return list;
                foreach (string dir in Directory.GetDirectories(SlotsRoot))
                {
                    var item = new SlotItem();
                    item.Dir = dir;
                    item.Name = Path.GetFileName(dir);
                    item.IsCurrent = item.Name == current;

                    string dat = Path.Combine(dir, AccountFileName);
                    if (File.Exists(dat))
                    {
                        try
                        {
                            var fi = new FileInfo(dat);
                            item.When = fi.LastWriteTime;
                            item.Bytes = fi.Length;
                        }
                        catch { }
                    }
                    list.Add(item);
                }
            }
            catch { }

            list.Sort(delegate(SlotItem a, SlotItem b)
            {
                if (a.IsCurrent != b.IsCurrent) return a.IsCurrent ? -1 : 1;
                return b.When.CompareTo(a.When);
            });
            return list;
        }

        void RefreshSlotList()
        {
            if (_slotList == null) return;
            _slotList.Items.Clear();

            var slots = ScanSlots();
            foreach (var s in slots)
            {
                var item = new ListViewItem(s.Name);
                item.SubItems.Add(s.When == DateTime.MinValue ? "-" : s.When.ToString("yyyy-MM-dd HH:mm:ss"));
                item.SubItems.Add(s.Bytes > 0 ? (s.Bytes / 1024).ToString() + " KB" : "-");
                item.SubItems.Add(s.IsCurrent ? _lang.T("slots.current") : "");
                if (s.IsCurrent) item.ForeColor = Color.FromArgb(20, 120, 40);
                item.Tag = s;
                _slotList.Items.Add(item);
            }

            if (_lblSlotInfo != null)
            {
                string current = CurrentSlotName();
                _lblSlotInfo.Text = string.IsNullOrEmpty(current)
                    ? _lang.T("slots.infoNone", slots.Count)
                    : _lang.T("slots.info", current, slots.Count);
            }
        }

        // ---------------- 操作 ----------------

        /// <summary>游戏在跑就不让换存档：客户端退出时会把内存里的进度写回去。</summary>
        bool EnsureGameClosed()
        {
            try
            {
                if (Process.GetProcessesByName("WorldOfTanks").Length > 0)
                {
                    MessageBox.Show(this, _lang.T("slots.gameRunning"), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            catch { }
            return true;
        }

        /// <summary>把游戏目录里的账号文件复制进槽。</summary>
        void SaveIntoSlot(string slotName)
        {
            string src = AccountPath;
            if (string.IsNullOrEmpty(src) || !File.Exists(src))
            {
                MessageBox.Show(this, _lang.T("slots.noAccount"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dir = Path.Combine(SlotsRoot, slotName);
            Directory.CreateDirectory(dir);
            string dst = Path.Combine(dir, AccountFileName);
            File.Copy(src, dst, true);
            MarkCurrentSlot(slotName);
        }

        void SaveToCurrentSlot()
        {
            var sel = SelectedSlot();
            if (sel == null)
            {
                SaveSlotAs();
                return;
            }
            if (!EnsureGameClosed()) return;

            try
            {
                SaveIntoSlot(sel.Name);
                RefreshSlotList();
                LogLine("存档已保存到槽：" + sel.Name);
                _statusLabel.Text = _lang.T("slots.saved", sel.Name);
            }
            catch (Exception ex)
            {
                LogError("保存存档槽", ex);
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SaveSlotAs()
        {
            string name = PromptForName(_lang.T("slots.newTitle"), _lang.T("slots.newPrompt"), "");
            if (string.IsNullOrEmpty(name)) return;
            name = SanitizeSchemeName(name);
            if (name.Length == 0) return;

            string dir = Path.Combine(SlotsRoot, name);
            if (Directory.Exists(dir))
            {
                if (MessageBox.Show(this, _lang.T("slots.overwrite", name), _lang.T("dialog.warn"),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            }

            try
            {
                SaveIntoSlot(name);
                RefreshSlotList();
                SelectSlotByName(name);
                LogLine("新建存档槽：" + name);
            }
            catch (Exception ex)
            {
                LogError("新建存档槽", ex);
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void SwitchToSlot()
        {
            var sel = SelectedSlot();
            if (sel == null) return;
            if (!EnsureGameClosed()) return;

            string src = Path.Combine(sel.Dir, AccountFileName);
            if (!File.Exists(src))
            {
                MessageBox.Show(this, _lang.T("slots.emptySlot"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string dst = AccountPath;
            if (string.IsNullOrEmpty(dst))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(this, _lang.T("slots.switchConfirm", sel.Name), _lang.T("dialog.warn"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            try
            {
                // 换之前先把当前进度存一份，避免手滑丢档
                string backup = Path.Combine(SlotsRoot, "_切换前自动备份");
                Directory.CreateDirectory(backup);
                if (File.Exists(dst))
                {
                    File.Copy(dst, Path.Combine(backup, AccountFileName), true);
                }

                File.Copy(src, dst, true);
                MarkCurrentSlot(sel.Name);
                RefreshSlotList();
                // 账号文件变了，玩家数据页要重读
                try { RefreshPlayerData(); } catch { }
                LogLine("已切换到存档槽：" + sel.Name);
                _statusLabel.Text = _lang.T("slots.switched", sel.Name);
            }
            catch (Exception ex)
            {
                LogError("切换存档槽", ex);
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void RenameSlot()
        {
            var sel = SelectedSlot();
            if (sel == null) return;

            string name = PromptForName(_lang.T("slots.renameTitle"), _lang.T("slots.renamePrompt"), sel.Name);
            if (string.IsNullOrEmpty(name)) return;
            name = SanitizeSchemeName(name);
            if (name.Length == 0 || name == sel.Name) return;

            string dst = Path.Combine(SlotsRoot, name);
            if (Directory.Exists(dst))
            {
                MessageBox.Show(this, _lang.T("slots.exists", name), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                Directory.Move(sel.Dir, dst);
                if (sel.IsCurrent) MarkCurrentSlot(name);
                RefreshSlotList();
                SelectSlotByName(name);
            }
            catch (Exception ex)
            {
                LogError("重命名存档槽", ex);
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void DeleteSlot()
        {
            var sel = SelectedSlot();
            if (sel == null) return;
            if (MessageBox.Show(this, _lang.T("slots.deleteConfirm", sel.Name), _lang.T("dialog.warn"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            try
            {
                Directory.Delete(sel.Dir, true);
                if (sel.IsCurrent) MarkCurrentSlot("");
                RefreshSlotList();
            }
            catch (Exception ex)
            {
                LogError("删除存档槽", ex);
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenSlotsFolder()
        {
            try
            {
                if (!Directory.Exists(SlotsRoot)) Directory.CreateDirectory(SlotsRoot);
                Process.Start("explorer.exe", "\"" + SlotsRoot + "\"");
            }
            catch (Exception ex) { LogError("打开存档槽目录", ex); }
        }

        SlotItem SelectedSlot()
        {
            if (_slotList == null || _slotList.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, _lang.T("slots.pickFirst"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            return _slotList.SelectedItems[0].Tag as SlotItem;
        }

        void SelectSlotByName(string name)
        {
            if (_slotList == null) return;
            foreach (ListViewItem item in _slotList.Items)
            {
                var s = item.Tag as SlotItem;
                if (s != null && s.Name == name)
                {
                    item.Selected = true;
                    item.Focused = true;
                    return;
                }
            }
        }
    }
}
