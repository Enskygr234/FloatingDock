# Microsoft Store'a yükleme

1. **Hesap:** https://storedeveloper.microsoft.com adresinden "Individual" (bireysel) hesap aç. Ücretsiz. Kimlik ve selfie ister.
2. **İsim ayır:** Partner Center > Apps and games > New product > MSIX or PWA app > `Winterdeck` (eski adı FloatingDock).
3. **Kimlik değerleri:** Ürünün içinde Product management > Product identity. Oradaki üç değeri `store/kimlik.json` içine yaz (gizli değiller).
4. **Paket:** Yazınca GitHub kendisi `ci-store` dalına `FloatingDock-Store.msix` koyar. Packages sayfasına onu yükle. İmza gerekmez, Store imzalar.
5. **Yazılar:** `store/magaza-yazilari.md`, resimler `store/ekran/`.
6. **Gizlilik adresi** ve **yaş anketi:** anketi dürüst doldur (uygulamada internet var, sohbet ve satın alma yok).
7. **Notes for certification:** `store/sertifika-notlari.md`.
8. Submit to certification.
