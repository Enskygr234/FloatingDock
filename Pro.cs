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
    /// Pro: dock'un ustunde gezen tuylu kedi. Cizimler bu depoda degil, ayri bir pakette (kedi.fdpro) durur.
    /// Gercek satin alma Microsoft Store'dan olacak; su an yalniz deneme derlemesinde (ProDeneme=1) acilir.
    /// </summary>
    static class Pro
    {
#if PRO_DENEME
        public static readonly bool Trial = true;
#else
        public static readonly bool Trial = false;
#endif
        public static readonly (string key, string name)[] Colors = { ("sari", "Sarı"), ("gri", "Gri tekir"), ("siyah", "Siyah"), ("beyaz", "Beyaz"), ("uclu", "Üç renkli") };
        public static string Pack => Path.Combine(Store.DataDir, "pro", "kedi.fdpro");
        static bool? has; public static bool HasPack => has ??= File.Exists(Pack);
        public static bool Owned => Trial && Settings.Current.ProTrial;
        public static bool CatOn => Owned && Settings.Current.PetKind == "kedi" && HasPack;

        /// <summary>Paketi yerine koyar. Donus: hata metni ya da null.</summary>
        public static string Install(string from)
        {
            try
            {
                using (var z = ZipFile.OpenRead(from))
                    if (Colors.Any(c => z.GetEntry(c.key + ".png") is not { Length: > 0 and < 20_000_000 })) return "Bu dosya kedi paketi değil";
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
                return d.Exists ? d.GetFiles("kedi*.fdpro").OrderByDescending(f => f.LastWriteTime).FirstOrDefault()?.FullName : null;
            }
            catch { return null; }
        }
    }

    /// <summary>Kedinin bir karesi. Sayfa: 8 sutun, 10 satir; kedi sola bakar.</summary>
    sealed class CatView : Image
    {
        public const int Front = 0, Left = 1, Right = 2, Shut = 3, Lick = 4, Yawn = 5, Nap = 6, Walk = 7, Leap = 8, Hang = 9;
        const int CW = 210, CH = 228;
        BitmapSource sheet; readonly Dictionary<int, BitmapSource> cut = new Dictionary<int, BitmapSource>();
        readonly ScaleTransform side = new ScaleTransform(1, 1); int shown = -1;

        public CatView()
        {
            Stretch = Stretch.Uniform; RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = side;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        static BitmapSource Sheet(string color)
        {
            using var z = ZipFile.OpenRead(Pro.Pack);
            using var s = (z.GetEntry(color + ".png") ?? z.GetEntry("sari.png")).Open();
            var m = new MemoryStream(); s.CopyTo(m); m.Position = 0;
            var b = new BitmapImage(); b.BeginInit(); b.CreateOptions = BitmapCreateOptions.PreservePixelFormat; b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = m; b.EndInit(); b.Freeze();
            if (b.PixelWidth < CW * 8 || b.PixelHeight < CH * 10) throw new InvalidDataException("kedi sayfasi kucuk");
            return b;
        }
        static BitmapSource Cut(BitmapSource s, int row, int col) { var c = new CroppedBitmap(s, new Int32Rect(col * CW, row * CH, CW, CH)); c.Freeze(); return c; }

        public bool Load(string color)
        {
            try { sheet = Sheet(color); cut.Clear(); shown = -1; Show(Front, 0); return true; }
            catch (Exception ex) { Program.Log(ex); return false; }
        }
        public void Show(int row, int col, bool right = false)
        {
            if (sheet == null) return;
            double sx = right ? -1 : 1; if (side.ScaleX != sx) side.ScaleX = sx;
            int k = row * 8 + col % 8; if (k == shown) return;
            shown = k; if (!cut.TryGetValue(k, out var b)) cut[k] = b = Cut(sheet, row, col % 8);
            Source = b;
        }

        /// <summary>Magazadaki kucuk resim: sayfayi bellekte tutmaz.</summary>
        public static BitmapSource Thumb(string color)
        {
            try { var c = new CachedBitmap(Cut(Sheet(color), Front, 0), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); c.Freeze(); return c; }
            catch (Exception ex) { Program.Log(ex); return null; }
        }
    }

    /// <summary>Kisisellestirme Merkezi'ndeki Pro Magaza sayfasi.</summary>
    static class ProShop
    {
        static string look; // satin almadan once yalniz burada denenen renk
        static string error;

        public static void Build(StackPanel pane, Action refresh)
        {
            var S = Settings.Current; look ??= S.CatColor;
            void Save() { S.Save(); refresh(); }
            TextBlock White(string s, double size, FontWeight w, byte a = 255)
            {
                var t = Flyout.Text(s, size, null, w); t.Foreground = Theme.Brush(Color.FromArgb(a, 255, 255, 255)); t.TextWrapping = TextWrapping.Wrap; return t;
            }

            // ---- vitrin ----
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(156) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            CatView cat = null;
            if (Pro.HasPack && (cat = new CatView { Height = 170, VerticalAlignment = VerticalAlignment.Bottom }).Load(look))
            {
                g.Children.Add(cat);
                // sirayla butun hareketlerini gosterir
                (int row, int n, int ms)[] film = { (CatView.Front, 16, 170), (CatView.Walk, 24, 90), (CatView.Yawn, 8, 210), (CatView.Lick, 16, 130), (CatView.Left, 8, 170), (CatView.Right, 8, 170), (CatView.Nap, 16, 260) };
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
            sp.Children.Add(White("Dock'unda yaşayan tüylü bir kedi: yürür, uyur, esner, patisini yalar, imlecini kovalar.", 15, Theme.Regular, 215).WithMargin(new Thickness(0, 4, 0, 8)));
            sp.Children.Add(White(Pro.Owned ? "Pro açık" : "50 TL · bir kere öde, hep senin", 17, Theme.Heavy).WithMargin(new Thickness(0, 0, 0, 10)));
            var keys = new WrapPanel(); sp.Children.Add(keys);
            if (!Pro.HasPack)
                keys.Children.Add(Flyout.PrimaryButton("Kedi dosyasını yükle", () =>
                {
                    var f = Pro.Downloaded();
                    if (f == null)
                    {
                        var d = new Microsoft.Win32.OpenFileDialog { Title = "Kedi dosyasını seç", Filter = "Kedi paketi|*.fdpro|Tüm dosyalar|*.*" };
                        if (d.ShowDialog() != true) return; f = d.FileName;
                    }
                    error = Pro.Install(f); refresh();
                }));
            else if (!Pro.Owned)
                keys.Children.Add(Flyout.PrimaryButton("Satın al (denemede bedava)", () => { S.ProTrial = true; S.PetKind = "kedi"; S.CatColor = look; S.Pet = true; Save(); }));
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

            // ---- renk ----
            if (Pro.HasPack)
            {
                var w = new WrapPanel();
                foreach (var (key, name) in Pro.Colors)
                {
                    var c = new StackPanel { Width = 84, Margin = new Thickness(4, 6, 4, 6) };
                    c.Children.Add(new Image { Source = CatView.Thumb(key), Height = 78 });
                    var n = Flyout.Text(name, Theme.Caption, null, key == look ? Theme.Heavy : Theme.Regular); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 4, 0, 0); c.Children.Add(n);
                    var b = Flyout.Clickable(c, () => { look = key; if (Pro.Owned) { S.CatColor = key; S.Save(); } refresh(); }, 16);
                    b.Margin = new Thickness(0, 0, 6, 6); if (key == look) { b.BorderBrush = Theme.Brush(Theme.Accent); b.BorderThickness = new Thickness(2); }
                    System.Windows.Automation.AutomationProperties.SetName(b, name); w.Children.Add(b);
                }
                pane.Children.Add(PersonalizationCenter.BlockEl("Kedinin rengi", Pro.Owned ? "Seçtiğin kedi hemen dock'a gelir" : "Dokun, yukarıda dene. Satın alınca hepsi açılır", w));
            }
            if (Pro.Owned)
                pane.Children.Add(PersonalizationCenter.RowEl("Dock'ta kim gezsin", "Boyunu ve gezmesini Üst Kapsül sayfasından ayarlarsın", Flyout.Segmented(new[] { "Kedi", "Klasik surat" }, S.PetKind == "kedi" ? 0 : 1, i => { S.PetKind = i == 0 ? "kedi" : "klasik"; S.Save(); })));

            // ---- sirada ----
            foreach (var (t, d) in new[] { ("Kedi aksesuarları", "Tasma, atkı ve minik şapka"), ("Pro temalar", "Dock ve kapsül için yeni görünümler"), ("Hareketli duvar kâğıtları", "Kar, yağmur ve kuzey ışıkları") })
                pane.Children.Add(PersonalizationCenter.RowEl(t, d, Flyout.Text("Yakında", Theme.Body, Theme.TextTertiary, Theme.Bold)));
            var not = Flyout.Text("Bu bir deneme sürümü: para çekilmez, hiçbir bilgin istenmez.", Theme.Caption, Theme.TextTertiary); not.TextWrapping = TextWrapping.Wrap; not.Margin = new Thickness(6, 6, 0, 4); pane.Children.Add(not);
        }
    }
}
