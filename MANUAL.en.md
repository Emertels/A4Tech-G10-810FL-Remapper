# Mini Manual — A4Tech G10-810FL Remapper `v1.0.0`

**Languages:** English (`MANUAL.en.md`) | [Português](MANUAL.md) | [README](README.en.md)

## 1. Launching the App
- Double-click **`A4TechG10Remapper.exe`**.
- Manual launch opens the Settings window directly (and creates `config.ini` on first run).
- When launched via Windows autostart (`--silent`), it starts **minimized to the system tray** near the clock.
- If **Hide tray icon** is enabled, run the `.exe` again to bring back the Settings window.

## 2. Remapping Buttons (`Botões do Mouse`)
- **Button beside scroll (`0x40`)**: automatically blocks the firmware's `win2.cn/g10` shortcut. In `DEFAULT`, executes **Double Left Click**.
- **Button below scroll (`0x80`)**: default **Alterar DPI** (`SPEED_CYCLE`, e.g. `800, 1000, 1200, 1600, 2000` mapped onto Windows' `1–20` pointer speed scale).
- **Side button 1 (`0x08`)** & **Side button 2 (`0x10`)**: bindable to Volume `+/-`, Back/Forward, or any shortcut (holding repeats smoothly for repeatable actions).
- **Middle click (`0x04`)**, **Left (`0x01`)**, **Right (`0x02`)**, and **Scroll Up/Down**: keep native behavior or bind custom actions.
- **UI Color Coding**:
  - **Cyan**: hardware origin default for that button.
  - **Orange**: custom binding.
- **Key Combo Recorder**: pick the target button, click the capture box, press your key or modifier combo (`F1–F24`, `CTRL`, `SHIFT`, `ALT`, `WIN`, `PrintScreen`, `Pause`, ABNT2, Numpad), and click **Aplicar**.

## 3. Windows Mouse Settings (`Mouse / Windows`)
- **Speed / Scroll / Double-click**: move the slider or edit numbers — applied and saved immediately.
- **Pointer options**: trails, enhance precision, snap to default button, hide while typing, locate with `CTRL`, and swap left/right buttons.
- **Notifications & Tray**:
  - **General notifications** and the silent **DPI/Speed OSD** are toggled independently.
  - **Start with Windows (in tray)** registers autostart with `--silent`.
  - Choose whether the **close button (`×`)** minimizes to tray or exits completely.
- **Cursor Schemes**: switch between built-in (`HKLM`) and user-installed (`HKCU`) cursor themes live.
- **Polling Rate Meter (Hz)**: opens the live USB polling rate monitor (`MI_01`).

## 4. `About / Tips` Tab & Languages
- Built-in quick reference for **DPI vs. monitor resolution**, **Polling Rate (125 / 250 / 500 Hz)**, **battery & RF signal tips**, **4-Way Scroll** (`Shift + wheel`), and program shortcut reminders.
- At the bottom of the tab, NocturneDock-style buttons link to **GitHub**, **YouTube**, **Discord**, and **Ko-fi**.
- Use the top-right language picker (e.g. **`PT-BR ▾`**) to switch the entire interface live across **10 languages** (saved as `LANGUAGE=` in `config.ini`): **Deutsch**, **English**, **Español**, **Français**, **Italiano**, **Português (BR)**, **Русский**, **日本語**, **한국어**, and **简体中文**.

## 5. Real-Time Log
- Click **Log em tempo real** to open the companion log panel beside Settings.
- Toggle **Mostrar heartbeat / scroll raw** to view idle packets (`04 03`) and raw scroll events.
- Toggle **Mostrar movimento** to inspect movement reports (`MI_01`).
- Use **Copiar Tudo** or **Limpar** as needed.

## 6. `config.ini`
- All changes auto-save to **`config.ini`** beside the executable.
- If edited manually, right-click the tray icon → **Recarregar config.ini**.
