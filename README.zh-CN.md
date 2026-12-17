# 空洞骑士无缝联机

[English](README.md) · [公测版 0.5.0-rc.24](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.24) · [反馈问题](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new)

**NOON** 制作的《空洞骑士》非官方联机模组。最多六名骑士可以一起推进战役，也可以分头探索、相约打 Boss。房主保存共同世界，每位玩家在该战役中保留自己的角色、装备和吉欧。

**适用环境为 64 位 Windows、Steam 原版 1.5.12620 和 .NET Framework 4.7.2 或更高版本。** 每人都要有自己的游戏并安装同一版模组。公测期间建议每人定期备份。

## 安装

1. [下载安装包](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.24/SeamlessCoop-Setup-0.5.0-rc.24.zip)，可对照 [SHA-256 清单](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.24/SHA256SUMS-0.5.0-rc.24.txt) 核验。普通玩家选 Setup，GitHub 的 Source code 供开发者使用。
2. 关闭游戏和模组管理器，等 Steam 云同步完成。遇到云冲突请先保留两份数据并解决冲突。
3. 将整个压缩包解压到游戏目录以外，打开 `Setup.exe`，核对目录，点击**安装**。首次建立本机场景索引可能要几分钟。完成后从 Steam 正常启动，在标题画面核对版本。
4. 保留解压目录和游戏目录里的 `SeamlessCoop-Backup`。更新时下载新版完整包并选择**更新**。想回原版时选择**卸载**。本版未开启在线更新。

安装包自带配套运行环境。若检测到其他模组 API 冲突，请用原管理器还原受支持的原版文件。不要强制覆盖或同时运行其他联机模组。无需修改 Steam 启动项、另建 Windows 账户或关闭云同步。

**手动安装**只选 Manual 包。先运行 `Platform\Setup.exe` 并点击“准备环境”，再把压缩包中的 `SeamlessCoop` 文件夹复制到 `hollow_knight_Data\Managed\Mods`。更新与卸载仍用该工具。单独复制 DLL 会跳过存档隔离。

## 邀请朋友

- **房主**进入“无缝联机 → 通过 Steam 开房 → 私密开房 · 仅限邀请”，新建或继续联机存档。进游戏后选择“暂停 → 队友 → 通过 Steam 邀请”。
- **客机**先接受 Steam 邀请，再到无缝联机菜单选择“查看 Steam 邀请 → 接受邀请”。两人请用不同昵称。房主重开后需要重新邀请。
- **IP 直连**时，房主在“暂停 → 队友”查看房间码，将地址、端口和房间码私下发给朋友。
- **信号**按 1 集合、2 提醒回血、3 进攻、4 发问号。手柄按住 L3，右摇杆分别向上、左、右、下拨，每次回中。可在“个人设置 → 信号”改键或静音。
- **队友菜单**可查看装备、赠送吉欧和观战。观战时本体仍会受伤。友方击退和切磋可选，切磋使用临时生命与灵魂，敌人和地形仍会造成真实伤害。

## 存档和隐私

安装期间，单人槽也使用独立档案。关闭游戏后备份 `%LOCALAPPDATA%\SeamlessCoopSteam\Profile`。这里包含身份、设置和存档，请勿分享。Steam 云继续管理原版数据，**不会备份联机档案**。

在联机空槽选择“从原版存档复制”可创建新战役。原档只读，两边进度独立。卸载后原版存档重新可见，联机档案保留。成就及部分系统偏好可能共用。

选择自定义皮肤时，请求该皮肤的队友可收到受支持的 PNG 图片。请只使用有权分享的素材。保持原版外观即可避免发送自定义图片。

## 已知限制与反馈

- 全战役尚未完整验证。重大剧情选择前建议备份。多人高负载、其他模组、不同游戏版本和不同网络线路仍可能出现问题。
- 跨房观战支持部分普通房间。梦境、过场和神殿等场景暂不支持，部分景物和 Boss 特效可能与实景有差异。
- 收不到邀请时，先检查版本和 Steam 游戏内界面，再重新邀请。安装中断时保留备份，关闭游戏并重新运行安装程序。
- 选择“无缝联机 → 帮助与反馈 → 保存诊断报告”。游戏无法启动时可打开 `Diagnostics.exe`。工具不会自动发送报告。请先查看 ZIP 中的 `report.txt`，再[提交问题](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new)，写明版本、房主或客机、联机方式、房间、复现步骤、预期和实际结果。公开反馈中请勿附带存档、原始日志、地址、房间码或身份信息。

## 源码与鸣谢

[构建说明](BUILD.md) · [公测说明](RELEASE.md) · [许可证](LICENSE) · [第三方鸣谢](THIRD_PARTY.md)

本项目基于 HKMP，适配了 SSMP 的传输实现，沿用 LGPL-2.1-or-later，并使用 HKMultiplayerMOD 和 Hollow Knight Modding API 的 MIT 许可成果。各组件保留原许可。《空洞骑士》归 Team Cherry 所有。本项目与 Team Cherry 和 Valve 无隶属关系。
