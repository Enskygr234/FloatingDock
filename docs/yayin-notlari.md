FloatingDock sıfırdan tasarlandı. Renkli kutular ve geniş üst çubuk gitti; yerine sade, mat tek bir dock ve küçük bir üst kapsül geldi.

![FloatingDock 2.0](https://raw.githubusercontent.com/Enskygr234/FloatingDock/v2.0.0/docs/masaustu.png)

## Yenilikler

### Dock
- Uygulamalar, çalan müzik, kilit, Wi-Fi, ses ve saat tek parçada
- Pencere üstüne gelince ince bir çizgiye iner, fareyi alta götürünce geri gelir
- İkonlar büyürken artık üst üste binmez, yandakileri iter

### Üst kapsül
- CPU sıcaklığı, CPU ve RAM kullanımı; istersen GPU sıcaklığı, hava durumu ve saat
- Sağa sola sürüklenir. Tam boy pencerede küçülür, tarayıcı sekmelerini kapatmaz

### Güvenlik kilidi
- PIN belirle, dock'taki kilit düğmesine bas. Biri klavyeye ya da fareye dokununca siren çalar, doğru PIN girilince susar
- Caydırıcı bir alarmdır; Windows oturum kilidinin (Win+L) yerine geçmez

### Ayarlar
- Canlı önizleme ve yakın plan; dock ayarlarının çoğu yeniden başlatmadan uygulanır
- 1.5'ten beri: Winter Kişiselleştirme Merkezi, beş duvar kâğıdı, özelleştirilebilir Başlat menüsü, kategoriler ve oyunlar sayfası

### Düzeltmeler
- Sistem tepsisi açıkken dock'un açılışta kapanması
- Yeni sürüm açılınca eskisinin yerine kendiliğinden geçer

## Bilmen gerekenler
- Eski sürümden geçince palet ve vurgu rengi yeni görünüme sıfırlanır. Sabitlediğin uygulamalar ve diğer ayarların kalır
- CPU sıcaklığını her bilgisayar Windows'a bildirmez. Görünmüyorsa LibreHardwareMonitor açıkken oradan okunur
- GPU sıcaklığı yalnız NVIDIA kartlarda okunur

**FloatingDock.exe** dosyasını indirip çalıştır. .NET kurmaya gerek yok. SmartScreen uyarısında **Ek bilgi → Yine de çalıştır**. Windows 11 ya da Windows 10 (1809 ve üzeri).
