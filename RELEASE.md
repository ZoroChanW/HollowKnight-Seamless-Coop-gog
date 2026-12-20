# Hollow Knight Seamless Co-op — Public Beta 0.5.0-rc.25

**[Install or update · 安装或更新](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.25/SeamlessCoop-Setup-0.5.0-rc.25.zip)** · [SHA-256](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.25/SHA256SUMS-0.5.0-rc.25.txt) · [English guide](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/blob/v0.5.0-rc.25/README.md) · [中文指南](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/blob/v0.5.0-rc.25/README.zh-CN.md)

**NOON · Windows x64 · Steam 1.5.12620 · 20 December 2026 · Pre-release**

**Already on rc.24?** Download the full Setup ZIP above once to get the in-game updater. Close the game, wait for Steam Cloud, then extract the entire ZIP outside the game folder. Run the new `Setup.exe` and choose **Update** for your existing game folder to keep playing your existing saves. New players choose **Install**. Everyone should use rc.25.

**从 rc.24 升级时，请下载上方完整安装包。** 这次升级会加上游戏内更新功能。关闭游戏，等 Steam 云同步完成，将整个压缩包解压到游戏目录以外。运行新版 `Setup.exe`，选中原游戏目录，点击“更新”即可沿用原存档。首次安装选“安装”。请全员升级到 rc.25。

## What's new · 本次更新

| English | 简体中文 |
| --- | --- |
| **Regroup.** The host can enable **Teammate teleport** per campaign. It starts off. Use **Pause → Teammates → Warp** to reach a teammate, even in an unvisited room. Both Knights must be safe, grounded and out of combat in supported rooms. | **传送到队友身边**默认关闭，由房主按战役开启。在“暂停 → 队友”里选“传送”，可以前往未到访过的房间。仅限支持的普通房间，双方都需脱离战斗并站在安全地面上。 |
| **Find your Knight.** Turn on **Mark my Knight** for a private gold arrow. Signals from other rooms now show direction when possible, even without a map or Compass. | **找准位置。** 在个人设置中开启“标出自己的骑士”，头顶会出现仅自己可见的金色小箭头。即使没有地图或指南针，也能看到来自其他房间的信号方向，前提是能确定房间方位。 |
| **Find your Shade.** In the same room, a marker identifies your Shade if it is offscreen or other Shades are nearby. Fixed a case where the music lingered after a teammate recovered the last nearby Shade. | **找回暗影。** 与自己的暗影同处一室时，如果它在屏幕外或房内有多只暗影，就会出现标记。修复了队友代收附近最后一只暗影后音乐可能持续播放的问题。 |
| **Spectate.** The camera and lighting follow the surviving Knight more closely after you fall. Cross-room views show more scenery. Some effects and layers can still differ. | **观战。** 阵亡后，镜头和照明会更贴近存活队友的视角。跨房观战能看到更多景物，部分特效和图层仍有差异。 |

## Future updates · 后续更新

Once the title screen is idle, the mod checks GitHub's public Releases API for stable and test releases by default. In **Mod updates** settings, turn off **Check at startup** to disable automatic checks or **Test releases** for stable releases only. **Download update** and **Quit and install** require separate confirmations. The updater checks the Ed25519-signed manifest and downloads only changed mod files, verifying each file's SHA-256. It uses GitHub only and sends no credentials or player data.

标题画面空闲后，模组默认通过 GitHub 公开的 Releases API 检查正式版和测试版。可在“模组更新”设置中关闭“启动时检查更新”，或关闭“接收测试版”只看正式版。“下载更新”和“退出并安装”需要分别确认。更新器会验证清单的 Ed25519 签名，只下载有变化的模组文件并逐个核对 SHA-256。更新只通过 GitHub 获取，不会上传凭据或玩家资料。

## Before you play · 游玩前须知

- Each player should back up `%LOCALAPPDATA%\SeamlessCoopSteam\Profile` with the game closed. Steam Cloud does not back up co-op saves.<br>
  请每位玩家在游戏关闭后备份上述档案目录。Steam 云不会备份联机存档。
- Gameplay checks used two local clients under controlled conditions. Real Steam play on rc.25 remains unverified. [Report a problem](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new) with the room, roles, versions and steps. Keep raw logs, saves and game codes private.<br>
  本轮玩法在本地双端受控环境中测试，rc.25 尚未经过真实 Steam 联机验证。[反馈问题](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new)时请附房间、房主或客机、版本和复现步骤，勿公开原始日志、存档或房间码。
- [Manual ZIP · 手动安装包](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.25/SeamlessCoop-Manual-0.5.0-rc.25.zip) is an alternative for a new installation. Run `Platform\Setup.exe` first. Files starting with `Update-` are for the in-game updater only.<br>
  手动安装请先运行 `Platform\Setup.exe`，与完整安装包二选一。`Update-` 开头的文件只供游戏内更新器使用。

---

**Help NOON heal up · 帮助NOON回回血**：[Patreon](https://www.patreon.com/cw/NOONZ666/membership) · [爱发电](https://ifdian.net/a/NOONZ666)

Support is optional. All releases are free for everyone. · 赞助自愿，所有版本同步免费开放。
