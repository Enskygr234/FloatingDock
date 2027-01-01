namespace FloatingDock
{
    /// <summary>
    /// Hazir olan ama 2.3'e konmayan parcalar: masaustu saati, kendi videon, muzige uyan dock. 2.4'te acilacak.
    /// Denemek icin: dotnet publish -p:Ekstra=1 (test derlemesi, tools/hizli_test.ps1 bununla calisir).
    /// </summary>
    static class Extras
    {
#if EKSTRA
        public static bool On => true;
#else
        public static bool On => false;
#endif
        /// <summary>Ayarlar aramasinda da cikmasin.</summary>
        public static bool Hides(string page, string title) => !On && (title == "Müziğe uyan dock" || page == "bilesen" && (title is "Masaüstü saati" or "Yeri" or "Boyu" or "Dokusu" or "Arkasına cam kutu"));
    }
}
