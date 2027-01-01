using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace FloatingDock
{
    /// <summary>Suratin cevresinden haberi: internet, pil, hava, dogum gunu.</summary>
    static class Life
    {
        /// <summary>CI: "net", "rain", "cold", "sun", "party", "low" (virgulle).</summary>
        static readonly string test = Environment.GetEnvironmentVariable("FD_LIFE_TEST") ?? "";
        static bool T(string k) => test.Length > 0 && Array.IndexOf(test.Split(','), k) >= 0;
        static readonly DateTime started = DateTime.Now;

        // ---------------- internet ----------------
        public static bool Online { get; private set; } = true;
        static DateTime lostAt; static int checking, misses; static bool first = true; static DateTime nextCheck = DateTime.Now.AddSeconds(8);
        /// <summary>Arka plandan gelir. true: internet geldi.</summary>
        public static event Action<bool> NetChanged;
        /// <summary>Internet yeni gitti: surat bir sure uzgun (hep internetsiz kullanilan bilgisayarda surekli uzulmesin).</summary>
        public static bool Sad => !Online && !first && lostAt != default && (DateTime.Now - lostAt).TotalMinutes < 3;

        /// <summary>Kapsul saniyede birkac kez cagirir.</summary>
        public static void Tick()
        {
            if (DateTime.Now < nextCheck || Interlocked.Exchange(ref checking, 1) == 1) return;
            Task.Run(async () =>
            {
                try
                {
                    bool ok = T("net") ? !((DateTime.Now - started).TotalSeconds is > 14 and < 26) : Level() || await Reach();
                    // tek kontrolle karar verme: ag degisirken, uykudan uyanirken bir an kopuk gorunur
                    misses = ok ? 0 : misses + 1;
                    bool now = ok || misses < (T("net") ? 1 : 3);
                    if (now != Online && (now || misses >= 1))
                    {
                        Online = now; if (!now && !first) lostAt = DateTime.Now;
                        if (!first) NetChanged?.Invoke(now);
                    }
                    if (ok || misses >= 3) first = false;
                }
                catch (Exception ex) { Program.Log(ex); }
                finally { nextCheck = DateTime.Now.AddSeconds(T("net") ? 1 : misses > 0 ? 4 : 12); Volatile.Write(ref checking, 0); }
            });
        }

        static bool Level()
        {
            try { return Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile()?.GetNetworkConnectivityLevel() == Windows.Networking.Connectivity.NetworkConnectivityLevel.InternetAccess; }
            catch { return false; }
        }

        /// <summary>Windows "internet yok" dese de (VPN, engelli sinama adresi) gercekten baglanabiliyor muyuz?</summary>
        static async Task<bool> Reach()
        {
            foreach (var (ip, port) in new[] { ("1.1.1.1", 443), ("8.8.8.8", 443) })
            {
                using var c = new TcpClient(); using var cts = new CancellationTokenSource(2500);
                try { await c.ConnectAsync(IPAddress.Parse(ip), port, cts.Token); return true; } catch { }
            }
            return false;
        }

        // ---------------- pil ----------------
        static DateTime batAt; static bool low;
        public static bool LowBattery
        {
            get
            {
                if (T("low")) return true;
                if ((DateTime.Now - batAt).TotalSeconds > 10) { batAt = DateTime.Now; low = Battery.HasBattery && !Battery.Charging && Battery.Percent is >= 0 and <= 20; }
                return low;
            }
        }

        // ---------------- kiyafet ----------------
        /// <summary>Ayarlardaki ornekler icin: cizim sirasinda bu kiyafet kullanilir.</summary>
        public static string Force;
        /// <summary>"" | "rain" (semsiye) | "cold" (atki) | "sun" (gunes gozlugu) | "party" (dogum gunu sapkasi)</summary>
        public static string Outfit
        {
            get
            {
                if (Force != null) return Force;
                foreach (var k in new[] { "party", "rain", "cold", "sun" }) if (T(k)) return k;
                if (BirthdayToday) return "party";
                if (!Settings.Current.FaceWeather || Weather.Current is not { } d || (DateTime.Now - d.Fetched).TotalHours > 3) return "";
                if (d.Code is >= 51 and <= 67 or >= 80 and <= 82 or >= 95) return "rain";
                if (d.Code is >= 71 and <= 77 or 85 or 86 || d.Temp <= 4) return "cold";
                return d.IsDay && d.Code <= 2 && d.Temp >= 26 ? "sun" : "";
            }
        }

        // ---------------- dogum gunu ----------------
        /// <summary>"15.03", "15/3", "15 03" -> "03-15"; anlasilmazsa null.</summary>
        public static string ParseDay(string s)
        {
            var p = (s ?? "").Split(new[] { '.', '/', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return p.Length >= 2 && int.TryParse(p[0], out int d) && int.TryParse(p[1], out int m) && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(2024, m)
                ? m.ToString("00") + "-" + d.ToString("00") : null;
        }
        public static string ShowDay(string v) => v is { Length: 5 } ? v[3..] + "." + v[..2] : "";
        public static bool BirthdayToday
        {
            get
            {
                if (T("party")) return true;
                var v = Settings.Current.Birthday; if (string.IsNullOrEmpty(v)) return false;
                var n = DateTime.Now;
                return v == n.ToString("MM-dd", CultureInfo.InvariantCulture) || v == "02-29" && !DateTime.IsLeapYear(n.Year) && n.Month == 2 && n.Day == 28;
            }
        }
        /// <summary>Kutlama gunde bir kez, bilgisayarin basindayken.</summary>
        public static bool TakeParty()
        {
            if (!BirthdayToday || (DateTime.Now - started).TotalSeconds < 6) return false;
            var day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (Settings.Current.BirthdayDone == day) return false;
            Settings.Current.BirthdayDone = day; Settings.Current.SaveQuiet(); return true;
        }
    }

    /// <summary>Tarayici indirmesi bitince haber: gecici dosya (.crdownload, .part...) asil adini aldiginda.</summary>
    static class Downloads
    {
        public static event Action<string> Done;
        static FileSystemWatcher watcher;
        static readonly HashSet<string> Temp = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".crdownload", ".part", ".partial", ".opdownload", ".download" }; // ".tmp" yok: Word da kaydederken oyle yapar
        static string last; static DateTime lastAt;

        public static string Folder
        {
            get
            {
                var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
                if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var p) != 0) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
            }
        }

        public static void Start()
        {
            try
            {
                var dir = Folder; if (watcher != null || !Directory.Exists(dir)) return;
                watcher = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false };
                watcher.Renamed += (s, e) =>
                {
                    if (!Settings.Current.DownloadNote || Settings.Current.CalmMode || !Temp.Contains(Path.GetExtension(e.OldFullPath)) || Temp.Contains(Path.GetExtension(e.FullPath))) return;
                    if (e.FullPath == last && (DateTime.Now - lastAt).TotalSeconds < 5) return;
                    last = e.FullPath; lastAt = DateTime.Now; Done?.Invoke(e.FullPath);
                };
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Su an suren indirme(ler): ad, inen bayt, bayt/sn, kac dosya. Yoksa null. Toplam boyu tarayici soylemez, o yuzden yuzde yok.</summary>
        public static (string name, long size, double speed, int count)? Now { get; private set; }
        static readonly Dictionary<string, (long size, DateTime grew, double speed, DateTime at)> parts = new Dictionary<string, (long, DateTime, double, DateTime)>(StringComparer.OrdinalIgnoreCase);
        static int polling;

        /// <summary>Saniyede bir: yarim dosyalarin boyuna bakar (icini okumaz). 8 sn'dir buyumeyen yarim dosya sayilmaz.</summary>
        public static void Poll()
        {
            if (!Settings.Current.LiveTrack) { Now = null; return; }
            if (System.Threading.Interlocked.Exchange(ref polling, 1) == 1) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var now = DateTime.Now; var dir = Folder; var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); (string name, long size, double speed, int count) t = ("", 0, 0, 0);
                    if (Directory.Exists(dir)) foreach (var f in new DirectoryInfo(dir).EnumerateFiles())
                    {
                        if (!Temp.Contains(f.Extension)) continue;
                        long len = f.Length; try { using var h = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); len = Math.Max(len, h.Length); } catch { }
                        seen.Add(f.FullName); if (!parts.TryGetValue(f.FullName, out var p)) { parts[f.FullName] = (len, DateTime.MinValue, 0, now); continue; }
                        double dt = Math.Max(.2, (now - p.at).TotalSeconds), sp = Math.Max(0, len - p.size) / dt; p = (len, len > p.size ? now : p.grew, p.speed == 0 ? sp : p.speed * .6 + sp * .4, now); parts[f.FullName] = p;
                        if ((now - p.grew).TotalSeconds > 8) continue;
                        t.count++; t.size += len; t.speed += p.speed; if (t.name.Length == 0) t.name = Nice(f.Name);
                    }
                    foreach (var k in parts.Keys.Where(k => !seen.Contains(k)).ToList()) parts.Remove(k);
                    Now = t.count > 0 ? t : null;
                }
                catch (Exception ex) { Program.Log(ex); Now = null; }
                finally { System.Threading.Interlocked.Exchange(ref polling, 0); }
            });
        }
        /// <summary>Chrome gecici dosyada gercek adi yazmaz ("Unconfirmed 123"): bos doner. Firefox: ad.rastgele.zip.part.</summary>
        static string Nice(string n)
        {
            var s = Path.GetFileNameWithoutExtension(n); if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^(Unconfirmed|Onaylanmad|Doğrulanmad)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return "";
            return System.Text.RegularExpressions.Regex.Replace(s, @"\.[A-Za-z0-9_-]{8}(?=\.[^.]+$)", "");
        }

        public static string SizeText(long b) => b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0", Dil.Culture) + " GB" : b >= 1 << 20 ? Math.Round(b / (double)(1 << 20)) + " MB" : Math.Max(1, b >> 10) + " KB";
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint f, IntPtr token, out IntPtr path);
    }

    /// <summary>Klavye dili: ayni pencerede degisince haber (pencere degistirirken degil).</summary>
    static class KeyboardLang
    {
        static IntPtr win; static int lang;
        /// <summary>Degistiyse yeni dil ("Türkçe", "TR"), yoksa null.</summary>
        public static (string name, string code)? Poll()
        {
            var h = Native.GetForegroundWindow(); if (h == IntPtr.Zero) return null;
            int now = (int)((long)GetKeyboardLayout(GetWindowThreadProcessId(h, IntPtr.Zero)) & 0xFFFF); if (now == 0) return null;
            bool changed = h == win && lang != 0 && now != lang; win = h; lang = now;
            if (!changed) return null;
            try { var c = new CultureInfo(now); var n = Dil.Culture.TextInfo.ToTitleCase(Names.TryGetValue(c.TwoLetterISOLanguageName, out var x) ? x : c.NativeName); return (n, c.TwoLetterISOLanguageName.ToUpperInvariant()); }
            catch { return null; }
        }
        static readonly Dictionary<string, string> Names = new Dictionary<string, string> { ["tr"] = Dil.T("Türkçe"), ["en"] = Dil.T("İngilizce"), ["de"] = Dil.T("Almanca"), ["fr"] = Dil.T("Fransızca"), ["ru"] = Dil.T("Rusça"), ["ar"] = Dil.T("Arapça"), ["az"] = Dil.T("Azerbaycanca"), ["es"] = Dil.T("İspanyolca"), ["ja"] = Dil.T("Japonca"), ["ko"] = Dil.T("Korece"), ["ku"] = Dil.T("Kürtçe") };
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
    }
}
