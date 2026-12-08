package pl.velivo.straznik

import android.content.Context
import android.net.VpnService
import android.os.Build
import com.wireguard.android.backend.GoBackend
import com.wireguard.android.backend.Tunnel
import com.wireguard.config.Config
import com.wireguard.crypto.KeyPair
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder
import java.text.Collator
import java.util.Locale
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicLong

// 🌍 VPN Velivo Strażnika (WireGuard, oficjalna biblioteka): darmowy Cloudflare WARP albo serwery Mullvad (kraj i miasto), MTU na lokalizację,
// pomiar prędkości i adres w internecie. Android pozwala na jeden VPN naraz: włączony VPN zastępuje lokalny filtr linków (Ochrona) -
// nazwy stron sprawdza wtedy DNS Quad9 w tunelu; po wyłączeniu VPN filtr Strażnika wraca. Kill Switch robi Android (Zawsze włączony + Blokuj bez VPN).
object Vpn {
    private const val NAZWA = "velivo"
    private var backend: GoBackend? = null
    @Volatile var stan = Tunnel.State.DOWN; private set
    private val tunel = object : Tunnel {
        override fun getName() = NAZWA
        override fun onStateChange(newState: Tunnel.State) { stan = newState }
    }
    // wszystko poza sieciami domowymi (jak „Exclude private IPs” w WireGuard) - drukarka, NUCBOX, router w domu wprost
    private const val BEZ_DOMU = "0.0.0.0/5, 8.0.0.0/7, 11.0.0.0/8, 12.0.0.0/6, 16.0.0.0/4, 32.0.0.0/3, 64.0.0.0/2, 128.0.0.0/3, 160.0.0.0/5, 168.0.0.0/6, 172.0.0.0/12, 172.32.0.0/11, 172.64.0.0/10, 172.128.0.0/9, 173.0.0.0/8, 174.0.0.0/7, 176.0.0.0/4, 192.0.0.0/9, 192.128.0.0/11, 192.160.0.0/13, 192.169.0.0/16, 192.170.0.0/15, 192.172.0.0/14, 192.176.0.0/12, 192.192.0.0/10, 193.0.0.0/8, 194.0.0.0/7, 196.0.0.0/6, 200.0.0.0/5, 208.0.0.0/4, 224.0.0.0/3, ::/0"

    private fun sp(c: Context) = c.getSharedPreferences("straznik", Context.MODE_PRIVATE)
    private fun lok(c: Context) = File(c.filesDir, "lokalizacje").apply { mkdirs() }
    private fun gb(c: Context) = backend ?: GoBackend(c.applicationContext).also { backend = it }
    fun wlaczony(c: Context) = sp(c).getBoolean("vpn", false)
    val dziala get() = stan == Tunnel.State.UP
    fun lokalizacje(c: Context) = (lok(c).listFiles { f -> f.name.endsWith(".conf") } ?: emptyArray()).map { it.name.removeSuffix(".conf") }.sortedWith(Collator.getInstance())
    fun aktywna(c: Context) = sp(c).getString("vpn-akt", "") ?: ""

    // 🔁 „Zawsze włączony VPN” Androida uruchamia usługę WireGuard - ona przywraca wybrany tryb: VPN albo filtr linków
    fun przyStarcie(c: Context) = GoBackend.setAlwaysOnCallback { Thread { if (wlaczony(c)) wlacz(c) else Ochrona.start(c) }.start() }

    private fun nazwaPliku(n: String) = n.filter { it !in "\\/:*?\"<>|" }.take(60)
    fun zapisz(c: Context, nazwa: String, conf: String): String {
        val n = nazwaPliku(nazwa); File(lok(c), "$n.conf").writeText(conf); sp(c).edit().putString("vpn-akt", n).apply(); return n
    }
    fun usun(c: Context, n: String) { File(lok(c), "$n.conf").delete() }

