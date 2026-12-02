package io.github.itachicancode.voidlauncher.setup

import android.app.Activity
import android.content.Intent
import android.graphics.Color
import android.net.Uri
import android.os.Bundle
import android.text.Editable
import android.text.InputType
import android.text.TextWatcher
import android.view.Gravity
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import java.io.File

/**
 * Phone companion with a guided, four-step setup:
 * 1 Welcome, 2 Prepare the TV (developer options), 3 Find the TV on Wi-Fi, 4 Install with a live checklist.
 */
class MainActivity : Activity() {

    private lateinit var ui: Ui
    private lateinit var scroll: ScrollView
    private lateinit var back: Button
    private lateinit var next: Button
    private val bars = ArrayList<View>()
    private val prefs by lazy { getSharedPreferences("setup", MODE_PRIVATE) }

    private var page = 0
    private var tvIp = ""
    private var scanning = false
    private var installing = false
    private var installed = false
    private val foundTvs = ArrayList<String>()

    // Step 3 widgets
    private var scanStatus: TextView? = null
    private var deviceList: LinearLayout? = null
    private var ipInput: EditText? = null
    private var ipHint: TextView? = null

    // Step 4 widgets
    private val stageIcons = ArrayList<TextView>()
    private var installBtn: Button? = null
    private var resultBox: LinearLayout? = null
    private var logView: TextView? = null

