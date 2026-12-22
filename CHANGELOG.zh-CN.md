# 版本记录

[English](CHANGELOG.md) · [下载各版本](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases)

这里记录公开发布的 Windows 版本。组队时请全员使用同一版本。日期按 UTC 记录。

## [v0.5.0-rc.30](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.30) · 2026-12-22 · 公开测试版

请先各自备份联机档案，全员升级。GitHub 版 rc.29 可在标题画面更新。

- 修复客机恢复收包后仍可能被误判为超时并断开连接的问题。

## [v0.5.0-rc.29](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.29) · 2026-12-22 · 公开测试版

请先各自备份联机档案，全员升级。GitHub 版 rc.28 可在标题画面更新。

- 深巢的尸蛛可由任一玩家靠近唤醒。苏醒后，其他队友也能打中它，触碰时会正常受伤。
- 修复部分敌人忽略近处队友、房主阵亡后不再追击存活玩家的问题。
- 修复假骑士倒地时有人离场，场中留下空气墙的问题。破墙离开再返回的队友也能在胜利后正常通过闸门。

## [v0.5.0-rc.28](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.28) · 2026-12-21 · 公开测试版

请先备份联机档案，全员升级。GitHub 版 rc.27 可在标题画面更新。使用过 rc.28 私测版的玩家，请下载完整包并运行 `Setup.exe` 更新。

- 可以与队友一起挑战神居的诸神堂和万神殿，也可以分组挑战。中途加入万神殿会沿用本次束缚，诸神堂奖章按个人记录。
- 队友受伤时，Boss 继续行动。受伤玩家仍有受击动作和击退。修复房主阵亡后部分敌人停止索敌，以及苍绿之径食人花漏判队友的问题。
- 战斗中重连会检查当前挑战和生死状态。修复神居进场遇到团灭时卡住，以及回场后需要重开雕像菜单的问题。
- 进入梦魇之王战斗、放逐格林剧团、向寻神者献花前，需要所有在线玩家同意。
- 首次联机前保存角色身份，降低客机闪退后被当成新角色的风险。已经丢失的身份无法自动找回。
- 修复乌恩之形变身后队友贴图错乱、追平满级骨钉后钉子匠对话卡住，以及旧按键占用导致改键无响应的问题。
- 改善网络乱序或丢包时的消息处理，减少异常断线。

## [v0.5.0-rc.27](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.27) · 2026-12-20 · 公开测试版

- 从“开始游戏”读写原版存档。有旧版单人档时，可单独选择，同号槽位各自保留。
- 联机战役保持独立。在联机空槽选“从原版存档复制”，原档和备份不变。
- 在“个人设置”中拖动滑条，调节队友透明度（0%～80%，默认 0%）。只影响自己的画面，名字和技能特效保持原样。
- 安装程序复用匹配的依赖。需要替换 Mono.Cecil.dll 等文件时，确认后先备份，卸载时恢复。
- 诊断报告分连接显示 Steam 传输质量，避免误读为丢包率。网络连接方式不变。

GitHub 版 rc.26 可在标题画面更新。若需新版安装或诊断工具，请下载完整安装包。

## [v0.5.0-rc.26](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.26) · 2026-12-20 · 公开测试版

- 修复跨房传送后可能黑屏或继续横移的问题。传送时重新检查双方当前状态，减少脱战后的误拦截。已坐下的玩家请先起身。
- 缓解 Steam 连续收包不畅时队友和敌人的跳动，改善跨房观战的镜头跟随与人物移动。
- 房主可在“开房选项”调整每多一人的首领血量增幅，范围 35%–150%，默认 100%。调整时保留剩余血量比例，原生击数和连击硬直阈值同步缩放。
- 标题画面和联机菜单会醒目标出可用更新。联机前请全员更新到同一版本。

## [v0.5.0-rc.25](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.25) · 2026-12-20 · 公开测试版

**从 rc.24 升级**时，请先关闭游戏，单独备份联机档案。下载并解压[完整安装包](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.25/SeamlessCoop-Setup-0.5.0-rc.25.zip)，运行一次 `Setup.exe`，选中原安装目录后点击「更新」。

- 标题画面可以检查 GitHub 上的公测版和正式版。可选择只接收正式版，也可关闭检查。下载和安装分别征得确认，更新器验证签名清单后只下载有变化的库文件。
- 房主可以为当前战役开启队友传送，默认关闭。双方都处于安全状态时，可以前往队友所在的未探索房间。
- 可用仅自己可见的金色箭头标记自己的骑士。收到异房信号时，只要能确定方位，就算没有地图或指南针也能看到方向。
- 同房时可用标记寻找自己的暗影。修复了队友代收附近最后一只暗影后，暗影音乐仍可能持续播放的问题。
- 阵亡观战时，镜头和照明更贴近存活队友。跨房观战能看到更多景物，部分特效和图层仍有差异。

[比较 rc.24 和 rc.25 的源码](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/compare/v0.5.0-rc.24...v0.5.0-rc.25)

## [v0.5.0-rc.24](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.24) · 2026-12-17 · 首次公测

- 最多六名骑士通过 Steam 私人邀请或直连加入战役。
- 房主保管战役，各自保留装备、探索和个人进度。
- 支持共同战斗、部分房间观战、地图协作、四种动态信号，以及可选的友方击退和切磋。
- 支持游戏内 11 种语言，提供离线安装和本地诊断。此版没有在线更新器。
