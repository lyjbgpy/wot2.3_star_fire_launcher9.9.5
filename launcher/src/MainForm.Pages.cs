// MainForm.Pages.cs - 各页面的界面构建
//
// 每个 Build*Page 返回一个装好控件的 Panel。控件字段定义在 MainForm.cs。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        // ---- 各页面的文字标签，ApplyLanguage 时要重新赋值 ----
        readonly List<Label> _relabel = new List<Label>();
        readonly List<string> _relabelKeys = new List<string>();

        // mod 管理页的动态信息
        Label _lblModsPayloadInfo, _lblModsGameInfo, _lblModsList;
        // 存档页
        Label _lblSavesInfo;
        // 玩家属性提示
        Label _lblPlayerHint, _lblAmmoHint;
        // bot 页的说明
        Label _lblBotNote;

        // ==================================================================
        // bot 属性表的两个维度
        // ==================================================================
        static readonly string[] BotClasses = { "light", "medium", "heavy", "td", "spg" };
        static readonly string[] BotClassKeys = { "class.light", "class.medium", "class.heavy", "class.td", "class.spg" };
        static readonly string[] BotStats = { "RELOAD", "DAMAGE", "ARMOR", "VISION", "CAMO", "PEN" };
        static readonly string[] BotStatKeys = { "stat.reload", "stat.damage", "stat.armor", "stat.vision", "stat.camo", "stat.pen" };

        /// <summary>
        /// 某个 bot 项的原版默认百分比。
        /// 只有两项不是 100%：反坦克炮装填 80%（略快）、火炮装填 60%（快 1.67 倍）。
        /// </summary>
        static double DefaultBotPercent(string key)
        {
            if (key == "td_RELOAD") return 80.0;
            if (key == "spg_RELOAD") return 60.0;
            return 100.0;
        }

        // ==================================================================
        // 通用小工具
        // ==================================================================
        Label AddLabel(Control parent, string textKey, int x, int y, int width)
        {
            var l = new Label();
            l.Location = new Point(x, y);
            l.Size = new Size(width, 20);
            l.Text = _lang.T(textKey);
            parent.Controls.Add(l);
            _relabel.Add(l);
            _relabelKeys.Add(textKey);
            return l;
        }

        Label AddRawLabel(Control parent, string text, int x, int y, int width, Color color, Font font)
        {
            var l = new Label();
            l.Location = new Point(x, y);
            l.Size = new Size(width, 20);
            l.Text = text;
            if (color != Color.Empty) l.ForeColor = color;
            if (font != null) l.Font = font;
            parent.Controls.Add(l);
            return l;
        }

        NumericUpDown AddNum(Control parent, int x, int y, decimal min, decimal max,
                             decimal value, decimal step, int decimals, int width)
        {
            var n = new NumericUpDown();
            n.Location = new Point(x, y);
            n.Size = new Size(width, 23);
            n.Minimum = min;
            n.Maximum = max;
            n.Increment = step;
            n.DecimalPlaces = decimals;
            n.Value = Clamp(value, min, max);
            parent.Controls.Add(n);
            return n;
        }

        static decimal Clamp(decimal v, decimal min, decimal max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        /// <summary>一张白色边框卡片：GroupBox 太丑，用 Panel + 标题标签代替</summary>
        /// <summary>窗口尺寸变化时，把该页所有卡片按可用宽度铺开并居中。</summary>
        void LayoutCards(Control page)
        {
            System.Collections.Generic.List<Panel> list;
            if (page == null || !_cardsByPage.TryGetValue(page, out list)) return;

            // 预留竖向滚动条宽度，避免出现横向滚动条
            int avail = page.ClientSize.Width - 32 - SystemInformation.VerticalScrollBarWidth;
            if (avail < 700) avail = 700;
            else if (avail > 1100) avail = 1100;
            int left = Math.Max(16, (page.ClientSize.Width - avail) / 2);

            int bottom = 0;
            foreach (var card in list)
            {
                card.Left = left;
                card.Width = avail;
                if (card.Bottom > bottom) bottom = card.Bottom;
            }

            // 页面高度按最后一张卡片收尾，不要留一大段空白
            var sc = page as ScrollableControl;
            if (sc != null && sc.AutoScroll)
            {
                sc.AutoScrollMinSize = new Size(0, bottom + 16);
                // 卡片是定宽布局，窄窗口时宁可裁一点也不要横向滚动条
                try { sc.HorizontalScroll.Enabled = false; } catch { }
            }
        }

        Panel AddCard(Control parent, string titleKey, int x, int y, int width, int height)
        {
            var card = new Panel();
            card.Location = new Point(x, y);
            card.Size = new Size(width, height);
            card.BackColor = Color.White;
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(226, 229, 234)))
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };
            parent.Controls.Add(card);

            // 响应式：窗口变宽时卡片跟着变宽（窄屏保持 780 设计宽度）
            System.Collections.Generic.List<Panel> cardList;
            if (!_cardsByPage.TryGetValue(parent, out cardList))
            {
                cardList = new System.Collections.Generic.List<Panel>();
                _cardsByPage[parent] = cardList;
                parent.Resize += delegate { LayoutCards(parent); };
            }
            cardList.Add(card);

            if (!string.IsNullOrEmpty(titleKey))
            {
                var t = new Label();
                t.Location = new Point(14, 10);
                t.Size = new Size(width - 28, 20);
                t.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
                t.ForeColor = Color.FromArgb(40, 44, 52);
                t.Text = _lang.T(titleKey);
                card.Controls.Add(t);
                _relabel.Add(t);
                _relabelKeys.Add(titleKey);
            }
            return card;
        }

        // ==================================================================
        // 非原版数值变红
        //
        // 一屏 50 多个数值输入框，改过哪几项很难一眼看出来。规则很简单：
        // 只要不是 100%（玩家那栏是 1.00 倍），标签就变红并加粗。
        // ==================================================================
        static readonly Color StatNormal = Color.FromArgb(28, 32, 38);
        static readonly Color StatChanged = Color.FromArgb(200, 38, 38);

        readonly List<KeyValuePair<Label, NumericUpDown>> _statPairs =
            new List<KeyValuePair<Label, NumericUpDown>>();

        void TrackStat(Label label, NumericUpDown num, double baseline)
        {
            num.Tag = baseline;
            _statPairs.Add(new KeyValuePair<Label, NumericUpDown>(label, num));
            num.ValueChanged += delegate { UpdateStatColor(label, num); };
            UpdateStatColor(label, num);
        }

        void UpdateStatColor(Label label, NumericUpDown num)
        {
            if (label == null || num == null || label.IsDisposed) return;
            double baseline = (num.Tag is double) ? (double)num.Tag : 1.0;
            bool changed = Math.Abs((double)num.Value - baseline) > 1e-9;

            label.ForeColor = changed ? StatChanged : StatNormal;
            label.Font = new Font(label.Font, changed ? FontStyle.Bold : FontStyle.Regular);

            // bot 的项在分页里，页签标题也要跟着变
            if (num.Parent is TabPage) UpdateTabColors();
        }

        // ==================================================================
        // 分页标题也跟着变红
        //
        // TabPage 的文字颜色是系统绘制的，改不了，所以整排页签改成自绘：
        // 只要那一页里有任何一项不是 100%，标题就红 + 加粗。
        // ==================================================================
        void UpdateTabColors()
        {
            if (_botTabs == null) return;

            for (int i = 0; i < _botTabs.TabPages.Count; i++)
            {
                TabPage tab = _botTabs.TabPages[i];
                bool changed = false;
                foreach (Control c in tab.Controls)
                {
                    NumericUpDown num = c as NumericUpDown;
                    if (num == null) continue;
                    double baseline = (num.Tag is double) ? (double)num.Tag : 100.0;
                    if (Math.Abs((double)num.Value - baseline) > 1e-9) { changed = true; break; }
                }
                tab.Tag = changed;
            }
            _botTabs.Invalidate();
        }

        void DrawBotTab(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _botTabs.TabPages.Count) return;

            TabPage tab = _botTabs.TabPages[e.Index];
            bool changed = tab.Tag is bool && (bool)tab.Tag;

            // 必须用 e.State：自绘模式下 SelectedIndex 与绘制时机不同步
            bool selected = (e.State & DrawItemState.Selected) != 0;

            Rectangle r = e.Bounds;
            using (var back = new SolidBrush(selected
                ? Color.White : Color.FromArgb(242, 243, 246)))
                e.Graphics.FillRectangle(back, r);

            Color fore = changed ? StatChanged : Color.FromArgb(44, 48, 54);
            using (var f = new Font(Font.FontFamily, 9f, changed ? FontStyle.Bold : FontStyle.Regular))
            using (var brush = new SolidBrush(fore))
            using (var sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                e.Graphics.DrawString(tab.Text, f, brush, r, sf);
            }
        }

        /// <summary>玩家属性一行：倍率写法，基准 1.00</summary>
        NumericUpDown AddPlayerStat(Control parent, string labelKey, int labelX, int inputX,
                                    ref int y, decimal value, int gap, int width)
        {
            var label = AddLabel(parent, labelKey, labelX, y, 175);
            var num = AddNum(parent, inputX, y - 2, 0.05m, 50m, value, 0.1m, 1, width);
            AddRawLabel(parent, "x", inputX + width + 6, y, 18, Color.Gray, null);
            TrackStat(label, num, 1.0);
            y += gap;
            return num;
        }

        /// <summary>bot 属性一行：百分比写法，基准 100%</summary>
        NumericUpDown AddBotStat(Control parent, string labelKey, int labelX, int inputX,
                                 ref int y, decimal value, int gap)
        {
            var label = AddLabel(parent, labelKey, labelX, y, 150);
            var num = AddNum(parent, inputX, y - 2, 0.05m, 5m, value, 0.05m, 1, 78);
            AddRawLabel(parent, "x", inputX + 84, y, 20, Color.Gray, null);
            TrackStat(label, num, 1.0);
            y += gap;
            return num;
        }

        // ==================================================================
        // 页面 1：主界面
        // ==================================================================
        Panel BuildMainPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            // ---- 游戏目录 ----
            var card = AddCard(page, "group.path", 0, 0, width, 250);

            _txtPath = new TextBox();
            _txtPath.Location = new Point(14, 36);
            _txtPath.Size = new Size(width - 28 - 100 - 100 - 16, 23);
            _txtPath.ReadOnly = true;
            card.Controls.Add(_txtPath);

            _btnBrowse = new Button();
            _btnBrowse.Location = new Point(_txtPath.Right + 8, 35);
            _btnBrowse.Size = new Size(94, 25);
            _btnBrowse.Click += delegate { OnBrowse(); };
            card.Controls.Add(_btnBrowse);

            _btnDetect = new Button();
            _btnDetect.Location = new Point(_btnBrowse.Right + 8, 35);
            _btnDetect.Size = new Size(94, 25);
            _btnDetect.Click += delegate { OnDetect(); };
            card.Controls.Add(_btnDetect);

            _lblPathStatus = new Label();
            _lblPathStatus.Location = new Point(16, 68);
            _lblPathStatus.Size = new Size(width - 32, 18);
            card.Controls.Add(_lblPathStatus);

            _lblPathWarn = new Label();
            _lblPathWarn.Location = new Point(16, 86);
            _lblPathWarn.Size = new Size(width - 32, 18);
            _lblPathWarn.ForeColor = Color.FromArgb(180, 95, 0);
            card.Controls.Add(_lblPathWarn);

            // 部署状态：一眼看出 res_mods 齐没齐，点一下直接去 mod 管理页
            _btnDeployState = new Button();
            _btnDeployState.Location = new Point(16, 108);
            _btnDeployState.Size = new Size(width - 32, 26);
            _btnDeployState.TextAlign = ContentAlignment.MiddleLeft;
            _btnDeployState.FlatStyle = FlatStyle.Flat;
            _btnDeployState.FlatAppearance.BorderColor = Color.FromArgb(226, 229, 234);
            _btnDeployState.BackColor = Color.FromArgb(250, 251, 252);
            _btnDeployState.Font = new Font(Font.FontFamily, 9f, FontStyle.Regular);
            _btnDeployState.Cursor = Cursors.Hand;
            _btnDeployState.Click += delegate
            {
                if (!_btnDeployState.Enabled) return;
                // 直接部署，不再跳转：这个按钮本来就是"点一下把文件装进去"
                DeployWithBar(_barDeployState, delegate(DeployResult r) { AfterDeploy(r); });
            };
            card.Controls.Add(_btnDeployState);

            // 兜底入口：游戏打不开时不再让人到处找部署按钮
            var btnRedeploy = new Button();
            btnRedeploy.Location = new Point(16, 140);
            btnRedeploy.Size = new Size(width - 32, 26);
            btnRedeploy.Text = _lang.T("btn.redeploy");
            btnRedeploy.TextAlign = ContentAlignment.MiddleLeft;
            btnRedeploy.FlatStyle = FlatStyle.Flat;
            btnRedeploy.FlatAppearance.BorderColor = Color.FromArgb(226, 229, 234);
            btnRedeploy.BackColor = Color.FromArgb(252, 246, 246);
            btnRedeploy.ForeColor = Color.FromArgb(170, 60, 60);
            btnRedeploy.Font = new Font(Font.FontFamily, 9f, FontStyle.Regular);
            btnRedeploy.Cursor = Cursors.Hand;
            btnRedeploy.Click += delegate { DeployWithBar(_barRedeploy, delegate(DeployResult r) { AfterDeploy(r); }, true); };
            card.Controls.Add(btnRedeploy);

            // 清理 %APPDATA%\Wargaming.net（存档/缓存坏了导致进不去游戏时用）
            var btnCleanAppData = new Button();
            btnCleanAppData.Location = new Point(16, 204);
            btnCleanAppData.Size = new Size(150, 26);
            btnCleanAppData.Text = _lang.T("btn.cleanAppData");
            btnCleanAppData.TextAlign = ContentAlignment.MiddleLeft;
            btnCleanAppData.FlatStyle = FlatStyle.Flat;
            btnCleanAppData.FlatAppearance.BorderColor = Color.FromArgb(226, 229, 234);
            btnCleanAppData.BackColor = Color.FromArgb(252, 249, 244);
            btnCleanAppData.ForeColor = Color.FromArgb(150, 95, 30);
            btnCleanAppData.Font = new Font(Font.FontFamily, 9f, FontStyle.Regular);
            btnCleanAppData.Cursor = Cursors.Hand;
            btnCleanAppData.Click += delegate { CleanWargamingAppData(); };
            card.Controls.Add(btnCleanAppData);

            // 四个按钮 2×2 排布，每个右侧预留进度条
            LayoutDeployButtons(card, _btnDeployState, btnRedeploy, btnCleanAppData);

            // 「重新部署」的说明：它会清空 res_mods\2.3.1.2 再装
            AddRawLabel(card, _lang.T("deploy.redeployHint"), 16, 186, width - 32,
                Color.FromArgb(150, 80, 60), new Font(Font.FontFamily, 8.5f, FontStyle.Bold));
            AddRawLabel(card, _lang.T("deploy.redeployHint2"), 16, 208, width - 32,
                Color.FromArgb(110, 110, 115), new Font(Font.FontFamily, 8.25f, FontStyle.Regular));
            AddRawLabel(card, _lang.T("deploy.saveHint"), 16, 228, width - 32,
                Color.FromArgb(180, 60, 40), new Font(Font.FontFamily, 8.5f, FontStyle.Bold));


            // ---- 账号 ----
            var acc = AddCard(page, "group.account", 0, 262, width, 90);
            AddLabel(acc, "field.nickname", 16, 38, 110);

            AddLabel(acc, "field.clanTag", 400, 40, 90);
            _txtClanTag = new TextBox();
            _txtClanTag.Location = new Point(494, 37);
            _txtClanTag.Size = new Size(80, 23);
            acc.Controls.Add(_txtClanTag);

            _txtNickname = new TextBox();
            _txtNickname.Location = new Point(130, 36);
            _txtNickname.Size = new Size(260, 23);
            _txtNickname.MaxLength = 24;
            acc.Controls.Add(_txtNickname);
            AddRawLabel(acc, _lang.T("nickname.hint"), 16, 66, width - 32, Color.Gray, null);



            // ---- 战斗 ----
            var battle = AddCard(page, "group.battle", 0, 358, width, 118);

            // ---- 设置方案 ----
            var scheme = AddCard(page, "group.scheme", 0, 486, width, 118);

            AddLabel(scheme, "scheme.label", 16, 42, 70);
            _cmbScheme = new ComboBox();
            _cmbScheme.Location = new Point(92, 40);
            _cmbScheme.Size = new Size(250, 23);
            _cmbScheme.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbScheme.SelectedIndexChanged += delegate { UpdateSchemeButtons(); };
            scheme.Controls.Add(_cmbScheme);

            _btnSchemeApply = new Button();
            _btnSchemeApply.Location = new Point(350, 38);
            _btnSchemeApply.Size = new Size(92, 26);
            _btnSchemeApply.Text = _lang.T("scheme.apply");
            _btnSchemeApply.Click += delegate { ApplySelectedScheme(); ToastSaved("方案"); };
            scheme.Controls.Add(_btnSchemeApply);

            _btnSchemeNew = new Button();
            _btnSchemeNew.Location = new Point(448, 38);
            _btnSchemeNew.Size = new Size(92, 26);
            _btnSchemeNew.Text = _lang.T("scheme.create");
            _btnSchemeNew.Click += delegate { CreateScheme(); };
            scheme.Controls.Add(_btnSchemeNew);

            _btnSchemeSaveAs = new Button();
            _btnSchemeSaveAs.Location = new Point(546, 38);
            _btnSchemeSaveAs.Size = new Size(92, 26);
            _btnSchemeSaveAs.Text = _lang.T("scheme.saveAs");
            _btnSchemeSaveAs.Click += delegate { SaveSchemeAs(); ToastSaved("方案"); };
            scheme.Controls.Add(_btnSchemeSaveAs);

            _btnSchemeRename = new Button();
            _btnSchemeRename.Location = new Point(644, 38);
            _btnSchemeRename.Size = new Size(68, 26);
            _btnSchemeRename.Text = _lang.T("scheme.rename");
            _btnSchemeRename.Click += delegate { RenameScheme(); };
            scheme.Controls.Add(_btnSchemeRename);

            _btnSchemeDelete = new Button();
            _btnSchemeDelete.Location = new Point(718, 38);
            _btnSchemeDelete.Size = new Size(50, 26);
            _btnSchemeDelete.Text = _lang.T("scheme.delete");
            _btnSchemeDelete.Click += delegate { DeleteScheme(); };
            scheme.Controls.Add(_btnSchemeDelete);

            _lblSchemeHint = AddRawLabel(scheme, "", 16, 74, width - 32, Color.Gray, null);

            // 高级账号状态
            AddLabel(battle, "field.countdown", 16, 40, 150);
            _numCountdown = AddNum(battle, 180, 38, 0, 300, 6, 1, 0, 80);

            _chkKillAll = null;      // F9 秒杀开关已移到「作弊功能」页


            // ---- 下一局热重载 ----
            AddLabel(battle, "field.map", 16, 76, 60);
            _cmbMap = new ComboBox();
            _cmbMap.Location = new Point(80, 73);
            _cmbMap.Size = new Size(220, 24);
            _cmbMap.DropDownStyle = ComboBoxStyle.DropDownList;
            battle.Controls.Add(_cmbMap);

            _chkRandomMap = new CheckBox();
            _chkRandomMap.Location = new Point(316, 76);
            _chkRandomMap.Size = new Size(110, 22);
            _chkRandomMap.Text = _lang.T("map.random");
            _chkRandomMap.Checked = true;
            _chkRandomMap.CheckedChanged += delegate
            {
                if (_cmbMap != null) _cmbMap.Enabled = !_chkRandomMap.Checked && _cmbMap.Items.Count > 0
                    && !(_cmbMap.Items.Count == 1 && ((MapEntry)_cmbMap.Items[0]).Id == "");
            };
            battle.Controls.Add(_chkRandomMap);

            _btnMapBlacklist = new Button();
            _btnMapBlacklist.Location = new Point(432, 72);
            _btnMapBlacklist.Size = new Size(132, 26);
            _btnMapBlacklist.Text = _lang.T("map.blacklist");
            _btnMapBlacklist.Click += delegate { ShowMapBlacklist(); };
            battle.Controls.Add(_btnMapBlacklist);


            return page;
        }

        // ==================================================================
        // 页面 2：bot 属性配置（5 个类别分页，每页 9 项）
        // ==================================================================
        Panel BuildBotPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            // 队伍数量已经搬到独立的「双方队伍配置」页，
            // 这一页只留按车类别分的属性。
            var attrCard = AddCard(page, "group.botAttrs", 0, 250, width, 300);
            AddResetButton(attrCard, width, ResetBotPage);

            _lblBotNote = AddRawLabel(attrCard, _lang.T("bot.attrNote"), 16, 32, width - 32,
                Color.Gray, null);

            _botTabs = new TabControl();
            _botTabs.Location = new Point(14, 56);
            _botTabs.Size = new Size(width - 28, 220);

            // ---- 玩家属性（从主界面搬过来）----
            // ---- 玩家属性：9 项，两列排布 ----
            var player = AddCard(page, "group.player", 0, 0, width, 230);
            AddResetButton(player, width, ResetPlayerStats);

            _lblPlayerHint = AddRawLabel(player, _lang.T("player.hint"), 16, 32, width - 32,
                Color.Gray, null);

            const int leftLabel = 20, leftInput = 200, rightLabel = 410, rightInput = 590;
            int rowY = 60;
            const int gap = 31;

            // 顺序：冷却 / 伤害 / 护甲 / 视野 / 隐蔽
            _numReloadMult = AddPlayerStat(player, "stat.reload.player", leftLabel, leftInput, ref rowY, 1.0m, gap, 78);
            _numDmgMult = AddPlayerStat(player, "stat.damage.player", leftLabel, leftInput, ref rowY, 1.0m, gap, 78);
            _numArmorMult = AddPlayerStat(player, "stat.armor.player", leftLabel, leftInput, ref rowY, 1.0m, gap, 78);

            int rowY2 = 60;
            _numVisionMult = AddPlayerStat(player, "stat.vision.player", rightLabel, rightInput, ref rowY2, 1.0m, gap, 78);
            _numCamoMult = AddPlayerStat(player, "stat.camo.player", rightLabel, rightInput, ref rowY2, 1.0m, gap, 78);


            AddLabel(player, "stat.drumReload", 20, 184, 170);
            _numDrumReloadMult = AddNum(player, 200, 182, 0.05m, 5m, 1.0m, 0.05m, 2, 78);
            AddRawLabel(player, "x", 286, 184, 18, Color.Gray, null);

            // ---- 按车辆覆盖倍率 ----
            BuildVehicleRuleCard(page, width);
            // 连续射击卡片已移到「作弊功能」页

            page.AutoScrollMinSize = new Size(780, 860);


            // 自绘，才能给"改过的类别"标红；系统默认绘制改不了字色
            _botTabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _botTabs.DrawItem += DrawBotTab;
            attrCard.Controls.Add(_botTabs);

            for (int ci = 0; ci < BotClasses.Length; ci++)
            {
                string cls = BotClasses[ci];
                var tab = new TabPage();
                tab.Text = _lang.T(BotClassKeys[ci]);
                tab.BackColor = Color.White;
                tab.Padding = new Padding(10);
                _botTabs.TabPages.Add(tab);

                int y = 14;
                for (int si = 0; si < BotStats.Length; si++)
                {
                    string stat = BotStats[si];
                    string key = cls + "_" + stat;
                    double def = DefaultBotPercent(key);

                    // 基准固定 100%：反坦的 80% 和火炮的 60% 一打开就是红的，
                    // 正好提醒"这两个不是原版设置"。
                    var num = AddBotStat(tab, BotStatKeys[si], 14, 174, ref y, (decimal)(def / 100.0), 31);
                    _botNums[key] = num;
                }
            }

            // 建完就先把页签颜色算一遍：反坦/火炮那两项默认不是 100%，
            // 打开时页签就该是红的，不能等用户动一下才变。
            UpdateTabColors();

            return page;
        }

        // ==================================================================
        // 页面 2.5：双方队伍配置
        // ==================================================================
        Panel BuildTeamsPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var team = AddCard(page, "group.teamsTitle", 0, 0, width, 158);
            AddResetButton(team, width, ResetTeamCounts);

            AddLabel(team, "field.team1Long", 16, 46, 230);
            _numTeam1 = AddNum(team, 250, 44, 0, 15, 14, 1, 0, 80);
            AddRawLabel(team, _lang.T("field.botOnly"), 344, 46, 300, Color.Gray, null);

            AddLabel(team, "field.team2Long", 16, 82, 230);
            _numTeam2 = AddNum(team, 250, 80, 0, 15, 15, 1, 0, 80);

            AddRawLabel(team, _lang.T("teams.note"), 16, 108, width - 32, Color.Gray, null);
            AddRawLabel(team, _lang.T("teams.howto"), 16, 128, width - 32, Color.Gray, null);

            // ---- 坦克类别组成（紧跟在队伍人数下面）----
            var compo = AddCard(page, "group.composition", 0, 166, width, 250);
            AddResetButton(compo, width, ResetComposition);


            // ---- 队伍等级（单独一块，放在最下面）----
            var tier = AddCard(page, "group.teamTier", 0, 532, width, 248);
            AddResetButton(tier, width, ResetTier);

            AddLabel(tier, "field.tierOffset", 16, 44, 230);

            _chkTierRandom = new CheckBox();
            _chkTierRandom.Location = new Point(16, 68);
            _chkTierRandom.Size = new Size(width - 32, 22);
            _chkTierRandom.Text = _lang.T("teams.tierRandom");
            tier.Controls.Add(_chkTierRandom);

            _chkTierPairs = new CheckBox[8];
            int[,] tierLayout = {
                { -2, -1, 0, 0 }, { -2, 0, 0, 1 }, { -1, 0, 0, 2 },
                { 0, 0, 1, 0 },
                { -1, 1, 1, 1 },
                { 0, 1, 2, 0 }, { 0, 2, 2, 1 }, { 1, 2, 2, 2 }
            };
            for (int i = 0; i < 8; i++)
            {
                var box = new CheckBox();
                int col = tierLayout[i, 3];
                int row = tierLayout[i, 2];
                box.Location = new Point(16 + col * 236, 96 + row * 26);
                box.Size = new Size(226, 22);
                box.Tag = tierLayout[i, 0].ToString() + ":" + tierLayout[i, 1].ToString();
                box.Text = FormatTierPair(tierLayout[i, 0], tierLayout[i, 1]);
                tier.Controls.Add(box);
                _chkTierPairs[i] = box;
            }

            var tierNote = new Label();
            tierNote.Location = new Point(16, 182);
            tierNote.Size = new Size(width - 32, 52);
            tierNote.ForeColor = Color.Gray;
            tierNote.Text = _lang.T("teams.tierNote");
            tier.Controls.Add(tierNote);

            // ---- 队伍方案预设 ----
            var presetCard = AddCard(page, "group.teamPreset", 0, 424, width, 100);
            BuildTeamPresetControls(presetCard, width);

            // ---- 坦克类别组成（内容接上面的卡片）----
            // ---- 坦克类别组成（内容接上面的卡片）----

            // 双方各一列，坦克类别竖着排列，每类后面一个“出现”复选框
            string[] teams = { "1", "2" };
            int[] originX = { 16, 400 };
            _chkCompoClass = new CheckBox[2, BotClasses.Length];
            _chkCompoRandom = new CheckBox[2];
            for (int r = 0; r < 2; r++)
            {
                int ox = originX[r];
                AddLabel(compo, r == 0 ? "compo.mine" : "compo.theirs", ox + 8, 42, 100);

                var rand = new CheckBox();
                rand.Location = new Point(ox + 150, 40);
                rand.Size = new Size(110, 22);
                rand.Text = _lang.T("compo.random");
                rand.Tag = teams[r];
                int captured = r;
                _compoRandom[r] = true;
                rand.Checked = true;
                rand.CheckedChanged += delegate
                {
                    _compoRandom[captured] = rand.Checked;
                    UpdateCompoRandomState(captured);
                };
                compo.Controls.Add(rand);
                _chkCompoRandom[r] = rand;

                for (int i = 0; i < BotClasses.Length; i++)
                {
                    int y = 68 + i * 26;
                    AddLabel(compo, BotClassKeys[i], ox + 8, y, 78);
                    var num = AddNum(compo, ox + 86, y - 2, 0, 15, 0, 1, 0, 58);
                    string key = teams[r] + "_" + BotClasses[i];
                    _compoNums[key] = num;
                    string teamKey = teams[r];

                    var chk = new CheckBox();
                    chk.Location = new Point(ox + 150, y);
                    chk.Size = new Size(110, 22);
                    chk.Text = "出现";
                    chk.Checked = true;
                    int teamIndex = r;
                    chk.CheckedChanged += delegate
                    {
                        if (_loadingValues) return;
                        SetCompoRandom(teamIndex, false);
                        _loadingValues = true;
                        if (!chk.Checked) num.Value = 0;
                        else if (num.Value <= 0) num.Value = 1;
                        _loadingValues = false;
                        num.Enabled = chk.Checked;
                        ApplyCompoTotal(teamKey);
                    };
                    compo.Controls.Add(chk);
                    _chkCompoClass[r, i] = chk;


                    num.ValueChanged += delegate
                    {
                        if (!_loadingValues)
                        {
                            SetCompoRandom(teamKey == "1" ? 0 : 1, false);
                            if (_chkCompoClass != null && _chkCompoClass.GetLength(1) > 0)
                            {
                                int ci = System.Array.IndexOf(BotClasses, key.Substring(2));
                                if (ci >= 0 && _chkCompoClass[teamIndex, ci] != null)
                                    _chkCompoClass[teamIndex, ci].Checked = num.Value > 0;
                            }
                            ApplyCompoTotal(teamKey);
                        }
                        UpdateCompoTotals();
                    };
                }
            }

            _lblCompoMine = AddRawLabel(compo, "", 24, 204, 340, Color.Gray, null);
            _lblCompoTheirs = AddRawLabel(compo, "", 408, 204, 340, Color.Gray, null);

            UpdateCompoRandomState(0);
            UpdateCompoRandomState(1);

            AddRawLabel(compo, _lang.T("compo.note"), 20, 230, width - 40, Color.Gray, null);

            page.AutoScrollMinSize = new Size(780, 800);

            return page;
        }

        /// <summary>合计与队伍数量对不上就标红提示</summary>
        // 两队各自是否用"随机组队"
        bool[] _compoRandom = new bool[2];
        CheckBox[,] _chkCompoClass;

        /// <summary>切换随机状态后刷新：输入框变灰、按钮换字。</summary>
        void UpdateCompoRandomState(int idx)
        {
            string teamKey = idx == 0 ? "1" : "2";
            bool random = _compoRandom[idx];
            for (int i = 0; i < BotClasses.Length; i++)
            {
                var ctl = _compoNums[teamKey + "_" + BotClasses[i]] as NumericUpDown;
                if (ctl != null) ctl.Enabled = !random;
                if (_chkCompoClass != null && _chkCompoClass.GetLength(1) > i && _chkCompoClass[idx, i] != null)
                    _chkCompoClass[idx, i].Enabled = !random;
            }
            if (_chkCompoRandom != null && idx < _chkCompoRandom.Length && _chkCompoRandom[idx] != null)
                _chkCompoRandom[idx].Text = _lang.T(random ? "compo.randomOn" : "compo.random");
            UpdateCompoTotals();
        }


        void ApplyCompoTotal(string teamKey)
        {
            int total = 0;
            for (int k = 0; k < BotClasses.Length; k++)
            {
                var ctl = _compoNums[teamKey + "_" + BotClasses[k]] as NumericUpDown;
                if (ctl != null) total += (int)ctl.Value;
            }
            if (total > 0)
            {
                if (teamKey == "1") SetNum(_numTeam1, total);
                else SetNum(_numTeam2, total);
            }
            UpdateCompoTotals();
        }

        void SyncCompoChecks()
        {
            if (_chkCompoClass == null) return;
            _loadingValues = true;
            for (int r = 0; r < 2; r++)
            {
                string teamKey = r == 0 ? "1" : "2";
                for (int i = 0; i < BotClasses.Length; i++)
                {
                    var num = _compoNums[teamKey + "_" + BotClasses[i]] as NumericUpDown;
                    if (num == null || _chkCompoClass[r, i] == null) continue;
                    _chkCompoClass[r, i].Checked = num.Value > 0;
                    num.Enabled = !_compoRandom[r];
                }
            }
            _loadingValues = false;
            UpdateCompoTotals();
        }

        void UpdateCompoTotals()
        {
            if (_lblCompoMine == null) return;
            double mine = 0, theirs = 0;
            foreach (var kv in _compoNums)
            {
                double v = (double)kv.Value.Value;
                if (kv.Key.StartsWith("1_")) mine += v; else theirs += v;
            }
            MarkTotal(_lblCompoMine, mine, _numTeam1);
            MarkTotal(_lblCompoTheirs, theirs, _numTeam2);
        }

        void MarkTotal(Label label, double total, NumericUpDown teamSize)
        {
            if (label == null || teamSize == null) return;
            int should = (int)teamSize.Value;
            // 随机组队时配比不参与比较，别标红吓人
            bool randomTeam = (_compoRandom != null) &&
                (ReferenceEquals(label, _lblCompoMine) ? _compoRandom[0] : _compoRandom[1]);
            if (randomTeam)
            {
                label.Text = _lang.T("compo.total") + ": " + _lang.T("compo.randomMode");
                label.ForeColor = Color.FromArgb(120, 120, 120);
                label.Font = new Font(label.Font, FontStyle.Regular);
                return;
            }

            bool ok = Math.Abs(total - should) < 0.001;
            label.Text = _lang.T("compo.total") + ": " + ((int)total) + " / " + should;
            label.ForeColor = ok ? Color.FromArgb(20, 120, 40) : Color.FromArgb(200, 38, 38);
            label.Font = new Font(label.Font, ok ? FontStyle.Regular : FontStyle.Bold);
        }

        // ==================================================================
        // 页面 3：bot 战斗 AI 逻辑
        // ==================================================================
        Panel BuildAiPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            // 内容比可视区域高：用滚动条，别让 PageScaler 压缩（那样会把字挤没）
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(780, 1290);
            int width = 780;

            // ---- bot 难度（总开关，乘在各类别百分比之上）----
            var diff = AddCard(page, "group.difficulty", 0, 0, width, 178);
            AddResetButton(diff, width, ResetDifficulty);

            _radDifficulty = new RadioButton[4];
            string[] diffKeys = { "diff.easy", "diff.normal", "diff.hard", "diff.hell" };
            for (int i = 0; i < 4; i++)
            {
                var rad = new RadioButton();
                rad.Location = new Point(20 + i * 120, 40);
                rad.Size = new Size(110, 22);
                rad.Text = _lang.T(diffKeys[i]);
                rad.Tag = diffKeys[i];
                diff.Controls.Add(rad);
                _radDifficulty[i] = rad;
                if (i == 0) rad.Checked = true;
            }

            _lblDiffNote = new Label();
            _lblDiffNote.Location = new Point(20, 66);
            _lblDiffNote.Size = new Size(width - 40, 106);
            _lblDiffNote.ForeColor = Color.Gray;
            _lblDiffNote.Text = _lang.T("diff.note");
            diff.Controls.Add(_lblDiffNote);


            var stall = AddCard(page, "group.stall", 0, 188, width, 176);
            AddResetButton(stall, width, ResetStall);

            _chkAiFix = new CheckBox();
            _chkAiFix.Location = new Point(16, 38);
            _chkAiFix.Size = new Size(300, 22);
            stall.Controls.Add(_chkAiFix);

            AddLabel(stall, "field.stallWindow", 340, 39, 140);
            _numStallWindow = AddNum(stall, 490, 37, 5, 600, 20, 1, 0, 80);

            _chkRelocate = new CheckBox();
            _chkRelocate.Location = new Point(16, 70);
            _chkRelocate.Size = new Size(300, 22);
            stall.Controls.Add(_chkRelocate);

            AddLabel(stall, "field.relocateSeconds", 340, 71, 140);
            _numRelocateSeconds = AddNum(stall, 490, 69, 5, 600, 20, 1, 0, 80);

            // ---- 瞬移：卡死后朝对方基地跳一段 ----
            _chkTeleport = new CheckBox();
            _chkTeleport.Location = new Point(16, 104);
            _chkTeleport.Size = new Size(300, 22);
            stall.Controls.Add(_chkTeleport);

            AddLabel(stall, "field.teleportSeconds", 16, 136, 24);
            _numTeleportSeconds = AddNum(stall, 42, 134, 5, 600, 20, 5, 0, 64);
            AddLabel(stall, "field.teleportMove", 112, 136, 110);
            _numTeleportMove = AddNum(stall, 224, 134, 1, 200, 5, 1, 0, 64);
            AddLabel(stall, "field.teleportMeters", 292, 136, 24);
            AddLabel(stall, "field.teleportDist", 320, 136, 150);
            _numTeleportDist = AddNum(stall, 466, 134, 10, 500, 60, 10, 0, 70);
            AddLabel(stall, "field.teleportMeters", 540, 136, 24);

            // ---- 交火 ----
            var fight = AddCard(page, "group.fight", 0, 374, width, 168);
            AddResetButton(fight, width, ResetFight);

            _chkShootBack = new CheckBox();
            _chkShootBack.Location = new Point(16, 38);
            _chkShootBack.Size = new Size(300, 22);
            fight.Controls.Add(_chkShootBack);

            _chkEngageStop = new CheckBox();
            _chkEngageStop.Location = new Point(16, 70);
            _chkEngageStop.Size = new Size(300, 22);
            fight.Controls.Add(_chkEngageStop);

            AddLabel(fight, "field.engageRange", 340, 71, 130);
            _numEngageRange = AddNum(fight, 476, 69, 50, 1200, 400, 10, 0, 90);

            // ---- 履带被打断后的修理延迟 ----
            AddLabel(fight, "field.repairDelay", 16, 105, 120);
            // 一位小数：原版默认 2.5 秒，取整会显示成 3，容易让人以为值不对
            _numRepairDelay = AddNum(fight, 140, 103, 0, 60, 2.5m, 0.5m, 1, 64);
            AddLabel(fight, "field.repairSeconds", 212, 105, 160);
            _numRepairChance = AddNum(fight, 378, 103, 0, 100, 70, 5, 0, 64);
            AddLabel(fight, "field.repairPercent", 446, 105, 24);

            AddRawLabel(fight, _lang.T("ai.note"), 16, 138, width - 32, Color.Gray, null);

            // ---- 占领基地 ----
            // ---- 结算收益系数 ----
            var econ = AddCard(page, "group.economy", 0, 562, width, 132);
            AddResetButton(econ, width, ResetEcon);

            AddLabel(econ, "econ.perDamage", 20, 44, 130);
            AddLabel(econ, "econ.credits", 160, 44, 50);
            _numEconCrPerDamage = AddNum(econ, 216, 42, 0, 10000, 50, 1, 1, 90);
            AddLabel(econ, "econ.xp", 322, 44, 34);
            _numEconXpPerDamage = AddNum(econ, 360, 42, 0, 1000, 1.5m, 0.1m, 1, 90);

            AddLabel(econ, "econ.perKill", 20, 78, 130);
            AddLabel(econ, "econ.credits", 160, 78, 50);
            _numEconCrPerKill = AddNum(econ, 216, 76, 0, 200000, 5000, 100, 0, 90);
            AddLabel(econ, "econ.xp", 322, 78, 34);
            _numEconXpPerKill = AddNum(econ, 360, 76, 0, 20000, 200, 10, 0, 90);

            AddRawLabel(econ, _lang.T("econ.note"), 20, 106, width - 40, Color.Gray, null);

            var cap = AddCard(page, "group.capture", 0, 702, width, 216);
            AddResetButton(cap, width, ResetCapture);

            var lblCaptureRate = AddLabel(cap, "field.captureRate", 16, 38, 150);
            _numCaptureRate = AddNum(cap, 180, 36, 0.25m, 20m, 1.0m, 0.25m, 2, 80);
            AddRawLabel(cap, "x", 266, 38, 18, Color.Gray, null);
            // 和属性倍率一样：不是 1.0 就标红
            TrackStat(lblCaptureRate, _numCaptureRate, 1.0);
            _lblCaptureHint2 = AddRawLabel(cap, _lang.T("field.captureHint", 100), 292, 38,
                width - 312, Color.Gray, null);
            _numCaptureRate.ValueChanged += delegate { UpdateCaptureHint(); };

            _chkDefendBase = new CheckBox();
            _chkDefendBase.Location = new Point(16, 124);
            _chkDefendBase.Size = new Size(width - 32, 22);
            cap.Controls.Add(_chkDefendBase);

            _chkBotsTakeBase = new CheckBox();
            _chkBotsTakeBase.Location = new Point(16, 70);
            _chkBotsTakeBase.Size = new Size(160, 22);
            cap.Controls.Add(_chkBotsTakeBase);

            AddLabel(cap, "field.takeBaseWhen", 190, 71, 80);
            _numTakeBaseWhen = AddNum(cap, 274, 69, 1, 15, 5, 1, 0, 60);
            AddLabel(cap, "field.takeBaseUnit", 344, 71, 40);

            AddRawLabel(cap, _lang.T("capture.note"), 16, 158, width - 32, Color.Gray, null);

            BuildOh2OptionsCard(page, 0, 930, width);

            return page;
        }

        void UpdateCaptureHint()
        {
            if (_lblCaptureHint2 == null || _numCaptureRate == null) return;
            double rate = (double)_numCaptureRate.Value;
            if (rate <= 0.01) rate = 1.0;
            _lblCaptureHint2.Text = _lang.T("field.captureHint", (int)Math.Round(100.0 / rate));
        }

        // ==================================================================
        // 页面 4：存档管理
        // ==================================================================
        Panel BuildSavesPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            // ---- 说明 + 数量 ----
            var card = AddCard(page, "group.saves", 0, 0, width, 320);
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(780, 640);
            // ---- 多套命名存档 ----
            var slots = AddCard(page, "group.slots", 0, 332, width, 260);

            _lblSlotInfo = AddRawLabel(slots, "", 16, 32, width - 32, Color.Gray, null);

            _slotList = new ListView();
            _slotList.Location = new Point(16, 58);
            _slotList.Size = new Size(width - 32, 132);
            _slotList.View = View.Details;
            _slotList.FullRowSelect = true;
            _slotList.MultiSelect = false;
            _slotList.GridLines = false;
            _slotList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _slotList.Columns.Add(_lang.T("slots.colName"), 240);
            _slotList.Columns.Add(_lang.T("slots.colTime"), 200);
            _slotList.Columns.Add(_lang.T("slots.colSize"), 100);
            _slotList.Columns.Add(_lang.T("slots.colCurrent"), 120);
            _slotList.DoubleClick += delegate { SwitchToSlot(); };
            slots.Controls.Add(_slotList);

            var btnSlotSave = new Button();
            btnSlotSave.Location = new Point(16, 198);
            btnSlotSave.Size = new Size(140, 32);
            btnSlotSave.Text = _lang.T("slots.save");
            btnSlotSave.Click += delegate { SaveToCurrentSlot(); ToastSaved("存档槽"); };
            slots.Controls.Add(btnSlotSave);

            var btnSlotAdd = new Button();
            btnSlotAdd.Location = new Point(164, 198);
            btnSlotAdd.Size = new Size(140, 32);
            btnSlotAdd.Text = _lang.T("slots.saveAs");
            btnSlotAdd.Click += delegate { SaveSlotAs(); ToastSaved("存档槽"); };
            slots.Controls.Add(btnSlotAdd);

            var btnSlotSwitch = new Button();
            btnSlotSwitch.Location = new Point(312, 198);
            btnSlotSwitch.Size = new Size(140, 32);
            btnSlotSwitch.Text = _lang.T("slots.switchTo");
            btnSlotSwitch.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            btnSlotSwitch.Click += delegate { SwitchToSlot(); };
            slots.Controls.Add(btnSlotSwitch);

            var btnSlotRename = new Button();
            btnSlotRename.Location = new Point(460, 198);
            btnSlotRename.Size = new Size(100, 32);
            btnSlotRename.Text = _lang.T("slots.rename");
            btnSlotRename.Click += delegate { RenameSlot(); };
            slots.Controls.Add(btnSlotRename);

            var btnSlotDelete = new Button();
            btnSlotDelete.Location = new Point(568, 198);
            btnSlotDelete.Size = new Size(100, 32);
            btnSlotDelete.Text = _lang.T("slots.delete");
            btnSlotDelete.ForeColor = Color.FromArgb(180, 40, 40);
            btnSlotDelete.Click += delegate { DeleteSlot(); };
            slots.Controls.Add(btnSlotDelete);

            var btnSlotOpen = new Button();
            btnSlotOpen.Location = new Point(676, 198);
            btnSlotOpen.Size = new Size(88, 32);
            btnSlotOpen.Text = _lang.T("slots.openFolder");
            btnSlotOpen.Click += delegate { OpenSlotsFolder(); };
            slots.Controls.Add(btnSlotOpen);

            // 原来的备份卡片整体下移

            AddResetButton(card, width, UpdateSavesPageInfo);

            _lblSavesInfo = AddRawLabel(card, "", 16, 36, width - 32, Color.Gray, null);
            _lblSavesInfo.Height = 46;

            _lblBackupCount = AddRawLabel(card, "", 16, 84, width - 32,
                Color.Gray, new Font(Font.FontFamily, 9.5f, FontStyle.Bold));

            // ---- 备份列表 ----
            _backupList = new ListView();
            _backupList.Location = new Point(16, 110);
            _backupList.Size = new Size(width - 32, 140);
            _backupList.View = View.Details;
            _backupList.FullRowSelect = true;
            _backupList.MultiSelect = false;
            _backupList.GridLines = false;
            _backupList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _backupList.Columns.Add(_lang.T("saves.colTime"), 150);
            _backupList.Columns.Add(_lang.T("saves.colFiles"), 66);
            _backupList.Columns.Add(_lang.T("saves.colSize"), 74);
            _backupList.Columns.Add(_lang.T("saves.colVehicles"), 64);
            _backupList.Columns.Add(_lang.T("saves.colGold"), 74);
            _backupList.Columns.Add(_lang.T("saves.colCredits"), 90);
            _backupList.Columns.Add(_lang.T("saves.colFreeXp"), 90);
            card.Controls.Add(_backupList);

            // ---- 按钮行 ----
            var btnBackup = new Button();
            btnBackup.Location = new Point(16, 262);
            btnBackup.Size = new Size(130, 32);
            btnBackup.Text = _lang.T("btn.backup");
            btnBackup.Click += delegate { OnBackupSaves(); };
            card.Controls.Add(btnBackup);

            var btnOpen = new Button();
            btnOpen.Location = new Point(154, 262);
            btnOpen.Size = new Size(130, 32);
            btnOpen.Text = _lang.T("btn.openBackups");
            btnOpen.Click += delegate { OnOpenBackupsFolder(); };
            card.Controls.Add(btnOpen);

            var btnDelete = new Button();
            btnDelete.Location = new Point(292, 262);
            btnDelete.Size = new Size(130, 32);
            btnDelete.Text = _lang.T("btn.deleteBackup");
            btnDelete.ForeColor = Color.FromArgb(180, 40, 40);
            btnDelete.Click += delegate { OnDeleteBackup(); };
            card.Controls.Add(btnDelete);

            var btnRefresh = new Button();
            btnRefresh.Location = new Point(430, 262);
            btnRefresh.Size = new Size(70, 32);
            btnRefresh.Text = _lang.T("btn.refresh");
            btnRefresh.Click += delegate { RefreshBackupList(); };
            card.Controls.Add(btnRefresh);

            var btnRestore = new Button();
            btnRestore.Location = new Point(508, 262);
            btnRestore.Size = new Size(130, 32);
            btnRestore.Text = _lang.T("btn.restore");
            btnRestore.Click += delegate { OnRestoreConfig(); };
            card.Controls.Add(btnRestore);

            AddRawLabel(page, _lang.T("saves.note"), 0, 600, width, Color.Gray, null);

            return page;
        }

        // ==================================================================
        // 页面 5：mod 管理
        // ==================================================================
        Panel BuildModsPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.mods", 0, 0, width, 540);

            // ---- 仓库目录 ----
            AddLabel(card, "modrepo.source", 16, 40, 90);
            _lblModRepoInfo = AddRawLabel(card, "", 110, 40, 340, Color.Gray, null);

            var btnPick = new Button();
            btnPick.Location = new Point(588, 37);
            btnPick.Size = new Size(84, 24);
            btnPick.Text = _lang.T("btn.browse");
            btnPick.Click += delegate { OnPickModSource(); };
            card.Controls.Add(btnPick);

            var btnReload = new Button();
            btnReload.Location = new Point(678, 37);
            btnReload.Size = new Size(88, 24);
            btnReload.Text = _lang.T("btn.refresh");
            btnReload.Click += delegate { RefreshModRepoList(); };
            card.Controls.Add(btnReload);

            _lblModRepoSummary = AddRawLabel(card, "", 16, 68, width - 32,
                Color.FromArgb(60, 64, 70), new Font(Font.FontFamily, 9.5f, FontStyle.Bold));

            // ---- mod 列表（每行一个部署按钮）----
            _modsDivider = new Panel();
            _modsDivider.BackColor = Color.FromArgb(228, 228, 232);
            _modsDivider.Location = new Point(16, 138);
            _modsDivider.Size = new Size(width - 32, 1);
            card.Controls.Add(_modsDivider);

            _modRepoList = new FlowLayoutPanel();
            _modRepoList.Location = new Point(16, 96);
            _modRepoList.Size = new Size(width - 32, 330);
            _modRepoList.FlowDirection = FlowDirection.TopDown;
            _modRepoList.WrapContents = false;
            _modRepoList.AutoScroll = true;
            _modRepoList.HorizontalScroll.Enabled = false;
            _modRepoList.HorizontalScroll.Visible = false;
            _modRepoList.BackColor = Color.White;
            _modRepoList.Padding = new Padding(4);
            card.Controls.Add(_modRepoList);

            // ---- 底部按钮 ----
            _btnModsOpen = new Button();
            _btnModsOpen.Location = new Point(16, 446);
            _btnModsOpen.Size = new Size(140, 32);
            _btnModsOpen.Text = _lang.T("btn.openFolder");
            _btnModsOpen.Click += delegate { OnOpenFolder(); };
            card.Controls.Add(_btnModsOpen);

            _btnModsRepo = new Button();
            _btnModsRepo.Location = new Point(152, 446);
            _btnModsRepo.Size = new Size(140, 32);
            _btnModsRepo.Text = _lang.T("btn.openModRepo");
            _btnModsRepo.Click += delegate
            {
                // 必须用 ResolveModSource()：实际仓库可能是 exe 同级的 modrepo，
                // _settings.ModSource 在那种情况下是空的，直接用它点不动。
                try
                {
                    string dir = ResolveModSource();
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
                    else
                        MessageBox.Show(this, _lang.T("modrepo.noSource"), _lang.T("dialog.warn"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            card.Controls.Add(_btnModsRepo);

            _btnModsUninstall = new Button();
            _btnModsUninstall.Location = new Point(476, 446);
            _btnModsUninstall.Size = new Size(180, 32);
            _btnModsUninstall.Text = _lang.T("modrepo.uninstallAll");
            _btnModsUninstall.Click += delegate { UninstallAllOptionalMods(); };
            card.Controls.Add(_btnModsUninstall);

            _btnModsConflicts = new Button();
            _btnModsConflicts.Location = new Point(664, 446);
            _btnModsConflicts.Size = new Size(100, 32);
            _btnModsConflicts.Text = _lang.T("modrepo.conflicts");
            _btnModsConflicts.Click += delegate { ShowConflictDetails(); };
            card.Controls.Add(_btnModsConflicts);


            page.AutoScrollMinSize = Size.Empty;

            _lblModRepoNote = AddRawLabel(page, _lang.T("modrepo.note"), 0, 500, width, Color.Gray, null);
            RelayoutModsPage();

            // 一键部署仓库里全部 mod
            _btnModsDeployAll = new Button();
            _btnModsDeployAll.Location = new Point(288, 446);
            _btnModsDeployAll.Size = new Size(180, 32);
            _btnModsDeployAll.Text = _lang.T("modrepo.deployAllRepo");
            _btnModsDeployAll.Click += delegate { DeployAllRepoMods(); };
            card.Controls.Add(_btnModsDeployAll);

            return page;
        }

        // ==================================================================
        // 页面 7：玩家数据管理
        // ==================================================================
        Panel BuildPlayerDataPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            // ---- 钱包（可直接编辑，保存后由游戏侧套用）----
            var wallet = AddCard(page, "group.wallet", 0, 0, width, 240);

            int lblX = 20, inX = 130, inW = 130;
            int col2Lbl = 380, col2In = 500;

            AddLabel(wallet, "wallet.credits", lblX, 46, 110);
            _txtCredits = AddWalletBox(wallet, inX, 44, inW);

            AddLabel(wallet, "wallet.gold", lblX, 78, 110);
            _txtGold = AddWalletBox(wallet, inX, 76, inW);


            AddLabel(wallet, "wallet.freexp", col2Lbl, 46, 110);
            _txtFreeXP = AddWalletBox(wallet, col2In, 44, inW);

            AddLabel(wallet, "wallet.bonds", col2Lbl, 78, 110);
            _txtBonds = AddWalletBox(wallet, col2In, 76, inW);

            _lblWalletUpdated = AddRawLabel(wallet, "", lblX, 118, width - 40, Color.Gray, null);

            var btnReload = new Button();
            btnReload.Location = new Point(lblX, 146);
            btnReload.Size = new Size(110, 30);
            btnReload.Text = _lang.T("btn.refresh");
            btnReload.Click += delegate { RefreshPlayerData(); };
            wallet.Controls.Add(btnReload);

            var btnSaveWallet = new Button();
            btnSaveWallet.Location = new Point(142, 146);
            btnSaveWallet.Size = new Size(150, 30);
            btnSaveWallet.Text = _lang.T("btn.saveWallet");
            btnSaveWallet.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            btnSaveWallet.Click += delegate { OnSaveWallet(); };
            wallet.Controls.Add(btnSaveWallet);

            AddRawLabel(wallet, _lang.T("wallet.saveNote"), 306, 152, width - 326,
                Color.Gray, null);

            var btnPerfect = new Button();
            btnPerfect.Location = new Point(lblX, 184);
            btnPerfect.Size = new Size(220, 34);
            btnPerfect.Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold);
            btnPerfect.Text = _lang.T("perfect.create");
            btnPerfect.Click += delegate { CreatePerfectSave(); };
            wallet.Controls.Add(btnPerfect);

            AddRawLabel(wallet, _lang.T("perfect.warn"), 252, 190, width - 272,
                Color.FromArgb(180, 80, 40), null);

            // ---- 经验 / 金钱获得倍率 ----
            var mult = AddCard(page, "group.resultsMult", 0, 250, width, 92);
            AddResetButton(mult, width, ResetResultsMult);

            AddLabel(mult, "mult.credits", 20, 44, 130);
            _numCredMult = AddNum(mult, 160, 42, 0.1m, 10m, 0.3m, 0.1m, 1, 80);

            AddLabel(mult, "mult.xp", 300, 44, 110);
            _numXpMult = AddNum(mult, 410, 42, 0.1m, 10m, 0.3m, 0.1m, 1, 80);

            var mlNote = AddRawLabel(mult, _lang.T("mult.note"), 20, 70, width - 40, Color.Gray, null);
            mlNote.AutoSize = false;
            mlNote.Height = 18;

            // ---- 宝箱设置 ----
            var box = AddCard(page, "group.lootbox", 0, 350, width, 192);
            AddResetButton(box, width, ResetLootbox);

            AddLabel(box, "lootbox.price1", 20, 44, 110);
            _numBoxGold1 = AddNum(box, 130, 42, 0, 1000000, 200, 10, 0, 90);
            AddLabel(box, "lootbox.goldUnit", 226, 44, 40);

            AddLabel(box, "lootbox.price5", 20, 74, 110);
            _numBoxGold5 = AddNum(box, 130, 72, 0, 1000000, 500, 10, 0, 90);
            AddLabel(box, "lootbox.goldUnit", 226, 74, 40);

            AddLabel(box, "lootbox.price10", 300, 44, 110);
            _numBoxGold10 = AddNum(box, 410, 42, 0, 1000000, 800, 10, 0, 90);
            AddLabel(box, "lootbox.goldUnit", 506, 44, 40);

            AddLabel(box, "lootbox.price50", 300, 74, 110);
            _numBoxGold50 = AddNum(box, 410, 72, 0, 1000000, 1500, 10, 0, 90);
            AddLabel(box, "lootbox.goldUnit", 506, 74, 40);

            // 概率：坦克 / 手册可改，道具是剩下那部分
            AddLabel(box, "lootbox.tankChance", 20, 106, 110);
            _numBoxTankChance = AddNum(box, 130, 104, 0, 100, 12, 1, 1, 80);
            AddRawLabel(box, "%", 214, 106, 20, Color.Gray, null);

            AddLabel(box, "lootbox.bookChance", 300, 106, 100);
            _numBoxBookChance = AddNum(box, 410, 104, 0, 100, 35, 1, 1, 80);
            AddRawLabel(box, "%", 494, 106, 20, Color.Gray, null);
            _numBoxTankChance.ValueChanged += delegate { UpdateItemChance(); };
            _numBoxBookChance.ValueChanged += delegate { UpdateItemChance(); };

            AddLabel(box, "lootbox.itemChance", 20, 136, 110);
            _lblBoxItemChance = AddRawLabel(box, "", 130, 136, 140,
                Color.FromArgb(30, 36, 46), new Font(Font.FontFamily, 9.5f, FontStyle.Bold));
            AddRawLabel(box, _lang.T("lootbox.itemNote"), 300, 136, width - 320,
                Color.Gray, null);

            // 获得规则：打几局给一个
            AddLabel(box, "lootbox.winsPerBox", 20, 170, 110);
            _numBoxWinsPerBox = AddNum(box, 130, 168, 1, 200, 1, 1, 0, 80);
            AddRawLabel(box, _lang.T("lootbox.winsUnit"), 218, 170, width - 238,
                Color.Gray, null);


            var reward = AddCard(page, "group.perBattle", 0, 550, width, 100);
            AddResetButton(reward, width, ResetPerBattleRewards);

            // ---- 特殊乘员：给所有车辆换女性车长（从音效页移回来） ----
            var crew = AddCard(page, "group.specialCrew", 0, 660, width, 100);

            var btnCrewAll = new Button();
            btnCrewAll.Location = new Point(16, 40);
            btnCrewAll.Size = new Size(230, 30);
            btnCrewAll.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            btnCrewAll.Text = _lang.T("crew.btnAll");
            btnCrewAll.Click += delegate { OnApplyFemaleCrewAll(); };
            crew.Controls.Add(btnCrewAll);

            var lblCrewNote = AddRawLabel(crew, _lang.T("crew.noteShort"), 258, 40, width - 276,
                Color.Gray, null);
            lblCrewNote.AutoSize = false;
            lblCrewNote.Height = 44;
            lblCrewNote.TextAlign = ContentAlignment.TopLeft;

            page.AutoScrollMinSize = new Size(780, 770);

            AddLabel(reward, "wallet.bondsPerBattle", 20, 44, 200);
            _numBondsPerBattle = AddNum(reward, 230, 42, 0, 10000, 1500, 10, 0, 90);

            AddLabel(reward, "wallet.goldPerBattle", 20, 76, 200);
            _numGoldPerBattle = AddNum(reward, 230, 74, 0, 10000, 1500, 10, 0, 90);

            AddRawLabel(reward, _lang.T("wallet.rewardNote"), 340, 44, width - 360,
                Color.Gray, null);

            return page;
        }


        // ==================================================================
        // 页面：图片资源
        // ==================================================================
        Panel BuildImagePage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.images", 0, 0, width, 560);

            AddLabel(card, "img.category", 16, 44, 76);
            _imgCat = new ComboBox();
            _imgCat.Location = new Point(96, 42);
            _imgCat.Size = new Size(180, 23);
            _imgCat.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string c in ImageCategories) _imgCat.Items.Add(c);
            _imgCat.SelectedIndex = 0;
            _imgCat.SelectedIndexChanged += delegate { FillImageList(); };
            card.Controls.Add(_imgCat);

            var btnRefresh = new Button();
            btnRefresh.Location = new Point(286, 41);
            btnRefresh.Size = new Size(80, 24);
            btnRefresh.Text = _lang.T("img.refresh");
            btnRefresh.Click += delegate { _imageIndex = null; FillImageList(); };
            card.Controls.Add(btnRefresh);

            _imgList = new ListBox();
            _imgList.Location = new Point(16, 74);
            _imgList.Size = new Size(300, 430);
            _imgList.IntegralHeight = false;
            _imgList.SelectedIndexChanged += delegate { ShowImagePreview(); };
            card.Controls.Add(_imgList);

            _imgPreview = new PictureBox();
            _imgPreview.Location = new Point(330, 74);
            _imgPreview.Size = new Size(434, 360);
            _imgPreview.BorderStyle = BorderStyle.FixedSingle;
            _imgPreview.BackColor = Color.White;
            _imgPreview.SizeMode = PictureBoxSizeMode.Zoom;
            card.Controls.Add(_imgPreview);

            _imgInfo = AddRawLabel(card, "", 330, 444, 434, Color.Gray, null);
            _imgInfo.AutoSize = false;
            _imgInfo.Height = 18;

            _imgStatus = AddRawLabel(card, "", 330, 468, 434, Color.Gray, null);
            _imgStatus.AutoSize = false;
            _imgStatus.Height = 18;

            var btnDownload = new Button();
            btnDownload.Location = new Point(330, 496);
            btnDownload.Size = new Size(110, 32);
            btnDownload.Text = _lang.T("img.download");
            btnDownload.Click += delegate { DownloadImage(); };
            card.Controls.Add(btnDownload);

            var btnExportAll = new Button();
            btnExportAll.Location = new Point(450, 496);
            btnExportAll.Size = new Size(140, 32);
            btnExportAll.Text = _lang.T("img.exportAll");
            btnExportAll.Click += delegate { ExportImageCategory(); };
            card.Controls.Add(btnExportAll);

            FillImageList();
            return page;
        }


        // ==================================================================
        // 页面：音效资源
        // ==================================================================
        Panel BuildSoundPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.sounds", 0, 0, width, 440);

            AddLabel(card, "sound.category", 16, 44, 76);
            _soundCatCombo = new ComboBox();
            _soundCatCombo.Location = new Point(96, 42);
            _soundCatCombo.Size = new Size(220, 23);
            _soundCatCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string c in SoundCategories) _soundCatCombo.Items.Add(c);
            _soundCatCombo.SelectedIndex = 0;
            _soundCatCombo.SelectedIndexChanged += delegate { FillSoundBanks(); };
            card.Controls.Add(_soundCatCombo);

            AddRawLabel(card, _lang.T("sound.note"), 330, 46, width - 350, Color.Gray, null);

            _soundBankList = new ListBox();
            _soundBankList.Location = new Point(16, 76);
            _soundBankList.Size = new Size(320, 300);
            _soundBankList.IntegralHeight = false;
            _soundBankList.ItemHeight = 20;
            _soundBankList.SelectedIndexChanged += delegate { FillSoundClips(); };
            card.Controls.Add(_soundBankList);

            _soundClipList = new ListBox();
            _soundClipList.Location = new Point(350, 76);
            _soundClipList.Size = new Size(414, 250);
            _soundClipList.IntegralHeight = false;
            _soundClipList.ItemHeight = 20;
            _soundClipList.DoubleClick += delegate { PlaySoundClip(); };
            card.Controls.Add(_soundClipList);

            var btnSoundPlay = new Button();
            btnSoundPlay.Location = new Point(350, 336);
            btnSoundPlay.Size = new Size(90, 30);
            btnSoundPlay.Text = _lang.T("voice.clipPlay");
            btnSoundPlay.Click += delegate { PlaySoundClip(); };
            card.Controls.Add(btnSoundPlay);

            var btnSoundAuto = new Button();
            btnSoundAuto.Location = new Point(446, 336);
            btnSoundAuto.Size = new Size(100, 30);
            btnSoundAuto.Text = _lang.T("sound.autoPlay");
            btnSoundAuto.Click += delegate { StartSoundAutoPlay(); };
            card.Controls.Add(btnSoundAuto);

            var btnSoundStop = new Button();
            btnSoundStop.Location = new Point(552, 336);
            btnSoundStop.Size = new Size(80, 30);
            btnSoundStop.Text = _lang.T("voice.clipStop");
            btnSoundStop.Click += delegate { StopSoundAutoPlay(); StopAudio(); };
            card.Controls.Add(btnSoundStop);

            var btnSoundDownload = new Button();
            btnSoundDownload.Location = new Point(350, 372);
            btnSoundDownload.Size = new Size(90, 30);
            btnSoundDownload.Text = _lang.T("voice.clipDownload");
            btnSoundDownload.Click += delegate { DownloadSoundClip(); };
            card.Controls.Add(btnSoundDownload);

            var btnSoundDownloadAll = new Button();
            btnSoundDownloadAll.Location = new Point(446, 372);
            btnSoundDownloadAll.Size = new Size(100, 30);
            btnSoundDownloadAll.Text = _lang.T("voice.clipDownloadAll");
            btnSoundDownloadAll.Click += delegate { DownloadAllSoundClips(); };
            card.Controls.Add(btnSoundDownloadAll);


            _soundStatus = AddRawLabel(card, "", 16, 410, width - 32, Color.Gray, null);
            FillSoundBanks();
            return page;
        }

        // ==================================================================
        // 页面 8：战斗记录
        // ==================================================================
        Panel BuildHistoryPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            _historyCard = AddCard(page, "group.history", 0, 0, width, 560);

            _historyTabs = new TabControl();
            _historyTabs.Location = new Point(16, 36);
            _historyTabs.Size = new Size(width - 32, 506);

            page.AutoScroll = false;   // 战斗记录页固定布局，不要外层滚动条
            page.Tag = "noscroll";      // 让 AddPage 别再把它打开
            page.AutoScrollMinSize = Size.Empty;
            _historyTabs.Font = new Font(Font.FontFamily, 9f, FontStyle.Regular);
            _historyCard.Controls.Add(_historyTabs);

            // ================= 分页 1：战斗记录 =================
            var tabList = new TabPage();
            tabList.Text = _lang.T("history.tabList");
            tabList.BackColor = Color.White;
            _historyTabs.TabPages.Add(tabList);

            _lblBattleSummary = AddRawLabel(tabList, _lang.T("history.noData"), 12, 10,
                330, Color.FromArgb(60, 64, 70), null);

            _lblSumWins = AddRawLabel(tabList, "", 108, 10, 70, Color.FromArgb(30, 140, 60), null);
            _lblSumLosses = AddRawLabel(tabList, "", 180, 10, 70, Color.FromArgb(190, 50, 50), null);
            _lblSumDraws = AddRawLabel(tabList, "", 252, 10, 58, Color.FromArgb(110, 110, 115), null);
            _lblSumRate = AddRawLabel(tabList, "", 312, 10, 130, Color.FromArgb(220, 130, 20), null);
            _lblSumWins.BringToFront();
            _lblSumLosses.BringToFront();
            _lblSumDraws.BringToFront();
            _lblSumRate.BringToFront();

            _lstBattles = new ListView();
            _lstBattles.Location = new Point(12, 58);
            _lstBattles.Size = new Size(width - 90, 356);
            _lstBattles.View = View.Details;
            _lstBattles.FullRowSelect = true;
            _lstBattles.GridLines = false;
            _lstBattles.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _lstBattles.MultiSelect = false;

            _lstBattles.Columns.Add(_lang.T("history.colIndex"), 52);
            _lstBattles.Columns.Add(_lang.T("history.colTime"), 132);
            _lstBattles.Columns.Add(_lang.T("history.colVehicle"), 100);
            _lstBattles.Columns.Add(_lang.T("history.colKills"), 46);
            _lstBattles.Columns.Add(_lang.T("history.colDamage"), 54);
            _lstBattles.Columns.Add(_lang.T("history.colBlocked"), 54);
            _lstBattles.Columns.Add(_lang.T("history.colAssisted"), 54);
            _lstBattles.Columns.Add(_lang.T("history.colDestroyed"), 54);
            _lstBattles.Columns.Add(_lang.T("history.colResult"), 122);
            _lstBattles.DoubleClick += delegate
            {
                if (_lstBattles.SelectedItems.Count == 0) return;
                ShowBattleDetail(_lstBattles.SelectedItems[0].Tag as IDictionary<string, object>);
            };
            tabList.Controls.Add(_lstBattles);

            _btnHistoryRefresh = new Button();
            _btnHistoryRefresh.Location = new Point(12, 428);
            _btnHistoryRefresh.Size = new Size(120, 28);
            _btnHistoryRefresh.Text = _lang.T("btn.refresh");
            _btnHistoryRefresh.Click += delegate { RefreshBattleLog(); };
            tabList.Controls.Add(_btnHistoryRefresh);

            var btnExportCsv2 = new Button();
            btnExportCsv2.Location = new Point(142, 428);
            btnExportCsv2.Size = new Size(110, 28);
            btnExportCsv2.Text = _lang.T("history.exportCsv");
            btnExportCsv2.Click += delegate { ExportBattleCsv(); };
            tabList.Controls.Add(btnExportCsv2);

            // ELO 玩笑提示（胜率 >50% 红字，<50% 绿字）
            _lblEloJoke = AddRawLabel(tabList, "", 12, 30, width - 90, Color.Gray,
                new Font(Font.FontFamily, 8.5f, FontStyle.Regular));
            _lblEloJoke.Height = 22;
            _lblEloJoke.Visible = false;

            _lblHistoryNote = AddRawLabel(tabList, _lang.T("history.note"), 262, 433, width - 350, Color.Gray, null);

            // ================= 分页 2：胜率趋势 =================
            var tabTrend = new TabPage();
            tabTrend.Text = _lang.T("history.tabTrend");
            tabTrend.BackColor = Color.White;
            _historyTabs.TabPages.Add(tabTrend);

            _trendPanel = new Panel();
            _trendPanel.Location = new Point(12, 12);
            _trendPanel.Size = new Size(width - 90, 414);
            _trendPanel.BackColor = Color.White;
            _trendPanel.BorderStyle = BorderStyle.FixedSingle;
            _trendPanel.Paint += PaintTrendChart;
            tabTrend.Controls.Add(_trendPanel);

            // 显示范围：可调数字框，值保存在 UI_TREND_BATTLES
            AddLabel(tabTrend, "history.trendRange", 12, 436, 76);
            _numTrendLimit = new NumericUpDown();
            _numTrendLimit.Location = new Point(94, 433);
            _numTrendLimit.Size = new Size(74, 23);
            _numTrendLimit.Minimum = 5;
            _numTrendLimit.Maximum = 200;
            _numTrendLimit.Increment = 5;
            _numTrendLimit.Value = 50;
            _numTrendLimit.ValueChanged += delegate
            {
                _trendLimit = (int)_numTrendLimit.Value;
                if (_trendPanel != null) _trendPanel.Invalidate();
            };
            tabTrend.Controls.Add(_numTrendLimit);

            _chkTrendByVehicle = new CheckBox();
            _chkTrendByVehicle.Location = new Point(376, 433);
            _chkTrendByVehicle.Size = new Size(120, 24);
            _chkTrendByVehicle.Text = _lang.T("history.trendByVehicle");
            _chkTrendByVehicle.CheckedChanged += delegate { if (_trendPanel != null) _trendPanel.Invalidate(); };
            tabTrend.Controls.Add(_chkTrendByVehicle);

            _chkTrendDamage = new CheckBox();
            _chkTrendDamage.Location = new Point(250, 433);
            _chkTrendDamage.Size = new Size(120, 24);
            _chkTrendDamage.Text = _lang.T("history.trendDamage");
            _chkTrendDamage.CheckedChanged += delegate { if (_trendPanel != null) _trendPanel.Invalidate(); };
            _chkTrendDamage.Checked = true;
            tabTrend.Controls.Add(_chkTrendDamage);

            var btnExportTrend = new Button();
            btnExportTrend.Location = new Point(500, 433);
            btnExportTrend.Size = new Size(120, 28);
            btnExportTrend.Text = _lang.T("history.exportImage");
            btnExportTrend.Click += delegate { ExportTrendImage(); };
            tabTrend.Controls.Add(btnExportTrend);

            var btnExportTrendCsv = new Button();
            btnExportTrendCsv.Location = new Point(610, 433);
            btnExportTrendCsv.Size = new Size(120, 28);
            btnExportTrendCsv.Text = _lang.T("history.exportCsv");
            btnExportTrendCsv.Click += delegate { ExportBattleCsv(); };
            tabTrend.Controls.Add(btnExportTrendCsv);

            AddRawLabel(tabTrend, _lang.T("history.trendUnit"), 176, 436, 250, Color.Gray, null);

            // ================= 分页 3：车辆统计 =================
            var tabStats = new TabPage();
            tabStats.Text = _lang.T("history.tabVehicle");
            tabStats.BackColor = Color.White;
            _historyTabs.TabPages.Add(tabStats);

            AddRawLabel(tabStats, _lang.T("history.vehicleTitle"), 12, 10, width - 90,
                Color.FromArgb(60, 64, 70), null);

            _lstVehicleStats = new ListView();
            _lstVehicleStats.Location = new Point(12, 36);
            _lstVehicleStats.Size = new Size(width - 90, 420);
            _lstVehicleStats.View = View.Details;
            _lstVehicleStats.FullRowSelect = true;
            _lstVehicleStats.GridLines = false;
            _lstVehicleStats.HeaderStyle = ColumnHeaderStyle.Clickable;
            _lstVehicleStats.ColumnClick += OnVehicleStatsColumnClick;
            _lstVehicleStats.MultiSelect = false;
            _lstVehicleStats.Columns.Add(_lang.T("history.colVehicle"), 170);
            _lstVehicleStats.Columns.Add(_lang.T("history.colBattles"), 60);
            _lstVehicleStats.Columns.Add(_lang.T("history.colWins"), 58);
            _lstVehicleStats.Columns.Add(_lang.T("history.colLosses"), 58);
            _lstVehicleStats.Columns.Add(_lang.T("history.colDraws"), 58);
            _lstVehicleStats.Columns.Add(_lang.T("history.colWinRate"), 82);
            _lstVehicleStats.Columns.Add(_lang.T("history.colAvgDamage"), 92);
            _lstVehicleStats.Columns.Add(_lang.T("history.colTotalKills"), 80);
            tabStats.Controls.Add(_lstVehicleStats);

            // 控件建好就填一次，不用手动点刷新
            RefreshBattleLog();

            return page;
        }

        // ==================================================================
        // 页面 8：说明
        // ==================================================================
        string FormatTierPair(int a, int b)
        {
            // 同一个数字只显示一个（"0" = 全场同级）
            if (a == b) return (a > 0 ? "+" : "") + a;
            return _lang.T("teams.pairFormat",
                (a > 0 ? "+" : "") + a,
                (b > 0 ? "+" : "") + b);
        }

        // ==================================================================
        // 语言切换时刷新页面文字
        // ==================================================================
        void RelabelPages()
        {
            for (int i = 0; i < _relabel.Count; i++)
            {
                var label = _relabel[i];
                if (label != null && !label.IsDisposed)
                    label.Text = _lang.T(_relabelKeys[i]);
            }

            if (_lblPlayerHint != null) _lblPlayerHint.Text = _lang.T("player.hint");
            if (_lblAmmoHint != null) _lblAmmoHint.Text = _lang.T("player.ammoHint");
            if (_lblBotNote != null) _lblBotNote.Text = _lang.T("bot.attrNote");
            if (_chkAiFix != null) _chkAiFix.Text = _lang.T("field.aiFix");
            if (_chkRelocate != null) _chkRelocate.Text = _lang.T("field.relocate");
            if (_chkShootBack != null) _chkShootBack.Text = _lang.T("field.shootBack");
            if (_chkEngageStop != null) _chkEngageStop.Text = _lang.T("field.engageStop");
            if (_chkBotsTakeBase != null) _chkBotsTakeBase.Text = _lang.T("field.botsTakeBase");
            if (_chkTeleport != null) _chkTeleport.Text = _lang.T("field.teleport");
            if (_chkDefendBase != null) _chkDefendBase.Text = _lang.T("field.defendBase");
            if (_chkKillAll != null) _chkKillAll.Text = _lang.T("field.killAll");
            if (_lblDiffNote != null) _lblDiffNote.Text = _lang.T("diff.note");
            if (_radDifficulty != null)
                for (int i = 0; i < _radDifficulty.Length; i++)
                    if (_radDifficulty[i] != null) _radDifficulty[i].Text = _lang.T((string)_radDifficulty[i].Tag);
            UpdateCaptureHint();

            if (_botTabs != null && _botTabs.TabPages.Count == BotClassKeys.Length)
                for (int i = 0; i < BotClassKeys.Length; i++)
                    _botTabs.TabPages[i].Text = _lang.T(BotClassKeys[i]);

            UpdateModsPageInfo();
            UpdateSavesPageInfo();
        }

        void UpdateModsPageInfo()
        {
            if (_lblModsPayloadInfo == null) return;
            string payload = Deployer.PayloadRoot;
            if (Deployer.HasPayload)
            {
                int count = 0;
                long bytes = Deployer.PayloadBytes();
                try { count = Directory.GetFiles(payload, "*", SearchOption.AllDirectories).Length; }
                catch { }
                _lblModsPayloadInfo.Text = _lang.T("mods.payloadOk", count, bytes / (1024 * 1024));
                _lblModsPayloadInfo.ForeColor = Color.FromArgb(20, 120, 40);
            }
            else
            {
                _lblModsPayloadInfo.Text = _lang.T("status.noPayload", payload);
                _lblModsPayloadInfo.ForeColor = Color.FromArgb(180, 95, 0);
            }

            if (_game != null && _game.IsUsable)
            {
                string line = _lang.T("mods.gameAt", _game.Root);
                if (!_game.IsModInstalled) line += "  " + _lang.T("mods.notInstalled");
                _lblModsGameInfo.Text = line;
                _lblModsGameInfo.ForeColor = _game.IsModInstalled
                    ? Color.FromArgb(20, 120, 40) : Color.FromArgb(180, 95, 0);
            }
            else
            {
                _lblModsGameInfo.Text = _lang.T("status.noGame");
                _lblModsGameInfo.ForeColor = Color.Gray;
            }

            if (_lblModsList != null)
            {
                _lblModsList.Text = _lang.T("mods.contains") + "\r\n" +
                    "  res_mods\\2.3.1.2\\scripts\\...    mod 脚本与配置\r\n" +
                    "  res_mods\\2.3.1.2\\gui\\...        GUI 资源\r\n" +
                    "  res_mods\\2.3.1.2\\audioww\\...     乘员语音\r\n" +
                    "  mods\\2.3.1.2\\*.wotmod            三个插件";
            }
        }

        void UpdateSavesPageInfo()
        {
            if (_lblSavesInfo == null) return;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(_lang.T("saves.what"));
            sb.AppendLine();
            // 以实际扫到的备份为准：配置里的 LastBackup 可能为空，但目录里已经有备份
            var _bk = ScanBackups();
            if (_bk.Count > 0 && !string.IsNullOrEmpty(_settings.LastBackup) && Directory.Exists(_settings.LastBackup))
                sb.Append(_lang.T("saves.last") + ": " + _settings.LastBackup);
            else if (_bk.Count > 0)
                sb.Append(_lang.T("saves.last") + ": " + _bk[0].When.ToString("yyyy-MM-dd HH:mm:ss"));
            else
                sb.Append(_lang.T("saves.none"));
            _lblSavesInfo.Text = sb.ToString();

            // 数量和信息一起刷新：语言切换、刚备份完都会走到这里
            RefreshBackupList();
            RefreshSlotList();
        }

        void UpdateHints()
        {
            UpdateModsPageInfo();
            UpdateSavesPageInfo();
            RefreshModRepoList();
            RefreshPlayerData();
        }
    }
}
