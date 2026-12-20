# [⬇ 下载完整安装包 · Download Setup for Windows x64](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.27/SeamlessCoop-Setup-0.5.0-rc.27.zip)

**公测版 0.5.0-rc.27 · Steam · 2–6 players**

**GitHub 版 rc.26 玩家**　在标题画面进入“无缝联机 → 模组更新”，确认下载，再选择退出并安装。无需读档。请全员更新到 rc.27。<br>
**On GitHub rc.26?** Open **Seamless Co-op → Mod updates** on the title screen. Download the update, then confirm **Quit and install**. Everyone needs rc.27.

**首次安装、rc.24、安装冲突或无法在线更新**　关闭游戏，完整解压上方安装包，运行 `Setup.exe`，选择原游戏目录安装或更新，再从 Steam 启动。<br>
**New install, rc.24, a conflict or no online update?** Close the game, extract the full ZIP and run `Setup.exe`. Install or update in your game folder, then launch through Steam.

[中文指南](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/blob/main/README.zh-CN.md) · [English guide](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop#readme) · [SHA-256](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.27/SHA256SUMS-0.5.0-rc.27.txt)

**NOON · Steam 1.5.12620 · Pre-release**

游戏内更新包含单人存档和联机功能。需要新版 `Setup.exe` 或 `Diagnostics.exe` 时，请下载完整包。<br>
The in-game update includes solo save access and co-op features. Download the full ZIP for the new standalone installer and diagnostics.

## What's new · 本次更新

- 从“开始游戏”读写原版存档。有旧版单人档时，可单独选择，同号槽位各自保留。<br>
  Use **Start Game** to read and save original slots. Earlier solo saves remain selectable separately, even with matching slot numbers.
- 联机战役保持独立。在联机空槽选“从原版存档复制”，原档和备份不变。<br>
  Co-op campaigns stay separate. Choose **Copy a vanilla save** in an empty co-op slot to leave the original and backups untouched.
- 在“个人设置”中拖动滑条，调节队友透明度（0%～80%，默认 0%）。只影响自己的画面，名字和技能特效保持原样。<br>
  Use the **Teammate transparency** slider in **Personal settings** (0–80%, default 0%). Only your view changes. Names and skill effects stay visible.
- 安装程序复用匹配的依赖。需要替换 Mono.Cecil.dll 等文件时，确认后先备份，卸载时恢复。<br>
  Setup reuses matching dependencies. It asks before backing up and replacing files such as Mono.Cecil.dll and restores them on uninstall.
- 诊断报告分连接显示 Steam 传输质量，避免误读为丢包率。网络连接方式不变。<br>
  Reports show Steam delivery quality per connection and distinguish it from packet loss. Connection routing is unchanged.

## Future updates · 后续更新

Once the title screen is idle, the mod checks GitHub's public Releases API for stable and test releases by default. In **Mod updates** settings, turn off **Check at startup** to disable automatic checks or **Test releases** for stable releases only. **Download update** and **Quit and install** require separate confirmations. The updater checks the Ed25519-signed manifest and downloads only changed mod files, verifying each file's SHA-256. It uses GitHub only and sends no credentials or player data.

标题画面空闲后，模组默认通过 GitHub 公开的 Releases API 检查正式版和测试版。可在“模组更新”设置中关闭“启动时检查更新”，或关闭“接收测试版”只看正式版。“下载更新”和“退出并安装”需要分别确认。更新器会验证清单的 Ed25519 签名，只下载有变化的模组文件并逐个核对 SHA-256。更新只通过 GitHub 获取，不会上传凭据或玩家资料。

## Before you play · 游玩前须知

- Each player should back up `%LOCALAPPDATA%\SeamlessCoopSteam\Profile` with the game closed. Steam Cloud does not back up co-op saves.<br>
  请每位玩家在游戏关闭后备份上述档案目录。Steam 云不会备份联机存档。
- Single-player and co-op save switching was tested with two isolated clients. Live Steam play on rc.27 remains unverified. [Report a problem](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new) with the room, roles, versions and steps. Keep raw logs, saves and game codes private.<br>
  单人和联机存档切换已在本地双端受控环境中测试，rc.27 的真实 Steam 联机仍待验证。[反馈问题](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new)时请附房间、房主或客机、版本和复现步骤，勿公开原始日志、存档或房间码。
- [Manual ZIP · 手动安装包](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.27/SeamlessCoop-Manual-0.5.0-rc.27.zip) is an alternative for a new installation. Run `Platform\Setup.exe` first. Files starting with `Update-` are for the in-game updater only.<br>
  手动安装请先运行 `Platform\Setup.exe`，与完整安装包二选一。`Update-` 开头的文件只供游戏内更新器使用。

---

**Help NOON heal up · 帮助NOON回回血**：[Patreon](https://www.patreon.com/cw/NOONZ666/membership) · [爱发电](https://ifdian.net/a/NOONZ666)

Support is optional. All releases are free for everyone. · 赞助自愿，所有版本同步免费开放。
