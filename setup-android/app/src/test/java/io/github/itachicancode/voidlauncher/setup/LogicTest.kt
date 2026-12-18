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
}
