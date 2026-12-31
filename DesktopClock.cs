using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 masaustu saati: pencerelerin arkasinda durur, tiklamayi gecirir (simgelere basilir). Dakikada bir cizilir.
    /// "dag" stilinde saat duvar kagidinin on planinin (dag, bulut, cicek) arkasina girer: wallpapers/on-*.png maskeleri.
    /// </summary>
    sealed class DesktopClock : Window
    {
        public static readonly (string key, string name)[] Styles =
            { ("", "Yok"), ("dag", "Manzaranın içinde"), ("buyuk", "Büyük"), ("yigin", "Üst üste"), ("elyazi", "El yazısı"), ("yazi", "Yazıyla"), ("duvar", "Duvar saati") };
        public static readonly (string key, string name)[] Places =
            { ("ust", "Üstte"), ("orta", "Ortada"), ("solust", "Sol üst"), ("sagust", "Sağ üst"), ("solalt", "Sol alt"), ("sagalt", "Sağ alt") };
        /// <summary>Duvar kagidi: yatay orta, rakamlarin tabani (resme oranla).</summary>
        static readonly (string id, double x, double y)[] Depth =
            { ("dag-evi", .475, .555), ("gol-evi", .36, .54), ("samanyolu", .36, .635), ("bulut-denizi", .60, .437), ("pembe-bulutlar", .42, .462), ("sakura-dali", .47, .545) };
        public static bool HasDepth(string id) => Depth.Any(d => d.id == id);
        public static string Now => Styles.Any(s => s.key == Settings.Current.DeskClock) ? Settings.Current.DeskClock : "";
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        static DesktopClock one;

        public static void Sync(DockWindow main)
        {
            try
            {
                if (Now.Length == 0) { one?.Close(); one = null; return; }
                if (one == null) { one = new DesktopClock(main); one.Show(); } else one.Build();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        readonly DockWindow dock; IntPtr hwnd; string drawn; Point at; bool exact; DateTime lookAt; string wall = "";
        readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        DesktopClock(DockWindow dock)
        {
            this.dock = dock; Title = "FloatingDock Saat"; Glass.SetupClay(this); Topmost = false; ShowActivated = false; IsHitTestVisible = false; Focusable = false;
            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle; Glass.NoActivate(hwnd);
                Native.SetWindowLongPtr(hwnd, -20, (IntPtr)((long)Native.GetWindowLongPtr(hwnd, -20) | 0x20)); // tiklama arkaya gecer
                HwndSource.FromHwnd(hwnd).AddHook(Hook); Put();
            };
            tick.Tick += (s, e) => { if (!Perf.Away) Build(); }; tick.Start();
            Closed += (s, e) => { tick.Stop(); if (one == this) one = null; };
            Build();
        }

        // hep en altta
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x0046) { int f = Marshal.ReadInt32(l, 2 * IntPtr.Size + 16); if ((f & 4) == 0) Marshal.WriteIntPtr(l, IntPtr.Size, (IntPtr)1); }
            return IntPtr.Zero;
        }

        void Build()
        {
            var s = Settings.Current; var n = DateTime.Now; string st = Now; if (st.Length == 0) return; var scr = dock.Screen;
            if ((n - lookAt).TotalSeconds > 5)
            {
                lookAt = n; wall = "";
                if (st == "dag" && s.LiveWall != "video")
                {
                    var m = Wallpapers.Monitors().FirstOrDefault(x => x.Rect.left == scr.Bounds.left && x.Rect.top == scr.Bounds.top);
                    var p = System.IO.Path.GetFileName(m == null ? "" : Wallpapers.WindowsWallpaper(m.Id) ?? "");
                    if (Wallpapers.Position() == 4) wall = Depth.FirstOrDefault(d => p.StartsWith(d.id, StringComparison.OrdinalIgnoreCase)).id ?? "";
                }
            }
            var key = string.Join("|", st, n.ToString("HH:mm d", Tr), s.DeskClockSize, s.DeskClockPlace, s.DeskClockInk, wall, scr.Bounds.left, scr.Bounds.top, scr.Bounds.right, scr.Bounds.bottom, scr.Scale, Theme.Accent);
            if (key == drawn) return; drawn = key;
            double W = scr.Width / scr.Scale, H = scr.Height / scr.Scale; exact = st == "dag";
            if (exact) Content = Scenery(n, W, H);
            else
            {
                var f = Face(st, n, InkBrush(s.DeskClockInk), true); double k = Math.Clamp(s.DeskClockSize, 50, 180) / 100.0 * Math.Clamp(H / 1000, .6, 1.8);
                Content = new Grid { Margin = new Thickness(24), LayoutTransform = new ScaleTransform(k, k), Children = { f } }; Width = Height = double.NaN; SizeToContent = SizeToContent.WidthAndHeight;
            }
            if (hwnd != IntPtr.Zero) Put();
        }

        /// <summary>Saati manzaranin icine cizer: pencere yalniz saatin kapladigi serit kadardir.</summary>
        UIElement Scenery(DateTime n, double W, double H)
        {
            var d = Depth.FirstOrDefault(x => x.id == wall); bool has = d.id != null; double iw = 1920, ih = 1080, k = Math.Max(W / iw, H / ih); // resim ekrani doldurur, tasan kisim ortadan kirpilir
            double ox = (W - iw * k) / 2, oy = (H - ih * k) / 2, cx = has ? ox + d.x * iw * k : W / 2, by = has ? oy + d.y * ih * k : H * .42;
            var g = Digits(n.ToString("HH:mm", Tr), ih * k * .345 * Math.Clamp(Settings.Current.DeskClockSize, 50, 130) / 100.0); var b = g.Bounds;
            double pad = 20, left = Math.Round(cx - b.Width / 2 - pad), top = Math.Round(by - b.Height - pad), w = Math.Ceiling(b.Width + 2 * pad), h = Math.Ceiling(b.Height + 2 * pad); at = new Point(left, top);
            var path = new Path { Data = g, Fill = InkBrush(Settings.Current.DeskClockInk), Opacity = .94, RenderTransform = new TranslateTransform(pad - b.X, pad - b.Y) };
            var host = new Canvas { Width = w, Height = h, Children = { path } };
            if (has && Mask(d.id) is { } mask)
                host.OpacityMask = new ImageBrush(mask) { ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect((left - ox) / (iw * k), (top - oy) / (ih * k), w / (iw * k), h / (ih * k)), Stretch = Stretch.Fill };
            SizeToContent = SizeToContent.Manual; Width = w; Height = h; return host;
        }

        static readonly Typeface Heavy = new Typeface(new FontFamily("Segoe UI Black, Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);
        static Geometry Digits(string t, double size)
        {
            var g = new FormattedText(t, Tr, FlowDirection.LeftToRight, Heavy, size, Brushes.White, 1).BuildGeometry(new Point()); g.Freeze(); return g;
        }
        static readonly System.Collections.Generic.Dictionary<string, BitmapSource> masks = new System.Collections.Generic.Dictionary<string, BitmapSource>();
        static BitmapSource Mask(string id)
        {
            if (masks.TryGetValue(id, out var m)) return m;
            try
            {
                using var st = typeof(DesktopClock).Assembly.GetManifestResourceStream("wallpapers/on-" + id + ".png");
                var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = st; bi.EndInit(); bi.Freeze(); masks.Clear(); return masks[id] = bi;
            }
            catch (Exception ex) { Program.Log(ex); return masks[id] = null; }
        }

        void Put()
        {
            var scr = dock.Screen; string p = Settings.Current.DeskClockPlace;
            Screens.Place(this, scr, sc =>
            {
                var b = scr.Bounds; if (exact) return (b.left + at.X * sc, b.top + at.Y * sc);
                double w = ActualWidth * sc, h = ActualHeight * sc, side = 26 * sc, top = 54 * sc, bottom = 96 * sc;
                double x = p is "solust" or "solalt" ? b.left + side : p is "sagust" or "sagalt" ? b.right - w - side : (b.left + b.right - w) / 2;
                double y = p is "solalt" or "sagalt" ? b.bottom - h - bottom : p == "orta" ? (b.top + b.bottom - h) / 2 - 20 * sc : b.top + top; return (x, y);
            });
            SetWindowPos(hwnd, (IntPtr)1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }

        // ---------------- yuzler ----------------
        public static Brush InkBrush(string k) => k switch { "koyu" => new SolidColorBrush(Color.FromRgb(0x1B, 0x20, 0x2B)), "vurgu" => Theme.Brush(Theme.Accent), _ => Brushes.White };
        static readonly FontFamily Big = new FontFamily("Segoe UI Variable Display, Segoe UI"), Hand = new FontFamily("Segoe Script, Ink Free, Segoe Print, Segoe UI"), Serif = new FontFamily("Georgia, Times New Roman");
        static TextBlock T(string t, double size, FontWeight w, Brush ink, FontFamily f = null, double op = 1) => new TextBlock { Text = t, FontSize = size, FontWeight = w, Foreground = ink, FontFamily = f ?? Big, Opacity = op, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };

        /// <summary>Tek saat yuzu. Ayar sayfasindaki ornekler de bunu kullanir.</summary>
        public static FrameworkElement Face(string style, DateTime n, Brush ink, bool shadow)
        {
            string date = n.ToString("d MMMM dddd", Tr); FrameworkElement r;
            if (style == "duvar") return Wall(n);
            var sp = new StackPanel(); r = sp;
            switch (style)
            {
                case "yigin":
                    {
                        var a = T(n.ToString("HH"), 190, FontWeights.Black, ink); var b = T(n.ToString("mm"), 190, FontWeights.Black, ink, null, .55);
                        foreach (var t in new[] { a, b }) { t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.LineHeight = 156; t.FontFamily = new FontFamily("Segoe UI Black, Segoe UI"); }
                        sp.Children.Add(a); sp.Children.Add(b); var d = T(date, 22, FontWeights.SemiBold, ink); d.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(d); break;
                    }
                case "elyazi":
                    { var a = T(n.ToString("HH:mm"), 118, FontWeights.Normal, ink, Hand); var d = T(date, 28, FontWeights.Normal, ink, Hand); d.Margin = new Thickness(0, -8, 0, 0); sp.Children.Add(a); sp.Children.Add(d); break; }
                case "yazi":
                    {
                        var (a, b) = Words(n.Hour, n.Minute); sp.Children.Add(T("Saat", 26, FontWeights.Normal, ink, Serif, .85)); sp.Children.Add(T(a, 68, FontWeights.Normal, ink, Serif)); if (b.Length > 0) sp.Children.Add(T(b, 68, FontWeights.Normal, ink, Serif));
                        var d = T(date, 20, FontWeights.Normal, ink, Serif, .85); d.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(d); break;
                    }
                default:
                    { var a = T(n.ToString("HH:mm"), 150, FontWeights.SemiBold, ink); a.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; a.LineHeight = 150; sp.Children.Add(a); sp.Children.Add(T(date, 25, FontWeights.SemiBold, ink)); break; }
            }
            if (shadow) r.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 2, Opacity = ink is SolidColorBrush { Color: var c } && Theme.Luminance(c) < .2 ? 0 : .38, Direction = 270 };
            return r;
        }

        static readonly string[] Past = { "on ikiyi", "biri", "ikiyi", "üçü", "dördü", "beşi", "altıyı", "yediyi", "sekizi", "dokuzu", "onu", "on biri" }, To = { "on ikiye", "bire", "ikiye", "üçe", "dörde", "beşe", "altıya", "yediye", "sekize", "dokuza", "ona", "on bire" },
            Plain = { "on iki", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz", "on", "on bir" }, Tens = { "", "on", "yirmi" };
        static string Num(int m) => m == 15 ? "çeyrek" : ((Tens[m / 10] + " " + (m % 10 == 0 ? "" : Plain[m % 10])).Trim());
        /// <summary>14:07 -> "ikiyi", "yedi geçiyor"; 14:45 -> "üçe", "çeyrek var".</summary>
        public static (string a, string b) Words(int h, int m)
        {
            h %= 12; if (m == 0) return ("tam " + Plain[h], ""); if (m == 30) return (h == 0 ? "yarım" : Plain[h] + " buçuk", "");
            return m < 30 ? (Past[h], Num(m) + " geçiyor") : (To[(h + 1) % 12], Num(60 - m) + " var");
        }

        /// <summary>Ahsap cerceveli eski duvar saati.</summary>
        static FrameworkElement Wall(DateTime n)
        {
            const double S = 300, C = S / 2; SolidColorBrush B(uint c) => new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c));
            var cv = new Canvas { Width = S, Height = S };
            void Disc(double r, Brush f, Brush line = null, double lw = 0, Effect fx = null) { var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = f, Stroke = line, StrokeThickness = lw, Effect = fx }; Canvas.SetLeft(e, C - r); Canvas.SetTop(e, C - r); cv.Children.Add(e); }
            Disc(148, new LinearGradientBrush(Color.FromRgb(0x8A, 0x55, 0x2E), Color.FromRgb(0x4A, 0x2A, 0x15), 60), null, 0, new DropShadowEffect { BlurRadius = 26, ShadowDepth = 7, Opacity = .5, Direction = 270 });
            Disc(138, null, new LinearGradientBrush(Color.FromRgb(0x5A, 0x34, 0x1B), Color.FromRgb(0x9C, 0x66, 0x3B), 60), 3);
            Disc(126, B(0x3A2212)); Disc(123, B(0xC29A55)); Disc(119, new RadialGradientBrush(Color.FromRgb(0xFB, 0xF5, 0xE6), Color.FromRgb(0xEC, 0xDF, 0xC2)));
            for (int i = 0; i < 60; i++) { bool five = i % 5 == 0; cv.Children.Add(new Line { X1 = C, X2 = C, Y1 = C - 113, Y2 = C - (five ? 105 : 109), Stroke = B(0x3B2A1C), StrokeThickness = five ? 2.6 : 1.1, RenderTransform = new RotateTransform(i * 6, C, C) }); }
            var rom = new[] { "XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
            for (int i = 0; i < 12; i++)
            {
                var t = T(rom[i], 23, FontWeights.Bold, B(0x2E2016), Serif); t.Width = 60; t.Height = 30; double a = i * Math.PI / 6; Canvas.SetLeft(t, C + 86 * Math.Sin(a) - 30); Canvas.SetTop(t, C - 86 * Math.Cos(a) - 15); cv.Children.Add(t);
            }
            void Handle(string d, double turn) => cv.Children.Add(new Path { Data = Geometry.Parse(d), Fill = B(0x1E1510), RenderTransform = new TransformGroup { Children = { new RotateTransform(turn), new TranslateTransform(C, C) } } });
            Handle("M-3.500,14 L-4.500,-38 C-13,-46 -8,-58 0,-70 C8,-58 13,-46 4.500,-38 L3.500,14 Z", (n.Hour % 12 + n.Minute / 60.0) * 30);
            Handle("M-2.800,20 L-3.200,-66 C-9,-73 -5,-84 0,-102 C5,-84 9,-73 3.200,-66 L2.800,20 Z", n.Minute * 6);
            Disc(7, B(0x1E1510)); Disc(3, B(0xC29A55)); return cv;
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    }
}