    fun mtu(c: Context, n: String): Int? = runCatching { Regex("(?im)^\\s*MTU\\s*=\\s*(\\d+)").find(File(lok(c), "$n.conf").readText())?.groupValues?.get(1)?.toInt() }.getOrNull()
    // 1420 - standard WireGuard (najszybciej), 1280 - najpewniej (sieci komórkowe, hotele); null = domyślne silnika. Włączony VPN - od razu od nowa.
    fun ustawMtu(c: Context, n: String, m: Int?): String {
        val f = File(lok(c), "$n.conf")
        var t = f.readText().replace(Regex("(?im)^[ \\t]*MTU[ \\t]*=.*(\\r?\\n)?"), "")
        if (m != null) t = Regex("(?im)^[ \\t]*\\[Interface\\][ \\t]*(?=\\r?$)").replaceFirst(t, "$0\nMTU = $m")
        f.writeText(t)
        return if (dziala && n == aktywna(c)) wlacz(c) else "✅ MTU ${m ?: Tekst.t("domyślne", "default")}"
    }

    // gotowy plik dla silnika: sieć domowa wprost, a przy ochronie linków DNS Quad9 (odcina złośliwe strony) - zamiast DNS dostawcy
    private fun przygotuj(c: Context, t0: String): String {
        var t = t0.replace(Regex("(?im)^\\s*AllowedIPs\\s*=.*$"), "AllowedIPs = $BEZ_DOMU")
        if (Ochrona.wlaczona(c)) t = if (Regex("(?im)^\\s*DNS\\s*=").containsMatchIn(t)) t.replace(Regex("(?im)^\\s*DNS\\s*=.*$"), "DNS = 9.9.9.9, 149.112.112.112")
            else Regex("(?im)^[ \\t]*\\[Interface\\][ \\t]*(?=\\r?$)").replaceFirst(t, "$0\nDNS = 9.9.9.9, 149.112.112.112")
        else { val dns = Regex("(?im)^\\s*DNS\\s*=(.*)$").find(t)?.groupValues?.get(1).orEmpty()   // prywatny DNS dostawcy (Mullvad 10.64.0.1) zostaje w tunelu
            val wTunelu = dns.split(',').map { it.trim() }.filter { Regex("^(10\\.|192\\.168\\.|172\\.(1[6-9]|2\\d|3[01])\\.)").containsMatchIn(it) }.joinToString("") { ", $it/32" }
            if (wTunelu.isNotEmpty()) t = t.replace("AllowedIPs = $BEZ_DOMU", "AllowedIPs = $BEZ_DOMU$wTunelu") }
        return t
    }

    // włączenie (w tle - silnik WireGuard czeka na sieć): filtr linków ustępuje miejsca tunelowi (jeden VPN naraz)
    @Synchronized fun wlacz(c: Context): String {
        val n = aktywna(c); val f = File(lok(c), "$n.conf")
        if (n.isEmpty() || !f.exists()) return "❌ " + Tekst.t("Najpierw wybierz lokalizację (Darmowy WARP albo kraj).", "Pick a location first (free WARP or a country).")
        return try {
            val cfg = Config.parse(przygotuj(c, f.readText()).byteInputStream())
            if (dziala) runCatching { gb(c).setState(tunel, Tunnel.State.DOWN, null) }
            Ochrona.stop(c)
            stan = gb(c).setState(tunel, Tunnel.State.UP, cfg)
            sp(c).edit().putBoolean("vpn", true).apply()
            "✅ " + Tekst.t("VPN włączony – ", "VPN on – ") + n
        } catch (e: Exception) { "❌ " + Tekst.t("VPN się nie włączył: ", "VPN did not start: ") + (e.message ?: e.javaClass.simpleName) }
    }

    @Synchronized fun wylacz(c: Context): String {
        runCatching { stan = gb(c).setState(tunel, Tunnel.State.DOWN, null) }
        sp(c).edit().putBoolean("vpn", false).apply()
        Ochrona.start(c)   // filtr linków wraca, jeśli jest włączony
        return "⚪ " + Tekst.t("VPN wyłączony", "VPN off")
    }

