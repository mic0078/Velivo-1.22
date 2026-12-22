package pl.velivo.schowek

import android.content.Context
import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.EOFException
import java.io.IOException
import java.io.InputStream
import java.io.OutputStream
import java.math.BigInteger
import java.security.KeyFactory
import java.security.KeyPair
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.interfaces.ECPublicKey
import java.security.spec.ECGenParameterSpec
import java.security.spec.ECPoint
import java.security.spec.ECPublicKeySpec
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import java.util.zip.GZIPInputStream
import java.util.zip.GZIPOutputStream
import javax.crypto.Cipher
import javax.crypto.KeyAgreement
import javax.crypto.Mac
import javax.crypto.SecretKey
import javax.crypto.SecretKeyFactory
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.IvParameterSpec
import javax.crypto.spec.PBEKeySpec
import javax.crypto.spec.SecretKeySpec

// 🔐 sieć Velivo Schowek - ten sam protokół co Velivo Schowek na Windows (velivo-schowek/Siec.cs, src/Rdzen/Sesja.cs):
// klucz grupy moich urządzeń → PBKDF2 (sól „Velivo Schowek v1”) → AES-256-CBC + HMAC-SHA256; UDP 41914 „jestem”, TCP 41914 z kluczami jednorazowymi (ECDH P-256, „VRZ1”).
object Siec {
    const val PORT = 41914
    const val WERSJA = 2
    private const val EPOKA_NET = 62135596800L   // sekundy od 0001-01-01 (DateTime .NET) do 1970-01-01
    fun ts(): Long = System.currentTimeMillis() / 1000 + EPOKA_NET
    fun swiezy(m: JSONObject) = Math.abs(ts() - m.optLong("ts", 0)) <= 600

    @Volatile var kEnc: ByteArray? = null; private set
    @Volatile var kMac: ByteArray? = null; private set
    val maKlucz get() = kEnc != null
    lateinit var mojeId: String; private set
    val mojaNazwa: String get() = (Build.MANUFACTURER.replaceFirstChar { it.uppercase() } + " " + Build.MODEL).trim()

