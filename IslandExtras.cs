using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>v2.2 kapsul eklentileri: ekran goruntusu onizlemesi, dosya birakma, kamera/mikrofon isigi, yilbasi geri sayimi, Caps Lock.</summary>
    partial class IslandWindow
    {
        // ================= ortak: kucuk hap dugme =================
        static Border Chip(string glyph, string text, Action click)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (glyph != null) sp.Children.Add(new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = 12, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, text != null ? 6 : 0, 0) });
            if (text != null) sp.Children.Add(new TextBlock { Text = text, FontFamily = UiFont, FontSize = 12, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            var b = new Border { Child = sp, Padding = new Thickness(text != null ? 11 : 8, 5, text != null ? 11 : 8, 5), CornerRadius = new CornerRadius(12), Background = Theme.OnDark(30), Margin = new Thickness(0, 0, 6, 0), Cursor = System.Windows.Input.Cursors.Hand };
            b.MouseEnter += (s, e) => b.Background = Theme.OnDark(52);
            b.MouseLeave += (s, e) => b.Background = Theme.OnDark(30);
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            System.Windows.Automation.AutomationProperties.SetName(b, text ?? Dil.T("Kapat"));
            return b;
        }

        // ================= ekran goruntusu =================
        Shots.Shot shot; DateTime shotUntil;
        Image shotImg; TextBlock shotSub, shotSaveText; Border shotPhone;

        FrameworkElement BuildShot()
        {
            var g = new Grid { Width = 400, Height = 92, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            shotImg = new Image { Stretch = Stretch.UniformToFill };
            var thumb = new Border { Width = 118, Height = 68, CornerRadius = new CornerRadius(10), Margin = new Thickness(12, 0, 12, 0), Background = Theme.OnDark(20), Child = shotImg, Cursor = System.Windows.Input.Cursors.Hand, ClipToBounds = true, ToolTip = Dil.T("Aç") };
            thumb.Clip = new RectangleGeometry(new Rect(0, 0, 118, 68), 10, 10);
            thumb.MouseLeftButtonUp += (s, e) => { e.Handled = true; ShotDo(() => Process.Start(new ProcessStartInfo(Shots.Save(shot)) { UseShellExecute = true })); };
            g.Children.Add(thumb);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var t = Text(13.5, Brushes.White); t.FontWeight = Theme.Bold; t.Text = Dil.T("Ekran görüntüsü"); right.Children.Add(t);
            shotSub = Text(11.5, Dim); shotSub.Margin = new Thickness(0, 1, 0, 8); right.Children.Add(shotSub);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var save = Chip("\uE74E", Dil.T("Kaydet"), () => ShotDo(() =>
            {
                bool had = shot.Path != null; var p = Shots.Save(shot);
                if (had) Process.Start("explorer.exe", "/select,\"" + p + "\""); else { UpdateShot(); shotUntil = DateTime.Now.AddSeconds(5); }
            }));
            shotSaveText = (TextBlock)((StackPanel)save.Child).Children[1];
            row.Children.Add(save);
            shotPhone = Chip("\uE8EA", Dil.T("Telefona"), () => ShotDo(() => { _ = PhoneSync.SendFiles(new[] { Shots.Save(shot) }); shot = null; ApplyState(); }));
            row.Children.Add(shotPhone);
            row.Children.Add(Chip("\uE711", null, () => { shot = null; ApplyState(); }));
            right.Children.Add(row);
            Grid.SetColumn(right, 1); g.Children.Add(right);
            return g;
        }

        void ShotDo(Action a) { if (shot == null) return; try { a(); } catch (Exception ex) { Program.Log(ex); Hub.Toast(Dil.T("Ekran görüntüsü kaydedilemedi"), ex.Message, null, "\uE783"); } }

        void OnShot(Shots.Shot s)
        {
            if (Settings.Current.DoNotDisturb && !Settings.Current.ShotPreview) return;
            shot = s; shotImg.Source = s.Image; UpdateShot();
            shotUntil = DateTime.Now.AddSeconds(7);
            ApplyState();
        }

        void UpdateShot()
        {
            if (shot == null) return;
            shotSub.Text = shot.Path != null ? Dil.T("Kaydedildi: Resimler › Screenshots") : Dil.F("{0} × {1} · panoya kopyalandı", shot.Image.PixelWidth, shot.Image.PixelHeight);
            shotSaveText.Text = shot.Path != null ? Dil.T("Klasörde göster") : Dil.T("Kaydet");
            shotPhone.Visibility = PhoneSync.Connected ? Visibility.Visible : Visibility.Collapsed;
        }

        // ================= ekran kaydi =================
        Ellipse recDot; TextBlock recTime; ClickBorder recStop; DateTime recPress;
        FrameworkElement BuildRec()
        {
            var g = new Grid { Width = 148, Height = 34, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -1, 0, 0) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            recDot = new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x4D)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) }; sp.Children.Add(recDot);
            recTime = Text(14, Brushes.White); recTime.FontWeight = Theme.Bold; System.Windows.Documents.Typography.SetNumeralAlignment(recTime, FontNumeralAlignment.Tabular); sp.Children.Add(recTime); g.Children.Add(sp);
            var stop = recStop = new ClickBorder(Recorder.Stop) { Width = 40, Height = 26, CornerRadius = new CornerRadius(13), Background = Theme.OnDark(34), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = Dil.T("Kaydı durdur (Ctrl + Alt + R)"), Child = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2.5), Background = Brushes.White } };
            stop.MouseEnter += (s, e) => stop.Background = Theme.OnDark(62); stop.MouseLeave += (s, e) => stop.Background = Theme.OnDark(34); stop.MouseLeftButtonDown += (s, e) => { e.Handled = true; recPress = DateTime.Now; Recorder.Stop(); }; // parmak kalkinca kapsule tiklanmis sayilmasin
            System.Windows.Automation.AutomationProperties.SetName(stop, Dil.T("Kaydı durdur")); g.Children.Add(stop);
            return g;
        }
        void UpdateRec()
        {
            if (Recorder.Saving) { recTime.Text = Dil.T("Kaydediliyor"); recDot.Opacity = .35; recStop.Visibility = Visibility.Collapsed; return; }
            recStop.Visibility = Visibility.Visible; var t = Recorder.Elapsed; recTime.Text = Recorder.Time(t); recDot.Opacity = !Theme.Motion || (int)t.TotalSeconds % 2 == 0 ? 1 : .35;
        }

        // ================= kapsule dosya birak: telefona =================
        bool dropping; DispatcherTimer dropLeave; TextBlock dropText, dropSub, dropGlyph;

        FrameworkElement BuildDrop()
        {
            var g = new Grid { Width = 330, Height = 58, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 20, 0) };
            dropGlyph = new TextBlock { Text = "\uE8EA", FontFamily = IconFont, FontSize = 20, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            sp.Children.Add(dropGlyph);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            dropText = Text(13.5, Brushes.White); dropText.FontWeight = Theme.Bold; tx.Children.Add(dropText);
            dropSub = Text(11.5, Dim); tx.Children.Add(dropSub);
            sp.Children.Add(tx); g.Children.Add(sp);
            return g;
        }

        void WireDrop()
        {
            pill.AllowDrop = true;
            dropLeave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            dropLeave.Tick += (s, e) => { dropLeave.Stop(); dropping = false; ApplyState(); };
            void Over(object s, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                dropLeave.Stop();
                bool ok = PhoneSync.Connected;
                e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true;
                if (dropping) return;
                dropping = true;
                int n = (e.Data.GetData(DataFormats.FileDrop) as string[])?.Length ?? 0;
                dropText.Text = ok ? Dil.T("Telefona göndermek için bırak") : Dil.T("Telefon bağlı değil");
                dropSub.Text = ok ? (n > 1 ? Dil.F("{0} dosya · ", n) : "") + (PhoneSync.PhoneName.Length > 0 ? PhoneSync.PhoneName : Dil.T("Telefon")) : Dil.T("Telefon panelinden bağlayabilirsin");
                dropGlyph.Foreground = ok ? accent : Dim;
                ApplyState();
            }
            pill.DragEnter += Over; pill.DragOver += Over;
            pill.DragLeave += (s, e) => dropLeave.Start(); // icerdeki ogeler arasinda gezerken de gelir: hemen kapatma
            pill.Drop += (s, e) =>
            {
                dropLeave.Stop(); dropping = false;
                if (PhoneSync.Connected && e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) _ = PhoneSync.SendFiles(f);
                e.Handled = true; ApplyState();
            };
        }

        // ================= kisa bilgi: kamera/mikrofon, Caps Lock =================
        Action toastClick;
        DateTime toastUntil; TextBlock toastText, toastGlyph; Ellipse toastDot;
        Ellipse privDot;
        bool camWas, micWas; string privTip;
        static void Open(string what) { try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } }

        FrameworkElement BuildToast()
        {
            var g = new Grid { Width = 378, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            toastDot = new Ellipse { Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            toastGlyph = new TextBlock { FontFamily = IconFont, FontSize = 15, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            toastText = Text(13, Brushes.White); toastText.MaxWidth = 330;
            sp.Children.Add(toastDot); sp.Children.Add(toastGlyph); sp.Children.Add(toastText);
            g.Children.Add(sp); g.Background = Brushes.Transparent;
            g.MouseLeftButtonUp += (s, e) => { if (toastClick == null) return; e.Handled = true; toastUntil = default; var c = toastClick; toastClick = null; c(); ApplyState(); };
            return g;
        }

        void Toast(string text, Color? dot, string glyph, double secs, Action click = null)
        {
            toastClick = click;
            toastText.Text = text;
            toastDot.Visibility = dot != null ? Visibility.Visible : Visibility.Collapsed; if (dot != null) toastDot.Fill = new SolidColorBrush(dot.Value);
            toastGlyph.Visibility = glyph != null ? Visibility.Visible : Visibility.Collapsed; toastGlyph.Text = glyph ?? "";
            toastUntil = DateTime.Now.AddSeconds(secs);
            if (state == "toast") state = ""; // yeni yazinin olcusu
            ApplyState();
        }

        static readonly Color CamColor = Color.FromRgb(0x3D, 0xDC, 0x84), MicColor = Color.FromRgb(0xFF, 0x9F, 0x0A);

        void OnPrivacy()
        {
            bool cam = Privacy.Camera != null, mic = Privacy.Mic != null;
            privDot.Visibility = cam || mic ? Visibility.Visible : Visibility.Collapsed;
            privDot.Fill = new SolidColorBrush(cam ? CamColor : MicColor);
            privTip = cam || mic ? (cam ? Dil.F("Kamera: {0}", Privacy.Camera) : "") + (cam && mic ? "\n" : "") + (mic ? Dil.F("Mikrofon: {0}", Privacy.Mic) : "") : null;
            pill.ToolTip = privTip ?? (Settings.Current.FaceName.Length > 0 ? Settings.Current.FaceName : null);
            if (cam && !camWas) Toast(Dil.F("Kamera kullanılıyor · {0}", Privacy.Camera), CamColor, null, 3);
            else if (mic && !micWas) Toast(Dil.F("Mikrofon kullanılıyor · {0}", Privacy.Mic), MicColor, null, 3);
            camWas = cam; micWas = mic;
        }

        bool? capsWas;
        void CheckCaps()
        {
            bool caps = (GetKeyState(0x14) & 1) != 0;
            if (capsWas != null && caps != capsWas && Settings.Current.IslandOsd && !Settings.Current.CalmMode && !fullscreen) Toast(caps ? Dil.T("Caps Lock açık") : Dil.T("Caps Lock kapalı"), null, caps ? "\uE84A" : "\uE84B", 1.4);
            capsWas = caps;
        }
        [DllImport("user32.dll")] static extern short GetKeyState(int k);

        // ================= yilbasi geri sayimi =================
        /// <summary>CI: FD_NY_TEST=saniye, gece yarisina o kadar kala baslar.</summary>
        static readonly TimeSpan nyShift = int.TryParse(Environment.GetEnvironmentVariable("FD_NY_TEST"), out int ns)
            ? new DateTime(DateTime.Now.Year + 1, 1, 1) - DateTime.Now - TimeSpan.FromSeconds(ns) : TimeSpan.Zero;
        static DateTime NyNow => DateTime.Now + nyShift;
        TextBlock nySmall, nyBig; FrameworkElement nyView;
        int nyLastSecond = -1;

        /// <summary>null, "count" (son saat), "final" (son 10 sn), "party" (yeni yilin ilk 15 sn'si).</summary>
        static string NyMode()
        {
            if (!Settings.Current.NewYearCountdown) return null;
            var n = NyNow;
            if (n.Month == 12 && n.Day == 31 && n.Hour == 23) return (new DateTime(n.Year + 1, 1, 1) - n).TotalSeconds <= 10 ? "final" : "count";
            if (n.Month == 1 && n.Day == 1 && n.Hour == 0 && n.Minute == 0 && n.Second < 15) return "party";
            return null;
        }

        FrameworkElement BuildNy()
        {
            var g = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Orientation = Orientation.Horizontal };
            nySmall = Text(13, Dim); nySmall.Margin = new Thickness(0, 0, 10, 0);
            nyBig = Text(15, Brushes.White); nyBig.FontWeight = Theme.Bold; nyBig.TextTrimming = TextTrimming.None;
            System.Windows.Documents.Typography.SetNumeralAlignment(nyBig, FontNumeralAlignment.Tabular);
            sp.Children.Add(nySmall); sp.Children.Add(nyBig);
            g.Children.Add(sp);
            return nyView = g;
        }

        void UpdateNy()
        {
            var m = Party ? "party" : NyMode(); if (m == null) return;
            var n = NyNow; var left = new DateTime(n.Month == 12 ? n.Year + 1 : n.Year, 1, 1) - n;
            if (m == "count") { nySmall.Text = Dil.T("Yeni yıla"); nyBig.FontSize = 15; nyBig.Text = left.ToString(@"mm\:ss"); nyBig.Foreground = Brushes.White; }
            else if (m == "final")
            {
                int sec = (int)Math.Ceiling(left.TotalSeconds);
                nySmall.Text = ""; nyBig.FontSize = 40; nyBig.Text = sec.ToString(); nyBig.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xE0, 0x8A));
                if (sec != nyLastSecond && Theme.Motion)
                {
                    var st = new ScaleTransform(1, 1); nyBig.RenderTransformOrigin = new Point(0.5, 0.5); nyBig.RenderTransform = st;
                    var a = new DoubleAnimation(1.45, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } };
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                }
                nyLastSecond = sec;
            }
            else
            {
                nySmall.Text = Party ? "🎂" : "🎉"; nySmall.FontSize = 18; nySmall.Foreground = Brushes.White;
                nyBig.FontSize = 18; nyBig.Text = Party ? Dil.T("İyi ki doğdun!") : Dil.F("Mutlu yıllar {0}!", n.Year); nyBig.Foreground = Brushes.White; nyBig.RenderTransform = null;
                if (tickNo % 2 == 0) Fireworks();
            }
        }

        static readonly Random fwRnd = new Random();
        static readonly Color[] fwColors = { Color.FromRgb(0xFF, 0xD3, 0x6E), Color.FromRgb(0xFF, 0x6B, 0x8B), Color.FromRgb(0x8F, 0xD8, 0xFF), Color.FromRgb(0x9B, 0xF0, 0x8B), Color.FromRgb(0xC9, 0x9B, 0xFF) };

        /// <summary>Kapsulun icinde kucuk havai fisek patlamasi.</summary>
        void Fireworks()
        {
            if (!Theme.Motion || Perf.Saver) return;
            double w = Math.Max(pill.ActualWidth, 200), h = Math.Max(pill.ActualHeight, 50);
            double cx = w * (0.12 + 0.76 * fwRnd.NextDouble()), cy = h * (0.25 + 0.5 * fwRnd.NextDouble());
            var col = fwColors[fwRnd.Next(fwColors.Length)];
            for (int i = 0; i < 12; i++)
            {
                var d = new Ellipse { Width = 3.2, Height = 3.2, Fill = new SolidColorBrush(col) };
                var tt = new TranslateTransform(); d.RenderTransform = tt;
                Canvas.SetLeft(d, cx); Canvas.SetTop(d, cy); petals.Children.Add(d);
                double ang = i * Math.PI / 6 + fwRnd.NextDouble() * 0.3, r = 18 + fwRnd.NextDouble() * 14;
                DoubleAnimation A(double to) { var a = new DoubleAnimation(0, to, TimeSpan.FromMilliseconds(850)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; Timeline.SetDesiredFrameRate(a, 30); return a; }
                tt.BeginAnimation(TranslateTransform.XProperty, A(r * Math.Cos(ang)));
                tt.BeginAnimation(TranslateTransform.YProperty, A(r * Math.Sin(ang) + 4));
                var f = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(900)); Timeline.SetDesiredFrameRate(f, 30);
                f.Completed += (s, e) => petals.Children.Remove(d);
                d.BeginAnimation(OpacityProperty, f);
            }
        }

        static string FaceKey(string kind) => kind + Eyes.Style + Eyes.ThemeKey + Settings.Current.EyeColor + Life.Outfit;

        // ================= okunmamis mesajin uygulamasi (WhatsApp gibi) kapsulun ucunda =================
        Border badge = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        bool badgeOn; DateTime badgeAt;
        static readonly string[] MessageApps = { "whatsapp", "telegram", "discord", "messenger", "signal", "instagram", "slack", "skype", "teams" };
        static bool IsMessage(NotificationInfo n) => n.Hint != null || !string.IsNullOrEmpty(n.AppId) && Array.Exists(MessageApps, a => n.AppId.Contains(a, StringComparison.OrdinalIgnoreCase));

        void SetBadge(ImageSource img)
        {
            badgeOn = img != null; badgeAt = DateTime.Now;
            if (img != null) { var b = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.HighQuality); badge.Background = b; }
            PlaceBadge(state);
        }
        void PlaceBadge(string s)
        {
            badge.Visibility = badgeOn && s is "status" or "line" && badgeOn && !(s == "line" && Eyes.Now == "line") ? Visibility.Visible : Visibility.Collapsed;
            bool small = s == "line"; badge.Width = badge.Height = small ? 12 : 17; badge.CornerRadius = new CornerRadius(small ? 4 : 5);
            badge.VerticalAlignment = small ? VerticalAlignment.Bottom : VerticalAlignment.Center;
            badge.Margin = small ? new Thickness(0, 0, 6, 1.5) : new Thickness(0, 0, 13, 0);
        }

        // ================= dogum gunu =================
        DateTime partyUntil;
        bool Party => DateTime.Now < partyUntil;

        /// <summary>Kurulum: gorunumler, olaylar.</summary>
        void BuildExtras(Grid host)
        {
            views["shot"] = BuildShot(); views["drop"] = BuildDrop(); views["toast"] = BuildToast(); views["ny"] = BuildNy(); views["rec"] = BuildRec(); views["dl"] = BuildDownload(); Recorder.Changed += () => { UpdateRec(); ApplyState(); };
            privDot = new Ellipse { Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            WireDrop();
            Life.NetChanged += ok => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ok) eyes?.Cheer(5000);
                if (!Settings.Current.InternetNote || Settings.Current.CalmMode || fullscreen || GameMode.Active) return;
                Toast(ok ? Dil.T("İnternet geldi") : Dil.T("İnternet gitti"), ok ? Color.FromRgb(0x5E, 0xD6, 0x8C) : Color.FromRgb(0xFF, 0x6B, 0x6B), null, ok ? 3 : 5, ok ? null : () => Open("ms-settings:network-status"));
            }));
            Downloads.Done += p => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Settings.Current.DoNotDisturb || Pomodoro.Quiet || fullscreen || GameMode.Active) return;
                long len = 0; try { len = new System.IO.FileInfo(p).Length; } catch { }
                var n = System.IO.Path.GetFileName(p); if (n.Length > 30) n = n[..18] + "…" + n[^10..];
                Toast(Dil.F("İndi: {0}{1}", n, len > 0 ? " · " + Downloads.SizeText(len) : ""), null, "\uE896", 7, () => { try { Process.Start("explorer.exe", "/select,\"" + p + "\""); } catch (Exception ex) { Program.Log(ex); } });
            }));
            Downloads.Start();
            ColorPicker.Picked += c => Toast(Dil.F("{0} kopyalandı", ColorPicker.Hex(c)), c, null, 4);
            Hub.CapsuleShown += (text, glyph, secs) => Dispatcher.BeginInvoke(new Action(() => { if (!fullscreen && !GameMode.Active) Toast(text, null, glyph, secs); }));
            if (Environment.GetEnvironmentVariable("FD_COLOR_TEST") == "1") { var ct = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; ct.Tick += (s, e) => { ct.Stop(); ColorPicker.Start(); }; ct.Start(); } // CI
            Shots.Taken += s => Dispatcher.BeginInvoke(new Action(() => OnShot(s)));
            HeavyApp.Changed += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (state == "statusx") UpdateStrip();
            }));
            HeavyApp.Alert += (name, pct) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!Settings.Current.HeavyAlert || Settings.Current.CalmMode || Settings.Current.DoNotDisturb || Pomodoro.Quiet || GameMode.Active || fullscreen) return;
                Toast(Dil.F("{0} işlemciyi yoruyor · %{1}", name, pct), Color.FromRgb(0xFF, 0x7A, 0x55), null, 5, () => { try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } });
            }));
            Privacy.Changed += () => Dispatcher.BeginInvoke(new Action(OnPrivacy));
        }

        /// <summary>Tick'ten: saniyede birkac kez.</summary>
        void TickExtras()
        {
            if (state == "shot" && hovering) shotUntil = DateTime.Now.AddSeconds(2);
            if (tickNo % (2 * Perf.IslandPerSecond) == 0 && !Perf.Away) Privacy.Poll();
            if (Recorder.On) UpdateRec();
            if (tickNo % Perf.IslandPerSecond == 0 && !Perf.Away) Downloads.Poll();
            CheckCaps();
            if (!Perf.Away) Life.Tick();
            if (KeyboardLang.Poll() is { } kl && Settings.Current.KeyboardNote && !Settings.Current.CalmMode && !fullscreen) Toast(Dil.F("Klavye: {0} ({1})", kl.name, kl.code), null, "\uE765", 1.6);
            if (badgeOn && (DateTime.Now - badgeAt).TotalMinutes > 15) { SetBadge(null); ApplyState(); }
            if (state == "line" && eyes != null && FaceKey(Eyes.Now) != eyesKind) state = ""; // hava ya da gun degisti: yeniden giyinsin
            if (tickNo % 4 == 0 && !Party && !fullscreen && !GameMode.Active && Life.TakeParty()) { partyUntil = DateTime.Now.AddSeconds(15); ApplyState(); }
            UpdateNy();
        }

        /// <summary>ApplyState icin: eklentilerin durumu (yoksa null). early: bildirimden once gelenler.</summary>
        string ExtraState(bool early)
        {
            var now = DateTime.Now; var ny = NyMode();
            if (early) return dropping ? "drop" : ny == "final" ? "nyf" : ny == "party" || Party ? "nyp" : null;
            if (now < toastUntil) return "toast";
            if (shot != null && now < shotUntil) return "shot";
            if (shot != null && now >= shotUntil) shot = null; // bellegi birak
            return ny == "count" ? "ny" : null;
        }

        /// <summary>Eklenti durumlarinin olculeri.</summary>
        bool ExtraSize(string s, ref double w, ref double h, ref double r)
        {
            switch (s)
            {
                case "shot": w = 400; h = 92; r = 20; return true;
                case "drop": w = 330; h = 58; r = 20; return true;
                case "dl": w = 340; h = 58; r = 20; return true;
                case "rec": w = 148; h = 34; r = 17; return true;
                case "toast": w = Math.Max(220, Math.Min(380, MeasureToast() + 44)); h = 40; r = 20; return true;
                case "nyf": w = 150; h = 70; r = 35; return true;
                case "nyp": w = 340; h = 62; r = 31; return true;
                case "ny": w = 220; h = 40; r = 20; return true;
            }
            return false;
        }

        double MeasureToast()
        {
            var p = (StackPanel)((Grid)views["toast"]).Children[0];
            p.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return p.DesiredSize.Width;
        }
    }
}
