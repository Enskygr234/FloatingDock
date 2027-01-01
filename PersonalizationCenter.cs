using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>
    /// WINTER PERSONALIZATION CENTER: dock, Baslat menusu, duvar kagitlari, renk ve temalar, animasyonlar, telefon baglantisi
    /// ve masaustu bilesenleri tek pencerede. Solda kategoriler, ortada ayarlar, sagda canli onizleme.
    /// Ayarlar settings.json'a yazilir (yeniden baslatinca korunur); tema gibi tum arayuzu etkileyenler "Uygula" ile yeniden baslatir.
    /// </summary>
    partial class PersonalizationCenter : Window
    {
        public static readonly (string key, string glyph, string name, string desc)[] Categories =
        {
            ("dock", "", Dil.T("Dock Ayarları"), Dil.T("Kapsülün görünümü, bölümleri ve davranışı")),
            ("ust", "\uE9CA", Dil.T("Üst Kapsül"), Dil.T("CPU sıcaklığı, kullanım ve diğer bilgiler")),
            ("baslat", "", Dil.T("Başlat Menüsü"), Dil.T("Görünüm, uygulamalar ve davranış")),
            ("calistir", "\uE768", Dil.T("Çalıştır (Win+R)"), Dil.T("Kısayolları, geçmişi ve açılacağı yer")),
            ("duvar", "", Dil.T("Duvar Kâğıtları"), Dil.T("Hazır duvar kâğıtları, kendi görsellerin ve her ekrana ayrı seçim")),
            ("renk", "", Dil.T("Renk ve Temalar"), Dil.T("Açık / koyu tema, renk paleti, vurgu rengi ve hazır Winter temaları")),
            ("magaza", "\uE719", Dil.T("Mağaza", "Shop"), Dil.T("30 yeni tema, hazır takımlar, kapsüller ve hareketli duvar kâğıtları. Hepsi ücretsiz", "30 new themes, ready-made sets, capsules and live wallpapers. All free")),
            ("tema", "\uE70F", Dil.T("Kendi Teman"), Dil.T("Renklerini, süsünü ve süzülen şeyi seç; arkadaşınla paylaş")),
            ("performans", "\uEC4A", Dil.T("Performans"), Dil.T("Akıcı, dengeli ya da tasarruf")),
            ("animasyon", "", Dil.T("Animasyonlar"), Dil.T("Hareketler, hız ve açılış efektleri")),
            ("telefon", "", Dil.T("Telefon"), Dil.T("Winterdeck telefon uygulaması: bildirim, dosya, pano, uzaktan kumanda")),
            ("alan", "\uE821", Dil.T("Çalışma Alanları"), Dil.T("Tek tıkla birlikte açılan uygulamalar ve duvar kâğıdı")),
            ("oyun", "\uE7FC", Dil.T("Oyun Modu"), Dil.T("Tam ekran oyunda rahatsız etme, köşede sıcaklık")),
            ("kilit", "\uE72E", Dil.T("Güvenlik Kilidi"), Dil.T("PIN ile kilitle, dokunulunca alarm çalsın")),
            ("guncelle", "\uE895", Dil.T("Güncelleme"), Dil.T("Yeni sürümü tek tıkla kur")),
            ("bilesen", "", Dil.T("Masaüstü Kartları"), Dil.T("Hava durumu, müzik ve Bugün kartları")),
        };

        static PersonalizationCenter instance;

        /// <summary>Merkezi ac (aciksa one getir) ve kategoriye gec.</summary>
        public static void Open(string category)
        {
            try
            {
                if (instance == null) instance = new PersonalizationCenter();
                if (!instance.IsVisible) instance.Show();
                if (instance.WindowState == WindowState.Minimized) instance.WindowState = WindowState.Normal;
                instance.Select(category ?? "dock");
                instance.Activate();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        readonly LivePreview preview = new LivePreview();
        readonly StackPanel nav = new StackPanel();
        StackPanel pane = new StackPanel();
        readonly ScrollViewer paneScroll;
        readonly TextBlock paneTitle = Flyout.Text("", 26, Theme.TextPrimary, Theme.Heavy);
        readonly TextBlock paneDesc = Flyout.Text("", Theme.Body, Theme.TextTertiary);
        readonly TextBlock previewCaption = Flyout.Text("", Theme.Caption, Theme.TextTertiary);
        readonly StackPanel previewExtra = new StackPanel();
        readonly Border pendingBar = new Border { Visibility = Visibility.Collapsed };
        readonly Border overlay = new Border { Visibility = Visibility.Collapsed };
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        readonly Dictionary<string, Border> navButtons = new Dictionary<string, Border>();
        string current = "";
        static readonly Color Accent = Theme.Accent;
        Settings S => Settings.Current;

        public PersonalizationCenter()
        {
            Title = Dil.T("Winter Kişiselleştirme Merkezi");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanMinimize;
            ShowInTaskbar = true;
            UseLayoutRounding = true;
            FontFamily = Theme.Ui;
            TextElement.SetFontFamily(this, Theme.Ui);
            TextElement.SetFontWeight(this, Theme.Regular);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            var wa = SystemParameters.WorkArea;
            Width = Math.Min(1280, wa.Width - 20);
            Height = Math.Min(800, wa.Height - 10);
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;
            saveTimer.Tick += (s, e) => { saveTimer.Stop(); S.Save(); };
            bool phoneWas = PhoneSync.Connected;
            Action phoneCh = () => Dispatcher.BeginInvoke(new Action(() => { if (PhoneSync.Connected == phoneWas) return; phoneWas = PhoneSync.Connected; if (preview.Mode == "phone") Select("telefon"); }));
            PhoneSync.Changed += phoneCh; Closed += (s, e) => PhoneSync.Changed -= phoneCh;
            Closed += (s, e) => { if (saveTimer.IsEnabled) { saveTimer.Stop(); S.Save(); } instance = null; };

            const double pad = 18, R = 28;
            var card = new Grid { Margin = new Thickness(pad) };
            card.Children.Add(new Border { CornerRadius = new CornerRadius(R), Background = Theme.Brush(Theme.Background), Effect = Theme.ClayShadow(36, 10) });
            card.Children.Add(Theme.ClayLight(R));
            var body = new Grid();
            body.SizeChanged += (s, e) => body.Clip = new RectangleGeometry(new Rect(e.NewSize), R, R);
            card.Children.Add(body);
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition());
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ---- baslik cubugu (surukle) ----
            var title = new Grid { Margin = new Thickness(22, 16, 12, 10), Background = Brushes.Transparent };
            title.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 1) try { DragMove(); } catch { } };
            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            var logoTile = new Grid { Width = 40, Height = 40 };
            logoTile.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Theme.Brush(Theme.Accent), Effect = Theme.ClayShadow(10, 3) });
            logoTile.Children.Add(Theme.ClayLight(14));
            logoTile.Children.Add(WinterLogo.Create(22, Theme.Brush(Theme.OnAccent)));
            brand.Children.Add(logoTile);
            var bt = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var big = Flyout.Text(Dil.T("Winter Kişiselleştirme Merkezi"), 15, Theme.TextPrimary, Theme.Heavy);
            bt.Children.Add(big);
            bt.Children.Add(Flyout.Text(Dil.T("Winterdeck ayarları"), Theme.Caption, Theme.TextTertiary, Theme.Bold));
            brand.Children.Add(bt);
            title.Children.Add(brand);
            var winBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            winBtns.Children.Add(Flyout.IconButton("", Dil.T("Simge durumuna küçült"), () => WindowState = WindowState.Minimized, 36, 11));
            winBtns.Children.Add(Flyout.IconButton("", Dil.T("Kapat"), Close, 36, 11));
            title.Children.Add(winBtns);
            body.Children.Add(title);

            // ---- uc sutun ----
            var cols = new Grid { Margin = new Thickness(12, 0, 12, 0) };
            bool narrow = Width < 1150;
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(narrow ? 206 : 230) });
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(narrow ? 300 : 420) });
            Grid.SetRow(cols, 1);
            body.Children.Add(cols);

            // sol: kategoriler
            var left = new Grid { Margin = new Thickness(0, 0, 8, 12) };
            left.RowDefinitions.Add(new RowDefinition());
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var leftTop = new DockPanel(); left.Children.Add(leftTop);
            var find = SearchBox(Dil.T("Ayarlarda ara"), Find); find.Margin = new Thickness(2, 0, 2, 8);
            findBox = (TextBox)((Grid)find.Child).Children[0];
            findBox.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && findBox.Text.Length > 0) { findBox.Text = ""; e.Handled = true; }
                else if (e.Key == Key.Enter && firstHit != null) { firstHit(); e.Handled = true; }
            };
            DockPanel.SetDock(find, System.Windows.Controls.Dock.Top); leftTop.Children.Add(find);
            foreach (var c in Categories)
            {
                var row = new Grid { Margin = new Thickness(12, 10, 10, 10) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                UIElement ic = c.glyph.Length > 0 ? Flyout.Icon(c.glyph, 16, Theme.TextSecondary) : WinterLogo.Create(17, Theme.Fg(Theme.TextSecondary));
                row.Children.Add(ic);
                var t = Flyout.Text(c.name, Theme.Body, Theme.TextPrimary, Theme.Bold); t.Margin = new Thickness(10, 0, 0, 0);
                Grid.SetColumn(t, 1);
                row.Children.Add(t);
                var key = c.key;
                var b = Flyout.Clickable(row, () => Select(key), Theme.RadiusMd);
                b.Margin = new Thickness(0, 1, 0, 1);
                System.Windows.Automation.AutomationProperties.SetName(b, c.name);
                navButtons[key] = b;
                nav.Children.Add(b);
            }
            leftTop.Children.Add(navScroll = new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden });
            var back = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            back.Children.Add(Flyout.Divider(0, 8));
            var rv = new Grid { Margin = new Thickness(12, 8, 10, 8) };
            rv.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            rv.ColumnDefinitions.Add(new ColumnDefinition());
            rv.Children.Add(Flyout.Icon("\uE7A7", 14, Theme.TextSecondary));
            var rvt = Flyout.Text(Dil.T("Eski Windows görünümüne dön"), Theme.Body, Theme.TextSecondary, Theme.Bold);
            rvt.TextWrapping = TextWrapping.Wrap; rvt.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(rvt, 1); rv.Children.Add(rvt);
            var revert = Flyout.Clickable(rv, AskRevert);
            revert.ToolTip = Dil.T("Duvar kâğıdı, Başlat ve görev çubuğu Windows'un kendi hâline döner");
            back.Children.Add(revert);
            Grid.SetRow(back, 1);
            left.Children.Add(back);
            cols.Children.Add(left);

            // orta: ayarlar
            var mid = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            paneTitle.Margin = new Thickness(4, 0, 0, 2);
            paneDesc.Margin = new Thickness(4, 0, 0, 10);
            paneDesc.TextWrapping = TextWrapping.Wrap;
            pane.Margin = new Thickness(0, 0, 14, 24);
            var midGrid = new Grid { Margin = new Thickness(12, 0, 6, 0) };
            midGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            midGrid.RowDefinitions.Add(new RowDefinition());
            mid.Children.Add(paneTitle); mid.Children.Add(paneDesc);
            midGrid.Children.Add(mid);
            paneScroll = new ScrollViewer { Content = pane, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly };
            Grid.SetRow(paneScroll, 1);
            midGrid.Children.Add(paneScroll);
            Grid.SetColumn(midGrid, 1);
            cols.Children.Add(midGrid);

            // sag: canli onizleme
            var right = new StackPanel { Margin = new Thickness(8, 4, 8, 12) };
            var ph = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 10) };
            ph.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = Theme.Brush(Theme.Success), VerticalAlignment = VerticalAlignment.Center });
            var pt = Flyout.Text(Dil.T("Canlı önizleme"), Theme.Body, Theme.TextPrimary, Theme.Heavy); pt.Margin = new Thickness(8, 0, 0, 0);
            ph.Children.Add(pt);
            right.Children.Add(ph);
            right.Children.Add(preview);
            previewCaption.TextWrapping = TextWrapping.Wrap;
            previewCaption.Margin = new Thickness(2, 12, 0, 0);
            right.Children.Add(previewCaption);
            previewExtra.Margin = new Thickness(0, 10, 0, 0);
            right.Children.Add(previewExtra);
            Grid.SetColumn(right, 2);
            cols.Children.Add(right);

            // alt: yeniden baslatma gerektiren degisiklikler
            pendingBar.Margin = new Thickness(18, 0, 18, 16);
            Grid.SetRow(pendingBar, 2);
            body.Children.Add(pendingBar);

            overlay.Background = new SolidColorBrush(Color.FromArgb(Theme.Dark ? (byte)120 : (byte)70, 0, 0, 0));
            overlay.CornerRadius = new CornerRadius(R);
            card.Children.Add(overlay);

            Content = card;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { findBox.Focus(); findBox.SelectAll(); e.Handled = true; } else if (e.Key == Key.Escape && overlay.IsVisible) { overlay.Visibility = Visibility.Collapsed; e.Handled = true; } };
        }

        // ================= ayarlarda arama =================
        TextBox findBox; ScrollViewer navScroll; Action firstHit;

        /// <summary>"Işık", "isik", "IŞIK" ayni sayilsin.</summary>
        static string Fold(string s)
        {
            var b = new System.Text.StringBuilder(s.Length);
            foreach (var ch in s.ToLower(new System.Globalization.CultureInfo("tr-TR")))
                b.Append(ch switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', 'â' => 'a', 'î' => 'i', 'û' => 'u', '-' => ' ', _ => ch });
            return b.ToString();
        }

        /// <summary>Insanlarin yazacagi baska sozcukler.</summary>
        static readonly (string word, string also)[] Also =
        {
            ("surat", "yuz goz adam karakter maskot"), ("bildirim", "haber uyari mesaj"), ("sakin", "sustur sessiz rahatsiz etme bildirim kapat"), ("duvar", "arka plan resim wallpaper"),
            ("koyu", "karanlik gece dark"), ("performans", "hiz kasma donma yavas fps pil"), ("pin", "sifre parola kilit"), ("telefon", "android qr esle bagla"), ("boyut", "buyuk kucuk buyut kucult"),
            ("opaklik", "saydam seffaf"), ("otomatik gizle", "saklan kaybol"), ("kapsul", "ada ust dock"), ("isi", "sicaklik derece cpu"), ("calistir", "win r"), ("guncelle", "surum yeni"), ("hava", "sehir konum yagmur"), ("dil / ", "ingilizce turkce english turkish"),
            ("surat", "face character pet"), ("sakin", "mute quiet silent"), ("duvar", "background picture"), ("performans", "slow lag battery fast"), ("pin", "password lock"), ("boyut", "bigger smaller scale"), ("opaklik", "transparent"), ("kapsul", "island pill"), ("guncelle", "version upgrade")
        };

        public void TestFind(string q) => findBox.Text = q;

        void Find(string text)
        {
            var words = Fold(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            firstHit = null;
            if (words.Length == 0) { navScroll.Content = nav; return; }
            string Name(string page) => Categories.First(c => c.key == page).name;
            int Score((string page, string title, string desc) i)
            {
                string t = Fold(Dil.T(i.title)), all = t + " " + Fold(Dil.T(i.desc)) + " " + Fold(Name(i.page)), key = Fold(i.title); // Ingilizcede Turkcesiyle de bulunur
                if (Dil.En) all += " " + key;
                foreach (var (w, also) in Also) if (key.Contains(w)) all += " " + also;
                int n = 0;
                foreach (var w in words) { if (!all.Contains(w)) return 0; n += t.StartsWith(w) ? 4 : t.Contains(" " + w) ? 3 : t.Contains(w) ? 2 : 1; }
                return n;
            }
            var hits = SettingsIndex.Items.Where(x => !Extras.Hides(x.page, x.title)).Concat(Categories.Select(c => (page: c.key, title: c.name, desc: c.desc))).Select((i, n) => (i, n, s: Score(i))).Where(x => x.s > 0)
                .OrderByDescending(x => x.s).ThenBy(x => x.n).Select(x => (x.i.page, title: Dil.T(x.i.title), desc: Dil.T(x.i.desc))).Take(14).ToList();
            var list = new StackPanel();
            foreach (var h in hits)
            {
                var sp = new StackPanel { Margin = new Thickness(12, 8, 10, 8) };
                var t = Flyout.Text(h.title, Theme.Body, Theme.TextPrimary, Theme.Bold); t.TextWrapping = TextWrapping.Wrap; sp.Children.Add(t);
                sp.Children.Add(Flyout.Text(Name(h.page), Theme.Caption, Theme.TextTertiary));
                void Go() { Select(h.page); Reveal(h.title); }
                firstHit ??= Go;
                var b = Flyout.Clickable(sp, Go, Theme.RadiusMd); b.Margin = new Thickness(0, 1, 0, 1);
                System.Windows.Automation.AutomationProperties.SetName(b, h.title + ", " + Name(h.page));
                list.Children.Add(b);
            }
            if (hits.Count == 0) { var none = Flyout.Text(Dil.F("“{0}” bulunamadı", text.Trim()), Theme.Body, Theme.TextTertiary); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(12, 10, 10, 10); list.Children.Add(none); }
            navScroll.Content = list; navScroll.ScrollToTop();
        }

        /// <summary>Sayfada o ayara kaydir, bir an parlat.</summary>
        void Reveal(string title) => Dispatcher.BeginInvoke(new Action(() =>
        {
            TextBlock Look(DependencyObject o)
            {
                for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++)
                {
                    var c = VisualTreeHelper.GetChild(o, i);
                    if (c is TextBlock tb && tb.Text == title) return tb;
                    if (Look(c) is { } r) return r;
                }
                return null;
            }
            var hit = Look(pane); if (hit == null) return;
            DependencyObject row = hit; while (VisualTreeHelper.GetParent(row) is { } p && p != pane) row = p;
            var el = (FrameworkElement)row;
            paneScroll.ScrollToVerticalOffset(Math.Max(0, el.TranslatePoint(new Point(0, 0), pane).Y - 60));
            var was = hit.Foreground; hit.Foreground = Theme.Brush(Theme.Accent);
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }; t.Tick += (s, e) => { t.Stop(); hit.Foreground = was; }; t.Start();
        }), DispatcherPriority.Loaded);

        // ================= gezinme =================
        public void Select(string key)
        {
            var cat = Categories.FirstOrDefault(c => c.key == key);
            if (cat.key == null) cat = Categories[0];
            current = cat.key;
            foreach (var kv in navButtons)
            {
                bool on = kv.Key == current;
                kv.Value.Tag = on ? Theme.SurfaceSelected : (byte)0;
                kv.Value.Background = Theme.Ink(on ? Theme.SurfaceSelected : (byte)0);
                kv.Value.BorderBrush = on ? Theme.Brush(Theme.AccentMuted) : Brushes.Transparent;
            }
            paneTitle.Text = cat.name;
            paneDesc.Text = cat.desc;
            pane.Children.Clear();
            previewExtra.Children.Clear();
            preview.Wallpaper = null;
            switch (current)
            {
                case "ust": BuildTop(); preview.Mode = "ust"; previewCaption.Text = Dil.T("CPU ve RAM değerleri bilgisayarından canlı okunur."); break;
                case "baslat": BuildStart(); preview.Mode = "start"; previewCaption.Text = Dil.T("Başlat menüsü seçtiğin boyut, konum, ton ve düzenle burada açılır."); break;
                case "calistir": BuildRun(); preview.Mode = "desktop"; previewCaption.Text = Dil.T("Win+R'ye bas, hemen dene."); break;
                case "duvar": BuildWallpapers(); preview.Mode = "desktop"; previewCaption.Text = Dil.T("Galeriden bir duvar kâğıdına tıkla: masaüstü önizlemesi değişir. “Uygula” ile Windows masaüstüne yazılır."); break;
                case "renk": BuildColors(); preview.Mode = "colors"; previewCaption.Text = Dil.T("Tema, palet ve vurgu rengi bütün arayüzde: dock, üst kapsül, paneller, kartlar."); break;
                case "magaza": BuildShop(); preview.Mode = "dock"; previewCaption.Text = Dil.T("Bir temaya bas, hemen burada ve gerçek dock'ta gör.", "Click a theme to see it here and on your real dock right away."); break;
                case "tema": BuildOwn(); preview.Mode = "dock"; previewCaption.Text = Dil.T("Şu an kullandığın görünüm. Yaptığın temayı “Kaydet ve kullan” deyince burada da görürsün."); break;
                case "performans": BuildPerf(); preview.Mode = "dock"; previewCaption.Text = Dil.T("Performans ayarı dock, üst kapsül ve ölçümlerin hızını belirler."); break;
                case "animasyon": BuildAnimations(); preview.Mode = "anim"; previewCaption.Text = Dil.T("“Önizlemede oynat” ile seçtiğin Başlat açılışını ve hızı gör."); break;
                case "telefon": BuildPhone(); preview.Mode = "phone"; previewCaption.Text = Dil.T("Telefonundan gelen bildirimler ekranın üstündeki kapsülde görünür."); break;
                case "alan": BuildAreas(); preview.Mode = "start"; previewCaption.Text = Dil.T("Çalışma alanların Başlat menüsünde ve dock'un sağ tık menüsünde durur."); break;
                case "oyun": BuildGame(); preview.Mode = "desktop"; previewCaption.Text = Dil.T("Oyun başlayınca dock ve üst kapsül ekrandan çekilir."); break;
                case "kilit": BuildLock(); preview.Mode = "dock"; previewCaption.Text = Dil.T("Kilit düğmesi dock'ta, Wi-Fi simgesinin yanında durur."); break;
                case "guncelle": BuildUpdate(); preview.Mode = "dock"; previewCaption.Text = Dil.T("Güncellerken dock birkaç saniye kapanıp yeni sürümle açılır. Ayarların kalır."); break;
                case "bilesen": BuildWidgets(); preview.Mode = "widgets"; previewCaption.Text = Dil.T("Kartlar masaüstünde pencerelerin arkasında durur."); break;
                default: BuildDock(); preview.Mode = "dock"; previewCaption.Text = Dil.T("Değiştirdiğin her şey burada ve gerçek dock'ta hemen görünür."); break;
            }
            if (current == "dock" || current == "ust")
            {
                var zoom = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                var zt = T(Dil.T("Yakından"), Theme.Caption, Theme.TextTertiary); zt.Margin = new Thickness(2, 0, 0, 6);
                zoom.Children.Add(zt);
                zoom.Children.Add(preview.CloseUp(0));
                if (current == "dock") zoom.Children.Add(preview.CloseUp(1));
                previewExtra.Children.Add(zoom);
            }
            preview.Rebuild();
            if (current == "animasyon") Dispatcher.BeginInvoke(new Action(preview.Play), DispatcherPriority.Loaded);
            paneScroll.ScrollToTop();
            if (Theme.Motion) Flyout.Stagger(pane.Children, 14, 0);
        }

        /// <summary>Ayni sayfayi yeniden ciz ama kaydirildigi yerde kal.</summary>
        void Redraw() { var y = paneScroll.VerticalOffset; Select(current); Dispatcher.BeginInvoke(new Action(() => paneScroll.ScrollToVerticalOffset(y)), DispatcherPriority.Loaded); }

        /// <summary>Bir ayar degisti: onizlemeyi guncelle, kisa bir sure sonra kaydet; gerekiyorsa "yeniden baslat" cubugunu goster.</summary>
        void Changed(bool restart = false, bool saveNow = false)
        {
            preview.Rebuild();
            if (restart) ShowPending();
            if (saveNow) { saveTimer.Stop(); S.Save(); }
            else { saveTimer.Stop(); saveTimer.Start(); }
        }

        void ShowPending()
        {
            if (pendingBar.Visibility == Visibility.Visible) return;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ic = Flyout.Icon("", 16); ic.Foreground = Theme.Brush(Theme.Accent);
            g.Children.Add(ic);
            var t = Flyout.Text(Dil.T("Tema, logo ve dock boyutu gibi değişiklikler bütün arayüzü yeniden çizer. Kaydedildi; uygulamak için Winterdeck yeniden başlar."), Theme.Body, Theme.TextSecondary);
            t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(12, 0, 12, 0);
            Grid.SetColumn(t, 1); g.Children.Add(t);
            var go = Flyout.PrimaryButton(Dil.T("Şimdi uygula"), () => { saveTimer.Stop(); S.Save(); Settings.Restart(); });
            Grid.SetColumn(go, 2); g.Children.Add(go);
            pendingBar.Child = Flyout.Card(new Border { Padding = new Thickness(14, 10, 10, 10), Child = g }, 0);
            pendingBar.Visibility = Visibility.Visible;
        }

        // ================= ortak kontroller =================
        static TextBlock T(string s, double size, byte alpha, FontWeight? w = null) => Flyout.Text(s, size, alpha, w);

        void Group(string title, string desc = null)
        {
            var sp = new StackPanel { Margin = new Thickness(4, pane.Children.Count == 0 ? 4 : 22, 0, 6) };
            sp.Children.Add(T(title, Theme.BodyLarge, Theme.TextPrimary, Theme.Heavy));
            if (desc != null) { var d = T(desc, Theme.Caption, Theme.TextTertiary); d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(d); }
            pane.Children.Add(sp);
        }

        /// <summary>Kart icinde satir: baslik + aciklama solda, denetim sagda.</summary>
        void Row(string title, string desc, UIElement control) => pane.Children.Add(RowEl(title, desc, control));

        static UIElement RowEl(string title, string desc, UIElement control)
        {
            var g = new Grid { MinHeight = 34 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            var t = T(title, Theme.Body, Theme.TextPrimary, Theme.Bold); t.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(t);
            if (desc != null) { var d = T(desc, Theme.Caption, Theme.TextTertiary); d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 1, 0, 0); sp.Children.Add(d); }
            g.Children.Add(sp);
            if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            return Flyout.Card(new Border { Padding = new Thickness(14, 10, 14, 10), Child = g }, 0).WithMargin(new Thickness(0, 3, 0, 3));
        }

        /// <summary>Baslik ustte, genis denetim altta (galeri, kaydirici, renkler).</summary>
        void Block(string title, string desc, UIElement control) => pane.Children.Add(BlockEl(title, desc, control));

        static UIElement BlockEl(string title, string desc, UIElement control)
        {
            var sp = new StackPanel();
            if (title != null) sp.Children.Add(T(title, Theme.Body, Theme.TextPrimary, Theme.Bold));
            if (desc != null) { var d = T(desc, Theme.Caption, Theme.TextTertiary); d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 1, 0, 0); sp.Children.Add(d); }
            if (control is FrameworkElement fe) fe.Margin = new Thickness(0, title == null && desc == null ? 0 : 10, 0, 0);
            sp.Children.Add(control);
            return Flyout.Card(new Border { Padding = new Thickness(14, 12, 14, 14), Child = sp }, 0).WithMargin(new Thickness(0, 3, 0, 3));
        }

        Toggle Tog(string name, bool value, Action<bool> set, bool restart = false)
        {
            var t = new Toggle(name) { IsOn = value };
            t.Changed += v => { set(v); Changed(restart, restart); };
            return t;
        }

        UIElement Seg(string[] labels, string[] keys, string cur, Action<string> set, bool restart = false) =>
            Flyout.Segmented(labels, Math.Max(0, Array.IndexOf(keys, cur)), i => { set(keys[i]); Changed(restart, restart); });

        /// <summary>Baslik + deger satiri, altinda tam genislikte kaydirici.</summary>
        void Slider(string title, string desc, double min, double max, double value, Func<double, string> fmt, Action<double> set)
        {
            var sp = new StackPanel();
            var head = new Grid();
            head.Children.Add(T(title, Theme.Body, Theme.TextPrimary, Theme.Bold));
            var val = T(fmt(value), Theme.Body, Theme.TextSecondary, Theme.Heavy); val.HorizontalAlignment = HorizontalAlignment.Right;
            val.Foreground = Theme.Brush(Theme.Accent);
            head.Children.Add(val);
            sp.Children.Add(head);
            if (desc != null) { var d = T(desc, Theme.Caption, Theme.TextTertiary); d.TextWrapping = TextWrapping.Wrap; sp.Children.Add(d); }
            var sl = new GlowSlider(title) { Margin = new Thickness(0, 8, 0, 0) };
            sl.Loaded += (s, e) => sl.Value = (value - min) / (max - min);
            sl.ValueChanged += v => { var x = min + v * (max - min); val.Text = fmt(x); set(x); Changed(); };
            sp.Children.Add(sl);
            pane.Children.Add(Flyout.Card(new Border { Padding = new Thickness(14, 12, 14, 10), Child = sp }, 0).WithMargin(new Thickness(0, 3, 0, 3)));
        }

        void Note(string text)
        {
            var t = T(text, Theme.Caption, Theme.TextTertiary);
            t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(6, 4, 0, 4);
            pane.Children.Add(t);
        }

        static UIElement Buttons(params UIElement[] items)
        {
            var wp = new WrapPanel();
            foreach (var i in items) { if (i is FrameworkElement fe) fe.Margin = new Thickness(0, 0, 8, 8); wp.Children.Add(i); }
            return wp;
        }

        // ================= 1. Dock =================
        void BuildDock()
        {
            Group(Dil.T("Hazır stiller"), Dil.T("Birine bas, sonra aşağıdan istediğin gibi değiştir"));
            void Style(string size, int radius, int opacity, string tiles, double mag)
            { S.DockSize = size; S.DockRadius = radius; S.DockOpacity = opacity; S.DockTiles = tiles; S.Magnify = mag > 0; if (mag > 0) S.MagnifyAmount = mag; S.Save(); Changed(); Select("dock"); }
            pane.Children.Add(Buttons(
                Flyout.SecondaryButton(Dil.T("Sade"), () => Style("medium", 18, 100, "none", 0.3)),
                Flyout.SecondaryButton(Dil.T("Cam"), () => Style("medium", 24, 62, "none", 0.35)),
                Flyout.SecondaryButton(Dil.T("Renkli"), () => Style("large", 26, 100, "pastel", 0.35)),
                Flyout.SecondaryButton("Mini", () => Style("small", 14, 92, "none", 0.45)),
                Flyout.SecondaryButton(Dil.T("Keskin"), () => Style("medium", 4, 100, "none", 0))));
            Group(Dil.T("Dock temaları"), Dil.T("Renk, süs ve arada bir süzülen yapraklar. Tasarruf ayarında hareket etmez"));
            pane.Children.Add(DockLooks());
            if (Extras.On) Row(Dil.T("Müziğe uyan dock"), Dil.T("Çalan şarkının kapak rengi dock'a ve panellere yayılır. Müzik durunca teman geri gelir"), Tog(Dil.T("Müziğe uyan dock"), S.DockSong, v => S.DockSong = v));
            Row(Dil.T("Performans"), Dil.T("Zayıf bilgisayarda Tasarruf'u seç"), PerfSeg());
            Group(Dil.T("Görünüm"));
            Row(Dil.T("Boyut"), null, Seg(new[] { Dil.T("Küçük"), Dil.T("Orta"), Dil.T("Büyük") }, new[] { "small", "medium", "large" }, S.DockSize, v => S.DockSize = v));
            Slider(Dil.T("Köşe yuvarlaklığı"), null, 0, 36, S.DockRadius, x => Math.Round(x) + " px", x => S.DockRadius = (int)Math.Round(x));
            Slider(Dil.T("Opaklık"), Dil.T("Düşük değerde arkadaki görüntü belli olur"), 50, 100, S.DockOpacity, x => Dil.Pct(Math.Round(x)), x => S.DockOpacity = (int)Math.Round(x));
            Row(Dil.T("İkon arkası"), Dil.T("Sade: yalnız ikon"), Seg(new[] { Dil.T("Sade"), Dil.T("Renkli"), Dil.T("Düz") }, new[] { "none", "pastel", "white" }, S.DockTiles, v => S.DockTiles = v));
            Group(Dil.T("Bölümler"));
            Row(Dil.T("Çalan müzik"), Dil.T("Kapak, şarkı adı ve duraklat düğmesi. Kapalıyken müzik üst kapsülde görünür"), Tog(Dil.T("Çalan müzik"), S.DockMedia, v => S.DockMedia = v));
            Row(Dil.T("Şarkının rengi"), Dil.T("Müzik bölümü çalan şarkının kapağından renk alır"), Tog(Dil.T("Şarkının rengi"), S.DockMediaColor, v => S.DockMediaColor = v));
            Row(Dil.T("Wi-Fi ve ses"), Dil.T("Hızlı ayarları açar"), Tog(Dil.T("Wi-Fi ve ses"), S.DockStatus, v => S.DockStatus = v));
            Row(Dil.T("Saat ve tarih"), Dil.T("Takvimi ve bildirimleri açar"), Tog(Dil.T("Saat ve tarih"), S.DockClock, v => S.DockClock = v));
            Group(Dil.T("Pano geçmişi"), Dil.T("Son kopyaladıkların yalnız bellekte durur, Winterdeck kapanınca silinir. Parola yöneticilerinin gizli işaretlediği kopyalar alınmaz"));
            Row(Dil.T("Pano geçmişi"), Dil.T("Son 30 yazı ve 6 resim"), Tog(Dil.T("Pano geçmişi"), S.ClipHistory, v => { S.ClipHistory = v; if (!v) FloatingDock.ClipHistory.Wipe(); }));
            Row(Dil.T("Dock'ta pano düğmesi"), null, Tog(Dil.T("Dock'ta pano düğmesi"), S.DockClips, v => S.DockClips = v));
            Group(Dil.T("Not ve odak"));
            Row(Dil.T("Dock'ta not düğmesi"), Dil.T("Aklına geleni yaz, Enter'a bas. Notlar yalnız bu bilgisayarda durur"), Tog(Dil.T("Dock'ta not düğmesi"), S.DockNotes, v => S.DockNotes = v));
            Row(Dil.T("Dock'ta odak düğmesi"), Dil.T("Bir tıkla ders turunu başlatır: odak, mola, odak…"), Tog(Dil.T("Dock'ta odak düğmesi"), S.DockFocus, v => S.DockFocus = v));
            Row(Dil.T("Odakta bildirimler sussun"), Dil.T("Mola gelince yeniden görünür"), Tog(Dil.T("Odakta bildirimler sussun"), S.PomoQuiet, v => S.PomoQuiet = v));
            Group(Dil.T("Davranış"));
            Row(Dil.T("İkonları büyüt"), Dil.T("Fare üzerindeyken ikonlar ve komşuları büyür"), Tog(Dil.T("İkonları büyüt"), S.Magnify, v => S.Magnify = v));
            Slider(Dil.T("Büyütme miktarı"), null, 0.1, 0.6, S.MagnifyAmount, x => Dil.Pct(Math.Round(x * 100)), x => S.MagnifyAmount = Math.Round(x, 2));
            Row(Dil.T("Otomatik gizle"), Dil.T("Pencere dock'a değince aşağı iner; fareyi en alta götürünce geri gelir"), Tog(Dil.T("Otomatik gizle"), S.AutoHide, v => S.AutoHide = v));
            Row(Dil.T("Gizliyken çizgi göster"), Dil.T("Dock'un yerini belli eden ince çizgi"), Tog(Dil.T("Gizliyken çizgi göster"), S.DockLine, v => S.DockLine = v));
            Row(Dil.T("Okunmamış rozetleri"), Dil.T("WhatsApp, Discord gibi uygulamaların ikonunda kırmızı sayı"), Tog(Dil.T("Okunmamış rozetleri"), S.Badges, v => { S.Badges = v; if (!v) FloatingDock.Badges.Clear(); }));
            Row(Dil.T("Sistem tepsisi düğmesi"), Dil.T("Arka planda çalışan uygulamaların ikonları (⌃)"), Tog(Dil.T("Sistem tepsisi"), S.TrayButton, v => S.TrayButton = v, true));
            if (Screens.All().Count > 1)
            {
                Group(Dil.T("Ekranlar"));
                Row(Dil.T("Tüm ekranlarda göster"), Dil.T("Her monitörün altında ayrı bir dock"), Tog(Dil.T("Tüm ekranlarda göster"), S.DockOnAllScreens, v => S.DockOnAllScreens = v));
                Row(Dil.T("Yalnız o ekrandaki pencereler"), Dil.T("Her dock kendi ekranında açık uygulamaları gösterir"), Tog(Dil.T("Yalnız o ekrandaki pencereler"), S.DockAppsPerScreen, v => S.DockAppsPerScreen = v));
            }
            Group(Dil.T("Sabitlenenler"));
            Note(Dil.T("Dock'taki uygulamaları dock'un üzerinde sürükleyerek sırala; dosya ya da uygulamayı dock'a bırakarak sabitle; sağ tıkla kaldır."));
        }

        UIElement DockLooks()
        {
            var wp = new WrapPanel(); bool dark = Theme.PreviewColors(S.Theme, S.Palette, S.Accent).dark;
            foreach (var (key, name, desc) in S.OwnThemes.Select(t => (key: "own:" + t.Id, name: t.Name, desc: Dil.T("Kendi teman"))).Concat(Shop.Mine.Select(i => (key: i.Key, name: i.Name, desc: Dil.T("Mağazadan", "From the shop")))).Concat(DockLook.All))
            {
                var k = key; bool on = DockLook.Now == k;
                var sp = new StackPanel { Width = 170, Margin = new Thickness(7) };
                sp.Children.Add(LookSample(k, dark, null));
                var t = T(name, Theme.Body, Theme.TextPrimary, Theme.Bold); t.Margin = new Thickness(4, 7, 0, 0); sp.Children.Add(t);
                var d = T(desc, Theme.Caption, Theme.TextTertiary); d.Margin = new Thickness(4, 0, 0, 0); sp.Children.Add(d);
                var b = Flyout.Clickable(sp, () => { var was = Theme.Effective(S); S.DockLook = k; Changed(was != Theme.Effective(S)); Redraw(); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 7, 4);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Dock teması: {0}{1}", name, on ? Dil.T(", seçili") : ""));
                wp.Children.Add(b);
            }
            return wp;
        }

        /// <summary>Temanin kucuk ornegi: ustte (istenirse) kapsul, altta dock.</summary>
        static UIElement LookSample(string look, bool dark, string capsule)
        {
            OwnThemes.SampleDark = dark; try { return LookSampleIn(look, dark, capsule); } finally { OwnThemes.SampleDark = null; }
        }
        static UIElement LookSampleIn(string look, bool dark, string capsule)
        {
            var g = new Grid { Height = capsule == null ? 66 : 104, IsHitTestVisible = false, ClipToBounds = true };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(Theme.RadiusMd), Background = new LinearGradientBrush(dark ? Color.FromRgb(0x1C, 0x25, 0x3D) : Color.FromRgb(0xB9, 0xCF, 0xE6), dark ? Color.FromRgb(0x31, 0x2C, 0x55) : Color.FromRgb(0xDC, 0xD3, 0xEC), 40) });
            var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var c in new[] { Color.FromRgb(0xE9, 0xB4, 0x4C), Color.FromRgb(0x4C, 0x9B, 0xE8), Color.FromRgb(0x3D, 0xAE, 0x73), Color.FromRgb(0x7C, 0x8C, 0xF0) })
                icons.Children.Add(new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(4.5), Background = new SolidColorBrush(c), Margin = new Thickness(3, 0, 3, 0) });
            var pc = Theme.PreviewColors(dark ? "dark" : "light", "graphite", "auto");
            var dock = new Grid { Width = 144, Height = 32, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, capsule == null ? 13 : 11) };
            dock.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = DockLook.Fill(look, dark, 1, new SolidColorBrush(pc.card)) });
            dock.Children.Add(DockLook.Rim(look, dark, 12, () => new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(40, pc.ink.R, pc.ink.G, pc.ink.B)) }));
            if (DockLook.Trim(look, dark, 0.72) is { } trim) dock.Children.Add(trim);
            dock.Children.Add(icons); g.Children.Add(dock);
            if (capsule != null) g.Children.Add(new Viewbox { Child = CapsuleStyle.Sample(capsule, 2), Height = 22, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 9, 8, 0) });
            return g;
        }

        // ================= Kendi teman =================
        OwnTheme own;
        void BuildOwn()
        {
            own ??= OwnThemes.Find(DockLook.Now) is { } used ? OwnThemes.Copy(used) : new OwnTheme();
            OwnThemes.Draft = own;
            var show = new WrapPanel();
            void Show()
            {
                show.Children.Clear();
                foreach (var dk in new[] { false, true })
                {
                    var sp = new StackPanel { Width = 184, Margin = new Thickness(0, 0, 8, 0) }; sp.Children.Add(LookSample("own:taslak", dk, "own:taslak"));
                    var t = T(dk ? Dil.T("Koyu modda") : Dil.T("Açık modda"), Theme.Caption, Theme.TextTertiary); t.Margin = new Thickness(4, 5, 0, 0); sp.Children.Add(t); show.Children.Add(sp);
                }
            }
            Show(); Block(null, null, show);
            var name = Field(own.Name, OwnThemes.NameMax, Dil.T("Temanın adı")); name.TextChanged += (s, e) => own.Name = name.Text;
            Row(Dil.T("Adı"), null, name);
            void Hue(string title, int v, Action<int> set) => Slider(title, null, 0, 359, v, x => OwnThemes.HueName(x), x => { set((int)Math.Round(x)); Show(); });
            Hue(Dil.T("1. renk"), own.H1, v => own.H1 = v); Hue(Dil.T("2. renk"), own.H2, v => own.H2 = v);
            Slider(Dil.T("Canlılık"), Dil.T("Solda gri ve sade, sağda capcanlı"), 0, 100, own.Sat, x => Dil.Pct(Math.Round(x)), x => { own.Sat = (int)Math.Round(x); Show(); });
            UIElement Chips((string key, string name)[] all, string cur, string kind, Action<string> set)
            {
                var wp = new WrapPanel();
                foreach (var (key, nm) in all)
                {
                    var k = key; bool on = k == cur; var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 7, 12, 7) };
                    if (kind == Dil.T("Süs") && DockLook.Mini(k, 17) is { } m) { m.Margin = new Thickness(0, 0, 7, 0); sp.Children.Add(m); }
                    sp.Children.Add(T(nm, Theme.Body, Theme.TextPrimary, on ? Theme.Bold : Theme.Regular));
                    var b = Flyout.Clickable(sp, () => { set(k); Redraw(); }, Theme.RadiusMd, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                    b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 0, 7, 7);
                    System.Windows.Automation.AutomationProperties.SetName(b, kind + ": " + nm + (on ? Dil.T(", seçili") : "")); wp.Children.Add(b);
                }
                return wp;
            }
            Block(Dil.T("Süsü"), Dil.T("Dock'un köşelerine ve üst kapsülün iki yanına konur"), Chips(OwnThemes.Ornaments, own.Orn, Dil.T("Süs"), v => own.Orn = v));
            Block(Dil.T("Süzülen şey"), Dil.T("Fareyi üstüne getirince dökülür"), Chips(OwnThemes.Drifts, own.Drift, Dil.T("Süzülen"), v => own.Drift = v));
            var say = T("", Theme.Caption, Theme.TextSecondary); say.TextWrapping = TextWrapping.Wrap; say.Margin = new Thickness(6, 0, 0, 6);
            void Use(string key)
            {
                var t = OwnThemes.Find(key); if (t == null) return;
                S.DockLook = S.TopStyle = key; (S.Palette, S.Accent) = OwnThemes.Nearest(t); Changed(true, true); Redraw();
            }
            pane.Children.Add(Buttons(
                Flyout.PrimaryButton(Dil.T("Kaydet ve kullan"), () => { var key = OwnThemes.Save(own); if (key == null) { say.Text = Dil.F("En çok {0} tema olur. Önce birini sil.", OwnThemes.Max); return; } Use(key); }),
                Flyout.SecondaryButton(Dil.T("Şansıma"), () =>
                {
                    var q = Random.Shared; own.H1 = q.Next(360); own.H2 = (own.H1 + q.Next(20, 90) * (q.Next(2) == 0 ? 1 : -1) + 360) % 360; own.Sat = q.Next(55, 96);
                    own.Orn = OwnThemes.Ornaments[q.Next(1, OwnThemes.Ornaments.Length)].key; own.Drift = OwnThemes.Drifts[q.Next(1, OwnThemes.Drifts.Length)].key; Redraw();
                }),
                Flyout.SecondaryButton(Dil.T("Yeni"), () => { own = new OwnTheme(); Redraw(); }),
                Flyout.SecondaryButton(Dil.T("Kodu kopyala"), () => { try { Clipboard.SetText(OwnThemes.Code(own)); say.Text = Dil.T("Tema kodu kopyalandı. Arkadaşına yapıştır, o da “Kod yapıştır” desin."); } catch (Exception ex) { Program.Log(ex); say.Text = Dil.T("Pano şu an meşgul, bir daha dene."); } }),
                Flyout.SecondaryButton(Dil.T("Kod yapıştır"), () =>
                {
                    string c = null; try { c = Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch (Exception ex) { Program.Log(ex); }
                    if (OwnThemes.Parse(c) is { } t) { own = t; Redraw(); } else say.Text = Dil.T("Panoda tema kodu yok. Kod WINTER- diye başlar; hepsini kopyala, sonra yeniden bas.");
                })));
            pane.Children.Add(say);
            if (S.OwnThemes.Count == 0) return;
            Group(Dil.T("Temaların"), Dil.T("Kullanmak için üstüne bas"));
            var saved = new WrapPanel(); bool dark = Theme.PreviewColors(S.Theme, S.Palette, S.Accent).dark;
            foreach (var x in S.OwnThemes.ToList())
            {
                var t = x; string key = "own:" + t.Id; bool on = DockLook.Now == key;
                var card = new StackPanel { Width = 170, Margin = new Thickness(7) }; card.Children.Add(LookSample(key, dark, key));
                var foot = new Grid { Margin = new Thickness(4, 5, 0, 0) }; var nm = T(t.Name, Theme.Body, Theme.TextPrimary, Theme.Bold); nm.MaxWidth = 100; nm.HorizontalAlignment = HorizontalAlignment.Left; nm.VerticalAlignment = VerticalAlignment.Center; foot.Children.Add(nm);
                var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                acts.Children.Add(Flyout.IconButton("\uE70F", Dil.F("Düzenle: {0}", t.Name), () => { own = OwnThemes.Copy(t); Select("tema"); }, 28, 12));
                acts.Children.Add(Flyout.IconButton("\uE74D", Dil.F("Sil: {0}", t.Name), () =>
                {
                    if (MessageBox.Show(this, Dil.F("“{0}” teması silinsin mi?", t.Name), Dil.T("Kendi Teman"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    S.OwnThemes.Remove(t); if (own?.Id == t.Id) own.Id = ""; if (S.DockLook == key) S.DockLook = "plain"; if (S.TopStyle == key) S.TopStyle = "classic"; Changed(false, true); Redraw();
                }, 28, 12));
                foot.Children.Add(acts); card.Children.Add(foot);
                var b = Flyout.Clickable(card, () => Use(key), Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 7, 4);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Temam: {0}{1}", t.Name, on ? Dil.T(", seçili") : "")); saved.Children.Add(b);
            }
            pane.Children.Add(saved);
        }

        // ================= Guvenlik kilidi =================
        void BuildLock()
        {
            bool has = SecurityLock.HasPin;
            PasswordBox Box(string name)
            {
                var b = new PasswordBox
                {
                    MaxLength = SecurityLock.MaxPin, Width = 150, Height = 36, FontSize = 16, Padding = new Thickness(8, 5, 8, 5), VerticalContentAlignment = VerticalAlignment.Center,
                    Background = Theme.Brush(Theme.Field), Foreground = Theme.Fg(), CaretBrush = Theme.Fg(), BorderBrush = Theme.Ink(Theme.StrokeDefault)
                };
                b.PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
                System.Windows.Automation.AutomationProperties.SetName(b, name);
                return b;
            }
            Group(has ? Dil.T("PIN'i değiştir") : Dil.T("PIN belirle"), Dil.T("4 ile 8 rakam arası"));
            PasswordBox old = null;
            if (has) { old = Box(Dil.T("Şimdiki PIN")); Row(Dil.T("Şimdiki PIN"), null, old); }
            var a = Box(Dil.T("Yeni PIN")); Row(Dil.T("Yeni PIN"), null, a);
            var b2 = Box(Dil.T("Yeni PIN tekrar")); Row(Dil.T("Yeni PIN (tekrar)"), null, b2);
            var info = T("", Theme.Body, Theme.TextSecondary); info.TextWrapping = TextWrapping.Wrap; info.Margin = new Thickness(4, 4, 0, 8);
            void Say(string s, bool bad) { info.Text = s; info.Foreground = Theme.Brush(bad ? Theme.Danger : Theme.Success); }
            var save = Flyout.PrimaryButton(Dil.T("PIN'i kaydet"), () =>
            {
                if (has && !SecurityLock.Check(old.Password)) { Say(Dil.T("Şimdiki PIN yanlış."), true); return; }
                if (!SecurityLock.ValidPin(a.Password)) { Say(Dil.T("PIN 4 ile 8 rakam arasında olmalı."), true); return; }
                if (a.Password != b2.Password) { Say(Dil.T("İki PIN aynı değil."), true); return; }
                SecurityLock.SetPin(a.Password);
                Select("kilit");
            });
            if (has)
            {
                var del = Flyout.SecondaryButton(Dil.T("PIN'i kaldır"), () =>
                {
                    if (!SecurityLock.Check(old.Password)) { Say(Dil.T("Kaldırmak için şimdiki PIN'i yaz."), true); return; }
                    SecurityLock.ClearPin(); Select("kilit");
                });
                pane.Children.Add(Buttons(save, del, Flyout.SecondaryButton(Dil.T("Şimdi kilitle"), SecurityLock.Lock)));
            }
            else pane.Children.Add(Buttons(save));
            pane.Children.Add(info);

            Group(Dil.T("Arka plan"), Dil.T("Kilitliyken ekranda görünen resim"));
            var backs = new StackPanel(); pane.Children.Add(backs);
            LockBacks(backs);

            Group("Alarm");
            Row(Dil.T("Dokunulunca"), Dil.T("Süre verirsen sen PIN'i yazarken siren çalmaz"), Seg(new[] { Dil.T("Hemen"), Dil.T("5 sn"), Dil.T("10 sn") }, new[] { "0", "5", "10" }, S.LockDelay.ToString(), v => S.LockDelay = int.Parse(v)));
            bool playing = false;
            Row(Dil.T("Sesi dene"), Dil.T("Şu anki ses düzeyinde 2 saniye çalar. Gerçek alarm sesi sonuna kadar açar"), Flyout.SecondaryButton(Dil.T("Çal", "Play"), () =>
            {
                if (playing || SecurityLock.Active) return;
                playing = true;
                SecurityLock.Siren.Start(false);
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                t.Tick += (s, e) => { t.Stop(); playing = false; if (!SecurityLock.Active) SecurityLock.Siren.Stop(); };
                t.Start();
            }));
            Group(Dil.T("Fotoğraf"));
            var camInfo = T("", Theme.Caption, Theme.TextSecondary); camInfo.TextWrapping = TextWrapping.Wrap; camInfo.Margin = new Thickness(6, 4, 0, 4);
            Row(Dil.T("Dokunanın fotoğrafını çek"), Dil.T("Alarm çalınca kamera en çok 3 kare çeker. Kilit ekranında bu yazar. Fotoğraflar yalnız bu bilgisayarda, Resimler\\FloatingDock Kilit klasöründe durur"), Tog(Dil.T("Dokunanın fotoğrafını çek"), S.LockPhoto, v => S.LockPhoto = v));
            pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Kamerayı dene"), async () => { camInfo.Text = Dil.T("Kamera açılıyor…"); var (n, err) = await LockCamera.Shoot(1, () => false); camInfo.Text = n > 0 ? Dil.T("Çalışıyor, 1 fotoğraf kaydedildi.") : err ?? Dil.T("Kamera şu an kullanılıyor."); }),
                Flyout.SecondaryButton(Dil.T("Fotoğraf klasörü"), LockCamera.OpenFolder)));
            pane.Children.Add(camInfo);
            Group("Dock");
            Row(Dil.T("Dock'ta kilit düğmesi"), null, Tog(Dil.T("Dock'ta kilit düğmesi"), S.LockButton, v => S.LockButton = v));
            Note(Dil.T("Kulaklık takılıysa siren kulaklıktan çalar. Bu kilit caydırıcı bir alarmdır: Ctrl+Alt+Del engellenemez, önemli dosyaların için Windows'un kendi kilidini (Win+L) de kullan. PIN'i unutursan Ctrl+Alt+Del ile oturumu kapatıp yeniden açman yeterli."));
        }

        // ================= Oyun modu =================
        void BuildGame()
        {
            Row(Dil.T("Oyun modu"), Dil.T("Tam ekran oyun açılınca dock, üst kapsül ve bildirimler çekilir. Gelenler takvim panelinde birikir, oyun bitince haber verir"), Tog(Dil.T("Oyun modu"), S.GameMode, v => S.GameMode = v));
            Row(Dil.T("Köşede sıcaklık"), Dil.T("Sağ üstte küçük CPU ve GPU yazısı. Tıklamaları engellemez"), Tog(Dil.T("Köşede sıcaklık"), S.GameOverlay, v => S.GameOverlay = v));
            Note(Dil.T("Steam, Epic, Xbox, Riot, GOG, EA, Ubisoft, Battle.net, Roblox ve Minecraft oyunları ile tam ekran Direct3D oyunları kendiliğinden tanınır. Tarayıcıdaki tam ekran video oyun sayılmaz."));
            Note(Dil.T("Köşedeki yazı “çerçevesiz pencere” modundaki oyunlarda görünür. Bazı oyunlar özel tam ekranda üstüne hiçbir pencere çizdirmez; orada görünmez, gerisi yine çalışır. Oyunun dosyalarına ya da belleğine dokunulmaz."));
        }

        // ================= Calisma alanlari =================
        Workspace editing;

        void BuildAreas()
        {
            if (editing != null && !S.Workspaces.Contains(editing)) editing = null;
            if (editing != null) { BuildArea(editing); return; }
            foreach (var w in S.Workspaces)
            {
                var k = w;
                var bs = new StackPanel { Orientation = Orientation.Horizontal };
                var ed = Flyout.SecondaryButton(Dil.T("Düzenle"), () => { editing = k; Select("alan"); }); ed.Margin = new Thickness(0, 0, 8, 0); bs.Children.Add(ed);
                bs.Children.Add(Flyout.PrimaryButton(Dil.T("Aç"), () => _ = Workspaces.Open(k)));
                Row(w.Name, w.Apps.Count == 0 ? Dil.T("Henüz uygulama yok") : string.Join(", ", w.Apps.Take(4).Select(Workspaces.AppName)) + (w.Apps.Count > 4 ? Dil.F(" ve {0} tane daha", w.Apps.Count - 4) : ""), bs);
            }
            if (S.Workspaces.Count == 0) Note(Dil.T("Okul, oyun ya da kod için birlikte kullandığın uygulamaları bir kez seç; sonra hepsi tek tıkla açılsın."));
            Group(Dil.T("Yeni çalışma alanı"));
            void New(string name, string glyph) { var w = new Workspace { Name = name, Glyph = glyph }; S.Workspaces.Add(w); S.Save(); editing = w; Select("alan"); }
            var btns = Workspaces.Templates.Where(t => !S.Workspaces.Any(w => w.Name == t.name)).Select(t => (UIElement)Flyout.SecondaryButton(t.name, () => New(t.name, t.glyph))).ToList();
            btns.Add(Flyout.SecondaryButton(Dil.T("Boş alan"), () => New(Dil.T("Yeni alan"), "\uE821")));
            pane.Children.Add(Buttons(btns.ToArray()));
        }

        void BuildArea(Workspace w)
        {
            var name = new TextBox { Text = w.Name, MaxLength = 24, Width = 220, Height = 36, FontSize = 15, Padding = new Thickness(8, 5, 8, 5), VerticalContentAlignment = VerticalAlignment.Center, Background = Theme.Brush(Theme.Field), Foreground = Theme.Fg(), CaretBrush = Theme.Fg(), BorderBrush = Theme.Ink(Theme.StrokeDefault) };
            System.Windows.Automation.AutomationProperties.SetName(name, Dil.T("Çalışma alanının adı"));
            name.TextChanged += (s, e) => { if (name.Text.Trim().Length == 0) return; w.Name = name.Text.Trim(); Changed(); };
            pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("‹ Tüm alanlar"), () => { editing = null; Select("alan"); })));
            Row(Dil.T("Adı"), null, name);
            Group(Dil.T("Uygulamalar"));
            foreach (var a in w.Apps.ToList())
            {
                var k = a;
                Row(Workspaces.AppName(a), a.StartsWith("app:", StringComparison.Ordinal) ? null : a, Flyout.IconButton("\uE711", Dil.T("Çıkar"), () => { w.Apps.Remove(k); S.Save(); Select("alan"); }, 32, 12));
            }
            if (w.Apps.Count == 0) Note(Dil.T("Uygulamaları aç ve “Şu an açık olanları ekle”ye bas ya da tek tek seç."));
            void Put(IEnumerable<string> l) { foreach (var x in l) if (!w.Apps.Contains(x, StringComparer.OrdinalIgnoreCase)) w.Apps.Add(x); S.Save(); Select("alan"); }
            pane.Children.Add(Buttons(
                Flyout.PrimaryButton(Dil.T("Şu an açık olanları ekle"), () => Put(Workspaces.Running())),
                Flyout.SecondaryButton(Dil.T("Uygulama ya da dosya seç…"), () =>
                {
                    var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = Dil.T("Birlikte açılacaklar"), DereferenceLinks = false, Filter = Dil.T("Uygulamalar ve kısayollar|*.exe;*.lnk;*.url|Tüm dosyalar|*.*"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) };
                    if (d.ShowDialog(this) == true) Put(d.FileNames);
                })));
            Group(Dil.T("Geçince"));
            var papers = new List<string> { "" }; papers.AddRange(Wallpapers.All());
            var cb = Flyout.SecondaryButton(string.IsNullOrEmpty(w.Wallpaper) ? Dil.T("Değişmesin") : Wallpapers.NameOf(w.Wallpaper), null);
            var cm = new ContextMenu { PlacementTarget = cb, Placement = PlacementMode.Bottom };
            foreach (var p in papers) { var k = p; var it = new MenuItem { Header = p.Length == 0 ? Dil.T("Değişmesin") : Wallpapers.NameOf(p), IsCheckable = true, IsChecked = p == (w.Wallpaper ?? "") }; it.Click += (s, e) => { w.Wallpaper = k; S.Save(); Select("alan"); }; cm.Items.Add(it); }
            cb.MouseLeftButtonUp += (s, e) => cm.IsOpen = true;
            cb.KeyDown += (s, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) cm.IsOpen = true; };
            Row(Dil.T("Duvar kâğıdı"), null, cb);
            Row(Dil.T("Bildirimleri sustur"), Dil.T("Rahatsız etme açılır, başka bir alana geçince kapanır"), Tog(Dil.T("Bildirimleri sustur"), w.Quiet, v => w.Quiet = v));
            pane.Children.Add(Buttons(Flyout.PrimaryButton(Dil.T("Dene"), () => { S.Save(); _ = Workspaces.Open(w); }),
                Flyout.SecondaryButton(Dil.T("Bu alanı sil"), () => { S.Workspaces.Remove(w); S.Save(); editing = null; Select("alan"); })));
        }

        // ================= Ust kapsul =================
        void BuildTop()
        {
            Row(Dil.T("Üst kapsülü göster"), Dil.T("Bildirim ve ses göstergesi kapalıyken de çıkar"), Tog(Dil.T("Üst kapsül"), S.TopCapsule, v => S.TopCapsule = v));
            Row(Dil.T("Denetim ekranı"), Dil.T("Kapsüle tıkla ya da tutup aşağı çek: Wi-Fi, Bluetooth, ses, parlaklık, güç"), Tog(Dil.T("Denetim ekranı"), S.GlassPanel, v => S.GlassPanel = v));
            Group(Dil.T("Küçülünce"), Dil.T("Bir pencere tam boy olunca kapsül çekilir, yerinde bu kalır"));
            var rest = new StackPanel(); pane.Children.Add(rest);
            TopRest(rest);
            Group(Dil.T("Stil"));
            var styles = new StackPanel(); pane.Children.Add(styles);
            CapsuleStyles(styles);
            Row(Dil.T("Nabız'da iki göz"), Dil.T("Yalnız Nabız stilinde: saatin yanından fareyi izler, göz kırpar"), Tog(Dil.T("Nabız'da iki göz"), S.PulseEyes, v => S.PulseEyes = v));
            Group(Dil.T("Görünüm"));
            Row(Dil.T("Renk"), Dil.T("Kar Cam'da hep açık renk"), Seg(new[] { Dil.T("Koyu"), Dil.T("Siyah"), Dil.T("Lacivert"), Dil.T("Vurgu") }, new[] { "dark", "black", "navy", "accent" }, S.TopColor, v => S.TopColor = v));
            Slider(Dil.T("Boyut"), null, 80, 150, S.TopScale, x => Dil.Pct(Math.Round(x)), x => S.TopScale = (int)Math.Round(x));
            Slider(Dil.T("Köşe yuvarlaklığı"), null, 0, 17, S.TopRadius, x => x > 16.5 ? Dil.T("Tam yuvarlak") : Math.Round(x) + " px", x => S.TopRadius = (int)Math.Round(x));
            Slider(Dil.T("Opaklık"), Dil.T("Bildirimler ve açılan paneller hep tam opak kalır"), 30, 100, S.TopOpacity, x => Dil.Pct(Math.Round(x)), x => S.TopOpacity = (int)Math.Round(x));
            Group(Dil.T("İçindekiler"), Dil.T("Oklarla sırasını değiştir"));
            var parts = new StackPanel(); pane.Children.Add(parts);
            TopParts(parts);
            var own = new TextBox { Text = S.TopText, MaxLength = 24, Width = 200, Height = 36, FontSize = 15, Padding = new Thickness(8, 5, 8, 5), VerticalContentAlignment = VerticalAlignment.Center, Background = Theme.Brush(Theme.Field), Foreground = Theme.Fg(), CaretBrush = Theme.Fg(), BorderBrush = Theme.Ink(Theme.StrokeDefault) };
            System.Windows.Automation.AutomationProperties.SetName(own, Dil.T("Kapsülde görünecek yazı"));
            own.TextChanged += (s, e) => { S.TopText = own.Text; Changed(); };
            Row(Dil.T("Kendi yazın"), Dil.T("Adın, takımın, ne istersen. Boşsa görünmez"), own);
            Slider(Dil.T("Sıcaklık uyarısı"), Dil.T("Bu değerden sonra sayı turuncu olur"), 60, 100, S.TopHot, x => Math.Round(x) + "°C", x => S.TopHot = (int)Math.Round(x));
            Group(Dil.T("Gezen surat"), Dil.T("Kapsüldeki surat dock'un üstünde yürür. Tutup taşıyabilir, dürtebilirsin. Tam ekranda, oyunda ve dock gizlenince kendisi kaybolur"));
            Row(Dil.T("Ne yapsın"), Dil.T("Otursun: bıraktığın yerde kalır, hiç gezmez. Yukarıda kalsın: dock'a inmez, yalnız kapsülde durur"), Seg(new[] { Dil.T("Gezsin"), Dil.T("Otursun"), Dil.T("Yukarıda kalsın") }, new[] { "walk", "sit", "up" }, !S.Pet ? "up" : S.PetSit ? "sit" : "walk", v => { S.Pet = v != "up"; if (v != "up") S.PetSit = v == "sit"; }));
            Row(Dil.T("Masaüstünde dolansın"), Dil.T("Ara sıra dock'tan atlayıp boş masaüstünde gezer, fareden oraya da kaçar. Açık pencerelerin üstüne çıkmaz"), Tog(Dil.T("Masaüstünde dolansın"), S.PetRoam, v => S.PetRoam = v));
            Row(Dil.T("İmleci kapsın"), Dil.T("Masaüstünde gezerken boş duran imleci alıp biraz kaçırır. Fareyi oynatınca ya da tıklayınca hemen bırakır"), Tog(Dil.T("İmleci kapsın"), S.PetGrab, v => S.PetGrab = v));
            Slider(Dil.T("Boyu"), null, 0.8, 2, S.PetSize, x => Dil.Pct(Math.Round(x * 100)), x => S.PetSize = Math.Round(x, 1));
            Group("Pomodoro", Dil.T("Kapsüle sağ tıkla ya da takvim panelinden başlat. Surat gözlük takıp seninle odaklanır"));
            Slider(Dil.T("Odak süresi"), null, 10, 60, S.PomoWork, x => Dil.F("{0} dk", Math.Round(x)), x => S.PomoWork = (int)Math.Round(x));
            Slider(Dil.T("Mola süresi"), Dil.T("Dördüncü turdan sonra üç katı"), 3, 20, S.PomoBreak, x => Dil.F("{0} dk", Math.Round(x)), x => S.PomoBreak = (int)Math.Round(x));
            Row(Dil.T("Odakta bildirimleri sustur"), Dil.T("Gelenler takvim panelinde birikir, molada bakarsın"), Tog(Dil.T("Odakta bildirimleri sustur"), S.PomoQuiet, v => S.PomoQuiet = v));
            Row(Dil.T("Başlat"), Pomodoro.Today > 0 ? Dil.F("Bugün {0} tur bitirdin", Pomodoro.Today) : Dil.T("Kapsüle sağ tıklayıp da başlatabilirsin"), Flyout.SecondaryButton(Dil.T("Pomodoro başlat"), Pomodoro.Start));
            Group(Dil.T("Davranış"));
            Row(Dil.T("Sakin mod"), Dil.T("Küçük haberler susar: internet, indirme, klavye dili, pil, yoran uygulama. Mesajlar, alarm ve kamera uyarısı kalır"), Tog(Dil.T("Sakin mod"), S.CalmMode, v => S.CalmMode = v));
            Row(Dil.T("Duruma göre değişsin"), Dil.T("Müzikte ses dalgası, dosya gelirken ilerleme, telefon şarja takılınca pili"), Tog(Dil.T("Duruma göre değişsin"), S.TopSmart, v => S.TopSmart = v));
            Row(Dil.T("Canlı takip"), Dil.T("Süren işler kapsülün yanında küçük yuvarlak olur: kayıt, sayaç, telefon dosyası, indirme. Tıklayınca kapsül onu gösterir"), Tog(Dil.T("Canlı takip"), S.LiveTrack, v => S.LiveTrack = v));
            Row(Dil.T("Yaklaşık ısıyı göster"), Dil.T("Gerçek ısı okunamazsa anakartın ısı bölgesini gösterir. Çoğu bilgisayarda CPU ısısı değildir, yanlış olabilir"), Tog(Dil.T("Yaklaşık ısıyı göster"), S.ApproxTemp, v => S.ApproxTemp = v));
            Row(Dil.T("Yoran uygulamayı söylesin"), Dil.T("Bir uygulama işlemciyi uzun süre çok kullanırsa kapsül adını söyler, surat terler"), Tog(Dil.T("Yoran uygulamayı söylesin"), S.HeavyAlert, v => S.HeavyAlert = v));
            Row(Dil.T("Ekran görüntüsü önizlemesi"), Dil.T("Ekran görüntüsü alınca kapsülde çıkar: kaydet ya da telefona gönder"), Tog(Dil.T("Ekran görüntüsü önizlemesi"), S.ShotPreview, v => S.ShotPreview = v));
            Group(Dil.T("Ekran kaydı"), Dil.T("Denetim ekranındaki kamera düğmesiyle ya da kapsüle sağ tıklayıp başlat. Farenin durduğu ekranı kaydeder, Ctrl + Alt + R durdurur. Dosya yalnız senin bilgisayarında kalır: Videolar, Ekran kayıtları"));
            Row(Dil.T("Bilgisayarın sesi"), Dil.T("Müzik, video, oyun sesi kayda girer"), Tog(Dil.T("Bilgisayarın sesi"), S.RecSound, v => S.RecSound = v));
            Row(Dil.T("Mikrofon"), Dil.T("Kendi sesin de kayda girer. Sen açmadan kapalıdır"), Tog(Dil.T("Mikrofon"), S.RecMic, v => S.RecMic = v));
            Row(Dil.T("3-2-1 geri sayım"), null, Tog(Dil.T("3-2-1 geri sayım"), S.RecCount, v => S.RecCount = v));
            Row(Dil.T("Dock'ta kayıt düğmesi"), Dil.T("Tek tıkla başlat, tek tıkla durdur"), Tog(Dil.T("Dock'ta kayıt düğmesi"), S.DockRecord, v => S.DockRecord = v));
            Group(Dil.T("Haberler"));
            Row(Dil.T("Mesajın uygulaması görünsün"), Dil.T("WhatsApp gibi bir mesaj gelince uygulamanın simgesi, sen bakana kadar kapsülde kalır"), Tog(Dil.T("Mesajın uygulaması görünsün"), S.MessageBadge, v => S.MessageBadge = v));
            Row(Dil.T("İnternet haberi"), Dil.T("İnternet gidince ve gelince kapsül söyler, surat üzülür"), Tog(Dil.T("İnternet haberi"), S.InternetNote, v => S.InternetNote = v));
            Row(Dil.T("İndirme haberi"), Dil.T("Tarayıcıdan inen dosya bitince söyler, tıklayınca klasörü açılır"), Tog(Dil.T("İndirme haberi"), S.DownloadNote, v => S.DownloadNote = v));
            Row(Dil.T("Klavye dili"), Dil.T("TR ve EN arasında geçince kapsülde görünür"), Tog(Dil.T("Klavye dili"), S.KeyboardNote, v => S.KeyboardNote = v));
            Row(Dil.T("Renk seçici"), Dil.T("Kapsüle sağ tıklayıp da açabilirsin. Tıkladığın rengin kodu kopyalanır, Esc vazgeçer"), Flyout.SecondaryButton(Dil.T("Renk seç"), ColorPicker.Start));
            Row(Dil.T("Kamera ve mikrofon ışığı"), Dil.T("Bir uygulama kamerayı kullanınca yeşil, mikrofonu kullanınca turuncu nokta yanar"), Tog(Dil.T("Kamera ve mikrofon ışığı"), S.PrivacyDot, v => S.PrivacyDot = v));
            Row(Dil.T("Yılbaşı geri sayımı"), Dil.T("31 Aralık'ın son saatinde kapsül sayar, gece yarısı havai fişek"), Tog(Dil.T("Yılbaşı geri sayımı"), S.NewYearCountdown, v => S.NewYearCountdown = v));
            Slider(Dil.T("Yatay konum"), Dil.T("Kapsülü fareyle de sürükleyebilirsin"), 0.1, 0.9, S.IslandX, x => Math.Abs(x - 0.5) < 0.015 ? Dil.T("Orta") : Dil.Pct(Math.Round(x * 100)), x => S.IslandX = Math.Abs(x - 0.5) < 0.015 ? 0.5 : Math.Round(x, 3));
        }

        /// <summary>Tam boy pencerede kuculunce kalan goz / cizgi: bicim, renk, bakis.</summary>
        void TopRest(StackPanel box)
        {
            box.Children.Clear();
            box.Children.Add(RowEl(Dil.T("Tam boy pencerede küçül"), Dil.T("Sekmeleri kapatmasın diye"), Tog(Dil.T("Tam boy pencerede küçül"), S.TopShrink, v => { S.TopShrink = v; TopRest(box); })));
            if (!S.TopShrink) return;
            var view = new Border { Height = 72, CornerRadius = new CornerRadius(Theme.RadiusMd), IsHitTestVisible = false, Background = new LinearGradientBrush(Color.FromRgb(0x0B, 0x12, 0x33), Color.FromRgb(0x24, 0x3A, 0x86), 20), Child = new Viewbox { Height = Eyes.Now == "line" ? 8 : Eyes.Now == "face" ? 50 : 38, Child = Eyes.Sample(Eyes.Now) } };
            box.Children.Add(BlockEl(Dil.T("Küçülünce ne kalsın"), Eyes.Now == "line" ? Dil.T("İnce bir çizgi") : Dil.T("Üstünde biraz durunca kapsül açılır. Tıklarsan güler, çok dürtersen kızar, çift tıklarsan başı döner"), view));
            box.Children.Add(RowEl(Dil.T("Biçim"), null, Flyout.Segmented(new[] { Dil.T("Surat"), Dil.T("İki göz"), Dil.T("Tek göz"), Dil.T("Çizgi") }, Math.Max(0, Array.IndexOf(new[] { "face", "eyes", "eye", "line" }, Eyes.Now)), i => { S.TopRest = new[] { "face", "eyes", "eye", "line" }[i]; Changed(); Dispatcher.BeginInvoke(new Action(() => TopRest(box))); })));
            if (Eyes.Now == "line") return;
            if (Eyes.Now != "eye")
            {
                box.Children.Add(RowEl(Dil.T("Göz stili"), null, Flyout.Segmented(Array.ConvertAll(Eyes.Styles, x => x.name), Math.Max(0, Array.FindIndex(Eyes.Styles, x => x.key == Eyes.Style)), i => { S.EyeStyle = Eyes.Styles[i].key; Changed(); Dispatcher.BeginInvoke(new Action(() => TopRest(box))); })));
                if (S.FaceMoods)
                {
                    var moods = new WrapPanel();
                    foreach (var (m, name) in Eyes.Moods)
                    {
                        var cell = new StackPanel { Margin = new Thickness(0, 0, 10, 6) };
                        cell.Children.Add(new Viewbox { Height = Eyes.Now == "face" ? 30 : 20, Child = Eyes.Sample(Eyes.Now, m), HorizontalAlignment = HorizontalAlignment.Center });
                        cell.Children.Add(new TextBlock { Text = name, FontSize = 11, Foreground = Theme.Fg(150), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                        moods.Children.Add(cell);
                    }
                    box.Children.Add(BlockEl(Dil.T("İfadeleri"), Dil.T("Müzik çalınca keyiflenir, bildirim gelince şaşırır, işlemci ısınınca terler, gece uykusu gelir"), moods));
                }
                if (Eyes.Now == "face")
                {
                    box.Children.Add(RowEl(Dil.T("Havaya göre giyinsin"), Weather.Enabled ? Dil.T("Yağmurda şemsiye, karda atkı, sıcakta güneş gözlüğü") : Dil.T("Çalışması için Hava durumu ayarından şehrini seç"), Tog(Dil.T("Havaya göre giyinsin"), S.FaceWeather, v => { S.FaceWeather = v; TopRest(box); })));
                    if (S.FaceWeather)
                    {
                        var fits = new WrapPanel();
                        foreach (var (wr, wn) in Eyes.Outfits)
                        {
                            var cell = new StackPanel { Margin = new Thickness(0, 0, 10, 6) };
                            cell.Children.Add(new Viewbox { Height = 30, Child = Eyes.SampleWear(wr), HorizontalAlignment = HorizontalAlignment.Center });
                            cell.Children.Add(new TextBlock { Text = wn, FontSize = 11, Foreground = Theme.Fg(150), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
                            fits.Children.Add(cell);
                        }
                        box.Children.Add(BlockEl(Dil.T("Dolabı"), null, fits));
                    }
                    var nm = Field(S.FaceName, 16, Dil.T("Suratın adı")); nm.TextChanged += (s, e) => { S.FaceName = nm.Text.Trim(); Changed(); };
                    box.Children.Add(RowEl(Dil.T("Adı"), Dil.T("Karşılama ekranında ve telefonda bu adla görünür"), nm));
                    var bd = Field(Life.ShowDay(S.Birthday), 5, Dil.T("Doğum günün, gün nokta ay"));
                    bd.TextChanged += (s, e) => { var v = bd.Text.Trim().Length == 0 ? "" : Life.ParseDay(bd.Text); bd.BorderBrush = v == null ? Theme.Brush(Color.FromRgb(0xFF, 0x7A, 0x55)) : Theme.Ink(Theme.StrokeDefault); if (v != null && v != S.Birthday) { S.Birthday = v; Changed(); } };
                    box.Children.Add(RowEl(Dil.T("Doğum günün"), Dil.T("Gün.ay yaz, örnek 15.03. O gün şapka takar, konfeti patlatır. Bilgisayarından çıkmaz"), bd));
                }
                box.Children.Add(RowEl(Dil.T("Tepki versin"), Dil.T("Kapalıyken hep aynı ifadede durur"), Tog(Dil.T("Tepki versin"), S.FaceMoods, v => { S.FaceMoods = v; TopRest(box); })));
                box.Children.Add(RowEl(Dil.T("Stile göre giyinsin"), Dil.T("Sakura, Kar Cam, Neon, Yıldızlı Gece ve Yılbaşı stillerinde suratın kendi rengi ve süsü olur"), Tog(Dil.T("Stile göre giyinsin"), S.FaceTheme, v => { S.FaceTheme = v; Changed(); TopRest(box); })));
            }
            var wp = new WrapPanel();
            void Add(string key, Color c, string name)
            {
                bool on = S.EyeColor == key;
                var g = new Grid { Width = 23, Height = 23 };
                g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = Theme.Brush(c), Stroke = Theme.Fg(60), StrokeThickness = 0.6 });
                if (on) g.Children.Add(new TextBlock { Text = "\uE73E", FontFamily = Theme.Icons, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x17)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                var ring = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(2.5), BorderBrush = on ? Theme.Fg() : Brushes.Transparent, Child = g };
                var b = Flyout.Clickable(ring, () => { S.EyeColor = key; Changed(); TopRest(box); }, 20);
                b.Margin = new Thickness(0, 0, 1, 0); b.ToolTip = name;
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Göz rengi: {0}{1}", name, on ? Dil.T(", seçili") : ""));
                wp.Children.Add(b);
            }
            foreach (var p in Eyes.Palette) Add(p.key, p.color, p.name);
            Add("accent", Theme.AccentOnDark, Dil.T("Vurgu rengi"));
            box.Children.Add(BlockEl(Dil.T("Göz rengi"), null, wp));
            box.Children.Add(RowEl(Dil.T("Fareye baksın"), Dil.T("Arada göz de kırpar, iki dakika dokunmazsan uyur. Tasarruf ayarında durur"), Tog(Dil.T("Fareye baksın"), S.EyeFollow, v => S.EyeFollow = v)));
        }

        /// <summary>Stiller: her biri kendi kucuk ornegiyle.</summary>
        TextBox Field(string text, int max, string name)
        {
            var t = new TextBox { Text = text, MaxLength = max, Width = 160, Height = 36, FontSize = 15, Padding = new Thickness(8, 5, 8, 5), VerticalContentAlignment = VerticalAlignment.Center, Background = Theme.Brush(Theme.Field), Foreground = Theme.Fg(), CaretBrush = Theme.Fg(), BorderBrush = Theme.Ink(Theme.StrokeDefault) };
            System.Windows.Automation.AutomationProperties.SetName(t, name); return t;
        }

        void CapsuleStyles(StackPanel box)
        {
            box.Children.Clear();
            foreach (var (key, name, desc) in CapsuleStyle.All)
            {
                var k = key; bool on = CapsuleStyle.Now == k;
                var g = new Grid { Margin = new Thickness(14, 9, 12, 9) };
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                tx.Children.Add(T(name, Theme.Body, Theme.TextPrimary, Theme.Bold));
                var d = T(desc, Theme.Caption, Theme.TextTertiary); d.TextWrapping = TextWrapping.Wrap; tx.Children.Add(d);
                g.Children.Add(tx);
                var sample = CapsuleStyle.Sample(k, 4); sample.Margin = new Thickness(14, 10, 14, 10);
                var view = new Border { CornerRadius = new CornerRadius(Theme.RadiusMd), Background = new LinearGradientBrush(Color.FromRgb(0x0B, 0x12, 0x33), Color.FromRgb(0x24, 0x3A, 0x86), 20), Height = 48, IsHitTestVisible = false, Child = new Viewbox { Child = sample, StretchDirection = StretchDirection.DownOnly } };
                Grid.SetColumn(view, 1); g.Children.Add(view);
                var b = Flyout.Clickable(g, () => { if (k == "newyear" && S.TopStyle != "newyear") S.TopStyleBefore = S.TopStyle; S.TopStyle = k; Changed(); CapsuleStyles(box); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 0, 3);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Kapsül stili: {0}{1}", name, on ? Dil.T(", seçili") : ""));
                box.Children.Add(b);
            }
        }

        /// <summary>Kapsulun bolumleri: ac / kapat ve sirala. Yalniz bu kutu yeniden cizilir (sayfa basa kaymasin).</summary>
        void TopParts(StackPanel box)
        {
            var main = pane; pane = box; // Row bu kutuya eklesin
            try
            {
                box.Children.Clear();
                var order = IslandWindow.Order();
                foreach (var key in order)
                {
                    var k = key; int i = order.IndexOf(k);
                    var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    void Move(int d) { var o = IslandWindow.Order(); int at = o.IndexOf(k), to = at + d; if (to < 0 || to >= o.Count) return; o.RemoveAt(at); o.Insert(to, k); S.TopOrder = o; Changed(); TopParts(box); }
                    var up = Flyout.IconButton("\uE70E", Dil.T("Öne al"), () => Move(-1), 30, 11); up.Opacity = i == 0 ? 0.3 : 1;
                    var dn = Flyout.IconButton("\uE70D", Dil.T("Arkaya al"), () => Move(1), 30, 11); dn.Opacity = i == order.Count - 1 ? 0.3 : 1; dn.Margin = new Thickness(0, 0, 10, 0);
                    r.Children.Add(up); r.Children.Add(dn);
                    switch (k)
                    {
                        case "cpu":
                            r.Children.Add(Tog(Dil.T("İşlemci"), S.TopCpu || S.TopTemp, v => { S.TopCpu = v; S.TopTemp = v; }));
                            Row(Dil.T("İşlemci"), Sensors.CpuTemp == null ? Dil.T("Kullanım. Windows gerçek CPU ısısını vermiyor; ücretsiz LibreHardwareMonitor açıkken okunur") : Dil.F("Sıcaklık ve kullanım. Kaynak: {0}", Sensors.Source), r); break;
                        case "ram": r.Children.Add(Tog(Dil.T("Bellek"), S.TopRam, v => S.TopRam = v)); Row(Dil.T("Bellek (RAM)"), null, r); break;
                        case "gpu": r.Children.Add(Tog(Dil.T("GPU sıcaklığı"), S.TopGpu, v => S.TopGpu = v)); Row(Dil.T("GPU sıcaklığı"), Sensors.GpuTemp == null ? Dil.T("Yalnız NVIDIA kartlarda okunur; bu bilgisayarda bulunamadı") : "NVIDIA", r); break;
                        case "net": r.Children.Add(Tog(Dil.T("İnternet hızı"), S.TopNet, v => S.TopNet = v)); Row(Dil.T("İnternet hızı"), Dil.T("O anki indirme hızı"), r); break;
                        case "weather": r.Children.Add(Tog(Dil.T("Hava durumu"), S.TopWeather, v => S.TopWeather = v)); Row(Dil.T("Hava durumu"), Dil.T("Şehir dock ayarlarından seçilir"), r); break;
                        case "phone": r.Children.Add(Tog(Dil.T("Telefonun pili"), S.TopPhone, v => S.TopPhone = v)); Row(Dil.T("Telefonun pili"), Dil.T("Telefon bağlıyken"), r); break;
                        case "clock": r.Children.Add(Tog(Dil.T("Saat"), S.TopClock, v => S.TopClock = v)); Row(Dil.T("Saat"), null, r); break;
                        case "text": Row(Dil.T("Kendi yazın"), Dil.T("Aşağıdan yaz"), r); break;
                    }
                }
            }
            finally { pane = main; }
        }

        /// <summary>Kilit arka planlari: duz, masaustu, duvar kagitlari ve kendi resmin; sagda kilidin kucuk ornegi.</summary>
        void LockBacks(StackPanel box)
        {
            var main = pane; pane = box;
            try
            {
                box.Children.Clear();
                var wrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
                void Tile(string id)
                {
                    bool on = S.LockBack == id;
                    var pic = new Border { Width = 108, Height = 61, CornerRadius = new CornerRadius(Theme.RadiusMd), Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x14)) };
                    if (id == "desktop") LockBackground.Load(id, 240, 135, i => { if (i != null) pic.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; });
                    else if (id != "" && Wallpapers.Thumbnail(id) is ImageSource th) pic.Background = new ImageBrush(th) { Stretch = Stretch.UniformToFill };
                    var name = T(LockBackground.Name(id), Theme.Caption, on ? Theme.TextPrimary : Theme.TextSecondary); name.MaxWidth = 108; name.Margin = new Thickness(2, 5, 0, 0);
                    var sp = new StackPanel { Margin = new Thickness(5), Children = { pic, name } };
                    var b = Flyout.Clickable(sp, () => { S.LockBack = id; Changed(); LockBacks(box); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : (byte)0);
                    if (on) b.BorderBrush = Theme.Brush(Theme.Accent);
                    b.Margin = new Thickness(0, 0, 4, 4);
                    System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Kilit arka planı: {0}{1}", LockBackground.Name(id), on ? Dil.T(", seçili") : ""));
                    wrap.Children.Add(b);
                }
                Tile("desktop"); Tile("");
                foreach (var id in Wallpapers.All()) Tile(id);
                box.Children.Add(wrap);
                box.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Kendi resmini ekle…"), () =>
                {
                    var d = new Microsoft.Win32.OpenFileDialog { Title = Dil.T("Kilit için resim seç"), Filter = Dil.T("Görseller|*.jpg;*.jpeg;*.png;*.bmp;*.jfif;*.webp|Tüm dosyalar|*.*"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) };
                    if (d.ShowDialog(this) != true) return;
                    try { S.LockBack = Wallpapers.AddCustom(d.FileName); Changed(saveNow: true); LockBacks(box); } catch (Exception ex) { Program.Log(ex); }
                })));
                if (S.LockBack != "")
                {
                    Row(Dil.T("Bulanık"), Dil.T("Buzlu cam gibi"), Tog(Dil.T("Bulanık"), S.LockBlur, v => { S.LockBlur = v; LockSample(); }));
                    Slider(Dil.T("Karartma"), Dil.T("Yüksek değerde saat ve tuşlar daha rahat okunur"), 20, 85, S.LockDim, x => Dil.Pct(Math.Round(x)), x => { S.LockDim = (int)Math.Round(x); if (lockTint != null) lockTint.Color = LockBackground.Tint(true); });
                }
            }
            finally { pane = main; }
            LockSample();
        }

        SolidColorBrush lockTint;

        void LockSample()
        {
            previewExtra.Children.Clear();
            var cap = T(Dil.T("Kilit ekranı"), Theme.Caption, Theme.TextTertiary); cap.Margin = new Thickness(2, 8, 0, 6);
            var g = new Grid { Height = 150, Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x14)) };
            var tint = lockTint = new SolidColorBrush(LockBackground.Tint(false));
            g.Children.Add(new Border { Background = tint });
            TextBlock W(string s, double size, FontWeight w) => new TextBlock { Text = s, FontFamily = Theme.Display, FontSize = size, FontWeight = w, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 0; i < 4; i++) dots.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(4, 0, 4, 0), Background = i < 2 ? Brushes.White : Theme.OnDark(70) });
            g.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { W(DateTime.Now.ToString("HH:mm"), 34, Theme.Bold), W(Dil.T("Kilitli"), 12.5, Theme.Regular), dots } });
            LockBackground.Load(S.LockBack, 480, 270, img => { if (img == null) return; g.Children.Insert(0, LockBackground.Layer(img, S.LockBlur, 7)); tint.Color = LockBackground.Tint(true); });
            g.SizeChanged += (s, e) => g.Clip = new RectangleGeometry(new Rect(e.NewSize), Theme.RadiusLg, Theme.RadiusLg);
            previewExtra.Children.Add(cap); previewExtra.Children.Add(g);
        }

        // ================= Calistir (Win+R) =================
        void BuildRun()
        {
            Row(Dil.T("Win+R bizim Çalıştır'ı açsın"), Dil.T("Kapalıyken Windows'un kendi Çalıştır penceresi açılır"), Tog(Dil.T("Win+R bizim Çalıştır'ı açsın"), S.RunBox, v => S.RunBox = v));
            Row(Dil.T("Açılacağı yer"), null, Seg(new[] { Dil.T("Dock'un üstü"), Dil.T("Ortada"), Dil.T("Sol altta") }, new[] { "dock", "center", "left" }, S.RunPosition, v => S.RunPosition = v));
            Group(Dil.T("Kısayollar"), Dil.T("Çalıştır'da düğme olarak durur, tek tıkla açılır"));
            var box = new StackPanel(); pane.Children.Add(box);
            RunFavs(box);
            Group(Dil.T("Geçmiş"));
            Row(Dil.T("Son komut hazır gelsin"), Dil.T("Yazmaya başlayınca silinir"), Tog(Dil.T("Son komut hazır gelsin"), S.RunFillLast, v => S.RunFillLast = v));
            Row(Dil.T("Geçmişi tut"), Dil.T("Son 30 komut, yalnız bu bilgisayarda"), Tog(Dil.T("Geçmişi tut"), S.RunKeepHistory, v => S.RunKeepHistory = v));
            Row(Dil.T("Windows'un geçmişini de göster"), null, Tog(Dil.T("Windows'un geçmişini de göster"), S.RunWindowsHistory, v => S.RunWindowsHistory = v));
            pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Geçmişi temizle"), () => { S.RunHistory.Clear(); Changed(saveNow: true); })));
        }

        void RunFavs(StackPanel box)
        {
            var main = pane; pane = box;
            try
            {
                box.Children.Clear();
                foreach (var f in S.RunFavorites.ToList())
                {
                    var cmd = f; var (name, _) = RunCommands.Describe(cmd);
                    Row(name ?? cmd, name == null ? null : cmd, Flyout.IconButton("\uE74D", Dil.F("Kaldır: {0}", cmd), () => { S.RunFavorites.Remove(cmd); Changed(); RunFavs(box); }, 30, 12));
                }
                var t = new TextBox { MaxLength = 260, Width = 200, Height = 36, FontSize = 15, Padding = new Thickness(8, 5, 8, 5), VerticalContentAlignment = VerticalAlignment.Center, Background = Theme.Brush(Theme.Field), Foreground = Theme.Fg(), CaretBrush = Theme.Fg(), BorderBrush = Theme.Ink(Theme.StrokeDefault) };
                System.Windows.Automation.AutomationProperties.SetName(t, Dil.T("Eklenecek komut, klasör ya da site"));
                void AddIt()
                {
                    var c = t.Text.Trim();
                    if (c.Length == 0 || S.RunFavorites.Count >= 8 || S.RunFavorites.Contains(c, StringComparer.OrdinalIgnoreCase)) return;
                    S.RunFavorites.Add(c); Changed(); RunFavs(box);
                }
                t.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; AddIt(); } };
                var add = new StackPanel { Orientation = Orientation.Horizontal };
                add.Children.Add(t); var b = Flyout.SecondaryButton(Dil.T("Ekle"), AddIt); b.Margin = new Thickness(8, 0, 0, 0); add.Children.Add(b);
                Row(Dil.T("Yeni ekle"), S.RunFavorites.Count >= 8 ? Dil.T("En çok 8 kısayol olur") : Dil.T("Program, klasör ya da site"), add);
            }
            finally { pane = main; }
        }

        // ================= Guncelleme =================
        void BuildUpdate()
        {
            if (Store.Packaged)
            {
                Row("Winterdeck " + Updater.Short(Updater.Current), Dil.T("Microsoft Store'dan kurulu. Yeni sürümleri Store kendisi kurar"),
                    Flyout.SecondaryButton(Dil.T("Store'da güncellemelere bak"), () => WindowsStart.OpenSettings("ms-windows-store://downloadsandupdates")));
                Row(Dil.T("Microsoft Store'da puan ver"), Dil.T("Yorumun başkalarının da bulmasını sağlar"), Flyout.SecondaryButton(Dil.T("Puan ver"), Rate.Open));
                return;
            }
            var box = new StackPanel(); pane.Children.Add(box);
            TextBlock pct = null; ColumnDefinition done = null, left = null; Updater.Stage? shown = null;
            void Render()
            {
                var st = Updater.State;
                if (st == Updater.Stage.Downloading && shown == st)
                {
                    var p = Math.Clamp(Updater.Progress, 0, 1);
                    pct.Text = Dil.F("İndiriliyor: %{0}", (int)(p * 100)); done.Width = new GridLength(p, GridUnitType.Star); left.Width = new GridLength(1 - p, GridUnitType.Star);
                    return;
                }
                shown = st; box.Children.Clear();
                string title = st switch
                {
                    Updater.Stage.Checking => Dil.T("Bakılıyor…"),
                    Updater.Stage.UpToDate => Dil.T("En yeni sürümü kullanıyorsun"),
                    Updater.Stage.Available => Dil.F("Winterdeck {0} hazır", Updater.Latest),
                    Updater.Stage.Downloading => Dil.F("Winterdeck {0} indiriliyor", Updater.Latest),
                    Updater.Stage.Installing => Dil.T("Kuruluyor, dock birazdan yeniden açılacak…"),
                    Updater.Stage.Error => Dil.T("Olmadı"),
                    _ => "Winterdeck " + Updater.Short(Updater.Current)
                };
                string desc = st == Updater.Stage.Error ? Updater.Error : Dil.F("Sendeki sürüm: {0}{1}", Updater.Short(Updater.Current), Updater.CheckedAt > DateTime.MinValue ? Dil.F("  ·  Son bakılan: {0}", Updater.CheckedAt.ToString("HH:mm")) : "");
                if (st == Updater.Stage.Downloading)
                {
                    var sp = new StackPanel();
                    pct = T(Dil.T("İndiriliyor: %0"), Theme.Body, Theme.TextSecondary); pct.Margin = new Thickness(0, 0, 0, 8); sp.Children.Add(pct);
                    var bar = new Grid { Height = 6 };
                    done = new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) }; left = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
                    bar.ColumnDefinitions.Add(done); bar.ColumnDefinitions.Add(left);
                    var track = new Border { CornerRadius = new CornerRadius(3), Background = Theme.Ink(Theme.SurfaceSelected) }; Grid.SetColumnSpan(track, 2);
                    bar.Children.Add(track); bar.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Theme.Brush(Theme.Accent) });
                    sp.Children.Add(bar);
                    var stop = Flyout.SecondaryButton(Dil.T("Vazgeç"), Updater.Cancel); stop.HorizontalAlignment = HorizontalAlignment.Left; stop.Margin = new Thickness(0, 12, 0, 0); sp.Children.Add(stop);
                    box.Children.Add(BlockEl(title, desc, sp));
                    return;
                }
                UIElement act = st == Updater.Stage.Available ? Flyout.PrimaryButton(Dil.T("Şimdi güncelle"), () => _ = Updater.InstallAsync())
                    : st is Updater.Stage.Checking or Updater.Stage.Installing ? new Border()
                    : Flyout.SecondaryButton(st == Updater.Stage.Error ? Dil.T("Tekrar dene") : Dil.T("Yeni sürüme bak"), () => _ = Updater.CheckAsync(false));
                box.Children.Add(RowEl(title, desc, act));
                if (st == Updater.Stage.Error) box.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("İndirme sayfasını aç"), Updater.OpenPage)));
                if (Updater.Notes.Length > 0 && st is Updater.Stage.Available or Updater.Stage.UpToDate)
                {
                    var n = T(Updater.Notes, Theme.Body, Theme.TextSecondary); n.TextWrapping = TextWrapping.Wrap; n.LineHeight = 20;
                    box.Children.Add(BlockEl(Dil.F("{0} sürümündeki yenilikler", Updater.Latest), null, n));
                }
            }
            Action ch = () => Dispatcher.BeginInvoke(new Action(Render));
            box.Loaded += (s, e) => { Updater.Changed -= ch; Updater.Changed += ch; Render(); if (Updater.State == Updater.Stage.Idle) _ = Updater.CheckAsync(false); };
            box.Unloaded += (s, e) => Updater.Changed -= ch;
            Render();
            Row(Dil.T("Yeni sürüm çıkınca haber ver"), Dil.T("Günde iki kez GitHub'a bakar, kendiliğinden kurmaz"), Tog(Dil.T("Yeni sürüm çıkınca haber ver"), S.UpdateCheck, v => S.UpdateCheck = v));
            var prev = Updater.Previous;
            if (prev != null && prev != Updater.Short(Updater.Current))
            {
                bool sure = false; ContentControl host = new ContentControl();
                void Btn() => host.Content = Flyout.SecondaryButton(sure ? Dil.T("Eminim, dön") : Dil.F("{0} sürümüne dön", prev), () => { if (sure) Updater.GoBack(); else { sure = true; Btn(); } });
                Btn();
                Row(Dil.T("Yenisinde sorun mu var?"), Dil.T("Bir önceki sürüm bilgisayarında saklı. Dönünce haber verme kapanır"), host);
            }
            Note(Dil.T("İnen dosyanın parmak izi GitHub'daki asıl dosyayla karşılaştırılır, tutmazsa kurulmaz. Yeni sürüm açılmazsa eskisi kendiliğinden geri gelir."));
        }

        // ================= Performans =================
        UIElement PerfSeg() => Seg(new[] { Dil.T("Akıcı"), Dil.T("Dengeli"), Dil.T("Tasarruf") }, new[] { "fluid", "balanced", "saver" }, S.PerfMode, v => S.PerfMode = v);

        void BuildPerf()
        {
            Row(Dil.T("Performans"), Dil.T("Hemen uygulanır"), PerfSeg());
            Note(Dil.T("Akıcı: dock ve kapsül daha çabuk tepki verir, değerler saniyede bir yenilenir. Güçlü bilgisayarlar için."));
            Note(Dil.T("Dengeli: çoğu bilgisayar için en uygunu."));
            Note(Dil.T("Tasarruf: gölgeler ve sürekli dönen animasyonlar kapanır, değerler 5 saniyede bir yenilenir. Zayıf bilgisayar ve dizüstü pili için."));
            Group(Dil.T("Winterdeck şu an ne kadar kullanıyor"));
            var use = T(Dil.T("Ölçülüyor…"), Theme.Title, Theme.TextPrimary, Theme.Bold); use.Margin = new Thickness(6, 2, 0, 4); pane.Children.Add(use);
            Note(Dil.T("Bu pencere açıkken önizleme yüzünden biraz yüksek görünür."));
            Perf.Self();
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            t.Tick += (s, e) => { var (cpu, mb) = Perf.Self(); use.Text = Dil.F("İşlemci %{0}   ·   Bellek {1} MB", cpu.ToString("0.0"), mb); };
            use.Loaded += (s, e) => t.Start(); use.Unloaded += (s, e) => t.Stop();
            Group(Dil.T("Tek tek ayarla"));
            Row(Dil.T("Animasyonlar"), Dil.T("Paneller, Başlat, dock ve kapsül hareketleri"), Tog(Dil.T("Animasyonlar"), S.Animations, v => S.Animations = v));
            Row(Dil.T("Dock ikonlarını büyüt"), Dil.T("Fare üzerindeyken"), Tog(Dil.T("Dock ikonlarını büyüt"), S.Magnify, v => S.Magnify = v));
            Row(Dil.T("Başlat'ta arka plan bulanıklığı"), null, Tog(Dil.T("Başlat'ta arka plan bulanıklığı"), S.StartBlur, v => S.StartBlur = v));
            Row(Dil.T("Masaüstü kartları"), Dil.T("Hava, müzik ve bugün"), Tog(Dil.T("Masaüstü kartları"), S.DesktopWidgets, v => S.DesktopWidgets = v));
        }

        // ================= 2. Baslat menusu =================
        List<StartApp> allApps;

        void BuildStart()
        {
            Group(Dil.T("Görünüm"));
            Row(Dil.T("Başlat nasıl açılsın"), Dil.T("Dock'tan: dock yukarı uzar. Tam ekran: eski Başlat. Aşağıdaki boyut, köşe, saat ve kenar şeridi ayarları tam ekran içindir"), Seg(new[] { Dil.T("Dock'tan"), Dil.T("Tam ekran") }, new[] { "dock", "full" }, S.StartStyle, v => S.StartStyle = v));
            Row(Dil.T("Başlat düğmesi logosu"), Dil.T("Başlat menüsündeki logo"), Seg(new[] { "Winter", Dil.T("Klasik") }, new[] { "winter", "classic" }, S.StartLogo, v => S.StartLogo = v, true));
            Slider(Dil.T("Genişlik"), Dil.T("%100 genişlik ve yükseklik: tam ekran; daha küçükse ayrı bir panel"), 50, 100, S.StartWidth, x => Dil.Pct(Math.Round(x)), x => S.StartWidth = (int)Math.Round(x));
            Slider(Dil.T("Yükseklik"), null, 60, 100, S.StartHeight, x => Dil.Pct(Math.Round(x)), x => S.StartHeight = (int)Math.Round(x));
            Slider(Dil.T("Opaklık"), Dil.T("Düşük değerde arkadaki masaüstü daha çok görünür"), 40, 100, S.StartOpacity, x => Dil.Pct(Math.Round(x)), x => S.StartOpacity = (int)Math.Round(x));
            Slider(Dil.T("Köşe yuvarlaklığı"), Dil.T("Panel modunda"), 0, 48, S.StartRadius, x => Math.Round(x) + " px", x => S.StartRadius = (int)Math.Round(x));
            Row(Dil.T("Arka plan bulanıklığı"), Dil.T("Arkadaki masaüstü buzlu cam gibi bulanıklaşır"), Tog(Dil.T("Arka plan bulanıklığı"), S.StartBlur, v => S.StartBlur = v));
            Row(Dil.T("Renk tonu"), Dil.T("Dock'ta bir tema seçiliyse Başlat onun rengini giyer. Bu ton, dock Sade'deyken geçerli"), Seg(new[] { Dil.T("Tema"), Dil.T("Vurgu", "Accent"), "Winter", Dil.T("Gece moru") }, new[] { "theme", "accent", "winter", "midnight" }, S.StartTint, v => S.StartTint = v));
            Row(Dil.T("Saat ve selamlama"), Dil.T("Üstte büyük saat, selamlama ve tarih"), Tog(Dil.T("Saat ve selamlama"), S.StartShowClock, v => S.StartShowClock = v));
            Row(Dil.T("Kenar şeridi"), Dil.T("Ana sayfa, Uygulamalar, Oyunlar, Belgeler, Resimler, Müzik, Videolar, Ayarlar, Denetim Masası, Güç"), Tog(Dil.T("Kenar şeridi"), S.StartSidebar, v => S.StartSidebar = v));

            Group(Dil.T("Uygulamalar"), Dil.T("Sabitlenenleri sürükleyerek ya da oklarla sırala. Başlat'ta da kutuları sürükleyebilirsin."));
            var pinBox = new StackPanel();
            var addBox = new StackPanel();
            Block(Dil.T("Sabitlenmiş uygulamalar"), null, pinBox);
            Block(null, null, addBox);
            var catBox = new StackPanel();
            Group(Dil.T("Kategoriler"), Dil.T("Uygulamaları kendi gruplarına ayır; Başlat'ta “Uygulamalar” sayfasının en üstünde görünür. Başlat'ta bir uygulamaya sağ tıklayıp da ekleyebilirsin."));
            Block(null, null, catBox);
            Row(Dil.T("Son kullanılan uygulamalar"), Dil.T("Başlat'ın ikinci sayfasında"), Tog(Dil.T("Son kullanılan uygulamalar"), S.StartRecentApps, v => S.StartRecentApps = v));
            Row(Dil.T("Önerilen dosyalar"), Dil.T("Son açtığın dosyalar"), Tog(Dil.T("Önerilen dosyalar"), S.StartSuggestedFiles, v => S.StartSuggestedFiles = v));
            pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Son kullanılanlar listesini temizle"), () => { S.StartRecentList.Clear(); Changed(saveNow: true); })));

            Group(Dil.T("Davranış"));
            Row(Dil.T("Açılma animasyonu"), null, Seg(new[] { Dil.T("Yakınlaş"), Dil.T("Kaydır"), Dil.T("Belir"), Dil.T("Yok") }, new[] { "zoom", "slide", "fade", "none" }, S.StartAnimation, v => { S.StartAnimation = v; Dispatcher.BeginInvoke(new Action(preview.Play), DispatcherPriority.Loaded); }));
            Row(Dil.T("Açılma konumu"), Dil.T("Panel modunda (genişlik ya da yükseklik %100'den az)"), Seg(new[] { Dil.T("Ortada"), Dil.T("Sol altta"), Dil.T("Altta") }, new[] { "center", "left", "bottom" }, S.StartPosition, v => S.StartPosition = v));
            Row(Dil.T("Windows tuşu Winter Başlat'ı açsın"), Dil.T("Kapalıyken Windows tuşu Windows'un kendi Başlat menüsünü açar"), Tog(Dil.T("Windows tuşu"), WinKeyHook.Enabled, v => DockWindow.SetWinKeyGlobal(v)));
            Group(Dil.T("Arama"));
            Row(Dil.T("Yazınca aramaya başla"), Dil.T("Başlat açıkken klavyede yazmaya başlamak aramayı açar"), Tog(Dil.T("Yazınca aramaya başla"), S.SearchTypeToStart, v => S.SearchTypeToStart = v));
            Row(Dil.T("Ayarlarda ara"), Dil.T("Wi-Fi, Ekran, Windows Update…"), Tog(Dil.T("Ayarlarda ara"), S.SearchSettings, v => S.SearchSettings = v));
            Row(Dil.T("Dosyalarda ara"), Dil.T("Dosya Gezgini araması"), Tog(Dil.T("Dosyalarda ara"), S.SearchFiles, v => S.SearchFiles = v));
            Row(Dil.T("Web'de ara"), Dil.T("Varsayılan tarayıcıda açılır"), Tog(Dil.T("Web'de ara"), S.SearchWeb, v => S.SearchWeb = v));
            Group(Dil.T("Güç menüsü"), Dil.T("Başlat'ın alt kısmında ve kenar şeridindeki Güç düğmesinde hangi seçenekler olsun"));
            var powerWrap = new WrapPanel();
            foreach (var (key, name) in new[] { ("lock", Dil.T("Kilitle")), ("sleep", Dil.T("Uyku")), ("hibernate", Dil.T("Hazırda beklet")), ("signout", Dil.T("Oturumu kapat")), ("restart", Dil.T("Yeniden başlat")), ("shutdown", Dil.T("Kapat", "Shut down")) })
            {
                var k = key;
                var chip = Chip(name, S.PowerButtons.Contains(k), on => { S.PowerButtons.Remove(k); if (on) S.PowerButtons.Add(k); Changed(); });
                powerWrap.Children.Add(chip);
            }
            Block(null, null, powerWrap);
            Row(Dil.T("Kapatmadan önce sor"), Dil.T("Yeniden başlat, kapat ve oturumu kapat için onay"), Tog(Dil.T("Kapatmadan önce sor"), S.PowerConfirm, v => S.PowerConfirm = v));
            pane.Children.Add(Buttons(
                Flyout.SecondaryButton(Dil.T("Başlat görünümünü varsayılana döndür"), () =>
                {
                    S.StartWidth = 100; S.StartHeight = 100; S.StartOpacity = 78; S.StartRadius = 32; S.StartBlur = true; S.StartTint = "theme";
                    S.StartAnimation = "zoom"; S.StartPosition = "center"; S.StartSidebar = true; S.StartShowClock = true;
                    Changed(saveNow: true); Select("baslat");
                }),
                Flyout.SecondaryButton(Dil.T("Windows Başlat ayarları"), () => WindowsStart.OpenSettings())));

            _ = FillApps(pinBox, addBox, catBox);
        }

        /// <summary>Acma / kapama cipi (guc menusu secimleri).</summary>
        static Border Chip(string text, bool on, Action<bool> changed)
        {
            var t = new TextBlock { Text = text, FontFamily = Theme.Ui, FontSize = Theme.Body, Margin = new Thickness(14, 6, 14, 7) };
            Border b = null;
            void Paint()
            {
                b.Background = on ? Theme.Brush(Theme.Accent) : (Brush)Theme.Ink(Theme.SurfaceIdle);
                b.Tag = on ? (byte)0 : Theme.SurfaceIdle;
                t.Foreground = on ? Theme.Brush(Theme.OnAccent) : Theme.Fg(Theme.TextSecondary);
                t.FontWeight = on ? Theme.Heavy : Theme.Bold;
            }
            b = Flyout.Clickable(t, () => { on = !on; Paint(); changed(on); }, 16);
            b.Margin = new Thickness(0, 0, 8, 8);
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            Paint();
            return b;
        }

        async Task FillApps(StackPanel pinBox, StackPanel addBox, StackPanel catBox)
        {
            pinBox.Children.Add(T(Dil.T("Uygulamalar yükleniyor…"), Theme.Body, Theme.TextTertiary));
            if (allApps == null) allApps = await StartMenu.EnumerateAppsAsync();
            if (current != "baslat") return;
            var pins = StartMenu.LoadPins();
            void SavePins()
            {
                try
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(StartMenu.PinFile));
                    System.IO.File.WriteAllLines(StartMenu.PinFile, pins);
                }
                catch (Exception ex) { Program.Log(ex); }
            }
            void Pins()
            {
                pinBox.Children.Clear();
                var list = pins.Select(id => allApps.FirstOrDefault(a => a.Id == id)).Where(a => a != null).ToList();
                if (list.Count == 0) pinBox.Children.Add(T(Dil.T("Henüz sabitlenmiş uygulama yok. Başlat ilk açılışta varsayılanları sabitler."), Theme.Body, Theme.TextTertiary));
                for (int i = 0; i < list.Count; i++)
                {
                    var a = list[i];
                    int idx = i;
                    var g = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var grip = Flyout.Icon("", 12, Theme.TextTertiary); grip.Margin = new Thickness(6, 0, 8, 0); grip.Cursor = Cursors.SizeAll;
                    g.Children.Add(grip);
                    var name = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    name.Children.Add(AppIcon(a, 22));
                    var nt = T(a.Name, Theme.Body, Theme.TextPrimary, Theme.Bold); nt.Margin = new Thickness(10, 0, 0, 0);
                    name.Children.Add(nt);
                    Grid.SetColumn(name, 1); g.Children.Add(name);
                    var tools = new StackPanel { Orientation = Orientation.Horizontal };
                    tools.Children.Add(Flyout.IconButton("", Dil.T("Yukarı taşı"), () => { if (idx == 0) return; pins.Remove(a.Id); pins.Insert(Math.Max(0, pins.IndexOf(list[idx - 1].Id)), a.Id); SavePins(); Pins(); }, 30, 11));
                    tools.Children.Add(Flyout.IconButton("", Dil.T("Aşağı taşı"), () => { if (idx == list.Count - 1) return; pins.Remove(a.Id); pins.Insert(pins.IndexOf(list[idx + 1].Id) + 1, a.Id); SavePins(); Pins(); }, 30, 11));
                    tools.Children.Add(Flyout.IconButton("", Dil.T("Başlat'tan kaldır"), () => { pins.Remove(a.Id); SavePins(); Pins(); }, 30, 11));
                    Grid.SetColumn(tools, 2); g.Children.Add(tools);
                    var row = new Border { Child = g, CornerRadius = new CornerRadius(Theme.RadiusMd), Background = Brushes.Transparent, Padding = new Thickness(0, 2, 0, 2), AllowDrop = true };
                    // surukle-birak ile sirala
                    Point down = default; bool pressed = false;
                    row.PreviewMouseLeftButtonDown += (s, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, tools)) return; down = e.GetPosition(this); pressed = true; };
                    row.PreviewMouseLeftButtonUp += (s, e) => pressed = false;
                    row.PreviewMouseMove += (s, e) =>
                    {
                        if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                        var v = e.GetPosition(this) - down;
                        if (Math.Abs(v.Y) < 6 && Math.Abs(v.X) < 6) return;
                        pressed = false;
                        row.Opacity = 0.5;
                        try { DragDrop.DoDragDrop(row, new DataObject("fd-pin", a.Id), DragDropEffects.Move); } catch (Exception ex) { Program.Log(ex); }
                        row.Opacity = 1;
                    };
                    row.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent("fd-pin") ? DragDropEffects.Move : DragDropEffects.None; row.Background = Theme.Ink(Theme.SurfaceHover); e.Handled = true; };
                    row.DragLeave += (s, e) => row.Background = Brushes.Transparent;
                    row.Drop += (s, e) =>
                    {
                        if (!(e.Data.GetData("fd-pin") is string from) || from == a.Id) return;
                        pins.Remove(from);
                        pins.Insert(Math.Clamp(pins.IndexOf(a.Id), 0, pins.Count), from);
                        SavePins(); Pins();
                    };
                    pinBox.Children.Add(row);
                }
            }
            Pins();

            // uygulama ekle (arama)
            addBox.Children.Clear();
            addBox.Children.Add(T(Dil.T("Sabitlemek için uygulama ara"), Theme.Body, Theme.TextPrimary, Theme.Bold));
            var results = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            var q = SearchBox(Dil.T("Uygulama adı…"), text =>
            {
                results.Children.Clear();
                if (text.Trim().Length == 0) return;
                foreach (var a in allApps.Where(x => x.Name.IndexOf(text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).Take(6))
                {
                    var app = a;
                    var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6) };
                    sp.Children.Add(AppIcon(app, 20));
                    var nt = T(app.Name, Theme.Body, Theme.TextPrimary); nt.Margin = new Thickness(10, 0, 0, 0); sp.Children.Add(nt);
                    var on = pins.Contains(app.Id);
                    var st = T(on ? Dil.T("  · sabitli") : Dil.T("  · sabitle"), Theme.Caption, Theme.TextTertiary); sp.Children.Add(st);
                    results.Children.Add(Flyout.Clickable(sp, () => { if (!pins.Contains(app.Id)) { pins.Add(app.Id); SavePins(); Pins(); st.Text = Dil.T("  · sabitli"); } }, Theme.RadiusMd));
                }
            });
            q.Margin = new Thickness(0, 8, 0, 0);
            addBox.Children.Add(q);
            addBox.Children.Add(results);

            // kategoriler
            void Cats()
            {
                catBox.Children.Clear();
                foreach (var kv in S.StartCategories.OrderBy(k => k.Key))
                {
                    var name = kv.Key;
                    var head = new Grid { Margin = new Thickness(0, 4, 0, 2) };
                    var hl = new StackPanel { Orientation = Orientation.Horizontal };
                    var fi = Flyout.Icon("", 14); fi.Foreground = Theme.Brush(Theme.Accent); hl.Children.Add(fi);
                    var ht = T(Dil.F("{0}  ·  {1} uygulama", name, kv.Value.Count), Theme.Body, Theme.TextPrimary, Theme.Heavy); ht.Margin = new Thickness(8, 0, 0, 0); hl.Children.Add(ht);
                    head.Children.Add(hl);
                    var del = Flyout.IconButton("", Dil.T("Kategoriyi sil"), () => { S.StartCategories.Remove(name); Changed(saveNow: true); Cats(); }, 30, 11);
                    del.HorizontalAlignment = HorizontalAlignment.Right; head.Children.Add(del);
                    catBox.Children.Add(head);
                    var chips = new WrapPanel { Margin = new Thickness(22, 2, 0, 6) };
                    foreach (var id in kv.Value.ToList())
                    {
                        var a = allApps.FirstOrDefault(x => x.Id == id);
                        if (a == null) continue;
                        var c = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 4, 8, 4) };
                        c.Children.Add(T(a.Name, Theme.Caption + 0.5, Theme.TextSecondary, Theme.Bold));
                        var x = Flyout.Icon("", 9, Theme.TextTertiary); x.Margin = new Thickness(8, 0, 0, 0); c.Children.Add(x);
                        var cid = id;
                        var chip = Flyout.Clickable(c, () => { S.StartCategories[name].Remove(cid); Changed(saveNow: true); Cats(); }, 12, Theme.SurfaceIdle);
                        chip.ToolTip = Dil.T("Kategoriden çıkar"); chip.Margin = new Thickness(0, 0, 6, 6);
                        chips.Children.Add(chip);
                    }
                    var add = SearchBox(Dil.F("“{0}” kategorisine uygulama ekle…", name), null);
                    var addRes = new StackPanel();
                    ((TextBox)((Grid)((Border)add).Child).Children[0]).TextChanged += (s, e) =>
                    {
                        var text = ((TextBox)s).Text.Trim();
                        addRes.Children.Clear();
                        if (text.Length == 0) return;
                        foreach (var a in allApps.Where(z => z.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0 && !S.StartCategories[name].Contains(z.Id)).Take(5))
                        {
                            var app = a;
                            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 5, 8, 5) };
                            sp.Children.Add(AppIcon(app, 18));
                            var nt = T(app.Name, Theme.Body, Theme.TextPrimary); nt.Margin = new Thickness(10, 0, 0, 0); sp.Children.Add(nt);
                            addRes.Children.Add(Flyout.Clickable(sp, () => { S.StartCategories[name].Add(app.Id); Changed(saveNow: true); Cats(); }, Theme.RadiusMd));
                        }
                    };
                    add.Margin = new Thickness(22, 0, 0, 4);
                    catBox.Children.Add(chips);
                    catBox.Children.Add(add);
                    catBox.Children.Add(addRes);
                    catBox.Children.Add(Flyout.Divider(8, 6));
                }
                // yeni kategori
                var mk = new Grid();
                mk.ColumnDefinitions.Add(new ColumnDefinition());
                mk.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var box = SearchBox(Dil.T("Yeni kategori adı (örn. Tasarım, Okul)…"), null);
                mk.Children.Add(box);
                var tb = (TextBox)((Grid)((Border)box).Child).Children[0];
                void Create()
                {
                    var n = tb.Text.Trim();
                    if (n.Length == 0 || S.StartCategories.ContainsKey(n)) return;
                    S.StartCategories[n] = new List<string>();
                    Changed(saveNow: true); Cats();
                }
                tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Create(); };
                var cb = Flyout.PrimaryButton(Dil.T("Oluştur"), Create); cb.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(cb, 1); mk.Children.Add(cb);
                catBox.Children.Add(mk);
            }
            Cats();
        }

        static bool IsInside(DependencyObject d, DependencyObject parent)
        {
            for (var x = d; x != null; x = x is Visual || x is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x)) if (x == parent) return true;
            return false;
        }

        static UIElement AppIcon(StartApp a, double size)
        {
            var img = new Image { Width = size, Height = size };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            var c = ShellIcons.Cached(a.IconPath);
            if (c != null) img.Source = c;
            else ShellIcons.GetAsync(a.IconPath).ContinueWith(t => img.Dispatcher.BeginInvoke(new Action(() => img.Source = t.Result)));
            return img;
        }

        /// <summary>Ipucu yazili metin kutusu. Donen Border > Grid > [TextBox, ipucu].</summary>
        static Border SearchBox(string hint, Action<string> changed)
        {
            var tb = new TextBox
            {
                FontSize = Theme.Body, FontFamily = Theme.Ui, Foreground = Theme.Fg(), CaretBrush = Theme.Fg(), Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(2, 7, 2, 7), SelectionBrush = Theme.Brush(Theme.Accent)
            };
            System.Windows.Automation.AutomationProperties.SetName(tb, hint);
            var h = T(hint, Theme.Body, Theme.TextTertiary); h.IsHitTestVisible = false; h.Margin = new Thickness(4, 0, 0, 0);
            tb.TextChanged += (s, e) => { h.Visibility = tb.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; changed?.Invoke(tb.Text); };
            var g = new Grid(); g.Children.Add(tb); g.Children.Add(h);
            var b = new Border
            {
                CornerRadius = new CornerRadius(Theme.RadiusSm), Background = Theme.Brush(Theme.Field), BorderBrush = Theme.Ink(Theme.StrokeDefault),
                BorderThickness = new Thickness(1), Padding = new Thickness(8, 0, 8, 0), Child = g
            };
            tb.GotKeyboardFocus += (s, e) => b.BorderBrush = Theme.Brush(Theme.Accent);
            tb.LostKeyboardFocus += (s, e) => b.BorderBrush = Theme.Ink(Theme.StrokeDefault);
            return b;
        }

        // ================= 3. Duvar kagitlari =================
        string wpMonitor;        // null: tum ekranlar
        string wpSelected;
        readonly TextBlock wpStatus = T("", Theme.Caption, Theme.TextTertiary);

        void BuildWallpapers()
        {
            var mons = Wallpapers.Monitors();
            if (wpMonitor != null && !mons.Any(m => m.Id == wpMonitor)) wpMonitor = null;
            wpSelected ??= Wallpapers.Selected(wpMonitor ?? LivePreview.PrimaryMonitor);
            if (mons.Count > 1)
            {
                var labels = new[] { Dil.T("Tüm ekranlar") }.Concat(mons.Select(m => Dil.F("Ekran {0}", m.Index + 1))).ToArray();
                var keys = new string[] { null }.Concat(mons.Select(m => m.Id)).ToArray();
                Block(Dil.T("Ekran"), Dil.F("Her monitöre ayrı duvar kâğıdı seçebilirsin. {0}", string.Join(" · ", mons.Select(m => m.Label))),
                    Flyout.Segmented(labels, Math.Max(0, Array.IndexOf(keys, wpMonitor)), i => { wpMonitor = keys[i]; wpSelected = Wallpapers.Selected(wpMonitor ?? LivePreview.PrimaryMonitor); Select("duvar"); }));
            }
            LiveWalls();
            Group(Dil.T("Duvar kâğıtları"));
            var gallery = new WrapPanel();
            string usedHere = Wallpapers.Selected(wpMonitor ?? LivePreview.PrimaryMonitor);
            foreach (var id in Wallpapers.All())
            {
                var wid = id;
                bool sel = id == wpSelected;
                var g = new Grid { Width = 150, Height = 84 };
                var th = new Image { Source = Wallpapers.Thumbnail(id), Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(th, BitmapScalingMode.HighQuality);
                g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = new ImageBrush(th.Source) { Stretch = Stretch.UniformToFill }, Effect = Theme.ClayShadow(12, 4) });
                if (id == usedHere)
                    g.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(9), Background = Theme.Brush(Theme.Accent), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(6),
                        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                        Child = new TextBlock { Text = Dil.T("Kullanımda"), FontFamily = Theme.Ui, FontSize = 11, FontWeight = Theme.Heavy, Foreground = Theme.Brush(Theme.OnAccent) }
                    });
                if (Wallpapers.IsCustom(id))
                {
                    var rm = Flyout.Clickable(new Border { Width = 26, Height = 26, Child = new TextBlock { Text = "", FontFamily = Theme.Icons, FontSize = 10, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } },
                        () => { Wallpapers.RemoveCustom(wid); if (wpSelected == wid) wpSelected = null; Select("duvar"); }, 13);
                    rm.Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)); rm.Tag = (byte)0;
                    rm.HorizontalAlignment = HorizontalAlignment.Right; rm.VerticalAlignment = VerticalAlignment.Top; rm.Margin = new Thickness(5);
                    rm.ToolTip = Dil.T("Görseli kaldır");
                    g.Children.Add(rm);
                }
                var ring = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(17), BorderThickness = new Thickness(2.5), BorderBrush = sel ? Theme.Brush(Theme.Accent) : Brushes.Transparent, Child = g };
                var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 12) };
                sp.Children.Add(ring);
                var nt = T(Wallpapers.NameOf(id), Theme.Caption + 0.5, sel ? Theme.TextPrimary : Theme.TextSecondary, sel ? Theme.Heavy : Theme.Bold);
                nt.Margin = new Thickness(4, 6, 0, 0); nt.MaxWidth = 150;
                sp.Children.Add(nt);
                var b = Flyout.Clickable(sp, () => { wpSelected = wid; preview.Wallpaper = wid; preview.Rebuild(); Select2Gallery(); }, 16);
                b.ToolTip = Wallpapers.Builtin.Where(x => x.id == id).Select(x => x.desc).FirstOrDefault() ?? Dil.T("Kendi görselin");
                System.Windows.Automation.AutomationProperties.SetName(b, Wallpapers.NameOf(id) + (sel ? Dil.T(", seçili") : ""));
                gallery.Children.Add(b);
            }
            // gorsel ekle kutusu
            var add = new StackPanel { Width = 150, Height = 84 };
            var addB = Flyout.Clickable(new Border
            {
                Width = 156, Height = 90, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), BorderBrush = Theme.Ink(Theme.StrokeDefault),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { Flyout.Icon("", 18, Theme.TextSecondary), new TextBlock { Text = Dil.T("Görsel ekle"), FontFamily = Theme.Ui, FontSize = Theme.Caption, FontWeight = Theme.Bold, Foreground = Theme.Fg(Theme.TextSecondary), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) } }
                }
            }, AddImage, 16);
            addB.ToolTip = Dil.T("Kişisel fotoğraf ya da görsel ekle (JPG, PNG, BMP)");
            gallery.Children.Add(addB);
            Block(null, Dil.T("Tıkla: sağdaki önizlemede gör · ✕: kendi görselini kaldır"), gallery);
            galleryHost = (Border)pane.Children[pane.Children.Count - 1];

            Row(Dil.T("Yerleşim"), Dil.T("Görsel ekrana nasıl yerleşsin"), Seg(new[] { Dil.T("Doldur"), Dil.T("Sığdır"), Dil.T("Ortala") }, new[] { "fill", "fit", "center" }, S.WallpaperFit, v => { Wallpapers.SetFit(v); }));
            var apply = Flyout.PrimaryButton(Dil.T("Duvar kâğıdını uygula"), () => _ = ApplyWallpaper());
            var full = Flyout.SecondaryButton(Dil.T("Tam ekran önizle"), () => { if (wpSelected != null) FullPreview(wpSelected); });
            var addBtn = Flyout.SecondaryButton(Dil.T("Görsel ekle…"), AddImage);
            pane.Children.Add(Buttons(apply, full, addBtn));
            wpStatus.TextWrapping = TextWrapping.Wrap; wpStatus.Margin = new Thickness(6, 0, 0, 6);
            pane.Children.Add(wpStatus);
            ShowWpStatus();
            if (Wallpapers.HasBackup)
            {
                Group(Dil.T("Windows duvar kâğıdı"));
                Row(Dil.T("Eski duvar kâğıdına dön"), Dil.T("Winter'dan önce kullandığın Windows duvar kâğıtları geri gelir"), Flyout.SecondaryButton(Dil.T("Geri al"), () =>
                {
                    S.LiveWall = ""; bool ok = Wallpapers.Restore();
                    wpStatus.Text = ok ? Dil.T("Windows duvar kâğıdı geri yüklendi.") : Dil.T("Geri yüklenemedi (ayrıntı error.log'da).");
                    preview.Wallpaper = null; Select("duvar");
                }));
            }
            if (wpSelected != null) preview.Wallpaper = wpSelected;
            previewExtra.Children.Add(Flyout.SecondaryButton(Dil.T("Tam ekran önizle"), () => FullPreview(wpSelected ?? "winter-night")));
        }

        /// <summary>Hareketli duvar kagitlari: hazir ikililer ve kendi resminin ustune hareket.</summary>
        void LiveWalls()
        {
            Group(Dil.T("Hareketli duvar kâğıtları"), Dil.T("Tıkla, masaüstün canlansın. Pencere ekranı kaplayınca, oyunda ve kilit ekranında kendiliğinden durur"));
            if (Perf.Saver) Note(Dil.T("Performans “Tasarruf”ta olduğu için şu an hareket etmez."));
            var wp = new WrapPanel(); string here = Wallpapers.Selected(LivePreview.PrimaryMonitor);
            if (Extras.On)
            {
                // kendi videosu: ilk kutu
                bool have = System.IO.File.Exists(S.LiveVideo ?? ""), on = have && LiveWall.Now == "video"; var ic = Flyout.Icon("\uE714", 26, Theme.TextSecondary);
                var g = new Grid { Width = 170, Height = 96, Children = { new Border { CornerRadius = new CornerRadius(11), Background = Theme.Ink(Theme.SurfaceHover) }, ic } };
                var card = new StackPanel { Margin = new Thickness(7) }; card.Children.Add(g); var nm = T(have ? System.IO.Path.GetFileNameWithoutExtension(S.LiveVideo) : Dil.T("Kendi videon"), Theme.Body, Theme.TextPrimary, Theme.Bold); nm.MaxWidth = 164; nm.Margin = new Thickness(4, 7, 0, 0); card.Children.Add(nm);
                var b = Flyout.Clickable(card, () => { if (have && !on) { S.LiveWall = "video"; Changed(false, true); Redraw(); } else PickVideo(); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 7, 4); b.ToolTip = have ? S.LiveVideo : Dil.T("Bilgisayarından bir video seç");
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Kendi videon{0}", on ? Dil.T(", seçili") : "")); wp.Children.Add(b);
            }
            foreach (var x in LiveWall.Sets)
            {
                var z = x; bool on = LiveWall.Now == z.effect && here == z.wall;
                var g = new Grid { Width = 170, Height = 96, ClipToBounds = true, Clip = new RectangleGeometry(new Rect(0, 0, 170, 96), 11, 11) };
                g.Children.Add(new Image { Source = Wallpapers.Thumbnail(z.wall), Stretch = Stretch.UniformToFill }); g.Children.Add(new LiveScene(z.effect, 45, 21));
                var card = new StackPanel { Margin = new Thickness(7) }; card.Children.Add(g);
                var nm = T(z.name, Theme.Body, Theme.TextPrimary, Theme.Bold); nm.Margin = new Thickness(4, 7, 0, 0); card.Children.Add(nm);
                var b = Flyout.Clickable(card, () => _ = UseLive(z.wall, z.effect), Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 7, 4);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Hareketli: {0}{1}", z.name, on ? Dil.T(", seçili") : "")); wp.Children.Add(b);
            }
            pane.Children.Add(wp);
            var chips = new WrapPanel();
            foreach (var (key, name) in LiveWall.Effects)
            {
                var k = key; bool on = LiveWall.Now == k; var t = T(name, Theme.Body, Theme.TextPrimary, on ? Theme.Bold : Theme.Regular); t.Margin = new Thickness(12, 7, 12, 7);
                var b = Flyout.Clickable(t, () => { S.LiveWall = k; Changed(false, true); Redraw(); }, Theme.RadiusMd, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 0, 7, 7);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Hareket: {0}{1}", name, on ? Dil.T(", seçili") : "")); chips.Children.Add(b);
            }
            if (LiveWall.Now == "video")
            {
                if (LiveWall.BadVideo == S.LiveVideo) Note(Dil.T("Bu video açılamadı, biçimini Windows tanımıyor. MP4 (H.264) olanları dene."));
                Row(Dil.T("Videon"), Dil.T("Sessiz oynar, bitince başa döner. Dosyayı silme ya da taşıma"), Flyout.SecondaryButton(Dil.T("Başka video seç…"), PickVideo));
            }
            Block(Dil.T("Hareket"), Dil.T("Şu anki duvar kâğıdının üstüne gelir. Kendi fotoğrafına da olur"), chips);
            if (LiveWall.State == "olmadi") Note(Dil.T("Bu bilgisayarda masaüstünün arkasına yerleşemedi. Resmin yine duvar kâğıdı olarak kalır."));
            if (LiveWall.Now.Length == 0) return;
            if (LiveWall.Now != "video") Slider(Dil.T("Yoğunluk"), null, 40, 160, S.LiveAmount, x => Dil.Pct(Math.Round(x)), x => S.LiveAmount = (int)Math.Round(x));
            if (Battery.HasBattery) Row(Dil.T("Pilde dursun"), Dil.T("Şarja takınca yeniden başlar"), Tog(Dil.T("Pilde dursun"), S.LiveBattery, v => S.LiveBattery = v));
        }

        void PickVideo()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = Dil.T("Duvar kâğıdı olacak videoyu seç"), Filter = LiveWall.VideoFilter, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
            if (d.ShowDialog(this) != true) return;
            S.LiveVideo = d.FileName; S.LiveWall = "video"; Changed(false, true); Redraw();
        }

        async Task UseLive(string wall, string effect)
        {
            wpStatus.Text = Dil.T("Hazırlanıyor…");
            var err = await Wallpapers.ApplyAsync(wall, null, "fill");
            if (err != null) { wpStatus.Text = err; Redraw(); return; }
            S.LiveWall = effect; wpSelected = wall; preview.Wallpaper = wall; Changed(false, true); Redraw();
        }

        Border galleryHost;
        /// <summary>Galeride secimi degistir (tum sayfayi yeniden kurmadan).</summary>
        void Select2Gallery()
        {
            var off = paneScroll.VerticalOffset;
            var keep = preview.Wallpaper;
            Select("duvar");
            preview.Wallpaper = keep; preview.Rebuild();
            paneScroll.ScrollToVerticalOffset(off);
        }

        void ShowWpStatus()
        {
            var on = Wallpapers.Selected(wpMonitor ?? LivePreview.PrimaryMonitor);
            wpStatus.Text = (wpMonitor == null ? Dil.T("Tüm ekranlar") : Dil.T("Bu ekran")) + ": " + (on != null ? Wallpapers.NameOf(on) : Dil.T("Windows'un kendi duvar kâğıdı"))
                + (wpSelected != null && wpSelected != on ? Dil.F(" · seçili: {0} (uygulanmadı)", Wallpapers.NameOf(wpSelected)) : "");
        }

        async Task ApplyWallpaper()
        {
            if (wpSelected == null) { wpStatus.Text = Dil.T("Önce galeriden bir duvar kâğıdı seç."); return; }
            wpStatus.Text = Dil.T("Uygulanıyor… (her ekranın kendi çözünürlüğünde çiziliyor)");
            var err = await Wallpapers.ApplyAsync(wpSelected, wpMonitor, S.WallpaperFit);
            if (err != null) { wpStatus.Text = err; return; }
            var keep = wpSelected;
            Select2Gallery();
            wpStatus.Text = Dil.F("✓ {0} Windows masaüstüne uygulandı{1}", Wallpapers.NameOf(keep), wpMonitor == null ? Dil.T(" (tüm ekranlar).") : ".");
        }

        void AddImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Dil.T("Duvar kâğıdı için görsel seç"),
                Filter = Dil.T("Görseller|*.jpg;*.jpeg;*.png;*.bmp;*.jfif;*.webp|Tüm dosyalar|*.*"),
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var id = Wallpapers.AddCustom(dlg.FileName);
                wpSelected = id;
                Select("duvar");
                preview.Wallpaper = id; preview.Rebuild();
                wpStatus.Text = Dil.F("Eklendi: {0} · uygulamak için “Duvar kâğıdını uygula”.", Wallpapers.NameOf(id));
            }
            catch (Exception ex) { Program.Log(ex); wpStatus.Text = Dil.F("Görsel eklenemedi: {0}", ex.Message); }
        }

        /// <summary>Tam ekran onizleme: secili ekranda, Esc ya da tikla: kapat.</summary>
        void FullPreview(string id)
        {
            var mons = Wallpapers.Monitors();
            var m = mons.FirstOrDefault(x => x.Id == wpMonitor) ?? mons[0];
            var src = Wallpapers.IsCustom(id) ? Wallpapers.LoadImage(Wallpapers.CustomPath(id), 0) : Wallpapers.Render(id, Math.Max(640, m.Width), Math.Max(360, m.Height));
            var fit = S.WallpaperFit;
            var w = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = true, ShowInTaskbar = false, Background = Brushes.Black,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            var g = new Grid();
            g.Children.Add(new Image { Source = src, Stretch = fit == "fit" ? Stretch.Uniform : fit == "center" ? Stretch.None : Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 10, 10, 10) };
            var nt = new TextBlock { Text = Dil.F("{0}  ·  tam ekran önizleme", Wallpapers.NameOf(id)), FontFamily = Theme.Ui, FontSize = 15, FontWeight = Theme.Heavy, Foreground = Theme.Fg(), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            bar.Children.Add(nt);
            var ap = Flyout.PrimaryButton(Dil.T("Uygula"), () => { w.Close(); wpSelected = id; _ = ApplyWallpaper(); });
            var cl = Flyout.SecondaryButton(Dil.T("Kapat (Esc)"), w.Close); cl.Margin = new Thickness(8, 0, 0, 0);
            bar.Children.Add(ap); bar.Children.Add(cl);
            g.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(24), Background = Theme.Brush(Theme.Raised), Child = bar, Effect = Theme.ClayShadow(30, 8),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 48)
            });
            w.Content = g;
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); };
            g.MouseLeftButtonUp += (s, e) => { if (e.OriginalSource is Image) w.Close(); };
            w.SourceInitialized += (s, e) =>
            {
                var h = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                SetWindowPos(h, IntPtr.Zero, m.Rect.left, m.Rect.top, m.Width, m.Height, 0x0040);
            };
            w.Show();
            w.Activate();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        // ================= 4. Renk ve temalar =================
        static readonly (string name, string theme, string palette, string accent, string tint, string wallpaper, string desc)[] Presets =
        {
            (Dil.T("Grafit"), "dark", "graphite", "auto", "theme", "pure-minimal", Dil.T("Varsayılan: sade, mat koyu")),
            ("Winter Night", "dark", "mint", "teal", "winter", "winter-night", Dil.T("Koyu lacivert, buz mavisi vurgu")),
            ("Arctic Blue", "light", "mint", "teal", "winter", "arctic-blue", Dil.T("Açık ve ferah, buz mavisi")),
            ("Midnight Purple", "dark", "lavender", "violet", "midnight", "midnight-purple", Dil.T("Siyah ve mor")),
            ("Cyber Winter", "dark", "lavender", "rose", "accent", "cyber-winter", Dil.T("Neon pembe vurgu")),
            ("Pure Minimal", "dark", "sand", "auto", "theme", "pure-minimal", Dil.T("Sade ve sıcak koyu")),
        };
        bool presetWallpaper = true;
        static readonly (string name, string look, string top, string palette, string accent)[] Sets =
        {
            ("Sakura", "sakura", "sakura", "blossom", "rose"), (Dil.T("Bulut"), "cloud", "cloud", "sky", "ice"), (Dil.T("Şeker"), "candy", "candy", "blossom", "violet"),
            (Dil.T("Çilek"), "berry", "berry", "blossom", "rose"), (Dil.T("Papatya"), "meadow", "meadow", "meadow", "green"), (Dil.T("Yıldızlı Gece"), "night", "night", "lavender", "violet"),
            (Dil.T("Okyanus"), "ocean", "ocean", "sky", "teal"), (Dil.T("Sonbahar"), "autumn", "autumn", "sand", "coral"), (Dil.T("Sade"), "plain", "classic", "graphite", "auto"),
        };

        void BuildColors()
        {
            Group(Dil.T("Tatlı takımlar"), Dil.T("Tek tıkla alt dock, üst kapsül ve renkler aynı temaya geçer. Açık / koyu seçimin değişmez"));
            var sets = new WrapPanel(); bool darkNow = Theme.PreviewColors(S.Theme, S.Palette, S.Accent).dark;
            foreach (var x in Sets)
            {
                var z = x; bool on = DockLook.Now == z.look && CapsuleStyle.Now == z.top && S.Palette == z.palette && S.Accent == z.accent;
                var card = new StackPanel { Width = 170, Margin = new Thickness(7) }; card.Children.Add(LookSample(z.look, darkNow, z.top));
                var nm = T(z.name, Theme.Body, Theme.TextPrimary, Theme.Bold); nm.Margin = new Thickness(4, 7, 0, 0); card.Children.Add(nm);
                var cb = Flyout.Clickable(card, () => { S.DockLook = z.look; S.TopStyle = z.top; S.Palette = z.palette; S.Accent = z.accent; Changed(true, true); Redraw(); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                cb.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); cb.Margin = new Thickness(0, 3, 7, 4);
                System.Windows.Automation.AutomationProperties.SetName(cb, Dil.F("Takım: {0}{1}", z.name, on ? Dil.T(", seçili") : "")); sets.Children.Add(cb);
            }
            pane.Children.Add(sets);
            Group(Dil.T("Hazır Winter temaları"), Dil.T("Tema, palet, vurgu, Başlat tonu ve duvar kâğıdı birlikte"));
            var wrap = new WrapPanel();
            foreach (var p in Presets)
            {
                var pr = p;
                var pc = Theme.PreviewColors(p.theme, p.palette, p.accent);
                bool on = S.Theme == p.theme && S.Palette == p.palette && S.Accent == p.accent && S.StartTint == p.tint;
                var g = new Grid { Width = 168, Height = 104 };
                g.Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = new ImageBrush(Wallpapers.Thumbnail(p.wallpaper)) { Stretch = Stretch.UniformToFill } });
                var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Bottom };
                foreach (var c in new[] { pc.bg, pc.card, pc.accent, pc.pastels[1], pc.pastels[5] })
                    chip.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(c), BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 4, 0) });
                g.Children.Add(chip);
                var ring = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(19), BorderThickness = new Thickness(2.5), BorderBrush = on ? Theme.Brush(Theme.Accent) : Brushes.Transparent, Child = g };
                var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 12) };
                sp.Children.Add(ring);
                var nt = T(p.name, Theme.Body, Theme.TextPrimary, Theme.Heavy); nt.Margin = new Thickness(4, 6, 0, 0); sp.Children.Add(nt);
                var dt = T(p.desc, Theme.Caption, Theme.TextTertiary); dt.Margin = new Thickness(4, 0, 0, 0); sp.Children.Add(dt);
                var b = Flyout.Clickable(sp, () => _ = ApplyPreset(pr), 18);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("{0} teması", p.name));
                wrap.Children.Add(b);
            }
            Block(null, null, wrap);
            Row(Dil.T("Duvar kâğıdını da uygula"), Dil.T("Hazır temayı seçince Windows duvar kâğıdı da değişir"), Tog(Dil.T("Duvar kâğıdını da uygula"), presetWallpaper, v => presetWallpaper = v));

            Group(Dil.T("Dil / Language"));
            Row(Dil.T("Dil / Language"), Dil.T("Değiştirince Winterdeck yeniden başlar"), Seg(new[] { Dil.T("Windows gibi"), "Türkçe", "English" }, new[] { "auto", "tr", "en" }, S.Language, v => S.Language = v, true));
            Group(Dil.T("Tema"));
            Row(Dil.T("Açık / koyu"), null, Seg(new[] { Dil.T("Sistem"), Dil.T("Koyu"), Dil.T("Açık") }, new[] { "system", "dark", "light" }, S.Theme, v => S.Theme = v, true));
            Block(Dil.T("Renk paleti"), Dil.T("Zemin, kartlar ve uygulama kutularının tonları"),
                PaletteChips());
            Block(Dil.T("Vurgu rengi"), Dil.T("Başlat düğmesi, seçili öğeler, kaydırıcılar"), AccentSwatches());
            Note(Dil.T("Tema değişiklikleri önizlemede hemen görünür; uygulamanın kendisi “Şimdi uygula” ile yeniden başlayınca değişir."));
        }

        UIElement PaletteChips()
        {
            var wp = new WrapPanel();
            foreach (var (key, name) in Theme.Palettes)
            {
                var k = key; bool on = S.Palette == k; var pc = Theme.PreviewColors(S.Theme, k, "auto");
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 7, 12, 7) };
                foreach (var c in new[] { pc.card, pc.accent }) sp.Children.Add(new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(c), BorderBrush = Theme.Ink(Theme.StrokeDefault), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 4, 0) });
                var t = T(name, Theme.Body, Theme.TextPrimary, on ? Theme.Bold : Theme.Regular); t.Margin = new Thickness(4, 0, 0, 0); sp.Children.Add(t);
                var b = Flyout.Clickable(sp, () => { S.Palette = k; Changed(true, true); Redraw(); }, Theme.RadiusMd, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 0, 7, 7);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Palet: {0}{1}", name, on ? Dil.T(", seçili") : "")); wp.Children.Add(b);
            }
            return wp;
        }

        async Task ApplyPreset((string name, string theme, string palette, string accent, string tint, string wallpaper, string desc) p)
        {
            S.Theme = p.theme; S.Palette = p.palette; S.Accent = p.accent; S.StartTint = p.tint;
            Changed(true, true);
            if (presetWallpaper)
            {
                preview.Wallpaper = p.wallpaper; preview.Rebuild();
                var err = await Wallpapers.ApplyAsync(p.wallpaper, null, S.WallpaperFit);
                if (err != null) Program.Log(new Exception("Hazır tema duvar kâğıdı: " + err));
            }
            var keep = preview.Wallpaper;
            Select("renk");
            preview.Wallpaper = keep; preview.Rebuild();
        }

        UIElement AccentSwatches()
        {
            var wp = new WrapPanel();
            string cur = S.Accent == "frost" || string.IsNullOrEmpty(S.Accent) ? "auto" : S.Accent;
            bool dark = Theme.PreviewColors(S.Theme, S.Palette, S.Accent).dark;
            void Add(string key, Brush fill, string name)
            {
                bool on = cur == key;
                var g = new Grid { Width = 30, Height = 30 };
                g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = fill });
                if (on) g.Children.Add(new TextBlock { Text = "", FontFamily = Theme.Icons, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                var ring = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(2.5), BorderBrush = on ? Theme.Fg() : Brushes.Transparent, Child = g };
                var b = Flyout.Clickable(ring, () => { S.Accent = key; Changed(true, true); Select("renk"); }, 20);
                b.Margin = new Thickness(0, 0, 4, 0);
                b.ToolTip = name;
                System.Windows.Automation.AutomationProperties.SetName(b, name + (on ? Dil.T(", seçili") : ""));
                wp.Children.Add(b);
            }
            Add("auto", Theme.Brush(Theme.AccentColor("auto", S.Palette, dark)), Dil.T("Paletin rengi"));
            foreach (var a in Theme.Accents) Add(a.key, Theme.Brush(dark ? a.dark : a.light), a.name);
            Add("windows", new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(0x00, 0x78, 0xD4), 0), new GradientStop(Color.FromRgb(0x88, 0x17, 0x98), 0.5), new GradientStop(Color.FromRgb(0xE7, 0x48, 0x56), 1)
            }, 45), Dil.T("Windows vurgu rengi"));
            return wp;
        }

        // ================= 5. Animasyonlar =================
        void BuildAnimations()
        {
            bool sys = SystemParameters.ClientAreaAnimation;
            if (!sys) Note(Dil.T("Windows'ta “Animasyon efektleri” kapalı: Winterdeck de hareketleri atlar. Açmak için Windows ayarları → Erişilebilirlik → Görsel efektler."));
            Row(Dil.T("Animasyonlar"), Dil.T("Paneller, Başlat, dock ve ada hareketleri"), Tog(Dil.T("Animasyonlar"), S.Animations, v => S.Animations = v));
            Slider(Dil.T("Hız"), Dil.T("Sola: daha hızlı · sağa: daha yavaş ve yumuşak"), 0.5, 1.6, S.AnimSpeed, x => x < 0.8 ? Dil.T("Hızlı") : x > 1.25 ? Dil.T("Yavaş") : "Normal", x => S.AnimSpeed = Math.Round(x, 2));
            Row(Dil.T("Başlat açılışı"), null, Seg(new[] { Dil.T("Yakınlaş"), Dil.T("Kaydır"), Dil.T("Belir"), Dil.T("Yok") }, new[] { "zoom", "slide", "fade", "none" }, S.StartAnimation, v => { S.StartAnimation = v; Dispatcher.BeginInvoke(new Action(preview.Play), DispatcherPriority.Loaded); }));
            Row(Dil.T("Dock ikonlarını büyüt"), Dil.T("Fare üzerindeyken"), Tog(Dil.T("Dock ikonlarını büyüt"), S.Magnify, v => S.Magnify = v));
            pane.Children.Add(Buttons(Flyout.PrimaryButton(Dil.T("Önizlemede oynat"), preview.Play),
                Flyout.SecondaryButton(Dil.T("Windows görsel efektleri"), () => Shell("ms-settings:easeofaccess-visualeffects"))));
            previewExtra.Children.Add(Flyout.SecondaryButton(Dil.T("▶  Tekrar oynat"), preview.Play));
        }

        // ================= 6. Telefon =================
        void BuildPhone()
        {
            Group(Dil.T("Winterdeck telefon uygulaması"), Dil.T("Android telefonla ev ağı üzerinden: bildirimler, dosya ve pano, müzik ve ses kumandası, pil"));
            if (PhoneSync.Paired && !PhoneSync.Pending)
            {
                Row(PhoneSync.PhoneName.Length > 0 ? PhoneSync.PhoneName : Dil.T("Eşleşmiş telefon"), PhoneSync.Connected ? Dil.F("Bağlı{0}", PhoneSync.Battery >= 0 ? Dil.F(" · Pil %{0}", PhoneSync.Battery) : "") : Dil.T("Şu an bağlı değil"),
                    Flyout.SecondaryButton(Dil.T("Eşleşmeyi kaldır"), () => { PhoneSync.Unpair(); Select("telefon"); }));
                pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Yeni telefon eşleştir"), () => { PhoneSync.NewPairing(); Select("telefon"); })));
            }
            else
            {
                if (!PhoneSync.Paired) PhoneSync.NewPairing(); // bekleyen kod varsa ayni kod kalir: okutulan kod gecersizlesmesin
                var qr = PhoneSync.PairQr();
                var sp = new Grid();
                sp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                sp.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (qr != null) sp.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(8), Child = new Image { Source = qr, Width = 170, Height = 170 } });
                var how = T(Dil.T("1. Telefona Winterdeck uygulamasını kur.\n2. Telefonda Bilgisayar uygulamasını aç, “QR kodu okut”a dokun.\n3. Bu kodu okut.\n\nİkisi de aynı modeme bağlı olmalı, bilgisayar kablolu olabilir."), Theme.Body, Theme.TextSecondary);
                how.TextWrapping = TextWrapping.Wrap; how.Margin = new Thickness(16, 0, 0, 0); how.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(how, 1); sp.Children.Add(how);
                Block(null, null, sp);
            }
            Row(Dil.T("Fare ve klavye"), Dil.T("Telefon, bilgisayarın faresi ve klavyesi olabilsin. Güvenlik kilidi açıkken çalışmaz"), Tog(Dil.T("Telefon fare ve klavye olabilsin"), S.PhoneInput, v => S.PhoneInput = v));
            Row(Dil.T("Arama gelince müziği durdur"), Dil.T("Telefon çalınca bilgisayardaki müzik durur, görüşme bitince devam eder"), Tog(Dil.T("Arama gelince müziği durdur"), S.PhoneCallPause, v => S.PhoneCallPause = v));
            Row(Dil.T("Pil uyarısı"), Dil.T("Telefonun pili azalınca ya da dolunca kapsül söyler"), Tog(Dil.T("Telefonun pil uyarısı"), S.PhoneBatteryNote, v => S.PhoneBatteryNote = v));
            Row(Dil.T("Pano eşitleme"), Dil.T("Bir tarafta kopyalanan yazı diğerine de geçsin"), Tog(Dil.T("Pano eşitleme"), S.PhoneClipboard, v => S.PhoneClipboard = v));
            Row(Dil.T("Dock'ta telefon düğmesi"), Dil.T("Pil yüzdesi ve telefon paneli"), Tog(Dil.T("Dock'ta telefon düğmesi"), S.DockPhone, v => S.DockPhone = v));
            pane.Children.Add(Buttons(Flyout.PrimaryButton(Dil.T("APK'yı indir"), () => Shell("https://github.com/Enskygr234/FloatingDock/releases/tag/android-son")),
                Flyout.SecondaryButton(Dil.T("İndirilenler klasörü"), PhoneSync.OpenFolder)));

            bool inst = PhoneLink.Installed;
            Group(Dil.T("Windows Telefon Bağlantısı"));
            var st = new StackPanel { Orientation = Orientation.Horizontal };
            st.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = Theme.Brush(inst ? Theme.Success : Theme.Danger), VerticalAlignment = VerticalAlignment.Center });
            var stt = T(inst ? Dil.T("Telefon Bağlantısı uygulaması yüklü") : Dil.T("Telefon Bağlantısı uygulaması bulunamadı"), Theme.Body, Theme.TextPrimary, Theme.Bold); stt.Margin = new Thickness(10, 0, 0, 0);
            st.Children.Add(stt);
            Block(null, null, st);
            Note(Dil.T("Windows'un Telefon Bağlantısı uygulamasıyla Android telefonunun ya da iPhone'unun bildirimleri, mesajları ve aramaları bilgisayarına gelir. Eşleştirmeyi o uygulamada yaparsın."));
            pane.Children.Add(Buttons(
                Flyout.PrimaryButton(inst ? Dil.T("Telefon Bağlantısı'nı aç") : Dil.T("Microsoft Store'da aç"), PhoneLink.Open),
                Flyout.SecondaryButton(Dil.T("Mobil cihazlar ayarları"), PhoneLink.OpenSettings)));
            Group(Dil.T("Bildirimler"));
            Row(Dil.T("Telefon bildirimlerini göster"), Dil.T("Üst kapsülde çıkar. Kapalıyken yalnız takvim panelindeki geçmişe yazılır"), Tog(Dil.T("Telefon bildirimlerini adada göster"), S.PhoneIsland, v => S.PhoneIsland = v));
            Row(Dil.T("Windows bildirim ayarları"), Dil.T("Telefon Bağlantısı'nın Windows bildirimlerini aç / kapat"), Flyout.SecondaryButton(Dil.T("Aç"), PhoneLink.OpenNotificationSettings));
        }

        // ---------------- masaustu saati ----------------
        void Clocks()
        {
            Group(Dil.T("Masaüstü saati"), Dil.T("Pencerelerin arkasında durur, simgelerine basmanı engellemez"));
            var wp = new WrapPanel(); var n = DateTime.Now; string here = Wallpapers.Selected(LivePreview.PrimaryMonitor); string back = DesktopClock.HasDepth(here) ? here : "dag-evi";
            foreach (var (key, name) in DesktopClock.Styles)
            {
                var k = key; bool on = DesktopClock.Now == k; var g = new Grid { Width = 150, Height = 88, ClipToBounds = true, Clip = new RectangleGeometry(new Rect(0, 0, 150, 88), 11, 11) };
                g.Children.Add(new Image { Source = Wallpapers.Thumbnail(back), Stretch = Stretch.UniformToFill });
                if (k.Length > 0) { g.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)) }); g.Children.Add(new Viewbox { Margin = new Thickness(14, 9, 14, 9), Child = DesktopClock.Face(k, n, S.DeskClockInk == "koyu" ? "beyaz" : S.DeskClockInk) }); }
                var card = new StackPanel { Margin = new Thickness(7) }; card.Children.Add(g); var nm = T(name, Theme.Body, Theme.TextPrimary, on ? Theme.Bold : Theme.Regular); nm.Margin = new Thickness(4, 7, 0, 0); card.Children.Add(nm);
                var b = Flyout.Clickable(card, () => { S.DeskClock = k; Changed(false, true); Redraw(); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 7, 4); System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Masaüstü saati: {0}{1}", name, on ? Dil.T(", seçili") : "")); wp.Children.Add(b);
            }
            pane.Children.Add(wp); if (DesktopClock.Now.Length == 0) return;
            if (DesktopClock.Now == "dag")
            {
                if (!DesktopClock.HasDepth(here) || LiveWall.Now == "video") Note(Dil.T("Saat dağların, bulutların ya da çiçeklerin arkasına şu duvar kâğıtlarında girer: Dağ Evi, Göl Evi, Samanyolu, Bulut Denizi, Pembe Bulutlar, Sakura Dalı. Diğerlerinde önde durur."));
            }
            else Row(Dil.T("Yeri"), null, Seg(DesktopClock.Places.Select(p => p.name).ToArray(), DesktopClock.Places.Select(p => p.key).ToArray(), S.DeskClockPlace, v => S.DeskClockPlace = v));
            Slider(Dil.T("Boyu"), null, 50, DesktopClock.Now == "dag" ? 130 : 180, S.DeskClockSize, x => Dil.Pct(Math.Round(x)), x => S.DeskClockSize = (int)Math.Round(x));
            if (DesktopClock.Now == "duvar") return;
            Row(Dil.T("Dokusu"), Dil.T("Cam: arkadaki resim rakamların içinden bulanık görünür. Açık renk duvar kâğıdında Koyu daha iyi okunur"), Seg(DesktopClock.Inks.Select(p => p.name).ToArray(), DesktopClock.Inks.Select(p => p.key).ToArray(), S.DeskClockInk, v => S.DeskClockInk = v));
            if (DesktopClock.Now != "dag") Row(Dil.T("Arkasına cam kutu"), Dil.T("Saat buzlu bir camın üstünde durur"), Tog(Dil.T("Arkasına cam kutu"), S.DeskClockBox, v => S.DeskClockBox = v));
        }

        // ================= 7. Masaustu bilesenleri =================
        void BuildWidgets()
        {
            Row(Dil.T("Masaüstü bileşenleri"), Dil.T("Kartlar masaüstünde, pencerelerin arkasında"), Tog(Dil.T("Masaüstü bileşenleri"), S.DesktopWidgets, v => S.DesktopWidgets = v));
            if (Extras.On) Clocks();
            Group(Dil.T("Kartlar"));
            Row(Dil.T("Hava durumu"), Dil.T("Sıcaklık, durum, en yüksek / en düşük ve yağmur uyarısı"), Tog(Dil.T("Hava durumu kartı"), S.WidgetWeather, v => S.WidgetWeather = v));
            Row(Dil.T("Şimdi çalıyor"), Dil.T("Kapak, şarkı ve önceki / oynat / sonraki"), Tog(Dil.T("Şimdi çalıyor kartı"), S.WidgetMusic, v => S.WidgetMusic = v));
            Row(Dil.T("Bugün"), Dil.T("Tarih, zamanlayıcı, okunmamış bildirimler ve pil"), Tog(Dil.T("Bugün kartı"), S.WidgetToday, v => S.WidgetToday = v));
            Row(Dil.T("Konum"), Dil.T("Kartlar ekranın hangi tarafında dursun"), Seg(new[] { Dil.T("Sağda"), Dil.T("Solda") }, new[] { "right", "left" }, S.WidgetSide, v => S.WidgetSide = v));
            Group(Dil.T("Hava durumu konumu"));
            var w = Settings.Current;
            Note(string.IsNullOrWhiteSpace(w.WeatherCity) && !w.WeatherAuto ? Dil.T("Hava durumu kapalı: kartın görünmesi için Winterdeck ayarlarından şehir gir ya da konumunu kullan.")
                : Dil.F("Konum: {0}", string.IsNullOrEmpty(w.WeatherPlace) ? w.WeatherCity : w.WeatherPlace));
            pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Şehri değiştir…"), () => DockManager.Main?.BarOpen("settings", null))));
        }

        // ================= Windows gorunumune don =================
        void AskRevert()
        {
            var sp = new StackPanel { Width = 420 };
            sp.Children.Add(T(Dil.T("Windows görünümüne dönülsün mü?"), 20, Theme.TextPrimary, Theme.Heavy));
            var d = T(Dil.T("• Duvar kâğıdı Winter'dan önceki hâline döner\n• Windows tuşu Windows'un kendi Başlat menüsünü açar\n• Dock kapanır, Windows görev çubuğu geri gelir\n• Açılışta otomatik başlatma kapanır\n\nAyarların silinmez: Winterdeck'i yeniden açınca Winter görünümü seni bekler."),
                Theme.Body, Theme.TextSecondary);
            d.TextWrapping = TextWrapping.Wrap; d.TextTrimming = TextTrimming.None; d.Margin = new Thickness(0, 10, 0, 18);
            sp.Children.Add(d);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            row.Children.Add(Flyout.SecondaryButton(Dil.T("Vazgeç"), () => overlay.Visibility = Visibility.Collapsed));
            var go = Flyout.PrimaryButton(Dil.T("Windows görünümüne dön"), Revert); go.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(go);
            sp.Children.Add(row);
            overlay.Child = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = Theme.Clay(sp, Theme.Brush(Theme.Raised), Theme.RadiusXl, new Thickness(26), true, 40, 14) };
            overlay.Visibility = Visibility.Visible;
        }

        void Revert()
        {
            overlay.Visibility = Visibility.Collapsed;
            try { Wallpapers.Restore(); } catch (Exception ex) { Program.Log(ex); }
            try { DockWindow.SetWinKeyGlobal(false); } catch (Exception ex) { Program.Log(ex); }
            try { if (AutoStart.IsEnabled) AutoStart.Set(false); } catch (Exception ex) { Program.Log(ex); }
            saveTimer.Stop(); S.Save();
            Close();
            if (DockManager.Main != null) DockManager.Main.Close(); // gorev cubugu eski ayarlariyla geri gelir
            else Application.Current?.Shutdown();
        }

        static void Shell(string uri)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); }
        }
    }

    static class UiExt
    {
        public static T WithMargin<T>(this T e, Thickness m) where T : FrameworkElement { e.Margin = m; return e; }
    }
}
