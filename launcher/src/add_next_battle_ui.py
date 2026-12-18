# -*- coding: utf-8 -*-
"""第一期启动器侧：地图下拉框 + "应用到下一局"按钮。

地图列表来自游戏导出的 oh2_maps.json；
按钮写 oh2_next_battle.json，游戏下次进战斗时读取并删除。
"""
import io

# ---------- 1. 页面：战斗设置卡片加一行 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            _chkKillAll = new CheckBox();
            _chkKillAll.Location = new Point(300, 38);
            _chkKillAll.Size = new Size(width - 300, 22);
            _chkKillAll.Font = new Font(Font.FontFamily, 8.5f, FontStyle.Regular);
            battle.Controls.Add(_chkKillAll);'''
NEW = u'''            _chkKillAll = new CheckBox();
            _chkKillAll.Location = new Point(300, 38);
            _chkKillAll.Size = new Size(width - 300, 22);
            _chkKillAll.Font = new Font(Font.FontFamily, 8.5f, FontStyle.Regular);
            battle.Controls.Add(_chkKillAll);

            // ---- 下一局热重载 ----
            AddLabel(battle, "field.map", 16, 76, 60);
            _cmbMap = new ComboBox();
            _cmbMap.Location = new Point(80, 73);
            _cmbMap.Size = new Size(220, 24);
            _cmbMap.DropDownStyle = ComboBoxStyle.DropDownList;
            battle.Controls.Add(_cmbMap);

            _btnApplyNext = new Button();
            _btnApplyNext.Location = new Point(316, 72);
            _btnApplyNext.Size = new Size(140, 28);
            _btnApplyNext.Text = _lang.T("btn.applyNext");
            _btnApplyNext.Click += delegate { OnApplyNextBattle(); };
            battle.Controls.Add(_btnApplyNext);

            AddRawLabel(battle, _lang.T("nextBattle.note"), 466, 78, width - 486,
                Color.Gray, null);'''
if OLD in c:
    c = c.replace(OLD, NEW, 1)
    # 卡片加高 82 -> 118，下面的玩家属性下移
    c = c.replace(u'var battle = AddCard(page, "group.battle", 0, 300, width, 82);',
                  u'var battle = AddCard(page, "group.battle", 0, 300, width, 118);')
    c = c.replace(u'var player = AddCard(page, "group.player", 0, 392, width, 230);',
                  u'var player = AddCard(page, "group.player", 0, 428, width, 230);')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('map combo placed')
else:
    print('!! battle card block not matched')

# ---------- 2. 字段 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
if u'_cmbMap' not in c:
    c = c.replace(u'        CheckBox _chkKillAll;',
                  u'        CheckBox _chkKillAll;\n'
                  u'        ComboBox _cmbMap;\n'
                  u'        Button _btnApplyNext;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('fields added')

# ---------- 3. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'btn.applyNext' not in t:
    anchor = u'            { "field.killAll",'
    extra = (u'            { "field.map",             new[] { "地图", "Map" } },\n'
             u'            { "btn.applyNext",         new[] { "应用到下一局", "Apply to next battle" } },\n'
             u'            { "nextBattle.note",       new[] { "游戏开着也能改：点这里，下一局生效，不用重启。", '
             u'"Works while the game is running: applies to the next battle, no restart." } },\n'
             u'            { "nextBattle.done",       new[] { "已写入下一局参数，共 {0} 项。进游戏打一局就会生效。", '
             u'"Staged {0} setting(s) for the next battle." } },\n')
    t = t.replace(anchor, extra + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')
