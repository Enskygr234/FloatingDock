using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FloatingDock
{
    /// <summary>Calisma alani: tek tikla birlikte acilan uygulamalar, istege bagli duvar kagidi ve sessizlik.</summary>
    class Workspace
    {
        public string Name { get; set; } = "";
        public string Glyph { get; set; } = "\uE821";
        /// <summary>Exe / kisayol yolu, internet adresi ya da "app:AUMID" (magaza uygulamasi).</summary>
        public List<string> Apps { get; set; } = new List<string>();
        /// <summary>Duvar kagidi kimligi (bos: degismez).</summary>
        public string Wallpaper { get; set; } = "";
        /// <summary>Bu alana gecince rahatsiz etme acilsin.</summary>
        public bool Quiet { get; set; }
    }

    static class Workspaces
    {
        public static readonly (string name, string glyph)[] Templates = { (Dil.T("Okul"), "\uE7BE"), (Dil.T("Oyun"), "\uE7FC"), (Dil.T("Kod"), "\uE943") };

        /// <summary>Uygulamalari acar; zaten acik olanlari ikinci kez acmaz. Acilan sayisi.</summary>
        public static async Task<int> Open(Workspace w)
        {
            var open = DockWindow.OpenExes();
            int n = 0;
            foreach (var a in w.Apps.ToList())
            {
                if (a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && open.Contains(a, StringComparer.OrdinalIgnoreCase)) continue;
                try
                {
                    if (a.StartsWith("app:", StringComparison.Ordinal)) Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + a.Substring(4)) { UseShellExecute = true });
                    else Process.Start(new ProcessStartInfo(a) { UseShellExecute = true, WorkingDirectory = File.Exists(a) ? Path.GetDirectoryName(a) : "" });
                    n++;
                }
                catch (Exception ex) { Program.Log(ex); }
                await Task.Delay(250);
            }
            if (Settings.Current.DoNotDisturb != w.Quiet) { Settings.Current.DoNotDisturb = w.Quiet; Settings.Current.Save(); }
            string err = null;
            if (!string.IsNullOrEmpty(w.Wallpaper)) err = await Wallpapers.ApplyAsync(w.Wallpaper, null, Settings.Current.WallpaperFit);
            Hub.Toast(Dil.F("{0} hazır", w.Name), err ?? (n > 0 ? Dil.F("{0} uygulama açıldı", n) : Dil.T("Uygulamalar zaten açık")), null, w.Glyph);
            return n;
        }

        public static string AppName(string a)
        {
            if (a.StartsWith("app:", StringComparison.Ordinal)) return Native.DisplayName("shell:AppsFolder\\" + a.Substring(4)) ?? a.Substring(4);
            if (a.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return a;
            try { var d = File.Exists(a) && a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? FileVersionInfo.GetVersionInfo(a).FileDescription : null; if (!string.IsNullOrWhiteSpace(d)) return d; } catch { }
            return Path.GetFileNameWithoutExtension(a);
        }

        /// <summary>Su an acik uygulamalarin exe'leri (Windows'un kendi parcalari ve magaza cercevesi haric).</summary>
        public static List<string> Running() => DockWindow.OpenExes()
            .Where(e => !string.Equals(Path.GetFileName(e), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) && e.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0).ToList();
    }
}
