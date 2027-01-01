using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace FloatingDock
{
    class AppEntry
    {
        public string Key, Name, LaunchPath, IconPath;
        public bool Pinned;
        public string Extra; // surukle-birak ile eklendiyse dosya yolu
        public List<IntPtr> Windows = new List<IntPtr>();
        /// <summary>Ekran basina dock'ta: ayni uygulamanin baska ekranlardaki pencereleri.</summary>
        public List<IntPtr> Elsewhere = new List<IntPtr>();
        /// <summary>Okunmamis rozeti ("3", "•") ya da null.</summary>
        public string Badge;
        /// <summary>Bu uygulamada su an muzik caliyor.</summary>
        public bool Playing;
    }

    class DockWindow : Window
    {
        static readonly Color Accent = Theme.Accent;
        static double ItemSize => Settings.Current.ItemSize;
        const double DockMargin = 14;
        // hapin cevresindeki seffaf pay: ustte buyuyen ve ziplayan ikonlar, altta golge, yanlarda golge + buyurken genisleyen hap
        const double PadTop = 32, PadSide = 84, PadBottom = 26;
        /// <summary>Uygulama kutusunun kenari (ayar: kucuk / orta / buyuk).</summary>
        static double TileSize => ItemSize + 8;
        static double TileRadius => Math.Round(TileSize * 0.23);
        static double PillRadius => Math.Clamp(Settings.Current.DockRadius, 0, (TileSize + 14) / 2);
        const byte VK_LWIN = 0x5B;
        static readonly string StateDir = Store.DataDir;
        static readonly string StateFile = System.IO.Path.Combine(StateDir, "taskbar-state.txt");

        IntPtr hwnd, tray;
        int origTrayState = -1;
        bool restored;
        uint callbackMsg, taskbarCreatedMsg;
        int appBarBottomPx;
        double scale = 1;
        StackPanel appsPanel;
        TextBlock timeText, dateText;
        readonly List<AppEntry> pinned = new List<AppEntry>();
        readonly Dictionary<string, ImageSource> iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Theme.Pastel> pastelCache = new Dictionary<string, Theme.Pastel>(StringComparer.OrdinalIgnoreCase);
        string lastSig = "";
        static CultureInfo Tr => Dil.Culture;
        readonly PreviewWindow preview;
        StackPanel row;
        // buyume (magnification) animasyonu icin ikonlar
        // (mag null: ayirici, yalniz kayar)
        readonly List<(FrameworkElement el, ScaleTransform mag, TranslateTransform shift)> fixedMag = new List<(FrameworkElement, ScaleTransform, TranslateTransform)>();
        readonly List<(FrameworkElement el, ScaleTransform mag, TranslateTransform shift)> appMag = new List<(FrameworkElement, ScaleTransform, TranslateTransform)>();
        /// <summary>Hapin zemini: ikonlar buyudukce iki yana genisler.</summary>
        Grid pillBack;
        /// <summary>Dock temasinin suzulen yapraklari, baloncuklari.</summary>
        Canvas drift; DateTime driftAt;
        void Drift(double every)
        {
            if (drift == null || dockHidden || fullscreenHere || (DateTime.Now - driftAt).TotalSeconds < every) return;
            driftAt = DateTime.Now; DockLook.Drift(drift, drift.ActualWidth, drift.ActualHeight);
        }
        double magX;
        bool magOn;
        /// <summary>Acilis ziplamasi icin uygulama kutularinin dikey kaydirmasi.</summary>
        readonly Dictionary<string, TranslateTransform> lifts = new Dictionary<string, TranslateTransform>(StringComparer.OrdinalIgnoreCase);
        static double MagMax => Math.Clamp(Settings.Current.MagnifyAmount, 0.05, 0.7);
        static double MagSpread => TileSize;
        /// <summary>Buyume duzeyi 0..1: fare girince yumusakca acilir, cikinca kapanir.</summary>
        static readonly DependencyProperty MagLevelProperty = DependencyProperty.Register("MagLevel", typeof(double), typeof(DockWindow),
            new PropertyMetadata(0.0, (d, e) => ((DockWindow)d).ApplyMagnify()));

        /// <summary>Bu dock'un bulundugu ekran.</summary>
        public Screen Screen => screen;
        Screen screen;
        /// <summary>Ana dock (birincil ekran): paneller, Windows tusu ve gorev cubugu ondan yonetilir.</summary>
        readonly bool main;
        readonly List<DispatcherTimer> timers = new List<DispatcherTimer>();
        Action historyHandler, settingsHandler;
        /// <summary>Kapsulun sag bolumleri: calan muzik ve durum (tepsi, Wi-Fi, ses, saat).</summary>
        FrameworkElement mediaPart;
        TextBlock mediaTitle, mediaArtist, mediaPlay, volGlyph;
        Border mediaArt, unreadBadge;
        TextBlock unreadText;
        Action<MediaInfo> mediaHandler;
        /// <summary>Dock gizliyken alttaki ince cizgi.</summary>
        EdgeLine line;
        bool fullscreenHere;
        string visualSig = VisualSig();

        static string VisualSig()
        {
            var s = Settings.Current;
            return string.Join("|", s.DockSize, s.DockTiles, s.DockRadius, s.DockOpacity, s.DockMedia, s.DockStatus, s.DockClock, s.TrayButton, s.LockButton, s.DockPhone, s.DockClips, s.DockLook, s.DockNotes, s.DockFocus, s.DockRecord, s.ClipHistory, s.DockMediaColor, PhoneSync.Paired, Perf.Saver);
        }

        /// <summary>Gorunum ayari degisti: kapsulu yeniden kur (yeniden baslatma gerekmez).</summary>
        void RebuildUi()
        {
            BeginAnimation(MagLevelProperty, null);
            magOn = false;
            fixedMag.Clear(); appMag.Clear(); lifts.Clear();
            Content = BuildUi();
            lastSig = "";
            Refresh();
            FitLater();
            Dispatcher.BeginInvoke(new Action(Reposition), DispatcherPriority.Loaded);
        }
        /// <summary>Masaustu bilesenleri (yalniz ana dock'ta).</summary>
        DesktopWidgets widgets;

        void SyncWidgets()
        {
            if (!main || !IsLoaded) return;
            DesktopClock.Sync(this);
            if (Settings.Current.DesktopWidgets && widgets == null) { widgets = new DesktopWidgets(this); widgets.Show(); }
            else if (!Settings.Current.DesktopWidgets && widgets != null) { widgets.Close(); widgets = null; }
        }

        public DockWindow(Screen screen, bool main)
        {
            this.screen = screen;
            this.main = main;
            Title = main ? "FloatingDock" : "FloatingDock " + screen.Device;
            // DWM'in sabit 8px koseli dikdortgeni yerine kendi cizdigimiz yuvarlak hap: seffaf, katmanli pencere
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            preview = new PreviewWindow(
                key => currentEntries.FirstOrDefault(x => x.Key == key),
                () => Screens.WindowRect(hwnd).top + PadTop * scale,
                Activate,
                GetIcon,
                () => { lastSig = ""; Dispatcher.BeginInvoke(new Action(Refresh), DispatcherPriority.Background); });

            LoadPinned();
            Content = BuildUi();
            Width = 400; Height = 54;
            SourceInitialized += OnSourceInitialized;
            line = new EdgeLine();
            Loaded += (s, e) => SyncWidgets();
            SizeChanged += (s, e) => Reposition();
            Closed += (s, e) =>
            {
                foreach (var tm in timers) tm.Stop();
                Hub.HistoryChanged -= historyHandler;
                Hub.MediaChanged -= mediaHandler;
                PhoneSync.Changed -= phoneHandler;
                IslandTimer.Changed -= focusHandler; Recorder.Changed -= ShowRec;
                Settings.Current.Changed -= settingsHandler;
                preview.Close();
                line?.Close();
                widgets?.Close();
                if (!main) return;
                phoneFly.Close(); clipFly.Close(); notesFly.Close(); control.Close(); calendar.Close(); grow.Close(); start.Close(); settingsFly.Close(); trayFly.Close(); weatherFly.Close(); playerFly.Close(); winKey?.Stop(); RestoreTaskbar();
            };
            if (main)
            {
                settingsFly.SetWinKey = SetWinKey;
                settingsFly.CloseDock = Close;
                // ayarlar kutucugu: hizli ayarlarin acildigi ekranda acilsin
                control.OpenSettings = () => (activeDock ?? this).Toggle(settingsFly, null);
                weatherFly.OpenSettings = () => (activeDock ?? this).Toggle(settingsFly, null);
                // takvimdeki hava durumuna tiklayinca ayrinti paneli ayni ekranda acilsin
                CalendarFlyout.OpenWeather = () => { (activeDock ?? this).BarOpen("weather", null); };
                // ada / hizli ayarlar / dock: oynatici farenin oldugu ekranda acilsin
                Hub.OpenPlayer = () => Dispatcher.BeginInvoke(new Action(() => DockManager.AtCursor().BarOpen("player", null)));
                // kapsuldeki telefon mesajina tiklayinca: cevap kutusu kapsulun altinda acilir
                Hub.OpenPhoneReply = key => Dispatcher.BeginInvoke(new Action(() => { Hub.DismissNote(); phoneFly.StartReply(key); if (!phoneFly.IsOpen) DockManager.AtCursor().BarOpen("phone", null, true); }));
                Hub.OpenQuick = list => Dispatcher.BeginInvoke(new Action(() => { if (!control.IsOpen) DockManager.AtCursor().BarOpen("qs", null, true); control.BtList(list); }));
                Hub.OpenPhonePanel = () => Dispatcher.BeginInvoke(new Action(() => { if (!phoneFly.IsOpen) DockManager.AtCursor().BarOpen("phone", null, true); }));
                Hub.PhoneReplyTyped = t => Dispatcher.BeginInvoke(new Action(() => phoneFly.TestType(t)));
                Hub.PhoneReplySend = () => Dispatcher.BeginInvoke(new Action(() => phoneFly.TestSend()));
                // yeni bildirim / rozet ya da sarki degisti: ikonlari yenile
                Badges.Changed += () => Dispatcher.BeginInvoke(new Action(() => { foreach (var d in DockManager.All) d.Invalidate(); }));
            }
            settingsHandler = () => { var vs = VisualSig(); if (vs != visualSig) { visualSig = vs; RebuildUi(); } if (!Settings.Current.AutoHide && dockHidden) SlideTo(false); ShowSong(); SyncWidgets(); };
            Settings.Current.Changed += settingsHandler;
            historyHandler = () => Dispatcher.BeginInvoke(new Action(ShowUnread));
            Hub.HistoryChanged += historyHandler;
            mediaHandler = m => Dispatcher.BeginInvoke(new Action(ShowMedia));
            phoneHandler = () => Dispatcher.BeginInvoke(new Action(() => { var vs = VisualSig(); if (vs != visualSig) { visualSig = vs; RebuildUi(); } else ShowPhone(); }));
            PhoneSync.Changed += phoneHandler;
            focusHandler = () => Dispatcher.BeginInvoke(new Action(ShowFocus));
            IslandTimer.Changed += focusHandler; Recorder.Changed += ShowRec;
            Hub.MediaChanged += mediaHandler;

            timers.Add(Perf.Timer(() => Perf.WindowsMs, Refresh));
            timers.Add(Perf.Timer(() => 15000, () => Drift(44)));
            Refresh();
        }

        /// <summary>Dock'u baska bir ekrana (ya da degisen cozunurluge) tasir.</summary>
        public void SetScreen(Screen s)
        {
            bool moved = !Screens.Same(s, screen) || s.Bounds.left != screen.Bounds.left || s.Bounds.top != screen.Bounds.top;
            screen = s;
            if (hwnd == IntPtr.Zero) return;
            if (moved)
            {
                // once hedef ekrana al ki WPF oranin DPI'ina gecsin, sonra yerlestir
                Screens.MoveTo(hwnd, s.Work.left + 1, s.Work.top + 1);
                scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                preview.HidePreview();
            }
            Reposition();
            widgets?.Place();
        }

        /// <summary>Bir sonraki yenilemede ikonlari bastan kur.</summary>
        public void Invalidate() { lastSig = ""; }

        // ---------------- Arayuz ----------------
        UIElement BuildUi()
        {
            row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 7, 6, 3), Background = Brushes.Transparent };
            row.MouseMove += (s, e) => { if (!dragging) Magnify(e.GetPosition(row).X); };
            row.PreviewMouseMove += OnDragMove;
            row.PreviewMouseLeftButtonUp += OnDragEnd;
            row.LostMouseCapture += (s, e) => { if (dragging) CancelDrag(); };
            // dosya / uygulama birakinca dock'a sabitle
            row.AllowDrop = true;
            row.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None; e.Handled = true; };
            row.Drop += (s, e) =>
            {
                if (!(e.Data.GetData(DataFormats.FileDrop) is string[] files)) return;
                var st = Settings.Current;
                foreach (var f in files) if (!st.DockExtra.Contains(f, StringComparer.OrdinalIgnoreCase)) st.DockExtra.Add(f);
                st.Save();
                DockManager.ReloadPinned();
            };
            row.MouseLeave += (s, e) => { ResetMagnify(); preview.HoverOther(); };
            row.MouseEnter += (s, e) => Drift(8);
            row.Children.Add(MakeItem(WinterLogo.Create(Math.Round(TileSize * 0.46), Theme.Fg()), Dil.T("Başlat"), () => Toggle(StartFly, null), 0));
            row.Children.Add(MakeSep());
            appsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(appsPanel);
            mediaPart = null; mediaTint = null; unreadBadge = null; volGlyph = null; phoneText = null; focusGlyph = null; focusZone = null; recGlyph = null; recZone = null;
            timeText = new TextBlock(); dateText = new TextBlock();
            if (Settings.Current.DockMedia) row.Children.Add(mediaPart = BuildMedia());
            if (Settings.Current.DockStatus || Settings.Current.DockClock) row.Children.Add(BuildStatus());
            ShowMedia(); ShowUnread();

            // hap: genis yumusak golge + dibe yakin ince golge, yukaridan asagi hafif gecisli dolgu, parlak ince kenar
            var pill = new Grid { Margin = new Thickness(PadSide, PadTop, PadSide, PadBottom) };
            var radius = new CornerRadius(PillRadius);
            pillBack = new Grid { IsHitTestVisible = false };
            if (Perf.Saver) pillBack.Children.Add(new Border { CornerRadius = radius, Background = DockLook.Fill() });
            else pillBack.Children.Add(new ShadowPill(PillRadius, DockLook.Fill(), () => Theme.ClayShadow(26, 9, Theme.Dark ? 0.42 : 0.2)));
            pillBack.Children.Add(songHost = new Grid()); songShown = null; ShowSong(false);
            pillBack.Children.Add(DockLook.Rim(DockLook.Now, Theme.Dark, PillRadius, () => Theme.Rim(PillRadius)));
            pillBack.Children.Add(drift = new Canvas { ClipToBounds = true, Margin = new Thickness(PillRadius / 2, 1, PillRadius / 2, 1) });
            if (DockLook.Trim(DockLook.Now, Theme.Dark) is { } trim) pillBack.Children.Add(trim);
            if (bareNow) pillBack.Opacity = 0;
            // tam seffaf piksellerde tik arkadaki pencereye gecer: gozle gorunmeyen bu zemin, kapsulun her yerini basilabilir tutar
            pill.Children.Add(new Border { CornerRadius = radius, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) });
            pill.Children.Add(pillBack);
            pill.Children.Add(row);
            return new Grid { Background = Brushes.Transparent, Children = { pill }, ContextMenu = BuildMenu() };
        }

        // ---------------- Kapsulun sag bolumleri ----------------
        /// <summary>Ayiriciyla baslayan bolum; ikonlar buyurken butun olarak yana kayar.</summary>
        (StackPanel part, TranslateTransform shift) NewPart()
        {
            var shift = new TranslateTransform();
            var part = new StackPanel { Orientation = Orientation.Horizontal, RenderTransform = shift, Height = TileSize + 4 };
            fixedMag.Add((part, null, shift));
            part.Children.Add(SepLine());
            return (part, shift);
        }

        /// <summary>Tiklanabilir alan: uzerine gelince hafif aydinlanir.</summary>
        static Grid Zone(UIElement content, string tip, Action click, double pad)
        {
            var g = new ClickGrid(click) { Height = TileSize, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, ToolTip = NameTip(tip, false) };
            System.Windows.Automation.AutomationProperties.SetName(g, tip);
            var bg = new Border { CornerRadius = new CornerRadius(TileRadius) };
            var st = new ScaleTransform(1, 1);
            g.Children.Add(bg);
            g.Children.Add(new ContentPresenter { Content = content, Margin = new Thickness(pad, 0, pad, 0), VerticalAlignment = VerticalAlignment.Center, RenderTransform = st, RenderTransformOrigin = new Point(0.5, 0.5) });
            Hook(g, bg, st, click);
            return g;
        }

        static TextBlock Label(double size, byte alpha, FontWeight w) => new TextBlock
        {
            FontFamily = Theme.Ui, FontSize = size, FontWeight = w, Foreground = Theme.Fg(alpha), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        };

        FrameworkElement BuildMedia()
        {
            var (part, _) = NewPart();
            double art = Math.Round(TileSize * 0.74);
            mediaArt = new Border { Width = art, Height = art, CornerRadius = new CornerRadius(Math.Round(art * 0.17)), Background = Theme.Ink(Theme.SurfaceHover) };
            mediaTitle = Label(13.5, Theme.TextPrimary, Theme.Bold); mediaTitle.MaxWidth = 140;
            mediaArtist = Label(12, Theme.TextSecondary, Theme.Regular); mediaArtist.MaxWidth = 140;
            var tx = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(mediaTitle); tx.Children.Add(mediaArtist);
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(mediaArt); sp.Children.Add(tx);
            mediaTint = new Border { CornerRadius = new CornerRadius(TileRadius), IsHitTestVisible = false };
            Grid open = null;
            open = Zone(sp, Dil.T("Oynatıcıyı aç"), () => Toggle(playerFly, open), 6);
            open.Children.Insert(0, mediaTint);
            part.Children.Add(open);
            mediaPlay = Glyph("\uE769", 16);
            part.Children.Add(Zone(new Grid { Width = 28, Children = { mediaPlay } }, Dil.T("Duraklat / oynat"), () => Hub.Media.PlayPause(), 6));
            return part;
        }

        byte[] shownArt;
        Border mediaTint;

        /// <summary>Calan sarkinin kapagindan gelen renk: muzik bolumune hafif dolgu ve duraklat simgesi.</summary>
        void TintMedia(Color? c)
        {
            if (mediaTint == null) return;
            if (c == null || !Settings.Current.DockMediaColor) { mediaTint.Background = null; mediaPlay.Foreground = Theme.Fg(); return; }
            var k = c.Value;
            byte a = Theme.Dark ? (byte)72 : (byte)96;
            mediaTint.Background = new LinearGradientBrush(Color.FromArgb(a, k.R, k.G, k.B), Color.FromArgb((byte)(a / 4), k.R, k.G, k.B), 0);
            // acik temada parlak renk okunmaz: simge koyu kalsin
            mediaPlay.Foreground = Theme.Dark ? new SolidColorBrush(k) : Theme.Fg();
            if (Theme.Motion) mediaTint.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Theme.D(Theme.Slow)));
        }

        Grid songHost; string songShown; byte[] songArt; Color songColor;
        /// <summary>Muzige uyan dock: calan sarkinin kapak rengi butun kapsule yumusakca yayilir; muzik durunca tema geri gelir.</summary>
        void ShowSong(bool soft = true)
        {
            if (songHost == null) return;
            var m = Hub.CurrentMedia; (uint, uint, uint)? t = null;
            if (Extras.On && Settings.Current.DockSong && m is { Playing: true } && m.Art != null)
            {
                if (m.Art != songArt) { songArt = m.Art; songColor = IslandWindow.Decode(m.Art, 24) is { } img ? Theme.DominantOf(img) ?? Colors.Gray : Colors.Gray; }
                t = DockLook.SongTones(songColor, Theme.Dark);
            }
            DockLook.Song = t; var key = t?.ToString() ?? ""; if (key == songShown) return; songShown = key;
            Brush f = DockLook.SongFill(Settings.Current.DockOpacity / 100.0); double from = 0;
            var olds = songHost.Children.OfType<Border>().ToList(); bool move = soft && Theme.Motion;
            if (f != null)
            {
                var b = new Border { CornerRadius = new CornerRadius(PillRadius), Background = f }; songHost.Children.Add(b);
                if (move) b.BeginAnimation(OpacityProperty, new DoubleAnimation(from, 1, TimeSpan.FromMilliseconds(900)));
            }
            foreach (var o in olds)
            {
                if (!move) { songHost.Children.Remove(o); continue; }
                var a = new DoubleAnimation(f != null ? 1 : 0, TimeSpan.FromMilliseconds(900)); a.Completed += (s, e) => songHost.Children.Remove(o); o.BeginAnimation(OpacityProperty, a);
            }
        }

        void ShowMedia()
        {
            ShowSong();
            if (mediaPart == null) return;
            var m = Hub.CurrentMedia;
            var vis = m != null && !string.IsNullOrEmpty(m.Title) ? Visibility.Visible : Visibility.Collapsed;
            if (vis == Visibility.Visible)
            {
                mediaTitle.Text = m.Title;
                mediaArtist.Text = m.Artist;
                mediaArtist.Visibility = string.IsNullOrEmpty(m.Artist) ? Visibility.Collapsed : Visibility.Visible;
                mediaPlay.Text = m.Playing ? "\uE769" : "\uE768";
                if (m.Art != shownArt || mediaArt.Child == null && !(mediaArt.Background is ImageBrush))
                {
                    shownArt = m.Art;
                    var img = IslandWindow.Decode(m.Art, 96);
                    if (img != null) { mediaArt.Child = null; mediaArt.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; TintMedia(IslandWindow.Dominant(m.Art)); }
                    else { mediaArt.Background = Theme.Ink(Theme.SurfaceHover); mediaArt.Child = Glyph("\uE8D6", 15); TintMedia(null); }
                }
            }
            mediaPart.Visibility = vis;
            FitLater();
        }

        FrameworkElement BuildStatus()
        {
            var (part, _) = NewPart();
            var s = Settings.Current;
            if (s.DockStatus)
            {
                if (s.TrayButton)
                {
                    Grid tray = null;
                    tray = Zone(Glyph("\uE70E", 11), Dil.T("Arka plan uygulamaları"), () => Toggle(trayFly, tray), 9);
                    part.Children.Add(tray);
                }
                if (s.DockClips && s.ClipHistory)
                {
                    Grid clips = null;
                    clips = Zone(Glyph("\uE77F", 16), Dil.T("Pano geçmişi"), () => Toggle(clipFly, clips), 9);
                    part.Children.Add(clips);
                }
                if (s.DockNotes)
                {
                    Grid notes = null;
                    notes = Zone(Glyph("\uE70B", 16), Dil.T("Hızlı notlar"), () => Toggle(notesFly, notes), 9);
                    part.Children.Add(notes);
                }
                if (s.DockFocus)
                {
                    focusGlyph = Glyph("\uE916", 16);
                    part.Children.Add(focusZone = Zone(focusGlyph, Dil.T("Odak modu"), FocusClick, 9)); ShowFocus();
                }
                if (s.DockRecord)
                {
                    recGlyph = Glyph("\uE714", 16);
                    part.Children.Add(recZone = Zone(recGlyph, Dil.T("Ekran kaydı"), Recorder.Toggle, 9)); ShowRec();
                }
                if (s.DockPhone && PhoneSync.Paired)
                {
                    phoneText = Label(13, Theme.TextSecondary, Theme.Bold); phoneText.Margin = new Thickness(5, 0, 0, 0);
                    var ph = new StackPanel { Orientation = Orientation.Horizontal };
                    phoneIcon = Glyph("\uE8EA", 16);
                    ph.Children.Add(phoneIcon); ph.Children.Add(phoneText);
                    Grid phone = null;
                    phone = Zone(ph, Dil.T("Telefon"), () => Toggle(phoneFly, phone), 9);
                    part.Children.Add(phone);
                    ShowPhone();
                }
                if (s.LockButton) part.Children.Add(Zone(Glyph("\uE72E", 15), Dil.T("Güvenlik kilidi"), SecurityLock.LockOrSetup, 9));
                var icons = new StackPanel { Orientation = Orientation.Horizontal };
                icons.Children.Add(Glyph("\uE701", 16));
                volGlyph = Glyph("\uE767", 16); volGlyph.Margin = new Thickness(10, 0, 0, 0);
                icons.Children.Add(volGlyph);
                Grid qs = null;
                qs = Zone(icons, Dil.T("Hızlı ayarlar: Wi-Fi, ses, pil"), () => Toggle(control, qs), 9);
                part.Children.Add(qs);
            }
            if (s.DockClock)
            {
                timeText = Label(16, Theme.TextPrimary, Theme.Bold); dateText = Label(12, Theme.TextSecondary, Theme.Regular);
                System.Windows.Documents.Typography.SetNumeralAlignment(timeText, FontNumeralAlignment.Tabular);
                timeText.HorizontalAlignment = dateText.HorizontalAlignment = HorizontalAlignment.Right;
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                tx.Children.Add(timeText); tx.Children.Add(dateText);
                unreadText = Label(11, 255, Theme.Bold); unreadText.Foreground = Brushes.White; unreadText.HorizontalAlignment = HorizontalAlignment.Center;
                unreadBadge = new Border { MinWidth = 18, Height = 18, CornerRadius = new CornerRadius(9), Padding = new Thickness(5, 0, 5, 1), Margin = new Thickness(8, 0, 0, 0), Background = new SolidColorBrush(Color.FromRgb(0xC9, 0x3B, 0x3B)), Child = unreadText, VerticalAlignment = VerticalAlignment.Center };
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(tx); sp.Children.Add(unreadBadge);
                Grid clock = null;
                clock = Zone(sp, Dil.T("Takvim ve bildirimler"), () => Toggle(calendar, clock), 9);
                part.Children.Add(clock);
            }
            return part;
        }

        TextBlock recGlyph; Grid recZone;
        void ShowRec()
        {
            if (recGlyph == null) return; bool on = Recorder.On || Recorder.Waiting;
            recGlyph.Foreground = on ? new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D)) : Theme.Fg(); recGlyph.Text = on ? "\uE71A" : "\uE714";
            var tip = on ? Dil.T("Kaydı durdur") : Dil.T("Ekran kaydı"); recZone.ToolTip = NameTip(tip, false); System.Windows.Automation.AutomationProperties.SetName(recZone, tip);
        }

        TextBlock focusGlyph; Grid focusZone; Action focusHandler;

        static void FocusClick()
        {
            if (Pomodoro.On) { IslandTimer.Stop(); Hub.Capsule(Dil.T("Odak bitti"), "\uE916", 3); }
            else if (IslandTimer.Active) Hub.Toast(Dil.T("Çalışan bir zamanlayıcı var"), Dil.T("Önce onu bitir, sonra odak modunu başlat"), null, "\uE916"); // kullanicinin sayacini ezme
            else Pomodoro.Start();
        }

        /// <summary>Odak acikken dugme vurgu renginde.</summary>
        void ShowFocus()
        {
            if (focusGlyph == null) return;
            focusGlyph.Foreground = Pomodoro.On ? Theme.Brush(Theme.Accent) : Theme.Fg();
            var tip = Pomodoro.On ? Dil.T("Odak modunu bitir") : Dil.F("Odak modunu başlat ({0} dk)", Settings.Current.PomoWork);
            focusZone.ToolTip = NameTip(tip, false); System.Windows.Automation.AutomationProperties.SetName(focusZone, tip);
        }

        TextBlock phoneText, phoneIcon;
        Action phoneHandler;

        void ShowPhone()
        {
            if (phoneText == null) return;
            bool on = PhoneSync.Connected;
            phoneText.Text = on && PhoneSync.Battery >= 0 ? Dil.Pct(PhoneSync.Battery) : "";
            phoneText.Visibility = phoneText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            phoneIcon.Opacity = on ? 1 : 0.45;
            FitLater();
        }

        void ShowUnread()
        {
            if (unreadBadge == null) return;
            int u = Hub.Unread;
            unreadBadge.Visibility = u > 0 ? Visibility.Visible : Visibility.Collapsed;
            unreadText.Text = u > 99 ? "99+" : u.ToString();
            FitLater();
        }

        // ---------------- Kendi panellerimiz (hizli ayarlar / takvim) ----------------
        // tum dock'lar ayni panelleri paylasir; panel, tiklanan dock'un ekraninda acilir
        static readonly ControlCenter control = new ControlCenter();
        static readonly CalendarFlyout calendar = new CalendarFlyout();
        static readonly StartMenu start = new StartMenu();
        static readonly DockStart grow = new DockStart(start);
        static Flyout StartFly => Settings.Current.StartStyle == "full" ? start : grow;
        bool bareNow;
        /// <summary>Baslat dock'tan uzarken zemini o cizer: dock'un kendi zemini gizlenir ki tek parca gorunsun.</summary>
        void Bare(bool on) { bareNow = on; if (pillBack != null) pillBack.Opacity = on ? 0 : 1; }
        static readonly SettingsFlyout settingsFly = new SettingsFlyout();
        static readonly TrayFlyout trayFly = new TrayFlyout();
        static readonly WeatherFlyout weatherFly = new WeatherFlyout();
        static readonly PlayerFlyout playerFly = new PlayerFlyout();
        static readonly PhoneFlyout phoneFly = new PhoneFlyout();
        static readonly ClipFlyout clipFly = new ClipFlyout();
        static readonly NotesFlyout notesFly = new NotesFlyout();
        static readonly RunFlyout runFly = new RunFlyout();
        static DockWindow activeDock;
        static WinKeyHook winKey;
        /// <summary>Bu dock'un ekraninda acik bir panel ya da bu dock'un menusu var mi?</summary>
        bool AnyFlyoutOpen => itemMenuOpen || new Flyout[] { control, calendar, start, grow, settingsFly, trayFly, weatherFly, playerFly, phoneFly, clipFly, notesFly, runFly }.Any(f => f.IsOpen && (f.Screen == null || Screens.Same(f.Screen, screen)));
        bool itemMenuOpen;

        public void Toggle(Flyout f, FrameworkElement anchor)
        {
            preview.HidePreview();
            // ayni panel baska ekranda aciksa kapatma, bu ekrana tasi
            if ((f.IsOpen || f.JustClosed) && (f.Screen == null || Screens.Same(f.Screen, screen))) { f.HideFlyout(); return; }
            foreach (var other in new Flyout[] { control, calendar, start, grow, settingsFly, trayFly, weatherFly, playerFly, phoneFly, clipFly, notesFly, runFly }) if (other != f) other.HideFlyout();
            activeDock = this;
            if (dockHidden) SlideTo(false);
            // Baslat menusu ekranin ortasinda, digerleri kendi dugmesinin ustunde acilir
            if (f is StartMenu) { f.ShowFull(screen); return; }
            if (f is DockStart g)
            {
                double pw = (ActualWidth - 2 * PadSide) * scale;
                g.Grow(screen, new Rect(screen.CenterX - pw / 2, ShownTopPx() + PadTop * scale, pw, (ActualHeight - PadTop - PadBottom) * scale), PillRadius, this, Bare); return;
            }
            if (f is RunFlyout && Settings.Current.RunPosition != "dock")
            {
                bool mid = Settings.Current.RunPosition == "center";
                f.ShowAt(screen, mid ? screen.CenterX : screen.Bounds.left, mid ? screen.Bounds.top + screen.Height / 2 + 260 * scale : screen.Bounds.bottom);
                return;
            }
            double x = anchor == null ? screen.CenterX : anchor.PointToScreen(new Point(anchor.ActualWidth / 2, 0)).X;
            f.ShowAt(screen, x, ShownTopPx() + PadTop * scale);
        }

        /// <summary>Adiyla panel ac; below: ust kapsulun altinda, degilse dock'un ustunde.</summary>
        public void BarOpen(string what, FrameworkElement anchor, bool below = false)
        {
            Flyout f = what switch
            {
                "start" => StartFly, "weather" => weatherFly, "tray" => trayFly, "qs" => control,
                "calendar" => calendar, "player" => playerFly, "phone" => phoneFly, "clips" => clipFly, "notes" => notesFly, "run" => runFly, "settings" => settingsFly, _ => null
            };
            if (f == null) return;
            if (f is StartMenu or DockStart || !below) { Toggle(f, anchor); return; }
            preview.HidePreview();
            if ((f.IsOpen || f.JustClosed) && (f.Screen == null || Screens.Same(f.Screen, screen))) { f.HideFlyout(); return; }
            foreach (var other in new Flyout[] { control, calendar, start, grow, settingsFly, trayFly, weatherFly, playerFly, phoneFly, clipFly, notesFly, runFly }) if (other != f) other.HideFlyout();
            activeDock = this;
            double x = anchor == null || PresentationSource.FromVisual(anchor) == null ? screen.CenterX : anchor.PointToScreen(new Point(anchor.ActualWidth / 2, 0)).X;
            f.ShowBelow(screen, x, screen.Bounds.top + 46 * scale);
        }

        /// <summary>Bu exe'nin acik pencere sayisi (ust cubuk icin).</summary>
        public static int WindowCountOf(string exe) =>
            string.IsNullOrEmpty(exe) || sharedWins == null ? 0 : sharedWins.Count(w => string.Equals(w.exe, exe, StringComparison.OrdinalIgnoreCase));

        /// <summary>Bu ekranda buyutulmus (ekrani kaplayan) bir pencere var mi?</summary>
        public static bool AnyMaximized(Screen s) =>
            sharedWins != null && sharedWins.Any(w => w.screen == s.Device && Native.IsWindowVisible(w.h) && !Native.IsIconic(w.h) && (Native.IsZoomed(w.h) || FillsWidth(w.h, s)));

        /// <summary>Kendi cercevesini cizen uygulamalar "buyutulmus" bildirmeyebilir: ekrani boydan boya kaplayan pencere de sayilir.</summary>
        static bool FillsWidth(IntPtr h, Screen s) =>
            Native.GetWindowRect(h, out var r) && r.left <= s.Bounds.left + 2 && r.right >= s.Bounds.right - 2
            && r.top <= s.Bounds.top + s.Height / 8 && r.bottom >= s.Bounds.bottom - s.Height / 8;

        /// <summary>Windows tusu Winter Baslat'i mi acsin (Kisisellestirme Merkezi'nden).</summary>
        public static void SetWinKeyGlobal(bool on) => DockManager.Main?.SetWinKey(on);

        void SetWinKey(bool on)
        {
            WinKeyHook.Enabled = on;
            ApplyKeys();
        }

        /// <summary>Windows tusu ve Win+R dinlemesini ayarlara gore ac / kapat. Paneller farenin bulundugu ekranda acilir.</summary>
        void ApplyKeys()
        {
            bool win = WinKeyHook.Enabled && Store.HidesTaskbar, run = Settings.Current.RunBox;
            if (!win && !run) { winKey?.Stop(); return; }
            winKey ??= new WinKeyHook(() => Dispatcher.BeginInvoke(new Action(() => DockManager.AtCursor().Toggle(StartFly, null))), () => Dispatcher.BeginInvoke(new Action(() => OpenRun(false))));
            winKey.Win = win; winKey.Run = run;
            winKey.Start();
        }

        /// <summary>Calistir'i ac; keep: aciksa kapatma.</summary>
        public static void OpenRun(bool keep)
        {
            if (keep) runFly.ForgetClose();
            DockManager.AtCursor()?.Toggle(runFly, null);
        }

        /// <summary>Baslat dugmesinin sag tik menusu: Windows'un kendi Baslat menusu ve ayarlari.</summary>
        public static ContextMenu WindowsStartMenu()
        {
            var m = new ContextMenu();
            void Add(string text, Action a) { var i = new MenuItem { Header = text }; i.Click += (s, e) => a(); m.Items.Add(i); }
            Add(Dil.T("Windows Başlat menüsünü aç"), () => { start.HideFlyout(); grow.HideFlyout(); WindowsStart.OpenNative(); });
            Add(Dil.T("Windows Başlat ayarları…"), () => WindowsStart.OpenSettings());
            Add(Dil.T("Winter Başlat menüsünü özelleştir…"), () => PersonalizationCenter.Open("baslat"));
            return m;
        }

        ContextMenu BuildMenu()
        {
            var m = new ContextMenu();
            void Add(string text, Action a) { var i = new MenuItem { Header = text }; i.Click += (s, e) => a(); m.Items.Add(i); }
            var upd = new MenuItem { Visibility = Visibility.Collapsed };
            upd.Click += (s, e) => PersonalizationCenter.Open("guncelle");
            m.Items.Add(upd);
            m.Opened += (s, e) => { upd.Visibility = Updater.Ready ? Visibility.Visible : Visibility.Collapsed; upd.Header = Dil.F("Winterdeck {0} sürümüne güncelle…", Updater.Latest); };
            Add(Dil.T("Winterdeck ayarları…"), () => Toggle(settingsFly, null));
            Add(Dil.T("Winter Kişiselleştirme Merkezi…"), () => PersonalizationCenter.Open("dock"));
            Add(Dil.T("Mağaza…", "Shop…"), () => PersonalizationCenter.Open("magaza"));
            Add(Dil.T("Güvenlik kilidi"), SecurityLock.LockOrSetup);
            Add(Dil.T("Telefon…"), () => Toggle(phoneFly, null));
            var ws = new MenuItem { Header = Dil.T("Çalışma alanları") };
            m.Opened += (s, e) =>
            {
                ws.Items.Clear();
                foreach (var w in Settings.Current.Workspaces) { var it = new MenuItem { Header = w.Name }; var k = w; it.Click += (a, b) => _ = Workspaces.Open(k); ws.Items.Add(it); }
                if (ws.Items.Count > 0) ws.Items.Add(new Separator());
                var ed = new MenuItem { Header = Dil.T("Düzenle…") }; ed.Click += (a, b) => PersonalizationCenter.Open("alan"); ws.Items.Add(ed);
            };
            ws.Items.Add(new MenuItem { Header = Dil.T("Düzenle…") });
            m.Items.Add(ws);
            m.Items.Add(new Separator());
            Add(Dil.T("Görev Yöneticisi"), () => Launch("taskmgr.exe"));
            Add(Dil.T("Dosya Gezgini"), () => Launch("explorer.exe"));
            Add(Dil.T("Kişiselleştirme ayarları"), () => Launch("ms-settings:personalization"));
            Add(Dil.T("Windows Başlat menüsünü aç"), () => { start.HideFlyout(); grow.HideFlyout(); WindowsStart.OpenNative(); });
            m.Items.Add(new Separator());
            var auto = new MenuItem { Header = Dil.T("Windows açılışında başlat"), IsCheckable = true, IsChecked = AutoStart.IsEnabled };
            auto.Click += (s, e) => { AutoStart.Set(auto.IsChecked); auto.IsChecked = AutoStart.IsEnabled; };
            m.Items.Add(auto);
            var wk = new MenuItem { Header = Dil.T("Windows tuşu bu Başlat menüsünü açsın"), IsCheckable = true, IsChecked = WinKeyHook.Enabled };
            wk.Click += (s, e) => SetWinKey(wk.IsChecked);
            m.Items.Add(wk);
            m.Items.Add(new Separator());
            Add(Dil.T("Dock'u kapat (eski görev çubuğuna dön)"), () => DockManager.Main.Close());
            return m;
        }

        void Magnify(double mouseX)
        {
            if (!Theme.Motion || !Settings.Current.Magnify) return; // azaltilmis hareket / ayar kapali: ikonlar buyumez
            magTarget = mouseX;
            if (!magOn)
            {
                if ((double)GetValue(MagLevelProperty) < 0.05) magX = mouseX; // disaridan geldi: uzaktan kayarak gelmesin
                magOn = true; AnimateMag(1, 160);
            }
            if (!magHooked) { magHooked = true; magLast = default; CompositionTarget.Rendering += MagFrame; }
        }

        double magTarget;
        bool magHooked;
        TimeSpan magLast;

        /// <summary>Hizli fareler saniyede 1000 kez haber verir: hesap kare basina bir kez yapilir, dalga fareyi yumusakca izler.</summary>
        void MagFrame(object sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (now == magLast) return;
            if (Perf.Saver && magLast != default && (now - magLast).TotalMilliseconds < 30) return; // tasarruf: saniyede en cok ~30 kez
            double dt = magLast == default ? 0.016 : Math.Min(0.05, (now - magLast).TotalSeconds);
            magLast = now;
            double d = magTarget - magX;
            if (Math.Abs(d) < 0.2)
            {
                magX = magTarget; ApplyMagnify();
                CompositionTarget.Rendering -= MagFrame; magHooked = false; // durunca cizim de dursun
                return;
            }
            magX += d * (1 - Math.Exp(-dt * 26));
            ApplyMagnify();
        }

        void ResetMagnify()
        {
            if (!magOn) return;
            magOn = false;
            AnimateMag(0, 240);
        }

        void AnimateMag(double to, double ms) =>
            BeginAnimation(MagLevelProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        /// <summary>
        /// Fareye yakin ikonlar buyur, komsulari yana itilir (ust uste binmez), hap da o kadar genisler.
        /// Farenin altindaki nokta sabit kalir: ikon imlecin altindan kacmaz.
        /// </summary>
        void ApplyMagnify()
        {
            if (pillBack == null) return;
            double level = (double)GetValue(MagLevelProperty);
            var items = new List<(double x, double half, double grow, ScaleTransform mag, TranslateTransform shift)>();
            double before = 0, total = 0; // farenin solundaki / toplam buyume
            foreach (var (el, mag, shift) in fixedMag.Concat(appMag))
            {
                if (PresentationSource.FromVisual(el) == null) continue;
                double half = el.ActualWidth / 2, cx = el.TranslatePoint(new Point(half, 0), row).X, grow = 0;
                if (mag != null)
                {
                    double d = magX - cx, k = level * MagMax * Math.Exp(-(d * d) / (2 * MagSpread * MagSpread));
                    mag.ScaleX = mag.ScaleY = 1 + k;
                    grow = k * el.ActualWidth;
                    before += grow * Math.Clamp((d + half) / Math.Max(1, 2 * half), 0, 1);
                    total += grow;
                }
                items.Add((cx, half, grow, mag, shift));
            }
            double sum = 0;
            foreach (var it in items.OrderBy(i => i.x))
            {
                it.shift.X = sum + it.grow / 2 - before;
                sum += it.grow;
            }
            double max = PadSide - 28; // golgeye yer kalsin
            pillBack.Margin = new Thickness(-Math.Min(before, max), 0, -Math.Min(total - before, max), 0);
        }

        /// <summary>Kapali bir uygulama acilirken ikonu iki kez ziplar (pencere gelince kutu yeniden kurulur).</summary>
        void Bounce(string key)
        {
            if (!Theme.Motion || !lifts.TryGetValue(key, out var lift)) return;
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            void Key(double y, int ms, EasingMode mode) => a.KeyFrames.Add(new EasingDoubleKeyFrame(y, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), new QuadraticEase { EasingMode = mode }));
            Key(0, 0, EasingMode.EaseOut);
            Key(-16, 200, EasingMode.EaseOut); Key(0, 400, EasingMode.EaseIn);
            Key(-8, 560, EasingMode.EaseOut); Key(0, 720, EasingMode.EaseIn);
            lift.BeginAnimation(TranslateTransform.YProperty, a);
        }

        /// <summary>Ikonun tam ustunde, ortali ve gecikmesiz acilan ad etiketi.</summary>
        static ToolTip NameTip(string text, bool lift = true) => new ToolTip
        {
            Content = text, Placement = System.Windows.Controls.Primitives.PlacementMode.Custom,
            CustomPopupPlacementCallback = (popup, target, offset) =>
            {
                // sablonda sagda 8, altta 10 birim golge payi var; boyutlar fiziksel piksel
                double k = target.Height / TileSize, up = (lift && Theme.Motion && Settings.Current.Magnify ? MagMax * TileSize : 0) + 2;
                return new[] { new System.Windows.Controls.Primitives.CustomPopupPlacement(
                    new Point((target.Width - popup.Width) / 2 + 4 * k, -popup.Height - up * k), System.Windows.Controls.Primitives.PopupPrimaryAxis.None) };
            }
        };

        /// <summary>Dock ogesi: renkli kutu icinde ikon; altinda on plan cizgisi ya da pencere sayisi kadar (en cok 3) nokta. flat: golgesiz, sonuk kutu.</summary>
        FrameworkElement MakeItem(UIElement content, string tip, Action click, int indicator, string appKey = null, bool hasWindows = false, Color? tile = null, bool flat = false, int windows = 1)
        {
            double ts = TileSize, r = TileRadius;
            var grid = new ClickGrid(click) { Width = ts, Height = ts + 4, Margin = new Thickness(tile == null ? 0 : 3, 0, tile == null ? 0 : 3, 0), Background = Brushes.Transparent, ToolTip = NameTip(tip) };
            ToolTipService.SetInitialShowDelay(grid, 120);
            ToolTipService.SetBetweenShowDelay(grid, 400);
            System.Windows.Automation.AutomationProperties.SetName(grid, tip);
            var st = new ScaleTransform(1, 1);   // basma efekti (kil: ezilir)
            var mag = new ScaleTransform(1, 1);  // buyume efekti
            var lift = new TranslateTransform();  // acilirken ziplama
            var shift = new TranslateTransform(); // komsusu buyurken yana kayma
            if (appKey != null) lifts[appKey] = lift;
            var tg = new TransformGroup();
            tg.Children.Add(mag);
            tg.Children.Add(st);
            tg.Children.Add(lift);
            tg.Children.Add(shift);
            var box = new Grid { Width = ts, Height = ts };
            if (flat) box.Children.Add(new Border { CornerRadius = new CornerRadius(r), Background = Theme.Ink(Theme.SurfaceIdle) });
            else if (tile != null)
            {
                box.Children.Add(new Border { CornerRadius = new CornerRadius(r), Background = Theme.Brush(tile.Value), Effect = Theme.ClayShadow(9, 3, Theme.Dark ? 0.4 : 0.2) });
                box.Children.Add(Theme.Rim(r));
            }
            var bg = new Border { CornerRadius = new CornerRadius(r) };   // uzerine gelme / basma katmani
            box.Children.Add(bg);
            box.Children.Add(new ContentPresenter { Content = content, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            var holder = new ContentPresenter
            {
                Content = box,
                VerticalAlignment = VerticalAlignment.Top,
                RenderTransformOrigin = new Point(0.5, 1),
                RenderTransform = tg
            };
            grid.Children.Add(holder);
            (appKey != null ? appMag : fixedMag).Add((grid, mag, shift));
            if (appKey != null && hasWindows)
            {
                grid.ToolTip = null; // basliklar onizlemede gorunur
                grid.MouseEnter += (s, e) => preview.HoverApp(appKey, grid);
            }
            else grid.MouseEnter += (s, e) => preview.HoverOther();
            if (indicator > 0)
            {
                // on planda: vurgu renginde cizgi; arkada acik: pencere basina bir nokta
                var marks = new StackPanel
                {
                    Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0), RenderTransform = shift
                };
                for (int i = 0; i < (indicator == 2 ? 1 : Math.Clamp(windows, 1, 3)); i++)
                    marks.Children.Add(new Border
                    {
                        Height = indicator == 2 ? 3 : 4, Width = indicator == 2 ? 20 : 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(1.5, 0, 1.5, 0),
                        Background = indicator == 2 ? Theme.Brush(Accent) : Theme.Ink(Theme.TextDisabled)
                    });
                grid.Children.Add(marks);
            }
            Hook(grid, bg, st, click);
            return grid;
        }

        static void Hook(FrameworkElement el, Border bg, ScaleTransform st, Action click)
        {
            el.MouseEnter += (s, e) => bg.Background = Theme.Ink(Theme.SurfaceHover);
            el.MouseLeave += (s, e) => { bg.Background = bg.Tag as Brush ?? Brushes.Transparent; Anim(st, 1); };
            el.MouseLeftButtonDown += (s, e) => { bg.Background = Theme.Ink(Theme.SurfacePressed); Anim(st, 0.92); };
            el.MouseLeftButtonUp += (s, e) => { bg.Background = Theme.Ink(Theme.SurfaceHover); Anim(st, 1); click?.Invoke(); };
        }

        static void Anim(ScaleTransform st, double to)
        {
            var a = new DoubleAnimation(to, Theme.D(Theme.Fast)) { EasingFunction = Theme.EaseOut };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        static TextBlock Glyph(string g, double size) => new TextBlock
        {
            Text = g,
            FontFamily = Theme.Icons,
            FontSize = size,
            Foreground = Theme.Fg(),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        static Border SepLine() => new Border
        {
            Width = 1, Height = Math.Round(TileSize * 0.52), Margin = new Thickness(7, 0, 7, 4), VerticalAlignment = VerticalAlignment.Center,
            Background = Theme.Ink(Theme.Dark ? (byte)40 : (byte)36)
        };

        /// <summary>Ince ayirici; buyume sirasinda ikonlarla birlikte kayar.</summary>
        UIElement MakeSep()
        {
            var b = SepLine();
            var shift = new TranslateTransform();
            b.RenderTransform = shift;
            fixedMag.Add((b, null, shift));
            return b;
        }

        void UpdateClock()
        {
            var n = DateTime.Now;
            string t = n.ToString("HH:mm", Tr), d = n.ToString(Dil.T("d MMM ddd", "ddd d MMM"), Tr);
            if (timeText.Text != t || dateText.Text != d) { timeText.Text = t; dateText.Text = d; if (IsLoaded) FitLater(); }
            if (volGlyph != null && Audio.TryRead(out float v, out bool m)) volGlyph.Text = m || v <= 0.001f ? "\uE74F" : v < 0.34f ? "\uE993" : v < 0.67f ? "\uE994" : "\uE995";
        }

        /// <summary>Medyayi bu exe mi caliyor? (Spotify.exe ya da magaza Spotify'i)</summary>
        static bool IsMediaApp(string exePath, MediaInfo m)
        {
            var proc = m?.ProcessName;
            exePath = Packaged.ExeOf(exePath);
            return proc != null && !string.IsNullOrEmpty(exePath) &&
                   string.Equals(System.IO.Path.GetFileNameWithoutExtension(exePath), proc, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Ikonun sag ust kosesinde kirmizi sayi (ya da nokta).</summary>
        static FrameworkElement BadgeView(string text)
        {
            bool dot = text == "•";
            var b = new Border
            {
                MinWidth = dot ? 9 : 16, Height = dot ? 9 : 16, CornerRadius = new CornerRadius(8), Padding = new Thickness(dot ? 0 : 4, 0, dot ? 0 : 4, 0),
                Background = new SolidColorBrush(Color.FromRgb(0xE8, 0x3B, 0x3B)), BorderBrush = Theme.Brush(Theme.DockFill), BorderThickness = new Thickness(1.5),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, dot ? -9 : -12, dot ? -10 : -15, 0), IsHitTestVisible = false
            };
            if (!dot) b.Child = new TextBlock
            {
                Text = text, FontFamily = Theme.Ui, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0)
            };
            return b;
        }

        /// <summary>Muzik calan uygulamanin ikonunda sol altta kucuk, oynayan ekolayzer.</summary>
        FrameworkElement PlayingView()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
            var host = new Border
            {
                Child = sp, Background = Theme.Brush(Theme.DockFill), CornerRadius = new CornerRadius(4), Padding = new Thickness(2), Height = 12,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(-11, 0, 0, -10), IsHitTestVisible = false
            };
            for (int i = 0; i < 3; i++)
            {
                var bar = new Border { Width = 2, Height = 7, Margin = new Thickness(0.5, 0, 0.5, 0), CornerRadius = new CornerRadius(1), Background = Theme.Brush(Theme.Accent), VerticalAlignment = VerticalAlignment.Bottom };
                sp.Children.Add(bar);
            }
            playBars = sp;
            PlayBars(!dockHidden);
            return host;
        }

        /// <summary>Calan uygulamanin ustundeki minik dalga: dock gizliyken durur.</summary>
        StackPanel playBars;
        void PlayBars(bool on)
        {
            if (playBars == null) return;
            int i = 0;
            foreach (Border bar in playBars.Children)
                bar.BeginAnimation(HeightProperty, !on || !Theme.Motion || Perf.Saver ? null : Perf.Endless(new DoubleAnimation(2.5, 8, TimeSpan.FromMilliseconds(330 + 90 * i++))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }));
        }

        // ---------------- Uygulamalar ----------------
        void LoadPinned()
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (!Directory.Exists(dir)) return;
            dynamic sh = null;
            try { sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); } catch { }
            foreach (var lnk in Directory.GetFiles(dir, "*.lnk").OrderBy(f => f))
            {
                string target = "";
                try { if (sh != null) target = (string)sh.CreateShortcut(lnk).TargetPath; } catch { }
                var name = System.IO.Path.GetFileNameWithoutExtension(lnk);
                if (string.IsNullOrEmpty(target) && (name.Contains("Explorer") || name.Contains("Gezgin")))
                    target = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                var key = string.IsNullOrEmpty(target) ? lnk : target;
                if (Settings.Current.DockHidden.Contains(key, StringComparer.OrdinalIgnoreCase)) continue;
                pinned.Add(new AppEntry { Key = key, Name = name, LaunchPath = lnk, IconPath = lnk, Pinned = true });
            }
            // surukle-birak ile eklenenler
            foreach (var path in Settings.Current.DockExtra)
            {
                // magaza uygulamasi: exe yolu guncellemede degisir, kimligiyle tut
                var shell = Packaged.ShellPath(path);
                if (Packaged.Is(shell))
                {
                    if (Settings.Current.DockHidden.Contains(shell, StringComparer.OrdinalIgnoreCase) || pinned.Any(x => string.Equals(x.Key, shell, StringComparison.OrdinalIgnoreCase))) continue;
                    var nm = Packaged.NameOf(shell);
                    if (nm.Length > 0) pinned.Add(new AppEntry { Key = shell, Name = nm, LaunchPath = shell, IconPath = shell, Pinned = true, Extra = path }); // adi yoksa kaldirilmis
                    continue;
                }
                if (!File.Exists(path) && !Directory.Exists(path)) continue;
                string key = path;
                if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    try { var t = (string)sh?.CreateShortcut(path).TargetPath; if (!string.IsNullOrEmpty(t)) key = t; } catch { }
                if (pinned.Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase))) continue;
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                try { if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { var d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d)) name = d; } } catch { }
                pinned.Add(new AppEntry { Key = key, Name = name, LaunchPath = path, IconPath = path, Pinned = true, Extra = path });
            }
            // kullanicinin surukleyerek verdigi sira
            var order = Settings.Current.DockOrder;
            var sorted = pinned.OrderBy(x => { int i = order.FindIndex(k => string.Equals(Packaged.ShellPath(k), x.Key, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; }).ToList();
            pinned.Clear(); pinned.AddRange(sorted);
        }

        public List<(string key, string name, string launch, string icon)> PinnedApps() => pinned.Select(p => (p.Key, p.Name, p.LaunchPath, p.IconPath)).ToList();

        public void ReloadPinned()
        {
            pinned.Clear();
            LoadPinned();
            lastSig = "";
            Refresh();
        }

        // ---------------- uygulama sag tik menusu ----------------
        ContextMenu AppMenu(AppEntry e)
        {
            var m = new ContextMenu();
            string key = e.Key, launch = e.LaunchPath, extra = e.Extra;
            bool isPinned = e.Pinned;
            var wins = e.Windows.ToList();
            void Add(string text, Action a) { var i = new MenuItem { Header = text }; i.Click += (s, ev) => a(); m.Items.Add(i); }
            Add(wins.Count > 0 ? Dil.T("Yeni pencere") : Dil.T("Aç"), () => Launch(launch));
            Add(isPinned ? Dil.T("Dock'tan kaldır") : Dil.T("Dock'a sabitle"), () => SetPinned(key, launch, extra, !isPinned));
            if (IsMediaApp(key, Hub.CurrentMedia))
            {
                m.Items.Add(new Separator());
                Add(Dil.T("Şimdi çalan…"), () => Toggle(playerFly, null));
                Add(Hub.CurrentMedia?.Playing == true ? Dil.T("Duraklat") : Dil.T("Oynat"), () => Hub.Media.PlayPause());
                Add(Dil.T("Sonraki şarkı"), () => Hub.Media.Next());
            }
            if (e.Badge != null) Add(Dil.T("Rozeti temizle"), () => { Badges.Seen(key, wins.Select(Badges.WindowAumid)); lastSig = ""; });
            if (wins.Count > 0)
            {
                // Windows'un kendi yaslama ozelligi: pencereyi one getir, sonra kisayolu gonder
                var target = wins.Contains(Native.GetForegroundWindow()) ? Native.GetForegroundWindow() : wins[0];
                m.Items.Add(new Separator());
                if (Glass.IsWin11) Add(Dil.T("Yaslama düzenleri…"), () => SnapWith(target, 0x5A));   // Win+Z
                Add(Dil.T("Sola yasla"), () => SnapWith(target, 0x25));                                 // Win+Sol
                Add(Dil.T("Sağa yasla"), () => SnapWith(target, 0x27));                                 // Win+Sag
                Add(Native.IsZoomed(target) ? Dil.T("Önceki boyutuna getir") : Dil.T("Ekranı kapla"), () => { Activate(target); Native.ShowWindow(target, Native.IsZoomed(target) ? 9 : 3); });
                m.Items.Add(new Separator());
                Add(wins.Count == 1 ? Dil.T("Pencereyi kapat") : Dil.F("Tüm pencereleri kapat ({0})", wins.Count),
                    () => { foreach (var h in wins) Native.PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); });
            }
            return m;
        }

        /// <summary>Pencereyi one getirip Windows yaslama kisayolunu (Win+tus) gonderir.</summary>
        void SnapWith(IntPtr h, byte key)
        {
            Activate(h);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            t.Tick += (s, e) => { t.Stop(); SendKeys(VK_LWIN, key); };
            t.Start();
        }

        void SetPinned(string key, string launch, string extra, bool pin)
        {
            var st = Settings.Current;
            if (pin)
            {
                st.DockHidden.RemoveAll(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
                if (!pinned.Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)) && !st.DockExtra.Contains(launch, StringComparer.OrdinalIgnoreCase))
                    st.DockExtra.Add(launch);
            }
            else if (extra != null) st.DockExtra.RemoveAll(k => string.Equals(k, extra, StringComparison.OrdinalIgnoreCase));
            else st.DockHidden.Add(key);
            st.Save();
            DockManager.ReloadPinned();
        }

        // ---------------- surukleyerek siralama ----------------
        string dragKey;
        FrameworkElement dragEl;
        Point dragStart;
        bool dragging;
        int dropIndex;

        void OnDragMove(object s, MouseEventArgs e)
        {
            if (dragKey == null) return;
            if (e.LeftButton != MouseButtonState.Pressed) { dragKey = null; return; }
            var p = e.GetPosition(row);
            if (!dragging)
            {
                if (Math.Abs(p.X - dragStart.X) < 6) return;
                dragging = true;
                preview.HidePreview();
                ResetMagnify();
                dragEl.Opacity = 0.85;
                dropIndex = appsPanel.Children.IndexOf(dragEl);
                Panel.SetZIndex(dragEl, 10);
                dragEl.RenderTransform = new TranslateTransform();
                row.CaptureMouse();
            }
            double dx = p.X - dragStart.X;
            ((TranslateTransform)dragEl.RenderTransform).X = dx;
            // hedef yuva: bir ikonun genisligi kadar kaydikca bir sira ilerler
            var items = appsPanel.Children.OfType<FrameworkElement>().ToList();
            int from = items.IndexOf(dragEl);
            double w = dragEl.ActualWidth + dragEl.Margin.Left + dragEl.Margin.Right;
            int to = Math.Clamp((int)Math.Round(from + dx / w), 0, items.Count - 1);
            if (to != dropIndex)
            {
                dropIndex = to;
                // aradaki ikonlar bos yuvaya dogru kayar
                for (int j = 0; j < items.Count; j++)
                {
                    if (items[j] == dragEl) continue;
                    double shift = from < to && j > from && j <= to ? -w : from > to && j >= to && j < from ? w : 0;
                    if (!(items[j].RenderTransform is TranslateTransform tt)) items[j].RenderTransform = tt = new TranslateTransform();
                    tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(shift, Theme.D(Theme.Normal)) { EasingFunction = Theme.EaseOut });
                }
            }
            e.Handled = true;
        }

        void OnDragEnd(object s, MouseButtonEventArgs e)
        {
            if (!dragging) { dragKey = null; return; }
            e.Handled = true; // tiklama sayilmasin
            var key = dragKey;
            CancelDrag();
            var keys = currentEntries.Select(x => x.Key).ToList();
            var moved = currentEntries.FirstOrDefault(x => x.Key == key);
            if (moved == null) return;
            keys.Remove(key);
            keys.Insert(Math.Clamp(dropIndex, 0, keys.Count), key);
            var st = Settings.Current;
            // surukenen uygulama sabit degilse sabitle
            if (!moved.Pinned && !st.DockExtra.Contains(moved.LaunchPath, StringComparer.OrdinalIgnoreCase)) st.DockExtra.Add(moved.LaunchPath);
            st.DockHidden.RemoveAll(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            st.DockOrder = keys;
            st.Save();
            DockManager.ReloadPinned();
        }

        void CancelDrag()
        {
            dragging = false;
            if (dragEl != null) { dragEl.Opacity = 1; Panel.SetZIndex(dragEl, 0); }
            foreach (UIElement c in appsPanel.Children) c.RenderTransform = null;
            dragKey = null;
            if (row.IsMouseCaptured) row.ReleaseMouseCapture();
        }

        // tum dock'lar ayni pencere listesini kullanir: her dock'un kendi taramasini yapmasina gerek yok
        static List<(IntPtr h, string exe, string title, string screen, string key)> sharedWins;
        static DateTime sharedAt;

        static List<(IntPtr h, string exe, string title, string screen, string key)> SharedAppWindows(bool force)
        {
            if (!force && sharedWins != null && (DateTime.Now - sharedAt).TotalMilliseconds < 300) return sharedWins;
            var screens = Screens.All();
            sharedWins = EnumAppWindows().Select(w => (w.h, w.exe, w.title, Screens.FromWindow(w.h, screens).Device, Packaged.KeyFor(w.h, w.exe))).ToList();
            sharedAt = DateTime.Now;
            return sharedWins;
        }

        /// <summary>Acik uygulamalarin exe yollari.</summary>
        public static List<string> OpenExes() => SharedAppWindows(true).Select(w => w.exe).Where(e => !string.IsNullOrEmpty(e)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        static List<(IntPtr h, string exe, string title)> EnumAppWindows()
        {
            var list = new List<(IntPtr, string, string)>();
            var exeCache = new Dictionary<uint, string>();
            uint me = (uint)Environment.ProcessId;
            Native.EnumWindows((h, l) =>
            {
                if (!Native.IsWindowVisible(h)) return true;
                long ex = (long)Native.GetWindowLongPtr(h, -20);
                bool appWindow = (ex & 0x40000) != 0;
                if ((ex & 0x80) != 0 && !appWindow) return true;
                if (Native.GetWindow(h, 4) != IntPtr.Zero && !appWindow) return true;
                if (Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
                int len = Native.GetWindowTextLength(h);
                if (len == 0) return true;
                var cls = new StringBuilder(256);
                Native.GetClassName(h, cls, 256);
                var c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
                Native.GetWindowThreadProcessId(h, out uint pid);
                if (pid == me) return true;
                if (!exeCache.TryGetValue(pid, out var exe)) { exe = ExePath(pid); exeCache[pid] = exe; }
                if (exe == null) return true;
                var sb = new StringBuilder(len + 1);
                Native.GetWindowText(h, sb, sb.Capacity);
                list.Add((h, exe, sb.ToString()));
                return true;
            }, IntPtr.Zero);
            return list;
        }

        static string ExePath(uint pid)
        {
            var h = Native.OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                int sz = sb.Capacity;
                return Native.QueryFullProcessImageName(h, 0, sb, ref sz) ? sb.ToString() : null;
            }
            finally { Native.CloseHandle(h); }
        }

        void Refresh() => Refresh(false);

        /// <summary>CI: dock'taki uygulamalar ve logolari bu dosyaya yazilir.</summary>
        static readonly string dockTest = Environment.GetEnvironmentVariable("FD_DOCK_TEST");
        static readonly Dictionary<string, string> exeNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void Refresh(bool force)
        {
            UpdateClock();
            if (hwnd != IntPtr.Zero && main) KeepTaskbarHidden();
            var wins = SharedAppWindows(force);
            var fg = Native.GetForegroundWindow();
            // birden fazla dock varsa her biri yalniz kendi ekranindaki pencereleri gosterir
            bool perScreen = Settings.Current.DockAppsPerScreen && DockManager.Multi;
            var entries = pinned.Select(p => new AppEntry { Key = p.Key, Name = p.Name, LaunchPath = p.LaunchPath, IconPath = p.IconPath, Pinned = true, Extra = p.Extra }).ToList();
            foreach (var w in wins)
            {
                var e = entries.FirstOrDefault(x => string.Equals(x.Key, w.key, StringComparison.OrdinalIgnoreCase));
                if (perScreen && w.screen != screen.Device)
                {
                    // baska ekrandaki pencere: sabitlenmis uygulamaya "orada acik" diye not et, yeni ikon ekleme
                    e?.Elsewhere.Add(w.h);
                    continue;
                }
                if (e == null)
                {
                    string name = w.title;
                    if (Packaged.Is(w.key)) { var n = Packaged.NameOf(w.key); if (n.Length > 0) name = n; }
                    else if (!exeNames.TryGetValue(w.exe, out var d)) { try { d = FileVersionInfo.GetVersionInfo(w.exe).FileDescription; } catch { } exeNames[w.exe] = d; if (!string.IsNullOrWhiteSpace(d)) name = d; } // her taramada dosyayi yeniden okuma
                    else if (!string.IsNullOrWhiteSpace(d)) name = d;
                    e = new AppEntry { Key = w.key, Name = name, LaunchPath = w.key, IconPath = w.key };
                    entries.Add(e);
                }
                e.Windows.Add(w.h);
            }
            // kullanicinin surukleyerek verdigi sira: sabit olsun olmasin tum uygulamalara uygulanir
            var order = Settings.Current.DockOrder;
            entries = entries.Select((x, n) => (x, n))
                .OrderBy(t => { int i = order.FindIndex(k => string.Equals(Packaged.ShellPath(k), t.x.Key, StringComparison.OrdinalIgnoreCase)); return i < 0 ? order.Count + t.n : i; })
                .Select(t => t.x).ToList();
            // rozetler: ondeki uygulamanin bildirim sayaci sifirlanir (bakiyorsun)
            var media = Hub.CurrentMedia;
            foreach (var e in entries)
            {
                var ids = e.Windows.Concat(e.Elsewhere).Select(Badges.WindowAumid).ToList();
                if (e.Windows.Contains(fg)) Badges.Seen(e.Key, ids);
                e.Badge = Badges.For(e.Key, ids);
                e.Playing = media != null && media.Playing && IsMediaApp(e.Key, media);
            }
            var sig = string.Join("|", entries.Select(e => e.Key + ":" + e.Windows.Count + (e.Windows.Contains(fg) ? "*" : "") + (e.Badge ?? "") + (e.Playing ? "~" : "")));
            // pencere sirasini da sakla (tiklama davranisi icin) ama UI'yi sadece gorunum degisince yenile
            currentEntries = entries;
            if (entries.Any(e => iconMiss.TryGetValue(e.IconPath, out var ms) && ms.tries < 8 && DateTime.UtcNow > ms.next)) lastSig = ""; // logosu gelmeyen vardi: yeniden dene
            if (dragging || sig == lastSig) return; // surukleme sirasinda ikonlari yeniden kurma
            lastSig = sig;

            appsPanel.Children.Clear();
            appMag.Clear();
            lifts.Clear();
            foreach (var e in entries)
            {
                var src = GetIcon(e.IconPath, e.Windows.Concat(e.Elsewhere).FirstOrDefault());
                double isz = Math.Round(TileSize * (Settings.Current.DockTiles == "none" ? 0.62 : 0.58));
                var img = new Image { Source = src, Width = isz, Height = isz };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                int ind = e.Windows.Count == 0 ? 0 : (e.Windows.Contains(fg) ? 2 : 1);
                string key = e.Key;
                // ikon + rozet + calma gostergesi: buyume efektiyle birlikte olceklensin diye ayni kapta
                var icon = new Grid();
                icon.Children.Add(src != null ? img : LetterView(e.Name, isz)); // logo hic bulunamadiysa bos kalmasin
                if (e.Badge != null) icon.Children.Add(BadgeView(e.Badge));
                if (e.Playing) icon.Children.Add(PlayingView());
                if (!pastelCache.TryGetValue(e.IconPath, out var pastel)) { pastel = Theme.PastelOf(src); if (src != null) pastelCache[e.IconPath] = pastel; }
                Color? fill = Settings.Current.DockTiles == "white" ? Theme.Raised : Settings.Current.DockTiles == "pastel" ? Theme.DockTile(pastel) : null;
                var item = MakeItem(icon, e.Badge != null ? Dil.F("{0} ({1} okunmamış)", e.Name, e.Badge) : e.Name, () => OnAppClick(key), ind, key, e.Windows.Count > 0, fill, windows: e.Windows.Count);
                if (IsMediaApp(key, media))
                {
                    // calan uygulamanin (Spotify) ikonunda fare tekerlegi: yalniz onun sesi
                    item.MouseWheel += (s, ev) =>
                    {
                        var m = Hub.CurrentMedia;
                        var proc = m?.ProcessName;
                        if (proc == null) return;
                        float v = Audio.GetAppVolume(proc);
                        if (v < 0) return;
                        v = (float)Math.Clamp(Math.Round((v + (ev.Delta > 0 ? 0.05 : -0.05)) * 20) / 20, 0, 1);
                        Audio.SetAppVolume(proc, v);
                        Hub.ShowAppVolume(IslandWindow.FriendlySource(m.SourceId), v);
                        ev.Handled = true;
                    };
                }
                item.PreviewMouseLeftButtonDown += (s, ev) => { dragKey = key; dragEl = item; dragStart = ev.GetPosition(row); };
                item.ContextMenu = AppMenu(e);
                item.ContextMenu.Opened += (s, ev) => { itemMenuOpen = true; preview.HidePreview(); };
                item.ContextMenu.Closed += (s, ev) => itemMenuOpen = false;
                appsPanel.Children.Add(item);
            }
            if (dockTest != null && main)
                try { File.WriteAllLines(dockTest, entries.Select(e => { var s = GetIcon(e.IconPath); return e.Key + "|" + e.Name + "|" + (s == null ? "harf" : "logo") + "|" + (s != null && Theme.DominantOf(s) is Color c && c.R > 150 && c.G < 90 && c.B < 90 ? "kirmizi" : ""); })); } catch (Exception ex) { Program.Log(ex); }
            FitToContent();
            // yeni ikonlar yerlesince genisligi bir kez daha olc (saat kesilmesin)
            Dispatcher.BeginInvoke(new Action(FitToContent), DispatcherPriority.Loaded);
            // fare dock uzerindeyse buyumeyi yeni ikonlara da uygula
            if (row.IsMouseOver) { UpdateLayout(); Magnify(Mouse.GetPosition(row).X); }
        }

        /// <summary>Yeni gorunen ogeler yerlestikten sonra genisligi olc (saat kesilmesin).</summary>
        void FitLater()
        {
            FitToContent();
            Dispatcher.BeginInvoke(new Action(FitToContent), DispatcherPriority.Loaded);
        }

        void FitToContent()
        {
            if (!(Content is FrameworkElement c)) return;
            c.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Width = Math.Ceiling(c.DesiredSize.Width);
            Height = Math.Ceiling(c.DesiredSize.Height);
        }

        List<AppEntry> currentEntries = new List<AppEntry>();

        void OnAppClick(string key)
        {
            preview.HidePreview();
            // en guncel pencere listesini kullan
            lastSig = "";
            Refresh(true);
            var e = currentEntries.FirstOrDefault(x => x.Key == key);
            if (e == null) return;
            // bu ekranda penceresi yok ama baska ekranda acik: yeni kopya baslatmak yerine oradakini one getir
            if (e.Windows.Count == 0 && e.Elsewhere.Count > 0) { Activate(e.Elsewhere[0]); lastSig = ""; return; }
            if (e.Windows.Count == 0) { Bounce(key); if (LinkGone(e.LaunchPath)) Hub.Toast(Dil.T("Uygulama bulunamadı"), Dil.F("{0} silinmiş ya da taşınmış olabilir. Simgesine sağ tıklayıp dock'tan kaldırabilirsin.", e.Name), null, "\uE783"); else Launch(e.LaunchPath); return; }
            var fg = Native.GetForegroundWindow();
            int idx = e.Windows.IndexOf(fg);
            if (idx >= 0)
            {
                if (e.Windows.Count == 1) Native.ShowWindow(fg, 6); // simge durumuna kucult
                else Activate(e.Windows[e.Windows.Count - 1]);      // ayni uygulamanin diger penceresine gec
            }
            else Activate(e.Windows[0]);
            lastSig = "";
        }

        static void Activate(IntPtr h)
        {
            if (Native.IsIconic(h)) Native.ShowWindow(h, 9);
            if (!Native.SetForegroundWindow(h) || Native.GetForegroundWindow() != h)
                Native.SwitchToThisWindow(h, true);
        }

        /// <summary>Kisayolun gosterdigi program artik yok mu? (Windows'un "kisayol sorunu" penceresi yerine kendimiz soyleriz)</summary>
        static bool LinkGone(string path)
        {
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
            if (!File.Exists(path)) return true;
            try
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                string t = Environment.ExpandEnvironmentVariables((string)sh.CreateShortcut(path).TargetPath ?? "");
                if (t.Length < 3 || t[1] != ':' || !new DriveInfo(t[..1]).IsReady) return false; // magaza uygulamasi, ag yolu, cikarilmis disk: Windows karar versin
                return !File.Exists(t) && !Directory.Exists(t);
            }
            catch { return false; }
        }

        static void Launch(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { } // yonetici iznine "Hayir" dedi
            catch (Exception ex)
            {
                Program.Log(ex);
                bool gone = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 2 or 3 or 1155 or -2147024894 } || !Packaged.Is(path) && path.Contains(':') && !path.StartsWith("ms-") && !File.Exists(path) && !Directory.Exists(path);
                Hub.Toast(gone ? Dil.T("Uygulama bulunamadı") : Dil.T("Uygulama açılamadı"), gone ? Dil.T("Silinmiş ya da taşınmış olabilir. Simgesine sağ tıklayıp dock'tan kaldırabilirsin.") : ex.Message, null, "\uE783");
            }
        }

        static void SendKeys(params byte[] keys)
        {
            foreach (var k in keys) Native.keybd_event(k, 0, 0, UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) Native.keybd_event(keys[i], 0, 2, UIntPtr.Zero);
        }

        /// <summary>Logosu alinamayanlar: sonuc kalici sayilmaz, araligi uzayarak birkac kez daha denenir (acilista Windows hazir olmayabilir).</summary>
        readonly Dictionary<string, (int tries, DateTime next, ImageSource img)> iconMiss = new Dictionary<string, (int, DateTime, ImageSource)>(StringComparer.OrdinalIgnoreCase);

        static UIElement LetterView(string name, double size)
        {
            var t = Flyout.Text(string.IsNullOrWhiteSpace(name) ? "?" : name.Trim().Substring(0, 1).ToUpper(Dil.Culture), size * 0.52, null, FontWeights.SemiBold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.24), Background = Theme.Ink(Theme.SurfaceHover), Child = t };
        }

        public ImageSource GetIcon(string path) => GetIcon(path, IntPtr.Zero);
        public ImageSource GetIcon(string path, IntPtr win)
        {
            if (iconCache.TryGetValue(path, out var cached)) return cached;
            bool missed = iconMiss.TryGetValue(path, out var ms);
            if (missed && (DateTime.UtcNow < ms.next || ms.tries >= 8)) return ms.img;
            bool empty = Packaged.NoIcon(path); // exe'de ikon yok: Windows bos kutu verirdi, pencerenin kendi ikonuna bak
            var img = empty ? null : LoadIcon(Packaged.ShellPath(path));
            img ??= Packaged.WindowIcon(win);
            if (img != null) { iconCache[path] = img; iconMiss.Remove(path); return img; }
            if (empty) img = LoadIcon(path);
            int n = missed ? ms.tries + 1 : 1;
            iconMiss[path] = (n, DateTime.UtcNow.AddSeconds(Math.Min(60, 1 << n)), img);
            return img;
        }

        static ImageSource LoadIcon(string path)
        {
            ImageSource img = null;
            try
            {
                Native.SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(Native.IShellItemImageFactory).GUID, out var f);
                if (f.GetImage(new Native.SIZE { cx = 64, cy = 64 }, 0x4 | 0x1, out IntPtr hbm) == 0 && hbm != IntPtr.Zero)
                {
                    img = FromHBitmap(hbm);
                    Native.DeleteObject(hbm);
                }
                Marshal.ReleaseComObject(f);
            }
            catch { }
            return ShellIcons.Unplate(path, img) ?? img;
        }

        static BitmapSource FromHBitmap(IntPtr hbm)
        {
            Native.GetObject(hbm, Marshal.SizeOf<Native.BITMAP>(), out var bm);
            int w = bm.bmWidth, h = bm.bmHeight;
            var bi = new Native.BITMAPINFOHEADER { biSize = Marshal.SizeOf<Native.BITMAPINFOHEADER>(), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            var bits = new byte[w * h * 4];
            var dc = Native.GetDC(IntPtr.Zero);
            Native.GetDIBits(dc, hbm, 0, (uint)h, bits, ref bi, 0);
            Native.ReleaseDC(IntPtr.Zero, dc);
            bool anyAlpha = false;
            for (int i = 3; i < bits.Length; i += 4) if (bits[i] != 0) { anyAlpha = true; break; }
            if (!anyAlpha) for (int i = 3; i < bits.Length; i += 4) bits[i] = 255;
            var bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, bits, w * 4);
            bs.Freeze();
            return bs;
        }

        // ---------------- Pencere / gorev cubugu ----------------
        void OnSourceInitialized(object s, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            Glass.NoActivate(hwnd);
            HwndSource.FromHwnd(hwnd).AddHook(WndProc);
            // gosterilmeden once kendi ekranina al: WPF o ekranin DPI'ini kullansin
            Screens.MoveTo(hwnd, screen.Work.left + 1, screen.Work.top + 1);
            scale = VisualTreeHelper.GetDpi(this).DpiScaleX;

            if (main)
            {
                taskbarCreatedMsg = Native.RegisterWindowMessage("TaskbarCreated");
                callbackMsg = Native.RegisterWindowMessage("FloatingDockAppBar");
                HideTaskbar();
                // tepsi sunucusu kendi "Shell_TrayWnd" penceresini acar ve gorev cubugu mesajlarini o alir:
                // Explorer'in cubugunu gizledikten SONRA baslat
                if (Settings.Current.TrayButton && Store.HidesTaskbar) Tray.Start();
                ApplyKeys();
                bool runWas = Settings.Current.RunBox;
                Settings.Current.Changed += () => { if (runWas != Settings.Current.RunBox) { runWas = Settings.Current.RunBox; ApplyKeys(); } };
            }
            // Not: ekran alani ayrilmiyor (appbar yok) -> buyutulmus pencereler ekranin en altina kadar uzanir.
            Reposition();
            timers.Add(Perf.Timer(() => Perf.DockMs, AutoHideTick));
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            scale = newDpi.DpiScaleX;
            Reposition();
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (taskbarCreatedMsg != 0 && msg == taskbarCreatedMsg)
            {
                // Explorer yeniden basladi: gorev cubugunu tekrar gizle
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                t.Tick += (s, e) => { t.Stop(); HideTaskbar(); Reposition(); };
                t.Start();
            }
            else if (callbackMsg != 0 && msg == callbackMsg)
            {
                int code = (int)w;
                if (code == 1) { SetAppBarPos(); Reposition(); }   // ABN_POSCHANGED
                else if (code == 2) Topmost = l == IntPtr.Zero;    // ABN_FULLSCREENAPP: tam ekran oyun/video ustunde durma
            }
            else if (msg == 0x0021) { handled = true; return (IntPtr)3; } // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            return IntPtr.Zero;
        }

        void HideTaskbar()
        {
            if (!Store.HidesTaskbar) return;
            tray = Native.ExplorerTray();
            if (tray == IntPtr.Zero) return;
            var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = tray };
            if (origTrayState < 0)
            {
                Directory.CreateDirectory(StateDir);
                if (File.Exists(StateFile) && int.TryParse(File.ReadAllText(StateFile).Trim(), out int saved)) origTrayState = saved;
                else
                {
                    origTrayState = (int)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref abd);
                    File.WriteAllText(StateFile, origTrayState.ToString());
                }
            }
            abd.lParam = (IntPtr)Native.ABS_AUTOHIDE;
            Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
            Native.ShowWindow(tray, 0);
        }

        void KeepTaskbarHidden()
        {
            if (restored || !Store.HidesTaskbar) return;
            var t = Native.ExplorerTray();
            if (t != IntPtr.Zero && Native.IsWindowVisible(t)) Native.ShowWindow(t, 0);
            if (hideSecondary) foreach (var s in SecondaryTrays()) if (Native.IsWindowVisible(s)) Native.ShowWindow(s, 0);
        }

        // ---------------- diger ekranlardaki Windows gorev cubuklari ----------------
        bool hideSecondary;

        static List<IntPtr> SecondaryTrays()
        {
            var list = new List<IntPtr>();
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) list.Add(h);
            return list;
        }

        /// <summary>Her ekranda dock varsa diger ekranlarin gorev cubuklarini gizle; yoksa geri getir.</summary>
        public void SyncSecondaryTaskbars(bool hide)
        {
            if (!main || restored) return;
            hide &= Store.HidesTaskbar; hideSecondary = hide;
            if (hide) KeepTaskbarHidden();
            else ShowSecondaryTaskbars();
        }

        void ShowSecondaryTaskbars()
        {
            // yalniz bizim gizlediklerimizi degil hepsini goster: onceki oturum yarida kaldiysa da geri gelsinler
            foreach (var s in SecondaryTrays()) if (!Native.IsWindowVisible(s)) Native.ShowWindow(s, 5);
        }

        public void RestoreTaskbar()
        {
            if (restored) return;
            restored = true;
            // once tepsi sunucumuzu kapat: asagidaki gorev cubugu mesajlari yeniden Explorer'a gitsin,
            // TaskbarCreated yayiniyla da ikonlar Windows tepsisine donsun
            try { Tray.Stop(); } catch { }
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    var a = new Native.APPBARDATA { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = hwnd };
                    Native.SHAppBarMessage(Native.ABM_REMOVE, ref a);
                }
                tray = Native.ExplorerTray();
                if (tray != IntPtr.Zero)
                {
                    int st = origTrayState < 0 ? Native.ABS_ALWAYSONTOP : origTrayState;
                    var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = tray, lParam = (IntPtr)st };
                    Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
                    Native.ShowWindow(tray, 5);
                }
                ShowSecondaryTaskbars();
                if (File.Exists(StateFile)) File.Delete(StateFile);
            }
            catch { }
            // gizledigimiz Windows bildirim balonlari geri gelsin (ayar acik kalir, sonraki acilista yeniden uygulanir)
            try { Banners.Restore(true); } catch { }
        }

        void RegisterAppBar()
        {
            var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = hwnd, uCallbackMessage = callbackMsg };
            Native.SHAppBarMessage(Native.ABM_REMOVE, ref abd);
            Native.SHAppBarMessage(Native.ABM_NEW, ref abd);
            SetAppBarPos();
        }

        void SetAppBarPos()
        {
            if (hwnd == IntPtr.Zero) return;
            int sw = Native.GetSystemMetrics(0), sh = Native.GetSystemMetrics(1);
            int reserve = (int)Math.Ceiling((ItemSize + 10 + DockMargin + 6) * scale);
            var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = hwnd, uEdge = Native.ABE_BOTTOM };
            abd.rc = new Native.RECT { left = 0, right = sw, top = sh - reserve, bottom = sh };
            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref abd);
            abd.rc.top = abd.rc.bottom - reserve;
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref abd);
            appBarBottomPx = abd.rc.bottom;
        }

        // ---------------- Konum (fiziksel piksel) ----------------
        // Ekranlarin DPI'i farkli olabilir: WPF'in Left/Top'una guvenmek yerine pencereyi SetWindowPos ile piksel olarak yerlestiririz.
        // Kayma animasyonu bu ozellik uzerinden calisir; her degisimde pencere tasinir.
        static readonly DependencyProperty PxTopProperty = DependencyProperty.Register("PxTop", typeof(double), typeof(DockWindow),
            new PropertyMetadata(0.0, (d, e) => ((DockWindow)d).ApplyPos()));
        double pxLeft;

        void ApplyPos() => Screens.MoveTo(hwnd, pxLeft, (double)GetValue(PxTopProperty));

        void Reposition()
        {
            if (hwnd == IntPtr.Zero || ActualWidth <= 0) return;
            pxLeft = Math.Round(screen.CenterX - ActualWidth * scale / 2);
            BeginAnimation(PxTopProperty, null);
            BeginAnimation(OpacityProperty, null);
            SetValue(PxTopProperty, dockHidden ? HiddenTopPx() : ShownTopPx());
            Opacity = dockHidden && FadeWhenHidden ? 0 : 1;
            ApplyPos();
        }

        // ---------------- Akilli gizleme ----------------
        bool dockHidden;
        DateTime lastWanted = DateTime.Now;

        /// <summary>Gorunen dock govdesi (fiziksel piksel; kayarken o anki yeri).</summary>
        public (double left, double right, double top, bool shown, double scale) Bar => (pxLeft + PadSide * scale, pxLeft + (ActualWidth - PadSide) * scale, (double)GetValue(PxTopProperty) + PadTop * scale, !dockHidden && !fullscreenHere && IsVisible, scale);
        /// <summary>Dock'un bir paneli ya da pencere onizlemesi acik.</summary>
        public bool Busy => AnyFlyoutOpen || preview.IsVisible;

        double ShownTopPx() => Math.Round((Store.HidesTaskbar ? screen.Bounds.bottom : screen.Work.bottom) - (DockMargin - PadBottom + ActualHeight) * scale);
        double HiddenTopPx() => Math.Round(screen.Bounds.bottom + 6 * scale);
        /// <summary>Altta baska ekran varsa dock asagi kayinca orada gorunur: kayarken saydamlasarak kaybolsun.</summary>
        bool FadeWhenHidden => Screens.HasScreenBelow(screen, Screens.All());

        void AutoHideTick()
        {
            if (hwnd == IntPtr.Zero || ActualHeight <= 0) return;
            if (ShouldShow())
            {
                lastWanted = DateTime.Now;
                if (dockHidden) SlideTo(false);
            }
            else if (!dockHidden && (DateTime.Now - lastWanted).TotalMilliseconds > 450) SlideTo(true);
            line.Set(dockHidden && !fullscreenHere && Settings.Current.DockLine, screen);
        }

        void SlideTo(bool hide)
        {
            dockHidden = hide; if (main) Pet.DockMoved();
            PlayBars(!hide);
            if (hide) preview.HidePreview();
            var dur = TimeSpan.FromMilliseconds(hide ? 200 : 260);
            var a = new DoubleAnimation(hide ? HiddenTopPx() : ShownTopPx(), dur)
            {
                EasingFunction = hide ? (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseIn }
                                      : new BackEase { Amplitude = 0.2, EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(PxTopProperty, a);
            if (FadeWhenHidden) BeginAnimation(OpacityProperty, new DoubleAnimation(hide ? 0 : 1, dur));
            else { BeginAnimation(OpacityProperty, null); Opacity = 1; }
        }

        bool ShouldShow()
        {
            if (!Settings.Current.AutoHide) return true;
            // dock ile etkilesim suruyorsa her zaman goster
            if (dragging || IsMouseOver || preview.IsVisible || AnyFlyoutOpen) return true;
            if ((Content as FrameworkElement)?.ContextMenu?.IsOpen == true) return true;

            var b = screen.Bounds;
            Native.GetCursorPos(out var c);
            double shown = ShownTopPx();
            var dr = new Native.RECT
            {
                left = (int)(pxLeft + PadSide * scale),
                right = (int)(pxLeft + (ActualWidth - PadSide) * scale),
                top = (int)(shown + PadTop * scale),
                bottom = (int)(shown + (ActualHeight - PadBottom) * scale)
            };
            bool cursorHere = c.x >= b.left && c.x < b.right && c.y >= b.top && c.y < b.bottom;

            var fg = Native.GetForegroundWindow();
            bool fgValid = false, fullscreen = false;
            Native.RECT fr = default;
            if (fg != IntPtr.Zero && fg != hwnd && Native.IsWindowVisible(fg) && !Native.IsIconic(fg))
            {
                var cls = new StringBuilder(64);
                Native.GetClassName(fg, cls, 64);
                var cn = cls.ToString();
                if (cn == "Windows.UI.Core.CoreWindow" || cn == "XamlExplorerHostIslandWindow") return true; // Baslat / arama / hizli ayarlar acik
                if (cn != "Progman" && cn != "WorkerW" && cn != "Shell_TrayWnd" && cn != "Shell_SecondaryTrayWnd" && Native.GetWindowRect(fg, out fr))
                {
                    fgValid = true;
                    // bu ekrani tamamen kaplayan (buyutulmemis) pencere: tam ekran oyun / video
                    fullscreen = !Native.IsZoomed(fg) && fr.left <= b.left && fr.top <= b.top && fr.right >= b.right && fr.bottom >= b.bottom;
                }
            }

            fullscreenHere = fullscreen;
            // alttaki cizginin uzerine gelince ortaya cik
            if (dockHidden && cursorHere && !fullscreen && Settings.Current.DockLine && c.y >= b.bottom - 9 * scale && Math.Abs(c.x - screen.CenterX) < 84 * scale) return true;
            // bu ekranin alt kenarina dokununca ortaya cik (tam ekran oyun/videoda degil)
            if (cursorHere && !fullscreen && c.y >= b.bottom - 2) return true;
            // gorunurken fare dock seridinde ise acik kal
            if (!dockHidden && c.x >= dr.left - 10 && c.x <= dr.right + 10 && c.y >= dr.top - 20 && c.y <= b.bottom) return true;
            if (!fgValid) return true; // masaustu: goster

            // on plandaki pencere dock'un alanina degiyor mu?
            bool overlap = fr.left < dr.right && fr.right > dr.left && fr.top < dr.bottom && fr.bottom > dr.top;
            return !overlap;
        }
    }
}
