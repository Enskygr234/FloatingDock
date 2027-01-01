using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 Baslat: dock'un devami. Dock oldugu yerden yukari uzar; solda sabitlenen uygulamalar, sagda son dosyalar, ustte arama.
    /// Uygulama listesi, sabitlenenler ve arama tam ekran Baslat'la (StartMenu) ortaktir; tam ekran hali ayarlardan secilebilir.
    /// </summary>
    sealed class DockStart : Flyout
    {
        const double R = 24, Side = 236, Cell = 92;
        readonly StartMenu core;
        readonly RectangleGeometry shape = new RectangleGeometry(new Rect(0, 0, 0, 0), R, R);
        readonly Grid face = new Grid(), rim = new Grid { IsHitTestVisible = false }, trim = new Grid { IsHitTestVisible = false }, middle = new Grid { Margin = new Thickness(10, 10, 10, 4) };
        readonly Border shadow = new Border { CornerRadius = new CornerRadius(R) }, spacer = new Border();
        readonly DockPanel body = new DockPanel();
        readonly TextBox search = new TextBox();
        readonly TextBlock hint = Text(Dil.T("Uygulama, dosya ya da ayar ara"), Theme.BodyLarge, Theme.TextTertiary), allIcon = Icon("\uE71D", 15);
        readonly UniformGrid pins = new UniformGrid { VerticalAlignment = VerticalAlignment.Top };
        readonly StackPanel side = new StackPanel(), all = new StackPanel(), results = new StackPanel(), power = new StackPanel { Orientation = Orientation.Horizontal };
        readonly ScrollViewer pinView, allView, resultView; readonly Grid home = new Grid(); readonly Border sideHost, allBtn;
        readonly DispatcherTimer sureTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        List<(StartApp app, Border row)> shown = new List<(StartApp, Border)>(); int sel; string sure, builtAll, worn; Window dock; Action<bool> bare;

        static ScrollViewer Scroll(UIElement c) => new ScrollViewer { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly, Focusable = false };

        public DockStart(StartMenu core) : base("FloatingDockGrow")
        {
            this.core = core;
            core.Refreshed += () => { var now = Sig(); if (now == seen) return; seen = now; builtAll = null; if (IsVisible) { Pins(); if (search.Text.Length > 0) Search(); } };
            core.Leaving += HideFlyout;

            // ---- arama ----
            search.FontSize = 15; search.FontFamily = Theme.Ui; search.Foreground = Theme.Fg(); search.CaretBrush = Theme.Brush(Theme.Accent); search.SelectionBrush = Theme.Brush(Theme.Accent);
            search.Background = Brushes.Transparent; search.BorderThickness = new Thickness(0); search.Padding = new Thickness(0); search.VerticalContentAlignment = VerticalAlignment.Center;
            System.Windows.Automation.AutomationProperties.SetName(search, Dil.T("Uygulama, dosya ya da ayar ara"));
            search.TextChanged += (s, e) => Search(); hint.IsHitTestVisible = false; hint.Margin = new Thickness(2, 0, 0, 0);
            var sg = new Grid(); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); sg.ColumnDefinitions.Add(new ColumnDefinition()); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var mag = Icon("\uE721", 15); mag.Foreground = Theme.Fg(Theme.TextSecondary); mag.HorizontalAlignment = HorizontalAlignment.Left; sg.Children.Add(mag);
            var box = new Grid { Children = { search, hint } }; Grid.SetColumn(box, 1); sg.Children.Add(box);
            allBtn = Clickable(new Border { Width = 38, Height = 32, Child = allIcon }, () => ShowAll(allView.Visibility != Visibility.Visible), 10); allBtn.ToolTip = Dil.T("Tüm uygulamalar");
            System.Windows.Automation.AutomationProperties.SetName(allBtn, Dil.T("Tüm uygulamalar")); Grid.SetColumn(allBtn, 2); sg.Children.Add(allBtn);
            var well = new Border { Height = 44, Margin = new Thickness(14, 14, 14, 0), CornerRadius = new CornerRadius(12), Background = Theme.Ink(Theme.SurfaceIdle), Padding = new Thickness(14, 0, 5, 0), Child = sg };
            DockPanel.SetDock(well, Dock.Top); body.Children.Add(well);

            // ---- alt: dock'un kendisi icin yer, ustunde ince cizgi ve kullanici / guc satiri ----
            DockPanel.SetDock(spacer, Dock.Bottom); body.Children.Add(spacer);
            var line = new Border { Height = 1, Background = Theme.Ink(Theme.StrokeSubtle), Margin = new Thickness(14, 0, 14, 0) }; DockPanel.SetDock(line, Dock.Bottom); body.Children.Add(line);
            var foot = new Grid { Height = 46, Margin = new Thickness(12, 0, 12, 0) };
            var name = Text(core.UserLabel, Theme.Body, Theme.TextSecondary); name.Margin = new Thickness(10, 7, 10, 7);
            var who = Clickable(name, () => core.Go("ms-settings:accounts"), 10); who.HorizontalAlignment = HorizontalAlignment.Left; who.VerticalAlignment = VerticalAlignment.Center; who.ToolTip = Dil.T("Hesap ayarları"); System.Windows.Automation.AutomationProperties.SetName(who, Dil.T("Hesap ayarları"));
            power.HorizontalAlignment = HorizontalAlignment.Right; power.VerticalAlignment = VerticalAlignment.Center; foot.Children.Add(who); foot.Children.Add(power);
            DockPanel.SetDock(foot, Dock.Bottom); body.Children.Add(foot);

            // ---- orta ----
            home.ColumnDefinitions.Add(new ColumnDefinition()); home.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            home.Children.Add(pinView = Scroll(pins));
            sideHost = new Border { Width = Side, BorderBrush = Theme.Ink(Theme.StrokeSubtle), BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(10, 2, 0, 0), Margin = new Thickness(8, 4, 0, 4), Child = Scroll(side) }; Grid.SetColumn(sideHost, 1); home.Children.Add(sideHost);
            middle.Children.Add(home); middle.Children.Add(allView = Scroll(all)); middle.Children.Add(resultView = Scroll(results));
            allView.Margin = resultView.Margin = new Thickness(4, 0, 4, 0); body.Children.Add(middle);

            var card = new Grid { Margin = new Thickness(Theme.ShadowPad) };
            shadow.Effect = Perf.Saver ? null : Theme.ClayShadow(36, 14); card.Children.Add(shadow);
            face.Clip = shape; face.Children.Add(rim); face.Children.Add(body); card.Children.Add(face); card.Children.Add(trim);
            face.SizeChanged += (s, e) => { shape.BeginAnimation(RectangleGeometry.RectProperty, null); shape.Rect = new Rect(e.NewSize); };
            System.Windows.Documents.TextElement.SetFontFamily(this, Theme.Ui); Content = card;
            PreviewKeyDown += Keys; PreviewTextInput += (s, e) => { if (!search.IsKeyboardFocused && Settings.Current.SearchTypeToStart) search.Focus(); };
            sureTimer.Tick += (s, e) => { sureTimer.Stop(); sure = null; Power(); };
        }

        /// <summary>Dock'un temasini giy.</summary>
        void Wear()
        {
            var k = DockLook.Now; if (DockLook.Outfit == worn) return; worn = DockLook.Outfit;
            shadow.Background = face.Background = DockLook.Panel(Theme.Brush(Theme.PanelTint));
            rim.Children.Clear(); rim.Children.Add(DockLook.Rim(k, Theme.Dark, R, () => Theme.Rim(R)));
            trim.Children.Clear(); if (DockLook.Trim(k, Theme.Dark, 1.05) is { } t) trim.Children.Add(t);
        }

        /// <summary>pill: dock kapsulunun ekrandaki yeri (px). bare: acikken dock'un kendi zemini gizlenir, tek parca gorunur.</summary>
        public void Grow(Screen s, Rect pill, double pillRadius, Window dock, Action<bool> bare)
        {
            this.dock = dock; this.bare = bare; double k = s.Scale;
            double w = Math.Min(Math.Max(pill.Width / k + 28, 640), s.Width / k - 24), h = Math.Min(414, (pill.Top - s.Bounds.top) / k - 60);
            Wear(); spacer.Height = pill.Height / k; face.Height = Math.Max(250, h) + spacer.Height; Width = w + 2 * Theme.ShadowPad;
            sideHost.Visibility = w >= 600 && Side_() ? Visibility.Visible : Visibility.Collapsed;
            pins.Columns = Math.Max(3, (int)((w - 20 - (sideHost.Visibility == Visibility.Visible ? Side + 8 : 0)) / Cell));
            core.Sync(); search.Text = ""; ShowAll(false); Pins(); sure = null; Power(); pinView.ScrollToTop();
            ShowAt(s, s.CenterX, pill.Bottom + 10 * k); // Flyout kendi 10'luk boslugunu birakir: alt kenar dock'unkiyle ayni
            UpdateLayout(); bare(true);
            // dock hep ustte kalsin: simgelere basilabilsin
            new WindowInteropHelper(dock).Owner = hwnd; SetWindowPos(new WindowInteropHelper(dock).Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
            if (Theme.Motion)
            {
                var full = new Rect(0, 0, w, face.Height); double pw = Math.Min(pill.Width / k, w), ph = spacer.Height; var d = Theme.D(TimeSpan.FromMilliseconds(340)); var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                BeginAnimation(OpacityProperty, null); Opacity = 1;
                shape.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(new Rect((w - pw) / 2, full.Height - ph, pw, ph), full, d) { EasingFunction = ease });
                foreach (var pr in new[] { RectangleGeometry.RadiusXProperty, RectangleGeometry.RadiusYProperty }) shape.BeginAnimation(pr, new DoubleAnimation(pillRadius, R, d) { EasingFunction = ease });
                foreach (var late in new UIElement[] { shadow, trim }) { late.Opacity = 0; late.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Theme.D(TimeSpan.FromMilliseconds(140))) { BeginTime = TimeSpan.FromMilliseconds(260) }); }
                Stagger(pins.Children, 12, 110); Stagger(side.Children, 16, 160);
            }
            Dispatcher.BeginInvoke(new Action(() => { search.Focus(); Keyboard.Focus(search); }), DispatcherPriority.Input);
        }

        protected override void OnClosing()
        {
            sureTimer.Stop(); if (dock == null) return;
            try { new WindowInteropHelper(dock).Owner = IntPtr.Zero; } catch (Exception ex) { Program.Log(ex); }
            bare?.Invoke(false); dock = null; bare = null;
        }

        // ---------------- icerik ----------------
        string seen; string Sig() => core.AppCount + "|" + string.Join("|", core.Pinned().Select(a => a.Id));
        void Pins()
        {
            seen = Sig();
            pins.Children.Clear();
            foreach (var a in core.Pinned())
            {
                var sp = new StackPanel { Margin = new Thickness(2, 9, 2, 7) }; sp.Children.Add(StartMenu.AppImage(a, 38));
                var t = Text(a.Name, Theme.Caption, Theme.TextPrimary); t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 38; t.Margin = new Thickness(0, 7, 0, 0); sp.Children.Add(t); // uzun ad iki satira iner
                var b = Clickable(sp, () => core.Launch(a), 12); b.Margin = new Thickness(2); b.ToolTip = a.Name; b.ContextMenu = core.ItemMenu(a); System.Windows.Automation.AutomationProperties.SetName(b, a.Name);
                core.Draggable(b, a, this); pins.Children.Add(b);
            }
            if (pins.Children.Count == 0) pins.Children.Add(new Border { Height = 80 });
        }

        /// <summary>Sag sutun: son dosyalar ve calisma alanlari. Bossa sutun hic gorunmez.</summary>
        bool Side_()
        {
            side.Children.Clear();
            void Head(string t) { var h = Text(t, Theme.Caption, Theme.TextTertiary, FontWeights.SemiBold); h.Margin = new Thickness(10, side.Children.Count == 0 ? 6 : 12, 0, 6); side.Children.Add(h); }
            void Line(UIElement icon, string name, string right, string tip, Action click)
            {
                var g = new Grid { Margin = new Thickness(9, 8, 9, 8) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                ((FrameworkElement)icon).HorizontalAlignment = HorizontalAlignment.Left; g.Children.Add(icon); var t = Text(name, Theme.Body); Grid.SetColumn(t, 1); g.Children.Add(t);
                if (right != null) { var r = Text(right, Theme.Caption, Theme.TextTertiary); r.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(r, 2); g.Children.Add(r); }
                var b = Clickable(g, click, 10); b.ToolTip = tip; System.Windows.Automation.AutomationProperties.SetName(b, tip); side.Children.Add(b);
            }
            var areas = Settings.Current.Workspaces.Take(3).ToList();
            var files = Settings.Current.StartSuggestedFiles ? StartMenu.RecentFiles(areas.Count > 0 ? 4 : 6) : new List<System.IO.FileInfo>();
            if (files.Count > 0) Head(Dil.T("Son dosyalar"));
            foreach (var f in files)
            {
                var path = f.FullName; var n = Program.Demo ? f.Name : System.IO.Path.GetFileNameWithoutExtension(f.Name);
                Line(StartMenu.AppImage(new StartApp { IconPath = path }, 20), n, StartMenu.Ago(f.LastWriteTime).Replace(" önce", "").Replace(" ago", ""), n, () => core.Go(path));
            }
            if (areas.Count > 0) Head(Dil.T("Çalışma alanları"));
            foreach (var w in areas) { var k = w; Line(Icon(w.Glyph, 15), w.Name, null, Dil.F("Çalışma alanı: {0}", w.Name), () => { HideFlyout(); _ = Workspaces.Open(k); }); }
            return side.Children.Count > 0;
        }

        void Swap(UIElement on)
        {
            foreach (UIElement c in middle.Children) c.Visibility = c == on ? Visibility.Visible : Visibility.Collapsed;
            if (Theme.Motion && IsVisible) on.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Theme.D(Theme.Fast)));
        }

        void ShowAll(bool on)
        {
            allIcon.Text = on ? "\uE72B" : "\uE71D"; allBtn.ToolTip = on ? Dil.T("Geri") : Dil.T("Tüm uygulamalar"); System.Windows.Automation.AutomationProperties.SetName(allBtn, on ? Dil.T("Sabitlenenlere dön") : Dil.T("Tüm uygulamalar"));
            if (on)
            {
                var key = core.AppCount.ToString();
                if (builtAll != key)
                {
                    builtAll = key; all.Children.Clear(); string last = null; var tr = Dil.Culture;
                    foreach (var a in core.AllApps)
                    {
                        var c = char.IsLetter(a.Name[0]) ? a.Name.Substring(0, 1).ToUpper(tr) : "#";
                        if (c != last) { last = c; var h = Text(c, Theme.Caption, Theme.TextTertiary, FontWeights.SemiBold); h.Margin = new Thickness(14, all.Children.Count == 0 ? 2 : 10, 0, 2); all.Children.Add(h); }
                        all.Children.Add(core.Row(a, false));
                    }
                }
                allView.ScrollToTop();
            }
            if (search.Text.Length > 0 && on) search.Text = "";
            Swap(on ? allView : home);
        }

        void Search()
        {
            var q = search.Text.Trim(); hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; shown.Clear();
            if (q.Length == 0) { if (resultView.Visibility == Visibility.Visible) ShowAll(false); return; }
            results.Children.Clear();
            foreach (var (title, items) in core.Query(q))
            {
                var h = Text(title, Theme.Caption, Theme.TextTertiary, FontWeights.SemiBold); h.Margin = new Thickness(12, shown.Count == 0 ? 0 : 10, 0, 4); results.Children.Add(h);
                foreach (var a in items) { var r = core.Row(a, true); results.Children.Add(r); shown.Add((a, r)); }
            }
            sel = 0; Mark(); if (resultView.Visibility != Visibility.Visible) Swap(resultView);
        }

        void Mark()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                byte a = i == sel ? Theme.SurfaceSelected : (byte)0; shown[i].row.Tag = a; shown[i].row.Background = Theme.Ink(a);
                if (i == sel) shown[i].row.BringIntoView();
            }
        }

        void Keys(object s, KeyEventArgs e)
        {
            if (resultView.Visibility == Visibility.Visible && shown.Count > 0)
            {
                if (e.Key == Key.Down) { sel = Math.Min(shown.Count - 1, sel + 1); Mark(); e.Handled = true; }
                else if (e.Key == Key.Up) { sel = Math.Max(0, sel - 1); Mark(); e.Handled = true; }
                else if (e.Key == Key.Enter) { core.Launch(shown[sel].app); e.Handled = true; }
                return;
            }
            if (home.Visibility != Visibility.Visible || !(e.Key is Key.Left or Key.Right or Key.Up or Key.Down)) return;
            var t = pins.Children.OfType<Border>().Where(b => b.Focusable).ToList(); if (t.Count == 0) return;
            int at = t.FindIndex(b => b.IsKeyboardFocused);
            if (at < 0) { if (e.Key == Key.Down) { t[0].Focus(); e.Handled = true; } return; }
            int to = e.Key == Key.Left ? at - 1 : e.Key == Key.Right ? at + 1 : e.Key == Key.Up ? at - pins.Columns : at + pins.Columns;
            if (to < 0) search.Focus(); else if (to < t.Count) t[to].Focus(); e.Handled = true;
        }

        /// <summary>Guc dugmeleri. Geri alinamayanlar iki dokunusla calisir (ayardan kapatilabilir).</summary>
        void Power()
        {
            power.Children.Clear();
            void Add(string glyph, string name, Action click, bool ask)
            {
                UIElement c = ask ? Text(Dil.T("Emin misin?"), Theme.Caption, null, FontWeights.SemiBold) : Icon(glyph, 15, Theme.TextSecondary);
                if (ask) ((TextBlock)c).HorizontalAlignment = HorizontalAlignment.Center;
                var b = Clickable(new Border { MinWidth = 36, Height = 34, Padding = new Thickness(ask ? 12 : 0, 0, ask ? 12 : 0, 0), Child = c }, click, 10, ask ? Theme.SurfaceSelected : (byte)0); b.Margin = new Thickness(2, 0, 0, 0);
                b.ToolTip = name; System.Windows.Automation.AutomationProperties.SetName(b, ask ? Dil.F("{0}, emin misin", name) : name); power.Children.Add(b);
            }
            Add("\uE771", Dil.T("Kişiselleştir"), () => { HideFlyout(); PersonalizationCenter.Open("baslat"); }, false);
            foreach (var (key, glyph, name) in core.Powers())
            {
                var k = key; bool heavy = Settings.Current.PowerConfirm && k is "restart" or "shutdown" or "signout";
                if (!Settings.Current.PowerConfirm) heavy = false;
                Add(glyph, name, () =>
                {
                    if (heavy && sure != k) { sure = k; Power(); sureTimer.Stop(); sureTimer.Start(); return; }
                    sure = null; if (Program.Demo) { Power(); return; }
                    core.PowerNow(k);
                }, sure == k);
            }
        }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    }
}