    // ---------- 🔒 Kill Switch: ustawienie Androida ----------
    // Android 10+ nie daje aplikacjom czytać ustawień systemu (Settings.Secure zwraca puste albo stare), ale mówi to samo działającej usłudze VPN tej aplikacji
    // (isAlwaysOn / isLockdownEnabled) - pytamy usługę WireGuard albo filtr linków; nic nie działa = null (stan pokaże się po włączeniu VPN)
    private fun usluga(): VpnService? {
        Ochrona.inst?.let { return it }
        return runCatching {
            val f = GoBackend::class.java.getDeclaredField("vpnService").apply { isAccessible = true }.get(null) ?: return null
            if (f.javaClass.getDeclaredMethod("isDone").apply { isAccessible = true }.invoke(f) != true) return null
            f.javaClass.getDeclaredMethod("get", Long::class.javaPrimitiveType, TimeUnit::class.java).apply { isAccessible = true }.invoke(f, 0L, TimeUnit.MILLISECONDS) as? VpnService
        }.getOrNull()
    }
    fun zawsze(): Boolean? = if (Build.VERSION.SDK_INT >= 29) runCatching { usluga()?.isAlwaysOn }.getOrNull() else null
    fun blokada(): Boolean? = if (Build.VERSION.SDK_INT >= 29) runCatching { usluga()?.isLockdownEnabled }.getOrNull() else null

    // ---------- połączenia (z DoH Cloudflare, gdy filtr operatora nie zna adresu - jak na Windows) ----------
    private fun http(url: String, metoda: String = "GET", body: String? = null, typ: String = "application/json", naglowki: Map<String, String> = emptyMap()): Pair<Int, String> {
        val k = URL(url).openConnection() as HttpURLConnection
        k.connectTimeout = 15000; k.readTimeout = 20000; k.requestMethod = metoda
        naglowki.forEach { (a, b) -> k.setRequestProperty(a, b) }
        if (body != null) { k.doOutput = true; k.setRequestProperty("Content-Type", typ); k.outputStream.use { it.write(body.toByteArray()) } }
        val kod = k.responseCode
        val t = (if (kod in 200..299) k.inputStream else k.errorStream)?.bufferedReader()?.use { it.readText() } ?: ""
        k.disconnect(); return kod to t
    }

