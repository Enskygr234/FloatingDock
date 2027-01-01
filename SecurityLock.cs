using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// Guvenlik kilidi: ekranlari kapatir; klavye ya da fareye dokunulunca siren calar, dogru PIN girilince susar.
    /// Windows'un oturum kilidinin yerine gecmez (Ctrl+Alt+Del engellenemez): basindan kisa sure ayrilirken caydirici alarmdir.
    /// </summary>
    static class SecurityLock
    {
        public const int MinPin = 4, MaxPin = 8, ArmSeconds = 5, AlarmSeconds = 120, MaxTries = 5, WaitSeconds = 30;

        // ---------------- PIN (duz metin saklanmaz: tuzlu PBKDF2) ----------------
        public static bool HasPin => !string.IsNullOrEmpty(Settings.Current.LockHash) && !string.IsNullOrEmpty(Settings.Current.LockSalt);
        public static bool ValidPin(string p) => p != null && p.Length >= MinPin && p.Length <= MaxPin && p.All(c => c >= '0' && c <= '9');
        static byte[] Hash(string pin, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(pin, salt, 200000, HashAlgorithmName.SHA256, 32);

        public static void SetPin(string pin)
        {
            SetTestPin(pin);
            Settings.Current.Save();
        }

        /// <summary>PIN'i yalniz bellekte belirler (kaydetmez).</summary>
        internal static void SetTestPin(string pin)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            Settings.Current.LockSalt = Convert.ToBase64String(salt);
            Settings.Current.LockHash = Convert.ToBase64String(Hash(pin, salt));
        }

        public static void ClearPin() { Settings.Current.LockHash = Settings.Current.LockSalt = ""; Settings.Current.Save(); }

        public static bool Check(string pin)
        {
            try { return HasPin && CryptographicOperations.FixedTimeEquals(Hash(pin ?? "", Convert.FromBase64String(Settings.Current.LockSalt)), Convert.FromBase64String(Settings.Current.LockHash)); }
            catch { return false; }
        }

        // ---------------- durum ----------------
        public static bool Active { get; private set; }
        /// <summary>Kilit dogru PIN ile acildi.</summary>
        public static event Action Unlocked;
        static readonly List<LockWindow> windows = new List<LockWindow>();
        static DispatcherTimer tick;
        static DateTime armedAt, alarmAt, waitUntil, touchedAt;
        static bool touched, alarm, blocked;
        static int touches, tries;
        static string typed = "";
        static POINT anchor;

        /// <summary>PIN varsa kilitler; yoksa PIN belirleme sayfasini acar.</summary>
        public static void LockOrSetup()
        {
            if (Active) return;
            if (!HasPin) { PersonalizationCenter.Open("kilit"); return; }
            Lock();
        }

        // ---------------- dock kilitliyken coker ya da yeniden baslarsa kilit acilmasin ----------------
        static string StateFile => Path.Combine(Store.DataDir, "kilitli.txt");
        static DateTime markedAt;
        static long BootMinute => (long)(DateTime.UtcNow - DateTime.UnixEpoch - TimeSpan.FromMilliseconds(Environment.TickCount64)).TotalMinutes;
        static void Mark()
        {
            if ((DateTime.UtcNow - markedAt).TotalSeconds < 30) return;
            markedAt = DateTime.UtcNow;
            try { Directory.CreateDirectory(Store.DataDir); File.WriteAllText(StateFile, BootMinute.ToString()); } catch (Exception ex) { Program.Log(ex); }
        }
        static void Unmark() { markedAt = default; try { File.Delete(StateFile); } catch (Exception ex) { Program.Log(ex); } }

        /// <summary>Acilista: az once (5 dakika icinde, ayni Windows oturumunda) kilitliyken kapandiysak yeniden kilitle. PIN'ini unutan bilgisayari yeniden baslatip girebilir.</summary>
        public static void Resume()
        {
            try
            {
                if (!File.Exists(StateFile)) return;
                bool fresh = long.TryParse(File.ReadAllText(StateFile), out long b) && Math.Abs(b - BootMinute) <= 2 && (DateTime.UtcNow - File.GetLastWriteTimeUtc(StateFile)).TotalMinutes < 5;
                if (!fresh || !HasPin) { Unmark(); return; }
                Lock(); armedAt = DateTime.Now; // elini cekme suresi verme
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static void Lock()
        {
            if (Active || !HasPin) return;
            typed = ""; touched = alarm = blocked = false; touches = tries = 0; photos = 0; session++;
            armedAt = DateTime.Now.AddSeconds(ArmSeconds);
            if (!Hook()) { Program.Log(new Exception("Güvenlik kilidi: klavye/fare izlenemedi")); Unhook(); return; }
            Active = true; Mark(); PhoneRemote.ReleaseMouse();
            CoverScreens();
            tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            tick.Tick += (a, b) => Tick();
            tick.Start();
            Render();
        }

        static string covered = ""; static DateTime hookedAt;

        /// <summary>Her ekrani ortecek pencere. Kilitliyken ekran takilir, cikar ya da cozunurluk degisirse yeniden kurulur; yenisi acilmadan eskisi kapanmaz.</summary>
        static void CoverScreens()
        {
            var all = Screens.All();
            var now = string.Join(";", all.Select(s => s.Bounds.left + "," + s.Bounds.top + "," + s.Width + "," + s.Height + "," + s.Primary));
            if (windows.Count > 0 && now == covered || all.Count == 0) return;
            covered = now;
            var old = windows.ToList(); windows.Clear();
            foreach (var s in all) { var w = new LockWindow(s); windows.Add(w); w.Show(); w.Cover(); }
            foreach (var w in old) w.ForceClose();
        }

        /// <summary>Bilgisayar cok yogunken Windows yavas kalan tus kancasini haber vermeden kaldirir: ara sira yenisini kur, sonra eskisini birak.</summary>
        static void Rehook()
        {
            if ((DateTime.Now - hookedAt).TotalSeconds < 4) return;
            hookedAt = DateTime.Now;
            var mod = GetModuleHandle(null);
            var k = SetWindowsHookEx(13, keyProc, mod, 0); var m = SetWindowsHookEx(14, mouseProc, mod, 0);
            if (k != IntPtr.Zero) { if (keyHook != IntPtr.Zero) UnhookWindowsHookEx(keyHook); keyHook = k; }
            if (m != IntPtr.Zero) { if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook); mouseHook = m; }
        }

        static void Open()
        {
            tick?.Stop();
            Siren.Stop();
            Unhook();
            Active = false; Unmark();
            foreach (var w in windows.ToList()) w.ForceClose();
            windows.Clear();
            if (touches > 0)
                Hub.AddNotification(new NotificationEntry
                {
                    AppName = Dil.T("Güvenlik kilidi"), Time = DateTime.Now,
                    Info = new NotificationInfo { AppName = Dil.T("Güvenlik kilidi"), Glyph = "\uE72E", Title = Dil.F("Kilitliyken dokunuldu: {0} kez", touches), Body = Dil.F("İlk dokunuş {0}", touchedAt.ToString("HH:mm")) }
                });
            if (photos > 0) Notify(photos);
            Unlocked?.Invoke();
        }

        static void Tick()
        {
            var now = DateTime.Now;
            Mark();
            try { Rehook(); CoverScreens(); } catch (Exception ex) { Program.Log(ex); }
            if (now < armedAt) GetCursorPos(out anchor);
            if (blocked && now >= waitUntil) { blocked = false; tries = 0; }
            if (touched && !alarm && now >= alarmAt) { alarm = true; alarmAt = now; Siren.Start(); Photo(); }
            else if (alarm)
            {
                Siren.KeepLoud();
                // kimse kapatmazsa iki dakika sonra sus, yeni dokunusta yeniden cal
                if ((now - alarmAt).TotalSeconds > AlarmSeconds) { alarm = touched = false; Siren.Stop(); GetCursorPos(out anchor); }
            }
            foreach (var w in windows) w.Cover();
            Render();
        }

        static int photos, session;

        /// <summary>Alarm calinca (ayar aciksa) birkac kare cek; kilit acilinca birakir.</summary>
        static async void Photo()
        {
            if (!Settings.Current.LockPhoto) return;
            int me = session;
            var (n, _) = await LockCamera.Shoot(3, () => !Active || session != me);
            if (n == 0) return;
            if (Active && session == me) photos += n; else Notify(n); // PIN fotograf kaydedilirken girildi
        }

        static void Notify(int n) => Hub.Toast(Dil.F("{0} fotoğraf çekildi", n), Dil.T("Kilitliyken dokunan kişi. Klasörü açmak için tıkla"), LockCamera.OpenFolder, "\uE722");

        static void Touch()
        {
            if (!Active || touched || DateTime.Now < armedAt) return;
            touched = true;
            if (touches++ == 0) touchedAt = DateTime.Now;
            alarmAt = DateTime.Now.AddSeconds(Math.Clamp(Settings.Current.LockDelay, 0, 30));
            if (Settings.Current.LockDelay <= 0) { alarm = true; Siren.Start(); Photo(); }
            Render();
        }

        /// <summary>Ekrandaki tus takimi ve klavye ayni yere yazar. '\b' siler, '\n' onaylar.</summary>
        public static void Press(char c)
        {
            if (!Active || blocked) return;
            if (c == '\b') { if (typed.Length > 0) typed = typed[..^1]; }
            else if (c == '\n')
            {
                if (typed.Length == 0) return;
                bool ok = Check(typed);
                typed = "";
                if (ok) { Open(); return; }
                if (++tries >= MaxTries) { blocked = true; waitUntil = DateTime.Now.AddSeconds(WaitSeconds); }
                foreach (var w in windows) w.Wrong();
            }
            else if (c >= '0' && c <= '9' && typed.Length < MaxPin) typed += c;
            Render();
        }

        static void Render()
        {
            var now = DateTime.Now;
            string msg = blocked ? Dil.F("Çok fazla yanlış deneme. {0} sn bekle", Math.Ceiling((waitUntil - now).TotalSeconds))
                : now < armedAt ? Dil.F("Kilitleniyor, elini çek: {0}", Math.Ceiling((armedAt - now).TotalSeconds))
                : alarm ? Dil.T("Alarm çalıyor. Susturmak için PIN gir")
                : touched ? Dil.F("PIN gir: alarma {0} sn", Math.Max(0, Math.Ceiling((alarmAt - now).TotalSeconds)))
                : tries > 0 ? Dil.T("PIN yanlış") : Settings.Current.LockPhoto ? Dil.T("Dokunma: alarm çalar ve fotoğrafın çekilir") : Dil.T("Klavyeye ya da fareye dokunma");
            foreach (var w in windows) w.Show(msg, typed.Length, alarm);
        }

        // ---------------- klavye / fare ----------------
        delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct KBD { public uint vk, scan, flags, time; public UIntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint data, flags, time; public UIntPtr extra; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        static readonly Proc keyProc = OnKey, mouseProc = OnMouse;
        static IntPtr keyHook, mouseHook;

        static bool Hook()
        {
            using var m = Process.GetCurrentProcess().MainModule;
            var mod = GetModuleHandle(m.ModuleName);
            keyHook = SetWindowsHookEx(13, keyProc, mod, 0);
            mouseHook = SetWindowsHookEx(14, mouseProc, mod, 0);
            GetCursorPos(out anchor);
            return keyHook != IntPtr.Zero && mouseHook != IntPtr.Zero;
        }

        static void Unhook()
        {
            if (keyHook != IntPtr.Zero) UnhookWindowsHookEx(keyHook);
            if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
            keyHook = mouseHook = IntPtr.Zero;
        }

        static void Later(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

        /// <summary>Kilitliyken hicbir tus baska uygulamaya gitmez (Alt+Tab, Windows tusu, ses tuslari dahil).</summary>
        static IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code < 0 || !Active) return CallNextHookEx(keyHook, code, w, l);
            int msg = (int)w;
            var k = Marshal.PtrToStructure<KBD>(l);
            // basili tutulmus bir tusun birakilmasi Windows'a ulassin ki takili kalmasin
            if (msg == 0x101 || msg == 0x105) return CallNextHookEx(keyHook, code, w, l);
            char c = k.vk >= 0x30 && k.vk <= 0x39 ? (char)k.vk : k.vk >= 0x60 && k.vk <= 0x69 ? (char)('0' + k.vk - 0x60) : k.vk == 0x08 ? '\b' : k.vk == 0x0D ? '\n' : '\0';
            Later(() => { Touch(); if (c != '\0') Press(c); });
            return (IntPtr)1;
        }

        static IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Active && !touched && DateTime.Now >= armedAt)
            {
                var m = Marshal.PtrToStructure<MSLL>(l);
                // masa titresimi alarm caldirmasin: en az 12 piksel oynama ya da tik / tekerlek
                if ((int)w != 0x0200 || Math.Abs(m.pt.x - anchor.x) + Math.Abs(m.pt.y - anchor.y) >= 12) Later(Touch);
            }
            return CallNextHookEx(mouseHook, code, w, l);
        }

        // ---------------- siren ----------------
        internal static class Siren
        {
            static SoundPlayer player;
            static float oldVolume = -1;
            static bool oldMuted;
            public static bool Playing { get; private set; }

            public static void Start(bool full = true)
            {
                if (Playing) return;
                Playing = true;
                try
                {
                    if (full && Audio.TryRead(out float v, out bool m)) { oldVolume = v; oldMuted = m; }
                    KeepLoud();
                    player ??= new SoundPlayer(new MemoryStream(Wave()));
                    player.PlayLooping();
                }
                catch (Exception ex) { Program.Log(ex); }
            }

            /// <summary>Alarm surerken ses kisilirsa yeniden sonuna kadar ac.</summary>
            public static void KeepLoud()
            {
                if (oldVolume < 0) return;
                try { if (Audio.Muted) Audio.Muted = false; if (Audio.Volume < 0.99f) Audio.Volume = 1; } catch { }
            }

            public static void Stop()
            {
                if (!Playing) return;
                Playing = false;
                try { player?.Stop(); if (oldVolume >= 0) { Audio.Volume = oldVolume; Audio.Muted = oldMuted; } } catch (Exception ex) { Program.Log(ex); }
                oldVolume = -1;
            }

            /// <summary>Iki ton arasinda gidip gelen 1,2 saniyelik siren (16 bit mono WAV).</summary>
            static byte[] Wave()
            {
                const int rate = 44100; int n = (int)(rate * 1.2);
                using var ms = new MemoryStream();
                using var w = new BinaryWriter(ms);
                w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2);
                double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    double f = 1250 + 650 * Math.Sin(2 * Math.PI * 2.5 * i / rate); // 1,2 sn'de 3 tam tur: dongude kesinti olmaz
                    ph += 2 * Math.PI * f / rate;
                    double s = Math.Sin(ph) + 0.35 * Math.Sin(3 * ph);
                    w.Write((short)(Math.Clamp(s * 1.1, -1, 1) * 32000));
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        // ---------------- pencere ----------------
        sealed class LockWindow : Window
        {
            readonly Screen screen;
            readonly TextBlock clock, date, message;
            readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = 16, Margin = new Thickness(0, 18, 0, 22) };
            readonly SolidColorBrush back = new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x14));
            readonly TranslateTransform shake = new TranslateTransform();
            readonly Grid layers = new Grid();
            bool closing, hasImage;

            static readonly Brush Fg = new SolidColorBrush(Color.FromRgb(0xED, 0xF1, 0xF5)), Dim = new SolidColorBrush(Color.FromRgb(0xA9, 0xB2, 0xBC));

            static TextBlock T(string s, double size, FontWeight w, Brush b) => new TextBlock
            { Text = s, FontFamily = Theme.Display, FontSize = size, FontWeight = w, Foreground = b, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center };

            public LockWindow(Screen s)
            {
                screen = s;
                Title = "FloatingDock Kilit";
                WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
                Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x14)); WindowStartupLocation = WindowStartupLocation.Manual; Width = 400; Height = 300;
                Closing += (a, e) => e.Cancel = !closing;
                clock = T("", 64, Theme.Bold, Fg); date = T("", 16, Theme.Regular, Dim);
                message = T("", 16, Theme.Bold, Fg); message.Margin = new Thickness(0, 26, 0, 0);
                layers.Children.Add(new Border { Background = back });
                Content = layers;
                LockBackground.Load(Settings.Current.LockBack, s.Width, s.Height, img =>
                {
                    if (img == null || closing) return;
                    var l = LockBackground.Layer(img, Settings.Current.LockBlur);
                    layers.Children.Insert(0, l);
                    hasImage = true;
                    Render();
                    if (Theme.Motion) l.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350)));
                });
                if (!s.Primary) return;
                var pad = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, HorizontalAlignment = HorizontalAlignment.Center };
                foreach (var k in "123456789\b0\n")
                {
                    char c = k;
                    UIElement face = c == '\b' || c == '\n' ? new TextBlock { Text = c == '\b' ? "\uE750" : "\uE73E", FontFamily = Theme.Icons, FontSize = 20, Foreground = Fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                        : T(c.ToString(), 24, Theme.Regular, Fg);
                    ((FrameworkElement)face).VerticalAlignment = VerticalAlignment.Center;
                    var b = new Border { Width = 72, Height = 60, Margin = new Thickness(5), CornerRadius = new CornerRadius(12), Background = Theme.OnDark(18), Child = face, Cursor = System.Windows.Input.Cursors.Hand };
                    System.Windows.Automation.AutomationProperties.SetName(b, c == '\b' ? Dil.T("Sil") : c == '\n' ? Dil.T("Onayla") : c.ToString());
                    b.MouseEnter += (a, e) => b.Background = Theme.OnDark(34);
                    b.MouseLeave += (a, e) => b.Background = Theme.OnDark(18);
                    b.MouseLeftButtonDown += (a, e) => { Touch(); Press(c); };
                    pad.Children.Add(b);
                }
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(clock); sp.Children.Add(date); sp.Children.Add(message);
                dots.RenderTransform = shake;
                sp.Children.Add(dots); sp.Children.Add(pad);
                layers.Children.Add(new Viewbox { Child = sp, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(24) });
            }

            /// <summary>Ekrani tam kapla ve en ustte kal.</summary>
            public void Cover()
            {
                var h = new WindowInteropHelper(this).EnsureHandle();
                SetWindowPos(h, (IntPtr)(-1), screen.Bounds.left, screen.Bounds.top, screen.Width, screen.Height, 0x10);
            }

            public void Show(string msg, int count, bool alarm)
            {
                var n = DateTime.Now;
                clock.Text = n.ToString("HH:mm");
                date.Text = n.ToString(Dil.T("d MMMM dddd", "dddd, d MMMM"), Dil.Culture);
                message.Text = msg;
                // yavas, sabit renk gecisi: hizli yanip sonme yok
                back.Color = alarm ? Color.FromArgb(hasImage ? (byte)215 : (byte)255, 0x6E, 0x15, 0x15) : LockBackground.Tint(hasImage);
                if (dots.Children.Count != Math.Max(MinPin, count)) { dots.Children.Clear(); for (int i = 0; i < Math.Max(MinPin, count); i++) dots.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(7, 0, 7, 0) }); }
                for (int i = 0; i < dots.Children.Count; i++) ((Border)dots.Children[i]).Background = i < count ? Fg : Theme.OnDark(50);
            }

            public void Wrong()
            {
                if (!Theme.Motion) return;
                var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();
                double[] xs = { 0, -10, 9, -6, 4, 0 };
                for (int i = 0; i < xs.Length; i++) a.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(xs[i], TimeSpan.FromMilliseconds(i * 55)));
                shake.BeginAnimation(TranslateTransform.XProperty, a);
            }

            public void ForceClose() { closing = true; Close(); }

            [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        }
    }
}
