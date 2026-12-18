# -*- coding: utf-8 -*-
"""队伍类别的"随机"从按钮改成复选框（勾选 = 随机组队）。"""
import io

# ---------- 1. 页面 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

START = c.find(u'            // 每行末尾一个"随机"按钮')
END = c.find(u'            _lblCompoMine = AddRawLabel', START)
if START < 0 or END < 0:
    print('!! button block not found')
    raise SystemExit(1)

NEW = u'''            // 每行末尾一个"随机组队"复选框
            _chkCompoRandom = new CheckBox[2];
            int[] btnY = { 68, 128 };
            for (int r = 0; r < 2; r++)
            {
                var box = new CheckBox();
                box.Location = new Point(642, btnY[r] + 2);
                box.Size = new Size(110, 22);
                box.Text = _lang.T("compo.random");
                box.Tag = (r == 0) ? "1" : "2";
                int captured = r;
                box.CheckedChanged += delegate
                {
                    _compoRandom[captured] = box.Checked;
                    UpdateCompoRandomState(captured);
                };
                compo.Controls.Add(box);
                _chkCompoRandom[r] = box;
            }

'''
c = c[:START] + NEW + c[END:]
io.open(P, 'w', encoding='utf-8').write(c)
print('checkboxes wired')

# ---------- 2. 状态刷新 ----------
c = io.open(P, encoding='utf-8').read()
OLD = u'''            if (_btnCompoRandom != null && idx < _btnCompoRandom.Length && _btnCompoRandom[idx] != null)
                _btnCompoRandom[idx].Text = _lang.T(random ? "compo.randomOn" : "compo.random");'''
NEW2 = u'''            if (_chkCompoRandom != null && idx < _chkCompoRandom.Length && _chkCompoRandom[idx] != null)
                _chkCompoRandom[idx].Text = _lang.T(random ? "compo.randomOn" : "compo.random");'''
if OLD in c:
    c = c.replace(OLD, NEW2)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('state text updated')

# ---------- 3. 字段 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
c = c.replace(u'        Button[] _btnCompoRandom;', u'        CheckBox[] _chkCompoRandom;')
io.open(P, 'w', encoding='utf-8').write(c)
print('field renamed')

# ---------- 4. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
t = t.replace(u'            { "compo.random",           new[] { "随机", "Random" } },',
              u'            { "compo.random",           new[] { "随机组队", "Random mix" } },')
t = t.replace(u'            { "compo.randomOn",         new[] { "已随机", "Random ON" } },',
              u'            { "compo.randomOn",         new[] { "随机组队 ✓", "Random mix ✓" } },')
io.open(P, 'w', encoding='utf-8').write(t)
print('lang updated')
