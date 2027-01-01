using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 canli takip: suren isler (kayit, sayac, telefona dosya, muzik, indirme) kapsulde canli durur. Kapsul birini gosterirken
    /// digerleri yaninda kucuk yuvarlak olur; yuvarlaga basinca kapsul onu gosterir.
    /// </summary>
    partial class IslandWindow
    {
        const double Dot = 32, DotGap = 7;
        sealed class Bubble { public ClickBorder Root; public Path Ring; public TranslateTransform At = new TranslateTransform(); public double Shown = -1, K = 1; }
        readonly Dictionary<string, Bubble> dots = new Dictionary<string, Bubble>(); readonly Grid dotLayer = new Grid();
        string focusKind; DateTime focusUntil; TextBlock dlName, dlSub;

        static readonly (string kind, string glyph, string name, uint color)[] LiveInfo =
        {
            ("rec", "\uE7C8", Dil.T("Ekran kaydı"), 0xFF4D4D), ("transfer", "\uE8EA", Dil.T("Telefon dosyası"), 0x5EB4FF), ("timer", "\uE916", Dil.T("Sayaç"), 0xFFB04D), ("dl", "\uE896", Dil.T("İndirme"), 0x5ED68C), ("media", "\uE8D6", Dil.T("Müzik"), 0xC79BFF),
        };
        static string KindOf(string s) => s switch { "rec" => "rec", "timer" or "timerx" or "timermini" => "timer", "transfer" => "transfer", "compact" or "expanded" => "media", "dl" => "dl", _ => null };

        bool Going(string kind) => kind switch
        {
            "rec" => Recorder.On, "timer" => IslandTimer.Active, "transfer" => Settings.Current.TopSmart && PhoneSync.Transfer != null,
            "media" => !Settings.Current.DockMedia && cur?.Playing == true, "dl" => Downloads.Now != null && !Settings.Current.CalmMode, _ => false,
        };

        /// <summary>Yuvarlagina basilan is; suresi dolunca ya da is bitince null.</summary>
        string FocusState()
        {
            if (focusKind == null) return null;
            if (hovering && focusUntil < DateTime.Now.AddSeconds(2)) focusUntil = DateTime.Now.AddSeconds(2);
            if (DateTime.Now > focusUntil || !Going(focusKind)) { focusKind = null; return null; }
            return focusKind switch { "timer" => hovering && !dragging ? "timerx" : "timer", "media" => hovering && !dragging ? "expanded" : "compact", var k => k };
        }

        FrameworkElement BuildDownload()
        {
            var g = new Grid { Width = 340, Height = 58, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Cursor = System.Windows.Input.Cursors.Hand, Background = Brushes.Transparent, ToolTip = Dil.T("İndirilenler klasörünü aç") };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 20, 0) };
            sp.Children.Add(new TextBlock { Text = "\uE896", FontFamily = IconFont, FontSize = 20, Foreground = Tint(0x5ED68C), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dlName = Text(13.5, Brushes.White); dlName.FontWeight = Theme.Bold; dlName.MaxWidth = 260; tx.Children.Add(dlName);
            dlSub = Text(11.5, Dim); System.Windows.Documents.Typography.SetNumeralAlignment(dlSub, FontNumeralAlignment.Tabular); tx.Children.Add(dlSub); sp.Children.Add(tx); g.Children.Add(sp);
            g.MouseLeftButtonUp += (s, e) => { e.Handled = true; try { Process.Start(new ProcessStartInfo(Downloads.Folder) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } };
            return g;
        }

        static SolidColorBrush Tint(uint c) { var b = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }

        void BuildDots()
        {
            foreach (var (kind, glyph, name, color) in LiveInfo)
            {
                var b = new Bubble(); string k = kind;
                b.Ring = new Path { Stroke = Tint(color), StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
                var face = new Grid { Children = { b.Ring, new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = 12.5, Foreground = kind == "rec" ? Tint(color) : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } } };
                b.Root = new ClickBorder(() => Focus(k)) { Width = Dot, Height = Dot, CornerRadius = new CornerRadius(Dot / 2), Child = face, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, Cursor = System.Windows.Input.Cursors.Hand, BorderThickness = new Thickness(1), BorderBrush = Theme.OnDark(26), RenderTransformOrigin = new Point(.5, .5) };
                b.Root.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), b.At } };
                b.Root.MouseLeftButtonUp += (s, e) => { e.Handled = true; Focus(k); };
                System.Windows.Automation.AutomationProperties.SetName(b.Root, Dil.F("Canlı: {0}", name)); dots[kind] = b; dotLayer.Children.Add(b.Root);
            }
            pill.SizeChanged += (s, e) => PlaceDots();
        }

        void Focus(string kind) { focusKind = kind; focusUntil = DateTime.Now.AddSeconds(6); UpdateDownload(); ApplyState(); UpdateLive(); }

        void UpdateDownload()
        {
            if (Downloads.Now is not { } d) return;
            dlName.Text = d.count > 1 ? Dil.F("{0} dosya iniyor", d.count) : d.name.Length > 0 ? d.name : Dil.T("Dosya iniyor");
            dlSub.Text = Dil.F("{0} indi{1}", Downloads.SizeText(d.size), d.speed > 20000 ? Dil.F(" · saniyede {0}", d.speed >= 1 << 20 ? (d.speed / (1 << 20)).ToString("0.0", Dil.Culture) + " MB" : Math.Round(d.speed / 1024) + " KB") : "");
        }

        /// <summary>Hangi yuvarlaklar gorunsun, halkalari ne kadar dolsun. Tick'ten.</summary>
        void UpdateLive()
        {
            if (state == "dl") UpdateDownload();
            bool room = Settings.Current.LiveTrack && !dragging && state is "status" or "statusx" or "line" or "compact" or "rec" or "timer" or "timerx" or "timermini" or "transfer" or "dl" && Settings.Current.LiveTrack;
            var main = KindOf(state); int n = 0;
            foreach (var (kind, _, name, _) in LiveInfo)
            {
                var b = dots[kind]; bool on = room && n < 3 && kind != main && Going(kind) && !(kind == "media" && main == null); if (on) n++;
                if (on)
                {
                    double p = kind == "timer" && IslandTimer.Mode == IslandTimer.Kind.Countdown ? 1 - IslandTimer.Progress : kind == "transfer" ? Math.Clamp(PhoneSync.Transfer?.progress ?? 0, 0, 1) : 1;
                    if (Math.Abs(p - b.Shown) > .012) { b.Shown = p; b.Ring.Data = Arc(p); }
                    b.Root.ToolTip = kind switch { "rec" => name + " · " + Recorder.Time(Recorder.Elapsed), "timer" => IslandTimer.Label + " · " + IslandFormat(IslandTimer.Value), "transfer" => name + " · " + Dil.Pct((int)Math.Round(100 * p)), "dl" => name + (Downloads.Now is { } d ? " · " + Downloads.SizeText(d.size) : ""), _ => cur?.Title ?? name };
                    var f = Fill(); if (b.Root.Background is not SolidColorBrush sb || sb.Color != f) b.Root.Background = new SolidColorBrush(f);
                }
                if (on == (b.Root.Visibility == Visibility.Visible)) continue;
                b.Root.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (on && Theme.Motion)
                {
                    var st = (ScaleTransform)((TransformGroup)b.Root.RenderTransform).Children[0]; b.K = DotScale; var a = new DoubleAnimation(.3, b.K, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { Amplitude = .4, EasingMode = EasingMode.EaseOut } };
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
            }
            PlaceDots();
        }
        double DotScale => state is "line" or "timermini" ? .8 : 1;

        /// <summary>Kapsulun sagina dizilir; ekranin sagina sigmazsa soluna.</summary>
        void PlaceDots()
        {
            var on = LiveInfo.Select(l => dots[l.kind]).Where(b => b.Root.Visibility == Visibility.Visible).ToList(); if (on.Count == 0) return;
            double half = pill.ActualWidth / 2, k = DotScale, step = Dot * k + DotGap, need = half + DotGap + on.Count * step, mid = Left + WinW / 2 + pillShift.X; bool left = mid + need > SystemParameters.PrimaryScreenWidth - 4 || pillShift.X + need > WinW / 2;
            double h = pillTargetH, top = pillTop + (h <= 60 ? (h - Dot) / 2 : 1);
            for (int i = 0; i < on.Count; i++)
            {
                double x = pillShift.X + (left ? -1 : 1) * (half + DotGap + Dot * k / 2 + i * step); on[i].At.X = x; on[i].At.Y = Math.Max(0, top);
                if (Math.Abs(on[i].K - k) < .01 && Theme.Motion) continue;
                var st = (ScaleTransform)((TransformGroup)on[i].Root.RenderTransform).Children[0]; st.BeginAnimation(ScaleTransform.ScaleXProperty, null); st.BeginAnimation(ScaleTransform.ScaleYProperty, null); st.ScaleX = st.ScaleY = on[i].K = k;
            }
        }

        static Geometry Arc(double p)
        {
            const double c = Dot / 2 - 1, r = c - 2.2; p = Math.Clamp(p, 0, 1); if (p > .995) { var e = new EllipseGeometry(new Point(c, c), r, r); e.Freeze(); return e; }
            double a = p * 2 * Math.PI; var g = new StreamGeometry(); using (var d = g.Open()) { d.BeginFigure(new Point(c, c - r), false, false); d.ArcTo(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, p > .5, SweepDirection.Clockwise, true, true); }
            g.Freeze(); return g;
        }
    }
}
