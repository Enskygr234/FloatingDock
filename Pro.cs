using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// Pro: dock'un ustunde gezen tuylu hayvanlar. Cizimler bu depoda degil, ayri bir pakette (hayvanlar.fdpro) durur.
    /// Gercek satin alma Microsoft Store'dan olacak; su an yalniz deneme derlemesinde (ProDeneme=1) acilir.
    /// </summary>
    static class Pro
    {
#if PRO_DENEME
        public static readonly bool Trial = true;
#else
        public static readonly bool Trial = false;
#endif
        public static readonly (string key, string name)[] Animals =
        {
            ("sari", "Sarı kedi"), ("gri", "Gri tekir"), ("siyah", "Siyah kedi"), ("beyaz", "Beyaz kedi"), ("uclu", "Üç renkli"),
            ("kopek", "Köpek"), ("tavsan", "Tavşan"), ("tilki", "Tilki"), ("panda", "Panda")
        };
        /// <summary>yer: ayni yere iki sey takilmaz.</summary>
        public static readonly (string key, string name, string place)[] Wear =
        {
            ("bere", "Bere", "bas"), ("sihirbaz", "Sihirbaz", "bas"), ("tac", "Taç", "bas"), ("gozluk", "Gözlük", "goz"),
            ("tasma", "Tasma", "boyun"), ("papyon", "Papyon", "boyun"), ("atki", "Atkı", "boyun")
        };
        public static bool IsCat(string k) => k is "sari" or "gri" or "siyah" or "beyaz" or "uclu";
        /// <summary>Kiyafeti takar ya da cikarir.</summary>
        public static string Toggle(string worn, string key)
        {
            var l = worn.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(); if (l.Remove(key)) return string.Join(",", l);
            var place = Wear.First(w => w.key == key).place; l.RemoveAll(k => Wear.Any(w => w.key == k && w.place == place)); l.Add(key); return string.Join(",", l);
        }
        public static string Pack => Path.Combine(Store.DataDir, "pro", "hayvanlar.fdpro");
        static bool? has; public static bool HasPack => has ??= File.Exists(Pack);
        public static bool Owned => Trial && Settings.Current.ProTrial;
        public static bool CatOn => Owned && Settings.Current.PetKind == "kedi" && HasPack;

        /// <summary>Paketi yerine koyar. Donus: hata metni ya da null.</summary>
        public static string Install(string from)
        {
            try
            {
                using (var z = ZipFile.OpenRead(from))
                    if (Animals.Select(a => a.key).Concat(Wear.Select(w => w.key)).Any(k => z.GetEntry(k + ".png") is not { Length: > 0 and < 20_000_000 })) return "Bu dosya hayvan paketi değil ya da eski";
                Directory.CreateDirectory(Path.GetDirectoryName(Pack));
                File.Copy(from, Pack, true); has = true; return null;
            }
            catch (InvalidDataException) { return "Dosya bozuk inmiş, yeniden indir"; }
            catch (Exception ex) { Program.Log(ex); return "Yüklenemedi: " + ex.Message; }
        }

        /// <summary>Indirilenler'deki en yeni paket.</summary>
        public static string Downloaded()
        {
            try
            {
                var d = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
                return d.Exists ? d.GetFiles("hayvanlar*.fdpro").OrderByDescending(f => f.LastWriteTime).FirstOrDefault()?.FullName : null;
            }
            catch { return null; }
        }
    }

    /// <summary>Hayvanin bir karesi: altta kendisi, ustunde kiyafetleri. Sayfa: 8 sutun, 13 satir; yuruyusler sola bakar.</summary>
    sealed class CatView : Grid
    {
        public const int Front = 0, Left = 1, Right = 2, Shut = 3, Lick = 4, Yawn = 5, Nap = 6, Walk = 7, Leap = 8, Hang = 9, Eat = 10, Play = 11, Bed = 12, Rows = 13;
        const int CW = 210, CH = 228;
        readonly List<(BitmapSource sheet, Image pic)> layers = new List<(BitmapSource, Image)>();
        readonly Dictionary<int, BitmapSource> cut = new Dictionary<int, BitmapSource>();
        readonly ScaleTransform side = new ScaleTransform(1, 1); int shown = -1;

        public CatView() { RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = side; }

        static BitmapSource Sheet(string name)
        {
            using var z = ZipFile.OpenRead(Pro.Pack);
            using var s = (z.GetEntry(name + ".png") ?? throw new FileNotFoundException(name)).Open();
            var m = new MemoryStream(); s.CopyTo(m); m.Position = 0;
            var b = new BitmapImage(); b.BeginInit(); b.CreateOptions = BitmapCreateOptions.PreservePixelFormat; b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = m; b.EndInit(); b.Freeze();
            if (b.PixelWidth < CW * 8 || b.PixelHeight < CH * Rows) throw new InvalidDataException("sayfa kucuk: " + name);
            return b;
        }
        static BitmapSource Cut(BitmapSource s, int row, int col) { var c = new CroppedBitmap(s, new Int32Rect(col * CW, row * CH, CW, CH)); c.Freeze(); return c; }
        static Image Pic() { var i = new Image { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i; }

        public bool Load(string kind, string wear)
        {
            try
            {
                layers.Clear(); Children.Clear(); cut.Clear(); shown = -1;
                if (!Pro.Animals.Any(a => a.key == kind)) kind = "sari";
                foreach (var n in new[] { kind }.Concat(Pro.Wear.Where(w => ("," + wear + ",").Contains("," + w.key + ",")).Select(w => w.key).Reverse()))
                { var p = Pic(); layers.Add((Sheet(n), p)); Children.Add(p); }
                Show(Front, 0); return true;
            }
            catch (Exception ex) { Program.Log(ex); return false; }
        }
        public void Show(int row, int col, bool right = false)
        {
            if (layers.Count == 0) return;
            double sx = right ? -1 : 1; if (side.ScaleX != sx) side.ScaleX = sx;
            int k = row * 8 + col % 8; if (k == shown) return;
            shown = k; if (cut.Count > 40) cut.Clear(); // bellekte butun hareketler birikmesin
            for (int i = 0; i < layers.Count; i++)
            {
                if (!cut.TryGetValue(i * 1000 + k, out var b)) cut[i * 1000 + k] = b = Cut(layers[i].sheet, row, col % 8);
                layers[i].pic.Source = b;
            }
        }

        static readonly Dictionary<string, BitmapSource> thumbs = new Dictionary<string, BitmapSource>();
        /// <summary>Magazadaki kucuk resim: sayfayi bellekte tutmaz.</summary>
        public static Image Thumb(string name)
        {
            try
            {
                if (!thumbs.TryGetValue(name, out var c)) { c = new CachedBitmap(Cut(Sheet(name), Front, 0), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); c.Freeze(); thumbs[name] = c; }
                var i = Pic(); i.Source = c; return i;
            }
            catch (Exception ex) { Program.Log(ex); return Pic(); }
        }

        static System.Media.SoundPlayer purr;
        public static void Purr()
        {
            try
            {
                if (purr == null)
                {
                    using var z = ZipFile.OpenRead(Pro.Pack); var e = z.GetEntry("mir.wav"); if (e == null) return;
                    var m = new MemoryStream(); using (var s = e.Open()) s.CopyTo(m); m.Position = 0; purr = new System.Media.SoundPlayer(m); purr.Load();
                }
                purr.Play();
            }
            catch (Exception ex) { Program.Log(ex); }
        }
    }

    /// <summary>Kisisellestirme Merkezi'ndeki Pro Magaza sayfasi.</summary>
    static class ProShop
    {
        static string look, wear; // satin almadan once yalniz burada denenenler
        static string error;

        public static void Build(StackPanel pane, Action refresh)
        {
            var S = Settings.Current; if (look == null || Pro.Owned) { look = S.CatColor; wear = S.PetWear; }
            void Save() { S.Save(); refresh(); }
            TextBlock White(string s, double size, FontWeight w, byte a = 255)
            {
                var t = Flyout.Text(s, size, null, w); t.Foreground = Theme.Brush(Color.FromArgb(a, 255, 255, 255)); t.TextWrapping = TextWrapping.Wrap; return t;
            }
            Border Card(UIElement pic, string name, bool on, Action click)
            {
                var c = new StackPanel { Width = 84, Margin = new Thickness(4, 6, 4, 6) };
                c.Children.Add(new Grid { Height = 78, Children = { pic } });
                var n = Flyout.Text(name, Theme.Caption, null, on ? Theme.Heavy : Theme.Regular); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 4, 0, 0); c.Children.Add(n);
                var b = Flyout.Clickable(c, click, 16); b.Margin = new Thickness(0, 0, 6, 6);
                if (on) { b.BorderBrush = Theme.Brush(Theme.Accent); b.BorderThickness = new Thickness(2); }
                System.Windows.Automation.AutomationProperties.SetName(b, name); return b;
            }
            void Tog(string t, string d, bool v, Action<bool> set) { var g2 = new Toggle(t) { IsOn = v }; g2.Changed += x => { set(x); S.Save(); }; pane.Children.Add(PersonalizationCenter.RowEl(t, d, g2)); }

            // ---- vitrin ----
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(156) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            CatView cat = null;
            if (Pro.HasPack && (cat = new CatView { Height = 170, VerticalAlignment = VerticalAlignment.Bottom }).Load(look, wear))
            {
                g.Children.Add(cat);
                // sirayla butun hareketlerini gosterir
                (int row, int n, int ms)[] film = { (CatView.Front, 16, 170), (CatView.Walk, 24, 90), (CatView.Play, 16, 120), (CatView.Yawn, 8, 210), (CatView.Eat, 16, 130), (CatView.Lick, 16, 130), (CatView.Bed, 16, 260), (CatView.Left, 8, 170), (CatView.Right, 8, 170) };
                int scene = 0, i = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(film[0].ms) };
                t.Tick += (s, e) =>
                {
                    if (!cat.IsVisible || !Theme.Motion) return;
                    if (++i >= film[scene].n) { i = 0; scene = (scene + 1) % film.Length; t.Interval = TimeSpan.FromMilliseconds(film[scene].ms); }
                    cat.Show(film[scene].row, i);
                };
                cat.Loaded += (s, e) => t.Start(); cat.Unloaded += (s, e) => t.Stop();
            }
            else g.Children.Add(new Viewbox { Height = 74, Child = Eyes.Sample("face", "happy") });
            var sp = new StackPanel { Margin = new Thickness(16, 6, 6, 6), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            sp.Children.Add(White("FloatingDock Pro", 22, Theme.Heavy));
            sp.Children.Add(White("Dock'unda yaşayan tüylü hayvanlar: yürür, uyur, yumakla oynar, mamasını yer.", 15, Theme.Regular, 215).WithMargin(new Thickness(0, 4, 0, 8)));
            sp.Children.Add(White(Pro.Owned ? "Pro açık" : "50 TL · bir kere öde, hep senin", 17, Theme.Heavy).WithMargin(new Thickness(0, 0, 0, 10)));
            var keys = new WrapPanel(); sp.Children.Add(keys);
            if (!Pro.HasPack)
                keys.Children.Add(Flyout.PrimaryButton("Hayvan dosyasını yükle", () =>
                {
                    var f = Pro.Downloaded();
                    if (f == null)
                    {
                        var d = new Microsoft.Win32.OpenFileDialog { Title = "Hayvan dosyasını seç", Filter = "Hayvan paketi|*.fdpro|Tüm dosyalar|*.*" };
                        if (d.ShowDialog() != true) return; f = d.FileName;
                    }
                    error = Pro.Install(f); refresh();
                }));
            else if (!Pro.Owned)
                keys.Children.Add(Flyout.PrimaryButton("Satın al (bedava)", () => { S.ProTrial = true; S.PetKind = "kedi"; S.CatColor = look; S.PetWear = wear; S.Pet = true; Save(); }));
            else
            {
                var b = Flyout.SecondaryButton("Denemeyi sıfırla", () => { S.ProTrial = false; S.PetKind = "klasik"; Save(); });
                if (b.Child is TextBlock bt) bt.Foreground = Brushes.White; b.BorderBrush = Theme.Brush(Color.FromArgb(120, 255, 255, 255)); keys.Children.Add(b);
            }
            if (error != null) { sp.Children.Add(White(error, 14, Theme.Regular).WithMargin(new Thickness(0, 8, 0, 0))); error = null; }
            pane.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(22), Padding = new Thickness(14), Margin = new Thickness(0, 3, 0, 8), Child = g,
                Background = new LinearGradientBrush(Color.FromRgb(0x12, 0x22, 0x45), Color.FromRgb(0x2C, 0x57, 0xA8), 60)
            });

            if (Pro.HasPack)
            {
                var w = new WrapPanel();
                foreach (var (key, name) in Pro.Animals)
                    w.Children.Add(Card(CatView.Thumb(key), name, key == look, () => { look = key; if (Pro.Owned) { S.CatColor = key; S.Save(); } refresh(); }));
                pane.Children.Add(PersonalizationCenter.BlockEl("Arkadaşını seç", Pro.Owned ? "Seçtiğin hemen dock'a gelir" : "Dokun, yukarıda dene. Satın alınca hepsi açılır", w));

                var kw = new WrapPanel();
                foreach (var (key, name, _) in Pro.Wear)
                {
                    var im = CatView.Thumb(look); im.Opacity = 0.35;
                    kw.Children.Add(Card(new Grid { Children = { im, CatView.Thumb(key) } }, name, ("," + wear + ",").Contains("," + key + ","), () => { wear = Pro.Toggle(wear, key); if (Pro.Owned) { S.PetWear = wear; S.Save(); } refresh(); }));
                }
                pane.Children.Add(PersonalizationCenter.BlockEl("Giydir", "Baş, göz ve boyun için birer tane. Çıkarmak için yine dokun", kw));
            }
            if (Pro.Owned && Pro.HasPack)
            {
                var w2 = new WrapPanel();
                w2.Children.Add(Card(new Viewbox { Height = 26, Child = Flyout.Icon("\uE711", 16) }, "Tek kalsın", S.Pet2 == "", () => { S.Pet2 = ""; Save(); }));
                foreach (var (key, name) in Pro.Animals) if (key != S.CatColor) w2.Children.Add(Card(CatView.Thumb(key), name, S.Pet2 == key, () => { S.Pet2 = key; Save(); }));
                pane.Children.Add(PersonalizationCenter.BlockEl("Yanına ikinci arkadaş", "İkisi birlikte dock'ta gezer", w2));
                Tog("Yatağı olsun", "Uykusu gelince yatağında kıvrılır", S.PetBed, v => S.PetBed = v);
                Tog("Yumakla oynasın", "Ara sıra patisiyle yumağa vurur", S.PetYarn, v => S.PetYarn = v);
                Tog("Kendi kendine yesin", "Ara sıra mama kabına gider. Sağ tıklayıp sen de mama verebilirsin", S.PetFood, v => S.PetFood = v);
                Tog("Kedi mırlasın", "Kediye tıklayınca mırlama sesi çıkar", S.PetPurr, v => { S.PetPurr = v; if (v) CatView.Purr(); });
                pane.Children.Add(PersonalizationCenter.RowEl("Dock'ta kim gezsin", "Boyunu ve gezmesini Üst Kapsül sayfasından ayarlarsın", Flyout.Segmented(new[] { "Pro", "Klasik surat" }, S.PetKind == "kedi" ? 0 : 1, i => { S.PetKind = i == 0 ? "kedi" : "klasik"; S.Save(); })));
            }

            // ---- sirada ----
            foreach (var (t, d) in new[] { ("Pro temalar", "Dock ve kapsül için yeni görünümler"), ("Hareketli duvar kâğıtları", "Kar, yağmur ve kuzey ışıkları"), ("Kendi temanı yap", "Renklerini seç, kaydet, arkadaşına gönder") })
                pane.Children.Add(PersonalizationCenter.RowEl(t, d, Flyout.Text("Yakında", Theme.Body, Theme.TextTertiary, Theme.Bold)));
            var not = Flyout.Text("Bu bir deneme sürümü: para çekilmez, hiçbir bilgin istenmez.", Theme.Caption, Theme.TextTertiary); not.TextWrapping = TextWrapping.Wrap; not.Margin = new Thickness(6, 6, 0, 4); pane.Children.Add(not);
        }
    }
}
