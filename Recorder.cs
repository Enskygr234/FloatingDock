using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

namespace FloatingDock
{
    /// <summary>
    /// v2.3 ekran kaydi: farenin durdugu ekrani MP4 yapar (bilgisayarin sesi, istenirse mikrofon). Yalniz kullanici basinca baslar,
    /// kapsulde kirmizi nokta ve sure durur; dosya bilgisayarda kalir, hicbir yere gonderilmez.
    /// Kare: once Windows'un ekran yakalamasi (ekran kartinda, hafif); acilamazsa eski usul (GDI). Kodlama: MediaTranscoder (H.264).
    /// </summary>
    static class Recorder
    {
        public static bool On { get; private set; }
        /// <summary>Durduruldu, dosya kapaniyor.</summary>
        public static bool Saving => On && job?.Stopped == true;
        /// <summary>3-2-1 sayiyor.</summary>
        public static bool Waiting { get; private set; }
        public static bool Busy => On || Waiting || work != null && !work.IsCompleted;
        public static TimeSpan Elapsed => job?.Clock.Elapsed ?? TimeSpan.Zero;
        /// <summary>UI is parcaciginda gelir.</summary>
        public static event Action Changed;
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Ekran kayıtları");

        static Job job; static Task work; static CountDown count; static DispatcherTimer guard; static HwndSource keys;
        static Dispatcher Ui => Application.Current?.Dispatcher;

        public static void Toggle()
        {
            if (On) { Stop(); return; }
            if (Waiting) { count?.Cancel(); return; }
            if (Busy) return; // onceki dosya kapaniyor
            GetCursorPos(out var p); var mon = MonitorFromPoint(p, 2);
            if (Free() is long f && f < 1L << 30) { Hub.Toast(Dil.T("Ekran kaydı başlamadı"), Dil.T("Diskte 1 GB'tan az yer var"), null, "\uE783"); return; }
            if (!Settings.Current.RecCount) { Begin(mon); return; }
            Waiting = true; Changed?.Invoke();
            count = new CountDown(mon); count.Done += ok => { count = null; Waiting = false; if (ok) Begin(mon); else Changed?.Invoke(); }; count.Go();
        }

        static long? Free() { try { Directory.CreateDirectory(Folder); return new DriveInfo(Path.GetPathRoot(Folder)).AvailableFreeSpace; } catch { return null; } }

        static void Begin(IntPtr mon)
        {
            var j = job = new Job(mon, Path.Combine(Folder, "Ekran kaydı " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".mp4"));
            On = true; Changed?.Invoke(); HotKey(true);
            guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; guard.Tick += (s, e) => { if (!Saving && Free() is long f && f < 300L << 20) { Hub.Capsule(Dil.T("Disk doldu, kayıt durdu"), "\uE783", 5); Stop(); } }; guard.Start();
            work = Task.Run(async () =>
            {
                Exception err = null; try { await j.Run(); } catch (Exception ex) { err = ex; Program.Log(ex); }
                Ui?.BeginInvoke(new Action(() => Ended(j, err)));
            });
        }

        public static void Stop() { if (!On) return; job?.Stop(); Ui?.BeginInvoke(new Action(() => Changed?.Invoke())); }

