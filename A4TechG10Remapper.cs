using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("A4Tech G10-810FL Remapper")]
[assembly: AssemblyDescription("Remapeador leve e utilitário nativo Windows para o mouse A4Tech G10-810FL")]
[assembly: AssemblyProduct("A4Tech G10-810FL Remapper")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

namespace A4TechG10Remapper
{
    internal static class Program
    {
        public const string AppVersion = "1.0.0";
        public const string TargetFilter = "VID_09DA&PID_054F";
        public static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string ConfigPath = Path.Combine(BaseDir, "config.ini");
        public const string ShowEventName = "A4Tech_G10_810FL_Remapper_ShowSettings";

        [STAThread]
        private static void Main(string[] args)
        {
            bool startHidden = false;
            if (args != null)
            {
                foreach (var a in args)
                {
                    if (a != null && (a.Equals("--silent", StringComparison.OrdinalIgnoreCase) || a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)))
                        startHidden = true;
                }
            }

            bool createdNew;
            using (var mutex = new System.Threading.Mutex(true, "A4Tech_G10_810FL_Remapper_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        NativeMethods.AllowSetForegroundWindow(-1);
                        using (var ev = System.Threading.EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            ev.Set();
                            return;
                        }
                    }
                    catch
                    {
                        I18n.CurrentCode = I18n.DetectSystemLanguage();
                        MessageBox.Show(
                            I18n.T("already_running"),
                            "A4Tech G10-810FL",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return;
                    }
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var ctx = new RemapperContext(startHidden);
                Application.Run(ctx);
            }
        }
    }

    internal class ButtonConfig
    {
        public string Button0x40 = "MUTE";         // Ao lado esquerdo do scroll
        public string Button0x80 = "SPEED_CYCLE";  // Abaixo do scroll
        public string Button0x08 = "DEFAULT";      // Lateral 1 (Voltar)
        public string Button0x10 = "DEFAULT";      // Lateral 2 (Avançar)
        public string Button0x04 = "DEFAULT";      // Clique do scroll (Meio)
        public string Button0x01 = "DEFAULT";      // Botão Esquerdo
        public string Button0x02 = "DEFAULT";      // Botão Direito
        public string ScrollUp = "DEFAULT";        // Scroll para cima
        public string ScrollDown = "DEFAULT";      // Scroll para baixo
        public int SpeedStep = 2;
        public string SpeedCycleValues = "800,1000,1200,1600,2000";
        public int ScrollLines = 0; // 0 = não alterar o padrão atual do Windows
        public bool HideTrayIcon = false;
        public bool ShowNotifications = true;
        public bool ShowDpiOsd = true;
        public bool CloseToTray = true;
        public string Language = "";

        public string GetAction(byte mask)
        {
            switch (mask)
            {
                case 0x40: return Button0x40;
                case 0x80: return Button0x80;
                case 0x08: return Button0x08;
                case 0x10: return Button0x10;
                case 0x04: return Button0x04;
                case 0x01: return Button0x01;
                case 0x02: return Button0x02;
                default: return "DEFAULT";
            }
        }

        public void SetAction(byte mask, string action)
        {
            if (string.IsNullOrWhiteSpace(action)) action = "DEFAULT";
            action = action.Trim();
            switch (mask)
            {
                case 0x40: Button0x40 = action; break;
                case 0x80: Button0x80 = action; break;
                case 0x08: Button0x08 = action; break;
                case 0x10: Button0x10 = action; break;
                case 0x04: Button0x04 = action; break;
                case 0x01: Button0x01 = action; break;
                case 0x02: Button0x02 = action; break;
            }
        }

        public static int DpiOrSpeedToSpeed(int val)
        {
            if (val <= 20) return Math.Max(1, val);
            if (val <= 800) return 6;
            if (val <= 1000) return 10;
            if (val <= 1200) return 12;
            if (val <= 1600) return 16;
            return 20;
        }

        public static int SpeedToDpi(int speed)
        {
            if (speed <= 6) return 800;
            if (speed <= 10) return 1000;
            if (speed <= 12) return 1200;
            if (speed <= 16) return 1600;
            return 2000;
        }

        public int[] GetCycleArray()
        {
            var list = new List<int>();
            if (!string.IsNullOrWhiteSpace(SpeedCycleValues))
            {
                foreach (var part in SpeedCycleValues.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int v;
                    if (int.TryParse(part.Trim(), out v))
                    {
                        list.Add(DpiOrSpeedToSpeed(v));
                    }
                }
            }
            if (list.Count == 0)
                return new[] { 6, 10, 12, 16, 20 };
            return list.ToArray();
        }

        public static ButtonConfig Load(string path)
        {
            var cfg = new ButtonConfig();
            cfg.Language = I18n.DetectSystemLanguage();
            if (!File.Exists(path))
            {
                I18n.CurrentCode = cfg.Language;
                cfg.Save(path);
                return cfg;
            }

            foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("["))
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string key = line.Substring(0, eq).Trim().ToUpperInvariant();
                string val = line.Substring(eq + 1).Trim();

                switch (key)
                {
                    case "BTN_SCROLL_LEFT_0X40":
                    case "0X40":
                        cfg.Button0x40 = val; break;
                    case "BTN_BELOW_SCROLL_0X80":
                    case "0X80":
                        cfg.Button0x80 = val; break;
                    case "BTN_SIDE1_0X08":
                    case "0X08":
                        cfg.Button0x08 = val; break;
                    case "BTN_SIDE2_0X10":
                    case "0X10":
                        cfg.Button0x10 = val; break;
                    case "BTN_MIDDLE_0X04":
                    case "0X04":
                        cfg.Button0x04 = val; break;
                    case "BTN_LEFT_0X01":
                    case "0X01":
                        cfg.Button0x01 = val; break;
                    case "BTN_RIGHT_0X02":
                    case "0X02":
                        cfg.Button0x02 = val; break;
                    case "SCROLL_UP":
                        cfg.ScrollUp = val; break;
                    case "SCROLL_DOWN":
                        cfg.ScrollDown = val; break;
                    case "SPEED_STEP":
                        int step;
                        if (int.TryParse(val, out step) && step >= 1 && step <= 10)
                            cfg.SpeedStep = step;
                        break;
                    case "SPEED_CYCLE":
                        cfg.SpeedCycleValues = val;
                        break;
                    case "SCROLL_LINES":
                        int lines;
                        if (int.TryParse(val, out lines) && lines >= 0 && lines <= 20)
                            cfg.ScrollLines = lines;
                        break;
                    case "HIDE_TRAY":
                        cfg.HideTrayIcon = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase) || val.Equals("sim", StringComparison.OrdinalIgnoreCase));
                        break;
                    case "NOTIFICATIONS":
                        cfg.ShowNotifications = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase) || val.Equals("sim", StringComparison.OrdinalIgnoreCase));
                        break;
                    case "DPI_OSD":
                        cfg.ShowDpiOsd = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase) || val.Equals("sim", StringComparison.OrdinalIgnoreCase));
                        break;
                    case "CLOSE_TO_TRAY":
                        cfg.CloseToTray = (val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase) || val.Equals("sim", StringComparison.OrdinalIgnoreCase));
                        break;
                    case "LANGUAGE":
                        cfg.Language = I18n.NormalizeCode(val);
                        break;
                }
            }
            if (string.IsNullOrWhiteSpace(cfg.Language))
                cfg.Language = I18n.DetectSystemLanguage();
            return cfg;
        }

        public void Save(string path)
        {
            string lang = I18n.NormalizeCode(Language);
            string prevLang = I18n.CurrentCode;
            I18n.CurrentCode = lang;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# ====================================================================");
                sb.AppendLine("# " + I18n.T("cfg_title") + " - A4Tech G10-810FL Remapper v" + Program.AppVersion);
                sb.AppendLine("# ====================================================================");
                sb.AppendLine("# " + I18n.T("cfg_device"));
                sb.AppendLine("# " + I18n.T("cfg_headers"));
                sb.AppendLine("#");
                sb.AppendLine("# " + I18n.T("cfg_how_to_use"));
                sb.AppendLine("#   - " + I18n.T("cfg_use_ui"));
                sb.AppendLine("#   - " + I18n.T("cfg_use_manual"));
                sb.AppendLine("#   - " + I18n.T("cfg_use_autosave"));
                sb.AppendLine("#");
                sb.AppendLine("# -------------------- " + I18n.T("cfg_sec_actions") + " --------------------");
                sb.AppendLine("# " + I18n.T("cfg_lbl_default"));
                sb.AppendLine("#   DEFAULT            -> " + I18n.T("cfg_act_default"));
                sb.AppendLine("#");
                sb.AppendLine("# " + I18n.T("cfg_lbl_clicks"));
                sb.AppendLine("#   LEFT_CLICK         -> " + I18n.T("cfg_act_left"));
                sb.AppendLine("#   RIGHT_CLICK        -> " + I18n.T("cfg_act_right"));
                sb.AppendLine("#   MIDDLE_CLICK       -> " + I18n.T("cfg_act_middle"));
                sb.AppendLine("#   DOUBLE_CLICK       -> " + I18n.T("cfg_act_double"));
                sb.AppendLine("#   BACK / FORWARD     -> " + I18n.T("cfg_act_backfwd"));
                sb.AppendLine("#");
                sb.AppendLine("# " + I18n.T("cfg_lbl_media"));
                sb.AppendLine("#   VOL_UP / VOL_DOWN  -> " + I18n.T("cfg_act_vol"));
                sb.AppendLine("#   MUTE               -> " + I18n.T("cfg_act_mute"));
                sb.AppendLine("#   PLAY_PAUSE         -> " + I18n.T("cfg_act_play"));
                sb.AppendLine("#   NEXT_TRACK         -> " + I18n.T("cfg_act_next"));
                sb.AppendLine("#   PREV_TRACK         -> " + I18n.T("cfg_act_prev"));
                sb.AppendLine("#");
                sb.AppendLine("# " + I18n.T("cfg_lbl_speed"));
                sb.AppendLine("#   SPEED_CYCLE        -> " + I18n.T("cfg_act_scycle"));
                sb.AppendLine("#   SPEED_UP           -> " + I18n.T("cfg_act_sup"));
                sb.AppendLine("#   SPEED_DOWN         -> " + I18n.T("cfg_act_sdown"));
                sb.AppendLine("#   SPEED_RESET        -> " + I18n.T("cfg_act_sreset"));
                sb.AppendLine("#");
                sb.AppendLine("# " + I18n.T("cfg_lbl_shortcuts"));
                sb.AppendLine("#   COPY / PASTE / CUT / UNDO / REDO / SELECT_ALL");
                sb.AppendLine("#   CLOSE_TAB / NEW_TAB / ALT_TAB / WIN_D / SCREENSHOT / TASK_MGR");
                sb.AppendLine("#   ENTER / ESC / SPACE / BACKSPACE / DELETE / TAB");
                sb.AppendLine("#   " + I18n.T("cfg_act_fkeys"));
                sb.AppendLine("#");
                sb.AppendLine("# " + I18n.T("cfg_lbl_custom"));
                sb.AppendLine("#   " + I18n.T("cfg_cust_mods"));
                sb.AppendLine("#   " + I18n.T("cfg_cust_ex"));
                sb.AppendLine("#   " + I18n.T("cfg_cust_extra"));
                sb.AppendLine("#");
                sb.AppendLine("# -------------------- " + I18n.T("cfg_sec_buttons") + " --------------------");
                sb.AppendLine("#   BTN_SCROLL_LEFT_0x40  -> " + I18n.T("cfg_b_40"));
                sb.AppendLine("#   BTN_BELOW_SCROLL_0x80 -> " + I18n.T("cfg_b_80"));
                sb.AppendLine("#   BTN_SIDE1_0x08        -> " + I18n.T("cfg_b_08"));
                sb.AppendLine("#   BTN_SIDE2_0x10        -> " + I18n.T("cfg_b_10"));
                sb.AppendLine("#   BTN_MIDDLE_0x04       -> " + I18n.T("cfg_b_04"));
                sb.AppendLine("#   BTN_LEFT_0x01         -> " + I18n.T("cfg_b_01"));
                sb.AppendLine("#   BTN_RIGHT_0x02        -> " + I18n.T("cfg_b_02"));
                sb.AppendLine("#   SCROLL_UP             -> " + I18n.T("cfg_b_sup"));
                sb.AppendLine("#   SCROLL_DOWN           -> " + I18n.T("cfg_b_sdown"));
                sb.AppendLine("# ====================================================================");
                sb.AppendLine();
                sb.AppendLine("[Buttons]");
                sb.AppendLine("BTN_SCROLL_LEFT_0x40=" + Button0x40);
                sb.AppendLine("BTN_BELOW_SCROLL_0x80=" + Button0x80);
                sb.AppendLine("BTN_SIDE1_0x08=" + Button0x08);
                sb.AppendLine("BTN_SIDE2_0x10=" + Button0x10);
                sb.AppendLine("BTN_MIDDLE_0x04=" + Button0x04);
                sb.AppendLine("BTN_LEFT_0x01=" + Button0x01);
                sb.AppendLine("BTN_RIGHT_0x02=" + Button0x02);
                sb.AppendLine("SCROLL_UP=" + ScrollUp);
                sb.AppendLine("SCROLL_DOWN=" + ScrollDown);
                sb.AppendLine();
                sb.AppendLine("# -------------------- " + I18n.T("cfg_sec_speed") + " --------------------");
                sb.AppendLine("#   SPEED_STEP    -> " + I18n.T("cfg_m_step"));
                sb.AppendLine("#   SPEED_CYCLE   -> " + I18n.T("cfg_m_cycle"));
                sb.AppendLine("#   SCROLL_LINES  -> " + I18n.T("cfg_m_scroll"));
                sb.AppendLine("#   HIDE_TRAY     -> " + I18n.T("cfg_m_tray"));
                sb.AppendLine("#   NOTIFICATIONS -> " + I18n.T("cfg_m_notify"));
                sb.AppendLine("#   DPI_OSD       -> " + I18n.T("cfg_m_osd"));
                sb.AppendLine("#   CLOSE_TO_TRAY -> " + I18n.T("cfg_m_close"));
                sb.AppendLine("#   LANGUAGE      -> " + I18n.T("cfg_m_lang"));
                sb.AppendLine("[MouseSpeed]");
                sb.AppendLine("SPEED_STEP=" + SpeedStep);
                sb.AppendLine("SPEED_CYCLE=" + SpeedCycleValues);
                sb.AppendLine("SCROLL_LINES=" + ScrollLines);
                sb.AppendLine("HIDE_TRAY=" + (HideTrayIcon ? "true" : "false"));
                sb.AppendLine("NOTIFICATIONS=" + (ShowNotifications ? "true" : "false"));
                sb.AppendLine("DPI_OSD=" + (ShowDpiOsd ? "true" : "false"));
                sb.AppendLine("CLOSE_TO_TRAY=" + (CloseToTray ? "true" : "false"));
                sb.AppendLine("LANGUAGE=" + lang);
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            finally
            {
                I18n.CurrentCode = prevLang;
            }
        }
    }

    internal class ActionPreset
    {
        public string Code;
        public string Label;
        public string OverrideKey;
        public bool IsCustom;
        public ActionPreset(string code, string label) { Code = code; Label = label; }
        public ActionPreset(string code, string overrideKey, bool isCustom) { Code = code; OverrideKey = overrideKey; IsCustom = isCustom; }
        public override string ToString()
        {
            if (!string.IsNullOrEmpty(OverrideKey))
                return I18n.T(OverrideKey);
            if (IsCustom)
                return I18n.T("custom_prefix") + Code;
            return ActionCatalog.GetDisplayName(Code);
        }
    }

    internal static class ActionCatalog
    {
        public static readonly ActionPreset[] Presets = new[]
        {
            new ActionPreset("DEFAULT", "Padrão do mouse (sem alterar)"),
            new ActionPreset("VOL_UP", "Volume +"),
            new ActionPreset("VOL_DOWN", "Volume -"),
            new ActionPreset("MUTE", "Volume Mudo / Desmutar"),
            new ActionPreset("PLAY_PAUSE", "Mídia: Play / Pause"),
            new ActionPreset("NEXT_TRACK", "Mídia: Próxima faixa"),
            new ActionPreset("PREV_TRACK", "Mídia: Faixa anterior"),
            new ActionPreset("SPEED_CYCLE", "Alterar DPI"),
            new ActionPreset("SPEED_UP", "Mouse: Aumentar Velocidade"),
            new ActionPreset("SPEED_DOWN", "Mouse: Diminuir Velocidade"),
            new ActionPreset("SPEED_RESET", "Mouse: Velocidade Padrão (10)"),
            new ActionPreset("DOUBLE_CLICK", "Mouse: Duplo Clique Esquerdo"),
            new ActionPreset("LEFT_CLICK", "Mouse: Clique Esquerdo"),
            new ActionPreset("RIGHT_CLICK", "Mouse: Clique Direito"),
            new ActionPreset("MIDDLE_CLICK", "Mouse: Clique do Scroll (Meio)"),
            new ActionPreset("BACK", "Mouse: Voltar"),
            new ActionPreset("FORWARD", "Mouse: Avançar"),
            new ActionPreset("COPY", "Teclado: Copiar (Ctrl+C)"),
            new ActionPreset("PASTE", "Teclado: Colar (Ctrl+V)"),
            new ActionPreset("CUT", "Teclado: Recortar (Ctrl+X)"),
            new ActionPreset("UNDO", "Teclado: Desfazer (Ctrl+Z)"),
            new ActionPreset("REDO", "Teclado: Refazer (Ctrl+Y)"),
            new ActionPreset("SELECT_ALL", "Teclado: Selecionar Tudo (Ctrl+A)"),
            new ActionPreset("CLOSE_TAB", "Atalho: Fechar Aba (Ctrl+W)"),
            new ActionPreset("NEW_TAB", "Atalho: Nova Aba (Ctrl+T)"),
            new ActionPreset("ALT_TAB", "Atalho: Alternar Janela (Alt+Tab)"),
            new ActionPreset("WIN_D", "Atalho: Área de Trabalho (Win+D)"),
            new ActionPreset("SCREENSHOT", "Atalho: Captura de Tela (Win+Shift+S)"),
            new ActionPreset("TASK_MGR", "Atalho: Gerenciador de Tarefas (Ctrl+Shift+Esc)"),
            new ActionPreset("ENTER", "Tecla: Enter"),
            new ActionPreset("ESC", "Tecla: Esc"),
            new ActionPreset("SPACE", "Tecla: Espaço"),
            new ActionPreset("BACKSPACE", "Tecla: Backspace"),
            new ActionPreset("DELETE", "Tecla: Delete"),
            new ActionPreset("TAB", "Tecla: Tab"),
            new ActionPreset("F1", "Tecla: F1 (Ajuda)"),
            new ActionPreset("F2", "Tecla: F2 (Renomear)"),
            new ActionPreset("F3", "Tecla: F3 (Pesquisar)"),
            new ActionPreset("F4", "Tecla: F4"),
            new ActionPreset("F5", "Tecla: F5 (Atualizar)"),
            new ActionPreset("F6", "Tecla: F6"),
            new ActionPreset("F7", "Tecla: F7"),
            new ActionPreset("F8", "Tecla: F8"),
            new ActionPreset("F9", "Tecla: F9"),
            new ActionPreset("F10", "Tecla: F10 (Menu)"),
            new ActionPreset("F11", "Tecla: F11 (Tela cheia)"),
            new ActionPreset("F12", "Tecla: F12 (DevTools)")
        };

        public static bool IsBuiltIn(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;
            foreach (var p in Presets)
                if (p.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static string GetDisplayName(string code)
        {
            foreach (var p in Presets)
                if (p.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
                    return I18n.GetActionLabel(p.Code, p.Label);
            return I18n.T("custom_prefix") + code;
        }
    }

    internal class LanguageOption
    {
        public string Code;
        public string ShortCode;
        public string Name;
        public LanguageOption(string code, string shortCode, string name) { Code = code; ShortCode = shortCode; Name = name; }
        public override string ToString() { return Name; }
    }

    internal static class I18n
    {
        public static readonly LanguageOption[] Supported = new[]
        {
            new LanguageOption("de-DE", "DE", "Deutsch"),
            new LanguageOption("en-US", "EN", "English"),
            new LanguageOption("es-ES", "ES", "Español"),
            new LanguageOption("fr-FR", "FR", "Français"),
            new LanguageOption("it-IT", "IT", "Italiano"),
            new LanguageOption("pt-BR", "PT-BR", "Português (BR)"),
            new LanguageOption("ru-RU", "RU", "Русский"),
            new LanguageOption("ja-JP", "JA", "日本語"),
            new LanguageOption("ko-KR", "KO", "한국어"),
            new LanguageOption("zh-CN", "ZH", "简体中文")
        };

        private static readonly string[] Codes = { "pt-BR", "en-US", "es-ES", "fr-FR", "de-DE", "it-IT", "ja-JP", "ko-KR", "zh-CN", "ru-RU" };
        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        public static string CurrentCode = "pt-BR";

        static I18n()
        {
            // General & Tray
            Add("already_running",
                "O A4Tech G10-810FL Remapper já está rodando em segundo plano.",
                "A4Tech G10-810FL Remapper is already running in the background.",
                "A4Tech G10-810FL Remapper ya se está ejecutando en segundo plano.",
                "A4Tech G10-810FL Remapper est déjà en cours d'exécution en arrière-plan.",
                "A4Tech G10-810FL Remapper läuft bereits im Hintergrund.",
                "A4Tech G10-810FL Remapper è già in esecuzione in background.",
                "A4Tech G10-810FL Remapper は既にバックグラウンドで実行中です。",
                "A4Tech G10-810FL Remapper가 이미 백그라운드에서 실행 중입니다.",
                "A4Tech G10-810FL Remapper 已在后台运行。",
                "A4Tech G10-810FL Remapper уже запущен в фоновом режиме.");

            Add("tray_waiting",
                "A4Tech G10-810FL (Aguardando sinal)",
                "A4Tech G10-810FL (Waiting for signal)",
                "A4Tech G10-810FL (Esperando señal)",
                "A4Tech G10-810FL (En attente de signal)",
                "A4Tech G10-810FL (Warte auf Signal)",
                "A4Tech G10-810FL (In attesa di segnale)",
                "A4Tech G10-810FL (信号待機中)",
                "A4Tech G10-810FL (신호 대기 중)",
                "A4Tech G10-810FL (等待信号)",
                "A4Tech G10-810FL (Ожидание сигнала)");

            Add("tray_cfg_buttons",
                "Configurar Botões...", "Configure Buttons...", "Configurar Botones...", "Configurer les boutons...",
                "Tasten konfigurieren...", "Configura Pulsanti...", "ボタン設定...", "버튼 설정...", "配置按键...", "Настройка кнопок...");

            Add("tray_open_log",
                "Ver Log em tempo real...", "View Real-Time Log...", "Ver Registro en Tiempo Real...", "Voir le journal en temps réel...",
                "Echtzeit-Protokoll anzeigen...", "Visualizza Log in tempo reale...", "リアルタイムログを表示...", "실시간 로그 보기...", "查看实时日志...", "Журнал в реальном времени...");

            Add("tray_polling",
                "Medidor de Polling Rate (Hz)...", "Polling Rate Meter (Hz)...", "Medidor de Tasa de Sondeo (Hz)...", "Mesureur de Polling Rate (Hz)...",
                "Polling-Rate-Messer (Hz)...", "Misuratore Polling Rate (Hz)...", "ポーリングレート計測 (Hz)...", "폴링 레이트 측정기 (Hz)...", "轮询率测试 (Hz)...", "Измеритель частоты опроса (Hz)...");

            Add("tray_reload",
                "Recarregar config.ini", "Reload config.ini", "Recargar config.ini", "Recharger config.ini",
                "config.ini neu laden", "Ricarica config.ini", "config.ini を再読み込み", "config.ini 다시 불러오기", "重新加载 config.ini", "Перезагрузить config.ini");

            Add("tray_open_dir",
                "Abrir pasta do programa", "Open Program Folder", "Abrir carpeta del programa", "Ouvrir le dossier du programme",
                "Programmordner öffnen", "Apri cartella del programma", "プログラムフォルダを開く", "프로그램 폴더 열기", "打开程序文件夹", "Открыть папку программы");

            Add("tray_pause",
                "Pausar remapeamento", "Pause Remapping", "Pausar reasignación", "Mettre le remappage en pause",
                "Neubelegung pausieren", "Metti in pausa rimappatura", "リマップを一時停止", "리매핑 일시 중지", "暂停按键映射", "Приостановить переназначение");

            Add("tray_resume",
                "Retomar remapeamento", "Resume Remapping", "Reanudar reasignación", "Reprendre le remappage",
                "Neubelegung fortsetzen", "Riprendi rimappatura", "リマップを再開", "리매핑 재개", "恢复按键映射", "Возобновить переназначение");

            Add("tray_dpi_osd",
                "Mostrar aviso de DPI/Vel", "Show DPI/Speed OSD", "Mostrar aviso de DPI/Vel", "Afficher l'OSD DPI/Vitesse",
                "DPI/Tempo-OSD anzeigen", "Mostra avviso DPI/Velocità", "DPI/速度 OSD を表示", "DPI/속도 OSD 표시", "显示 DPI/速度浮窗", "Показывать экранный индикатор DPI");

            Add("tray_autostart",
                "Iniciar com o Windows", "Start with Windows", "Iniciar con Windows", "Démarrer avec Windows",
                "Mit Windows starten", "Avvia con Windows", "Windows 起動時に実行", "Windows 시작 시 자동 실행", "随 Windows 启动", "Запускать вместе с Windows");

            Add("tray_hide",
                "Ocultar ícone da bandeja", "Hide Tray Icon", "Ocultar icono de la bandeja", "Masquer l'icône de la barre",
                "Taskleistensymbol ausblenden", "Nascondi icona nell'area di notifica", "トレイアイコンを隠す", "트레이 아이콘 숨기기", "隐藏托盘图标", "Скрыть значок в трее");

            Add("tray_exit",
                "Sair", "Exit", "Salir", "Quitter", "Beenden", "Esci", "終了", "종료", "退出", "Выход");

            Add("notify_connected",
                "A4Tech G10-810FL conectado! Clique duas vezes no ícone para configurar os botões.",
                "A4Tech G10-810FL connected! Double-click the tray icon to configure buttons.",
                "¡A4Tech G10-810FL conectado! Haz doble clic en el icono para configurar botones.",
                "A4Tech G10-810FL connecté ! Double-cliquez sur l'icône pour configurer les boutons.",
                "A4Tech G10-810FL verbunden! Doppelklicken Sie auf das Symbol zum Konfigurieren.",
                "A4Tech G10-810FL connesso! Fai doppio clic sull'icona per configurare i pulsanti.",
                "A4Tech G10-810FL 接続完了！トレイアイコンをダブルクリックして設定できます。",
                "A4Tech G10-810FL 연결됨! 아이콘을 두 번 클릭하여 버튼을 설정하세요.",
                "A4Tech G10-810FL 已连接！双击托盘图标可配置按键。",
                "A4Tech G10-810FL подключен! Дважды щелкните значок для настройки кнопок.");

            Add("notify_not_found",
                "Receptor A4Tech G10-810FL não encontrado. Conecte o USB e reinicie o programa.",
                "A4Tech G10-810FL receiver not found. Plug in the USB receiver and restart.",
                "Receptor A4Tech G10-810FL no encontrado. Conecta el USB y reinicia el programa.",
                "Récepteur A4Tech G10-810FL introuvable. Branchez l'USB et redémarrez.",
                "A4Tech G10-810FL-Empfänger nicht gefunden. USB einstecken und neu starten.",
                "Ricevitore A4Tech G10-810FL non trovato. Collega l'USB e riavvia.",
                "A4Tech G10-810FL レシーバーが見つかりません。USBを接続して再起動してください。",
                "A4Tech G10-810FL 수신기를 찾을 수 없습니다. USB를 연결하고 다시 시작하세요.",
                "未找到 A4Tech G10-810FL 接收器。请插好 USB 后重启程序。",
                "Приемник A4Tech G10-810FL не найден. Подключите USB и перезапустите программу.");

            Add("notify_saved",
                "Configuração salva e aplicada!", "Settings saved and applied!", "¡Configuración guardada y aplicada!",
                "Configuration enregistrée et appliquée !", "Einstellungen gespeichert und angewendet!",
                "Configurazione salvata e applicata!", "設定を保存して適用しました！", "설정이 저장되고 적용되었습니다!",
                "配置已保存并生效！", "Настройки сохранены и применены!");

            Add("notify_reloaded",
                "config.ini recarregado.", "config.ini reloaded.", "config.ini recargado.", "config.ini rechargé.",
                "config.ini neu geladen.", "config.ini ricaricato.", "config.ini を再読み込みしました。", "config.ini를 다시 불러왔습니다.",
                "已重新加载 config.ini。", "config.ini перезагружен.");

            Add("status_disconnected",
                "A4Tech G10-810FL (Receptor desconectado)", "A4Tech G10-810FL (Receiver disconnected)",
                "A4Tech G10-810FL (Receptor desconectado)", "A4Tech G10-810FL (Récepteur déconnecté)",
                "A4Tech G10-810FL (Empfänger getrennt)", "A4Tech G10-810FL (Ricevitore disconnesso)",
                "A4Tech G10-810FL (レシーバー未接続)", "A4Tech G10-810FL (수신기 연결 해제됨)",
                "A4Tech G10-810FL (接收器已断开)", "A4Tech G10-810FL (Приемник отключен)");

            Add("tray_disconnected",
                "A4Tech G10-810FL (Desconectado)", "A4Tech G10-810FL (Disconnected)",
                "A4Tech G10-810FL (Desconectado)", "A4Tech G10-810FL (Déconnecté)",
                "A4Tech G10-810FL (Getrennt)", "A4Tech G10-810FL (Disconnesso)",
                "A4Tech G10-810FL (未接続)", "A4Tech G10-810FL (연결 끊김)",
                "A4Tech G10-810FL (已断开)", "A4Tech G10-810FL (Отключен)");

            Add("status_paused",
                "A4Tech G10-810FL (Pausado)", "A4Tech G10-810FL (Paused)", "A4Tech G10-810FL (Pausado)",
                "A4Tech G10-810FL (En pause)", "A4Tech G10-810FL (Pausiert)", "A4Tech G10-810FL (In pausa)",
                "A4Tech G10-810FL (一時停止中)", "A4Tech G10-810FL (일시 중지됨)", "A4Tech G10-810FL (已暂停)", "A4Tech G10-810FL (На паузе)");

            Add("status_active",
                "A4Tech G10-810FL Ativo", "A4Tech G10-810FL Active", "A4Tech G10-810FL Activo",
                "A4Tech G10-810FL Actif", "A4Tech G10-810FL Aktiv", "A4Tech G10-810FL Attivo",
                "A4Tech G10-810FL アクティブ", "A4Tech G10-810FL 활성", "A4Tech G10-810FL 活跃", "A4Tech G10-810FL Активен");

            Add("status_idle",
                "A4Tech G10-810FL (Em repouso / Desligado)", "A4Tech G10-810FL (Idle / Off)",
                "A4Tech G10-810FL (En reposo / Apagado)", "A4Tech G10-810FL (Inactif / Éteint)",
                "A4Tech G10-810FL (Ruhezustand / Aus)", "A4Tech G10-810FL (Inattivo / Spento)",
                "A4Tech G10-810FL (待機 / 電源オフ)", "A4Tech G10-810FL (대기 / 꺼짐)", "A4Tech G10-810FL (休眠 / 已关闭)", "A4Tech G10-810FL (Ожидание / Выкл)");

            Add("tray_idle",
                "A4Tech G10-810FL (Em repouso)", "A4Tech G10-810FL (Idle)", "A4Tech G10-810FL (En reposo)",
                "A4Tech G10-810FL (Inactif)", "A4Tech G10-810FL (Inaktiv)", "A4Tech G10-810FL (Inattivo)",
                "A4Tech G10-810FL (待機中)", "A4Tech G10-810FL (대기 중)", "A4Tech G10-810FL (休眠)", "A4Tech G10-810FL (Ожидание)");

            // Tabs & SettingsForm Footer
            Add("tab_buttons", "Botões do Mouse", "Mouse Buttons", "Botones del Ratón", "Boutons de la souris",
                "Maustasten", "Pulsanti del Mouse", "マウスボタン", "마우스 버튼", "鼠标按键", "Кнопки мыши");

            Add("tab_win", "Mouse / Windows", "Mouse / Windows", "Ratón / Windows", "Souris / Windows",
                "Maus / Windows", "Mouse / Windows", "マウス / Windows", "마우스 / Windows", "鼠标 / Windows", "Мышь / Windows");

            Add("tab_about", "Sobre / Dicas", "About / Tips", "Acerca de / Consejos", "À propos / Astuces",
                "Über / Tipps", "Info / Consigli", "概要 / ヒント", "정보 / 팁", "关于 / 技巧", "О программе / Советы");

            Add("status_auto",
                "As alterações são aplicadas automaticamente", "Changes are applied automatically",
                "Los cambios se aplican automáticamente", "Les modifications sont appliquées automatiquement",
                "Änderungen werden automatisch übernommen", "Le modifiche vengono applicate automaticamente",
                "変更は自動的に適用されます", "변경 사항이 자동으로 적용됩니다", "更改会自动生效", "Изменения применяются автоматически");

            Add("status_saved_at",
                "Salvo automaticamente ({0})", "Auto-saved ({0})", "Guardado automáticamente ({0})",
                "Enregistré auto ({0})", "Automatisch gespeichert ({0})", "Salvato automaticamente ({0})",
                "自動保存 ({0})", "자동 저장됨 ({0})", "自动保存 ({0})", "Автосохранено ({0})");

            Add("status_cursor_changed",
                "Cursor alterado: {0}", "Cursor changed: {0}", "Cursor cambiado: {0}",
                "Curseur modifié : {0}", "Cursor geändert: {0}", "Cursore modificato: {0}",
                "カーソル変更: {0}", "커서 변경됨: {0}", "指针方案已更改: {0}", "Курсор изменен: {0}");

            Add("btn_exit", "Encerrar", "Exit", "Cerrar", "Quitter", "Beenden", "Chiudi", "終了", "종료", "退出", "Выход");
            Add("btn_log", "Log em tempo real", "Real-Time Log", "Registro en Vivo", "Journal en Direct",
                "Echtzeit-Log", "Log Live", "リアルタイムログ", "실시간 로그", "实时日志", "Лог реального времени");

            // Tab 1: Mouse Buttons
            Add("grp_custom",
                "Combinação de teclas personalizada", "Custom Key Combination", "Combinación de teclas personalizada",
                "Combinaison de touches personnalisée", "Benutzerdefinierte Tastenkombination", "Combinazione di tasti personalizzata",
                "カスタムキーの組み合わせ", "사용자 지정 키 조합", "自定义组合键", "Собственная комбинация клавиш");

            Add("btn_clear", "Limpar", "Clear", "Limpiar", "Effacer", "Leeren", "Pulisci", "クリア", "지우기", "清除", "Очистить");
            Add("btn_apply", "Aplicar", "Apply", "Aplicar", "Appliquer", "Anwenden", "Applica", "適用", "적용", "应用", "Применить");
            Add("code_prefix", "Código: {0}", "Code: {0}", "Código: {0}", "Code : {0}", "Code: {0}", "Codice: {0}", "コード: {0}", "코드: {0}", "键码: {0}", "Код: {0}");
            Add("rec_prompt",
                "Clique aqui e pressione...", "Click here and press...", "Haz clic aquí y pulsa...",
                "Cliquez ici et appuyez...", "Hier klicken und drücken...", "Clicca qui e premi...",
                "ここをクリックしてキー入力...", "여기를 클릭하고 키를 누르세요...", "点击此处并按下按键...", "Нажмите здесь и введите клавишу...");
            Add("rec_listening",
                "Pressione a tecla/atalho...", "Press key or shortcut...", "Pulsa la tecla o atajo...",
                "Appuyez sur une touche...", "Taste/Kürzel drücken...", "Premi tasto o scorciatoia...",
                "キー／ショートカットを入力...", "키 또는 단축키 입력...", "请按下按键或组合键...", "Нажмите клавишу или сочетание...");

            Add("lbl_choose_action",
                "Escolha a ação de cada botão (use ↑/↓ para navegar e Enter ou clique para confirmar):",
                "Choose the action for each button (use ↑/↓ to navigate and Enter or click to confirm):",
                "Elige la acción de cada botón (usa ↑/↓ para navegar y Enter o clic para confirmar):",
                "Choisissez l'action de chaque bouton (↑/↓ pour naviguer, Entrée ou clic pour valider) :",
                "Aktion je Taste wählen (↑/↓ zur Navigation, Enter oder Klick zum Bestätigen):",
                "Scegli l'azione di ogni pulsante (↑/↓ per navigare e Invio o clic per confermare):",
                "各ボタンの動作を選択（↑/↓で移動、Enterまたはクリックで確定）:",
                "각 버튼의 동작을 선택하세요 (↑/↓로 이동 후 Enter 또는 클릭):",
                "选择每个按键的功能（使用 ↑/↓ 导航，按 Enter 或点击确认）：",
                "Выберите действие для каждой кнопки (↑/↓ для выбора, Enter или клик для подтверждения):");

            Add("btn_0x40", "Botão ao lado do scroll (0x40)", "Button next to scroll (0x40)", "Botón junto al scroll (0x40)", "Bouton près de la molette (0x40)",
                "Taste neben Scrollrad (0x40)", "Tasto accanto allo scroll (0x40)", "スクロール横ボタン (0x40)", "스크롤 옆 버튼 (0x40)", "滚轮旁按键 (0x40)", "Кнопка рядом с колесом (0x40)");
            Add("btn_0x80", "Botão abaixo do scroll (0x80)", "Button below scroll (0x80)", "Botón bajo el scroll (0x80)", "Bouton sous la molette (0x80)",
                "Taste unter Scrollrad (0x80)", "Tasto sotto lo scroll (0x80)", "スクロール下ボタン (0x80)", "스크롤 아래 버튼 (0x80)", "滚轮下方按键 (0x80)", "Кнопка под колесом (0x80)");
            Add("btn_0x08", "Botão lateral 1 (0x08)", "Side button 1 (0x08)", "Botón lateral 1 (0x08)", "Bouton latéral 1 (0x08)",
                "Seitentaste 1 (0x08)", "Pulsante laterale 1 (0x08)", "サイドボタン 1 (0x08)", "측면 버튼 1 (0x08)", "侧键 1 (0x08)", "Боковая кнопка 1 (0x08)");
            Add("btn_0x10", "Botão lateral 2 (0x10)", "Side button 2 (0x10)", "Botón lateral 2 (0x10)", "Bouton latéral 2 (0x10)",
                "Seitentaste 2 (0x10)", "Pulsante laterale 2 (0x10)", "サイドボタン 2 (0x10)", "측면 버튼 2 (0x10)", "侧键 2 (0x10)", "Боковая кнопка 2 (0x10)");
            Add("btn_0x04", "Clique do scroll (0x04)", "Scroll click (0x04)", "Clic del scroll (0x04)", "Clic molette (0x04)",
                "Mittelklick (0x04)", "Clic rotella (0x04)", "スクロールクリック (0x04)", "스크롤 클릭 (0x04)", "滚轮中键 (0x04)", "Нажатие колеса (0x04)");
            Add("btn_0x01", "Botão esquerdo (0x01)", "Left button (0x01)", "Botón izquierdo (0x01)", "Bouton gauche (0x01)",
                "Linke Taste (0x01)", "Tasto sinistro (0x01)", "左ボタン (0x01)", "왼쪽 버튼 (0x01)", "左键 (0x01)", "Левая кнопка (0x01)");
            Add("btn_0x02", "Botão direito (0x02)", "Right button (0x02)", "Botón derecho (0x02)", "Bouton droit (0x02)",
                "Rechte Taste (0x02)", "Tasto destro (0x02)", "右ボタン (0x02)", "오른쪽 버튼 (0x02)", "右键 (0x02)", "Правая кнопка (0x02)");
            Add("btn_sup", "Scroll para cima (+120)", "Scroll Up (+120)", "Scroll arriba (+120)", "Défilement haut (+120)",
                "Nach oben scrollen (+120)", "Scorri su (+120)", "上スクロール (+120)", "위로 스크롤 (+120)", "向上滚动 (+120)", "Прокрутка вверх (+120)");
            Add("btn_sdown", "Scroll para baixo (-120)", "Scroll Down (-120)", "Scroll abajo (-120)", "Défilement bas (-120)",
                "Nach unten scrollen (-120)", "Scorri giù (-120)", "下スクロール (-120)", "아래로 스크롤 (-120)", "向下滚动 (-120)", "Прокрутка вниз (-120)");

            Add("orig_0x40", "Duplo clique (padrão do mouse)", "Double click (mouse default)", "Doble clic (predet. del ratón)", "Double-clic (défaut souris)",
                "Doppelklick (Mausstandard)", "Doppio clic (predefinito mouse)", "ダブルクリック (標準)", "더블 클릭 (마우스 기본값)", "双击 (鼠标默认)", "Двойной клик (по умолч.)");
            Add("orig_0x80", "Alterar DPI (padrão do mouse)", "Change DPI (mouse default)", "Cambiar DPI (predet. del ratón)", "Changer DPI (défaut souris)",
                "DPI ändern (Mausstandard)", "Cambia DPI (predefinito mouse)", "DPI 切替 (標準)", "DPI 변경 (마우스 기본값)", "切换 DPI (鼠标默认)", "Смена DPI (по умолч.)");
            Add("orig_0x08", "Volume + (padrão do mouse)", "Volume + (mouse default)", "Volumen + (predet. del ratón)", "Volume + (défaut souris)",
                "Lauter + (Mausstandard)", "Volume + (predefinito mouse)", "音量 + (標準)", "볼륨 + (마우스 기본값)", "音量 + (鼠标默认)", "Громкость + (по умолч.)");
            Add("orig_0x10", "Volume - (padrão do mouse)", "Volume - (mouse default)", "Volumen - (predet. del ratón)", "Volume - (défaut souris)",
                "Leiser - (Mausstandard)", "Volume - (predefinito mouse)", "音量 - (標準)", "볼륨 - (마우스 기본값)", "音量 - (鼠标默认)", "Громкость - (по умолч.)");
            Add("orig_0x04", "Clique do scroll (padrão do mouse)", "Middle click (mouse default)", "Clic central (predet. del ratón)", "Clic molette (défaut souris)",
                "Mittelklick (Mausstandard)", "Clic rotella (predefinito mouse)", "中クリック (標準)", "휠 클릭 (마우스 기본값)", "中键点击 (鼠标默认)", "Клик колеса (по умолч.)");
            Add("orig_0x01", "Clique esquerdo (padrão do mouse)", "Left click (mouse default)", "Clic izquierdo (predet. del ratón)", "Clic gauche (défaut souris)",
                "Linksklick (Mausstandard)", "Clic sinistro (predefinito mouse)", "左クリック (標準)", "왼쪽 클릭 (마우스 기본값)", "左键点击 (鼠标默认)", "Левый клик (по умолч.)");
            Add("orig_0x02", "Clique direito (padrão do mouse)", "Right click (mouse default)", "Clic derecho (predet. del ratón)", "Clic droit (défaut souris)",
                "Rechtsklick (Mausstandard)", "Clic destro (predefinito mouse)", "右クリック (標準)", "오른쪽 클릭 (마우스 기본값)", "右键点击 (鼠标默认)", "Правый клик (по умолч.)");
            Add("orig_sup", "Rolar para cima (padrão do mouse)", "Scroll up (mouse default)", "Desplazar arriba (predet. ratón)", "Défiler vers le haut (défaut)",
                "Hochscrollen (Mausstandard)", "Scorri su (predefinito mouse)", "上スクロール (標準)", "위로 스크롤 (마우스 기본값)", "向上滚动 (鼠标默认)", "Прокрутка вверх (по умолч.)");
            Add("orig_sdown", "Rolar para baixo (padrão do mouse)", "Scroll down (mouse default)", "Desplazar abajo (predet. ratón)", "Défiler vers le bas (défaut)",
                "Runterscrollen (Mausstandard)", "Scorri giù (predefinito mouse)", "下スクロール (標準)", "아래로 스크롤 (마우스 기본값)", "向下滚动 (鼠标默认)", "Прокрутка вниз (по умолч.)");

            Add("tip_buttons",
                "Dica: o botão 0x40 já bloqueia o site win2.cn/g10. Segurar VOL+/VOL- repete de forma suave. Cuidado ao alterar o Botão Esquerdo.",
                "Tip: button 0x40 already blocks win2.cn/g10. Holding VOL+/VOL- repeats smoothly. Be careful when remapping the Left Button.",
                "Consejo: el botón 0x40 ya bloquea win2.cn/g10. Mantener VOL+/VOL- repite suavemente. Ten cuidado al cambiar el botón izquierdo.",
                "Astuce : le bouton 0x40 bloque déjà win2.cn/g10. Maintenir VOL+/VOL- répète en douceur. Prudence en modifiant le clic gauche.",
                "Tipp: Taste 0x40 blockiert bereits win2.cn/g10. Gedrücktes VOL+/VOL- wiederholt sanft. Vorsicht bei der linken Maustaste.",
                "Consiglio: il tasto 0x40 blocca già win2.cn/g10. Tenere premuto VOL+/VOL- ripete fluido. Attenzione a modificare il tasto sinistro.",
                "ヒント: 0x40 は win2.cn/g10 を自動ブロックします。VOL+/VOL- 長押しで連続調整可。左ボタン変更時はご注意ください。",
                "팁: 0x40 버튼은 win2.cn/g10을 자동 차단합니다. VOL+/VOL-를 길게 누르면 부드럽게 반복됩니다. 왼쪽 버튼 변경 시 주의하세요.",
                "提示：0x40 按键会自动拦截 win2.cn/g10。长按音量加/减可平滑连发。修改左键请谨慎。",
                "Совет: кнопка 0x40 блокирует win2.cn/g10. Удержание VOL+/VOL- работает плавно. Будьте осторожны с левой кнопкой.");

            Add("custom_prefix", "Personalizado: ", "Custom: ", "Personalizado: ", "Personnalisé : ",
                "Benutzerdefiniert: ", "Personalizzato: ", "カスタム: ", "사용자 지정: ", "自定义: ", "Свое: ");

            // ActionCatalog Presets
            Add("act_DEFAULT", "Padrão do mouse (sem alterar)", "Mouse default (unchanged)", "Predeterminado del ratón", "Par défaut (inchangé)",
                "Mausstandard (unverändert)", "Predefinito mouse (invariato)", "マウス標準 (変更なし)", "마우스 기본값 (변경 안 함)", "鼠标默认 (不更改)", "По умолчанию (не менять)");
            Add("act_VOL_UP", "Volume +", "Volume +", "Subir volumen +", "Volume +", "Lauter +", "Volume +", "音量 +", "볼륨 +", "音量 +", "Громкость +");
            Add("act_VOL_DOWN", "Volume -", "Volume -", "Bajar volumen -", "Volume -", "Leiser -", "Volume -", "音量 -", "볼륨 -", "音量 -", "Громкость -");
            Add("act_MUTE", "Volume Mudo / Desmutar", "Mute / Unmute", "Silenciar / Activar audio", "Muet / Rétablir",
                "Stumm / Ton an", "Muto / Attiva audio", "ミュート切替", "음소거 / 해제", "静音 / 取消静音", "Выкл / Вкл звук");
            Add("act_PLAY_PAUSE", "Mídia: Play / Pause", "Media: Play / Pause", "Multimedia: Reproducir / Pausa", "Média : Lecture / Pause",
                "Medien: Wiedergabe / Pause", "Media: Riproduci / Pausa", "メディア: 再生 / 一時停止", "미디어: 재생 / 일시 정지", "媒体: 播放 / 暂停", "Медиа: Воспр. / Пауза");
            Add("act_NEXT_TRACK", "Mídia: Próxima faixa", "Media: Next Track", "Multimedia: Pista siguiente", "Média : Piste suivante",
                "Medien: Nächster Titel", "Media: Traccia successiva", "メディア: 次のトラック", "미디어: 다음 트랙", "媒体: 下一曲", "Медиа: След. трек");
            Add("act_PREV_TRACK", "Mídia: Faixa anterior", "Media: Previous Track", "Multimedia: Pista anterior", "Média : Piste précédente",
                "Medien: Vorheriger Titel", "Media: Traccia precedente", "メディア: 前のトラック", "미디어: 이전 트랙", "媒体: 上一曲", "Медиа: Пред. трек");
            Add("act_SPEED_CYCLE", "Alterar DPI", "Cycle DPI", "Cambiar DPI", "Changer DPI", "DPI wechseln", "Cambia DPI", "DPI 切替", "DPI 변경", "切换 DPI", "Переключить DPI");
            Add("act_SPEED_UP", "Mouse: Aumentar Velocidade", "Mouse: Speed Up", "Ratón: Aumentar velocidad", "Souris : Augmenter vitesse",
                "Maus: Tempo erhöhen", "Mouse: Aumenta velocità", "マウス: 速度を上げる", "마우스: 속도 높이기", "鼠标: 提高速度", "Мышь: Быстрее");
            Add("act_SPEED_DOWN", "Mouse: Diminuir Velocidade", "Mouse: Speed Down", "Ratón: Reducir velocidad", "Souris : Réduire vitesse",
                "Maus: Tempo verringern", "Mouse: Riduci velocità", "マウス: 速度を下げる", "마우스: 속도 낮추기", "鼠标: 降低速度", "Мышь: Медленнее");
            Add("act_SPEED_RESET", "Mouse: Velocidade Padrão (10)", "Mouse: Default Speed (10)", "Ratón: Velocidad estándar (10)", "Souris : Vitesse par défaut (10)",
                "Maus: Standardtempo (10)", "Mouse: Velocità predefinita (10)", "マウス: 標準速度 (10)", "마우스: 기본 속도 (10)", "鼠标: 默认速度 (10)", "Мышь: Стандарт (10)");
            Add("act_DOUBLE_CLICK", "Mouse: Duplo Clique Esquerdo", "Mouse: Left Double-Click", "Ratón: Doble clic izquierdo", "Souris : Double-clic gauche",
                "Maus: Linker Doppelklick", "Mouse: Doppio clic sinistro", "マウス: 左ダブルクリック", "마우스: 왼쪽 더블 클릭", "鼠标: 左键双击", "Мышь: Двойной ЛКМ");
            Add("act_LEFT_CLICK", "Mouse: Clique Esquerdo", "Mouse: Left Click", "Ratón: Clic izquierdo", "Souris : Clic gauche",
                "Maus: Linksklick", "Mouse: Clic sinistro", "マウス: 左クリック", "마우스: 왼쪽 클릭", "鼠标: 左键点击", "Мышь: Левый клик");
            Add("act_RIGHT_CLICK", "Mouse: Clique Direito", "Mouse: Right Click", "Ratón: Clic derecho", "Souris : Clic droit",
                "Maus: Rechtsklick", "Mouse: Clic destro", "マウス: 右クリック", "마우스: 오른쪽 클릭", "鼠标: 右键点击", "Мышь: Правый клик");
            Add("act_MIDDLE_CLICK", "Mouse: Clique do Scroll (Meio)", "Mouse: Middle Click", "Ratón: Clic central", "Souris : Clic du milieu",
                "Maus: Mittelklick", "Mouse: Clic centrale", "マウス: 中クリック", "마우스: 휠(가운데) 클릭", "鼠标: 中键点击", "Мышь: Средний клик");
            Add("act_BACK", "Mouse: Voltar", "Mouse: Back", "Ratón: Atrás", "Souris : Précédent", "Maus: Zurück", "Mouse: Indietro", "マウス: 戻る", "마우스: 뒤로", "鼠标: 后退", "Мышь: Назад");
            Add("act_FORWARD", "Mouse: Avançar", "Mouse: Forward", "Ratón: Adelante", "Souris : Suivant", "Maus: Vorwärts", "Mouse: Avanti", "マウス: 進む", "마우스: 앞으로", "鼠标: 前进", "Мышь: Вперед");
            Add("act_COPY", "Teclado: Copiar (Ctrl+C)", "Keyboard: Copy (Ctrl+C)", "Teclado: Copiar (Ctrl+C)", "Clavier : Copier (Ctrl+C)",
                "Tastatur: Kopieren (Ctrl+C)", "Tastiera: Copia (Ctrl+C)", "キーボード: コピー (Ctrl+C)", "키보드: 복사 (Ctrl+C)", "键盘: 复制 (Ctrl+C)", "Клавиатура: Копировать (Ctrl+C)");
            Add("act_PASTE", "Teclado: Colar (Ctrl+V)", "Keyboard: Paste (Ctrl+V)", "Teclado: Pegar (Ctrl+V)", "Clavier : Coller (Ctrl+V)",
                "Tastatur: Einfügen (Ctrl+V)", "Tastiera: Incolla (Ctrl+V)", "キーボード: 貼り付け (Ctrl+V)", "키보드: 붙여넣기 (Ctrl+V)", "键盘: 粘贴 (Ctrl+V)", "Клавиатура: Вставить (Ctrl+V)");
            Add("act_CUT", "Teclado: Recortar (Ctrl+X)", "Keyboard: Cut (Ctrl+X)", "Teclado: Cortar (Ctrl+X)", "Clavier : Couper (Ctrl+X)",
                "Tastatur: Ausschneiden (Ctrl+X)", "Tastiera: Taglia (Ctrl+X)", "キーボード: 切り取り (Ctrl+X)", "키보드: 잘라내기 (Ctrl+X)", "键盘: 剪切 (Ctrl+X)", "Клавиатура: Вырезать (Ctrl+X)");
            Add("act_UNDO", "Teclado: Desfazer (Ctrl+Z)", "Keyboard: Undo (Ctrl+Z)", "Teclado: Deshacer (Ctrl+Z)", "Clavier : Annuler (Ctrl+Z)",
                "Tastatur: Rückgängig (Ctrl+Z)", "Tastiera: Annulla (Ctrl+Z)", "キーボード: 元に戻す (Ctrl+Z)", "키보드: 실행 취소 (Ctrl+Z)", "键盘: 撤销 (Ctrl+Z)", "Клавиатура: Отменить (Ctrl+Z)");
            Add("act_REDO", "Teclado: Refazer (Ctrl+Y)", "Keyboard: Redo (Ctrl+Y)", "Teclado: Rehacer (Ctrl+Y)", "Clavier : Rétablir (Ctrl+Y)",
                "Tastatur: Wiederholen (Ctrl+Y)", "Tastiera: Ripeti (Ctrl+Y)", "キーボード: やり直し (Ctrl+Y)", "키보드: 다시 실행 (Ctrl+Y)", "键盘: 重做 (Ctrl+Y)", "Клавиатура: Повторить (Ctrl+Y)");
            Add("act_SELECT_ALL", "Teclado: Selecionar Tudo (Ctrl+A)", "Keyboard: Select All (Ctrl+A)", "Teclado: Seleccionar todo (Ctrl+A)", "Clavier : Tout sélectionner (Ctrl+A)",
                "Tastatur: Alles auswählen (Ctrl+A)", "Tastiera: Seleziona tutto (Ctrl+A)", "キーボード: すべて選択 (Ctrl+A)", "키보드: 모두 선택 (Ctrl+A)", "键盘: 全选 (Ctrl+A)", "Клавиатура: Выбрать все (Ctrl+A)");
            Add("act_CLOSE_TAB", "Atalho: Fechar Aba (Ctrl+W)", "Shortcut: Close Tab (Ctrl+W)", "Atajo: Cerrar pestaña (Ctrl+W)", "Raccourci : Fermer onglet (Ctrl+W)",
                "Kürzel: Tab schließen (Ctrl+W)", "Scorciatoia: Chiudi scheda (Ctrl+W)", "ショートカット: タブを閉じる (Ctrl+W)", "단축키: 탭 닫기 (Ctrl+W)", "快捷键: 关闭标签页 (Ctrl+W)", "Сочетание: Закрыть вкладку (Ctrl+W)");
            Add("act_NEW_TAB", "Atalho: Nova Aba (Ctrl+T)", "Shortcut: New Tab (Ctrl+T)", "Atajo: Nueva pestaña (Ctrl+T)", "Raccourci : Nouvel onglet (Ctrl+T)",
                "Kürzel: Neuer Tab (Ctrl+T)", "Scorciatoia: Nuova scheda (Ctrl+T)", "ショートカット: 新しいタブ (Ctrl+T)", "단축키: 새 탭 (Ctrl+T)", "快捷键: 新建标签页 (Ctrl+T)", "Сочетание: Новая вкладка (Ctrl+T)");
            Add("act_ALT_TAB", "Atalho: Alternar Janela (Alt+Tab)", "Shortcut: Switch Window (Alt+Tab)", "Atajo: Cambiar ventana (Alt+Tab)", "Raccourci : Changer fenêtre (Alt+Tab)",
                "Kürzel: Fenster wechseln (Alt+Tab)", "Scorciatoia: Cambia finestra (Alt+Tab)", "ショートカット: ウィンドウ切替 (Alt+Tab)", "단축키: 창 전환 (Alt+Tab)", "快捷键: 切换窗口 (Alt+Tab)", "Сочетание: Сменить окно (Alt+Tab)");
            Add("act_WIN_D", "Atalho: Área de Trabalho (Win+D)", "Shortcut: Show Desktop (Win+D)", "Atajo: Escritorio (Win+D)", "Raccourci : Bureau (Win+D)",
                "Kürzel: Desktop anzeigen (Win+D)", "Scorciatoia: Mostra Desktop (Win+D)", "ショートカット: デスクトップ表示 (Win+D)", "단축키: 바탕 화면 보기 (Win+D)", "快捷键: 显示桌面 (Win+D)", "Сочетание: Рабочий стол (Win+D)");
            Add("act_SCREENSHOT", "Atalho: Captura de Tela (Win+Shift+S)", "Shortcut: Screenshot (Win+Shift+S)", "Atajo: Captura (Win+Shift+S)", "Raccourci : Capture (Win+Shift+S)",
                "Kürzel: Screenshot (Win+Shift+S)", "Scorciatoia: Cattura schermo (Win+Shift+S)", "ショートカット: スクリーンショット (Win+Shift+S)", "단축키: 스크린샷 (Win+Shift+S)", "快捷键: 截图 (Win+Shift+S)", "Сочетание: Скриншот (Win+Shift+S)");
            Add("act_TASK_MGR", "Atalho: Gerenciador de Tarefas (Ctrl+Shift+Esc)", "Shortcut: Task Manager (Ctrl+Shift+Esc)", "Atajo: Administrador de tareas (Ctrl+Shift+Esc)", "Raccourci : Gestionnaire des tâches (Ctrl+Shift+Esc)",
                "Kürzel: Task-Manager (Ctrl+Shift+Esc)", "Scorciatoia: Gestione attività (Ctrl+Shift+Esc)", "ショートカット: タスクマネージャー (Ctrl+Shift+Esc)", "단축키: 작업 관리자 (Ctrl+Shift+Esc)", "快捷键: 任务管理器 (Ctrl+Shift+Esc)", "Сочетание: Диспетчер задач (Ctrl+Shift+Esc)");
            Add("act_ENTER", "Tecla: Enter", "Key: Enter", "Tecla: Enter", "Touche : Entrée", "Taste: Enter", "Tasto: Invio", "キー: Enter", "키: Enter", "按键: Enter", "Клавиша: Enter");
            Add("act_ESC", "Tecla: Esc", "Key: Esc", "Tecla: Esc", "Touche : Échap", "Taste: Esc", "Tasto: Esc", "キー: Esc", "키: Esc", "按键: Esc", "Клавиша: Esc");
            Add("act_SPACE", "Tecla: Espaço", "Key: Space", "Tecla: Espacio", "Touche : Espace", "Taste: Leertaste", "Tasto: Spazio", "キー: Space", "키: Space", "按键: 空格", "Клавиша: Пробел");
            Add("act_BACKSPACE", "Tecla: Backspace", "Key: Backspace", "Tecla: Backspace", "Touche : Retour arrière", "Taste: Rücktaste", "Tasto: Backspace", "キー: Backspace", "키: Backspace", "按键: 退格", "Клавиша: Backspace");
            Add("act_DELETE", "Tecla: Delete", "Key: Delete", "Tecla: Suprimir", "Touche : Suppr", "Taste: Entf", "Tasto: Canc", "キー: Delete", "키: Delete", "按键: Delete", "Клавиша: Delete");
            Add("act_TAB", "Tecla: Tab", "Key: Tab", "Tecla: Tab", "Touche : Tab", "Taste: Tab", "Tasto: Tab", "キー: Tab", "키: Tab", "按键: Tab", "Клавиша: Tab");
            Add("act_F1", "Tecla: F1 (Ajuda)", "Key: F1 (Help)", "Tecla: F1 (Ayuda)", "Touche : F1 (Aide)", "Taste: F1 (Hilfe)", "Tasto: F1 (Aiuto)", "キー: F1 (ヘルプ)", "키: F1 (도움말)", "按键: F1 (帮助)", "Клавиша: F1 (Справка)");
            Add("act_F2", "Tecla: F2 (Renomear)", "Key: F2 (Rename)", "Tecla: F2 (Renombrar)", "Touche : F2 (Renommer)", "Taste: F2 (Umbenennen)", "Tasto: F2 (Rinomina)", "キー: F2 (名前変更)", "키: F2 (이름 바꾸기)", "按键: F2 (重命名)", "Клавиша: F2 (Переим.)");
            Add("act_F3", "Tecla: F3 (Pesquisar)", "Key: F3 (Search)", "Tecla: F3 (Buscar)", "Touche : F3 (Rechercher)", "Taste: F3 (Suchen)", "Tasto: F3 (Cerca)", "キー: F3 (検索)", "키: F3 (검색)", "按键: F3 (搜索)", "Клавиша: F3 (Поиск)");
            Add("act_F4", "Tecla: F4", "Key: F4", "Tecla: F4", "Touche : F4", "Taste: F4", "Tasto: F4", "キー: F4", "키: F4", "按键: F4", "Клавиша: F4");
            Add("act_F5", "Tecla: F5 (Atualizar)", "Key: F5 (Refresh)", "Tecla: F5 (Actualizar)", "Touche : F5 (Actualiser)", "Taste: F5 (Aktualisieren)", "Tasto: F5 (Aggiorna)", "キー: F5 (更新)", "키: F5 (새로 고침)", "按键: F5 (刷新)", "Клавиша: F5 (Обновить)");
            Add("act_F6", "Tecla: F6", "Key: F6", "Tecla: F6", "Touche : F6", "Taste: F6", "Tasto: F6", "キー: F6", "키: F6", "按键: F6", "Клавиша: F6");
            Add("act_F7", "Tecla: F7", "Key: F7", "Tecla: F7", "Touche : F7", "Taste: F7", "Tasto: F7", "キー: F7", "키: F7", "按键: F7", "Клавиша: F7");
            Add("act_F8", "Tecla: F8", "Key: F8", "Tecla: F8", "Touche : F8", "Taste: F8", "Tasto: F8", "キー: F8", "키: F8", "按键: F8", "Клавиша: F8");
            Add("act_F9", "Tecla: F9", "Key: F9", "Tecla: F9", "Touche : F9", "Taste: F9", "Tasto: F9", "キー: F9", "키: F9", "按键: F9", "Клавиша: F9");
            Add("act_F10", "Tecla: F10 (Menu)", "Key: F10 (Menu)", "Tecla: F10 (Menú)", "Touche : F10 (Menu)", "Taste: F10 (Menü)", "Tasto: F10 (Menu)", "キー: F10 (メニュー)", "키: F10 (메뉴)", "按键: F10 (菜单)", "Клавиша: F10 (Меню)");
            Add("act_F11", "Tecla: F11 (Tela cheia)", "Key: F11 (Fullscreen)", "Tecla: F11 (Pantalla completa)", "Touche : F11 (Plein écran)", "Taste: F11 (Vollbild)", "Tasto: F11 (Schermo intero)", "キー: F11 (全画面)", "키: F11 (전체 화면)", "按键: F11 (全屏)", "Клавиша: F11 (Полный экран)");
            Add("act_F12", "Tecla: F12 (DevTools)", "Key: F12 (DevTools)", "Tecla: F12 (DevTools)", "Touche : F12 (DevTools)", "Taste: F12 (DevTools)", "Tasto: F12 (DevTools)", "キー: F12 (開発者ツール)", "키: F12 (개발자 도구)", "按键: F12 (开发者工具)", "Клавиша: F12 (DevTools)");

            // Tab 2: Mouse / Windows
            Add("grp_speed",
                "Movimento e Scroll (nativo do Windows)", "Movement and Scroll (Windows native)", "Movimiento y Scroll (nativo de Windows)",
                "Mouvement et défilement (Windows natif)", "Bewegung und Scrollen (Windows nativ)", "Movimento e Scorrimento (nativo Windows)",
                "移動とスクロール (Windows 標準)", "이동 및 스크롤 (Windows 기본)", "移动与滚轮 (Windows 原生)", "Движение и прокрутка (Windows)");
            Add("lbl_speed", "Velocidade:", "Speed:", "Velocidad:", "Vitesse :", "Tempo:", "Velocità:", "速度:", "속도:", "指针速度:", "Скорость:");
            Add("lbl_slow", "Lenta", "Slow", "Lento", "Lent", "Langsam", "Lenta", "遅い", "느림", "慢", "Медленно");
            Add("lbl_fast", "Rápida", "Fast", "Rápido", "Rapide", "Schnell", "Veloce", "速い", "빠름", "快", "Быстро");
            Add("lbl_scroll_lines", "Linhas do Scroll:", "Scroll Lines:", "Líneas de Scroll:", "Lignes défilées :", "Scrollzeilen:", "Righe scorrimento:", "スクロール行数:", "스크롤 줄 수:", "滚动行数:", "Строк прокрутки:");
            Add("lbl_dbl_click", "Duplo clique (ms):", "Double-click (ms):", "Doble clic (ms):", "Double-clic (ms) :", "Doppelklick (ms):", "Doppio clic (ms):", "ダブルクリック(ms):", "더블 클릭(ms):", "双击间隔(ms):", "Двойной клик(мс):");
            Add("lbl_step", "Passo (+/-):", "Step (+/-):", "Paso (+/-):", "Pas (+/-) :", "Schritt (+/-):", "Passo (+/-):", "ステップ (+/-):", "단계 (+/-):", "步长 (+/-):", "Шаг (+/-):");
            Add("lbl_dpi_cycle", "Ciclo DPI (sim.):", "DPI Cycle (sim.):", "Ciclo DPI (sim.):", "Cycle DPI (sim.) :", "DPI-Zyklus (sim.):", "Ciclo DPI (sim.):", "DPIサイクル:", "DPI 순환:", "DPI 档位循环:", "Цикл DPI (сим.):");

            Add("grp_pointer",
                "Opções do Ponteiro (igual ao Windows)", "Pointer Options (Windows Control Panel)", "Opciones del puntero (como en Windows)",
                "Options du pointeur (comme Windows)", "Zeigeroptionen (wie Windows)", "Opzioni puntatore (come Windows)",
                "ポインター設定 (Windows互換)", "포인터 옵션 (Windows 제어판)", "指针选项 (与 Windows 同步)", "Параметры указателя (Windows)");
            Add("chk_trails", "Exibir rastro do ponteiro", "Display pointer trails", "Mostrar estela del puntero", "Afficher la trace du pointeur",
                "Mausspur anzeigen", "Mostra scia del puntatore", "ポインターの軌跡を表示", "포인터 자국 표시", "显示指针轨迹", "Отображать след указателя");
            Add("lbl_short", "Curto", "Short", "Corto", "Court", "Kurz", "Corta", "短い", "짧게", "短", "Короткий");
            Add("lbl_long", "Longo", "Long", "Largo", "Long", "Lang", "Lunga", "長い", "길게", "长", "Длинный");
            Add("chk_precision", "Aprimorar precisão do ponteiro", "Enhance pointer precision", "Mejorar precisión del puntero", "Améliorer précision du pointeur",
                "Zeigerbeschleunigung verbessern", "Aumenta precisione puntatore", "ポインターの精度を高める", "포인터 정확도 향상", "提高指针精确度", "Повысить точность указателя");
            Add("chk_snapto", "Mover ponteiro para o botão padrão", "Snap pointer to default button", "Mover puntero al botón predet.", "Placer sur le bouton par défaut",
                "Zur Standardschaltfläche springen", "Sposta sul pulsante predefinito", "既定のボタンへ自動移動", "기본 단추로 포인터 이동", "自动移动到默认按钮", "На кнопку по умолчанию");
            Add("chk_vanish", "Ocultar ponteiro ao digitar", "Hide pointer while typing", "Ocultar puntero al escribir", "Masquer pendant la frappe",
                "Bei Eingabe ausblenden", "Nascondi durante la digitazione", "入力中にポインターを隠す", "입력할 때 포인터 숨기기", "打字时隐藏指针", "Скрывать при вводе текста");
            Add("chk_sonar", "Localizar ponteiro com CTRL", "Show pointer location with CTRL", "Mostrar ubicación con CTRL", "Localiser avec la touche CTRL",
                "Zeigerposition mit STRG zeigen", "Mostra posizione con CTRL", "CTRLキーで位置を表示", "CTRL 키로 포인터 위치 표시", "按 CTRL 显示指针位置", "Найти указатель по CTRL");
            Add("chk_swap", "Inverter botões esquerdo e direito", "Swap primary and secondary buttons", "Intercambiar botones izq. y der.", "Permuter boutons principal/secondaire",
                "Primäre und sekundäre Taste tauschen", "Inverti tasto destro e sinistro", "左右のボタンを切り替える", "왼쪽과 오른쪽 버튼 바꾸기", "切换主按钮和次按钮", "Поменять ЛКМ и ПКМ");

            Add("grp_tray",
                "Notificações e Bandeja (Systray)", "Notifications and System Tray", "Notificaciones y Bandeja (Systray)",
                "Notifications et barre système", "Benachrichtigungen & Systray", "Notifiche e Area di notifica",
                "通知とタスクトレイ", "알림 및 시스템 트레이", "通知与系统托盘", "Уведомления и трей");
            Add("chk_notify", "Notificações gerais", "General notifications", "Notificaciones generales", "Notifications générales",
                "Allgemeine Meldungen", "Notifiche generali", "一般通知", "일반 알림", "常规通知", "Общие уведомления");
            Add("chk_dpi_osd", "Aviso DPI/Vel (sem som)", "DPI/Speed OSD (silent)", "Aviso DPI/Vel (sin sonido)", "OSD DPI/Vitesse (silencieux)",
                "DPI/Tempo-OSD (lautlos)", "Avviso DPI/Vel (silenzioso)", "DPI/速度 OSD (無音)", "DPI/속도 OSD (무음)", "DPI/速度浮窗 (静音)", "Индикатор DPI (без звука)");
            Add("chk_hide_tray", "Ocultar ícone da bandeja", "Hide tray icon", "Ocultar icono de bandeja", "Masquer icône systray",
                "Traysymbol ausblenden", "Nascondi icona tray", "トレイアイコンを隠す", "트레이 아이콘 숨기기", "隐藏托盘图标", "Скрыть значок в трее");
            Add("chk_autostart", "Iniciar com o Windows (no systray)", "Start with Windows (in tray)", "Iniciar con Windows (en bandeja)", "Démarrer avec Windows (en barre)",
                "Mit Windows starten (im Tray)", "Avvia con Windows (in tray)", "Windows と同時に起動", "Windows 시작 시 자동 실행", "随 Windows 启动 (托盘模式)", "Автозапуск с Windows (в трее)");
            Add("rb_close_tray", "Botão fechar minimiza para a bandeja", "Close button minimizes to tray", "Cerrar minimiza a la bandeja", "Fermer réduit dans la barre",
                "Schließen minimiert in den Tray", "Chiudi riduce a icona nel tray", "閉じるでトレイに最小化", "닫기 시 트레이로 최소화", "关闭时最小化到托盘", "Сворачивать в трей при закрытии");
            Add("rb_close_exit", "Botão fechar encerra o programa", "Close button exits program", "Cerrar finaliza el programa", "Fermer quitte le programme",
                "Schließen beendet das Programm", "Chiudi termina il programma", "閉じるでプログラムを終了", "닫기 시 프로그램 종료", "关闭时直接退出程序", "Закрывать программу при выходе");

            Add("grp_cursors",
                "Esquema de Ponteiros (Cursores do Windows)", "Pointer Scheme (Windows Cursors)", "Esquema de Punteros (Cursores de Windows)",
                "Modèle de pointeurs (Curseurs Windows)", "Zeigerschema (Windows-Cursor)", "Schema Puntatori (Cursori Windows)",
                "ポインタースキーム (Windows カーソル)", "포인터 구성표 (Windows 커서)", "指针方案 (Windows 光标)", "Схема указателей (Курсоры Windows)");
            Add("btn_win_cursors",
                "Abrir Ponteiros do Windows (.cur / .ani)", "Open Windows Pointers (.cur / .ani)", "Abrir Punteros de Windows (.cur / .ani)",
                "Ouvrir Pointeurs Windows (.cur / .ani)", "Windows-Zeiger öffnen (.cur / .ani)", "Apri Puntatori Windows (.cur / .ani)",
                "Windows ポインター設定 (.cur / .ani)", "Windows 포인터 열기 (.cur / .ani)", "打开 Windows 指针设置 (.cur / .ani)", "Открыть указатели Windows (.cur / .ani)");
            Add("btn_polling",
                "Medidor Polling Rate (Hz)", "Polling Rate Meter (Hz)", "Medidor Polling Rate (Hz)",
                "Mesure Polling Rate (Hz)", "Polling-Rate-Messer (Hz)", "Misuratore Polling Rate (Hz)",
                "ポーリングレート計測 (Hz)", "폴링 레이트 측정기 (Hz)", "轮询率测试 (Hz)", "Частота опроса (Hz)");

            // Tab 3: About / Tips
            Add("about_header_body",
                "Dispositivo: VID_09DA:PID_054F  ·  Canal proprietário: MI_00&&COL04 (0xFFA0:0x00A5)\nCompatível com pacotes 125 Hz (04 44 30), 250 Hz (04 41 2C) e 500 Hz (04 82 26). Sem driver legado.",
                "Device: VID_09DA:PID_054F  ·  Proprietary channel: MI_00&&COL04 (0xFFA0:0x00A5)\nSupports 125 Hz (04 44 30), 250 Hz (04 41 2C) and 500 Hz (04 82 26) packets. No legacy driver required.",
                "Dispositivo: VID_09DA:PID_054F  ·  Canal propietario: MI_00&&COL04 (0xFFA0:0x00A5)\nCompatible con paquetes 125 Hz (04 44 30), 250 Hz (04 41 2C) y 500 Hz (04 82 26). Sin driver legado.",
                "Périphérique : VID_09DA:PID_054F  ·  Canal propriétaire : MI_00&&COL04 (0xFFA0:0x00A5)\nCompatible avec les paquets 125 Hz (04 44 30), 250 Hz (04 41 2C) et 500 Hz (04 82 26). Sans pilote hérité.",
                "Gerät: VID_09DA:PID_054F  ·  Proprietärer Kanal: MI_00&&COL04 (0xFFA0:0x00A5)\nUnterstützt 125 Hz (04 44 30), 250 Hz (04 41 2C) und 500 Hz (04 82 26) Pakete. Kein Legacy-Treiber nötig.",
                "Dispositivo: VID_09DA:PID_054F  ·  Canale proprietario: MI_00&&COL04 (0xFFA0:0x00A5)\nCompatibile con pacchetti 125 Hz (04 44 30), 250 Hz (04 41 2C) e 500 Hz (04 82 26). Senza driver legacy.",
                "デバイス: VID_09DA:PID_054F  ·  専用チャネル: MI_00&&COL04 (0xFFA0:0x00A5)\n125 Hz (04 44 30)、250 Hz (04 41 2C)、500 Hz (04 82 26) パケット対応。旧ドライバ不要。",
                "장치: VID_09DA:PID_054F  ·  전용 채널: MI_00&&COL04 (0xFFA0:0x00A5)\n125 Hz (04 44 30), 250 Hz (04 41 2C), 500 Hz (04 82 26) 패킷 지원. 구형 드라이버 불필요.",
                "设备: VID_09DA:PID_054F  ·  私有通道: MI_00&&COL04 (0xFFA0:0x00A5)\n兼容 125 Hz (04 44 30)、250 Hz (04 41 2C) 和 500 Hz (04 82 26) 数据包，无需老旧驱动。",
                "Устройство: VID_09DA:PID_054F  ·  Канал: MI_00&&COL04 (0xFFA0:0x00A5)\nСовместимо с пакетами 125 Гц (04 44 30), 250 Гц (04 41 2C) и 500 Гц (04 82 26). Без старых драйверов.");

            Add("grp_dpi_tips", "Resolução / DPI recomendado por monitor", "Recommended DPI / Screen Resolution", "Resolución / DPI recomendado por monitor",
                "Résolution / DPI recommandé par écran", "Empfohlene DPI pro Bildschirmauflösung", "Risoluzione / DPI consigliati per monitor",
                "モニター解像度別の推奨 DPI", "모니터 해상도별 권장 DPI", "按显示器分辨率推荐 DPI", "Рекомендуемый DPI для экранов");
            Add("dpi_tips_body",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • Alta resolução / rápido → 2000 DPI\nQuanto maior o DPI, mais pontos o cursor percorre por polegada movida.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • High resolution / fast → 2000 DPI\nHigher DPI moves the cursor farther per inch of physical mouse movement.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • Alta resolución / rápido → 2000 DPI\nCuanto mayor es el DPI, más puntos recorre el cursor por cada pulgada movida.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • Haute résolution / rapide → 2000 DPI\nPlus le DPI est élevé, plus le curseur se déplace par pouce parcouru.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • Hohe Auflösung / schnell → 2000 DPI\nJe höher der DPI-Wert, desto weiter bewegt sich der Zeiger pro Zoll.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • Alta risoluzione / veloce → 2000 DPI\nPiù alto è il DPI, più punti percorre il cursore per pollice spostato.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • 高解像度 / 高速 → 2000 DPI\nDPIが高いほど、マウスを動かした際のカーソル移動量が大きくなります。",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • 고해상도 / 빠름 → 2000 DPI\nDPI가 높을수록 마우스를 움직일 때 커서가 더 멀리 이동합니다.",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • 高分辨率 / 快速 → 2000 DPI\nDPI 越高，鼠标移动每英寸时光标移动的距离就越远。",
                "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n• 1920×1200 → 1600 DPI   • Высокое разрешение / быстр. → 2000 DPI\nЧем выше DPI, тем дальше смещается курсор на дюйм движения мыши.");

            Add("grp_hz_tips", "Taxa de Relatório / Polling Rate (MRR)", "Report Rate / Polling Rate (MRR)", "Tasa de Sondeo / Polling Rate (MRR)",
                "Taux de rapport / Polling Rate (MRR)", "Abfragerate / Polling Rate (MRR)", "Frequenza di Polling (MRR)",
                "レポートレート / ポーリングレート (MRR)", "보고율 / 폴링 레이트 (MRR)", "报告率 / 轮询率 (MRR)", "Частота опроса / Polling Rate (MRR)");
            Add("hz_tips_body",
                "• 125 Hz (8 ms) — Escritório: padrão USB, menor consumo de pilha.\n• 250 Hz (4 ms) — Design de fotos: equilíbrio entre resposta e autonomia.\n• 500 Hz (2 ms) — Jogos: menor atraso, mas gasta mais bateria.\nSe o cursor falhar ou desfasar, reduza a taxa de relatório.",
                "• 125 Hz (8 ms) — Office: USB standard, lowest battery consumption.\n• 250 Hz (4 ms) — Photo/Design: balanced responsiveness and battery life.\n• 500 Hz (2 ms) — Gaming: lowest latency, higher battery drain.\nIf the cursor stutters or lags, lower the report rate.",
                "• 125 Hz (8 ms) — Oficina: estándar USB, menor consumo de batería.\n• 250 Hz (4 ms) — Diseño: equilibrio entre respuesta y autonomía.\n• 500 Hz (2 ms) — Juegos: menor latencia, mayor consumo de batería.\nSi el cursor falla o tiene retraso, reduce la tasa de sondeo.",
                "• 125 Hz (8 ms) — Bureau : standard USB, autonomie maximale.\n• 250 Hz (4 ms) — Design/Photo : équilibre entre réactivité et batterie.\n• 500 Hz (2 ms) — Jeux : latence minimale, consomme plus de pile.\nSi le curseur saccade, réduisez le taux de rapport.",
                "• 125 Hz (8 ms) — Büro: USB-Standard, geringster Batterieverbrauch.\n• 250 Hz (4 ms) — Design: Ausgewogene Reaktion und Laufzeit.\n• 500 Hz (2 ms) — Gaming: Geringste Latenz, höherer Verbrauch.\nBei Rucklern die Abfragerate verringern.",
                "• 125 Hz (8 ms) — Ufficio: standard USB, minor consumo batteria.\n• 250 Hz (4 ms) — Design: equilibrio tra risposta e autonomia.\n• 500 Hz (2 ms) — Giochi: latenza minima, consuma più batteria.\nSe il cursore salta, riduci la frequenza di polling.",
                "• 125 Hz (8 ms) — オフィス: USB標準、最も省電力。\n• 250 Hz (4 ms) — デザイン: 応答性と電池持ちのバランス。\n• 500 Hz (2 ms) — ゲーム: 最小遅延、電池消費は増加。\nカーソルが飛ぶ場合はレートを下げてください。",
                "• 125 Hz (8 ms) — 사무용: USB 표준, 배터리 소모 최소화.\n• 250 Hz (4 ms) — 디자인: 반응성과 배터리 수명의 균형.\n• 500 Hz (2 ms) — 게임: 최소 지연, 배터리 소모 증가.\n커서가 끊기면 보고율을 낮추세요.",
                "• 125 Hz (8 ms) — 办公：USB 标准，耗电最低。\n• 250 Hz (4 ms) — 设计：响应与续航均衡。\n• 500 Hz (2 ms) — 游戏：延迟最低，耗电较快。\n如光标卡顿或跳帧，请调低报告率。",
                "• 125 Гц (8 мс) — Офис: стандарт USB, минимальный расход батареи.\n• 250 Гц (4 мс) — Дизайн: баланс отклика и автономности.\n• 500 Гц (2 мс) — Игры: минимальная задержка, выше расход батареи.\nПри сбоях курсора снизьте частоту опроса.");

            Add("grp_power_tips", "Economia de Energia, Bateria e Sinal RF", "Power Saving, Battery & RF Signal", "Ahorro de Energía, Batería y Señal RF",
                "Économie d'énergie, batterie et signal RF", "Energiesparen, Batterie & RF-Signal", "Risparmio Energetico, Batteria e Segnale RF",
                "省電力・バッテリー・RF信号", "절전, 배터리 및 RF 신호", "节能、电池与无线射频信号", "Энергосбережение, батарея и RF-сигнал");
            Add("power_tips_body",
                "• Use mousepad de cor clara (economiza mais energia que preto) e pilhas recarregáveis em 500 Hz.\n• Desligue a chave do mouse em viagens. Abaixo de 1,1 V / 25% o ponteiro laser pode falhar.\n• Reativação: por movimento (~0,8 mA) vs. por clique (~0,01 mA).\n• Sinal sem fio: quanto menor o indicador, melhor (< 120 é ótimo). Use extensão USB se houver interferência.\n• Canal RF: Auto Salto (1 kit) ou Trava de Canal / Channel-lock (vários kits no mesmo local).",
                "• Use a light-colored mousepad (saves more power than black) and rechargeable batteries at 500 Hz.\n• Turn off the mouse switch when traveling. Below 1.1 V / 25% the laser sensor may stutter.\n• Wakeup: by movement (~0.8 mA) vs. by click (~0.01 mA).\n• Wireless signal: lower indicator is better (< 120 is great). Use a USB extension if interference occurs.\n• RF Channel: Auto-Hopping (1 kit) or Channel-lock (multiple kits nearby).",
                "• Usa una alfombrilla clara (ahorra más energía que una negra) y pilas recargables en 500 Hz.\n• Apaga el interruptor al viajar. Por debajo de 1,1 V / 25% el sensor láser puede fallar.\n• Reactivación: por movimiento (~0,8 mA) vs. por clic (~0,01 mA).\n• Señal inalámbrica: cuanto menor el indicador, mejor (< 120 es óptimo). Usa extensión USB si hay interferencia.\n• Canal RF: Salto automático (1 kit) o Bloqueo de canal (varios kits cerca).",
                "• Utilisez un tapis clair (économise plus que le noir) et des piles rechargeables à 500 Hz.\n• Éteignez la souris en voyage. Sous 1,1 V / 25 %, le capteur laser peut décrocher.\n• Réveil : par mouvement (~0,8 mA) vs par clic (~0,01 mA).\n• Signal sans fil : plus l'indice est bas, mieux c'est (< 120 optimal). Utilisez une rallonge USB contre les interférences.\n• Canal RF : Saut auto (1 kit) ou Verrouillage de canal (plusieurs kits proches).",
                "• Helles Mauspad nutzen (spart mehr Strom als schwarz) und Akkus bei 500 Hz verwenden.\n• Unterwegs den Schalter ausschalten. Unter 1,1 V / 25 % kann der Lasersensor aussetzen.\n• Aufwecken: per Bewegung (~0,8 mA) vs. per Klick (~0,01 mA).\n• Funksignal: kleinerer Wert ist besser (< 120 optimal). Bei Störungen USB-Verlängerung nutzen.\n• RF-Kanal: Auto-Hop (1 Set) oder Kanalsperre (mehrere Sets vor Ort).",
                "• Usa un tappetino chiaro (risparmia energia rispetto al nero) e batterie ricaricabili a 500 Hz.\n• Spegni il mouse in viaggio. Sotto 1,1 V / 25% il puntatore laser può saltare.\n• Riattivazione: movimento (~0,8 mA) vs clic (~0,01 mA).\n• Segnale wireless: più basso è meglio (< 120 ottimale). Usa una prolunga USB contro le interferenze.\n• Canale RF: Auto-Salto (1 kit) o Blocco Canale (più kit vicini).",
                "• 明るい色のマウスパッド（黒より省電力）と 500 Hz 時は充電池の使用を推奨します。\n• 移動時は電源スイッチを OFF に。1.1 V / 25% 未満ではセンサーが飛ぶことがあります。\n• 復帰方式: 移動復帰 (~0.8 mA) と クリック復帰 (~0.01 mA)。\n• 無線信号: 値が小さいほど良好 (< 120 が最適)。干渉時は USB 延長ケーブルをご使用ください。\n• RF チャネル: オートホップ (1セット) または チャネルロック (複数セット併用時)。",
                "• 밝은 색 마우스패드(검은색보다 절전 효과)와 500 Hz 사용 시 충전지를 권장합니다.\n• 이동 시 전원 스위치를 끄세요. 1.1 V / 25% 미만에서는 레이저 포인터가 끊길 수 있습니다.\n• 절전 해제: 움직임 (~0.8 mA) vs 클릭 (~0.01 mA).\n• 무선 신호: 수치가 낮을수록 좋습니다 (< 120 권장). 간섭 시 USB 연장 케이블을 사용하세요.\n• RF 채널: 자동 호핑(1세트) 또는 채널 잠금(여러 세트 동시 사용 시).",
                "• 建议使用浅色鼠标垫（比黑色更省电），500 Hz 下建议使用充电电池。\n• 外出携带请关闭底部开关。电量低于 1.1 V / 25% 时激光指针可能失灵。\n• 唤醒方式：移动唤醒 (~0.8 mA) 对比 点击唤醒 (~0.01 mA)。\n• 无线信号：数值越低越好（< 120 为佳）。如有干扰请使用 USB 延长线。\n• RF 信道：自动跳频（单套件）或锁定信道（多套件同场使用）。",
                "• Светлый коврик экономит больше заряда, чем черный; на 500 Гц лучше аккумуляторы.\n• В поездках выключайте мышь. Ниже 1,1 В / 25% лазерный сенсор может сбоить.\n• Пробуждение: движением (~0,8 мА) против клика (~0,01 мА).\n• Сигнал RF: чем ниже показатель, тем лучше (< 120 отлично). При помехах используйте USB-удлинитель.\n• Канал RF: автовыбор (1 набор) или блокировка канала (несколько наборов рядом).");

            Add("grp_wheel_tips", "Scroll 4-Way (Vertical e Horizontal)", "4-Way Scroll (Vertical & Horizontal)", "Scroll 4-Way (Vertical y Horizontal)",
                "Défilement 4 directions (Vertical & Horizontal)", "4-Wege-Scrollen (Vertikal & Horizontal)", "Scroll 4-Way (Verticale e Orizzontale)",
                "4方向スクロール (縦・横)", "4방향 스크롤 (수직 및 수평)", "四向滚轮 (垂直与水平)", "4-позиционная прокрутка (верт. и гориз.)");
            Add("wheel_tips_body",
                "• Vertical: ajuste o número de linhas em Mouse / Windows → Linhas do Scroll.\n• Horizontal: no Windows e em planilhas (Excel/navegador), segure Shift + gire o scroll para rolar para os lados sem precisar inclinar a rodinha.",
                "• Vertical: adjust the number of lines under Mouse / Windows → Scroll Lines.\n• Horizontal: in Windows and spreadsheets (Excel/browser), hold Shift + scroll wheel to scroll sideways without tilting the wheel.",
                "• Vertical: ajusta el número de líneas en Ratón / Windows → Líneas de Scroll.\n• Horizontal: en Windows y hojas de cálculo (Excel/navegador), mantén Shift + gira el scroll para desplazarte lateralmente.",
                "• Vertical : réglez le nombre de lignes dans Souris / Windows → Lignes défilées.\n• Horizontal : sous Windows et tableurs (Excel/navigateur), maintenez Maj + molette pour défiler latéralement.",
                "• Vertikal: Zeilenanzahl unter Maus / Windows → Scrollzeilen einstellen.\n• Horizontal: in Windows und Tabellen (Excel/Browser) Umschalt + Mausrad drehen für seitliches Scrollen.",
                "• Verticale: regola le righe in Mouse / Windows → Righe scorrimento.\n• Orizzontale: su Windows e fogli di calcolo (Excel/browser), tieni premuto Maiusc + rotella per scorrere lateralmente.",
                "• 縦スクロール: 「マウス / Windows → スクロール行数」で行数を調整できます。\n• 横スクロール: Windows や Excel・ブラウザ上で Shift を押しながらホイールを回すと横移動できます。",
                "• 수직: '마우스 / Windows → 스크롤 줄 수'에서 이동 줄 수를 조절하세요.\n• 수평: Windows 및 스프레드시트(Excel/브라우저)에서 Shift + 휠을 돌리면 가로로 스크롤됩니다.",
                "• 垂直滚动：可在「鼠标 / Windows → 滚动行数」中调节每次滚动的行数。\n• 水平滚动：在 Windows、Excel 或浏览器中按住 Shift + 滚动滚轮即可左右横向滚动。",
                "• Вертикальная: настройте количество строк в разделе Мышь / Windows → Строк прокрутки.\n• Горизонтальная: в Windows, Excel и браузерах удерживайте Shift + колесо мыши.");

            Add("grp_app_tips", "Recursos e Atalhos do Programa", "Program Features & Shortcuts", "Funciones y Atajos del Programa",
                "Fonctions et raccourcis du programme", "Programmfunktionen & Kürzel", "Funzioni e Scorciatoie del Programma",
                "アプリの機能とショートカット", "프로그램 기능 및 단축키", "程序功能与快捷键", "Функции и горячие клавиши");
            Add("app_tips_body",
                "• Combinações: clique na caixa e aperte as teclas (F1–F24, CTRL/SHIFT/ALT/WIN, ABNT2); clique em Aplicar para salvar.\n• Cores: verde-ciano = padrão de origem do mouse  ·  laranja = ação personalizada.\n• 0x40 bloqueia win2.cn/g10 automaticamente e executa Duplo clique (padrão) ou seu atalho.\n• Botões 0x02 / 0x04 usam clique pareado (DOWN/UP) sem bloquear o mouse principal.\n• Log: filtros separados para heartbeat/scroll e movimento (MI_01). Duplo clique no .exe abre direto.",
                "• Combos: click the box and press keys (F1–F24, CTRL/SHIFT/ALT/WIN); click Apply to save.\n• Colors: teal-cyan = factory mouse default  ·  orange = custom action.\n• 0x40 automatically blocks win2.cn/g10 and runs Double-click (default) or your shortcut.\n• Buttons 0x02 / 0x04 use paired DOWN/UP events without interfering with a primary mouse.\n• Log: separate filters for heartbeat/scroll and movement (MI_01). Double-clicking the .exe opens settings directly.",
                "• Combinaciones: haz clic en el recuadro y pulsa las teclas (F1–F24, CTRL/SHIFT/ALT/WIN); pulsa Aplicar.\n• Colores: verde cian = predeterminado del ratón  ·  naranja = acción personalizada.\n• 0x40 bloquea win2.cn/g10 automáticamente y ejecuta Doble clic (predet.) o tu atajo.\n• Los botones 0x02 / 0x04 usan eventos emparejados DOWN/UP sin bloquear el ratón principal.\n• Registro: filtros separados para heartbeat/scroll y movimiento (MI_01). Doble clic en el .exe abre directo.",
                "• Combinaisons : cliquez dans la zone, appuyez sur les touches (F1–F24, CTRL/SHIFT/ALT/WIN) puis Appliquer.\n• Couleurs : cyan = défaut d'origine  ·  orange = action personnalisée.\n• 0x40 bloque win2.cn/g10 automatiquement et exécute Double-clic (défaut) ou votre raccourci.\n• Les boutons 0x02 / 0x04 utilisent des clics appairés DOWN/UP sans bloquer la souris principale.\n• Journal : filtres séparés pour heartbeat/scroll et mouvement (MI_01). Double-cliquer sur l'.exe ouvre l'interface.",
                "• Kombinationen: Feld anklicken, Tasten drücken (F1–F24, CTRL/SHIFT/ALT/WIN) und Anwenden klicken.\n• Farben: Türkis-Cyan = Mausstandard  ·  Orange = benutzerdefinierte Aktion.\n• 0x40 blockiert win2.cn/g10 automatisch und führt Doppelklick (Standard) oder Ihr Kürzel aus.\n• Tasten 0x02 / 0x04 nutzen gepaarte DOWN/UP-Ereignisse ohne die Hauptmaus zu stören.\n• Log: getrennte Filter für Heartbeat/Scroll und Bewegung (MI_01). Doppelklick auf .exe öffnet direkt.",
                "• Combinazioni: clicca nel riquadro e premi i tasti (F1–F24, CTRL/SHIFT/ALT/WIN); clicca Applica.\n• Colori: ciano = predefinito mouse  ·  arancione = azione personalizzata.\n• 0x40 blocca win2.cn/g10 automaticamente ed esegue Doppio clic (predef.) o la tua scorciatoia.\n• I tasti 0x02 / 0x04 usano eventi accoppiati DOWN/UP senza interferire col mouse principale.\n• Log: filtri separati per heartbeat/scroll e movimento (MI_01). Doppio clic sull'.exe apre subito.",
                "• 組み合わせ: 入力欄をクリックしてキー (F1–F24, CTRL/SHIFT/ALT/WIN) を押し「適用」で保存。\n• 色分け: シアン = マウス標準機能  ·  オレンジ = カスタム設定。\n• 0x40 は win2.cn/g10 を自動ブロックし、ダブルクリック（標準）または割り当てを実行。\n• 0x02 / 0x04 は他のマウスを妨げない DOWN/UP ペア入力を使用。\n• ログ: ハートビート/スクロールと移動 (MI_01) の個別フィルタ搭載。.exe ダブルクリックで直接開きます。",
                "• 조합: 입력 상자를 클릭하고 키(F1–F24, CTRL/SHIFT/ALT/WIN)를 누른 뒤 적용을 클릭하세요.\n• 색상: 청록색 = 마우스 기본 기능  ·  주황색 = 사용자 지정 작업.\n• 0x40은 win2.cn/g10을 자동 차단하고 더블 클릭(기본값) 또는 단축키를 실행합니다.\n• 0x02 / 0x04 버튼은 주 마우스를 방해하지 않는 DOWN/UP 쌍 입력을 사용합니다.\n• 로그: 하트비트/스크롤과 이동(MI_01) 필터 분리 지원. .exe를 더블 클릭하면 바로 열립니다.",
                "• 组合键：点击输入框并按下按键 (F1–F24, CTRL/SHIFT/ALT/WIN)，点击应用即可保存。\n• 颜色区分：青绿色 = 鼠标原厂默认  ·  橙色 = 自定义操作。\n• 0x40 自动屏蔽 win2.cn/g10，默认执行双击或您的自定义快捷键。\n• 0x02 / 0x04 采用成对 DOWN/UP 事件，不影响主鼠标正常使用。\n• 日志：支持单独过滤心跳/滚轮与移动 (MI_01)。双击 .exe 可直接打开设置窗口。",
                "• Сочетания: нажмите на поле, введите клавиши (F1–F24, CTRL/SHIFT/ALT/WIN) и нажмите Применить.\n• Цвета: бирюзовый = стандарт мыши  ·  оранжевый = пользовательское действие.\n• 0x40 автоматически блокирует win2.cn/g10 и выполняет двойной клик или ваше сочетание.\n• Кнопки 0x02 / 0x04 используют парные DOWN/UP события, не мешая основной мыши.\n• Лог: отдельные фильтры для heartbeat/прокрутки и движения (MI_01). Двойной клик по .exe открывает окно.");

            // About Links (NocturneDock style)
            Add("link_github_tip",
                "Veja meus projetos no GitHub.", "View my projects on GitHub.", "Mira mis proyectos en GitHub.",
                "Voir mes projets sur GitHub.", "Meine Projekte auf GitHub ansehen.", "Guarda i miei progetti su GitHub.",
                "GitHub で他のプロジェクトを見る。", "GitHub에서 내 프로젝트 보기.", "在 GitHub 查看我的项目。", "Посмотреть мои проекты на GitHub.");
            Add("link_youtube_tip",
                "Assista aos vídeos do meu canal.", "Watch videos on my channel.", "Mira los videos de mi canal.",
                "Regarder les vidéos de ma chaîne.", "Videos auf meinem Kanal ansehen.", "Guarda i video sul mio canale.",
                "YouTube チャンネルの動画を見る。", "유튜브 채널 영상 보기.", "观看我的 YouTube 频道视频。", "Смотреть видео на моем канале.");
            Add("link_discord_tip",
                "Entre no meu servidor do Discord.", "Join my Discord server.", "Únete a mi servidor de Discord.",
                "Rejoindre mon serveur Discord.", "Meinem Discord-Server beitreten.", "Unisciti al mio server Discord.",
                "Discord サーバーに参加する。", "Discord 서버 참여하기.", "加入我的 Discord 服务器。", "Присоединиться к серверу Discord.");
            Add("link_kofi_tip",
                "Apoie meu trabalho no Ko-fi.", "Support my work on Ko-fi.", "Apoya mi trabajo en Ko-fi.",
                "Soutenir mon travail sur Ko-fi.", "Meine Arbeit auf Ko-fi unterstützen.", "Supporta il mio lavoro su Ko-fi.",
                "Ko-fi で活動を支援する。", "Ko-fi에서 작업 후원하기.", "在 Ko-fi 支持我的开发。", "Поддержать мою работу на Ko-fi.");
            Add("link_open_error",
                "Não foi possível abrir o link.", "Could not open the link.", "No se pudo abrir el enlace.",
                "Impossible d'ouvrir le lien.", "Link konnte nicht geöffnet werden.", "Impossibile aprire il link.",
                "リンクを開けませんでした。", "링크를 열 수 없습니다.", "无法打开链接。", "Не удалось открыть ссылку.");

            // PollingRateForm
            Add("poll_title",
                "Taxa de Relatório (MRR) · A4Tech G10-810FL", "Polling Rate (MRR) · A4Tech G10-810FL",
                "Tasa de Sondeo (MRR) · A4Tech G10-810FL", "Polling Rate (MRR) · A4Tech G10-810FL",
                "Polling Rate (MRR) · A4Tech G10-810FL", "Polling Rate (MRR) · A4Tech G10-810FL",
                "ポーリングレート (MRR) · A4Tech G10-810FL", "폴링 레이트 (MRR) · A4Tech G10-810FL",
                "轮询率 (MRR) · A4Tech G10-810FL", "Частота опроса (MRR) · A4Tech G10-810FL");
            Add("poll_ref",
                "Referência (G10 Multi-Mode)", "Reference (G10 Multi-Mode)", "Referencia (G10 Multi-Mode)",
                "Référence (G10 Multi-Mode)", "Referenz (G10 Multi-Mode)", "Riferimento (G10 Multi-Mode)",
                "リファレンス (G10 Multi-Mode)", "기준 (G10 Multi-Mode)", "参考标准 (G10 Multi-Mode)", "Справка (G10 Multi-Mode)");
            Add("poll_ref_body",
                "• 125 Hz  (8 ms / Escritório)\n• 250 Hz  (4 ms / Design de fotos)\n• 500 Hz  (2 ms / Jogos)",
                "• 125 Hz  (8 ms / Office)\n• 250 Hz  (4 ms / Photo Design)\n• 500 Hz  (2 ms / Gaming)",
                "• 125 Hz  (8 ms / Oficina)\n• 250 Hz  (4 ms / Diseño)\n• 500 Hz  (2 ms / Juegos)",
                "• 125 Hz  (8 ms / Bureau)\n• 250 Hz  (4 ms / Design)\n• 500 Hz  (2 ms / Jeux)",
                "• 125 Hz  (8 ms / Büro)\n• 250 Hz  (4 ms / Design)\n• 500 Hz  (2 ms / Gaming)",
                "• 125 Hz  (8 ms / Ufficio)\n• 250 Hz  (4 ms / Design)\n• 500 Hz  (2 ms / Giochi)",
                "• 125 Hz  (8 ms / オフィス)\n• 250 Hz  (4 ms / デザイン)\n• 500 Hz  (2 ms / ゲーム)",
                "• 125 Hz  (8 ms / 사무용)\n• 250 Hz  (4 ms / 디자인)\n• 500 Hz  (2 ms / 게임)",
                "• 125 Hz  (8 ms / 办公)\n• 250 Hz  (4 ms / 设计)\n• 500 Hz  (2 ms / 游戏)",
                "• 125 Гц  (8 мс / Офис)\n• 250 Гц  (4 мс / Дизайн)\n• 500 Гц  (2 мс / Игры)");
            Add("poll_wait",
                "Mova o mouse para medir...", "Move the mouse to measure...", "Mueve el ratón para medir...",
                "Bougez la souris pour mesurer...", "Maus bewegen zum Messen...", "Muovi il mouse per misurare...",
                "マウスを動かして計測...", "측정하려면 마우스를 움직이세요...", "移动鼠标以开始测量...", "Двигайте мышью для измерения...");
            Add("poll_list",
                "Lista (últimas 5)", "History (last 5)", "Lista (últimas 5)", "Historique (5 dernières)",
                "Verlauf (letzte 5)", "Cronologia (ultime 5)", "履歴 (直近5件)", "목록 (최근 5회)", "历史记录 (最近 5 次)", "Список (последние 5)");
            Add("poll_avg",
                "Taxa Média: {0} Hz", "Average Rate: {0} Hz", "Tasa Media: {0} Hz", "Taux Moyen : {0} Hz",
                "Durchschnitt: {0} Hz", "Media: {0} Hz", "平均レート: {0} Hz", "평균 속도: {0} Hz", "平均速率: {0} Hz", "Средняя частота: {0} Гц");
            Add("poll_note",
                "Leitura real via Windows Raw Input (WM_INPUT). Trocar a taxa gravada no receptor requer o protocolo USB de gravação.",
                "Real-time measurement via Windows Raw Input (WM_INPUT). Changing the receiver's hardware rate requires its USB write protocol.",
                "Lectura real vía Windows Raw Input (WM_INPUT). Cambiar la tasa del receptor requiere su protocolo USB de escritura.",
                "Mesure réelle via Windows Raw Input (WM_INPUT). Modifier la fréquence du récepteur nécessite son protocole USB.",
                "Echtzeitmessung via Windows Raw Input (WM_INPUT). Ändern der Empfängerrate erfordert das USB-Schreibprotokoll.",
                "Misurazione reale via Windows Raw Input (WM_INPUT). Cambiare la frequenza sul ricevitore richiede il protocollo USB.",
                "Windows Raw Input (WM_INPUT) による実測値です。レシーバー側の周波数変更には USB 書込プロトコルが必要です。",
                "Windows Raw Input(WM_INPUT) 실시간 측정입니다. 수신기 자체 주파수를 변경하려면 USB 쓰기 프로토콜이 필요합니다.",
                "通过 Windows Raw Input (WM_INPUT) 实时读取。更改接收器硬件轮询率需要其专用 USB 写入协议。",
                "Измерение через Windows Raw Input (WM_INPUT). Смена частоты приемника требует протокола записи USB.");
            Add("poll_band_500", "Faixa detectada: ~500 Hz (Jogos)", "Detected band: ~500 Hz (Gaming)", "Rango detectado: ~500 Hz (Juegos)",
                "Plage détectée : ~500 Hz (Jeux)", "Erkannter Bereich: ~500 Hz (Gaming)", "Banda rilevata: ~500 Hz (Giochi)",
                "検出帯域: ~500 Hz (ゲーム)", "감지된 대역: ~500 Hz (게임)", "检测到频段: ~500 Hz (游戏)", "Диапазон: ~500 Гц (Игры)");
            Add("poll_band_250", "Faixa detectada: ~250 Hz (Design)", "Detected band: ~250 Hz (Design)", "Rango detectado: ~250 Hz (Diseño)",
                "Plage détectée : ~250 Hz (Design)", "Erkannter Bereich: ~250 Hz (Design)", "Banda rilevata: ~250 Hz (Design)",
                "検出帯域: ~250 Hz (デザイン)", "감지된 대역: ~250 Hz (디자인)", "检测到频段: ~250 Hz (设计)", "Диапазон: ~250 Гц (Дизайн)");
            Add("poll_band_125", "Faixa detectada: ~125 Hz (Escritório)", "Detected band: ~125 Hz (Office)", "Rango detectado: ~125 Hz (Oficina)",
                "Plage détectée : ~125 Hz (Bureau)", "Erkannter Bereich: ~125 Hz (Büro)", "Banda rilevata: ~125 Hz (Ufficio)",
                "検出帯域: ~125 Hz (オフィス)", "감지된 대역: ~125 Hz (사무용)", "检测到频段: ~125 Hz (办公)", "Диапазон: ~125 Гц (Офис)");

            // LogForm & Log Events
            Add("log_title",
                "Log em tempo real · A4Tech G10-810FL · v" + Program.AppVersion,
                "Real-Time Log · A4Tech G10-810FL · v" + Program.AppVersion,
                "Registro en Vivo · A4Tech G10-810FL · v" + Program.AppVersion,
                "Journal en Direct · A4Tech G10-810FL · v" + Program.AppVersion,
                "Echtzeit-Log · A4Tech G10-810FL · v" + Program.AppVersion,
                "Log in tempo reale · A4Tech G10-810FL · v" + Program.AppVersion,
                "リアルタイムログ · A4Tech G10-810FL · v" + Program.AppVersion,
                "실시간 로그 · A4Tech G10-810FL · v" + Program.AppVersion,
                "实时日志 · A4Tech G10-810FL · v" + Program.AppVersion,
                "Лог реального времени · A4Tech G10-810FL · v" + Program.AppVersion);
            Add("log_show_noise",
                "Mostrar heartbeat / scroll raw", "Show heartbeat / raw scroll", "Mostrar heartbeat / scroll raw",
                "Afficher heartbeat / scroll brut", "Heartbeat / Raw-Scroll zeigen", "Mostra heartbeat / scroll raw",
                "ハートビート / 生スクロール表示", "하트비트 / 원시 스크롤 표시", "显示心跳 / 原始滚轮包", "Показать heartbeat / raw-скролл");
            Add("log_show_move",
                "Mostrar movimento", "Show movement", "Mostrar movimiento", "Afficher mouvements",
                "Bewegung anzeigen", "Mostra movimento", "移動を表示", "이동 표시", "显示移动轨迹", "Показать движение");
            Add("log_autoscroll",
                "Auto-rolagem", "Auto-scroll", "Desplazamiento auto", "Défilement auto",
                "Auto-Scroll", "Scorrimento auto", "自動スクロール", "자동 스크롤", "自动滚动", "Автопрокрутка");
            Add("log_copy",
                "Copiar Tudo", "Copy All", "Copiar todo", "Tout copier", "Alles kopieren", "Copia tutto", "すべてコピー", "전체 복사", "复制全部", "Копировать все");
            Add("log_started",
                "Log iniciado — aperte qualquer botão do A4Tech G10-810FL para ver os parâmetros.",
                "Log started — press any button on the A4Tech G10-810FL to inspect events.",
                "Registro iniciado — pulsa cualquier botón del A4Tech G10-810FL para ver los eventos.",
                "Journal démarré — appuyez sur un bouton du A4Tech G10-810FL pour voir les événements.",
                "Log gestartet — drücken Sie eine Taste an der A4Tech G10-810FL.",
                "Log avviato — premi qualsiasi tasto dell'A4Tech G10-810FL per vedere i parametri.",
                "ログ開始 — A4Tech G10-810FL のいずれかのボタンを押すとイベントが表示されます。",
                "로그 시작됨 — A4Tech G10-810FL의 아무 버튼이나 눌러 이벤트를 확인하세요.",
                "日志已启动 — 按下 A4Tech G10-810FL 任意按键即可查看参数。",
                "Лог запущен — нажмите любую кнопку A4Tech G10-810FL для просмотра событий.");
            Add("log_win_speed", "vel Windows", "Win speed", "vel Windows", "vit. Windows", "Win-Tempo", "vel. Windows", "Win速度", "Win 속도", "Win速度", "скор. Win");
            Add("log_alt_esc_blocked", "Alt+Esc bloqueado", "Alt+Esc blocked", "Alt+Esc bloqueado", "Alt+Esc bloqué",
                "Alt+Esc blockiert", "Alt+Esc bloccato", "Alt+Esc ブロック済み", "Alt+Esc 차단됨", "已拦截 Alt+Esc", "Alt+Esc заблокирован");
            Add("log_win2_blocked", "win2.cn bloqueado", "win2.cn blocked", "win2.cn bloqueado", "win2.cn bloqué",
                "win2.cn blockiert", "win2.cn bloccato", "win2.cn ブロック済み", "win2.cn 차단됨", "已拦截 win2.cn", "win2.cn заблокирован");

            Add("bname_01", "Esquerdo", "Left", "Izquierdo", "Gauche", "Links", "Sinistro", "左", "왼쪽", "左键", "Левая");
            Add("bname_02", "Direito", "Right", "Derecho", "Droit", "Rechts", "Destro", "右", "오른쪽", "右键", "Правая");
            Add("bname_04", "Meio (Scroll)", "Middle (Scroll)", "Central (Scroll)", "Milieu (Molette)", "Mitte (Scrollrad)", "Centrale (Rotella)", "中 (スクロール)", "가운데 (스크롤)", "中键 (滚轮)", "Средняя (Колесо)");
            Add("bname_08", "Lateral 1 (Voltar)", "Side 1 (Back)", "Lateral 1 (Atrás)", "Latéral 1 (Précédent)", "Seite 1 (Zurück)", "Laterale 1 (Indietro)", "サイド1 (戻る)", "측면 1 (뒤로)", "侧键1 (后退)", "Боковая 1 (Назад)");
            Add("bname_10", "Lateral 2 (Avançar)", "Side 2 (Forward)", "Lateral 2 (Adelante)", "Latéral 2 (Suivant)", "Seite 2 (Vorwärts)", "Laterale 2 (Avanti)", "サイド2 (進む)", "측면 2 (앞으로)", "侧键2 (前进)", "Боковая 2 (Вперед)");
            Add("bname_40", "Ao lado do scroll", "Next to scroll", "Junto al scroll", "Près molette", "Neben Scrollrad", "Accanto rotella", "スクロール横", "스크롤 옆", "滚轮旁", "Рядом с колесом");
            Add("bname_80", "Abaixo do scroll", "Below scroll", "Bajo el scroll", "Sous molette", "Unter Scrollrad", "Sotto rotella", "スクロール下", "스크롤 아래", "滚轮下", "Под колесом");
            Add("bname_unk", "Desconhecido", "Unknown", "Desconocido", "Inconnu", "Unbekannt", "Sconosciuto", "不明", "알 수 없음", "未知", "Неизвестно");

            // config.ini localized comments (10 languages)
            Add("cfg_title", "Configuração", "Configuration", "Configuración", "Configuration", "Konfiguration", "Configurazione", "設定", "설정", "配置", "Конфигурация");
            Add("cfg_device",
                "Dispositivo: VID_09DA:PID_054F  |  Canal: MI_00&COL04 (0xFFA0:0x00A5)",
                "Device: VID_09DA:PID_054F  |  Channel: MI_00&COL04 (0xFFA0:0x00A5)",
                "Dispositivo: VID_09DA:PID_054F  |  Canal: MI_00&COL04 (0xFFA0:0x00A5)",
                "Périphérique : VID_09DA:PID_054F  |  Canal : MI_00&COL04 (0xFFA0:0x00A5)",
                "Gerät: VID_09DA:PID_054F  |  Kanal: MI_00&COL04 (0xFFA0:0x00A5)",
                "Dispositivo: VID_09DA:PID_054F  |  Canale: MI_00&COL04 (0xFFA0:0x00A5)",
                "デバイス: VID_09DA:PID_054F  |  チャネル: MI_00&COL04 (0xFFA0:0x00A5)",
                "장치: VID_09DA:PID_054F  |  채널: MI_00&COL04 (0xFFA0:0x00A5)",
                "设备: VID_09DA:PID_054F  |  通道: MI_00&COL04 (0xFFA0:0x00A5)",
                "Устройство: VID_09DA:PID_054F  |  Канал: MI_00&COL04 (0xFFA0:0x00A5)");
            Add("cfg_headers",
                "Cabeçalhos suportados: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "Supported headers: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "Cabeceras compatibles: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "En-têtes pris en charge : 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "Unterstützte Header: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "Header supportati: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "対応ヘッダー: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "지원 헤더: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "支持的包头: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)",
                "Поддерживаемые заголовки: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)");
            Add("cfg_how_to_use", "Como usar:", "How to use:", "Cómo usar:", "Utilisation :", "Verwendung:", "Come usare:", "使い方:", "사용 방법:", "使用方法:", "Как использовать:");
            Add("cfg_use_ui",
                "Pela interface: abra o programa (duplo clique no .exe ou bandeja).",
                "Via UI: open the app (double-click the .exe or tray icon).",
                "Mediante la interfaz: abre el programa (doble clic en el .exe o bandeja).",
                "Via l'interface : ouvrez l'app (double-clic sur .exe ou barre système).",
                "Über die Oberfläche: App öffnen (Doppelklick auf .exe oder Tray-Symbol).",
                "Tramite interfaccia: apri il programma (doppio clic su .exe o tray).",
                "UIから: .exe またはトレイアイコンをダブルクリックして開きます。",
                "UI에서: .exe 또는 트레이 아이콘을 두 번 클릭하여 엽니다.",
                "通过界面：双击 .exe 或托盘图标打开程序。",
                "Через интерфейс: откройте .exe или значок в трее.");
            Add("cfg_use_manual",
                "Manualmente: edite abaixo e clique em 'Recarregar config.ini' na bandeja.",
                "Manually: edit below and click 'Reload config.ini' in the tray menu.",
                "Manualmente: edita abajo y haz clic en 'Recargar config.ini' en la bandeja.",
                "Manuellement : modifiez ci-dessous puis 'Recharger config.ini' dans le tray.",
                "Manuell: unten bearbeiten und im Tray auf 'config.ini neu laden' klicken.",
                "Manualmente: modifica sotto e clicca 'Ricarica config.ini' nel tray.",
                "手動: 下を編集後、トレイメニューの「config.ini を再読み込み」を実行。",
                "수동: 아래 내용을 수정한 후 트레이에서 'config.ini 다시 불러오기' 클릭。",
                "手动编辑：修改下方内容后，在托盘菜单点击「重新加载 config.ini」。",
                "Вручную: измените ниже и нажмите «Перезагрузить config.ini» в трее.");
            Add("cfg_use_autosave",
                "Todas as alterações feitas pela interface são salvas automaticamente.",
                "All changes made through the UI are saved automatically.",
                "Todos los cambios hechos desde la interfaz se guardan automáticamente.",
                "Toutes les modifications via l'interface sont enregistrées automatiquement.",
                "Alle Änderungen in der Oberfläche werden automatisch gespeichert.",
                "Tutte le modifiche effettuate dall'interfaccia vengono salvate automaticamente.",
                "UI 上の変更はすべて自動的に保存されます。",
                "UI에서 변경한 모든 사항은 자동으로 저장됩니다.",
                "通过界面所做的所有更改都会自动保存。",
                "Все изменения в интерфейсе сохраняются автоматически.");
            Add("cfg_sec_actions", "AÇÕES DISPONÍVEIS", "AVAILABLE ACTIONS", "ACCIONES DISPONIBLES", "ACTIONS DISPONIBLES", "VERFÜGBARE AKTIONEN", "AZIONI DISPONIBILI", "利用可能なアクション", "사용 가능한 작업", "可用动作", "ДОСТУПНЫЕ ДЕЙСТВИЯ");
            Add("cfg_lbl_default", "Padrão:", "Default:", "Predeterminado:", "Défaut :", "Standard:", "Predefinito:", "標準:", "기본값:", "默认:", "По умолчанию:");
            Add("cfg_act_default",
                "Padrão de origem do botão (no 0x40 executa Duplo Clique)",
                "Original button default (on 0x40 runs Double Click)",
                "Valor de fábrica del botón (en 0x40 ejecuta Doble Clic)",
                "Fonction d'origine (sur 0x40 exécute Double-clic)",
                "Werkseinstellung der Taste (bei 0x40: Doppelklick)",
                "Predefinito originale del tasto (su 0x40 esegue Doppio Clic)",
                "ボタンの標準動作 (0x40 ではダブルクリック)",
                "버튼 기본 동작 (0x40에서는 더블 클릭 실행)",
                "按键原厂默认（0x40 默认执行双击）",
                "Исходная функция кнопки (на 0x40 — двойной клик)");
            Add("cfg_lbl_clicks", "Cliques do mouse:", "Mouse clicks:", "Clics del ratón:", "Clics de souris :", "Mausklicks:", "Clic del mouse:", "マウスクリック:", "마우스 클릭:", "鼠标点击:", "Клики мыши:");
            Add("cfg_act_left", "Clique esquerdo (pareado DOWN/UP)", "Left click (paired DOWN/UP)", "Clic izquierdo (DOWN/UP emparejado)", "Clic gauche (DOWN/UP appairé)", "Linksklick (gepaartes DOWN/UP)", "Clic sinistro (DOWN/UP accoppiato)", "左クリック (DOWN/UP ペア)", "왼쪽 클릭 (DOWN/UP 쌍)", "左键点击 (成对 DOWN/UP)", "Левый клик (парный DOWN/UP)");
            Add("cfg_act_right", "Clique direito (pareado DOWN/UP, contorno se EEPROM falhar)", "Right click (paired DOWN/UP, EEPROM workaround)", "Clic derecho (DOWN/UP emparejado, solución EEPROM)", "Clic droit (DOWN/UP appairé, contournement EEPROM)", "Rechtsklick (gepaartes DOWN/UP, EEPROM-Workaround)", "Clic destro (DOWN/UP accoppiato, soluzione EEPROM)", "右クリック (DOWN/UP ペア、EEPROM 回避)", "오른쪽 클릭 (DOWN/UP 쌍, EEPROM 우회)", "右键点击 (成对 DOWN/UP，兼容 EEPROM 故障)", "Правый клик (парный DOWN/UP, обход EEPROM)");
            Add("cfg_act_middle", "Clique do scroll / meio (pareado DOWN/UP, auto-rolagem)", "Middle / scroll click (paired DOWN/UP, auto-scroll)", "Clic central / scroll (DOWN/UP emparejado, auto-scroll)", "Clic milieu / molette (DOWN/UP appairé, défilement auto)", "Mittelklick (gepaartes DOWN/UP, Auto-Scroll)", "Clic centrale / rotella (DOWN/UP, scorrimento auto)", "中クリック / ホイール (DOWN/UP ペア、自動スクロール)", "가운데 / 휠 클릭 (DOWN/UP 쌍, 자동 스크롤)", "中键 / 滚轮点击 (成对 DOWN/UP，支持自动滚屏)", "Средний клик (парный DOWN/UP, автопрокрутка)");
            Add("cfg_act_double", "Duplo clique esquerdo rápido (~15ms)", "Fast left double-click (~15ms)", "Doble clic izquierdo rápido (~15ms)", "Double-clic gauche rapide (~15ms)", "Schneller linker Doppelklick (~15ms)", "Doppio clic sinistro rapido (~15ms)", "高速左ダブルクリック (~15ms)", "빠른 왼쪽 더블 클릭 (~15ms)", "快速左键双击 (~15ms)", "Быстрый двойной левый клик (~15ms)");
            Add("cfg_act_backfwd", "Botões Voltar / Avançar", "Browser Back / Forward buttons", "Botones Atrás / Adelante", "Boutons Précédent / Suivant", "Tasten Zurück / Vorwärts", "Pulsanti Indietro / Avanti", "戻る / 進むボタン", "뒤로 / 앞으로 버튼", "浏览器后退 / 前进", "Кнопки Назад / Вперед");
            Add("cfg_lbl_media", "Volume e mídia (com KEYEVENTF_EXTENDEDKEY):", "Volume and media (with KEYEVENTF_EXTENDEDKEY):", "Volumen y multimedia (con KEYEVENTF_EXTENDEDKEY):", "Volume et média (avec KEYEVENTF_EXTENDEDKEY) :", "Lautstärke & Medien (mit KEYEVENTF_EXTENDEDKEY):", "Volume e media (con KEYEVENTF_EXTENDEDKEY):", "音量・メディア (KEYEVENTF_EXTENDEDKEY 対応):", "볼륨 및 미디어 (KEYEVENTF_EXTENDEDKEY 사용):", "音量与媒体 (使用 KEYEVENTF_EXTENDEDKEY):", "Громкость и медиа (с KEYEVENTF_EXTENDEDKEY):");
            Add("cfg_act_vol", "Volume + / Volume - (suporta segurar p/ repetir)", "Volume + / Volume - (hold to repeat)", "Volumen + / Volumen - (mantener para repetir)", "Volume + / Volume - (maintenir pour répéter)", "Lauter + / Leiser - (halten zum Wiederholen)", "Volume + / Volume - (tieni premuto per ripetere)", "音量 + / 音量 - (長押し連射対応)", "볼륨 + / 볼륨 - (길게 눌러 반복)", "音量 + / 音量 - (长按连发)", "Громкость + / - (удержание повторяет)");
            Add("cfg_act_mute", "Mudo / Desmutar", "Mute / Unmute", "Silenciar / Activar sonido", "Muet / Rétablir", "Stumm / Ton an", "Muto / Attiva audio", "ミュート切替", "음소거 / 해제", "静音 / 取消静音", "Выкл / Вкл звук");
            Add("cfg_act_play", "Play / Pause mídia", "Media Play / Pause", "Reproducir / Pausa multimedia", "Lecture / Pause média", "Medien Wiedergabe / Pause", "Riproduci / Pausa media", "メディア再生 / 一時停止", "미디어 재생 / 일시 정지", "媒体播放 / 暂停", "Воспроизведение / Пауза");
            Add("cfg_act_next", "Próxima faixa", "Next track", "Pista siguiente", "Piste suivante", "Nächster Titel", "Traccia successiva", "次のトラック", "다음 트랙", "下一曲", "Следующий трек");
            Add("cfg_act_prev", "Faixa anterior", "Previous track", "Pista anterior", "Piste précédente", "Vorheriger Titel", "Traccia precedente", "前のトラック", "이전 트랙", "上一曲", "Предыдущий трек");
            Add("cfg_lbl_speed", "Velocidade do ponteiro / DPI simulado (Windows 1..20):", "Pointer speed / simulated DPI (Windows 1..20):", "Velocidad del puntero / DPI simulado (Windows 1..20):", "Vitesse du pointeur / DPI simulé (Windows 1..20) :", "Zeigergeschwindigkeit / sim. DPI (Windows 1..20):", "Velocità puntatore / DPI simulato (Windows 1..20):", "ポインター速度 / 擬似DPI (Windows 1..20):", "포인터 속도 / 가상 DPI (Windows 1..20):", "指针速度 / 模拟 DPI (Windows 1..20):", "Скорость указателя / сим. DPI (Windows 1..20):");
            Add("cfg_act_scycle", "Alterna entre os níveis de SPEED_CYCLE", "Cycles through the levels in SPEED_CYCLE", "Alterna entre los niveles de SPEED_CYCLE", "Alterne entre les niveaux de SPEED_CYCLE", "Wechselt durch die Stufen in SPEED_CYCLE", "Scorre tra i livelli di SPEED_CYCLE", "SPEED_CYCLE の各段階を切替", "SPEED_CYCLE 단계 순환", "在 SPEED_CYCLE 档位间循环", "Переключает уровни SPEED_CYCLE");
            Add("cfg_act_sup", "Aumenta velocidade em SPEED_STEP", "Increases speed by SPEED_STEP", "Aumenta la velocidad en SPEED_STEP", "Augmente la vitesse de SPEED_STEP", "Erhöht Tempo um SPEED_STEP", "Aumenta la velocità di SPEED_STEP", "SPEED_STEP 分だけ速度を上げる", "SPEED_STEP 만큼 속도 증가", "按 SPEED_STEP 提高速度", "Увеличивает скорость на SPEED_STEP");
            Add("cfg_act_sdown", "Diminui velocidade em SPEED_STEP", "Decreases speed by SPEED_STEP", "Reduce la velocidad en SPEED_STEP", "Réduit la vitesse de SPEED_STEP", "Verringert Tempo um SPEED_STEP", "Riduce la velocità di SPEED_STEP", "SPEED_STEP 分だけ速度を下げる", "SPEED_STEP 만큼 속도 감소", "按 SPEED_STEP 降低速度", "Уменьшает скорость на SPEED_STEP");
            Add("cfg_act_sreset", "Restaura velocidade padrão do Windows (10/20)", "Restores default Windows speed (10/20)", "Restaura velocidad estándar de Windows (10/20)", "Restaure la vitesse Windows par défaut (10/20)", "Stellt Windows-Standardtempo wieder her (10/20)", "Ripristina velocità predefinita Windows (10/20)", "Windows 標準速度に戻す (10/20)", "Windows 기본 속도로 복원 (10/20)", "恢复 Windows 默认速度 (10/20)", "Восстанавливает скорость Windows (10/20)");
            Add("cfg_lbl_shortcuts", "Atalhos e teclas prontas:", "Built-in shortcuts and keys:", "Atajos y teclas integrados:", "Raccourcis et touches intégrés :", "Integrierte Kürzel und Tasten:", "Scorciatoie e tasti predefiniti:", "内蔵ショートカットとキー:", "내장 단축키 및 키:", "内置快捷键与按键:", "Встроенные сочетания и клавиши:");
            Add("cfg_act_fkeys", "F1 .. F12 (e F13 .. F24 via combinação personalizada)", "F1 .. F12 (and F13 .. F24 via custom key combination)", "F1 .. F12 (y F13 .. F24 con combinación personalizada)", "F1 .. F12 (et F13 .. F24 via combinaison personnalisée)", "F1 .. F12 (sowie F13 .. F24 per Kombination)", "F1 .. F12 (e F13 .. F24 tramite combinazione personalizzata)", "F1 .. F12 (カスタム入力で F13 .. F24 も対応)", "F1 .. F12 (사용자 지정으로 F13 .. F24 지원)", "F1 .. F12 (自定义组合键支持 F13 .. F24)", "F1 .. F12 (а F13 .. F24 через свое сочетание)");
            Add("cfg_lbl_custom", "Combinações personalizadas:", "Custom combinations:", "Combinaciones personalizadas:", "Combinaisons personnalisées :", "Benutzerdefinierte Kombinationen:", "Combinazioni personalizzate:", "カスタム組み合わせ:", "사용자 지정 조합:", "自定义组合键:", "Пользовательские сочетания:");
            Add("cfg_cust_mods",
                "Modificadores: CTRL, SHIFT, ALT, WIN (sozinhos ou combinados com '+')",
                "Modifiers: CTRL, SHIFT, ALT, WIN (standalone or combined with '+')",
                "Modificadores: CTRL, SHIFT, ALT, WIN (solos o combinados con '+')",
                "Modificateurs : CTRL, SHIFT, ALT, WIN (seuls ou avec '+')",
                "Modifikatoren: CTRL, SHIFT, ALT, WIN (einzeln oder mit '+')",
                "Modificatori: CTRL, SHIFT, ALT, WIN (singoli o uniti con '+')",
                "修飾キー: CTRL, SHIFT, ALT, WIN (単独または '+' で結合)",
                "보조 키: CTRL, SHIFT, ALT, WIN (단독 또는 '+'로 조합)",
                "修饰键：CTRL、SHIFT、ALT、WIN（可单独使用或用 '+' 组合）",
                "Модификаторы: CTRL, SHIFT, ALT, WIN (отдельно или через '+')");
            Add("cfg_cust_ex",
                "Exemplos: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "Examples: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "Ejemplos: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "Exemples : F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "Beispiele: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "Esempi: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "例: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "예: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN",
                "示例：F1、CTRL+SHIFT+M、SHIFT+CTRL+ALT、WIN+SHIFT+S、PAUSE、PRINTSCREEN",
                "Примеры: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN");
            Add("cfg_cust_extra",
                "Suporta também teclado numérico (NUM_*, NUM_+, etc.), ABNT2 e códigos VK_XX.",
                "Also supports numpad (NUM_*, NUM_+, etc.), ABNT2 and VK_XX codes.",
                "También admite teclado numérico (NUM_*, NUM_+, etc.), ABNT2 y códigos VK_XX.",
                "Prend aussi en charge le pavé numérique (NUM_*, etc.), ABNT2 et codes VK_XX.",
                "Unterstützt auch Ziffernblock (NUM_*, etc.), ABNT2 und VK_XX-Codes.",
                "Supporta anche tastierino numerico (NUM_*, etc.), ABNT2 e codici VK_XX.",
                "テンキー (NUM_* など)、ABNT2、VK_XX コードにも対応。",
                "숫자 패드(NUM_* 등), ABNT2 및 VK_XX 코드도 지원합니다.",
                "还支持小键盘 (NUM_*、NUM_+ 等)、ABNT2 与 VK_XX 键码。",
                "Также поддерживаются numpad (NUM_* и т. д.), ABNT2 и коды VK_XX.");
            Add("cfg_sec_buttons", "SEÇÃO [Buttons]", "[Buttons] SECTION", "SECCIÓN [Buttons]", "SECTION [Buttons]", "ABSCHNITT [Buttons]", "SEZIONE [Buttons]", "[Buttons] セクション", "[Buttons] 섹션", "[Buttons] 部分", "РАЗДЕЛ [Buttons]");
            Add("cfg_b_40", "Botão ao lado do scroll (bloqueia win2.cn/g10)", "Button next to scroll (blocks win2.cn/g10)", "Botón junto al scroll (bloquea win2.cn/g10)", "Bouton près de la molette (bloque win2.cn/g10)", "Taste neben Scrollrad (blockiert win2.cn/g10)", "Tasto accanto allo scroll (blocca win2.cn/g10)", "スクロール横ボタン (win2.cn/g10 をブロック)", "스크롤 옆 버튼 (win2.cn/g10 차단)", "滚轮旁按键 (拦截 win2.cn/g10)", "Кнопка рядом с колесом (блокирует win2.cn/g10)");
            Add("cfg_b_80", "Botão abaixo do scroll (DPI)", "Button below scroll (DPI)", "Botón bajo el scroll (DPI)", "Bouton sous la molette (DPI)", "Taste unter Scrollrad (DPI)", "Tasto sotto lo scroll (DPI)", "スクロール下ボタン (DPI)", "스크롤 아래 버튼 (DPI)", "滚轮下方按键 (DPI)", "Кнопка под колесом (DPI)");
            Add("cfg_b_08", "Botão lateral 1 (Volume +)", "Side button 1 (Volume +)", "Botón lateral 1 (Volumen +)", "Bouton latéral 1 (Volume +)", "Seitentaste 1 (Lauter +)", "Pulsante laterale 1 (Volume +)", "サイドボタン 1 (音量 +)", "측면 버튼 1 (볼륨 +)", "侧键 1 (音量 +)", "Боковая кнопка 1 (Громкость +)");
            Add("cfg_b_10", "Botão lateral 2 (Volume -)", "Side button 2 (Volume -)", "Botón lateral 2 (Volumen -)", "Bouton latéral 2 (Volume -)", "Seitentaste 2 (Leiser -)", "Pulsante laterale 2 (Volume -)", "サイドボタン 2 (音量 -)", "측면 버튼 2 (볼륨 -)", "侧键 2 (音量 -)", "Боковая кнопка 2 (Громкость -)");
            Add("cfg_b_04", "Clique do scroll", "Scroll click (middle)", "Clic del scroll (central)", "Clic molette (milieu)", "Mittelklick (Scrollrad)", "Clic rotella (centrale)", "スクロールクリック (中)", "스크롤 클릭 (가운데)", "滚轮点击 (中键)", "Нажатие колеса (средняя)");
            Add("cfg_b_01", "Botão esquerdo (cuidado ao alterar!)", "Left button (be careful when changing!)", "Botón izquierdo (¡cuidado al cambiar!)", "Bouton gauche (prudence !)", "Linke Taste (Vorsicht beim Ändern!)", "Tasto sinistro (attenzione!)", "左ボタン (変更注意!)", "왼쪽 버튼 (변경 시 주의!)", "左键 (修改请谨慎！)", "Левая кнопка (осторожно!)");
            Add("cfg_b_02", "Botão direito", "Right button", "Botón derecho", "Bouton droit", "Rechte Taste", "Tasto destro", "右ボタン", "오른쪽 버튼", "右键", "Правая кнопка");
            Add("cfg_b_sup", "Scroll para cima (+120)", "Scroll up (+120)", "Scroll arriba (+120)", "Défilement haut (+120)", "Hochscrollen (+120)", "Scorri su (+120)", "上スクロール (+120)", "위로 스크롤 (+120)", "向上滚动 (+120)", "Прокрутка вверх (+120)");
            Add("cfg_b_sdown", "Scroll para baixo (-120)", "Scroll down (-120)", "Scroll abajo (-120)", "Défilement bas (-120)", "Runterscrollen (-120)", "Scorri giù (-120)", "下スクロール (-120)", "아래로 스크롤 (-120)", "向下滚动 (-120)", "Прокрутка вниз (-120)");
            Add("cfg_sec_speed", "SEÇÃO [MouseSpeed]", "[MouseSpeed] SECTION", "SECCIÓN [MouseSpeed]", "SECTION [MouseSpeed]", "ABSCHNITT [MouseSpeed]", "SEZIONE [MouseSpeed]", "[MouseSpeed] セクション", "[MouseSpeed] 섹션", "[MouseSpeed] 部分", "РАЗДЕЛ [MouseSpeed]");
            Add("cfg_m_step", "Passo usado por SPEED_UP / SPEED_DOWN (1..10)", "Step used by SPEED_UP / SPEED_DOWN (1..10)", "Paso usado por SPEED_UP / SPEED_DOWN (1..10)", "Pas utilisé par SPEED_UP / SPEED_DOWN (1..10)", "Schrittweite für SPEED_UP / SPEED_DOWN (1..10)", "Passo usato da SPEED_UP / SPEED_DOWN (1..10)", "SPEED_UP / SPEED_DOWN の増減幅 (1..10)", "SPEED_UP / SPEED_DOWN 단계 값 (1..10)", "SPEED_UP / SPEED_DOWN 步长 (1..10)", "Шаг для SPEED_UP / SPEED_DOWN (1..10)");
            Add("cfg_m_cycle", "Níveis ativos de DPI simulado (800,1000,1200,1600,2000)", "Active simulated DPI levels (800,1000,1200,1600,2000)", "Niveles activos de DPI simulado (800,1000,1200,1600,2000)", "Niveaux actifs de DPI simulé (800,1000,1200,1600,2000)", "Aktive simulierte DPI-Stufen (800,1000,1200,1600,2000)", "Livelli DPI simulati attivi (800,1000,1200,1600,2000)", "有効な擬似 DPI 段階 (800,1000,1200,1600,2000)", "활성 가상 DPI 단계 (800,1000,1200,1600,2000)", "启用的模拟 DPI 档位 (800,1000,1200,1600,2000)", "Активные уровни сим. DPI (800,1000,1200,1600,2000)");
            Add("cfg_m_scroll", "Linhas por giro do scroll no Windows (1..20)", "Lines per scroll wheel notch in Windows (1..20)", "Líneas por giro del scroll en Windows (1..20)", "Lignes par cran de molette Windows (1..20)", "Zeilen pro Mausrad-Rastung in Windows (1..20)", "Righe per scatto rotella in Windows (1..20)", "Windows のスクロール行数 (1..20)", "Windows 휠 스크롤 줄 수 (1..20)", "Windows 每次滚轮滚动行数 (1..20)", "Строк за щелчок колеса в Windows (1..20)");
            Add("cfg_m_tray", "true = oculta ícone na bandeja | false = visível", "true = hide tray icon | false = visible", "true = ocultar icono en bandeja | false = visible", "true = masquer icône tray | false = visible", "true = Tray-Symbol ausblenden | false = sichtbar", "true = nascondi icona tray | false = visibile", "true = トレイアイコン非表示 | false = 表示", "true = 트레이 아이콘 숨김 | false = 표시", "true = 隐藏托盘图标 | false = 显示", "true = скрыть значок в трее | false = показывать");
            Add("cfg_m_notify", "true = notificações gerais do Windows | false = silencioso", "true = general Windows notifications | false = silent", "true = notificaciones generales | false = silencioso", "true = notifications générales | false = silencieux", "true = allgemeine Meldungen | false = lautlos", "true = notifiche generali Windows | false = silenzioso", "true = 一般通知を表示 | false = サイレント", "true = 일반 알림 표시 | false = 무음", "true = 启用常规通知 | false = 静音", "true = общие уведомления | false = тихо");
            Add("cfg_m_osd", "true = exibe aviso flutuante de DPI ao ciclar | false = oculto", "true = show floating DPI OSD when cycling | false = hidden", "true = mostrar aviso flotante de DPI | false = oculto", "true = afficher l'OSD DPI flottant | false = masqué", "true = schwebendes DPI-OSD anzeigen | false = aus", "true = mostra OSD DPI fluttuante | false = nascosto", "true = DPI 切替時に浮動 OSD 表示 | false = 非表示", "true = DPI 전환 시 OSD 표시 | false = 숨김", "true = 切换 DPI 时显示浮窗 | false = 隐藏", "true = показывать индикатор DPI | false = скрыто");
            Add("cfg_m_close", "true = botão fechar minimiza p/ bandeja | false = encerra", "true = close button minimizes to tray | false = exits", "true = cerrar minimiza a la bandeja | false = sale", "true = fermer réduit dans le tray | false = quitte", "true = Schließen minimiert in Tray | false = beendet", "true = chiudi riduce nel tray | false = esce", "true = 閉じるでトレイ最小化 | false = 終了", "true = 닫기 시 트레이 최소화 | false = 종료", "true = 关闭最小化到托盘 | false = 直接退出", "true = закрытие сворачивает в трей | false = выход");
            Add("cfg_m_lang",
                "Código do idioma (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "Language code (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "Código de idioma (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "Code langue (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "Sprachcode (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "Codice lingua (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "言語コード (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "언어 코드 (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "语言代码 (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)",
                "Код языка (de-DE, en-US, es-ES, fr-FR, it-IT, pt-BR, ru-RU, ja-JP, ko-KR, zh-CN)");
        }

        private static void Add(string key, string pt, string en, string es, string fr, string de, string it, string ja, string ko, string zh, string ru)
        {
            Table[key] = new[] { pt, en, es, fr, de, it, ja, ko, zh, ru };
        }

        public static string NormalizeCode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return DetectSystemLanguage();
            string s = raw.Trim();
            foreach (var c in Codes)
                if (c.Equals(s, StringComparison.OrdinalIgnoreCase)) return c;
            string low = s.ToLowerInvariant();
            if (low.StartsWith("pt")) return "pt-BR";
            if (low.StartsWith("en")) return "en-US";
            if (low.StartsWith("es")) return "es-ES";
            if (low.StartsWith("fr")) return "fr-FR";
            if (low.StartsWith("de")) return "de-DE";
            if (low.StartsWith("it")) return "it-IT";
            if (low.StartsWith("ja")) return "ja-JP";
            if (low.StartsWith("ko")) return "ko-KR";
            if (low.StartsWith("zh")) return "zh-CN";
            if (low.StartsWith("ru")) return "ru-RU";
            return "en-US";
        }

        public static string DetectSystemLanguage()
        {
            try
            {
                return NormalizeCode(System.Globalization.CultureInfo.CurrentUICulture.Name);
            }
            catch
            {
                return "pt-BR";
            }
        }

        public static string T(string key)
        {
            string[] row;
            if (!Table.TryGetValue(key, out row)) return key;
            int idx = 0;
            for (int i = 0; i < Codes.Length; i++)
            {
                if (Codes[i].Equals(CurrentCode, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            }
            if (idx >= 0 && idx < row.Length && !string.IsNullOrEmpty(row[idx]))
                return row[idx];
            return row[0];
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }

        public static string GetActionLabel(string code, string fallback)
        {
            string key = "act_" + code;
            if (Table.ContainsKey(key)) return T(key);
            return fallback;
        }
    }

    internal class RemapperContext : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _titleItem;
        private readonly ToolStripMenuItem _cfgItem;
        private readonly ToolStripMenuItem _logItem;
        private readonly ToolStripMenuItem _pollItem;
        private readonly ToolStripMenuItem _reloadItem;
        private readonly ToolStripMenuItem _dirItem;
        private readonly ToolStripMenuItem _pauseItem;
        private readonly ToolStripMenuItem _dpiOsdItem;
        private readonly ToolStripMenuItem _autoStartItem;
        private readonly ToolStripMenuItem _hideItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly Timer _presenceTimer;
        private DateTime _lastActivityUtc = DateTime.MinValue;
        private bool _mouseAppearsActive = false;
        private readonly HiddenInputForm _inputForm;
        private readonly System.Threading.EventWaitHandle _showEvent;
        private readonly System.Threading.Thread _showEventThread;
        private volatile bool _exiting;
        private ButtonConfig _config;
        private bool _paused;
        private SettingsForm _settingsForm;
        private LogForm _logForm;
        private PollingRateForm _pollingForm;
        private SpeedOsdForm _osdForm;

        public RemapperContext(bool startHidden = false)
        {
            _config = ButtonConfig.Load(Program.ConfigPath);
            I18n.CurrentCode = I18n.NormalizeCode(_config.Language);
            ApplyScrollLines(_config.ScrollLines);

            var menu = new ContextMenuStrip
            {
                Renderer = new ToolStripProfessionalRenderer(new DarkColorTable()),
                ShowImageMargin = true,
                BackColor = DwmThemeHelper.SurfaceDark,
                ForeColor = DwmThemeHelper.TextLight
            };
            _titleItem = new ToolStripMenuItem(I18n.T("tray_waiting")) { Enabled = false, ForeColor = DwmThemeHelper.TextMuted };
            menu.Items.Add(_titleItem);
            menu.Items.Add(new ToolStripSeparator());
            _cfgItem = new ToolStripMenuItem(I18n.T("tray_cfg_buttons"), null, (s, e) => OpenSettings());
            _logItem = new ToolStripMenuItem(I18n.T("tray_open_log"), null, (s, e) => OpenLog());
            _pollItem = new ToolStripMenuItem(I18n.T("tray_polling"), null, (s, e) => OpenPollingRate());
            _reloadItem = new ToolStripMenuItem(I18n.T("tray_reload"), null, (s, e) => ReloadConfig());
            _dirItem = new ToolStripMenuItem(I18n.T("tray_open_dir"), null, (s, e) => Process.Start("explorer.exe", Program.BaseDir));
            _pauseItem = new ToolStripMenuItem(I18n.T("tray_pause"), null, (s, e) => TogglePause());
            _dpiOsdItem = new ToolStripMenuItem(I18n.T("tray_dpi_osd"), null, (s, e) => ToggleDpiOsd())
            {
                Checked = _config.ShowDpiOsd
            };
            _autoStartItem = new ToolStripMenuItem(I18n.T("tray_autostart"), null, (s, e) => ToggleAutoStart())
            {
                Checked = AutoStartHelper.IsEnabled()
            };
            _hideItem = new ToolStripMenuItem(I18n.T("tray_hide"), null, (s, e) => HideTrayNow());
            _exitItem = new ToolStripMenuItem(I18n.T("tray_exit"), null, (s, e) => ExitThread());

            menu.Items.Add(_cfgItem);
            menu.Items.Add(_logItem);
            menu.Items.Add(_pollItem);
            menu.Items.Add(_reloadItem);
            menu.Items.Add(_dirItem);
            menu.Items.Add(_pauseItem);
            menu.Items.Add(_dpiOsdItem);
            menu.Items.Add(_autoStartItem);
            menu.Items.Add(_hideItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_exitItem);

            _tray = new NotifyIcon
            {
                Icon = CreateTrayIcon(false),
                Text = "A4Tech G10-810FL Remapper",
                ContextMenuStrip = menu,
                Visible = !_config.HideTrayIcon
            };
            _tray.DoubleClick += (s, e) => OpenSettings();

            _inputForm = new HiddenInputForm(this);

            _presenceTimer = new Timer { Interval = 500 };
            _presenceTimer.Tick += (s, e) => RefreshPresenceStatus();
            _presenceTimer.Start();
            RefreshPresenceStatus();

            _showEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, Program.ShowEventName);
            _showEventThread = new System.Threading.Thread(() =>
            {
                while (!_exiting)
                {
                    if (_showEvent.WaitOne(500) && !_exiting)
                    {
                        try
                        {
                            if (_inputForm.IsHandleCreated)
                                _inputForm.BeginInvoke(new Action(OpenSettings));
                        }
                        catch { }
                    }
                }
            }) { IsBackground = true };
            _showEventThread.Start();

            if (!startHidden)
            {
                OpenSettings();
            }

            if (!_config.HideTrayIcon)
            {
                if (_inputForm.HasTargetDevice)
                    Notify(I18n.T("notify_connected"), ToolTipIcon.Info);
                else
                    Notify(I18n.T("notify_not_found"), ToolTipIcon.Warning);
            }
        }

        private void HideTrayNow()
        {
            _config.HideTrayIcon = true;
            _config.Save(Program.ConfigPath);
            _tray.Visible = false;
        }

        public static int GetScrollLines()
        {
            int lines = 3;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETWHEELSCROLLLINES, 0, ref lines, 0);
            return lines;
        }

        public static void ApplyScrollLines(int lines)
        {
            if (lines <= 0) return;
            if (lines > 20) lines = 20;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETWHEELSCROLLLINES, (uint)lines, IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE);
        }

        public ButtonConfig Config { get { return _config; } }
        public bool IsPaused { get { return _paused; } }

        private void ToggleDpiOsd()
        {
            _config.ShowDpiOsd = !_config.ShowDpiOsd;
            _dpiOsdItem.Checked = _config.ShowDpiOsd;
            _config.Save(Program.ConfigPath);
        }

        private void ToggleAutoStart()
        {
            bool next = !AutoStartHelper.IsEnabled();
            AutoStartHelper.SetEnabled(next);
            _autoStartItem.Checked = next;
        }

        public void SyncAutoStartCheck()
        {
            if (_autoStartItem != null)
                _autoStartItem.Checked = AutoStartHelper.IsEnabled();
        }

        public void ShowSpeedOsd(int speed)
        {
            if (!_config.ShowDpiOsd) return;
            try
            {
                if (_osdForm == null || _osdForm.IsDisposed)
                {
                    _osdForm = new SpeedOsdForm();
                }
                _osdForm.ShowSpeed(speed);
            }
            catch { }
        }

        public void Notify(string message, ToolTipIcon icon)
        {
            if (!_tray.Visible)
                return;
            if (!_config.ShowNotifications && icon == ToolTipIcon.Info)
                return;
            _tray.BalloonTipTitle = "A4Tech G10-810FL";
            _tray.BalloonTipText = message;
            _tray.BalloonTipIcon = icon;
            _tray.ShowBalloonTip(1800);
        }

        public void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                if (!_settingsForm.Visible) _settingsForm.Show();
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                    _settingsForm.WindowState = FormWindowState.Normal;
                NativeMethods.ShowWindow(_settingsForm.Handle, NativeMethods.SW_RESTORE);
                bool prevTop = _settingsForm.TopMost;
                _settingsForm.TopMost = true;
                _settingsForm.BringToFront();
                _settingsForm.Activate();
                NativeMethods.SetForegroundWindow(_settingsForm.Handle);
                _settingsForm.TopMost = prevTop;
                return;
            }
            _settingsForm = new SettingsForm(_config, saved =>
            {
                bool langChanged = !string.Equals(_config.Language, saved.Language, StringComparison.OrdinalIgnoreCase);
                _config = saved;
                I18n.CurrentCode = I18n.NormalizeCode(_config.Language);
                _config.Save(Program.ConfigPath);
                ApplyScrollLines(_config.ScrollLines);
                _tray.Visible = !_config.HideTrayIcon;
                _dpiOsdItem.Checked = _config.ShowDpiOsd;
                if (langChanged)
                    RefreshAllUiLanguages();
                else
                    Notify(I18n.T("notify_saved"), ToolTipIcon.Info);
            }, () => ExitThread(), () => OpenLog(), () => OpenPollingRate(), langCode =>
            {
                I18n.CurrentCode = I18n.NormalizeCode(langCode);
                _config.Language = I18n.CurrentCode;
                _config.Save(Program.ConfigPath);
                RefreshAllUiLanguages();
            });
            _settingsForm.Show();
            _settingsForm.BringToFront();
            _settingsForm.Activate();
            NativeMethods.SetForegroundWindow(_settingsForm.Handle);
        }

        public void RefreshAllUiLanguages()
        {
            _cfgItem.Text = I18n.T("tray_cfg_buttons");
            _logItem.Text = I18n.T("tray_open_log");
            _pollItem.Text = I18n.T("tray_polling");
            _reloadItem.Text = I18n.T("tray_reload");
            _dirItem.Text = I18n.T("tray_open_dir");
            _pauseItem.Text = _paused ? I18n.T("tray_resume") : I18n.T("tray_pause");
            _dpiOsdItem.Text = I18n.T("tray_dpi_osd");
            _autoStartItem.Text = I18n.T("tray_autostart");
            _hideItem.Text = I18n.T("tray_hide");
            _exitItem.Text = I18n.T("tray_exit");
            RefreshPresenceStatus();
            if (_logForm != null && !_logForm.IsDisposed) _logForm.ApplyLanguage();
            if (_pollingForm != null && !_pollingForm.IsDisposed) _pollingForm.ApplyLanguage();
        }

        public void OpenLog()
        {
            if (_logForm != null && !_logForm.IsDisposed)
            {
                DockLogBesideSettings();
                _logForm.BringToFront();
                _logForm.Activate();
                return;
            }
            _logForm = new LogForm();
            DockLogBesideSettings();
            _logForm.Show();
            _logForm.AppendLine(I18n.T("log_started"), Color.DeepSkyBlue, false);
        }

        private void DockLogBesideSettings()
        {
            if (_logForm == null || _logForm.IsDisposed) return;
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                _logForm.StartPosition = FormStartPosition.Manual;
                var area = Screen.FromControl(_settingsForm).WorkingArea;
                int targetX = _settingsForm.Right + 8;
                int targetY = _settingsForm.Top;
                _logForm.Height = _settingsForm.Height;

                // If it overflows the right edge, place it to the left of SettingsForm
                if (targetX + _logForm.Width > area.Right)
                {
                    targetX = _settingsForm.Left - _logForm.Width - 8;
                    if (targetX < area.Left)
                    {
                        targetX = Math.Max(area.Left, area.Right - _logForm.Width);
                    }
                }
                if (targetY + _logForm.Height > area.Bottom)
                {
                    targetY = Math.Max(area.Top, area.Bottom - _logForm.Height);
                }
                _logForm.Location = new Point(targetX, targetY);
            }
        }

        public void OpenPollingRate()
        {
            if (_pollingForm != null && !_pollingForm.IsDisposed)
            {
                _pollingForm.BringToFront();
                _pollingForm.Activate();
                return;
            }
            _pollingForm = new PollingRateForm();
            _pollingForm.Show();
        }

        public void ReportPollingSample(int hz)
        {
            if (_pollingForm != null && !_pollingForm.IsDisposed)
            {
                _pollingForm.AddSample(hz);
            }
        }

        public bool IsLogMovementEnabled
        {
            get { return _logForm != null && !_logForm.IsDisposed && _logForm.ShowMovement; }
        }

        public void LogMovement(string message)
        {
            if (IsLogMovementEnabled)
            {
                _logForm.AppendLine(message, Color.MediumTurquoise, false);
            }
        }

        public void LogEvent(string message, Color color, bool isNoise)
        {
            if (_logForm != null && !_logForm.IsDisposed)
            {
                _logForm.AppendLine(message, color, isNoise);
            }
        }

        public void ReloadConfig()
        {
            _config = ButtonConfig.Load(Program.ConfigPath);
            I18n.CurrentCode = I18n.NormalizeCode(_config.Language);
            ApplyScrollLines(_config.ScrollLines);
            _tray.Visible = !_config.HideTrayIcon;
            _dpiOsdItem.Checked = _config.ShowDpiOsd;
            RefreshAllUiLanguages();
            if (_settingsForm != null && !_settingsForm.IsDisposed)
                _settingsForm.ApplyLanguage();
            Notify(I18n.T("notify_reloaded"), ToolTipIcon.Info);
        }

        public void MarkMouseActivity()
        {
            _lastActivityUtc = DateTime.UtcNow;
            if (!_mouseAppearsActive)
            {
                _mouseAppearsActive = true;
                RefreshPresenceStatus();
            }
        }

        private void RefreshPresenceStatus()
        {
            if (!_inputForm.HasTargetDevice)
            {
                _titleItem.Text = I18n.T("status_disconnected");
                _tray.Text = I18n.T("tray_disconnected");
                return;
            }
            if (_paused)
            {
                _titleItem.Text = I18n.T("status_paused");
                _tray.Text = I18n.T("status_paused");
                return;
            }
            bool active = (_lastActivityUtc != DateTime.MinValue) && ((DateTime.UtcNow - _lastActivityUtc).TotalSeconds < 4.0);
            _mouseAppearsActive = active;
            _titleItem.Text = active ? I18n.T("status_active") : I18n.T("status_idle");
            _tray.Text = active ? I18n.T("status_active") : I18n.T("tray_idle");
        }

        private void TogglePause()
        {
            _paused = !_paused;
            _pauseItem.Checked = _paused;
            _pauseItem.Text = _paused ? I18n.T("tray_resume") : I18n.T("tray_pause");
            _tray.Icon = CreateTrayIcon(_paused);
            RefreshPresenceStatus();
        }

        protected override void ExitThreadCore()
        {
            _exiting = true;
            try { _presenceTimer.Stop(); _presenceTimer.Dispose(); } catch { }
            try { _showEvent.Set(); _showEvent.Dispose(); } catch { }
            _tray.Visible = false;
            _tray.Dispose();
            if (_osdForm != null && !_osdForm.IsDisposed) _osdForm.Dispose();
            _inputForm.Cleanup();
            _inputForm.Dispose();
            base.ExitThreadCore();
        }

        private static Icon CreateTrayIcon(bool paused)
        {
            try
            {
                Icon baseIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (baseIcon != null)
                {
                    if (!paused) return baseIcon;
                    using (var srcBmp = baseIcon.ToBitmap())
                    using (var bmp = new Bitmap(16, 16))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        var cm = new System.Drawing.Imaging.ColorMatrix(new[]
                        {
                            new float[] {0.3f, 0.3f, 0.3f, 0, 0},
                            new float[] {0.59f, 0.59f, 0.59f, 0, 0},
                            new float[] {0.11f, 0.11f, 0.11f, 0, 0},
                            new float[] {0, 0, 0, 0.65f, 0},
                            new float[] {0, 0, 0, 0, 1}
                        });
                        using (var attrs = new System.Drawing.Imaging.ImageAttributes())
                        {
                            attrs.SetColorMatrix(cm);
                            g.DrawImage(srcBmp, new Rectangle(0, 0, 16, 16), 0, 0, srcBmp.Width, srcBmp.Height, GraphicsUnit.Pixel, attrs);
                        }
                        return Icon.FromHandle(bmp.GetHicon());
                    }
                }
            }
            catch { }

            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                var bg = paused ? Color.FromArgb(140, 140, 140) : Color.FromArgb(0, 120, 212);
                using (var b = new SolidBrush(bg))
                    g.FillEllipse(b, 1, 1, 14, 14);
                using (var p = new Pen(Color.White, 1.5f))
                {
                    g.DrawEllipse(p, 4, 3, 8, 10);
                    g.DrawLine(p, 8, 4, 8, 7);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }

    internal class HiddenInputForm : Form
    {
        private readonly RemapperContext _ctx;
        private readonly HashSet<IntPtr> _targetCol04Handles = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> _targetMouseHandles = new HashSet<IntPtr>();
        private byte _lastButtonMask = 0;
        private byte _emulatedHeldMask = 0;

        // Live polling rate (Hz) measurement via WM_INPUT (MI_01)
        private long _lastMoveLogTicks = 0;
        private readonly List<double> _hzWindow = new List<double>();
        private long _lastMoveTicks = 0;
        private long _lastHzReportTicks = 0;

        // Auto-repeat timer for holding VOL_UP / VOL_DOWN / SPEED_UP / SPEED_DOWN
        private readonly Timer _repeatTimer;
        private byte _heldRepeatMask = 0;
        private string _heldRepeatAction = null;

        // Suppression windows (monotonic Stopwatch to avoid TickCount wraparound)
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _suppressWin2UntilMs = -1;
        private long _suppressMidMacroUntilMs = -1;
        private long _lastLWinDownMs = -10000;
        private long _lastLAltDownMs = -10000;
        private long _last0x40TriggerMs = -10000;
        private bool _swallowedLWinDown = false;
        private bool _swallowedRWinDown = false;
        private bool _swallowedWin2RDown = false;
        private bool _swallowedLAltDown = false;
        private bool _unswallowedLAltHeld = false;
        private bool _swallowedLBtnDown = false;
        private bool _swallowedRBtnDown = false;
        private bool _swallowedMBtnDown = false;
        private readonly Timer _unstickTimer;
        private readonly Timer _delayed0x40Timer;
        private readonly Timer _delayedMidUpTimer;
        private long _lastNativeMidDownMs = -10000;
        private long _lastMidDownSentMs = -10000;
        private string _pending0x40Action = null;
        private IntPtr _kbHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;
        private readonly NativeMethods.LowLevelProc _kbProc;
        private readonly NativeMethods.LowLevelProc _mouseProc;

        public bool HasTargetDevice { get { return _targetCol04Handles.Count > 0; } }

        public HiddenInputForm(RemapperContext ctx)
        {
            _ctx = ctx;
            ShowInTaskbar = false;
            Opacity = 0;
            Width = 0;
            Height = 0;

            _kbProc = KeyboardHookCallback;
            _mouseProc = MouseHookCallback;

            _repeatTimer = new Timer();
            _repeatTimer.Tick += (s, e) =>
            {
                if (_ctx.IsPaused || _heldRepeatMask == 0 || string.IsNullOrEmpty(_heldRepeatAction))
                {
                    StopRepeat();
                    return;
                }
                _repeatTimer.Interval = 130; // comfortable smooth repeat speed
                ActionExecutor.Execute(_heldRepeatAction, _ctx);
            };

            _unstickTimer = new Timer { Interval = 900 };
            _unstickTimer.Tick += (s, e) =>
            {
                _unstickTimer.Stop();
                if (_swallowedLWinDown || _swallowedRWinDown)
                {
                    _swallowedLWinDown = false;
                    _swallowedRWinDown = false;
                }
                ReleaseWinKeys();
            };

            _delayed0x40Timer = new Timer { Interval = 15 };
            _delayed0x40Timer.Tick += (s, e) =>
            {
                _delayed0x40Timer.Stop();
                string act = _pending0x40Action;
                _pending0x40Action = null;
                if (_ctx.IsPaused || string.IsNullOrWhiteSpace(act) || act.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase))
                    return;
                // Ensure any LWin leaked before COL04 arrived is masked & released before firing pure F1 / custom key
                if ((_clock.ElapsedMilliseconds - _lastLWinDownMs) < 150)
                    MaskAndReleaseWinKeys();
                _ctx.LogEvent("EXEC [0x40] -> " + act, Color.LightGreen, false);
                ActionExecutor.Execute(act, _ctx);
            };

            _delayedMidUpTimer = new Timer { Interval = 24 };
            _delayedMidUpTimer.Tick += (s, e) =>
            {
                _delayedMidUpTimer.Stop();
                if ((_emulatedHeldMask & 0x04) != 0)
                {
                    NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero);
                    _emulatedHeldMask = (byte)(_emulatedHeldMask & ~0x04);
                }
            };

            CreateHandle();
            DiscoverCol04();
            RegisterVendorHid();
            InstallHooks();
            ReleaseWinKeys(); // ensure Win key is never stuck on startup
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!IsHandleCreated) CreateHandle();
            base.SetVisibleCore(false);
        }

        private void DiscoverCol04()
        {
            uint count = 0;
            uint size = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICELIST));
            NativeMethods.GetRawInputDeviceList(IntPtr.Zero, ref count, size);
            if (count == 0) return;

            IntPtr pList = Marshal.AllocHGlobal((int)(size * count));
            try
            {
                uint fetched = NativeMethods.GetRawInputDeviceList(pList, ref count, size);
                if (fetched == uint.MaxValue) return;

                for (int i = 0; i < fetched; i++)
                {
                    IntPtr pItem = new IntPtr(pList.ToInt64() + i * size);
                    var item = (NativeMethods.RAWINPUTDEVICELIST)Marshal.PtrToStructure(pItem, typeof(NativeMethods.RAWINPUTDEVICELIST));
                    if (item.dwType != NativeMethods.RIM_TYPEHID && item.dwType != NativeMethods.RIM_TYPEMOUSE) continue;

                    string name = GetDeviceName(item.hDevice);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.IndexOf(Program.TargetFilter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    if (item.dwType == NativeMethods.RIM_TYPEMOUSE)
                    {
                        _targetMouseHandles.Add(item.hDevice);
                        continue;
                    }

                    var info = GetDeviceInfo(item.hDevice);
                    if (info.hid.usUsagePage == 0xFFA0 && info.hid.usUsage == 0x00A5)
                    {
                        _targetCol04Handles.Add(item.hDevice);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(pList);
            }
        }

        private void RegisterVendorHid()
        {
            var devices = new[]
            {
                new NativeMethods.RAWINPUTDEVICE
                {
                    usUsagePage = 0xFFA0,
                    usUsage = 0x00A5,
                    dwFlags = NativeMethods.RIDEV_INPUTSINK,
                    hwndTarget = Handle
                },
                new NativeMethods.RAWINPUTDEVICE
                {
                    usUsagePage = 0x0001,
                    usUsage = 0x0002,
                    dwFlags = NativeMethods.RIDEV_INPUTSINK,
                    hwndTarget = Handle
                }
            };
            NativeMethods.RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
        }

        private void InstallHooks()
        {
            using (var curProc = Process.GetCurrentProcess())
            using (var curMod = curProc.MainModule)
            {
                IntPtr hMod = NativeMethods.GetModuleHandle(curMod.ModuleName);
                _kbHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbProc, hMod, 0);
                _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
            }
        }

        private void StopRepeat()
        {
            _heldRepeatMask = 0;
            _heldRepeatAction = null;
            _repeatTimer.Stop();
        }

        private static bool IsRepeatableAction(string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return false;
            string a = action.Trim().ToUpperInvariant();
            return a == "VOL_UP" || a == "VOL_DOWN" ||
                   a == "SPEED_UP" || a == "SPEED_DOWN" ||
                   a == "LEFT" || a == "RIGHT" || a == "UP" || a == "DOWN" ||
                   a == "PGUP" || a == "PGDN" || a == "PAGEUP" || a == "PAGEDOWN" ||
                   a == "BACKSPACE" || a == "DELETE" || a == "DEL";
        }

        public void Cleanup()
        {
            StopRepeat();
            if (_unstickTimer != null) _unstickTimer.Stop();
            if (_delayed0x40Timer != null) _delayed0x40Timer.Stop();
            if (_delayedMidUpTimer != null) _delayedMidUpTimer.Stop();
            ReleaseWinKeys();
            if (_kbHook != IntPtr.Zero) { NativeMethods.UnhookWindowsHookEx(_kbHook); _kbHook = IntPtr.Zero; }
            if (_mouseHook != IntPtr.Zero) { NativeMethods.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_INPUT)
            {
                HandleRawInput(m.LParam);
            }
            base.WndProc(ref m);
        }

        private void HandleRawInput(IntPtr hRawInput)
        {
            if (_ctx.IsPaused) return;

            uint dwSize = 0;
            uint headerSize = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTHEADER));
            NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, IntPtr.Zero, ref dwSize, headerSize);
            if (dwSize == 0) return;

            IntPtr buf = Marshal.AllocHGlobal((int)dwSize);
            try
            {
                uint read = NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, buf, ref dwSize, headerSize);
                if (read != dwSize) return;

                var header = (NativeMethods.RAWINPUTHEADER)Marshal.PtrToStructure(buf, typeof(NativeMethods.RAWINPUTHEADER));

                if (header.dwType == NativeMethods.RIM_TYPEMOUSE)
                {
                    if (!_targetMouseHandles.Contains(header.hDevice))
                    {
                        string devName = GetDeviceName(header.hDevice);
                        if (!string.IsNullOrEmpty(devName) && devName.IndexOf(Program.TargetFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                            _targetMouseHandles.Add(header.hDevice);
                    }
                    if (_targetMouseHandles.Contains(header.hDevice))
                    {
                        _ctx.MarkMouseActivity();
                        long nowTicks = Stopwatch.GetTimestamp();
                        if (_lastMoveTicks > 0)
                        {
                            double deltaSec = (double)(nowTicks - _lastMoveTicks) / Stopwatch.Frequency;
                            if (deltaSec > 0.0005 && deltaSec < 0.05)
                            {
                                _hzWindow.Add(1.0 / deltaSec);
                                if (_hzWindow.Count > 60) _hzWindow.RemoveAt(0);
                            }
                            else if (deltaSec >= 0.05)
                            {
                                _hzWindow.Clear();
                            }
                        }
                        _lastMoveTicks = nowTicks;

                        double sinceReport = (double)(nowTicks - _lastHzReportTicks) / Stopwatch.Frequency;
                        if (sinceReport >= 0.25 && _hzWindow.Count >= 4)
                        {
                            _lastHzReportTicks = nowTicks;
                            double sum = 0;
                            for (int i = 0; i < _hzWindow.Count; i++) sum += _hzWindow[i];
                            int avgHz = (int)Math.Round(sum / _hzWindow.Count);
                            _ctx.ReportPollingSample(avgHz);
                        }

                        if (dwSize >= headerSize + 20)
                        {
                            ushort btnFlags = (ushort)Marshal.ReadInt16(buf, (int)headerSize + 4);
                            if ((btnFlags & 0x0010) != 0) // RI_MOUSE_MIDDLE_BUTTON_DOWN from A4Tech MI_01
                            {
                                _lastNativeMidDownMs = _clock.ElapsedMilliseconds;
                            }
                            if (_ctx.IsLogMovementEnabled)
                            {
                                int dx = Marshal.ReadInt32(buf, (int)headerSize + 12);
                                int dy = Marshal.ReadInt32(buf, (int)headerSize + 16);
                                double sinceMoveLog = (double)(nowTicks - _lastMoveLogTicks) / Stopwatch.Frequency;
                                if (btnFlags != 0 || sinceMoveLog >= 0.05)
                                {
                                    _lastMoveLogTicks = nowTicks;
                                    _ctx.LogMovement(string.Format("MOVE (MI_01): dx={0,4} dy={1,4} btn=0x{2:X4}", dx, dy, btnFlags));
                                }
                            }
                        }
                    }
                    return;
                }

                if (header.dwType != NativeMethods.RIM_TYPEHID) return;
                if (!_targetCol04Handles.Contains(header.hDevice))
                {
                    string devName = GetDeviceName(header.hDevice);
                    if (!string.IsNullOrEmpty(devName) && devName.IndexOf(Program.TargetFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var info = GetDeviceInfo(header.hDevice);
                        if (info.hid.usUsagePage == 0xFFA0 && info.hid.usUsage == 0x00A5)
                            _targetCol04Handles.Add(header.hDevice);
                    }
                }
                if (!_targetCol04Handles.Contains(header.hDevice)) return;

                IntPtr dataPtr = new IntPtr(buf.ToInt64() + headerSize);
                var hid = (NativeMethods.RAWHID)Marshal.PtrToStructure(dataPtr, typeof(NativeMethods.RAWHID));
                int dataOffset = Marshal.SizeOf(typeof(NativeMethods.RAWHID));
                int total = (int)(hid.dwSizeHid * hid.dwCount);
                if (total < 9 || headerSize + dataOffset + total > dwSize) return;

                byte[] raw = new byte[total];
                Marshal.Copy(new IntPtr(dataPtr.ToInt64() + dataOffset), raw, 0, total);

                _ctx.MarkMouseActivity();

                string hex = FormatHex(raw);

                // Heartbeat / idle packet: 04 03 B0 D7 ...
                if (raw[0] == 0x04 && raw[1] == 0x03)
                {
                    _ctx.LogEvent("HID HEARTBEAT (COL04): " + hex, Color.DimGray, true);
                    return;
                }

                // A4Tech G10-810FL button/scroll report format:
                //   125Hz: 04 44 30 <BITMASK> 00 00 <STATUS> <SUB> 81
                //   500Hz: 04 82 26 <BITMASK> 00 00 <STATUS> <SUB> 81
                // (Bytes 1-2 change with RF mode/polling rate; byte 0 = 0x04, byte 1 != 0x03 heartbeat)
                // Qualquer cabeçalho 04 xx (44=125Hz, 41=250Hz, 82=500Hz...) é relatório de botões; só 04 03 é heartbeat
                if (raw[0] != 0x04)
                {
                    _ctx.LogEvent("HID OUTRO (COL04): " + hex, Color.LightGray, true);
                    return;
                }

                byte mask = raw[3];
                byte newlyPressed = (byte)(mask & ~_lastButtonMask);
                byte released = (byte)(_lastButtonMask & ~mask);
                _lastButtonMask = mask;

                if (_heldRepeatMask != 0 && (mask & _heldRepeatMask) == 0)
                {
                    StopRepeat();
                }

                if (newlyPressed == 0 && released == 0)
                {
                    _ctx.LogEvent("HID COL04 (scroll/status): " + hex, Color.Goldenrod, true);
                    return;
                }

                if (released != 0)
                {
                    if ((released & 0x04) != 0 && (_emulatedHeldMask & 0x04) != 0)
                    {
                        long heldFor = _clock.ElapsedMilliseconds - _lastMidDownSentMs;
                        if (heldFor < 24)
                        {
                            // Ensure at least 24ms between MIDDLEDOWN and MIDDLEUP so Chromium/Electron never drops fast taps
                            _delayedMidUpTimer.Interval = (int)Math.Max(1, 24 - heldFor);
                            _delayedMidUpTimer.Stop();
                            _delayedMidUpTimer.Start();
                        }
                        else
                        {
                            NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero);
                            _emulatedHeldMask = (byte)(_emulatedHeldMask & ~0x04);
                        }
                    }
                    if ((released & 0x02) != 0 && (_emulatedHeldMask & 0x02) != 0)
                    {
                        NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                        _emulatedHeldMask = (byte)(_emulatedHeldMask & ~0x02);
                    }
                    if ((released & 0x01) != 0 && (_emulatedHeldMask & 0x01) != 0)
                    {
                        NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                        _emulatedHeldMask = (byte)(_emulatedHeldMask & ~0x01);
                    }
                }

                if (released != 0 && newlyPressed == 0)
                {
                    _ctx.LogEvent(string.Format("UP   [0x{0:X2}] {1} | raw: {2}", released, ButtonLabel(released), hex), Color.Silver, false);
                    return;
                }

                if (newlyPressed == 0) return;

                byte[] extraMasks = { 0x40, 0x80, 0x08, 0x10, 0x04, 0x01, 0x02 };
                foreach (byte b in extraMasks)
                {
                    if ((newlyPressed & b) != 0)
                    {
                        if (b == 0x01 || b == 0x02)
                        {
                            string stdAct = _ctx.Config.GetAction(b);
                            _ctx.LogEvent(string.Format("DOWN [0x{0:X2}] {1} -> {2} | raw: {3}", b, ButtonLabel(b), stdAct, hex), Color.LightGreen, false);
                            if (b == 0x02 && stdAct != null && stdAct.Equals("RIGHT_CLICK", StringComparison.OrdinalIgnoreCase))
                            {
                                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                                _emulatedHeldMask |= 0x02;
                            }
                            else if (b == 0x01 && stdAct != null && stdAct.Equals("LEFT_CLICK", StringComparison.OrdinalIgnoreCase))
                            {
                                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                                _emulatedHeldMask |= 0x01;
                            }
                            else if (!string.IsNullOrWhiteSpace(stdAct) && !stdAct.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase))
                            {
                                ActionExecutor.Execute(stdAct, _ctx);
                            }
                            continue;
                        }

                        string action = _ctx.Config.GetAction(b);

                        if (b == 0x04 && action != null && action.Equals("MIDDLE_CLICK", StringComparison.OrdinalIgnoreCase))
                        {
                            long nowMs = _clock.ElapsedMilliseconds;
                            _suppressMidMacroUntilMs = nowMs + 450;
                            if (_unswallowedLAltHeld)
                            {
                                _unswallowedLAltHeld = false;
                                NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                                NativeMethods.keybd_event(0xE8, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                                NativeMethods.keybd_event(0xA4, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                                NativeMethods.keybd_event(0x12, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                                System.Threading.Thread.Sleep(4);
                            }
                            _ctx.LogEvent(string.Format("DOWN [0x04] {0} -> MIDDLE_CLICK [{2}] | raw: {1}", ButtonLabel(0x04), hex, I18n.T("log_alt_esc_blocked")), Color.Cyan, false);
                            // Only inject if A4Tech MI_01 is NOT already emitting native middle-click
                            if ((nowMs - _lastNativeMidDownMs) >= 150)
                            {
                                _delayedMidUpTimer.Stop();
                                if ((_emulatedHeldMask & 0x04) != 0)
                                {
                                    NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero);
                                    _emulatedHeldMask = (byte)(_emulatedHeldMask & ~0x04);
                                }
                                NativeMethods.mouse_event(NativeMethods.MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, UIntPtr.Zero);
                                _emulatedHeldMask |= 0x04;
                                _lastMidDownSentMs = _clock.ElapsedMilliseconds;
                            }
                            continue;
                        }

                        if (b == 0x40)
                        {
                            Trigger0x40Button("COL04", hex);
                            if (IsRepeatableAction(action))
                            {
                                _heldRepeatMask = b;
                                _heldRepeatAction = action;
                                _repeatTimer.Stop();
                                _repeatTimer.Interval = 420;
                                _repeatTimer.Start();
                            }
                            continue;
                        }

                        _ctx.LogEvent(
                            string.Format("DOWN [0x{0:X2}] {1} -> {2} | raw: {3}",
                                b, ButtonLabel(b), action, hex),
                            Color.Cyan,
                            false);

                        if (!string.IsNullOrWhiteSpace(action) &&
                            !action.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase))
                        {
                            ActionExecutor.Execute(action, _ctx);
                            if (IsRepeatableAction(action))
                            {
                                _heldRepeatMask = b;
                                _heldRepeatAction = action;
                                _repeatTimer.Stop();
                                _repeatTimer.Interval = 420; // wait before repeating so single tap = 1 step
                                _repeatTimer.Start();
                            }
                        }
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private static string FormatHex(byte[] raw)
        {
            var sb = new StringBuilder(raw.Length * 3);
            for (int i = 0; i < raw.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(raw[i].ToString("X2"));
            }
            return sb.ToString();
        }

        private static string ButtonLabel(byte mask)
        {
            switch (mask)
            {
                case 0x01: return I18n.T("bname_01");
                case 0x02: return I18n.T("bname_02");
                case 0x04: return I18n.T("bname_04");
                case 0x08: return I18n.T("bname_08");
                case 0x10: return I18n.T("bname_10");
                case 0x40: return I18n.T("bname_40");
                case 0x80: return I18n.T("bname_80");
                default: return I18n.T("bname_unk");
            }
        }

        private void Trigger0x40Button(string source, string hex)
        {
            long now = _clock.ElapsedMilliseconds;
            _suppressWin2UntilMs = now + 1200;
            _unstickTimer.Stop();
            _unstickTimer.Start();
            MaskAndReleaseWinKeys();

            if ((now - _last0x40TriggerMs) < 250)
                return;
            _last0x40TriggerMs = now;

            string action = _ctx.Config.GetAction(0x40);
            string effectiveAction = (string.IsNullOrWhiteSpace(action) || action.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase))
                ? "DOUBLE_CLICK"
                : action;
            string rawPart = string.IsNullOrEmpty(hex) ? "" : (" | raw: " + hex);
            _ctx.LogEvent(
                string.Format("DOWN [0x40] {1} -> {2} [{0}, {4}]{3}",
                    source, ButtonLabel(0x40), effectiveAction, rawPart, I18n.T("log_win2_blocked")),
                Color.Cyan,
                false);

            _pending0x40Action = effectiveAction;
            _delayed0x40Timer.Stop();
            _delayed0x40Timer.Start();
        }

        private static void MaskAndReleaseWinKeys()
        {
            // Unassigned VK 0xE8 masks any leaked LWin DOWN so Windows cancels the Start Menu gesture
            NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
            NativeMethods.keybd_event(0xE8, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0x5B, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0x5C, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void ReleaseWinKeys()
        {
            NativeMethods.keybd_event(0x5B, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0x5C, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0x11, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0xA2, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0xA3, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0x10, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0xA0, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0xA1, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0x12, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0xA4, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            NativeMethods.keybd_event(0xA5, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_ctx.IsPaused)
            {
                var info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                // Do not touch our own injected keys!
                if ((info.flags & NativeMethods.LLKHF_INJECTED) == 0)
                {
                    long now = _clock.ElapsedMilliseconds;
                    bool isKeyUp = (info.flags & 0x80) != 0; // LLKHF_UP
                    uint vk = info.vkCode;

                    // Track physical/firmware LWin timing so we can catch Win+R even if WM_INPUT arrives 2-5ms late
                    if (vk == 0x5B)
                    {
                        if (!isKeyUp)
                        {
                            _lastLWinDownMs = now;
                            if (now < _suppressWin2UntilMs)
                            {
                                _swallowedLWinDown = true;
                                return (IntPtr)1;
                            }
                        }
                        else
                        {
                            // NEVER swallow LWin UP unless WE swallowed LWin DOWN (prevents stuck Win key!)
                            if (_swallowedLWinDown)
                            {
                                _swallowedLWinDown = false;
                                return (IntPtr)1;
                            }
                        }
                        return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                    }

                    if (vk == 0x5C)
                    {
                        if (!isKeyUp && now < _suppressWin2UntilMs)
                        {
                            _swallowedRWinDown = true;
                            return (IntPtr)1;
                        }
                        if (isKeyUp && _swallowedRWinDown)
                        {
                            _swallowedRWinDown = false;
                            return (IntPtr)1;
                        }
                        return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                    }

                    // Block firmware Alt+Esc macro from XFAR G10 Trigger 3 (Middle Button / 0x04)
                    if (!IsDefault(_ctx.Config.Button0x04))
                    {
                        if (vk == 0xA4 || vk == 0x12) // VK_LMENU / VK_MENU
                        {
                            if (!isKeyUp)
                            {
                                _lastLAltDownMs = now;
                                if (now < _suppressMidMacroUntilMs)
                                {
                                    _swallowedLAltDown = true;
                                    return (IntPtr)1;
                                }
                                _unswallowedLAltHeld = true;
                            }
                            else
                            {
                                _unswallowedLAltHeld = false;
                                if (_swallowedLAltDown)
                                {
                                    _swallowedLAltDown = false;
                                    return (IntPtr)1;
                                }
                            }
                        }
                        else if (vk == 0x1B) // VK_ESCAPE
                        {
                            if (!isKeyUp && (now < _suppressMidMacroUntilMs || ((now - _lastLAltDownMs) >= 0 && (now - _lastLAltDownMs) <= 45)))
                            {
                                _suppressMidMacroUntilMs = now + 250;
                                if (_unswallowedLAltHeld)
                                {
                                    _unswallowedLAltHeld = false;
                                    NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                                    NativeMethods.keybd_event(0xE8, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                                    NativeMethods.keybd_event(0xA4, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                                    NativeMethods.keybd_event(0x12, 0, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                                }
                                return (IntPtr)1;
                            }
                            if (isKeyUp && now < _suppressMidMacroUntilMs)
                            {
                                return (IntPtr)1;
                            }
                        }
                    }

                    // A4Tech firmware sends LWin DOWN -> R in ~12-75ms (Delay 64ms on wireless / 500Hz)
                    if (vk == 0x52)
                    {
                        if (!isKeyUp && (now - _lastLWinDownMs) >= 0 && (now - _lastLWinDownMs) <= 105 && now >= _suppressWin2UntilMs)
                        {
                            _swallowedWin2RDown = true;
                            Trigger0x40Button("HOOK LWin+R", "");
                            return (IntPtr)1;
                        }
                        if (isKeyUp && _swallowedWin2RDown)
                        {
                            _swallowedWin2RDown = false;
                            return (IntPtr)1;
                        }
                    }

                    if (now < _suppressWin2UntilMs)
                    {
                        // Suppress ONLY the www.win2.cn/g10 + Enter sequence emitted by the mouse firmware
                        if (vk == 0x52 || vk == 0x57 || vk == 0xBE || vk == 0x49 ||
                            vk == 0x4E || vk == 0x32 || vk == 0x43 || vk == 0xBF ||
                            vk == 0xBA || vk == 0x47 || vk == 0x31 || vk == 0x30 || vk == 0x0D)
                        {
                            return (IntPtr)1;
                        }
                    }
                }
            }
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_ctx.IsPaused)
            {
                int msg = wParam.ToInt32();
                var info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));

                // Skip injected events so our own remapped clicks work normally
                if ((info.flags & NativeMethods.LLMHF_INJECTED) == 0)
                {
                    if (msg == NativeMethods.WM_XBUTTONDOWN || msg == NativeMethods.WM_XBUTTONUP)
                    {
                        int xButton = (int)((info.mouseData >> 16) & 0xFFFF);
                        if (xButton == 1 && !IsDefault(_ctx.Config.Button0x08))
                            return (IntPtr)1;
                        if (xButton == 2 && !IsDefault(_ctx.Config.Button0x10))
                            return (IntPtr)1;
                    }
                    else if (msg == NativeMethods.WM_MBUTTONDOWN)
                    {
                        if (!IsDefaultOrSame(_ctx.Config.Button0x04, "MIDDLE_CLICK"))
                        {
                            _swallowedMBtnDown = true;
                            return (IntPtr)1;
                        }
                    }
                    else if (msg == NativeMethods.WM_MBUTTONUP)
                    {
                        if (_swallowedMBtnDown)
                        {
                            _swallowedMBtnDown = false;
                            return (IntPtr)1;
                        }
                    }
                    else if (msg == NativeMethods.WM_LBUTTONDOWN)
                    {
                        if (!IsDefaultOrSame(_ctx.Config.Button0x01, "LEFT_CLICK"))
                        {
                            _swallowedLBtnDown = true;
                            return (IntPtr)1;
                        }
                    }
                    else if (msg == NativeMethods.WM_LBUTTONUP)
                    {
                        if (_swallowedLBtnDown)
                        {
                            _swallowedLBtnDown = false;
                            return (IntPtr)1;
                        }
                    }
                    else if (msg == NativeMethods.WM_RBUTTONDOWN)
                    {
                        if (!IsDefaultOrSame(_ctx.Config.Button0x02, "RIGHT_CLICK"))
                        {
                            _swallowedRBtnDown = true;
                            return (IntPtr)1;
                        }
                    }
                    else if (msg == NativeMethods.WM_RBUTTONUP)
                    {
                        if (_swallowedRBtnDown)
                        {
                            _swallowedRBtnDown = false;
                            return (IntPtr)1;
                        }
                    }
                    else if (msg == NativeMethods.WM_MOUSEWHEEL)
                    {
                        short delta = (short)((info.mouseData >> 16) & 0xFFFF);
                        if (delta > 0 && !IsDefault(_ctx.Config.ScrollUp))
                        {
                            _ctx.LogEvent("SCROLL UP -> " + _ctx.Config.ScrollUp, Color.Cyan, false);
                            ActionExecutor.Execute(_ctx.Config.ScrollUp, _ctx);
                            return (IntPtr)1;
                        }
                        if (delta < 0 && !IsDefault(_ctx.Config.ScrollDown))
                        {
                            _ctx.LogEvent("SCROLL DOWN -> " + _ctx.Config.ScrollDown, Color.Cyan, false);
                            ActionExecutor.Execute(_ctx.Config.ScrollDown, _ctx);
                            return (IntPtr)1;
                        }
                    }
                }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private static bool IsDefault(string action)
        {
            return string.IsNullOrWhiteSpace(action) || action.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDefaultOrSame(string action, string sameClick)
        {
            return IsDefault(action) || action.Equals(sameClick, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetDeviceName(IntPtr hDevice)
        {
            uint size = 0;
            NativeMethods.GetRawInputDeviceInfo(hDevice, NativeMethods.RIDI_DEVICENAME, IntPtr.Zero, ref size);
            if (size == 0) return null;
            var sb = new StringBuilder((int)size);
            if (NativeMethods.GetRawInputDeviceInfo(hDevice, NativeMethods.RIDI_DEVICENAME, sb, ref size) == uint.MaxValue)
                return null;
            return sb.ToString();
        }

        private static NativeMethods.RID_DEVICE_INFO GetDeviceInfo(IntPtr hDevice)
        {
            var info = new NativeMethods.RID_DEVICE_INFO();
            uint size = (uint)Marshal.SizeOf(typeof(NativeMethods.RID_DEVICE_INFO));
            info.cbSize = size;
            NativeMethods.GetRawInputDeviceInfo(hDevice, NativeMethods.RIDI_DEVICEINFO, ref info, ref size);
            return info;
        }
    }

    internal static class ActionExecutor
    {
        public static void Execute(string rawAction, RemapperContext ctx)
        {
            if (string.IsNullOrWhiteSpace(rawAction)) return;
            string act = rawAction.Trim().ToUpperInvariant();

            switch (act)
            {
                case "DEFAULT": return;

                case "VOL_UP": TapKey(0xAF); return;
                case "VOL_DOWN": TapKey(0xAE); return;
                case "MUTE": TapKey(0xAD); return;
                case "PLAY_PAUSE": TapKey(0xB3); return;
                case "NEXT_TRACK": TapKey(0xB0); return;
                case "PREV_TRACK": TapKey(0xB1); return;

                case "SPEED_UP": ChangeMouseSpeed(ctx, +ctx.Config.SpeedStep); return;
                case "SPEED_DOWN": ChangeMouseSpeed(ctx, -ctx.Config.SpeedStep); return;
                case "SPEED_RESET": SetMouseSpeed(ctx, 10); return;
                case "SPEED_CYCLE": CycleMouseSpeed(ctx); return;

                case "DOUBLE_CLICK": DoubleLeftClick(); return;
                case "LEFT_CLICK": ClickMouseButton(NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP, 0); return;
                case "RIGHT_CLICK": ClickMouseButton(NativeMethods.MOUSEEVENTF_RIGHTDOWN, NativeMethods.MOUSEEVENTF_RIGHTUP, 0); return;
                case "MIDDLE_CLICK": ClickMouseButton(NativeMethods.MOUSEEVENTF_MIDDLEDOWN, NativeMethods.MOUSEEVENTF_MIDDLEUP, 0); return;
                case "BACK": ClickMouseButton(NativeMethods.MOUSEEVENTF_XDOWN, NativeMethods.MOUSEEVENTF_XUP, 1); return;
                case "FORWARD": ClickMouseButton(NativeMethods.MOUSEEVENTF_XDOWN, NativeMethods.MOUSEEVENTF_XUP, 2); return;

                case "COPY": SendCombo(new byte[] { 0x11 }, 0x43); return;
                case "PASTE": SendCombo(new byte[] { 0x11 }, 0x56); return;
                case "CUT": SendCombo(new byte[] { 0x11 }, 0x58); return;
                case "UNDO": SendCombo(new byte[] { 0x11 }, 0x5A); return;
                case "REDO": SendCombo(new byte[] { 0x11 }, 0x59); return;
                case "SELECT_ALL": SendCombo(new byte[] { 0x11 }, 0x41); return;
                case "CLOSE_TAB": SendCombo(new byte[] { 0x11 }, 0x57); return;
                case "NEW_TAB": SendCombo(new byte[] { 0x11 }, 0x54); return;
                case "ALT_TAB": SendCombo(new byte[] { 0x12 }, 0x09); return;
                case "WIN_D": SendCombo(new byte[] { 0x5B }, 0x44); return;
                case "SCREENSHOT": SendCombo(new byte[] { 0x5B, 0x10 }, 0x53); return;
                case "TASK_MGR": SendCombo(new byte[] { 0x11, 0x10 }, 0x1B); return;

                default:
                    SendCustomCombo(act);
                    return;
            }
        }

        private static int GetMouseSpeed()
        {
            int speed = 10;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSESPEED, 0, ref speed, 0);
            return speed;
        }

        private static void SetMouseSpeed(RemapperContext ctx, int speed)
        {
            if (speed < 1) speed = 1;
            if (speed > 20) speed = 20;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSESPEED, 0, new IntPtr(speed), NativeMethods.SPIF_SENDCHANGE);
            ctx.ShowSpeedOsd(speed);
            int dpi = ButtonConfig.SpeedToDpi(speed);
            ctx.LogEvent(string.Format("DPI (X={0}, Y={0}) [{1}: {2}/20]", dpi, I18n.T("log_win_speed"), speed), Color.Orange, false);
        }

        private static void ChangeMouseSpeed(RemapperContext ctx, int delta)
        {
            SetMouseSpeed(ctx, GetMouseSpeed() + delta);
        }

        private static int _cycleIdx = -1;

        private static void CycleMouseSpeed(RemapperContext ctx)
        {
            int[] values = ctx.Config.GetCycleArray();
            if (values.Length == 0) return;

            // Advance strictly through every active DPI preset in order
            int current = GetMouseSpeed();
            if (_cycleIdx < 0 || _cycleIdx >= values.Length || values[_cycleIdx] != current)
            {
                int found = -1;
                for (int i = 0; i < values.Length; i++)
                {
                    if (values[i] == current) { found = i; break; }
                }
                _cycleIdx = found;
            }
            _cycleIdx = (_cycleIdx + 1) % values.Length;
            SetMouseSpeed(ctx, values[_cycleIdx]);
        }

        private static byte GetScanCode(byte vk)
        {
            if (vk == 0x13) return 0x45; // VK_PAUSE hardware scan code
            return (byte)NativeMethods.MapVirtualKey(vk, 0);
        }

        private static bool IsExtendedMediaKey(byte vk)
        {
            return vk >= 0xAD && vk <= 0xB3;
        }

        private static void TapKey(byte vk)
        {
            if (IsExtendedMediaKey(vk))
            {
                NativeMethods.keybd_event(vk, 0, NativeMethods.KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
                NativeMethods.keybd_event(vk, 0, NativeMethods.KEYEVENTF_EXTENDEDKEY | NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
                return;
            }
            byte scan = GetScanCode(vk);
            NativeMethods.keybd_event(vk, scan, 0, UIntPtr.Zero);
            NativeMethods.keybd_event(vk, scan, NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void SendCombo(byte[] modifiers, byte key)
        {
            foreach (var m in modifiers)
                NativeMethods.keybd_event(m, GetScanCode(m), 0, UIntPtr.Zero);
            TapKey(key);
            for (int i = modifiers.Length - 1; i >= 0; i--)
                NativeMethods.keybd_event(modifiers[i], GetScanCode(modifiers[i]), NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static void SendModifiersOnly(byte[] modifiers)
        {
            try
            {
                foreach (var m in modifiers)
                    NativeMethods.keybd_event(m, GetScanCode(m), 0, UIntPtr.Zero);
                System.Threading.Thread.Sleep(15);
            }
            finally
            {
                for (int i = modifiers.Length - 1; i >= 0; i--)
                    NativeMethods.keybd_event(modifiers[i], GetScanCode(modifiers[i]), NativeMethods.KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
        }

        private static void DoubleLeftClick()
        {
            ClickMouseButton(NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP, 0);
            System.Threading.Thread.Sleep(15);
            ClickMouseButton(NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP, 0);
        }

        private static void ClickMouseButton(uint down, uint up, uint data)
        {
            NativeMethods.mouse_event(down, 0, 0, data, UIntPtr.Zero);
            NativeMethods.mouse_event(up, 0, 0, data, UIntPtr.Zero);
        }

        private static void SendCustomCombo(string spec)
        {
            var parts = spec.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            var mods = new List<byte>();
            byte mainKey = 0;

            foreach (var p in parts)
            {
                string t = p.Trim().ToUpperInvariant();
                if (t == "CTRL" || t == "CONTROL") mods.Add(0x11);
                else if (t == "SHIFT") mods.Add(0x10);
                else if (t == "ALT") mods.Add(0x12);
                else if (t == "WIN" || t == "LWIN") mods.Add(0x5B);
                else
                {
                    byte vk = ResolveVk(t);
                    if (vk != 0) mainKey = vk;
                }
            }

            if (mainKey != 0)
                SendCombo(mods.ToArray(), mainKey);
            else if (mods.Count > 0)
                SendModifiersOnly(mods.ToArray());
        }

        internal static string FormatComboHex(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return "";
            var parts = spec.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            var hexList = new List<string>();
            foreach (var p in parts)
            {
                string t = p.Trim().ToUpperInvariant();
                byte vk = 0;
                if (t == "CTRL" || t == "CONTROL") vk = 0x11;
                else if (t == "SHIFT") vk = 0x10;
                else if (t == "ALT") vk = 0x12;
                else if (t == "WIN" || t == "LWIN") vk = 0x5B;
                else vk = ResolveVk(t);
                if (vk != 0) hexList.Add("0x" + vk.ToString("X2"));
            }
            return string.Join(" + ", hexList.ToArray());
        }

        private static byte ResolveVk(string token)
        {
            if (token.Length == 1)
            {
                char c = token[0];
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                    return (byte)c;
            }
            if (token.StartsWith("VK_") && token.Length == 5)
            {
                byte hexVk;
                if (byte.TryParse(token.Substring(3), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out hexVk))
                    return hexVk;
            }
            if (token.StartsWith("F") && token.Length <= 3)
            {
                int fn;
                if (int.TryParse(token.Substring(1), out fn) && fn >= 1 && fn <= 24)
                    return (byte)(0x6F + fn);
            }
            switch (token)
            {
                case "ENTER": case "RETURN": return 0x0D;
                case "ESC": case "ESCAPE": return 0x1B;
                case "SPACE": case "ESPACO": return 0x20;
                case "TAB": return 0x09;
                case "BACKSPACE": return 0x08;
                case "DELETE": case "DEL": return 0x2E;
                case "INSERT": case "INS": return 0x2D;
                case "HOME": return 0x24;
                case "END": return 0x23;
                case "PGUP": case "PAGEUP": return 0x21;
                case "PGDN": case "PAGEDOWN": return 0x22;
                case "LEFT": return 0x25;
                case "UP": return 0x26;
                case "RIGHT": return 0x27;
                case "DOWN": return 0x28;
                case "PRINTSCREEN": return 0x2C;
                case "CAPSLOCK": return 0x14;
                case "NUMLOCK": return 0x90;
                case "SCROLLLOCK": return 0x91;
                case "PAUSE": return 0x13;
                case "BREAK": return 0x03;
                case "MENU": case "APPS": return 0x5D;
                case "NUM_*": return 0x6A;
                case "NUM_+": return 0x6B;
                case "NUM_SEP": return 0x6C;
                case "NUM_-": return 0x6D;
                case "NUM_.": return 0x6E;
                case "NUM_/": return 0x6F;
                case "MINUS": return 0xBD;
                case "PLUS": return 0xBB;
                case "COMMA": return 0xBC;
                case "PERIOD": return 0xBE;
                case "SLASH": return 0xBF;
                case "SEMICOLON": return 0xBA;
                case "GRAVE": return 0xC0;
                case "LBRACKET": return 0xDB;
                case "BACKSLASH": return 0xDC;
                case "RBRACKET": return 0xDD;
                case "QUOTE": return 0xDE;
                case "OEM8": return 0xDF;
                case "OEM102": return 0xE2;
                case "ABNT_C1": return 0xC1;
                case "ABNT_C2": return 0xC2;
                case "MUTE": return 0xAD;
                case "VOL_DOWN": return 0xAE;
                case "VOL_UP": return 0xAF;
                default: return 0;
            }
        }
    }

    internal class CursorSchemeItem
    {
        public string Name;
        public string RawValues;
        public override string ToString() { return Name; }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return DwmThemeHelper.SurfaceDark; } }
        public override Color MenuBorder { get { return DwmThemeHelper.BorderDark; } }
        public override Color MenuItemBorder { get { return DwmThemeHelper.AccentBlue; } }
        public override Color MenuItemSelected { get { return DwmThemeHelper.InputDark; } }
        public override Color MenuItemSelectedGradientBegin { get { return DwmThemeHelper.InputDark; } }
        public override Color MenuItemSelectedGradientEnd { get { return DwmThemeHelper.InputDark; } }
        public override Color ImageMarginGradientBegin { get { return DwmThemeHelper.BgDark; } }
        public override Color ImageMarginGradientMiddle { get { return DwmThemeHelper.BgDark; } }
        public override Color ImageMarginGradientEnd { get { return DwmThemeHelper.BgDark; } }
        public override Color SeparatorDark { get { return DwmThemeHelper.BorderDark; } }
        public override Color SeparatorLight { get { return DwmThemeHelper.SurfaceDark; } }
        public override Color CheckBackground { get { return DwmThemeHelper.AccentBlue; } }
        public override Color CheckSelectedBackground { get { return DwmThemeHelper.AccentBlue; } }
        public override Color CheckPressedBackground { get { return DwmThemeHelper.AccentBlue; } }
    }

    internal static class DwmThemeHelper
    {
        // A4Tech teal/petrol dark palette (exact logo color #136976)
        public static readonly Color BgDark = Color.FromArgb(20, 24, 31);         // #14181F
        public static readonly Color SurfaceDark = Color.FromArgb(25, 31, 41);    // #191F29
        public static readonly Color InputDark = Color.FromArgb(32, 39, 51);      // #202733
        public static readonly Color BorderDark = Color.FromArgb(46, 58, 70);     // #2E3A46
        public static readonly Color TextLight = Color.FromArgb(228, 234, 242);   // #E4EAF2
        public static readonly Color TextMuted = Color.FromArgb(148, 160, 178);   // #94A0B2
        public static readonly Color TealPrimary = Color.FromArgb(19, 105, 118);  // #136976 (A4Tech logo)
        public static readonly Color AccentBlue = Color.FromArgb(42, 178, 194);   // #2AB2C2 (bright A4Tech cyan)
        public static readonly Color TabActiveBg = Color.FromArgb(19, 54, 60);    // #13363C

        public static void RoundControl(Control ctrl, int radius)
        {
            if (ctrl == null || !ctrl.IsHandleCreated) return;
            try
            {
                IntPtr rgn = NativeMethods.CreateRoundRectRgn(0, 0, ctrl.Width + 1, ctrl.Height + 1, radius, radius);
                ctrl.Region = Region.FromHrgn(rgn);
                NativeMethods.DeleteObject(rgn);
            }
            catch { }
        }

        public static System.Drawing.Drawing2D.GraphicsPath CreateRoundRectPath(Rectangle r, int radius)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void ApplyDarkRounded(Form form)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                IntPtr rgn = NativeMethods.CreateRoundRectRgn(0, 0, form.Width + 1, form.Height + 1, 18, 18);
                form.Region = Region.FromHrgn(rgn);
                NativeMethods.DeleteObject(rgn);
            }
            catch { }
            try
            {
                int dark = 1;
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            }
            catch { }
            try
            {
                int round = NativeMethods.DWMWCP_ROUND;
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            }
            catch { }
        }

        public static void EnableDrag(Control ctrl, Form form)
        {
            ctrl.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(form.Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HT_CAPTION, 0);
                }
            };
        }

        public static Panel BuildTitleBar(Form form, string title, bool allowMinimize, bool allowMaximize)
        {
            var bar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = BgDark,
                Padding = new Padding(14, 0, 12, 0)
            };
            EnableDrag(bar, form);

            int textX = 16;
            try
            {
                Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (appIcon != null)
                {
                    var pic = new PictureBox
                    {
                        Image = appIcon.ToBitmap(),
                        SizeMode = PictureBoxSizeMode.Zoom,
                        Size = new Size(18, 18),
                        Location = new Point(14, 11),
                        BackColor = BgDark
                    };
                    EnableDrag(pic, form);
                    bar.Controls.Add(pic);
                    textX = 38;
                }
            }
            catch { }

            var lbl = new Label
            {
                Name = "TitleBarLabel",
                Text = title,
                ForeColor = TextLight,
                Font = new Font("Segoe UI", 9.6f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(textX, 10)
            };
            EnableDrag(lbl, form);
            bar.Controls.Add(lbl);

            var dots = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 10, 6, 0),
                BackColor = BgDark
            };

            if (allowMinimize)
            {
                var btnMin = MakeDotButton(Color.FromArgb(245, 130, 32), "Minimizar");
                btnMin.Click += (s, e) => form.WindowState = FormWindowState.Minimized;
                dots.Controls.Add(btnMin);
            }

            if (allowMaximize)
            {
                var btnMax = MakeDotButton(Color.FromArgb(19, 105, 118), "Maximizar");
                btnMax.Click += (s, e) =>
                {
                    form.WindowState = (form.WindowState == FormWindowState.Maximized)
                        ? FormWindowState.Normal
                        : FormWindowState.Maximized;
                };
                dots.Controls.Add(btnMax);
            }

            var btnClose = MakeDotButton(Color.FromArgb(215, 75, 85), "Fechar");
            btnClose.Click += (s, e) => form.Close();
            dots.Controls.Add(btnClose);

            bar.Controls.Add(dots);
            return bar;
        }

        private static Control MakeDotButton(Color dotColor, string tooltip)
        {
            var p = new Panel
            {
                Size = new Size(16, 16),
                Margin = new Padding(6, 2, 0, 0),
                Cursor = Cursors.Hand,
                BackColor = BgDark
            };
            bool hover = false;
            p.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color c = hover ? ControlPaint.Light(dotColor, 0.25f) : dotColor;
                using (var b = new SolidBrush(c))
                    e.Graphics.FillEllipse(b, 1, 1, 13, 13);
            };
            p.MouseEnter += (s, e) => { hover = true; p.Invalidate(); };
            p.MouseLeave += (s, e) => { hover = false; p.Invalidate(); };
            return p;
        }

        public static void StyleButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = InputDark;
            btn.ForeColor = TextLight;
            btn.FlatAppearance.BorderColor = Color.FromArgb(42, 68, 76);
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(23, 74, 84);
            btn.FlatAppearance.MouseDownBackColor = TealPrimary;
            btn.Cursor = Cursors.Hand;
            btn.HandleCreated += (s, e) => RoundControl(btn, 10);
            btn.Resize += (s, e) => RoundControl(btn, 10);
        }

        public static void StyleAccentButton(Button btn, Color textColor, Color hoverBg, Color downBg)
        {
            StyleButton(btn);
            btn.ForeColor = textColor;
            btn.FlatAppearance.MouseOverBackColor = hoverBg;
            btn.FlatAppearance.MouseDownBackColor = downBg;
        }

        public static void StyleComboOwnerDraw(ComboBox cb)
        {
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = 22;
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = InputDark;
            cb.ForeColor = TextLight;
            cb.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= cb.Items.Count) return;
                bool isSelected = (e.State & DrawItemState.Selected) != 0;
                Color bg = isSelected ? TealPrimary : InputDark;
                Color fg = isSelected ? Color.White : TextLight;
                using (var b = new SolidBrush(bg))
                    e.Graphics.FillRectangle(b, e.Bounds);
                string text = cb.Items[e.Index].ToString();
                Rectangle textRect = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, Math.Max(1, e.Bounds.Width - 10), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, cb.Font, textRect, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
        }
    }

    internal class DarkSelectPopup : Form
    {
        private readonly List<object> _items;
        private int _hoverIndex;
        private int _scrollOffset;
        private readonly int _itemHeight = 26;
        private readonly int _maxVisible = 11;
        private readonly Action<int> _onCommit;
        private readonly Action<int> _onPreview;
        private readonly string _highlightCode;
        private readonly bool _forceOrange;
        private readonly Font _font = new Font("Segoe UI", 9.0f);

        public DarkSelectPopup(List<object> items, int initialIndex, int width, Point screenPos, Action<int> onCommit, Action<int> onPreview, string highlightCode, bool forceOrange)
        {
            _items = items;
            _hoverIndex = initialIndex >= 0 ? initialIndex : 0;
            _onCommit = onCommit;
            _onPreview = onPreview;
            _highlightCode = highlightCode;
            _forceOrange = forceOrange;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = DwmThemeHelper.InputDark;
            StartPosition = FormStartPosition.Manual;

            int visibleCount = Math.Min(_items.Count, _maxVisible);
            int totalH = visibleCount * _itemHeight + 8;
            Size = new Size(Math.Max(180, width), totalH);

            // Ensure popup stays on screen
            var area = Screen.FromPoint(screenPos).WorkingArea;
            int px = screenPos.X;
            int py = screenPos.Y;
            if (py + Height > area.Bottom) py = Math.Max(area.Top, screenPos.Y - Height - 30);
            if (px + Width > area.Right) px = Math.Max(area.Left, area.Right - Width);
            Location = new Point(px, py);

            EnsureVisible(_hoverIndex);

            HandleCreated += (s, e) => DwmThemeHelper.RoundControl(this, 10);
            Deactivate += (s, e) => { try { Close(); } catch { } };
            KeyPreview = true;
        }

        private int MaxScroll()
        {
            return Math.Max(0, _items.Count - _maxVisible);
        }

        private void EnsureVisible(int idx)
        {
            if (idx < _scrollOffset) _scrollOffset = idx;
            else if (idx >= _scrollOffset + _maxVisible) _scrollOffset = idx - _maxVisible + 1;
            _scrollOffset = Math.Max(0, Math.Min(MaxScroll(), _scrollOffset));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Down)
            {
                if (_hoverIndex < _items.Count - 1)
                {
                    _hoverIndex++;
                    EnsureVisible(_hoverIndex);
                    Invalidate();
                    if (_onPreview != null) _onPreview(_hoverIndex);
                }
                return true;
            }
            if (keyData == Keys.Up)
            {
                if (_hoverIndex > 0)
                {
                    _hoverIndex--;
                    EnsureVisible(_hoverIndex);
                    Invalidate();
                    if (_onPreview != null) _onPreview(_hoverIndex);
                }
                return true;
            }
            if (keyData == Keys.Enter)
            {
                int chosen = _hoverIndex;
                Close();
                if (chosen >= 0 && chosen < _items.Count) _onCommit(chosen);
                return true;
            }
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int delta = e.Delta > 0 ? -2 : 2;
            _scrollOffset = Math.Max(0, Math.Min(MaxScroll(), _scrollOffset + delta));
            Invalidate();
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = _scrollOffset + ((e.Y - 4) / _itemHeight);
            if (idx >= 0 && idx < _items.Count && idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
                if (_onPreview != null) _onPreview(_hoverIndex);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int idx = _scrollOffset + ((e.Y - 4) / _itemHeight);
            if (idx >= 0 && idx < _items.Count && e.Button == MouseButtons.Left)
            {
                Close();
                _onCommit(idx);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            bool hasScroll = _items.Count > _maxVisible;
            int contentRight = hasScroll ? Width - 12 : Width - 4;
            int visibleCount = Math.Min(_items.Count, _maxVisible);

            for (int i = 0; i < visibleCount; i++)
            {
                int itemIdx = _scrollOffset + i;
                if (itemIdx >= _items.Count) break;
                Rectangle rowRect = new Rectangle(4, 4 + i * _itemHeight, contentRight - 4, _itemHeight - 1);
                bool hovered = (itemIdx == _hoverIndex);

                if (hovered)
                {
                    using (var path = DwmThemeHelper.CreateRoundRectPath(rowRect, 5))
                    using (var b = new SolidBrush(DwmThemeHelper.TealPrimary))
                        g.FillPath(b, path);
                }

                string itemText = _items[itemIdx].ToString();
                var itemPreset = _items[itemIdx] as ActionPreset;
                bool isOriginDefault = (itemPreset != null && !string.IsNullOrEmpty(_highlightCode) &&
                    itemPreset.Code.Equals(_highlightCode, StringComparison.OrdinalIgnoreCase));
                bool isCustom = _forceOrange || (itemPreset != null && itemPreset.IsCustom);
                Color itemColor = hovered ? Color.White : (isCustom ? Color.FromArgb(245, 130, 32) : (isOriginDefault ? DwmThemeHelper.AccentBlue : DwmThemeHelper.TextLight));

                Rectangle txtRect = new Rectangle(rowRect.X + 8, rowRect.Y, Math.Max(1, rowRect.Width - 12), rowRect.Height);
                TextRenderer.DrawText(g, itemText, _font, txtRect,
                    itemColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            if (hasScroll)
            {
                Rectangle track = new Rectangle(Width - 9, 6, 5, Height - 12);
                using (var tb = new SolidBrush(DwmThemeHelper.BgDark))
                using (var tPath = DwmThemeHelper.CreateRoundRectPath(track, 2))
                    g.FillPath(tb, tPath);

                float ratio = (float)_maxVisible / _items.Count;
                int thumbH = Math.Max(26, (int)(track.Height * ratio));
                int maxS = MaxScroll();
                int thumbY = track.Y + (maxS > 0 ? (int)((track.Height - thumbH) * ((float)_scrollOffset / maxS)) : 0);
                Rectangle thumb = new Rectangle(track.X, thumbY, track.Width, thumbH);
                using (var thb = new SolidBrush(DwmThemeHelper.TealPrimary))
                using (var thPath = DwmThemeHelper.CreateRoundRectPath(thumb, 2))
                    g.FillPath(thb, thPath);
            }

            using (var pen = new Pen(DwmThemeHelper.TealPrimary, 1f))
            using (var borderPath = DwmThemeHelper.CreateRoundRectPath(new Rectangle(0, 0, Width - 1, Height - 1), 6))
                g.DrawPath(pen, borderPath);
        }
    }

    internal class DarkSelectControl : Control
    {
        public readonly List<object> Items = new List<object>();
        public string HighlightCode = null;
        public bool ForceOrange = false;
        private int _selectedIndex = -1;
        private bool _hover = false;
        public event EventHandler SelectionCommitted;
        public event EventHandler<int> PreviewIndexChanged;

        public DarkSelectControl()
        {
            DoubleBuffered = true;
            Height = 28;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.0f);
            TabStop = true;
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int v = (value >= 0 && value < Items.Count) ? value : -1;
                if (_selectedIndex != v) { _selectedIndex = v; Invalidate(); }
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < Items.Count) ? Items[_selectedIndex] : null; }
            set
            {
                int idx = Items.IndexOf(value);
                if (idx >= 0) SelectedIndex = idx;
            }
        }

        public void OpenPopup()
        {
            if (Items.Count == 0) return;
            Point pos = PointToScreen(new Point(0, Height + 2));
            var popup = new DarkSelectPopup(Items, _selectedIndex, Width, pos, chosen =>
            {
                SelectedIndex = chosen;
                if (SelectionCommitted != null) SelectionCommitted(this, EventArgs.Empty);
            }, previewIdx =>
            {
                if (PreviewIndexChanged != null) PreviewIndexChanged(this, previewIdx);
            }, HighlightCode, ForceOrange);
            popup.Show();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                OpenPopup();
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                OpenPopup();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);

            Color bg = _hover ? Color.FromArgb(37, 46, 59) : DwmThemeHelper.InputDark;
            Color border = (_hover || Focused) ? DwmThemeHelper.TealPrimary : DwmThemeHelper.BorderDark;

            using (var path = DwmThemeHelper.CreateRoundRectPath(rect, 6))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                using (var p = new Pen(border, 1f)) g.DrawPath(p, path);
            }

            string text = SelectedItem != null ? SelectedItem.ToString() : "";
            var selPreset = SelectedItem as ActionPreset;
            bool isOriginDefault = (selPreset != null && !string.IsNullOrEmpty(HighlightCode) &&
                selPreset.Code.Equals(HighlightCode, StringComparison.OrdinalIgnoreCase));
            bool isCustom = ForceOrange || (selPreset != null && selPreset.IsCustom);
            Color textColor = isCustom ? Color.FromArgb(245, 130, 32) : (isOriginDefault ? DwmThemeHelper.AccentBlue : DwmThemeHelper.TextLight);
            Rectangle txtRect = new Rectangle(10, 0, Math.Max(1, Width - 32), Height);
            TextRenderer.DrawText(g, text, Font, txtRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Clean modern chevron arrow
            int cx = Width - 14;
            int cy = Height / 2;
            using (var ap = new Pen(DwmThemeHelper.AccentBlue, 1.6f))
            {
                g.DrawLine(ap, cx - 4, cy - 2, cx, cy + 2);
                g.DrawLine(ap, cx, cy + 2, cx + 4, cy - 2);
            }
        }
    }

    internal class KeyRecorderFilter : IMessageFilter
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private readonly Form _owner;
        private readonly Func<bool> _isRecording;
        private readonly Func<Keys, bool, bool> _onKey;

        public KeyRecorderFilter(Form owner, Func<bool> isRecording, Func<Keys, bool, bool> onKey)
        {
            _owner = owner;
            _isRecording = isRecording;
            _onKey = onKey;
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (!_isRecording() || _owner == null || _owner.IsDisposed)
                return false;

            if (Form.ActiveForm != _owner && !_owner.ContainsFocus)
                return false;

            int msg = m.Msg;
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                Keys vk = (Keys)m.WParam.ToInt32();
                return _onKey(vk, false);
            }
            if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
            {
                Keys vk = (Keys)m.WParam.ToInt32();
                if (vk == Keys.PrintScreen || vk == Keys.Pause || vk == Keys.Cancel)
                    return _onKey(vk, false);
                return _onKey(vk, true);
            }
            return false;
        }
    }

    internal class RoundedKeyBox : Control
    {
        private string _displayText = I18n.T("rec_prompt");
        private bool _hasValue = false;
        private bool _recording = false;

        public RoundedKeyBox()
        {
            SetStyle(ControlStyles.Selectable, true);
            DoubleBuffered = true;
            Height = 28;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.2f);
            TabStop = true;
        }

        public void SetState(string text, bool hasValue, bool recording)
        {
            _displayText = string.IsNullOrEmpty(text) ? I18n.T("rec_prompt") : text;
            _hasValue = hasValue;
            _recording = recording;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color border = (_recording || _hasValue) ? DwmThemeHelper.TealPrimary : DwmThemeHelper.BorderDark;
            Color fg = (_recording || _hasValue) ? DwmThemeHelper.AccentBlue : DwmThemeHelper.TextMuted;
            Font f = _hasValue ? new Font(Font, FontStyle.Bold) : Font;

            using (var path = DwmThemeHelper.CreateRoundRectPath(rect, 6))
            {
                using (var b = new SolidBrush(DwmThemeHelper.InputDark)) g.FillPath(b, path);
                using (var p = new Pen(border, _recording ? 1.5f : 1f)) g.DrawPath(p, path);
            }

            Rectangle txtRect = new Rectangle(10, 0, Math.Max(1, Width - 20), Height);
            TextRenderer.DrawText(g, _displayText, f, txtRect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (_hasValue) f.Dispose();
        }
    }

    internal class LanguagePopup : Form
    {
        private readonly LanguageOption[] _options;
        private readonly string _activeCode;
        private int _hoverIndex;
        private readonly int _rowHeight = 28;
        private readonly Action<LanguageOption> _onSelect;
        private readonly Font _fontNormal = new Font("Segoe UI", 9.2f, FontStyle.Regular);
        private readonly Font _fontBold = new Font("Segoe UI", 9.2f, FontStyle.Bold);

        public LanguagePopup(LanguageOption[] options, string activeCode, Point rightBottomScreen, Action<LanguageOption> onSelect)
        {
            _options = options;
            _activeCode = activeCode;
            _onSelect = onSelect;
            _hoverIndex = 0;
            for (int i = 0; i < _options.Length; i++)
            {
                if (_options[i].Code.Equals(_activeCode, StringComparison.OrdinalIgnoreCase))
                {
                    _hoverIndex = i;
                    break;
                }
            }

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(18, 23, 31);
            StartPosition = FormStartPosition.Manual;

            int w = 176;
            int h = _options.Length * _rowHeight + 10;
            Size = new Size(w, h);

            var area = Screen.FromPoint(rightBottomScreen).WorkingArea;
            int px = rightBottomScreen.X - w;
            int py = rightBottomScreen.Y;
            if (px < area.Left) px = area.Left + 4;
            if (px + w > area.Right) px = area.Right - w - 4;
            if (py + h > area.Bottom) py = Math.Max(area.Top, rightBottomScreen.Y - h - 34);
            Location = new Point(px, py);

            HandleCreated += (s, e) => DwmThemeHelper.RoundControl(this, 10);
            Deactivate += (s, e) => { try { Close(); } catch { } };
            KeyPreview = true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Down && _hoverIndex < _options.Length - 1)
            {
                _hoverIndex++;
                Invalidate();
                return true;
            }
            if (keyData == Keys.Up && _hoverIndex > 0)
            {
                _hoverIndex--;
                Invalidate();
                return true;
            }
            if (keyData == Keys.Enter && _hoverIndex >= 0 && _hoverIndex < _options.Length)
            {
                var opt = _options[_hoverIndex];
                Close();
                _onSelect(opt);
                return true;
            }
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = (e.Y - 5) / _rowHeight;
            if (idx >= 0 && idx < _options.Length && idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int idx = (e.Y - 5) / _rowHeight;
            if (idx >= 0 && idx < _options.Length && e.Button == MouseButtons.Left)
            {
                var opt = _options[idx];
                Close();
                _onSelect(opt);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            for (int i = 0; i < _options.Length; i++)
            {
                var opt = _options[i];
                bool isActive = opt.Code.Equals(_activeCode, StringComparison.OrdinalIgnoreCase);
                bool isHover = (i == _hoverIndex);
                Rectangle rowRect = new Rectangle(5, 5 + i * _rowHeight, Width - 10, _rowHeight - 2);

                if (isActive || isHover)
                {
                    Color fill = isActive ? Color.FromArgb(26, 40, 52) : Color.FromArgb(32, 42, 56);
                    using (var path = DwmThemeHelper.CreateRoundRectPath(rowRect, 6))
                    using (var b = new SolidBrush(fill))
                        g.FillPath(b, path);
                }

                if (isActive)
                {
                    int cx = rowRect.X + 11;
                    int cy = rowRect.Y + rowRect.Height / 2;
                    using (var pen = new Pen(DwmThemeHelper.AccentBlue, 2.0f))
                    {
                        pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                        pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                        pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                        g.DrawLines(pen, new[]
                        {
                            new Point(cx - 4, cy),
                            new Point(cx - 1, cy + 3),
                            new Point(cx + 5, cy - 4)
                        });
                    }
                }

                Rectangle txtRect = new Rectangle(rowRect.X + 26, rowRect.Y, Math.Max(1, rowRect.Width - 30), rowRect.Height);
                TextRenderer.DrawText(g, opt.Name, isActive ? _fontBold : _fontNormal, txtRect,
                    isActive ? DwmThemeHelper.AccentBlue : DwmThemeHelper.TextLight,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            using (var borderPen = new Pen(DwmThemeHelper.BorderDark, 1f))
            using (var borderPath = DwmThemeHelper.CreateRoundRectPath(new Rectangle(0, 0, Width - 1, Height - 1), 8))
                g.DrawPath(borderPen, borderPath);
        }
    }

    internal class LanguagePickerButton : Control
    {
        private bool _hover = false;
        private string _currentCode = "pt-BR";
        private readonly Font _font = new Font("Segoe UI", 8.6f, FontStyle.Bold);
        public event EventHandler<string> LanguageChanged;

        public LanguagePickerButton(string initialCode)
        {
            _currentCode = I18n.NormalizeCode(initialCode);
            DoubleBuffered = true;
            Size = new Size(76, 28);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public void SetCode(string code)
        {
            _currentCode = I18n.NormalizeCode(code);
            Invalidate();
        }

        private LanguageOption FindCurrent()
        {
            foreach (var opt in I18n.Supported)
                if (opt.Code.Equals(_currentCode, StringComparison.OrdinalIgnoreCase))
                    return opt;
            return I18n.Supported[0];
        }

        private void OpenMenu()
        {
            Point anchor = PointToScreen(new Point(Width, Height + 4));
            var popup = new LanguagePopup(I18n.Supported, _currentCode, anchor, opt =>
            {
                if (!opt.Code.Equals(_currentCode, StringComparison.OrdinalIgnoreCase))
                {
                    _currentCode = opt.Code;
                    Invalidate();
                    if (LanguageChanged != null) LanguageChanged(this, opt.Code);
                }
            });
            popup.Show();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                OpenMenu();
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down)
            {
                OpenMenu();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _hover ? Color.FromArgb(46, 58, 76) : Color.FromArgb(35, 44, 58);
            Color border = (_hover || Focused) ? DwmThemeHelper.TealPrimary : DwmThemeHelper.BorderDark;

            using (var path = DwmThemeHelper.CreateRoundRectPath(rect, 7))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                using (var p = new Pen(border, 1f)) g.DrawPath(p, path);
            }

            string shortTxt = FindCurrent().ShortCode;
            Rectangle txtRect = new Rectangle(8, 0, Math.Max(1, Width - 24), Height);
            TextRenderer.DrawText(g, shortTxt, _font, txtRect, DwmThemeHelper.TextLight,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // Small downward triangle matching reference UI
            int ax = Width - 15;
            int ay = Height / 2 - 2;
            using (var tb = new SolidBrush(DwmThemeHelper.TextLight))
            {
                g.FillPolygon(tb, new[]
                {
                    new Point(ax, ay),
                    new Point(ax + 7, ay),
                    new Point(ax + 3, ay + 5)
                });
            }
        }
    }

    internal class AboutLinkButton : Control
    {
        public string LabelText;
        public string Url;
        public string TooltipKey;
        private readonly string _kind;
        private bool _hover = false;
        private readonly Font _font = new Font("Segoe UI", 9.2f, FontStyle.Regular);

        public AboutLinkButton(string kind, string labelText, string url, string tooltipKey)
        {
            _kind = kind;
            LabelText = labelText;
            Url = url;
            TooltipKey = tooltipKey;
            DoubleBuffered = true;
            Size = new Size(112, 34);
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 8, 0);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Url) { UseShellExecute = true });
                }
                catch
                {
                    MessageBox.Show(I18n.T("link_open_error"), "A4Tech G10-810FL", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _hover ? Color.FromArgb(29, 46, 56) : DwmThemeHelper.InputDark;
            Color border = _hover ? DwmThemeHelper.AccentBlue : Color.FromArgb(46, 62, 74);

            using (var path = DwmThemeHelper.CreateRoundRectPath(rect, 8))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                using (var p = new Pen(border, 1f)) g.DrawPath(p, path);
            }

            int ix = 13;
            int iy = (Height - 16) / 2;
            using (var pen = new Pen(DwmThemeHelper.AccentBlue, 1.45f))
            {
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;

                if (_kind == "GitHub")
                {
                    g.DrawRectangle(pen, ix + 1, iy + 2, 7, 12);
                    g.DrawRectangle(pen, ix + 8, iy + 2, 7, 12);
                    g.DrawLine(pen, ix + 3, iy + 5, ix + 6, iy + 5);
                    g.DrawLine(pen, ix + 3, iy + 8, ix + 6, iy + 8);
                    g.DrawLine(pen, ix + 3, iy + 11, ix + 6, iy + 11);
                    g.DrawLine(pen, ix + 10, iy + 5, ix + 13, iy + 5);
                    g.DrawLine(pen, ix + 10, iy + 8, ix + 13, iy + 8);
                    g.DrawLine(pen, ix + 10, iy + 11, ix + 13, iy + 11);
                }
                else if (_kind == "YouTube")
                {
                    using (var yp = DwmThemeHelper.CreateRoundRectPath(new Rectangle(ix, iy + 2, 17, 12), 3))
                        g.DrawPath(pen, yp);
                    g.DrawPolygon(pen, new[]
                    {
                        new Point(ix + 7, iy + 5),
                        new Point(ix + 12, iy + 8),
                        new Point(ix + 7, iy + 11)
                    });
                }
                else if (_kind == "Discord")
                {
                    g.DrawLines(pen, new[]
                    {
                        new Point(ix + 5, iy + 3),
                        new Point(ix + 12, iy + 3),
                        new Point(ix + 16, iy + 12),
                        new Point(ix + 13, iy + 14),
                        new Point(ix + 11, iy + 12),
                        new Point(ix + 6, iy + 12),
                        new Point(ix + 4, iy + 14),
                        new Point(ix + 1, iy + 12),
                        new Point(ix + 5, iy + 3)
                    });
                    g.DrawEllipse(pen, ix + 5, iy + 7, 2, 2);
                    g.DrawEllipse(pen, ix + 10, iy + 7, 2, 2);
                }
                else // Ko-fi
                {
                    g.DrawLines(pen, new[]
                    {
                        new Point(ix + 2, iy + 4),
                        new Point(ix + 13, iy + 4),
                        new Point(ix + 13, iy + 11),
                        new Point(ix + 11, iy + 13),
                        new Point(ix + 4, iy + 13),
                        new Point(ix + 2, iy + 11),
                        new Point(ix + 2, iy + 4)
                    });
                    g.DrawArc(pen, ix + 11, iy + 5, 5, 5, 270, 180);
                    g.DrawLine(pen, ix + 1, iy + 15, ix + 14, iy + 15);
                    g.DrawLine(pen, ix + 6, iy + 8, ix + 8, iy + 10);
                    g.DrawLine(pen, ix + 8, iy + 10, ix + 10, iy + 8);
                }
            }

            Rectangle txtRect = new Rectangle(35, 0, Math.Max(1, Width - 42), Height);
            TextRenderer.DrawText(g, LabelText, _font, txtRect, DwmThemeHelper.TextLight,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    internal class DarkNumericStepper : Control
    {
        private int _min = 1;
        private int _max = 20;
        private int _step = 1;
        private int _val = 1;
        private int _hoverPart = 0; // -1 = minus, 1 = plus
        public event EventHandler ValueChanged;

        public DarkNumericStepper()
        {
            DoubleBuffered = true;
            Size = new Size(92, 26);
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            Cursor = Cursors.Hand;
        }

        public int Minimum { get { return _min; } set { _min = value; if (_val < _min) Value = _min; } }
        public int Maximum { get { return _max; } set { _max = value; if (_val > _max) Value = _max; } }
        public int Increment { get { return _step; } set { _step = Math.Max(1, value); } }
        public int Value
        {
            get { return _val; }
            set
            {
                int nv = Math.Max(_min, Math.Min(_max, value));
                if (_val != nv)
                {
                    _val = nv;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int part = (e.X < 26) ? -1 : (e.X > Width - 26 ? 1 : 0);
            if (part != _hoverPart) { _hoverPart = part; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverPart = 0; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.X < 26) Value -= _step;
                else if (e.X > Width - 26) Value += _step;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value += (e.Delta > 0) ? _step : -_step;
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);

            using (var path = DwmThemeHelper.CreateRoundRectPath(rect, 6))
            {
                using (var b = new SolidBrush(DwmThemeHelper.InputDark)) g.FillPath(b, path);
                if (_hoverPart == -1)
                {
                    using (var hb = new SolidBrush(DwmThemeHelper.TabActiveBg))
                        g.FillRectangle(hb, 1, 1, 24, Height - 2);
                }
                else if (_hoverPart == 1)
                {
                    using (var hb = new SolidBrush(DwmThemeHelper.TabActiveBg))
                        g.FillRectangle(hb, Width - 25, 1, 24, Height - 2);
                }
                using (var p = new Pen(_hoverPart != 0 ? DwmThemeHelper.TealPrimary : DwmThemeHelper.BorderDark, 1f))
                    g.DrawPath(p, path);
            }

            using (var sp = new Pen(DwmThemeHelper.BorderDark, 1f))
            {
                g.DrawLine(sp, 25, 4, 25, Height - 5);
                g.DrawLine(sp, Width - 26, 4, Width - 26, Height - 5);
            }

            TextRenderer.DrawText(g, "−", Font, new Rectangle(0, 0, 25, Height),
                _hoverPart == -1 ? Color.White : DwmThemeHelper.AccentBlue,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, "+", Font, new Rectangle(Width - 25, 0, 25, Height),
                _hoverPart == 1 ? Color.White : DwmThemeHelper.AccentBlue,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, _val.ToString(), Font, new Rectangle(25, 0, Width - 50, Height),
                DwmThemeHelper.TextLight,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal class TealSlider : Control
    {
        private int _min = 1;
        private int _max = 20;
        private int _val = 10;
        private bool _dragging = false;
        private bool _hover = false;
        public event EventHandler ScrollChanged;
        public event EventHandler DragFinished;

        public TealSlider()
        {
            DoubleBuffered = true;
            Height = 28;
            Cursor = Cursors.Hand;
        }

        public int Minimum { get { return _min; } set { _min = value; if (_val < _min) _val = _min; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = value; if (_val > _max) _val = _max; Invalidate(); } }
        public int Value
        {
            get { return _val; }
            set
            {
                int nv = Math.Max(_min, Math.Min(_max, value));
                if (_val != nv) { _val = nv; Invalidate(); }
            }
        }

        private void UpdateFromX(int x)
        {
            int pad = 9;
            int usable = Math.Max(1, Width - pad * 2);
            float t = Math.Max(0f, Math.Min(1f, (float)(x - pad) / usable));
            int nv = _min + (int)Math.Round(t * (_max - _min));
            if (nv != _val)
            {
                _val = nv;
                Invalidate();
                if (ScrollChanged != null) ScrollChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) UpdateFromX(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                if (DragFinished != null) DragFinished(this, EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (!Enabled) return;
            int nv = Math.Max(_min, Math.Min(_max, _val + (e.Delta > 0 ? 1 : -1)));
            if (nv != _val)
            {
                _val = nv;
                Invalidate();
                if (ScrollChanged != null) ScrollChanged(this, EventArgs.Empty);
                if (DragFinished != null) DragFinished(this, EventArgs.Empty);
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int pad = 9;
            int usable = Math.Max(1, Width - pad * 2);
            int cy = Height / 2 - 2;

            Rectangle track = new Rectangle(pad, cy - 2, usable, 5);
            using (var tb = new SolidBrush(Enabled ? DwmThemeHelper.BgDark : Color.FromArgb(26, 30, 36)))
            using (var tp = DwmThemeHelper.CreateRoundRectPath(track, 2))
                g.FillPath(tb, tp);

            float t = (_max > _min) ? (float)(_val - _min) / (_max - _min) : 0f;
            int thumbX = pad + (int)(t * usable);

            if (Enabled && thumbX > pad)
            {
                Rectangle fill = new Rectangle(pad, cy - 2, thumbX - pad, 5);
                using (var fb = new SolidBrush(DwmThemeHelper.TealPrimary))
                using (var fp = DwmThemeHelper.CreateRoundRectPath(fill, 2))
                    g.FillPath(fb, fp);
            }

            // Crisp evenly spaced tick marks
            int count = _max - _min;
            if (count > 0 && count <= 25)
            {
                using (var tickPen = new Pen(Enabled ? Color.FromArgb(72, 86, 98) : Color.FromArgb(42, 48, 56), 1f))
                {
                    for (int i = 0; i <= count; i++)
                    {
                        int tx = pad + (int)((float)i / count * usable);
                        g.DrawLine(tickPen, tx, cy + 7, tx, cy + 10);
                    }
                }
            }

            // Sleek circular A4Tech teal/cyan thumb (NEVER blue, NEVER black!)
            Color thumbColor = !Enabled ? Color.FromArgb(65, 72, 80) :
                               (_dragging || _hover) ? Color.FromArgb(58, 205, 222) : DwmThemeHelper.AccentBlue;
            using (var b = new SolidBrush(thumbColor))
                g.FillEllipse(b, thumbX - 7, cy - 7, 14, 14);
            using (var p = new Pen(DwmThemeHelper.BgDark, 1.5f))
                g.DrawEllipse(p, thumbX - 7, cy - 7, 14, 14);
        }
    }

    internal static class CursorSchemeHelper
    {
        private static readonly string[] CursorKeys = new[]
        {
            "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam",
            "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW",
            "SizeAll", "UpArrow", "Hand"
        };

        public static List<CursorSchemeItem> GetSchemes()
        {
            var list = new List<CursorSchemeItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            list.Add(new CursorSchemeItem { Name = "Windows Padrão (esquema do sistema)", RawValues = "" });
            seen.Add("Windows Padrão (esquema do sistema)");

            // Load user-installed custom schemes (HKCU) first, then built-in Windows schemes (HKLM)
            LoadSchemesFrom(Microsoft.Win32.Registry.CurrentUser, @"Control Panel\Cursors\Schemes", list, seen);
            LoadSchemesFrom(Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Cursors\Schemes", list, seen);
            return list;
        }

        private static void LoadSchemesFrom(Microsoft.Win32.RegistryKey root, string subKey, List<CursorSchemeItem> list, HashSet<string> seen)
        {
            try
            {
                using (var key = root.OpenSubKey(subKey, false))
                {
                    if (key == null) return;
                    foreach (var name in key.GetValueNames())
                    {
                        if (seen.Contains(name)) continue;
                        string raw = key.GetValue(name) as string;
                        if (!string.IsNullOrEmpty(raw))
                        {
                            seen.Add(name);
                            list.Add(new CursorSchemeItem { Name = name, RawValues = raw });
                        }
                    }
                }
            }
            catch { }
        }

        public static string GetCurrentSchemeName()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors", false))
                {
                    if (key != null)
                    {
                        string val = key.GetValue("") as string;
                        if (!string.IsNullOrEmpty(val)) return val;
                    }
                }
            }
            catch { }
            return "Windows Padrão (esquema do sistema)";
        }

        public static bool ApplyScheme(CursorSchemeItem item)
        {
            if (item == null) return false;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors", true))
                {
                    if (key == null) return false;
                    if (string.IsNullOrEmpty(item.RawValues))
                    {
                        key.SetValue("", "Windows Default");
                        key.SetValue("Scheme Source", 2, Microsoft.Win32.RegistryValueKind.DWord);
                        foreach (var k in CursorKeys)
                            key.SetValue(k, "");
                    }
                    else
                    {
                        string[] parts = item.RawValues.Split(',');
                        key.SetValue("", item.Name);
                        key.SetValue("Scheme Source", 2, Microsoft.Win32.RegistryValueKind.DWord);
                        for (int i = 0; i < CursorKeys.Length; i++)
                        {
                            string p = (i < parts.Length) ? Environment.ExpandEnvironmentVariables(parts[i].Trim()) : "";
                            key.SetValue(CursorKeys[i], p);
                        }
                    }
                }
                return NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
            }
            catch { return false; }
        }
    }

    internal static class AutoStartHelper
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "A4TechG10Remapper";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(ValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return;
                    if (enabled)
                        key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --silent");
                    else
                        key.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }
    }

    internal static class WindowsMouseHelper
    {
        public static int GetSpeed()
        {
            int speed = 10;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSESPEED, 0, ref speed, 0);
            return speed;
        }

        public static void SetSpeed(int speed)
        {
            if (speed < 1) speed = 1;
            if (speed > 20) speed = 20;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSESPEED, 0, new IntPtr(speed), NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
        }

        public static int GetTrails()
        {
            int trails = 0;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSETRAILS, 0, ref trails, 0);
            return trails;
        }

        public static void SetTrails(int trails)
        {
            if (trails < 0) trails = 0;
            if (trails > 15) trails = 15;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSETRAILS, (uint)trails, IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
        }

        public static bool GetEnhancePrecision()
        {
            int[] mp = new int[3];
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSE, 0, mp, 0);
            return mp[2] != 0;
        }

        public static void SetEnhancePrecision(bool enabled)
        {
            int[] mp = new int[3];
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSE, 0, mp, 0);
            mp[2] = enabled ? 1 : 0;
            if (enabled && mp[0] == 0 && mp[1] == 0) { mp[0] = 6; mp[1] = 10; }
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSE, 0, mp, NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
        }

        public static bool GetSonar()
        {
            bool val = false;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSESONAR, 0, ref val, 0);
            return val;
        }

        public static void SetSonar(bool enabled)
        {
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSESONAR, 0, new IntPtr(enabled ? 1 : 0), NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
        }

        public static bool GetVanish()
        {
            bool val = false;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSEVANISH, 0, ref val, 0);
            return val;
        }

        public static void SetVanish(bool enabled)
        {
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETMOUSEVANISH, 0, new IntPtr(enabled ? 1 : 0), NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
        }

        public static bool GetSnapToDefault()
        {
            bool val = false;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETSNAPTODEFBUTTON, 0, ref val, 0);
            return val;
        }

        public static void SetSnapToDefault(bool enabled)
        {
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETSNAPTODEFBUTTON, (uint)(enabled ? 1 : 0), IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE | NativeMethods.SPIF_UPDATEINIFILE);
        }

        public static int GetDoubleClickMs()
        {
            return (int)NativeMethods.GetDoubleClickTime();
        }

        public static void SetDoubleClickMs(int ms)
        {
            if (ms < 100) ms = 100;
            if (ms > 900) ms = 900;
            NativeMethods.SetDoubleClickTime((uint)ms);
        }

        public static bool GetSwapButtons()
        {
            return NativeMethods.GetSystemMetrics(NativeMethods.SM_SWAPBUTTON) != 0;
        }

        public static void SetSwapButtons(bool swap)
        {
            NativeMethods.SwapMouseButton(swap);
        }
    }

    internal class SettingsForm : Form
    {
        private readonly DarkSelectControl _cb0x40;
        private readonly DarkSelectControl _cb0x80;
        private readonly DarkSelectControl _cb0x08;
        private readonly DarkSelectControl _cb0x10;
        private readonly DarkSelectControl _cb0x04;
        private readonly DarkSelectControl _cb0x01;
        private readonly DarkSelectControl _cb0x02;
        private readonly DarkSelectControl _cbScrollUp;
        private readonly DarkSelectControl _cbScrollDown;
        private readonly TealSlider _trkSpeed;
        private readonly Label _lblSpeedVal;
        private readonly DarkNumericStepper _numStep;
        private readonly DarkNumericStepper _numScroll;
        private readonly TealSlider _trkTrails;
        private readonly CheckBox _chkTrails;
        private readonly DarkNumericStepper _numDblClick;
        private readonly CheckBox _chkPrecision;
        private readonly CheckBox _chkSnapTo;
        private readonly CheckBox _chkSonar;
        private readonly CheckBox _chkVanish;
        private readonly CheckBox _chkSwap;
        private readonly List<int> _selectedDpiCycle = new List<int>();
        private readonly CheckBox _chkNotify;
        private readonly CheckBox _chkDpiOsd;
        private readonly CheckBox _chkHideTray;
        private readonly CheckBox _chkAutoStart;
        private readonly RadioButton _rbCloseTray;
        private readonly RadioButton _rbCloseExit;
        private bool _exitingByButton = false;
        private readonly Label _lblSaved;
        private readonly Timer _savedFadeTimer;
        private readonly Action<ButtonConfig> _onSave;
        private readonly Action<string> _onLanguageChanged;
        private readonly Action _applyLanguageAction;
        private bool _loading = true;
        private KeyRecorderFilter _keyRecorderFilter = null;
        private string _currentLang;

        public void ApplyLanguage()
        {
            if (_applyLanguageAction != null) _applyLanguageAction();
        }

        public SettingsForm(ButtonConfig current, Action<ButtonConfig> onSave, Action onExit, Action onOpenLog, Action onOpenPolling, Action<string> onLanguageChanged)
        {
            _onSave = onSave;
            _onLanguageChanged = onLanguageChanged;
            _currentLang = I18n.NormalizeCode(current.Language);
            I18n.CurrentCode = _currentLang;

            Text = "A4Tech G10-810FL Remapper v" + Program.AppVersion;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = true;
            MinimizeBox = true;
            MinimumSize = new Size(660, 440);
            Size = new Size(690, 520);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.2f);
            BackColor = DwmThemeHelper.BgDark;
            ForeColor = DwmThemeHelper.TextLight;
            KeyPreview = true;

            Action<int> fitHeightToTab = null;
            int activeTabIdx = 0;

            HandleCreated += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);
            Shown += (s, e) =>
            {
                if (fitHeightToTab != null) fitHeightToTab(activeTabIdx);
                DwmThemeHelper.ApplyDarkRounded(this);
                ClearAllComboSelections();
            };
            Resize += (s, e) => { DwmThemeHelper.ApplyDarkRounded(this); ClearAllComboSelections(); };
            Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var pen = new Pen(DwmThemeHelper.BorderDark, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };

            _savedFadeTimer = new Timer { Interval = 2200 };
            _savedFadeTimer.Tick += (s, e) =>
            {
                _savedFadeTimer.Stop();
                _lblSaved.Text = I18n.T("status_auto");
                _lblSaved.ForeColor = DwmThemeHelper.TextMuted;
            };

            var titleBar = DwmThemeHelper.BuildTitleBar(this, "A4Tech G10-810FL Remapper · v" + Program.AppVersion, true, true);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(14, 4, 14, 12),
                BackColor = DwmThemeHelper.BgDark
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f)); // pill tab bar + language picker
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // active page
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f)); // bottom bar
            Controls.Add(root);
            Controls.Add(titleBar);

            // ---------------- CUSTOM PILL TAB BAR + TOP-RIGHT LANGUAGE PICKER ----------------
            var tabBarRow = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = DwmThemeHelper.BgDark,
                Margin = new Padding(0)
            };

            var tabHeader = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = DwmThemeHelper.BgDark,
                Padding = new Padding(0, 4, 0, 4),
                Margin = new Padding(0)
            };

            var langHost = new Panel
            {
                Dock = DockStyle.Right,
                Width = 84,
                BackColor = DwmThemeHelper.BgDark,
                Margin = new Padding(0)
            };

            var langPicker = new LanguagePickerButton(_currentLang)
            {
                Size = new Size(76, 30),
                Location = new Point(8, 4)
            };
            langHost.Controls.Add(langPicker);

            // In WinForms docking is resolved in reverse Z-order: Fill added first so Right reserves its width
            tabBarRow.Controls.Add(tabHeader);
            tabBarRow.Controls.Add(langHost);
            root.Controls.Add(tabBarRow, 0, 0);

            var pageHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = DwmThemeHelper.SurfaceDark
            };
            root.Controls.Add(pageHost, 0, 1);

            var tabButtons = new Panel { Dock = DockStyle.Fill, BackColor = DwmThemeHelper.SurfaceDark, ForeColor = DwmThemeHelper.TextLight, Padding = new Padding(16, 12, 16, 10), AutoScroll = false };
            var tabWin = new Panel { Dock = DockStyle.Fill, BackColor = DwmThemeHelper.SurfaceDark, ForeColor = DwmThemeHelper.TextLight, Padding = new Padding(12, 8, 12, 8), AutoScroll = false, Visible = false };
            var tabAbout = new Panel { Dock = DockStyle.Fill, BackColor = DwmThemeHelper.SurfaceDark, ForeColor = DwmThemeHelper.TextLight, Padding = new Padding(12, 8, 12, 8), AutoScroll = false, Visible = false };
            pageHost.Controls.Add(tabButtons);
            pageHost.Controls.Add(tabWin);
            pageHost.Controls.Add(tabAbout);

            Panel[] pages = { tabButtons, tabWin, tabAbout };
            Control[] pageContents = new Control[3];
            string[] tabKeys = { "tab_buttons", "tab_win", "tab_about" };
            var tabBtns = new Button[tabKeys.Length];

            fitHeightToTab = idx =>
            {
                Control content = pageContents[idx];
                if (content == null) return;
                Panel pg = pages[idx];
                // Force layout measurement for exact height
                int contentH = content.GetPreferredSize(new Size(pg.ClientSize.Width - pg.Padding.Horizontal, 0)).Height;
                if (contentH <= 0) contentH = content.Height;
                int chromeH = 40 + 42 + 46 + 16; // titleBar + tabHeader + bottomBar + root Padding(top+bottom)
                int totalH = chromeH + pg.Padding.Vertical + contentH + 6;
                int maxH = Screen.FromControl(this).WorkingArea.Height - 40;
                pg.AutoScroll = (totalH > maxH);
                if (totalH > maxH) totalH = maxH;
                if (totalH < 440) totalH = 440;
                if (Math.Abs(Height - totalH) > 2)
                {
                    Height = totalH;
                    DwmThemeHelper.ApplyDarkRounded(this);
                }
            };

            Action<int> selectTab = idx =>
            {
                activeTabIdx = idx;
                for (int i = 0; i < pages.Length; i++)
                {
                    pages[i].Visible = (i == idx);
                    tabBtns[i].BackColor = (i == idx) ? DwmThemeHelper.TabActiveBg : DwmThemeHelper.BgDark;
                    tabBtns[i].ForeColor = (i == idx) ? DwmThemeHelper.AccentBlue : DwmThemeHelper.TextMuted;
                    tabBtns[i].Font = new Font("Segoe UI", 9.2f, (i == idx) ? FontStyle.Bold : FontStyle.Regular);
                }
                if (IsHandleCreated && Visible)
                {
                    fitHeightToTab(idx);
                }
                ClearAllComboSelections();
            };

            for (int i = 0; i < tabKeys.Length; i++)
            {
                int cap = i;
                var tb = new Button
                {
                    Text = I18n.T(tabKeys[i]),
                    AutoSize = true,
                    MinimumSize = new Size(110, 30),
                    FlatStyle = FlatStyle.Flat,
                    Margin = new Padding(0, 0, 8, 0),
                    Cursor = Cursors.Hand
                };
                tb.FlatAppearance.BorderSize = 0;
                tb.FlatAppearance.MouseOverBackColor = DwmThemeHelper.InputDark;
                tb.HandleCreated += (s, e) => DwmThemeHelper.RoundControl(tb, 10);
                tb.Resize += (s, e) => DwmThemeHelper.RoundControl(tb, 10);
                tb.Click += (s, e) => selectTab(cap);
                tabBtns[i] = tb;
                tabHeader.Controls.Add(tb);
            }
            selectTab(0);

            var tblButtons = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 12
            };
            tblButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 225f));
            tblButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tabButtons.Controls.Add(tblButtons);
            pageContents[0] = tblButtons;

            // Dedicated custom key combination box at the top of Tab 1
            var grpCustomCombo = new GroupBox
            {
                Text = I18n.T("grp_custom"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextLight,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 10)
            };
            var tblCustom = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 2
            };
            tblCustom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            tblCustom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));

            var cbTargetBtn = new DarkSelectControl
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 8, 2),
                ForceOrange = true
            };
            string[] targetBtnKeys = { "btn_0x40", "btn_0x80", "btn_0x08", "btn_0x10", "btn_0x04", "btn_0x01", "btn_0x02", "btn_sup", "btn_sdown" };
            foreach (var k in targetBtnKeys) cbTargetBtn.Items.Add(I18n.T(k));
            cbTargetBtn.SelectedIndex = 0;

            var txtRecordCombo = new RoundedKeyBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 2)
            };
            string recordedComboCode = "";
            string previousComboCode = "";
            bool isRecordingCombo = false;
            var chordTokens = new List<string>();

            var btnClearCombo = new Button
            {
                Text = I18n.T("btn_clear"),
                AutoSize = true,
                MinimumSize = new Size(80, 26),
                Margin = new Padding(0, 0, 8, 0)
            };
            DwmThemeHelper.StyleButton(btnClearCombo);

            var btnApplyCombo = new Button
            {
                Text = I18n.T("btn_apply"),
                AutoSize = true,
                MinimumSize = new Size(80, 26),
                Margin = new Padding(0, 0, 0, 0)
            };
            DwmThemeHelper.StyleButton(btnApplyCombo);

            var lblActiveCombos = new Label
            {
                Text = "",
                Visible = false,
                AutoSize = true,
                MaximumSize = new Size(205, 0),
                ForeColor = DwmThemeHelper.AccentBlue,
                Font = new Font("Segoe UI", 8.6f),
                Margin = new Padding(4, 2, 6, 2),
                Anchor = AnchorStyles.Left
            };

            Action<string> updateCodeLabel = comboSpec =>
            {
                string hex = ActionExecutor.FormatComboHex(comboSpec);
                if (string.IsNullOrEmpty(hex))
                {
                    lblActiveCombos.Text = "";
                    lblActiveCombos.Visible = false;
                }
                else
                {
                    lblActiveCombos.Text = I18n.F("code_prefix", hex);
                    lblActiveCombos.ForeColor = DwmThemeHelper.AccentBlue;
                    lblActiveCombos.Visible = true;
                }
            };

            Action startRecording = () =>
            {
                previousComboCode = recordedComboCode;
                isRecordingCombo = true;
                chordTokens.Clear();
                txtRecordCombo.SetState(I18n.T("rec_listening"), false, true);
                updateCodeLabel("");
                txtRecordCombo.Focus();
            };

            txtRecordCombo.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    startRecording();
            };

            Func<Keys, bool, bool> handleRecorderKey = (vk, isKeyUp) =>
            {
                if (!isRecordingCombo) return false;

                string modToken = null;
                if (vk == Keys.ControlKey || vk == Keys.LControlKey || vk == Keys.RControlKey) modToken = "CTRL";
                else if (vk == Keys.ShiftKey || vk == Keys.LShiftKey || vk == Keys.RShiftKey) modToken = "SHIFT";
                else if (vk == Keys.Menu || vk == Keys.LMenu || vk == Keys.RMenu) modToken = "ALT";
                else if (vk == Keys.LWin || vk == Keys.RWin) modToken = "WIN";

                if (isKeyUp)
                {
                    // Nao apaga a combinacao ao soltar as teclas — mantem visivel ate clicar em Aplicar ou Limpar
                    return false;
                }

                if (modToken != null)
                {
                    if (!chordTokens.Contains(modToken))
                        chordTokens.Add(modToken);
                    recordedComboCode = string.Join("+", chordTokens.ToArray());
                    txtRecordCombo.SetState(recordedComboCode, true, true);
                    updateCodeLabel(recordedComboCode);
                    return true;
                }

                if (vk == Keys.Escape && chordTokens.Count == 0)
                {
                    chordTokens.Clear();
                    recordedComboCode = "ESC";
                    txtRecordCombo.SetState("ESC", true, false);
                    updateCodeLabel(recordedComboCode);
                    isRecordingCombo = false;
                    return true;
                }

                string keyName = FormatKeyToken(vk);
                if (string.IsNullOrEmpty(keyName)) return false;

                if (!chordTokens.Contains(keyName))
                    chordTokens.Add(keyName);

                recordedComboCode = string.Join("+", chordTokens.ToArray());
                txtRecordCombo.SetState(recordedComboCode, true, false);
                updateCodeLabel(recordedComboCode);
                isRecordingCombo = false;
                return true;
            };

            _keyRecorderFilter = new KeyRecorderFilter(this, () => isRecordingCombo, handleRecorderKey);
            Application.AddMessageFilter(_keyRecorderFilter);

            var pnlBottomCustom = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 6, 0, 0)
            };
            pnlBottomCustom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230f));
            pnlBottomCustom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pnlBottomCustom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlBottomCustom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            cbTargetBtn.Margin = new Padding(0, 1, 8, 0);
            btnClearCombo.Margin = new Padding(0, 0, 8, 0);
            btnApplyCombo.Margin = new Padding(0, 0, 0, 0);
            pnlBottomCustom.Controls.Add(cbTargetBtn, 0, 0);
            pnlBottomCustom.Controls.Add(lblActiveCombos, 1, 0);
            pnlBottomCustom.Controls.Add(btnClearCombo, 2, 0);
            pnlBottomCustom.Controls.Add(btnApplyCombo, 3, 0);

            tblCustom.Controls.Add(txtRecordCombo, 0, 0);
            tblCustom.Controls.Add(pnlBottomCustom, 0, 1);
            tblCustom.SetColumnSpan(pnlBottomCustom, 2);
            grpCustomCombo.Controls.Add(tblCustom);
            tblButtons.Controls.Add(grpCustomCombo, 0, 0);
            tblButtons.SetColumnSpan(grpCustomCombo, 2);

            var lblHeader = new Label
            {
                Text = I18n.T("lbl_choose_action"),
                AutoSize = true,
                MaximumSize = new Size(630, 0),
                ForeColor = DwmThemeHelper.TextLight,
                Margin = new Padding(0, 0, 0, 8)
            };
            tblButtons.Controls.Add(lblHeader, 0, 1);
            tblButtons.SetColumnSpan(lblHeader, 2);

            var rowLabels = new Label[9];
            _cb0x40 = AddButtonRow(tblButtons, 2, I18n.T("btn_0x40") + ":", current.Button0x40, "DEFAULT", "orig_0x40", out rowLabels[0]);
            _cb0x80 = AddButtonRow(tblButtons, 3, I18n.T("btn_0x80") + ":", current.Button0x80, "SPEED_CYCLE", "orig_0x80", out rowLabels[1]);
            _cb0x08 = AddButtonRow(tblButtons, 4, I18n.T("btn_0x08") + ":", current.Button0x08, "VOL_UP", "orig_0x08", out rowLabels[2]);
            _cb0x10 = AddButtonRow(tblButtons, 5, I18n.T("btn_0x10") + ":", current.Button0x10, "VOL_DOWN", "orig_0x10", out rowLabels[3]);
            _cb0x04 = AddButtonRow(tblButtons, 6, I18n.T("btn_0x04") + ":", current.Button0x04, "MIDDLE_CLICK", "orig_0x04", out rowLabels[4]);
            _cb0x01 = AddButtonRow(tblButtons, 7, I18n.T("btn_0x01") + ":", current.Button0x01, "DEFAULT", "orig_0x01", out rowLabels[5]);
            _cb0x02 = AddButtonRow(tblButtons, 8, I18n.T("btn_0x02") + ":", current.Button0x02, "DEFAULT", "orig_0x02", out rowLabels[6]);
            _cbScrollUp = AddButtonRow(tblButtons, 9, I18n.T("btn_sup") + ":", current.ScrollUp, "DEFAULT", "orig_sup", out rowLabels[7]);
            _cbScrollDown = AddButtonRow(tblButtons, 10, I18n.T("btn_sdown") + ":", current.ScrollDown, "DEFAULT", "orig_sdown", out rowLabels[8]);

            DarkSelectControl[] targetCombos = { _cb0x40, _cb0x80, _cb0x08, _cb0x10, _cb0x04, _cb0x01, _cb0x02, _cbScrollUp, _cbScrollDown };

            Action updateActiveCombosSummary = () =>
            {
                updateCodeLabel(recordedComboCode);
                if (IsHandleCreated && Visible && fitHeightToTab != null && activeTabIdx == 0)
                {
                    fitHeightToTab(0);
                }
            };

            Action syncRecorderFromTarget = () =>
            {
                isRecordingCombo = false;
                chordTokens.Clear();
                int idx = cbTargetBtn.SelectedIndex;
                if (idx < 0 || idx >= targetCombos.Length) return;
                string code = ExtractCode(targetCombos[idx]);
                string originCode = targetCombos[idx].HighlightCode ?? "DEFAULT";
                bool isOriginDefault = string.IsNullOrWhiteSpace(code) ||
                                       code.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase) ||
                                       code.Equals(originCode, StringComparison.OrdinalIgnoreCase);
                string hex = ActionExecutor.FormatComboHex(code);

                if (!isOriginDefault && !string.IsNullOrEmpty(hex))
                {
                    recordedComboCode = code.ToUpperInvariant();
                    txtRecordCombo.SetState(recordedComboCode, true, false);
                }
                else
                {
                    recordedComboCode = "";
                    txtRecordCombo.SetState(I18n.T("rec_prompt"), false, false);
                }
                updateActiveCombosSummary();
            };
            cbTargetBtn.SelectionCommitted += (s, e) => syncRecorderFromTarget();
            for (int ti = 0; ti < targetCombos.Length; ti++)
            {
                int rowIdx = ti;
                targetCombos[rowIdx].SelectionCommitted += (s, e) =>
                {
                    if (cbTargetBtn.SelectedIndex == rowIdx)
                        syncRecorderFromTarget();
                };
            }
            syncRecorderFromTarget();

            btnClearCombo.Click += (s, e) =>
            {
                isRecordingCombo = false;
                chordTokens.Clear();
                recordedComboCode = "";
                txtRecordCombo.SetState(I18n.T("rec_prompt"), false, false);
                int idx = cbTargetBtn.SelectedIndex;
                if (idx >= 0 && idx < targetCombos.Length)
                {
                    string resetCode = !string.IsNullOrEmpty(targetCombos[idx].HighlightCode) ? targetCombos[idx].HighlightCode : "DEFAULT";
                    SelectOrAddCustomPreset(targetCombos[idx], resetCode);
                    updateActiveCombosSummary();
                    SaveConfigOnly();
                }
            };

            btnApplyCombo.Click += (s, e) =>
            {
                isRecordingCombo = false;
                chordTokens.Clear();
                if (string.IsNullOrWhiteSpace(recordedComboCode)) return;
                int idx = cbTargetBtn.SelectedIndex;
                if (idx < 0 || idx >= targetCombos.Length) return;
                SelectOrAddCustomPreset(targetCombos[idx], recordedComboCode);
                txtRecordCombo.SetState(recordedComboCode, true, false);
                updateActiveCombosSummary();
                SaveConfigOnly();
            };

            var lblTip = new Label
            {
                Text = I18n.T("tip_buttons"),
                AutoSize = true,
                MaximumSize = new Size(630, 0),
                ForeColor = DwmThemeHelper.TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(0, 6, 0, 0)
            };
            tblButtons.Controls.Add(lblTip, 0, 11);
            tblButtons.SetColumnSpan(lblTip, 2);

            // ---------------- TAB 2: MOUSE / WINDOWS ----------------
            var stackWin = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 4
            };
            stackWin.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tabWin.Controls.Add(stackWin);
            pageContents[1] = stackWin;

            // Group 1: Velocidade e Scroll (com slider estilo Windows)
            var grpSpeed = new GroupBox
            {
                Text = I18n.T("grp_speed"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            var tblSpeed = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextLight,
                ColumnCount = 4,
                RowCount = 4
            };
            tblSpeed.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138f));
            tblSpeed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tblSpeed.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138f));
            tblSpeed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

            int curSpd = Math.Max(1, Math.Min(20, WindowsMouseHelper.GetSpeed()));
            var pnlSpeedSlider = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Height = 38,
                Margin = new Padding(0, 0, 0, 6)
            };
            pnlSpeedSlider.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlSpeedSlider.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pnlSpeedSlider.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlSpeedSlider.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78f));

            _trkSpeed = new TealSlider
            {
                Dock = DockStyle.Fill,
                Minimum = 1,
                Maximum = 20,
                Value = curSpd,
                Margin = new Padding(4, 2, 4, 0)
            };
            _lblSpeedVal = new Label
            {
                Text = curSpd + " / 20",
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = DwmThemeHelper.AccentBlue
            };
            var lblSlow = new Label { Text = I18n.T("lbl_slow"), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = DwmThemeHelper.TextMuted };
            var lblFast = new Label { Text = I18n.T("lbl_fast"), AutoSize = true, Anchor = AnchorStyles.Right, ForeColor = DwmThemeHelper.TextMuted };
            pnlSpeedSlider.Controls.Add(lblSlow, 0, 0);
            pnlSpeedSlider.Controls.Add(_trkSpeed, 1, 0);
            pnlSpeedSlider.Controls.Add(lblFast, 2, 0);
            pnlSpeedSlider.Controls.Add(_lblSpeedVal, 3, 0);

            _numStep = new DarkNumericStepper { Size = new Size(96, 26), Minimum = 1, Maximum = 10, Value = Math.Max(1, Math.Min(10, current.SpeedStep)), Margin = new Padding(0, 3, 0, 8) };

            int curScroll = current.ScrollLines > 0 ? current.ScrollLines : RemapperContext.GetScrollLines();
            curScroll = Math.Max(1, Math.Min(20, curScroll));
            _numScroll = new DarkNumericStepper { Size = new Size(96, 26), Minimum = 1, Maximum = 20, Value = curScroll, Margin = new Padding(0, 3, 12, 8) };

            int curDbl = Math.Max(100, Math.Min(900, WindowsMouseHelper.GetDoubleClickMs()));
            _numDblClick = new DarkNumericStepper { Size = new Size(104, 26), Minimum = 100, Maximum = 900, Increment = 50, Value = curDbl, Margin = new Padding(0, 3, 0, 8) };

            // Parse currently active DPI values for the 5-button selector
            int[] dpiOptions = { 800, 1000, 1200, 1600, 2000 };
            int[] existingSpeeds = current.GetCycleArray();
            foreach (var sp in existingSpeeds)
            {
                int mapped = ButtonConfig.SpeedToDpi(sp);
                if (!_selectedDpiCycle.Contains(mapped))
                    _selectedDpiCycle.Add(mapped);
            }
            if (_selectedDpiCycle.Count == 0)
            {
                _selectedDpiCycle.AddRange(dpiOptions);
            }

            var pnlDpiButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 2, 0, 2)
            };

            Action<Button, bool> styleDpiBtn = (b, active) =>
            {
                b.BackColor = active ? DwmThemeHelper.TealPrimary : DwmThemeHelper.InputDark;
                b.ForeColor = active ? Color.White : DwmThemeHelper.TextMuted;
                b.FlatAppearance.BorderColor = active ? DwmThemeHelper.AccentBlue : DwmThemeHelper.BorderDark;
                b.FlatAppearance.MouseOverBackColor = active ? Color.FromArgb(24, 128, 144) : Color.FromArgb(40, 50, 62);
                b.Font = new Font("Segoe UI", 8.6f, active ? FontStyle.Bold : FontStyle.Regular);
            };

            foreach (int dVal in dpiOptions)
            {
                int capDpi = dVal;
                var bDpi = new Button
                {
                    Text = capDpi + " DPI",
                    AutoSize = false,
                    Size = new Size(76, 26),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Margin = new Padding(0, 0, 6, 0)
                };
                bDpi.FlatAppearance.BorderSize = 1;
                bDpi.HandleCreated += (s, e) => DwmThemeHelper.RoundControl(bDpi, 8);
                styleDpiBtn(bDpi, _selectedDpiCycle.Contains(capDpi));
                bDpi.Click += (s, e) =>
                {
                    if (_selectedDpiCycle.Contains(capDpi))
                    {
                        if (_selectedDpiCycle.Count <= 1) return; // keep at least 1 DPI active
                        _selectedDpiCycle.Remove(capDpi);
                        styleDpiBtn(bDpi, false);
                    }
                    else
                    {
                        _selectedDpiCycle.Add(capDpi);
                        _selectedDpiCycle.Sort();
                        styleDpiBtn(bDpi, true);
                    }
                    bDpi.Update();
                    SaveConfigOnly();
                };
                pnlDpiButtons.Controls.Add(bDpi);
            }

            var lblFieldSpeed = MakeFieldLabel(I18n.T("lbl_speed"));
            var lblFieldScroll = MakeFieldLabel(I18n.T("lbl_scroll_lines"));
            var lblFieldDbl = MakeFieldLabel(I18n.T("lbl_dbl_click"));
            var lblFieldStep = MakeFieldLabel(I18n.T("lbl_step"));
            var lblFieldDpi = MakeFieldLabel(I18n.T("lbl_dpi_cycle"));

            tblSpeed.Controls.Add(lblFieldSpeed, 0, 0);
            tblSpeed.Controls.Add(pnlSpeedSlider, 1, 0);
            tblSpeed.SetColumnSpan(pnlSpeedSlider, 3);

            tblSpeed.Controls.Add(lblFieldScroll, 0, 1);
            tblSpeed.Controls.Add(_numScroll, 1, 1);
            tblSpeed.Controls.Add(lblFieldDbl, 2, 1);
            tblSpeed.Controls.Add(_numDblClick, 3, 1);

            tblSpeed.Controls.Add(lblFieldStep, 0, 2);
            tblSpeed.Controls.Add(_numStep, 1, 2);

            tblSpeed.Controls.Add(lblFieldDpi, 0, 3);
            tblSpeed.Controls.Add(pnlDpiButtons, 1, 3);
            tblSpeed.SetColumnSpan(pnlDpiButtons, 3);

            grpSpeed.Controls.Add(tblSpeed);
            stackWin.Controls.Add(grpSpeed, 0, 0);

            // Group 2: Opções Avançadas (espelhando Propriedades de Mouse do Windows)
            var grpAdv = new GroupBox
            {
                Text = I18n.T("grp_pointer"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            var tblAdv = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextLight,
                ColumnCount = 2,
                RowCount = 4
            };
            tblAdv.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            tblAdv.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));

            int curTrails = WindowsMouseHelper.GetTrails();
            _chkTrails = new CheckBox { Text = I18n.T("chk_trails"), AutoSize = true, Checked = curTrails > 1, Margin = new Padding(0, 6, 0, 6) };

            var pnlTrailLen = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Height = 32,
                Margin = new Padding(0, 0, 0, 4)
            };
            pnlTrailLen.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlTrailLen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pnlTrailLen.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _trkTrails = new TealSlider
            {
                Dock = DockStyle.Fill,
                Minimum = 2,
                Maximum = 15,
                Value = curTrails > 1 ? Math.Min(15, curTrails) : 7,
                Enabled = curTrails > 1,
                Margin = new Padding(4, 2, 4, 0)
            };
            var lblShort = new Label { Text = I18n.T("lbl_short"), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = DwmThemeHelper.TextMuted };
            var lblLong = new Label { Text = I18n.T("lbl_long"), AutoSize = true, Anchor = AnchorStyles.Right, ForeColor = DwmThemeHelper.TextMuted };
            pnlTrailLen.Controls.Add(lblShort, 0, 0);
            pnlTrailLen.Controls.Add(_trkTrails, 1, 0);
            pnlTrailLen.Controls.Add(lblLong, 2, 0);

            _chkPrecision = new CheckBox { Text = I18n.T("chk_precision"), AutoSize = true, Checked = WindowsMouseHelper.GetEnhancePrecision(), Margin = new Padding(0, 4, 0, 6) };
            _chkSnapTo = new CheckBox { Text = I18n.T("chk_snapto"), AutoSize = true, Checked = WindowsMouseHelper.GetSnapToDefault(), Margin = new Padding(0, 4, 0, 6) };
            _chkVanish = new CheckBox { Text = I18n.T("chk_vanish"), AutoSize = true, Checked = WindowsMouseHelper.GetVanish(), Margin = new Padding(0, 4, 0, 6) };
            _chkSonar = new CheckBox { Text = I18n.T("chk_sonar"), AutoSize = true, Checked = WindowsMouseHelper.GetSonar(), Margin = new Padding(0, 4, 0, 2) };
            _chkSwap = new CheckBox { Text = I18n.T("chk_swap"), AutoSize = true, Checked = WindowsMouseHelper.GetSwapButtons(), Margin = new Padding(0, 4, 0, 2) };

            tblAdv.Controls.Add(_chkTrails, 0, 0);
            tblAdv.Controls.Add(pnlTrailLen, 1, 0);
            tblAdv.Controls.Add(_chkPrecision, 0, 1);
            tblAdv.Controls.Add(_chkSnapTo, 1, 1);
            tblAdv.Controls.Add(_chkVanish, 0, 2);
            tblAdv.Controls.Add(_chkSonar, 1, 2);
            tblAdv.Controls.Add(_chkSwap, 0, 3);

            grpAdv.Controls.Add(tblAdv);
            stackWin.Controls.Add(grpAdv, 0, 1);

            // Group 3: Notificações e Bandeja
            var grpApp = new GroupBox
            {
                Text = I18n.T("grp_tray"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            var tblApp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextLight,
                ColumnCount = 2,
                RowCount = 3
            };
            tblApp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tblApp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _chkNotify = new CheckBox { Text = I18n.T("chk_notify"), AutoSize = true, Checked = current.ShowNotifications, Margin = new Padding(0, 3, 12, 5) };
            _chkDpiOsd = new CheckBox { Text = I18n.T("chk_dpi_osd"), AutoSize = true, Checked = current.ShowDpiOsd, Margin = new Padding(0, 3, 12, 5) };
            _chkHideTray = new CheckBox { Text = I18n.T("chk_hide_tray"), AutoSize = true, Checked = current.HideTrayIcon, Margin = new Padding(0, 2, 12, 5) };
            _chkAutoStart = new CheckBox { Text = I18n.T("chk_autostart"), AutoSize = true, Checked = AutoStartHelper.IsEnabled(), Margin = new Padding(0, 2, 12, 5) };
            _rbCloseTray = new RadioButton { Text = I18n.T("rb_close_tray"), AutoSize = true, Checked = current.CloseToTray, ForeColor = DwmThemeHelper.TextLight, Margin = new Padding(0, 2, 12, 2) };
            _rbCloseExit = new RadioButton { Text = I18n.T("rb_close_exit"), AutoSize = true, Checked = !current.CloseToTray, ForeColor = DwmThemeHelper.TextLight, Margin = new Padding(0, 2, 12, 2) };
            tblApp.Controls.Add(_chkNotify, 0, 0);
            tblApp.Controls.Add(_chkDpiOsd, 1, 0);
            tblApp.Controls.Add(_chkHideTray, 0, 1);
            tblApp.Controls.Add(_chkAutoStart, 1, 1);
            tblApp.Controls.Add(_rbCloseTray, 0, 2);
            tblApp.Controls.Add(_rbCloseExit, 1, 2);
            grpApp.Controls.Add(tblApp);
            stackWin.Controls.Add(grpApp, 0, 2);

            // Group 4: Esquema de Ponteiros (integrado dentro de Mouse / Windows)
            var grpCursors = new GroupBox
            {
                Text = I18n.T("grp_cursors"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 0)
            };
            var tblCursors = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextLight,
                ColumnCount = 2,
                RowCount = 2
            };
            tblCursors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblCursors.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var cbSchemes = new DarkSelectControl
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 10, 6),
                ForceOrange = true
            };
            var schemes = CursorSchemeHelper.GetSchemes();
            string curScheme = CursorSchemeHelper.GetCurrentSchemeName();
            int curIdx = 0;
            for (int i = 0; i < schemes.Count; i++)
            {
                cbSchemes.Items.Add(schemes[i]);
                if (schemes[i].Name.Equals(curScheme, StringComparison.OrdinalIgnoreCase))
                    curIdx = i;
            }
            if (cbSchemes.Items.Count > 0) cbSchemes.SelectedIndex = curIdx;

            var btnApplyScheme = new Button
            {
                Text = I18n.T("btn_apply"),
                AutoSize = true,
                MinimumSize = new Size(92, 28),
                Margin = new Padding(0, 0, 0, 6)
            };
            DwmThemeHelper.StyleButton(btnApplyScheme);
            btnApplyScheme.Click += (s, e) =>
            {
                var item = cbSchemes.SelectedItem as CursorSchemeItem;
                if (item != null && CursorSchemeHelper.ApplyScheme(item))
                {
                    _lblSaved.Text = I18n.F("status_cursor_changed", item.Name);
                    _lblSaved.ForeColor = Color.FromArgb(62, 198, 120);
                    _savedFadeTimer.Stop();
                    _savedFadeTimer.Start();
                }
            };
            cbSchemes.PreviewIndexChanged += (s, idx) =>
            {
                if (_loading || idx < 0 || idx >= cbSchemes.Items.Count) return;
                var item = cbSchemes.Items[idx] as CursorSchemeItem;
                if (item != null) CursorSchemeHelper.ApplyScheme(item);
            };
            cbSchemes.SelectionCommitted += (s, e) =>
            {
                if (_loading) return;
                var item = cbSchemes.SelectedItem as CursorSchemeItem;
                if (item != null && CursorSchemeHelper.ApplyScheme(item))
                {
                    _lblSaved.Text = I18n.F("status_cursor_changed", item.Name);
                    _lblSaved.ForeColor = DwmThemeHelper.AccentBlue;
                    _savedFadeTimer.Stop();
                    _savedFadeTimer.Start();
                }
            };

            var btnOpenWinCursors = new Button
            {
                Text = I18n.T("btn_win_cursors"),
                AutoSize = true,
                MinimumSize = new Size(256, 28),
                Margin = new Padding(0, 2, 10, 0)
            };
            DwmThemeHelper.StyleButton(btnOpenWinCursors);
            btnOpenWinCursors.Click += (s, e) =>
            {
                try { Process.Start("control.exe", "main.cpl,,1"); } catch { }
            };

            var btnPollingInTab = new Button
            {
                Text = I18n.T("btn_polling"),
                AutoSize = true,
                MinimumSize = new Size(180, 28),
                Margin = new Padding(0, 2, 0, 0)
            };
            DwmThemeHelper.StyleButton(btnPollingInTab);
            btnPollingInTab.Click += (s, e) => onOpenPolling();

            var pnlCurActions = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0)
            };
            pnlCurActions.Controls.Add(btnOpenWinCursors);
            pnlCurActions.Controls.Add(btnPollingInTab);

            tblCursors.Controls.Add(cbSchemes, 0, 0);
            tblCursors.Controls.Add(btnApplyScheme, 1, 0);
            tblCursors.Controls.Add(pnlCurActions, 0, 1);
            tblCursors.SetColumnSpan(pnlCurActions, 2);
            grpCursors.Controls.Add(tblCursors);
            stackWin.Controls.Add(grpCursors, 0, 3);

            // ---------------- TAB 3: SOBRE / DICAS ----------------
            var stackAbout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 7
            };
            stackAbout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tabAbout.Controls.Add(stackAbout);
            pageContents[2] = stackAbout;

            var grpAboutHeader = new GroupBox
            {
                Text = "A4Tech G10-810FL Remapper · v" + Program.AppVersion,
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = DwmThemeHelper.AccentBlue,
                Padding = new Padding(10, 5, 10, 7),
                Margin = new Padding(0, 0, 0, 5)
            };
            var lblAboutHeaderBody = new Label
            {
                Text = I18n.T("about_header_body"),
                AutoSize = true,
                MaximumSize = new Size(612, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.6f)
            };
            grpAboutHeader.Controls.Add(lblAboutHeaderBody);
            stackAbout.Controls.Add(grpAboutHeader, 0, 0);

            var grpDpiTips = new GroupBox
            {
                Text = I18n.T("grp_dpi_tips"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 5, 10, 7),
                Margin = new Padding(0, 0, 0, 5)
            };
            var lblDpiTipsBody = new Label
            {
                Text = I18n.T("dpi_tips_body"),
                AutoSize = true,
                MaximumSize = new Size(612, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.5f)
            };
            grpDpiTips.Controls.Add(lblDpiTipsBody);
            stackAbout.Controls.Add(grpDpiTips, 0, 1);

            var grpHzTips = new GroupBox
            {
                Text = I18n.T("grp_hz_tips"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 5, 10, 7),
                Margin = new Padding(0, 0, 0, 5)
            };
            var lblHzTipsBody = new Label
            {
                Text = I18n.T("hz_tips_body"),
                AutoSize = true,
                MaximumSize = new Size(612, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.5f)
            };
            grpHzTips.Controls.Add(lblHzTipsBody);
            stackAbout.Controls.Add(grpHzTips, 0, 2);

            var grpPowerTips = new GroupBox
            {
                Text = I18n.T("grp_power_tips"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 5, 10, 7),
                Margin = new Padding(0, 0, 0, 5)
            };
            var lblPowerTipsBody = new Label
            {
                Text = I18n.T("power_tips_body"),
                AutoSize = true,
                MaximumSize = new Size(612, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.4f)
            };
            grpPowerTips.Controls.Add(lblPowerTipsBody);
            stackAbout.Controls.Add(grpPowerTips, 0, 3);

            var grpWheelTips = new GroupBox
            {
                Text = I18n.T("grp_wheel_tips"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 5, 10, 7),
                Margin = new Padding(0, 0, 0, 5)
            };
            var lblWheelTipsBody = new Label
            {
                Text = I18n.T("wheel_tips_body"),
                AutoSize = true,
                MaximumSize = new Size(612, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.5f)
            };
            grpWheelTips.Controls.Add(lblWheelTipsBody);
            stackAbout.Controls.Add(grpWheelTips, 0, 4);

            var grpAppTips = new GroupBox
            {
                Text = I18n.T("grp_app_tips"),
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 5, 10, 7),
                Margin = new Padding(0, 0, 0, 6)
            };
            var lblAppTipsBody = new Label
            {
                Text = I18n.T("app_tips_body"),
                AutoSize = true,
                MaximumSize = new Size(612, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.4f)
            };
            grpAppTips.Controls.Add(lblAppTipsBody);
            stackAbout.Controls.Add(grpAppTips, 0, 5);

            // NocturneDock-style community & author links at bottom of Sobre / Dicas
            var linkTip = new ToolTip
            {
                BackColor = Color.FromArgb(15, 20, 27),
                ForeColor = Color.FromArgb(225, 232, 238),
                InitialDelay = 250
            };
            var pnlLinks = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 4, 0, 0)
            };
            var btnGitHub = new AboutLinkButton("GitHub", "GitHub", "https://github.com/Emertels?tab=repositories", "link_github_tip");
            var btnYouTube = new AboutLinkButton("YouTube", "YouTube", "https://www.youtube.com/@emersonteles2379", "link_youtube_tip");
            var btnDiscord = new AboutLinkButton("Discord", "Discord", "https://emertels.github.io/discord", "link_discord_tip");
            var btnKofi = new AboutLinkButton("Ko-fi", "Ko-fi", "https://ko-fi.com/emertels", "link_kofi_tip");
            AboutLinkButton[] linkButtons = { btnGitHub, btnYouTube, btnDiscord, btnKofi };
            foreach (var lb in linkButtons)
            {
                linkTip.SetToolTip(lb, I18n.T(lb.TooltipKey));
                pnlLinks.Controls.Add(lb);
            }
            stackAbout.Controls.Add(pnlLinks, 0, 6);

            // ---------------- BOTTOM BAR ----------------
            var bottomBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 8, 0, 0)
            };
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _lblSaved = new Label
            {
                Text = I18n.T("status_auto"),
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextMuted,
                Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI", 8.8f)
            };
            bottomBar.Controls.Add(_lblSaved, 0, 0);

            var rightBtns = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0)
            };

            var btnExit = new Button
            {
                Text = I18n.T("btn_exit"),
                AutoSize = true,
                MinimumSize = new Size(86, 32),
                Margin = new Padding(0, 0, 8, 0)
            };
            DwmThemeHelper.StyleAccentButton(btnExit, Color.FromArgb(215, 75, 85), Color.FromArgb(88, 36, 44), Color.FromArgb(145, 48, 56));
            btnExit.Click += (s, e) => { _exitingByButton = true; Close(); onExit(); };

            var btnLog = new Button
            {
                Text = I18n.T("btn_log"),
                AutoSize = true,
                MinimumSize = new Size(134, 32),
                Margin = new Padding(0, 0, 8, 0)
            };
            DwmThemeHelper.StyleAccentButton(btnLog, DwmThemeHelper.AccentBlue, Color.FromArgb(23, 74, 84), DwmThemeHelper.TealPrimary);
            btnLog.Click += (s, e) => onOpenLog();

            var btnOpenIni = new Button
            {
                Text = "config.ini",
                AutoSize = true,
                MinimumSize = new Size(92, 32),
                Margin = new Padding(0)
            };
            DwmThemeHelper.StyleAccentButton(btnOpenIni, Color.FromArgb(245, 130, 32), Color.FromArgb(88, 52, 26), Color.FromArgb(145, 76, 22));
            btnOpenIni.Click += (s, e) => { SaveConfigOnly(); Process.Start("notepad.exe", Program.ConfigPath); };

            rightBtns.Controls.Add(btnExit);
            rightBtns.Controls.Add(btnLog);
            rightBtns.Controls.Add(btnOpenIni);
            bottomBar.Controls.Add(rightBtns, 1, 0);
            root.Controls.Add(bottomBar, 0, 2);

            _applyLanguageAction = () =>
            {
                langPicker.SetCode(_currentLang);
                for (int i = 0; i < tabKeys.Length; i++)
                    tabBtns[i].Text = I18n.T(tabKeys[i]);

                grpCustomCombo.Text = I18n.T("grp_custom");
                int prevTargetIdx = cbTargetBtn.SelectedIndex;
                cbTargetBtn.Items.Clear();
                foreach (var k in targetBtnKeys) cbTargetBtn.Items.Add(I18n.T(k));
                cbTargetBtn.SelectedIndex = prevTargetIdx >= 0 ? prevTargetIdx : 0;
                cbTargetBtn.Invalidate();

                btnClearCombo.Text = I18n.T("btn_clear");
                btnApplyCombo.Text = I18n.T("btn_apply");
                lblHeader.Text = I18n.T("lbl_choose_action");
                lblTip.Text = I18n.T("tip_buttons");

                for (int i = 0; i < targetBtnKeys.Length; i++)
                {
                    rowLabels[i].Text = I18n.T(targetBtnKeys[i]) + ":";
                    targetCombos[i].Invalidate();
                }

                if (isRecordingCombo)
                    txtRecordCombo.SetState(I18n.T("rec_listening"), false, true);
                else if (string.IsNullOrWhiteSpace(recordedComboCode))
                    txtRecordCombo.SetState(I18n.T("rec_prompt"), false, false);
                updateCodeLabel(recordedComboCode);

                grpSpeed.Text = I18n.T("grp_speed");
                lblFieldSpeed.Text = I18n.T("lbl_speed");
                lblSlow.Text = I18n.T("lbl_slow");
                lblFast.Text = I18n.T("lbl_fast");
                lblFieldScroll.Text = I18n.T("lbl_scroll_lines");
                lblFieldDbl.Text = I18n.T("lbl_dbl_click");
                lblFieldStep.Text = I18n.T("lbl_step");
                lblFieldDpi.Text = I18n.T("lbl_dpi_cycle");

                grpAdv.Text = I18n.T("grp_pointer");
                _chkTrails.Text = I18n.T("chk_trails");
                lblShort.Text = I18n.T("lbl_short");
                lblLong.Text = I18n.T("lbl_long");
                _chkPrecision.Text = I18n.T("chk_precision");
                _chkSnapTo.Text = I18n.T("chk_snapto");
                _chkVanish.Text = I18n.T("chk_vanish");
                _chkSonar.Text = I18n.T("chk_sonar");
                _chkSwap.Text = I18n.T("chk_swap");

                grpApp.Text = I18n.T("grp_tray");
                _chkNotify.Text = I18n.T("chk_notify");
                _chkDpiOsd.Text = I18n.T("chk_dpi_osd");
                _chkHideTray.Text = I18n.T("chk_hide_tray");
                _chkAutoStart.Text = I18n.T("chk_autostart");
                _rbCloseTray.Text = I18n.T("rb_close_tray");
                _rbCloseExit.Text = I18n.T("rb_close_exit");

                grpCursors.Text = I18n.T("grp_cursors");
                btnApplyScheme.Text = I18n.T("btn_apply");
                btnOpenWinCursors.Text = I18n.T("btn_win_cursors");
                btnPollingInTab.Text = I18n.T("btn_polling");

                lblAboutHeaderBody.Text = I18n.T("about_header_body");
                grpDpiTips.Text = I18n.T("grp_dpi_tips");
                lblDpiTipsBody.Text = I18n.T("dpi_tips_body");
                grpHzTips.Text = I18n.T("grp_hz_tips");
                lblHzTipsBody.Text = I18n.T("hz_tips_body");
                grpPowerTips.Text = I18n.T("grp_power_tips");
                lblPowerTipsBody.Text = I18n.T("power_tips_body");
                grpWheelTips.Text = I18n.T("grp_wheel_tips");
                lblWheelTipsBody.Text = I18n.T("wheel_tips_body");
                grpAppTips.Text = I18n.T("grp_app_tips");
                lblAppTipsBody.Text = I18n.T("app_tips_body");
                foreach (var lb in linkButtons)
                    linkTip.SetToolTip(lb, I18n.T(lb.TooltipKey));

                _lblSaved.Text = I18n.T("status_auto");
                _lblSaved.ForeColor = DwmThemeHelper.TextMuted;
                btnExit.Text = I18n.T("btn_exit");
                btnLog.Text = I18n.T("btn_log");

                if (IsHandleCreated && Visible)
                    fitHeightToTab(activeTabIdx);
            };

            langPicker.LanguageChanged += (s, newCode) =>
            {
                _currentLang = I18n.NormalizeCode(newCode);
                I18n.CurrentCode = _currentLang;
                _applyLanguageAction();
                if (_onLanguageChanged != null) _onLanguageChanged(_currentLang);
            };

            // Wire auto-save events
            HookComboAutoSave(_cb0x40);
            HookComboAutoSave(_cb0x80);
            HookComboAutoSave(_cb0x08);
            HookComboAutoSave(_cb0x10);
            HookComboAutoSave(_cb0x04);
            HookComboAutoSave(_cb0x01);
            HookComboAutoSave(_cb0x02);
            HookComboAutoSave(_cbScrollUp);
            HookComboAutoSave(_cbScrollDown);

            _trkSpeed.ScrollChanged += (s, e) =>
            {
                _lblSpeedVal.Text = _trkSpeed.Value + " / 20";
                if (!_loading)
                    WindowsMouseHelper.SetSpeed(_trkSpeed.Value);
            };
            _trkSpeed.DragFinished += (s, e) => SaveConfigOnly();
            _numStep.ValueChanged += (s, e) => SaveConfigOnly();
            _numScroll.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                RemapperContext.ApplyScrollLines(_numScroll.Value);
                SaveConfigOnly();
            };
            _numDblClick.ValueChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetDoubleClickMs(_numDblClick.Value);
                SaveConfigOnly();
            };
            _trkTrails.ScrollChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetTrails(_chkTrails.Checked ? _trkTrails.Value : 0);
            };
            _trkTrails.DragFinished += (s, e) => SaveConfigOnly();

            _chkTrails.CheckedChanged += (s, e) =>
            {
                _trkTrails.Enabled = _chkTrails.Checked;
                if (_loading) return;
                WindowsMouseHelper.SetTrails(_chkTrails.Checked ? _trkTrails.Value : 0);
                SaveConfigOnly();
            };
            _chkPrecision.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetEnhancePrecision(_chkPrecision.Checked);
                SaveConfigOnly();
            };
            _chkSnapTo.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetSnapToDefault(_chkSnapTo.Checked);
                SaveConfigOnly();
            };
            _chkSonar.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetSonar(_chkSonar.Checked);
                SaveConfigOnly();
            };
            _chkVanish.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetVanish(_chkVanish.Checked);
                SaveConfigOnly();
            };
            _chkSwap.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                WindowsMouseHelper.SetSwapButtons(_chkSwap.Checked);
                SaveConfigOnly();
            };
            _chkNotify.CheckedChanged += (s, e) => SaveConfigOnly();
            _chkDpiOsd.CheckedChanged += (s, e) => SaveConfigOnly();
            _chkHideTray.CheckedChanged += (s, e) => SaveConfigOnly();
            _chkAutoStart.CheckedChanged += (s, e) =>
            {
                if (!_loading) AutoStartHelper.SetEnabled(_chkAutoStart.Checked);
            };
            _rbCloseTray.CheckedChanged += (s, e) => SaveConfigOnly();
            _rbCloseExit.CheckedChanged += (s, e) => SaveConfigOnly();

            FormClosed += (s, e) =>
            {
                if (_keyRecorderFilter != null)
                {
                    Application.RemoveMessageFilter(_keyRecorderFilter);
                    _keyRecorderFilter = null;
                }
                if (!_exitingByButton && _rbCloseExit.Checked)
                {
                    onExit();
                }
            };

            _loading = false;
        }

        private void ClearAllComboSelections()
        {
            ActiveControl = null;
        }

        private void HookComboAutoSave(DarkSelectControl cb)
        {
            cb.SelectionCommitted += (s, e) => AutoApplyAll();
        }

        private static void SelectOrAddCustomPreset(DarkSelectControl cb, string code)
        {
            string norm = code.Trim().ToUpperInvariant();
            for (int i = 0; i < cb.Items.Count; i++)
            {
                var p = cb.Items[i] as ActionPreset;
                if (p != null && p.Code.Equals(norm, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedIndex = i;
                    return;
                }
            }
            var custom = new ActionPreset(norm, null, !ActionCatalog.IsBuiltIn(norm));
            cb.Items.Add(custom);
            cb.SelectedItem = custom;
        }

        private static string FormatKeyToken(Keys k)
        {
            if (k >= Keys.A && k <= Keys.Z) return k.ToString().ToUpperInvariant();
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (k - Keys.D0))).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return ((char)('0' + (k - Keys.NumPad0))).ToString();
            if (k >= Keys.F1 && k <= Keys.F24) return k.ToString().ToUpperInvariant();
            switch (k)
            {
                case Keys.Return: return "ENTER";
                case Keys.Escape: return "ESC";
                case Keys.Space: return "SPACE";
                case Keys.Tab: return "TAB";
                case Keys.Back: return "BACKSPACE";
                case Keys.Delete: return "DELETE";
                case Keys.Insert: return "INSERT";
                case Keys.Home: return "HOME";
                case Keys.End: return "END";
                case Keys.PageUp: return "PGUP";
                case Keys.PageDown: return "PGDN";
                case Keys.Left: return "LEFT";
                case Keys.Right: return "RIGHT";
                case Keys.Up: return "UP";
                case Keys.Down: return "DOWN";
                case Keys.PrintScreen: return "PRINTSCREEN";
                case Keys.CapsLock: return "CAPSLOCK";
                case Keys.NumLock: return "NUMLOCK";
                case Keys.Scroll: return "SCROLLLOCK";
                case Keys.Pause: return "PAUSE";
                case Keys.Cancel: return "BREAK";
                case Keys.Apps: return "MENU";
                case Keys.Multiply: return "NUM_*";
                case Keys.Add: return "NUM_+";
                case Keys.Separator: return "NUM_SEP";
                case Keys.Subtract: return "NUM_-";
                case Keys.Decimal: return "NUM_.";
                case Keys.Divide: return "NUM_/";
                case Keys.OemMinus: return "MINUS";
                case Keys.Oemplus: return "PLUS";
                case Keys.Oemcomma: return "COMMA";
                case Keys.OemPeriod: return "PERIOD";
                case Keys.OemQuestion: return "SLASH";
                case Keys.Oem1: return "SEMICOLON";
                case Keys.Oem3: return "GRAVE";
                case Keys.Oem4: return "LBRACKET";
                case Keys.Oem5: return "BACKSLASH";
                case Keys.Oem6: return "RBRACKET";
                case Keys.Oem7: return "QUOTE";
                case Keys.Oem8: return "OEM8";
                case Keys.Oem102: return "OEM102";
                default:
                    int code = (int)k;
                    if (code == 0xC1) return "ABNT_C1";
                    if (code == 0xC2) return "ABNT_C2";
                    if (code >= 0x08 && code <= 0xFE) return "VK_" + code.ToString("X2");
                    return null;
            }
        }

        private void SaveConfigOnly()
        {
            if (_loading) return;

            var updated = new ButtonConfig
            {
                Button0x40 = ExtractCode(_cb0x40),
                Button0x80 = ExtractCode(_cb0x80),
                Button0x08 = ExtractCode(_cb0x08),
                Button0x10 = ExtractCode(_cb0x10),
                Button0x04 = ExtractCode(_cb0x04),
                Button0x01 = ExtractCode(_cb0x01),
                Button0x02 = ExtractCode(_cb0x02),
                ScrollUp = ExtractCode(_cbScrollUp),
                ScrollDown = ExtractCode(_cbScrollDown),
                SpeedStep = (int)_numStep.Value,
                SpeedCycleValues = string.Join(",", _selectedDpiCycle.ConvertAll(v => v.ToString()).ToArray()),
                ScrollLines = (int)_numScroll.Value,
                HideTrayIcon = _chkHideTray.Checked,
                ShowNotifications = _chkNotify.Checked,
                ShowDpiOsd = _chkDpiOsd.Checked,
                CloseToTray = _rbCloseTray.Checked,
                Language = _currentLang
            };
            _onSave(updated);

            _lblSaved.Text = I18n.F("status_saved_at", DateTime.Now.ToString("HH:mm:ss"));
            _lblSaved.ForeColor = DwmThemeHelper.AccentBlue;
            _savedFadeTimer.Stop();
            _savedFadeTimer.Start();
        }

        private void AutoApplyAll()
        {
            SaveConfigOnly();
        }

        private static Label MakeFieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 6, 8)
            };
        }

        private static DarkSelectControl AddButtonRow(TableLayoutPanel parent, int row, string label, string currentCode, string originCode, string originOverrideKey, out Label rowLabel)
        {
            var lbl = new Label
            {
                Text = label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 8, 8)
            };
            parent.Controls.Add(lbl, 0, row);
            rowLabel = lbl;

            var cb = new DarkSelectControl
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 6),
                HighlightCode = originCode
            };
            int selectedIdx = -1;
            int originIdx = -1;
            for (int i = 0; i < ActionCatalog.Presets.Length; i++)
            {
                var p = ActionCatalog.Presets[i];
                bool isGenericDefault = p.Code.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase);
                bool isOrigin = !string.IsNullOrEmpty(originCode) && p.Code.Equals(originCode, StringComparison.OrdinalIgnoreCase);

                // Omit generic "Padrão do mouse (sem alterar)" when the button has its own named origin action
                if (isGenericDefault && !isOrigin)
                    continue;

                if (isOrigin && !string.IsNullOrEmpty(originOverrideKey))
                    cb.Items.Add(new ActionPreset(p.Code, originOverrideKey, false));
                else
                    cb.Items.Add(p);

                int addedIdx = cb.Items.Count - 1;
                if (isOrigin) originIdx = addedIdx;
                if (p.Code.Equals(currentCode, StringComparison.OrdinalIgnoreCase))
                    selectedIdx = addedIdx;
            }
            if (selectedIdx >= 0) cb.SelectedIndex = selectedIdx;
            else if (string.Equals(currentCode, "DEFAULT", StringComparison.OrdinalIgnoreCase) && originIdx >= 0)
                cb.SelectedIndex = originIdx;
            else if (!string.IsNullOrWhiteSpace(currentCode))
            {
                string norm = currentCode.ToUpperInvariant();
                var custom = new ActionPreset(norm, null, !ActionCatalog.IsBuiltIn(norm));
                cb.Items.Add(custom);
                cb.SelectedItem = custom;
            }
            else if (cb.Items.Count > 0) cb.SelectedIndex = 0;

            parent.Controls.Add(cb, 1, row);
            return cb;
        }

        private static string ExtractCode(DarkSelectControl cb)
        {
            var preset = cb.SelectedItem as ActionPreset;
            if (preset != null) return preset.Code;
            return "DEFAULT";
        }
    }

    internal class SpeedOsdForm : Form
    {
        private readonly Label _lbl;
        private readonly Timer _timer;

        public SpeedOsdForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(8, 8, 8);
            Opacity = 0.86;
            Size = new Size(192, 34);
            StartPosition = FormStartPosition.Manual;

            _lbl = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.2f, FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(_lbl);

            HandleCreated += (s, e) => DwmThemeHelper.RoundControl(this, 14);
            Resize += (s, e) => DwmThemeHelper.RoundControl(this, 14);

            _timer = new Timer { Interval = 1100 };
            _timer.Tick += (s, e) =>
            {
                _timer.Stop();
                Hide();
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT (click-through)
                cp.ExStyle |= 0x00000008; // WS_EX_TOPMOST
                return cp;
            }
        }

        public void ShowSpeed(int speed)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => ShowSpeed(speed)));
                return;
            }

            int dpi = ButtonConfig.SpeedToDpi(speed);
            _lbl.Text = string.Format("DPI (X={0}, Y={0})", dpi);
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);
            DwmThemeHelper.RoundControl(this, 14);

            _timer.Stop();
            if (!Visible) Show();
            _timer.Start();
        }
    }

    internal class PollingRateForm : Form
    {
        private readonly List<int> _samples = new List<int>();
        private readonly Panel _titleBar;
        private readonly GroupBox _grpInfo;
        private readonly Label _lblRefBody;
        private readonly GroupBox _grpList;
        private readonly Label _lblList;
        private readonly Label _lblAvg;
        private readonly Label _lblActiveBand;
        private readonly Label _lblNote;
        private int _lastAvg = -1;

        public PollingRateForm()
        {
            Text = I18n.T("poll_title");
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(460, 290);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.2f);
            BackColor = DwmThemeHelper.BgDark;
            ForeColor = DwmThemeHelper.TextLight;
            HandleCreated += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);
            Shown += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);

            _titleBar = DwmThemeHelper.BuildTitleBar(this, I18n.T("poll_title"), true, false);

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 10, 16, 14),
                BackColor = DwmThemeHelper.BgDark
            };

            _grpInfo = new GroupBox
            {
                Text = I18n.T("poll_ref"),
                Location = new Point(16, 10),
                Size = new Size(256, 134),
                ForeColor = DwmThemeHelper.TextLight
            };
            _lblRefBody = new Label
            {
                Text = I18n.T("poll_ref_body"),
                Location = new Point(12, 26),
                Size = new Size(232, 66),
                ForeColor = DwmThemeHelper.TextLight
            };
            _grpInfo.Controls.Add(_lblRefBody);
            _lblActiveBand = new Label
            {
                Text = I18n.T("poll_wait"),
                Location = new Point(12, 98),
                Size = new Size(232, 22),
                ForeColor = DwmThemeHelper.AccentBlue,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            _grpInfo.Controls.Add(_lblActiveBand);
            body.Controls.Add(_grpInfo);

            _grpList = new GroupBox
            {
                Text = I18n.T("poll_list"),
                Location = new Point(284, 10),
                Size = new Size(160, 134),
                ForeColor = DwmThemeHelper.TextLight
            };
            _lblList = new Label
            {
                Text = "—\n—\n—\n—\n—",
                Location = new Point(14, 24),
                Size = new Size(132, 100),
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Consolas", 10f, FontStyle.Bold),
                TextAlign = ContentAlignment.TopCenter
            };
            _grpList.Controls.Add(_lblList);
            body.Controls.Add(_grpList);

            var pnlAvg = new Panel
            {
                Location = new Point(16, 156),
                Size = new Size(428, 44),
                BackColor = DwmThemeHelper.SurfaceDark
            };
            pnlAvg.HandleCreated += (s, e) => DwmThemeHelper.RoundControl(pnlAvg, 10);
            _lblAvg = new Label
            {
                Text = I18n.F("poll_avg", "—"),
                Dock = DockStyle.Fill,
                ForeColor = DwmThemeHelper.AccentBlue,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlAvg.Controls.Add(_lblAvg);
            body.Controls.Add(pnlAvg);

            _lblNote = new Label
            {
                Text = I18n.T("poll_note"),
                Location = new Point(16, 208),
                Size = new Size(428, 34),
                ForeColor = DwmThemeHelper.TextMuted,
                Font = new Font("Segoe UI", 8.0f)
            };
            body.Controls.Add(_lblNote);

            Controls.Add(body);
            Controls.Add(_titleBar);
        }

        public void ApplyLanguage()
        {
            Text = I18n.T("poll_title");
            var titleLbl = _titleBar.Controls["TitleBarLabel"] as Label;
            if (titleLbl != null) titleLbl.Text = I18n.T("poll_title");
            _grpInfo.Text = I18n.T("poll_ref");
            _lblRefBody.Text = I18n.T("poll_ref_body");
            _grpList.Text = I18n.T("poll_list");
            _lblNote.Text = I18n.T("poll_note");
            if (_lastAvg >= 0)
            {
                _lblAvg.Text = I18n.F("poll_avg", _lastAvg);
                UpdateBandLabel(_lastAvg);
            }
            else
            {
                _lblAvg.Text = I18n.F("poll_avg", "—");
                _lblActiveBand.Text = I18n.T("poll_wait");
            }
        }

        private void UpdateBandLabel(int avg)
        {
            if (avg >= 380) _lblActiveBand.Text = I18n.T("poll_band_500");
            else if (avg >= 185) _lblActiveBand.Text = I18n.T("poll_band_250");
            else _lblActiveBand.Text = I18n.T("poll_band_125");
        }

        public void AddSample(int hz)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AddSample(hz)));
                return;
            }
            _samples.Add(hz);
            while (_samples.Count > 5) _samples.RemoveAt(0);

            var sb = new StringBuilder();
            for (int i = 0; i < _samples.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(_samples[i]).Append(" Hz");
            }
            _lblList.Text = sb.ToString();

            int sum = 0;
            for (int i = 0; i < _samples.Count; i++) sum += _samples[i];
            int avg = sum / _samples.Count;
            _lastAvg = avg;
            _lblAvg.Text = I18n.F("poll_avg", avg);
            UpdateBandLabel(avg);
        }
    }

    internal class LogForm : Form
    {
        private readonly Panel _titleBar;
        private readonly RichTextBox _rtb;
        private readonly Panel _scrollBar;
        private readonly CheckBox _chkShowNoise;
        private readonly CheckBox _chkShowMove;
        private readonly CheckBox _chkAutoScroll;
        private readonly Button _btnCopy;
        private readonly Button _btnClear;
        private bool _draggingThumb = false;
        private int _dragOffsetY = 0;

        public bool ShowMovement { get { return !IsDisposed && _chkShowMove != null && _chkShowMove.Checked; } }

        public LogForm()
        {
            Text = I18n.T("log_title");
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(690, 610);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            BackColor = DwmThemeHelper.BgDark;
            ForeColor = DwmThemeHelper.TextLight;
            HandleCreated += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);
            Shown += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);
            Resize += (s, e) => { DwmThemeHelper.ApplyDarkRounded(this); if (_scrollBar != null) _scrollBar.Invalidate(); };

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(8, 6, 8, 6),
                BackColor = DwmThemeHelper.BgDark
            };

            _chkShowNoise = new CheckBox
            {
                Text = I18n.T("log_show_noise"),
                Location = new Point(12, 11),
                AutoSize = true,
                Checked = false,
                ForeColor = DwmThemeHelper.TextLight
            };
            topBar.Controls.Add(_chkShowNoise);

            _chkShowMove = new CheckBox
            {
                Text = I18n.T("log_show_move"),
                Location = new Point(214, 11),
                AutoSize = true,
                Checked = false,
                ForeColor = DwmThemeHelper.TextLight
            };
            topBar.Controls.Add(_chkShowMove);

            _chkAutoScroll = new CheckBox
            {
                Text = I18n.T("log_autoscroll"),
                Location = new Point(358, 11),
                AutoSize = true,
                Checked = true,
                ForeColor = DwmThemeHelper.TextLight
            };
            topBar.Controls.Add(_chkAutoScroll);

            _btnCopy = new Button
            {
                Text = I18n.T("log_copy"),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(492, 7),
                Size = new Size(96, 28)
            };
            DwmThemeHelper.StyleButton(_btnCopy);
            _btnCopy.Click += (s, e) =>
            {
                if (_rtb.Text.Length > 0) Clipboard.SetText(_rtb.Text);
            };
            topBar.Controls.Add(_btnCopy);

            _btnClear = new Button
            {
                Text = I18n.T("btn_clear"),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(594, 7),
                Size = new Size(80, 28)
            };
            DwmThemeHelper.StyleButton(_btnClear);
            _btnClear.Click += (s, e) => { _rtb.Clear(); _scrollBar.Invalidate(); };
            topBar.Controls.Add(_btnClear);

            var contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 4, 6, 10),
                BackColor = DwmThemeHelper.BgDark
            };

            _rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.None,
                BackColor = DwmThemeHelper.SurfaceDark,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Consolas", 9.0f),
                WordWrap = true
            };

            _scrollBar = new Panel
            {
                Dock = DockStyle.Right,
                Width = 10,
                BackColor = DwmThemeHelper.BgDark,
                Cursor = Cursors.Hand
            };
            _scrollBar.Paint += PaintScrollBar;
            _scrollBar.MouseDown += ScrollBarMouseDown;
            _scrollBar.MouseMove += ScrollBarMouseMove;
            _scrollBar.MouseUp += (s, e) => { _draggingThumb = false; };

            _rtb.MouseWheel += (s, e) =>
            {
                int lines = e.Delta > 0 ? -3 : 3;
                NativeMethods.SendMessage(_rtb.Handle, 0x00B6, 0, lines); // EM_LINESCROLL
                _scrollBar.Invalidate();
            };
            _rtb.Resize += (s, e) => _scrollBar.Invalidate();

            contentHost.Controls.Add(_rtb);
            contentHost.Controls.Add(_scrollBar);

            Controls.Add(contentHost);
            Controls.Add(topBar);
            _titleBar = DwmThemeHelper.BuildTitleBar(this, I18n.T("log_title"), true, true);
            Controls.Add(_titleBar);
        }

        public void ApplyLanguage()
        {
            Text = I18n.T("log_title");
            var titleLbl = _titleBar.Controls["TitleBarLabel"] as Label;
            if (titleLbl != null) titleLbl.Text = I18n.T("log_title");
            _chkShowNoise.Text = I18n.T("log_show_noise");
            _chkShowMove.Text = I18n.T("log_show_move");
            _chkAutoScroll.Text = I18n.T("log_autoscroll");
            _btnCopy.Text = I18n.T("log_copy");
            _btnClear.Text = I18n.T("btn_clear");
        }

        private void GetScrollMetrics(out int totalLines, out int visibleLines, out int firstLine)
        {
            totalLines = Math.Max(1, _rtb.Lines.Length);
            int lineH = Math.Max(14, _rtb.Font.Height + 1);
            visibleLines = Math.Max(1, _rtb.ClientSize.Height / lineH);
            firstLine = _rtb.IsHandleCreated ? NativeMethods.SendMessage(_rtb.Handle, 0x00CE, 0, 0) : 0; // EM_GETFIRSTVISIBLELINE
            if (firstLine < 0) firstLine = 0;
        }

        private void PaintScrollBar(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            int total, visible, first;
            GetScrollMetrics(out total, out visible, out first);
            if (total <= visible) return;

            Rectangle track = new Rectangle(2, 2, 5, Math.Max(10, _scrollBar.Height - 4));
            using (var tb = new SolidBrush(Color.FromArgb(28, 34, 44)))
            using (var tp = DwmThemeHelper.CreateRoundRectPath(track, 2))
                g.FillPath(tb, tp);

            float ratio = (float)visible / total;
            int thumbH = Math.Max(28, (int)(track.Height * ratio));
            int maxFirst = Math.Max(1, total - visible);
            float pos = Math.Max(0f, Math.Min(1f, (float)first / maxFirst));
            int thumbY = track.Y + (int)((track.Height - thumbH) * pos);

            Rectangle thumb = new Rectangle(track.X, thumbY, track.Width, thumbH);
            using (var thb = new SolidBrush(DwmThemeHelper.TealPrimary))
            using (var thp = DwmThemeHelper.CreateRoundRectPath(thumb, 2))
                g.FillPath(thb, thp);
        }

        private void ScrollBarMouseDown(object sender, MouseEventArgs e)
        {
            int total, visible, first;
            GetScrollMetrics(out total, out visible, out first);
            if (total <= visible) return;
            _draggingThumb = true;
            _dragOffsetY = e.Y;
            ScrollToRatio((float)e.Y / Math.Max(1, _scrollBar.Height));
        }

        private void ScrollBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_draggingThumb) return;
            ScrollToRatio((float)e.Y / Math.Max(1, _scrollBar.Height));
        }

        private void ScrollToRatio(float ratio)
        {
            int total, visible, first;
            GetScrollMetrics(out total, out visible, out first);
            if (total <= visible) return;
            ratio = Math.Max(0f, Math.Min(1f, ratio));
            int targetFirst = (int)(ratio * (total - visible));
            int delta = targetFirst - first;
            if (delta != 0)
            {
                NativeMethods.SendMessage(_rtb.Handle, 0x00B6, 0, delta); // EM_LINESCROLL
                _scrollBar.Invalidate();
            }
        }

        public void AppendLine(string message, Color color, bool isNoise)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AppendLine(message, color, isNoise)));
                return;
            }
            if (isNoise && !_chkShowNoise.Checked) return;

            string line = string.Format("[{0}] {1}{2}", DateTime.Now.ToString("HH:mm:ss.fff"), message, Environment.NewLine);
            _rtb.SelectionStart = _rtb.TextLength;
            _rtb.SelectionLength = 0;
            _rtb.SelectionColor = color;
            _rtb.AppendText(line);

            if (_rtb.TextLength > 50000)
            {
                _rtb.Select(0, 15000);
                _rtb.SelectedText = "";
            }

            if (_chkAutoScroll.Checked)
            {
                _rtb.SelectionStart = _rtb.TextLength;
                _rtb.ScrollToCaret();
            }
            _scrollBar.Invalidate();
        }
    }

    internal static class NativeMethods
    {
        public const int WM_INPUT = 0x00FF;
        public const uint RID_INPUT = 0x10000003;
        public const uint RIDEV_INPUTSINK = 0x00000100;
        public const uint RIM_TYPEMOUSE = 0;
        public const uint RIM_TYPEHID = 2;
        public const uint RIDI_DEVICENAME = 0x20000007;
        public const uint RIDI_DEVICEINFO = 0x2000000B;

        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;
        public const uint LLKHF_INJECTED = 0x10;
        public const uint LLMHF_INJECTED = 0x01;

        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const int WM_XBUTTONUP = 0x020C;

        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        public const uint MOUSEEVENTF_XDOWN = 0x0080;
        public const uint MOUSEEVENTF_XUP = 0x0100;

        public const uint SPI_GETMOUSESPEED = 0x0070;
        public const uint SPI_SETMOUSESPEED = 0x0071;
        public const uint SPI_GETMOUSE = 0x0003;
        public const uint SPI_SETMOUSE = 0x0004;
        public const uint SPI_GETMOUSETRAILS = 0x005E;
        public const uint SPI_SETMOUSETRAILS = 0x005D;
        public const uint SPI_GETMOUSESONAR = 0x101C;
        public const uint SPI_SETMOUSESONAR = 0x101D;
        public const uint SPI_GETMOUSEVANISH = 0x1020;
        public const uint SPI_SETMOUSEVANISH = 0x1021;
        public const uint SPI_GETSNAPTODEFBUTTON = 0x005F;
        public const uint SPI_SETSNAPTODEFBUTTON = 0x0060;
        public const uint SPI_GETWHEELSCROLLLINES = 0x0068;
        public const uint SPI_SETWHEELSCROLLLINES = 0x0069;
        public const uint SPI_SETCURSORS = 0x0057;
        public const uint SPIF_UPDATEINIFILE = 0x0001;
        public const uint SPIF_SENDCHANGE = 0x0002;
        public const int SM_SWAPBUTTON = 23;

        public delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputDeviceList(IntPtr pRawInputDeviceList, ref uint puiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, StringBuilder pData, ref uint pcbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, IntPtr pData, ref uint pcbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputDeviceInfo(IntPtr hDevice, uint uiCommand, ref RID_DEVICE_INFO pData, ref uint pcbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        public static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode, uint uMapType);

        public const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int dwProcessId);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref int pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref bool pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, int[] pvParam, uint fWinIni);

        [DllImport("user32.dll")]
        public static extern uint GetDoubleClickTime();

        [DllImport("user32.dll")]
        public static extern bool SetDoubleClickTime(uint uInterval);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HT_CAPTION = 0x2;

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        public static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        public static extern bool SwapMouseButton(bool fSwap);

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICELIST { public IntPtr hDevice; public uint dwType; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE { public ushort usUsagePage; public ushort usUsage; public uint dwFlags; public IntPtr hwndTarget; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER { public uint dwType; public uint dwSize; public IntPtr hDevice; public IntPtr wParam; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWHID { public uint dwSizeHid; public uint dwCount; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RID_DEVICE_INFO_HID { public uint dwVendorId; public uint dwProductId; public uint dwVersionNumber; public ushort usUsagePage; public ushort usUsage; }

        [StructLayout(LayoutKind.Explicit, Size = 32)]
        public struct RID_DEVICE_INFO { [FieldOffset(0)] public uint cbSize; [FieldOffset(4)] public uint dwType; [FieldOffset(8)] public RID_DEVICE_INFO_HID hid; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT { public int ptX; public int ptY; public uint mouseData; public uint flags; public uint time; public IntPtr dwExtraInfo; }
    }
}
