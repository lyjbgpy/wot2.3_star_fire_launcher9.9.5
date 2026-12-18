// MainForm.Lottery.cs - 幸运抽奖（演示，不联网）
//
// 5×4 方格围一圈，中间大字「抽奖」；右侧上方是滚动中奖播报，下方是真实抽奖记录。
// 花余额抽一次，高亮顺时针走，停下就是结果；坦克奖品写入车库，道具仅展示。
// 纯本地随机，不联网、不涉及真实货币。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        LotteryBoardPanel _lotteryRing;
        LotteryTickerPanel _lotteryTicker;
        ListBox _lotteryLog;
        Label _lotteryBalance;
        Button _lotterySpin;
        Button _lotteryRecharge;
        Label _lotteryBanner;
        Timer _lotteryBannerTimer;
        bool _lotteryBannerPhase;
        Timer _lotteryTimer;
        int _lotteryStep;
        int _lotteryTotal;
        int _lotteryTarget;
        bool _lotterySpinning;

        int _freeSpins = 10;

        static readonly string[] LotteryItems = new string[]
        {
            "修理箱", "急救包", "汽油", "灭火器"
        };

        static readonly string[] LotteryEquipment = new string[]
        {
            "垂稳", "炮队镜", "输弹", "通风", "高光", "伪装网"
        };

        static readonly string[] LotterySupplies = new string[]
        {
            "军粮", "可乐", "咖啡", "巧克力", "红烧肉", "红茶", "肉酱面", "面包", "饭团"
        };

        static readonly string[] LotteryPremiums = new string[]
        {
            "高级账号1天", "高级账号3天", "高级账号7天", "高级账号14天", "高级账号30天"
        };

        readonly Dictionary<string, TankEntry> _lotteryTanks = new Dictionary<string, TankEntry>();
        readonly Dictionary<string, Image> _lotteryImages = new Dictionary<string, Image>();

        Image LotteryItemImage(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Image img;
            if (_lotteryImages.TryGetValue(name, out img)) return img;
            try
            {
                string path = Path.Combine(Path.Combine(Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "lottery"), name + ".png");
                if (File.Exists(path))
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        img = Image.FromStream(fs);
                }
            }
            catch { img = null; }
            if (img != null) _lotteryImages[name] = img;
            return img;
        }

        Panel BuildLotteryPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.lottery", 0, 0, width, 680);
            foreach (Control c in card.Controls)
            {
                var title = c as Label;
                if (title != null && title.Text == _lang.T("group.lottery")) title.Visible = false;
            }

            _lotteryBanner = AddRawLabel(card, "幸运大抽奖活动开始了！快来看，快来选！绝对没有空的！",
                16, 12, width - 40, Color.FromArgb(210, 40, 40),
                new Font(Font.FontFamily, 11f, FontStyle.Bold));
            _lotteryBanner.Height = 24;

            _lotteryBanner.ForeColor = RandomTextColor();
            page.Disposed += delegate { if (_lotteryBannerTimer != null) _lotteryBannerTimer.Stop(); };

            _lotteryBalance = AddRawLabel(card, "", 16, 40, 320,
                Color.FromArgb(60, 64, 70), new Font(Font.FontFamily, 9.5f, FontStyle.Bold));
            _lotteryBalance.TextAlign = ContentAlignment.MiddleLeft;

            AddRawLabel(card, "每次启动启动器免费送 10 次抽奖，不花余额。坦克、高级账号会真实发放，其余奖品仅演示。",
                16, 68, width - 40, Color.Gray, null);


            _lotteryRing = new LotteryBoardPanel();
            _lotteryRing.Location = new Point(16, 98);
            _lotteryRing.Size = new Size(520, 430);
            card.Controls.Add(_lotteryRing);

            _lotterySpin = new Button();
            _lotterySpin.Size = new Size(220, 64);
            _lotterySpin.Location = new Point(16 + 260 - 110, 98 + 215 - 32);
            _lotterySpin.Font = new Font(Font.FontFamily, 18f, FontStyle.Bold);
            _lotterySpin.BackColor = Color.FromArgb(240, 140, 40);
            _lotterySpin.ForeColor = Color.White;
            _lotterySpin.FlatStyle = FlatStyle.Flat;
            _lotterySpin.FlatAppearance.BorderColor = Color.FromArgb(190, 90, 20);
            _lotterySpin.Text = "抽奖";
            _lotterySpin.Click += delegate { SpinLottery(); };
            card.Controls.Add(_lotterySpin);
            _lotterySpin.BringToFront();

            var tickerTitle = AddRawLabel(card, "中奖播报", 556, 48, 204,
                Color.FromArgb(150, 30, 30), new Font(Font.FontFamily, 9.5f, FontStyle.Bold));
            tickerTitle.AutoSize = false;
            tickerTitle.Height = 22;

            var tickerFrame = new Panel();
            tickerFrame.Location = new Point(556, 78);
            tickerFrame.Size = new Size(204, 170);
            tickerFrame.BorderStyle = BorderStyle.FixedSingle;
            tickerFrame.BackColor = Color.FromArgb(252, 250, 244);
            card.Controls.Add(tickerFrame);

            _lotteryTicker = new LotteryTickerPanel();
            _lotteryTicker.Location = new Point(1, 1);
            _lotteryTicker.Size = new Size(200, 166);
            _lotteryTicker.BorderStyle = BorderStyle.None;
            _lotteryTicker.BackColor = Color.FromArgb(252, 250, 244);
            tickerFrame.Controls.Add(_lotteryTicker);

            AddRawLabel(card, "抽奖记录", 556, 258, 210,
                Color.FromArgb(60, 64, 70), new Font(Font.FontFamily, 9.5f, FontStyle.Bold));

            _lotteryLog = new ListBox();
            _lotteryLog.Location = new Point(556, 284);
            _lotteryLog.Size = new Size(204, 176);
            _lotteryLog.IntegralHeight = false;
            _lotteryLog.Font = new Font("微软雅黑", 8.25f);
            card.Controls.Add(_lotteryLog);

            var btnReset = new Button();
            btnReset.Location = new Point(556, 474);
            btnReset.Size = new Size(98, 30);
            btnReset.Text = "刷新奖池";
            btnReset.Click += delegate { ResetLotteryPool(); };
            card.Controls.Add(btnReset);

            var btnClear = new Button();
            btnClear.Location = new Point(662, 474);
            btnClear.Size = new Size(98, 30);
            btnClear.Text = "清空记录";
            btnClear.Click += delegate { if (_lotteryLog != null) _lotteryLog.Items.Clear(); };
            card.Controls.Add(btnClear);

            AddRawLabel(card, "中奖概率：坦克 10% · 道具 10% · 高级账号 20% · 坦克配件 10% · 补给 10% · 谢谢惠顾 40%",
                16, 548, width - 32, Color.Gray, null);
            AddRawLabel(card, "坦克、高级账号会真实写入游戏（下次登录到账）；道具、银币、债券等仅作演示，不会实际发放。",
                16, 574, width - 32, Color.Gray, null);

            return page;
        }

        void ResetLotteryPool()
        {
            if (_lotteryRing == null) return;
            var rnd = new Random();

            _lotteryTanks.Clear();
            var picked = new List<LotteryItem>();

            // 6 辆坦克
            try
            {
                EnsureTanksLoaded();
                var candidates = new List<TankEntry>();
                foreach (var t in _tanks)
                {
                    if (t.Tier < 5 || t.Tier > 10) continue;
                    if (string.IsNullOrEmpty(t.Name) || string.IsNullOrEmpty(t.Slug)) continue;
                    if (IsCrashTank(t.Name)) continue;
                    candidates.Add(t);
                }
                while (picked.Count < 3 && candidates.Count > 0)
                {
                    int idx = rnd.Next(candidates.Count);
                    var t = candidates[idx];
                    candidates.RemoveAt(idx);
                    if (_lotteryTanks.ContainsKey(t.Name)) continue;
                    Image icon = StoreTankImage(t);
                    if (icon == null) continue;   // 没图的坦克不放，避免格子空着
                    _lotteryTanks[t.Name] = t;
                    picked.Add(new LotteryItem { Name = t.Name, Category = "tank", Icon = icon });
                }
            }
            catch { }

            // 4 个普通道具
            var items = new List<string>(LotteryItems);
            for (int i = 0; i < 4 && items.Count > 0; i++)
            {
                int idx = rnd.Next(items.Count);
                picked.Add(new LotteryItem { Name = items[idx], Category = "item", Icon = LotteryItemImage(items[idx]) });
                items.RemoveAt(idx);
            }

            // 2 个高级账号
            var premiums = new List<string>(LotteryPremiums);
            for (int i = 0; i < 2 && premiums.Count > 0; i++)
            {
                int idx = rnd.Next(premiums.Count);
                picked.Add(new LotteryItem { Name = premiums[idx], Category = "premium", Icon = LotteryItemImage(premiums[idx]) });
                premiums.RemoveAt(idx);
            }

            // 2 个坦克配件
            var equipment = new List<string>(LotteryEquipment);
            for (int i = 0; i < 2 && equipment.Count > 0; i++)
            {
                int idx = rnd.Next(equipment.Count);
                picked.Add(new LotteryItem { Name = equipment[idx], Category = "equip", Icon = LotteryItemImage(equipment[idx]) });
                equipment.RemoveAt(idx);
            }

            // 1 个补给
            string supply = LotterySupplies[rnd.Next(LotterySupplies.Length)];
            picked.Add(new LotteryItem { Name = supply, Category = "supply", Icon = LotteryItemImage(supply) });

            // 2 个谢谢惠顾
            for (int i = 0; i < 2; i++) picked.Add(new LotteryItem { Name = "谢谢惠顾", Category = "thanks" });

            // 打乱格子位置
            for (int i = picked.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                var tmp = picked[i];
                picked[i] = picked[j];
                picked[j] = tmp;
            }
            while (picked.Count < 14) picked.Add(new LotteryItem { Name = "谢谢惠顾", Category = "thanks" });
            _lotteryRing.SetItems(picked);

            UpdateTickerData();
        }

        void UpdateTickerData()
        {
            if (_lotteryTicker == null) return;
            var names = new List<string>();
            try
            {
                string path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tankdb"), "crew_names.json");
                if (File.Exists(path))
                {
                    var dict = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                    if (dict != null)
                        foreach (var kv in dict)
                        {
                            string cn = Convert.ToString(kv.Value);
                            if (!string.IsNullOrEmpty(cn)) names.Add(cn);
                        }
                }
            }
            catch { }
            if (names.Count == 0)
                names.AddRange(new string[] { "北庭大侠", "小僧好色", "灵韵山庄", "葫芦", "夏一可", "老李", "铁锤" });

            var prizes = new List<string>(LotteryItems);
            prizes.AddRange(LotteryEquipment);
            prizes.AddRange(LotterySupplies);
            prizes.AddRange(LotteryPremiums);
            foreach (var kv in _lotteryTanks) prizes.Add(kv.Key);
            if (prizes.Count == 0) prizes.Add("修理箱");

            _lotteryTicker.SetData(names, prizes);
        }

        void UpdateLotteryBalance()
        {
            if (_lotteryBalance == null) return;
            _lotteryBalance.Text = "本次免费次数：" + _freeSpins + " / 10";
            if (_lotteryRing != null)
            {
                _lotteryRing.Remaining = _freeSpins;
                _lotteryRing.Invalidate();
            }
        }

        void SpinLottery()
        {
            if (_lotterySpinning || _lotteryRing == null) return;
            if (_freeSpins <= 0)
            {
                ShowToast("幸运抽奖", "本次启动的 10 次免费抽奖已用完，重启启动器会再送 10 次。", Color.FromArgb(200, 80, 40));
                return;
            }

            _freeSpins--;
            UpdateLotteryBalance();

            var rnd = new Random();
            string category = PickWeightedCategory(rnd);
            int target = PickTargetTile(category, rnd);
            if (target < 0) { category = "item"; target = PickTargetTile(category, rnd); }
            if (target < 0) target = rnd.Next(_lotteryRing.ItemCount);

            string prize; Image icon;
            PickPrize(category, rnd, out prize, out icon);
            _lotteryRing.SetItem(target, prize, icon);
            _lotteryTarget = target;
            _lotteryStep = 0;
            _lotteryTotal = _lotteryRing.ItemCount * 4 + _lotteryTarget;
            _lotterySpinning = true;
            _lotterySpin.Enabled = false;

            if (_lotteryTimer == null)
            {
                _lotteryTimer = new Timer();
                _lotteryTimer.Tick += delegate { LotteryTick(); };
            }
            _lotteryTimer.Interval = 30;
            _lotteryTimer.Start();
        }

        void LotteryTick()
        {
            if (!_lotterySpinning) return;
            _lotteryStep++;

            int idx = _lotteryStep % _lotteryRing.ItemCount;
            _lotteryRing.SetHighlight(idx);

            double t = (double)_lotteryStep / _lotteryTotal;
            _lotteryTimer.Interval = t < 0.7 ? 30 : (int)(30 + 150 * (t - 0.7) / 0.3);

            if (_lotteryStep >= _lotteryTotal)
            {
                _lotteryTimer.Stop();
                _lotterySpinning = false;
                _lotterySpin.Enabled = true;
                FinishLottery(_lotteryRing.ItemAt(_lotteryTarget));
            }
        }


        bool GrantPremiumDays(string prize)
        {
            try
            {
                int days = 0;
                foreach (char c in prize)
                {
                    if (c >= '0' && c <= '9') days = days * 10 + (c - '0');
                }
                if (days <= 0) return false;

                string root = GameDir;
                if (string.IsNullOrEmpty(root)) return false;

                string dir = Path.Combine(Path.Combine(root, "mods"), "configs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "oh2_premium_grant.json");

                int total = days;
                if (File.Exists(path))
                {
                    try
                    {
                        var dict = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as IDictionary<string, object>;
                        if (dict != null && dict.ContainsKey("days"))
                            total += Convert.ToInt32(dict["days"]);
                    }
                    catch { }
                }

                File.WriteAllText(path, "{\"days\":" + total + "}", new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }

        string PickWeightedCategory(Random rnd)
        {
            int roll = rnd.Next(100);
            if (roll < 10) return "tank";
            if (roll < 20) return "item";
            if (roll < 40) return "premium";
            if (roll < 50) return "equip";
            if (roll < 60) return "supply";
            return "thanks";
        }

        int PickTargetTile(string category, Random rnd)
        {
            var tiles = new List<int>();
            for (int i = 0; i < _lotteryRing.ItemCount; i++)
            {
                if (_lotteryRing.CategoryAt(i) == category) tiles.Add(i);
            }
            if (tiles.Count == 0) return -1;
            return tiles[rnd.Next(tiles.Count)];
        }

        void PickPrize(string category, Random rnd, out string prize, out Image icon)
        {
            prize = "谢谢惠顾";
            icon = null;
            if (category == "tank" && _lotteryTanks.Count > 0)
            {
                var keys = new List<string>(_lotteryTanks.Keys);
                string name = keys[rnd.Next(keys.Count)];
                prize = name;
                try { icon = StoreTankImage(_lotteryTanks[name]); } catch { }
            }
            else if (category == "item")
            {
                prize = LotteryItems[rnd.Next(LotteryItems.Length)];
                icon = LotteryItemImage(prize);
            }
            else if (category == "premium")
            {
                prize = LotteryPremiums[rnd.Next(LotteryPremiums.Length)];
                icon = LotteryItemImage(prize);
            }
            else if (category == "equip")
            {
                prize = LotteryEquipment[rnd.Next(LotteryEquipment.Length)];
                icon = LotteryItemImage(prize);
            }
            else if (category == "supply")
            {
                prize = LotterySupplies[rnd.Next(LotterySupplies.Length)];
                icon = LotteryItemImage(prize);
            }
        }

        void FinishLottery(string prize)
        {
            if (string.IsNullOrEmpty(prize)) prize = "谢谢惠顾";
            bool thanks = prize == "谢谢惠顾";

            bool granted = false;
            bool premium = false;
            TankEntry tank;
            if (_lotteryTanks.TryGetValue(prize, out tank))
            {
                try { granted = StoreGrantVehicle(tank.Nation, tank.Slug); } catch { granted = false; }
            }
            else if (prize.StartsWith("高级账号"))
            {
                premium = GrantPremiumDays(prize);
            }

            if (_lotteryLog != null)
            {
                string line = DateTime.Now.ToString("HH:mm:ss") + "  车长  " +
                    (thanks ? "抽到  谢谢惠顾" : "抽到  " + prize);
                if (granted) line += "（已加入车库）";
                else if (premium) line += "（下次登录到账）";
                _lotteryLog.Items.Insert(0, line);
                if (_lotteryLog.Items.Count > 200) _lotteryLog.Items.RemoveAt(_lotteryLog.Items.Count - 1);
            }

            if (granted)
            {
                ShowToast("抽奖结果",
                    "恭喜车长，抽到「" + prize + "」！\n车已加入车库，下次登录游戏到账。",
                    Color.FromArgb(200, 160, 90));
            }
            else if (premium)
            {
                ShowToast("抽奖结果",
                    "恭喜车长，抽到「" + prize + "」！\n高级账号天数已记下，下次登录到账。",
                    Color.FromArgb(200, 160, 90));
            }
            else
            {
                ShowToast("抽奖结果",
                    thanks ? "这次是「谢谢惠顾」，再来一次吧。" : "恭喜车长，抽到「" + prize + "」！",
                    thanks ? Color.FromArgb(140, 140, 150) : Color.FromArgb(200, 160, 90));
            }
        }
    }

    class LotteryItem
    {
        public string Name = "";
        public string Category = "";
        public Image Icon;
    }

    /// <summary>5×4 方格抽奖盘：外围 14 格，中间 3×2 留给次数和按钮。</summary>
    class LotteryBoardPanel : Panel
    {
        readonly List<LotteryItem> _items = new List<LotteryItem>();
        int _highlight = -1;
        int _remaining;
        static readonly Color TileBg = Color.FromArgb(34, 38, 46);
        static readonly Color TileBorder = Color.FromArgb(120, 104, 70);
        static readonly Color TileText = Color.FromArgb(240, 236, 225);

        public int ItemCount { get { return _items.Count; } }
        public int Remaining
        {
            get { return _remaining; }
            set { _remaining = value; Invalidate(); }
        }

        public LotteryBoardPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 27, 33);
        }

        public void SetItems(List<LotteryItem> items)
        {
            _items.Clear();
            if (items != null) _items.AddRange(items);
            _highlight = -1;
            Invalidate();
        }

        public string ItemAt(int index)
        {
            if (index < 0 || index >= _items.Count) return null;
            return _items[index].Name;
        }

        public string CategoryAt(int index)
        {
            if (index < 0 || index >= _items.Count) return "";
            return _items[index].Category;
        }

        public void SetItem(int index, string name, Image icon)
        {
            if (index < 0 || index >= _items.Count) return;
            _items[index].Name = name;
            _items[index].Icon = icon;
            Invalidate();
        }

        public void SetHighlight(int index)
        {
            _highlight = index;
            Invalidate();
        }

        static readonly Point[] SlotCells = new Point[]
        {
            new Point(0,0), new Point(1,0), new Point(2,0), new Point(3,0), new Point(4,0),
            new Point(4,1), new Point(4,2),
            new Point(4,3), new Point(3,3), new Point(2,3), new Point(1,3), new Point(0,3),
            new Point(0,2), new Point(0,1)
        };

        static void DrawCropped(Graphics g, Image img, Rectangle dest)
        {
            float destRatio = dest.Width / (float)dest.Height;
            float srcRatio = img.Width / (float)img.Height;
            int sw = img.Width, sh = img.Height, sx = 0, sy = 0;
            if (srcRatio > destRatio)
            {
                sw = (int)(img.Height * destRatio);
                sx = (img.Width - sw) / 2;
            }
            else
            {
                sh = (int)(img.Width / destRatio);
                sy = (img.Height - sh) / 2;
            }
            g.DrawImage(img, dest, sx, sy, sw, sh, GraphicsUnit.Pixel);
        }

        Rectangle CellRect(int col, int row, int cellW, int cellH, int pad)
        {
            return new Rectangle(pad + col * cellW + 3, pad + row * cellH + 3, cellW - 6, cellH - 6);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = 10;
            int cellW = (Width - pad * 2) / 5;
            int cellH = (Height - pad * 2) / 4;

            for (int i = 0; i < SlotCells.Length && i < _items.Count; i++)
            {
                var cell = SlotCells[i];
                var rect = CellRect(cell.X, cell.Y, cellW, cellH, pad);
                bool hot = i == _highlight;
                var item = _items[i];
                bool thanks = item.Name == "谢谢惠顾";

                using (var brush = new SolidBrush(hot ? Color.FromArgb(64, 44, 24) : TileBg))
                    g.FillRectangle(brush, rect);

                if (item.Icon != null)
                {
                    DrawCropped(g, item.Icon, rect);
                    using (var bar = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                        g.FillRectangle(bar, rect.Left, rect.Bottom - 20, rect.Width, 20);
                }

                using (var pen = new Pen(hot ? Color.FromArgb(245, 150, 40) : TileBorder, hot ? 3f : 1.5f))
                    g.DrawRectangle(pen, rect);

                using (var fmt = new StringFormat())
                {
                    fmt.Alignment = StringAlignment.Center;
                    fmt.LineAlignment = item.Icon != null ? StringAlignment.Far : StringAlignment.Center;
                    fmt.Trimming = StringTrimming.EllipsisCharacter;
                    Color textColor = thanks ? Color.FromArgb(150, 150, 155)
                        : (hot ? Color.FromArgb(255, 210, 120) : TileText);
                    using (var txt = new SolidBrush(textColor))
                    {
                        var textRect = item.Icon != null
                            ? new Rectangle(rect.Left, rect.Bottom - 20, rect.Width, 18)
                            : rect;
                        g.DrawString(item.Name, new Font("微软雅黑", 8.5f, FontStyle.Bold), txt, textRect, fmt);
                    }
                }
            }

            int centerX = pad + cellW;
            int centerY = pad + cellH;
            using (var center = new SolidBrush(Color.FromArgb(30, 33, 40)))
                g.FillRectangle(center, centerX, centerY, cellW * 3 - 6, cellH * 2 - 6);

            string remain = "剩余抽奖次数：" + _remaining;
            using (var fmt = new StringFormat())
            {
                fmt.Alignment = StringAlignment.Center;
                using (var txt = new SolidBrush(Color.FromArgb(210, 205, 195)))
                    g.DrawString(remain, new Font("微软雅黑", 10f), txt,
                        new RectangleF(centerX, centerY + 46, cellW * 3 - 6, 26), fmt);
            }
        }
    }

    /// <summary>右侧中奖播报：文字持续向上滚动，内容是随机生成的虚假中奖信息。</summary>
    class LotteryTickerPanel : Panel
    {
        readonly List<string> _lines = new List<string>();
        List<string> _names = new List<string>();
        List<string> _prizes = new List<string>();
        readonly Timer _timer;
        readonly Random _rnd = new Random();
        float _offset;
        int _tick;
        const int LineH = 19;

        public LotteryTickerPanel()
        {
            DoubleBuffered = true;
            _timer = new Timer();
            _timer.Interval = 50;
            _timer.Tick += delegate { OnTick(); };
            _timer.Start();
        }

        public void SetData(List<string> names, List<string> prizes)
        {
            _names = names ?? new List<string>();
            _prizes = prizes ?? new List<string>();
            _lines.Clear();
            for (int i = 0; i < 8; i++) AddLine();
            Invalidate();
        }

        void AddLine()
        {
            if (_names.Count == 0 || _prizes.Count == 0) return;
            string name = _names[_rnd.Next(_names.Count)];
            string prize = _prizes[_rnd.Next(_prizes.Count)];
            _lines.Add(name + " 获得 " + prize);
            if (_lines.Count > 10) _lines.RemoveAt(0);
        }

        void OnTick()
        {
            if (IsDisposed) { _timer.Stop(); return; }
            _offset += 1.1f;
            if (_offset >= LineH)
            {
                _offset -= LineH;
                if (_lines.Count > 0) _lines.RemoveAt(0);
            }
            _tick++;
            if (_tick >= 8)
            {
                _tick = 0;
                AddLine();
            }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) _timer.Stop();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            // 自己画一圈边框，避免 BorderStyle 的顶边被父容器/标题遮住
            using (var border = new Pen(Color.FromArgb(170, 170, 175)))
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            using (var font = new Font("微软雅黑", 8.25f))
            using (var brush = new SolidBrush(Color.FromArgb(90, 80, 60)))
            {
                for (int i = 0; i < _lines.Count; i++)
                {
                    float y = 6 + i * LineH - _offset;
                    // 只画完整行，避免顶部出现被切掉一半的文字
                    if (y < 6 || y > Height - LineH) continue;
                    g.DrawString(_lines[i], font, brush, 6, y);
                }
            }
        }
    }
}
