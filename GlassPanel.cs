using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Devices.Radios;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 Denetim ekrani: ust kapsule tiklayinca ya da asagi cekince yukaridan inen buzlu cam panel.
    /// Cam gercek: acilmadan once arkadaki goruntu bir kez alinip bulaniklastirilir (surekli bulaniklik bilgisayari yorar). Goruntu diske yazilmaz.
    /// </summary>
    sealed class GlassPanel : Flyout
    {
        const double W = 408, R = 36;
        static GlassPanel one;
        public static bool Shown => one?.IsVisible == true;

        /// <summary>Acikken basarsan kapanir.</summary>
        public static void Toggle(Screen s, double centerPx, MediaInfo media)
        {
            one ??= new GlassPanel();
            if (one.IsOpen || one.JustClosed) { one.HideFlyout(); return; }
            one.ShowTop(s, centerPx, media);
        }

        readonly Image back = new Image { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        readonly Border dim = new Border { IsHitTestVisible = false };
        readonly StackPanel body = new StackPanel();
        readonly TranslateTransform drop = new TranslateTransform();
        readonly TextBlock clock = White("", 21, true), date = White("", 12, false, 200), batText = White("", 12.5, true), batIcon = Glyph("", 15);
        readonly Tile wifi, bt, dnd, focus;
        readonly PillSlider vol = new PillSlider("Ses"), bri = new PillSlider("Parlaklık");
        readonly Border media; readonly Border art = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(13) };
        readonly TextBlock mTitle = White("", 13.5, true), mArtist = White("", 11.5, false, 200), mPlay = Glyph("\uE768", 15);
        readonly Border power; readonly StackPanel powerRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; string sure; DateTime sureAt;
        readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }, briWait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        Radio wifiRadio, btRadio; bool radios, busy;

        static SolidColorBrush A(byte a, byte v = 255) { var b = new SolidColorBrush(Color.FromArgb(a, v, v, v)); b.Freeze(); return b; }
        static TextBlock White(string t, double size, bool bold, byte a = 255) => new TextBlock { Text = t, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = A(a), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        static TextBlock Glyph(string g, double size) => new TextBlock { Text = g, FontFamily = Theme.Icons, FontSize = size, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        static LinearGradientBrush Grad(double angle, params (byte a, double at)[] s) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle == 90 ? new Point(0, 1) : new Point(1, 1) }; foreach (var (a, at) in s) g.GradientStops.Add(new GradientStop(Color.FromArgb(a, 255, 255, 255), at)); g.Freeze(); return g; }
        /// <summary>Camin isik alan kenari: sol ust parlak, ortasi soluk, sag alt yine hafif parlak.</summary>
        static readonly Brush Edge = Grad(45, (150, 0), (38, .42), (30, .6), (96, 1)), Fill = Grad(90, (46, 0), (26, 1)), FillHover = Grad(90, (72, 0), (46, 1));

        static Border Glassy(UIElement child, double r, Action click, string name)
        {
            Border b = click == null ? new Border() : new ClickBorder(click); b.CornerRadius = new CornerRadius(r); b.Background = Fill; b.BorderBrush = Edge; b.BorderThickness = new Thickness(1.2); b.Child = child;
            if (click != null) Press(b, click, name); return b;
        }
        static void Press(Border b, Action click, string name)
        {
            var st = new ScaleTransform(1, 1); b.RenderTransform = st; b.RenderTransformOrigin = new Point(.5, .5); b.Cursor = Cursors.Hand; b.Focusable = true; b.FocusVisualStyle = null;
            void To(double k) { var a = new DoubleAnimation(k, Theme.D(Theme.Fast)) { EasingFunction = Theme.EaseOut }; st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
            b.MouseEnter += (s, e) => { if (b.Background == Fill) b.Background = FillHover; }; b.MouseLeave += (s, e) => { if (b.Background == FillHover) b.Background = Fill; To(1); };
            b.MouseLeftButtonDown += (s, e) => { To(.95); e.Handled = true; }; b.MouseLeftButtonUp += (s, e) => { To(1); e.Handled = true; click(); };
            b.KeyDown += (s, e) => { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; click(); } };
            Brush keep = null; b.GotKeyboardFocus += (s, e) => { if (!InputManager.Current.IsInMenuMode && Keyboard.PrimaryDevice.IsKeyDown(Key.Tab)) { keep = b.BorderBrush; b.BorderBrush = Brushes.White; } }; b.LostKeyboardFocus += (s, e) => { if (keep != null) { b.BorderBrush = keep; keep = null; } };
            System.Windows.Automation.AutomationProperties.SetName(b, name);
        }

        /// <summary>Buyuk dugme: solda yuvarlak simge, ortada ad ve durum, sagda ayrintiya giden ok.</summary>
        sealed class Tile
        {
            public readonly Grid Root = new Grid { Margin = new Thickness(5) };
            readonly Border face, disc; readonly TextBlock icon, sub; readonly string name; readonly Color tint;
            public Tile(string glyph, string name, Color tint, Action click, Action more, string moreName)
            {
                this.name = name; this.tint = tint; icon = Glyph(glyph, 17); disc = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Child = icon, Margin = new Thickness(9, 0, 10, 0) };
                var t = White(name, 13.5, true); sub = White("", 11.5, false, 205); var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, more == null ? 12 : 38, 1) }; sp.Children.Add(t); sp.Children.Add(sub);
                var g = new DockPanel(); g.Children.Add(disc); g.Children.Add(sp); face = Glassy(g, 31, click, name); face.Height = 62; Root.Children.Add(face);
                if (more != null)
                {
                    var go = new ClickBorder(more) { Width = 36, Height = 44, CornerRadius = new CornerRadius(18), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0), Child = Glyph("\uE76C", 11) };
                    Press(go, more, moreName); go.MouseEnter += (s, e) => go.Background = A(40); go.MouseLeave += (s, e) => go.Background = Brushes.Transparent; Root.Children.Add(go);
                }
                Set(false, "");
            }
            public void Set(bool on, string text)
            {
                sub.Text = text; var c = new SolidColorBrush(on ? tint : Color.FromArgb(52, 255, 255, 255)); c.Freeze(); disc.Background = c;
                System.Windows.Automation.AutomationProperties.SetName(face, name + (on ? ", açık" : ", kapalı"));
            }
        }

        /// <summary>Kalin hap kaydirici: tutup surukle, tekerlek ya da ok tuslari.</summary>
        sealed class PillSlider : Grid
        {
            readonly Border fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Background = Grad(90, (242, 0), (214, 1)) }; readonly TextBlock icon = Glyph("", 17), pct = White("", 12.5, true); double v; bool drag;
            public event Action<double> Moved; public bool Dragging => drag;
            public PillSlider(string name)
            {
                Height = 46; Margin = new Thickness(5); Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null; Background = Brushes.Transparent;
                Children.Add(new Border { CornerRadius = new CornerRadius(23), Background = Fill, BorderBrush = Edge, BorderThickness = new Thickness(1.2) });
                Children.Add(fill); icon.HorizontalAlignment = HorizontalAlignment.Left; icon.Margin = new Thickness(17, 0, 0, 0); pct.HorizontalAlignment = HorizontalAlignment.Right; pct.Margin = new Thickness(0, 0, 17, 0); Children.Add(icon); Children.Add(pct);
                SizeChanged += (s, e) => { Clip = new RectangleGeometry(new Rect(e.NewSize), 23, 23); Draw(); };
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
            void Draw()
            {
                fill.Width = Math.Max(0, ActualWidth * v); pct.Text = "%" + (int)Math.Round(v * 100);
                icon.Foreground = fill.Width > 34 ? A(255, 34) : Brushes.White; pct.Foreground = v > .93 ? A(255, 34) : Brushes.White; // acik dolgunun ustunde koyu
            }
        }

        public GlassPanel() : base("FloatingDockGlassPanel")
        {
            Width = W + 2 * Theme.ShadowPad;
            var head = new Grid { Margin = new Thickness(12, 2, 8, 10) };
            var left = new StackPanel { Orientation = Orientation.Horizontal }; date.Margin = new Thickness(10, 5, 0, 0); left.Children.Add(clock); left.Children.Add(date); head.Children.Add(left);
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; batIcon.Margin = new Thickness(0, 0, 6, 0); batText.Margin = new Thickness(0, 0, 8, 0); right.Children.Add(batIcon); right.Children.Add(batText);
            Action set = () => Away(() => PersonalizationCenter.Open("dock")); var gear = new ClickBorder(set) { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Brushes.Transparent, BorderThickness = new Thickness(1.2), BorderBrush = Brushes.Transparent, Child = Glyph("\uE713", 15) }; Press(gear, set, "FloatingDock ayarları"); right.Children.Add(gear); head.Children.Add(right); body.Children.Add(head);

            var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            wifi = new Tile("\uE701", "Wi-Fi", Color.FromRgb(0x2F, 0x8C, 0xFF), () => _ = Flip(true), () => Away(() => Hub.OpenQuick?.Invoke(false)), "Wi-Fi ağları");
            bt = new Tile("\uE702", "Bluetooth", Color.FromRgb(0x4C, 0x6F, 0xFF), () => _ = Flip(false), () => Away(() => Hub.OpenQuick?.Invoke(true)), "Bluetooth cihazları");
            dnd = new Tile("\uE708", "Rahatsız etme", Color.FromRgb(0x8E, 0x6B, 0xFF), () => { Settings.Current.DoNotDisturb = !Settings.Current.DoNotDisturb; Settings.Current.Save(); Quick(); }, null, null);
            focus = new Tile("\uE916", "Odak", Color.FromRgb(0xFF, 0x7A, 0x4D), () =>
            {
                if (Pomodoro.On) IslandTimer.Stop(); else if (IslandTimer.Active) { Hub.Toast("Çalışan bir zamanlayıcı var", "Önce onu bitir, sonra odak modunu başlat", null, "\uE916"); return; } else Pomodoro.Start();
                Quick();
            }, null, null);
            foreach (var t in new[] { wifi, bt, dnd, focus }) tiles.Children.Add(t.Root); body.Children.Add(tiles);
            bri.Icon = "\uE706"; bri.Visibility = Visibility.Collapsed; body.Children.Add(bri); body.Children.Add(vol);
            vol.Moved += v => { if (!Program.Demo) { Audio.Volume = (float)v; if (v > 0 && Audio.Muted) Audio.Muted = false; } VolIcon(v, false); };
            bri.Moved += v => { briWait.Stop(); briWait.Start(); }; briWait.Tick += (s, e) => { briWait.Stop(); int v = (int)Math.Round(bri.Value * 100); if (!Program.Demo) Task.Run(() => Brightness.Set(v)); };

            var mg = new DockPanel { Margin = new Thickness(10, 9, 8, 9) }; mg.Children.Add(art);
            var mb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(mb, Dock.Right); mg.Children.Add(mb);
            foreach (var (g, n, act) in new (TextBlock, string, Action)[] { (Glyph("\uE892", 13), "Önceki", () => Hub.Media.Prev()), (mPlay, "Oynat / duraklat", () => Hub.Media.PlayPause()), (Glyph("\uE893", 13), "Sonraki", () => Hub.Media.Next()) })
            { var b = new ClickBorder(act) { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.2), Child = g }; Press(b, act, n); b.MouseEnter += (s, e) => b.Background = A(40); b.MouseLeave += (s, e) => b.Background = Brushes.Transparent; mb.Children.Add(b); }
            var mt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 6, 0) }; mt.Children.Add(mTitle); mt.Children.Add(mArtist); mg.Children.Add(mt);
            media = Glassy(mg, 26, null, ""); media.Margin = new Thickness(5); body.Children.Add(media);

            var round = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 7, 0, 0) };
            foreach (var (g, n, act) in new (string, string, Action)[]
            {
                ("\uE8C6", "Ekran alıntısı", () => Away(() => Go("ms-screenclip:"))), ("\uE70B", "Hızlı not", () => Away(() => DockManager.Main?.BarOpen("notes", null, true))),
                ("\uE72E", "Kilitle", () => Away(SecurityLock.LockOrSetup)), ("\uE793", "Gece ışığı", () => Away(() => Go("ms-settings:nightlight"))),
                ("\uE709", "Uçak modu", () => Away(() => Go("ms-settings:network-airplanemode"))), ("\uE88A", "Etkin nokta", () => Away(() => Go("ms-settings:network-mobilehotspot"))),
                ("\uE705", "VPN", () => Away(() => Go("ms-settings:network-vpn"))), ("\uE7E8", "Güç", () => { sure = null; power.Visibility = power.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; Power(); }),
            })
            {
                var c = Glassy(Glyph(g, 18), 27, act, n); c.Width = c.Height = 54; var l = White(n, 11, false, 225); l.HorizontalAlignment = HorizontalAlignment.Center; l.Margin = new Thickness(0, 6, 0, 9);
                var sp = new StackPanel(); sp.Children.Add(c); sp.Children.Add(l); round.Children.Add(sp);
            }
            body.Children.Add(round);
            power = Glassy(powerRow, 23, null, ""); power.Margin = new Thickness(5, 0, 5, 5); power.Height = 46; power.Visibility = Visibility.Collapsed; body.Children.Add(power);

            var card = new Grid { Margin = new Thickness(Theme.ShadowPad), RenderTransform = drop };
            card.Children.Add(new Border { CornerRadius = new CornerRadius(R), Background = Theme.Brush(Color.FromRgb(0x20, 0x24, 0x30)), Effect = Perf.Saver ? null : Theme.ClayShadow(40, 14) });
            var clip = new Grid(); var bg = new Canvas(); bg.Children.Add(back); clip.Children.Add(bg); clip.Children.Add(dim); clip.Children.Add(new Border { Background = Grad(90, (34, 0), (8, .3), (0, 1)), IsHitTestVisible = false }); clip.Children.Add(new Border { Padding = new Thickness(15, 15, 15, 10), Child = body });
            clip.SizeChanged += (s, e) => clip.Clip = new RectangleGeometry(new Rect(e.NewSize), R, R); card.Children.Add(clip);
            card.Children.Add(new Border { CornerRadius = new CornerRadius(R), BorderBrush = Edge, BorderThickness = new Thickness(1.4), IsHitTestVisible = false });
            System.Windows.Documents.TextElement.SetFontFamily(this, Theme.Ui); Content = card;
            Hub.MediaChanged += m => Dispatcher.BeginInvoke(new Action(() => Media(m)));
            poll.Tick += (s, e) => { Quick(); _ = Slow(); };
        }

        void Away(Action a) { HideFlyout(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; t.Tick += (s, e) => { t.Stop(); try { a(); } catch (Exception ex) { Program.Log(ex); } }; t.Start(); }
        static void Go(string uri) { try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } }

        public void ShowTop(Screen s, double centerPx, MediaInfo m)
        {
            Media(m); power.Visibility = Visibility.Collapsed; Quick();
            double k = s.Scale, w = W * k, gap = 10 * k, x = Math.Clamp(centerPx - w / 2, s.Bounds.left + gap, Math.Max(s.Bounds.left + gap, s.Bounds.right - w - gap)), y = s.Bounds.top + gap;
            Backdrop((int)x, (int)y, (int)w, (int)Math.Min(760 * k, s.Bounds.bottom - y), k);
            ShowBelow(s, x + w / 2, s.Bounds.top);
            if (Theme.Motion) { drop.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-46, 0, Theme.D(TimeSpan.FromMilliseconds(420))) { EasingFunction = new BackEase { Amplitude = .28, EasingMode = EasingMode.EaseOut } }); Stagger(body.Children, 26, 50); }
            poll.Start(); _ = Slow(true);
        }
        protected override void OnClosing() { poll.Stop(); back.Source = null; }

        /// <summary>Arkadaki goruntuyu kucultup bulaniklastirir; arka ne kadar parlaksa o kadar karartir ki beyaz yazi hep okunsun.</summary>
        void Backdrop(int x, int y, int w, int h, double k)
        {
            double lum = .4;
            try
            {
                var shot = ColorPicker.Capture(x, y, w, h); double q = 96.0 / w; var small = new FormatConvertedBitmap(new TransformedBitmap(shot, new ScaleTransform(q, q)), PixelFormats.Bgr32, null, 0);
                int cw = small.PixelWidth, ch = small.PixelHeight; var p = new byte[cw * ch * 4]; small.CopyPixels(p, cw * 4, 0);
                var f = new float[cw * ch * 3]; for (int i = 0; i < cw * ch; i++) for (int c = 0; c < 3; c++) f[i * 3 + c] = p[i * 4 + c];
                for (int n = 0; n < 3; n++) { f = Box(f, cw, ch, 4, true); f = Box(f, cw, ch, 4, false); }
                double sum = 0;
                for (int i = 0; i < cw * ch; i++)
                {
                    float l = .114f * f[i * 3] + .587f * f[i * 3 + 1] + .299f * f[i * 3 + 2]; sum += l;
                    for (int c = 0; c < 3; c++) p[i * 4 + c] = (byte)Math.Clamp(l + (f[i * 3 + c] - l) * 1.45f, 0, 255); // camin arkasi biraz daha canli
                }
                lum = sum / (cw * ch) / 255;
                var b = BitmapSource.Create(cw, ch, 96, 96, PixelFormats.Bgr32, null, p, cw * 4); b.Freeze(); back.Source = b; back.Width = w / k; back.Height = h / k; RenderOptions.SetBitmapScalingMode(back, BitmapScalingMode.HighQuality);
            }
            catch (Exception ex) { Program.Log(ex); back.Source = null; }
            dim.Background = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Clamp(.24 + lum * .52, .24, .68)), 0x12, 0x16, 0x24));
        }
        static float[] Box(float[] a, int w, int h, int r, bool horizontal)
        {
            var o = new float[a.Length]; int n = horizontal ? w : h, m = horizontal ? h : w, step = horizontal ? 3 : w * 3, line = horizontal ? w * 3 : 3;
            for (int j = 0; j < m; j++) for (int c = 0; c < 3; c++)
                {
                    int z = j * line + c; float s = 0; for (int i = -r; i <= r; i++) s += a[z + Math.Clamp(i, 0, n - 1) * step];
                    for (int i = 0; i < n; i++) { o[z + i * step] = s / (2 * r + 1); s += a[z + Math.Min(n - 1, i + r + 1) * step] - a[z + Math.Max(0, i - r) * step]; }
                }
            return o;
        }

        void VolIcon(double v, bool mute) => vol.Icon = mute || v < .005 ? "\uE74F" : v < .34 ? "\uE993" : v < .67 ? "\uE994" : "\uE995";
        void Quick()
        {
            var n = DateTime.Now; clock.Text = n.ToString("HH:mm"); date.Text = n.ToString("d MMMM dddd", new CultureInfo("tr-TR"));
            dnd.Set(Settings.Current.DoNotDisturb, Settings.Current.DoNotDisturb ? "Açık" : "Kapalı"); focus.Set(Pomodoro.On, Pomodoro.On ? Pomodoro.Label : Settings.Current.PomoWork + " dakika");
            if (!vol.Dragging) { if (Program.Demo) { if (vol.Value == 0) vol.Value = .62; VolIcon(vol.Value, false); } else if (Audio.TryRead(out var v, out var mu)) { vol.Value = v; VolIcon(v, mu); } }
            bool has = Battery.HasBattery; batIcon.Visibility = batText.Visibility = has ? Visibility.Visible : Visibility.Collapsed; if (has) { batText.Text = "%" + Battery.Percent; batIcon.Text = Battery.Charging ? "\uE83E" : "\uE83F"; }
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
                wifi.Set(wOn, !Program.Demo && wifiRadio == null ? "Bulunamadı" : !wOn ? "Kapalı" : net ?? "Açık");
                string dev = null; if (bOn) { try { dev = (await Bt.PairedAsync()).Where(q => q.Connected).OrderByDescending(q => q.Audio).FirstOrDefault()?.Name; } catch (Exception ex) { Program.Log(ex); } }
                bt.Set(bOn, !Program.Demo && btRadio == null ? "Bulunamadı" : !bOn ? "Kapalı" : dev ?? "Açık");
            }
            catch (Exception ex) { Program.Log(ex); }
            finally { busy = false; }
        }

        async Task Flip(bool isWifi)
        {
            if (Program.Demo) return;
            var r = isWifi ? wifiRadio : btRadio; bool ok = false, on = r?.State != RadioState.On;
            (isWifi ? wifi : bt).Set(on, on ? "Açılıyor…" : "Kapanıyor…");
            try { ok = r != null && await r.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed; } catch (Exception ex) { Program.Log(ex); }
            if (!ok) { Away(() => Go(isWifi ? "ms-settings:network-wifi" : "ms-settings:bluetooth")); return; } // izin yoksa Windows ayarlari
            await Task.Delay(900); await Slow();
        }

        void Media(MediaInfo m)
        {
            media.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible; if (m == null) return;
            mTitle.Text = m.Title; mArtist.Text = m.Artist; mArtist.Visibility = string.IsNullOrEmpty(m.Artist) ? Visibility.Collapsed : Visibility.Visible; mPlay.Text = m.Playing ? "\uE769" : "\uE768";
            Brush b = A(50);
            if (m.Art != null) try { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 96; i.StreamSource = new System.IO.MemoryStream(m.Art); i.EndInit(); i.Freeze(); b = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; } catch { }
            art.Background = b; art.Child = m.Art == null ? Glyph("\uE8D6", 17) : null;
        }

        /// <summary>Kapatma dugmeleri iki dokunusla calisir: yanlislikla basinca bilgisayar kapanmasin.</summary>
        void Power()
        {
            powerRow.Children.Clear();
            foreach (var (key, name) in new[] { ("sleep", "Uyku"), ("restart", "Yeniden başlat"), ("off", "Kapat") })
            {
                var k = key; bool ask = sure == k; var t = White(ask ? "Emin misin?" : name, 12.5, true); t.Margin = new Thickness(16, 0, 16, 1);
                Action hit = () =>
                {
                    if (sure != k) { sure = k; sureAt = DateTime.Now; Power(); return; }
                    sure = null; if (Program.Demo) { Power(); return; }
                    Away(() => { if (k == "sleep") SetSuspendState(false, false, false); else Process.Start(new ProcessStartInfo("shutdown.exe", k == "off" ? "/s /t 0" : "/r /t 0") { UseShellExecute = false, CreateNoWindow = true }); });
                };
                var b = new ClickBorder(hit) { Height = 34, CornerRadius = new CornerRadius(17), Background = ask ? Theme.Brush(Color.FromRgb(0xE0, 0x4B, 0x4B)) : A(36), BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1.2), Margin = new Thickness(3, 0, 3, 0), Child = t };
                Press(b, hit, ask ? name + ", emin misin" : name);
                powerRow.Children.Add(b);
            }
        }
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
    }
}
