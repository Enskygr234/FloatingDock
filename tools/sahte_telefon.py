"""Sahte telefon: Android FloatingDock'un protokoluyle bilgisayardaki FloatingDock'a baglanir ve her ozelligi dener.
Kullanim (CI): python tools/sahte_telefon.py <ayarlar.json> <sonuc.txt>
Anahtar, ayarlar.json'daki DPAPI ile korunan PhoneKey'den degil, ortam degiskeni FD_TEST_KEY'den (base64) okunur."""
import base64, hashlib, hmac, json, os, socket, struct, subprocess, sys, time
from cryptography.hazmat.primitives.ciphers.aead import AESGCM

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
KEY = base64.b64decode(os.environ["FD_TEST_KEY"]); PCID = os.environ["FD_TEST_ID"]; PORT = 47820
AAD = b"FD1"; out = []; ok_all = True

def say(ok, msg):
    global ok_all
    ok_all &= bool(ok); out.append(("TAMAM " if ok else "HATA  ") + msg); print(out[-1], flush=True)

class Link:
    def __init__(self, key=KEY, sock=None):
        self.s = sock or socket.create_connection(("127.0.0.1", PORT), timeout=10); self.key = key; self.q = 0; self.rq = 0; self.sent = []
    def send(self, m, key=None, raw=None):
        if raw is None:
            self.q += 1; m["q"] = self.q
            n = os.urandom(12); ct = AESGCM(key or self.key).encrypt(n, json.dumps(m).encode(), AAD)
            raw = struct.pack(">I", 12 + len(ct)) + n + ct
        self.sent.append(raw); self.s.sendall(raw)
    def recv(self, key=None, timeout=10):
        self.s.settimeout(timeout)
        h = self._exact(4)
        if not h: return None
        body = self._exact(struct.unpack(">I", h)[0])
        m = json.loads(AESGCM(key or self.key).decrypt(body[:12], body[12:], AAD))
        assert m["q"] > self.rq; self.rq = m["q"]; return m
    def _exact(self, n):
        b = b""
        while len(b) < n:
            c = self.s.recv(n - len(b))
            if not c: return b if b else None
            b += c
        return b
    def hello(self):
        pn = os.urandom(16)
        self.send({"t": "hello", "v": 1, "id": PCID, "dev": "Sahte Telefon", "f": ["reply", "ring"], "nonce": base64.b64encode(pn).decode()})
        w = self.recv(timeout=8)
        self.session = hmac.new(self.key, b"FD1-session" + pn + base64.b64decode(w["nonce"]), hashlib.sha256).digest()
        self.key = self.session
        return w
    def wait(self, t, timeout=8):
        end = time.time() + timeout
        while time.time() < end:
            try: m = self.recv(timeout=max(0.2, end - time.time()))
            except socket.timeout: break
            if m is None: return None
            if m.get("t") == t: return m
        return None

def ps(cmd): return subprocess.run(["powershell", "-NoProfile", "-Command", cmd], capture_output=True, text=True, encoding="utf-8").stdout.strip()

# 1) yanlis anahtarla baglanan kabul edilmemeli
try:
    bad = Link(os.urandom(32)); w = None
    try: w = bad.hello()
    except Exception: pass
    say(w is None, "yanlış anahtarla bağlanan telefon reddedildi")
except Exception as e: say(False, "yanlış anahtar denemesi: %r" % e)

# 2) dogru anahtar: el sikisma, muzik bilgisi
L = Link(); w = w0 = L.hello()
say(w and w.get("t") == "welcome", "eşleşme anahtarıyla bağlandı, bilgisayar: %s" % (w or {}).get("name"))
m = L.wait("media"); say(m is not None and m.get("title") == "Buzul Yolu", "bilgisayarda çalan şarkı telefona geldi: %r" % (m or {}).get("title"))

# 3) pil ve ag
L.send({"t": "status", "bat": 76, "chg": True, "net": "wifi", "sig": 3}); time.sleep(1.5)

