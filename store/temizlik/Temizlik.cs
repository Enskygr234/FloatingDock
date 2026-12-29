using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// Yalniz Store paketinde: uygulama acikken kaldirilirsa Windows paketin butun sureclerini (nobetci dahil) aninda kapatir ve
// gorev cubugu gizli kalirdi. Bu 6 KB'lik surec paketin disinda bekler, dock gidince cubugu geri getirir ve biter.
// Windows'taki .NET Framework ile derlenir (.github/workflows/store.yml).
static class Temizlik
{
    static void Main(string[] a)
    {
        int pid; if (a.Length < 2 || !int.TryParse(a[0], out pid)) return;
        IntPtr p = OpenProcess(0x00100000, false, pid); if (p == IntPtr.Zero) return;
        // cubugun asil durumu dock acilinca yazilir; kaldirinca dosya da silinir, simdiden oku
        int st = 2;
        for (int i = 0; i < 20; i++)
        {
            try { if (File.Exists(a[1])) { int v; if (int.TryParse(File.ReadAllText(a[1]).Trim(), out v)) { st = v; break; } } } catch { }
            if (WaitForSingleObject(p, 1000) == 0) break;
        }
        WaitForSingleObject(p, 0xFFFFFFFF);
        Thread.Sleep(3500); // normal kapanista dock, cokmede nobetci halleder; yeniden acildiysa karisma
        Mutex m; if (Mutex.TryOpenExisting("FloatingDock_SingleInstance", out m)) return;
        IntPtr h = FindWindow("Shell_TrayWnd", null); if (h == IntPtr.Zero || IsWindowVisible(h)) return;
        var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); d.hWnd = h; d.lParam = (IntPtr)st;
        SHAppBarMessage(10, ref d);
        ShowWindow(h, 5);
        for (IntPtr s = IntPtr.Zero; (s = FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero;) ShowWindow(s, 5);
    }

    [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint msg, edge; public int l, t, r, b; public IntPtr lParam; }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
}
