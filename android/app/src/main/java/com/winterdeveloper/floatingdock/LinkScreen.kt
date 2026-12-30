package com.winterdeveloper.floatingdock

import android.app.Activity
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.input.InputTransformation
import androidx.compose.foundation.text.input.TextFieldLineLimits
import androidx.compose.foundation.text.input.clearText
import androidx.compose.foundation.text.input.maxLength
import androidx.compose.foundation.text.input.rememberTextFieldState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Home
import androidx.compose.material.icons.rounded.Settings
import androidx.compose.material.icons.rounded.Share
import androidx.compose.material3.Icon
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.positionChange
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.platform.LocalLifecycleOwner
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.view.WindowCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import kotlinx.coroutines.delay
import java.text.SimpleDateFormat
import java.util.Date
import kotlin.math.abs
import kotlin.math.roundToInt

/** Bilgisayardaki kapsulun stilini bu ekrana da giydirir. */
@Composable
fun LinkTheme(content: @Composable () -> Unit) {
    Prefs.version.intValue
    val skin = Skins[skinKey()]
    val p = skin?.palette() ?: LocalPalette.current
    val act = LocalContext.current as Activity
    LaunchedEffect(p.dark) { WindowCompat.getInsetsController(act.window, act.window.decorView).run { isAppearanceLightStatusBars = !p.dark; isAppearanceLightNavigationBars = !p.dark } }
    CompositionLocalProvider(LocalPalette provides p) {
        val plain = if (p.dark) Color(0xFF0F1114) else Color(0xFFF1F3F5)
        Box(Modifier.fillMaxSize().background(Brush.verticalGradient(skin?.back ?: listOf(plain, plain)))) { Particles(skin?.rain ?: "", Modifier.fillMaxSize()); content() }
    }
}

private val Good = Color(0xFF3DBE7A)

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun LinkScreen() {
    val p = LocalPalette.current
    val ctx = LocalContext.current
    val act = ctx as Activity
    Prefs.version.intValue
    val state by Link.state
    val scanner = rememberLauncherForActivityResult(ScanContract()) { r -> r.contents?.let { pairWith(act, it) } }
    val scan = {
        scanner.launch(ScanOptions().setDesiredBarcodeFormats(ScanOptions.QR_CODE).setCaptureActivity(ScanActivity::class.java)
            .setBeepEnabled(false).setOrientationLocked(true).setPrompt(L.t("Bilgisayardaki kodu çerçeveye getir", "Point at the code on your PC")))
    }
    // ekran acikken bilgisayarin durumunu iste, kapaninca birak
    var resumed by remember { mutableStateOf(false) }
    val owner = LocalLifecycleOwner.current
    DisposableEffect(owner) {
        val o = LifecycleEventObserver { _, e -> if (e == Lifecycle.Event.ON_RESUME) resumed = true else if (e == Lifecycle.Event.ON_PAUSE) { resumed = false; if (Link.can("pc")) Link.watch(false) } }
        owner.lifecycle.addObserver(o); onDispose { owner.lifecycle.removeObserver(o) }
    }
    val canPc = Link.features.value.contains("pc")
    LaunchedEffect(state, resumed, canPc) { while (state == "on" && resumed && canPc) { Link.watch(true); delay(60000) } }

    if (!Link.paired(ctx)) { Pairing(scan); return }

    var tab by rememberSaveable { mutableIntStateOf(0) }
    BackHandler(tab != 0) { tab = 0 }
    Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().imePadding()) {
        Row(Modifier.padding(start = 22.dp, end = 18.dp, top = 14.dp, bottom = 6.dp), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Txt(Link.pcName.value.ifEmpty { L.t("Bilgisayar", "Computer") }, 24, p.text, FontWeight.SemiBold)
                Row(verticalAlignment = Alignment.CenterVertically) {
                    val dot by animateColorAsState(when (state) { "on" -> Good; "connecting" -> Color(0xFFE3A53B); else -> p.ink(0.3f) }, label = "dot")
                    Box(Modifier.size(8.dp).clip(CircleShape).background(dot)); Spacer(Modifier.width(7.dp))
                    Txt(when (state) { "on" -> L.t("Bağlı", "Connected"); "connecting" -> L.t("Aranıyor…", "Searching…"); else -> L.t("Bağlı değil", "Not connected") }, 13, p.text2)
                }
            }
        }
        // en sik sorun: baglanti var ama bildirim izni kapali, mesajlar bilgisayara gitmiyor
        val health = remember(resumed, Prefs.version.intValue, Link.sendNotifs) { if (resumed) NotifListener.wakeUp(ctx); NotifListener.health(ctx) }
        LaunchedEffect(health) { LinkService.running?.healthChanged() }
        if (Link.sendNotifs && health == "izin" && !WindowInsets.isImeVisible) NoAccess()
        Box(Modifier.weight(1f)) {
            when (tab) { 0 -> HomeTab(); 1 -> RemoteTab(); 2 -> FilesTab(); else -> SettingsTab(scan) }
        }
        if (!WindowInsets.isImeVisible) NavBar(tab) { tab = it } else Spacer(Modifier.height(8.dp))
    }
}

