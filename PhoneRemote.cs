using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;

namespace FloatingDock
{
    /// <summary>
    /// Telefon uygulamasinin v2.2 kumandasi: bilgisayarin durumu (telefon ekrani acikken), kapsul stili, pomodoro, uyku / kapatma
    /// ve fare / klavye. Fare ve klavye bilgisayarda acikca izin verilmeden calismaz; guvenlik kilidi acikken hic calismaz.
    /// </summary>
    static class PhoneRemote
    {
        /// <summary>"welcome" mesajinda telefona bildirilen yetenekler.</summary>
        public static JsonArray Features() => new JsonArray("pc", "style", "pomo", "power", "input", "apps", "find", "call", "shot");

        static bool watching; static DateTime watchAt; static string last = "";
        public static void Watch(bool on) { watching = on; watchAt = DateTime.Now; last = ""; if (on) { HeavyApp.Kick(); Push(); } }
        /// <summary>Yeni baglanti: telefon yeniden "izliyorum" diyene kadar gonderme.</summary>
        public static void Reset() { watching = false; last = ""; onCall = false; ReleaseMouse(); }

        // surukleme: telefon "birak" diyemeden koparsa sol tus basili kalmasin
        static int held; static DateTime seenAt;
        static void Hold()
        {
            if (System.Threading.Interlocked.Exchange(ref held, 1) == 0) Mouse(0, 0, 0, 0x0002);
            _ = Task.Run(async () => { while (System.Threading.Volatile.Read(ref held) == 1) { await Task.Delay(1000); if ((DateTime.UtcNow - seenAt).TotalSeconds > 20) ReleaseMouse(); } }); // telefon 15 saniyede bir ses verir
        }
        public static void ReleaseMouse() { if (System.Threading.Interlocked.Exchange(ref held, 0) == 1) Mouse(0, 0, 0, 0x0004); }

        /// <summary>Telefonun ekrani acikken degisen durumu gonder (saniyede bir bakilir).</summary>
        public static void Push()
        {
            if (!watching || !PhoneSync.Connected) return;
            if ((DateTime.Now - watchAt).TotalMinutes > 3) { watching = false; return; } // telefon dakikada bir yeniler
            var s = Settings.Current;
            var styles = new JsonArray();
            foreach (var (key, name, _) in CapsuleStyle.All) styles.Add(new JsonArray(key, name));
            var o = new JsonObject
            {
                ["t"] = "pc", ["cpu"] = Sensors.Cpu, ["ram"] = Sensors.Ram, ["ramu"] = Math.Round(Sensors.RamUsedGb, 1), ["ramt"] = Math.Round(Sensors.RamTotalGb),
                ["temp"] = Sensors.CpuTemp is double t ? (int)Math.Round(t) : -1, ["heavy"] = HeavyApp.Name ?? "", ["hp"] = HeavyApp.Percent,
                ["hot"] = HeavyApp.Strained || Sensors.CpuTemp >= s.TopHot, ["style"] = CapsuleStyle.Now, ["styles"] = styles, ["eyes"] = Eyes.Style, ["input"] = s.PhoneInput, ["wear"] = Life.Outfit,
                ["pomo"] = new JsonObject { ["on"] = Pomodoro.On, ["rest"] = Pomodoro.Resting, ["round"] = Pomodoro.Round, ["left"] = Pomodoro.On ? (int)IslandTimer.Value.TotalSeconds : 0, ["total"] = Pomodoro.On ? (int)IslandTimer.Total.TotalSeconds : 0, ["paused"] = IslandTimer.Paused, ["today"] = Pomodoro.Today, ["work"] = s.PomoWork }
            };
            var sig = o.ToJsonString();
            if (sig == last) return;
            last = sig; PhoneSync.Send(o);
        }

