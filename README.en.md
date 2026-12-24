# 🖱️ A4Tech G10-810FL Remapper

<p align="center">
  <a href="README.md">🇧🇷 Português</a> | <b>🇺🇸 English</b>
</p>

<p align="center">
  <a href="https://github.com/Emertels/A4Tech-G10-810FL-Remapper/releases"><img src="https://img.shields.io/badge/Release-v1.0.0-blue.svg" alt="Release v1.0.0"></a>
  <img src="https://img.shields.io/badge/.NET%20Framework-4.0%2B%20(C%23%205)-512BD4.svg" alt=".NET Framework">
  <a href="https://www.microsoft.com/windows"><img src="https://img.shields.io/badge/OS-Windows%2010%20%2F%2011-0078D6.svg" alt="Windows"></a>
  <img src="https://img.shields.io/badge/Hardware-VID__09DA%3APID__054F-F58220.svg" alt="VID_09DA:PID_054F">
  <img src="https://img.shields.io/badge/i18n-10%20Languages-success.svg" alt="10 Languages">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-brightgreen.svg" alt="MIT License"></a>
</p>

Lightweight, portable, zero-dependency Windows utility developed by **Emerson Teles** (`@Emertels`) to completely replace the legacy *G10 Multi-Mode / Office Shuttle* software for the **A4Tech G10-810FL** wireless mouse (`VID_09DA&PID_054F`), without installing outdated drivers or bloated background suites.

<p align="center">
  <img src="MOUSE.png" alt="A4Tech G10-810FL Remapper Main Interface" width="85%">
</p>

<p align="center">
  <img src="SOBRE.png" alt="A4Tech G10-810FL Remapper About / Tips Tab" width="85%">
</p>

---

## 📋 Table of Contents

