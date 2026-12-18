# -*- coding: utf-8 -*-
"""第 2 行（"0" 和 "-1 和 +1"）居中。

三列布局下，这一行两项要整体右移半列才视觉对称。
在 src 目录里跑。
"""
import io

P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            int[,] tierLayout = {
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
                box.Location = new Point(16 + col * 236, 166 + row * 26);'''

NEW = u'''            int[,] tierLayout = {
                { -2, -1, 0, 0 }, { -2, 0, 0, 1 }, { -1, 0, 0, 2 },
                { 0, 0, 1, 0 },
                { -1, 1, 1, 1 },
                { 0, 1, 2, 0 }, { 0, 2, 2, 1 }, { 1, 2, 2, 2 }
            };
            for (int i = 0; i < 8; i++)
            {
                var box = new CheckBox();
                int col = tierLayout[i, 3];
                int row = tierLayout[i, 2];
                // 第二行只有两项，整体右移半列，和上下两行左右对称
                int xShift = (row == 1) ? 118 : 0;
                box.Location = new Point(16 + col * 236 + xShift, 166 + row * 26);'''

if OLD in c:
    c = c.replace(OLD, NEW)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('second row centered')
else:
    print('!! layout block not matched')
