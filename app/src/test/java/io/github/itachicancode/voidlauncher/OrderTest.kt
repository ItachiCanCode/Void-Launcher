package io.github.itachicancode.voidlauncher

import org.junit.Assert.assertEquals
import org.junit.Test

class OrderTest {
    @Test fun parseAndSerializeRoundTrip() {
        val list = listOf("a.app", "b.app", "c.app")
        assertEquals(list, Order.parse(Order.serialize(list)))
        assertEquals(emptyList<String>(), Order.parse(null))
        assertEquals(emptyList<String>(), Order.parse(""))
        assertEquals(listOf("a", "b"), Order.parse("a\n\nb\na"))   // blanks and duplicates dropped
    }

    @Test fun addAndRemoveKeepOrder() {
        assertEquals(listOf("a", "b"), Order.add(listOf("a"), "b"))
        assertEquals(listOf("a", "b"), Order.add(listOf("a", "b"), "a"))
        assertEquals(listOf("a", "c"), Order.remove(listOf("a", "b", "c"), "b"))
        assertEquals(listOf("a"), Order.remove(listOf("a"), "zzz"))
    }

    @Test fun movingSwapsNeighboursAndStopsAtTheEnds() {
        val l = listOf("a", "b", "c")
        assertEquals(listOf("b", "a", "c"), Order.moveLeft(l, "b"))
        assertEquals(l, Order.moveLeft(l, "a"))
        assertEquals(listOf("a", "c", "b"), Order.moveRight(l, "b"))
        assertEquals(l, Order.moveRight(l, "c"))
        assertEquals(l, Order.moveLeft(l, "missing"))
        assertEquals(l, Order.moveRight(l, "missing"))
    }

    @Test fun migrationSortsByName() {
        val labels = mapOf("p.z" to "Zebra", "p.a" to "apple", "p.m" to "Mango")
        assertEquals(listOf("p.a", "p.m", "p.z"), Order.migrate(setOf("p.z", "p.a", "p.m"), labels))
    }
}
