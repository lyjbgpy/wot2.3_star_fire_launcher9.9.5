# -*- coding: utf-8 -*-
"""三处界面改动：
  1. 主界面倒计时右边加 F9 秒杀开关
  2. 类别数字变化时自动同步队伍数量
  3. 账号卡片加"军团标签"输入框（就是名字后面的 [420]）
"""
import io

# ---------- 1. F9 开关 + 军团标签 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            AddLabel(battle, "field.countdown", 16, 40, 150);
            _numCountdown = AddNum(battle, 180, 38, 0, 300, 6, 1, 0, 80);'''
NEW = u'''            AddLabel(battle, "field.countdown", 16, 40, 150);
            _numCountdown = AddNum(battle, 180, 38, 0, 300, 6, 1, 0, 80);

            _chkKillAll = new CheckBox();
            _chkKillAll.Location = new Point(300, 38);
            _chkKillAll.Size = new Size(width - 320, 22);
            battle.Controls.Add(_chkKillAll);'''
if OLD in c:
    c = c.replace(OLD, NEW, 1)
    print('kill switch placed')

# 军团标签：加在账号卡片玩家姓名右边
OLD2 = u'''            _txtNickname = new TextBox();'''
NEW2 = u'''            AddLabel(acc, "field.clanTag", 400, 40, 90);
            _txtClanTag = new TextBox();
            _txtClanTag.Location = new Point(494, 37);
            _txtClanTag.Size = new Size(80, 23);
            acc.Controls.Add(_txtClanTag);

            _txtNickname = new TextBox();'''
if OLD2 in c and u'_txtClanTag' not in c:
    c = c.replace(OLD2, NEW2, 1)
    print('clan tag input added')

io.open(P, 'w', encoding='utf-8').write(c)

# ---------- 2. 字段 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
if u'_chkKillAll' not in c:
    c = c.replace(u'        CheckBox _chkDefendBase;',
                  u'        CheckBox _chkDefendBase;\n'
                  u'        CheckBox _chkKillAll;\n'
                  u'        TextBox _txtClanTag;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('fields added')

# ---------- 3. 类别自动同步队伍数 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()
OLD3 = u'''                    num.ValueChanged += delegate { UpdateCompoTotals(); };'''
NEW3 = u'''                    string teamKey = teams[r];
                    num.ValueChanged += delegate
                    {
                        UpdateCompoTotals();
                        // 类别改了：把这一队的 bot 数量同步成类别合计
                        if (_loadingValues) return;
                        int total = 0;
                        for (int k = 0; k < BotClasses.Length; k++)
                        {
                            var ctl = _compoNums[teamKey + "_" + BotClasses[k]] as NumericUpDown;
                            if (ctl != null) total += (int)ctl.Value;
                        }
                        if (total <= 0) return;
                        if (teamKey == "1") SetNum(_numTeam1, total);
                        else SetNum(_numTeam2, total);
                    };'''
if OLD3 in c:
    c = c.replace(OLD3, NEW3)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('composition sync wired')

# ---------- 4. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'field.killAll' not in t:
    anchor = u'            { "field.countdown",'
    extra = (u'            { "field.killAll",          new[] { "F9 一键秒杀全部敌人（战斗中按 F9）", '
             u'"F9 wipes all enemies (press F9 in battle)" } },\n'
             u'            { "field.clanTag",          new[] { "军团标签", "Clan tag" } },\n')
    t = t.replace(anchor, extra + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang keys added')

# ---------- 5. 读写 ----------
P = 'MainForm.Save.cs'
c = io.open(P, encoding='utf-8').read()
if u'K_KILL_ALL' not in c:
    c = c.replace(u'        const string K_TIER_PAIRS = "AI_FIX_TIER_PAIRS";',
                  u'        const string K_KILL_ALL = "AI_FIX_KILL_ALL_ENABLED";\n'
                  u'        const string K_CLAN_TAG = "CLAN_TAG";\n\n'
                  u'        const string K_TIER_PAIRS = "AI_FIX_TIER_PAIRS";')

    c = c.replace(u'            FillLootboxControls();',
                  u'            if (_chkKillAll != null) _chkKillAll.Checked = _config.GetBool(K_KILL_ALL, true);\n'
                  u'            if (_txtClanTag != null) _txtClanTag.Text = _config.GetString(K_CLAN_TAG, "");\n\n'
                  u'            FillLootboxControls();')

    c = c.replace(u'            if (!ApplyLootboxSettings()) return false;',
                  u'            SetIfBool(K_KILL_ALL, _chkKillAll != null && _chkKillAll.Checked);\n'
                  u'            SetIfStr(K_CLAN_TAG, _txtClanTag == null ? "" : _txtClanTag.Text.Trim());\n\n'
                  u'            if (!ApplyLootboxSettings()) return false;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('save wired')

# ---------- 6. 语言切换刷新 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()
if u'_chkKillAll.Text = ' not in c:
    c = c.replace(u'            if (_chkDefendBase != null) _chkDefendBase.Text = _lang.T("field.defendBase");',
                  u'            if (_chkDefendBase != null) _chkDefendBase.Text = _lang.T("field.defendBase");\n'
                  u'            if (_chkKillAll != null) _chkKillAll.Text = _lang.T("field.killAll");')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('relabel wired')
