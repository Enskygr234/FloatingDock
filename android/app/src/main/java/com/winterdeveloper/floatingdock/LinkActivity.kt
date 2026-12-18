package com.winterdeveloper.floatingdock

import android.Manifest
import android.app.Activity
import android.content.ClipboardManager
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.service.quicksettings.TileService
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.journeyapps.barcodescanner.CaptureActivity
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions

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
        setContent { FdTheme { LinkScreen { finish() } } }
    }

    override fun onNewIntent(intent: Intent) { super.onNewIntent(intent); handle(intent) }

    private fun handle(i: Intent?) {
        i ?: return
        when (i.action) {
            Intent.ACTION_VIEW -> i.dataString?.let { pairWith(this, it) }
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

@Composable
fun LinkScreen(onBack: () -> Unit) {
    val p = LocalPalette.current
    val ctx = LocalContext.current
    val act = ctx as Activity
    Prefs.version.intValue
    val state by Link.state
    val media by Link.media
    val transfer by Link.transfer
    val error by Link.lastError
    val paired = Link.paired(ctx)
    var notifs by remember { mutableStateOf(Link.sendNotifs) }
    var clip by remember { mutableStateOf(Link.syncClip) }
    var confirm by remember { mutableStateOf(false) }
    val pick = rememberLauncherForActivityResult(ActivityResultContracts.GetMultipleContents()) { if (it.isNotEmpty()) Link.sendFiles(ctx, it) }

    val scanner = rememberLauncherForActivityResult(ScanContract()) { r -> r.contents?.let { pairWith(act, it) } }

    fun scan() {
        scanner.launch(ScanOptions().setDesiredBarcodeFormats(ScanOptions.QR_CODE).setCaptureActivity(ScanActivity::class.java)
            .setBeepEnabled(false).setOrientationLocked(true).setPrompt(L.t("Bilgisayardaki kodu çerçeveye getir", "Point at the code on your PC")))
    }

    Box(Modifier.fillMaxSize().background(if (p.dark) Color(0xFF0F1114) else Color(0xFFF1F3F5))) {
        Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().verticalScroll(rememberScrollState()).padding(horizontal = 18.dp)) {
            Row(Modifier.padding(top = 18.dp, bottom = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                Txt(L.t("Bilgisayar", "Computer"), 26, p.text, FontWeight.SemiBold, Modifier.weight(1f))
                Txt(L.t("Kapat", "Close"), 15, p.accent, FontWeight.SemiBold, Modifier.clip(RoundedCornerShape(8.dp)).clickable { onBack() }.padding(8.dp))
            }

            if (!paired) {
                LCard {
                    Column(Modifier.padding(18.dp)) {
                        Txt(L.t("Bilgisayarı bağla", "Connect your computer"), 18, p.text, FontWeight.SemiBold)
                        Spacer(Modifier.height(8.dp))
                        Txt(L.t("1. Bilgisayarda dock'taki telefon simgesine tıkla (ya da Kişiselleştirme Merkezi → Telefon).\n2. Aşağıdaki düğmeye dokun ve ekrandaki kodu okut.\n\nİkisi de aynı modeme bağlı olmalı. Bilgisayar kablolu olabilir.",
                            "1. On your PC, click the phone icon in the dock (or Personalization Center → Phone).\n2. Tap the button below and scan the code.\n\nBoth must be on the same router. The PC can be wired."), 14, p.text2, maxLines = 12)
                        Spacer(Modifier.height(16.dp))
                        Btn(L.t("QR kodu okut", "Scan the QR code"), true) { scan() }
                    }
                }
                Spacer(Modifier.height(30.dp))
                return@Column
            }

            // ---- durum ----
            LCard {
                Row(Modifier.padding(16.dp), verticalAlignment = Alignment.CenterVertically) {
                    Box(Modifier.size(10.dp).clip(CircleShape).background(when (state) { "on" -> Color(0xFF3DBE7A); "connecting" -> Color(0xFFE3A53B); else -> p.ink(0.3f) }))
                    Spacer(Modifier.width(12.dp))
                    Column(Modifier.weight(1f)) {
                        Txt(Link.pcName.value.ifEmpty { L.t("Bilgisayar", "Computer") }, 17, p.text, FontWeight.SemiBold)
                        Txt(when (state) { "on" -> L.t("Bağlı", "Connected"); "connecting" -> L.t("Aranıyor…", "Searching…"); else -> L.t("Bağlı değil", "Not connected") }, 13, p.text3, maxLines = 2)
                        if (state != "on") {
                            error?.let { Spacer(Modifier.height(6.dp)); Txt(it, 13, p.text2, maxLines = 5) }
                            Link.localIp(ctx)?.let { Spacer(Modifier.height(4.dp)); Txt(L.t("Bu telefonun IP'si: ", "This phone's IP: ") + it, 13, p.text3) }
                        }
                    }
                }
            }

            transfer?.let { (name, incoming, pr) ->
                Spacer(Modifier.height(10.dp))
                LCard {
                    Column(Modifier.padding(16.dp)) {
                        Txt((if (incoming) L.t("Geliyor: ", "Receiving: ") else L.t("Gönderiliyor: ", "Sending: ")) + name, 13, p.text2)
                        Spacer(Modifier.height(8.dp))
                        LinearProgressIndicator(progress = { pr }, modifier = Modifier.fillMaxWidth(), color = p.accent, trackColor = p.ink(0.1f))
                    }
                }
            }

            // ---- muzik ve ses ----
            LGroup(L.t("Bilgisayarda çalan", "Playing on your computer"))
            LCard {
                Column(Modifier.padding(16.dp)) {
                    val m = media
                    Txt(if (m == null || m.title.isEmpty()) L.t("Şu an bir şey çalmıyor", "Nothing is playing") else m.title, 17, p.text, FontWeight.SemiBold)
                    if (m != null && m.artist.isNotEmpty()) Txt(m.artist + (if (m.source.isNotEmpty()) " · " + m.source else ""), 13, p.text3)
                    Spacer(Modifier.height(12.dp))
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceEvenly, verticalAlignment = Alignment.CenterVertically) {
                        RoundBtn("prev", false) { Thread { Link.cmd("prev") }.start() }
                        RoundBtn(if (m?.playing == true) "pause" else "play", true) { Thread { Link.cmd("play") }.start() }
                        RoundBtn("next", false) { Thread { Link.cmd("next") }.start() }
                    }
                    if (m != null && m.volume >= 0) {
                        Spacer(Modifier.height(14.dp))
                        var vol by remember(m.volume) { mutableFloatStateOf(m.volume) }
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Txt(L.t("Ses", "Volume"), 14, p.text2, modifier = Modifier.width(52.dp))
                            Slider(vol, { vol = it }, Modifier.weight(1f), onValueChangeFinished = { val v = vol.toDouble(); Thread { Link.cmd("vol", v) }.start() },
                                colors = SliderDefaults.colors(thumbColor = p.accent, activeTrackColor = p.accent, inactiveTrackColor = p.ink(0.12f)))
                            Txt(if (m.muted) L.t("Sessiz", "Muted") else "%" + Math.round(vol * 100), 13, p.text3, modifier = Modifier.width(56.dp).padding(start = 8.dp))
                        }
                    }
                }
            }

            // ---- islemler ----
            LGroup(L.t("Gönder ve kumanda et", "Send and control"))
            LCard {
                LAction(L.t("Dosya gönder", "Send files"), L.t("Bilgisayarda İndirilenler\\FloatingDock klasörüne", "To Downloads\\FloatingDock on your PC")) { pick.launch("*/*") }
                LAction(L.t("Panoyu gönder", "Send clipboard"), L.t("Telefonda kopyaladığın yazı bilgisayara geçer", "Text you copied goes to your PC")) {
                    if (!sendClipboardOnce(act, true)) toast(ctx, L.t("Panoda yazı yok", "Clipboard is empty"))
                }
                LAction(L.t("Bilgisayarı kilitle", "Lock your computer"), if (media?.lockPin == true) L.t("FloatingDock güvenlik kilidi (alarmlı)", "FloatingDock security lock (with alarm)") else L.t("Windows kilit ekranı", "Windows lock screen")) {
                    Thread { Link.cmd("lock") }.start(); toast(ctx, L.t("Kilitlendi", "Locked"))
                }
                LAction(L.t("Sessize al / aç", "Mute / unmute"), null) { Thread { Link.cmd("mute") }.start() }
            }

            // ---- ayarlar ----
            LGroup(L.t("Ayarlar", "Settings"))
            LCard {
                LToggle(L.t("Bildirimleri bilgisayara gönder", "Send notifications to the PC"),
                    if (NotifListener.hasAccess(ctx)) L.t("Bilgisayarın üst kapsülünde görünür", "They show in the top capsule on your PC") else L.t("Önce bildirim erişimi ver", "Allow notification access first"), notifs) {
                    notifs = it; Link.setNotifs(ctx, it)
                    if (it && !NotifListener.hasAccess(ctx)) Apps.open(ctx, Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS))
                }
                LToggle(L.t("Pano eşitleme", "Clipboard sync"), L.t("Bilgisayarda kopyalanan yazı telefona gelir. Telefondan göndermek için bu ekranı aç ya da Hızlı ayarlardaki düğmeyi kullan", "Text copied on the PC comes to the phone. To send from the phone, open this screen or use the Quick Settings tile"), clip) {
                    clip = it; Link.setClip(ctx, it)
                }
                LAction(L.t("Pil kısıtlamasını kaldır", "Remove battery restriction"), L.t("Bağlantı arka planda kopmasın", "Keeps the link alive in the background")) {
                    Apps.open(ctx, Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, Uri.parse("package:" + ctx.packageName)))
                }
                LAction(L.t("Yeniden eşleştir", "Pair again"), null) { scan() }
                LAction(if (confirm) L.t("Emin misin? Tekrar dokun", "Sure? Tap again") else L.t("Eşleşmeyi kaldır", "Unpair"), null) {
                    if (!confirm) confirm = true else { Link.unpair(ctx); confirm = false; Prefs.version.intValue++ }
                }
            }
            Spacer(Modifier.height(30.dp))
        }
    }
}

