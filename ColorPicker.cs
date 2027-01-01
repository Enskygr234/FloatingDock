using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FloatingDock
{
    /// <summary>Renk secici: ekranin donmus goruntusu uzerinde buyutec. Tiklanan noktanin #RRGGBB kodu panoya gider. Esc ya da sag tik vazgecer.</summary>
    sealed class ColorPicker : Window
    {
        static ColorPicker open;
        /// <summary>Secilen renk (arayuz is parcaciginda).</summary>
        public static event Action<Color> Picked;

        public static void Start()
        {
            if (open != null) return;
            try { open = new ColorPicker(); open.Show(); open.Activate(); } catch (Exception ex) { Program.Log(ex); open = null; }
        }

        const int N = 11; // buyutecte gorunen piksel (tek sayi: ortadaki secilir)
        readonly RECT area; readonly BitmapSource shot; readonly byte[] px; readonly int w, h;
        readonly Canvas canvas = new Canvas(); readonly Border lens; readonly Image zoom; readonly Border swatch; readonly TextBlock code;

        ColorPicker()
        {
            GetCursorPos(out var c);
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(MonitorFromPoint(c, 2), ref mi); area = mi.rcMonitor;
            w = area.R - area.L; h = area.B - area.T;
            shot = Capture(area.L, area.T, w, h); px = new byte[w * h * 4]; shot.CopyPixels(px, w * 4, 0);

            Title = Dil.T("Renk seçici"); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Cursor = Cursors.Cross;
            WindowStartupLocation = WindowStartupLocation.Manual; Background = Brushes.Black; FontFamily = Theme.Ui;
            zoom = new Image { Width = 132, Height = 132, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(zoom, BitmapScalingMode.NearestNeighbor);
            swatch = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(6), BorderBrush = Theme.OnDark(90), BorderThickness = new Thickness(1) };
            code = new TextBlock { FontSize = 14, FontWeight = Theme.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            var view = new Grid { Width = 132, Height = 132, Children = { zoom, new Border { Width = 132.0 / N, Height = 132.0 / N, BorderBrush = Brushes.White, BorderThickness = new Thickness(2) } }, Clip = new RectangleGeometry(new Rect(0, 0, 132, 132), 12, 12) };
            var info = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0), Children = { swatch, code } };
            lens = new Border { Background = new SolidColorBrush(Color.FromRgb(0x15, 0x18, 0x1C)), BorderBrush = Theme.OnDark(60), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(8, 8, 8, 9), IsHitTestVisible = false, Child = new StackPanel { Children = { view, info } } };
            canvas.Children.Add(lens);
            Content = new Grid { Children = { new Image { Source = shot, Stretch = Stretch.Fill }, canvas } };

            SourceInitialized += (s, e) => SetWindowPos(new WindowInteropHelper(this).Handle, (IntPtr)(-1), area.L, area.T, w, h, 0x0040);
            Loaded += (s, e) => { Focus(); Follow(); };
            MouseMove += (s, e) => Follow();
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            MouseRightButtonUp += (s, e) => Close();
            Deactivated += (s, e) => { if (IsVisible && !closing) Close(); };
            MouseLeftButtonUp += (s, e) => { var col = At(out _, out _); Close(); try { Clipboard.SetText(Hex(col)); } catch (Exception ex) { Program.Log(ex); return; } Picked?.Invoke(col); };
            Closing += (s, e) => closing = true;
            Closed += (s, e) => open = null;
        }
        bool closing;

        public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        /// <summary>Imlecin altindaki gercek piksel (ekran olcegi ne olursa olsun).</summary>
        Color At(out int x, out int y)
        {
            GetCursorPos(out var p); x = Math.Clamp(p.X - area.L, 0, w - 1); y = Math.Clamp(p.Y - area.T, 0, h - 1);
            int i = (y * w + x) * 4; return Color.FromRgb(px[i + 2], px[i + 1], px[i]);
        }

        void Follow()
        {
            if (w < N || h < N || ActualWidth <= 0) return;
            var c = At(out int x, out int y);
            // kenarda buyutec tasmasin diye cevresi siyah doldurulur
            var tile = new byte[N * N * 4];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int sx = x + i - N / 2, sy = y + j - N / 2, d = (j * N + i) * 4; tile[d + 3] = 255;
                    if (sx >= 0 && sy >= 0 && sx < w && sy < h) Buffer.BlockCopy(px, (sy * w + sx) * 4, tile, d, 3);
                }
            zoom.Source = BitmapSource.Create(N, N, 96, 96, PixelFormats.Bgra32, null, tile, N * 4);
            swatch.Background = new SolidColorBrush(c); code.Text = Hex(c);
            double k = ActualWidth / w, px0 = x * k, py0 = y * k; lens.Measure(new Size(400, 400)); var s = lens.DesiredSize;
            Canvas.SetLeft(lens, px0 + 24 + s.Width > ActualWidth ? px0 - 24 - s.Width : px0 + 24);
            Canvas.SetTop(lens, py0 + 24 + s.Height > ActualHeight ? py0 - 24 - s.Height : py0 + 24);
        }

        internal static BitmapSource Capture(int x, int y, int w, int h)
        {
            IntPtr scr = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(scr), bmp = CreateCompatibleBitmap(scr, w, h), old = SelectObject(mem, bmp);
            try
            {
                BitBlt(mem, 0, 0, w, h, scr, x, y, 0x00CC0020 | 0x40000000);
                SelectObject(mem, old);
                var b = new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Bgr32, null, 0);
                b.Freeze(); return b;
            }
            finally { DeleteObject(bmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, scr); }
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
    }
}
