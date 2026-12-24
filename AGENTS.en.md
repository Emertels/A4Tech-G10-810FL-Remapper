# AGENTS.md — Technical Architecture & Conventions (`v1.0.0`)

**Languages:** English (`AGENTS.en.md`) | [Português](AGENTS.md) | [README](README.en.md)

Complete technical reference for **A4Tech G10-810FL Remapper** to help AI agents and contributors safely evolve the codebase while preserving HID protocol behavior and native C# 5 (`csc.exe`) compatibility.

---

## 1. USB / HID Topology

- **Device**: A4Tech G10-810FL (2.4 GHz nano receiver `RN-10B`, USB Composite Device)
- **VID / PID**: `VID_09DA&PID_054F` (`0x09DA` = A4Tech Co., Ltd.)
- **Interfaces**:
  - `MI_01`: Standard HID Mouse (`UsagePage=0x0001`, `Usage=0x0002`) — used for live polling rate (`Hz`) measurement and optional movement logging.
  - `MI_00&COL01`: HID Keyboard (`UsagePage=0x0001`, `Usage=0x0006`) — used by firmware to emit `Win+R` → `www.win2.cn/g10` → `Enter`.
  - `MI_00&COL02`: System Controller HID
  - `MI_00&COL03`: Consumer Control HID (`UsagePage=0x000C`, `Usage=0x0001`)
  - `MI_00&COL04`: **Vendor-Defined HID** (`UsagePage=0xFFA0`, `Usage=0x00A5`)

---

## 2. Proprietary Protocol (`MI_00&COL04`)

9-byte Input Reports with no handshake required:

- **Button/scroll report**: `<04> <CMD> <SUB> <BITMASK> 00 00 <STATUS> <EXTRA> <TAIL>`
  - Byte 0: `0x04` (Report ID)
  - Observed headers by polling rate:
    - `04 44 30`: **125 Hz**
    - `04 41 2C`: **250 Hz**
    - `04 82 26`: **500 Hz**
  - Byte 3 (`<BITMASK>`):
    - `0x01`: Left
    - `0x02`: Right
    - `0x04`: Middle (wheel click)
    - `0x08`: Side button 1 (`XBUTTON1`)
    - `0x10`: Side button 2 (`XBUTTON2`)
    - `0x40`: Button beside scroll (precedes `Win+R` → `www.win2.cn/g10` → `Enter` on `COL01`)
    - `0x80`: Button below scroll (exclusive to `COL04`, not emitted on `MI_01`)
- **Heartbeat / idle report**: `04 03 B0 D7 01 00 00 ...`
  - Feeds `MarkMouseActivity()`; presence timer runs every `500 ms` and switches tray status to *Idle / Powered off* after `4 s` without packets.

> **ABNT2 & Legacy EEPROM Macros**:
> - Firmware `/` arrives as `VK_OEM_2` (`0xBF`). Keep `0xBF` and `0xBA` in the `WH_KEYBOARD_LL` suppression filter and preserve the `LWin->R` suppression window (~`105 ms`).
> - Middle-click may trigger a legacy `Alt+Esc` EEPROM macro (`Delay 64 ms`); `HiddenInputForm` applies selective suppression and paired `DOWN/UP` synthesis with `_delayedMidUpTimer` (`24 ms`).

---

## 3. Architecture (`A4TechG10Remapper.cs`)

