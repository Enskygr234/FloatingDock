using System;
using System.Collections.Generic;
using System.Globalization;

namespace FloatingDock
{
    /// <summary>
    /// Arayuz dili. Koddaki metinler Turkce yazilir: Dil.T("Kaydet"), icinde deger varsa Dil.F("{0} dk", m).
    /// Ingilizcede karsiligi DilEn.cs'ten gelir; karsiligi yoksa Turkcesi gorunur, hicbir sey bozulmaz.
    /// </summary>
    static class Dil
    {
        static readonly Dictionary<string, string> table;
        static readonly CultureInfo culture;

        static Dil()
        {
            // Yalniz testler icin: FD_LANG=tr|en ayardan once gelir
            var want = Environment.GetEnvironmentVariable("FD_LANG");
            if (want != "tr" && want != "en") want = Settings.Current.Language;
            if (want != "tr" && want != "en") want = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "tr" || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
            En = want == "en";
            culture = CultureInfo.GetCultureInfo(En ? "en-GB" : "tr-TR");
            if (En) table = DilEn.Table();
        }

        public static bool En { get; }
        public static string Code => En ? "en" : "tr";
        /// <summary>Gun ve ay adlari, buyuk harf kurallari, ondalik virgul.</summary>
        public static CultureInfo Culture => culture ?? CultureInfo.CurrentCulture;

        public static string T(string tr) => tr != null && table != null && table.TryGetValue(tr, out var en) ? en : tr;
        /// <summary>Ayni Turkce sozcugun Ingilizcesi yerine gore degisiyorsa (Kapat: Close / Shut down).</summary>
        public static string T(string tr, string en) => En ? en : tr;
        public static string F(string tr, params object[] v) => string.Format(Culture, T(tr), v);
        /// <summary>Yayin notlari iki dilde, araya &lt;!-- en --&gt; konur: once Turkce, sonra Ingilizce.</summary>
        public static string Part(string notes)
        {
            int i = (notes ?? "").IndexOf("<!-- en -->", StringComparison.Ordinal);
            return i < 0 ? notes ?? "" : En ? notes.Substring(i + 11).Trim() : notes.Substring(0, i).Trim();
        }
        /// <summary>Turkcede %45, Ingilizcede 45%.</summary>
        public static string Pct(object n) => En ? n + "%" : "%" + n;
    }
}
