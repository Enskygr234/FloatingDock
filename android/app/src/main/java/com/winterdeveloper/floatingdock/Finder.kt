package com.winterdeveloper.floatingdock

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.media.AudioAttributes
import android.media.AudioManager
import android.media.MediaPlayer
import android.media.RingtoneManager
import android.media.ToneGenerator
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.VibrationEffect
import android.os.Vibrator
import org.json.JSONObject

/**
 * "Telefonumu bul": bilgisayar isteyince telefon, sessizde olsa bile alarm sesiyle en yuksek seviyede calar.
 * Bildirimdeki "Buldum" ya da bilgisayardaki dugme susturur; 60 saniye sonra kendiliginden susar. Ses duzeyi eski haline doner.
 */
object Finder {
    private const val CH = "find"
    private const val ID = 9
    private val main = Handler(Looper.getMainLooper())
    private var player: MediaPlayer? = null
    private var tone: ToneGenerator? = null
    private var oldVolume = -1
    @Volatile var on = false
        private set

    fun start(c: Context) = main.post { begin(c.applicationContext) }
    fun stop(c: Context) = main.post { end(c.applicationContext) }

    private val beep = object : Runnable {
        override fun run() {
            if (!on) return
            try { tone?.startTone(ToneGenerator.TONE_CDMA_ALERT_CALL_GUARD, 900) } catch (_: Exception) { }
            main.postDelayed(this, 1200)
        }
    }
    private var autoStop: Runnable? = null

    private fun begin(c: Context) {
        if (on) return
        on = true
        val am = c.getSystemService(AudioManager::class.java)
        try {
            oldVolume = am.getStreamVolume(AudioManager.STREAM_ALARM)
            am.setStreamVolume(AudioManager.STREAM_ALARM, am.getStreamMaxVolume(AudioManager.STREAM_ALARM), 0)
        } catch (_: Exception) { oldVolume = -1 } // tam sessiz "rahatsiz etme" ayari engelleyebilir
        val uri = RingtoneManager.getDefaultUri(RingtoneManager.TYPE_ALARM) ?: RingtoneManager.getDefaultUri(RingtoneManager.TYPE_RINGTONE)
        player = try {
            MediaPlayer().apply {
                setAudioAttributes(AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_ALARM).setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION).build())
                setDataSource(c, uri!!)
                isLooping = true
                prepare()
                start()
            }
        } catch (_: Exception) { null }
        if (player == null) {
            // alarm sesi yoksa (bazi telefonlarda bos): kendi bip sesimiz
            tone = try { ToneGenerator(AudioManager.STREAM_ALARM, 100) } catch (_: Exception) { null }
            main.post(beep)
        }
        try {
            val v = c.getSystemService(Vibrator::class.java)
            val pattern = longArrayOf(0, 700, 500)
            if (Build.VERSION.SDK_INT >= 26) v.vibrate(VibrationEffect.createWaveform(pattern, 0), AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_ALARM).build())
        } catch (_: Exception) { }
        notify(c)
        autoStop = Runnable { end(c) }.also { main.postDelayed(it, 60_000) }
        Link.send(JSONObject().put("t", "ring_state").put("on", true))
    }

    private fun end(c: Context) {
        if (!on) return
        on = false
        autoStop?.let { main.removeCallbacks(it) }
        main.removeCallbacks(beep)
        try { player?.stop(); player?.release() } catch (_: Exception) { }
        player = null
        try { tone?.release() } catch (_: Exception) { }
        tone = null
        try { c.getSystemService(Vibrator::class.java).cancel() } catch (_: Exception) { }
        if (oldVolume >= 0) try { c.getSystemService(AudioManager::class.java).setStreamVolume(AudioManager.STREAM_ALARM, oldVolume, 0) } catch (_: Exception) { }
        oldVolume = -1
        try { c.getSystemService(NotificationManager::class.java).cancel(ID) } catch (_: Exception) { }
        Link.send(JSONObject().put("t", "ring_state").put("on", false))
    }

    private fun notify(c: Context) {
        val nm = c.getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(CH, L.t("Telefonumu bul", "Find my phone"), NotificationManager.IMPORTANCE_HIGH).apply { setSound(null, null); enableVibration(false) })
        val stop = PendingIntent.getBroadcast(c, 0, Intent(c, FindStop::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n = Notification.Builder(c, CH).setSmallIcon(android.R.drawable.ic_lock_silent_mode_off)
            .setContentTitle(L.t("Bilgisayarın seni arıyor", "Your computer is looking for you"))
            .setContentText(L.t("Susturmak için dokun", "Tap to silence"))
            .setContentIntent(stop).setDeleteIntent(stop).setOngoing(true).setCategory(Notification.CATEGORY_ALARM)
            .addAction(Notification.Action.Builder(null, L.t("Buldum", "Found it"), stop).build())
            .build()
        try { nm.notify(ID, n) } catch (_: SecurityException) { }
    }
}

/** Bildirimdeki "Buldum". */
class FindStop : BroadcastReceiver() {
    override fun onReceive(c: Context, i: Intent) { Finder.stop(c) }
}
