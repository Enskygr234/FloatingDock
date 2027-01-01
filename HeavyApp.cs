using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace FloatingDock
{
    /// <summary>
    /// Islemciyi en cok yoran uygulama. Tek cagriyla butun sureclerin suresi okunur (NtQuerySystemInformation), yonetici hakki gerekmez.
    /// Bos yere calismaz: yalniz yuk yuksekken ya da kapsulun paneli acilinca olcer. Ayni uygulamanin surecleri toplanir (tarayici sekmeleri gibi).
    /// </summary>
    static class HeavyApp
    {
        public static string Name { get; private set; }
        public static int Percent { get; private set; }
        /// <summary>Islemci bir suredir cok dolu: surat terler.</summary>
        public static bool Strained { get; private set; }
        /// <summary>Arka plan is parcacigindan gelir.</summary>
        public static event Action Changed;
        public static event Action<string, int> Alert;

        static readonly object gate = new object();
        static Dictionary<int, (string exe, long cpu)> last; static long lastAt;
        static DateTime busySince, told = DateTime.MinValue; static string toldName;
        static readonly double Hold = Environment.GetEnvironmentVariable("FD_HEAVY_TEST") == "1" ? 6 : 20; // CI kisa beklesin

        public static void Poll(int cpu, bool hot)
        {
            var now = DateTime.UtcNow;
            if (cpu < 50 && !hot) { busySince = default; Strained = false; lock (gate) last = null; return; }
            if (cpu < 85 && !hot) busySince = default;
            else if (busySince == default) busySince = now;
            Strained = busySince != default && (now - busySince).TotalSeconds >= Hold;
            Sample();
            // ayni uygulamayi 15 dakikada bir, baska bir uygulamayi en az 3 dakika arayla soyle
            if (!Strained || Name == null || Percent < 35 || (now - told).TotalMinutes < (Name == toldName ? 15 : 3)) return;
            told = now; toldName = Name; Alert?.Invoke(Name, Percent);
        }

        static int kicking;
        /// <summary>Panel acildi: iki olcum al, sonucu hemen goster.</summary>
        public static void Kick()
        {
            if (Interlocked.Exchange(ref kicking, 1) == 1) return;
            Task.Run(async () =>
            {
                try { Sample(); await Task.Delay(500); Sample(); }
                catch (Exception ex) { Program.Log(ex); }
                finally { Volatile.Write(ref kicking, 0); }
            });
        }

        static void Sample()
        {
            bool fresh = false;
            lock (gate)
            {
                var now = Stopwatch.GetTimestamp(); var cur = Read();
                if (cur == null) return;
                double ticks = last == null ? 0 : (now - lastAt) / (double)Stopwatch.Frequency * TimeSpan.TicksPerSecond * Environment.ProcessorCount;
                if (ticks > TimeSpan.TicksPerSecond * 0.3)
                {
                    var sum = new Dictionary<string, (long cpu, int pid, long max)>(StringComparer.OrdinalIgnoreCase);
                    foreach (var (pid, p) in cur)
                    {
                        if (pid == Environment.ProcessId || !last.TryGetValue(pid, out var was) || was.exe != p.exe) continue;
                        long d = p.cpu - was.cpu; if (d <= 0) continue;
                        sum.TryGetValue(p.exe, out var t);
                        sum[p.exe] = (t.cpu + d, d > t.max ? pid : t.pid, Math.Max(d, t.max));
                    }
                    var top = sum.OrderByDescending(x => x.Value.cpu).FirstOrDefault();
                    int pct = top.Key == null ? 0 : (int)Math.Clamp(Math.Round(100 * top.Value.cpu / ticks), 0, 100);
                    if (pct >= 3) { Name = Friendly(top.Key, top.Value.pid); Percent = pct; } else { Name = null; Percent = pct; }
                    fresh = true;
                }
                last = cur; lastAt = now;
            }
            if (fresh) Changed?.Invoke();
        }

        static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["System"] = "Windows", ["Memory Compression"] = Dil.T("Windows bellek sıkıştırma"), ["Registry"] = "Windows", ["MsMpEng.exe"] = "Windows Defender",
            ["dwm.exe"] = Dil.T("Windows masaüstü"), ["explorer.exe"] = Dil.T("Dosya Gezgini"), ["svchost.exe"] = Dil.T("Windows hizmetleri"), ["TiWorker.exe"] = "Windows Update", ["SearchIndexer.exe"] = Dil.T("Windows Arama")
        };

        static string Friendly(string exe, int pid)
        {
            if (names.TryGetValue(exe, out var n)) return n;
            string r = exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exe[..^4] : exe;
            try
            {
                using var p = Process.GetProcessById(pid);
                var d = FileVersionInfo.GetVersionInfo(p.MainModule.FileName).FileDescription?.Trim();
                if (!string.IsNullOrEmpty(d) && d.Length <= 32) r = d;
            }
            catch { } // yonetici olarak calisan uygulamanin yolu okunamaz: dosya adi kalir
            return names[exe] = r;
        }

        /// <summary>SYSTEM_PROCESS_INFORMATION (x64) alanlari.</summary>
        static int size = 1 << 19;
        static Dictionary<int, (string exe, long cpu)> Read()
        {
            if (IntPtr.Size != 8) return null;
            for (int tries = 0; tries < 5; tries++)
            {
                var buf = Marshal.AllocHGlobal(size);
                try
                {
                    int st = NtQuerySystemInformation(5, buf, size, out int need);
                    if (st == unchecked((int)0xC0000004)) { size = Math.Max(need, size) + 65536; continue; }
                    if (st < 0) return null;
                    var r = new Dictionary<int, (string exe, long cpu)>();
                    for (long o = 0; ;)
                    {
                        var e = IntPtr.Add(buf, (int)o);
                        int pid = (int)Marshal.ReadInt64(e, 80), len = (ushort)Marshal.ReadInt16(e, 56);
                        var name = Marshal.ReadIntPtr(e, 64);
                        if (pid != 0 && name != IntPtr.Zero && len > 0)
                            r[pid] = (Marshal.PtrToStringUni(name, len / 2), Marshal.ReadInt64(e, 40) + Marshal.ReadInt64(e, 48));
                        int next = Marshal.ReadInt32(e); if (next == 0) break; o += next;
                    }
                    return r;
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            return null;
        }
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int need);
    }
}
