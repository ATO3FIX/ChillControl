using System;
using System.Collections.Generic;
using System.Drawing;

namespace PredatorColdEcoApp
{
    public class ModePreset
    {
        public string Name;
        public int BoostMode;     // 0=Disabled, 1=Enabled, 2=Aggressive, 3=Efficient
        public int PMaxMhz;       // 0=Unlimited
        public int EMaxMhz;       // 0=Unlimited
        public int SchedPolicy;   // 2=Prefer P, 4=Prefer E, 5=Auto
        public int Epp;           // 0..100
        public string Overlay;    // "Efficiency", "Balanced", "Performance"
        public int BoostPolicy = 60;
        public int MinCores = 10;
        public int MaxCores = 100;
        public int IncThreshold = 30;
        public int DecThreshold = 10;
        public int ParkLatencyMs = 10;
        public int CoolingPolicy = 1;
        public int PcieAspm = 2;
        public int NvmeIdleMs = 200;
        public int NvmeSecIdleMs = 2000;
        public int DeviceIdle = 0;
        public int WifiPowerSave = 0;
        public int UsbSuspend = 1;
        public int BrightnessPct = 75;
    }

    public class AppRule
    {
        public string ProcessName; // e.g. "cyberpunk2077" (without .exe)
        public int TargetFanStatus; // 3=Performance, 4=Turbo, 2=Cold Eco
    }

    public class AppConfig
    {
        public int PollIntervalSec = 2;
        public bool OptimizeBatteryEco = true;
        public bool AutoSyncOnStart = true;
        public string Theme = "PredatorCyan";
        public string Language = "auto";
        public bool AutoRefreshRate = false;
        public bool AutoBrightness = false;
        public bool BatteryChargeAlerts = true;
        public bool AutoClosePredatorSense = false;
        public bool WakeGuardAlert = false;
        public bool EnableHwinfoShm = true;
        public bool SyncRgbWithMode = false;
        public bool RgbOffOnBatteryEco = false;
        public bool FirstRunPrompted = false;
        public bool CheckUpdatesOnStart = true;
        public List<AppRule> AppRules = new List<AppRule>();
        public Dictionary<string, ModePreset> Presets = new Dictionary<string, ModePreset>();
    }

    internal class TelemetrySnapshot
    {
        public bool OnAC;
        public int BatteryPct;
        public string BatteryRate = "...";
        public double? BatteryWattsNum;
        public string BatteryHealth = "...";
        public int? FanStatus;
        public string ModeName = "...";
        public string ActiveAppRule = "";
        public string OverlayName = "...";
        public string CpuTemp = "...";
        public double? CpuTempNum;
        public string HwinfoExtra = "";
        public string CpuBoostText = "...";
        public string FreqText = "...";
        public string SchedText = "...";
        public string RefreshText = "...";
        public string GpuState = "...";
        public string GpuTemp = "...";
        public string NvapiProcs = "...";
        public string SessionSummary = "...";
        public string LogTail = "";
    }

    public class ThemePalette
    {
        public string Id;
        public string DisplayName;
        public Color BgDark;
        public Color HeaderBg;
        public Color CardBg;
        public Color BorderCol;
        public Color Accent;
        public Color TextMain;
        public Color TextMuted;
        public Color GreenOk;
        public Color AmberWarn;
        public Color LogBg;
        public Color LogFg;

        public static ThemePalette Get(string id)
        {
            if (id == "PredatorCrimson")
            {
                return new ThemePalette
                {
                    Id = id, DisplayName = "Predator Crimson",
                    BgDark = Color.FromArgb(18, 14, 18), HeaderBg = Color.FromArgb(26, 20, 24),
                    CardBg = Color.FromArgb(36, 26, 32), BorderCol = Color.FromArgb(72, 42, 52),
                    Accent = Color.FromArgb(248, 72, 88), TextMain = Color.FromArgb(244, 238, 240),
                    TextMuted = Color.FromArgb(172, 148, 156), GreenOk = Color.FromArgb(62, 207, 142),
                    AmberWarn = Color.FromArgb(245, 166, 35), LogBg = Color.FromArgb(16, 12, 16), LogFg = Color.FromArgb(220, 195, 202)
                };
            }
            if (id == "EmeraldEco")
            {
                return new ThemePalette
                {
                    Id = id, DisplayName = "Emerald Eco",
                    BgDark = Color.FromArgb(14, 22, 20), HeaderBg = Color.FromArgb(18, 30, 26),
                    CardBg = Color.FromArgb(24, 40, 35), BorderCol = Color.FromArgb(42, 74, 62),
                    Accent = Color.FromArgb(52, 211, 153), TextMain = Color.FromArgb(236, 246, 242),
                    TextMuted = Color.FromArgb(142, 176, 164), GreenOk = Color.FromArgb(74, 222, 128),
                    AmberWarn = Color.FromArgb(250, 204, 21), LogBg = Color.FromArgb(12, 18, 16), LogFg = Color.FromArgb(190, 222, 210)
                };
            }
            if (id == "CleanLight")
            {
                return new ThemePalette
                {
                    Id = id, DisplayName = "Clean Light",
                    BgDark = Color.FromArgb(240, 243, 248), HeaderBg = Color.FromArgb(255, 255, 255),
                    CardBg = Color.FromArgb(255, 255, 255), BorderCol = Color.FromArgb(208, 215, 226),
                    Accent = Color.FromArgb(0, 122, 204), TextMain = Color.FromArgb(24, 28, 36),
                    TextMuted = Color.FromArgb(92, 102, 120), GreenOk = Color.FromArgb(22, 148, 88),
                    AmberWarn = Color.FromArgb(196, 118, 10), LogBg = Color.FromArgb(247, 249, 252), LogFg = Color.FromArgb(36, 42, 54)
                };
            }
            if (id == "HighContrast")
            {
                return new ThemePalette
                {
                    Id = id, DisplayName = "High Contrast",
                    BgDark = Color.Black, HeaderBg = Color.FromArgb(12, 12, 12),
                    CardBg = Color.FromArgb(10, 10, 10), BorderCol = Color.Yellow,
                    Accent = Color.Cyan, TextMain = Color.White,
                    TextMuted = Color.FromArgb(215, 215, 215), GreenOk = Color.Lime,
                    AmberWarn = Color.Yellow, LogBg = Color.Black, LogFg = Color.White
                };
            }
            return new ThemePalette
            {
                Id = "PredatorCyan", DisplayName = "Predator Cyan",
                BgDark = Color.FromArgb(18, 20, 26), HeaderBg = Color.FromArgb(22, 25, 33),
                CardBg = Color.FromArgb(28, 32, 42), BorderCol = Color.FromArgb(48, 54, 70),
                Accent = Color.FromArgb(0, 195, 227), TextMain = Color.FromArgb(238, 241, 248),
                TextMuted = Color.FromArgb(148, 158, 178), GreenOk = Color.FromArgb(62, 207, 142),
                AmberWarn = Color.FromArgb(245, 166, 35), LogBg = Color.FromArgb(16, 18, 24), LogFg = Color.FromArgb(190, 200, 220)
            };
        }
    }
}