# 4) bildirim (ust kapsulde gorunmeli; ekran goruntusu CI'da alinir)
import zlib, struct
def png():
    # yesil daire icinde beyaz nokta: simge geliyor mu diye (gercek telefonda uygulamanin kendi simgesi gider)
    rows = b""
    for y in range(64):
        rows += b"\0"
        for x in range(64):
            d = (x - 31.5) ** 2 + (y - 31.5) ** 2; rows += bytes((255, 255, 255, 255) if d < 130 else (37, 211, 102, 255) if d < 1000 else (0, 0, 0, 0))
    k = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    return base64.b64encode(b"\x89PNG\r\n\x1a\n" + k(b"IHDR", struct.pack(">IIBBBBB", 64, 64, 8, 6, 0, 0, 0)) + k(b"IDAT", zlib.compress(rows)) + k(b"IEND", b"")).decode()
SIMGE = png()
L.send({"t": "notif", "pkg": "com.whatsapp", "app": "WhatsApp", "title": "Ayşe", "text": "Akşam görüşelim mi?", "icon": SIMGE})
time.sleep(1.2); open(os.path.join(sys.argv[2] + "_bildirim.flag"), "w").write("1")
time.sleep(2.5)

# 4b) v2.2: kapsulde "Cevapla", bilgisayardan cevap, telefonumu bul (FD_REPLY_TEST kutuyu acip yazar, gonderir, sonra caldirir)
L.send({"t": "notif", "pkg": "com.whatsapp", "app": "WhatsApp", "title": "Mert", "text": "Maç kaçta başlıyor, geliyor musun?", "icon": SIMGE, "key": "0|com.whatsapp|7", "reply": True})
open(sys.argv[2] + "_cevap.flag", "w").write("1")
m = L.wait("reply", 12)
say(m is not None and m.get("key") == "0|com.whatsapp|7" and m.get("text") == "Tamam, 8'de oradayım", "bilgisayardan yazılan cevap telefona gitti: %r" % (m or {}).get("text"))
L.send({"t": "reply_ok", "key": "0|com.whatsapp|7", "ok": True})
m = L.wait("ring", 10); say(m is not None, "\"Telefonumu bul\" telefonu çaldırdı")
L.send({"t": "ring_state", "on": True}); open(sys.argv[2] + "_cal.flag", "w").write("1")
m = L.wait("ring_stop", 12); say(m is not None, "bilgisayardan susturuldu")
L.send({"t": "ring_state", "on": False}); time.sleep(1)

# 5) telefondan panoya
L.send({"t": "clip", "text": "FloatingDock pano testi ğüşıöç"}); time.sleep(1.5)
say(ps("Get-Clipboard") == "FloatingDock pano testi ğüşıöç", "telefonda kopyalanan yazı bilgisayarın panosuna geçti")

# 6) bilgisayardan telefona pano
ps("Set-Clipboard -Value 'bilgisayardan merhaba'")
m = L.wait("clip", 6); say(m is not None and m.get("text") == "bilgisayardan merhaba", "bilgisayarda kopyalanan yazı telefona geldi")

# 6b) parola yoneticisinin "gizli" isaretledigi kopya telefona gitmemeli
gizli = ps("Add-Type -AssemblyName System.Windows.Forms; $d = New-Object Windows.Forms.DataObject; $d.SetText('cok-gizli'); $d.SetData('ExcludeClipboardContentFromMonitorProcessing', $false, (New-Object IO.MemoryStream (, [byte[]](0,0,0,0)))); [Windows.Forms.Clipboard]::SetDataObject($d, $true); [Windows.Forms.Clipboard]::GetText()")
m = L.wait("clip", 4); say(gizli == "cok-gizli" and m is None, "gizli işaretli kopya telefona gitmedi")
ps("Set-Clipboard -Value 'normal'"); m = L.wait("clip", 6); say(m is not None and m.get("text") == "normal", "sonraki normal kopya yine gidiyor")

