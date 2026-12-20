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
        public static int DockMs => Away ? 400 : Fluid ? 45 : Saver ? 160 : 80;
        /// <summary>Ust kapsul saniyede kac kez bakar.</summary>
        public static int IslandPerSecond => Away ? 2 : Fluid ? 8 : Saver ? 2 : 4;
        /// <summary>Acik pencereleri tarama araligi.</summary>
        public static int WindowsMs => Away ? 1500 : 600;
        public static int SensorMs => Away ? 5000 : Fluid ? 1000 : Saver ? 5000 : 2000;

        /// <summary>Dock gorunmuyor (oyun, tam ekran video, Windows kilit ekrani): butun islerini seyreklestirir, oyuna yer acar.</summary>
        public static bool Away { get; private set; }
        public static event Action AwayChanged;
        static bool locked, covered;
        static DateTime trimmedAt;

        public static void Watch()
        {
            Microsoft.Win32.SystemEvents.SessionSwitch += (s, e) =>
            {
                if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true; else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false; else return;
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(Decide));
            };
            // acilista yuklenen ve bir daha lazim olmayan seyler: bir kez geri ver
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
            t.Tick += (s, e) => { t.Stop(); Trim(); };
            t.Start();
        }

        /// <summary>Ust kapsul bildirir: ekrani kaplayan bir sey var mi? (UI is parcacigi)</summary>
        public static void Covered(bool on) { if (covered != on) { covered = on; Decide(); } }

        static void Decide()
        {
            bool a = locked || covered;
            if (a == Away) return;
            Away = a;
            AwayChanged?.Invoke();
            if (a && (DateTime.UtcNow - trimmedAt).TotalMinutes > 3) Trim();
        }

        /// <summary>Kullanilmayan bellegi Windows'a geri verir.</summary>
        static void Trim()
        {
            trimmedAt = DateTime.UtcNow;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
                    using var p = Process.GetCurrentProcess();
                    EmptyWorkingSet(p.Handle);
                }
                catch (Exception ex) { Program.Log(ex); }
            });
        }
        [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);

        /// <summary>Araligi performans ayarina ve "dock gorunmuyor" durumuna uyan zamanlayici.</summary>
        public static System.Windows.Threading.DispatcherTimer Timer(Func<int> ms, Action tick)
        {
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms()) };
            void Retime() { var i = TimeSpan.FromMilliseconds(ms()); if (t.Interval != i) t.Interval = i; }
            t.Tick += (s, e) => { Retime(); tick(); };
            AwayChanged += () => { if (t.IsEnabled) Retime(); };
            t.Start();
            return t;
        }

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
