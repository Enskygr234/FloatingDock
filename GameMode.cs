using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// Oyun modu: tam ekran oyun acilinca dock, kapsul ve bildirimler cekilir; istenirse kosede CPU / GPU sicakligi kalir.
    /// Oyuna hicbir sey yapmaz (dosyasina ya da bellegine dokunmaz): yalniz ekrandaki pencerenin tam ekran oldugunu ve nereden acildigini okur.
    /// </summary>
    static class GameMode
    {
        public static bool Active { get; private set; }
        public static event Action Changed;
        static DateTime started;
        static int unreadAtStart, seen;
        static string gameName = "";
        static GameOverlay overlay;
        static DispatcherTimer timer;

        static readonly string[] Folders = { @"\steamapps\common\", @"\epic games\", @"\xboxgames\", @"\riot games\", @"\gog galaxy\games\", @"\gog games\", @"\ea games\", @"\origin games\", @"\ubisoft game launcher\games\", @"\battle.net\", @"\rockstar games\", @"\roblox\versions\", @"\.minecraft\" };

        public static void Start()
        {
            if (timer != null) return;
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        static void Tick()
        {
            bool game = Settings.Current.GameMode && IsGame(out _);
            // oyun acilirken ve pencere degisirken gidip gelmesin: iki kez ust uste gorunce gec
            seen = game == Active ? 0 : seen + 1;
            if (seen >= 2) { seen = 0; Set(game); }
            if (Active) { if (Settings.Current.GameOverlay) { overlay ??= new GameOverlay(); overlay.Update(); } else Close(); }
        }

        static void Set(bool on)
        {
            Active = on;
            if (on) { started = DateTime.Now; unreadAtStart = Hub.Unread; IsGame(out gameName); }
            else
            {
                Close();
                var d = DateTime.Now - started;
                int n = Math.Max(0, Hub.Unread - unreadAtStart);
                if (d.TotalMinutes >= 5 || n > 0)
                    Hub.Toast(Dil.F("Oyun bitti: {0}{1} dk", d.TotalHours >= 1 ? Dil.F("{0} sa ", (int)d.TotalHours) : "", d.Minutes),
                        n > 0 ? Dil.F("{0} bildirim geldi, takvim panelinde", n) : gameName, n > 0 ? () => DockManager.Main?.BarOpen("calendar", null) : (Action)null);
            }
            Changed?.Invoke();
        }

        static void Close() { overlay?.Close(); overlay = null; }

        /// <summary>On plandaki pencere tam ekran bir oyun mu?</summary>
        static bool IsGame(out string name)
        {
            name = "";
            var fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || Native.IsZoomed(fg) || !Native.GetWindowRect(fg, out var r)) return false;
            var cls = new StringBuilder(64); Native.GetClassName(fg, cls, 64);
            var c = cls.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow") return false;
            if (!Screens.All().Any(s => r.left <= s.Bounds.left && r.top <= s.Bounds.top && r.right >= s.Bounds.right && r.bottom >= s.Bounds.bottom)) return false;
            Native.GetWindowThreadProcessId(fg, out uint pid);
            if (pid == (uint)Environment.ProcessId) return false;
            var exe = ExeOf(pid) ?? "";
            name = Path.GetFileNameWithoutExtension(exe);
            if (Test) return true;
            // tarayicidaki tam ekran video oyun sayilmaz
            if (new[] { "chrome", "msedge", "firefox", "opera", "brave", "vlc", "mpc-hc64", "powerpnt" }.Contains(name.ToLowerInvariant())) return false;
            var low = exe.ToLowerInvariant();
            if (Folders.Any(f => low.Contains(f))) return true;
            return SHQueryUserNotificationState(out int st) == 0 && st == 3; // QUNS_RUNNING_D3D_FULL_SCREEN
        }

        /// <summary>Sanal makine testi: her tam ekran pencere oyun sayilsin.</summary>
        static readonly bool Test = Environment.GetEnvironmentVariable("FD_GAME_TEST") == "1";

        static string ExeOf(uint pid)
        {
            var h = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : null; }
            finally { CloseHandle(h); }
        }

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);

        /// <summary>Sag ustte, tiklamalari gecirmeyen kucuk sicaklik yazisi.</summary>
        sealed class GameOverlay : Window
        {
            readonly TextBlock text = new TextBlock { FontFamily = Theme.Ui, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            IntPtr hwnd;

            public GameOverlay()
            {
                Title = "FloatingDock Oyun";
                WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
                ShowInTaskbar = false; ShowActivated = false; Topmost = true; IsHitTestVisible = false; SizeToContent = SizeToContent.WidthAndHeight;
                WindowStartupLocation = WindowStartupLocation.Manual; Left = -4000; Top = -4000;
                System.Windows.Documents.Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
                Content = new Border { CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromArgb(150, 0x10, 0x12, 0x15)), Padding = new Thickness(10, 4, 10, 5), Child = text };
                SourceInitialized += (s, e) =>
                {
                    hwnd = new WindowInteropHelper(this).Handle;
                    Glass.NoActivate(hwnd);
                    Native.SetWindowLongPtr(hwnd, -20, (IntPtr)((long)Native.GetWindowLongPtr(hwnd, -20) | 0x20)); // WS_EX_TRANSPARENT: tiklama oyuna gider
                };
            }

            public void Update()
            {
                string Deg(double? v) => Math.Round(v.Value) + "°";
                text.Text = "CPU " + (Sensors.CpuTemp != null ? Deg(Sensors.CpuTemp) + "  " : "") + Dil.Pct(Sensors.Cpu) + (Sensors.GpuTemp != null ? "     GPU " + Deg(Sensors.GpuTemp) : "");
                text.Foreground = Sensors.CpuTemp >= Settings.Current.TopHot || Sensors.GpuTemp >= Settings.Current.TopHot ? new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x6B)) : Brushes.White;
                if (!IsVisible) Show();
                var sc = Screens.FromWindow(Native.GetForegroundWindow(), Screens.All());
                UpdateLayout();
                double k = VisualTreeHelper.GetDpi(this).DpiScaleX;
                Screens.MoveTo(hwnd, sc.Bounds.right - (ActualWidth + 12) * k, sc.Bounds.top + 12 * k);
            }
        }
    }
}
