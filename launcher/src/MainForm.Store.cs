// MainForm.Store.cs - 「二雷商城」（演示，不联网、不真扣钱）
//
// 卡片式：每台车一张卡，图来自游戏包里的 420x307 大图。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        FlowLayoutPanel _storeFlow;
        Label _lblStoreBalance, _lblStoreGold, _lblStoreTitle, _lblStoreNote, _lblStoreRank, _lblStoreVip;
        Timer _storeBlink;
        bool _storeBlinkOn;
        Button _btnStoreRecharge;
        CheckBox _chkStoreAll;
        Button _btnStoreBuy;
        Label _lblStoreAllCount;
        Timer _storeAllBlink;
        bool _storeAllPhase;
        ListBox _storeAllList;
        List<TankEntry> _storeAll = new List<TankEntry>();
        List<bool> _storeAllOwned = new List<bool>();
        Panel _storeFilter;
        TextBox _storeSearch;
        ComboBox _storeTier, _storeType, _storeNation;
        Timer _rechargeBlink;
        bool _rechargePhase;

        void ApplyRandomStoreColors()
        {
            if (_lblStoreTitle != null)
            {
                string slogan = _lang.T("store.slogan");
                string tail = _lang.T("store.sloganTail") + _lang.T("store.sloganTail2");
                _lblStoreTitle.Text = "★ " + slogan + " ★ " + tail;
                _lblStoreTitle.ForeColor = RandomTextColor();
            }
            if (_btnStoreRecharge != null)
            {
                _btnStoreRecharge.ForeColor = RandomTextColor();
                _btnStoreRecharge.BackColor = Color.FromArgb(255, 240, 190);
            }
            if (_chkStoreAll != null)
                _chkStoreAll.ForeColor = RandomTextColor();
        }

        void StartRechargeBlink()
        {
            if (_rechargeBlink != null) return;
            _rechargeBlink = new Timer();
            _rechargeBlink.Interval = 600;
            _rechargeBlink.Tick += delegate
            {
                if (_btnStoreRecharge == null || _btnStoreRecharge.IsDisposed) { _rechargeBlink.Stop(); return; }
                _rechargePhase = !_rechargePhase;
                _btnStoreRecharge.BackColor = _rechargePhase
                    ? Color.FromArgb(255, 200, 40)   // 亮金
                    : Color.FromArgb(255, 240, 170); // 浅金
                _btnStoreRecharge.ForeColor = Color.FromArgb(110, 70, 0);
                _btnStoreRecharge.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            };
            _rechargeBlink.Start();
        }

        void StartStoreAllBlink()
        {
            if (_storeAllBlink != null) return;
            _storeAllBlink = new Timer();
            _storeAllBlink.Interval = 450;
            _storeAllBlink.Tick += delegate
            {
                if (_chkStoreAll == null || _chkStoreAll.IsDisposed) { _storeAllBlink.Stop(); return; }
                _storeAllPhase = !_storeAllPhase;
                _chkStoreAll.ForeColor = _storeAllPhase
                    ? Color.FromArgb(200, 30, 30)
                    : Color.FromArgb(230, 140, 0);
            };
            _storeAllBlink.Start();
        }

        void StartStoreBlink()
        {
            if (_storeBlink != null) return;
            _storeBlink = new Timer();
            _storeBlink.Interval = 600;
            _storeBlink.Tick += delegate
            {
                if (_lblStoreTitle == null || _lblStoreTitle.IsDisposed) { _storeBlink.Stop(); return; }
                _storeBlinkOn = !_storeBlinkOn;
                _lblStoreTitle.ForeColor = _storeBlinkOn
                    ? Color.FromArgb(210, 40, 20)
                    : Color.FromArgb(170, 120, 30);
                // 不闪星号时用全角空格占位，保持和「★ 今日特供 ★」对齐
                string slogan = _lang.T("store.slogan");
                string tail = _lang.T("store.sloganTail") + _lang.T("store.sloganTail2");
                _lblStoreTitle.Text = _storeBlinkOn
                    ? "★ " + slogan + " ★ " + tail
                    : "　 " + slogan + " 　 " + tail;
            };
            _storeBlink.Start();
        }

        string _storeSelName;
        string _storeSelSlug;
        string _storeSelNation;
        int _storeSelPrice;
        Panel _storeSelCard;
        readonly Dictionary<string, Image> _storeImages = new Dictionary<string, Image>();

        Panel BuildStorePage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.store", 0, 0, width, 620);

            _lblStoreBalance = AddRawLabel(card, "", 16, 42, 210, Color.FromArgb(180, 30, 30),
                new Font(Font.FontFamily, 13f, FontStyle.Bold));
            _lblStoreBalance.AutoSize = false; _lblStoreBalance.Height = 26;

            _lblStoreVip = AddRawLabel(card, "VIP 0", 236, 42, 100, Color.FromArgb(120, 120, 120),
                new Font(Font.FontFamily, 12f, FontStyle.Bold));
            _lblStoreVip.AutoSize = false; _lblStoreVip.Height = 26;

            _lblStoreGold = AddRawLabel(card, "", 350, 46, 230, Color.Gray, null);
            _lblStoreGold.AutoSize = false; _lblStoreGold.Height = 20;

            _lblStoreTitle = AddRawLabel(card, "", 190, 10, 574, Color.FromArgb(160, 100, 20),
                new Font(Font.FontFamily, 13f, FontStyle.Bold));
            _lblStoreTitle.AutoSize = false; _lblStoreTitle.Height = 30;
            _lblStoreTitle.TextAlign = ContentAlignment.MiddleRight;
            _lblStoreTitle.BringToFront();

            var btnRecharge = new Button();
            _btnStoreRecharge = btnRecharge;
            btnRecharge.Location = new Point(16, 76);
            btnRecharge.Size = new Size(120, 30);
            btnRecharge.Text = _lang.T("store.recharge");
            btnRecharge.Click += delegate { StoreRecharge(); };
            card.Controls.Add(btnRecharge);

            var btnBuy = new Button();
            _btnStoreBuy = btnBuy;
            btnBuy.Location = new Point(146, 76);
            btnBuy.Size = new Size(120, 30);
            btnBuy.Text = _lang.T("store.buy");
            btnBuy.Click += delegate { StoreBuySelected(); };
            card.Controls.Add(btnBuy);

            _chkStoreAll = new CheckBox();
            _chkStoreAll.Location = new Point(16, 108);
            _chkStoreAll.Size = new Size(748, 28);
            _chkStoreAll.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
            _chkStoreAll.Text = "养服大佬特权！显示并可随意挑选全部金币车！";
            _chkStoreAll.CheckedChanged += delegate { RefreshStoreView(); };
            card.Controls.Add(_chkStoreAll);


            var btnRefresh = new Button();
            btnRefresh.Location = new Point(276, 76);
            btnRefresh.Size = new Size(100, 30);
            btnRefresh.Text = _lang.T("btn.refresh");
            btnRefresh.Click += delegate { FillStore(); };
            card.Controls.Add(btnRefresh);

            _lblStoreRank = AddRawLabel(card, "", 16, 574, width - 32, Color.FromArgb(120, 80, 20), null);
            _lblStoreRank.AutoSize = false; _lblStoreRank.Height = 20;

            _storeFlow = new FlowLayoutPanel();
            _storeFlow.Location = new Point(10, 170);
            _storeFlow.Size = new Size(width - 20, 402);
            _storeFlow.AutoScroll = true;
            _storeFlow.FlowDirection = FlowDirection.LeftToRight;
            _storeFlow.WrapContents = true;
            _storeFlow.BackColor = Color.FromArgb(250, 250, 252);
            card.Controls.Add(_storeFlow);

            _storeAllList = new ListBox();
            _storeAllList.Location = new Point(10, 170);
            _storeAllList.Size = new Size(width - 20, 402);
            _storeAllList.Visible = false;
            _storeAllList.Font = new Font("微软雅黑", 10f);
            _storeAllList.IntegralHeight = false;
            _storeAllList.SelectedIndexChanged += delegate
            {
                int i = _storeAllList.SelectedIndex;
                if (i < 0 || i >= _storeAll.Count) return;
                if (i < _storeAllOwned.Count && _storeAllOwned[i])
                {
                    _storeSelName = null; _storeSelSlug = null; _storeSelNation = null; _storeSelCard = null;
                    return;
                }
                var t = _storeAll[i];
                _storeSelName = t.Name;
                _storeSelSlug = t.Slug;
                _storeSelNation = t.Nation;
                _storeSelPrice = StorePrice(t);
                _storeSelCard = null;
            };
            _storeAllList.DoubleClick += delegate { StoreBuySelected(); };
            card.Controls.Add(_storeAllList);

            _storeFilter = new Panel();
            _storeFilter.Location = new Point(10, 140);
            _storeFilter.Size = new Size(width - 20, 30);
            _storeFilter.Visible = false;
            card.Controls.Add(_storeFilter);

            _lblStoreAllCount = AddRawLabel(_storeFilter, "", 560, 3, 190, Color.FromArgb(120, 80, 20),
                new Font(Font.FontFamily, 8.5f, FontStyle.Bold));
            _lblStoreAllCount.TextAlign = ContentAlignment.MiddleRight;

            var fl = new Label();
            fl.Text = "筛选";
            fl.Location = new Point(0, 6);
            fl.Size = new Size(34, 20);
            _storeFilter.Controls.Add(fl);

            _storeSearch = new TextBox();
            _storeSearch.Location = new Point(36, 3);
            _storeSearch.Size = new Size(130, 24);
            _storeSearch.TextChanged += delegate { if (_storeAllList.Visible) FillStoreAll(); };
            _storeFilter.Controls.Add(_storeSearch);

            _storeTier = new ComboBox();
            _storeTier.Location = new Point(174, 3);
            _storeTier.Size = new Size(70, 24);
            _storeTier.DropDownStyle = ComboBoxStyle.DropDownList;
            _storeTier.Items.Add("全部等级");
            for (int i = 1; i <= 11; i++) _storeTier.Items.Add("T" + i);
            _storeTier.SelectedIndex = 0;
            _storeTier.SelectedIndexChanged += delegate { if (_storeAllList.Visible) FillStoreAll(); };
            _storeFilter.Controls.Add(_storeTier);

            _storeType = new ComboBox();
            _storeType.Location = new Point(252, 3);
            _storeType.Size = new Size(100, 24);
            _storeType.DropDownStyle = ComboBoxStyle.DropDownList;
            _storeType.Items.AddRange(new object[] { "全部车种", "轻型坦克", "中型坦克", "重型坦克", "自行反坦克炮", "自行火炮" });
            _storeType.SelectedIndex = 0;
            _storeType.SelectedIndexChanged += delegate { if (_storeAllList.Visible) FillStoreAll(); };
            _storeFilter.Controls.Add(_storeType);

            _storeNation = new ComboBox();
            _storeNation.Location = new Point(360, 3);
            _storeNation.Size = new Size(100, 24);
            _storeNation.DropDownStyle = ComboBoxStyle.DropDownList;
            _storeNation.Items.AddRange(new object[] { "全部国家", "中国", "苏联", "美国", "德国", "法国", "英国", "日本", "捷克", "波兰", "瑞典", "意大利" });
            _storeNation.SelectedIndex = 0;
            _storeNation.SelectedIndexChanged += delegate { if (_storeAllList.Visible) FillStoreAll(); };
            _storeFilter.Controls.Add(_storeNation);

            var btnClearFilter = new Button();
            btnClearFilter.Location = new Point(470, 2);
            btnClearFilter.Size = new Size(80, 26);
            btnClearFilter.Text = "清空筛选";
            btnClearFilter.Click += delegate
            {
                _storeSearch.Text = "";
                _storeTier.SelectedIndex = 0;
                _storeType.SelectedIndex = 0;
                _storeNation.SelectedIndex = 0;
                FillStoreAll();
            };
            _storeFilter.Controls.Add(btnClearFilter);

            _lblStoreNote = AddRawLabel(card, _lang.T("store.note"), 16, 604, width - 32, Color.Gray, null);

            ApplyRandomStoreColors();
            return page;
        }

        long _storeGoldAtStart = -1;

        void RefreshStoreGold()
        {
            try
            {
                string p = PlayerDataPath;
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) { _storeGoldAtStart = 0; return; }
                _storeGoldAtStart = ReadJsonNumber(File.ReadAllText(p, System.Text.Encoding.UTF8), "gold", 0);
            }
            catch { _storeGoldAtStart = 0; }
            UpdateStoreLabels();
        }

        long StoreGoldLeft()
        {
            long saveGold = 0;
            try
            {
                string p = PlayerDataPath;
                if (!string.IsNullOrEmpty(p) && File.Exists(p))
                    saveGold = ReadJsonNumber(File.ReadAllText(p, System.Text.Encoding.UTF8), "gold", 0);
            }
            catch { }
            _storeGoldAtStart = saveGold;
            return saveGold;
        }


        static Dictionary<string, string> _iconPkgIndex;
        static readonly Dictionary<string, System.IO.Compression.ZipArchive> _iconZips =
            new Dictionary<string, System.IO.Compression.ZipArchive>();

        /// <summary>图标在 gui*.pkg 里，单独建个小索引（3D 的索引只扫 vehicles_level_*）。</summary>
        static void BuildIconIndex(string gameRoot)
        {
            if (_iconPkgIndex != null && _iconPkgIndex.Count > 0) return;
            _iconPkgIndex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string dir = Path.Combine(Path.Combine(gameRoot, "res"), "packages");
                if (!Directory.Exists(dir)) return;
                foreach (string pkg in Directory.GetFiles(dir, "gui*.pkg"))
                {
                    try
                    {
                        var fs = new FileStream(pkg, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Read);
                        _iconZips[pkg] = zip;
                        foreach (var e in zip.Entries)
                        {
                            string key = e.FullName.Replace('\\', '/').ToLowerInvariant();
                            if (!_iconPkgIndex.ContainsKey(key)) _iconPkgIndex[key] = pkg;
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        static Image LoadIcon(string gameRoot, string rel)
        {
            try
            {
                BuildIconIndex(gameRoot);
                string key = rel.Replace('\\', '/').ToLowerInvariant();
                string pkg;
                if (!_iconPkgIndex.TryGetValue(key, out pkg)) return null;

                var zip = _iconZips[pkg];
                var entry = zip.GetEntry(rel);
                if (entry == null)
                {
                    foreach (var e in zip.Entries)
                        if (string.Equals(e.FullName.Replace('\\', '/'), key, StringComparison.OrdinalIgnoreCase))
                        { entry = e; break; }
                }
                if (entry == null) return null;
                using (var s = entry.Open())
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    ms.Position = 0;
                    return Image.FromStream(ms);
                }
            }
            catch { return null; }
        }

        Image StoreTankImage(TankEntry t)
        {
            if (t == null || string.IsNullOrEmpty(t.Slug)) return null;
            Image img;
            if (_storeImages.TryGetValue(t.Slug, out img)) return img;

            try
            {
                string root = GameDir;
                if (!string.IsNullOrEmpty(root))
                {
                    string rel = "gui/maps/icons/vehicle/420x307/" + t.Slug.ToLowerInvariant() + ".png";
                    img = LoadIcon(root, rel);
                }
            }
            catch { img = null; }

            // 只缓存成功的图：页面构建时游戏目录可能还没准备好
            if (img != null) _storeImages[t.Slug] = img;
            return img;
        }

        HashSet<string> GetStoreOwned()
        {
            var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string root = GameDir;
                if (!string.IsNullOrEmpty(root))
                {
                    string vp = Path.Combine(root, "oh2_vehicles.json");
                    if (File.Exists(vp))
                    {
                        var o = Json.Parse(File.ReadAllText(vp, System.Text.Encoding.UTF8)) as System.Collections.IDictionary;
                        if (o != null && o.Contains("owned"))
                        {
                            var arr = o["owned"] as System.Collections.IList;
                            if (arr != null)
                                foreach (var it in arr)
                                {
                                    var d = it as System.Collections.IDictionary;
                                    if (d == null) continue;
                                    if (d.Contains("userString") && d["userString"] != null) owned.Add(Convert.ToString(d["userString"]));
                                }
                        }
                    }
                }
            }
            catch { }
            foreach (string s in (_settings.StoreBought ?? "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                owned.Add(s.Trim());
            return owned;
        }

        List<TankEntry> GetStorePool()
        {
            EnsureTanksLoaded();
            var owned = GetStoreOwned();
            var pool = new List<TankEntry>();
            foreach (var t in _tanks)
                if (t.Gold && !owned.Contains(t.Name) && !IsCrashTank(t.Name)) pool.Add(t);
            return pool;
        }

        void RefreshStoreView()
        {
            if (_chkStoreAll != null && _chkStoreAll.Checked)
            {
                if (_btnStoreBuy != null) _btnStoreBuy.Text = "免费领取";
                if (_lblStoreAllCount != null) _lblStoreAllCount.Visible = true;
                if (_storeFilter != null) _storeFilter.Visible = true;
                FillStoreAll();
            }
            else
            {
                if (_btnStoreBuy != null) _btnStoreBuy.Text = _lang.T("store.buy");
                if (_lblStoreAllCount != null) _lblStoreAllCount.Visible = false;
                if (_storeFilter != null) _storeFilter.Visible = false;
                if (_storeAllList != null) _storeAllList.Visible = false;
                if (_storeFlow != null) _storeFlow.Visible = true;
                FillStore();
            }
        }

        void FillStoreAll()
        {
            if (_storeAllList == null) return;
            EnsureTanksLoaded();
            var owned = GetStoreOwned();
            var pool = new List<TankEntry>();
            var ownedFlags = new List<bool>();
            foreach (var t in _tanks)
            {
                if (!t.Gold) continue;
                if (IsCrashTank(t.Name)) continue;
                pool.Add(t);
                ownedFlags.Add(owned.Contains(t.Name));
            }
            int wantTier = _storeTier == null ? 0 : _storeTier.SelectedIndex;
            string wantType = _storeType == null ? "" : Convert.ToString(_storeType.SelectedItem);
            string wantNation = _storeNation == null ? "" : Convert.ToString(_storeNation.SelectedItem);
            string search = _storeSearch == null ? "" : _storeSearch.Text.Trim();
            var filtered = new List<TankEntry>();
            var filteredOwned = new List<bool>();
            for (int pi = 0; pi < pool.Count; pi++)
            {
                var t = pool[pi];
                bool isOwned = ownedFlags[pi];
                if (wantTier > 0 && t.Tier != wantTier) continue;
                if (!string.IsNullOrEmpty(wantType) && wantType != "全部车种" && (t.Type ?? "").IndexOf(wantType, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!string.IsNullOrEmpty(wantNation) && wantNation != "全部国家" && (t.Nation ?? "") != wantNation) continue;
                if (!string.IsNullOrEmpty(search) && (t.Name ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                filtered.Add(t);
                filteredOwned.Add(isOwned);
            }
            int totalGold = pool.Count;
            int ownedGold = 0;
            foreach (bool isOwned in ownedFlags) if (isOwned) ownedGold++;
            if (_lblStoreAllCount != null)
                _lblStoreAllCount.Text = "已拥有 " + ownedGold + " / 共 " + totalGold + " 辆金币车";

            _storeAll = filtered;
            _storeAllOwned = filteredOwned;
            if (_storeFlow != null) _storeFlow.Visible = false;
            _storeAllList.Visible = true;
            _storeAllList.BeginUpdate();
            _storeAllList.Items.Clear();
            for (int fi = 0; fi < filtered.Count; fi++)
            {
                var t = filtered[fi];
                string suffix = _storeAllOwned[fi] ? "（已拥有）" : "    免费领取";
                _storeAllList.Items.Add(string.Format("{0}    T{1}  {2}    {3}", t.Name, t.Tier, t.Type, suffix));
            }
            _storeAllList.EndUpdate();
            _storeSelName = null; _storeSelSlug = null; _storeSelNation = null; _storeSelCard = null;
            if (_lblStoreTitle != null)
                _lblStoreTitle.Text = "全部金币车（" + filtered.Count + "）· 免费领取";
            UpdateStoreLabels();
        }

        void FillStore()
        {
            if (_storeFlow == null) return;
            if (_chkStoreAll != null && _chkStoreAll.Checked)
            {
                FillStoreAll();
                return;
            }
            var pool = GetStorePool();

            _storeFlow.SuspendLayout();
            foreach (Control c in _storeFlow.Controls) c.Dispose();
            _storeFlow.Controls.Clear();
            _storeSelName = null; _storeSelSlug = null; _storeSelNation = null; _storeSelCard = null;

            if (pool.Count == 0)
            {
                // 所有金币车都到手了：标题固定显示称号，停止闪烁
                if (_storeBlink != null) _storeBlink.Stop();
                _lblStoreTitle.ForeColor = Color.FromArgb(190, 120, 20);
                _lblStoreTitle.Text = _lang.T("store.tycoon");

                var done = new Label();
                done.Text = _lang.T("store.allDone");
                done.AutoSize = false;
                done.Size = new Size(700, 80);
                done.Margin = new Padding(16, 30, 16, 10);
                done.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
                done.ForeColor = Color.FromArgb(150, 90, 20);
                done.TextAlign = ContentAlignment.MiddleCenter;
                _storeFlow.Controls.Add(done);

                _storeFlow.ResumeLayout();
                UpdateStoreLabels();
                return;
            }

            // 有车在售：恢复闪烁
            ApplyRandomStoreColors();

            if (_chkStoreAll != null && _chkStoreAll.Checked)
            {
                foreach (var t in pool)
                    _storeFlow.Controls.Add(BuildStoreCard(t));
            }
            else
            {
                int seed = DateTime.Today.DayOfYear * 37 + DateTime.Today.Year;
                var picked = new HashSet<int>();
                int want = Math.Min(8, pool.Count);
                for (int i = 0; i < want * 3 && picked.Count < want; i++)
                    picked.Add((seed + i * 17) % pool.Count);

                foreach (int idx in picked)
                    _storeFlow.Controls.Add(BuildStoreCard(pool[idx]));
            }

            _storeFlow.ResumeLayout();
            if (_lblStoreTitle != null && string.IsNullOrEmpty(_lblStoreTitle.Text))
                _lblStoreTitle.Text = _lang.T("store.slogan");

            UpdateStoreLabels();
        }

        static bool IsCrashTank(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("WT 12", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("无名", StringComparison.Ordinal) >= 0
                || name.IndexOf("雪绒花", StringComparison.Ordinal) >= 0;
        }

        int StorePrice(TankEntry t)
        {
            return 20 + t.Tier * 22 + (t.Id % 6) * 5;
        }

        Panel BuildStoreCard(TankEntry t)
        {
            // 价格：等级基础价 + 按车辆 id 的小幅浮动（同一天同一台车价格固定）
            int price = StorePrice(t);
            int left = 1 + ((t.Id * 131 + DateTime.Today.DayOfYear * 17) % 300);

            var card = new Panel();
            card.Size = new Size(340, 212);
            card.Margin = new Padding(6);
            card.BackColor = Color.White;
            card.BorderStyle = BorderStyle.FixedSingle;
            card.Cursor = Cursors.Hand;

            var pic = new PictureBox();
            pic.Location = new Point(1, 1);
            pic.Size = new Size(336, 150);
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            pic.BackColor = Color.FromArgb(32, 34, 38);
            Image img = StoreTankImage(t);
            if (img != null) pic.Image = img;
            card.Controls.Add(pic);

            var name = new Label();
            name.Text = t.Name;
            name.Location = new Point(10, 156);
            name.Size = new Size(230, 20);
            name.Font = new Font(Font.FontFamily, 10f, FontStyle.Bold);
            name.ForeColor = Color.FromArgb(40, 44, 52);
            card.Controls.Add(name);

            var priceLabel = new Label();
            priceLabel.Text = "¥ " + price;
            priceLabel.Location = new Point(10, 180);
            priceLabel.Size = new Size(120, 22);
            priceLabel.Font = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);
            priceLabel.ForeColor = Color.FromArgb(200, 60, 30);
            card.Controls.Add(priceLabel);

            var tier = new Label();
            tier.Text = "T" + t.Tier + "  " + t.Type;
            tier.Location = new Point(210, 158);
            tier.Size = new Size(122, 18);
            tier.TextAlign = ContentAlignment.MiddleRight;
            tier.ForeColor = Color.Gray;
            card.Controls.Add(tier);

            var state = new Label();
            state.Text = _lang.T("store.onSaleLeft", left);
            state.Location = new Point(200, 180);
            state.Size = new Size(132, 20);
            state.TextAlign = ContentAlignment.MiddleRight;
            state.Font = new Font(Font.FontFamily, 8.25f, FontStyle.Regular);
            state.ForeColor = Color.FromArgb(20, 120, 40);
            card.Controls.Add(state);

            EventHandler select = delegate
            {
                if (_storeSelCard != null)
                {
                    _storeSelCard.BackColor = Color.White;
                    _storeSelCard.BorderStyle = BorderStyle.FixedSingle;
                }
                _storeSelCard = card;
                _storeSelName = t.Name;
                _storeSelSlug = t.Slug;
                _storeSelNation = t.Nation;
                _storeSelPrice = price;
                card.BackColor = Color.FromArgb(255, 248, 232);
                card.BorderStyle = BorderStyle.FixedSingle;
            };
            card.Click += select;
            pic.Click += select;
            name.Click += select;
            priceLabel.Click += select;
            tier.Click += select;
            state.Click += select;

            return card;
        }


        /// <summary>VIP 0-99：每累计充值 150 元升 1 级。</summary>
        int StoreVipLevel()
        {
            int lv = (int)(_settings.StoreRecharged / 150.0);
            if (lv < 0) lv = 0;
            if (lv > 99) lv = 99;
            return lv;
        }

        static Color StoreVipColor(int lv)
        {
            if (lv >= 75) return Color.FromArgb(200, 30, 30);
            if (lv >= 50) return Color.FromArgb(210, 120, 20);
            if (lv >= 30) return Color.FromArgb(140, 60, 180);
            if (lv >= 10) return Color.FromArgb(30, 100, 200);
            if (lv > 0) return Color.FromArgb(40, 150, 90);
            return Color.FromArgb(120, 120, 120);
        }

        string StoreVipProgress()
        {
            int lv = StoreVipLevel();
            if (lv >= 99) return "满级";
            double need = (lv + 1) * 150.0 - _settings.StoreRecharged;
            return "距 VIP" + (lv + 1) + " 还差 ¥" + need.ToString("0.00");
        }

        string StoreRankText()
        {
            double s = _settings.StoreRecharged;
            string[] names = { "平民车长", "青铜车长", "白银车长", "黄金车长", "钻石车长", "二雷大客户", "二雷终身VIP" };
            double[] need = { 0, 50, 200, 500, 1000, 2000, 5000 };

            int idx = 0;
            for (int i = 0; i < need.Length; i++) if (s >= need[i]) idx = i;
            string cur = names[idx];

            if (idx + 1 >= need.Length)
                return cur + "（已满级）   " + StoreVipProgress();

            double left = need[idx + 1] - s;
            return cur + "   " + StoreVipProgress() + "   距「" + names[idx + 1] + "」还差 ¥" + left.ToString("0.00");
        }

        void UpdateStoreLabels()
        {
            if (_lblStoreBalance == null) return;
            _lblStoreBalance.Text = _lang.T("store.balance", _settings.StoreBalance.ToString("0.00"));
            _lblStoreGold.Text = _lang.T("store.goldLeft", StoreGoldLeft());
            if (_lblStoreVip != null)
            {
                int vip = StoreVipLevel();
                _lblStoreVip.Text = "VIP " + vip;
                _lblStoreVip.ForeColor = StoreVipColor(vip);
            }
            if (_lblStoreRank != null)
                _lblStoreRank.Text = _lang.T("store.rankLine", _settings.StoreRecharged.ToString("0.00"), StoreRankText());
        }

        void StoreRecharge()
        {
            var dlg = new Form();
            dlg.Text = _lang.T("store.recharge");
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MinimizeBox = false;
            dlg.MaximizeBox = false;
            dlg.ClientSize = new Size(360, 210);
            dlg.BackColor = Color.FromArgb(250, 250, 252);

            var tip = new Label();
            tip.Text = "点击金额直接到账（演示，不扣金币）";
            tip.Location = new Point(16, 14);
            tip.Size = new Size(330, 24);
            tip.ForeColor = Color.FromArgb(90, 75, 55);
            dlg.Controls.Add(tip);

            int[] amounts = { 10, 50, 100, 300, 648, 2000 };
            for (int i = 0; i < amounts.Length; i++)
            {
                int amount = amounts[i];
                var btn = new Button();
                btn.Text = "+" + amount;
                btn.Size = new Size(100, 42);
                btn.Location = new Point(16 + (i % 3) * 110, 50 + (i / 3) * 54);
                btn.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
                btn.BackColor = Color.FromArgb(255, 238, 180);
                btn.Click += delegate
                {
                    _settings.StoreBalance += amount;
                    _settings.StoreRecharged += amount;
                    _settings.Save();
                    UpdateStoreLabels();
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };
                dlg.Controls.Add(btn);
            }

            var close = new Button();
            close.Text = _lang.T("dialog.cancel");
            close.Location = new Point(260, 166);
            close.Size = new Size(84, 28);
            close.DialogResult = DialogResult.Cancel;
            dlg.Controls.Add(close);
            dlg.CancelButton = close;

            dlg.ShowDialog(this);
            UpdateStoreLabels();
        }

        void StoreBuySelected()
        {
            if (string.IsNullOrEmpty(_storeSelName))
            {
                MessageBox.Show(this, _lang.T("store.pickOne"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool freeAll = _chkStoreAll != null && _chkStoreAll.Checked;
            int price = _storeSelPrice;
            if (!freeAll)
            {
                if (_settings.StoreBalance < price)
                {
                    MessageBox.Show(this, _lang.T("store.notEnough", price), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _settings.StoreBalance -= price;
            }
            string name = _storeSelName;
            _settings.StoreBought = string.IsNullOrEmpty(_settings.StoreBought) ? name : _settings.StoreBought + "," + name;
            _settings.Save();

            bool granted = StoreGrantVehicle(_storeSelNation, _storeSelSlug);
            try { RefreshStoreView(); } catch { }

            MessageBox.Show(this, _lang.T(granted ? "store.boughtGrant" : "store.bought", name),
                _lang.T("dialog.info"), MessageBoxButtons.OK, MessageBoxIcon.Information);

            _lblStoreTitle.Text = "";
            FillStore();
        }

        bool StoreGrantVehicle(string nation, string slug)
        {
            if (string.IsNullOrEmpty(slug)) return false;
            try
            {
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return false;

                string prefix = NationPrefix(nation);
                string typeName = string.IsNullOrEmpty(prefix) ? slug : prefix + ":" + slug;

                string dir = Path.Combine(Path.Combine(root, "mods"), "configs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "oh2_grant.json");

                var list = new List<string>();
                if (File.Exists(path))
                {
                    try
                    {
                        object parsed = Json.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8));
                        var arr = parsed as System.Collections.IList;
                        if (arr != null)
                            foreach (object o in arr)
                                if (o != null && o.ToString().Length > 0) list.Add(o.ToString());
                    }
                    catch { }
                }

                foreach (string s in list)
                    if (string.Equals(s, typeName, StringComparison.OrdinalIgnoreCase)) return true;

                list.Add(typeName);
                var parts = new List<string>();
                foreach (string s in list) parts.Add("\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
                File.WriteAllText(path, "[" + string.Join(",", parts.ToArray()) + "]",
                    new System.Text.UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }
    }
}
