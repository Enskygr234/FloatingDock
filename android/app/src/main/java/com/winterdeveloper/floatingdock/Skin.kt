package com.winterdeveloper.floatingdock

import android.provider.Settings
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.Spring
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.spring
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.clipPath
import androidx.compose.ui.graphics.drawscope.rotate
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.graphics.drawscope.withTransform
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin
import kotlin.random.Random

/** Kapsul stillerinin telefondaki karsiligi: zemin, kart, vurgu ve suratin rengi. */
class Skin(val dark: Boolean, val back: List<Color>, val accent: Color, val onAccent: Color, val ink: Color, val pill: List<Color>, val line: Color, val eye: Color, val rain: String = "")

private fun c(v: Long) = Color(0xFF000000 or v)
val Skins: Map<String, Skin> = mapOf(
    "snow" to Skin(false, listOf(c(0xF4FAFD), c(0xDCEBF3)), c(0x2A7299), Color.White, c(0x14304A), listOf(c(0xF7FCFF), c(0xDCEEF7)), Color.White, c(0x2F7EA8), "snow"),
    "sakura" to Skin(false, listOf(c(0xFFF0F5), c(0xFAD3E0)), c(0xA83365), Color.White, c(0x5A2140), listOf(c(0xFFEAF1), c(0xF7C3D6)), Color.White, c(0x8E2F5E), "petal"),
    "night" to Skin(true, listOf(c(0x0B1430), c(0x1C2858)), c(0xFFE9A8), c(0x2A2140), c(0xFFF8E6), listOf(c(0x0E1A3A), c(0x22306A)), c(0x5A6BA8), c(0xFFE9A8), "star"),
    "newyear" to Skin(true, listOf(c(0x5E1020), c(0x32080F)), c(0xFFE08A), c(0x3A0A12), Color.White, listOf(c(0xB3263A), c(0x7E1626)), c(0xFFD98A), Color.White, "snow"),
    "aurora" to Skin(true, listOf(c(0x08162B), c(0x0D3D3F), c(0x221C48)), c(0x8CF5CF), c(0x06251F), c(0xF1FFFA), listOf(c(0x0A1B33), c(0x0E5A55), c(0x3A2C74)), c(0x7DF5CF), c(0x9CFFDD), "star"),
    "ocean" to Skin(true, listOf(c(0x0C4F7A), c(0x07284F)), c(0xA9ECFF), c(0x06304D), Color.White, listOf(c(0x11699C), c(0x0A3A70)), c(0x9FE6FF), c(0xDDF6FF), "bubble"),
    "sunset" to Skin(true, listOf(c(0x7E2C2C), c(0x6E2850), c(0x2F1D55)), c(0xFFD9A0), c(0x3A1530), Color.White, listOf(c(0xB84A2E), c(0xA33A62), c(0x4B2C7C)), c(0xFFD3A0), c(0xFFE7B8), "star"),
    "autumn" to Skin(true, listOf(c(0x552812), c(0x35190B)), c(0xFFC27A), c(0x3A1C0C), c(0xFFF1DE), listOf(c(0x7A3A18), c(0x4E2412)), c(0xF2B26B), c(0xFFD08F), "leaf"),
    "terminal" to Skin(true, listOf(c(0x040906), c(0x07140C)), c(0x5CFF8A), c(0x04140A), c(0xC9FFD9), listOf(c(0x040906), c(0x07120B)), c(0x37B463), c(0x5CFF8A), "bit"),
    "neon" to Skin(true, listOf(c(0x05060B), c(0x0D1330)), c(0x6FD8FF), c(0x06202E), Color.White, listOf(c(0x07090F), c(0x07090F)), c(0x5A8BFF), c(0x6FD8FF), "star"),
)
private val Plain = Skin(true, listOf(c(0x0F1114), c(0x0F1114)), Frost, c(0x0B1A2B), Color.White, listOf(c(0x15181C), c(0x15181C)), c(0x3A4048), c(0x8FD8FF))

/** Secili gorunum: "pc" bilgisayarla ayni, "off" sade, ya da bir stil. */
fun skinKey(): String = when (val s = Prefs.skin) { "off" -> ""; "pc" -> Link.pc.value?.style ?: Prefs.lastStyle; else -> s }

fun Skin.palette() = Palette(dark, accent, onAccent, ink, if (dark) Color(0xE6161A22) else Color(0xEBF6F7FA), if (dark) Color(0xC7161A22) else Color(0xD9F6F7FA))

