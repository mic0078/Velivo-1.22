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
    fun zInternetu(ctx: Context) = serwery(ctx).filter { !lan(it.substringBeforeLast(':')) }

    // 🎮 wejście Pilota przez serwer w domu (KomunikatorPilot.cs): podpis kluczem z parowania, ważny 5 minut, użyty raz
    fun pilotWejscie(lanKey: String, tryb: String, ip: String): String {
        val los = ByteArray(16).also { java.security.SecureRandom().nextBytes(it) }.joinToString("") { "%02x".format(it) }
        val t = "${System.currentTimeMillis() / 1000 + 300} $los $tryb $ip"
        return "VPI1 $t " + mac(mac(lanKey.trim().toByteArray(), "velivo-tv-dom"), "pilot|$t").joinToString("") { "%02x".format(it) } + "\n"
    }

    private fun szukaj(ctx: Context): String? {
        val kand = serwery(ctx)
        if (kand.isEmpty()) return null
        for (a in kand) runCatching { Socket().use { s -> s.connect(InetSocketAddress(a.substringBeforeLast(':'), a.substringAfterLast(':').toInt()), 1500) }; return if (lan(a.substringBeforeLast(':'))) null else a }   // serwer w Wi-Fi domu = w domu, kanał wprost
        return ""   // mam serwer, ale nie odpowiada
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
