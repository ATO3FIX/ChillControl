using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace PredatorColdEcoApp
{
    public class RgbModeInfo
    {
        public int Index;
        public string Name;
        public int Value;
        public uint Flags;
        public uint SpeedMin;
        public uint SpeedMax;
        public uint BrightnessMin;
        public uint BrightnessMax;
        public uint ColorsMin;
        public uint ColorsMax;
        public uint Speed;
        public uint Brightness;
        public uint Direction;
        public uint ColorMode;
        public List<uint> Colors = new List<uint>();

        public RgbModeInfo Clone()
        {
            var c = new RgbModeInfo
            {
                Index = Index, Name = Name, Value = Value, Flags = Flags,
                SpeedMin = SpeedMin, SpeedMax = SpeedMax,
                BrightnessMin = BrightnessMin, BrightnessMax = BrightnessMax,
                ColorsMin = ColorsMin, ColorsMax = ColorsMax,
                Speed = Speed, Brightness = Brightness,
                Direction = Direction, ColorMode = ColorMode
            };
            c.Colors.AddRange(Colors);
            return c;
        }
    }

    public class RgbControllerInfo
    {
        public int DeviceId;
        public string Name;
        public string Vendor;
        public int ActiveMode;
        public List<RgbModeInfo> Modes = new List<RgbModeInfo>();
    }

    public static class OpenRgbClient
    {
        private const string Host = "127.0.0.1";
        private const int Port = 6742;
        private const uint PktRequestControllerCount = 0;
        private const uint PktRequestControllerData  = 1;
        private const uint PktRequestProtocolVersion = 40;
        private const uint PktSetClientName          = 50;
        private const uint PktUpdateMode             = 1101;
        private const uint PktSaveMode               = 1102;

        private static TcpClient ConnectAndHandshake(out uint negotiatedVersion)
        {
            negotiatedVersion = 3;
            var tcp = new TcpClient();
            var ar = tcp.BeginConnect(Host, Port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(1200, false))
            {
                tcp.Close();
                throw new TimeoutException("OpenRGB port 6742 unreachable.");
            }
            tcp.EndConnect(ar);
            var st = tcp.GetStream();
            st.ReadTimeout = 1500;
            st.WriteTimeout = 1500;

            SendPacket(st, 0, PktSetClientName, Encoding.ASCII.GetBytes("ChillControl\0"));
            SendPacket(st, 0, PktRequestProtocolVersion, BitConverter.GetBytes((uint)3));
            byte[] verPay = ReadPacket(st);
            if (verPay != null && verPay.Length >= 4)
            {
                uint srvVer = BitConverter.ToUInt32(verPay, 0);
                negotiatedVersion = srvVer < 3 ? srvVer : 3;
            }
            return tcp;
        }

        private static void SendPacket(NetworkStream st, uint devId, uint pktId, byte[] payload)
        {
            int len = payload != null ? payload.Length : 0;
            byte[] buf = new byte[16 + len];
            Encoding.ASCII.GetBytes("ORGB").CopyTo(buf, 0);
            BitConverter.GetBytes(devId).CopyTo(buf, 4);
            BitConverter.GetBytes(pktId).CopyTo(buf, 8);
            BitConverter.GetBytes((uint)len).CopyTo(buf, 12);
            if (len > 0) payload.CopyTo(buf, 16);
            st.Write(buf, 0, buf.Length);
        }

        private static byte[] ReadPacket(NetworkStream st)
        {
            byte[] hdr = ReadExact(st, 16);
            uint len = BitConverter.ToUInt32(hdr, 12);
            if (len == 0) return new byte[0];
            if (len > 2 * 1024 * 1024) throw new InvalidDataException("Oversized OpenRGB packet.");
            return ReadExact(st, (int)len);
        }

        private static byte[] ReadExact(NetworkStream st, int count)
        {
            byte[] buf = new byte[count];
            int got = 0;
            while (got < count)
            {
                int r = st.Read(buf, got, count - got);
                if (r <= 0) throw new EndOfStreamException("OpenRGB connection closed.");
                got += r;
            }
            return buf;
        }

        private static string ReadStr(byte[] p, ref int o)
        {
            ushort len = BitConverter.ToUInt16(p, o);
            o += 2;
            string s = len > 1 ? Encoding.ASCII.GetString(p, o, len - 1) : "";
            o += len;
            return s;
        }

        public static List<RgbControllerInfo> ListControllers()
        {
            var list = new List<RgbControllerInfo>();
            uint protoVer;
            using (var tcp = ConnectAndHandshake(out protoVer))
            {
                var st = tcp.GetStream();
                SendPacket(st, 0, PktRequestControllerCount, null);
                byte[] cntPay = ReadPacket(st);
                uint count = BitConverter.ToUInt32(cntPay, 0);

                for (uint d = 0; d < count; d++)
                {
                    SendPacket(st, d, PktRequestControllerData, BitConverter.GetBytes(protoVer));
                    byte[] p = ReadPacket(st);
                    int o = 8; // skip data_size(4) + type(4)
                    var info = new RgbControllerInfo { DeviceId = (int)d };
                    info.Name = ReadStr(p, ref o);
                    info.Vendor = ReadStr(p, ref o);
                    ReadStr(p, ref o); // desc
                    ReadStr(p, ref o); // ver
                    ReadStr(p, ref o); // serial
                    ReadStr(p, ref o); // location

                    ushort numModes = BitConverter.ToUInt16(p, o); o += 2;
                    info.ActiveMode = BitConverter.ToInt32(p, o); o += 4;

                    for (int i = 0; i < numModes; i++)
                    {
                        var m = new RgbModeInfo { Index = i };
                        m.Name = ReadStr(p, ref o);
                        m.Value = BitConverter.ToInt32(p, o); o += 4;
                        m.Flags = BitConverter.ToUInt32(p, o); o += 4;
                        m.SpeedMin = BitConverter.ToUInt32(p, o); o += 4;
                        m.SpeedMax = BitConverter.ToUInt32(p, o); o += 4;
                        m.BrightnessMin = BitConverter.ToUInt32(p, o); o += 4;
                        m.BrightnessMax = BitConverter.ToUInt32(p, o); o += 4;
                        m.ColorsMin = BitConverter.ToUInt32(p, o); o += 4;
                        m.ColorsMax = BitConverter.ToUInt32(p, o); o += 4;
                        m.Speed = BitConverter.ToUInt32(p, o); o += 4;
                        m.Brightness = BitConverter.ToUInt32(p, o); o += 4;
                        m.Direction = BitConverter.ToUInt32(p, o); o += 4;
                        m.ColorMode = BitConverter.ToUInt32(p, o); o += 4;
                        ushort nCol = BitConverter.ToUInt16(p, o); o += 2;
                        for (int c = 0; c < nCol; c++)
                        {
                            m.Colors.Add(BitConverter.ToUInt32(p, o));
                            o += 4;
                        }
                        info.Modes.Add(m);
                    }
                    list.Add(info);
                }
            }
            return list;
        }

        private static byte[] BuildUpdateModePayload(int modeIdx, RgbModeInfo m)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write((uint)0); // totalSize placeholder
                bw.Write(modeIdx);
                byte[] nameBytes = Encoding.ASCII.GetBytes((m.Name ?? "") + "\0");
                bw.Write((ushort)nameBytes.Length);
                bw.Write(nameBytes);
                bw.Write(m.Value);
                bw.Write(m.Flags);
                bw.Write(m.SpeedMin);
                bw.Write(m.SpeedMax);
                bw.Write(m.BrightnessMin);
                bw.Write(m.BrightnessMax);
                bw.Write(m.ColorsMin);
                bw.Write(m.ColorsMax);
                bw.Write(m.Speed);
                bw.Write(m.Brightness);
                bw.Write(m.Direction);
                bw.Write(m.ColorMode);
                bw.Write((ushort)m.Colors.Count);
                foreach (uint col in m.Colors) bw.Write(col);
                bw.Flush();
                byte[] bytes = ms.ToArray();
                BitConverter.GetBytes((uint)bytes.Length).CopyTo(bytes, 0);
                return bytes;
            }
        }

        public static uint ToOpenRgbColor(Color c)
        {
            return (uint)(c.R | (c.G << 8) | (c.B << 16));
        }

        public static void SetDeviceMode(int deviceId, RgbModeInfo templateMode, Color color, int brightnessPct, int speedVal, bool saveMode)
        {
            var m = templateMode.Clone();
            if (m.BrightnessMax > 0)
            {
                int b = Math.Max((int)m.BrightnessMin, Math.Min((int)m.BrightnessMax, brightnessPct));
                m.Brightness = (uint)b;
            }
            if (m.SpeedMax > 0)
            {
                int sp = Math.Max((int)m.SpeedMin, Math.Min((int)m.SpeedMax, speedVal));
                m.Speed = (uint)sp;
            }
            if (m.ColorsMax > 0)
            {
                uint col = ToOpenRgbColor(color);
                if (m.Colors.Count == 0) m.Colors.Add(col);
                else m.Colors[0] = col;
            }

            uint protoVer;
            using (var tcp = ConnectAndHandshake(out protoVer))
            {
                var st = tcp.GetStream();
                byte[] pay = BuildUpdateModePayload(m.Index, m);
                SendPacket(st, (uint)deviceId, PktUpdateMode, pay);
                if (saveMode) SendPacket(st, (uint)deviceId, PktSaveMode, null);
            }
        }

        public static void SetStaticAll(Color color, int brightnessPct, bool saveMode)
        {
            var ctrls = ListControllers();
            foreach (var ctrl in ctrls)
            {
                RgbModeInfo target = null;
                foreach (var m in ctrl.Modes)
                {
                    if (string.Equals(m.Name, "STATIC", StringComparison.OrdinalIgnoreCase)) { target = m; break; }
                }
                if (target == null && ctrl.Modes.Count > 1) target = ctrl.Modes[1];
                if (target != null) SetDeviceMode(ctrl.DeviceId, target, color, brightnessPct, (int)target.Speed, saveMode);
            }
        }

        public static void SetBrightnessAll(int brightnessPct)
        {
            var ctrls = ListControllers();
            foreach (var ctrl in ctrls)
            {
                int idx = (ctrl.ActiveMode >= 0 && ctrl.ActiveMode < ctrl.Modes.Count) ? ctrl.ActiveMode : (ctrl.Modes.Count > 1 ? 1 : 0);
                if (idx >= 0 && idx < ctrl.Modes.Count)
                {
                    var m = ctrl.Modes[idx];
                    Color col = Color.FromArgb(0, 195, 227);
                    if (m.Colors.Count > 0)
                    {
                        uint u = m.Colors[0];
                        col = Color.FromArgb((int)(u & 0xFF), (int)((u >> 8) & 0xFF), (int)((u >> 16) & 0xFF));
                    }
                    SetDeviceMode(ctrl.DeviceId, m, col, brightnessPct, (int)m.Speed, false);
                }
            }
        }
    }
}
