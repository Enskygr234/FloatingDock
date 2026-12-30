package com.winterdeveloper.floatingdock

import android.app.Notification
import android.app.NotificationManager
import android.content.ComponentName
import android.content.Context
import android.graphics.PixelFormat
import android.media.MediaMetadata
import android.media.session.MediaController
import android.media.session.MediaSessionManager
import android.media.session.PlaybackState
import android.os.Build
import android.provider.Settings
import android.service.notification.NotificationListenerService
import android.service.notification.StatusBarNotification
import android.view.Gravity
import android.view.WindowManager
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.ComposeView
import androidx.core.graphics.drawable.toBitmap
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import androidx.lifecycle.setViewTreeLifecycleOwner
import androidx.savedstate.SavedStateRegistry
import androidx.savedstate.SavedStateRegistryController
import androidx.savedstate.SavedStateRegistryOwner
import androidx.savedstate.setViewTreeSavedStateRegistryOwner

/**
 * Bildirim dinleyicisi: gelen bildirimleri ve calan muzigi adaya iletir.
 * Ada penceresi de burada yasar, cunku sistem bu servisi surekli acik tutar.
 */
class NotifListener : NotificationListenerService(), LifecycleOwner, SavedStateRegistryOwner {
    companion object {
        var instance: NotifListener? = null
            private set
        /** Android dinleyiciyi gercekten bagladi mi? Izin acik olsa da pil tasarrufu ya da guncelleme sonrasi uyuyakalabilir. */
        @Volatile var live = false
            private set
        private var kicked = 0L

        /** "ok" | "izin" (kullanici acmali) | "uyuyor" (biz uyandirmayi deneriz) */
        fun health(c: Context) = if (!hasAccess(c)) "izin" else if (live) "ok" else "uyuyor"

        /** Izin var ama dinleyici bagli degilse yeniden baglanmasini iste; olmazsa servisi kapatip ac. */
        fun wakeUp(c: Context) {
            if (live || !hasAccess(c)) return
            val app = c.applicationContext; val me = ComponentName(app, NotifListener::class.java)
            try { requestRebind(me) } catch (_: Exception) { }
            val now = System.currentTimeMillis()
            if (now - kicked < 10 * 60000) return
            kicked = now
            android.os.Handler(android.os.Looper.getMainLooper()).postDelayed({
                if (!live && hasAccess(app)) try {
                    val pm = app.packageManager
                    pm.setComponentEnabledSetting(me, android.content.pm.PackageManager.COMPONENT_ENABLED_STATE_DISABLED, android.content.pm.PackageManager.DONT_KILL_APP)
                    pm.setComponentEnabledSetting(me, android.content.pm.PackageManager.COMPONENT_ENABLED_STATE_ENABLED, android.content.pm.PackageManager.DONT_KILL_APP)
                } catch (_: Exception) { }
            }, 8000)
        }

        /** Bildirim erisimi verilmis mi? */
        fun hasAccess(c: Context): Boolean {
            val flat = Settings.Secure.getString(c.contentResolver, "enabled_notification_listeners") ?: return false
            return flat.split(':').any { ComponentName.unflattenFromString(it)?.packageName == c.packageName }
        }

        /** Mesaj uygulamasinin "Cevapla" dugmesi (serbest yazi alan). */
        fun replyAction(n: Notification): Notification.Action? =
            n.actions?.firstOrNull { a -> a.actionIntent != null && a.remoteInputs?.any { it.allowFreeFormInput } == true }
    }

    /** Bilgisayardan yazilan cevabi, bildirimin kendi "Cevapla" dugmesiyle gonderir. */
    fun reply(key: String, text: String): Boolean {
        val sbn = try { activeNotifications?.firstOrNull { it.key == key } } catch (_: Exception) { null } ?: return false
        val a = replyAction(sbn.notification) ?: return false
        val inputs = a.remoteInputs.filter { it.allowFreeFormInput }.toTypedArray()
        val results = android.os.Bundle().apply { inputs.forEach { putCharSequence(it.resultKey, text) } }
        val intent = android.content.Intent()
        android.app.RemoteInput.addResultsToIntent(inputs, intent, results)
        if (Build.VERSION.SDK_INT >= 28) android.app.RemoteInput.setResultsSource(intent, android.app.RemoteInput.SOURCE_FREE_FORM_INPUT)
        return try {
            replied[key] = System.currentTimeMillis()
            a.actionIntent.send(this, 0, intent)
            true
        } catch (_: Exception) { false }
    }

