using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Management;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PredatorColdEcoApp
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool startMinimized = false;
            foreach (string a in args)
            {
                if (a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
                    a.Equals("-m", StringComparison.OrdinalIgnoreCase))
                    startMinimized = true;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "ChillControl_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("ChillControl is already running in the system tray.", "ChillControl", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startMinimized));
            }
        }
    }

    public class MainForm : Form
    {
        private const string AppVersion = "0.0.14";
        private const string RepoApiLatestUrl = "https://api.github.com/repos/ATO3FIX/ChillControl/releases/latest";
        private const string RepoReleasesPage = "https://github.com/ATO3FIX/ChillControl/releases";

        private static readonly Guid OverlayEfficiency = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        private static readonly Guid OverlayBalanced   = new Guid("00000000-0000-0000-0000-000000000000");
        private static readonly Guid OverlayPerf       = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        private const string SubProc = "54533251-82be-4824-96c1-47b60b740d00";
        private const string SubDisk = "0012ee47-9041-4b5d-9b77-535fba8b1442";
        private const string SubPcie = "501a4d13-42af-4429-9fd1-a8218c268e20";
        private const string SubNone = "fea3413e-7e05-4911-9a71-700331f1c294";
        private const string SubWifi = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1";
        private const string SubUsb  = "2a737441-1930-4402-8d77-b2bebba308a3";
        private const string QaSettingsPath = @"C:\ProgramData\Acer\QA\settings.json";

        private string _schemeGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
        private string _modelName = "Predator Laptop";
        private string _systemFamily = "";
        private string _biosVersion = "";
        private string _ramInfo = "";
        private string _cpuName = "Intel/AMD Processor";
        private string _gpuName = "Discrete GPU";
        private string _dgpuInstanceId = "";
        private int _maxRefreshHz = 60;

        private readonly string _baseDir;
        private readonly string _acBackupPath;
        private readonly string _dcBackupPath;
        private readonly string _appConfigPath;
        private readonly string _logPath;

        private AppConfig _config;
        private ThemePalette _theme;
        private NotifyIcon _trayIcon;
        private Icon _currentTrayIcon;
        private IntPtr _currentTrayHicon = IntPtr.Zero;
        private MiniWidgetForm _miniWidget;
        private Thread _workerThread;
        private volatile bool _running = true;
        private volatile bool _allowClose = false;
        private volatile bool _autoSync = true;
        private volatile bool _forceRefresh = true;
        private string _lastAppliedKey = null;
        private int _currentTrayMode = -999;

        // Caches
        private string _cachedGpuState = "Checking...";
        private string _cachedGpuTemp = "...";
        private DateTime _lastGpuCheck = DateTime.MinValue;
        private string _cachedNvapi = "Checking...";
        private DateTime _lastNvapiCheck = DateTime.MinValue;
        private string _cachedBatHealth = "...";
        private DateTime _lastBatHealthCheck = DateTime.MinValue;
        private bool _wakeAlertSent = false;
        private bool _bat80AlertSent = false;
        private bool _bat20AlertSent = false;
        private DateTime _psOpenedAt = DateTime.MinValue;

        // Session stats (#12)
        private int _statTotalSamples = 0;
        private int _statD3Samples = 0;
        private double _statTempSum = 0, _statTempMin = 999, _statTempMax = 0;
        private int _statTempCount = 0;
        private double _statWattSum = 0;
        private int _statWattCount = 0;

        // UI Controls
        private Panel _pageDash, _pageCustom, _pageLight, _pageApps, _pageSettings, _pageAbout;
        private Button _navDash, _navCustom, _navLight, _navApps, _navSettings, _navAbout;
        private TableLayoutPanel _root, _header, _navBar;
        private Label _lblTitle, _lblSub;
        private readonly List<Panel> _cards = new List<Panel>();
        private readonly List<Label> _cardTitles = new List<Label>();
        private readonly List<Label> _statKeys = new List<Label>();
        private readonly List<Label> _statVals = new List<Label>();

        private Label _lblPowerSource, _lblBatteryWatts, _lblPredatorMode, _lblOverlay;
        private Label _lblCpuTemp, _lblCpuBoost, _lblMaxFreq, _lblSchedPolicy;
        private Label _lblGpuState, _lblNvapi, _lblSession;
        private CheckBox _chkAutoSync;
        private TextBox _txtLog;

        // Custom Tab
        private ComboBox _cmbProfileSelect, _cmbCustBoost, _cmbCustSched, _cmbCustOverlay;
        private NumericUpDown _numCustPMax, _numCustEMax, _numCustEpp;
        private Panel _pnlBasicFields, _pnlExpertFields;
        private Button _btnTabBasic, _btnTabExpert;
        private NumericUpDown _numExpBoostPol, _numExpMinCores, _numExpMaxCores, _numExpIncThresh, _numExpDecThresh, _numExpParkLat, _numExpNvmeIdle, _numExpNvmeSecIdle, _numExpBright;
        private ComboBox _cmbExpCooling, _cmbExpAspm, _cmbExpDevIdle, _cmbExpWifi, _cmbExpUsb;
        private Label _lblCustSaved;

        // Lighting Tab (OpenRGB)
        private List<RgbControllerInfo> _rgbControllers = new List<RgbControllerInfo>();
        private Label _lblRgbStatus, _lblRgbBrightVal, _lblRgbSpeedVal, _lblRgbSaved;
        private ComboBox _cmbRgbDevice, _cmbRgbEffect;
        private Panel _pnlRgbSwatch;
        private TrackBar _trkRgbBright, _trkRgbSpeed;
        private CheckBox _chkRgbSyncMode, _chkRgbOffEco;
        private Color _selectedRgbColor = Color.FromArgb(0, 195, 227);

        // App Rules Tab (#5)
        private ListBox _lstAppRules;
        private TextBox _txtAppExe;
        private ComboBox _cmbAppTarget;

        // Settings Tab (#1, #2, #6, #7, #8, #9)
        private NumericUpDown _numPollSec;
        private ComboBox _cmbTheme, _cmbLanguage;
        private CheckBox _chkOptBattery, _chkAutoSyncBoot, _chkAutoRefresh, _chkAutoBright, _chkBatAlerts, _chkAutoClosePs, _chkWakeAlert, _chkHwinfoShm, _chkUpdatesOnStart;
        private Label _lblSettingsSaved, _lblLogonStatus, _lblUpdateStatus;

        public MainForm(bool startMinimized)
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            _baseDir = exeDir;
            _acBackupPath  = Path.Combine(_baseDir, "original_ac_backup.json");
            _dcBackupPath  = Path.Combine(_baseDir, "original_dc_backup.json");
            _appConfigPath = Path.Combine(_baseDir, "app_config.json");
            _logPath       = Path.Combine(_baseDir, "ChillControl.log");

            foreach (var oldP in Process.GetProcessesByName("PredatorColdEcoApp")) { try { oldP.Kill(); } catch { } }

            DetectHardware();
            LoadOrInitConfig();
            EnsureBackupsExist();
            _autoSync = _config.AutoSyncOnStart;
            _theme = ThemePalette.Get(_config.Theme);
            L10n.SetLanguage(_config.Language);

            this.DoubleBuffered = true;
            BuildUI();
            BuildTray();
            ApplyThemeToForm();

            if (!startMinimized) CheckFirstRunLogonTask();
            if (_config.CheckUpdatesOnStart) CheckForUpdates(true);

            _workerThread = new Thread(BackgroundLoop) { IsBackground = true };
            _workerThread.Start();

            if (startMinimized)
            {
                this.WindowState = FormWindowState.Minimized;
                this.ShowInTaskbar = false;
                this.Visible = false;
            }
        }

        private void DetectHardware()
        {
            try
            {
                string schemeOut = HardwareInterop.RunProcessOutput("powercfg.exe", "/getactivescheme");
                var m = Regex.Match(schemeOut, @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
                if (m.Success) _schemeGuid = m.Groups[1].Value;
            }
            catch { }

            _maxRefreshHz = HardwareInterop.GetMaxSupportedRefreshRate();

            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Model, SystemFamily FROM Win32_ComputerSystem"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string mod = (o["Model"] ?? "").ToString().Trim();
                        string fam = (o["SystemFamily"] ?? "").ToString().Trim();
                        if (!string.IsNullOrEmpty(mod)) _modelName = mod;
                        if (!string.IsNullOrEmpty(fam)) _systemFamily = fam;
                        break;
                    }
            }
            catch { }

            try
            {
                using (var s = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS"))
                    foreach (ManagementObject o in s.Get()) { _biosVersion = (o["SMBIOSBIOSVersion"] ?? "").ToString().Trim(); break; }
            }
            catch { }

            try
            {
                long totalBytes = 0; int speed = 0;
                using (var s = new ManagementObjectSearcher("SELECT Capacity, Speed FROM Win32_PhysicalMemory"))
                    foreach (ManagementObject o in s.Get()) { totalBytes += Convert.ToInt64(o["Capacity"]); speed = Convert.ToInt32(o["Speed"]); }
                if (totalBytes > 0) _ramInfo = (totalBytes / (1024 * 1024 * 1024)) + " GB DDR @" + speed + " MT/s";
            }
            catch { }

            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string cpu = Regex.Replace((o["Name"] ?? "").ToString().Replace("(R)", "").Replace("(TM)", "").Trim(), @"\s+", " ");
                        if (!string.IsNullOrEmpty(cpu)) { _cpuName = cpu; break; }
                    }
            }
            catch { }

            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_VideoController"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string pnp = (o["PNPDeviceID"] ?? "").ToString();
                        string name = (o["Name"] ?? "").ToString().Trim();
                        if (pnp.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0) { _dgpuInstanceId = pnp; _gpuName = name; break; }
                        if (string.IsNullOrEmpty(_dgpuInstanceId) && pnp.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) && pnp.IndexOf("VEN_8086", StringComparison.OrdinalIgnoreCase) < 0)
                        { _dgpuInstanceId = pnp; _gpuName = name; }
                    }
            }
            catch { }
        }

        private AppConfig CreateDefaultConfig()
        {
            var defaults = new AppConfig();
            defaults.Presets["2"]  = new ModePreset { Name = "Quiet (Cold Eco)", BoostMode = 0, PMaxMhz = 2400, EMaxMhz = 2000, SchedPolicy = 4, Epp = 70, Overlay = "Efficiency", BoostPolicy = 40, MinCores = 10, MaxCores = 100, IncThreshold = 90, DecThreshold = 30, ParkLatencyMs = 1000, CoolingPolicy = 0, PcieAspm = 2, NvmeIdleMs = 100, NvmeSecIdleMs = 1000, DeviceIdle = 1, WifiPowerSave = 2, UsbSuspend = 1, BrightnessPct = 45 };
            defaults.Presets["0"]  = new ModePreset { Name = "Balanced (Cool Daily)", BoostMode = 3, PMaxMhz = 4000, EMaxMhz = 3400, SchedPolicy = 5, Epp = 40, Overlay = "Balanced", BoostPolicy = 60, MinCores = 20, MaxCores = 100, IncThreshold = 40, DecThreshold = 15, ParkLatencyMs = 100, CoolingPolicy = 1, PcieAspm = 2, NvmeIdleMs = 200, NvmeSecIdleMs = 2000, DeviceIdle = 0, WifiPowerSave = 1, UsbSuspend = 1, BrightnessPct = 75 };
            defaults.Presets["3"]  = new ModePreset { Name = "Performance (Cool Gaming)", BoostMode = 1, PMaxMhz = 4500, EMaxMhz = 3900, SchedPolicy = 2, Epp = 15, Overlay = "Balanced", BoostPolicy = 80, MinCores = 50, MaxCores = 100, IncThreshold = 20, DecThreshold = 10, ParkLatencyMs = 10, CoolingPolicy = 1, PcieAspm = 1, NvmeIdleMs = 200, NvmeSecIdleMs = 2000, DeviceIdle = 0, WifiPowerSave = 0, UsbSuspend = 0, BrightnessPct = 90 };
            defaults.Presets["4"]  = new ModePreset { Name = "Turbo (Full Uncapped)", BoostMode = 2, PMaxMhz = 0, EMaxMhz = 0, SchedPolicy = 2, Epp = 0, Overlay = "Performance", BoostPolicy = 100, MinCores = 100, MaxCores = 100, IncThreshold = 10, DecThreshold = 5, ParkLatencyMs = 10, CoolingPolicy = 1, PcieAspm = 0, NvmeIdleMs = 500, NvmeSecIdleMs = 2000, DeviceIdle = 0, WifiPowerSave = 0, UsbSuspend = 0, BrightnessPct = 100 };
            defaults.Presets["DC"] = new ModePreset { Name = "Eco (Battery)", BoostMode = 0, PMaxMhz = 2200, EMaxMhz = 1800, SchedPolicy = 4, Epp = 80, Overlay = "Efficiency", BoostPolicy = 30, MinCores = 10, MaxCores = 100, IncThreshold = 90, DecThreshold = 30, ParkLatencyMs = 1000, CoolingPolicy = 0, PcieAspm = 2, NvmeIdleMs = 100, NvmeSecIdleMs = 1000, DeviceIdle = 1, WifiPowerSave = 3, UsbSuspend = 1, BrightnessPct = 40 };
            return defaults;
        }

        private void LoadOrInitConfig()
        {
            if (File.Exists(_appConfigPath))
            {
                try
                {
                    var loaded = new JavaScriptSerializer().Deserialize<AppConfig>(File.ReadAllText(_appConfigPath));
                    if (loaded != null && loaded.Presets != null && loaded.Presets.Count >= 4)
                    {
                        if (loaded.AppRules == null) loaded.AppRules = new List<AppRule>();
                        foreach (var pr in loaded.Presets.Values)
                        {
                            if (pr.NvmeIdleMs < 50) pr.NvmeIdleMs = 200;
                            if (pr.NvmeSecIdleMs < 50) pr.NvmeSecIdleMs = 2000;
                            if (pr.BrightnessPct < 10) pr.BrightnessPct = 75;
                            if (pr.MaxCores < 10) pr.MaxCores = 100;
                            if (pr.IncThreshold < 5) pr.IncThreshold = 30;
                            if (pr.DecThreshold < 5) pr.DecThreshold = 10;
                        }
                        _config = loaded;
                        return;
                    }
                }
                catch { }
            }
            _config = CreateDefaultConfig();
            SaveConfig();
        }

        private void EnsureBackupsExist()
        {
            if (File.Exists(_acBackupPath) && File.Exists(_dcBackupPath)) return;
            ThreadPool.QueueUserWorkItem(_ => {
                try
                {
                    string procDump = HardwareInterop.RunProcessOutput("powercfg.exe", "/qh " + _schemeGuid + " " + SubProc);
                    string[] guids = { "be337238-0d82-4146-a960-4f3749d470c7", "75b0ae3f-bce0-45a7-8c89-c9611c25e100", "75b0ae3f-bce0-45a7-8c89-c9611c25e101", "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", "36687f9e-e3a5-4dbf-b1dc-15eb381c6863" };
                    if (!File.Exists(_acBackupPath))
                    {
                        var ac = new Dictionary<string, object>();
                        foreach (string g in guids) { int? v = ParsePowerValue(procDump, g, true); if (v.HasValue) ac[SubProc + "|" + g] = v.Value; }
                        File.WriteAllText(_acBackupPath, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "Settings", ac } }));
                    }
                    if (!File.Exists(_dcBackupPath))
                    {
                        var dc = new Dictionary<string, object>();
                        foreach (string g in guids) { int? v = ParsePowerValue(procDump, g, false); if (v.HasValue) dc[SubProc + "|" + g] = v.Value; }
                        File.WriteAllText(_dcBackupPath, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "Settings", dc } }));
                    }
                }
                catch { }
            });
        }

        private void CheckFirstRunLogonTask()
        {
            if (_config.FirstRunPrompted) return;
            ThreadPool.QueueUserWorkItem(_ => {
                try
                {
                    string o = HardwareInterop.RunProcessOutput("schtasks.exe", "/Query /TN ChillControlWatcher /FO LIST");
                    if (o.Contains("ChillControlWatcher"))
                    {
                        _config.FirstRunPrompted = true;
                        SaveConfig();
                        return;
                    }
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke((Action)(() => ShowFirstRunConsentDialog()));
                    }
                }
                catch { }
            });
        }

        private void ShowFirstRunConsentDialog()
        {
            string msg =
                "Welcome to ChillControl v" + AppVersion + " (Standalone Edition)\r\n\r\n" +
                "Before continuing, here is what ChillControl does on your PC:\r\n" +
                "• Backs up your original Windows AC & DC power settings so you can restore defaults anytime.\r\n" +
                "• Monitors your PredatorSense Mode button & power source locally (100% offline, zero kernel drivers).\r\n" +
                "• Applies cool/quiet CPU Boost, MHz, EPP, NVMe, and PCIe power settings in Quiet/Eco mode and restores full power in Performance/Turbo.\r\n" +
                "• Monitors dGPU sleep state (D3 0W) without waking it and supports Acer OpenRGB lighting.\r\n\r\n" +
                "Would you like to install the automatic Windows Logon startup task (ChillControlWatcher) so ChillControl starts silently in your system tray with no future UAC prompts?\r\n\r\n" +
                "• Click YES (Accept) to install automatic startup at logon.\r\n" +
                "• Click NO (Decline) to run ChillControl manually only (you can change this anytime in Settings).";

            var r = MessageBox.Show(msg, "ChillControl — First-Time Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            _config.FirstRunPrompted = true;
            SaveConfig();
            if (r == DialogResult.Yes)
            {
                InstallOrRemoveTask(true);
                AppendLog("[Setup] User accepted automatic Windows Logon startup task.");
            }
            else
            {
                AppendLog("[Setup] User declined auto-start task (manual mode).");
            }
        }

        private void SaveConfig()
        {
            try { File.WriteAllText(_appConfigPath, new JavaScriptSerializer().Serialize(_config)); } catch { }
        }

        private void BuildUI()
        {
            this.Text = "ChillControl v" + AppVersion + " (Alpha)  |  " + _modelName;
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.ClientSize = new Size(880, 760);
            this.MinimumSize = new Size(820, 700);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Segoe UI", 9.5f);
            try { this.Icon = Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName); }
            catch { this.Icon = CreateBadgeIcon(_theme.Accent); }

            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(14) };
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Padding = new Padding(14, 8, 12, 8), Margin = new Padding(0, 0, 0, 6) };
            _header.Paint += (s, e) => {
                using (var b = new SolidBrush(_theme.Accent)) e.Graphics.FillRectangle(b, 0, 0, 5, _header.Height);
                using (var p = new Pen(_theme.BorderCol)) e.Graphics.DrawRectangle(p, 0, 0, _header.Width - 1, _header.Height - 1);
            };
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _header.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            _header.RowStyles.Add(new RowStyle(SizeType.Percent, 42));

            var logoBox = new PictureBox { Size = new Size(44, 44), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent, Margin = new Padding(0, 4, 10, 4), Anchor = AnchorStyles.Left };
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("chillcontrol_logo.png"))
                {
                    if (st != null)
                    {
                        using (var tmp = Image.FromStream(st))
                            logoBox.Image = new Bitmap(tmp);
                    }
                }
            }
            catch { }

            _lblTitle = new Label { Text = "CHILL CONTROL  v" + AppVersion, Font = new Font("Segoe UI Semibold", 13f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft, AutoSize = true };
            _lblSub = new Label { Text = _modelName + "  •  " + _cpuName + "  •  " + _gpuName, Font = new Font("Segoe UI", 8.5f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, AutoSize = true };
            _chkAutoSync = new CheckBox { Text = L10n.T("auto_sync"), Checked = _autoSync, Font = new Font("Segoe UI Semibold", 9.5f), AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(8, 10, 4, 0) };
            _chkAutoSync.CheckedChanged += (s, e) => {
                _autoSync = _chkAutoSync.Checked;
                _chkAutoSync.ForeColor = _autoSync ? _theme.GreenOk : _theme.AmberWarn;
                AppendLog(_autoSync ? "Auto-Sync ENABLED." : "Auto-Sync PAUSED (Manual Override active).");
                if (_autoSync) { _lastAppliedKey = null; _forceRefresh = true; }
            };
            _header.Controls.Add(logoBox, 0, 0);
            _header.SetRowSpan(logoBox, 2);
            _header.Controls.Add(_lblTitle, 1, 0);
            _header.Controls.Add(_lblSub, 1, 1);
            _header.Controls.Add(_chkAutoSync, 2, 0);
            _header.SetRowSpan(_chkAutoSync, 2);

            _navBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
            for (int i = 0; i < 6; i++) _navBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));
            _navDash     = MakeNavBtn(L10n.T("nav_dash"), (s, e) => SwitchTab(0));
            _navCustom   = MakeNavBtn(L10n.T("nav_custom"), (s, e) => SwitchTab(1));
            _navLight    = MakeNavBtn(L10n.T("nav_light"), (s, e) => SwitchTab(2));
            _navApps     = MakeNavBtn(L10n.T("nav_apps"), (s, e) => SwitchTab(3));
            _navSettings = MakeNavBtn(L10n.T("nav_settings"), (s, e) => SwitchTab(4));
            _navAbout    = MakeNavBtn(L10n.T("nav_about"), (s, e) => SwitchTab(5));
            _navBar.Controls.Add(_navDash, 0, 0);
            _navBar.Controls.Add(_navCustom, 1, 0);
            _navBar.Controls.Add(_navLight, 2, 0);
            _navBar.Controls.Add(_navApps, 3, 0);
            _navBar.Controls.Add(_navSettings, 4, 0);
            _navBar.Controls.Add(_navAbout, 5, 0);

            var pageHost = new Panel { Dock = DockStyle.Fill };
            _pageDash     = BuildDashboardPage();
            _pageCustom   = BuildCustomPage();
            _pageLight    = BuildLightingPage();
            _pageApps     = BuildAppsPage();
            _pageSettings = BuildSettingsPage();
            _pageAbout    = BuildAboutPage();
            pageHost.Controls.AddRange(new Control[] { _pageDash, _pageCustom, _pageLight, _pageApps, _pageSettings, _pageAbout });

            _root.Controls.Add(_header, 0, 0);
            _root.Controls.Add(_navBar, 0, 1);
            _root.Controls.Add(pageHost, 0, 2);
            this.Controls.Add(_root);

            SwitchTab(0);

            this.FormClosing += (s, e) => {
                if (!_allowClose) { e.Cancel = true; this.Visible = false; this.ShowInTaskbar = false; }
            };
        }

        private Button MakeNavBtn(string text, EventHandler onClick)
        {
            var b = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI Semibold", 9.5f), Cursor = Cursors.Hand, UseMnemonic = false };
            b.FlatAppearance.BorderSize = 1;
            b.Click += onClick;
            return b;
        }

        private void SwitchTab(int idx)
        {
            _pageDash.Visible     = (idx == 0);
            _pageCustom.Visible   = (idx == 1);
            _pageLight.Visible    = (idx == 2);
            _pageApps.Visible     = (idx == 3);
            _pageSettings.Visible = (idx == 4);
            _pageAbout.Visible    = (idx == 5);

            Button[] btns = { _navDash, _navCustom, _navLight, _navApps, _navSettings, _navAbout };
            for (int i = 0; i < btns.Length; i++)
            {
                btns[i].BackColor = (i == idx) ? _theme.CardBg : _theme.HeaderBg;
                btns[i].ForeColor = (i == idx) ? _theme.Accent : _theme.TextMuted;
                btns[i].FlatAppearance.BorderColor = (i == idx) ? _theme.Accent : _theme.BorderCol;
            }
            if (idx == 2 && _rgbControllers.Count == 0) RefreshRgbDevices();
            if (idx == 4) RefreshLogonTaskStatus();
        }

        private Panel BuildDashboardPage()
        {
            var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            p.RowStyles.Add(new RowStyle(SizeType.Absolute, 336));
            p.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var statusCard = CreateCard(L10n.T("card_tel"));
            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 11, Padding = new Padding(6, 2, 6, 4) };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 11; i++) tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 11f));

            _lblPowerSource  = AddStatRow(tbl, L10n.T("lbl_pwr"), 0);
            _lblBatteryWatts = AddStatRow(tbl, L10n.T("lbl_bat"), 1);
            _lblPredatorMode = AddStatRow(tbl, L10n.T("lbl_mode"), 2);
            _lblOverlay      = AddStatRow(tbl, L10n.T("lbl_ov"), 3);

            var tempRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
            _lblCpuTemp = new Label { Text = "...", Font = new Font("Segoe UI Semibold", 9.5f), AutoSize = true, Margin = new Padding(0, 3, 12, 0) };
            _statVals.Add(_lblCpuTemp);
            var lnkSensors = new LinkLabel { Text = "Sensors & Specs", AutoSize = true, Font = new Font("Segoe UI", 8.5f), Margin = new Padding(0, 4, 0, 0) };
            lnkSensors.LinkClicked += (s, e) => ShowSensorsPopup();
            tempRow.Controls.AddRange(new Control[] { _lblCpuTemp, lnkSensors });
            var kTemp = new Label { Text = L10n.T("lbl_temp"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _statKeys.Add(kTemp);
            tbl.Controls.Add(kTemp, 0, 4);
            tbl.Controls.Add(tempRow, 1, 4);

            _lblCpuBoost    = AddStatRow(tbl, L10n.T("lbl_boost"), 5);
            _lblMaxFreq     = AddStatRow(tbl, L10n.T("lbl_freq"), 6);
            _lblSchedPolicy = AddStatRow(tbl, L10n.T("lbl_sched"), 7);
            _lblGpuState    = AddStatRow(tbl, L10n.T("lbl_gpu"), 8);

            // NVAPI row + Kill Wakers button (#6)
            var nvRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
            _lblNvapi = new Label { Text = "...", Font = new Font("Segoe UI Semibold", 9.5f), AutoSize = true, Margin = new Padding(0, 3, 10, 0) };
            _statVals.Add(_lblNvapi);
            var lnkKill = new LinkLabel { Text = "Sleep dGPU (Stop Wakers)", AutoSize = true, Font = new Font("Segoe UI", 8.5f), Margin = new Padding(0, 4, 0, 0) };
            lnkKill.LinkClicked += (s, e) => StopDgpuWakersPrompt();
            nvRow.Controls.AddRange(new Control[] { _lblNvapi, lnkKill });
            var kNv = new Label { Text = L10n.T("lbl_nvapi"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _statKeys.Add(kNv);
            tbl.Controls.Add(kNv, 0, 9);
            tbl.Controls.Add(nvRow, 1, 9);

            _lblSession = AddStatRow(tbl, L10n.T("lbl_sess"), 10);
            statusCard.Controls.Add(tbl);
            tbl.BringToFront();

            var ctrlCard = CreateCard(L10n.T("card_ctrl"));
            var btnPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 7, RowCount = 1, Padding = new Padding(4) };
            for (int i = 0; i < 7; i++) btnPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7f));
            btnPanel.Controls.Add(MakeBtn(L10n.T("btn_eco"), _theme.Accent, (s, e) => ForceMode(2)), 0, 0);
            btnPanel.Controls.Add(MakeBtn(L10n.T("btn_daily"), Color.FromArgb(88, 166, 255), (s, e) => ForceMode(0)), 1, 0);
            btnPanel.Controls.Add(MakeBtn(L10n.T("btn_game"), _theme.AmberWarn, (s, e) => ForceMode(3)), 2, 0);
            btnPanel.Controls.Add(MakeBtn(L10n.T("btn_turbo"), Color.FromArgb(248, 81, 73), (s, e) => ForceMode(4)), 3, 0);
            btnPanel.Controls.Add(MakeBtn(L10n.T("btn_def"), _theme.TextMuted, (s, e) => {
                _chkAutoSync.Checked = false;
                ThreadPool.QueueUserWorkItem(_ => { RestoreAllDefaults(); _forceRefresh = true; });
            }), 4, 0);
            btnPanel.Controls.Add(MakeBtn(L10n.T("btn_widget"), _theme.GreenOk, (s, e) => ToggleMiniWidget()), 5, 0);
            btnPanel.Controls.Add(MakeBtn("PredatorSense", _theme.Accent, (s, e) => {
                _psOpenedAt = DateTime.UtcNow;
                HardwareInterop.LaunchPredatorSense();
                AppendLog("[UI] Launched PredatorSense.");
            }), 6, 0);
            ctrlCard.Controls.Add(btnPanel);
            btnPanel.BringToFront();

            var logCard = CreateCard(L10n.T("card_log"));
            _txtLog = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 8.5f), Dock = DockStyle.Fill };
            var logWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 6) };
            logWrap.Controls.Add(_txtLog);
            logCard.Controls.Add(logWrap);
            logWrap.BringToFront();

            p.Controls.Add(statusCard, 0, 0);
            p.Controls.Add(ctrlCard, 0, 1);
            p.Controls.Add(logCard, 0, 2);
            return p;
        }

        private Panel BuildCustomPage()
        {
            var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            p.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var topBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(8, 5, 8, 5), Margin = new Padding(0, 0, 0, 8) };
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));

            _cmbProfileSelect = MakeDarkCombo(new[] {
                "2 - Quiet (Cold Eco, AC)", "0 - Balanced (Cool Daily, AC)",
                "3 - Performance (Cool Gaming, AC)", "4 - Turbo (Uncapped, AC)", "DC - Eco (Battery)"
            });
            _btnTabBasic  = MakeNavBtn("Basic", (s, e) => SwitchCustomSubTab(false));
            _btnTabExpert = MakeNavBtn("Expert", (s, e) => SwitchCustomSubTab(true));
            var lblTgt = new Label { Text = "Target Profile:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _statKeys.Add(lblTgt);
            topBar.Controls.Add(lblTgt, 0, 0);
            topBar.Controls.Add(_cmbProfileSelect, 1, 0);
            topBar.Controls.Add(_btnTabBasic, 2, 0);
            topBar.Controls.Add(_btnTabExpert, 3, 0);

            var card = CreateCard("SELECTIVE PROFILE TUNER (BASIC & EXPERT)");
            var host = new Panel { Dock = DockStyle.Fill };

            _pnlBasicFields = new Panel { Dock = DockStyle.Fill };
            var tblBasic = new TableLayoutPanel { Dock = DockStyle.Top, Height = 290, ColumnCount = 2, RowCount = 6, Padding = new Padding(12, 8, 12, 8) };
            tblBasic.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            tblBasic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 6; i++) tblBasic.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));

            _cmbCustBoost   = MakeDarkCombo(new[] { "0 - Disabled", "1 - Enabled", "2 - Aggressive", "3 - Efficient Enabled" });
            _numCustPMax    = MakeDarkNum(0, 6000, 100);
            _numCustEMax    = MakeDarkNum(0, 5000, 100);
            _cmbCustSched   = MakeDarkCombo(new[] { "2 - Prefer P-cores", "4 - Prefer E-cores", "5 - Automatic" });
            _numCustEpp     = MakeDarkNum(0, 100, 5);
            _cmbCustOverlay = MakeDarkCombo(new[] { "Efficiency (Best Power Efficiency)", "Balanced (Default)", "Performance (Best Performance)" });

            AddFormRow(tblBasic, "CPU Boost Mode:", _cmbCustBoost, 0);
            AddFormRow(tblBasic, "P-Core Max MHz (0 = Unlim):", _numCustPMax, 1);
            AddFormRow(tblBasic, "E-Core Max MHz (0 = Unlim):", _numCustEMax, 2);
            AddFormRow(tblBasic, "Thread Scheduling:", _cmbCustSched, 3);
            AddFormRow(tblBasic, "CPU EPP (% efficiency):", _numCustEpp, 4);
            AddFormRow(tblBasic, "Windows Power Overlay:", _cmbCustOverlay, 5);
            _pnlBasicFields.Controls.Add(tblBasic);

            _pnlExpertFields = new Panel { Dock = DockStyle.Fill, Visible = false, AutoScroll = true };
            var tblExp = new TableLayoutPanel { Dock = DockStyle.Top, Height = 510, ColumnCount = 2, RowCount = 14, Padding = new Padding(12, 8, 12, 8) };
            tblExp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            tblExp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 14; i++) tblExp.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 14f));

            _numExpBoostPol    = MakeDarkNum(0, 100, 5);
            _numExpMinCores    = MakeDarkNum(0, 100, 5);
            _numExpMaxCores    = MakeDarkNum(10, 100, 10);
            _numExpIncThresh   = MakeDarkNum(5, 100, 5);
            _numExpDecThresh   = MakeDarkNum(5, 100, 5);
            _numExpParkLat     = MakeDarkNum(0, 5000, 10);
            _cmbExpCooling     = MakeDarkCombo(new[] { "0 - Passive (Quiet / Cool First)", "1 - Active (Fan First)" });
            _cmbExpAspm        = MakeDarkCombo(new[] { "0 - Off", "1 - Moderate Power Savings", "2 - Maximum Power Savings" });
            _numExpNvmeIdle    = MakeDarkNum(50, 5000, 50);
            _numExpNvmeSecIdle = MakeDarkNum(50, 5000, 100);
            _cmbExpWifi        = MakeDarkCombo(new[] { "0 - Max Performance", "1 - Low Power Saving", "2 - Medium Power Saving", "3 - Max Power Saving" });
            _cmbExpUsb         = MakeDarkCombo(new[] { "0 - Disabled", "1 - Enabled (Power Saving)" });
            _cmbExpDevIdle     = MakeDarkCombo(new[] { "0 - Performance", "1 - Power Saving" });
            _numExpBright      = MakeDarkNum(10, 100, 5);

            AddFormRow(tblExp, "CPU Boost Policy (%):", _numExpBoostPol, 0);
            AddFormRow(tblExp, "Min Unparked Cores (%):", _numExpMinCores, 1);
            AddFormRow(tblExp, "Max Active Cores (%):", _numExpMaxCores, 2);
            AddFormRow(tblExp, "Perf Increase Threshold (%):", _numExpIncThresh, 3);
            AddFormRow(tblExp, "Perf Decrease Threshold (%):", _numExpDecThresh, 4);
            AddFormRow(tblExp, "Core Park Soft Latency (ms):", _numExpParkLat, 5);
            AddFormRow(tblExp, "System Cooling Policy:", _cmbExpCooling, 6);
            AddFormRow(tblExp, "PCIe Link State (ASPM):", _cmbExpAspm, 7);
            AddFormRow(tblExp, "Primary NVMe Idle (ms):", _numExpNvmeIdle, 8);
            AddFormRow(tblExp, "Secondary NVMe Idle (ms):", _numExpNvmeSecIdle, 9);
            AddFormRow(tblExp, "Wi-Fi Power Saving:", _cmbExpWifi, 10);
            AddFormRow(tblExp, "USB Selective Suspend:", _cmbExpUsb, 11);
            AddFormRow(tblExp, "Device Idle Policy:", _cmbExpDevIdle, 12);
            AddFormRow(tblExp, "Auto Screen Brightness (%):", _numExpBright, 13);
            _pnlExpertFields.Controls.Add(tblExp);

            // Bottom Save + Export/Import/Reset bar (#10)
            var btnRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(10, 6, 10, 4) };
            var btnSaveApply = MakeBtn(L10n.T("btn_save_apply"), _theme.Accent, (s, e) => SaveAndApplyCustom());
            btnSaveApply.Dock = DockStyle.None; btnSaveApply.Size = new Size(155, 34);
            var btnExport = MakeBtn("Export JSON", _theme.TextMuted, (s, e) => ExportProfiles());
            btnExport.Dock = DockStyle.None; btnExport.Size = new Size(110, 34);
            var btnImport = MakeBtn("Import JSON", _theme.TextMuted, (s, e) => ImportProfiles());
            btnImport.Dock = DockStyle.None; btnImport.Size = new Size(110, 34);
            var btnReset = MakeBtn("Reset Defaults", _theme.AmberWarn, (s, e) => ResetProfilesToDefault());
            btnReset.Dock = DockStyle.None; btnReset.Size = new Size(125, 34);

            _lblCustSaved = new Label { Text = "", ForeColor = _theme.GreenOk, AutoSize = true, Margin = new Padding(10, 10, 0, 0) };
            btnRow.Controls.AddRange(new Control[] { btnSaveApply, btnExport, btnImport, btnReset, _lblCustSaved });

            host.Controls.Add(_pnlBasicFields);
            host.Controls.Add(_pnlExpertFields);
            host.Controls.Add(btnRow);
            card.Controls.Add(host);
            host.BringToFront();

            _cmbProfileSelect.SelectedIndexChanged += (s, e) => LoadCustomFields();
            _cmbProfileSelect.SelectedIndex = 0;
            SwitchCustomSubTab(false);

            p.Controls.Add(topBar, 0, 0);
            p.Controls.Add(card, 0, 1);
            return p;
        }

        private Panel BuildLightingPage()
        {
            var p = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var card = CreateCard("KEYBOARD & CHASSIS RGB LIGHTING (OPENRGB SDK 127.0.0.1:6742)");
            card.Dock = DockStyle.Top;
            card.Height = 470;

            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 9, Padding = new Padding(12, 8, 12, 8) };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 9; i++) tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 9f));

            var statusRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            _lblRgbStatus = new Label { Text = "Click Refresh to detect OpenRGB devices...", AutoSize = true, Margin = new Padding(0, 8, 12, 0), ForeColor = _theme.Accent };
            var btnRefresh = MakeBtn("Refresh Devices", _theme.Accent, (s, e) => RefreshRgbDevices());
            btnRefresh.Dock = DockStyle.None; btnRefresh.Size = new Size(135, 30);
            statusRow.Controls.AddRange(new Control[] { _lblRgbStatus, btnRefresh });

            _cmbRgbDevice = MakeDarkCombo(new[] { "All RGB Devices" });
            _cmbRgbDevice.SelectedIndex = 0;
            _cmbRgbDevice.SelectedIndexChanged += (s, e) => PopulateEffectsForSelectedDevice();

            _cmbRgbEffect = MakeDarkCombo(new[] { "STATIC", "BREATHING", "NEON", "WAVE", "SHIFTING", "ZOOM", "METEOR", "TWINKLING" });
            _cmbRgbEffect.SelectedIndex = 0;

            // Color picker + presets row
            var colRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            _pnlRgbSwatch = new Panel { Size = new Size(34, 28), BackColor = _selectedRgbColor, Margin = new Padding(0, 4, 8, 0), BorderStyle = BorderStyle.FixedSingle };
            var btnPickCol = MakeBtn("Pick Color...", _theme.TextMain, (s, e) => {
                using (var dlg = new ColorDialog { Color = _selectedRgbColor, FullOpen = true })
                {
                    if (dlg.ShowDialog() == DialogResult.OK) { _selectedRgbColor = dlg.Color; _pnlRgbSwatch.BackColor = dlg.Color; }
                }
            });
            btnPickCol.Dock = DockStyle.None; btnPickCol.Size = new Size(110, 28);
            colRow.Controls.AddRange(new Control[] { _pnlRgbSwatch, btnPickCol });
            Color[] presets = {
                Color.FromArgb(0, 195, 227),   // Cyan
                Color.FromArgb(250, 18, 48),   // Predator Red
                Color.FromArgb(52, 211, 153),  // Emerald
                Color.FromArgb(48, 18, 250),   // Deep Blue
                Color.FromArgb(245, 166, 35),  // Amber
                Color.White                    // White
            };
            foreach (var pc in presets)
            {
                Color cap = pc;
                var sw = new Button { Size = new Size(28, 28), BackColor = cap, FlatStyle = FlatStyle.Flat, Margin = new Padding(4, 4, 0, 0), Cursor = Cursors.Hand };
                sw.FlatAppearance.BorderColor = Color.Gray;
                sw.Click += (s, e) => { _selectedRgbColor = cap; _pnlRgbSwatch.BackColor = cap; };
                colRow.Controls.Add(sw);
            }

            // Brightness row
            var briRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            briRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            briRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55));
            briRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
            _trkRgbBright = new TrackBar { Minimum = 0, Maximum = 100, Value = 100, TickFrequency = 10, Dock = DockStyle.Fill };
            _lblRgbBrightVal = new Label { Text = "100%", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            _trkRgbBright.ValueChanged += (s, e) => _lblRgbBrightVal.Text = _trkRgbBright.Value + "%";
            var btnLedOff = MakeBtn("LEDs Off", _theme.AmberWarn, (s, e) => {
                _trkRgbBright.Value = 0;
                ApplyLightingFromUI();
            });
            btnLedOff.Margin = new Padding(4, 2, 0, 2);
            briRow.Controls.Add(_trkRgbBright, 0, 0);
            briRow.Controls.Add(_lblRgbBrightVal, 1, 0);
            briRow.Controls.Add(btnLedOff, 2, 0);

            // Speed row
            var spdRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            spdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            spdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55));
            _trkRgbSpeed = new TrackBar { Minimum = 1, Maximum = 9, Value = 5, TickFrequency = 1, Dock = DockStyle.Fill };
            _lblRgbSpeedVal = new Label { Text = "5", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            _trkRgbSpeed.ValueChanged += (s, e) => _lblRgbSpeedVal.Text = _trkRgbSpeed.Value.ToString();
            spdRow.Controls.Add(_trkRgbSpeed, 0, 0);
            spdRow.Controls.Add(_lblRgbSpeedVal, 1, 0);

            _chkRgbSyncMode = new CheckBox { Text = "Sync static RGB color with Power Mode (Cyan=Eco, Blue=Daily, Amber=Gaming, Red=Turbo)", Checked = _config.SyncRgbWithMode, Dock = DockStyle.Fill };
            _chkRgbOffEco   = new CheckBox { Text = "Automatically turn RGB OFF (0%) in Battery Eco mode", Checked = _config.RgbOffOnBatteryEco, Dock = DockStyle.Fill };

            var applyRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            var btnApplyRgb = MakeBtn("Apply & Save Lighting", _theme.Accent, (s, e) => {
                _config.SyncRgbWithMode = _chkRgbSyncMode.Checked;
                _config.RgbOffOnBatteryEco = _chkRgbOffEco.Checked;
                SaveConfig();
                ApplyLightingFromUI();
            });
            btnApplyRgb.Dock = DockStyle.None; btnApplyRgb.Size = new Size(185, 34);
            _lblRgbSaved = new Label { Text = "", ForeColor = _theme.GreenOk, AutoSize = true, Margin = new Padding(12, 10, 0, 0) };
            applyRow.Controls.AddRange(new Control[] { btnApplyRgb, _lblRgbSaved });

            AddFormRow(tbl, "OpenRGB Status:", statusRow, 0);
            AddFormRow(tbl, "Target Device:", _cmbRgbDevice, 1);
            AddFormRow(tbl, "Lighting Effect:", _cmbRgbEffect, 2);
            AddFormRow(tbl, "Color:", colRow, 3);
            AddFormRow(tbl, "Brightness:", briRow, 4);
            AddFormRow(tbl, "Effect Speed:", spdRow, 5);
            AddFormRow(tbl, "Mode Color Sync:", _chkRgbSyncMode, 6);
            AddFormRow(tbl, "Battery Eco RGB:", _chkRgbOffEco, 7);
            tbl.Controls.Add(new Label(), 0, 8);
            tbl.Controls.Add(applyRow, 1, 8);

            card.Controls.Add(tbl);
            tbl.BringToFront();
            p.Controls.Add(card);
            return p;
        }

        private void RefreshRgbDevices()
        {
            _lblRgbStatus.Text = "Connecting to 127.0.0.1:6742...";
            ThreadPool.QueueUserWorkItem(_ => {
                try
                {
                    var list = OpenRgbClient.ListControllers();
                    if (this.IsHandleCreated) this.BeginInvoke((Action)(() => {
                        _rgbControllers = list;
                        _cmbRgbDevice.Items.Clear();
                        _cmbRgbDevice.Items.Add("All RGB Devices");
                        foreach (var c in list) _cmbRgbDevice.Items.Add(c.Name);
                        _cmbRgbDevice.SelectedIndex = 0;
                        _lblRgbStatus.ForeColor = _theme.GreenOk;
                        _lblRgbStatus.Text = "Connected (127.0.0.1:6742) — " + list.Count + " device(s)";
                        PopulateEffectsForSelectedDevice();
                    }));
                }
                catch
                {
                    if (this.IsHandleCreated) this.BeginInvoke((Action)(() => {
                        _lblRgbStatus.ForeColor = _theme.AmberWarn;
                        _lblRgbStatus.Text = "OpenRGB / AcerLightingService not reachable on port 6742";
                    }));
                }
            });
        }

        private void PopulateEffectsForSelectedDevice()
        {
            if (_rgbControllers == null || _rgbControllers.Count == 0) return;
            int idx = _cmbRgbDevice.SelectedIndex;
            var ctrl = (idx <= 0 || idx - 1 >= _rgbControllers.Count) ? _rgbControllers[0] : _rgbControllers[idx - 1];
            string prev = _cmbRgbEffect.SelectedItem != null ? _cmbRgbEffect.SelectedItem.ToString() : "STATIC";
            _cmbRgbEffect.Items.Clear();
            foreach (var m in ctrl.Modes)
            {
                if (!string.Equals(m.Name, "Direct", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(m.Name, "OPMODE", StringComparison.OrdinalIgnoreCase))
                    _cmbRgbEffect.Items.Add(m.Name);
            }
            int sel = _cmbRgbEffect.Items.IndexOf(prev);
            _cmbRgbEffect.SelectedIndex = sel >= 0 ? sel : (_cmbRgbEffect.Items.Count > 0 ? 0 : -1);
        }

        private void ApplyLightingFromUI()
        {
            int devIdx = _cmbRgbDevice.SelectedIndex;
            string effectName = _cmbRgbEffect.SelectedItem != null ? _cmbRgbEffect.SelectedItem.ToString() : "STATIC";
            Color col = _selectedRgbColor;
            int bri = _trkRgbBright.Value;
            int spd = _trkRgbSpeed.Value;
            _lblRgbSaved.Text = "Applying...";

            ThreadPool.QueueUserWorkItem(_ => {
                try
                {
                    if (_rgbControllers == null || _rgbControllers.Count == 0)
                        _rgbControllers = OpenRgbClient.ListControllers();

                    var targets = new List<RgbControllerInfo>();
                    if (devIdx <= 0) targets.AddRange(_rgbControllers);
                    else if (devIdx - 1 < _rgbControllers.Count) targets.Add(_rgbControllers[devIdx - 1]);

                    foreach (var ctrl in targets)
                    {
                        RgbModeInfo mode = null;
                        foreach (var m in ctrl.Modes)
                            if (string.Equals(m.Name, effectName, StringComparison.OrdinalIgnoreCase)) { mode = m; break; }
                        if (mode == null)
                            foreach (var m in ctrl.Modes)
                                if (string.Equals(m.Name, "STATIC", StringComparison.OrdinalIgnoreCase)) { mode = m; break; }
                        if (mode == null && ctrl.Modes.Count > 1) mode = ctrl.Modes[1];
                        if (mode != null) OpenRgbClient.SetDeviceMode(ctrl.DeviceId, mode, col, bri, spd, true);
                    }
                    AppendLog("[RGB] Applied " + effectName + " (" + bri + "%) to " + targets.Count + " device(s).");
                    if (this.IsHandleCreated) this.BeginInvoke((Action)(() => _lblRgbSaved.Text = "Applied & saved!"));
                }
                catch (Exception ex)
                {
                    if (this.IsHandleCreated) this.BeginInvoke((Action)(() => _lblRgbSaved.Text = "Failed: " + ex.Message));
                }
            });
        }

        private Panel BuildAppsPage()
        {
            var p = new Panel { Dock = DockStyle.Fill };
            var card = CreateCard("PER-APP AUTO-SWITCHER (OVERRIDES PROFILE WHILE APP IS RUNNING)");
            card.Dock = DockStyle.Top;
            card.Height = 420;

            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12, 8, 12, 8) };
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            var addRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            _txtAppExe = new TextBox { Width = 220, Text = "cyberpunk2077", BackColor = _theme.HeaderBg, ForeColor = _theme.TextMain };
            _cmbAppTarget = MakeDarkCombo(new[] { "3 - Cool Gaming (Perf)", "4 - Turbo (Uncapped)", "2 - Cold Eco (Quiet)", "0 - Cool Daily (Bal)" });
            _cmbAppTarget.Dock = DockStyle.None; _cmbAppTarget.Width = 210; _cmbAppTarget.SelectedIndex = 0;
            var btnAdd = MakeBtn("Add Rule", _theme.Accent, (s, e) => {
                string proc = _txtAppExe.Text.Trim().Replace(".exe", "").ToLowerInvariant();
                if (string.IsNullOrEmpty(proc)) return;
                int target = int.Parse(_cmbAppTarget.SelectedItem.ToString().Split(' ')[0]);
                _config.AppRules.RemoveAll(r => r.ProcessName.Equals(proc, StringComparison.OrdinalIgnoreCase));
                _config.AppRules.Add(new AppRule { ProcessName = proc, TargetFanStatus = target });
                SaveConfig();
                RefreshAppRulesList();
                AppendLog("[AppRule] Added: " + proc + ".exe -> FanStatus=" + target);
            });
            btnAdd.Dock = DockStyle.None; btnAdd.Size = new Size(100, 30);
            addRow.Controls.AddRange(new Control[] { new Label { Text = "Process name:", ForeColor = _theme.TextMuted, AutoSize = true, Margin = new Padding(0, 6, 6, 0) }, _txtAppExe, _cmbAppTarget, btnAdd });

            _lstAppRules = new ListBox { Dock = DockStyle.Fill, BackColor = _theme.LogBg, ForeColor = _theme.TextMain, Font = new Font("Consolas", 9.5f) };
            RefreshAppRulesList();

            var btnRemove = MakeBtn("Remove Selected Rule", _theme.AmberWarn, (s, e) => {
                if (_lstAppRules.SelectedIndex >= 0 && _lstAppRules.SelectedIndex < _config.AppRules.Count)
                {
                    var removed = _config.AppRules[_lstAppRules.SelectedIndex];
                    _config.AppRules.RemoveAt(_lstAppRules.SelectedIndex);
                    SaveConfig();
                    RefreshAppRulesList();
                    AppendLog("[AppRule] Removed: " + removed.ProcessName + ".exe");
                }
            });
            btnRemove.Dock = DockStyle.Left; btnRemove.Width = 190;

            tbl.Controls.Add(addRow, 0, 0);
            tbl.Controls.Add(_lstAppRules, 0, 1);
            tbl.Controls.Add(btnRemove, 0, 2);
            card.Controls.Add(tbl);
            tbl.BringToFront();
            p.Controls.Add(card);
            return p;
        }

        private void RefreshAppRulesList()
        {
            _lstAppRules.Items.Clear();
            foreach (var r in _config.AppRules)
                _lstAppRules.Items.Add(r.ProcessName + ".exe   -->   Profile " + r.TargetFanStatus);
        }

        private Panel BuildSettingsPage()
        {
            var p = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var card = CreateCard("APP CONFIGURATION, THEME, LANGUAGE & STARTUP");
            card.Dock = DockStyle.Top;
            card.Height = 595;

            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 14, Padding = new Padding(12, 8, 12, 8) };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 14; i++) tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 14f));

            _cmbTheme = MakeDarkCombo(new[] { "PredatorCyan", "PredatorCrimson", "EmeraldEco", "CleanLight", "HighContrast" });
            _cmbTheme.SelectedItem = _config.Theme;
            if (_cmbTheme.SelectedIndex < 0) _cmbTheme.SelectedIndex = 0;

            _cmbLanguage = MakeDarkCombo(L10n.SupportedLabels);
            int langIdx = Array.IndexOf(L10n.SupportedCodes, _config.Language);
            _cmbLanguage.SelectedIndex = langIdx >= 0 ? langIdx : 0;

            _numPollSec = MakeDarkNum(1, 30, 1);
            _numPollSec.Value = Math.Max(1, Math.Min(30, _config.PollIntervalSec));

            _chkOptBattery    = new CheckBox { Text = "Optimize Battery Eco Mode (FanStatus=5 on DC)", Checked = _config.OptimizeBatteryEco, Dock = DockStyle.Fill };
            _chkAutoSyncBoot  = new CheckBox { Text = "Enable Auto-Sync on App Launch", Checked = _config.AutoSyncOnStart, Dock = DockStyle.Fill };
            _chkAutoRefresh   = new CheckBox { Text = "Auto Refresh Rate (60 Hz Eco <-> " + _maxRefreshHz + " Hz Gaming/Turbo)", Checked = _config.AutoRefreshRate, Dock = DockStyle.Fill };
            _chkAutoBright    = new CheckBox { Text = "Auto Screen Brightness per Profile (WMI)", Checked = _config.AutoBrightness, Dock = DockStyle.Fill };
            _chkBatAlerts     = new CheckBox { Text = "Battery Charge Alerts (80% Full / 20% Low)", Checked = _config.BatteryChargeAlerts, Dock = DockStyle.Fill };
            _chkAutoClosePs   = new CheckBox { Text = "Auto-close PredatorSense UI 60s after quick-launch (saves dGPU)", Checked = _config.AutoClosePredatorSense, Dock = DockStyle.Fill };
            _chkWakeAlert     = new CheckBox { Text = "Notify when background app wakes dGPU in Cold Eco", Checked = _config.WakeGuardAlert, Dock = DockStyle.Fill };
            _chkHwinfoShm       = new CheckBox { Text = "Read HWiNFO64 Shared Memory if running (zero drivers)", Checked = _config.EnableHwinfoShm, Dock = DockStyle.Fill };
            _chkUpdatesOnStart  = new CheckBox { Text = "Check GitHub Releases for updates on launch", Checked = _config.CheckUpdatesOnStart, Dock = DockStyle.Fill };
            _lblLogonStatus     = new Label { Text = "Checking...", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

            AddFormRow(tbl, "App Theme:", _cmbTheme, 0);
            AddFormRow(tbl, "Language (reopen to apply):", _cmbLanguage, 1);
            AddFormRow(tbl, "Polling Interval (seconds):", _numPollSec, 2);
            AddFormRow(tbl, "Battery Eco Tuning:", _chkOptBattery, 3);
            AddFormRow(tbl, "Startup Auto-Sync:", _chkAutoSyncBoot, 4);
            AddFormRow(tbl, "Display Refresh Rate:", _chkAutoRefresh, 5);
            AddFormRow(tbl, "Screen Brightness:", _chkAutoBright, 6);
            AddFormRow(tbl, "Battery Alerts:", _chkBatAlerts, 7);
            AddFormRow(tbl, "PredatorSense Helper:", _chkAutoClosePs, 8);
            AddFormRow(tbl, "dGPU Wake Guard:", _chkWakeAlert, 9);
            AddFormRow(tbl, "HWiNFO64 Integration:", _chkHwinfoShm, 10);
            AddFormRow(tbl, "Auto Update Check:", _chkUpdatesOnStart, 11);
            AddFormRow(tbl, "Windows Logon Task:", _lblLogonStatus, 12);

            var btnRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            var btnSave = MakeBtn(L10n.T("btn_save"), _theme.Accent, (s, e) => {
                _config.Theme = _cmbTheme.SelectedItem.ToString();
                _config.Language = L10n.SupportedCodes[Math.Max(0, _cmbLanguage.SelectedIndex)];
                _config.PollIntervalSec = (int)_numPollSec.Value;
                _config.OptimizeBatteryEco = _chkOptBattery.Checked;
                _config.AutoSyncOnStart = _chkAutoSyncBoot.Checked;
                _config.AutoRefreshRate = _chkAutoRefresh.Checked;
                _config.AutoBrightness = _chkAutoBright.Checked;
                _config.BatteryChargeAlerts = _chkBatAlerts.Checked;
                _config.AutoClosePredatorSense = _chkAutoClosePs.Checked;
                _config.WakeGuardAlert = _chkWakeAlert.Checked;
                _config.EnableHwinfoShm = _chkHwinfoShm.Checked;
                _config.CheckUpdatesOnStart = _chkUpdatesOnStart.Checked;
                SaveConfig();
                _theme = ThemePalette.Get(_config.Theme);
                L10n.SetLanguage(_config.Language);
                ApplyThemeToForm();
                RefreshLocalizedTexts();
                _lblSettingsSaved.Text = "Saved & applied!";
                AppendLog("[Settings] Saved theme=" + _config.Theme + ", lang=" + _config.Language);
            });
            btnSave.Dock = DockStyle.None; btnSave.Size = new Size(135, 32);

            var btnInstallTask = MakeBtn("Install Auto-Start", _theme.GreenOk, (s, e) => InstallOrRemoveTask(true));
            btnInstallTask.Dock = DockStyle.None; btnInstallTask.Size = new Size(130, 32);
            var btnRemoveTask = MakeBtn("Uninstall & Reset", _theme.AmberWarn, (s, e) => {
                var r = MessageBox.Show("Remove the Windows Logon auto-start task and restore all original AC & DC Windows power settings?", "Uninstall ChillControl", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes)
                {
                    InstallOrRemoveTask(false);
                    _chkAutoSync.Checked = false;
                    ThreadPool.QueueUserWorkItem(_ => { RestoreAllDefaults(); _forceRefresh = true; });
                    _lblSettingsSaved.Text = "Uninstalled & restored defaults! Safe to delete .exe.";
                }
            });
            btnRemoveTask.Dock = DockStyle.None; btnRemoveTask.Size = new Size(135, 32);
            var btnClearLog = MakeBtn(L10n.T("btn_clear_log"), _theme.TextMuted, (s, e) => {
                try { File.WriteAllText(_logPath, ""); _txtLog.Text = ""; _lblSettingsSaved.Text = "Log cleared."; } catch { }
            });
            btnClearLog.Dock = DockStyle.None; btnClearLog.Size = new Size(100, 32);

            _lblSettingsSaved = new Label { Text = "", ForeColor = _theme.GreenOk, AutoSize = true, Margin = new Padding(8, 8, 0, 0) };
            btnRow.Controls.AddRange(new Control[] { btnSave, btnInstallTask, btnRemoveTask, btnClearLog, _lblSettingsSaved });
            tbl.Controls.Add(new Label(), 0, 13);
            tbl.Controls.Add(btnRow, 1, 13);

            card.Controls.Add(tbl);
            tbl.BringToFront();
            p.Controls.Add(card);
            return p;
        }

        private void InstallOrRemoveTask(bool install)
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                if (install)
                {
                    HardwareInterop.RunProcessOutput("schtasks.exe", "/Delete /TN \"PredatorColdEcoWatcher\" /F");
                    HardwareInterop.RunProcessOutput("schtasks.exe", "/Create /TN \"ChillControlWatcher\" /TR \"\\\"" + exe + "\\\" --minimized\" /SC ONLOGON /RL HIGHEST /F");
                }
                else
                {
                    HardwareInterop.RunProcessOutput("schtasks.exe", "/Delete /TN \"ChillControlWatcher\" /F");
                }
                RefreshLogonTaskStatus();
                _lblSettingsSaved.Text = install ? "Auto-Start Task Installed!" : "Auto-Start Task Removed!";
            }
            catch { _lblSettingsSaved.Text = "Task action failed."; }
        }

        private void RefreshLogonTaskStatus()
        {
            ThreadPool.QueueUserWorkItem(_ => {
                string status = "Not installed";
                try
                {
                    string o = HardwareInterop.RunProcessOutput("schtasks.exe", "/Query /TN ChillControlWatcher /FO LIST");
                    if (o.Contains("Running") || o.Contains("Ready")) status = "Active (Runs Automatically at Windows Logon)";
                }
                catch { }
                if (this.IsHandleCreated) this.BeginInvoke((Action)(() => { _lblLogonStatus.Text = status; }));
            });
        }

        private Panel BuildAboutPage()
        {
            var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            p.RowStyles.Add(new RowStyle(SizeType.Absolute, 290));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var card = CreateCard("ABOUT CHILL CONTROL");
            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8, Padding = new Padding(14, 6, 14, 6) };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 8; i++) tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 8f));

            AddStatRow(tbl, "Application:", 0).Text = "ChillControl  v" + AppVersion + " (Alpha)";
            AddStatRow(tbl, "Created By:", 1).Text = "ATO3FIX";

            var lnk = new LinkLabel { Text = "atomfix@gmail.com", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI Semibold", 9.5f) };
            lnk.LinkClicked += (s, e) => { try { Process.Start("mailto:atomfix@gmail.com"); } catch { } };
            var kCon = new Label { Text = "Contact:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _statKeys.Add(kCon);
            tbl.Controls.Add(kCon, 0, 2);
            tbl.Controls.Add(lnk, 1, 2);

            var lnkGit = new LinkLabel { Text = "https://github.com/ATO3FIX/ChillControl", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI Semibold", 9.5f) };
            lnkGit.LinkClicked += (s, e) => { try { Process.Start("https://github.com/ATO3FIX/ChillControl"); } catch { } };
            var kGit = new Label { Text = "GitHub Repo:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _statKeys.Add(kGit);
            tbl.Controls.Add(kGit, 0, 3);
            tbl.Controls.Add(lnkGit, 1, 3);

            AddStatRow(tbl, "Detected System:", 4).Text = _modelName + " (" + _cpuName + ")";
            AddStatRow(tbl, "Detected dGPU:", 5).Text = _gpuName;
            AddStatRow(tbl, "Architecture:", 6).Text = "Native Windows powercfg + P/E-Core Scaling + OpenRGB SDK";

            var updRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
            var btnCheckUpd = MakeBtn("Check for Updates", _theme.Accent, (s, e) => CheckForUpdates(false));
            btnCheckUpd.Dock = DockStyle.None; btnCheckUpd.Size = new Size(155, 28);
            _lblUpdateStatus = new Label { Text = "", ForeColor = _theme.TextMuted, AutoSize = true, Margin = new Padding(10, 6, 0, 0) };
            updRow.Controls.AddRange(new Control[] { btnCheckUpd, _lblUpdateStatus });
            var kUpd = new Label { Text = "Updates:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _statKeys.Add(kUpd);
            tbl.Controls.Add(kUpd, 0, 7);
            tbl.Controls.Add(updRow, 1, 7);

            card.Controls.Add(tbl);
            tbl.BringToFront();

            var logCard = CreateCard("CHANGELOG");
            var txtChange = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 8.5f), Dock = DockStyle.Fill,
                Text =
                    "v0.0.14 (Alpha) - Added GitHub Releases 'Check for Updates' (manual + optional on\r\n" +
                    "                 launch) on About page, removed cmd.exe self-updater for cleaner\r\n" +
                    "                 Windows Smart App Control / Defender reputation.\r\n" +
                    "v0.0.13 (Alpha) - 100% standalone single-EXE release (no external PowerShell scripts\r\n" +
                    "                 needed), detailed first-run Accept/Decline setup consent popup, and\r\n" +
                    "                 built-in Uninstall & Reset Defaults button in Settings.\r\n" +
                    "v0.0.12 (Alpha) - Added Lighting tab via Acer OpenRGB SDK (127.0.0.1:6742): control\r\n" +
                    "                 Keyboard, Mode Key & Cover Logo RGB effects/brightness/speed, plus\r\n" +
                    "                 Power-Mode Color Sync and Battery Eco Auto-Off.\r\n" +
                    "v0.0.11 (Alpha) - Added official ChillControl interlocking CC Frost Dial app icon (.ico)\r\n" +
                    "                 and embedded header logo.\r\n" +
                    "v0.0.10 (Alpha) - Rebranded to ChillControl, automatic cleanup of legacy PredatorColdEco\r\n" +
                    "                 task/process on upgrade, standalone self-updater.\r\n" +
                    "v0.0.9 (Alpha) - Code audit & bugfixes (config sanitization, GDI icon leak fix, built-in\r\n" +
                    "                 backup creation, live language switching), rounded cards & accent header,\r\n" +
                    "                 first-run auto-start prompt & zero-BAT self-updater.\r\n" +
                    "v0.0.8 (Alpha) - Expanded Custom->Expert tab (14 knobs: Decrease Threshold, Core Park\r\n" +
                    "                 Latency, Secondary NVMe, Wi-Fi Power, USB Suspend, Auto Brightness),\r\n" +
                    "                 80%/20% Battery Charge Alerts, PredatorSense Quick-Launch & Auto-Close.\r\n" +
                    "v0.0.7 (Alpha) - All-in-one Alpha release: 5 Themes, 9 Languages, Color-Coded Tray Icon,\r\n" +
                    "                 Tray Icon & Rich Tooltip, Mini-Widget Mode, Per-App Auto-Switcher,\r\n" +
                    "                 dGPU Wake Guard, Auto Refresh Rate (60Hz<->Max), HWiNFO64 Shared Mem,\r\n" +
                    "                 Built-In Logon Task Installer, Profile Export/Import/Reset, Battery\r\n" +
                    "                 Health & Wear, Session Power & Thermal Summary.\r\n" +
                    "v0.0.6 (Alpha) - Custom -> Expert sub-tab + Sensors & Hardware Specs popup.\r\n" +
                    "v0.0.5 (Alpha) - Universal Predator auto-detection, System/CPU Temp, zero-wake dGPU Temp.\r\n" +
                    "v0.0.4 (Alpha) - Multi-tab GUI + async dGPU D3 detection.\r\n" +
                    "v0.0.3 (Alpha) - Background telemetry thread + DPI layout fix.\r\n" +
                    "v0.0.2 (Alpha) - Standalone WinForms GUI + System Tray + 4-mode AC/DC tuning.\r\n" +
                    "v0.0.1 (Alpha) - Initial PowerShell watcher for PredatorSense FanStatus & Battery Eco."
            };
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 6) };
            wrap.Controls.Add(txtChange);
            logCard.Controls.Add(wrap);
            wrap.BringToFront();

            p.Controls.Add(card, 0, 0);
            p.Controls.Add(logCard, 0, 1);
            return p;
        }

        private void CheckForUpdates(bool silent)
        {
            if (!silent && _lblUpdateStatus != null) _lblUpdateStatus.Text = "Checking GitHub...";
            ThreadPool.QueueUserWorkItem(_ => {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                    var req = (HttpWebRequest)WebRequest.Create(RepoApiLatestUrl);
                    req.UserAgent = "ChillControl/" + AppVersion;
                    req.Timeout = 5000;
                    string json;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream()))
                        json = sr.ReadToEnd();

                    var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                    string tag = data.ContainsKey("tag_name") ? (data["tag_name"] ?? "").ToString().Trim() : "";
                    string htmlUrl = data.ContainsKey("html_url") ? (data["html_url"] ?? RepoReleasesPage).ToString() : RepoReleasesPage;
                    string body = data.ContainsKey("body") ? (data["body"] ?? "").ToString().Trim() : "";
                    string cleanTag = tag.TrimStart('v', 'V');

                    Version latestVer, currentVer;
                    if (Version.TryParse(cleanTag, out latestVer) && Version.TryParse(AppVersion, out currentVer))
                    {
                        if (latestVer > currentVer)
                        {
                            string notes = body.Length > 450 ? body.Substring(0, 450) + "..." : body;
                            if (this.IsHandleCreated) this.BeginInvoke((Action)(() => {
                                if (_lblUpdateStatus != null) { _lblUpdateStatus.ForeColor = _theme.GreenOk; _lblUpdateStatus.Text = "Update available: " + tag; }
                                var ans = MessageBox.Show(
                                    "A new version of ChillControl is available!\r\n\r\n" +
                                    "Current: v" + AppVersion + "\r\nLatest:  " + tag + "\r\n\r\n" +
                                    (string.IsNullOrEmpty(notes) ? "" : "Release Notes:\r\n" + notes + "\r\n\r\n") +
                                    "Open the GitHub Release page in your browser to download?",
                                    "ChillControl Update Available", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                                if (ans == DialogResult.Yes) { try { Process.Start(htmlUrl); } catch { } }
                            }));
                            return;
                        }
                        if (!silent && this.IsHandleCreated) this.BeginInvoke((Action)(() => {
                            if (_lblUpdateStatus != null) { _lblUpdateStatus.ForeColor = _theme.GreenOk; _lblUpdateStatus.Text = "Up to date (v" + AppVersion + ")"; }
                            MessageBox.Show("You are running the latest version of ChillControl (v" + AppVersion + ").", "Up to Date", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }));
                    }
                }
                catch (WebException wex)
                {
                    if (!silent && this.IsHandleCreated) this.BeginInvoke((Action)(() => {
                        var http = wex.Response as HttpWebResponse;
                        string err = (http != null && http.StatusCode == HttpStatusCode.NotFound)
                            ? "No public GitHub release found yet."
                            : "Unable to reach GitHub (" + wex.Message + ").";
                        if (_lblUpdateStatus != null) { _lblUpdateStatus.ForeColor = _theme.AmberWarn; _lblUpdateStatus.Text = err; }
                    }));
                }
                catch
                {
                    if (!silent && this.IsHandleCreated) this.BeginInvoke((Action)(() => {
                        if (_lblUpdateStatus != null) { _lblUpdateStatus.ForeColor = _theme.AmberWarn; _lblUpdateStatus.Text = "Update check failed."; }
                    }));
                }
            });
        }

        private void ApplyThemeToForm()
        {
            this.BackColor = _theme.BgDark;
            this.ForeColor = _theme.TextMain;
            _root.BackColor = _theme.BgDark;
            _header.BackColor = _theme.HeaderBg;
            _navBar.BackColor = _theme.BgDark;
            _lblTitle.ForeColor = _theme.Accent;
            _lblSub.ForeColor = _theme.TextMuted;
            _chkAutoSync.ForeColor = _autoSync ? _theme.GreenOk : _theme.AmberWarn;
            _chkOptBattery.ForeColor = _theme.TextMain;
            _chkAutoSyncBoot.ForeColor = _theme.TextMain;
            _chkAutoRefresh.ForeColor = _theme.TextMain;
            _chkAutoBright.ForeColor = _theme.TextMain;
            _chkBatAlerts.ForeColor = _theme.TextMain;
            _chkAutoClosePs.ForeColor = _theme.TextMain;
            _chkWakeAlert.ForeColor = _theme.TextMain;
            _chkHwinfoShm.ForeColor = _theme.TextMain;
            if (_chkUpdatesOnStart != null) _chkUpdatesOnStart.ForeColor = _theme.TextMain;
            if (_chkRgbSyncMode != null) _chkRgbSyncMode.ForeColor = _theme.TextMain;
            if (_chkRgbOffEco != null) _chkRgbOffEco.ForeColor = _theme.TextMain;
            if (_lblRgbBrightVal != null) _lblRgbBrightVal.ForeColor = _theme.TextMain;
            if (_lblRgbSpeedVal != null) _lblRgbSpeedVal.ForeColor = _theme.TextMain;
            _lblLogonStatus.ForeColor = _theme.Accent;
            _txtLog.BackColor = _theme.LogBg;
            _txtLog.ForeColor = _theme.LogFg;
            if (_lstAppRules != null) { _lstAppRules.BackColor = _theme.LogBg; _lstAppRules.ForeColor = _theme.TextMain; }

            foreach (var c in _cards) { c.BackColor = _theme.CardBg; c.Invalidate(); }
            foreach (var l in _cardTitles) l.ForeColor = _theme.Accent;
            foreach (var l in _statKeys) l.ForeColor = _theme.TextMuted;
            foreach (var l in _statVals) l.ForeColor = _theme.TextMain;
            if (_miniWidget != null && !_miniWidget.IsDisposed) _miniWidget.ApplyTheme(_theme);
            SwitchTab(_pageDash.Visible ? 0 : (_pageCustom.Visible ? 1 : (_pageLight.Visible ? 2 : (_pageApps.Visible ? 3 : (_pageSettings.Visible ? 4 : 5)))));
        }

        private void SwitchCustomSubTab(bool expert)
        {
            _pnlBasicFields.Visible  = !expert;
            _pnlExpertFields.Visible = expert;
            _btnTabBasic.BackColor  = !expert ? _theme.CardBg : _theme.HeaderBg;
            _btnTabBasic.ForeColor  = !expert ? _theme.Accent : _theme.TextMuted;
            _btnTabBasic.FlatAppearance.BorderColor = !expert ? _theme.Accent : _theme.BorderCol;
            _btnTabExpert.BackColor = expert ? _theme.CardBg : _theme.HeaderBg;
            _btnTabExpert.ForeColor = expert ? _theme.AmberWarn : _theme.TextMuted;
            _btnTabExpert.FlatAppearance.BorderColor = expert ? _theme.AmberWarn : _theme.BorderCol;
        }

        private string SelectedPresetKey() { return _cmbProfileSelect.SelectedItem.ToString().Split(' ')[0]; }

        private void LoadCustomFields()
        {
            string key = SelectedPresetKey();
            if (!_config.Presets.ContainsKey(key)) return;
            var pr = _config.Presets[key];
            _cmbCustBoost.SelectedIndex = Math.Max(0, Math.Min(3, pr.BoostMode));
            _numCustPMax.Value = Math.Max(0, Math.Min(6000, pr.PMaxMhz));
            _numCustEMax.Value = Math.Max(0, Math.Min(5000, pr.EMaxMhz));
            _cmbCustSched.SelectedIndex = (pr.SchedPolicy == 2) ? 0 : (pr.SchedPolicy == 4 ? 1 : 2);
            _numCustEpp.Value = Math.Max(0, Math.Min(100, pr.Epp));
            _cmbCustOverlay.SelectedIndex = (pr.Overlay == "Efficiency") ? 0 : (pr.Overlay == "Performance" ? 2 : 1);
            _numExpBoostPol.Value    = Math.Max(0, Math.Min(100, pr.BoostPolicy));
            _numExpMinCores.Value    = Math.Max(0, Math.Min(100, pr.MinCores));
            _numExpMaxCores.Value    = Math.Max(10, Math.Min(100, pr.MaxCores));
            _numExpIncThresh.Value   = Math.Max(5, Math.Min(100, pr.IncThreshold));
            _numExpDecThresh.Value   = Math.Max(5, Math.Min(100, pr.DecThreshold));
            _numExpParkLat.Value     = Math.Max(0, Math.Min(5000, pr.ParkLatencyMs));
            _cmbExpCooling.SelectedIndex = Math.Max(0, Math.Min(1, pr.CoolingPolicy));
            _cmbExpAspm.SelectedIndex    = Math.Max(0, Math.Min(2, pr.PcieAspm));
            _numExpNvmeIdle.Value    = Math.Max(50, Math.Min(5000, pr.NvmeIdleMs));
            _numExpNvmeSecIdle.Value = Math.Max(50, Math.Min(5000, pr.NvmeSecIdleMs));
            _cmbExpWifi.SelectedIndex    = Math.Max(0, Math.Min(3, pr.WifiPowerSave));
            _cmbExpUsb.SelectedIndex     = Math.Max(0, Math.Min(1, pr.UsbSuspend));
            _cmbExpDevIdle.SelectedIndex = Math.Max(0, Math.Min(1, pr.DeviceIdle));
            _numExpBright.Value      = Math.Max(10, Math.Min(100, pr.BrightnessPct));
            _lblCustSaved.Text = "";
        }

        private void SaveAndApplyCustom()
        {
            string key = SelectedPresetKey();
            var pr = _config.Presets[key];
            pr.BoostMode = _cmbCustBoost.SelectedIndex;
            pr.PMaxMhz = (int)_numCustPMax.Value;
            pr.EMaxMhz = (int)_numCustEMax.Value;
            pr.SchedPolicy = (_cmbCustSched.SelectedIndex == 0) ? 2 : (_cmbCustSched.SelectedIndex == 1 ? 4 : 5);
            pr.Epp = (int)_numCustEpp.Value;
            pr.Overlay = (_cmbCustOverlay.SelectedIndex == 0) ? "Efficiency" : (_cmbCustOverlay.SelectedIndex == 2 ? "Performance" : "Balanced");
            pr.BoostPolicy   = (int)_numExpBoostPol.Value;
            pr.MinCores      = (int)_numExpMinCores.Value;
            pr.MaxCores      = (int)_numExpMaxCores.Value;
            pr.IncThreshold  = (int)_numExpIncThresh.Value;
            pr.DecThreshold  = (int)_numExpDecThresh.Value;
            pr.ParkLatencyMs = (int)_numExpParkLat.Value;
            pr.CoolingPolicy = _cmbExpCooling.SelectedIndex;
            pr.PcieAspm      = _cmbExpAspm.SelectedIndex;
            pr.NvmeIdleMs    = (int)_numExpNvmeIdle.Value;
            pr.NvmeSecIdleMs = (int)_numExpNvmeSecIdle.Value;
            pr.WifiPowerSave = _cmbExpWifi.SelectedIndex;
            pr.UsbSuspend    = _cmbExpUsb.SelectedIndex;
            pr.DeviceIdle    = _cmbExpDevIdle.SelectedIndex;
            pr.BrightnessPct = (int)_numExpBright.Value;
            SaveConfig();
            _lastAppliedKey = null;
            _forceRefresh = true;
            _lblCustSaved.Text = "Saved & applied!";
            AppendLog("[Custom] Updated '" + pr.Name + "' (" + pr.PMaxMhz + "/" + pr.EMaxMhz + " MHz).");
        }

        private void ExportProfiles()
        {
            using (var dlg = new SaveFileDialog { Filter = "JSON Files|*.json", FileName = "ChillControl_Profiles.json" })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    File.WriteAllText(dlg.FileName, new JavaScriptSerializer().Serialize(_config.Presets));
                    _lblCustSaved.Text = "Exported!";
                }
            }
        }

        private void ImportProfiles()
        {
            using (var dlg = new OpenFileDialog { Filter = "JSON Files|*.json" })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        var imported = new JavaScriptSerializer().Deserialize<Dictionary<string, ModePreset>>(File.ReadAllText(dlg.FileName));
                        if (imported != null && imported.Count >= 4)
                        {
                            _config.Presets = imported;
                            SaveConfig();
                            LoadCustomFields();
                            _lastAppliedKey = null;
                            _forceRefresh = true;
                            _lblCustSaved.Text = "Imported & applied!";
                        }
                    }
                    catch { _lblCustSaved.Text = "Invalid JSON."; }
                }
            }
        }

        private void ResetProfilesToDefault()
        {
            _config.Presets = CreateDefaultConfig().Presets;
            SaveConfig();
            LoadCustomFields();
            _lastAppliedKey = null;
            _forceRefresh = true;
            _lblCustSaved.Text = "Profiles reset to defaults!";
        }

        private void ShowSensorsPopup()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Model: " + _modelName + (string.IsNullOrEmpty(_systemFamily) ? "" : " (" + _systemFamily + ")"));
            sb.AppendLine("BIOS: " + _biosVersion + "   |   RAM: " + _ramInfo);
            sb.AppendLine("CPU: " + _cpuName);
            sb.AppendLine("dGPU: " + _gpuName);
            sb.AppendLine("Display Refresh: " + HardwareInterop.GetCurrentRefreshRate() + " Hz (Max: " + _maxRefreshHz + " Hz)");
            sb.AppendLine("Active Power Scheme: " + _schemeGuid);
            sb.AppendLine("");
            sb.AppendLine("Windows Thermal Zones (ACPI):");
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\cimv2", "SELECT Name, HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
                    foreach (ManagementObject o in s.Get())
                        sb.AppendLine("  " + o["Name"] + ": " + string.Format("{0:F1} °C", (Convert.ToDouble(o["HighPrecisionTemperature"]) / 10.0) - 273.15));
            }
            catch { sb.AppendLine("  Unavailable"); }
            string hw = HardwareInterop.TryReadHwinfoSummary();
            if (!string.IsNullOrEmpty(hw)) { sb.AppendLine(""); sb.AppendLine("HWiNFO64 Shared Memory: " + hw); }
            MessageBox.Show(sb.ToString(), "Sensors & Hardware Specs", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void StopDgpuWakersPrompt()
        {
            if (string.IsNullOrEmpty(_cachedNvapi) || _cachedNvapi == "None")
            {
                MessageBox.Show("No NVAPI processes detected.", "dGPU Wake Guard", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var res = MessageBox.Show("Processes holding NVAPI/CUDA:\r\n" + _cachedNvapi + "\r\n\r\nClose non-essential user apps (like Steam, Epic, Plex, Browser helpers) to let the dGPU sleep? (System services & PredatorSense are skipped.)", "dGPU Wake Guard", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res == DialogResult.Yes)
            {
                string[] skip = { "explorer", "predatorsense", "nvdisplay.container", "acerhardwareservice", "acersysmonitorservice", "dwm" };
                foreach (string name in _cachedNvapi.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string clean = name.Trim().ToLowerInvariant();
                    if (Array.IndexOf(skip, clean) >= 0) continue;
                    foreach (var p in Process.GetProcessesByName(name.Trim())) { try { p.Kill(); } catch { } }
                    AppendLog("[WakeGuard] Closed process: " + name.Trim());
                }
                _forceRefresh = true;
            }
        }

        private void ToggleMiniWidget()
        {
            if (_miniWidget == null || _miniWidget.IsDisposed)
            {
                _miniWidget = new MiniWidgetForm(_theme, ShowDashboard);
                _miniWidget.Show();
            }
            else if (_miniWidget.Visible) _miniWidget.Hide();
            else _miniWidget.Show();
        }

        private ComboBox MakeDarkCombo(string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = HeaderBgCol(), ForeColor = _theme.TextMain, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat };
            c.Items.AddRange(items);
            return c;
        }
        private Color HeaderBgCol() { return _theme != null ? _theme.HeaderBg : Color.FromArgb(22, 25, 33); }
        private NumericUpDown MakeDarkNum(int min, int max, int inc) { return new NumericUpDown { Minimum = min, Maximum = max, Increment = inc, BackColor = HeaderBgCol(), ForeColor = _theme.TextMain, Width = 120, Anchor = AnchorStyles.Left }; }

        private void AddFormRow(TableLayoutPanel tbl, string label, Control ctrl, int row)
        {
            var l = new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            _statKeys.Add(l);
            tbl.Controls.Add(l, 0, row);
            tbl.Controls.Add(ctrl, 1, row);
        }

        private void RefreshLocalizedTexts()
        {
            _navDash.Text     = L10n.T("nav_dash");
            _navCustom.Text   = L10n.T("nav_custom");
            _navLight.Text    = L10n.T("nav_light");
            _navApps.Text     = L10n.T("nav_apps");
            _navSettings.Text = L10n.T("nav_settings");
            _navAbout.Text    = L10n.T("nav_about");
            _chkAutoSync.Text = L10n.T("auto_sync");
        }

        private Panel CreateCard(string titleText)
        {
            var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 28, 8, 6), Margin = new Padding(0, 0, 0, 10) };
            p.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                using (var path = RoundedRect(rect, 8))
                using (var bg = new SolidBrush(_theme.CardBg))
                using (var pen = new Pen(_theme.BorderCol, 1f))
                {
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(pen, path);
                }
            };
            var lbl = new Label { Text = titleText, Font = new Font("Segoe UI Semibold", 8.5f), Location = new Point(12, 7), AutoSize = true, UseMnemonic = false, BackColor = Color.Transparent };
            p.Controls.Add(lbl);
            _cards.Add(p);
            _cardTitles.Add(lbl);
            return p;
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private Label AddStatRow(TableLayoutPanel tbl, string name, int row)
        {
            var k = new Label { Text = name, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            var v = new Label { Text = "...", Font = new Font("Segoe UI Semibold", 9.5f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            _statKeys.Add(k);
            _statVals.Add(v);
            tbl.Controls.Add(k, 0, row);
            tbl.Controls.Add(v, 1, row);
            return v;
        }

        private Button MakeBtn(string text, Color accent, EventHandler onClick)
        {
            var btn = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(4), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(36, 41, 54), ForeColor = accent, Font = new Font("Segoe UI Semibold", 8.5f), Cursor = Cursors.Hand, UseMnemonic = false };
            btn.FlatAppearance.BorderColor = accent;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(50, 58, 76);
            btn.Click += onClick;
            return btn;
        }

        private void BuildTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open Dashboard", null, (s, e) => ShowDashboard());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Toggle Mini-Widget", null, (s, e) => ToggleMiniWidget());
            menu.Items.Add("Force Cold Eco", null, (s, e) => ForceMode(2));
            menu.Items.Add("Force Cool Daily (Balanced)", null, (s, e) => ForceMode(0));
            menu.Items.Add("Force Cool Gaming (Perf)", null, (s, e) => ForceMode(3));
            menu.Items.Add("Force Turbo (Uncapped)", null, (s, e) => ForceMode(4));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Resume Auto-Sync", null, (s, e) => { _chkAutoSync.Checked = true; });
            menu.Items.Add("Exit", null, (s, e) => { _running = false; _allowClose = true; _trayIcon.Visible = false; Application.Exit(); });

            _currentTrayIcon = CreateBadgeIcon(_theme.Accent, out _currentTrayHicon);
            _trayIcon = new NotifyIcon { Icon = _currentTrayIcon, Text = "ChillControl v" + AppVersion, ContextMenuStrip = menu, Visible = true };
            _trayIcon.DoubleClick += (s, e) => ShowDashboard();
        }

        private void UpdateTrayBadge(int mode)
        {
            if (mode == _currentTrayMode) return;
            _currentTrayMode = mode;
            Color c = _theme.Accent;
            if (mode == 0 || mode == 5) c = Color.FromArgb(88, 166, 255);
            else if (mode == 3) c = _theme.AmberWarn;
            else if (mode == 4) c = Color.FromArgb(248, 81, 73);

            IntPtr newHicon;
            var newIcon = CreateBadgeIcon(c, out newHicon);
            var oldIcon = _currentTrayIcon;
            var oldHicon = _currentTrayHicon;
            _currentTrayIcon = newIcon;
            _currentTrayHicon = newHicon;
            _trayIcon.Icon = newIcon;
            if (oldIcon != null) oldIcon.Dispose();
            if (oldHicon != IntPtr.Zero) HardwareInterop.DestroyIcon(oldHicon);
        }

        private void ShowDashboard()
        {
            this.Visible = true;
            this.ShowInTaskbar = true;
            this.WindowState = FormWindowState.Normal;
            this.Activate();
            _forceRefresh = true;
        }

        private Icon CreateBadgeIcon(Color c)
        {
            IntPtr h;
            return CreateBadgeIcon(c, out h);
        }

        private Icon CreateBadgeIcon(Color c, out IntPtr hIcon)
        {
            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, 1, 1, 14, 14);
                using (var p = new Pen(Color.White, 1.5f)) g.DrawEllipse(p, 1, 1, 13, 13);
                hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        private void ForceMode(int fanStatus)
        {
            _chkAutoSync.Checked = false;
            ThreadPool.QueueUserWorkItem(_ => {
                if (IsOnAC()) ApplyAcProfile(fanStatus, "");
                else ApplyDcProfile(fanStatus);
                _forceRefresh = true;
            });
        }

        private AppRule FindMatchingAppRule()
        {
            if (_config.AppRules == null || _config.AppRules.Count == 0) return null;
            foreach (var rule in _config.AppRules)
            {
                try { if (Process.GetProcessesByName(rule.ProcessName).Length > 0) return rule; } catch { }
            }
            return null;
        }

        private void BackgroundLoop()
        {
            while (_running)
            {
                try
                {
                    bool onAc = IsOnAC();
                    int? fan = GetQaFanStatus();
                    var appRule = FindMatchingAppRule();
                    int effectiveFan = appRule != null ? appRule.TargetFanStatus : (fan ?? 0);
                    string ruleTag = appRule != null ? appRule.ProcessName : "";

                    if (_autoSync && (fan.HasValue || appRule != null))
                    {
                        string key = onAc + "|" + effectiveFan + "|" + ruleTag;
                        if (key != _lastAppliedKey)
                        {
                            if (onAc) ApplyAcProfile(effectiveFan, ruleTag);
                            else if (_config.OptimizeBatteryEco) ApplyDcProfile(effectiveFan);
                            _lastAppliedKey = key;
                            _forceRefresh = true;
                        }
                    }

                    bool needUi = (this.Visible && _pageDash.Visible) || (_miniWidget != null && _miniWidget.Visible) || _forceRefresh;
                    if (needUi || _config.WakeGuardAlert)
                    {
                        _forceRefresh = false;
                        var snap = CollectTelemetry(onAc, effectiveFan, ruleTag);
                        if (this.IsHandleCreated && !this.IsDisposed)
                            this.BeginInvoke((Action)(() => ApplySnapshotToUI(snap)));
                    }
                }
                catch { }

                int ticks = Math.Max(1, _config.PollIntervalSec) * 10;
                for (int i = 0; i < ticks && _running; i++) { if (_forceRefresh) break; Thread.Sleep(100); }
            }
        }

        private TelemetrySnapshot CollectTelemetry(bool onAc, int? fan, string ruleTag)
        {
            var snap = new TelemetrySnapshot
            {
                OnAC = onAc,
                BatteryPct = (int)(SystemInformation.PowerStatus.BatteryLifePercent * 100),
                FanStatus = fan,
                ActiveAppRule = ruleTag
            };

            double? batW;
            snap.BatteryRate = GetBatteryRateString(out batW);
            snap.BatteryWattsNum = batW;
            if ((DateTime.UtcNow - _lastBatHealthCheck).TotalSeconds >= 30)
            {
                _cachedBatHealth = HardwareInterop.GetBatteryHealthString(snap.BatteryPct);
                _lastBatHealthCheck = DateTime.UtcNow;
            }
            snap.BatteryHealth = _cachedBatHealth;

            double? tNum;
            snap.CpuTemp = GetSystemThermalZoneTemp(out tNum);
            snap.CpuTempNum = tNum;
            if (_config.EnableHwinfoShm)
            {
                string hw = HardwareInterop.TryReadHwinfoSummary();
                if (!string.IsNullOrEmpty(hw)) snap.HwinfoExtra = " (" + hw + ")";
            }

            if (fan == 2) snap.ModeName = "Quiet (Cold Eco)";
            else if (fan == 0) snap.ModeName = "Balanced (Cool Daily)";
            else if (fan == 3) snap.ModeName = "Performance (Cool Gaming)";
            else if (fan == 4) snap.ModeName = "Turbo (Full Uncapped)";
            else if (fan == 5) snap.ModeName = onAc ? "Balanced (post-Battery)" : "Eco (Battery)";
            else snap.ModeName = "Manual";

            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes"))
            {
                string ov = key != null ? (key.GetValue(onAc ? "ActiveOverlayAcPowerScheme" : "ActiveOverlayDcPowerScheme") as string ?? "") : "";
                if (ov.Contains("961cc777")) snap.OverlayName = "Best Power Efficiency";
                else if (ov.Contains("ded574b5")) snap.OverlayName = "Best Performance";
                else snap.OverlayName = "Balanced (Default)";
            }

            string procDump = HardwareInterop.RunProcessOutput("powercfg.exe", "/qh " + _schemeGuid + " " + SubProc);
            int? boost = ParsePowerValue(procDump, "be337238-0d82-4146-a960-4f3749d470c7", onAc);
            string[] boostNames = { "Disabled (0)", "Enabled (1)", "Aggressive (2)", "Efficient Enabled (3)" };
            snap.CpuBoostText = (boost.HasValue && boost.Value >= 0 && boost.Value < boostNames.Length) ? boostNames[boost.Value] : "?";

            int? pmax = ParsePowerValue(procDump, "75b0ae3f-bce0-45a7-8c89-c9611c25e100", onAc);
            int? emax = ParsePowerValue(procDump, "75b0ae3f-bce0-45a7-8c89-c9611c25e101", onAc);
            snap.FreqText = ((pmax == 0 || !pmax.HasValue) ? "Unlimited" : pmax + " MHz") + " / " + ((emax == 0 || !emax.HasValue) ? "Unlimited" : emax + " MHz");

            int? sched = ParsePowerValue(procDump, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", onAc);
            snap.SchedText = sched == 4 ? "Prefer E-cores (4)" : (sched == 2 ? "Prefer P-cores (2)" : "Auto (" + sched + ")");

            if ((DateTime.UtcNow - _lastGpuCheck).TotalSeconds >= 4)
            {
                _cachedGpuState = GetDgpuStateBackground();
                _cachedGpuTemp = _cachedGpuState.StartsWith("D0") ? GetDgpuTempWhileAwake() : (_cachedGpuState.StartsWith("D3") ? "0W (Asleep)" : "N/A");
                _lastGpuCheck = DateTime.UtcNow;
            }
            snap.GpuState = _cachedGpuState;
            snap.GpuTemp = _cachedGpuTemp;

            if ((DateTime.UtcNow - _lastNvapiCheck).TotalSeconds >= 6)
            {
                _cachedNvapi = GetNvapiProcesses();
                _lastNvapiCheck = DateTime.UtcNow;
            }
            snap.NvapiProcs = _cachedNvapi;

            // Session stats (#12)
            _statTotalSamples++;
            if (snap.GpuState.StartsWith("D3")) _statD3Samples++;
            if (snap.CpuTempNum.HasValue)
            {
                _statTempSum += snap.CpuTempNum.Value;
                _statTempCount++;
                if (snap.CpuTempNum.Value < _statTempMin) _statTempMin = snap.CpuTempNum.Value;
                if (snap.CpuTempNum.Value > _statTempMax) _statTempMax = snap.CpuTempNum.Value;
            }
            if (snap.BatteryWattsNum.HasValue && snap.BatteryWattsNum.Value > 0)
            {
                _statWattSum += snap.BatteryWattsNum.Value;
                _statWattCount++;
            }
            double d3Pct = _statTotalSamples > 0 ? (_statD3Samples * 100.0 / _statTotalSamples) : 0;
            string tAvg = _statTempCount > 0 ? string.Format("{0:F0}°C (min {1:F0}/max {2:F0})", _statTempSum / _statTempCount, _statTempMin, _statTempMax) : "...";
            string wAvg = _statWattCount > 0 ? string.Format(" | Avg Drain: {0:F1}W", _statWattSum / _statWattCount) : "";
            snap.SessionSummary = string.Format("dGPU D3: {0:F0}% | Avg Temp: {1}{2}", d3Pct, tAvg, wAvg);

            if (File.Exists(_logPath))
            {
                var lines = File.ReadAllLines(_logPath);
                int start = Math.Max(0, lines.Length - 20);
                var sb = new StringBuilder();
                for (int i = start; i < lines.Length; i++) sb.AppendLine(lines[i]);
                snap.LogTail = sb.ToString();
            }
            return snap;
        }

        private void ApplySnapshotToUI(TelemetrySnapshot s)
        {
            UpdateTrayBadge(s.FanStatus ?? 0);
            string tip = string.Format("ChillControl v{0}\n{1} | {2}\nGPU: {3}", AppVersion, s.ModeName, s.CpuTemp, s.GpuState);
            _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            if (_miniWidget != null && _miniWidget.Visible)
                _miniWidget.UpdateSummary(s.ModeName, s.CpuTemp, s.BatteryRate, s.GpuState.StartsWith("D3") ? "D3 0W" : s.GpuTemp);

            if (_config.WakeGuardAlert && (s.FanStatus == 2 || !s.OnAC) && s.GpuState.StartsWith("D0"))
            {
                if (!_wakeAlertSent)
                {
                    _wakeAlertSent = true;
                    _trayIcon.ShowBalloonTip(3000, "dGPU Wake Alert", "RTX/dGPU woke to D0 while in Eco! NVAPI: " + s.NvapiProcs, ToolTipIcon.Warning);
                }
            }
            else _wakeAlertSent = false;

            if (_config.BatteryChargeAlerts)
            {
                if (s.OnAC && s.BatteryPct >= 80)
                {
                    if (!_bat80AlertSent) { _bat80AlertSent = true; _trayIcon.ShowBalloonTip(3500, "Battery at " + s.BatteryPct + "%", "Reached 80% target—you can unplug or enable smart charging.", ToolTipIcon.Info); }
                }
                else if (s.BatteryPct < 75) _bat80AlertSent = false;

                if (!s.OnAC && s.BatteryPct <= 20)
                {
                    if (!_bat20AlertSent) { _bat20AlertSent = true; _trayIcon.ShowBalloonTip(3500, "Low Battery (" + s.BatteryPct + "%)", "Consider plugging in soon.", ToolTipIcon.Warning); }
                }
                else if (s.BatteryPct > 25) _bat20AlertSent = false;
            }

            if (_config.AutoClosePredatorSense && _psOpenedAt != DateTime.MinValue && (DateTime.UtcNow - _psOpenedAt).TotalSeconds >= 60)
            {
                _psOpenedAt = DateTime.MinValue;
                foreach (var p in Process.GetProcessesByName("PredatorSense")) { try { p.Kill(); } catch { } }
                AppendLog("[Helper] Auto-closed PredatorSense UI after 60s to protect dGPU D3 sleep.");
            }

            if (!this.Visible) return;

            _lblPowerSource.Text = (s.OnAC ? "AC (Plugged In)" : "Battery (DC)") + "  —  " + s.BatteryPct + "%";
            _lblPowerSource.ForeColor = s.OnAC ? _theme.Accent : _theme.GreenOk;
            _lblBatteryWatts.Text = s.BatteryRate + "  |  " + s.BatteryHealth;
            _lblPredatorMode.Text = s.ModeName + (!string.IsNullOrEmpty(s.ActiveAppRule) ? " [App: " + s.ActiveAppRule + "]" : "");
            _lblOverlay.Text = s.OverlayName;
            _lblCpuTemp.Text = s.CpuTemp + s.HwinfoExtra;
            _lblCpuBoost.Text = s.CpuBoostText;
            _lblMaxFreq.Text = s.FreqText;
            _lblSchedPolicy.Text = s.SchedText;
            _lblGpuState.Text = s.GpuState + "  |  " + s.GpuTemp;
            _lblGpuState.ForeColor = s.GpuState.StartsWith("D3") ? _theme.GreenOk : _theme.AmberWarn;
            _lblNvapi.Text = s.NvapiProcs;
            _lblSession.Text = s.SessionSummary;

            if (_txtLog.Text != s.LogTail)
            {
                _txtLog.Text = s.LogTail;
                _txtLog.SelectionStart = _txtLog.TextLength;
                _txtLog.ScrollToCaret();
            }
        }

        private bool IsOnAC() { return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online; }

        private int? GetQaFanStatus()
        {
            if (!File.Exists(QaSettingsPath)) return null;
            var m = Regex.Match(File.ReadAllText(QaSettingsPath), @"""FanStatus""\s*:\s*(\d+)");
            return m.Success ? (int?)int.Parse(m.Groups[1].Value) : null;
        }

        private int? ParsePowerValue(string procDump, string settingGuid, bool onAc)
        {
            int idx = procDump.IndexOf(settingGuid, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            string slice = procDump.Substring(idx, Math.Min(900, procDump.Length - idx));
            string pat = onAc ? @"Current AC Power Setting Index:\s+0x([0-9a-fA-F]+)" : @"Current DC Power Setting Index:\s+0x([0-9a-fA-F]+)";
            var m = Regex.Match(slice, pat);
            return m.Success ? (int?)Convert.ToInt32(m.Groups[1].Value, 16) : null;
        }

        private Guid OverlayFromName(string name)
        {
            if (name == "Efficiency") return OverlayEfficiency;
            if (name == "Performance") return OverlayPerf;
            return OverlayBalanced;
        }

        private void SetOverlay(Guid g) { try { HardwareInterop.PowerSetActiveOverlayScheme(ref g); } catch { } }

        private void ApplyAcProfile(int fanStatus, string ruleTag)
        {
            string key = (fanStatus == 5) ? "0" : fanStatus.ToString();
            if (!_config.Presets.ContainsKey(key)) key = "0";
            var pr = _config.Presets[key];

            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " be337238-0d82-4146-a960-4f3749d470c7 " + pr.BoostMode);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 75b0ae3f-bce0-45a7-8c89-c9611c25e100 " + pr.PMaxMhz);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 75b0ae3f-bce0-45a7-8c89-c9611c25e101 " + pr.EMaxMhz);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 75b0ae3f-bce0-45a7-8c89-c9611c25e102 " + pr.EMaxMhz);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 93b8b6dc-0698-4d1c-9ee4-0644e900c85d " + pr.SchedPolicy);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 " + pr.Epp);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 45bcc044-d885-43e2-8605-ee0ec6e96b59 " + pr.BoostPolicy);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 0cc5b647-c1df-4637-891a-dec35c318583 " + pr.MinCores);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " ea062031-0e34-4ff1-9b6d-eb1059334028 " + pr.MaxCores);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 06cadf0e-64ed-448a-8927-ce7bf90eb35d " + pr.IncThreshold);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 12a0ab44-fe28-4fa9-b3bd-4b64f44960a6 " + pr.DecThreshold);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 97cfac41-2217-47eb-992d-618b1977c907 " + pr.ParkLatencyMs);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubProc + " 94d3a615-a899-4ac5-ae2b-e4d8f634367f " + pr.CoolingPolicy);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubPcie + " ee12f906-d277-404b-b6da-e5fa1a576df5 " + pr.PcieAspm);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubDisk + " d639518a-e56d-4345-8af2-b9f32fb26109 " + pr.NvmeIdleMs);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubDisk + " d3d55efd-c1ff-424e-9dc3-441be7833010 " + pr.NvmeSecIdleMs);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubWifi + " 12bbebe6-58d6-4636-95bb-3217ef867c1a " + pr.WifiPowerSave);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubUsb  + " 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 " + pr.UsbSuspend);
            HardwareInterop.RunPowerCfg("/setacvalueindex " + _schemeGuid + " " + SubNone + " 4faab71a-92e5-4726-b531-224559672d19 " + pr.DeviceIdle);

            HardwareInterop.RunPowerCfg("/setactive " + _schemeGuid);
            SetOverlay(OverlayFromName(pr.Overlay));

            if (_config.AutoRefreshRate)
            {
                if (key == "2") HardwareInterop.SetRefreshRate(60);
                else if (key == "3" || key == "4") HardwareInterop.SetRefreshRate(_maxRefreshHz);
            }
            if (_config.AutoBrightness) HardwareInterop.SetMonitorBrightness(pr.BrightnessPct);
            if (_config.SyncRgbWithMode)
            {
                Color mc = Color.FromArgb(59, 130, 246); // Balanced Blue
                if (key == "2") mc = Color.FromArgb(0, 195, 227);       // Cold Eco Cyan
                else if (key == "3") mc = Color.FromArgb(245, 166, 35); // Cool Gaming Amber
                else if (key == "4") mc = Color.FromArgb(250, 18, 48);  // Turbo Red
                ThreadPool.QueueUserWorkItem(_ => { try { OpenRgbClient.SetStaticAll(mc, 100, false); } catch { } });
            }
            AppendLog("[GUI] Applied AC: " + pr.Name + (string.IsNullOrEmpty(ruleTag) ? "" : " (App: " + ruleTag + ")"));
        }

        private void ApplyDcProfile(int fanStatus)
        {
            if (fanStatus == 5 || fanStatus == 2)
            {
                var pr = _config.Presets["DC"];
                HardwareInterop.RunPowerCfg("/setdcvalueindex " + _schemeGuid + " " + SubProc + " be337238-0d82-4146-a960-4f3749d470c7 " + pr.BoostMode);
                HardwareInterop.RunPowerCfg("/setdcvalueindex " + _schemeGuid + " " + SubProc + " 75b0ae3f-bce0-45a7-8c89-c9611c25e100 " + pr.PMaxMhz);
                HardwareInterop.RunPowerCfg("/setdcvalueindex " + _schemeGuid + " " + SubProc + " 75b0ae3f-bce0-45a7-8c89-c9611c25e101 " + pr.EMaxMhz);
                HardwareInterop.RunPowerCfg("/setdcvalueindex " + _schemeGuid + " " + SubProc + " 75b0ae3f-bce0-45a7-8c89-c9611c25e102 " + pr.EMaxMhz);
                HardwareInterop.RunPowerCfg("/setdcvalueindex " + _schemeGuid + " " + SubProc + " 93b8b6dc-0698-4d1c-9ee4-0644e900c85d " + pr.SchedPolicy);
                HardwareInterop.RunPowerCfg("/setdcvalueindex " + _schemeGuid + " " + SubProc + " 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 " + pr.Epp);
                HardwareInterop.RunPowerCfg("/setactive " + _schemeGuid);
                SetOverlay(OverlayFromName(pr.Overlay));
                if (_config.AutoRefreshRate) HardwareInterop.SetRefreshRate(60);
                if (_config.AutoBrightness) HardwareInterop.SetMonitorBrightness(pr.BrightnessPct);
                if (_config.RgbOffOnBatteryEco) ThreadPool.QueueUserWorkItem(_ => { try { OpenRgbClient.SetBrightnessAll(0); } catch { } });
                AppendLog("[GUI] Applied DC: " + pr.Name);
            }
            else
            {
                RestoreFromBackup(_dcBackupPath, true);
                HardwareInterop.RunPowerCfg("/setactive " + _schemeGuid);
                SetOverlay(OverlayBalanced);
                AppendLog("[GUI] Restored DC defaults.");
            }
        }

        private void RestoreAllDefaults()
        {
            RestoreFromBackup(_acBackupPath, false);
            RestoreFromBackup(_dcBackupPath, true);
            HardwareInterop.RunPowerCfg("/setactive " + _schemeGuid);
            SetOverlay(OverlayBalanced);
            AppendLog("[GUI] Restored original AC and DC defaults from backup.");
        }

        private void RestoreFromBackup(string path, bool isDc)
        {
            if (!File.Exists(path)) return;
            try
            {
                var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
                if (root != null && root.ContainsKey("Settings"))
                {
                    var settings = root["Settings"] as Dictionary<string, object>;
                    if (settings != null)
                        foreach (var kv in settings)
                        {
                            var parts = kv.Key.Split('|');
                            if (parts.Length == 2)
                                HardwareInterop.RunPowerCfg((isDc ? "/setdcvalueindex " : "/setacvalueindex ") + _schemeGuid + " " + parts[0] + " " + parts[1] + " " + kv.Value);
                        }
                }
            }
            catch { }
        }

        private string GetSystemThermalZoneTemp(out double? celsius)
        {
            celsius = null;
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\cimv2", "SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        double raw = Convert.ToDouble(obj["HighPrecisionTemperature"]);
                        if (raw > 2000) { celsius = (raw / 10.0) - 273.15; return string.Format("{0:F1} °C", celsius.Value); }
                    }
            }
            catch { }
            return "Unavailable";
        }

        private string GetBatteryRateString(out double? watts)
        {
            watts = null;
            try
            {
                using (var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT Charging, Discharging, ChargeRate, DischargeRate FROM BatteryStatus"))
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        bool chg = Convert.ToBoolean(obj["Charging"]);
                        bool dchg = Convert.ToBoolean(obj["Discharging"]);
                        double cr = Convert.ToDouble(obj["ChargeRate"]) / 1000.0;
                        double dr = Convert.ToDouble(obj["DischargeRate"]) / 1000.0;
                        if (dchg && dr > 0) { watts = dr; return string.Format("-{0:F1} W", dr); }
                        if (chg && cr > 0) return string.Format("+{0:F1} W", cr);
                        return "0.0 W (Idle)";
                    }
            }
            catch { }
            return "Unavailable";
        }

        private string GetDgpuStateBackground()
        {
            if (string.IsNullOrEmpty(_dgpuInstanceId)) return "No dGPU";
            try
            {
                string res = HardwareInterop.RunProcessOutput("powershell.exe", "-NoProfile -Command \"(Get-PnpDeviceProperty -InstanceId '" + _dgpuInstanceId + "' -KeyName 'DEVPKEY_Device_PowerData').Data[4]\"").Trim();
                if (res == "4") return "D3 (Asleep / 0W)";
                if (res == "1") return "D0 (Awake)";
                if (!string.IsNullOrEmpty(res)) return "D-State (" + res + ")";
            }
            catch { }
            return "Unknown";
        }

        private string GetDgpuTempWhileAwake()
        {
            try
            {
                string res = HardwareInterop.RunProcessOutput("nvidia-smi.exe", "--query-gpu=temperature.gpu --format=csv,noheader,nounits").Trim();
                int t;
                if (int.TryParse(res, out t)) return t + " °C (Awake)";
            }
            catch { }
            return "Unavailable";
        }

        private string GetNvapiProcesses()
        {
            var list = new List<string>();
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    foreach (ProcessModule mod in proc.Modules)
                    {
                        string n = mod.ModuleName.ToLowerInvariant();
                        if (n.Contains("nvapi") || n.Contains("nvcuda"))
                        { if (!list.Contains(proc.ProcessName)) list.Add(proc.ProcessName); break; }
                    }
                }
                catch { }
            }
            return list.Count > 0 ? string.Join(", ", list.ToArray()) : "None";
        }

        private void AppendLog(string msg)
        {
            try { File.AppendAllText(_logPath, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + msg + Environment.NewLine); }
            catch { }
        }
    }
}
