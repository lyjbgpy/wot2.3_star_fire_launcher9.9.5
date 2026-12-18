# -*- coding: utf-8 -*-
"""精确删除小地图作弊功能（启动器侧）。"""
import io
import re

SRC = r'C:\Users\Administrator\..\..'
BASE = r'H:\05deepseek_work\2.3星火启动器5.0版-源码\launcher\src'


def read(name):
    return io.open(BASE + '\\' + name, encoding='utf-8').read()


def write(name, text):
    io.open(BASE + '\\' + name, 'w', encoding='utf-8').write(text)


# ---------- Pages.cs ----------
t = read('MainForm.Pages.cs')
start = t.find('            // 小地图显示敌人（F9 旁边）')
if start >= 0:
    end = t.find('            battle.Controls.Add(_chkShowEnemies);', start)
    if end >= 0:
        end = t.find('\n', end) + 1
        t = t[:start] + t[end:]
        write('MainForm.Pages.cs', t)
        print('Pages.cs: minimap block removed')
else:
    print('Pages.cs: block not found')

# ---------- MainForm.cs ----------
t = read('MainForm.cs')
t = t.replace('        CheckBox _chkShowEnemies;\n', '')
# 删 ClearControls 里的读取块
start = t.find('            // 小地图显示敌人')
if start >= 0:
    end = t.find('            }\n', t.find('_chkShowEnemies.Checked = _miniRaw != 0;', start))
    if end >= 0:
        end += len('            }\n')
        t = t[:start] + t[end:]
        print('MainForm.cs: read block removed')
write('MainForm.cs', t)

# ---------- Save.cs ----------
t = read('MainForm.Save.cs')
t = t.replace('''            // 小地图显示敌人
            if (_chkShowEnemies != null)
            {
                try { _chkShowEnemies.Text = _lang.T("battle.showEnemies"); } catch { }
                _chkShowEnemies.Checked = _config.GetNumber("MINIMAP_SHOW_ENEMIES", 0) != 0;
            }
''', '')
t = t.replace('''
            // 小地图显示敌人
            if (_chkShowEnemies != null)
                SetIfNum("MINIMAP_SHOW_ENEMIES", _chkShowEnemies.Checked ? 1 : 0, false);
''', '')
write('MainForm.Save.cs', t)

# ---------- Lang.cs ----------
t = read('Lang.cs')
lines = [l for l in t.split('\n') if '"battle.showEnemies"' not in l]
write('Lang.cs', '\n'.join(lines))

print('done')
