package pl.velivo.straznik

import android.content.Context
import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.security.keystore.StrongBoxUnavailableException
import java.io.File
import java.math.BigInteger
import java.net.HttpURLConnection
import java.net.URL
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.cert.X509Certificate

// 🛡 Czy system jest oryginalny - dowód z układu bezpieczeństwa telefonu (Android Key Attestation), nie z napisów w Ustawieniach.
// Układ (TEE / StrongBox) podpisuje zaświadczenie kluczem, którego łańcuch kończy się kluczem głównym Google. Zaświadczenie mówi:
//  - stan uruchamiania (Verified Boot): bootloader sam porównał skrót (hash) jądra i systemu z kluczem producenta - zielony = zgodne,
//  - czy bootloader jest zablokowany, skrót klucza, którym podpisano system, i skrót obrazów startowych (jądro + system, Android 10+),
//  - wersję systemu i datę poprawek zapisaną w sprzęcie.
// Do tego Strażnik pamięta skróty z pierwszego sprawdzenia: zmiana klucza systemu = system podmieniony; zmiana skrótu obrazów bez
// aktualizacji (ta sama data poprawek) = jądro albo system zmienione.
object Oryginalnosc {
    enum class Poziom { OK, UWAGA, ZLE }
    class Punkt(val poziom: Poziom, val tytul: String, val opis: String)
    class Wynik(val poziom: Poziom, val naglowek: String, val opis: String, val punkty: List<Punkt>, val czas: Long)

    // skróty SHA-256 kluczy głównych Google dla zaświadczeń sprzętowych (developer.android.com → Key attestation → root certificates, pobrane 2026-12-01)
    private val GOOGLE = setOf(
        "feb2ea7551ee316ed4bb443c8293b884dbfdea40b603ee3e4f4a897e4580fbae",   // RSA, serialNumber f92009e853b6b045 (kilka wydań certyfikatu, ten sam klucz)
        "3ee44512a1af2beb39c889490c60ea3f82e43f5d5a5532f5ab9419f676cd07ec")   // Key Attestation CA1 (ECDSA, od 2025)
    private const val OID = "1.3.6.1.4.1.11129.2.1.17"
    @Volatile var ostatni: Wynik? = null

    private fun hex(b: ByteArray) = b.joinToString("") { "%02x".format(it) }

    // prosty czytnik DER (tylko to, czego potrzeba do zaświadczenia)
    private class T(val cls: Int, val tag: Long, val s: Int, val e: Int)
    private fun dzieci(b: ByteArray, s: Int, e: Int): List<T> {
        val out = ArrayList<T>(); var p = s
        while (p < e) {
            val f = b[p++].toInt() and 0xff
            var tag = (f and 0x1f).toLong()
            if (tag == 31L) { tag = 0; while (true) { val x = b[p++].toInt() and 0xff; tag = (tag shl 7) or (x and 0x7f).toLong(); if (x and 0x80 == 0) break } }
            var l = b[p++].toInt() and 0xff
            if (l >= 0x80) { val n = l and 0x7f; l = 0; repeat(n) { l = (l shl 8) or (b[p++].toInt() and 0xff) } }
            out.add(T(f shr 6, tag, p, p + l)); p += l
        }
        return out
    }
    private fun liczba(b: ByteArray, t: T) = BigInteger(b.copyOfRange(t.s, t.e)).toLong()
    private fun bajty(b: ByteArray, t: T) = b.copyOfRange(t.s, t.e)

    private class Atest(val wersja: Long, val poziom: Long, val stanStartu: Long?, val zablokowany: Boolean?, val kluczSystemu: String?, val skrotObrazow: String?, val system: Long?, val poprawki: Long?)

    private fun czytaj(cert: X509Certificate): Atest? {
        val ext = cert.getExtensionValue(OID) ?: return null
        val o = dzieci(ext, 0, ext.size).first()          // OCTET STRING z zawartością rozszerzenia
        val kd = dzieci(ext, o.s, o.e).first()            // KeyDescription
        val p = dzieci(ext, kd.s, kd.e)
        var stan: Long? = null; var blok: Boolean? = null; var klucz: String? = null; var skrot: String? = null; var sys: Long? = null; var popr: Long? = null
        for (lista in listOf(p[6], p[7])) for (t in dzieci(ext, lista.s, lista.e)) {   // programowa, potem sprzętowa - sprzętowa wygrywa
            if (t.cls != 2) continue
            val w = dzieci(ext, t.s, t.e).firstOrNull() ?: continue
            when (t.tag) {
                704L -> { val r = dzieci(ext, w.s, w.e)
                    klucz = hex(bajty(ext, r[0])); blok = ext[r[1].s].toInt() != 0; stan = liczba(ext, r[2]); if (r.size > 3) skrot = hex(bajty(ext, r[3])) }
                705L -> sys = liczba(ext, w)
                706L -> popr = liczba(ext, w)
            }
        }
        return Atest(liczba(ext, p[0]), liczba(ext, p[1]), stan, blok, klucz, skrot, sys, popr)
    }

