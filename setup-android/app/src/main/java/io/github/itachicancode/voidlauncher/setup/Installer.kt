package io.github.itachicancode.voidlauncher.setup

import dadb.AdbKeyPair
import dadb.Dadb
import java.io.File
import java.net.ConnectException
import java.net.HttpURLConnection
import java.net.NoRouteToHostException
import java.net.SocketTimeoutException
import java.net.URL
import java.net.UnknownHostException
import java.security.MessageDigest

/** Install logic with no Android APIs, so it can be unit-tested against a real device or emulator. */
object Installer {
    const val RELEASES_URL = "https://github.com/ItachiCanCode/Void-Launcher/releases/latest"
    const val APK_URL = "$RELEASES_URL/download/VoidLauncher.apk"
    const val SUMS_URL = "$RELEASES_URL/download/SHA256SUMS.txt"
    const val LAUNCHER_PACKAGE = "io.github.itachicancode.voidlauncher"
    const val LAUNCHER_ACTIVITY = "$LAUNCHER_PACKAGE/.MainActivity"
    const val INSTALL_GUIDE_URL = "https://github.com/ItachiCanCode/Void-Launcher#install-on-your-tv"
    const val GUIDE_URL = "https://github.com/ItachiCanCode/Void-Launcher#make-it-your-home-button-advanced"

    /** Progress points while installing, so a UI can show a checklist. */
    enum class Stage { CONNECTING, INSTALLING, SETTING_HOME }

    fun download(url: String, out: File) {
        val c = URL(url).openConnection() as HttpURLConnection
        c.instanceFollowRedirects = true
        c.connectTimeout = 15000
        c.readTimeout = 30000
        if (c.responseCode != 200) {
            throw RuntimeException("Download failed: HTTP ${c.responseCode}")
        }
        c.inputStream.use { i -> out.outputStream().use { o -> i.copyTo(o) } }
    }

    /** Loads this app's ADB key from [dir], creating it on first use. */
    fun keyPair(dir: File): AdbKeyPair {
        val priv = File(dir, "adbkey")
        val pub = File(dir, "adbkey.pub")
        if (!priv.exists()) AdbKeyPair.generate(priv, pub)
        return AdbKeyPair.read(priv, pub)
    }

    /**
     * Installs [apk] on the TV at [host]:[port], asks Android to make Void Launcher the home app, opens the
     * home screen and then CHECKS what really opened. Returns true only if Void Launcher is on screen as the
     * home app. (Android often answers "Success" to the set-home command and still keeps its own home screen,
     * so the command's answer is not trusted.)
     */
    fun install(
        host: String,
        port: Int,
        keys: AdbKeyPair,
        apk: File,
        say: (String) -> Unit,
        onStage: (Stage) -> Unit = {}
    ): Boolean {
        onStage(Stage.CONNECTING)
        Dadb.create(host, port, keys).use { adb ->
            // Dadb connects lazily. Force the connection now, so "connecting" lasts until the TV has accepted us
            // (that is when the TV shows "Allow USB debugging?").
            adb.shell("echo connected")
            say("Connected.")
            onStage(Stage.INSTALLING)
            say("Installing...")
            try {
                adb.install(apk)
            } catch (t: Throwable) {
                // Some TVs reject the streaming install (and may drop the connection): fall back to the
                // classic "copy the file, then pm install", on a fresh connection.
                say("Direct install failed (${t.message}). Trying the classic method...")
                Dadb.create(host, port, keys).use { retry ->
                    val remote = "/data/local/tmp/voidlauncher.apk"
                    retry.push(apk, remote)
                    val r = retry.shell("pm install -r $remote")
                    retry.shell("rm $remote")
                    if (!r.allOutput.contains("Success")) throw RuntimeException("Install failed: " + r.allOutput.trim())
                }
            }
            say("Installed.")
            onStage(Stage.SETTING_HOME)
            try {
                val r = adb.shell("cmd package set-home-activity $LAUNCHER_ACTIVITY")
                say("set-home-activity: " + r.allOutput.trim())
            } catch (t: Throwable) {
                say("set-home-activity not available: ${t.message}")
            }
            adb.shell("am start -a android.intent.action.MAIN -c android.intent.category.HOME")
            Thread.sleep(2500)
            val top = adb.shell("dumpsys activity activities").allOutput
            val ours = top.lineSequence().any { it.contains("ResumedActivity", ignoreCase = true) && it.contains(LAUNCHER_PACKAGE) }
            say(if (ours) "Void Launcher is the home screen." else "The TV kept its own home screen.")
            return ours
        }
    }

