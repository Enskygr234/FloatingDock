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
            timer = new Timer(_ => Poll(), null, 400, 2000);
        }

        static void Poll()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                ReadCpu(); ReadRam();
                if (round % 2 == 0) { CpuTemp = ReadTemp(); GpuTemp = Nvidia.Temperature(); }
                if (Program.Demo && CpuTemp == null) { CpuTemp = 54; Source = "Örnek değer"; }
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
            var z = FromThermalZone();
            Source = z != null ? "Windows ısı bölgesi (yaklaşık)" : "";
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
