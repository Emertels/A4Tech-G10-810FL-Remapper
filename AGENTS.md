# AGENTS.md — Guia Técnico de Arquitetura e Convenções (`v1.0.0`)

**Idiomas:** Português (`AGENTS.md`) | [English](AGENTS.en.md) | [README](README.md)

Referência técnica completa do projeto **A4Tech G10-810FL Remapper** para agentes de IA e contribuidores manterem compatibilidade com o protocolo HID do hardware e com o compilador nativo C# 5 (`csc.exe`).

---

## 1. Topologia USB / HID

- **Dispositivo**: A4Tech G10-810FL (nano receptor 2.4 GHz `RN-10B`, USB Composite Device)
- **VID / PID**: `VID_09DA&PID_054F` (`0x09DA` = A4Tech Co., Ltd.)
- **Interfaces**:
  - `MI_01`: Mouse HID padrão (`UsagePage=0x0001`, `Usage=0x0002`) — usado para medir Polling Rate real em Hz e registrar movimento opcional no log.
  - `MI_00&COL01`: Teclado HID (`UsagePage=0x0001`, `Usage=0x0006`) — usado pelo firmware para disparar `Win+R` → `www.win2.cn/g10` → `Enter`.
  - `MI_00&COL02`: System Controller HID
  - `MI_00&COL03`: Consumer Control HID (`UsagePage=0x000C`, `Usage=0x0001`)
  - `MI_00&COL04`: **Vendor-Defined HID** (`UsagePage=0xFFA0`, `Usage=0x00A5`)

---

## 2. Protocolo Proprietário (`MI_00&COL04`)

Input Reports de **9 bytes**, sem handshake prévio:

- **Evento de botão/scroll**: `<04> <CMD> <SUB> <BITMASK> 00 00 <STATUS> <EXTRA> <TAIL>`
  - Byte 0: `0x04` (Report ID)
  - Cabeçalhos observados conforme a taxa de relatório:
    - `04 44 30`: **125 Hz**
    - `04 41 2C`: **250 Hz**
    - `04 82 26`: **500 Hz**
  - Byte 3 (`<BITMASK>`):
    - `0x01`: Esquerdo
    - `0x02`: Direito
    - `0x04`: Meio (clique do scroll)
    - `0x08`: Botão lateral 1 (`XBUTTON1`)
    - `0x10`: Botão lateral 2 (`XBUTTON2`)
    - `0x40`: Botão ao lado do scroll (antecede a sequência `Win+R` → `www.win2.cn/g10` → `Enter` na `COL01`)
    - `0x80`: Botão abaixo do scroll (exclusivo da `COL04`, não aparece em `MI_01`)
- **Heartbeat / status ocioso**: `04 03 B0 D7 01 00 00 ...`
  - Alimenta `MarkMouseActivity()`; timer de presença roda a cada `500 ms` e marca *Em repouso / Desligado* após `4 s` sem pacotes.

> **ABNT2 & Macros antigas de EEPROM**:
> - A barra `/` enviada pelo firmware chega como `VK_OEM_2` (`0xBF`). Mantenha `0xBF` e `0xBA` na supressão do `WH_KEYBOARD_LL` e janela `LWin->R` adequada (~`105 ms`).
> - O clique do meio pode carregar macro `Alt+Esc` gravada em EEPROM (`Delay 64 ms`); `HiddenInputForm` aplica supressão seletiva e envio pareado `DOWN/UP` com `_delayedMidUpTimer` (`24 ms`).

---

## 3. Arquitetura (`A4TechG10Remapper.cs`)