        /// <summary>Telefondan gelen mesaj bizimse isler.</summary>
        public static bool Handle(string type, JsonObject m)
        {
            double N(string k) { try { return m[k]?.GetValue<double>() ?? 0; } catch { return 0; } }
            string S(string k) { try { return m[k]?.GetValue<string>() ?? ""; } catch { return ""; } }
            seenAt = DateTime.UtcNow;
            switch (type)
            {
                case "watch": Watch(m["on"]?.GetValue<bool>() == true); return true;
                case "input_ask": AskInput(); return true;
                case "apps_ask": _ = SendApps(); return true;
                case "call": Call(m["on"]?.GetValue<bool>() == true, S("name")); return true;
                case "mouse": if (InputOk) Mouse((int)Math.Clamp(N("x"), -600, 600), (int)Math.Clamp(N("y"), -600, 600), 0, 0x0001); return true;
                case "scroll": if (InputOk) Mouse(0, 0, (int)Math.Clamp(N("d"), -1200, 1200), 0x0800); return true;
                case "click":
                    if (S("b") == "up") { ReleaseMouse(); return true; } // izin kapansa da birak
                    if (!InputOk) return true;
                    switch (S("b"))
                    {
                        case "left": Mouse(0, 0, 0, 0x0002); Mouse(0, 0, 0, 0x0004); break;
                        case "right": Mouse(0, 0, 0, 0x0008); Mouse(0, 0, 0, 0x0010); break;
                        case "down": Hold(); break; // surukleme
                    }
                    return true;
                case "type": { var t = S("text"); if (InputOk) Type(t.Length > 2000 ? t[..2000] : t); return true; }
                case "key": if (InputOk) Key(S("k")); return true;
                case "shot": if (InputOk) _ = Shot(); return true;
            }
            return false;
        }

        /// <summary>Uzaktan komutlardan yeni olanlar. true: islendi.</summary>
        public static bool Command(string c, string arg)
        {
            var s = Settings.Current;
            switch (c)
            {
                case "style":
                    if (!CapsuleStyle.All.Any(a => a.key == arg)) return true;
                    if (arg == "newyear" && s.TopStyle != "newyear") s.TopStyleBefore = s.TopStyle;
                    s.TopStyle = arg; s.Save(); Push(); return true;
                case "open":
                    if (SecurityLock.Active) return true; // kilitliyken uygulama acilmasin
                    var app = DockManager.Pinned().FirstOrDefault(a => a.key == arg); // yalniz dock'a sabitlenenler
                    if (app.launch != null) Open(app.launch); return true;
                case "find": Find(arg); return true;
                case "pomo": if (!Pomodoro.On) Pomodoro.Start(); Push(); return true;
                case "pomo_pause": if (Pomodoro.On) IslandTimer.TogglePause(); Push(); return true;
                case "pomo_stop": if (Pomodoro.On) IslandTimer.Stop(); Push(); return true;
                case "sleep": Task.Delay(800).ContinueWith(_ => SetSuspendState(false, false, false)); return true;
                case "shutdown":
                    Shutdown("/s /t 30");
                    Hub.Toast(Dil.T("Bilgisayar 30 saniye sonra kapanacak"), Dil.T("Telefondan istendi. Vazgeçmek için tıkla"), () => Shutdown("/a"), "\uE7E8"); return true;
                case "shutdown_cancel": Shutdown("/a"); Hub.Toast(Dil.T("Kapatma iptal edildi"), "", null, "\uE7E8"); return true;
            }
            return false;
        }

        static void Open(string what) { try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } }

        /// <summary>CI: acilacak adres buraya yazilir, tarayici acilmaz.</summary>
        static readonly string findTest = Environment.GetEnvironmentVariable("FD_FIND_TEST");
        /// <summary>Telefondan sarki / video arama: "spotify|ad", "ytmusic|ad", "youtube|ad". Yalniz bu uc yer acilir.</summary>
        static void Find(string arg)
        {
            int i = arg.IndexOf('|'); if (i < 0 || SecurityLock.Active) return;
            var text = arg[(i + 1)..].Trim(); if (text.Length == 0) return;
            var q = Uri.EscapeDataString(text.Length > 200 ? text[..200] : text);
            bool app = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("spotify") != null;
            var url = arg[..i] switch { "spotify" => app ? "spotify:search:" + q : "https://open.spotify.com/search/" + q, "ytmusic" => "https://music.youtube.com/search?q=" + q, "youtube" => "https://www.youtube.com/results?search_query=" + q, _ => null };
            if (url == null) return;
            if (findTest != null) System.IO.File.WriteAllText(findTest, url); else Open(url);
        }

