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
        /// <summary>Cevap yazilan mesajin anahtari; null ise normal gorunum.</summary>
        string replyKey, keepReply, draft;
        TextBox replyBox;

        /// <summary>Kapsuldeki "Cevapla"dan: paneli bu mesaja cevap yazma ekraniyla ac.</summary>
        public void StartReply(string key)
        {
            keepReply = key; replyKey = key; draft = "";
            if (IsOpen) { Render(); FocusReply(); }
        }

        void FocusReply() => Dispatcher.BeginInvoke(new Action(() => { if (replyBox == null) return; Activate(); replyBox.Focus(); System.Windows.Input.Keyboard.Focus(replyBox); replyBox.CaretIndex = replyBox.Text.Length; }), System.Windows.Threading.DispatcherPriority.Input);

        public void TestType(string t) { if (replyBox != null) replyBox.Text = t; }
        public void TestSend() => SendReply();

        void SendReply()
        {
            var t = replyBox?.Text ?? draft;
            if (string.IsNullOrWhiteSpace(t) || replyKey == null) return;
            if (!PhoneSync.Reply(replyKey, t)) { Hub.Toast(Dil.T("Cevap gönderilemedi"), Dil.T("Telefon bağlı değil."), null, "\uE783"); return; }
            replyKey = null; draft = "";
            HideFlyout();
        }

        public PhoneFlyout() : base("FloatingDockPhone")
        {
            Width = 360;
            SetBody(root);
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = PhoneSync.Connected && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f) _ = PhoneSync.SendFiles(f); };
            // yazarken (IP ya da cevap) paneli bastan cizme: yazilan kaybolmasin
            PhoneSync.Changed += () => Dispatcher.BeginInvoke(new Action(() => { if (IsVisible && !(System.Windows.Input.Keyboard.FocusedElement is TextBox)) Render(); }));
        }

        protected override void OnOpening()
        {
            confirmUnpair = false; showQr = false; replyKey = keepReply; keepReply = null; Hub.PhonePanelOpen = true;
            PhoneSync.Start(); Render();
            if (replyKey != null) FocusReply();
        }

        protected override void OnClosing() { replyKey = null; Hub.PhonePanelOpen = false; }

        static TextBlock Wrap(TextBlock t) { t.TextWrapping = TextWrapping.Wrap; return t; }

        void Render()
        {
            root.Children.Clear();
            var head = new Grid { Margin = new Thickness(2, 0, 0, 10) };
            head.Children.Add(SectionTitle(Dil.T("Telefon")));
            root.Children.Add(head);
            if (PhoneSync.Connected) showQr = false;
            if (!PhoneSync.Paired || PhoneSync.Pending || showQr) { RenderPair(); return; }
            if (replyKey != null && PhoneSync.FindMessage(replyKey) is { } rm) { RenderReply(rm); return; }
            replyKey = null; replyBox = null;

            bool on = PhoneSync.Connected;
            var card = new Grid();
            card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(Theme.RadiusLg), Background = Theme.Ink(Theme.SurfaceIdle), Child = Icon("\uE8EA", 20) };
            card.Children.Add(ic);
            var tx = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(Text(PhoneSync.PhoneName.Length > 0 ? PhoneSync.PhoneName : Dil.T("Telefon"), Theme.BodyLarge, Theme.TextPrimary, Theme.Bold));
            var st = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            st.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, Background = Theme.Brush(on ? Theme.Success : Theme.Ink(Theme.TextDisabled).Color) });
            string line = on ? Dil.T("Bağlı") : Dil.T("Bağlantı bekleniyor");
            if (on && PhoneSync.Battery >= 0) line += Dil.F(" · Pil %{0}{1}", PhoneSync.Battery, PhoneSync.Charging ? Dil.T(" (şarjda)") : "");
            if (on && PhoneSync.Network.Length > 0) line += " · " + (PhoneSync.Network == "wifi" ? "Wi-Fi" : Dil.T("Mobil veri"));
            st.Children.Add(Text(line, Theme.Caption, Theme.TextSecondary));
            tx.Children.Add(st);
            Grid.SetColumn(tx, 1); card.Children.Add(tx);
            root.Children.Add(Card(new Border { Padding = new Thickness(12), Child = card }, 0));

            if (on && PhoneSync.NoteHealth is ("izin" or "kapali"))
            {
                var w = Wrap(Text(PhoneSync.NoteHealth == "izin" ? Dil.T("Mesajların buraya gelmiyor: telefonda bildirim erişimi kapalı. Telefonda Winterdeck'i aç, “İzni aç”a dokun.") : Dil.T("Telefonda “Bildirimleri bilgisayara gönder” kapalı, mesajlar buraya gelmez."), Theme.Caption, Theme.TextPrimary));
                w.Margin = new Thickness(2, 10, 2, 0); root.Children.Add(w);
            }
            if (!on)
            {
                var n = Wrap(Text(Dil.T("Telefonda Bilgisayar uygulamasını aç, kendiliğinden bağlanır. İkisi de aynı modeme bağlı olmalı, bilgisayar kablolu olabilir."), Theme.Caption, Theme.TextTertiary));
                n.Margin = new Thickness(2, 10, 2, 0); root.Children.Add(n);
                var qb = SecondaryButton(Dil.T("Kodu tekrar göster"), () => { showQr = true; Render(); }); qb.Margin = new Thickness(0, 12, 0, 0); qb.HorizontalAlignment = HorizontalAlignment.Left; root.Children.Add(qb);
                root.Children.Add(IpRow());
            }
            else
            {
                var t = PhoneSync.Transfer;
                if (t != null)
                {
                    var tp = new StackPanel { Margin = new Thickness(2, 12, 2, 0) };
                    tp.Children.Add(Text((t.Value.incoming ? Dil.T("Geliyor: ") : Dil.T("Gönderiliyor: ")) + t.Value.name, Theme.Caption, Theme.TextSecondary));
                    var bar = new Grid { Height = 4, Margin = new Thickness(0, 6, 0, 0) };
                    bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = Theme.Ink(Theme.SurfaceHover) });
                    bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Background = AccentFill(), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(4, 316 * t.Value.progress) });
                    tp.Children.Add(bar);
                    root.Children.Add(tp);
                }
                var acts = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
                var send = PrimaryButton(Dil.T("Dosya gönder…"), PickFiles); send.Margin = new Thickness(0, 0, 8, 8); acts.Children.Add(send);
                var clip = SecondaryButton(Dil.T("Panoyu gönder"), () => { if (PhoneSync.SendClipboard()) Hub.Toast(Dil.T("Pano telefona gönderildi"), null); }); clip.Margin = new Thickness(0, 0, 8, 8); acts.Children.Add(clip);
                root.Children.Add(acts);
                if (PhoneSync.Can("ring"))
                {
                    var ring = PhoneSync.Ringing
                        ? PrimaryButton(Dil.T("Çalmayı durdur"), () => { PhoneSync.StopRing(); Render(); })
                        : SecondaryButton(Dil.T("Telefonumu bul"), () => { PhoneSync.Ring(); Render(); });
                    ring.Margin = new Thickness(0, 0, 8, 8); acts.Children.Add(ring);
                    System.Windows.Automation.AutomationProperties.SetName(ring, PhoneSync.Ringing ? Dil.T("Telefonun çalmasını durdur") : Dil.T("Telefonu çaldır, sessizde olsa bile"));
                    if (PhoneSync.Ringing)
                    {
                        var rn = Wrap(Text(Dil.T("Telefon en yüksek sesle çalıyor. Bulunca telefondan “Buldum”a dokun."), Theme.Caption, Theme.TextSecondary));
                        rn.Margin = new Thickness(2, 0, 2, 8); root.Children.Add(rn);
                    }
                }
                RenderMessages();
                var h = Wrap(Text(Dil.T("Dosyaları bu panele sürükleyip bırakabilirsin. Telefondan gelenler İndirilenler\\FloatingDock klasörüne kaydedilir."), Theme.Caption, Theme.TextTertiary));
                h.Margin = new Thickness(2, 2, 2, 0); root.Children.Add(h);
            }

            root.Children.Add(Divider(14, 6));
            root.Children.Add(LinkButton("\uE838", Dil.T("İndirilenler\\FloatingDock klasörü"), PhoneSync.OpenFolder));
            root.Children.Add(LinkButton("\uE713", Dil.T("Telefon ayarları"), () => { HideFlyout(); PersonalizationCenter.Open("telefon"); }));
            root.Children.Add(LinkButton("\uE8BB", confirmUnpair ? Dil.T("Emin misin? Tekrar tıkla") : Dil.T("Eşleşmeyi kaldır"), () =>
            {
                if (!confirmUnpair) { confirmUnpair = true; Render(); return; }
                PhoneSync.Unpair(); Render();
            }));
        }

        /// <summary>Telefondan gelen, cevaplanabilen son mesajlar.</summary>
        void RenderMessages()
        {
            var list = PhoneSync.Messages.Take(4).ToList();
            if (list.Count == 0)
            {
                if (!PhoneSync.Can("reply"))
                {
                    var u = Wrap(Text(Dil.T("Telefon uygulamasını güncellersen mesajlara buradan cevap yazabilir, telefonunu çaldırabilirsin."), Theme.Caption, Theme.TextTertiary));
                    u.Margin = new Thickness(2, 4, 2, 8); root.Children.Add(u);
                }
                return;
            }
            root.Children.Add(SectionTitle(Dil.T("Mesajlar"), out var t)); t.Margin = new Thickness(2, 8, 0, 6);
            foreach (var m in list)
            {
                var g = new Grid { Margin = new Thickness(8, 7, 8, 7) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(MessageIcon(m, 30));
                var tx = new StackPanel { Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                tx.Children.Add(Text(m.Title, Theme.Body, Theme.TextPrimary, Theme.Bold));
                var line = Text(m.Replied != null ? Dil.F("Sen: {0}", m.Replied) : m.Text, Theme.Caption, Theme.TextSecondary);
                line.TextTrimming = TextTrimming.CharacterEllipsis;
                tx.Children.Add(line);
                Grid.SetColumn(tx, 1); g.Children.Add(tx);
                var go = Icon("\uE97A", 14, Theme.TextSecondary); go.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(go, 2); g.Children.Add(go);
                var key = m.Key;
                var row = Clickable(g, () => { replyKey = key; draft = ""; Render(); FocusReply(); });
                row.ToolTip = Dil.T("Cevapla");
                System.Windows.Automation.AutomationProperties.SetName(row, Dil.F("{0}, {1}: {2}. Cevapla", m.App, m.Title, m.Text));
                root.Children.Add(row);
            }
        }

        static TextBlock WhiteIcon(string g, double size) { var i = Icon(g, size); i.Foreground = Brushes.White; return i; }

        static FrameworkElement MessageIcon(PhoneSync.Message m, double size)
        {
            var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.3), Background = Theme.Ink(Theme.SurfaceIdle), VerticalAlignment = VerticalAlignment.Top };
            if (m.Icon != null) b.Child = new Image { Source = m.Icon, Width = size * 0.7, Height = size * 0.7 };
            else b.Child = Icon("\uE8BD", size * 0.45);
            return b;
        }

        void RenderReply(PhoneSync.Message m)
        {
            var back = LinkButton("\uE72B", Dil.T("Geri"), () => { draft = replyBox?.Text; replyKey = null; Render(); });
            back.Margin = new Thickness(-6, -6, 0, 6); back.HorizontalAlignment = HorizontalAlignment.Left;
            root.Children.Add(back);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(MessageIcon(m, 36));
            var tx = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            tx.Children.Add(Text(m.App + " · " + (m.Time.Date == DateTime.Today ? m.Time.ToString("HH:mm") : m.Time.ToString("d MMM HH:mm", Dil.Culture)), Theme.Caption, Theme.TextTertiary));
            tx.Children.Add(Text(m.Title, Theme.BodyLarge, Theme.TextPrimary, Theme.Bold));
            var body = Wrap(Text(m.Text, Theme.Body, Theme.TextSecondary)); body.MaxHeight = 120; body.Margin = new Thickness(0, 2, 0, 0);
            tx.Children.Add(body);
            Grid.SetColumn(tx, 1); g.Children.Add(tx);
            root.Children.Add(Card(new Border { Padding = new Thickness(12), Child = g }, 0));

            replyBox = new TextBox
            {
                Text = draft ?? "", FontSize = Theme.BodyLarge, Foreground = Theme.Ink(Theme.TextPrimary), CaretBrush = Theme.Ink(Theme.TextPrimary), Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, MinHeight = 44, MaxHeight = 140, MaxLength = 2000,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalContentAlignment = VerticalAlignment.Center
            };
            System.Windows.Automation.AutomationProperties.SetName(replyBox, Dil.F("{0} kişisine cevap", m.Title));
            var hint = Text(Dil.F("{0} kişisine yaz…", m.Title), Theme.BodyLarge, Theme.TextTertiary);
            hint.IsHitTestVisible = false; hint.VerticalAlignment = VerticalAlignment.Center; hint.Margin = new Thickness(3, 0, 0, 0);
            hint.Visibility = string.IsNullOrEmpty(replyBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            var send = Clickable(new Border { Width = 38, Height = 38, Background = AccentFill(), CornerRadius = new CornerRadius(19), Child = WhiteIcon("\uE724", 15) }, SendReply, 19);
            send.ToolTip = Dil.T("Gönder (Enter)"); send.VerticalAlignment = VerticalAlignment.Bottom; send.Margin = new Thickness(8, 0, 0, 0);
            System.Windows.Automation.AutomationProperties.SetName(send, Dil.T("Gönder"));
            void Upd() { hint.Visibility = string.IsNullOrEmpty(replyBox.Text) ? Visibility.Visible : Visibility.Collapsed; send.Opacity = string.IsNullOrWhiteSpace(replyBox.Text) ? 0.45 : 1; }
            replyBox.TextChanged += (s, e) => { draft = replyBox.Text; Upd(); };
            replyBox.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) == 0) { e.Handled = true; SendReply(); }
                else if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; int i = replyBox.CaretIndex; replyBox.Text = replyBox.Text.Insert(i, "\n"); replyBox.CaretIndex = i + 1; }
                else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; replyKey = null; Render(); }
            };
            Upd();
            var box = new Grid();
            box.Children.Add(hint); box.Children.Add(replyBox);
            var row = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Theme.Ink(Theme.SurfaceIdle), Padding = new Thickness(12, 4, 12, 4), Child = box });
            Grid.SetColumn(send, 1); row.Children.Add(send);
            root.Children.Add(row);
            var note = Wrap(Text(PhoneSync.Connected ? Dil.F("Cevap telefondan, {0} ile gönderilir. Satır atlamak için Shift + Enter.", m.App) : Dil.T("Telefon bağlı değil. Bağlanınca gönderebilirsin."), Theme.Caption, Theme.TextTertiary));
            note.Margin = new Thickness(2, 8, 2, 0); root.Children.Add(note);
        }

        void RenderPair()
        {
            var n = Wrap(Text(Dil.T("Telefonda Bilgisayar uygulamasını aç, “QR kodu okut”a dokun ve bu kodu okut. İkisi de aynı modeme bağlı olmalı, bilgisayar kablolu olabilir."), Theme.Body, Theme.TextSecondary));
            n.Margin = new Thickness(2, 0, 2, 12); root.Children.Add(n);
            if (!PhoneSync.Paired) PhoneSync.NewPairing();
            var qr = PhoneSync.PairQr();
            if (qr != null)
            {
                var img = new Image { Source = qr, Width = 220, Height = 220, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
                System.Windows.Automation.AutomationProperties.SetName(img, Dil.T("Eşleşme kodu"));
                root.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(Theme.RadiusLg), Padding = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Center, Child = img });
            }
            var ips = PhoneSync.LocalAddresses();
            var a = Text(ips.Count > 0 ? Dil.F("Bu bilgisayar: {0} · port {1}", string.Join(", ", ips), PhoneSync.Port) : Dil.T("Ağ bağlantısı bulunamadı"), Theme.Caption, Theme.TextTertiary);
            a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 10, 0, 0); root.Children.Add(a);
            if (PhoneSync.Paired) root.Children.Add(IpRow());
            root.Children.Add(Divider(14, 6));
            root.Children.Add(LinkButton("\uE896", Dil.T("Telefon uygulamasını indir (APK)"), () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/Enskygr234/FloatingDock/releases/tag/android-son") { UseShellExecute = true }); } catch { } }));
        }

        string ipText, ipMsg;

        /// <summary>Modem yayini engelliyorsa: telefonun ekraninda yazan IP ile baglan.</summary>
        FrameworkElement IpRow()
        {
            var sp = new StackPanel { Margin = new Thickness(2, 14, 2, 0) };
            sp.Children.Add(Wrap(Text(Dil.T("Kodu okuttuğun hâlde bağlanmazsa telefonda yazan IP'yi gir:"), Theme.Caption, Theme.TextTertiary)));
            var g = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBox { Text = ipText ?? Settings.Current.PhoneHost, FontSize = Theme.Body, Foreground = Theme.Ink(Theme.TextPrimary), CaretBrush = Theme.Ink(Theme.TextPrimary), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(tb, Dil.T("Telefonun IP adresi"));
            tb.TextChanged += (s, e) => ipText = tb.Text;
            g.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = Theme.Ink(Theme.SurfaceIdle), Padding = new Thickness(10, 6, 10, 6), Child = tb });
            var go = SecondaryButton(Dil.T("Bağlan"), async () =>
            {
                if (!System.Net.IPAddress.TryParse((tb.Text ?? "").Trim(), out var ip)) { ipMsg = Dil.T("IP 192.168.1.23 gibi olmalı"); Render(); return; }
                ipMsg = Dil.T("Bağlanıyor…"); Render();
                ipMsg = await PhoneSync.Dial(ip) ? null : Dil.T("Bağlanamadı. Telefonda Bilgisayar ekranı açık mı?"); Render();
            });
            go.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(go, 1); g.Children.Add(go);
            sp.Children.Add(g);
            if (ipMsg != null) { var m = Wrap(Text(ipMsg, Theme.Caption, Theme.TextSecondary)); m.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(m); }
            return sp;
        }

        void PickFiles()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = Dil.T("Telefona gönderilecek dosyalar") };
            if (d.ShowDialog() == true) _ = PhoneSync.SendFiles(d.FileNames);
        }
    }
}
