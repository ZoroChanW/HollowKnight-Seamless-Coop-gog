# FAQ

[Back to the guide](README.md) · [中文](FAQ.zh-CN.md)

## Does it work on Mac?

No. The mod currently supports only the Steam version of Hollow Knight on 64-bit Windows.

## Can I use skins? Can teammates see them?

Yes. You can use CustomKnight skins without installing CustomKnight.

1. Extract the skin and put the folder containing `Knight.png` in `hollow_knight_Data\Managed\Mods\SeamlessCoop\CustomKnight` inside your game folder.
2. Choose your skin under **Options → Mods → Hollow Knight Seamless Co-op → Appearance → Skin**.

If the host allows skins, teammates with **Teammate skins** on can see yours without installing it. Custom HUDs and some effects don't sync.

## Why do teammates and bosses jump around while my Knight moves smoothly?

Even with low ping, updates can arrive late or go missing. Steam chooses a direct or relayed connection for each teammate, so only one player may notice the problem. A relay can work well. If play is smooth, leave your settings alone.

1. On the affected player's PC, open **Pause → Teammates → Ready check → Connection details** to see the Steam route and ping. With multiple guests, the host may see “No Steam route data yet”.
2. Pause background downloads and rejoin the session. If the issue persists, choose **Help & feedback → Save report** on the same screen and note when it happened.
3. **UPnP is optional.** The host or affected player can try enabling UPnP on a trusted home router they manage, then reconnect and compare. It lets devices on the local network request open ports and doesn't guarantee a direct connection. Restore the previous setting if it doesn't help.
