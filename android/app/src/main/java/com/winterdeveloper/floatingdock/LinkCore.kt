package com.winterdeveloper.floatingdock

import java.io.DataInputStream
import java.io.EOFException
import java.io.IOException
import java.io.OutputStream
import java.security.SecureRandom
import javax.crypto.Cipher
import javax.crypto.Mac
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

/**
 * Bilgisayardaki FloatingDock ile ayni cerceve bicimi (PhoneSync.cs):
 * [4 bayt uzunluk][12 bayt nonce][AES-256-GCM sifreli JSON + 16 bayt etiket], ek veri "FD1".
 * Android'e bagimli degil: JVM birim testleri de kullanir.
 */
object LinkCore {
    const val VERSION = 1
    const val PORT = 47820
    const val DISCOVERY_PORT = 47819
    /** Ters baglanti: bilgisayar telefonu bu UDP portundan arar, bu TCP portuna baglanir. */
    const val PHONE_UDP = 47818
    const val PHONE_TCP = 47830
    const val MAX_FRAME = 1 shl 20
    const val CHUNK = 192 * 1024
    private val AAD = "FD1".toByteArray(Charsets.US_ASCII)
    private val rnd = SecureRandom()

    fun random(n: Int) = ByteArray(n).also { rnd.nextBytes(it) }

    fun seal(key: ByteArray, plain: ByteArray, nonce: ByteArray = random(12)): ByteArray {
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(AAD)
        val ct = c.doFinal(plain) // sifreli metin + 16 bayt etiket
        val len = 12 + ct.size
        val out = ByteArray(4 + len)
        out[0] = (len ushr 24).toByte(); out[1] = (len ushr 16).toByte(); out[2] = (len ushr 8).toByte(); out[3] = len.toByte()
        System.arraycopy(nonce, 0, out, 4, 12)
        System.arraycopy(ct, 0, out, 16, ct.size)
        return out
    }

    fun open(key: ByteArray, body: ByteArray): ByteArray {
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, body, 0, 12))
        c.updateAAD(AAD)
        return c.doFinal(body, 12, body.size - 12)
    }

    /** Bir cerceve okur; baglanti duzgun kapandiysa null. */
    fun readFrame(input: DataInputStream, key: ByteArray): ByteArray? {
        val len = try { input.readInt() } catch (_: EOFException) { return null }
        if (len < 28 || len > MAX_FRAME) throw IOException("çerçeve boyu")
        val body = ByteArray(len)
        input.readFully(body)
        return open(key, body)
    }

    fun writeFrame(out: OutputStream, key: ByteArray, plain: ByteArray) {
        out.write(seal(key, plain))
        out.flush()
    }

    /** Oturum anahtari: HMAC-SHA256(eslesme anahtari, "FD1-session" + telefon nonce + bilgisayar nonce). */
    fun derive(key: ByteArray, phoneNonce: ByteArray, pcNonce: ByteArray): ByteArray {
        val m = Mac.getInstance("HmacSHA256")
        m.init(SecretKeySpec(key, "HmacSHA256"))
        m.update("FD1-session".toByteArray(Charsets.US_ASCII))
        m.update(phoneNonce)
        m.update(pcNonce)
        return m.doFinal()
    }

    /** fdock://pair?v=1&h=ip1,ip2&p=port&k=anahtar&id=pc&n=ad */
    data class Pairing(val hosts: List<String>, val port: Int, val key: ByteArray, val id: String, val name: String)

    fun parsePair(uri: String): Pairing? {
        if (!uri.startsWith("fdock://pair?")) return null
        val q = uri.substringAfter('?').split('&').mapNotNull { p ->
            val i = p.indexOf('='); if (i <= 0) null else p.substring(0, i) to java.net.URLDecoder.decode(p.substring(i + 1), "UTF-8")
        }.toMap()
        if ((q["v"]?.toIntOrNull() ?: 0) != VERSION) return null
        val key = try { java.util.Base64.getUrlDecoder().decode(q["k"] ?: return null) } catch (_: Exception) { return null }
        if (key.size != 32) return null
        val id = q["id"] ?: return null
        if (!id.matches(Regex("[0-9a-f]{8}"))) return null
        val hosts = (q["h"] ?: "").split(',').map { it.trim() }.filter { it.matches(Regex("\\d{1,3}(\\.\\d{1,3}){3}")) }
        return Pairing(hosts, q["p"]?.toIntOrNull() ?: PORT, key, id, (q["n"] ?: "Bilgisayar").take(60))
    }

    /** Bilgisayarin "FDOCK2?<id>:<port>" aramasi bizim eslesmemiz icin mi? */
    fun isBeaconFor(msg: String, id: String) = id.isNotEmpty() && msg.startsWith("FDOCK2?$id:")

    /** Iki IPv4 ayni /24 agda mi (yalniz kullaniciya ipucu vermek icin). */
    fun sameNet(a: String, b: String) = a.substringBeforeLast('.') == b.substringBeforeLast('.')

    /** Bilgisayardan gelen dosya adi: klasor ve tehlikeli karakterler temizlenir. */
    fun safeName(n: String?): String {
        var s = (n ?: "").replace('\\', '/').substringAfterLast('/').replace(Regex("[\\u0000-\\u001f:*?\"<>|]"), "_").trim(' ', '.')
        if (s.isEmpty()) s = "dosya"
        if (s.length > 120) s = s.take(80) + "." + s.substringAfterLast('.', "bin").take(10)
        return s
    }
}
