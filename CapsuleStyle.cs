using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace FloatingDock
{
    /// <summary>
    /// Ust kapsulun stilleri: klasik, kar cam (snow), halkali (rings), neon, saat ortada (clock).
    /// Gercek kapsul, canli onizleme ve stil secici ayni cizimi kullanir. Yalniz kucuk (durum) hali degisir; bildirim ve paneller ayni kalir.
    /// </summary>
    static class CapsuleStyle
    {
        static readonly (string key, string name, string desc)[] all =
        {
            ("classic", Dil.T("Klasik"), Dil.T("Sade, koyu kapsül")), ("snow", Dil.T("Kar Cam"), Dil.T("Açık, buzlu cam")), ("rings", Dil.T("Halkalı"), Dil.T("Değerler dolan halkalarla")),
            ("pulse", Dil.T("Nabız"), Dil.T("Saat ve şarkı, altından vuran ışık müzikle nefes alır")),
            ("glow", Dil.T("Kutup Işığı"), Dil.T("Koyu kapsül, kenarında dönen renkler")),
            ("orbit", Dil.T("Yörünge"), Dil.T("Kenarında ışık kuyruklu yıldız gibi dolanır")),
            ("neon", Dil.T("Neon Çizgi"), Dil.T("Işıyan mavi mor kenar")), ("clock", Dil.T("Saat Ortada"), Dil.T("Büyük saat, bilgiler iki yanda")),
            ("sakura", "Sakura", Dil.T("Pembe kiraz çiçekleri, üstüne gelince yaprak süzülür")),
            ("cloud", Dil.T("Bulut"), Dil.T("Gök mavisi, minik bulutlu")),
            ("candy", Dil.T("Şeker"), Dil.T("Pembe mor, renkli şekerler")),
            ("berry", Dil.T("Çilek"), Dil.T("Çilekli tatlı pembe")),
            ("meadow", Dil.T("Papatya"), Dil.T("Yeşil çayır, papatyalar")),
            ("night", Dil.T("Yıldızlı Gece"), Dil.T("Lacivert gökyüzü, ay ve parlayan yıldızlar")),
            ("aurora", Dil.T("Kuzey Işıkları"), Dil.T("Yeşilden mora akan gece göğü, yıldızlar kırpışır")),
            ("ocean", Dil.T("Okyanus"), Dil.T("Derin mavi su, baloncuklar yukarı çıkar")),
            ("sunset", Dil.T("Gün Batımı"), Dil.T("Turuncudan mora, batan güneşle")),
            ("autumn", Dil.T("Sonbahar"), Dil.T("Sıcak kahve tonları, yapraklar dökülür")),
            ("terminal", "Terminal", Dil.T("Siyah ekran, yeşil yazı, akan 0 ve 1'ler")),
            ("galaxy", Dil.T("Galaksi"), Dil.T("Mor uzay, halkalı gezegen")),
            ("gold", Dil.T("Altın"), Dil.T("Siyah üstüne altın, elmaslı")),
            ("lava", Dil.T("Lav"), Dil.T("Közden turuncu, kıvılcımlar yükselir")),
            ("coffee", Dil.T("Kahve"), Dil.T("Sütlü kahve, buharı tüten fincan")),
            ("rainbow", Dil.T("Gökkuşağı"), Dil.T("Pastel renkler, gökkuşaklı")),
            ("pixel", Dil.T("Piksel"), Dil.T("Eski oyunlar gibi, piksel kalpli")),
            ("newyear", Dil.T("Yılbaşı"), Dil.T("Kırmızı, süslü, kar yağar. 1 Aralık – 10 Ocak arası")),
        };

        /// <summary>Yilbasi stili gecici: 1 Aralik - 10 Ocak.</summary>
        public static bool NewYearSeason { get { var d = DateTime.Now; return d.Month == 12 || (d.Month == 1 && d.Day <= 10); } }
        public static (string key, string name, string desc)[] All => Settings.Current.OwnThemes.Select(t => ("own:" + t.Id, t.Name, Dil.T("Kendi teman"))).Concat(Shop.Mine.Select(i => (i.Key, i.Name, Dil.T("Mağazadan", "From the shop")))).Concat(all.Where(a => a.key != "newyear" || NewYearSeason)).ToArray();

        /// <summary>Yilbasi bitince kullanicinin onceki stiline doner.</summary>
        public static string Now
        {
            get
            {
                var s = Settings.Current.TopStyle;
                if (s == "newyear" && !NewYearSeason) s = Settings.Current.TopStyleBefore;
                if (OwnThemes.Find(s) != null) return s;
                return all.Any(a => a.key == s) && s != "newyear" || s == "newyear" && NewYearSeason ? s : "classic";
            }
        }
        public static double Height(string st) => st == "rings" ? 44 : st == "clock" ? 42 : st == "pulse" ? 40 : st is "glow" or "orbit" ? 38 : 34;
        public static double Radius(string st) { double r = Settings.Current.TopRadius; if (st == "pixel") return Math.Min(r, 5); return r > 16.5 ? Height(st) / 2 : r; }

        static Color C(uint rgb, byte a = 255) => Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static SolidColorBrush B(uint rgb, byte a = 255) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }
        static readonly Brush NeonLine = Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0x3FB6FF), 0), new GradientStop(C(0x8A6BFF), 0.5), new GradientStop(C(0x3FB6FF), 1) }, 0));
        static readonly Effect NeonGlow = Freeze(new DropShadowEffect { BlurRadius = 20, ShadowDepth = 0, Opacity = 0.75, Color = C(0x5A8BFF) });
        static readonly Effect PulseGlow = Freeze(new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = 0.85, Color = C(0xFF6A55) });
        static readonly Effect AuroraGlow = Freeze(new DropShadowEffect { BlurRadius = 20, ShadowDepth = 0, Opacity = 0.75, Color = C(0x7A8CFF) });
        /// <summary>Kutup Isigi'nin kenari. Donebilsin diye dondurulmamis doner.</summary>
        public static LinearGradientBrush GlowLine() => new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0x4FF0B4), 0), new GradientStop(C(0x3BB4FF), .26), new GradientStop(C(0x8B6BFF), .5), new GradientStop(C(0xFF6FC1), .74), new GradientStop(C(0xFFC86B), 1) }, 0) { RelativeTransform = new RotateTransform(0, .5, .5) };
        public static LinearGradientBrush PulseLight() => new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xFF4D6D), 0), new GradientStop(C(0xFF9A4D), .5), new GradientStop(C(0xFF4DBB), 1) }, 0);
        /// <summary>Isikli stiller: canli kapsulde ayrica hareket eden isik katmani vardir.</summary>
        public static bool Lit(string st) => st is "pulse" or "glow" or "orbit";
        /// <summary>Nabiz icin calan sarki ve istege bagli goz; IslandWindow doldurur.</summary>
        public static (string title, string artist) Song; public static FrameworkElement PulseEye;
        static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

        /// <summary>Kapsulun zemini, kenari ve golgesi.</summary>
        public static (Brush back, Brush line, double width, Effect effect) Look(string st, Effect shade, bool solid = false)
        {
            double o = solid ? 1 : Math.Clamp(Settings.Current.TopOpacity, 20, 100) / 100.0;
            if (OwnThemes.Find(st) is { } own) { var (oa, ob, ol) = OwnThemes.Capsule(own); return (Freeze(new LinearGradientBrush(C(oa, (byte)(252 * o)), C(ob, (byte)(252 * o)), 0)), B(ol, (byte)(200 * o)), 1, shade); }
            if (st == "pulse")
                return (Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0x0B0B12, (byte)(252 * o)), 0.4), new GradientStop(C(0x2A1220, (byte)(252 * o)), 1) }, 90)),
                    Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xFFFFFF, 26), 0), new GradientStop(C(0xFF8A5C, 40), 0.6), new GradientStop(C(0xFF8A5C, 235), 1) }, 90)), 1.2, Perf.Saver ? shade : PulseGlow);
            if (st == "glow") return (Freeze(new LinearGradientBrush(C(0x0F1322, (byte)(252 * o)), C(0x070912, (byte)(252 * o)), 90)), Freeze(GlowLine()), 2, Perf.Saver ? shade : AuroraGlow);
            if (st == "orbit") return (Freeze(new LinearGradientBrush(C(0x0D1326, (byte)(252 * o)), C(0x070A14, (byte)(252 * o)), 90)), Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xFFFFFF), 0), new GradientStop(C(0x6FE3FF), .12), new GradientStop(C(0x2F6BFF), .38), new GradientStop(C(0x2B3654), .6) }, 0)), 1.5, shade);
            if (st == "snow")
                return (Freeze(new LinearGradientBrush(C(0xF7FCFF, (byte)(250 * o)), C(0xDCEEF7, (byte)(242 * o)), 90)), B(0xFFFFFF, (byte)(235 * o)), 1, shade);
            if (st == "night")
                return (Freeze(new LinearGradientBrush(C(0x0E1A3A, (byte)(252 * o)), C(0x22306A, (byte)(250 * o)), 0)), B(0x9FB4FF, (byte)(90 * o)), 1, shade);
            if (st == "newyear")
                return (Freeze(new LinearGradientBrush(C(0xB3263A, (byte)(252 * o)), C(0x7E1626, (byte)(252 * o)), 90)), B(0xFFD98A, (byte)(170 * o)), 1, shade);
            LinearGradientBrush Mix(double angle, params uint[] c)
            {
                var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle == 0 ? new Point(1, 0) : angle == 90 ? new Point(0, 1) : new Point(1, 1) };
                for (int i = 0; i < c.Length; i++) g.GradientStops.Add(new GradientStop(C(c[i], (byte)(252 * o)), i / (double)(c.Length - 1)));
                return Freeze(g);
            }
            byte A(int a) => (byte)(a * o);
            switch (st)
            {
                case "aurora": return (Mix(0, 0x0A1B33, 0x0E5A55, 0x14493F, 0x3A2C74, 0x151A3C), B(0x7DF5CF, A(120)), 1, shade);
                case "ocean": return (Mix(90, 0x11699C, 0x0A3A70), B(0x9FE6FF, A(130)), 1, shade);
                case "sunset": return (Mix(0, 0xB84A2E, 0xA33A62, 0x4B2C7C), B(0xFFD3A0, A(140)), 1, shade);
                case "autumn": return (Mix(1, 0x7A3A18, 0x4E2412), B(0xF2B26B, A(120)), 1, shade);
                case "galaxy": return (Mix(0, 0x1A0F38, 0x43206E, 0x1B1546), B(0xC9A4FF, A(130)), 1, shade);
                case "gold": return (Mix(90, 0x1E1A12, 0x0C0A06), Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0xF7DE92), 0), new GradientStop(C(0x9A742A), 0.5), new GradientStop(C(0xF7DE92), 1) }, 0)), 1.3, shade);
                case "lava": return (Mix(0, 0x2A0D08, 0x7A1F0C, 0x2F0E08), B(0xFF8A3D, A(170)), 1, shade);
                case "coffee": return (Mix(90, 0xF3E3CF, 0xD9BC98), B(0xFFFFFF, A(210)), 1, shade);
                case "rainbow": return (Mix(0, 0xFFD6DC, 0xFFE9C9, 0xE2F6D2, 0xD0ECFF, 0xE6DAFF), B(0xFFFFFF, A(230)), 1, shade);
                case "pixel": return (B(0x20264A, A(252)), B(0x7FE3FF, A(220)), 2, shade);
                case "cloud": return (Mix(90, 0xF2F9FF, 0xC6E1F8), B(0xFFFFFF, A(230)), 1, shade);
                case "candy": return (Mix(0, 0xFFE0F1, 0xE9DDFF, 0xD6EBFF), B(0xFFFFFF, A(230)), 1, shade);
                case "berry": return (Mix(90, 0xFFEDEE, 0xFFC6CE), B(0xFFFFFF, A(230)), 1, shade);
                case "meadow": return (Mix(90, 0xF3FAE9, 0xCBE7B6), B(0xFFFFFF, A(230)), 1, shade);
                case "terminal": return (B(0x040906, A(252)), B(0x37B463, A(170)), 1, shade);
            }
            if (st == "sakura")
                return (Freeze(new LinearGradientBrush(C(0xFFEAF1, (byte)(250 * o)), C(0xF7C3D6, (byte)(245 * o)), 90)), B(0xFFFFFF, (byte)(220 * o)), 1, shade);
            var f = IslandWindow.Fill();
            if (st == "neon" && Settings.Current.TopColor == "dark") f = C(0x07090F);
            var back = Freeze(new SolidColorBrush(Color.FromArgb((byte)(252 * o), f.R, f.G, f.B)));
            return st == "neon" ? (back, NeonLine, 2, Perf.Saver ? null : NeonGlow) : (back, Theme.OnDark(26), 1, shade);
        }

        /// <summary>Muzik dalgasinin rengi (null: sarkinin rengi).</summary>
        public static Brush WaveBrush(string st) => OwnThemes.Find(st) is { } own ? B(OwnThemes.Inks(own).wave) : st == "pulse" ? B(0xFF9D6C) : st == "glow" ? B(0x7EF0C8) : st == "orbit" ? B(0x8FD8FF) : st == "snow" ? B(0x2F7EA8) : st == "sakura" ? B(0xD9487E) : st == "night" ? B(0xFFE08A) : st == "newyear" ? B(0xFFE7A8) : st == "aurora" ? B(0x8CF5CF) : st == "ocean" ? B(0xBDF0FF) : st == "sunset" ? B(0xFFD9A0) : st == "autumn" ? B(0xFFC27A) : st == "terminal" ? B(0x5CFF8A) : st == "cloud" ? B(0x3A86C8) : st == "candy" ? B(0xB04FC4) : st == "berry" ? B(0xDB3A54) : st == "meadow" ? B(0x4C8F35) : st == "galaxy" ? B(0xC9A4FF) : st == "gold" ? B(0xF2D27A) : st == "lava" ? B(0xFF9A4D) : st == "coffee" ? B(0x8A5630) : st == "rainbow" ? B(0x7A5CC8) : st == "pixel" ? B(0xFF6B9A) : null;

        /// <summary>Stilin yazi renkleri: ana, soluk, uyari.</summary>
        static (Brush ink, Brush dim, Brush hot) Tone(string st) => OwnThemes.Find(st) is { } own && OwnThemes.Inks(own) is var o ? (B(o.ink), B(o.dim), B(o.hot)) : st switch
        {
            "snow" => (B(0x14304A), B(0x4B6B80), B(0xB3382B)),
            "sakura" => (B(0x5A2140), B(0xA0587A), B(0xC2334D)),
            "pulse" => (Brushes.White, B(0xD9B7B0), B(0xFFE066)),
            "glow" => (Brushes.White, B(0xB4C2E0), B(0xFFB08A)),
            "orbit" => (Brushes.White, B(0xA9BCDD), B(0xFFB08A)),
            "galaxy" => (Brushes.White, B(0xD0BDEE), B(0xFFB37A)),
            "gold" => (B(0xF8E3A6), B(0xB89B5E), B(0xFF8F5C)),
            "lava" => (B(0xFFEFE2), B(0xF0B794), B(0xFFE066)),
            "coffee" => (B(0x452815), B(0x75543A), B(0xA83A20)),
            "rainbow" => (B(0x3D3160), B(0x665A86), B(0xB02850)),
            "pixel" => (Brushes.White, B(0xA9B6E8), B(0xFFD15C)),
            "cloud" => (B(0x1D3F5E), B(0x4A6D8C), B(0xB3382B)),
            "candy" => (B(0x4A2560), B(0x7B558F), B(0xB8244F)),
            "berry" => (B(0x5E1626), B(0x94485A), B(0xA3142E)),
            "meadow" => (B(0x26401B), B(0x4F6E40), B(0xA83A20)),
            "night" => (B(0xFFF4D6), B(0x9FB0D8), B(0xFF8A6B)),
            "newyear" => (Brushes.White, B(0xFFD6DA), B(0xFFE08A)),
            "aurora" => (B(0xF1FFFA), B(0xB5E6D8), B(0xFFB08A)),
            "ocean" => (Brushes.White, B(0xBCE4F7), B(0xFFC08A)),
            "sunset" => (Brushes.White, B(0xFFE1D2), B(0xFFE98A)),
            "autumn" => (B(0xFFF1DE), B(0xE6BE94), B(0xFFD15C)),
            "terminal" => (B(0x5CFF8A), B(0x3FAF63), B(0xFFB454)),
            _ => (Brushes.White, B(0xB4BCC6), B(0xFF8A6B))
        };
        static FontFamily font = Theme.Ui;
        static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

        /// <summary>Sonbahar yapragi (akcaagac degil, sade damla yaprak ve damari).</summary>
        public static FrameworkElement Leaf(double s, uint rgb = 0xF29A45, double turn = 0)
        {
            var c = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new RotateTransform(turn, s / 2, s / 2) };
            var g = new Canvas { RenderTransform = new ScaleTransform(s / 12, s / 12) };
            g.Children.Add(new Path { Data = Freeze(Geometry.Parse("M1,11 C0,5 4,0.500 11.500,0.500 C11.500,8 7,12 1,11 Z")), Fill = B(rgb) });
            g.Children.Add(new Path { Data = Freeze(Geometry.Parse("M0,12 L8,4 M4,8 L4.200,4.800 M4,8 L7.200,7.800")), Stroke = B(0x5A2412, 150), StrokeThickness = 0.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            c.Children.Add(g); return c;
        }

        /// <summary>Su baloncugu: halka ve parlama.</summary>
        public static FrameworkElement Bubble(double s)
        {
            var c = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center };
            c.Children.Add(new Ellipse { Width = s, Height = s, Stroke = B(0xD6F5FF, 220), StrokeThickness = Math.Max(0.8, s / 9), Fill = B(0xBDEBFF, 50) });
            var d = new Ellipse { Width = s * 0.26, Height = s * 0.26, Fill = B(0xFFFFFF, 230) }; Canvas.SetLeft(d, s * 0.24); Canvas.SetTop(d, s * 0.2); c.Children.Add(d);
            return c;
        }

        /// <summary>Kucuk balik.</summary>
        public static FrameworkElement Fish(double s)
        {
            var c = new Canvas { Width = s, Height = s * 0.6, VerticalAlignment = VerticalAlignment.Center };
            var g = new Canvas { RenderTransform = new ScaleTransform(s / 16, s / 16) };
            g.Children.Add(new Path { Data = Freeze(Geometry.Parse("M0,1 L4,4 C7,0 13,0 16,4.800 C13,9.600 7,9.600 4,5.600 L0,8.600 C1,6 1,3.600 0,1 Z")), Fill = B(0xFFB25C) });
            var e = new Ellipse { Width = 1.7, Height = 1.7, Fill = B(0x12344F) }; Canvas.SetLeft(e, 12); Canvas.SetTop(e, 3.2); g.Children.Add(e);
            c.Children.Add(g); return c;
        }

        /// <summary>Ufukta yari batmis gunes.</summary>
        public static FrameworkElement Sun(double s)
        {
            var c = new Canvas { Width = s, Height = s * 0.72, VerticalAlignment = VerticalAlignment.Center };
            c.Children.Add(new Path { Data = Freeze(Geometry.Parse(FormattableString.Invariant($"M{s * 0.1},{s * 0.5} A{s * 0.4},{s * 0.4} 0 0 1 {s * 0.9},{s * 0.5} Z"))), Fill = B(0xFFD36E) });
            c.Children.Add(new Line { X1 = 0, X2 = s, Y1 = s * 0.62, Y2 = s * 0.62, Stroke = B(0xFFD36E, 200), StrokeThickness = Math.Max(1, s / 11), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            return c;
        }

        /// <summary>Akan 0 / 1 (terminal).</summary>
        public static FrameworkElement Bit(int b) => new TextBlock { Text = b.ToString(), FontFamily = Mono, FontSize = 9, Foreground = B(0x5CFF8A, 190) };

        static FrameworkElement Dot(FrameworkElement e, double s) { var c = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center }; Canvas.SetLeft(e, s / 2); Canvas.SetTop(e, s / 2); c.Children.Add(e); return c; }

        /// <summary>w x h birimlik cizimi s genisligine olcekler.</summary>
        static FrameworkElement Draw(double s, double w, double h, params UIElement[] parts)
        {
            var g = new Canvas { RenderTransform = new ScaleTransform(s / w, s / w) }; foreach (var p in parts) g.Children.Add(p);
            return new Canvas { Width = s, Height = s * h / w, VerticalAlignment = VerticalAlignment.Center, Children = { g } };
        }
        static Path P(string d, uint fill, byte a = 255) => new Path { Data = Freeze(Geometry.Parse(d)), Fill = B(fill, a) };
        static Path L(string d, uint c, double t, byte a = 255) => new Path { Data = Freeze(Geometry.Parse(d)), Stroke = B(c, a), StrokeThickness = t, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };

        /// <summary>Halkali gezegen.</summary>
        public static FrameworkElement Planet(double s) => Draw(s, 24, 18, L("M4,12.500 C-1,16 3,17.500 12,12.500 C21,7.500 25,2.500 19.500,4.500", 0xFFD28A, 1.8), P("M12,2.500 A6.500,6.500 0 1 1 11.990,2.500 Z", 0xF08BC4), P("M6.500,6 Q12,8 17.500,5.500 L18.300,8 Q12,10.500 5.600,8.300 Z", 0xFFC2E2, 200), L("M4.600,13.500 C8,13.500 16,9.500 19.600,5.500", 0xFFD28A, 1.8));
        /// <summary>Kesme elmas.</summary>
        public static FrameworkElement Gem(double s) => Draw(s, 16, 14, P("M4,0.500 L12,0.500 L15.500,5 L8,13.500 L0.500,5 Z", 0xF2D27A), P("M4,0.500 L8,0.500 L5.500,5 L0.500,5 Z", 0xFFF3C9), P("M5.500,5 L10.500,5 L8,13.500 Z", 0xD9AE4A), P("M10.500,5 L15.500,5 L8,13.500 Z", 0xB98A2E));
        public static FrameworkElement Flame(double s) => Draw(s, 14, 17, P("M7,0.500 C8,4 13,6 13,11 C13,14.500 10.500,16.500 7,16.500 C3.500,16.500 1,14.500 1,11 C1,8.500 2.500,7 3.500,5.500 C4,7 4.500,7.500 5.200,7.500 C5,5 5.500,2.500 7,0.500 Z", 0xFF7A2E), P("M7.200,8 C8,10 10,11 10,13 C10,15 8.800,16 7,16 C5.200,16 4,15 4,13.200 C4,11.500 6.500,10.500 7.200,8 Z", 0xFFD55C));
        /// <summary>Buhari tuten fincan.</summary>
        public static FrameworkElement Cup(double s) => Draw(s, 20, 18, L("M6.500,5 C5,3.500 8,2.500 6.500,0.800 M10.500,5 C9,3.500 12,2.500 10.500,0.800", 0x8A5630, 1.3, 170), L("M14.500,8.500 C19.500,7.500 19.500,13.500 14,13.500", 0xFFFFFF, 1.8), P("M2,7 L15,7 L14.300,13.500 C14,15.500 12.500,16.500 11,16.500 L6,16.500 C4.500,16.500 3,15.500 2.700,13.500 Z", 0xFFFFFF), P("M3,7.800 L14,7.800 L13.850,9.500 Q8.500,11 3.200,9.500 Z", 0x8A5630), P("M7,13.200 C6,12.400 6.400,11.400 7.300,11.600 C8,11.700 8.500,12.200 8.500,12.200 C8.500,12.200 9,11.700 9.700,11.600 C10.600,11.400 11,12.400 10,13.200 L8.500,14.500 Z", 0xF08A9A));
        public static FrameworkElement Rainbow(double s) => Draw(s, 24, 14, L("M2,13 A10,10 0 0 1 22,13", 0xFF7F96, 2.4), L("M4.400,13 A7.600,7.600 0 0 1 19.600,13", 0xFFC65C, 2.4), L("M6.800,13 A5.200,5.200 0 0 1 17.200,13", 0x7ED07A, 2.4), L("M9.200,13 A2.800,2.800 0 0 1 14.800,13", 0x6FB4F5, 2.4));
        public static FrameworkElement PixelHeart(double s) => Draw(s, 9, 8, P("M1,0 H4 V1 H5 V0 H8 V1 H9 V4 H8 V5 H7 V6 H6 V7 H5 V8 H4 V7 H3 V6 H2 V5 H1 V4 H0 V1 H1 Z", 0xFF5C8A), P("M2,1 H3 V2 H2 Z M1,2 H2 V3 H1 Z", 0xFFD3E0));

        /// <summary>Ustune gelince acilan ince seridin gostergeleri: halka + ad + deger, stilin renkleriyle.</summary>
        public static void Meters(StackPanel row, string st, List<(string label, double pct, string value, bool hot, string tip)> items)
        {
            row.Children.Clear();
            var (ink, dim, hot) = Tone(st); font = st is "terminal" or "pixel" ? Mono : Theme.Ui;
            var track = ink is SolidColorBrush i ? new SolidColorBrush(Color.FromArgb(45, i.Color.R, i.Color.G, i.Color.B)) : null; track?.Freeze();
            int n = 0;
            foreach (var m in items)
            {
                var c = WaveBrush(st) ?? B(m.label == "RAM" ? 0xB59BFFu : m.label == Dil.T("Telefon") ? 0x7FE0B5u : 0x8FD3FFu);
                var r = Ring(m.pct, m.hot ? hot : c, m.label, m.value, ink, dim, m.hot ? hot : ink, track);
                ((FrameworkElement)r.Children[1]).MinWidth = 32; r.Background = Brushes.Transparent; r.ToolTip = m.tip; ToolTipService.SetPlacement(r, System.Windows.Controls.Primitives.PlacementMode.Bottom); ToolTipService.SetVerticalOffset(r, 14); ToolTipService.SetInitialShowDelay(r, 900); r.Margin = new Thickness(n++ == 0 ? 0 : 12, 0, 0, 0); row.Children.Add(r);
            }
        }
        /// <summary>Stilin ana yazi rengi (seritteki dugmeler icin).</summary>
        public static Brush InkOf(string st) => Tone(st).ink; public static Brush DimOf(string st) => Tone(st).dim;

        /// <summary>Kapsulun basindaki ve sonundaki susler.</summary>
        static FrameworkElement Ornament(string st, bool end)
        {
            FrameworkElement f = OwnThemes.Find(st) is { } own ? DockLook.Mini(own.Orn, end ? 12 : 15, end) : (st, end) switch
            {
                ("aurora", false) => Star(5, 0x9CFFDD), ("aurora", true) => Star(3.5, 0xD9C2FF),
                ("galaxy", false) => Planet(20), ("galaxy", true) => Dot(Star(3.6, 0xFFE9A8), 9),
                ("gold", false) => Gem(15), ("gold", true) => Gem(11),
                ("lava", false) => Flame(16), ("lava", true) => Flame(12),
                ("coffee", false) => Cup(19),
                ("rainbow", false) => Rainbow(21), ("rainbow", true) => DockLook.Cloud(14),
                ("pixel", false) => PixelHeart(15), ("pixel", true) => PixelHeart(11),
                ("cloud", false) => DockLook.Cloud(20), ("cloud", true) => DockLook.Cloud(14),
                ("candy", false) => DockLook.Candy(19, 0xFF6FAE, -18), ("candy", true) => DockLook.Candy(15, 0x7C8CFF, 20),
                ("berry", false) => DockLook.Strawberry(16, -10), ("berry", true) => DockLook.Strawberry(12, 16),
                ("meadow", false) => DockLook.Daisy(16, 8), ("meadow", true) => DockLook.Daisy(12, 0),
                ("ocean", false) => Fish(17), ("ocean", true) => Bubble(9),
                ("sunset", false) => Sun(18),
                ("autumn", false) => Leaf(14, 0xF29A45, -8), ("autumn", true) => Leaf(10, 0xD9612B, 60),
                ("terminal", false) => new TextBlock { Text = ">", FontFamily = Mono, FontWeight = Theme.Bold, FontSize = 14, Foreground = B(0x3FAF63), VerticalAlignment = VerticalAlignment.Center },
                ("terminal", true) => new Rectangle { Width = 7, Height = 14, Fill = B(0x5CFF8A, 210), VerticalAlignment = VerticalAlignment.Center },
                _ => null
            };
            if (f != null) f.Margin = end ? new Thickness(st == "aurora" ? 13 : 9, 0, -3, 0) : new Thickness(st == "aurora" ? 2 : -3, 0, st == "aurora" ? 14 : 9, 0);
            return f;
        }

        /// <summary>Bes yaprakli kiraz cicegi.</summary>
        public static FrameworkElement Blossom(double size, double turn = 0)
        {
            var c = new Canvas { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new RotateTransform(turn, size / 2, size / 2) };
            double m = size / 2, pw = size * 0.36, ph = size * 0.5;
            for (int k = 0; k < 5; k++)
            {
                var e = new Ellipse { Width = pw, Height = ph, Fill = B(k % 2 == 0 ? 0xF48FB1u : 0xF7A3C1u), RenderTransform = new RotateTransform(k * 72, pw / 2, ph) };
                Canvas.SetLeft(e, m - pw / 2); Canvas.SetTop(e, m - ph); c.Children.Add(e);
            }
            var d = size * 0.26; var dot = new Ellipse { Width = d, Height = d, Fill = B(0xFFD36E) };
            Canvas.SetLeft(dot, m - d / 2); Canvas.SetTop(dot, m - d / 2); c.Children.Add(dot);
            return c;
        }

        /// <summary>Dort koseli kucuk yildiz.</summary>
        public static Path Star(double s, uint rgb = 0xFFF1C2) => new Path { Data = Freeze(Geometry.Parse(StarData(s))), Fill = B(rgb), VerticalAlignment = VerticalAlignment.Center };
        static string StarData(double s)
        {
            string P(double x, double y) => x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "," + y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            double k = s * 0.2;
            return $"M{P(0, -s)} Q{P(k, -k)} {P(s, 0)} Q{P(k, k)} {P(0, s)} Q{P(-k, k)} {P(-s, 0)} Q{P(-k, -k)} {P(0, -s)} Z";
        }

        /// <summary>Hilal ay.</summary>
        public static FrameworkElement Moon(double s)
        {
            var g = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(s / 2, s / 2), s / 2, s / 2), new EllipseGeometry(new Point(s * 0.72, s * 0.38), s * 0.42, s * 0.42));
            g.Freeze();
            return new Path { Data = g, Fill = B(0xFFE08A), Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>Kucuk kar tanesi (alti kolu).</summary>
        public static FrameworkElement Flake(double s, uint rgb = 0xFFFFFF)
        {
            var c = new Canvas { Width = s, Height = s, VerticalAlignment = VerticalAlignment.Center };
            for (int k = 0; k < 3; k++)
            {
                double a = k * Math.PI / 3, r = s / 2;
                c.Children.Add(new Line { X1 = r - r * Math.Cos(a), Y1 = r - r * Math.Sin(a), X2 = r + r * Math.Cos(a), Y2 = r + r * Math.Sin(a), Stroke = B(rgb), StrokeThickness = Math.Max(1, s / 9), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            }
            return c;
        }

        /// <summary>Yilbasi susu: top.</summary>
        public static FrameworkElement Bauble(double s)
        {
            var c = new Canvas { Width = s, Height = s * 1.2, VerticalAlignment = VerticalAlignment.Center };
            var cap = new Rectangle { Width = s * 0.36, Height = s * 0.22, Fill = B(0xFFD36E) }; Canvas.SetLeft(cap, s * 0.32); c.Children.Add(cap);
            var ball = new Ellipse { Width = s, Height = s, Fill = new RadialGradientBrush(C(0x7FE0A8), C(0x1E8A55)) { GradientOrigin = new Point(0.35, 0.3) } }; Canvas.SetTop(ball, s * 0.2); c.Children.Add(ball);
            return c;
        }

        /// <summary>Suzulen yaprak.</summary>
        public static Path Petal() => new Path { Data = Freeze(Geometry.Parse("M0,0 C1.8,-3.2 6.4,-3 7,0 C6.4,3 1.8,3.2 0,0 Z")), Fill = B(0xF6A0C0, 235) };

        static TextBlock T(string text, double size, Brush b, bool bold)
        {
            var t = new TextBlock { Text = text, FontSize = size, Foreground = b, FontFamily = font, VerticalAlignment = VerticalAlignment.Center };
            if (bold) t.FontWeight = Theme.Bold;
            System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
            return t;
        }

        /// <summary>Satiri bastan doldurur. wave: muzik calarken ses dalgasi.</summary>
        public static void Build(StackPanel row, string st, List<(string key, string label, string value, bool hot)> parts, UIElement wave)
        {
            row.Children.Clear();
            if (wave is FrameworkElement { Parent: Panel old }) old.Children.Remove(wave); // dalga tek oge: onceki yerinden (saat stilinde ic panel) ayir
            row.Height = Height(st);
            var (ink, dim, hot) = Tone(st);
            font = st is "terminal" or "pixel" ? Mono : Theme.Ui;
            if (st == "pulse")
            {
                // saat hep var; sarki calinca adi ve dalgasi; yalniz uyari veren sayilar (sicaklik) araya girer. Gerisi ustune gelince.
                void Gap(double w) => row.Children.Add(new Border { Width = w });
                if (Settings.Current.PulseEyes) { var ey = PulseEye ?? new Eyes("eyes", "normal"); ey.Margin = new Thickness(-9, 0, 0, 0); ey.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(ey); }
                if (wave != null)
                {
                    row.Children.Add(wave);
                    if (!string.IsNullOrWhiteSpace(Song.title))
                    {
                        var sg = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 150 };
                        var a = T(Song.title.Trim(), 12.5, ink, true); a.TextTrimming = TextTrimming.CharacterEllipsis; sg.Children.Add(a);
                        if (!string.IsNullOrWhiteSpace(Song.artist)) { var b = T(Song.artist.Trim(), 10, dim, false); b.TextTrimming = TextTrimming.CharacterEllipsis; sg.Children.Add(b); }
                        row.Children.Add(sg); Gap(12); row.Children.Add(new Border { Width = 1, Height = 18, Background = Theme.OnDark(50) }); Gap(12);
                    }
                }
                row.Children.Add(T(DateTime.Now.ToString("HH:mm"), 17, ink, true));
                foreach (var p in parts.Where(p => p.hot)) row.Children.Add(Segment(p, false, 13, ink, dim, hot));
                return;
            }
            if (st == "clock") { Clock(row, parts, wave, ink, dim, hot); return; }
            if (st == "sakura" && parts.Count > 0) { var f = Blossom(15, 12); f.Margin = new Thickness(-4, 0, 9, 0); row.Children.Add(f); }
            if (st == "night" && parts.Count > 0) { var f = Moon(14); f.Margin = new Thickness(-3, 0, 10, 0); row.Children.Add(f); }
            if (st == "newyear" && parts.Count > 0) { var f = Bauble(12); f.Margin = new Thickness(-3, -2, 10, 0); row.Children.Add(f); }
            if (parts.Count > 0 && Ornament(st, false) is { } head) row.Children.Add(head);
            if (wave != null && parts.Count > 0) row.Children.Add(wave);
            bool ringBefore = false;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                bool first = i == 0;
                if (st == "rings" && RingOf(p, out double pct, out uint color))
                {
                    var r = Ring(pct, p.hot ? hot : B(color), p.key == "cpu" ? (p.value.EndsWith("°", StringComparison.Ordinal) ? Dil.T("CPU ısı") : "CPU") : p.label, p.value, ink, dim, p.hot ? hot : ink);
                    r.Margin = new Thickness(first ? -6 : 16, 0, 0, 0); row.Children.Add(r); ringBefore = true;
                    continue;
                }
                if (ringBefore) row.Children.Add(new Border { Width = 1, Height = 20, Background = Theme.OnDark(46), Margin = new Thickness(16, 0, 0, 0) });
                ringBefore = false;
                row.Children.Add(Segment(p, first, st == "rings" ? 14.5 : 13, ink, dim, hot));
            }
            if (st == "sakura" && parts.Count > 0) { var f = Blossom(11, -20); f.Margin = new Thickness(9, 0, -4, 0); f.Opacity = 0.85; row.Children.Add(f); }
            if (st == "night" && parts.Count > 0) { var f = new Canvas { Width = 14, Height = 16, Margin = new Thickness(9, 0, -4, 0), VerticalAlignment = VerticalAlignment.Center }; var a = Star(4); Canvas.SetLeft(a, 4); Canvas.SetTop(a, 5); var b = Star(2.4); Canvas.SetLeft(b, 11); Canvas.SetTop(b, 12); f.Children.Add(a); f.Children.Add(b); row.Children.Add(f); }
            if (st == "newyear" && parts.Count > 0) { var f = Flake(12); f.Margin = new Thickness(9, 0, -4, 0); row.Children.Add(f); }
            if (parts.Count > 0 && Ornament(st, true) is { } tail) row.Children.Add(tail);
        }

        static StackPanel Segment((string key, string label, string value, bool hot) p, bool first, double size, Brush ink, Brush dim, Brush hot)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(first ? 0 : p.label == "" ? 9 : 16, 0, 0, 0) };
            if (p.label != "") { var lb = T(p.label, 12, dim, false); lb.Margin = new Thickness(0, 0, 6, 0); sp.Children.Add(lb); }
            sp.Children.Add(T(p.value, size, p.hot ? hot : ink, true));
            return sp;
        }

        static bool RingOf((string key, string label, string value, bool hot) p, out double pct, out uint color)
        {
            color = p.key == "cpu" ? 0x8FD3FFu : p.key == "ram" ? 0xB59BFFu : p.key == "phone" ? 0x7FE0B5u : 0xFFC58Au;
            pct = 0;
            return (p.key == "cpu" || p.key == "ram" || p.key == "phone" || p.key == "gpu") && double.TryParse(p.value.Trim('%', '°', ' '), out pct);
        }

        static StackPanel Ring(double pct, Brush color, string label, string value, Brush ink, Brush dim, Brush val, Brush track = null)
        {
            const double S = 28, R = 11.5, M = S / 2;
            var g = new Grid { Width = S, Height = S, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(new Ellipse { Width = 2 * R + 3, Height = 2 * R + 3, Stroke = track ?? Theme.OnDark(38), StrokeThickness = 3 });
            double a = Math.Clamp(pct, 0, 99.9) / 100 * 2 * Math.PI;
            if (a > 0.05)
            {
                var geo = new StreamGeometry();
                using (var c = geo.Open())
                {
                    c.BeginFigure(new Point(M, M - R), false, false);
                    c.ArcTo(new Point(M + R * Math.Sin(a), M - R * Math.Cos(a)), new Size(R, R), 0, a > Math.PI, SweepDirection.Clockwise, true, false);
                }
                geo.Freeze();
                g.Children.Add(new Path { Data = geo, Stroke = color, StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            }
            var tx = new StackPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(T(label, 10.5, dim, false));
            var v = T(value, 13, val, true); v.Margin = new Thickness(0, -2, 0, 0); tx.Children.Add(v);
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { g, tx } };
        }

        /// <summary>Saat tam ortada kalsin diye iki yan ayni genislikte.</summary>
        static void Clock(StackPanel row, List<(string key, string label, string value, bool hot)> parts, UIElement wave, Brush ink, Brush dim, Brush hot)
        {
            var rest = parts.Where(p => p.key != "clock").ToList();
            StackPanel Side(IEnumerable<(string key, string label, string value, bool hot)> l, HorizontalAlignment h)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = h };
                foreach (var p in l) sp.Children.Add(Segment(p, sp.Children.Count == 0, 13, ink, dim, hot));
                return sp;
            }
            var inf = new Size(double.PositiveInfinity, double.PositiveInfinity);
            // iki yan birbirine en yakin genislikte olsun; "CPU 54 %47" bolunmesin
            double Wide(IEnumerable<(string key, string label, string value, bool hot)> l) { var x = Side(l, HorizontalAlignment.Center); x.Measure(inf); return x.DesiredSize.Width; }
            double extra = wave != null ? 30 : 0;
            int half = Enumerable.Range(0, rest.Count + 1).Where(i => i == rest.Count || rest[i].label != "" || rest[i].key != "cpu")
                .OrderBy(i => Math.Abs(Wide(rest.Take(i)) + extra - Wide(rest.Skip(i)))).First();
            var left = Side(rest.Take(half), HorizontalAlignment.Center); var right = Side(rest.Skip(half), HorizontalAlignment.Center);
            if (wave != null) left.Children.Insert(0, wave);
            left.Measure(inf); right.Measure(inf);
            double w = Math.Max(left.DesiredSize.Width, right.DesiredSize.Width);
            var time = T(DateTime.Now.ToString("HH:mm"), 22, ink, true); time.Margin = new Thickness(w > 0 ? 18 : 2, -2, w > 0 ? 18 : 2, 0);
            row.Children.Add(new Grid { Width = w, Children = { left } });
            row.Children.Add(time);
            row.Children.Add(new Grid { Width = w, Children = { right } });
        }

        /// <summary>Ayarlardaki stil secici ve canli onizleme icin durağan kapsul.</summary>
        public static Border Sample(string st, int max = 99)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Build(row, st, IslandWindow.StatusParts(true).Take(max).ToList(), null);
            var (back, line, width, effect) = Look(st, Perf.Saver ? null : new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.3, Color = Colors.Black });
            return new Border { Child = row, Padding = new Thickness(17, 0, 17, 0), Background = back, BorderBrush = line, BorderThickness = new Thickness(width), CornerRadius = new CornerRadius(Radius(st)), Effect = effect };
        }
    }
}