/** Bildirim erisimi kapali uyarisi. APK elle kuruldugunda Android 13+ bu izni "kisitlanmis ayar" diye kilitler: yolunu da gosterir. */
@Composable private fun NoAccess() {
    val p = LocalPalette.current
    val ctx = LocalContext.current
    Column(Modifier.padding(horizontal = 18.dp, vertical = 6.dp).fillMaxWidth().glass(p, RoundedCornerShape(20.dp), p.ink(0.1f)).padding(16.dp)) {
        Txt(L.t("Mesajların bilgisayara gitmiyor", "Your messages aren't reaching the PC"), 16, p.text, FontWeight.SemiBold, maxLines = 2)
        Spacer(Modifier.height(4.dp))
        Txt(L.t("Bildirim erişimi kapalı. İzni aç, listeden FloatingDock'u seç.", "Notification access is off. Turn it on and pick FloatingDock."), 13, p.text2, maxLines = 3)
        Spacer(Modifier.height(10.dp))
        Btn(L.t("İzni aç", "Turn on"), true, Modifier.fillMaxWidth()) { Apps.open(ctx, Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS)) }
        if (android.os.Build.VERSION.SDK_INT >= 33) {
            Spacer(Modifier.height(10.dp))
            Txt(L.t("Anahtar soluksa ya da \"Kısıtlanmış ayar\" derse: aşağıdan uygulama bilgisini aç, sağ üstteki üç noktadan \"Kısıtlanmış ayarlara izin ver\"i seç, sonra tekrar dene.", "If the switch is greyed out or says \"Restricted setting\": open app info below, tap the three dots at the top right, choose \"Allow restricted settings\", then try again."), 12, p.text2, maxLines = 6)
            Spacer(Modifier.height(8.dp))
            Btn(L.t("Uygulama bilgisi", "App info"), false, Modifier.fillMaxWidth()) { Apps.open(ctx, Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:" + ctx.packageName))) }
        }
    }
}

@Composable private fun Page(content: @Composable ColumnScope.() -> Unit) =
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(horizontal = 18.dp)) { content(); Spacer(Modifier.height(18.dp)) }

@Composable private fun NavBar(tab: Int, go: (Int) -> Unit) {
    val p = LocalPalette.current
    Row(Modifier.padding(horizontal = 18.dp, vertical = 8.dp).fillMaxWidth().glass(p, RoundedCornerShape(22.dp), p.ink(0.07f)).padding(5.dp)) {
        listOf(L.t("Ana", "Home"), L.t("Kumanda", "Remote"), L.t("Dosyalar", "Files"), L.t("Ayarlar", "Settings")).forEachIndexed { i, l ->
            val on = i == tab
            val col = if (on) p.onAccent else p.text2
            Column(Modifier.weight(1f).clip(RoundedCornerShape(17.dp)).background(if (on) p.accent else Color.Transparent).clickable(role = Role.Tab) { go(i) }.padding(vertical = 8.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                when (i) {
                    0 -> Icon(Icons.Rounded.Home, null, Modifier.size(22.dp), col)
                    2 -> Icon(Icons.Rounded.Share, null, Modifier.size(22.dp), col)
                    3 -> Icon(Icons.Rounded.Settings, null, Modifier.size(22.dp), col)
                    else -> Canvas(Modifier.size(22.dp)) { // fare
                        val w = size.width; drawRoundRect(col, Offset(w * .26f, w * .1f), Size(w * .48f, w * .8f), CornerRadius(w * .24f), style = Stroke(w * .1f)); drawLine(col, Offset(w / 2, w * .27f), Offset(w / 2, w * .42f), w * .1f, StrokeCap.Round)
                    }
                }
                Txt(l, 11, col, if (on) FontWeight.SemiBold else FontWeight.Normal)
            }
        }
    }
}

@Composable private fun Pairing(scan: () -> Unit) {
    val p = LocalPalette.current
    Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().verticalScroll(rememberScrollState()).padding(horizontal = 22.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Spacer(Modifier.height(40.dp))
        Face("happy", skinKey(), "robot", Modifier.fillMaxWidth().height(130.dp))
        Spacer(Modifier.height(22.dp))
        Txt(L.t("Bilgisayarını bağlayalım", "Let's connect your PC"), 25, p.text, FontWeight.SemiBold)
        Spacer(Modifier.height(18.dp))
        for ((i, s) in listOf(L.t("Bilgisayarda dock'taki telefon simgesine tıkla", "On your PC, click the phone icon in the dock"), L.t("Aşağıdaki düğmeye dokun, ekrandaki kodu okut", "Tap the button below and scan the code"), L.t("İkisi de aynı modemde olsun, bilgisayar kablolu olabilir", "Use the same router; the PC can be wired")).withIndex())
            Row(Modifier.fillMaxWidth().padding(vertical = 5.dp).glass(p, RoundedCornerShape(16.dp), p.ink(0.06f)).padding(14.dp), verticalAlignment = Alignment.CenterVertically) {
                Box(Modifier.size(28.dp).clip(CircleShape).background(p.accent), contentAlignment = Alignment.Center) { Txt("${i + 1}", 14, p.onAccent, FontWeight.Bold) }
                Spacer(Modifier.width(12.dp)); Txt(s, 15, p.text, maxLines = 3)
            }
        Spacer(Modifier.height(18.dp))
        Btn(L.t("QR kodu okut", "Scan the QR code"), true, Modifier.fillMaxWidth()) { scan() }
        Spacer(Modifier.height(24.dp))
    }
}

// ================= ANA =================
@Composable private fun HomeTab() {
    val p = LocalPalette.current
    val ctx = LocalContext.current
    val state by Link.state; val media by Link.media; val pc by Link.pc; val transfer by Link.transfer; val error by Link.lastError
    val on = state == "on"
    val m = media; val info = pc
    val mood = when { !on -> "asleep"; info?.pomo?.on == true && !info.pomo.rest -> "focus"; info?.hot == true -> "hot"; m?.playing == true || info?.pomo?.rest == true -> "happy"; else -> "normal" }
    Page {
        Face(mood, info?.style ?: Prefs.lastStyle, info?.eyes ?: Prefs.lastEyes, Modifier.fillMaxWidth().height(142.dp).padding(vertical = 8.dp), info?.wear ?: "")
        if (Prefs.faceName.isNotEmpty()) Txt(Prefs.faceName, 13, p.text2, modifier = Modifier.fillMaxWidth().wrapContentWidth())
        Txt(when {
            !on -> L.t("Uyuyor. Bilgisayarı arıyorum", "Asleep. Looking for your PC")
            mood == "focus" -> L.t("Odaktayız, dikkatini dağıtma", "Focusing. Stay with it")
            mood == "hot" -> if (info!!.heavy.isNotEmpty()) info.heavy + L.t(" bilgisayarı yoruyor", " is working your PC hard") else L.t("Bilgisayar ısındı", "Your PC is running hot")
            info?.wear == "party" -> L.t("İyi ki doğdun!", "Happy birthday!")
            info?.pomo?.rest == true -> L.t("Mola zamanı, kalk biraz", "Break time, stretch a bit")
            m?.playing == true && m.title.isNotEmpty() -> "♪ " + m.title
            else -> L.t("Her şey yolunda", "All good")
        }, 16, p.text, FontWeight.SemiBold, Modifier.fillMaxWidth().wrapContentWidth(), maxLines = 2)
        Spacer(Modifier.height(16.dp))
        if (!on) LCard { Column(Modifier.padding(16.dp)) {
            Txt(error ?: L.t("FloatingDock bilgisayarda açık mı? İkisi de aynı ağda olmalı.", "Is FloatingDock running on the PC? Use the same network."), 14, p.text2, maxLines = 6)
            Link.localIp(ctx)?.let { Spacer(Modifier.height(4.dp)); Txt(L.t("Bu telefonun IP'si: ", "This phone's IP: ") + it, 13, p.text3) }
        } }
        transfer?.let { (name, incoming, pr) -> LCard { Column(Modifier.padding(16.dp)) {
            Txt((if (incoming) L.t("Geliyor: ", "Receiving: ") else L.t("Gönderiliyor: ", "Sending: ")) + name, 14, p.text); Spacer(Modifier.height(9.dp)); Bar(pr, p.accent)
        } }; Spacer(Modifier.height(12.dp)) }
        if (on && info != null) {
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                Stat(L.t("İşlemci", "CPU"), "%${info.cpu}", info.cpu / 100f, info.hot, Modifier.weight(1f))
                Stat(L.t("Bellek", "Memory"), "%${info.ram}", info.ram / 100f, info.ram >= 90, Modifier.weight(1f))
                if (info.temp >= 0) Stat(L.t("Isı", "Temp"), "${info.temp}°", info.temp / 100f, info.hot, Modifier.weight(1f))
            }
            if (info.heavy.isNotEmpty()) Txt(L.t("En çok yoran: ", "Busiest: ") + info.heavy + " %" + info.heavyPct, 13, p.text2, modifier = Modifier.padding(start = 4.dp, top = 8.dp))
        }
        if (on) {
            LGroup(L.t("Müzik ve ses", "Music and volume")); MediaCard(m)
            if (Link.can("find")) FindMusic()
            if (Link.can("apps")) AppsRow()
            if (info != null) { LGroup("Pomodoro"); PomoCard(info.pomo) }
            LGroup(L.t("Bilgisayar", "Computer")); PowerRow(m)
        }
    }
}

