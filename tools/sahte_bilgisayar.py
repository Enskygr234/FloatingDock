"""Sahte bilgisayar: sanal telefondaki gercek FloatingDock uygulamasini eslestirir ve baglantiyi dener (CI, adb gerekir)."""
import base64, hashlib, hmac, json, os, socket, struct, subprocess, sys, time
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
PKG = sys.argv[1]; CLS = "com.winterdeveloper.floatingdock"; KEY = os.urandom(32); ID = "0a1b2c3d"; AAD = b"FD1"; bad = 0

def say(ok, m):
    global bad; bad += not ok; print("TEST " + ("TAMAM " if ok else "HATA  ") + m, flush=True)
def sh(*a, t=20):
    try: return subprocess.run(["adb", "shell", *a], capture_output=True, text=True, timeout=t, stdin=subprocess.DEVNULL).stdout.strip()
    except subprocess.TimeoutExpired: print("TEST uyari: adb komutu takildi:", " ".join(a)[:80], flush=True); return ""
def shot(n):
    with open("cikti/%s.png" % n, "wb") as f: f.write(subprocess.run(["adb", "exec-out", "screencap", "-p"], capture_output=True, timeout=30).stdout)

class Conn:
    def __init__(s, sock):
        s.s = sock; s.q = 0; s.rq = 0; s.key = KEY; s.s.settimeout(15)
        h = s.recv(); assert h["t"] == "hello" and h["id"] == ID, h
        s.dev = h["dev"]; n = os.urandom(16); s.send({"t": "welcome", "v": 1, "name": "TEST-PC", "nonce": base64.b64encode(n).decode()})
        s.key = hmac.new(KEY, b"FD1-session" + base64.b64decode(h["nonce"]) + n, hashlib.sha256).digest()
    def send(s, m):
        s.q += 1; m["q"] = s.q; n = os.urandom(12); c = AESGCM(s.key).encrypt(n, json.dumps(m).encode(), AAD)
        s.s.sendall(struct.pack(">I", 12 + len(c)) + n + c)
    def ex(s, n):
        b = b""
        while len(b) < n:
            c = s.s.recv(n - len(b))
            if not c: raise ConnectionError("baglanti kapandi")
            b += c
        return b
    def recv(s):
        b = s.ex(struct.unpack(">I", s.ex(4))[0]); m = json.loads(AESGCM(s.key).decrypt(b[:12], b[12:], AAD)); assert m["q"] > s.rq; s.rq = m["q"]; return m
    def wait(s, f, t=12):
        end = time.time() + t
        while time.time() < end:
            s.s.settimeout(max(.2, end - time.time()))
            try: m = s.recv()
            except socket.timeout: return None
            if f(m): return m

srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); srv.bind(("0.0.0.0", 47820)); srv.listen(5); srv.settimeout(40)
sh("pm", "grant", PKG, "android.permission.POST_NOTIFICATIONS")
sh("cmd", "notification", "allow_listener", "%s/%s.NotifListener" % (PKG, CLS))
uri = "fdock://pair?v=1&h=10.0.2.2&p=47820&k=%s&id=%s&n=TEST-PC" % (base64.urlsafe_b64encode(KEY).decode().rstrip("="), ID)
def pair(): return sh("am start -a android.intent.action.VIEW -d '%s' %s" % (uri, PKG))
try:
    print("TEST", pair().replace("\n", " ")[:200])
    c = Conn(srv.accept()[0]); say(True, "telefon QR bilgisiyle baglandi: " + c.dev)
    say(c.wait(lambda m: m["t"] == "status") is not None, "pil bilgisi geldi")
    c.send({"t": "media", "title": "Buzul Yolu", "artist": "Kuzey Isigi", "playing": True, "source": "Spotify", "vol": 0.4, "muted": False, "lockpin": True})
    for lv in (42, 41, 40):
        sh("dumpsys", "battery", "set", "level", str(lv)); say(c.wait(lambda m: m["t"] == "status" and m["bat"] == lv) is not None, "pil %%%d oldu, baglanti kopmadi" % lv)
    sh("cmd notification post -t Merhaba fdtest 'Aksam gorusuruz'")
    m = c.wait(lambda m: m["t"] == "notif"); say(m is not None and "Merhaba" in m["title"], "telefon bildirimi bilgisayara geldi: %s" % (m and m["title"]))
    say(m is not None and m.get("reply") is False, "cevap dugmesi olmayan bildirim 'cevaplanamaz' diye geldi")
    # v2.2: mesaja bilgisayardan cevap (WhatsApp gibi "Cevapla" dugmeli sahte uygulama)
    sh("am start -n com.fd.yardimci/.Gonder")
    m = c.wait(lambda m: m["t"] == "notif" and m.get("title") == "Ayşe")
    say(m is not None and m.get("reply") is True and m.get("key"), "cevaplanabilen mesaj anahtariyla geldi")
    if m:
        c.send({"t": "reply", "key": m["key"], "text": "Tamam, 8'de oradayim"})
        r = c.wait(lambda x: x["t"] == "reply_ok"); say(r is not None and r.get("ok") is True, "telefon cevabi gonderdi")
        got = ""
        for _ in range(10):
            time.sleep(1); got = sh("logcat -d -s YARDIMCI ActivityManager:W BroadcastQueue:W")
            if "CEVAP Tamam, 8'de oradayim" in got: break
        say("CEVAP Tamam, 8'de oradayim" in got, "mesaj uygulamasina cevap ulasti" + ("" if "CEVAP" in got else " | " + got[-300:].replace("\n", " ")))
        c.send({"t": "reply", "key": "yok-boyle-bir-bildirim", "text": "x"})
        r = c.wait(lambda x: x["t"] == "reply_ok"); say(r is not None and r.get("ok") is False, "kapanmis bildirime cevap 'gonderilemedi' dondu")
    # v2.2: telefonumu bul
    sh("cmd", "audio", "set-ringer-mode", "SILENT")
    c.send({"t": "ring"}); r = c.wait(lambda x: x["t"] == "ring_state")
    say(r is not None and r.get("on") is True, "telefon sessizdeyken caldi")
    time.sleep(1.5); shot("bul-caliyor")
    say("Bilgisayarın seni arıyor" in sh("dumpsys notification --noredact") or "find" in sh("dumpsys notification"), "\"Buldum\" bildirimi cikti")
    c.send({"t": "ring_stop"}); r = c.wait(lambda x: x["t"] == "ring_state")
    say(r is not None and r.get("on") is False, "bilgisayardan susturuldu")
    sh("cmd", "audio", "set-ringer-mode", "NORMAL")
    d = os.urandom(400000); c.send({"t": "file_start", "fid": "z", "name": "deneme.bin", "size": len(d)})
    for i in range(0, len(d), 196608): c.send({"t": "file_data", "fid": "z", "d": base64.b64encode(d[i:i + 196608]).decode()})
    c.send({"t": "file_end", "fid": "z"}); time.sleep(4)
    say(hashlib.sha256(d).hexdigest() in sh("sha256sum", "/sdcard/Download/FloatingDock/deneme.bin"), "bilgisayardan gonderilen dosya telefona eksiksiz geldi")
    shot("bagli")
    c.send({"t": "ping"}); say(c.wait(lambda m: m["t"] == "ping", 20) is not None, "baglanti 15 sn sonra da acik")
    c.s.close(); c = Conn(srv.accept()[0]); say(True, "kopunca kendiliginden yeniden baglandi")
    # ters baglanti: bilgisayar disaridan baglanti kabul etmiyor (guvenlik duvari)
    srv.close(); c.s.close(); time.sleep(6); shot("araniyor")
    subprocess.run(["adb", "forward", "tcp:47831", "tcp:47830"], check=True, capture_output=True)
    r = sh("(echo -n 'FDOCK2?%s:47820'; sleep 2) | timeout 4 nc -u 127.0.0.1 47818" % ID); say(r == "FDOCK2!%s:47830" % ID, "telefon bilgisayarin aramasina cevap verdi: %r" % r)
    c = Conn(socket.create_connection(("127.0.0.1", 47831), 10)); say(c.wait(lambda m: m["t"] == "status") is not None, "ters baglanti: bilgisayar telefona baglandi, bilgi akiyor")
except Exception as e: say(False, repr(e)); shot("hata")
print("TEST SONUC:", "hepsi gecti" if not bad else "%d hata" % bad)