# 7) dosya gonder (600 KB, birkac parca)
data = os.urandom(600 * 1024)
L.send({"t": "file_start", "fid": "a1", "name": "../../gizli\\deneme.bin", "size": len(data)})
for i in range(0, len(data), 192 * 1024): L.send({"t": "file_data", "fid": "a1", "d": base64.b64encode(data[i:i + 192 * 1024]).decode()})
L.send({"t": "file_end", "fid": "a1"}); time.sleep(2)
dl = ps("(New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path")
p = os.path.join(dl, "FloatingDock", "deneme.bin")
say(os.path.exists(p) and hashlib.sha256(open(p, "rb").read()).digest() == hashlib.sha256(data).digest(), "dosya İndirilenler\\FloatingDock'a eksiksiz geldi, klasör dışına yazılamadı")

# 7b) ayni adli iki dosya ayni anda: ikisi de kalmali; vazgecilen dosya iz birakmamali
for f, b in (("b1", b"birinci"), ("b2", b"ikinci!")): L.send({"t": "file_start", "fid": f, "name": "ayni.txt", "size": 7}); L.send({"t": "file_data", "fid": f, "d": base64.b64encode(b).decode()})
L.send({"t": "file_start", "fid": "b3", "name": "vazgectim.txt", "size": 9}); L.send({"t": "file_abort", "fid": "b3"})
L.send({"t": "file_end", "fid": "b1"}); L.send({"t": "file_end", "fid": "b2"}); time.sleep(2)
K = os.path.join(dl, "FloatingDock"); al2 = sorted(open(os.path.join(K, x), "rb").read() for x in os.listdir(K) if x.startswith("ayni"))
say(al2 == [b"birinci", b"ikinci!"] and not [x for x in os.listdir(K) if "vazgectim" in x or x.endswith(".fdpart")], "aynı adlı iki dosya da kaldı, yarım dosya kalmadı: %s" % os.listdir(K))

# 7c) bilgisayardan: biri baska programda kilitli, biri saglam. Kilitli olan digerini durdurmamali
ST = os.environ.get("FD_SEND_TEST")
if ST:
    import msvcrt
    kf, sf = os.path.join(ST, "kilitli.bin"), os.path.join(ST, "saglam.bin"); sd = os.urandom(300000)
    open(kf, "wb").write(os.urandom(500000)); open(sf, "wb").write(sd)
    h = open(kf, "r+b"); h.seek(300000); msvcrt.locking(h.fileno(), msvcrt.LK_NBLCK, 1000)
    open(os.path.join(ST, "g.tmp"), "w", encoding="utf-8").write(kf + "\n" + sf); os.rename(os.path.join(ST, "g.tmp"), os.path.join(ST, "gonder.txt"))
    names, got, aborted, done = {}, {}, set(), False; end = time.time() + 15
    while time.time() < end and not done:
        try: m = L.recv(timeout=max(.2, end - time.time()))
        except socket.timeout: break
        if m is None: break
        t, f = m.get("t"), m.get("fid")
        if t == "file_start": names[f] = m["name"]; got[f] = b""
        elif t == "file_data": got[f] += base64.b64decode(m["d"])
        elif t == "file_abort": aborted.add(names.get(f))
        elif t == "file_end" and names.get(f) == "saglam.bin": done = got[f] == sd
    h.close(); open(sys.argv[2] + "_okunamadi.flag", "w").write("1"); time.sleep(2)
    say(done and aborted == {"kilitli.bin"}, "okunamayan dosya atlandı, sıradaki eksiksiz geldi (iptal: %s)" % aborted)

# 8) uzaktan kumanda: ses
L.send({"t": "cmd", "c": "vol", "v": 0.35}); m = L.wait("media", 4)
say(m is not None and (m.get("vol", -1) < 0 or abs(m["vol"] - 0.35) < 0.02), "telefondan ses düzeyi değişti (%s)" % (m or {}).get("vol"))

# 8b) v2.2 kumandasi: bilgisayar durumu, stil, pomodoro, fare ve klavye izni
def pc(f, t=8):
    end = time.time() + t
    while time.time() < end:
        x = L.wait("pc", max(.3, end - time.time()))
        if x is None: return None
        if f(x): return x
