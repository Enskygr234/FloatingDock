using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace FloatingDock
{
    /// <summary>
    /// Kuculmus ust kapsul: cizgi yerine surat, goz(ler). Ifadeler olaylarla degisir (muzik, sicaklik, gece, durtme...),
    /// bakis yalniz fare belirgin yer degistirince oynar. Dururken hicbir sey cizdirmez.
    /// </summary>
    sealed class Eyes : Grid
    {
        public static readonly (string key, string name, Color color)[] Palette =
        {
            ("ice", Dil.T("Buz mavisi"), Color.FromRgb(0x8F, 0xD8, 0xFF)), ("green", Dil.T("Yeşil"), Color.FromRgb(0x6E, 0xE7, 0x8B)), ("violet", Dil.T("Mor"), Color.FromRgb(0xB7, 0x9C, 0xFF)),
            ("pink", Dil.T("Pembe"), Color.FromRgb(0xFF, 0x8F, 0xC7)), ("red", Dil.T("Kırmızı"), Color.FromRgb(0xFF, 0x5C, 0x5C)), ("amber", Dil.T("Turuncu"), Color.FromRgb(0xFF, 0xB0, 0x4A)),
            ("yellow", Dil.T("Sarı"), Color.FromRgb(0xFF, 0xE3, 0x6B)), ("white", Dil.T("Beyaz"), Color.FromRgb(0xF4, 0xF7, 0xFA))
        };
        public static readonly (string key, string name)[] Styles = { ("robot", "Robot"), ("cat", Dil.T("Kedi")), ("heart", Dil.T("Kalp")), ("pixel", Dil.T("Piksel")) };
        /// <summary>Ayarlardaki ornek satiri icin.</summary>
        public static readonly (string mood, string name)[] Moods = { ("normal", "Normal"), ("happy", Dil.T("Keyifli")), ("surprised", Dil.T("Şaşkın")), ("hot", Dil.T("Terli")), ("sleepy", Dil.T("Uykulu")), ("angry", Dil.T("Kızgın")), ("focus", Dil.T("Odakta")), ("sad", Dil.T("Üzgün")) };
        public static readonly (string wear, string name)[] Outfits = { ("rain", Dil.T("Yağmur")), ("cold", Dil.T("Kar, soğuk")), ("sun", Dil.T("Sıcak")), ("party", Dil.T("Doğum günü")) };

        /// <summary>Suratin giydigi tema: kapsul stili (ayar kapaliysa klasik).</summary>
        public static string ThemeKey => Settings.Current.FaceTheme && Now != "line" && Now != "eye" && OwnThemes.Is(CapsuleStyle.Now) ? CapsuleStyle.Now : Settings.Current.FaceTheme && Now != "line" && Now != "eye" && CapsuleStyle.Now is "sakura" or "snow" or "neon" or "night" or "newyear" or "aurora" or "ocean" or "sunset" or "autumn" or "terminal" or "cloud" or "candy" or "berry" or "meadow" or "galaxy" or "gold" or "lava" or "coffee" or "rainbow" or "pixel" or "pulse" or "glow" or "orbit" ? CapsuleStyle.Now : "classic";

        static SolidColorBrush Br(uint rgb, byte a = 255) { var b = new SolidColorBrush(Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); b.Freeze(); return b; }

        /// <summary>Acik zeminli temalar: koyu cizgi ister.</summary>
        static bool Light(string k) => OwnThemes.Is(k) ? !Theme.Dark : k is "snow" or "sakura" or "cloud" or "candy" or "berry" or "meadow" or "coffee" or "rainbow";

        /// <summary>Kucuk kapsulun zemini, kenari ve isigi (temaya gore).</summary>
        public static (Brush back, Brush line, double width, System.Windows.Media.Effects.Effect fx) Look()
        {
            if (OwnThemes.Is(ThemeKey)) { var o = CapsuleStyle.Look(ThemeKey, null, true); return (o.back, o.line, 1, null); }
            switch (ThemeKey)
            {
                case "sakura": return (new LinearGradientBrush(Color.FromRgb(0xFF, 0xEA, 0xF1), Color.FromRgb(0xF7, 0xC3, 0xD6), 90), Br(0xFFFFFF, 220), 1, null);
                case "snow": return (new LinearGradientBrush(Color.FromRgb(0xF7, 0xFC, 0xFF), Color.FromRgb(0xDC, 0xEE, 0xF7), 90), Br(0xFFFFFF, 235), 1, null);
                case "night": return (new LinearGradientBrush(Color.FromRgb(0x0E, 0x1A, 0x3A), Color.FromRgb(0x22, 0x30, 0x6A), 0), Br(0x9FB4FF, 90), 1, null);
                case "newyear": return (new LinearGradientBrush(Color.FromRgb(0xB3, 0x26, 0x3A), Color.FromRgb(0x7E, 0x16, 0x26), 90), Br(0xFFD98A, 170), 1, null);
                case "aurora": case "ocean": case "sunset": case "autumn": case "terminal": case "cloud": case "candy": case "berry": case "meadow": case "galaxy": case "gold": case "lava": case "coffee": case "rainbow": case "pixel": case "pulse": case "glow": case "orbit": { var l = CapsuleStyle.Look(ThemeKey, null, true); return (l.back, l.line, 1, null); }
                case "neon": return (Br(0x07090F, 252), new LinearGradientBrush(Color.FromRgb(0x3F, 0xB6, 0xFF), Color.FromRgb(0x8A, 0x6B, 0xFF), 0), 1.5, Perf.Saver ? null : new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = 0.7, Color = Color.FromRgb(0x5A, 0x8B, 0xFF) });
                default: return (Br(0x15181C, 252), Theme.OnDark(40), 0.7, null);
            }
        }

        public static Color Pick
        {
            get
            {
                if (OwnThemes.Find(ThemeKey) is { } own) { uint q = OwnThemes.Inks(own).wave; return Color.FromRgb((byte)(q >> 16), (byte)(q >> 8), (byte)q); }
                switch (ThemeKey)
                {
                    case "sakura": return Color.FromRgb(0x8E, 0x2F, 0x5E);
                    case "snow": return Color.FromRgb(0x2F, 0x7E, 0xA8);
                    case "night": return Color.FromRgb(0xFF, 0xE9, 0xA8);
                    case "newyear": return Color.FromRgb(0xFF, 0xFF, 0xFF);
                    case "neon": return Color.FromRgb(0x6F, 0xD8, 0xFF);
                    case "aurora": return Color.FromRgb(0x9C, 0xFF, 0xDD);
                    case "ocean": return Color.FromRgb(0xDD, 0xF6, 0xFF);
                    case "sunset": return Color.FromRgb(0xFF, 0xE7, 0xB8);
                    case "autumn": return Color.FromRgb(0xFF, 0xD0, 0x8F);
                    case "terminal": return Color.FromRgb(0x5C, 0xFF, 0x8A);
                    case "pulse": return Color.FromRgb(0xFF, 0x9D, 0x6C);
                    case "glow": return Color.FromRgb(0x8F, 0xE9, 0xFF);
                    case "orbit": return Color.FromRgb(0x8F, 0xD8, 0xFF);
                    case "galaxy": return Color.FromRgb(0xE3, 0xCB, 0xFF);
                    case "gold": return Color.FromRgb(0xF7, 0xDE, 0x92);
                    case "lava": return Color.FromRgb(0xFF, 0xB3, 0x5C);
                    case "coffee": return Color.FromRgb(0x5A, 0x34, 0x1C);
                    case "rainbow": return Color.FromRgb(0x6A, 0x4A, 0xB8);
                    case "pixel": return Color.FromRgb(0x7F, 0xE3, 0xFF);
                    case "cloud": return Color.FromRgb(0x2B, 0x66, 0x9C);
                    case "candy": return Color.FromRgb(0x8A, 0x3A, 0xA6);
                    case "berry": return Color.FromRgb(0xB0, 0x24, 0x40);
                    case "meadow": return Color.FromRgb(0x3C, 0x74, 0x2A);
                }
                if (Settings.Current.EyeColor == "accent") return Theme.AccentOnDark;
                foreach (var p in Palette) if (p.key == Settings.Current.EyeColor) return p.color;
                return Palette[0].color;
            }
        }
        /// <summary>"face" | "eyes" | "eye" | "line"</summary>
        public static string Now => Settings.Current.TopRest switch { "line" => "line", "eye" => "eye", "eyes" => "eyes", _ => "face" };
        public static string Style => Settings.Current.EyeStyle is "cat" or "heart" or "pixel" ? Settings.Current.EyeStyle : ThemeKey is "terminal" or "pixel" ? "pixel" : "robot";
        public static (double w, double h, double top) Size(string kind) => kind switch { "line" => (120, 5, 3), "eye" => (46, 20, 2), "eyes" => (52, 18, 2), _ => (62, 28, 1) };

        static readonly Color Hot = Color.FromRgb(0xFF, 0x7A, 0x55), Mad = Color.FromRgb(0xFF, 0x5A, 0x5A), Dark = Color.FromRgb(0x10, 0x13, 0x17);
        static readonly Random rnd = new Random();

        readonly string kind, style, theme, wear;
        readonly bool sample, dark;
        readonly Color? tint;
        readonly SolidColorBrush ink = new SolidColorBrush(Pick);
        readonly TranslateTransform look = new TranslateTransform(), lookFace = new TranslateTransform();
        readonly ScaleTransform lid = new ScaleTransform(1, 1), pop = new ScaleTransform(1, 1);
        readonly Canvas eyesLayer = new Canvas(), extra = new Canvas();
        string mood = "", eventMood; DateTime eventUntil, blinkAt = DateTime.Now.AddSeconds(3), yawnAt = DateTime.Now.AddSeconds(40);
        (int x, int y) gaze; bool wasAsleep;
        readonly List<DateTime> pokes = new List<DateTime>();

        public Eyes(string kind, string forceMood = null, bool onDark = false)
        {
            this.kind = kind; style = Style; theme = ThemeKey; wear = kind == "face" ? Life.Outfit : ""; sample = forceMood != null;
            if (onDark && Light(ThemeKey)) { tint = OwnThemes.Find(ThemeKey) is { } ot && OwnThemes.Hsl(ot.H1, .85, .82) is var oq ? Color.FromRgb((byte)(oq >> 16), (byte)(oq >> 8), (byte)oq) : ThemeKey == "meadow" ? Color.FromRgb(0xB6, 0xE5, 0x9E) : ThemeKey == "coffee" ? Color.FromRgb(0xF0, 0xCF, 0xA4) : ThemeKey is "candy" or "rainbow" ? Color.FromRgb(0xE3, 0xB5, 0xFF) : ThemeKey is "snow" or "cloud" ? Color.FromRgb(0x8F, 0xD8, 0xFF) : Color.FromRgb(0xFF, 0xA9, 0xC9); ink.Color = tint.Value; } // koyu zeminde okunan renk
            dark = onDark;
            var (w, h, _) = Size(kind);
            Width = w; Height = h; IsHitTestVisible = false; ClipToBounds = false;
            RenderTransform = pop; RenderTransformOrigin = new Point(0.5, 0.5);
            if (kind == "eye") { BuildRealEye(w, h); return; }
            eyesLayer.RenderTransform = new TransformGroup { Children = { lid, look } };
            extra.RenderTransform = lookFace; // agiz ve kaslar da gozle birlikte (daha az) doner: surat yamulmasin
            Children.Add(eyesLayer); Children.Add(extra);
            Show(forceMood ?? "normal", false);
        }

        double EyeY => kind == "face" ? 10.5 : Height / 2;
        double EyeGap => kind == "face" ? 9.5 : 7.45;

        // ---------------- ifadeler ----------------

        /// <summary>Durtme: bir iki kez gulumser, ust uste cok durtersen kizar.</summary>
        public void Poke()
        {
            var now = DateTime.Now;
            pokes.Add(now); pokes.RemoveAll(t => (now - t).TotalSeconds > 2.5);
            if (pokes.Count >= 5) { pokes.Clear(); Event("angry", 3200); }
            else if (now > eventUntil || eventMood == "giggle") Event("giggle", 750); // kizginken ya da basi donerken gulmesin
        }
        public void Dizzy() { if (pokes.Count > 3 || (eventMood == "angry" && DateTime.Now < eventUntil)) return; pokes.Clear(); Event("dizzy", 2200); }
        /// <summary>Sarj takildi, internet geldi: keyiflenir.</summary>
        public void Cheer(int ms) => Event("happy", ms);
        public void Surprise() => Event("surprised", 1200);

        void Event(string m, int ms)
        {
            if (!Settings.Current.FaceMoods) { if (m == "giggle") Blink(); return; }
            eventMood = m; eventUntil = DateTime.Now.AddMilliseconds(ms);
            Show(m, true);
        }

        /// <summary>Kapsul saniyede birkac kez cagirir. cx, cy: gozun ekrandaki yeri; px, py: fare.</summary>
        public void Tick(double cx, double cy, double px, double py, bool playing)
        {
            if (sample) return;
            var now = DateTime.Now;
            bool hot = Sensors.CpuTemp >= Settings.Current.TopHot || HeavyApp.Strained, moods = Settings.Current.FaceMoods;
            if (kind == "eye") { TickRealEye(cx, cy, px, py, hot); return; }
            double idle = IdleSeconds();
            bool asleep = idle > 120 && (Settings.Current.EyeFollow || moods);
            string m;
            if (now < eventUntil) m = eventMood;
            else if (asleep) m = "asleep";
            else if (!moods) m = "normal";
            else if (hot) m = "hot";
            else if (Life.Sad) m = "sad";
            else if (Life.LowBattery) m = "low";
            else if (playing) m = "happy";
            else if (now.Hour < 6) m = "sleepy";
            else m = "normal";
            if (wasAsleep && !asleep && moods && now.Hour >= 6 && now.Hour < 11) { wasAsleep = false; Event("yawn", 1700); return; } // gunaydin
            wasAsleep = asleep;
            if (m == "sleepy" && now > yawnAt) { yawnAt = now.AddSeconds(35 + rnd.Next(30)); Event("yawn", 1500); return; }
            if (m != mood) Show(m, true);
            if (!moods || m != "angry") Tint(hot && moods ? Hot : Pick);

            bool still = Perf.Saver || !Theme.Motion;
            if (still || !Settings.Current.EyeFollow || m == "asleep" || m == "dizzy") { Turn((0, 0)); }
            else
            {
                double dx = px - cx, dy = py - cy, d = Math.Sqrt(dx * dx + dy * dy);
                Turn(d < 60 ? (0, 0) : ((int)Math.Round(2 * dx / d), (int)Math.Round(2 * Math.Max(0, dy) / d)));
            }
            if (still || now < blinkAt || m is "happy" or "giggle" or "asleep" or "dizzy" or "yawn") return;
            blinkAt = now.AddSeconds(4 + rnd.NextDouble() * 5);
            Blink();
        }

        internal void Blink()
        {
            if (!Theme.Motion) return;
            double b = mood is "sleepy" or "low" ? 0.5 : 1;
            var a = new DoubleAnimation(b, 0.1, TimeSpan.FromMilliseconds(80)) { AutoReverse = true, FillBehavior = FillBehavior.Stop };
            Timeline.SetDesiredFrameRate(a, 30);
            lid.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        void Tint(Color c) { if (ink.Color != c) ink.Color = c; }

        /// <summary>Bakis 5 x 3 yone yuvarlanir: fare kipirdadikca degil, yon degisince oynar.</summary>
        void Turn((int x, int y) g)
        {
            if (g == gaze) return;
            gaze = g;
            double kx = kind == "eye" ? 3.4 : kind == "face" ? 1.7 : 3.1, ky = kind == "eye" ? 1.3 : kind == "face" ? 0.9 : 1.2;
            void Go(TranslateTransform t, DependencyProperty p, double to) { var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(150)) { EasingFunction = Theme.EaseOut }; Timeline.SetDesiredFrameRate(a, 30); t.BeginAnimation(p, a); }
            Go(look, TranslateTransform.XProperty, g.x * kx); Go(look, TranslateTransform.YProperty, g.y * ky);
            if (kind == "face") { Go(lookFace, TranslateTransform.XProperty, g.x * kx * 0.7); Go(lookFace, TranslateTransform.YProperty, g.y * ky * 0.6); }
        }

        // ---------------- cizim ----------------

        void Show(string m, bool animate)
        {
            mood = m;
            eyesLayer.Children.Clear(); extra.Children.Clear();
            lid.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            lid.CenterY = EyeY;
            lid.ScaleY = m is "sleepy" or "low" ? 0.5 : 1;
            Tint(m == "angry" ? Mad : m == "hot" ? Hot : tint ?? Pick);
            double cx = Width / 2;
            foreach (int side in new[] { -1, 1 }) Place(eyesLayer, EyeFor(m, side), cx + side * EyeGap, EyeY);
            if (m == "angry")
                foreach (int side in new[] { -1, 1 })
                    extra.Children.Add(new Line { X1 = cx + side * (EyeGap + 5), Y1 = EyeY - 7.6, X2 = cx + side * (EyeGap - 3.5), Y2 = EyeY - 5.2, Stroke = ink, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            if (m == "hot") Place(extra, new Path { Data = G("M0,-3.2 C1.9,-0.4 2,2.2 0,2.2 C-2,2.2 -1.9,-0.4 0,-3.2 Z"), Fill = new SolidColorBrush(Color.FromRgb(0x8F, 0xD8, 0xFF)) }, cx + EyeGap + 7.5, EyeY - 4);
            if (m == "sad")
            {
                foreach (int side in new[] { -1, 1 })
                    extra.Children.Add(new Line { X1 = cx + side * (EyeGap + 4.5), Y1 = EyeY - 5.6, X2 = cx + side * (EyeGap - 3), Y2 = EyeY - 7.8, Stroke = ink, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                Place(extra, new Path { Data = G("M0,-2.8 C1.7,-0.3 1.8,2 0,2 C-1.8,2 -1.7,-0.3 0,-2.8 Z"), Fill = Br(0x6CC4FF) }, cx - EyeGap - 5.6, EyeY + 6);
            }
            if (m == "low" && kind == "face")
            {
                // bitmek uzere olan pil
                Place(extra, new Rectangle { Width = 9, Height = 5, RadiusX = 1.4, RadiusY = 1.4, Stroke = Br(0xFF6B6B), StrokeThickness = 1 }, 7.5, 18);
                Place(extra, new Rectangle { Width = 2, Height = 2.6, Fill = Br(0xFF6B6B) }, 8.9, 19.2); Place(extra, new Rectangle { Width = 1, Height = 2.2, Fill = Br(0xFF6B6B) }, 16.8, 19.4);
            }
            if (m == "asleep") { var z = new TextBlock { Text = "z", FontSize = 8, FontWeight = FontWeights.Bold, Foreground = ink, Opacity = 0.8 }; Canvas.SetLeft(z, Width - 9); Canvas.SetTop(z, -2); extra.Children.Add(z); }
            if (kind == "face") Place(extra, Mouth(m), cx, 21.5);
            if (m == "focus")
            {
                // pomodoro: yuvarlak gozluk
                var frame = new SolidColorBrush(!dark && Light(theme) ? Dark : Color.FromRgb(0xF4, 0xF7, 0xFA));
                foreach (int side in new[] { -1, 1 })
                    Place(extra, new Rectangle { Width = EyeGap * 2 - 2.6, Height = 15, RadiusX = 6.5, RadiusY = 6.5, Stroke = frame, StrokeThickness = 1.4, Fill = Br(0xFFFFFF, 22) }, cx + side * EyeGap - EyeGap + 1.3, EyeY - 7.5);
                extra.Children.Add(new Line { X1 = cx - 1.6, X2 = cx + 1.6, Y1 = EyeY - 1, Y2 = EyeY - 1, Stroke = frame, StrokeThickness = 1.4 });
            }
            if (!dark) Wear(m, cx);
            if (!dark) Dress(cx); // zamanlayicida sus gozlugun ustune biniyor
            if (animate && Theme.Motion && !Perf.Saver)
            {
                var a = new DoubleAnimation(m is "surprised" or "angry" ? 1.12 : 0.9, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } };
                Timeline.SetDesiredFrameRate(a, 30);
                pop.BeginAnimation(ScaleTransform.ScaleXProperty, a); pop.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }

        /// <summary>Havaya ve gune gore: semsiye, atki, gunes gozlugu, dogum gunu sapkasi.</summary>
        void Wear(string m, double cx)
        {
            switch (wear)
            {
                case "rain":
                    {
                        var u = new Canvas { RenderTransform = new TransformGroup { Children = { new ScaleTransform(0.92, 0.92), new RotateTransform(-14) } } };
                        u.Children.Add(new Path { Data = G("M6,5 L6,10.6 Q6,12.4 7.5,12.4 Q8.8,12.4 8.8,11"), Stroke = Br(Light(theme) ? 0x5A4A52u : 0xE8EDF2u), StrokeThickness = 1.1, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                        u.Children.Add(new Path { Data = G("M0,6 A6,6 0 0 1 12,6 Q10,4.5 8,6 Q6,4.5 4,6 Q2,4.5 0,6 Z"), Fill = Br(0xFF6B6B) });
                        u.Children.Add(new Path { Data = G("M4,6 Q3.6,2.4 6,0 Q8.4,2.4 8,6 Q6,4.5 4,6 Z"), Fill = Br(0xFFD3D3) });
                        Place(extra, u, 4.8, 5); break;
                    }
                case "cold":
                    {
                        // kapsulun disina tasmasin
                        var s = new Canvas { Clip = new RectangleGeometry(new Rect(0.6, 0.6, Width - 1.2, Height - 1.2), Height / 2, Height / 2) };
                        s.Children.Add(new Path { Data = G("M6,22.4 Q31,27 56,22.4 L56,29 L6,29 Z"), Fill = Br(0xE5484D) });
                        s.Children.Add(new Path { Data = G("M41,23.6 L46.6,22.6 L48.6,29 L42,29 Z"), Fill = Br(0xB9313A) });
                        foreach (double x in new[] { 18.0, 25, 36 }) s.Children.Add(new Path { Data = G(FormattableString.Invariant($"M{x},22.800 L{x + 1.8},29")), Stroke = Br(0xFFFFFF, 210), StrokeThickness = 1.4 });
                        extra.Children.Add(s); break;
                    }
                case "sun" when m is "normal" or "happy" or "giggle" or "surprised":
                    {
                        var frame = Br(Light(theme) ? 0x15181Cu : 0xF4F7FAu);
                        var lens = new LinearGradientBrush(Color.FromRgb(0x2B, 0x2F, 0x4A), Color.FromRgb(0xC2, 0x5B, 0x3F), 90); lens.Freeze();
                        foreach (int side in new[] { -1, 1 })
                        {
                            Place(extra, new Rectangle { Width = 15.4, Height = 10.4, RadiusX = 4.4, RadiusY = 4.4, Stroke = frame, StrokeThickness = 1, Fill = lens }, cx + side * EyeGap - 7.7, EyeY - 5.2);
                            Place(extra, new Line { X1 = 0, Y1 = 3, X2 = 2.6, Y2 = 0, Stroke = Br(0xFFFFFF, 150), StrokeThickness = 1.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, cx + side * EyeGap - 4.6, EyeY - 2.8);
                        }
                        extra.Children.Add(new Line { X1 = cx - 2, X2 = cx + 2, Y1 = EyeY - 2.4, Y2 = EyeY - 2.4, Stroke = frame, StrokeThickness = 1.3 });
                        break;
                    }
                case "party":
                    {
                        var hat = new Canvas { RenderTransform = new TransformGroup { Children = { new ScaleTransform(0.75, 0.75), new RotateTransform(-28) } } };
                        hat.Children.Add(new Path { Data = G("M0,10 L5.5,-2 L11,10 Q5.5,12 0,10 Z"), Fill = Br(0x8A6BFF) });
                        hat.Children.Add(new Path { Data = G("M1.6,6.6 L8.6,4.8 L9.700,7.200 L0.600,9.200 Z"), Fill = Br(0xFFD36E) });
                        Place(hat, new Ellipse { Width = 4.2, Height = 4.2, Fill = Br(0xFF6B8B) }, 3.4, -4.2);
                        Place(extra, hat, 5, 9.4); break;
                    }
            }
        }

        /// <summary>Temaya ozel susler: yanak, cicek, ay, kar tanesi, Noel Baba sapkasi, neon isik.</summary>
        void Dress(double cx)
        {
            bool face = kind == "face";
            if (face && (Light(theme) || theme is "newyear" or "sunset" or "autumn") && mood is not "angry" and not "asleep")
                foreach (int side in new[] { -1, 1 })
                    Place(extra, new Ellipse { Width = 5.5, Height = 3.2, Fill = Br(theme == "newyear" ? 0xFF9AA8u : theme == "sunset" ? 0xFFB36Bu : theme == "autumn" ? 0xE8703Au : 0xFF7FA8u, 150) }, cx + side * (EyeGap + 5.5) - 2.75, EyeY + 4.4);
            if (OwnThemes.Find(theme) is { } own) { if (DockLook.Mini(own.Orn, 9.5) is { } f) { Canvas.SetLeft(f, Width - 15); Canvas.SetTop(f, 2); extra.Children.Add(f); } return; }
            switch (theme)
            {
                case "sakura": { var f = CapsuleStyle.Blossom(9, 18); Canvas.SetLeft(f, Width - 15); Canvas.SetTop(f, 1.5); extra.Children.Add(f); break; }
                case "galaxy": { var f = CapsuleStyle.Planet(12); Canvas.SetLeft(f, Width - 16); Canvas.SetTop(f, 2); extra.Children.Add(f); break; }
                case "gold": { var f = CapsuleStyle.Gem(8); Canvas.SetLeft(f, Width - 14); Canvas.SetTop(f, 3); extra.Children.Add(f); break; }
                case "lava": { var f = CapsuleStyle.Flame(8); Canvas.SetLeft(f, Width - 14); Canvas.SetTop(f, 2); extra.Children.Add(f); break; }
                case "coffee": { var f = CapsuleStyle.Cup(11); Canvas.SetLeft(f, Width - 15); Canvas.SetTop(f, 2); extra.Children.Add(f); break; }
                case "rainbow": { var f = CapsuleStyle.Rainbow(12); Canvas.SetLeft(f, Width - 17); Canvas.SetTop(f, 2.5); extra.Children.Add(f); break; }
                case "pixel": { var f = CapsuleStyle.PixelHeart(8); Canvas.SetLeft(f, Width - 13); Canvas.SetTop(f, 3); extra.Children.Add(f); break; }
                case "cloud": { var f = DockLook.Cloud(13); Canvas.SetLeft(f, Width - 17); Canvas.SetTop(f, 2); extra.Children.Add(f); break; }
                case "candy": { var f = DockLook.Candy(12, 0xFF6FAE, -20); Canvas.SetLeft(f, Width - 16); Canvas.SetTop(f, 2.5); extra.Children.Add(f); break; }
                case "berry": { var f = DockLook.Strawberry(9.5, 14); Canvas.SetLeft(f, Width - 15); Canvas.SetTop(f, 1.5); extra.Children.Add(f); break; }
                case "meadow": { var f = DockLook.Daisy(9.5, 8); Canvas.SetLeft(f, Width - 15); Canvas.SetTop(f, 1.5); extra.Children.Add(f); break; }
                case "snow": { var f = CapsuleStyle.Flake(7, 0x7FB8D8); Canvas.SetLeft(f, Width - 13); Canvas.SetTop(f, 3); extra.Children.Add(f); break; }
                case "night":
                    {
                        var mo = CapsuleStyle.Moon(7); Canvas.SetLeft(mo, Width - 13); Canvas.SetTop(mo, 3); extra.Children.Add(mo);
                        var a = CapsuleStyle.Star(1.6); Canvas.SetLeft(a, 9); Canvas.SetTop(a, 6); extra.Children.Add(a);
                        var b = CapsuleStyle.Star(1.1); Canvas.SetLeft(b, 13); Canvas.SetTop(b, Height - 6); extra.Children.Add(b);
                        break;
                    }
                case "newyear" when wear is "party" or "rain": break; // sapkanin yeri dolu
                case "newyear":
                    {
                        // sol ustte yan yatmis Noel Baba sapkasi
                        var hat = new Canvas { RenderTransform = new RotateTransform(-24) };
                        hat.Children.Add(new Path { Data = G("M0,8 L5,-1 L11,8 Z"), Fill = Br(0xE53950) });
                        var brim = new Rectangle { Width = 13, Height = 3.2, RadiusX = 1.6, RadiusY = 1.6, Fill = Br(0xFFFFFF) }; Canvas.SetLeft(brim, -1); Canvas.SetTop(brim, 7); hat.Children.Add(brim);
                        var pom = new Ellipse { Width = 3.4, Height = 3.4, Fill = Br(0xFFFFFF) }; Canvas.SetLeft(pom, 3.3); Canvas.SetTop(pom, -2.6); hat.Children.Add(pom);
                        hat.RenderTransform = new TransformGroup { Children = { new ScaleTransform(0.85, 0.85), new RotateTransform(-28) } };
                        Canvas.SetLeft(hat, 1.5); Canvas.SetTop(hat, face ? 10.5 : 8); extra.Children.Add(hat); // gozun ustune binmesin
                        break;
                    }
                case "aurora": { var a = CapsuleStyle.Star(2.6, 0xD9C2FF); Canvas.SetLeft(a, Width - 10); Canvas.SetTop(a, 7); extra.Children.Add(a); var b = CapsuleStyle.Star(1.6, 0x9CFFDD); Canvas.SetLeft(b, 10); Canvas.SetTop(b, Height - 7); extra.Children.Add(b); break; }
                case "ocean": { var a = CapsuleStyle.Bubble(6); Canvas.SetLeft(a, Width - 13); Canvas.SetTop(a, 3); extra.Children.Add(a); var b = CapsuleStyle.Bubble(3.6); Canvas.SetLeft(b, Width - 8); Canvas.SetTop(b, 11); extra.Children.Add(b); break; }
                case "sunset": { var a = CapsuleStyle.Sun(10); Canvas.SetLeft(a, Width - 16); Canvas.SetTop(a, 2); extra.Children.Add(a); break; }
                case "autumn": { var a = CapsuleStyle.Leaf(9, 0xF29A45, 10); Canvas.SetLeft(a, Width - 16); Canvas.SetTop(a, 1.5); extra.Children.Add(a); break; }
                case "terminal": { var a = new Rectangle { Width = 3.5, Height = 7, Fill = Br(0x5CFF8A, 200) }; Canvas.SetLeft(a, Width - 10); Canvas.SetTop(a, Height - 11); extra.Children.Add(a); break; }
                case "neon":
                    if (!Perf.Saver) eyesLayer.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 0, Opacity = 0.9, Color = Color.FromRgb(0x5A, 0xB8, 0xFF) };
                    break;
            }
        }

        static Geometry G(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
        static void Place(Canvas c, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
        Path Stroke(string d, double t = 2.1) => new Path { Data = G(d), Stroke = ink, StrokeThickness = t, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };

        /// <summary>Gozun merkezi (0,0) olacak sekilde cizilir.</summary>
        UIElement EyeFor(string m, int side)
        {
            switch (m)
            {
                case "happy": case "giggle": return Stroke("M-4,1.8 Q0,-3.6 4,1.8");
                case "asleep": return Stroke("M-4,-0.6 Q0,3 4,-0.6");
                case "yawn": return Stroke(side < 0 ? "M-4,0.4 L4,-1" : "M-4,-1 L4,0.4", 1.9);
                case "dizzy":
                    {
                        var p = Stroke("M0,0 m0.9,0 a0.9,0.9 0 1 1 -1.8,0 a2,2 0 1 1 4,0.3 a3.2,3.2 0 1 1 -6.2,-0.6", 1.3);
                        var r = new RotateTransform(); p.RenderTransform = r;
                        if (Theme.Motion && !Perf.Saver) { var a = new DoubleAnimation(0, 360 * side, TimeSpan.FromMilliseconds(700)) { RepeatBehavior = new RepeatBehavior(3) }; Timeline.SetDesiredFrameRate(a, 30); r.BeginAnimation(RotateTransform.AngleProperty, a); }
                        return p;
                    }
            }
            double s = m == "surprised" ? 1.25 : m == "focus" ? 0.72 : 1;
            UIElement e;
            switch (style)
            {
                case "cat":
                    {
                        var c = new Canvas();
                        c.Children.Add(new Path { Data = G("M-5,0 C-2.6,-5.2 2.6,-5.2 5,0 C2.6,5.2 -2.6,5.2 -5,0 Z"), Fill = ink });
                        Place(c, new Ellipse { Width = m == "surprised" ? 3.4 : 1.8, Height = 7, Fill = new SolidColorBrush(Dark) }, m == "surprised" ? -1.7 : -0.9, -3.5);
                        e = c; break;
                    }
                case "heart": e = new Path { Data = G("M0,4.6 C-6.2,0.6 -5.4,-4.7 -2.5,-4.7 C-1.1,-4.7 -0.2,-3.7 0,-2.9 C0.2,-3.7 1.1,-4.7 2.5,-4.7 C5.4,-4.7 6.2,0.6 0,4.6 Z"), Fill = ink }; break;
                case "pixel":
                    {
                        var c = new Canvas();
                        for (int i = -1; i <= 1; i++)
                            for (int j = -1; j <= 1; j++)
                                Place(c, new Rectangle { Width = 2.6, Height = 2.6, RadiusX = 0.5, RadiusY = 0.5, Fill = ink, Opacity = i != 0 && j != 0 ? 0.35 : 1 }, i * 3.3 - 1.3, j * 3.3 - 1.3);
                        e = c; break;
                    }
                default: { var c = new Canvas(); Place(c, new Rectangle { Width = 8.5, Height = 10.5, RadiusX = 4.2, RadiusY = 4.2, Fill = ink }, -4.25, -5.25); e = c; break; }
            }
            if (s != 1) e.RenderTransform = new ScaleTransform(s, s);
            return e;
        }

        /// <summary>Agzin merkezi (0,0).</summary>
        UIElement Mouth(string m) => m switch
        {
            "happy" or "giggle" => new Path { Data = G("M-6,-1.6 Q0,6.4 6,-1.6 Z"), Fill = ink },
            "surprised" => new Ellipse { Width = 4.2, Height = 5.2, Stroke = ink, StrokeThickness = 1.6, Margin = new Thickness(-2.1, -2.6, 0, 0) },
            "yawn" => new Ellipse { Width = 5.4, Height = 6.6, Fill = new SolidColorBrush(Dark), Stroke = ink, StrokeThickness = 1.6, Margin = new Thickness(-2.7, -3.3, 0, 0) },
            "hot" or "dizzy" => Stroke("M-6,0.8 Q-4.5,-1 -3,0.8 T0,0.8 T3,0.8 T6,0.8", 1.5),
            "sleepy" or "asleep" or "low" => Stroke("M-2.4,0.8 L2.4,0.8", 1.6),
            "sad" => Stroke("M-4,1.8 Q0,-1.6 4,1.8", 1.8),
            "angry" => Stroke("M-5,2.4 Q0,-1.6 5,2.4", 1.8),
            _ => Stroke("M-5,-1 Q0,3.6 5,-1", 1.8)
        };

        // ---------------- tek, gercekci goz ----------------
        readonly ScaleTransform realLid = new ScaleTransform(1, 1);
        bool realAsleep;
        void BuildRealEye(double w, double h)
        {
            var dark = new SolidColorBrush(Dark);
            var shape = G("M 5,10 C 12,0.5 34,0.5 41,10 C 34,19.5 12,19.5 5,10 Z");
            var ball = new Canvas { Width = w, Height = h, Clip = shape };
            ball.Children.Add(new Path { Data = shape, Fill = new SolidColorBrush(Color.FromRgb(0xF2, 0xF5, 0xF8)) });
            var iris = new Canvas { RenderTransform = look };
            void Dot(double x, double y, double d, Brush b) { var e = new Ellipse { Width = d, Height = d, Fill = b }; Canvas.SetLeft(e, x - d / 2); Canvas.SetTop(e, y - d / 2); iris.Children.Add(e); }
            Dot(23, 10, 13, ink); Dot(23, 10, 6.4, dark); Dot(25.4, 7.6, 2.6, Brushes.White);
            ball.Children.Add(iris);
            ball.RenderTransform = realLid; realLid.CenterY = h / 2;
            Children.Add(ball);
        }
        void TickRealEye(double cx, double cy, double px, double py, bool hot)
        {
            Tint(hot ? Hot : Pick);
            if (IdleSeconds() > 120) { if (!realAsleep) { realAsleep = true; Turn((0, 1)); realLid.ScaleY = 0.12; } return; }
            if (realAsleep) { realAsleep = false; realLid.ScaleY = 1; }
            if (Perf.Saver || !Theme.Motion || !Settings.Current.EyeFollow) { Turn((0, 0)); return; }
            double dx = px - cx, dy = py - cy, d = Math.Sqrt(dx * dx + dy * dy);
            Turn(d < 60 ? (0, 0) : ((int)Math.Round(2 * dx / d), (int)Math.Round(2 * Math.Max(0, dy) / d)));
            if (DateTime.Now < blinkAt) return;
            blinkAt = DateTime.Now.AddSeconds(4 + rnd.NextDouble() * 5);
            var b = new DoubleAnimation(1, 0.1, TimeSpan.FromMilliseconds(80)) { AutoReverse = true, FillBehavior = FillBehavior.Stop };
            Timeline.SetDesiredFrameRate(b, 30);
            realLid.BeginAnimation(ScaleTransform.ScaleYProperty, b);
        }

        /// <summary>Ayarlarda ornek: kapsulun zemini uzerinde.</summary>
        public static FrameworkElement SampleWear(string wear)
        {
            Life.Force = wear; try { return Sample("face"); } finally { Life.Force = null; }
        }
        public static FrameworkElement Sample(string kind, string mood = "normal")
        {
            var (w, h, _) = Size(kind);
            var (bg, ln, lw, fx) = kind == "line" || kind == "eye" ? (Br(0x15181C), (Brush)Theme.OnDark(40), 0.7, null) : Look();
            var back = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(h / 2), Background = bg, BorderBrush = ln, BorderThickness = new Thickness(lw), Effect = fx };
            if (kind != "line") back.Child = new Eyes(kind, mood);
            return back;
        }

        internal static double IdleSeconds()
        {
            var i = new LASTINPUTINFO { cbSize = 8 };
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0 : 0;
        }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    }
}
