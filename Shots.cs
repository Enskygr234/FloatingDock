using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// v2.2: ekran goruntusu alininca kapsulde onizleme. Panoya gelen resim ancak ekran alintisi araci koyduysa
    /// ya da ekranin tam boyundaysa (Print Screen) sayilir; tarayicidan kopyalanan resim sayilmaz.
    /// Win + PrtSc'nin kaydettigi dosya da yakalanir.
    /// </summary>
    static class Shots
    {
        public sealed class Shot { public BitmapSource Image; public string Path; public DateTime Time; }
        public static event Action<Shot> Taken;
        public static string Folder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

        static HwndSource win;
        static FileSystemWatcher watcher;
        static Shot last;
        static readonly string[] Tools = { "screenclippinghost", "snippingtool", "screensketch", "sharex" };

        public static void Start()
        {
            if (win != null) return;
            var p = new HwndSourceParameters("FloatingDockShots") { ParentWindow = (IntPtr)(-3), Width = 0, Height = 0, WindowStyle = 0, ExtendedWindowStyle = 0x08000000 };
            win = new HwndSource(p);
            win.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == 0x031D && Settings.Current.ShotPreview)
                {
                    var owner = Owner(); // sahibi hemen sorulmali, sonra degisebilir
                    var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                    t.Tick += (s, e) => { t.Stop(); Read(owner); };
                    t.Start();
                }
                return IntPtr.Zero;
            });
            AddClipboardFormatListener(win.Handle);
            try
            {
                if (Directory.Exists(Folder))
                {
                    watcher = new FileSystemWatcher(Folder, "*.png") { EnableRaisingEvents = true };
                    watcher.Created += (s, e) => Application.Current?.Dispatcher.BeginInvoke(new Action(() => FromFile(e.FullPath)));
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static string Owner()
        {
            try
            {
                var h = GetClipboardOwner(); if (h == IntPtr.Zero) return "";
                GetWindowThreadProcessId(h, out uint pid);
                using var pr = Process.GetProcessById((int)pid); return pr.ProcessName.ToLowerInvariant();
            }
            catch { return ""; }
        }

        static void Read(string owner)
        {
            try
            {
                if (owner == Process.GetCurrentProcess().ProcessName.ToLowerInvariant()) return; // kendi "kopyala" dugmemiz
                var d = Clipboard.GetDataObject();
                if (d == null || ClipHistory.Secret(d) || !Clipboard.ContainsImage() || !(Clipboard.GetImage() is BitmapSource b)) return;
                bool tool = Array.IndexOf(Tools, owner) >= 0;
                bool full = (b.PixelWidth == GetSystemMetrics(0) && b.PixelHeight == GetSystemMetrics(1)) || (b.PixelWidth == GetSystemMetrics(78) && b.PixelHeight == GetSystemMetrics(79));
                if (!tool && !full) return;
                var copy = new WriteableBitmap(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0)); copy.Freeze();
                var mine = last = new Shot { Image = copy, Time = DateTime.Now };
                Taken?.Invoke(last);
                // yalniz Win+PrtSc dosyasiyla eslestirmek icin tutulur: sonra buyuk resmi birak
                System.Threading.Tasks.Task.Delay(6000).ContinueWith(_ => { if (last == mine) last = null; });
            }
            catch (COMException) { }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Bizim kaydettigimiz dosya (Kaydet, Telefona, telefondan istenen): kapsulde yeniden onizleme acilmasin.</summary>
        static readonly System.Collections.Generic.HashSet<string> own = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool Ours(string p) { lock (own) return own.Contains(p); }
        public static string SaveQuiet(Shot s) => Save(s);
        static string FileFor(Shot s) => System.IO.Path.Combine(Folder, "Ekran görüntüsü " + s.Time.ToString("yyyy-MM-dd HH.mm.ss") + ".png");

        static async void FromFile(string path)
        {
            if (!Settings.Current.ShotPreview || Ours(path)) return;
            await System.Threading.Tasks.Task.Delay(500); // dosya yazilirken acma
            if (last != null && last.Path == null && (DateTime.Now - last.Time).TotalSeconds < 4) { last.Path = path; Taken?.Invoke(last); return; }
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(path); bi.EndInit(); bi.Freeze();
                last = new Shot { Image = bi, Path = path, Time = DateTime.Now };
                Taken?.Invoke(last);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Panodaki goruntuyu Resimler\Ekran goruntuleri'ne kaydeder (zaten dosyaysa dokunmaz).</summary>
        public static string Save(Shot s)
        {
            if (s.Path != null && File.Exists(s.Path)) return s.Path;
            Directory.CreateDirectory(Folder);
            var file = FileFor(s);
            lock (own) { if (own.Count > 50) own.Clear(); own.Add(file); }
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(s.Image));
            using (var f = File.Create(file)) enc.Save(f);
            s.Path = file;
            return file;
        }

        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    }

    /// <summary>
    /// v2.2: kamera ya da mikrofonu kullanan uygulama (Windows'un kendi gizlilik kaydindan; ses ya da goruntu okunmaz).
    /// </summary>
    static class Privacy
    {
        public static string Camera { get; private set; }
        public static string Mic { get; private set; }
        public static event Action Changed;

        public static void Poll()
        {
            if (!Settings.Current.PrivacyDot) { if (Camera != null || Mic != null) { Camera = Mic = null; Changed?.Invoke(); } return; }
            var c = InUse("webcam"); var m = InUse("microphone");
            if (c == Camera && m == Mic) return;
            Camera = c; Mic = m; Changed?.Invoke();
        }

        static string InUse(string cap)
        {
            try
            {
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + cap);
                if (root == null) return null;
                string Look(Microsoft.Win32.RegistryKey k, bool packaged)
                {
                    foreach (var n in k.GetSubKeyNames())
                    {
                        if (n == "NonPackaged") continue;
                        using var a = k.OpenSubKey(n);
                        if (a == null) continue;
                        long start = Convert.ToInt64(a.GetValue("LastUsedTimeStart") ?? 0L), stop = Convert.ToInt64(a.GetValue("LastUsedTimeStop") ?? 0L);
                        if (start == 0 || stop != 0) continue;
                        if (!packaged && !Running(n.Replace('#', '\\'))) continue; // uygulama coktu ya da kapandi ama Windows kaydi silmedi
                        return packaged ? Packaged(n) : Exe(n.Replace('#', '\\'));
                    }
                    return null;
                }
                var r = Look(root, true);
                if (r == null) using (var np = root.OpenSubKey("NonPackaged")) if (np != null) r = Look(np, false);
                return r;
            }
            catch { return null; }
        }

        static bool Running(string path)
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
                    using (p) { try { if (string.Equals(p.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase)) return true; } catch { return true; } } // yonetici sureci: adi tutuyorsa calisiyor say
            }
            catch { }
            return false;
        }

        static string Packaged(string family)
        {
            // Microsoft.WindowsCamera_8wekyb3d8bbwe -> WindowsCamera
            var n = family.Split('_')[0]; var dot = n.LastIndexOf('.');
            n = dot >= 0 ? n[(dot + 1)..] : n;
            return n == "WindowsCamera" ? Dil.T("Kamera") : n;
        }

        static string Exe(string path)
        {
            try { var d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d)) return d.Trim(); } catch { }
            return Path.GetFileNameWithoutExtension(path);
        }
    }
}
