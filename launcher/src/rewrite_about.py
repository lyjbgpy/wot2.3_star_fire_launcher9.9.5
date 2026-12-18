# -*- coding: utf-8 -*-
"""重写「说明」页的长文本（中英各一份）。"""
import io

P = r'Lang.cs'
c = io.open(P, encoding='utf-8').read()

CN = (
    u"这个启动器是给坦克世界 2.3.1.2 离线版用的。它不联网、不碰服务器，"
    u"只做两件事：把 mod 文件铺进游戏目录，以及改离线存档里的数值。\n"
    u"\n"
    u"【它怎么工作】\n"
    u"所有改动都写进 res_mods\\2.3.1.2\\scripts\\client\\gui\\mods\\offhangar2\\config.json，"
    u"游戏启动时由 mod 读这个文件。启动器本身不修改游戏二进制，也不 hook 进程，"
    u"所以你随时可以关掉它、删掉它，游戏不受影响。\n"
    u"\n"
    u"【存档是怎么改的】\n"
    u"account.dat 是 Python pickle，外部重写极易把存档写坏。所以这里不做那种事："
    u"启动器把新数值写进 oh2_player_data_override.json，"
    u"游戏启动时由 mod 读出来、写进 account、再让游戏自己保存，然后把临时文件删掉。\n"
    u"\n"
    u"【进游戏前先看一眼】\n"
    u"主界面会检查两件事：游戏目录选对没有、res_mods 里的文件齐不齐。"
    u"显示「已部署：gui / scripts 齐全」就说明可以玩了。\n"
    u"如果显示缺失，点一下那行提示，启动器会自动把文件补过去。\n"
    u"\n"
    u"【战斗里改数据】\n"
    u"不用关游戏。切出来改完，点「应用修改」，再点「应用到下一局」，"
    u"下一场就用新数值。已经进场的那一局不受影响。\n"
    u"\n"
    u"【哪些是可以随便改的】\n"
    u"队伍人数、bot 属性、玩家倍率、地图、倒计时这些，改坏了重启启动器、"
    u"点「恢复默认」就回来了。不会留下垃圾。\n"
    u"但改存档数值的时候悠着点——虽然走的是游戏自己的保存路径，"
    u"给个离谱的数字（比如几千亿银币）还是可能让游戏在加载存档时卡住。\n"
    u"\n"
    u"【备份】\n"
    u"「存档管理」页可以备份和还原当前存档。改数值之前建议先存一份。\n"
    u"\n"
    u"【这些功能不做】\n"
    u"不联机、不装反作弊绕过、不碰真实账号。这是单机版，别拿它去碰线上。\n"
)

EN = (
    u"Built for World of Tanks 2.3.1.2 offline. It never goes online - it only "
    u"copies mod files into the game folder and edits values in the offline save.\n"
    u"\n"
    u"[How it works]\n"
    u"Everything you change here lands in res_mods\\2.3.1.2\\scripts\\client\\gui\\mods\\offhangar2\\config.json "
    u"and gets read by the mod at game startup. The launcher never patches the game binary "
    u"or hooks the process, so you can delete it any time without breaking anything.\n"
    u"\n"
    u"[How the save is edited]\n"
    u"account.dat is a Python pickle and rewriting it from outside is how saves get corrupted. "
    u"So it is not touched: the launcher stages values in oh2_player_data_override.json, "
    u"and the mod applies them through the game's own save path on next launch.\n"
    u"\n"
    u"[Before you play]\n"
    u"The main page checks two things: is the game folder right, are the res_mods files complete? "
    u"\"Deployed: gui / scripts present\" means you are good to go. "
    u"If something is missing, click that line to repair.\n"
    u"\n"
    u"[Editing mid-session]\n"
    u"No need to close the game. Alt-tab, change what you want, hit Apply changes, "
    u"then Apply to next battle. The battle already in progress keeps its old values.\n"
    u"\n"
    u"[What is safe to change]\n"
    u"Team sizes, bot stats, player multipliers, map, countdown - break them and "
    u"Restore defaults brings everything back. Nothing is left behind. "
    u"Be more careful with save values: even though they go through the game's own "
    u"save path, absurd numbers can still make loading stall.\n"
    u"\n"
    u"[Backups]\n"
    u"The Saves page can back up and restore the current save. Do that before editing numbers.\n"
    u"\n"
    u"[What this does not do]\n"
    u"No online play, no anti-cheat bypass, no touching real accounts. "
    u"This is a single-player tool - keep it that way.\n"
)


def esc(s):
    return s.replace('\\', '\\\\').replace('"', '\\"').replace('\n', '\\n')


OLD_START = u'{ "about.highlights",'
idx = c.find(OLD_START)
if idx < 0:
    print('!! about.highlights not found')
    raise SystemExit(1)

# 找到这一行的结尾 "} },"
end = c.find(u'} },', idx)
if end < 0:
    print('!! line end not found')
    raise SystemExit(1)

new_line = (u'{ "about.highlights",     new[] { "' + esc(CN) + u'", "' + esc(EN) + u'" } },')
c = c[:idx] + new_line + c[end + len(u'} },'):]
io.open(P, 'w', encoding='utf-8').write(c)
print('about rewritten')
