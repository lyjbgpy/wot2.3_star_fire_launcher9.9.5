# -*- coding: utf-8 -*-
"""修：改类别时，说明里的 "合计 X / Y" 用的是旧 Y。

原来先 UpdateCompoTotals() 再 SetNum（同步队伍数），
所以显示的还是同步前的队伍数。改成最后统一刷新。
"""
import io

P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''                    string teamKey = teams[r];
                    num.ValueChanged += delegate
                    {
                        UpdateCompoTotals();
                        // 类别改了：把这一队的 bot 数量同步成类别合计
                        if (_loadingValues) return;
                        int total = 0;
                        for (int k = 0; k < BotClasses.Length; k++)
                        {
                            var ctl = _compoNums[teamKey + "_" + BotClasses[k]] as NumericUpDown;
                            if (ctl != null) total += (int)ctl.Value;
                        }
                        if (total <= 0) return;
                        if (teamKey == "1") SetNum(_numTeam1, total);
                        else SetNum(_numTeam2, total);
                    };'''

NEW = u'''                    string teamKey = teams[r];
                    num.ValueChanged += delegate
                    {
                        // 类别改了：先把这一队的 bot 数量同步成类别合计
                        if (!_loadingValues)
                        {
                            int total = 0;
                            for (int k = 0; k < BotClasses.Length; k++)
                            {
                                var ctl = _compoNums[teamKey + "_" + BotClasses[k]] as NumericUpDown;
                                if (ctl != null) total += (int)ctl.Value;
                            }
                            if (total > 0)
                            {
                                if (teamKey == "1") SetNum(_numTeam1, total);
                                else SetNum(_numTeam2, total);
                            }
                        }
                        // 队伍数已经更新过，再刷新合计，显示才不会用旧的 Y
                        UpdateCompoTotals();
                    };'''

if OLD in c:
    c = c.replace(OLD, NEW)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('total refresh order fixed')
else:
    print('!! block not matched')

# 队伍数量本身变化时也刷新合计
OLD2 = u'''            _numTeam1 = AddNum(team, 250, 44, 0, 15, 10, 1, 0, 80);'''
NEW2 = u'''            _numTeam1 = AddNum(team, 250, 44, 0, 15, 10, 1, 0, 80);
            _numTeam1.ValueChanged += delegate { UpdateCompoTotals(); };'''
if OLD2 in c:
    c = c.replace(OLD2, NEW2, 1)
    print('team1 change wired')

OLD3 = u'''            _numTeam2 = AddNum(team, 250, 80, 0, 15, 12, 1, 0, 80);'''
NEW3 = u'''            _numTeam2 = AddNum(team, 250, 80, 0, 15, 12, 1, 0, 80);
            _numTeam2.ValueChanged += delegate { UpdateCompoTotals(); };'''
if OLD3 in c:
    c = c.replace(OLD3, NEW3, 1)
    print('team2 change wired')
