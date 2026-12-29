package com.winterdeveloper.floatingdock

import android.content.ClipData
import android.content.ClipboardManager
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.Environment
import android.os.Handler
import android.os.Looper
import android.provider.MediaStore
import android.provider.OpenableColumns
import android.util.Base64
import androidx.compose.runtime.mutableStateOf
import org.json.JSONObject
import java.io.DataInputStream
import java.io.File
import java.io.OutputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Socket
import java.util.concurrent.atomic.AtomicLong

/** Bilgisayarda calan muzik ve ses (uzaktan kumanda ekrani). */
data class PcMedia(val title: String, val artist: String, val playing: Boolean, val source: String, val volume: Float, val muted: Boolean, val lockPin: Boolean)

/**
 * Bilgisayarla baglanti: eslesme bilgisi, durum (Compose okur) ve gonderme.
 * Baglanti dongusu LinkService'te (on plan servisi) calisir; burada yalniz paylasilan durum ve yardimcilar var.
 */
object Link {
    val state = mutableStateOf("off") // "off" | "connecting" | "on"
    val pcName = mutableStateOf("")
    val media = mutableStateOf<PcMedia?>(null)
    /** (ad, gelen mi, 0..1) */
    val transfer = mutableStateOf<Triple<String, Boolean, Float>?>(null)
    val lastError = mutableStateOf<String?>(null)
    val pc = mutableStateOf<PcInfo?>(null)
    val apps = mutableStateOf<List<PcApp>>(emptyList())
    /** Bilgisayarin bildirdigi yetenekler (2.1'de bos). */
    val features = mutableStateOf<Set<String>>(emptySet())
    fun can(f: String) = features.value.contains(f)

    private val main = Handler(Looper.getMainLooper())
    fun ui(f: () -> Unit) = main.post(f)

    // ---------------- eslesme (SharedPreferences) ----------------
    private fun sp(c: Context) = c.applicationContext.getSharedPreferences("link", Context.MODE_PRIVATE)
    fun paired(c: Context) = sp(c).getString("key", null) != null
    fun key(c: Context): ByteArray? = sp(c).getString("key", null)?.let { Base64.decode(it, Base64.NO_WRAP) }
    fun pcId(c: Context) = sp(c).getString("id", "") ?: ""
    fun hosts(c: Context) = (sp(c).getString("hosts", "") ?: "").split(',').filter { it.isNotBlank() }
    fun port(c: Context) = sp(c).getInt("port", LinkCore.PORT)
    fun savedName(c: Context) = sp(c).getString("name", "") ?: ""
    var sendNotifs: Boolean = true
    var syncClip: Boolean = true

    fun loadPrefs(c: Context) { sendNotifs = sp(c).getBoolean("notifs", true); syncClip = sp(c).getBoolean("clip", true); pcName.value = savedName(c) }
    fun setNotifs(c: Context, v: Boolean) { sendNotifs = v; sp(c).edit().putBoolean("notifs", v).apply() }
    fun setClip(c: Context, v: Boolean) { syncClip = v; sp(c).edit().putBoolean("clip", v).apply() }

    fun rememberHost(c: Context, ip: String, port: Int) {
        val l = (listOf(ip) + hosts(c)).distinct().take(4)
        sp(c).edit().putString("hosts", l.joinToString(",")).putInt("port", port).apply()
    }

    /** QR'daki baglantiyla eslesir ve servisi baslatir. */
    fun pair(c: Context, uri: String): Boolean {
        val p = LinkCore.parsePair(uri) ?: return false
        sp(c).edit().putString("key", Base64.encodeToString(p.key, Base64.NO_WRAP)).putString("id", p.id)
            .putString("hosts", p.hosts.joinToString(",")).putInt("port", p.port).putString("name", p.name).apply()
        pcName.value = p.name
        lastError.value = null
        Prefs.version.intValue++
        LinkService.restart(c)
        return true
    }

    fun unpair(c: Context) {
        sp(c).edit().clear().apply()
        LinkService.stop(c)
        state.value = "off"; pcName.value = ""; media.value = null; pc.value = null; apps.value = emptyList(); features.value = emptySet()
    }