say("input" in (w0.get("f") or []), "bilgisayar yeteneklerini söyledi: %s" % w0.get("f"))
L.send({"t": "watch", "on": True}); m = pc(lambda x: True)
say(m is not None and 0 <= m["cpu"] <= 100 and m["ramt"] > 0 and len(m["styles"]) >= 12, "bilgisayarın durumu geldi: işlemci %%%s, bellek %s/%s GB" % ((m or {}).get("cpu"), (m or {}).get("ramu"), (m or {}).get("ramt")))
eski = (m or {}).get("style", "classic")
L.send({"t": "cmd", "c": "style", "s": "ocean"}); say(pc(lambda x: x["style"] == "ocean") is not None, "stil telefondan değişti")
L.send({"t": "cmd", "c": "style", "s": "yok"}); L.send({"t": "cmd", "c": "style", "s": eski}); say(pc(lambda x: x["style"] == eski) is not None, "stil geri alındı, bilinmeyen stil yok sayıldı")
L.send({"t": "cmd", "c": "pomo"}); say(pc(lambda x: x["pomo"]["on"] and x["pomo"]["left"] > 0) is not None, "pomodoro telefondan başladı")
L.send({"t": "cmd", "c": "pomo_stop"}); say(pc(lambda x: not x["pomo"]["on"]) is not None, "pomodoro telefondan bitti")
# 8c) sarki acma, dock uygulamalari, arama gelince muzik dursun, pil uyarisi
FT = os.environ.get("FD_FIND_TEST", "")
L.send({"t": "cmd", "c": "find", "s": "ytmusic|Buzul Yolu & x"}); time.sleep(1.5)
say(FT and os.path.exists(FT) and open(FT).read() == "https://music.youtube.com/search?q=Buzul%20Yolu%20%26%20x", "telefondan yazılan şarkı doğru adrese gitti")
if FT and os.path.exists(FT): os.remove(FT)
L.send({"t": "cmd", "c": "find", "s": "file|C:/Windows"}); time.sleep(1); say(not os.path.exists(FT), "bilinmeyen yer açılmadı")
L.send({"t": "apps_ask"}); m = L.wait("apps", 10); al = (m or {}).get("apps") or []
say(len(al) > 0 and all(a["n"] and a["i"] for a in al), "dock'taki uygulamalar simgeleriyle geldi: %s" % [a["n"] for a in al])
def media(f, t=8):
    end = time.time() + t
    while time.time() < end:
        x = L.wait("media", max(.3, end - time.time()))
        if x is None: return None
        if f(x): return x
L.send({"t": "call", "on": True, "name": "Ayşe"}); say(media(lambda x: x["playing"] is False) is not None, "arama gelince müzik durdu"); open(sys.argv[2] + "_arama.flag", "w").write("1"); time.sleep(3)
L.send({"t": "call", "on": False}); say(media(lambda x: x["playing"] is True) is not None, "görüşme bitince müzik devam etti"); time.sleep(3)
L.send({"t": "status", "bat": 19, "chg": False, "net": "wifi", "sig": 3}); open(sys.argv[2] + "_pil.flag", "w").write("1"); time.sleep(3)
import ctypes, ctypes.wintypes as wt
U = ctypes.windll.user32
def pos(): p0 = wt.POINT(); U.GetCursorPos(ctypes.byref(p0)); return p0.x, p0.y
U.SetCursorPos(300, 300); L.send({"t": "mouse", "x": 40, "y": 0}); time.sleep(1); say(pos() == (300, 300), "izin yokken telefon fareyi oynatamadı: %s" % (pos(),))
def ekran(sn):
    end = time.time() + sn; names, got = {}, {}
    while time.time() < end:
        try: m = L.recv(timeout=max(.2, end - time.time()))
        except socket.timeout: break
        if m is None: break
        t, f = m.get("t"), m.get("fid")
        if t == "file_start": names[f] = (m["name"], m["size"]); got[f] = b""
        elif t == "file_data": got[f] += base64.b64decode(m["d"])
        elif t == "file_end" and f in got: return names[f][0], names[f][1], got[f]
    return None
