package io.github.itachicancode.voidlauncher.setup

import java.net.Inet4Address
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.Socket
import java.util.Collections
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicInteger

/** Finds Android TVs on the local network by looking for an open ADB port. No Android APIs. */
object Scanner {
    const val ADB_PORT = 5555

    /** This device's Wi-Fi/LAN IPv4 address, or null if it has none. */
    fun localIpv4(): String? = try {
        Collections.list(NetworkInterface.getNetworkInterfaces())
            .filter { it.isUp && !it.isLoopback }
            .flatMap { Collections.list(it.inetAddresses) }
            .filterIsInstance<Inet4Address>()
            .firstOrNull { it.isSiteLocalAddress }
            ?.hostAddress
    } catch (_: Throwable) {
        null
    }

    /** Every other address in the same /24 network as [ip]. */
    fun candidates(ip: String): List<String> {
        val prefix = ip.substringBeforeLast('.')
        val me = ip.substringAfterLast('.').toIntOrNull()
        return (1..254).filter { it != me }.map { "$prefix.$it" }
    }

    fun isOpen(host: String, port: Int = ADB_PORT, timeoutMs: Int = 400): Boolean = try {
        Socket().use { it.connect(InetSocketAddress(host, port), timeoutMs); true }
    } catch (_: Throwable) {
        false
    }

    /** Scans the /24 around [ip]; calls [onFound] per TV and [onProgress] (done, total) as it goes. Blocks until finished. */
    fun scan(ip: String, onFound: (String) -> Unit, onProgress: (Int, Int) -> Unit) {
        val hosts = candidates(ip)
        val pool = Executors.newFixedThreadPool(64)
        val done = AtomicInteger(0)
        val latch = CountDownLatch(hosts.size)
        hosts.forEach { h ->
            pool.execute {
                try {
                    if (isOpen(h)) onFound(h)
                } finally {
                    onProgress(done.incrementAndGet(), hosts.size)
                    latch.countDown()
                }
            }
        }
        latch.await()
        pool.shutdown()
    }
}