    // ---------------- baglanti (LinkService kullanir) ----------------
    @Volatile var socket: Socket? = null
    @Volatile var session: ByteArray? = null
    private val seq = AtomicLong(0)
    private val writeLock = Any()
    private val sender = java.util.concurrent.Executors.newSingleThreadExecutor()

    fun connected() = session != null && socket != null

    /** Bilgisayara mesaj; bagli degilse false. Her is parcacigindan cagrilabilir. */
    fun send(m: JSONObject): Boolean {
        // Android ana is parcaciginda ag yazmayi yasaklar (NetworkOnMainThreadException baglantiyi koparirdi): sirayla arka planda yaz
        if (Looper.myLooper() == Looper.getMainLooper()) {
            if (!connected()) return false
            sender.execute { send(m) }
            return true
        }
        val s = socket ?: return false
        val k = session ?: return false
        return try {
            synchronized(writeLock) {
                m.put("q", seq.incrementAndGet())
                val b = m.toString().toByteArray()
                // cok uzun yazi: bilgisayar bu boyu kabul etmez, baglantiyi koparma
                if (b.size + 28 > LinkCore.MAX_FRAME) false else { LinkCore.writeFrame(s.getOutputStream(), k, b); true }
            }
        } catch (_: Exception) { try { s.close() } catch (_: Exception) { }; false }
    }

    /** Baglanti Wi-Fi / Ethernet uzerinden gitsin: internetsiz Wi-Fi'da Android mobil veriye kayabiliyor. */
    private fun lan(c: Context): android.net.Network? = try {
        val cm = c.getSystemService(android.net.ConnectivityManager::class.java)
        @Suppress("DEPRECATION")
        cm.allNetworks.firstOrNull {
            val n = cm.getNetworkCapabilities(it)
            n != null && !n.hasTransport(android.net.NetworkCapabilities.TRANSPORT_VPN) &&
                (n.hasTransport(android.net.NetworkCapabilities.TRANSPORT_WIFI) || n.hasTransport(android.net.NetworkCapabilities.TRANSPORT_ETHERNET))
        }
    } catch (_: Exception) { null }

    /** Telefonun yerel agdaki IPv4 adresi (yoksa null). */
    fun localIp(c: Context): String? = try {
        val cm = c.getSystemService(android.net.ConnectivityManager::class.java)
        lan(c)?.let { cm.getLinkProperties(it) }?.linkAddresses?.map { it.address }?.filterIsInstance<java.net.Inet4Address>()?.firstOrNull()?.hostAddress
    } catch (_: Exception) { null }

    /** Bilgisayara baglanir ve el sikisir; basarisizsa null. */
    fun dial(c: Context, host: String, port: Int): Pair<Socket, DataInputStream>? {
        val s = Socket()
        try { try { lan(c)?.bindSocket(s) } catch (_: Exception) { }; s.connect(InetSocketAddress(host, port), 1500) }
        catch (_: Exception) { try { s.close() } catch (_: Exception) { }; return null }
        return handshake(c, s)
    }

    /** Acik baglantida el sikisma (baglantiyi kim kurmus olursa olsun ilk sozu telefon soyler). */
    fun handshake(c: Context, s: Socket): Pair<Socket, DataInputStream>? {
        val key = key(c) ?: return null
        try {
            s.tcpNoDelay = true
            s.soTimeout = 8000
            val input = DataInputStream(s.getInputStream().buffered())
            val nonce = LinkCore.random(16)
            seq.set(0)
            val hello = JSONObject().put("t", "hello").put("v", LinkCore.VERSION).put("id", pcId(c))
                .put("dev", deviceName()).put("f", org.json.JSONArray(listOf("reply", "ring"))).put("nonce", Base64.encodeToString(nonce, Base64.NO_WRAP)).put("q", seq.incrementAndGet())
            LinkCore.writeFrame(s.getOutputStream(), key, hello.toString().toByteArray())
            val w = JSONObject(String(LinkCore.readFrame(input, key) ?: throw Exception("cevap yok")))
            if (w.optString("t") != "welcome") throw Exception("el sıkışma")
            val pcNonce = Base64.decode(w.getString("nonce"), Base64.NO_WRAP)
            session = LinkCore.derive(key, nonce, pcNonce)
            socket = s
            val f = w.optJSONArray("f")
            val fs = if (f == null) emptySet() else (0 until f.length()).map { f.optString(it) }.toSet()
            ui { pcName.value = w.optString("name", pcName.value); features.value = fs; if (fs.isEmpty()) pc.value = null }
            sp(c).edit().putString("name", w.optString("name")).apply()
            s.soTimeout = 45000
            return s to input
        } catch (e: Exception) {
            try { s.close() } catch (_: Exception) { }
            return null
        }
    }