L.send({"t": "shot"}); say(ekran(4) is None, "izin yokken ekran görüntüsü verilmedi")
L.send({"t": "input_ask"}); say(pc(lambda x: x["input"], 10) is not None, "bilgisayarda izin verilince telefon haberdar oldu")
U.SetCursorPos(300, 300)
for _ in range(5): L.send({"t": "mouse", "x": 10, "y": 6})
time.sleep(1); x, y = pos(); say(x > 310 and y > 305, "telefon fareyi oynattı: %s" % ((x, y),))
np = subprocess.Popen(["notepad"]); time.sleep(3)
L.send({"t": "type", "text": "Merhaba ğüşıöç"}); L.send({"t": "key", "k": "back"}); time.sleep(1.5)
U.FindWindowW.restype = U.FindWindowExW.restype = wt.HWND; U.FindWindowExW.argtypes = [wt.HWND, wt.HWND, wt.LPCWSTR, wt.LPCWSTR]; U.SendMessageW.argtypes = [wt.HWND, wt.UINT, wt.WPARAM, wt.LPVOID]
nw = U.FindWindowW("Notepad", None); ed = U.FindWindowExW(nw, None, "Edit", None); buf = ctypes.create_unicode_buffer(200)
if ed: U.SendMessageW(ed, 0x0D, 200, buf)
say(buf.value == "Merhaba ğüşıö", "telefondan yazılan metin Not Defteri'ne geçti: %r" % buf.value); np.kill()
L.send({"t": "shot"}); e = ekran(20); import struct
olcu = struct.unpack(">II", e[2][16:24]) if e and e[2][:8] == b"\x89PNG\r\n\x1a\n" else None
say(e is not None and len(e[2]) == e[1] and olcu == (U.GetSystemMetrics(0), U.GetSystemMetrics(1)), "ekran görüntüsü telefona geldi: %s %s" % (e and e[0], olcu))
if e: open(sys.argv[2] + "_ekran.png", "wb").write(e[2])
L.send({"t": "watch", "on": False}); U.SetCursorPos(20, 300)

# 8d) cok uzun yazi baglantiyi koparmamali; Turkce uzun yazi eksiksiz gelmeli
def kopyala(t):
    import tkinter; r = tkinter.Tk(); r.withdraw(); r.clipboard_clear(); r.clipboard_append(t); r.update(); time.sleep(1.5); r.update(); return r
uz = "ğüşıöç" * 30000; r1 = kopyala(uz); m = L.wait("clip", 8); say(m is not None and m["text"] == uz, "180 bin harflik Türkçe yazı telefona eksiksiz geldi: %s" % len((m or {}).get("text", ""))); r1.destroy()
r1 = kopyala("\x01" * 190000); L.send({"t": "cmd", "c": "vol", "v": 0.4}); say(L.wait("media", 6) is not None, "sığmayan yazı atlandı, bağlantı kopmadı"); r1.destroy()

# 8e) surukleme ve dosya ortasinda yeni baglanti: sol tus birakilmali, yarim dosya silinmeli, yenisi gelebilmeli
sol = lambda: bool(U.GetAsyncKeyState(1) & 0x8000)
L.send({"t": "click", "b": "down"}); time.sleep(1); b1 = sol()
for i in range(9): L.send({"t": "file_start", "fid": "y%d" % i, "name": "yarim%d.bin" % i, "size": 1000}); L.send({"t": "file_data", "fid": "y%d" % i, "d": base64.b64encode(b"x" * 100).decode()})
time.sleep(1.5); y1 = len([x for x in os.listdir(K) if x.endswith(".fdpart")])
eskiL = L; L = Link(); L.hello(); time.sleep(1.5); b2 = sol(); y2 = len([x for x in os.listdir(K) if x.endswith(".fdpart")])
say(b1 and not b2, "sürüklerken bağlantı yenilendi, sol tuş bırakıldı (%s, %s)" % (b1, b2))
L.send({"t": "file_start", "fid": "n", "name": "yeni-gelen.txt", "size": 4}); L.send({"t": "file_data", "fid": "n", "d": base64.b64encode(b"yeni").decode()}); L.send({"t": "file_end", "fid": "n"}); time.sleep(2)
say(y1 == 9 and y2 == 0 and os.path.exists(os.path.join(K, "yeni-gelen.txt")), "yarım kalan %d dosya silindi (%d kaldı), yenisi geldi" % (y1, y2))
L.send({"t": "click", "b": "down"}); time.sleep(.6); b3 = sol(); L.s.close(); time.sleep(2); say(b3 and not sol(), "sürüklerken bağlantı koptu, sol tuş bırakıldı")
L = Link(); L.hello(); U.SetCursorPos(20, 300)
for i in range(3): L.send({"t": "ping"}); time.sleep(.2)

