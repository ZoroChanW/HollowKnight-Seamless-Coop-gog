# Building Public Beta 0.5.0-rc.24

This is a source snapshot by NOON, dated 18 December 2026. It contains the modified HKMP client and embedded host, SSMP adaptations, installer and diagnostic sources, lockfiles, signal artwork, build inputs and third-party notices. No private checkout or original Git history is needed to build the mod.

## Mod and embedded host

Use Windows x64, [SDK 8.0.428](https://dotnet.microsoft.com/download/dotnet/8.0) and your own **Steam Hollow Knight 1.5.12620** files. The expected references include the matching Modding API, MonoMod and MMHOOK assemblies. To obtain those, use the public beta Setup on a development installation, let it finish and use its prepared `hollow_knight_Data\Managed` folder. Keep these files private. Ordinary players can skip this page.

In PowerShell, from the source root, substitute the actual absolute path.

```powershell
$managed = 'X:\your-game-folder\hollow_knight_Data\Managed'
dotnet build HKMP/HKMP.csproj -c Release -p:HollowKnightUnity6=true "-p:References=$managed" -p:RestoreLockedMode=true
```

The output is `HKMP/bin/Release/netstandard2.1/HKMP.dll`. BouncyCastle.Cryptography 2.5.1 is pinned. The build does not deploy. To test a modification, close the game, retain the original module and substitute your build in the development installation's `Managed\Mods\SeamlessCoop` directory. Keep the platform and its dependencies intact. Restore the original module before asking Setup to verify or remove the installation. Test changed network code only with matching peers. No signing key or update pin is needed.

## Optional Windows tools

The full unmodified package pipeline in `tooling/player/package.py` expects private verification reports. The following shorter route uses its compiler function and the exact public release manifest [rc24-plan.json](tooling/player/rc24-plan.json) embedded in Setup. The manifest contains file names, version and hashes, not game content. Obtain the independent Setup ZIP from this release, verify its SHA-256, and extract it outside the checkout. Use Python 3.12 and the .NET Framework 4.7.2 reference assemblies (the 1.0.3 Microsoft.NETFramework.ReferenceAssemblies.net472 NuGet package, under `build/.NETFramework/v4.7.2`). Provide the directory containing `dotnet.exe` and the reference directory containing `mscorlib.dll`.

```powershell
python tooling/player/build_public.py "X:\extracted-setup" "X:\dotnet" "X:\net472-reference-directory" "X:\new-output"
```

This compiles Setup, Diagnostics and the manual preparation executable into a new directory. It does not install or launch them. Setup expects the full release payload alongside it. Keep the original layout and notices when testing, and keep modifications separate from official downloads. For changed payloads, update the matching manifest file hashes before compiling. Never bypass the game version or save isolation checks.

## Other components

- [BUILD.txt](BUILD.txt) is the build note included in Source.zip. Installation generates patched assemblies from local game files using [hk-modding/api](https://github.com/hk-modding/api/tree/468f579f25e63da2188f39fe5ece15c25d2854d7). Source inputs and compiler arguments for Setup and Diagnostics are in [package.py](tooling/player/package.py).
- The optional scenery preparation utility is built from [prepare_views.py](tooling/player/prepare_views.py). See `view_reader` in package.py for the PyInstaller command, included DLL and excluded packages. Dependencies and versions are listed in BUILD.txt and [notices](docs/licenses). Generated local indices must stay private.
- [Scoped repacker build](tooling/repacker/README.md) · [Third-party credits](THIRD_PARTY.md) · [LGPL 2.1](LICENSE). This fork modifies networking, progression, combat, saves, controls and presentation. HKMP and SSMP retain LGPL-2.1-or-later terms. Recipients may modify and rebuild those components under those terms. Game files and third-party art are outside that grant.
- Each independent player ZIP includes the same `Source.zip` (SHA-256 `eadc575a6c42502d482464f20012f851f2c73ab8fea38e8a2ccd82c980144f18`). This repository adds public documentation, notices, the repacker patch, manifest and optional build helper. The compiled source, lockfiles and project inputs match that archive.
