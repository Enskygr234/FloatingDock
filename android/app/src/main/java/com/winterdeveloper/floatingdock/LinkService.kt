package com.winterdeveloper.floatingdock

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.ServiceInfo
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.net.Uri
import android.net.wifi.WifiManager
import android.os.BatteryManager
import android.os.Build
import android.os.IBinder
import android.content.ClipboardManager
import org.json.JSONObject

/**
 * On plan servisi: bilgisayara bagli kalir, koparsa yeniden baglanir (once kayitli IP'ler, sonra ayni agda yayinla arama).
 * Kalici bildirimi "Bilgisayara bağlı" der; Android bu sayede servisi kapatmaz.
 */
class LinkService : Service() {
    companion object {
        private const val CH_LINK = "link"
        private const val CH_FILES = "files"
        private const val ID_FG = 7
        @Volatile var running: LinkService? = null
            private set

        fun start(c: Context) {
            if (!Link.paired(c)) return
            val i = Intent(c, LinkService::class.java)
            try { if (Build.VERSION.SDK_INT >= 26) c.startForegroundService(i) else c.startService(i) } catch (_: Exception) { }
        }
        fun stop(c: Context) { Link.disconnect(); c.stopService(Intent(c, LinkService::class.java)) }
        fun restart(c: Context) { Link.disconnect(); running?.wake(); start(c) }

        fun fileArrived(c: Context, name: String, uri: Uri?) {
            val nm = c.getSystemService(NotificationManager::class.java)
            channels(c)
            History.add(c, name, true, uri?.toString() ?: "")
            val open = uri?.let {
                PendingIntent.getActivity(c, name.hashCode(), Intent(Intent.ACTION_VIEW).setDataAndType(it, c.contentResolver.getType(it) ?: "*/*")
                    .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE)
            }
            val n = Notification.Builder(c, CH_FILES).setSmallIcon(android.R.drawable.stat_sys_download_done)
                .setContentTitle(L.t("Bilgisayardan dosya geldi", "File from your computer")).setContentText("$name · Download/FloatingDock")
                .setAutoCancel(true).apply { if (open != null) setContentIntent(open) }.build()
            try { nm.notify(name.hashCode(), n) } catch (_: SecurityException) { }
        }

        private fun channels(c: Context) {
            val nm = c.getSystemService(NotificationManager::class.java)
            nm.createNotificationChannel(NotificationChannel(CH_LINK, L.t("Bilgisayar bağlantısı", "Computer link"), NotificationManager.IMPORTANCE_MIN))
            nm.createNotificationChannel(NotificationChannel(CH_FILES, L.t("Gelen dosyalar", "Received files"), NotificationManager.IMPORTANCE_DEFAULT))
        }
    }

    @Volatile private var alive = false
    private var thread: Thread? = null
    private val lock = Object()
    private var lastStatus = ""

    // ---- ters baglanti: Windows guvenlik duvari telefonu engellerse bilgisayar bize baglanir ----
    private val dialedIn = java.util.concurrent.LinkedBlockingQueue<java.net.Socket>()
    private var tcp: java.net.ServerSocket? = null
    private var udp: java.net.DatagramSocket? = null
    private var multicast: WifiManager.MulticastLock? = null
    private val netCallback = object : ConnectivityManager.NetworkCallback() { override fun onAvailable(n: android.net.Network) { wake() } }

    private fun listen() {
        try {
            val t = try { java.net.ServerSocket(LinkCore.PHONE_TCP) } catch (_: Exception) { java.net.ServerSocket(0) }
            tcp = t
            Thread({
                while (!t.isClosed) {
                    val s = try { t.accept() } catch (_: Exception) { break }
                    if (Link.connected() || dialedIn.size >= 2) { try { s.close() } catch (_: Exception) { } } else { dialedIn.offer(s); wake() }
                }
            }, "fd-accept").apply { isDaemon = true; start() }
            val u = java.net.DatagramSocket(null).apply { reuseAddress = true; bind(java.net.InetSocketAddress(LinkCore.PHONE_UDP)) }
            udp = u
            Thread({
                val buf = ByteArray(128)
                while (!u.isClosed) {
                    try {
                        val p = java.net.DatagramPacket(buf, buf.size)
                        u.receive(p)
                        val id = Link.pcId(this)
                        if (Link.connected() || !LinkCore.isBeaconFor(String(buf, 0, p.length), id)) continue
                        val r = "FDOCK2!$id:${t.localPort}".toByteArray()
                        u.send(java.net.DatagramPacket(r, r.size, p.socketAddress))
                    } catch (_: Exception) { if (!u.isClosed) try { Thread.sleep(500) } catch (_: InterruptedException) { break } }
                }
            }, "fd-beacon").apply { isDaemon = true; start() }
        } catch (_: Exception) { }
        // cogu telefon Wi-Fi'da yayin paketlerini bu kilit olmadan uygulamaya vermez
        multicast = try { getSystemService(WifiManager::class.java).createMulticastLock("fdock").apply { setReferenceCounted(false) } } catch (_: Exception) { null }
        try { getSystemService(ConnectivityManager::class.java).registerDefaultNetworkCallback(netCallback) } catch (_: Exception) { }
    }

