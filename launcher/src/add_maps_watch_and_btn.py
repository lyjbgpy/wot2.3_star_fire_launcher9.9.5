# -*- coding: utf-8 -*-
"""两件事：
  1. 地图列表也跟着定时器刷新（游戏跑过之后不用重启启动器）
  2. 双方队伍配置页也放一个"应用到下一局"按钮
"""
import io

# ---------- 1. Timer 里加地图检测 ----------
P = 'MainForm.History.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''                    DateTime stamp = File.GetLastWriteTime(path);
                    if (stamp == _battleLogStamp) return;
                    _battleLogStamp = stamp;
                    RefreshBattleLog();'''
NEW = u'''                    DateTime stamp = File.GetLastWriteTime(path);
                    if (stamp != _battleLogStamp)
                    {
                        _battleLogStamp = stamp;
                        RefreshBattleLog();
                    }

                    // 地图列表也是游戏生成的，出现或更新就重读
                    string maps = MapsFilePath;
                    if (!string.IsNullOrEmpty(maps) && File.Exists(maps))
                    {
                        DateTime ms = File.GetLastWriteTime(maps);
                        if (ms != _mapsStamp)
                        {
                            _mapsStamp = ms;
                            RefreshMapList();
                        }
                    }'''
if OLD in c:
    c = c.replace(OLD, NEW)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('timer watches maps')
else:
    print('!! timer block not matched')

# 字段
P = 'MainForm.History.cs'
c = io.open(P, encoding='utf-8').read()
if u'_mapsStamp' not in c:
    c = c.replace(u'        DateTime _battleLogStamp;',
                  u'        DateTime _battleLogStamp;\n        DateTime _mapsStamp;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('mapsStamp field added')

# ---------- 2. 队伍页加按钮 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

ANCHOR = u'''            _lblCompoMine = AddRawLabel(compo, "", 20, 108, width - 40, Color.Gray, null);'''
BUTTON = u'''            var btnApplyNext2 = new Button();
            btnApplyNext2.Location = new Point(620, 172);
            btnApplyNext2.Size = new Size(140, 28);
            btnApplyNext2.Text = _lang.T("btn.applyNext");
            btnApplyNext2.Click += delegate { OnApplyNextBattle(); };
            compo.Controls.Add(btnApplyNext2);

            _lblCompoMine = AddRawLabel(compo, "", 20, 108, width - 40, Color.Gray, null);'''
if ANCHOR in c and u'btnApplyNext2' not in c:
    c = c.replace(ANCHOR, BUTTON, 1)
    # 类别卡片加高一点，给按钮留位置
    c = c.replace(u'var compo = AddCard(page, "group.composition", 0, 368, width, 250);',
                  u'var compo = AddCard(page, "group.composition", 0, 368, width, 220);')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('teams page button added')
else:
    print('!! teams anchor missing or already added')
