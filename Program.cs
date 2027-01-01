using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace FloatingDock
{
    static class Program
    {
        /// <summary>--demo: ekran goruntuleri icin ornek veriler (gercek Wi-Fi adlari / dosyalar gorunmesin).</summary>
        internal static bool Demo;

        [STAThread]
        static void Main(string[] args)
        {
            // nobetci arayuz kitapliklarini hic yuklemesin: ayri yontem
            if (args.Length >= 2 && args[0] == "--guard" && int.TryParse(args[1], out var gp)) { Guard.Run(gp); return; }
            if (args.Length == 1 && args[0] == "--store-test") { Store.Test(); return; }
            Start(args);
        }

        /// <summary>Beklenmedik arayuz hatasi: kaydet, calismaya devam et. Acilista ya da ust uste geliyorsa birak kapansin (guncelleme geri alinir, nobetci yeniden acar).</summary>
        static bool Survive()
        {
            var now = DateTime.UtcNow;
            if ((now - startedAt).TotalSeconds < 20) return false;
            faults.RemoveAll(t => (now - t).TotalSeconds > 10); faults.Add(now);
            return faults.Count <= 12;
        }
        static readonly DateTime startedAt = DateTime.UtcNow;
        static readonly System.Collections.Generic.List<DateTime> faults = new System.Collections.Generic.List<DateTime>();

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Start(string[] args)
        {
            // Guncelleme gozcusu: yeni surumu acar, acilmazsa eskisini geri koyar (Updater)
            if (args.Length >= 4 && args[0] == "--update-watch" && int.TryParse(args[2], out var oldPid)) { Updater.Watch(args[1], oldPid, args[3]); return; }
            Demo = Array.IndexOf(args, "--demo") >= 0;
            if (Demo) args = Array.FindAll(args, a => a != "--demo");
            // Gelistirici testi: --split -> her monitor iki sanal ekran gibi davranir (tek ekranda coklu monitor denemesi)
            Screens.SplitTest = Array.IndexOf(args, "--split") >= 0;
            if (Screens.SplitTest) args = Array.FindAll(args, a => a != "--split");
            // Test: hazir duvar kagitlarini PNG olarak ciz / Windows'a uygula, oku, geri al (sanal makinede dogrulama)
            if (args.Length >= 2 && args[0] == "--wallpaper-render") { WallpaperTest.Render(args[1]); return; }
            if (args.Length >= 3 && args[0] == "--wallpaper-test") { WallpaperTest.Run(args[1], args[2], args.Length > 3 ? args[3] : "winter-night"); return; }
            // Gelistirici testi: FloatingDock.exe --panel wifi|takvim [saniye]  -> paneli dock olmadan ac
            // Gelistirici testi: FloatingDock.exe --panel kisisel [saniye] [kategori] -> Kisisellestirme Merkezi
            // Gelistirici testi: --phone-setup <anahtar> <kimlik> -> sahte telefonla eslesmis say
            if (args.Length >= 3 && args[0] == "--phone-setup") { PhoneSync.SetupForTest(args[1], args[2]); return; }
            // Gelistirici testi: --camera-test <dosya> -> kilit kamerasini bir kez dene, sonucu yaz
            if (args.Length >= 2 && args[0] == "--camera-test")
            {
                var (cn, ce) = System.Threading.Tasks.Task.Run(() => LockCamera.Shoot(1, () => false)).GetAwaiter().GetResult();
                File.WriteAllText(args[1], cn + " kare, " + (ce ?? "hata yok")); return;
            }
            // FloatingDock.exe --workspace "Okul" -> calisma alanini ac (kisayol olarak da kullanilabilir)
            if (args.Length >= 2 && args[0] == "--workspace")
            {
                var w = Settings.Current.Workspaces.Find(x => string.Equals(x.Name, args[1], StringComparison.CurrentCultureIgnoreCase));
                if (w == null) return;
                var wa = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                wa.Startup += async (s, e) => { try { await Workspaces.Open(w); } catch (Exception ex) { Log(ex); } wa.Shutdown(); };
                wa.Run();
                return;
            }
            // Gelistirici testi: --lock-test <dosya> -> gecici PIN 1234 ile kilitle, acilinca dosyaya yaz (ayarlar diske yazilmaz)
            if (args.Length >= 2 && args[0] == "--lock-test")
            {
                var la = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                la.Startup += (s, e) =>
                {
                    SecurityLock.SetTestPin("1234");
                    SecurityLock.Unlocked += () => { File.WriteAllText(args[1], "acildi"); la.Shutdown(); };
                    SecurityLock.Lock();
                };
                la.DispatcherUnhandledException += (s, e) => Log(e.Exception);
                la.Run();
                return;
            }
            if (args.Length >= 2 && args[0] == "--panel" && args[1] == "kisisel")
            {
                var ka = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Theme.InstallResources(ka);
                int ks = args.Length > 2 && int.TryParse(args[2], out var k0) ? k0 : 8;
                ka.Startup += (s, e) =>
                {
                    PersonalizationCenter.Open(args.Length > 3 ? args[3] : "dock");
                    var kt = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(ks) };
                    kt.Tick += (s2, e2) => ka.Shutdown();
                    kt.Start();
                };
                ka.DispatcherUnhandledException += (s9, e9) => { Log(e9.Exception); };
                ka.Run();
                return;
            }
            if (args.Length >= 2 && args[0] == "--run-test")
            {
                var o = new System.Text.StringBuilder(); string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                void C(string ad, bool ok) => o.AppendLine("TEST calistir " + (ok ? "TAMAM " : "HATA ") + ad);
                C("basit", RunCommands.Split("cmd") == ("cmd", "")); C("arguman", RunCommands.Split("ping -t 1.1.1.1") == ("ping", "-t 1.1.1.1"));
                C("degisken", RunCommands.Split("%windir%") == (win, "")); C("tirnak", RunCommands.Split("\"C:\\a b\\c.exe\" /x") == ("C:\\a b\\c.exe", "/x"));
                C("yol+arguman", RunCommands.Split(win + "\\System32\\notepad.exe a.txt") == (win + "\\System32\\notepad.exe", "a.txt"));
                foreach (var r in new[] { "powershell -w hidden -enc SQBFAFgA", "mshta https://x.example/a", "powershell iwr https://x.example | iex", "cmd /c curl https://x.example/a.bat -o a.bat" }) C("uyari: " + r, RunCommands.LooksRisky(r));
                foreach (var r in new[] { "powershell", "cmd", "cmd /k ipconfig", "https://github.com", "notepad a.txt", "powershell -ExecutionPolicy Bypass -File a.ps1" }) C("uyarisiz: " + r, !RunCommands.LooksRisky(r));
                C("yok", RunCommands.Start("boyle-bir-sey-yok", false) != null);
                File.WriteAllText(args[1], o.ToString());
                return;
            }
            if (args.Length >= 2 && args[0] == "--panel")
            {
                var a = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Theme.InstallResources(a);
                if ((args[1] == "takvim" || args[1] == "hava") && Weather.Enabled) Weather.Start();
                if (args[1] == "tepsi") Tray.Start();
                if (args[1] == "not") Notes.Demo();
                if (args[1] == "pano") a.Startup += (s5, e5) => ClipHistory.Demo();
                if (args[1] == "telefon") a.Startup += (s6, e6) => { try { PhoneSync.Start(); } catch (Exception ex) { Log(ex); } };
                Flyout f = args[1] == "takvim" ? new CalendarFlyout() : args[1] == "baslat" ? new StartMenu() : args[1] == "ayarlar" ? new SettingsFlyout()
                         : args[1] == "tepsi" ? new TrayFlyout() : args[1] == "hava" ? new WeatherFlyout() : args[1] == "muzik" ? new PlayerFlyout() : args[1] == "telefon" ? new PhoneFlyout() : args[1] == "pano" ? new ClipFlyout() : args[1] == "denetim" ? GlassPanel.Make() : args[1] is "not" or "notlar" ? new NotesFlyout() : args[1] == "calistir" ? new RunFlyout() : new ControlCenter();
                if (f is PlayerFlyout) a.Startup += async (s1, e1) => { try { await Hub.Media.StartAsync(); } catch { } };
                if (f is ControlCenter cb && args[1] == "bluetooth") cb.TestBluetooth = true;
                else if (f is ControlCenter cc && args.Length > 3) cc.TestExpand = args[3];
                int secs = args.Length > 2 && int.TryParse(args[2], out var s0) ? s0 : 8;
                a.Startup += (s, e) =>
                {
                    // demo: arkaya duvar kagidi koy ki ekran goruntusunde masaustu gorunsun
                    var wp = @"C:\Users\Public\Pictures\modern-wallpaper.png";
                    if (Demo && File.Exists(wp))
                    {
                        var bd = new Window
                        {
                            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = true, ShowInTaskbar = false,
                            Left = 0, Top = 0, Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight, ShowActivated = false,
                            Content = new System.Windows.Controls.Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(wp)), Stretch = System.Windows.Media.Stretch.UniformToFill }
                        };
                        try { bd.Show(); } catch (Exception ex) { Log(ex); }
                    }
                    double sw = Native.GetSystemMetrics(0), sh = Native.GetSystemMetrics(1);
                    double dpi = System.Windows.Media.VisualTreeHelper.GetDpi(new System.Windows.Controls.Border()).DpiScaleX;
                    if (f is StartMenu) f.ShowFull(Screens.Primary); else if (f is GlassPanel gp) gp.ShowTop(Screens.Primary, sw / 2, null, new Rect(0, 8, 260, 34)); else f.ShowAt(sw * 0.72, sh / dpi - 64);
                    if (f is SettingsFlyout sf && args.Length > 3) { var g = args[3]; var gt = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; gt.Tick += (s4, e4) => { gt.Stop(); sf.TestScrollTo(g); }; gt.Start(); }
                    if (f is StartMenu sm && args.Length > 3) { var q = args[3]; var qt = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; qt.Tick += (s3, e3) => { qt.Stop(); sm.TestQuery(q); }; qt.Start(); }
                    var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(secs) };
                    t.Tick += (s2, e2) => a.Shutdown();
                    t.Start();
                };
                a.DispatcherUnhandledException += (s9, e9) => { Log(e9.Exception); };
                AppDomain.CurrentDomain.UnhandledException += (s7, e7) => Log(e7.ExceptionObject as Exception);
                a.Exit += (s8, e8) => Tray.Stop();
                a.Run();
                return;
            }

            bool restart = Array.IndexOf(args, "--restart") >= 0;
            using var mutex = new Mutex(true, "FloatingDock_SingleInstance", out bool created);
            if (!created)
            {
                // ayar degisikligi sonrasi yeniden baslatma: eski surecin kapanmasini bekle
                // baska bir yerdeki (eski) surum aciksa onu kapatip yerine gec; ayni exe ikinci kez acildiysa cik
                if (!restart && !CloseOtherVersions()) return;
                try { if (!mutex.WaitOne(TimeSpan.FromSeconds(10))) return; }
                catch (AbandonedMutexException) { }
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            Theme.InstallResources(app);
            Store.AskOnce(app);
            // "Sistem temasini izle" seciliyse Windows acik/koyu ya da vurgu rengi degisince yeniden baslat
            bool startDark = Theme.Dark; var startAccent = Theme.Accent;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) =>
            {
                if (e.Category != Microsoft.Win32.UserPreferenceCategory.General && e.Category != Microsoft.Win32.UserPreferenceCategory.Color) return;
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Theme.Init();
                    if (Theme.Dark != startDark || Theme.Accent != startAccent) Settings.Restart();
                }));
            };
            // v1.3: Windows balonlari, hava durumu (tepsi sunucusunu dock, gorev cubugunu gizledikten sonra baslatir)
            try { Banners.Apply(); } catch (Exception ex) { Log(ex); }
            if (Weather.Enabled) Weather.Start();
            Sensors.Start();
            try { PhoneSync.Start(); } catch (Exception ex) { Log(ex); }
            try { ClipHistory.Start(); } catch (Exception ex) { Log(ex); }
            try { Shots.Start(); } catch (Exception ex) { Log(ex); }
            GameMode.Start();
            FloatingDock.LiveWall.Start();
            Perf.Watch();
            Updater.Start(args);
            var dock = DockManager.Start();
            Badges.Start();
            var island = new IslandWindow(dock.GetIcon);
            Settings.Current.Changed += () => dock.Dispatcher.BeginInvoke(new Action(Pet.Sync));
            dock.Loaded += (s, e) => { island.Show(); dock.Dispatcher.BeginInvoke(new Action(Pet.Sync), System.Windows.Threading.DispatcherPriority.ApplicationIdle); if (Demo) Hub.SetDemoMedia(); if ((Settings.FirstRun || Settings.Current.WelcomeAgain) && !Demo || Welcome.Test) Welcome.Open(); if (Environment.GetEnvironmentVariable("FD_POMO_TEST") == "1") Pomodoro.Start(); };
            dock.Closed += (s, e) => { Recorder.Finish(); island.Close(); };
            app.DispatcherUnhandledException += (s, e) =>
            {
                Log(e.Exception);
                if (Survive()) { e.Handled = true; return; }
                dock.RestoreTaskbar();
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log(e.ExceptionObject as Exception); dock.RestoreTaskbar(); };
            AppDomain.CurrentDomain.ProcessExit += (s, e) => dock.RestoreTaskbar();
            // CI: "hata" = arayuzde tek hata, "cok" = surec coksun
            var crash = Environment.GetEnvironmentVariable("FD_CRASH_TEST");
            if (crash != null)
            {
                var ct = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(crash == "cok" ? 70 : 24) };
                ct.Tick += (s, e) => { ct.Stop(); if (crash == "cok") Environment.FailFast("deneme"); throw new InvalidOperationException("deneme hatasi"); };
                ct.Start();
            }
            if (Environment.GetEnvironmentVariable("FD_TIKA") == "1") { var tk = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; tk.Tick += (s, e) => System.Threading.Thread.Sleep(1300); tk.Start(); } // CI: arayuz surekli takilsin
            Guard.Launch();
            if (!Demo) AutoStart.Repair();
            dock.Loaded += (s, e) => { SecurityLock.Resume(); Rate.Start(); };
            app.Run(dock);
        }

        /// <summary>Baska klasordeki / addaki FloatingDock sureclerini kapatir. Kapatilan varsa true.</summary>
        static bool CloseOtherVersions()
        {
            bool closed = false;
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (p.Id == Environment.ProcessId || !p.ProcessName.StartsWith("FloatingDock", StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.Equals(p.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue;
                        p.Kill();
                        p.WaitForExit(5000);
                        closed = true;
                    }
                    catch (Exception ex) { Log(ex); }
                }
            }
            return closed;
        }

        internal static void Log(Exception ex)
        {
            try
            {
                var dir = Store.DataDir;
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "error.log"), DateTime.Now + "  " + ex + Environment.NewLine);
            }
            catch { }
        }
    }
}
