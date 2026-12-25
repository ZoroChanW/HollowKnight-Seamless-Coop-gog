# Hollow Knight Seamless Co-op (GOG)

An unofficial fork of [Hollow Knight Seamless Co-op](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop) by **NOON** that lets its installer work with the **GOG** version of Hollow Knight.

[فارسی](#فارسی) · [English](#english)

## فارسی

پروژه‌ی اصلی فقط نسخه‌ی Steam رو قبول می‌کنه. این فورک نصب‌کننده رو طوری تغییر داده که نسخه‌ی GOG رو هم بشناسه. منوهای داخل بازی هم روی GOG گزینه‌های Steam رو نشون نمی‌دن و مستقیم صفحه‌ی اتصال IP باز می‌شه.

**وضعیت:** نصب روی GOG نسخه‌ی 1.5.12620 انجام شده. بازی کوآپ بین دو نفر هنوز کامل تست نشده.

### پیش‌نیازها

- Hollow Knight نسخه‌ی GOG، ورژن **1.5.12620**، ویندوز ۶۴ بیتی
- ‏‎.NET Framework 4.7.2 یا بالاتر
- ZIP رسمی **Setup نسخه‌ی 0.5.0-rc.30** از [ریلیزهای پروژه‌ی اصلی](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases)
- فایل `GOG-addon.zip` از [ریلیزهای همین فورک](https://github.com/ZoroChanW/HollowKnight-Seamless-Coop-gog/releases)

### نصب

1. از سیوها بک‌آپ بگیر: `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight`
2. ‏ZIP رسمی رو کامل و بیرون از پوشه‌ی بازی extract کن.
3. ‏`GOG-addon.zip` رو توی همون پوشه extract کن و جایگزینی `Mod\HKMP.dll` رو تأیید کن.
4. اگه پوشه‌ی `Hollow Knight_Data\Managed\Mods` از قبل ماد داره، ببرش یه جای دیگه.
5. بازی رو ببند، `Setup-GOG.exe` رو اجرا کن و **Install** (یا **Update**) رو بزن. اگه درباره‌ی جایگزینی فایل‌ها پرسید، تأیید کن.

### بازی با دوستان

دعوت Steam روی GOG کار نمی‌کنه و باید از **IP connection** استفاده کنید. هاست آدرس، پورت و کد بازی (توی `Pause → Teammates`) رو به دوستش می‌ده. اگه توی یه شبکه نیستید، از چیزی مثل Radmin VPN استفاده کنید. همه باید نسخه‌ی یکسان بازی و ماد رو داشته باشن.

### اسکین

پوشه‌ی اسکین (همونی که `Knight.png` داره) رو توی `Hollow Knight_Data\Managed\Mods\SeamlessCoop\CustomKnight` بذار. لازم نیست ماد Custom Knight نصب بشه.

### محدودیت‌ها

- آپدیت داخل بازی روی GOG پشتیبانی نمی‌شه.
- ‏`Diagnostics.exe` داخل ZIP رسمی هنوز نسخه‌ی اصلیه و روی GOG ممکنه نتیجه‌ی اشتباه نشون بده.

## English

The original project accepts only the Steam version. This fork teaches its installer to recognise the GOG layout as well. On GOG the in-game menus hide the Steam options and open the IP connection screen directly.

**Status:** installation succeeds on GOG 1.5.12620. A full two-player session has not been verified yet.

### Install or update

1. Back up `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight`.
2. Download the official **0.5.0-rc.30 Setup ZIP** from the [original releases](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases) and extract all of it outside the game folder.
3. Download `GOG-addon.zip` from [this fork's releases](https://github.com/ZoroChanW/HollowKnight-Seamless-Coop-gog/releases), extract it into the same folder and replace `Mod\HKMP.dll`.
4. Move any existing `Hollow Knight_Data\Managed\Mods` content elsewhere.
5. Close the game, run `Setup-GOG.exe` and choose **Install** (or **Update**). Confirm the file replacements if asked.

Windows may show a SmartScreen warning because the file is unsigned.

### Play together

Steam invites are not available on GOG. Use **IP connection**: the host shares the address, port and game code (under `Pause → Teammates`). Everyone needs the same game and mod version.

### Saves and privacy

Co-op saves are kept apart from your normal saves, in `%LOCALAPPDATA%\SeamlessCoopSteam\Profile`. Back up that folder too.

### What changed (December 2026)

- The installer accepts `Hollow Knight.exe`, `Hollow Knight_Data` and `Galaxy64.dll`, and finds GOG installs from the registry.
- `HKMP.dll` is rebuilt from this repository: Steam-only menu entries and the in-game updater are hidden on GOG.
- The updater and diagnostics sources handle the same layout. Their official binaries are not rebuilt here.
- Upstream README link checks were removed from `tests/ci/release_checks.py`.

## Credits and license

The mod is the work of **NOON** and the projects it builds on (HKMP, SSMP, HKMultiplayerMOD, Hollow Knight Modding API). See [LICENSE](LICENSE) (LGPL-2.1) and [THIRD_PARTY.md](THIRD_PARTY.md). Build notes are in [BUILD.md](BUILD.md).

This project is not affiliated with Team Cherry, GOG or Valve. You need your own copy of the game.
