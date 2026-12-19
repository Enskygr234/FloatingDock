using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace FloatingDock
{
    /// <summary>
    /// Golgeli hap zemini. Golge bir kez resme cizilir; genislik degisince (ikonlar buyurken her karede) yalniz ortasi uzatilir.
    /// WPF'in golge efekti her karede bulanikligi bastan hesapliyordu: buyutmenin en pahali kismi oydu.
    /// </summary>
    sealed class ShadowPill : FrameworkElement
    {
        const double Pad = 44; // golgenin tasma payi
        readonly double radius;
        readonly Brush fill;
        readonly Func<Effect> shadow;
        BitmapSource left, mid, right;
        double madeH = -1, madeK = -1, capW, imgH;

        public ShadowPill(double radius, Brush fill, Func<Effect> shadow) { this.radius = radius; this.fill = fill; this.shadow = shadow; }

        void Make(double h, double k)
        {
            madeH = h; madeK = k;
            int cap = (int)Math.Ceiling((Pad + Math.Min(radius, h / 2) + 40) * k), hp = (int)Math.Ceiling((h + 2 * Pad) * k), wp = 2 * cap + 4;
            double w = wp / k;
            var b = new Border { Width = w - 2 * Pad, Height = h, CornerRadius = new CornerRadius(radius), Background = fill, Effect = shadow() };
            var host = new Canvas { Width = w, Height = hp / k };
            Canvas.SetLeft(b, Pad); Canvas.SetTop(b, Pad); host.Children.Add(b);
            host.Measure(new Size(w, hp / k)); host.Arrange(new Rect(0, 0, w, hp / k)); host.UpdateLayout();
            var rtb = new RenderTargetBitmap(wp, hp, 96 * k, 96 * k, PixelFormats.Pbgra32);
            rtb.Render(host);
            BitmapSource Cut(int x, int cw) { var c = new WriteableBitmap(new CroppedBitmap(rtb, new Int32Rect(x, 0, cw, hp))); c.Freeze(); return c; }
            left = Cut(0, cap); mid = Cut(cap, 4); right = Cut(wp - cap, cap);
            capW = cap / k; imgH = hp / k;
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            double k = VisualTreeHelper.GetDpi(this).DpiScaleX;
            if (Math.Abs(h - madeH) > 0.01 || k != madeK) Make(h, k);
            double x0 = -Pad, x1 = x0 + capW, x3 = w + Pad, x2 = x3 - capW;
            if (x2 < x1) { d.DrawRoundedRectangle(fill, null, new Rect(0, 0, w, h), radius, radius); return; } // cok dar: golgesiz
            var g = new GuidelineSet(new[] { x0, x1, x2, x3 }, new[] { -Pad, imgH - Pad }); g.Freeze(); // parcalar piksele otursun, arada cizgi kalmasin
            d.PushGuidelineSet(g);
            d.DrawImage(left, new Rect(x0, -Pad, capW, imgH));
            if (x2 > x1) d.DrawImage(mid, new Rect(x1, -Pad, x2 - x1, imgH));
            d.DrawImage(right, new Rect(x2, -Pad, capW, imgH));
            d.Pop();
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); InvalidateVisual(); }
    }
}
