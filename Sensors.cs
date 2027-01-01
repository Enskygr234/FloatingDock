using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace FloatingDock
{
    /// <summary>
    /// CPU sicakligi / kullanimi, RAM ve NVIDIA GPU sicakligi. Yonetici hakki ya da surucu gerektirmez.
    /// CPU sicakligi: once calisan LibreHardwareMonitor / OpenHardwareMonitor, yoksa Windows'un isi bolgesi sayaci.
    /// Bilgisayar sicakligi bildirmiyorsa null kalir (uydurma deger gosterilmez).
    /// </summary>
    static class Sensors
    {
        public static double? CpuTemp { get; private set; }
        public static double? GpuTemp { get; private set; }
        public static int Cpu { get; private set; }
        public static int Ram { get; private set; }
        public static double RamUsedGb { get; private set; }
        public static double RamTotalGb { get; private set; }
        /// <summary>Sicakligin nereden okundugu (kapsul acilinca gosterilir).</summary>
        public static string Source { get; private set; } = "";
        /// <summary>Arka plan is parcacigindan gelir.</summary>
        public static event Action Changed;

        static Timer timer;
        static int busy, round;
        static string monitorNs;

        public static void Start()
        {
            if (timer != null) return;
            ReadCpu();
            timer = new Timer(_ => Poll(), null, 400, Perf.SensorMs);
            int ms = Perf.SensorMs;
            void Retime() { if (ms != Perf.SensorMs) { ms = Perf.SensorMs; timer.Change(ms, ms); } }
            Settings.Current.Changed += Retime; Perf.AwayChanged += Retime;
        }

        static void Poll()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                ReadCpu(); ReadRam();
                if (Settings.Current.TopNet) ReadNet(); else netAt = default;
                if (DateTime.UtcNow >= tempAt && (!Perf.Away || GameMode.Active && Settings.Current.GameOverlay))
                {
                    tempAt = DateTime.UtcNow.AddMilliseconds(Perf.Saver ? 9000 : 3500); // WMI sorgusu pahali: hiz ayarindan bagimsiz seyrek
                    CpuTemp = ReadTemp(); GpuTemp = Nvidia.Temperature();
                }
                if (Program.Demo && CpuTemp == null) { CpuTemp = 54; Source = Dil.T("Örnek değer"); }
                HeavyApp.Poll(Cpu, CpuTemp >= Settings.Current.TopHot);
                round++;
                Changed?.Invoke();
            }
            catch (Exception ex) { if (round++ == 0) Program.Log(ex); }
            finally { Volatile.Write(ref busy, 0); }
        }

        static double? ReadTemp()
        {
            // sensor programi yoksa dakikada bir yeniden bak
            if (monitorNs != null || round % 30 == 0)
                foreach (var ns in new[] { @"root\LibreHardwareMonitor", @"root\OpenHardwareMonitor" })
                {
                    var t = FromMonitor(ns);
                    if (t != null) { monitorNs = ns; Source = ns.EndsWith("LibreHardwareMonitor") ? "LibreHardwareMonitor" : "OpenHardwareMonitor"; return t; }
                }
            monitorNs = null;
            // anakartin isi bolgesi CPU isisi degil: yuk %60 iken 30° gibi yanlis gosterir. Yalniz kullanici isterse
            var z = Settings.Current.ApproxTemp ? FromThermalZone() : null;
            Source = z != null ? Dil.T("Windows ısı bölgesi (yaklaşık, CPU değil)") : "";
            return z;
        }

        static double? FromMonitor(string ns)
        {
            try
            {
                double? package = null, core = null;
                using var q = new ManagementObjectSearcher(ns, "SELECT Name, Value, SensorType, Identifier FROM Sensor WHERE SensorType='Temperature'");
                using var rows = q.Get();
                foreach (ManagementBaseObject o in rows)
                    using (o)
                    {
                        var id = (o["Identifier"] as string ?? "").ToLowerInvariant();
                        if (!id.Contains("cpu")) continue;
                        var name = (o["Name"] as string ?? "").ToLowerInvariant();
                        double v = Convert.ToDouble(o["Value"]);
                        if (v < 5 || v > 125 || name.Contains("distance")) continue;
                        if (name.Contains("package") || name.Contains("tctl") || name.Contains("tdie")) package = v;
                        else core = Math.Max(core ?? 0, v);
                    }
                return package ?? core;
            }
            catch { return null; }
        }

        static double? FromThermalZone()
        {
            try
            {
                double? best = null;
                using var q = new ManagementObjectSearcher(@"root\cimv2", "SELECT * FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");
                using var rows = q.Get();
                foreach (ManagementBaseObject o in rows)
                    using (o)
                    {
                        double k = 0;
                        try { k = Convert.ToDouble(o["HighPrecisionTemperature"]) / 10; } catch { }
                        if (k <= 0) try { k = Convert.ToDouble(o["Temperature"]); } catch { }
                        double c = k - 273.15;
                        // bazi anakartlar sabit 27,8 gibi bos deger dondurur
                        if (c >= 30 && c <= 115 && (best == null || c > best)) best = c;
                    }
                return best;
            }
            catch { return null; }
        }

        // ---------- CPU / RAM ----------
        static long lastIdle, lastTotal;

        static void ReadCpu()
        {
            if (!GetSystemTimes(out long idle, out long kernel, out long user)) return;
            long total = kernel + user, dt = total - lastTotal, di = idle - lastIdle;
            if (lastTotal != 0 && dt > 0) Cpu = (int)Math.Clamp(Math.Round(100.0 * (dt - di) / dt), 0, 100);
            lastIdle = idle; lastTotal = total;
        }

        static DateTime tempAt;

        /// <summary>Internet hizi (bayt/sn): modeme cikan kartlarin toplami.</summary>
        public static double NetDown, NetUp;
        static long netR, netS; static DateTime netAt;

        static void ReadNet()
        {
            long r = 0, t = 0;
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                if (ni.GetIPProperties().GatewayAddresses.Count == 0) continue;
                var st = ni.GetIPStatistics(); r += st.BytesReceived; t += st.BytesSent;
            }
            var now = DateTime.UtcNow; double sec = (now - netAt).TotalSeconds;
            if (netAt != default && sec > 0.2) { NetDown = Math.Max(0, (r - netR) / sec); NetUp = Math.Max(0, (t - netS) / sec); }
            netR = r; netS = t; netAt = now;
        }

        public static string Speed(double b) => b >= 1048576 ? (b / 1048576).ToString("0.0") + " MB/s" : Math.Round(b / 1024) + " KB/s";

        static void ReadRam()
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (!GlobalMemoryStatusEx(ref m)) return;
            const double Gb = 1024.0 * 1024 * 1024;
            Ram = (int)m.dwMemoryLoad; RamTotalGb = m.ullTotalPhys / Gb; RamUsedGb = (m.ullTotalPhys - m.ullAvailPhys) / Gb;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

        /// <summary>NVIDIA surucusuyle gelen nvml.dll; kart yoksa sessizce null.</summary>
        static class Nvidia
        {
            static bool tried, ok;
            static IntPtr dev;

            public static double? Temperature()
            {
                try
                {
                    if (!tried) { tried = true; ok = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out dev) == 0; }
                    return ok && nvmlDeviceGetTemperature(dev, 0, out uint t) == 0 ? t : (double?)null;
                }
                catch { ok = false; return null; }
            }

            [DllImport("nvml.dll")] static extern int nvmlInit_v2();
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr dev);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr dev, int sensor, out uint temp);
        }
    }
}