/** Sarkiyi yaz, bilgisayarda acilsin. */
@Composable private fun FindMusic() {
    val p = LocalPalette.current; val ctx = LocalContext.current
    val q = rememberTextFieldState()
    val focus = androidx.compose.ui.platform.LocalFocusManager.current
    val go = { where: String -> if (q.text.isBlank()) toast(ctx, L.t("Önce şarkının adını yaz", "Type a song first")) else { Link.cmdS("find", where + "|" + q.text.trim()); toast(ctx, L.t("Bilgisayarda açılıyor", "Opening on your PC")); q.clearText(); focus.clearFocus() } }
    Spacer(Modifier.height(10.dp))
    LCard { Column(Modifier.padding(horizontal = 14.dp, vertical = 12.dp)) {
        val hint = L.t("Bilgisayarda çalınacak şarkı", "Song to play on your PC")
        Box(Modifier.fillMaxWidth().clip(RoundedCornerShape(14.dp)).background(p.ink(0.08f)).padding(horizontal = 14.dp, vertical = 13.dp)) {
            if (q.text.isEmpty()) Txt(L.t("Şarkı ya da sanatçı yaz", "Song or artist"), 15, p.text3)
            BasicTextField(q, Modifier.fillMaxWidth().semantics { contentDescription = hint }, inputTransformation = InputTransformation.maxLength(120), lineLimits = TextFieldLineLimits.SingleLine, textStyle = TextStyle(p.text, 15.sp), cursorBrush = SolidColor(p.accent), keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search), onKeyboardAction = { go("ytmusic") })
        }
        Spacer(Modifier.height(9.dp))
        Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) { for ((n, k) in listOf("YT Music" to "ytmusic", "Spotify" to "spotify", "YouTube" to "youtube")) Btn(n, false) { go(k) } }
    } }
}

/** Dock'taki uygulamalar: dokununca bilgisayarda acilir. */
@Composable private fun AppsRow() {
    val p = LocalPalette.current; val ctx = LocalContext.current
    val apps by Link.apps
    LaunchedEffect(Unit) { if (apps.isEmpty()) Link.send(org.json.JSONObject().put("t", "apps_ask")) }
    if (apps.isEmpty()) return
    LGroup(L.t("Bilgisayarda aç", "Open on your PC"))
    Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        for (a in apps) Column(Modifier.width(76.dp).glass(p, RoundedCornerShape(18.dp), p.ink(0.06f)).pressable { Link.cmdS("open", a.key); toast(ctx, a.name + L.t(" açılıyor", " is opening")) }.padding(vertical = 11.dp, horizontal = 5.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            if (a.icon != null) androidx.compose.foundation.Image(a.icon, null, Modifier.size(36.dp)) else Box(Modifier.size(36.dp).clip(CircleShape).background(p.accent), Alignment.Center) { Txt(a.name.take(1).uppercase(), 17, p.onAccent, FontWeight.Bold) }
            Spacer(Modifier.height(6.dp)); Txt(a.name, 11, p.text)
        }
    }
}

