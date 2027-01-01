<div align="center">

# Winterdeck

**Windows 11 ve 10 için sade bir masaüstü: her şeyi içinde taşıyan yüzen bir dock, üstte CPU sıcaklığını gösteren küçük bir kapsül, tam ekran Başlat menüsü ve PIN'li güvenlik kilidi.**

[![Microsoft Store](https://img.shields.io/badge/Microsoft%20Store-Winterdeck-0078D4?style=for-the-badge)](https://apps.microsoft.com/detail/9PJHFNNX1BGC)
&nbsp;
[![İndir](https://img.shields.io/badge/Kurulumsuz-.exe-8FC4FF?style=for-the-badge)](https://github.com/Enskygr234/FloatingDock/releases/latest/download/FloatingDock.exe)
&nbsp;
[![Android](https://img.shields.io/badge/Telefon-APK-3DDC84?style=for-the-badge&logo=android&logoColor=white)](https://github.com/Enskygr234/FloatingDock/releases/tag/android-son)

<sub>Eski adı FloatingDock. Aynı program, yeni isim.</sub>

![Windows 11 / 10](https://img.shields.io/badge/Windows-11%20%7C%2010-0078D4?style=flat-square&logo=windows11)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet)
![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-8FC4FF?style=flat-square)

<img src="docs/masaustu.png" width="820" alt="Winterdeck masaüstü: altta dock, üstte sistem kapsülü">

</div>

---

## Neler var?

### Dock
<img src="docs/dock.png" width="640" alt="Dock: uygulamalar, çalan müzik, kilit, Wi-Fi, ses ve saat">

- Uygulamalar, **çalan müzik**, kilit, Wi-Fi, ses ve saat tek, mat bir kapsülde
- Pencere dock'a değince ince bir **çizgiye** iner; fareyi ekranın altına götürünce geri gelir
- Fare üzerinde gezerken ikonlar büyür, yandakileri iter; üst üste binmez
- İkonları **sürükleyerek sırala**, dosya ya da uygulamayı **bırakarak sabitle**
- İkonun üstüne gelince pencerelerin **canlı önizlemesi**; sağ tıkla yeni pencere, sabitle, pencereleri kapat, Windows 11 yaslama düzenleri
- **Okunmamış rozetleri:** WhatsApp, Discord, Outlook gibi uygulamaların ikonunda kırmızı sayı
- **Çoklu monitör:** her ekranın altında ayrı bir dock

### Üst kapsül
<img src="docs/ust-kapsul.png" width="380" alt="Üst kapsül açıkken: CPU sıcaklığı, CPU kullanımı ve bellek">

- **CPU sıcaklığı**, CPU ve RAM kullanımı; istersen GPU sıcaklığı, hava durumu ve saat
- Üstüne gelince ayrıntılar açılır. Fareyle sağa sola sürüklenir, yerini hatırlar
- Tam boy pencerede ince bir çizgiye iner, tarayıcı sekmelerini kapatmaz
- Bildirimler, ses ve parlaklık göstergesi, zamanlayıcı ve pil uyarısı da burada açılır
- Sıcaklık, çalışıyorsa [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)'dan, yoksa Windows'un ısı bölgesi sayacından (yaklaşık) okunur. Bilgisayar sıcaklık bildirmiyorsa o bölüm gizlenir. GPU sıcaklığı yalnız NVIDIA kartlarda

### Güvenlik kilidi
<img src="docs/kilit.png" width="420" alt="Güvenlik kilidi ekranı ve PIN tuşları">

- Dock'taki kilit düğmesi ekranları kapatır. Biri klavyeye ya da fareye dokununca **siren sonuna kadar açılır**, doğru PIN girilince susar
- PIN 4–8 rakam. İstersen alarm 5 ya da 10 saniye sonra başlar
- Beş yanlış denemeden sonra 30 saniye bekletir; açınca kaç kez dokunulduğunu bildirir
- Bu bir **caydırıcı alarmdır**, Windows oturum kilidinin yerine geçmez: Ctrl+Alt+Del engellenemez. Önemli dosyalar için Win+L de kullan

### Pano geçmişi, oyun modu, çalışma alanları
- **Pano geçmişi:** son 30 yazı ve 6 resim dock'taki pano düğmesinde; tıklayınca yazdığın yere yapışır. Yalnız bellekte durur, parola yöneticilerinin gizli işaretlediği kopyalar alınmaz
- **Oyun modu:** tam ekran oyunda dock, kapsül ve bildirimler çekilir; istersen köşede CPU / GPU sıcaklığı kalır
- **Çalışma alanları:** birlikte kullandığın uygulamalar ve duvar kâğıdı tek tıkla (Başlat, dock'a sağ tık ya da `FloatingDock.exe --workspace "Okul"`)
- **Kilide fotoğraf:** varsayılan kapalı; açarsan alarm çalınca en çok 3 kare çeker, `Resimler\FloatingDock Kilit` klasöründe kalır

### Görünüm
- Varsayılan **Grafit** paleti: düz, mat yüzeyler ve tek buz mavisi vurgu. Açık / koyu tema ya da Windows'u takip et
- Nane & deniz, Lavanta ve Sıcak kum paletleri, yedi vurgu rengi ve Windows vurgu rengi
- Windows'ta "animasyon efektleri" kapalıysa hareketler de kapanır

### Tam ekran Başlat menüsü
<img src="docs/baslat.png" width="640" alt="Tam ekran Başlat menüsü">

Dock'un solundaki Winter logosuna ya da klavyedeki **Windows tuşuna** basınca açılır; arkadaki masaüstü bulanıklaşır.

- Büyük saat, saate göre selamlama ve tarih
- **Canlı kutular:** hava durumu (yağmur yaklaşıyorsa ne zaman başlayacağı) ve çalan müzik (oynat / duraklat)
- Sabitlenen uygulamalar ikonun renginden renkli kutularda (sağ tık → sabitle / kaldır, ok tuşlarıyla gezinme)
- Üç sayfa: **sabitlenenler**, **son kullanılan dosyalar**, harf gruplu **tüm uygulamalar**. Fare tekerleğiyle ya da alttaki noktalarla geç
- Yazmaya başlayınca **arama:** uygulamalar, ayarlar (Wi-Fi, Ekran, Windows Update…), dosyalar ve web; ok tuşları + Enter
- Kilitle / Uyku / Yeniden başlat / Kapat; kullanıcı adına tıkla → hesap ayarları, sağ tık → oturumu kapat
- Win+E, Win+D, Win+R gibi kısayollar aynen çalışır

**Windows'un kendi Başlat menüsü** de elinin altında: dock'a sağ tık → *Windows Başlat menüsünü aç*. Windows tuşunu eski menüye bırakmak için Ayarlar → *Windows tuşu bu Başlat menüsünü açsın*'ı kapat. Ayarlar → *Windows Başlat menüsü* bölümünden Windows menüsünün düzenini (sabitlenen / öneri), konumunu (ortada / solda), en çok kullanılan uygulamaları, son dosyaları, önerileri ve hesap bildirimlerini değiştirebilirsin.

### Winter Kişiselleştirme Merkezi
<img src="docs/ayarlar.png" width="700" alt="Dock ayarları ve canlı önizleme">

Dock'a sağ tık → **Winter Kişiselleştirme Merkezi…** ya da Ayarlar → **Kişiselleştirme Merkezini aç**. Solda kategoriler, ortada ayarlar, sağda **canlı önizleme** ve dock'un yakın planı. Dock ve üst kapsül ayarlarının çoğu gerçek dock'ta da hemen görünür.

- **Dock Ayarları:** boyut, köşe yuvarlaklığı, opaklık, ikon arkası, bölümler (müzik, Wi-Fi ve ses, saat), büyütme, otomatik gizleme, çizgi, rozetler, sistem tepsisi, ekranlar
- **Üst Kapsül:** nelerin görüneceği, sıcaklık uyarı sınırı, yatay konum, tam boy pencerede küçülme
- **Güvenlik Kilidi:** PIN belirle / değiştir / kaldır, alarm gecikmesi, sesi dene
- **Başlat Menüsü:** Winter logosu, genişlik / yükseklik (tam ekran ya da panel), opaklık, köşe yuvarlaklığı, bulanıklık, renk tonu, saat, kenar şeridi; sabitlenenleri sürükleyerek sıralama, ekleme / kaldırma, **kategoriler**, son kullanılan uygulamalar, önerilen dosyalar; açılma animasyonu ve konumu, arama davranışı, güç menüsü seçenekleri
- **Üst Kapsül:** renk, boyut, köşe, opaklık; bölümleri aç / kapat ve sırala (CPU, RAM, GPU, internet hızı, hava, telefonun pili, saat, kendi yazın)
- **Performans:** Akıcı / Dengeli / Tasarruf ve Winterdeck'un kendi işlemci, bellek kullanımı
- **Duvar Kâğıtları:** sekiz hazır duvar kâğıdı (Winter Night, Arctic Blue, Midnight Purple, Cyber Winter, Pure Minimal, Göl Evi, Kod Odası, Dağ Evi), kendi fotoğrafını ekleme / kaldırma, doldur / sığdır / ortala, tam ekran önizleme ve **her monitöre ayrı** duvar kâğıdı. “Uygula” Windows masaüstü arka planını gerçekten değiştirir; ilk değişiklikten önceki duvar kâğıtların saklanır ve tek tıkla geri gelir
- **Renk ve Temalar:** hazır Winter temaları (tema + palet + vurgu + Başlat tonu + duvar kâğıdı), açık / koyu, palet, vurgu rengi
- **Animasyonlar:** aç / kapat, hız, Başlat açılış efekti (yakınlaş, kaydır, belir, yok)
- **Telefon Bağlantısı:** Windows'un Telefon Bağlantısı uygulamasını aç, telefon bildirimlerini üst kapsülde göster / gizle
- **Masaüstü Widget'ları:** hava durumu, şimdi çalıyor ve Bugün kartlarını ayrı ayrı aç / kapat, sağda ya da solda
- **Eski Windows görünümüne dön:** duvar kâğıdı, Windows tuşu ve görev çubuğu Windows'un kendi hâline döner; ayarların silinmez

Winter Başlat menüsünün solundaki şeritte **Ana sayfa, Uygulamalar, Oyunlar, Belgeler, Resimler, Müzik, Videolar, Ayarlar, Denetim Masası** ve **Güç** var. Oyunlar sayfası Steam, Epic, Xbox gibi oyunları kendisi bulur; bir uygulamaya sağ tıklayıp oyunlara ekleyip çıkarabilirsin.

### Masaüstü bileşenleri

- Ekranın sağında **hava durumu**, **şimdi çalıyor** (önceki / oynat / sonraki) ve **Bugün** kartları (tarih, bildirimler, pil)
- Pencerelerin her zaman arkasında durur, odak çalmaz; Ayarlar → Dock → *Masaüstü bileşenleri* ile kapatılır

### Hızlı ayarlar, takvim ve bildirimler
<p>
<img src="docs/wifi-ses.png" width="330" alt="Wi-Fi ve ses paneli">
&nbsp;
<img src="docs/takvim.png" width="310" alt="Takvim paneli">
</p>

- Hızlı ayar kutucukları: Wi-Fi, Bluetooth, Rahatsız etme, sessiz, gece ışığı, ekran alıntısı, yansıt, erişilebilirlik
- Ses ve **parlaklık** kaydırıcıları, dizüstünde **pil** durumu, çalan müzik için **medya kartı**
- Yakındaki ağlar sinyal gücüyle listelenir: tıkla → şifreyi yaz → bağlan. Kayıtlı ağı unut, bağlantıyı kes, Wi-Fi'ı aç/kapat
- Tek tıkla sessize alma, kullanılan hoparlörün adı
- Türkçe aylık takvim (fare tekerleğiyle aylar arasında gezin)
- **Hava durumu:** ayrıntı panelinde önümüzdeki 2 saatin yağışı, 24 saatlik ve 7 günlük tahmin, nem, rüzgâr, UV, hava kalitesi, gün doğumu/batımı. Takvim panelinde saatlik özet. **Yağmur yaklaşınca üst kapsülde uyarı.** Şehir yaz ya da **konumunu kullan**; kayıtlı şehirler arasında tek tıkla geç
- **Zamanlayıcı:** takvim panelinden 1 / 5 / 10 / 25 dk geri sayım ya da kronometre; üst kapsülde geri sayar, bitince haber verir
- **Bildirim geçmişi:** kaçırdığın bildirimler takvim panelinde birikir, dock'taki saatin yanında okunmamış sayısı belirir

### Müzik ve bildirimler
- Spotify, YouTube ve tarayıcıda **çalan şey** dock'ta: kapak, şarkı, sanatçı, duraklat. İstersen dock yerine üst kapsülde
- Kapağa tıkla → **Şimdi çalıyor** oynatıcısı: büyük kapak, sürükleyerek ileri/geri, karıştır / tekrarla, yalnız Spotify'ın sesi için ayrı kaydırıcı
- Gelen **bildirimler** üst kapsülde açılır; istersen Windows'un kendi balonlarını gizler
- Tam ekran oyun ve videoda dock ve kapsül kendini gizler

## Telefonu bağlama (Android)

Winterdeck'un Android uygulaması telefonu ev ağı üzerinden bilgisayara bağlar (ikisi aynı modemde olsun; bilgisayar kablolu olabilir):

- Telefon **bildirimleri** üst kapsülde görünür
- **Pano** iki yönlü eşitlenir: bir tarafta kopyalanan yazı diğerine geçer
- **Dosya** gönderme: telefondan Paylaş → Winterdeck; bilgisayardan dock'taki telefon paneline sürükle-bırak. Gelenler bilgisayarda `İndirilenler\FloatingDock`, telefonda `Download/FloatingDock` klasörüne düşer
- Telefondan **uzaktan kumanda**: çal/duraklat, ileri/geri, ses düzeyi, bilgisayarı kilitle
- Dock'ta telefonun **pil yüzdesi**
- WhatsApp ve SMS mesajlarına **bilgisayardan cevap** yaz, **telefonumu bul** ile telefonu çaldır
- Telefon **dokunmatik fare, klavye ve sunum kumandası** olur; önce bilgisayarda izin verirsin

Eşleştirme: Kişiselleştirme Merkezi → **Telefon**'daki QR kodunu telefondaki uygulamanın **Bilgisayar** ekranından okut. Güvenlik duvarı telefonu engellese bile bilgisayar telefonu kendisi bulup bağlanır.

Bağlantı yalnız yerel ağda kurulur, internete veya bir sunucuya hiçbir şey gitmez. Her şey eşleştirmede QR ile paylaşılan anahtarla AES-256-GCM ile şifrelenir. Anahtar bilgisayarda Windows DPAPI ile korunarak saklanır.

## Kurulum

**Kolay yol:** [Microsoft Store'dan kur](https://apps.microsoft.com/detail/9PJHFNNX1BGC). Uyarı çıkmaz, güncellemeler kendiliğinden gelir.

**Kurulumsuz:**

1. **[FloatingDock.exe dosyasını indir](https://github.com/Enskygr234/FloatingDock/releases/latest/download/FloatingDock.exe)** (yaklaşık 80 MB, .NET kurmaya gerek yok) — ya da [sitemden](https://enskygr234.github.io/?q=FloatingDock)
2. Çalıştır. İmzasız olduğu için Windows SmartScreen uyarı verebilir: **Ek bilgi → Yine de çalıştır**
3. Açılışta otomatik başlaması için dock'a **sağ tıkla → Windows açılışında başlat**

Gereksinim: **Windows 11** ya da **Windows 10 (1809 ve üzeri)**. Aynı exe iki sistemde de çalışır; Windows 10'da arka plan bulanıklığı Windows 10'un kendi akrilik efektiyle (1803+) yapılır.

## Kaldırma / eski görev çubuğuna dönme

Dock'a **sağ tıkla → Dock'u kapat**. Windows görev çubuğu eski ayarlarıyla geri gelir.
Ya da Kişiselleştirme Merkezi → **Eski Windows görünümüne dön**: duvar kâğıdı da Winter'dan önceki hâline döner, Windows tuşu Windows'un Başlat menüsünü açar ve açılışta başlatma kapanır.
Otomatik başlatmayı açtıysan önce aynı menüden kapat, sonra `FloatingDock.exe` dosyasını silebilirsin.

Program beklenmedik şekilde kapanırsa ve görev çubuğu geri gelmezse: `Ctrl+Shift+Esc` → Görev Yöneticisi → **Windows Gezgini**'ni yeniden başlat, ardından *Ayarlar → Kişiselleştirme → Görev çubuğu → Görev çubuğu davranışları → Görev çubuğunu otomatik olarak gizle* seçeneğini kapat.

## Gizlilik

- Varsayılan olarak internete **hiçbir şey göndermez**. (Başlat menüsünde "web'de ara"ya basarsan arama yalnızca o an varsayılan tarayıcında açılır.)
- Tek istisna, kendin açarsan **hava durumu**: ayarlara girdiğin şehir adı bir kez [open-meteo.com](https://open-meteo.com)'a gönderilip koordinata çevrilir, sonra 15 dakikada bir o koordinatın tahmini ve hava kalitesi alınır. **Konumumu kullan** dersen koordinat Windows konum servisinden gelir ve yer adını bulmak için [bigdatacloud.net](https://www.bigdatacloud.com)'e de gönderilir. Başka veri gönderilmez; şehir kutusunu boşaltınca kapanır.
- **Windows bildirim balonlarını gizle** açıksa her uygulamanın Windows ayarlarındaki "Bildirim başlıklarını göster" seçeneği kapatılır (bildirim merkezine yazılmaya devam eder). Eski değerler saklanır; ayar kapanınca ya da dock kapanınca hepsi eski hâline döner.
- Sistem tepsisi için Winterdeck bir tepsi sunucusu çalıştırır ([ManagedShell](https://github.com/cairoshell/ManagedShell), Apache-2.0). Dock kapanınca ikonlar Windows görev çubuğuna geri döner.
- **Güvenlik kilidi** PIN'i düz yazı olarak saklanmaz; `settings.json`'a yalnız tuzlu özeti (PBKDF2) yazılır. Kilitliyken basılan tuşlar kaydedilmez.
- **Telefon bağlantısı** yalnız yerel ağdadır ve uçtan uca şifrelidir (AES-256-GCM, eşleştirme anahtarı DPAPI ile korunur); bildirim, pano ve dosyalar başka hiçbir yere gönderilmez.
- Sıcaklık ve kullanım değerleri yalnız ekranda gösterilir, saklanmaz ve gönderilmez.
- Çalan medya bilgisi Windows'un kendi medya arayüzünden alınır.
- Bildirimler, Windows'un yerel bildirim veritabanından (`%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db`) **sadece okunarak** alınır; hiçbir şey kaydedilmez veya değiştirilmez.
- **Windows Başlat menüsü** ayarları yalnızca Windows'un kendi Başlat ayarlarını (`HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced`) değiştirir; Ayarlar uygulamasıyla aynı değerleri yazar, Gezgin'e kod eklenmez.
- Wi-Fi şifreleri yalnızca Windows'un kendi kayıtlı ağ profiline yazılır (Windows ayarlarından bağlanmakla aynı); yanlış şifreyle oluşturulan profil hemen silinir.
- Bildirim geçmişi yalnızca bellekte tutulur, diske yazılmaz; program kapanınca silinir.
- Winter duvar kâğıtları `%LOCALAPPDATA%\FloatingDock\Wallpapers\` klasörüne ekranın çözünürlüğünde çizilir, eklediğin görseller `Wallpapers\custom\` klasörüne kopyalanır. Windows'a Ayarlar uygulamasıyla aynı yoldan (IDesktopWallpaper) uygulanır; eski duvar kâğıtlarının yolu `settings.json`'da saklanır ve “geri al” ile geri yazılır.
- Ayarlar `%LOCALAPPDATA%\FloatingDock\` klasöründe (`settings.json`, Başlat sabitlemeleri `start-pins.txt`) ve `HKCU\Software\FloatingDock` altında durur; hata olursa kayıt `error.log` dosyasına yazılır.

## Bilinen sınırlar

- İndirme ilerlemesi gösterilmiyor: uygulamalar bunu yalnız Windows'un kendi görev çubuğuna bildiriyor.
- CPU sıcaklığı her bilgisayarda okunamaz (yukarıya bak).
- Kulaklık takılıysa alarm kulaklıktan çalar.
- Windows'un kendi ses göstergesi de çıkmaya devam eder.
- Kurumsal (kullanıcı adı + şifre isteyen, 802.1X) Wi-Fi ağlarına panelden bağlanılamaz; panel bu ağlar için Windows ayarlarını açar.
- "Windows bildirim balonlarını gizle" açıkken, daha önce hiç bildirim göndermemiş bir uygulamanın **ilk** bildirimi bir kez Windows balonu olarak da çıkabilir.

## Derleme

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

Panelleri dock olmadan denemek için: `FloatingDock.exe --panel baslat|wifi|takvim|ayarlar|tepsi|hava|muzik|kisisel [saniye]` (Kişiselleştirme Merkezi'nde bir kategori: `--panel kisisel 20 duvar`) (ayarlar için bir bölüme kaydırmak: `--panel ayarlar 20 "Windows Başlat menüsü"`) (ekran görüntüsü için örnek verilerle: sonuna `--demo` ekle).

C# / WPF, .NET 10 · Lisans: [MIT](LICENSE) · Yapan: [Winterdeveloper](https://enskygr234.github.io)
