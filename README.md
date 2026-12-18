# WoT 2.3 星火启动器 9.9.5 版 · 源码

基于国外 OH2 11.4 补丁（World of Tanks 2.3.1.2 单机版）的星火启动器源码。

> 本启动器完全免费。如果你是花钱购买的，那么你已被骗。

## 仓库内容

| 目录 | 说明 |
| --- | --- |
| `launcher/src/` | C# 启动器源码（WinForms） |
| `launcher/build.bat` | 启动器编译脚本 |
| `launcher/lang/` | 多语言文本 |
| `fixmod/` | Python mod 脚本（客户端侧） |

## 获取成品

编译好的成品（启动器 exe、mod、游戏资源，约 361 MB）请到本仓库的
[Releases](https://github.com/lyjbgpy/wot2.3_star_fire_launcher9.9.5/releases)
页面下载 `Wot2.3_星火启动器9.9.5_成品.zip`。

成品未放进 Git 仓库，因为其中绝大部分是游戏贴图和二进制资源，不适合用 Git 管理。

## 运行前提

- 客户端：World of Tanks 2.3.1.2（欧服版本本体）
- 单机补丁：OH2 11.4
- 启动器：.NET Framework（Windows x64）

## 来源与声明

- 底层单机补丁 OH2 11.4 来自国外社区项目，版权归原作者所有。
- `tools/vgmstream` 为第三方 GPL 工具，版权归其作者所有。
- 游戏资源（贴图、GUI、音频等）版权归 Wargaming 所有。
- 本项目为非官方玩家项目，与游戏发行方无隶属关系，仅供单机离线学习交流，请勿用于商业用途。
- 不联机、不绕过反作弊、不碰真实账号。
