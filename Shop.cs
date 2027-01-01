using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 Magaza: hazir tema koleksiyonlari. Hepsi programin icinde gelir, internete baglanmaz ve ucretsizdir.
    /// Alinan tema dock, kapsul, surat ve panellere "own:m-kimlik" anahtariyla islenir (OwnThemes.Find buradan bulur).
    /// </summary>
    static class Shop
    {
        public sealed record Item(string Id, string Group, string Name, string Desc, int H1, int H2, int Sat, string Orn, string Drift, string Wall, string Effect)
        {
            public string Key => "own:" + Prefix + Id;
            public OwnTheme Theme { get; } = new OwnTheme { Id = Prefix + Id, Name = Name, H1 = H1, H2 = H2, Sat = Sat, Orn = Orn, Drift = Drift };
        }
        public const string Prefix = "m-";

        public static readonly (string key, string name)[] Groups =
        {
            ("kis", Dil.T("Kış", "Winter")), ("tatli", Dil.T("Tatlı", "Sweet")), ("gece", Dil.T("Gece", "Night")), ("oyun", Dil.T("Oyuncu", "Gamer")), ("doga", Dil.T("Doğa", "Nature")), ("muzik", Dil.T("Müzik", "Music")),
        };

        public static readonly Item[] Items =
        {
            new("kar-kuresi", "kis", Dil.T("Kar Küresi", "Snow Globe"), Dil.T("Salla, kar yağsın", "Shake it and let it snow"), 205, 225, 72, "snow", "snow", "dag-evi", "kar"),
            new("buz-kristali", "kis", Dil.T("Buz Kristali", "Ice Crystal"), Dil.T("Soğuk, parlak, keskin", "Cold, bright and sharp"), 188, 212, 90, "gem", "snow", "arctic-blue", "kar"),
            new("kutup-gecesi", "kis", Dil.T("Kutup Gecesi", "Polar Night"), Dil.T("Yeşil ışıklar göğü sarar", "Green lights fill the sky"), 158, 262, 78, "night", "night", "midnight-purple", "yildiz"),
            new("sicak-cikolata", "kis", Dil.T("Sıcak Çikolata", "Hot Chocolate"), Dil.T("Battaniye altı kadar sıcak", "As warm as a blanket"), 24, 14, 52, "heart", "snow", "dag-evi", "kar"),
            new("cam-kokusu", "kis", Dil.T("Çam Kokusu", "Pine Woods"), Dil.T("Karlı ormanda yürüyüş", "A walk in the snowy woods"), 150, 168, 46, "pine", "snow", "gol-evi", "kar"),

            new("pamuk-seker", "tatli", Dil.T("Pamuk Şeker", "Cotton Candy"), Dil.T("Lunaparktan kalma", "Straight from the fair"), 322, 212, 88, "cloud", "candy", "pembe-bulutlar", "bulut"),
            new("cilekli-sut", "tatli", Dil.T("Çilekli Süt", "Strawberry Milk"), Dil.T("Açık pembe, bol köpük", "Pale pink with lots of foam"), 348, 20, 74, "berry", "berry", "sakura-dali", "kalp"),
            new("limonata", "tatli", Dil.T("Limonata", "Lemonade"), Dil.T("Yaz günü gibi ferah", "Fresh as a summer day"), 54, 88, 84, "meadow", "meadow", "bulut-denizi", ""),
            new("mantar-evi", "tatli", Dil.T("Mantar Evi", "Mushroom House"), Dil.T("Ormandaki küçük kapı", "A tiny door in the forest"), 6, 32, 66, "mushroom", "clover", "gol-evi", "ates"),
            new("pati-izi", "tatli", Dil.T("Pati İzi", "Paw Prints"), Dil.T("Klavyede gezen biri var", "Someone walked on the keyboard"), 28, 340, 50, "paw", "berry", "pembe-bulutlar", ""),
            new("kurdele", "tatli", Dil.T("Kurdele", "Ribbon"), Dil.T("Hediye paketi gibi", "Wrapped like a gift"), 338, 282, 82, "bow", "sakura", "sakura-dali", "sakura"),

            new("saturn", "gece", Dil.T("Satürn", "Saturn"), Dil.T("Halkaların üstünde bir tur", "A lap around the rings"), 268, 296, 76, "planet", "night", "samanyolu", "yildiz"),
            new("gece-yarisi", "gece", Dil.T("Gece Yarısı", "Midnight"), Dil.T("Lacivert ve sessiz", "Navy and quiet"), 228, 246, 62, "night", "night", "winter-night", "yildiz"),
            new("ates-bocegi", "gece", Dil.T("Ateş Böceği", "Firefly"), Dil.T("Karanlıkta küçük ışıklar", "Little lights in the dark"), 62, 132, 58, "clover", "ember", "gol-evi", "ates"),
            new("mor-sis", "gece", Dil.T("Mor Sis", "Purple Haze"), Dil.T("Bulutların içinden", "From inside the clouds"), 282, 318, 70, "cloud", "cloud", "midnight-purple", "bulut"),
            new("dolunay", "gece", Dil.T("Dolunay", "Full Moon"), Dil.T("Gümüş ışık, koyu dağlar", "Silver light, dark mountains"), 218, 42, 34, "night", "snow", "dag-evi", ""),

            new("neon-arena", "oyun", Dil.T("Neon Arena", "Neon Arena"), Dil.T("Hazır mısın? Başla!", "Ready? Go!"), 312, 190, 100, "pad", "night", "cyber-winter", ""),
            new("elmas-madeni", "oyun", Dil.T("Elmas Madeni", "Diamond Mine"), Dil.T("Kazmaya devam", "Keep digging"), 184, 200, 80, "gem", "ember", "derin-mavi", ""),
            new("yildirim", "oyun", Dil.T("Yıldırım", "Lightning"), Dil.T("Hızlı oynayanlara", "For fast players"), 48, 228, 86, "bolt", "night", "cyber-winter", "yagmur"),
            new("kraliyet", "oyun", Dil.T("Kraliyet", "Royal"), Dil.T("Taç sende", "You wear the crown"), 274, 44, 78, "crown", "night", "midnight-purple", ""),
            new("ates-ejderi", "oyun", Dil.T("Ateş Ejderi", "Fire Drake"), Dil.T("Közden doğan renkler", "Colors born from embers"), 14, 350, 92, "flame", "ember", "pure-minimal", "ates"),

            new("yonca", "doga", Dil.T("Yonca", "Clover"), Dil.T("Dördüncü yaprağı ara", "Look for the fourth leaf"), 128, 98, 62, "clover", "clover", "bulut-denizi", ""),
            new("mercan", "doga", Dil.T("Mercan Kayalığı", "Coral Reef"), Dil.T("Balıkların mahallesi", "Where the fish live"), 12, 178, 80, "ocean", "ocean", "derin-mavi", "baloncuk"),
            new("lavanta", "doga", Dil.T("Lavanta Tarlası", "Lavender Field"), Dil.T("Mor tarlalar, hafif rüzgâr", "Purple fields, a light wind"), 262, 282, 60, "meadow", "sakura", "pembe-bulutlar", ""),
            new("gun-batimi", "doga", Dil.T("Gün Batımı", "Golden Hour"), Dil.T("Günün en güzel saati", "The best hour of the day"), 30, 332, 86, "autumn", "autumn", "bulut-denizi", "sonbahar"),
            new("yagmur", "doga", Dil.T("Yağmur Sesi", "Sound of Rain"), Dil.T("Cam kenarı, sıcak çay", "A window seat and hot tea"), 204, 222, 40, "cloud", "ocean", "yagmurlu-cam", "yagmur"),
            new("kamp-atesi", "doga", Dil.T("Kamp Ateşi", "Campfire"), Dil.T("Çıtırtısı eksik", "Only the crackle is missing"), 26, 8, 70, "flame", "ember", "gol-evi", "ates"),

            new("lo-fi", "muzik", Dil.T("Lo-fi Gece", "Lo-fi Night"), Dil.T("Ders çalışırken açık kalsın", "Leave it on while you study"), 246, 330, 46, "note", "note", "kod-odasi", "yagmur"),
            new("plak", "muzik", Dil.T("Eski Plak", "Old Record"), Dil.T("Cızırtılı ve sıcak", "Crackly and warm"), 34, 18, 44, "note", "autumn", "pure-minimal", ""),
            new("synthwave", "muzik", Dil.T("Synthwave", "Synthwave"), Dil.T("1985'ten bir otoban", "A highway from 1985"), 318, 256, 98, "note", "night", "cyber-winter", ""),
        };

        public static Item Find(string id) => id != null && id.StartsWith(Prefix, StringComparison.Ordinal) ? Items.FirstOrDefault(i => i.Id == id[Prefix.Length..]) : null;
        public static bool Owned(Item i) => Settings.Current.ShopOwned.Contains(i.Id);
        public static IEnumerable<Item> Mine => Items.Where(Owned);
        /// <summary>Her hafta baska tema one cikar; internete sorulmaz, takvimden hesaplanir.</summary>
        public static Item Featured { get { var d = DateTime.Today; return Items[(d.Year * 53 + ISOWeek.GetWeekOfYear(d)) * 7 % Items.Length]; } }
    }

    partial class PersonalizationCenter
    {
        string shopTab = "hepsi"; bool shopWall = true, shopBusy;
        /// <summary>Magazada ilk degisiklikten onceki gorunum: tek tikla geri donulur.</summary>
        static (string look, string top, string palette, string accent, string live, string wall)? shopBefore;

        void BuildShop()
        {
            var say = T("", Theme.Caption, Theme.TextSecondary); say.TextWrapping = TextWrapping.Wrap; say.Margin = new Thickness(6, 2, 0, 6);
            bool dark = Theme.PreviewColors(S.Theme, S.Palette, S.Accent).dark;

            void Remember() => shopBefore ??= (S.DockLook, S.TopStyle, S.Palette, S.Accent, S.LiveWall, Wallpapers.Selected(LivePreview.PrimaryMonitor));
            async Task Wear(string look, string top, string palette, string accent, string wall, string effect)
            {
                if (shopBusy) return; shopBusy = true;
                try
                {
                    Remember(); S.DockLook = look; S.TopStyle = top; S.Palette = palette; S.Accent = accent; Changed(true, true);
                    if (shopWall && wall != null)
                    {
                        say.Text = Dil.T("Hazırlanıyor…");
                        var err = await Wallpapers.ApplyAsync(wall, null, "fill"); if (err != null) { say.Text = err; return; }
                        S.LiveWall = effect ?? ""; Changed(false, true);
                    }
                }
                finally { shopBusy = false; }
                if (current == "magaza") Redraw();
            }
            void Take(Shop.Item i)
            {
                if (!Shop.Owned(i)) S.ShopOwned.Add(i.Id);
                var (p, a) = OwnThemes.Nearest(i.Theme); _ = Wear(i.Key, i.Key, p, a, i.Wall, i.Effect);
            }

            // ---- haftanin temasi ----
            var f = Shop.Featured; bool fOn = DockLook.Now == f.Key;
            var hero = new Grid { Height = 176, ClipToBounds = true };
            hero.SizeChanged += (s, e) => hero.Clip = new RectangleGeometry(new Rect(e.NewSize), Theme.RadiusLg, Theme.RadiusLg);
            hero.Children.Add(new Image { Source = Wallpapers.Thumbnail(f.Wall, 900), Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            hero.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(215, 8, 11, 20), Color.FromArgb(30, 8, 11, 20), 0) });
            var ht = new StackPanel { Margin = new Thickness(20, 16, 20, 16), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 250 };
            TextBlock White(string s, double size, FontWeight w, double op) => new TextBlock { Text = s, FontFamily = Theme.Ui, FontSize = size, FontWeight = w, Foreground = Brushes.White, Opacity = op, TextWrapping = TextWrapping.Wrap };
            ht.Children.Add(White(Dil.T("Haftanın teması", "Theme of the week"), 12.5, Theme.Regular, .8)); ht.Children.Add(White(f.Name, 25, Theme.Heavy, 1)); ht.Children.Add(White(f.Desc, 13.5, Theme.Regular, .88));
            var hb = Flyout.PrimaryButton(fOn ? Dil.T("Kullanılıyor", "In use") : Shop.Owned(f) ? Dil.T("Kullan", "Use") : Dil.T("Ücretsiz al", "Get for free"), () => { if (!fOn) Take(f); });
            hb.HorizontalAlignment = HorizontalAlignment.Left; hb.Margin = new Thickness(0, 12, 0, 0); ht.Children.Add(hb); hero.Children.Add(ht);
            var hs = new Border { Width = 190, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0), CornerRadius = new CornerRadius(Theme.RadiusMd), BorderThickness = new Thickness(1.5), BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), Child = ShopSample(f.Key, f.Key, f.Wall, dark) };
            hero.Children.Add(hs); hero.SizeChanged += (s, e) => hs.Visibility = e.NewSize.Width < 440 ? Visibility.Collapsed : Visibility.Visible;
            hero.Margin = new Thickness(0, 0, 0, 12); pane.Children.Add(hero);

            // ---- raflar ----
            int capsules = CapsuleStyle.All.Count(a => !OwnThemes.Is(a.key));
            var tabs = new List<(string key, string name)> { ("hepsi", Dil.T("Yeni temalar", "New themes") + "  " + Shop.Items.Length) }; tabs.AddRange(Shop.Groups);
            tabs.Add(("takim", Dil.T("Takımlar", "Sets") + "  " + Sets.Length)); tabs.Add(("canli", Dil.T("Hareketli duvarlar", "Live wallpapers") + "  " + LiveWall.Sets.Length)); tabs.Add(("kapsul", Dil.T("Kapsüller", "Capsules") + "  " + capsules));
            int mine = Shop.Mine.Count(); tabs.Add(("alinan", Dil.T("Aldıkların", "Yours") + "  " + mine));
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var (key, name) in tabs)
            {
                var k = key; bool on = shopTab == k; var t = T(name, Theme.Body, Theme.TextPrimary, on ? Theme.Bold : Theme.Regular); t.Margin = new Thickness(13, 7, 13, 7);
                var b = Flyout.Clickable(t, () => { shopTab = k; Redraw(); }, Theme.RadiusMd, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 0, 7, 7);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.T("Raf: ", "Shelf: ") + name + (on ? Dil.T(", seçili") : "")); chips.Children.Add(b);
            }
            pane.Children.Add(chips);

            var wrap = new WrapPanel();
            void Card(UIElement pic, string name, string desc, string state, bool on, Action click, Action drop = null)
            {
                var c = new StackPanel { Width = 170, Margin = new Thickness(7) }; c.Children.Add(pic);
                var nm = T(name, Theme.Body, Theme.TextPrimary, Theme.Bold); nm.Margin = new Thickness(4, 7, 0, 0); nm.TextTrimming = TextTrimming.CharacterEllipsis; c.Children.Add(nm);
                if (desc != null) { var d = T(desc, Theme.Caption, Theme.TextTertiary); d.Margin = new Thickness(4, 0, 0, 0); d.TextTrimming = TextTrimming.CharacterEllipsis; c.Children.Add(d); }
                var foot = new Grid { Margin = new Thickness(4, 7, 0, 1), Height = 26 };
                var pill = new Border { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(13), Padding = new Thickness(11, 3, 11, 4), Background = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.SurfaceHover), Child = new TextBlock { Text = state, FontFamily = Theme.Ui, FontSize = 12, FontWeight = Theme.Bold, Foreground = on ? Theme.Brush(Theme.OnAccent) : Theme.Fg() } };
                foot.Children.Add(pill);
                if (drop != null) { var x = Flyout.IconButton("\uE74D", Dil.F("Kaldır: {0}", name), drop, 26, 12); x.HorizontalAlignment = HorizontalAlignment.Right; foot.Children.Add(x); }
                c.Children.Add(foot);
                var b = Flyout.Clickable(c, () => { if (!on) click(); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(0, 3, 7, 6);
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.T("Mağaza: ", "Shop: ") + name + ", " + state); wrap.Children.Add(b);
            }
            string free = Dil.T("Ücretsiz", "Free"), use = Dil.T("Kullan", "Use"), now = Dil.T("Kullanılıyor", "In use");
            string here = Wallpapers.Selected(LivePreview.PrimaryMonitor);
            switch (shopTab)
            {
                case "takim":
                    foreach (var x in Sets)
                    {
                        var z = x; bool on = DockLook.Now == z.look && CapsuleStyle.Now == z.top && S.Palette == z.palette && S.Accent == z.accent;
                        Card(LookSample(z.look, dark, z.top), z.name, null, on ? now : use, on, () => _ = Wear(z.look, z.top, z.palette, z.accent, null, null));
                    }
                    break;
                case "canli":
                    foreach (var x in LiveWall.Sets)
                    {
                        var z = x; bool on = LiveWall.Now == z.effect && here == z.wall;
                        var g = new Grid { Height = 104, ClipToBounds = true, Clip = new RectangleGeometry(new Rect(0, 0, 170, 104), 11, 11) }; g.Children.Add(new Image { Source = Wallpapers.Thumbnail(z.wall), Stretch = Stretch.UniformToFill }); g.Children.Add(new LiveScene(z.effect, 45, 21));
                        Card(g, z.name, null, on ? now : use, on, async () =>
                        {
                            if (shopBusy) return; shopBusy = true;
                            try { Remember(); say.Text = Dil.T("Hazırlanıyor…"); var err = await Wallpapers.ApplyAsync(z.wall, null, "fill"); if (err != null) { say.Text = err; return; } S.LiveWall = z.effect; Changed(false, true); }
                            finally { shopBusy = false; }
                            if (current == "magaza") Redraw();
                        });
                    }
                    break;
                case "kapsul":
                    foreach (var x in CapsuleStyle.All.Where(a => !OwnThemes.Is(a.key)))
                    {
                        var z = x; bool on = CapsuleStyle.Now == z.key;
                        var g = new Grid { Height = 62, ClipToBounds = true }; g.Children.Add(new Border { CornerRadius = new CornerRadius(Theme.RadiusMd), Background = new LinearGradientBrush(dark ? Color.FromRgb(0x1C, 0x25, 0x3D) : Color.FromRgb(0xB9, 0xCF, 0xE6), dark ? Color.FromRgb(0x31, 0x2C, 0x55) : Color.FromRgb(0xDC, 0xD3, 0xEC), 40) });
                        g.Children.Add(new Viewbox { Child = CapsuleStyle.Sample(z.key, 2), MaxHeight = 30, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(8), IsHitTestVisible = false });
                        Card(g, z.name, z.desc, on ? now : use, on, () => { Remember(); if (z.key == "newyear" && S.TopStyle != "newyear") S.TopStyleBefore = S.TopStyle; S.TopStyle = z.key; Changed(false, true); Redraw(); });
                    }
                    break;
                default:
                    foreach (var x in shopTab == "alinan" ? Shop.Mine : Shop.Items.Where(i => shopTab == "hepsi" || i.Group == shopTab))
                    {
                        var i = x; bool on = DockLook.Now == i.Key, has = Shop.Owned(i);
                        Card(ShopSample(i.Key, i.Key, i.Wall, dark), i.Name, i.Desc, on ? now : has ? use : free, on, () => Take(i), shopTab != "alinan" ? null : () =>
                        {
                            S.ShopOwned.Remove(i.Id); if (S.DockLook == i.Key) S.DockLook = "plain"; if (S.TopStyle == i.Key) S.TopStyle = "classic"; Changed(false, true); Redraw();
                        });
                    }
                    if (shopTab == "alinan" && mine == 0) Note(Dil.T("Henüz bir şey almadın. Bir temaya bas, buraya gelsin.", "You haven't taken anything yet. Click a theme and it shows up here."));
                    break;
            }
            pane.Children.Add(wrap); pane.Children.Add(say);
            if (shopTab != "takim" && shopTab != "canli" && shopTab != "kapsul") Row(Dil.T("Duvar kâğıdı da değişsin", "Change the wallpaper too"), Dil.T("Kapalıyken yalnız dock, kapsül ve renkler değişir", "When off, only the dock, capsule and colors change"), Tog(Dil.T("Duvar kâğıdı da değişsin", "Change the wallpaper too"), shopWall, v => shopWall = v));
            if (shopBefore is { } w)
                pane.Children.Add(Buttons(Flyout.SecondaryButton(Dil.T("Önceki görünüme dön", "Back to the previous look"), async () =>
                {
                    if (shopBusy) return; shopBusy = true;
                    try
                    {
                        shopBefore = null; S.DockLook = w.look; S.TopStyle = w.top; S.Palette = w.palette; S.Accent = w.accent; S.LiveWall = w.live; Changed(true, true);
                        if (Wallpapers.Selected(LivePreview.PrimaryMonitor) != w.wall) { if (string.IsNullOrEmpty(w.wall)) Wallpapers.Restore(); else await Wallpapers.ApplyAsync(w.wall, null, "fill"); }
                    }
                    finally { shopBusy = false; }
                    if (current == "magaza") Redraw();
                })));
            Note(Dil.T("Mağazadaki her şey ücretsiz ve programın içinde gelir, internet gerekmez. Beğendiğin temayı Kendi Teman sayfasında değiştirip kendine göre kaydedebilirsin.", "Everything in the shop is free and comes with the app, no internet needed. You can change a theme you like on the Your Own Theme page and save your own version."));
        }

        /// <summary>Duvar kagidinin ustunde temanin dock'u ve kapsulu.</summary>
        static UIElement ShopSample(string look, string top, string wall, bool dark)
        {
            var g = (Grid)LookSample(look, dark, top);
            if (Wallpapers.Thumbnail(wall) is { } src && g.Children[0] is Border b) b.Background = new ImageBrush(src) { Stretch = Stretch.UniformToFill };
            return g;
        }
    }
}
