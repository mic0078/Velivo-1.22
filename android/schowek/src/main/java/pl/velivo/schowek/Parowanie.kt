package pl.velivo.schowek

import android.content.Context
import android.util.Base64
import org.json.JSONObject
import java.io.IOException
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Socket
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

// 📱 dołączenie telefonu do moich urządzeń Velivo - bez kodów: telefon prosi mój serwer, właściciel zatwierdza jednym kliknięciem na komputerze
// (okienko „Velivo – prośba o dołączenie”, velivo-schowek/Parowanie.cs ProsbaPrzezSiec). Puste pole = szukam komputera w Wi-Fi; nazwa domu = przez internet.
// Klucz moich urządzeń przychodzi zaszyfrowany wspólnym sekretem ECDH tej prośby - dopiero po zgodzie właściciela.
object Parowanie {
    private val ZNAK = "VSP1".toByteArray(Charsets.US_ASCII)
    var wynik: ((String, Boolean) -> Unit)? = null
    @Volatile private var tuIp: InetAddress? = null
    @Volatile private var tuK: Boolean? = null   // komputer z grupą ma pierwszeństwo przed nowym bez grupy

    private fun pakiet(m: JSONObject) = ZNAK + m.toString().toByteArray(Charsets.UTF_8)
    // komputer z Velivo Schowek odpowiada „tu” na „szukam” (jawnie, tylko adres - klucz idzie dopiero po zgodzie)
    fun pakiet(b: ByteArray, n: Int, od: InetAddress) {
        runCatching { if (n > 4 && b.copyOfRange(0, 4).contentEquals(ZNAK) && JSONObject(String(b, 4, n - 4, Charsets.UTF_8)).let { it.optString("t") == "tu" && (it.optBoolean("k", true) || tuIp == null) && (tuK != true || it.optBoolean("k", true)) }) { tuIp = od; tuK = JSONObject(String(b, 4, n - 4, Charsets.UTF_8)).optBoolean("k", true) } }
    }

