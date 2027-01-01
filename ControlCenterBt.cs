using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Devices.Radios;

namespace FloatingDock
{
    /// <summary>Hizli ayarlardaki Bluetooth listesi: Wi-Fi listesinin yerine acilir.</summary>
    partial class ControlCenter
    {
        readonly StackPanel wifiPart = new StackPanel(), btPart = new StackPanel { Visibility = Visibility.Collapsed }, btList = new StackPanel();
        readonly TextBlock btStatus = Text("", Theme.Caption, Theme.TextTertiary);
        readonly Toggle btToggle = new Toggle("Bluetooth");
        Border wifiLink, btLink;
        StackPanel fitRoot; ScrollViewer wifiScroll, btScroll; FrameworkElement btFocus; bool fitting;

        /// <summary>Kisa ekranda panelin alti kesilmesin: tasan kadarini listeden kis, liste kendi icinde kaysin.</summary>
        void Fit()
        {
            if (fitting) return;
            fitting = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                fitting = false;
                if (!IsVisible) return;
                var sv = btOpen ? btScroll : wifiScroll;
                double at = sv.VerticalOffset;
                sv.MaxHeight = 300; UpdateLayout();
                double need = 0; foreach (UIElement c in fitRoot.Children) need += c.DesiredSize.Height;
                double over = need - System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(fitRoot).Height;
                if (over > 0.5) { sv.MaxHeight = Math.Max(110, sv.ActualHeight - over); UpdateLayout(); }
                sv.ScrollToVerticalOffset(at);
                if (!btOpen) return;
                if (btFocus != null) btFocus.BringIntoView(); else if (btSearching) sv.ScrollToEnd();
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        List<BtDevice> bts = new List<BtDevice>();
        readonly List<BtDevice> near = new List<BtDevice>();
        string btExpanded, btBusy, btErr, btErrText, btForget;
        bool btOpen, btSearching, btLoading; int btSearchNo;
        (string id, string code, bool confirm, TaskCompletionSource<bool> done)? btAsk;
        public bool TestBluetooth; // yalniz --panel bluetooth

        bool BtOn => Program.Demo ? !demoBtOff : btRadio?.State == RadioState.On;
        static bool demoBtOff;

        void BuildBluetooth()
        {
            var head = new Grid { Margin = new Thickness(2, 8, 0, 8) };
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ht = new StackPanel { Orientation = Orientation.Horizontal };
            ht.Children.Add(SectionTitle(Dil.T("Bluetooth cihazları")));
            btStatus.Margin = new Thickness(10, 0, 0, 0); ht.Children.Add(btStatus);
            head.Children.Add(ht);
            Grid.SetColumn(btToggle, 1); head.Children.Add(btToggle);
            btToggle.Changed += on => _ = SetBluetooth(on);
            btPart.Children.Add(head);
            btPart.Children.Add(Card(btScroll = new ScrollViewer { Content = btList, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly }));
        }

        /// <summary>Kutucuga basinca kapatmaz: listeyi acar. Kapaliysa once acar. Bir daha basinca Wi-Fi listesine doner.</summary>
        void BluetoothTile()
        {
            if (btOpen) { ShowBluetooth(false); return; }
            ShowBluetooth(true);
            if (!Program.Demo && btRadio != null && !BtOn) _ = SetBluetooth(true);
        }

        public void BtList(bool on) => ShowBluetooth(on);
        void ShowBluetooth(bool on)
        {
            btOpen = on;
            wifiPart.Visibility = on ? Visibility.Collapsed : Visibility.Visible; btPart.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            wifiLink.Visibility = wifiPart.Visibility; btLink.Visibility = btPart.Visibility;
            if (!on) { StopSearch(); return; }
            btExpanded = btErr = btForget = null;
            RenderBt(); _ = ReloadBtAsync();
        }

        void CloseBluetooth() { StopSearch(); btAsk?.done.TrySetResult(false); btAsk = null; }

        async Task InitBluetoothAsync()
        {
            try
            {
                if (!Program.Demo && btRadio == null)
                {
                    if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) { btTile.Root.Visibility = Visibility.Collapsed; return; }
                    btRadio = (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
                }
                UpdateBtTile();
                await ReloadBtAsync();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        void UpdateBtTile()
        {
            bool has = Program.Demo || btRadio != null, on = BtOn;
            var c = bts.Where(b => b.Connected).OrderByDescending(b => b.Audio).FirstOrDefault();
            btSub.Text = !has ? Dil.T("Bluetooth yok") : !on ? Dil.T("Bluetooth kapalı") : c?.Name ?? "Bluetooth";
            btTile.Set(on); btToggle.IsOn = on;
        }

        async Task SetBluetooth(bool on)
        {
            if (Program.Demo) { demoBtOff = !on; UpdateBtTile(); RenderBt(); return; }
            if (btRadio == null) { Launch("ms-settings:bluetooth"); HideFlyout(); return; }
            if (!on) StopSearch();
            btStatus.Text = on ? Dil.T("açılıyor…") : "";
            bool ok = false;
            try { ok = await btRadio.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed; } catch { }
            if (!ok) Launch("ms-settings:bluetooth"); // izin yoksa Windows ayarlarini ac
            else if (on) await Task.Delay(1200);
            btStatus.Text = "";
            UpdateBtTile(); await ReloadBtAsync(); RenderBt();
        }

        async Task ReloadBtAsync()
        {
            if (btLoading || !BtOn) { if (!BtOn) bts = new List<BtDevice>(); return; }
            btLoading = true;
            try { bts = (await Bt.PairedAsync()).ToList(); } catch (Exception ex) { Program.Log(ex); } finally { btLoading = false; }
            near.RemoveAll(n => bts.Any(b => b.Id == n.Id));
            UpdateBtTile();
            if (btOpen && btBusy == null && btAsk == null) RenderBt();
        }

        // ---------------- liste ----------------
        void RenderBt()
        {
            btList.Children.Clear(); btFocus = null; Fit();
            if (!Program.Demo && btRadio == null) { btList.Children.Add(Empty(Dil.T("Bu bilgisayarda Bluetooth bulunamadı."))); return; }
            if (!BtOn) { btList.Children.Add(Empty(Dil.T("Bluetooth kapalı. Açmak için anahtarı kullan."))); return; }
            foreach (var b in bts) btList.Children.Add(BtRow(b));
            if (bts.Count == 0) btList.Children.Add(Empty(Dil.T("Eşleşmiş cihaz yok. Aşağıdan kulaklığını ekle.")));
            foreach (var b in near) btList.Children.Add(BtRow(b));
            var add = new Grid { Margin = new Thickness(10, 10, 10, 10) };
            add.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) }); add.ColumnDefinitions.Add(new ColumnDefinition());
            add.Children.Add(Icon("\uE710", 14, Theme.TextSecondary));
            var tx = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
            tx.Children.Add(Text(btSearching ? Dil.T("Aranıyor…") : Dil.T("Yeni cihaz ekle"), Theme.Body, Theme.TextPrimary));
            if (btSearching) { var t = Text(Dil.T("Kulaklığını eşleme moduna al: çoğunda Bluetooth düğmesine uzun basılır"), Theme.Caption, Theme.TextTertiary); t.TextWrapping = TextWrapping.Wrap; tx.Children.Add(t); }
            Grid.SetColumn(tx, 1); add.Children.Add(tx);
            var row = Clickable(add, () => { if (btSearching) StopSearch(); else StartSearch(); RenderBt(); }, Theme.RadiusMd, 0, Theme.SurfaceHover);
            System.Windows.Automation.AutomationProperties.SetName(row, btSearching ? Dil.T("Aramayı durdur") : Dil.T("Yeni cihaz ekle"));
            btList.Children.Add(row);
        }

