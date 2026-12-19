using System;
using System.Diagnostics;
using System.Windows.Media.Animation;

namespace FloatingDock
{
    /// <summary>Performans ayari: "fluid" (akici) | "balanced" (dengeli) | "saver" (tasarruf: zayif bilgisayar / dizustu pili).</summary>
    static class Perf
    {
        public static bool Saver => Settings.Current.PerfMode == "saver";
        public static bool Fluid => Settings.Current.PerfMode == "fluid";

        /// <summary>Dock'un fareyi / pencereleri kontrol araligi.</summary>
        public static int DockMs => Fluid ? 45 : Saver ? 160 : 80;
        /// <summary>Ust kapsul saniyede kac kez bakar.</summary>
        public static int IslandPerSecond => Fluid ? 8 : Saver ? 2 : 4;
        public static int SensorMs => Fluid ? 1000 : Saver ? 5000 : 2000;

        /// <summary>Suresiz donen kucuk animasyonlar (ses dalgasi) her kareyi cizdirmesin: saydam pencerede bu pahali.</summary>
        public static T Endless<T>(T a) where T : Timeline { Timeline.SetDesiredFrameRate(a, Fluid ? 60 : 20); return a; }

        /// <summary>Golgeli, duran zemin icin: bir kez cizilir, ustundeki icerik degisince yeniden hesaplanmaz. Ekran olcegi kadar net.</summary>
        public static System.Windows.Media.CacheMode Cache(System.Windows.Media.Visual v) =>
            new System.Windows.Media.BitmapCache(Math.Max(1, System.Windows.Media.VisualTreeHelper.GetDpi(v).DpiScaleX)) { SnapsToDevicePixels = true };

        static TimeSpan lastCpu;
        static DateTime lastAt;

        /// <summary>FloatingDock'un kendi yuku: onceki cagridan bu yana islemci yuzdesi ve bellek (MB).</summary>
        public static (double cpu, int mb) Self()
        {
            using var p = Process.GetCurrentProcess();
            var now = DateTime.UtcNow; var cpu = p.TotalProcessorTime;
            double pct = lastAt == default ? 0 : 100 * (cpu - lastCpu).TotalMilliseconds / Math.Max(1, (now - lastAt).TotalMilliseconds) / Environment.ProcessorCount;
            lastCpu = cpu; lastAt = now;
            return (Math.Clamp(pct, 0, 100), (int)(p.PrivateMemorySize64 / 1048576));
        }
    }
}
