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
            ("plain", Dil.T("Sade"), Dil.T("Süssüz, düz renk")),
            ("sakura", "Sakura", Dil.T("Pembe, kiraz çiçekli")),
            ("cloud", Dil.T("Bulut"), Dil.T("Gök mavisi, yumuşak bulutlar")),
            ("candy", Dil.T("Şeker"), Dil.T("Pembe mor, renkli şekerler")),
            ("berry", Dil.T("Çilek"), Dil.T("Çilekli, tatlı kırmızı")),
            ("meadow", Dil.T("Papatya"), Dil.T("Yeşil çayır, papatyalar")),
            ("night", Dil.T("Yıldızlı Gece"), Dil.T("Ay ve yıldızlar")),
            ("ocean", Dil.T("Okyanus"), Dil.T("Balık ve baloncuklar")),
            ("autumn", Dil.T("Sonbahar"), Dil.T("Sıcak tonlar, yapraklar")),
        };

        public static string Now => Known(Settings.Current.DockLook);
        public static string Known(string k) => All.Any(a => a.key == k) || OwnThemes.Find(k) != null ? k : "plain";

        static Color C(uint rgb, byte a = 255) => Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static SolidColorBrush B(uint rgb, byte a = 255) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }

        /// <summary>Ust ve alt ton, kenar cizgisi; sade temada null.</summary>
        static (uint top, uint bottom, uint line)? Tones(string k, bool dark) => OwnThemes.Find(k) is { } own ? OwnThemes.Tones(own, dark) : k switch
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

        /// <summary>Temaya yakisan palet ve vurgu: kullanici ayri bir palet secmediyse arayuzun geri kalani da buna uyar.</summary>
        public static (string palette, string accent)? Match(string k) => OwnThemes.Find(k) is { } own ? OwnThemes.Nearest(own) : k switch
        {
            "sakura" => ("blossom", "rose"), "cloud" => ("sky", "ice"), "candy" => ("lavender", "violet"), "berry" => ("blossom", "rose"), "meadow" => ("meadow", "green"),
            "night" => ("lavender", "violet"), "ocean" => ("sky", "teal"), "autumn" => ("sand", "coral"), _ => ((string, string)?)null
        };
        /// <summary>Calan sarkinin tonlari (ayar aciksa ve kapak renkliyse); yoksa null.</summary>
        public static (uint top, uint bottom, uint line)? Song;
        /// <summary>Panellerin "ne giydim" anahtari: tema + sarkinin rengi.</summary>
        public static string Outfit => Now + "|" + Song?.top;
        /// <summary>Kapak renginden okunakli tonlar: ton ayni, koyuluk temaninkiyle ayni kalir ki yazi hep okunsun. Gri kapakta null.</summary>
        public static (uint top, uint bottom, uint line)? SongTones(Color c, bool dark)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn; if (d < .12) return null;
            double h = 60 * (mx == r ? (g - b) / d : mx == g ? (b - r) / d + 2 : (r - g) / d + 4), s = Math.Clamp(d / Math.Max(.01, mx), .45, .9);
            return dark ? (OwnThemes.Hsl(h, s * .72, .25), OwnThemes.Hsl(h + 24, s * .78, .15), OwnThemes.Hsl(h, .9, .76)) : (OwnThemes.Hsl(h, s, .93), OwnThemes.Hsl(h + 24, s, .84), OwnThemes.Hsl(h, s * .8, .68));
        }
        public static Brush SongFill(double opacity)
        {
            if (Song is not { } t) return null; byte a = (byte)(255 * Math.Clamp(opacity, .4, 1)); var g = new LinearGradientBrush(C(t.top, a), C(t.bottom, a), 90); g.Freeze(); return g;
        }
        /// <summary>Acilan panellerin, bilesenlerin zemini: dock'un temasi (opaklik ayari yalniz dock icindir).</summary>
        public static Brush Panel(Brush plain, double opacity = 1) => SongFill(opacity) ?? Fill(Now, Theme.Dark, opacity, plain);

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
            if (OwnThemes.Is(k)) k = OwnThemes.Find(k)?.Orn ?? "plain";
            if (k is "plain" or "none") return null;
            var g = new Grid { IsHitTestVisible = false };
            void Put(FrameworkElement e, bool right, bool bottom, double dx, double dy, double op = 1)
            {
                e.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left; e.VerticalAlignment = bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                e.Margin = new Thickness(right ? 0 : dx * scale, bottom ? 0 : dy * scale, right ? dx * scale : 0, bottom ? dy * scale : 0); e.Opacity = op; g.Children.Add(e);
            }
            double z = scale;
            switch (k)
            {
                case "heart": case "bow": case "paw": case "snow": case "note": case "crown": case "gem": case "bolt": case "clover": case "planet": case "mushroom": case "pad": case "flame": case "pine":
                    Put(Mini(k, 24 * z), false, false, 7, -12); Put(Mini(k, 15 * z, true), false, false, 31, -7); Put(Mini(k, 20 * z, true), true, false, 9, -10); if (k is not ("bow" or "crown" or "pad")) Put(Mini(k, 14 * z), true, true, 7, -4); break;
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

        /// <summary>Tek kucuk sus: kapsulun basi / sonu, surat ve secim dugmeleri icin.</summary>
        public static FrameworkElement Mini(string orn, double s, bool second = false)
        {
            FrameworkElement Vec(double w, double h, params (string d, uint c)[] parts)
            {
                var g = new Canvas { RenderTransform = new ScaleTransform(s / w, s / w) }; foreach (var (d, c) in parts) g.Children.Add(new Path { Data = Geometry.Parse(d), Fill = B(c) });
                return new Canvas { Width = s, Height = s * h / w, VerticalAlignment = VerticalAlignment.Center, Children = { g }, RenderTransform = new RotateTransform(second ? 14 : -10, s / 2, s * h / w / 2) };
            }
            switch (orn)
            {
                case "heart": return Vec(18, 16, ("M9,15.500 C-3,7.500 0.500,0.500 5,0.500 C7.500,0.500 9,2.500 9,3.800 C9,2.500 10.500,0.500 13,0.500 C17.500,0.500 21,7.500 9,15.500 Z", second ? 0xFF9DBEu : 0xF9638Fu), ("M4.200,3 C5.500,2.200 6.500,3 6,4 C5.500,5 4,5.500 3.300,5 C2.700,4.500 3.200,3.600 4.200,3 Z", 0xFFE1EA));
                case "bow": return Vec(26, 17, ("M11,10 L6,16.500 L9.500,16 L12.500,11 Z M15,10 L20,16.500 L16.500,16 L13.500,11 Z", 0xE0527F), ("M12,7 C6,-1 0.500,-0.500 0.800,6.500 C1,13.500 7,14 12,8.500 Z M14,7 C20,-1 25.500,-0.500 25.200,6.500 C25,13.500 19,14 14,8.500 Z", second ? 0xFFA3C0u : 0xFB7FA6u), ("M13,4.500 A3.200,3.400 0 1 1 12.990,4.500 Z", 0xE0527F));
                case "paw": return Vec(18, 17, ("M9,8 C12.500,8 15,11.500 14.500,14 C14,16.500 11,16 9,16 C7,16 4,16.500 3.500,14 C3,11.500 5.500,8 9,8 Z M5.800,1 A2,2.800 0 1 1 5.790,1 Z M12.200,1 A2,2.800 0 1 1 12.190,1 Z M2,5.500 A1.800,2.400 0 1 1 1.990,5.500 Z M16,5.500 A1.800,2.400 0 1 1 15.990,5.500 Z", second ? 0xC99A83u : 0xA8735Au));
                case "snow": return CapsuleStyle.Flake(s * .85, 0x7DBCEB);
                case "note": return Vec(17, 18, ("M5.500,3 L15.500,0.500 L15.500,12.500 A2.800,2.400 0 1 1 13.300,10.200 L13.300,4 L7.700,5.400 L7.700,14.800 A2.800,2.400 0 1 1 5.500,12.500 Z", second ? 0xB58CF2u : 0x8C6BE8u));
                case "crown": return Vec(22, 17, ("M1.500,4 L6.500,8.500 L11,1.500 L15.500,8.500 L20.500,4 L18.500,15.500 L3.500,15.500 Z", 0xFFC93C), ("M3.900,13 L18.100,13 L17.700,15.500 L4.300,15.500 Z", 0xE89B1E), ("M11,8.800 A1.500,1.700 0 1 1 10.990,8.800 Z", 0xF0475E));
                case "gem": return Vec(20, 17, ("M5,1 L15,1 L19.500,6 L10,16.500 L0.500,6 Z", second ? 0xB79CF7u : 0x6FD3F5u), ("M5,1 L7,6 L0.500,6 Z M15,1 L19.500,6 L13,6 Z", second ? 0xDCCDFFu : 0xB8EEFCu), ("M7,6 L13,6 L10,16.500 Z", second ? 0x8D6CE8u : 0x3FA9DCu));
                case "bolt": return Vec(15, 20, ("M8.500,0.500 L1.500,11 L6.500,11 L5,19.500 L13.500,7.800 L8.300,7.800 Z", second ? 0xFFE27Au : 0xFFC21Fu));
                case "clover": return Vec(18, 18, ("M9,8.500 C5,8 2.500,5 4.300,2.500 C5.700,0.800 8,1.500 9,3.500 C10,1.500 12.300,0.800 13.700,2.500 C15.500,5 13,8 9,8.500 Z M8.500,9.500 C7.500,13 4.500,14.500 2.300,13 C0.700,11.700 1.300,9.800 2.800,9 C1.300,8.300 1,6.300 2.500,5.300 C5,4 8,6 8.500,9.500 Z M9.500,9.500 C10.500,13 13.500,14.500 15.700,13 C17.300,11.700 16.700,9.800 15.200,9 C16.700,8.300 17,6.300 15.500,5.300 C13,4 10,6 9.500,9.500 Z", second ? 0x7CCB6Bu : 0x4CAF62u), ("M8.600,9 L9.500,9 C9.400,12.500 10,15 11.500,17.200 L10.200,17.600 C8.900,15 8.500,12.500 8.600,9 Z", 0x3A8A4C));
                case "planet": return Vec(24, 16, ("M12,2 A5.700,5.700 0 1 1 11.990,2 Z", second ? 0xF2A65Au : 0x9B7BE8u), ("M9.500,4.500 A1.400,1.100 0 1 1 9.490,4.500 Z M14,9 A1.700,1.200 0 1 1 13.990,9 Z", second ? 0xD98438u : 0x7E5FD0u), ("M1,10.500 C-1,7.500 3,5 6.600,4.500 L6.400,5.900 C4.300,6.400 2.500,7.700 3.200,9 C5,11.500 18,9.500 21,6 C21.800,4.800 20,4.200 17.300,4.400 L16.800,3.100 C21,2.500 24,3.500 23,6 C20.500,11.500 4,14.500 1,10.500 Z", 0xFFD9A0));
                case "mushroom": return Vec(18, 18, ("M6,9 L12,9 C12.300,13 13.200,17 9,17 C4.800,17 5.700,13 6,9 Z", 0xFFEFD8), ("M0.800,9.500 C0.800,4 4.500,0.800 9,0.800 C13.500,0.800 17.200,4 17.200,9.500 C17.200,11.700 0.800,11.700 0.800,9.500 Z", second ? 0xF28A4Bu : 0xE9505Fu), ("M5.300,4 A1.700,1.700 0 1 1 5.290,4 Z M11.300,2.600 A1.400,1.400 0 1 1 11.290,2.600 Z M13.300,6.300 A1.500,1.500 0 1 1 13.290,6.300 Z", 0xFFFFFF));
                case "pad": return Vec(24, 16, ("M7,2 L17,2 C21,2 22,6 23,11 C23.500,14.500 20,15.500 18,13 L16,10.500 L8,10.500 L6,13 C4,15.500 0.500,14.500 1,11 C2,6 3,2 7,2 Z", second ? 0xF27BB5u : 0x7C8CFFu), ("M6.300,4.300 L8,4.300 L8,5.700 L9.400,5.700 L9.400,7.400 L8,7.400 L8,8.800 L6.300,8.800 L6.300,7.400 L4.900,7.400 L4.900,5.700 L6.300,5.700 Z", 0xFFFFFF), ("M15.700,5.800 A1.200,1.200 0 1 1 15.690,5.800 Z", 0x9AF0C8), ("M18.300,4.300 A1.200,1.200 0 1 1 18.290,4.300 Z", 0xFFE08A));
                case "flame": return Vec(15, 19, ("M7.500,0.800 C8.500,4.500 13.800,7 13.800,12 C13.800,16 11,18.300 7.500,18.300 C4,18.300 1.200,16 1.200,12 C1.200,9.500 2.800,8 3.600,6 C4.500,7 5,8 5.200,9 C6.800,7 7.800,4 7.500,0.800 Z", second ? 0xF25C3Du : 0xFF8A3Du), ("M7.800,8.500 C8.300,10.500 10.800,11.500 10.800,14 C10.800,16.300 9.300,17.300 7.500,17.300 C5.700,17.300 4.300,16.200 4.300,14.200 C4.300,12.500 5.500,12 6,11 C7,11 7.700,10 7.800,8.500 Z", 0xFFD866));
                case "pine": return Vec(16, 19, ("M7,15 L9,15 L9,18.500 L7,18.500 Z", 0x8A5A3C), ("M8,0.500 L12,6 L10.200,6 L13.800,11 L11.500,11 L15.500,16 L0.500,16 L4.500,11 L2.200,11 L5.800,6 L4,6 Z", second ? 0x57B57Du : 0x3E9B66u), ("M8,0.500 L10.300,3.700 L8.800,3.200 L8,4.200 L7.200,3.200 L5.700,3.700 Z", 0xFFFFFF));
                case "sakura": return CapsuleStyle.Blossom(s, second ? -20 : 12);
                case "cloud": return Cloud(s * 1.25);
                case "candy": return Candy(s * 1.25, second ? 0x7C8CFFu : 0xFF6FAEu, second ? 20 : -18);
                case "berry": return Strawberry(s * 1.05, second ? 16 : -10);
                case "meadow": return Daisy(s, second ? 0 : 8);
                case "night": if (!second) return CapsuleStyle.Moon(s * .95); { var h = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center }; var st = CapsuleStyle.Star(s * .42, 0xFFD36E); Canvas.SetLeft(st, s / 2); Canvas.SetTop(st, s / 2); h.Children.Add(st); return h; }
                case "ocean": return second ? CapsuleStyle.Bubble(s * .65) : CapsuleStyle.Fish(s * 1.15);
                case "autumn": return CapsuleStyle.Leaf(s * .95, second ? 0xD9612Bu : 0xF29A45u, second ? 60 : -8);
                default: return null;
            }
        }

        public static string DriftOf(string k) => OwnThemes.Is(k) ? OwnThemes.Find(k)?.Drift ?? "none" : k;

        static readonly Random rnd = new Random();
        static readonly uint[] Sweets = { 0xFF6FAE, 0x7C8CFF, 0x45C9B8, 0xFFB03B };

        public static FrameworkElement Bit(string k) => k switch
        {
            "sakura" => CapsuleStyle.Petal(),
            "berry" => new Path { Data = Geometry.Parse("M4,7.500 C0,4.500 0,1 2.200,1 C3.300,1 4,2 4,2.400 C4,2 4.700,1 5.800,1 C8,1 8,4.500 4,7.500 Z"), Fill = B(0xF2657A, 210) },
            "candy" => new Rectangle { Width = 3, Height = 8, RadiusX = 1.5, RadiusY = 1.5, Fill = B(Sweets[rnd.Next(4)], 220) },
            "meadow" => new Ellipse { Width = 4, Height = 6.5, Fill = B(0xFFFFFF, 230) },
            "autumn" => CapsuleStyle.Leaf(8 + rnd.NextDouble() * 4, rnd.Next(2) == 0 ? 0xF29A45u : 0xD9612Bu),
            "snow" => new Ellipse { Width = 3 + rnd.NextDouble() * 2.5, Height = 3 + rnd.NextDouble() * 2.5, Fill = B(Theme.Dark ? 0xFFFFFFu : 0x9CC8EEu, 230) },
            "ocean" => CapsuleStyle.Bubble(4 + rnd.NextDouble() * 5),
            "note" => new Path { Data = Geometry.Parse("M3,1.500 L8,0.300 L8,6.500 A1.500,1.300 0 1 1 6.800,5.300 L6.800,2.200 L4.200,2.800 L4.200,7.700 A1.500,1.300 0 1 1 3,6.500 Z"), Fill = B(Theme.Dark ? 0xC9B2FFu : 0x8C6BE8u, 220) },
            "ember" => new Ellipse { Width = 2.5 + rnd.NextDouble() * 2, Height = 2.5 + rnd.NextDouble() * 2, Fill = B(rnd.Next(2) == 0 ? 0xFFB347u : 0xFF7A3Du, 230) },
            "clover" => Mini("clover", 8 + rnd.NextDouble() * 3),
            "cloud" => Cloud(16 + rnd.NextDouble() * 12, Theme.Dark, (byte)(Theme.Dark ? 70 : 190)),
            _ => null
        };

        /// <summary>Kisa sureli hareket: yaprak dokulur, baloncuk cikar, bulut suzulur, yildiz kirpisir. Canvas kapsulle kirpilir.</summary>
        public static void Drift(Canvas on, double w, double h)
        {
            var k = DriftOf(Now);
            if (k is "plain" or "none" || !Theme.Motion || Perf.Saver || Perf.Away || on.Children.Count > 0 || w < 80) return;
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
                bool up = k is "ocean" or "ember"; var rot = new RotateTransform(up || k is "berry" or "note" ? 0 : rnd.Next(360), 4, 3); p.RenderTransform = rot; Canvas.SetLeft(p, x); Canvas.SetTop(p, up ? h + 10 : -14);
                var fall = up ? A(h + 10, -12, secs) : A(-14, h + 6, secs); fall.Completed += (o, e) => on.Children.Remove(p);
                p.BeginAnimation(Canvas.TopProperty, fall); p.BeginAnimation(Canvas.LeftProperty, A(x, x - (up ? 8 : 30) * rnd.NextDouble(), secs));
                if (!up && k is not ("berry" or "note")) rot.BeginAnimation(RotateTransform.AngleProperty, A(rot.Angle, rot.Angle + 220, secs));
            }
        }
    }
}