1. [The Original Problem](#-the-original-problem)
2. [How It Works](#-how-it-works)
3. [Key Features](#-key-features)
4. [How to Download and Use](#-how-to-download-and-use)
5. [How to Build](#-how-to-build)
6. [Repository Structure](#-repository-structure)
7. [License](#-license)
8. [About the Author](#-about-the-author)

---

## 🛑 The Original Problem

The **A4Tech G10-810FL** ships with firmware behaviors that are hard to tame without the legacy official suite:
- The button beside the scroll wheel (`0x40`) automatically fires `Win + R` → `www.win2.cn/g10` → `Enter` over the HID keyboard interface (`COL01`).
- The button below the scroll wheel (`0x80`) is only emitted on the vendor-defined HID channel (`MI_00&COL04`, UsagePage `0xFFA0:0x00A5`) and never arrives as a standard Windows mouse button.
- The legacy vendor software relies on old modules that can be awkward or unreliable on modern Windows 10/11 systems.

---

## ⚡ How It Works

**A4Tech G10-810FL Remapper** runs as a single native C# (.NET Framework 4.0+) executable:
1. Captures **9-byte** reports via **Raw Input (`RIDEV_INPUTSINK`)** directly on `MI_00&COL04` (`0xFFA0:0x00A5`), supporting **125 Hz (`04 44 30`)**, **250 Hz (`04 41 2C`)**, and **500 Hz (`04 82 26`)** headers.
2. Uses `WH_KEYBOARD_LL` and `WH_MOUSE_LL` selectively to suppress the `Win+R -> www.win2.cn/g10 -> Enter` sequence (including **ABNT2** keyboards) and intercept remapped buttons without blocking standard mouse clicks or secondary mice.
3. Dispatches paired `DOWN/UP` mouse events and full keyboard shortcuts (`F1–F24`, modifier combos, and media keys with `KEYEVENTF_EXTENDEDKEY`).

---

## ✨ Key Features

- **🚫 Automatic `www.win2.cn/g10` Blocker:** neutralizes the factory shortcut on button `0x40` (running Double Left Click by default or any custom action/shortcut).
- **🎛️ Full Button & Wheel Remapping (7 Buttons + Scroll):**
  - Button beside scroll (`0x40`), button below scroll (`0x80`), side buttons 1 (`0x08`) & 2 (`0x10`), middle click (`0x04`), left (`0x01`), right (`0x02`), scroll up, and scroll down.
  - **Custom Key Combo Recorder:** click the capture box and press any key or combo (`F1–F24`, `CTRL`, `SHIFT`, `ALT`, `WIN`, `PrintScreen`, `Pause`, ABNT2, Numpad) to bind immediately.
  - **Smooth Auto-Repeat:** holding `VOL_UP`, `VOL_DOWN`, `SPEED_UP`, `SPEED_DOWN`, or navigation keys repeats smoothly.
  - **Native Middle / Right Click Workarounds:** paired `DOWN/UP` clicks without breaking primary mice, plus `Alt+Esc` EEPROM macro suppression on middle-click.
- **🖱️ *Mouse / Windows* Tab:**
  - Pointer speed (`1–20`), step size, and customizable simulated DPI cycle with a silent floating mini-OSD.
  - Scroll lines, double-click interval (`ms`), pointer trails, enhance pointer precision, snap to default button, hide while typing, locate with `CTRL`, and button swap.
  - Quick **Windows Cursor Scheme switcher** (loads both built-in `HKLM` and custom user-installed `HKCU` schemes).
  - Autostart (`--silent` registry entry to start minimized to tray), hide tray icon option, and close-button (`×`) behavior toggle.
- **📊 Live Polling Rate (Hz) Meter & Real-Time Log:**
  - Built-in real-time USB polling rate monitor (`Hz`) via `WM_INPUT` (`MI_01`).
  - Dockable log window with separate toggles for **heartbeat / raw scroll** and **mouse movement (`MI_01`)**.
- **🌐 Native 10-Language Support (alphabetical order):**
  - Compact top-right selector (`PT-BR ▾`) that switches the entire UI, tabs, actions, tray menu, Hz meter, live log, and *About / Tips* tab instantly (persisted as `LANGUAGE=` in `config.ini`), with automatic Windows locale detection on first launch.

| # | Language | Code | Selector label |
| :-: | :--- | :---: | :---: |
| 1 | **Deutsch** | `de-DE` | `DE` |
| 2 | **English** | `en-US` | `EN` |
| 3 | **Español** | `es-ES` | `ES` |
| 4 | **Français** | `fr-FR` | `FR` |
| 5 | **Italiano** | `it-IT` | `IT` |
| 6 | **Português (BR)** | `pt-BR` | `PT-BR` |
| 7 | **Русский** | `ru-RU` | `RU` |
| 8 | **日本語** | `ja-JP` | `JA` |
| 9 | **한국어** | `ko-KR` | `KO` |
| 10 | **简体中文** | `zh-CN` | `ZH` |

- **🔗 Quick Links in *About / Tips*:**
  - NocturneDock-style buttons for **GitHub**, **YouTube**, **Discord**, and **Ko-fi**.
- **🎨 Dark Rounded Portable UI:** smooth rounded corners on both Windows 10 and 11, live **Active / Idle (4 s)** presence detection in the tray, and instant auto-save to `config.ini`.

---

## 📥 How to Download and Use

1. Open the **[Releases](https://github.com/Emertels/A4Tech-G10-810FL-Remapper/releases)** page and download **`A4Tech-G10-810FL-Remapper-v1.0.0-Portable.zip`**.
2. Extract **`A4TechG10Remapper.exe`** to any folder.
3. Double-click **`A4TechG10Remapper.exe`** — the settings window opens directly and generates `config.ini` on first launch.
4. Customize buttons or Windows mouse settings — everything applies and saves automatically.

For step-by-step guidance, see **[MANUAL.en.md](MANUAL.en.md)**.

---

## 🔨 How to Build

No Visual Studio or NuGet packages required. Just run:

```bat
build.bat
```

It compiles `A4TechG10Remapper.cs` using the built-in .NET Framework 4.0+ `csc.exe` on Windows 10/11 and embeds `app.ico`.

---

## 📂 Repository Structure

```text
A4Tech-G10-810FL-Remapper/
├── A4TechG10Remapper.cs   # Single-file C# 5 source (.NET Framework 4.0+)
├── app.ico                # Icon embedded in executable and system tray
├── build.bat              # Native build script using csc.exe
├── MOUSE.png              # Main UI screenshot (Mouse Buttons)
├── SOBRE.png              # About / Tips tab screenshot with quick links
├── README.md              # Project overview (Portuguese)
├── README.en.md           # Project overview (English)
├── MANUAL.md              # Quick manual (Portuguese)
├── MANUAL.en.md           # Quick manual (English)
├── AGENTS.md              # Technical architecture & HID protocol (Portuguese)
├── AGENTS.en.md           # Technical architecture & HID protocol (English)
├── LICENSE                # Open-source MIT License
└── .gitignore             # Git repository filters
```

---

## 📄 License

Distributed under the **MIT** license. See [LICENSE](LICENSE) for full details.

---

## 👨‍💻 About the Author

Developed and maintained by **Emerson Teles** (known in the community as **Emertels**).

Tech enthusiast, developer, and system maintainer focused on practical tools, productivity utilities, smart PowerShell automation, and hardware/software fixes for the community.

### 🛠️ Projects & Contributions

- [AI-Chat-Vault](https://github.com/Emertels/AI-Chat-Vault) — Portable backup and local conversation recovery for 20+ AI tools and assistants.
- [Antigravity — Tradução PT-BR](https://github.com/Emertels/Antigravity-Traducao-PTBR) — Complete localization of Google Antigravity Desktop into Brazilian Portuguese.
- [ASUS Network Monitor](https://github.com/Emertels/ASUS-Network-Monitor) — Real-time network and thermal diagnostic monitor for ASUS routers.
- [Cursor AI — Tradução PT-BR](https://github.com/Emertels/Cursor-Traducao-PTBR) — Complete deep localization of Cursor AI into Brazilian Portuguese.
- [ICYoosee Viewer](https://github.com/Emertels/ICYoosee-Viewer) — Lightweight portable desktop viewer for Yoosee/ICSee cameras.
- [Microsoft Photos Fix](https://github.com/Emertels/Microsoft-Photos-Fix) — Advanced PowerShell and C# fix for fast startup and wallpaper application in Windows Photos.
- [NocturneDock](https://github.com/Emertels/NocturneDock) — Portable Windows dock with pinned shortcuts and modern UI.
- [PSBBN-Translator](https://github.com/Emertels/PSBBN-Translator) — Translation and localization suite for the PSBBN Definitive Project (PS2).
- [ROCCAT Torch Fix](https://github.com/Emertels/ROCCAT-Torch-Fix) — Definitive unlocker for ROCCAT Torch microphones stuck on mute and red LED.
- [StudioVox](https://github.com/Emertels/Studio-Vox) — Multilingual Text-to-Speech and Transcription studio.
- [Xbox 360 Calibration Tool](https://github.com/Emertels/Xbox-360-Controller-Calibration-Tool) — Advanced calibration tool for Xbox 360 controllers on Windows.

### 🌐 Connect with Me & Official Communities

<div align="left">

[![GitHub](https://img.shields.io/badge/GitHub-Emertels-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/emertels)
[![Website](https://img.shields.io/badge/Website-Emerson_Teles-0070F3?style=for-the-badge&logo=googlechrome&logoColor=white)](https://emertels.github.io)
[![Discord](https://img.shields.io/badge/Discord-Emertels%20Server-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://emertels.github.io/discord)
[![X / Twitter](https://img.shields.io/badge/X_Twitter-@emertels-000000?style=for-the-badge&logo=x&logoColor=white)](https://x.com/emertels)
[![YouTube](https://img.shields.io/badge/YouTube-Emerson_Teles-FF0000?style=for-the-badge&logo=youtube&logoColor=white)](https://www.youtube.com/@emersonteles2379)
[![Telegram](https://img.shields.io/badge/Telegram-Aplicativos%20Mods-2CA5E0?style=for-the-badge&logo=telegram&logoColor=white)](https://t.me/apksmodsandroid)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Support%20Project-FF5E5B?style=for-the-badge&logo=kofi&logoColor=white)](https://ko-fi.com/emertels)

</div>
