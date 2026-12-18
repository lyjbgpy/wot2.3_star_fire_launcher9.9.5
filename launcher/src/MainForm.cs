// MainForm.cs - 启动器主窗口：左侧导航 + 右侧页面
//
// 页面本身在 MainForm.Pages.cs 里构建，这里只管框架、导航、保存和事件。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm : Form, IMessageFilter
    {
        // ---- 状态 ----
        readonly Lang _lang = new Lang();
        readonly AppSettings _settings;
        GameInstall _game;
        ConfigFile _config;
        bool _loadingValues;

        // ---- 框架 ----
        Label _lblTitle, _lblSubtitle;
        Button _btnLang;
        Panel _navPanel, _contentPanel, _navInner;
        VScrollBar _navScroll;
        readonly Dictionary<string, Button> _navButtons = new Dictionary<string, Button>();
        readonly System.Collections.Generic.Dictionary<Control, System.Collections.Generic.List<Panel>> _cardsByPage =
            new System.Collections.Generic.Dictionary<Control, System.Collections.Generic.List<Panel>>();
        readonly Dictionary<string, Panel> _pages = new Dictionary<string, Panel>();
        readonly Dictionary<string, PageScaler> _scalers = new Dictionary<string, PageScaler>();
        string _currentPage = "main";

        // ---- 底部按钮 ----
        Button _btnOpenFolder, _btnOpenSave, _btnSave, _btnSaveLaunch, _btnApplyNextBar;
        Timer _gameWatch;
        Timer _gamePresenceWatch;
        bool _gameWasRunning;

        // ---- 状态栏 ----
        StatusStrip _statusStrip;
        ToolStripStatusLabel _statusLabel;

        // ---- 主界面控件 ----
        TextBox _txtPath, _txtNickname;
        Label _lblDiffNote;
        Button _btnBrowse, _btnDetect;
        Label _lblPathStatus, _lblPathWarn;
        Button _btnDeployState;
        CheckBox _chkUnlockAll, _chkDoubleTap;
        Button _btnMapBlacklist;
        Button _btnModsConflicts;
        Label _lblPerfectInfo;
        NumericUpDown _numDoubleTapDelay, _numDoubleTapFactor;
        CheckBox _chkBotShoot;
        CheckBox _chkWeaken;
        int _trendLimit = 50;
        Label _lblEloJoke;
        NumericUpDown _numTrendLimit;
        NumericUpDown _numWeakenPct;

        NumericUpDown _numCountdown;

        // ---- 玩家属性（主界面）：9 项，倍率写法，1.0 = 原版 ----
        NumericUpDown _numDmgMult, _numAmmoMult;
        NumericUpDown _numHpMult, _numArmorMult, _numReloadMult, _numVisionMult, _numCamoMult, _numDrumReloadMult;

        // ---- bot 属性（bot 页）：5 类 × 9 项，百分比写法，100 = 原版 ----
        // 键是 "类别_项目"，例如 "medium_DAMAGE"
        readonly Dictionary<string, NumericUpDown> _botNums = new Dictionary<string, NumericUpDown>();
        TabControl _botTabs;

        // ---- bot 属性页 ----
        NumericUpDown _numTeam1, _numTeam2;

        // ---- bot AI 页 ----
        CheckBox _chkAiFix, _chkRelocate, _chkShootBack, _chkEngageStop;
        NumericUpDown _numStallWindow, _numRelocateSeconds, _numEngageRange;

        // ---- 占家（AI 页） ----
        NumericUpDown _numCaptureRate, _numTakeBaseWhen;

        // ---- 瞬移（AI 页，卡死救援里） ----
        CheckBox _chkTeleport;
        CheckBox _chkDefendBase;
        CheckBox _chkKillAll;
        ComboBox _cmbMap;
        CheckBox _chkRandomMap;
        TextBox _txtClanTag;
        CheckBox[] _chkCompoRandom;
        RadioButton[] _radDifficulty;
        CheckBox _chkTierRandom;
        CheckBox[] _chkTierPairs;
        NumericUpDown _numEconCrPerDamage, _numEconXpPerDamage;
        NumericUpDown _numEconCrPerKill, _numEconXpPerKill;
        NumericUpDown _numTeleportSeconds, _numTeleportMove, _numTeleportDist;

        // ---- 修履带延迟（AI 页，交火行为里） ----
        NumericUpDown _numRepairDelay, _numRepairChance;

        // ---- 坦克类别组成（双方队伍配置页）：键是 "1_light" / "2_spg" 这种
        readonly Dictionary<string, NumericUpDown> _compoNums = new Dictionary<string, NumericUpDown>();
        Label _lblCompoMine, _lblCompoTheirs;
        CheckBox _chkBotsTakeBase;
        Label _lblCaptureHint2;

        static readonly Random _textColorRnd = new Random();
        static readonly Color[] _textColors = new Color[] {
            Color.FromArgb(200, 40, 40), Color.FromArgb(210, 110, 20),
            Color.FromArgb(30, 120, 60), Color.FromArgb(30, 90, 170),
            Color.FromArgb(130, 60, 160), Color.FromArgb(190, 40, 110),
            Color.FromArgb(20, 130, 130)
        };
        static string RepairMojibake(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            try
            {
                if (s.IndexOf('Ã') < 0 && s.IndexOf('å') < 0 && s.IndexOf('æ') < 0) return s;
                byte[] raw = System.Text.Encoding.GetEncoding(28591).GetBytes(s);
                string fixedText = System.Text.Encoding.UTF8.GetString(raw);
                return fixedText.IndexOf('�') >= 0 ? s : fixedText;
            }
            catch { return s; }
        }

        static Color RandomTextColor()
        {
            return _textColors[_textColorRnd.Next(_textColors.Length)];
        }

        public MainForm()
        {
            // 让所有页面都能用滚轮：文本框/卡片会把滚轮吃掉，这里统一兜住
            Application.AddMessageFilter(this);

            _settings = AppSettings.Load();

            // 语言：exe 旁边 lang\xx.txt；没选过就按系统语言自动判断
            Lang.LoadExternal(Path.Combine(Application.StartupPath, "lang"));
            string langCode = (_settings.Language ?? "").Trim();
            if (langCode.Length == 0 || langCode.Equals("auto", StringComparison.OrdinalIgnoreCase))
                langCode = DetectSystemLanguage();
            _lang.SetLanguage(langCode);

            // 窗口/任务栏图标：直接用嵌入在 exe 里的那个
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            BuildChrome();
            BuildPages();
            ApplyLanguage();
            LoadInitialState();
            HookDirtyTracking(this);
            ClearDirty();
            Shown += delegate
            {
                StartGamePresenceWatch();
                RemoveObsoleteBundledMods();
                RefreshStoreGold();
                };

            MigrateRecordsOnceOnStart();
            CheckNicknameOnStartup();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                _settings.LastClose = DateTime.Now.Ticks.ToString();
                _settings.Save();
            }
            catch { }
            base.OnFormClosing(e);
        }

        // ==================================================================
        // 外框：标题、导航、内容区、底部按钮、状态栏
        // ==================================================================
        void BuildChrome()
        {
            Text = "OH2 Launcher";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 720);
            MinimumSize = new Size(1120, 700);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            Font = PickFont(8.25f);
            BackColor = Color.FromArgb(246, 247, 249);

            const int navWidth = 168;

            // 内容区（Dock=Fill）。
            //
            // WinForms 按 Controls 集合的**逆序**做 Dock 布局：索引大的先排。
            // 所以 Fill 的控件必须最先添加（索引最小），才会最后被布局、
            // 只拿到边框控件剩下的那一块。放最后加会让它先占满整个客户区，
            // 然后被顶栏盖住——表现为页面内容跑到标题上面去。
            _contentPanel = new Panel();
            _contentPanel.Dock = DockStyle.Fill;
            _contentPanel.Padding = new Padding(16, 14, 16, 14);
            // 不能开 AutoScroll：页面是 Dock=Fill，内容一旦被缩放撑大就会
            // 撑出滚动条，滚动条又占宽度，形成来回抖动的循环。
            _contentPanel.AutoScroll = false;
            _contentPanel.BackColor = Color.FromArgb(246, 247, 249);
            Controls.Add(_contentPanel);

            // ---- 顶栏 ----
            var topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 88;   // 标题 + 副标题 + 笑话三行
            topBar.BackColor = Color.White;
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(224, 227, 232)))
                    e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };
            Controls.Add(topBar);

            _lblTitle = new Label();
            _lblTitle.AutoSize = false;
            _lblTitle.Font = new Font(Font.FontFamily, 14f, FontStyle.Bold);
            _lblTitle.Location = new Point(16, 10);
            _lblTitle.Size = new Size(600, 26);   // 标题现在带作者名，要宽一点
            _lblTitle.Text = "OH2 Launcher";
            topBar.Controls.Add(_lblTitle);

            _lblSubtitle = new Label();
            _lblSubtitle.ForeColor = Color.Gray;
            _lblSubtitle.Location = new Point(18, 36);
            _lblSubtitle.Size = new Size(560, 18);
            topBar.Controls.Add(_lblSubtitle);

            // 标题右边：随机笑话（彩色闪烁，见 MainForm.Jokes.cs）
            _lblJoke = new Label();
            _lblJoke.AutoSize = false;
            _lblJoke.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            _lblJoke.ForeColor = Color.FromArgb(220, 60, 50);
            _lblJoke.Location = new Point(420, 14);
            _lblJoke.Size = new Size(480, 22);
            _lblJoke.Text = "";
            _lblJoke.TextAlign = ContentAlignment.MiddleLeft;
            topBar.Controls.Add(_lblJoke);

            _btnLang = new Button();
            _btnLang.Size = new Size(86, 28);
            _btnLang.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnLang.Location = new Point(ClientSize.Width - 102, 16);
            _btnLang.Click += delegate { ShowLanguageMenu(); };
            topBar.Controls.Add(_btnLang);

            var lblLang = new Label();
            lblLang.Text = "语言 / Language";
            lblLang.AutoSize = false;
            lblLang.Size = new Size(112, 28);
            lblLang.Location = new Point(ClientSize.Width - 102 - 116, 16);
            lblLang.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblLang.TextAlign = ContentAlignment.MiddleRight;
            lblLang.ForeColor = Color.FromArgb(120, 124, 130);
            topBar.Controls.Add(lblLang);

            // ---- 左侧导航 ----
            _navPanel = new Panel();
            _navPanel.Dock = DockStyle.Left;
            _navPanel.Width = navWidth;
            _navPanel.BackColor = Color.White;
            _navPanel.Padding = new Padding(0, 8, 0, 0);
            // 导航项可能比窗口高：内层容器 + 自绘竖向滚动条
            _navInner = new Panel();
            _navInner.BackColor = Color.White;
            _navInner.Location = new Point(0, 0);
            _navInner.Size = new Size(navWidth - 22, 8);
            _navPanel.Controls.Add(_navInner);
            _navInner.Paint += delegate(object s, PaintEventArgs e)
            {
                if (_navButtons.Count == 0) return;
                using (var pen = new Pen(Color.FromArgb(228, 228, 232)))
                {
                    foreach (var b in _navButtons.Values)
                    {
                        int y = b.Bottom + 3;
                        e.Graphics.DrawLine(pen, 10, y, _navInner.ClientSize.Width - 10, y);
                    }
                }
            };

            _navScroll = new VScrollBar();
            _navScroll.Dock = DockStyle.Right;
            _navScroll.Width = 16;
            _navScroll.Visible = false;
            _navScroll.ValueChanged += delegate
            {
                _navInner.Top = -_navScroll.Value;
            _navInner.Invalidate();
            _navInner.Invalidate();
                _navPanel.Invalidate();
            };
            _navPanel.Controls.Add(_navScroll);
            _navPanel.Resize += delegate { UpdateNavScroll(); };
            _navPanel.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                if (_navScroll == null || !_navScroll.Visible) return;
                int v = _navScroll.Value - e.Delta / 120 * 42;
                v = Math.Max(_navScroll.Minimum, Math.Min(_navScroll.Maximum - _navScroll.LargeChange + 1, v));
                _navScroll.Value = v;
            };
            _navPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(224, 227, 232)))
                    e.Graphics.DrawLine(pen, _navPanel.ClientSize.Width - 1, 0, _navPanel.ClientSize.Width - 1, _navPanel.ClientSize.Height);
            };

            Controls.Add(_navPanel);

            // ---- 底部按钮栏 ----
            var bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Bottom;
            bottomBar.Height = 64;
            bottomBar.BackColor = Color.White;
            bottomBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(224, 227, 232)))
                    e.Graphics.DrawLine(pen, 0, 0, bottomBar.Width, 0);
            };
            // 日志带先加，Dock 顺序才在按钮栏上面
            InitLogPanel();
            Controls.Add(_logPanel);

            Controls.Add(bottomBar);

            // ---- 状态栏 ----
            _statusStrip = new StatusStrip();
            _statusLabel = new ToolStripStatusLabel();
            _statusLabel.Spring = true;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusStrip.Items.Add(_statusLabel);
            _statusStrip.SizingGrip = false;
            Controls.Add(_statusStrip);

            

            BuildBottomButtons(bottomBar);
        }

        void BuildBottomButtons(Panel bar)
        {
            // 所有按钮排成一行：显示日志放在最左边
            _btnLogToggle = new Button();
            _btnLogToggle.Location = new Point(14, 6);
            _btnLogToggle.Size = new Size(84, 44);
            _btnLogToggle.Text = _lang.T("log.show");
            _btnLogToggle.Click += delegate { ToggleLog(); };
            bar.Controls.Add(_btnLogToggle);

            _btnOpenFolder = MakeBarButton(bar, "", 106, 96);
            _btnOpenFolder.Click += delegate { OnOpenFolder(); };

            _btnOpenSave = MakeBarButton(bar, "", 208, 110);
            _btnOpenSave.Click += delegate { OnOpenSaveFolder(); };

            _btnSave = MakeBarButton(bar, "", 324, 104);
            _btnSave.Click += delegate { ApplyToConfig(); ToastSaved("设置"); };

            _btnApplyNextBar = MakeBarButton(bar, "", 434, 120);
            _btnApplyNextBar.Click += delegate { OnApplyNextBattle(); ToastSaved("下一局设置"); };

            _btnSaveLaunch = new GradientButton();
            _btnSaveLaunch.Size = new Size(140, 44);
            _btnSaveLaunch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSaveLaunch.Location = new Point(bar.Width - 154, 6);
            _btnSaveLaunch.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            _btnSaveLaunch.ForeColor = Color.White;
            _btnSaveLaunch.Click += delegate
            {
                if (_game != null && _game.IsUsable && !ResModsComplete())
                {
                    if (MessageBox.Show(this, _lang.T("launch.notDeployed"), _lang.T("dialog.warn"),
                            MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK)
                        OnDeploy(true);
                    return;
                }
                if (ApplyToConfig()) LaunchGame();
            };
            bar.Controls.Add(_btnSaveLaunch);

            // 提醒文字放按钮下面一行，不再挤在按钮之间
            _barNote = new Label();
            _barNote.Location = new Point(566, 8);
            _barNote.Size = new Size(Math.Max(120, bar.Width - 566 - 160), 44);
            _barNote.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _barNote.ForeColor = Color.FromArgb(200, 30, 30);
            _barNote.Font = new Font(Font.FontFamily, 7f, FontStyle.Regular);
            _barNote.Text = _lang.T("nextBattle.barNote");
            bar.Controls.Add(_barNote);
        }

        Button MakeBarButton(Control parent, string text, int x, int width)
        {
            var b = new Button();
            b.Text = text;
            b.Location = new Point(x, 6);
            b.Size = new Size(width, 44);
            parent.Controls.Add(b);
            return b;
        }

        static Font PickFont(float size)
        {
            foreach (var name in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" })
            {
                try
                {
                    var f = new Font(name, size);
                    if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
                }
                catch { }
            }
            return SystemFonts.MessageBoxFont;
        }

        // ==================================================================
        // 页面构建与切换（具体页面在 MainForm.Pages.cs）
        // ==================================================================
        void BuildPages()
        {
            AddPage("main", BuildMainPage);
            AddPage("missions", BuildPlayerDataPage);
            AddPage("teams", BuildTeamsPage);
            AddPage("bots", BuildBotPage);
            AddPage("cheat", BuildCheatPage);
            AddPage("mods", BuildModsPage);
            AddPage("blacklist", BuildBlacklistPage);
            AddPage("ai", BuildAiPage);
            AddPage("performance", BuildPerformancePage);
            AddPage("tankbook", BuildTankBookPage);
            AddPage("images", BuildImagePage);
            AddPage("saves", BuildSavesPage);
            AddPage("history", BuildHistoryPage);
            AddPage("health", BuildHealthPage);
            AddPage("voice", BuildVoicePage);
            AddPage("chat", BuildChatPage);
            AddPage("store", BuildStorePage);
            AddPage("lottery", BuildLotteryPage);
            AddPage("wish", BuildWishPage);
            AddPage("thanks", BuildThanksPage);
            AddPage("about", BuildAboutPage);
            ApplySavedNavOrder();
            ShowPage("main");
            Shown += delegate
            {
                if (_lblJoke != null && _lblJoke.Text.Length == 0) SetupHeaderJoke();
                PlaceHeaderJoke();
            };
            Resize += delegate { PlaceHeaderJoke(); };
        }

        void AddPage(string key, Func<Panel> builder)
        {
            var page = builder();
            page.Dock = DockStyle.Fill;
            page.Visible = false;

            // 不挂 PageScaler：它按控件包围盒算基准，切页时常因布局未完成
            // 把 _design 算偏，导致整页被纵向压缩、文字叠在一起。
            // 改成所有页面统一滚动（见下面的 AutoScroll）。

            // 内容比可视区高时滚动，而不是压缩
            bool noScroll = (page.Tag as string) == "noscroll";
            page.AutoScroll = !noScroll;
            if (!noScroll && page.AutoScrollMinSize.Height <= 0)
                page.AutoScrollMinSize = new Size(0, 0);
            if (noScroll)
            {
                page.AutoScroll = false;
                page.AutoScrollMinSize = Size.Empty;
            }

            _contentPanel.Controls.Add(page);
            _pages[key] = page;
            LayoutCards(page);   // 初始化一次，宽屏启动时也铺满

            var button = new Button();
            button.Text = "";
            button.Tag = key;
            button.Margin = new Padding(0);
            button.Size = new Size(Math.Max(80, _navPanel.Width - 12 - SystemInformation.VerticalScrollBarWidth - 12), 38);
            button.Location = new Point(6, 8 + _navButtons.Count * 42);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(14, 0, 0, 0);
            button.BackColor = Color.White;
            button.Cursor = Cursors.Hand;
            button.Click += delegate
            {
                if (_navSuppressClick) { _navSuppressClick = false; return; }
                ShowPage(key);
            };
            string navKey = key;
            button.MouseDown += delegate(object s, MouseEventArgs e) { NavMouseDown(navKey, e); };
            button.MouseMove += delegate(object s, MouseEventArgs e) { NavMouseMove(navKey, e); };
            button.MouseUp += delegate(object s, MouseEventArgs e) { NavMouseUp(navKey, e); };

            var navMenu = new ContextMenuStrip();
            navMenu.Items.Add(_lang.T("nav.moveUp"), null, delegate
            {
                var order = CurrentNavOrder();
                int i = order.IndexOf(navKey);
                if (i > 0) MoveNavKey(navKey, i - 1);
            });
            navMenu.Items.Add(_lang.T("nav.moveDown"), null, delegate
            {
                var order = CurrentNavOrder();
                int i = order.IndexOf(navKey);
                if (i >= 0 && i < order.Count - 1) MoveNavKey(navKey, i + 1);
            });
            navMenu.Items.Add(new ToolStripSeparator());
            navMenu.Items.Add(_lang.T("nav.sortName"), null, delegate { SortNavByName(); });
            navMenu.Items.Add(_lang.T("nav.resetOrder"), null, delegate { ResetNavOrder(); });
            button.ContextMenuStrip = navMenu;
            if (key == "store")
            {
                button.ForeColor = Color.FromArgb(200, 30, 30);
                button.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            }
            _navInner.Controls.Add(button);


            _navInner.Height = button.Bottom + 12;
            _navButtons[key] = button;
            UpdateNavScroll();
        }



        void ScrollNavBy(int delta)
        {
            if (_navScroll == null || !_navScroll.Visible) return;
            int v = _navScroll.Value - delta / 120 * 42;
            int max = Math.Max(_navScroll.Minimum, _navScroll.Maximum - _navScroll.LargeChange + 1);
            if (v < _navScroll.Minimum) v = _navScroll.Minimum;
            if (v > max) v = max;
            _navScroll.Value = v;
        }

        void UpdateNavScroll()
        {
            if (_navScroll == null || _navInner == null) return;

            int visible = _navPanel.ClientSize.Height;
            int total = _navInner.Height;
            bool need = total > visible && visible > 40;

            _navScroll.Visible = need;
            if (!need)
            {
                _navScroll.Value = 0;
                _navInner.Top = 0;
                return;
            }

            _navScroll.Minimum = 0;
            _navScroll.Maximum = Math.Max(0, total - 1);
            _navScroll.LargeChange = Math.Max(10, visible - 8);
            _navScroll.SmallChange = 42;

            int max = Math.Max(0, total - _navScroll.LargeChange);
            if (_navScroll.Value > max)
            {
                _navScroll.Value = max;
                _navInner.Top = -max;
            }
            else
            {
                _navInner.Top = -_navScroll.Value;
            _navInner.Invalidate();
            _navInner.Invalidate();
            }
        }

        static readonly string[] NavOrderDefault = { "main", "missions", "teams", "bots", "cheat",
            "blacklist", "ai", "performance", "saves", "mods", "tankbook", "images", "history", "health",
            "voice", "chat", "store", "lottery", "wish", "thanks", "about" };

        string _navDragKey;
        int _navDragStartY;
        bool _navDragMoved;
        bool _navSuppressClick;

        void NavMouseDown(string key, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _navDragKey = key;
            _navDragStartY = e.Y;
            _navDragMoved = false;
        }

        void NavMouseMove(string key, MouseEventArgs e)
        {
            if (_navDragKey != key || e.Button != MouseButtons.Left) return;
            if (!_navDragMoved && Math.Abs(e.Y - _navDragStartY) > 8)
            {
                _navDragMoved = true;
                Button b;
                if (_navButtons.TryGetValue(key, out b)) b.Cursor = Cursors.SizeNS;
            }
        }

        void NavMouseUp(string key, MouseEventArgs e)
        {
            if (_navDragKey != key) return;
            bool moved = _navDragMoved;
            _navDragKey = null;
            _navDragMoved = false;
            Button b;
            if (_navButtons.TryGetValue(key, out b)) b.Cursor = Cursors.Hand;
            if (!moved) return;

            int index = NavIndexAt(_navInner.PointToClient(Cursor.Position));
            MoveNavKey(key, index);
            _navSuppressClick = true;
        }

        int NavIndexAt(Point p)
        {
            int idx = (p.Y - 8) / 42;
            if (idx < 0) idx = 0;
            if (idx >= _navButtons.Count) idx = _navButtons.Count - 1;
            return idx;
        }

        List<string> CurrentNavOrder()
        {
            var list = new List<string>();
            foreach (var kv in _navButtons) list.Add(kv.Key);
            list.Sort(delegate(string a, string b) { return _navButtons[a].Top.CompareTo(_navButtons[b].Top); });
            return list;
        }

        void LayoutNavOrder(List<string> order)
        {
            for (int i = 0; i < order.Count; i++)
            {
                Button b;
                if (_navButtons.TryGetValue(order[i], out b)) b.Top = 8 + i * 42;
            }
            if (order.Count > 0 && _navInner != null)
                _navInner.Height = 8 + order.Count * 42 + 12;
            UpdateNavScroll();
        }

        void MoveNavKey(string key, int targetIndex)
        {
            var order = CurrentNavOrder();
            if (!order.Contains(key)) return;
            order.Remove(key);
            if (targetIndex < 0) targetIndex = 0;
            if (targetIndex > order.Count) targetIndex = order.Count;
            order.Insert(targetIndex, key);
            LayoutNavOrder(order);
            _settings.NavOrder = string.Join(",", order.ToArray());
            _settings.Save();
        }

        void ResetNavOrder()
        {
            _settings.NavOrder = "";
            _settings.Save();
            LayoutNavOrder(new List<string>(NavOrderDefault));
        }

        void SortNavByName()
        {
            var order = CurrentNavOrder();
            order.Sort(delegate(string a, string b) { return string.CompareOrdinal(_navButtons[a].Text, _navButtons[b].Text); });
            LayoutNavOrder(order);
            _settings.NavOrder = string.Join(",", order.ToArray());
            _settings.Save();
        }

        void ApplySavedNavOrder()
        {
            if (_settings == null || string.IsNullOrEmpty(_settings.NavOrder)) return;
            var order = new List<string>();
            foreach (string k in _settings.NavOrder.Split(','))
            {
                string kk = k.Trim();
                if (kk.Length > 0 && _navButtons.ContainsKey(kk) && !order.Contains(kk)) order.Add(kk);
            }
            foreach (string k in NavOrderDefault)
                if (_navButtons.ContainsKey(k) && !order.Contains(k)) order.Add(k);
            LayoutNavOrder(order);
        }

        void ShowPage(string key)
        {
            // 切页时页面会重新填值，这段时间不要触发自动保存/弹窗
            Panel page;
            if (!_pages.TryGetValue(key, out page)) return;
            foreach (var kv in _pages) kv.Value.Visible = false;
            page.Visible = true;
            _currentPage = key;
            if (key == "main") { try { RefreshMapList(); } catch { } }

            // 切到「作弊功能」时自动重新读一次 config.json（启动时游戏目录可能还没填）

            if (key == "missions")
            {
                try { RefreshPlayerData(); } catch { }
            }

            if (key == "teams")
            {
                try { RefreshMapList(); RefreshSchemeList(); } catch { }
            }

            if (key == "mods")
            {
                try { RefreshModRepoList(); } catch { }
            }

            if (key == "history")
            {
                try { SyncRecordsToGame(); } catch { }
            }


            if (key == "store")
            {
                try { FillStore(); } catch { }
            }


            if (key == "cheat" || key == "ai")
            {
                try { LoadOh2Options(); } catch { }
            }

            if (key == "lottery")
            {
                try { UpdateLotteryBalance(); ResetLotteryPool(); } catch { }
            }

            if (key == "chat")
            {
                try { LoadChatConfig(); } catch { }
            }

            if (key == "health")
            {
                try { RunHealthCheck(); } catch { }
            }

            foreach (var kv in _navButtons)
            {
                bool active = kv.Key == key;
                kv.Value.BackColor = active ? Color.FromArgb(232, 240, 254) : Color.White;
                kv.Value.Font = new Font(Font.FontFamily, 9.5f, active ? FontStyle.Bold : FontStyle.Regular);
                kv.Value.ForeColor = kv.Key == "store" || kv.Key == "lottery" || kv.Key == "wish"
                    ? Color.FromArgb(200, 30, 30)
                    : (active ? Color.FromArgb(20, 90, 180) : Color.FromArgb(60, 64, 70));
            }
        }

        // ==================================================================
        // 语言
        // ==================================================================
        void ApplyLanguage()
        {
            Text = _lang.T("app.title");
            MinimumSize = new Size(1120, 700);
            _lblTitle.Text = _lang.T("app.title");
            _lblSubtitle.Text = _lang.T("app.subtitle");
            PlaceHeaderJoke();
            _btnLang.Text = _lang.NativeName;
            _btnOpenFolder.Text = _lang.T("btn.openFolder");
            if (_btnOpenSave != null) _btnOpenSave.Text = _lang.T("btn.openSave");
            if (_btnApplyNextBar != null) _btnApplyNextBar.Text = _lang.T("btn.applyNext");
            if (_btnSchemeApply != null) _btnSchemeApply.Text = _lang.T("scheme.apply");
            if (_btnSchemeSaveAs != null) _btnSchemeSaveAs.Text = _lang.T("scheme.saveAs");
            if (_btnSchemeRename != null) _btnSchemeRename.Text = _lang.T("scheme.rename");
            if (_btnSchemeDelete != null) _btnSchemeDelete.Text = _lang.T("scheme.delete");
            if (_btnBrowse != null) _btnBrowse.Text = _lang.T("btn.browse");
            if (_btnDetect != null) _btnDetect.Text = _lang.T("btn.detect");
            _btnSave.Text = _lang.T("btn.save");
            _btnSaveLaunch.Text = _lang.T("btn.saveLaunch");

            string[] order = { "main", "missions", "teams", "bots", "blacklist", "cheat", "ai", "performance", "saves", "mods", "tankbook", "images", "history", "health", "voice", "chat", "store", "lottery", "wish", "thanks", "about" };

            // 让战斗记录自己跟着文件变化刷新
            try { StartBattleLogWatch(); } catch { }

            // 有用户自定义默认值就先套用
            try { ApplyUserDefaults(); } catch { }
            foreach (var key in order)
                if (_navButtons.ContainsKey(key))
                {
                    _navButtons[key].Text = _lang.T("nav." + key);
                    if (key == "store" || key == "lottery" || key == "wish")
                    {
                        _navButtons[key].ForeColor = Color.FromArgb(200, 30, 30);
                        _navButtons[key].Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
                    }
                }

            RelabelPages();
            UpdatePathStatus();
            UpdateHints();
        }

        // ==================================================================
        // 载入 / 显示
        // ==================================================================
        void LoadInitialState()
        {
            string path = _settings.GamePath;
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                path = GameLocator.Guess();
            if (!string.IsNullOrEmpty(path))
            {
                _settings.GamePath = path;
                _settings.Save();
            }
            SetGame(path);
        }


        /// <summary>
        /// 修正旧版本的 bot 装填默认值。
        ///
        /// 9.8 之前的默认：火炮 33%、反坦 66%；现在默认改为：反坦 80%、火炮 60%。
        /// 只迁移仍等于这两个旧默认值的键，玩家自己改过的不动。
        /// </summary>
        void MigrateBotReloadDefaults()
        {
            if (_config == null || !_config.Loaded) return;
            bool changed = false;
            double v = _config.GetNumber("AI_FIX_BOT_SPG_RELOAD_PCT", 60);
            if (Math.Abs(v - 33.0) < 0.01)
            {
                _config.Set("AI_FIX_BOT_SPG_RELOAD_PCT", 60);
                changed = true;
            }
            v = _config.GetNumber("AI_FIX_BOT_TD_RELOAD_PCT", 80);
            if (Math.Abs(v - 66.0) < 0.01)
            {
                _config.Set("AI_FIX_BOT_TD_RELOAD_PCT", 80);
                changed = true;
            }

            // 延迟引信默认：旧值（2/0.6、3/0.35）统一迁到 2 秒 / 40%
            double dDelay = _config.GetNumber("AI_FIX_DOUBLE_TAP_DELAY", 2.0);
            double dFactor = _config.GetNumber("AI_FIX_DOUBLE_TAP_FACTOR", 0.4);
            bool oldDelay = Math.Abs(dDelay - 2.0) < 0.001 && Math.Abs(dFactor - 0.6) < 0.001;
            bool oldMid = Math.Abs(dDelay - 3.0) < 0.001 && Math.Abs(dFactor - 0.35) < 0.001;
            if (oldDelay || oldMid)
            {
                _config.Set("AI_FIX_DOUBLE_TAP_DELAY", 2.0);
                _config.Set("AI_FIX_DOUBLE_TAP_FACTOR", 0.4);
                changed = true;
            }

            // 旧默认队伍人数 10 / 12 -> 新默认 14 / 15
            double t1 = _config.GetNumber("BOTS_TEAM1_COUNT", 14);
            double t2 = _config.GetNumber("BOTS_TEAM2_COUNT", 15);
            if (Math.Abs(t1 - 10.0) < 0.01 && Math.Abs(t2 - 12.0) < 0.01)
            {
                _config.Set("BOTS_TEAM1_COUNT", 14);
                _config.Set("BOTS_TEAM2_COUNT", 15);
                changed = true;
            }
            if (changed)
            {
                string err;
                if (_config.Save(out err))
                    LogLine("已把火炮/反坦 bot 装填修正为：火炮 60%、反坦 80%");
            }
        }

        void SetGame(string path)
        {
            _game = GameLocator.Inspect(path);
            if (_txtPath != null) _txtPath.Text = _game == null ? "" : _game.Root;
            _config = null;

            if (_game != null && _game.IsModInstalled)
            {
                _config = new ConfigFile(_game.ConfigJsonPath);
                if (_config.Load())
                {
                    MigrateBotReloadDefaults();
                    FillControls();
                    try { SyncChatLinesToGame(); } catch { }
                    ShowStatus(_lang.T("status.loaded") + ": " + _config.Path, false);
                }
                else
                {
                    ShowStatus(_lang.T("status.loadFailed", _config.LastError), true);
                }
            }
            else
            {
                ClearControls();
            }
            UpdatePathStatus();
            UpdateModsPageInfo();
            try { RefreshPlayerData(); } catch { }
        }

        void UpdatePathStatus()
        {
            if (_lblPathStatus == null) return;
            _lblPathStatus.Text = GameLocator.Describe(_game, _lang);
            _lblPathStatus.ForeColor = (_game != null && _game.IsModInstalled)
                ? Color.FromArgb(20, 120, 40) : Color.FromArgb(180, 95, 0);

            // GameLocator 只查 mods 目录 + config.json，可能"半装"也算就绪。
            // 这里用更严的标准覆盖：gui / scripts 两个核心目录齐了才算部署好（audioww 可选）。
            if (_game != null && _game.IsUsable)
            {
                if (ResModsComplete())
                {
                    _lblPathStatus.Text = _lang.T("status.resModsOk");
                    _lblPathStatus.ForeColor = Color.FromArgb(20, 120, 40);
                }
                else
                {
                    _lblPathStatus.Text = _lang.T("status.modNotDeployed");
                    _lblPathStatus.ForeColor = Color.FromArgb(180, 95, 0);
                }
            }

            _lblPathWarn.Text = "";
            if (_game != null && _game.IsUsable && !Deployer.HasPayload)
                _lblPathWarn.Text = _lang.T("status.noPayload", Deployer.PayloadRoot);

            UpdateDeployState();
        }

        /// <summary>res_mods\2.3.1.2 下的三个目录是否齐全。</summary>
        bool ResModsComplete()
        {
            if (_game == null || !_game.IsUsable) return false;
            try
            {
                string root = Path.Combine(_game.Root, Path.Combine("res_mods", "2.3.1.2"));
                // audioww 可选：俄服语音包已移走，没有它不影响功能
                foreach (string name in new string[] { "gui", "scripts" })
                    if (!Directory.Exists(Path.Combine(root, name))) return false;
                return true;
            }
            catch { return false; }
        }

        void UpdateDeployState()
        {
            if (_btnDeployState == null) return;

            if (_game == null || !_game.IsUsable)
            {
                _btnDeployState.Text = _lang.T("deployState.noGame");
                _btnDeployState.ForeColor = Color.Gray;
                _btnDeployState.Enabled = false;
                return;
            }

            if (ResModsComplete())
            {
                _btnDeployState.Text = _lang.T("deployState.done");
                _btnDeployState.ForeColor = Color.FromArgb(20, 120, 40);
                _btnDeployState.Enabled = false;
            }
            else
            {
                _btnDeployState.Text = _lang.T("deployState.need");
                _btnDeployState.ForeColor = Color.FromArgb(190, 40, 40);
                _btnDeployState.Enabled = true;
            }
        }

        void ClearControls()
        {
            _loadingValues = true;
            if (_txtNickname != null) _txtNickname.Text = "";

            // 还没读到 config.json 时，界面也要显示"原版数值"，
            // 否则空白或 0 会让人以为启动器坏了。
            SetNum(_numCountdown, 9);
            // 一键全解锁
            if (_chkUnlockAll != null)
            {
                try { _chkUnlockAll.Text = _lang.T("field.unlockAll"); } catch { }
                int _unlockRaw = 0;
                try
                {
                    if (_config != null && _config.Loaded)
                        int.TryParse(Convert.ToString(_config.Get("ACCOUNT_UNLOCK_ALL")), out _unlockRaw);
                }
                catch { }
                _chkUnlockAll.Checked = _unlockRaw != 0;
            }

            SetNum(_numDmgMult, 1.0);
            SetNum(_numAmmoMult, 1.5);
            SetNum(_numHpMult, 1.0);
            SetNum(_numArmorMult, 1.0);
            SetNum(_numReloadMult, 1.0);
            SetNum(_numVisionMult, 1.0);
            SetNum(_numCamoMult, 1.0);
            foreach (var kv in _botNums) SetNum(kv.Value, DefaultBotPercent(kv.Key) / 100.0);
            SetNum(_numTeam1, 10);
            SetNum(_numTeam2, 12);
            SetNum(_numStallWindow, 20);
            SetNum(_numRelocateSeconds, 20);
            SetNum(_numEngageRange, 400);
            SetNum(_numCaptureRate, 1.0);
            SetNum(_numTakeBaseWhen, 5);
            if (_chkBotsTakeBase != null) _chkBotsTakeBase.Checked = true;
            SetNum(_numTeleportSeconds, 35);
            SetNum(_numTeleportMove, 5);
            SetNum(_numTeleportDist, 60);
            if (_chkTeleport != null) _chkTeleport.Checked = true;
            SetNum(_numRepairDelay, 5);
            SetNum(_numRepairChance, 70);
            if (_chkAiFix != null) _chkAiFix.Checked = true;
            if (_chkRelocate != null) _chkRelocate.Checked = true;
            if (_chkShootBack != null) _chkShootBack.Checked = true;
            if (_chkEngageStop != null) _chkEngageStop.Checked = true;

            SetAllEnabled(false);
            _loadingValues = false;
        }

        void SetAllEnabled(bool on)
        {
            Control[] all = {
                _txtNickname, _numCountdown, _numDmgMult,
                _numAmmoMult, _numHpMult, _numArmorMult, _numReloadMult, _numVisionMult,
                _numCamoMult, _numTeam1, _numTeam2,
                _chkAiFix, _chkRelocate,
                _chkShootBack, _chkEngageStop, _numStallWindow, _numRelocateSeconds,
                _numEngageRange, _numCaptureRate, _numTakeBaseWhen, _chkBotsTakeBase,
                _chkTeleport, _numTeleportSeconds, _numTeleportMove, _numTeleportDist,
                _numRepairDelay, _numRepairChance
            };
            foreach (var box in _botNums.Values)
                if (box != null) box.Enabled = on;
            foreach (var box in _compoNums.Values)
                if (box != null) box.Enabled = on;
            foreach (var c in all)
                if (c != null) c.Enabled = on;
            if (_btnSave != null) _btnSave.Enabled = on;
        }

        // ==================================================================
        // 事件
        // ==================================================================
        void OnBrowse()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = _lang.T("dialog.selectFolder");
                dlg.ShowNewFolderButton = false;
                if (!string.IsNullOrEmpty(_settings.GamePath) && Directory.Exists(_settings.GamePath))
                    dlg.SelectedPath = _settings.GamePath;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                var g = GameLocator.Inspect(dlg.SelectedPath);
                if (!g.HasGameExe)
                    MessageBox.Show(this, _lang.T("status.noExe"), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);

                _settings.GamePath = g.Root;
                _settings.Save();
                SetGame(g.Root);
            }
        }

        void OnDetect()
        {
            string found = GameLocator.Guess();
            if (string.IsNullOrEmpty(found))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _settings.GamePath = found;
            _settings.Save();
            SetGame(found);
        }

        void OnDeploy(bool skipConfirm = false)
        {
            if (_game == null || !_game.IsUsable)
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!EnsureGameClosed("部署 mod")) return;
            if (!Deployer.HasPayload)
            {
                MessageBox.Show(this, _lang.T("status.noPayload", Deployer.PayloadRoot),
                    _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            long needed, free;
            if (Deployer.CheckSpace(_game.Root, out needed, out free) && needed > free)
            {
                MessageBox.Show(this, _lang.T("dialog.noSpace", needed / (1024 * 1024), free / (1024 * 1024)),
                    _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 从"需要部署"那行点进来的不再问一遍，那个按钮本身就是在表达意图
            if (!skipConfirm && MessageBox.Show(this, _lang.T("dialog.deployAsk", _game.Root), _lang.T("dialog.deployTitle"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            _statusLabel.Text = _lang.T("status.deploying");
            DeployAsync(delegate(DeployResult result)
            {
                if (result.Errors.Count > 0 || result.Message.Length > 0)
                {
                    string detail = result.Message;
                    if (result.Errors.Count > 0)
                        detail += (detail.Length > 0 ? "\r\n" : "") + string.Join("\r\n", result.Errors.ToArray());
                    MessageBox.Show(this, _lang.T("status.deployFailed", detail), _lang.T("dialog.error"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    _statusLabel.Text = _lang.T("status.deployDone", result.Copied + result.Overwritten);
                if (result.Missing > 0)
                {
                    string sample = string.Join("\r\n", result.MissingSample.ToArray());
                    LogLine("! 部署不完整，缺 " + result.Missing + " 个文件");
                    MessageBox.Show(this, _lang.T("status.deployMissing", result.Missing, sample),
                        _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                }
                SetGame(_game.Root);
            });
        }

        void OnOpenFolder()
        {
            if (_game == null || !Directory.Exists(_game.Root)) return;
            try { Process.Start("explorer.exe", "\"" + _game.Root + "\""); }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        void MigrateRecordsOnceOnStart()
        {
            try { MigrateRecordsIfNeeded(); } catch { }
        }

        void LaunchGame()
        {
            if (FocusRunningGame()) return;
            if (_game == null || !_game.HasGameExe)
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                // 关键文件缺失就别启动，进去也是崩
                int missing = Deployer.CountMissingCritical(_game.Root);
                if (missing > 0)
                {
                    if (MessageBox.Show(this, _lang.T("launch.incomplete", missing),
                            _lang.T("dialog.warn"), MessageBoxButtons.OKCancel,
                            MessageBoxIcon.Warning) == DialogResult.OK)
                    {
                        OnDeploy(true);
                    }
                    return;
                }

                SyncRecordsToGame();

                var psi = new ProcessStartInfo(_game.ExePath);
                psi.WorkingDirectory = _game.Root;
                psi.UseShellExecute = true;
                var gameProc = Process.Start(psi);

                // 按钮变灰，防止连点开出第二个客户端
                SetLaunchButtons(false);
                // 切到战斗记录页，打完回来直接看结果
                try { ShowPage("history"); } catch { }
                _statusLabel.Text = _lang.T("status.launching");
                LogLine("启动游戏：" + _game.Root);
                MarkLogBaseline();
                // 启动器保持打开：方便游戏里切回来改配置、看日志。
                try { Application.DoEvents(); } catch { }

                // 用轮询判断游戏是否还在跑：UseShellExecute 时拿到的进程
                // 未必是游戏本体，Exited 可能立刻触发，按钮就会马上恢复。
                StartGameWatch();
            }
            catch (Exception ex) { ShowError(_lang.T("status.launchFailed", ex.Message)); LogError("启动游戏", ex); }
        }

        /// <summary>游戏进程还在不在（按进程名判断，最可靠）。</summary>
        static bool IsGameRunning()
        {
            try
            {
                var running = Process.GetProcessesByName("WorldOfTanks");
                return running != null && running.Length > 0;
            }
            catch { return false; }
        }

        void StartGamePresenceWatch()
        {
            if (_gamePresenceWatch != null) return;

            _gameWasRunning = IsGameRunning();
            if (_gameWasRunning) SetLaunchButtons(false);

            _gamePresenceWatch = new Timer();
            _gamePresenceWatch.Interval = 2000;
            _gamePresenceWatch.Tick += delegate
            {
                try
                {
                    if (IsDisposed || Disposing) return;
                    bool running = IsGameRunning();
                    if (running == _gameWasRunning) return;
                    _gameWasRunning = running;

                    if (running)
                    {
                        SetLaunchButtons(false);
                        if (_statusLabel != null) _statusLabel.Text = _lang.T("status.gameRunning");
                        LogLine("检测到游戏已启动（非启动器启动），按钮已禁用");
                    }
                    else
                    {
                        SetLaunchButtons(true);
                        if (_statusLabel != null) _statusLabel.Text = _lang.T("status.gameClosed");
                        try { SyncRecordsFromGame(); } catch { }
                        try { AutoBackupOnGameExit(); } catch { }
                        LogLine("检测到游戏已退出，按钮已恢复");
                    }
                }
                catch { }
            };
            _gamePresenceWatch.Start();
        }

        /// <summary>每 2 秒看一次游戏是否退出，退出后恢复按钮。</summary>
        void StartGameWatch()
        {
            if (_gameWatch != null) return;
            _gameWatch = new Timer();
            _gameWatch.Interval = 2000;
            _gameWatch.Tick += delegate
            {
                try
                {
                    if (IsDisposed || Disposing) return;
                    if (IsGameRunning()) return;
                    SetLaunchButtons(true);
                    _gameWatch.Stop();
                    _gameWatch.Dispose();
                    _gameWatch = null;
                    if (_statusLabel != null) _statusLabel.Text = _lang.T("status.gameClosed");
                    try { SyncRecordsFromGame(); } catch { }
                    try { CheckCrashAfterExit(); } catch { }
                }
                catch { }
            };
            _gameWatch.Start();
        }

        /// <summary>统一控制"保存并启动游戏"的可用性。</summary>
        void SetLaunchButtons(bool enabled)
        {
            if (_btnSaveLaunch != null) _btnSaveLaunch.Enabled = enabled;
            if (_btnSave != null) _btnSave.Enabled = enabled;
        }

        /// <summary>
        /// 清理 %APPDATA%\Wargaming.net（存档、缓存、日志都在这里）。
        /// 存档坏了会导致进不去游戏，清理前会先把存档自动备份一份。
        /// </summary>
        void CleanWargamingAppData()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string wg = Path.Combine(appData, "Wargaming.net");

            if (!Directory.Exists(wg))
            {
                MessageBox.Show(this, _lang.T("clean.none", wg), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, _lang.T("clean.confirm", wg), _lang.T("clean.title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            // 先自动备份存档目录
            string backup = null;
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_清理前";
                backup = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups"), stamp);
                string saveDir = Path.Combine(wg, Path.Combine("WorldOfTanks", "offhangar2"));
                if (Directory.Exists(saveDir))
                {
                    string target = Path.Combine(backup, "offhangar2");
                    Directory.CreateDirectory(target);
                    CopyTree(saveDir, target, 5000);
                    File.WriteAllText(Path.Combine(backup, "还原说明.txt"),
                        "清理 %APPDATA%\\Wargaming.net 之前的存档备份。\r\n\r\n" +
                        "原位置：%APPDATA%\\Wargaming.net\\WorldOfTanks\\offhangar2\\\r\n" +
                        "要还原，把本目录 offhangar2 里的文件复制回去，覆盖同名文件即可。\r\n",
                        new System.Text.UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                if (MessageBox.Show(this, _lang.T("clean.backupFailed", ex.Message), _lang.T("dialog.warn"),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                    return;
                backup = null;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                Directory.Delete(wg, true);
                Cursor = Cursors.Default;

                LogLine("已清理 %APPDATA%\\Wargaming.net" + (backup != null ? "（存档备份：" + backup + "）" : ""));
                MessageBox.Show(this,
                    _lang.T("clean.done", backup ?? _lang.T("clean.noBackup")),
                    _lang.T("dialog.info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                LogLine("! 清理失败：" + ex.Message);
                MessageBox.Show(this, _lang.T("clean.failed", ex.Message), _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OnOpenSaveFolder()
        {
            try
            {
                string dir = SaveRootDir;
                if (!Directory.Exists(dir))
                {
                    MessageBox.Show(this, _lang.T("status.noSaveDir"), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        void ShowError(string message)
        {
            MessageBox.Show(this, message, _lang.T("dialog.error"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        void ShowStatus(string text, bool isError)
        {
            if (_statusLabel != null) _statusLabel.Text = text;
        }

        /// <summary>滚轮兜底：鼠标在哪个页面上，就滚哪个页面（列表/表格自己可滚时让给它们）。</summary>
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(POINT p);

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A) return false;

            // 鼠标悬在左侧导航上：滚导航，不动页面
            try
            {
                if (_navPanel != null && _navScroll != null && _navScroll.Visible &&
                    _navPanel.RectangleToScreen(_navPanel.ClientRectangle).Contains(Cursor.Position))
                {
                    ScrollNavBy((short)((long)m.WParam >> 16));
                    return true;
                }
            }
            catch { }
            try
            {
                // 用 WindowFromPoint 拿到鼠标正下方最深的那一层控件
                // （GetChildAtPoint 只返回直接子控件，数值框内部的编辑框会被漏掉）
                var pt = new POINT();
                pt.X = Cursor.Position.X;
                pt.Y = Cursor.Position.Y;
                IntPtr hWndUnder = WindowFromPoint(pt);
                Control c = hWndUnder != IntPtr.Zero ? Control.FromChildHandle(hWndUnder) : null;
                if (c == null) c = GetChildAtPoint(PointToClient(Cursor.Position), GetChildAtPointSkip.Invisible);
                if (c == null) return false;

                // 数值框：滚轮不要改数值，改成滚页面
                bool overNumeric = false;
                for (Control n = c; n != null; n = n.Parent)
                {
                    if (n is NumericUpDown) { overNumeric = true; break; }
                }
                if (overNumeric)
                {
                    Control np = c;
                    while (np != null && np.Parent != _contentPanel) np = np.Parent;
                    var numPage = np as Panel;
                    if (numPage != null && numPage.AutoScroll)
                    {
                        int d0 = (short)((long)m.WParam >> 16);
                        int cur0 = -numPage.AutoScrollPosition.Y;
                        int next0 = cur0 - d0 / 2;
                        if (next0 < 0) next0 = 0;
                        numPage.AutoScrollPosition = new Point(0, next0);
                    }
                    return true;   // 吃掉滚轮，NumericUpDown 收不到
                }

                // 先看鼠标下面有没有能自己滚的控件（mod 列表、战斗记录列表等）
                for (Control p = c; p != null && p != _contentPanel; p = p.Parent)
                {
                    var sc = p as ScrollableControl;
                    if (sc != null && sc != c && sc.VerticalScroll.Visible) return false;
                    if (sc != null && sc.AutoScroll && sc.VerticalScroll.Maximum > 0 &&
                        sc.VerticalScroll.Visible) return false;
                }

                Control page = c;
                while (page != null && page.Parent != _contentPanel) page = page.Parent;
                var panel = page as Panel;
                if (panel == null || !panel.AutoScroll) return false;

                int delta = (short)((long)m.WParam >> 16);
                int cur = -panel.AutoScrollPosition.Y;
                int next = cur - delta / 2;
                if (next < 0) next = 0;
                panel.AutoScrollPosition = new Point(0, next);
                return true;
            }
            catch { return false; }
        }
    }
}
