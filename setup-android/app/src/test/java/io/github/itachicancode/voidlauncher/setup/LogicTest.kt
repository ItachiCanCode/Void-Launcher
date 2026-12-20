package io.github.itachicancode.voidlauncher.setup

import java.net.ConnectException
import java.net.SocketTimeoutException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class LogicTest {
    @Test fun parseTargetAcceptsAddressesAndPorts() {
        assertEquals("192.168.1.50" to 5555, Installer.parseTarget("192.168.1.50"))
        assertEquals("10.0.0.2" to 5556, Installer.parseTarget(" 10.0.0.2:5556 "))
    }

    @Test fun parseTargetRejectsBadInput() {
        listOf("", "tv", "192.168.1", "192.168.1.256", "1.2.3.4:0", "1.2.3.4:70000", "1.2.3.4:", "a.b.c.d").forEach {
            assertNull("should reject '$it'", Installer.parseTarget(it))
        }
    }

    @Test fun scannerCandidatesCoverTheSubnetWithoutOurOwnAddress() {
        val c = Scanner.candidates("192.168.1.23")
        assertEquals(253, c.size)
        assertFalse(c.contains("192.168.1.23"))
        assertTrue(c.contains("192.168.1.1") && c.contains("192.168.1.254"))
    }

    @Test fun explainGivesActionableAdvice() {
        assertTrue(Installer.explain(ConnectException("Connection refused")).contains("USB debugging"))
        assertTrue(Installer.explain(SocketTimeoutException("timed out")).contains("same Wi-Fi"))
        assertTrue(Installer.explain(java.io.EOFException()).contains("Allow USB debugging"))
        assertTrue(Installer.explain(RuntimeException("Download failed: HTTP 404")).contains("no published"))
        assertTrue(Installer.explain(RuntimeException("Install failed: INSTALL_FAILED_VERSION_DOWNGRADE")).contains("rejected"))
        assertTrue(Installer.explain(IllegalStateException("boom")).contains("boom"))
        assertTrue(Installer.explain(java.net.SocketException("Broken pipe")).contains("Windows app"))
        assertTrue(Installer.explain(java.io.IOException("Failed to parse features from connection string")).contains("Windows app"))
    }

    @Test fun checksumParsingAndVerification() {
        val sums = "ABC123  VoidLauncher.apk\nfff000 *VoidLauncherSetup.exe\n"
        assertEquals("abc123", Installer.parseChecksum(sums, "VoidLauncher.apk"))
        assertEquals("fff000", Installer.parseChecksum(sums, "VoidLauncherSetup.exe"))
        assertNull(Installer.parseChecksum(sums, "missing.apk"))
        val f = java.io.File.createTempFile("sum", ".bin")
        f.writeText("hello")
        // sha256("hello")
        assertEquals("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", Installer.sha256(f))
        f.delete()
    }

    @Test fun foregroundPackageIsFoundInDumpsys() {
        assertEquals("com.google.android.tvlauncher",
            Installer.parseResumedPackage("  mResumedActivity: ActivityRecord{abc123 u0 com.google.android.tvlauncher/.MainActivity t12}"))
        assertEquals("com.android.tv.settings",
            Installer.parseResumedPackage("junk\n  topResumedActivity=ActivityRecord{1234 u10 com.android.tv.settings/.MainSettings t5}"))
        assertNull(Installer.parseResumedPackage("nothing useful here"))
    }

    @Test fun onlyRealPackageNamesAreAcceptedForShellCommands() {
        assertTrue(Installer.isValidPackage("com.google.android.tvlauncher"))
        assertTrue(Installer.isValidPackage("io.github.itachicancode.voidlauncher"))
        listOf("", "nodots", "a.b; rm -rf /", "a.b c", "a.b$(id)", "../x", "a..b").forEach {
            assertFalse("should reject '$it'", Installer.isValidPackage(it))
        }
    }

    @Test fun checksumFailuresExplainThemselves() {
        assertTrue(Installer.explain(RuntimeException("Checksum mismatch: the download is damaged")).contains("not installed"))
        assertTrue(Installer.explain(RuntimeException("Couldn't verify the download: no checksum")).contains("not installed"))
    }
}
