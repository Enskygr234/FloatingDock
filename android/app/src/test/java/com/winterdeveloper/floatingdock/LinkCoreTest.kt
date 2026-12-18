package com.winterdeveloper.floatingdock

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** Bilgisayar tarafiyla (PhoneSync.cs) ayni sonucu vermeli: degerler Python'un cryptography kutuphanesiyle uretildi. */
class LinkCoreTest {
    private fun hex(s: String) = ByteArray(s.length / 2) { s.substring(it * 2, it * 2 + 2).toInt(16).toByte() }
    private val key = ByteArray(32) { it.toByte() }

    @Test fun sealMatchesPc() {
        val nonce = ByteArray(12) { (0xA0 + it).toByte() }
        assertArrayEquals(hex("0000002ea0a1a2a3a4a5a6a7a8a9aaab9d3a080f7fe972d60c02a5ff250be2e441d1c0bde484bd9a320b3e9a8fe81fc4d3b0"), LinkCore.seal(key, "{\"t\":\"ping\",\"q\":1}".toByteArray(), nonce))
    }

    @Test fun openRoundTrip() {
        val f = LinkCore.seal(key, "merhaba".toByteArray())
        assertEquals("merhaba", String(LinkCore.open(key, f.copyOfRange(4, f.size))))
    }

    @Test(expected = javax.crypto.AEADBadTagException::class) fun tamperedFails() {
        val f = LinkCore.seal(key, "merhaba".toByteArray())
        f[f.size - 1] = (f[f.size - 1] + 1).toByte()
        LinkCore.open(key, f.copyOfRange(4, f.size))
    }

    @Test fun sessionKeyMatchesPc() {
        assertArrayEquals(hex("519e72683cfacf50f1ac4cd13b8a7cc18e475e7e48244867abb0c025f1cf69af"), LinkCore.derive(key, ByteArray(16) { 1 }, ByteArray(16) { 2 }))
    }

    @Test fun parsesPairing() {
        val p = LinkCore.parsePair("fdock://pair?v=1&h=192.168.1.20,10.0.0.5&p=47821&k=AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8&id=0a1b2c3d&n=MASAUSTU%20PC")!!
        assertEquals(listOf("192.168.1.20", "10.0.0.5"), p.hosts)
        assertEquals(47821, p.port); assertEquals("0a1b2c3d", p.id); assertEquals("MASAUSTU PC", p.name)
        assertArrayEquals(key, p.key)
        assertNull(LinkCore.parsePair("https://example.com"))
        assertNull(LinkCore.parsePair("fdock://pair?v=1&k=kisa&id=0a1b2c3d"))
    }

    @Test fun safeNames() {
        assertEquals("passwd", LinkCore.safeName("../../etc/passwd"))
        assertEquals("a_b.txt", LinkCore.safeName("a:b.txt"))
        assertTrue(LinkCore.safeName("..").isNotEmpty())
    }

    @Test fun beacons() {
        assertTrue(LinkCore.isBeaconFor("FDOCK2?0a1b2c3d:47820", "0a1b2c3d"))
        assertTrue(!LinkCore.isBeaconFor("FDOCK2?ffffffff:47820", "0a1b2c3d"))
        assertTrue(!LinkCore.isBeaconFor("FDOCK2?:47820", ""))
        assertTrue(LinkCore.sameNet("192.168.1.20", "192.168.1.7")); assertTrue(!LinkCore.sameNet("192.168.1.20", "192.168.0.7"))
    }
}
