using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FloatingDock
{
    /// <summary>Calistir komutlari: adlar, gecmis ve baslatma.</summary>
    static class RunCommands
    {
        /// <summary>Sik kullanilanlar: komut, adi, simge.</summary>
        public static readonly (string cmd, string name, string glyph)[] Known =
        {
            ("cmd", Dil.T("Komut İstemi"), "\uE756"), ("powershell", "PowerShell", "\uE756"), ("notepad", Dil.T("Not Defteri"), "\uE70F"), ("calc", Dil.T("Hesap Makinesi"), "\uE8EF"),
            ("taskmgr", Dil.T("Görev Yöneticisi"), "\uE9D9"), ("control", Dil.T("Denetim Masası"), "\uE713"), ("ms-settings:", Dil.T("Ayarlar"), "\uE713"), ("explorer", Dil.T("Dosya Gezgini"), "\uEC50"),
            ("%temp%", Dil.T("Geçici dosyalar"), "\uE8B7"), ("%appdata%", Dil.T("Uygulama verileri"), "\uE8B7"), ("shell:startup", Dil.T("Başlangıç klasörü"), "\uE8B7"), ("shell:downloads", Dil.T("İndirilenler"), "\uE896"),
            ("mspaint", "Paint", "\uE790"), ("snippingtool", Dil.T("Ekran Alıntısı Aracı"), "\uE8C6"), ("devmgmt.msc", Dil.T("Aygıt Yöneticisi"), "\uE772"), ("diskmgmt.msc", Dil.T("Disk Yönetimi"), "\uEDA2"),
            ("services.msc", Dil.T("Hizmetler"), "\uE912"), ("ncpa.cpl", Dil.T("Ağ bağlantıları"), "\uE968"), ("appwiz.cpl", Dil.T("Program kaldır"), "\uE74D"), ("msinfo32", Dil.T("Sistem bilgisi"), "\uE946"),
            ("winver", Dil.T("Windows sürümü"), "\uE946"), ("dxdiag", Dil.T("DirectX tanılama"), "\uE7FC"), ("regedit", Dil.T("Kayıt Defteri"), "\uE943"), ("msconfig", Dil.T("Sistem Yapılandırması"), "\uE912"),
        };

        public static (string name, string glyph) Describe(string cmd)
        {
            var k = Known.FirstOrDefault(x => string.Equals(x.cmd, cmd, StringComparison.OrdinalIgnoreCase));
            if (k.cmd != null) return (k.name, k.glyph);
            if (Regex.IsMatch(cmd, @"^(https?://|www\.)", RegexOptions.IgnoreCase)) return (null, "\uE774");
            return (null, cmd.Contains('\\') ? "\uE8B7" : "\uE756");
        }

        /// <summary>Once bizim gecmis, sonra Windows'un kendi Calistir gecmisi (yalniz okunur).</summary>
        public static List<string> History()
        {
            if (Program.Demo) return new List<string> { "cmd", "%temp%", "taskmgr", "ncpa.cpl", "https://enskygr234.github.io", "winver" };
            var l = new List<string>(Settings.Current.RunHistory);
            if (Settings.Current.RunWindowsHistory)
                try
                {
                    using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU");
                    foreach (var c in (k?.GetValue("MRUList") as string) ?? "")
                        if (k.GetValue(c.ToString()) is string v) l.Add(v.EndsWith("\\1", StringComparison.Ordinal) ? v[..^2] : v);
                }
                catch { }
            return l.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static void Remember(string cmd)
        {
            if (Program.Demo || !Settings.Current.RunKeepHistory) return;
            var h = Settings.Current.RunHistory;
            h.RemoveAll(x => string.Equals(x, cmd, StringComparison.OrdinalIgnoreCase));
            h.Insert(0, cmd);
            if (h.Count > 30) h.RemoveRange(30, h.Count - 30);
            Settings.Current.SaveQuiet();
        }

        static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        static bool IsFile(string p) { try { return File.Exists(p) || File.Exists(p + ".exe"); } catch { return false; } }

        /// <summary>Yazilani Windows gibi ayirir: tirnak, bosluklu yol, %degisken%.</summary>
        public static (string file, string args) Split(string text)
        {
            var s = Environment.ExpandEnvironmentVariables((text ?? "").Trim());
            if (s.StartsWith('"'))
            {
                int q = s.IndexOf('"', 1);
                return q < 0 ? (s[1..], "") : (s[1..q], s[(q + 1)..].Trim());
            }
            if (File.Exists(s) || Directory.Exists(s)) return (s, "");
            for (int i = s.IndexOf(' '); i > 0; i = s.IndexOf(' ', i + 1))
                if (s[..i].IndexOfAny(new[] { '\\', '/' }) >= 0 && IsFile(s[..i])) return (s[..i], s[(i + 1)..].Trim());
            int sp = s.IndexOf(' ');
            return sp < 0 ? (s, "") : (s[..sp], s[(sp + 1)..].Trim());
        }

        /// <summary>
        /// Dolandiricilarin "dogrulama icin Win+R'ye basip yapistir" diye verdigi komutlar: internetten kod indirip calistiranlar.
        /// </summary>
        public static bool LooksRisky(string cmd) =>
            Regex.IsMatch(cmd, @"\b(mshta|curl|bitsadmin|certutil|msiexec|rundll32|regsvr32|wscript|cscript|powershell|pwsh|cmd)\b.*(https?:|hxxp|\\\\[\w.-]+\\)", RegexOptions.IgnoreCase | RegexOptions.Singleline)
            || Regex.IsMatch(cmd, @"\b(powershell|pwsh)\b.*(\s-e(nc|ncodedcommand|c)?\s|\biex\b|invoke-expression|frombase64|downloadstring|\biwr\b|\birm\b|invoke-webrequest|-w(indowstyle)?\s+h)", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        /// <summary>Calistirir; olmadiysa gosterilecek yaziyi dondurur, oldu ya da kullanici vazgecti: null.</summary>
        public static string Start(string text, bool admin)
        {
            var (file, args) = Split(text);
            if (file.Length == 0) return null;
            var inHome = Path.Combine(Home, file);
            if (args.Length == 0 && file.IndexOfAny(Path.GetInvalidPathChars()) < 0 && !file.Contains(':') && Directory.Exists(inHome)) file = inHome;
            string Try(string f, string a)
            {
                try
                {
                    var si = new ProcessStartInfo(f) { Arguments = a, UseShellExecute = true, WorkingDirectory = Home };
                    if (admin) si.Verb = "runas";
                    using (Process.Start(si)) { }
                    return null;
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return null; } // yonetici izni istenince "Hayir" dendi
                catch (Win32Exception ex) when (ex.NativeErrorCode == 2 || ex.NativeErrorCode == 3) { return Dil.F("“{0}” bulunamadı. Adını doğru yazdığına bak ya da Gözat'ı kullan.", text.Trim()); }
                catch (Exception ex) { return ex.Message; }
            }
            var err = Try(file, args);
            if (err != null && args.Length == 0 && Regex.IsMatch(file, @"^[\w-]+(\.[\w-]+)*\.(com|net|org|tr|io|dev|app|gg|tv|me|co|info|edu|gov)([/?:#]|$)", RegexOptions.IgnoreCase)) { admin = false; err = Try("https://" + file, ""); }
            return err;
        }
    }

    /// <summary>Win+R: Windows'un Calistir penceresi yerine Winter Calistir.</summary>
    sealed class RunFlyout : Flyout
    {
        const int Rows = 4;
        readonly TextBox box = new TextBox();
        readonly TextBlock hint = Text(Dil.T("Program, klasör ya da site yaz"), 18, Theme.TextTertiary);
        readonly TextBlock info = Text("", Theme.Caption, Theme.TextTertiary);
        readonly StackPanel list = new StackPanel { Height = Rows * 40 };
        readonly WrapPanel favs = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        List<string> shown = new List<string>();
        int sel = -1;
        bool filling, browsing;
        string warned;

        public RunFlyout() : base("FloatingDockRun")
        {
            Width = 460;
            var root = new StackPanel();
            var head = new Grid { Margin = new Thickness(2, 0, 0, 10) };
            head.Children.Add(SectionTitle(Dil.T("Çalıştır")));
            var set = IconButton("\uE713", Dil.T("Çalıştır ayarları"), () => { HideFlyout(); PersonalizationCenter.Open("calistir"); }, 30, 13);
            set.HorizontalAlignment = HorizontalAlignment.Right; head.Children.Add(set);
            root.Children.Add(head);

            box.FontSize = 18; box.FontFamily = Theme.Ui; box.Foreground = Theme.Fg(); box.CaretBrush = Theme.Fg(); box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0);
            System.Windows.Automation.AutomationProperties.SetName(box, Dil.T("Çalıştırılacak program, klasör ya da site"));
            box.TextChanged += (s, e) => { hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; if (!filling) { sel = -1; warned = null; Say(null); Render(); } };
            hint.IsHitTestVisible = false; hint.Margin = new Thickness(3, 0, 0, 0);
            var g = new Grid(); g.Children.Add(box); g.Children.Add(hint);
            root.Children.Add(new Border { CornerRadius = new CornerRadius(Theme.RadiusLg), Background = Theme.Brush(Theme.Field), Padding = new Thickness(12, 11, 12, 12), Margin = new Thickness(0, 0, 0, 6), Child = g });
            info.TextWrapping = TextWrapping.Wrap; info.MinHeight = 34; info.Margin = new Thickness(4, 0, 4, 6); info.VerticalAlignment = VerticalAlignment.Top;
            root.Children.Add(info);
            root.Children.Add(favs);
            root.Children.Add(list);

            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            void Put(Border b) { b.Margin = new Thickness(8, 0, 0, 0); foot.Children.Add(b); }
            Put(SecondaryButton(Dil.T("Gözat…"), Browse));
            Put(SecondaryButton(Dil.T("Yönetici olarak"), () => Go(true)));
            Put(PrimaryButton(Dil.T("Çalıştır"), () => Go(false)));
            root.Children.Add(foot);
            SetBody(root);

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && box.IsKeyboardFocused)
                {
                    e.Handled = true;
                    Go((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift));
                }
                else if ((e.Key == Key.Down || e.Key == Key.Up) && box.IsKeyboardFocused && shown.Count > 0)
                {
                    e.Handled = true;
                    sel = Math.Clamp(sel + (e.Key == Key.Down ? 1 : -1), 0, shown.Count - 1);
                    Fill(shown[sel]); Render();
                }
            };
        }

        protected override void OnOpening()
        {
            if (browsing) return;
            warned = null; sel = -1; Say(null);
            favs.Children.Clear();
            foreach (var f in Settings.Current.RunFavorites.Where(x => !string.IsNullOrWhiteSpace(x)).Take(8))
            {
                var cmd = f.Trim(); var (name, glyph) = RunCommands.Describe(cmd);
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 6, 12, 6) };
                var ic = Icon(glyph, 13, Theme.TextSecondary); ic.Margin = new Thickness(0, 0, 7, 0); sp.Children.Add(ic);
                var t = Text(name ?? cmd, Theme.Caption, Theme.TextPrimary); t.MaxWidth = 150; sp.Children.Add(t);
                var b = Clickable(sp, () => { Fill(cmd); Go(false); }, 16, Theme.SurfaceIdle);
                b.Margin = new Thickness(0, 0, 6, 6); b.ToolTip = cmd;
                System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Aç: {0}", name ?? cmd));
                favs.Children.Add(b);
            }
            favs.Visibility = favs.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            // Windows gibi: son komut secili gelir, yazmaya baslayinca silinir
            var last = Settings.Current.RunFillLast ? RunCommands.History().FirstOrDefault() : null;
            Fill(last ?? ""); Render(true);
            Dispatcher.BeginInvoke(new Action(() => { Keyboard.Focus(box); box.SelectAll(); }), DispatcherPriority.Input);
        }

        void Fill(string s) { filling = true; box.Text = s; box.CaretIndex = s.Length; filling = false; }

        void Say(string error)
        {
            info.Text = error ?? Dil.T("Enter: çalıştır  ·  Ctrl+Shift+Enter: yönetici olarak");
            info.Foreground = error == null ? Theme.Fg(Theme.TextTertiary) : new SolidColorBrush(Theme.Dark ? Color.FromRgb(0xFF, 0xA3, 0x94) : Color.FromRgb(0xB3, 0x38, 0x2B));
        }

        void Render(bool all = false)
        {
            // oklarla gezerken liste sabit kalir
            if (sel < 0)
            {
                var q = all ? "" : box.Text.Trim();
                var hist = RunCommands.History();
                IEnumerable<string> l = hist;
                if (q.Length > 0)
                    l = hist.Where(h => h.Contains(q, StringComparison.OrdinalIgnoreCase))
                        .Concat(RunCommands.Known.Where(k => k.cmd.StartsWith(q, StringComparison.OrdinalIgnoreCase) || k.name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Select(k => k.cmd));
                else l = hist.Concat(RunCommands.Known.Select(k => k.cmd));
                shown = l.Distinct(StringComparer.OrdinalIgnoreCase).Take(Rows).ToList();
            }
            list.Children.Clear();
            for (int i = 0; i < shown.Count; i++) list.Children.Add(Item(shown[i], i == sel));
        }

        UIElement Item(string cmd, bool on)
        {
            var (name, glyph) = RunCommands.Describe(cmd);
            var g = new Grid { Margin = new Thickness(10, 0, 12, 0), Height = 34 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ic = Icon(glyph, 14, Theme.TextSecondary); ic.HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(ic);
            var t = Text(cmd); Grid.SetColumn(t, 1); g.Children.Add(t);
            if (name != null) { var n = Text(name, Theme.Caption, Theme.TextTertiary); n.Margin = new Thickness(12, 0, 0, 0); Grid.SetColumn(n, 2); g.Children.Add(n); }
            var b = Clickable(g, () => { Fill(cmd); Go(false); }, Theme.RadiusMd, on ? Theme.SurfaceSelected : (byte)0);
            b.Margin = new Thickness(0, 0, 0, 4); b.Height = 36;
            System.Windows.Automation.AutomationProperties.SetName(b, Dil.F("Çalıştır: {0}", cmd));
            return b;
        }

        void Go(bool admin)
        {
            var cmd = box.Text.Trim();
            if (cmd.Length == 0) { Keyboard.Focus(box); return; }
            if (RunCommands.LooksRisky(cmd) && warned != cmd)
            {
                warned = cmd;
                Say(Dil.T("Dikkat: bu komut internetten kod indirip çalıştırabilir. Bir site “buraya yapıştır” dediyse çalıştırma, dolandırıcılıktır. Ne yaptığını biliyorsan bir daha bas."));
                Keyboard.Focus(box); return;
            }
            var err = RunCommands.Start(cmd, admin);
            if (err != null) { Say(err); Keyboard.Focus(box); box.SelectAll(); return; }
            RunCommands.Remember(cmd);
            HideFlyout();
        }

        void Browse()
        {
            browsing = true;
            HideFlyout();
            var d = new OpenFileDialog { Title = Dil.T("Gözat"), Filter = Dil.T("Programlar|*.exe;*.lnk;*.bat;*.cmd;*.msc;*.cpl|Bütün dosyalar|*.*") };
            bool ok = d.ShowDialog() == true;
            if (ok) { Fill(d.FileName.Contains(' ') ? "\"" + d.FileName + "\"" : d.FileName); sel = -1; warned = null; Say(null); Render(); }
            DockWindow.OpenRun(true);
            browsing = false;
            Dispatcher.BeginInvoke(new Action(() => { Keyboard.Focus(box); box.CaretIndex = box.Text.Length; }), DispatcherPriority.Input);
        }
    }
}
