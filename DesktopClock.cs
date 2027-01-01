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
            { ("", Dil.T("Yok")), ("dag", Dil.T("Manzaranın içinde")), ("buyuk", Dil.T("Büyük")), ("yigin", Dil.T("Üst üste")), ("elyazi", Dil.T("El yazısı")), ("yazi", Dil.T("Yazıyla")), ("duvar", Dil.T("Duvar saati")) };
        public static readonly (string key, string name)[] Places =
            { ("ust", Dil.T("Üstte")), ("orta", Dil.T("Ortada", "Center")), ("solust", Dil.T("Sol üst")), ("sagust", Dil.T("Sağ üst")), ("solalt", Dil.T("Sol alt")), ("sagalt", Dil.T("Sağ alt")) };
        /// <summary>Rakamlarin dokusu. "cam": arkadaki resim icinden bulanik gorunur, kenari isik alir.</summary>
        public static readonly (string key, string name)[] Inks =
            { ("beyaz", Dil.T("Beyaz")), ("cam", Dil.T("Cam")), ("cizgi", Dil.T("Çizgi")), ("altin", Dil.T("Altın")), ("vurgu", Dil.T("Vurgu")), ("koyu", Dil.T("Koyu")) };
        /// <summary>Duvar kagidi: yatay orta, rakamlarin tabani (resme oranla).</summary>
        static readonly (string id, double x, double y)[] Depth =
            { ("dag-evi", .475, .555), ("gol-evi", .36, .54), ("samanyolu", .36, .635), ("bulut-denizi", .60, .437), ("pembe-bulutlar", .42, .462), ("sakura-dali", .47, .545) };
        public static bool HasDepth(string id) => Depth.Any(d => d.id == id);
        public static string Now => Extras.On && Styles.Any(s => s.key == Settings.Current.DeskClock) ? Settings.Current.DeskClock : "";
        static CultureInfo Tr => Dil.Culture;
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

        readonly DockWindow dock; IntPtr hwnd; string drawn; Point at; DateTime lookAt; string wall = "", file = "";
        readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

        DesktopClock(DockWindow dock)
        {
            this.dock = dock; Title = "Winterdeck Saat"; Glass.SetupClay(this); Topmost = false; ShowActivated = false; IsHitTestVisible = false; Focusable = false;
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
                lookAt = n; wall = file = "";
                var m = Wallpapers.Monitors().FirstOrDefault(x => x.Rect.left == scr.Bounds.left && x.Rect.top == scr.Bounds.top);
                var p = m == null ? "" : Wallpapers.WindowsWallpaper(m.Id) ?? "";
                if (s.LiveWall != "video" && Wallpapers.Position() == 4 && System.IO.File.Exists(p)) { file = p; p = System.IO.Path.GetFileName(p); wall = Depth.FirstOrDefault(d => p.StartsWith(d.id, StringComparison.OrdinalIgnoreCase)).id ?? ""; }
            }
            var key = string.Join("|", st, n.ToString("HH:mm d", Tr), s.DeskClockSize, s.DeskClockPlace, s.DeskClockInk, s.DeskClockBox, wall, file, scr.Bounds.left, scr.Bounds.top, scr.Bounds.right, scr.Bounds.bottom, scr.Scale, Theme.Accent);
            if (key == drawn) return; drawn = key;
            double W = scr.Width / scr.Scale, H = scr.Height / scr.Scale; var blur = s.DeskClockInk == "cam" || s.DeskClockBox ? Frost(file) : null;
            // resim ekrani doldurur, tasan kisim ortadan kirpilir: ekrandaki bir dikdortgenin resimdeki yeri
            Rect Part(Rect r, double iw, double ih) { double q = Math.Max(W / iw, H / ih), ox = (W - iw * q) / 2, oy = (H - ih * q) / 2; return new Rect((r.X - ox) / (iw * q), (r.Y - oy) / (ih * q), r.Width / (iw * q), r.Height / (ih * q)); }
            Brush Behind(Rect r) => blur == null ? null : new ImageBrush(blur) { ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = Part(r, blur.PixelWidth, blur.PixelHeight), ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, r.Width, r.Height), Stretch = Stretch.Fill };
            Canvas face; Rect box;
            if (st == "dag")
            {
                var d = Depth.FirstOrDefault(x => x.id == wall); bool has = d.id != null; double q = Math.Max(W / 1920, H / 1080), ox = (W - 1920 * q) / 2, oy = (H - 1080 * q) / 2, cx = has ? ox + d.x * 1920 * q : W / 2, by = has ? oy + d.y * 1080 * q : H * .42;
                var g = Line(n.ToString("HH:mm", Tr), Heavy, 1080 * q * .345 * Math.Clamp(s.DeskClockSize, 50, 130) / 100.0, 0); var b = g.Bounds; const double pad = 24;
                box = new Rect(Math.Round(cx - b.Width / 2 - pad), Math.Round(by - b.Height - pad), Math.Ceiling(b.Width + 2 * pad), Math.Ceiling(b.Height + 2 * pad));
                face = Paint(new[] { (Move(g, pad - b.X, pad - b.Y), 1.0, false) }, box.Size, s.DeskClockInk, Behind(box), null, false);
                if (has && Mask(d.id) is { } mask) face.OpacityMask = new ImageBrush(mask) { ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = Part(box, 1920, 1080), Stretch = Stretch.Fill };
            }
            else
            {
                double k = Math.Clamp(s.DeskClockSize, 50, 180) / 100.0 * Math.Clamp(H / 1000, .6, 1.8); var size = Measure(st, n, k); var o = Spot(s.DeskClockPlace, W, H, size); box = new Rect(Math.Round(o.X), Math.Round(o.Y), Math.Ceiling(size.Width), Math.Ceiling(size.Height));
                face = Face(st, n, s.DeskClockInk, k, Behind(box), s.DeskClockBox, true);
            }
            at = box.TopLeft; Content = face; Width = box.Width; Height = box.Height;
            if (hwnd != IntPtr.Zero) Put();
        }

        static Point Spot(string p, double W, double H, Size z)
        {
            double x = p is "solust" or "solalt" ? 10 : p is "sagust" or "sagalt" ? W - z.Width - 10 : (W - z.Width) / 2;
            return new Point(x, p is "solalt" or "sagalt" ? H - z.Height - 84 : p == "orta" ? (H - z.Height) / 2 - 20 : 40);
        }

        static string frostOf; static BitmapSource frost;
        /// <summary>Duvar kagidinin bulanik kucuk kopyasi: cam rakamlarin icinden bu gorunur.</summary>
        static BitmapSource Frost(string path)
        {
            if (string.IsNullOrEmpty(path)) return null; if (path == frostOf) return frost;
            frostOf = path; frost = null;
            try
            {
                var im = Wallpapers.LoadImage(path, 640); double w = 640, h = Math.Round(640.0 * im.PixelHeight / im.PixelWidth);
                var v = new Image { Source = im, Width = w, Height = h, Stretch = Stretch.Fill, Effect = new BlurEffect { Radius = 14, KernelType = KernelType.Gaussian } };
                // kenarlar bulaniklasirken seffaflasmasin: ayni resim altta durur
                var g = new Grid { Width = w, Height = h, Children = { new Image { Source = im, Stretch = Stretch.Fill }, v } }; g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout();
                var t = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32); t.Render(g); t.Freeze(); return frost = t;
            }
            catch (Exception ex) { Program.Log(ex); return null; }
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
            var scr = dock.Screen; Screens.Place(this, scr, sc => (scr.Bounds.left + at.X * sc, scr.Bounds.top + at.Y * sc));
            SetWindowPos(hwnd, (IntPtr)1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }

        // ---------------- yuzler ----------------
        static Typeface F(string f, FontWeight w) => new Typeface(new FontFamily(f), FontStyles.Normal, w, FontStretches.Normal);
        static readonly Typeface Heavy = F("Segoe UI Black, Segoe UI", FontWeights.Black), Semi = F("Segoe UI Variable Display, Segoe UI", FontWeights.SemiBold), Hand = F("Segoe Script, Ink Free, Segoe Print, Segoe UI", FontWeights.Normal), Serif = F("Georgia, Times New Roman", FontWeights.Normal);
        static Geometry Line(string t, Typeface f, double size, double y)
        {
            var x = new FormattedText(t, Tr, FlowDirection.LeftToRight, f, size, Brushes.White, 1); var g = x.BuildGeometry(new Point(-x.WidthIncludingTrailingWhitespace / 2, y - x.Baseline)); g.Freeze(); return g;
        }
        static Geometry Move(Geometry g, double x, double y, double k = 1) { var c = g.Clone(); c.Transform = new MatrixTransform(k, 0, 0, k, x, y); c.Freeze(); return c; }

        /// <summary>Satirlar: sekil, opaklik, kucuk yazi mi (kucuk yazi her dokuda duz kalir ki okunsun).</summary>
        static (Geometry g, double op, bool small)[] Lines(string style, DateTime n)
        {
            string t = n.ToString("HH:mm", Tr), date = n.ToString(Dil.T("d MMMM dddd", "dddd, d MMMM"), Tr);
            switch (style)
            {
                case "yigin": return new[] { (Line(n.ToString("HH"), Heavy, 190, 0), 1.0, false), (Line(n.ToString("mm"), Heavy, 190, 152), .62, false), (Line(date, Semi, 23, 196), .95, true) };
                case "elyazi": return new[] { (Line(t, Hand, 122, 0), 1.0, false), (Line(date, Hand, 27, 64), .95, true) };
                case "yazi":
                    {
                        var (a, b) = Words(n.Hour, n.Minute); double y = 74; var l = new System.Collections.Generic.List<(Geometry, double, bool)> { (Line(Dil.T("Saat", "It is"), Serif, 27, 0), .9, true), (Line(a, Serif, 74, y), 1.0, false) };
                        if (b.Length > 0) l.Add((Line(b, Serif, 74, y += 80), 1.0, false)); l.Add((Line(date, Serif, 22, y + 50), .9, true)); return l.ToArray();
                    }
                default: return new[] { (Line(t, Semi, 156, 0), 1.0, false), (Line(date, Semi, 26, 46), .95, true) };
            }
        }
        const double Pad = 30;
        static Rect Bounds((Geometry g, double op, bool small)[] l) { var r = Rect.Empty; foreach (var x in l) r.Union(x.g.Bounds); r.Inflate(Pad, Pad); return r; }
        static Size Measure(string st, DateTime n, double k) { if (st == "duvar") return new Size(340 * k, 340 * k); var b = Bounds(Lines(st, n)); return new Size(b.Width * k, b.Height * k); }

        /// <summary>Tek saat yuzu. Ayar sayfasindaki ornekler de bunu kullanir.</summary>
        public static Canvas Face(string style, DateTime n, string ink, double k = 1, Brush behind = null, bool box = false, bool shadow = false)
        {
            if (style == "dag") style = "buyuk"; var z = Measure(style, n, k);
            if (style == "duvar") { var w = Wall(n); w.RenderTransform = new MatrixTransform(k, 0, 0, k, 20 * k, 20 * k); return new Canvas { Width = z.Width, Height = z.Height, Children = { w } }; }
            var l = Lines(style, n); var b = Bounds(l);
            return Paint(l.Select(x => (Move(x.g, -b.X * k, -b.Y * k, k), x.op, x.small)).ToArray(), z, ink, behind, box ? new RectangleGeometry(new Rect(3, 3, Math.Max(1, z.Width - 6), Math.Max(1, z.Height - 6)), 26 * k, 26 * k) : null, shadow);
        }

        static LinearGradientBrush Grad(double angle, params (uint argb, double at)[] c)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle == 90 ? new Point(0, 1) : new Point(1, 1) }; foreach (var (v, o) in c) g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v), o)); g.Freeze(); return g;
        }

        static Canvas Paint((Geometry g, double op, bool small)[] l, Size z, string ink, Brush behind, Geometry box, bool shadow)
        {
            var cv = new Canvas { Width = z.Width, Height = z.Height }; bool dark = ink == "koyu";
            void Add(Geometry g, Brush fill, double op = 1, Brush stroke = null, double sw = 0, Effect fx = null, Geometry clip = null) => cv.Children.Add(new Path { Data = g, Fill = fill, Opacity = op, Stroke = stroke, StrokeThickness = sw, StrokeLineJoin = PenLineJoin.Round, Effect = fx, Clip = clip });
            // cam: bulanik arka plan + yukaridan isik + kenarda ince parlama; kenar cizgisi seklin disina tasmaz
            void Glass(Geometry g, double light, double edge)
            {
                if (behind != null) Add(g, behind);
                Add(g, Grad(90, ((uint)(light * 255) << 24 | 0xFFFFFF, 0), ((uint)(light * .38 * 255) << 24 | 0xFFFFFF, .6), ((uint)(light * .62 * 255) << 24 | 0xFFFFFF, 1)));
                Add(g, null, 1, Grad(45, (0xF5FFFFFF, 0), (0x48FFFFFF, .45), (0x30FFFFFF, .6), (0xC8FFFFFF, 1)), edge * 2, null, g);
            }
            if (box != null) { Add(box, new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), 1, null, 0, new BlurEffect { Radius = 16 }); Glass(box, .26, 1.1); }
            var all = new GeometryGroup { FillRule = FillRule.Nonzero }; foreach (var x in l) if (ink != "cizgi" || x.small) all.Children.Add(x.g); all.Freeze();
            if (shadow && !dark && all.Children.Count > 0) Add(all, Brushes.Black, box != null ? .22 : ink == "cam" ? .42 : .34, null, 0, new BlurEffect { Radius = 18 });
            double thick = Math.Clamp(z.Height / 110, 1.4, 3.2);
            foreach (var (g, op, small) in l)
            {
                if (small) { Add(g, dark ? InkBrush("koyu") : ink == "vurgu" ? InkBrush(ink) : Brushes.White, op); continue; }
                if (ink == "cam") Glass(g, .62, thick * .7);
                else if (ink == "cizgi") Add(g, null, op, Brushes.White, thick);
                else if (ink == "altin") { Add(g, Grad(90, (0xFFFFF3C9, 0), (0xFFE9BE5B, .42), (0xFFB9812B, .56), (0xFFF6D98A, .8), (0xFFC08A33, 1)), op); Add(g, null, op, Grad(45, (0xE0FFFBE8, 0), (0x20FFFFFF, .5), (0xA0FFF1C4, 1)), thick * .9, null, g); }
                else Add(g, InkBrush(ink), op);
            }
            return cv;
        }
        static Brush InkBrush(string k) => k switch { "koyu" => new SolidColorBrush(Color.FromRgb(0x1B, 0x20, 0x2B)), "vurgu" => Theme.Brush(Theme.Accent), _ => Brushes.White };

        static readonly string[] Past = { "on ikiyi", "biri", "ikiyi", "üçü", "dördü", "beşi", "altıyı", "yediyi", "sekizi", "dokuzu", "onu", "on biri" }, To = { "on ikiye", "bire", "ikiye", "üçe", "dörde", "beşe", "altıya", "yediye", "sekize", "dokuza", "ona", "on bire" },
            Plain = { "on iki", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz", "on", "on bir" }, Tens = { "", "on", "yirmi" };
        static string Num(int m) => m == 15 ? "çeyrek" : ((Tens[m / 10] + " " + (m % 10 == 0 ? "" : Plain[m % 10])).Trim());
        /// <summary>14:07 -> "ikiyi", "yedi geçiyor"; 14:45 -> "üçe", "çeyrek var".</summary>
        public static (string a, string b) Words(int h, int m)
        {
            if (Dil.En) return WordsEn(h, m);
            h %= 12; if (m == 0) return ("tam " + Plain[h], ""); if (m == 30) return (h == 0 ? "yarım" : Plain[h] + " buçuk", "");
            return m < 30 ? (Past[h], Num(m) + " geçiyor") : (To[(h + 1) % 12], Num(60 - m) + " var");
        }

        static readonly string[] PlainEn = { "twelve", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven" },
            TeensEn = { "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
        static string NumEn(int m) => m == 15 ? "quarter" : m < 10 ? PlainEn[m] : m < 20 ? TeensEn[m - 10] : m == 20 ? "twenty" : "twenty-" + PlainEn[m - 20];
        /// <summary>14:07 -> "seven past", "two"; 14:45 -> "quarter to", "three".</summary>
        static (string a, string b) WordsEn(int h, int m)
        {
            h %= 12; if (m == 0) return (PlainEn[h], "o'clock"); if (m == 30) return ("half past", PlainEn[h]);
            return m < 30 ? (NumEn(m) + " past", PlainEn[h]) : (NumEn(60 - m) + " to", PlainEn[(h + 1) % 12]);
        }

        /// <summary>Ahsap cerceveli eski duvar saati.</summary>
        static Canvas Wall(DateTime n)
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
                var t = new TextBlock { Text = rom[i], FontSize = 23, FontWeight = FontWeights.Bold, Foreground = B(0x2E2016), FontFamily = new FontFamily("Georgia, Times New Roman"), TextAlignment = TextAlignment.Center }; t.Width = 60; t.Height = 30; double a = i * Math.PI / 6; Canvas.SetLeft(t, C + 86 * Math.Sin(a) - 30); Canvas.SetTop(t, C - 86 * Math.Cos(a) - 15); cv.Children.Add(t);
            }
            void Handle(string d, double turn) => cv.Children.Add(new Path { Data = Geometry.Parse(d), Fill = B(0x1E1510), RenderTransform = new TransformGroup { Children = { new RotateTransform(turn), new TranslateTransform(C, C) } } });
            Handle("M-3.500,14 L-4.500,-38 C-13,-46 -8,-58 0,-70 C8,-58 13,-46 4.500,-38 L3.500,14 Z", (n.Hour % 12 + n.Minute / 60.0) * 30);
            Handle("M-2.800,20 L-3.200,-66 C-9,-73 -5,-84 0,-102 C5,-84 9,-73 3.200,-66 L2.800,20 Z", n.Minute * 6);
            Disc(7, B(0x1E1510)); Disc(3, B(0xC29A55)); return cv;
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    }
}
