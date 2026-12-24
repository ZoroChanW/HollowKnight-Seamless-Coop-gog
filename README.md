# Hollow Knight Seamless Co-op (GOG)

An unofficial fork of [Hollow Knight Seamless Co-op](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop) by **NOON** that lets its installer work with the **GOG** version of Hollow Knight.

[فارسی](#فارسی) · [English](#english)

## فارسی

پروژه‌ی اصلی فقط نسخه‌ی Steam رو قبول می‌کنه. این فورک نصب‌کننده رو طوری تغییر داده که نسخه‌ی GOG رو هم بشناسه. خود ماد (`HKMP.dll`) تغییری نکرده و همون فایل رسمیه.

**وضعیت:** نصب روی GOG نسخه‌ی 1.5.12620 انجام شده و منوها و گزینه‌های ماد داخل بازی دیده می‌شن. بازی کوآپ بین دو نفر هنوز کامل تست نشده.

### پیش‌نیازها

- Hollow Knight نسخه‌ی GOG، ورژن **1.5.12620**، ویندوز ۶۴ بیتی
- ‏‎.NET Framework 4.7.2 یا بالاتر
- ZIP رسمی **Setup نسخه‌ی 0.5.0-rc.30** از [ریلیزهای پروژه‌ی اصلی](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases)
- فایل `Setup-GOG.exe` از [ریلیزهای همین فورک](https://github.com/ZoroChanW/HollowKnight-Seamless-Coop-gog/releases)

### نصب

1. از سیوها بک‌آپ بگیر: `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight`
2. ‏ZIP رسمی رو کامل و بیرون از پوشه‌ی بازی extract کن.
3. ‏`Setup-GOG.exe` رو کنار `Setup.exe` بذار.
4. اگه پوشه‌ی `Hollow Knight_Data\Managed\Mods` از قبل ماد داره، ببرش یه جای دیگه.
5. بازی رو ببند، `Setup-GOG.exe` رو اجرا کن و **Install** رو بزن. اگه درباره‌ی جایگزینی فایل‌ها پرسید، تأیید کن.
6. داخل بازی، توی تنظیمات ماد **Check at startup** رو خاموش کن.

### بازی با دوستان

دعوت Steam روی GOG کار نمی‌کنه و باید از **IP connection** استفاده کنید. هاست آدرس، پورت و کد بازی (توی `Pause → Teammates`) رو به دوستش می‌ده. اگه توی یه شبکه نیستید، از چیزی مثل Radmin VPN استفاده کنید. همه باید نسخه‌ی یکسان بازی و ماد رو داشته باشن.

### اسکین

پوشه‌ی اسکین (همونی که `Knight.png` داره) رو توی `Hollow Knight_Data\Managed\Mods\SeamlessCoop\CustomKnight` بذار. لازم نیست ماد Custom Knight نصب بشه.

### محدودیت‌ها

- آپدیت داخل بازی روی GOG پشتیبانی نمی‌شه.
- ‏`Diagnostics.exe` داخل ZIP رسمی هنوز نسخه‌ی اصلیه و روی GOG ممکنه نتیجه‌ی اشتباه نشون بده.

## English

The original project accepts only the Steam version. This fork teaches its installer to recognise the GOG layout as well. The mod itself (`HKMP.dll`) is the unchanged official build.

**Status:** installation succeeds on GOG 1.5.12620 and the mod menus appear in game. A full two-player session has not been verified yet.

### Install or update

1. Back up `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight`.
2. Download the official **0.5.0-rc.30 Setup ZIP** from the [original releases](https://github.com/zhengwunoon-collab/HollowKnight-Seamless-Coop/releases) and extract all of it outside the game folder.
3. Download `Setup-GOG.exe` from [this fork's releases](https://github.com/ZoroChanW/HollowKnight-Seamless-Coop-gog/releases) and place it next to `Setup.exe`.
4. Move any existing `Hollow Knight_Data\Managed\Mods` content elsewhere.
5. Close the game, run `Setup-GOG.exe` and choose **Install**. Confirm the file replacements if asked.
6. In the mod settings, turn off **Check at startup**.

Windows may show a SmartScreen warning because the file is unsigned.

### Play together

Steam invites are not available on GOG. Use **IP connection**: the host shares the address, port and game code (under `Pause → Teammates`). Everyone needs the same game and mod version.

### Saves and privacy

Co-op saves are kept apart from your normal saves, in `%LOCALAPPDATA%\SeamlessCoopSteam\Profile`. Back up that folder too.

### What changed (December 2026)

- The installer accepts `Hollow Knight.exe`, `Hollow Knight_Data` and `Galaxy64.dll`, and finds GOG installs from the registry.
- The updater and diagnostics sources handle the same layout. Their official binaries are not rebuilt here.
- Upstream README link checks were removed from `tests/ci/release_checks.py`.

## Credits and license

The mod is the work of **NOON** and the projects it builds on (HKMP, SSMP, HKMultiplayerMOD, Hollow Knight Modding API). See [LICENSE](LICENSE) (LGPL-2.1) and [THIRD_PARTY.md](THIRD_PARTY.md). Build notes are in [BUILD.md](BUILD.md).

This project is not affiliated with Team Cherry, GOG or Valve. You need your own copy of the game.
