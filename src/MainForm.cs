using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TaldoMacro
{
    internal sealed class MainForm : Form
    {
        // ---- settings ----------------------------------------------------
        private readonly IniFile _ini;
        private int _winX, _winY;
        private int _pad = 5;
        private double _speed = 1.0;
        private double _speedCustom = 1.5;
        private int _recVk = 0x7B;      // F12
        private int _recMods = 0;
        private int _playVk = 0x77;     // F8
        private int _playMods = 0;
        private int _capVk = 0x78;      // F9
        private int _capMods = 0;
        private bool _topmost = true;
        private bool _hideCaptions;
        private bool _imageMode = true;
        private bool _oskKeys = true;
        private int _imageSize = 32;
        private int _imageTol = 85;
        private int _imageTimeout = 5;
        private int _imageFallback = 0;
        private bool _localFirst = true;
        private int _loops = 1;
        private bool _continuous;
        private string _toolbarImage = "";

        // GitHub update check
        private string _updateRepo = "";
        private bool _updateCheck = true;
        private long _updateLast;
        private bool _checkingUpdates;
        private bool _isCompiled;
        private ToolStripMenuItem _miUpdateStartup;
        private ToolStripMenuItem _miUpdateRepo;

        // ---- recording / playback ---------------------------------------
        private Recording _rec = new Recording();
        private string _currentFile = "";
        private volatile bool _recording;
        private volatile bool _playing;
        private volatile bool _paused;
        private volatile bool _stopFlag;
        private ManualResetEvent _resume = new ManualResetEvent(true);
        private Thread _playThread;
        private int _recStartTick;
        private int _playStartTick;
        private int _playStep;
        private int _playLoop;
        private volatile bool _waitingImage;
        private int _waitStart;
        private bool _skipUp;
        private bool _oskSuppressUp;
        private bool _testHotkeyHeld;
        private bool _hasLastMove;
        private int _lastMoveTick;
        private Point _lastMovePt;

        // F9 image click: a quick physical click on the same spot is folded into it
        private bool _suppressClickUp;
        private int _suppressX, _suppressY, _suppressUntil;

        private readonly bool _debug;
        private readonly string _debugPath;

        // ---- hooks -------------------------------------------------------
        private readonly uint _ownPid;
        private readonly bool _allowInjectedMouse;
        private readonly bool _allowInjectedKeys;
        private IntPtr _keyHook;
        private IntPtr _mouseHook;
        private Native.HookProc _keyProc;
        private Native.HookProc _mouseProc;
        private bool _hotRecHeld;
        private bool _hotPlayHeld;
        private bool _hotCapHeld;
        private bool _emergencyHeld;

        // ---- ui ----------------------------------------------------------
        private readonly System.Windows.Forms.Timer _uiTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _autoTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _licenseTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _testKeyTimer = new System.Windows.Forms.Timer();
        private readonly ContextMenuStrip _ctx = new ContextMenuStrip();
        private Rectangle _rRec, _rPlay, _rStop, _rMenu;
        private int _hover = -1;
        private bool _dragging;
        private Point _dragOffset;
        private Font _font;
        private Bitmap _barImage;
        private string _status = "Pronto";
        private Color _statusColor = Color.FromArgb(205, 205, 218);
        private string _toastText = "";
        private int _toastUntil;
        private bool _dialogOpen;
        private bool _hooksInstalled;

        private readonly List<ToolStripMenuItem> _speedItems = new List<ToolStripMenuItem>();
        private readonly List<ToolStripMenuItem> _loopItems = new List<ToolStripMenuItem>();
        private readonly List<ToolStripMenuItem> _sizeItems = new List<ToolStripMenuItem>();
        private readonly List<ToolStripMenuItem> _fallbackItems = new List<ToolStripMenuItem>();
        private readonly List<ToolStripMenuItem> _recKeyItems = new List<ToolStripMenuItem>();
        private readonly List<ToolStripMenuItem> _playKeyItems = new List<ToolStripMenuItem>();
        private readonly List<ToolStripMenuItem> _capKeyItems = new List<ToolStripMenuItem>();
        private ToolStripMenuItem _miRecAction, _miPlayAction, _miSpeed, _miLoops;
        private ToolStripMenuItem _miImageMode, _miLocal, _miFallback, _miTopMost, _miCaptions;
        private ToolStripMenuItem _miOskKeys;

        public MainForm()
        {
            _ownPid = (uint)Process.GetCurrentProcess().Id;
            bool allowAllInjected = Environment.GetEnvironmentVariable("MT_ALLOW_INJECTED") == "1";
            _allowInjectedMouse = allowAllInjected || Environment.GetEnvironmentVariable("MT_ALLOW_INJECTED_MOUSE") == "1";
            _allowInjectedKeys = allowAllInjected || Environment.GetEnvironmentVariable("MT_ALLOW_INJECTED_KEYS") == "1";
            _debug = Environment.GetEnvironmentVariable("MT_DEBUG_LOG") == "1";
            _debugPath = Path.Combine(Application.StartupPath, "TaldoMacro_debug.log");
            _ini = new IniFile(Path.Combine(Application.StartupPath, "TaldoMacro.ini"));
            LoadSettings();
            DebugLog("start pid=" + _ownPid + " speed=" + _speed + " image=" + _imageMode + " size=" + _imageSize);

            _font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

            Text = "Taldo Macro";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            try { this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(22, 22, 28);
            TopMost = _topmost;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            LoadBarImage();
            BuildMenu();
            UpdateBarSize();
            Location = ClampLocation(new Point(_winX, _winY));
            _winX = Location.X;
            _winY = Location.Y;
            RefreshStatus();
            RefreshMenu();
            SaveSettings();

            _uiTimer.Interval = 150;
            _uiTimer.Tick += delegate
            {
                if (_recording || _playing)
                {
                    RefreshStatus();
                    Invalidate();
                }
                else if (_toastUntil != 0)
                {
                    RefreshStatus();
                    Invalidate();
                }
            };
            _uiTimer.Start();

            _licenseTimer.Interval = 60000;
            _licenseTimer.Tick += delegate { CheckLicenseRuntime(); };
            _licenseTimer.Start();

            _testKeyTimer.Interval = 350;
            _testKeyTimer.Tick += delegate
            {
                _testKeyTimer.Stop();
                Native.KeyEvent(0x1B, 0x01, false, false);
                Thread.Sleep(35);
                Native.KeyEvent(0x1B, 0x01, false, true);
                ShowToast("Esc enviado");
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE (never steal focus)
                cp.ExStyle |= 0x00040000; // WS_EX_APPWINDOW (taskbar button)
                return cp;
            }
        }

        // =================================================================
        // Settings
        // =================================================================
        private void LoadSettings()
        {
            _winX = _ini.GetInt("window_x", 2);
            _winY = _ini.GetInt("window_y", 684);
            _pad = Clamp(_ini.GetInt("toolbar_padding", 5), 0, 20);
            _speed = Clamp(_ini.GetDouble("speed", 1.0), 0.1, 100.0);
            _speedCustom = Clamp(_ini.GetDouble("speed_custom", 1.5), 0.1, 100.0);
            _recVk = ValidVk(_ini.GetInt("record_key", 0x7B)) ? _ini.GetInt("record_key", 0x7B) : 0x7B;
            _recMods = Clamp(_ini.GetInt("record_mods", 0), 0, 7);
            _playVk = ValidVk(_ini.GetInt("play_key", 0x77)) ? _ini.GetInt("play_key", 0x77) : 0x77;
            _playMods = Clamp(_ini.GetInt("play_mods", 0), 0, 7);
            _capVk = ValidVk(_ini.GetInt("capture_key", 0x78)) ? _ini.GetInt("capture_key", 0x78) : 0x78;
            _capMods = Clamp(_ini.GetInt("capture_mods", 0), 0, 7);
            _topmost = _ini.GetInt("topmost", 1) != 0;
            _hideCaptions = _ini.GetInt("hide_captions", 0) != 0;
            _imageMode = _ini.GetInt("image_mode", 1) != 0;
            _oskKeys = _ini.GetInt("osk_keys", 1) != 0;
            _imageSize = NormalizeSize(_ini.GetInt("image_size", 32));
            _imageTol = Clamp(_ini.GetInt("image_tolerance", 85), 50, 99);
            _imageTimeout = Clamp(_ini.GetInt("image_timeout", 5), 0, 120);
            _imageFallback = Clamp(_ini.GetInt("image_fallback", 0), 0, 2);
            _localFirst = _ini.GetInt("image_local", 1) != 0;
            _loops = Math.Max(1, _ini.GetInt("loops", 1));
            _continuous = _ini.GetInt("continuous", 0) != 0;
            _toolbarImage = _ini.Get("toolbar_image", "");

            _updateRepo = _ini.Get("update_repo", "gfmir100/TaldoMacro");
            _updateCheck = _ini.GetInt("update_check", 1) != 0;
            long.TryParse(_ini.Get("update_last", "0"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out _updateLast);
        }

        private void SaveSettings()
        {
            _ini.SetInt("window_x", _winX);
            _ini.SetInt("window_y", _winY);
            _ini.SetInt("toolbar_padding", _pad);
            _ini.SetDouble("speed", _speed);
            _ini.SetDouble("speed_custom", _speedCustom);
            _ini.SetInt("record_key", _recVk);
            _ini.SetInt("record_mods", _recMods);
            _ini.SetInt("play_key", _playVk);
            _ini.SetInt("play_mods", _playMods);
            _ini.SetInt("capture_key", _capVk);
            _ini.SetInt("capture_mods", _capMods);
            _ini.SetInt("topmost", _topmost ? 1 : 0);
            _ini.SetInt("hide_captions", _hideCaptions ? 1 : 0);
            _ini.SetInt("image_mode", _imageMode ? 1 : 0);
            _ini.SetInt("osk_keys", _oskKeys ? 1 : 0);
            _ini.SetInt("image_size", _imageSize);
            _ini.SetInt("image_tolerance", _imageTol);
            _ini.SetInt("image_timeout", _imageTimeout);
            _ini.SetInt("image_fallback", _imageFallback);
            _ini.SetInt("image_local", _localFirst ? 1 : 0);
            _ini.SetInt("loops", _loops);
            _ini.SetInt("continuous", _continuous ? 1 : 0);
            _ini.Set("toolbar_image", _toolbarImage);
            _ini.Set("update_repo", _updateRepo);
            _ini.SetInt("update_check", _updateCheck ? 1 : 0);
            _ini.Set("update_last", _updateLast.ToString(CultureInfo.InvariantCulture));
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static bool ValidVk(int vk) { return vk > 0 && vk < 0xFE; }
        private static int NormalizeSize(int s)
        {
            if (s < 16) return 24;
            if (s > 96) return 64;
            return s;
        }

        // =================================================================
        // Menu
        // =================================================================
        private ToolStripMenuItem AddTop(string text, EventHandler click)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text);
            if (click != null) it.Click += click;
            _ctx.Items.Add(it);
            return it;
        }

        private static ToolStripMenuItem AddSub(ToolStripMenuItem parent, string text, EventHandler click)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text);
            if (click != null) it.Click += click;
            parent.DropDownItems.Add(it);
            return it;
        }

        private void BuildMenu()
        {
            _ctx.ShowImageMargin = false;
            _ctx.Font = new Font("Segoe UI", 9F);
            _ctx.Opening += delegate { RefreshMenu(); };

            _miRecAction = AddTop("Gravar / Parar", delegate { ToggleRecord(); });
            _miPlayAction = AddTop("Reproduzir / Pausar", delegate { TogglePlayPause(); });
            _ctx.Items.Add(new ToolStripSeparator());

            _miSpeed = AddTop("Velocidade", null);
            double[] presets = new double[] { 0.5, 1.0, 1.5, 2.0, 2.5, 4.0, 8.0 };
            for (int i = 0; i < presets.Length; i++)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(FormatSpeed(presets[i]));
                it.Tag = presets[i];
                it.Click += SpeedClick;
                _speedItems.Add(it);
                _miSpeed.DropDownItems.Add(it);
            }
            _miSpeed.DropDownItems.Add(new ToolStripSeparator());
            AddSub(_miSpeed, "Personalizada...", delegate { AskCustomSpeed(); });

            _miLoops = AddTop("Repetições", null);
            ToolStripMenuItem cont = new ToolStripMenuItem("Contínuo");
            cont.Tag = -1;
            cont.Click += LoopClick;
            _loopItems.Add(cont);
            _miLoops.DropDownItems.Add(cont);
            _miLoops.DropDownItems.Add(new ToolStripSeparator());
            int[] lp = new int[] { 1, 2, 3, 5, 10, 20 };
            for (int i = 0; i < lp.Length; i++)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(lp[i].ToString(CultureInfo.InvariantCulture) + "x");
                it.Tag = lp[i];
                it.Click += LoopClick;
                _loopItems.Add(it);
                _miLoops.DropDownItems.Add(it);
            }
            _miLoops.DropDownItems.Add(new ToolStripSeparator());
            AddSub(_miLoops, "Definir...", delegate { AskLoops(); });

            AddTop("Parar tudo", delegate { StopAll(); });
            _ctx.Items.Add(new ToolStripSeparator());

            // Image detection
            ToolStripMenuItem img = AddTop("Detecção de imagem", null);
            _miImageMode = new ToolStripMenuItem("Captura de imagem na gravação");
            _miImageMode.Click += delegate
            {
                _imageMode = !_imageMode;
                SaveSettings();
                RefreshMenu();
                ShowToast(_imageMode ? "Captura de imagem ATIVADA" : "Captura de imagem desativada");
            };
            img.DropDownItems.Add(_miImageMode);

            ToolStripMenuItem sizeMenu = new ToolStripMenuItem("Tamanho do trecho");
            int[] sizes = new int[] { 24, 32, 40, 48, 64 };
            for (int i = 0; i < sizes.Length; i++)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(sizes[i] + " x " + sizes[i] + " px");
                it.Tag = sizes[i];
                it.Click += delegate(object sender, EventArgs e)
                {
                    ToolStripMenuItem mi = (ToolStripMenuItem)sender;
                    _imageSize = (int)mi.Tag;
                    SaveSettings();
                    RefreshMenu();
                };
                _sizeItems.Add(it);
                sizeMenu.DropDownItems.Add(it);
            }
            img.DropDownItems.Add(sizeMenu);

            _miLocal = new ToolStripMenuItem("Procurar primeiro perto do local gravado");
            _miLocal.Click += delegate
            {
                _localFirst = !_localFirst;
                SaveSettings();
                RefreshMenu();
            };
            img.DropDownItems.Add(_miLocal);

            AddSub(img, "Tolerância / espera...", delegate { AskImageSettings(); });

            _miFallback = new ToolStripMenuItem("Se não encontrar a imagem");
            string[] fb = new string[] { "Aguardar imagem (até encontrar)", "Pular o clique", "Parar a reprodução" };
            for (int i = 0; i < fb.Length; i++)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(fb[i]);
                it.Tag = i;
                it.Click += delegate(object sender, EventArgs e)
                {
                    ToolStripMenuItem mi = (ToolStripMenuItem)sender;
                    _imageFallback = (int)mi.Tag;
                    SaveSettings();
                    RefreshMenu();
                };
                _fallbackItems.Add(it);
                _miFallback.DropDownItems.Add(it);
            }
            img.DropDownItems.Add(_miFallback);

            _ctx.Items.Add(new ToolStripSeparator());

            // Files
            ToolStripMenuItem file = AddTop("Arquivo", null);
            AddSub(file, "Abrir gravação...", delegate { OpenRecording(); });
            AddSub(file, "Salvar", delegate { SaveRecording(false); });
            AddSub(file, "Salvar como...", delegate { SaveRecording(true); });
            file.DropDownItems.Add(new ToolStripSeparator());
            AddSub(file, "Exportar EXE autônomo...", delegate { ExportExe(); });
            file.DropDownItems.Add(new ToolStripSeparator());
            AddSub(file, "Limpar gravação", delegate { ClearRecording(); });

            // Hotkeys
            ToolStripMenuItem hk = AddTop("Atalhos", null);
            ToolStripMenuItem recHk = new ToolStripMenuItem("Gravação");
            BuildHotkeyItems(recHk, 0);
            ToolStripMenuItem playHk = new ToolStripMenuItem("Reprodução");
            BuildHotkeyItems(playHk, 1);
            ToolStripMenuItem capHk = new ToolStripMenuItem("Captura de imagem");
            BuildHotkeyItems(capHk, 2);
            hk.DropDownItems.Add(recHk);
            hk.DropDownItems.Add(playHk);
            hk.DropDownItems.Add(capHk);

            // Bar
            ToolStripMenuItem bar = AddTop("Barra de ferramentas", null);
            AddSub(bar, "Usar imagem personalizada...", delegate { PickBarImage(); });
            AddSub(bar, "Remover imagem", delegate
            {
                _toolbarImage = "";
                LoadBarImage();
                SaveSettings();
                Invalidate();
            });
            AddSub(bar, "Espaçamento...", delegate { AskPadding(); });
            bar.DropDownItems.Add(new ToolStripSeparator());
            _miCaptions = new ToolStripMenuItem("Mostrar legenda");
            _miCaptions.Click += delegate
            {
                _hideCaptions = !_hideCaptions;
                SaveSettings();
                UpdateBarSize();
                RefreshMenu();
            };
            bar.DropDownItems.Add(_miCaptions);
            _miTopMost = new ToolStripMenuItem("Sempre no topo");
            _miTopMost.Click += delegate
            {
                _topmost = !_topmost;
                TopMost = _topmost;
                SaveSettings();
                RefreshMenu();
            };
            _miTopMost.Checked = true;
            bar.DropDownItems.Add(_miTopMost);

            ToolStripMenuItem osk = AddTop("Teclado virtual", null);
            AddSub(osk, "Abrir Teclado Virtual (OSK)", delegate { OpenOsk(); });
            _miOskKeys = new ToolStripMenuItem("Cliques do OSK viram teclas");
            _miOskKeys.Click += delegate
            {
                _oskKeys = !_oskKeys;
                SaveSettings();
                RefreshMenu();
                ShowToast(_oskKeys ? "Cliques do OSK viram teclas" : "Cliques do OSK serao gravados");
            };
            osk.DropDownItems.Add(_miOskKeys);
            osk.DropDownItems.Add(new ToolStripSeparator());
            AddSub(osk, "Testar tecla Esc  (Ctrl+Shift+Alt+E)", delegate { QueueEscTest(350); });

            ToolStripMenuItem upd = AddTop("Atualizações", null);
            AddSub(upd, "Verificar agora", delegate { CheckUpdates(false); });
            _miUpdateStartup = new ToolStripMenuItem("Verificar ao iniciar");
            _miUpdateStartup.Click += delegate
            {
                _updateCheck = !_updateCheck;
                SaveSettings();
                RefreshMenu();
            };
            upd.DropDownItems.Add(_miUpdateStartup);
            upd.DropDownItems.Add(new ToolStripSeparator());
            _miUpdateRepo = AddSub(upd, "Configurar repositório...", delegate { ConfigureUpdateRepo(); });
            AddSub(upd, "Abrir página de releases", delegate { OpenReleasesPage(); });

            AddTop("Licença...", delegate { ShowLicenseInfo(); });

            _ctx.Items.Add(new ToolStripSeparator());
            AddTop("Sobre / Ajuda", delegate { ShowAbout(); });
            AddTop("Sair", delegate { Close(); });
        }

        private void BuildHotkeyItems(ToolStripMenuItem parent, int target)
        {
            for (int i = 1; i <= 12; i++)
                AddHotkeyItem(parent, "F" + i, 0x6F + i, 0, target);
            AddHotkeyItem(parent, "Print Screen", 0x2C, 0, target);
            AddHotkeyItem(parent, "Ctrl+Shift+Alt+R", 0x52, 7, target);
            AddHotkeyItem(parent, "Ctrl+Shift+Alt+P", 0x50, 7, target);
        }

        private void AddHotkeyItem(ToolStripMenuItem parent, string text, int vk, int mods, int target)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text);
            it.Tag = new int[] { vk, mods };
            it.Click += delegate
            {
                SetHotkey(target, vk, mods);
            };
            if (target == 0) _recKeyItems.Add(it);
            else if (target == 1) _playKeyItems.Add(it);
            else _capKeyItems.Add(it);
            parent.DropDownItems.Add(it);
        }

        private void SetHotkey(int target, int vk, int mods)
        {
            int[] othersVk = new int[] { _recVk, _playVk, _capVk };
            int[] othersMods = new int[] { _recMods, _playMods, _capMods };
            for (int i = 0; i < othersVk.Length; i++)
            {
                if (i == target) continue;
                if (vk == othersVk[i] && mods == othersMods[i])
                {
                    MessageBox.Show(this, "Este atalho já está em uso por outra ação.", "Conflito de atalhos",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (target == 0) { _recVk = vk; _recMods = mods; }
            else if (target == 1) { _playVk = vk; _playMods = mods; }
            else { _capVk = vk; _capMods = mods; }
            SaveSettings();
            RefreshMenu();
            ShowToast("Atalho atualizado");
        }

        private void RefreshMenu()
        {
            _miRecAction.Text = "Gravar / Parar   (" + HotkeyName(_recVk, _recMods) + ")";
            _miPlayAction.Text = "Reproduzir / Pausar   (" + HotkeyName(_playVk, _playMods) + ")";

            for (int i = 0; i < _speedItems.Count; i++)
                _speedItems[i].Checked = Math.Abs((double)_speedItems[i].Tag - _speed) < 0.0005;

            for (int i = 0; i < _loopItems.Count; i++)
            {
                int v = (int)_loopItems[i].Tag;
                _loopItems[i].Checked = v < 0 ? _continuous : (!_continuous && _loops == v);
            }
            for (int i = 0; i < _sizeItems.Count; i++)
                _sizeItems[i].Checked = (int)_sizeItems[i].Tag == _imageSize;
            for (int i = 0; i < _fallbackItems.Count; i++)
                _fallbackItems[i].Checked = (int)_fallbackItems[i].Tag == _imageFallback;
            for (int i = 0; i < _recKeyItems.Count; i++)
            {
                int[] t = (int[])_recKeyItems[i].Tag;
                _recKeyItems[i].Checked = t[0] == _recVk && t[1] == _recMods;
            }
            for (int i = 0; i < _playKeyItems.Count; i++)
            {
                int[] t = (int[])_playKeyItems[i].Tag;
                _playKeyItems[i].Checked = t[0] == _playVk && t[1] == _playMods;
            }
            for (int i = 0; i < _capKeyItems.Count; i++)
            {
                int[] t = (int[])_capKeyItems[i].Tag;
                _capKeyItems[i].Checked = t[0] == _capVk && t[1] == _capMods;
            }

            _miImageMode.Checked = _imageMode;
            _miImageMode.Text = "Captura de imagem (" + HotkeyName(_capVk, _capMods) + ")";
            _miOskKeys.Checked = _oskKeys;
            _miLocal.Checked = _localFirst;
            _miTopMost.Checked = _topmost;
            _miCaptions.Checked = !_hideCaptions;
            if (_miUpdateStartup != null) _miUpdateStartup.Checked = _updateCheck;
            if (_miUpdateRepo != null)
            {
                _miUpdateRepo.Text = string.IsNullOrEmpty(_updateRepo)
                    ? "Configurar repositório..."
                    : "Repositório: " + _updateRepo;
            }
            _miRecAction.Enabled = true;
            _miPlayAction.Enabled = _rec.Steps.Count > 0 || _playing;
        }

        private static string HotkeyName(int vk, int mods)
        {
            string s = "";
            if ((mods & 1) != 0) s += "Ctrl+";
            if ((mods & 2) != 0) s += "Shift+";
            if ((mods & 4) != 0) s += "Alt+";
            if (vk >= 0x70 && vk <= 0x7B) return s + "F" + (vk - 0x6F);
            if (vk == 0x2C) return s + "Print Screen";
            if (vk == 0x13) return s + "Pause";
            if (vk == 0x91) return s + "Scroll Lock";
            return s + ((Keys)vk).ToString();
        }

        private static string FormatSpeed(double v)
        {
            return v.ToString("0.##", CultureInfo.CurrentCulture) + "x";
        }

        private void SpeedClick(object sender, EventArgs e)
        {
            ToolStripMenuItem it = sender as ToolStripMenuItem;
            if (it == null) return;
            _speed = (double)it.Tag;
            SaveSettings();
            RefreshStatus();
            Invalidate();
        }

        private void LoopClick(object sender, EventArgs e)
        {
            ToolStripMenuItem it = sender as ToolStripMenuItem;
            if (it == null) return;
            int v = (int)it.Tag;
            if (v < 0) _continuous = true;
            else { _continuous = false; _loops = v; }
            SaveSettings();
            RefreshMenu();
        }

        private void AskCustomSpeed()
        {
            decimal res;
            _dialogOpen = true;
            bool ok = NumberDialog.Ask(this, "Velocidade personalizada",
                "Multiplicador de reprodução (0,1 a 100):", 0.1m, 100m, (decimal)_speed, 2, 0.1m, out res);
            _dialogOpen = false;
            if (!ok) return;
            _speed = (double)res;
            _speedCustom = _speed;
            SaveSettings();
            RefreshStatus();
            Invalidate();
        }

        private void AskLoops()
        {
            decimal res;
            _dialogOpen = true;
            bool ok = NumberDialog.Ask(this, "Repetições",
                "Número de repetições (1 a 9999):", 1m, 9999m, (decimal)Math.Max(1, _loops), 0, 1m, out res);
            _dialogOpen = false;
            if (!ok) return;
            _continuous = false;
            _loops = (int)res;
            SaveSettings();
            RefreshMenu();
        }

        private void AskImageSettings()
        {
            _dialogOpen = true;
            bool ok = ImageDialog.Ask(this, ref _imageSize, ref _imageTol, ref _imageTimeout, ref _localFirst, ref _imageFallback);
            _dialogOpen = false;
            if (!ok) return;
            SaveSettings();
            RefreshMenu();
            ShowToast("Ajustes de imagem salvos");
        }

        private void AskPadding()
        {
            decimal res;
            _dialogOpen = true;
            bool ok = NumberDialog.Ask(this, "Espaçamento da barra",
                "Espaçamento interno (0 a 20):", 0m, 20m, _pad, 0, 1m, out res);
            _dialogOpen = false;
            if (!ok) return;
            _pad = (int)res;
            SaveSettings();
            UpdateBarSize();
            Invalidate();
        }

        private void PickBarImage()
        {
            _dialogOpen = true;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Imagens|*.bmp;*.png;*.jpg;*.jpeg;*.gif|Todos os arquivos|*.*";
                d.Title = "Escolha a imagem da barra";
                if (d.ShowDialog(this) != DialogResult.OK) { _dialogOpen = false; return; }
                try
                {
                    using (Bitmap test = new Bitmap(d.FileName)) { }
                    _toolbarImage = d.FileName;
                    LoadBarImage();
                    SaveSettings();
                    Invalidate();
                }
                catch
                {
                    MessageBox.Show(this, "Não foi possível abrir esta imagem.", "Taldo Macro",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            _dialogOpen = false;
        }

        private void LoadBarImage()
        {
            if (_barImage != null) { _barImage.Dispose(); _barImage = null; }
            if (!string.IsNullOrEmpty(_toolbarImage) && File.Exists(_toolbarImage))
            {
                try { _barImage = new Bitmap(_toolbarImage); }
                catch { _barImage = null; }
            }
        }

        private void ShowAbout()
        {
            string msg =
                "Taldo Macro " + UpdateChecker.CurrentVersionText + "\r\n\r\n" +
                "Gravar / parar:  " + HotkeyName(_recVk, _recMods) + "\r\n" +
                "Reproduzir / pausar / continuar:  " + HotkeyName(_playVk, _playMods) + "\r\n" +
                "Capturar imagem no cursor:  " + HotkeyName(_capVk, _capMods) + "\r\n" +
                "Parada de emergência:  Pause ou Scroll Lock\r\n\r\n" +
                "Atalhos extras: Ctrl+Shift+Alt+R / Ctrl+Shift+Alt+P\r\n\r\n" +
                "Detecção de imagem: posicione o mouse sobre o alvo e pressione\r\n" +
                HotkeyName(_capVk, _capMods) + ". Um clique por imagem é gravado ali. Se você também\r\n" +
                "clicar no local logo em seguida, esse clique é incorporado (não duplica).\r\n" +
                "Clique sem " + HotkeyName(_capVk, _capMods) + " = clique normal na posição gravada.\r\n\r\n" +
                "Recriado a partir do TinyTask 1.77, com melhorias:\r\n" +
                "velocidades 1,5x / 2,5x, captura de imagem e pausa.\r\n\r\n" +
                "Atualizações: menu Atualizações → Verificar agora.";

            LicenseInfo li = LicenseManager.Current;
            if (li != null)
            {
                msg += "\r\n\r\nLicença: " + li.Name + " (" + ShortId(li.Id) + ")\r\n" +
                       "Expira em " + li.ExpiresUtc.ToLocalTime().ToString("dd/MM/yyyy") +
                       " (" + li.DaysLeft + " dias)";
            }

            _dialogOpen = true;
            MessageBox.Show(this, msg, "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _dialogOpen = false;
        }

        private static string ShortId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "-";
            return id.Length <= 10 ? id : id.Substring(0, 8) + "…";
        }

        private void ShowLicenseInfo()
        {
            LicenseStatus status = LicenseManager.Load();
            _licenseTimer.Stop();
            _dialogOpen = true;
            using (LicenseForm form = new LicenseForm(status))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                    ShowToast("Licença ativada");
            }
            _dialogOpen = false;
            _licenseTimer.Start();
            RefreshStatus();
            Invalidate();
        }

        private void CheckLicenseRuntime()
        {
            LicenseInfo li = LicenseManager.Current;
            if (li == null) return;

            if (li.ExpiresUtc <= DateTime.UtcNow)
            {
                _licenseTimer.Stop();
                StopAll();
                LicenseStatus status = LicenseManager.Load();
                _dialogOpen = true;
                using (LicenseForm form = new LicenseForm(status))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        _licenseTimer.Start();
                        ShowToast("Licença renovada");
                    }
                    else
                    {
                        _dialogOpen = false;
                        Close();
                        return;
                    }
                }
                _dialogOpen = false;
                return;
            }

            if (li.Dev) return;

            string reason;
            if (Protection.IsTampered(out reason))
            {
                _licenseTimer.Stop();
                StopAll();
                LicenseManager.MarkTampered(reason);
                _dialogOpen = true;
                MessageBox.Show(this,
                    "Licença revogada por violação de integridade.\r\n\r\n" +
                    reason + "\r\n\r\nLicença: " + li.Id,
                    "Taldo Macro — Licença",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                _dialogOpen = false;
                Close();
            }
        }

        // =================================================================
        // GitHub update check
        // =================================================================
        private void MaybeAutoCheckUpdates()
        {
            if (_isCompiled || !_updateCheck) return;
            if (string.IsNullOrEmpty(_updateRepo)) return;

            long now = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
            if (_updateLast != 0 && now - _updateLast < 24 * 3600) return;
            DebugLog("auto update check repo=" + _updateRepo + " last=" + _updateLast);
            CheckUpdates(true);
        }

        private void CheckUpdates(bool silent)
        {
            if (_isCompiled) return;

            if (string.IsNullOrEmpty(_updateRepo))
            {
                if (!silent)
                {
                    ConfigureUpdateRepo();
                    if (!string.IsNullOrEmpty(_updateRepo)) CheckUpdates(false);
                }
                return;
            }

            if (_checkingUpdates)
            {
                if (!silent) ShowToast("Verificação já em andamento...");
                return;
            }

            _checkingUpdates = true;
            if (!silent) ShowToast("Verificando atualizações...");

            string repo = _updateRepo;
            DebugLog("update check silent=" + silent + " repo=" + repo);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                UpdateInfo info = UpdateChecker.Check(repo, 12000, out error);
                try
                {
                    BeginInvoke(new Action(delegate { OnUpdateChecked(info, error, silent); }));
                }
                catch { }
            });
        }

        private void OnUpdateChecked(UpdateInfo info, string error, bool silent)
        {
            if (IsDisposed) return;
            _checkingUpdates = false;
            DebugLog("update result tag=" + (info == null ? "null" : info.Tag) +
                     " newer=" + (info != null && UpdateChecker.IsNewer(info)) +
                     " err=" + (error == null ? "" : error));

            if (info != null)
            {
                _updateLast = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
                SaveSettings();

                if (UpdateChecker.IsNewer(info))
                {
                    if (silent)
                    {
                        ShowToast("Atualização " + info.Tag + " disponível — menu Atualizações");
                    }
                    else
                    {
                        _dialogOpen = true;
                        UpdateDialog.ShowUpdate(this, info, UpdateChecker.CurrentVersionText);
                        _dialogOpen = false;
                    }
                }
                else if (!silent)
                {
                    _dialogOpen = true;
                    MessageBox.Show(this,
                        "Você está na versão mais recente (" + UpdateChecker.CurrentVersionText + ").",
                        "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _dialogOpen = false;
                }
            }
            else if (!silent)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Não foi possível verificar atualizações.\r\n\r\n" + error,
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dialogOpen = false;
            }
        }

        private void ConfigureUpdateRepo()
        {
            string value;
            _dialogOpen = true;
            bool ok = TextPromptDialog.Ask(this, "Repositório de atualizações",
                "Usuário/repositório no GitHub (ex.: seuusuario/TaldoMacro).\r\n" +
                "Use um repositório público para a verificação funcionar:",
                _updateRepo, out value);
            _dialogOpen = false;
            if (!ok) return;

            value = (value ?? "").Trim();
            value = value.Replace("https://github.com/", "").Replace("http://github.com/", "");
            value = value.Trim('/');
            if (value.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                value = value.Substring(0, value.Length - 4).TrimEnd('/');

            if (value.Length == 0)
            {
                _updateRepo = "";
                SaveSettings();
                RefreshMenu();
                return;
            }

            string[] parts = value.Split('/');
            if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Use o formato usuario/repositorio.", "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dialogOpen = false;
                return;
            }

            _updateRepo = value;
            SaveSettings();
            RefreshMenu();
            ShowToast("Repositório: " + value);
        }

        private void OpenReleasesPage()
        {
            if (string.IsNullOrEmpty(_updateRepo))
            {
                ConfigureUpdateRepo();
                if (string.IsNullOrEmpty(_updateRepo)) return;
            }
            try
            {
                Process.Start("https://github.com/" + _updateRepo + "/releases");
            }
            catch (Exception ex)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Não foi possível abrir o navegador:\r\n" + ex.Message,
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _dialogOpen = false;
            }
        }

        // =================================================================
        // On-screen keyboard (osk.exe)
        // =================================================================
        private void OpenOsk()
        {
            try
            {
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System), "osk.exe");
                Process.Start(path);
                ShowToast("Teclado Virtual aberto");
            }
            catch (Exception ex)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Nao foi possivel abrir o Teclado Virtual:\r\n" + ex.Message,
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _dialogOpen = false;
            }
        }

        private void QueueEscTest(int delay)
        {
            _testKeyTimer.Interval = Math.Max(20, delay);
            _testKeyTimer.Start();
            ShowToast("Enviando Esc...");
        }

        /// <summary>Adds the key represented by the clicked OSK button, without the mouse click.</summary>
        private void AddOskKey(OskKey key)
        {
            int now = Math.Max(0, Environment.TickCount - _recStartTick);
            if (key.Shift) AddRawKeyStep(0x10, 0x2A, false, Math.Max(0, now - 1), true);
            if (key.Ctrl) AddRawKeyStep(0x11, 0x1D, false, Math.Max(0, now - 1), true);
            if (key.Alt) AddRawKeyStep(0x12, 0x38, false, Math.Max(0, now - 1), true);

            AddRawKeyStep(key.Vk, key.Scan, key.Extended, now, true);
            AddRawKeyStep(key.Vk, key.Scan, key.Extended, now + 50, false);

            if (key.Shift) AddRawKeyStep(0x10, 0x2A, false, now + 51, false);
            if (key.Ctrl) AddRawKeyStep(0x11, 0x1D, false, now + 51, false);
            if (key.Alt) AddRawKeyStep(0x12, 0x38, false, now + 51, false);
        }

        private void AddRawKeyStep(int vk, int scan, bool extended, int time, bool down)
        {
            Step s = new Step();
            s.Time = Math.Max(0, time);
            s.Type = down ? StepType.KeyDown : StepType.KeyUp;
            s.Data = vk;
            s.Flags = (scan & 0xFFFF) | (extended ? 0x10000 : 0);
            _rec.Steps.Add(s);
        }

        // =================================================================
        // Layout / painting
        // =================================================================
        private void UpdateBarSize()
        {
            int pad = Clamp(_pad, 0, 20);
            int w = pad * 2 + 26 * 3 + 4 * 3 + 22 + (_hideCaptions ? 8 : 182);
            ClientSize = new Size(w, 42);
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            int pad = Clamp(_pad, 0, 20);
            int icon = 26;
            int gap = 4;
            int y = (ClientSize.Height - icon) / 2;
            int x = pad;
            _rRec = new Rectangle(x, y, icon, icon); x += icon + gap;
            _rPlay = new Rectangle(x, y, icon, icon); x += icon + gap;
            _rStop = new Rectangle(x, y, icon, icon); x += icon + gap;
            _rMenu = new Rectangle(ClientSize.Width - pad - 22, (ClientSize.Height - 22) / 2, 22, 22);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath p = Rounded(new Rectangle(0, 0, Width, Height), 10))
            {
                Region old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
            ApplyLayout();
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle rc = new Rectangle(0, 0, Width, Height);
            if (_barImage != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_barImage, rc);
                using (SolidBrush ov = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                    g.FillRectangle(ov, rc);
            }
            else
            {
                using (LinearGradientBrush br = new LinearGradientBrush(rc,
                    Color.FromArgb(40, 40, 50), Color.FromArgb(17, 17, 23), 90f))
                {
                    g.FillRectangle(br, rc);
                }
            }

            using (Pen border = new Pen(Color.FromArgb(75, 255, 255, 255)))
            using (GraphicsPath p = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 10))
            {
                g.DrawPath(border, p);
            }

            DrawRecordIcon(g, _rRec);
            DrawPlayIcon(g, _rPlay);
            DrawStopIcon(g, _rStop);
            DrawMenuIcon(g, _rMenu);

            if (!_hideCaptions)
            {
                Rectangle textRect = Rectangle.FromLTRB(_rStop.Right + 9, 0, _rMenu.Left - 3, Height);
                using (StringFormat sf = new StringFormat())
                {
                    sf.LineAlignment = StringAlignment.Center;
                    sf.Alignment = StringAlignment.Near;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    using (SolidBrush b = new SolidBrush(_statusColor))
                        g.DrawString(_status, _font, b, textRect, sf);
                }
            }

            if (_playing && _rec.Steps.Count > 0)
            {
                int total = _rec.Steps.Count;
                int done = Math.Max(0, Math.Min(total, _playStep));
                float frac = total > 0 ? (float)done / total : 0f;
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(190, 90, 170, 255)))
                    g.FillRectangle(pb, 0, Height - 2, (int)(Width * frac), 2);
            }
        }

        private void DrawRecordIcon(Graphics g, Rectangle r)
        {
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;
            int rad = 8;
            Color c = Color.FromArgb(255, 88, 88);
            if (_hover == 0) c = Color.FromArgb(255, 125, 125);
            if (_recording && ((Environment.TickCount / 450) % 2 == 0))
            {
                using (Pen ring = new Pen(Color.FromArgb(120, 255, 90, 90), 2f))
                    g.DrawEllipse(ring, cx - rad - 4, cy - rad - 4, (rad + 4) * 2, (rad + 4) * 2);
            }
            using (SolidBrush b = new SolidBrush(c))
                g.FillEllipse(b, cx - rad, cy - rad, rad * 2, rad * 2);
        }

        private void DrawPlayIcon(Graphics g, Rectangle r)
        {
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;
            Color c = Color.FromArgb(125, 230, 145);
            if (_hover == 1) c = Color.FromArgb(160, 245, 175);
            using (SolidBrush b = new SolidBrush(c))
            {
                if (_playing && !_paused)
                {
                    g.FillRectangle(b, cx - 6, cy - 7, 4, 14);
                    g.FillRectangle(b, cx + 2, cy - 7, 4, 14);
                }
                else
                {
                    Point[] pts = new Point[] {
                        new Point(cx - 6, cy - 8),
                        new Point(cx + 8, cy),
                        new Point(cx - 6, cy + 8)
                    };
                    g.FillPolygon(b, pts);
                }
            }
            if (_paused)
            {
                using (Pen p = new Pen(Color.FromArgb(230, 210, 140, 60), 1.5f))
                    g.DrawRectangle(p, cx - 8, cy - 8, 16, 16);
            }
        }

        private void DrawStopIcon(Graphics g, Rectangle r)
        {
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;
            bool active = _recording || _playing;
            Color c = active ? Color.FromArgb(230, 230, 236) : Color.FromArgb(90, 90, 102);
            if (active && _hover == 2) c = Color.White;
            using (SolidBrush b = new SolidBrush(c))
                g.FillRectangle(b, cx - 6, cy - 6, 12, 12);
        }

        private void DrawMenuIcon(Graphics g, Rectangle r)
        {
            int cx = r.Left + r.Width / 2;
            int cy = r.Top + r.Height / 2;
            Color c = _hover == 3 ? Color.White : Color.FromArgb(165, 165, 180);
            using (Pen p = new Pen(c, 2f))
            {
                g.DrawLine(p, cx - 6, cy - 5, cx + 6, cy - 5);
                g.DrawLine(p, cx - 6, cy, cx + 6, cy);
                g.DrawLine(p, cx - 6, cy + 5, cx + 6, cy + 5);
            }
        }

        // =================================================================
        // Mouse / window interaction
        // =================================================================
        private int HitTest(Point p)
        {
            if (_rRec.Contains(p)) return 0;
            if (_rPlay.Contains(p)) return 1;
            if (_rStop.Contains(p)) return 2;
            if (_rMenu.Contains(p)) return 3;
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                RefreshMenu();
                _ctx.Show(Cursor.Position);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            int h = HitTest(e.Location);
            if (h == 0) { ToggleRecord(); return; }
            if (h == 1) { TogglePlayPause(); return; }
            if (h == 2) { StopAll(); return; }
            if (h == 3) { RefreshMenu(); _ctx.Show(Cursor.Position); return; }
            _dragging = true;
            Point p = Cursor.Position;
            _dragOffset = new Point(p.X - Location.X, p.Y - Location.Y);
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                Point p = Cursor.Position;
                Location = ClampLocation(new Point(p.X - _dragOffset.X, p.Y - _dragOffset.Y));
                return;
            }
            int h = HitTest(e.Location);
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                _winX = Location.X;
                _winY = Location.Y;
                SaveSettings();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        private static Point ClampLocation(Point p)
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            p.X = Math.Max(vs.Left + 2, Math.Min(p.X, vs.Right - 80));
            p.Y = Math.Max(vs.Top + 2, Math.Min(p.Y, vs.Bottom - 40));
            return p;
        }

        private void ShowToast(string text)
        {
            _toastText = text;
            _toastUntil = Environment.TickCount + 2200;
            RefreshStatus();
            Invalidate();
        }

        private void DebugLog(string msg)
        {
            if (!_debug) return;
            try
            {
                File.AppendAllText(_debugPath,
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        // =================================================================
        // Status
        // =================================================================
        private void RefreshStatus()
        {
            if (_toastUntil != 0 && Environment.TickCount < _toastUntil)
            {
                _status = _toastText;
                _statusColor = Color.FromArgb(140, 220, 255);
                return;
            }
            _toastUntil = 0;

            if (_recording)
            {
                int sec = Math.Max(0, (Environment.TickCount - _recStartTick) / 1000);
                _status = string.Format(CultureInfo.InvariantCulture, "REC {0:00}:{1:00} · {2} ev",
                    sec / 60, sec % 60, _rec.Steps.Count);
                _statusColor = Color.FromArgb(255, 110, 110);
            }
            else if (_playing)
            {
                if (_paused)
                {
                    _status = string.Format(CultureInfo.InvariantCulture, "PAUSADO · {0}/{1} · {2}",
                        _playStep, _rec.Steps.Count, FormatSpeed(_speed));
                    _statusColor = Color.FromArgb(240, 200, 110);
                }
                else if (_waitingImage)
                {
                    int sec = Math.Max(0, (Environment.TickCount - _waitStart) / 1000);
                    _status = string.Format(CultureInfo.InvariantCulture,
                        "AGUARDANDO IMAGEM {0:00}:{1:00} · {2}/{3}",
                        sec / 60, sec % 60,
                        Math.Min(_playStep + 1, _rec.Steps.Count), _rec.Steps.Count);
                    _statusColor = Color.FromArgb(240, 185, 95);
                }
                else
                {
                    _status = string.Format(CultureInfo.InvariantCulture, "PLAY {0}/{1} · {2} · {3}",
                        Math.Min(_playStep + 1, _rec.Steps.Count), _rec.Steps.Count,
                        FormatSpeed(_speed), _continuous ? "∞" : (_playLoop + "/" + _loops));
                    _statusColor = Color.FromArgb(135, 230, 155);
                }
            }
            else
            {
                if (_rec.Steps.Count > 0)
                {
                    _status = string.Format(CultureInfo.InvariantCulture, "Pronto · {0} ev · {1}",
                        _rec.Steps.Count, FormatSpeed(_speed));
                }
                else
                {
                    _status = "Pronto — " + HotkeyName(_recVk, _recMods) + " grava · " +
                              HotkeyName(_playVk, _playMods) + " reproduz";
                }
                _statusColor = Color.FromArgb(200, 200, 214);
            }
        }

        // =================================================================
        // Recording
        // =================================================================
        private void ToggleRecord()
        {
            if (_dialogOpen) return;
            if (_recording) { StopRecording(); return; }
            if (_playing) StopAll();
            StartRecording();
        }

        private void StartRecording()
        {
            _rec = new Recording();
            _recStartTick = Environment.TickCount;
            _hasLastMove = false;
            ClearClickSuppression();
            _oskSuppressUp = false;
            _testHotkeyHeld = false;
            _recording = true;
            _paused = false;
            _stopFlag = false;
            _toastUntil = 0;
            DebugLog("record START");
            RefreshStatus();
            Invalidate();
            ShowToast("GRAVANDO — " + HotkeyName(_recVk, _recMods) + " para parar");
        }

        private void StopRecording()
        {
            if (!_recording) return;
            _recording = false;
            _rec.CreatedTicks = DateTime.Now.Ticks;
            DebugLog("record STOP steps=" + _rec.Steps.Count + " suppressUntil=" + _suppressUntil);
            ClearClickSuppression();
            _oskSuppressUp = false;
            _testHotkeyHeld = false;
            RefreshStatus();
            Invalidate();
            ShowToast(_rec.Steps.Count > 0
                ? "Gravação: " + _rec.Steps.Count + " eventos"
                : "Nada gravado");
        }

        private void AddStep(byte type, int x, int y, int data, int flags)
        {
            Step s = new Step();
            s.Time = Math.Max(0, Environment.TickCount - _recStartTick);
            s.Type = type;
            s.X = x;
            s.Y = y;
            s.Data = data;
            s.Flags = flags;
            _rec.Steps.Add(s);
        }

        private void AddClickStep(int button, Point pt)
        {
            // A physical click right after F9 belongs to the captured image click:
            // fold it (down+up) instead of recording a duplicate.
            if (button == 0 && _suppressUntil != 0)
            {
                if (Environment.TickCount <= _suppressUntil)
                {
                    int dx = pt.X - _suppressX;
                    int dy = pt.Y - _suppressY;
                    if (dx * dx + dy * dy <= 120 * 120)
                    {
                        _suppressClickUp = true;
                        _suppressUntil = 0;
                        DebugLog("physical click folded into F9 at=" + pt.X + "," + pt.Y);
                        return;
                    }
                }
                _suppressUntil = 0;
            }

            Step s = new Step();
            s.Time = Math.Max(0, Environment.TickCount - _recStartTick);
            s.Type = StepType.Down;
            s.X = pt.X;
            s.Y = pt.Y;
            s.Data = button;
            _rec.Steps.Add(s);
            DebugLog("click btn=" + button + " at=" + pt.X + "," + pt.Y);
        }

        /// <summary>F9 during recording: snapshot the cursor area and add an image click there.</summary>
        private void CaptureImageClick()
        {
            Native.POINT pt;
            Native.GetCursorPos(out pt);
            byte[] png;
            int ox, oy;
            int size = NormalizeSize(_imageSize);
            string err;
            bool ok = CaptureTemplate(pt.X, pt.Y, size, out png, out ox, out oy, out err);
            if (!ok)
            {
                // One quick retry helps when the desktop is repainting.
                System.Threading.Thread.Sleep(40);
                ok = CaptureTemplate(pt.X, pt.Y, size, out png, out ox, out oy, out err);
            }
            if (!ok)
            {
                ShowToast("Falha ao capturar a imagem");
                DebugLog("F9 capture FAILED at=" + pt.X + "," + pt.Y + " err=" + err);
                return;
            }

            int now = Math.Max(0, Environment.TickCount - _recStartTick);
            Step down = new Step();
            down.Time = now;
            down.Type = StepType.Down;
            down.X = pt.X;
            down.Y = pt.Y;
            down.Data = 0;
            down.Image = png;
            down.ImgOffX = ox;
            down.ImgOffY = oy;
            _rec.Steps.Add(down);

            Step up = new Step();
            up.Time = now + 60;
            up.Type = StepType.Up;
            up.X = pt.X;
            up.Y = pt.Y;
            up.Data = 0;
            _rec.Steps.Add(up);

            // If the user also clicks the same spot right away, do not record it twice.
            _suppressX = pt.X;
            _suppressY = pt.Y;
            _suppressUntil = Environment.TickCount + 1200;
            _suppressClickUp = false;

            ShowToast("Imagem capturada (" + Math.Min(size, SystemInformation.VirtualScreen.Width) +
                      " px) — clique por imagem");
            DebugLog("F9 image click at=" + pt.X + "," + pt.Y + " size=" + size +
                     " off=" + ox + "," + oy + " png=" + png.Length);
        }

        private void ClearClickSuppression()
        {
            _suppressUntil = 0;
            _suppressClickUp = false;
        }

        private static bool CaptureTemplate(int cx, int cy, int size, out byte[] png, out int offX, out int offY, out string error)
        {
            png = null;
            offX = size / 2;
            offY = size / 2;
            error = null;
            try
            {
                Rectangle vs = SystemInformation.VirtualScreen;
                int w = Math.Min(size, vs.Width);
                int h = Math.Min(size, vs.Height);
                int left = cx - w / 2;
                int top = cy - h / 2;
                left = Math.Max(vs.Left, Math.Min(left, vs.Right - w));
                top = Math.Max(vs.Top, Math.Min(top, vs.Bottom - h));
                offX = cx - left;
                offY = cy - top;
                using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        try
                        {
                            // SourceCopy captures the composed desktop (cursor is not included).
                            g.CopyFromScreen(left, top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                        }
                        catch (Exception ex1)
                        {
                            try
                            {
                                g.CopyFromScreen(left, top, 0, 0, new Size(w, h),
                                    CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt);
                            }
                            catch (Exception ex2)
                            {
                                error = "copy: " + ex1.GetType().Name + " / " + ex2.GetType().Name;
                                return false;
                            }
                        }
                    }
                    using (MemoryStream ms = new MemoryStream())
                    {
                        bmp.Save(ms, ImageFormat.Png);
                        png = ms.ToArray();
                    }
                }
                return png != null && png.Length > 0;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                png = null;
                return false;
            }
        }

        // =================================================================
        // Playback
        // =================================================================
        private void TogglePlayPause()
        {
            if (_dialogOpen || _recording) return;
            if (_playing)
            {
                if (_paused) { _paused = false; _resume.Set(); }
                else { _paused = true; _resume.Reset(); }
                RefreshStatus();
                Invalidate();
                return;
            }
            StartPlayback();
        }

        private void StartPlayback()
        {
            if (_playing) return;
            if (_rec.Steps.Count == 0)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Nada gravado.\r\nUse " + HotkeyName(_recVk, _recMods) + " para gravar.",
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _dialogOpen = false;
                return;
            }
            _stopFlag = false;
            _paused = false;
            _playing = true;
            _playStep = 0;
            _playLoop = 0;
            _playStartTick = Environment.TickCount;
            _skipUp = false;
            _waitingImage = false;
            _resume.Set();
            DebugLog("play START steps=" + _rec.Steps.Count + " speed=" + _speed +
                     " loops=" + (_continuous ? -1 : _loops));
            _playThread = new Thread(new ThreadStart(PlayLoop));
            _playThread.IsBackground = true;
            _playThread.Start();
            RefreshStatus();
            Invalidate();
        }

        private void StopPlaybackInternal()
        {
            _stopFlag = true;
            _resume.Set();
        }

        private void StopAll()
        {
            if (_recording) StopRecording();
            if (_playing) StopPlaybackInternal();
            _paused = false;
            _waitingImage = false;
            _resume.Set();
            RefreshStatus();
            Invalidate();
        }

        private void WaitIfPaused()
        {
            while (_paused && !_stopFlag) _resume.WaitOne(50);
        }

        private void SleepInterruptible(int ms)
        {
            int end = Environment.TickCount + ms;
            while (!_stopFlag)
            {
                int remaining = end - Environment.TickCount;
                if (remaining <= 0) return;
                if (_paused)
                {
                    WaitIfPaused();
                    end = Environment.TickCount + remaining;
                    continue;
                }
                Thread.Sleep(Math.Min(remaining, 10));
            }
        }

        private void PlayLoop()
        {
            int lastUi = 0;
            Recording rec = _rec; // keep the loaded recording stable while playing
            try
            {
                int loops = _continuous ? -1 : Math.Max(1, _loops);
                int done = 0;
                while (!_stopFlag && (loops < 0 || done < loops))
                {
                    int prev = 0;
                    for (int i = 0; i < rec.Steps.Count; i++)
                    {
                        if (_stopFlag) break;
                        WaitIfPaused();
                        if (_stopFlag) break;

                        Step s = rec.Steps[i];
                        int wait = (int)Math.Round((s.Time - prev) / Math.Max(0.05, _speed));
                        prev = s.Time;
                        if (wait > 0) SleepInterruptible(wait);
                        if (_stopFlag) break;

                        _playStep = i;
                        ExecuteStep(s);

                        int now = Environment.TickCount;
                        if (now - lastUi > 70)
                        {
                            lastUi = now;
                            UpdateUiAsync();
                        }
                    }
                    done++;
                    _playLoop = done;
                    UpdateUiAsync();
                    if (!_stopFlag && (loops < 0 || done < loops)) SleepInterruptible(30);
                }
            }
            catch (Exception ex)
            {
                ShowErrorAsync(ex);
            }
            finally
            {
                _playing = false;
                _paused = false;
                _waitingImage = false;
                _resume.Set();
                DebugLog("play END");
                UpdateUiAsync();
            }
        }

        private void ExecuteStep(Step s)
        {
            switch (s.Type)
            {
                case StepType.Move:
                    Native.MoveTo(s.X, s.Y);
                    break;

                case StepType.Down:
                    if (s.Image != null)
                    {
                        Point? hit = LocateImage(s);
                        if (hit.HasValue)
                        {
                            Native.MoveTo(hit.Value.X, hit.Value.Y);
                            Thread.Sleep(8);
                            Native.MouseButton(s.Data, true);
                            _skipUp = false;
                            DebugLog("click IMAGE at=" + hit.Value.X + "," + hit.Value.Y);
                        }
                        else if (_stopFlag)
                        {
                            DebugLog("image wait aborted");
                        }
                        else if (_imageFallback == 1)
                        {
                            _skipUp = true;
                            DebugLog("click image NOT FOUND -> skip");
                        }
                        else if (_imageFallback == 2)
                        {
                            StopPlaybackInternal();
                            DebugLog("click image NOT FOUND -> stop");
                        }
                    }
                    else
                    {
                        Native.MoveTo(s.X, s.Y);
                        Thread.Sleep(4);
                        Native.MouseButton(s.Data, true);
                    }
                    break;

                case StepType.Up:
                    if (_skipUp) { _skipUp = false; break; }
                    Native.MouseButton(s.Data, false);
                    break;

                case StepType.Wheel:
                    Native.MoveTo(s.X, s.Y);
                    Native.Wheel(s.Data);
                    break;

                case StepType.KeyDown:
                    Native.KeyEvent(s.Data, s.Flags & 0xFFFF, (s.Flags & 0x10000) != 0, false);
                    break;

                case StepType.KeyUp:
                    Native.KeyEvent(s.Data, s.Flags & 0xFFFF, (s.Flags & 0x10000) != 0, true);
                    break;
            }
        }

        // =================================================================
        // Image detection
        // =================================================================
        private Point? LocateImage(Step s)
        {
            Bitmap tpl = null;
            try
            {
                using (MemoryStream ms = new MemoryStream(s.Image))
                {
                    tpl = new Bitmap(ms);
                }
            }
            catch { return null; }

            try
            {
                double threshold = _imageTol / 100.0;
                bool waitForever = _imageFallback == 0;
                DateTime deadline = DateTime.Now.AddSeconds(Math.Max(0, _imageTimeout));
                int attempt = 0;
                double lastScore = 0;

                while (!_stopFlag)
                {
                    WaitIfPaused();
                    if (_stopFlag) break;

                    attempt++;
                    Point? found = SearchOnce(tpl, s.X, s.Y, threshold, out lastScore);
                    if (found.HasValue)
                    {
                        _waitingImage = false;
                        Point click = new Point(found.Value.X + s.ImgOffX, found.Value.Y + s.ImgOffY);
                        DebugLog("image found at=" + found.Value.X + "," + found.Value.Y +
                                 " click=" + click.X + "," + click.Y + " attempt=" + attempt +
                                 " score=" + lastScore.ToString("0.000"));
                        return click;
                    }

                    if (!waitForever && (_imageTimeout <= 0 || DateTime.Now >= deadline)) break;

                    if (waitForever)
                    {
                        if (!_waitingImage)
                        {
                            _waitingImage = true;
                            _waitStart = Environment.TickCount;
                        }
                        if (attempt % 10 == 0)
                            DebugLog("waiting image attempt=" + attempt +
                                     " score=" + lastScore.ToString("0.000"));
                    }

                    SleepInterruptible(waitForever ? 400 : 180);
                }

                _waitingImage = false;
                DebugLog("image NOT FOUND after " + attempt + " attempt(s) recorded=" + s.X + "," + s.Y +
                         " score=" + lastScore.ToString("0.000") + " mode=" + _imageFallback);
                return null;
            }
            finally
            {
                tpl.Dispose();
            }
        }

        private Point? SearchOnce(Bitmap tpl, int recordedX, int recordedY, double threshold, out double bestScore)
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            bestScore = 0;

            if (_localFirst)
            {
                int radius = 400;
                int left = Math.Max(vs.Left, recordedX - radius);
                int top = Math.Max(vs.Top, recordedY - radius);
                int right = Math.Min(vs.Right, recordedX + radius);
                int bottom = Math.Min(vs.Bottom, recordedY + radius);
                Rectangle area = Rectangle.FromLTRB(left, top, right, bottom);
                if (area.Width >= tpl.Width && area.Height >= tpl.Height)
                {
                    using (Bitmap shot = CaptureArea(area))
                    {
                        if (shot != null)
                        {
                            double score;
                            Point? p = ImageMatch.Find(shot, tpl, threshold, out score);
                            bestScore = score;
                            if (p.HasValue)
                            {
                                DebugLog("search local hit=" + (area.X + p.Value.X) + "," + (area.Y + p.Value.Y) +
                                         " score=" + score.ToString("0.000") + " area=" + area);
                                return new Point(area.X + p.Value.X, area.Y + p.Value.Y);
                            }
                        }
                    }
                }
            }

            using (Bitmap full = CaptureArea(vs))
            {
                if (full == null) return null;
                double score;
                Point? p = ImageMatch.Find(full, tpl, threshold, out score);
                bestScore = score;
                if (p.HasValue)
                {
                    DebugLog("search full hit=" + (vs.X + p.Value.X) + "," + (vs.Y + p.Value.Y) +
                             " score=" + score.ToString("0.000"));
                    return new Point(vs.X + p.Value.X, vs.Y + p.Value.Y);
                }
            }
            return null;
        }

        private static Bitmap CaptureArea(Rectangle area)
        {
            if (area.Width <= 0 || area.Height <= 0) return null;
            Bitmap bmp = null;
            try
            {
                bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    try
                    {
                        g.CopyFromScreen(area.X, area.Y, 0, 0, area.Size, CopyPixelOperation.SourceCopy);
                    }
                    catch
                    {
                        g.CopyFromScreen(area.X, area.Y, 0, 0, area.Size,
                            CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt);
                    }
                }
                return bmp;
            }
            catch
            {
                if (bmp != null) bmp.Dispose();
                return null;
            }
        }

        // =================================================================
        // Files
        // =================================================================
        private void ClearRecording()
        {
            if (_playing) StopAll();
            if (_rec.Steps.Count == 0) return;
            _dialogOpen = true;
            DialogResult r = MessageBox.Show(this, "Descartar a gravação atual?", "Taldo Macro",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            _dialogOpen = false;
            if (r != DialogResult.Yes) return;
            _rec = new Recording();
            _currentFile = "";
            RefreshStatus();
            Invalidate();
        }

        private void SaveRecording(bool saveAs)
        {
            if (_rec.Steps.Count == 0)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Nada gravado para salvar.", "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _dialogOpen = false;
                return;
            }
            string path = _currentFile;
            if (saveAs || string.IsNullOrEmpty(path))
            {
                _dialogOpen = true;
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.Filter = "Gravação Taldo Macro (*.mtrec)|*.mtrec|Todos os arquivos (*.*)|*.*";
                    d.DefaultExt = "mtrec";
                    d.FileName = "gravacao.mtrec";
                    if (d.ShowDialog(this) != DialogResult.OK) { _dialogOpen = false; return; }
                    path = d.FileName;
                }
                _dialogOpen = false;
            }
            try
            {
                File.WriteAllBytes(path, _rec.Serialize());
                _currentFile = path;
                ShowToast("Salvo: " + Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Falha ao salvar:\r\n" + ex.Message, "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                _dialogOpen = false;
            }
        }

        private void OpenRecording()
        {
            _dialogOpen = true;
            string path;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Gravação Taldo Macro (*.mtrec)|*.mtrec|Executável compilado (*.exe)|*.exe|Todos os arquivos (*.*)|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) { _dialogOpen = false; return; }
                path = d.FileName;
            }
            _dialogOpen = false;

            try
            {
                if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    Payload p = Payload.TryReadFile(path);
                    if (p == null) throw new InvalidDataException("Este executável não contém uma gravação Taldo Macro.");
                    _rec = p.Rec;
                    _speed = p.Speed;
                    _continuous = p.Loops < 0;
                    _loops = p.Loops < 0 ? 1 : Math.Max(1, p.Loops);
                    _currentFile = "";
                }
                else
                {
                    byte[] data = File.ReadAllBytes(path);
                    _rec = Recording.Deserialize(data);
                    _currentFile = path;
                }
                if (_playing) StopAll();
                RefreshStatus();
                Invalidate();
                ShowToast("Carregado: " + Path.GetFileName(path) + " (" + _rec.Steps.Count + " ev)");
            }
            catch (Exception ex)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Este arquivo não parece ser uma gravação válida.\r\n\r\n" + ex.Message,
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dialogOpen = false;
            }
        }

        private void ExportExe()
        {
            if (_rec.Steps.Count == 0)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Nada gravado para compilar.", "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                _dialogOpen = false;
                return;
            }
            string path = null;
            _dialogOpen = true;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Executável (*.exe)|*.exe";
                d.DefaultExt = "exe";
                d.FileName = "macro.exe";
                if (d.ShowDialog(this) == DialogResult.OK) path = d.FileName;
            }
            _dialogOpen = false;
            if (path == null) return;

            try
            {
                if (string.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Escolha outro nome; o executável atual está em uso.");

                Payload p = new Payload();
                p.Rec = _rec;
                p.Speed = _speed;
                p.Loops = _continuous ? -1 : Math.Max(1, _loops);
                Payload.Append(Application.ExecutablePath, path, p);

                _dialogOpen = true;
                MessageBox.Show(this,
                    "Compilado com sucesso!\r\n\r\n" +
                    "Eventos: " + _rec.Steps.Count + "\r\n" +
                    "Velocidade: " + FormatSpeed(_speed) + "\r\n" +
                    "Repetições: " + (_continuous ? "contínuo" : _loops.ToString(CultureInfo.InvariantCulture)),
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _dialogOpen = false;
            }
            catch (Exception ex)
            {
                _dialogOpen = true;
                MessageBox.Show(this, "Falha ao compilar:\r\n" + ex.Message, "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                _dialogOpen = false;
            }
        }

        // =================================================================
        // Hooks
        // =================================================================
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            InstallHooks();
            TryAutostartPayload();
            MaybeAutoCheckUpdates();
        }

        private void InstallHooks()
        {
            if (_hooksInstalled) return;
            _keyProc = KeyHook;
            _mouseProc = MouseHook;
            _keyHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _keyProc, Native.GetModuleHandle(null), 0);
            _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, Native.GetModuleHandle(null), 0);
            _hooksInstalled = _keyHook != IntPtr.Zero && _mouseHook != IntPtr.Zero;
            if (!_hooksInstalled)
            {
                _dialogOpen = true;
                MessageBox.Show(this,
                    "Não foi possível instalar os atalhos globais.\r\n" +
                    "A gravação/reprodução por atalho pode não funcionar.",
                    "Taldo Macro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dialogOpen = false;
            }
        }

        private void Unhook()
        {
            if (_keyHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_keyHook); _keyHook = IntPtr.Zero; }
            if (_mouseHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
            _hooksInstalled = false;
        }

        private IntPtr KeyHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool down = msg == 0x100 || msg == 0x104;
                bool up = msg == 0x101 || msg == 0x105;
                if (down || up)
                {
                    Native.KBDLLHOOKSTRUCT k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    bool injected = (k.flags & 0x10) != 0;
                    if (!injected || _allowInjectedKeys)
                    {
                        if (HandleHotkey((int)k.vkCode, down)) return (IntPtr)1;
                        if (_recording && !_playing) RecordKey(k, down);
                    }
                }
            }
            return Native.CallNextHookEx(_keyHook, nCode, wParam, lParam);
        }

        private bool HandleHotkey(int vk, bool down)
        {
            bool ctrl = (Native.GetAsyncKeyState(0x11) & 0x8000) != 0;
            bool shift = (Native.GetAsyncKeyState(0x10) & 0x8000) != 0;
            bool alt = (Native.GetAsyncKeyState(0x12) & 0x8000) != 0;
            int mods = (ctrl ? 1 : 0) | (shift ? 2 : 0) | (alt ? 4 : 0);

            if (vk == _recVk && mods == _recMods)
            {
                if (down)
                {
                    if (!_hotRecHeld) { _hotRecHeld = true; ToggleRecord(); }
                }
                else _hotRecHeld = false;
                return true;
            }
            if (vk == _playVk && mods == _playMods)
            {
                if (down)
                {
                    if (!_hotPlayHeld) { _hotPlayHeld = true; TogglePlayPause(); }
                }
                else _hotPlayHeld = false;
                return true;
            }
            if (vk == _capVk && mods == _capMods)
            {
                if (!_recording) return false; // outside recording F9 belongs to the app
                if (down)
                {
                    if (!_hotCapHeld)
                    {
                        _hotCapHeld = true;
                        if (_imageMode) CaptureImageClick();
                        else ShowToast("Captura de imagem desativada");
                    }
                }
                else _hotCapHeld = false;
                return true;
            }

            // Secondary fixed hotkeys, like the original TinyTask defaults.
            if (down && ctrl && shift && alt)
            {
                if (vk == 0x52) { ToggleRecord(); return true; }
                if (vk == 0x50) { TogglePlayPause(); return true; }
            }

            // Test Esc in the focused target: Ctrl+Shift+Alt+E.
            if (down && ctrl && shift && alt && vk == 0x45)
            {
                if (!_testHotkeyHeld)
                {
                    _testHotkeyHeld = true;
                    QueueEscTest(50);
                }
                return true;
            }
            if (!down && vk == 0x45 && _testHotkeyHeld)
            {
                _testHotkeyHeld = false;
                return true;
            }

            // Emergency stop: Pause / Scroll Lock.
            if (vk == 0x13 || vk == 0x91)
            {
                if (_playing || _recording || _emergencyHeld)
                {
                    if (down)
                    {
                        _emergencyHeld = true;
                        StopAll();
                    }
                    else _emergencyHeld = false;
                    return true;
                }
            }
            return false;
        }

        private void RecordKey(Native.KBDLLHOOKSTRUCT k, bool down)
        {
            if (_dialogOpen || IsOwnForeground()) return;

            int vk = (int)(k.vkCode & 0xFF);
            // F1-F12 are reserved for the app hotkeys/recording; never record them.
            if (vk >= 0x70 && vk <= 0x7B)
            {
                DebugLog("F-key ignored vk=0x" + vk.ToString("X2"));
                return;
            }

            int scan = (int)k.scanCode;
            bool extended = (k.flags & 0x01) != 0;
            int flags = (scan & 0xFFFF) | (extended ? 0x10000 : 0);
            AddStep(down ? StepType.KeyDown : StepType.KeyUp, 0, 0, vk, flags);
        }

        private bool IsOwnForeground()
        {
            uint pid;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            return pid == _ownPid;
        }

        private IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                Native.MSLLHOOKSTRUCT m = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                bool injected = (m.flags & 0x01) != 0;
                if ((!injected || _allowInjectedMouse) && _recording && !_playing)
                {
                    RecordMouse(wParam.ToInt32(), m);
                }
            }
            return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void RecordMouse(int msg, Native.MSLLHOOKSTRUCT m)
        {
            Point pt = new Point(m.pt.X, m.pt.Y);
            if (Bounds.Contains(pt)) return; // ignore our own toolbar

            if (_oskKeys && OskHelper.IsPointInOsk(pt))
            {
                if (msg == 0x201)
                {
                    OskKey oskKey;
                    bool mapped = OskHelper.TryMapClick(pt, out oskKey);
                    if (mapped)
                    {
                        AddOskKey(oskKey);
                        ShowToast("OSK: " + oskKey.Label + " -> tecla");
                        DebugLog("OSK key label=" + oskKey.Label +
                                 " vk=0x" + oskKey.Vk.ToString("X2") +
                                 " scan=0x" + oskKey.Scan.ToString("X2") +
                                 " ext=" + oskKey.Extended);
                    }
                    else
                    {
                        string label = (oskKey != null && oskKey.Label != null) ? oskKey.Label : "tecla nao reconhecida";
                        ShowToast("OSK: " + label);
                        DebugLog("OSK unmapped " + label);
                    }
                    _oskSuppressUp = true;
                    return;
                }
                if (msg == 0x202)
                {
                    _oskSuppressUp = false;
                    return;
                }
                return; // ignore moves/wheel/other buttons over the OSK
            }

            if (_oskSuppressUp && msg == 0x202)
            {
                _oskSuppressUp = false;
                return;
            }

            switch (msg)
            {
                case 0x200: // move
                    int now = Environment.TickCount;
                    if (_hasLastMove)
                    {
                        int dt = now - _lastMoveTick;
                        int dx = Math.Abs(pt.X - _lastMovePt.X);
                        int dy = Math.Abs(pt.Y - _lastMovePt.Y);
                        if (dt >= 0 && dt < 14 && dx < 4 && dy < 4) return;
                    }
                    _hasLastMove = true;
                    _lastMoveTick = now;
                    _lastMovePt = pt;
                    AddStep(StepType.Move, pt.X, pt.Y, 0, 0);
                    break;

                case 0x201: AddClickStep(0, pt); break;
                case 0x202:
                    if (_suppressClickUp)
                    {
                        _suppressClickUp = false;
                        DebugLog("physical up folded into F9 at=" + pt.X + "," + pt.Y);
                    }
                    else
                    {
                        AddStep(StepType.Up, pt.X, pt.Y, 0, 0);
                    }
                    break;
                case 0x204: AddClickStep(1, pt); break;
                case 0x205: AddStep(StepType.Up, pt.X, pt.Y, 1, 0); break;
                case 0x207: AddClickStep(2, pt); break;
                case 0x208: AddStep(StepType.Up, pt.X, pt.Y, 2, 0); break;
                case 0x20A:
                    int delta = (short)((m.mouseData >> 16) & 0xFFFF);
                    AddStep(StepType.Wheel, pt.X, pt.Y, delta, 0);
                    break;
                case 0x20B:
                    int xb = (int)((m.mouseData >> 16) & 0xFFFF);
                    AddClickStep(xb == 1 ? 3 : 4, pt);
                    break;
                case 0x20C:
                    int xb2 = (int)((m.mouseData >> 16) & 0xFFFF);
                    AddStep(StepType.Up, pt.X, pt.Y, xb2 == 1 ? 3 : 4, 0);
                    break;
            }
        }

        private void UpdateUiAsync()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    RefreshStatus();
                    Invalidate();
                }));
            }
            catch { }
        }

        private void ShowErrorAsync(Exception ex)
        {
            try
            {
                BeginInvoke(new Action(delegate
                {
                    _dialogOpen = true;
                    MessageBox.Show(this, "Erro na reprodução:\r\n" + ex.Message, "Taldo Macro",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    _dialogOpen = false;
                }));
            }
            catch { }
        }

        // =================================================================
        // Autostart of a compiled recording
        // =================================================================
        private void TryAutostartPayload()
        {
            Payload p = null;
            try { p = Payload.TryReadFile(Application.ExecutablePath); }
            catch { p = null; }
            if (p == null) return;

            _isCompiled = true;
            _rec = p.Rec;
            _speed = p.Speed;
            _continuous = p.Loops < 0;
            _loops = p.Loops < 0 ? 1 : Math.Max(1, p.Loops);
            _currentFile = "";
            RefreshStatus();
            Invalidate();

            _autoTimer.Interval = 700;
            _autoTimer.Tick += delegate
            {
                _autoTimer.Stop();
                StartPlayback();
            };
            _autoTimer.Start();
        }

        // =================================================================
        // Lifecycle
        // =================================================================
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _stopFlag = true;
            _resume.Set();
            _uiTimer.Stop();
            _autoTimer.Stop();
            _licenseTimer.Stop();
            _testKeyTimer.Stop();
            if (_playThread != null && _playThread.IsAlive)
            {
                try { _playThread.Join(800); } catch { }
            }
            _winX = Location.X;
            _winY = Location.Y;
            SaveSettings();
            Unhook();
            if (_barImage != null) { _barImage.Dispose(); _barImage = null; }
            if (_font != null) { _font.Dispose(); _font = null; }
            base.OnFormClosing(e);
        }
    }
}
