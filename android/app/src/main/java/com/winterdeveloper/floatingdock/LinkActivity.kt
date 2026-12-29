package com.winterdeveloper.floatingdock

import android.Manifest
import android.app.Activity
import android.content.ClipboardManager
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.service.quicksettings.TileService
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import com.journeyapps.barcodescanner.CaptureActivity

/**
 * "Bilgisayar" ekrani: eslesme (QR), baglanti durumu, bilgisayarin muzigi ve sesi, dosya / pano gonderme.
 * Paylas menusunden gelen dosya ve yazilari da bu ekran bilgisayara gonderir; fdock://pair baglantisi eslestirir.
 */
class LinkActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Prefs.init(this)
        Link.loadPrefs(this)
        enableEdgeToEdge()
        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED)
            requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 1)
        LinkService.start(this)
        handle(intent)
        setContent { FdTheme { LinkTheme { LinkScreen() } } }
    }

    override fun onNewIntent(intent: Intent) { super.onNewIntent(intent); handle(intent) }

    private fun handle(i: Intent?) {
        i ?: return
        setIntent(Intent()) // ekran donunce ayni istek yeniden islenmesin
        when (i.action) {
            Intent.ACTION_VIEW -> i.dataString?.let { askPair(it) }
            Intent.ACTION_SEND, Intent.ACTION_SEND_MULTIPLE -> {
                if (!Link.connected()) { toast(this, L.t("Bilgisayara bağlı değil", "Not connected to your computer")); return }
                val text = i.getStringExtra(Intent.EXTRA_TEXT)
                @Suppress("DEPRECATION")
                val uris = if (i.action == Intent.ACTION_SEND_MULTIPLE) i.getParcelableArrayListExtra<Uri>(Intent.EXTRA_STREAM) ?: arrayListOf()
                           else listOfNotNull(i.getParcelableExtra<Uri>(Intent.EXTRA_STREAM))
                if (uris.isNotEmpty()) { Link.sendFiles(this, uris); toast(this, L.t("Bilgisayara gönderiliyor", "Sending to your computer")) }
                else if (!text.isNullOrEmpty()) Thread { val ok = Link.sendClip(text); Link.ui { toast(this, if (ok) L.t("Bilgisayarın panosuna kopyalandı", "Copied to your computer") else L.t("Gönderilemedi", "Couldn't send")) } }.start()
            }
        }
    }

    /** Baglanti disaridan geldi (kamera uygulamasi, bir site ya da mesaj): kullanici onaylamadan eslesme degismesin. */
    private fun askPair(uri: String) {
        val p = LinkCore.parsePair(uri)
        if (p == null) { toast(this, L.t("Bu bir FloatingDock eşleşme kodu değil", "Not a FloatingDock pairing code")); return }
        val old = if (Link.paired(this)) Link.savedName(this) else null
        android.app.AlertDialog.Builder(this)
            .setTitle(L.t("${p.name} ile eşleşilsin mi?", "Pair with ${p.name}?"))
            .setMessage(L.t("Yalnız kendi bilgisayarının ekranındaki kodu okuttuysan onayla. Eşleşen bilgisayar bildirimlerini ve kopyaladıklarını görür.", "Only accept if you scanned the code on your own computer. A paired computer can see your notifications and clipboard.") +
                if (old != null) "\n\n" + L.t("Şimdiki bağlantın kalkar: $old", "This replaces: $old") else "")
            .setPositiveButton(L.t("Eşleştir", "Pair")) { _, _ -> pairWith(this, uri) }
            .setNegativeButton(L.t("Vazgeç", "Cancel"), null)
            .show()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        // uygulama ondeyken pano okunabilir: telefonda kopyalanani bilgisayara gecir
        if (hasFocus && Link.syncClip && Link.connected()) sendClipboardOnce(this)
    }
}

/** QR okuyucu: dik ekran. */
class ScanActivity : CaptureActivity()

fun toast(a: android.content.Context, s: String) = Toast.makeText(a, s, Toast.LENGTH_SHORT).show()

fun pairWith(a: Activity, uri: String) {
    if (Link.pair(a, uri)) toast(a, L.t("Eşleşti: ", "Paired: ") + Link.pcName.value)
    else toast(a, L.t("Bu bir FloatingDock eşleşme kodu değil", "Not a FloatingDock pairing code"))
}

/** Panodaki yaziyi bilgisayara bir kez gonderir (yalniz on planda calisir). */
fun sendClipboardOnce(a: Activity, force: Boolean = false): Boolean {
    val t = try { a.getSystemService(ClipboardManager::class.java).primaryClip?.getItemAt(0)?.coerceToText(a)?.toString() } catch (_: Exception) { null }
    if (t.isNullOrEmpty() || (!force && t == Link.lastClip)) return false
    Thread { Link.sendClip(t) }.start()
    return true
}

/** Hizli ayarlar dugmesi: panodaki yaziyi bilgisayara gonderir (Android panoyu yalniz on plandaki uygulamaya okutur). */
class ClipTileService : TileService() {
    override fun onClick() {
        super.onClick()
        val i = Intent(this, ClipActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        if (Build.VERSION.SDK_INT >= 34) startActivityAndCollapse(android.app.PendingIntent.getActivity(this, 0, i, android.app.PendingIntent.FLAG_IMMUTABLE))
        else @Suppress("DEPRECATION") startActivityAndCollapse(i)
    }
}

/** Gorunmez ekran: odak alinca panoyu okur, gonderir ve kapanir. */
class ClipActivity : Activity() {
    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (!hasFocus) return
        Prefs.init(this)
        val msg = when {
            !Link.connected() -> L.t("Bilgisayara bağlı değil", "Not connected to your computer")
            sendClipboardOnce(this, true) -> L.t("Pano bilgisayara gönderildi", "Clipboard sent to your PC")
            else -> L.t("Panoda yazı yok", "Clipboard is empty")
        }
        toast(this, msg)
        finish()
    }
}
