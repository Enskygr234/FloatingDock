using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FloatingDock
{
    /// <summary>
    /// Microsoft Store (MSIX) paketi olarak calisiyor muyuz? Store'da: guncellemeyi Store yapar, acilista baslatma Windows'un
    /// StartupTask'i ile olur, gorev cubugu yalniz kullanici onaylayinca gizlenir (Store kurali 10.2.8), baska programlarin
    /// kayit defteri ayarlarina dokunan secenekler gizlenir (paketin yazdiklari zaten Windows'a ulasmaz).
    /// </summary>
    static class Store
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFamilyName(ref int len, StringBuilder name);
        static readonly string family = Family();
        static string Family()
        {
            try { int n = 256; var b = new StringBuilder(n); return GetCurrentPackageFamilyName(ref n, b) == 0 ? b.ToString() : null; }
            catch { return null; }
        }
        public static bool Packaged => family != null;

        /// <summary>Ayarlar, gunluk, duvar kagitlari. Pakette gercek yol: Windows (Gezgin) duvar kagidini gorebilsin.</summary>
        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Packaged ? Path.Combine("Packages", family, "LocalState") : "FloatingDock");

        /// <summary>Windows gorev cubugunu gizleme izni. Store disinda dock her zamanki gibi gizler.</summary>
        public static bool HidesTaskbar => !Packaged || Settings.Current.StoreHideTaskbar;

        /// <summary>Acikken kaldirilirsa gorev cubugunu geri getiren kucuk surec (store/temizlik). Paketin disinda calissin diye gecici klasorden baslar.</summary>
        public static void LaunchCleaner(string state)
        {
            if (!Packaged || !HidesTaskbar) return;
            try
            {
                var from = Path.Combine(AppContext.BaseDirectory, "FloatingDockTemizlik.exe"); if (!File.Exists(from)) return;
                var dir = Path.Combine(Path.GetTempPath(), "FloatingDock"); Directory.CreateDirectory(dir);
                var to = Path.Combine(dir, "FloatingDockTemizlik.exe");
                try { File.Copy(from, to, true); } catch (IOException) { } // onceki hala kapaniyor: ayni dosya
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(to, Environment.ProcessId + " \"" + state + "\"") { UseShellExecute = false, WorkingDirectory = dir });
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Siteden indirilen surumden gecenlerin ayarlari gelsin (bir kez).</summary>
        public static void Import()
        {
            if (!Packaged) return;
            try
            {
                Directory.CreateDirectory(DataDir);
                var to = Path.Combine(DataDir, "settings.json");
                var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FloatingDock");
                if (File.Exists(to) || !File.Exists(Path.Combine(old, "settings.json"))) return;
                File.Copy(Path.Combine(old, "settings.json"), to);
                if (File.Exists(Path.Combine(old, "start-pins.txt"))) File.Copy(Path.Combine(old, "start-pins.txt"), Path.Combine(DataDir, "start-pins.txt"), true);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        /// <summary>Ilk acilis: hicbir sey degistirmeden once sor.</summary>
        public static void AskOnce(Application app)
        {
            if (!Packaged || Settings.Current.StoreAsked) return;
            var was = app.ShutdownMode; app.ShutdownMode = ShutdownMode.OnExplicitShutdown; // soru penceresi kapaninca uygulama kapanmasin
            var w = new Window
            {
                Title = "Winterdeck", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = Theme.Ui, UseLayoutRounding = true
            };
            bool hide = false;
            var sp = new StackPanel { Width = 460, Margin = new Thickness(34, 30, 34, 26) };
            sp.Children.Add(new Viewbox { Height = 110, Child = Eyes.Sample("face", "happy"), Margin = new Thickness(0, 0, 0, 16) });
            void Line(string s, double size, bool head)
            {
                var t = Flyout.Text(s, size, head ? Theme.TextPrimary : Theme.TextSecondary, head ? Theme.Heavy : Theme.Regular);
                t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 0, 0, 10); sp.Children.Add(t);
            }
            Line(Dil.T("Görev çubuğunun yerine geçeyim mi?"), 24, true);
            Line(Dil.T("Evet dersen Windows görev çubuğu gizlenir ve Windows tuşu benim Başlat menümü açar. Beni kapatınca ikisi de eski hâline döner."), 15, false);
            Line(Dil.T("Hayır dersen görev çubuğun yerinde kalır, ben onun üstünde dururum. Bunu sonra ayarlardan değiştirebilirsin."), 15, false);
            var yes = Flyout.PrimaryButton(Dil.T("Evet, yerine geç"), () => { hide = true; w.Close(); });
            var no = Flyout.SecondaryButton(Dil.T("Hayır, kalsın"), () => w.Close()); no.Margin = new Thickness(0, 0, 10, 0);
            sp.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0), Children = { no, yes } });
            w.Content = new Border { CornerRadius = new CornerRadius(30), Background = Theme.Brush(Theme.Background), Margin = new Thickness(20), Child = sp, Effect = Theme.ClayShadow(36, 10) };
            w.ShowDialog();
            Settings.Current.StoreHideTaskbar = hide; Settings.Current.StoreAsked = true; Settings.Current.Save();
            app.MainWindow = null; app.ShutdownMode = was;
        }

        /// <summary>CI: paketin icinden acilista baslatma, duvar kagidi ve muzik erisimi.</summary>
        public static void Test()
        {
            var o = new StringBuilder();
            void Try(string ad, Func<string> f) { try { o.AppendLine("TEST " + ad + " : " + f()); } catch (Exception ex) { o.AppendLine("TEST " + ad + " : HATA " + ex.Message); } }
            Try("acilista baslatma", () => { AutoStart = true; bool a = AutoStart; AutoStart = false; return a && !AutoStart ? "TAMAM" : "HATA acik=" + a; });
            Try("muzik bilgisi", () => { Task.Run(async () => await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync()).GetAwaiter().GetResult(); return "TAMAM"; });
            Try("bluetooth ve radyo", () => "TAMAM izin=" + Task.Run(async () => await Windows.Devices.Radios.Radio.RequestAccessAsync()).GetAwaiter().GetResult());
            File.WriteAllText(Path.Combine(DataDir, "store-test.txt"), o.ToString());
        }

        // ---- Windows acilisinda baslatma ----
        const string Task_ = "FloatingDockStartup";
        static Windows.ApplicationModel.StartupTask Startup() => Task.Run(async () => await Windows.ApplicationModel.StartupTask.GetAsync(Task_)).GetAwaiter().GetResult();
        public static bool AutoStart
        {
            get
            {
                try { return Startup().State is Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy; }
                catch (Exception ex) { Program.Log(ex); return false; }
            }
            set
            {
                try
                {
                    var t = Startup();
                    if (!value) { t.Disable(); return; }
                    var st = Task.Run(async () => await t.RequestEnableAsync()).GetAwaiter().GetResult();
                    // kullanici Gorev Yoneticisi'nden kapattiysa yalniz Windows ayarlarindan acilabilir
                    if (st == Windows.ApplicationModel.StartupTaskState.DisabledByUser) WindowsStart.OpenSettings("ms-settings:startupapps");
                }
                catch (Exception ex) { Program.Log(ex); }
            }
        }
    }
}
