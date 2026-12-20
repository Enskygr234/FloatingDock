using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace FloatingDock
{
    /// <summary>
    /// Kuculmus ust kapsul: cizgi yerine goz(ler). Bakisi yalniz fare belirgin yer degistirince oynar, arada kirpar; dururken hicbir sey cizdirmez.
    /// </summary>
    sealed class Eyes : Grid
    {
        public static readonly (string key, string name, Color color)[] Palette =
        {
            ("ice", "Buz mavisi", Color.FromRgb(0x8F, 0xD8, 0xFF)), ("green", "Yeşil", Color.FromRgb(0x6E, 0xE7, 0x8B)), ("violet", "Mor", Color.FromRgb(0xB7, 0x9C, 0xFF)),
            ("pink", "Pembe", Color.FromRgb(0xFF, 0x8F, 0xC7)), ("red", "Kırmızı", Color.FromRgb(0xFF, 0x5C, 0x5C)), ("amber", "Turuncu", Color.FromRgb(0xFF, 0xB0, 0x4A)),
            ("yellow", "Sarı", Color.FromRgb(0xFF, 0xE3, 0x6B)), ("white", "Beyaz", Color.FromRgb(0xF4, 0xF7, 0xFA))
        };

        public static Color Pick
        {
            get
            {
                if (Settings.Current.EyeColor == "accent") return Theme.AccentOnDark;
                foreach (var p in Palette) if (p.key == Settings.Current.EyeColor) return p.color;
                return Palette[0].color;
            }
        }
        /// <summary>"eyes" | "eye" | "line"</summary>
        public static string Now => Settings.Current.TopRest == "line" ? "line" : Settings.Current.TopRest == "eye" ? "eye" : "eyes";
        public static (double w, double h, double top) Size(string kind) => kind == "line" ? (120, 5, 3) : kind == "eye" ? (46, 20, 2) : (52, 18, 2);

        readonly string kind;
        readonly SolidColorBrush ink = new SolidColorBrush(Pick);
        readonly TranslateTransform look = new TranslateTransform();
        readonly ScaleTransform lid = new ScaleTransform(1, 1);
        static readonly Random rnd = new Random();
        (int x, int y) gaze; bool asleep; DateTime blinkAt = DateTime.Now.AddSeconds(3);

        public Eyes(string kind)
        {
            this.kind = kind;
            var (w, h, _) = Size(kind);
            Width = w; Height = h; IsHitTestVisible = false;
            var dark = new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x17));
            if (kind == "eye")
            {
                // badem bicimli goz: ak, renkli iris, bebek, isik
                var shape = Geometry.Parse("M 5,10 C 12,0.5 34,0.5 41,10 C 34,19.5 12,19.5 5,10 Z"); shape.Freeze();
                var ball = new Canvas { Width = w, Height = h, Clip = shape };
                ball.Children.Add(new Path { Data = shape, Fill = new SolidColorBrush(Color.FromRgb(0xF2, 0xF5, 0xF8)) });
                var iris = new Canvas { RenderTransform = look };
                void Dot(double x, double y, double d, Brush b) { var e = new Ellipse { Width = d, Height = d, Fill = b }; Canvas.SetLeft(e, x - d / 2); Canvas.SetTop(e, y - d / 2); iris.Children.Add(e); }
                Dot(23, 10, 13, ink); Dot(23, 10, 6.4, dark); Dot(25.4, 7.6, 2.6, Brushes.White);
                ball.Children.Add(iris);
                ball.RenderTransform = lid; lid.CenterY = h / 2;
                Children.Add(ball);
            }
            else
            {
                // iki parlak goz
                var both = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = look };
                for (int i = 0; i < 2; i++) both.Children.Add(new Rectangle { Width = 8.5, Height = 10.5, RadiusX = 4.2, RadiusY = 4.2, Fill = ink, Margin = new Thickness(3.2, 0, 3.2, 0), RenderTransform = lid, RenderTransformOrigin = new Point(0.5, 0.5) });
                Children.Add(both);
            }
        }

        /// <summary>Kapsul saniyede birkac kez cagirir. cx, cy: gozun ekrandaki yeri; px, py: fare.</summary>
        public void Tick(double cx, double cy, double px, double py)
        {
            Tint(Sensors.CpuTemp >= Settings.Current.TopHot ? Color.FromRgb(0xFF, 0x7A, 0x55) : Pick);
            if (Perf.Saver || !Theme.Motion || !Settings.Current.EyeFollow) { if (asleep) Wake(); Turn((0, 0)); return; }
            if (IdleSeconds() > 120) { if (!asleep) { asleep = true; Turn((0, 1)); Lid(kind == "eye" ? 0.12 : 0.22, 260); } return; } // kimse yok: uyu
            if (asleep) Wake();
            double dx = px - cx, dy = py - cy, d = Math.Sqrt(dx * dx + dy * dy);
            Turn(d < 60 ? (0, 0) : ((int)Math.Round(2 * dx / d), (int)Math.Round(2 * Math.Max(0, dy) / d)));
            if (DateTime.Now < blinkAt) return;
            blinkAt = DateTime.Now.AddSeconds(4 + rnd.NextDouble() * 5);
            var b = new DoubleAnimation(1, 0.1, TimeSpan.FromMilliseconds(80)) { AutoReverse = true, FillBehavior = FillBehavior.Stop };
            Timeline.SetDesiredFrameRate(b, 30);
            lid.BeginAnimation(ScaleTransform.ScaleYProperty, b);
        }

        void Wake() { asleep = false; blinkAt = DateTime.Now.AddSeconds(2); Lid(1, 160); }
        void Lid(double to, int ms) { var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)); Timeline.SetDesiredFrameRate(a, 30); a.Completed += (s, e) => { lid.BeginAnimation(ScaleTransform.ScaleYProperty, null); lid.ScaleY = asleep ? to : 1; }; lid.BeginAnimation(ScaleTransform.ScaleYProperty, a); }

        void Tint(Color c) { if (ink.Color != c) ink.Color = c; }

        /// <summary>Bakis 5 x 3 yone yuvarlanir: fare kipirdadikca degil, yon degisince oynar.</summary>
        void Turn((int x, int y) g)
        {
            if (g == gaze) return;
            gaze = g;
            double kx = kind == "eye" ? 4.2 : 4.4, ky = kind == "eye" ? 1.3 : 1.1;
            void Go(DependencyProperty p, double to) { var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(150)) { EasingFunction = Theme.EaseOut }; Timeline.SetDesiredFrameRate(a, 30); look.BeginAnimation(p, a); }
            Go(TranslateTransform.XProperty, g.x * kx / 2 * (kind == "eye" ? 1.6 : 1.4)); Go(TranslateTransform.YProperty, g.y * ky);
        }

        /// <summary>Ayarlarda ornek: kapsulun zemini uzerinde, buyutulmus.</summary>
        public static FrameworkElement Sample(string kind)
        {
            var (w, h, _) = Size(kind);
            var back = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(h / 2), Background = new SolidColorBrush(Color.FromRgb(0x15, 0x18, 0x1C)), BorderBrush = Theme.OnDark(40), BorderThickness = new Thickness(0.7) };
            if (kind != "line") back.Child = new Eyes(kind);
            return back;
        }

        static double IdleSeconds()
        {
            var i = new LASTINPUTINFO { cbSize = 8 };
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0 : 0;
        }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    }
}