    fun disconnect() {
        session = null
        try { socket?.close() } catch (_: Exception) { }
        socket = null
    }

    /** Ayni agda bilgisayari bul: "FDOCK1?id" yayini, "FDOCK1!id:port" cevabi. */
    fun discover(c: Context): Pair<String, Int>? {
        val id = pcId(c)
        return try {
            DatagramSocket().use { u ->
                u.broadcast = true
                try { lan(c)?.bindSocket(u) } catch (_: Exception) { }
                u.soTimeout = 1500
                val msg = ("FDOCK1?$id").toByteArray()
                u.send(DatagramPacket(msg, msg.size, InetAddress.getByName("255.255.255.255"), LinkCore.DISCOVERY_PORT))
                val buf = ByteArray(128)
                val p = DatagramPacket(buf, buf.size)
                u.receive(p)
                val r = String(buf, 0, p.length)
                if (!r.startsWith("FDOCK1!$id:")) null else p.address.hostAddress!! to r.substringAfterLast(':').toInt()
            }
        } catch (_: Exception) { null }
    }

    fun deviceName(): String {
        val m = Build.MODEL ?: "Android"
        val b = Build.MANUFACTURER ?: ""
        return (if (m.startsWith(b, true)) m else "${b.replaceFirstChar { it.uppercase() }} $m").take(40)
    }

    // ---------------- komutlar ----------------
    fun cmd(c: String, v: Double? = null) = send(JSONObject().put("t", "cmd").put("c", c).apply { if (v != null) put("v", v) })

    fun cmdS(c: String, s: String) = send(JSONObject().put("t", "cmd").put("c", c).put("s", s))
    fun watch(on: Boolean) = send(JSONObject().put("t", "watch").put("on", on))
    fun mouse(x: Int, y: Int) = send(JSONObject().put("t", "mouse").put("x", x).put("y", y))
    fun scroll(d: Int) = send(JSONObject().put("t", "scroll").put("d", d))
    fun click(b: String) = send(JSONObject().put("t", "click").put("b", b))
    fun type(s: String) = send(JSONObject().put("t", "type").put("text", s))
    fun shot() = send(JSONObject().put("t", "shot"))
    fun key(k: String) = send(JSONObject().put("t", "key").put("k", k))

    @Volatile var lastClip: String? = null

    fun sendClip(text: String): Boolean { lastClip = text; return send(JSONObject().put("t", "clip").put("text", text)) }

    /** Paylas menusunden ya da secici ile gelen dosyalari gonderir (arka planda). */
    fun sendFiles(c: Context, uris: List<Uri>) {
        Thread {
            for (u in uris) {
                var open: String? = null
                try {
                    var name = "dosya"; var size = -1L
                    c.contentResolver.query(u, null, null, null, null)?.use { cur ->
                        if (cur.moveToFirst()) {
                            cur.getColumnIndex(OpenableColumns.DISPLAY_NAME).takeIf { it >= 0 }?.let { name = cur.getString(it) ?: name }
                            cur.getColumnIndex(OpenableColumns.SIZE).takeIf { it >= 0 }?.let { if (!cur.isNull(it)) size = cur.getLong(it) }
                        }
                    }
                    val fid = LinkCore.random(6).joinToString("") { "%02x".format(it) }
                    if (!send(JSONObject().put("t", "file_start").put("fid", fid).put("name", name).put("size", size.coerceAtLeast(0)))) break
                    open = fid
                    var sent = 0L
                    c.contentResolver.openInputStream(u)?.use { ins ->
                        val buf = ByteArray(LinkCore.CHUNK)
                        while (true) {
                            val n = ins.read(buf); if (n <= 0) break
                            if (!send(JSONObject().put("t", "file_data").put("fid", fid).put("d", Base64.encodeToString(buf, 0, n, Base64.NO_WRAP)))) throw Exception("kesildi")
                            sent += n
                            val pr = if (size > 0) sent.toFloat() / size else 0f
                            ui { transfer.value = Triple(name, false, pr) }
                        }
                    }
                    if (send(JSONObject().put("t", "file_end").put("fid", fid))) History.add(c, name, false, "")
                } catch (_: Exception) {
                    // okunamayan dosya (buluttaki fotograf gibi): bilgisayarda yarim kalmasin, siradakine gec
                    open?.let { send(JSONObject().put("t", "file_abort").put("fid", it)) }
                    if (!connected()) break
                }
            }
            ui { transfer.value = null }
        }.start()
    }