    private val stageLabels = listOf(
        "Download Void Launcher", "Connect to your TV", "Install on your TV", "Try to make it the home screen"
    )

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        ui = Ui(this)
        window.statusBarColor = Ui.BG
        window.navigationBarColor = Ui.BG
        tvIp = prefs.getString("ip", "") ?: ""

        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Ui.BG)
        }

        // Header: logo, name, progress bars
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(ui.dp(20), ui.dp(24), ui.dp(20), ui.dp(12))
        }
        header.addView(ImageView(this).apply { setImageResource(R.drawable.ic_launcher) }, LinearLayout.LayoutParams(ui.dp(40), ui.dp(40)))
        header.addView(ui.text("Void Launcher Setup", 20f, Color.WHITE, true), LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT
        ).apply { marginStart = ui.dp(12) })
        root.addView(header)

        val barRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(ui.dp(17), 0, ui.dp(17), ui.dp(8))
        }
        repeat(4) {
            val b = View(this)
            bars.add(b)
            barRow.addView(b, LinearLayout.LayoutParams(0, ui.dp(5), 1f).apply { setMargins(ui.dp(3), 0, ui.dp(3), 0) })
        }
        root.addView(barRow)

        scroll = ScrollView(this).apply { isFillViewport = true; overScrollMode = View.OVER_SCROLL_NEVER }
        root.addView(scroll, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, 0, 1f))

        // Footer navigation
        val nav = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(ui.dp(20), ui.dp(8), ui.dp(20), ui.dp(20))
        }
        back = ui.button("Back", false) { if (!installing && page > 0) showPage(page - 1) }
        next = ui.button("Next", true) {
            when (page) {
                0, 1 -> showPage(page + 1)
                2 -> { prefs.edit().putString("ip", tvIp).apply(); showPage(3) }
                else -> finish()
            }
        }
        nav.addView(back, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f).apply { marginEnd = ui.dp(8) })
        nav.addView(next, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1.6f))
        root.addView(nav)

        setContentView(root)
        showPage(0)
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        if (!installing && page > 0) showPage(page - 1) else super.onBackPressed()
    }

    private fun showPage(i: Int) {
        page = i
        val v = when (i) {
            0 -> pageWelcome()
            1 -> pagePrepare()
            2 -> pageFind()
            else -> pageInstall()
        }
        scroll.removeAllViews()
        v.alpha = 0f
        scroll.addView(v)
        v.animate().alpha(1f).setDuration(220).start()
        scroll.scrollTo(0, 0)
        bars.forEachIndexed { idx, b -> b.background = ui.shape(if (idx <= i) Ui.ACCENT else Ui.BAR_OFF, 3) }
        updateNav()
    }

    private fun updateNav() {
        back.visibility = if (page == 0) View.INVISIBLE else View.VISIBLE
        back.isEnabled = !installing
        back.alpha = if (installing) 0.4f else 1f
        next.text = listOf("Get started", "I've done this", "Continue", "Finish")[page]
        val enabled = when (page) {
            2 -> Installer.parseTarget(tvIp) != null
            3 -> installed
            else -> true
        }
        next.isEnabled = enabled
        next.alpha = if (enabled) 1f else 0.4f
    }

    // ---------------------------------------------------------------- Step 1
    private fun pageWelcome(): View = ui.page(
        ui.title("Put Void Launcher on your TV"),
        ui.body("This guide installs Void Launcher on your Android TV or Google TV in about 3 minutes. No cables and no computer needed."),
        ui.card(
            ui.heading("What you'll need"),
            ui.bullet("Your TV and its remote"),
            ui.bullet("This phone, on the same Wi-Fi as the TV"),
            ui.bullet("About 3 minutes")
        ),
        ui.card(
            ui.heading("What happens next"),
            ui.stepRow(1, "You switch on debugging on the TV (we show you how)."),
            ui.stepRow(2, "We find your TV on your Wi-Fi."),
            ui.stepRow(3, "We install Void Launcher on your TV and try to make it your home screen.")
        )
    )

    // ---------------------------------------------------------------- Step 2
    private fun pagePrepare(): View = ui.page(
        ui.title("Turn on debugging on your TV"),
        ui.body("Do this once, using your TV remote. Menu names differ a little between TV brands."),
        ui.card(
            ui.stepRow(1, "Open Settings on your TV."),
            ui.stepRow(2, "Go to Device Preferences, then About (on some TVs: System, then About)."),
            ui.stepRow(3, "Select \"Android TV OS build\" (or \"Build\") and press OK 7 times, until it says \"You are now a developer\"."),
            ui.stepRow(4, "Press Back, then open Developer options."),
            ui.stepRow(5, "Turn on USB debugging. If you also see \"Network debugging\" or \"ADB debugging over network\", turn that on too.")
        ),
        ui.card(
            ui.heading("Good to know"),
            ui.body("Only a pairing-code mode called \"Wireless debugging\" is not supported. If your TV only has that, install by USB stick instead (button below)."),
            ui.button("Open the download page", false) {
                try { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(Installer.RELEASES_URL))) } catch (_: Throwable) {}
            }
        )
    )

    // ---------------------------------------------------------------- Step 3
    private fun pageFind(): View {
        val status = ui.body(if (foundTvs.isEmpty()) "Make sure the TV is on, then scan your Wi-Fi." else "Tap your TV to select it.")
        scanStatus = status
        val list = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        deviceList = list
        val scanBtn = ui.button("Scan my Wi-Fi for TVs", true) { startScan() }

        val input = EditText(this).apply {
            hint = "For example 192.168.1.50"
            setHintTextColor(Color.parseColor("#6B7090"))
            setTextColor(Color.WHITE)
            textSize = 18f
            inputType = InputType.TYPE_CLASS_PHONE
            background = ui.shape(Ui.BG, 12, Ui.STROKE)
            setPadding(ui.dp(14), ui.dp(12), ui.dp(14), ui.dp(12))
            setText(tvIp)
            addTextChangedListener(object : TextWatcher {
                override fun beforeTextChanged(s: CharSequence?, st: Int, c: Int, a: Int) {}
                override fun onTextChanged(s: CharSequence?, st: Int, b: Int, c: Int) {}
                override fun afterTextChanged(s: Editable?) {
                    tvIp = s.toString().trim()
                    refreshHint()
                    updateNav()
                }
            })
        }
        ipInput = input
        val hint = ui.text("", 14f, Ui.MUTED)
        ipHint = hint

        val v = ui.page(
            ui.title("Find your TV"),
            ui.body("Your phone and TV must be on the same Wi-Fi."),
            ui.card(ui.heading("Automatic"), scanBtn, status, list),
            ui.card(
                ui.heading("Or type the TV's IP address"),
                ui.body("On the TV: Settings, Network & Internet, then your Wi-Fi network. The IP address is shown there."),
                input,
                hint
            )
        )
        refreshDevices()
        refreshHint()
        return v
    }

    private fun refreshHint() {
        val h = ipHint ?: return
        when {
            tvIp.isEmpty() -> { h.text = ""; }
            Installer.parseTarget(tvIp) != null -> { h.text = "\u2713 Looks good"; h.setTextColor(Ui.OK) }
            else -> { h.text = "That doesn't look like an IP address. It should look like 192.168.1.50"; h.setTextColor(Ui.BAD) }
        }
    }

    private fun refreshDevices() {
        val list = deviceList ?: return
        list.removeAllViews()
        foundTvs.forEach { ip ->
            val selected = ip == tvIp
            val row = ui.text("\uD83D\uDCFA  $ip" + if (selected) "   \u2713" else "", 17f, Color.WHITE, selected).apply {
                background = ui.shape(if (selected) Ui.ACCENT else Ui.BG, 12, if (selected) Ui.ACCENT else Ui.STROKE)
                setPadding(ui.dp(14), ui.dp(14), ui.dp(14), ui.dp(14))
                setOnClickListener { tvIp = ip; ipInput?.setText(ip); refreshDevices(); updateNav() }
            }
            list.addView(row, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply { topMargin = ui.dp(8) })
        }
    }

    private fun startScan() {
        if (scanning) return
        val me = Scanner.localIpv4()
        if (me == null) {
            scanStatus?.text = "Couldn't detect your Wi-Fi network. Turn on Wi-Fi, or type the TV's IP address below."
            return
        }
        scanning = true
        foundTvs.clear()
        refreshDevices()
        scanStatus?.text = "Scanning your Wi-Fi..."
        Thread {
            Scanner.scan(
                me,
                onFound = { ip -> runOnUiThread { if (!foundTvs.contains(ip)) { foundTvs.add(ip); refreshDevices() } } },
                onProgress = { done, total -> if (done % 10 == 0 || done == total) runOnUiThread { if (page == 2) scanStatus?.text = "Scanning your Wi-Fi... $done of $total" } }
            )
            runOnUiThread {
                scanning = false
                if (page == 2) scanStatus?.text =
                    if (foundTvs.isEmpty()) "No TV found. Check that debugging is on (previous step), then scan again, or type the IP address."
                    else "Found ${foundTvs.size}. Tap your TV to select it."
            }
        }.start()
    }

    // ---------------------------------------------------------------- Step 4
    private fun pageInstall(): View {
        stageIcons.clear()
        val checklist = ui.card()
        stageLabels.forEach { label ->
            val icon = ui.text("\u25CB", 18f, Ui.MUTED, true)
            stageIcons.add(icon)
            val row = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
            row.addView(icon, LinearLayout.LayoutParams(ui.dp(28), LinearLayout.LayoutParams.WRAP_CONTENT))
            row.addView(ui.text(label, 16f, Color.WHITE))
            checklist.addView(row, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply { topMargin = ui.dp(10) })
        }
        val btn = ui.button(if (installed) "Install again" else "Install now", true) { runInstall() }
        installBtn = btn
        val result = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; visibility = View.GONE }
        resultBox = result
        val log = ui.text("", 12f, Ui.MUTED).apply { visibility = View.GONE; setTextIsSelectable(true) }
        logView = log
        val toggle = ui.text("Show details", 14f, Ui.LILAC).apply {
            setOnClickListener {
                log.visibility = if (log.visibility == View.GONE) View.VISIBLE else View.GONE
                text = if (log.visibility == View.GONE) "Show details" else "Hide details"
            }
        }
        return ui.page(
            ui.title("Install on $tvIp"),
            ui.card(
                ui.heading("Watch your TV"),
                ui.body("When you tap Install, a window appears on the TV: \"Allow USB debugging?\". Tick \"Always allow\" and choose Allow.")
            ),
            checklist,
            btn,
            result,
            toggle,
            log
        )
    }

    private fun mark(i: Int, state: Char) = runOnUiThread {
        val icon = stageIcons.getOrNull(i) ?: return@runOnUiThread
        when (state) {
            'a' -> { icon.text = "\u25CF"; icon.setTextColor(Ui.ACCENT) }
            'd' -> { icon.text = "\u2713"; icon.setTextColor(Ui.OK) }
            'f' -> { icon.text = "\u2715"; icon.setTextColor(Ui.BAD) }
            else -> { icon.text = "\u25CB"; icon.setTextColor(Ui.MUTED) }
        }
    }

    private fun log(msg: String) = runOnUiThread { logView?.append(msg + "\n") }

    private fun runInstall() {
        val target = Installer.parseTarget(tvIp) ?: return
        installing = true
        installed = false
        updateNav()
        installBtn?.isEnabled = false
        installBtn?.alpha = 0.4f
        resultBox?.visibility = View.GONE
        resultBox?.removeAllViews()
        logView?.text = ""
        repeat(stageLabels.size) { mark(it, 'p') }

        Thread {
            var current = 0
            try {
                mark(0, 'a'); log("Downloading ${Installer.APK_URL}")
                val apk = File(cacheDir, "VoidLauncher.apk")
                Installer.download(Installer.APK_URL, apk)
                log("Downloaded ${apk.length() / 1024} KB")
                mark(0, 'd')
                val homeSet = Installer.install(
                    target.first, target.second, Installer.keyPair(filesDir), apk, ::log
                ) { stage ->
                    when (stage) {
                        Installer.Stage.CONNECTING -> { current = 1; mark(1, 'a'); log("Connecting to ${target.first}:${target.second}") }
                        Installer.Stage.INSTALLING -> { mark(1, 'd'); current = 2; mark(2, 'a') }
                        Installer.Stage.SETTING_HOME -> { mark(2, 'd'); current = 3; mark(3, 'a') }
                    }
                }
                mark(3, 'd')
                runOnUiThread { showResult(true, homeSet) }
            } catch (t: Throwable) {
                mark(current, 'f')
                log("Error: ${t.javaClass.simpleName}: ${t.message}")
                runOnUiThread { showResult(false, false, Installer.explain(t)) }
            }
        }.start()
    }

    private fun showResult(ok: Boolean, homeSet: Boolean, error: String = "") {
        installing = false
        installed = ok
        installBtn?.isEnabled = true
        installBtn?.alpha = 1f
        installBtn?.text = if (ok) "Install again" else "Try again"
        val box = resultBox ?: return
        box.removeAllViews()
        box.visibility = View.VISIBLE
        if (ok && homeSet) {
            box.addView(ui.card(
                ui.text("All set!", 22f, Ui.OK, true),
                ui.body("Void Launcher is now your home screen."),
                ui.stepRow(1, "Press the Home button on the TV remote any time to come back to it."),
                ui.stepRow(2, "Highlight an app and long-press OK (or press Menu) to pin it to Favorites.")
            ))
        } else if (ok) {
            box.addView(ui.card(
                ui.text("Installed!", 22f, Ui.OK, true),
                ui.body("Most Android TVs keep their own home screen when you press Home, so Void Launcher is not the Home button yet. You can still use it right now:"),
                ui.stepRow(1, "On the TV, open your apps list (the Apps row or All apps)."),
                ui.stepRow(2, "Select Void Launcher."),
                ui.stepRow(3, "Highlight an app and long-press OK (or press Menu) to pin it to Favorites."),
                ui.body("Want the Home button to open Void Launcher too? On many TVs that works with one reversible command. Tap below for the step-by-step guide."),
                ui.button("Open the Home button guide", false) {
                    try { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(Installer.GUIDE_URL))) } catch (_: Throwable) {}
                }
            ))
        } else {
            box.addView(ui.card(
                ui.text("That didn't work", 20f, Ui.BAD, true),
                ui.body(error),
                ui.body("Tap Try again when you're ready. Open Show details below if you need to report a problem.")
            ))
        }
        updateNav()
    }
}
