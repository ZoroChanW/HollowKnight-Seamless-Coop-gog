# Hollow Knight Seamless Co-op

[简体中文](README.zh-CN.md) · [Public Beta 0.5.0-rc.24](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.24) · [Report a bug](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new)

An unofficial co-op mod for the original **Hollow Knight** by **NOON**. Play a campaign with up to six Knights, split up to explore, then regroup for a boss. The host keeps the world. Each player keeps a separate character, equipment and Geo in that campaign.

**Windows x64 · Steam game 1.5.12620 · .NET Framework 4.7.2 or newer**
Everyone needs their own copy of the game and the same mod version. This is a public test build. Keep backups of every player's profile.

## Install

1. [Download the Setup ZIP](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.24/SeamlessCoop-Setup-0.5.0-rc.24.zip). Check it against the [SHA-256 list](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.24/SHA256SUMS-0.5.0-rc.24.txt). The GitHub source archives are for developers.
2. Close the game and mod managers. Wait for Steam Cloud to finish syncing. If it reports a conflict, preserve both copies and resolve it before continuing.
3. Extract the **entire ZIP** outside the game folder. Run `Setup.exe`, confirm the folder and click **Install**. Allow a few minutes for the local scenery index. Launch normally from Steam. Check the version on the title screen.
4. Keep the extracted folder. Use **Update** with the next full download or **Uninstall** to restore the original installation. Keep `SeamlessCoop-Backup`. Online updating is disabled in this beta.

Setup supplies the matching runtime. If it flags an existing API, restore the supported stock files with the manager that installed it. Never overwrite a conflict or run two multiplayer mods together. No Steam launch options or separate Windows account are needed.

**Manual alternative** — Use only the Manual ZIP. Run `Platform\Setup.exe` → **Prepare**, then copy the adjacent `SeamlessCoop` folder into `hollow_knight_Data\Managed\Mods`. Use the same platform tool for updates and removal. Copying the DLL alone skips save isolation.

## Play together

- **Host** — Select **Seamless Co-op → Host via Steam → Host privately · Invite only**. Create or continue a Co-op Save. In game, use **Pause → Teammates → Invite via Steam**.
- **Guest** — Accept the Steam invite, then select **Review Steam invitation → Accept invitation** in the co-op menu. Use distinct nicknames. A reopened session needs a fresh invite.
- **Direct IP** — The host can use **IP connection** and share the address, port and game code privately. Find the code in **Pause → Teammates**. Never post it in an issue.
- **Signals** — Press 1 to rally, 2 to request healing, 3 to attack or 4 for a question mark. On a controller hold L3 and flick the right stick up, left, right or down respectively. Center it between signals. Remap or mute them in **Personal settings → Signals**.
- **Teammates** — Inspect gear, give Geo or spectate. Your Knight can still take damage while you watch. Friendly knockback and voluntary matches are optional. Match health and Soul are temporary. Enemies and hazards still hurt.

## Saves and privacy

While installed, even solo slots use a separate local profile. Back up `%LOCALAPPDATA%\SeamlessCoopSteam\Profile` with the game closed. It holds your identity, settings and saves. Keep it private. Steam Cloud continues to handle vanilla data and does **not** back up the co-op profile.

Use **Copy a vanilla save** in an empty co-op slot to start a new campaign from a read-only copy. Progress in the copies stays separate. Uninstalling restores access to the original slots and leaves your co-op profile intact. Achievements and some system preferences can be shared.

If you select a custom skin, supported PNG sheets can be sent to requesting teammates. Use only artwork you have permission to share. Stay with the original appearance to avoid sharing custom art.

## Limits and help

- Campaign coverage is incomplete. Keep a backup before irreversible choices. Large parties, other mods, different game builds and individual network routes can behave differently.
- Cross-room spectating covers supported gameplay rooms. Dreams, cinematics and Pantheons are excluded. Scenery and boss effects may differ.
- If an invite fails, check both versions and the Steam overlay, then invite again. If Setup stops, keep backups and retry Setup with the game closed before launching.
- Use **Seamless Co-op → Help & feedback → Save report** or run `Diagnostics.exe` if the game cannot start. Review `report.txt` in the ZIP. Nothing is sent automatically. [Open an issue](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/issues/new) with versions, host/guest role, connection method, room, steps, expected and actual behavior. Share only information you are comfortable making public. Omit saves, raw logs, addresses, codes and identities.

## Source and credits

[Build instructions](BUILD.md) · [Release notes](RELEASE.md) · [License](LICENSE) · [Third-party notices](THIRD_PARTY.md)

A modified HKMP fork with SSMP transport adaptations (LGPL-2.1-or-later), MIT-licensed work from HKMultiplayerMOD and the Hollow Knight Modding API. Individual components retain their licenses. Hollow Knight belongs to Team Cherry. This independent project is unaffiliated with Team Cherry or Valve.
