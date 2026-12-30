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
            ("classic", "Klasik", "Sade, koyu kapsül"), ("snow", "Kar Cam", "Açık, buzlu cam"), ("rings", "Halkalı", "Değerler dolan halkalarla"),
            ("neon", "Neon Çizgi", "Işıyan mavi mor kenar"), ("clock", "Saat Ortada", "Büyük saat, bilgiler iki yanda"),
            ("sakura", "Sakura", "Pembe kiraz çiçekleri, üstüne gelince yaprak süzülür"),
            ("cloud", "Bulut", "Gök mavisi, minik bulutlu"),
            ("candy", "Şeker", "Pembe mor, renkli şekerler"),
            ("berry", "Çilek", "Çilekli tatlı pembe"),
            ("meadow", "Papatya", "Yeşil çayır, papatyalar"),
            ("night", "Yıldızlı Gece", "Lacivert gökyüzü, ay ve parlayan yıldızlar"),
            ("aurora", "Kuzey Işıkları", "Yeşilden mora akan gece göğü, yıldızlar kırpışır"),
            ("ocean", "Okyanus", "Derin mavi su, baloncuklar yukarı çıkar"),
            ("sunset", "Gün Batımı", "Turuncudan mora, batan güneşle"),
            ("autumn", "Sonbahar", "Sıcak kahve tonları, yapraklar dökülür"),
            ("terminal", "Terminal", "Siyah ekran, yeşil yazı, akan 0 ve 1'ler"),
            ("newyear", "Yılbaşı", "Kırmızı, süslü, kar yağar. 1 Aralık – 10 Ocak arası"),
        };

        /// <summary>Yilbasi stili gecici: 1 Aralik - 10 Ocak.</summary>
        public static bool NewYearSeason { get { var d = DateTime.Now; return d.Month == 12 || (d.Month == 1 && d.Day <= 10); } }
        public static (string key, string name, string desc)[] All => all.Where(a => a.key != "newyear" || NewYearSeason).ToArray();

        /// <summary>Yilbasi bitince kullanicinin onceki stiline doner.</summary>
        public static string Now
        {
            get
            {
                var s = Settings.Current.TopStyle;
                if (s == "newyear" && !NewYearSeason) s = Settings.Current.TopStyleBefore;
                return all.Any(a => a.key == s) && s != "newyear" || s == "newyear" && NewYearSeason ? s : "classic";
            }
        }
        public static double Height(string st) => st == "rings" ? 44 : st == "clock" ? 42 : 34;
        public static double Radius(string st) { double r = Settings.Current.TopRadius; return r > 16.5 ? Height(st) / 2 : r; }

        static Color C(uint rgb, byte a = 255) => Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static SolidColorBrush B(uint rgb, byte a = 255) { var b = new SolidColorBrush(C(rgb, a)); b.Freeze(); return b; }
        static readonly Brush NeonLine = Freeze(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(0x3FB6FF), 0), new GradientStop(C(0x8A6BFF), 0.5), new GradientStop(C(0x3FB6FF), 1) }, 0));
        static readonly Effect NeonGlow = Freeze(new DropShadowEffect { BlurRadius = 20, ShadowDepth = 0, Opacity = 0.75, Color = C(0x5A8BFF) });
        static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

        /// <summary>Kapsulun zemini, kenari ve golgesi.</summary>
        public static (Brush back, Brush line, double width, Effect effect) Look(string st, Effect shade, bool solid = false)
        {
            double o = solid ? 1 : Math.Clamp(Settings.Current.TopOpacity, 20, 100) / 100.0;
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
        public static Brush WaveBrush(string st) => st == "snow" ? B(0x2F7EA8) : st == "sakura" ? B(0xD9487E) : st == "night" ? B(0xFFE08A) : st == "newyear" ? B(0xFFE7A8) : st == "aurora" ? B(0x8CF5CF) : st == "ocean" ? B(0xBDF0FF) : st == "sunset" ? B(0xFFD9A0) : st == "autumn" ? B(0xFFC27A) : st == "terminal" ? B(0x5CFF8A) : st == "cloud" ? B(0x3A86C8) : st == "candy" ? B(0xB04FC4) : st == "berry" ? B(0xDB3A54) : st == "meadow" ? B(0x4C8F35) : null;

        /// <summary>Stilin yazi renkleri: ana, soluk, uyari.</summary>
        static (Brush ink, Brush dim, Brush hot) Tone(string st) => st switch
        {
            "snow" => (B(0x14304A), B(0x4B6B80), B(0xB3382B)),
            "sakura" => (B(0x5A2140), B(0xA0587A), B(0xC2334D)),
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

        /// <summary>Kapsulun basindaki ve sonundaki susler.</summary>
        static FrameworkElement Ornament(string st, bool end)
        {
            FrameworkElement f = (st, end) switch
            {
                ("aurora", false) => Star(5, 0x9CFFDD), ("aurora", true) => Star(3.5, 0xD9C2FF),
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
            font = st == "terminal" ? Mono : Theme.Ui;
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
                    var r = Ring(pct, p.hot ? hot : B(color), p.key == "cpu" ? (p.value.EndsWith("°", StringComparison.Ordinal) ? "CPU ısı" : "CPU") : p.label, p.value, ink, dim, p.hot ? hot : ink);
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

        static StackPanel Ring(double pct, Brush color, string label, string value, Brush ink, Brush dim, Brush val)
        {
            const double S = 28, R = 11.5, M = S / 2;
            var g = new Grid { Width = S, Height = S, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(new Ellipse { Width = 2 * R + 3, Height = 2 * R + 3, Stroke = Theme.OnDark(38), StrokeThickness = 3 });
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