    // ---------- klucz grupy: zapisany zaszyfrowany kluczem z Android Keystore (nie da się go odczytać poza tym telefonem) ----------
    private const val ALIAS = "velivo-schowek"
    private fun ksKey(): SecretKey {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (ks.getKey(ALIAS, null) as? SecretKey)?.let { return it }
        val g = javax.crypto.KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        g.init(KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build())
        return g.generateKey()
    }
    @Volatile var dom = ""   // nazwa domu z ogłoszeń komputerów („dom”) - gdy komputer nie podał jeszcze gotowego adresu
    private var app: Context? = null   // kontekst aplikacji: zapis znalezionego adresu
    fun start(ctx: Context) {
        app = ctx.applicationContext
        val p = ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE)
        mojeId = p.getString("id", null) ?: UUID.randomUUID().toString().replace("-", "").also { p.edit().putString("id", it).apply() }
        if (kEnc == null) runCatching {
            val zap = p.getString("klucz", null) ?: return
            val b = Base64.decode(zap, Base64.NO_WRAP)
            val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.DECRYPT_MODE, ksKey(), GCMParameterSpec(128, b, 0, 12))
            ustaw(String(c.doFinal(b, 12, b.size - 12), Charsets.UTF_8))
        }
    }
    fun zapiszKlucz(ctx: Context, key: String) {
        val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.ENCRYPT_MODE, ksKey())
        val e = c.doFinal(key.toByteArray(Charsets.UTF_8))
        ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).edit().putString("klucz", Base64.encodeToString(c.iv + e, Base64.NO_WRAP)).apply()
        ustaw(key)
    }
    fun zapomnij(ctx: Context) { ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).edit().remove("klucz").apply(); kEnc = null; kMac = null; urzadzenia.clear() }
    private fun ustaw(key: String) {
        val f = SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256")
        val m = f.generateSecret(PBEKeySpec(key.toCharArray(), "Velivo Schowek v1".toByteArray(Charsets.UTF_8), 100000, 512)).encoded
        kEnc = m.copyOfRange(0, 32); kMac = m.copyOfRange(32, 64)
    }

    // ---------- szyfrowanie: IV (16) + AES-CBC + HMAC-SHA256 (32) ----------
    fun hmac(k: ByteArray, vararg cz: ByteArray): ByteArray { val m = Mac.getInstance("HmacSHA256"); m.init(SecretKeySpec(k, "HmacSHA256")); cz.forEach { m.update(it) }; return m.doFinal() }
    fun sha256(vararg cz: ByteArray): ByteArray { val d = MessageDigest.getInstance("SHA-256"); cz.forEach { d.update(it) }; return d.digest() }
    fun aesCbc(enc: Boolean, k: ByteArray, iv: ByteArray, b: ByteArray, off: Int = 0, n: Int = b.size): ByteArray {
        val c = Cipher.getInstance("AES/CBC/PKCS5Padding"); c.init(if (enc) Cipher.ENCRYPT_MODE else Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), IvParameterSpec(iv)); return c.doFinal(b, off, n)
    }
    fun szyfruj(plain: ByteArray, enc: ByteArray = kEnc!!, mac: ByteArray = kMac!!, licznik: Long? = null): ByteArray {
        val iv = ByteArray(16).also { SecureRandom().nextBytes(it) }
        val c = aesCbc(true, enc, iv, plain)
        val body = iv + c
        val podpis = if (licznik == null) hmac(mac, body) else hmac(mac, le8(licznik), body)
        return body + podpis
    }
    // null = nie od mojego urządzenia (zły klucz albo zmieniona treść)
    fun odszyfruj(o: ByteArray, n: Int = o.size, enc: ByteArray? = kEnc, mac: ByteArray? = kMac, licznik: Long? = null): ByteArray? {
        if (enc == null || mac == null || n < 16 + 16 + 32) return null
        val body = o.copyOfRange(0, n - 32)
        val chce = if (licznik == null) hmac(mac, body) else hmac(mac, le8(licznik), body)
        if (!MessageDigest.isEqual(chce, o.copyOfRange(n - 32, n))) return null
        return runCatching { aesCbc(false, enc, o.copyOfRange(0, 16), o, 16, n - 16 - 32) }.getOrNull()
    }
    fun le8(v: Long) = ByteArray(8) { (v shr (8 * it)).toByte() }
    fun le4(v: Int) = ByteArray(4) { (v shr (8 * it)).toByte() }
    fun gzip(b: ByteArray): ByteArray { val o = ByteArrayOutputStream(); GZIPOutputStream(o).use { it.write(b) }; return o.toByteArray() }
    fun ungzip(b: ByteArray): ByteArray = GZIPInputStream(ByteArrayInputStream(b)).use { it.readBytes() }
    fun czytaj(s: InputStream, n: Int): ByteArray { val b = ByteArray(n); var o = 0; while (o < n) { val r = s.read(b, o, n - o); if (r <= 0) throw EOFException(); o += r }; return b }

    // ---------- 🔐 klucze jednorazowe połączenia (rdzeń Velivo, „VRZ1”) - zgodne z ECDiffieHellmanCng (blob ECK1, klucz = SHA-256 z sekretu) ----------
    class Sesja(val enc: ByteArray, val mac: ByteArray) { var wyslane = 0L; var odebrane = 0L }
    private val ZNAK = "VRZ1".toByteArray(Charsets.US_ASCII)
    fun nowaPara(): KeyPair = KeyPairGenerator.getInstance("EC").apply { initialize(ECGenParameterSpec("secp256r1")) }.generateKeyPair()
    private fun do32(b: BigInteger): ByteArray { val a = b.toByteArray(); return if (a.size == 32) a else if (a.size > 32) a.copyOfRange(a.size - 32, a.size) else ByteArray(32 - a.size) + a }
    // EccPublicBlob (Windows CNG): „ECK1” + długość 32 (LE) + X + Y
    fun blob(k: KeyPair): ByteArray { val w = (k.public as ECPublicKey).w; return byteArrayOf(0x45, 0x43, 0x4B, 0x31, 32, 0, 0, 0) + do32(w.affineX) + do32(w.affineY) }
    fun wspolny(ja: KeyPair, jego: ByteArray): ByteArray {
        if (jego.size != 72 || jego[0] != 0x45.toByte() || jego[1] != 0x43.toByte() || jego[2] != 0x4B.toByte() || jego[3] != 0x31.toByte()) throw IOException("zły klucz")
        val pt = ECPoint(BigInteger(1, jego.copyOfRange(8, 40)), BigInteger(1, jego.copyOfRange(40, 72)))
        val pub = KeyFactory.getInstance("EC").generatePublic(ECPublicKeySpec(pt, (ja.public as ECPublicKey).params))
        val ka = KeyAgreement.getInstance("ECDH"); ka.init(ja.private); ka.doPhase(pub, true)
        return sha256(ka.generateSecret())   // CNG KeyDerivationFunction.Hash (SHA-256)
    }
    fun uzgodnij(wej: InputStream, wyj: OutputStream, klient: Boolean): Sesja {
        val grupa = kMac ?: throw IOException("telefon nie jest sparowany")
        val ja = nowaPara(); val moj = blob(ja); val nonce = ByteArray(16).also { SecureRandom().nextBytes(it) }
        wyj.write(ZNAK + byteArrayOf((moj.size shr 8).toByte(), moj.size.toByte()) + moj + nonce); wyj.flush()
        val z = czytaj(wej, 6); if (!z.copyOfRange(0, 4).contentEquals(ZNAK)) throw IOException("to nie jest Velivo")
        val n = (z[4].toInt() and 0xFF) shl 8 or (z[5].toInt() and 0xFF); if (n < 32 || n > 512) throw IOException("zły klucz sesji")
        val jego = czytaj(wej, n); val jegoNonce = czytaj(wej, 16)
        val wsp = wspolny(ja, jego)
        val (pk, nk, ps, ns) = if (klient) listOf(moj, nonce, jego, jegoNonce) else listOf(jego, jegoNonce, moj, nonce)
        val mat = hmac(grupa, "Velivo Rdzen v1".toByteArray(Charsets.US_ASCII), wsp, pk, nk, ps, ns)
        val s = Sesja(hmac(mat, "szyfr".toByteArray()), hmac(mat, "podpis".toByteArray()))
        fun potw(odKlienta: Boolean) = hmac(s.mac, (if (odKlienta) "potwierdzam-klient" else "potwierdzam-serwer").toByteArray())
        wyj.write(potw(klient)); wyj.flush()
        if (!MessageDigest.isEqual(czytaj(wej, 32), potw(!klient))) throw IOException("nie od mojego urządzenia (inny klucz)")
        return s
    }
    // ramka: długość (4 B, LE) + zaszyfrowana treść z licznikiem kierunku
    fun wyslij(wyj: OutputStream, s: Sesja, plain: ByteArray) { val e = szyfruj(plain, s.enc, s.mac, s.wyslane++); wyj.write(le4(e.size)); wyj.write(e); wyj.flush() }
    fun odbierz(wej: InputStream, s: Sesja, max: Int = 80 shl 20): ByteArray {
        val l = czytaj(wej, 4); val n = (l[0].toInt() and 0xFF) or ((l[1].toInt() and 0xFF) shl 8) or ((l[2].toInt() and 0xFF) shl 16) or ((l[3].toInt() and 0xFF) shl 24)
        if (n <= 0 || n > max) throw IOException("zła ramka")
        val b = czytaj(wej, n); val p = odszyfruj(b, n, s.enc, s.mac, s.odebrane) ?: throw IOException("nie od mojego urządzenia"); s.odebrane++; return p
    }
    fun wyslijJson(wyj: OutputStream, s: Sesja, o: JSONObject) = wyslij(wyj, s, gzip(o.toString().toByteArray(Charsets.UTF_8)))
    fun odbierzJson(wej: InputStream, s: Sesja, max: Int = 80 shl 20) = JSONObject(String(ungzip(odbierz(wej, s, max)), Charsets.UTF_8))
    fun zapytanie(t: String, d: JSONObject = JSONObject()) = d.put("t", t).put("id", mojeId).put("n", mojaNazwa).put("ts", ts())

    // ---------- moje komputery w sieci (z ogłoszeń „jestem”) ----------
    // adresy: z ogłoszeń komputera („wan”: host:port albo v@host:port - port serwera Velivo) - 🌍 poza domem telefon łączy się nimi
    class Urz(val id: String) { @Volatile var nazwa = "?"; @Volatile var ip: java.net.InetAddress? = null; @Volatile var widziany = 0L; @Volatile var w = 1; @Volatile var adresy: List<String> = emptyList()
        val wDomu get() = System.currentTimeMillis() - widziany < 50_000 && ip != null }
    val urzadzenia = ConcurrentHashMap<String, Urz>()
    // w domu (widać w Wi-Fi) albo znany adres z internetu
    val wSieci: List<Urz> get() { val zdalnie = dom.isNotEmpty() || urzadzenia.values.any { it.adresy.isNotEmpty() }   // jest adres z internetu = każdy mój komputer osiągalny (wprost albo tunelem)
        return urzadzenia.values.filter { (it.wDomu || zdalnie) && it.w >= WERSJA }.sortedWith(compareBy({ !it.wDomu }, { it.nazwa })) }
    fun zapiszUrzadzenia(ctx: Context) {
        val a = JSONArray(); for (u in urzadzenia.values) a.put(JSONObject().put("id", u.id).put("n", u.nazwa).put("w", u.w).put("a", JSONArray(u.adresy)))
        ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).edit().putString("urz", a.toString()).putString("dom", dom).apply()
    }
    fun wczytajUrzadzenia(ctx: Context) = runCatching {
        if (dom.isEmpty()) dom = ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).getString("dom", "") ?: ""
        runCatching { val o = JSONObject(ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).getString("odl", "{}")); for (k in o.keys()) odlaczone[k] = o.optString(k, "?") }
        val a = JSONArray(ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).getString("urz", "[]"))
        for (i in 0 until a.length()) { val o = a.getJSONObject(i); if (odlaczone.containsKey(o.getString("id"))) continue; val u = urzadzenia.getOrPut(o.getString("id")) { Urz(o.getString("id")) }; u.nazwa = o.optString("n", "?"); u.w = o.optInt("w", 1)
            val ad = o.optJSONArray("a"); if (ad != null && u.adresy.isEmpty()) u.adresy = (0 until ad.length()).map { ad.getString(it) } }
    }

    // ✕ odłączone komputery (id → nazwa): znikają z listy, ich ogłoszenia są pomijane; „przywróć” albo ponowne dołączenie przez ten komputer oddaje je na listę
    val odlaczone = ConcurrentHashMap<String, String>()
    private fun zapiszOdlaczone(ctx: Context) { val o = JSONObject(); for ((k, v) in odlaczone) o.put(k, v); ctx.getSharedPreferences("schowek", Context.MODE_PRIVATE).edit().putString("odl", o.toString()).apply() }
    fun odlacz(ctx: Context, u: Urz) { odlaczone[u.id] = u.nazwa; urzadzenia.remove(u.id); zapiszOdlaczone(ctx); zapiszUrzadzenia(ctx) }
    fun przywroc(ctx: Context, id: String) { if (odlaczone.remove(id) != null) zapiszOdlaczone(ctx) }

    // ---------- połączenie z komputerem: w domu wprost, poza domem drogą, na której NAPRAWDĘ odpowiada ten komputer (jego id) ----------
    // Samo otwarte połączenie niczego nie dowodzi: przy VPN i w niektórych sieciach adres „odbiera”, choć nic za nim nie ma - aplikacja czekała na nim minutę i nie próbowała dobrej drogi.
    private fun adres(a0: String): Pair<String, Int>? { val a = a0.removePrefix("v@"); val i = a.lastIndexOf(':'); if (i <= 0) return null; return a.substring(0, i) to (a.substring(i + 1).toIntOrNull() ?: return null) }
    private fun jedno(a0: String, ms: Int = 7000): java.net.Socket {   // v@ - przez serwer Velivo Komunikator („VSK1”)
        val (h, port) = adres(a0) ?: throw IOException(a0)
        val s = java.net.Socket(); s.tcpNoDelay = true; s.soTimeout = 60_000
        try { s.connect(java.net.InetSocketAddress(h, port), ms); if (a0.startsWith("v@")) { s.getOutputStream().write("VSK1".toByteArray()); s.getOutputStream().flush() }; return s }
        catch (e: Exception) { runCatching { s.close() }; throw e }
    }
    // kto odpowiada pod adresami (wszystkie naraz, najwyżej 9 s): id komputera → adres; kończy od razu, gdy odpowie „chce”
    private fun kto(adresy: Collection<String>, chce: String, otwarte: MutableCollection<Int>): Map<String, String> {
        val wyn = java.util.concurrent.LinkedBlockingQueue<Pair<String?, String>>(); val jest = LinkedHashMap<String, String>(); val koniec = System.currentTimeMillis() + 9000
        for (a in adresy) Thread {
            val id = runCatching { jedno(a, 6000).use { s -> otwarte.add(s.port); s.soTimeout = 7000; val wej = s.getInputStream(); val wyj = s.getOutputStream(); val ses = uzgodnij(wej, wyj, true); wyslijJson(wyj, ses, zapytanie("ping")); odbierzJson(wej, ses, 1 shl 16).optString("id") } }.getOrNull()
            wyn.add(id to a)
        }.apply { isDaemon = true }.start()
        for (n in adresy.indices) { val (id, a) = wyn.poll(maxOf(1, koniec - System.currentTimeMillis()), java.util.concurrent.TimeUnit.MILLISECONDS) ?: break; if (!id.isNullOrEmpty()) jest.putIfAbsent(id, a); if (id == chce) break }
        return jest
    }
    private val drogi = ConcurrentHashMap<String, Pair<String, Long>>()   // sprawdzona droga do komputera - na minutę (kolejne pliki bez ponownego pytania)
    fun polacz(u: Urz): java.net.Socket {
        val ip = u.ip
        if (u.wDomu && ip != null) try { return jedno(ip.hostAddress + ":" + PORT, 4000) } catch (e: Exception) { }
        drogi[u.id]?.let { (a, t) -> if (System.currentTimeMillis() - t < 60_000) try { return jedno(a) } catch (e: Exception) { }; drogi.remove(u.id) }
        fun mam(a: String): java.net.Socket { drogi[u.id] = a to System.currentTimeMillis(); return jedno(a) }
        val znane = (u.adresy + urzadzenia.values.filter { it !== u }.flatMap { it.adresy }).distinct()
        // razem z zapamiętanymi: ten sam dom, porty serwerów Velivo Komunikator i zapasowy 443 (jak Komunikator - część sieci komórkowych i routerów przepuszcza tylko jego);
        // telefon nie musi wracać do domu po nowy adres
        val domy = (listOf(dom) + znane.mapNotNull { adres(it)?.first }).filter { it.isNotEmpty() }.distinct().take(3)
        val otwarte = java.util.concurrent.ConcurrentSkipListSet<Int>()
        val jest = kto((znane + domy.flatMap { h -> ((41920..41929) + 443).map { "v@$h:$it" } }).distinct(), u.id, otwarte)
        jest[u.id]?.let { a -> if (a !in u.adresy) { u.adresy = (listOf(a) + u.adresy).take(4); app?.let { zapiszUrzadzenia(it) } }; return mam(a) }
        // 🔀 tunel: każdy inny mój komputer w domu, który odpowiedział z internetu (także odłączony z listy na telefonie), łączy telefon z tym - ramki dalej szyfrowane od końca do końca
        for (a in jest.values) {
            var s: java.net.Socket? = null
            try {
                s = jedno(a); val wej = s.getInputStream(); val wyj = s.getOutputStream()
                val ses = uzgodnij(wej, wyj, true)
                wyslijJson(wyj, ses, zapytanie("tunel", JSONObject().put("cel", u.id)))
                val odp = odbierzJson(wej, ses); if (!odp.optBoolean("ok")) throw IOException(odp.optString("e", "pośrednik odmówił"))
                return s   // dalej nowe klucze wprost z komputerem docelowym (pośrednik ich nie zna)
            } catch (e: Exception) { runCatching { s?.close() } }
        }
        val slad = "\n[" + domy.joinToString() + Tekst.t(" · otwarte porty: ", " · open ports: ") + otwarte.joinToString().ifEmpty { "0" } + Tekst.t(" · moje komputery: ", " · my computers: ") + jest.size + "]"   // powód do odczytania na zdjęciu ekranu
        throw IOException(u.nazwa + if (domy.isEmpty()) Tekst.t(" – telefon nie zna jeszcze adresu domu. Otwórz Schowek raz w domowym Wi-Fi albo stuknij „🔗 Połącz z moim serwerem”.", " – the phone does not know the home address yet. Open Clipboard once on home Wi-Fi or tap “🔗 Connect to my server”.")
            else Tekst.t(" nie odpowiada z internetu. Sprawdź, czy jest włączony i czy działa na nim Velivo Komunikator z włączonym serwerem.", " does not respond over the internet. Check that it is on and Velivo Messenger is running on it with its server enabled.") + slad)
    }
    val stare: List<Urz> get() = urzadzenia.values.filter { System.currentTimeMillis() - it.widziany < 50_000 && it.w < WERSJA }

    fun ogloszenie(): ByteArray = szyfruj(gzip(JSONObject().put("t", "jestem").put("id", mojeId).put("n", mojaNazwa).put("ts", ts())
        .put("f", JSONArray()).put("fid", JSONObject.NULL).put("wan", JSONArray()).put("dom", "").put("w", WERSJA).toString().toByteArray(Charsets.UTF_8)))
}
