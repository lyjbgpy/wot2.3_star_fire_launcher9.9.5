# -*- coding: utf-8 -*-
"""紧急调整默认值：
  1. 随机地图、我方随机组队、敌方随机组队 —— 三个都默认勾选
  2. 我方队伍人数默认 10，敌方默认 12（含"恢复默认"）
"""
import io

# ---------- 1. 恢复默认的数值 ----------
P = 'MainForm.Defaults.cs'
c = io.open(P, encoding='utf-8').read()
c = c.replace(u'const int DefTeam1 = 14;', u'const int DefTeam1 = 10;')
c = c.replace(u'const int DefTeam2 = 15;', u'const int DefTeam2 = 12;')
io.open(P, 'w', encoding='utf-8').write(c)
print('defaults: 10 / 12')

# ---------- 2. 三个复选框默认勾选 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

# 随机地图
OLD = u'''            _chkRandomMap.CheckedChanged += delegate'''
NEW = u'''            _chkRandomMap.Checked = true;
            _chkRandomMap.CheckedChanged += delegate'''
if OLD in c and u'_chkRandomMap.Checked = true;' not in c:
    c = c.replace(OLD, NEW, 1)
    print('random map checked by default')

# 随机组队
OLD2 = u'''                int captured = r;
                box.CheckedChanged += delegate'''
NEW2 = u'''                int captured = r;
                _compoRandom[r] = true;
                box.Checked = true;
                box.CheckedChanged += delegate'''
if OLD2 in c and u'_compoRandom[r] = true;' not in c:
    c = c.replace(OLD2, NEW2, 1)
    print('composition random checked by default')

io.open(P, 'w', encoding='utf-8').write(c)

# ---------- 3. 初始化后把输入框变灰 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()
if u'UpdateCompoRandomState(0); UpdateCompoRandomState(1);' not in c:
    # 放在类别页面构建完之后（_lblCompoTheirs 附近）
    anchor = u'            _lblCompoTheirs = AddRawLabel('
    idx = c.find(anchor)
    if idx >= 0:
        end = c.find(u';', idx) + 1
        c = c[:end] + u'\n\n            // 默认两队都是随机组队，把输入框变灰\n            UpdateCompoRandomState(0);\n            UpdateCompoRandomState(1);' + c[end:]
        io.open(P, 'w', encoding='utf-8').write(c)
        print('initial gray state applied')
    else:
        print('!! composed label anchor not found')
