using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace FloatingDock
{
    class BtDevice
    {
        public string Id, Name;
        public Guid Container;
        public bool Connected, Paired;
        /// <summary>Ses ucu var: kulaklik, hoparlor. Baglan / kes dugmeleri yalniz bunlarda ise yarar.</summary>
        public bool Audio;
        public int Battery = -1;
        /// <summary>Bluetooth "Class of Device" ana sinifi: 1 bilgisayar, 2 telefon, 4 ses, 5 fare / klavye.</summary>
        public int Major;
        public DeviceInformation Info;
        public string Glyph => Audio || Major == 4 ? "\uE7F6" : Major == 5 ? "\uE962" : Major == 2 ? "\uE8EA" : Major == 1 ? "\uE7F8" : "\uE702";
    }

    /// <summary>
    /// Eslesmis Bluetooth cihazlari, baglanma ve esleme. Kulakliga baglanma, Windows'un kendi ses surucusune "yeniden baglan" istegidir
    /// (KSPROPERTY_ONESHOT_RECONNECT): surucuye ya da esleme bilgisine dokunmaz.
    /// </summary>
    static class Bt
    {
        const string PCod = "System.Devices.Aep.Bluetooth.Cod.Major", PConn = "System.Devices.Aep.IsConnected", PCont = "System.Devices.Aep.ContainerId", PBat = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
        static readonly string[] props = { PCod, PConn, PCont };
        static List<BtDevice> demo;

        public static async Task<List<BtDevice>> PairedAsync()
        {
            if (Program.Demo) return demo ??= new List<BtDevice>
            {
                new BtDevice { Id = "d1", Name = Dil.T("Winter Kulaklık"), Audio = true, Major = 4, Paired = true },
                new BtDevice { Id = "d2", Name = Dil.T("Salon Hoparlörü"), Audio = true, Major = 4, Paired = true },
                new BtDevice { Id = "d3", Name = Dil.T("Kablosuz Fare"), Major = 5, Paired = true, Connected = true, Battery = 72 }
            };
            var found = new Dictionary<string, BtDevice>();
            var audio = await Task.Run(() => { try { return AudioContainers(); } catch (Exception ex) { Program.Log(ex); return new HashSet<Guid>(); } });
            foreach (var sel in new[] { BluetoothDevice.GetDeviceSelectorFromPairingState(true), BluetoothLEDevice.GetDeviceSelectorFromPairingState(true) })
            {
                DeviceInformationCollection list;
                try { list = await DeviceInformation.FindAllAsync(sel, props, DeviceInformationKind.AssociationEndpoint); } catch { continue; }
                foreach (var d in list)
                {
                    if (string.IsNullOrWhiteSpace(d.Name)) continue;
                    var b = From(d);
                    b.Audio = audio.Contains(b.Container);
                    // iki turlu (klasik + LE) baglanan cihaz bir kez gorunsun
                    var key = b.Container != Guid.Empty ? b.Container.ToString() : b.Id;
                    if (found.TryGetValue(key, out var old)) { old.Connected |= b.Connected; if (old.Major == 0) old.Major = b.Major; }
                    else found[key] = b;
                }
            }
            foreach (var b in found.Values.Where(b => b.Connected && b.Container != Guid.Empty)) b.Battery = await BatteryAsync(b.Container);
            return found.Values.OrderByDescending(b => b.Connected).ThenByDescending(b => b.Audio).ThenBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static BtDevice From(DeviceInformation d)
        {
            var b = new BtDevice { Id = d.Id, Name = d.Name, Info = d, Paired = d.Pairing?.IsPaired == true };
            if (d.Properties.TryGetValue(PCont, out var c) && c is Guid g) b.Container = g;
            if (d.Properties.TryGetValue(PConn, out var n) && n is bool on) b.Connected = on;
            if (d.Properties.TryGetValue(PCod, out var m) && m != null) try { b.Major = Convert.ToInt32(m); } catch { }
            return b;
        }

        static async Task<int> BatteryAsync(Guid container)
        {
            try
            {
                foreach (var d in await DeviceInformation.FindAllAsync("System.Devices.ContainerId:=\"{" + container + "}\"", new[] { PBat }, DeviceInformationKind.Device))
                    if (d.Properties.TryGetValue(PBat, out var v) && v != null) { int p = Convert.ToInt32(v); if (p >= 0 && p <= 100) return p; }
            }
            catch { }
            return -1;
        }

        static async Task<bool> ConnectedNow(BtDevice b)
        {
            try { return (await PairedAsync()).Any(x => x.Connected && (x.Id == b.Id || b.Container != Guid.Empty && x.Container == b.Container)); } catch { return false; }
        }

        /// <summary>Baglan ya da kes; olana kadar (en cok 12 sn) bekler.</summary>
        public static async Task<bool> SetConnectedAsync(BtDevice b, bool on)
        {
            if (Program.Demo) { await Task.Delay(1500); if (b.Id == "d2") return false; b.Connected = on; b.Battery = on ? 85 : -1; return true; }
            int sent = await Task.Run(() => { try { return OneShot(b.Container, on); } catch (Exception ex) { Program.Log(ex); return 0; } });
            if (sent == 0) return false;
            var end = DateTime.UtcNow.AddSeconds(on ? 12 : 6);
            while (DateTime.UtcNow < end) { await Task.Delay(700); if (await ConnectedNow(b) == on) return true; }
            return false;
        }

        public static async Task<bool> ForgetAsync(BtDevice b)
        {
            if (Program.Demo) { demo.RemoveAll(x => x.Id == b.Id); return true; }
            try { var r = await b.Info.Pairing.UnpairAsync(); return r.Status is DeviceUnpairingResultStatus.Unpaired or DeviceUnpairingResultStatus.AlreadyUnpaired; }
            catch (Exception ex) { Program.Log(ex); return false; }
        }

        // ---------------- yeni cihaz ----------------
        static readonly List<DeviceWatcher> watchers = new List<DeviceWatcher>();
        /// <summary>Yakindaki eslesmemis cihazlari arar; bulduklarini (baska is parcaciginda) bildirir.</summary>
        public static void StartSearch(Action<BtDevice> add)
        {
            StopSearch();
            if (Program.Demo) { Task.Delay(1200).ContinueWith(_ => add(new BtDevice { Id = "y1", Name = Dil.T("Yeni Kulaklık"), Major = 4 })); return; }
            foreach (var sel in new[] { BluetoothDevice.GetDeviceSelectorFromPairingState(false), BluetoothLEDevice.GetDeviceSelectorFromPairingState(false) })
                try
                {
                    var w = DeviceInformation.CreateWatcher(sel, props, DeviceInformationKind.AssociationEndpoint);
                    w.Added += (s, d) => { if (!string.IsNullOrWhiteSpace(d.Name) && d.Pairing?.CanPair == true) add(From(d)); };
                    w.Updated += (s, u) => { }; // bu olay dinlenmezse arama takiliyor
                    w.Start(); watchers.Add(w);
                }
                catch (Exception ex) { Program.Log(ex); }
        }
        public static void StopSearch()
        {
            foreach (var w in watchers) try { if (w.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) w.Stop(); } catch { }
            watchers.Clear();
        }

        /// <summary>Esler. ask: ekranda kod gosterilecekse cagrilir (kod, onay gerekiyor mu) ve kullanicinin cevabini bekler. Sonuc: null = oldu, yoksa neden.</summary>
        public static async Task<string> PairAsync(BtDevice b, Func<string, bool, Task<bool>> ask)
        {
            if (Program.Demo) { if (!await ask("482 913", true)) return Dil.T("Vazgeçildi"); await Task.Delay(1000); b.Paired = b.Audio = b.Connected = true; demo.Insert(0, b); return null; }
            var c = b.Info.Pairing.Custom;
            Windows.Foundation.TypedEventHandler<DeviceInformationCustomPairing, DevicePairingRequestedEventArgs> h = async (s, e) =>
            {
                var d = e.GetDeferral();
                try
                {
                    if (e.PairingKind == DevicePairingKinds.ConfirmOnly) e.Accept(); // kullanici "Esle"ye basti
                    else if (e.PairingKind == DevicePairingKinds.DisplayPin) { _ = ask(e.Pin, false); e.Accept(); }
                    else if (e.PairingKind == DevicePairingKinds.ConfirmPinMatch) { if (await ask(e.Pin, true)) e.Accept(); }
                }
                catch (Exception ex) { Program.Log(ex); }
                finally { d.Complete(); }
            };
            c.PairingRequested += h;
            try
            {
                var r = await c.PairAsync(DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin | DevicePairingKinds.ConfirmPinMatch);
                switch (r.Status)
                {
                    case DevicePairingResultStatus.Paired: case DevicePairingResultStatus.AlreadyPaired: return null;
                    case DevicePairingResultStatus.RejectedByHandler: case DevicePairingResultStatus.PairingCanceled: return Dil.T("Vazgeçildi");
                    case DevicePairingResultStatus.NotReadyToPair: case DevicePairingResultStatus.ConnectionRejected: return Dil.T("Cihaz eşleme modunda değil");
                    case DevicePairingResultStatus.AuthenticationTimeout: return Dil.T("Cihaz cevap vermedi");
                    case DevicePairingResultStatus.NoSupportedProfiles: case DevicePairingResultStatus.AuthenticationNotAllowed: return Dil.T("Bu cihazı Windows ayarlarından eşle");
                    default: return Dil.T("Eşlenemedi, bir daha dene");
                }
            }
            catch (Exception ex) { Program.Log(ex); return Dil.T("Eşlenemedi, bir daha dene"); }
            finally { c.PairingRequested -= h; }
        }

        // ---------------- ses surucusu ----------------
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnum
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out ICollection c);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            [PreserveSig] int OpenPropertyStore(int access, out IStore s);
        }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IStore { [PreserveSig] int GetCount(out int c); [PreserveSig] int GetAt(int i, out PKEY k); [PreserveSig] int GetValue(ref PKEY k, out PVAR v); }
        [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITopology { [PreserveSig] int GetConnectorCount(out int n); [PreserveSig] int GetConnector(int i, out IConnector c); }
        [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IConnector
        {
            [PreserveSig] int GetType(out int t); [PreserveSig] int GetDataFlow(out int f);
            [PreserveSig] int ConnectTo(IConnector c); [PreserveSig] int Disconnect();
            [PreserveSig] int IsConnected([MarshalAs(UnmanagedType.Bool)] out bool on); [PreserveSig] int GetConnectedTo(out IConnector c);
            [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IKsControl { [PreserveSig] int KsProperty(ref KSPROP p, int len, IntPtr data, int dataLen, out int got); }
        [StructLayout(LayoutKind.Sequential)] struct KSPROP { public Guid Set; public int Id, Flags; }
        [StructLayout(LayoutKind.Sequential)] struct PKEY { public Guid fmtid; public int pid; }
        [StructLayout(LayoutKind.Sequential)] struct PVAR { public ushort vt; ushort r1, r2, r3; public IntPtr p; IntPtr p2; }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PVAR v);

        /// <summary>Bagli olmayanlar dahil butun Bluetooth ses uclari: (cihaz kimligi, surucu ucu).</summary>
        static IEnumerable<(Guid container, IDevice filter)> Endpoints()
        {
            var en = (IEnum)new MMDeviceEnumerator();
            if (en.EnumAudioEndpoints(2, 0xF, out var col) != 0 || col.GetCount(out int n) != 0) yield break;
            for (int i = 0; i < n; i++)
            {
                if (col.Item(i, out var dev) != 0) continue;
                Guid cont = Guid.Empty;
                if (dev.OpenPropertyStore(0, out var st) == 0)
                {
                    var k = new PKEY { fmtid = new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"), pid = 2 };
                    if (st.GetValue(ref k, out var v) == 0) { if (v.vt == 72 && v.p != IntPtr.Zero) cont = Marshal.PtrToStructure<Guid>(v.p); PropVariantClear(ref v); }
                }
                if (cont == Guid.Empty) continue;
                var it = typeof(ITopology).GUID;
                if (dev.Activate(ref it, 23, IntPtr.Zero, out var to) != 0 || ((ITopology)to).GetConnector(0, out var con) != 0) continue;
                if (con.GetDeviceIdConnectedTo(out var id) != 0 || id == null || !id.Contains(@"\\?\bth", StringComparison.OrdinalIgnoreCase)) continue;
                if (en.GetDevice(id, out var filter) == 0) yield return (cont, filter);
            }
        }
        static HashSet<Guid> AudioContainers() => Endpoints().Select(e => e.container).ToHashSet();

        static int OneShot(Guid container, bool connect)
        {
            int ok = 0;
            foreach (var (c, f) in Endpoints())
            {
                if (c != container) continue;
                var ik = typeof(IKsControl).GUID;
                if (f.Activate(ref ik, 23, IntPtr.Zero, out var o) != 0) continue;
                var p = new KSPROP { Set = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = connect ? 0 : 1, Flags = 1 }; // ONESHOT_RECONNECT / DISCONNECT, GET
                if (((IKsControl)o).KsProperty(ref p, Marshal.SizeOf<KSPROP>(), IntPtr.Zero, 0, out _) == 0) ok++;
            }
            return ok;
        }
    }
}