/** Suzulen kar, yaprak, baloncuk, yildiz... Yalniz ekran acikken cizilir. */
@Composable
fun Particles(kind: String, modifier: Modifier) {
    if (kind.isEmpty()) return
    val seeds = remember(kind) { List(if (kind == "star") 26 else 16) { FloatArray(5) { Random.nextFloat() } } }
    // telefonda animasyonlar kapaliysa susler durur
    val ctx = LocalContext.current
    val still = remember { Settings.Global.getFloat(ctx.contentResolver, Settings.Global.ANIMATOR_DURATION_SCALE, 1f) == 0f }
    val t by if (still) remember { mutableFloatStateOf(0.37f) } else rememberInfiniteTransition(label = "p").animateFloat(0f, 1f, infiniteRepeatable(tween(24000, easing = LinearEasing), RepeatMode.Restart), label = "p")
    Canvas(modifier) {
        val u = size.width / 400f
        for (s in seeds) {
            val speed = 1 + (s[2] * 2).toInt(); val k = (s[1] + t * speed) % 1f
            val x = s[0] * size.width; val fall = k * (size.height + 40 * u) - 20 * u
            when (kind) {
                "star" -> { val a = 0.15f + 0.6f * (0.5f + 0.5f * sin((t * 6 + s[3]) * 2 * PI.toFloat() * speed)); star(Offset(x, s[1] * size.height), (2f + 4f * s[4]) * u, (if (s[3] > .5f) c(0xFFF1C2) else Color.White).copy(alpha = a)) }
                "snow" -> drawCircle(Color.White.copy(alpha = 0.75f), (1.5f + 2.5f * s[3]) * u, Offset(x + sin((k + s[4]) * 6f) * 12 * u, fall))
                "bubble" -> { val r = (3f + 6f * s[3]) * u; val o = Offset(x + sin((k + s[4]) * 8f) * 8 * u, size.height - fall); drawCircle(c(0xD6F5FF).copy(alpha = 0.32f), r, o, style = Stroke(1.2f * u)); drawCircle(Color.White.copy(alpha = 0.45f), r * 0.18f, o - Offset(r * .35f, r * .35f)) }
                "petal", "leaf" -> rotate(k * 360f + s[4] * 360f, Offset(x - k * 40 * u, fall)) {
                    val p = Path().apply { moveTo(0f, 0f); cubicTo(1.8f, -3.2f, 6.4f, -3f, 7f, 0f); cubicTo(6.4f, 3f, 1.8f, 3.2f, 0f, 0f); close() }
                    translate(x - k * 40 * u, fall) { scale(1.5f * u, Offset.Zero) { drawPath(p, if (kind == "petal") c(0xF48FB1) else if (s[3] > .5f) c(0xF29A45) else c(0xD9612B)) } }
                }
                "bit" -> { val h = 9 * u; val col = c(0x5CFF8A).copy(alpha = 0.35f); if (s[3] > .5f) drawLine(col, Offset(x, fall), Offset(x, fall + h), 1.6f * u) else drawOval(col, Offset(x - 3 * u, fall), Size(6 * u, h), style = Stroke(1.5f * u)) }
            }
        }
    }
}

private fun DrawScope.star(o: Offset, r: Float, col: Color) {
    val k = r * 0.2f
    drawPath(Path().apply { moveTo(o.x, o.y - r); quadraticTo(o.x + k, o.y - k, o.x + r, o.y); quadraticTo(o.x + k, o.y + k, o.x, o.y + r); quadraticTo(o.x - k, o.y + k, o.x - r, o.y); quadraticTo(o.x - k, o.y - k, o.x, o.y - r); close() }, col)
}

