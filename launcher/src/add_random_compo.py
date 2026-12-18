# -*- coding: utf-8 -*-
"""双方队伍类别行末尾加"随机"按钮。

点击后这一队不再按设定配比组队（配置写成空字符串，Python 那边就是原版随机）。
再点一次恢复成用输入框里的数字。
"""
import io

# ---------- 1. 页面：按钮 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''                AddLabel(compo, rowKeys[r], 20, rowY[r], 100);
                for (int i = 0; i < BotClasses.Length; i++)
                {'''
NEW = u'''                AddLabel(compo, rowKeys[r], 20, rowY[r], 100);
                for (int i = 0; i < BotClasses.Length; i++)
                {'''
# 在行循环结束后加按钮：找到 _lblCompoMine 附近，改成在循环内加
OLD_LOOP_END = u'''                    num.ValueChanged += delegate
                    {
                        // 类别改了：先把这一队的 bot 数量同步成类别合计'''
NEW_LOOP_END = u'''                    num.ValueChanged += delegate
                    {
                        // 类别改了：先把这一队的 bot 数量同步成类别合计'''

# 在循环后面（_lblCompoMine 之前）插入按钮
ANCHOR = u'''            _lblCompoMine = AddRawLabel(compo, "", 20, 108, width - 40, Color.Gray, null);'''
BUTTONS = u'''            // 每行末尾一个"随机"按钮
            _btnCompoRandom = new Button[2];
            int[] btnY = { 68, 128 };
            for (int r = 0; r < 2; r++)
            {
                var btn = new Button();
                btn.Location = new Point(648, btnY[r]);
                btn.Size = new Size(76, 26);
                btn.Text = _lang.T("compo.random");
                btn.Tag = (r == 0) ? "1" : "2";
                btn.Click += delegate(object s, EventArgs e)
                {
                    var b = s as Button;
                    if (b == null) return;
                    string tk = (string)b.Tag;
                    int idx = tk == "1" ? 0 : 1;
                    _compoRandom[idx] = !_compoRandom[idx];
                    UpdateCompoRandomState(idx);
                };
                compo.Controls.Add(btn);
                _btnCompoRandom[r] = btn;
            }

            _lblCompoMine = AddRawLabel(compo, "", 20, 108, width - 40, Color.Gray, null);'''

if ANCHOR in c and u'_btnCompoRandom' not in c:
    c = c.replace(ANCHOR, BUTTONS, 1)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('random buttons added')
else:
    print('!! anchor missing or already present')

# ---------- 2. 状态切换 + 保存 ----------
c = io.open(P, encoding='utf-8').read()
if u'UpdateCompoRandomState' not in c:
    HELPER_ANCHOR = u'        void UpdateCompoTotals()'
    HELPER = u'''        // 两队各自是否用"随机组队"
        bool[] _compoRandom = new bool[2];

        /// <summary>切换随机状态后刷新界面：随机时输入框变灰、按钮换字。</summary>
        void UpdateCompoRandomState(int idx)
        {
            string teamKey = idx == 0 ? "1" : "2";
            bool random = _compoRandom[idx];
            for (int i = 0; i < BotClasses.Length; i++)
            {
                var ctl = _compoNums[teamKey + "_" + BotClasses[i]] as NumericUpDown;
                if (ctl != null) ctl.Enabled = !random;
            }
            if (_btnCompoRandom != null && idx < _btnCompoRandom.Length && _btnCompoRandom[idx] != null)
                _btnCompoRandom[idx].Text = _lang.T(random ? "compo.randomOn" : "compo.random");
            UpdateCompoTotals();
        }

'''
    c = c.replace(HELPER_ANCHOR, HELPER + HELPER_ANCHOR, 1)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('state helper added')

# ---------- 3. 字段 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
if u'_btnCompoRandom' not in c:
    c = c.replace(u'        TextBox _txtClanTag;',
                  u'        TextBox _txtClanTag;\n'
                  u'        Button[] _btnCompoRandom;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('field added')

# ---------- 4. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'compo.random' not in t:
    anchor = u'            { "compo.mine",'
    extra = (u'            { "compo.random",           new[] { "随机", "Random" } },\n'
             u'            { "compo.randomOn",         new[] { "已随机", "Random ON" } },\n')
    t = t.replace(anchor, extra + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')

# ---------- 5. 保存时用随机状态 ----------
P = 'MainForm.Save.cs'
c = io.open(P, encoding='utf-8').read()
OLD_W = u'''            SetIfStr(K_COMPO1, CompositionText("1"));'''
NEW_W = u'''            SetIfStr(K_COMPO1, _compoRandom[0] ? "" : CompositionText("1"));'''
if OLD_W in c:
    c = c.replace(OLD_W, NEW_W)
    print('compo1 random wired')
OLD_W2 = u'''            SetIfStr(K_COMPO2, CompositionText("2"));'''
NEW_W2 = u'''            SetIfStr(K_COMPO2, _compoRandom[1] ? "" : CompositionText("2"));'''
if OLD_W2 in c:
    c = c.replace(OLD_W2, NEW_W2)
    print('compo2 random wired')
io.open(P, 'w', encoding='utf-8').write(c)
