// MainForm.TankBook.cs - 坦克图鉴
//
// 数据来自「坦克知识库」App 的数据库，已导出成 tankdb\tanks.json（565 台）
// 和 tankdb\modules.json（每台车的火炮/炮塔/车体/发动机/履带/电台）。
// 图标在 tankdb\icons\<slug>.jpg（从游戏 gui-part*.pkg 里提取的车辆图标）。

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
        class TankEntry
        {
            public int Id;
            public string Name = "";
            public string Short = "";
            public string Nation = "";
            public string Type = "";
            public string Slug = "";
            public string Descr = "";
            public int Tier;
            public double Hp, Speed, SpeedBack, ArmorF, ArmorS, ArmorB, Weight, Price;
            public bool Gold;
            public System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> Modules;

            public override string ToString() { return Line(); }

            public string Line()
            {
                return "T" + Tier + "  " + Nation + "  " + Name;
            }
        }

        /// <summary>双缓冲的 ListBox：自绘 + 定时器重绘时不闪。</summary>
        class BufferedListBox : ListBox
        {
            public BufferedListBox()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
                UpdateStyles();
            }
        }

        class ModuleItem
        {
            public string Name = "";
            public int Level;
            public readonly List<string> Stats = new List<string>();
        }

        List<TankEntry> _tanks;
        Dictionary<int, Dictionary<string, List<ModuleItem>>> _modules;

        class GunStat
        {
            public string Name = "";
            public double Pierce, Damage, Reload, Aim, Speed;
        }

        Dictionary<string, List<GunStat>> _gunStats;
        Dictionary<string, GunStat> _gunStatByName;
        readonly Dictionary<string, Image> _tankIconCache = new Dictionary<string, Image>();
        Image _coinSheet;

        ListBox _tankList;
        TextBox _tankSearch, _tankDetail;
        Label _tankCount;
        PictureBox _tankPic;
        ComboBox _tankNation, _tankType, _tankTier, _tankGold;
        TankEntry _selectedTank;
        Button _tankOverviewBtn;

        Panel BuildTankBookPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.tankbook", 0, 0, width, 640);

            // ---- 第一行：搜索 + 三个筛选 ----
            AddRawLabel(card, _lang.T("tankbook.fSearch"), 16, 30, 196, Color.Gray, null);
            AddRawLabel(card, _lang.T("tankbook.fNation"), 216, 30, 100, Color.Gray, null);
            AddRawLabel(card, _lang.T("tankbook.fType"), 324, 30, 110, Color.Gray, null);
            AddRawLabel(card, _lang.T("tankbook.fTier"), 442, 30, 80, Color.Gray, null);
            AddRawLabel(card, _lang.T("tankbook.fGold"), 530, 30, 90, Color.Gray, null);
            _tankSearch = new TextBox();
            _tankSearch.Location = new Point(16, 50);
            _tankSearch.Size = new Size(150, 23);
            _tankSearch.TextChanged += delegate { FillTankList(); };
            card.Controls.Add(_tankSearch);

            _tankNation = AddFilterBox(card, 216, 50, 100);
            _tankType = AddFilterBox(card, 324, 50, 110);
            _tankTier = AddFilterBox(card, 442, 50, 80);
            _tankGold = AddFilterBox(card, 530, 50, 90);

            _tankCount = AddRawLabel(card, "", 630, 53, 140, Color.Gray, null);

            // 图鉴补全：从游戏导出全部车型
            BuildTankImportButton(card, 630, 78, 140);

            // ---- 左侧列表 ----
            _tankList = new BufferedListBox();
            _tankList.Location = new Point(16, 90);
            _tankList.Size = new Size(330, 524);
            _tankList.IntegralHeight = false;
            _tankList.DrawMode = DrawMode.OwnerDrawFixed;
            _tankList.ItemHeight = 42;
            _tankList.DrawItem += DrawTankRow;
            _tankList.SelectedIndexChanged += delegate { ShowTankDetail(); };
            card.Controls.Add(_tankList);

            // ---- 右侧：小图 + 模块按钮 + 详情 ----
            _tankPic = new PictureBox();
            _tankPic.Location = new Point(360, 90);
            _tankPic.Size = new Size(160, 120);
            _tankPic.SizeMode = PictureBoxSizeMode.StretchImage;
            _tankPic.BackColor = Color.White;
            _tankPic.BorderStyle = BorderStyle.FixedSingle;
            card.Controls.Add(_tankPic);

            string[] modes = { "guns", "turrets", "hull", "engines", "chassis", "radios" };
            string[] modeKeys = { "tankbook.gun", "tankbook.turret", "tankbook.hull",
                                  "tankbook.engine", "tankbook.track", "tankbook.radio" };
            for (int row = 0; row < 2; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    int i = row * 3 + col;
                    var btn = new Button();
                    btn.Location = new Point(360 + col * 124, 220 + row * 34);
                    btn.Size = new Size(118, 28);
                    btn.Name = "tankModBtn" + i;
                    btn.Text = _lang.T(modeKeys[i]);
                    string mode = modes[i];
                    btn.Click += delegate { ShowModule(mode); };
                    card.Controls.Add(btn);
                }
            }

            _tankOverviewBtn = new Button();
            var btnOverview = _tankOverviewBtn;
            btnOverview.Location = new Point(360, 288);
            btnOverview.Size = new Size(118, 28);
            btnOverview.Text = _lang.T("tankbook.overview");
            btnOverview.Click += delegate { ShowTankDetail(); };

            var btn3D = new Button();
            btn3D.Location = new Point(360 + 124, 288);
            btn3D.Size = new Size(118, 28);
            btn3D.Text = _lang.T("tankbook.view3d");
            btn3D.Click += delegate { ShowTankModel3D(_selectedTank); };
            if (_tankList != null && _tankList.Tag == null)
            {
                _tankList.Tag = "3d-hooked";
                _tankList.DoubleClick += delegate { ShowTankModel3D(_selectedTank); };
            }
            card.Controls.Add(btn3D);
            card.Controls.Add(btnOverview);

            _tankDetail = new TextBox();
            _tankDetail.Location = new Point(360, 324);
            _tankDetail.Size = new Size(width - 380, 290);
            _tankDetail.Multiline = true;
            _tankDetail.ReadOnly = true;
            _tankDetail.ScrollBars = ScrollBars.Vertical;
            _tankDetail.BackColor = Color.White;
            card.Controls.Add(_tankDetail);


            page.Resize += delegate { ResizeTankLayout(); };

            return page;
        }

        ComboBox AddFilterBox(Control parent, int x, int y, int w)
        {
            var box = new ComboBox();
            box.Location = new Point(x, y);
            box.Size = new Size(w, 23);
            box.DropDownStyle = ComboBoxStyle.DropDownList;
            box.SelectedIndexChanged += delegate { FillTankList(); };
            parent.Controls.Add(box);
            return box;
        }

        void EnsureTanksLoaded()
        {
            if (_tanks != null) return;
            _tanks = new List<TankEntry>();

            try
            {
                string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "tanks.json");
                if (!File.Exists(path)) return;

                object parsed = Json.Parse(File.ReadAllText(path, Encoding.UTF8));
                var rows = parsed as IEnumerable;
                if (rows == null) return;

                foreach (object row in rows)
                {
                    var d = row as IDictionary<string, object>;
                    if (d == null) continue;

                    var t = new TankEntry();
                    t.Id = TBInt(d, "id");
                    t.Name = TBStr(d, "name");
                    t.Short = TBStr(d, "short");
                    t.Nation = TBStr(d, "nation");
                    t.Type = TBStr(d, "type");
                    t.Slug = TBStr(d, "slug");
                    t.Descr = TBStr(d, "descr");
                    t.Tier = TBInt(d, "tier");
                    t.Hp = TBNum(d, "hp");
                    t.Speed = TBNum(d, "speed");
                    t.SpeedBack = TBNum(d, "speedBack");
                    t.ArmorF = TBNum(d, "armorFront");
                    t.ArmorS = TBNum(d, "armorSide");
                    t.ArmorB = TBNum(d, "armorBack");
                    t.Weight = TBNum(d, "weight");
                    t.Price = TBNum(d, "price");
                    string goldText = TBStr(d, "gold");
                    t.Gold = goldText == "True" || goldText == "true";
                    _tanks.Add(t);
                }

                // 游戏导出的补充车型（tankdb\tanks_extra.json）
                string extraPath = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "tanks_extra.json");
                if (File.Exists(extraPath))
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var x in _tanks) seen.Add(x.Slug);

                    var extraRows = Json.Parse(File.ReadAllText(extraPath, Encoding.UTF8)) as IEnumerable;
                    if (extraRows != null)
                        foreach (object row in extraRows)
                        {
                            var d = row as IDictionary<string, object>;
                            if (d == null) continue;
                            string slug = TBStr(d, "slug");
                            if (slug.Length == 0 || seen.Contains(slug)) continue;
                            seen.Add(slug);

                            var t = new TankEntry();
                            t.Id = TBInt(d, "id");
                            t.Name = TBStr(d, "name");
                            t.Short = TBStr(d, "short");
                            t.Nation = TBStr(d, "nation");
                            t.Type = TBStr(d, "type");
                            t.Slug = TBStr(d, "slug");
                            t.Descr = TBStr(d, "descr");
                            t.Tier = TBInt(d, "tier");
                            t.Hp = TBNum(d, "hp");
                            t.Speed = TBNum(d, "speed");
                            t.SpeedBack = TBNum(d, "speedBack");
                            t.ArmorF = TBNum(d, "armorFront");
                            t.ArmorS = TBNum(d, "armorSide");
                            t.ArmorB = TBNum(d, "armorBack");
                            t.Weight = TBNum(d, "weight");
t.Price = TBNum(d, "price");
                            string g2 = TBStr(d, "gold");
                            t.Gold = g2 == "True" || g2 == "true";

                            object modsObj;
                            if (d.TryGetValue("modules", out modsObj))
                            {
                                var md = modsObj as IDictionary<string, object>;
                                if (md != null)
                                {
                                    t.Modules = new Dictionary<string, List<string>>();
                                    foreach (var kv in md)
                                    {
                                        var arr = kv.Value as IEnumerable;
                                        var names = new List<string>();
                                        if (arr != null)
                                            foreach (object o in arr)
                                            {
                                                string s2 = Convert.ToString(o);
                                                if (!string.IsNullOrEmpty(s2)) names.Add(s2);
                                            }
                                        if (names.Count > 0) t.Modules[kv.Key] = names;
                                    }
                                }
                            }

                            _tanks.Add(t);
                        }
                }
            }
            catch { }
        }

        static string TBStr(IDictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return "";
            if (v is JsonNumber) return ((JsonNumber)v).Value.ToString("0.##");
            return Convert.ToString(v);
        }

        static int TBInt(IDictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return 0;
            if (v is JsonNumber) return (int)((JsonNumber)v).Value;
            int n; return int.TryParse(Convert.ToString(v), out n) ? n : 0;
        }

        static double TBNum(IDictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return 0;
            if (v is JsonNumber) return ((JsonNumber)v).Value;
            double f; return double.TryParse(Convert.ToString(v), out f) ? f : 0;
        }

        void FillFilterBoxes()
        {
            var nations = new SortedSet<string>();
            var types = new SortedSet<string>();
            var tiers = new SortedSet<int>();
            foreach (var t in _tanks)
            {
                if (t.Nation.Length > 0) nations.Add(t.Nation);
                if (t.Type.Length > 0) types.Add(t.Type);
                tiers.Add(t.Tier);
            }

            _tankNation.Items.Add(_lang.T("tankbook.all"));
            foreach (string s in nations) _tankNation.Items.Add(s);
            _tankType.Items.Add(_lang.T("tankbook.all"));
            foreach (string s in types) _tankType.Items.Add(s);
            _tankTier.Items.Add(_lang.T("tankbook.all"));
            foreach (int tier in tiers) _tankTier.Items.Add(tier + " 级");

            _tankNation.SelectedIndex = 0;
            _tankType.SelectedIndex = 0;
            _tankTier.SelectedIndex = 0;

            _tankGold.Items.Add(_lang.T("tankbook.all"));
            _tankGold.Items.Add(_lang.T("tankbook.goldOnly"));
            _tankGold.Items.Add(_lang.T("tankbook.silverOnly"));
            _tankGold.SelectedIndex = 0;
        }


        HashSet<string> _playedTankNames;

        /// <summary>从 oh2_battle_log.json 里收集打过的车名。</summary>
        bool HasPlayedTank(TankEntry t)
        {
            if (_playedTankNames == null)
            {
                _playedTankNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string path = BattleLogPath;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IList;
                        if (root != null)
                        {
                            foreach (var row in root)
                            {
                                var d = row as IDictionary<string, object>;
                                if (d == null) continue;
                                object v;
                                if (!d.TryGetValue("vehicle", out v) || v == null) continue;
                                string name = Convert.ToString(v).Trim();
                                if (name.Length > 0) _playedTankNames.Add(name);
                            }
                        }
                    }
                }
                catch { }
            }

            if (_playedTankNames.Count == 0) return false;
            if (_playedTankNames.Contains(t.Name)) return true;
            if (!string.IsNullOrEmpty(t.Short) && _playedTankNames.Contains(t.Short)) return true;
            return false;
        }

        void FillTankList()
        {
            if (_tankList == null) return;
            EnsureTanksLoaded();

            string needle = _tankSearch == null ? "" : _tankSearch.Text.Trim();
            string nation = (_tankNation == null || _tankNation.SelectedIndex <= 0) ? null : Convert.ToString(_tankNation.SelectedItem);
            string type = (_tankType == null || _tankType.SelectedIndex <= 0) ? null : Convert.ToString(_tankType.SelectedItem);
            string tierText = (_tankTier == null || _tankTier.SelectedIndex <= 0) ? null : Convert.ToString(_tankTier.SelectedItem);
            int goldFilter = (_tankGold == null) ? 0 : _tankGold.SelectedIndex;

            _tankList.BeginUpdate();
            _tankList.Items.Clear();
            int shown = 0;
            foreach (var t in _tanks)
            {
                if (nation != null && t.Nation != nation) continue;
                if (type != null && t.Type != type) continue;
                if (tierText != null && (t.Tier + " 级") != tierText) continue;
                if (_ckOnlyImported != null && _ckOnlyImported.Checked && !IsImportedTank(t)) continue;
                if (_ckOnlyUnplayed != null && _ckOnlyUnplayed.Checked && HasPlayedTank(t)) continue;
                if (goldFilter == 1 && !t.Gold) continue;
                if (goldFilter == 2 && t.Gold) continue;
                if (needle.Length > 0 &&
                    t.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Short.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Slug.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Nation.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    t.Type.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                _tankList.Items.Add(t);
                shown++;
            }
            _tankList.EndUpdate();

            if (_tankCount != null)
                _tankCount.Text = _lang.T("tankbook.count", shown, _tanks.Count);
            if (_tankList.Items.Count > 0 && _tankList.SelectedIndex < 0)
                _tankList.SelectedIndex = 0;
        }

        void ShowTankDetail()
        {
            if (_tankDetail == null) return;
            var t = _tankList == null ? null : _tankList.SelectedItem as TankEntry;
            _selectedTank = t;
            if (t == null)
            {
                _tankDetail.Text = "";
                if (_tankPic != null) _tankPic.Image = null;
                return;
            }

            if (_tankPic != null)
            {
                try { _tankPic.Image = TankIconImage(t); }
                catch { }
            }

            var sb = new StringBuilder();
            sb.AppendLine(t.Name + (t.Name == t.Short ? "" : "（" + t.Short + "）"));
            sb.AppendLine(new string('-', 40));
            sb.AppendLine("等级：" + t.Tier + " 级");
            sb.AppendLine("国家：" + t.Nation);
            sb.AppendLine("类型：" + t.Type);
            string acquire = t.Gold ? _lang.T("tankbook.goldTag") : _lang.T("tankbook.silverTag");
            if (IsImportedTank(t) && t.Price <= 1 && !t.Gold) acquire = _lang.T("tankbook.notBuyable");
            sb.AppendLine("获取：" + acquire);
            sb.AppendLine("内部代号：" + t.Slug);
            if (IsImportedTank(t))
                sb.AppendLine("数据来源：游戏导出（OH2 11.4）");
            sb.AppendLine();
            sb.AppendLine("血量：" + t.Hp.ToString("0"));
            sb.AppendLine("极速：前进 " + t.Speed.ToString("0") + " / 倒车 " + t.SpeedBack.ToString("0") + " km/h");
            sb.AppendLine("装甲：正面 " + t.ArmorF.ToString("0") + " / 侧面 " + t.ArmorS.ToString("0") + " / 后部 " + t.ArmorB.ToString("0") + " mm");
            sb.AppendLine("重量：" + (t.Weight > 0 ? t.Weight.ToString("0") + " kg" : "—"));
            if (t.Price > 1)
                sb.AppendLine("价格：" + t.Price.ToString("0"));
            else if (IsImportedTank(t) && t.Price <= 1)
                sb.AppendLine("价格：" + _lang.T("tankbook.notBuyable"));
            sb.AppendLine();
            if (t.Descr.Length > 0)
            {
                sb.AppendLine("【简介】");
                sb.AppendLine(t.Descr);
            }

            _tankDetail.Text = sb.ToString();
            _tankDetail.SelectionStart = 0;
            _tankDetail.SelectionLength = 0;
        }

        void EnsureModulesLoaded()
        {
            if (_modules != null) return;
            _modules = new Dictionary<int, Dictionary<string, List<ModuleItem>>>();

            try
            {
                string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "modules.json");
                if (!File.Exists(path)) return;

                var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                if (root == null) return;

                foreach (var pair in root)
                {
                    int tankId;
                    if (!int.TryParse(pair.Key, out tankId)) continue;
                    var tankDict = pair.Value as IDictionary<string, object>;
                    if (tankDict == null) continue;

                    var byMode = new Dictionary<string, List<ModuleItem>>();
                    foreach (var modePair in tankDict)
                    {
                        var list = new List<ModuleItem>();
                        var arr = modePair.Value as IEnumerable;
                        if (arr != null)
                        {
                            foreach (object row in arr)
                            {
                                var d = row as IDictionary<string, object>;
                                if (d == null) continue;
                                var item = new ModuleItem();
                                item.Name = TBStr(d, "name");
                                item.Level = TBInt(d, "level");
                                FormatModuleStats(modePair.Key, d, item);
                                list.Add(item);
                            }
                        }
                        byMode[modePair.Key] = list;
                    }
                    _modules[tankId] = byMode;
                }
            }
            catch { }
        }

        static string NormGunName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            // 去掉单位，避免 "76 mm" 和 "76mm" 差异
            return sb.ToString().Replace("mm", "").Replace("мм", "");
        }

        void EnsureGunStatsLoaded()
        {
            if (_gunStats != null) return;
            _gunStats = new Dictionary<string, List<GunStat>>();
            _gunStatByName = new Dictionary<string, GunStat>();
            try
            {
                string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "gun_stats.json");
                if (!File.Exists(path)) return;

                var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                if (root == null) return;

                foreach (var kv in root)
                {
                    var arr = kv.Value as IEnumerable;
                    if (arr == null) continue;
                    var rows = new List<GunStat>();
                    foreach (object o in arr)
                    {
                        var d = o as IDictionary<string, object>;
                        if (d == null) continue;
                        var g = new GunStat();
                        g.Name = TBStr(d, "name");
                        g.Pierce = TBNum(d, "pierce");
                        g.Damage = TBNum(d, "damage");
                        g.Reload = TBNum(d, "reload");
                        g.Aim = TBNum(d, "aim");
                        g.Speed = TBNum(d, "speed");
                        rows.Add(g);
                    }
                    if (rows.Count > 0) _gunStats[kv.Key.ToLowerInvariant()] = rows;
                }
            }
            catch { }
        }

        GunStat FindGunStat(TankEntry t, string gunName)
        {
            EnsureGunStatsLoaded();
            if (t == null || _gunStats == null) return null;

            List<GunStat> rows;
            if (!_gunStats.TryGetValue((t.Slug ?? "").ToLowerInvariant(), out rows)) return null;

            string key = NormGunName(gunName);
            foreach (var g in rows)
                if (NormGunName(g.Name) == key) return g;

            // 名字写法有差异时退一步：互相包含即算同一门炮
            if (key.Length >= 4)
            {
                foreach (var g in rows)
                {
                    string n = NormGunName(g.Name);
                    if (n.Length < 4) continue;
                    if (n.Contains(key) || key.Contains(n)) return g;
                }
            }
            return null;
        }

        void AppendExtraGuns(StringBuilder sb, TankEntry t, List<ModuleItem> shown)
        {
            EnsureGunStatsLoaded();
            if (t == null || _gunStats == null) return;

            List<GunStat> rows;
            if (!_gunStats.TryGetValue((t.Slug ?? "").ToLowerInvariant(), out rows)) return;

            var shownNames = new HashSet<string>();
            if (shown != null)
                foreach (var it in shown) shownNames.Add(NormGunName(it.Name));

            var extra = new List<GunStat>();
            foreach (var g in rows)
            {
                string key = NormGunName(g.Name);
                if (key.Length == 0 || shownNames.Contains(key)) continue;

                bool dup = false;
                foreach (string shownKey in shownNames)
                {
                    if (shownKey.Length < 4) continue;
                    if (shownKey.Contains(key) || key.Contains(shownKey)) { dup = true; break; }
                }
                if (!dup) extra.Add(g);
            }
            if (extra.Count == 0) return;

            sb.AppendLine("【游戏内实测补充】");
            foreach (var g in extra)
            {
                sb.AppendLine("· " + g.Name);
                sb.AppendLine("    穿深 " + g.Pierce.ToString("0") + " mm · 伤害 " + g.Damage.ToString("0") +
                              " · 装填 " + g.Reload.ToString("0.0") + " 秒 · 瞄准 " + g.Aim.ToString("0.0") +
                              " 秒 · 弹速 " + g.Speed.ToString("0") + " m/s");
            }
        }

        void FormatModuleStats(string mode, IDictionary<string, object> d, ModuleItem item)
        {
            switch (mode)
            {
                case "guns":
                    item.Stats.Add("装填 " + TBNum(d, "reload").ToString("0.0") + " 秒");
                    item.Stats.Add("瞄准 " + TBNum(d, "aim").ToString("0.0") + " 秒");
                    item.Stats.Add("散布 " + TBNum(d, "dispersion").ToString("0.00") + " m");
                    item.Stats.Add("备弹 " + TBNum(d, "ammo").ToString("0") + " 发");
                    if (TBNum(d, "clip") > 1) item.Stats.Add("弹夹 " + TBNum(d, "clip").ToString("0") + " 发");
                    break;
                case "turrets":
                    item.Stats.Add("装甲 " + TBNum(d, "armorF").ToString("0") + "/" + TBNum(d, "armorS").ToString("0") + "/" + TBNum(d, "armorB").ToString("0") + " mm");
                    item.Stats.Add("血量 " + TBNum(d, "hp").ToString("0"));
                    item.Stats.Add("转速 " + TBNum(d, "rotate").ToString("0") + " 度/秒");
                    item.Stats.Add("视野 " + TBNum(d, "vision").ToString("0") + " m");
                    item.Stats.Add("重量 " + TBNum(d, "weight").ToString("0") + " kg");
                    break;
                case "chassis":
                    item.Stats.Add("载重 " + TBNum(d, "load").ToString("0") + " kg");
                    item.Stats.Add("转速 " + TBNum(d, "rotate").ToString("0") + " 度/秒");
                    item.Stats.Add("重量 " + TBNum(d, "weight").ToString("0") + " kg");
                    item.Stats.Add("爬坡 " + TBNum(d, "climb").ToString("0") + " 度");
                    break;
                case "engines":
                    item.Stats.Add("功率 " + TBNum(d, "power").ToString("0") + " 马力");
                    item.Stats.Add("重量 " + TBNum(d, "weight").ToString("0") + " kg");
                    item.Stats.Add("类型 " + TBStr(d, "type"));
                    break;
                case "radios":
                    item.Stats.Add("通讯距离 " + TBNum(d, "distance").ToString("0") + " m");
                    item.Stats.Add("重量 " + TBNum(d, "weight").ToString("0") + " kg");
                    break;
            }
            double price = TBNum(d, "price");
            if (price > 0) item.Stats.Add("价格 " + price.ToString("0"));
        }

        static bool IsImportedTank(TankEntry t)
        {
            return t != null && t.Id >= 900000;
        }

        void ShowModule(string mode)
        {
            if (_tankDetail == null) return;
            if (_selectedTank == null) return;

            EnsureModulesLoaded();

            var sb = new StringBuilder();
            string titleKey = null;
            if (mode == "guns") titleKey = "tankbook.gun";
            else if (mode == "hull") titleKey = "tankbook.hull";
            else if (mode == "turrets") titleKey = "tankbook.turret";
            else if (mode == "chassis") titleKey = "tankbook.chassis";
            else if (mode == "engines") titleKey = "tankbook.engine";
            else if (mode == "radios") titleKey = "tankbook.radio";

            sb.AppendLine(_selectedTank.Name + " —— " + (titleKey == null ? "" : _lang.T(titleKey)));
            sb.AppendLine(new string('-', 40));

            if (mode == "hull")
            {
                sb.AppendLine("血量：" + _selectedTank.Hp.ToString("0"));
                sb.AppendLine("装甲：正面 " + _selectedTank.ArmorF.ToString("0") + " / 侧面 " + _selectedTank.ArmorS.ToString("0") + " / 后部 " + _selectedTank.ArmorB.ToString("0") + " mm");
                sb.AppendLine("重量：" + _selectedTank.Weight.ToString("0") + " kg");
                sb.AppendLine("极速：前进 " + _selectedTank.Speed.ToString("0") + " / 倒车 " + _selectedTank.SpeedBack.ToString("0") + " km/h");
                _tankDetail.Text = sb.ToString();
                _tankDetail.SelectionStart = 0;
                return;
            }

            Dictionary<string, List<ModuleItem>> byMode;
            List<ModuleItem> list = null;
            if (_modules != null && _modules.TryGetValue(_selectedTank.Id, out byMode))
                byMode.TryGetValue(mode, out list);

            if (list == null || list.Count == 0)
            {
                List<string> names = null;
                if (_selectedTank.Modules != null)
                {
                    _selectedTank.Modules.TryGetValue(mode, out names);
                    if (mode == "guns")
                    {
                        List<string> gs;
                        if (_selectedTank.Modules.TryGetValue("gunStats", out gs) && gs.Count > 0)
                            names = gs;
                    }
                    else if (mode == "turrets")
                    {
                        List<string> ts;
                        if (_selectedTank.Modules.TryGetValue("turretStats", out ts) && ts.Count > 0)
                            names = ts;
                    }
                    else if (mode == "chassis")
                    {
                        List<string> cs;
                        if (_selectedTank.Modules.TryGetValue("chassisStats", out cs) && cs.Count > 0)
                            names = cs;
                    }
                    else if (mode == "engines")
                    {
                        List<string> es;
                        if (_selectedTank.Modules.TryGetValue("engineStats", out es) && es.Count > 0)
                            names = es;
                    }
                    else if (mode == "radios")
                    {
                        List<string> rs;
                        if (_selectedTank.Modules.TryGetValue("radioStats", out rs) && rs.Count > 0)
                            names = rs;
                    }
                }

                if (names != null && names.Count > 0)
                {
                    sb.AppendLine(_lang.T("tankbook.moduleNamesOnly"));
                    foreach (string n in names) sb.AppendLine("· " + n);
                }
                else
                {
                    sb.AppendLine(IsImportedTank(_selectedTank)
                        ? _lang.T("tankbook.noModules")
                        : "（没有录入数据）");
                }
            }
            else
            {
                foreach (var item in list)
                {
                    sb.AppendLine("· " + item.Name + (item.Level > 0 ? "（" + item.Level + " 级）" : ""));

                    if (mode == "guns")
                    {
                        var gs = FindGunStat(_selectedTank, item.Name);
                        if (gs != null)
                            sb.AppendLine("    穿深 " + gs.Pierce.ToString("0") + " mm · 伤害 " + gs.Damage.ToString("0") +
                                          " · 弹速 " + gs.Speed.ToString("0") + " m/s");
                    }

                    foreach (string line in item.Stats)
                        sb.AppendLine("    " + line);
                    sb.AppendLine();
                }

                if (mode == "guns") AppendExtraGuns(sb, _selectedTank, list);
            }

            _tankDetail.Text = sb.ToString();
            _tankDetail.SelectionStart = 0;
            _tankDetail.SelectionLength = 0;
        }

        Image CoinSheet()
        {
            if (_coinSheet != null) return _coinSheet;
            try
            {
                string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "coin.png");
                if (File.Exists(path)) _coinSheet = Image.FromFile(path);
            }
            catch { }
            return _coinSheet;
        }

        string TankIconPath(TankEntry t)
        {
            if (t == null || string.IsNullOrEmpty(t.Slug)) return null;
            string dir = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "icons");
            string png = Path.Combine(dir, t.Slug.ToLowerInvariant() + ".png");
            if (File.Exists(png)) return png;
            return Path.Combine(dir, t.Slug.ToLowerInvariant() + ".jpg");
        }

        Image TankIconImage(TankEntry t)
        {
            string path = TankIconPath(t);
            if (path == null || !File.Exists(path))
                path = Path.Combine(Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "icons"), "_default.png");
            if (path == null) return null;
            Image cached;
            if (_tankIconCache.TryGetValue(path, out cached)) return cached;
            try
            {
                if (!File.Exists(path)) return null;
                var img = Image.FromFile(path);
                var cropped = CropWhiteBorder(img);
                if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    cropped = FlattenOnDark(cropped);
                _tankIconCache[path] = cropped;
                return cropped;
            }
            catch { return null; }
        }

        /// <summary>透明底 PNG 铺到深色底上，白底界面里才不会看成黑影。</summary>
        static Image FlattenOnDark(Image src)
        {
            var bmp = new Bitmap(src.Width, src.Height);
            using (var g = Graphics.FromImage(bmp))
            {
                using (var b = new SolidBrush(Color.FromArgb(20, 22, 26)))
                    g.FillRectangle(b, 0, 0, bmp.Width, bmp.Height);
                g.DrawImage(src, 0, 0, src.Width, src.Height);
            }
            return bmp;
        }

        /// <summary>图鉴自带的 jpg 四周有白边，裁掉后才填满展示框。</summary>
        static Image CropWhiteBorder(Image img)
        {
            var bmp = img as Bitmap;
            if (bmp == null) return img;

            int w = bmp.Width, h = bmp.Height;
            int minX = w, minY = h, maxX = -1, maxY = -1;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.A <= 8) continue;
                    if (c.R > 245 && c.G > 245 && c.B > 245) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            if (maxX < 0 || maxY < 0) return img;

            minX = Math.Max(0, minX - 2);
            minY = Math.Max(0, minY - 2);
            maxX = Math.Min(w - 1, maxX + 2);
            maxY = Math.Min(h - 1, maxY + 2);

            var rect = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
            if (rect.Width == w && rect.Height == h) return img;

            var outBmp = new Bitmap(rect.Width, rect.Height);
            using (var g = Graphics.FromImage(outBmp))
                g.DrawImage(bmp, new Rectangle(0, 0, rect.Width, rect.Height), rect, GraphicsUnit.Pixel);
            return outBmp;
        }

        void DrawTankRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _tankList.Items.Count) return;
            var t = _tankList.Items[e.Index] as TankEntry;
            if (t == null) return;

            e.DrawBackground();
            Image icon = TankIconImage(t);
            if (icon != null)
            {
                try { e.Graphics.DrawImage(icon, e.Bounds.Left + 2, e.Bounds.Top + 4, 56, 34); }
                catch { }
            }

            Color fg = ((e.State & DrawItemState.Selected) != 0) ? Color.White : Color.FromArgb(40, 44, 52);

            // 金币车：名字暗金色 + 右侧一枚金币图标
            if (t.Gold)
            {
                if ((e.State & DrawItemState.Selected) == 0)
                    fg = Color.FromArgb(150, 110, 20);

                Image sheet = CoinSheet();
                var dst = new Rectangle(e.Bounds.Right - 30, e.Bounds.Top + 12, 20, 20);
                if (sheet != null)
                {
                    try { e.Graphics.DrawImage(sheet, dst); }
                    catch { }
                }
                else
                {
                    using (var b = new SolidBrush(Color.FromArgb(230, 178, 34)))
                        e.Graphics.FillEllipse(b, dst);
                }
            }
            using (var brush = new SolidBrush(fg))
                e.Graphics.DrawString(t.Line(), e.Font, brush, e.Bounds.Left + 64, e.Bounds.Top + 13);

            // 游戏导出的车型打个小标，和原生 565 台区分
            if (IsImportedTank(t))
            {
                using (var b = new SolidBrush(Color.FromArgb(70, 130, 200)))
                using (var f2 = new Font(e.Font.FontFamily, 7f))
                    e.Graphics.DrawString(_lang.T("tankbook.importedTag"), f2, b, e.Bounds.Right - 66, e.Bounds.Top + 6);
            }
            // 行间分割线
            using (var sep = new Pen(Color.FromArgb(232, 234, 238)))
                e.Graphics.DrawLine(sep, e.Bounds.Left + 4, e.Bounds.Bottom - 1, e.Bounds.Right - 4, e.Bounds.Bottom - 1);

            e.DrawFocusRectangle();
        }

        /// <summary>窗口变宽时：列表变宽，右侧图标/按钮/详情跟着右移。</summary>
        void ResizeTankLayout()
        {
            if (_tankList == null || _tankList.Parent == null) return;
            int cardW = _tankList.Parent.ClientSize.Width;
            int listW = Math.Max(300, cardW - 466);
            _tankList.Width = listW;

            int rightX = 16 + listW + 14;
            if (_tankPic != null) _tankPic.Left = rightX;
            for (int i = 0; i < 6; i++)
            {
                var b = _tankList.Parent.Controls.Find("tankModBtn" + i, true);
                if (b.Length > 0) b[0].Left = rightX + (i % 3) * 124;
            }
            if (_tankOverviewBtn != null) _tankOverviewBtn.Left = rightX;
            if (_tankDetail != null)
            {
                _tankDetail.Left = rightX;
                _tankDetail.Width = Math.Max(240, cardW - rightX - 20);
            }
        }
    }
}