    fun dolacz(ctx: Context, adres: String, wyslij: (ByteArray, InetAddress?) -> Unit, postep: (String) -> Unit) = Thread {
        try {
            val cele = mutableListOf<Triple<String, Int, Boolean>>()   // host, port, przez port serwera Velivo („VSK1”)
            val dom = adres.trim().removePrefix("https://").removePrefix("http://").substringBefore('/')
            if (dom.isEmpty()) {
                postep(Tekst.t("Szukam Twojego komputera w Wi-Fi…", "Looking for your computer on Wi-Fi…")); tuIp = null; tuK = null
                val znak = pakiet(JSONObject().put("t", "szukam").put("id", Siec.mojeId).put("tel", true))
                for (i in 0 until 10) { wyslij(znak, null); Thread.sleep(800); if (tuK == true) break }
                val ip = tuIp ?: throw IOException(Tekst.t("Nie znalazłem komputera z Velivo Schowek w tym Wi-Fi. Wpisz adres serwera (nazwę domu).", "No computer with Velivo Schowek found on this Wi-Fi. Enter the server address (home name)."))
                cele.add(Triple(ip.hostAddress!!, Siec.PORT, false))
            } else {
                val h = dom.substringBefore(':'); val p = dom.substringAfter(':', "").toIntOrNull()
                if (p != null) { cele.add(Triple(h, p, true)); cele.add(Triple(h, p, false)) }
                for (x in 41920..41929) cele.add(Triple(h, x, true))   // port serwera Velivo - ten sam co komunikator
                for (x in 41940..41949) cele.add(Triple(h, x, false))  // własny port Schowka w routerze
            }
            postep(Tekst.t("Łączę się z serwerem…", "Connecting to the server…"))
            // wszystkie adresy naraz; po pierwszym otwartym jeszcze pół sekundy na pozostałe, potem prośba idzie JEDNĄ drogą (właściciel widzi jedno okienko)
            val wyn = LinkedBlockingQueue<Pair<Socket, Boolean>>(); var zbieram = true
            val watki = cele.map { (h, port, v) -> Thread { runCatching { val sk = Socket(); sk.connect(InetSocketAddress(h, port), 5000); synchronized(wyn) { if (zbieram) wyn.add(sk to v) else sk.close() } } }.apply { start() } }
            val otwarte = mutableListOf<Pair<Socket, Boolean>>(); val koniec = System.currentTimeMillis() + 7000; var pierwszy = 0L
            while (System.currentTimeMillis() < koniec) {
                wyn.poll(200, TimeUnit.MILLISECONDS)?.let { otwarte.add(it); if (pierwszy == 0L) pierwszy = System.currentTimeMillis() }
                if (pierwszy > 0 && System.currentTimeMillis() - pierwszy > 500) break
                if (watki.none { it.isAlive } && wyn.isEmpty()) break
            }
            synchronized(wyn) { zbieram = false; wyn.drainTo(otwarte) }
            if (otwarte.isEmpty()) throw IOException(Tekst.t("Serwer „$dom” nie odpowiada. Sprawdź adres i czy komputer-serwer jest włączony.", "Server “$dom” does not respond. Check the address and whether the server computer is on."))
            val ja = Siec.nowaPara()
            val zap = JSONObject().put("id", Siec.mojeId).put("n", Siec.mojaNazwa).put("pub", Base64.encodeToString(Siec.blob(ja), Base64.NO_WRAP)).toString().toByteArray(Charsets.UTF_8)
            var blad = ""
            try {
                for ((sk, v) in otwarte.sortedBy { !it.second }) {
                    try {
                        sk.soTimeout = 200_000; val o = sk.getOutputStream(); val w = sk.getInputStream()
                        o.write((if (v) "VSK1".toByteArray() else ByteArray(0)) + "VSJ1".toByteArray() + byteArrayOf((zap.size shr 8).toByte(), zap.size.toByte()) + zap); o.flush()
                        postep(Tekst.t("Prośba wysłana – zatwierdź ją na komputerze-serwerze (okienko „Velivo – prośba o dołączenie”).", "Request sent – approve it on the server computer (window “Velivo – join request”)."))
                        val l = Siec.czytaj(w, 4); val n = (l[0].toInt() and 0xFF) or ((l[1].toInt() and 0xFF) shl 8) or ((l[2].toInt() and 0xFF) shl 16) or ((l[3].toInt() and 0xFF) shl 24)
                        if (n <= 0 || n > 65536) throw IOException(Tekst.t("zła odpowiedź serwera", "bad server answer"))
                        val m = JSONObject(String(Siec.czytaj(w, n), Charsets.UTF_8))
                        if (!m.optBoolean("ok")) { blad = m.optString("e", Tekst.t("odmowa", "refused")); break }
                        val key = odszyfruj(Siec.wspolny(ja, Base64.decode(m.getString("pub"), Base64.NO_WRAP)), m.getString("c"), m.getString("iv"), m.getString("mac"))
                            ?: throw IOException(Tekst.t("klucz nieprawidłowy", "invalid key"))
                        Siec.zapiszKlucz(ctx, key)
                        Siec.przywroc(ctx, m.getString("id"))
                        val u = Siec.urzadzenia.getOrPut(m.getString("id")) { Siec.Urz(m.getString("id")) }; u.nazwa = m.optString("n", "?"); u.w = Siec.WERSJA
                        val ad = mutableListOf<String>(); m.optJSONArray("wan")?.let { a -> for (i in 0 until a.length()) ad.add(a.getString(i)) }
                        if (dom.isNotEmpty()) ad.add((if (v) "v@" else "") + dom.substringBefore(':') + ":" + sk.port)   // adres, który właśnie zadziałał
                        u.adresy = ad.distinct().take(6); Siec.zapiszUrzadzenia(ctx)
                        wynik?.invoke(Tekst.t("✓ Dołączono do Twoich urządzeń Velivo (${u.nazwa}) – pliki działają w domu i przez internet.", "✓ Joined your Velivo devices (${u.nazwa}) – files work at home and over the internet."), true)
                        return@Thread
                    } catch (e: Exception) { blad = e.message ?: e.javaClass.simpleName }
                }
            } finally { otwarte.forEach { runCatching { it.first.close() } } }
            throw IOException(blad.ifEmpty { Tekst.t("serwer nie przyjął prośby (czy działa na nim Velivo Schowek?)", "the server did not accept the request (is Velivo Schowek running on it?)") })
        } catch (e: Exception) { wynik?.invoke(Tekst.t("Nie udało się dołączyć: ", "Could not join: ") + (e.message ?: ""), false) }
    }.start()

    // klucz moich urządzeń zaszyfrowany sekretem prośby (jak velivo-schowek/Parowanie.cs Szyfruj: AES-CBC, HMAC z IV i szyfrogramu)
    private fun odszyfruj(s: ByteArray, c64: String, iv64: String, mac64: String): String? {
        val ke = Siec.sha256(s, byteArrayOf(1)); val km = Siec.sha256(s, byteArrayOf(2))
        val c = Base64.decode(c64, Base64.NO_WRAP); val iv = Base64.decode(iv64, Base64.NO_WRAP)
        if (!java.security.MessageDigest.isEqual(Siec.hmac(km, iv, c), Base64.decode(mac64, Base64.NO_WRAP))) return null
        return String(Siec.aesCbc(false, ke, iv, c), Charsets.UTF_8)
    }
}
