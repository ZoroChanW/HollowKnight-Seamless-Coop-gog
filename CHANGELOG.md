# Release history

[简体中文](CHANGELOG.zh-CN.md) · [Downloads](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases)

These are public Windows builds. Everyone in a session should use the same version. Dates use UTC.

## [v0.5.0-rc.27](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.27) · 2026-12-20 · Public beta

- Use **Start Game** to read and save original slots. Earlier solo saves remain selectable separately, even with matching slot numbers.
- Co-op campaigns stay separate. Choose **Copy a vanilla save** in an empty co-op slot to leave the original and backups untouched.
- Use the **Teammate transparency** slider in **Personal settings** (0–80%, default 0%). Only your view changes. Names and skill effects stay visible.
- Setup reuses matching dependencies. It asks before backing up and replacing files such as Mono.Cecil.dll and restores them on uninstall.
- Reports show Steam delivery quality per connection and distinguish it from packet loss. Connection routing is unchanged.

GitHub rc.26 can update from the title screen. Download the full Setup ZIP for the new installer or standalone diagnostics.

## [v0.5.0-rc.26](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.26) · 2026-12-20 · Public beta

- Fixed a black screen and sideways drift after travelling to a teammate in another room. Travel now checks both Knights' current state, including whether they have finished fighting. Stand up before travelling.
- Smoothed teammate and enemy movement during repeated gaps in Steam updates. Cross-room spectating now follows movement more smoothly.
- Hosts can set extra Boss HP per additional player from 35% to 150% in Hosting options. The default is 100%. Changing it preserves the remaining health fraction. Native hit and combo stagger thresholds follow the same scaling.
- Available updates are easier to spot on the title screen and in the co-op menu. Everyone in a session needs the same build.

## [v0.5.0-rc.25](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.25) · 2026-12-20 · Public beta

**Updating from rc.24?** Close the game and run the [full Setup](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/download/v0.5.0-rc.25/SeamlessCoop-Setup-0.5.0-rc.25.zip) once. Select the existing installation and choose **Update**. Keep a separate backup of your co-op profile.

- The title screen can now check GitHub for beta and stable releases. You can opt out of betas or disable checks. Downloading and installing each need confirmation. The updater verifies the signed manifest and only downloads changed libraries.
- Hosts can enable teammate teleport for a campaign. It starts off. Both players must be safe, and the destination can be an unvisited room.
- A personal gold arrow can mark your Knight. Signals from another room show a direction when possible, even without a map or Compass.
- A marker helps locate your Shade in the same room. Recovering the last nearby Shade through a teammate now clears lingering Shade music.
- Death spectating follows the survivor's camera and lighting more closely. Cross-room views show more scenery. Some effects and layers can still differ.

[Compare rc.24 and rc.25](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/compare/v0.5.0-rc.24...v0.5.0-rc.25)

## [v0.5.0-rc.24](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases/tag/v0.5.0-rc.24) · 2026-12-17 · First public beta

- Up to six Knights can join through private Steam invitations or a direct connection.
- The host keeps the campaign. Each Knight retains their own equipment, exploration and personal progression.
- Shared encounters, spectating in supported rooms, map tools, four animated signals, optional friendly knockback and practice matches.
- Eleven game languages, offline installation and local diagnostics. This build has no online updater.
