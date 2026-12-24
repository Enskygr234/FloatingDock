using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FloatingDock
{
    /// <summary>
    /// Magaza (paketli) uygulamalari: WhatsApp, Ayarlar, Hesap Makinesi... Logolari exe'nin icinde degildir, exe yolu her guncellemede degisir,
    /// bir kismi da hep ayni cerceve surecinde (ApplicationFrameHost) gorunur. Hepsini "shell:AppsFolder\kimlik" ile tanir, acar ve logosunu oradan aliriz.
    /// </summary>
    static class Packaged
    {
        public const string Prefix = @"shell:AppsFolder\";
        static readonly ConcurrentDictionary<string, string> families = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase), exes = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase), names = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly ConcurrentDictionary<string, bool> noIcon = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public static bool Is(string key) => key != null && key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
        static bool IsFrame(string exe) => string.Equals(Path.GetFileName(exe), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
        static bool InStore(string path) => path != null && path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

        /// <summary>Pencerenin dock'taki anahtari: normal uygulamada exe yolu, magaza uygulamasinda kabuk yolu.</summary>
        public static string KeyFor(IntPtr h, string exe)
        {
            bool frame = IsFrame(exe);
            if (!frame && !InStore(exe)) return exe;
            var id = Badges.WindowAumid(h);
            string key = id != null && id.Contains('!') ? Prefix + id : null;
            if (key == null) { Badges.ForgetWindow(h); key = frame ? exe : ShellPath(exe); } // kimlik henuz yazilmamis olabilir: bir dahaki taramada yeniden bak
            if (Is(key) && !frame) exes[key] = exe;
            return key;
        }

        /// <summary>Magaza uygulamasinin exe yolu -> kabuk yolu. Eski surumun yolu da olur (guncellenen uygulama). Bulunamazsa yolun kendisi.</summary>
        public static string ShellPath(string path)
        {
            if (!InStore(path)) return path;
            var fam = Badges.PackageFamily(path);
            if (fam == null) return path;
            if (!families.TryGetValue(fam, out var id))
            {
                try
                {
                    foreach (var p in new Windows.Management.Deployment.PackageManager().FindPackagesForUser("", fam))
                        if ((id = p.GetAppListEntries().FirstOrDefault()?.AppUserModelId) != null) break;
                }
                catch (Exception ex) { Program.Log(ex); }
                families[fam] = id ?? "";
            }
            return string.IsNullOrEmpty(id) ? path : Prefix + id;
        }

        /// <summary>Bilinen exe yolu (muzik eslesmesi icin); yoksa anahtarin kendisi.</summary>
        public static string ExeOf(string key) => Is(key) && exes.TryGetValue(key, out var e) ? e : key;
        public static string NameOf(string key) => names.GetOrAdd(key, k => Native.DisplayName(k) ?? "");

        /// <summary>Exe'nin icinde hic ikon yok (Windows'un bos kutu ikonu cikardi).</summary>
        public static bool NoIcon(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            return noIcon.GetOrAdd(path, p => { try { return IsFrame(p) || File.Exists(p) && ExtractIconEx(p, -1, IntPtr.Zero, IntPtr.Zero, 0) == 0; } catch { return false; } });
        }

        /// <summary>Pencerenin kendi ikonu (baslik cubugundaki).</summary>
        public static ImageSource WindowIcon(IntPtr h)
        {
            if (h == IntPtr.Zero) return null;
            try
            {
                IntPtr ic = IntPtr.Zero;
                foreach (int kind in new[] { 1, 2, 0 }) // buyuk, kucuk2, kucuk
                    if (ic == IntPtr.Zero && SendMessageTimeout(h, 0x7F, (IntPtr)kind, IntPtr.Zero, 0x2, 120, out var r) != IntPtr.Zero) ic = r;
                if (ic == IntPtr.Zero) ic = GetClassLongPtr(h, -14);
                if (ic == IntPtr.Zero) ic = GetClassLongPtr(h, -34);
                if (ic == IntPtr.Zero) return null;
                var b = Imaging.CreateBitmapSourceFromHIcon(ic, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                b.Freeze();
                return b;
            }
            catch { return null; }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string file, int index, IntPtr large, IntPtr small, uint n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr h, int i);
    }
}
