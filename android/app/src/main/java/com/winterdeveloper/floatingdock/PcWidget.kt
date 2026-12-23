package com.winterdeveloper.floatingdock

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.res.ColorStateList
import android.graphics.Bitmap
import android.os.Build
import android.widget.RemoteViews
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Canvas
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.graphics.drawscope.CanvasDrawScope
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.LayoutDirection

/** Ana ekran widget'i: kapsulun surati, calan sarki, muzik tuslari ve kilit. Yalniz bir sey degisince cizilir. */
class PcWidget : AppWidgetProvider() {
    companion object {
        private const val CMD = "com.winterdeveloper.floatingdock.WIDGET_CMD"
        private var drawn = ""

        private fun bitmap(mood: String): Bitmap {
            val b = ImageBitmap(372, 180)
            CanvasDrawScope().draw(Density(1f), LayoutDirection.Ltr, Canvas(b), Size(372f, 180f)) { pill(mood, Prefs.lastStyle, Prefs.lastEyes, Link.pc.value?.wear ?: "", 1f, 1f) }
            return b.asAndroidBitmap()
        }

        fun views(c: Context): RemoteViews {
            Prefs.init(c)
            val on = Link.connected(); val m = Link.media.value
            val v = RemoteViews(c.packageName, R.layout.pc_widget)
            v.setImageViewBitmap(R.id.w_face, bitmap(if (!on) "asleep" else if (m?.playing == true) "happy" else "normal"))
            val title = m?.title?.takeIf { on && it.isNotEmpty() }
            v.setTextViewText(R.id.w_title, title ?: Prefs.faceName.ifEmpty { Link.savedName(c).ifEmpty { L.t("Bilgisayar", "Computer") } })
            v.setTextViewText(R.id.w_sub, if (!on) L.t("Bağlı değil, uyuyor", "Not connected") else if (title != null && m.artist.isNotEmpty()) m.artist else L.t("Bağlı", "Connected"))
            v.setImageViewResource(R.id.w_play, if (on && m?.playing == true) R.drawable.w_pause else R.drawable.w_play)
            // acik renkli stillerde beyaz yazi okunmaz: zemin koyu kalir
            val skin = Skins[Prefs.lastStyle]
            if (Build.VERSION.SDK_INT >= 31) v.setColorStateList(android.R.id.background, "setBackgroundTintList", ColorStateList.valueOf(if (skin != null && skin.dark) skin.back.last().toArgb() else 0xFF15181C.toInt()))
            for ((id, cmd) in listOf(R.id.w_prev to "prev", R.id.w_play to "play", R.id.w_next to "next", R.id.w_lock to "lock"))
                v.setOnClickPendingIntent(id, PendingIntent.getBroadcast(c, id, Intent(c, PcWidget::class.java).setAction(CMD).putExtra("c", cmd), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT))
            v.setOnClickPendingIntent(R.id.w_face, PendingIntent.getActivity(c, 3, Intent(c, LinkActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE))
            return v
        }

        fun refresh(c: Context, force: Boolean = false) {
            try {
                val w = AppWidgetManager.getInstance(c) ?: return
                val me = ComponentName(c, PcWidget::class.java)
                if (w.getAppWidgetIds(me).isEmpty()) return
                val m = Link.media.value
                val sig = listOf(Link.connected(), m?.title, m?.artist, m?.playing, Prefs.lastStyle, Prefs.lastEyes, Prefs.faceName, Link.pc.value?.wear).joinToString("|")
                if (sig == drawn && !force) return
                drawn = sig; w.updateAppWidget(me, views(c))
            } catch (_: Exception) { }
        }

        fun pin(c: Context): Boolean = try {
            val w = AppWidgetManager.getInstance(c)
            w.isRequestPinAppWidgetSupported && w.requestPinAppWidget(ComponentName(c, PcWidget::class.java), null, null)
        } catch (_: Exception) { false }
    }

    override fun onUpdate(c: Context, w: AppWidgetManager, ids: IntArray) { refresh(c, true); LinkService.start(c) }

    override fun onReceive(c: Context, i: Intent) {
        if (i.action != CMD) { super.onReceive(c, i); return }
        if (Link.connected()) Link.cmd(i.getStringExtra("c") ?: return) else LinkService.start(c)
    }
}