    // ✨ darmowy VPN: konto Cloudflare WARP zakładane przez program (bez e-maila i opłat), klucz WireGuard z biblioteki
    fun utworzWarp(c: Context): String = try {
        val kp = KeyPair(); val pub = kp.publicKey.toBase64()
        val cia = JSONObject().put("key", pub).put("install_id", "").put("fcm_token", "").put("tos", java.text.SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss.SSS'Z'", Locale.US).apply { timeZone = java.util.TimeZone.getTimeZone("UTC") }.format(java.util.Date()))
            .put("model", "PC").put("type", "Android").put("locale", "pl_PL").toString()
        val (kod, odp) = http("https://api.cloudflareclient.com/v0a2158/reg", "POST", cia, naglowki = mapOf("CF-Client-Version" to "a-6.11-2223", "User-Agent" to "okhttp/3.12.1"))
        if (kod !in 200..299) "❌ Cloudflare " + Tekst.t("odmówił", "refused") + " ($kod)" else {
            val j = JSONObject(odp).getJSONObject("config"); val peer = j.getJSONArray("peers").getJSONObject(0); val ad = j.getJSONObject("interface").getJSONObject("addresses")
            val conf = "[Interface]\nPrivateKey = ${kp.privateKey.toBase64()}\nAddress = ${ad.getString("v4")}/32, ${ad.getString("v6")}/128\nDNS = 1.1.1.1, 1.0.0.1\nMTU = 1420\n\n[Peer]\nPublicKey = ${peer.getString("public_key")}\nAllowedIPs = 0.0.0.0/0, ::/0\nEndpoint = ${peer.getJSONObject("endpoint").getString("host")}\nPersistentKeepalive = 25\n"
            zapisz(c, "Cloudflare WARP", conf); "✅ " + Tekst.t("Darmowy VPN utworzony (Cloudflare WARP).", "Free VPN created (Cloudflare WARP).")
        }
    } catch (e: Exception) { "❌ " + (e.message ?: e.javaClass.simpleName) }

    // ---------- 🌍 Mullvad: numer konta → klucz tego telefonu (jedno urządzenie na koncie), lista krajów i miast ----------
    class Serwer(val ip: String, val klucz: String)
    class Miasto(val nazwa: String, val serwery: List<Serwer>)
    class Kraj(val kod: String, val nazwa: String, val miasta: List<Miasto>)
    fun maKonto(c: Context) = sp(c).getString("mullvad-adres", null) != null
    fun wyloguj(c: Context) = sp(c).edit().remove("mullvad-konto").remove("mullvad-klucz").remove("mullvad-adres").apply()

    fun zaloguj(c: Context, konto0: String): String {
        val konto = konto0.filter { it.isDigit() }
        if (konto.length != 16) return "❌ " + Tekst.t("Numer konta Mullvad ma 16 cyfr.", "A Mullvad account number has 16 digits.")
        return try {
            val kp = KeyPair(); val pub = kp.publicKey.toBase64()
            var (kod, adres) = http("https://api.mullvad.net/wg/", "POST", "account=$konto&pubkey=" + URLEncoder.encode(pub, "UTF-8"), "application/x-www-form-urlencoded")
            adres = adres.trim()
            if (kod !in 200..299 || !Regex("^[0-9a-f:/.,]+$").matches(adres)) {   // zapasowo: konto i urządzenia (API v1)
                val (k2, tok) = http("https://api.mullvad.net/auth/v1/token", "POST", JSONObject().put("account_number", konto).toString())
                if (k2 !in 200..299) return "❌ " + Tekst.t("Mullvad nie przyjął numeru konta ($k2) – sprawdź numer i opłacony czas.", "Mullvad rejected the account number ($k2).")
                val (k3, d) = http("https://api.mullvad.net/accounts/v1/devices", "POST", JSONObject().put("pubkey", pub).put("hijack_dns", false).toString(), naglowki = mapOf("Authorization" to "Bearer " + JSONObject(tok).getString("access_token")))
                if (k3 !in 200..299) return "❌ " + if (d.contains("MAX_DEVICES", true)) Tekst.t("Na koncie jest już 5 urządzeń – usuń jedno na mullvad.net.", "The account already has 5 devices.") else "Mullvad ($k3)"
                val o = JSONObject(d); adres = o.getString("ipv4_address") + (o.optString("ipv6_address").takeIf { it.isNotEmpty() }?.let { ",$it" } ?: "")
            }
            sp(c).edit().putString("mullvad-konto", konto).putString("mullvad-klucz", kp.privateKey.toBase64()).putString("mullvad-adres", adres).apply()
            "✅ " + Tekst.t("Konto Mullvad zapisane – wybierz kraj.", "Mullvad account saved – pick a country.")
        } catch (e: Exception) { "❌ " + Tekst.t("Brak połączenia z Mullvad: ", "Cannot reach Mullvad: ") + (e.message ?: "") }
    }

    fun kraje(c: Context): List<Kraj> {
        val zapas = File(c.filesDir, "mullvad-serwery.json")
        val t = runCatching { http("https://api.mullvad.net/public/relays/wireguard/v1/").second.also { if (it.contains("countries")) zapas.writeText(it) } }.getOrNull()
            ?.takeIf { it.contains("countries") } ?: runCatching { zapas.readText() }.getOrNull() ?: return emptyList()
        val a = JSONObject(t).getJSONArray("countries"); val w = ArrayList<Kraj>()
        for (i in 0 until a.length()) { val k = a.getJSONObject(i); val m = k.getJSONArray("cities"); val miasta = ArrayList<Miasto>()
            for (x in 0 until m.length()) { val mi = m.getJSONObject(x); val r = mi.getJSONArray("relays")
                val s = (0 until r.length()).map { r.getJSONObject(it) }.filter { it.has("ipv4_addr_in") && it.has("public_key") }.map { Serwer(it.getString("ipv4_addr_in"), it.getString("public_key")) }
                if (s.isNotEmpty()) miasta.add(Miasto(mi.getString("name"), s)) }
            val kod = k.getString("code"); val nazwa = runCatching { Locale.Builder().setRegion(kod.uppercase()).build().displayCountry }.getOrNull().orEmpty().ifEmpty { k.getString("name") }
            if (miasta.isNotEmpty()) w.add(Kraj(kod, nazwa, miasta)) }
        return w.sortedWith(compareBy(Collator.getInstance()) { it.nazwa })
    }

    // lokalizacja „Mullvad – kraj, miasto” (losowy serwer w mieście) i od razu połączenie
    fun polacz(c: Context, k: Kraj, m: Miasto): String {
        val p = sp(c); val klucz = p.getString("mullvad-klucz", null) ?: return "❌ " + Tekst.t("Najpierw numer konta Mullvad.", "Enter the Mullvad account number first.")
        val s = m.serwery.random()
        val adres = (p.getString("mullvad-adres", "") ?: "").split(',').map { it.trim() }.filter { it.isNotEmpty() }.joinToString(", ")
        zapisz(c, "Mullvad – ${k.nazwa}, ${m.nazwa}", "[Interface]\nPrivateKey = $klucz\nAddress = $adres\nDNS = 10.64.0.1\n\n[Peer]\nPublicKey = ${s.klucz}\nAllowedIPs = 0.0.0.0/0, ::/0\nEndpoint = ${s.ip}:51820\nPersistentKeepalive = 25\n")
        return wlacz(c)
    }

    // ---------- 🚀 pomiar i 🌐 adres (zwykłą drogą telefonu: z VPN - przez tunel; bez VPN - łączem, wynik zapamiętany do porównania) ----------
    fun pomiar(): Pair<String, String> = try {
        var ping = Long.MAX_VALUE
        repeat(4) { i -> val t0 = System.nanoTime(); http("https://speed.cloudflare.com/__down?bytes=0"); val ms = (System.nanoTime() - t0) / 1_000_000; if (i > 0) ping = minOf(ping, ms) }
        val bajty = AtomicLong(); val koniec = System.nanoTime() + 8_000_000_000L
        val w = (1..4).map { Thread { runCatching { while (System.nanoTime() < koniec && bajty.get() < 200L shl 20) {
            val k = URL("https://speed.cloudflare.com/__down?bytes=25000000").openConnection() as HttpURLConnection; k.connectTimeout = 10000; k.readTimeout = 10000
            k.inputStream.use { s -> val b = ByteArray(65536); while (System.nanoTime() < koniec) { val n = s.read(b); if (n < 0) break; if (bajty.addAndGet(n.toLong()) >= 200L shl 20) break } }
            k.disconnect() } } }.also { it.start() } }
        val t0 = System.nanoTime(); w.forEach { it.join() }; val sek = (System.nanoTime() - t0) / 1e9
        if (bajty.get() == 0L) "–" to Tekst.t("nic nie przyszło", "nothing arrived")
        else "${(bajty.get() * 8 / 1e6 / sek).toInt()} Mb/s" to Tekst.t("opóźnienie", "latency") + " $ping ms"
    } catch (e: Exception) { "–" to (e.message ?: Tekst.t("brak połączenia", "no connection")) }

    fun adres(): Pair<String, String> = try {
        val j = JSONObject(http("https://ipinfo.io/json").second)
        j.optString("ip", "–") to listOf(j.optString("city"), j.optString("country")).filter { it.isNotEmpty() }.joinToString(", ") + j.optString("org").replace(Regex("^AS\\d+\\s*"), "").let { if (it.isEmpty()) "" else " · $it" }
    } catch (e: Exception) { "–" to Tekst.t("brak odpowiedzi", "no answer") }
}