/** Bilgisayardaki kapsulun surati. Dokununca guler, ust uste dokununca kizar. */
@Composable
fun Face(mood: String, style: String, eyeStyle: String, modifier: Modifier, wear: String = "") {
    var poke by remember { mutableStateOf<String?>(null) }
    var pokes by remember { mutableIntStateOf(0) }
    val pop = remember { Animatable(1f) }
    val blink = remember { Animatable(1f) }
    val scope = rememberCoroutineScope()
    LaunchedEffect(Unit) { while (true) { delay(2600L + Random.nextLong(3200)); blink.animateTo(0.1f, tween(80)); blink.animateTo(1f, tween(90)) } }
    LaunchedEffect(pokes) { if (pokes > 0) { delay(if (poke == "angry") 2600 else 900); poke = null; pokes = 0 } }
    val m = poke ?: mood
    LaunchedEffect(m) { pop.snapTo(if (m == "angry") 1.1f else 0.93f); pop.animateTo(1f, spring(Spring.DampingRatioMediumBouncy, Spring.StiffnessMedium)) }
    val label = L.t("Kapsülün suratı", "The capsule's face")
    Canvas(modifier.semantics { contentDescription = label }.pointerInput(Unit) {
        detectTapGestures(onPress = { scope.launch { pop.animateTo(0.92f, tween(70)); pop.animateTo(1f, spring(Spring.DampingRatioMediumBouncy)) } }) {
            if (poke != "angry") { pokes++; poke = if (pokes >= 5) "angry" else "happy" }
        }
    }) {
        pill(m, style, eyeStyle, wear, if (m in listOf("happy", "asleep")) 1f else blink.value, pop.value)
    }
}

/** Surati bulundugu alana ortalar (ekran ve widget ayni cizimi kullanir). */
fun DrawScope.pill(m: String, style: String, eyeStyle: String, wear: String, lid: Float, pop: Float) {
        val skin = Skins[style] ?: Plain
        val k = minOf(size.width / 66f, size.height / 32f)
        withTransform({ translate((size.width - 62 * k) / 2, (size.height - 28 * k) / 2); scale(k, k, Offset.Zero); scale(pop, pop, Offset(31f, 14f)) }) {
            val r = CornerRadius(14f)
            drawRoundRect(Color.Black.copy(alpha = 0.18f), Offset(0f, 1.6f), Size(62f, 28f), r)
            drawRoundRect(if (style in listOf("aurora", "sunset", "night")) Brush.horizontalGradient(skin.pill, 0f, 62f) else Brush.verticalGradient(skin.pill, 0f, 28f), Offset.Zero, Size(62f, 28f), r)
            drawRoundRect(skin.line.copy(alpha = 0.7f), Offset(0.4f, 0.4f), Size(61.2f, 27.2f), r, style = Stroke(0.8f))
            face(m, skin, if (style == "newyear" && wear in listOf("rain", "party")) "" else style, if (eyeStyle == "robot" && style == "terminal") "pixel" else eyeStyle, lid)
            wear(m, wear, skin)
        }
}

/** Havaya ve gune gore kiyafet: semsiye, atki, gunes gozlugu, dogum gunu sapkasi. */
private fun DrawScope.wear(m: String, w: String, skin: Skin) {
    when (w) {
        "rain" -> translate(3.6f, 4.6f) { rotate(-14f, Offset.Zero) {
            drawPath(Path().apply { moveTo(6f, 5f); lineTo(6f, 10.6f); quadraticTo(6f, 12.4f, 7.5f, 12.4f); quadraticTo(8.8f, 12.4f, 8.8f, 11f) }, if (skin.dark) c(0xE8EDF2) else c(0x5A4A52), style = Stroke(1.1f, cap = StrokeCap.Round))
            drawPath(Path().apply { moveTo(0f, 6f); cubicTo(0f, -2f, 12f, -2f, 12f, 6f); quadraticTo(10f, 4.5f, 8f, 6f); quadraticTo(6f, 4.5f, 4f, 6f); quadraticTo(2f, 4.5f, 0f, 6f); close() }, c(0xFF6B6B))
        } }
        "cold" -> clipPath(Path().apply { addRoundRect(androidx.compose.ui.geometry.RoundRect(0.6f, 0.6f, 61.4f, 27.4f, CornerRadius(13.4f))) }) {
            drawPath(Path().apply { moveTo(6f, 22.4f); quadraticTo(31f, 27f, 56f, 22.4f); lineTo(56f, 29f); lineTo(6f, 29f); close() }, c(0xE5484D))
            drawPath(Path().apply { moveTo(41f, 23.6f); lineTo(46.6f, 22.6f); lineTo(48.6f, 29f); lineTo(42f, 29f); close() }, c(0xB9313A))
            for (x in listOf(18f, 25f, 36f)) drawLine(Color.White.copy(alpha = .82f), Offset(x, 22.8f), Offset(x + 1.8f, 29f), 1.4f)
        }
        "sun" -> if (m == "normal" || m == "happy") {
            val f = if (skin.dark) c(0xF4F7FA) else c(0x15181C)
            for (d in listOf(-1, 1)) {
                val x = 31f + d * 9.5f - 7.7f
                drawRoundRect(Brush.verticalGradient(listOf(c(0x2B2F4A), c(0xC25B3F)), 5.3f, 15.7f), Offset(x, 5.3f), Size(15.4f, 10.4f), CornerRadius(4.4f)); drawRoundRect(f, Offset(x, 5.3f), Size(15.4f, 10.4f), CornerRadius(4.4f), style = Stroke(1f))
                drawLine(Color.White.copy(alpha = .6f), Offset(x + 3.1f, 10.7f), Offset(x + 5.7f, 7.7f), 1.2f, StrokeCap.Round)
            }
            drawLine(f, Offset(29f, 8.1f), Offset(33f, 8.1f), 1.3f)
        }
        "party" -> translate(1.8f, 9.6f) { rotate(-28f, Offset.Zero) { scale(.9f, Offset.Zero) {
            drawPath(Path().apply { moveTo(0f, 10f); lineTo(5.5f, -2f); lineTo(11f, 10f); quadraticTo(5.5f, 12f, 0f, 10f); close() }, c(0x8A6BFF))
            drawPath(Path().apply { moveTo(1.6f, 6.6f); lineTo(8.6f, 4.8f); lineTo(9.7f, 7.2f); lineTo(.6f, 9.2f); close() }, c(0xFFD36E)); drawCircle(c(0xFF6B8B), 2.1f, Offset(5.5f, -2.1f))
        } } }
    }
}

