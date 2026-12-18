using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FloatingDock
{
    /// <summary>Dock'taki telefon dugmesinin paneli: eslesme QR'i ya da bagli telefonun durumu, dosya ve pano gonderme.</summary>
    class PhoneFlyout : Flyout
    {
        readonly StackPanel root = new StackPanel();
        bool confirmUnpair, showQr;

        public PhoneFlyout() : base("FloatingDockPhone")
        {
            Width = 360;
            SetBody(root);
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = PhoneSync.Connected && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f) _ = PhoneSync.SendFiles(f); };
            PhoneSync.Changed += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible && (PhoneSync.Connected || !(System.Windows.Input.Keyboard.FocusedElement is TextBox))) Render(); }));
        }

        protected override void OnOpening() { confirmUnpair = false; showQr = false; PhoneSync.Start(); Render(); }

        static TextBlock Wrap(TextBlock t) { t.TextWrapping = TextWrapping.Wrap; return t; }

        void Render()
        {
            root.Children.Clear();
            var head = new Grid { Margin = new Thickness(2, 0, 0, 10) };
            head.Children.Add(SectionTitle("Telefon"));
            root.Children.Add(head);
            if (PhoneSync.Connected) showQr = false;
            if (!PhoneSync.Paired || PhoneSync.Pending || showQr) { RenderPair(); return; }

            bool on = PhoneSync.Connected;
            var card = new Grid();
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(Theme.RadiusLg), Background = Theme.Ink(Theme.SurfaceIdle), Child = Icon("\uE8EA", 20) };
            card.Children.Add(ic);
            var tx = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(Text(PhoneSync.PhoneName.Length > 0 ? PhoneSync.PhoneName : "Telefon", Theme.BodyLarge, Theme.TextPrimary, Theme.Bold));
            var st = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            st.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, Background = Theme.Brush(on ? Theme.Success : Theme.Ink(Theme.TextDisabled).Color) });
            string line = on ? "Bağlı" : "Bağlantı bekleniyor";
            if (on && PhoneSync.Battery >= 0) line += " · Pil %" + PhoneSync.Battery + (PhoneSync.Charging ? " (şarjda)" : "");
            if (on && PhoneSync.Network.Length > 0) line += " · " + (PhoneSync.Network == "wifi" ? "Wi-Fi" : "Mobil veri");
            st.Children.Add(Text(line, Theme.Caption, Theme.TextSecondary));
            tx.Children.Add(st);
            Grid.SetColumn(tx, 1); card.Children.Add(tx);
            root.Children.Add(Card(new Border { Padding = new Thickness(12), Child = card }, 0));

            if (!on)
            {
                var n = Wrap(Text("Telefonda Bilgisayar uygulamasını aç, kendiliğinden bağlanır. İkisi de aynı modeme bağlı olmalı, bilgisayar kablolu olabilir.", Theme.Caption, Theme.TextTertiary));
                n.Margin = new Thickness(2, 10, 2, 0); root.Children.Add(n);
                var qb = SecondaryButton("Kodu tekrar göster", () => { showQr = true; Render(); }); qb.Margin = new Thickness(0, 12, 0, 0); qb.HorizontalAlignment = HorizontalAlignment.Left; root.Children.Add(qb);
                root.Children.Add(IpRow());
            }
            else
            {
                var t = PhoneSync.Transfer;
                if (t != null)
                {
                    var tp = new StackPanel { Margin = new Thickness(2, 12, 2, 0) };
                    tp.Children.Add(Text((t.Value.incoming ? "Geliyor: " : "Gönderiliyor: ") + t.Value.name, Theme.Caption, Theme.TextSecondary));
                    var bar = new Grid { Height = 4, Margin = new Thickness(0, 6, 0, 0) };
                    bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = Theme.Ink(Theme.SurfaceHover) });
                    bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = AccentFill(), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(4, 316 * t.Value.progress) });
                    tp.Children.Add(bar);
                    root.Children.Add(tp);
                }
                var acts = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
                var send = PrimaryButton("Dosya gönder…", PickFiles); send.Margin = new Thickness(0, 0, 8, 8); acts.Children.Add(send);
                var clip = SecondaryButton("Panoyu gönder", () => { if (PhoneSync.SendClipboard()) Hub.Toast("Pano telefona gönderildi", null); }); clip.Margin = new Thickness(0, 0, 8, 8); acts.Children.Add(clip);
                root.Children.Add(acts);
                var h = Wrap(Text("Dosyaları bu panele sürükleyip bırakabilirsin. Telefondan gelenler İndirilenler\\FloatingDock klasörüne kaydedilir.", Theme.Caption, Theme.TextTertiary));
                h.Margin = new Thickness(2, 2, 2, 0); root.Children.Add(h);
            }

            root.Children.Add(Divider(14, 6));
            root.Children.Add(LinkButton("\uE838", "İndirilenler\\FloatingDock klasörü", PhoneSync.OpenFolder));
            root.Children.Add(LinkButton("\uE713", "Telefon ayarları", () => { HideFlyout(); PersonalizationCenter.Open("telefon"); }));
            root.Children.Add(LinkButton("\uE8BB", confirmUnpair ? "Emin misin? Tekrar tıkla" : "Eşleşmeyi kaldır", () =>
            {
                if (!confirmUnpair) { confirmUnpair = true; Render(); return; }
                PhoneSync.Unpair(); Render();
            }));
        }

        void RenderPair()
        {
            var n = Wrap(Text("Telefonda Bilgisayar uygulamasını aç, “QR kodu okut”a dokun ve bu kodu okut. İkisi de aynı modeme bağlı olmalı, bilgisayar kablolu olabilir.", Theme.Body, Theme.TextSecondary));
            n.Margin = new Thickness(2, 0, 2, 12); root.Children.Add(n);
            if (!PhoneSync.Paired) PhoneSync.NewPairing();
            var qr = PhoneSync.PairQr();
            if (qr != null)
            {
                var img = new Image { Source = qr, Width = 220, Height = 220, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                System.Windows.Automation.AutomationProperties.SetName(img, "Eşleşme kodu");
                root.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(Theme.RadiusLg), Padding = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Center, Child = img });
            }
            var ips = PhoneSync.LocalAddresses();
            var a = Text(ips.Count > 0 ? "Bu bilgisayar: " + string.Join(", ", ips) + " · port " + PhoneSync.Port : "Ağ bağlantısı bulunamadı", Theme.Caption, Theme.TextTertiary);
            a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 10, 0, 0); root.Children.Add(a);
            if (PhoneSync.Paired) root.Children.Add(IpRow());
            root.Children.Add(Divider(14, 6));
            root.Children.Add(LinkButton("\uE896", "Telefon uygulamasını indir (APK)", () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/Enskygr234/FloatingDock/releases/tag/android-son") { UseShellExecute = true }); } catch { } }));
        }

        string ipText, ipMsg;

        /// <summary>Modem yayini engelliyorsa: telefonun ekraninda yazan IP ile baglan.</summary>
        FrameworkElement IpRow()
        {
            var sp = new StackPanel { Margin = new Thickness(2, 14, 2, 0) };
            sp.Children.Add(Wrap(Text("Kodu okuttuğun hâlde bağlanmazsa telefonda yazan IP'yi gir:", Theme.Caption, Theme.TextTertiary)));
            var g = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBox { Text = ipText ?? Settings.Current.PhoneHost, FontSize = Theme.Body, Foreground = Theme.Ink(Theme.TextPrimary), CaretBrush = Theme.Ink(Theme.TextPrimary), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(tb, "Telefonun IP adresi");
            tb.TextChanged += (s, e) => ipText = tb.Text;
            g.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = Theme.Ink(Theme.SurfaceIdle), Padding = new Thickness(10, 6, 10, 6), Child = tb });
            var go = SecondaryButton("Bağlan", async () =>
            {
                if (!System.Net.IPAddress.TryParse((tb.Text ?? "").Trim(), out var ip)) { ipMsg = "IP 192.168.1.23 gibi olmalı"; Render(); return; }
                ipMsg = "Bağlanıyor…"; Render();
                ipMsg = await PhoneSync.Dial(ip) ? null : "Bağlanamadı. Telefonda Bilgisayar ekranı açık mı?"; Render();
            });
            go.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(go, 1); g.Children.Add(go);
            sp.Children.Add(g);
            if (ipMsg != null) { var m = Wrap(Text(ipMsg, Theme.Caption, Theme.TextSecondary)); m.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(m); }
            return sp;
        }

        void PickFiles()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Telefona gönderilecek dosyalar" };
            if (d.ShowDialog() == true) _ = PhoneSync.SendFiles(d.FileNames);
        }
    }
}
