using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FloatingDock
{
    /// <summary>
    /// Dock'un ustunde gezen surat: yurur, oturur, muzikte ziplar, tutulup tasinir. Dock gizlenince, tam ekranda, oyunda ve guvenlik kilidinde
    /// ortadan kaybolur. Dururken saniyede dort kez bakar; yalniz hareket ederken 30 kare cizer.
    /// </summary>
    sealed class Pet : Window
    {
        static Pet me, two; // two: Pro'daki ikinci arkadas
        readonly bool second;
        /// <summary>Ayara gore ac / kapat.</summary>
        public static void Sync()
        {
            try
            {
                if (Settings.Current.Pet && me == null && DockManager.Main?.IsLoaded == true) { me = new Pet(); me.Show(); }
                else if (!Settings.Current.Pet && me != null) { var p = me; me = null; p.Close(); }
                bool pair = me != null && Pro.CatOn && Settings.Current.Pet2 != "";
                if (pair && two == null) { two = new Pet(true); two.Show(); }
                else if (!pair && two != null) { var p = two; two = null; p.Close(); }
            }
            catch (Exception ex) { Program.Log(ex); }
        }
        /// <summary>Dock kayiyor: birlikte insin / ciksin.</summary>
        public static void DockMoved() { me?.Fast(600); two?.Fast(600); }

        const double W = 104, H = 98, Pad = 6; // pencere (olceksiz) ve ayaklarin altindaki pay
        static readonly Random rnd = new Random();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly Grid body = new Grid { Width = 62, Height = 28 };
        readonly Ellipse footL = Foot(), footR = Foot();
        readonly TranslateTransform bob = new TranslateTransform(), stepL = new TranslateTransform(), stepR = new TranslateTransform();
        readonly ScaleTransform squash = new ScaleTransform(1, 1);
        readonly RotateTransform tilt = new RotateTransform();
        readonly Canvas stage = new Canvas { Width = W, Height = H };
        IntPtr hwnd; Eyes eyes; string look = ""; double size = 1;

        // fiziksel piksel: x orta, y ayak
        double spanLo, spanHi, x = double.NaN, y, vx, vy, target, phase, k = 1;
        bool walking, air, held, moved, placed, rested = true, wasSit = Settings.Current.PetSit; Native.POINT grab; double grabX, grabY, holdVx;
        DateTime last = DateTime.Now, fastUntil, wowAt, thinkAt = DateTime.Now.AddSeconds(4), danceUntil, danceAt = DateTime.Now.AddSeconds(6);

        static bool Sit => Settings.Current.PetSit;

        // ---------------- masaustu gezisi ve kacislar ----------------
        readonly RotateTransform flip = new RotateTransform { CenterY = -14 }; // govdenin ortasindan doner
        bool roam, hopping, spin, running; double hopT, hopDur, hopH, hx, hy, hx2, hy2, targetY, dive = -1, diveTo, sink; int spinDir = 1, steps, scared; Action hopEnd;
        DateTime roamAt = DateTime.Now.AddSeconds(90), restUntil, seeAt, fleeAt, tiredUntil, trickAt;
        /// <summary>CI: kacis turunu sabitler ("takla", "dal", "masaustu").</summary>
        static readonly string force = Environment.GetEnvironmentVariable("FD_PET_TEST");

        void Hop(double tx, double ty, double h, bool turn, Action end = null)
        {
            hopping = true; walking = running = air = false; hopT = 0; hx = x; hy = y; hx2 = tx; hy2 = ty; hopH = h; spin = turn; spinDir = tx < x ? -1 : 1; hopEnd = end;
            hopDur = Math.Clamp(0.45 + Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y)) / (1300 * k), 0.5, 1.1); Rate(true);
        }

        void HopStep(double dt)
        {
            hopT = Math.Min(1, hopT + dt / hopDur);
            x = hx + (hx2 - hx) * hopT; y = hy + (hy2 - hy) * hopT - 4 * hopH * hopT * (1 - hopT);
            if (hopT < 1) return;
            hopping = false; squash.ScaleY = 0.8; squash.ScaleX = 1.12; restUntil = thinkAt = DateTime.Now.AddSeconds(1.2);
            var e = hopEnd; hopEnd = null; e?.Invoke();
        }

        /// <summary>Dock'un arkasina dalar, obur ucta cikar.</summary>
        void DiveStep(double dt)
        {
            dive += dt;
            double deep = cat != null ? 94 : 70;
            if (dive < 0.3) sink = deep * dive / 0.3;
            else if (dive < 0.55) { sink = deep; x = diveTo; }
            else if (dive < 0.85) { x = diveTo; sink = deep * (0.85 - dive) / 0.3; }
            else { sink = 0; dive = -1; squash.ScaleY = 1.2; squash.ScaleX = 0.9; thinkAt = DateTime.Now.AddSeconds(3); }
        }

        /// <summary>Oranin altinda bos masaustu mu var? (Acik pencerenin ustunde dolasip isini bolmesin.)</summary>
        bool Free(double px, double py, bool ours) => Bare(px, py + 10 * k, ours) && Bare(px - 34 * k, py - 38 * k, ours) && Bare(px + 34 * k, py - 38 * k, ours); // ayak ve basinin iki yani
        bool Bare(double px, double py, bool ours)
        {
            var h = WindowFromPoint(new Native.POINT { x = (int)px, y = (int)py }); if (h == IntPtr.Zero) return true;
            h = GetAncestor(h, 2); var n = new System.Text.StringBuilder(64); GetClassName(h, n, 64);
            if (n.ToString() is "Progman" or "WorkerW") return true;
            if (!ours) return false;
            Native.GetWindowThreadProcessId(h, out uint pid); return pid == (uint)Environment.ProcessId; // yolu masaustu bilesenimizden gecebilir
        }

        (double l, double t, double r, double b) Area(DockWindow d, double bt)
        {
            var s = d.Screen.Bounds; double sc = k / size;
            return (s.left + 70 * k, s.top + 90 * sc + 70 * k, s.right - 70 * k, bt - 40 * k); // ustte kapsule, altta dock'a karisma
        }

        /// <summary>Fareden uzak, ustu acik bir yer.</summary>
        bool Spot(DockWindow d, double bt, Native.POINT c, out double sx, out double sy)
        {
            var a = Area(d, bt); sx = sy = 0;
            if (a.r - a.l < 100 || a.b - a.t < 60) return false;
            for (int i = 0; i < 14; i++)
            {
                sx = a.l + rnd.NextDouble() * (a.r - a.l); sy = a.t + rnd.NextDouble() * (a.b - a.t);
                if (Math.Abs(sx - c.x) + Math.Abs(sy - c.y) > 260 * k && Free(sx, sy, false)) return true;
            }
            return false;
        }

        static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;
        bool StartRoam(DockWindow d, double bt, Native.POINT c)
        {
            if (!Settings.Current.PetRoam || Sit || !Spot(d, bt, c, out var sx, out var sy)) return false;
            roam = true; steps = force == "imlec" ? 9 : force != null ? 2 : 4 + rnd.Next(4); scared = 0; grabAt = force == "imlec" ? default : force != null ? DateTime.MaxValue : Later(grabAt, DateTime.Now.AddSeconds(5)); Hop(sx, sy, 70 * k, true); return true;
        }

        // ---- imleci kapma: yalniz bos masaustunde, fare bosta dururken; kullanici oynatinca ya da tiklayinca aninda birakir
        bool hunt, carry; Native.POINT prey; DateTime grabAt, carryUntil;
        static bool Buttons => ((GetAsyncKeyState(1) | GetAsyncKeyState(2) | GetAsyncKeyState(4)) & 0x8000) != 0;
        double Head => 36 * k;

        bool StartHunt(DockWindow d, double bt, Native.POINT c)
        {
            if (second || !Settings.Current.PetGrab || DateTime.Now < grabAt || Buttons || Eyes.IdleSeconds() < 2) return false;
            var a = Area(d, bt); double tx = c.x, ty = c.y + Head;
            if (tx < a.l || tx > a.r || ty < a.t || ty > a.b || !Free(tx, ty, false)) return false;
            grabAt = DateTime.Now.AddSeconds(90 + rnd.Next(120)); prey = c; target = tx; targetY = ty; hunt = walking = true; running = false; return true;
        }

        /// <summary>true: bu karede imlecle ugrasiyor.</summary>
        bool HuntStep(DockWindow d, double bt, Native.POINT c, double dt)
        {
            if (!hunt && !carry) return false;
            var now = DateTime.Now;
            bool mine = Math.Abs(c.x - prey.x) <= 3 && Math.Abs(c.y - prey.y) <= 3 && !Buttons;
            if (!mine || carry && now > carryUntil)
            {
                // elinden alindi ya da suresi doldu: birak, takla atip uzaklas
                if (!mine && carry) eyes.Surprise();
                hunt = carry = walking = false; tiredUntil = default; fleeAt = now.AddSeconds(1.5);
                if (Spot(d, bt, c, out var fx, out var fy)) Hop(fx, fy, 60 * k, true); else Home(bt);
                return true;
            }
            double v = (carry ? 150 : 190) * k * dt, gx = target - x, gy = targetY - y, g = Math.Sqrt(gx * gx + gy * gy); phase += dt * 15;
            if (g > v) { x += gx / g * v; y += gy / g * v; }
            else if (hunt)
            {
                x = target; y = targetY;
                if (!Spot(d, bt, c, out var sx, out var sy)) { hunt = walking = false; return true; }
                hunt = false; carry = true; target = sx; targetY = sy; carryUntil = now.AddSeconds(2.2); squash.ScaleY = 0.8; squash.ScaleX = 1.12;
            }
            else carryUntil = now;
            if (carry && Free(x, y, true)) { SetCursorPos((int)x, (int)(y - Head)); Native.GetCursorPos(out prey); }
            else if (carry) carryUntil = now; // pencereye dayandi: orada birak
            return true;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);

        void Home(double bt)
        {
            hunt = carry = false;
            double to = Math.Clamp(x, spanLo, spanHi); roamAt = DateTime.Now.AddSeconds(120 + rnd.Next(150));
            Hop(to, bt, 60 * k, false, () => { roam = false; scared = 0; });
        }

        void RoamStep(DockWindow d, double bt, Native.POINT c, double dt, bool still, bool asleep)
        {
            var now = DateTime.Now;
            if (still) { roam = walking = running = hunt = carry = false; x = Math.Clamp(x, spanLo, spanHi); y = bt; return; }
            if (now > seeAt) { seeAt = now.AddMilliseconds(400); if (!Settings.Current.PetRoam || Sit || !Free(x, y, true)) { Home(bt); return; } if (steps > 0 && !running && !hunt && !carry && !asleep && now > restUntil) StartHunt(d, bt, c); }
            if (HuntStep(d, bt, c, dt)) return;
            double dx = x - c.x, dy = y - 20 * k - c.y, far = Math.Sqrt(dx * dx + dy * dy);
            if (far < 125 * k && Eyes.IdleSeconds() < 2 && now > fleeAt && now > tiredUntil && !asleep)
            {
                fleeAt = now.AddSeconds(0.8);
                if (++scared > 3) { scared = 0; walking = running = false; tiredUntil = now.AddSeconds(8); restUntil = now.AddSeconds(4); eyes.Surprise(); return; } // yoruldu: simdi yakalanabilir
                var a = Area(d, bt); double u = Math.Max(1, far), tx = Math.Clamp(x + dx / u * 280 * k, a.l, a.r), ty = Math.Clamp(y + dy / u * 200 * k, a.t, a.b);
                if (Math.Abs(tx - c.x) + Math.Abs(ty - c.y) < 170 * k || !Free(tx, ty, false)) { if (!Spot(d, bt, c, out tx, out ty)) { Home(bt); return; } } // koseye sikisti
                if (rnd.Next(2) == 0) Hop(tx, ty, 60 * k, true); else { target = tx; targetY = ty; walking = running = true; }
                return;
            }
            if (walking)
            {
                double v = (running ? 340 : 55) * k * dt, gx = target - x, gy = targetY - y, g = Math.Sqrt(gx * gx + gy * gy);
                phase += dt * (running ? 24 : 9);
                if (g > v) { x += gx / g * v; y += gy / g * v; return; }
                x = target; y = targetY; walking = running = false; steps--; restUntil = now.AddSeconds(1.5 + rnd.NextDouble() * 4);
                if (rnd.Next(3) == 0) Hop(x, y, 34 * k, rnd.Next(2) == 0); // kendi kendine eglenir
            }
            else if (now > restUntil && now > danceUntil)
            {
                if (steps <= 0 || asleep || !Spot(d, bt, c, out var sx, out var sy)) Home(bt);
                else { target = sx; targetY = sy; walking = true; }
            }
        }

        /// <summary>Fare dock'a gelince: kosmak (false), takla, dalip obur ucta cikmak ya da masaustune atlamak.</summary>
        bool Trick(DockWindow d, double bt, Native.POINT c, double end)
        {
            trickAt = DateTime.Now.AddSeconds(3);
            switch (force ?? new[] { "kos", "takla", "dal", "masaustu" }[rnd.Next(4)])
            {
                case "takla": Hop(end, bt, 80 * k, true); return true;
                case "dal": dive = 0; diveTo = end; walking = false; return true;
                case "masaustu": case "imlec": return StartRoam(d, bt, c);
            }
            return false;
        }

        /// <summary>Gezi ya da kacis yarida kaldi (tutuldu, gizlendi).</summary>
        void Stop() { hunt = carry = roam = hopping = running = spin = false; hopEnd = null; dive = -1; sink = 0; }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Native.POINT p);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);

        static Ellipse Foot() => new Ellipse { Width = 11, Height = 7 };

        Pet(bool ikinci = false)
        {
            second = ikinci; Title = second ? "FloatingDock Surat 2" : "FloatingDock Surat"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -4000;
            footL.RenderTransform = stepL; footR.RenderTransform = stepR;
            Put(footL, W / 2 - 18, H - Pad - 7); Put(footR, W / 2 + 7, H - Pad - 7);
            body.RenderTransformOrigin = new Point(0.5, 1);
            body.RenderTransform = new TransformGroup { Children = { squash, flip, tilt, bob } };
            Put(body, W / 2 - 31, H - Pad - 5 - 28);
            Content = stage;
            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.SetWindowLongPtr(hwnd, -20, (IntPtr)((long)Native.GetWindowLongPtr(hwnd, -20) | 0x08000080)); // NOACTIVATE | TOOLWINDOW
                HwndSource.FromHwnd(hwnd).AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) => { if (msg == 0x0021) { handled = true; return (IntPtr)3; } return IntPtr.Zero; });
            };
            MouseLeftButtonDown += Grab; MouseMove += Drag; MouseLeftButtonUp += (s, e) => Drop(); LostMouseCapture += (s, e) => Drop();
            var sitItem = new MenuItem(); sitItem.Click += (s, e) => { Settings.Current.PetSit = !Sit; walking = false; thinkAt = DateTime.Now.AddSeconds(1); Settings.Current.Save(); };
            var hide = new MenuItem { Header = "Yukarıda kalsın" }; hide.Click += (s, e) => { Settings.Current.Pet = false; Settings.Current.Save(); };
            var food = new MenuItem { Header = "Mama ver" }; food.Click += (s, e) => { walking = false; Act(CatView.Eat, 6); };
            ContextMenu = new ContextMenu { Items = { food, sitItem, hide } };
            ContextMenu.Opened += (s, e) => food.Visibility = cat != null ? Visibility.Visible : Visibility.Collapsed;
            ContextMenu.Opened += (s, e) => { sitItem.Header = Sit ? "Gezsin" : "Otursun"; };
            timer.Tick += (s, e) => { try { Tick(); } catch (Exception ex) { Program.Log(ex); Reset(); } };
            Closed += (s, e) => timer.Stop();
            Dress(); Rate(false); timer.Start();
        }

        int faults;
        /// <summary>Beklenmedik hata: donup kalmasin. Gizlen, bastan basla; ust uste olursa kapan (ayar acik kalir, sonraki acilista yine gelir).</summary>
        void Reset()
        {
            Stop(); walking = air = held = false; vx = vy = 0; x = double.NaN; look = "";
            try { Visibility = Visibility.Hidden; } catch { }
            Rate(false); if (++faults >= 5) { timer.Stop(); Close(); }
        }

        void Put(UIElement e, double l, double t) { Canvas.SetLeft(e, l); Canvas.SetTop(e, t); if (!stage.Children.Contains(e)) stage.Children.Add(e); }
        void Rate(bool fast) { var t = TimeSpan.FromMilliseconds(fast ? 33 : Perf.Away ? 1000 : cat != null && Theme.Motion && !Perf.Saver ? 125 : 250); if (timer.Interval != t) timer.Interval = t; }
        void Fast(int ms) { fastUntil = DateTime.Now.AddMilliseconds(ms); Rate(true); }

        /// <summary>Kapsulle ayni kilik: stil, goz, renk, hava.</summary>
        void Dress()
        {
            var key = Eyes.Style + Eyes.ThemeKey + Settings.Current.EyeColor + Life.Outfit + Settings.Current.PetSize + (Pro.CatOn ? Kind + Worn : "");
            if (key == look) return;
            look = key; size = Math.Clamp(Settings.Current.PetSize, 0.8, 2);
            stage.LayoutTransform = new ScaleTransform(size, size); Width = W * size; Height = H * size;
            var l = Eyes.Look();
            body.Children.Clear();
            body.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = l.back, BorderBrush = l.line, BorderThickness = new Thickness(l.width), Effect = l.fx });
            body.Children.Add(eyes = new Eyes("face"));
            var foot = new SolidColorBrush(Eyes.Pick); foot.Freeze();
            var edge = new SolidColorBrush(Color.FromArgb(150, 0x10, 0x13, 0x17)); edge.Freeze();
            foreach (var f in new[] { footL, footR }) { f.Fill = foot; f.Stroke = edge; f.StrokeThickness = 0.8; }
            // Pro: suratin yerine tuylu kedi (surat arkada durur: goz, saskinlik ve durtme mantigi ortak)
            cat = null;
            if (Pro.CatOn && new CatView() is var c && c.Load(Kind, Worn))
            {
                cat = c;
                fur.Children.Clear(); fur.Children.Add(c); fur.Width = 83; fur.Height = 90; fur.RenderTransformOrigin = new Point(0.5, 1);
                fur.RenderTransform = new TransformGroup { Children = { squash, flip, tilt, bob } };
                Put(fur, W / 2 - 41.5, H - Pad - 89);
            }
            else { fur.Children.Clear(); stage.Children.Remove(fur); }
            flip.CenterY = cat != null ? -34 : -14;
            body.Visibility = footL.Visibility = footR.Visibility = cat != null ? Visibility.Collapsed : Visibility.Visible;
        }

        // ---------------- Pro: kedi ----------------
        string Kind => second ? Settings.Current.Pet2 : Settings.Current.CatColor;
        string Worn => second ? "" : Settings.Current.PetWear;
        void Act(int a, double sec) { act = a; actAt = DateTime.Now; actUntil = actAt.AddSeconds(sec); thinkAt = Later(thinkAt, actUntil); }
        /// <summary>Iki arkadas ust uste binmesin.</summary>
        double Beside(double t)
        {
            var o = second ? me : two; if (o == null || o.roam || double.IsNaN(o.x)) return t;
            double at = o.walking ? o.target : o.x, gap = 88 * k; if (Math.Abs(t - at) >= gap) return t;
            double a = at + (t < at ? -gap : gap); if (a < spanLo || a > spanHi) a = at + (t < at ? gap : -gap);
            return Math.Clamp(a, spanLo, spanHi);
        }
        CatView cat; readonly Grid fur = new Grid(); double catX; bool catRight; int act; DateTime actAt, actUntil, blinkAt;

        /// <summary>Suratin durumundan kedinin karesini secer.</summary>
        void CatPose(DateTime now, bool asleep, bool dance, bool still, Native.POINT m)
        {
            double t = still ? 0 : now.TimeOfDay.TotalSeconds, gone = x - catX; catX = x;
            if (Math.Abs(gone) > 0.4 && Math.Abs(gone) < 200 * k) catRight = gone > 0;
            int Beat(double fps) => (int)(t * fps) % 8;
            bool busy = held || air || hopping || walking || dive >= 0 || dance;
            if (busy) { act = 0; actUntil = now.AddSeconds(4 + rnd.Next(6)); }
            if (held) { cat.Show(CatView.Hang, Beat(7)); return; }
            if (hopping || air) { tilt.Angle = 0; bob.Y = 0; cat.Show(CatView.Leap, 0, catRight); return; }
            if (walking) { tilt.Angle = 0; bob.Y = 0; cat.Show(CatView.Walk, (int)(phase / (2 * Math.PI) * 8) % 8, catRight); return; }
            if (!dance) bob.Y = 0;
            if (asleep) { cat.Show(Settings.Current.PetBed ? CatView.Bed : CatView.Nap, Beat(3), catRight); return; }
            if (!busy && now > actUntil && !still)
            {
                int a = act != 0 ? 0 : force switch { "mama" => CatView.Eat, "yumak" => CatView.Play, "yatak" => CatView.Nap, _ => new[] { 0, CatView.Lick, CatView.Lick, CatView.Yawn, CatView.Nap, CatView.Play, CatView.Eat }[rnd.Next(7)] };
                if (a == CatView.Play && !Settings.Current.PetYarn || a == CatView.Eat && !Settings.Current.PetFood) a = CatView.Yawn;
                Act(a, a switch { 0 => 6 + rnd.Next(9), CatView.Yawn => 1.7, CatView.Lick => 3.5, CatView.Nap => 25 + rnd.Next(20), _ => 6 }); // isini yarida birakip yurumesin
                if (a == 0) thinkAt = now.AddSeconds(rnd.Next(5));
            }
            if (act == CatView.Yawn) { cat.Show(act, Math.Min(7, (int)((now - actAt).TotalSeconds / 0.21))); return; }
            if (act == CatView.Eat || act == CatView.Play) { cat.Show(act, Beat(act == CatView.Eat ? 8 : 9), act == CatView.Eat && catRight); return; }
            if (act == CatView.Nap) { cat.Show(Settings.Current.PetBed ? CatView.Bed : act, Beat(3), catRight); return; }
            if (act == CatView.Lick) { cat.Show(act, Beat(7)); return; }
            if (now > blinkAt.AddSeconds(0.2)) blinkAt = now.AddSeconds(2.5 + rnd.NextDouble() * 4);
            double dx = m.x - x;
            cat.Show(now >= blinkAt ? CatView.Shut : dx < -110 * k ? CatView.Left : dx > 110 * k ? CatView.Right : CatView.Front, Beat(5));
        }

        /// <summary>Kendi panellerimizden biri uzerindeyse cekil.</summary>
        bool Covered(DockWindow d)
        {
            if (d.Busy && !roam) return true;
            var fg = Native.GetForegroundWindow(); if (fg == IntPtr.Zero || fg == hwnd) return false;
            Native.GetWindowThreadProcessId(fg, out uint pid); if (pid != (uint)Environment.ProcessId) return false;
            return Native.GetWindowRect(fg, out var r) && r.left < x + 50 * k && r.right > x - 50 * k && r.top < y && r.bottom > y - 60 * k;
        }

        void Tick()
        {
            var now = DateTime.Now; double dt = Math.Min(0.05, (now - last).TotalSeconds); last = now;
            var d = DockManager.Main; if (d == null) return;
            var (bl, br, bt, shown, sc) = d.Bar;
            if (Perf.Away || GameMode.Active || SecurityLock.Active || !shown && now > fastUntil || br - bl < 160 || !held && !double.IsNaN(x) && Covered(d))
            {
                if (Visibility == Visibility.Visible) Visibility = Visibility.Hidden;
                if (roam || hopping || dive >= 0) { Stop(); x = double.NaN; }
                walking = air = false; vx = vy = 0; if (!shown) x = double.NaN; else y = bt;
                Rate(false); return;
            }
            Dress();
            k = sc * size;
            double lo = bl + 46 * k, hi = br - 46 * k; if (hi < lo) lo = hi = (bl + br) / 2;
            if (double.IsNaN(x)) { double seat = Math.Clamp(Settings.Current.PetX, 0, 1); if (second) seat = seat > 0.5 ? seat - 0.45 : seat + 0.45; x = Sit ? lo + seat * (hi - lo) : Math.Clamp(target == 0 ? second ? lo : hi : target, lo, hi); y = bt; }
            spanLo = lo; spanHi = hi;
            bool playing = Hub.CurrentMedia?.Playing == true, still = Perf.Saver || !Theme.Motion;

            Native.GetCursorPos(out var c); bool asleep = Eyes.IdleSeconds() > 120;
            if (!held && hopping) HopStep(dt);
            else if (!held && dive >= 0) { y = bt; DiveStep(dt); }
            else if (!held && roam) RoamStep(d, bt, c, dt, still, asleep);
            else if (!held)
            {
                // zemin: dock'un ustu; disina birakildiysa ekranin alti
                bool over = x > bl + 8 * k && x < br - 8 * k;
                double floor = over ? bt : d.Screen.Bounds.bottom;
                if (!air && Math.Abs(y - floor) < 90 * sc && y >= floor - 90 * sc && over) y = floor; // dock kayarken yapisik kal
                if (!air && y > floor + 1) { air = true; vy = -Math.Sqrt(2 * 1500 * k * (y - floor + 16 * k)); } // yukari zipla
                else if (!air && y < floor - 1) { air = true; vy = 0; }
                if (air)
                {
                    vy += 1500 * k * dt; y += vy * dt; x += vx * dt;
                    if (vy > 0 && y >= floor && (over || y >= d.Screen.Bounds.bottom))
                    {
                        y = floor;
                        if (vy > 520 * k) { vy = -vy * 0.32; squash.ScaleY = 0.72; squash.ScaleX = 1.16; } // seker
                        else { air = false; vy = vx = 0; squash.ScaleY = 0.86; squash.ScaleX = 1.08; thinkAt = now.AddSeconds(1.5); if (!over) Go(x < bl ? lo : hi); }
                    }
                }
                bool onDock = d.IsMouseOver;
                if (!air && !asleep)
                {
                    if (Sit != wasSit) { wasSit = Sit; placed = Sit; } // gezerken "otursun" denince burasi yeri olsun
                    if (Sit && over)
                    {
                        // yerinde otur: gezme, kacma. Kenara birakildiysa iceri gir, yeni yerini hatirla
                        if (x < lo - 1 || x > hi + 1) { if (!walking) Go(x < lo ? lo : hi); }
                        else { walking = false; if (placed) { placed = false; Remember(); Settings.Current.SaveQuiet(); } }
                    }
                    else if (onDock && over)
                    {
                        // fare dock'ta: buyuyen simgelerin onunde durma, uzak uca kos
                        double end = c.x > (bl + br) / 2 ? lo : hi;
                        bool near = Math.Abs(x - end) > 12 * k && Math.Abs(c.x - x) < 190 * k;
                        if (near && !still && now > trickAt && Trick(d, bt, c, end)) { }
                        else if (near || walking && target == end) { if (still) x = end; else Go(end); }
                    }
                    else if (!still && !walking && now > danceUntil && now > thinkAt)
                    {
                        if (now > roamAt && StartRoam(d, bt, c)) { }
                        else if (rested || rnd.Next(3) > 0) { rested = false; Go(Beside(lo + rnd.NextDouble() * (hi - lo))); } else rested = true; // iki kez ust uste dinlenmesin
                        thinkAt = now.AddSeconds(9 + rnd.Next(16));
                    }
                }
                if (asleep || air) walking = false;
                if (walking && !air)
                {
                    double v = (onDock ? 230 : 46) * k * dt, dx = target - x;
                    if (Math.Abs(dx) <= v) { x = target; walking = false; thinkAt = now.AddSeconds(6 + rnd.Next(12)); } else x += Math.Sign(dx) * v;
                    phase += dt * (onDock ? 22 : 9);
                }
            }
            if (!held)
            {
                if (playing && !Sit && !still && !walking && !air && !hopping && dive < 0 && !asleep && now > danceAt) { danceUntil = now.AddSeconds(5); danceAt = now.AddSeconds(16 + rnd.Next(10)); }
            }
            bool dance = now < danceUntil && !walking && !air && !held && !hopping && dive < 0;

            // durus
            if (dance) phase += dt * 11;
            double s = Math.Sin(phase);
            if (held) { bob.Y = 0; tilt.Angle = Math.Clamp(holdVx * 0.25, -16, 16); stepL.Y = stepR.Y = 2.5; stepL.X = -1; stepR.X = 1; holdVx *= 0.85; }
            else if (hopping) { bob.Y = spin ? -8 * Math.Sin(Math.PI * hopT) : 0; tilt.Angle = 0; stepL.X = -1; stepR.X = 1; stepL.Y = stepR.Y = 2; }
            else if (walking) { stepL.X = s * 4; stepR.X = -s * 4; stepL.Y = -Math.Max(0, Math.Cos(phase)) * 3; stepR.Y = -Math.Max(0, -Math.Cos(phase)) * 3; bob.Y = -Math.Abs(s) * 1.6; tilt.Angle = Math.Sign(target - x) * 3; }
            else if (dance) { bob.Y = -Math.Abs(s) * 7; tilt.Angle = Math.Sin(phase / 2) * 8; stepL.Y = Math.Min(0, bob.Y + 3); stepR.Y = stepL.Y; stepL.X = stepR.X = 0; }
            else { bob.Y = air ? 0 : 3; tilt.Angle = 0; stepL.X = -2; stepR.X = 2; stepL.Y = stepR.Y = air ? 2 : 0; } // oturunca biraz coker
            squash.ScaleY += (1 - squash.ScaleY) * 0.25; squash.ScaleX += (1 - squash.ScaleX) * 0.25;

            flip.Angle = hopping && spin ? spinDir * 360 * hopT * hopT * (3 - 2 * hopT) : 0;
            footL.Opacity = footR.Opacity = hopping && spin && hopT > 0.08 && hopT < 0.92 ? 0 : 1; // takla atarken ayaklarini toplar
            stage.Clip = sink > 0 ? new RectangleGeometry(new Rect(0, 0, W, Math.Max(0, H - Pad - sink))) : null; // dock'un arkasinda kalan yani gorunmez
            Move();
            if (Visibility != Visibility.Visible) Visibility = Visibility.Visible;
            Native.GetCursorPos(out var m);
            eyes.Tick(x, y - 20 * k, m.x, m.y, playing);
            if (cat != null) CatPose(now, asleep, dance, still, m);
            if (held && now > wowAt) { wowAt = now.AddSeconds(1); eyes.Surprise(); }
            Rate(held || air || hopping || dive >= 0 || walking || dance || now < fastUntil || Math.Abs(1 - squash.ScaleY) > 0.01);
        }

        void Remember() { if (!second && spanHi > spanLo) Settings.Current.PetX = Math.Clamp((x - spanLo) / (spanHi - spanLo), 0, 1); }
        void Go(double to) { target = to; walking = true; Rate(true); }
        void Move() => Screens.MoveTo(hwnd, Math.Round(x - W / 2 * k), Math.Round(y - (H - Pad - sink) * k));

        // ---------------- tutma ----------------
        void Grab(object s, MouseButtonEventArgs e)
        {
            Native.GetCursorPos(out grab); grabX = x - grab.x; grabY = y - grab.y; moved = false;
            CaptureMouse(); e.Handled = true;
        }
        void Drag(object s, MouseEventArgs e)
        {
            if (!IsMouseCaptured) return;
            Native.GetCursorPos(out var c);
            if (!moved && Math.Abs(c.x - grab.x) + Math.Abs(c.y - grab.y) < 6 * k) return;
            Stop(); moved = held = true; walking = air = false;
            double nx = c.x + grabX; holdVx += nx - x; x = nx; y = c.y + grabY; Move(); Rate(true);
        }
        void Drop()
        {
            if (IsMouseCaptured) { ReleaseMouseCapture(); return; } // LostMouseCapture ile yeniden gelir
            if (held) { held = false; placed = true; air = true; vy = 0; vx = Math.Clamp(holdVx * 6, -500, 500) * k; holdVx = 0; Fast(300); }
            else if (!moved && grab.x != 0) { eyes.Poke(); if (cat != null && Settings.Current.PetPurr && Pro.IsCat(Kind)) CatView.Purr(); if (roam) { if (!hopping) Hop(x, y, 26 * k, false); } else if (!air && !hopping && dive < 0 && Theme.Motion && !Perf.Saver) { air = true; vy = -170 * k; Fast(300); } }
            grab = default; moved = true;
        }
    }
}
