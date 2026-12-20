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

/** Tiny view factory for the setup screens: one dark surface, one accent color, plenty of space. */
class Ui(private val ctx: Context) {
    private val density = ctx.resources.displayMetrics.density
    fun dp(v: Int): Int = (v * density).toInt()

    companion object {
        val BG = Color.parseColor("#0B0E1A")
        val LINE = Color.parseColor("#232949")
        val MUTED = Color.parseColor("#9AA0B8")
        val ACCENT = Color.parseColor("#7C5CFF")
        val OK = Color.parseColor("#3DDC84")
        val BAD = Color.parseColor("#FF6B6B")
    }

    fun shape(fill: Int, radiusDp: Int, stroke: Int = 0): GradientDrawable = GradientDrawable().apply {
        cornerRadius = radiusDp * density
        setColor(fill)
        if (stroke != 0) setStroke(dp(1), stroke)
    }

    fun text(s: String, size: Float, color: Int = Color.WHITE, bold: Boolean = false): TextView = TextView(ctx).apply {
        text = s
        textSize = size
        setTextColor(color)
        if (bold) setTypeface(typeface, Typeface.BOLD)
        setLineSpacing(0f, 1.2f)
    }

    fun title(s: String) = text(s, 28f, Color.WHITE, true)
    fun sub(s: String) = text(s, 16f, MUTED)

    private fun lp(top: Int) = LinearLayout.LayoutParams(
        LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT
    ).apply { topMargin = dp(top) }

    /** A screen: [views] stacked with generous spacing. The first gets none, the second a little more. */
    fun page(vararg views: View): LinearLayout = LinearLayout(ctx).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(dp(24), dp(12), dp(24), dp(24))
        views.forEachIndexed { i, v -> addView(v, lp(if (i == 0) 0 else if (i == 1) 8 else 20)) }
    }

    fun column(vararg views: View): LinearLayout = LinearLayout(ctx).apply {
        orientation = LinearLayout.VERTICAL
        views.forEachIndexed { i, v -> addView(v, lp(if (i == 0) 0 else 14)) }
    }

    /** "1  Do this": the number in the accent color, no boxes. */
    fun step(n: Int, s: String): LinearLayout = LinearLayout(ctx).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.TOP
        addView(text(n.toString(), 17f, ACCENT, true), LinearLayout.LayoutParams(dp(30), LinearLayout.LayoutParams.WRAP_CONTENT))
        addView(text(s, 17f, Color.WHITE), LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
    }

    fun divider(): View = View(ctx).apply { setBackgroundColor(LINE); layoutParams = LinearLayout.LayoutParams(-1, dp(1)) }

    fun primary(label: String, onClick: () -> Unit): Button = Button(ctx).apply {
        text = label
        isAllCaps = false
        textSize = 17f
        setTextColor(Color.WHITE)
        setTypeface(typeface, Typeface.BOLD)
        background = shape(ACCENT, 16)
        minimumHeight = dp(56)
        stateListAnimator = null
        setOnClickListener { onClick() }
    }

    fun outline(label: String, onClick: () -> Unit): Button = primary(label, onClick).apply {
        background = shape(BG, 16, LINE)
    }

    /** Plain tappable text (no box). */
    fun link(label: String, color: Int = ACCENT, onClick: () -> Unit): TextView = text(label, 16f, color).apply {
        setPadding(0, dp(10), 0, dp(10))
        setOnClickListener { onClick() }
    }
}