# 9) eski bir cerceveyi tekrar gondermek baglantiyi koparmali
L.send(None, raw=L.sent[3])
try:
    # yolda kalmis mesajlar olabilir: baglanti kapanana kadar oku
    gone = False; son = time.time() + 8
    while not gone and time.time() < son: gone = L.recv(timeout=max(.2, son - time.time())) is None
except (ConnectionError, OSError): gone = True
except Exception: gone = True
say(gone, "tekrar gönderilen eski çerçeve reddedildi, bağlantı kesildi")

# 10) yeniden baglanma
L2 = Link(); w = L2.hello(); say(w is not None, "kopan bağlantı yeniden kuruldu")
L2.send({"t": "status", "bat": 76, "chg": True, "net": "wifi", "sig": 3}); time.sleep(1)
open(sys.argv[2] + "_bagli.flag", "w").write("1"); time.sleep(10)

# 10b) akilli kapsul: yavas aktarim, sonra telefon sarja takiliyor
slow = os.urandom(400000)
L2.send({"t": "status", "bat": 41, "chg": False, "net": "wifi", "sig": 3})
L2.send({"t": "file_start", "fid": "s", "name": "Tatil videosu.mp4", "size": len(slow)})
for i in range(0, len(slow), 100000):
    L2.send({"t": "file_data", "fid": "s", "d": base64.b64encode(slow[i:i + 100000]).decode()})
    if i == 200000: open(sys.argv[2] + "_aktarim.flag", "w").write("1"); time.sleep(5)
L2.send({"t": "file_end", "fid": "s"}); time.sleep(8)
L2.send({"t": "status", "bat": 42, "chg": True, "net": "wifi", "sig": 3}); open(sys.argv[2] + "_sarj.flag", "w").write("1"); time.sleep(5)

# 11) ters baglanti: telefon hic baglanmaz, bilgisayar yayinla bulup kendisi baglanir (guvenlik duvari durumu)
L2.s.close()
try:
    u = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); u.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); u.bind(("0.0.0.0", 47818)); u.settimeout(20)
    t = socket.socket(); t.bind(("0.0.0.0", 0)); t.listen(1); t.settimeout(15)
    while True:
        d, who = u.recvfrom(200)
        if d.startswith(b"FDOCK2?" + PCID.encode() + b":"): break
    say(True, "bilgisayar telefonu ağda aradı")
    u.sendto(b"FDOCK2!" + PCID.encode() + b":%d" % t.getsockname()[1], who)
    c, _ = t.accept(); L3 = Link(sock=c); w = L3.hello()
    say(w and w.get("t") == "welcome", "ters bağlantı: bilgisayar telefona kendisi bağlandı")
    say(L3.wait("media") is not None, "ters bağlantıda bilgi akıyor")
    # dock'a sabitli uygulama telefondan acilsin, listede olmayan acilmasin
    ex = next((a["k"] for a in al if "xplorer" in a["n"] or "Gezgin" in a["n"]), None)
    say_n = lambda: int(ps("(New-Object -ComObject Shell.Application).Windows().Count") or 0)
    n0 = say_n(); L3.send({"t": "cmd", "c": "open", "s": "C:\\Windows"}); time.sleep(4); n1 = say_n()
    L3.send({"t": "cmd", "c": "open", "s": ex or ""}); time.sleep(6); n2 = say_n()
    say(n1 == n0 and n2 > n1, "dock uygulaması telefondan açıldı, listede olmayan açılmadı (%d, %d, %d)" % (n0, n1, n2))
    ps("(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }")
except Exception as e: say(False, "ters bağlantı: %r" % e)
out.append("SONUC: " + ("hepsi geçti" if ok_all else "hata var"))
open(sys.argv[2], "w", encoding="utf-8").write("\n".join(out))