        static void Ended(Job j, Exception err)
        {
            guard?.Stop(); HotKey(false); On = false; job = null; Changed?.Invoke();
            long len = 0; try { len = new FileInfo(j.File).Length; } catch { }
            if (j.Stuck)
            {
                // ekran karti kodlayicisi yanit vermedi: bir daha onu kullanma
                bool first = !Settings.Current.RecSafe; Settings.Current.RecSafe = true; Settings.Current.SaveQuiet(); try { File.Delete(j.File); } catch { }
                if (first && j.Early) { Hub.Capsule(Dil.T("Kayıt yeniden başlıyor"), "\uE714", 3); GetCursorPos(out var c); Begin(MonitorFromPoint(c, 2)); return; }
                Hub.Toast(Dil.T("Kayıt kaydedilemedi"), first ? Dil.T("Ekran kartı takıldı. Güvenli yola geçtim, tekrar dene") : Dil.T("Video kodlayıcı takıldı"), null, "\uE783"); return;
            }
            if (err != null || len < 2000)
            {
                try { File.Delete(j.File); } catch { }
                Hub.Toast(Dil.T("Ekran kaydı olmadı"), Dil.T("Bu bilgisayarda video kodlayıcı açılamadı"), null, "\uE783"); return;
            }
            Hub.Toast(Dil.F("Kayıt hazır · {0}", Time(j.Length)), Dil.F("{0} · Videolar › Ekran kayıtları", Downloads.SizeText(len)), () => { try { Process.Start(new ProcessStartInfo(j.File) { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); } }, "\uE714");
        }

        /// <summary>Dock kapaniyor: yarim dosya kalmasin.</summary>
        public static void Finish() { try { count?.Cancel(); job?.Stop(); work?.Wait(6000); } catch { } }

        public static string Time(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

        /// <summary>Ctrl + Alt + R yalniz kayit surerken: tam ekranda kapsul gorunmez, durdurmanin yolu bu.</summary>
        static void HotKey(bool on)
        {
            try
            {
                if (keys == null)
                {
                    keys = new HwndSource(new HwndSourceParameters("FloatingDockRec") { ParentWindow = (IntPtr)(-3), WindowStyle = 0, Width = 0, Height = 0 });
                    keys.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) => { if (m == 0x0312) { Stop(); handled = true; } return IntPtr.Zero; });
                }
                if (on) { if (!RegisterHotKey(keys.Handle, 1, 0x4003, 0x52)) Program.Log(new Exception("Ctrl+Alt+R baska programda")); } else UnregisterHotKey(keys.Handle, 1);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        // ================= 3-2-1 =================
        sealed class CountDown : Window
        {
            readonly TextBlock n = new TextBlock { FontSize = 92, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) }; readonly IntPtr mon; int left = 3; bool over;
            public event Action<bool> Done;
            public CountDown(IntPtr mon)
            {
                this.mon = mon; Title = "FloatingDockSayac"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Width = Height = 170; IsHitTestVisible = false;
                n.FontFamily = Theme.Display; Content = new Border { Background = new SolidColorBrush(Color.FromArgb(225, 0x15, 0x18, 0x1C)), CornerRadius = new CornerRadius(85), Child = n }; n.Text = "3";
                SourceInitialized += (s, e) => Glass.NoActivate(new WindowInteropHelper(this).Handle);
                t.Tick += (s, e) => { if (--left > 0) { n.Text = left.ToString(); return; } End(true); };
            }
            public void Go()
            {
                Show(); var mi = new MONITORINFO { size = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(mon, ref mi)) { var h = new WindowInteropHelper(this).Handle; for (int i = 0; i < 2; i++) { GetWindowRect(h, out var r); SetWindowPos(h, IntPtr.Zero, (mi.all.left + mi.all.right - r.right + r.left) / 2, (mi.all.top + mi.all.bottom - r.bottom + r.top) / 2, 0, 0, 0x15); } } // iki kez: baska olcekteki ekrana gecince boyu degisir
                t.Start();
            }
            public void Cancel() => End(false);
            void End(bool ok)
            {
                if (over) return; over = true; t.Stop(); Close();
                if (!ok) { Done?.Invoke(false); return; }
                var w = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; w.Tick += (s, e) => { w.Stop(); Done?.Invoke(true); }; w.Start(); // sayac goruntuye girmesin
            }
        }

        // ================= tek kayit =================
        sealed class Job
        {
            const int Fps = 30, Rate = 48000, Chunk = 960;
            public readonly string File; readonly IntPtr mon; readonly CancellationTokenSource stop = new CancellationTokenSource();
            public readonly Stopwatch Clock = new Stopwatch(); public TimeSpan Length;
            readonly BlockingCollection<(MediaStreamSourceSampleRequest r, MediaStreamSourceSampleRequestDeferral d)> vq = new(), aq = new();
            public Job(IntPtr mon, string file) { this.mon = mon; File = file; }
            public bool Stopped => stop.IsCancellationRequested;
            /// <summary>Kodlayici takildi; Early: daha kullanici durdurmadan, basta anlasildi.</summary>
            public bool Stuck, Early; long asked;
            public void Stop() { if (stop.IsCancellationRequested) return; Length = Clock.Elapsed; stop.Cancel(); }

            /// <summary>Kodlayici kare istemeyi birakirsa ya da durdurunca dosyayi kapatmazsa sonsuza kadar bekleme.</summary>
            async Task<bool> Watch(Task all)
            {
                var since = Stopwatch.StartNew(); bool was = false;
                while (!all.IsCompleted)
                {
                    await Task.WhenAny(all, Task.Delay(500)); if (all.IsCompleted) break;
                    if (Stopped && !was) { was = true; since.Restart(); }
                    if (Stopped && since.Elapsed.TotalSeconds > 12) { Early = false; return false; }
                    double quiet = (Stopwatch.GetTimestamp() - Interlocked.Read(ref asked)) / (double)Stopwatch.Frequency;
                    if (!Stopped && quiet > 6 && since.Elapsed.TotalSeconds > 6) { Early = Clock.Elapsed.TotalSeconds < 15; return false; }
                }
                return true;
            }

            public async Task Run()
            {
                var mi = new MONITORINFO { size = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(mon, ref mi);
                int w = (mi.all.right - mi.all.left) & ~1, h = (mi.all.bottom - mi.all.top) & ~1;
                var way = Environment.GetEnvironmentVariable("FD_REC") ?? ""; // CI: "gdi" eski yol, "ton" yapay ses
                IGrab grab = null; bool safe = Settings.Current.RecSafe; try { if (!way.Contains("gdi") && !safe) grab = new CardGrab(mon, w, h); } catch (Exception ex) { Program.Log(new Exception("Ekran yakalama acilamadi, eski yola gecildi", ex)); }
                grab ??= new GdiGrab(mi.all.left, mi.all.top, w, h);
                var ears = new List<Ear>();
                try
                {
                    if (way.Contains("ton")) ears.Add(new Ear(null, this));
                    else { if (Settings.Current.RecSound) Listen(ears, false); if (Settings.Current.RecMic) Listen(ears, true); }

                    var vp = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)w, (uint)h); vp.FrameRate.Numerator = Fps; vp.FrameRate.Denominator = 1;
                    var vd = new VideoStreamDescriptor(vp); var mss = ears.Count > 0 ? new MediaStreamSource(vd, new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(Rate, 2, 16))) : new MediaStreamSource(vd);
                    mss.BufferTime = TimeSpan.Zero;
                    mss.Starting += (s, e) => { e.Request.SetActualStartPosition(TimeSpan.Zero); };
                    mss.SampleRequested += (s, e) => { bool vid = e.Request.StreamDescriptor is VideoStreamDescriptor; if (vid) Interlocked.Exchange(ref asked, Stopwatch.GetTimestamp()); var q = vid ? vq : aq; try { q.Add((e.Request, e.Request.GetDeferral())); } catch (InvalidOperationException) { } };
                    mss.Closed += (s, e) => { Stop(); vq.CompleteAdding(); aq.CompleteAdding(); };

                    double k = Math.Min(1, 1440.0 / Math.Min(w, h)); int ow = (int)(w * k) & ~1, oh = (int)(h * k) & ~1;
                    var prof = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
                    prof.Video.Width = (uint)ow; prof.Video.Height = (uint)oh; prof.Video.FrameRate.Numerator = Fps; prof.Video.FrameRate.Denominator = 1; prof.Video.PixelAspectRatio.Numerator = prof.Video.PixelAspectRatio.Denominator = 1;
                    prof.Video.Bitrate = (uint)Math.Clamp((long)ow * oh * 4, 3_000_000, 16_000_000);
                    prof.Audio = ears.Count > 0 ? AudioEncodingProperties.CreateAac(Rate, 2, 160000) : null;

                    using var fs = new FileStream(File, FileMode.Create, FileAccess.ReadWrite, FileShare.Read); using var ras = fs.AsRandomAccessStream();
                    var tc = new MediaTranscoder { HardwareAccelerationEnabled = !safe, AlwaysReencode = true };
                    var pr = await tc.PrepareMediaStreamSourceTranscodeAsync(mss, ras, prof);
                    if (!pr.CanTranscode) { tc.HardwareAccelerationEnabled = false; pr = await tc.PrepareMediaStreamSourceTranscodeAsync(mss, ras, prof); }
                    if (!pr.CanTranscode) throw new InvalidOperationException("Kodlayici: " + pr.FailureReason);
                    grabStuck = way.Contains("takil") && !safe;
                    var tv = new Thread(() => Safe(() => Pictures(grab))) { IsBackground = true, Name = "kayit goruntu", Priority = ThreadPriority.AboveNormal }; tv.Start();
                    var ta = new Thread(() => Safe(() => Sounds(ears))) { IsBackground = true, Name = "kayit ses", Priority = ThreadPriority.AboveNormal }; ta.Start();
                    Interlocked.Exchange(ref asked, Stopwatch.GetTimestamp()); Clock.Start();
                    var op = pr.TranscodeAsync(); var all = op.AsTask();
                    try { if (await Watch(all)) await all; else { Stuck = true; Program.Log(new Exception("Ekran kaydi: kodlayici takildi, durdurulmustu=" + Stopped + ", sure " + Clock.Elapsed.TotalSeconds.ToString("0.0"))); Stop(); op.Cancel(); _ = all.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); } }
                    finally { Stop(); vq.CompleteAdding(); aq.CompleteAdding(); tv.Join(Stuck ? 200 : 2000); ta.Join(Stuck ? 200 : 2000); }
                }
                finally { var close = Task.Run(() => { foreach (var e in ears) e.Dispose(); grab.Dispose(); }); if (!Stuck) await close; else _ = close.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); }
            }

            static void Safe(Action a) { try { a(); } catch (Exception ex) { Program.Log(ex); } }
            void Listen(List<Ear> l, bool mic) { try { l.Add(new Ear(mic, this)); } catch (Exception ex) { Program.Log(new Exception(mic ? "Mikrofon acilamadi" : "Bilgisayar sesi alinamadi", ex)); } }

            /// <summary>Verilen ana kadar bekler; kayit durduysa false.</summary>
            bool Until(double sec) { while (!stop.IsCancellationRequested) { double ms = (sec - Clock.Elapsed.TotalSeconds) * 1000; if (ms <= 0) return true; stop.Token.WaitHandle.WaitOne(Math.Max(1, (int)Math.Min(ms, 200))); } return false; }

            bool grabStuck; // CI: kodlayici takilmis gibi
            void Pictures(IGrab grab)
            {
                if (grabStuck) { foreach (var x in vq.GetConsumingEnumerable()) { } return; }
                long n = 0;
                foreach (var (r, d) in vq.GetConsumingEnumerable())
                {
                    try
                    {
                        // geri kaldiysak kare atla: video yavaslamasin
                        n = Math.Max(n, (long)Math.Floor(Clock.Elapsed.TotalSeconds * Fps));
                        if (!Until((double)n / Fps)) { r.Sample = null; continue; }
                        var s = grab.Take(TimeSpan.FromSeconds((double)n / Fps)); if (s != null) s.Duration = TimeSpan.FromSeconds(1.0 / Fps); r.Sample = s; n++;
                    }
                    catch (Exception ex) { Program.Log(ex); r.Sample = null; Stop(); }
                    finally { d.Complete(); }
                }
            }

            void Sounds(List<Ear> ears)
            {
                long p = 0; var mix = new int[Chunk * 2];
                foreach (var (r, d) in aq.GetConsumingEnumerable())
                {
                    try
                    {
                        bool run = Until((double)(p + Chunk) / Rate + .12);
                        if (!run && (double)p / Rate >= Length.TotalSeconds) { r.Sample = null; continue; }
                        Array.Clear(mix); foreach (var e in ears) e.Read(p, mix);
                        var b = new byte[Chunk * 4]; for (int i = 0; i < mix.Length; i++) { short v = (short)Math.Clamp(mix[i], short.MinValue, short.MaxValue); b[2 * i] = (byte)v; b[2 * i + 1] = (byte)(v >> 8); }
                        var s = MediaStreamSample.CreateFromBuffer(b.AsBuffer(), TimeSpan.FromSeconds((double)p / Rate)); s.Duration = TimeSpan.FromSeconds((double)Chunk / Rate); r.Sample = s; p += Chunk;
                    }
                    catch (Exception ex) { Program.Log(ex); r.Sample = null; Stop(); }
                    finally { d.Complete(); }
                }
            }

            /// <summary>Bir ses kaynagi (hoparlorden cikan ya da mikrofon). Son 4 saniyeyi zamana gore halkada tutar: ses kesilince bosluk sessiz kalir, goruntuyle kaymaz.</summary>
            internal sealed class Ear : IDisposable
            {
                const int Ring = Rate * 4; readonly short[] ring = new short[Ring * 2]; long wrote; readonly Job j; readonly Thread th; volatile bool quit; IAudioClient ac; IAudioCaptureClient cc;
                /// <param name="mic">null: deneme sesi</param>
                public Ear(bool? mic, Job j)
                {
                    this.j = j;
                    if (mic is bool m)
                    {
                        var en = (IMMDeviceEnumerator)new Audio.MMDeviceEnumerator(); Check(en.GetDefaultAudioEndpoint(m ? 1 : 0, 0, out var dev));
                        var iid = typeof(IAudioClient).GUID; Check(dev.Activate(ref iid, 23, IntPtr.Zero, out var o)); ac = (IAudioClient)o;
                        var f = new WAVEFORMATEX { tag = 1, ch = 2, rate = Rate, bytes = Rate * 4, align = 4, bits = 16 };
                        // Windows bizim bicime cevirsin; hoparlorde "duyulani" dinle
                        Check(ac.Initialize(0, unchecked((int)0x88000000) | (m ? 0 : 0x00020000), 5_000_000, 0, ref f, IntPtr.Zero));
                        var ci = typeof(IAudioCaptureClient).GUID; Check(ac.GetService(ref ci, out var c)); cc = (IAudioCaptureClient)c; Check(ac.Start());
                    }
                    th = new Thread(Loop) { IsBackground = true, Name = "kayit kulak", Priority = ThreadPriority.AboveNormal }; th.Start();
                }
                static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
                void Loop()
                {
                    try
                    {
                        while (!quit)
                        {
                            Thread.Sleep(10);
                            if (cc == null) { long to = (long)(j.Clock.Elapsed.TotalSeconds * Rate); if (to - wrote < 480) continue; var t = new short[(to - wrote) * 2]; for (int i = 0; i < t.Length; i++) t[i] = (short)(9000 * Math.Sin((wrote + i / 2) * 2 * Math.PI * 440 / Rate)); Put(t, t.Length / 2); continue; }
                            while (!quit && cc.GetNextPacketSize(out int size) >= 0 && size > 0)
                            {
                                if (cc.GetBuffer(out var data, out int n, out int flags, out _, out _) < 0) break;
                                var b = new short[n * 2]; if ((flags & 2) == 0) Marshal.Copy(data, b, 0, b.Length); cc.ReleaseBuffer(n);
                                Put(b, n);
                            }
                        }
                    }
                    catch (Exception ex) { Program.Log(ex); }
                }
                void Put(short[] b, int n)
                {
                    if (!j.Clock.IsRunning) return;
                    long now = (long)(j.Clock.Elapsed.TotalSeconds * Rate);
                    lock (ring)
                    {
                        if (Math.Abs(now - n - wrote) > Rate / 10) wrote = Math.Max(0, now - n); // ses yeni basladi ya da saat kaydi
                        for (int i = 0; i < n; i++, wrote++) { int at = (int)(wrote % Ring) * 2; ring[at] = b[2 * i]; ring[at + 1] = b[2 * i + 1]; }
                    }
                }
                public void Read(long p, int[] mix)
                {
                    lock (ring) for (int i = 0; i < Chunk; i++) { int at = (int)((p + i) % Ring) * 2; mix[2 * i] += ring[at]; mix[2 * i + 1] += ring[at + 1]; ring[at] = ring[at + 1] = 0; }
                }
                public void Dispose() { quit = true; th.Join(500); try { ac?.Stop(); } catch { } foreach (var o in new object[] { cc, ac }) if (o != null) Marshal.ReleaseComObject(o); }
            }
        }

        interface IGrab : IDisposable { MediaStreamSample Take(TimeSpan at); }

        // ================= Windows'un ekran yakalamasi: kare ekran kartinda kalir =================
        sealed unsafe class CardGrab : IGrab
        {
            readonly int w, h; IntPtr dev, ctx, last; bool any; readonly IDirect3DDevice rt; readonly Direct3D11CaptureFramePool pool; readonly GraphicsCaptureSession ses; readonly object gate = new object();
            readonly ConcurrentQueue<IntPtr> spare = new ConcurrentQueue<IntPtr>(); readonly List<IntPtr> made = new List<IntPtr>(); readonly ManualResetEventSlim first = new ManualResetEventSlim(); bool dead;
            static readonly Guid Tex = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c"), Access = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), DxgiDev = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), DxgiSurf = new("cafcb56c-6ac3-4889-bf47-9e23bbd260ec"), Multi = new("9B7E4E00-342C-4106-A19F-4F2704F689F0"),
                Interop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), Item = new("79C3F95B-31F7-4EC2-A464-632EF5D30760"), Border3 = new("F2CDD966-22AE-5EA1-9596-3A289344C3BE");
            static void** V(IntPtr p) => *(void***)p;
            static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

            public CardGrab(IntPtr mon, int w, int h)
            {
                this.w = w; this.h = h; if (!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException("GraphicsCapture yok");
                try
                {
                    int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx); // ekran karti
                    if (hr < 0) Check(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx)); // yoksa yazilim
                    var g = Multi; if (Marshal.QueryInterface(dev, in g, out var mt) >= 0) { ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)V(mt)[5])(mt, 1); Marshal.Release(mt); }
                    g = DxgiDev; Check(Marshal.QueryInterface(dev, in g, out var dx)); hr = CreateDirect3D11DeviceFromDXGIDevice(dx, out var ins); Marshal.Release(dx); Check(hr);
                    rt = WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(ins); Marshal.Release(ins);
                    last = Make();

                    const string cls = "Windows.Graphics.Capture.GraphicsCaptureItem"; Check(WindowsCreateString(cls, cls.Length, out var hs)); g = Interop; hr = RoGetActivationFactory(hs, ref g, out var fac); WindowsDeleteString(hs); Check(hr);
                    g = Item; IntPtr it; hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)V(fac)[4])(fac, mon, &g, &it); Marshal.Release(fac); Check(hr);
                    var item = GraphicsCaptureItem.FromAbi(it); Marshal.Release(it);
                    pool = Direct3D11CaptureFramePool.CreateFreeThreaded(rt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, new SizeInt32(w, h)); pool.FrameArrived += Arrived;
                    ses = pool.CreateCaptureSession(item); try { ses.IsCursorCaptureEnabled = true; } catch { }
                    try
                    {
                        // Windows 11: sari cerceve cizilmesin (eski surumde bu arayuz yok)
                        var sp = WinRT.MarshalInspectable<object>.FromManaged(ses); g = Border3;
                        if (Marshal.QueryInterface(sp, in g, out var b3) >= 0) { int hb = ((delegate* unmanaged[Stdcall]<IntPtr, byte, int>)V(b3)[7])(b3, 0); Marshal.Release(b3); if (hb < 0) Program.Log(new Exception("Sari cerceve kapatilamadi 0x" + hb.ToString("X8"))); }
                        Marshal.Release(sp);
                    }
                    catch (Exception ex) { Program.Log(ex); }
                    ses.StartCapture();
                    if (!first.Wait(2500)) throw new TimeoutException("Ekrandan kare gelmedi");
                }
                catch { Dispose(); throw; }
            }

            IntPtr Make()
            {
                var d = new TEXDESC { w = w, h = h, mips = 1, array = 1, format = 87, samples = 1, bind = 0x28 }; IntPtr t;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, TEXDESC*, IntPtr, IntPtr*, int>)V(dev)[5])(dev, &d, IntPtr.Zero, &t)); made.Add(t); return t;
            }
            void Copy(IntPtr to, IntPtr from) { var b = new BOX { right = w, bottom = h, back = 1 }; ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int, int, int, IntPtr, int, BOX*, void>)V(ctx)[46])(ctx, to, 0, 0, 0, 0, from, 0, &b); }

            void Arrived(Direct3D11CaptureFramePool p, object _)
            {
                try
                {
                    lock (gate)
                    {
                        if (dead) return;
                        using var f = p.TryGetNextFrame(); if (f == null || f.ContentSize.Width < w || f.ContentSize.Height < h) return; // cozunurluk kuculdu: son kare kalsin
                        var s = WinRT.MarshalInterface<IDirect3DSurface>.FromManaged(f.Surface);
                        try
                        {
                            var g = Access; Check(Marshal.QueryInterface(s, in g, out var a)); g = Tex; IntPtr t; int hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)V(a)[3])(a, &g, &t); Marshal.Release(a); Check(hr);
                            Copy(last, t); Marshal.Release(t); any = true; first.Set();
                        }
                        finally { Marshal.Release(s); }
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
            }

            public MediaStreamSample Take(TimeSpan at)
            {
                IntPtr t;
                lock (gate)
                {
                    if (dead || !any) return null;
                    if (!spare.TryDequeue(out t)) t = Make();
                    Copy(t, last);
                }
                var g = DxgiSurf; Check(Marshal.QueryInterface(t, in g, out var ds)); int hr = CreateDirect3D11SurfaceFromDXGISurface(ds, out var ins); Marshal.Release(ds); Check(hr);
                var sf = WinRT.MarshalInterface<IDirect3DSurface>.FromAbi(ins); Marshal.Release(ins);
                var s = MediaStreamSample.CreateFromDirect3D11Surface(sf, at); s.Processed += (o, e) => spare.Enqueue(t); return s;
            }

            public void Dispose()
            {
                try { ses?.Dispose(); pool?.Dispose(); } catch (Exception ex) { Program.Log(ex); }
                lock (gate)
                {
                    if (dead) return; dead = true;
                    foreach (var t in made) Marshal.Release(t); made.Clear();
                    if (ctx != IntPtr.Zero) Marshal.Release(ctx); if (dev != IntPtr.Zero) Marshal.Release(dev); ctx = dev = IntPtr.Zero;
                }
                (rt as IDisposable)?.Dispose();
            }

            [StructLayout(LayoutKind.Sequential)] struct TEXDESC { public int w, h, mips, array, format, samples, quality, usage, bind, cpu, misc; }
            [StructLayout(LayoutKind.Sequential)] struct BOX { public int left, top, front, right, bottom, back; }
            [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr ad, int type, IntPtr sw, int flags, IntPtr levels, int n, int sdk, out IntPtr dev, out int level, out IntPtr ctx);
            [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr d, out IntPtr ins);
            [DllImport("d3d11.dll")] static extern int CreateDirect3D11SurfaceFromDXGISurface(IntPtr s, out IntPtr ins);
            [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int n, out IntPtr h);
            [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
            [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr cls, ref Guid iid, out IntPtr f);
        }

        // ================= eski usul =================
        sealed class GdiGrab : IGrab
        {
            readonly int x, y, w, h; readonly IntPtr scr, dc, bmp, old, bits; readonly ConcurrentQueue<byte[]> spare = new ConcurrentQueue<byte[]>();
            public GdiGrab(int x, int y, int w, int h)
            {
                this.x = x; this.y = y; this.w = w; this.h = h; scr = GetDC(IntPtr.Zero); dc = CreateCompatibleDC(scr);
                var bi = new BITMAPINFOHEADER { size = 40, w = w, h = h, planes = 1, bpp = 32 }; // alttan yukari: kodlayici tamponu boyle bekler
                bmp = CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) throw new InvalidOperationException("DIB"); old = SelectObject(dc, bmp);
            }
            public MediaStreamSample Take(TimeSpan at)
            {
                BitBlt(dc, 0, 0, w, h, scr, x, y, 0x00CC0020);
                var ci = new CURSORINFO { size = Marshal.SizeOf<CURSORINFO>() };
                if (GetCursorInfo(ref ci) && (ci.flags & 1) != 0 && GetIconInfo(ci.cursor, out var ii)) { DrawIconEx(dc, ci.x - x - ii.hx, ci.y - y - ii.hy, ci.cursor, 0, 0, 0, IntPtr.Zero, 3); if (ii.mask != IntPtr.Zero) DeleteObject(ii.mask); if (ii.color != IntPtr.Zero) DeleteObject(ii.color); }
                GdiFlush(); if (!spare.TryDequeue(out var b)) b = new byte[w * h * 4]; Marshal.Copy(bits, b, 0, b.Length);
                var s = MediaStreamSample.CreateFromBuffer(b.AsBuffer(), at); s.Processed += (o, e) => spare.Enqueue(b); return s;
            }
            public void Dispose() { SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, scr); }

            [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public int size, w, h; public short planes, bpp; public int comp, image, xp, yp, used, imp; }
            [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int size, flags; public IntPtr cursor; public int x, y; }
            [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public int icon, hx, hy; public IntPtr mask, color; }
            [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
            [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
            [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, int use, out IntPtr bits, IntPtr sec, int off);
            [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
            [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
            [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
            [DllImport("gdi32.dll")] static extern bool GdiFlush();
            [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO c);
            [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr c, out ICONINFO i);
            [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr i, int w, int h, int step, IntPtr br, int fl);
        }

        // ================= ses arayuzleri =================
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct WAVEFORMATEX { public short tag, ch; public int rate, bytes; public short align, bits, extra; }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient
        {
            [PreserveSig] int Initialize(int mode, int flags, long buffer, long period, ref WAVEFORMATEX f, IntPtr session);
            [PreserveSig] int GetBufferSize(out int n); [PreserveSig] int GetStreamLatency(out long t); [PreserveSig] int GetCurrentPadding(out int n);
            [PreserveSig] int IsFormatSupported(int mode, ref WAVEFORMATEX f, IntPtr closest); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long d, out long m);
            [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        }
        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out IntPtr data, out int n, out int flags, out long pos, out long qpc); [PreserveSig] int ReleaseBuffer(int n); [PreserveSig] int GetNextPacketSize(out int n); }

        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int size; public Native.RECT all, work; public int flags; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Native.POINT p);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Native.POINT p, int f);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Native.RECT r);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    }
}
