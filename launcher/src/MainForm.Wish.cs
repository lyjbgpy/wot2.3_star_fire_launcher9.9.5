// MainForm.Wish.cs - 金币车祈愿（原神风格抽卡，纯本地）
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        class WishPrize
        {
            public string Name;
            public string Rarity; // gold / purple / white
            public string Note;
            public bool Granted;
            public Image Icon;
        }

        Label _wishResult, _wishResultNote, _wishGoldPityLabel, _wishPurplePityLabel, _wishTotalLabel, _wishStats;
        ListBox _wishLog, _wishGoldListBox;
        Button _wishOne, _wishTen;
        PictureBox _wishVideo;
        Panel _wishIconPanel;
        Timer _wishVideoTimer;
        List<Image> _wishFrames = new List<Image>();
        int _wishFrameIndex;
        bool _wishVideoDone = true;
        int _wishGoldPityCount, _wishPurplePityCount, _wishTotalCount;
        int _wishGoldCount, _wishPurpleCount, _wishWhiteCount;
        readonly List<string> _wishGoldList = new List<string>();
        static readonly Random _wishRandom = new Random();

        string WishStatePath
        {
            get { return Path.Combine(Application.StartupPath, "wish_state.json"); }
        }

        Panel BuildWishPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var pageTitle = AddRawLabel(page, "金币车祈愿", 20, 2, 300,
                Color.FromArgb(120, 70, 160), new Font(Font.FontFamily, 16f, FontStyle.Bold));
            pageTitle.AutoSize = false;
            pageTitle.Height = 42;

            var result = AddCard(page, "group.wishResult", 0, 50, width, 430);

            var head = AddCard(page, "", 0, 490, width, 190);
            AddRawLabel(head, "0.6% 金色 · 6% 紫色 · 90 抽必出金色 · 10 抽必出紫色", 20, 18, width - 40,
                Color.Gray, null);
            _wishGoldPityLabel = AddRawLabel(head, "", 20, 52, 350, Color.FromArgb(170, 120, 30),
                new Font(Font.FontFamily, 10f, FontStyle.Bold));
            _wishPurplePityLabel = AddRawLabel(head, "", 380, 52, 360, Color.FromArgb(120, 70, 160),
                new Font(Font.FontFamily, 10f, FontStyle.Bold));
            _wishTotalLabel = AddRawLabel(head, "", 20, 82, width - 40, Color.Gray, null);
            _wishStats = AddRawLabel(head, "", 20, 112, width - 40, Color.FromArgb(190, 30, 30),
                new Font(Font.FontFamily, 9.5f, FontStyle.Bold));
            _wishResult = AddRawLabel(result, "点击下方按钮开始祈愿", 20, 26, width - 40,
                Color.FromArgb(60, 64, 70), new Font(Font.FontFamily, 15f, FontStyle.Bold));
            _wishResult.AutoSize = false; _wishResult.Height = 44;
            _wishResultNote = AddRawLabel(result, "", 20, 72, width - 60, Color.Gray, null);
            _wishResultNote.AutoSize = false; _wishResultNote.Height = 26;

            _wishOne = new Button();
            _wishOne.Text = "祈愿 1 次";
            _wishOne.Location = new Point(20, 384);
            _wishOne.Size = new Size(150, 40);
            _wishOne.Font = new Font(Font.FontFamily, 10f, FontStyle.Bold);
            _wishOne.Click += delegate { DoWish(1); };
            result.Controls.Add(_wishOne);

            _wishTen = new Button();
            _wishTen.Text = "祈愿 10 次";
            _wishTen.Location = new Point(184, 384);
            _wishTen.Size = new Size(150, 40);
            _wishTen.Font = new Font(Font.FontFamily, 10f, FontStyle.Bold);
            _wishTen.BackColor = Color.FromArgb(240, 230, 250);
            _wishTen.Click += delegate { DoWish(10); };
            result.Controls.Add(_wishTen);

            _wishVideo = new PictureBox();
            _wishVideo.Location = new Point(20, 104);
            _wishVideo.Size = new Size(480, 270);
            _wishVideo.SizeMode = PictureBoxSizeMode.Zoom;
            _wishVideo.BackColor = Color.FromArgb(28, 24, 36);
            _wishVideo.BorderStyle = BorderStyle.FixedSingle;
            result.Controls.Add(_wishVideo);

            _wishIconPanel = new Panel();
            _wishIconPanel.Location = new Point(20, 104);
            _wishIconPanel.Size = new Size(480, 270);
            _wishIconPanel.BackColor = Color.FromArgb(28, 24, 36);
            _wishIconPanel.Visible = false;
            result.Controls.Add(_wishIconPanel);

            _wishLog = new ListBox();
            _wishLog.Location = new Point(516, 104);
            _wishLog.Size = new Size(244, 270);
            _wishLog.IntegralHeight = false;
            _wishLog.Font = new Font("微软雅黑", 8.5f);
            result.Controls.Add(_wishLog);

            var pool = AddCard(page, "group.wishPool", 0, 690, width, 300);
            AddRawLabel(pool, "奖池说明", 20, 14, 300, Color.FromArgb(60, 64, 70),
                new Font(Font.FontFamily, 10.5f, FontStyle.Bold));
            AddRawLabel(pool, "已获得的金色", 400, 14, 340, Color.FromArgb(190, 30, 30),
                new Font(Font.FontFamily, 10.5f, FontStyle.Bold));
            _wishGoldListBox = new ListBox();
            _wishGoldListBox.Location = new Point(400, 44);
            _wishGoldListBox.Size = new Size(340, 210);
            _wishGoldListBox.IntegralHeight = false;
            _wishGoldListBox.Font = new Font("微软雅黑", 8.5f);
            pool.Controls.Add(_wishGoldListBox);

            var poolText = AddRawLabel(pool,
                "金色：金币车（真实加入车库；若车辆发放失败则改发金币）\r\n" +
                "紫色：金币、债券、公共经验、令牌（都会真实入账）\r\n" +
                "白色：银币、修理箱、急救包、灭火器（银币可真实入账；消耗品只演示）\r\n\r\n" +
                "概率会随未出对应品质逐步提高；出金色重置金色计数，出紫色重置紫色计数。\r\n" +
                "十连保底：本次十抽内至少一个紫色（金色优先）。",
                20, 44, 360, Color.Gray, null);
            poolText.AutoSize = false;
            poolText.Height = 180;
            AddRawLabel(pool, "提示：首次使用前请在「玩家数据管理」刷新一次钱包，方便债券/经验按当前值累加。",
                20, 252, width - 40, Color.FromArgb(150, 90, 30), null);

            SetWishPoster();
            page.VisibleChanged += delegate
            {
                if (page.Visible && _wishVideo != null && _wishVideo.Image == null) SetWishPoster();
            };
            page.Disposed += delegate { StopWishVideo(); };
            LoadWishState();
            RefreshWishLabels();
            return page;
        }

        void LoadWishState()
        {
            try
            {
                if (!File.Exists(WishStatePath)) return;
                string text = File.ReadAllText(WishStatePath, Encoding.UTF8);
                _wishGoldPityCount = (int)ReadJsonNumber(text, "goldPity", 0);
                _wishPurplePityCount = (int)ReadJsonNumber(text, "purplePity", 0);
                _wishTotalCount = (int)ReadJsonNumber(text, "total", 0);
                _wishGoldCount = (int)ReadJsonNumber(text, "goldCount", 0);
                _wishPurpleCount = (int)ReadJsonNumber(text, "purpleCount", 0);
                _wishWhiteCount = (int)ReadJsonNumber(text, "whiteCount", 0);
                _wishGoldList.Clear();
                var root = Json.Parse(text) as IDictionary<string, object>;
                if (root != null && root.ContainsKey("goldList"))
                {
                    var arr = root["goldList"] as IList;
                    if (arr != null)
                        foreach (object o in arr)
                            if (o != null) _wishGoldList.Add(o.ToString());
                }
            }
            catch { }
        }

        void SaveWishState()
        {
            try
            {
                var root = new Dictionary<string, object>();
                root["goldPity"] = _wishGoldPityCount;
                root["purplePity"] = _wishPurplePityCount;
                root["total"] = _wishTotalCount;
                root["goldCount"] = _wishGoldCount;
                root["purpleCount"] = _wishPurpleCount;
                root["whiteCount"] = _wishWhiteCount;
                root["goldList"] = _wishGoldList;
                File.WriteAllText(WishStatePath, Json.Write(root), new UTF8Encoding(false));
            }
            catch { }
        }

        void RefreshWishLabels()
        {
            if (_wishGoldPityLabel == null) return;
            _wishGoldPityLabel.Text = "金色保底：" + _wishGoldPityCount + " / 90";
            _wishPurplePityLabel.Text = "紫色保底：" + _wishPurplePityCount + " / 10";
            _wishTotalLabel.Text = "累计祈愿 " + _wishTotalCount + " 次";
            if (_wishStats != null)
                _wishStats.Text = "累计获得  金色：" + _wishGoldCount + " 个   紫色：" + _wishPurpleCount +
                    " 个   白色：" + _wishWhiteCount + " 个";
            if (_wishGoldListBox != null)
            {
                _wishGoldListBox.BeginUpdate();
                _wishGoldListBox.Items.Clear();
                foreach (string name in _wishGoldList) _wishGoldListBox.Items.Add("★ " + name);
                _wishGoldListBox.EndUpdate();
            }
        }

        void DoWish(int count)
        {
            var names = new List<string>();
            var prizes = new List<WishPrize>();
            WishPrize best = null;
            for (int i = 0; i < count; i++)
            {
                WishPrize p = RollWish();
                if (best == null || RarityRank(p.Rarity) > RarityRank(best.Rarity)) best = p;
                names.Add(p.Name);
                prizes.Add(p);
            }
            SaveWishState();

            _wishResult.Text = "祈愿中...";
            _wishResult.ForeColor = Color.FromArgb(120, 124, 130);
            if (_wishResultNote != null) _wishResultNote.Text = "动画结束后显示结果";
            if (_wishOne != null) _wishOne.Enabled = false;
            if (_wishTen != null) _wishTen.Enabled = false;

            string resultText = best == null ? "祈愿失败" : best.Name;
            Color resultColor = best != null && best.Rarity == "gold"
                ? Color.FromArgb(190, 140, 20)
                : best != null && best.Rarity == "purple"
                    ? Color.FromArgb(120, 70, 160) : Color.FromArgb(80, 86, 96);
            string note = "本次结果：" + string.Join("、", names.ToArray())
                + (best != null && best.Granted ? "（已写入游戏）" : "（部分为演示）");

            string prefix;
            if (count >= 10)
                prefix = best != null && best.Rarity == "gold" ? "ten_gold"
                    : best != null && best.Rarity == "purple" ? "ten_purple" : "single_white";
            else
                prefix = best != null && best.Rarity == "gold" ? "single_gold"
                    : best != null && best.Rarity == "purple" ? "single_purple" : "single_white";

            PlayWishVideo(prefix, delegate { ApplyWishResult(resultText, resultColor, note, prizes); });
        }

        void ApplyWishResult(string text, Color color, string note, List<WishPrize> prizes)
        {
            if (_wishResult == null) return;
            _wishResult.Text = text;
            _wishResult.ForeColor = color;
            if (_wishResultNote != null) _wishResultNote.Text = note;
            if (prizes != null)
            {
                foreach (WishPrize p in prizes)
                {
                    if (p.Rarity == "gold") { _wishGoldCount++; _wishGoldList.Insert(0, p.Name); }
                    else if (p.Rarity == "purple") _wishPurpleCount++;
                    else _wishWhiteCount++;
                }
                SaveWishState();
            }
            if (_wishLog != null && prizes != null)
            {
                foreach (WishPrize p in prizes)
                {
                    _wishLog.Items.Insert(0, (p.Rarity == "gold" ? "★ " : p.Rarity == "purple" ? "◆ " : "· ") + p.Name);
                    while (_wishLog.Items.Count > 40) _wishLog.Items.RemoveAt(_wishLog.Items.Count - 1);
                }
            }
            ShowWishIcons(prizes);
            RefreshWishLabels();
            if (_wishOne != null) _wishOne.Enabled = true;
            if (_wishTen != null) _wishTen.Enabled = true;
            _wishVideoDone = true;
        }

        string WishVideoRoot
        {
            get { return Path.Combine(Path.Combine(Application.StartupPath, "tankdb"), "wish_video"); }
        }

        void SetWishPoster()
        {
            try
            {
                StopWishVideo();
                string dir = Path.Combine(WishVideoRoot, "ten_gold");
                string[] files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.jpg") : new string[0];
                if (files.Length == 0)
                {
                    dir = Path.Combine(WishVideoRoot, "single_gold");
                    files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.jpg") : new string[0];
                }
                if (files.Length > 0 && _wishVideo != null)
                {
                    Array.Sort(files, StringComparer.Ordinal);
                    using (var fs = new FileStream(files[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var img = Image.FromStream(fs))
                        _wishVideo.Image = new Bitmap(img);
                }
            }
            catch { }
        }

        void StopWishVideo()
        {
            try
            {
                if (_wishVideoTimer != null) { _wishVideoTimer.Stop(); _wishVideoTimer.Dispose(); _wishVideoTimer = null; }
                foreach (Image img in _wishFrames) { try { img.Dispose(); } catch { } }
                _wishFrames.Clear();
                _wishFrameIndex = 0;
                if (_wishVideo != null && _wishVideo.Image != null)
                {
                    Image old = _wishVideo.Image;
                    _wishVideo.Image = null;
                    try { old.Dispose(); } catch { }
                }
            }
            catch { }
        }

        void PlayWishVideo(string prefix, Action done)
        {
            StopWishVideo();
            if (_wishIconPanel != null) _wishIconPanel.Visible = false;
            if (_wishVideo != null) _wishVideo.Visible = true;
            _wishVideoDone = false;
            if (_wishOne != null) _wishOne.Enabled = false;
            if (_wishTen != null) _wishTen.Enabled = false;

            try
            {
                string dir = Path.Combine(WishVideoRoot, prefix);
                string[] files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.jpg") : new string[0];
                Array.Sort(files, StringComparer.Ordinal);
                if (files.Length == 0)
                {
                    done();
                    return;
                }
                foreach (string f in files)
                {
                    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var img = Image.FromStream(fs))
                        _wishFrames.Add(new Bitmap(img));
                }
                _wishFrameIndex = 0;
                _wishVideoTimer = new Timer();
                _wishVideoTimer.Interval = 66;
                _wishVideoTimer.Tick += delegate
                {
                    if (_wishFrames.Count == 0) { StopWishVideo(); done(); return; }
                    if (_wishFrameIndex >= _wishFrames.Count)
                    {
                        Image last = null;
                        try { last = new Bitmap(_wishFrames[_wishFrames.Count - 1]); } catch { }
                        StopWishVideo();
                        if (last != null) { _wishVideo.Image = last; _wishVideo.Refresh(); }
                        done();
                        return;
                    }
                    if (_wishVideo != null) _wishVideo.Image = _wishFrames[_wishFrameIndex];
                    _wishFrameIndex++;
                };
                _wishVideoTimer.Start();
            }
            catch
            {
                done();
            }
        }

        Image MakeWishIcon(string glyph, Color color)
        {
            var bmp = new Bitmap(128, 128);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(color))
                    g.FillEllipse(brush, 4, 4, 120, 120);
                using (var pen = new Pen(Color.FromArgb(220, 255, 255, 255), 3))
                    g.DrawEllipse(pen, 4, 4, 120, 120);
                using (var font = new Font("Microsoft YaHei UI", 40f, FontStyle.Bold))
                using (var text = new SolidBrush(Color.White))
                {
                    var size = g.MeasureString(glyph, font);
                    g.DrawString(glyph, font, text,
                        (128 - size.Width) / 2f, (128 - size.Height) / 2f);
                }
            }
            return bmp;
        }

        void ShowWishIcons(List<WishPrize> prizes)
        {
            if (_wishIconPanel == null || prizes == null || prizes.Count == 0) return;
            _wishIconPanel.Controls.Clear();
            _wishIconPanel.Visible = true;
            if (_wishVideo != null) _wishVideo.Visible = false;

            bool single = prizes.Count == 1;
            int cols = single ? 1 : 5;
            int cellW = single ? 480 : 96;
            int cellH = single ? 270 : 132;
            for (int i = 0; i < prizes.Count && i < 10; i++)
            {
                WishPrize p = prizes[i];
                int col = single ? 0 : i % cols;
                int row = single ? 0 : i / cols;
                int x = single ? 0 : col * cellW;
                int y = single ? 0 : row * cellH;

                var pic = new PictureBox();
                pic.Location = new Point(x + (single ? 130 : 8), y + (single ? 18 : 8));
                pic.Size = new Size(single ? 220 : 80, single ? 200 : 80);
                pic.SizeMode = PictureBoxSizeMode.Zoom;
                pic.Image = p.Icon;
                _wishIconPanel.Controls.Add(pic);

                var lbl = new Label();
                lbl.Text = p.Name;
                lbl.ForeColor = Color.White;
                lbl.BackColor = Color.Transparent;
                lbl.TextAlign = ContentAlignment.MiddleCenter;
                lbl.AutoEllipsis = true;
                lbl.Location = new Point(x, single ? 222 : 92);
                lbl.Size = new Size(single ? 480 : cellW, single ? 32 : 30);
                lbl.Font = new Font(Font.FontFamily, single ? 11f : 7.5f,
                    single ? FontStyle.Bold : FontStyle.Regular);
                _wishIconPanel.Controls.Add(lbl);
            }
        }

        static int RarityRank(string rarity)
        {
            return rarity == "gold" ? 3 : rarity == "purple" ? 2 : 1;
        }

        WishPrize RollWish()
        {
            _wishTotalCount++;
            int goldChance = 60;
            if (_wishGoldPityCount >= 70) goldChance += (_wishGoldPityCount - 69) * 600;
            int purpleChance = 600;
            if (_wishPurplePityCount >= 8) purpleChance += (_wishPurplePityCount - 7) * 1800;

            int roll = _wishRandom.Next(10000);
            bool gold = _wishGoldPityCount >= 89 || roll < Math.Min(10000, goldChance);
            bool purple = !gold && (_wishPurplePityCount >= 9 || roll < Math.Min(10000, goldChance + purpleChance));

            if (gold)
            {
                _wishGoldPityCount = 0;
                _wishPurplePityCount++;
                return GrantWishGold();
            }
            if (purple)
            {
                _wishPurplePityCount = 0;
                _wishGoldPityCount++;
                return GrantWishPurple();
            }
            _wishGoldPityCount++;
            _wishPurplePityCount++;
            return GrantWishWhite();
        }

        WishPrize GrantWishGold()
        {
            var p = new WishPrize();
            p.Rarity = "gold";
            TankEntry tank = PickWishTank();
            if (tank != null)
            {
                p.Name = tank.Name + "（金币车）";
                p.Note = "车辆";
                try { p.Icon = StoreTankImage(tank); } catch { p.Icon = null; }
                try { p.Granted = StoreGrantVehicle(tank.Nation, tank.Slug); } catch { p.Granted = false; }
                if (p.Granted) return p;
            }
            long gold = _wishRandom.Next(3000, 8001);
            WriteGoldGrant(gold);
            p.Name = "金币 " + gold.ToString("N0");
            p.Note = "金币";
            p.Icon = MakeWishIcon("金", Color.FromArgb(190, 140, 20));
            p.Granted = true;
            return p;
        }

        TankEntry PickWishTank()
        {
            try
            {
                EnsureTanksLoaded();
                var pool = new List<TankEntry>();
                foreach (var t in _tanks)
                {
                    if (!t.Gold || string.IsNullOrEmpty(t.Slug) || IsCrashTank(t.Name)) continue;
                    pool.Add(t);
                }
                if (pool.Count == 0) return null;
                return pool[_wishRandom.Next(pool.Count)];
            }
            catch { return null; }
        }

        WishPrize GrantWishPurple()
        {
            int kind = _wishRandom.Next(4);
            var p = new WishPrize();
            p.Rarity = "purple";
            if (kind == 0)
            {
                long gold = _wishRandom.Next(500, 2001);
                WriteGoldGrant(gold);
                p.Name = "金币 " + gold.ToString("N0");
                p.Note = "金币";
                p.Icon = MakeWishIcon("金", Color.FromArgb(190, 140, 20));
                p.Granted = true;
            }
            else if (kind == 1)
            {
                long bonds = _wishRandom.Next(100, 501);
                p.Name = "债券 " + bonds.ToString("N0");
                p.Note = "债券";
                p.Icon = MakeWishIcon("债", Color.FromArgb(120, 70, 160));
                p.Granted = StageWalletGrant("bonds", bonds);
            }
            else if (kind == 2)
            {
                long xp = _wishRandom.Next(1000, 10001);
                p.Name = "公共经验 " + xp.ToString("N0");
                p.Note = "公共经验";
                p.Icon = MakeWishIcon("验", Color.FromArgb(50, 120, 190));
                p.Granted = StageWalletGrant("freeXP", xp);
            }
            else
            {
                long tokens = _wishRandom.Next(5, 31);
                p.Name = "令牌 " + tokens.ToString("N0");
                p.Note = "令牌";
                p.Icon = MakeWishIcon("令", Color.FromArgb(30, 140, 150));
                p.Granted = StageWalletGrant("bpcoin", tokens);
            }
            return p;
        }

        WishPrize GrantWishWhite()
        {
            var p = new WishPrize();
            p.Rarity = "white";
            if (_wishRandom.Next(2) == 0)
            {
                long credits = _wishRandom.Next(10000, 100001);
                p.Name = "银币 " + credits.ToString("N0");
                p.Note = "银币";
                p.Icon = MakeWishIcon("银", Color.FromArgb(120, 124, 130));
                p.Granted = StageWalletGrant("credits", credits);
            }
            else
            {
                string[] items = { "修理箱", "急救包", "灭火器", "汽油" };
                p.Name = items[_wishRandom.Next(items.Length)];
                p.Note = "消耗品（演示）";
                p.Icon = LotteryItemImage(p.Name);
                p.Granted = false;
            }
            return p;
        }

        /// <summary>把增量写进 oh2_player_data_override.json；需要游戏导出的当前钱包。</summary>
        bool StageWalletGrant(string key, long amount)
        {
            try
            {
                string dataPath = PlayerDataPath;
                if (string.IsNullOrEmpty(dataPath) || !File.Exists(dataPath)) return false;
                long current = ReadJsonNumber(File.ReadAllText(dataPath, Encoding.UTF8), key, 0);
                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return false;
                string overridePath = Path.Combine(root, "oh2_player_data_override.json");
                var parts = new List<string>();
                if (File.Exists(overridePath))
                {
                    string old = File.ReadAllText(overridePath, Encoding.UTF8);
                    foreach (Match m in Regex.Matches(old, "\"(credits|gold|bonds|freeXP|bpcoin)\"\\s*:\\s*(\\d+)"))
                    {
                        string k = m.Groups[1].Value;
                        if (string.Equals(k, key, StringComparison.Ordinal)) continue;
                        parts.Add("\"" + k + "\": " + m.Groups[2].Value);
                    }
                }
                parts.Add("\"" + key + "\": " + (current + amount));
                File.WriteAllText(overridePath, "{" + string.Join(",", parts.ToArray()) + "}",
                    new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }
    }
}
