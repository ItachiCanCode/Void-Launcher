package io.github.itachicancode.voidlauncher

import java.util.Collections

/** List helpers for the favorites order. No Android types, so they are unit-tested on the JVM. */
object Order {
    private const val SEP = "\n"

    fun parse(raw: String?): List<String> = raw?.split(SEP)?.filter { it.isNotBlank() }?.distinct() ?: emptyList()

    fun serialize(list: List<String>): String = list.joinToString(SEP)

    fun add(list: List<String>, item: String): List<String> = if (item in list) list else list + item

    fun remove(list: List<String>, item: String): List<String> = list.filter { it != item }

    fun moveLeft(list: List<String>, item: String): List<String> {
        val i = list.indexOf(item)
        if (i <= 0) return list
        return list.toMutableList().also { Collections.swap(it, i, i - 1) }
    }

    fun moveRight(list: List<String>, item: String): List<String> {
        val i = list.indexOf(item)
        if (i < 0 || i >= list.size - 1) return list
        return list.toMutableList().also { Collections.swap(it, i, i + 1) }
    }

    /** Old versions stored favorites as an unordered set; keep them, sorted by app name. */
    fun migrate(old: Set<String>, labels: Map<String, String>): List<String> =
        old.sortedBy { (labels[it] ?: it).lowercase() }
}