        /// <summary>Dock'taki uygulamalar: ad ve kucuk simge.</summary>
        static async Task SendApps()
        {
            var l = new JsonArray();
            foreach (var a in DockManager.Pinned().Take(24))
            {
                string icon = "";
                try
                {
                    if (await ShellIcons.GetAsync(a.icon, 96) is System.Windows.Media.Imaging.BitmapSource b)
                    {
                        double k = 64.0 / Math.Max(b.PixelWidth, b.PixelHeight);
                        var e = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(k < 1 ? new System.Windows.Media.Imaging.TransformedBitmap(b, new System.Windows.Media.ScaleTransform(k, k)) : b));
                        using var ms = new System.IO.MemoryStream(); e.Save(ms); icon = Convert.ToBase64String(ms.ToArray());
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
                l.Add(new JsonObject { ["k"] = a.key, ["n"] = a.name, ["i"] = icon });
            }
            PhoneSync.Send(new JsonObject { ["t"] = "apps", ["apps"] = l });
        }

        // ---------------- telefon caliyor: muzik dursun ----------------
        static bool onCall, paused; static DateTime pausedAt;
        static void Call(bool on, string name)
        {
            if (on == onCall) return;
            onCall = on;
            if (on)
            {
                bool playing = Settings.Current.PhoneCallPause && Hub.CurrentMedia?.Playing == true;
                if (playing) { Hub.PlayPause(); paused = true; pausedAt = DateTime.Now; }
                if (!Settings.Current.DoNotDisturb) Hub.Capsule(Dil.F("{0}telefon görüşmesi{1}", name.Length > 0 ? (name.Length > 24 ? name[..24] + "…" : name) + " · " : "", playing ? Dil.T(", müzik durdu") : ""), "\uE717", 5);
                return;
            }
            if (!paused) return;
            paused = false;
            if ((DateTime.Now - pausedAt).TotalHours > 3) return;
            // bir an bekle: kullanici zaten baslatmis olabilir
            _ = Task.Delay(1200).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(new Action(() => { if (!onCall && Hub.CurrentMedia is { Playing: false }) Hub.PlayPause(); })));
        }

        static int warned = 101;
        /// <summary>Telefonun pili azaldi (20 ve 10) ya da doldu: kapsul soyler.</summary>
        public static void BatteryNote(int was, int now, bool charging)
        {
            if (now < 0 || !Settings.Current.PhoneBatteryNote || Settings.Current.CalmMode) return;
            if (charging) { warned = 101; if (now == 100 && was is >= 0 and < 100) Hub.Capsule(Dil.T("Telefonun şarjı doldu"), "\uE8EA", 4); return; }
            int step = now <= 10 ? 10 : now <= 20 ? 20 : 101;
            if (step < warned) { warned = step; Hub.Capsule(Dil.F("Telefonun pili azaldı · %{0}", now), "\uE8EA", 5); }
        }

