using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FloatingDock
{
    class StartApp
    {
        public string Name = "", Id = "", Kind = Dil.T("Uygulama");
        public string IconPath;            // ikon icin kabuk yolu
        public Action Run;
    }

    /// <summary>
    /// Tam ekran Baslat (kil): arkadaki masaustu bulaniklasir; buyuk saat ve selamlama, arama, hava ve muzik icin genis
    /// canli kutular, ikonun kendi renginden pastel uygulama kutulari. Sayfalar: sabitlenenler, son dosyalar, tum uygulamalar
    /// (fare tekerlegi ya da alttaki noktalar). Yazmaya baslayinca arama sonuclari gelir.
    /// </summary>
    class StartMenu : Flyout
    {
        internal static readonly string PinFile = Path.Combine(Store.DataDir, "start-pins.txt");
        const double TileSize = 100, TileRadius = 32, Cell = 140;

        readonly TextBox search = new TextBox();
        readonly TextBlock placeholder = Text(Dil.T("Uygulama, ayar veya dosya ara"), Theme.BodyLarge, Theme.TextTertiary);
        readonly Grid middle = new Grid();
        readonly StackPanel home = new StackPanel();
        readonly UniformGrid pinGrid = new UniformGrid { Columns = 6, Width = 6 * Cell };
        readonly UniformGrid recentGrid = new UniformGrid { Columns = 2, Width = 860 };
        readonly ScrollViewer recentView;
        readonly StackPanel liveRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 30) };
        readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock bigClock = new TextBlock { FontSize = 60, LineHeight = 60, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, HorizontalAlignment = HorizontalAlignment.Center };
        int page;
        readonly StackPanel allList = new StackPanel();
        readonly ScrollViewer allView;
        readonly StackPanel results = new StackPanel();
        readonly ScrollViewer resultsView;
        readonly Border powerMenu;
        readonly Border allBtn;
        readonly TextBlock sectionTitle;
        readonly TextBlock allBtnText = Text(Dil.T("Tüm uygulamalar"), Theme.Body, Theme.TextPrimary);
        readonly TextBlock allBtnIcon = Icon("", 10, Theme.TextSecondary);

        // ---- v1.6: Winter Baslat (boyut, konum, ton, kenar seridi, oyunlar, kategoriler) ----
        readonly Grid rootGrid = new Grid();
        readonly Border tintLayer = new Border();
        readonly Border panel = new Border();
        readonly Grid page0 = new Grid { MaxWidth = 1500 };
        readonly StackPanel clockBox = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        readonly Grid searchWell = new Grid { Width = 620, Height = 56, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 0) };
        readonly StackPanel powerRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        readonly Border railHost = new Border();
        readonly StackPanel rail = new StackPanel { Margin = new Thickness(10, 18, 6, 18) };
        readonly List<(int page, Border btn)> railPages = new List<(int, Border)>();
        readonly StackPanel gamesList = new StackPanel();
        ScrollViewer gamesView;
        readonly WrapPanel recentApps = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBlock recentAppsHead = Text(Dil.T("Son kullanılan uygulamalar"), 22, Theme.TextPrimary, Theme.Heavy);
        readonly TextBlock recentFilesHead = Text(Dil.T("Önerilen dosyalar"), 22, Theme.TextPrimary, Theme.Heavy);
        readonly Border confirmBox = new Border { Visibility = Visibility.Collapsed };
        int maxPins = 18;
        /// <summary>Ana sayfanin altinda: calisma alanlari ve son dosyalar (yer varsa).</summary>
        readonly StackPanel areaRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        readonly UniformGrid homeFiles = new UniformGrid { Rows = 1, Margin = new Thickness(0, 14, 0, 0) };

        void BuildHomeExtras()
        {
            areaRow.Children.Clear();
            foreach (var w in FloatingDock.Settings.Current.Workspaces.Take(5))
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 9, 18, 9) };
                var g = Icon(w.Glyph, 16); g.Foreground = Theme.Brush(Theme.Accent); sp.Children.Add(g);
                var t = Text(w.Name, Theme.Body, Theme.TextPrimary, Theme.Bold); t.Margin = new Thickness(10, 0, 0, 0); t.MaxWidth = 140; sp.Children.Add(t);
                var k = w;
                var b = Clickable(sp, () => { HideFlyout(); _ = Workspaces.Open(k); }, 20, Theme.SurfaceIdle);
                b.Margin = new Thickness(5, 0, 5, 0); b.ToolTip = Dil.T("Çalışma alanını aç");
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Çalışma alanı: {0}", w.Name));
                areaRow.Children.Add(b);
            }
            areaRow.Visibility = areaRow.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            homeFiles.Children.Clear();
            if (FloatingDock.Settings.Current.StartSuggestedFiles)
                foreach (var f in RecentFiles(3)) homeFiles.Children.Add(FileCard(f));
            Relayout();
        }

        List<StartApp> apps = new List<StartApp>();
        List<string> pins;
        List<(StartApp app, Border row)> shown = new List<(StartApp, Border)>();
        int sel;
        bool showingAll;

        public StartMenu() : base("FloatingDockStart")
        {
            // tam ekran: kil kart yerine arkadaki masaustunu bulaniklastiran sistem akriligi
            AllowsTransparency = false;
            Glass.Setup(this);
            SourceInitialized += (s, e) => Glass.ApplyFullscreenGlass(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            SizeToContent = SizeToContent.Manual;
            TextElement.SetFontFamily(this, Theme.Ui);
            TextElement.SetFontWeight(this, Theme.Regular);
            var name = Program.Demo ? Dil.T("Kullanıcı") : UserName();
            userName = name.Split(' ')[0];

            var root = rootGrid;
            // akriligin ustune kil zemini (ton ve opaklik Kisisellestirme Merkezi'nden); panel modunda yalniz hafif karartma
            root.Children.Add(tintLayer);
            root.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == root || e.OriginalSource == tintLayer || e.OriginalSource == panel && panel.Background == null) HideFlyout(); };
            var shell = new Grid();
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            shell.ColumnDefinitions.Add(new ColumnDefinition());
            panel.Child = shell;
            root.Children.Add(panel);
            BuildRail();
            shell.Children.Add(railHost);
            page0.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page0.RowDefinitions.Add(new RowDefinition());
            page0.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(page0, 1);
            shell.Children.Add(page0);
            root.SizeChanged += (s, e) => ApplyLayout();
            middle.SizeChanged += (s, e) => Relayout();

            // ---- ust: ortada saat + selamlama, altinda genis arama ----
            var head = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var hl = clockBox;
            bigClock.FontFamily = Theme.Ui; bigClock.FontWeight = Theme.Heavy; bigClock.Foreground = Theme.Fg();
            System.Windows.Documents.Typography.SetNumeralAlignment(bigClock, FontNumeralAlignment.Tabular);
            hl.Children.Add(bigClock);
            hud.FontWeight = Theme.Bold; hud.FontSize = 17; hud.Margin = new Thickness(0, 6, 0, 0); hud.HorizontalAlignment = HorizontalAlignment.Center;
            hl.Children.Add(hud);
            head.Children.Add(hl);

            search.FontSize = 18; search.FontFamily = Theme.Ui; search.FontWeight = Theme.Bold; search.Foreground = Theme.Fg(); search.CaretBrush = Theme.Brush(Theme.Accent);
            search.Background = Brushes.Transparent; search.BorderThickness = new Thickness(0); search.Padding = new Thickness(0);
            search.SelectionBrush = Theme.Brush(Accent);
            System.Windows.Automation.AutomationProperties.SetName(search, Dil.T("Uygulama, ayar ya da dosya ara"));
            search.VerticalContentAlignment = VerticalAlignment.Center;
            search.TextChanged += (s, e) => OnSearch();
            placeholder.Text = Dil.T("Yazmaya başla…"); placeholder.FontSize = 18; placeholder.FontWeight = Theme.Bold;
            placeholder.IsHitTestVisible = false;
            var sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.ColumnDefinitions.Add(new ColumnDefinition());
            var mag = Icon("", 18); mag.Foreground = Theme.Brush(Theme.Accent); mag.Margin = new Thickness(0, 0, 14, 0);
            sg.Children.Add(mag);
            var sbox = new Grid(); sbox.Children.Add(search); sbox.Children.Add(placeholder);
            Grid.SetColumn(sbox, 1); sg.Children.Add(sbox);
            // gomuk (ic golgeli) arama kuyusu
            var well = searchWell;
            well.Children.Add(new Border { CornerRadius = new CornerRadius(28), Background = Theme.Brush(Theme.Field), Effect = Theme.ClayShadow(18, 5) });
            well.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(28), IsHitTestVisible = false, BorderThickness = new Thickness(0, 2.5, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromArgb(Theme.Dark ? (byte)70 : (byte)26, Theme.Shadow.R, Theme.Shadow.G, Theme.Shadow.B))
            });
            well.Children.Add(new Border { Padding = new Thickness(22, 0, 22, 0), Child = sg });
            head.Children.Add(well);
            page0.Children.Add(head);

            // ---- orta: canli kutular + sabitlenenler | son dosyalar | tum uygulamalar | sonuclar ----
            home.HorizontalAlignment = HorizontalAlignment.Center;
            home.VerticalAlignment = VerticalAlignment.Center;
            home.Children.Add(liveRow);
            home.Children.Add(pinGrid);
            home.Children.Add(areaRow);
            home.Children.Add(homeFiles);
            middle.Children.Add(home);
            recentGrid.HorizontalAlignment = HorizontalAlignment.Center;
            var recWrap = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            recentAppsHead.Margin = new Thickness(6, 0, 0, 10);
            recWrap.Children.Add(recentAppsHead);
            recentApps.Margin = new Thickness(0, 0, 0, 22);
            recWrap.Children.Add(recentApps);
            recentFilesHead.Margin = new Thickness(6, 0, 0, 14);
            recWrap.Children.Add(recentFilesHead);
            recWrap.Children.Add(recentGrid);
            recentView = new ScrollViewer { Content = recWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Visibility = Visibility.Collapsed, PanningMode = PanningMode.VerticalOnly };
            middle.Children.Add(recentView);
            allList.Width = 760;
            allView = new ScrollViewer { Content = allList, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Visibility = Visibility.Collapsed, PanningMode = PanningMode.VerticalOnly, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 16) };
            middle.Children.Add(allView);
            results.Width = 760;
            resultsView = new ScrollViewer { Content = results, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 16) };
            middle.Children.Add(resultsView);
            gamesList.Width = 760;
            gamesView = new ScrollViewer { Content = gamesList, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Visibility = Visibility.Collapsed, PanningMode = PanningMode.VerticalOnly, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 16) };
            middle.Children.Add(gamesView);
            Grid.SetRow(middle, 1);
            page0.Children.Add(middle);
            // fare tekerlegi: sayfalar arasinda gecis (liste sayfalari kendi icinde kayar)
            middle.PreviewMouseWheel += (s, e) =>
            {
                if (search.Text.Length > 0 || page == 3) return;
                if (page == 2 && !(e.Delta > 0 && allView.VerticalOffset <= 0)) return;
                Page(Math.Clamp(page + (e.Delta > 0 ? -1 : 1), 0, 2));
                e.Handled = true;
            };

            // ---- alt: kullanici | sayfa noktalari | guc ----
            var foot = new Grid();
            foot.ColumnDefinitions.Add(new ColumnDefinition());
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foot.ColumnDefinitions.Add(new ColumnDefinition());
            var av = new Grid { Width = 40, Height = 40 };
            av.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = Theme.Brush(Theme.Accent), Effect = Theme.ClayShadow(10, 3) });
            av.Children.Add(Theme.ClayLight(20));
            av.Children.Add(new TextBlock { Text = name.Substring(0, 1).ToUpper(Dil.Culture), Foreground = Theme.Brush(Theme.OnAccent), FontSize = 17, FontWeight = Theme.Heavy, FontFamily = Theme.Ui, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            var who = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 6, 18, 6) };
            who.Children.Add(av);
            var wn = Text(name, 16, Theme.TextPrimary, Theme.Bold); wn.Margin = new Thickness(10, 0, 0, 0);
            who.Children.Add(wn);
            var whoBtn = Clickable(who, () => Run(() => Shell("ms-settings:accounts")), 26, Theme.SurfaceIdle);
            whoBtn.HorizontalAlignment = HorizontalAlignment.Left;
            whoBtn.ToolTip = Dil.T("Hesap ayarları · sağ tık: oturumu kapat");
            var um = new ContextMenu();
            var so = new MenuItem { Header = Dil.T("Oturumu kapat") }; so.Click += (s, e) => Run(() => ExitWindowsEx(0, 0)); um.Items.Add(so);
            whoBtn.ContextMenu = um;
            foot.Children.Add(whoBtn);
            Grid.SetColumn(dots, 1); foot.Children.Add(dots);
            Grid.SetColumn(powerRow, 2); foot.Children.Add(powerRow);
            Grid.SetRow(foot, 2);
            page0.Children.Add(foot);
            BuildDots();

            // eski kodla uyum: "Tum uygulamalar" dugmesi ve guc menusu artik sayfalarda / alt seritte
            allBtn = new Border { Child = new StackPanel() };
            sectionTitle = new TextBlock();
            powerMenu = new Border { Visibility = Visibility.Collapsed };

            confirmBox.HorizontalAlignment = HorizontalAlignment.Center;
            confirmBox.VerticalAlignment = VerticalAlignment.Center;
            root.Children.Add(confirmBox);
            Content = root;
            ApplyLayout();
            PreviewKeyDown += OnKey;
            // uygulama listesini ve ikonlari simdiden yukle: ilk acilista bos gorunmesin
            Dispatcher.BeginInvoke(new Action(() => _ = LoadAsync()), DispatcherPriority.ApplicationIdle);
            PreviewTextInput += (s, e) => { if (!search.IsKeyboardFocused && Settings.Current.SearchTypeToStart) { search.Focus(); } };
            clockTimer.Tick += (s, e) => UpdateHeader();
            Weather.Changed += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) BuildLive(); }));
            Hub.MediaChanged += m => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) BuildLive(); }));
        }

        // ---- sayfalar ----
        void BuildDots()
        {
            dots.Children.Clear();
            var names = new[] { Dil.T("Sabitlenenler"), Dil.T("Son kullanılanlar"), Dil.T("Tüm uygulamalar") };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                bool on = i == page && search.Text.Length == 0;
                var d = new Border { Width = on ? 34 : 12, Height = 12, CornerRadius = new CornerRadius(6), Background = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeDefault) };
                var b = Clickable(new Border { Padding = new Thickness(6, 14, 6, 14), Child = d }, () => { search.Text = ""; Page(k); }, 12);
                b.ToolTip = names[i];
                System.Windows.Automation.AutomationProperties.SetName(b, names[i] + (on ? Dil.T(", şu an") : ""));
                dots.Children.Add(b);
            }
        }

        void Page(int p)
        {
            if (p == 2 && page != 2) BuildAll();
            if (p == 1) BuildRecent();
            if (p == 3) BuildGames();
            page = p;
            showingAll = p == 2;
            Swap(p == 0 ? home : p == 1 ? (UIElement)recentView : p == 2 ? allView : gamesView);
            BuildDots();
            foreach (var (pg, b) in railPages)
            {
                bool on = pg == p && search.Text.Length == 0;
                b.Tag = on ? Theme.SurfaceSelected : (byte)0;
                b.Background = Theme.Ink(on ? Theme.SurfaceSelected : (byte)0);
            }
        }

        // ---- canli kutular: hava + calan muzik ----
        void BuildLive()
        {
            liveRow.Children.Clear();
            var w = Weather.Current;
            if (w != null)
            {
                var (f, ink) = Theme.PastelColors(Theme.Pastel.Sky);
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24, 0, 24, 0), VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(Weather.Icon(w.Code, w.IsDay, 58, Theme.Brush(ink)));
                var tx = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                var t = Text(Weather.Temp(w.Temp), 34, null, Theme.Heavy); t.Foreground = Theme.Brush(ink);
                tx.Children.Add(t);
                // yagis yaklasiyorsa onu, yoksa durumu yaz (kutuya sigsin)
                var nc = Weather.RainStart(w, out _, out _) ? Weather.NowcastText(w) : Weather.Describe(w.Code);
                var d = Text(nc, Theme.Body, null, Theme.Bold); d.Foreground = Theme.Brush(ink); d.MaxWidth = 170;
                tx.Children.Add(d);
                sp.Children.Add(tx);
                liveRow.Children.Add(Wide(sp, f, Dil.F("Hava durumu: {0}, {1}", w.Place, Weather.Temp(w.Temp)), () => { HideFlyout(); CalendarFlyout.OpenWeather?.Invoke(); }));
            }
            var m = Hub.CurrentMedia;
            if (m != null)
            {
                var g = new Grid { Margin = new Thickness(18, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var art = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(24), Background = new LinearGradientBrush(Color.FromRgb(0xF4, 0x72, 0xB6), Theme.Accent, 45) };
                var img = m.Art != null ? IslandWindow.Decode(m.Art, 152) : null;
                if (img != null) art.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
                g.Children.Add(art);
                var tx = new StackPanel { Margin = new Thickness(16, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                var t = Text(m.Title, 18, null, Theme.Heavy); t.Foreground = Brushes.White;
                var a = Text(m.Artist + " · " + IslandWindow.FriendlySource(m.SourceId), Theme.Body, null, Theme.Bold); a.Foreground = new SolidColorBrush(Color.FromRgb(0xD9, 0xD4, 0xE3));
                tx.Children.Add(t); tx.Children.Add(a);
                Grid.SetColumn(tx, 1); g.Children.Add(tx);
                var pi = new TextBlock { Text = m.Playing ? "" : "", FontFamily = Theme.Icons, FontSize = 16, Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x2F, 0x3A)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var pb = Clickable(new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(24), Background = Brushes.White, Child = pi }, () => Hub.Media.PlayPause(), 24);
                pb.ToolTip = Dil.T("Oynat / duraklat");
                Grid.SetColumn(pb, 2); g.Children.Add(pb);
                liveRow.Children.Add(Wide(g, Color.FromRgb(0x33, 0x2F, 0x3A), Dil.F("Şimdi çalıyor: {0}", m.Title), () => { HideFlyout(); Hub.OpenPlayer?.Invoke(); }));
            }
            Relayout();
        }

        /// <summary>Iki kutu genisliginde kil kutu (canli icerik icin).</summary>
        Border Wide(UIElement content, Color fill, string name, Action click)
        {
            var g = new Grid { Width = 2 * Cell - 20, Height = TileSize };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(TileRadius), Background = Theme.Brush(fill), Effect = Theme.ClayShadow(24, 9) });
            g.Children.Add(Theme.ClayLight(TileRadius));
            g.Children.Add(content);
            var b = Clickable(g, click, TileRadius);
            b.Margin = new Thickness(10, 0, 10, 0);
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            return b;
        }

        // ---- ust bilgi ----
        readonly TextBlock greeting = Text("", Theme.Title, Theme.TextPrimary, FontWeights.SemiBold);
        readonly TextBlock hud = Text("", Theme.Body, Theme.TextSecondary);
        readonly TextBlock status = Text("", Theme.Caption, Theme.TextTertiary);
        readonly DispatcherTimer clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        string userName = "";

        void UpdateHeader()
        {
            var tr = Dil.Culture;
            var n = DateTime.Now;
            string hi = n.Hour >= 5 && n.Hour < 12 ? Dil.T("Günaydın") : n.Hour < 18 && n.Hour >= 12 ? Dil.T("İyi günler") : n.Hour >= 18 && n.Hour < 22 ? Dil.T("İyi akşamlar") : Dil.T("İyi geceler");
            bigClock.Text = n.ToString("HH:mm", tr);
            var d = n.ToString("dddd d MMMM", tr);
            hud.Text = hi + ", " + userName + " · " + char.ToUpper(d[0], tr) + d.Substring(1);
            status.Text = apps.Count > 0 ? Dil.F("{0} uygulama yüklü", apps.Count) : "";
        }

        // ---------------- acilis ----------------
        protected override void OnOpening()
        {
            search.Text = "";
            // sabitlemeler Kisisellestirme Merkezi'nden degismis olabilir
            var fp = LoadPins();
            if (fp.Count > 0 && pins != null && !fp.SequenceEqual(pins)) { pins = fp; if (apps.Count > 0) BuildPins(); }
            ApplyLayout();
            confirmBox.Visibility = Visibility.Collapsed;
            Page(0);
            if (apps.Count > 0) _ = RefreshAppsAsync();
            BuildLive();
            BuildHomeExtras();
            UpdateHeader(); clockTimer.Start();
            Stagger(liveRow.Children, 30, 60);
            Stagger(pinGrid.Children, 14, 100);
            Dispatcher.BeginInvoke(new Action(() => { search.Focus(); Keyboard.Focus(search); }), DispatcherPriority.Input);
        }

        protected override void OnClosing() => clockTimer.Stop();

        async Task LoadAsync()
        {
            pins = LoadPins();
            await RefreshAppsAsync();
        }

        async Task RefreshAppsAsync()
        {
            var list = await EnumerateAppsAsync();
            if (list.Count == 0) return;
            apps = list;
            if (pins == null || pins.Count == 0) { pins = DefaultPins(apps); SavePins(); }
            BuildPins();
            foreach (var id in pins) { var a = apps.FirstOrDefault(x => x.Id == id); if (a != null) _ = ShellIcons.GetAsync(a.IconPath); }
            if (showingAll) BuildAll();
            if (search.Text.Length > 0) OnSearch();
        }

        // ---------------- uygulama listesi (shell:AppsFolder) ----------------
        internal static Task<List<StartApp>> EnumerateAppsAsync()
        {
            var tcs = new TaskCompletionSource<List<StartApp>>();
            var t = new Thread(() =>
            {
                var list = new List<StartApp>();
                try
                {
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    dynamic folder = sh.NameSpace("shell:::{4234d49b-0245-4df3-b780-3893943456e1}");
                    foreach (dynamic it in folder.Items())
                    {
                        string n = it.Name, id = it.Path;
                        if (string.IsNullOrWhiteSpace(n) || string.IsNullOrWhiteSpace(id)) continue;
                        if (id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                        var low = n.ToLowerInvariant();
                        if (low.Contains("uninstall") || low.Contains(Dil.T("kaldır")) || low.Contains("readme") || low.Contains("benioku")) continue;
                        string full = "shell:AppsFolder\\" + id;
                        list.Add(new StartApp { Name = n, Id = id, IconPath = full, Run = () => Shell("explorer.exe", full) });
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
                tcs.TrySetResult(list.GroupBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).Select(g => g.First())
                                     .OrderBy(a => a.Name, StringComparer.Create(Dil.Culture, true)).ToList());
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            return tcs.Task;
        }

        static List<string> DefaultPins(List<StartApp> all)
        {
            string[] wanted =
            {
                "Microsoft Edge", "Dosya Gezgini|File Explorer", "Ayarlar|Settings", "Microsoft Store", "Fotoğraflar|Photos",
                "Hesap Makinesi|Calculator", "Not Defteri|Notepad", "Paint", "Terminal", "Ekran Alıntısı Aracı|Snipping Tool",
                "Spotify", "WhatsApp", "Visual Studio Code", "Discord", "Steam", "Google Chrome", "Word", "Excel"
            };
            var res = new List<string>();
            foreach (var w in wanted)
            {
                var names = w.Split('|');
                var a = all.FirstOrDefault(x => names.Any(n => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)))
                     ?? all.FirstOrDefault(x => names.Any(n => x.Name.StartsWith(n, StringComparison.OrdinalIgnoreCase)));
                if (a != null && !res.Contains(a.Id)) res.Add(a.Id);
            }
            return res.Take(18).ToList();
        }

        internal static List<string> LoadPins()
        {
            try { return File.Exists(PinFile) ? File.ReadAllLines(PinFile).Where(l => l.Trim().Length > 0).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        void SavePins()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(PinFile)); File.WriteAllLines(PinFile, pins); } catch { }
        }

        void TogglePin(StartApp a)
        {
            if (pins.Contains(a.Id)) pins.Remove(a.Id); else pins.Add(a.Id);
            SavePins();
            BuildPins();
        }

        // ---------------- gorunumler ----------------
        void BuildPins()
        {
            pinGrid.Children.Clear();
            foreach (var a in pins.Select(id => apps.FirstOrDefault(x => x.Id == id)).Where(a => a != null).Take(maxPins))
                pinGrid.Children.Add(Tile(a));
            // satir sayisini sabit tut (3 satir) ki arayuz zıplamasın
            while (pinGrid.Children.Count % pinGrid.Columns != 0) pinGrid.Children.Add(new Border { Height = 92 }); // son satiri tamamla
            Relayout(); // son dosyalar icin kalan yer degismis olabilir
            Refreshed?.Invoke();
        }

        UIElement Tile(StartApp a)
        {
            // kil kutu: ikonun kendi rengine en yakin pastel dolgu, kabarik golge; alti etiket
            var fill = new SolidColorBrush(Theme.PastelColors(Theme.Pastel.Lilac).fill);
            var box = new Grid { Width = TileSize, Height = TileSize, HorizontalAlignment = HorizontalAlignment.Center };
            box.Children.Add(new Border { CornerRadius = new CornerRadius(TileRadius), Background = fill, Effect = Theme.ClayShadow(22, 8) });
            box.Children.Add(Theme.ClayLight(TileRadius));
            var img = (Image)AppImage(a, 56, src => fill.Color = Theme.PastelColors(Theme.PastelOf(src)).fill);
            box.Children.Add(img);
            var p = new StackPanel { Margin = new Thickness(6, 8, 6, 8) };
            p.Children.Add(box);
            var t = Text(a.Name, 14, Theme.TextPrimary, Theme.Bold);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.TextAlignment = TextAlignment.Center;
            t.MaxWidth = Cell - 10;
            t.Margin = new Thickness(0, 12, 0, 0);
            p.Children.Add(t);
            var b = Clickable(p, () => Launch(a), 30);
            b.Margin = new Thickness(0, 0, 0, 14);
            b.ToolTip = a.Name;
            System.Windows.Automation.AutomationProperties.SetName(b, a.Name);
            b.ContextMenu = ItemMenu(a);
            Draggable(b, a, this);
            return b;
        }

        /// <summary>Surukle-birak ile siralama.</summary>
        internal void Draggable(Border b, StartApp a, Window on)
        {
            Point down = default; bool pressed = false;
            b.PreviewMouseLeftButtonDown += (s, e) => { down = e.GetPosition(on); pressed = true; };
            b.PreviewMouseLeftButtonUp += (s, e) => pressed = false;
            b.PreviewMouseMove += (s, e) =>
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                var v = e.GetPosition(on) - down;
                if (Math.Abs(v.X) < 8 && Math.Abs(v.Y) < 8) return;
                pressed = false;
                b.Opacity = 0.45;
                try { DragDrop.DoDragDrop(b, new DataObject("fd-pin", a.Id), DragDropEffects.Move); } catch (Exception ex) { Program.Log(ex); }
                b.Opacity = 1;
            };
            b.AllowDrop = true;
            b.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent("fd-pin") ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            b.Drop += (s, e) =>
            {
                if (!(e.Data.GetData("fd-pin") is string from) || from == a.Id) return;
                int to = pins.IndexOf(a.Id);
                pins.Remove(from);
                pins.Insert(Math.Clamp(to, 0, pins.Count), from);
                SavePins();
                BuildPins();
                e.Handled = true;
            };
        }

        internal ContextMenu ItemMenu(StartApp a)
        {
            if (a.Kind != Dil.T("Uygulama")) return null;
            var m = new ContextMenu();
            var pin = new MenuItem();
            m.Opened += (s, e) => pin.Header = pins != null && pins.Contains(a.Id) ? Dil.T("Başlangıçtan kaldır") : Dil.T("Başlangıca sabitle");
            pin.Click += (s, e) => TogglePin(a);
            m.Items.Add(pin);
            var st = Settings.Current;
            var cat = new MenuItem { Header = Dil.T("Kategoriye ekle") };
            m.Items.Add(cat);
            var game = new MenuItem();
            game.Click += (s, e) =>
            {
                bool now = IsGame(a);
                st.StartGames.Remove(a.Id); st.StartNotGames.Remove(a.Id);
                (now ? st.StartNotGames : st.StartGames).Add(a.Id);
                st.Save();
                if (page == 3) BuildGames();
            };
            m.Items.Add(game);
            m.Opened += (s, e) =>
            {
                game.Header = IsGame(a) ? Dil.T("Oyunlardan çıkar") : Dil.T("Oyunlara ekle");
                cat.Items.Clear();
                foreach (var kv in st.StartCategories.OrderBy(k => k.Key))
                {
                    var name = kv.Key;
                    var it = new MenuItem { Header = name, IsCheckable = true, IsChecked = kv.Value.Contains(a.Id) };
                    it.Click += (s2, e2) =>
                    {
                        var list = st.StartCategories[name];
                        if (list.Contains(a.Id)) list.Remove(a.Id); else list.Add(a.Id);
                        st.Save();
                        if (showingAll) BuildAll();
                    };
                    cat.Items.Add(it);
                }
                if (cat.Items.Count > 0) cat.Items.Add(new Separator());
                var make = new MenuItem { Header = Dil.T("Yeni kategori… (Kişiselleştirme Merkezi)") };
                make.Click += (s2, e2) => { HideFlyout(); Leaving?.Invoke(); PersonalizationCenter.Open("baslat"); };
                cat.Items.Add(make);
            };
            m.Items.Add(new Separator());
            var un = new MenuItem { Header = Dil.T("Bilgisayardan kaldır…") };
            un.Click += (s, e) => Run(() => Shell("ms-settings:appsfeatures"));
            m.Items.Add(un);
            return m;
        }

        internal static UIElement AppImage(StartApp a, double size) => AppImage(a, size, null);

        /// <summary>Kabuk ikonu (onbellekte yoksa arka planda yuklenir); loaded: ikon gelince (renk icin).</summary>
        static UIElement AppImage(StartApp a, double size, Action<ImageSource> loaded)
        {
            var img = new Image { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            if (a.IconPath == null) return img;
            var c = ShellIcons.Cached(a.IconPath);
            if (c != null) { img.Source = c; loaded?.Invoke(c); }
            else
            {
                img.Opacity = 0;
                ShellIcons.GetAsync(a.IconPath).ContinueWith(t =>
                    img.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        img.Source = t.Result;
                        if (t.Result != null) loaded?.Invoke(t.Result);
                        img.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Theme.D(Theme.Normal)));
                    })));
            }
            return img;
        }

        static readonly HashSet<string> Junk = new HashSet<string> { "pdb", "tmp", "log", "migrated", "db", "db-wal", "db-shm", "wal", "shm", "cache", "dat", "ini", "lock", "bak", "etl" };

        /// <summary>Sadece test icin: arama kutusuna yaz / tum uygulamalari ac.</summary>
        public void TestQuery(string q)
        {
            if (q == "*") ShowAll(true);
            else if (q == "@oyunlar") Page(3);
            else if (q == "@son") Page(1);
            else search.Text = q;
        }

        void BuildRecent()
        {
            var st = FloatingDock.Settings.Current;
            recentApps.Children.Clear();
            if (st.StartRecentApps)
                foreach (var a in st.StartRecentList.Select(id => apps.FirstOrDefault(x => x.Id == id)).Where(a => a != null).Take(8))
                {
                    var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 9, 16, 9) };
                    sp.Children.Add(new Border { Width = 30, Height = 30, Child = AppImage(a, 26) });
                    var t = Text(a.Name, Theme.Body, Theme.TextPrimary, Theme.Bold); t.Margin = new Thickness(10, 0, 0, 0); t.MaxWidth = 150;
                    sp.Children.Add(t);
                    var b = Clickable(sp, () => Launch(a), Theme.RadiusLg, Theme.SurfaceIdle);
                    b.Margin = new Thickness(6); b.ToolTip = a.Name; b.ContextMenu = ItemMenu(a);
                    recentApps.Children.Add(b);
                }
            if (st.StartRecentApps && recentApps.Children.Count == 0)
            {
                var e0 = Text(Dil.T("Başlat'tan açtığın uygulamalar burada görünür."), Theme.Body, Theme.TextTertiary); e0.Margin = new Thickness(8, 0, 0, 0);
                recentApps.Children.Add(e0);
            }
            recentAppsHead.Visibility = recentApps.Visibility = st.StartRecentApps ? Visibility.Visible : Visibility.Collapsed;
            recentFilesHead.Visibility = recentGrid.Visibility = st.StartSuggestedFiles ? Visibility.Visible : Visibility.Collapsed;
            recentGrid.Children.Clear();
            if (!st.StartSuggestedFiles) return;
            var items = RecentFiles(12);
            if (items.Count == 0)
            {
                var e = Text(Dil.T("Henüz yeni bir dosya açılmadı."), Theme.Body, Theme.TextTertiary);
                e.Margin = new Thickness(4, 4, 0, 0);
                recentGrid.Children.Add(e);
                return;
            }
            foreach (var f in items) recentGrid.Children.Add(FileCard(f));
        }

        internal static List<FileInfo> RecentFiles(int max)
        {
            var items = new List<FileInfo>();
            try
            {
                var dir = new DirectoryInfo(Program.Demo ? DemoRecent() : Environment.GetFolderPath(Environment.SpecialFolder.Recent));
                foreach (var f in dir.GetFiles(Program.Demo ? "*.*" : "*.lnk").OrderByDescending(f => f.LastWriteTime))
                {
                    var n = Program.Demo ? f.Name : Path.GetFileNameWithoutExtension(f.Name);
                    if (!Path.HasExtension(n) || n.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue; // klasor/baglanti degil, dosya
                    if (Junk.Contains(Path.GetExtension(n).TrimStart('.').ToLowerInvariant()) || n.StartsWith(".")) continue;   // teknik dosyalar
                    items.Add(f);
                    if (items.Count == max) break;
                }
            }
            catch { }
            return items;
        }

        Border FileCard(FileInfo f)
        {
                var g = new Grid { Margin = new Thickness(12, 10, 12, 10) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var a = new StartApp { IconPath = f.FullName };
                g.Children.Add(new Border { Width = 32, Height = 32, Child = AppImage(a, 28) });
                var tp = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                tp.Children.Add(Text(Path.GetFileNameWithoutExtension(f.Name), Theme.BodyLarge, Theme.TextPrimary, Theme.Bold));
                tp.Children.Add(Text(Ago(f.LastWriteTime), Theme.Caption, Theme.TextTertiary));
                Grid.SetColumn(tp, 1); g.Children.Add(tp);
                var path = f.FullName;
                var card = Clickable(g, () => Run(() => Shell(path)), Theme.RadiusLg, Theme.SurfaceIdle);
                card.Margin = new Thickness(6);
                card.ToolTip = f.Name;
                return card;
        }

        static string DemoRecent()
        {
            var dir = Path.Combine(Path.GetTempPath(), "fd-demo-recent-" + Dil.Code);
            Directory.CreateDirectory(dir);
            var names = new[] { (Dil.T("Proje sunumu.pptx"), 0.3), (Dil.T("Bütçe 2026.xlsx"), 2), (Dil.T("Tatil fotoğrafı.jpg"), 20), (Dil.T("Ödev raporu.docx"), 30), (Dil.T("Notlar.txt", "Notes.txt"), 50), (Dil.T("Kılavuz.pdf"), 80) };
            foreach (var (n, h) in names) { var p = Path.Combine(dir, n); if (!File.Exists(p)) File.WriteAllText(p, ""); File.SetLastWriteTime(p, DateTime.Now.AddHours(-h)); }
            return dir;
        }

        internal static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return Dil.T("Az önce");
            if (d.TotalHours < 1) return Dil.F("{0} dk önce", (int)d.TotalMinutes);
            if (d.TotalDays < 1) return Dil.F("{0} saat önce", (int)d.TotalHours);
            if (d.TotalDays < 2) return Dil.T("Dün");
            return t.ToString("d MMMM", Dil.Culture);
        }

        void ShowAll(bool on) => Page(on ? 2 : 0);

        void Swap(UIElement show)
        {
            // ana gorunum icerigi kadar yer kaplar; liste/sonuc gorunumleri sabit yukseklikte kaydirilir
            foreach (UIElement c in middle.Children)
            {
                bool v = c == show;
                if (v && c.Visibility != Visibility.Visible)
                {
                    c.Visibility = Visibility.Visible;
                    c.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Theme.D(Theme.Normal)));
                    var tt = new TranslateTransform(); c.RenderTransform = tt;
                    tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Theme.Motion ? 8 : 0, 0, Theme.D(Theme.Slow)) { EasingFunction = Theme.EaseOut });
                }
                else if (!v) c.Visibility = Visibility.Collapsed;
            }
        }

        void BuildAll()
        {
            allList.Children.Clear();
            var tr = Dil.Culture;
            // kullanicinin kategorileri en ustte
            foreach (var kv in FloatingDock.Settings.Current.StartCategories.OrderBy(k => k.Key, StringComparer.Create(tr, true)))
            {
                var items = kv.Value.Select(id => apps.FirstOrDefault(x => x.Id == id)).Where(a => a != null).ToList();
                if (items.Count == 0) continue;
                var ch = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 14, 10, 4) };
                ch.Children.Add(Icon("\uE8B7", 14)); ((TextBlock)ch.Children[0]).Foreground = Theme.Brush(Accent);
                var ct = Text(kv.Key, Theme.Body, Theme.TextPrimary, Theme.Heavy); ct.Margin = new Thickness(8, 0, 0, 0);
                ch.Children.Add(ct);
                allList.Children.Add(ch);
                foreach (var a in items) allList.Children.Add(Row(a, false));
            }
            foreach (var g in apps.GroupBy(a => char.IsLetter(a.Name[0]) ? char.ToUpper(a.Name[0], tr).ToString() : "#"))
            {
                // harf basligi: vurgu renginde harf + ince cizgi
                var hg = new Grid { Margin = new Thickness(12, 14, 10, 4) };
                hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                hg.ColumnDefinitions.Add(new ColumnDefinition());
                var letter = Text(g.Key, Theme.Body, Theme.TextPrimary, FontWeights.SemiBold);
                letter.Foreground = Theme.Brush(Accent);
                hg.Children.Add(letter);
                var ln = new Border { Height = 1, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Background = Theme.Ink(Theme.StrokeSubtle) };
                Grid.SetColumn(ln, 1); hg.Children.Add(ln);
                allList.Children.Add(hg);
                foreach (var a in g) allList.Children.Add(Row(a, false));
            }
            allView.ScrollToTop();
        }

        internal Border Row(StartApp a, bool showKind)
        {
            var g = new Grid { Margin = new Thickness(10, 6, 12, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(a.IconPath != null
                ? new Border { Width = 32, Height = 32, Child = AppImage(a, 24) }
                : new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(Theme.RadiusMd), Background = Theme.Ink(Theme.SurfaceHover), Child = Icon(a.Id, 15) });
            var tp = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tp.Children.Add(Text(a.Name, Theme.Body, Theme.TextPrimary));
            if (showKind) { var k = Text(a.Kind, Theme.Caption, Theme.TextTertiary); k.Margin = new Thickness(0, 1, 0, 0); tp.Children.Add(k); }
            Grid.SetColumn(tp, 1); g.Children.Add(tp);
            var b = Clickable(g, () => Launch(a), Theme.RadiusMd);
            b.Margin = new Thickness(0, 1, 0, 1);
            System.Windows.Automation.AutomationProperties.SetName(b, a.Name);
            b.ContextMenu = ItemMenu(a);
            return b;
        }

        // ---------------- v1.6: Winter Baslat ----------------
        /// <summary>Uygulamayi ac ve "son kullanilanlar"a yaz.</summary>
        internal void Launch(StartApp a)
        {
            if (a.Kind == Dil.T("Uygulama") && !string.IsNullOrEmpty(a.Id))
            {
                var st = FloatingDock.Settings.Current;
                st.StartRecentList.Remove(a.Id);
                st.StartRecentList.Insert(0, a.Id);
                if (st.StartRecentList.Count > 16) st.StartRecentList.RemoveRange(16, st.StartRecentList.Count - 16);
                st.SaveQuiet();
            }
            Run(a.Run);
        }

        static readonly string[] GameHints = { "steam", "epic games", "rungameid", "xbox", "riot", "valorant", "league of legends", "battle.net", "ubisoft",
            "ea app", "origin", "gog galaxy", "minecraft", "roblox", "fortnite", "counter-strike", "cs2", "dota", "gta", "solitaire", "candy crush", "game", "oyun" };

        bool IsGame(StartApp a)
        {
            var st = FloatingDock.Settings.Current;
            if (st.StartNotGames.Contains(a.Id)) return false;
            if (st.StartGames.Contains(a.Id)) return true;
            var n = (a.Name + " " + a.Id).ToLowerInvariant();
            if (n.Contains("steamvr") || n.Contains("gamebar") || n.Contains("game bar") || n.Contains("gaming services")) return false;
            return GameHints.Any(h => n.Contains(h));
        }

        void BuildGames()
        {
            gamesList.Children.Clear();
            var head = Text(Dil.T("Oyunlar"), 22, Theme.TextPrimary, Theme.Heavy); head.Margin = new Thickness(12, 0, 0, 4);
            gamesList.Children.Add(head);
            var games = apps.Where(IsGame).ToList();
            var hint = Text(games.Count == 0 ? Dil.T("Oyun bulunamadı. Bir uygulamaya sağ tıklayıp “Oyunlara ekle” diyebilirsin.")
                                             : Dil.F("{0} oyun ve başlatıcı · sağ tık: oyunlardan çıkar", games.Count), Theme.Body, Theme.TextTertiary);
            hint.Margin = new Thickness(12, 0, 0, 10); hint.TextWrapping = TextWrapping.Wrap;
            gamesList.Children.Add(hint);
            foreach (var a in games) gamesList.Children.Add(Row(a, false));
            gamesView.ScrollToTop();
        }

        /// <summary>Soldaki kisayol seridi: Winter logosu, sayfalar, kullanici klasorleri, Ayarlar, Denetim Masasi, Guc.</summary>
        bool railCompact;

        void BuildRail()
        {
            rail.Children.Clear(); railPages.Clear();
            bool compact = railCompact;
            var logo = WinterLogo.Create(compact ? 22 : 26, Theme.Brush(Theme.Accent));
            logo.Margin = new Thickness(0, 2, 0, compact ? 8 : 14);
            logo.ToolTip = "Winter";
            rail.Children.Add(logo);
            Border Item(string glyph, string label, Action a, int pageNo = -1)
            {
                var sp = new StackPanel { Width = compact ? 46 : 76, Margin = compact ? new Thickness(0, 9, 0, 9) : new Thickness(0, 7, 0, 6) };
                sp.Children.Add(Icon(glyph, compact ? 16 : 18, Theme.TextSecondary));
                if (!compact)
                {
                    var t = Text(label, 11, Theme.TextSecondary, Theme.Bold);
                    t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 5, 0, 0);
                    sp.Children.Add(t);
                }
                var b = Clickable(sp, a, compact ? 12 : 16);
                b.Margin = new Thickness(0, 1, 0, 1);
                b.ToolTip = label;
                System.Windows.Automation.AutomationProperties.SetName(b, label);
                if (pageNo >= 0) railPages.Add((pageNo, b));
                rail.Children.Add(b);
                return b;
            }
            void Folder(string glyph, string label, Environment.SpecialFolder f) =>
                Item(glyph, label, () => Run(() => Shell("explorer.exe", "\"" + Environment.GetFolderPath(f) + "\"")));
            Item("\uE80F", Dil.T("Ana sayfa"), () => { search.Text = ""; Page(0); }, 0);
            Item("\uE71D", Dil.T("Uygulamalar"), () => { search.Text = ""; Page(2); }, 2);
            Item("\uE7FC", Dil.T("Oyunlar"), () => { search.Text = ""; Page(3); }, 3);
            rail.Children.Add(new Border { Height = 1, Margin = new Thickness(12, compact ? 3 : 6, 12, compact ? 3 : 6), Background = Theme.Ink(Theme.StrokeSubtle) });
            Folder("\uE8A5", Dil.T("Belgeler"), Environment.SpecialFolder.MyDocuments);
            Folder("\uEB9F", Dil.T("Resimler"), Environment.SpecialFolder.MyPictures);
            Folder("\uEC4F", Dil.T("Müzik"), Environment.SpecialFolder.MyMusic);
            Folder("\uE714", Dil.T("Videolar"), Environment.SpecialFolder.MyVideos);
            rail.Children.Add(new Border { Height = 1, Margin = new Thickness(12, compact ? 3 : 6, 12, compact ? 3 : 6), Background = Theme.Ink(Theme.StrokeSubtle) });
            var set = Item("\uE713", Dil.T("Ayarlar"), () => Run(() => Shell("ms-settings:")));
            set.ToolTip = Dil.T("Windows Ayarları · sağ tık: Winter Kişiselleştirme Merkezi");
            var cm = new ContextMenu();
            var wi = new MenuItem { Header = Dil.T("Winter Kişiselleştirme Merkezi") }; wi.Click += (s, e) => { HideFlyout(); PersonalizationCenter.Open("baslat"); };
            cm.Items.Add(wi); set.ContextMenu = cm;
            // guc dugmeleri sag altta: serit yalniz gezinme icin
            Item("\uE770", Dil.T("Denetim"), () => Run(() => Shell("control.exe"))).ToolTip = Dil.T("Denetim Masası");
            railHost.Child = new ScrollViewer { Content = rail, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalAlignment = VerticalAlignment.Center };
        }

        static readonly (string key, string glyph, string name)[] PowerItems =
        {
            ("lock", "\uE72E", Dil.T("Kilitle")), ("sleep", "\uE708", Dil.T("Uyku")), ("hibernate", "\uE823", Dil.T("Hazırda beklet")),
            ("signout", "\uF3B1", Dil.T("Oturumu kapat")), ("restart", "\uE777", Dil.T("Yeniden başlat")), ("shutdown", "\uE7E8", Dil.T("Bilgisayarı kapat")),
        };

        static Action PowerAction(string key) => key switch
            {
                "lock" => () => LockWorkStation(),
                "sleep" => () => SetSuspendState(false, false, false),
                "hibernate" => () => SetSuspendState(true, false, false),
                "signout" => () => ExitWindowsEx(0, 0),
                "restart" => () => Shell("shutdown.exe", "/r /t 0"),
                _ => () => Shell("shutdown.exe", "/s /t 0"),
            };

        void DoPower(string key)
        {
            var st = FloatingDock.Settings.Current; var a = PowerAction(key);
            var name = PowerItems.First(p => p.key == key).name;
            if (st.PowerConfirm && (key == "restart" || key == "shutdown" || key == "signout")) Confirm(name + "?", Dil.T("Açık uygulamalardaki kaydedilmemiş işler kaybolabilir."), name, () => Run(a));
            else Run(a);
        }

        bool footCompact;

        void BuildPowerRow()
        {
            powerRow.Children.Clear();
            bool compact = footCompact;
            var (pf, pi) = Theme.PastelColors(Theme.Pastel.Pink);
            var keep = FloatingDock.Settings.Current.PowerButtons;
            foreach (var (key, glyph, name) in PowerItems.Where(p => keep.Contains(p.key)))
            {
                var k = key;
                var b = Round(glyph, name, () => DoPower(k), compact ? 40 : 52);
                if (key == "shutdown") { b.Background = Theme.Brush(pf); b.Tag = (byte)0; ((TextBlock)((Border)b.Child).Child).Foreground = Theme.Brush(pi); }
                powerRow.Children.Add(b);
            }
            var pc = Round("\uE771", Dil.T("Winter Kişiselleştirme Merkezi"), () => { HideFlyout(); PersonalizationCenter.Open("baslat"); }, compact ? 40 : 52);
            powerRow.Children.Insert(0, pc);
        }

        /// <summary>Onay kutusu (yeniden baslat / kapat gibi geri alinamayan islemler icin).</summary>
        void Confirm(string title, string text, string ok, Action yes)
        {
            var sp = new StackPanel { Width = 340 };
            sp.Children.Add(Text(title, 20, Theme.TextPrimary, Theme.Heavy));
            var d = Text(text, Theme.Body, Theme.TextSecondary); d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 8, 0, 18);
            sp.Children.Add(d);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var no = SecondaryButton(Dil.T("Vazgeç"), () => confirmBox.Visibility = Visibility.Collapsed);
            var go = PrimaryButton(ok, () => { confirmBox.Visibility = Visibility.Collapsed; yes(); });
            go.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(no); row.Children.Add(go);
            sp.Children.Add(row);
            confirmBox.Child = Theme.Clay(sp, Theme.Brush(Theme.Raised), Theme.RadiusXl, new Thickness(26), true, 40, 14);
            confirmBox.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() => go.Focus()), DispatcherPriority.Input);
        }

        static Color MixC(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        /// <summary>Baslat zemin tonu (temanin acik/koyu olmasina gore okunabilir kalir).</summary>
        public static Color TintColor(string tint, bool dark, Color background, Color accent) => tint switch
        {
            "accent" => MixC(background, accent, dark ? 0.2 : 0.12),
            "winter" => dark ? Color.FromRgb(0x0B, 0x14, 0x33) : Color.FromRgb(0xE6, 0xEF, 0xFF),
            "midnight" => dark ? Color.FromRgb(0x17, 0x0D, 0x2B) : Color.FromRgb(0xF0, 0xEA, 0xFB),
            _ => background,
        };

        bool blurOn = true;

        /// <summary>Kisisellestirme ayarlarini uygula: tam ekran ya da panel, konum, ton, opaklik, kose, bulaniklik, serit, saat.</summary>
        void ApplyLayout()
        {
            var st = FloatingDock.Settings.Current;
            var tint = TintColor(st.StartTint, Theme.Dark, Theme.Background, Theme.Accent);
            byte alpha = (byte)Math.Round(255 * Math.Clamp(st.StartOpacity, 30, 100) / 100.0);
            // dock'ta tema (ya da sarkinin rengi) varsa Baslat da onu giyer; ton yalniz Sade'de gecerli
            Brush Back(byte a) { var plain = new SolidColorBrush(Color.FromArgb(a, tint.R, tint.G, tint.B)); return DockLook.Panel(plain, a / 255.0); }
            bool full = st.StartWidth >= 100 && st.StartHeight >= 100;
            double W = rootGrid.ActualWidth > 0 ? rootGrid.ActualWidth : SystemParameters.PrimaryScreenWidth;
            double H = rootGrid.ActualHeight > 0 ? rootGrid.ActualHeight : SystemParameters.PrimaryScreenHeight;
            railHost.Visibility = st.StartSidebar ? Visibility.Visible : Visibility.Collapsed;
            clockBox.Visibility = st.StartShowClock ? Visibility.Visible : Visibility.Collapsed;
            if (full)
            {
                tintLayer.Background = Back(alpha);
                panel.Background = null; panel.Effect = null; panel.CornerRadius = new CornerRadius(0); panel.ClipToBounds = false;
                panel.Width = double.NaN; panel.Height = double.NaN; panel.Margin = new Thickness(0);
                panel.HorizontalAlignment = HorizontalAlignment.Stretch; panel.VerticalAlignment = VerticalAlignment.Stretch;
                page0.Margin = st.StartSidebar ? new Thickness(40, 64, 96, 40) : new Thickness(96, 64, 96, 40);
                railHost.Margin = new Thickness(18, 0, 0, 0);
            }
            else
            {
                // panel modu: masaustu hafifce kararir, menu kendi kartinda
                tintLayer.Background = new SolidColorBrush(Color.FromArgb(Theme.Dark ? (byte)70 : (byte)40, Theme.Shadow.R, Theme.Shadow.G, Theme.Shadow.B));
                panel.Background = Back(Math.Max(alpha, (byte)200));
                panel.CornerRadius = new CornerRadius(Math.Clamp(st.StartRadius, 0, 48));
                panel.Effect = Theme.ClayShadow(48, 16);
                panel.Margin = new Thickness(24, 64, 24, 96);
                panel.Width = Math.Max(560, (W - 48) * st.StartWidth / 100.0);
                panel.Height = Math.Max(420, Math.Min(H - 160, H * st.StartHeight / 100.0));
                panel.HorizontalAlignment = st.StartPosition == "left" ? HorizontalAlignment.Left : HorizontalAlignment.Center;
                panel.VerticalAlignment = st.StartPosition == "center" ? VerticalAlignment.Center : VerticalAlignment.Bottom;
                page0.Margin = new Thickness(st.StartSidebar ? 16 : 36, 28, 36, 22);
                railHost.Margin = new Thickness(6, 0, 0, 0);
            }
            if (hwnd != IntPtr.Zero && blurOn != st.StartBlur) { blurOn = st.StartBlur; Glass.SetFullscreenBlur(hwnd, blurOn); }
            // kucuk panel / alcak ekran: simge seridi, kucuk guc dugmeleri, sayfa noktalari yerine serit
            double ph = full ? H : panel.Height, pw = full ? W : panel.Width;
            bool rc = ph < 720;
            if (rc != railCompact || rail.Children.Count == 0) { railCompact = rc; BuildRail(); Page(page); }
            footCompact = !full && pw < 980;
            dots.Visibility = footCompact && st.StartSidebar ? Visibility.Collapsed : Visibility.Visible;
            clockBox.Visibility = st.StartShowClock && ph >= 600 ? Visibility.Visible : Visibility.Collapsed;
            BuildPowerRow();
        }

        /// <summary>Ortadaki alanin boyutuna gore sutun / satir sayisi ve genislikler (kucuk panel modunda tasmasin).</summary>
        void Relayout()
        {
            double w = middle.ActualWidth, h = middle.ActualHeight;
            if (w <= 0 || h <= 0) return;
            int cols = (int)Math.Clamp(Math.Floor(w / Cell), 3, 6);
            double live = liveRow.Children.Count > 0 ? TileSize + 30 : 0;
            double areas = areaRow.Visibility == Visibility.Visible ? 48 : 0;
            // alcak ekran: canli kutular sabitlenenlere yer birakmiyorsa gizlenir (muzik ve hava dock'ta, kapsulde de var)
            int want = pins == null || pins.Count == 0 ? 1 : Math.Clamp((int)Math.Ceiling(pins.Count / (double)cols), 1, 2);
            if (live > 0 && h - live - areas < want * (TileSize + 66)) live = 0;
            liveRow.Visibility = live > 0 ? Visibility.Visible : Visibility.Collapsed;
            int rows = (int)Math.Clamp(Math.Floor((h - live - areas) / (TileSize + 56)), 1, 3);
            // son dosyalar: gercekten dolu satirlardan sonra yer kaliyorsa
            int used = pins == null || pins.Count == 0 ? rows : Math.Min(rows, (int)Math.Ceiling(pins.Count / (double)cols));
            homeFiles.Width = cols * Cell;
            homeFiles.Visibility = homeFiles.Children.Count > 0 && cols >= 4 && h - live - areas - used * (TileSize + 56) >= 84 ? Visibility.Visible : Visibility.Collapsed;
            searchWell.Width = Math.Min(620, Math.Max(300, page0.ActualWidth - 40));
            recentGrid.Width = Math.Min(860, w - 20);
            recentApps.MaxWidth = Math.Min(860, w - 20);
            allList.Width = gamesList.Width = results.Width = Math.Min(760, w - 20);
            if (cols != pinGrid.Columns || cols * rows != maxPins)
            {
                pinGrid.Columns = cols;
                pinGrid.Width = cols * Cell;
                maxPins = cols * rows;
                if (pins != null && apps.Count > 0) BuildPins();
            }
        }

        protected override void AnimateFullOpen(FrameworkElement c)
        {
            var mode = FloatingDock.Settings.Current.StartAnimation;
            if (mode == "none") { BeginAnimation(OpacityProperty, null); Opacity = 1; return; }
            if (mode == "fade") return;
            if (mode == "slide")
            {
                var tt = new TranslateTransform(0, 60);
                panel.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(60, 0, Theme.D(Theme.Slow)) { EasingFunction = Theme.EaseOut });
                return;
            }
            var stf = new ScaleTransform(1.05, 1.05);
            panel.RenderTransformOrigin = new Point(0.5, 0.5);
            panel.RenderTransform = stf;
            var an = new DoubleAnimation(1.05, 1, Theme.D(Theme.Slow)) { EasingFunction = Theme.EaseOut };
            stf.BeginAnimation(ScaleTransform.ScaleXProperty, an);
            stf.BeginAnimation(ScaleTransform.ScaleYProperty, an);
        }

        // ---------------- arama ----------------
        static readonly (string name, string glyph, string uri)[] SettingsLinks =
        {
            (Dil.T("Wi-Fi ayarları"), "", "ms-settings:network-wifi"), (Dil.T("Bluetooth ve cihazlar"), "", "ms-settings:bluetooth"),
            (Dil.T("Ekran ayarları"), "", "ms-settings:display"), (Dil.T("Ses ayarları"), "", "ms-settings:sound"),
            ("Windows Update", "", "ms-settings:windowsupdate"), (Dil.T("Kişiselleştirme"), "", "ms-settings:personalization"),
            (Dil.T("Arka plan / duvar kağıdı"), "", "ms-settings:personalization-background"), (Dil.T("Renkler"), "", "ms-settings:colors"),
            (Dil.T("Yüklü uygulamalar"), "", "ms-settings:appsfeatures"), (Dil.T("Başlangıç uygulamaları"), "", "ms-settings:startupapps"),
            (Dil.T("Bildirimler"), "", "ms-settings:notifications"), (Dil.T("Güç ve pil"), "", "ms-settings:powersleep"),
            (Dil.T("Depolama"), "", "ms-settings:storagesense"), (Dil.T("Tarih ve saat"), "", "ms-settings:dateandtime"),
            (Dil.T("Dil ve bölge"), "", "ms-settings:regionlanguage"), (Dil.T("Fare"), "", "ms-settings:mousetouchpad"),
            (Dil.T("Klavye"), "", "ms-settings:typing"), (Dil.T("Yazıcılar ve tarayıcılar"), "", "ms-settings:printers"),
            (Dil.T("Gizlilik ve güvenlik"), "", "ms-settings:privacy"), (Dil.T("Hesaplar"), "", "ms-settings:accounts"),
            (Dil.T("Ağ ve internet"), "", "ms-settings:network"), (Dil.T("Varsayılan uygulamalar"), "", "ms-settings:defaultapps"),
            (Dil.T("Görev Yöneticisi"), "", "taskmgr.exe"), (Dil.T("Denetim Masası"), "", "control.exe"),
        };

        void OnSearch()
        {
            var q = search.Text.Trim();
            placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (q.Length == 0) { Page(page); return; }
            BuildDots();
            sectionTitle.Text = Dil.T("Sonuçlar");
            allBtn.Visibility = Visibility.Hidden;

            results.Children.Clear();
            shown.Clear();
            void Section(string title, IEnumerable<StartApp> items)
            {
                var list = items.ToList();
                if (list.Count == 0) return;
                var h = Text(title, Theme.Caption, Theme.TextTertiary, FontWeights.SemiBold);
                h.Margin = new Thickness(12, shown.Count == 0 ? 0 : 12, 0, 4);
                results.Children.Add(h);
                foreach (var a in list) { var r = Row(a, true); results.Children.Add(r); shown.Add((a, r)); }
            }
            foreach (var (title, items) in Query(q)) Section(title, items);
            sel = 0;
            Highlight();
            Swap(resultsView);
        }

        /// <summary>Arama sonuclari, bolum bolum (dock'tan uzayan Baslat da bunu kullanir).</summary>
        internal List<(string title, List<StartApp> items)> Query(string q)
        {
            var tr = Dil.Culture;
            int Score(string name)
            {
                var n = name.ToLower(tr); var k = q.ToLower(tr);
                if (n.StartsWith(k)) return 0;
                if (n.Split(' ', '-', '.').Any(w => w.StartsWith(k))) return 1;
                if (n.Contains(k)) return 2;
                // harfler sirayla geciyor mu ("vsc" -> Visual Studio Code)
                int i = 0; foreach (var ch in n) if (i < k.Length && ch == k[i]) i++;
                return i == k.Length && k.Length >= 2 ? 3 : 99;
            }
            var found = apps.Select(a => (a, s: Score(a.Name))).Where(x => x.s < 99).OrderBy(x => x.s).ThenBy(x => x.a.Name.Length).Select(x => x.a).Take(8).ToList();
            var sets = (FloatingDock.Settings.Current.SearchSettings ? SettingsLinks : Array.Empty<(string name, string glyph, string uri)>()).Select(st => (st, s: Score(st.name))).Where(x => x.s < 99).OrderBy(x => x.s).Take(4)
                .Select(x => new StartApp { Name = x.st.name, Id = x.st.glyph, Kind = Dil.T("Ayar"), Run = () => Shell(x.st.uri) }).ToList();
            var web = new StartApp { Name = Dil.F("\"{0}\" için web'de ara", q), Id = "", Kind = Dil.T("Varsayılan tarayıcıda açılır"), Run = () => Shell("https://www.google.com/search?q=" + Uri.EscapeDataString(q)) };
            var files = new StartApp { Name = Dil.F("\"{0}\" için dosyalarda ara", q), Id = "", Kind = Dil.T("Dosya Gezgini araması"), Run = () => Shell("explorer.exe", "\"search-ms:query=" + q.Replace("\"", "") + "&crumb=location:" + Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\"") };

            var other = new List<StartApp>();
            if (FloatingDock.Settings.Current.SearchFiles) other.Add(files);
            if (FloatingDock.Settings.Current.SearchWeb) other.Add(web);
            return new List<(string, List<StartApp>)> { (Dil.T("Uygulamalar"), found), (Dil.T("Ayarlar"), sets), (Dil.T("Diğer"), other) }.Where(x => x.Item2.Count > 0).ToList();
        }

        // ---------------- dock'tan uzayan Baslat (DockStart) icin ----------------
        /// <summary>Uygulama listesi ya da sabitlenenler degisti.</summary>
        internal event Action Refreshed;
        /// <summary>Bir sey aciliyor: acik olan Baslat kapansin.</summary>
        internal event Action Leaving;
        internal string UserLabel => userName;
        internal int AppCount => apps.Count;
        internal IReadOnlyList<StartApp> AllApps => apps;
        internal List<StartApp> Pinned() => (pins ?? new List<string>()).Select(id => apps.FirstOrDefault(x => x.Id == id)).Where(a => a != null).ToList();
        /// <summary>Acilirken: sabitlenenler baska yerden degismis, yeni uygulama kurulmus olabilir.</summary>
        internal void Sync()
        {
            var fp = LoadPins(); if (fp.Count > 0 && pins != null && !fp.SequenceEqual(pins)) pins = fp;
            if (apps.Count > 0) _ = RefreshAppsAsync();
        }
        internal void Go(string target) => Run(() => Shell(target));
        internal IEnumerable<(string key, string glyph, string name)> Powers() => PowerItems.Where(p => FloatingDock.Settings.Current.PowerButtons.Contains(p.key));
        internal void PowerNow(string key) => Run(PowerAction(key));

        void Highlight()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                var b = shown[i].row;
                bool on = i == sel;
                // secili satir: aydinlik yuzey + ince vurgu kenari (Enter ile acilacak olan)
                b.Background = Theme.Ink(on ? Theme.SurfaceSelected : (byte)0);
                b.Tag = on ? Theme.SurfaceSelected : (byte)0;
                b.BorderBrush = on ? Theme.Brush(Theme.AccentMuted) : (Brush)Brushes.Transparent;
                if (on) b.BringIntoView();
            }
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && powerMenu.IsVisible) { powerMenu.Visibility = Visibility.Collapsed; e.Handled = true; return; }
            // sabitlenenler arasinda ok tuslariyla gezinme (arama bosken)
            if (home.Visibility == Visibility.Visible && search.Text.Length == 0 && (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Up || e.Key == Key.Down))
            {
                var tiles = pinGrid.Children.OfType<Border>().Where(b => b.Focusable).ToList();
                if (tiles.Count == 0) return;
                int i = tiles.FindIndex(b => b.IsKeyboardFocused);
                if (i < 0) { if (e.Key == Key.Down) { tiles[0].Focus(); e.Handled = true; } return; }
                int cols = pinGrid.Columns;
                int next = e.Key == Key.Left ? i - 1 : e.Key == Key.Right ? i + 1 : e.Key == Key.Up ? i - cols : i + cols;
                if (e.Key == Key.Up && next < 0) { search.Focus(); e.Handled = true; return; }
                if (next >= 0 && next < tiles.Count) tiles[next].Focus();
                e.Handled = true;
                return;
            }
            if (shown.Count == 0 || resultsView.Visibility != Visibility.Visible) return;
            if (e.Key == Key.Down) { sel = Math.Min(shown.Count - 1, sel + 1); Highlight(); e.Handled = true; }
            else if (e.Key == Key.Up) { sel = Math.Max(0, sel - 1); Highlight(); e.Handled = true; }
            else if (e.Key == Key.Enter) { Launch(shown[sel].app); e.Handled = true; }
        }

        // ---------------- guc / yardimcilar ----------------
        void TogglePower()
        {
            bool show = powerMenu.Visibility != Visibility.Visible;
            powerMenu.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) powerMenu.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Theme.D(Theme.Fast)));
        }

        Border PowerItem(string glyph, string text, Action a)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 9, 12, 9) };
            sp.Children.Add(Icon(glyph, 14, Theme.TextSecondary));
            var t = Text(text, Theme.Body, Theme.TextPrimary); t.Margin = new Thickness(12, 0, 0, 0);
            sp.Children.Add(t);
            return Clickable(sp, () => { powerMenu.Visibility = Visibility.Collapsed; Run(a); }, Theme.RadiusSm);
        }

        Border Round(string glyph, string tip, Action a, double size = 52)
        {
            var b = Clickable(new Border { Width = size, Height = size, Child = Icon(glyph, size > 45 ? 18 : 15) }, a, size / 2, Theme.SurfaceIdle);
            b.ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetName(b, tip);
            b.Margin = new Thickness(size > 45 ? 10 : 6, 0, 0, 0);
            return b;
        }

        void Run(Action a)
        {
            HideFlyout(); Leaving?.Invoke();
            try { a(); } catch (Exception ex) { Program.Log(ex); }
        }

        static void Shell(string file, string args = null)
        {
            try { Process.Start(new ProcessStartInfo(file) { Arguments = args ?? "", UseShellExecute = true }); } catch { }
        }

        static string UserName()
        {
            try
            {
                var sb = new System.Text.StringBuilder(256); uint n = 256;
                if (GetUserNameEx(3 /*NameDisplay*/, sb, ref n) && sb.Length > 0) return sb.ToString();
            }
            catch { }
            return Environment.UserName;
        }

        [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserNameEx(int fmt, System.Text.StringBuilder name, ref uint size);
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("user32.dll")] static extern bool ExitWindowsEx(uint flags, uint reason);
        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
    }
}