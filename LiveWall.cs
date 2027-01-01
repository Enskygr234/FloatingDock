using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 hareketli duvar kagidi: Windows'un gercek duvar kagidi yerinde kalir; onunla masaustu simgelerinin arasina
    /// ayni resmi ve ustundeki hareketi (kar, yildiz, yaprak...) cizen bir pencere konur. Dock kapaninca pencere gider, resim kalir.
    /// Kendi is parcaciginda cizer (dock takilmasin); ekrani kaplayan pencere, oyun, kilit ekrani, tasarruf ve pilde durur.
    /// </summary>
    static class LiveWall
    {
        public static readonly (string key, string name)[] Effects =
        {
            ("", Dil.T("Yok")), ("kar", Dil.T("Kar")), ("yildiz", Dil.T("Kayan yıldız")), ("yagmur", Dil.T("Yağmur")), ("sakura", Dil.T("Çiçek yaprağı")), ("sonbahar", Dil.T("Sonbahar yaprağı")),
            ("baloncuk", Dil.T("Baloncuk")), ("ates", Dil.T("Ateş böceği")), ("bulut", Dil.T("Sis")), ("kalp", Dil.T("Kalp")),
        };
        public static readonly (string name, string wall, string effect)[] Sets =
        {
            (Dil.T("Karlı Dağ Evi"), "dag-evi", "kar"), (Dil.T("Sakura Dalı"), "sakura-dali", "sakura"), (Dil.T("Samanyolu"), "samanyolu", "yildiz"), (Dil.T("Bulut Denizi"), "bulut-denizi", "bulut"),
            (Dil.T("Derin Mavi"), "derin-mavi", "baloncuk"), (Dil.T("Yağmurlu Cam"), "yagmurlu-cam", "yagmur"), (Dil.T("Ateş Böcekleri"), "gol-evi", "ates"), (Dil.T("Pembe Bulutlar"), "pembe-bulutlar", "bulut"),
        };
        public static string Now => Settings.Current.LiveWall == "video" ? (Extras.On && File.Exists(Settings.Current.LiveVideo ?? "") ? "video" : "") : Effects.Any(e => e.key == Settings.Current.LiveWall) ? Settings.Current.LiveWall : "";
        public static string VideoFilter => Dil.T("Videolar|*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm|Tüm dosyalar|*.*");
        /// <summary>Acilamayan video (bicimi desteklenmiyor): ayar sayfasi soyler.</summary>
        public static volatile string BadVideo = "";

        sealed class Want { public string Id, File, Effect, Video = ""; public Native.RECT Rect; public int Pos, Amount, Ms; public bool Paused; public string Sig => Id + "|" + File + "|" + Effect + "|" + Video + "|" + Amount + "|" + Pos + "|" + Rect.left + "," + Rect.top + "," + Rect.right + "," + Rect.bottom; }
        static DispatcherTimer watch; static Dispatcher live; static List<Wallpapers.Monitor> mons; static DateTime monsAt; static Dictionary<string, string> files = new Dictionary<string, string>(); static int pos = 4;
        /// <summary>Son durum (ayar sayfasi ve test icin): "", "calisiyor", "durdu", "olmadi".</summary>
        public static volatile string State = "";

        public static void Start()
        {
            if (watch != null) return;
            watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            watch.Tick += (s, e) => Look(); watch.Start();
            Settings.Current.Changed += () => { monsAt = default; Look(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => monsAt = default;
            if (Application.Current != null) Application.Current.Exit += (s, e) => { try { live?.Invoke(new Action(CloseAll), TimeSpan.FromSeconds(2)); } catch { } };
            Look();
        }

        static void Look()
        {
            try
            {
                var s = Settings.Current; string fx = Now;
                if (fx.Length == 0 || Perf.Saver || !Theme.Motion) { if (live != null) live.BeginInvoke(new Action(CloseAll)); State = ""; return; }
                if (mons == null || (DateTime.Now - monsAt).TotalSeconds > 12)
                {
                    monsAt = DateTime.Now; mons = Wallpapers.Monitors(); pos = Wallpapers.Position();
                    files = mons.ToDictionary(m => m.Id ?? "", m => Real(Wallpapers.WindowsWallpaper(m.Id)));
                }
                bool rest = Perf.Away || GameMode.Active || (s.LiveBattery && Battery.HasBattery && !Battery.Charging);
                var screens = Screens.All();
                var l = mons.Select(m => new Want
                {
                    Id = m.Id ?? "", File = files[m.Id ?? ""], Effect = fx, Video = fx == "video" ? s.LiveVideo : "", Rect = m.Rect, Pos = pos, Amount = Math.Clamp(s.LiveAmount, 40, 160), Ms = Perf.Fluid ? 16 : 33,
                    Paused = rest || screens.Any(c => c.Bounds.left == m.Rect.left && c.Bounds.top == m.Rect.top && DockWindow.AnyMaximized(c))
                }).ToList();
                if (live == null)
                {
                    using var ready = new ManualResetEventSlim();
                    var t = new Thread(() => { live = Dispatcher.CurrentDispatcher; live.UnhandledException += (o, e) => { Program.Log(e.Exception); e.Handled = true; }; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "hareketli duvar" };
                    t.SetApartmentState(ApartmentState.STA); t.Start(); ready.Wait(5000);
                }
                live?.BeginInvoke(new Action(() => Apply(l)));
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Windows bazen silinmis dosyanin yolunu verir: kendi sakladigi kopyaya bak.</summary>
        static string Real(string p)
        {
            if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
            var c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return !string.IsNullOrEmpty(p) && File.Exists(c) ? c : "";
        }

        // ---------------- cizen is parcacigi ----------------
        sealed class Pane { public HwndSource Src; public MediaElement Video; public bool? Plays; public double Seen = -1; public int Stuck, Tries; public LiveScene Scene; public string Sig; public IntPtr Host, Carrier; }
        static readonly Dictionary<string, Pane> panes = new Dictionary<string, Pane>(); static DateTime retryAt; static bool told;

        static void Apply(List<Want> wants)
        {
            foreach (var k in panes.Keys.Where(k => !wants.Any(w => w.Id == k)).ToList()) Close(k);
            foreach (var w in wants)
            {
                // Gezgin yeniden basladiysa pencere de gitmistir: yeniden kur
                if (panes.TryGetValue(w.Id, out var p) && (p.Src.IsDisposed || !IsWindow(p.Src.Handle) || !IsWindow(p.Host) || p.Sig != w.Sig)) { Close(w.Id); p = null; }
                if (p == null)
                {
                    if (DateTime.Now < retryAt) continue;
                    p = Open(w);
                    if (p == null) { retryAt = DateTime.Now.AddSeconds(20); State = "olmadi"; if (!told) { told = true; Program.Log(new Exception("Hareketli duvar kagidi: masaustu penceresi bulunamadi")); } continue; }
                    panes[w.Id] = p;
                }
                p.Scene.Run(!w.Paused && p.Video == null, w.Ms);
                if (p.Video != null && p.Plays != !w.Paused) { p.Plays = !w.Paused; if (w.Paused) p.Video.Pause(); else p.Video.Play(); }
                if (p.Video != null && !w.Paused) Nudge(p, w.Video);
                State = w.Paused ? "durdu" : "calisiyor";
            }
        }

        static Pane Open(Want w)
        {
            IntPtr prog = FindWindow("Progman", null), host = IntPtr.Zero, icons = IntPtr.Zero; if (prog == IntPtr.Zero) return null;
            SendMessageTimeout(prog, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out _); // Gezgin'den simgelerin arkasina katman acmasini iste
            bool raised = (GetWindowLong(prog, -20) & 0x00200000) != 0; // Windows 11 24H2 ve sonrasi: her sey Progman'in icinde
            if (raised) { icons = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null); host = icons == IntPtr.Zero ? IntPtr.Zero : prog; }
            else EnumWindows((h, l) => { if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) host = FindWindowEx(IntPtr.Zero, h, "WorkerW", null); return host == IntPtr.Zero; }, IntPtr.Zero);
            if (host == IntPtr.Zero) return null;
            var at = new Native.POINT { x = w.Rect.left, y = w.Rect.top }; ScreenToClient(host, ref at);
            int cx = w.Rect.right - w.Rect.left, cy = w.Rect.bottom - w.Rect.top;
            IntPtr carrier = IntPtr.Zero, parent = host;
            if (raised)
            {
                // yeni Progman yalniz "katmanli" cocuk pencereleri gosterir; WPF kendi penceresinden o bicemi siler. Araya sade bir tasiyici konur
                carrier = CreateWindowEx(0x08080080, "Static", "", 0x46000000, at.x, at.y, cx, cy, prog, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (carrier == IntPtr.Zero) return null;
                SetLayeredWindowAttributes(carrier, 0, 255, 2); parent = carrier; at = new Native.POINT();
            }
            var src = new HwndSource(new HwndSourceParameters("Winterdeck Hareketli")
            {
                ParentWindow = parent, WindowStyle = 0x44000000 /* CHILD | CLIPSIBLINGS */, ExtendedWindowStyle = 0x08000000 | 0x80, PositionX = at.x, PositionY = at.y, Width = cx, Height = cy, UsesPerPixelOpacity = false
            });
            try
            {
                src.CompositionTarget.BackgroundColor = Color.FromRgb(0x0B, 0x10, 0x20);
                var g = new Grid { ClipToBounds = true, IsHitTestVisible = false };
                double k = src.CompositionTarget.TransformToDevice.M11; if (k <= 0) k = 1;
                if (w.File.Length > 0)
                {
                    try
                    {
                        var im = new Image { Source = Wallpapers.LoadImage(w.File, w.Pos is 4 or 5 or 2 ? Math.Max(cx, (int)(cy * 1.8)) : 0), Stretch = w.Pos == 3 ? Stretch.Uniform : w.Pos == 2 ? Stretch.Fill : w.Pos is 0 or 1 ? Stretch.None : Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                        RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); g.Children.Add(im);
                    }
                    catch (Exception ex) { Program.Log(ex); }
                }
                var scene = new LiveScene(w.Effect, w.Amount); g.Children.Add(scene); MediaElement video = null;
                if (w.Video.Length > 0) g.Children.Add(video = Film(w.Video));
                src.RootVisual = g;
                SetWindowPos(src.Handle, IntPtr.Zero, at.x, at.y, cx, cy, 0x10 | 0x40);
                if (raised)
                {
                    SetWindowPos(carrier, icons, 0, 0, 0, 0, 0x13 | 0x40); // simgelerin hemen arkasi, gorunur
                    var ww = FindWindowEx(prog, IntPtr.Zero, "WorkerW", null); if (ww != IntPtr.Zero) SetWindowPos(ww, (IntPtr)1, 0, 0, 0, 0, 0x13);
                }
                return new Pane { Src = src, Scene = scene, Video = video, Sig = w.Sig, Host = host, Carrier = carrier };
            }
            catch (Exception ex) { Program.Log(ex); src.Dispose(); if (carrier != IntPtr.Zero) DestroyWindow(carrier); return null; }
        }

        /// <summary>Windows bazen videoyu hic baslatmiyor, hata da vermiyor. Yeri ~6 sn degismeyen video bastan acilir (en cok 5 kez).</summary>
        static void Nudge(Pane p, string path)
        {
            if (BadVideo == path) return; double at = p.Video.Position.TotalMilliseconds;
            if (at != p.Seen) { p.Seen = at; p.Stuck = 0; if (at > 3000) p.Tries = 0; return; }
            if (++p.Stuck < 4 || p.Tries >= 5) return;
            p.Stuck = 0; p.Seen = -1; p.Tries++; Program.Log(new Exception("Video duvar kagidi takildi, yeniden aciliyor (" + p.Tries + "), yer " + (int)at + " ms, acildi: " + p.Video.HasVideo));
            p.Video.Close(); p.Video.Source = null; p.Video.Source = new Uri(path); p.Video.Play();
        }

        /// <summary>Kullanicinin videosu: sessiz, sona gelince basa doner. Acilamazsa altindaki resim gorunur.</summary>
        static MediaElement Film(string path)
        {
            var v = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, IsMuted = true, Volume = 0, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Source = new Uri(path) };
            v.MediaOpened += (s, e) => BadVideo = "";
            v.MediaEnded += (s, e) => { v.Position = TimeSpan.FromMilliseconds(1); v.Play(); };
            v.MediaFailed += (s, e) => { BadVideo = path; v.Visibility = Visibility.Collapsed; Program.Log(new Exception("Video duvar kagidi acilamadi: " + e.ErrorException?.Message)); };
            return v;
        }

        static void Close(string id)
        {
            if (!panes.Remove(id, out var p)) return;
            p.Scene.Run(false, 0); try { p.Video?.Close(); } catch (Exception ex) { Program.Log(ex); }
            try { p.Src.Dispose(); } catch (Exception ex) { Program.Log(ex); }
            if (p.Carrier != IntPtr.Zero) DestroyWindow(p.Carrier);
            RedrawWindow(p.Host, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4 | 0x80); // alttaki gercek duvar kagidi yeniden cizilsin
        }
        static void CloseAll() { foreach (var k in panes.Keys.ToList()) Close(k); }

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(int ex, string c, string n, uint st, int x, int y, int cx, int cy, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref Native.POINT p);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte a, uint f);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr rgn, uint f);
    }

    /// <summary>Hareketin kendisi. Her parcacigin yeri yalniz zamana bagli bir formuldur; boyut degisince ya da durup baslayinca bozulmaz.</summary>
    sealed class LiveScene : FrameworkElement
    {
        struct P { public double X, Y, Z, F; }
        readonly string fx; readonly P[] ps; readonly DispatcherTimer timer; readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch(); readonly double from;
        const int Shades = 6; readonly Brush[] shade = new Brush[Shades]; readonly Pen[] pens = new Pen[Shades];
        static readonly Geometry Leaf = G("M-7,6 C-8,-1 -3,-7 7,-7 C7,3 2,8 -7,6 Z"), Heart = G("M0,7 C-9,0 -8,-7 -3.600,-7 C-1.400,-7 0,-5 0,-4 C0,-5 1.400,-7 3.600,-7 C8,-7 9,0 0,7 Z");
        static readonly Brush Glint = Soft(); static Brush Soft() { var q = new RadialGradientBrush(Color.FromArgb(235, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)); q.Freeze(); return q; }
        static ImageSource[] frames;
        /// <summary>Kiraz yapragi: 3B yapragin 16 karesi (wallpapers/petal.png).</summary>
        static ImageSource[] Frames()
        {
            if (frames != null) return frames;
            try
            {
                using var st = typeof(LiveScene).Assembly.GetManifestResourceStream("wallpapers/petal.png");
                var bi = new System.Windows.Media.Imaging.BitmapImage(); bi.BeginInit(); bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bi.StreamSource = st; bi.EndInit(); bi.Freeze();
                int s = bi.PixelHeight; var l = new ImageSource[bi.PixelWidth / s];
                for (int i = 0; i < l.Length; i++) { var c = new System.Windows.Media.Imaging.CroppedBitmap(bi, new Int32Rect(i * s, 0, s, s)); c.Freeze(); l[i] = c; }
                return frames = l;
            }
            catch (Exception ex) { Program.Log(ex); return frames = new ImageSource[0]; }
        }
        static Geometry G(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
        /// <param name="still">Ornek kartinda duran kare icin saniye; hareketliyse null.</param>
        public LiveScene(string fx, int amount, double? still = null)
        {
            this.fx = fx; IsHitTestVisible = false; from = still ?? 20;
            int n = fx switch { "kar" => 150, "yildiz" => 46, "yagmur" => 150, "sakura" => 26, "sonbahar" => 34, "baloncuk" => 38, "ates" => 44, "bulut" => 9, "kalp" => 32, _ => 0 };
            var r = new Random(7); ps = new P[Math.Max(n > 0 ? 3 : 0, n * amount / 100)];
            for (int i = 0; i < ps.Length; i++) ps[i] = new P { X = r.NextDouble(), Y = r.NextDouble(), Z = r.NextDouble(), F = r.NextDouble() * Math.PI * 2 };
            for (int i = 0; i < Shades; i++)
            {
                double a = (i + 1.0) / Shades; Brush b;
                if (fx is "ates") { var c = Color.FromRgb(0xFF, 0xE8, 0x7A); var q = new RadialGradientBrush(); q.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * a), 255, 255, 225), 0)); q.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(190 * a), c.R, c.G, c.B), .22)); q.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(45 * a), c.R, c.G, c.B), .55)); q.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1)); b = q; }
                else
                {
                    var (c, m) = fx switch { "sakura" => (i % 2 == 0 ? 0xF9B4CCu : 0xFFD3E1u, 240.0), "sonbahar" => (new[] { 0xF29A45u, 0xD9612Bu, 0xF2C14Eu }[i % 3], 240.0), "baloncuk" => (0xCFF3FFu, 60.0), "yagmur" => (0xBFDcFFu, 150.0), "kalp" => (new[] { 0xFF8FB0u, 0xFF6F98u, 0xFFB3C8u }[i % 3], 225.0), "bulut" => (0xFFFFFFu, 200.0), _ => (0xFFFFFFu, 235.0) };
                    double al = fx is "sakura" or "sonbahar" or "kalp" ? m : fx == "bulut" ? 110 + 90 * a : m * (.25 + .75 * a);
                    b = new SolidColorBrush(Color.FromArgb((byte)al, (byte)(c >> 16), (byte)(c >> 8), (byte)c));
                }
                if (fx is "kar" or "bulut" or "baloncuk" or "yildiz")
                {
                    // kenari yumusak: yakin kar tanesi bulanik, sis dagilir, baloncugun ici bos kenari parlak
                    var q = new RadialGradientBrush(); void At(double al, double o, byte gg = 255) => q.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(al, 0, 255), fx == "baloncuk" ? (byte)205 : (byte)255, fx == "baloncuk" ? (byte)240 : (byte)255, 255), o));
                    if (fx == "bulut") { double k = 26 + 26 * a; At(k, 0); At(k * .72, .35); At(k * .25, .7); At(0, 1); }
                    else if (fx == "baloncuk") { At(10, 0); At(16, .7); At(70 + 60 * a, .9); At(150 + 70 * a, .96); At(0, 1); }
                    else { double k = fx == "yildiz" ? 60 + 190 * a : 90 + 150 * a, edge = fx == "kar" ? .75 - .45 * a : .25; At(k, 0); At(k * .9, edge); At(0, 1); }
                    b = q;
                }
                b.Freeze(); shade[i] = b;
                var pb = new SolidColorBrush(fx == "baloncuk" ? Color.FromArgb((byte)(90 + 120 * a), 0xE4, 0xFA, 0xFF) : Color.FromArgb((byte)(22 + 62 * a), 0xC8, 0xDF, 0xFF)); pb.Freeze(); pens[i] = new Pen(pb, fx == "baloncuk" ? 1.4 : .7 + a) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; pens[i].Freeze();
            }
            if (still != null) return;
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) }; timer.Tick += (s, e) => InvalidateVisual();
        }

        public void Run(bool on, int ms)
        {
            if (timer == null) return;
            if (on) { var t = TimeSpan.FromMilliseconds(ms); if (timer.Interval != t) timer.Interval = t; if (!timer.IsEnabled) { clock.Start(); timer.Start(); } }
            else if (timer.IsEnabled) { timer.Stop(); clock.Stop(); }
        }

        static double Fr(double v) => v - Math.Floor(v);
        static int S(double v) => Math.Clamp((int)(v * Shades), 0, Shades - 1);

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, t = from + clock.Elapsed.TotalSeconds; if (w < 2 || h < 2) return;
            double u = Math.Clamp(h / 1080, .12, 2.5); if (timer == null) u *= 2.6; // kucuk ornekte de belli olsun
            for (int i = 0; i < ps.Length; i++)
            {
                var p = ps[i];
                switch (fx)
                {
                    case "kar":
                        { double z = .3 + .7 * p.Z * p.Z, y = Fr(p.Y + t * .042 * z) * (h + 20) - 10, x = Fr(p.X + .006 * t * z) * w + Math.Sin(t * .5 + p.F) * 18 * u * z, r = (1.3 + 5.2 * z * z) * u; d.DrawEllipse(shade[S(z)], null, new Point(x, y), r, r); break; }
                    case "yildiz":
                        { double a = .5 + .5 * Math.Sin(t * (.5 + p.Z) + p.F), r = (.9 + 2.2 * p.Z * p.Z) * u; d.DrawEllipse(shade[S(a)], null, new Point(p.X * w, Math.Pow(p.Y, 1.3) * h * .62), r, r); break; }
                    case "yagmur":
                        { double z = .35 + .65 * p.Z, y = Fr(p.Y + t * (.75 + .6 * z)) * (h * 1.15) - h * .1, len = (16 + 26 * z) * u, x = Fr(p.X + p.Y * .1) * w * 1.1 - y * .08; d.DrawLine(pens[S(p.Z)], new Point(x, y), new Point(x - len * .08, y + len)); break; }
                    case "sakura":
                        {
                            // gercek yapragin 16 acidan resmi: dusererken doner
                            double z = .45 + .75 * p.Z, y = Fr(p.Y + t * .034 * (.6 + z)) * (h + 80) - 40, x = Fr(p.X - t * .016 * z) * (w + 120) - 60 + Math.Sin(t * .8 + p.F) * 30 * u, r = 15 * z * u; var fr = Frames(); if (fr.Length == 0) break;
                            d.PushTransform(new RotateTransform(p.F * 57 + t * 21 * (i % 2 == 0 ? 1 : -1), x, y)); d.DrawImage(fr[(int)(Fr(p.F + t * (.16 + .12 * p.Z)) * fr.Length) % fr.Length], new Rect(x - r, y - r, 2 * r, 2 * r)); d.Pop(); break;
                        }
                    case "sonbahar":
                        { double z = .5 + .5 * p.Z, y = Fr(p.Y + t * .03 * (.6 + z)) * (h + 60) - 30, x = Fr(p.X - t * .014 * z) * (w + 80) - 40 + Math.Sin(t * .8 + p.F) * 26 * u, k = u * 1.25 * z; Draw(d, Leaf, shade[i % Shades], x, y, k, k * (.45 + .55 * Math.Abs(Math.Cos(t * .9 + p.F))), p.F * 57 + t * 38 * (i % 2 == 0 ? 1 : -1)); break; }
                    case "kalp":
                        { double y = h + 30 - Fr(p.Y + t * .024 * (.6 + p.Z)) * (h + 60), x = p.X * w + Math.Sin(t * .6 + p.F) * 24 * u, k = u * (.8 + 1.1 * p.Z); Draw(d, Heart, shade[i % Shades], x, y, k, k, Math.Sin(t * .7 + p.F) * 14); break; }
                    case "baloncuk":
                        { double y = h + 30 - Fr(p.Y + t * .034 * (.5 + p.Z)) * (h + 60), x = p.X * w + Math.Sin(t * .9 + p.F) * 14 * u, r = (2.5 + 9 * p.Z * p.Z * p.Z) * u; d.DrawEllipse(shade[S(p.Z)], null, new Point(x, y), r, r * (.92 + .08 * Math.Sin(t * 3 + p.F))); d.DrawEllipse(Glint, null, new Point(x - r * .38, y - r * .42), r * .20, r * .13); break; }
                    case "ates":
                        { double a = Math.Pow(.5 + .5 * Math.Sin(t * (.7 + p.Z) + p.F), 1.6), x = (p.X + .035 * Math.Sin(t * .21 + p.F) + .015 * Math.Sin(t * .53 + p.F * 2)) * w, y = (.38 + .56 * p.Y + .03 * Math.Cos(t * .27 + p.F * 1.7)) * h, r = (8 + 11 * p.Z) * u; if (a > .06) d.DrawEllipse(shade[S(a)], null, new Point(x, y), r, r); break; }
                    case "bulut":
                        { double rx = w * (.22 + .20 * p.Z), ry = h * (.07 + .07 * p.Z), x = Fr(p.X + t * .0042 * (.5 + p.Z)) * (w + 2 * rx) - rx, y = h * (.56 + .40 * (i + .5) / ps.Length) + Math.Sin(t * .13 + p.F) * 14 * u; d.DrawEllipse(shade[S(p.Z)], null, new Point(x, y), rx, ry); break; }
                }
            }
            if (fx == "yildiz")
            {
                // her birkac saniyede bir yildiz kayar
                double every = 6.5; int no = (int)(t / every); double q = (t - no * every) / 1.25; if (timer == null) q = .55;
                if (q < 1)
                {
                    var r = new Random(no * 7919); double x = (.25 + .65 * r.NextDouble()) * w, y = (.05 + .25 * r.NextDouble()) * h, L = .34 * h, dx = -.82, dy = .42, a = Math.Sin(q * Math.PI);
                    var head = new Point(x + dx * L * q * 1.5, y + dy * L * q * 1.5); var tail = new Point(head.X - dx * L * .5 * a, head.Y - dy * L * .5 * a);
                    if ((head - tail).Length > 1) { var b = new LinearGradientBrush(Color.FromArgb((byte)(240 * a), 255, 255, 255), Color.FromArgb(0, 200, 215, 255), head, tail) { MappingMode = BrushMappingMode.Absolute }; d.DrawLine(new Pen(b, 2.4 * u) { StartLineCap = PenLineCap.Round }, head, tail); d.DrawEllipse(shade[S(a)], null, head, 2.2 * u, 2.2 * u); }
                }
            }
        }

        static void Draw(DrawingContext d, Geometry g, Brush b, double x, double y, double sx, double sy, double turn)
        {
            var m = Matrix.Identity; m.Scale(sx, sy); m.Rotate(turn); m.Translate(x, y); d.PushTransform(new MatrixTransform(m)); d.DrawGeometry(b, null, g); d.Pop();
        }
    }
}
