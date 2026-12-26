using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace FloatingDock
{
    /// <summary>
    /// Nobetci: dock acilinca yanina konan, hic islemci harcamayan ikinci surec. Dock coker ya da Gorev Yoneticisi'nden kapatilirsa
    /// gizledigimiz Windows gorev cubugunu geri getirir; hatayla coktuyse dock'u yeniden acar. Dock duzgun kapaninca o da sessizce biter.
    /// </summary>
    static class Guard
    {
        static string StateFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FloatingDock", "taskbar-state.txt");

        public static void Launch()
        {
            try { using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--guard " + Environment.ProcessId) { UseShellExecute = false }); }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>--guard &lt;pid&gt;</summary>
        public static void Run(int pid)
        {
            uint code = 0; DateTime started;
            var h = OpenProcess(0x00100000 | 0x1000, false, pid); // SYNCHRONIZE | QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return;
            try
            {
                started = DateTime.UtcNow;
                Thread.Sleep(1500);
                GC.Collect(); EmptyWorkingSet(GetCurrentProcess()); // beklerken bellek tutma
                WaitForSingleObject(h, 0xFFFFFFFF);
                GetExitCodeProcess(h, out code);
            }
            finally { CloseHandle(h); }
            if (!File.Exists(StateFile)) return; // duzgun kapandi: gorev cubugunu kendisi geri getirdi
            Thread.Sleep(1500);
            // yerine baska bir dock acildiysa (guncelleme, yeniden baslatma) karisma
            if (Mutex.TryOpenExisting("FloatingDock_SingleInstance", out var m)) { m.Dispose(); return; }
            Restore();
            // hata kodu (0xC..., 0xE...): coktu. Hemen acilista cokuyorsa yeniden acip durma
            if (code >= 0x80000000 && code != 0xFFFFFFFF && (DateTime.UtcNow - started).TotalSeconds > 60)
                try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = false }); } catch (Exception ex) { Program.Log(ex); }
        }

        static void Restore()
        {
            try
            {
                int st = File.Exists(StateFile) && int.TryParse(File.ReadAllText(StateFile).Trim(), out int s) ? s : Native.ABS_ALWAYSONTOP;
                var tray = Native.ExplorerTray();
                if (tray != IntPtr.Zero)
                {
                    var abd = new Native.APPBARDATA { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = tray, lParam = (IntPtr)st };
                    Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
                    Native.ShowWindow(tray, 5);
                }
                for (IntPtr t = IntPtr.Zero; (t = Native.FindWindowEx(IntPtr.Zero, t, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero;) Native.ShowWindow(t, 5);
                Native.BroadcastTaskbarCreated(); // tepsi ikonlari Windows'a donsun
                File.Delete(StateFile);
            }
            catch (Exception ex) { Program.Log(ex); }
            try { Banners.Restore(true); } catch (Exception ex) { Program.Log(ex); }
        }

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);
    }
}
