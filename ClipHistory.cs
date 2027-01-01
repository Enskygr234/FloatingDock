using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FloatingDock
{
    sealed class ClipItem
    {
        public string Text; public DateTime Time; public bool Pinned;
        /// <summary>Panelde gorunen kucuk resim. Asil resim PNG olarak durur: 4K bir goruntu 33 MB yerine 1-3 MB tutar.</summary>
        public BitmapSource Image; public byte[] Png; public int W, H;

        /// <summary>Arka planda sikistir, sonra buyuk resmi birak.</summary>
        public void Shrink()
        {
            var full = Image; W = full.PixelWidth; H = full.PixelHeight;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(full));
                    using var ms = new System.IO.MemoryStream(); enc.Save(ms); var png = ms.ToArray();
                    double k = Math.Min(1, 720.0 / Math.Max(W, H));
                    var small = new WriteableBitmap(k < 1 ? new TransformedBitmap(full, new ScaleTransform(k, k)) : full); small.Freeze();
                    Png = png; Image = small;
                }
                catch (Exception ex) { Program.Log(ex); }
            });
        }
        public BitmapSource Full()
        {
            if (Png == null) return Image;
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new System.IO.MemoryStream(Png); b.EndInit(); b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// Pano gecmisi: son kopyalanan yazi ve resimler. Yalniz bellekte durur, diske yazilmaz, FloatingDock kapaninca silinir.
    /// Parola yoneticilerinin "gecmise alma" diye isaretledigi kopyalar hic alinmaz.
    /// </summary>
    static class ClipHistory
    {
        const int Max = 30, MaxText = 200_000;
        static readonly List<ClipItem> items = new List<ClipItem>();
        public static IReadOnlyList<ClipItem> Items => items;
        public static event Action Changed;
        static HwndSource window;

        public static void Start()
        {
            if (window != null) return;
            var p = new HwndSourceParameters("FloatingDockClipHistory") { ParentWindow = (IntPtr)(-3), Width = 0, Height = 0, WindowStyle = 0, ExtendedWindowStyle = 0x08000000 };
            window = new HwndSource(p);
            window.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                // kopyalayan uygulama panoyu hemen birakmayabilir: kisa bir sure sonra oku
                if (msg == 0x031D && Settings.Current.ClipHistory) window.Dispatcher.BeginInvoke(new Action(Read), DispatcherPriority.Background);
                return IntPtr.Zero;
            });
            AddClipboardFormatListener(window.Handle);
        }

        static void Read()
        {
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    var d = Clipboard.GetDataObject();
                    if (d == null || Secret(d)) return;
                    if (d.GetDataPresent(DataFormats.UnicodeText))
                    {
                        if (d.GetData(DataFormats.UnicodeText) is string t && t.Trim().Length > 0 && t.Length <= MaxText) Add(new ClipItem { Text = t, Time = DateTime.Now });
                    }
                    else if (Clipboard.ContainsImage() && Clipboard.GetImage() is BitmapSource b && b.PixelWidth * (long)b.PixelHeight <= 16_000_000)
                    {
                        // Windows panosundan gelen resimde saydamlik guvenilmez: duz renge cevir
                        var f = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0);
                        var copy = new WriteableBitmap(f); copy.Freeze();
                        Add(new ClipItem { Image = copy, W = copy.PixelWidth, H = copy.PixelHeight, Time = DateTime.Now });
                    }
                    return;
                }
                catch (COMException) { Thread.Sleep(40); }
                catch (Exception ex) { Program.Log(ex); return; }
            }
        }

        public static bool Secret(IDataObject d)
        {
            if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return true;
            return d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is System.IO.MemoryStream m && m.Length >= 1 && m.ToArray()[0] == 0;
        }

        static void Add(ClipItem n)
        {
            if (n.Text != null)
            {
                var old = items.FirstOrDefault(i => i.Text == n.Text);
                if (old != null) { n.Pinned = old.Pinned; items.Remove(old); }
            }
            else if (items.Count > 0 && items[0].Image != null && items[0].W == n.W && items[0].H == n.H && (DateTime.Now - items[0].Time).TotalSeconds < 2) return; // ayni kopya iki kez bildirilir
            items.Insert(0, n);
            if (n.Image != null) n.Shrink();
            // resimler yer kaplar: en cok 6 tane; toplam 30 (sabitlenenler kalir)
            foreach (var x in items.Where(i => i.Image != null && !i.Pinned).Skip(6).Concat(items.Where(i => !i.Pinned).Skip(Max)).Distinct().ToList()) items.Remove(x);
            Changed?.Invoke();
        }

        public static void Remove(ClipItem i) { items.Remove(i); Changed?.Invoke(); }
        public static void Clear() { items.RemoveAll(i => !i.Pinned); Changed?.Invoke(); }
        public static void Wipe() { items.Clear(); Changed?.Invoke(); }
        public static void TogglePin(ClipItem i) { i.Pinned = !i.Pinned; Changed?.Invoke(); }

        public static bool Copy(ClipItem i)
        {
            try { if (i.Text != null) Clipboard.SetText(i.Text); else Clipboard.SetImage(i.Full()); return true; }
            catch (Exception ex) { Program.Log(ex); return false; }
        }

        public static void Demo()
        {
            items.Clear();
            void T(string t, int min) => items.Add(new ClipItem { Text = t, Time = DateTime.Now.AddMinutes(-min) });
            T(Dil.T("Toplantı yarın 14.00'te, linki akşam atarım"), 1);
            T("https://enskygr234.github.io", 6);
            items.Add(new ClipItem { Image = Wallpapers.Render("winter-night", 640, 360), W = 640, H = 360, Time = DateTime.Now.AddMinutes(-9) });
            T("dotnet build -c Release", 22); items[3].Pinned = true;
            T(Dil.T("Cuma günü alınacaklar:\nsüt, ekmek, yumurta"), 48);
        }

        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    }

    /// <summary>Dock'taki pano dugmesinin paneli: tikla -> kopyalanir ve az once calistigin pencereye yapisir.</summary>
    class ClipFlyout : Flyout
    {
        readonly StackPanel list = new StackPanel();
        readonly TextBox search = new TextBox();
        readonly TextBlock hint = Text(Dil.T("Panoda ara"), Theme.Body, Theme.TextTertiary);
        IntPtr target;

        public ClipFlyout() : base("FloatingDockClips")
        {
            Width = 380;
            var root = new StackPanel();
            var head = new Grid { Margin = new Thickness(2, 0, 0, 10) };
            head.Children.Add(SectionTitle(Dil.T("Pano geçmişi")));
            var clear = IconButton("\uE74D", Dil.T("Geçmişi temizle (sabitlenenler kalır)"), ClipHistory.Clear, 30, 13);
            clear.HorizontalAlignment = HorizontalAlignment.Right; head.Children.Add(clear);
            root.Children.Add(head);
            search.FontSize = Theme.Body; search.FontFamily = Theme.Ui; search.Foreground = Theme.Fg(); search.CaretBrush = Theme.Fg(); search.Background = Brushes.Transparent; search.BorderThickness = new Thickness(0);
            System.Windows.Automation.AutomationProperties.SetName(search, Dil.T("Pano geçmişinde ara"));
            search.TextChanged += (s, e) => Render();
            hint.IsHitTestVisible = false; hint.Margin = new Thickness(3, 0, 0, 0);
            var box = new Grid(); box.Children.Add(search); box.Children.Add(hint);
            root.Children.Add(new Border { CornerRadius = new CornerRadius(Theme.RadiusMd), Background = Theme.Brush(Theme.Field), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 10), Child = box });
            root.Children.Add(new ScrollViewer { Content = list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, PanningMode = PanningMode.VerticalOnly, Focusable = false });
            SetBody(root);
            ClipHistory.Changed += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible) Render(); }));
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter) return;
                var first = Shown().FirstOrDefault();
                if (first != null && search.IsKeyboardFocused) { e.Handled = true; Paste(first); }
            };
        }

        protected override void OnOpening()
        {
            // panel odagi almadan once yazilan pencere: yapistirma oraya gider
            var fg = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(fg, out uint pid);
            target = pid == (uint)Environment.ProcessId ? IntPtr.Zero : fg;
            search.Text = "";
            Render();
            Dispatcher.BeginInvoke(new Action(() => Keyboard.Focus(search)), DispatcherPriority.Input);
        }

        IEnumerable<ClipItem> Shown()
        {
            var q = search.Text.Trim();
            return ClipHistory.Items.Where(i => q.Length == 0 || i.Text != null && i.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderByDescending(i => i.Pinned);
        }

        void Render()
        {
            hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            list.Children.Clear();
            foreach (var i in Shown()) list.Children.Add(Item(i));
            if (list.Children.Count > 0) return;
            var t = Text(!Settings.Current.ClipHistory ? Dil.T("Pano geçmişi kapalı. Ayarlar → Dock Ayarları'ndan açabilirsin.")
                : search.Text.Length > 0 ? Dil.T("Bunu içeren bir kopya yok.") : Dil.T("Kopyaladığın yazı ve resimler burada birikir. Tıklayınca yazdığın yere yapışır."), Theme.Body, Theme.TextTertiary);
            t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(4, 6, 4, 10);
            list.Children.Add(t);
        }

        UIElement Item(ClipItem i)
        {
            var g = new Grid { Margin = new Thickness(12, 9, 8, 9) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel();
            if (i.Image != null)
            {
                var im = new Image { Source = i.Image, MaxHeight = 110, HorizontalAlignment = HorizontalAlignment.Left, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                sp.Children.Add(im);
            }
            else
            {
                var shortText = i.Text.Trim(); if (shortText.Length > 300) shortText = shortText[..300] + "…";
                var t = Text(shortText, Theme.Body, Theme.TextPrimary);
                t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 58;
                sp.Children.Add(t);
            }
            var when = Text((i.Image != null ? i.W + "×" + i.H + " · " : "") + Hub.Ago(i.Time), Theme.Caption, Theme.TextTertiary);
            when.Margin = new Thickness(0, 3, 0, 0); sp.Children.Add(when);
            g.Children.Add(sp);
            var pin = IconButton(i.Pinned ? "\uE77A" : "\uE718", i.Pinned ? Dil.T("Sabitlemeyi kaldır") : Dil.T("Sabitle"), () => ClipHistory.TogglePin(i), 30, 13);
            pin.VerticalAlignment = VerticalAlignment.Top; pin.Opacity = i.Pinned ? 1 : 0.6;
            Grid.SetColumn(pin, 1); g.Children.Add(pin);
            var b = Clickable(g, () => Paste(i), Theme.RadiusLg, Theme.SurfaceIdle);
            b.Margin = new Thickness(0, 0, 0, 6);
            System.Windows.Automation.AutomationProperties.SetName(b, i.Text != null ? Dil.F("Yapıştır: {0}", i.Text.Length > 60 ? i.Text[..60] : i.Text) : Dil.T("Resmi yapıştır"));
            var m = new ContextMenu();
            void Add(string h, Action a) { var it = new MenuItem { Header = h }; it.Click += (s, e) => a(); m.Items.Add(it); }
            Add(Dil.T("Yalnız kopyala"), () => { ClipHistory.Copy(i); HideFlyout(); });
            Add(i.Pinned ? Dil.T("Sabitlemeyi kaldır") : Dil.T("Sabitle"), () => ClipHistory.TogglePin(i));
            Add(Dil.T("Geçmişten sil"), () => ClipHistory.Remove(i));
            b.ContextMenu = m;
            return b;
        }

        void Paste(ClipItem i)
        {
            if (!ClipHistory.Copy(i)) return;
            var to = target;
            HideFlyout();
            if (to == IntPtr.Zero || !Native.IsWindowVisible(to)) return;
            Native.SetForegroundWindow(to);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                // odak beklenen pencereye donmediyse tus gonderme: yanlis yere yapismasin (yazi panoda hazir)
                if (Native.GetForegroundWindow() != to) return;
                foreach (var (k, up) in new[] { ((byte)0x11, 0u), ((byte)0x56, 0u), ((byte)0x56, 2u), ((byte)0x11, 2u) }) Native.keybd_event(k, 0, up, UIntPtr.Zero);
            };
            t.Start();
        }
    }
}