private fun DrawScope.face(m: String, skin: Skin, style: String, eyes: String, lid: Float) {
    val ink = when (m) { "angry" -> c(0xFF5A5A); "hot" -> c(0xFF7A55); else -> skin.eye }
    val line = Stroke(2.1f, cap = StrokeCap.Round)
    fun curve(x: Float, y: Float, w: Float, y0: Float, bend: Float, st: Stroke = line) = drawPath(Path().apply { moveTo(x - w, y + y0); quadraticTo(x, y + bend, x + w, y + y0) }, ink, style = st)
    for (d in listOf(-1, 1)) {
        val x = 31f + d * 9.5f; val y = 10.5f
        if (style in listOf("sakura", "snow", "newyear", "sunset", "autumn") && m != "angry" && m != "asleep") drawOval((if (style == "autumn") c(0xE8703A) else if (style == "sunset") c(0xFFB36B) else c(0xFF7FA8)).copy(alpha = 0.6f), Offset(31f + d * 15f - 2.75f, 14.9f), Size(5.5f, 3.2f))
        when (m) {
            "happy" -> curve(x, y, 4f, 1.8f, -3.6f)
            "asleep" -> curve(x, y, 4f, -0.6f, 3f)
            else -> scale((if (m == "focus") 0.72f else 1f), (if (m == "focus") 0.72f else 1f) * lid, Offset(x, y)) {
                when (eyes) {
                    "heart" -> translate(x, y) { drawPath(Path().apply { moveTo(0f, 4.6f); cubicTo(-6.2f, 0.6f, -5.4f, -4.7f, -2.5f, -4.7f); cubicTo(-1.1f, -4.7f, -0.2f, -3.7f, 0f, -2.9f); cubicTo(0.2f, -3.7f, 1.1f, -4.7f, 2.5f, -4.7f); cubicTo(5.4f, -4.7f, 6.2f, 0.6f, 0f, 4.6f); close() }, ink) }
                    "cat" -> translate(x, y) { drawPath(Path().apply { moveTo(-5f, 0f); cubicTo(-2.6f, -5.2f, 2.6f, -5.2f, 5f, 0f); cubicTo(2.6f, 5.2f, -2.6f, 5.2f, -5f, 0f); close() }, ink); drawOval(c(0x101317), Offset(-0.9f, -3.5f), Size(1.8f, 7f)) }
                    "pixel" -> for (i in -1..1) for (j in -1..1) drawRoundRect(ink.copy(alpha = if (i != 0 && j != 0) 0.35f else 1f), Offset(x + i * 3.3f - 1.3f, y + j * 3.3f - 1.3f), Size(2.6f, 2.6f), CornerRadius(0.5f))
                    else -> drawRoundRect(ink, Offset(x - 4.25f, y - 5.25f), Size(8.5f, 10.5f), CornerRadius(4.2f))
                }
            }
        }
        if (m == "angry") drawLine(ink, Offset(31f + d * 14.5f, 2.9f), Offset(31f + d * 6f, 5.3f), 1.8f, StrokeCap.Round)
        if (m == "focus") drawRoundRect(if (skin.dark) c(0xF4F7FA) else c(0x101317), Offset(x - 8.2f, y - 7.5f), Size(16.4f, 15f), CornerRadius(6.5f), style = Stroke(1.4f))
    }
    val my = 21.5f
    when (m) {
        "happy" -> drawPath(Path().apply { moveTo(25f, my - 1.6f); quadraticTo(31f, my + 6.4f, 37f, my - 1.6f); close() }, ink)
        "asleep" -> drawLine(ink, Offset(28.6f, my + .8f), Offset(33.4f, my + .8f), 1.6f, StrokeCap.Round)
        "angry" -> curve(31f, my, 5f, 2.4f, -1.6f, Stroke(1.8f, cap = StrokeCap.Round))
        "hot" -> drawPath(Path().apply { moveTo(25f, my + .8f); quadraticTo(26.5f, my - 1f, 28f, my + .8f); quadraticTo(29.5f, my + 2.6f, 31f, my + .8f); quadraticTo(32.5f, my - 1f, 34f, my + .8f); quadraticTo(35.5f, my + 2.6f, 37f, my + .8f) }, ink, style = Stroke(1.5f, cap = StrokeCap.Round))
        else -> curve(31f, my, 5f, -1f, 3.6f, Stroke(1.8f, cap = StrokeCap.Round))
    }
    if (m == "hot") for ((x, y) in listOf(51f to 16f, 11f to 9f)) drawPath(Path().apply { moveTo(x, y - 3.2f); cubicTo(x + 1.9f, y - .4f, x + 2f, y + 2.2f, x, y + 2.2f); cubicTo(x - 2f, y + 2.2f, x - 1.9f, y - .4f, x, y - 3.2f); close() }, c(0x8FD8FF))
    when (style) { // stilin susu
        "sakura" -> { for (i in 0..4) { val a = i * 2 * PI.toFloat() / 5; drawCircle(if (i % 2 == 0) c(0xF48FB1) else c(0xF7A3C1), 1.9f, Offset(51.5f + 2.6f * sin(a), 6f - 2.6f * cos(a))) }; drawCircle(c(0xFFD36E), 1.2f, Offset(51.5f, 6f)) }
        "snow" -> for (i in 0..2) { val a = i * PI.toFloat() / 3; drawLine(c(0x7FB8D8), Offset(52.5f - 3.5f * cos(a), 6.5f - 3.5f * sin(a)), Offset(52.5f + 3.5f * cos(a), 6.5f + 3.5f * sin(a)), 0.9f, StrokeCap.Round) }
        "night", "aurora", "neon" -> { star(Offset(52.5f, 7f), 2.8f, if (style == "aurora") c(0xD9C2FF) else c(0xFFF1C2)); star(Offset(10f, 21f), 1.6f, if (style == "aurora") c(0x9CFFDD) else c(0xFFF1C2)) }
        "ocean" -> { drawCircle(c(0xD6F5FF), 3f, Offset(52f, 6f), style = Stroke(0.8f)); drawCircle(c(0xD6F5FF), 1.8f, Offset(55.8f, 12.8f), style = Stroke(0.7f)) }
        "sunset" -> { drawArc(c(0xFFD36E), 180f, 180f, true, Offset(47f, 3f), Size(8f, 8f)); drawLine(c(0xFFD36E), Offset(46f, 8.6f), Offset(56f, 8.6f), 0.9f, StrokeCap.Round) }
        "autumn" -> drawPath(Path().apply { moveTo(46.800f, 9.700f); cubicTo(46f, 5f, 49f, 1.800f, 54.600f, 1.800f); cubicTo(54.600f, 7.400f, 51.200f, 10.400f, 46.800f, 9.700f); close() }, c(0xF29A45))
        "terminal" -> drawRect(c(0x5CFF8A), Offset(52f, 17f), Size(3.5f, 7f))
        "newyear" -> translate(-2f, 6f) { rotate(-30f, Offset.Zero) { drawPath(Path().apply { moveTo(0f, 8f); lineTo(5f, -1f); lineTo(11f, 8f); close() }, c(0xE53950)); drawRoundRect(Color.White, Offset(-1f, 7f), Size(13f, 3.2f), CornerRadius(1.6f)); drawCircle(Color.White, 1.7f, Offset(5f, -0.9f)) } }
    }
}