@Composable private fun Stat(name: String, value: String, part: Float, hot: Boolean, modifier: Modifier) {
    val p = LocalPalette.current
    Column(modifier.glass(p, RoundedCornerShape(18.dp), p.ink(0.06f)).padding(14.dp)) {
        Txt(name, 12, p.text2); Txt(value, 24, p.text, FontWeight.SemiBold); Spacer(Modifier.height(7.dp)); Bar(part, if (hot) Color(0xFFFF7A55) else p.accent)
    }
}

@Composable private fun Bar(v: Float, col: Color) {
    val p = LocalPalette.current
    val a by animateFloatAsState(v.coerceIn(0f, 1f), label = "bar")
    Box(Modifier.fillMaxWidth().height(5.dp).clip(CircleShape).background(p.ink(0.14f))) { Box(Modifier.fillMaxWidth(a).fillMaxHeight().clip(CircleShape).background(col)) }
}

@Composable private fun MediaCard(m: PcMedia?) {
    val p = LocalPalette.current
    LCard { Column(Modifier.padding(16.dp)) {
        Txt(if (m == null || m.title.isEmpty()) L.t("Şu an bir şey çalmıyor", "Nothing is playing") else m.title, 17, p.text, FontWeight.SemiBold)
        if (m != null && m.artist.isNotEmpty()) Txt(m.artist + (if (m.source.isNotEmpty()) " · " + m.source else ""), 13, p.text2)
        Spacer(Modifier.height(12.dp))
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceEvenly, verticalAlignment = Alignment.CenterVertically) {
            RoundBtn("prev", false, L.t("Önceki", "Previous")) { Link.cmd("prev") }
            RoundBtn(if (m?.playing == true) "pause" else "play", true, L.t("Çal ya da duraklat", "Play or pause")) { Link.cmd("play") }
            RoundBtn("next", false, L.t("Sonraki", "Next")) { Link.cmd("next") }
        }
        if (m != null && m.volume >= 0) {
            Spacer(Modifier.height(12.dp))
            var vol by remember(m.volume) { mutableFloatStateOf(m.volume) }
            Row(verticalAlignment = Alignment.CenterVertically) {
                Txt(L.t("Ses", "Volume"), 14, p.text2, modifier = Modifier.width(56.dp))
                Slider(vol, { vol = it }, Modifier.weight(1f), onValueChangeFinished = { Link.cmd("vol", vol.toDouble()) },
                    colors = SliderDefaults.colors(thumbColor = p.accent, activeTrackColor = p.accent, inactiveTrackColor = p.ink(0.14f)))
                Txt(if (m.muted) L.t("Sessiz", "Muted") else "%" + (vol * 100).roundToInt(), 13, p.text2, modifier = Modifier.width(56.dp).clip(RoundedCornerShape(8.dp)).clickable { Link.cmd("mute") }.padding(vertical = 12.dp).padding(start = 8.dp))
            }
        }
    } }
}

@Composable private fun PomoCard(o: Pomo) {
    val p = LocalPalette.current
    LCard { Column(Modifier.padding(16.dp)) {
        if (!o.on) Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Txt(L.t("${o.work} dakika odaklan", "Focus for ${o.work} minutes"), 16, p.text, FontWeight.SemiBold)
                Txt(if (o.today > 0) L.t("Bugün ${o.today} tur bitirdin", "${o.today} rounds done today") else L.t("Surat gözlük takıp seninle çalışır", "The face puts on glasses and works with you"), 13, p.text2, maxLines = 2)
            }
            Btn(L.t("Başla", "Start"), true, Modifier.padding(start = 10.dp)) { Link.cmd("pomo") }
        } else {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Txt((if (o.rest) L.t("Mola", "Break") else L.t("Odak ${o.round}/4", "Focus ${o.round}/4")) + (if (o.paused) L.t(" · duraklatıldı", " · paused") else ""), 13, p.text2)
                    Txt("%02d:%02d".format(o.left / 60, o.left % 60), 34, p.text, FontWeight.SemiBold)
                }
                RoundBtn(if (o.paused) "play" else "pause", true, L.t("Pomodoro'yu duraklat ya da sürdür", "Pause or resume")) { Link.cmd("pomo_pause") }
                Spacer(Modifier.width(8.dp)); Btn(L.t("Bitir", "Stop"), false) { Link.cmd("pomo_stop") }
            }
            Spacer(Modifier.height(10.dp)); Bar(if (o.total > 0) 1f - o.left.toFloat() / o.total else 0f, p.accent)
        }
    } }
}

