════════════════════════════════════════════════════════════════════
  2.3 星火启动器 9.0 版 —— 源代码
  作者：北庭大侠
  日期：2026 年 10 月 28 日
════════════════════════════════════════════════════════════════════

WOT 2.3.1.2 离线版（OFFHANGAR2 8.5.1）的整合配置工具。

本压缩包只含源码，不含 payload（游戏文件）和 mod 仓库。


────────────────────────────────────────────────────────────────────
 一、目录结构
────────────────────────────────────────────────────────────────────

  launcher/                 启动器（C#，.NET Framework 4.x）
    src/                    源码，20 个 .cs + app.ico
      MainForm.cs                 主窗口、底栏、启动游戏
      MainForm.Pages.cs           所有页面的布局
      MainForm.Save.cs            配置读写
      MainForm.Defaults.cs        各页"恢复默认"
      MainForm.History.cs         战斗记录页 + 定时刷新
      MainForm.NextBattle.cs      下一局热重载（4.0 重点）
      MainForm.PlayerData.cs      玩家数据导出/显示
      MainForm.ModRepo.cs         mod 仓库
      MainForm.Lootbox.cs         宝箱
      MainForm.Backups.cs         存档备份
      MainForm.DeployAll.cs       一键部署
      AutoScale.cs                页面缩放器（4.0 已停用，代码保留）
      ConfigFile.cs               配置文件读写
      Deployer.cs                 部署逻辑
      GameLocator.cs              游戏目录探测
      Json.cs                     手写 JSON 解析
      Lang.cs                     中英文案
      Program.cs                  入口
    build.bat               编译脚本

  fixmod/                   游戏内 mod（Python 2.7）
    mod_zzzzzzzz_oh2_aifix.py     bot 卡死救援 / 瞬移
    mod_aifix_stats.py            属性、钱包、难度、配比、战斗记录、
                                  结算系数、F9、下一局热重载
    mod_aifix_route.py            路线重分配

  README.txt                本文件


────────────────────────────────────────────────────────────────────
 二、编译启动器
────────────────────────────────────────────────────────────────────

  双击 launcher/build.bat，或者：

      cd launcher
      cmd /c build.bat

  输出 OH2Launcher.exe。

  编译器用 Windows 自带的 .NET Framework 4.x（csc.exe），不需要 VS。
  只支持 C# 5 语法：不能用 $"..."、out _、表达式体成员等新特性。

  系统要求：.NET Framework 4.8（Win10 1903 以后自带）。


────────────────────────────────────────────────────────────────────
 三、编译游戏内 mod
────────────────────────────────────────────────────────────────────

  游戏只吃 Python 2.7 的字节码（magic 03F30D0A），不能用 Python 3。

      cd fixmod
      python27.exe -c "import py_compile; py_compile.compile(r'mod_aifix_stats.py', cfile=r'mod_aifix_stats.pyc', doraise=True)"

  三个文件都要编。本包不含 .pyc，需要你自己编译一次。


────────────────────────────────────────────────────────────────────
 四、部署位置
────────────────────────────────────────────────────────────────────

  编译好的 .pyc 放到游戏目录：

      <游戏>\res_mods\2.3.1.2\scripts\client\gui\mods\
          mod_zzzzzzzz_oh2_aifix.pyc

      <游戏>\res_mods\2.3.1.2\scripts\client\gui\mods\offhangar2\
          aifix_stats.pyc
          aifix_route.pyc

  用启动器分发的话还要同步到：

      launcher/payload/res_mods/2.3.1.2/scripts/client/gui/mods/...

  （payload 目录不在本包内，从发布版里拷。）


────────────────────────────────────────────────────────────────────
 五、4.0 新增的核心功能
