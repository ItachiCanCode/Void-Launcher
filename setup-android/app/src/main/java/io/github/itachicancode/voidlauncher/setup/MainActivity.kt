package io.github.itachicancode.voidlauncher.setup

import android.app.Activity
import android.app.AlertDialog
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
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import java.io.File

/**
 * Three calm screens: 1 Get your TV ready, 2 Choose your TV, 3 Install.
 * After installing, an optional tool can make the Home button open Void Launcher (and undo it).
 */
class MainActivity : Activity() {

    private lateinit var ui: Ui
    private lateinit var body: ScrollView
    private lateinit var counter: TextView
    private lateinit var primary: Button
    private lateinit var secondary: TextView
    private val prefs by lazy { getSharedPreferences("setup", MODE_PRIVATE) }

    private var page = 0
    private var tvIp = ""
    private var scanning = false
    private var scanned = false
    private var installing = false
    private var installed = false
    private var failed = false
    private val found = ArrayList<String>()

    // screen 2
    private var scanStatus: TextView? = null
    private var deviceList: LinearLayout? = null
    private var ipInput: EditText? = null
    private var ipHint: TextView? = null

    // screen 3
    private val stageIcons = ArrayList<TextView>()
    private var resultBox: LinearLayout? = null
    private var details: TextView? = null

    private val stageLabels = listOf("Download and check Void Launcher", "Connect to your TV", "Install", "Finish")

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        ui = Ui(this)
        window.statusBarColor = Ui.BG
        window.navigationBarColor = Ui.BG
        tvIp = prefs.getString("ip", "") ?: ""