@Composable private fun PowerRow(m: PcMedia?) {
    val ctx = LocalContext.current
    var ask by remember { mutableStateOf("") }
    LaunchedEffect(ask) { if (ask.isNotEmpty()) { delay(if (ask == "cancel") 28000 else 6000); ask = "" } }
    val sure = L.t("Emin misin?", "Sure?")
    // dugmelerin yerine gecer: asagida kalip gozden kacmasin
    if (ask == "cancel") { Btn(L.t("30 saniye sonra kapanıyor. Vazgeç", "Shutting down in 30 s. Cancel"), true, Modifier.fillMaxWidth()) { ask = ""; Link.cmd("shutdown_cancel") }; return }
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        Btn(L.t("Kilitle", "Lock"), false, Modifier.weight(1f)) { Link.cmd("lock"); toast(ctx, L.t("Kilitlendi", "Locked")) }
        if (Link.features.value.contains("power")) {
            Btn(if (ask == "sleep") sure else L.t("Uyut", "Sleep"), ask == "sleep", Modifier.weight(1f)) { if (ask != "sleep") ask = "sleep" else { ask = ""; Link.cmd("sleep") } }
            Btn(if (ask == "off") sure else L.t("Kapat", "Shut down"), ask == "off", Modifier.weight(1f)) { if (ask != "off") ask = "off" else { ask = "cancel"; Link.cmd("shutdown") } }
        } else Btn(L.t("Sessiz", "Mute"), false, Modifier.weight(1f)) { Link.cmd("mute") }
    }
}

// ================= KUMANDA =================
@Composable private fun RemoteTab() {
    val p = LocalPalette.current
    val state by Link.state; val pc by Link.pc; val features by Link.features
    var mode by rememberSaveable { mutableIntStateOf(0) }
    var asked by remember { mutableStateOf(false) }
    val note = when {
        state != "on" -> L.t("Bilgisayara bağlanınca burası dokunmatik fareye dönüşür.", "Once connected, this becomes a touchpad.")
        "input" !in features -> L.t("Fare ve klavye için bilgisayarda FloatingDock 2.2 gerekiyor.", "Mouse and keyboard need FloatingDock 2.2 on the PC.")
        pc?.input != true -> L.t("Telefonun fare ve klavye olabilmesi için bilgisayarda bir kez izin vermen lazım.", "Allow this once on your PC to use the phone as a mouse and keyboard.")
        else -> null
    }
    if (note != null) {
        Column(Modifier.fillMaxSize().padding(horizontal = 26.dp), Arrangement.Center, Alignment.CenterHorizontally) {
            Face(if (state == "on") "normal" else "asleep", pc?.style ?: Prefs.lastStyle, pc?.eyes ?: "robot", Modifier.fillMaxWidth().height(110.dp)); Spacer(Modifier.height(18.dp))
            Txt(note, 16, p.text, maxLines = 5)
            if (state == "on" && "input" in features) {
                Spacer(Modifier.height(16.dp))
                Btn(if (asked) L.t("Bilgisayarda çıkan bildirime tıkla", "Click the notification on your PC") else L.t("İzin iste", "Ask for permission"), !asked, Modifier.fillMaxWidth()) { asked = true; Link.send(org.json.JSONObject().put("t", "input_ask")) }
            }
        }
        return
    }
    Column(Modifier.fillMaxSize().padding(horizontal = 18.dp)) {
        Segmented(listOf(L.t("Fare", "Mouse"), L.t("Klavye", "Keyboard"), L.t("Sunum", "Slides")), mode) { mode = it }
        Spacer(Modifier.height(12.dp))
        when (mode) { 0 -> Touchpad(Modifier.weight(1f)); 1 -> Keyboard(); else -> Slides(Modifier.weight(1f)) }
    }
}