────────────────────────────────────────────────────────────────────

  【下一局热重载】
    启动器底栏「应用到下一局」写 <游戏目录>\oh2_next_battle.json；
    mod 在 battle.enter 之前读它、盖到 config 上、删掉文件。
    所以游戏开着也能改设置，不用重启。

    关键点：OH2 的 config._get() 读的是 _JSON_OVERRIDES 字典，
    不是模块属性。所以既要改字典，也要 setattr 模块（见 _mergeIntoConfig）。

  【地图选择】
    mod 启动时把可用地图导出成 oh2_maps.json（带中文名），
    启动器读它填下拉框。中文名来自汉化补丁的 arenas.mo，
    映射表在 mod_aifix_stats.py 的 _MAP_CN。
    生效方式：battle.enter 的第一个参数被强制替换成目标地图
    （调用方 platoon_bots 本来会传自己的地图，不能只判断参数为空）。

  【F9 一键杀敌】
    战斗中按 F9，敌方全部判死，并算作玩家的伤害/击杀
    （onHealthChanged 的 attacker 传玩家车 ID，结算前再合并进 playerStats）。
    主界面有开关，默认开。

  【结算收益系数】
    每点伤害 / 每个击杀 给多少银币、多少经验，四个值都能改。
    实现方式是重写 results._economy，保留胜利加成和金币车加成。

  【队伍类别随机】
    勾选后该队配比写成空字符串，走原版随机组车。

  【地图随机】
    勾选后不写 BATTLE_MAP，游戏按自己的规则挑图。


────────────────────────────────────────────────────────────────────
 六、几个容易踩的坑
────────────────────────────────────────────────────────────────────

  1. WG 的 mod 加载只认 init()
     只有 install() 的 mod 永远不会跑。

  2. wrapper 必须用 *args, **kwargs 透传
     写死参数会 TypeError，然后整场战斗白屏。

  3. _patch 只在原描述符是 staticmethod 时才用 staticmethod 包

  4. account.bonds 不存在，债券是 account.crystal

  5. account.dat 是 pickle，引用了游戏模块，外部工具解不开
     只能让游戏自己导出 JSON 给启动器读。

  6. 按键入口是 Avatar.PlayerAvatar.handleKey(isDown, key, mods)
     不是 onKeyDown —— 挂错了 _patch 会静默失败（返回 False）。

  7. Python 2 打不开中文路径
     io.open(r'I:\...中文...') 会 IOError，先把文件拷到 ASCII 路径。

  8. PowerShell 变量名大小写不敏感
     $B 和 $b 是同一个变量，别同时用。

  9. 页面缩放器（PageScaler）在切页时容易算错基准尺寸
     4.0 已经停用，所有页面改成滚动。


────────────────────────────────────────────────────────────────────
 七、主要配置项
────────────────────────────────────────────────────────────────────

  AI_FIX_ENABLED                  总开关
  AI_FIX_PLAYER_DAMAGE_MULT       玩家伤害倍率
  AI_FIX_PLAYER_RELOAD_MULT       玩家装填倍率（越小越快）
  AI_FIX_BOT_<CLASS>_<STAT>_PCT   各类别 bot 属性百分比
  AI_FIX_BOT_DIFFICULTY           bot 难度 0简单/1普通/2困难/3地狱
  AI_FIX_TIER_PAIRS               分房等级组合，如 "-2:-1,0:1"
  AI_FIX_DEFEND_BASE              基地被占时全员回防
  AI_FIX_KILL_ALL_ENABLED         F9 一键杀敌开关
  AI_FIX_CREDITS_PER_DAMAGE       每点伤害给多少银币
  AI_FIX_XP_PER_DAMAGE            每点伤害给多少经验
  AI_FIX_CREDITS_PER_KILL         每个击杀给多少银币
  AI_FIX_XP_PER_KILL              每个击杀给多少经验
  BOTS_TEAM1_COUNT / TEAM2_COUNT  两队 bot 数量
  BOTS_TEAM1_COMPOSITION          配比，如 "0,0,0,4,1"，空=随机
  BATTLE_MAP                      默认地图（几何名，如 01_karelia）
  CLAN_TAG                        名字后面的军团标签


────────────────────────────────────────────────────────────────────
 八、快捷键
────────────────────────────────────────────────────────────────────

  F9      战斗中一键让所有敌方车辆死亡（算玩家击杀，慎用）


────────────────────────────────────────────────────────────────────
 九、已知限制
────────────────────────────────────────────────────────────────────

  · bot 发言做不了（引擎层）
  · 强制完成个人任务做不了（任务系统结构复杂）
  · 宝箱数量无法写回
  · 翻车后 15 秒自动恢复的时间改不了（C# 客户端逻辑）
  · 物理相关的（极速、马力）无效，改的是 Python 层数值
  · 游戏内弹窗做不了（要 Scaleform + Flash 工具链，风险太高）

════════════════════════════════════════════════════════════════════
