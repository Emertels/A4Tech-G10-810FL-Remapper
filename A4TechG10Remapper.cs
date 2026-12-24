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
                        MessageBox.Show(
                            "O A4Tech G10-810FL Remapper já está rodando em segundo plano.",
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
            if (!File.Exists(path))
            {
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
                }
            }
            return cfg;
        }

        public void Save(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# ====================================================================");
            sb.AppendLine("# Configuração - A4Tech G10-810FL Remapper v" + Program.AppVersion);
            sb.AppendLine("# ====================================================================");
            sb.AppendLine("# Dispositivo: VID_09DA:PID_054F  |  Canal: MI_00&COL04 (0xFFA0:0x00A5)");
            sb.AppendLine("# Cabeçalhos suportados: 04 44 30 (125Hz), 04 41 2C (250Hz), 04 82 26 (500Hz)");
            sb.AppendLine("#");
            sb.AppendLine("# Como usar:");
            sb.AppendLine("#   - Pela interface: abra o programa (duplo clique no .exe ou bandeja).");
            sb.AppendLine("#   - Manualmente: edite abaixo e clique em 'Recarregar config.ini' na bandeja.");
            sb.AppendLine("#   - Todas as alterações feitas pela interface são salvas automaticamente.");
            sb.AppendLine("#");
            sb.AppendLine("# -------------------- AÇÕES DISPONÍVEIS --------------------");
            sb.AppendLine("# Padrão:");
            sb.AppendLine("#   DEFAULT            -> Padrão de origem do botão (no 0x40 executa Duplo Clique)");
            sb.AppendLine("#");
            sb.AppendLine("# Cliques do mouse:");
            sb.AppendLine("#   LEFT_CLICK         -> Clique esquerdo (pareado DOWN/UP)");
            sb.AppendLine("#   RIGHT_CLICK        -> Clique direito (pareado DOWN/UP, contorno se EEPROM falhar)");
            sb.AppendLine("#   MIDDLE_CLICK       -> Clique do scroll / meio (pareado DOWN/UP, auto-rolagem)");
            sb.AppendLine("#   DOUBLE_CLICK       -> Duplo clique esquerdo rápido (~15ms)");
            sb.AppendLine("#   BACK / FORWARD     -> Botões Voltar / Avançar");
            sb.AppendLine("#");
            sb.AppendLine("# Volume e mídia (com KEYEVENTF_EXTENDEDKEY):");
            sb.AppendLine("#   VOL_UP / VOL_DOWN  -> Volume + / Volume - (suporta segurar p/ repetir)");
            sb.AppendLine("#   MUTE               -> Mudo / Desmutar");
            sb.AppendLine("#   PLAY_PAUSE         -> Play / Pause mídia");
            sb.AppendLine("#   NEXT_TRACK         -> Próxima faixa");
            sb.AppendLine("#   PREV_TRACK         -> Faixa anterior");
            sb.AppendLine("#");
            sb.AppendLine("# Velocidade do ponteiro / DPI simulado (Windows 1..20):");
            sb.AppendLine("#   SPEED_CYCLE        -> Alterna entre os níveis de SPEED_CYCLE");
            sb.AppendLine("#   SPEED_UP           -> Aumenta velocidade em SPEED_STEP");
            sb.AppendLine("#   SPEED_DOWN         -> Diminui velocidade em SPEED_STEP");
            sb.AppendLine("#   SPEED_RESET        -> Restaura velocidade padrão do Windows (10/20)");
            sb.AppendLine("#");
            sb.AppendLine("# Atalhos e teclas prontas:");
            sb.AppendLine("#   COPY / PASTE / CUT / UNDO / REDO / SELECT_ALL");
            sb.AppendLine("#   CLOSE_TAB / NEW_TAB / ALT_TAB / WIN_D / SCREENSHOT / TASK_MGR");
            sb.AppendLine("#   ENTER / ESC / SPACE / BACKSPACE / DELETE / TAB");
            sb.AppendLine("#   F1 .. F12 (e F13 .. F24 via combinação personalizada)");
            sb.AppendLine("#");
            sb.AppendLine("# Combinações personalizadas:");
            sb.AppendLine("#   Modificadores: CTRL, SHIFT, ALT, WIN (sozinhos ou combinados com '+')");
            sb.AppendLine("#   Exemplos: F1, CTRL+SHIFT+M, SHIFT+CTRL+ALT, WIN+SHIFT+S, PAUSE, PRINTSCREEN");
            sb.AppendLine("#   Suporta também teclado numérico (NUM_*, NUM_+, etc.), ABNT2 e códigos VK_XX.");
            sb.AppendLine("#");
            sb.AppendLine("# -------------------- SEÇÃO [Buttons] ----------------------");
            sb.AppendLine("#   BTN_SCROLL_LEFT_0x40  -> Botão ao lado do scroll (bloqueia win2.cn/g10)");
            sb.AppendLine("#   BTN_BELOW_SCROLL_0x80 -> Botão abaixo do scroll (DPI)");
            sb.AppendLine("#   BTN_SIDE1_0x08        -> Botão lateral 1 (Volume +)");
            sb.AppendLine("#   BTN_SIDE2_0x10        -> Botão lateral 2 (Volume -)");
            sb.AppendLine("#   BTN_MIDDLE_0x04       -> Clique do scroll");
            sb.AppendLine("#   BTN_LEFT_0x01         -> Botão esquerdo (cuidado ao alterar!)");
            sb.AppendLine("#   BTN_RIGHT_0x02        -> Botão direito");
            sb.AppendLine("#   SCROLL_UP             -> Scroll para cima (+120)");
            sb.AppendLine("#   SCROLL_DOWN           -> Scroll para baixo (-120)");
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
            sb.AppendLine("# -------------------- SEÇÃO [MouseSpeed] -------------------");
            sb.AppendLine("#   SPEED_STEP    -> Passo usado por SPEED_UP / SPEED_DOWN (1..10)");
            sb.AppendLine("#   SPEED_CYCLE   -> Níveis ativos de DPI simulado (800,1000,1200,1600,2000)");
            sb.AppendLine("#   SCROLL_LINES  -> Linhas por giro do scroll no Windows (1..20)");
            sb.AppendLine("#   HIDE_TRAY     -> true = oculta ícone na bandeja | false = visível");
            sb.AppendLine("#   NOTIFICATIONS -> true = notificações gerais do Windows | false = silencioso");
            sb.AppendLine("#   DPI_OSD       -> true = exibe aviso flutuante de DPI ao ciclar | false = oculto");
            sb.AppendLine("#   CLOSE_TO_TRAY -> true = botão fechar minimiza p/ bandeja | false = encerra");
            sb.AppendLine("[MouseSpeed]");
            sb.AppendLine("SPEED_STEP=" + SpeedStep);
            sb.AppendLine("SPEED_CYCLE=" + SpeedCycleValues);
            sb.AppendLine("SCROLL_LINES=" + ScrollLines);
            sb.AppendLine("HIDE_TRAY=" + (HideTrayIcon ? "true" : "false"));
            sb.AppendLine("NOTIFICATIONS=" + (ShowNotifications ? "true" : "false"));
            sb.AppendLine("DPI_OSD=" + (ShowDpiOsd ? "true" : "false"));
            sb.AppendLine("CLOSE_TO_TRAY=" + (CloseToTray ? "true" : "false"));
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }

    internal class ActionPreset
    {
        public string Code;
        public string Label;
        public ActionPreset(string code, string label) { Code = code; Label = label; }
        public override string ToString() { return Label; }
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

        public static string GetDisplayName(string code)
        {
            foreach (var p in Presets)
                if (p.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
                    return p.Label;
            return "Personalizado: " + code;
        }
    }

    internal class RemapperContext : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _titleItem;
        private readonly ToolStripMenuItem _pauseItem;
        private readonly ToolStripMenuItem _dpiOsdItem;
        private readonly ToolStripMenuItem _autoStartItem;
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
            ApplyScrollLines(_config.ScrollLines);

            var menu = new ContextMenuStrip
            {
                Renderer = new ToolStripProfessionalRenderer(new DarkColorTable()),
                ShowImageMargin = true,
                BackColor = DwmThemeHelper.SurfaceDark,
                ForeColor = DwmThemeHelper.TextLight
            };
            _titleItem = new ToolStripMenuItem("A4Tech G10-810FL (Aguardando sinal)") { Enabled = false, ForeColor = DwmThemeHelper.TextMuted };
            menu.Items.Add(_titleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Configurar Botões...", null, (s, e) => OpenSettings());
            menu.Items.Add("Ver Log em tempo real...", null, (s, e) => OpenLog());
            menu.Items.Add("Medidor de Polling Rate (Hz)...", null, (s, e) => OpenPollingRate());
            menu.Items.Add("Recarregar config.ini", null, (s, e) => ReloadConfig());
            menu.Items.Add("Abrir pasta do programa", null, (s, e) => Process.Start("explorer.exe", Program.BaseDir));
            _pauseItem = new ToolStripMenuItem("Pausar remapeamento", null, (s, e) => TogglePause());
            menu.Items.Add(_pauseItem);
            _dpiOsdItem = new ToolStripMenuItem("Mostrar aviso de DPI/Vel", null, (s, e) => ToggleDpiOsd())
            {
                Checked = _config.ShowDpiOsd
            };
            menu.Items.Add(_dpiOsdItem);
            _autoStartItem = new ToolStripMenuItem("Iniciar com o Windows", null, (s, e) => ToggleAutoStart())
            {
                Checked = AutoStartHelper.IsEnabled()
            };
            menu.Items.Add(_autoStartItem);
            menu.Items.Add("Ocultar ícone da bandeja", null, (s, e) => HideTrayNow());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, (s, e) => ExitThread());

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
                    Notify("A4Tech G10-810FL conectado! Clique duas vezes no ícone para configurar os botões.", ToolTipIcon.Info);
                else
                    Notify("Receptor A4Tech G10-810FL não encontrado. Conecte o USB e reinicie o programa.", ToolTipIcon.Warning);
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
                _config = saved;
                _config.Save(Program.ConfigPath);
                ApplyScrollLines(_config.ScrollLines);
                _tray.Visible = !_config.HideTrayIcon;
                _dpiOsdItem.Checked = _config.ShowDpiOsd;
                Notify("Configuração salva e aplicada!", ToolTipIcon.Info);
            }, () => ExitThread(), () => OpenLog(), () => OpenPollingRate());
            _settingsForm.Show();
            _settingsForm.BringToFront();
            _settingsForm.Activate();
            NativeMethods.SetForegroundWindow(_settingsForm.Handle);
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
            _logForm.AppendLine("Log iniciado — aperte qualquer botão do A4Tech G10-810FL para ver os parâmetros.", Color.DeepSkyBlue, false);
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
            ApplyScrollLines(_config.ScrollLines);
            _tray.Visible = !_config.HideTrayIcon;
            _dpiOsdItem.Checked = _config.ShowDpiOsd;
            Notify("config.ini recarregado.", ToolTipIcon.Info);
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
                _titleItem.Text = "A4Tech G10-810FL (Receptor desconectado)";
                _tray.Text = "A4Tech G10-810FL (Desconectado)";
                return;
            }
            if (_paused)
            {
                _titleItem.Text = "A4Tech G10-810FL (Pausado)";
                _tray.Text = "A4Tech G10-810FL (Pausado)";
                return;
            }
            bool active = (_lastActivityUtc != DateTime.MinValue) && ((DateTime.UtcNow - _lastActivityUtc).TotalSeconds < 4.0);
            _mouseAppearsActive = active;
            _titleItem.Text = active ? "A4Tech G10-810FL Ativo" : "A4Tech G10-810FL (Em repouso / Desligado)";
            _tray.Text = active ? "A4Tech G10-810FL Ativo" : "A4Tech G10-810FL (Em repouso)";
        }

        private void TogglePause()
        {
            _paused = !_paused;
            _pauseItem.Checked = _paused;
            _pauseItem.Text = _paused ? "Retomar remapeamento" : "Pausar remapeamento";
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
                            _ctx.LogEvent(string.Format("DOWN [0x04] {0} -> MIDDLE_CLICK [Alt+Esc bloqueado] | raw: {1}", ButtonLabel(0x04), hex), Color.Cyan, false);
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
                case 0x01: return "Esquerdo";
                case 0x02: return "Direito";
                case 0x04: return "Meio (Scroll)";
                case 0x08: return "Lateral 1 (Voltar)";
                case 0x10: return "Lateral 2 (Avançar)";
                case 0x40: return "Ao lado do scroll";
                case 0x80: return "Abaixo do scroll";
                default: return "Desconhecido";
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
                string.Format("DOWN [0x40] {1} -> {2} [{0}, win2.cn bloqueado]{3}",
                    source, ButtonLabel(0x40), effectiveAction, rawPart),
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
            ctx.LogEvent(string.Format("DPI (X={0}, Y={0}) [vel Windows: {1}/20]", dpi, speed), Color.Orange, false);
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
                bool isCustom = _forceOrange || itemText.StartsWith("Personalizado:", StringComparison.OrdinalIgnoreCase);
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
            bool isCustom = ForceOrange || text.StartsWith("Personalizado:", StringComparison.OrdinalIgnoreCase);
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
        private string _displayText = "Clique aqui e pressione...";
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
            _displayText = string.IsNullOrEmpty(text) ? "Clique aqui e pressione..." : text;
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
        private bool _loading = true;
        private KeyRecorderFilter _keyRecorderFilter = null;

        public SettingsForm(ButtonConfig current, Action<ButtonConfig> onSave, Action onExit, Action onOpenLog, Action onOpenPolling)
        {
            _onSave = onSave;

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
                _lblSaved.Text = "As alterações são aplicadas automaticamente";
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
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f)); // pill tab bar
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // active page
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f)); // bottom bar
            Controls.Add(root);
            Controls.Add(titleBar);

            // ---------------- CUSTOM PILL TAB BAR (ZERO WHITE STRIP!) ----------------
            var tabHeader = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = DwmThemeHelper.BgDark,
                Padding = new Padding(0, 4, 0, 4)
            };
            root.Controls.Add(tabHeader, 0, 0);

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
            string[] tabNames = { "Botões do Mouse", "Mouse / Windows", "Sobre / Dicas" };
            var tabBtns = new Button[tabNames.Length];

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

            for (int i = 0; i < tabNames.Length; i++)
            {
                int cap = i;
                var tb = new Button
                {
                    Text = tabNames[i],
                    AutoSize = true,
                    MinimumSize = new Size(118, 30),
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
                Text = "Combinação de teclas personalizada",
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
            string[] targetBtnLabels =
            {
                "Botão ao lado do scroll (0x40)",
                "Botão abaixo do scroll (0x80)",
                "Botão lateral 1 (0x08)",
                "Botão lateral 2 (0x10)",
                "Clique do scroll (0x04)",
                "Botão esquerdo (0x01)",
                "Botão direito (0x02)",
                "Scroll para cima (+120)",
                "Scroll para baixo (-120)"
            };
            foreach (var lblTxt in targetBtnLabels) cbTargetBtn.Items.Add(lblTxt);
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
                Text = "Limpar",
                AutoSize = true,
                MinimumSize = new Size(80, 26),
                Margin = new Padding(0, 0, 8, 0)
            };
            DwmThemeHelper.StyleButton(btnClearCombo);

            var btnApplyCombo = new Button
            {
                Text = "Aplicar",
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
                    lblActiveCombos.Text = "Código: " + hex;
                    lblActiveCombos.ForeColor = DwmThemeHelper.AccentBlue;
                    lblActiveCombos.Visible = true;
                }
            };

            Action startRecording = () =>
            {
                previousComboCode = recordedComboCode;
                isRecordingCombo = true;
                chordTokens.Clear();
                txtRecordCombo.SetState("Pressione a tecla/atalho...", false, true);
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
                Text = "Escolha a ação de cada botão (use ↑/↓ para navegar e Enter ou clique para confirmar):",
                AutoSize = true,
                ForeColor = DwmThemeHelper.TextLight,
                Margin = new Padding(0, 0, 0, 8)
            };
            tblButtons.Controls.Add(lblHeader, 0, 1);
            tblButtons.SetColumnSpan(lblHeader, 2);

            _cb0x40 = AddButtonRow(tblButtons, 2, "Botão ao lado do scroll (0x40):", current.Button0x40, "DEFAULT", "Duplo clique (padrão do mouse)");
            _cb0x80 = AddButtonRow(tblButtons, 3, "Botão abaixo do scroll (0x80):", current.Button0x80, "SPEED_CYCLE", "Alterar DPI (padrão do mouse)");
            _cb0x08 = AddButtonRow(tblButtons, 4, "Botão lateral 1 (0x08):", current.Button0x08, "VOL_UP", "Volume + (padrão do mouse)");
            _cb0x10 = AddButtonRow(tblButtons, 5, "Botão lateral 2 (0x10):", current.Button0x10, "VOL_DOWN", "Volume - (padrão do mouse)");
            _cb0x04 = AddButtonRow(tblButtons, 6, "Clique do scroll (0x04):", current.Button0x04, "MIDDLE_CLICK", "Clique do scroll (padrão do mouse)");
            _cb0x01 = AddButtonRow(tblButtons, 7, "Botão esquerdo (0x01):", current.Button0x01, "DEFAULT", "Clique esquerdo (padrão do mouse)");
            _cb0x02 = AddButtonRow(tblButtons, 8, "Botão direito (0x02):", current.Button0x02, "DEFAULT", "Clique direito (padrão do mouse)");
            _cbScrollUp = AddButtonRow(tblButtons, 9, "Scroll para cima (+120):", current.ScrollUp, "DEFAULT", "Rolar para cima (padrão do mouse)");
            _cbScrollDown = AddButtonRow(tblButtons, 10, "Scroll para baixo (-120):", current.ScrollDown, "DEFAULT", "Rolar para baixo (padrão do mouse)");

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
                    txtRecordCombo.SetState("Clique aqui e pressione...", false, false);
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
                txtRecordCombo.SetState("Clique aqui e pressione...", false, false);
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
                Text = "Dica: o botão 0x40 já bloqueia o site win2.cn/g10. Segurar VOL+/VOL- repete de forma suave. Cuidado ao alterar o Botão Esquerdo.",
                AutoSize = true,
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
                Text = "Movimento e Scroll (nativo do Windows)",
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
            pnlSpeedSlider.Controls.Add(new Label { Text = "Lenta", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = DwmThemeHelper.TextMuted }, 0, 0);
            pnlSpeedSlider.Controls.Add(_trkSpeed, 1, 0);
            pnlSpeedSlider.Controls.Add(new Label { Text = "Rápida", AutoSize = true, Anchor = AnchorStyles.Right, ForeColor = DwmThemeHelper.TextMuted }, 2, 0);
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

            tblSpeed.Controls.Add(MakeFieldLabel("Velocidade:"), 0, 0);
            tblSpeed.Controls.Add(pnlSpeedSlider, 1, 0);
            tblSpeed.SetColumnSpan(pnlSpeedSlider, 3);

            tblSpeed.Controls.Add(MakeFieldLabel("Linhas do Scroll:"), 0, 1);
            tblSpeed.Controls.Add(_numScroll, 1, 1);
            tblSpeed.Controls.Add(MakeFieldLabel("Duplo clique (ms):"), 2, 1);
            tblSpeed.Controls.Add(_numDblClick, 3, 1);

            tblSpeed.Controls.Add(MakeFieldLabel("Passo (+/-):"), 0, 2);
            tblSpeed.Controls.Add(_numStep, 1, 2);

            tblSpeed.Controls.Add(MakeFieldLabel("Ciclo DPI (sim.):"), 0, 3);
            tblSpeed.Controls.Add(pnlDpiButtons, 1, 3);
            tblSpeed.SetColumnSpan(pnlDpiButtons, 3);

            grpSpeed.Controls.Add(tblSpeed);
            stackWin.Controls.Add(grpSpeed, 0, 0);

            // Group 2: Opções Avançadas (espelhando Propriedades de Mouse do Windows)
            var grpAdv = new GroupBox
            {
                Text = "Opções do Ponteiro (igual ao Windows)",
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
            _chkTrails = new CheckBox { Text = "Exibir rastro do ponteiro", AutoSize = true, Checked = curTrails > 1, Margin = new Padding(0, 6, 0, 6) };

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
            pnlTrailLen.Controls.Add(new Label { Text = "Curto", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = DwmThemeHelper.TextMuted }, 0, 0);
            pnlTrailLen.Controls.Add(_trkTrails, 1, 0);
            pnlTrailLen.Controls.Add(new Label { Text = "Longo", AutoSize = true, Anchor = AnchorStyles.Right, ForeColor = DwmThemeHelper.TextMuted }, 2, 0);

            _chkPrecision = new CheckBox { Text = "Aprimorar precisão do ponteiro", AutoSize = true, Checked = WindowsMouseHelper.GetEnhancePrecision(), Margin = new Padding(0, 4, 0, 6) };
            _chkSnapTo = new CheckBox { Text = "Mover ponteiro para o botão padrão", AutoSize = true, Checked = WindowsMouseHelper.GetSnapToDefault(), Margin = new Padding(0, 4, 0, 6) };
            _chkVanish = new CheckBox { Text = "Ocultar ponteiro ao digitar", AutoSize = true, Checked = WindowsMouseHelper.GetVanish(), Margin = new Padding(0, 4, 0, 6) };
            _chkSonar = new CheckBox { Text = "Localizar ponteiro com CTRL", AutoSize = true, Checked = WindowsMouseHelper.GetSonar(), Margin = new Padding(0, 4, 0, 2) };
            _chkSwap = new CheckBox { Text = "Inverter botões esquerdo e direito", AutoSize = true, Checked = WindowsMouseHelper.GetSwapButtons(), Margin = new Padding(0, 4, 0, 2) };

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
                Text = "Notificações e Bandeja (Systray)",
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
            _chkNotify = new CheckBox { Text = "Notificações gerais", AutoSize = true, Checked = current.ShowNotifications, Margin = new Padding(0, 3, 12, 5) };
            _chkDpiOsd = new CheckBox { Text = "Aviso DPI/Vel (sem som)", AutoSize = true, Checked = current.ShowDpiOsd, Margin = new Padding(0, 3, 12, 5) };
            _chkHideTray = new CheckBox { Text = "Ocultar ícone da bandeja", AutoSize = true, Checked = current.HideTrayIcon, Margin = new Padding(0, 2, 12, 5) };
            _chkAutoStart = new CheckBox { Text = "Iniciar com o Windows (no systray)", AutoSize = true, Checked = AutoStartHelper.IsEnabled(), Margin = new Padding(0, 2, 12, 5) };
            _rbCloseTray = new RadioButton { Text = "Botão fechar minimiza para a bandeja", AutoSize = true, Checked = current.CloseToTray, ForeColor = DwmThemeHelper.TextLight, Margin = new Padding(0, 2, 12, 2) };
            _rbCloseExit = new RadioButton { Text = "Botão fechar encerra o programa", AutoSize = true, Checked = !current.CloseToTray, ForeColor = DwmThemeHelper.TextLight, Margin = new Padding(0, 2, 12, 2) };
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
                Text = "Esquema de Ponteiros (Cursores do Windows)",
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
                Text = "Aplicar",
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
                    _lblSaved.Text = "Cursor alterado: " + item.Name;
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
                    _lblSaved.Text = "Cursor alterado: " + item.Name;
                    _lblSaved.ForeColor = DwmThemeHelper.AccentBlue;
                    _savedFadeTimer.Stop();
                    _savedFadeTimer.Start();
                }
            };

            var btnOpenWinCursors = new Button
            {
                Text = "Abrir Ponteiros do Windows (.cur / .ani)",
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
                Text = "Medidor Polling Rate (Hz)",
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
                RowCount = 6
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
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            grpAboutHeader.Controls.Add(new Label
            {
                Text = "Dispositivo: VID_09DA:PID_054F  ·  Canal proprietário: MI_00&&COL04 (0xFFA0:0x00A5)\n" +
                       "Compatível com pacotes 125 Hz (04 44 30), 250 Hz (04 41 2C) e 500 Hz (04 82 26). Sem driver legado.",
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.6f)
            });
            stackAbout.Controls.Add(grpAboutHeader, 0, 0);

            var grpDpiTips = new GroupBox
            {
                Text = "Resolução / DPI recomendado por monitor",
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            grpDpiTips.Controls.Add(new Label
            {
                Text = "• 1280×1024 → 800 DPI     • 1440×900 → 1000 DPI     • 1680×1050 → 1200 DPI\n" +
                       "• 1920×1200 → 1600 DPI   • Alta resolução / rápido → 2000 DPI\n" +
                       "Quanto maior o DPI, mais pontos o cursor percorre por polegada movida.",
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.5f)
            });
            stackAbout.Controls.Add(grpDpiTips, 0, 1);

            var grpHzTips = new GroupBox
            {
                Text = "Taxa de Relatório / Polling Rate (MRR)",
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            grpHzTips.Controls.Add(new Label
            {
                Text = "• 125 Hz (8 ms) — Escritório: padrão USB, menor consumo de pilha.\n" +
                       "• 250 Hz (4 ms) — Design de fotos: equilíbrio entre resposta e autonomia.\n" +
                       "• 500 Hz (2 ms) — Jogos: menor atraso, mas gasta mais bateria.\n" +
                       "Se o cursor falhar ou desfasar, reduza a taxa de relatório.",
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.5f)
            });
            stackAbout.Controls.Add(grpHzTips, 0, 2);

            var grpPowerTips = new GroupBox
            {
                Text = "Economia de Energia, Bateria e Sinal RF",
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            grpPowerTips.Controls.Add(new Label
            {
                Text = "• Use mousepad de cor clara (economiza mais energia que preto) e pilhas recarregáveis em 500 Hz.\n" +
                       "• Desligue a chave do mouse em viagens. Abaixo de 1,1 V / 25% o ponteiro laser pode falhar.\n" +
                       "• Reativação: por movimento (~0,8 mA) vs. por clique (~0,01 mA).\n" +
                       "• Sinal sem fio: quanto menor o indicador, melhor (< 120 é ótimo). Use extensão USB se houver interferência.\n" +
                       "• Canal RF: Auto Salto (1 kit) ou Trava de Canal / Channel-lock (vários kits no mesmo local).",
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.4f)
            });
            stackAbout.Controls.Add(grpPowerTips, 0, 3);

            var grpWheelTips = new GroupBox
            {
                Text = "Scroll 4-Way (Vertical e Horizontal)",
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 6)
            };
            grpWheelTips.Controls.Add(new Label
            {
                Text = "• Vertical: ajuste o número de linhas em Mouse / Windows → Linhas do Scroll.\n" +
                       "• Horizontal: no Windows e em planilhas (Excel/navegador), segure Shift + gire o scroll para rolar para os lados sem precisar inclinar a rodinha.",
                AutoSize = true,
                MaximumSize = new Size(605, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.5f)
            });
            stackAbout.Controls.Add(grpWheelTips, 0, 4);

            var grpAppTips = new GroupBox
            {
                Text = "Recursos e Atalhos do Programa",
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Color.FromArgb(245, 130, 32),
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 0)
            };
            grpAppTips.Controls.Add(new Label
            {
                Text = "• Combinações: clique na caixa e aperte as teclas (F1–F24, CTRL/SHIFT/ALT/WIN, ABNT2); clique em Aplicar para salvar.\n" +
                       "• Cores: verde-ciano = padrão de origem do mouse  ·  laranja = ação personalizada.\n" +
                       "• 0x40 bloqueia win2.cn/g10 automaticamente e executa Duplo clique (padrão) ou seu atalho.\n" +
                       "• Botões 0x02 / 0x04 usam clique pareado (DOWN/UP) sem bloquear o mouse principal.\n" +
                       "• Log: filtros separados para heartbeat/scroll e movimento (MI_01). Duplo clique no .exe abre direto.",
                AutoSize = true,
                MaximumSize = new Size(605, 0),
                Dock = DockStyle.Top,
                ForeColor = DwmThemeHelper.TextLight,
                Font = new Font("Segoe UI", 8.4f)
            });
            stackAbout.Controls.Add(grpAppTips, 0, 5);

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
                Text = "As alterações são aplicadas automaticamente",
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
                Text = "Encerrar",
                AutoSize = true,
                MinimumSize = new Size(86, 32),
                Margin = new Padding(0, 0, 8, 0)
            };
            DwmThemeHelper.StyleAccentButton(btnExit, Color.FromArgb(215, 75, 85), Color.FromArgb(88, 36, 44), Color.FromArgb(145, 48, 56));
            btnExit.Click += (s, e) => { _exitingByButton = true; Close(); onExit(); };

            var btnLog = new Button
            {
                Text = "Log em tempo real",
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
            btnOpenIni.Click += (s, e) => Process.Start("notepad.exe", Program.ConfigPath);

            rightBtns.Controls.Add(btnExit);
            rightBtns.Controls.Add(btnLog);
            rightBtns.Controls.Add(btnOpenIni);
            bottomBar.Controls.Add(rightBtns, 1, 0);
            root.Controls.Add(bottomBar, 0, 2);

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
            var custom = new ActionPreset(norm, "Personalizado: " + norm);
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
                CloseToTray = _rbCloseTray.Checked
            };
            _onSave(updated);

            _lblSaved.Text = "Salvo automaticamente (" + DateTime.Now.ToString("HH:mm:ss") + ")";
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

        private static DarkSelectControl AddButtonRow(TableLayoutPanel parent, int row, string label, string currentCode, string originCode, string originLabel)
        {
            var lbl = new Label
            {
                Text = label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 8, 8)
            };
            parent.Controls.Add(lbl, 0, row);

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

                if (isOrigin && !string.IsNullOrEmpty(originLabel))
                    cb.Items.Add(new ActionPreset(p.Code, originLabel));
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
                var custom = new ActionPreset(currentCode.ToUpperInvariant(), "Personalizado: " + currentCode.ToUpperInvariant());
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
        private readonly Label _lblList;
        private readonly Label _lblAvg;
        private readonly Label _lblActiveBand;

        public PollingRateForm()
        {
            Text = "Taxa de Relatório (MRR / Polling Rate) - A4Tech G10-810FL";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(460, 290);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.2f);
            BackColor = DwmThemeHelper.BgDark;
            ForeColor = DwmThemeHelper.TextLight;
            HandleCreated += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);
            Shown += (s, e) => DwmThemeHelper.ApplyDarkRounded(this);

            var titleBar = DwmThemeHelper.BuildTitleBar(this, "Taxa de Relatório (MRR) · A4Tech G10-810FL", true, false);

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 10, 16, 14),
                BackColor = DwmThemeHelper.BgDark
            };

            var grpInfo = new GroupBox
            {
                Text = "Referência (G10 Multi-Mode)",
                Location = new Point(16, 10),
                Size = new Size(256, 134),
                ForeColor = DwmThemeHelper.TextLight
            };
            grpInfo.Controls.Add(new Label
            {
                Text = "• 125 Hz  (8 ms / Escritório)\n• 250 Hz  (4 ms / Design de fotos)\n• 500 Hz  (2 ms / Jogos)",
                Location = new Point(12, 26),
                Size = new Size(232, 66),
                ForeColor = DwmThemeHelper.TextLight
            });
            _lblActiveBand = new Label
            {
                Text = "Mova o mouse para medir...",
                Location = new Point(12, 98),
                Size = new Size(232, 22),
                ForeColor = DwmThemeHelper.AccentBlue,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            grpInfo.Controls.Add(_lblActiveBand);
            body.Controls.Add(grpInfo);

            var grpList = new GroupBox
            {
                Text = "Lista (últimas 5)",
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
            grpList.Controls.Add(_lblList);
            body.Controls.Add(grpList);

            var pnlAvg = new Panel
            {
                Location = new Point(16, 156),
                Size = new Size(428, 44),
                BackColor = DwmThemeHelper.SurfaceDark
            };
            pnlAvg.HandleCreated += (s, e) => DwmThemeHelper.RoundControl(pnlAvg, 10);
            _lblAvg = new Label
            {
                Text = "Taxa Média: — Hz",
                Dock = DockStyle.Fill,
                ForeColor = DwmThemeHelper.AccentBlue,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlAvg.Controls.Add(_lblAvg);
            body.Controls.Add(pnlAvg);

            body.Controls.Add(new Label
            {
                Text = "Leitura real via Windows Raw Input (WM_INPUT). Trocar a taxa gravada no receptor requer capturar o comando USB (Wireshark + USBPcap).",
                Location = new Point(16, 208),
                Size = new Size(428, 34),
                ForeColor = DwmThemeHelper.TextMuted,
                Font = new Font("Segoe UI", 8.0f)
            });

            Controls.Add(body);
            Controls.Add(titleBar);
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
            _lblAvg.Text = "Taxa Média: " + avg + " Hz";

            if (avg >= 380) _lblActiveBand.Text = "Faixa detectada: ~500 Hz (Jogos)";
            else if (avg >= 185) _lblActiveBand.Text = "Faixa detectada: ~250 Hz (Design)";
            else _lblActiveBand.Text = "Faixa detectada: ~125 Hz (Escritório)";
        }
    }

    internal class LogForm : Form
    {
        private readonly RichTextBox _rtb;
        private readonly Panel _scrollBar;
        private readonly CheckBox _chkShowNoise;
        private readonly CheckBox _chkShowMove;
        private readonly CheckBox _chkAutoScroll;
        private bool _draggingThumb = false;
        private int _dragOffsetY = 0;

        public bool ShowMovement { get { return !IsDisposed && _chkShowMove != null && _chkShowMove.Checked; } }

        public LogForm()
        {
            Text = "Log em tempo real - A4Tech G10-810FL (VID_09DA:PID_054F)";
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
                Text = "Mostrar heartbeat / scroll raw",
                Location = new Point(12, 11),
                AutoSize = true,
                Checked = false,
                ForeColor = DwmThemeHelper.TextLight
            };
            topBar.Controls.Add(_chkShowNoise);

            _chkShowMove = new CheckBox
            {
                Text = "Mostrar movimento",
                Location = new Point(214, 11),
                AutoSize = true,
                Checked = false,
                ForeColor = DwmThemeHelper.TextLight
            };
            topBar.Controls.Add(_chkShowMove);

            _chkAutoScroll = new CheckBox
            {
                Text = "Auto-rolagem",
                Location = new Point(358, 11),
                AutoSize = true,
                Checked = true,
                ForeColor = DwmThemeHelper.TextLight
            };
            topBar.Controls.Add(_chkAutoScroll);

            var btnCopy = new Button
            {
                Text = "Copiar Tudo",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(492, 7),
                Size = new Size(96, 28)
            };
            DwmThemeHelper.StyleButton(btnCopy);
            btnCopy.Click += (s, e) =>
            {
                if (_rtb.Text.Length > 0) Clipboard.SetText(_rtb.Text);
            };
            topBar.Controls.Add(btnCopy);

            var btnClear = new Button
            {
                Text = "Limpar",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(594, 7),
                Size = new Size(80, 28)
            };
            DwmThemeHelper.StyleButton(btnClear);
            btnClear.Click += (s, e) => { _rtb.Clear(); _scrollBar.Invalidate(); };
            topBar.Controls.Add(btnClear);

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
            Controls.Add(DwmThemeHelper.BuildTitleBar(this, "Log em tempo real · A4Tech G10-810FL · v" + Program.AppVersion, true, true));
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
