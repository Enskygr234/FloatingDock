using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Media;

namespace FloatingDock
{
    /// <summary>Kullanicinin yaptigi tema: iki renk tonu, canlilik, sus ve suzulen sey. Yazi hep okunsun diye acik / koyu tonlari buradan hesaplanir.</summary>
    class OwnTheme
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = Dil.T("Temam");
        /// <summary>Renk tonu 0-359, canlilik 0-100.</summary>
        public int H1 { get; set; } = 330;
        public int H2 { get; set; } = 265;
        public int Sat { get; set; } = 70;
        public string Orn { get; set; } = "heart";
        public string Drift { get; set; } = "berry";
    }

    static class OwnThemes
    {
        public const int Max = 30, NameMax = 20;
        public static readonly (string key, string name)[] Ornaments =
        {
            ("none", Dil.T("Yok")), ("heart", Dil.T("Kalp")), ("bow", Dil.T("Kurdele")), ("paw", Dil.T("Pati")), ("sakura", Dil.T("Kiraz çiçeği")), ("cloud", Dil.T("Bulut")), ("candy", Dil.T("Şeker")), ("berry", Dil.T("Çilek")),
            ("meadow", Dil.T("Papatya")), ("night", Dil.T("Ay ve yıldız")), ("ocean", Dil.T("Balık")), ("autumn", Dil.T("Yaprak")), ("snow", Dil.T("Kar tanesi")),
            ("note", Dil.T("Nota", "Music note")), ("crown", Dil.T("Taç", "Crown")), ("gem", Dil.T("Elmas", "Diamond")), ("bolt", Dil.T("Şimşek", "Lightning")), ("clover", Dil.T("Yonca", "Clover")), ("planet", Dil.T("Gezegen", "Planet")),
            ("mushroom", Dil.T("Mantar", "Mushroom")), ("pad", Dil.T("Oyun kolu", "Gamepad")), ("flame", Dil.T("Alev", "Flame")), ("pine", Dil.T("Çam", "Pine")), // kodlar siraya bagli: yenisi sona
        };
        public static readonly (string key, string name)[] Drifts =
        {
            ("none", Dil.T("Yok")), ("berry", Dil.T("Kalp")), ("sakura", Dil.T("Çiçek yaprağı")), ("cloud", Dil.T("Bulut")), ("candy", Dil.T("Şekerleme")), ("meadow", Dil.T("Papatya yaprağı")), ("night", Dil.T("Yıldız")), ("ocean", Dil.T("Baloncuk")), ("autumn", Dil.T("Sonbahar yaprağı")), ("snow", Dil.T("Kar")),
            ("note", Dil.T("Nota", "Music note")), ("ember", Dil.T("Kıvılcım", "Spark")), ("clover", Dil.T("Yonca", "Clover")),
        };

        /// <summary>Tasarlanan ama kaydedilmemis tema ("own:taslak").</summary>
        public static OwnTheme Draft;
        /// <summary>Ornek cizilirken acik / koyu zorlanir; bos: uygulamanin temasi.</summary>
        public static bool? SampleDark;
        static bool Dark => SampleDark ?? Theme.Dark;

        public static bool Is(string k) => k != null && k.StartsWith("own:", StringComparison.Ordinal);
        public static OwnTheme Find(string k) => !Is(k) ? null : k == "own:taslak" ? Draft : Shop.Find(k[4..])?.Theme ?? Settings.Current.OwnThemes.FirstOrDefault(t => t.Id == k[4..]);

        // ---------------- renk ----------------
        public static uint Hsl(double h, double s, double l)
        {
            h = ((h % 360) + 360) % 360; double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
            var (r, g, b) = h < 60 ? (c, x, 0.0) : h < 120 ? (x, c, 0.0) : h < 180 ? (0.0, c, x) : h < 240 ? (0.0, x, c) : h < 300 ? (x, 0.0, c) : (c, 0.0, x);
            uint B(double v) => (uint)Math.Clamp(Math.Round((v + m) * 255), 0, 255);
            return B(r) << 16 | B(g) << 8 | B(b);
        }
        /// <summary>Dock'un ust ve alt tonu, kenar rengi.</summary>
        public static (uint top, uint bottom, uint line) Tones(OwnTheme t, bool dark)
        {
            double s = Math.Clamp(t.Sat, 0, 100) / 100.0;
            return dark ? (Hsl(t.H1, s * .55, .22), Hsl(t.H2, s * .6, .145), Hsl(t.H1, s * .9, .78)) : (Hsl(t.H1, s, .945), Hsl(t.H2, s, .865), Hsl(t.H2, s * .8, .7));
        }
        public static (uint ink, uint dim, uint hot, uint wave) Inks(OwnTheme t) => Dark
            ? (0xFFFFFFu, Hsl(t.H1, .35, .83), 0xFFB08Au, Hsl(t.H1, .9, .78)) : (Hsl(t.H2, .45, .17), Hsl(t.H2, .3, .34), 0xB0282Cu, Hsl(t.H1, .7, .42));
        public static (uint a, uint b, uint line) Capsule(OwnTheme t)
        {
            var (a, b, l) = Tones(t, Dark); return (a, b, Dark ? l : 0xFFFFFFu);
        }

        public static string HueName(double h) => ((((int)Math.Round(h) % 360) + 360) % 360) switch
        {
            < 14 => Dil.T("Kırmızı"), < 38 => Dil.T("Turuncu"), < 66 => Dil.T("Sarı"), < 95 => Dil.T("Fıstık yeşili"), < 155 => Dil.T("Yeşil"), < 185 => Dil.T("Nane"), < 210 => Dil.T("Turkuaz"), < 245 => Dil.T("Mavi"), < 275 => Dil.T("Mor"), < 305 => Dil.T("Eflatun"), < 345 => Dil.T("Pembe"), _ => Dil.T("Kırmızı")
        };
        /// <summary>Arayuzun geri kalani icin en yakin hazir palet ve vurgu.</summary>
        public static (string palette, string accent) Nearest(OwnTheme t)
        {
            int h = ((t.H1 % 360) + 360) % 360;
            if (t.Sat < 18) return ("graphite", "ice");
            return h < 12 || h >= 300 ? ("blossom", "rose") : h < 66 ? ("sand", "coral") : h < 160 ? ("meadow", "green") : h < 195 ? ("mint", "teal") : h < 245 ? ("sky", "ice") : ("lavender", "violet");
        }

        // ---------------- kaydet / paylas ----------------
        static string CleanName(string n)
        {
            n = new string((n ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); if (n.Length > NameMax) n = n[..NameMax].Trim();
            return n.Length == 0 ? Dil.T("Temam") : n;
        }
        static OwnTheme Clean(OwnTheme t) => new OwnTheme
        {
            Id = t.Id, Name = CleanName(t.Name), H1 = Math.Clamp(t.H1, 0, 359), H2 = Math.Clamp(t.H2, 0, 359), Sat = Math.Clamp(t.Sat, 0, 100),
            Orn = Ornaments.Any(o => o.key == t.Orn) ? t.Orn : "none", Drift = Drifts.Any(o => o.key == t.Drift) ? t.Drift : "none"
        };
        public static OwnTheme Copy(OwnTheme t) => Clean(t);

        /// <summary>Kaydeder ve anahtarini verir. Duzenlenen temaya yeni kimlik verilir ki acik pencereler yeniden cizsin. Yer yoksa null.</summary>
        public static string Save(OwnTheme t)
        {
            var l = Settings.Current.OwnThemes; var n = Clean(t); int at = l.FindIndex(x => x.Id == t.Id && t.Id.Length > 0);
            if (at < 0 && l.Count >= Max) return null;
            string old = n.Id; n.Id = Guid.NewGuid().ToString("N")[..10];
            if (at >= 0) l[at] = n; else l.Insert(0, n);
            if (old.Length > 0) { if (Settings.Current.DockLook == "own:" + old) Settings.Current.DockLook = "own:" + n.Id; if (Settings.Current.TopStyle == "own:" + old) Settings.Current.TopStyle = "own:" + n.Id; }
            t.Id = n.Id; return "own:" + n.Id;
        }

        const string Mark = "WINTER-";
        /// <summary>Arkadasa atilacak kisa kod. Yalniz renkler, suslerin sirasi ve ad vardir.</summary>
        public static string Code(OwnTheme t)
        {
            t = Clean(t); var b = new List<byte> { 1, (byte)(t.H1 >> 8), (byte)t.H1, (byte)(t.H2 >> 8), (byte)t.H2, (byte)t.Sat, (byte)Array.FindIndex(Ornaments, o => o.key == t.Orn), (byte)Array.FindIndex(Drifts, o => o.key == t.Drift) };
            b.AddRange(Encoding.UTF8.GetBytes(t.Name)); byte sum = 0; foreach (var x in b) sum = (byte)(sum * 31 + x); b.Add(sum);
            return Mark + Convert.ToBase64String(b.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
        public static OwnTheme Parse(string code)
        {
            try
            {
                code = (code ?? "").Trim(); int i = code.IndexOf(Mark, StringComparison.Ordinal); if (i < 0) return null;
                code = new string(code[(i + Mark.Length)..].TakeWhile(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray()); if (code.Length > 160) return null;
                code = code.Replace('-', '+').Replace('_', '/'); var b = Convert.FromBase64String(code + new string('=', (4 - code.Length % 4) % 4));
                if (b.Length < 10 || b[0] != 1 || b[6] >= Ornaments.Length || b[7] >= Drifts.Length) return null;
                byte sum = 0; for (int k = 0; k < b.Length - 1; k++) sum = (byte)(sum * 31 + b[k]); if (sum != b[^1]) return null;
                return Clean(new OwnTheme { H1 = b[1] << 8 | b[2], H2 = b[3] << 8 | b[4], Sat = b[5], Orn = Ornaments[b[6]].key, Drift = Drifts[b[7]].key, Name = Encoding.UTF8.GetString(b, 8, b.Length - 9) });
            }
            catch (FormatException) { return null; }
        }
    }
}
