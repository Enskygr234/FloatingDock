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
        s.dev = h["dev"]; n = os.urandom(16); s.send({"t": "welcome", "v": 1, "name": "TEST-PC", "f": ["pc", "style", "pomo", "power", "input", "apps", "find", "call", "shot"], "nonce": base64.b64encode(n).decode()})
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

srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); srv.bind(("0.0.0.0", 47820)); srv.listen(5); srv.settimeout(90)
sh("pm", "grant", PKG, "android.permission.POST_NOTIFICATIONS")
sh("cmd", "notification", "allow_listener", "%s/%s.NotifListener" % (PKG, CLS))
uri = "fdock://pair?v=1&h=10.0.2.2&p=47820&k=%s&id=%s&n=TEST-PC" % (base64.urlsafe_b64encode(KEY).decode().rstrip("="), ID)
import re
def tap(*names, t=8, kay=False):
    """Ekranda bu yazilardan (Turkce / Ingilizce) birini bulup dokunur."""
    end = time.time() + (t + 14 if kay else t); n0 = 0
    while time.time() < end:
        n0 += 1
        if c is not None: c.send({"t": "ping"})
        if kay and n0 > 1: sh("input swipe 300 420 300 230 300"); time.sleep(.5)
        x = sh("uiautomator dump /sdcard/u.xml >/dev/null 2>&1; cat /sdcard/u.xml")
        for n in names:
            m = re.search(r'(?:text|content-desc)="%s"[^>]*bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"' % re.escape(n), x)
            if m: a, b, c2, d = map(int, m.groups()); sh("input", "tap", str((a + c2) // 2), str((b + d) // 2)); return (a, b, c2, d)
        time.sleep(.4)
    say(False, "ekranda bulunamadi: %s" % (names,)); return None
STYLES = [["classic", "Klasik"], ["snow", "Kar Cam"], ["neon", "Neon Çizgi"], ["sakura", "Sakura"], ["night", "Yıldızlı Gece"], ["aurora", "Kuzey Işıkları"], ["ocean", "Okyanus"], ["sunset", "Gün Batımı"], ["autumn", "Sonbahar"], ["terminal", "Terminal"], ["newyear", "Yılbaşı"]]
def pc(style="aurora", inp=False, pomo=None, hot=False, heavy="Google Chrome", hp=18, cpu=24, wear=""):
    return {"t": "pc", "cpu": cpu, "ram": 58, "ramu": 9.3, "ramt": 16, "temp": 91 if hot else 52, "heavy": heavy, "hp": hp, "hot": hot, "style": style, "styles": STYLES, "eyes": "robot", "wear": wear, "input": inp, "pomo": pomo or {"on": False, "rest": False, "round": 0, "left": 0, "total": 0, "paused": False, "today": 2, "work": 25}}
c = None
def pair(ok=True):
    r = sh("am start -a android.intent.action.VIEW -d '%s' %s" % (uri, PKG)); time.sleep(2); shot("eslesme-soru" if ok else "eslesme-vazgec")
    tap(*(("Eşleştir", "Pair", "EŞLEŞTİR", "PAIR") if ok else ("Vazgeç", "Cancel", "VAZGEÇ", "CANCEL")), t=25); return r
try:
    pair(False); srv.settimeout(6)
    try: srv.accept(); say(False, "vazgecince eslesmedi")
    except socket.timeout: say(True, "vazgecince eslesmedi")
    srv.settimeout(90)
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
    G = "am start -n com.fd.yardimci/.Gonder --es is "
    sh(G + "grup --es metin Naber"); m = c.wait(lambda m: m["t"] == "notif", 8); say(m is not None and m["title"] == "grup" and m["text"] == "Naber" and m.get("reply") is True, "WhatsApp gibi sessiz tek bildirim geldi: %s" % (m and [m["title"], m["text"], m.get("reply")]))
    sh(G + "grup --es metin Naber"); m = c.wait(lambda m: m["t"] == "notif", 5); say(m is None, "ayni mesaj iki kez gelmedi")
    sh(G + "grup --es metin Yeni --el saat 3000"); m = c.wait(lambda m: m["t"] == "notif", 8); say(m is not None and m["text"] == "Yeni", "ayni sohbette yeni mesaj geldi")
    sh(G + "sustur"); m = c.wait(lambda m: m["t"] == "notif", 5); say(m is None, "susturulan sohbet gelmedi" + ("" if m is None else ": %s | %s" % (m["title"], m["text"])))
    sh(G + "ozet --es metin Tek"); m = c.wait(lambda m: m["t"] == "notif", 8); say(m is not None and m["text"] == "Tek", "yalniz ozet gonderen uygulama da geldi")
    # baglanti kopukken gelen mesaj baglaninca gelsin
    c.s.close(); time.sleep(1); sh(G + "grup --es metin Kopukken --el saat 9000"); c = Conn(srv.accept()[0]); m = c.wait(lambda m: m["t"] == "notif", 10); say(m is not None and m["text"] == "Kopukken", "kopukken gelen mesaj baglaninca geldi: %r" % (m and m["text"]))
    # bildirim izni kapaninca bilgisayar da telefon da soylesin, acilinca duzelsin
    L = "%s/%s.NotifListener" % (PKG, CLS); sh("am start -n %s/%s.LinkActivity" % (PKG, CLS)); time.sleep(2)
    sh("cmd", "notification", "disallow_listener", L); m = c.wait(lambda m: m["t"] == "status" and m.get("nl") == "izin", 15); say(m is not None, "izin kapandi haberi geldi")
    sh("input keyevent HOME"); time.sleep(1); sh("am start -n %s/%s.LinkActivity" % (PKG, CLS)); time.sleep(3); shot("bildirim-izni")
    sh("cmd", "notification", "allow_listener", L); m = c.wait(lambda m: m["t"] == "status" and m.get("nl") == "ok", 20); say(m is not None, "izin acilinca duzeldi")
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
    # v2.2 yeni ekran: durum, stiller, pomodoro, kumanda, dosyalar, ayarlar
    sh("cmd", "locale", "set-app-locales", PKG, "--user", "0", "--locales", "tr-TR"); time.sleep(1)
    sh("am start -n %s/%s.LinkActivity" % (PKG, CLS)); time.sleep(3)
    for _ in range(6): c.send({"t": "ping"}); c.wait(lambda m: m["t"] == "watch", 2)
    media = {"t": "media", "title": "Buzul Yolu", "artist": "Kuzey Işığı", "playing": True, "source": "Spotify", "vol": 0.4, "muted": False, "lockpin": True}
    c.send(dict(media)); c.send(pc()); time.sleep(2); shot("ana-aurora")
    c.send(dict(media, playing=False))
    for st in ("sakura", "ocean", "sunset", "autumn", "terminal", "snow", "night", "newyear", "neon", "classic"): c.send(pc(st)); time.sleep(1.4); shot("ana-" + st)
    # v2.2: havaya gore kiyafet, dogum gunu, isim
    for st, w in (("classic", "rain"), ("snow", "cold"), ("ocean", "sun"), ("sakura", "party")): c.send(pc(st, wear=w)); time.sleep(1.4); shot("ana-kiyafet-" + w)
    # sarki acma, uygulama acma
    import zlib, struct
    def png(r, g, b):
        raw = b"".join(b"\0" + bytes((r, g, b, 255)) * 48 for _ in range(48)); k = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
        return base64.b64encode(b"\x89PNG\r\n\x1a\n" + k(b"IHDR", struct.pack(">IIBBBBB", 48, 48, 8, 6, 0, 0, 0)) + k(b"IDAT", zlib.compress(raw)) + k(b"IEND", b"")).decode()
    c.send({"t": "apps", "apps": [{"k": "chrome", "n": "Chrome", "i": png(66, 133, 244)}, {"k": "spotify", "n": "Spotify", "i": png(30, 215, 96)}, {"k": "not", "n": "Not Defteri", "i": ""}]})
    c.send(pc("night")); time.sleep(1)
    tap("Bilgisayarda çalınacak şarkı", "Song to play on your PC", kay=True); sh("input text yildiz"); time.sleep(.8); shot("ana-sarki"); sh("input keyevent 4"); time.sleep(.8)
    tap("YT Music", kay=True); m = c.wait(lambda m: m["t"] == "cmd" and m["c"] == "find", 5); say(m is not None and m["s"] == "ytmusic|yildiz", "sarki bilgisayara gitti: %r" % (m and m.get("s")))
    tap("Chrome", kay=True); m = c.wait(lambda m: m["t"] == "cmd" and m["c"] == "open", 5); say(m is not None and m["s"] == "chrome", "uygulama bilgisayarda acildi: %r" % (m and m.get("s"))); shot("ana-uygulamalar")
    # arama: calinca haber gider, bitince yine
    sh("am start -n com.fd.yardimci/.Gonder --es is arama"); m = c.wait(lambda m: m["t"] == "call", 8); say(m is not None and m["on"] is True and m["name"] == "Ayşe", "arama basladi haberi gitti: %r" % (m,))
    time.sleep(1); sh("am start -n com.fd.yardimci/.Gonder --es is bitti"); m = c.wait(lambda m: m["t"] == "call", 8); say(m is not None and m["on"] is False, "arama bitti haberi gitti")
    sh("am start -n %s/%s.LinkActivity" % (PKG, CLS)); time.sleep(2)
    c.send(pc("sunset", hot=True, hp=71, cpu=96)); time.sleep(1.5); shot("ana-terli")
    c.send(pc("sakura", pomo={"on": True, "rest": False, "round": 2, "left": 1122, "total": 1500, "paused": False, "today": 3, "work": 25})); time.sleep(1.5); shot("ana-odak")
    c.send(pc("ocean")); time.sleep(1); sh("input swipe 160 440 160 60 300"); time.sleep(1); shot("ana-alt")
    tap("Başla", "Start", kay=True); say(c.wait(lambda m: m["t"] == "cmd" and m["c"] == "pomo", 6) is not None, "pomodoro telefondan baslatildi")
    tap("Kapat", "Shut down", kay=True); say(c.wait(lambda m: m["t"] == "cmd" and m["c"] == "shutdown", 2) is None, "kapatma tek dokunusla gitmedi")
    tap("Emin misin?", "Sure?", t=3); say(c.wait(lambda m: m["t"] == "cmd" and m["c"] == "shutdown", 5) is not None, "ikinci dokunusla kapatma gitti")
    tap("30 saniye sonra kapanıyor. Vazgeç", "Shutting down in 30 s. Cancel"); say(c.wait(lambda m: m["t"] == "cmd" and m["c"] == "shutdown_cancel", 5) is not None, "kapatmadan vazgecildi")
    tap("Kumanda", "Remote"); time.sleep(1); shot("kumanda-izin")
    tap("İzin iste", "Ask for permission"); say(c.wait(lambda m: m["t"] == "input_ask", 5) is not None, "fare / klavye izni istendi")
    c.send(pc("ocean", inp=True)); time.sleep(1.5); shot("kumanda-fare")
    b = tap("Dokunmatik yüzey", "Touchpad"); say(c.wait(lambda m: m["t"] == "click" and m["b"] == "left", 5) is not None, "dokunus sol tik oldu")
    if b:
        x, y = (b[0] + b[2]) // 2, (b[1] + b[3]) // 2; sh("input swipe %d %d %d %d 250" % (x - 90, y, x + 90, y)); tx = 0; end = time.time() + 5
        while time.time() < end:
            m = c.wait(lambda m: m["t"] == "mouse", 1.5)
            if m is None: break
            tx += m["x"]
        say(tx > 40, "parmak kaydirinca fare saga gitti: %d" % tx)
        sh("input swipe %d %d %d %d 900" % (x, y, x, y)); say(c.wait(lambda m: m["t"] == "click" and m["b"] == "down", 5) is not None and c.wait(lambda m: m["t"] == "click" and m["b"] == "up", 5) is not None, "basili tutma: surukleme basladi ve bitti")
    tap("Klavye", "Keyboard"); time.sleep(.6); tap("Bilgisayara yazılacak metin", "Text for your PC"); sh("input text merhaba"); time.sleep(1); shot("kumanda-klavye")
    tap("Yaz", "Type"); m = c.wait(lambda m: m["t"] == "type", 5); say(m is not None and m["text"] == "merhaba", "yazi bilgisayara gitti: %r" % (m and m["text"]))
    sh("input keyevent 4"); time.sleep(1); tap("Enter"); say(c.wait(lambda m: m["t"] == "key" and m["k"] == "enter", 5) is not None, "Enter tusu gitti")
    tap("Ekran görüntüsü", "Screenshot", kay=True); say(c.wait(lambda m: m["t"] == "shot", 5) is not None, "ekran goruntusu istendi"); time.sleep(.5); shot("kumanda-ekran")
    tap("Sunum", "Slides"); time.sleep(.6); shot("kumanda-sunum"); tap("İleri", "Next"); say(c.wait(lambda m: m["t"] == "key" and m["k"] == "right", 5) is not None, "sunumda ileri gitti")
    tap("Ayarlar", "Settings"); time.sleep(1); shot("ayarlar"); tap("Kar Cam"); m = c.wait(lambda m: m["t"] == "cmd" and m["c"] == "style", 5); say(m is not None and m["s"] == "snow", "stil telefondan secildi: %r" % (m and m.get("s")))
    # ana ekran widget'i: ayarlardaki canli ornek gercek widget'in kendisidir
    c.send(dict(media, style="aurora", eyes="robot", face="Duman")); time.sleep(1.5)
    tap("Bilgisayarı kilitle", "Lock the PC", kay=True); say(c.wait(lambda m: m["t"] == "cmd" and m["c"] == "lock", 6) is not None, "widget'tan kilitlendi"); shot("ayarlar-widget")
    tap("Hangi uygulamalar?", "Which apps?", kay=True); time.sleep(1); shot("ayarlar-uygulamalar")
    d = os.urandom(400000); c.send({"t": "file_start", "fid": "z", "name": "deneme.bin", "size": len(d)})
    for i in range(0, len(d), 196608): c.send({"t": "file_data", "fid": "z", "d": base64.b64encode(d[i:i + 196608]).decode()})
    c.send({"t": "file_end", "fid": "z"}); time.sleep(4)
    say(hashlib.sha256(d).hexdigest() in sh("sha256sum", "/sdcard/Download/FloatingDock/deneme.bin"), "bilgisayardan gonderilen dosya telefona eksiksiz geldi")
    sh("input keyevent 3"); time.sleep(1); sh("am start -n %s/%s.LinkActivity" % (PKG, CLS)); time.sleep(1.5); tap("Dosyalar", "Files"); time.sleep(1); shot("dosyalar"); tap("Ana", "Home"); time.sleep(1); shot("bagli")
    c.send({"t": "ping"}); say(c.wait(lambda m: m["t"] == "ping", 20) is not None, "baglanti 15 sn sonra da acik")
    c.s.close(); c = Conn(srv.accept()[0]); say(True, "kopunca kendiliginden yeniden baglandi")
    # ters baglanti: bilgisayar disaridan baglanti kabul etmiyor (guvenlik duvari)
    srv.close(); c.s.close(); time.sleep(6); shot("araniyor")
    subprocess.run(["adb", "forward", "tcp:47831", "tcp:47830"], check=True, capture_output=True)
    r = sh("(echo -n 'FDOCK2?%s:47820'; sleep 2) | timeout 4 nc -u 127.0.0.1 47818" % ID); say(r == "FDOCK2!%s:47830" % ID, "telefon bilgisayarin aramasina cevap verdi: %r" % r)
    c = Conn(socket.create_connection(("127.0.0.1", 47831), 10)); say(c.wait(lambda m: m["t"] == "status") is not None, "ters baglanti: bilgisayar telefona baglandi, bilgi akiyor")
except Exception as e: say(False, repr(e)); shot("hata")
print("TEST SONUC:", "hepsi gecti" if not bad else "%d hata" % bad)
