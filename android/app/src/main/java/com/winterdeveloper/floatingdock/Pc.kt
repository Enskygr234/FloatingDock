package com.winterdeveloper.floatingdock

import android.content.Context
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import org.json.JSONArray
import org.json.JSONObject

/** Bilgisayarin durumu (v2.2): yalniz bu ekran acikken gelir. */
data class PcInfo(
    val cpu: Int, val ram: Int, val ramUsed: Double, val ramTotal: Int, val temp: Int, val heavy: String, val heavyPct: Int, val hot: Boolean,
    val style: String, val styles: List<Pair<String, String>>, val eyes: String, val input: Boolean, val pomo: Pomo, val wear: String = "",
)
data class Pomo(val on: Boolean = false, val rest: Boolean = false, val round: Int = 0, val left: Int = 0, val total: Int = 0, val paused: Boolean = false, val today: Int = 0, val work: Int = 25)

fun parsePc(m: JSONObject): PcInfo {
    val s = m.optJSONArray("styles") ?: JSONArray()
    val p = m.optJSONObject("pomo") ?: JSONObject()
    return PcInfo(
        m.optInt("cpu"), m.optInt("ram"), m.optDouble("ramu", 0.0), m.optDouble("ramt", 0.0).toInt(), m.optInt("temp", -1), m.optString("heavy"), m.optInt("hp"), m.optBoolean("hot"),
        m.optString("style", "classic"), (0 until s.length()).mapNotNull { i -> s.optJSONArray(i)?.let { it.optString(0) to it.optString(1) } }, m.optString("eyes", "robot"), m.optBoolean("input"),
        Pomo(p.optBoolean("on"), p.optBoolean("rest"), p.optInt("round"), p.optInt("left"), p.optInt("total"), p.optBoolean("paused"), p.optInt("today"), p.optInt("work", 25)), m.optString("wear"),
    )
}

/** Bilgisayarin dock'una sabitlenmis uygulama. */
class PcApp(val key: String, val name: String, val icon: ImageBitmap?)
fun parseApps(m: JSONObject): List<PcApp> {
    val a = m.optJSONArray("apps") ?: return emptyList()
    return (0 until a.length()).mapNotNull { a.optJSONObject(it) }.map { o ->
        val img = try { android.util.Base64.decode(o.optString("i"), 0).let { android.graphics.BitmapFactory.decodeByteArray(it, 0, it.size) }?.asImageBitmap() } catch (_: Exception) { null }
        PcApp(o.optString("k"), o.optString("n"), img)
    }
}

/** Gelen ve giden dosyalarin listesi (son 30). Dosyanin kendisi degil, yalniz adi ve yeri tutulur. */
object History {
    data class Item(val name: String, val incoming: Boolean, val time: Long, val uri: String)
    val version = mutableIntStateOf(0)
    private fun sp(c: Context) = c.applicationContext.getSharedPreferences("history", Context.MODE_PRIVATE)

    fun all(c: Context): List<Item> = try {
        val a = JSONArray(sp(c).getString("items", "[]"))
        (0 until a.length()).map { a.getJSONObject(it) }.map { Item(it.optString("n"), it.optBoolean("in"), it.optLong("t"), it.optString("u")) }
    } catch (_: Exception) { emptyList() }

    @Synchronized fun add(c: Context, name: String, incoming: Boolean, uri: String) {
        val l = (listOf(Item(name, incoming, System.currentTimeMillis(), uri)) + all(c)).take(30)
        sp(c).edit().putString("items", JSONArray(l.map { JSONObject().put("n", it.name).put("in", it.incoming).put("t", it.time).put("u", it.uri) }).toString()).apply()
        Link.ui { version.intValue++ }
    }
    fun clear(c: Context) { sp(c).edit().clear().apply(); version.intValue++ }
}

/** Bildirimi bilgisayara giden uygulamalar: gorulenler listelenir, istenmeyen kapatilir. */
object NotifApps {
    private fun sp(c: Context) = c.applicationContext.getSharedPreferences("notifapps", Context.MODE_PRIVATE)
    fun seen(c: Context, pkg: String, label: String) { if (sp(c).getString("n:$pkg", null) != label) sp(c).edit().putString("n:$pkg", label).apply() }
    fun muted(c: Context, pkg: String) = sp(c).getBoolean("m:$pkg", false)
    fun mute(c: Context, pkg: String, v: Boolean) { sp(c).edit().putBoolean("m:$pkg", v).apply(); Prefs.version.intValue++ }
    fun list(c: Context): List<Pair<String, String>> = sp(c).all.filterKeys { it.startsWith("n:") }.map { it.key.drop(2) to it.value.toString() }.sortedBy { it.second.lowercase() }
}