    private fun unlisten() {
        try { tcp?.close() } catch (_: Exception) { }
        try { udp?.close() } catch (_: Exception) { }
        hearBeacons(false)
        try { getSystemService(ConnectivityManager::class.java).unregisterNetworkCallback(netCallback) } catch (_: Exception) { }
        generateSequence { dialedIn.poll() }.forEach { try { it.close() } catch (_: Exception) { } }
    }

    private fun hearBeacons(on: Boolean) { try { multicast?.let { if (on) it.acquire() else if (it.isHeld) it.release() } } catch (_: Exception) { } }

    private fun fromPc() = generateSequence { dialedIn.poll() }.firstNotNullOfOrNull { Link.handshake(this, it) }

    /** Neden baglanamadigini ekranda soyle. */
    private fun explain() {
        val me = Link.localIp(this)
        val pcs = Link.hosts(this)
        val msg = when {
            me == null -> L.t("Telefon Wi-Fi'a bağlı değil.", "The phone is not on Wi-Fi.")
            pcs.isNotEmpty() && pcs.none { LinkCore.sameNet(it, me) } -> L.t("Telefon $me, bilgisayar ${pcs.first()}: farklı ağlarda görünüyorlar. Misafir Wi-Fi'ı kullanma, ikisi de aynı modemde olsun.", "Phone $me, PC ${pcs.first()}: they look like different networks. Avoid guest Wi-Fi; use the same router.")
            else -> L.t("Bilgisayara ulaşılamadı. FloatingDock açık mı?", "Couldn't reach the PC. Is FloatingDock running?")
        }
        Link.ui { Link.lastError.value = msg }
    }

