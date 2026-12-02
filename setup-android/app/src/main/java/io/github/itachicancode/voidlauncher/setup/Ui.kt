package io.github.itachicancode.voidlauncher.setup

import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.view.Gravity
import android.view.View
import android.widget.Button
import android.widget.LinearLayout
import android.widget.TextView

/** Small view factory so the screens read like a layout description. Dark theme matching the launcher. */
class Ui(private val ctx: Context) {
    private val density = ctx.resources.displayMetrics.density
    fun dp(v: Int): Int = (v * density).toInt()

    companion object {
        val BG = Color.parseColor("#0B0E1A")
        val CARD = Color.parseColor("#151A2E")
        val STROKE = Color.parseColor("#262D4A")
        val ACCENT = Color.parseColor("#7C5CFF")
        val LILAC = Color.parseColor("#B9A8FF")
        val MUTED = Color.parseColor("#B8BCD0")
        val OK = Color.parseColor("#3DDC84")
        val BAD = Color.parseColor("#FF6B6B")
        val BAR_OFF = Color.parseColor("#2A3050")
    }

    fun shape(fill: Int, radiusDp: Int, stroke: Int = 0, oval: Boolean = false): GradientDrawable = GradientDrawable().apply {
        if (oval) shape = GradientDrawable.OVAL else cornerRadius = radiusDp * density
        setColor(fill)
        if (stroke != 0) setStroke(dp(1), stroke)
    }

    fun text(s: String, size: Float, color: Int = Color.WHITE, bold: Boolean = false): TextView = TextView(ctx).apply {
        text = s
        textSize = size
        setTextColor(color)
        if (bold) setTypeface(typeface, Typeface.BOLD)
        setLineSpacing(0f, 1.15f)
    }

    fun title(s: String) = text(s, 26f, Color.WHITE, true)
    fun heading(s: String) = text(s, 18f, Color.WHITE, true)
    fun body(s: String) = text(s, 16f, MUTED)
    fun bullet(s: String) = text("\u2022  $s", 16f, MUTED)

    fun space(h: Int): View = View(ctx).apply { layoutParams = LinearLayout.LayoutParams(1, dp(h)) }

    private fun lp(top: Int = 0) = LinearLayout.LayoutParams(
        LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT
    ).apply { topMargin = dp(top) }

    /** A rounded panel holding [views] stacked vertically. */
    fun card(vararg views: View): LinearLayout = LinearLayout(ctx).apply {
        orientation = LinearLayout.VERTICAL
        background = shape(CARD, 16, STROKE)
        setPadding(dp(16), dp(16), dp(16), dp(16))
        views.forEachIndexed { i, v -> addView(v, lp(if (i == 0) 0 else 10)) }
    }

    /** A page: [views] stacked with even spacing and screen padding. */
    fun page(vararg views: View): LinearLayout = LinearLayout(ctx).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(dp(20), dp(8), dp(20), dp(24))
        views.forEachIndexed { i, v -> addView(v, lp(if (i == 0) 0 else 14)) }
    }

    /** "1  Do this" row with a numbered badge. */
    fun stepRow(n: Int, s: String): LinearLayout = LinearLayout(ctx).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.TOP
        val badge = text(n.toString(), 14f, Color.WHITE, true).apply {
            gravity = Gravity.CENTER
            background = shape(ACCENT, 0, 0, true)
        }
        addView(badge, LinearLayout.LayoutParams(dp(28), dp(28)))
        addView(text(s, 16f, Color.WHITE), LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f).apply {
            marginStart = dp(12)
        })
    }

    fun button(label: String, primary: Boolean, onClick: () -> Unit): Button = Button(ctx).apply {
        text = label
        isAllCaps = false
        textSize = 16f
        setTextColor(Color.WHITE)
        setTypeface(typeface, Typeface.BOLD)
        background = if (primary) shape(ACCENT, 14) else shape(CARD, 14, STROKE)
        minimumHeight = dp(52)
        setPadding(dp(16), dp(8), dp(16), dp(8))
        setOnClickListener { onClick() }
    }
}
