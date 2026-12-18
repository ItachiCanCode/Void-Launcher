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

/** Install logic with no Android APIs, so it can be unit-tested against a real device or emulator. */
object Installer {
    const val RELEASES_URL = "https://github.com/ItachiCanCode/Void-Launcher/releases/latest"
    const val APK_URL = "$RELEASES_URL/download/VoidLauncher.apk"
    const val LAUNCHER_PACKAGE = "io.github.itachicancode.voidlauncher"
    const val LAUNCHER_ACTIVITY = "$LAUNCHER_PACKAGE/.MainActivity"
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
