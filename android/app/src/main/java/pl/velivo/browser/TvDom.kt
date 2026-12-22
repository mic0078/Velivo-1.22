package pl.velivo.browser

import android.content.Context
import pl.velivo.komunikator.Komunikator
import java.net.InetSocketAddress
import java.net.Socket
import javax.crypto.Mac
import javax.crypto.spec.SecretKeySpec

// 🏠 telewizja przez mój dom (jak na Windows, KomunikatorTvDom.cs): poza domem kanały z telefonu idą przez mój serwer Velivo w domu - dostawca widzi adres domu.
// Klucz z parowania Velivo; serwer w domu nie odpowiada = kanał nie gra z obcego adresu.
object TvDom {
    @Volatile private var cel: String? = null
    @Volatile private var spr = 0L

    private fun mac(k: ByteArray, d: String) = Mac.getInstance("HmacSHA256").run { init(SecretKeySpec(k, "HmacSHA256")); doFinal(d.toByteArray()) }
    private fun lan(h: String) = h.matches(Regex("""(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)[\d.]+"""))

    // moje serwery w domu z kontaktów komunikatora: (adres w sieci domowej, adres przez internet)
    private fun serwery(ctx: Context) = runCatching { Komunikator.get(ctx) { LanSync.MODEL }.contacts.toList() }.getOrDefault(emptyList())
            .filter { it.dom && it.relay?.contains(':') == true }
            .flatMap { c -> val port = c.relay!!.substringAfterLast(':'); listOfNotNull(c.addr.takeIf { a -> lan(a) }?.let { "$it:$port" }, c.relay) }.distinct()
    // 🌍 moje serwery w domu od strony internetu: adresy od komputera (przychodzą same w domu) i z kontaktów komunikatora
    fun zInternetu(ctx: Context) = (zapamietane(ctx) + serwery(ctx)).filter { !lan(it.substringBeforeLast(':')) }.distinct()
    private fun pref(ctx: Context) = ctx.getSharedPreferences("velivo", Context.MODE_PRIVATE)
    private fun wDomu(ctx: Context) = (pref(ctx).getString("dom-lan", "") ?: "").split(' ').filter { it.isNotEmpty() }
    private fun zapamietane(ctx: Context) = (pref(ctx).getString("dom-serwery", "") ?: "").split(' ').filter { it.isNotEmpty() }
    // serwer: ten komputer w sieci domowej (adres:port) - odpowiada = jestem w domu, kanał wprost
    fun zapamietaj(ctx: Context, l: List<String>, serwer: String?) {
        if (serwer != null && lan(serwer.substringBeforeLast(':'))) {
            val w = (listOf(serwer) + wDomu(ctx)).distinct().take(2).joinToString(" "); if (w != pref(ctx).getString("dom-lan", "")) pref(ctx).edit().putString("dom-lan", w).apply()
        }
        val t = (l.filter { it.matches(Regex("[A-Za-z0-9.-]+:\\d{2,5}")) } + zapamietane(ctx)).distinct().take(6).joinToString(" ")
        if (t.isNotEmpty() && t != pref(ctx).getString("dom-serwery", "")) pref(ctx).edit().putString("dom-serwery", t).apply()
    }

    // 🎮 wejście Pilota przez serwer w domu (KomunikatorPilot.cs): podpis kluczem z parowania, ważny 5 minut, użyty raz
    // lista komputerów w domu od serwera: id i adres (KomunikatorPilot.cs, PilotSzyfr)
    fun komputery(lanKey: String, b: ByteArray): List<Pair<String, String>> {
        val c = javax.crypto.Cipher.getInstance("AES/GCM/NoPadding")
        c.init(javax.crypto.Cipher.DECRYPT_MODE, SecretKeySpec(mac(mac(lanKey.trim().toByteArray(), "velivo-tv-dom"), "komputery"), "AES"), javax.crypto.spec.GCMParameterSpec(128, b.copyOfRange(0, 12)))
        val a = org.json.JSONArray(String(c.doFinal(b.copyOfRange(28, b.size) + b.copyOfRange(12, 28)), Charsets.UTF_8))
        return (0 until a.length()).map { a.getJSONArray(it).let { x -> x.getString(0) to x.getString(1) } }
    }
    fun pilotWejscie(lanKey: String, tryb: String, ip: String): String {
        val los = ByteArray(16).also { java.security.SecureRandom().nextBytes(it) }.joinToString("") { "%02x".format(it) }
        val t = "${System.currentTimeMillis() / 1000 + 300} $los $tryb $ip"
        return "VPI1 $t " + mac(mac(lanKey.trim().toByteArray(), "velivo-tv-dom"), "pilot|$t").joinToString("") { "%02x".format(it) } + "\n"
    }

    private fun szukaj(ctx: Context): String? {
        val kontakty = serwery(ctx); val kand = (kontakty + wDomu(ctx) + zapamietane(ctx)).distinct().sortedBy { if (lan(it.substringBeforeLast(':'))) 0 else 1 }   // osobny Odtwarzacz nie zna kontaktów Komunikatora - adresy dostał w domu od komputera
        if (kand.isEmpty()) return null
        for (a in kand) runCatching { Socket().use { s -> s.connect(InetSocketAddress(a.substringBeforeLast(':'), a.substringAfterLast(':').toInt()), 1500) }; return if (lan(a.substringBeforeLast(':'))) null else a }   // serwer w Wi-Fi domu = w domu, kanał wprost
        return if (kontakty.isEmpty()) null else ""   // mam serwer, ale nie odpowiada (osobny Odtwarzacz - wprost, jak dotąd)
    }

    // adres kanału przez dom (bez zmian, gdy brak parowania / serwera albo adres w sieci domowej)
    fun owin(ctx: Context, url: String): String {
        if (!url.startsWith("http://") && !url.startsWith("https://")) return url
        val u = android.net.Uri.parse(url); val host = u.host ?: return url
        if (lan(host) || host == "127.0.0.1" || host == "localhost") return url
        val lk = Passwords(ctx).lanKey?.trim()?.takeIf { it.isNotEmpty() } ?: return url
        if (System.currentTimeMillis() - spr > 60_000) {
            var r: String? = null; val t = Thread { r = szukaj(ctx.applicationContext) }; t.start(); t.join(5000)   // sieć poza wątkiem okna
            cel = r; spr = System.currentTimeMillis()
        }
        val c = cel ?: return url
        val k = mac(lk.toByteArray(), "velivo-tv-dom")
        val exp = System.currentTimeMillis() / 1000 + 12 * 3600
        val sig = mac(k, exp.toString()).joinToString("") { "%02x".format(it) }.substring(0, 32)
        val dest = if (c.isEmpty()) "127.0.0.1:9" else c
        return "http://$dest/tvd/$exp/$sig/${u.scheme}/${u.encodedAuthority}${u.encodedPath ?: "/"}" + (u.encodedQuery?.let { "?$it" } ?: "")
    }
}
