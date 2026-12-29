using System;
using Microsoft.Win32;

namespace FloatingDock
{
    /// <summary>Kullanici kendi istediginde: HKCU\...\Run ile Windows acilisinda baslatma.</summary>
    static class AutoStart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "FloatingDock";

        public static bool IsEnabled
        {
            get
            {
                if (Store.Packaged) return Store.AutoStart;
                using var k = Registry.CurrentUser.OpenSubKey(Key);
                return k?.GetValue(Name) is string v && v.Contains(Environment.ProcessPath ?? "\0", StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Exe tasindi, adi degisti ya da yeni surum baska yerden acildi: kayit hala eski yeri gosteriyorsa duzelt (yalniz kullanici acmissa).</summary>
        public static void Repair()
        {
            if (Store.Packaged) return;
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Key, true);
                var me = Environment.ProcessPath; var want = "\"" + me + "\"";
                if (me == null || k?.GetValue(Name) is not string v || string.Equals(v, want, StringComparison.OrdinalIgnoreCase)) return;
                if (me.StartsWith(System.IO.Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) return; // zip icinden acilmis gecici kopya
                k.SetValue(Name, want);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static void Set(bool on)
        {
            if (Store.Packaged) { Store.AutoStart = on; return; }
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (on) k.SetValue(Name, "\"" + Environment.ProcessPath + "\"");
            else k.DeleteValue(Name, false);
        }
    }
}
