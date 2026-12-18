// MainForm.Save.cs - 把界面上的值读进 config.json，以及存档相关操作

using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        // ---- config.json 里的键名 ----
        const string K_NICKNAME = "NICKNAME";
        const string K_COUNTDOWN = "BATTLE_COUNTDOWN_SECONDS";
        // 结算系数
        const string K_ECON_CR_DMG = "AI_FIX_CREDITS_PER_DAMAGE";
        const string K_ECON_XP_DMG = "AI_FIX_XP_PER_DAMAGE";
        const string K_ECON_CR_KILL = "AI_FIX_CREDITS_PER_KILL";
        const string K_ECON_XP_KILL = "AI_FIX_XP_PER_KILL";

        const string K_KILL_ALL = "AI_FIX_KILL_ALL_ENABLED";
        const string K_CLAN_TAG = "CLAN_TAG";

        const string K_TIER_PAIRS = "AI_FIX_TIER_PAIRS";

        const string K_TEAM1 = "BOTS_TEAM1_COUNT";
        const string K_TEAM2 = "BOTS_TEAM2_COUNT";
        const string K_AI_FIX = "AI_FIX_ENABLED";
        const string K_STALL_WINDOW = "AI_FIX_WINDOW";
        const string K_RELOCATE = "AI_FIX_RELOCATE";
        const string K_RELOCATE_SECONDS = "AI_FIX_RELOCATE_SECONDS";
        const string K_ENGAGE_STOP = "BOTS_ENGAGE_STOP";
        const string K_ENGAGE_RANGE = "BOTS_ENGAGE_RANGE";
        const string K_SHOOT_BACK = "BOTS_SHOOT_BACK";
        const string K_CAPTURE_RATE = "AI_FIX_CAPTURE_RATE";
        const string K_TAKE_BASE = "AI_FIX_BOTS_TAKE_BASE";
        const string K_TAKE_BASE_AT = "AI_FIX_BOTS_TAKE_BASE_AT";

        // 瞬移：卡死检测 + 朝基地方向跳一段
        const string K_TELEPORT = "AI_FIX_TELEPORT";
        const string K_TELEPORT_SECONDS = "AI_FIX_TELEPORT_SECONDS";
        const string K_TELEPORT_MOVE = "AI_FIX_TELEPORT_MOVE_MIN";
        const string K_TELEPORT_DIST = "AI_FIX_TELEPORT_DISTANCE";

        // 履带修理延迟（offhangar2 原本就支持，只是没暴露出来）
        const string K_REPAIR_DELAY = "BOTS_CONSUMABLE_DELAY";
        const string K_REPAIR_CHANCE = "BOTS_REPAIR_KIT_CHANCE";

        // 坦克类别组成："3,4,3,2,1"（轻,中,重,反,火）
        const string K_COMPO1 = "BOTS_TEAM1_COMPOSITION";
        const string K_COMPO2 = "BOTS_TEAM2_COMPOSITION";

        // 玩家数据管理页
        // bot 难度 / 回防
        const string K_BOT_DIFFICULTY = "AI_FIX_BOT_DIFFICULTY";
        const string K_DEFEND_BASE = "AI_FIX_DEFEND_BASE";

        const string K_BONDS_PER_BATTLE = "AI_FIX_BONDS_PER_BATTLE";
        const string K_RESULTS_CREDITS = "RESULTS_MULT_CREDITS";
        const string K_RESULTS_XP = "RESULTS_MULT_XP";
        const string K_GOLD_PER_BATTLE = "AI_FIX_GOLD_PER_BATTLE";

        // 玩家属性倍率（尚待 Python 端实现，先写进配置）
        const string K_P_DAMAGE = "AI_FIX_PLAYER_DAMAGE_MULT";
        const string K_P_AMMO = "AI_FIX_PLAYER_AMMO_MULT";
        const string K_P_HP = "AI_FIX_PLAYER_HP_MULT";
        const string K_P_ARMOR = "AI_FIX_PLAYER_ARMOR_MULT";
        const string K_P_RELOAD = "AI_FIX_PLAYER_RELOAD_MULT";
        const string K_P_VISION = "AI_FIX_PLAYER_VISION_MULT";
        const string K_P_CAMO = "AI_FIX_PLAYER_CAMO_MULT";

        /// <summary>bot 属性的配置键：AI_FIX_BOT_&lt;类别&gt;_&lt;项目&gt;_PCT</summary>
        static string BotKey(string clsStat)
        {
            return "AI_FIX_BOT_" + clsStat.ToUpperInvariant() + "_PCT";
        }

        // ==================================================================
        // 从 config 填到界面
        // ==================================================================
        void FillControls()
        {
            if (_config == null || !_config.Loaded) return;
            _loadingValues = true;
            SetAllEnabled(true);

            _txtNickname.Text = AsciiNickname(_config.GetString(K_NICKNAME, "Player"));

            SetNum(_numCountdown, _config.GetNumber(K_COUNTDOWN, 9));




            if (_chkWeaken != null)
            {
                _chkWeaken.Checked = _config.GetBool("AI_FIX_WEAKEN_ENABLED", true);
                SetNum(_numWeakenPct, _config.GetNumber("AI_FIX_WEAKEN_PCT", 5.0));

                }

            // 趋势图显示范围
            if (_numTrendLimit != null)
            {
                decimal tl = (decimal)_config.GetNumber("UI_TREND_BATTLES", 50);
                if (tl < _numTrendLimit.Minimum) tl = _numTrendLimit.Minimum;
                if (tl > _numTrendLimit.Maximum) tl = _numTrendLimit.Maximum;
                _numTrendLimit.Value = tl;
                _trendLimit = (int)tl;
            }


            // 按车辆覆盖
            LoadVehicleRules();

            // 一键全解锁
            if (_chkUnlockAll != null)
            {
                try { _chkUnlockAll.Text = _lang.T("field.unlockAll"); } catch { }
                _chkUnlockAll.Checked = _config.GetNumber("ACCOUNT_UNLOCK_ALL", 0) != 0;
            }

            // bot 开火
            if (_chkDoubleTap != null) _chkDoubleTap.Checked = _config.GetBool("AI_FIX_DOUBLE_TAP", false);
            if (_numDoubleTapDelay != null) SetNum(_numDoubleTapDelay, _config.GetNumber("AI_FIX_DOUBLE_TAP_DELAY", 2.0));
            if (_numDoubleTapFactor != null) SetNum(_numDoubleTapFactor, _config.GetNumber("AI_FIX_DOUBLE_TAP_FACTOR", 0.4) * 100.0);

            if (_chkBotShoot != null)
            {
                try { _chkBotShoot.Text = _lang.T("bot.shoot"); } catch { }
                _chkBotShoot.Checked = _config.GetBool("BOTS_SHOOT", true);
            }


            SetNum(_numDmgMult, _config.GetNumber(K_P_DAMAGE, 1.0));
            SetNum(_numArmorMult, _config.GetNumber(K_P_ARMOR, 1.0));
            SetNum(_numReloadMult, _config.GetNumber(K_P_RELOAD, 1.0));
            SetNum(_numVisionMult, _config.GetNumber(K_P_VISION, 1.0));
            SetNum(_numCamoMult, _config.GetNumber(K_P_CAMO, 1.0));
            SetNum(_numDrumReloadMult, _config.GetNumber("AI_FIX_PLAYER_DRUM_RELOAD_MULT", 1.0));

            // bot 属性：45 项，默认 100%，反坦装填 80%、火炮装填 60%
            foreach (var kv in _botNums)
                SetNum(kv.Value, _config.GetNumber(BotKey(kv.Key), DefaultBotPercent(kv.Key)) / 100.0);

            string tierPairs = _config.GetString(K_TIER_PAIRS, "");
            bool tierRandom = string.IsNullOrEmpty(tierPairs);
            if (_chkTierRandom != null) _chkTierRandom.Checked = tierRandom;
            if (_chkTierPairs != null)
            {
                for (int i = 0; i < _chkTierPairs.Length; i++)
                {
                    if (_chkTierPairs[i] == null) continue;
                    string tag = (string)_chkTierPairs[i].Tag;
                    _chkTierPairs[i].Checked = !tierRandom && tierPairs.IndexOf(tag) >= 0;
                }
            }

            SetNum(_numTeam1, _config.GetNumber(K_TEAM1, 10));
            SetNum(_numTeam2, _config.GetNumber(K_TEAM2, 12));



            _chkAiFix.Checked = _config.GetBool(K_AI_FIX, true);
            SetNum(_numStallWindow, _config.GetNumber(K_STALL_WINDOW, 20));
            _chkRelocate.Checked = _config.GetBool(K_RELOCATE, true);
            SetNum(_numRelocateSeconds, _config.GetNumber(K_RELOCATE_SECONDS, 20));

            _chkShootBack.Checked = _config.GetBool(K_SHOOT_BACK, true);
            _chkEngageStop.Checked = _config.GetBool(K_ENGAGE_STOP, true);
            SetNum(_numEngageRange, _config.GetNumber(K_ENGAGE_RANGE, 400));

            SetNum(_numCaptureRate, _config.GetNumber(K_CAPTURE_RATE, 1.0));
            _chkBotsTakeBase.Checked = _config.GetBool(K_TAKE_BASE, true);
            SetNum(_numTakeBaseWhen, _config.GetNumber(K_TAKE_BASE_AT, 5));

            _chkTeleport.Checked = _config.GetBool(K_TELEPORT, false);
            SetNum(_numTeleportSeconds, _config.GetNumber(K_TELEPORT_SECONDS, 35));
            SetNum(_numTeleportMove, _config.GetNumber(K_TELEPORT_MOVE, 5));
            SetNum(_numTeleportDist, _config.GetNumber(K_TELEPORT_DIST, 60));

            SetNum(_numRepairDelay, _config.GetNumber(K_REPAIR_DELAY, 2.5));
            // 配置里是 0.0~1.0 的小数，界面显示百分比
            SetNum(_numRepairChance, _config.GetNumber(K_REPAIR_CHANCE, 0.7) * 100.0);

            FillComposition(K_COMPO1, "1");
            FillComposition(K_COMPO2, "2");
            SyncCompoChecks();
            UpdateCompoTotals();

            int diff = (int)_config.GetNumber(K_BOT_DIFFICULTY, 1);
            if (_radDifficulty != null)
                for (int i = 0; i < _radDifficulty.Length; i++)
                    if (_radDifficulty[i] != null) _radDifficulty[i].Checked = (i == diff);
            if (_chkDefendBase != null)
            {
                bool seen = _config.GetBool("AI_FIX_DEFEND_BASE_DEFAULTED", false);
                if (!seen)
                {
                    _chkDefendBase.Checked = true;
                    _config.Set(K_DEFEND_BASE, true);
                    _config.Set("AI_FIX_DEFEND_BASE_DEFAULTED", true);
                    string saveError;
                    try { _config.Save(out saveError); } catch { }
                }
                else
                {
                    _chkDefendBase.Checked = _config.GetBool(K_DEFEND_BASE, true);
                }
            }

            SetNum(_numBondsPerBattle, _config.GetNumber(K_BONDS_PER_BATTLE, 1500));
            if (_numCredMult != null) SetNum(_numCredMult, _config.GetNumber(K_RESULTS_CREDITS, 0.3));
            if (_numXpMult != null) SetNum(_numXpMult, _config.GetNumber(K_RESULTS_XP, 0.3));
            SetNum(_numGoldPerBattle, _config.GetNumber(K_GOLD_PER_BATTLE, 1500));

            SetNum(_numEconCrPerDamage, _config.GetNumber(K_ECON_CR_DMG, 50));
            SetNum(_numEconXpPerDamage, _config.GetNumber(K_ECON_XP_DMG, 1.5));
            SetNum(_numEconCrPerKill, _config.GetNumber(K_ECON_CR_KILL, 5000));
            SetNum(_numEconXpPerKill, _config.GetNumber(K_ECON_XP_KILL, 200));

            // 读配置后按随机开关重新决定类别输入框是否可用
            if (_compoRandom != null && _compoRandom.Length >= 2)
            {
                UpdateCompoRandomState(0);
                UpdateCompoRandomState(1);
            }

            if (_chkKillAll != null)
            {
                // 旧配置里可能是游戏生成的 false；首次升级强制回到默认勾选一次
                bool seen = _config.GetBool("AI_FIX_KILL_ALL_DEFAULTED", false);
                if (!seen)
                {
                    _chkKillAll.Checked = true;
                    _config.Set(K_KILL_ALL, true);
                    _config.Set("AI_FIX_KILL_ALL_DEFAULTED", true);
                    string saveError;
                    try { _config.Save(out saveError); } catch { }
                }
                else
                {
                    _chkKillAll.Checked = _config.GetBool(K_KILL_ALL, true);
                }
            }
            if (_txtClanTag != null)
            {
                string clan = _config.GetString(K_CLAN_TAG, "");
                _txtClanTag.Text = string.IsNullOrEmpty(clan) ? DefClanTag : clan;
            }

            FillLootboxControls();
            LoadPerformanceControls();
            // OH2 选项卡片是在读 config 之前建好的，这里按磁盘值重新填一次，
            // 否则保存时会把界面上的默认 1.0 写回去。
            try { LoadOh2Options(); } catch { }

            EnsurePhysicsSettings();
            _loadingValues = false;
        }

        static void SetNum(NumericUpDown box, double value)
        {
            if (box == null) return;
            decimal v = (decimal)value;
            box.Value = Clamp(v, box.Minimum, box.Maximum);
        }

        // ==================================================================
        // 从界面写回 config
        // ==================================================================
        bool ApplyToConfig()
        {
            if (_config == null || !_config.Loaded)
            {
                MessageBox.Show(this, _lang.T("status.modNotInstalled"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (_loadingValues) return false;
            if (!EnsureGameClosed("保存设置")) return false;

            // 重新读一次磁盘上的 config，避免把别的页（黑名单）刚保存的键覆盖掉
            try { _config.Load(); } catch { }

            string nickname = _txtNickname.Text.Trim();
            if (nickname.Length == 0)
            {
                MessageBox.Show(this, _lang.T("status.invalidValue", _lang.T("field.nickname")),
                    _lang.T("dialog.warn"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtNickname.Focus();
                return false;
            }
            // 游戏客户端只认 ASCII 名字：中文名会让客户端卡在"正在连接"
            string ascii = AsciiNickname(nickname);
            if (!string.Equals(ascii, nickname, StringComparison.Ordinal))
            {
                MessageBox.Show(this, _lang.T("nickname.asciiOnly", ascii), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtNickname.Text = ascii;
                nickname = ascii;
            }

            if (nickname.Length > 24) nickname = nickname.Substring(0, 24);

            // 只在值真的变化时才写入，没动过的键保持原来的写法
            SetIfStr(K_NICKNAME, nickname);
            SetIfNum(K_COUNTDOWN, (double)(int)_numCountdown.Value, false);




            // 按车辆覆盖

            // 一键全解锁
            if (_chkUnlockAll != null)
                SetIfNum("ACCOUNT_UNLOCK_ALL", _chkUnlockAll.Checked ? 1 : 0, false);

            // bot 开火
            if (_chkBotShoot != null)
                SetIfBool("BOTS_SHOOT", _chkBotShoot.Checked);




                // 削血
            if (_chkWeaken != null)
            {
                SetIfBool("AI_FIX_WEAKEN_ENABLED", _chkWeaken.Checked);
                SetIfNum("AI_FIX_WEAKEN_PCT", (double)_numWeakenPct.Value, false);
                SetIfString("AI_FIX_WEAKEN_KEY", "KEY_F10");
            }

            // 趋势图显示范围
            if (_numTrendLimit != null)
                SetIfNum("UI_TREND_BATTLES", (double)_numTrendLimit.Value, false);


            // 按车辆覆盖倍率
            SaveVehicleRulesToConfig();

            LogLine("已写入 config.json");


            SetIfNum(K_P_DAMAGE, (double)_numDmgMult.Value, true);
            SetIfNum(K_P_ARMOR, (double)_numArmorMult.Value, true);
            SetIfNum(K_P_RELOAD, (double)_numReloadMult.Value, true);
            SetIfNum(K_P_VISION, (double)_numVisionMult.Value, true);
            SetIfNum(K_P_CAMO, (double)_numCamoMult.Value, true);
            if (_numDrumReloadMult != null) SetIfNum("AI_FIX_PLAYER_DRUM_RELOAD_MULT", (double)_numDrumReloadMult.Value, true);

            foreach (var kv in _botNums)
                SetIfNum(BotKey(kv.Key), (double)kv.Value.Value * 100.0, false);

            var picked = new List<string>();
            if (_chkTierPairs != null && _chkTierRandom != null && !_chkTierRandom.Checked)
            {
                for (int i = 0; i < _chkTierPairs.Length; i++)
                    if (_chkTierPairs[i] != null && _chkTierPairs[i].Checked)
                        picked.Add((string)_chkTierPairs[i].Tag);
            }
            SetIfStr(K_TIER_PAIRS, string.Join(",", picked.ToArray()));

            SetIfNum(K_TEAM1, (double)(int)_numTeam1.Value, false);
            SetIfNum(K_TEAM2, (double)(int)_numTeam2.Value, false);


            SetIfBool(K_AI_FIX, _chkAiFix.Checked);
            SetIfNum(K_STALL_WINDOW, (double)_numStallWindow.Value, true);
            SetIfBool(K_RELOCATE, _chkRelocate.Checked);
            SetIfNum(K_RELOCATE_SECONDS, (double)_numRelocateSeconds.Value, true);

            SetIfBool(K_SHOOT_BACK, _chkShootBack.Checked);
            SetIfBool(K_ENGAGE_STOP, _chkEngageStop.Checked);
            SetIfNum(K_ENGAGE_RANGE, (double)(int)_numEngageRange.Value, true);

            SetIfNum(K_CAPTURE_RATE, (double)_numCaptureRate.Value, true);
            SetIfBool(K_TAKE_BASE, _chkBotsTakeBase.Checked);
            SetIfNum(K_TAKE_BASE_AT, (double)(int)_numTakeBaseWhen.Value, false);

            SetIfBool(K_TELEPORT, _chkTeleport.Checked);
            SetIfNum(K_TELEPORT_SECONDS, (double)(int)_numTeleportSeconds.Value, false);
            SetIfNum(K_TELEPORT_MOVE, (double)(int)_numTeleportMove.Value, false);
            SetIfNum(K_TELEPORT_DIST, (double)(int)_numTeleportDist.Value, false);

            SetIfNum(K_REPAIR_DELAY, (double)_numRepairDelay.Value, true);
            SetIfNum(K_REPAIR_CHANCE, (double)_numRepairChance.Value / 100.0, true);

            // 地图：勾了随机就不写，保留原值
            try
            {
                bool randomMap = _chkRandomMap != null && _chkRandomMap.Checked;
                string mapId = SelectedMapId();
                if (!randomMap && !string.IsNullOrEmpty(mapId)) SetIfStr("BATTLE_MAP", mapId);
                SetIfBool("BATTLE_MAP_FORCE", !randomMap && !string.IsNullOrEmpty(mapId));
            }
            catch { }

            SetIfStr(K_COMPO1, _compoRandom[0] ? "" : CompositionText("1"));
            SetIfStr(K_COMPO2, _compoRandom[1] ? "" : CompositionText("2"));
            SetIfBool("BOTS_TEAM1_RANDOM", _compoRandom[0]);
            SetIfBool("BOTS_TEAM2_RANDOM", _compoRandom[1]);

            int chosenDiff = 1;
            if (_radDifficulty != null)
                for (int i = 0; i < _radDifficulty.Length; i++)
                    if (_radDifficulty[i] != null && _radDifficulty[i].Checked) chosenDiff = i;
            SetIfNum(K_BOT_DIFFICULTY, chosenDiff, false);
            SetIfBool(K_DEFEND_BASE, _chkDefendBase != null && _chkDefendBase.Checked);

            SetIfNum(K_BONDS_PER_BATTLE, (double)(int)_numBondsPerBattle.Value, false);
            if (_chkDoubleTap != null) SetIfBool("AI_FIX_DOUBLE_TAP", _chkDoubleTap.Checked);
            if (_numDoubleTapDelay != null) SetIfNum("AI_FIX_DOUBLE_TAP_DELAY", (double)_numDoubleTapDelay.Value, true);
            if (_numDoubleTapFactor != null) SetIfNum("AI_FIX_DOUBLE_TAP_FACTOR", (double)_numDoubleTapFactor.Value / 100.0, true);
        if (_numCredMult != null) SetIfNum(K_RESULTS_CREDITS, (double)_numCredMult.Value, false);
        if (_numXpMult != null) SetIfNum(K_RESULTS_XP, (double)_numXpMult.Value, false);
            SetIfNum(K_GOLD_PER_BATTLE, (double)(int)_numGoldPerBattle.Value, false);

            SetIfNum(K_ECON_CR_DMG, (double)_numEconCrPerDamage.Value, false);
            SetIfNum(K_ECON_XP_DMG, (double)_numEconXpPerDamage.Value, true);
            SetIfNum(K_ECON_CR_KILL, (double)_numEconCrPerKill.Value, false);
            SetIfNum(K_ECON_XP_KILL, (double)_numEconXpPerKill.Value, false);

            SetIfBool(K_KILL_ALL, _chkKillAll != null && _chkKillAll.Checked);
            SetIfStr(K_CLAN_TAG, _txtClanTag == null ? "" : _txtClanTag.Text.Trim());

            // OH2 11.4 选项（弹药倍率等）。以前只有这个卡片的「恢复默认」
            // 会写这些键，改了数值再点底部「保存设置」不会落盘，
            // 所以弹药倍率看起来一直不生效。这里并入主保存。
            if (_nuAmmo != null) SetIfNum("BATTLE_AMMO_MULTIPLIER", (double)_nuAmmo.Value, true);
            if (_nuAmmoCap != null) SetIfNum("BATTLE_AMMO_MULTIPLIER_CAP", (double)_nuAmmoCap.Value, false);
            if (_nuDailyX3 != null) SetIfNum("PREMIUM_DAILY_X3_USES", (double)(int)_nuDailyX3.Value, false);
            if (_ckRamming != null) SetIfBool("OH2_RAMMING", _ckRamming.Checked);
            if (_ckBotRoutes != null) SetIfBool("OH2_BOT_ROUTES", _ckBotRoutes.Checked);
            if (_ckFarGround != null) SetIfBool("OH2_FAR_GROUND", _ckFarGround.Checked);
            if (_ckSupport != null) SetIfBool("BOTS_SUPPORT_REQUEST", _ckSupport.Checked);
            if (_ckCrossNation != null) SetIfBool("SPECIAL_CREW_CROSS_NATION", _ckCrossNation.Checked);
            if (_lblOh2OptStatus != null) _lblOh2OptStatus.Text = _lang.T("oh2opt.saved");

            ApplyPerformanceSettings();

            if (!ApplyLootboxSettings()) return false;

            string error;
            if (!_config.Save(out error))
            {
                MessageBox.Show(this, _lang.T("status.saveFailed", error), _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            _statusLabel.Text = _lang.T("status.saved") + ": " + _config.Path;
            ClearDirty();
            return true;
        }



        // ---- 三个"变了才写"的小工具 ----
        void SetIfStr(string key, string value)
        {
            if (_config.Data != null && _config.Data.ContainsKey(key) && _config.GetString(key, null) == value)
                return;
            _config.Set(key, value);
        }

        void SetIfString(string key, string value)
        {
            if (_config.Data != null && _config.Data.ContainsKey(key) && _config.GetString(key, null) == value)
                return;
            _config.Set(key, value);
        }

        void SetIfBool(string key, bool value)
        {
            if (_config.Data != null && _config.Data.ContainsKey(key) && _config.GetBool(key, !value) == value)
                return;
            _config.Set(key, value);
        }

        /// <summary>
        /// 校正 config.json 里的物理开关。
        ///
        /// 9.8 曾把这几项当成“诊断探针”关掉，结果物理全部退回纯 Python：
        ///   · OH2_NP = off        → 原生物理加速（mod_oh2_np / oh2_np.pyd）失效，
        ///                           开局每辆车的物理步要 0.2～1.4 秒，画面一顿
        ///                           一顿，车看起来就在往下沉；
        ///   · OH2_SITUATION_PHYSICS / BATTLE_DRIVE_STATIC_HULL
        ///                         → 表面判定和静态车体碰撞，关掉后车会陷进地形。
        /// 这里恢复成 9.0 的开启状态。真正省算力的是障碍探针高度：
        /// 1 = 最便宜的一档，保持不变。
        /// </summary>
        void EnsurePhysicsSettings()
        {
            if (_config == null || !_config.Loaded) return;
            bool changed = false;
            if (!string.Equals(_config.GetString("OH2_NP", "full"), "full", StringComparison.OrdinalIgnoreCase))
            {
                _config.Set("OH2_NP", "full");
                changed = true;
            }
            if (!_config.GetBool("OH2_SITUATION_PHYSICS", true)) { _config.Set("OH2_SITUATION_PHYSICS", true); changed = true; }
            if (!_config.GetBool("BATTLE_DRIVE_STATIC_HULL", true)) { _config.Set("BATTLE_DRIVE_STATIC_HULL", true); changed = true; }
            if (Math.Abs(_config.GetNumber("BATTLE_DRIVE_PROBE_HEIGHTS", 1.0) - 1.0) > 1e-9) { _config.Set("BATTLE_DRIVE_PROBE_HEIGHTS", 1); changed = true; }

            // 开局卡顿的取舍（2026-12-01）：
            // 玩家身边每多一辆“完整物理”的车，开局就要多建一套刚体，
            // 实测单车建成/首次接触要 0.1～1.7 秒，都在开局 30 秒内发生。
            // 这里只给玩家和最近 2 辆 bot 完整物理，其余走廉价步进；
            // 物理半径也从 RB7 的 100～120 米收到 LOW 档的约 65 米。
            if (Math.Abs(_config.GetNumber("OH2_BODY_CAP", 6.0) - 2.0) > 1e-9) { _config.Set("OH2_BODY_CAP", 2); changed = true; }
            if (Math.Abs(_config.GetNumber("OH2_BODY_CAP_CONTACT", 10.0) - 4.0) > 1e-9) { _config.Set("OH2_BODY_CAP_CONTACT", 4.0); changed = true; }
            if (Math.Abs(_config.GetNumber("OH2_BODY_CAP_HOLD", 2.0) - 6.0) > 1e-9) { _config.Set("OH2_BODY_CAP_HOLD", 6.0); changed = true; }
            if (Math.Abs(_config.GetNumber("OH2_BODY_CAP_MARGIN", 2.0) - 3.0) > 1e-9) { _config.Set("OH2_BODY_CAP_MARGIN", 3); changed = true; }
            if (!string.Equals(_config.GetString("OH2_BOTFIGHT_PIN_LOD", "PROFILE"), "PROFILE", StringComparison.OrdinalIgnoreCase))
            {
                _config.Set("OH2_BOTFIGHT_PIN_LOD", "PROFILE");
                changed = true;
            }

            if (changed)
            {
                string err;
                _config.Save(out err);
                LogLine("已应用物理/性能设置：原生物理加速、身边 2 台满物理、65 米物理半径");
            }
        }

        void SetIfNum(string key, double value, bool wasFloat)
        {
            if (_config.Data != null && _config.Data.ContainsKey(key))
            {
                double current = _config.GetNumber(key, double.NaN);
                if (!double.IsNaN(current) && Math.Abs(current - value) < 1e-9) return;
            }
            _config.Set(key, new JsonNumber(value, wasFloat));
        }

        // ==================================================================
        // 存档
        // ==================================================================
        void SetCompoRandom(int idx, bool value)
        {
            if (_compoRandom == null || idx < 0 || idx >= _compoRandom.Length) return;
            _compoRandom[idx] = value;
            if (_chkCompoRandom != null && idx < _chkCompoRandom.Length && _chkCompoRandom[idx] != null
                && _chkCompoRandom[idx].Checked != value)
                _chkCompoRandom[idx].Checked = value;
            UpdateCompoRandomState(idx);
        }

        /// <summary>把 "3,4,3,2,1" 填进界面；缺失或格式不对就用默认比例</summary>
        void FillComposition(string key, string team)
        {
            string raw = _config.GetString(key, "");
            // 旧版默认固定全重坦，和“启动时默认随机组队”冲突；视为未保存，回到随机默认。
            if (raw == "0,0,15,0,0") raw = "";
            int[] wanted = ParseComposition(raw);
            bool hasSaved = wanted != null;
            if (wanted == null) wanted = DefaultComposition(team);
            int idx = team == "1" ? 0 : 1;
            // 新配置默认随机组队；只有显式保存过 false 才用固定配比
            bool random = _config.GetBool(team == "1" ? "BOTS_TEAM1_RANDOM" : "BOTS_TEAM2_RANDOM", true);
            if (random || !hasSaved)
            {
                wanted = DefaultComposition(team);
                hasSaved = false;
            }
            if (hasSaved)
            {
                _compoRandom[idx] = false;
                if (_chkCompoRandom != null && idx < _chkCompoRandom.Length && _chkCompoRandom[idx] != null)
                    _chkCompoRandom[idx].Checked = false;
                UpdateCompoRandomState(idx);
            }
            else
            {
                _compoRandom[idx] = true;
                if (_chkCompoRandom != null && idx < _chkCompoRandom.Length && _chkCompoRandom[idx] != null)
                    _chkCompoRandom[idx].Checked = true;
                UpdateCompoRandomState(idx);
            }
            for (int i = 0; i < BotClasses.Length && i < wanted.Length; i++)
            {
                NumericUpDown box;
                if (_compoNums.TryGetValue(team + "_" + BotClasses[i], out box))
                    SetNum(box, wanted[i]);
            }
        }

        static int[] ParseComposition(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string[] parts = raw.Split(new char[] { ',', ';', '/', ' ' },
                                       StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 5) return null;
            int[] result = new int[5];
            for (int i = 0; i < 5; i++)
            {
                int value;
                if (!int.TryParse(parts[i].Trim(), out value)) return null;
                if (value < 0) value = 0;
                if (value > 15) value = 15;
                result[i] = value;
            }
            return result;
        }

        /// <summary>原版配比：轻 2 / 中 4 / 重 3 / 反 3 / 火 2，按队伍数量缩放</summary>
        int[] DefaultComposition(string team)
        {
            int size = team == "1" ? (int)_numTeam1.Value : (int)_numTeam2.Value;
            int[] baseRatio = { 2, 4, 3, 3, 2 };   // 合计 14
            int[] result = new int[5];
            int used = 0;
            for (int i = 0; i < 5; i++)
            {
                int n = (int)Math.Round(size * (double)baseRatio[i] / 14.0);
                if (n < 0) n = 0;
                result[i] = n;
                used += n;
            }
            int guard = 0;
            while (used < size && guard++ < 20) { result[1]++; used++; }
            while (used > size && guard++ < 40)
            {
                for (int i = 4; i >= 0 && used > size; i--)
                    if (result[i] > 0) { result[i]--; used--; }
            }
            return result;
        }

        string CompositionText(string team)
        {
            var parts = new List<string>();
            for (int i = 0; i < BotClasses.Length; i++)
            {
                NumericUpDown box;
                if (_compoNums.TryGetValue(team + "_" + BotClasses[i], out box))
                    parts.Add(((int)box.Value).ToString());
                else
                    parts.Add("0");
            }
            return string.Join(",", parts.ToArray());
        }
        void OnBackupSaves()
        {
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string dest = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups"), stamp);
                string target = Path.Combine(dest, "offhangar2");
                Directory.CreateDirectory(target);

                // 存档就一个目录：%APPDATA%\Wargaming.net\WorldOfTanks\offhangar2
                // 里面 account.dat 是全部进度，另外两个是任务/高级账号的小状态，一起带走也就几十 KB。
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string saveDir = Path.Combine(Path.Combine(Path.Combine(Path.Combine(appData,
                    "Wargaming.net"), "WorldOfTanks"), "offhangar2"));

                int count = 0;
                if (Directory.Exists(saveDir))
                {
                    // 整个存档目录一起带走：account.dat、任务/高级账号状态、
                    // 狗牌，以及 records\ 里的战斗记录，总共也就几十 KB。
                    count = CopyTree(saveDir, target, 5000);
                }

                if (count == 0)
                {
                    MessageBox.Show(this, _lang.T("status.backupNoSave"), _lang.T("dialog.warn"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    try { Directory.Delete(dest, true); } catch { }
                    return;
                }

                string note =
                    "这是 Wot 2.3 的存档备份（只备份了存档本身，不含缓存/日志）。\r\n\r\n" +
                    "原位置：\r\n" +
                    "  %APPDATA%\\Wargaming.net\\WorldOfTanks\\offhangar2\\\r\n\r\n" +
                    "要还原，把本目录 offhangar2 里的文件复制回去，覆盖同名文件即可。\r\n" +
                    "（还原前先退出游戏，否则游戏退出时会把内存里的进度写回去）\r\n";
                File.WriteAllText(Path.Combine(dest, "还原说明.txt"), note,
                    new System.Text.UTF8Encoding(false));
                WriteBackupMeta(dest);

                _settings.LastBackup = dest;
                _settings.Save();
                UpdateSavesPageInfo();
                _statusLabel.Text = _lang.T("status.backupDone", dest);
                MessageBox.Show(this,
                    _lang.T("status.backupDone", dest) + "\r\n\r\n共 " + count + " 个文件，只含存档。",
                    _lang.T("dialog.info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ShowError(_lang.T("status.backupFailed", ex.Message));
            }
        }

        static int CopyTree(string source, string dest, int limit)
        {
            int count = 0;
            try
            {
                foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                {
                    if (count >= limit) break;
                    string rel = file.Substring(source.Length).TrimStart('\\', '/');
                    string target = Path.Combine(dest, rel);
                    Deployer_EnsureDir(Path.GetDirectoryName(target));
                    File.Copy(file, target, true);
                    count++;
                }
            }
            catch { }
            return count;
        }

        static void Deployer_EnsureDir(string dir)
        {
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
        }

        void OnRestoreConfig()
        {
            if (_config == null) return;
            string bak = _config.Path + ".launcher_backup";
            if (!File.Exists(bak))
            {
                MessageBox.Show(this, _lang.T("dialog.noBackup"), _lang.T("dialog.info"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, _lang.T("dialog.restoreAsk"), _lang.T("dialog.info"),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            try
            {
                File.Copy(bak, _config.Path, true);
                _config.Load();
                FillControls();
                _statusLabel.Text = _lang.T("dialog.restoreDone");
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        /// <summary>启动时检查配置里的玩家名：中文名会让客户端卡在连接界面。</summary>
        void CheckNicknameOnStartup()
        {
            if (_config == null || !_config.Loaded) return;
            string raw = _config.GetString("NICKNAME", "Player");
            string ascii = AsciiNickname(raw);
            if (string.Equals(raw, ascii, StringComparison.Ordinal)) return;

            if (_txtNickname != null) _txtNickname.Text = ascii;
            SetIfStr("NICKNAME", ascii);
            string error;
            _config.Save(out error);
            LogLine("玩家名含中文，已自动改为：" + ascii);
            MessageBox.Show(this, _lang.T("nickname.asciiOnly", ascii), _lang.T("dialog.warn"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        /// <summary>把玩家名压成 ASCII：客户端遇到中文名会卡在"正在连接"。</summary>
        static string AsciiNickname(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Player";
            var sb = new System.Text.StringBuilder();
            foreach (char c in raw.Trim())
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                          (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.';
                if (ok) sb.Append(c);
            }
            string s = sb.ToString();
            if (s.Length == 0) return "Player";
            if (s.Length > 24) s = s.Substring(0, 24);
            return s;
        }
    }
}
