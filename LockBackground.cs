using System;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>Guvenlik kilidinin arka plani: "" duz koyu | "desktop" masaustundeki resim | duvar kagidi kimligi.</summary>
    static class LockBackground
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint action, uint size, StringBuilder path, uint flags);

        public static string Name(string id) => id == "" ? Dil.T("Düz") : id == "desktop" ? Dil.T("Masaüstüm") : Wallpapers.NameOf(id);

        static BitmapSource Read(string id, int w, int h)
        {
            if (id == "desktop")
            {
                var sb = new StringBuilder(520);
                return SystemParametersInfo(0x73, (uint)sb.Capacity, sb, 0) && sb.Length > 0 ? Wallpapers.LoadImage(sb.ToString(), w) : null;
            }
            return Wallpapers.IsCustom(id) ? Wallpapers.LoadImage(Wallpapers.CustomPath(id), w) : Wallpapers.Render(id, w, h);
        }

        /// <summary>Resmi arka planda hazirlar: kilit hemen kapansin, resim ardindan belirsin. Olmazsa null (duz renk kalir).</summary>
        public static void Load(string id, int w, int h, Action<BitmapSource> done)
        {
            if (string.IsNullOrEmpty(id)) { done(null); return; }
            var ui = Dispatcher.CurrentDispatcher;
            var t = new Thread(() =>
            {
                BitmapSource b = null;
                try { b = Read(id, w, h); } catch (Exception ex) { Program.Log(ex); }
                ui.BeginInvoke(new Action(() => done(b)));
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        /// <summary>Ekrani dolduran resim; bulaniksa kenarlar acilmasin diye biraz tasar.</summary>
        public static FrameworkElement Layer(BitmapSource img, bool blur, double radius = 26)
        {
            var i = new Image { Source = img, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            var g = new Grid { ClipToBounds = true, Children = { i } };
            if (!blur) return g;
            i.Effect = new BlurEffect { Radius = radius, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
            i.RenderTransformOrigin = new Point(0.5, 0.5); i.RenderTransform = new ScaleTransform(1.08, 1.08);
            i.CacheMode = new BitmapCache(); // bulaniklik bir kez hesaplanir
            return g;
        }

        /// <summary>Yazilar okunsun diye resmin ustune konan karartma.</summary>
        public static Color Tint(bool hasImage) => Color.FromArgb(hasImage ? (byte)(255 * Math.Clamp(Settings.Current.LockDim, 20, 85) / 100) : (byte)255, 0x0F, 0x11, 0x14);
    }
}