    fun downloadText(url: String): String {
        val c = URL(url).openConnection() as HttpURLConnection
        c.instanceFollowRedirects = true
        c.connectTimeout = 15000
        c.readTimeout = 30000
        if (c.responseCode != 200) throw RuntimeException("Download failed: HTTP ${c.responseCode}")
        return c.inputStream.bufferedReader().use { it.readText() }
    }

    fun sha256(file: File): String {
        val md = MessageDigest.getInstance("SHA-256")
        file.inputStream().use { i ->
            val buf = ByteArray(64 * 1024)
            while (true) {
                val n = i.read(buf)
                if (n < 0) break
                md.update(buf, 0, n)
            }
        }
        return md.digest().joinToString("") { "%02x".format(it) }
    }

    /** Finds [name] in the text of a SHA256SUMS file ("<hash>  <name>" per line). */
    fun parseChecksum(sums: String, name: String): String? = sums.lineSequence()
        .map { it.trim().split(Regex("\\s+"), 2) }
        .firstOrNull { it.size == 2 && it[1].trimStart('*') == name }
        ?.get(0)?.lowercase()

    /** Refuses to continue unless [apk] matches the checksum published with the release. */
    fun verify(apk: File, name: String = "VoidLauncher.apk") {
        val expected = parseChecksum(downloadText(SUMS_URL), name)
            ?: throw RuntimeException("Couldn't verify the download: no checksum is published for $name")
        if (!sha256(apk).equals(expected, ignoreCase = true)) {
            throw RuntimeException("Checksum mismatch: the download is damaged or was changed")
        }
    }

    // ------------------------------------------------------------------ Home button tools

    data class HomeResult(val ok: Boolean, val stockPackage: String?, val message: String)

    private val packageName = Regex("^[A-Za-z][A-Za-z0-9_]*(\\.[A-Za-z0-9_]+)+$")
    fun isValidPackage(p: String) = packageName.matches(p)

    /** The app that owns the foreground, from `dumpsys activity activities` output. */
    fun parseResumedPackage(dumpsys: String): String? {
        val re = Regex("""u\d+\s+([A-Za-z0-9_.]+)/""")
        for (line in dumpsys.lineSequence()) {
            if (line.contains("ResumedActivity", ignoreCase = true)) re.find(line)?.let { return it.groupValues[1] }
        }
        return null
    }

    private fun foregroundAfterHomeKey(adb: Dadb): String? {
        adb.shell("input keyevent KEYCODE_HOME")
        Thread.sleep(3000)
        return parseResumedPackage(adb.shell("dumpsys activity activities").allOutput)
    }

    /**
     * Makes the Home button open Void Launcher by switching off the TV's own home screen app (reversible with
     * [restoreHome]). Checks first that the app is really a home screen, and switches it back on at once
     * if Void Launcher does not take over.
     */
    fun makeHomeButton(host: String, port: Int, keys: AdbKeyPair): HomeResult {
        Dadb.create(host, port, keys).use { adb ->
            val top = foregroundAfterHomeKey(adb)
                ?: return HomeResult(false, null, "Couldn't tell which home screen your TV uses.")
            if (top == LAUNCHER_PACKAGE) return HomeResult(true, null, "Void Launcher already opens when you press Home.")
            if (!isValidPackage(top) || top == "android" || top.startsWith("com.android.systemui")) {
                return HomeResult(false, top, "Your TV's home screen ($top) is a system component, so it was left alone.")
            }
            val homes = adb.shell("cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME").allOutput
            if (!homes.contains(top)) return HomeResult(false, top, "$top doesn't look like a home screen app, so it was left alone.")
            val r = adb.shell("pm disable-user --user 0 $top")
            if (!r.allOutput.contains("disabled")) {
                return HomeResult(false, top, "Your TV does not allow its home screen to be switched off (${r.allOutput.trim().take(120)}).")
            }
            if (foregroundAfterHomeKey(adb) == LAUNCHER_PACKAGE) {
                return HomeResult(true, top, "Done. Home now opens Void Launcher.")
            }
            adb.shell("pm enable $top")
            return HomeResult(false, top, "Void Launcher did not take over, so your TV's home screen was switched back on.")
        }
    }

