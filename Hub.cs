using System;
using System.Collections.Generic;
using System.Linq;

namespace FloatingDock
{
    class NotificationEntry
    {
        public NotificationInfo Info;
        public string AppName, IconPath;
        public DateTime Time;
    }

    /// <summary>Pencereler arasi paylasilan durum: medya oturumu ve bildirim gecmisi.</summary>
    static class Hub
    {
        // ---------- medya ----------
        public static readonly MediaWatcher Media = new MediaWatcher();
        public static MediaInfo CurrentMedia { get; private set; }
        /// <summary>Arka plan is parcacigindan cagrilabilir; dinleyen Dispatcher'a gecmeli.</summary>
        public static event Action<MediaInfo> MediaChanged;

        static Hub() => Media.Changed += m => { CurrentMedia = m; MediaChanged?.Invoke(m); };

        /// <summary>--demo: ekran goruntusu icin ornek sarki.</summary>
        public static void SetDemoMedia() { CurrentMedia = new MediaInfo { Title = Dil.T("Buzul Yolu"), Artist = Dil.T("Kuzey Işığı"), Playing = true, Art = DemoArt() }; MediaChanged?.Invoke(CurrentMedia); }

        static byte[] DemoArt()
        {
            var v = new System.Windows.Media.DrawingVisual();
            using (var d = v.RenderOpen())
            {
                var c = System.Windows.Media.Color.FromRgb(0xF2, 0x6B, 0x4E);
                d.DrawRectangle(new System.Windows.Media.LinearGradientBrush(c, System.Windows.Media.Color.FromRgb(0x5B, 0x1F, 0x4E), 60), null, new System.Windows.Rect(0, 0, 300, 300));
                d.DrawEllipse(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0xD2, 0x9A)), null, new System.Windows.Point(150, 130), 52, 52);
            }
            var b = new System.Windows.Media.Imaging.RenderTargetBitmap(300, 300, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(v);
            var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b));
            using var ms = new System.IO.MemoryStream(); e.Save(ms); return ms.ToArray();
        }

        /// <summary>Telefondan (FloatingDock uygulamasi) gelen bildirim: ust kapsul gosterir ve gecmise yazar.</summary>
        public static event Action<NotificationInfo> PhoneNote;
        public static void ShowPhoneNote(NotificationInfo n) => PhoneNote?.Invoke(n);
        /// <summary>Kisa bilgi (gecmise yazilmaz): "Telefondan kopyalandi" gibi.</summary>
        public static event Action<NotificationInfo> ToastShown;
        public static void Toast(string title, string body, Action click = null, string glyph = "\uE8EA") => ToastShown?.Invoke(new NotificationInfo { AppName = "Winterdeck", Title = title, Body = body ?? "", Glyph = glyph, OnClick = click });

        /// <summary>Kapsulde tek satirlik kisa bilgi: (yazi, simge, saniye).</summary>
        public static event Action<string, string, double> CapsuleShown;
        public static void Capsule(string text, string glyph, double secs) => CapsuleShown?.Invoke(text, glyph, secs);

        /// <summary>Calani duraklat / surdur (--demo'da ornek sarkinin durumu degisir).</summary>
        public static void PlayPause()
        {
            if (Program.Demo && CurrentMedia != null) { CurrentMedia.Playing = !CurrentMedia.Playing; MediaChanged?.Invoke(CurrentMedia); }
            else Media.PlayPause();
        }

        /// <summary>Dock baglar: "Simdi caliyor" oynatici panelini ac (ada / hizli ayarlar / dock ikonu cagirir).</summary>
        public static Action OpenPlayer;
        /// <summary>Dock baglar: telefon panelini bu mesaja cevap yazma ekraniyla ac (anahtar).</summary>
        public static Action<string> OpenPhoneReply;
        public static Action OpenPhonePanel;
        /// <summary>Hizli ayarlar; true: Bluetooth cihaz listesiyle.</summary>
        public static Action<bool> OpenQuick;
        /// <summary>Kapsuldeki bildirimi kapat (cevap kutusu acilinca ustune binmesin).</summary>
        public static event Action NoteDismissed;
        public static void DismissNote() => NoteDismissed?.Invoke();
        /// <summary>Telefon paneli acik: telefon mesajlari kapsulde cikmaz (panelin listesinde zaten gorunur, ustune binmesin).</summary>
        public static bool PhonePanelOpen;
        /// <summary>Yalniz CI testi: cevap kutusuna yaz / gonder.</summary>
        public static Action<string> PhoneReplyTyped;
        public static Action PhoneReplySend;
        /// <summary>Uygulama sesi degisti (dock ikonunda tekerlek): ada kisa gosterge gosterir. (uygulama adi, 0..1)</summary>
        public static event Action<string, float> AppVolumeShown;
        public static void ShowAppVolume(string app, float v) => AppVolumeShown?.Invoke(app, v);

        // ---------- bildirim gecmisi (yalniz bellekte; diske yazilmaz) ----------
        static readonly List<NotificationEntry> history = new List<NotificationEntry>();
        public static IReadOnlyList<NotificationEntry> History => history;
        public static event Action HistoryChanged;
        public static int Unread { get; private set; }

        public static void AddNotification(NotificationEntry e)
        {
            history.Insert(0, e);
            if (history.Count > 30) history.RemoveRange(30, history.Count - 30);
            Unread++;
            Badges.OnToast(e.Info?.AppId);
            HistoryChanged?.Invoke();
        }

        public static void Remove(NotificationEntry e) { history.Remove(e); HistoryChanged?.Invoke(); }
        public static void ClearHistory() { history.Clear(); Unread = 0; HistoryChanged?.Invoke(); }
        public static void MarkRead() { if (Unread == 0) return; Unread = 0; HistoryChanged?.Invoke(); }

        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return Dil.T("şimdi");
            if (d.TotalHours < 1) return Dil.F("{0} dk önce", (int)d.TotalMinutes);
            if (d.TotalDays < 1) return Dil.F("{0} saat önce", (int)d.TotalHours);
            return t.ToString("d MMM HH:mm", Dil.Culture);
        }
    }
}