@Composable private fun Touchpad(modifier: Modifier) {
    val p = LocalPalette.current
    val haptic = LocalHapticFeedback.current
    val name = L.t("Dokunmatik yüzey", "Touchpad")
    Box(modifier.fillMaxWidth().glass(p, RoundedCornerShape(26.dp), p.ink(0.06f)).semantics { contentDescription = name }.pointerInput(Unit) {
        val speed = 1.7f / density * 1.6f
        awaitEachGesture {
            val first = awaitFirstDown(); val t0 = first.uptimeMillis
            var moved = 0f; var fingers = 1; var drag = false; var ax = 0f; var ay = 0f; var sc = 0f; var sent = 0L; var upAt = t0
            while (true) {
                // parmak kipirdamadan 350 ms beklerse: surukleme (sol tus basili)
                val e = if (!drag && fingers == 1 && moved < 12f) withTimeoutOrNull((t0 + 350 - upAt).coerceAtLeast(1)) { awaitPointerEvent() } else awaitPointerEvent()
                if (e == null) { drag = true; haptic.performHapticFeedback(HapticFeedbackType.LongPress); Link.click("down"); continue }
                val down = e.changes.filter { it.pressed }
                upAt = e.changes.first().uptimeMillis
                fingers = maxOf(fingers, down.size)
                if (down.isEmpty()) break
                val d = down.fold(Offset.Zero) { a, c -> a + c.positionChange() } / down.size.toFloat()
                moved += abs(d.x) + abs(d.y)
                if (fingers >= 2) { if (down.size >= 2) sc += d.y } else {
                    val fast = 1f + (abs(d.x) + abs(d.y)) / 45f // hizli hareket daha uzaga gider
                    ax += d.x * speed * fast; ay += d.y * speed * fast
                }
                e.changes.forEach { it.consume() }
                if (upAt - sent >= 14) {
                    if (abs(ax) >= 1 || abs(ay) >= 1) { val x = ax.toInt(); val y = ay.toInt(); Link.mouse(x, y); ax -= x; ay -= y; sent = upAt }
                    if (abs(sc) >= 8) { Link.scroll((sc * 2.2f).toInt()); sc = 0f; sent = upAt }
                }
            }
            if (drag) Link.click("up")
            else if (moved < 14f && upAt - t0 < 350) { haptic.performHapticFeedback(HapticFeedbackType.TextHandleMove); Link.click(if (fingers >= 2) "right" else "left") }
            else if (abs(ax) >= 1 || abs(ay) >= 1) Link.mouse(ax.toInt(), ay.toInt())
        }
    }) {
        Column(Modifier.align(Alignment.Center), horizontalAlignment = Alignment.CenterHorizontally) {
            Txt(L.t("Kaydır: fareyi oynat", "Slide to move"), 14, p.text3); Txt(L.t("Dokun: tıkla · iki parmak: sağ tık, kaydırma", "Tap to click · two fingers: right click, scroll"), 13, p.text3)
            Txt(L.t("Basılı tut: sürükle", "Hold to drag"), 13, p.text3)
        }
    }
    Row(Modifier.padding(top = 10.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        Btn(L.t("Sol tık", "Left"), false, Modifier.weight(1f)) { Link.click("left") }
        Btn(L.t("Sağ tık", "Right"), false, Modifier.weight(1f)) { Link.click("right") }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable private fun Keyboard() {
    val p = LocalPalette.current
    val ctx = LocalContext.current as Activity
    val text = rememberTextFieldState()
    val send = { if (text.text.isNotEmpty()) { Link.type(text.text.toString()); text.clearText() } }
    Page0 {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.weight(1f).glass(p, RoundedCornerShape(16.dp), p.ink(0.08f)).padding(horizontal = 16.dp, vertical = 15.dp)) {
                if (text.text.isEmpty()) Txt(L.t("Yaz, bilgisayara gitsin", "Type to your PC"), 16, p.text3)
                BasicTextField(text, Modifier.fillMaxWidth().semantics { contentDescription = L.t("Bilgisayara yazılacak metin", "Text for your PC") }, textStyle = TextStyle(p.text, 16.sp), cursorBrush = SolidColor(p.accent), lineLimits = TextFieldLineLimits.MultiLine(1, 5),
                    keyboardOptions = KeyboardOptions(imeAction = ImeAction.Send), onKeyboardAction = { send() })
            }
            Spacer(Modifier.width(8.dp)); Btn(L.t("Yaz", "Type"), true) { send() }
        }
        LGroup(L.t("Tuşlar", "Keys"))
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            for ((l, k) in listOf("Enter" to "enter", L.t("Sil", "Backspace") to "back", L.t("Boşluk", "Space") to "space", "Esc" to "esc", "Tab" to "tab", "←" to "left", "↑" to "up", "↓" to "down", "→" to "right",
                L.t("Kopyala", "Copy") to "copy", L.t("Yapıştır", "Paste") to "paste", L.t("Geri al", "Undo") to "undo", "Windows" to "win", "Alt + Tab" to "alttab", L.t("Masaüstü", "Desktop") to "desktop", L.t("Tam ekran", "Full screen") to "f11"))
                Btn(l, false) { Link.key(k) }
            if (Link.can("shot")) Btn(L.t("Ekran görüntüsü", "Screenshot"), false) {
                toast(ctx, if (Link.shot()) L.t("Ekran görüntüsü geliyor, Dosyalar'da bulursun", "Screenshot on its way, see Files") else L.t("Bilgisayara bağlı değil", "Not connected to your computer"))
            }
        }
    }
}

@Composable private fun Slides(modifier: Modifier) {
    val p = LocalPalette.current
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        Btn(L.t("Sunumu başlat", "Start show"), true, Modifier.weight(1f)) { Link.key("f5") }
        Btn(L.t("Bitir", "End"), false, Modifier.weight(1f)) { Link.key("esc") }
    }
    Spacer(Modifier.height(12.dp))
    val haptic = LocalHapticFeedback.current
    Row(modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        for ((l, k, w) in listOf(Triple(L.t("Geri", "Back"), "left", 1f), Triple(L.t("İleri", "Next"), "right", 2f)))
            Box(Modifier.weight(w).fillMaxHeight().glass(p, RoundedCornerShape(26.dp), if (k == "right") p.accent else p.ink(0.08f)).pressable { haptic.performHapticFeedback(HapticFeedbackType.LongPress); Link.key(k) }, Alignment.Center) { Txt(l, 24, if (k == "right") p.onAccent else p.text, FontWeight.SemiBold) }
    }
}

@Composable private fun Page0(content: @Composable ColumnScope.() -> Unit) = Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) { content(); Spacer(Modifier.height(12.dp)) }

