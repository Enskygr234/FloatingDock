using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>Ilk acilis: surat uyanir, selam verir ve uc kisa soru sorar (stil, Windows ile acilis, telefon).</summary>
    class Welcome : Window
    {
        /// <summary>CI: FD_WELCOME_TEST=1 ekrani acar ve adimlari kendi gezer.</summary>
        public static bool Test => Environment.GetEnvironmentVariable("FD_WELCOME_TEST") == "1";
        static Welcome instance;
        public static void Open()
        {
            try { if (instance == null) { instance = new Welcome(); instance.Show(); } instance.Activate(); }
            catch (Exception ex) { Program.Log(ex); }
        }

        const int Steps = 4;
        int step; bool leaving;
        readonly Viewbox face = new Viewbox { Height = 118 };
        readonly TextBlock title = Flyout.Text("", 28, Theme.TextPrimary, Theme.Heavy), text = Flyout.Text("", 15, Theme.TextSecondary);
        readonly StackPanel body = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };
        readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly Grid nav = new Grid();
        Settings S => Settings.Current;

        Welcome()
        {
            Title = Dil.T("Winterdeck'e hoş geldin");
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            FontFamily = Theme.Ui; TextElement.SetFontFamily(this, Theme.Ui); TextElement.SetFontWeight(this, Theme.Regular); UseLayoutRounding = true;
            var wa = SystemParameters.WorkArea;
            Width = Math.Min(700, wa.Width - 20); Height = Math.Min(640, wa.Height - 20);
            Left = wa.Left + (wa.Width - Width) / 2; Top = wa.Top + (wa.Height - Height) / 2;
            if (S.WelcomeAgain) { S.WelcomeAgain = false; S.SaveQuiet(); }
            Closed += (s, e) => { if (Application.Current?.Dispatcher.HasShutdownStarted != true && !leaving) S.Save(); instance = null; };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Enter) Go(1); };

            const double R = 30;
            var card = new Grid { Margin = new Thickness(20) };
            card.Children.Add(new Border { CornerRadius = new CornerRadius(R), Background = Theme.Brush(Theme.Background), Effect = Theme.ClayShadow(36, 10) });
            var root = new Grid { Margin = new Thickness(36, 34, 36, 26) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var drag = new Border { Background = Brushes.Transparent, Child = face };
            drag.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 1) try { DragMove(); } catch { } };
            root.Children.Add(drag);
            title.TextAlignment = text.TextAlignment = TextAlignment.Center; title.TextWrapping = text.TextWrapping = TextWrapping.Wrap;
            title.Margin = new Thickness(0, 18, 0, 6);
            var mid = new StackPanel { Children = { title, text, body } };
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = mid, Focusable = false };
            Grid.SetRow(scroll, 1); root.Children.Add(scroll);
            nav.Margin = new Thickness(0, 14, 0, 0); Grid.SetRow(nav, 2); root.Children.Add(nav);
            card.Children.Add(root);
            Content = card;
            Render();
            // uyku -> saskin -> keyifli
            Face("asleep"); After(1400, () => { if (step == 0) Face("surprised"); }); After(2100, () => { if (step == 0) Face("happy"); });
            if (Test) for (int i = 1; i < Steps; i++) After(4000 + 6000 * i, () => Go(1));
        }

        static void After(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }

        void Face(string mood)
        {
            face.Child = Eyes.Sample("face", mood);
            if (!Theme.Motion) return;
            var st = new ScaleTransform(1, 1); face.RenderTransformOrigin = new Point(0.5, 0.5); face.RenderTransform = st;
            var a = new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut } };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        void Go(int d)
        {
            if (step + d >= Steps) { Close(); return; }
            step = Math.Max(0, step + d); Render();
            Face(step == 1 ? "normal" : step == 2 ? "sleepy" : "happy");
        }

        void Render()
        {
            body.Children.Clear();
            face.Height = step == 1 ? 92 : 156; title.Margin = new Thickness(0, step == 1 ? 12 : 26, 0, 6);
            if (step == 0)
            {
                title.Text = Dil.F("Selam, ben {0}!", S.FaceName.Length > 0 ? S.FaceName : "Winterdeck");
                text.Text = Dil.T("Altta dock, üstte ben varım. Dürtersen gülerim, çok dürtersen kızarım. Üç kısa ayar yapalım, bir dakika sürmez.");
                var dil = Flyout.Segmented(new[] { "Türkçe", "English" }, Dil.En ? 1 : 0, i =>
                {
                    if (i == 1 == Dil.En) return;
                    S.Language = i == 1 ? "en" : "tr"; S.WelcomeAgain = true; S.SaveQuiet(); leaving = true; Settings.Restart(); // kapanirken Save dock'u yeniden dizmesin
                });
                if (dil is FrameworkElement de) { de.HorizontalAlignment = HorizontalAlignment.Center; de.Margin = new Thickness(0, 14, 0, 0); }
                body.Children.Add(dil);
            }
            else if (step == 1)
            {
                title.Text = Dil.T("Ne giyeyim?"); text.Text = Dil.T("Beğendiğine tıkla. Sonra istediğin zaman değiştirirsin.");
                var w = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
                foreach (var (key, name, _) in CapsuleStyle.All)
                {
                    var k = key; bool on = CapsuleStyle.Now == k;
                    var smp = CapsuleStyle.Sample(k, 2); smp.Margin = new Thickness(8);
                    var sp = new StackPanel { Width = 156, Margin = new Thickness(8, 6, 8, 7) };
                    sp.Children.Add(new Viewbox { Height = 38, Child = smp, StretchDirection = StretchDirection.DownOnly, IsHitTestVisible = false });
                    var t = Flyout.Text(name, 13, Theme.TextPrimary, on ? Theme.Bold : Theme.Regular); t.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(t);
                    var b = Flyout.Clickable(sp, () => { if (k == "newyear" && S.TopStyle != "newyear") S.TopStyleBefore = S.TopStyle; S.TopStyle = k; S.Save(); Render(); Face("happy"); }, Theme.RadiusLg, on ? Theme.SurfaceSelected : Theme.SurfaceIdle);
                    b.BorderBrush = on ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeSubtle); b.Margin = new Thickness(4);
                    System.Windows.Automation.AutomationProperties.SetName(b, name + (on ? Dil.T(", seçili") : ""));
                    w.Children.Add(b);
                }
                body.Children.Add(w);
            }
            else if (step == 2)
            {
                title.Text = Dil.T("Bilgisayarla birlikte uyanayım mı?"); text.Text = Dil.T("Açarsan Windows açılınca ben de gelirim.");
                var tog = new Toggle(Dil.T("Windows açılışında başlat")) { IsOn = AutoStart.IsEnabled };
                tog.Changed += v => { try { AutoStart.Set(v); } catch (Exception ex) { Program.Log(ex); } tog.IsOn = AutoStart.IsEnabled; Face(v ? "happy" : "sleepy"); };
                body.Children.Add(RowOf(Dil.T("Windows açılışında başlat"), null, tog));
                var p = Environment.ProcessPath ?? "";
                if (p.Contains("\\Downloads\\", StringComparison.OrdinalIgnoreCase) || p.Contains("\\Temp\\", StringComparison.OrdinalIgnoreCase))
                    body.Children.Add(RowOf(Dil.T("Dosyam İndirilenler'de duruyor"), Dil.T("Silinirse açılamam. Beni Belgeler gibi kalıcı bir yere taşı, oradan açıp bu ayarı öyle aç"), null));
            }
            else
            {
                title.Text = Dil.T("Telefonunu da bağlayalım mı?"); text.Text = Dil.T("Mesajlar buraya gelir, buradan cevap yazarsın. Dosya ve pano da iki yönde geçer. Android 8 ve üstü.");
                var b = Flyout.SecondaryButton(Dil.T("Telefonu bağla"), () => { Close(); Hub.OpenPhonePanel?.Invoke(); }); b.HorizontalAlignment = HorizontalAlignment.Center;
                body.Children.Add(b);
                var tip = Flyout.Text(Dil.T("Ayarlar için dock'un boş yerine sağ tıkla."), 13, Theme.TextTertiary); tip.TextAlignment = TextAlignment.Center; tip.Margin = new Thickness(0, 22, 0, 0);
                body.Children.Add(tip);
            }
            dots.Children.Clear();
            for (int i = 0; i < Steps; i++) dots.Children.Add(new Border { Width = i == step ? 22 : 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 6, 0), Background = i == step ? Theme.Brush(Theme.Accent) : Theme.Ink(Theme.StrokeDefault) });
            nav.Children.Clear(); nav.Children.Add(dots);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var back = Flyout.SecondaryButton(step == 0 ? Dil.T("Atla") : Dil.T("Geri"), () => { if (step == 0) Close(); else Go(-1); }); back.Margin = new Thickness(0, 0, 8, 0);
            btns.Children.Add(back); btns.Children.Add(Flyout.PrimaryButton(step == Steps - 1 ? Dil.T("Bitti") : step == 0 ? Dil.T("Başlayalım") : Dil.T("Devam"), () => Go(1)));
            nav.Children.Add(btns);
        }

        static UIElement RowOf(string t, string d, UIElement c)
        {
            var g = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(Flyout.Text(t, 15, Theme.TextPrimary, Theme.Bold));
            if (d != null) { var x = Flyout.Text(d, 13, Theme.TextTertiary); x.TextWrapping = TextWrapping.Wrap; sp.Children.Add(x); }
            g.Children.Add(sp); if (c != null) { Grid.SetColumn(c, 1); g.Children.Add(c); }
            var b = Flyout.Card(g, 0); b.Margin = new Thickness(20, 3, 20, 3); return b;
        }
    }
}
