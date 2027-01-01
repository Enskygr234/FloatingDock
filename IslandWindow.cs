using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>Ekranin ust ortasinda: calan medya ve gelen bildirimler (Dynamic Island tarzi).</summary>
    partial class IslandWindow : Window
    {
        const double WinW = 800, WinH = 190;
        static readonly Color DefaultAccent = Theme.AccentOnDark;
        static readonly FontFamily UiFont = Theme.Ui;
        static readonly FontFamily IconFont = Theme.Icons;
        static readonly Brush Dim = Theme.OnDark(190);

        readonly Func<string, ImageSource> icon;
        readonly MediaWatcher media = Hub.Media;
        readonly NotificationWatcher notifs = new NotificationWatcher();
        readonly SolidColorBrush accent = new SolidColorBrush(DefaultAccent);
        IntPtr hwnd;

        Border pill, pillBack;
        Grid pillCache;
        /// <summary>Isikli stillerin hareket eden katmani: Nabiz'in alt isigi, Kutup Isigi'nin parlamasi, Yorunge'nin kuyruklu yildizi.</summary>
        readonly Border halo = new Border { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        readonly Grid orbit = new Grid { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        readonly LinearGradientBrush glowLine = CapsuleStyle.GlowLine();
        string litSig = ""; bool litOn; Eyes pulseEye; string pulseEyeKey;

        /// <summary>Kapsulun boyu ya da stili degisince isigi yeniden kurar.</summary>
        void Light(string s, double w, double h, double r)
        {
            var st = CapsuleStyle.Now; bool on = w > 0 && s is "status" or "statusx" && CapsuleStyle.Lit(st) && !Perf.Saver;
            var sig = on ? st + s + Math.Round(w) + "x" + Math.Round(h) : "";
            if (sig == litSig) return;
            LightMove(false); litSig = sig;
            halo.Visibility = on && st != "orbit" ? Visibility.Visible : Visibility.Collapsed; orbit.Visibility = on && st == "orbit" ? Visibility.Visible : Visibility.Collapsed; orbit.Children.Clear();
            if (!on) { halo.Effect = null; halo.Background = null; return; }
            if (st == "pulse")
            {
                halo.Background = CapsuleStyle.PulseLight(); halo.CornerRadius = new CornerRadius(12); halo.Margin = new Thickness(Math.Min(22, w * .1), h * .55, Math.Min(22, w * .1), -7);
                halo.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 17, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance }; halo.Opacity = .8;
            }
            else if (st == "glow")
            {
                halo.Background = glowLine; halo.CornerRadius = new CornerRadius(r); halo.Margin = new Thickness(-1); halo.Opacity = .8;
                halo.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 16, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };
            }
            else
            {
                // cizgi boyunca kayan kesikler: ayni uctan biten, gittikce kisalan parlak kuyruk
                double t0 = 1.6, ww = w - t0, hh = h - t0, rr = Math.Min(r, hh / 2), len = 2 * (ww - 2 * rr) + 2 * (hh - 2 * rr) + 2 * Math.PI * rr;
                foreach (var (part, thick, col) in new[] { (.42, 1.6, Color.FromArgb(120, 0x2F, 0x6B, 0xFF)), (.28, 5.0, Color.FromArgb(46, 0x4F, 0xA8, 0xFF)), (.26, 1.7, Color.FromArgb(210, 0x4F, 0xB4, 0xFF)), (.13, 1.9, Color.FromArgb(255, 0x9F, 0xEC, 0xFF)), (.05, 6.0, Color.FromArgb(80, 0xBF, 0xF2, 0xFF)), (.035, 2.4, Colors.White) })
                {
                    var b = new SolidColorBrush(col); b.Freeze(); double on1 = len * part;
                    orbit.Children.Add(new Rectangle { RadiusX = rr, RadiusY = rr, Margin = new Thickness((t0 - thick) / 2), Stroke = b, StrokeThickness = thick, StrokeDashCap = PenLineCap.Round, StrokeDashArray = new DoubleCollection { on1 / thick, (len - on1) / thick }, Tag = (len, on1, thick), StrokeDashOffset = -(len * .62 - on1) / thick });
                }
            }
        }

        /// <summary>Isik yalniz muzik calarken ya da ustune gelince oynar; dururken hicbir sey cizdirmez.</summary>
        void LightMove(bool on)
        {
            on &= litSig.Length > 0 && Theme.Motion && !Perf.Saver && !Perf.Away; if (on == litOn) return; litOn = on;
            var rot = (RotateTransform)glowLine.RelativeTransform; var st = CapsuleStyle.Now;
            T Run<T>(T a) where T : Timeline { a.RepeatBehavior = RepeatBehavior.Forever; Timeline.SetDesiredFrameRate(a, 24); return a; }
            if (!on)
            {
                halo.BeginAnimation(OpacityProperty, null); double keep = rot.Angle; rot.BeginAnimation(RotateTransform.AngleProperty, null); rot.Angle = keep;
                foreach (Rectangle q in orbit.Children) { double k = q.StrokeDashOffset; q.BeginAnimation(Shape.StrokeDashOffsetProperty, null); q.StrokeDashOffset = k; }
                return;
            }
            if (st == "pulse") halo.BeginAnimation(OpacityProperty, Run(new DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(620)) { AutoReverse = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }));
            else if (st == "glow") rot.BeginAnimation(RotateTransform.AngleProperty, Run(new DoubleAnimation(rot.Angle, rot.Angle + 360, TimeSpan.FromSeconds(7))));
            else foreach (Rectangle q in orbit.Children) { var (len, _, thick) = ((double, double, double))q.Tag; q.BeginAnimation(Shape.StrokeDashOffsetProperty, Run(new DoubleAnimation(q.StrokeDashOffset, q.StrokeDashOffset - len / thick, TimeSpan.FromSeconds(4.5)))); }
        }
        /// <summary>Sakura stilinde suzulen yapraklar (yalniz arada bir, kisa sure).</summary>
        readonly Canvas petals = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
        DateTime petalsAt; double pillTargetH = 34, pillTop = 8;
        static readonly Random petalRnd = new Random();
        /// <summary>Gece stili: rastgele yerlerde yildizlar belirip soner.</summary>
        void Twinkle(double w, double h, int count, params uint[] colors)
        {
            for (int i = 0; i < count; i++)
            {
                var s = CapsuleStyle.Star(1.6 + petalRnd.NextDouble() * 1.8, colors[petalRnd.Next(colors.Length)]);
                s.Opacity = 0; Canvas.SetLeft(s, w * (0.06 + 0.88 * petalRnd.NextDouble())); Canvas.SetTop(s, 4 + (h - 8) * petalRnd.NextDouble());
                petals.Children.Add(s);
                var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(700)) { AutoReverse = true, BeginTime = TimeSpan.FromMilliseconds(i * 230 + petalRnd.Next(150)) };
                Timeline.SetDesiredFrameRate(a, 24);
                a.Completed += (o, e) => petals.Children.Remove(s);
                s.BeginAnimation(OpacityProperty, a);
            }
        }

        void Petals(int count = 5)
        {
            var st = DockLook.DriftOf(CapsuleStyle.Now);
            if (!(st is "sakura" or "newyear" or "snow" or "night" or "aurora" or "ocean" or "sunset" or "autumn" or "terminal" or "cloud" or "candy" or "berry" or "meadow" or "galaxy" or "gold" or "lava" or "coffee" or "rainbow" or "pixel") || !(state == "status" || state == "statusx") || !Theme.Motion || Perf.Saver || Perf.Away) return;
            if ((DateTime.Now - petalsAt).TotalSeconds < 3) return;
            petalsAt = DateTime.Now;
            double w = Math.Max(pill.ActualWidth, 60), h = Math.Max(pillTargetH, 34); // panel aciliyorsa yapraklar sonuna kadar dussun
            if (st == "night") { Twinkle(w, h, count + 2, 0xFFF1C2); return; }
            if (st == "aurora") { Twinkle(w, h, count + 3, 0x9CFFDD, 0xD9C2FF, 0xFFFFFF); return; }
            if (st == "galaxy") { Twinkle(w, h, count + 3, 0xFFFFFF, 0xD9C2FF, 0xFFC2E2); return; }
            if (st == "gold") { Twinkle(w, h, count, 0xFFF0C0, 0xF2D27A); return; }
            if (st == "rainbow") { Twinkle(w, h, count + 1, 0xFFFFFF, 0xFF9AB0, 0x8CC4F8); return; }
            if (st == "cloud") { Twinkle(w, h, count, 0xFFFFFF); return; }
            if (st == "sunset") { Twinkle(w, h, count, 0xFFE3A6, 0xFFC38A); return; }
            for (int i = 0; i < count; i++)
            {
                FrameworkElement p = st == "lava" ? new Ellipse { Width = 3, Height = 3, Fill = new SolidColorBrush(Color.FromArgb(230, 0xFF, 0xB0, 0x4D)) } : st == "coffee" ? new Ellipse { Width = 6, Height = 9, Fill = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)) } : st == "pixel" ? CapsuleStyle.PixelHeart(6) : st is "candy" or "berry" or "meadow" ? DockLook.Bit(st) : st == "sakura" ? CapsuleStyle.Petal() : st == "autumn" ? CapsuleStyle.Leaf(7 + petalRnd.NextDouble() * 3, petalRnd.Next(2) == 0 ? 0xF29A45u : 0xD9612Bu) : st == "ocean" ? CapsuleStyle.Bubble(3 + petalRnd.NextDouble() * 4) : st == "terminal" ? CapsuleStyle.Bit(petalRnd.Next(2)) : new Ellipse { Width = 2.4 + petalRnd.NextDouble() * 2, Height = 2.4 + petalRnd.NextDouble() * 2, Fill = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)) };
                if (st == "snow") ((Shape)p).Fill = new SolidColorBrush(Color.FromArgb(220, 0x8F, 0xC8, 0xE8));
                double x = w * (0.08 + 0.84 * petalRnd.NextDouble()), drift = 14 + 22 * petalRnd.NextDouble(), secs = (2.2 + 1.4 * petalRnd.NextDouble()) * Math.Clamp(h / 60, 1, 2.2);
                bool still = st is "ocean" or "terminal" or "lava" or "coffee" or "pixel", up = st is "ocean" or "lava" or "coffee"; if (still) drift *= up ? 0.4 : 0;
                var rot = new RotateTransform(still ? 0 : petalRnd.Next(360), 3.5, 0); p.RenderTransform = rot;
                Canvas.SetLeft(p, x); Canvas.SetTop(p, up ? h + 8 : -14); petals.Children.Add(p);
                var begin = TimeSpan.FromMilliseconds(i * 260 + petalRnd.Next(120));
                DoubleAnimation A(double from, double to) { var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(secs)) { BeginTime = begin }; Timeline.SetDesiredFrameRate(a, 24); return a; }
                var fall = up ? A(h + 8, -10) : A(-14, h + 6); fall.Completed += (s, e) => petals.Children.Remove(p);
                p.BeginAnimation(Canvas.TopProperty, fall);
                p.BeginAnimation(Canvas.LeftProperty, A(x, x - drift));
                if (!still) rot.BeginAnimation(RotateTransform.AngleProperty, A(rot.Angle, rot.Angle + 200 + petalRnd.Next(160)));
            }
        }
        FrameworkElement statusView, statusXView, compactView, expandedView, notifView, osdView, batteryView, timerView, timerXView, transferView;
        readonly Dictionary<string, FrameworkElement> views = new Dictionary<string, FrameworkElement>();
        // ses / parlaklik gostergesi
        TextBlock osdGlyph, osdText;
        Border osdTrack, osdFill;
        float lastVol = -2; bool lastMute; int lastBright = -2; int tickNo; bool brightBusy;
        DateTime osdUntil = DateTime.MinValue;
        // pil
        Border batFill; TextBlock batTitle, batPct;
        bool? lastCharging; int lowWarned = 101;
        DateTime batUntil = DateTime.MinValue;
        // zamanlayici
        TextBlock tLabel, tTime, txLabel, txTime, txPause;
        FrameworkElement txAdd;
        Border txTrack, txFill;
        Border cArt, eArt, eTrack, eFill, nIconBox;
        TextBlock cText, eSource, eTitle, eArtist, ePos, eDur, ePlay, nApp, nTitle, nBody;
        Grid eProgress;
        Image nIcon;
        readonly List<Rectangle> eqBars = new List<Rectangle>();

        MediaInfo cur;
        DateTime pausedAt = DateTime.MinValue;
        NotificationInfo note;
        DateTime noteUntil;
        readonly Queue<NotificationInfo> queue = new Queue<NotificationInfo>();
        bool hovering, fullscreen;
        string lastLoggedError;
        string state = "";

        public IslandWindow(Func<string, ImageSource> icon)
        {
            this.icon = icon;
            Title = "FloatingDockIsland";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Width = WinW; Height = WinH;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            Content = BuildUi();
            Place();
            Top = 0;

            SourceInitialized += (s, e) => { hwnd = new WindowInteropHelper(this).Handle; Glass.NoActivate(hwnd); };
            Loaded += async (s, e) =>
            {
                Hub.MediaChanged += m => Dispatcher.BeginInvoke(new Action(() => OnMedia(m)));
                if (!Program.Demo) try { await media.StartAsync(); } catch { }
                StartNotificationPolling();
            };
            // eski tip tepsi balonlari (Shell_NotifyIcon NIF_INFO): artik Windows degil biz gosteriyoruz
            Tray.Balloon += b => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (string.IsNullOrWhiteSpace(b.Title) && string.IsNullOrWhiteSpace(b.Info)) return;
                Enqueue(new NotificationInfo
                {
                    Title = string.IsNullOrWhiteSpace(b.Title) ? b.Info : b.Title,
                    Body = string.IsNullOrWhiteSpace(b.Title) ? "" : b.Info,
                    AppName = b.NotifyIcon?.Title?.Split('\n')[0] ?? Dil.T("Bildirim"),
                    Image = b.NotifyIcon?.Icon ?? b.Icon,
                    OnClick = () => { try { b.Click(); } catch { } }
                });
            }));
            // hava durumu: yagis yaklasiyor (rahatsiz etme acikken yalniz gecmise yazilir)
            Weather.RainAlert += (title, text) => Dispatcher.BeginInvoke(new Action(() =>
                Enqueue(new NotificationInfo { Title = title, Body = text, AppName = Dil.T("Hava durumu"), Glyph = "" })));
            // dock'taki Spotify ikonunda tekerlek: yalniz o uygulamanin sesi
            Hub.AppVolumeShown += (app, v) => Dispatcher.BeginInvoke(new Action(() =>
                ShowOsd(v <= 0.001f ? "" : "", v, app + " " + Dil.Pct((int)Math.Round(v * 100)))));
            Hub.PhoneNote += n => Dispatcher.BeginInvoke(new Action(() => Enqueue(n)));
            Hub.NoteDismissed += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                // telefon mesajlarinin hepsi panelde: kapsulde sirada bekleyenleri de birak
                var rest = queue.Where(q => !(q.AppId ?? "").StartsWith("fdphone:")).ToList(); queue.Clear(); foreach (var q in rest) queue.Enqueue(q);
                if (note == null) return; note = null; NextNote(); ApplyState();
            }));
            Hub.ToastShown += n => Dispatcher.BeginInvoke(new Action(() =>
            {
                queue.Enqueue(n);
                if (note == null) NextNote();
                ApplyState();
            }));
            IslandTimer.Changed += () => { UpdateTimer(); ApplyState(); };
            IslandTimer.Finished += () =>
            {
                if (Pomodoro.On)
                {
                    try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
                    var (title, body) = Pomodoro.Next();
                    ShowLocal(new NotificationInfo { Title = title, Body = body, AppName = "Pomodoro", Glyph = "\uE916" }, 8);
                    return;
                }
                var label = Pomodoro.LastLabel;
                try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
                ShowLocal(new NotificationInfo { Title = Dil.T("Süre doldu"), Body = label, AppName = Dil.T("Zamanlayıcı"), Glyph = "" }, 10);
            };

            PhoneSync.Changed += () => Dispatcher.BeginInvoke(new Action(OnPhone));
            Sensors.Changed += () => Dispatcher.BeginInvoke(new Action(UpdateStatus));
            Settings.Current.Changed += () => Dispatcher.BeginInvoke(new Action(() => { ApplyLook(); UpdateStatus(); Place(true); ApplyState(); }));
            Weather.Changed += () => Dispatcher.BeginInvoke(new Action(UpdateStatus));
            Perf.Timer(() => 1000 / Perf.IslandPerSecond, Tick);
            ApplyState();
        }

        // ---------------- Arayuz ----------------
        UIElement BuildUi()
        {
            pill = new Border
            {
                Background = Brushes.Transparent, // zemin ve golge pillBack'te: icerik oynarken (ses dalgasi) golge yeniden hesaplanmasin
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 8, 0, 0),
                Width = 0, Height = 0, Opacity = 0
            };
            pillBack = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(252, 0x15, 0x18, 0x1C)),
                BorderBrush = Theme.OnDark(26), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20),
                Effect = Perf.Saver ? null : Shade
            };
            pillCache = new Grid { IsHitTestVisible = false, Children = { pillBack }, CacheMode = Perf.Cache(this) };
            pill.RenderTransform = pillShift;
            pill.PreviewMouseLeftButtonDown += (s, e) => { Native.GetCursorPos(out pressAt); pressed = true; };
            pill.PreviewMouseMove += OnDragMove;
            pill.PreviewMouseLeftButtonUp += (s, e) => { pressed = false; if (dragging) { e.Handled = true; EndDrag(); } }; // surukleme tiklama sayilmasin
            pill.LostMouseCapture += (s, e) => EndDrag();
            pill.MouseLeftButtonUp += (s, e) => { if (!Settings.Current.GlassPanel || dragging || (DateTime.Now - recPress).TotalMilliseconds < 1500 || state is not ("status" or "statusx")) return; e.Handled = true; OpenPanel(); };
            var menu = new System.Windows.Controls.ContextMenu();
            var center = new MenuItem { Header = Dil.T("Adayı ortaya al") };
            center.Click += (s, e) => { Settings.Current.IslandX = 0.5; Settings.Current.SaveQuiet(); Place(); };
            menu.Items.Add(center);
            var opts = new MenuItem { Header = Dil.T("Üst kapsül ayarları…") };
            opts.Click += (s, e) => PersonalizationCenter.Open("ust");
            var panel = new MenuItem { Header = Dil.T("Denetim ekranı") }; panel.Click += (s, e) => Dispatcher.BeginInvoke(new Action(OpenPanel), DispatcherPriority.ApplicationIdle); menu.Items.Add(panel);
            var pomo = new MenuItem();
            pomo.Click += (s, e) => { if (Pomodoro.On) IslandTimer.Stop(); else Pomodoro.Start(); };
            menu.Opened += (s, e) => pomo.Header = Pomodoro.On ? Dil.T("Pomodoro'yu bitir") : Dil.F("Pomodoro başlat ({0} dk)", Settings.Current.PomoWork);
            var colorItem = new MenuItem { Header = Dil.T("Renk seçici") };
            colorItem.Click += (s, e) => Dispatcher.BeginInvoke(new Action(ColorPicker.Start), DispatcherPriority.ApplicationIdle); // menu kapansin, goruntuye girmesin
            var petItem = new MenuItem(); petItem.Click += (s, e) => { Settings.Current.Pet = !Settings.Current.Pet; Settings.Current.Save(); };
            var recItem = new MenuItem(); recItem.Click += (s, e) => Dispatcher.BeginInvoke(new Action(Recorder.Toggle), DispatcherPriority.ApplicationIdle); menu.Opened += (s, e) => recItem.Header = Recorder.Busy ? Dil.T("Ekran kaydını durdur") : Dil.T("Ekran kaydı");
            menu.Opened += (s, e) => petItem.Header = Settings.Current.Pet ? Dil.T("Surat yukarıda kalsın") : Dil.T("Suratı dock'a sal");
            var calm = new MenuItem { Header = Dil.T("Sakin mod"), IsCheckable = true, ToolTip = Dil.T("Küçük haberler susar; mesajlar, alarm ve kamera uyarısı kalır") };
            calm.Click += (s, e) => { Settings.Current.CalmMode = calm.IsChecked; Settings.Current.Save(); };
            menu.Opened += (s, e) => calm.IsChecked = Settings.Current.CalmMode;
            menu.Items.Insert(0, calm); menu.Items.Insert(0, petItem); menu.Items.Insert(0, pomo); menu.Items.Insert(1, recItem); menu.Items.Insert(2, colorItem); menu.Items.Insert(5, new Separator());
            menu.Items.Add(opts);
            pill.ContextMenu = menu;
            pill.MouseEnter += (s, e) => { if (!hovering) hoverAt = DateTime.Now; if (!hovering && !edge && state == "line") { restHoverAt = DateTime.Now; restDwell = 600; } hovering = true; ApplyState(); Petals(); };
            // suratla oynamak: tikla = durt (cok durtersen kizar), cift tikla = basi doner
            pill.MouseLeftButtonUp += (s, e) => { if (state != "line" || eyes == null || dragging) return; e.Handled = true; eyes.Poke(); restHoverAt = DateTime.Now; restDwell = 1600; };
            // cift tiklama: ucuncu tik gelmezse; ust uste hizli tiklamak durtmek sayilir
            pill.MouseLeftButtonDown += (s, e) =>
            {
                if (state != "line" || eyes == null) return;
                dizzyWait?.Stop();
                var now = DateTime.Now; var before = lastDowns.Count >= 2 ? lastDowns[^2] : DateTime.MinValue;
                lastDowns.Add(now); if (lastDowns.Count > 4) lastDowns.RemoveAt(0);
                // cift tik ancak oncesinde tiklama yoksa: hizli hizli durtmenin son iki tiki sayilmaz
                if (e.ClickCount != 2 || (now - before).TotalMilliseconds < 900) return;
                dizzyWait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(360) };
                dizzyWait.Tick += (s2, e2) => { dizzyWait.Stop(); if (eyes == null) return; eyes.Dizzy(); restHoverAt = DateTime.Now; restDwell = 2400; };
                dizzyWait.Start();
            };
            pill.MouseLeave += (s, e) => { hovering = false; ApplyState(); };

            var host = new Grid { ClipToBounds = true }; // hapin kendisi kirpilmaz: golgesi koselerde kesilmesin
            compactView = BuildCompact();
            expandedView = BuildExpanded();
            notifView = BuildNotif();
            osdView = BuildOsd();
            batteryView = BuildBattery();
            timerView = BuildTimer();
            timerXView = BuildTimerExpanded();
            transferView = BuildTransfer(); views["transfer"] = transferView;
            statusView = BuildStatus(); statusXView = BuildStatusExpanded();
            views["status"] = statusView; views["statusx"] = statusXView;
            views["line"] = restView;
            views["compact"] = compactView; views["expanded"] = expandedView; views["notif"] = notifView;
            views["osd"] = osdView; views["battery"] = batteryView; views["timer"] = timerView; views["timerx"] = timerXView; views["timermini"] = BuildTimerMini();
            BuildExtras(host);
            foreach (var v in views.Values) { host.Children.Add(v); v.Visibility = Visibility.Collapsed; v.Opacity = 0; }
            host.Margin = new Thickness(1); // kenar cizgisi kadar
            pill.Child = new Grid { Children = { halo, pillCache, orbit, petals, host, privDot, badge } };
            BuildDots();
            return new Grid { Children = { dotLayer, pill } };
        }

        // ---------------- Akilli kapsul: dosya aktarimi, telefon sarji, muzik dalgasi ----------------
        TextBlock trName, trPct, trGlyph; Border trFill;
        const double TrackW = 300;
        bool phoneCharging, phoneSeen;

        FrameworkElement BuildTransfer()
        {
            var g = new Grid { Width = 340, Height = 58, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Cursor = System.Windows.Input.Cursors.Hand };
            var sp = new StackPanel { Margin = new Thickness(20, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center };
            var top = new DockPanel();
            trPct = Text(12.5, Brushes.White); trPct.FontWeight = Theme.Bold; DockPanel.SetDock(trPct, Dock.Right); top.Children.Add(trPct);
            System.Windows.Documents.Typography.SetNumeralAlignment(trPct, FontNumeralAlignment.Tabular);
            trGlyph = new TextBlock { FontFamily = IconFont, FontSize = 13, Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }; top.Children.Add(trGlyph);
            trName = Text(12.5, Brushes.White); trName.Margin = new Thickness(0, 0, 10, 0); top.Children.Add(trName);
            sp.Children.Add(top);
            trFill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Brush(DefaultAccent), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            sp.Children.Add(new Border { Height = 4, Width = TrackW, CornerRadius = new CornerRadius(2), Background = Theme.OnDark(40), Margin = new Thickness(0, 8, 0, 0), Child = trFill });
            g.Children.Add(sp);
            g.MouseLeftButtonUp += (s, e) => DockManager.Main?.BarOpen("phone", null);
            return g;
        }

        void OnPhone()
        {
            var t = PhoneSync.Transfer;
            if (t != null)
            {
                trName.Text = t.Value.name; trGlyph.Text = t.Value.incoming ? "\uE896" : "\uE898";
                trPct.Text = Dil.Pct((int)Math.Round(100 * Math.Clamp(t.Value.progress, 0, 1)));
                trFill.Width = TrackW * Math.Clamp(t.Value.progress, 0, 1);
            }
            bool ch = PhoneSync.Connected && PhoneSync.Charging;
            if (phoneSeen && ch && !phoneCharging && PhoneSync.Battery >= 0 && Settings.Current.TopSmart && !Settings.Current.DoNotDisturb && !Settings.Current.CalmMode)
            {
                ShowBattery(PhoneSync.Battery, true, 4);
                batTitle.Text = Dil.T("Telefon şarj oluyor");
            }
            if (PhoneSync.Connected && PhoneSync.Battery >= 0) { phoneSeen = true; phoneCharging = ch; } else if (!PhoneSync.Connected) phoneSeen = false;
            ApplyState();
        }

        /// <summary>Muzik calarken durum kapsulunun basinda kapagin renginde kucuk dalga (animasyonu kesilmesin diye hep ayni oge).</summary>
        StackPanel wave;
        string waveFor;
        StackPanel Wave()
        {
            if (wave != null) return wave;
            waveFor = Settings.Current.PerfMode + CapsuleStyle.Now;
            wave = new StackPanel { Orientation = Orientation.Horizontal, Height = 14, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            waveOn = false; // Moving() gorununce baslatir
            for (int i = 0; i < 4; i++)
            {
                var r = new Rectangle { Width = 2.5, Height = 8, RadiusX = 1.2, RadiusY = 1.2, Fill = CapsuleStyle.WaveBrush(CapsuleStyle.Now) ?? accent, Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center };
                wave.Children.Add(r);
            }
            return wave;
        }

        // ---------------- Durum kapsulu: CPU sicakligi, CPU, RAM ----------------
        StackPanel statusRow;
        string statusText = "";
        bool edge; // cizgideyken fare ust kenara degdi
        static readonly Color Hot = Color.FromRgb(0xFF, 0x8A, 0x6B);

        /// <summary>Ustune gelince acilan ince serit.</summary>
        const double StripH = 46;
        readonly StackPanel meters = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock stripTask, stripSet; string stripSig = ""; int stripCount;

        void UpdateStrip()
        {
            var l = new List<(string label, double pct, string value, bool hot, string tip)>();
            var heavy = HeavyApp.Name == null ? Dil.T("Yoran uygulama yok, bilgisayar rahat") : Dil.F("En çok yoran: {0}  %{1}", HeavyApp.Name, HeavyApp.Percent);
            l.Add(("CPU", Sensors.Cpu, Dil.Pct(Sensors.Cpu), Sensors.Cpu >= 90, heavy));
            l.Add(("RAM", Sensors.Ram, Dil.Pct(Sensors.Ram), Sensors.Ram >= 92, Dil.F("Bellek: {0} / {1} GB", Sensors.RamUsedGb.ToString("0.0"), Math.Round(Sensors.RamTotalGb))));
            if (Sensors.CpuTemp is { } t) l.Add((Dil.T("CPU ısı"), t, Deg(t), IsHot, Dil.F("Kaynak: {0}", Sensors.Source)));
            if (Sensors.GpuTemp is { } g) l.Add((Dil.T("GPU ısı"), g, Deg(g), g >= Settings.Current.TopHot, Dil.T("Ekran kartı sıcaklığı")));
            if (PhoneSync.Connected && PhoneSync.Battery >= 0) l.Add((Dil.T("Telefon"), PhoneSync.Battery, Dil.Pct(PhoneSync.Battery), PhoneSync.Battery <= 15 && !PhoneSync.Charging, PhoneSync.Charging ? Dil.T("Telefon şarj oluyor") : Dil.T("Telefonun pili")));
            var sig = CapsuleStyle.Now + string.Join("|", l); if (sig == stripSig) return;
            stripSig = sig; CapsuleStyle.Meters(meters, CapsuleStyle.Now, l); stripTask.Foreground = stripSet.Foreground = CapsuleStyle.InkOf(CapsuleStyle.Now);
            if (stripCount != l.Count) { stripCount = l.Count; if (state == "statusx") state = ""; } // genislik yeniden hesaplansin
        }

        static bool IsHot => Sensors.CpuTemp >= Settings.Current.TopHot;
        static string Deg(double? v) => v == null ? "—" : Math.Round(v.Value) + "°";

        FrameworkElement BuildStatus() => statusRow = new StackPanel
        { Orientation = Orientation.Horizontal, Height = 34, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };

        public static readonly string[] PartKeys = { "cpu", "ram", "gpu", "net", "weather", "phone", "clock", "text" };

        /// <summary>Bolumlerin sirasi: kullanicinin sirasi, sonra yeni eklenenler.</summary>
        public static List<string> Order() => Settings.Current.TopOrder.Where(k => PartKeys.Contains(k)).Concat(PartKeys).Distinct().ToList();

        /// <summary>Acik bolumler: (anahtar, etiket, deger, uyari). Okunamayan bolum cizilmez; sample: onizlemede ornek degerle gosterilir.</summary>
        public static List<(string key, string label, string value, bool hot)> StatusParts(bool sample = false)
        {
            var s = Settings.Current;
            var l = new List<(string, string, string, bool)>();
            foreach (var k in Order())
                switch (k)
                {
                    case "cpu":
                        double? t = Sensors.CpuTemp ?? (sample ? 54 : null);
                        bool temp = s.TopTemp && t != null;
                        if (temp) l.Add((k, "CPU", Deg(t), t >= s.TopHot));
                        if (s.TopCpu) l.Add((k, temp ? "" : "CPU", Dil.Pct(Sensors.Cpu), false));
                        break;
                    case "ram": if (s.TopRam) l.Add((k, "RAM", Dil.Pct(Sensors.Ram), false)); break;
                    case "gpu":
                        double? g = Sensors.GpuTemp ?? (sample ? 48 : null);
                        if (s.TopGpu && g != null) l.Add((k, "GPU", Deg(g), g >= s.TopHot)); break;
                    case "net": if (s.TopNet) l.Add((k, "↓", Sensors.Speed(Sensors.NetDown), false)); break;
                    case "weather":
                        if (s.TopWeather && (sample || Weather.Current != null)) l.Add((k, Dil.T("Hava"), Weather.Current != null ? Weather.Temp(Weather.Current.Temp) : "12°", false)); break;
                    case "phone":
                        if (s.TopPhone && (sample || PhoneSync.Connected && PhoneSync.Battery >= 0)) l.Add((k, Dil.T("Telefon"), Dil.Pct((PhoneSync.Connected && PhoneSync.Battery >= 0 ? PhoneSync.Battery : 76)), false)); break;
                    case "clock": if (s.TopClock) l.Add((k, "", DateTime.Now.ToString("HH:mm"), false)); break;
                    case "text": if (!string.IsNullOrWhiteSpace(s.TopText)) l.Add((k, "", s.TopText.Trim(), false)); break;
                }
            return l;
        }

        /// <summary>Kapsulun zemin rengi (yazi hep beyaz: hepsi koyu).</summary>
        public static Color Fill()
        {
            var dark = Color.FromRgb(0x15, 0x18, 0x1C);
            switch (Settings.Current.TopColor)
            {
                case "black": return Color.FromRgb(0x05, 0x06, 0x07);
                case "navy": return Color.FromRgb(0x14, 0x1D, 0x42);
                case "accent": { var a = Theme.Accent; double k = 0.30; return Color.FromRgb((byte)(dark.R * (1 - k) + a.R * k), (byte)(dark.G * (1 - k) + a.G * k), (byte)(dark.B * (1 - k) + a.B * k)); }
                default: return dark;
            }
        }

        double statusScale = 1;
        static readonly System.Windows.Media.Effects.Effect Shade = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.32, Color = Colors.Black };

        /// <summary>Ayar degisince rengi, golgeyi ve boyutu yeniden kur.</summary>
        void ApplyLook()
        {
            if (wave != null && waveFor != Settings.Current.PerfMode + CapsuleStyle.Now) { wave.Children.Clear(); wave = null; statusText = ""; }
            if (state == "status" || state == "line") state = ""; // olculer yeniden hesaplansin
        }

        void UpdateStatus()
        {
            var parts = StatusParts();
            bool playing = Settings.Current.TopSmart && cur?.Playing == true;
            var sig = string.Join("|", parts) + playing + CapsuleStyle.Now;
            if (CapsuleStyle.Now == "pulse")
            {
                CapsuleStyle.Song = playing ? (cur.Title, cur.Artist) : default;
                if (!Settings.Current.PulseEyes) { pulseEye = null; pulseEyeKey = null; } else if (pulseEyeKey != FaceKey("eyes")) { pulseEyeKey = FaceKey("eyes"); pulseEye = new Eyes("eyes"); }
                sig += CapsuleStyle.Song + DateTime.Now.ToString("HH:mm") + pulseEyeKey;
            }
            if (sig != statusText)
            {
                statusText = sig;
                CapsuleStyle.PulseEye = pulseEye; try { CapsuleStyle.Build(statusRow, CapsuleStyle.Now, parts, playing ? Wave() : null); } finally { CapsuleStyle.PulseEye = null; }
                Moving();
            }
            if (state == "statusx") UpdateStrip();
            ApplyState();
        }

        FrameworkElement BuildStatusExpanded()
        {
            // tek sira: halkalar + iki kucuk dugme (eskiden 290x160'lik kutuydu, yazinin ustunu kapatiyordu)
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Height = StripH - 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(13, 0, 6, 0) };
            sp.Children.Add(meters);
            var tm = IconButton("\uE9D9", 14, () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch { } }, out stripTask);
            tm.ToolTip = Dil.T("Görev Yöneticisi"); tm.Margin = new Thickness(8, 0, 0, 0); tm.Width = 30; tm.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(tm);
            var st = IconButton("\uE713", 14, () => PersonalizationCenter.Open("ust"), out stripSet);
            st.ToolTip = Dil.T("Kapsül ayarları"); st.Margin = new Thickness(0); st.Width = 30; st.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(st);
            return sp;
        }

        /// <summary>Cizgideyken fareyi ust kenara goturunce kapsul geri gelir.</summary>
        Eyes eyes; string eyesKind;
        /// <summary>Surat varken ustune gelince kapsul hemen acilmaz: durtebilesin diye biraz bekler.</summary>
        DateTime restHoverAt, hoverAt; double restDwell = 600;
        System.Windows.Threading.DispatcherTimer dizzyWait;
        readonly List<DateTime> lastDowns = new List<DateTime>();
        bool FaceHold() => state == "line" && eyes != null && !dragging && Settings.Current.TopShrink && (hovering || edge)
            && (DateTime.Now - restHoverAt).TotalMilliseconds < restDwell && DockWindow.AnyMaximized(Screens.Primary);
        readonly Grid restView = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        void CheckEdge()
        {
            Native.GetCursorPos(out var c);
            double k = VisualTreeHelper.GetDpi(this).DpiScaleX, dx = Math.Abs(c.x / k - (Left + WinW / 2 + pillShift.X));
            if (state == "line")
            {
                var (ew, eh, et) = Eyes.Size(Eyes.Now);
                bool was = edge;
                edge = c.y >= 0 && c.y <= (eh + et + 4) * k && dx < ew / 2 + 6;
                if (edge && !was) restHoverAt = DateTime.Now;
                if (eyes != null) eyes.Tick((Left + WinW / 2 + pillShift.X) * k, (et + eh / 2) * k, c.x, c.y, cur?.Playing == true);
            }
            else if (state == "status" && pulseEye != null && pulseEye.IsVisible && PresentationSource.FromVisual(pulseEye) != null) { var at = pulseEye.PointToScreen(new Point(26, 9)); pulseEye.Tick(at.X, at.Y, c.x, c.y, cur?.Playing == true); }
            if (state != "line" && edge) edge = c.y >= 0 && c.y <= 52 * k && dx < pillW / 2 + 24;
        }

        // ---------------- Yatay konum: adayi tutup saga sola surukle ----------------
        readonly TranslateTransform pillShift = new TranslateTransform();
        Native.POINT pressAt;
        bool pressed, dragging;
        double grab, pillW = 330, placedFor;

        /// <summary>Pencereyi kayitli konuma yerlestirir; hap genisleyince ekrandan tasmasin diye pencere icinde kaydirilir.</summary>
        void Place(bool animate = false)
        {
            double sw = placedFor = SystemParameters.PrimaryScreenWidth;
            double x = Math.Clamp(Settings.Current.IslandX, 0, 1) * sw;
            x = Math.Clamp(x, 133, Math.Max(133, sw - 133)); // en dar hap (250) + 8 pay
            Left = Math.Round(x - WinW / 2);
            double half = pillW / 2 + 8, to = Math.Clamp(x, half, Math.Max(half, sw - half)) - x;
            pillShift.BeginAnimation(TranslateTransform.XProperty, null);
            if (animate && Theme.Motion)
                pillShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(pillShift.X, to, TimeSpan.FromMilliseconds(260))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
            pillShift.X = to;
        }

        void OpenPanel()
        {
            double k = VisualTreeHelper.GetDpi(this).DpiScaleX; FloatingDock.GlassPanel.Toggle(Screens.Primary, (Left + WinW / 2 + pillShift.X) * k, cur, new Rect(0, pill.Margin.Top, Math.Max(60, pill.ActualWidth), Math.Max(24, pill.ActualHeight))); hovering = false; ApplyState();
        }
        void OnDragMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { pressed = false; return; }
            if (!pressed) return;
            Native.GetCursorPos(out var c);
            double k = VisualTreeHelper.GetDpi(this).DpiScaleX, sw = SystemParameters.PrimaryScreenWidth;
            if (!dragging)
            {
                if (Settings.Current.GlassPanel && c.y - pressAt.y > 20 * k && c.y - pressAt.y > Math.Abs(c.x - pressAt.x)) { pressed = false; OpenPanel(); return; } // telefondaki gibi asagi cek
                if (Math.Abs(c.x - pressAt.x) < 6 * k) return;
                dragging = true;
                // acik ada suruklenirken kuculur; imlec kucuk hapin ustunde kalsin
                grab = Math.Clamp(pressAt.x / k - (Left + WinW / 2 + pillShift.X), -110, 110);
                pill.CaptureMouse();
                ApplyState();
            }
            double x = Math.Clamp(c.x / k - grab, pillW / 2 + 8, Math.Max(pillW / 2 + 8, sw - pillW / 2 - 8));
            if (Math.Abs(x - sw / 2) < 14) x = sw / 2; // ortaya yapis
            Settings.Current.IslandX = x / sw;
            Place();
            e.Handled = true;
        }

        void EndDrag()
        {
            if (!dragging) return;
            dragging = pressed = false;
            if (pill.IsMouseCaptured) pill.ReleaseMouseCapture();
            Settings.Current.SaveQuiet();
            hovering = pill.IsMouseOver;
            ApplyState();
        }

        FrameworkElement BuildCompact()
        {
            var g = new Grid { Width = 330, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            cArt = ArtBox(26, 7);
            cArt.Margin = new Thickness(7, 0, 0, 0);
            g.Children.Add(cArt);

            cText = Text(12.5, Brushes.White);
            cText.Margin = new Thickness(10, 0, 8, 0);
            Grid.SetColumn(cText, 1);
            g.Children.Add(cText);

            var eq = new StackPanel { Orientation = Orientation.Horizontal, Height = 16, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            foreach (var _ in new[] { 0, 1, 2, 3 })
            {
                var r = new Rectangle { Width = 3, Height = 4, RadiusX = 1.5, RadiusY = 1.5, Fill = accent, Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Bottom };
                eqBars.Add(r);
                eq.Children.Add(r);
            }
            Grid.SetColumn(eq, 2);
            g.Children.Add(eq);
            return g;
        }

        FrameworkElement BuildExpanded()
        {
            var g = new Grid { Width = 430, Height = 140, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());

            eArt = ArtBox(84, 16);
            eArt.Margin = new Thickness(18, 0, 0, 0);
            g.Children.Add(eArt);

            var right = new StackPanel { Margin = new Thickness(16, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center };
            eSource = Text(11, Dim);
            eTitle = Text(15, Brushes.White); eTitle.FontWeight = FontWeights.SemiBold; eTitle.Margin = new Thickness(0, 1, 0, 0);
            eArtist = Text(12, Dim);
            right.Children.Add(eSource);
            right.Children.Add(eTitle);
            right.Children.Add(eArtist);

            eProgress = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            eProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            eProgress.ColumnDefinitions.Add(new ColumnDefinition());
            eProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            ePos = Text(10.5, Dim); ePos.HorizontalAlignment = HorizontalAlignment.Left;
            eDur = Text(10.5, Dim); eDur.HorizontalAlignment = HorizontalAlignment.Right;
            eTrack = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.OnDark(40), VerticalAlignment = VerticalAlignment.Center };
            eFill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            eTrack.Child = eFill;
            Grid.SetColumn(eTrack, 1); Grid.SetColumn(eDur, 2);
            eProgress.Children.Add(ePos); eProgress.Children.Add(eTrack); eProgress.Children.Add(eDur);
            right.Children.Add(eProgress);

            var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            controls.Children.Add(IconButton("", 14, () => media.Prev(), out _));
            controls.Children.Add(IconButton("", 18, () => media.PlayPause(), out ePlay));
            controls.Children.Add(IconButton("", 14, () => media.Next(), out _));
            right.Children.Add(controls);

            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            // kapaga ya da sarki adina tikla: buyuk oynatici paneli
            foreach (var el in new FrameworkElement[] { eArt, eTitle, eArtist, eSource })
            {
                el.Cursor = System.Windows.Input.Cursors.Hand;
                el.ToolTip = Dil.T("Oynatıcıyı aç");
                el.MouseLeftButtonUp += (s, e) => { e.Handled = true; Hub.OpenPlayer?.Invoke(); };
            }
            return g;
        }

        TextBlock nNow;
        FrameworkElement BuildNotif()
        {
            var g = new Grid { Width = 430, Height = 86, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());

            nIconBox = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(Theme.RadiusLg), Background = Theme.OnDark(18), Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            nIcon = new Image { Width = 30, Height = 30 };
            RenderOptions.SetBitmapScalingMode(nIcon, BitmapScalingMode.HighQuality);
            nIconBox.Child = nIcon;
            g.Children.Add(nIconBox);

            var right = new StackPanel { Margin = new Thickness(14, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center };
            var head = new DockPanel();
            nNow = Text(11, Dim); nNow.Text = Dil.T("şimdi");
            DockPanel.SetDock(nNow, Dock.Right);
            head.Children.Add(nNow);
            nApp = Text(11, Dim);
            head.Children.Add(nApp);
            nTitle = Text(13.5, Brushes.White); nTitle.FontWeight = FontWeights.SemiBold; nTitle.Margin = new Thickness(0, 1, 0, 0);
            nBody = Text(12, Theme.OnDark(190));
            nBody.TextWrapping = TextWrapping.Wrap; nBody.MaxHeight = 34;
            right.Children.Add(head); right.Children.Add(nTitle); right.Children.Add(nBody);
            Grid.SetColumn(right, 1);
            g.Children.Add(right);

            g.MouseLeftButtonUp += (s, e) => { var click = note?.OnClick; note = null; click?.Invoke(); NextNote(); ApplyState(); };
            return g;
        }

        // ---- ses / parlaklik gostergesi ----
        FrameworkElement BuildOsd()
        {
            var g = new Grid { Width = 300, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            osdGlyph = new TextBlock { FontFamily = IconFont, FontSize = 16, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            g.Children.Add(osdGlyph);
            osdTrack = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.OnDark(40), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            osdFill = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Brush(DefaultAccent), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            osdTrack.Child = osdFill;
            Grid.SetColumn(osdTrack, 1); g.Children.Add(osdTrack);
            osdText = Text(12.5, Brushes.White);
            osdText.HorizontalAlignment = HorizontalAlignment.Center;
            System.Windows.Documents.Typography.SetNumeralAlignment(osdText, FontNumeralAlignment.Tabular);
            Grid.SetColumn(osdText, 2); g.Children.Add(osdText);
            return g;
        }

        void ShowOsd(string glyph, double value, string text)
        {
            osdGlyph.Text = glyph;
            osdText.Text = text;
            void Size()
            {
                double w = Math.Max(0, osdTrack.ActualWidth * Math.Clamp(value, 0, 1));
                osdFill.BeginAnimation(WidthProperty, new DoubleAnimation(w, TimeSpan.FromMilliseconds(120)));
            }
            if (osdTrack.ActualWidth > 0) Size();
            else Dispatcher.BeginInvoke(new Action(Size), DispatcherPriority.Loaded);
            osdUntil = DateTime.Now.AddMilliseconds(1600);
            ApplyState();
        }

        static string VolumeGlyph(float v, bool muted) => muted || v <= 0.001f ? "" : v < 0.34f ? "" : v < 0.67f ? "" : "";

        // ---- pil ----
        FrameworkElement BuildBattery()
        {
            var g = new Grid { Width = 300, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            // cizilmis pil: govde + uc + dolan ic kisim
            var body = new Grid { Width = 34, Height = 17, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            body.ColumnDefinitions.Add(new ColumnDefinition());
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
            var shell = new Border { CornerRadius = new CornerRadius(4), BorderBrush = Theme.OnDark(150), BorderThickness = new Thickness(1.4), Padding = new Thickness(2) };
            batFill = new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Background = Theme.Brush(Color.FromRgb(0x5E, 0xD6, 0x8C)) };
            shell.Child = batFill;
            body.Children.Add(shell);
            var nub = new Border { Width = 2, Height = 6, CornerRadius = new CornerRadius(0, 1.5, 1.5, 0), Background = Theme.OnDark(150), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0.5, 0, 0, 0) };
            Grid.SetColumn(nub, 1); body.Children.Add(nub);
            g.Children.Add(body);
            batTitle = Text(13, Brushes.White);
            batTitle.FontWeight = FontWeights.SemiBold;
            batTitle.Margin = new Thickness(12, 0, 8, 0);
            Grid.SetColumn(batTitle, 1); g.Children.Add(batTitle);
            batPct = Text(13, Brushes.White);
            batPct.Margin = new Thickness(0, 0, 18, 0);
            Grid.SetColumn(batPct, 2); g.Children.Add(batPct);
            return g;
        }

        void ShowBattery(int pct, bool charging, double seconds)
        {
            batTitle.Text = charging ? Dil.T("Şarj oluyor") : Dil.T("Pil azaldı");
            batPct.Text = Dil.Pct(pct);
            if (charging) eyes?.Cheer((int)(seconds * 1000) + 4000);
            var color = charging ? Color.FromRgb(0x5E, 0xD6, 0x8C) : pct <= 10 ? Color.FromRgb(0xFF, 0x6B, 0x6B) : Color.FromRgb(0xFF, 0xC8, 0x57);
            batFill.Background = new SolidColorBrush(color);
            batPct.Foreground = new SolidColorBrush(charging ? Colors.White : color);
            double full = 34 - 3 - 2.8 - 4; // govde ic genisligi
            double to = Math.Max(2, full * pct / 100.0);
            // sarjda dolma animasyonu: bostan yuzdeye
            batFill.BeginAnimation(WidthProperty, new DoubleAnimation(charging ? 0 : to, to, TimeSpan.FromMilliseconds(charging ? 900 : 1))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, BeginTime = TimeSpan.FromMilliseconds(250) });
            batUntil = DateTime.Now.AddSeconds(seconds);
            ApplyState();
        }

        void CheckBattery()
        {
            if (!Settings.Current.IslandBattery || !Battery.HasBattery) return;
            bool ch = Battery.Charging;
            int p = Battery.Percent;
            if (p < 0) return;
            if (lastCharging == false && ch) ShowBattery(p, true, 3);
            if (ch) lowWarned = 101; // sarjdayken uyari hakki yenilenir
            else if ((p <= 10 && lowWarned > 10) || (p <= 20 && lowWarned > 20))
            {
                lowWarned = p <= 10 ? 10 : 20;
                if (lastCharging != null) ShowBattery(p, false, 5);
            }
            lastCharging = ch;
        }

        // ---- zamanlayici ----
        FrameworkElement BuildTimer()
        {
            var g = new Grid { Width = 250, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tFace = new Grid { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            g.Children.Add(tFace);
            var ic = tIcon = new TextBlock { Text = "", FontFamily = IconFont, FontSize = 14, Foreground = accent, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            g.Children.Add(ic);
            tLabel = Text(12, Dim); tLabel.Margin = new Thickness(10, 0, 8, 0);
            Grid.SetColumn(tLabel, 1); g.Children.Add(tLabel);
            tTime = Text(14, Brushes.White); tTime.FontWeight = FontWeights.SemiBold; tTime.Margin = new Thickness(0, 0, 16, 0);
            System.Windows.Documents.Typography.SetNumeralAlignment(tTime, FontNumeralAlignment.Tabular);
            Grid.SetColumn(tTime, 2); g.Children.Add(tTime);
            return g;
        }

        // pomodoro: gozluklu surat; tam boy pencerede minik hap
        Grid tFace, tmFace; TextBlock tIcon, tmTime; string tFaceNow; Eyes tEyes, tmEyes; int tBlink;
        FrameworkElement BuildTimerMini()
        {
            var g = new Grid { Width = 122, Height = 28, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -1, 0, 0) };
            tmFace = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 1, 0, 0) }; g.Children.Add(tmFace);
            tmTime = Text(12.5, Brushes.White); tmTime.FontWeight = Theme.Bold; tmTime.HorizontalAlignment = HorizontalAlignment.Right; tmTime.Margin = new Thickness(0, 0, 13, 0);
            System.Windows.Documents.Typography.SetNumeralAlignment(tmTime, FontNumeralAlignment.Tabular);
            g.Children.Add(tmTime);
            return g;
        }

        void TimerFace()
        {
            var m = Pomodoro.On ? (Pomodoro.Resting ? "happy" : "focus") : "normal";
            var key = m + Eyes.Style + Eyes.ThemeKey + Settings.Current.EyeColor;
            if (key != tFaceNow)
            {
                tFaceNow = key; tFace.Children.Clear(); tmFace.Children.Clear();
                tFace.Children.Add(tEyes = new Eyes("face", m, true)); tmEyes = new Eyes("face", m, true); tmFace.Children.Add(new Viewbox { Height = 23, Child = tmEyes, VerticalAlignment = VerticalAlignment.Center });
            }
            tFace.Visibility = Pomodoro.On ? Visibility.Visible : Visibility.Collapsed; tIcon.Visibility = Pomodoro.On ? Visibility.Collapsed : Visibility.Visible;
            int b = (int)IslandTimer.Value.TotalSeconds / 6;
            if (b != tBlink && m != "happy" && !Perf.Saver && !Perf.Away) { tBlink = b; (state == "timermini" ? tmEyes : tEyes).Blink(); }
        }

        FrameworkElement BuildTimerExpanded()
        {
            var g = new Grid { Width = 380, Height = 112, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 8, 0) };
            txLabel = Text(11.5, Dim);
            txTime = Text(34, Brushes.White);
            txTime.FontFamily = Theme.Display;
            txTime.FontWeight = FontWeight.FromOpenTypeWeight(350);
            System.Windows.Documents.Typography.SetNumeralAlignment(txTime, FontNumeralAlignment.Tabular);
            left.Children.Add(txLabel);
            left.Children.Add(txTime);
            txTrack = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.OnDark(40), Margin = new Thickness(0, 6, 0, 0), Width = 170, HorizontalAlignment = HorizontalAlignment.Left };
            txFill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            txTrack.Child = txFill;
            left.Children.Add(txTrack);
            g.Children.Add(left);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
            txAdd = IconButton("+1", 13, IslandTimer.AddMinute, out var addText);
            addText.FontFamily = UiFont; addText.FontWeight = FontWeights.SemiBold;
            ((FrameworkElement)txAdd).ToolTip = Dil.T("1 dakika ekle");
            btns.Children.Add(txAdd);
            btns.Children.Add(IconButton("", 16, IslandTimer.TogglePause, out txPause));
            var stop = IconButton("", 15, IslandTimer.Stop, out _);
            stop.ToolTip = Dil.T("Durdur");
            btns.Children.Add(stop);
            Grid.SetColumn(btns, 1); g.Children.Add(btns);
            return g;
        }

        void UpdateTimer()
        {
            if (!IslandTimer.Active) return;
            var t = IslandFormat(IslandTimer.Value);
            tTime.Text = t; txTime.Text = t; tmTime.Text = t; TimerFace();
            var label = IslandTimer.Label + (IslandTimer.Paused ? Dil.T(" · duraklatıldı") : "");
            tLabel.Text = label; txLabel.Text = Pomodoro.On ? Dil.F("{0} · bugün {1} tur", label, Pomodoro.Today) : label;
            txPause.Text = IslandTimer.Paused ? "" : "";
            bool cd = IslandTimer.Mode == IslandTimer.Kind.Countdown;
            txAdd.Visibility = cd ? Visibility.Visible : Visibility.Collapsed;
            txTrack.Visibility = cd ? Visibility.Visible : Visibility.Collapsed;
            if (cd) txFill.Width = txTrack.Width * IslandTimer.Progress;
        }

        static string IslandFormat(TimeSpan t) => IslandTimer.Format(t);

        static TextBlock Text(double size, Brush fg) => new TextBlock
        {
            FontSize = size, Foreground = fg, FontFamily = UiFont,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
        };

        Border ArtBox(double size, double radius) => new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(radius),
            Background = accent, VerticalAlignment = VerticalAlignment.Center
        };

        FrameworkElement IconButton(string glyph, double size, Action click, out TextBlock tb)
        {
            tb = new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = size, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Width = 40, Height = 30, CornerRadius = new CornerRadius(8), Background = Brushes.Transparent, Child = tb, Margin = new Thickness(4, 0, 4, 0) };
            var st = new ScaleTransform(1, 1);
            b.RenderTransformOrigin = new Point(0.5, 0.5); b.RenderTransform = st;
            b.MouseEnter += (s, e) => b.Background = Theme.OnDark(24);
            b.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; st.ScaleX = st.ScaleY = 1; };
            b.MouseLeftButtonDown += (s, e) => { st.ScaleX = st.ScaleY = 0.88; };
            b.MouseLeftButtonUp += (s, e) => { st.ScaleX = st.ScaleY = 1; click(); };
            return b;
        }

        // ---------------- Durum makinesi ----------------
        void ApplyState()
        {
            // oncelik: bildirim > ses/parlaklik > pil > zamanlayici > medya
            string s;
            var now = DateTime.Now;
            if (fullscreen || GameMode.Active || FloatingDock.GlassPanel.Shown) s = "none";
            else if (ExtraState(true) is string ex1) s = ex1;
            else if (note != null) s = "notif";
            else if (ExtraState(false) is string ex2) s = ex2;
            else if (now < osdUntil) s = "osd";
            else if (now < batUntil) s = "battery";
            else if (FocusState() is string fs) s = fs;
            else if (Settings.Current.TopSmart && PhoneSync.Transfer != null) s = "transfer";
            else if (Recorder.On) s = "rec";
            else if (IslandTimer.Active) s = hovering && !dragging ? "timerx" : Settings.Current.TopShrink && !dragging && DockWindow.AnyMaximized(Screens.Primary) ? "timermini" : "timer";
            else if (!Settings.Current.DockMedia && cur != null && (cur.Playing || hovering || (now - pausedAt).TotalSeconds < 8)) s = hovering && !dragging ? "expanded" : "compact";
            else if (!Settings.Current.TopCapsule || statusRow.Children.Count == 0) s = "none";
            else if (FaceHold()) s = "line";
            else if (hovering && !dragging && (state != "status" || (now - hoverAt).TotalMilliseconds > 450)) s = "statusx"; // sekmelere giderken yanlislikla acilmasin
            else if (hovering && !dragging) s = "status";
            else if (Settings.Current.TopShrink && !hovering && !edge && !dragging && DockWindow.AnyMaximized(Screens.Primary)) s = "line";
            else s = "status";
            bool same = s == state;
            if (same && s != "status") return;
            state = s;
            if (s is "timer" or "timerx" or "timermini") UpdateTimer();

            double w = 0, h = 0, r = 20;
            if (s == "status")
            {
                statusRow.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                // LayoutTransform olcuye dahil: once olceksiz genislik; pencereye sigmayan uzun kapsul biraz kuculur
                double raw = statusRow.DesiredSize.Width / statusScale + 34, k = Math.Min(Math.Clamp(Settings.Current.TopScale / 100.0, 0.7, 1.6), 656 / raw);
                if (Math.Abs(k - statusScale) > 0.005) { statusScale = k; statusRow.LayoutTransform = new ScaleTransform(k, k); }
                w = Math.Ceiling(raw * k) + (badgeOn ? 24 : 0); h = Math.Round(CapsuleStyle.Height(CapsuleStyle.Now) * k); r = Math.Min(h / 2, CapsuleStyle.Radius(CapsuleStyle.Now) * k);
                if (statusRow.RenderTransform is not TranslateTransform bt) statusRow.RenderTransform = bt = new TranslateTransform();
                bt.X = badgeOn ? -10 : 0;
                if (same)
                {
                    // yalniz sayilar degisti: genisligi yumusakca uydur, icerigi yakip sondurme
                    if (Math.Abs(w - pillW) < 1) { Light(s, w, h, r); return; }
                    pillW = w; Place(true); Light(s, w, h, r); Moving();
                    pill.BeginAnimation(WidthProperty, new DoubleAnimation(w, Theme.D(Theme.Normal)) { EasingFunction = Theme.EaseOut });
                    return;
                }
            }
            else if (s == "statusx")
            {
                HeavyApp.Kick(); SetBadge(null);
                UpdateStrip(); state = s;
                statusXView.Visibility = Visibility.Visible;
                statusXView.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                w = Math.Ceiling(statusXView.DesiredSize.Width) + 4; h = StripH; r = Math.Min(StripH / 2, CapsuleStyle.Radius(CapsuleStyle.Now) * StripH / CapsuleStyle.Height(CapsuleStyle.Now));
            }
            else if (s == "line")
            {
                var kind = Eyes.Now;
                if (FaceKey(kind) != eyesKind) { eyesKind = FaceKey(kind); restView.Children.Clear(); eyes = kind == "line" ? null : new Eyes(kind); if (eyes != null) { eyes.Margin = new Thickness(-1, -1, -1, -1); restView.Children.Add(eyes); } }
                (w, h, _) = Eyes.Size(kind); r = h / 2;
            }
            else if (s == "compact") { w = 330; h = 40; r = 20; }
            else if (s == "expanded") { w = 430; h = 140; r = 20; }
            else if (s == "notif") { w = 430; h = 86; r = 18; }
            else if (ExtraSize(s, ref w, ref h, ref r)) { }
            else if (s == "osd" || s == "battery") { w = 300; h = 44; r = 22; }
            else if (s == "transfer") { w = 340; h = 58; r = 18; }
            else if (s == "timer") { w = 250; h = 40; r = 20; }
            else if (s == "timermini") { w = 122; h = 28; r = 14; }
            else if (s == "timerx") { w = 380; h = 112; r = 18; }

            if (w > 0) { pillW = w; Place(true); }
            var dur = TimeSpan.FromMilliseconds(w > 0 ? 300 : 220);
            pillTop = s == "line" ? Eyes.Size(Eyes.Now).top : s == "timermini" ? 1 : 8;
            pill.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(0, pillTop, 0, 0), dur));
            IEasingFunction ease = w > 0 ? new BackEase { Amplitude = s == "line" || s == "status" || s == "statusx" ? 0 : 0.12, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseIn };
            pill.BeginAnimation(WidthProperty, new DoubleAnimation(w, dur) { EasingFunction = ease });
            pill.BeginAnimation(HeightProperty, new DoubleAnimation(h, dur) { EasingFunction = ease });
            pillTargetH = h;
            if (!(s is "status" or "statusx" or "ny" or "nyf" or "nyp")) petals.Children.Clear(); // kuculen kapsulde yaprak kalmasin
            if (s == "status" && !same) Dispatcher.BeginInvoke(new Action(() => Petals(4)), System.Windows.Threading.DispatcherPriority.Background); // kapsul belirince
            pill.BeginAnimation(OpacityProperty, new DoubleAnimation(w > 0 ? 1 : 0, TimeSpan.FromMilliseconds(w > 0 ? 160 : 280)));
            pillBack.CornerRadius = new CornerRadius(r);
            // stil ve saydamlik yalniz kucuk kapsulde: bildirim ve paneller hep koyu ve okunakli
            var shade = Perf.Saver ? null : Shade;
            if (s is "status" or "line" or "statusx")
            {
                var (back, line, width, effect) = CapsuleStyle.Look(CapsuleStyle.Now, shade, s == "statusx");
                if (s == "line" && eyes != null) { var fl = Eyes.Look(); back = fl.back; line = fl.line; width = fl.width; effect = fl.fx ?? shade; }
                if (s != "line" && CapsuleStyle.Lit(CapsuleStyle.Now) && !Perf.Saver) { effect = shade; if (CapsuleStyle.Now == "glow") line = glowLine; else if (CapsuleStyle.Now == "orbit") line = OrbitLine; } // isik ayri katmanda
                pillBack.Background = back; pillBack.BorderBrush = line; pillBack.BorderThickness = new Thickness(s == "line" && eyes == null ? Math.Min(width, 1) : width);
                if (pillBack.Effect != effect) pillBack.Effect = effect;
            }
            else
            {
                var f = Fill();
                pillBack.Background = new SolidColorBrush(Color.FromArgb(252, f.R, f.G, f.B));
                pillBack.BorderBrush = Theme.OnDark(26); pillBack.BorderThickness = new Thickness(1);
                if (pillBack.Effect != shade) pillBack.Effect = shade;
            }
            Light(s, w, h, r);
            pill.IsHitTestVisible = w > 0;

            foreach (var kv in views) Fade(kv.Value, kv.Key == (s is "nyf" or "nyp" ? "ny" : s));
            privDot.Opacity = s is "status" or "line" ? 1 : 0;
            PlaceBadge(s);
            Moving();
        }

        static void Fade(FrameworkElement v, bool on)
        {
            if (on)
            {
                v.Visibility = Visibility.Visible;
                v.BeginAnimation(OpacityProperty, null);
                v.Opacity = 0;
                v.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { BeginTime = TimeSpan.FromMilliseconds(110) });
            }
            else
            {
                v.BeginAnimation(OpacityProperty, null);
                v.Opacity = 0;
                v.Visibility = Visibility.Collapsed;
            }
        }

        void Tick()
        {
            fullscreen = IsForegroundFullscreen();
            Perf.Covered(fullscreen || GameMode.Active);
            if (placedFor != SystemParameters.PrimaryScreenWidth) Place(); // cozunurluk degisti
            if (note != null && !hovering && DateTime.Now > noteUntil) { note = null; NextNote(); }
            UpdateProgress();
            IslandTimer.Tick();
            if (state is "timer" or "timerx" or "timermini") UpdateTimer();
            tickNo++;
            if (Settings.Current.IslandOsd) CheckOsd();
            if (tickNo % (30 * Perf.IslandPerSecond) == 0) Petals(3); // arada bir kendiliginden de
            if (tickNo % Perf.IslandPerSecond == 0) CheckBattery();
            CheckEdge();
            TickExtras();
            if ((Settings.Current.TopClock || CapsuleStyle.Now is "clock" or "pulse") && tickNo % (2 * Perf.IslandPerSecond) == 0) UpdateStatus();
            ApplyState(); UpdateLive();
        }

        /// <summary>Ses (her tik) ve dizustu parlakligi (saniyede bir, arka planda) degisti mi?</summary>
        void CheckOsd()
        {
            // kendi panelimizdeki kaydiriciyla oynaniyorsa gosterge cikmasin
            var fg = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(fg, out uint pid);
            bool ours = pid == (uint)Environment.ProcessId;

            if (Audio.TryRead(out var v, out var m))
            {
                bool changed = lastVol > -2 && (Math.Abs(v - lastVol) > 0.004f || m != lastMute);
                lastVol = v; lastMute = m;
                if (changed && !ours && !fullscreen) ShowOsd(VolumeGlyph(v, m), m ? 0 : v, m ? Dil.T("Sessiz") : ((int)Math.Round(v * 100)).ToString());
            }
            if (tickNo % Perf.IslandPerSecond == 0 && !brightBusy && lastBright != -1)
            {
                brightBusy = true;
                System.Threading.Tasks.Task.Run(Brightness.GetWmi).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
                {
                    brightBusy = false;
                    int b = t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? t.Result : -1;
                    bool changed = lastBright >= 0 && b >= 0 && b != lastBright;
                    lastBright = b; // -1: dizustu ekran yok, bir daha sorma
                    if (changed && !IsOurForeground() && !fullscreen) ShowOsd("", b / 100.0, b.ToString());
                })));
            }
        }

        static bool IsOurForeground()
        {
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out uint pid);
            return pid == (uint)Environment.ProcessId;
        }

        // ---------------- Medya ----------------
        byte[] artNow; bool artSet;
        void OnMedia(MediaInfo m)
        {
            bool wasPlaying = cur != null && cur.Playing;
            if (m != null && wasPlaying && !m.Playing) pausedAt = DateTime.Now;
            cur = m;
            if (m != null)
            {
                cText.Text = string.IsNullOrEmpty(m.Artist) ? m.Title : m.Title + "  ·  " + m.Artist;
                eTitle.Text = m.Title;
                eArtist.Text = m.Artist;
                eSource.Text = FriendlySource(m.SourceId);
                ePlay.Text = m.Playing ? "" : "";

                if (!artSet || !ReferenceEquals(artNow, m.Art)) // sarki ilerledikce kapagi yeniden cozme
                {
                    artSet = true; artNow = m.Art;
                    var img = Decode(m.Art, 168);
                    SetArt(cArt, img, 13);
                    SetArt(eArt, img, 34);
                    var c = img != null ? Dominant(m.Art) : DefaultAccent;
                    accent.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, TimeSpan.FromMilliseconds(500)));
                }
                Moving();
                eProgress.Visibility = m.Duration.TotalSeconds > 1 ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdateProgress();
            UpdateStatus();
            ApplyState();
        }

        static void SetArt(Border box, ImageSource img, double glyphSize)
        {
            if (img != null)
            {
                box.Child = null;
                box.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                box.ClearValue(Border.BackgroundProperty);
                box.Background = Theme.OnDark(24);
                box.Child = new TextBlock { Text = "", FontFamily = IconFont, FontSize = glyphSize * 0.5, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            }
        }

        /// <summary>Surekli donen ses dalgalari yalniz gorunurken doner: gizliyken de her karede is cikariyorlardi.</summary>
        bool waveOn, eqOn;
        void Moving()
        {
            bool playing = cur?.Playing == true, w = playing && state == "status", q = playing && (state == "compact" || state == "expanded");
            if (wave != null && w != waveOn) { waveOn = w; AnimateWave(w); }
            if (q != eqOn) { eqOn = q; SetEqualizer(q); }
            LightMove(playing && Settings.Current.TopSmart || state == "statusx");
        }
        static readonly Brush OrbitLine = Frozen(Color.FromRgb(0x2B, 0x36, 0x54)); static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        void AnimateWave(bool on)
        {
            double[] secs = { 0.42, 0.58, 0.36, 0.5 };
            for (int i = 0; i < wave.Children.Count; i++)
                wave.Children[i].BeginAnimation(HeightProperty, !on || !Theme.Motion || Perf.Saver ? null : Perf.Endless(new DoubleAnimation(3, 13, TimeSpan.FromSeconds(secs[i])) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, BeginTime = TimeSpan.FromMilliseconds(i * 90) }));
        }

        void SetEqualizer(bool playing)
        {
            double[] secs = { 0.42, 0.58, 0.36, 0.5 };
            for (int i = 0; i < eqBars.Count; i++)
            {
                var bar = eqBars[i];
                if (playing)
                {
                    var a = new DoubleAnimation(3, 15, TimeSpan.FromSeconds(secs[i]))
                    {
                        AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                        BeginTime = TimeSpan.FromMilliseconds(i * 90)
                    };
                    if (Perf.Saver) { bar.BeginAnimation(HeightProperty, null); bar.Height = 9; }
                    else bar.BeginAnimation(HeightProperty, Perf.Endless(a));
                }
                else bar.BeginAnimation(HeightProperty, new DoubleAnimation(3, TimeSpan.FromMilliseconds(250)));
            }
        }

        void UpdateProgress()
        {
            if (cur == null || state != "expanded" || cur.Duration.TotalSeconds <= 1) return;
            var pos = cur.Position;
            if (cur.Playing && cur.Updated > DateTimeOffset.MinValue) pos += DateTimeOffset.Now - cur.Updated;
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            if (pos > cur.Duration) pos = cur.Duration;
            ePos.Text = Fmt(pos);
            eDur.Text = Fmt(cur.Duration);
            eFill.Width = Math.Max(0, eTrack.ActualWidth * pos.TotalSeconds / cur.Duration.TotalSeconds);
        }

        static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

        internal static string FriendlySource(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var low = id.ToLowerInvariant();
            if (low.Contains("spotify")) return "Spotify";
            if (low.Contains("msedge")) return "Microsoft Edge";
            if (low.Contains("chrome")) return "Google Chrome";
            if (low.Contains("firefox")) return "Firefox";
            if (low.Contains("opera")) return "Opera";
            if (low.Contains("brave")) return "Brave";
            var n = Native.DisplayName("shell:AppsFolder\\" + id);
            return !string.IsNullOrEmpty(n) ? n : id.Replace(".exe", "");
        }

        internal static BitmapImage Decode(byte[] bytes, int width)
        {
            if (bytes == null) return null;
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.DecodePixelWidth = width;
                b.StreamSource = new MemoryStream(bytes);
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        /// <summary>Kapak gorselinin baskin rengini cikarir (ekolayzer ve ilerleme cubugu icin).</summary>
        internal static Color Dominant(byte[] bytes)
        {
            try
            {
                var small = Decode(bytes, 12);
                var conv = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
                int w = conv.PixelWidth, h = conv.PixelHeight;
                var px = new byte[w * h * 4];
                conv.CopyPixels(px, w * 4, 0);
                double best = -1; Color pick = DefaultAccent;
                double sr = 0, sg = 0, sb = 0; int n = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    int b = px[i], g = px[i + 1], r = px[i + 2];
                    int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
                    double sat = mx == 0 ? 0 : (mx - mn) / (double)mx;
                    double score = sat * (mx / 255.0);
                    if (score > best) { best = score; pick = Color.FromRgb((byte)r, (byte)g, (byte)b); }
                    sr += r; sg += g; sb += b; n++;
                }
                if (best < 0.15) return DefaultAccent; // gri/siyah-beyaz kapaklar
                int m = Math.Max(pick.R, Math.Max(pick.G, pick.B));
                double k = 235.0 / Math.Max(1, m);
                return Color.FromRgb((byte)Math.Min(255, pick.R * k), (byte)Math.Min(255, pick.G * k), (byte)Math.Min(255, pick.B * k));
            }
            catch { return DefaultAccent; }
        }

        // ---------------- Bildirimler ----------------
        void StartNotificationPolling()
        {
            var timer = new System.Threading.Timer(_ =>
            {
                var list = notifs.Poll();
                if (notifs.LastError != null && notifs.LastError != lastLoggedError)
                {
                    lastLoggedError = notifs.LastError;
                    Program.Log(new Exception("Bildirim okuyucu: " + notifs.LastError));
                }
                if (list.Count > 0)
                    Dispatcher.BeginInvoke(new Action(() => { foreach (var n in list) Enqueue(n); }));
            }, null, 500, 1500);
            Closed += (s, e) => timer.Dispose();
        }

        bool holdingNote;
        void Enqueue(NotificationInfo n)
        {
            // her bildirim gecmise yazilir (takvim paneli); rahatsiz etme acikken adada gosterilmez
            AddToHistory(n);
            // "Windows balonlarini gizle" acikken yeni gelen uygulamanin balonunu da kapat
            if (!string.IsNullOrEmpty(n.AppId)) Banners.Track(n.AppId);
            if (Settings.Current.DoNotDisturb || GameMode.Active || Pomodoro.Quiet) return;
            // Telefon Baglantisi (Phone Link) bildirimleri: Kisisellestirme Merkezi > Telefon Baglantisi
            if (!Settings.Current.PhoneIsland && PhoneLink.IsPhoneApp(n.AppId)) return;
            if (Hub.PhonePanelOpen && n.AppId.StartsWith("fdphone:")) return;
            queue.Enqueue(n);
            if (queue.Count > 5) queue.Dequeue();
            if (note == null && state == "line" && eyes != null && Settings.Current.FaceMoods && !holdingNote)
            {
                // surat once sasirsin, bildirim sonra acilsin
                eyes.Surprise(); holdingNote = true;
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
                t.Tick += (s, e) => { t.Stop(); holdingNote = false; if (note == null) NextNote(); ApplyState(); };
                t.Start();
                return;
            }
            if (note == null && !holdingNote) NextNote();
            ApplyState();
        }

        /// <summary>Kullanicinin kendi baslattigi seyler (zamanlayici): rahatsiz etme acik olsa da gosterilir.</summary>
        void ShowLocal(NotificationInfo n, double seconds)
        {
            AddToHistory(n);
            note = null;
            queue.Clear();
            queue.Enqueue(n);
            NextNote();
            noteUntil = DateTime.Now.AddSeconds(seconds);
            ApplyState();
        }

        void AddToHistory(NotificationInfo n)
        {
            string path = string.IsNullOrEmpty(n.AppId) ? null : "shell:AppsFolder\\" + n.AppId;
            Hub.AddNotification(new NotificationEntry
            {
                Info = n, Time = DateTime.Now,
                AppName = NoteAppName(n),
                IconPath = path
            });
        }

        static string NoteAppName(NotificationInfo n)
        {
            if (!string.IsNullOrEmpty(n.AppName)) return n.AppName;
            var name = string.IsNullOrEmpty(n.AppId) ? null : Native.DisplayName("shell:AppsFolder\\" + n.AppId);
            return !string.IsNullOrEmpty(name) ? name : FriendlyAppId(n.AppId);
        }

        void NextNote()
        {
            if (queue.Count == 0) return;
            note = queue.Dequeue();
            if (Settings.Current.MessageBadge && IsMessage(note)) SetBadge(note.AppId?.StartsWith("fdphone:") == true ? note.Image : icon("shell:AppsFolder\\" + note.AppId));
            nTitle.Text = note.Title;
            nBody.Text = note.Body;
            nBody.Visibility = string.IsNullOrEmpty(note.Body) ? Visibility.Collapsed : Visibility.Visible;
            nApp.Text = NoteAppName(note);
            nNow.Text = note.Hint != null ? note.Hint + "  \uE97A" : Dil.T("şimdi");
            nNow.FontFamily = note.Hint != null ? new FontFamily("Segoe UI Variable Text, Segoe UI, Segoe Fluent Icons, Segoe MDL2 Assets") : FontFamily;
            nNow.Foreground = note.Hint != null ? accent : Dim;
            if (note.Glyph != null)
                nIconBox.Child = new TextBlock { Text = note.Glyph, FontFamily = IconFont, FontSize = 20, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            else
            {
                nIconBox.Child = nIcon;
                nIcon.Source = note.Image ?? (string.IsNullOrEmpty(note.AppId) ? null : icon("shell:AppsFolder\\" + note.AppId));
            }
            noteUntil = DateTime.Now.AddSeconds(note.Hint != null ? 9 : 6); // cevaplanabilen mesaj biraz daha uzun kalsin
            if (state == "notif") { state = ""; } // ayni durumda yeni icerik: animasyonu tazele
        }

        internal static string FriendlyAppId(string id)
        {
            if (string.IsNullOrEmpty(id)) return Dil.T("Bildirim");
            var s = id.Split('!')[0];
            var parts = s.Split('.');
            return parts[parts.Length - 1].Replace("_", " ");
        }

        // ---------------- Tam ekran ----------------
        bool IsForegroundFullscreen()
        {
            var fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == hwnd) return false;
            var cls = new StringBuilder(64);
            Native.GetClassName(fg, cls, 64);
            var c = cls.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;
            if (Native.IsZoomed(fg)) return false; // buyutulmus pencere tam ekran sayilmaz
            if (!Native.GetWindowRect(fg, out var r)) return false;
            int sw = Native.GetSystemMetrics(0), sh = Native.GetSystemMetrics(1);
            return r.left <= 0 && r.top <= 0 && r.right >= sw && r.bottom >= sh;
        }
    }
}
