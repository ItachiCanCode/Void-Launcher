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
     * Installs [apk] on the TV at [host]:[port], tries to make Void Launcher the home app and
     * opens the home screen. Returns true if the TV accepted the "set home app" command.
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
            onStage(Stage.INSTALLING)
            say("Installing...")
            adb.install(apk)
            say("Installed.")
            onStage(Stage.SETTING_HOME)
            val r = try {
                adb.shell("cmd package set-home-activity $LAUNCHER_ACTIVITY")
            } catch (_: Throwable) {
                null
            }
            val homeSet = r != null && r.exitCode == 0 &&
                !r.allOutput.contains("Exception") && !r.allOutput.contains("Error")
            adb.shell("am start -a android.intent.action.MAIN -c android.intent.category.HOME")
            return homeSet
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
