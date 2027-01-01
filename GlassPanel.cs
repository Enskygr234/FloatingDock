using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Devices.Radios;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 Denetim ekrani: ust kapsulun devami. Tiklayinca ya da asagi cekince kapsul oldugu yerden buyuyup siyah bir panele donusur.
    /// Bilerek sade: tek renk zemin, acik olan beyaz, kapali olan koyu gri; isilti, cam ve renk gecisi yok.
    /// </summary>
    sealed class GlassPanel : Flyout
    {
        const double W = 324, R = 24;
        static GlassPanel one; static string worn;
        public static bool Shown => one?.IsVisible == true;

        /// <summary>Acikken basarsan kapanir. from: kapsulun ekrandaki yeri (DIP, ust kenar ve boyut); panel oradan buyur.</summary>
        public static void Toggle(Screen s, double centerPx, MediaInfo media, Rect from)
        {
            if (one != null && (one.IsOpen || one.JustClosed)) { one.HideFlyout(); return; }
            var key = CapsuleStyle.Now + "|" + Settings.Current.TopColor; if (one != null && key != worn) { one.Close(); one = null; } // kapsulun stili degisti: yeniden giyin
            if (one == null) { worn = key; one = Make(); }
            one.ShowTop(s, centerPx, media, from);
        }

        /// <summary>Kapsul hangi stildeyse panel de onu giyer (sade kapsulde duz siyah).</summary>
        public static GlassPanel Make()
        {
            var st = CapsuleStyle.Now; style = st;
            if (st == "classic" && Settings.Current.TopColor == "dark") { Main = Brushes.White; Dim = G(0xBD); Paper = Colors.Black; Back = Brushes.Black; Line = G(0x26); }
            else
            {
                var (back, line, _, _) = CapsuleStyle.Look(st, null, true); Back = back; Line = line; Main = CapsuleStyle.InkOf(st); Dim = CapsuleStyle.DimOf(st);
                Paper = back is GradientBrush g ? g.GradientStops[0].Color : back is SolidColorBrush b ? b.Color : Colors.Black; Paper = Color.FromRgb(Paper.R, Paper.G, Paper.B);
            }
            var c = Main is SolidColorBrush m ? m.Color : Colors.White; SolidColorBrush A(byte a) { var x = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); x.Freeze(); return x; }
            Off = A(28); OffHover = A(44); On = A(242); OnHover = A(255); Filled = A(76); var ink = new SolidColorBrush(Paper); ink.Freeze(); Ink = ink; Soft = Theme.Luminance(Paper) > .3 ? A(205) : Dim;
            return new GlassPanel();
        }
        static string style = "classic"; static Color Paper = Colors.Black;
        static Brush Main = Brushes.White, Dim = G(0xBD), Back = Brushes.Black, Line = G(0x26), Off, OffHover, On, OnHover, Ink, Soft, Filled;

        readonly StackPanel body = new StackPanel(); readonly Border shadow; readonly Grid trim = new Grid { IsHitTestVisible = false }; readonly RectangleGeometry shape = new RectangleGeometry(new Rect(0, 0, 0, 0), R, R); bool open;
        readonly TextBlock clock = Txt("", 13.5, true), side = Txt("", 13, false, 0xA5), song = Txt("", 13, false, 0xA5), mPlay = Glyph("\uE768", 15);
        readonly Border songHit; readonly UniformGrid keys = new UniformGrid { Rows = 1, Height = 40, Margin = new Thickness(0, 0, 0, 7), Visibility = Visibility.Collapsed };
        readonly Tile wifi, bt, dnd, focus;
        readonly Bar vol = new Bar(Dil.T("Ses")), bri = new Bar(Dil.T("Parlaklık"));
        readonly UniformGrid power = new UniformGrid { Rows = 1, Height = 36, Margin = new Thickness(-3, 4, -3, 4), Visibility = Visibility.Collapsed }; string sure; DateTime sureAt;
        readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }, briWait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        Radio wifiRadio, btRadio; bool radios, busy;

        static SolidColorBrush G(byte v) { var b = new SolidColorBrush(Color.FromRgb(v, v, v)); b.Freeze(); return b; }
        static TextBlock Txt(string t, double size, bool bold, byte v = 255) => new TextBlock { Text = t, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = v > 200 ? Main : Dim, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        static TextBlock Glyph(string g, double size) => new TextBlock { Text = g, FontFamily = Theme.Icons, FontSize = size, Foreground = Main, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        /// <summary>Basinca hafif kuculen, klavyeyle de gezilen dugme.</summary>
        static ClickBorder Btn(UIElement child, Action click, string name, double r, Brush normal, Brush hover)
        {
            var b = new ClickBorder(click) { CornerRadius = new CornerRadius(r), Background = normal, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.5), Child = child, Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = null };
            var st = new ScaleTransform(1, 1); b.RenderTransform = st; b.RenderTransformOrigin = new Point(.5, .5);
            void To(double k) { var a = new DoubleAnimation(k, Theme.D(Theme.Fast)) { EasingFunction = Theme.EaseOut }; st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
            if (hover != null) { b.MouseEnter += (s, e) => b.Background = hover; b.MouseLeave += (s, e) => b.Background = normal; }
            b.MouseLeave += (s, e) => To(1); b.MouseLeftButtonDown += (s, e) => { To(.96); e.Handled = true; }; b.MouseLeftButtonUp += (s, e) => { To(1); e.Handled = true; click(); };
            b.KeyDown += (s, e) => { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; click(); } };
            b.GotKeyboardFocus += (s, e) => { if (Keyboard.PrimaryDevice.IsKeyDown(Key.Tab)) b.BorderBrush = Soft; }; b.LostKeyboardFocus += (s, e) => b.BorderBrush = Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetName(b, name); return b;
        }

        /// <summary>Kare dugme: ustte simge, altta ad. Acikken beyaz. Sag ustteki uc nokta listeyi acar.</summary>
        sealed class Tile
        {
            public readonly Grid Root = new Grid { Margin = new Thickness(3.5, 0, 3.5, 0) };
            readonly Border face; readonly TextBlock icon, sub, dots; readonly string name; bool on, over;
            public Tile(string glyph, string name, Action click, Action more, string moreName)
            {
                this.name = name; icon = Glyph(glyph, 19); sub = Txt("", 11.5, false); sub.HorizontalAlignment = HorizontalAlignment.Center; sub.Margin = new Thickness(4, 6, 4, 0);
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(icon); sp.Children.Add(sub);
                face = Btn(sp, click, name, 13, Off, null); face.Height = 68; Root.Children.Add(face);
                Root.MouseEnter += (s, e) => { over = true; Paint(); }; Root.MouseLeave += (s, e) => { over = false; Paint(); };
                if (more != null)
                {
                    dots = Glyph("\uE712", 11); var go = Btn(dots, more, moreName, 9, Brushes.Transparent, null); go.Width = 26; go.Height = 22; go.HorizontalAlignment = HorizontalAlignment.Right; go.VerticalAlignment = VerticalAlignment.Top; go.ToolTip = moreName; Root.Children.Add(go);
                }
                Set(false, name);
            }
            public void Set(bool on, string text)
            {
                this.on = on; sub.Text = text; face.ToolTip = text == name ? null : name + ": " + text; Paint();
                System.Windows.Automation.AutomationProperties.SetName(face, name + (on ? Dil.T(", açık") : Dil.T(", kapalı")));
            }
            void Paint() { face.Background = on ? over ? OnHover : On : over ? OffHover : Off; icon.Foreground = sub.Foreground = on ? Ink : Soft; if (dots != null) dots.Foreground = on ? Ink : Soft; }
        }

        /// <summary>Kaydirici: tutup surukle, tekerlek ya da ok tuslari.</summary>
        sealed class Bar : Grid
        {
            readonly Border fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Background = Filled }; readonly TextBlock icon = Glyph("", 16), num = Txt("", 13, true); double v; bool drag;
            public event Action<double> Moved; public bool Dragging => drag;
            public Bar(string name)
            {
                Height = 38; Margin = new Thickness(0, 0, 0, 7); Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null; Background = Off; ToolTip = name;
                Children.Add(fill); icon.HorizontalAlignment = HorizontalAlignment.Left; icon.Margin = new Thickness(13, 0, 0, 0); num.HorizontalAlignment = HorizontalAlignment.Right; num.Margin = new Thickness(0, 0, 13, 0); Children.Add(icon); Children.Add(num);
                SizeChanged += (s, e) => { Clip = new RectangleGeometry(new Rect(e.NewSize), 12, 12); Draw(); };
                MouseEnter += (s, e) => Background = OffHover; MouseLeave += (s, e) => Background = Off;
                MouseLeftButtonDown += (s, e) => { drag = true; CaptureMouse(); From(e); e.Handled = true; }; MouseMove += (s, e) => { if (drag) From(e); };
                MouseLeftButtonUp += (s, e) => { drag = false; ReleaseMouseCapture(); e.Handled = true; }; LostMouseCapture += (s, e) => drag = false;
                MouseWheel += (s, e) => { Step(e.Delta > 0 ? .03 : -.03); e.Handled = true; };
                KeyDown += (s, e) => { if (e.Key is Key.Right or Key.Up) { Step(.05); e.Handled = true; } else if (e.Key is Key.Left or Key.Down) { Step(-.05); e.Handled = true; } };
                System.Windows.Automation.AutomationProperties.SetName(this, name);
            }
            void From(MouseEventArgs e) { Value = e.GetPosition(this).X / Math.Max(1, ActualWidth); Moved?.Invoke(v); }
            void Step(double d) { Value = v + d; Moved?.Invoke(v); }
            public double Value { get => v; set { v = Math.Clamp(value, 0, 1); Draw(); } }
            public string Icon { set => icon.Text = value; }
            void Draw() { fill.Width = Math.Max(0, ActualWidth * v); num.Text = ((int)Math.Round(v * 100)).ToString(); }
        }

        public GlassPanel() : base("FloatingDockGlassPanel")
        {
            Width = W + 2 * Theme.ShadowPad;
            // ust satir: kapsulun kendisi gibi durur
            var head = new Grid { Height = 42, Margin = new Thickness(4, 0, 4, 0) }; head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) }); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            clock.Margin = new Thickness(5, 0, 0, 0); head.Children.Add(clock); side.HorizontalAlignment = HorizontalAlignment.Right; side.Margin = new Thickness(0, 0, 5, 0); Grid.SetColumn(side, 2); head.Children.Add(side);
            song.HorizontalAlignment = HorizontalAlignment.Center; songHit = Btn(song, () => keys.Visibility = keys.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible, Dil.T("Müzik düğmeleri"), 10, Brushes.Transparent, Off); songHit.Height = 30; songHit.Padding = new Thickness(10, 0, 10, 0); songHit.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetColumn(songHit, 1); head.Children.Add(songHit); body.Children.Add(head);
            foreach (var (g, n, act) in new (TextBlock, string, Action)[] { (Glyph("\uE892", 14), Dil.T("Önceki"), () => Hub.Media.Prev()), (mPlay, Dil.T("Oynat / duraklat"), () => Hub.Media.PlayPause()), (Glyph("\uE893", 14), Dil.T("Sonraki"), () => Hub.Media.Next()) })
                keys.Children.Add(Btn(g, act, n, 12, Brushes.Transparent, Off));
            body.Children.Add(keys);

            var tiles = new UniformGrid { Rows = 1, Margin = new Thickness(-5, 2, -5, 8) };
            wifi = new Tile("\uE701", "Wi-Fi", () => _ = Flip(true), () => Away(() => Hub.OpenQuick?.Invoke(false)), Dil.T("Wi-Fi ağları"));
            bt = new Tile("\uE702", "Bluetooth", () => _ = Flip(false), () => Away(() => Hub.OpenQuick?.Invoke(true)), Dil.T("Bluetooth cihazları"));
            dnd = new Tile("\uE708", Dil.T("Rahatsız etme"), () => { Settings.Current.DoNotDisturb = !Settings.Current.DoNotDisturb; Settings.Current.Save(); Quick(); }, null, null);
            focus = new Tile("\uE916", Dil.T("Odak"), () =>
            {
                if (Pomodoro.On) IslandTimer.Stop(); else if (IslandTimer.Active) { Hub.Toast(Dil.T("Çalışan bir zamanlayıcı var"), Dil.T("Önce onu bitir, sonra odak modunu başlat"), null, "\uE916"); return; } else Pomodoro.Start();
                Quick();
            }, null, null);
            foreach (var t in new[] { wifi, bt, dnd, focus }) tiles.Children.Add(t.Root); body.Children.Add(tiles);
            bri.Icon = "\uE706"; bri.Visibility = Visibility.Collapsed; body.Children.Add(vol); body.Children.Add(bri);
            vol.Moved += v => { if (!Program.Demo) { Audio.Volume = (float)v; if (v > 0 && Audio.Muted) Audio.Muted = false; } VolIcon(v, false); };
            bri.Moved += v => { briWait.Stop(); briWait.Start(); }; briWait.Tick += (s, e) => { briWait.Stop(); int v = (int)Math.Round(bri.Value * 100); if (!Program.Demo) Task.Run(() => Brightness.Set(v)); };

            var foot = new DockPanel { Margin = new Thickness(-5, 0, -5, 0), LastChildFill = false };
            foreach (var (g, n, act) in new (string, string, Action)[]
            {
                ("\uE8C6", Dil.T("Ekran alıntısı"), () => Away(() => Go("ms-screenclip:"))), ("\uE714", Dil.T("Ekran kaydı"), () => Away(Recorder.Toggle)), ("\uE70B", Dil.T("Hızlı not"), () => Away(() => DockManager.Main?.BarOpen("notes", null, true))),
                ("\uE72E", Dil.T("Kilitle"), () => Away(SecurityLock.LockOrSetup)), ("\uE8EA", Dil.T("Telefon"), () => Away(() => Hub.OpenPhonePanel?.Invoke())),
                ("\uE7E8", Dil.T("Güç"), () => { sure = null; power.Visibility = power.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; Power(); }),
            })
            {
                var i = Glyph(g, 17); i.Foreground = Soft; var b = Btn(i, act, n, 11, Brushes.Transparent, Off); b.Width = 44; b.Height = 38; b.ToolTip = n; if (n == Dil.T("Güç")) DockPanel.SetDock(b, Dock.Right); foot.Children.Add(b);
            }
            body.Children.Add(power); body.Children.Add(foot);

            var card = new Grid { Margin = new Thickness(Theme.ShadowPad) };
            shadow = new Border { CornerRadius = new CornerRadius(R), Background = new SolidColorBrush(Paper), Effect = Perf.Saver ? null : Theme.ClayShadow(26, 8) }; card.Children.Add(shadow);
            var face = new Grid { Background = Back, Clip = shape, Children = { new Border { Padding = new Thickness(14, 0, 14, 9), Child = body }, new Border { CornerRadius = new CornerRadius(R), BorderBrush = Line, BorderThickness = new Thickness(1), IsHitTestVisible = false } } };
            face.SizeChanged += (s, e) => { var to = new Rect(e.NewSize); if (!open || !Theme.Motion) { shape.BeginAnimation(RectangleGeometry.RectProperty, null); shape.Rect = to; } else shape.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(to, Theme.D(Theme.Normal)) { EasingFunction = Theme.EaseOut }); };
            card.Children.Add(face); if (DockLook.Trim(style, Theme.Luminance(Paper) < .3, 1.05) is { } tr) trim.Children.Add(tr); card.Children.Add(trim); System.Windows.Documents.TextElement.SetFontFamily(this, Theme.Ui); Content = card;
            Action<MediaInfo> heard = m => Dispatcher.BeginInvoke(new Action(() => Media(m))); Hub.MediaChanged += heard; Closed += (s, e) => { poll.Stop(); Hub.MediaChanged -= heard; };
            poll.Tick += (s, e) => { Quick(); _ = Slow(); };
        }

        void Away(Action a) { HideFlyout(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; t.Tick += (s, e) => { t.Stop(); try { a(); } catch (Exception ex) { Program.Log(ex); } }; t.Start(); }
        static void Go(string uri) { try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } }

        public void ShowTop(Screen s, double centerPx, MediaInfo m, Rect from)
        {
            open = false; Media(m); power.Visibility = Visibility.Collapsed; Quick();
            double k = s.Scale, w = W * k, gap = 10 * k, left = Math.Clamp(centerPx - w / 2, s.Bounds.left + gap, Math.Max(s.Bounds.left + gap, s.Bounds.right - w - gap));
            ShowBelow(s, left + w / 2, s.Bounds.top + (from.Y - 10) * k); // Flyout kendi 10'luk boslugunu ekler: ust kenar kapsulunkiyle ayni
            UpdateLayout(); open = true;
            if (Theme.Motion)
            {
                // kapsul oldugu yerden buyur
                var full = new Rect(0, 0, W, Math.Max(1, ActualHeight - 2 * Theme.ShadowPad)); double fw = Math.Min(from.Width, W), fx = Math.Clamp((centerPx - left) / k - fw / 2, 0, W - fw);
                BeginAnimation(OpacityProperty, null); Opacity = 1; var d = Theme.D(TimeSpan.FromMilliseconds(340)); var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                shape.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(new Rect(fx, 0, fw, Math.Min(from.Height, full.Height)), full, d) { EasingFunction = ease });
                foreach (var pr in new[] { RectangleGeometry.RadiusXProperty, RectangleGeometry.RadiusYProperty }) shape.BeginAnimation(pr, new DoubleAnimation(Math.Min(R, from.Height / 2), R, d) { EasingFunction = ease });
                foreach (var late in new UIElement[] { shadow, trim }) { late.Opacity = 0; late.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Theme.D(TimeSpan.FromMilliseconds(140))) { BeginTime = TimeSpan.FromMilliseconds(260) }); } Stagger(body.Children, 28, 40);
            }
            poll.Start(); _ = Slow(true);
        }
        protected override void OnClosing() { poll.Stop(); open = false; }

        void VolIcon(double v, bool mute) => vol.Icon = mute || v < .005 ? "\uE74F" : v < .34 ? "\uE993" : v < .67 ? "\uE994" : "\uE995";
        void Quick()
        {
            var n = DateTime.Now; clock.Text = n.ToString("HH:mm"); side.Text = Battery.HasBattery ? (Battery.Charging ? "⚡" : "") + Dil.Pct(Battery.Percent) : n.ToString("d MMM", Dil.Culture);
            dnd.Set(Settings.Current.DoNotDisturb, Dil.T("Sessiz")); focus.Set(Pomodoro.On, Pomodoro.On ? Pomodoro.Label : Dil.T("Odak"));
            if (!vol.Dragging) { if (Program.Demo) { if (vol.Value == 0) vol.Value = .62; VolIcon(vol.Value, false); } else if (Audio.TryRead(out var v, out var mu)) { vol.Value = v; VolIcon(v, mu); } }
            if (sure != null && (n - sureAt).TotalSeconds > 4) { sure = null; Power(); }
        }

        /// <summary>Wi-Fi, Bluetooth ve parlaklik: arka planda okunur, panel beklemez.</summary>
        async Task Slow(bool first = false)
        {
            if (busy) return; busy = true;
            try
            {
                if (first && !bri.Dragging) { int v = Program.Demo ? 74 : await Task.Run(Brightness.Get); bri.Visibility = v >= 0 ? Visibility.Visible : Visibility.Collapsed; if (v >= 0) bri.Value = v / 100.0; }
                if (!radios && !Program.Demo) { if (await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed) { var l = await Radio.GetRadiosAsync(); wifiRadio = l.FirstOrDefault(r => r.Kind == RadioKind.WiFi); btRadio = l.FirstOrDefault(r => r.Kind == RadioKind.Bluetooth); } radios = true; }
                bool wOn = Program.Demo || wifiRadio?.State == RadioState.On, bOn = Program.Demo || btRadio?.State == RadioState.On;
                string net = null; if (wOn) { var l = await Task.Run(Wlan.List); net = l.FirstOrDefault(q => q.Connected)?.Ssid; }
                wifi.Set(wOn, !Program.Demo && wifiRadio == null ? Dil.T("Yok") : !wOn ? "Wi-Fi" : net ?? "Wi-Fi");
                string dev = null; if (bOn) { try { dev = (await Bt.PairedAsync()).Where(q => q.Connected).OrderByDescending(q => q.Audio).FirstOrDefault()?.Name; } catch (Exception ex) { Program.Log(ex); } }
                bt.Set(bOn, !Program.Demo && btRadio == null ? Dil.T("Yok") : dev ?? "Bluetooth");
            }
            catch (Exception ex) { Program.Log(ex); }
            finally { busy = false; }
        }

        async Task Flip(bool isWifi)
        {
            if (Program.Demo) return;
            var r = isWifi ? wifiRadio : btRadio; bool ok = false, on = r?.State != RadioState.On;
            (isWifi ? wifi : bt).Set(on, on ? Dil.T("Açılıyor…") : Dil.T("Kapanıyor…"));
            try { ok = r != null && await r.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed; } catch (Exception ex) { Program.Log(ex); }
            if (!ok) { Away(() => Go(isWifi ? "ms-settings:network-wifi" : "ms-settings:bluetooth")); return; } // izin yoksa Windows ayarlari
            await Task.Delay(900); await Slow();
        }

        void Media(MediaInfo m)
        {
            songHit.Visibility = m == null ? Visibility.Hidden : Visibility.Visible; if (m == null) { keys.Visibility = Visibility.Collapsed; return; }
            song.Text = m.Title; mPlay.Text = m.Playing ? "\uE769" : "\uE768";
        }

        /// <summary>Kapatma dugmeleri iki dokunusla calisir: yanlislikla basinca bilgisayar kapanmasin.</summary>
        void Power()
        {
            power.Children.Clear();
            foreach (var (key, name) in new[] { ("sleep", Dil.T("Uyku")), ("restart", Dil.T("Yeniden başlat")), ("off", Dil.T("Kapat", "Shut down")) })
            {
                var k = key; bool ask = sure == k; var t = Txt(ask ? Dil.T("Emin misin?") : name, 12, ask); t.HorizontalAlignment = HorizontalAlignment.Center; if (ask) t.Foreground = Ink;
                var b = Btn(t, () =>
                {
                    if (sure != k) { sure = k; sureAt = DateTime.Now; Power(); return; }
                    sure = null; if (Program.Demo) { Power(); return; }
                    Away(() => { if (k == "sleep") SetSuspendState(false, false, false); else Process.Start(new ProcessStartInfo("shutdown.exe", k == "off" ? "/s /t 0" : "/r /t 0") { UseShellExecute = false, CreateNoWindow = true }); });
                }, ask ? Dil.F("{0}, emin misin", name) : name, 11, ask ? On : Off, ask ? OnHover : OffHover); b.Margin = new Thickness(3, 0, 3, 0); power.Children.Add(b);
            }
        }
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
    }
}
