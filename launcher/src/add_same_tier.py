# -*- coding: utf-8 -*-
"""等级组合加一个"0"（全部同级）。在 src 目录里跑，用相对文件名。"""
import io

# ---------- 1. Pages.cs：7 项 -> 8 项 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

START = c.find(u'            _chkTierPairs = new CheckBox[7];')
END = c.find(u'            var tierNote = new Label();', START)
if START < 0 or END < 0:
    print('!! tier pair block not found (start=%d end=%d)' % (START, END))
    raise SystemExit(1)

NEW = u'''            _chkTierPairs = new CheckBox[8];
            // { a, b, row, col } —— 第三项 "0" 表示全场同级
            int[,] tierLayout = {
                { -2, -1, 0, 0 }, { -2, 0, 0, 1 }, { -1, 0, 0, 2 },
                { 0, 0, 1, 1 },
                { -1, 1, 1, 2 },
                { 0, 1, 2, 0 }, { 0, 2, 2, 1 }, { 1, 2, 2, 2 }
            };
            for (int i = 0; i < 8; i++)
            {
                var box = new CheckBox();
                int col = tierLayout[i, 3];
                int row = tierLayout[i, 2];
                box.Location = new Point(16 + col * 236, 166 + row * 26);
                box.Size = new Size(226, 22);
                box.Tag = tierLayout[i, 0].ToString() + ":" + tierLayout[i, 1].ToString();
                box.Text = FormatTierPair(tierLayout[i, 0], tierLayout[i, 1]);
                team.Controls.Add(box);
                _chkTierPairs[i] = box;
            }

'''
c = c[:START] + NEW + c[END:]
io.open(P, 'w', encoding='utf-8').write(c)
print('8 options wired')

# ---------- 2. FormatTierPair ----------
c = io.open(P, encoding='utf-8').read()
OLD_FMT = u'''        string FormatTierPair(int a, int b)
        {
            return _lang.T("teams.pairFormat",
                (a > 0 ? "+" : "") + a,
                (b > 0 ? "+" : "") + b);
        }'''
NEW_FMT = u'''        string FormatTierPair(int a, int b)
        {
            // 同一个数字只显示一个（"0" = 全场同级）
            if (a == b) return (a > 0 ? "+" : "") + a;
            return _lang.T("teams.pairFormat",
                (a > 0 ? "+" : "") + a,
                (b > 0 ? "+" : "") + b);
        }'''
if OLD_FMT in c:
    c = c.replace(OLD_FMT, NEW_FMT)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('FormatTierPair updated')

# ---------- 3. 语言切换表 ----------
c = io.open(P, encoding='utf-8').read()
OLD_R = u'''                int[,] pairs2 = { { -2, -1 }, { -2, 0 }, { -1, 0 }, { -1, 1 }, { 0, 1 }, { 0, 2 }, { 1, 2 } };'''
NEW_R = u'''                int[,] pairs2 = { { -2, -1 }, { -2, 0 }, { -1, 0 }, { 0, 0 }, { -1, 1 }, { 0, 1 }, { 0, 2 }, { 1, 2 } };'''
if OLD_R in c:
    c = c.replace(OLD_R, NEW_R)
    print('relabel table updated')
c = c.replace(u'                    if (_chkTierPairs[i] != null && i < 7)',
              u'                    if (_chkTierPairs[i] != null && i < 8)')
io.open(P, 'w', encoding='utf-8').write(c)
print('done')