    // ---------------- gelen dosyalar ----------------
    private class Incoming(val name: String, val size: Long, val out: OutputStream, val uri: Uri?, val file: File?) { var got = 0L }
    private val incoming = HashMap<String, Incoming>()

    fun onFile(c: Context, m: JSONObject) {
        val fid = m.optString("fid")
        when (m.optString("t")) {
            "file_start" -> {
                if (incoming.size > 8) return
                val name = LinkCore.safeName(m.optString("name"))
                val size = m.optLong("size")
                if (Build.VERSION.SDK_INT >= 29) {
                    val v = ContentValues().apply {
                        put(MediaStore.Downloads.DISPLAY_NAME, name)
                        put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/FloatingDock")
                        put(MediaStore.Downloads.IS_PENDING, 1)
                    }
                    val uri = c.contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, v) ?: return
                    incoming[fid] = Incoming(name, size, c.contentResolver.openOutputStream(uri)!!, uri, null)
                } else {
                    val dir = File(c.getExternalFilesDir(Environment.DIRECTORY_DOWNLOADS), "FloatingDock").apply { mkdirs() }
                    val f = File(dir, name)
                    incoming[fid] = Incoming(name, size, f.outputStream(), null, f)
                }
                ui { transfer.value = Triple(name, true, 0f) }
            }
            "file_data" -> {
                val f = incoming[fid] ?: return
                val d = Base64.decode(m.optString("d"), Base64.NO_WRAP)
                f.got += d.size
                if (f.size > 0 && f.got > f.size) { abort(c, fid); return }
                f.out.write(d)
                ui { transfer.value = Triple(f.name, true, if (f.size > 0) f.got.toFloat() / f.size else 0f) }
            }
            "file_abort" -> abort(c, fid)
            "file_end" -> {
                val f = incoming.remove(fid) ?: return
                f.out.close()
                if (f.size > 0 && f.got != f.size) { f.uri?.let { c.contentResolver.delete(it, null, null) }; f.file?.delete(); ui { transfer.value = null }; return }
                if (f.uri != null) c.contentResolver.update(f.uri, ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }, null, null)
                ui { transfer.value = null }
                LinkService.fileArrived(c, f.name, f.uri ?: f.file?.let { Uri.fromFile(it) })
            }
        }
    }

    fun abort(c: Context, fid: String? = null) {
        val keys = if (fid != null) listOf(fid) else incoming.keys.toList()
        for (k in keys) {
            val f = incoming.remove(k) ?: continue
            try { f.out.close() } catch (_: Exception) { }
            f.uri?.let { try { c.contentResolver.delete(it, null, null) } catch (_: Exception) { } }
            f.file?.delete()
        }
        ui { transfer.value = null }
    }

    // ---------------- pano ----------------
    fun setClipboard(c: Context, text: String) {
        lastClip = text
        ui {
            try {
                val cm = c.getSystemService(ClipboardManager::class.java)
                cm.setPrimaryClip(ClipData.newPlainText("FloatingDock", text))
            } catch (_: Exception) { }
        }
    }

    fun openApp(c: Context) = c.startActivity(Intent(c, LinkActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
}