    /** Cevaptan sonra uygulama bildirimi "Sen: ..." diye gunceller: bunu bilgisayara yeni mesaj gibi gonderme. */
    private val replied = java.util.concurrent.ConcurrentHashMap<String, Long>()

    private val lifecycleRegistry = LifecycleRegistry(this)
    private val savedState = SavedStateRegistryController.create(this)
    override val lifecycle: Lifecycle get() = lifecycleRegistry
    override val savedStateRegistry: SavedStateRegistry get() = savedState.savedStateRegistry

    private var view: ComposeView? = null
    private var connected = false
    private var sessions: MediaSessionManager? = null
    private var current: MediaController? = null
    private val me by lazy { ComponentName(this, NotifListener::class.java) }

    private val sessionsChanged = MediaSessionManager.OnActiveSessionsChangedListener { pick(it) }
    private val mediaCallback = object : MediaController.Callback() {
        override fun onPlaybackStateChanged(state: PlaybackState?) { publish() }
        override fun onMetadataChanged(metadata: MediaMetadata?) { publish() }
        override fun onSessionDestroyed() {
            current = null
            pick(try { sessions?.getActiveSessions(me) } catch (_: SecurityException) { null })
        }
    }

    override fun onCreate() {
        super.onCreate()
        Prefs.init(this)
        savedState.performRestore(null)
        lifecycleRegistry.currentState = Lifecycle.State.CREATED
        instance = this
    }

    override fun onListenerConnected() {
        connected = true; live = true
        Link.ui { Prefs.version.intValue++ }
        LinkService.running?.healthChanged()
        lifecycleRegistry.currentState = Lifecycle.State.RESUMED
        try {
            val msm = getSystemService(MediaSessionManager::class.java)
            sessions = msm
            msm.addOnActiveSessionsChangedListener(sessionsChanged, me)
            pick(msm.getActiveSessions(me))
        } catch (_: SecurityException) { }
        refreshWindow()
    }

    override fun onListenerDisconnected() {
        connected = false; live = false
        Link.ui { Prefs.version.intValue++ }
        LinkService.running?.healthChanged()
        try { requestRebind(me) } catch (_: Exception) { }
        try { sessions?.removeOnActiveSessionsChangedListener(sessionsChanged) } catch (_: Exception) { }
        removeWindow()
    }

    override fun onDestroy() {
        removeWindow()
        current?.unregisterCallback(mediaCallback)
        lifecycleRegistry.currentState = Lifecycle.State.DESTROYED
        if (instance === this) { instance = null; live = false }
        super.onDestroy()
    }

    // ---------------- ada penceresi ----------------

    /** Ayar ya da izin degisince cagrilir: adayi ac / kapat. */
    fun refreshWindow() {
        val want = connected && Prefs.island && Settings.canDrawOverlays(this)
        if (want && view == null) addWindow() else if (!want && view != null) removeWindow()
    }

    private fun addWindow() {
        try {
            val wm = getSystemService(WindowManager::class.java)
            val lp = WindowManager.LayoutParams(
                WindowManager.LayoutParams.WRAP_CONTENT,
                WindowManager.LayoutParams.WRAP_CONTENT,
                WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
                WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL or
                    WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,
                PixelFormat.TRANSLUCENT
            )
            lp.gravity = Gravity.TOP or Gravity.CENTER_HORIZONTAL
            // durum cubugunun hemen altinda (uygulama ustu pencereler durum cubugunun ustune cikamaz)
            lp.y = statusBarHeight() + (2 * resources.displayMetrics.density).toInt()
            if (Build.VERSION.SDK_INT >= 28) lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            val v = ComposeView(this)
            v.setViewTreeLifecycleOwner(this)
            v.setViewTreeSavedStateRegistryOwner(this)
            v.setContent { FdTheme { Island() } }
            wm.addView(v, lp)
            view = v
        } catch (_: Exception) {
            view = null
        }
    }

    private fun removeWindow() {
        val v = view ?: return
        view = null
        try { getSystemService(WindowManager::class.java).removeView(v) } catch (_: Exception) { }
    }

    private fun statusBarHeight(): Int {
        val id = resources.getIdentifier("status_bar_height", "dimen", "android")
        return if (id > 0) resources.getDimensionPixelSize(id) else 0
    }

    // ---------------- muzik ----------------