        UIElement BtRow(BtDevice b)
        {
            bool open = btExpanded == b.Id, busy = btBusy == b.Id, ask = btAsk?.id == b.Id;
            var stack = new StackPanel();
            var g = new Grid { Margin = new Thickness(10, 8, 10, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Icon(b.Glyph, 16));
            var txt = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
            txt.Children.Add(Text(b.Name, Theme.BodyLarge, Theme.TextPrimary, b.Connected ? FontWeights.SemiBold : FontWeights.Normal));
            string sub = busy ? !b.Paired ? Dil.T("Eşleniyor…") : b.Connected ? Dil.T("Kesiliyor…") : Dil.T("Bağlanıyor…")
                       : btErr == b.Id ? btErrText
                       : b.Connected ? Dil.F("Bağlı{0}", b.Battery >= 0 ? Dil.F(", pil %{0}", b.Battery) : "")
                       : !b.Paired ? Dil.T("Yeni, eşlemek için dokun")
                       : b.Audio ? Dil.T("Bağlanmak için dokun") : Dil.T("Bağlı değil");
            var st = Text(sub, Theme.Caption, Theme.TextSecondary); st.TextWrapping = TextWrapping.Wrap;
            if (!busy && btErr == b.Id) st.Foreground = Theme.Brush(Theme.Danger); else if (!busy && b.Connected) st.Foreground = Theme.Brush(Theme.Success);
            txt.Children.Add(st);
            Grid.SetColumn(txt, 1); g.Children.Add(txt);
            if (b.Connected && !busy) { var ok = Icon(GCheck, 13); ok.Foreground = Theme.Brush(Theme.Success); Grid.SetColumn(ok, 2); g.Children.Add(ok); }
            stack.Children.Add(g);
            if (ask) stack.Children.Add(AskCode()); else if (open && !busy && b.Paired) stack.Children.Add(BtDetails(b));

            var row = Clickable(stack, () =>
            {
                if (btBusy != null) return;
                btErr = btForget = null;
                if (!b.Paired) { _ = PairBt(b); return; }
                // kulaklik: tek dokunusla baglan; bagliysa ya da ses cihazi degilse secenekleri ac
                if (!b.Connected && b.Audio && !open) { btExpanded = null; _ = ConnectBt(b, true); return; }
                btExpanded = open ? null : b.Id; RenderBt();
            }, Theme.RadiusMd, (byte)(open || b.Connected || ask ? Theme.SurfaceIdle + 4 : 0), Theme.SurfaceHover);
            row.Margin = new Thickness(0, 1, 0, 1); if (open || ask) btFocus = row;
            row.MouseRightButtonUp += (s, e) => { if (btBusy == null && b.Paired) { e.Handled = true; btExpanded = open ? null : b.Id; RenderBt(); } };
            System.Windows.Automation.AutomationProperties.SetName(row, b.Name + ", " + sub);
            return row;
        }

        static StackPanel DetailBox()
        {
            var p = new StackPanel { Margin = new Thickness(46, 0, 12, 12) };
            p.MouseLeftButtonUp += (s, e) => e.Handled = true; p.MouseLeftButtonDown += (s, e) => e.Handled = true;
            return p;
        }

        UIElement BtDetails(BtDevice b)
        {
            var p = DetailBox();
            if (!b.Audio && !b.Connected) { var t = Text(Dil.T("Cihazı aç, kendisi bağlanır."), Theme.Caption + 0.5, Theme.TextSecondary); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 8); p.Children.Add(t); }
            var w = new WrapPanel();
            if (b.Audio) { var c = b.Connected ? SecondaryButton(Dil.T("Bağlantıyı kes"), () => _ = ConnectBt(b, false)) : PrimaryButton(Dil.T("Bağlan"), () => _ = ConnectBt(b, true)); c.Margin = new Thickness(0, 0, 8, 0); w.Children.Add(c); }
            // kaldirinca yeniden eslemek gerekir: iki dokunus
            w.Children.Add(SecondaryButton(btForget == b.Id ? Dil.T("Emin misin? Kaldır") : Dil.T("Kaldır"), () => { if (btForget != b.Id) { btForget = b.Id; RenderBt(); } else _ = ForgetBt(b); }));
            p.Children.Add(w);
            return p;
        }

