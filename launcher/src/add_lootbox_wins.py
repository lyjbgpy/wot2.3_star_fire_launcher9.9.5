# -*- coding: utf-8 -*-
"""宝箱页加「打几局获得 1 个宝箱」，对应 LOOTBOX_WINS_PER_BOX，默认 1。

游戏原版是 5 局给一个（lootboxes._winsPerBox 的兜底值），这里开放出来可改。
"""
import io

# ---------- 1. 布局 ----------
P = 'MainForm.Pages.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            AddRawLabel(box, _lang.T("lootbox.itemNote"), 300, 136, width - 320,
                Color.Gray, null);'''
NEW = u'''            AddRawLabel(box, _lang.T("lootbox.itemNote"), 300, 136, width - 320,
                Color.Gray, null);

            // 获得规则：打几局给一个
            AddLabel(box, "lootbox.winsPerBox", 20, 170, 110);
            _numBoxWinsPerBox = AddNum(box, 130, 168, 1, 200, 1, 1, 0, 80);
            AddRawLabel(box, _lang.T("lootbox.winsUnit"), 218, 170, width - 238,
                Color.Gray, null);'''
if OLD in c:
    c = c.replace(OLD, NEW, 1)
    # 卡片加高 168 -> 206
    c = c.replace(u'var box = AddCard(page, "group.lootbox", 0, 222, width, 168);',
                  u'var box = AddCard(page, "group.lootbox", 0, 222, width, 206);')
    # 下面"每局赠送"卡片下移
    c = c.replace(u'var reward = AddCard(page, "group.perBattle", 0, 400, width, 110);',
                  u'var reward = AddCard(page, "group.perBattle", 0, 438, width, 110);')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('layout added')
else:
    print('!! layout anchor not matched')

# ---------- 2. 字段 ----------
P = 'MainForm.Lootbox.cs'
c = io.open(P, encoding='utf-8').read()
if u'_numBoxWinsPerBox' not in c:
    c = c.replace(u'        NumericUpDown _numBoxTankChance, _numBoxBookChance;',
                  u'        NumericUpDown _numBoxTankChance, _numBoxBookChance;\n'
                  u'        NumericUpDown _numBoxWinsPerBox;')
    io.open(P, 'w', encoding='utf-8').write(c)
    print('field added')

# ---------- 3. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'lootbox.winsPerBox' not in t:
    anchor = u'            { "lootbox.itemNote",'
    extra = (u'            { "lootbox.winsPerBox",      new[] { "获得规则", "Earn rate" } },\n'
             u'            { "lootbox.winsUnit",        new[] { "局胜利给 1 个宝箱", '
             u'"victories per crate" } },\n')
    t = t.replace(anchor, extra + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')

# ---------- 4. 读写 ----------
P = 'MainForm.Lootbox.cs'
c = io.open(P, encoding='utf-8').read()

# 读
if u'LOOTBOX_WINS_PER_BOX' not in c:
    OLD_READ = u'''            if (_numBoxTankChance != null)
                SetNum(_numBoxTankChance, _config.GetNumber("LOOTBOX_TANK_CHANCE", 0.12) * 100.0);'''
    NEW_READ = u'''            if (_numBoxTankChance != null)
                SetNum(_numBoxTankChance, _config.GetNumber("LOOTBOX_TANK_CHANCE", 0.12) * 100.0);
            if (_numBoxWinsPerBox != null)
                SetNum(_numBoxWinsPerBox, _config.GetNumber("LOOTBOX_WINS_PER_BOX", 1));'''
    if OLD_READ in c:
        c = c.replace(OLD_READ, NEW_READ)
        print('read wired')
    else:
        print('!! read anchor not matched')

    # 写
    OLD_WRITE = u'''            _config.Set("LOOTBOX_TANK_CHANCE", new JsonNumber(tankChance, true));'''
    NEW_WRITE = u'''            _config.Set("LOOTBOX_TANK_CHANCE", new JsonNumber(tankChance, true));
            if (_numBoxWinsPerBox != null)
                _config.Set("LOOTBOX_WINS_PER_BOX", new JsonNumber((double)(int)_numBoxWinsPerBox.Value, false));'''
    if OLD_WRITE in c:
        c = c.replace(OLD_WRITE, NEW_WRITE)
        print('write wired')
    else:
        print('!! write anchor not matched')

io.open(P, 'w', encoding='utf-8').write(c)

# ---------- 5. 恢复默认 ----------
P = 'MainForm.Defaults.cs'
c = io.open(P, encoding='utf-8').read()
if u'_numBoxWinsPerBox' not in c:
    OLD_DEF = u'''                if (_numBoxTankChance != null) SetNum(_numBoxTankChance, 12);'''
    NEW_DEF = u'''                if (_numBoxTankChance != null) SetNum(_numBoxTankChance, 12);
                if (_numBoxWinsPerBox != null) SetNum(_numBoxWinsPerBox, 1);'''
    if OLD_DEF in c:
        c = c.replace(OLD_DEF, NEW_DEF)
        io.open(P, 'w', encoding='utf-8').write(c)
        print('reset wired')
    else:
        print('!! reset anchor not matched')