@Composable private fun LGroup(t: String) = Txt(t, 13, LocalPalette.current.text3, FontWeight.SemiBold, Modifier.padding(start = 4.dp, top = 22.dp, bottom = 8.dp))

@Composable private fun LCard(content: @Composable () -> Unit) {
    val p = LocalPalette.current
    Column(Modifier.fillMaxWidth().glass(p, RoundedCornerShape(18.dp), p.ink(0.05f)).padding(vertical = 2.dp)) { content() }
}

@Composable private fun LAction(title: String, desc: String?, onClick: () -> Unit) {
    val p = LocalPalette.current
    Row(Modifier.fillMaxWidth().clickable(onClick = onClick).padding(horizontal = 16.dp, vertical = 13.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Txt(title, 15, p.text, FontWeight.SemiBold)
            if (desc != null) Txt(desc, 12, p.text3, maxLines = 3)
        }
        Txt("›", 22, p.text3)
    }
}

@Composable private fun LToggle(title: String, desc: String?, on: Boolean, onChange: (Boolean) -> Unit) {
    val p = LocalPalette.current
    Row(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 10.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f).padding(end = 12.dp)) {
            Txt(title, 15, p.text, maxLines = 2)
            if (desc != null) Txt(desc, 12, p.text3, maxLines = 4)
        }
        Switch(on, onChange, colors = SwitchDefaults.colors(checkedTrackColor = p.accent, checkedThumbColor = p.onAccent))
    }
}

@Composable private fun Btn(text: String, primary: Boolean, onClick: () -> Unit) {
    val p = LocalPalette.current
    Box(Modifier.fillMaxWidth().clip(RoundedCornerShape(14.dp)).background(if (primary) p.accent else p.ink(0.08f)).clickable(onClick = onClick).padding(vertical = 14.dp), contentAlignment = Alignment.Center) {
        Txt(text, 16, if (primary) p.onAccent else p.text, FontWeight.SemiBold)
    }
}

@Composable private fun RoundBtn(kind: String, big: Boolean, onClick: () -> Unit) {
    val p = LocalPalette.current
    val s = if (big) 64.dp else 52.dp
    Box(Modifier.size(s).clip(CircleShape).background(if (big) p.accent else p.ink(0.08f)).pressable(onClick), contentAlignment = Alignment.Center) {
        MediaGlyph(kind, if (big) p.onAccent else p.text, if (big) 26.dp else 22.dp)
    }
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
