# -*- coding: utf-8 -*-
"""主界面地图行加"随机地图"复选框。"""
import io

P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            AddRawLabel(battle, _lang.T("nextBattle.note"), 316, 78, width - 336,
                Color.Gray, null);'''
NEW = u'''            _chkRandomMap = new CheckBox();
            _chkRandomMap.Location = new Point(316, 76);
            _chkRandomMap.Size = new Size(110, 22);
            _chkRandomMap.Text = _lang.T("map.random");
            _chkRandomMap.CheckedChanged += delegate
            {
                if (_cmbMap != null) _cmbMap.Enabled = !_chkRandomMap.Checked && _cmbMap.Items.Count > 0
                    && !(_cmbMap.Items.Count == 1 && ((MapEntry)_cmbMap.Items[0]).Id == "");
            };
            battle.Controls.Add(_chkRandomMap);'''
if OLD in c and u'_chkRandomMap' not in c:
    c = c.replace(OLD, NEW, 1)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('random map checkbox added')
else:
    print('!! anchor missing or already present')

# 字段
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()
if u'_chkRandomMap' not in c:
    c = c.replace(u'        ComboBox _cmbMap;',
                  u'        ComboBox _cmbMap;\n'
                  u'        CheckBox _chkRandomMap;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('field added')

# 语言
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'map.random' not in t:
    anchor = u'            { "field.map",'
    entry = u'            { "map.random",           new[] { "随机地图", "Random map" } },\n'
    t = t.replace(anchor, entry + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')
