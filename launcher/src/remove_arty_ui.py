# -*- coding: utf-8 -*-
"""去掉「火炮辅助」卡片：两个功能默认开、静默运行，不给用户看开关。"""
import io

# ---------- 1. 删卡片 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

START = c.find(u'            // ---- 火炮辅助 ----')
END = c.find(u'            var cap = AddCard(page, "group.capture"', START)
if START < 0 or END < 0:
    print('!! arty block not found')
    raise SystemExit(1)

c = c[:START] + c[END:]

# 经济卡片移回原位，滚动区收回去
c = c.replace(u'var econ = AddCard(page, "group.economy", 0, 828, width, 132);',
              u'var econ = AddCard(page, "group.economy", 0, 710, width, 132);')
c = c.replace(u'page.AutoScrollMinSize = new Size(780, 980);',
              u'page.AutoScrollMinSize = new Size(780, 850);')

# 语言切换里的两行也删掉
c = c.replace(u'            if (_chkNoRenderClamp != null) _chkNoRenderClamp.Text = _lang.T("arty.noClamp");\n', u'')
c = c.replace(u'            if (_chkSpgHullTurn != null) _chkSpgHullTurn.Text = _lang.T("arty.hullTurn");\n', u'')

io.open(P, 'w', encoding='utf-8').write(c)
print('card removed')

# ---------- 2. 删字段 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
c = c.replace(u'        CheckBox _chkNoRenderClamp, _chkSpgHullTurn;\n', u'')
io.open(P, 'w', encoding='utf-8').write(c)
print('fields removed')

# ---------- 3. 删读写 ----------
P = 'MainForm.Save.cs'
c = io.open(P, encoding='utf-8').read()
c = c.replace(u'        const string K_NO_RENDER_CLAMP = "AI_FIX_NO_RENDER_CLAMP";\n', u'')
c = c.replace(u'        const string K_SPG_HULL_TURN = "AI_FIX_SPG_HULL_TURN";\n', u'')
c = c.replace(u'            if (_chkNoRenderClamp != null) _chkNoRenderClamp.Checked = _config.GetBool(K_NO_RENDER_CLAMP, true);\n', u'')
c = c.replace(u'            if (_chkSpgHullTurn != null) _chkSpgHullTurn.Checked = _config.GetBool(K_SPG_HULL_TURN, true);\n', u'')
c = c.replace(u'            SetIfBool(K_NO_RENDER_CLAMP, _chkNoRenderClamp != null && _chkNoRenderClamp.Checked);\n', u'')
c = c.replace(u'            SetIfBool(K_SPG_HULL_TURN, _chkSpgHullTurn != null && _chkSpgHullTurn.Checked);\n', u'')
io.open(P, 'w', encoding='utf-8').write(c)
print('save code removed')

# ---------- 4. 检查残留 ----------
for name, path in (('Pages', 'MainForm.Pages.cs'), ('MainForm', 'MainForm.cs'), ('Save', 'MainForm.Save.cs')):
    text = io.open(path, encoding='utf-8').read()
    left = [n for n in ('_chkNoRenderClamp', '_chkSpgHullTurn', 'group.artyHelp', 'arty.noClamp')
            if n in text]
    print('%s leftovers: %s' % (name, left or 'none'))
