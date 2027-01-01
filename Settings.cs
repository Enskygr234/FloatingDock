using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace FloatingDock
{
    /// <summary>Kullanici ayarlari: %LOCALAPPDATA%\FloatingDock\settings.json</summary>
    class Settings
    {
        static readonly string Dir = Store.DataDir;
        static readonly string FilePath = Path.Combine(Dir, "settings.json");

        /// <summary>v2.3 arayuz dili: "auto" (Windows Turkceyse Turkce, degilse Ingilizce) | "tr" | "en".</summary>
        public string Language { get; set; } = "auto";
        /// <summary>v2.3: ilk kullanildigi gun (yyyy-MM-dd) ve Store puani soruldu mu (Rate).</summary>
        public string FirstSeen { get; set; } = "";
        public bool RateAsked { get; set; }
        /// <summary>Karsilama ekraninda dil degisti: yeniden baslayinca karsilama bastan gelsin.</summary>
        public bool WelcomeAgain { get; set; }
        /// <summary>"system" | "dark" | "light"</summary>
        public string Theme { get; set; } = "system";
        /// <summary>"frost" (buz mavisi) | "windows" (Windows vurgu rengi)</summary>
        public string Accent { get; set; } = "auto";
        /// <summary>Renk paleti: "mint" (Nane & deniz) | "lavender" (Lavanta) | "sand" (Sicak kum).</summary>
        public string Palette { get; set; } = "graphite";
        /// <summary>Dock uygulama kutulari: "none" (kutusuz) | "pastel" (ikonun renginden) | "white".</summary>
        public string DockTiles { get; set; } = "none";
        /// <summary>Tasarim surumu: eski ayar dosyalari yeni gorunume bir kez tasinir (Load).</summary>
        public int DesignVersion { get; set; }
        /// <summary>Dock kapsulu: kose (px), opaklik (yuzde), icindeki bolumler, gizliyken kalan cizgi.</summary>
        public int DockRadius { get; set; } = 18;
        public int DockOpacity { get; set; } = 100;
        public bool DockMedia { get; set; } = true;
        public bool DockStatus { get; set; } = true;
        public bool DockClock { get; set; } = true;
        public bool DockLine { get; set; } = true;
        /// <summary>Ust kapsul: CPU sicakligi ve diger bilgiler; buyutulmus pencerede cizgiye iner.</summary>
        public bool TopCapsule { get; set; } = true;
        public bool TopTemp { get; set; } = true;
        public bool TopCpu { get; set; } = true;
        public bool TopRam { get; set; } = true;
        public bool TopGpu { get; set; }
        public bool TopWeather { get; set; }
        public bool TopClock { get; set; }
        public bool TopShrink { get; set; } = true;
        /// <summary>v2.2: hizli ayarlarda uygulama sesleri acik mi.</summary>
        public bool MixerOpen { get; set; } = true;
        /// <summary>v2.2: kuculunce ne kalsin: "eyes" (iki goz) | "eye" (tek goz) | "line"; gozun rengi (Eyes.Palette ya da "accent"); fareye baksin.</summary>
        public string TopRest { get; set; } = "face";
        /// <summary>v2.2: goz stili (robot, cat, heart, pixel) ve suratin tepki vermesi.</summary>
        public string EyeStyle { get; set; } = "robot";
        public bool FaceMoods { get; set; } = true;
        /// <summary>v2.2: surat, kapsul stiline gore giyinsin (sakura, gece, yilbasi...).</summary>
        public bool FaceTheme { get; set; } = true;
        /// <summary>Gecici Yilbasi stilinden once secili olan stil (Ocak ortasinda geri doner).</summary>
        public string TopStyleBefore { get; set; } = "classic";
        /// <summary>v2.2 kapsul eklentileri.</summary>
        public bool ShotPreview { get; set; } = true;
        /// <summary>v2.3 ekran kaydi: bilgisayarin sesi, mikrofon (istenmedikce kapali), 3-2-1, dock dugmesi.</summary>
        public bool RecSound { get; set; } = true;
        public bool RecMic { get; set; }
        public bool RecCount { get; set; } = true;
        public bool DockRecord { get; set; }
        /// <summary>Ekran karti kodlayicisi bu bilgisayarda takildi: kayit yazilimla, eski yakalamayla yapilir.</summary>
        public bool RecSafe { get; set; }
        public bool PrivacyDot { get; set; } = true;
        public bool NewYearCountdown { get; set; } = true;
        /// <summary>Windows isi bolgesi CPU isisi degildir (cogu bilgisayarda sabit, uydurma bir deger): istenmedikce gosterme.</summary>
        public bool ApproxTemp { get; set; } = false;
        /// <summary>v2.2: islemciyi uzun sure yoran uygulamayi soyle.</summary>
        /// <summary>Sakin mod: kucuk haberler (internet, indirme, klavye, pil, yoran uygulama...) susar. Mesajlar, alarm ve kamera uyarisi kalir.</summary>
        public bool CalmMode { get; set; }
        public bool HeavyAlert { get; set; } = true;
        /// <summary>v2.2 pomodoro: odak ve mola suresi (dk), odakta bildirimler sussun, bugun biten tur.</summary>
        public int PomoWork { get; set; } = 25;
        public int PomoBreak { get; set; } = 5;
        public bool PomoQuiet { get; set; }
        public string PomoDay { get; set; } = "";
        /// <summary>v2.2: surat havaya gore giyinsin; adi; dogum gunu ("MM-dd") ve kutlanan son gun.</summary>
        /// <summary>v2.2: dock'un ustunde gezen surat ve boyu.</summary>
        public bool Pet { get; set; } = true;
        public double PetSize { get; set; } = 1.1;
        /// <summary>Gezmesin, birakildigi yerde otursun (PetX: dock boyunca yeri, 0-1).</summary>
        public bool PetSit { get; set; }
        /// <summary>Gezen surat bos masaustune de insin.</summary>
        public bool PetRoam { get; set; } = true;
        /// <summary>Masaustunde gezerken bos duran imleci kapip kacirsin.</summary>
        public bool PetGrab { get; set; } = true;
        public double PetX { get; set; } = 0.9;
        public bool FaceWeather { get; set; } = true;
        public string FaceName { get; set; } = "";
        public string Birthday { get; set; } = "";
        public string BirthdayDone { get; set; } = "";
        /// <summary>v2.2 kapsul haberleri: internet, indirme, klavye dili, telefon pili, okunmamis mesajin uygulamasi; arama gelince muzik dursun.</summary>
        public bool InternetNote { get; set; } = true;
        public bool DownloadNote { get; set; } = true;
        public bool KeyboardNote { get; set; } = true;
        public bool PhoneBatteryNote { get; set; } = true;
        public bool MessageBadge { get; set; } = true;
        public bool PhoneCallPause { get; set; } = true;
        public int PomoCount { get; set; }
        public string EyeColor { get; set; } = "ice";
        public bool EyeFollow { get; set; } = true;
        /// <summary>v2.2: ust kapsulun gorunumu (boyut %, opaklik %, kose px, renk) ve icindekilerin sirasi.</summary>
        public int TopScale { get; set; } = 100;
        /// <summary>"classic" | "snow" | "rings" | "neon" | "clock" (CapsuleStyle)</summary>
        public string TopStyle { get; set; } = "classic";
        public int TopOpacity { get; set; } = 100;
        public int TopRadius { get; set; } = 17;
        public string TopColor { get; set; } = "dark";
        public bool TopNet { get; set; }
        public bool TopPhone { get; set; }
        public string TopText { get; set; } = "";
        public List<string> TopOrder { get; set; } = new List<string>();
        /// <summary>v2.2: Win+R bizim Calistir panelini acsin; yeri: "dock" | "center" | "left".</summary>
        public bool RunBox { get; set; } = true;
        public string RunPosition { get; set; } = "dock";
        public bool RunFillLast { get; set; } = true;
        public bool RunKeepHistory { get; set; } = true;
        public bool RunWindowsHistory { get; set; } = true;
        public List<string> RunHistory { get; set; } = new List<string>();
        public List<string> RunFavorites { get; set; } = new List<string> { "cmd", "notepad", "calc", "taskmgr", "%temp%" };
        /// <summary>v2.2: yeni surume kendiliginden bak (GitHub); haber verilen son surum.</summary>
        public bool UpdateCheck { get; set; } = true;
        public string UpdateTold { get; set; } = "";
        /// <summary>"fluid" | "balanced" | "saver"</summary>
        public string PerfMode { get; set; } = "balanced";
        /// <summary>CPU bu sicakligi gecince kapsuldeki deger uyari rengine doner.</summary>
        public int TopHot { get; set; } = 85;
        /// <summary>Telefon uygulamasiyla baglanti: eslesme anahtari (Windows DPAPI ile korunur), bilgisayar kimligi, port, telefonun adi.</summary>
        public string PhoneKey { get; set; } = "";
        public string PhonePcId { get; set; } = "";
        public int PhonePort { get; set; }
        public string PhoneName { get; set; } = "";
        /// <summary>Telefonun son bilinen IP'si: bilgisayar once buradan arar.</summary>
        public string PhoneHost { get; set; } = "";
        /// <summary>Kopyalanan yazi iki yonde gecsin; dock'ta telefon dugmesi (pil yuzdesiyle).</summary>
        public bool PhoneClipboard { get; set; } = true;
        /// <summary>v2.2: telefon fare ve klavye olabilsin (bilgisayarda izin verilince acilir).</summary>
        public bool PhoneInput { get; set; }
        public bool DockPhone { get; set; } = true;
        /// <summary>v2.1: pano gecmisi (yalniz bellekte), dock'ta pano dugmesi, muzik kapagindan renk, kapsulde muzik / aktarim.</summary>
        public bool ClipHistory { get; set; } = true;
        public bool DockClips { get; set; } = true;
        /// <summary>v2.3: alt dock'un temasi (DockLook), dock'ta hizli not ve odak dugmeleri.</summary>
        public string DockLook { get; set; } = "plain";
        public bool DockNotes { get; set; } = true;
        /// <summary>v2.3: Nabiz stilinde saatin yaninda iki goz (istege bagli).</summary>
        public bool PulseEyes { get; set; }
        /// <summary>v2.3: ust kapsule tiklayinca / asagi cekince denetim ekrani acilir.</summary>
        public bool GlassPanel { get; set; } = true;
        /// <summary>v2.3: kullanicinin yaptigi temalar (OwnThemes); hareketli duvar kagidi: hareket, yogunluk (%), pilde dursun.</summary>
        public List<OwnTheme> OwnThemes { get; set; } = new List<OwnTheme>();
        /// <summary>v2.3 Magazadan alinan temalarin kimlikleri (Shop).</summary>
        public List<string> ShopOwned { get; set; } = new List<string>();
        public string LiveWall { get; set; } = "";
        /// <summary>v2.3: LiveWall "video" iken donen dosya.</summary>
        public string LiveVideo { get; set; } = "";
        /// <summary>v2.3: dock ve paneller calan sarkinin kapagindan renk alir.</summary>
        public bool DockSong { get; set; }
        /// <summary>v2.3 masaustu saati: "" | dag | buyuk | yigin | elyazi | yazi | duvar.</summary>
        public string DeskClock { get; set; } = "";
        public int DeskClockSize { get; set; } = 100;
        public string DeskClockPlace { get; set; } = "ust";
        /// <summary>beyaz | cam | cizgi | altin | vurgu | koyu</summary>
        public string DeskClockInk { get; set; } = "beyaz";
        /// <summary>Saatin arkasinda buzlu cam kutu.</summary>
        public bool DeskClockBox { get; set; }
        public int LiveAmount { get; set; } = 100;
        public bool LiveBattery { get; set; } = true;
        public bool DockFocus { get; set; } = true;
        public bool DockMediaColor { get; set; } = true;
        public bool TopSmart { get; set; } = true;
        /// <summary>v2.3 canli takip: suren isler kapsulun yaninda yuvarlak olarak durur.</summary>
        public bool LiveTrack { get; set; } = true;
        /// <summary>Oyun modu: tam ekran oyunda bildirimleri sustur; kosede sicaklik.</summary>
        public bool GameMode { get; set; } = true;
        public bool GameOverlay { get; set; } = true;
        /// <summary>Alarm calinca kamerayla fotograf cek (varsayilan kapali).</summary>
        public bool LockPhoto { get; set; }
        public List<Workspace> Workspaces { get; set; } = new List<Workspace>();
        /// <summary>Guvenlik kilidi: PIN'in tuzlu ozeti (PIN'in kendisi yazilmaz), alarm gecikmesi (sn), dock'taki kilit dugmesi.</summary>
        public string LockHash { get; set; } = "";
        public string LockSalt { get; set; } = "";
        public int LockDelay { get; set; }
        public bool LockButton { get; set; } = true;
        /// <summary>v2.2 kilit arka plani (LockBackground), bulaniklik ve karartma (%).</summary>
        public string LockBack { get; set; } = "desktop";
        public bool LockBlur { get; set; } = true;
        public int LockDim { get; set; } = 45;
        /// <summary>"small" | "medium" | "large"</summary>
        public string DockSize { get; set; } = "medium";
        public bool Magnify { get; set; } = true;
        public bool AutoHide { get; set; } = true;
        /// <summary>Rahatsiz etme: bildirimler adada gosterilmez, sadece gecmise yazilir.</summary>
        public bool DoNotDisturb { get; set; }
        /// <summary>Windows 11 panel malzemesi: "acrylic" | "mica" | "micaalt"</summary>
        public string Backdrop { get; set; } = "acrylic";
        /// <summary>Dock'ta Gorev gorunumu (Win+Tab) dugmesi.</summary>
        public bool TaskViewButton { get; set; } = true;
        /// <summary>Dock'ta Widget'lar (Win+W) dugmesi (yalniz Windows 11).</summary>
        public bool WidgetsButton { get; set; }
        /// <summary>Birden fazla monitorde her ekranin altinda ayri bir dock.</summary>
        public bool DockOnAllScreens { get; set; } = true;
        /// <summary>Her dock yalnizca kendi ekranindaki pencereleri gosterir (sabitlenenler her yerde durur).</summary>
        public bool DockAppsPerScreen { get; set; } = true;
        /// <summary>Dock'ta sabitlenen uygulamalarin sirasi (anahtar = exe yolu ya da kisayol).</summary>
        public List<string> DockOrder { get; set; } = new List<string>();
        /// <summary>Surukle-birak ile eklenen sabitler (kisayol / exe yolu).</summary>
        public List<string> DockExtra { get; set; } = new List<string>();
        /// <summary>Gorev cubugu sabitlerinden dock'ta gizlenenler.</summary>
        public List<string> DockHidden { get; set; } = new List<string>();

        // ---------- v1.3 ----------
        /// <summary>Dock'ta sistem tepsisi (arka plan uygulama ikonlari) dugmesi.</summary>
        public bool TrayButton { get; set; } = true;
        /// <summary>v2.3 Baslat: "dock" (dock yukari uzar) | "full" (tam ekran ya da ayri panel).</summary>
        public string StartStyle { get; set; } = "dock";
        /// <summary>v2.3: dock bir kez sadelesti (not, odak, kilit denetim ekraninda; pano okun altinda). Sonra acilan dugmelere dokunulmaz.</summary>
        public bool DockTidy { get; set; }
        /// <summary>Masaustunde hava / muzik / bugun kartlari (kil kabuk).</summary>
        public bool DesktopWidgets { get; set; } = true;
        /// <summary>Windows'un kendi bildirim balonlarini kapat: bildirimler yalniz adada gorunur.</summary>
        /// <summary>Yalniz Store paketinde: soruldu mu, gorev cubugu gizlensin mi.</summary>
        public bool StoreAsked { get; set; }
        public bool StoreHideTaskbar { get; set; }
        public bool HideWindowsBanners { get; set; }
        /// <summary>Balonlari kapatirken degistirdigimiz uygulamalarin eski "ShowBanner" degerleri (null = deger yoktu). Geri almak icin.</summary>
        public Dictionary<string, int?> BannerBackup { get; set; } = new Dictionary<string, int?>();
        /// <summary>Adanin yatay yeri: ortasinin ekran genisligine orani (0 sol .. 1 sag). Ada suruklenince yazilir.</summary>
        public double IslandX { get; set; } = 0.5;
        /// <summary>Ses / parlaklik degisince adada gosterge.</summary>
        public bool IslandOsd { get; set; } = true;
        /// <summary>Sarja takilinca ve pil azalinca adada uyari (yalniz dizustu).</summary>
        public bool IslandBattery { get; set; } = true;
        /// <summary>Hava durumu icin sehir (bos = kapali). Koordinatlar ilk aramada bulunup saklanir.</summary>
        public string WeatherCity { get; set; } = "";
        public string WeatherPlace { get; set; } = "";
        public double WeatherLat { get; set; }
        public double WeatherLon { get; set; }
        /// <summary>Dock ikonlarinda okunmamis rozetleri.</summary>
        public bool Badges { get; set; } = true;
        /// <summary>Konumu Windows konum servisiyle bul (sehir yazmadan).</summary>
        public bool WeatherAuto { get; set; }
        /// <summary>Yagis yaklasinca adada uyar.</summary>
        public bool WeatherRainAlert { get; set; } = true;
        /// <summary>Kayitli sehirler: "ad|enlem|boylam" (panelde aralarinda gecilir).</summary>
        public List<string> WeatherSaved { get; set; } = new List<string>();

        // ---------- v1.6: Winter Kisisellestirme Merkezi ----------
        /// <summary>Ekran basina duvar kagidi: anahtar = Windows monitor yolu (IDesktopWallpaper), deger = duvar kagidi kimligi ("winter-night" | "custom:dosya.jpg").</summary>
        public Dictionary<string, string> WallpaperPerMonitor { get; set; } = new Dictionary<string, string>();
        /// <summary>"fill" (doldur) | "fit" (sigdir) | "center" (ortala).</summary>
        public string WallpaperFit { get; set; } = "fill";
        /// <summary>Kullanicinin ekledigi gorseller (Wallpapers\custom klasorundeki dosya adlari).</summary>
        public List<string> WallpaperCustom { get; set; } = new List<string>();
        /// <summary>Ilk degisiklikten onceki Windows duvar kagitlari (monitor yolu -> dosya); geri donmek icin.</summary>
        public Dictionary<string, string> WallpaperBackup { get; set; } = new Dictionary<string, string>();
        public int WallpaperBackupPosition { get; set; } = -1;

        /// <summary>Baslat dugmesindeki logo: "winter" | "classic".</summary>
        public string StartLogo { get; set; } = "winter";
        /// <summary>Baslat menusu genisligi / yuksekligi (ekranin yuzdesi; 100 = tam ekran).</summary>
        public int StartWidth { get; set; } = 100;
        public int StartHeight { get; set; } = 100;
        /// <summary>Zemin opakligi (yuzde, 40-100).</summary>
        public int StartOpacity { get; set; } = 78;
        /// <summary>Kose yuvarlakligi (piksel, panel modunda).</summary>
        public int StartRadius { get; set; } = 32;
        /// <summary>Arkadaki masaustunu bulaniklastir.</summary>
        public bool StartBlur { get; set; } = true;
        /// <summary>Zemin tonu: "theme" | "accent" | "winter" | "midnight".</summary>
        public string StartTint { get; set; } = "theme";
        /// <summary>Acilis animasyonu: "zoom" | "slide" | "fade" | "none".</summary>
        public string StartAnimation { get; set; } = "zoom";
        /// <summary>Panel modunda konum: "center" | "left" | "bottom".</summary>
        public string StartPosition { get; set; } = "center";
        /// <summary>Soldaki kisayol seridi (Ana sayfa, Uygulamalar, Oyunlar, Belgeler...).</summary>
        public bool StartSidebar { get; set; } = true;
        public bool StartShowClock { get; set; } = true;
        public bool StartRecentApps { get; set; } = true;
        public bool StartSuggestedFiles { get; set; } = true;
        /// <summary>Son acilan uygulamalar (Baslat'tan; en yeni basta).</summary>
        public List<string> StartRecentList { get; set; } = new List<string>();
        /// <summary>Kullanicinin kategorileri: ad -> uygulama kimlikleri.</summary>
        public Dictionary<string, List<string>> StartCategories { get; set; } = new Dictionary<string, List<string>>();
        /// <summary>Oyunlar sayfasina elle eklenen / cikarilan uygulamalar.</summary>
        public List<string> StartGames { get; set; } = new List<string>();
        public List<string> StartNotGames { get; set; } = new List<string>();
        /// <summary>Arama: klavyeden yazinca aramaya basla, ayarlar / dosyalar / web sonuclari.</summary>
        public bool SearchTypeToStart { get; set; } = true;
        public bool SearchSettings { get; set; } = true;
        public bool SearchFiles { get; set; } = true;
        public bool SearchWeb { get; set; } = true;
        /// <summary>Guc menusu: "lock","sleep","hibernate","signout","restart","shutdown".</summary>
        public List<string> PowerButtons { get; set; } = new List<string> { "lock", "sleep", "restart", "shutdown" };
        public bool PowerConfirm { get; set; } = true;

        /// <summary>Animasyonlar acik mi (Windows'ta kapaliysa yine kapali) ve hiz carpani (0.5 hizli .. 1.6 yavas).</summary>
        public bool Animations { get; set; } = true;
        public double AnimSpeed { get; set; } = 1.0;
        /// <summary>Dock ikonlari uzerine gelince ne kadar buyusun (0.1 .. 0.6).</summary>
        public double MagnifyAmount { get; set; } = 0.32;

        /// <summary>Telefon Baglantisi (Phone Link) bildirimleri adada gosterilsin.</summary>
        public bool PhoneIsland { get; set; } = true;

        /// <summary>Masaustu bilesenleri: hangi kartlar ve hangi tarafta.</summary>
        public bool WidgetWeather { get; set; } = true;
        public bool WidgetMusic { get; set; } = true;
        public bool WidgetToday { get; set; } = true;
        public string WidgetSide { get; set; } = "right";

        /// <summary>Ayar dosyasi hic yoktu: karsilama ekrani gosterilir.</summary>
        public static bool FirstRun { get; private set; }
        static Settings current;
        public static Settings Current => current ??= Load();

        public event Action Changed;

        static Settings Load()
        {
            Settings s = null;
            Store.Import();
            try
            {
                FirstRun = !File.Exists(FilePath) && !File.Exists(Backup);
                if (File.Exists(FilePath)) s = Read(FilePath);
            }
            catch (Exception ex)
            {
                Program.Log(ex);
                try { File.Copy(FilePath, FilePath + ".bozuk", true); } catch { }
            }
            // dosya bozulduysa (kayit aninda elektrik kesilmesi) bir onceki kayittan don: PIN ve telefon eslesmesi kaybolmasin
            if (s == null && File.Exists(Backup)) try { s = Read(Backup); } catch (Exception ex) { Program.Log(ex); }
            s ??= new Settings();
            if (s.DesignVersion < 2030)
            {
                // eski renkli kil gorunumunden sade grafit gorunume bir kez gec; sonraki secimler korunur
                s.DesignVersion = 2030;
                s.Palette = "graphite"; s.Accent = "auto"; s.DockTiles = "none";
            }
            if (!s.DockTidy) { s.DockTidy = true; s.DockNotes = s.DockFocus = s.DockClips = s.LockButton = false; }
            return s;
        }

        static string Backup => FilePath + ".yedek";
        static Settings Read(string file)
        {
            var t = File.ReadAllText(file);
            return (string.IsNullOrWhiteSpace(t) || t[0] == '\0' ? null : JsonSerializer.Deserialize<Settings>(t)) ?? throw new InvalidDataException("Ayar dosyası boş: " + file);
        }

        public void Save()
        {
            SaveQuiet();
            Changed?.Invoke();
        }

        /// <summary>Yalniz dosyaya yazar, Changed olayini tetiklemez (her is parcacigindan guvenli).</summary>
        public void SaveQuiet()
        {
            lock (FilePath)
            {
                for (int i = 0; ; i++)
                    try
                    {
                        Directory.CreateDirectory(Dir);
                        var json = System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                        // once yanina yaz, diske indir, sonra yer degistir: yarim dosya hic olusmaz, onceki kayit yedekte kalir
                        var tmp = FilePath + ".yeni";
                        using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(json, 0, json.Length); f.Flush(true); }
                        if (File.Exists(FilePath)) File.Replace(tmp, FilePath, Backup, true); else File.Move(tmp, FilePath);
                        break;
                    }
                    catch (Exception ex) { if (i >= 3) { Program.Log(ex); break; } System.Threading.Thread.Sleep(30); } // liste o an degisiyor ya da dosya baska bir programda acik
            }
        }

        [System.Text.Json.Serialization.JsonIgnore] public double ItemSize => DockSize == "small" ? 36 : DockSize == "large" ? 52 : 44;
        [System.Text.Json.Serialization.JsonIgnore] public double IconSize => DockSize == "small" ? 22 : DockSize == "large" ? 34 : 28;

        /// <summary>Tema/boyut gibi tum arayuzu etkileyen degisiklikler icin uygulamayi yeniden baslatir.</summary>
        public static void Restart()
        {
            if (SecurityLock.Active) { SecurityLock.Unlocked -= Restart; SecurityLock.Unlocked += Restart; return; } // kilitliyken bekle: PIN girilince
            try
            {
                Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = false });
                Application.Current.Shutdown();
            }
            catch (Exception ex) { Program.Log(ex); }
        }
    }
}