// ================= DOSYALAR =================
@Composable private fun FilesTab() {
    val p = LocalPalette.current
    val ctx = LocalContext.current; val act = ctx as Activity
    val state by Link.state; val transfer by Link.transfer
    History.version.intValue
    fun go(l: List<Uri>) { if (l.isEmpty()) return; if (!Link.connected()) toast(ctx, L.t("Bilgisayara bağlı değil", "Not connected to your computer")) else Link.sendFiles(ctx, l) }
    val files = rememberLauncherForActivityResult(ActivityResultContracts.GetMultipleContents()) { go(it) }
    val photos = rememberLauncherForActivityResult(ActivityResultContracts.PickMultipleVisualMedia(30)) { go(it) }
    Page {
        Spacer(Modifier.height(6.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            Big(L.t("Fotoğraf", "Photos"), L.t("Galeriden seç", "From your gallery"), true, Modifier.weight(1f)) { photos.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageAndVideo)) }
            Big(L.t("Dosya", "Files"), L.t("Ne istersen", "Anything"), false, Modifier.weight(1f)) { files.launch("*/*") }
        }
        Spacer(Modifier.height(10.dp))
        LCard { LAction(L.t("Panoyu gönder", "Send clipboard"), L.t("Telefonda kopyaladığın yazı bilgisayara geçer", "Text you copied goes to your PC")) {
            if (state != "on") toast(ctx, L.t("Bilgisayara bağlı değil", "Not connected to your computer")) else toast(ctx, if (sendClipboardOnce(act, true)) L.t("Pano gönderildi", "Clipboard sent") else L.t("Panoda yazı yok", "Clipboard is empty"))
        } }
        transfer?.let { (name, incoming, pr) -> Spacer(Modifier.height(10.dp)); LCard { Column(Modifier.padding(16.dp)) { Txt((if (incoming) L.t("Geliyor: ", "Receiving: ") else L.t("Gönderiliyor: ", "Sending: ")) + name + "  %" + (pr * 100).toInt(), 14, p.text); Spacer(Modifier.height(9.dp)); Bar(pr, p.accent) } } }
        val l = History.all(ctx)
        LGroup(L.t("Son aktarımlar", "Recent transfers"))
        LCard {
            if (l.isEmpty()) Txt(L.t("Henüz dosya yok. Bilgisayardan gelenler de burada görünür", "No files yet. Files from your PC show up here too"), 14, p.text2, modifier = Modifier.padding(16.dp), maxLines = 3)
            val f = remember { SimpleDateFormat("d MMM HH:mm", L.locale) }
            for (it in l) Row(Modifier.fillMaxWidth().clickable(it.uri.isNotEmpty()) { openFile(act, it.uri) }.padding(horizontal = 16.dp, vertical = 11.dp), verticalAlignment = Alignment.CenterVertically) {
                Box(Modifier.size(34.dp).clip(CircleShape).background(p.ink(0.1f)), Alignment.Center) { Txt(if (it.incoming) "↓" else "↑", 17, p.accent, FontWeight.Bold) }
                Spacer(Modifier.width(12.dp))
                Column(Modifier.weight(1f)) { Txt(it.name, 15, p.text); Txt((if (it.incoming) L.t("Bilgisayardan", "From the PC") else L.t("Bilgisayara", "To the PC")) + " · " + f.format(Date(it.time)), 12, p.text2) }
                if (it.uri.isNotEmpty()) Txt(L.t("Aç", "Open"), 14, p.accent, FontWeight.SemiBold)
            }
        }
        if (l.isNotEmpty()) Txt(L.t("Listeyi temizle", "Clear the list"), 14, p.accent, FontWeight.SemiBold, Modifier.padding(top = 6.dp).clip(RoundedCornerShape(10.dp)).clickable { History.clear(ctx) }.padding(12.dp))
    }
}

private fun openFile(a: Activity, uri: String) = try {
    val u = Uri.parse(uri)
    a.startActivity(Intent(Intent.ACTION_VIEW).setDataAndType(u, a.contentResolver.getType(u) ?: "*/*").addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION))
} catch (_: Exception) { toast(a, L.t("Bu dosya açılamadı", "Couldn't open this file")) }

@Composable private fun Big(title: String, desc: String, primary: Boolean, modifier: Modifier, onClick: () -> Unit) {
    val p = LocalPalette.current
    Column(modifier.glass(p, RoundedCornerShape(20.dp), if (primary) p.accent else p.ink(0.07f)).pressable(onClick).padding(18.dp)) {
        Txt("↑", 24, if (primary) p.onAccent else p.accent, FontWeight.Bold); Spacer(Modifier.height(10.dp))
        Txt(title, 18, if (primary) p.onAccent else p.text, FontWeight.SemiBold); Txt(desc, 13, if (primary) p.onAccent else p.text2)
    }
}