    private fun pick(list: List<MediaController>?) {
        val next = list?.firstOrNull { it.playbackState?.state == PlaybackState.STATE_PLAYING } ?: list?.firstOrNull()
        if (next?.sessionToken != current?.sessionToken) {
            current?.unregisterCallback(mediaCallback)
            current = next
            next?.registerCallback(mediaCallback)
        }
        publish()
    }

    private fun publish() {
        val c = current
        IslandState.controller = c
        val md = c?.metadata
        val title = md?.getString(MediaMetadata.METADATA_KEY_TITLE) ?: md?.description?.title?.toString()
        if (c == null || title.isNullOrBlank()) { IslandState.setMedia(null); return }
        val artist = md?.getString(MediaMetadata.METADATA_KEY_ARTIST) ?: md?.description?.subtitle?.toString() ?: ""
        val art = md?.getBitmap(MediaMetadata.METADATA_KEY_ALBUM_ART) ?: md?.getBitmap(MediaMetadata.METADATA_KEY_ART) ?: md?.description?.iconBitmap
        val playing = c.playbackState?.state == PlaybackState.STATE_PLAYING
        IslandState.setMedia(MediaNow(title, artist, art?.asImageBitmap(), playing, appLabel(c.packageName)))
    }

    // ---------------- bildirimler ----------------

    override fun onNotificationPosted(sbn: StatusBarNotification) {
        if (sbn.packageName == packageName) return
        // telefon ya da WhatsApp aramasi: calarken ve gorusurken bildirimi "arama" turundedir (ek izin gerekmez)
        if (sbn.notification.category == Notification.CATEGORY_CALL && calls.add(sbn.key) && calls.size == 1) { caller = sbn.notification.extras.getCharSequence(Notification.EXTRA_TITLE)?.toString()?.trim() ?: ""; sendCall(true) }
        forwardToPc(sbn)
        if (!Prefs.islandNotifications) return
        val n = sbn.notification
        if (sbn.isOngoing || (n.flags and Notification.FLAG_GROUP_SUMMARY) != 0) return
        if (n.extras.containsKey(Notification.EXTRA_MEDIA_SESSION)) return
        // sessiz bildirimler ve rahatsiz etme modunda engellenenler gosterilmez
        try {
            val r = Ranking()
            if (currentRanking.getRanking(sbn.key, r)) {
                if (r.importance < NotificationManager.IMPORTANCE_DEFAULT || !r.matchesInterruptionFilter()) return
            }
        } catch (_: Exception) { }
        val title = n.extras.getCharSequence(Notification.EXTRA_TITLE)?.toString()?.trim()
        if (title.isNullOrEmpty()) return
        val text = (n.extras.getCharSequence(Notification.EXTRA_BIG_TEXT) ?: n.extras.getCharSequence(Notification.EXTRA_TEXT))?.toString()?.trim() ?: ""
        val icon = try { packageManager.getApplicationIcon(sbn.packageName).toBitmap(96, 96).asImageBitmap() } catch (_: Exception) { null }
        IslandState.show(Note(appLabel(sbn.packageName), title, text.replace('\n', ' '), icon, n.contentIntent))
    }

    private val calls = java.util.Collections.synchronizedSet(HashSet<String>())
    private var caller = ""
    private fun sendCall(on: Boolean) {
        if (Prefs.callPause && Link.can("call")) Link.send(org.json.JSONObject().put("t", "call").put("on", on).put("name", if (on && Link.sendNotifs) caller.take(60) else ""))
    }
    /** Baglanti gorusme surerken kurulduysa bilgisayar da bilsin. */
    fun resendCall() { if (calls.isNotEmpty()) Link.ui { sendCall(true) } }
    override fun onNotificationRemoved(sbn: StatusBarNotification) { if (calls.remove(sbn.key) && calls.isEmpty()) sendCall(false) }

    private val main = android.os.Handler(android.os.Looper.getMainLooper())
    /** Gonderilenler: uygulamalar (orn. WhatsApp) her yeni mesajda eskileri de yeniden bildirir, ayni mesaj iki kez gitmesin. */
    private val sent = object : LinkedHashMap<String, String>() { override fun removeEldestEntry(e: MutableMap.MutableEntry<String, String>?) = size > 80 }
    /** Baglanti yokken gelenler: 10 dakika icinde baglanirsak ve bildirim hala duruyorsa gonderilir. */
    private val missed = java.util.Collections.synchronizedSet(LinkedHashSet<String>())
    fun flushMissed() {
        main.post {
            val keys = synchronized(missed) { missed.toList().also { missed.clear() } }
            if (keys.isEmpty()) return@post
            val old = System.currentTimeMillis() - 10 * 60000
            try { activeNotifications?.filter { it.key in keys && it.postTime > old }?.sortedBy { it.postTime }?.takeLast(5)?.forEach { forwardToPc(it) } } catch (_: Exception) { }
        }
    }