    private val battery = object : BroadcastReceiver() { override fun onReceive(c: Context, i: Intent) { sendStatus(i) } }
    private val clipListener = ClipboardManager.OnPrimaryClipChangedListener {
        // Android 10+ arka planda panoyu okumaya izin vermez; bu dinleyici yalniz uygulama ondeyken calisir
        if (!Link.syncClip) return@OnPrimaryClipChangedListener
        try {
            val t = getSystemService(ClipboardManager::class.java).primaryClip?.getItemAt(0)?.coerceToText(this)?.toString()
            if (!t.isNullOrEmpty() && t != Link.lastClip) Link.sendClip(t)
        } catch (_: Exception) { }
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        Prefs.init(this)
        Link.loadPrefs(this)
        channels(this)
        running = this
        registerReceiver(battery, IntentFilter(Intent.ACTION_BATTERY_CHANGED))
        try { getSystemService(ClipboardManager::class.java).addPrimaryClipChangedListener(clipListener) } catch (_: Exception) { }
        listen()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        foreground(L.t("Bilgisayar aranıyor…", "Looking for your computer…"))
        if (!Link.paired(this)) { stopSelf(); return START_NOT_STICKY }
        if (thread?.isAlive != true) {
            alive = true
            thread = Thread({ loop() }, "fd-link").apply { isDaemon = true; start() }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        alive = false
        unlisten()
        wake()
        Link.disconnect()
        try { unregisterReceiver(battery) } catch (_: Exception) { }
        try { getSystemService(ClipboardManager::class.java).removePrimaryClipChangedListener(clipListener) } catch (_: Exception) { }
        if (running === this) running = null
        Link.ui { Link.state.value = "off"; PcWidget.refresh(this) }
        super.onDestroy()
    }

    fun wake() = synchronized(lock) { lock.notifyAll() }

    private fun foreground(text: String) {
        val open = PendingIntent.getActivity(this, 0, Intent(this, LinkActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n = Notification.Builder(this, CH_LINK).setSmallIcon(android.R.drawable.stat_sys_data_bluetooth)
            .setContentTitle("FloatingDock").setContentText(text).setContentIntent(open).setOngoing(true).build()
        try {
            if (Build.VERSION.SDK_INT >= 29) startForeground(ID_FG, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE)
            else startForeground(ID_FG, n)
        } catch (_: Exception) { }
    }

    private fun loop() {
        var wait = 2000L
        while (alive && Link.paired(this)) {
            Link.ui { Link.state.value = "connecting" }
            hearBeacons(true)
            var conn = fromPc()
            if (conn == null) for (h in Link.hosts(this)) {
                val p = Link.port(this)
                conn = Link.dial(this, h, p)
                if (conn != null) { Link.rememberHost(this, h, p); break }
                conn = fromPc(); if (conn != null) break
            }
            if (conn == null) Link.discover(this)?.let { (h, p) -> conn = Link.dial(this, h, p); if (conn != null) Link.rememberHost(this, h, p) }
            val c = conn ?: fromPc()
            if (c == null) {
                explain()
                synchronized(lock) { if (dialedIn.isEmpty() && alive) try { lock.wait(wait) } catch (_: InterruptedException) { } }
                wait = (wait * 2).coerceAtMost(30000)
                continue
            }
            wait = 2000
            hearBeacons(false)
            Link.ui { Link.state.value = "on"; Link.lastError.value = null; PcWidget.refresh(this) }
            NotifListener.instance?.resendCall()
            NotifListener.wakeUp(this)
            NotifListener.instance?.flushMissed()
            foreground(L.t("Bağlı: ", "Connected: ") + Link.savedName(this))
            lastStatus = ""
            registerReceiver(null, IntentFilter(Intent.ACTION_BATTERY_CHANGED))?.let { sendStatus(it) }
            val pinger = Thread { while (Link.connected()) { try { Thread.sleep(15000) } catch (_: InterruptedException) { break }; Link.send(JSONObject().put("t", "ping")) } }.apply { isDaemon = true; start() }
            try {
                var last = 0L
                while (alive) {
                    val b = LinkCore.readFrame(c.second, Link.session ?: break) ?: break
                    val m = JSONObject(String(b))
                    val q = m.optLong("q")
                    if (q <= last) break // eski cerceve tekrar gonderilmis: baglantiyi kes
                    last = q
                    handle(m)
                }
            } catch (_: Exception) { }
            pinger.interrupt()
            Link.disconnect()
            Link.abort(this)
            Link.ui { Link.state.value = "connecting"; Link.media.value = null; Link.pc.value = null; PcWidget.refresh(this) }
            foreground(L.t("Bilgisayar aranıyor…", "Looking for your computer…"))
        }
        Link.ui { Link.state.value = "off" }
    }

    private fun handle(m: JSONObject) {
        when (m.optString("t")) {
            "media" -> {
                val v = PcMedia(m.optString("title"), m.optString("artist"), m.optBoolean("playing"), m.optString("source"),
                    m.optDouble("vol", -1.0).toFloat(), m.optBoolean("muted"), m.optBoolean("lockpin"))
                Link.ui {
                    Link.media.value = v
                    if (m.has("style")) { Prefs.lastStyle = m.optString("style", "classic"); Prefs.lastEyes = m.optString("eyes", "robot"); Prefs.faceName = m.optString("face") }
                    PcWidget.refresh(this)
                }
            }
            "pc" -> { val v = parsePc(m); Link.ui { Link.pc.value = v; Prefs.lastStyle = v.style } }
            "apps" -> { val v = parseApps(m); Link.ui { Link.apps.value = v } }
            "clip" -> if (Link.syncClip) Link.setClipboard(this, m.optString("text"))
            "file_start", "file_data", "file_end", "file_abort" -> Link.onFile(this, m)
            "reply" -> {
                val key = m.optString("key")
                val ok = m.optString("text").isNotBlank() && NotifListener.instance?.reply(key, m.optString("text").take(2000)) == true
                Link.send(JSONObject().put("t", "reply_ok").put("key", key).put("ok", ok))
            }
            "ring" -> Finder.start(this)
            "ring_stop" -> Finder.stop(this)
        }
    }

    /** Bildirim izni ya da dinleyici degisti: bilgisayar da bilsin. */
    fun healthChanged() {
        // Android ayari dinleyiciyi kapattiktan biraz sonra yazar: bir de 2 sn sonra bak
        for (ms in longArrayOf(0, 2000)) android.os.Handler(android.os.Looper.getMainLooper()).postDelayed({ if (alive && Link.connected()) try { registerReceiver(null, IntentFilter(Intent.ACTION_BATTERY_CHANGED))?.let { sendStatus(it) } } catch (_: Exception) { } }, ms)
    }

    private fun sendStatus(i: Intent) {
        NotifListener.wakeUp(this)
        val level = i.getIntExtra(BatteryManager.EXTRA_LEVEL, -1)
        val scale = i.getIntExtra(BatteryManager.EXTRA_SCALE, 100)
        val pct = if (level >= 0 && scale > 0) level * 100 / scale else -1
        val chg = i.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0) != 0
        var net = ""; var sig = -1
        try {
            val cm = getSystemService(ConnectivityManager::class.java)
            val caps = cm.getNetworkCapabilities(cm.activeNetwork)
            if (caps?.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) == true) {
                net = "wifi"
                @Suppress("DEPRECATION")
                val rssi = getSystemService(WifiManager::class.java).connectionInfo.rssi
                @Suppress("DEPRECATION")
                sig = WifiManager.calculateSignalLevel(rssi, 5)
            } else if (caps?.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR) == true) net = "mobile"
        } catch (_: Exception) { }
        val nl = if (Link.sendNotifs) NotifListener.health(this) else "kapali"
        val key = "$pct|$chg|$net|$sig|$nl"
        if (key == lastStatus) return
        lastStatus = key
        Link.send(JSONObject().put("t", "status").put("bat", pct).put("chg", chg).put("net", net).put("sig", sig).put("nl", nl))
    }
}

/** Telefon acilinca baglantiyi baslat. */
class BootReceiver : BroadcastReceiver() {
    override fun onReceive(c: Context, i: Intent) {
        if (i.action == Intent.ACTION_BOOT_COMPLETED || i.action == Intent.ACTION_MY_PACKAGE_REPLACED) LinkService.start(c)
    }
}
