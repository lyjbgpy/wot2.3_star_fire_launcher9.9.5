// MainForm.Blacklist.cs - Bot 车辆黑名单（左右双清单）
//
// 对应 mod：oh2_bot_vehicle_blacklist.wotmod
// 参数写在 offhangar2 的 config.json 里：
//   "BOTS_VEHICLE_BLACKLIST": ["china:Ch57_BZT_70_Lesta", ...]
// 值是「国家前缀:内部车名」，例如 usa:A01_T1_Cunningham。

using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        ListBox _blkAll, _blkChosen;
        TextBox _blkSearch;
        ComboBox _blkNation, _blkType, _blkTier;
        Label _blkStatus;
        Panel _blkCard;
        Button _btnBlkSave;
        Timer _blkBlink;
        bool _blkDirty, _blkPhase;

        public const string KEY_BLACKLIST = "BOTS_VEHICLE_BLACKLIST";

        static string NationPrefix(string nation)
        {
            switch (nation)
            {
                case "中国": return "china";
                case "苏联": return "ussr";
                case "德国": return "germany";
                case "美国": return "usa";
                case "法国": return "france";
                case "英国": return "uk";
                case "日本": return "japan";
                case "捷克斯洛伐克": return "czech";
                case "瑞典": return "sweden";
                case "波兰": return "poland";
                case "意大利": return "italy";
                default: return null;
            }
        }

        static string InternalName(TankEntry t)
        {
            string p = NationPrefix(t.Nation);
            return p == null ? null : p + ":" + t.Slug;
        }

        Panel BuildBlacklistPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.blacklist", 0, 0, width, 580);
            _blkCard = card;

            // ---- 顶部按钮 ----
            var btnSave = new Button();
            _btnBlkSave = btnSave;
            btnSave.Location = new Point(16, 30);
            btnSave.Size = new Size(150, 32);
            btnSave.Text = _lang.T("blacklist.save");
            btnSave.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            btnSave.Click += delegate { SaveBlacklist(); ToastSaved("车辆黑名单"); };
            card.Controls.Add(btnSave);

            var btnReload = new Button();
            btnReload.Location = new Point(176, 30);
            btnReload.Size = new Size(130, 32);
            btnReload.Text = _lang.T("blacklist.reload");
            btnReload.Click += delegate { LoadBlacklist(); };
            card.Controls.Add(btnReload);

            var btnNone = new Button();
            btnNone.Location = new Point(316, 30);
            btnNone.Size = new Size(130, 32);
            btnNone.Text = _lang.T("blacklist.clear");
            btnNone.Click += delegate { ClearBlacklist(); };
            card.Controls.Add(btnNone);

            // ---- 左侧筛选 ----
            var lbS = AddRawLabel(card, _lang.T("blk.fSearch"), 16, 72, 180, Color.Gray, null);
            var lbN = AddRawLabel(card, _lang.T("blk.fNation"), 206, 72, 100, Color.Gray, null);
            var lbT = AddRawLabel(card, _lang.T("blk.fType"), 316, 72, 60, Color.Gray, null);
            foreach (var lb in new Label[] { lbS, lbN, lbT })
            {
                lb.AutoSize = false;
                lb.Height = 18;
                lb.TextAlign = ContentAlignment.MiddleLeft;
            }

            _blkSearch = new TextBox();
            _blkSearch.Location = new Point(16, 94);
            _blkSearch.Size = new Size(180, 23);
            _blkSearch.TextChanged += delegate { FillBlacklist(); };
            card.Controls.Add(_blkSearch);

            _blkNation = AddFilterBox(card, 206, 94, 100);
            _blkNation.SelectedIndexChanged += delegate { FillBlacklist(); };
            _blkType = AddFilterBox(card, 316, 94, 100);
            _blkType.SelectedIndexChanged += delegate { FillBlacklist(); };
            _blkTier = AddFilterBox(card, 426, 94, 90);
            _blkTier.SelectedIndexChanged += delegate { FillBlacklist(); };

            // ---- 左：全部坦克 ----
            AddRawLabel(card, _lang.T("blk.allTanks"), 16, 126, 340, Color.FromArgb(60, 70, 85),
                new Font(Font.FontFamily, 9f, FontStyle.Bold));

            _blkAll = new ListBox();
            _blkAll.Location = new Point(16, 148);
            _blkAll.Size = new Size(360, 330);
            _blkAll.IntegralHeight = false;
            _blkAll.ItemHeight = 20;
            _blkAll.DoubleClick += delegate { AddToBlacklist(); };
            card.Controls.Add(_blkAll);

            // ---- 右：黑名单 ----
            AddRawLabel(card, _lang.T("blk.chosen"), 404, 126, 340, Color.FromArgb(160, 60, 60),
                new Font(Font.FontFamily, 9f, FontStyle.Bold));

            _blkChosen = new ListBox();
            _blkChosen.Location = new Point(404, 148);
            _blkChosen.Size = new Size(360, 330);
            _blkChosen.IntegralHeight = false;
            _blkChosen.ItemHeight = 20;
            _blkChosen.DoubleClick += delegate { RemoveFromBlacklist(); };
            card.Controls.Add(_blkChosen);

            var btnRemove = new Button();
            btnRemove.Location = new Point(404, 486);
            btnRemove.Size = new Size(120, 28);
            btnRemove.Text = _lang.T("blk.clearAll");
            btnRemove.Click += delegate { ClearBlacklistConfirmed(); };
            card.Controls.Add(btnRemove);

            _blkStatus = AddRawLabel(card, "", 16, 520, width - 32, Color.Gray, null);

            AddRawLabel(card, _lang.T("blacklist.note"), 16, 544, width - 32, Color.Gray, null);

            page.Resize += delegate { LayoutCards(page); };
            LoadBlacklist();
            return page;
        }

        /// <summary>左列表：全部车辆（按筛选），排除已在黑名单里的。</summary>
        void FillBlacklist()
        {
            if (_blkAll == null) return;
            EnsureTanksLoaded();
            FillBlkFiltersIfEmpty();

            var chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_blkChosen != null)
                foreach (object o in _blkChosen.Items)
                {
                    var b = o as BlkItem;
                    if (b != null) chosen.Add(b.InternalName);
                }

            string needle = _blkSearch == null ? "" : _blkSearch.Text.Trim();
            string nation = (_blkNation == null || _blkNation.SelectedIndex <= 0) ? null : Convert.ToString(_blkNation.SelectedItem);
            string type = (_blkType == null || _blkType.SelectedIndex <= 0) ? null : Convert.ToString(_blkType.SelectedItem);
            string tierText = (_blkTier == null || _blkTier.SelectedIndex <= 0) ? null : Convert.ToString(_blkTier.SelectedItem);

            _blkAll.BeginUpdate();
            _blkAll.Items.Clear();
            foreach (var t in _tanks)
            {
                string internalName = InternalName(t);
                if (internalName == null) continue;
                if (chosen.Contains(internalName)) continue;
                if (nation != null && t.Nation != nation) continue;
                if (type != null && t.Type != type) continue;
                if (tierText != null && (t.Tier + " 级") != tierText) continue;
                if (needle.Length > 0 &&
                    t.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Slug.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Short.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                _blkAll.Items.Add(new BlkItem(internalName, t));
            }
            _blkAll.EndUpdate();

            UpdateBlkStatus();
        }

        void FillBlkFiltersIfEmpty()
        {
            if (_blkNation == null || _blkType == null || _blkTier == null) return;
            if (_blkNation.Items.Count > 0) return;
            FillBlkFilters();
        }

        class BlkItem
        {
            public string InternalName;
            public TankEntry Tank;
            public string RawName;
            public BlkItem(string n, TankEntry t) { InternalName = n; Tank = t; }
            public override string ToString()
            {
                if (Tank != null)
                    return Tank.Name + "（T" + Tank.Tier + " " + Tank.Nation + " " + Tank.Type + "）";
                return RawName ?? InternalName;
            }
        }

        string ConfigJsonPath
        {
            get
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return null;
                return Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(root, "res_mods"), "2.3.1.2"),
                    "scripts"), Path.Combine("client", Path.Combine("gui", "mods"))), Path.Combine("offhangar2", "config.json"));
            }
        }

        void LoadBlacklist()
        {
            if (_blkAll == null || _blkChosen == null) return;
            EnsureTanksLoaded();
            _loadingValues = true;
            try
            {
            FillBlkFilters();

            var byName = new Dictionary<string, TankEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in _tanks)
            {
                string n = InternalName(t);
                if (n != null) byName[n] = t;
            }

            var names = new List<string>();
            try
            {
                string path = ConfigJsonPath;
                if (path != null && File.Exists(path))
                {
                    var cfg = new ConfigFile(path);
                    if (cfg.Load())
                    {
                        object v = cfg.Get(KEY_BLACKLIST);
                        var arr = v as IEnumerable;
                        if (arr != null)
                            foreach (object o in arr)
                                if (o != null) names.Add(Convert.ToString(o));
                    }
                }
            }
            catch { }

            _blkChosen.BeginUpdate();
            _blkChosen.Items.Clear();
            foreach (string n in names)
            {
                TankEntry t;
                byName.TryGetValue(n, out t);
                var item = new BlkItem(n, t);
                item.RawName = n;
                _blkChosen.Items.Add(item);
            }
            _blkChosen.EndUpdate();
            }
            finally { _loadingValues = false; }

            FillBlacklist();
            ClearBlacklistDirty();
        }

        void FillBlkFilters()
        {
            if (_blkNation == null || _blkType == null || _blkTier == null) return;

            var nations = new SortedSet<string>();
            var types = new SortedSet<string>();
            var tiers = new SortedSet<int>();
            foreach (var t in _tanks)
            {
                if (NationPrefix(t.Nation) == null) continue;
                nations.Add(t.Nation);
                if (t.Type.Length > 0) types.Add(t.Type);
                tiers.Add(t.Tier);
            }

            _blkNation.Items.Clear();
            _blkNation.Items.Add(_lang.T("tankbook.all"));
            foreach (string n in nations) _blkNation.Items.Add(n);
            _blkNation.SelectedIndex = 0;

            _blkType.Items.Clear();
            _blkType.Items.Add(_lang.T("tankbook.all"));
            foreach (string t in types) _blkType.Items.Add(t);
            _blkType.SelectedIndex = 0;

            _blkTier.Items.Clear();
            _blkTier.Items.Add(_lang.T("tankbook.all"));
            foreach (int tier in tiers) _blkTier.Items.Add(tier + " 级");
            _blkTier.SelectedIndex = 0;
        }


        void MarkBlacklistDirty()
        {
            _blkDirty = true;
            if (_blkBlink == null)
            {
                _blkBlink = new Timer();
                _blkBlink.Interval = 550;
                _blkBlink.Tick += delegate { BlinkBlacklistSave(); };
            }
            _blkBlink.Start();
            BlinkBlacklistSave();
        }

        void ClearBlacklistDirty()
        {
            _blkDirty = false;
            if (_blkBlink != null) _blkBlink.Stop();
            if (_btnBlkSave == null) return;
            _btnBlkSave.Text = _lang.T("blacklist.save");
            _btnBlkSave.BackColor = SystemColors.Control;
            _btnBlkSave.ForeColor = SystemColors.ControlText;
            _btnBlkSave.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
        }

        void BlinkBlacklistSave()
        {
            if (_btnBlkSave == null) return;
            _blkPhase = !_blkPhase;
            _btnBlkSave.Text = _blkPhase ? "● " + _lang.T("blacklist.save") : _lang.T("blacklist.save");
            _btnBlkSave.BackColor = _blkPhase ? Color.FromArgb(255, 196, 92) : Color.FromArgb(255, 236, 200);
            _btnBlkSave.ForeColor = Color.FromArgb(120, 60, 0);
        }

        void AddToBlacklist()
        {
            if (_blkAll == null || _blkChosen == null) return;
            var item = _blkAll.SelectedItem as BlkItem;
            if (item == null) return;

            _blkChosen.Items.Add(item);
            FillBlacklist();
            UpdateBlkStatus();
            MarkBlacklistDirty();
        }

        void RemoveFromBlacklist()
        {
            if (_blkChosen == null) return;
            int i = _blkChosen.SelectedIndex;
            if (i < 0) return;
            _blkChosen.Items.RemoveAt(i);
            FillBlacklist();
            UpdateBlkStatus();
            MarkBlacklistDirty();
        }

        void UpdateBlkStatus()
        {
            if (_blkStatus == null) return;
            int total = _blkAll == null ? 0 : _blkAll.Items.Count;
            int chosen = _blkChosen == null ? 0 : _blkChosen.Items.Count;
            _blkStatus.Text = _lang.T("blacklist.count2", chosen, total);
        }

        void ClearBlacklist()
        {
            if (_blkChosen == null) return;
            _blkChosen.Items.Clear();
            FillBlacklist();
            UpdateBlkStatus();
            MarkBlacklistDirty();
        }

        /// <summary>一键清空：先确认，避免手滑。</summary>
        void ClearBlacklistConfirmed()
        {
            if (_blkChosen == null || _blkChosen.Items.Count == 0)
            {
                MessageBox.Show(this, _lang.T("blacklist.empty"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, _lang.T("blacklist.clearAsk", _blkChosen.Items.Count),
                    _lang.T("dialog.warn"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            ClearBlacklist();
            _blkStatus.Text = _lang.T("blacklist.cleared");
        }

        void SaveBlacklist()
        {
            string path = ConfigJsonPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var list = new List<object>();
            foreach (object o in _blkChosen.Items)
            {
                var item = o as BlkItem;
                if (item != null) list.Add(item.InternalName);
            }

            try
            {
                var cfg = new ConfigFile(path);
                if (!cfg.Load())
                {
                    MessageBox.Show(this, _lang.T("dialog.error") + "：" + cfg.LastError, _lang.T("dialog.error"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                cfg.Set(KEY_BLACKLIST, list);
                string err;
                if (!cfg.Save(out err))
                {
                    MessageBox.Show(this, err, _lang.T("dialog.error"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                _blkStatus.Text = _lang.T("blacklist.saved", list.Count);
                LogLine("黑名单已保存：" + list.Count + " 台");

                // 同步启动器内存里的 config，避免之后点「保存所有设置」把它覆盖回去
                try { if (_config != null) _config.Load(); } catch { }
                ClearBlacklistDirty();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
