using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FloatingDock
{
    /// <summary>FloatingDock ayarlari: gorunum, dock, bildirimler, sistem.</summary>
    class SettingsFlyout : Flyout
    {
        /// <summary>Dock tarafindan baglanir: Windows tusu kancasini ac/kapat, dock'u kapat.</summary>
        public Action<bool> SetWinKey;
        public Action CloseDock;

        readonly Toggle autoStart = new Toggle(Dil.T("Windows açılışında başlat")), winKey = new Toggle(Dil.T("Windows tuşu"));
        readonly Toggle nsMostUsed = new Toggle(Dil.T("En çok kullanılan uygulamalar")), nsRecent = new Toggle(Dil.T("Son açılan dosyalar")),
                        nsTips = new Toggle(Dil.T("İpuçları ve uygulama önerileri")), nsAccount = new Toggle(Dil.T("Hesap bildirimleri"));
        readonly TextBlock restartNote =Text(Dil.T("Bu değişiklik için Winterdeck yeniden başlatılıyor…"), Theme.Caption, Theme.TextTertiary);

        public SettingsFlyout() : base("FloatingDockSettings")
        {
            Width = 380;
            var s = Settings.Current;
            var root = body;

            var head = new Grid { Margin = new Thickness(2, 0, 0, 6) };
            head.Children.Add(Text(Dil.T("Ayarlar"), Theme.Subtitle, Theme.TextPrimary, FontWeights.SemiBold));
            var close = IconButton("", Dil.T("Kapat"), HideFlyout, 32, 12);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(close);
            root.Children.Add(head);

            // ---- v1.6: Winter Kisisellestirme Merkezi ----
            root.Children.Add(Group(Dil.T("Winter Kişiselleştirme Merkezi")));
            var wpcOpen = PrimaryButton(Dil.T("Kişiselleştirme Merkezini aç"), () => { HideFlyout(); PersonalizationCenter.Open("dock"); });
            wpcOpen.HorizontalAlignment = HorizontalAlignment.Left;
            wpcOpen.Margin = new Thickness(2, 0, 0, 4);
            root.Children.Add(wpcOpen);
            var wpc = new StackPanel { Margin = new Thickness(-8, 0, 0, 0) };
            foreach (var c in PersonalizationCenter.Categories)
            {
                var key = c.key;
                wpc.Children.Add(LinkButton(c.glyph.Length > 0 ? c.glyph : "\uE771", c.name, () => { HideFlyout(); PersonalizationCenter.Open(key); }));
            }
            root.Children.Add(wpc);

            // ---- gorunum ----
            root.Children.Add(Group(Dil.T("Görünüm")));
            root.Children.Add(Row(Dil.T("Dil / Language"), Dil.T("Değiştirince Winterdeck yeniden başlar"), Segmented(new[] { Dil.T("Windows gibi"), "Türkçe", "English" }, Math.Max(0, Array.IndexOf(new[] { "auto", "tr", "en" }, s.Language)),
                i => { s.Language = new[] { "auto", "tr", "en" }[i]; ApplyAndRestart(); })));
            root.Children.Add(Row(Dil.T("Tema"), null, Segmented(new[] { Dil.T("Sistem"), Dil.T("Koyu"), Dil.T("Açık") }, Array.IndexOf(new[] { "system", "dark", "light" }, s.Theme),
                i => { s.Theme = new[] { "system", "dark", "light" }[i]; ApplyAndRestart(); })));
            var palKeys = Theme.Palettes.Select(p => p.key).ToArray();
            root.Children.Add(Block(Dil.T("Renk paleti"), Dil.T("Zemin, kartlar ve uygulama kutularının tonları"),
                Segmented(Theme.Palettes.Select(p => p.name).ToArray(), Math.Max(0, Array.IndexOf(palKeys, s.Palette)),
                    i => { s.Palette = palKeys[i]; ApplyAndRestart(); })));
            root.Children.Add(Block(Dil.T("Vurgu rengi"), Dil.T("Başlat düğmesi, seçili öğeler, kaydırıcılar"), AccentSwatches(s)));

            // ---- dock ----
            root.Children.Add(Group("Dock"));
            root.Children.Add(Row(Dil.T("Boyut"), null, Segmented(new[] { Dil.T("Küçük"), Dil.T("Orta"), Dil.T("Büyük") }, Array.IndexOf(new[] { "small", "medium", "large" }, s.DockSize),
                i => { s.DockSize = new[] { "small", "medium", "large" }[i]; s.Save(); })));
            root.Children.Add(Row(Dil.T("CPU sıcaklığı ve kullanım"), Dil.T("Ekranın üstündeki küçük kapsül"), Live(new Toggle(Dil.T("Üst kapsül")) { IsOn = s.TopCapsule }, v => s.TopCapsule = v)));
            root.Children.Add(Row(Dil.T("İkonları büyüt"), Dil.T("Fare üzerindeyken ikonlar büyür"), Live(new Toggle(Dil.T("İkonları büyüt")) { IsOn = s.Magnify }, v => s.Magnify = v)));
            root.Children.Add(Row(Dil.T("Masaüstü bileşenleri"), Dil.T("Sağda hava, müzik ve bugün kartları"), Live(new Toggle(Dil.T("Masaüstü bileşenleri")) { IsOn = s.DesktopWidgets }, v => s.DesktopWidgets = v)));
            root.Children.Add(Row(Dil.T("Okunmamış rozetleri"), Dil.T("Mesaj uygulamalarının ikonunda kırmızı sayı"), Live(new Toggle(Dil.T("Okunmamış rozetleri")) { IsOn = s.Badges }, v => { s.Badges = v; if (!v) FloatingDock.Badges.Clear(); })));
            root.Children.Add(Row(Dil.T("Otomatik gizle"), Dil.T("Bir pencere dock'a değince aşağı kayar"), Live(new Toggle(Dil.T("Otomatik gizle")) { IsOn = s.AutoHide }, v => s.AutoHide = v)));
            root.Children.Add(Row(Dil.T("Sistem tepsisi"), Dil.T("Arka planda çalışan uygulamaların ikonları (⌃ düğmesi)"), Restarting(new Toggle(Dil.T("Sistem tepsisi")) { IsOn = s.TrayButton }, v => s.TrayButton = v)));
            if (Screens.All().Count > 1)
            {
                root.Children.Add(Row(Dil.T("Tüm ekranlarda göster"), Dil.T("Her monitörün altında ayrı bir dock"), Live(new Toggle(Dil.T("Tüm ekranlarda göster")) { IsOn = s.DockOnAllScreens }, v => s.DockOnAllScreens = v)));
                root.Children.Add(Row(Dil.T("Yalnız o ekrandaki pencereler"), Dil.T("Her dock kendi ekranında açık uygulamaları gösterir"), Live(new Toggle(Dil.T("Yalnız o ekrandaki pencereler")) { IsOn = s.DockAppsPerScreen }, v => s.DockAppsPerScreen = v)));
            }

            // ---- bildirimler ----
            root.Children.Add(Group(Dil.T("Bildirimler")));
            root.Children.Add(Row(Dil.T("Rahatsız etme"), Dil.T("Bildirimler adada gösterilmez, takvim panelinde birikir"), Live(new Toggle(Dil.T("Rahatsız etme")) { IsOn = s.DoNotDisturb }, v => s.DoNotDisturb = v)));
            var banners = new Toggle(Dil.T("Windows bildirim balonlarını gizle")) { IsOn = s.HideWindowsBanners };
            banners.Changed += v =>
            {
                if (v) { s.HideWindowsBanners = true; s.Save(); Banners.Apply(); }
                else Banners.Restore(false);
            };
            if (!Store.Packaged) root.Children.Add(Row(Dil.T("Windows bildirim balonlarını gizle"), Dil.T("Bildirimler yalnız adada görünür. Dock kapanınca Windows'un balonları geri gelir"), banners));

            // ---- ada ----
            root.Children.Add(Group(Dil.T("Ada")));
            root.Children.Add(Row(Dil.T("Ses ve parlaklık göstergesi"), Dil.T("Değiştirince ekranın üstünde kısa bir çubuk"), Live(new Toggle(Dil.T("Ses ve parlaklık göstergesi")) { IsOn = s.IslandOsd }, v => s.IslandOsd = v)));
            if (Battery.HasBattery)
                root.Children.Add(Row(Dil.T("Şarj ve pil uyarısı"), Dil.T("Şarja takınca animasyon, %20 ve %10'da uyarı"), Live(new Toggle(Dil.T("Şarj ve pil uyarısı")) { IsOn = s.IslandBattery }, v => s.IslandBattery = v)));

            // ---- hava durumu ----
            root.Children.Add(Group(Dil.T("Hava durumu")));
            root.Children.Add(BuildCityRow());
            root.Children.Add(Row(Dil.T("Yağmur uyarısı"), Dil.T("Yağış yaklaşınca adada haber verir"), Live(new Toggle(Dil.T("Yağmur uyarısı")) { IsOn = s.WeatherRainAlert }, v => s.WeatherRainAlert = v)));

            // ---- Windows'un kendi Baslat menusu ---- (Store paketi Windows'un kayit defterine yazamaz)
            if (!Store.Packaged)
            {
            root.Children.Add(Group(Dil.T("Windows Başlat menüsü")));
            int[] layouts = { 1, 0, 2 };
            root.Children.Add(Block(Dil.T("Düzen"), Dil.T("Windows Başlat'ında sabitlenenlere mi önerilere mi daha çok yer ayrılsın"),
                Segmented(new[] { Dil.T("Sabitlenen"), Dil.T("Varsayılan"), Dil.T("Öneri") }, Math.Max(0, Array.IndexOf(layouts, WindowsStart.Layout)), i => WindowsStart.Layout = layouts[i])));
            root.Children.Add(Row(Dil.T("Konum"), Dil.T("Windows Başlat'ı ekranın neresinde açılsın"), Segmented(new[] { Dil.T("Ortada"), Dil.T("Solda") }, WindowsStart.Centered ? 0 : 1, i => WindowsStart.Centered = i == 0)));
            root.Children.Add(Row(Dil.T("En çok kullanılan uygulamalar"), null, nsMostUsed));
            root.Children.Add(Row(Dil.T("Son açılan dosyalar"), Dil.T("Önerilen bölümünde. Gezgin'deki son dosyaları ve atlama listelerini de etkiler"), nsRecent));
            root.Children.Add(Row(Dil.T("İpuçları ve uygulama önerileri"), null, nsTips));
            root.Children.Add(Row(Dil.T("Hesap bildirimleri"), Dil.T("Profil simgesindeki Microsoft hesabı uyarıları"), nsAccount));
            nsMostUsed.Changed += v => WindowsStart.MostUsedApps = v;
            nsRecent.Changed += v => WindowsStart.RecentFiles = v;
            nsTips.Changed += v => WindowsStart.Recommendations = v;
            nsAccount.Changed += v => WindowsStart.AccountNotifications = v;
            var nsLinks = new StackPanel { Margin = new Thickness(-8, 2, 0, 0) };
            nsLinks.Children.Add(LinkButton("", Dil.T("Güç düğmesinin yanındaki klasörler"), () => { WindowsStart.OpenSettings("ms-settings:personalization-start-places"); HideFlyout(); }));
            nsLinks.Children.Add(LinkButton("", Dil.T("Windows Başlat menüsünü aç"), () => { HideFlyout(); WindowsStart.OpenNative(); }));
            root.Children.Add(nsLinks);
            }

            // ---- sistem ----
            root.Children.Add(Group(Dil.T("Sistem")));
            autoStart.Changed += v => { AutoStart.Set(v); autoStart.IsOn = AutoStart.IsEnabled; };
            root.Children.Add(Row(Dil.T("Windows açılışında başlat"), null, autoStart));
            winKey.Changed += v => SetWinKey?.Invoke(v);
            root.Children.Add(Row(Dil.T("Windows tuşu bu Başlat menüsünü açsın"), null, winKey));
            if (Store.Packaged) root.Children.Add(Row(Dil.T("Görev çubuğunun yerine geç"), Dil.T("Windows görev çubuğu gizlenir, Winterdeck kapanınca geri gelir"), Restarting(new Toggle(Dil.T("Görev çubuğunun yerine geç")) { IsOn = s.StoreHideTaskbar }, v => s.StoreHideTaskbar = v)));

            restartNote.Visibility = Visibility.Collapsed;
            restartNote.Margin = new Thickness(2, 10, 0, 0);
            root.Children.Add(restartNote);

            root.Children.Add(Divider(12, 6));
            var foot = new Grid { Margin = new Thickness(-6, 0, -6, -6) };
            foot.Children.Add(LinkButton("", Dil.T("Windows kişiselleştirme ayarları"), () => { Shell("ms-settings:personalization"); HideFlyout(); }));
            var quit = Clickable(new TextBlock { Text = Dil.T("Dock'u kapat"), FontFamily = Theme.Ui, FontSize = Theme.Body, Foreground = Theme.Brush(Theme.Danger), Margin = new Thickness(12, 7, 12, 7) },
                () => { HideFlyout(); CloseDock?.Invoke(); });
            quit.HorizontalAlignment = HorizontalAlignment.Right;
            quit.ToolTip = Dil.T("Dock kapanır, Windows görev çubuğu geri gelir");
            foot.Children.Add(quit);
            root.Children.Add(foot);

            SetBody(root, scroll: true);
        }

        readonly StackPanel body = new StackPanel();

        /// <summary>Sadece --panel testi icin (ekran goruntusu): paneli verilen bolum basligina kaydir.</summary>
        public void TestScrollTo(string group)
        {
            var t = body.Children.OfType<TextBlock>().FirstOrDefault(x => x.Text == group);
            if (t == null || !(body.Parent is ScrollViewer sv)) return;
            sv.ScrollToVerticalOffset(Math.Max(0, t.TranslatePoint(new Point(0, 0), body).Y - 8));
        }

        readonly TextBox city = new TextBox();
        readonly TextBlock cityStatus = Text("", Theme.Caption, Theme.TextTertiary);

        /// <summary>Sehir kutusu + Kaydet. Bos birakip kaydetmek hava durumunu kapatir.</summary>
        UIElement BuildCityRow()
        {
            var sp = new StackPanel { Margin = new Thickness(2, 4, 0, 4) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            city.FontSize = Theme.Body; city.FontFamily = UiFont; city.Foreground = Theme.Fg(); city.CaretBrush = Theme.Fg();
            city.Background = Brushes.Transparent; city.BorderThickness = new Thickness(0); city.Padding = new Thickness(2, 6, 2, 6);
            city.SelectionBrush = Theme.Brush(Accent);
            city.Text = Settings.Current.WeatherCity;
            System.Windows.Automation.AutomationProperties.SetName(city, Dil.T("Şehir"));
            var hint = Text(Dil.T("Şehir, örn. İstanbul"), Theme.Body, Theme.TextTertiary);
            hint.IsHitTestVisible = false; hint.Margin = new Thickness(4, 0, 0, 0);
            void Hint() => hint.Visibility = city.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            city.TextChanged += (s, e) => Hint();
            Hint();
            city.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) _ = SaveCity(); };
            var box = new Grid();
            box.Children.Add(city); box.Children.Add(hint);
            var field = new Border
            {
                CornerRadius = new CornerRadius(Theme.RadiusSm), Background = Theme.Brush(Theme.Field),
                BorderBrush = Theme.Ink(Theme.StrokeDefault), BorderThickness = new Thickness(1), Padding = new Thickness(8, 1, 8, 0), Child = box
            };
            city.GotKeyboardFocus += (s, e) => field.BorderBrush = Theme.Brush(Accent);
            city.LostKeyboardFocus += (s, e) => field.BorderBrush = Theme.Ink(Theme.StrokeDefault);
            g.Children.Add(field);
            var save = SecondaryButton(Dil.T("Kaydet"), () => _ = SaveCity());
            save.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(save, 1);
            g.Children.Add(save);
            sp.Children.Add(g);
            var auto = LinkButton("", Dil.T("Konumumu kullan"), () => _ = UseAuto());
            auto.Margin = new Thickness(-8, 6, 0, 0);
            auto.ToolTip = Dil.T("Windows konum servisiyle bulunduğun yerin hava durumu");
            sp.Children.Add(auto);
            cityStatus.TextWrapping = TextWrapping.Wrap;
            cityStatus.Margin = new Thickness(2, 6, 0, 0);
            sp.Children.Add(cityStatus);
            ShowCityStatus();
            return sp;
        }

        void ShowCityStatus()
        {
            var s = Settings.Current;
            cityStatus.Text = s.WeatherAuto
                ? Dil.F("Konumum: {0} (Windows konum servisi; yer adı için koordinat bigdatacloud.net'e sorulur) · şehir yazıp kaydedersen ona geçer", string.IsNullOrEmpty(s.WeatherPlace) ? Dil.T("aranıyor…") : s.WeatherPlace)
                : string.IsNullOrWhiteSpace(s.WeatherCity)
                ? Dil.T("Kapalı. Şehir girersen ya da konumunu kullanırsan dock'ta hava durumu görünür (open-meteo.com; yalnız şehir adı gönderilir).")
                : Dil.F("Konum: {0} · kapatmak için kutuyu boşaltıp kaydet", string.IsNullOrEmpty(s.WeatherPlace) ? s.WeatherCity : s.WeatherPlace);
        }

        async System.Threading.Tasks.Task UseAuto()
        {
            cityStatus.Text = Dil.T("Konum alınıyor…");
            var err = await Weather.UseAutoAsync();
            if (err != null) cityStatus.Text = err;
            else { city.Text = ""; ShowCityStatus(); }
        }

        async System.Threading.Tasks.Task SaveCity()
        {
            cityStatus.Text = Dil.T("Aranıyor…");
            var name = await Weather.SetCityAsync(city.Text);
            if (name == null) cityStatus.Text = Dil.F("“{0}” bulunamadı (ya da internet yok). Başka bir yazımla dene.", city.Text.Trim());
            else ShowCityStatus();
        }

        protected override void OnOpening()
        {
            autoStart.IsOn = AutoStart.IsEnabled;
            winKey.IsOn = WinKeyHook.Enabled;
            // Windows ayarlarindan da degistirilebilir: her acilista guncel degeri goster
            nsMostUsed.IsOn = WindowsStart.MostUsedApps;
            nsRecent.IsOn = WindowsStart.RecentFiles;
            nsTips.IsOn = WindowsStart.Recommendations;
            nsAccount.IsOn = WindowsStart.AccountNotifications;
            restartNote.Visibility = Visibility.Collapsed;
            city.Text = Settings.Current.WeatherAuto ? "" : Settings.Current.WeatherCity;
            ShowCityStatus();
        }

        void ApplyAndRestart()
        {
            Settings.Current.Save();
            restartNote.Visibility = Visibility.Visible;
            // notu kisa bir an goster, sonra yeniden baslat
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            t.Tick += (s, e) => { t.Stop(); Settings.Restart(); };
            t.Start();
        }

        /// <summary>Dock'un yeniden kurulmasini gerektiren anahtar.</summary>
        Toggle Restarting(Toggle t, Action<bool> set)
        {
            t.Changed += v => { set(v); ApplyAndRestart(); };
            return t;
        }

        static Toggle Live(Toggle t, Action<bool> set)
        {
            t.Changed += v => { set(v); Settings.Current.Save(); };
            return t;
        }

        /// <summary>Basligi ustte, denetimi altinda tam genislikte satir (renk secicileri icin).</summary>
        static UIElement Block(string title, string desc, UIElement control)
        {
            var sp = new StackPanel { Margin = new Thickness(2, 6, 0, 8) };
            var t = Text(title, Theme.Body, Theme.TextPrimary);
            sp.Children.Add(t);
            if (desc != null)
            {
                var d = Text(desc, Theme.Caption, Theme.TextTertiary);
                d.TextWrapping = TextWrapping.Wrap;
                d.Margin = new Thickness(0, 1, 0, 0);
                sp.Children.Add(d);
            }
            if (control is FrameworkElement fe) { fe.Margin = new Thickness(0, 8, 0, 0); fe.HorizontalAlignment = HorizontalAlignment.Left; }
            sp.Children.Add(control);
            return sp;
        }

        /// <summary>Vurgu rengi: renkli yuvarlaklar (paletin rengi, hazir renkler, Windows); secili olanin cevresinde halka.</summary>
        UIElement AccentSwatches(Settings s)
        {
            var wp = new WrapPanel();
            string cur = s.Accent == "frost" || string.IsNullOrEmpty(s.Accent) ? "auto" : s.Accent;
            void Add(string key, Brush fill, string name)
            {
                bool on = cur == key;
                var g = new Grid { Width = 30, Height = 30 };
                g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = fill });
                if (on) g.Children.Add(new TextBlock { Text = "\uE73E", FontFamily = Theme.Icons, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                var ring = new Border { Padding = new Thickness(3), CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(2.5), BorderBrush = on ? Theme.Fg() : Brushes.Transparent, Child = g };
                var b = Clickable(ring, () => { if (s.Accent == key) return; s.Accent = key; ApplyAndRestart(); }, 20);
                b.Margin = new Thickness(0, 0, 4, 0);
                b.ToolTip = name;
                System.Windows.Automation.AutomationProperties.SetName(b, name + (on ? Dil.T(", seçili") : ""));
                wp.Children.Add(b);
            }
            Add("auto", Theme.Brush(Theme.AccentColor("auto", s.Palette, Theme.Dark)), Dil.T("Paletin rengi"));
            foreach (var a in Theme.Accents) Add(a.key, Theme.Brush(Theme.Dark ? a.dark : a.light), a.name);
            Add("windows", new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(0x00, 0x78, 0xD4), 0), new GradientStop(Color.FromRgb(0x88, 0x17, 0x98), 0.5), new GradientStop(Color.FromRgb(0xE7, 0x48, 0x56), 1)
            }, 45), Dil.T("Windows vurgu rengi"));
            return wp;
        }

        static UIElement Group(string title)
        {
            var t = Text(title, Theme.Caption, Theme.TextTertiary, FontWeights.SemiBold);
            t.Margin = new Thickness(2, 14, 0, 6);
            return t;
        }

        static UIElement Row(string title, string desc, UIElement control)
        {
            var g = new Grid { Margin = new Thickness(2, 5, 0, 5), MinHeight = 32 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var t = Text(title, Theme.Body, Theme.TextPrimary);
            t.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(t);
            if (desc != null)
            {
                var d = Text(desc, Theme.Caption, Theme.TextTertiary);
                d.TextWrapping = TextWrapping.Wrap;
                d.Margin = new Thickness(0, 1, 0, 0);
                sp.Children.Add(d);
            }
            g.Children.Add(sp);
            if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            return g;
        }

        static void Shell(string uri)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
        }
    }
}
