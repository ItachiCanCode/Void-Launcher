package io.github.itachicancode.voidlauncher.setup

import dadb.Dadb
import java.io.File
import java.nio.file.Files
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test

/**
 * Integration test: runs the real install flow against an Android device or emulator.
 * Needs TV_ADB_HOST, TV_ADB_PORT and TV_APK in the environment (CI sets them); skipped otherwise.
 */
class InstallerTest {
    private val host: String? = System.getenv("TV_ADB_HOST")
    private val port: Int = System.getenv("TV_ADB_PORT")?.toIntOrNull() ?: 5555
    private val apk: File? = System.getenv("TV_APK")?.let { File(it) }
    private val api: Int? = System.getenv("TV_API")?.toIntOrNull()
    private val keyDir: File? = System.getenv("TV_KEYDIR")?.let { File(it) }

    @Test(timeout = 240_000)
    fun installsLauncherAndReportsHomeStateTruthfully() {
        assumeTrue("no TV or emulator configured", host != null && apk != null && apk.exists())
        assumeTrue("the phone app is only verified against TVs on Android 9 or newer (older TVs: use the Windows app)", api == null || api >= 28)
        val keys = Installer.keyPair(keyDir ?: Files.createTempDirectory("adbkeys").toFile())
        val steps = mutableListOf<String>()
        println("STEP: connecting to $host:$port")
        val homeSet = Installer.install(host!!, port, keys, apk!!, say = { steps.add(it); println("STEP: $it") })
        println("installer steps: $steps, homeSet=$homeSet")

        Dadb.create(host, port, keys).use { adb ->
            val packages = adb.shell("pm list packages").allOutput
            assertTrue("launcher not installed: $packages", packages.contains("package:" + Installer.LAUNCHER_PACKAGE))
            adb.shell("am start -a android.intent.action.MAIN -c android.intent.category.HOME")
            Thread.sleep(2500)
            val top = adb.shell("dumpsys activity activities").allOutput
            val ours = top.lineSequence().any { it.contains("ResumedActivity", ignoreCase = true) && it.contains(Installer.LAUNCHER_PACKAGE) }
            assertTrue("installer said homeSet=$homeSet but the foreground check says $ours", homeSet == ours)
        }
    }
}
