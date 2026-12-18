// MainForm.Defaults.cs - "恢复默认"按钮与各页的默认值
//
// 默认值取自用户 2026-10-26 那份 config.json（他说以当前设置为准）。
// 按钮只改界面，不落盘——要写进 config.json 仍然得点"保存配置"。

using System;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        // ---- 默认值（来源：用户当前 config.json） ----
        const string DefNickname = "player";
        const string DefClanTag = "勇往直前";
        const int DefCountdown = 9;

        const int DefTierOffset = 0;     // 相对玩家等级
        const int DefTeam1 = 14;
        const int DefTeam2 = 15;
        // 我方 14 台 -> 2+4+4+2+2 = 14；敌方 15 台 -> 2+4+4+3+2 = 15。
        // 两队分别按各自的队伍数量配平，否则合计会标红。
        const string DefComposition1 = "2,4,4,2,2";
        const string DefComposition2 = "2,4,4,3,2";

        const decimal DefPlayerStat = 1.0m;
        const decimal DefCredMult = 0.3m;
        const decimal DefXpMult = 0.3m;

        // 卡死救援
        const bool DefAiFix = true;
        const decimal DefStallWindow = 15m;
        const bool DefRelocate = true;
        const decimal DefRelocateSeconds = 20m;

        // 瞬移
        const bool DefTeleport = true;
        const decimal DefTeleportSeconds = 35m;
        const decimal DefTeleportMove = 5m;
        const decimal DefTeleportDist = 60m;

        // 交火
        const bool DefShootBack = true;
        const bool DefEngageStop = true;
        const decimal DefEngageRange = 400m;
        const decimal DefRepairDelay = 2.5m;
        const decimal DefRepairChance = 70m;

        // 宝箱（2026-10-27 用户指定：以当前这组数为准）
        const decimal DefBoxGold1 = 200m;
        const decimal DefBoxGold5 = 500m;
        const decimal DefBoxGold10 = 800m;
        const decimal DefBoxGold50 = 2000m;
        const decimal DefBoxTankChance = 12m;
        const decimal DefBoxBookChance = 35m;

        // 每局赠送（用户自己设的，定为默认）
        const decimal DefBondsPerBattle = 1500m;
        const decimal DefGoldPerBattle = 1500m;

        // 占家
        const int DefBotDifficulty = 1;      // 0简单 1普通 2困难 3地狱
        const bool DefDefendBase = true;

        const decimal DefCaptureRate = 1.0m;
        const bool DefTakeBase = true;
        const decimal DefTakeBaseWhen = 5m;

        // bot 属性：默认 100%；反坦克炮装填 80%、火炮装填 60%
        static decimal DefBotPercent(string key)
        {
            if (key == "td_RELOAD") return 80.0m;
            if (key == "spg_RELOAD") return 60.0m;
            return 100.0m;
        }

        // ==================================================================
        // 按钮
        // ==================================================================
        /// <summary>在卡片标题行右侧放一个"恢复默认"按钮。</summary>
        Button AddResetButton(Control card, int cardWidth, Action action)
        {
            var btn = new Button();
            btn.Size = new Size(130, 26);
            btn.Location = new Point(cardWidth - 130 - 14, 7);
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.Text = _lang.T("btn.restoreDefaults");
            // 系统风格：Flat 样式在部分缩放比例下文字会被裁


            btn.ForeColor = Color.FromArgb(60, 64, 70);
            btn.Cursor = Cursors.Hand;
            btn.Click += delegate
            {
                action();
                _statusLabel.Text = _lang.T("status.defaultsRestored");
            };
            card.Controls.Add(btn);
            btn.BringToFront();

            // 卡片标题占的宽度要让开按钮，否则长标题会压到按钮下面
            foreach (Control child in card.Controls)
            {
                var label = child as Label;
                if (label != null && label.Left == 14 && label.Top == 10)
                    label.Width = cardWidth - 28 - 100;
            }
            return btn;
        }

        // ==================================================================
        // 各页的默认值
        // ==================================================================
        /// <summary>从「设置方案\出厂设置.ini」读默认值，找不到再用内置常量。</summary>
        static string FactoryValue(string keyName, string fallback)
        {
            try
            {
                string[] candidates = new string[]
                {
                    System.IO.Path.Combine(System.IO.Path.Combine(Application.StartupPath, "设置方案"), "出厂设置.ini"),
                    System.IO.Path.Combine(Application.StartupPath, "出厂设置.ini")
                };

                foreach (string file in candidates)
                {
                    if (!System.IO.File.Exists(file)) continue;
                    string text = System.IO.File.ReadAllText(file, System.Text.Encoding.UTF8);
                    string needle = "\"" + keyName + "\"";
                    int keyPos = text.IndexOf(needle);
                    if (keyPos >= 0)
                    {
                        int colon = text.IndexOf(':' , keyPos + needle.Length);
                        int q1 = colon >= 0 ? text.IndexOf('"', colon + 1) : -1;
                        int q2 = q1 >= 0 ? text.IndexOf('"', q1 + 1) : -1;
                        if (q1 > 0 && q2 > q1)
                        {
                            string v = text.Substring(q1 + 1, q2 - q1 - 1);
                            if (!string.IsNullOrEmpty(v)) return v;
                        }
                    }
                }
            }
            catch { }
            return fallback;
        }

        void ResetMainPage()
        {
            _loadingValues = true;
            try
            {
                if (_txtNickname != null) _txtNickname.Text = FactoryValue("NICKNAME", DefNickname);
                if (_txtClanTag != null) _txtClanTag.Text = FactoryValue("CLAN_TAG", DefClanTag);
                SetNum(_numCountdown, (double)DefCountdown);
            }
            finally
            {
                _loadingValues = false;
            }
        }

        /// <summary>只重置玩家属性 5 项（在战车属性页里）。</summary>
        void ResetPlayerStats()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numDmgMult, (double)DefPlayerStat);
                SetNum(_numArmorMult, (double)DefPlayerStat);
                SetNum(_numReloadMult, (double)DefPlayerStat);
                SetNum(_numVisionMult, (double)DefPlayerStat);
                SetNum(_numCamoMult, (double)DefPlayerStat);
                SetNum(_numDrumReloadMult, 1.0);
            }
            finally
            {
                _loadingValues = false;
            }
        }

        void ResetTeamsPage()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numTeam1, DefTeam1);
                SetNum(_numTeam2, DefTeam2);
                FillCompositionFromText("1", DefComposition1);
                FillCompositionFromText("2", DefComposition2);
                // 默认双方都是随机组队
                for (int i = 0; i < 2; i++)
                {
                    _compoRandom[i] = true;
                    if (_chkCompoRandom != null && i < _chkCompoRandom.Length && _chkCompoRandom[i] != null)
                        _chkCompoRandom[i].Checked = true;
                    UpdateCompoRandomState(i);
                }
                UpdateCompoTotals();

                // 等级：默认就是"随机"（原版分房）
                if (_chkTierRandom != null) _chkTierRandom.Checked = true;
                if (_chkTierPairs != null)
                    for (int i = 0; i < _chkTierPairs.Length; i++)
                        if (_chkTierPairs[i] != null) _chkTierPairs[i].Checked = false;
            }
            finally
            {
                _loadingValues = false;
            }
        }

        /// <summary>把 "2,4,4,3,2" 直接填进某一队的组成控件。</summary>
        void FillCompositionFromText(string team, string text)
        {
            int[] values = ParseComposition(text);
            if (values == null) return;
            for (int i = 0; i < BotClasses.Length && i < values.Length; i++)
            {
                NumericUpDown box;
                if (_compoNums.TryGetValue(team + "_" + BotClasses[i], out box))
                    SetNum(box, values[i]);
            }
        }

        /// <summary>玩家数据页的"恢复默认"：只重置设置，不动钱包里的钱。</summary>
        void ResetPlayerDataPage()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numBoxGold1, (double)DefBoxGold1);
                SetNum(_numBoxGold5, (double)DefBoxGold5);
                SetNum(_numBoxGold10, (double)DefBoxGold10);
                SetNum(_numBoxGold50, (double)DefBoxGold50);
                SetNum(_numBoxTankChance, (double)DefBoxTankChance);
                if (_numBoxWinsPerBox != null) SetNum(_numBoxWinsPerBox, 1);
                SetNum(_numBoxBookChance, (double)DefBoxBookChance);
                UpdateItemChance();

                SetNum(_numBondsPerBattle, (double)DefBondsPerBattle);
                SetNum(_numGoldPerBattle, (double)DefGoldPerBattle);

                // 经验 / 银币倍率
                if (_numCredMult != null) SetNum(_numCredMult, (double)DefCredMult);
                if (_numXpMult != null) SetNum(_numXpMult, (double)DefXpMult);
            }
            finally
            {
                _loadingValues = false;
            }
        }

        void ResetBotPage()
        {
            _loadingValues = true;
            try
            {
                foreach (var kv in _botNums)
                    SetNum(kv.Value, (double)DefBotPercent(kv.Key) / 100.0);
                UpdateTabColors();
            }
            finally
            {
                _loadingValues = false;
            }
        }

        void ResetAiPage()
        {
            _loadingValues = true;
            try
            {
                // 结算收益系数
                if (_numEconCrPerDamage != null) SetNum(_numEconCrPerDamage, 50);
                if (_numEconXpPerDamage != null) SetNum(_numEconXpPerDamage, 1.5);
                if (_numEconCrPerKill != null) SetNum(_numEconCrPerKill, 5000);
                if (_numEconXpPerKill != null) SetNum(_numEconXpPerKill, 200);

                if (_chkAiFix != null) _chkAiFix.Checked = DefAiFix;
                SetNum(_numStallWindow, (double)DefStallWindow);
                if (_chkRelocate != null) _chkRelocate.Checked = DefRelocate;
                SetNum(_numRelocateSeconds, (double)DefRelocateSeconds);

                if (_chkTeleport != null) _chkTeleport.Checked = DefTeleport;
        if (_chkDefendBase != null) _chkDefendBase.Checked = DefDefendBase;
        if (_radDifficulty != null)
            for (int i = 0; i < _radDifficulty.Length; i++)
                if (_radDifficulty[i] != null) _radDifficulty[i].Checked = (i == DefBotDifficulty);
                SetNum(_numTeleportSeconds, (double)DefTeleportSeconds);
                SetNum(_numTeleportMove, (double)DefTeleportMove);
                SetNum(_numTeleportDist, (double)DefTeleportDist);

                if (_chkShootBack != null) _chkShootBack.Checked = DefShootBack;
                if (_chkEngageStop != null) _chkEngageStop.Checked = DefEngageStop;
                SetNum(_numEngageRange, (double)DefEngageRange);
                SetNum(_numRepairDelay, (double)DefRepairDelay);
                SetNum(_numRepairChance, (double)DefRepairChance);

                SetNum(_numCaptureRate, (double)DefCaptureRate);
                if (_chkBotsTakeBase != null) _chkBotsTakeBase.Checked = DefTakeBase;
                SetNum(_numTakeBaseWhen, (double)DefTakeBaseWhen);

                UpdateCaptureHint();
            }
            finally
            {
                _loadingValues = false;
            }
        }

        void ResetDifficulty()
        {
            _loadingValues = true;
            try
            {
                if (_radDifficulty != null)
                    for (int i = 0; i < _radDifficulty.Length; i++)
                        if (_radDifficulty[i] != null) _radDifficulty[i].Checked = (i == DefBotDifficulty);
            }
            finally { _loadingValues = false; }
        }

        void ResetStall()
        {
            _loadingValues = true;
            try
            {
                if (_chkAiFix != null) _chkAiFix.Checked = DefAiFix;
                SetNum(_numStallWindow, (double)DefStallWindow);
                if (_chkRelocate != null) _chkRelocate.Checked = DefRelocate;
                SetNum(_numRelocateSeconds, (double)DefRelocateSeconds);
                if (_chkTeleport != null) _chkTeleport.Checked = DefTeleport;
                SetNum(_numTeleportSeconds, (double)DefTeleportSeconds);
                SetNum(_numTeleportMove, (double)DefTeleportMove);
                SetNum(_numTeleportDist, (double)DefTeleportDist);
            }
            finally { _loadingValues = false; }
        }

        void ResetFight()
        {
            _loadingValues = true;
            try
            {
                if (_chkShootBack != null) _chkShootBack.Checked = DefShootBack;
                if (_chkEngageStop != null) _chkEngageStop.Checked = DefEngageStop;
                SetNum(_numEngageRange, (double)DefEngageRange);
                SetNum(_numRepairDelay, (double)DefRepairDelay);
                SetNum(_numRepairChance, (double)DefRepairChance);
            }
            finally { _loadingValues = false; }
        }

        void ResetEcon()
        {
            _loadingValues = true;
            try
            {
                if (_numEconCrPerDamage != null) SetNum(_numEconCrPerDamage, 50);
                if (_numEconXpPerDamage != null) SetNum(_numEconXpPerDamage, 1.5);
                if (_numEconCrPerKill != null) SetNum(_numEconCrPerKill, 5000);
                if (_numEconXpPerKill != null) SetNum(_numEconXpPerKill, 200);
            }
            finally { _loadingValues = false; }
        }

        void ResetCapture()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numCaptureRate, (double)DefCaptureRate);
                if (_chkDefendBase != null) _chkDefendBase.Checked = DefDefendBase;
                if (_chkBotsTakeBase != null) _chkBotsTakeBase.Checked = DefTakeBase;
                SetNum(_numTakeBaseWhen, (double)DefTakeBaseWhen);
                UpdateCaptureHint();
            }
            finally { _loadingValues = false; }
        }


        void ResetTeamCounts()
        {
            _loadingValues = true;
            try { SetNum(_numTeam1, DefTeam1); SetNum(_numTeam2, DefTeam2); }
            finally { _loadingValues = false; }
        }

        void ResetComposition()
        {
            _loadingValues = true;
            try
            {
                FillCompositionFromText("1", DefComposition1);
                FillCompositionFromText("2", DefComposition2);
                for (int i = 0; i < 2; i++)
                {
                    _compoRandom[i] = true;
                    if (_chkCompoRandom != null && i < _chkCompoRandom.Length && _chkCompoRandom[i] != null)
                        _chkCompoRandom[i].Checked = true;
                    UpdateCompoRandomState(i);
                }
                UpdateCompoTotals();
            }
            finally { _loadingValues = false; }
        }

        void ResetTier()
        {
            _loadingValues = true;
            try
            {
                if (_chkTierRandom != null) _chkTierRandom.Checked = true;
                if (_chkTierPairs != null)
                    for (int i = 0; i < _chkTierPairs.Length; i++)
                        if (_chkTierPairs[i] != null) _chkTierPairs[i].Checked = false;
            }
            finally { _loadingValues = false; }
        }

        void ResetResultsMult()
        {
            _loadingValues = true;
            try
            {
                if (_numCredMult != null) SetNum(_numCredMult, (double)DefCredMult);
                if (_numXpMult != null) SetNum(_numXpMult, (double)DefXpMult);
            }
            finally { _loadingValues = false; }
        }

        void ResetLootbox()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numBoxGold1, (double)DefBoxGold1);
                SetNum(_numBoxGold5, (double)DefBoxGold5);
                SetNum(_numBoxGold10, (double)DefBoxGold10);
                SetNum(_numBoxGold50, (double)DefBoxGold50);
                SetNum(_numBoxTankChance, (double)DefBoxTankChance);
                SetNum(_numBoxBookChance, (double)DefBoxBookChance);
                if (_numBoxWinsPerBox != null) SetNum(_numBoxWinsPerBox, 1);
                UpdateItemChance();
            }
            finally { _loadingValues = false; }
        }

        void ResetPerBattleRewards()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numBondsPerBattle, (double)DefBondsPerBattle);
                SetNum(_numGoldPerBattle, (double)DefGoldPerBattle);
            }
            finally { _loadingValues = false; }
        }

    }
}