// ================= AYARLAR =================
@Composable private fun SettingsTab(scan: () -> Unit) {
    val p = LocalPalette.current
    val ctx = LocalContext.current
    Prefs.version.intValue
    val pc by Link.pc
    var notifs by remember { mutableStateOf(Link.sendNotifs) }
    var clip by remember { mutableStateOf(Link.syncClip) }
    var apps by rememberSaveable { mutableStateOf(false) }
    var confirm by remember { mutableStateOf(false) }
    Page {
        val names = pc?.styles.orEmpty()
        if (names.isNotEmpty()) {
            LGroup(L.t("Bilgisayardaki kapsülün stili", "Capsule style on your PC"))
            Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                for ((k, n) in names) {
                    val on = pc?.style == k
                    Column(Modifier.width(112.dp).clip(RoundedCornerShape(18.dp)).background(p.ink(if (on) 0.16f else 0.06f)).border(if (on) 2.dp else 1.dp, if (on) p.accent else p.stroke, RoundedCornerShape(18.dp)).clickable { Link.cmdS("style", k) }.padding(10.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                        Box { Face("normal", k, pc?.eyes ?: "robot", Modifier.width(92.dp).height(46.dp)); Box(Modifier.matchParentSize().clickable { Link.cmdS("style", k) }) }
                        Spacer(Modifier.height(5.dp)); Txt(n, 12, p.text, if (on) FontWeight.SemiBold else FontWeight.Normal)
                    }
                }
            }
        }
        LGroup(L.t("Bu ekran", "This screen"))
        LCard { LToggle(L.t("Bilgisayarın stilini giy", "Match the PC's style"), L.t("Renkler ve süsler kapsülle aynı olur", "Same colours and decorations as the capsule"), Prefs.skin != "off") { Prefs.skin = if (it) "pc" else "off" } }
        LGroup(L.t("Ana ekran widget'ı", "Home screen widget"))
        val st by Link.state; val md by Link.media
        key(st, md, Prefs.lastStyle, Prefs.lastEyes) {
            androidx.compose.ui.viewinterop.AndroidView({ android.widget.FrameLayout(it).apply { addView(PcWidget.views(it).apply(it, this)) } }, Modifier.fillMaxWidth().height(112.dp).clip(RoundedCornerShape(24.dp)))
        }
        Btn(L.t("Ana ekrana ekle", "Add to home screen"), true, Modifier.fillMaxWidth().padding(top = 8.dp)) { if (!PcWidget.pin(ctx)) toast(ctx, L.t("Ana ekranda boş yere basılı tut, Widget'lardan FloatingDock'u seç", "Long-press your home screen and pick FloatingDock under Widgets")) }
        LGroup(L.t("Bağlantı", "Connection"))
        LCard {
            LToggle(L.t("Bildirimleri bilgisayara gönder", "Send notifications to the PC"), if (NotifListener.hasAccess(ctx)) L.t("Bilgisayarın üst kapsülünde görünür", "They show in the top capsule on your PC") else L.t("Önce bildirim erişimi ver", "Allow notification access first"), notifs) {
                notifs = it; Link.setNotifs(ctx, it); if (it && !NotifListener.hasAccess(ctx)) Apps.open(ctx, Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS))
            }
            val seen = NotifApps.list(ctx)
            if (notifs && seen.isNotEmpty()) {
                LAction(L.t("Hangi uygulamalar?", "Which apps?"), seen.count { !NotifApps.muted(ctx, it.first) }.let { L.t("$it uygulamanın bildirimi gidiyor", "$it apps are forwarded") }, if (apps) "⌃" else "⌄") { apps = !apps }
                if (apps) for ((pkg, name) in seen) LToggle(name, null, !NotifApps.muted(ctx, pkg)) { NotifApps.mute(ctx, pkg, !it) }
            }
            LToggle(L.t("Arama gelince müziği durdur", "Pause music on calls"), if (NotifListener.hasAccess(ctx)) L.t("Telefon çalınca bilgisayardaki müzik durur, bitince devam eder", "Music on the PC pauses during calls and resumes after") else L.t("Bunun için bildirim erişimi lazım", "Needs notification access"), Prefs.callPause) { Prefs.callPause = it }
            LToggle(L.t("Pano eşitleme", "Clipboard sync"), L.t("Bilgisayarda kopyaladığın yazı telefona gelir", "Text copied on the PC comes to your phone"), clip) { clip = it; Link.setClip(ctx, it) }
            LAction(L.t("Pil kısıtlamasını kaldır", "Remove battery restriction"), L.t("Bağlantı arka planda kopmasın", "Keeps the link alive in the background")) { Apps.open(ctx, Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, Uri.parse("package:" + ctx.packageName))) }
        }
        LGroup(L.t("Eşleşme", "Pairing"))
        LCard {
            LAction(L.t("Yeniden eşleştir", "Pair again"), null) { scan() }
            LAction(if (confirm) L.t("Emin misin? Tekrar dokun", "Sure? Tap again") else L.t("Eşleşmeyi kaldır", "Unpair"), null) { if (!confirm) confirm = true else { Link.unpair(ctx); confirm = false; Prefs.version.intValue++ } }
        }
        LGroup(L.t("Uygulama", "App"))
        LCard { LAction(L.t("Tema, dil ve ana ekran", "Theme, language and home screen"), null) { ctx.startActivity(Intent(ctx, SettingsActivity::class.java)) } }
    }
}

// ================= parcalar =================
@Composable private fun LGroup(t: String) = Txt(t, 13, LocalPalette.current.text2, FontWeight.SemiBold, Modifier.padding(start = 4.dp, top = 20.dp, bottom = 8.dp))

@Composable private fun LCard(content: @Composable () -> Unit) {
    val p = LocalPalette.current
    Column(Modifier.fillMaxWidth().glass(p, RoundedCornerShape(20.dp), p.ink(0.06f)).padding(vertical = 2.dp)) { content() }
}

@Composable private fun LAction(title: String, desc: String?, mark: String = "›", onClick: () -> Unit) {
    val p = LocalPalette.current
    Row(Modifier.fillMaxWidth().clickable(onClick = onClick).padding(horizontal = 16.dp, vertical = 13.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) { Txt(title, 15, p.text, FontWeight.SemiBold); if (desc != null) Txt(desc, 13, p.text2, maxLines = 3) }
        Txt(mark, 22, p.text3)
    }
}

@Composable private fun LToggle(title: String, desc: String?, on: Boolean, onChange: (Boolean) -> Unit) {
    val p = LocalPalette.current
    Row(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 9.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f).padding(end = 12.dp)) { Txt(title, 15, p.text, maxLines = 2); if (desc != null) Txt(desc, 13, p.text2, maxLines = 4) }
        Switch(on, onChange, colors = SwitchDefaults.colors(checkedTrackColor = p.accent, checkedThumbColor = p.onAccent, uncheckedTrackColor = p.ink(0.1f), uncheckedThumbColor = p.text2, uncheckedBorderColor = p.text3))
    }
}

@Composable private fun Btn(text: String, primary: Boolean, modifier: Modifier = Modifier, onClick: () -> Unit) {
    val p = LocalPalette.current
    Box(modifier.heightIn(min = 48.dp).clip(RoundedCornerShape(15.dp)).background(if (primary) p.accent else p.ink(0.1f)).clickable(role = Role.Button, onClick = onClick).padding(horizontal = 16.dp, vertical = 13.dp), contentAlignment = Alignment.Center) {
        Txt(text, 15, if (primary) p.onAccent else p.text, FontWeight.SemiBold)
    }
}

@Composable private fun RoundBtn(kind: String, big: Boolean, name: String, onClick: () -> Unit) {
    val p = LocalPalette.current
    Box(Modifier.size(if (big) 62.dp else 52.dp).clip(CircleShape).background(if (big) p.accent else p.ink(0.1f)).pressable(onClick).semantics { contentDescription = name }, contentAlignment = Alignment.Center) {
        MediaGlyph(kind, if (big) p.onAccent else p.text, if (big) 25.dp else 22.dp)
    }
}