    // lista kluczy odwołanych przez Google (wycieki kluczy - nimi podrabia się „oryginalne” telefony); bez internetu - wynik mówi, że niesprawdzone
    private fun odwolane(): Set<String>? = try {
        val c = URL("https://android.googleapis.com/attestation/status").openConnection() as HttpURLConnection
        c.connectTimeout = 8000; c.readTimeout = 8000
        val txt = c.inputStream.bufferedReader().use { it.readText() }
        Regex("\"([0-9a-fA-F]+)\"\\s*:\\s*\\{").findAll(txt).map { it.groupValues[1].lowercase().trimStart('0') }.toSet()
    } catch (e: Exception) { null }

    private fun lancuch(silny: Boolean, wyzwanie: ByteArray): Array<X509Certificate> {
        val alias = "velivo-straznik"
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        try {
            val spec = KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_SIGN).setDigests(KeyProperties.DIGEST_SHA256).setAttestationChallenge(wyzwanie)
            if (silny && Build.VERSION.SDK_INT >= 28) spec.setIsStrongBoxBacked(true)
            KeyPairGenerator.getInstance(KeyProperties.KEY_ALGORITHM_EC, "AndroidKeyStore").apply { initialize(spec.build()) }.generateKeyPair()
            return ks.getCertificateChain(alias).map { it as X509Certificate }.toTypedArray()
        } finally { runCatching { ks.deleteEntry(alias) } }
    }

    private fun su() = listOf("/system/bin/su", "/system/xbin/su", "/sbin/su", "/system/app/Superuser.apk", "/data/adb/magisk", "/data/adb/ksu", "/data/adb/ap").any { runCatching { File(it).exists() }.getOrDefault(false) }
    private fun maAplikacje(ctx: Context, vararg p: String) = p.firstOrNull { runCatching { ctx.packageManager.getPackageInfo(it, 0) }.isSuccess }

    // pełne sprawdzenie (sieć - wołać w tle)
    fun sprawdz(ctx: Context): Wynik {
        val pk = ArrayList<Punkt>(); val t = Tekst::t
        fun dodaj(p: Poziom, a: String, b: String) { pk.add(Punkt(p, a, b)) }
        val wyzwanie = ByteArray(16).also { SecureRandom().nextBytes(it) }
        var chain: Array<X509Certificate>? = null; var blad: String? = null
        try { chain = try { lancuch(true, wyzwanie) } catch (e: StrongBoxUnavailableException) { lancuch(false, wyzwanie) } catch (e: Exception) { lancuch(false, wyzwanie) } }
        catch (e: Exception) { blad = e.javaClass.simpleName + ": " + e.message }
        val at = chain?.firstOrNull()?.let { runCatching { czytaj(it) }.getOrNull() }
        var google = false; var spojny = false
        if (chain != null && chain.size >= 2) {
            spojny = (0 until chain.size - 1).all { i -> runCatching { chain[i].verify(chain[i + 1].publicKey); true }.getOrDefault(false) }
            val root = chain.last(); google = hex(MessageDigest.getInstance("SHA-256").digest(root.publicKey.encoded)) in GOOGLE
        }
        val model = "${Build.MANUFACTURER} ${Build.MODEL}"
        dodaj(Poziom.OK, t("Model: $model", "Model: $model"), t("Android ${Build.VERSION.RELEASE}, jądro ${System.getProperty("os.version") ?: "?"}", "Android ${Build.VERSION.RELEASE}, kernel ${System.getProperty("os.version") ?: "?"}"))
        val sprzet = at != null && spojny && google
        if (at == null) dodaj(Poziom.UWAGA, t("Brak zaświadczenia sprzętowego", "No hardware attestation"), t("Telefon nie podaje zaświadczenia – oryginalności nie da się potwierdzić sprzętowo.", "The phone gives no attestation – originality cannot be confirmed by hardware.") + (blad?.let { " ($it)" } ?: ""))
        else if (!spojny || !google) dodaj(Poziom.ZLE, t("Zaświadczenie nie od Google", "Attestation not from Google"), t("Łańcuch podpisów nie kończy się kluczem Google – zaświadczenie mogło być podrobione.", "The signature chain does not end at a Google key – the attestation may be forged."))
        else dodaj(Poziom.OK, t("Zaświadczenie sprzętowe: " + (if (at.poziom == 2L) "StrongBox" else if (at.poziom == 1L) "TEE" else "programowe"), "Hardware attestation: " + (if (at.poziom == 2L) "StrongBox" else if (at.poziom == 1L) "TEE" else "software")), t("podpis prowadzi do klucza Google", "signature leads to a Google key"))
        if (sprzet && at!!.poziom == 0L) dodaj(Poziom.UWAGA, t("Zaświadczenie tylko programowe", "Software-only attestation"), t("Telefon nie ma osobnego układu bezpieczeństwa – wynik mniej pewny.", "No separate security chip – result less certain."))

        if (sprzet && chain != null) {
            val rev = odwolane()
            if (rev == null) dodaj(Poziom.UWAGA, t("Odwołane klucze: niesprawdzone", "Revoked keys: not checked"), t("Brak internetu – lista Google niedostępna.", "No internet – Google list unavailable."))
            else if (chain.any { it.serialNumber.toString(16).lowercase().trimStart('0') in rev }) dodaj(Poziom.ZLE, t("Klucz telefonu odwołany przez Google", "Phone key revoked by Google"), t("Klucz z tego telefonu wyciekł albo był podrobiony – częsty znak podróbki.", "This phone's key leaked or was forged – a common sign of a fake."))
            else dodaj(Poziom.OK, t("Klucz nieodwołany", "Key not revoked"), t("lista Google sprawdzona", "Google list checked"))
        }
        val st = if (sprzet) at!!.stanStartu else null
        when {
            st == null -> {}
            st == 0L && at!!.zablokowany == true -> dodaj(Poziom.OK, t("Uruchamianie: zielone", "Boot: green"), t("bootloader porównał skrót jądra i systemu z kluczem producenta – zgodne; bootloader zablokowany", "bootloader compared the kernel and system hash with the maker's key – match; bootloader locked"))
            st == 1L -> dodaj(Poziom.UWAGA, t("System spoza producenta", "System not from the maker"), t("System podpisany własnym kluczem (żółty stan) – nie jest oprogramowaniem producenta.", "System signed with a custom key (yellow) – not the maker's software."))
            st == 2L || at!!.zablokowany == false -> dodaj(Poziom.ZLE, t("Bootloader odblokowany", "Bootloader unlocked"), t("Jądro i system nie są sprawdzane przy starcie – mogły być podmienione.", "Kernel and system are not verified at boot – they may have been replaced."))
            else -> dodaj(Poziom.ZLE, t("Błąd weryfikacji startu", "Boot verification failed"), t("Skrót systemu nie zgadza się z kluczem.", "System hash does not match the key."))
        }
        // 🔑 porównanie skrótów z pierwszym sprawdzeniem
        val sp = ctx.getSharedPreferences("straznik", Context.MODE_PRIVATE)
        if (sprzet && at!!.kluczSystemu != null) {
            val k0 = sp.getString("klucz", null); val h0 = sp.getString("skrot", null); val p0 = sp.getLong("poprawki", 0)
            when {
                k0 == null -> { sp.edit().putString("klucz", at.kluczSystemu).putString("skrot", at.skrotObrazow).putLong("poprawki", at.poprawki ?: 0).apply()
                    dodaj(Poziom.OK, t("Skróty systemu zapamiętane", "System hashes saved"), t("klucz ${at.kluczSystemu.take(16)}… – każda podmiana zostanie wykryta", "key ${at.kluczSystemu.take(16)}… – any swap will be detected")) }
                k0 != at.kluczSystemu -> dodaj(Poziom.ZLE, t("Zmienił się klucz systemu", "System key changed"), t("System podpisany innym kluczem niż przy pierwszym sprawdzeniu – został podmieniony.", "System is signed with a different key than at the first check – it was replaced."))
                at.skrotObrazow != null && h0 != null && h0 != at.skrotObrazow && (at.poprawki ?: 0) == p0 -> dodaj(Poziom.ZLE, t("Jądro lub system zmienione", "Kernel or system changed"), t("Skrót obrazów startowych inny niż przy pierwszym sprawdzeniu, a aktualizacji nie było.", "Boot image hash differs from the first check and there was no update."))
                else -> { sp.edit().putString("skrot", at.skrotObrazow).putLong("poprawki", at.poprawki ?: 0).apply()
                    dodaj(Poziom.OK, t("Skróty zgodne z pierwszym sprawdzeniem", "Hashes match the first check"), t("klucz ${at.kluczSystemu.take(16)}…", "key ${at.kluczSystemu.take(16)}…")) }
            }
        }
        if (sprzet && at!!.poprawki != null) {
            val p = at.poprawki; val r = p / 100; val m = p % 100
            val ust = Build.VERSION.SECURITY_PATCH.take(7).replace("-", "").toLongOrNull()
            if (ust != null && ust != p && p > 0) dodaj(Poziom.ZLE, t("Ustawienia kłamią o poprawkach", "Settings lie about patches"), t("Ustawienia: ${Build.VERSION.SECURITY_PATCH}, sprzęt: $r-%02d – informacje o systemie podrobione.".format(m), "Settings: ${Build.VERSION.SECURITY_PATCH}, hardware: $r-%02d – system info forged.".format(m)))
            val cal = java.util.Calendar.getInstance(); val wiek = (cal.get(java.util.Calendar.YEAR) - r) * 12 + (cal.get(java.util.Calendar.MONTH) + 1 - m)
            if (p > 0) dodaj(if (wiek > 6) Poziom.UWAGA else Poziom.OK, t("Poprawki z $r-%02d".format(m), "Patches from $r-%02d".format(m)), if (wiek > 6) t("$wiek miesięcy – sprawdź aktualizację systemu", "$wiek months – check for a system update") else t("dane ze sprzętu, nie z Ustawień", "from hardware, not from Settings"))
        }
        // 🔓 root i klucze testowe
        val magisk = maAplikacje(ctx, "com.topjohnwu.magisk", "io.github.huskydg.magisk", "me.weishu.kernelsu", "me.bmax.apatch", "eu.chainfire.supersu")
        if (su() || magisk != null) dodaj(Poziom.ZLE, t("Telefon zrootowany", "Phone is rooted"), t("Znaleziono " + (magisk ?: "su") + " – aplikacje mogą przejąć cały telefon.", "Found " + (magisk ?: "su") + " – apps can take over the whole phone."))
        else dodaj(Poziom.OK, t("Bez roota", "Not rooted"), t("brak Magisk / su", "no Magisk / su"))
        if (Build.TAGS?.contains("test-keys") == true) dodaj(Poziom.ZLE, t("System z kluczami testowymi", "System with test keys"), t("To nie jest wydanie producenta (test-keys).", "Not a maker release (test-keys)."))
        if (!Build.FINGERPRINT.lowercase().startsWith(Build.BRAND.lowercase())) dodaj(Poziom.UWAGA, t("Odcisk systemu nie pasuje do marki", "System fingerprint does not match brand"), Build.FINGERPRINT)

        val zle = pk.any { it.poziom == Poziom.ZLE }; val uw = pk.any { it.poziom == Poziom.UWAGA }
        val poz = if (zle) Poziom.ZLE else if (!sprzet || uw && st != 0L) Poziom.UWAGA else Poziom.OK
        val (n, o) = when (poz) {
            Poziom.OK -> t("Telefon oryginalny", "Original phone") to t("System producenta ${Build.MANUFACTURER}, potwierdzony przez układ bezpieczeństwa telefonu", "${Build.MANUFACTURER} system, confirmed by the phone's security chip")
            Poziom.UWAGA -> t("Nie da się w pełni potwierdzić", "Cannot fully confirm") to t("Szczegóły poniżej", "Details below")
            Poziom.ZLE -> t("System zmieniony albo podmieniony", "System modified or replaced") to (pk.first { it.poziom == Poziom.ZLE }.tytul)
        }
        return Wynik(poz, n, o, pk, System.currentTimeMillis()).also { ostatni = it }
    }

    fun raport(w: Wynik) = buildString {
        append("Velivo Strażnik – ${Build.MANUFACTURER} ${Build.MODEL}\n${w.naglowek}\n")
        for (p in w.punkty) append(if (p.poziom == Poziom.OK) "✓ " else if (p.poziom == Poziom.UWAGA) "! " else "✗ ").append(p.tytul).append(" – ").append(p.opis).append('\n')
    }
}
