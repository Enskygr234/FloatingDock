using System;

namespace FloatingDock
{
    /// <summary>
    /// Windows 10 magaza uygulamalarinin (Ayarlar, Hesap Makinesi...) logosunu duz renkli kocaman bir karenin ortasinda minicik verir.
    /// Kareyi logoya yaklastirip koselerini yuvarlar; boyle olmayan ikona dokunmaz.
    /// </summary>
    static class IconPlate
    {
        /// <summary>Duz kare zemin ustunde kucuk logo mu? Kesilecek karenin yeri ve kenari.</summary>
        public static bool Find(byte[] p, int w, int h, out int x0, out int y0, out int side)
        {
            x0 = y0 = side = 0; if (w < 16 || h != w) return false;
            bool Same(int x, int y) { int i = (y * w + x) * 4; return p[i + 3] == 255 && Math.Abs(p[i] - p[0]) + Math.Abs(p[i + 1] - p[1]) + Math.Abs(p[i + 2] - p[2]) < 14; }
            for (int i = 0; i < w; i++) if (!Same(i, 0) || !Same(i, h - 1) || !Same(0, i) || !Same(w - 1, i)) return false;
            int l = w, t = h, r = -1, b = -1;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (!Same(x, y)) { l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); }
            int size = Math.Max(r - l, b - t) + 1; if (r < 0 || size > w * .56 || size < 5) return false;
            side = Math.Min(w, (int)Math.Round(size / .6)); x0 = Math.Clamp((l + r + 1 - side) / 2, 0, w - side); y0 = Math.Clamp((t + b + 1 - side) / 2, 0, h - side); return true;
        }

        /// <summary>Kareyi kes, koseleri yuvarla (carpilmis alfa).</summary>
        public static byte[] Cut(byte[] p, int w, int x0, int y0, int side)
        {
            var o = new byte[side * side * 4]; double rad = side * .24;
            for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
            {
                double dx = Math.Max(0, Math.Max(rad - x - .5, x + .5 - (side - rad))), dy = Math.Max(0, Math.Max(rad - y - .5, y + .5 - (side - rad))), a = Math.Clamp(rad - Math.Sqrt(dx * dx + dy * dy) + .5, 0, 1);
                int i = ((y + y0) * w + x + x0) * 4, k = (y * side + x) * 4; for (int c = 0; c < 4; c++) o[k + c] = (byte)Math.Round(p[i + c] * a);
            }
            return o;
        }
    }
}