    private fun loud(sbn: StatusBarNotification): Boolean = try {
        val r = Ranking()
        !currentRanking.getRanking(sbn.key, r) || r.importance >= NotificationManager.IMPORTANCE_DEFAULT
    } catch (_: Exception) { true }
    private fun isSummary(sbn: StatusBarNotification) = (sbn.notification.flags and Notification.FLAG_GROUP_SUMMARY) != 0
    private fun isMessage(n: Notification) = n.category == Notification.CATEGORY_MESSAGE || n.extras.containsKey(Notification.EXTRA_MESSAGES) || replyAction(n) != null
    private fun group(sbn: StatusBarNotification) = try { activeNotifications?.filter { it.key != sbn.key && it.packageName == sbn.packageName && it.groupKey == sbn.groupKey } ?: emptyList() } catch (_: Exception) { emptyList() }

    /** Bilgisayara bagliysa bildirimi oraya da gonder (sessiz / suren / grup ozeti olanlar haric). */
    private fun forwardToPc(sbn: StatusBarNotification) {
        if (!Link.sendNotifs) return
        val n = sbn.notification
        if (sbn.isOngoing || n.extras.containsKey(Notification.EXTRA_MEDIA_SESSION)) return
        val summary = isSummary(sbn)
        if (!summary && loud(sbn)) { sendToPc(sbn); return }
        // Mesaj uygulamalari sesi grubun ozetine, yaziyi "sessiz" tek bildirime koyabilir; tersi de olur (yalniz ozet).
        // Ikisi pes pese geldigi icin biraz bekleyip gruba bakariz. Susturulan sohbette ozet de sessizdir: gonderilmez.
        if (summary && !loud(sbn) || !isMessage(n)) return
        main.postDelayed({
            val others = group(sbn)
            if (if (summary) others.none { !isSummary(it) } else others.any { isSummary(it) && loud(it) }) sendToPc(sbn)
        }, 900)
    }

    private fun sendToPc(sbn: StatusBarNotification) {
        val n = sbn.notification
        val title = n.extras.getCharSequence(Notification.EXTRA_TITLE)?.toString()?.trim()
        if (title.isNullOrEmpty()) return
        // sohbet bildiriminde en son mesaj: "2 yeni mesaj" yerine mesajin kendisi
        @Suppress("DEPRECATION")
        val last = try { n.extras.getParcelableArray(Notification.EXTRA_MESSAGES)?.lastOrNull() as? android.os.Bundle } catch (_: Exception) { null }
        val text = (last?.getCharSequence("text")?.takeIf { it.isNotBlank() } ?: n.extras.getCharSequence(Notification.EXTRA_BIG_TEXT) ?: n.extras.getCharSequence(Notification.EXTRA_TEXT))?.toString()?.trim() ?: ""
        val pkg = sbn.packageName
        NotifApps.seen(this, pkg, appLabel(pkg))
        if (NotifApps.muted(this, pkg)) return
        if ((replied[sbn.key] ?: 0L) > System.currentTimeMillis() - 6000) return
        if (!Link.connected()) { missed.add(sbn.key); return }
        val mark = title + "|" + text + "|" + (last?.getLong("time") ?: n.`when`)
        synchronized(sent) { if (sent[sbn.key] == mark) return; sent[sbn.key] = mark }
        val key = sbn.key
        val canReply = replyAction(n) != null
        Thread {
            val icon = try {
                val bmp = packageManager.getApplicationIcon(pkg).toBitmap(64, 64)
                val out = java.io.ByteArrayOutputStream()
                bmp.compress(android.graphics.Bitmap.CompressFormat.PNG, 100, out)
                android.util.Base64.encodeToString(out.toByteArray(), android.util.Base64.NO_WRAP)
            } catch (_: Exception) { "" }
            Link.send(org.json.JSONObject().put("t", "notif").put("pkg", pkg).put("app", appLabel(pkg)).put("title", title.take(200)).put("text", text.take(600)).put("icon", icon).put("key", key).put("reply", canReply))
        }.start()
    }

    private fun appLabel(pkg: String): String = try {
        packageManager.getApplicationLabel(packageManager.getApplicationInfo(pkg, 0)).toString()
    } catch (_: Exception) { pkg }
}
