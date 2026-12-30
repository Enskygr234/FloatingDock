using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace FloatingDock
{
    /// <summary>
    /// v2.3: alt dock'un temalari. Her temanin acik ve koyu tonu var (yazi ve simgeler Theme'in murekkebiyle hep okunur),
    /// kenarina konan susleri ve arada bir suzulen kucuk parcalari olur. Zemin yukaridan asagi gecislidir (ShadowPill ortayi yatay gerer).
    /// </summary>
    static class DockLook
    {
        public static readonly (string key, string name, string desc)[] All =
        {
            ("plain", "Sade", "Süssüz, düz renk"),
            ("sakura", "Sakura", "Pembe, kiraz çiçekli"),
            ("cloud", "Bulut", "Gök mavisi, yumuşak bulutlar"),
            ("candy", "Şeker", "Pembe mor, renkli şekerler"),
            ("berry", "Çilek", "Çilekli, tatlı kırmızı"),
            ("meadow", "Papatya", "Yeşil çayır, papatyalar"),
            ("night", "Yıldızlı Gece", "Ay ve yıldızlar"),
            ("ocean", "Okyanus", "Balık ve baloncuklar"),
            ("autumn", "Sonbahar", "Sıcak tonlar, yapraklar"),
        };

        public static string Now => Known(Settings.Current.DockLook);
        public static string Known(string k) => All.Any(a => a.key == k) ? k : "plain";

        static Color C(uint rgb, byte a = 255) => Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static SolidColorBrush B(uint rgb, byte a = 255) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }

        /// <summary>Ust ve alt ton, kenar cizgisi; sade temada null.</summary>
        static (uint top, uint bottom, uint line)? Tones(string k, bool dark) => k switch
        {
            "sakura" => dark ? (0x4E2539u, 0x351A29u, 0xFFA9C9u) : (0xFFF1F6u, 0xFBD3E1u, 0xF29BBBu),
            "cloud" => dark ? (0x243D60u, 0x1A2B47u, 0xA9D3FFu) : (0xF0F8FFu, 0xCFE6FAu, 0x8FC1EAu),
            "candy" => dark ? (0x4A2A57u, 0x2D2C5Cu, 0xFFB3EAu) : (0xFFE9F6u, 0xE2DEFFu, 0xD9A3E8u),
            "berry" => dark ? (0x5A2130u, 0x3D1520u, 0xFF9FAEu) : (0xFFF0F0u, 0xFFD0D6u, 0xF08A99u),
            "meadow" => dark ? (0x28452Eu, 0x1A3020u, 0xB6E59Eu) : (0xF1F9E7u, 0xD3EBC1u, 0x97C97Fu),
            "night" => dark ? (0x111B3Cu, 0x232F66u, 0x9FB4FFu) : (0xEEF0FFu, 0xD3D8F8u, 0x9AA5E6u),
            "ocean" => dark ? (0x105078u, 0x0A2D50u, 0x9FE6FFu) : (0xE6F7FCu, 0xBFE4F2u, 0x74BEDAu),
            "autumn" => dark ? (0x5C3219u, 0x3A2110u, 0xF2B26Bu) : (0xFFF3E0u, 0xF8DAB2u, 0xE0A15Cu),
            _ => ((uint, uint, uint)?)null
        };

        /// <summary>Dolgu. Opaklik ayari burada uygulanir. Sade: temanin duz dolgusu (fallback).</summary>
        public static Brush Fill(string k, bool dark, double opacity, Brush fallback)
        {
            if (Tones(k, dark) is not { } t) return fallback;
            byte a = (byte)(255 * Math.Clamp(opacity, 0.4, 1));
            var g = new LinearGradientBrush(C(t.top, a), C(t.bottom, a), 90); g.Freeze(); return g;
        }
        public static Brush Fill() => Fill(Now, Theme.Dark, Settings.Current.DockOpacity / 100.0, Theme.PillBrush());

        public static Border Rim(string k, bool dark, double radius, Func<Border> fallback) => Tones(k, dark) is not { } t ? fallback() :
            new Border { CornerRadius = new CornerRadius(radius), IsHitTestVisible = false, BorderThickness = new Thickness(1.2), BorderBrush = B(t.line, (byte)(dark ? 95 : 170)) };

        // ---------------- susler ----------------

        /// <summary>Tombul bulut.</summary>
        public static FrameworkElement Cloud(double s, bool dark = false, byte alpha = 255)
        {
            var c = new Canvas { Width = s, Height = s * 0.62, VerticalAlignment = VerticalAlignment.Center };
            var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            g.Children.Add(new EllipseGeometry(new Point(s * .26, s * .40), s * .2, s * .2));
            g.Children.Add(new EllipseGeometry(new Point(s * .50, s * .28), s * .27, s * .27));
            g.Children.Add(new EllipseGeometry(new Point(s * .76, s * .40), s * .21, s * .21));
            g.Children.Add(new RectangleGeometry(new Rect(s * .22, s * .36, s * .58, s * .25), s * .12, s * .12)); g.Freeze();
            c.Children.Add(new Path { Data = g, Fill = B(dark ? 0xC9E0FAu : 0xFFFFFFu, alpha) });
            return c;
        }

        /// <summary>Gulen kucuk bulut: iki goz, yanak, agiz.</summary>
        static FrameworkElement HappyCloud(double s, bool dark)
        {
            var c = (Canvas)Cloud(s, dark);
            foreach (var x in new[] { .39, .61 })
            {
                var e = new Ellipse { Width = s * .065, Height = s * .08, Fill = B(0x33506E) }; Canvas.SetLeft(e, s * x - s * .032); Canvas.SetTop(e, s * .32); c.Children.Add(e);
                var y = new Ellipse { Width = s * .1, Height = s * .055, Fill = B(0xFF9DB8, 190) }; Canvas.SetLeft(y, s * (x < .5 ? .27 : .63)); Canvas.SetTop(y, s * .415); c.Children.Add(y);
            }
            var m = new Path { Stroke = B(0x33506E), StrokeThickness = Math.Max(1, s * .03), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Data = Geometry.Parse(FormattableString.Invariant($"M{s * .46},{s * .42} Q{s * .5},{s * .47} {s * .54},{s * .42}")) };
            c.Children.Add(m); return c;
        }

        public static FrameworkElement Strawberry(double s, double turn = 0)
        {
            var c = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new RotateTransform(turn, s / 2, s / 2) };
            var g = new Canvas { RenderTransform = new ScaleTransform(s / 20, s / 20) };
            g.Children.Add(new Path { Data = Geometry.Parse("M10,19.500 C5,17.500 1.500,12 2,8 C2.400,4.800 6,4 10,5 C14,4 17.600,4.800 18,8 C18.500,12 15,17.500 10,19.500 Z"), Fill = B(0xF0475E) });
            g.Children.Add(new Path { Data = Geometry.Parse("M10,6 L5,7.500 L6.500,4.500 L3.500,2.800 L8,3 L10,0.300 L12,3 L16.500,2.800 L13.500,4.500 L15,7.500 Z"), Fill = B(0x4DB160), StrokeLineJoin = PenLineJoin.Round, Stroke = B(0x4DB160), StrokeThickness = 0.8 });
            foreach (var (x, y) in new[] { (5.5, 10.0), (10.0, 9.5), (14.0, 10.0), (7.5, 13.5), (12.2, 13.5), (9.8, 16.6) })
            { var d = new Ellipse { Width = 1.2, Height = 1.9, Fill = B(0xFFE3A0) }; Canvas.SetLeft(d, x - .6); Canvas.SetTop(d, y - .9); g.Children.Add(d); }
            c.Children.Add(g); return c;
        }

        public static FrameworkElement Daisy(double s, double turn = 0)
        {
            var c = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new RotateTransform(turn, s / 2, s / 2) };
            double m = s / 2, w = s * .24, h = s * .46;
            for (int i = 0; i < 9; i++)
            {
                var p = new Ellipse { Width = w, Height = h, Fill = B(i % 2 == 0 ? 0xFFFFFFu : 0xF6F8F2u), Stroke = B(0xB9CDB0, 130), StrokeThickness = .5, RenderTransform = new RotateTransform(i * 40, w / 2, h) };
                Canvas.SetLeft(p, m - w / 2); Canvas.SetTop(p, m - h); c.Children.Add(p);
            }
            var o = new Ellipse { Width = s * .32, Height = s * .32, Fill = B(0xFFC93C) }; Canvas.SetLeft(o, m - s * .16); Canvas.SetTop(o, m - s * .16); c.Children.Add(o);
            return c;
        }

        /// <summary>Ambalajli yuvarlak seker.</summary>
        public static FrameworkElement Candy(double s, uint color, double turn = 0)
        {
            var c = new Canvas { Width = s, Height = s * .6, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new RotateTransform(turn, s / 2, s * .3) };
            var g = new Canvas { RenderTransform = new ScaleTransform(s / 24, s / 24) };
            g.Children.Add(new Path { Data = Geometry.Parse("M7,7 L0.800,2.500 L2,7 L0.800,11.500 Z M17,7 L23.200,2.500 L22,7 L23.200,11.500 Z"), Fill = B(color, 210) });
            var e = new Ellipse { Width = 13, Height = 13, Fill = B(color) }; Canvas.SetLeft(e, 5.5); Canvas.SetTop(e, .5); g.Children.Add(e);
            g.Children.Add(new Path { Data = Geometry.Parse("M9,2 Q12.500,7 9.500,12 M14.500,1.900 Q17.500,7 14.500,12"), Stroke = B(0xFFFFFF, 215), StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            c.Children.Add(g); return c;
        }

        /// <summary>Kapsulun kenarina konan susler: simgelerin arkasinda, koselerde. Sol ust ve sag alt/ust.</summary>
        public static UIElement Trim(string k, bool dark, double scale = 1)
        {
            if (k == "plain") return null;
            var g = new Grid { IsHitTestVisible = false };
            void Put(FrameworkElement e, bool right, bool bottom, double dx, double dy, double op = 1)
            {
                e.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left; e.VerticalAlignment = bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                e.Margin = new Thickness(right ? 0 : dx * scale, bottom ? 0 : dy * scale, right ? dx * scale : 0, bottom ? dy * scale : 0); e.Opacity = op; g.Children.Add(e);
            }
            double z = scale;
            switch (k)
            {
                case "sakura": Put(CapsuleStyle.Blossom(23 * z, 12), false, false, 7, -11); Put(CapsuleStyle.Blossom(15 * z, -20), false, false, 27, -8); Put(CapsuleStyle.Blossom(12 * z, 30), false, false, -4, 7); Put(CapsuleStyle.Blossom(20 * z, 40), true, true, 9, -8); Put(CapsuleStyle.Blossom(13 * z, 5), true, true, 27, -5); break;
                case "cloud": Put(HappyCloud(44 * z, dark), false, false, 4, -17); Put(Cloud(26 * z, dark, 235), true, false, 12, -9); Put(Cloud(34 * z, dark, (byte)(dark ? 60 : 200)), true, true, -5, 0); break;
                case "candy": Put(Candy(29 * z, 0xFF6FAE, -24), false, false, 3, -10); Put(Candy(20 * z, 0x7C8CFF, 28), false, false, 31, -7); Put(Candy(25 * z, 0x45C9B8, 18), true, false, 8, -9); Put(Candy(18 * z, 0xFFB03B, -16), true, true, 6, -4); break;
                case "berry": Put(Strawberry(25 * z, -14), false, false, 7, -13); Put(Strawberry(17 * z, 18), false, false, 29, -8); Put(Strawberry(21 * z, 14), true, false, 9, -11); break;
                case "meadow": Put(Daisy(23 * z, 8), false, false, 7, -11); Put(Daisy(15 * z, 0), false, false, 28, -7); Put(CapsuleStyle.Leaf(12 * z, 0x76B65B, 20), false, false, -3, 5); Put(Daisy(19 * z, 20), true, true, 9, -7); Put(CapsuleStyle.Leaf(12 * z, 0x76B65B, 80), true, true, 27, -4); break;
                case "night": Put(CapsuleStyle.Moon(20 * z), false, false, 8, -9); Star(5, false, false, 36, 2); Star(3.4, true, false, 30, 1); Star(5.5, true, false, 14, 3); Star(3, true, true, 12, 7); break;
                case "ocean": Put(CapsuleStyle.Fish(27 * z), false, false, 6, -8); Put(CapsuleStyle.Bubble(9 * z), false, false, 37, -7); Put(CapsuleStyle.Bubble(5.5 * z), false, false, 47, -1); Put(CapsuleStyle.Bubble(12 * z), true, false, 12, -7); Put(CapsuleStyle.Bubble(7 * z), true, false, 28, -2); break;
                case "autumn": Put(CapsuleStyle.Leaf(21 * z, 0xF29A45, -8), false, false, 7, -11); Put(CapsuleStyle.Leaf(15 * z, 0xD9612B, 55), false, false, 27, -7); Put(CapsuleStyle.Leaf(19 * z, 0xE8803A, 40), true, true, 9, -6); Put(CapsuleStyle.Leaf(13 * z, 0xF2C14E, -30), true, true, 27, -4); break;
            }
            void Star(double r, bool right, bool bottom, double dx, double dy)
            {
                var h = new Canvas { Width = r * 2 * z, Height = r * 2 * z }; var s = CapsuleStyle.Star(r * z, dark ? 0xFFE9A8u : 0x8C7BE0u); Canvas.SetLeft(s, r * z); Canvas.SetTop(s, r * z); h.Children.Add(s); Put(h, right, bottom, dx, dy);
            }
            return g;
        }

        static readonly Random rnd = new Random();
        static readonly uint[] Sweets = { 0xFF6FAE, 0x7C8CFF, 0x45C9B8, 0xFFB03B };

        public static FrameworkElement Bit(string k) => k switch
        {
            "sakura" => CapsuleStyle.Petal(),
            "berry" => new Path { Data = Geometry.Parse("M4,7.500 C0,4.500 0,1 2.200,1 C3.300,1 4,2 4,2.400 C4,2 4.700,1 5.800,1 C8,1 8,4.500 4,7.500 Z"), Fill = B(0xF2657A, 210) },
            "candy" => new Rectangle { Width = 3, Height = 8, RadiusX = 1.5, RadiusY = 1.5, Fill = B(Sweets[rnd.Next(4)], 220) },
            "meadow" => new Ellipse { Width = 4, Height = 6.5, Fill = B(0xFFFFFF, 230) },
            "autumn" => CapsuleStyle.Leaf(8 + rnd.NextDouble() * 4, rnd.Next(2) == 0 ? 0xF29A45u : 0xD9612Bu),
            "ocean" => CapsuleStyle.Bubble(4 + rnd.NextDouble() * 5),
            "cloud" => Cloud(16 + rnd.NextDouble() * 12, Theme.Dark, (byte)(Theme.Dark ? 70 : 190)),
            _ => null
        };

        /// <summary>Kisa sureli hareket: yaprak dokulur, baloncuk cikar, bulut suzulur, yildiz kirpisir. Canvas kapsulle kirpilir.</summary>
        public static void Drift(Canvas on, double w, double h)
        {
            var k = Now;
            if (k == "plain" || !Theme.Motion || Perf.Saver || Perf.Away || on.Children.Count > 0 || w < 80) return;
            for (int i = 0; i < (k == "cloud" ? 3 : 8); i++)
            {
                var begin = TimeSpan.FromMilliseconds(i * 260 + rnd.Next(150)); double x = w * (.04 + .92 * rnd.NextDouble());
                DoubleAnimation A(double from, double to, double secs) { var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs)) { BeginTime = begin }; Timeline.SetDesiredFrameRate(a, 24); return a; }
                if (k == "night")
                {
                    var s = CapsuleStyle.Star(2 + rnd.NextDouble() * 2, Theme.Dark ? 0xFFF1C2u : 0x8C7BE0u); s.Opacity = 0; Canvas.SetLeft(s, x); Canvas.SetTop(s, 5 + (h - 10) * rnd.NextDouble()); on.Children.Add(s);
                    var t = A(0, 1, .8); t.AutoReverse = true; t.Completed += (o, e) => on.Children.Remove(s); s.BeginAnimation(UIElement.OpacityProperty, t); continue;
                }
                var p = Bit(k); if (p == null) return;
                double secs = 2.6 + 1.5 * rnd.NextDouble(); on.Children.Add(p);
                if (k == "cloud")
                {
                    double from = w * rnd.NextDouble() * .8; Canvas.SetTop(p, 3 + (h * .55) * rnd.NextDouble()); Canvas.SetLeft(p, from); p.Opacity = 0;
                    var f = new DoubleAnimationUsingKeyFrames { BeginTime = begin, Duration = TimeSpan.FromSeconds(6) }; foreach (var (v, t) in new[] { (0.0, 0.0), (1.0, .25), (1.0, .75), (0.0, 1.0) }) f.KeyFrames.Add(new LinearDoubleKeyFrame(v, KeyTime.FromPercent(t)));
                    Timeline.SetDesiredFrameRate(f, 24); f.Completed += (o, e) => on.Children.Remove(p); p.BeginAnimation(UIElement.OpacityProperty, f); p.BeginAnimation(Canvas.LeftProperty, A(from, from + 70, 6)); continue;
                }
                bool up = k == "ocean"; var rot = new RotateTransform(up || k == "berry" ? 0 : rnd.Next(360), 4, 3); p.RenderTransform = rot; Canvas.SetLeft(p, x); Canvas.SetTop(p, up ? h + 10 : -14);
                var fall = up ? A(h + 10, -12, secs) : A(-14, h + 6, secs); fall.Completed += (o, e) => on.Children.Remove(p);
                p.BeginAnimation(Canvas.TopProperty, fall); p.BeginAnimation(Canvas.LeftProperty, A(x, x - (up ? 8 : 30) * rnd.NextDouble(), secs));
                if (!up && k != "berry") rot.BeginAnimation(RotateTransform.AngleProperty, A(rot.Angle, rot.Angle + 220, secs));
            }
        }
    }
}
