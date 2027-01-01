using System;

namespace FloatingDock
{
    /// <summary>Adada gosterilen zamanlayici / kronometre. Takvim panelinden baslatilir; durum yalniz bellekte.</summary>
    static class IslandTimer
    {
        public enum Kind { None, Countdown, Stopwatch }

        public static Kind Mode { get; private set; } = Kind.None;
        public static bool Paused { get; private set; }
        /// <summary>Geri sayimin toplam suresi (etiket icin: "5 dk zamanlayıcı").</summary>
        public static TimeSpan Total { get; private set; }

        static bool finishing;
        static DateTime startedAt;     // son "devam" ani
        static TimeSpan banked;        // duraklatmadan onceki birikmis sure

        public static event Action Changed;
        /// <summary>Geri sayim bitti (UI is parcaciginda, Tick'ten cagrilir).</summary>
        public static event Action Finished;

        public static bool Active => Mode != Kind.None;

        /// <summary>Kronometrede gecen, geri sayimda kalan sure.</summary>
        public static TimeSpan Value
        {
            get
            {
                var elapsed = banked + (Paused || Mode == Kind.None ? TimeSpan.Zero : DateTime.Now - startedAt);
                if (Mode == Kind.Countdown) { var left = Total - elapsed; return left < TimeSpan.Zero ? TimeSpan.Zero : left; }
                return elapsed;
            }
        }

        /// <summary>Geri sayimda ilerleme 0..1 (dolan kisim).</summary>
        public static double Progress => Mode == Kind.Countdown && Total.TotalSeconds > 0 ? 1 - Value.TotalSeconds / Total.TotalSeconds : 0;

        public static void StartCountdown(TimeSpan t)
        {
            Mode = Kind.Countdown; Total = t; banked = TimeSpan.Zero; startedAt = DateTime.Now; Paused = false;
            Changed?.Invoke();
        }

        public static void StartStopwatch()
        {
            Mode = Kind.Stopwatch; Total = TimeSpan.Zero; banked = TimeSpan.Zero; startedAt = DateTime.Now; Paused = false;
            Changed?.Invoke();
        }

        public static void TogglePause()
        {
            if (!Active) return;
            if (Paused) { startedAt = DateTime.Now; Paused = false; }
            else { banked += DateTime.Now - startedAt; Paused = true; }
            Changed?.Invoke();
        }

        public static void AddMinute()
        {
            if (Mode != Kind.Countdown) return;
            Total += TimeSpan.FromMinutes(1);
            Changed?.Invoke();
        }

        public static void Stop()
        {
            if (!Active) return;
            Pomodoro.LastLabel = Label; if (!finishing) Pomodoro.Reset();
            Mode = Kind.None; Paused = false; banked = TimeSpan.Zero;
            Changed?.Invoke();
        }

        /// <summary>Ada her tikte cagirir: geri sayim bittiyse kapatip haber verir.</summary>
        public static void Tick()
        {
            if (Mode == Kind.Countdown && !Paused && Value <= TimeSpan.Zero)
            {
                finishing = true; try { Stop(); } finally { finishing = false; }
                Finished?.Invoke();
            }
        }

        public static string Format(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");

        public static string Label => Pomodoro.On ? Pomodoro.Label : Mode == Kind.Stopwatch ? Dil.T("Kronometre")
            : Total.TotalMinutes >= 1 && Total.Seconds == 0 ? Dil.F("{0} dk zamanlayıcı", (int)Total.TotalMinutes) : Dil.T("Zamanlayıcı");
    }

    /// <summary>Pomodoro: odak ve mola turlari. Sureyi IslandTimer sayar; dort turdan sonra uzun mola ile biter.</summary>
    static class Pomodoro
    {
        public const int Rounds = 4;
        public static bool On { get; private set; }
        public static bool Resting { get; private set; }
        public static int Round { get; private set; }
        /// <summary>Biten sayacin adi (bildirim icin; Stop'tan once alinir).</summary>
        public static string LastLabel = "";
        public static bool Quiet => On && !Resting && Settings.Current.PomoQuiet;
        public static string Label => !Resting ? Dil.F("Odak {0}/{1}", Round, Rounds) : Round >= Rounds ? Dil.T("Uzun mola") : Dil.T("Mola");
        static string Day => DateTime.Now.ToString("yyyy-MM-dd");
        public static int Today => Settings.Current.PomoDay == Day ? Settings.Current.PomoCount : 0;

        // CI: dakikalar saniye olsun
        static TimeSpan Span(int m) => Environment.GetEnvironmentVariable("FD_POMO_TEST") == "1" ? TimeSpan.FromSeconds(m) : TimeSpan.FromMinutes(m);

        public static void Start() { On = true; Resting = false; Round = 1; IslandTimer.StartCountdown(Span(Settings.Current.PomoWork)); }
        public static void Reset() { On = Resting = false; Round = 0; }

        /// <summary>Sure doldu: siradaki bolume gec, gosterilecek yaziyi ver.</summary>
        public static (string title, string body) Next()
        {
            var s = Settings.Current;
            if (!Resting)
            {
                s.PomoCount = Today + 1; s.PomoDay = Day; s.SaveQuiet();
                Resting = true; bool longer = Round >= Rounds; int m = longer ? s.PomoBreak * 3 : s.PomoBreak;
                IslandTimer.StartCountdown(Span(m));
                return (Dil.F("Eline sağlık, {0}. tur bitti", Round), Dil.F("{0} dk. Kalk, su iç, uzağa bak", (longer ? Dil.T("Uzun mola: ") : Dil.T("Mola: ")) + m));
            }
            if (Round >= Rounds) { Reset(); return (Dil.T("Pomodoro tamam"), Dil.F("Dört tur bitti. Bugün toplam {0} tur yaptın", Today)); }
            Resting = false; Round++;
            IslandTimer.StartCountdown(Span(s.PomoWork));
            return (Dil.T("Mola bitti"), Dil.F("{0}. tur başladı: {1} dk odak", Round, s.PomoWork));
        }
    }
}