        static void Shutdown(string a) { try { Process.Start(new ProcessStartInfo("shutdown.exe", a) { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception ex) { Program.Log(ex); } }

        // ---------------- fare ve klavye ----------------
        static DateTime shotAt;
        /// <summary>Telefondaki "Ekran görüntüsü": imlecin oldugu ekrani ceker, bilgisayara kaydeder, telefona yollar. Bilgisayardaki de gorsun diye kapsul soyler.</summary>
        static async System.Threading.Tasks.Task Shot()
        {
            if ((DateTime.Now - shotAt).TotalSeconds < 1.5) return; // ust uste basma
            shotAt = DateTime.Now;
            try
            {
                var b = Screens.FromCursor().Bounds;
                var img = ColorPicker.Capture(b.left, b.top, b.right - b.left, b.bottom - b.top);
                var s = new Shots.Shot { Image = img, Time = DateTime.Now };
                var file = await System.Threading.Tasks.Task.Run(() => Shots.SaveQuiet(s));
                if (await PhoneSync.SendFiles(new[] { file })) Hub.Toast(Dil.T("Ekran görüntüsü telefona gitti"), Dil.T("Telefondan istendi. Bilgisayara da kaydedildi"), null, "\uE722");
            }
            catch (Exception ex) { Program.Log(ex); Hub.Toast(Dil.T("Ekran görüntüsü alınamadı"), ex.Message, null, "\uE783"); }
        }

        static bool InputOk => Settings.Current.PhoneInput && !SecurityLock.Active;
        static DateTime asked;

        static void AskInput()
        {
            if (Settings.Current.PhoneInput) { last = ""; Push(); return; }
            if ((DateTime.Now - asked).TotalSeconds < 5) return;
            asked = DateTime.Now;
            void Allow() { Settings.Current.PhoneInput = true; Settings.Current.Save(); last = ""; Push(); }
            Hub.Toast(Dil.T("Telefon fare ve klavye olmak istiyor"), Dil.T("İzin vermek için buraya tıkla"), Allow, "\uE962");
            if (Environment.GetEnvironmentVariable("FD_INPUT_TEST") == "1") _ = Task.Delay(2500).ContinueWith(_ => Application.Current.Dispatcher.BeginInvoke(new Action(Allow))); // CI
        }

        static void Mouse(int x, int y, int data, uint flags) => Push(new INPUT { type = 0, mi = new MOUSEINPUT { dx = x, dy = y, mouseData = data, dwFlags = flags } });

        static void Type(string text)
        {
            foreach (char ch in text.Replace("\r\n", "\n"))
            {
                if (ch == '\n') { Vk(0x0D); continue; }
                if (ch < ' ') continue;
                Push(new INPUT { type = 1, ki = new KEYBDINPUT { wScan = ch, dwFlags = 0x0004 } }, new INPUT { type = 1, ki = new KEYBDINPUT { wScan = ch, dwFlags = 0x0006 } });
            }
        }

        static void Key(string k)
        {
            switch (k)
            {
                case "enter": Vk(0x0D); break; case "back": Vk(0x08); break; case "esc": Vk(0x1B); break; case "tab": Vk(0x09); break; case "space": Vk(0x20); break;
                case "left": Vk(0x25); break; case "up": Vk(0x26); break; case "right": Vk(0x27); break; case "down": Vk(0x28); break;
                case "pgup": Vk(0x21); break; case "pgdn": Vk(0x22); break; case "f5": Vk(0x74); break; case "f11": Vk(0x7A); break;
                case "win": Vk(0x5B); break; case "desktop": Vk(0x44, 0x5B); break; case "alttab": Vk(0x09, 0x12); break;
                case "copy": Vk(0x43, 0x11); break; case "paste": Vk(0x56, 0x11); break; case "undo": Vk(0x5A, 0x11); break;
            }
        }

        static void Vk(ushort vk, ushort mod = 0)
        {
            // ok, sayfa ve Windows tuslari "genisletilmis" tuslardir
            uint Ex(ushort v) => v is >= 0x21 and <= 0x28 or 0x5B ? 1u : 0u;
            INPUT K(ushort v, uint up) => new INPUT { type = 1, ki = new KEYBDINPUT { wVk = v, dwFlags = Ex(v) | up } };
            if (mod != 0) Push(K(mod, 0), K(vk, 0), K(vk, 2), K(mod, 2)); else Push(K(vk, 0), K(vk, 2));
        }

        static void Push(params INPUT[] i) => SendInput((uint)i.Length, i, Marshal.SizeOf<INPUT>());

        [StructLayout(LayoutKind.Explicit)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public MOUSEINPUT mi; [FieldOffset(8)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy, mouseData; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] i, int size);
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
    }
}