        UIElement AskCode()
        {
            var a = btAsk.Value; var p = DetailBox();
            var t = Text(a.confirm ? Dil.T("Cihazdaki kod bununla aynı mı?") : Dil.T("Bu kodu cihazda yaz:"), Theme.Caption + 0.5, Theme.TextSecondary); t.TextWrapping = TextWrapping.Wrap; p.Children.Add(t);
            p.Children.Add(Text(a.code, 22, Theme.TextPrimary, FontWeights.SemiBold));
            if (!a.confirm) return p;
            var w = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var yes = PrimaryButton(Dil.T("Aynı"), () => Answer(true)); yes.Margin = new Thickness(0, 0, 8, 0);
            w.Children.Add(yes); w.Children.Add(SecondaryButton(Dil.T("Değil"), () => Answer(false))); p.Children.Add(w);
            return p;
        }
        void Answer(bool ok) { var d = btAsk?.done; btAsk = null; RenderBt(); d?.TrySetResult(ok); }

        async Task ConnectBt(BtDevice b, bool on)
        {
            if (btBusy != null) return;
            btBusy = b.Id; btErr = btExpanded = null; RenderBt();
            bool ok = false;
            try { ok = await Bt.SetConnectedAsync(b, on); } catch (Exception ex) { Program.Log(ex); }
            btBusy = null;
            if (!ok) { btErr = b.Id; btErrText = on ? Dil.T("Bağlanamadı. Açık ve yakında mı?") : Dil.T("Bağlantı kesilemedi"); }
            await ReloadBtAsync(); RenderBt();
            deviceText.Text = Audio.DeviceName ?? ""; SyncAudio(); // ses kulakliga gecti
            deviceText.Visibility = deviceText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        async Task PairBt(BtDevice b)
        {
            StopSearch();
            btBusy = b.Id; RenderBt();
            var err = await Bt.PairAsync(b, (code, confirm) => Dispatcher.InvokeAsync(() =>
            {
                if (!IsVisible) return Task.FromResult(false);
                var tcs = new TaskCompletionSource<bool>(); btAsk = (b.Id, code, confirm, tcs); RenderBt(); return tcs.Task;
            }).Task.Unwrap());
            btAsk = null; btBusy = null;
            if (err != null) { btErr = b.Id; btErrText = err; } else near.RemoveAll(n => n.Id == b.Id);
            await ReloadBtAsync(); RenderBt();
        }

        async Task ForgetBt(BtDevice b)
        {
            btBusy = b.Id; btForget = btExpanded = null; RenderBt();
            bool ok = await Bt.ForgetAsync(b);
            btBusy = null; if (!ok) { btErr = b.Id; btErrText = Dil.T("Kaldırılamadı"); }
            await ReloadBtAsync(); RenderBt();
        }

        void StartSearch()
        {
            near.Clear(); btExpanded = null; btSearching = true; int no = ++btSearchNo;
            Bt.StartSearch(d => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (no != btSearchNo || near.Any(n => n.Id == d.Id || n.Name == d.Name) || bts.Any(b => b.Id == d.Id)) return;
                near.Add(d); if (btBusy == null) RenderBt();
            })));
            Task.Delay(30000).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => { if (no == btSearchNo && btSearching) { StopSearch(); RenderBt(); } })));
        }
        void StopSearch() { if (!btSearching) return; btSearching = false; Bt.StopSearch(); }
    }
}
