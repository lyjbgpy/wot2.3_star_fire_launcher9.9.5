# -*- coding: utf-8 -*-
"""AI 逻辑页底部加"火炮辅助"卡片：两个开关。"""
import io

P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

ANCHOR = u'            var cap = AddCard(page, "group.capture", 0, 508, width, 186);'
CARD = u'''            // ---- 火炮辅助 ----
            var arty = AddCard(page, "group.artyHelp", 0, 706, width, 108);

            _chkNoRenderClamp = AddCheck(arty, "arty.noClamp", 20, 40, width - 40);
            _chkSpgHullTurn = AddCheck(arty, "arty.hullTurn", 20, 68, width - 40);

            AddRawLabel(arty, _lang.T("arty.note"), 20, 92, width - 40, Color.Gray, null);

            var cap = AddCard(page, "group.capture", 0, 508, width, 186);'''
if ANCHOR in c and u'_chkNoRenderClamp' not in c:
    c = c.replace(ANCHOR, CARD, 1)
    # 经济卡片下移 118，滚动区加大
    c = c.replace(u'var econ = AddCard(page, "group.economy", 0, 710, width, 132);',
                  u'var econ = AddCard(page, "group.economy", 0, 828, width, 132);')
    c = c.replace(u'page.AutoScrollMinSize = new Size(780, 850);',
                  u'page.AutoScrollMinSize = new Size(780, 980);')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('arty card added')
else:
    print('!! anchor missing or already added')

# 字段
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
if u'_chkNoRenderClamp' not in c:
    c = c.replace(u'        CheckBox _chkKillAll;',
                  u'        CheckBox _chkKillAll;\n'
                  u'        CheckBox _chkNoRenderClamp, _chkSpgHullTurn;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('fields added')

# 语言
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'group.artyHelp' not in t:
    anchor = u'            { "group.economy",'
    extra = (u'            { "group.artyHelp",        new[] { "火炮辅助", "Arty helpers" } },\n'
             u'            { "arty.noClamp",          new[] { "取消 565 米渲染裁剪（远处点亮的敌人也能显示）", '
             u'"Remove the 565 m render clamp (spotted enemies show at any range)" } },\n'
             u'            { "arty.hullTurn",          new[] { "炮塔到极限时车体自动跟着转", '
             u'"Hull turns by itself when the gun reaches its traverse limit" } },\n'
             u'            { "arty.note",              new[] { "这两项原来是独立的 mod，现在合并进来了，不用再单独装。改完下一局生效。", '
             u'"These were separate mods; they are built in now. Changes apply next battle." } },\n')
    t = t.replace(anchor, extra + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')

# 读写
P = 'MainForm.Save.cs'
c = io.open(P, encoding='utf-8').read()
if u'K_NO_RENDER_CLAMP' not in c:
    c = c.replace(u'        const string K_KILL_ALL = "AI_FIX_KILL_ALL_ENABLED";',
                  u'        const string K_KILL_ALL = "AI_FIX_KILL_ALL_ENABLED";\n'
                  u'        const string K_NO_RENDER_CLAMP = "AI_FIX_NO_RENDER_CLAMP";\n'
                  u'        const string K_SPG_HULL_TURN = "AI_FIX_SPG_HULL_TURN";')
    c = c.replace(u'            if (_chkKillAll != null) _chkKillAll.Checked = _config.GetBool(K_KILL_ALL, true);',
                  u'            if (_chkKillAll != null) _chkKillAll.Checked = _config.GetBool(K_KILL_ALL, true);\n'
                  u'            if (_chkNoRenderClamp != null) _chkNoRenderClamp.Checked = _config.GetBool(K_NO_RENDER_CLAMP, true);\n'
                  u'            if (_chkSpgHullTurn != null) _chkSpgHullTurn.Checked = _config.GetBool(K_SPG_HULL_TURN, true);')
    c = c.replace(u'            SetIfBool(K_KILL_ALL, _chkKillAll != null && _chkKillAll.Checked);',
                  u'            SetIfBool(K_KILL_ALL, _chkKillAll != null && _chkKillAll.Checked);\n'
                  u'            SetIfBool(K_NO_RENDER_CLAMP, _chkNoRenderClamp != null && _chkNoRenderClamp.Checked);\n'
                  u'            SetIfBool(K_SPG_HULL_TURN, _chkSpgHullTurn != null && _chkSpgHullTurn.Checked);')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('save wired')