        val root = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setBackgroundColor(Ui.BG) }

        val bar = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            setPadding(ui.dp(24), ui.dp(22), ui.dp(24), ui.dp(4))
        }
        bar.addView(ui.text("VOID LAUNCHER", 13f, Ui.MUTED, true).apply { letterSpacing = 0.15f },
            LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
        counter = ui.text("", 13f, Ui.MUTED)
        bar.addView(counter)
        root.addView(bar)

        body = ScrollView(this).apply { isFillViewport = true; overScrollMode = View.OVER_SCROLL_NEVER }
        root.addView(body, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, 0, 1f))

        val footer = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(ui.dp(24), ui.dp(8), ui.dp(24), ui.dp(16))
        }
        primary = ui.primary("Next") { onPrimary() }
        footer.addView(primary, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT))
        secondary = ui.link("Back", Ui.MUTED) { onSecondary() }.apply { gravity = Gravity.CENTER }
        footer.addView(secondary, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT))
        root.addView(footer)

        setContentView(root)
        showPage(0)
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        if (!installing && page > 0) showPage(page - 1) else super.onBackPressed()
    }

    // ---------------------------------------------------------------- navigation
    private fun onPrimary() {
        when (page) {
            0 -> showPage(1)
            1 -> if (Installer.parseTarget(tvIp) != null) { prefs.edit().putString("ip", tvIp).apply(); showPage(2) }
            else -> if (installed) finish() else if (!installing) runInstall()
        }
    }

    private fun onSecondary() {
        if (!installing && page > 0) showPage(page - 1)
    }

    private fun showPage(i: Int) {
        page = i
        val v = when (i) { 0 -> pageReady(); 1 -> pageChoose(); else -> pageInstall() }
        body.removeAllViews()
        v.alpha = 0f
        body.addView(v)
        v.animate().alpha(1f).setDuration(200).start()
        body.scrollTo(0, 0)
        counter.text = "${i + 1} / 3"
        updateNav()
        if (i == 1 && !scanned && !scanning) startScan()
        if (i == 2) runInstall()
    }

    private fun updateNav() {
        val ok = when (page) {
            1 -> Installer.parseTarget(tvIp) != null
            2 -> !installing
            else -> true
        }
        primary.text = when (page) {
            0 -> "Next"
            1 -> "Install on this TV"
            else -> if (installing) "Installing..." else if (installed) "Done" else if (failed) "Try again" else "Install"
        }
        primary.isEnabled = ok
        primary.alpha = if (ok) 1f else 0.4f
        secondary.visibility = if (page == 0) View.INVISIBLE else View.VISIBLE
        secondary.alpha = if (installing) 0.3f else 1f
    }

    private fun open(url: String) {
        try { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url))) } catch (_: Throwable) {}
    }

    // ---------------------------------------------------------------- 1: get ready
    private fun pageReady(): View = ui.page(
        ui.title("Get your TV ready"),
        ui.sub("Turn on debugging once. It takes a minute."),
        ui.column(
            ui.step(1, "On your TV open Settings, then Device Preferences, then About."),
            ui.step(2, "Select \"Android TV OS build\" (or \"Build\") and press OK 7 times, until it says you are a developer."),
            ui.step(3, "Go back and open Developer options."),
            ui.step(4, "Turn on USB debugging. If you also see Network debugging, turn that on too.")
        ),
        ui.sub("Keep this phone on the same Wi-Fi as your TV."),
        ui.link("Open the full guide") { open(Installer.INSTALL_GUIDE_URL) }
    )

    // ---------------------------------------------------------------- 2: choose
    private fun pageChoose(): View {
        val status = ui.sub(if (scanning) "Looking for TVs on your Wi-Fi..." else if (found.isEmpty()) "No TV found yet." else "Select your TV.")
        scanStatus = status
        val list = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        deviceList = list

        val input = EditText(this).apply {
            hint = "For example 192.168.1.50"
            setHintTextColor(Color.parseColor("#5C6285"))
            setTextColor(Color.WHITE)
            textSize = 18f
            inputType = InputType.TYPE_CLASS_PHONE
            background = ui.shape(Ui.BG, 12, Ui.LINE)
            setPadding(ui.dp(14), ui.dp(12), ui.dp(14), ui.dp(12))
            setText(tvIp)
            addTextChangedListener(object : TextWatcher {
                override fun beforeTextChanged(s: CharSequence?, st: Int, c: Int, a: Int) {}
                override fun onTextChanged(s: CharSequence?, st: Int, b: Int, c: Int) {}
                override fun afterTextChanged(s: Editable?) { tvIp = s.toString().trim(); refreshHint(); refreshDevices(); updateNav() }
            })
        }
        ipInput = input
        val hint = ui.text("", 14f, Ui.MUTED)
        ipHint = hint
        val manual = ui.column(
            ui.sub("On the TV: Settings, Network & Internet, then your network. The IP address is shown there."),
            input, hint
        )
        manual.visibility = if (tvIp.isNotEmpty() && tvIp !in found) View.VISIBLE else View.GONE

        val parts = ArrayList<View>()
        parts += ui.title("Choose your TV")
        parts += status
        parts += list
        parts += ui.link("Scan again") { startScan() }
        parts += ui.link("Enter the address yourself") {
            manual.visibility = if (manual.visibility == View.VISIBLE) View.GONE else View.VISIBLE
        }
        parts += manual
        if (prefs.getString("stock", null) != null) {
            parts += ui.divider()
            parts += ui.link("Restore this TV's original home screen", Ui.MUTED) { confirmRestore() }
        }
        val v = ui.page(*parts.toTypedArray())
        refreshDevices()
        refreshHint()
        return v
    }

    private fun refreshHint() {
        val h = ipHint ?: return
        when {
            tvIp.isEmpty() -> h.text = ""
            Installer.parseTarget(tvIp) != null -> { h.text = "\u2713 Looks good"; h.setTextColor(Ui.OK) }
            else -> { h.text = "That doesn't look like an IP address (for example 192.168.1.50)"; h.setTextColor(Ui.BAD) }
        }
    }

    private fun refreshDevices() {
        val list = deviceList ?: return
        list.removeAllViews()
        found.forEach { ip ->
            val on = ip == tvIp
            val row = ui.text(if (on) "$ip   \u2713" else ip, 18f, Color.WHITE, on).apply {
                background = ui.shape(Ui.BG, 14, if (on) Ui.ACCENT else Ui.LINE)
                setPadding(ui.dp(16), ui.dp(16), ui.dp(16), ui.dp(16))
                setOnClickListener { tvIp = ip; ipInput?.setText(ip); refreshDevices(); updateNav() }
            }
            list.addView(row, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply { topMargin = ui.dp(10) })
        }
    }

    private fun startScan() {
        if (scanning) return
        val me = Scanner.localIpv4()
        if (me == null) {
            scanned = true
            scanStatus?.text = "Couldn't see your Wi-Fi. Turn on Wi-Fi, or enter the TV's address yourself."
            return
        }
        scanning = true
        scanned = true
        found.clear()
        refreshDevices()
        scanStatus?.text = "Looking for TVs on your Wi-Fi..."
        Thread {
            Scanner.scan(
                me,
                onFound = { ip ->
                    runOnUiThread {
                        if (!found.contains(ip)) {
                            found.add(ip)
                            if (found.size == 1 && Installer.parseTarget(tvIp) == null) { tvIp = ip; ipInput?.setText(ip) }
                            refreshDevices(); updateNav()
                        }
                    }
                },
                onProgress = { _, _ -> }
            )
            runOnUiThread {
                scanning = false
                if (page == 1) scanStatus?.text =
                    if (found.isEmpty()) "No TV found. Is debugging on (previous screen)? Scan again, or enter the address yourself."
                    else "Select your TV."
            }
        }.start()
    }

    // ---------------------------------------------------------------- 3: install
    private fun pageInstall(): View {
        stageIcons.clear()
        val rows = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        stageLabels.forEach { label ->
            val icon = ui.text("\u25CB", 18f, Ui.MUTED, true)
            stageIcons.add(icon)
            val row = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
            row.addView(icon, LinearLayout.LayoutParams(ui.dp(30), LinearLayout.LayoutParams.WRAP_CONTENT))
            row.addView(ui.text(label, 17f, Color.WHITE))
            rows.addView(row, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply { topMargin = ui.dp(14) })
        }
        val result = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        resultBox = result
        val log = ui.text("", 12f, Ui.MUTED).apply { visibility = View.GONE; setTextIsSelectable(true) }
        details = log
        val toggle = ui.link("Show details", Ui.MUTED) { }
        toggle.setOnClickListener {
            log.visibility = if (log.visibility == View.GONE) View.VISIBLE else View.GONE
            toggle.text = if (log.visibility == View.GONE) "Show details" else "Hide details"
        }
        return ui.page(
            ui.title("Installing"),
            ui.sub("On $tvIp. If your TV asks \"Allow USB debugging?\", tick Always allow and choose Allow."),
            rows, result, toggle, log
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

    private fun log(msg: String) = runOnUiThread { details?.append(msg + "\n") }

    private fun runInstall() {
        val target = Installer.parseTarget(tvIp) ?: return
        if (installing) return
        installing = true; installed = false; failed = false
        updateNav()
        resultBox?.removeAllViews()
        details?.text = ""
        repeat(stageLabels.size) { mark(it, 'p') }

        Thread {
            var current = 0
            try {
                mark(0, 'a'); log("Downloading ${Installer.APK_URL}")
                val apk = File(cacheDir, "VoidLauncher.apk")
                Installer.download(Installer.APK_URL, apk)
                log("Downloaded ${apk.length() / 1024} KB; checking it against the published checksum")
                Installer.verify(apk)
                log("Checksum OK")
                mark(0, 'd')
                val homeSet = Installer.install(target.first, target.second, Installer.keyPair(filesDir), apk, ::log) { stage ->
                    when (stage) {
                        Installer.Stage.CONNECTING -> { current = 1; mark(1, 'a'); log("Connecting to ${target.first}:${target.second}") }
                        Installer.Stage.INSTALLING -> { mark(1, 'd'); current = 2; mark(2, 'a') }
                        Installer.Stage.SETTING_HOME -> { mark(2, 'd'); current = 3; mark(3, 'a') }
                    }
                }
                mark(3, 'd')
                runOnUiThread { showResult(true, homeSet, "") }
            } catch (t: Throwable) {
                mark(current, 'f')
                log("Error: ${t.javaClass.simpleName}: ${t.message}")
                runOnUiThread { showResult(false, false, Installer.explain(t)) }
            }
        }.start()
    }

    private fun showResult(ok: Boolean, homeSet: Boolean, error: String) {
        installing = false; installed = ok; failed = !ok
        updateNav()
        val box = resultBox ?: return
        box.removeAllViews()
        fun add(v: View, top: Int = 16) = box.addView(v, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply { topMargin = ui.dp(top) })
        if (!ok) {
            add(ui.text("That didn't work", 20f, Ui.BAD, true), 24)
            add(ui.sub(error), 8)
        } else if (homeSet) {
            add(ui.text("All set", 20f, Ui.OK, true), 24)
            add(ui.sub("Void Launcher is your home screen. Press Home on your remote to use it."), 8)
        } else {
            add(ui.text("Installed", 20f, Ui.OK, true), 24)
            add(ui.sub("Open Void Launcher from your TV's apps list. Most TVs keep their own home screen on the Home button."), 8)
            add(ui.outline("Make it my Home button") { confirmHomeButton() }, 20)
            add(ui.sub("Optional, and you can undo it any time."), 8)
        }
        if (ok && prefs.getString("stock", null) != null) {
            add(ui.link("Restore this TV's original home screen", Ui.MUTED) { confirmRestore() }, 8)
        }
    }

    // ---------------------------------------------------------------- Home button tool
    private fun confirmHomeButton() {
        AlertDialog.Builder(this, android.R.style.Theme_DeviceDefault_Dialog_Alert)
            .setTitle("Make it your Home button?")
            .setMessage("Your TV's own home screen app will be switched off, so the Home button opens Void Launcher. " +
                "You can switch it back on from this app (\"Restore original home screen\"). Some TVs don't allow this; if so nothing is changed.")
            .setPositiveButton("Do it") { _, _ -> runHomeTool(restore = false) }
            .setNegativeButton("Cancel", null)
            .show()
    }

    private fun confirmRestore() {
        AlertDialog.Builder(this, android.R.style.Theme_DeviceDefault_Dialog_Alert)
            .setTitle("Restore the original home screen?")
            .setMessage("Your TV's own home screen app will be switched back on. Void Launcher stays installed.")
            .setPositiveButton("Restore") { _, _ -> runHomeTool(restore = true) }
            .setNegativeButton("Cancel", null)
            .show()
    }

    private fun runHomeTool(restore: Boolean) {
        val ip = (if (restore) prefs.getString("stock_ip", null) else null) ?: tvIp
        val target = Installer.parseTarget(ip)
        if (target == null) { toast("Enter your TV's address first."); return }
        toast(if (restore) "Restoring..." else "Working on your TV... this takes a few seconds")
        Thread {
            val r = try {
                val keys = Installer.keyPair(filesDir)
                if (restore) Installer.restoreHome(target.first, target.second, keys, prefs.getString("stock", "") ?: "")
                else Installer.makeHomeButton(target.first, target.second, keys)
            } catch (t: Throwable) {
                Installer.HomeResult(false, null, Installer.explain(t))
            }
            runOnUiThread {
                if (r.ok && !restore && r.stockPackage != null) prefs.edit().putString("stock", r.stockPackage).putString("stock_ip", tvIp).apply()
                if (r.ok && restore) prefs.edit().remove("stock").remove("stock_ip").apply()
                AlertDialog.Builder(this, android.R.style.Theme_DeviceDefault_Dialog_Alert)
                    .setMessage(r.message).setPositiveButton("OK", null).show()
                if (page == 2) showResult(true, false, "")
            }
        }.start()
    }

    private fun toast(s: String) = android.widget.Toast.makeText(this, s, android.widget.Toast.LENGTH_SHORT).show()
}
