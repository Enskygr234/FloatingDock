using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace FloatingDock
{
    /// <summary>
    /// Kendi telefon uygulamamizla (Android FloatingDock) ayni Wi-Fi uzerinden baglanti.
    /// Eslesme: bilgisayar QR'da rastgele 32 baytlik anahtar gosterir, telefon okur. Sunucu ya da internet yok.
    /// Cerceve: [4 bayt uzunluk][12 bayt nonce][AES-256-GCM sifreli JSON + 16 bayt etiket], ek veri "FD1".
    /// Ilk mesaj (hello / welcome) eslesme anahtariyla, sonrakiler iki tarafin rastgele sayilarindan turetilen oturum anahtariyla sifrelenir;
    /// her mesajdaki artan sira numarasi (q) tekrar gonderilen eski cerceveleri gecersiz kilar.
    /// </summary>
    static class PhoneSync
    {
        public const int Version = 1, BasePort = 47820, DiscoveryPort = 47819, PhoneUdp = 47818, PhoneTcp = 47830, MaxFrame = 1 << 20, Chunk = 192 * 1024;
        static readonly byte[] Aad = Encoding.ASCII.GetBytes("FD1");

        // ---------------- durum (arayuz okur) ----------------
        public static bool Paired => Key != null;
        /// <summary>Anahtar var ama henuz hicbir telefon baglanmadi: QR gosterilmeye devam eder.</summary>
        public static bool Pending => Paired && string.IsNullOrEmpty(Settings.Current.PhoneName);
        public static bool Connected => conn != null;
        public static string PhoneName => Settings.Current.PhoneName;
        public static int Battery { get; private set; } = -1;
        public static bool Charging { get; private set; }
        /// <summary>Telefonun bildirim durumu: "ok", "izin" (telefonda kapali), "uyuyor", "kapali" (kullanici kapatti) ya da "" (eski telefon surumu).</summary>
        public static string NoteHealth { get; private set; } = "";
        static bool healthTold;
        public static string Network { get; private set; } = "";
        public static int Signal { get; private set; } = -1;
        public static int Port { get; private set; }
        /// <summary>Dosya aktarimi: (ad, gelen mi, 0..1); bitince null.</summary>
        public static (string name, bool incoming, double progress)? Transfer { get; private set; }
        public static string LastError { get; private set; }

        /// <summary>v2.2: bagli telefon uygulamasinin bildirdigi yetenekler ("reply", "ring"). Eski uygulama hicbirini soylemez.</summary>
        static HashSet<string> features = new HashSet<string>();
        public static bool Can(string f) => Connected && features.Contains(f);

        /// <summary>Telefondan gelen, cevaplanabilen son mesajlar (yalniz bellekte).</summary>
        public sealed class Message
        {
            public string Key, App, Title, Text, Pkg, Replied; public System.Windows.Media.ImageSource Icon; public DateTime Time; public bool CanReply;
        }
        static readonly List<Message> messages = new List<Message>();
        public static IReadOnlyList<Message> Messages => messages;
        public static Message FindMessage(string key) => messages.FirstOrDefault(x => x.Key == key);

        /// <summary>Telefon caliyor mu ("Telefonumu bul").</summary>
        public static bool Ringing { get; private set; }
        static DateTime ringAskedAt; static bool ringAnswered;
        static readonly Dictionary<string, string> sentReplies = new Dictionary<string, string>();
        /// <summary>Herhangi bir durum degisti. Her is parcacigindan gelebilir.</summary>
        public static event Action Changed;
        static void Fire() { try { Changed?.Invoke(); } catch (Exception ex) { Program.Log(ex); } }

        static byte[] Key
        {
            get
            {
                var s = Settings.Current.PhoneKey;
                if (string.IsNullOrEmpty(s)) return null;
                try { return ProtectedData.Unprotect(Convert.FromBase64String(s), Aad, DataProtectionScope.CurrentUser); }
                catch { return null; }
            }
        }

        static string PcId
        {
            get
            {
                if (string.IsNullOrEmpty(Settings.Current.PhonePcId)) { Settings.Current.PhonePcId = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant(); Settings.Current.SaveQuiet(); }
                return Settings.Current.PhonePcId;
            }
        }

        // ---------------- eslesme ----------------
        /// <summary>Yeni anahtar uretir (eski telefonun eslesmesi biter) ve dinlemeye baslar.</summary>
        public static void NewPairing()
        {
            var key = RandomNumberGenerator.GetBytes(32);
            Settings.Current.PhoneKey = Convert.ToBase64String(ProtectedData.Protect(key, Aad, DataProtectionScope.CurrentUser));
            Settings.Current.PhoneName = ""; Settings.Current.PhoneHost = "";
            Settings.Current.Save();
            Drop();
            Start();
            Fire();
        }

        /// <summary>Test icin: verilen anahtar ve kimlikle eslesmis say (CI'daki sahte telefon).</summary>
        public static void SetupForTest(string keyB64, string id)
        {
            Settings.Current.PhoneKey = Convert.ToBase64String(ProtectedData.Protect(Convert.FromBase64String(keyB64), Aad, DataProtectionScope.CurrentUser));
            Settings.Current.PhonePcId = id;
            Settings.Current.Save();
        }

        public static void Unpair()
        {
            Settings.Current.PhoneKey = ""; Settings.Current.PhoneName = ""; Settings.Current.PhoneHost = "";
            Settings.Current.Save();
            Drop(); Stop();
            Battery = -1; Fire();
        }

        /// <summary>QR'daki baglanti: fdock://pair?v=1&amp;h=ip1,ip2&amp;p=port&amp;k=anahtar&amp;id=pc&amp;n=ad</summary>
        public static string PairUri()
        {
            var key = Key;
            if (key == null) return null;
            string b64 = Convert.ToBase64String(key).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "fdock://pair?v=" + Version + "&h=" + string.Join(",", LocalAddresses()) + "&p=" + (Port > 0 ? Port : BasePort) + "&k=" + b64 + "&id=" + PcId + "&n=" + Uri.EscapeDataString(Environment.MachineName);
        }

        public static BitmapSource PairQr()
        {
            var uri = PairUri();
            if (uri == null) return null;
            var png = new QRCoder.PngByteQRCode(new QRCoder.QRCodeGenerator().CreateQrCode(uri, QRCoder.QRCodeGenerator.ECCLevel.M)).GetGraphic(8);
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(png); b.EndInit(); b.Freeze();
            return b;
        }

        /// <summary>Wi-Fi / Ethernet IPv4 adresleri: yerel aglar once.</summary>
        public static List<string> LocalAddresses()
        {
            var l = new List<(string ip, int rank)>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var d = (ni.Description + ni.Name).ToLowerInvariant();
                    // modeme cikan (ag gecidi olan) baglanti, adi "Hyper-V / Virtual" olsa da asil agdir (kablolu kart sanal anahtara bagliysa boyle gorunur);
                    // gecidi olmayan sanal kartlar telefona ulasamaz. Windows etkin noktasi ("Wi-Fi Direct") istisna.
                    bool gate = ni.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                    bool vpn = d.Contains("vpn") || d.Contains("tap-") || d.Contains("wireguard") || d.Contains("tunnel") || ni.NetworkInterfaceType == NetworkInterfaceType.Ppp;
                    if (vpn || !gate && !d.Contains("wi-fi direct") && (d.Contains("virtual") || d.Contains("vmware") || d.Contains("hyper-v"))) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var s = a.Address.ToString();
                        if (s.StartsWith("169.254.")) continue;
                        int rank = (gate ? 0 : 4) + (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1) + (s.StartsWith("192.168.") || s.StartsWith("10.") || s.StartsWith("172.") ? 0 : 2);
                        l.Add((s, rank));
                    }
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return l.OrderBy(x => x.rank).Select(x => x.ip).Distinct().Take(3).ToList();
        }

        // ---------------- sunucu ----------------
        static TcpListener listener;
        static UdpClient discovery;
        static Conn conn;
        static readonly object gate = new object();
        static System.Threading.Timer ticker;
        static HwndSource clipWindow;

        /// <summary>Eslesme anahtari varsa dinlemeye baslar (yoksa bir sey yapmaz).</summary>
        public static void Start()
        {
            if (Key == null || listener != null) return;
            int want = Settings.Current.PhonePort > 0 ? Settings.Current.PhonePort : BasePort;
            foreach (var p in new[] { want }.Concat(Enumerable.Range(BasePort, 10)).Distinct())
            {
                try { var l = new TcpListener(IPAddress.Any, p); l.Start(); listener = l; Port = p; break; }
                catch (SocketException) { }
            }
            if (listener == null) { LastError = Dil.T("Bağlantı noktası açılamadı"); Fire(); return; }
            if (Settings.Current.PhonePort != Port) { Settings.Current.PhonePort = Port; Settings.Current.SaveQuiet(); }
            _ = AcceptLoop(listener);
            try
            {
                discovery = new UdpClient(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                _ = DiscoveryLoop(discovery);
            }
            catch (Exception ex) { Program.Log(ex); }
            ticker ??= new System.Threading.Timer(_ => Tick(), null, 1000, 1000);
            Application.Current?.Dispatcher.BeginInvoke(new Action(StartClipboard));
            if (!mediaHooked) { mediaHooked = true; Hub.MediaChanged += m => SendMedia(); }
            StartBeacon();
        }

        static void Stop()
        {
            try { listener?.Stop(); } catch { }
            try { discovery?.Close(); } catch { }
            try { beacon?.Close(); } catch { }
            listener = null; discovery = null; beacon = null;
        }

        static void Drop()
        {
            Conn c;
            lock (gate) { c = conn; conn = null; }
            c?.Close();
            if (c != null) Lost();
        }

        /// <summary>Baglanti bitti ya da yenisi geldi: yarim dosyalari sil, basili tusu birak. Arayuz sirasina girer: eski baglantinin mesajlarindan sonra, yenisininkilerden once.</summary>
        static void Lost()
        {
            PhoneRemote.ReleaseMouse();
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var f in incoming.Values) f.Abort();
                incoming.Clear();
                if (Transfer?.incoming == true) { Transfer = null; Fire(); }
            }));
        }

        static bool mediaHooked;

        // ---------------- ters baglanti ----------------
        // Windows guvenlik duvari disaridan gelen baglantiyi engelleyebilir. Bu yuzden bagli degilken bilgisayar da telefonu arar:
        // yerel aga "FDOCK2?<id>:<port>" yayini -> telefon "FDOCK2!<id>:<tcp>" der -> bilgisayar oraya kendisi baglanir.
        // El sikisma ve sifreleme ayni: ilk sozu yine telefon soyler.
        static UdpClient beacon;
        static int dialing;

        static void StartBeacon()
        {
            if (beacon != null) return;
            try
            {
                var u = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
                try { u.Client.IOControl(unchecked((int)0x9800000C), new byte[4], null); } catch { } // SIO_UDP_CONNRESET: kapali port cevabi dinlemeyi bozmasin
                beacon = u;
                _ = BeaconLoop(u);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static void SendBeacon()
        {
            var u = beacon;
            if (u == null || dialing != 0) return;
            var msg = Encoding.ASCII.GetBytes("FDOCK2?" + PcId + ":" + Port);
            foreach (var ip in BeaconTargets())
                try { u.Send(msg, msg.Length, new IPEndPoint(ip, PhoneUdp)); } catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException) { }
        }

        /// <summary>Her yerel agin yayin adresi ve telefonun son IP'si.</summary>
        static IEnumerable<IPAddress> BeaconTargets()
        {
            var l = new HashSet<IPAddress>();
            if (IPAddress.TryParse(Settings.Current.PhoneHost, out var last)) l.Add(last);
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork || a.PrefixLength < 8 || a.PrefixLength > 30) continue;
                        var b = a.Address.GetAddressBytes();
                        if (b[0] == 169 && b[1] == 254) continue;
                        uint ip = (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]), bc = ip | (0xFFFFFFFFu >> a.PrefixLength);
                        l.Add(new IPAddress(new[] { (byte)(bc >> 24), (byte)(bc >> 16), (byte)(bc >> 8), (byte)bc }));
                    }
                }
            }
            catch (NetworkInformationException) { }
            return l;
        }

        static async Task BeaconLoop(UdpClient u)
        {
            string want = "FDOCK2!" + PcId + ":";
            while (beacon == u)
            {
                try
                {
                    var r = await u.ReceiveAsync();
                    var s = Encoding.ASCII.GetString(r.Buffer);
                    if (Connected || !s.StartsWith(want, StringComparison.Ordinal) || !int.TryParse(s.AsSpan(want.Length), out int port) || port < 1024 || port > 65535) continue;
                    _ = Dial(r.RemoteEndPoint.Address, port);
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception) { if (beacon != u) break; await Task.Delay(1000); }
            }
        }

        /// <summary>Telefona bilgisayardan baglanir. Yayini engelleyen aglarda telefonun ekranindaki IP elle de yazilabilir.</summary>
        public static async Task<bool> Dial(IPAddress ip, int port = PhoneTcp)
        {
            if (Connected || Interlocked.CompareExchange(ref dialing, 1, 0) != 0) return Connected;
            try
            {
                var tc = new TcpClient();
                using (var cts = new CancellationTokenSource(4000))
                {
                    try { await tc.ConnectAsync(ip, port, cts.Token); }
                    catch (Exception ex) when (ex is SocketException || ex is OperationCanceledException) { tc.Dispose(); return false; }
                }
                tc.NoDelay = true;
                _ = Task.Run(() => Serve(tc));
                for (int i = 0; i < 120 && !Connected && tc.Client != null && tc.Connected; i++) await Task.Delay(100);
                return Connected;
            }
            finally { Interlocked.Exchange(ref dialing, 0); }
        }

        static async Task AcceptLoop(TcpListener l)
        {
            while (listener == l)
            {
                TcpClient tc;
                try { tc = await l.AcceptTcpClientAsync(); }
                catch { break; }
                tc.NoDelay = true;
                _ = Task.Run(() => Serve(tc));
            }
        }

        /// <summary>Telefon "FDOCK1?&lt;id&gt;" yayini yapar, biz "FDOCK1!&lt;id&gt;:&lt;port&gt;" ile cevap veririz (IP degisse de bulunur).</summary>
        static async Task DiscoveryLoop(UdpClient u)
        {
            while (discovery == u)
            {
                try
                {
                    var r = await u.ReceiveAsync();
                    var s = Encoding.ASCII.GetString(r.Buffer);
                    if (s == "FDOCK1?" + PcId)
                    {
                        var reply = Encoding.ASCII.GetBytes("FDOCK1!" + PcId + ":" + Port);
                        await u.SendAsync(reply, reply.Length, r.RemoteEndPoint);
                    }
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { if (discovery != u) break; Program.Log(ex); await Task.Delay(1000); }
            }
        }

        static void Serve(TcpClient tc)
        {
            var key = Key;
            if (key == null) { tc.Close(); return; }
            var c = new Conn(tc);
            try
            {
                tc.ReceiveTimeout = 12000;
                var hello = c.ReadJson(key);
                if (hello?["t"]?.GetValue<string>() != "hello" || hello["id"]?.GetValue<string>() != PcId) { tc.Close(); return; }
                var phoneNonce = Convert.FromBase64String(hello["nonce"]!.GetValue<string>());
                var pcNonce = RandomNumberGenerator.GetBytes(16);
                c.WriteJson(key, new JsonObject { ["t"] = "welcome", ["v"] = Version, ["name"] = Environment.MachineName, ["nonce"] = Convert.ToBase64String(pcNonce), ["f"] = PhoneRemote.Features() });
                c.Session = Derive(key, phoneNonce, pcNonce);
                string name = hello["dev"]?.GetValue<string>() ?? Dil.T("Telefon");
                var f = new HashSet<string>();
                if (hello["f"] is JsonArray fa) foreach (var x in fa) { var v = x?.GetValue<string>(); if (v != null) f.Add(v); }
                features = f;
                if (name.Length == 0) name = Dil.T("Telefon");
                string host = (tc.Client.RemoteEndPoint as IPEndPoint)?.Address.MapToIPv4().ToString() ?? "";
                Conn old;
                lock (gate) { old = conn; conn = c; }
                old?.Close();
                if (old != null) Lost();
                if (Settings.Current.PhoneName != name || Settings.Current.PhoneHost != host) { Settings.Current.PhoneName = name; Settings.Current.PhoneHost = host; Settings.Current.SaveQuiet(); }
                LastError = null; PhoneRemote.Reset();
                Fire();
                SendMedia(true); // yeni baglanan telefon ayni bilgiyi de alsin
                tc.ReceiveTimeout = 45000; // telefon 15 sn'de bir "ping" atar
                while (true)
                {
                    var m = c.ReadJson(c.Session);
                    if (m == null) break;
                    Application.Current?.Dispatcher.BeginInvoke(new Action(() => Take(m)));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is CryptographicException || ex is ObjectDisposedException || ex is InvalidDataException) { }
            catch (Exception ex) { Program.Log(ex); }
            finally
            {
                c.Close();
                bool was;
                lock (gate) { was = conn == c; if (was) conn = null; }
                if (was) { Lost(); Ringing = false; Fire(); }
            }
        }

        public static byte[] Derive(byte[] key, byte[] phoneNonce, byte[] pcNonce)
        {
            using var h = new HMACSHA256(key);
            return h.ComputeHash(Aad.Concat(Encoding.ASCII.GetBytes("-session")).Concat(phoneNonce).Concat(pcNonce).ToArray());
        }

        /// <summary>Telefona mesaj gonderir; bagli degilse false.</summary>
        public static bool Send(JsonObject m)
        {
            var c = conn;
            if (c?.Session == null) return false;
            try { return c.WriteJson(c.Session, m); }
            catch (Exception) { Drop(); Fire(); return false; }
        }

        // ---------------- gelen mesajlar (arayuz is parcaciginda) ----------------
        static void Take(JsonObject m)
        {
            try { Handle(m); }
            catch (Exception ex)
            {
                Program.Log(ex);
                if (m["t"]?.ToString() is not ("file_start" or "file_data" or "file_end")) return;
                // disk doldu, klasor yazmaya kapali...: yarim dosyayi sil, kapsulde takili kalma
                if (incoming.Remove(m["fid"]?.ToString() ?? "", out var f)) f.Abort();
                Transfer = null; Fire();
                Hub.Toast(Dil.T("Dosya kaydedilemedi"), ex is IOException && (ex.HResult & 0xFFFF) is 0x70 or 0x27 ? Dil.T("Diskte yer kalmadı.") : ex.Message, null, "\uE783");
            }
        }

        static void Handle(JsonObject m)
        {
            string S(string k) => m[k]?.GetValue<string>() ?? "";
            if (PhoneRemote.Handle(S("t"), m)) return;
            switch (S("t"))
            {
                case "status":
                    PhoneRemote.BatteryNote(Battery, m["bat"]?.GetValue<int>() ?? -1, m["chg"]?.GetValue<bool>() ?? false);
                    Battery = m["bat"]?.GetValue<int>() ?? -1; Charging = m["chg"]?.GetValue<bool>() ?? false;
                    NoteHealth = S("nl");
                    if (NoteHealth == "izin" && !healthTold) { healthTold = true; Hub.Toast(Dil.T("Telefon mesajları gelmiyor"), Dil.T("Telefonda Winterdeck'i aç, \"İzni aç\"a dokun"), null, "\uE8BD"); }
                    Network = S("net"); Signal = m["sig"]?.GetValue<int>() ?? -1;
                    Fire(); break;
                case "notif":
                    System.Windows.Media.ImageSource img = null;
                    try { if (S("icon").Length > 0) img = IslandWindow.Decode(Convert.FromBase64String(S("icon")), 64); } catch { }
                    var info = new NotificationInfo { AppId = "fdphone:" + S("pkg"), AppName = S("app") + " · " + (PhoneName.Length > 0 ? PhoneName : Dil.T("Telefon")), Title = S("title"), Body = S("text"), Image = img, Glyph = img == null ? "\uE8BD" : null };
                    var key = S("key");
                    if (key.Length > 0 && m["reply"]?.GetValue<bool>() == true)
                    {
                        messages.RemoveAll(x => x.Key == key);
                        messages.Insert(0, new Message { Key = key, App = S("app"), Pkg = S("pkg"), Title = S("title"), Text = S("text"), Icon = img, Time = DateTime.Now, CanReply = true });
                        if (messages.Count > 12) messages.RemoveRange(12, messages.Count - 12);
                        info.Hint = Dil.T("Cevapla");
                        info.OnClick = () => Hub.OpenPhoneReply?.Invoke(key);
                        Fire();
                        ReplyTest(key);
                    }
                    Hub.ShowPhoneNote(info);
                    break;
                case "reply_ok":
                    {
                        var k = S("key"); bool ok = m["ok"]?.GetValue<bool>() == true;
                        sentReplies.Remove(k, out var said);
                        var msg = FindMessage(k);
                        if (ok) { if (msg != null) msg.Replied = said; Hub.Toast(Dil.T("Cevap gönderildi"), (msg?.Title ?? "") + (said != null ? ": " + Short(said) : ""), null, "\uE724"); }
                        else Hub.Toast(Dil.T("Cevap gönderilemedi"), Dil.T("Bildirim telefonda kapanmış olabilir. Telefondan cevap ver."), null, "\uE783");
                        Fire();
                        break;
                    }
                case "ring_state":
                    Ringing = m["on"]?.GetValue<bool>() == true; ringAnswered = true; Fire();
                    break;
                case "clip":
                    if (!Settings.Current.PhoneClipboard) break;
                    var text = S("text");
                    lastClip = text;
                    try { Clipboard.SetText(text); } catch (Exception ex) { Program.Log(ex); }
                    Hub.Toast(Dil.T("Telefondan kopyalandı"), text.Length > 60 ? text[..60] + "…" : text);
                    break;
                case "file_start": FileStart(m); break;
                case "file_data": FileData(m); break;
                case "file_end": FileEnd(m); break;
                case "file_abort": if (incoming.Remove(S("fid"), out var gone)) gone.Abort(); Transfer = null; Fire(); break;
                case "cmd": if (!PhoneRemote.Command(S("c"), S("s"))) Command(S("c"), m["v"]?.GetValue<double>() ?? 0); break;
            }
        }

        static void Command(string c, double v)
        {
            switch (c)
            {
                case "play": Hub.PlayPause(); break;
                case "next": Hub.Media.Next(); break;
                case "prev": Hub.Media.Prev(); break;
                case "vol": try { Audio.Volume = (float)Math.Clamp(v, 0, 1); if (Audio.Muted) Audio.Muted = false; } catch { } break;
                case "mute": try { Audio.Muted = !Audio.Muted; } catch { } break;
                case "lock": if (SecurityLock.HasPin) SecurityLock.Lock(); else LockWorkStation(); break;
                case "lockwin": LockWorkStation(); break;
            }
            SendMedia(true);
        }

        [DllImport("user32.dll")] static extern bool LockWorkStation();

        // ---------------- muzik ve ses: telefondaki kumanda icin ----------------
        static string lastMedia = "";

        static void SendMedia() => SendMedia(false);

        // force: komuttan sonra degisiklik olmasa da cevap gider (telefon bekliyor)
        static void SendMedia(bool force)
        {
            if (!Connected) return;
            var m = Hub.CurrentMedia;
            float vol = -1; bool mute = false;
            try { Audio.TryRead(out vol, out mute); } catch { }
            var o = new JsonObject
            {
                ["t"] = "media", ["title"] = m?.Title ?? "", ["artist"] = m?.Artist ?? "", ["playing"] = m?.Playing ?? false,
                ["source"] = m != null ? IslandWindow.FriendlySource(m.SourceId) : "", ["vol"] = Math.Round(vol, 2), ["muted"] = mute, ["lockpin"] = SecurityLock.HasPin,
                ["style"] = CapsuleStyle.Now, ["eyes"] = Eyes.Style, ["face"] = Settings.Current.FaceName
            };
            var sig = o.ToJsonString();
            if (sig == lastMedia && !force) return;
            lastMedia = sig;
            Send(o);
        }

        static string Short(string s) => s.Length > 50 ? s[..50] + "…" : s;

        /// <summary>Telefondaki bildirime cevap: telefon, uygulamanin kendi "Cevapla" dugmesiyle gonderir.</summary>
        public static bool Reply(string key, string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || !Can("reply")) return false;
            if (!Send(new JsonObject { ["t"] = "reply", ["key"] = key, ["text"] = text })) return false;
            sentReplies[key] = text;
            return true;
        }

        public static bool Ring()
        {
            if (!Can("ring") || !Send(new JsonObject { ["t"] = "ring" })) return false;
            ringAskedAt = DateTime.Now; ringAnswered = false; Ringing = true; Fire();
            return true;
        }

        public static void StopRing() { Send(new JsonObject { ["t"] = "ring_stop" }); Ringing = false; Fire(); }

        /// <summary>CI: FD_REPLY_TEST ortam degiskeni varsa cevap kutusunu acip yazar ve gonderir, sonra telefonu caldirip susturur.</summary>
        static void ReplyTest(string key)
        {
            var text = Environment.GetEnvironmentVariable("FD_REPLY_TEST");
            if (string.IsNullOrEmpty(text)) return;
            var d = Application.Current.Dispatcher;
            async void Run()
            {
                await Task.Delay(1200); Hub.OpenPhoneReply?.Invoke(key);
                await Task.Delay(1300); Hub.PhoneReplyTyped?.Invoke(text);
                await Task.Delay(2500); Hub.PhoneReplySend?.Invoke();
                await Task.Delay(3000); Ring();
                await Task.Delay(1500); Hub.OpenPhonePanel?.Invoke();
                await Task.Delay(3500); StopRing();
            }
            d.BeginInvoke(new Action(Run));
        }

        /// <summary>CI: FD_SEND_TEST klasorunde "gonder.txt" belirince icindeki dosyalari yollar.</summary>
        static readonly string sendTest = Environment.GetEnvironmentVariable("FD_SEND_TEST");
        static void SendTest()
        {
            var f = Path.Combine(sendTest, "gonder.txt"); if (!File.Exists(f)) return;
            var list = File.ReadAllLines(f); File.Delete(f); Application.Current?.Dispatcher.BeginInvoke(new Action(() => _ = SendFiles(list)));
        }

        static int tickNo;
        static void Tick()
        {
            if (sendTest != null) SendTest();
            tickNo++;
            if (Ringing && !ringAnswered && (DateTime.Now - ringAskedAt).TotalSeconds > 6)
            {
                // telefon "caliyorum" demedi: uygulama eski ya da bildirim izni yok
                Ringing = false; ringAnswered = true; Fire();
                Hub.Toast(Dil.T("Telefon çalmadı"), Dil.T("Telefondaki Winterdeck uygulamasını güncelle."), null, "\uE783");
            }
            if (!Connected) { if (Paired && tickNo % 3 == 0) SendBeacon(); return; }
            if (tickNo % 15 == 0) Send(new JsonObject { ["t"] = "ping" });
            try { Application.Current?.Dispatcher.BeginInvoke(new Action(() => { SendMedia(); PhoneRemote.Push(); })); } catch { }
        }

        // ---------------- pano ----------------
        static string lastClip;

        static void StartClipboard()
        {
            if (clipWindow != null) return;
            // gorunmez, odak almayan mesaj penceresi (acik paneli kapatmasin)
            var p = new HwndSourceParameters("FloatingDockClipboard") { ParentWindow = (IntPtr)(-3), Width = 0, Height = 0, WindowStyle = 0, ExtendedWindowStyle = 0x08000000 /* WS_EX_NOACTIVATE */ }; // HWND_MESSAGE
            clipWindow = new HwndSource(p);
            clipWindow.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == 0x031D) ClipboardChanged(); // WM_CLIPBOARDUPDATE
                return IntPtr.Zero;
            });
            AddClipboardFormatListener(clipWindow.Handle);
        }

        static void ClipboardChanged()
        {
            if (!Connected || !Settings.Current.PhoneClipboard) return;
            string t = null;
            for (int i = 0; i < 3 && t == null; i++)
            {
                try
                {
                    var d = Clipboard.GetDataObject();
                    if (d == null || ClipHistory.Secret(d)) return; // parola yoneticisinin gizli kopyasi telefona gitmesin
                    if (Clipboard.ContainsText()) t = Clipboard.GetText(); else return;
                }
                catch (COMException) { Thread.Sleep(40); }
            }
            if (string.IsNullOrEmpty(t) || t == lastClip || t.Length > 200_000) return;
            lastClip = t;
            Send(new JsonObject { ["t"] = "clip", ["text"] = t });
        }

        /// <summary>Panodaki yaziyi elle gonder (panelden).</summary>
        public static bool SendClipboard()
        {
            try
            {
                if (!Clipboard.ContainsText()) return false;
                var t = Clipboard.GetText();
                lastClip = t;
                return Send(new JsonObject { ["t"] = "clip", ["text"] = t });
            }
            catch { return false; }
        }

        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);

        // ---------------- dosyalar ----------------
        public static string Folder
        {
            get
            {
                string dl = null;
                try { if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out var p) == 0) { dl = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); } } catch { }
                dl ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                return Path.Combine(dl, "FloatingDock");
            }
        }
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        sealed class Incoming
        {
            public string Name, Part, Final; public long Size, Got; public FileStream Stream;
            public void Abort() { try { Stream?.Dispose(); if (File.Exists(Part)) File.Delete(Part); } catch { } }
        }
        static readonly Dictionary<string, Incoming> incoming = new Dictionary<string, Incoming>();

        /// <summary>Telefondan gelen ad: klasor yolu ve Windows'ta yasak karakterler temizlenir.</summary>
        public static string SafeName(string n)
        {
            n = Path.GetFileName((n ?? "").Replace('\\', '/').Split('/').Last());
            foreach (var ch in Path.GetInvalidFileNameChars()) n = n.Replace(ch, '_');
            n = n.Trim(' ', '.');
            if (n.Length == 0) n = "dosya";
            if (n.Length > 120) n = n[..80] + Path.GetExtension(n);
            var reserved = new[] { "CON", "PRN", "AUX", "NUL", "COM1", "LPT1" };
            if (reserved.Contains(Path.GetFileNameWithoutExtension(n).ToUpperInvariant())) n = "_" + n;
            return n;
        }

        static void FileStart(JsonObject m)
        {
            var id = m["fid"]?.GetValue<string>() ?? "";
            if (id.Length == 0 || incoming.Count > 8) return;
            Directory.CreateDirectory(Folder);
            var name = SafeName(m["name"]?.GetValue<string>());
            string final = Path.Combine(Folder, name);
            for (int i = 2; File.Exists(final); i++) final = Path.Combine(Folder, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name));
            var f = new Incoming { Name = name, Final = final, Part = final + "." + Guid.NewGuid().ToString("N")[..6] + ".fdpart", Size = m["size"]?.GetValue<long>() ?? 0 };
            f.Stream = new FileStream(f.Part, FileMode.Create, FileAccess.Write);
            incoming[id] = f;
            Transfer = (name, true, 0); Fire();
        }

        static void FileData(JsonObject m)
        {
            if (!incoming.TryGetValue(m["fid"]?.GetValue<string>() ?? "", out var f)) return;
            var d = Convert.FromBase64String(m["d"]?.GetValue<string>() ?? "");
            f.Got += d.Length;
            if (f.Size > 0 && f.Got > f.Size) { f.Abort(); incoming.Remove(m["fid"].GetValue<string>()); Transfer = null; Fire(); return; }
            f.Stream.Write(d, 0, d.Length);
            Transfer = (f.Name, true, f.Size > 0 ? (double)f.Got / f.Size : 0); Fire();
        }

        static void FileEnd(JsonObject m)
        {
            var id = m["fid"]?.GetValue<string>() ?? "";
            if (!incoming.TryGetValue(id, out var f)) return;
            incoming.Remove(id);
            f.Stream.Dispose();
            if (f.Size > 0 && f.Got != f.Size) { f.Abort(); Transfer = null; Fire(); return; }
            // ayni adli iki dosya birlikte geldiyse uzerine yazma
            var path = f.Final; for (int i = 2; File.Exists(path); i++) path = Path.Combine(Folder, Path.GetFileNameWithoutExtension(f.Name) + " (" + i + ")" + Path.GetExtension(f.Name));
            File.Move(f.Part, path);
            Transfer = null; Fire();
            Hub.Toast(Dil.T("Telefondan dosya geldi"), Dil.F("{0} · İndirilenler\\FloatingDock", f.Name), () => Shell("explorer.exe", "/select,\"" + path + "\""));
        }

        static void Shell(string exe, string args) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = true }); } catch { } }
        public static void OpenFolder() { Directory.CreateDirectory(Folder); Shell("explorer.exe", "\"" + Folder + "\""); }

        /// <summary>Dosyalari sirayla telefona gonderir (Indirilenler/FloatingDock).</summary>
        static readonly SemaphoreSlim sending = new SemaphoreSlim(1, 1);
        public static async Task<bool> SendFiles(IEnumerable<string> paths)
        {
            var list = paths.Where(File.Exists).ToList(); int bad = 0; string why = null;
            await sending.WaitAsync(); // birakilanlar ust uste binmesin, sirayla gitsin
            try
            {
                foreach (var p in list)
                {
                    var fid = Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
                    try { if (!await SendOne(p, fid)) { Hub.Toast(Dil.T("Dosya gönderilemedi"), Dil.F("Telefonla bağlantı koptu. {0}", Path.GetFileName(p)), null, "\uE783"); return false; } }
                    catch (Exception ex)
                    {
                        Program.Log(ex); bad++; why = Path.GetFileName(p) + (ex is IOException ? Dil.T(" başka bir programda açık olabilir") : Dil.T(" okunamadı"));
                        Send(new JsonObject { ["t"] = "file_abort", ["fid"] = fid }); Send(new JsonObject { ["t"] = "file_end", ["fid"] = fid }); // eski telefon uygulamasi boyu tutmayan dosyayi siler
                    }
                }
            }
            finally { Transfer = null; Fire(); sending.Release(); }
            if (bad > 0) Hub.Toast(bad == 1 ? Dil.T("Dosya gönderilemedi") : Dil.F("{0} dosya gönderilemedi", bad), why, null, "\uE783");
            return bad == 0;
        }

        static async Task<bool> SendOne(string p, string id)
        {
            var name = Path.GetFileName(p);
            long size = new FileInfo(p).Length, sent = 0;
            using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) // once ac: okunamiyorsa telefona hic baslatma
            {
                if (!Send(new JsonObject { ["t"] = "file_start", ["fid"] = id, ["name"] = name, ["size"] = size })) return false;
                Transfer = (name, false, 0); Fire();
                var buf = new byte[Chunk];
                int n;
                while ((n = await fs.ReadAsync(buf, 0, buf.Length)) > 0)
                {
                    var piece = Convert.ToBase64String(buf, 0, n);
                    if (!await Task.Run(() => Send(new JsonObject { ["t"] = "file_data", ["fid"] = id, ["d"] = piece }))) return false;
                    sent += n;
                    Transfer = (name, false, size > 0 ? (double)sent / size : 1); Fire();
                }
            }
            return Send(new JsonObject { ["t"] = "file_end", ["fid"] = id });
        }

        // ---------------- cerceveleme ----------------
        // Turkce harfler uXXXX diye 6 kat buyumesin
        static readonly System.Text.Json.JsonSerializerOptions Plain = new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        sealed class Conn
        {
            readonly TcpClient tc;
            readonly Stream s;
            readonly object writeLock = new object();
            long sendSeq, recvSeq;
            public byte[] Session;

            public Conn(TcpClient c) { tc = c; s = c.GetStream(); }
            public void Close() { try { tc.Close(); } catch { } }

            /// <summary>false: mesaj karsi tarafin kabul ettigi boydan buyuk; gonderilmez, baglanti da kopmaz.</summary>
            public bool WriteJson(byte[] key, JsonObject m)
            {
                lock (writeLock)
                {
                    m["q"] = ++sendSeq;
                    var plain = Encoding.UTF8.GetBytes(m.ToJsonString(Plain)); if (plain.Length + 28 > MaxFrame) return false;
                    var frame = Seal(key, plain);
                    s.Write(frame, 0, frame.Length);
                    s.Flush();
                    return true;
                }
            }

            /// <summary>Bir cerceve okur ve cozer; baglanti kapandiysa null. Sira numarasi geriye giderse baglanti kesilir.</summary>
            public JsonObject ReadJson(byte[] key)
            {
                var head = ReadExact(4);
                if (head == null) return null;
                int len = (head[0] << 24) | (head[1] << 16) | (head[2] << 8) | head[3];
                if (len < 28 || len > MaxFrame) throw new InvalidDataException("çerçeve boyu");
                var body = ReadExact(len) ?? throw new IOException("kısa çerçeve");
                var json = JsonNode.Parse(Open(key, body)) as JsonObject ?? throw new InvalidDataException("json");
                long q = json["q"]?.GetValue<long>() ?? 0;
                if (q <= recvSeq) throw new InvalidDataException("sıra");
                recvSeq = q;
                return json;
            }

            byte[] ReadExact(int n)
            {
                var b = new byte[n];
                int got = 0;
                while (got < n)
                {
                    int r = s.Read(b, got, n - got);
                    if (r <= 0) return got == 0 ? null : throw new IOException("kesildi");
                    got += r;
                }
                return b;
            }
        }

        public static byte[] Seal(byte[] key, byte[] plain)
        {
            var nonce = RandomNumberGenerator.GetBytes(12);
            var ct = new byte[plain.Length];
            var tag = new byte[16];
            using (var g = new AesGcm(key, 16)) g.Encrypt(nonce, plain, ct, tag, Aad);
            int len = 12 + ct.Length + 16;
            var f = new byte[4 + len];
            f[0] = (byte)(len >> 24); f[1] = (byte)(len >> 16); f[2] = (byte)(len >> 8); f[3] = (byte)len;
            Buffer.BlockCopy(nonce, 0, f, 4, 12); Buffer.BlockCopy(ct, 0, f, 16, ct.Length); Buffer.BlockCopy(tag, 0, f, 16 + ct.Length, 16);
            return f;
        }

        public static byte[] Open(byte[] key, byte[] body)
        {
            var ct = new byte[body.Length - 28];
            var plain = new byte[ct.Length];
            Buffer.BlockCopy(body, 12, ct, 0, ct.Length);
            using (var g = new AesGcm(key, 16)) g.Decrypt(body.AsSpan(0, 12), ct, body.AsSpan(body.Length - 16, 16), plain, Aad);
            return plain;
        }
    }
}