    /** Undoes [makeHomeButton]. */
    fun restoreHome(host: String, port: Int, keys: AdbKeyPair, stockPackage: String): HomeResult {
        if (!isValidPackage(stockPackage)) return HomeResult(false, stockPackage, "That is not a valid app name.")
        Dadb.create(host, port, keys).use { adb ->
            val r = adb.shell("pm enable $stockPackage")
            if (!r.allOutput.contains("enabled")) {
                return HomeResult(false, stockPackage, "The TV did not switch its home screen back on (${r.allOutput.trim().take(120)}).")
            }
            adb.shell("input keyevent KEYCODE_HOME")
            return HomeResult(true, stockPackage, "Your TV's original home screen is back.")
        }
    }

    /** Parses "192.168.1.50" or "192.168.1.50:5555". Returns host and port, or null if it is not a valid IPv4 target. */
    fun parseTarget(raw: String): Pair<String, Int>? {
        val m = Regex("""^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?::(\d{1,5}))?$""").matchEntire(raw.trim()) ?: return null
        val octets = m.groupValues.subList(1, 5).map { it.toInt() }
        if (octets.any { it > 255 }) return null
        val port = m.groupValues[5].ifEmpty { "5555" }.toInt()
        if (port !in 1..65535) return null
        return octets.joinToString(".") to port
    }

    /** Turns a low-level failure into advice a non-technical person can act on. */
    fun explain(t: Throwable): String {
        val chain = generateSequence(t) { it.cause }.toList()
        val text = chain.joinToString(" ") { it.javaClass.simpleName + " " + (it.message ?: "") }
        return when {
            text.contains("Checksum mismatch") ->
                "The download didn't match its published checksum, so it was not installed. Try again; if it keeps happening, download VoidLauncher.apk from the releases page."
            text.contains("Couldn't verify") ->
                "Couldn't verify the download, so it was not installed. Check your internet connection and try again."
            text.contains("Failed to parse features") ->
                "This TV runs an older Android version that the phone app can't talk to. Use the Windows app instead, or install VoidLauncher.apk manually (see the guide)."
            text.contains("Broken pipe") ->
                "The TV dropped the connection while installing. Older TVs may not work with the phone app: try the Windows app, or install VoidLauncher.apk manually (see the guide)."
            text.contains("INSTALL_FAILED") || text.contains("Install failed") ->
                "The TV rejected the install (${t.message}). If an older copy is installed, uninstall it on the TV and try again."
            text.contains("HTTP 404") ->
                "There is no published Void Launcher release to download yet. Download VoidLauncher.apk from the releases page and install it manually."
            text.contains("Download failed") || chain.any { it is UnknownHostException } ->
                "Couldn't download Void Launcher. Check that this phone is online and try again."
            chain.any { it is ConnectException } || text.contains("refused") ->
                "The TV refused the connection. On the TV, open Developer options and turn on USB debugging (and Network debugging if you see it), then try again."
            chain.any { it is SocketTimeoutException || it is NoRouteToHostException } ||
                text.contains("timed out") || text.contains("unreachable") ->
                "Couldn't reach the TV at that address. Check the IP address and that this phone is on the same Wi-Fi as the TV."
            text.contains("EOFException") || text.contains("closed") || text.contains("reset") ->
                "The TV closed the connection. Look at the TV for an 'Allow USB debugging?' window, tick 'Always allow', choose Allow, then try again."
            else -> "Something went wrong: ${t.javaClass.simpleName}: ${t.message}"
        }
    }
}
