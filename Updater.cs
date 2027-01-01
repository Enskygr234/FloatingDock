using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FloatingDock
{
    /// <summary>
    /// Tek tikla guncelleme. GitHub'daki son surume bakar; kullanici isterse exe'yi indirir, SHA-256 ozetini GitHub'in verdigiyle
    /// karsilastirir, calisan exe'nin yerine koyar. Eski exe yaninda durur: yeni surum acilista cokerse gozcu surec eskisine doner.
    /// </summary>
    static class Updater
    {
        const string Repo = "Enskygr234/FloatingDock";
        const string Page = "https://github.com/" + Repo + "/releases/latest";
        const string FilePrefix = "https://github.com/" + Repo + "/releases/download/";
        const long MaxSize = 400L * 1024 * 1024;

        public enum Stage { Idle, Checking, UpToDate, Available, Downloading, Installing, Error }
        public static Stage State { get; private set; }
        public static string Latest { get; private set; } = "";
        public static string Notes { get; private set; } = "";
        public static string Error { get; private set; } = "";
        public static double Progress { get; private set; }
        public static DateTime CheckedAt { get; private set; }
        /// <summary>Her is parcacigindan gelebilir; dinleyen Dispatcher'a gecmeli.</summary>
        public static event Action Changed;

        static string url, sha; static long size;
        static CancellationTokenSource cancel;
        static Timer timer;

        static string Exe => Environment.ProcessPath;
        static string OldExe => Exe + ".eski";
        static string NewExe => Exe + ".yeni";
        static string BackupDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FloatingDock", "onceki");
        static string BackupExe => Path.Combine(BackupDir, "FloatingDock.exe");
        static string BackupInfo => Path.Combine(BackupDir, "surum.txt");

        public static Version Current { get { var v = typeof(Updater).Assembly.GetName().Version; return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); } }
        public static string Short(Version v) => v.Build > 0 ? v.ToString(3) : v.ToString(2);
        public static bool Ready => State == Stage.Available;

        // Gelistirici testi: yalniz bu bilgisayardaki (127.0.0.1) sahte sunucu kabul edilir
        static readonly string test = TestFeed();
        static string TestFeed() { var t = Environment.GetEnvironmentVariable("FD_UPDATE_TEST"); return t != null && t.StartsWith("http://127.0.0.1:", StringComparison.Ordinal) ? t : null; }

        static readonly HttpClient http = Make();
        static HttpClient Make()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("FloatingDock/" + Current);
            return h;
        }

        /// <summary>Dock acildiktan bir dakika sonra, sonra 12 saatte bir bakar (ayar aciksa).</summary>
        public static void Start(string[] args)
        {
            if (Store.Packaged) return; // Store gunceller
            int i = Array.IndexOf(args, "--updated");
            string from = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            if (from != null) After(TimeSpan.FromSeconds(4), () => Hub.Toast(Dil.F("Winterdeck {0} kuruldu", Short(Current)), Dil.T("Yenilikleri görmek için tıkla"), () => PersonalizationCenter.Open("guncelle"), "\uE73E"));
            if (Array.IndexOf(args, "--update-failed") >= 0) After(TimeSpan.FromSeconds(4), () => Hub.Toast(Dil.T("Güncelleme geri alındı"), Dil.T("Yeni sürüm açılmadı, eskisiyle devam ediyorsun"), () => PersonalizationCenter.Open("guncelle"), "\uE7A7"));
            Task.Run(() => CleanUp(from));
            if (Program.Demo && test == null) return;
            if (test != null && Environment.GetEnvironmentVariable("FD_UPDATE_AUTO") == "1")
            {
                After(TimeSpan.FromSeconds(7), () => PersonalizationCenter.Open("guncelle"));
                After(TimeSpan.FromSeconds(13), () => _ = InstallAsync());
            }
            if (test != null && Environment.GetEnvironmentVariable("FD_UPDATE_AUTO") == "geri")
            {
                After(TimeSpan.FromSeconds(16), () => PersonalizationCenter.Open("guncelle"));
                After(TimeSpan.FromSeconds(26), GoBack);
            }
            timer = new Timer(_ => { if (Settings.Current.UpdateCheck) _ = CheckAsync(true); }, null, TimeSpan.FromSeconds(test != null ? 3 : 60), TimeSpan.FromHours(12));
        }

        static void After(TimeSpan t, Action a)
        {
            var d = new System.Windows.Threading.DispatcherTimer { Interval = t };
            d.Tick += (s, e) => { d.Stop(); a(); };
            d.Start();
        }

        static void Set(Stage s, string error = "") { State = s; Error = error; Changed?.Invoke(); }

        public static async Task CheckAsync(bool quiet)
        {
            if (State is Stage.Checking or Stage.Downloading or Stage.Installing) return;
            bool had = State == Stage.Available;
            if (!quiet) Set(Stage.Checking);
            try
            {
                using var r = await http.GetAsync(test ?? "https://api.github.com/repos/" + Repo + "/releases/latest").ConfigureAwait(false);
                if (!r.IsSuccessStatusCode) throw new HttpRequestException("GitHub " + (int)r.StatusCode);
                using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                var root = doc.RootElement;
                if (!Version.TryParse(root.GetProperty("tag_name").GetString().TrimStart('v'), out var v)) throw new FormatException(Dil.T("Sürüm adı okunamadı"));
                v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
                string u = null, h = null; long n = 0;
                foreach (var a in root.GetProperty("assets").EnumerateArray())
                {
                    if (a.GetProperty("name").GetString() != "FloatingDock.exe") continue;
                    u = a.GetProperty("browser_download_url").GetString(); n = a.GetProperty("size").GetInt64();
                    if (a.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String && d.GetString().StartsWith("sha256:", StringComparison.Ordinal)) h = d.GetString()[7..].ToLowerInvariant();
                }
                CheckedAt = DateTime.Now;
                Latest = Short(v); Notes = Plain(Dil.Part(root.TryGetProperty("body", out var b) ? b.GetString() : ""));
                // ayni numarali deneme surumu: yayinlanan dosya farkliysa ona gecis sunulur
                bool newer = v > Current || (v == Current && h != null && h != await HashAsync(Exe, default).ConfigureAwait(false));
                bool safe = u != null && h != null && h.Length == 64 && n > 0 && n < MaxSize && u.StartsWith(test != null ? "http://127.0.0.1:" : FilePrefix, StringComparison.Ordinal);
                if (newer && !safe) { if (!quiet) Set(Stage.Error, Dil.T("Yeni sürüm var ama dosyası doğrulanamıyor. Sayfasından indirebilirsin.")); return; }
                url = u; sha = h; size = n;
                Set(newer ? Stage.Available : Stage.UpToDate);
                if (newer && quiet && Settings.Current.UpdateTold != v + "|" + h)
                {
                    Settings.Current.UpdateTold = v + "|" + h; Settings.Current.SaveQuiet();
                    Hub.Toast(Dil.F("Winterdeck {0} çıktı", Latest), Dil.T("Güncellemek için tıkla"), () => PersonalizationCenter.Open("guncelle"), "\uE896");
                }
            }
            catch (Exception ex)
            {
                if (quiet) { if (!had && State == Stage.Checking) Set(Stage.Idle); return; } // internet yoksa sessiz kal, 12 saat sonra yine bakar
                Program.Log(ex);
                Set(Stage.Error, ex is HttpRequestException or TaskCanceledException ? Dil.T("GitHub'a ulaşılamadı. İnterneti kontrol edip tekrar dene.") : Dil.T("Güncelleme bilgisi okunamadı."));
            }
        }

        public static void Cancel() => cancel?.Cancel();

        /// <summary>Indir, dogrula, yerine koy, yeniden baslat. UI is parcacigindan cagrilir.</summary>
        public static async Task InstallAsync()
        {
            if (State != Stage.Available) return;
            cancel = new CancellationTokenSource(); var ct = cancel.Token;
            Progress = 0; Set(Stage.Downloading);
            bool moved = false;
            try
            {
                await Task.Run(() => Download(ct), ct);
                Set(Stage.Installing);
                await Task.Run(() =>
                {
                    File.Delete(OldExe);
                    Settings.Current.SaveQuiet(); // dosya degisince yuklenmemis parcalar acilamaz: ayar kaydi simdiden hazir olsun
                    File.Move(Exe, OldExe); moved = true; // calisan exe silinemez ama adi degistirilebilir
                    File.Move(NewExe, Exe);
                });
                Process.Start(new ProcessStartInfo(OldExe) { UseShellExecute = false, ArgumentList = { "--update-watch", Exe, Environment.ProcessId.ToString(), Short(Current) } });
                System.Windows.Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                if (moved) try { File.Delete(Exe); File.Move(OldExe, Exe); } catch (Exception e2) { Program.Log(e2); }
                try { File.Delete(NewExe); } catch { }
                if (ex is OperationCanceledException && ct.IsCancellationRequested) { Set(Stage.Available); return; }
                Program.Log(ex);
                Set(Stage.Error, ex is UnauthorizedAccessException ? Dil.T("Bu klasöre yazma izni yok. FloatingDock.exe'yi İndirilenler gibi kendi klasörlerinden birine taşı.")
                    : ex is InvalidDataException ? ex.Message
                    : ex is HttpRequestException ? Dil.T("İndirme yarıda kaldı. Tekrar dene.")
                    : Dil.F("Güncelleme kurulamadı: {0}", ex.Message));
            }
        }

        static async Task Download(CancellationToken ct)
        {
            var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Exe))).AvailableFreeSpace;
            if (free < size * 2) throw new InvalidDataException(Dil.F("Diskte yer az: en az {0} MB boşluk gerekiyor.", size * 2 / 1048576));
            using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            r.EnsureSuccessStatusCode();
            using (var from = await r.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            using (var to = new FileStream(NewExe, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buf = new byte[1 << 17]; long done = 0; int n, shown = 0;
                while ((n = await from.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
                {
                    done += n; if (done > size) break;
                    await to.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                    Progress = (double)done / size;
                    if ((int)(Progress * 100) != shown) { shown = (int)(Progress * 100); Changed?.Invoke(); }
                }
            }
            if (new FileInfo(NewExe).Length != size || await HashAsync(NewExe, ct).ConfigureAwait(false) != sha)
                throw new InvalidDataException(Dil.T("İnen dosya GitHub'dakiyle aynı değil, kurulmadı. Tekrar dene."));
        }

        static async Task<string> HashAsync(string file, CancellationToken ct)
        {
            using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Convert.ToHexString(await SHA256.HashDataAsync(f, ct).ConfigureAwait(false)).ToLowerInvariant();
        }

        /// <summary>Gozcu (eski exe'den calisir): eski dock kapaninca yenisini acar; 20 saniye icinde cokerse eskisini geri koyar.</summary>
        public static void Watch(string exe, int oldPid, string from)
        {
            try { using var o = Process.GetProcessById(oldPid); if (!o.WaitForExit(20000)) o.Kill(); } catch (ArgumentException) { } catch (Exception ex) { Program.Log(ex); }
            bool ok = false;
            try
            {
                using var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { "--restart", "--updated", from } });
                ok = !p.WaitForExit(20000) || p.ExitCode == 0;
            }
            catch (Exception ex) { Program.Log(ex); }
            if (ok) return;
            string old = exe + ".eski";
            for (int i = 0; i < 10; i++)
            {
                try { File.Delete(exe); File.Move(old, exe); break; }
                catch (Exception ex) { if (i == 9) Program.Log(ex); Thread.Sleep(500); }
            }
            try { Process.Start(new ProcessStartInfo(File.Exists(exe) ? exe : old) { UseShellExecute = false, ArgumentList = { "--restart", "--update-failed" } }); } catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Eski exe'yi "onceki" klasorune kaldirir (geri donebilmek icin), yarim indirmeyi siler.</summary>
        static void CleanUp(string from)
        {
            try { File.Delete(NewExe); } catch { }
            if (from == null && !File.Exists(OldExe)) return;
            for (int i = 0; i < 12; i++)
            {
                Thread.Sleep(5000);
                try
                {
                    if (!File.Exists(OldExe)) return;
                    if (from == null) { File.Delete(OldExe); return; }
                    Directory.CreateDirectory(BackupDir);
                    File.Move(OldExe, BackupExe, true); File.WriteAllText(BackupInfo, from);
                    Changed?.Invoke();
                    return;
                }
                catch (Exception ex) { if (i == 11) Program.Log(ex); } // gozcu hala calisiyor olabilir
            }
        }

        /// <summary>Saklanan onceki surumun numarasi (yoksa null).</summary>
        public static string Previous { get { try { return File.Exists(BackupExe) && File.Exists(BackupInfo) ? File.ReadAllText(BackupInfo).Trim() : null; } catch { return null; } } }

        public static void GoBack()
        {
            bool moved = false, checks = Settings.Current.UpdateCheck;
            try
            {
                File.Copy(BackupExe, NewExe, true);
                Settings.Current.UpdateCheck = false; Settings.Current.SaveQuiet(); // hemen yeniden onermesin. Dosya degismeden once: sonra eksik parcalar yuklenemiyor
                File.Delete(OldExe); File.Move(Exe, OldExe); moved = true; File.Move(NewExe, Exe);
                Process.Start(new ProcessStartInfo(OldExe) { UseShellExecute = false, ArgumentList = { "--update-watch", Exe, Environment.ProcessId.ToString(), Short(Current) } });
                System.Windows.Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                if (moved) try { File.Delete(Exe); File.Move(OldExe, Exe); } catch (Exception e2) { Program.Log(e2); }
                Settings.Current.UpdateCheck = checks; Settings.Current.SaveQuiet();
                Program.Log(ex); Set(Stage.Error, Dil.F("Önceki sürüme dönülemedi: {0}", ex.Message));
            }
        }

        public static void OpenPage() { try { Process.Start(new ProcessStartInfo(Page) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } }

        /// <summary>Surum notlarindaki isaretleri temizler; "Kurulum" bolumunden sonrasini atar.</summary>
        static string Plain(string md)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var raw in (md ?? "").Replace("\r", "").Split('\n'))
            {
                var l = raw.Trim();
                if (l.StartsWith("## Kurulum", StringComparison.Ordinal)) break;
                if (l.StartsWith("## ", StringComparison.Ordinal) || l.StartsWith("![", StringComparison.Ordinal)) continue;
                if (l.StartsWith("#", StringComparison.Ordinal)) l = "\n" + l.TrimStart('#', ' ');
                else if (l.StartsWith("- ", StringComparison.Ordinal)) l = "•  " + l[2..];
                l = System.Text.RegularExpressions.Regex.Replace(l, @"\[([^\]]+)\]\([^)]+\)", "$1");
                sb.Append(l.Replace("**", "").Replace("`", "")).Append('\n');
            }
            var s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "\n{3,}", "\n\n").Trim();
            return s.Length > 2500 ? s[..2500] + "…" : s;
        }
    }
}
