using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace FloatingDock
{
    /// <summary>Dock gizliyken ekranin altinda kalan ince cizgi: yerini belli eder, tiklamayi gecirir.</summary>
    class EdgeLine : Window
    {
        const double LineW = 148, LineH = 5, Pad = 4;
        IntPtr hwnd;

        public EdgeLine()
        {
            Title = "FloatingDockLine";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; IsHitTestVisible = false;
            Width = LineW + 2 * Pad; Height = LineH + 2 * Pad;
            Content = new Border
            {
                Margin = new Thickness(Pad), CornerRadius = new CornerRadius(LineH / 2), Background = new SolidColorBrush(Color.FromRgb(0x15, 0x18, 0x1C)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), BorderThickness = new Thickness(0.8)
            };
            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Glass.NoActivate(hwnd);
                Native.SetWindowLongPtr(hwnd, -20, (IntPtr)((long)Native.GetWindowLongPtr(hwnd, -20) | 0x20)); // WS_EX_TRANSPARENT
            };
        }

        public void Set(bool on, Screen s)
        {
            if (on == IsVisible) return;
            if (!on) { Hide(); return; }
            Show();
            Screens.Place(this, s, k => (s.CenterX - Width * k / 2, s.Bounds.bottom - (Height - 1) * k));
        }
    }
}
