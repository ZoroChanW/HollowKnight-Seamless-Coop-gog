# [⬇ 下载完整安装包 · Download Setup for Windows x64](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.26/SeamlessCoop-Setup-0.5.0-rc.26.zip)

**公测版 0.5.0-rc.26 · Steam · 2–6 players**

**rc.25 玩家**　在标题画面进入“无缝联机 → 模组更新”，确认下载，再选择退出并安装。无需读档。请全员更新到 rc.26。<br>
**On rc.25?** Open **Seamless Co-op → Mod updates** on the title screen. Download the update, then confirm **Quit and install**. Everyone needs rc.26.

**首次安装、rc.24 或无法在线更新**　关闭游戏，完整解压上方安装包，运行 `Setup.exe`，选择原游戏目录安装或更新，再从 Steam 启动。<br>
**New install, rc.24 or no online update?** Close the game, extract the full ZIP and run `Setup.exe`. Install or update in your game folder, then launch through Steam.

[中文指南](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/blob/main/README.zh-CN.md) · [English guide](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop#readme) · [SHA-256](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.26/SHA256SUMS-0.5.0-rc.26.txt)

**NOON · Steam 1.5.12620 · 20 December 2026 · Pre-release**

## What's new · 本次更新

- 修复跨房传送后可能黑屏或继续横移的问题。传送时重新检查双方当前状态，减少脱战后的误拦截。已坐下的玩家请先起身。<br>
  Fixed a black screen and sideways drift after travelling to a teammate in another room. Travel now checks both Knights' current state, including whether they have finished fighting. Stand up before travelling.
- 缓解 Steam 连续收包不畅时队友和敌人的跳动，改善跨房观战的镜头跟随与人物移动。<br>
  Smoothed teammate and enemy movement during repeated gaps in Steam updates. Cross-room spectating now follows movement more smoothly.
- 房主可在“开房选项”调整每多一人的首领血量增幅，范围 35%–150%，默认 100%。调整时保留剩余血量比例，原生击数和连击硬直阈值同步缩放。<br>
  Hosts can set extra Boss HP per additional player from 35% to 150% in Hosting options. The default is 100%. Changing it preserves the remaining health fraction. Native hit and combo stagger thresholds follow the same scaling.
- 标题画面和联机菜单会醒目标出可用更新。联机前请全员更新到同一版本。<br>
  Available updates are easier to spot on the title screen and in the co-op menu. Everyone in a session needs the same build.

## Future updates · 后续更新

Once the title screen is idle, the mod checks GitHub's public Releases API for stable and test releases by default. In **Mod updates** settings, turn off **Check at startup** to disable automatic checks or **Test releases** for stable releases only. **Download update** and **Quit and install** require separate confirmations. The updater checks the Ed25519-signed manifest and downloads only changed mod files, verifying each file's SHA-256. It uses GitHub only and sends no credentials or player data.

标题画面空闲后，模组默认通过 GitHub 公开的 Releases API 检查正式版和测试版。可在“模组更新”设置中关闭“启动时检查更新”，或关闭“接收测试版”只看正式版。“下载更新”和“退出并安装”需要分别确认。更新器会验证清单的 Ed25519 签名，只下载有变化的模组文件并逐个核对 SHA-256。更新只通过 GitHub 获取，不会上传凭据或玩家资料。

## Before you play · 游玩前须知

- Each player should back up `%LOCALAPPDATA%\SeamlessCoopSteam\Profile` with the game closed. Steam Cloud does not back up co-op saves.<br>
  请每位玩家在游戏关闭后备份上述档案目录。Steam 云不会备份联机存档。
- Gameplay checks used two local clients under controlled conditions. Real Steam play on rc.26 remains unverified. [Report a problem](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new) with the room, roles, versions and steps. Keep raw logs, saves and game codes private.<br>
  本轮玩法在本地双端受控环境中测试，rc.26 尚未经过真实 Steam 联机验证。[反馈问题](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new)时请附房间、房主或客机、版本和复现步骤，勿公开原始日志、存档或房间码。
- [Manual ZIP · 手动安装包](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.26/SeamlessCoop-Manual-0.5.0-rc.26.zip) is an alternative for a new installation. Run `Platform\Setup.exe` first. Files starting with `Update-` are for the in-game updater only.<br>
  手动安装请先运行 `Platform\Setup.exe`，与完整安装包二选一。`Update-` 开头的文件只供游戏内更新器使用。

---

**Help NOON heal up · 帮助NOON回回血**：[Patreon](https://www.patreon.com/cw/NOONZ666/membership) · [爱发电](https://ifdian.net/a/NOONZ666)

Support is optional. All releases are free for everyone. · 赞助自愿，所有版本同步免费开放。