| Class | Responsibility |
| --- | --- |
| `Program` | Version (`1.0.0`), single-instance `Mutex`, `--silent`/`--minimized` autostart flag, and `EventWaitHandle` (`ShowEventName`) to reopen settings. |
| `ButtonConfig` | UTF-8 `config.ini` persistence (`BTN_*`, `SCROLL_UP/DOWN`, `SPEED_STEP`, `SPEED_CYCLE`, `SCROLL_LINES`, `HIDE_TRAY`, `NOTIFICATIONS`, `DPI_OSD`, `CLOSE_TO_TRAY`, `LANGUAGE`). |
| `I18n` / `LanguageOption` | Native **10-language** localization engine (alphabetical order: `de-DE`, `en-US`, `es-ES`, `fr-FR`, `it-IT`, `pt-BR`, `ru-RU`, `ja-JP`, `ko-KR`, `zh-CN`) with automatic Windows locale detection and live UI switching. |
| `ActionCatalog` / `ActionPreset` | Dropdown preset catalog (`DEFAULT`, paired clicks, media keys, speed presets, shortcuts, `F1–F12`), dynamically translated via `I18n`. |
| `RemapperContext` | Manages `NotifyIcon`, dark context menu (`DarkColorTable`), presence (`500 ms` / `4 s`), `RefreshAllUiLanguages()`, `SettingsForm`, `LogForm`, `PollingRateForm`, `SpeedOsdForm`, and `HiddenInputForm`. |
| `HiddenInputForm` | Hidden window receiving **Raw Input** (`RIDEV_INPUTSINK`) on `0xFFA0:0x00A5` and `MI_01`, dynamic `WM_INPUT` handle rediscovery, global `WH_KEYBOARD_LL` / `WH_MOUSE_LL` hooks, polling rate sampling (`_hzWindow`, 60 samples), and auto-repeat (`420 ms` / `130 ms`). |
| `ActionExecutor` | Executes actions via `keybd_event` (with `GetScanCode`, `KEYEVENTF_EXTENDEDKEY` for media `0xAD`–`0xB3`, and `SendModifiersOnly`), `mouse_event`, and `SystemParametersInfo`. |
| `KeyRecorderFilter` | `IMessageFilter` (`WM_KEYDOWN`, `WM_SYSKEYDOWN`, `WM_KEYUP`) capturing arbitrary combos (`CTRL/SHIFT/ALT/WIN`, `F1–F24`, `PrintScreen`, `Pause`, ABNT2, `VK_XX`). |
| `WindowsMouseHelper` | Native Win32 wrappers for speed, trails, precision, *Snap To Default*, *Sonar*, *Vanish*, double-click time, and button swap. |
| `CursorSchemeHelper` | Reads **`HKCU\Control Panel\Cursors\Schemes`** and `HKLM\...\Cursors\Schemes`, applying via `SPI_SETCURSORS`. |
| `AutoStartHelper` | Manages `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\A4TechG10Remapper` with `--silent`. |
| `DwmThemeHelper` / `DarkColorTable` | Dark palette (`#14181F` / `#191F29` / `#2AB2C2`), Win10/11 rounded corners (`CreateRoundRectRgn` + DWM), `StyleAccentButton`, `DarkSelectControl`, `DarkNumericStepper`, and `TealSlider`. |
| `SettingsForm` | Borderless 3-tab UI (*Botões do Mouse*, *Mouse / Windows*, *Sobre / Dicas*), compact top-right language picker (`LanguagePickerButton` / `LanguagePopup`), NocturneDock-style *About / Tips* links (`AboutLinkButton`), cyan vs. orange highlights, and live auto-save. |
| `PollingRateForm` | Live USB polling rate monitor (`Hz`), localized via `ApplyLanguage()`. |
| `LogForm` | Dockable log panel (`690x610`) with *Mostrar heartbeat / scroll raw* and *Mostrar movimento* filters, localized via `ApplyLanguage()`. |
| `SpeedOsdForm` | Floating, silent, click-through mini-OSD. |
| `NativeMethods` | P/Invoke declarations (`user32.dll`, `kernel32.dll`, `dwmapi.dll`, `gdi32.dll`) and x64 structs. |

---

## 4. Compiler Rules (C# 5 / `csc.exe`)

Target compiler: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`

- Do **not** use string interpolation (`$"..."`), `?.`, `??=`, `out var`, or expression-bodied members (`=>`).
- Keep zero NuGet dependencies.
- Stop any running `A4TechG10Remapper` process before recompiling so the `.exe` is not locked.
