package pl.velivo.straznik

import android.content.Context
import java.io.File
import java.net.HttpURLConnection
import java.net.URL

// 🔗 Ocena nazwy strony: listy fałszywych stron (CERT Polska - oszustwa w Polsce, URLhaus - złośliwe oprogramowanie), pobierane raz dziennie,
// plus reguły w telefonie: podróbki znanych nazw (m1crosoft, inp0st) i fałszywe alarmy „wirusa” na podejrzanych końcówkach.
object Linki {
    private val ZRODLA = listOf("https://hole.cert.pl/domains/v2/domains.txt" to "cert", "https://urlhaus.abuse.ch/downloads/hostfile/" to "urlhaus")
    @Volatile private var lista: Map<String, String> = emptyMap()
    private val zezwolone = HashMap<String, Long>()
    private val MARKI = mapOf(
        "microsoft" to setOf("microsoft.com", "microsoftonline.com", "live.com", "office.com"), "google" to setOf("google.com", "google.pl"),
        "apple" to setOf("apple.com", "icloud.com"), "paypal" to setOf("paypal.com"), "inpost" to setOf("inpost.pl", "inpost.eu"),
        "allegro" to setOf("allegro.pl"), "olx" to setOf("olx.pl"), "pkobp" to setOf("pkobp.pl"), "ipko" to setOf("ipko.pl"), "mbank" to setOf("mbank.pl"),
        "santander" to setOf("santander.pl"), "pocztapolska" to setOf("poczta-polska.pl"), "dpd" to setOf("dpd.com", "dpd.pl"), "dhl" to setOf("dhl.com", "dhl.pl"),
        "netflix" to setOf("netflix.com"), "whatsapp" to setOf("whatsapp.com", "whatsapp.net"), "facebook" to setOf("facebook.com"), "revolut" to setOf("revolut.com"))   // bez krótkich nazw (ing) - są w zwykłych słowach
    private val PODEJRZANE = setOf("top", "xyz", "click", "shop", "icu", "buzz", "live", "online", "site", "cfd", "sbs", "rest", "lol", "monster", "quest", "cyou", "zip", "mov", "support", "help", "win")
    private val STRASZAKI = listOf("virus", "wirus", "infected", "zainfekowan", "cleaner", "security-alert", "securityalert", "alert-", "phone-protect", "battery-boost", "scan-now")

    private fun plik(ctx: Context, n: String) = File(ctx.filesDir, "lista-$n.txt")

    fun wczytaj(ctx: Context) {
        val m = HashMap<String, String>()
        for ((_, n) in ZRODLA) runCatching { plik(ctx, n).forEachLine { l -> czytajLinie(l)?.let { m[it] = n } } }
        lista = m
    }
    private fun czytajLinie(l: String): String? {
        val s = l.trim(); if (s.isEmpty() || s.startsWith("#")) return null
        val d = s.split(Regex("\\s+")).last().lowercase().trimEnd('.')
        return if (d.contains('.') && d != "localhost") d else null
    }
    // raz dziennie; zwraca liczbę nazw albo null przy braku internetu
    fun aktualizuj(ctx: Context): Int? {
        var ok = false
        for ((u, n) in ZRODLA) runCatching {
            val c = URL(u).openConnection() as HttpURLConnection; c.connectTimeout = 15000; c.readTimeout = 30000
            val tmp = File(ctx.filesDir, "lista-$n.tmp"); c.inputStream.use { i -> tmp.outputStream().use { i.copyTo(it) } }
            if (tmp.length() > 100) { tmp.renameTo(plik(ctx, n)); ok = true } else tmp.delete()
        }
        if (!ok) return null
        wczytaj(ctx); ctx.getSharedPreferences("straznik", Context.MODE_PRIVATE).edit().putLong("lista-czas", System.currentTimeMillis()).apply()
        return lista.size
    }
    fun ile() = lista.size

    fun zezwol(d: String) { synchronized(zezwolone) { zezwolone[d] = System.currentTimeMillis() + 10 * 60_000 } }

    // podróbki liter: 0→o, 1→l albo i, 3→e, 5→s, 4→a, rn→m, vv→w; słowa nazwy osobno (pineapple to nie apple)
    private fun slowa(s: String): List<String> = s.split('.', '-', '_').filter { it.isNotEmpty() }.flatMap { w ->
        val b = w.replace('0', 'o').replace('3', 'e').replace('5', 's').replace('4', 'a').replace("rn", "m").replace("vv", "w")
        listOf(w, b.replace('1', 'l'), b.replace('1', 'i')) }
    private fun bazowa(d: String): String { val c = d.split('.'); return if (c.size >= 3 && c[c.size - 2] in setOf("com", "co", "org", "net", "gov", "edu")) c.takeLast(3).joinToString(".") else c.takeLast(2).joinToString(".") }

    // null = w porządku; inaczej powód słowami
    fun ocen(nazwa: String): String? {
        val d = nazwa.lowercase().trimEnd('.')
        synchronized(zezwolone) { zezwolone[d]?.let { if (it > System.currentTimeMillis()) return null else zezwolone.remove(d) } }
        val t = Tekst::t
        var s = d
        while (s.contains('.')) { lista[s]?.let { return if (it == "cert") t("strona z listy oszustw CERT Polska", "site on the CERT Polska scam list") else t("strona rozsyła złośliwe oprogramowanie (URLhaus)", "site spreads malware (URLhaus)") }; s = s.substringAfter('.') }
        val baz = bazowa(d); val tld = d.substringAfterLast('.')
        val sl = slowa(d.removeSuffix(".$tld")); val oryg = d.removeSuffix(".$tld").split('.', '-', '_')
        for ((marka, oficjalne) in MARKI) if (sl.any { it.startsWith(marka) } && oficjalne.none { baz == it || d.endsWith(".$it") }) {
            val podrobka = oryg.none { it.startsWith(marka) }   // m1crosoft - litery zamienione cyframi
            if (podrobka || tld in PODEJRZANE) return t("udaje $marka", "pretends to be $marka")
        }
        if (tld in PODEJRZANE && STRASZAKI.any { d.contains(it) }) return t("fałszywy alarm o wirusie albo „czyszczeniu” telefonu", "fake virus or phone “cleaning” alert")
        return null
    }
}
