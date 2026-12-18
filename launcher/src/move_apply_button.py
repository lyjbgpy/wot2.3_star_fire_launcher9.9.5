# -*- coding: utf-8 -*-
"""1. 删掉主界面和队伍配置页里的"应用到下一局"按钮
2. 底栏那个按钮旁边加说明：点击之后，所有修改都应用到下一局（游戏开着也能改）
"""
import io

# ---------- 1. 主界面删按钮，保留地图下拉 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD_MAIN = u'''            _btnApplyNext = new Button();
            _btnApplyNext.Location = new Point(316, 72);
            _btnApplyNext.Size = new Size(140, 28);
            _btnApplyNext.Text = _lang.T("btn.applyNext");
            _btnApplyNext.Click += delegate { OnApplyNextBattle(); };
            battle.Controls.Add(_btnApplyNext);

            AddRawLabel(battle, _lang.T("nextBattle.note"), 466, 78, width - 486,
                Color.Gray, null);'''
NEW_MAIN = u'''            AddRawLabel(battle, _lang.T("nextBattle.note"), 316, 78, width - 336,
                Color.Gray, null);'''
if OLD_MAIN in c:
    c = c.replace(OLD_MAIN, NEW_MAIN, 1)
    print('main page button removed')
else:
    print('!! main button block not matched')

# ---------- 2. 队伍页删按钮 ----------
OLD_TEAM = u'''            var btnApplyNext2 = new Button();
            btnApplyNext2.Location = new Point(620, 160);
            btnApplyNext2.Size = new Size(140, 28);
            btnApplyNext2.Text = _lang.T("btn.applyNext");
            btnApplyNext2.Click += delegate { OnApplyNextBattle(); };
            compo.Controls.Add(btnApplyNext2);

'''
if OLD_TEAM in c:
    c = c.replace(OLD_TEAM, u'', 1)
    print('teams page button removed')
else:
    print('!! teams button block not matched')

io.open(P, 'w', encoding='utf-8').write(c)

# ---------- 3. 删字段 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
c = c.replace(u'        Button _btnApplyNext;\n', u'')
io.open(P, 'w', encoding='utf-8').write(c)
print('field removed')

# ---------- 4. 底栏加说明 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
OLD_BAR = u'''            _btnApplyNextBar = MakeBarButton(bar, "", x, 150);
            _btnApplyNextBar.Click += delegate { OnApplyNextBattle(); };'''
NEW_BAR = u'''            _btnApplyNextBar = MakeBarButton(bar, "", x, 150);
            _btnApplyNextBar.Click += delegate { OnApplyNextBattle(); };

            var barNote = new Label();
            barNote.Location = new Point(x + 160, 16);
            barNote.Size = new Size(330, 22);
            barNote.ForeColor = Color.Gray;
            barNote.Font = new Font(Font.FontFamily, 8.25f, FontStyle.Regular);
            barNote.Text = _lang.T("nextBattle.barNote");
            bar.Controls.Add(barNote);'''
if OLD_BAR in c:
    c = c.replace(OLD_BAR, NEW_BAR, 1)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('bar note added')
else:
    print('!! bar block not matched')

# ---------- 5. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'nextBattle.barNote' not in t:
    anchor = u'            { "nextBattle.note",'
    entry = (u'            { "nextBattle.barNote",     new[] { "点击之后，所有修改都应用到下一局（游戏开着也能改）", '
             u'"Click to apply all changes to the next battle (works while the game is running)" } },\n')
    t = t.replace(anchor, entry + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')
