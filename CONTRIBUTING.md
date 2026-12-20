# Contributing · 参与开发

[Report a problem or propose a change](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new/choose) · [Build locally](BUILD.md) · [Security](SECURITY.md)

## One change per branch

1. Search issues and open one for a reproducible bug or a proposed feature. Describe the player impact and what would count as a fix. For a small correction, a PR description is enough.
2. Branch from current `main`. Use a short topic such as `fix/shade-music` or `feature/map-pins`. Parallel work belongs in separate worktrees. Keep commits small and describe the reason for the change.
3. Test the affected path. Open a PR to `main`, link related issues, describe the result on each client, and record anything still untested. Mark unfinished work as a draft.
4. Review the diff and checks before merging. A passing source check covers only the checks below. For game changes, also attach the relevant build and play-test results. Delete merged topic branches when convenient.

## Checks you can run without game files

Run from the repository root with Python 3.12 and PowerShell 7.

```sh
python -B tests/ci/localization.py
python -B tests/ci/release_checks.py
python -B tests/ci/downloads_test.py
pwsh -NoProfile -File tests/ci/versions.ps1
```

The checks render eleven language variants, check public download links and updater metadata, and compile the version comparator. Use [BUILD.md](BUILD.md) for a full local build. Keep game assemblies, saves, debug logs, private keys and personal paths out of commits. Credit reused work and preserve license notices.

For multiplayer changes, separate local two-client results from real Steam play. Include versions, connection method, host and guest roles, expected results, actual results and limitations. Use disposable profiles for gameplay tests.

## Releases

Merging to main runs checks. Publishing is a separate maintainer operation. When preparing a version, keep the product version, both changelogs, installer plan and versioned release notes aligned. Each reviewed release commit gets a unique `vX.Y.Z-rc.N` prerelease or `vX.Y.Z` stable tag. Keep past tags and downloads intact. Check signed updates from a supported earlier installation before publishing. Sign outside CI.

Upload the complete asset set before publishing the draft. The [Player downloads workflow](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/actions/workflows/downloads.yml) selects the highest published version with a matching Setup ZIP, Manual ZIP and SHA-256 list. The READMEs and About share a [permanent link](https://zhengwunoon-collab.github.io/HollowKnight-Seamless-Coop/). Pages hosts redirects and statistics only. Confirm the workflow succeeded and the download matches the release. The workflow also checks every 15 minutes for updated download and star counts or missed releases. Run the workflow on main to refresh sooner.

## 中文

请在草稿中上传完整附件后再发布。Player downloads 工作流会选择完整安装包、手动包和 SHA-256 清单齐全的最高公测版或正式版。双语首页和 About 共用固定入口，GitHub Pages 只提供跳转和统计。发布后检查工作流结果并核对实际下载文件。每 15 分钟自动复查下载量、Star 数和版本，也可从 Actions 选择 main 手动刷新。

- 提交前先搜相关问题。在 [Issues](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new/choose) 说明现象、影响和预期结果。小改动可直接在 PR 里说明。
- 从最新 `main` 为一项功能或修复开一个短期分支，并行开发用独立工作树。每次提交只处理一件事，写清原因。
- 在仓库根目录运行上面四条检查。涉及游戏的改动还需按[构建说明](BUILD.md)在本机编译并做针对性测试。联机测试用隔离档案，分开记录房主、客机、本地双端和真实 Steam 的结果。
- 向 `main` 提 PR，关联问题，写明验证范围和未测项。未完成的工作先开草稿。审查差异和检查结果，通过后再合并。保留上游许可与鸣谢，严禁提交游戏程序集、存档、原始日志、私钥和个人路径。
- 合并不会发布游戏版本。发版时单独核对产品版本、双语更新日志、下载链接、安装清单和发行说明。公测标签用 `vX.Y.Z-rc.N`，正式版用 `vX.Y.Z`。保留旧标签和附件，在 CI 之外签名，并从受支持的旧版本验证更新。