| Classe | Responsabilidade |
| --- | --- |
| `Program` | Versão (`1.0.0`), instância única via `Mutex`, argumento `--silent`/`--minimized` para inicialização oculta e `EventWaitHandle` (`ShowEventName`) para reabrir configurações. |
| `ButtonConfig` | Persistência UTF-8 de `config.ini` (`BTN_*`, `SCROLL_UP/DOWN`, `SPEED_STEP`, `SPEED_CYCLE`, `SCROLL_LINES`, `HIDE_TRAY`, `NOTIFICATIONS`, `DPI_OSD`, `CLOSE_TO_TRAY`, `LANGUAGE`). |
| `I18n` / `LanguageOption` | Sistema de localização nativo em **10 idiomas** (em ordem alfabética: `de-DE`, `en-US`, `es-ES`, `fr-FR`, `it-IT`, `pt-BR`, `ru-RU`, `ja-JP`, `ko-KR`, `zh-CN`), com detecção automática de cultura do Windows e atualização ao vivo. |
| `ActionCatalog` / `ActionPreset` | Catálogo de presets (`DEFAULT`, cliques pareados, mídia, velocidade, atalhos, `F1–F12`) traduzidos via `I18n`. |
| `RemapperContext` | Gerencia `NotifyIcon`, menu escuro (`DarkColorTable`), presença (`500 ms` / `4 s`), `RefreshAllUiLanguages()`, `SettingsForm`, `LogForm`, `PollingRateForm`, `SpeedOsdForm` e `HiddenInputForm`. |
| `HiddenInputForm` | Janela oculta com **Raw Input** (`RIDEV_INPUTSINK`) em `0xFFA0:0x00A5` e `MI_01`, descoberta dinâmica de handles em `WM_INPUT`, hooks `WH_KEYBOARD_LL` / `WH_MOUSE_LL`, cálculo de Polling Rate (`_hzWindow`, 60 amostras) e auto-repetição (`420 ms` / `130 ms`). |
| `ActionExecutor` | Dispara ações via `keybd_event` (incluindo `GetScanCode` e `KEYEVENTF_EXTENDEDKEY` para mídia `0xAD`–`0xB3` + `SendModifiersOnly`), `mouse_event` e `SystemParametersInfo`. |
| `KeyRecorderFilter` | `IMessageFilter` (`WM_KEYDOWN`, `WM_SYSKEYDOWN`, `WM_KEYUP`) para captura fiel de combinações (`CTRL/SHIFT/ALT/WIN`, `F1–F24`, `PrintScreen`, `Pause`, ABNT2, `VK_XX`). |
| `WindowsMouseHelper` | Wrappers nativos Win32 para velocidade, rastro, precisão, *Snap To Default*, *Sonar*, *Vanish*, duplo clique e inversão Esq/Dir. |
| `CursorSchemeHelper` | Lê esquemas de **`HKCU\Control Panel\Cursors\Schemes`** e `HKLM\...\Cursors\Schemes`, aplicando via `SPI_SETCURSORS`. |
| `AutoStartHelper` | Gerencia `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\A4TechG10Remapper` com `--silent`. |
| `DwmThemeHelper` / `DarkColorTable` | Paleta escura (`#14181F` / `#191F29` / `#2AB2C2`), cantos arredondados reais no Windows 10/11 (`CreateRoundRectRgn` + DWM) e helpers `StyleAccentButton` / `DarkSelectControl` / `DarkNumericStepper` / `TealSlider`. |
| `SettingsForm` | UI sem borda com 3 abas (*Botões do Mouse*, *Mouse / Windows*, *Sobre / Dicas*), seletor compacto de idiomas (`LanguagePickerButton` / `LanguagePopup`), links em *Sobre / Dicas* (`AboutLinkButton` no estilo NocturneDock), realce ciano vs. laranja e salvamento automático. |
| `PollingRateForm` | Monitor ao vivo da taxa de relatório em Hz (localizado via `ApplyLanguage()`). |
| `LogForm` | Painel de log acoplável (`690x610`) com filtros *Mostrar heartbeat / scroll raw* e *Mostrar movimento* (localizado via `ApplyLanguage()`). |
| `SpeedOsdForm` | Mini-OSD flutuante, silencioso e click-through. |
| `NativeMethods` | Declarações P/Invoke (`user32.dll`, `kernel32.dll`, `dwmapi.dll`, `gdi32.dll`) e structs x64. |

---

## 4. Regras de Compilação (C# 5 / `csc.exe`)

Compilador alvo: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`

- **Não** use interpolação de strings (`$"..."`), `?.`, `??=`, `out var` ou *expression-bodied members* (`=>`).
- Mantenha zero dependências NuGet.
- Encerre o processo `A4TechG10Remapper` antes de recompilar para não travar o arquivo `.exe`.
