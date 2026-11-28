using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace PredatorColdEcoApp
{
    internal static class HardwareInterop
    {
        [DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme")]
        public static extern uint PowerSetActiveOverlayScheme(ref Guid OverlaySchemeGuid);

        // Display Refresh Rate Switching (Feature #7)
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int dmPositionX, dmPositionY;
            public uint dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int ChangeDisplaySettingsEx(string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        private const int ENUM_CURRENT_SETTINGS = -1;
        private const uint DM_DISPLAYFREQUENCY = 0x400000;

        public static int GetCurrentRefreshRate()
        {
            try
            {
                var dm = new DEVMODE();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm))
                    return (int)dm.dmDisplayFrequency;
            }
            catch { }
            return 0;
        }

        public static int GetMaxSupportedRefreshRate()
        {
            int maxHz = 60;
            try
            {
                var cur = new DEVMODE();
                cur.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref cur)) return maxHz;

                var dm = new DEVMODE();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                for (int i = 0; EnumDisplaySettings(null, i, ref dm); i++)
                {
                    if (dm.dmPelsWidth == cur.dmPelsWidth && dm.dmPelsHeight == cur.dmPelsHeight && dm.dmBitsPerPel == cur.dmBitsPerPel)
                    {
                        if ((int)dm.dmDisplayFrequency > maxHz) maxHz = (int)dm.dmDisplayFrequency;
                    }
                }
            }
            catch { }
            return maxHz;
        }

        public static bool SetRefreshRate(int targetHz)
        {
            try
            {
                var dm = new DEVMODE();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm)) return false;
                if ((int)dm.dmDisplayFrequency == targetHz) return true;
                dm.dmDisplayFrequency = (uint)targetHz;
                dm.dmFields = DM_DISPLAYFREQUENCY;
                return ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, 0x01 /* CDS_UPDATEREGISTRY */, IntPtr.Zero) == 0;
            }
            catch { return false; }
        }

        // Optional HWiNFO64 Shared Memory Reader (Feature #8)
        public static string TryReadHwinfoSummary()
        {
            try
            {
                using (var mmf = MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2", MemoryMappedFileRights.Read))
                using (var acc = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    uint sig = acc.ReadUInt32(0);
                    if (sig != 0x53695748) return ""; // "HWiS"
                    uint offsetReading = acc.ReadUInt32(20);
                    uint sizeReading = acc.ReadUInt32(24);
                    uint numReading = acc.ReadUInt32(28);
                    if (sizeReading < 280 || numReading == 0 || numReading > 2000) return "";

                    double? pkgTemp = null, pkgWatts = null;
                    byte[] nameBuf = new byte[128];
                    for (uint i = 0; i < numReading; i++)
                    {
                        long pos = offsetReading + (long)i * sizeReading;
                        int type = acc.ReadInt32(pos); // 1=Temp, 5=Power
                        acc.ReadArray(pos + 12, nameBuf, 0, 128);
                        string label = Encoding.ASCII.GetString(nameBuf).Split('\0')[0];
                        double val = acc.ReadDouble(pos + 268);

                        if (type == 1 && !pkgTemp.HasValue && (label.IndexOf("CPU Package", StringComparison.OrdinalIgnoreCase) >= 0 || label.IndexOf("Core Max", StringComparison.OrdinalIgnoreCase) >= 0))
                            pkgTemp = val;
                        else if (type == 5 && !pkgWatts.HasValue && label.IndexOf("CPU Package Power", StringComparison.OrdinalIgnoreCase) >= 0)
                            pkgWatts = val;
                    }
                    var parts = new List<string>();
                    if (pkgTemp.HasValue) parts.Add(string.Format("HWiNFO Pkg: {0:F0}°C", pkgTemp.Value));
                    if (pkgWatts.HasValue) parts.Add(string.Format("{0:F1}W", pkgWatts.Value));
                    return string.Join(" / ", parts.ToArray());
                }
            }
            catch { return ""; }
        }

        // Battery Health & Wear Monitor (Feature #11)
        public static string GetBatteryHealthString(int pct)
        {
            try
            {
                double design = 0, full = 0;
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT DesignedCapacity FROM BatteryStaticData"))
                    foreach (ManagementObject o in s.Get()) { design = Convert.ToDouble(o["DesignedCapacity"]); break; }
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity"))
                    foreach (ManagementObject o in s.Get()) { full = Convert.ToDouble(o["FullChargedCapacity"]); break; }

                if (design > 0 && full > 0)
                {
                    double healthPct = Math.Min(100.0, (full / design) * 100.0);
                    return string.Format("{0:F1}% health ({1:F1}/{2:F1} Wh)", healthPct, full / 1000.0, design / 1000.0);
                }
            }
            catch { }
            return pct + "%";
        }

        public static string RunProcessOutput(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(3500);
                return output;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool DestroyIcon(IntPtr handle);

        public static void RunPowerCfg(string args)
        {
            var psi = new ProcessStartInfo("powercfg.exe", args) { CreateNoWindow = true, UseShellExecute = false };
            using (var p = Process.Start(psi)) { p.WaitForExit(3000); }
        }

        public static void SetMonitorBrightness(int pct)
        {
            try
            {
                int clamped = Math.Max(10, Math.Min(100, pct));
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get())
                        o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)clamped });
            }
            catch { }
        }

        public static void LaunchPredatorSense()
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\ULICTekInc.PredatorSenseforNotebook_nt9dgb7efx6bt!App") { UseShellExecute = true });
            }
            catch { }
        }
    }
}
