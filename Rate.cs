using System;
using System.Globalization;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// Store surumunde bir hafta kullanan kisiye BIR kez "Store'da puan ver" der. Ne puan verecegini sormaz, yonlendirmez,
    /// karsiliginda bir sey vermez (Store kurali). Oyunda, kilitliyken, odakta, kayitta ve rahatsiz etmede beklemeye devam eder.
    /// </summary>
    static class Rate
    {
        public const string ProductId = "9PJHFNNX1BGC";
        static bool Test => Environment.GetEnvironmentVariable("FD_RATE_TEST") == "1";

        public static void Open() => WindowsStart.OpenSettings("ms-windows-store://review/?ProductId=" + ProductId);

        public static void Start()
        {
            var s = Settings.Current;
            if (!Test && (!Store.Packaged || Program.Demo || s.RateAsked)) return;
            if (!DateTime.TryParseExact(s.FirstSeen, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var since))
            {
                since = DateTime.Today; s.FirstSeen = since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); s.SaveQuiet();
            }
            // acilistan hemen sonra degil: bilgisayar otursun, kisi isine baslasin
            var t = new DispatcherTimer { Interval = Test ? TimeSpan.FromSeconds(4) : TimeSpan.FromMinutes(12) };
            t.Tick += (o, e) =>
            {
                if (!Test && (DateTime.Today - since).TotalDays < 7) return;
                if (GameMode.Active || SecurityLock.Active || Pomodoro.On || Recorder.Busy || Settings.Current.DoNotDisturb || Settings.Current.CalmMode) return;
                t.Stop(); Settings.Current.RateAsked = true; Settings.Current.SaveQuiet();
                Hub.Toast(Dil.T("Winterdeck'i nasıl buldun?"), Dil.T("Microsoft Store'da puanını ve yorumunu yazmak için tıkla. Bir daha sormam"), Open, "\uE734");
            };
            t.Start();
        }
    }
}
