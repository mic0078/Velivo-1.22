package pl.velivo.komunikator

// Jeden plik komunikatora dla przeglądarki Velivo i klawiatury Velivo (wspólne źródło w android/komunikator) - poprawka w jednym miejscu.
// Komunikator Velivo i pliki telefon <-> telefon w sieci domowej, bez internetu i bez serwera (port 41919, jak LanSync).
//  * szukanie: UDP "p2p-who" -> "p2p-here" (tylko nazwa urządzenia i identyfikator czatu),
//  * kontakt: jednorazowo przez TCP "p2p-pair" - klucze ECDH P-256, ten sam 6-cyfrowy kod na obu ekranach, zgoda odbiorcy,
//  * wiadomości: UDP "p2p-msg" szyfrowane AES-GCM kluczem kontaktu, potwierdzenie "p2p-ack" (HMAC),
//  * pliki: TCP "p2p-file" - jednorazowe klucze ECDH, kod do porównania, zgoda odbiorcy, kawałki 1 MB (AES-GCM), suma SHA-256.
// Kontakty i rozmowy zapisane w telefonie zaszyfrowane kluczem z Android Keystore.

import android.app.Activity
import android.app.AlertDialog
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.os.IBinder
import android.content.Context
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.text.InputType
import android.util.Base64
import android.view.Gravity
import android.view.View
import android.view.inputmethod.EditorInfo
import android.widget.Button
import android.widget.FrameLayout
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import org.json.JSONArray
import org.json.JSONObject
import java.io.DataInputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.ServerSocket
import java.security.KeyFactory
import java.security.KeyPair
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.spec.ECGenParameterSpec
import java.security.spec.X509EncodedKeySpec
import java.util.Locale
import java.util.UUID
import javax.crypto.Cipher
import javax.crypto.KeyAgreement
import javax.crypto.KeyGenerator
import javax.crypto.Mac
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

class Komunikator private constructor(private val ctx: Context, private val deviceName: () -> String) {
    class Peer(val id: String, val name: String, val addr: InetAddress)
    // name - nazwa wyświetlana (własna albo urządzenia); device - prawdziwa nazwa urządzenia (aktualizowana z sieci); own - nazwa nadana przez użytkownika
    // relay - adres pośrednika tego kontaktu (No-IP:port, np. NUCBOX) - rozmowy poza domem
    class Contact(val id: String, var name: String, var key: ByteArray, var addr: String, var device: String = name, var own: Boolean = false, var relay: String? = null, var dom: Boolean = false) {   // dom: moje urządzenie z domu (sparowane kodem w sieci domowej albo przedstawione jako domowe przez mój serwer)
        val isGroup get() = key.isEmpty()   // 👥 grupa: bez klucza, członkowie w addr („grupa:id,id”)
    }
    // read: moja - odbiorca przeczytał (✓✓); odebrana - wysłaliśmy „przeczytane”
    // file: wpis o pliku (nie wysyłany ponownie jako tekst)
    class Msg(val mine: Boolean, var text: String, val ts: Long, var ok: Boolean, val mid: String, var read: Boolean = false, var file: Boolean = false, var path: String? = null, var re: String = "", var lp: String = "", var heard: Boolean = false)   // re: reakcje „id:emoji,…”

    private val prefs = ctx.getSharedPreferences("komunikator", Context.MODE_PRIVATE)
    private val random = SecureRandom()
    private val main = Handler(Looper.getMainLooper())
    var myId: String = prefs.getString("cid", null) ?: UUID.randomUUID().toString().replace("-", "").also { prefs.edit().putString("cid", it).apply() }
        private set

    // nadawanie UDP: z gniazda przeglądarki (LanSync) albo własnego (klawiatura, listen())
    var udpOut: ((ByteArray, InetAddress) -> Unit)? = null
    // odbiór (okna ustawia UI): prośba o kontakt, plik, nowa wiadomość
    // prośba o kontakt bez otwartego okna (Velivo w tle): czeka na okno (powiadomienie otwiera komunikator)
    @Volatile var pendingPair: Triple<String, String, (Boolean) -> Unit>? = null
    val noUiPair: (String, String, (Boolean) -> Unit) -> Unit = { d, c, a -> pendingPair = Triple(d, c, a) }
    var askPair: (device: String, code: String, accept: (Boolean) -> Unit) -> Unit = noUiPair
    var askFile: (device: String, name: String, size: Long, code: String, accept: (Boolean) -> Unit) -> Unit = { _, _, _, _, a -> a(false) }
    var saveFile: (name: String, tmp: java.io.File, device: String) -> Unit = { _, t, _ -> t.delete() }
    var onMessage: (contact: Contact, msg: Msg) -> Unit = { _, _ -> }
    // 🎬 Filmy i TV od kontaktu (plik Velivo-Filmy-TV.json z Velivo na Windows); viaNet - przyszło przez internet (wtedy z pytaniem)
    var onMedia: ((device: String, json: JSONObject, viaNet: Boolean) -> Unit)? = null
    var onChange: () -> Unit = {}

    // --- zapis (Keystore) ---
    private fun keystore(): SecretKey {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (ks.getKey("velivo-komunikator", null) as? SecretKey)?.let { return it }
        val g = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        g.init(KeyGenParameterSpec.Builder("velivo-komunikator", KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build())
        return g.generateKey()
    }
    private fun seal(s: String): String = runCatching {
        val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.ENCRYPT_MODE, keystore())
        b64(c.iv + c.doFinal(s.toByteArray(Charsets.UTF_8)))
    }.getOrDefault("")
    private fun open(s: String?): String? = runCatching {
        val r = unb64(s ?: return null); if (r.size < 29) return null
        val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.DECRYPT_MODE, keystore(), GCMParameterSpec(128, r, 0, 12))
        String(c.doFinal(r, 12, r.size - 12), Charsets.UTF_8)
    }.getOrNull()

    // zapisane kontakty, których nie dało się odczytać - zostają jako kopia, nie nadpisujemy ich pustą listą
    private val contactsUnreadable = prefs.getString("kontakty", null).let { raw -> raw != null && open(raw) == null }.also { bad ->
        if (bad) prefs.edit().putString("kontakty-kopia-" + System.currentTimeMillis(), prefs.getString("kontakty", null)).apply()
    }
    val contacts: MutableList<Contact> = runCatching {
        val a = JSONArray(open(prefs.getString("kontakty", null)) ?: "[]"); val nd = HashSet<String>()
        (0 until a.length()).mapNotNull { i -> runCatching { a.getJSONObject(i) }.getOrNull() }.mapNotNull { runCatching { Contact(it.getString("id"), it.optString("name"), unb64(it.getString("key")), it.optString("addr"), it.optString("dev", it.optString("name")), it.optBoolean("own"), it.optString("relay").ifEmpty { null }, it.optBoolean("dom")).also { c -> if (!it.has("dom")) nd.add(c.id) } }.getOrNull() }
            .filter { it.key.size == 32 }.toMutableList().also { domMigrate(it, nd) }
    }.getOrDefault(mutableListOf())

    @Synchronized private fun saveContacts() {
        val a = JSONArray()
        contacts.forEach { a.put(JSONObject().put("id", it.id).put("name", it.name).put("key", b64(it.key)).put("addr", it.addr).put("dev", it.device).put("own", it.own).put("relay", it.relay ?: "").put("dom", it.dom)) }
        prefs.edit().putString("kontakty", seal(a.toString())).apply()
        serverBackupSoon()
    }

    // ☁ kopia na moich serwerach (jak WhatsApp): kontakty z kluczami, rozmowy i ustawienia same idą na każdy mój serwer - najwyżej co 30 min po zmianie;
    // nowy / wyczyszczony telefon: ♻ Przywróć z serwera → właściciel serwera potwierdza „Tak” → wraca to samo konto, kontakty i rozmowy (bez kodów i haseł).
    // 🔐 kopia zaszyfrowana kluczem z numeru i PIN-u (PBKDF2, inna sól niż sprawdzian PIN-u na serwerze) - administrator serwera jej nie odczyta;
    // bez numeru i PIN-u kopia nie idzie na serwer (wybór właściciela 2026-12-21). Pliki z rozmów (zdjęcia, filmy) nie wchodzą.
    @Volatile private var backupPlanned = false
    val serverBackupAt get() = prefs.getLong("kopia-serwer", 0L)
    private fun serverBackupSoon() {
        if (backupPlanned || contacts.none { it.relay != null && !it.isGroup }) return
        backupPlanned = true
        main.postDelayed({ backupPlanned = false; Thread { serverBackup() }.start() }, maxOf(60000L, 1800000L - (System.currentTimeMillis() - serverBackupAt)))
    }
    // 🔐 użytkownik, nie telefon (jak numer w WhatsApp): numer telefonu + własny PIN. Serwer dostaje tylko skrót numeru i sprawdzian PIN-u (PBKDF2),
    // a nowy telefon z tym numerem i PIN-em dostaje swoje konto od razu - bez klikania na serwerze
    // numer zawsze z kierunkowym (+44…, +48…); „00” jak „+” - ten sam człowiek w każdym kraju to ten sam numer
    private fun loginOf(nr: String) = nr.trim().let { if (it.startsWith("00")) it.substring(2) else it }.filter { it.isDigit() }.let { d -> MessageDigest.getInstance("SHA-256").digest("velivo-nr\n$d".toByteArray(Charsets.UTF_8)).take(16).joinToString("") { "%02x".format(it) } }
    private fun pinOf(login: String, pin: String) = javax.crypto.SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256")
        .generateSecret(javax.crypto.spec.PBEKeySpec(pin.trim().toCharArray(), "velivo-pin\n$login".toByteArray(Charsets.UTF_8), 100000, 256)).encoded.joinToString("") { "%02x".format(it) }
    val loginNr get() = open(prefs.getString("login-nr", null)) ?: ""
    private fun kopiaKey(login: String, pin: String) = javax.crypto.SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256")
        .generateSecret(javax.crypto.spec.PBEKeySpec(pin.trim().toCharArray(), "velivo-kopia\n$login".toByteArray(Charsets.UTF_8), 200000, 256)).encoded
    private val KOPIA_PIN = "VELIVO-KOPIA-PIN1\n".toByteArray(Charsets.UTF_8)
    val kopiaZPinem get() = prefs.getString("login-k", null) != null   // numer i PIN ustawione w tej wersji - kopia może iść na serwer
    fun setLogin(nr: String, pin: String): Boolean {
        if (nr.count { it.isDigit() } < 8 || pin.trim().length < 4) return false
        val l = loginOf(nr); prefs.edit().putString("login-nr", seal(nr.trim())).putString("login-l", l).putString("login-v", pinOf(l, pin)).putString("login-k", seal(b64(kopiaKey(l, pin)))).apply()
        Thread { serverBackup() }.start(); return true
    }
    // wynik: liczba serwerów, które przyjęły kopię; -1 - brak numeru i PIN-u (kopia nie idzie na serwer)
    fun serverBackup(): Int {
        val kk = open(prefs.getString("login-k", null))?.let { unb64(it) }?.takeIf { it.size == 32 } ?: return -1
        val data = runCatching { KOPIA_PIN + gcm(kk, java.io.ByteArrayOutputStream().also { bo -> java.util.zip.GZIPOutputStream(bo).use { it.write(export().toByteArray(Charsets.UTF_8)) } }.toByteArray()) }.getOrNull() ?: return 0
        val servers = synchronized(this) { contacts.filter { it.relay != null && !it.isGroup } }
        val ok = java.util.concurrent.atomic.AtomicInteger(); val left = java.util.concurrent.CountDownLatch(servers.size)
        servers.forEach { r -> Thread { try { runCatching { relayConnect(r, "backup")?.use { f ->
            f.writeFrame(JSONObject().put("Size", data.size).put("Dev", Build.MODEL ?: "").put("Login", prefs.getString("login-l", "")).put("Pin", prefs.getString("login-v", "")).toString().toByteArray(Charsets.UTF_8))
            f.output.write(data); f.output.flush()
            if (String(f.readFrame(), Charsets.UTF_8) == "ok") ok.incrementAndGet()
        } } } finally { left.countDown() } }.start() }
        left.await(120, java.util.concurrent.TimeUnit.SECONDS)
        if (ok.get() > 0) prefs.edit().putLong("kopia-serwer", System.currentTimeMillis()).apply()
        return ok.get()
    }
    // ♻ nowy telefon: adres serwera z linku „Mój adres” (od kogokolwiek z rodziny albo host:port); serwer pyta właściciela, czyje to konto.
    // wait(tekst) - stan dla okienka; cancel() - przerwanie; wynik "ok" albo opis
    // adresy serwera do łączenia: link „Mój adres”, host:port, sama nazwa domu (porty 41920–41929 i 443) albo puste = szukanie w domowym Wi-Fi;
    // tylko te, które odpowiadają (sprawdzane naraz); błąd - opis dla człowieka
    private fun serverHosts(link: String, wait: (String) -> Unit): Result<List<String>> {
        val code = link.trim().substringAfter("VELIVO-KONTAKT:").trim().split(Regex("\\s+")).firstOrNull() ?: ""
        val j = runCatching { JSONObject(String(Base64.decode(code, Base64.URL_SAFE), Charsets.UTF_8)) }.getOrNull()
        // bez linku: nowy telefon nie zna adresu - w domowym Wi-Fi sam szuka serwerów; sama nazwa domu (np. mojdom.ddns.net) - porty serwerów 41920–41929 i 443
        val raw = link.trim()
        val cand = when {
            j != null -> listOf(j.optString("a")) + (j.optJSONArray("r")?.let { r -> (0 until r.length()).map { r.optString(it) } } ?: emptyList())
            raw.isEmpty() -> { wait(if (pl) "Szukam serwera w tej sieci Wi-Fi…" else "Looking for the server on this Wi-Fi…"); find()
                found.values.flatMap { pe -> foundRelay[pe.id]?.let { listOf(it) } ?: (41920..41929).map { (pe.addr.hostAddress ?: "") + ":" + it } } }
            ':' in raw -> listOf(raw)
            else -> (41920..41929).map { "$raw:$it" } + "$raw:443"
        }.filter { ':' in it }.distinct()
        if (cand.isEmpty()) return Result.failure(Exception(if (raw.isEmpty()) (if (pl) "Nie widzę serwera w tej sieci Wi-Fi – połącz telefon z domowym Wi-Fi albo wpisz adres domu" else "No server on this Wi-Fi – join the home Wi-Fi or enter the home address")
            else (if (pl) "To nie jest link „Mój adres” ani adres domu" else "This is not a “My address” link or a home address")))
        // tylko adresy, które odpowiadają (sprawdzane naraz) - zamknięte porty nie wydłużają czekania
        val hosts = cand.map { hp -> java.util.concurrent.FutureTask<String?> { hp.takeIf { runCatching { java.net.Socket().use { so -> so.connect(InetSocketAddress(hp.substringBeforeLast(':'), hp.substringAfterLast(':').toInt()), 3000) } }.isSuccess } }.also { Thread(it).start() } }
            .mapNotNull { runCatching { it.get(10, java.util.concurrent.TimeUnit.SECONDS) }.getOrNull() }.ifEmpty { cand.take(3) }
        return Result.success(hosts)
    }
    // 📝 nowe konto na serwerze (jak w Signalu): imię, numer i PIN; serwer zakłada konto od razu albo po zgodzie właściciela; wynik "ok" albo opis
    fun register(link: String, name: String, nr: String, pin: String, wait: (String) -> Unit, cancel: () -> Boolean): String {
        if (name.isBlank() || nr.count { it.isDigit() } < 8 || pin.trim().length < 4) return if (pl) "Wpisz imię, numer telefonu i PIN (min. 4 cyfry)" else "Enter a name, phone number and PIN (min. 4 digits)"
        val hosts = serverHosts(link, wait).getOrElse { return it.message ?: "" }
        val kp = ecPair(); val myPub = kp.public.encoded; val lg = loginOf(nr); val pv = pinOf(lg, pin)
        val end = System.currentTimeMillis() + 300000
        while (System.currentTimeMillis() < end && !cancel()) {
            for (hp in hosts) {
                val r = runCatching { java.net.Socket().use { so ->
                    so.connect(InetSocketAddress(hp.substringBeforeLast(':'), hp.substringAfterLast(':').toInt()), 6000); so.soTimeout = 20000
                    val out = so.getOutputStream(); val inp = DataInputStream(so.getInputStream())
                    writeBlock(out, JSONObject().put("Type", "relay-register").put("Id", myId).put("Name", name.trim().take(64)).put("Nr", nr.trim().take(20)).put("Pub", b64(myPub)).put("Login", lg).put("Pin", pv).put("Ts", System.currentTimeMillis()).toString().toByteArray(Charsets.UTF_8)); writeBlock(out, ByteArray(32))
                    JSONObject(String(readBlock(inp, 8192) ?: throw java.io.IOException(), Charsets.UTF_8)) } }.getOrNull() ?: continue
                if (r.optBoolean("wait")) continue
                if (!r.optBoolean("ok")) return when (r.optString("why")) {
                    "off" -> if (pl) "Ten serwer nie przyjmuje nowych kont" else "This server does not accept new accounts"
                    "taken" -> if (pl) "Ten numer ma już konto – użyj ♻ Przywróć z serwera (numer i PIN)" else "This number already has an account – use ♻ Restore from the server (number and PIN)"
                    "later" -> if (pl) "Za dużo nowych kont z tej sieci – spróbuj jutro" else "Too many new accounts from this network – try tomorrow"
                    else -> if (pl) "Właściciel serwera nie dodał konta" else "The server owner did not add the account"
                }
                val rPub = unb64(r.optString("relayPub"))
                val relay = Contact(r.optString("relay"), clean(r.optString("relayName")).ifEmpty { "Velivo" }, agree(kp, rPub, "velivo-prosba", myPub, rPub), "", clean(r.optString("relayName")), false, r.optString("relayAddr").takeIf { ':' in it } ?: hp)
                if (relay.id.length != 32) continue
                synchronized(this) { if (contact(relay.id) == null) contacts.add(relay) }
                prefs.edit().putString("login-nr", seal(nr.trim())).putString("login-l", lg).putString("login-v", pv).putString("login-k", seal(b64(kopiaKey(lg, pin)))).apply()
                saveContacts(); announce(); main.post { onChange() }
                Thread { serverBackup() }.start()
                return "ok"
            }
            wait(if (pl) "Czekam na zgodę właściciela serwera…" else "Waiting for the server owner to approve…")
            Thread.sleep(4000)
        }
        return if (cancel()) (if (pl) "Przerwano" else "Cancelled") else (if (pl) "Nikt nie potwierdził na serwerze (5 min) – spróbuj jeszcze raz" else "Nobody confirmed on the server (5 min) – try again")
    }
    // 🗑 moje dane z serwerów: kopia, konto, skrzynka - serwery je kasują i usuwają mnie z kontaktów (bez blokady); u mnie znika numer i PIN
    fun wipeServerData(): Int {
        val rs = synchronized(this) { contacts.filter { it.relay != null && !it.isGroup } }
        rs.forEach { hidden(it, WIPE) }
        prefs.edit().remove("login-nr").remove("login-l").remove("login-v").remove("login-k").remove("kopia-serwer").apply()
        return rs.size
    }
    // 🔎 znajomy po numerze: pytanie do moich serwerów; znaleziony - oboje dostajecie siebie nawzajem (prośba o kontakt), nie - odpowiedź serwera w rozmowie z nim
    fun findByNumber(nr: String): Int {
        if (nr.count { it.isDigit() } < 8) return 0
        val rs = synchronized(this) { contacts.filter { it.relay != null && !it.isGroup } }
        rs.forEach { hidden(it, FIND + loginOf(nr)) }
        return rs.size
    }
    fun serverRestore(link: String, nr: String, pin: String, wait: (String) -> Unit, cancel: () -> Boolean): String {
        val lg = if (nr.isNotBlank()) loginOf(nr) else ""; val pv = if (lg.isNotEmpty()) pinOf(lg, pin) else ""
        val hosts = serverHosts(link, wait).getOrElse { return it.message ?: "" }
        val req = UUID.randomUUID().toString().replace("-", "")
        val end = System.currentTimeMillis() + 300000; var heard = false; val none = HashSet<String>()
        while (System.currentTimeMillis() < end && !cancel()) {
            for (hp in hosts) {
                val r = runCatching { java.net.Socket().use { so ->
                    so.connect(InetSocketAddress(hp.substringBeforeLast(':'), hp.substringAfterLast(':').toInt()), 6000); so.soTimeout = 60000
                    val out = so.getOutputStream(); val inp = DataInputStream(so.getInputStream())
                    writeBlock(out, JSONObject().put("Type", "relay-restore").put("Req", req).put("Login", lg).put("Pin", pv).put("Dev", Build.MANUFACTURER + " " + Build.MODEL).put("Ts", System.currentTimeMillis()).toString().toByteArray(Charsets.UTF_8)); writeBlock(out, ByteArray(32))
                    readBlock(inp, 64 shl 20) } }.getOrNull() ?: continue
                heard = true
                val txt = if (r.size < 16) String(r, Charsets.UTF_8) else ""
                if (txt == "no") return if (pl) "Właściciel serwera odmówił" else "The server owner declined"
                if (txt == "badpin") return if (pl) "Zły PIN dla tego numeru" else "Wrong PIN for this number"
                if (txt == "later") return if (pl) "Za dużo prób – spróbuj za godzinę" else "Too many tries – try again in an hour"
                if (txt == "none") { none.add(hp); if (none.size == hosts.size) return if (lg.isNotEmpty()) (if (pl) "Serwer nie zna tego numeru – na starym telefonie ustaw numer i PIN (💾 Kopia i przywracanie) albo zostaw numer pusty i poproś właściciela serwera o potwierdzenie" else "The server does not know this number – set the number and PIN on the old phone (💾 Backup and restore) or leave the number empty and ask the server owner to confirm") else if (pl) "Na serwerze nie ma jeszcze kopii tego konta (stary telefon musiał mieć nowy Komunikator i choć raz połączyć się z serwerem)" else "The server has no backup of this account yet (the old phone needed the new Messenger and to connect to the server at least once)"; continue }
                if (txt == "wait") continue
                val enc = r.size > KOPIA_PIN.size && r.copyOfRange(0, KOPIA_PIN.size).contentEquals(KOPIA_PIN)
                if (enc && lg.isEmpty()) return if (pl) "Kopia jest zaszyfrowana – wpisz swój numer i PIN" else "The backup is encrypted – enter your number and PIN"
                val gz = if (enc) runCatching { ungcm(kopiaKey(lg, pin), r.copyOfRange(KOPIA_PIN.size, r.size)) }.getOrNull() ?: return (if (pl) "Ten PIN nie otwiera kopii" else "This PIN does not open the backup") else r   // dawna kopia bez szyfrowania - jak dotąd
                val json = runCatching { String(java.util.zip.GZIPInputStream(gz.inputStream()).readBytes(), Charsets.UTF_8) }.getOrNull() ?: continue
                if (JSONObject(json).optString("cid").length != 32) continue
                wipe(); import(json); if (lg.isNotEmpty()) prefs.edit().putString("login-nr", seal(nr.trim())).putString("login-l", lg).putString("login-v", pv).putString("login-k", seal(b64(kopiaKey(lg, pin)))).apply()
                listen(); announce(); serverBackupSoon()
                return "ok"
            }
            wait(if (heard) (if (pl) "Serwer pyta właściciela. Poproś go, żeby na komputerze kliknął „Tak” przy Twoim telefonie (${Build.MODEL})." else "The server is asking its owner. Ask them to click “Yes” for your phone (${Build.MODEL}) on the computer.")
                else (if (pl) "Łączę z serwerem…" else "Connecting to the server…"))
            Thread.sleep(4000)
        }
        return if (cancel()) (if (pl) "Przerwano" else "Cancelled") else if (heard) (if (pl) "Nikt nie potwierdził na serwerze (5 min) – spróbuj jeszcze raz" else "Nobody confirmed on the server (5 min) – try again")
            else (if (pl) "Nie mogę połączyć z serwerem z linku" else "Cannot connect to the server from the link")
    }

    private val chats = HashMap<String, MutableList<Msg>>()
    @Synchronized fun chat(id: String): MutableList<Msg> = chats.getOrPut(id) {
        runCatching {
            val a = JSONArray(open(prefs.getString("rozmowa-$id", null)) ?: "[]")
            (0 until a.length()).map { a.getJSONObject(it) }.map { Msg(it.optBoolean("me"), it.optString("t"), it.optLong("ts"), it.optBoolean("ok", true), it.optString("mid"), it.optBoolean("rd"), it.optBoolean("f"), it.optString("p").ifEmpty { null }, it.optString("re"), it.optString("lp"), it.optBoolean("hd")) }.toMutableList()
        }.getOrDefault(mutableListOf())
    }
    @Synchronized private fun saveChat(id: String) {
        val l = chat(id); while (l.size > 500) l.removeAt(0)
        ttl(id).takeIf { it > 0 }?.let { h ->   // ⏳ znikające wiadomości: starsze niż ustawiony czas - usunięte (z kopiami plików w Velivo)
            val old = System.currentTimeMillis() - h * 3600000L
            l.removeAll { m -> (m.ts < old).also { gone -> if (gone) m.path?.let { p -> if (p.startsWith(mediaDir.path)) java.io.File(p).delete() } } }
        }
        val a = JSONArray(); l.forEach { a.put(JSONObject().put("me", it.mine).put("t", it.text).put("ts", it.ts).put("ok", it.ok).put("mid", it.mid).put("rd", it.read).put("f", it.file).put("p", it.path ?: "").put("re", it.re).put("lp", it.lp).put("hd", it.heard)) }
        prefs.edit().putString("rozmowa-$id", seal(a.toString())).apply()
        serverBackupSoon()
    }
    // --- przeniesienie klawiatura -> przeglądarka (telefon z obiema aplikacjami: jeden komunikator, bez dublowania) ---
    @Synchronized fun export(): String = JSONObject().put("cid", myId)
        .put("contacts", JSONArray().also { a -> contacts.forEach { a.put(JSONObject().put("id", it.id).put("name", it.name).put("key", b64(it.key)).put("addr", it.addr).put("dev", it.device).put("own", it.own).put("relay", it.relay ?: "").put("dom", it.dom)) } })
        .put("chats", JSONObject().also { o -> contacts.forEach { c -> o.put(c.id, JSONArray().also { a -> chat(c.id).forEach { m -> a.put(JSONObject().put("me", m.mine).put("t", m.text).put("ts", m.ts).put("ok", m.ok).put("mid", m.mid).put("rd", m.read).put("f", m.file).put("p", m.path ?: "").put("re", m.re).put("lp", m.lp)) } }) } })
        .put("unread", JSONObject().also { o -> contacts.forEach { o.put(it.id, unread(it.id)) } }).put("opt", optExport()).toString()

    // ustawienia rozmów i profilu (przypięte, wyciszone, znikające, szkice, motyw, blokada, „Mój adres”, zdjęcie) - przy przenosinach i w kopii
    private val optKeys = listOf("motyw", "tlo", "blokada", "klucze", "autoimg", "pin-", "cisza-", "znikaj-", "szkic-", "moj-adres", "glos-x")
    private fun optExport() = JSONObject().also { o ->
        prefs.all.forEach { (n, v) -> if (v != null && optKeys.any { n.startsWith(it) }) o.put(n, v) }
        photo(myId)?.let { o.put("foto", b64(it.readBytes())) }
    }
    private fun optImport(o: JSONObject?) {
        o ?: return; val e = prefs.edit()
        o.keys().forEach { n -> runCatching { when {
            n.startsWith("cisza-") -> e.putLong(n, o.getLong(n)); n.startsWith("znikaj-") -> e.putInt(n, o.getInt(n)); n == "glos-x" -> e.putFloat(n, o.getDouble(n).toFloat())
            o.get(n) is Boolean -> e.putBoolean(n, o.getBoolean(n)); n != "foto" -> e.putString(n, o.getString(n))
        } } }
        unb64(o.optString("foto")).takeIf { it.isNotEmpty() }?.let { java.io.File(mediaDir, "profil-$myId.jpg").writeBytes(it); e.putLong("profil-v", System.currentTimeMillis()) }
        e.apply()
    }

    // 💾 kopia zapasowa (jak w WhatsApp, ale u Ciebie): kontakty z kluczami, rozmowy, identyfikator i ustawienia - zaszyfrowane hasłem
    // (PBKDF2 + AES-GCM); bez plików z rozmów. Przywrócenie na nowym telefonie - kontakty dalej nas znają (ten sam identyfikator).
    private fun passKey(p: String, salt: ByteArray) = javax.crypto.SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(javax.crypto.spec.PBEKeySpec(p.toCharArray(), salt, 200000, 256)).encoded
    // 🔑 kopia 2: dane zaszyfrowane losowym kluczem, a ten zamknięty osobno hasłem i każdym kluczem sprzętowym (sekret hmac-secret) -
    // otwiera hasło ALBO dowolny z kluczy (zgubiony klucz - zostaje hasło i zapasowy klucz)
    private fun gcm(k: ByteArray, b: ByteArray) = ByteArray(12).also { random.nextBytes(it) }.let { n -> n + Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.ENCRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, n)) }.doFinal(b) }
    private fun ungcm(k: ByteArray, b: ByteArray) = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, b, 0, 12)) }.doFinal(b, 12, b.size - 12)
    private fun keyKek(secret: ByteArray) = java.security.MessageDigest.getInstance("SHA-256").digest("velivo-kopia\n".toByteArray() + secret)
    fun backup(pass: String, hsalt: ByteArray? = null, keys: List<Pair<ByteArray, ByteArray>> = emptyList()): ByteArray {
        val dk = ByteArray(32).also { random.nextBytes(it) }; val salt = ByteArray(16).also { random.nextBytes(it) }
        val h = JSONObject().put("s", b64(salt)).put("p", b64(gcm(passKey(pass, salt), dk)))
        if (hsalt != null && keys.isNotEmpty()) h.put("hs", b64(hsalt)).put("k", JSONArray(keys.map { (c, sec) -> JSONObject().put("c", b64(c)).put("w", b64(gcm(keyKek(sec), dk))) }))
        return ("VELIVO-KOPIA2\n" + h + "\n" + b64(gcm(dk, export().toByteArray(Charsets.UTF_8)))).toByteArray(Charsets.UTF_8)
    }
    // klucze w kopii: (sól, poświadczenia) - null, gdy kopia tylko na hasło
    fun backupKeys(data: ByteArray): Pair<ByteArray, List<ByteArray>>? = runCatching {
        val l = String(data, Charsets.UTF_8).split('\n'); require(l[0] == "VELIVO-KOPIA2")
        val h = JSONObject(l[1]); val k = h.optJSONArray("k") ?: return null
        unb64(h.getString("hs")) to (0 until k.length()).map { unb64(k.getJSONObject(it).getString("c")) }
    }.getOrNull()
    // przywrócenie hasłem (pass) albo kluczem (key = poświadczenie i sekret z klucza)
    fun restore(data: ByteArray, pass: String?, key: Pair<ByteArray, ByteArray>? = null): Boolean = runCatching {
        val txt = String(data, Charsets.UTF_8)
        val json = if (txt.startsWith("VELIVO-KOPIA2\n")) {
            val l = txt.split('\n'); val h = JSONObject(l[1])
            val dk = if (key != null) { val k = h.getJSONArray("k"); val slot = (0 until k.length()).map { k.getJSONObject(it) }.first { unb64(it.getString("c")).contentEquals(key.first) }
                ungcm(keyKek(key.second), unb64(slot.getString("w"))) } else ungcm(passKey(pass!!, unb64(h.getString("s"))), unb64(h.getString("p")))
            String(ungcm(dk, unb64(l[2].trim())), Charsets.UTF_8)
        } else {
            require(txt.startsWith("VELIVO-KOPIA1\n") && pass != null)
            val b = unb64(txt.substringAfter('\n').trim()); require(b.size > 44)
            val ci = Cipher.getInstance("AES/GCM/NoPadding"); ci.init(Cipher.DECRYPT_MODE, SecretKeySpec(passKey(pass, b.copyOfRange(0, 16)), "AES"), GCMParameterSpec(128, b, 16, 12))
            String(ci.doFinal(b, 28, b.size - 28), Charsets.UTF_8)
        }
        require(JSONObject(json).optString("cid").length == 32)   // kopia z telefonu
        wipe(); import(json); listen(); announce(); true
    }.getOrDefault(false)

    // dane z klawiatury: bez własnych kontaktów przejmujemy też jej identyfikator (inne urządzenia dalej nas znają);
    // rozmowy łączone po identyfikatorze wiadomości - nic się nie powtarza
    fun import(json: String) {
        val o = JSONObject(json)
        synchronized(this) {
            val cid = o.optString("cid")
            if (contacts.isEmpty() && cid.length == 32) { myId = cid; prefs.edit().putString("cid", cid).apply() }
            val a = o.optJSONArray("contacts") ?: JSONArray(); val nd = HashSet<String>()
            for (i in 0 until a.length()) {
                val j = a.getJSONObject(i); val key = unb64(j.optString("key")); val id = j.optString("id")
                if (key.size != 32 || id.length != 32) continue
                if (contact(id) == null) contacts.add(Contact(id, j.optString("name"), key, j.optString("addr"), j.optString("dev", j.optString("name")), j.optBoolean("own"), j.optString("relay").ifEmpty { null }, j.optBoolean("dom")).also { if (!j.has("dom")) nd.add(id) })
                val list = chat(id); val have = list.map { it.mid }.toHashSet()
                val ms = o.optJSONObject("chats")?.optJSONArray(id) ?: JSONArray()
                for (k in 0 until ms.length()) ms.getJSONObject(k).let { m ->
                    if (have.add(m.optString("mid"))) list.add(Msg(m.optBoolean("me"), m.optString("t"), m.optLong("ts"), m.optBoolean("ok", true), m.optString("mid"), m.optBoolean("rd"), m.optBoolean("f"), m.optString("p").ifEmpty { null }, m.optString("re"), m.optString("lp"), m.optBoolean("hd")))
                }
                list.sortBy { it.ts }
                val un = o.optJSONObject("unread")?.optInt(id) ?: 0
                if (un > 0) prefs.edit().putInt("nowe-$id", unread(id) + un).apply()
            }
            domMigrate(contacts, nd)   // dane ze starszej wersji (bez „dom”)
        }
        optImport(o.optJSONObject("opt"))
        saveContacts(); synchronized(this) { contacts.toList() }.forEach { saveChat(it.id) }
        main.post { onChange() }
    }

    // starsze dane (bez „dom”): domowe = poznane w mojej sieci domowej (ma adres w Wi-Fi)
    private fun domMigrate(list: List<Contact>, nd: Set<String>) { list.forEach { if (it.id in nd) it.dom = it.addr.isNotEmpty() && !it.addr.startsWith("grupa:") } }

    // po przeniesieniu do przeglądarki: klawiatura nic nie trzyma i nie nasłuchuje
    fun wipe() {
        close()
        synchronized(this) { contacts.clear(); chats.clear() }
        // 🔐 klucze sprzętowe i blokada należą też do Velivo (przeglądarka) - przekazanie rozmów ich nie kasuje
        val keep = listOf("klucze", "test-kluczy", "blokada").filter { prefs.contains(it) }.associateWith { prefs.all[it] }
        prefs.edit().clear().putBoolean("przeniesione", true).apply { keep.forEach { (n, v) -> when (v) { is Boolean -> putBoolean(n, v); is Long -> putLong(n, v); is String -> putString(n, v) } } }.apply()
        myId = UUID.randomUUID().toString().replace("-", "")
        prefs.edit().putString("cid", myId).putBoolean("przeniesione", true).apply()
    }

    fun unread(id: String) = prefs.getInt("nowe-$id", 0)
    fun markRead(id: String) { prefs.edit().putInt("nowe-$id", 0).apply() }
    fun remove(c: Contact) {
        synchronized(this) { contacts.removeAll { it.id == c.id }; chats.remove(c.id) }
        saveContacts(); prefs.edit().remove("rozmowa-${c.id}").remove("nowe-${c.id}").apply(); onChange()
    }
    // własna nazwa kontaktu; pusta albo taka jak urządzenia - znów nazwa urządzenia (aktualizowana z sieci)
    fun rename(c: Contact, name: String) {
        val n = name.trim().take(64)
        if (n.isEmpty() || n == c.device) { c.own = false; c.name = c.device } else { c.own = true; c.name = n }
        saveContacts(); onChange()
    }

    // --- UDP ---
    private fun packet(t: String) = JSONObject().put("t", t).put("id", myId).put("device", deviceName()).put("ts", System.currentTimeMillis()).put("kind", "phone").also { if (t == "p2p-here") it.put("rk", 1) }   // 🔐 umiem wymienić własny klucz rozmowy
    private fun sendUdp(p: JSONObject, to: InetAddress?) {
        up?.let { u -> upSend(u, p); upMore.values.forEach { m -> upSend(m, p) } }   // 🌍 poza domem - przez każdego pośrednika, a sieć domowa i tak dalej (w domu nic nie znika)
        val d = p.toString().toByteArray(Charsets.UTF_8)
        val own = udp
        val out: (ByteArray, InetAddress) -> Unit = if (own != null) { b, to -> own.send(DatagramPacket(b, b.size, to, PORT)); own.send(DatagramPacket(b, b.size, to, OLD_PORT)) } else udpOut ?: return   // nowe i starsze Velivo
        if (to != null) runCatching { out(d, to) } else for (t in broadcastTargets()) runCatching { out(d, t) }
    }

    private val found = java.util.concurrent.ConcurrentHashMap<String, Peer>()
    private val relayOf = java.util.concurrent.ConcurrentHashMap<String, String>()   // kontakt poza domem -> pośrednik, przez którego ostatnio się odezwał
    private val acks = java.util.concurrent.ConcurrentHashMap<String, java.util.concurrent.CountDownLatch>()
    private val seen = java.util.Collections.synchronizedSet(LinkedHashSet<String>())

    // pakiet "p2p-*" z sieci (z LanSync albo z listen()); true - obsłużony
    // viaRelay - pakiet przyszedł przez pośrednika (poza domem), nie z sieci domowej
    fun handleUdp(p: JSONObject, sender: InetAddress?, viaRelay: Boolean = false): Boolean {
        val t = p.optString("t"); if (!t.startsWith("p2p-")) return false
        val from = p.optString("id")
        if (from == myId || from.length != 32 || sender == null) return true
        // przez pośrednika: od niego wprost albo przekazany przez niego do domowego Wi-Fi („fwd”) - kontakt poza domem (🌍)
        val net = viaRelay || p.optBoolean("fwd")
        if (net) viaNet[from] = true else { lanSeen[from] = System.currentTimeMillis(); viaNet.remove(from) }
        // 🌍 przez którego pośrednika w domu jest kontakt (kilka pośredników - pliki idą przez właściwego)
        if (p.optBoolean("fwd")) synchronized(this) { contacts.firstOrNull { it.relay != null && it.addr == sender.hostAddress } }?.let { r -> if (t == "p2p-bye") relayOf.remove(from, r.id) else relayOf[from] = r.id }
        // stara wiadomość (czekała u nadawcy albo na pośredniku) - przyjęta, bez zmiany obecności; inne stare pakiety - pominięte
        if (Math.abs(p.optLong("ts") - System.currentTimeMillis()) > 600000) { if (t == "p2p-msg") message(p, sender); return true }
        if (t == "p2p-bye") { contact(from)?.let { c -> if (lastSeen.remove(c.id) != null) main.post { onChange() } }; return true }   // zamknął Velivo - od razu poza siecią
        if (!net && (t == "p2p-here" || t == "p2p-who") && contact(from) == null) notifyNewDevice(from, clean(p.optString("device")))
        contact(from)?.let { c ->
            val was = online(c.id); lastSeen[c.id] = System.currentTimeMillis(); markSeen(c.id)
            if (t == "p2p-here" && !net && c.addr != sender.hostAddress) { c.addr = sender.hostAddress ?: c.addr; saveContacts() }   // aktualny adres
            if (net && !sender.isLoopbackAddress && c.addr == sender.hostAddress) { c.addr = ""; saveContacts() }   // zapisany adres to pośrednik (NUCBOX), nie kontakt - kasowany
            // prawdziwa nazwa urządzenia (zmieniona na tamtym telefonie / komputerze); własna nazwa kontaktu zostaje
            val real = clean(p.optString("device"))
            if (real.isNotEmpty() && real != c.device) { c.device = real; if (!c.own) c.name = real; saveContacts(); main.post { onChange() } }
            // 🌍 adres pośrednika kontaktu (np. NUCBOX z No-IP) - poza domem rozmowy idą przez niego
            val rl = p.optString("relay")
            if (t == "p2p-here" && rl.isNotEmpty() && rl.length < 200 && ':' in rl && rl != c.relay) { c.relay = rl; saveContacts() }
            if (t == "p2p-here" && p.optInt("rk") == 1) { rk.add(c.id); rekeyStart(c) }   // 🔐 własny klucz rozmowy
            if (!was) main.post { onChange() }
        }
        if (t != "p2p-ack" && t != "p2p-msg" && t != "p2p-typing") contact(from)?.let { c -> Thread { resend(c); sendPhoto(c) }.start() }   // 🖼 zdjęcie profilowe - gdy tylko kontakt się pojawi
        when (t) {
            "p2p-who" -> sendUdp(packet("p2p-here"), sender)
            "p2p-typing" -> if (p.optString("to") == myId && contact(from) != null) { typingAt[from] = System.currentTimeMillis(); main.post { onTyping(from) } }   // ✍ „pisze…”
            "p2p-here" -> if (!net) { found[from] = Peer(from, clean(p.optString("device")), sender); p.optString("relay").substringAfterLast(':', "").toIntOrNull()?.let { foundRelay[from] = (sender.hostAddress ?: "") + ":" + it } }   // ♻ serwer w Wi-Fi - nowy telefon znajdzie go bez linku
            "p2p-msg" -> message(p, sender)
            "p2p-ack" -> {
                val c = contact(from) ?: return true; val mid = p.optString("mid")
                if (!MessageDigest.isEqual(unb64(p.optString("mac")), hmac(c.key, "ack\n$mid".toByteArray()))) return true
                if (!net && !sender.isLoopbackAddress && c.addr != sender.hostAddress) { c.addr = sender.hostAddress ?: c.addr; saveContacts() }
                acks[mid]?.countDown()
                // ✓✓ szare: plik ze skrzynki 📬 dotarł do odbiorcy (potwierdza po odebraniu)
                var any = false
                synchronized(this) { chat(c.id).forEach { if (it.mine && it.mid == mid && it.text.contains("📬")) { it.ok = true; it.text = it.text.replace(" – 📬 czeka na serwerze", " – odebrano").replace(" – 📬 waiting on the server", " – received"); any = true } } }
                if (any) { saveChat(c.id); main.post { onChange() } }
            }
            // ✓✓ serwer oddał nasz plik ze skrzynki odbiorcy (odbiorca na starszej wersji sam nie potwierdza)
            "p2p-boxok" -> {
                val c = contact(from) ?: return true; val mid = p.optString("mid")
                if (p.optString("to") != myId || !MessageDigest.isEqual(unb64(p.optString("mac")), hmac(c.key, "boxok\n$mid".toByteArray()))) return true
                val hit = mutableSetOf<String>()
                synchronized(this) { contacts.toList().forEach { cc -> chat(cc.id).forEach { if (it.mine && it.mid == mid && !it.ok) { it.ok = true; it.text = it.text.replace(" – 📬 czeka na serwerze", " – odebrano").replace(" – 📬 waiting on the server", " – received"); hit.add(cc.id) } } } }
                if (hit.isNotEmpty()) { hit.forEach { saveChat(it) }; main.post { onChange() } }
            }
            // 🎧 odbiorca odsłuchał naszą głosówkę
            "p2p-heard" -> {
                val c = contact(from) ?: return true; val mid = p.optString("mid")
                if (p.optString("to") != myId || !MessageDigest.isEqual(unb64(p.optString("mac")), hmac(c.key, "heard\n$mid".toByteArray()))) return true
                var any = false
                synchronized(this) { chat(c.id).forEach { if (it.mine && !it.heard && it.mid == mid) { it.heard = true; it.read = true; it.ok = true; any = true } } }
                if (any) { saveChat(c.id); main.post { onChange() } }
            }
            // ✓✓ odbiorca przeczytał nasze wiadomości
            "p2p-read" -> {
                val c = contact(from) ?: return true; val mids = p.optString("mids")
                if (p.optString("to") != myId || !MessageDigest.isEqual(unb64(p.optString("mac")), hmac(c.key, "read\n$mids".toByteArray()))) return true
                val set = mids.split(',').toHashSet(); var any = false
                synchronized(this) { chat(c.id).forEach { if (it.mine && !it.read && it.mid in set) { it.read = true; it.ok = true; any = true } } }
                if (any) { saveChat(c.id); main.post { onChange() } }
            }
        }
        return true
    }

    // 🎧 odsłuchana głosówka - „odsłuchane” do nadawcy (tymi samymi drogami co „przeczytane”)
    fun sendHeard(c: Contact, m: Msg) {
        if (m.mine || m.heard || m.mid.length != 32 || c.isGroup) return
        m.heard = true; saveChat(c.id)
        val p = packet("p2p-heard").put("to", c.id).put("mid", m.mid).put("mac", b64(hmac(c.key, "heard\n${m.mid}".toByteArray())))
        Thread {
            val to = runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()?.takeIf { !it.isLoopbackAddress }
            for (i in 0 until 2) { if (to != null) sendUdp(p, to); sendUdp(p, null); Thread.sleep(1500) }
        }.start()
    }

    // rozmowa na ekranie: „przeczytane” do nadawcy (najwyżej 60 naraz)
    fun sendRead(c: Contact) {
        val mids = synchronized(this) { chat(c.id).filter { !it.mine && !it.read }.onEach { it.read = true }.map { it.mid }.filter { it.length == 32 } }
        if (mids.isEmpty()) return
        saveChat(c.id)
        Thread {
            for (part in mids.chunked(60)) {
                val j = part.joinToString(",")
                val p = packet("p2p-read").put("to", c.id).put("mids", j).put("mac", b64(hmac(c.key, "read\n$j".toByteArray())))
                // jak wiadomość: znany adres i cała sieć domowa (pośrednik przekazuje do telefonu poza domem), z powtórką - wcześniej raz na stary adres i „przeczytane” przepadało
                val to = runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()?.takeIf { !it.isLoopbackAddress }
                for (i in 0 until 2) { if (to != null) sendUdp(p, to); sendUdp(p, null); Thread.sleep(1500) }
            }
        }.start()
    }

    // usunięcie wiadomości tylko u siebie
    private val pl get() = Locale.getDefault().language == "pl"
    private fun sizeText(n: Long) = when { n >= 1L shl 30 -> String.format(Locale.ROOT, "%.1f GB", n / 1073741824.0); n >= 1L shl 20 -> String.format(Locale.ROOT, "%.1f MB", n / 1048576.0); else -> "${maxOf(1, n / 1024)} KB" }

    // 🚫 usuń u wszystkich (jak w WhatsApp): u mnie i u odbiorców zostaje „Wiadomość usunięta”
    fun deleteForAll(c: Contact, m: Msg) {
        if (!m.mine) return
        m.text = "🚫 " + (if (pl) "Usunięto tę wiadomość" else "You deleted this message"); m.path?.let { p -> if (p.startsWith(mediaDir.path)) java.io.File(p).delete() }; m.path = null; m.ok = true
        saveChat(c.id); main.post { onChange() }
        val body = JSONObject().put("m", m.mid).apply { if (c.isGroup) put("g", c.id) }.toString()
        val to = if (c.isGroup) members(c).mapNotNull { contact(it)?.takeIf { x -> !x.isGroup } } else listOf(c)
        to.forEach { hidden(it, DEL + body) }
    }
    private fun delIn(from: Contact, body: String) {
        val j = runCatching { JSONObject(body) }.getOrNull() ?: return
        val chatId = j.optString("g").takeIf { it.length == 32 && contact(it)?.isGroup == true } ?: from.id
        val m = synchronized(this) { chat(chatId).firstOrNull { it.mid == j.optString("m") && !it.mine } } ?: return
        m.text = (if (chatId != from.id) from.name + ": " else "") + "🚫 " + (if (pl) "Wiadomość usunięta" else "This message was deleted")
        m.path?.let { p -> if (p.startsWith(mediaDir.path)) java.io.File(p).delete() }; m.path = null
        saveChat(chatId); main.post { onChange() }
    }

    // ✏ poprawka, 😀 reakcja - jak usuwanie: do rozmówcy albo do każdego w grupie (wiadomość wskazana jej id)
    private fun tagOut(c: Contact, tag: String, body: JSONObject) {
        if (c.isGroup) body.put("g", c.id)
        (if (c.isGroup) members(c).mapNotNull { contact(it)?.takeIf { x -> !x.isGroup } } else listOf(c)).forEach { hidden(it, tag + body) }
    }
    private fun chatOf(from: Contact, j: JSONObject) = j.optString("g").takeIf { it.length == 32 && contact(it)?.isGroup == true } ?: from.id
    fun edit(c: Contact, m: Msg, text: String) {
        if (!m.mine || m.file) return
        m.text = text.take(MAX_TEXT) + " ✏"; saveChat(c.id); main.post { onChange() }
        tagOut(c, EDIT, JSONObject().put("m", m.mid).put("t", text.take(MAX_TEXT)))
    }
    private fun editIn(from: Contact, body: String) {
        val j = runCatching { JSONObject(body) }.getOrNull() ?: return; val id = chatOf(from, j)
        val m = synchronized(this) { chat(id).firstOrNull { it.mid == j.optString("m") && !it.mine && !it.file } } ?: return
        m.text = ((if (id != from.id) from.name + ": " else "") + j.optString("t")).take(MAX_TEXT) + " ✏"
        saveChat(id); main.post { onChange() }
    }
    fun react(c: Contact, m: Msg, e: String) {
        val e2 = if (m.re.split(',').contains("$myId:$e")) "" else e   // ta sama reakcja ponownie - zdjęta
        m.re = reSet(m.re, myId, e2); saveChat(c.id); main.post { onChange() }
        tagOut(c, REACT, JSONObject().put("m", m.mid).put("e", e2))
    }
    private fun reactIn(from: Contact, body: String) {
        val j = runCatching { JSONObject(body) }.getOrNull() ?: return; val id = chatOf(from, j)
        val m = synchronized(this) { chat(id).firstOrNull { it.mid == j.optString("m") } } ?: return
        m.re = reSet(m.re, from.id, j.optString("e").take(8)); saveChat(id); main.post { onChange() }
    }
    private fun reSet(re: String, id: String, e: String) = (re.split(',').filter { it.length > 33 && !it.startsWith("$id:") } + listOfNotNull(e.ifEmpty { null }?.let { "$id:$it" })).joinToString(",")
    fun reactions(m: Msg) = m.re.split(',').filter { it.length > 33 }.joinToString("") { it.substring(33) }
    // ↩ odpowiedź: pierwszy wiersz cytowanej wiadomości (bez jej cytatu) - czytelne także w starszym Velivo
    fun quote(m: Msg): String {
        val l = (m.text.lines().firstOrNull { !it.startsWith("› ") } ?: "").removeSuffix(" ✏")
        // plik: bez rozmiaru i stanu wysyłki („· 2.4 MB – 📬 czeka na serwerze”); zdjęcie - samo „📷 Zdjęcie”, jak w WhatsApp
        val f = if (l.contains(" · ")) l.substringBefore(" · ") else l
        val q = if (f != l && isImage(f.substringAfter(' '))) "📷 " + (if (pl) "Zdjęcie" else "Photo") else f
        return "› " + q.take(70) + "\n"
    }

    // 🖼 moje zdjęcie profilowe (małe) - u kontaktów zamiast kropki; nowe dostaje każdy, kto się odezwie
    fun photo(id: String) = java.io.File(mediaDir, "profil-$id.jpg").takeIf { it.exists() }
    fun setPhoto(jpg: ByteArray?) {
        val f = java.io.File(mediaDir, "profil-$myId.jpg"); if (jpg == null) f.delete() else f.writeBytes(jpg)
        prefs.edit().putLong("profil-v", System.currentTimeMillis()).apply()
        contacts.filter { !it.isGroup }.forEach { sendPhoto(it) }
    }
    private fun sendPhoto(c: Contact) {
        val v0 = prefs.getLong("profil-v", 0); val v = v0 + System.currentTimeMillis() / 3600000L   // co godzinę od nowa - zdjęcie skasowane u kontaktu wraca samo, bez czekania do jutra
        if (v0 == 0L || prefs.getLong("profil-${c.id}", 0) == v) return
        prefs.edit().putLong("profil-${c.id}", v).apply()
        hidden(c, PHOTO + JSONObject().put("p", photo(myId)?.readBytes()?.let { b64(it) } ?: ""))
    }
    private fun photoIn(from: Contact, body: String) {
        val p = unb64(runCatching { JSONObject(body).optString("p") }.getOrDefault("")); val f = java.io.File(mediaDir, "profil-${from.id}.jpg")
        if (p.isEmpty()) f.delete() else if (p.size < 60000) f.writeBytes(p)
        main.post { onChange() }
    }

    // 📌 przypięte, 🔕 wyciszone (do kiedy), ✏ szkic - ustawienia rozmowy w tym urządzeniu
    // 📋 wspólny schowek z wybranymi urządzeniami (np. mój komputer): tekst skopiowany tam trafia do schowka telefonu i odwrotnie
    // (kopie z telefonu podaje klawiatura Velivo - tylko ona może czytać schowek w tle); szyfrowanym komunikatorem, w domu i przez internet
    fun clipOn(id: String) = prefs.getBoolean("schowek-$id", false)
    fun setClip(id: String, on: Boolean) = prefs.edit().putBoolean("schowek-$id", on).apply()
    @Volatile private var lastClip = ""
    fun shareClip(text: String) {
        val t = text.take(20000); if (t.isBlank() || t == lastClip) return
        lastClip = t
        synchronized(this) { contacts.filter { !it.isGroup && clipOn(it.id) } }.forEach { deliver(it, Msg(true, CLIP + t, System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", ""))) }   // poza rozmową
    }
    fun pinned(id: String) = prefs.getBoolean("pin-$id", false)
    fun setPinned(id: String, on: Boolean) { prefs.edit().putBoolean("pin-$id", on).apply(); main.post { onChange() } }
    fun muted(id: String) = prefs.getLong("cisza-$id", 0) > System.currentTimeMillis()
    fun mute(id: String, ms: Long) { prefs.edit().putLong("cisza-$id", if (ms <= 0) 0 else if (ms == Long.MAX_VALUE) ms else System.currentTimeMillis() + ms).apply(); main.post { onChange() } }
    var bubblesOff: Boolean get() = prefs.getBoolean("babelki-wyl", false); set(v) { prefs.edit().putBoolean("babelki-wyl", v).apply() }   // 🫧 wyłącznik bąbelków w aplikacji (bez szukania w ustawieniach telefonu)
    fun draft(id: String) = prefs.getString("szkic-$id", "") ?: ""
    fun setDraft(id: String, s: String) { if (s != draft(id)) prefs.edit().putString("szkic-$id", s).apply() }
    fun tidy(id: String) = saveChat(id)
    // ⏳ znikające wiadomości (jak w WhatsApp): czas ustawiony w rozmowie dotyczy obu stron
    fun ttl(id: String) = prefs.getInt("znikaj-$id", 0)
    fun setTtl(c: Contact, h: Int) { applyTtl(c.id, h, null); tagOut(c, TIMER, JSONObject().put("h", h)) }
    private fun applyTtl(id: String, h: Int, who: String?) {
        prefs.edit().putInt("znikaj-$id", h).apply()
        val what = if (h <= 0) (if (pl) "wyłączone" else "off") else if (h % 24 == 0) "${h / 24} " + (if (pl) "d." else "d") else "$h h"
        synchronized(this) { chat(id).add(Msg(who == null, "⏳ " + (who?.let { "$it: " } ?: "") + (if (pl) "znikające wiadomości – " else "disappearing messages – ") + what, System.currentTimeMillis(), true, UUID.randomUUID().toString().replace("-", ""))) }
        saveChat(id); main.post { onChange() }
    }
    private fun timerIn(from: Contact, body: String) {
        val j = runCatching { JSONObject(body) }.getOrNull() ?: return
        applyTtl(chatOf(from, j), j.optInt("h").coerceIn(0, 24 * 365), from.name)
    }
    // 🛡 kod bezpieczeństwa: ten sam na obu urządzeniach (z klucza rozmowy) - zgodny = nikt się nie podszywa
    fun safety(c: Contact): String {
        val h = MessageDigest.getInstance("SHA-256").digest("velivo-kod\n".toByteArray(Charsets.UTF_8) + c.key)
        return (0 until 6).joinToString(" ") { i -> "%05d".format(Locale.ROOT, ((h[i * 4].toLong() and 0xff shl 24) or (h[i * 4 + 1].toLong() and 0xff shl 16) or (h[i * 4 + 2].toLong() and 0xff shl 8) or (h[i * 4 + 3].toLong() and 0xff)) % 100000) }
    }

    // 🧹 wyczyszczenie rozmowy (kontakt zostaje); zwraca kopie plików w Velivo z tej rozmowy (nie używane w innej)
    fun clearChat(c: Contact): List<String> {
        val l = synchronized(this) { chat(c.id).toList().also { chat(c.id).clear() } }
        saveChat(c.id); prefs.edit().remove("nowe-${c.id}").apply(); main.post { onChange() }
        val keep = synchronized(this) { chats.values.flatten().mapNotNull { it.path }.toSet() }
        return l.mapNotNull { it.path }.distinct().filter { it.startsWith(mediaDir.path) && it !in keep && java.io.File(it).exists() }
    }
    fun deleteLocal(c: Contact, m: Msg) {
        synchronized(this) { chat(c.id).remove(m) }; saveChat(c.id)
        m.path?.let { p -> if (p.startsWith(mediaDir.path)) java.io.File(p).delete() }   // kopia pliku w Velivo (nie ta z Pobranych / Galerii)
        main.post { onChange() }
    }

    // „jestem w sieci” - po powrocie do domowego Wi-Fi kontakty od razu dosyłają zaległe wiadomości
    fun announce() = Thread { repeat(3) { sendUdp(packet("p2p-here"), null); Thread.sleep(1500) }; contacts.toList().forEach { resend(it) } }.start()

    // „kto jest w sieci?” - kontakty odpowiadają, status 🟢 od razu prawdziwy
    // 🔋 pytanie każdego adresu (/24, ~500 pakietów) najwyżej co 2 min i tylko, gdy ktoś z kontaktów jest poza siecią - Wi-Fi nie budzi się co 30 s
    @Volatile private var sweptAt = 0L
    fun ping() = Thread {
        sendUdp(packet("p2p-here"), null)
        if (System.currentTimeMillis() - sweptAt > 120000L && runCatching { contacts.toList().any { !it.isGroup && !online(it.id) } }.getOrDefault(true)) { sweptAt = System.currentTimeMillis(); sweep(packet("p2p-who")) }
        repeat(2) { sendUdp(packet("p2p-who"), null); Thread.sleep(700) }
    }.start()
    // 🔎 pytanie do każdego adresu domowej sieci (/24) osobno - działa też tam, gdzie telefon lub router gubi rozgłoszenia (Oppo / ColorOS)
    private fun sweep(p: JSONObject) {
        val own = udp ?: return
        val d = p.toString().toByteArray(Charsets.UTF_8)
        runCatching {
            for (ni in NetworkInterface.getNetworkInterfaces()) {
                if (!ni.isUp || ni.isLoopback) continue
                for (ia in ni.interfaceAddresses) {
                    val a = ia.address as? java.net.Inet4Address ?: continue
                    if (!a.isSiteLocalAddress) continue   // tylko sieć domowa (nie dane komórkowe)
                    val b = a.address
                    for (i in 1..254) if (i != (b[3].toInt() and 0xff)) runCatching {
                        val t = InetAddress.getByAddress(byteArrayOf(b[0], b[1], b[2], i.toByte()))
                        own.send(DatagramPacket(d, d.size, t, PORT)); own.send(DatagramPacket(d, d.size, t, OLD_PORT))
                    }
                }
            }
        }
    }

    @Synchronized fun contact(id: String) = contacts.firstOrNull { it.id == id }

    // urządzenia z Velivo (telefony i komputery) w tej sieci - ok. 2,5 s
    fun find(): List<Peer> {
        found.clear()
        sweep(packet("p2p-who"))
        repeat(3) { sendUdp(packet("p2p-who"), null); Thread.sleep(800) }
        return found.values.sortedBy { it.name.lowercase() }
    }

    private fun msgAd(from: String, to: String, mid: String, ts: Long) = "p2p-msg\n$from\n$to\n$mid\n$ts".toByteArray(Charsets.UTF_8)

    private fun message(p: JSONObject, sender: InetAddress) {
        if (p.optString("to") != myId) return
        val c = contact(p.optString("id")) ?: return
        val mid = p.optString("mid"); if (mid.length != 32) return
        val n = unb64(p.optString("n")); if (n.size != 12) return
        fun open(k: ByteArray) = runCatching {
            val ci = Cipher.getInstance("AES/GCM/NoPadding")
            ci.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, n))
            ci.updateAAD(msgAd(c.id, myId, mid, p.optLong("ts")))
            String(ci.doFinal(unb64(p.optString("c"))), Charsets.UTF_8)
        }.getOrNull()
        // 🔐 druga strona pisze już nowym kluczem rozmowy (przełączam się) albo jeszcze starym (ponawiam potwierdzenie)
        val text = open(c.key)?.also { rekeyConfirm(c.id) } ?: rekeyPending(c.id)?.let { nk -> open(nk)?.also { rekeyUse(c, nk) } } ?: rekeyOld(c.id)?.let { ok -> open(ok)?.also { rekeyRepeat(c) } } ?: return
        sendUdp(packet("p2p-ack").put("to", c.id).put("mid", mid).put("mac", b64(hmac(c.key, "ack\n$mid".toByteArray()))), sender)
        if (!seen.add(mid) || synchronized(this) { chat(c.id).any { it.mid == mid } }) return   // powtórzenie (także po ponownym uruchomieniu) (np. potwierdzenie nie doszło) - tylko ponowne ack
        if (seen.size > 2000) synchronized(seen) { seen.iterator().let { it.next(); it.remove() } }
        if (!p.optBoolean("fwd") && !sender.isLoopbackAddress && c.addr != sender.hostAddress) { c.addr = sender.hostAddress ?: c.addr; saveContacts() }
        if (text.startsWith(CALL)) { val o = runCatching { JSONObject(text.substring(CALL.length)) }.getOrNull() ?: return; onCallSignal(c, o); return }
        typingAt.remove(c.id)
        if (text.startsWith(GROUP)) { groupIn(c, text.substring(GROUP.length), p.optLong("ts"), mid); return }   // 👥 wiadomość w grupie
        if (text.startsWith(CARD)) { cardIn(c, text.substring(CARD.length)); return }   // 👤 kontakt przedstawiony przez znajomego
        if (text.startsWith(REKEY)) { rekeyIn(c, text.substring(REKEY.length)); return }   // 🔐 wymiana własnego klucza rozmowy
        if (text.startsWith(DEL)) { delIn(c, text.substring(DEL.length)); return }   // 🚫 nadawca usunął wiadomość u wszystkich
        if (text.startsWith(EDIT)) { editIn(c, text.substring(EDIT.length)); return }   // ✏ nadawca poprawił wiadomość
        if (text.startsWith(REACT)) { reactIn(c, text.substring(REACT.length)); return }   // 😀 reakcja na wiadomość
        if (text.startsWith(PHOTO)) { photoIn(c, text.substring(PHOTO.length)); return }   // 🖼 zdjęcie profilowe kontaktu
        // 📋 wspólny schowek - tylko z urządzeniem, dla którego jest włączony; tylko świeży (do 2 min): stare schowki ze skrzynki serwera po uruchomieniu
        // wpisywały się do schowka telefonu, a Android 13+ pokazywał wtedy w lewym dolnym rogu podgląd schowka z „Udostępnij”; ten sam tekst - bez ponownego wpisu
        if (text.startsWith(CLIP)) { if (clipOn(c.id) && Math.abs(System.currentTimeMillis() - p.optLong("ts")) < 120_000) { val t = text.substring(CLIP.length)
            if (t != lastClip) { lastClip = t; main.post { runCatching { ctx.getSystemService(android.content.ClipboardManager::class.java)?.setPrimaryClip(android.content.ClipData.newPlainText("Velivo", t)) } } } }; return }
        if (text.startsWith(TIMER)) { timerIn(c, text.substring(TIMER.length)); return }   // ⏳ znikające wiadomości
        if (text.startsWith(ASK)) { askIn(c, text.substring(ASK.length)); return }   // 🔗 prośba z „Mojego adresu” (przez pośrednika)
        if (text.startsWith(ADDR) || text.startsWith(ASKOK)) return   // dla pośrednika (Windows)
        val ln = unb64(p.optString("ln")); val lct = unb64(p.optString("lp"))
        val lp = if (ln.size == 12 && lct.size in 17..4095) runCatching {   // 🔗 podgląd linku od nadawcy
            val lc = Cipher.getInstance("AES/GCM/NoPadding"); lc.init(Cipher.DECRYPT_MODE, SecretKeySpec(c.key, "AES"), GCMParameterSpec(128, ln)); lc.updateAAD(msgAd(c.id, myId, mid, p.optLong("ts")) + "\nlp".toByteArray())
            String(lc.doFinal(lct), Charsets.UTF_8)
        }.getOrDefault("") else ""
        val m = Msg(false, text.take(MAX_TEXT), p.optLong("ts"), true, mid, lp = lp)
        synchronized(this) { chat(c.id).add(m) }
        saveChat(c.id)
        prefs.edit().putInt("nowe-${c.id}", unread(c.id) + 1).apply()
        notifyMessage(c)
        main.post { onMessage(c, m); onChange() }
        Thread { resend(c); sendPhoto(c) }.start()   // odezwał się - może czekają nasze niedoręczone
    }

    // wysłanie (w tle): najpierw na znany adres, potem do całej sieci; 3 próby
    fun send(c: Contact, text: String): Msg {
        val mid = UUID.randomUUID().toString().replace("-", "")
        val m = Msg(true, text.take(MAX_TEXT), System.currentTimeMillis(), false, mid)
        synchronized(this) { chat(c.id).add(m) }
        if (c.isGroup) { groupOut(c, m.text, m.mid); m.ok = true }   // 👥 do każdego z grupy osobno (szyfrowane jego kluczem)
        saveChat(c.id)
        if (c.isGroup) return m
        deliver(c, m)   // 🔗 linki bez podglądu (właściciel: samo łącze, bez zbędnych grafik)
        return m
    }


    // 👥 grupy (jak w Signal: bez serwera grup) - wiadomość idzie do każdego członka osobno, z nazwą i składem grupy;
    // u odbiorcy grupa tworzy się sama; członkowie, których ktoś nie ma w kontaktach, dostają ją od innych
    fun members(g: Contact) = g.addr.removePrefix("grupa:").split(',').filter { it.length == 32 && it != myId }
    fun newGroup(name: String, ids: List<String>): Contact {
        val g = Contact(UUID.randomUUID().toString().replace("-", ""), name, ByteArray(0), "grupa:" + ids.joinToString(","), "👥", own = true)
        synchronized(this) { contacts.add(g) }; saveContacts(); main.post { onChange() }
        return g
    }
    // 👤 przedstawienie: dwie osoby z moich kontaktów (znane z sieci domowej, teraz choćby poza domem) dostają siebie nawzajem
    // jako kontakty - ze wspólnym, nowym kluczem; wizytówki idą zaszyfrowane kluczem każdej z nich
    fun introduce(ids: List<String>) {
        // + moi pośrednicy (np. NUCBOX) - żeby nowi znajomi mogli się łączyć także przez internet
        val cs = (ids.mapNotNull { contact(it) } + synchronized(this) { contacts.filter { it.relay != null } }).filter { !it.isGroup }.distinctBy { it.id }
        for (i in cs.indices) for (j in i + 1 until cs.size) {
            val key = ByteArray(32).also { random.nextBytes(it) }
            fun card(c: Contact) = JSONObject().put("id", c.id).put("name", c.name).put("dev", c.device).put("key", b64(key)).put("relay", c.relay ?: "").toString()
            deliver(cs[i], Msg(true, CARD + card(cs[j]), System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", "")))
            deliver(cs[j], Msg(true, CARD + card(cs[i]), System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", "")))
        }
    }
    // prośba o kontakt od znajomego: czeka na zgodę (także gdy Velivo w tle / telefon poza domem) - okno przy otwarciu komunikatora
    private fun cardIn(from: Contact, body: String) {
        val j = runCatching { JSONObject(body) }.getOrNull() ?: return
        val id = j.optString("id"); val key = unb64(j.optString("key"))
        // znany już serwer bez adresu w internecie (np. CHUWI dodany wcześniej w domu) - mój serwer podaje jego adres; klucz bez zmian
        val trusted = from.dom || (up != null && from.id == upRelay?.id) || upMore.containsKey(from.id)   // mój domowy albo serwer, przez który jestem teraz połączony (mama z zaproszenia)
        contact(id)?.let { c -> val ra = j.optString("relay"); if (from.dom && ra != c.relay && ':' in ra && ra.length < 200) { c.relay = ra; saveContacts() }; return }   // także nowy port serwera
        if (id.length != 32 || id == myId || key.size != 32) return
        // 🔁 drugi pośrednik w domu (np. CHUWI) przedstawiony przez mojego pośrednika (NUCBOX) - od razu, bez pytania: wiadomości idą przez którykolwiek
        val rl = j.optString("relay")
        // moje domowe urządzenie od mojego domowego - od razu, także bez adresu serwera (np. Ryzen, który pośrednikiem został później)
        if (from.dom || (j.optBoolean("dom") && trusted && ':' in rl)) {   // od mojego domowego urządzenia - każdy kontakt bez pytania (telefon po reinstalacji dostaje znajomych od serwera)
            synchronized(this) { if (contact(id) == null) contacts.add(Contact(id, clean(j.optString("name")).ifEmpty { "Velivo" }, key, "", clean(j.optString("dev")).ifEmpty { clean(j.optString("name")) }, false, rl.takeIf { ':' in it }, dom = from.dom && j.optBoolean("dom"))) }
            saveContacts(); main.post { onChange() }; return }
        val list = cardList(); if ((0 until list.length()).any { JSONObject(list.getString(it)).optJSONObject("c")?.optString("id") == id }) return
        list.put(JSONObject().put("f", from.id).put("c", j).toString()); prefs.edit().putString("prosby-kontakt", list.toString()).apply()
        notifyPair(clean(j.optString("name")) + (if (pl) " (poleca: ${from.name})" else " (from: ${from.name})"))
        main.post { onChange(); onCards() }
    }
    var onCards: () -> Unit = {}

    // 🔗 „Mój adres Velivo” (jak numer w WhatsApp): link, który można dać każdemu; prośba idzie przez mojego pośrednika (NUCBOX),
    // ja decyduję Dodaj / Odrzuć. Nowa osoba dostaje tylko komunikator (sieć domowa, filmy, synchronizacja - nie).
    // 🔐 własny klucz rozmowy (jak Windows, src/KomunikatorKlucz.cs): kontakt przedstawiony przez kogoś trzeciego (serwer, „Połącz znajomych”) dostał klucz od przedstawiającego -
    // urządzenia obu osób same wymieniają nowy klucz ECDH P-256, przedstawiający (administrator) go nie zna. Tylko osoba ↔ osoba (nie serwer); starsza wersja drugiej strony - stary klucz.
    // k=1 inicjator (mniejszy identyfikator) - klucz publiczny; k=2 odpowiedź (nowy klucz czeka); k=3 inicjator już nowym kluczem - druga strona przełącza się przy odczycie.
    private val rk = java.util.concurrent.ConcurrentHashMap.newKeySet<String>()
    private val rekeyEph = java.util.concurrent.ConcurrentHashMap<String, Triple<KeyPair, String, Long>>()
    private val rekeyRep = java.util.concurrent.ConcurrentHashMap<String, Long>()
    private fun rkJson(k: String) = runCatching { JSONObject(prefs.getString(k, "{}") ?: "{}") }.getOrDefault(JSONObject())
    private fun rekeyDone(id: String) = rkJson("klucz-wlasny").has(id)
    private fun rekeyPending(id: String) = rkJson("klucz-nowy").optString(id).takeIf { it.isNotEmpty() }?.let { unb64(it) }?.takeIf { it.size == 32 }
    private fun rekeyOld(id: String) = rkJson("klucz-stary").optString(id).takeIf { it.isNotEmpty() }?.let { unb64(it) }?.takeIf { it.size == 32 }
    private fun rekeySend(c: Contact, o: JSONObject) = hidden(c, REKEY + o.toString())
    private fun rekeyStart(c: Contact) {
        if (rekeyDone(c.id)) { if (rekeyOld(c.id) != null) rekeyRepeat(c); return }   // druga strona jeszcze nie napisała nowym kluczem - przypomnienie
        if (c.isGroup || c.id == myId || !c.relay.isNullOrEmpty() || !rk.contains(c.id) || myId > c.id) return
        val e0 = rekeyEph[c.id]; if (e0 != null && System.currentTimeMillis() - e0.third < 600000) return
        val kp = ecPair(); val r = b64(ByteArray(8).also { random.nextBytes(it) })
        rekeyEph[c.id] = Triple(kp, r, System.currentTimeMillis())
        rekeySend(c, JSONObject().put("k", 1).put("pub", b64(kp.public.encoded)).put("r", r))
    }
    private fun rekeyIn(c: Contact, body: String) {
        val o = runCatching { JSONObject(body) }.getOrNull() ?: return
        if (c.isGroup) return
        val k = o.optInt("k"); val r = o.optString("r")
        runCatching {
            if (k == 1 && c.id < myId && c.relay.isNullOrEmpty()) {
                val pa = unb64(o.optString("pub")); val kp = ecPair(); val pb = kp.public.encoded
                val nk = agree(kp, pa, "velivo-klucz", pa, pb)
                prefs.edit().putString("klucz-nowy", rkJson("klucz-nowy").put(c.id, b64(nk)).toString()).apply()
                rekeySend(c, JSONObject().put("k", 2).put("pub", b64(pb)).put("r", r))
            } else if (k == 2) {
                val e = rekeyEph[c.id]; if (e == null || e.second != r) return
                val pb = unb64(o.optString("pub"))
                val nk = agree(e.first, pb, "velivo-klucz", e.first.public.encoded, pb)
                rekeyEph.remove(c.id); rekeyUse(c, nk)
                rekeySend(c, JSONObject().put("k", 3).put("r", r))
            }
        }
    }
    @Synchronized private fun rekeyUse(c: Contact, nk: ByteArray) {
        prefs.edit().putString("klucz-stary", rkJson("klucz-stary").put(c.id, b64(c.key)).toString())   // stary - tylko do odczytu spóźnionych wiadomości
            .putString("klucz-nowy", rkJson("klucz-nowy").apply { remove(c.id) }.toString())
            .putString("klucz-wlasny", rkJson("klucz-wlasny").put(c.id, 1).toString()).apply()
        c.key = nk; saveContacts()
    }
    // druga strona napisała nowym kluczem - stary klucz (znany przedstawiającemu) przestaje być przyjmowany
    private fun rekeyConfirm(id: String) { val st = rkJson("klucz-stary"); if (st.has(id)) { st.remove(id); prefs.edit().putString("klucz-stary", st.toString()).apply() } }
    private fun rekeyRepeat(c: Contact) {
        val at = rekeyRep[c.id] ?: 0L; if (System.currentTimeMillis() - at < 60000) return
        rekeyRep[c.id] = System.currentTimeMillis(); Thread { rekeySend(c, JSONObject().put("k", 3)) }.start()
    }
    private fun hidden(c: Contact, text: String) = deliver(c, Msg(true, text, System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", "")))
    // mój serwer, który DZIAŁA (połączony albo widoczny w Wi-Fi) - wcześniej zawsze pierwszy z listy (NUCBOX), także wyłączony; potem mój domowy
    private fun relayLive(c: Contact) = c.id == upRelay?.id || upMore.containsKey(c.id) || System.currentTimeMillis() - (lanSeen[c.id] ?: 0L) < 100000
    private fun myRelay() = synchronized(this) { contacts.filter { it.relay != null && !it.isGroup }.sortedByDescending { (if (it.dom) 2 else 0) + (if (relayLive(it)) 1 else 0) }.firstOrNull() }
    fun myAddress(reset: Boolean = false): String? {
        val r = myRelay() ?: return null
        var sk = prefs.getString("moj-adres", null)
        if (sk == null || reset) { sk = b64(ByteArray(24).also { random.nextBytes(it) }); prefs.edit().putString("moj-adres", sk).apply() }
        val all = synchronized(this) { contacts.filter { it.relay != null && !it.isGroup && (it.dom || it.id == r.id) } }   // główny z linku i każdy mój domowy - każdy zna sekret
        all.forEach { hidden(it, ADDR + sk) }   // każdy pośrednik (NUCBOX, CHUWI) zna sekret - wpuszcza tylko prośby z tym linkiem, prośba dojdzie, gdy jeden nie działa
        val j = JSONObject().put("a", r.relay).put("o", myId).put("s", sk).put("n", deviceName())
            .put("r", JSONArray(all.mapNotNull { it.relay }.filter { it != r.relay }.distinct().take(4)))   // zapasowe adresy pośredników
        return "VELIVO-KONTAKT:" + Base64.encodeToString(j.toString().toByteArray(Charsets.UTF_8), Base64.NO_WRAP or Base64.URL_SAFE)
    }
    // prośba od kogoś z moim linkiem - czeka na zgodę (okno przy otwarciu komunikatora)
    private fun askIn(relay: Contact, body: String) {
        val j = runCatching { JSONObject(body) }.getOrNull() ?: return
        val id = j.optString("id"); if (id.length != 32 || contact(id) != null) return
        val l = askList(); if ((0 until l.length()).any { JSONObject(l.getString(it)).optString("id") == id }) return
        l.put(j.put("r", relay.id).toString()); prefs.edit().putString("prosby-adres", l.toString()).apply()
        notifyPair(clean(j.optString("name")))
        main.post { onChange(); onCards() }
    }
    private fun askList() = runCatching { JSONArray(prefs.getString("prosby-adres", "[]")) }.getOrDefault(JSONArray())
    fun nextAsk(): String? { val l = askList(); return if (l.length() == 0) null else clean(JSONObject(l.getString(0)).optString("name")).ifEmpty { "Velivo" } }
    fun answerAsk(yes: Boolean) {
        val l = askList(); if (l.length() == 0) return
        val j = JSONObject(l.getString(0)); l.remove(0); prefs.edit().putString("prosby-adres", l.toString()).apply()
        val relay = contact(j.optString("r")) ?: return; val id = j.optString("id")
        if (!yes) { hidden(relay, ASKOK + JSONObject().put("id", id).put("ok", false)); return }
        val pub = unb64(j.optString("pub")); if (pub.isEmpty() || contact(id) != null) return
        val pair = ecPair(); val myPub = pair.public.encoded
        val key = runCatching { agree(pair, pub, "velivo-prosba", pub, myPub) }.getOrNull() ?: return
        val name = clean(j.optString("name")).ifEmpty { "Velivo" }
        synchronized(this) { contacts.add(Contact(id, name, key, "", name, false, relay.relay)) }
        saveContacts()
        hidden(relay, ASKOK + JSONObject().put("id", id).put("ok", true).put("pub", b64(myPub)).put("name", deviceName()))
        main.post { onChange() }
    }
    // ja proszę: link od kogoś - prośba przez jego pośrednika; odpowiedź odbieram co minutę (on może być poza siecią)
    fun requestByLink(link: String): Boolean {
        val code = link.trim().substringAfter("VELIVO-KONTAKT:").trim().split(Regex("\\s+")).firstOrNull() ?: ""   // adres w środku wiadomości - tylko on
        val j = runCatching { JSONObject(String(Base64.decode(code, Base64.URL_SAFE), Charsets.UTF_8)) }.getOrNull() ?: return false
        if (j.optString("o").length != 32 || j.optString("o") == myId || !j.optString("a").contains(':') || j.optString("s").isEmpty()) return false
        val pair = ecPair()
        j.put("priv", b64(pair.private.encoded)).put("pub", b64(pair.public.encoded))
        val l = myAsks(); l.put(j.toString()); prefs.edit().putString("moje-prosby", l.toString()).apply()
        Thread { pollAsks() }.start()
        return true
    }
    private fun myAsks() = runCatching { JSONArray(prefs.getString("moje-prosby", "[]")) }.getOrDefault(JSONArray())
    @Synchronized fun pollAsks() {
        val l = myAsks(); if (l.length() == 0) return
        val keep = JSONArray()
        for (i in 0 until l.length()) {
            val j = JSONObject(l.getString(i)); var done = false
            runCatching {
                var hp = j.optString("a"); val sk = unb64(j.optString("s")); val ts = System.currentTimeMillis()
                // pierwszy działający pośrednik z linku (zapasowe „r”, gdy główny nie działa) - zapamiętany jako główny
                val alt = j.optJSONArray("r")?.let { a -> (0 until a.length()).map { a.optString(it) }.filter { ':' in it } }.orEmpty()
                val so = (listOf(hp) + alt).firstNotNullOfOrNull { cand -> java.net.Socket().let { x -> runCatching { x.connect(InetSocketAddress(cand.substringBeforeLast(':'), cand.substringAfterLast(':').toInt()), 8000); if (cand != hp) { j.put("a", cand); hp = cand }; x }.getOrElse { x.close(); null } } }
                so?.use { so ->
                    so.soTimeout = 15000
                    val out = so.getOutputStream(); val inp = DataInputStream(so.getInputStream())
                    val hello = JSONObject().put("Type", "relay-ask").put("Id", myId).put("To", j.optString("o")).put("Pub", j.optString("pub")).put("Name", deviceName()).put("Ts", ts)
                    writeBlock(out, hello.toString().toByteArray(Charsets.UTF_8))
                    writeBlock(out, hmac(sk, "velivo-ask\n$myId\n${j.optString("o")}\n${j.optString("pub")}\n$ts".toByteArray(Charsets.UTF_8)))
                    val rb = readBlock(inp, 8192) ?: return@use; val mac = readBlock(inp, 64) ?: return@use
                    if (!MessageDigest.isEqual(mac, hmac(sk, String(rb, Charsets.UTF_8).toByteArray(Charsets.UTF_8)))) return@use
                    val r = JSONObject(String(rb, Charsets.UTF_8))
                    if (r.optBoolean("wait")) return@use
                    done = true
                    if (!r.optBoolean("ok")) { main.post { onAskResult?.invoke(clean(j.optString("n")), false) }; return@use }
                    val kp = KeyPair(KeyFactory.getInstance("EC").generatePublic(X509EncodedKeySpec(unb64(j.optString("pub")))), KeyFactory.getInstance("EC").generatePrivate(java.security.spec.PKCS8EncodedKeySpec(unb64(j.optString("priv")))))
                    val myPub = unb64(j.optString("pub"))
                    val oPub = unb64(r.optString("ownerPub")); val rPub = unb64(r.optString("relayPub"))
                    val owner = Contact(r.optString("owner"), clean(r.optString("ownerName")).ifEmpty { clean(j.optString("n")) }, agree(kp, oPub, "velivo-prosba", myPub, oPub), "", clean(r.optString("ownerName")), false, hp)
                    val relay = Contact(r.optString("relay"), clean(r.optString("relayName")).ifEmpty { "Velivo" }, agree(kp, rPub, "velivo-prosba", myPub, rPub), "", clean(r.optString("relayName")), false, r.optString("relayAddr").takeIf { ':' in it } ?: hp)
                    synchronized(this) { listOf(owner, relay).forEach { c -> if (c.id.length == 32 && contact(c.id) == null) contacts.add(c) } }
                    saveContacts(); announce()
                    main.post { onChange(); onAskResult?.invoke(owner.name, true) }
                }
            }
            if (!done) keep.put(j.toString())
        }
        prefs.edit().putString("moje-prosby", keep.toString()).apply()
    }
    var onAskResult: ((String, Boolean) -> Unit)? = null
    private fun cardList() = runCatching { JSONArray(prefs.getString("prosby-kontakt", "[]")) }.getOrDefault(JSONArray())
    // pierwsza czekająca prośba: (kto poleca, kogo) albo null
    fun nextCard(): Pair<String, String>? {
        val l = cardList(); if (l.length() == 0) return null
        val o = JSONObject(l.getString(0))
        return (contact(o.optString("f"))?.name ?: "?") to clean(o.optJSONObject("c")?.optString("name") ?: "")
    }
    fun answerCard(yes: Boolean) {
        val l = cardList(); if (l.length() == 0) return
        val o = JSONObject(l.getString(0)); l.remove(0); prefs.edit().putString("prosby-kontakt", l.toString()).apply()
        if (!yes) return
        val j = o.optJSONObject("c") ?: return; val from = contact(o.optString("f"))
        val id = j.optString("id"); val key = unb64(j.optString("key"))
        if (id.length != 32 || key.size != 32 || contact(id) != null) return
        val name = clean(j.optString("name")).ifEmpty { "Velivo" }
        synchronized(this) { contacts.add(Contact(id, name, key, "", clean(j.optString("dev")).ifEmpty { name }, false, j.optString("relay").ifEmpty { null })) }
        saveContacts()
        if (from != null) { synchronized(this) { chat(from.id).add(Msg(false, "👤 " + (if (pl) "Nowy kontakt: $name" else "New contact: $name"), System.currentTimeMillis(), true, UUID.randomUUID().toString().replace("-", ""))) }; saveChat(from.id) }
        announce(); main.post { onChange() }
    }

    // 👥 plik / zdjęcie / głosówka / wideo w grupie: jeden wpis w rozmowie grupy, do każdego członka osobno (nieobecni - 📬 skrzynka)
    fun sendGroupFile(g: Contact, name: String, size: Long, open: () -> java.io.InputStream): String {
        val m = Msg(true, fileLabel(name, size, isImage(name)), System.currentTimeMillis(), true, UUID.randomUUID().toString().replace("-", ""), file = true)
        synchronized(this) { chat(g.id).add(m) }; saveChat(g.id); main.post { onChange() }
        val res = members(g).mapNotNull { contact(it)?.takeIf { c -> !c.isGroup } }.map { c ->
            val t = runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()?.takeIf { online(c.id) } ?: InetAddress.getLoopbackAddress()
            sendFile(t, name, size, open, {}, c, group = g)
        }
        return if (res.all { it == "ok" }) "ok" else if (res.all { it == "ok" || it == "skrzynka" || it == "czeka" }) "skrzynka" else res.firstOrNull { it != "ok" } ?: "ok"
    }

    private fun groupOut(g: Contact, text: String, gm: String) {
        val head = JSONObject().put("g", g.id).put("n", g.name).put("m", JSONArray(members(g) + myId)).put("gm", gm).toString()   // gm - ten sam id u wszystkich (usuwanie u wszystkich)
        for (id in members(g)) contact(id)?.takeIf { !it.isGroup }?.let { deliver(it, Msg(true, GROUP + head + "\n" + text, System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", ""))) }
    }
    // grupa z nagłówka (g - id, n - nazwa, m - członkowie): tworzy się sama, skład się uzupełnia
    private fun groupOf(from: Contact, head: JSONObject): Contact? {
        val gid = head.optString("g").takeIf { it.length == 32 } ?: return null
        val ids = (0 until (head.optJSONArray("m")?.length() ?: 0)).map { head.getJSONArray("m").optString(it) }.filter { it.length == 32 && it != myId }.toSet() + from.id
        val g = synchronized(this) {
            contact(gid)?.also { it.addr = "grupa:" + (members(it) + ids).distinct().joinToString(",") }
                ?: Contact(gid, clean(head.optString("n")).ifEmpty { "👥" }, ByteArray(0), "grupa:" + ids.joinToString(","), "👥", own = true).also { contacts.add(it) }
        }
        saveContacts()
        return g.takeIf { it.isGroup }
    }
    private fun groupIn(from: Contact, body: String, ts: Long, mid: String) {
        val head = runCatching { JSONObject(body.substringBefore('\n')) }.getOrNull() ?: return
        val g = groupOf(from, head) ?: return
        val gm = head.optString("gm").takeIf { it.length == 32 } ?: mid
        if (synchronized(this) { chat(g.id).any { it.mid == gm } }) return
        val m = Msg(false, (from.name + ": " + body.substringAfter('\n')).take(MAX_TEXT), ts, true, gm)
        synchronized(this) { chat(g.id).add(m) }
        saveChat(g.id)
        prefs.edit().putInt("nowe-${g.id}", unread(g.id) + 1).apply()
        notifyMessage(g)
        main.post { onMessage(g, m); onChange() }
    }

    // 📹 rozmowa wideo: sygnały (dzwonię, odbieram, opis połączenia) jako zaszyfrowane wiadomości - poza czatem
    var onCall: ((Contact, JSONObject) -> Unit)? = null
    var ringing: Pair<String, Long>? = null   // kto dzwoni (z czasu, gdy Velivo było w tle)
    var ringAudio = false   // 📞 rozmowa głosowa (bez kamery)
    // poza domem: przekaźnik TURN na domowym komputerze (pośredniku) - prywatnie, bez serwerów firm trzecich
    fun turnIce(): String {
        val r = upRelay; val hp = r?.relay
        if (up == null || r == null || hp == null) return "[]"
        return JSONArray().put(JSONObject().put("urls", "turn:$hp?transport=tcp").put("username", myId).put("credential", b64(hmac(r.key, "velivo-turn".toByteArray(Charsets.UTF_8))))).toString()
    }
    fun sendCall(c: Contact, o: JSONObject) = deliver(c, Msg(true, CALL + o, System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", "")))
    private fun onCallSignal(c: Contact, o: JSONObject) {
        val nm = ctx.getSystemService(NotificationManager::class.java)
        when (o.optString("k")) {
            "ring" -> { ringing = c.id to System.currentTimeMillis(); ringAudio = o.optBoolean("a"); if (nm != null) notifyCall(nm, c); alertFlash(c, true) }
            "end" -> { if (ringing?.first == c.id) ringing = null; nm?.cancel("rozmowa".hashCode()) }
        }
        main.post { onCall?.invoke(c, o) }
    }
    private fun notifyCall(nm: NotificationManager, c: Contact) {
        channels(nm)
        val pl = Locale.getDefault().language == "pl"
        val pi = PendingIntent.getActivity(ctx, "rozmowa".hashCode(), openIntent(c.id), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        runCatching {
            // jak w WhatsApp: dzwonek w kółko i od razu okno „Odbierz / Odrzuć” na cały ekran (także na zablokowanym telefonie)
            nm.createNotificationChannel(NotificationChannel("rozmowy", if (pl) "Rozmowy wideo" else "Video calls", NotificationManager.IMPORTANCE_HIGH).apply {
                setSound(android.media.RingtoneManager.getDefaultUri(android.media.RingtoneManager.TYPE_RINGTONE),
                    android.media.AudioAttributes.Builder().setUsage(android.media.AudioAttributes.USAGE_NOTIFICATION_RINGTONE).build())
            })
            // jasno dla każdego: kto dzwoni i duże przyciski Odbierz (zielony) / Odrzuć (czerwony)
            val rej = PendingIntent.getBroadcast(ctx, "odrzuc".hashCode(), Intent(ctx, KomunikatorAkcja::class.java).setAction(KomunikatorAkcja.REJECT).putExtra("id", c.id).setPackage(ctx.packageName),
                PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
            val b = Notification.Builder(ctx, "rozmowy").setSmallIcon(statIcon).brand()
                .setContentTitle("📹 " + c.name + (if (pl) " dzwoni do Ciebie" else " is calling you"))
                .setContentText(if (pl) "Stuknij zielony przycisk „Odbierz”" else "Tap the green “Answer” button")
            if (Build.VERSION.SDK_INT >= 31) b.setStyle(Notification.CallStyle.forIncomingCall(android.app.Person.Builder().setName(c.name).setImportant(true).build(), rej, pi))
            else b.addAction(Notification.Action.Builder(null, if (pl) "✕ Odrzuć" else "✕ Decline", rej).build()).addAction(Notification.Action.Builder(null, if (pl) "📞 Odbierz" else "📞 Answer", pi).build())
            val n = b
                .setCategory(Notification.CATEGORY_CALL).setVisibility(Notification.VISIBILITY_PUBLIC).setContentIntent(pi).setFullScreenIntent(pi, true).setAutoCancel(true).setTimeoutAfter(45000).build()
            n.flags = n.flags or Notification.FLAG_INSISTENT
            nm.notify("rozmowa".hashCode(), n)
        }
    }

    private val inFlight = java.util.Collections.synchronizedSet(HashSet<String>())
    private fun deliver(c: Contact, m: Msg) {
        if (c.isGroup || !inFlight.add(m.mid)) return   // grupa nie ma klucza - jej wiadomości idą przez groupOut
        val mid = m.mid
        Thread {
            val n = ByteArray(12).also { random.nextBytes(it) }
            val p = packet("p2p-msg"); p.put("ts", m.ts).put("to", c.id).put("mid", mid).put("n", b64(n))
            val ci = Cipher.getInstance("AES/GCM/NoPadding")
            ci.init(Cipher.ENCRYPT_MODE, SecretKeySpec(c.key, "AES"), GCMParameterSpec(128, n))
            ci.updateAAD(msgAd(myId, c.id, mid, m.ts))
            p.put("c", b64(ci.doFinal(m.text.toByteArray(Charsets.UTF_8))))
            if (m.lp.isNotEmpty()) {   // 🔗 podgląd linku - zaszyfrowany jak wiadomość (osobne pole: starsze Velivo go pomija)
                val ln = ByteArray(12).also { random.nextBytes(it) }
                val lc = Cipher.getInstance("AES/GCM/NoPadding"); lc.init(Cipher.ENCRYPT_MODE, SecretKeySpec(c.key, "AES"), GCMParameterSpec(128, ln)); lc.updateAAD(msgAd(myId, c.id, mid, m.ts) + "\nlp".toByteArray())
                p.put("ln", b64(ln)).put("lp", b64(lc.doFinal(m.lp.toByteArray(Charsets.UTF_8))))
            }
            val latch = java.util.concurrent.CountDownLatch(1); acks[mid] = latch
            val known = runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()?.takeIf { !it.isLoopbackAddress }
            for (i in 0 until 4) {
                sendUdp(p, if (i % 2 == 0 && known != null) known else null)
                if (latch.await(1500, java.util.concurrent.TimeUnit.MILLISECONDS)) { m.ok = true; break }
            }
            acks.remove(mid); inFlight.remove(mid); saveChat(c.id)
            main.post { onChange() }
        }.start()
    }

    // --- TCP (kontakt i pliki) ---
    // połączenie: TCP w sieci domowej albo szyfrowany tunel przez pośrednika
    class Conn(val inp: DataInputStream, val out: java.io.OutputStream, val addr: InetAddress?, private val sock: java.net.Socket) : java.io.Closeable {
        fun timeout(ms: Int) { runCatching { sock.soTimeout = ms } }
        override fun close() { runCatching { out.flush() }; runCatching { sock.close() } }
    }

    fun handleTcp(h: JSONObject, inp: DataInputStream, sock: java.net.Socket): Boolean = handleTcp(h, Conn(inp, sock.getOutputStream(), sock.inetAddress, sock))
    fun handleTcp(h: JSONObject, c: Conn): Boolean = when (h.optString("Type")) {
        "p2p-pair" -> { runCatching { receivePair(h, c) }; true }
        "p2p-file", "p2p-box" -> { if (h.optString("To").let { it.isEmpty() || it == myId }) runCatching { receiveFile(h, c) }; true }   // plik dla kogoś innego - bez pytania o kod
        else -> false
    }

    private fun ecPair() = KeyPairGenerator.getInstance("EC").apply { initialize(ECGenParameterSpec("secp256r1")) }.generateKeyPair()
    private fun agree(priv: KeyPair, other: ByteArray, label: String, pubA: ByteArray, pubB: ByteArray): ByteArray {
        val ka = KeyAgreement.getInstance("ECDH"); ka.init(priv.private)
        ka.doPhase(KeyFactory.getInstance("EC").generatePublic(X509EncodedKeySpec(other)), true)
        return MessageDigest.getInstance("SHA-256").digest(ka.generateSecret() + label.toByteArray() + pubA + pubB)
    }
    private fun ask(block: ((Boolean) -> Unit) -> Unit): Boolean {
        val latch = java.util.concurrent.CountDownLatch(1); var ok = false
        main.post { block { yes -> ok = yes; latch.countDown() } }
        return latch.await(3, java.util.concurrent.TimeUnit.MINUTES) && ok
    }
    private fun writeBlock(out: java.io.OutputStream, b: ByteArray) { out.write(int4(b.size)); out.write(b); out.flush() }
    private fun readBlock(inp: DataInputStream, max: Int): ByteArray? { val l = readInt4(inp); if (l <= 0 || l > max) return null; return ByteArray(l).also { inp.readFully(it) } }

    // auto - nowe urządzenie z zaproszeniem dołącza do pośrednika (tylko Windows jest pośrednikiem; tu zawsze z pytaniem)
    private fun receivePair(h: JSONObject, cn: Conn, auto: Boolean = false) {
        val inp = cn.inp
        val other = h.optString("Id"); if (other.length != 32 || other == myId) return
        val pubA = unb64(h.optString("Pub")); if (pubA.isEmpty() || pubA.size > 200) return
        val dev = clean(h.optString("Device"))
        val mine = ecPair(); val pubB = mine.public.encoded
        val out = cn.out
        writeBlock(out, pubB)
        val key = agree(mine, pubA, "velivo-czat", pubA, pubB)
        val invited = h.optBoolean("Invited")
        val label = if (invited) dev + (if (Locale.getDefault().language == "pl") " (zaproszenie przez internet)" else " (internet invitation)") else dev
        if (!auto) notifyPair(label)   // prośba od razu widoczna i słyszalna, także gdy Velivo w tle
        val ok = auto || ask { a -> askPair(label, code(key), { yes -> clearNotification("para"); a(yes) }) }
        out.write(if (ok) 1 else 0); out.flush()
        if (!ok) return
        writeBlock(out, JSONObject().put("Id", myId).put("Device", deviceName()).toString().toByteArray(Charsets.UTF_8))
        addContact(Contact(other, dev, key, cn.addr?.hostAddress ?: "", dom = !invited && !auto && cn.addr?.isLoopbackAddress == false))
    }

    private fun addContact(c: Contact) {
        synchronized(this) {
            contact(c.id)?.takeIf { it.own }?.let { old -> c.own = true; c.name = old.name }   // ponowne dodanie - własna nazwa zostaje
            contacts.removeAll { it.id == c.id }; contacts.add(c)
        }
        saveContacts(); main.post { onChange() }
        if (c.dom && !c.isGroup) familyIntro(c)
    }
    // 👪 moje urządzenia znają się nawzajem: nowe (np. laptop po ponownej instalacji) sparowane z tym telefonem poznają wszystkie moje urządzenia -
    // karta idzie jak wiadomość (w domu i przez serwer poza domem), bez parowania każdego z osobna; stały klucz pary (powtórka nie rozjeżdża kluczy)
    private fun familyIntro(n: Contact) = Thread {
        val sec = prefs.getString("intro-sek", null)?.let { unb64(it) }?.takeIf { it.size == 32 } ?: ByteArray(32).also { random.nextBytes(it); prefs.edit().putString("intro-sek", b64(it)).apply() }
        for (x in synchronized(this) { contacts.filter { it.dom && !it.isGroup && it.id != n.id } }) {
            val key = hmac(sec, listOf(n.id, x.id).sorted().joinToString("|").toByteArray(Charsets.UTF_8))
            fun card(c: Contact) = JSONObject().put("id", c.id).put("name", c.name).put("dev", c.device).put("key", b64(key)).put("relay", c.relay ?: "").put("dom", true).toString()
            deliver(x, Msg(true, CARD + card(n), System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", "")))
            deliver(n, Msg(true, CARD + card(x), System.currentTimeMillis(), false, UUID.randomUUID().toString().replace("-", "")))
        }
    }.start()

    // dodanie kontaktu: showCode - kod do porównania z drugim ekranem; wynik "ok", "odrzucono" albo opis błędu
    fun pair(peer: Peer, showCode: (String) -> Unit): String = runCatching {
        val s = lanSocket(peer.addr)
        pairOn(Conn(DataInputStream(s.getInputStream()), s.getOutputStream(), peer.addr, s), peer.id, peer.name, null, false, showCode)
    }.getOrElse { it.message ?: it.javaClass.simpleName }

    // dodanie kontaktu na gotowym połączeniu (sieć domowa albo tunel przez pośrednika z zaproszeniem)
    private fun pairOn(cn: Conn, id: String, name: String, relay: String?, invited: Boolean, showCode: (String) -> Unit): String = cn.use { s ->
        s.timeout(15000)
        val mine = ecPair(); val pubA = mine.public.encoded
        val hj = JSONObject().put("Type", "p2p-pair").put("Id", myId).put("Device", deviceName()).put("Pub", b64(pubA)); if (invited) hj.put("Invited", true)
        writeBlock(s.out, hj.toString().toByteArray(Charsets.UTF_8))
        val pubB = readBlock(s.inp, 200) ?: return@use "błąd"
        val key = agree(mine, pubB, "velivo-czat", pubA, pubB)
        showCode(code(key))
        s.timeout(180000)
        if (s.inp.read() != 1) return@use "odrzucono"
        val info = JSONObject(String(readBlock(s.inp, 4096) ?: return@use "błąd", Charsets.UTF_8))
        if (info.optString("Id") != id) return@use "błąd"
        addContact(Contact(id, clean(info.optString("Device")).ifEmpty { name }, key, s.addr?.hostAddress ?: "", relay = relay, dom = !invited))
        "ok"
    }

    // --- ✉ zaproszenia przez internet (ten sam kod VELIVO1 co Velivo na Windows) ---
    // tworzy je starsze Velivo; tutaj tylko dołączenie z kodem (nowe zaproszenia - „Mój adres”)

    // dołączenie z kodem: do pośrednika (bez pytania - zaproszenie), potem prośba o kontakt do zapraszającego; wynik "ok" albo opis
    fun join(code: String, showCode: (String) -> Unit): String {
        val pl = Locale.getDefault().language == "pl"
        val bad = if (pl) "To nie jest kod zaproszenia Velivo" else "This is not a Velivo invitation code"
        val j = runCatching {
            val at = code.indexOf("VELIVO1:", ignoreCase = true); if (at < 0) return bad
            val b = code.substring(at + 8).trim().split(' ', '\n', '\r')[0]
            JSONObject(String(Base64.decode(b, Base64.URL_SAFE or Base64.NO_PADDING or Base64.NO_WRAP), Charsets.UTF_8))
        }.getOrElse { return bad }
        val host = j.optString("h"); val relayId = j.optString("r"); val inviter = j.optString("i"); val name = clean(j.optString("n"))
        val token = unb64(j.optString("t"))
        if (host.isEmpty() || relayId.length != 32 || inviter.length != 32 || token.size != 16) return bad
        if (inviter == myId) return if (pl) "To Twoje własne zaproszenie" else "This is your own invitation"
        val k = MessageDigest.getInstance("SHA-256").digest(token)
        val invId = k.copyOf(8).joinToString("") { "%02X".format(it) }
        // 1) pośrednik - nowy kontakt bez pytania (zaproszenie); z nim rozmowy poza domem
        val f = relayConnect(Contact(relayId, "Velivo", k, "", relay = host), "invite", tunnel = invId)
            ?: return if (pl) "Nie można połączyć z pośrednikiem – zaproszenie wygasło albo dom jest niedostępny" else "Cannot connect to the relay – the invitation expired or the home is unreachable"
        val r1 = pairOn(Conn(DataInputStream(f.input), f.output, null, f.sock), relayId, "Velivo", host, true) { }
        if (r1 != "ok") return r1
        if (inviter == relayId) return "ok"
        // 2) zapraszający - prośba z kodem do porównania, zgoda po jego stronie
        val relay = contact(relayId) ?: return "błąd"
        val f2 = relayConnect(relay, "tunnel", to = inviter) ?: return if (pl) "Nie można połączyć z pośrednikiem" else "Cannot connect to the relay"
        val r2 = pairOn(Conn(DataInputStream(f2.input), f2.output, null, f2.sock), inviter, name, null, true, showCode)
        return if (r2 == "ok" || r2 == "odrzucono") r2 else (if (pl) "Zapraszający jest teraz niedostępny – spróbuj, gdy będzie w sieci ($r2)" else "The inviter is unavailable now – try when they are online ($r2)")
    }

    var tmpDir: java.io.File = ctx.cacheDir

    private fun fileAd(h: JSONObject) = listOf(h.optString("Type"), h.optString("Id"), h.optString("Device"), h.optString("Hash"),
        h.optLong("Size").toString(), h.optString("Name"), h.optString("Pub"), h.optString("Nonce")).joinToString("\n").toByteArray(Charsets.UTF_8)
    private fun chunkNonce(base: ByteArray, i: Int) = base.copyOf().also { n -> for (b in 0..3) n[8 + b] = (n[8 + b].toInt() xor (i shr (24 - 8 * b))).toByte() }
    private fun chunkAad(ad: ByteArray, i: Int, last: Boolean) = ad + ("\n$i\n" + (if (last) "1" else "0")).toByteArray(Charsets.UTF_8)
    private fun chunks(size: Long) = maxOf(1L, (size + CHUNK - 1) / CHUNK).toInt()

    private fun receiveFile(h: JSONObject, cn: Conn) {
        val inp = cn.inp
        val size = h.optLong("Size")
        if (size < 0 || size > (1L shl 40) || h.optString("Id").length != 32 || h.optString("Id") == myId) return
        val box = h.optString("Type") == "p2p-box"   // 📬 plik ze skrzynki pośrednika - klucz z klucza kontaktu (nadawcy mogło już nie być)
        val pubA = unb64(h.optString("Pub")); val base = unb64(h.optString("Nonce"))
        if ((!box && (pubA.isEmpty() || pubA.size > 200)) || base.size != 12) return
        val name = h.optString("Name").replace('\\', '/').substringAfterLast('/').filter { !it.isISOControl() && it !in "<>:\"|?*" }
            .trim().trimStart('.').ifEmpty { "plik" }.takeLast(120)
        val dev = clean(h.optString("Device"))
        val out = cn.out
        if (box && contact(h.optString("Id")) == null) { runCatching { out.write(3); out.flush() }; return }   // 📬 nadawca nieznany - odmowa słowem (serwer zapisze powód), nie ciche zamknięcie
        val key = if (box) hmac((contact(h.optString("Id")) ?: return).key, ("velivo-box\n" + h.optString("Nonce")).toByteArray(Charsets.UTF_8))
        else { val mine = ecPair(); val pubB = mine.public.encoded; writeBlock(out, pubB); agree(mine, pubA, "velivo-p2p", pubA, pubB) }   // nadawca liczy ten sam kod i pokazuje go u siebie
        val ad = fileAd(h)
        // od kontaktu (podpis kluczem kontaktu) - bez kodu, jak załącznik w rozmowie; zgoda odbiorcy zawsze
        // nadawca to moje urządzenie (dom), a podpis innym kluczem (np. para z innego serwera) - też kontakt, bez kodu (właściciel: „znają się – po co klucze”); plik i tak szyfrowany w drodze
        val from = contact(h.optString("Id"))?.takeIf { c -> !c.isGroup && (MessageDigest.isEqual(unb64(h.optString("Mac")), hmac(c.key, ad)) || (!box && c.dom && h.optString("Mac").isNotEmpty())) }
        val media = from != null && onMedia != null && name.startsWith("Velivo-Filmy-TV") && name.endsWith(".json") && size < 64L * 1024 * 1024
        val auto = media || (from != null && autoImages)   // zdjęcie / plik od kontaktu - od razu do rozmowy (jak w innych komunikatorach)
        // ten sam plik (Mid) z kilku serwerów naraz (skrzynka 📬 u każdego) albo już w rozmowie - odmowa, serwer kasuje swoją kopię; przyjęty tylko raz
        val fmid = h.optString("Mid").takeIf { it.length == 32 }
        val dup = fmid != null && from != null && (synchronized(fileIn) { fmid in fileIn } || chat(from.id).any { it.mid == fmid })
        val ok = !dup && (!box || from != null) && (auto || ask { a -> askFile(from?.name ?: dev, name, size, if (from != null) "" else code(key), a) })
        val go = ok && (fmid == null || synchronized(fileIn) { fileIn.add(fmid) })
        out.write(if (go) 1 else if (dup || (ok && fmid != null)) 2 else if (from == null) 3 else 0); out.flush()   // odmowa z powodem dla serwera: 2 - mam już, 3 - nie znam nadawcy
        if (!go) return
        cn.timeout(60000)
        val tmp = java.io.File(tmpDir, "odbior-" + UUID.randomUUID() + ".part")
        var good = false
        try {
            val md = MessageDigest.getInstance("SHA-256")
            java.io.FileOutputStream(tmp).use { fo ->
                val n = chunks(size); var got = 0L
                for (i in 0 until n) {
                    val l = readInt4(inp); if (l < 16 || l > CHUNK + 16) return
                    val enc = ByteArray(l).also { b -> inp.readFully(b) }
                    val c = Cipher.getInstance("AES/GCM/NoPadding")
                    c.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, chunkNonce(base, i)))
                    c.updateAAD(chunkAad(ad, i, i == n - 1))
                    val plain = c.doFinal(enc)
                    got += plain.size; if (got > size) return
                    md.update(plain); fo.write(plain)
                }
                if (got != size) return
            }
            if (!hex(md.digest()).equals(h.optString("Hash"), ignoreCase = true)) return
            good = true
            var saved: String? = null
            if (media) {   // ustawienia Filmów i TV - do Velivo (w domu od razu, przez internet z pytaniem), nie do Pobranych
                val j = runCatching { JSONObject(tmp.readText(Charsets.UTF_8)) }.getOrNull(); tmp.delete()
                out.write(hmac(key, ("file-ack\n" + h.optString("Hash")).toByteArray(Charsets.UTF_8))); out.flush()
                if (j != null) { val via = cn.addr == null; main.post { onMedia?.invoke(from!!.name, j, via) } }
                note(from!!, false, "🎬 " + (if (Locale.getDefault().language == "pl") "Filmy i TV" else "Films and TV"), h.optString("Mid"))
                return
            }
            if (from != null) {   // od kontaktu: w Velivo (w rozmowie, stuknięcie otwiera); do Galerii / Pobranych - przytrzymanie
                var f = java.io.File(mediaDir, name); var i = 2
                while (f.exists()) f = java.io.File(mediaDir, name.substringBeforeLast('.') + " ($i)." + name.substringAfterLast('.')).also { i++ }
                if (tmp.renameTo(f) || runCatching { tmp.copyTo(f); tmp.delete() }.isSuccess) saved = f.path
            } else saveFile(name, tmp, dev)
            out.write(hmac(key, ("file-ack\n" + h.optString("Hash")).toByteArray(Charsets.UTF_8))); out.flush()
            if (from != null) {
                val grp = h.optJSONObject("Group")?.let { groupOf(from, it) }   // 👥 plik w grupie - do rozmowy grupy
                if (grp != null) { note(grp, false, from.name + ": " + fileLabel(name, size, isImage(name)), h.optString("Mid"), saved); if (chatOpen != grp.id) prefs.edit().putInt("nowe-${grp.id}", unread(grp.id) + 1).apply(); notifyMessage(grp) }
                else { val fm = h.optString("Mid"); if (fm.length == 32) { val ap = packet("p2p-ack").put("to", from.id).put("mid", fm).put("mac", b64(hmac(from.key, "ack\n$fm".toByteArray()))); val ato = runCatching { InetAddress.getByName(from.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()?.takeIf { !it.isLoopbackAddress }; Thread { for (i in 0 until 3) { if (ato != null) sendUdp(ap, ato); sendUdp(ap, null); Thread.sleep(1500) } }.start() } }   // „dostarczona” u nadawcy - jak „przeczytane”: adres + cała sieć, z powtórką (raz po cichu ginęło)
                if (grp == null) note(from, false, if (name.endsWith(".apk", true)) "📲 " + (if (pl) "Nowa wersja aplikacji – stuknij, aby zainstalować: " else "New app version – tap to install: ") + name else fileLabel(name, size, isImage(name)), h.optString("Mid"), saved)   // 📲 aktualizacja od właściciela
                // plik / zdjęcie jak wiadomość: nieprzeczytane i powiadomienie (✓ u nadawcy, ✓✓ po otwarciu rozmowy)
                if (grp == null) { if (chatOpen != from.id) prefs.edit().putInt("nowe-${from.id}", unread(from.id) + 1).apply(); notifyMessage(from) }
            }
        } finally { if (!good) { tmp.delete(); if (fmid != null) synchronized(fileIn) { fileIn.remove(fmid) } } }   // nieudany - powtórka może przyjść
    }
    private val fileIn = HashSet<String>()
    val sendPct = java.util.concurrent.ConcurrentHashMap<String, Int>()   // ⬆ wysyłany plik: mid -> procent (pasek na dymku, jak WhatsApp)
    @Volatile private var pctAt = 0L
    private val foundRelay = java.util.concurrent.ConcurrentHashMap<String, String>()

    // plik na inny telefon: open() - strumień od początku (dwa razy: suma, potem wysyłka)
    // retry - plik, który czekał na odbiorcę (kopia w Velivo), wysyłany ponownie z tym samym wpisem w rozmowie
    // box - 📬 do skrzynki pośrednika (odbiorcy nie ma): klucz z klucza kontaktu, bez wymiany kluczy z odbiorcą
    fun sendFile(target: InetAddress, name: String, size: Long, open: () -> java.io.InputStream, showCode: (String) -> Unit, to: Contact? = null, retry: Msg? = null, box: Boolean = false, group: Contact? = null): String {
        val md = MessageDigest.getInstance("SHA-256")
        open().use { s -> val b = ByteArray(1 shl 16); while (true) { val r = s.read(b); if (r < 0) break; md.update(b, 0, r) } }
        val hash = hex(md.digest())
        val mine = ecPair(); val pubA = mine.public.encoded
        val base = ByteArray(12).also { random.nextBytes(it) }
        val h = JSONObject().put("Type", if (box) "p2p-box" else "p2p-file").put("Id", myId).put("Device", deviceName()).put("Hash", hash).put("Size", size)
            .put("Name", name).put("Pub", if (box) "" else b64(pubA)).put("Nonce", b64(base))
        val ad = fileAd(h)
        val mid = retry?.mid ?: UUID.randomUUID().toString().replace("-", ""); h.put("Mid", mid)   // poza podpisem - tylko do ✓✓ w rozmowie
        if (to != null) h.put("Mac", b64(hmac(to.key, ad)))   // kontakt rozpozna nadawcę bez kodu
        if (to != null) h.put("To", to.id)   // pośrednik wie, komu przekazać (poza podpisem)
        if (group != null) h.put("Group", JSONObject().put("g", group.id).put("n", group.name).put("m", JSONArray(members(group) + myId)))   // 👥 plik w grupie - u odbiorcy do rozmowy grupy
        // wpis w rozmowie od razu („…”): „przeczytane” od odbiorcy może przyjść, zanim tu skończymy
        // wysłane zdjęcie: mała kopia w Velivo (miniatura w rozmowie)
        val thumb = if (to != null && retry == null && name.endsWith(".gif", true) && size in 1..20L * 1024 * 1024) runCatching {   // 🎞 GIF - oryginał (ruchomy), nie nieruchomy JPG
            java.io.File(mediaDir, "wyslane-$mid.gif").also { f -> open().use { i -> f.outputStream().use { i.copyTo(it) } } }.path
        }.getOrNull() else if (to != null && retry == null && isImage(name)) runCatching {
            val o = android.graphics.BitmapFactory.Options().apply { inJustDecodeBounds = true }
            open().use { android.graphics.BitmapFactory.decodeStream(it, null, o) }
            var smp = 1; while (maxOf(o.outWidth, o.outHeight) / smp > 1280) smp *= 2
            val bmp = upright(open().use { android.graphics.BitmapFactory.decodeStream(it, null, android.graphics.BitmapFactory.Options().apply { inSampleSize = smp }) }!!,
                runCatching { open().use { android.media.ExifInterface(it) } }.getOrNull())
            val f = java.io.File(mediaDir, "wyslane-$mid.jpg"); f.outputStream().use { bmp.compress(android.graphics.Bitmap.CompressFormat.JPEG, 85, it) }; f.path
        }.getOrNull() else null
        // 🎤 własna głosówka / 🎬 wideo - kopia w Velivo, żeby można ją było odsłuchać u siebie (jak w WhatsApp)
        val voice = if (to != null && retry == null && (name.startsWith("Glosowa-") || name.substringAfterLast('.').lowercase() in setOf("mp4", "3gp", "webm", "mkv", "mov"))) runCatching { java.io.File(mediaDir, "moja-$mid-$name").also { f -> open().use { i -> f.outputStream().use { i.copyTo(it) } } }.path }.getOrNull() else null
        val pend = retry ?: to?.let { c -> Msg(true, fileLabel(name, size, thumb != null), System.currentTimeMillis(), false, mid, file = true, path = thumb ?: voice).also { m -> if (group == null) { synchronized(this) { chat(c.id).add(m) }; saveChat(c.id); main.post { onChange() } } } }   // w grupie wpis jest w rozmowie grupy (sendGroupFile)
        return runCatching {
            connect(target, to?.id).use { s ->   // poza domem - tunel przez pośrednika
                s.timeout(15000)
                val out = java.io.BufferedOutputStream(s.out, 1 shl 16)
                writeBlock(out, h.toString().toByteArray(Charsets.UTF_8))
                val inp = s.inp
                val key = if (box) hmac(to!!.key, ("velivo-box\n" + h.optString("Nonce")).toByteArray(Charsets.UTF_8))
                else { val pubB = readBlock(inp, 200) ?: return@use "błąd"; agree(mine, pubB, "velivo-p2p", pubA, pubB).also { showCode(code(it)) } }
                s.timeout(180000)
                if (inp.read() != 1) return@use "odrzucono"
                s.timeout(300000)
                val n = chunks(size); var sent = 0L
                open().use { src ->
                    val buf = ByteArray(CHUNK)
                    for (i in 0 until n) {
                        var len = 0
                        while (len < CHUNK) { val r = src.read(buf, len, CHUNK - len); if (r < 0) break; len += r }
                        sent += len
                        if (pend != null && size > 0) { val pc = (sent * 100 / size).toInt(); if (pc != sendPct[mid]) { sendPct[mid] = pc; val now = System.currentTimeMillis(); if (now - pctAt > 500) { pctAt = now; main.post { onChange() } } } }   // ⬆ postęp wysyłania na dymku
                        val c = Cipher.getInstance("AES/GCM/NoPadding")
                        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, chunkNonce(base, i)))
                        c.updateAAD(chunkAad(ad, i, i == n - 1))
                        writeBlock(out, c.doFinal(buf, 0, len))
                    }
                }
                if (sent != size) return@use "plik zmienił się w trakcie"
                val ack = ByteArray(32).also { inp.readFully(it) }
                if (box || MessageDigest.isEqual(ack, hmac(key, "file-ack\n$hash".toByteArray(Charsets.UTF_8)))) "ok" else "błąd potwierdzenia"   // skrzynka: potwierdza pośrednik
            }
        }.getOrElse { it.message ?: it.javaClass.simpleName }.also { sendPct.remove(mid) }.let { r ->
            // wynik dla okna: "ok", "odrzucono", "skrzynka" (📬 czeka na serwerze), "czeka" (u nas, pójdzie sama) albo błąd
            var res = r
            if (to != null && pend != null) {
                if (r == "ok") { pend.ok = true; pend.text += if (box) (if (pl) " – 📬 czeka na serwerze" else " – 📬 waiting on the server") else if (pl) " – odebrano" else " – received" }
                else if (r == "odrzucono" && !box) { synchronized(this) { chat(to.id).remove(pend) }; pend.path?.let { java.io.File(it).delete() } }   // odrzucony przez odbiorcę - bez wpisu; skrzynka 📬 odmówiła (serwer nie zna kontaktu) - plik zostaje i czeka u nas
                else if (retry == null) {
                    if (sendBox(to, name, size, open, pend, group) == "ok") res = "skrzynka"   // odbiorcy nie ma: 📬 do skrzynki pośrednika
                    else runCatching {   // bez pośrednika - kopia w Velivo („…”), wyślę sama, gdy się pojawi
                        val keep = java.io.File(mediaDir, "wyslane-$mid-$name"); open().use { i -> keep.outputStream().use { i.copyTo(it) } }
                        pend.path?.let { java.io.File(it).delete() }; pend.path = keep.path; res = "czeka"
                    }.onFailure { synchronized(this) { chat(to.id).remove(pend) } }
                }
                saveChat(to.id); main.post { onChange() }
            }
            res
        }
    }

    // plik w historii rozmowy (jak załącznik w innych komunikatorach)
    // plik w rozmowie: ten sam identyfikator u nadawcy i odbiorcy (Mid z nagłówka) - „przeczytane” (✓✓) jak przy wiadomościach
    // 📬 odbiorcy nie ma - plik do skrzynki pośrednika (poza domem tunelem, w domu do pośrednika w Wi-Fi); oddany, gdy odbiorca się pojawi
    private fun sendBox(to: Contact, name: String, size: Long, open: () -> java.io.InputStream, pend: Msg, group: Contact? = null): String {
        val now = System.currentTimeMillis()
        val home = synchronized(this) { contacts.filter { it.relay != null && now - (lanSeen[it.id] ?: 0L) < HOME_MS }.sortedByDescending { it.id == relayOf[to.id] }.firstOrNull() }   // najpierw pośrednik odbiorcy
        // w domu - do pośrednika w Wi-Fi; poza domem - tunelem przez pośrednika (także gdy połączenie jeszcze nie wstało)
        val target = home?.takeIf { up == null }?.addr?.let { a -> runCatching { InetAddress.getByName(a) }.getOrNull() } ?: InetAddress.getLoopbackAddress()
        return sendFile(target, name, size, open, {}, to, pend, box = true, group = group)
    }

    // 🎤 wiadomość głosowa (plik „Glosowa-….m4a”) - opis w rozmowie zamiast nazwy pliku
    private fun fileLabel(name: String, size: Long, image: Boolean) =
        if (name.startsWith("Glosowa-")) "🎤 " + (if (pl) "Wiadomość głosowa" else "Voice message") + " · " + sizeText(size)
        else if (name.substringAfterLast('.').lowercase() in setOf("mp4", "3gp", "webm", "mkv", "mov")) "🎬 " + (if (pl) "Wiadomość wideo" else "Video message") + " · " + sizeText(size)
        else (if (image) "🖼 " else "📎 ") + "$name · " + sizeText(size)

    private fun note(c: Contact, mine: Boolean, text: String, mid: String? = null, path: String? = null) {
        val id = mid?.takeIf { it.length == 32 && synchronized(this) { chat(c.id).none { m -> m.mid == it } } } ?: UUID.randomUUID().toString().replace("-", "")
        val m = Msg(mine, text, System.currentTimeMillis(), true, id, file = true, path = path)
        synchronized(this) { chat(c.id).add(m) }
        saveChat(c.id)
        main.post { onChange() }
    }

    // --- 🌍 poza domem: połączenie z pośrednikiem (komputer z Velivo, zawsze włączony, adres No-IP i własny port) ---
    // Ten sam protokół co Velivo na Windows (KomunikatorPosrednik.cs): podpis kluczem kontaktu, klucz sesji, ramki AES-GCM;
    // pakiety p2p-* jak w sieci domowej, pliki tunelem. W domu (pośrednik widoczny w sieci domowej) - jak dotąd.
    private val lanSeen = java.util.concurrent.ConcurrentHashMap<String, Long>()
    private val viaNet = java.util.concurrent.ConcurrentHashMap<String, Boolean>()
    // ✍ „pisze…” jak w WhatsApp: sygnał co najwyżej co 3 s, ważny 6 s; wiadomość od osoby kasuje go od razu
    private val typingAt = java.util.concurrent.ConcurrentHashMap<String, Long>()
    private val typingSent = java.util.concurrent.ConcurrentHashMap<String, Long>()
    var onTyping: (String) -> Unit = {}
    fun typing(id: String) = System.currentTimeMillis() - (typingAt[id] ?: 0L) < 6000
    fun sendTyping(c: Contact) {
        if (c.isGroup || System.currentTimeMillis() - (typingSent[c.id] ?: 0L) < 3000) return
        typingSent[c.id] = System.currentTimeMillis()
        Thread { runCatching { sendUdp(packet("p2p-typing").put("to", c.id), runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()) } }.start()
    }
    fun viaInternet(id: String) = up != null || viaNet.containsKey(id)
    val away get() = up != null              // 🌍 ten telefon poza domem (połączony przez pośrednika)
    val awayVia get() = upRelay?.name
    @Volatile private var altAt = 0L   // ostatnia próba zapasowych adresów serwerów
    @Volatile var noRelay: String? = null   // ⚠ poza domem i żaden serwer nie odpowiada - które i pod jakim adresem próbowano (stan ze sprawdzenia)
    @Volatile private var up: Frames? = null
    @Volatile private var upRelay: Contact? = null
    private val started = System.currentTimeMillis()
    // 🌍 nazwa domu w internecie (np. mojdom.ddns.net z adresu Jellyfin poza domem) - gdy dom dostanie nowy adres IP, pośrednik i tak się znajdzie
    var homeName: String
        get() = prefs.getString("dom-nazwa", "") ?: ""
        set(v) { if (v != homeName) prefs.edit().putString("dom-nazwa", v).apply() }
    @Volatile var upForce = false   // po dołączeniu z zaproszeniem - od razu przez internet
    private val upWriter = java.util.concurrent.Executors.newSingleThreadExecutor()

    // [4 bajty długości][nonce 12][dane][tag 16] - AES-GCM kluczem sesji
    class Frames(val sock: java.net.Socket, key: ByteArray) : java.io.Closeable {
        private val k = SecretKeySpec(key, "AES"); private val rnd = SecureRandom()
        init { runCatching { sock.tcpNoDelay = true } }   // małe pakiety (wiadomości, obecność) od razu, bez czekania Nagle'a
        private val rawIn = DataInputStream(java.io.BufferedInputStream(sock.getInputStream(), 1 shl 16)); private val rawOut = sock.getOutputStream()
        fun readFrame(): ByteArray {
            val l = readInt4(rawIn); if (l < 28 || l > (2 shl 20)) throw java.io.IOException("ramka")
            val f = ByteArray(l).also { rawIn.readFully(it) }
            val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.DECRYPT_MODE, k, GCMParameterSpec(128, f, 0, 12))
            return c.doFinal(f, 12, l - 12)
        }
        @Synchronized fun writeFrame(d: ByteArray, off: Int = 0, len: Int = d.size) {
            val n = ByteArray(12).also { rnd.nextBytes(it) }
            val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.ENCRYPT_MODE, k, GCMParameterSpec(128, n))
            val e = c.doFinal(d, off, len)
            rawOut.write(int4(12 + e.size) + n + e); rawOut.flush()   // jedna ramka = jeden zapis
        }
        val input = object : java.io.InputStream() {
            private var b = ByteArray(0); private var p = 0
            override fun read(): Int { val one = ByteArray(1); return if (read(one, 0, 1) <= 0) -1 else one[0].toInt() and 0xff }
            override fun read(buf: ByteArray, off: Int, len: Int): Int {
                if (p >= b.size) { b = runCatching { readFrame() }.getOrElse { return -1 }; p = 0; if (b.isEmpty()) return -1 }
                val n = minOf(len, b.size - p); System.arraycopy(b, p, buf, off, n); p += n; return n
            }
        }
        val output = object : java.io.OutputStream() {
            private val bo = java.io.ByteArrayOutputStream()
            override fun write(x: Int) { bo.write(x); if (bo.size() >= 1 shl 20) flush() }
            // duży zapis - po kawałkach 1 MB (ramka nie większa niż 2 MB, które przyjmuje druga strona)
            override fun write(buf: ByteArray, off: Int, len: Int) {
                var o = off; var n = len
                while (n > 0) { val k = minOf(n, (1 shl 20) - bo.size()); bo.write(buf, o, k); o += k; n -= k; if (bo.size() >= 1 shl 20) flush() }
            }
            override fun flush() { if (bo.size() > 0) { val d = bo.toByteArray(); bo.reset(); writeFrame(d) } }
        }
        override fun close() { runCatching { output.flush() }; runCatching { sock.close() } }
    }

    private fun macOf(key: ByteArray, label: String, data: ByteArray) = hmac(key, label.toByteArray(Charsets.US_ASCII) + data)

    // mode: "main" (pakiety), "tunnel" (plik do `to`), "tunnel-in" (plik do nas, `tunnel` = id)
    // 🌍 zapasowo port 443 (jak WhatsApp): sieci hoteli, firm i część operatorów w roamingu blokują nietypowe porty; port, który zadziałał - najpierw
    private val goodPort = java.util.concurrent.ConcurrentHashMap<String, Int>()
    private fun relayConnect(relay: Contact, mode: String, tunnel: String? = null, to: String? = null, lanHost: String? = null): Frames? {
        val hp = (relay.relay ?: return null).split(':'); if (hp.size != 2) return null
        val main = hp[1].toIntOrNull() ?: return null
        if (lanHost != null) return relayConnectPort(relay, lanHost, main, 4000, mode, tunnel, to)   // w domu - zwykły port pośrednika
        val ports = if (goodPort[relay.id] == 443) listOf(443, main) else listOf(main, 443)
        for ((i, pt) in ports.withIndex()) relayConnectPort(relay, hp[0], pt, if (i == 0) 7000 else 12000, mode, tunnel, to)?.let { goodPort[relay.id] = pt; return it }
        return null
    }
    private fun relayConnectPort(relay: Contact, host: String, port: Int, timeout: Int, mode: String, tunnel: String?, to: String?): Frames? = runCatching {
        val sock = java.net.Socket()
        try {
            sock.connect(InetSocketAddress(host, port), timeout)   // nazwa No-IP sprawdzana przy każdym połączeniu - zmiana IP domu nie przeszkadza
            sock.soTimeout = 15000; sock.keepAlive = true
            val out = sock.getOutputStream(); val inp = DataInputStream(sock.getInputStream())
            val nc = ByteArray(16).also { random.nextBytes(it) }
            val hello = JSONObject().put("Type", "relay-hello").put("Id", myId).put("Relay", relay.id).put("Nonce", b64(nc))
                .put("Ts", System.currentTimeMillis()).put("Mode", mode).put("Tunnel", tunnel ?: "").put("To", to ?: "").toString().toByteArray(Charsets.UTF_8)
            writeBlock(out, hello); writeBlock(out, macOf(relay.key, "relay-hello\n", hello))
            val rep = readBlock(inp, 4096) ?: throw java.io.IOException(); val mac = readBlock(inp, 64) ?: throw java.io.IOException()
            if (!MessageDigest.isEqual(mac, macOf(relay.key, "relay-ok\n", hello + rep))) throw java.io.IOException("to nie nasz pośrednik")
            val ns = unb64(JSONObject(String(rep, Charsets.UTF_8)).optString("Nonce")); if (ns.size != 16) throw java.io.IOException()
            sock.soTimeout = 150000
            Frames(sock, MessageDigest.getInstance("SHA-256").digest(relay.key + "velivo-relay".toByteArray(Charsets.US_ASCII) + nc + ns))
        } catch (e: Exception) { runCatching { sock.close() }; throw e }
    }.getOrNull()

    // połączenia z pośrednikami od nowa (stare po zmianie sieci albo uśpieniu telefonu bywają martwe bez błędu)
    private fun dropUp() { up?.let { closeUp(it, "powrót do Velivo, pośrednik milczał", alive = false) }; upMore.values.forEach { closeUp(it, "powrót do Velivo", alive = false) }; moreAt = 0L }
    // 🔎 zamknięcie połączenia z pośrednikiem z podaniem powodu (pośrednik zapisuje go w dzienniku)
    @Volatile private var lastWhy = ""
    private fun closeUp(f: Frames, why: String, alive: Boolean = true) {
        // martwe połączenie: tylko zamknięcie (zapis mógłby zawisnąć i zatrzymać ponowne łączenie)
        if (alive) upWriter.execute { runCatching { f.writeFrame(JSONObject().put("t", "relay-log").put("why", "zamykam: $why").toString().toByteArray(Charsets.UTF_8)) }; runCatching { f.close() } }
        else { lastWhy = why; runCatching { f.sock.close() } }
    }
    // telefon obudzony / Velivo na ekranie: pośrednik milczy ponad 25 s - od razu nowe połączenie (bez czekania 50 s)
    fun wake() { val u = up ?: return; if (System.currentTimeMillis() - (upRx[u] ?: 0L) > 25000) Thread { dropUp() }.start() }

    private fun upSend(u: Frames, p: JSONObject) {
        val d = p.toString().toByteArray(Charsets.UTF_8)
        upWriter.execute { runCatching { u.writeFrame(d) }.onFailure { if (up === u) up = null; upMore.entries.removeIf { it.value === u }; runCatching { u.close() } } }
    }

    // 🌍 pozostali pośrednicy (inne komputery z Velivo w kontaktach) - wiadomości idą przez każdego, który działa
    private val upMore = java.util.concurrent.ConcurrentHashMap<String, Frames>()
    private val upRx = java.util.concurrent.ConcurrentHashMap<Frames, Long>()   // ostatnia ramka od pośrednika (odpowiedź na sygnał)
    @Volatile private var moreAt = 0L
    private fun connectMore(relays: List<Contact>) {
        if (System.currentTimeMillis() - moreAt < 60000) return
        moreAt = System.currentTimeMillis()
        Thread {
            for (c in relays) {
                if (c.id == upRelay?.id || upMore.containsKey(c.id) || up == null) continue
                val f = relayConnect(c, "main") ?: continue
                upMore[c.id] = f; upReader(f, c)
                upSend(f, packet("p2p-here"))
            }
        }.start()
    }
    private fun upReader(ff: Frames, rl: Contact) = Thread {
        upRx[ff] = System.currentTimeMillis()
        if (lastWhy.isNotEmpty()) { val w = lastWhy; lastWhy = ""; upSend(ff, JSONObject().put("t", "relay-log").put("why", "poprzednie zerwanie: $w")) }
        runCatching {
            while (up === ff || upMore[rl.id] === ff) {
                val raw = ff.readFrame(); val p = runCatching { JSONObject(String(raw, Charsets.UTF_8)) }.getOrNull() ?: continue; val t = p.optString("t")
                upRx[ff] = System.currentTimeMillis()
                // odpowiedź pośrednika na sygnał - pośrednik nadal w sieci (inaczej po chwili „poza siecią”, choć połączone)
                if (t == "relay-pong") { val was = online(rl.id); lastSeen[rl.id] = System.currentTimeMillis(); markSeen(rl.id); viaNet[rl.id] = true; if (!was) main.post { onChange() }; continue }
                if (t == "relay-open") { val tid = p.optString("tid"); Thread { tunnelIn(rl, tid) }.start(); continue }
                // błąd przy jednym pakiecie nie może zrywać połączenia z pośrednikiem (zamykało je po kilku sekundach)
                if (t.startsWith("p2p-")) { p.optString("id").let { if (it.length == 32 && it != rl.id) relayOf[it] = rl.id }; runCatching { handleUdp(p, InetAddress.getLoopbackAddress(), viaRelay = true) } }
            }
            closeUp(ff, "połączenie zastąpione innym")
        }.onFailure { if (lastWhy.isEmpty()) lastWhy = (it.javaClass.simpleName + " " + (it.message ?: "")).take(160) }
        if (up === ff) up = null
        upMore.remove(rl.id, ff); upRx.remove(ff); runCatching { ff.close() }
        if (up == null || upRelay?.id != rl.id) relayOf.entries.removeIf { it.value == rl.id && !upMore.containsKey(rl.id) }   // martwy serwer - kontakty nie są już „przez niego”
        main.post { onChange() }
    }.start()

    // TCP w domu: nowe Velivo - port komunikatora, starsze - 41919 (3 s, bo zapora Windows może milczeć)
    private fun lanSocket(a: InetAddress): java.net.Socket =
        runCatching { java.net.Socket().apply { connect(InetSocketAddress(a, PORT), 3000) } }.getOrNull()
            ?: java.net.Socket().apply { connect(InetSocketAddress(a, OLD_PORT), 5000) }

    // połączenie do urządzenia: poza domem - tunel przez pośrednika; w domu - TCP w sieci domowej
    private fun connect(target: InetAddress, toId: String?): Conn {
        // poza domem - tunel przez pośrednika; bez gotowego połączenia (adres 127.0.0.1 = „nie wiem gdzie”) - pierwszy pośrednik z kontaktów
        // kilka pośredników: ten, przez którego odbiorca się odezwał (inny go nie zna albo odbiorca nie jest z nim połączony)
        // tylko serwer, z którym jest teraz połączenie (martwy NUCBOX nie może przejmować wysyłki, gdy działa zapasowy CHUWI)
        val relay = toId?.let { relayOf[it] }?.let { contact(it) }?.takeIf { it.relay != null && (it.id == upRelay?.id || upMore.containsKey(it.id) || (up == null && target.isLoopbackAddress)) } ?: upRelay ?: myRelay().takeIf { target.isLoopbackAddress }
        // ten telefon w domu, odbiorca poza domem: tunel przez pośrednika pod jego adresem w sieci domowej (router często nie wpuszcza „z domu do domu” przez adres publiczny)
        if (up == null && target.isLoopbackAddress && relay != null && toId != null && relay.addr.isNotEmpty())
            relayConnect(relay, "tunnel", to = toId, lanHost = relay.addr)?.let { f -> return Conn(DataInputStream(f.input), f.output, null, f.sock) }
        if ((up != null || target.isLoopbackAddress) && relay != null && toId != null) relayConnect(relay, "tunnel", to = toId)?.let { f -> return Conn(DataInputStream(f.input), f.output, null, f.sock) }
        val s = lanSocket(target)
        return Conn(DataInputStream(s.getInputStream()), s.getOutputStream(), target, s)
    }

    // co 20 s: pośrednik nie widoczny w sieci domowej - połączenie przez internet; widoczny - z powrotem w domu
    @Volatile private var lastIps = ""
    @Volatile private var lastPing = 0L
    @Volatile private var whoAt = 0L
    private val upLoop = Thread {
        while (true) runCatching {
            Thread.sleep(5000)
            // zmiana sieci (Wi-Fi <-> dane komórkowe): od razu od nowa - kto jest w domu, bez czekania na stare „widziany w domu”
            val ips = runCatching { NetworkInterface.getNetworkInterfaces().toList().flatMap { it.inetAddresses.toList() }.filter { !it.isLoopbackAddress && it is java.net.Inet4Address }.joinToString { it.hostAddress ?: "" } }.getOrDefault("")
            if (ips != lastIps) {
                val first = lastIps.isEmpty(); lastIps = ips
                // inna sieć (np. jeden internet -> drugi): połączenie z adresu, którego już nie ma, jest martwe - od razu nowe
                if (!first) (listOfNotNull(up) + upMore.values).forEach { x -> val a = (x.sock.localAddress as? java.net.Inet4Address)?.hostAddress; if (a != null && a !in ips.split(", ")) closeUp(x, "zmiana sieci", alive = false) }
                if (!first) { lanSeen.clear(); runCatching { sendUdp(packet("p2p-who"), null) }; Thread.sleep(1500) }   // w domowym Wi-Fi komputery odpowiadają w ~1 s
            }
            // komputery z rozmowami poza domem (każdy z kontaktami może nim być); w domu - którykolwiek widoczny w sieci domowej
            val relays = synchronized(this) { contacts.filter { it.relay != null } }
            var relay = relays.firstOrNull()
            // w domu = w sieci domowej widać którykolwiek kontakt (wtedy wszystko jak dotąd, prosto); poza domem - nikogo
            val now = System.currentTimeMillis()
            // w domu: pośrednik długo milczy w Wi-Fi - pytamy go, zanim uznamy, że jesteśmy poza domem (bez przeskakiwania dom <-> internet co 3 min)
            if (up == null && now - whoAt > 30000 && relays.any { now - (lanSeen[it.id] ?: 0L) in 40000L..HOME_MS }) { whoAt = now; runCatching { sendUdp(packet("p2p-who"), null) } }
            val home = relay == null || (now - started < 30000 && !upForce) || relays.any { now - (lanSeen[it.id] ?: 0L) < HOME_MS }   // w domu = widać pośrednika (np. NUCBOX); inny telefon w tej samej sieci (hotspot) to nie dom
            if (home) {
                if (noRelay != null) { noRelay = null; main.post { onChange() } }
                up?.let { up = null; closeUp(it, "w domu (widać kontakt w Wi-Fi)"); announce() }
                upMore.values.forEach { closeUp(it, "w domu") }; upMore.clear()
                return@runCatching
            }
            // główny pośrednik padł, a inny działa - przejmuje
            if (up == null) upMore.entries.firstOrNull()?.let { (id, f) -> contact(id)?.let { c -> upRelay = c; up = f; upMore.remove(id); announce() } }
            val u = up
            if (u != null) {
                if (now - lastPing > 20000) { lastPing = now; upSend(u, JSONObject().put("t", "relay-ping")); upMore.values.forEach { upSend(it, JSONObject().put("t", "relay-ping")) } }
                // połączenie „umarło po cichu” (operator zerwał bez powiadomienia) - pośrednik nie odpowiada na sygnał 50 s: od nowa
                (listOf(u) + upMore.values).forEach { x -> if (now - (upRx[x] ?: now) > 50000) closeUp(x, "cisza 50 s", alive = false) }
                connectMore(relays)   // każdy włączony pośrednik przekazuje - łączymy się ze wszystkimi
                return@runCatching
            }
            if (udpOut == null && udp == null) return@runCatching   // komunikator nie działa (aplikacja zamknięta bez odbioru w tle)
            var f: Frames? = null
            // wszystkie serwery naraz, pierwszy, który odpowie (po kolei każdy nieosiągalny - np. wyłączony NUCBOX - kosztował do 19 s i CHUWI czekał minutami)
            run {
                val win = java.util.concurrent.atomic.AtomicReference<Pair<Contact, Frames>?>(null); val left = java.util.concurrent.CountDownLatch(relays.size)
                relays.forEach { cand -> Thread { try { relayConnect(cand, "main")?.let { fr -> if (!win.compareAndSet(null, cand to fr)) runCatching { fr.close() } } } finally { left.countDown() } }.start() }
                val end = System.currentTimeMillis() + 25000
                while (win.get() == null && left.count > 0 && System.currentTimeMillis() < end) left.await(200, java.util.concurrent.TimeUnit.MILLISECONDS)
                win.get()?.let { (c, fr) -> f = fr; relay = c }
            }
            // adres domu się zmienił (nowe IP od operatora) albo serwer ogłosił zły adres (np. wewnętrzny routera): KAŻDY serwer pod nazwą domu
            // i adresami moich domowych serwerów (ten sam dom = ten sam adres, różne porty) - wszystkie próby naraz, co 30 s; zapis dopiero po udanym połączeniu
            // każdy port serwerów 41920–41929: serwer przeniesiony na inny port (np. CHUWI 41922 -> 41929) znajduje się sam, bez wizyty telefonu w domu
            if (f == null && now - altAt > 30000) {
                altAt = now
                val hosts = (listOf(homeName) + relays.filter { it.dom }.mapNotNull { it.relay?.takeIf { r -> ':' in r }?.substringBeforeLast(':') }).filter { it.isNotEmpty() }.distinct()
                val tries = relays.flatMap { cand -> val old = cand.relay ?: return@flatMap emptyList<Pair<Contact, String>>()
                    val hs = (hosts + listOfNotNull(old.substringBeforeLast(':').takeIf { ':' in old && it.isNotEmpty() })).distinct()
                    (listOf(old.substringAfterLast(':')) + (41920..41929).map { it.toString() }).distinct().flatMap { port -> hs.map { cand to "$it:$port" } }.filter { it.second != old } }
                    // telefon w domowym Wi-Fi, a serwera nie słychać (rozgłoszenia zablokowane) i router nie wpuszcza z domu na adres publiczny: serwer pod jego adresem w sieci domowej - najpierw
                    .let { t -> relays.mapNotNull { c -> val p = c.relay?.substringAfterLast(':', "") ?: ""; if (c.addr.isNotEmpty() && !c.addr.startsWith("grupa:") && p.isNotEmpty()) c to "${c.addr}:$p" else null } + t }.take(90)
                if (tries.isNotEmpty()) {
                    val win = java.util.concurrent.atomic.AtomicReference<Triple<Contact, String, Frames>?>(null); val left = java.util.concurrent.CountDownLatch(tries.size)
                    tries.forEach { (cand, alt) -> Thread { try { runCatching { relayConnectPort(cand, alt.substringBeforeLast(':'), alt.substringAfterLast(':').toInt(), 7000, "main", null, null) }.getOrNull()?.let { fr -> if (!win.compareAndSet(null, Triple(cand, alt, fr))) runCatching { fr.close() } } } finally { left.countDown() } }.start() }
                    val end = System.currentTimeMillis() + 25000
                    while (win.get() == null && left.count > 0 && System.currentTimeMillis() < end) left.await(200, java.util.concurrent.TimeUnit.MILLISECONDS)
                    win.get()?.let { (c, alt, fr) -> if (alt.substringBeforeLast(':') != c.addr) { c.relay = alt; saveContacts() }; f = fr; relay = c }   // adres w sieci domowej nie zastępuje adresu z internetu
                }
            }
            val ff = f ?: run { val nr = relays.joinToString(", ") { it.name + " " + it.relay + " ✗" }; if (nr != noRelay) { noRelay = nr; main.post { onChange() } }; return@runCatching }
            val rl = relay!!; noRelay = null
            upRelay = rl; up = ff
            announce()   // jestem (przez internet) + zaległe wiadomości
            upReader(ff, rl)
            connectMore(relays)
            main.post { onChange() }
        }
    }.apply { isDaemon = true }

    // plik do nas od urządzenia w domu (przez pośrednika)
    private fun tunnelIn(relay: Contact, tid: String) {
        // ten sam adres i port co działające połączenie z tym serwerem (np. 443 albo adres domu innego serwera) - zapisany adres serwera bywa poza domem nieosiągalny i plik ze skrzynki dochodził dopiero w domowym Wi-Fi
        val live = upMore[relay.id] ?: up?.takeIf { upRelay?.id == relay.id }
        val f = live?.sock?.let { s -> s.inetAddress?.hostAddress?.let { h -> relayConnectPort(relay, h, s.port, 7000, "tunnel-in", tid, null) } } ?: relayConnect(relay, "tunnel-in", tunnel = tid) ?: return
        f.use { runCatching {
            val inp = DataInputStream(f.input)
            val hb = readBlock(inp, 4096) ?: return
            handleTcp(JSONObject(String(hb, Charsets.UTF_8)), Conn(inp, f.output, null, f.sock))
        } }
    }

    // --- własne gniazda (klawiatura bez przeglądarki; przeglądarka używa gniazd LanSync) ---
    @Volatile private var udp: DatagramSocket? = null
    @Volatile private var tcp: ServerSocket? = null
    var listenError: String? = null

    fun listen() {
        if (udp != null) return
        listenError = null
        udp = serve(PORT, true) ?: return
        // część telefonów (Oppo / Realme - ColorOS, niektóre Samsungi) bez tej blokady odrzuca rozgłoszenia Wi-Fi - nie widać nikogo w domu
        runCatching { (wifiLock ?: (ctx.applicationContext.getSystemService(Context.WIFI_SERVICE) as android.net.wifi.WifiManager).createMulticastLock("velivo-komunikator").apply { setReferenceCounted(false) }.also { wifiLock = it }).acquire() }
        // starsze Velivo (np. komputer przed aktualizacją) odpowiada tylko na 41919 - słuchamy też tam, gdy w telefonie nie ma przeglądarki Velivo
        // (ona trzyma 41919 dla synchronizacji z komputerem i sama przekazuje pakiety komunikatora)
        if (ctx.packageName != KomunikatorUsluga.BROWSER && runCatching { ctx.packageManager.getPackageInfo(KomunikatorUsluga.BROWSER, 0) }.isFailure) serve(OLD_PORT, false)
    }
    private val socks = java.util.concurrent.CopyOnWriteArrayList<java.io.Closeable>()
    private fun serve(port: Int, main: Boolean): DatagramSocket? {
        val u = runCatching { DatagramSocket(null).apply { reuseAddress = true; broadcast = true; bind(InetSocketAddress(port)) } }
            .getOrElse { if (main) listenError = it.message; return null }
        socks.add(u)
        Thread {
            val buf = ByteArray(65536)
            while (!u.isClosed) runCatching {
                val p = DatagramPacket(buf, buf.size); u.receive(p)
                handleUdp(JSONObject(String(p.data, 0, p.length, Charsets.UTF_8)), p.address)
            }
        }.start()
        Thread {
            val s = runCatching { ServerSocket().apply { reuseAddress = true; bind(InetSocketAddress(port)) } }.getOrElse { if (main) listenError = it.message; return@Thread }
            socks.add(s); if (u.isClosed) { runCatching { s.close() }; return@Thread }   // zamknięte w międzyczasie
            if (main) tcp = s
            while (!s.isClosed) {
                val c = runCatching { s.accept() }.getOrNull() ?: break
                Thread {
                    runCatching {
                        c.use {
                            it.soTimeout = 15000
                            val inp = DataInputStream(it.getInputStream())
                            val hb = readBlock(inp, 4096) ?: return@use
                            handleTcp(JSONObject(String(hb, Charsets.UTF_8)), inp, it)
                        }
                    }
                }.start()
            }
        }.start()
        return u
    }

    val idle get() = udp == null && udpOut == null

    private var wifiLock: android.net.wifi.WifiManager.MulticastLock? = null
    fun close() {
        runCatching { wifiLock?.release() }
        socks.forEach { runCatching { it.close() } }; socks.clear()
        udp = null; tcp = null
    }

    private fun broadcastTargets(): List<InetAddress> {
        val list = mutableListOf(InetAddress.getByName("255.255.255.255"))
        runCatching {
            for (ni in NetworkInterface.getNetworkInterfaces()) {
                if (!ni.isUp || ni.isLoopback) continue
                for (ia in ni.interfaceAddresses) ia.broadcast?.let { if (it !in list) list.add(it) }
            }
        }
        return list
    }

    // --- powiadomienia o wiadomościach (jak w innych komunikatorach) ---
    @Volatile var chatOpen: String? = null          // rozmowa widoczna na ekranie - bez powiadomienia
    var openIntent: (contactId: String?) -> Intent = { Intent() }   // co otworzyć po stuknięciu powiadomienia
    // 🖼📎 zdjęcia i pliki od dodanych kontaktów (do 2 GB) od razu w rozmowie (zgoda: dodanie kontaktu kodem); wyłącznik w 🎨
    var autoImages: Boolean
        get() = prefs.getBoolean("autoimg", true)
        set(v) { prefs.edit().putBoolean("autoimg", v).apply() }
    val mediaDir get() = java.io.File(ctx.filesDir, "komunikator").also { it.mkdirs() }
    fun isImage(name: String) = name.substringAfterLast('.', "").lowercase() in setOf("jpg", "jpeg", "png", "gif", "bmp", "webp")

    // ♿ ułatwienia (wzrok i słuch): duże litery, nowe wiadomości czytane na głos, błysk lampy i mocna wibracja przy wiadomości i dzwonku
    var big: Boolean get() = prefs.getBoolean("duze", false); set(v) { prefs.edit().putBoolean("duze", v).remove("litery").apply() }
    var textScale: Float get() = prefs.getFloat("litery", if (big) 1.3f else 1f); set(v) { prefs.edit().putFloat("litery", v).putBoolean("duze", v >= 1.3f).apply() }   // 🔠 wielkość liter w rozmowach (nazwy kontaktów - stałe)
    var readNew: Boolean get() = prefs.getBoolean("czytaj-nowe", false); set(v) { prefs.edit().putBoolean("czytaj-nowe", v).apply() }
    var flashAlert: Boolean get() = prefs.getBoolean("blysk", false); set(v) { prefs.edit().putBoolean("blysk", v).apply() }
    var blindVibe: Boolean get() = prefs.getBoolean("wibracje-niewidomy", false); set(v) { prefs.edit().putBoolean("wibracje-niewidomy", v).apply() }   // 👁 wibracje bez błysku
    private var ttsNew: android.speech.tts.TextToSpeech? = null
    private fun sayNew(c: Contact) {
        if (!readNew) return
        val m = synchronized(this) { chat(c.id).lastOrNull { !it.mine } } ?: return
        // „Michał przesyła wiadomość.” – krótka przerwa – treść (plik: „przesyła plik”)
        val who = spokenName(c.name) + if (m.file) (if (pl) " przesyła plik." else " sends a file.") else (if (pl) " przesyła wiadomość." else " sends a message.")
        val say = { e: android.speech.tts.TextToSpeech -> val q = android.speech.tts.TextToSpeech.QUEUE_ADD
            e.speak(who, q, null, "nowa-kto"); e.playSilentUtterance(700, q, "nowa-przerwa"); e.speak(m.text, q, null, "nowa") }
        main.post { ttsNew?.let(say) ?: run { ttsNew = android.speech.tts.TextToSpeech(ctx) { st -> if (st == android.speech.tts.TextToSpeech.SUCCESS) ttsNew?.let { it.language = Locale.getDefault(); say(it) } } } }
    }
    // 💡 błysk lampy aparatu i mocna wibracja (dla słabosłyszących) - dzwonek: dopóki dzwoni (najwyżej 40 s), wiadomość: 2 błyski
    fun alertFlash(c: Contact?, call: Boolean) {
        if (!flashAlert && !blindVibe) return
        Thread {
            runCatching { val v = ctx.getSystemService(android.os.Vibrator::class.java); v?.vibrate(android.os.VibrationEffect.createWaveform(if (call) longArrayOf(0, 600, 300, 600, 300, 600) else longArrayOf(0, 250, 200, 250), -1)) }   // wiadomość: 2 krótkie, dzwonek: 3 długie
            if (flashAlert) runCatching {
                val cm = ctx.getSystemService(android.hardware.camera2.CameraManager::class.java) ?: return@runCatching
                val id = cm.cameraIdList.firstOrNull { cm.getCameraCharacteristics(it).get(android.hardware.camera2.CameraCharacteristics.FLASH_INFO_AVAILABLE) == true } ?: return@runCatching
                val until = System.currentTimeMillis() + 40000
                do { repeat(if (call) 3 else 2) { cm.setTorchMode(id, true); Thread.sleep(150); cm.setTorchMode(id, false); Thread.sleep(200) }; if (call) Thread.sleep(900) }
                while (call && c != null && ringing?.first == c.id && System.currentTimeMillis() < until)
            }
        }.start()
    }

    var theme: String
        get() = prefs.getString("motyw", "auto") ?: "auto"
        set(v) { prefs.edit().putString("motyw", v).apply() }
    var voiceSpeed: Float   // ⏩ szybkość odtwarzania głosówek (1 / 1,5 / 2)
        get() = prefs.getFloat("glos-x", 1f)
        set(v) { prefs.edit().putFloat("glos-x", v).apply() }
    var lock: Boolean   // 🔒 komunikator otwierany odciskiem palca / PIN-em telefonu
        get() = prefs.getBoolean("blokada", false)
        set(v) { prefs.edit().putBoolean("blokada", v).apply() }
    val hwKeys: List<JSONObject> get() = Klucz.keys(prefs)   // 🔑 klucze sprzętowe (wspólne z Velivo w tej aplikacji)
    fun hwKeySetup(a: Activity) = Klucz.setup(a, prefs) { lock = true }
    fun hwUnlock(a: Activity, done: (Boolean) -> Unit) = Klucz.unlock(a, prefs, done)
    var background: Boolean
        get() = prefs.getBoolean("tlo", true)
        set(v) { prefs.edit().putBoolean("tlo", v).apply() }

    // 💬 powiadomienie wyraźnie z komunikatora: ikona Komunikatora Velivo, podpis „Komunikator Velivo”, fioletowy kolor
    // ikona „V” Velivo na pasku (zamiast ogólnego dymka) - od razu widać, że to komunikator Velivo
    private val statIcon get() = ctx.resources.getIdentifier("ic_stat_velivo", "drawable", ctx.packageName).takeIf { it != 0 } ?: android.R.drawable.stat_notify_chat
    private fun Notification.Builder.brand(): Notification.Builder = apply {
        val ic = ctx.resources.getIdentifier("ic_komunikator", "mipmap", ctx.packageName)
        if (ic != 0) setLargeIcon(android.graphics.drawable.Icon.createWithResource(ctx, ic))
        setSubText(if (pl) "Komunikator Velivo" else "Velivo Messenger"); setColor(Color.rgb(0x8B, 0x5C, 0xF6))
    }
    fun channelsReady() { ctx.getSystemService(NotificationManager::class.java)?.let { channels(it) } }
    private fun channels(nm: NotificationManager) {
        val pl = Locale.getDefault().language == "pl"
        // jak w WhatsApp: wiadomość wyskakuje na górze ekranu (bez przeciągania w dół), dźwięk i wibracja; nowy kanał - stary mógł zostać wyciszony
        if (nm.getNotificationChannel(MSG_CH) == null) {
            val old = nm.getNotificationChannel("wiadomosci")
            nm.createNotificationChannel(NotificationChannel(MSG_CH, if (pl) "Wiadomości" else "Messages", NotificationManager.IMPORTANCE_HIGH).apply {
                enableVibration(true); vibrationPattern = longArrayOf(0, 250, 150, 250); enableLights(true); lightColor = Color.rgb(0x8B, 0x5C, 0xF6)
                setShowBadge(true); lockscreenVisibility = Notification.VISIBILITY_PUBLIC
                old?.sound?.let { setSound(it, old.audioAttributes) }   // dźwięk wybrany wcześniej zostaje
            })
            if (old != null) nm.deleteNotificationChannel("wiadomosci")
        }
        // 🔢 licznik na ikonie tylko z wiadomości - nie ze stałego powiadomienia w tle ani informacji
        nm.createNotificationChannel(NotificationChannel("informacje", if (pl) "Informacje" else "Information", NotificationManager.IMPORTANCE_LOW).apply { setShowBadge(false) })
        nm.createNotificationChannel(NotificationChannel("nasluch", if (pl) "Komunikator w tle" else "Messenger in background", NotificationManager.IMPORTANCE_MIN).apply { setShowBadge(false) })
    }

    fun notifyMessage(c: Contact, quiet: Boolean = false) {
        if (!quiet && !muted(c.id)) { sayNew(c); alertFlash(c, false) }   // ♿ czytanie na głos / błysk - gdy włączone
        if (chatOpen == c.id) { if (!quiet) chatSound(); sendRead(c); return }
        if (muted(c.id)) return   // 🔕 wyciszona rozmowa - tylko licznik w rozmowie
        val nm = ctx.getSystemService(NotificationManager::class.java) ?: return
        channels(nm)
        // jak w innych komunikatorach: ostatnie wiadomości w powiadomieniu, odpowiedź i „przeczytane” bez otwierania Velivo
        val pl = Locale.getDefault().language == "pl"
        val last = synchronized(this) { chat(c.id).takeLast(6) }
        val me = android.app.Person.Builder().setName(if (pl) "Ty" else "You").build()
        // zdjęcie profilowe nadawcy przy wiadomości (jak w WhatsApp)
        val faceBmp = runCatching { photo(c.id)?.let { android.graphics.BitmapFactory.decodeFile(it.path) } }.getOrNull()
        val face = faceBmp?.let { android.graphics.drawable.Icon.createWithBitmap(it) }
        val them = android.app.Person.Builder().setName(c.name).setKey(c.id).apply { if (face != null) setIcon(face) }.build()
        // jasno: „💬 Nowa wiadomość od …” nad treścią
        val st = Notification.MessagingStyle(me).setConversationTitle("Velivo · " + c.name).setGroupConversation(true)
        last.forEach { st.addMessage(Notification.MessagingStyle.Message(it.text, it.ts, if (it.mine) null else them)) }
        val n = unread(c.id)
        val pi = PendingIntent.getActivity(ctx, c.id.hashCode(), openIntent(c.id), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        fun act(what: String) = Intent(ctx, KomunikatorAkcja::class.java).setAction(what).putExtra("id", c.id).setPackage(ctx.packageName)
        val replyPi = PendingIntent.getBroadcast(ctx, c.id.hashCode() + 1, act(KomunikatorAkcja.REPLY), PendingIntent.FLAG_MUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val readPi = PendingIntent.getBroadcast(ctx, c.id.hashCode() + 2, act(KomunikatorAkcja.READ), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val reply = Notification.Action.Builder(android.graphics.drawable.Icon.createWithResource(ctx, android.R.drawable.ic_menu_send), if (pl) "Odpowiedz" else "Reply", replyPi)
            .addRemoteInput(android.app.RemoteInput.Builder(KomunikatorAkcja.TEXT).setLabel(if (pl) "Wiadomość" else "Message").build())
            .setSemanticAction(Notification.Action.SEMANTIC_ACTION_REPLY).setAllowGeneratedReplies(false).build()
        val read = Notification.Action.Builder(android.graphics.drawable.Icon.createWithResource(ctx, android.R.drawable.ic_menu_view), if (pl) "Przeczytane" else "Mark as read", readPi)
            .setSemanticAction(Notification.Action.SEMANTIC_ACTION_MARK_AS_READ).build()
        runCatching {
            val nb = Notification.Builder(ctx, MSG_CH).setSmallIcon(statIcon).brand()
                .setContentTitle("Velivo · " + c.name).setContentText(last.lastOrNull()?.text ?: "")
                .setStyle(st).setNumber(n).setCategory(Notification.CATEGORY_MESSAGE).setVisibility(Notification.VISIBILITY_PUBLIC).setContentIntent(pi).setAutoCancel(true)
                .setOnlyAlertOnce(quiet).addAction(Notification.Action.Builder(null, if (pl) "📖 Otwórz" else "📖 Open", pi).build()).addAction(reply).addAction(read).setShowWhen(true)
            if (!bubblesOff) bubbleOn(nb, c, them, faceBmp, false)   // 💬 przycisk „dymek” w powiadomieniu (Android 11+), a gdy bąbelek już jest - wiadomość w nim
            nm.notify(c.id.hashCode(), nb.build())
        }
    }
    // 💬 bąbelki rozmów (jak Messenger): Android 11+ - rozmowa w okrągłym dymku nad innymi aplikacjami; wymaga długotrwałego skrótu rozmowy z osobą
    var bubbleIntent: ((String) -> Intent)? = null   // okno bąbelka - tylko aplikacja Komunikator (przeglądarka i klawiatura go nie mają)
    private fun bubbleOn(nb: Notification.Builder, c: Contact, them: android.app.Person, bmp: android.graphics.Bitmap?, expand: Boolean): Boolean {
        val bi = bubbleIntent ?: return false
        if (android.os.Build.VERSION.SDK_INT < 30) return false
        return runCatching {
            val sm = ctx.getSystemService(android.content.pm.ShortcutManager::class.java) ?: return@runCatching false
            val icon = android.graphics.drawable.Icon.createWithAdaptiveBitmap(bubbleFace(c, bmp))
            sm.pushDynamicShortcut(android.content.pm.ShortcutInfo.Builder(ctx, "czat-" + c.id).setLongLived(true).setShortLabel(c.name.take(24).ifEmpty { "Velivo" })
                .setPerson(them).setIcon(icon).setIntent(openIntent(c.id).setAction(Intent.ACTION_VIEW)).build())
            val pi = PendingIntent.getActivity(ctx, c.id.hashCode() + 3, bi(c.id), PendingIntent.FLAG_MUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
            nb.setShortcutId("czat-" + c.id).setBubbleMetadata(Notification.BubbleMetadata.Builder(pi, icon).setDesiredHeight(640)
                .setAutoExpandBubble(expand).setSuppressNotification(expand).build())
            true
        }.getOrDefault(false)
    }
    private fun bubbleFace(c: Contact, bmp: android.graphics.Bitmap?): android.graphics.Bitmap {
        val n = 216; val out = android.graphics.Bitmap.createBitmap(n, n, android.graphics.Bitmap.Config.ARGB_8888); val cv = android.graphics.Canvas(out)
        val cols = intArrayOf(0xFF7C3AED.toInt(), 0xFF2563EB.toInt(), 0xFF059669.toInt(), 0xFFD97706.toInt(), 0xFFDB2777.toInt(), 0xFF0891B2.toInt())
        cv.drawColor(cols[Math.floorMod(c.id.hashCode(), cols.size)])
        if (bmp != null) {
            val side = minOf(bmp.width, bmp.height); val src = android.graphics.Rect((bmp.width - side) / 2, (bmp.height - side) / 2, (bmp.width + side) / 2, (bmp.height + side) / 2)
            cv.drawBitmap(bmp, src, android.graphics.Rect(0, 0, n, n), android.graphics.Paint(android.graphics.Paint.FILTER_BITMAP_FLAG))
        } else {
            val p = android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG).apply { color = Color.WHITE; textSize = n * 0.36f; textAlign = android.graphics.Paint.Align.CENTER; isFakeBoldText = true }
            cv.drawText(c.name.trim().take(1).uppercase().ifEmpty { "V" }, n / 2f, n / 2f - (p.descent() + p.ascent()) / 2, p)
        }
        return out
    }
    // 💬 z menu rozmowy: bąbelek od razu na ekranie; "" = gotowe, inaczej powód (bąbelki wyłączone w ustawieniach telefonu)
    fun showBubble(c: Contact): String {
        if (android.os.Build.VERSION.SDK_INT < 30) return "android"
        val nm = ctx.getSystemService(NotificationManager::class.java) ?: return "android"
        val allowed = if (android.os.Build.VERSION.SDK_INT >= 31) nm.bubblePreference == NotificationManager.BUBBLE_PREFERENCE_ALL else @Suppress("DEPRECATION") nm.areBubblesAllowed()
        if (!allowed) return "ustawienia"
        val pl = Locale.getDefault().language == "pl"
        // osobny cichy kanał - samo otwarcie dymka nie dzwoni ani nie wibruje (Notification.Builder nie ma setSilent)
        if (nm.getNotificationChannel("babelki") == null) nm.createNotificationChannel(NotificationChannel("babelki", if (pl) "Bąbelki rozmów" else "Chat bubbles", NotificationManager.IMPORTANCE_HIGH).apply {
            setSound(null, null); enableVibration(false); setShowBadge(false); setAllowBubbles(true) })
        val faceBmp = runCatching { photo(c.id)?.let { android.graphics.BitmapFactory.decodeFile(it.path) } }.getOrNull()
        val them = android.app.Person.Builder().setName(c.name).setKey(c.id).apply { if (faceBmp != null) setIcon(android.graphics.drawable.Icon.createWithBitmap(faceBmp)) }.build()
        val me = android.app.Person.Builder().setName(if (pl) "Ty" else "You").build()
        val st = Notification.MessagingStyle(me).setConversationTitle("Velivo · " + c.name)
        synchronized(this) { chat(c.id).takeLast(3) }.forEach { st.addMessage(Notification.MessagingStyle.Message(it.text, it.ts, if (it.mine) null else them)) }
        if (st.messages.isEmpty()) st.addMessage(Notification.MessagingStyle.Message("💬", System.currentTimeMillis(), them))
        val pi = PendingIntent.getActivity(ctx, c.id.hashCode(), openIntent(c.id), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val nb = Notification.Builder(ctx, "babelki").setSmallIcon(statIcon).setContentTitle("Velivo · " + c.name).setStyle(st)
            .setCategory(Notification.CATEGORY_MESSAGE).setContentIntent(pi).setOnlyAlertOnce(true)
        if (!bubbleOn(nb, c, them, faceBmp, true)) return "android"
        return runCatching { nm.notify(c.id.hashCode(), nb.build()); "" }.getOrDefault("android")
    }

    // rozmowa na ekranie: bez powiadomienia, tylko krótki dźwięk (jak w innych komunikatorach); wyciszony telefon - cisza
    private fun chatSound() = runCatching {
        val am = ctx.getSystemService(android.media.AudioManager::class.java)
        if (am?.ringerMode != android.media.AudioManager.RINGER_MODE_NORMAL) return@runCatching
        // 🔔 dźwięk wybrany dla wiadomości Velivo (ustawienia powiadomień), inaczej domyślny
        val snd = ctx.getSystemService(NotificationManager::class.java)?.getNotificationChannel(MSG_CH)?.sound ?: android.media.RingtoneManager.getDefaultUri(android.media.RingtoneManager.TYPE_NOTIFICATION)
        android.media.RingtoneManager.getRingtone(ctx, snd)?.play()
    }

    // 📶 w domowym Wi-Fi jest urządzenie z Velivo spoza kontaktów - powiadomienie raz na dobę (do wyłączenia)
    private fun notifyNewDevice(id: String, dev: String) {
        if (!prefs.getBoolean("powiadom-nowe", true)) return
        val now = System.currentTimeMillis(); if (now - prefs.getLong("nowe-urz-$id", 0) < 86400000) return
        prefs.edit().putLong("nowe-urz-$id", now).apply()
        val nm = ctx.getSystemService(NotificationManager::class.java) ?: return
        channels(nm)
        val pl = Locale.getDefault().language == "pl"
        val pi = PendingIntent.getActivity(ctx, 78, openIntent(null), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val off = PendingIntent.getBroadcast(ctx, 79, Intent(ctx, KomunikatorAkcja::class.java).setAction(KomunikatorAkcja.NEW_OFF).setPackage(ctx.packageName), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        runCatching {
            nm.notify("nowe-urz".hashCode(), Notification.Builder(ctx, "informacje")   // cichy kanał - bez dźwięku i budzenia ekranu.setSmallIcon(statIcon)
                .setContentTitle(if (pl) "📶 Velivo w tej sieci" else "📶 Velivo on this network")
                .setContentText(if (pl) "„${dev.ifEmpty { "Urządzenie" }}” – stuknij, by dodać do komunikatora" else "“${dev.ifEmpty { "Device" }}” – tap to add to the messenger")
                .setContentIntent(pi).setAutoCancel(true).setOnlyAlertOnce(true)
                .addAction(Notification.Action.Builder(null, if (pl) "Nie pokazuj" else "Don't show", off).build()).build())
        }
    }
    var newDeviceNotifications: Boolean
        get() = prefs.getBoolean("powiadom-nowe", true)
        set(v) { prefs.edit().putBoolean("powiadom-nowe", v).apply() }

    private fun notifyPair(dev: String) {
        val nm = ctx.getSystemService(NotificationManager::class.java) ?: return
        channels(nm)
        val pl = Locale.getDefault().language == "pl"
        val pi = PendingIntent.getActivity(ctx, 77, openIntent(null), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        runCatching {
            nm.notify("para".hashCode(), Notification.Builder(ctx, MSG_CH).setSmallIcon(statIcon)
                .setContentTitle(if (pl) "💬 Prośba o kontakt" else "💬 Contact request").setContentText(if (pl) "„$dev” chce dodać Cię do komunikatora – stuknij, by przyjąć" else "“$dev” wants to add you – tap to accept")
                .setCategory(Notification.CATEGORY_MESSAGE).setContentIntent(pi).setAutoCancel(true).build())
        }
    }

    fun bubbleShown(id: String): Boolean = android.os.Build.VERSION.SDK_INT >= 29 && runCatching { ctx.getSystemService(NotificationManager::class.java)?.activeNotifications?.any { it.id == id.hashCode() && (it.notification.flags and Notification.FLAG_BUBBLE) != 0 } == true }.getOrDefault(false)   // 🫧 czy ta rozmowa ma bąbelek na ekranie
    fun closeBubble(id: String) { runCatching { ctx.getSystemService(NotificationManager::class.java)?.cancel(id.hashCode()) } }   // 🫧 bąbelek znika razem z powiadomieniem rozmowy
    fun closeBubbles() { val nm = ctx.getSystemService(NotificationManager::class.java) ?: return; synchronized(this) { contacts.toList() }.forEach { runCatching { nm.cancel(it.id.hashCode()) } } }   // 🫧 wyłączenie bąbelków - otwarte znikają razem z powiadomieniami rozmów
    fun clearNotification(id: String) {
        val nm = ctx.getSystemService(NotificationManager::class.java) ?: return
        // 🫧 skasowanie powiadomienia zabiera też jego dymek - otwarta rozmowa w bąbelku znikała; bąbelek zostaje, aż sam go zamkniesz
        if (android.os.Build.VERSION.SDK_INT >= 30 && runCatching { nm.activeNotifications.any { it.id == id.hashCode() && (it.notification.flags and Notification.FLAG_BUBBLE) != 0 } }.getOrDefault(false)) return
        nm.cancel(id.hashCode())
    }

    fun listenNotification(): Notification {
        val nm = ctx.getSystemService(NotificationManager::class.java); if (nm != null) channels(nm)
        val pl = Locale.getDefault().language == "pl"
        val pi = PendingIntent.getActivity(ctx, 1, openIntent(null), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        return Notification.Builder(ctx, "nasluch").setSmallIcon(statIcon)
            .setContentTitle(if (pl) "Komunikator Velivo" else "Velivo messenger")
            .setContentText(if (pl) "Czeka na wiadomości" else "Waiting for messages")
            .setContentIntent(pi).setOngoing(true).build()
    }

    // 🟢 w sieci: kontakt odezwał się w ostatnich 95 s (każde Velivo z komunikatorem ogłasza się co minutę, okno komunikatora pyta co 30 s)
    private val lastSeen = java.util.concurrent.ConcurrentHashMap<String, Long>()
    fun online(id: String) = System.currentTimeMillis() - (lastSeen[id] ?: 0L) < 95000
    // „ostatnio w sieci” (jak w innych komunikatorach) - zostaje także po pożegnaniu
    private val seenAt = java.util.concurrent.ConcurrentHashMap<String, Long>()
    fun lastSeenAt(id: String): Long? = seenAt[id] ?: prefs.getLong("seen-$id", 0L).takeIf { it > 0L }   // zapisane - zostaje po ponownym uruchomieniu
    private fun markSeen(id: String) { val now = System.currentTimeMillis(); val old = seenAt.put(id, now); if (old == null || now - old > 60000L) prefs.edit().putLong("seen-$id", now).apply() }

    // wychodzimy z sieci (Velivo zamknięte bez odbioru w tle) - kontakty od razu widzą „poza siecią”
    fun bye() = Thread { repeat(2) { sendUdp(packet("p2p-bye"), null); Thread.sleep(150) } }.start()
    private var shownOnline = emptySet<String>()

    // niedoręczone (…) - ponownie, gdy kontakt odezwie się w sieci, i co minutę
    private fun resend(c: Contact) {
        val pending = synchronized(this) { chat(c.id).filter { it.mine && !it.ok && !it.file && System.currentTimeMillis() - it.ts < 7L * 86400000 } }
        pending.forEach { deliver(c, it) }
        // 📎 pliki, które czekały na odbiorcę - gdy jest w sieci
        if (online(c.id)) synchronized(this) { chat(c.id).filter { it.mine && !it.ok && it.file && it.path?.let { p -> java.io.File(p).name.startsWith("wyslane-${it.mid}-") } == true } }.forEach { m ->
            if (!inFlight.add(m.mid)) return@forEach
            Thread {
                runCatching {
                    val f = java.io.File(m.path!!); val target = if (viaInternet(c.id)) InetAddress.getLoopbackAddress() else runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull() ?: InetAddress.getLoopbackAddress()
                    sendFile(target, f.name.removePrefix("wyslane-${m.mid}-"), f.length(), { f.inputStream() }, {}, c, m)
                }
                inFlight.remove(m.mid)
            }.start()
        }
    }
    private val resender = Thread {
        while (true) runCatching {
            Thread.sleep(60000)
            val list = synchronized(this) { contacts.toList() }
            if ((udpOut != null || udp != null) && list.isNotEmpty()) { sendUdp(packet("p2p-here"), null); list.forEach { resend(it) } }
            pollAsks()   // 🔗 moje prośby z linku - czy ktoś już odpowiedział
            val now = list.filter { online(it.id) }.map { it.id }.toSet()
            if (now != shownOnline) { shownOnline = now; main.post { onChange() } }
        }
    }.apply { isDaemon = true }

    companion object {
        const val MSG_CH = "wiadomosci2"   // kanał wiadomości (wyskakujące, z dźwiękiem i wibracją)
        @Volatile private var one: Komunikator? = null
        // jeden w aplikacji - okna i usługa w tle widzą te same rozmowy
        fun get(ctx: Context, deviceName: () -> String): Komunikator = one ?: synchronized(this) {
            one ?: Komunikator(ctx.applicationContext, deviceName).also { catchCrashes(ctx.applicationContext); one = it; it.resender.start(); it.upLoop.start() }
        }
        // 🐞 awaria w dowolnym wątku (okno, usługa w tle, sieć) - zapis do blad.txt; raport przy następnym otwarciu
        private fun catchCrashes(ctx: Context) {
            val prev = Thread.getDefaultUncaughtExceptionHandler()
            Thread.setDefaultUncaughtExceptionHandler { t, e ->
                runCatching { java.io.File(ctx.filesDir, "blad.txt").writeText(crashHeader(ctx) + "awaria (" + t.name + ")\n" + android.util.Log.getStackTraceString(e).lines().take(40).joinToString("\n")) }
                prev?.uncaughtException(t, e)
            }
        }
        fun crashHeader(ctx: Context) = ctx.packageName + " " + runCatching { ctx.packageManager.getPackageInfo(ctx.packageName, 0).versionName }.getOrDefault("?") + ", Android " + Build.VERSION.RELEASE + ", " + Build.MANUFACTURER + " " + Build.MODEL + "\n"
        // 💬 własny port komunikatora w sieci domowej (osobna aplikacja Komunikator); 41919 - dom (synchronizacja) i starsze Velivo
        const val PORT = 41918; const val OLD_PORT = 41919
        const val APP = "pl.velivo.komunikator"
        const val REQ_PHOTO = 4733   // 📷 zdjęcie z aparatu - wynik: okno.cameraResult
        const val REQ_SCREEN = 4735   // 🖥 zgoda na pokazanie ekranu w rozmowie - wynik: okno.screenResult
        const val REQ_BACKUP = 4734   // 💾 miejsce na kopię (telefon, Google Drive…) - wynik: okno.backupResult
        // jeden komunikator w telefonie: aplikacja Komunikator Velivo, bez niej przeglądarka Velivo, bez obu - klawiatura
        fun owner(ctx: Context): String = listOf(APP, KomunikatorUsluga.BROWSER).firstOrNull { p -> p == ctx.packageName || runCatching { ctx.packageManager.getPackageInfo(p, 0) }.isSuccess } ?: ctx.packageName
        const val CHUNK = 1 shl 20
        const val MAX_TEXT = 4000
        const val CALL = "\u0001velivo-rozmowa\n"
        // w domu: pośrednik widziany w Wi-Fi w ostatnich 10 min (wyjście z domu wykrywa zmiana adresu sieci - od razu);
        // krócej - telefon w domu przeskakiwał co kilka minut na internet i z powrotem (dziennik pośrednika)
        const val HOME_MS = 600000L
        const val GROUP = "\u0001velivo-grupa\n"
        const val CARD = "\u0001velivo-kontakt\n"
        const val REKEY = "\u0001velivo-klucz\n"
        const val DEL = "\u0001velivo-usun\n"
        const val CLIP = "\u0001velivo-schowek\n"; const val EDIT = "\u0001velivo-edycja\n"; const val REACT = "\u0001velivo-reakcja\n"; const val PHOTO = "\u0001velivo-zdjecie\n"; const val TIMER = "\u0001velivo-znikanie\n"
        const val WIPE = "\u0001velivo-usun-mnie\n"   // 🗑 usuń moje dane z serwera
        const val FIND = "\u0001velivo-szukaj\n"   // 🔎 szukanie konta po numerze na moich serwerach
        const val ADDR = "\u0001velivo-adres\n"; const val ASK = "\u0001velivo-prosba\n"; const val ASKOK = "\u0001velivo-prosba-ok\n"
        fun b64(b: ByteArray): String = Base64.encodeToString(b, Base64.NO_WRAP)
        fun unb64(s: String): ByteArray = runCatching { Base64.decode(s, Base64.DEFAULT) }.getOrDefault(ByteArray(0))
        fun hex(b: ByteArray) = b.joinToString("") { "%02X".format(it) }
        fun clean(s: String) = s.filter { !it.isISOControl() }.trim().take(64)
        fun hmac(key: ByteArray, data: ByteArray): ByteArray = Mac.getInstance("HmacSHA256").apply { init(SecretKeySpec(key, "HmacSHA256")) }.doFinal(data)
        fun int4(n: Int) = byteArrayOf(n.toByte(), (n shr 8).toByte(), (n shr 16).toByte(), (n shr 24).toByte())
        fun readInt4(inp: DataInputStream): Int { val b = ByteArray(4).also { inp.readFully(it) }; return (b[0].toInt() and 0xff) or ((b[1].toInt() and 0xff) shl 8) or ((b[2].toInt() and 0xff) shl 16) or ((b[3].toInt() and 0xff) shl 24) }
        // 6 cyfr "123 456" z klucza - ten sam na obu urządzeniach tylko, gdy nikt się nie podszył
        fun code(key: ByteArray): String {
            val d = MessageDigest.getInstance("SHA-256").digest(key + "kod".toByteArray())
            val n = ((d[0].toLong() and 0xff) shl 24 or ((d[1].toLong() and 0xff) shl 16) or ((d[2].toLong() and 0xff) shl 8) or (d[3].toLong() and 0xff)) % 1_000_000
            return String.format(Locale.ROOT, "%03d %03d", n / 1000, n % 1000)
        }
    }
}

// Okna komunikatora (wspólne dla przeglądarki i klawiatury): kontakty, rozmowa, dodawanie kontaktu, pliki.
// pickFiles - wybór plików przez aplikację (wynik w onActivityResult); open/size - odczyt wybranego pliku.
class KomunikatorOkno(private val a: Activity, private val k: Komunikator, private val pickFiles: () -> Unit) {
    // okienka zawsze z pełnym, ciemnym tłem Velivo - na części telefonów (nakładki producenta) tło z motywu wychodziło przezroczyste i tekst nakładał się na rozmowę
    // Napisy zawsze jawnie białe i duże: nakładki producentów (Xiaomi, Oppo) i jasny motyw przeglądarki dawały czarny tekst na ciemnym tle - opcji nie było widać
    private inner class Dlg : AlertDialog.Builder(a, android.R.style.Theme_Material_Dialog_Alert) {
        override fun show(): AlertDialog = super.show().also { d ->
            d.window?.setBackgroundDrawable(android.graphics.drawable.InsetDrawable(GradientDrawable().apply { setColor(Color.rgb(0x1E, 0x18, 0x38)); cornerRadius = px(18).toFloat(); setStroke(px(1), Color.argb(0x90, 0x8B, 0x5C, 0xF6)) }, px(16)))
            // ✕ w prawym górnym rogu każdego okienka (jak w Windows)
            (d.window?.decorView as? android.widget.FrameLayout)?.addView(TextView(a).apply {
                text = "✕"; textSize = 22f; setTextColor(Color.WHITE); gravity = Gravity.CENTER; contentDescription = t("Zamknij", "Close"); tooltipText = contentDescription
                background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.argb(0x50, 0x8B, 0x5C, 0xF6)) }; setOnClickListener { d.dismiss() }
            }, android.widget.FrameLayout.LayoutParams(px(40), px(40), Gravity.TOP or Gravity.END).apply { topMargin = px(24); rightMargin = px(24) })
            fun white(v: View?) { (v as? TextView)?.let { it.setTextColor(Color.WHITE); if (it is android.widget.CheckedTextView) it.checkMarkTintList = android.content.res.ColorStateList.valueOf(Color.rgb(0x06, 0xB6, 0xD4)) } }
            white(d.findViewById(a.resources.getIdentifier("alertTitle", "id", "android")))
            d.findViewById<TextView>(android.R.id.message)?.apply { setTextColor(Color.WHITE); textSize = 17f }
            for (b in listOf(AlertDialog.BUTTON_POSITIVE, AlertDialog.BUTTON_NEGATIVE, AlertDialog.BUTTON_NEUTRAL)) d.getButton(b)?.apply { setTextColor(Color.rgb(0x22, 0xD3, 0xEE)); textSize = 16f }
            // okienko na szerokość ekranu (mniej zawijania), wysokość według zawartości
            val dm = a.resources.displayMetrics
            d.window?.setLayout(minOf(dm.widthPixels - px(16), px(560)), android.view.WindowManager.LayoutParams.WRAP_CONTENT)
            d.listView?.let { lv ->   // pozycje listy: biały tekst, większe, łatwe do trafienia palcem
                // każda opcja osobnym kafelkiem; „Tytuł: opis” - tytuł pogrubiony, opis niżej, mniejszy (długie opcje były jednym ciągiem tekstu)
                // rząd dopasowany tak, by cała lista mieściła się bez przewijania (najmniej 44 dp - wygodne trafienie palcem)
                val n = maxOf(1, lv.adapter?.count ?: 1)
                val rowDp = ((dm.heightPixels / dm.density * 0.85f - 150f) / n - 6f).coerceIn(44f, 56f); val tight = rowDp < 52f
                lv.divider = android.graphics.drawable.ColorDrawable(Color.TRANSPARENT); lv.dividerHeight = px(if (tight) 4 else 8); lv.setPadding(px(12), px(4), px(12), px(4)); lv.clipToPadding = false
                fun row(v: View?) { white(v); (v as? TextView)?.apply {
                    textSize = if (tight) 16f else 18f; minHeight = (rowDp * dm.density).toInt(); setPadding(px(14), px(if (tight) 6 else 10), px(14), px(if (tight) 6 else 10))
                    background = GradientDrawable().apply { setColor(Color.argb(0x40, 0x8B, 0x5C, 0xF6)); cornerRadius = px(12).toFloat() }
                    val s0 = text?.toString().orEmpty(); val c = s0.indexOf(": ")
                    if (c in 2..60 && s0.length > c + 12 && text !is android.text.Spanned) text = android.text.SpannableStringBuilder(s0.substring(0, c)).apply {
                        setSpan(android.text.style.StyleSpan(android.graphics.Typeface.BOLD), 0, length, 0); append("\n"); val st = length; append(s0.substring(c + 2))
                        setSpan(android.text.style.RelativeSizeSpan(0.8f), st, length, 0); setSpan(android.text.style.ForegroundColorSpan(Color.argb(0xC8, 255, 255, 255)), st, length, 0) }
                } }
                // kafelki stylowane już przy mierzeniu listy (adapter-nakładka) - wcześniej lista mierzyła małe wiersze, a po powiększeniu przewijała się, choć wszystko mieściło się na ekranie
                lv.adapter?.let { org -> if (org !is android.widget.BaseAdapter || org.javaClass.name.startsWith("android.")) {
                    val chk = lv.checkedItemPositions?.clone()
                    lv.adapter = object : android.widget.BaseAdapter() {
                        override fun getCount() = org.count; override fun getItem(p: Int): Any? = org.getItem(p); override fun getItemId(p: Int) = org.getItemId(p)
                        override fun hasStableIds() = org.hasStableIds(); override fun getViewTypeCount() = org.viewTypeCount; override fun getItemViewType(p: Int) = org.getItemViewType(p)
                        override fun isEnabled(p: Int) = org.isEnabled(p); override fun areAllItemsEnabled() = org.areAllItemsEnabled()
                        override fun getView(p: Int, v: View?, g: android.view.ViewGroup?): View = org.getView(p, v, g).also { row(it) }
                    }
                    chk?.let { for (i in 0 until it.size()) lv.setItemChecked(it.keyAt(i), it.valueAt(i)) }
                } }
                for (i in 0 until lv.childCount) row(lv.getChildAt(i))
            }
        }
    }
    private val pl = Locale.getDefault().language == "pl"
    private fun t(p: String, e: String) = if (pl) p else e
    private val dp = a.resources.displayMetrics.density
    private fun px(v: Int) = (v * dp).toInt()
    private var chatWith: String? = null
    private var chatRefresh: (() -> Unit)? = null
    private var cardOpen = false
    private fun cards() {
        if (cardOpen || a.isFinishing) return
        k.nextAsk()?.let { name ->   // 🔗 prośba z mojego adresu
            cardOpen = true
            Dlg().setTitle("👤 " + t("Prośba o kontakt", "Contact request"))
                .setMessage(t("$name chce się z Tobą kontaktować przez Velivo (z Twojego adresu).\n\nDodać? Dostanie tylko komunikator – bez Twojej sieci domowej.", "$name wants to contact you via Velivo (from your address).\n\nAdd? They get the messenger only – not your home network."))
                .setPositiveButton(t("Dodaj", "Add")) { _, _ -> Thread { k.answerAsk(true) }.start() }.setNegativeButton(t("Odrzuć", "Decline")) { _, _ -> Thread { k.answerAsk(false) }.start() }
                .setOnDismissListener { cardOpen = false; a.window.decorView.postDelayed({ cards() }, 300) }.show()
            return
        }
        val (who, name) = k.nextCard() ?: return
        cardOpen = true
        Dlg().setTitle("👤 " + t("Prośba o kontakt", "Contact request"))
            .setMessage(t("$who poleca Ci: $name.\n\nDodać do komunikatora? Będziecie mogli pisać i dzwonić także przez internet.", "$who recommends: $name.\n\nAdd to the messenger? You will be able to message and call also over the internet."))
            .setPositiveButton(t("Dodaj", "Add")) { _, _ -> k.answerCard(true) }.setNegativeButton(t("Odrzuć", "Decline")) { _, _ -> k.answerCard(false) }
            .setOnDismissListener { cardOpen = false; a.window.decorView.post { cards() } }.show()
    }

    init {
        k.onCall = { c, o -> onCall(c, o) }
        k.askPair = { dev, code, accept ->
            Dlg().setTitle("💬 " + t("Nowy kontakt", "New contact"))
                .setMessage(t("„$dev” chce dodać Cię do komunikatora Velivo.\n\nKod: $code\n\nPrzyjmij tylko, gdy na drugim urządzeniu jest ten sam kod.",
                    "“$dev” wants to add you to Velivo messenger.\n\nCode: $code\n\nAccept only if the other device shows the same code."))
                .setPositiveButton(t("Przyjmij", "Accept")) { _, _ -> accept(true) }.setNegativeButton(t("Odrzuć", "Decline")) { _, _ -> accept(false) }
                .setOnCancelListener { accept(false) }.show()
        }
        k.pendingPair?.let { (d, c, acc) -> k.pendingPair = null; a.window.decorView.post { k.askPair(d, c, acc) } }   // prośba z czasu, gdy Velivo było w tle
        k.onCards = { cards() }; a.window.decorView.post { cards() }
        k.onAskResult = { name, ok -> Toast.makeText(a, if (ok) "👤 " + t("$name przyjął(a) Twoją prośbę – jest w kontaktach", "$name accepted your request – now in contacts") else t("$name odrzucił(a) prośbę", "$name declined the request"), Toast.LENGTH_LONG).show() }   // 👤 prośby o kontakt od znajomych (także z czasu, gdy Velivo było w tle)
        k.askFile = { dev, name, size, code, accept ->
            Dlg().setTitle("📥 " + t("Plik z: ", "File from: ") + dev)
                .setMessage("$name (${sizeText(size)})" + if (code.isEmpty()) "" else "\n\n" + t("Kod: $code\n\nPrzyjmij tylko, gdy telefon nadawcy pokazuje ten sam kod.",
                    "Code: $code\n\nAccept only if the sender's phone shows the same code."))
                .setPositiveButton(t("Przyjmij", "Accept")) { _, _ -> accept(true) }.setNegativeButton(t("Odrzuć", "Decline")) { _, _ -> accept(false) }
                .setOnCancelListener { accept(false) }.show()
        }
        // rozmowa „na ekranie” tylko, gdy aplikacja jest na wierzchu - w tle / przy wygaszonym ekranie zwykłe powiadomienia
        a.application.registerActivityLifecycleCallbacks(object : android.app.Application.ActivityLifecycleCallbacks {
            override fun onActivityResumed(x: Activity) { if (x === a) { k.chatOpen = chatWith; onTop = true; k.onChange = { refresh() }; k.onCall = { c, o -> onCall(c, o) }; k.onCards = { cards() }; if (stale) { stale = false; refresh() } } }
            override fun onActivityPaused(x: Activity) { if (x === a) { k.chatOpen = null; onTop = false } }
            override fun onActivityDestroyed(x: Activity) { if (x === a) { k.chatOpen = null; k.askPair = k.noUiPair; a.application.unregisterActivityLifecycleCallbacks(this) } }
            override fun onActivityCreated(x: Activity, b: android.os.Bundle?) {}
            override fun onActivityStarted(x: Activity) {}
            override fun onActivityStopped(x: Activity) {}
            override fun onActivitySaveInstanceState(x: Activity, b: android.os.Bundle) {}
        })
        k.onChange = { refresh() }
    }
    // 🔋 odświeżanie okna: seria pakietów (obecność, potwierdzenia) = jedno odświeżenie na 0,4 s; w tle / przy wygaszonym ekranie - wcale (raz po powrocie)
    private var onTop = true; private var stale = false; private var refreshQueued = false
    private val ui = Handler(Looper.getMainLooper())
    private fun refresh() {
        if (!onTop) { stale = true; return }
        if (refreshQueued) return
        refreshQueued = true
        ui.postDelayed({ refreshQueued = false; if (onTop) (chatRefresh ?: listRefresh)?.invoke() else stale = true }, 400)
    }

    fun sizeText(n: Long) = when { n >= 1L shl 30 -> String.format(Locale.ROOT, "%.1f GB", n / 1073741824.0); n >= 1L shl 20 -> String.format(Locale.ROOT, "%.1f MB", n / 1048576.0); else -> "${maxOf(1, n / 1024)} KB" }

    private fun bg(color: Int, r: Int) = GradientDrawable().apply { setColor(color); cornerRadius = px(r).toFloat() }

    // --- jeden pełny ekran jak w innych komunikatorach: lista rozmów <-> rozmowa (strzałka / Wstecz) ---
    private var screen: android.app.Dialog? = null
    private var page: FrameLayout? = null
    private var listRefresh: (() -> Unit)? = null
    var onClose: (() -> Unit)? = null   // klawiatura: przezroczyste okno znika razem z komunikatorem
    // 🎨 motywy komunikatora - te same zestawy co w Velivo na Windows (Komunikator.cs)
    class Pal(val key: String, val pl: String, val en: String, val dark: Boolean, private val c: List<String>) {
        private fun h(i: Int) = Color.parseColor("#" + c[i])
        val bg1 = h(0); val bg2 = h(1); val panel = h(2); val fg = h(3); val dim = h(4); val mine = h(5); val mineFg = h(6); val theirs = h(7); val input = h(8); val border = h(9); val button = h(10)
    }
    private val palettes = listOf(
        Pal("noc", "🌙 Velivo nocny", "🌙 Velivo night", true, listOf("1E1838", "132A35", "2E2560", "ECE8FF", "A9A3CC", "6D3FDB", "FFFFFF", "3A3360", "2E2768", "4A3F8A", "2E2768")),
        Pal("jasny", "☀ Velivo jasny", "☀ Velivo light", false, listOf("E6E1F5", "DCE6F0", "F1EEFA", "2A2255", "6E6894", "6D3FDB", "FFFFFF", "FBFAFF", "FAF9FE", "B9ACE6", "E4DEF7")),
        Pal("ocean", "🌊 Ocean", "🌊 Ocean", true, listOf("0B2540", "0E4D64", "10314F", "E3F4FF", "9CC3D9", "0284C7", "FFFFFF", "1D4A6B", "0F2F4A", "2F6C93", "15466B")),
        Pal("las", "🌲 Las", "🌲 Forest", true, listOf("14281D", "1F3D2B", "1B3326", "E6F5EA", "A3C4AE", "15803D", "FFFFFF", "2D5240", "183025", "3C6B52", "24473A")),
        Pal("zachod", "🌅 Zachód słońca", "🌅 Sunset", true, listOf("3B1C32", "6A2C3E", "4A2238", "FFEDE6", "D9AFA8", "EA580C", "FFFFFF", "6E3448", "3F1D30", "8C4A5C", "5C2A42")),
        Pal("grafit", "🖤 Grafit", "🖤 Graphite", true, listOf("1C1C1E", "2C2C2E", "242426", "EDEDED", "A0A0A5", "3A82F7", "FFFFFF", "3A3A3C", "2A2A2C", "48484A", "333336")),
        Pal("roza", "🌸 Róża", "🌸 Rose", false, listOf("FCE7F3", "F5E1FF", "FBEFF7", "4A1D3A", "8E5C7C", "DB2777", "FFFFFF", "FFFFFF", "FFF7FB", "F0ABD0", "F7D9EA")),
        Pal("mieta", "🍃 Mięta", "🍃 Mint", false, listOf("E0F7EF", "DDEFF7", "EEFAF5", "17352B", "5E8577", "0F9D74", "FFFFFF", "FFFFFF", "F7FDFB", "9ED9C5", "D4F0E6")),
        Pal("kontrast", "◐ Wysoki kontrast", "◐ High contrast", true, listOf("000000", "000000", "000000", "FFFFFF", "FFFF00", "FFFF00", "000000", "1A1A1A", "000000", "FFFFFF", "000000")),
    )
    // auto - jak motyw telefonu (noc / dzień)
    private fun pal(): Pal = palettes.firstOrNull { it.key == k.theme }
        ?: if ((a.resources.configuration.uiMode and android.content.res.Configuration.UI_MODE_NIGHT_MASK) == android.content.res.Configuration.UI_MODE_NIGHT_NO) palettes[1] else palettes[0]
    private val ink get() = pal().fg
    private val dim get() = pal().dim
    private val green = Color.rgb(34, 197, 94)
    private val violet get() = pal().mine

    // 🫧 w bąbelku: komunikator wprost w oknie aktywności (pełnoekranowe okienko Dialog w dymku znikało razem z bąbelkiem)
    var embedded = false
    fun back(): Boolean { if (chatWith != null) { show(); return true }; return false }
    private fun page(): FrameLayout {
        if (embedded) {
            page?.let { return it }
            val root = FrameLayout(a)
            a.setContentView(root); paint(null, root); page = root
            val h = Handler(Looper.getMainLooper())
            val tick = object : Runnable { override fun run() { if (onTop) { k.ping(); h.postDelayed({ refresh() }, 2000) }; h.postDelayed(this, 30000) } }
            h.post(tick)
            return root
        }
        page?.let { if (screen?.isShowing == true) return it }
        val d = android.app.Dialog(a, android.R.style.Theme_Material_NoActionBar)
        val root = FrameLayout(a).apply {
            // pasek stanu u góry, klawiatura / pasek nawigacji u dołu - pole wpisywania zawsze nad klawiaturą
            if (Build.VERSION.SDK_INT >= 30) setOnApplyWindowInsetsListener { v, ins ->
                val bars = ins.getInsets(android.view.WindowInsets.Type.systemBars()); val ime = ins.getInsets(android.view.WindowInsets.Type.ime())
                v.setPadding(0, bars.top, 0, maxOf(bars.bottom, ime.bottom)); ins
            }
        }
        d.setContentView(root)
        d.window?.apply {
            setLayout(-1, -1)
            setSoftInputMode(android.view.WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE)
            if (Build.VERSION.SDK_INT >= 30) setDecorFitsSystemWindows(false)
        }
        paint(d, root)
        d.setOnKeyListener { _, code, e -> if (code == android.view.KeyEvent.KEYCODE_BACK && e.action == android.view.KeyEvent.ACTION_UP && chatWith != null) { show(); true } else false }
        // realny stan kontaktów: pytanie od razu i co 30 s, dopóki komunikator otwarty
        val h = Handler(Looper.getMainLooper())
        val tick = object : Runnable { override fun run() { if (onTop) { k.ping(); h.postDelayed({ refresh() }, 2000) }; h.postDelayed(this, 30000) } }   // 🔋 w tle bez pytania „kto w sieci” co 30 s (usługa i tak odbiera)
        h.post(tick)
        d.setOnDismissListener { h.removeCallbacksAndMessages(null); onClose?.invoke(); screen = null; page = null; chatWith = null; chatRefresh = null; listRefresh = null; k.chatOpen = null }
        screen = d; page = root
        d.show()
        return root
    }

    // tło i paski systemu w kolorach motywu
    private fun paint(d: android.app.Dialog?, root: View) {
        val p = pal()
        root.background = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(p.bg1, p.bg2))
        d?.window?.apply {
            statusBarColor = p.bg1; navigationBarColor = p.bg2
            if (Build.VERSION.SDK_INT >= 30) decorView.windowInsetsController?.setSystemBarsAppearance(
                if (p.dark) 0 else android.view.WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS or android.view.WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS,
                android.view.WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS or android.view.WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS)
        }
    }

    // ♿ ułatwienia - dla słabowidzących (duże litery, czytanie na głos, motyw „Wysoki kontrast”) i słabosłyszących (błysk lampy, mocna wibracja)
    // ♿ dwa działy jednym stuknięciem: 👁 niewidomi (czytanie na głos, wibracje, duże litery) i 👂 niesłyszący (błysk + wibracja, duże litery, 🤟 na palcach); niżej pojedyncze ustawienia
    private var chatInput: EditText? = null   // pole wiadomości otwartej rozmowy (⠿ pisanie brajlem)
    private fun accessibility() {
        Dlg().setTitle("♿ " + t("Ułatwienia", "Accessibility")).setItems(arrayOf(
            (if (k.readNew && k.blindVibe) "✅ " else "") + "👁 " + t("Niewidomi i słabowidzący: czytanie wiadomości na głos, wibracje (wiadomość – 2 krótkie, dzwonek – długie), duże litery", "Blind and low vision: messages read aloud, vibration (message – 2 short, call – long), big text"),
            (if (k.flashAlert) "✅ " else "") + "👂 " + t("Niesłyszący i słabosłyszący: błysk lampy i wibracja, duże litery, 🤟 wiadomość na palcach", "Deaf and hard of hearing: camera flash and vibration, big text, 🤟 fingerspelling"),
            "⚙ " + t("Pojedyncze ustawienia…", "Single settings…")) + (if (chatInput != null) arrayOf("⠿ " + t("Pisz brajlem (klawiatura Velivo)", "Type in Braille (Velivo keyboard)")) else emptyArray())) { _, i ->
            if (i == 3) { chatInput?.let { e -> val imm = a.getSystemService(Context.INPUT_METHOD_SERVICE) as android.view.inputmethod.InputMethodManager   // ⠿ klawiatura Velivo przechodzi w brajla
                e.requestFocus(); imm.showSoftInput(e, 0); e.postDelayed({ imm.sendAppPrivateCommand(e, "pl.velivo.brajl", null) }, 500) }; return@setItems }
            when (i) {
                0 -> { val on = !(k.readNew && k.blindVibe); k.readNew = on; k.blindVibe = on; if (on) k.big = true; Toast.makeText(a, "👁 " + (if (on) t("włączone", "on") else t("wyłączone", "off")), Toast.LENGTH_SHORT).show(); if (on) k.alertFlash(null, false) }
                1 -> { val on = !k.flashAlert; k.flashAlert = on; if (on) { k.big = true; k.alertFlash(null, false) }; Toast.makeText(a, "👂 " + (if (on) t("włączone", "on") else t("wyłączone", "off")), Toast.LENGTH_SHORT).show() }
                else -> { accessibilityMore(); return@setItems }
            }
            val c = chatWith?.let { k.contact(it) }; if (c != null) openChat(c) else show()
        }.setNegativeButton(android.R.string.cancel, null).show()
    }
    private fun accessibilityMore() {
        val names = arrayOf("🔠 " + t("Duże litery w rozmowach", "Big text in chats"), "🔊 " + t("Czytaj nowe wiadomości na głos", "Read new messages aloud"),
            "💡 " + t("Błysk lampy i mocna wibracja przy wiadomości i dzwonku", "Flash and strong vibration on messages and calls"), "◐ " + t("Wysoki kontrast (motyw)", "High contrast (theme)"),
            "📳 " + t("Wibracje bez błysku (wiadomość: 2 krótkie, dzwonek: długie)", "Vibration without flash (message: 2 short, call: long)"))
        val on = booleanArrayOf(k.big, k.readNew, k.flashAlert, k.theme == "kontrast", k.blindVibe)
        Dlg().setTitle("♿ " + t("Ułatwienia", "Accessibility")).setMultiChoiceItems(names, on) { _, i, v -> on[i] = v }
            .setPositiveButton(android.R.string.ok) { _, _ ->
                k.big = on[0]; k.readNew = on[1]; k.flashAlert = on[2]; k.blindVibe = on[4]
                if (on[3] != (k.theme == "kontrast")) { k.theme = if (on[3]) "kontrast" else "auto"; page?.let { paint(screen, it) } }
                if (on[2]) k.alertFlash(null, false)   // pokaz: błysk od razu
                val c = chatWith?.let { k.contact(it) }; if (c != null) openChat(c) else show()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }
    private val fs get() = k.textScale   // 🔠 wielkość liter w rozmowach

    private fun chooseTheme() {
        val keys = listOf("auto") + palettes.map { it.key }
        val names = listOf(t("📱 Automatyczny (jak telefon)", "📱 Automatic (like the phone)")) + palettes.map { if (pl) it.pl else it.en }
        Dlg().setTitle("🎨 " + t("Motyw komunikatora", "Messenger theme"))
            .setSingleChoiceItems(names.toTypedArray(), keys.indexOf(k.theme).coerceAtLeast(0)) { d, i ->
                k.theme = keys[i]; d.dismiss()
                page?.let { paint(screen, it) }
                val c = chatWith?.let { k.contact(it) }
                if (c != null) openChat(c) else show()
            }.setNeutralButton("🖼 " + t("Pliki od kontaktów od razu: ", "Files from contacts at once: ") + if (k.autoImages) t("wł.", "on") else t("wył.", "off")) { _, _ ->
                k.autoImages = !k.autoImages
                Toast.makeText(a, "🖼 " + t("Zdjęcia i pliki od kontaktów od razu w rozmowie: ", "Photos and files from contacts straight into the chat: ") + if (k.autoImages) t("wł.", "on") else t("wył.", "off"), Toast.LENGTH_LONG).show()
            }.setNegativeButton("🔔 " + t("Dźwięk", "Sound")) { _, _ ->
                // wybór dźwięku wiadomości - ustawienia powiadomień Androida dla kanału „Wiadomości”
                k.channelsReady()
                runCatching { a.startActivity(android.content.Intent(android.provider.Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS)
                    .putExtra(android.provider.Settings.EXTRA_APP_PACKAGE, a.packageName).putExtra(android.provider.Settings.EXTRA_CHANNEL_ID, Komunikator.MSG_CH)) }
            }.show()
    }

    // mały okrągły przycisk-ikona w nagłówku (zwykły Button ma 88 dp szerokości i łamał tytuł na kilka linii)
    // 📹 rozmowa wideo: strona rozmowy (rozmowa.html, WebRTC) na cały ekran; sygnały przez komunikator
    private var callView: android.webkit.WebView? = null
    private var callWith: String? = null
    private var ringDlg: android.app.Dialog? = null
    private var ringTone: android.media.Ringtone? = null
    private fun onCall(c: Komunikator.Contact, o: JSONObject) {
        val kind = o.optString("k")
        if (kind == "ring") { if (callView != null) k.sendCall(c, JSONObject().put("k", "busy")) else incoming(c, o.optBoolean("a")); return }
        if (kind == "end" && callView == null) { ringDlg?.dismiss(); return }
        if (callWith == c.id) callView?.evaluateJavascript("onSig(" + JSONObject.quote(o.toString()) + ")", null)
    }
    // ktoś dzwonił, gdy Velivo było w tle - po otwarciu od razu „Odbierz / Odrzuć”
    private fun ringPending(c: Komunikator.Contact) {
        val r = k.ringing ?: return
        if (r.first == c.id && System.currentTimeMillis() - r.second < 45000) incoming(c, k.ringAudio)
    }
    private fun incoming(c: Komunikator.Contact, audio: Boolean) {
        if (ringDlg?.isShowing == true) return
        k.ringing = null
        a.getSystemService(NotificationManager::class.java)?.cancel("rozmowa".hashCode())   // dzwonek gra okno, nie powiadomienie
        val d = android.app.Dialog(a, android.R.style.Theme_Black_NoTitleBar_Fullscreen)
        fun btn(text: String, tip: String, color: Int, act: () -> Unit) = TextView(a).apply {
            this.text = text; textSize = 30f; gravity = Gravity.CENTER; contentDescription = tip; tooltipText = tip
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(color) }
            layoutParams = LinearLayout.LayoutParams(px(76), px(76)).apply { leftMargin = px(28); rightMargin = px(28) }
            setOnClickListener { act() }
        }
        val name = TextView(a).apply { text = (if (audio) "📞 " else "📹 ") + c.name + "\n" + t("dzwoni…", "is calling…"); textSize = 26f; gravity = Gravity.CENTER; setTextColor(ink) }
        val row = LinearLayout(a).apply { gravity = Gravity.CENTER; setPadding(0, px(48), 0, 0)
            addView(btn("✕", t("Odrzuć", "Decline"), Color.rgb(229, 57, 53)) { k.sendCall(c, JSONObject().put("k", "reject")); d.dismiss() })
            addView(btn("📞", t("Odbierz", "Answer"), green) { d.dismiss(); openCall(c, false, audio) }) }
        d.setContentView(LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; gravity = Gravity.CENTER; setBackgroundColor(pal().bg1); addView(name); addView(row) })
        d.setOnCancelListener { k.sendCall(c, JSONObject().put("k", "reject")) }
        d.setOnDismissListener { ringTone?.stop(); ringTone = null; ringDlg = null; a.getSystemService(NotificationManager::class.java)?.cancel("rozmowa".hashCode())
            if (callView == null) { a.setShowWhenLocked(false); a.setTurnScreenOn(false) } }
        a.setShowWhenLocked(true); a.setTurnScreenOn(true)   // jak w WhatsApp: także na zablokowanym ekranie
        ringDlg = d; if (runCatching { d.show() }.isFailure) { ringDlg = null; return }
        a.window.decorView.postDelayed({ if (ringDlg === d) d.dismiss() }, 45000)
        ringTone = runCatching { android.media.RingtoneManager.getRingtone(a, android.media.RingtoneManager.getDefaultUri(android.media.RingtoneManager.TYPE_RINGTONE)) }.getOrNull()?.also { runCatching { it.play() } }
    }
    fun openCall(c: Komunikator.Contact, caller: Boolean, audio: Boolean = false) {
        if (callView != null) return
        val perms = if (audio) arrayOf(android.Manifest.permission.RECORD_AUDIO) else arrayOf(android.Manifest.permission.CAMERA, android.Manifest.permission.RECORD_AUDIO)
        fun granted() = perms.all { a.checkSelfPermission(it) == android.content.pm.PackageManager.PERMISSION_GRANTED }
        if (!granted()) a.requestPermissions(perms, 4711)
        val d = android.app.Dialog(a, android.R.style.Theme_Black_NoTitleBar_Fullscreen)
        val w = android.webkit.WebView(a)
        var ended = false
        // dźwięk: słuchawki (przewodowe / Bluetooth) - w nich; bez słuchawek - głośnik; 🔊 przełącza głośnik / słuchawkę przy uchu
        val am = a.getSystemService(android.media.AudioManager::class.java)
        val oldMode = am?.mode; val oldSpeaker = am?.isSpeakerphoneOn
        val heads = intArrayOf(android.media.AudioDeviceInfo.TYPE_BLUETOOTH_SCO, android.media.AudioDeviceInfo.TYPE_WIRED_HEADSET, android.media.AudioDeviceInfo.TYPE_WIRED_HEADPHONES, android.media.AudioDeviceInfo.TYPE_USB_HEADSET, 26 /* TYPE_BLE_HEADSET */)
        var spk = !audio && am?.getDevices(android.media.AudioManager.GET_DEVICES_OUTPUTS)?.none { it.type in heads } ?: true   // 📞 głosowa - przy uchu, jak telefon
        fun route() = runCatching {
            val m = am ?: return@runCatching
            if (Build.VERSION.SDK_INT >= 31) {
                val devs = m.availableCommunicationDevices
                val pick = if (spk) devs.firstOrNull { it.type == android.media.AudioDeviceInfo.TYPE_BUILTIN_SPEAKER }
                    else devs.firstOrNull { it.type in heads } ?: devs.firstOrNull { it.type == android.media.AudioDeviceInfo.TYPE_BUILTIN_EARPIECE }
                if (pick != null) m.setCommunicationDevice(pick)
            } else {
                @Suppress("DEPRECATION") m.isSpeakerphoneOn = spk
                @Suppress("DEPRECATION") if (!spk && m.isBluetoothScoAvailableOffCall) m.startBluetoothSco()
            }
        }
        runCatching { am?.mode = android.media.AudioManager.MODE_IN_COMMUNICATION }; route()
        w.settings.javaScriptEnabled = true; w.settings.mediaPlaybackRequiresUserGesture = false
        w.setBackgroundColor(Color.rgb(18, 15, 36)); w.setRendererPriorityPolicy(android.webkit.WebView.RENDERER_PRIORITY_IMPORTANT, false)   // rozmowa działa też w tle (🖥 pokazywanie ekranu)
        // 💬 napisy dla rozmówcy: moja mowa → tekst (rozpoznawanie w telefonie, gdy jest - bez sieci), wyniki do strony rozmowy
        var capRec: android.speech.SpeechRecognizer? = null; var capOn = false; var capErr = 0; var capHeard = false; var capQuiet = 0
        fun js(f: String) = w.post { w.evaluateJavascript(f, null) }
        fun capStop() { capOn = false; capRec?.destroy(); capRec = null }
        fun capStart() {
            if (!android.speech.SpeechRecognizer.isRecognitionAvailable(a)) { js("capFail()"); return }
            capOn = true; capHeard = false; capQuiet = 0; capRec?.destroy()
            val r = if (Build.VERSION.SDK_INT >= 31 && android.speech.SpeechRecognizer.isOnDeviceRecognitionAvailable(a)) android.speech.SpeechRecognizer.createOnDeviceSpeechRecognizer(a) else android.speech.SpeechRecognizer.createSpeechRecognizer(a)
            capRec = r
            fun again() { if (capOn) w.postDelayed({ if (capOn && capRec === r) runCatching { r.startListening(capIntent()) } }, 250) }
            r.setRecognitionListener(object : android.speech.RecognitionListener {
                override fun onPartialResults(b: android.os.Bundle?) { b?.getStringArrayList(android.speech.SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()?.takeIf { it.isNotBlank() }?.let { capHeard = true; js("capText(" + JSONObject.quote(it) + ",false)") } }
                override fun onResults(b: android.os.Bundle) { capErr = 0; b.getStringArrayList(android.speech.SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()?.takeIf { it.isNotBlank() }?.let { capHeard = true; js("capText(" + JSONObject.quote(it) + ",true)") }; again() }
                override fun onError(e: Int) {   // cisza / nic nie rozpoznano - dalej; mikrofon zajęty przez rozmowę - po kilku razach komunikat u rozmówcy
                    // rozmowa trzyma mikrofon, a Android daje wtedy rozpoznawaniu ciszę - same „nic nie usłyszano” bez żadnego słowa = napisy tu nie działają (zamiast wiecznego „Czekam na napisy…”)
                    if (e == android.speech.SpeechRecognizer.ERROR_NO_MATCH || e == android.speech.SpeechRecognizer.ERROR_SPEECH_TIMEOUT) { if (!capHeard && ++capQuiet >= 4) { capStop(); js("capFail()") } else again(); return }
                    if (++capErr >= 4) { capStop(); js("capFail()") } else again()
                }
                override fun onReadyForSpeech(p: android.os.Bundle?) {}; override fun onBeginningOfSpeech() {}; override fun onRmsChanged(v: Float) {}
                override fun onBufferReceived(b: ByteArray?) {}; override fun onEndOfSpeech() {}; override fun onEvent(t0: Int, b: android.os.Bundle?) {}
            })
            runCatching { r.startListening(capIntent()) }.onFailure { capStop(); js("capFail()") }
        }
        w.addJavascriptInterface(object {
            @android.webkit.JavascriptInterface fun captions(on: Boolean) { a.runOnUiThread { if (on) capStart() else capStop() } }
            @android.webkit.JavascriptInterface fun send(s: String) {
                val o = runCatching { JSONObject(s) }.getOrNull() ?: return
                if (o.optString("k") == "close") { a.runOnUiThread { d.dismiss() }; return }
                if (o.optString("k") == "end") ended = true
                k.sendCall(c, o)
            }
            @android.webkit.JavascriptInterface fun speaker(): Boolean { spk = !spk; a.runOnUiThread { route() }; return spk }
            @android.webkit.JavascriptInterface fun speakerOn(): Boolean = spk
            // 🖥 pokazanie ekranu telefonu rozmówcy; 👆 jego wskazówka nad ekranem
            @android.webkit.JavascriptInterface fun screen(on: Boolean) { a.runOnUiThread { if (on) askScreen() else a.stopService(Intent(a, EkranUsluga::class.java)) } }
            @android.webkit.JavascriptInterface fun point(x: Double, y: Double) { EkranUsluga.point(a.applicationContext, x, y) }
            // 🖱 sterowanie telefonem: usługa ułatwień dostępu Velivo; działa tylko, gdy osoba zgodziła się w rozmowie
            @android.webkit.JavascriptInterface fun ctlReady(): Boolean = SterowanieUsluga.on != null
            @android.webkit.JavascriptInterface fun ctlSetup() { a.runOnUiThread {
                Dlg().setTitle("🖱 " + t("Pomoc zdalna", "Remote help"))
                    .setMessage(t("Aby rozmówca mógł stukać na Twoim telefonie, włącz raz „Velivo – pomoc zdalna” w Ustawieniach → Ułatwienia dostępu (Pobrane aplikacje).\n\n" +
                        "Gdy Android pisze „Ustawienia z ograniczonym dostępem” (Velivo nie jest ze Sklepu Play): 1) „Informacje o aplikacji” → ⋮ w prawym górnym rogu → „Zezwól na ustawienia z ograniczeniami”, 2) wróć i włącz w Ułatwieniach dostępu.\n\nVelivo steruje tylko po Twojej zgodzie w rozmowie i nie czyta ekranu.",
                        "To let the other person tap on your phone, turn on “Velivo – remote help” once in Settings → Accessibility (Downloaded apps).\n\n" +
                        "If Android says “Restricted setting” (Velivo is not from the Play Store): 1) “App info” → ⋮ in the top right → “Allow restricted settings”, 2) go back and turn it on in Accessibility.\n\nVelivo only acts after you agree in the call and does not read the screen."))
                    .setPositiveButton(t("Ułatwienia dostępu", "Accessibility")) { _, _ -> runCatching { a.startActivity(Intent(android.provider.Settings.ACTION_ACCESSIBILITY_SETTINGS)) } }
                    .setNeutralButton(t("Informacje o aplikacji", "App info")) { _, _ -> runCatching { a.startActivity(Intent(android.provider.Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:" + a.packageName))) } }
                    .setNegativeButton(android.R.string.cancel, null).show() } }
            @android.webkit.JavascriptInterface fun ctl(on: Boolean) { SterowanieUsluga.allowed = on }
            @android.webkit.JavascriptInterface fun ask(q: String) { EkranUsluga.ask(a, "🖱 " + c.name + "\n" + q, t("Pozwól", "Allow"), t("Nie", "No")) { yes -> w.post { w.evaluateJavascript("ctlAnswer($yes)", null) } } }
            @android.webkit.JavascriptInterface fun input(s: String) { runCatching { SterowanieUsluga.input(JSONObject(s)) } }
        }, "velivo")
        w.webChromeClient = object : android.webkit.WebChromeClient() {
            override fun onPermissionRequest(r: android.webkit.PermissionRequest) {
                // 📷 kamera włączona w trakcie rozmowy głosowej - zgoda Androida na kamerę dopiero wtedy
                val need = listOfNotNull(android.Manifest.permission.CAMERA.takeIf { android.webkit.PermissionRequest.RESOURCE_VIDEO_CAPTURE in r.resources },
                    android.Manifest.permission.RECORD_AUDIO.takeIf { android.webkit.PermissionRequest.RESOURCE_AUDIO_CAPTURE in r.resources })
                fun ok() = need.all { a.checkSelfPermission(it) == android.content.pm.PackageManager.PERMISSION_GRANTED }
                fun tryGrant(n: Int) { if (ok()) r.grant(r.resources) else if (n < 120) w.postDelayed({ tryGrant(n + 1) }, 500) else r.deny() }
                a.runOnUiThread { if (!ok()) a.requestPermissions(need.toTypedArray(), 4711); tryGrant(0) }
            }
        }
        d.window?.addFlags(android.view.WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        d.setContentView(w)
        d.setOnDismissListener {
            capStop()
            if (!ended) k.sendCall(c, JSONObject().put("k", "end"))
            callView = null; callWith = null
            a.stopService(Intent(a, EkranUsluga::class.java)); EkranUsluga.onFrame = null; EkranUsluga.onStop = null; SterowanieUsluga.allowed = false
            runCatching { w.destroy() }
            runCatching {
                if (Build.VERSION.SDK_INT >= 31) am?.clearCommunicationDevice() else { @Suppress("DEPRECATION") am?.stopBluetoothSco() }
                am?.mode = if (oldMode == android.media.AudioManager.MODE_IN_COMMUNICATION) android.media.AudioManager.MODE_NORMAL else (oldMode ?: android.media.AudioManager.MODE_NORMAL);   // po przerwanej rozmowie nie zostawiamy trybu rozmowy (cichy mikrofon i dźwięk w słuchawce) @Suppress("DEPRECATION") oldSpeaker?.let { am?.isSpeakerphoneOn = it }
            }
            a.setShowWhenLocked(false); a.setTurnScreenOn(false)
        }
        callView = w; callWith = c.id
        val html = runCatching { a.assets.open("rozmowa.html").bufferedReader().use { it.readText() } }.getOrNull() ?: return
        val q = "?rola=" + (if (caller) "dzwoni" else "odbiera") + "&ice=" + Uri.encode(k.turnIce()) + "&pl=" + (if (pl) "1" else "0") + (if (audio) "&audio=1" else "")
        w.loadDataWithBaseURL("https://velivo.rozmowa/rozmowa.html$q", html, "text/html", "utf-8", null)
        d.show()
    }

    private fun icon(text: String, tip: String, size: Float = 20f, act: () -> Unit) = TextView(a).apply {
        this.text = text; textSize = size; gravity = Gravity.CENTER; setTextColor(ink); contentDescription = tip; tooltipText = tip
        isClickable = true; isFocusable = true
        background = android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf(Color.argb(60, 128, 128, 128)), null, GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.WHITE) })
        layoutParams = LinearLayout.LayoutParams(px(44), px(44)).apply { leftMargin = px(2) }
        setOnClickListener { act() }
    }

    private fun pill(text: String, tip: String, act: () -> Unit) = Button(a).apply {
        this.text = text; isAllCaps = false; textSize = 15f; setTextColor(pal().mineFg); contentDescription = tip; tooltipText = tip
        background = GradientDrawable().apply { setColor(pal().mine); cornerRadius = px(22).toFloat() }
        setPadding(px(14), 0, px(14), 0); setOnClickListener { act() }
    }

    // 🖼 zdjęcie profilowe kontaktu (z zieloną obwódką, gdy w sieci); bez zdjęcia - kropka jak dotąd
    private fun avatar(c: Komunikator.Contact, on: Boolean): View {
        val bmp = k.photo(c.id)?.let { decode(it.path, px(44)) }
        // bez zdjęcia - kółko z pierwszą literą w stałym kolorze kontaktu (jak w WhatsApp / Signal); obwódka zielona = w sieci
        if (bmp == null) return TextView(a).apply {
            text = if (c.isGroup) "👥" else c.name.trim().take(1).uppercase().ifEmpty { "?" }; textSize = 18f; gravity = Gravity.CENTER; setTextColor(Color.WHITE); setTypeface(typeface, android.graphics.Typeface.BOLD)
            val hue = (c.id.hashCode() and 0x7fffffff) % 360f
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.HSVToColor(floatArrayOf(hue, 0.55f, 0.75f))); setStroke(px(2), if (on) green else Color.TRANSPARENT) }
            layoutParams = LinearLayout.LayoutParams(px(44), px(44)).apply { rightMargin = px(12) }
        }
        return android.widget.ImageView(a).apply {
            setImageBitmap(bmp); scaleType = android.widget.ImageView.ScaleType.CENTER_CROP; clipToOutline = true; setPadding(px(2), px(2), px(2), px(2))
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(if (on) green else Color.GRAY) }
            outlineProvider = android.view.ViewOutlineProvider.BACKGROUND; layoutParams = LinearLayout.LayoutParams(px(44), px(44)).apply { rightMargin = px(12) }
        }
    }
    // 👤 mój profil: zdjęcie (wybór z plików) i blokada komunikatora
    var pickingPhoto = false
    // 📷 zdjęcie z aparatu: zrobione - wysyłka oryginału; anulowane - pusty wpis w Galerii usunięty
    private var photoUri: Uri? = null
    // 🖥 zgoda Androida na nagrywanie ekranu; nad innymi aplikacjami - żeby było widać wskazówkę 👆 rozmówcy
    private fun askScreen() {
        if (!android.provider.Settings.canDrawOverlays(a)) Toast.makeText(a, t("Aby widzieć wskazówki 👆 rozmówcy, zezwól Velivo na wyświetlanie nad innymi aplikacjami (Ustawienia → Aplikacje).",
            "To see the other person's 👆 hints, allow Velivo to display over other apps (Settings → Apps)."), Toast.LENGTH_LONG).show()
        val mpm = a.getSystemService(android.media.projection.MediaProjectionManager::class.java) ?: return
        runCatching { a.startActivityForResult(mpm.createScreenCaptureIntent(), Komunikator.REQ_SCREEN) }
    }
    fun screenResult(code: Int, data: Intent?) {
        val w = callView ?: return
        if (code != Activity.RESULT_OK || data == null) { w.evaluateJavascript("scrOff()", null); return }
        EkranUsluga.onFrame = { b -> w.post { if (callView === w) w.evaluateJavascript("scrFrame('" + b + "')", null) } }
        EkranUsluga.onStop = { w.post { if (callView === w) w.evaluateJavascript("scrOff()", null) } }
        runCatching { a.startForegroundService(Intent(a, EkranUsluga::class.java).putExtra("code", code).putExtra("data", data)) }
            .onSuccess { w.evaluateJavascript("scrOn()", null) }.onFailure { w.evaluateJavascript("scrOff()", null) }
        if (!android.provider.Settings.canDrawOverlays(a)) runCatching { a.startActivity(Intent(android.provider.Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:" + a.packageName))) }
    }
    fun cameraResult(ok: Boolean) {
        val u = photoUri ?: return; photoUri = null
        if (ok) sendFiles(listOf(u)) else { attachTo = null; pickingPhoto = false; runCatching { a.contentResolver.delete(u, null, null) } }
    }
    private fun profile() {
        val items = arrayOf("🖼 " + t("Moje zdjęcie profilowe…", "My profile photo…"), "🗑 " + t("Usuń moje zdjęcie", "Remove my photo"),
            "🛡 " + t("Bezpieczeństwo (blokada, klucz)…", "Security (lock, key)…"),
            "💾 " + t("Kopia i przywracanie (nowy telefon)…", "Backup and restore (new phone)…"),
            "🔗 " + t("Mój adres Velivo (dla każdego)", "My Velivo address (for anyone)"),
            "🙈 " + t("Ukryj stałe powiadomienie „Czeka na wiadomości”", "Hide the permanent “Waiting for messages” notification"))
        Dlg().setTitle("👤 " + t("Mój profil", "My profile")).setItems(items) { _, i ->
            if (items[i].startsWith("🛡")) { security(); return@setItems }
            if (items[i].startsWith("🙈")) { Toast.makeText(a, t("Wyłącz kategorię „Komunikator w tle” – wiadomości i dzwonki dalej się pokazują", "Turn off the “Messenger in background” category – messages and calls still show"), Toast.LENGTH_LONG).show(); runCatching { a.startActivity(android.content.Intent(android.provider.Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS)
                .putExtra(android.provider.Settings.EXTRA_APP_PACKAGE, a.packageName).putExtra(android.provider.Settings.EXTRA_CHANNEL_ID, "nasluch")) }; return@setItems }
            when (i) {
                0 -> Dlg().setTitle("🖼 " + t("Moje zdjęcie profilowe", "My profile photo")).setItems(arrayOf("🖼 " + t("Z galerii", "From gallery"), "🤳 " + t("Zrób zdjęcie – przednia kamera", "Take a photo – front camera"), "📷 " + t("Zrób zdjęcie – tylna kamera", "Take a photo – back camera"))) { _, j ->
                    if (j == 0) { pickingPhoto = true; pickFiles(); return@setItems }
                    if (a.checkSelfPermission(android.Manifest.permission.CAMERA) != android.content.pm.PackageManager.PERMISSION_GRANTED) { a.requestPermissions(arrayOf(android.Manifest.permission.CAMERA), 4714); return@setItems }
                    val u = runCatching { a.contentResolver.insert(android.provider.MediaStore.Images.Media.EXTERNAL_CONTENT_URI, android.content.ContentValues().apply {
                        put(android.provider.MediaStore.Images.Media.DISPLAY_NAME, "Velivo-profil-" + System.currentTimeMillis() + ".jpg"); put(android.provider.MediaStore.Images.Media.RELATIVE_PATH, android.os.Environment.DIRECTORY_PICTURES + "/Velivo") }) }.getOrNull() ?: return@setItems
                    // przednia / tylna kamera - podpowiedź dla aplikacji aparatu (większość jej słucha)
                    val front = j == 1
                    val cam = android.content.Intent(android.provider.MediaStore.ACTION_IMAGE_CAPTURE).putExtra(android.provider.MediaStore.EXTRA_OUTPUT, u).addFlags(android.content.Intent.FLAG_GRANT_WRITE_URI_PERMISSION)
                        .putExtra("android.intent.extras.CAMERA_FACING", if (front) 1 else 0).putExtra("android.intent.extras.LENS_FACING_FRONT", if (front) 1 else 0).putExtra("android.intent.extra.USE_FRONT_CAMERA", front)
                    if (runCatching { a.startActivityForResult(cam, Komunikator.REQ_PHOTO) }.isSuccess) { pickingPhoto = true; photoUri = u }
                    else { runCatching { a.contentResolver.delete(u, null, null) }; Toast.makeText(a, t("Brak aplikacji aparatu", "No camera app"), Toast.LENGTH_SHORT).show() }
                }.show()
                1 -> Thread { k.setPhoto(null) }.start()
                3 -> backupMenu()
                else -> myAddress()
            }
        }.show()
    }
    // 💾 kopia: sama na moich serwerach (☁), do pliku (Google Drive) i przywracanie - z serwera albo z pliku
    private fun backupMenu() {
        val at = k.serverBackupAt
        val items = arrayOf("🔐 " + t("Numer i PIN do nowego telefonu: ", "Number and PIN for a new phone: ") + (k.loginNr.ifEmpty { t("nieustawione – stuknij", "not set – tap") }),
            "☁ " + t("Kopia na moich serwerach: ", "Backup on my servers: ") + (if (!k.kopiaZPinem) t("wymaga numeru i PIN-u (szyfrowana PIN-em)", "needs your number and PIN (encrypted with your PIN)") else if (at > 0) java.text.SimpleDateFormat("d.MM HH:mm", Locale.ROOT).format(java.util.Date(at)) + t(" (sama, co 30 min) – stuknij: teraz", " (automatic, every 30 min) – tap: now") else t("jeszcze nie – stuknij: teraz", "not yet – tap: now")),
            "♻ " + t("Przywróć z serwera (nowy albo wyczyszczony telefon)…", "Restore from the server (new or reset phone)…"),
            "💾 " + t("Zapisz kopię do pliku (telefon, Google Drive)…", "Save a backup file (phone, Google Drive)…"),
            "📥 " + t("Przywróć z pliku kopii…", "Restore from a backup file…"), "🗑 " + t("Usuń moje dane z serwerów…", "Delete my data from the servers…"), "ℹ " + t("Jak to działa?", "How does it work?"))
        // bez setMessage - Android przy tekście chowa listę (było puste okienko z samym opisem)
        val info = t("Kontakty, rozmowy i ustawienia same idą na Twoje serwery. Nowy telefon: ♻ Przywróć z serwera – wpisz swój numer i PIN i wszystko wraca. Kopia jest zaszyfrowana Twoim PIN-em – administrator serwera jej nie odczyta (im dłuższy PIN, tym bezpieczniej). Zdjęcia i filmy z rozmów nie wchodzą do kopii.",
                "Contacts, chats and settings go to your servers automatically. New phone: ♻ Restore from the server – enter your number and PIN and everything comes back. The backup is encrypted with your PIN – the server administrator cannot read it (the longer the PIN, the safer). Photos and videos from chats are not in the backup.")
        Dlg().setTitle("💾 " + t("Kopia i przywracanie", "Backup and restore"))
            .setItems(items) { _, i ->
            when (i) {
                0 -> loginSetup()
                1 -> { Toast.makeText(a, t("☁ Wysyłam kopię…", "☁ Sending the backup…"), Toast.LENGTH_SHORT).show()
                    Thread { val n = k.serverBackup(); a.runOnUiThread { Toast.makeText(a, if (n == -1) t("🔐 Najpierw ustaw numer i PIN (pierwsza pozycja) – kopia na serwerze jest szyfrowana Twoim PIN-em", "🔐 Set your number and PIN first (first item) – the backup on the server is encrypted with your PIN") else if (n > 0) t("☁ Kopia na serwerach: ", "☁ Backup on servers: ") + n else t("☁ Żaden serwer nie przyjął kopii – serwer wyłączony albo bez nowego Velivo", "☁ No server took the backup – server off or without the new Velivo"), Toast.LENGTH_LONG).show() } }.start() }
                2 -> restoreAccount()
                3 -> password(true) { p -> backupPass = p
                    runCatching { a.startActivityForResult(android.content.Intent(android.content.Intent.ACTION_CREATE_DOCUMENT).addCategory(android.content.Intent.CATEGORY_OPENABLE).setType("application/octet-stream")
                        .putExtra(android.content.Intent.EXTRA_TITLE, "Velivo-kopia-" + java.text.SimpleDateFormat("yyyy-MM-dd", Locale.ROOT).format(java.util.Date()) + ".velivo"), Komunikator.REQ_BACKUP) } }
                5 -> Dlg().setTitle("🗑 " + t("Usuń moje dane z serwerów", "Delete my data from the servers"))
                    .setMessage(t("Twoje serwery usuną: kopię Twoich kontaktów i rozmów, konto (numer i PIN) oraz czekające w skrzynce wiadomości i pliki. Przestaną też przekazywać Twoje wiadomości, dopóki nie dodasz serwera od nowa. Rozmowy w tym telefonie zostają.",
                        "Your servers delete: the backup of your contacts and chats, the account (number and PIN) and messages and files waiting in the mailbox. They also stop passing your messages until you add the server again. Chats on this phone stay."))
                    .setPositiveButton(t("Usuń", "Delete")) { _, _ -> val n = k.wipeServerData(); Toast.makeText(a, if (n > 0) t("🗑 Usunięto z serwerów: ", "🗑 Deleted from servers: ") + n else t("Brak serwerów w kontaktach", "No servers in contacts"), Toast.LENGTH_LONG).show() }
                    .setNegativeButton(android.R.string.cancel, null).show()
                6 -> Dlg().setTitle("ℹ " + t("Kopia i przywracanie", "Backup and restore")).setMessage(info).setPositiveButton(android.R.string.ok) { _, _ -> backupMenu() }.show()
                else -> Dlg().setMessage(t("Kopia zastąpi kontakty i rozmowy w tym telefonie (telefon dostanie identyfikator z kopii – kontakty dalej Cię znają). Dalej?",
                        "The backup replaces contacts and chats on this phone (it gets the identity from the backup – contacts still know you). Continue?"))
                    .setPositiveButton(t("Wybierz plik", "Choose file")) { _, _ -> pickingBackup = true; pickFiles() }.setNegativeButton(android.R.string.cancel, null).show()
            }
        }.setNegativeButton(android.R.string.cancel, null).show()
    }
    // 🛡 Mój profil → Bezpieczeństwo: blokada, klucz sprzętowy, nowe urządzenia
    private fun security() {
        val items = arrayOf("🔒 " + t("Blokada odciskiem palca / PIN-em: ", "Fingerprint / PIN lock: ") + if (k.lock) t("wł.", "on") else t("wył.", "off"),
            "🔑 " + t("Klucz sprzętowy (YubiKey, USB/NFC)", "Security key (YubiKey, USB/NFC)") + if (k.hwKeys.isNotEmpty()) "  ✓ " + k.hwKeys.size else "",
            "📶 " + (if (k.newDeviceNotifications) t("Powiadomienia o nowych urządzeniach: wł.", "New device notifications: on") else t("Powiadomienia o nowych urządzeniach: wył.", "New device notifications: off")))
        Dlg().setTitle("🛡 " + t("Bezpieczeństwo", "Security")).setItems(items) { _, i ->
            when (i) { 0 -> { k.lock = !k.lock; security() }; 1 -> k.hwKeySetup(a); else -> { k.newDeviceNotifications = !k.newDeviceNotifications; security() } }
        }.setNegativeButton(android.R.string.cancel, null).show()
    }
    // 💾 hasło kopii (min. 6 znaków); bez niego kopii nie da się odczytać - także na Google Drive
    private var backupPass: String? = null
    var pickingBackup = false
    // nowa kopia: hasło dwa razy (literówka = kopia nie do odczytania) i 👁 podgląd
    private fun password(create: Boolean, then: (String) -> Unit) {
        val hidden = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD; val shown = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD
        val e = EditText(a).apply { inputType = hidden; hint = t("Hasło kopii", "Backup password") }
        val e2 = EditText(a).apply { inputType = hidden; hint = t("Powtórz hasło", "Repeat password"); visibility = if (create) View.VISIBLE else View.GONE }
        val eye = android.widget.CheckBox(a).apply { text = "👁 " + t("Pokaż hasło", "Show password"); setTextColor(ink)
            setOnCheckedChangeListener { _, on -> for (x in listOf(e, e2)) { x.inputType = if (on) shown else hidden; x.setSelection(x.text.length) } } }
        val box = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(20), px(4), px(20), 0); addView(e); addView(e2); addView(eye) }
        Dlg().setTitle("🔑 " + t("Hasło kopii", "Backup password"))
            .setMessage(if (create) t("Zapamiętaj je – bez hasła kopii nie da się przywrócić (min. 6 znaków).", "Remember it – the backup cannot be restored without it (min. 6 characters).") else null).setView(box)
            .setPositiveButton(android.R.string.ok) { _, _ ->
                val p = e.text.toString()
                when {
                    p.length < 6 -> Toast.makeText(a, t("Za krótkie hasło", "Password too short"), Toast.LENGTH_SHORT).show()
                    create && p != e2.text.toString() -> Toast.makeText(a, t("Hasła się różnią – wpisz jeszcze raz", "Passwords differ – enter them again"), Toast.LENGTH_LONG).show()
                    else -> then(p)
                }
            }.setNegativeButton(android.R.string.cancel, null).show()
    }
    fun backupResult(u: Uri?) {
        val p = backupPass; backupPass = null
        if (u == null || p == null) return
        // 🔑 opcjonalnie: kopię otworzy też klucz sprzętowy (można kilka - główny i zapasowy); hasło zostaje zapasem
        val hs = ByteArray(32).also { java.security.SecureRandom().nextBytes(it) }; val keys = ArrayList<Pair<ByteArray, ByteArray>>()
        fun write() {
            Toast.makeText(a, "💾 " + t("Zapisuję kopię…", "Saving backup…"), Toast.LENGTH_SHORT).show()
            Thread {
                val ok = runCatching { a.contentResolver.openOutputStream(u, "wt")!!.use { it.write(k.backup(p, hs, keys)) } }.isSuccess
                a.runOnUiThread { Toast.makeText(a, if (ok) "💾 " + t("Kopia zapisana", "Backup saved") + if (keys.isNotEmpty()) " 🔑×" + keys.size else "" else t("Nie udało się zapisać kopii", "Could not save the backup"), Toast.LENGTH_LONG).show() }
            }.start()
        }
        fun askKey() {
            var touching = false   // zamknięcie okienka (✕, wstecz, „Zapisz”) zapisuje kopię; „Dodaj klucz” - najpierw klucz
            Dlg().setTitle("🔑 " + t("Klucz sprzętowy do kopii", "Security key for the backup"))
                .setMessage(if (keys.isEmpty()) t("Kopię otworzysz hasłem albo kluczem (YubiKey, Titan). Dodać klucz? Klucz dotkniesz 2 razy.", "Open the backup with the password or a key (YubiKey, Titan). Add a key? You touch it twice.")
                    else t("Dodano kluczy: ", "Keys added: ") + keys.size + t(". Dodać zapasowy klucz?", ". Add a backup key?"))
                .setPositiveButton(if (keys.isEmpty()) t("🔑 Dodaj klucz", "🔑 Add key") else t("🔑 Dodaj zapasowy", "🔑 Add backup")) { _, _ -> touching = true
                    Klucz.run(a, "💾 " + t("Kopia zapasowa", "Backup"), { tx -> runCatching { KluczStrony.newBackupCred(tx).let { c -> KluczStrony.backupSecret(tx, listOf(c), hs) } }.getOrElse { e -> a.runOnUiThread { Toast.makeText(a, "🔑 " + (e.message ?: ""), Toast.LENGTH_LONG).show() }; null } }) { r ->
                        if (r != null) keys += r; askKey() } }
                .setNegativeButton(if (keys.isEmpty()) t("Tylko hasło", "Password only") else t("Zapisz kopię", "Save backup"), null)
                .setOnDismissListener { if (!touching) write() }.show()
        }
        askKey()
    }
    // kopia z kluczem: 🔑 dotknięcie dowolnego z dodanych kluczy albo hasło (zapas)
    private fun restoreFrom(u: Uri): Unit = Thread {
        val data = runCatching { a.contentResolver.openInputStream(u)!!.use { it.readBytes() } }.getOrNull()
        val ks = data?.let { k.backupKeys(it) }
        a.runOnUiThread { if (data == null || ks == null) restorePass(u) else restoreAsk(u, data, ks) }
    }.start()
    private fun restoreAsk(u: Uri, data: ByteArray, ks: Pair<ByteArray, List<ByteArray>>) {
        Dlg().setTitle("📥 " + t("Przywróć z kopii", "Restore from backup")).setMessage(t("Ta kopia otwiera się kluczem sprzętowym albo hasłem.", "This backup opens with a security key or the password."))
            .setPositiveButton(t("🔑 Klucz", "🔑 Key")) { _, _ ->
                Klucz.run(a, "📥 " + t("Kopia zapasowa", "Backup"), { tx -> runCatching { KluczStrony.backupSecret(tx, ks.second, ks.first) }.getOrNull() }) { r ->
                    if (r == null) { Toast.makeText(a, t("Klucz nie pasuje do tej kopii – użyj innego klucza albo hasła", "The key does not match this backup – use another key or the password"), Toast.LENGTH_LONG).show(); return@run }
                    Thread { val ok = k.restore(data, null, r); a.runOnUiThread { restored(ok) } }.start() } }
            .setNegativeButton(t("Hasło", "Password")) { _, _ -> restorePass(u) }.show()
    }
    private fun restored(ok: Boolean) = Toast.makeText(a, if (ok) "📥 " + t("Przywrócono kontakty i rozmowy", "Contacts and chats restored") else t("Złe hasło albo to nie jest kopia Velivo z telefonu", "Wrong password or not a Velivo phone backup"), Toast.LENGTH_LONG).show()
    private fun restorePass(u: Uri) = password(false) { p ->
        Toast.makeText(a, "📥 " + t("Przywracam…", "Restoring…"), Toast.LENGTH_SHORT).show()
        Thread {
            val ok = runCatching { a.contentResolver.openInputStream(u)!!.use { it.readBytes() } }.getOrNull()?.let { k.restore(it, p) } ?: false
            a.runOnUiThread { restored(ok) }
        }.start()
    }
    private fun setPhotoFrom(u: Uri) = Thread {
        val jpg = runCatching {
            val b = upright(a.contentResolver.openInputStream(u)!!.use { android.graphics.BitmapFactory.decodeStream(it) }!!, runCatching { a.contentResolver.openInputStream(u)!!.use { android.media.ExifInterface(it) } }.getOrNull())
            val n = minOf(b.width, b.height); val sq = android.graphics.Bitmap.createBitmap(b, (b.width - n) / 2, (b.height - n) / 2, n, n)
            java.io.ByteArrayOutputStream().also { android.graphics.Bitmap.createScaledBitmap(sq, 128, 128, true).compress(android.graphics.Bitmap.CompressFormat.JPEG, 80, it) }.toByteArray()
        }.getOrNull()
        a.runOnUiThread { Toast.makeText(a, if (jpg != null) "🖼 " + t("Zdjęcie wysłane do kontaktów", "Photo sent to contacts") else t("To nie jest zdjęcie", "This is not a photo"), Toast.LENGTH_SHORT).show() }
        if (jpg != null) k.setPhoto(jpg)
    }.start()

    // ⏱ jak w WhatsApp: dziś - godzina, wczoraj, w tym tygodniu - dzień tygodnia, starsze - data
    private fun daysAgo(ts: Long): Long {
        fun day(ms: Long) = java.util.Calendar.getInstance().apply { timeInMillis = ms; set(java.util.Calendar.HOUR_OF_DAY, 12); set(java.util.Calendar.MINUTE, 0); set(java.util.Calendar.SECOND, 0); set(java.util.Calendar.MILLISECOND, 0) }.timeInMillis
        return Math.round((day(System.currentTimeMillis()) - day(ts)) / 86400000.0)
    }
    private fun when_(ts: Long): String = when (daysAgo(ts)) {
        0L -> java.text.SimpleDateFormat("HH:mm", Locale.getDefault()).format(java.util.Date(ts))
        1L -> t("wczoraj", "yesterday")
        in 2L..6L -> java.text.SimpleDateFormat("EEEE", Locale.getDefault()).format(java.util.Date(ts))
        else -> java.text.SimpleDateFormat("dd.MM.yy", Locale.getDefault()).format(java.util.Date(ts))
    }

    // 🔒 blokada: przy otwarciu komunikatora odcisk palca / twarz / PIN telefonu (jak w WhatsApp)
    private var pass = false
    private var keyStep = 0   // 🔑 0 - zapytaj o klucz, 1 - okienko klucza otwarte, 2 - klucz anulowany: zapas
    private fun locked(then: () -> Unit): Boolean {
        if (pass || screen != null || !k.lock) return false
        // 🔑 najpierw klucz sprzętowy; anulowanie - zapas: odcisk palca / PIN telefonu (zgubiony klucz nie zamyka rozmów na zawsze)
        if (k.hwKeys.isNotEmpty()) when (keyStep) {
            0 -> { keyStep = 1; k.hwUnlock(a) { ok -> if (ok) { keyStep = 0; pass = true; then(); pass = false } else { keyStep = 2; then() } }; return true }
            1 -> return true
        }
        keyStep = 0
        if (a.getSystemService(android.app.KeyguardManager::class.java)?.isDeviceSecure != true) {
            if (k.hwKeys.isEmpty()) return false
            // klucz anulowany, a telefon bez blokady ekranu - zapasu nie ma, rozmowy zostają zamknięte (anulowanie nie może otwierać)
            Toast.makeText(a, t("Bez klucza nie otworzysz – telefon nie ma blokady ekranu (PIN). Przyłóż albo włóż klucz.", "You cannot open it without the key – the phone has no screen lock (PIN). Hold or plug in the key."), Toast.LENGTH_LONG).show()
            return true
        }
        val b = android.hardware.biometrics.BiometricPrompt.Builder(a).setTitle("🔒 " + t("Komunikator Velivo", "Velivo messenger"))
        if (Build.VERSION.SDK_INT >= 30) b.setAllowedAuthenticators(android.hardware.biometrics.BiometricManager.Authenticators.BIOMETRIC_WEAK or android.hardware.biometrics.BiometricManager.Authenticators.DEVICE_CREDENTIAL)
        else @Suppress("DEPRECATION") b.setDeviceCredentialAllowed(true)
        runCatching { b.build().authenticate(android.os.CancellationSignal(), a.mainExecutor, object : android.hardware.biometrics.BiometricPrompt.AuthenticationCallback() {
            override fun onAuthenticationSucceeded(r: android.hardware.biometrics.BiometricPrompt.AuthenticationResult?) { pass = true; then(); pass = false }
        }) }.onFailure { return false }
        return true
    }

    // lista rozmów
    fun show() {
        if (locked { show() }) return
        val root = page()
        chatWith = null; k.chatOpen = null; chatRefresh = null; chatInput = null
        val rows = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(10), px(4), px(10), px(8)) }
        // 🔍 szukanie osoby: wpisz albo 🎤 powiedz imię (także dla niewidomych z TalkBack) - jedna pasująca osoba = rozmowa od razu
        var who = ""
        fun fold(x: String) = java.text.Normalizer.normalize(x.lowercase(), java.text.Normalizer.Form.NFD).replace(Regex("\\p{M}"), "").replace('ł', 'l')
        fun found() = k.contacts.filter { who.isBlank() || fold(it.name).contains(fold(who.trim())) || fold(it.device).contains(fold(who.trim())) }
        // 🏠 / 🌍 jak połączony jest ten telefon - zawsze widoczne u góry
        val netBar = TextView(a).apply { textSize = 12.5f; setTextColor(Color.WHITE); setPadding(px(12), px(4), px(12), px(4)); maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END; layoutParams = LinearLayout.LayoutParams(-2, -2).apply { leftMargin = px(16); rightMargin = px(16); bottomMargin = px(8) } }   // mała pastylka zamiast dużego paska
        val lockNote = TextView(a).apply { text = "🔒 " + t("Rozmowy szyfrowane – tylko między Wami", "Chats are encrypted – only between you"); textSize = 12f; setTextColor(dim); gravity = Gravity.CENTER; setPadding(0, px(14), 0, px(150)) }   // dół z miejscem na przyciski ＋ i 📤
        fun fill() {
            val nr = k.noRelay
            netBar.text = if (k.away) t("🌍 Poza domem – przez internet", "🌍 Away from home – via internet") + (k.awayVia?.let { t(" (przez $it)", " (through $it)") } ?: "")
                else if (nr != null) t("⚠ Poza domem – żaden serwer nie odpowiada: ", "⚠ Away from home – no server answers: ") + nr
                else t("🏠 W domu – sieć domowa", "🏠 At home – home network")
            netBar.background = bg(if (k.away) Color.rgb(0x25, 0x63, 0xEB) else if (nr != null) Color.rgb(0xDC, 0x26, 0x26) else Color.rgb(0x16, 0xA3, 0x4A), 12)
            rows.removeAllViews()
            if (k.contacts.isEmpty()) rows.addView(TextView(a).apply {
                text = t("Brak kontaktów.\n\nStuknij „➕ Dodaj”, gdy drugie urządzenie ma otwarty komunikator Velivo (telefon: przeglądarka albo klawiatura Velivo, komputer: Velivo na Windows) w tej samej sieci Wi-Fi.",
                    "No contacts yet.\n\nTap “➕ Add” while the other device has Velivo messenger open (phone: Velivo browser or keyboard, computer: Velivo for Windows) on the same Wi-Fi.")
                setTextColor(dim); textSize = 15f; setPadding(px(10), px(24), px(10), px(8))
            })
            if (k.contacts.isEmpty()) rows.addView(pill("📝 " + t("Załóż konto na serwerze", "Create an account on a server"), t("Imię, numer telefonu i PIN – jak w Signalu", "Name, phone number and PIN – like Signal")) { registerAccount() }, LinearLayout.LayoutParams(-1, px(52)).apply { bottomMargin = px(8) })
            if (k.contacts.isEmpty()) rows.addView(pill("♻ " + t("Mam już konto – przywróć z serwera", "I already have an account – restore from the server"), t("Nowy albo wyczyszczony telefon: kontakty i rozmowy wracają z Twojego serwera", "New or reset phone: contacts and chats come back from your server")) { restoreAccount() }, LinearLayout.LayoutParams(-1, px(52)))
            if (who.isNotBlank() && found().isEmpty()) rows.addView(TextView(a).apply { text = t("Nie ma osoby: ", "No contact: ") + who; setTextColor(dim); textSize = 16f; setPadding(px(10), px(16), px(10), px(8)) })
            for (c in found().sortedWith(compareByDescending<Komunikator.Contact> { k.pinned(it.id) }.thenByDescending { k.online(it.id) }.thenByDescending { k.chat(it.id).lastOrNull()?.ts ?: 0L })) {   // 0L - ten sam typ co czas (Int z Long = awaria sortowania)   // 📌 przypięte na górze
                val n = k.unread(c.id); val last = k.chat(c.id).lastOrNull(); val on = k.online(c.id)
                val av = avatar(c, on).apply { layoutParams = android.widget.FrameLayout.LayoutParams(px(46), px(46)) }
                val dot = android.widget.FrameLayout(a).apply {   // jak WhatsApp: duże zdjęcie, w sieci - zielona kropka w rogu
                    layoutParams = LinearLayout.LayoutParams(px(46), px(46)).apply { rightMargin = px(14) }; addView(av)
                    if (on) addView(View(a).apply { background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(green); setStroke(px(2), pal().bg1) }; layoutParams = android.widget.FrameLayout.LayoutParams(px(15), px(15), Gravity.END or Gravity.BOTTOM) })
                }
                val name = TextView(a).apply {
                    text = android.text.SpannableStringBuilder((if (k.pinned(c.id)) "📌 " else "") + c.name + if (k.muted(c.id)) " 🔕" else "").apply {
                    }; textSize = 17f; setTextColor(ink); if (n > 0) setTypeface(typeface, android.graphics.Typeface.BOLD); maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END; layoutParams = LinearLayout.LayoutParams(0, -2, 1f) }
                val time = TextView(a).apply { text = last?.let { when_(it.ts) } ?: ""; textSize = 12f; setTextColor(if (n > 0) green else dim) }
                val top = LinearLayout(a).apply { gravity = Gravity.CENTER_VERTICAL; addView(name); addView(time) }
                val snippet = TextView(a).apply {
                    val dr = k.draft(c.id)   // ✏ niedokończona wiadomość - jak w WhatsApp
                    text = if (k.typing(c.id)) android.text.SpannableString("✍ " + t("pisze…", "typing…")).apply { setSpan(android.text.style.ForegroundColorSpan(green), 0, length, 0) }   // jak w WhatsApp - „pisze…” na liście
                        else if (dr.isNotEmpty()) android.text.SpannableString("✏ " + t("Szkic: ", "Draft: ") + dr.replace('\n', ' ')).apply { setSpan(android.text.style.ForegroundColorSpan(green), 0, length, 0) }
                        else last?.let { m -> android.text.SpannableStringBuilder().apply {
                            // ✓ wysłana, ✓✓ doręczona, ✓✓ niebieskie przeczytana
                            if (m.mine) { append("\uFFFC "); setSpan(android.text.style.ImageSpan(VStan(VStan.of(m.read, m.ok, m.text), dim, (14f * fs * resources.displayMetrics.scaledDensity).toInt()), android.text.style.DynamicDrawableSpan.ALIGN_CENTER), 0, 1, 0) }
                            append(m.text.replace('\n', ' '))
                        } } ?: (if (on) t("w sieci", "online") else t("poza siecią", "offline"))
                    textSize = 14f * fs; setTextColor(dim); maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END; layoutParams = LinearLayout.LayoutParams(0, -2, 1f)
                }
                val badge = TextView(a).apply { text = n.toString(); textSize = 12f; setTextColor(Color.BLACK); gravity = Gravity.CENTER; minWidth = px(22); setPadding(px(6), px(1), px(6), px(1)); background = bg(green, 11); visibility = if (n > 0) View.VISIBLE else View.GONE }
                val bottom = LinearLayout(a).apply { gravity = Gravity.CENTER_VERTICAL; addView(snippet); addView(badge) }
                val text = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; layoutParams = LinearLayout.LayoutParams(0, -2, 1f); addView(top); addView(bottom) }
                rows.addView(LinearLayout(a).apply {
                    gravity = Gravity.CENTER_VERTICAL; setPadding(px(6), px(10), px(6), px(10))   // bez kafelka - czysty wiersz jak w WhatsApp
                    background = android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf(Color.argb(50, 128, 128, 128)), null, GradientDrawable().apply { setColor(Color.WHITE); cornerRadius = px(12).toFloat() })
                    layoutParams = LinearLayout.LayoutParams(-1, -2)
                    addView(dot)
                    addView(text)
                    contentDescription = t("Rozmowa z ", "Chat with ") + c.name + " - " + (if (on) t("w sieci", "online") else t("poza siecią", "offline")) + if (n > 0) ", " + t("nowe: ", "new: ") + n else ""
                    setOnClickListener { openChat(c) }
                    setOnLongClickListener { manage(c); true }
                })
            }
            if (k.contacts.isNotEmpty()) rows.addView(lockNote)
        }
        fill()
        listRefresh = { if (chatWith == null) fill() }
        val close = icon("✕", t("Zamknij", "Close")) { if (embedded) a.moveTaskToBack(true) else screen?.dismiss() }
        val title = LinearLayout(a).apply {   // „Velivo” w kolorach Velivo (fiolet → niebieski), miękka czcionka; pod spodem autor
            orientation = LinearLayout.VERTICAL; layoutParams = LinearLayout.LayoutParams(0, -2, 1f); setPadding(px(10), 0, px(4), 0)
            addView(TextView(a).apply {
                text = "Velivo"; textSize = 26f; maxLines = 1; letterSpacing = 0.02f
                typeface = android.graphics.Typeface.create("sans-serif-medium", android.graphics.Typeface.NORMAL)
                setTextColor(Color.rgb(0x8B, 0x5C, 0xF6))
                paint.shader = android.graphics.LinearGradient(0f, 0f, paint.measureText("Velivo"), 0f, Color.rgb(0xA7, 0x8B, 0xFA), Color.rgb(0x3B, 0x82, 0xF6), android.graphics.Shader.TileMode.CLAMP)
            })
            addView(TextView(a).apply { text = t("Komunikator", "Messenger") + " · © 2026 Velivo Labs - MichAel. " + t("Wszelkie prawa zastrzeżone.", "All rights reserved."); textSize = 12f; setTextColor(dim); maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END })
        }
        lateinit var bell: TextView
        fun bellLabel() { bell.text = if (k.background) "🔔" else "🔕"; bell.contentDescription = t("Wiadomości, gdy Velivo zamknięte: ", "Messages while Velivo is closed: ") + (if (k.background) t("wł.", "on") else t("wył.", "off")); bell.tooltipText = bell.contentDescription }
        bell = icon("🔔", "") { k.background = !k.background; bellLabel(); Toast.makeText(a, bell.contentDescription, Toast.LENGTH_SHORT).show() }
        bellLabel()
        val palette = icon("🎨", t("Motyw komunikatora", "Messenger theme")) { chooseTheme() }
        val access = icon("♿", t("Ułatwienia: duże litery, czytanie na głos, błysk przy dzwonku", "Accessibility: big text, read aloud, flash on ring")) { accessibility() }
        val me: View = k.photo(k.myId)?.let { f -> decode(f.path, px(40)) }?.let { b -> android.widget.ImageView(a).apply {   // 👤 moje zdjęcie profilowe zamiast ludzika, gdy jest
            setImageBitmap(b); scaleType = android.widget.ImageView.ScaleType.CENTER_CROP; clipToOutline = true; outlineProvider = android.view.ViewOutlineProvider.BACKGROUND
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.GRAY) }; contentDescription = t("Mój profil: zdjęcie i blokada", "My profile: photo and lock"); tooltipText = contentDescription
            layoutParams = LinearLayout.LayoutParams(px(38), px(38)).apply { leftMargin = px(4); rightMargin = px(4) }; setOnClickListener { profile() }
        } } ?: icon("👤", t("Mój profil: zdjęcie i blokada", "My profile: photo and lock")) { profile() }
        val logo = android.widget.ImageView(a).apply { setImageDrawable(runCatching { a.packageManager.getApplicationIcon(a.packageName) }.getOrNull()); contentDescription = "Velivo"; layoutParams = LinearLayout.LayoutParams(px(40), px(40)).apply { leftMargin = px(14) } }   // logo Velivo (ikona aplikacji - ta sama w Komunikatorze, przeglądarce i klawiaturze)
        val more = icon("⋮", t("Więcej: ułatwienia, motyw, powiadomienia", "More: accessibility, theme, notifications"), 24f) {   // jak WhatsApp: mniej ikon u góry, reszta w ⋮
            val sizes = floatArrayOf(0.9f, 1f, 1.15f, 1.3f, 1.5f); val sizeNames = arrayOf(t("Mała", "Small"), t("Normalna", "Normal"), t("Większa", "Larger"), t("Duża", "Big"), t("Bardzo duża", "Very big"))
            val cur = sizes.indices.minByOrNull { kotlin.math.abs(sizes[it] - k.textScale) } ?: 1
            Dlg().setItems(arrayOf("🔠 " + t("Wielkość liter w rozmowach: ", "Text size in chats: ") + sizeNames[cur], access.contentDescription.toString().let { "♿ $it" }, "🎨 " + palette.contentDescription, (if (k.background) "🔔 " else "🔕 ") + bell.contentDescription) + (if (k.bubbleIntent != null && android.os.Build.VERSION.SDK_INT >= 30) arrayOf("🫧 " + if (k.bubblesOff) t("Bąbelki: wyłączone – stuknij, aby włączyć", "Bubbles: off – tap to turn on") else t("Bąbelki: włączone – stuknij, aby wyłączyć", "Bubbles: on – tap to turn off")) else emptyArray())) { _, i ->
                if (i == 4) { k.bubblesOff = !k.bubblesOff; if (k.bubblesOff) k.closeBubbles(); Toast.makeText(a, if (k.bubblesOff) t("Bąbelki wyłączone – otwarte zniknęły, nowe się nie pojawią", "Bubbles off – open ones closed, no new ones") else t("Bąbelki włączone", "Bubbles on"), Toast.LENGTH_LONG).show(); return@setItems }
                when (i) {
                    0 -> Dlg().setTitle("🔠 " + t("Wielkość liter w rozmowach", "Text size in chats")).setSingleChoiceItems(sizeNames, cur) { d, j -> d.dismiss(); k.textScale = sizes[j]; show() }.show()
                    1 -> accessibility(); 2 -> chooseTheme(); else -> { k.background = !k.background; bellLabel(); Toast.makeText(a, bell.contentDescription, Toast.LENGTH_SHORT).show() } }
            }.show()
        }
        val head = LinearLayout(a).apply { gravity = Gravity.CENTER_VERTICAL; setPadding(0, px(8), px(8), px(4)); addView(logo); addView(title); addView(me); addView(more); addView(close) }
        lateinit var search: EditText
        fun openFound(say: Boolean) {
            val f = found()
            if (f.size == 1) { if (say) speak(t("Rozmowa z ", "Chat with ") + spokenName(f[0].name)); openChat(f[0]) }
            else if (say) speak(if (f.isEmpty()) t("Nie ma osoby ", "No contact ") + who else t("Pasuje ", "Matching ") + f.size + ": " + f.joinToString(", ") { it.name })
        }
        search = EditText(a).apply {
            hint = "🔍 " + t("Szukaj osoby", "Find a person"); contentDescription = t("Szukaj osoby – wpisz imię", "Find a person – type a name"); setSingleLine(true)
            imeOptions = android.view.inputmethod.EditorInfo.IME_ACTION_SEARCH; textSize = 17f * fs; setTextColor(ink); setHintTextColor(dim)
            background = GradientDrawable().apply { setColor(pal().input); cornerRadius = px(22).toFloat(); setStroke(px(1), pal().border) }; setPadding(px(16), px(10), px(16), px(10))
            layoutParams = LinearLayout.LayoutParams(0, -2, 1f)
            addTextChangedListener(object : android.text.TextWatcher { override fun beforeTextChanged(x: CharSequence?, s: Int, c: Int, n: Int) {}; override fun onTextChanged(x: CharSequence?, s: Int, b: Int, c: Int) {}
                override fun afterTextChanged(e: android.text.Editable?) { who = e?.toString().orEmpty(); fill() } })
            setOnEditorActionListener { _, _, _ -> openFound(true); true }
        }
        val voice = icon("🎤", t("Powiedz imię osoby, do której chcesz pisać", "Say the name of the person you want to message"), 24f) {
            if (a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) != android.content.pm.PackageManager.PERMISSION_GRANTED) { a.requestPermissions(arrayOf(android.Manifest.permission.RECORD_AUDIO), 4715); return@icon }
            if (!android.speech.SpeechRecognizer.isRecognitionAvailable(a)) { Toast.makeText(a, t("Brak rozpoznawania mowy w telefonie", "No speech recognition on this phone"), Toast.LENGTH_LONG).show(); return@icon }
            val r = android.speech.SpeechRecognizer.createSpeechRecognizer(a)
            r.setRecognitionListener(object : android.speech.RecognitionListener {
                override fun onResults(b: android.os.Bundle) { r.destroy(); b.getStringArrayList(android.speech.SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()?.let { search.setText(it); openFound(true) } }
                override fun onError(e: Int) { r.destroy(); speak(t("Nie usłyszałem. Stuknij mikrofon i powiedz imię.", "I did not hear. Tap the microphone and say the name.")) }
                override fun onReadyForSpeech(p: android.os.Bundle?) { Toast.makeText(a, "🎤 " + t("Powiedz imię…", "Say the name…"), Toast.LENGTH_SHORT).show() }
                override fun onBeginningOfSpeech() {}; override fun onRmsChanged(v: Float) {}; override fun onBufferReceived(b: ByteArray?) {}; override fun onEndOfSpeech() {}
                override fun onPartialResults(b: android.os.Bundle?) {}; override fun onEvent(t0: Int, b: android.os.Bundle?) {}
            })
            r.startListening(android.content.Intent(android.speech.RecognizerIntent.ACTION_RECOGNIZE_SPEECH).putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE_MODEL, android.speech.RecognizerIntent.LANGUAGE_MODEL_FREE_FORM))
        }
        val find = LinearLayout(a).apply { gravity = Gravity.CENTER_VERTICAL; setPadding(px(10), 0, px(10), px(6)); addView(search); addView(voice) }
        val fab = TextView(a).apply {   // ＋ dodaj kontakt i 📤 wyślij pliki - pływające w prawym dolnym rogu, jak w WhatsApp
            text = "+"; textSize = 30f; gravity = Gravity.CENTER; setTextColor(Color.rgb(6, 33, 15)); setTypeface(typeface, android.graphics.Typeface.BOLD); background = bg(green, 18); elevation = px(6).toFloat()
            contentDescription = t("Dodaj kontakt – obok Ciebie albo gdziekolwiek przez internet", "Add a contact – next to you or anywhere via internet"); tooltipText = contentDescription; setOnClickListener { addChoice() }
            layoutParams = android.widget.FrameLayout.LayoutParams(px(60), px(60), Gravity.END or Gravity.BOTTOM).apply { rightMargin = px(18); bottomMargin = px(18) }
        }
        val sendFab = TextView(a).apply {
            text = "📤"; textSize = 20f; gravity = Gravity.CENTER; background = bg(pal().button, 14); elevation = px(4).toFloat()
            contentDescription = t("Wyślij pliki – do osoby z komunikatora (w domu i poza domem)", "Send files – to a messenger contact (at home and away)"); tooltipText = contentDescription; setOnClickListener { attachTo = null; pickFiles() }
            layoutParams = android.widget.FrameLayout.LayoutParams(px(50), px(50), Gravity.END or Gravity.BOTTOM).apply { rightMargin = px(23); bottomMargin = px(92) }
        }
        root.removeAllViews()
        root.addView(LinearLayout(a).apply {
            orientation = LinearLayout.VERTICAL
            addView(head); addView(netBar); if (k.contacts.size > 1) addView(find)
            addView(android.widget.FrameLayout(a).apply { layoutParams = LinearLayout.LayoutParams(-1, 0, 1f); addView(ScrollView(a).apply { addView(rows) }); addView(sendFab); addView(fab) })
        })
    }

    // 🔗 mój adres: link dla każdego (prośba → Dodaj / Odrzuć u mnie); „Zmień” - stary link przestaje działać
    private fun myAddress(reset: Boolean = false) {
        val link = k.myAddress(reset) ?: run { Toast.makeText(a, t("Potrzebny pośrednik (np. NUCBOX) w kontaktach – połącz się z nim raz w domu", "A relay (e.g. NUCBOX) is needed in contacts – connect to it once at home"), Toast.LENGTH_LONG).show(); return }
        val tv = TextView(a).apply { text = link; setTextIsSelectable(true); textSize = 13f; setPadding(px(20), px(10), px(20), px(4)); setTextColor(ink) }
        Dlg().setTitle("🔗 " + t("Mój adres Velivo", "My Velivo address"))
            .setMessage(t("Daj go każdemu, kto ma Velivo – wyśle Ci prośbę, a Ty zdecydujesz: Dodaj / Odrzuć. Dostanie tylko komunikator (bez Twojej sieci domowej).",
                "Give it to anyone with Velivo – they send you a request and you decide: Add / Decline. They get the messenger only (not your home network)."))
            .setView(tv)
            .setPositiveButton("📤 " + t("Udostępnij", "Share")) { _, _ -> runCatching { a.startActivity(android.content.Intent.createChooser(android.content.Intent(android.content.Intent.ACTION_SEND).setType("text/plain").putExtra(android.content.Intent.EXTRA_TEXT, t("Dodaj mnie w Velivo (➕ Dodaj → 🔗 Mam od kogoś adres): ", "Add me in Velivo (➕ Add → 🔗 I have someone's address): ") + link), null)) } }
            .setNeutralButton("🔄 " + t("Zmień", "Change")) { _, _ -> myAddress(true) }
            .setNegativeButton(android.R.string.cancel, null).show()
    }
    private fun haveAddress() {
        val e = EditText(a).apply { hint = "VELIVO-KONTAKT:… / VELIVO1:…"; minLines = 2
            runCatching { a.getSystemService(android.content.ClipboardManager::class.java)?.primaryClip?.getItemAt(0)?.coerceToText(a)?.toString()?.takeIf { it.contains("VELIVO-KONTAKT:") || it.contains("VELIVO1:") }?.let { setText(it.trim()) } } }   // skopiowany adres - już wpisany
        Dlg().setTitle("🔗 " + t("Wklej adres albo zaproszenie", "Paste an address or invitation")).setView(e)
            .setPositiveButton(t("Dodaj", "Add")) { _, _ ->
                if (e.text.contains("VELIVO1:")) { joinWith(e.text.toString()); return@setPositiveButton }   // jednorazowe zaproszenie (starsze Velivo)
                val ok = k.requestByLink(e.text.toString().substringAfter("VELIVO-KONTAKT:", "").let { if (it.isEmpty()) e.text.toString() else "VELIVO-KONTAKT:$it" }.trim())
                Toast.makeText(a, if (ok) "👤 " + t("Prośba wysłana – kontakt pojawi się, gdy ta osoba ją przyjmie", "Request sent – the contact appears when they accept") else t("To nie jest adres Velivo", "This is not a Velivo address"), Toast.LENGTH_LONG).show()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }

    // 👤 połączenie znajomych: np. mama i GPD znają się z domu, ale nie dodały się - teraz zostaną kontaktami także poza domem
    private fun introduce() {
        val cs = k.contacts.filter { !it.isGroup }
        if (cs.size < 2) { Toast.makeText(a, t("Potrzeba co najmniej 2 kontaktów", "At least 2 contacts are needed"), Toast.LENGTH_LONG).show(); return }
        val pick = BooleanArray(cs.size)
        Dlg().setTitle("👤 " + t("Kogo połączyć ze sobą?", "Who should be connected?"))
            .setMultiChoiceItems(cs.map { it.name }.toTypedArray(), pick) { _, i, on -> pick[i] = on }
            .setPositiveButton(t("Połącz", "Connect")) { _, _ ->
                val ids = cs.filterIndexed { i, _ -> pick[i] }.map { it.id }
                if (ids.size < 2) return@setPositiveButton
                k.introduce(ids)
                Toast.makeText(a, "👤 " + t("Wysłano – dodadzą się, gdy będą w sieci (także przez skrzynkę 📬)", "Sent – they will be added when online (also via the 📬 mailbox)"), Toast.LENGTH_LONG).show()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }

    // 👥 nowa grupa: nazwa i osoby z kontaktów; pierwsza wiadomość tworzy grupę u wszystkich
    private fun newGroup() {
        val cs = k.contacts.filter { !it.isGroup }
        if (cs.size < 2) { Toast.makeText(a, t("Do grupy potrzeba co najmniej 2 kontaktów", "A group needs at least 2 contacts"), Toast.LENGTH_LONG).show(); return }
        val pick = BooleanArray(cs.size)
        Dlg().setTitle("👥 " + t("Kto w grupie?", "Who is in the group?"))
            .setMultiChoiceItems(cs.map { it.name }.toTypedArray(), pick) { _, i, on -> pick[i] = on }
            .setPositiveButton(t("Dalej", "Next")) { _, _ ->
                val ids = cs.filterIndexed { i, _ -> pick[i] }.map { it.id }
                if (ids.isEmpty()) return@setPositiveButton
                val e = EditText(a).apply { setSingleLine(); hint = t("np. Rodzina", "e.g. Family") }
                Dlg().setTitle("👥 " + t("Nazwa grupy", "Group name")).setView(e)
                    .setPositiveButton(t("Utwórz", "Create")) { _, _ -> openChat(k.newGroup(e.text.toString().trim().ifEmpty { t("Grupa", "Group") }.take(64), ids)) }
                    .setNegativeButton(android.R.string.cancel, null).show()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }

    private fun addChoice() {
        Dlg().setTitle("➕ " + t("Dodaj kontakt", "Add contact"))
            .setItems(arrayOf("📱 " + t("Ktoś obok mnie (ta sama sieć Wi-Fi)", "Someone next to me (same Wi-Fi)"), "📤 " + t("Mój adres – wyślij komuś (działa wszędzie)", "My address – send to someone (works anywhere)"),
                "🔗 " + t("Mam od kogoś adres albo zaproszenie…", "I have someone's address or invitation…"), "👥 " + t("Nowa grupa…", "New group…"), "👤 " + t("Połącz moich znajomych ze sobą…", "Connect my contacts with each other…"),
                "🔎 " + t("Znajdź po numerze telefonu…", "Find by phone number…"))) { _, i ->
                when (i) { 0 -> addContact(); 1 -> myAddress(); 2 -> haveAddress(); 3 -> newGroup(); 4 -> introduce(); else -> findNumber() }
            }.setNegativeButton(android.R.string.cancel, null).show()
    }

    // ♻ nowy / wyczyszczony telefon: link „Mój adres” od kogoś z rodziny (prowadzi do serwera) → właściciel serwera potwierdza → konto, kontakty i rozmowy wracają
    fun restoreAccount() {
        val nr = NrField(t("Twój numer telefonu", "Your phone number"))
        val pin = EditText(a).apply { hint = t("Twój PIN", "Your PIN"); inputType = android.text.InputType.TYPE_CLASS_NUMBER or android.text.InputType.TYPE_NUMBER_VARIATION_PASSWORD; setSingleLine(true) }
        val link = EditText(a).apply { hint = t("adres serwera – puste = szukaj w domowym Wi-Fi", "server address – empty = search the home Wi-Fi"); setSingleLine(true)
            runCatching { a.getSystemService(android.content.ClipboardManager::class.java)?.primaryClip?.getItemAt(0)?.coerceToText(a)?.toString()?.takeIf { it.contains("VELIVO-KONTAKT:") }?.let { setText(it.trim()) } } }
        val box = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(20), px(8), px(20), 0); addView(nr.view); addView(pin); addView(link) }
        Dlg().setTitle("♻ " + t("Przywróć z serwera", "Restore from the server"))
            .setMessage(t("Wpisz swój numer telefonu i PIN (ustawione na starym telefonie) – serwer rozpozna Cię i odda kontakty i rozmowy. W domowym Wi-Fi adres zostaw pusty, poza domem wpisz adres domu (np. mojdom.ddns.net). Bez numeru i PIN-u – właściciel serwera potwierdza na komputerze.",
                "Enter your phone number and PIN (set on the old phone) – the server recognises you and gives back contacts and chats. On the home Wi-Fi leave the address empty, away enter the home address (e.g. mojdom.ddns.net). Without number and PIN – the server owner confirms on the computer."))
            .setView(box)
            .setPositiveButton(t("Przywróć", "Restore")) { _, _ ->
                val stop = java.util.concurrent.atomic.AtomicBoolean()
                val wait = Dlg().setTitle("♻").setMessage(t("Łączę z serwerem…", "Connecting to the server…")).setNegativeButton(android.R.string.cancel) { _, _ -> stop.set(true) }.setCancelable(false).show()
                Thread {
                    val r = k.serverRestore(link.text.toString(), nr.full(), pin.text.toString(), { m -> a.runOnUiThread { wait.setMessage(m) } }, { stop.get() })
                    a.runOnUiThread { runCatching { wait.dismiss() }; Toast.makeText(a, if (r == "ok") t("♻ Konto przywrócone – kontakty i rozmowy wróciły", "♻ Account restored – contacts and chats are back") else r, Toast.LENGTH_LONG).show(); if (r == "ok") show() }
                }.start()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }
    // ☎ numer z kierunkowym: pole kraju (+44, +48… - z karty SIM) i numer; numer zaczęty od + albo 00 - bez zmian, zero na początku numeru krajowego pomijane
    private inner class NrField(hintText: String, init: String = "") {
        private val cc = EditText(a).apply { setSingleLine(true); inputType = android.text.InputType.TYPE_CLASS_PHONE; hint = "+48"; setText(defaultCc()); contentDescription = t("Numer kierunkowy kraju", "Country code") }
        private val nr = EditText(a).apply { setSingleLine(true); inputType = android.text.InputType.TYPE_CLASS_PHONE; hint = hintText; setText(init) }
        val view = LinearLayout(a).apply { addView(cc, LinearLayout.LayoutParams(px(84), -2)); addView(nr, LinearLayout.LayoutParams(0, -2, 1f)) }
        fun full(): String {
            val n = nr.text.toString().trim(); if (n.startsWith("+") || n.startsWith("00")) return n
            val d = n.filter { it.isDigit() }.trimStart('0'); val c = cc.text.toString().filter { it.isDigit() }
            return if (d.isEmpty() || c.isEmpty()) "" else "+$c $d"
        }
    }
    private fun defaultCc(): String {
        val iso = runCatching { a.getSystemService(android.telephony.TelephonyManager::class.java)?.let { tm -> tm.simCountryIso.ifEmpty { tm.networkCountryIso } } }.getOrNull().orEmpty().ifEmpty { Locale.getDefault().country }.lowercase(Locale.ROOT)
        return "+" + (mapOf("pl" to 48, "gb" to 44, "uk" to 44, "ie" to 353, "de" to 49, "nl" to 31, "be" to 32, "fr" to 33, "es" to 34, "it" to 39, "at" to 43, "ch" to 41, "cz" to 420, "sk" to 421,
            "ua" to 380, "lt" to 370, "no" to 47, "se" to 46, "dk" to 45, "us" to 1, "ca" to 1)[iso] ?: 48)
    }
    // 📝 konto na serwerze (jak w Signalu): imię, numer, PIN (2 razy) i adres serwera (puste = domowe Wi-Fi)
    private fun registerAccount() {
        val pinType = android.text.InputType.TYPE_CLASS_NUMBER or android.text.InputType.TYPE_NUMBER_VARIATION_PASSWORD
        val name = EditText(a).apply { hint = t("Twoje imię (widzą je znajomi)", "Your name (friends see it)"); setSingleLine(true) }
        val nr = NrField(t("Twój numer telefonu", "Your phone number"))
        val p1 = EditText(a).apply { hint = t("Wymyśl PIN (min. 4 cyfry)", "Make up a PIN (min. 4 digits)"); inputType = pinType; setSingleLine(true) }
        val p2 = EditText(a).apply { hint = t("PIN jeszcze raz", "PIN again"); inputType = pinType; setSingleLine(true) }
        val addr = EditText(a).apply { hint = t("adres serwera, np. mojdom.ddns.net (puste = domowe Wi-Fi)", "server address, e.g. mojdom.ddns.net (empty = home Wi-Fi)"); setSingleLine(true) }
        val box = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(20), px(8), px(20), 0); listOf(name, nr.view, p1, p2, addr).forEach { addView(it) } }
        Dlg().setTitle("📝 " + t("Załóż konto na serwerze", "Create an account on a server"))
            .setMessage(t("Jak w Signalu: konto na serwerze kogoś z rodziny. Znajomi znajdą Cię po numerze, a na nowym telefonie numer i PIN przywrócą konto i rozmowy. Zapamiętaj PIN.",
                "Like Signal: an account on a family member's server. Friends find you by number, and on a new phone the number and PIN restore the account and chats. Remember the PIN."))
            .setView(box)
            .setPositiveButton(t("Załóż", "Create")) { _, _ ->
                if (p1.text.toString().trim() != p2.text.toString().trim()) { Toast.makeText(a, t("PIN-y się różnią – wpisz jeszcze raz", "The PINs differ – try again"), Toast.LENGTH_LONG).show(); return@setPositiveButton }
                val stop = java.util.concurrent.atomic.AtomicBoolean()
                val wait = Dlg().setTitle("📝").setMessage(t("Łączę z serwerem…", "Connecting to the server…")).setNegativeButton(android.R.string.cancel) { _, _ -> stop.set(true) }.setCancelable(false).show()
                Thread {
                    val r = k.register(addr.text.toString(), name.text.toString(), nr.full(), p1.text.toString(), { m -> a.runOnUiThread { wait.setMessage(m) } }, { stop.get() })
                    a.runOnUiThread { runCatching { wait.dismiss() }; Toast.makeText(a, if (r == "ok") t("📝 Konto założone – znajomych dodasz: ➕ → 🔎 Znajdź po numerze", "📝 Account created – add friends: ➕ → 🔎 Find by number") else r, Toast.LENGTH_LONG).show(); if (r == "ok") show() }
                }.start()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }
    // 🔎 znajomy po numerze telefonu - serwer przedstawia was sobie (oboje dostajecie prośbę o kontakt)
    private fun findNumber() {
        val nr = NrField(t("Numer telefonu znajomego", "Your friend's phone number"))
        val box = LinearLayout(a).apply { setPadding(px(20), px(8), px(20), 0); addView(nr.view, LinearLayout.LayoutParams(-1, -2)) }
        Dlg().setTitle("🔎 " + t("Znajdź po numerze telefonu", "Find by phone number"))
            .setMessage(t("Twoje serwery sprawdzą, czy ta osoba ma u nich konto. Jeśli tak – oboje dostaniecie prośbę o kontakt. Jeśli nie – serwer odpisze w rozmowie z nim.",
                "Your servers check whether this person has an account there. If yes – you both get a contact request. If not – the server replies in your chat with it."))
            .setView(box)
            .setPositiveButton(t("Szukaj", "Search")) { _, _ ->
                val n = k.findByNumber(nr.full())
                Toast.makeText(a, if (n > 0) t("🔎 Pytam serwery: ", "🔎 Asking servers: ") + n else t("Wpisz numer (min. 7 cyfr) – i potrzebny jest serwer w kontaktach", "Enter a number (min. 7 digits) – and a server is needed in contacts"), Toast.LENGTH_LONG).show()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }
    // 🔐 numer i PIN: po nich serwer rozpoznaje mnie na nowym telefonie; PIN dwa razy (literówka = konto nie do odzyskania)
    private fun loginSetup() {
        val nr = NrField(t("Twój numer telefonu", "Your phone number"), k.loginNr)
        val p1 = EditText(a).apply { hint = t("Wymyśl PIN (min. 4 cyfry)", "Make up a PIN (min. 4 digits)"); inputType = android.text.InputType.TYPE_CLASS_NUMBER or android.text.InputType.TYPE_NUMBER_VARIATION_PASSWORD; setSingleLine(true) }
        val p2 = EditText(a).apply { hint = t("PIN jeszcze raz", "PIN again"); inputType = android.text.InputType.TYPE_CLASS_NUMBER or android.text.InputType.TYPE_NUMBER_VARIATION_PASSWORD; setSingleLine(true) }
        val box = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(20), px(8), px(20), 0); addView(nr.view); addView(p1); addView(p2) }
        Dlg().setTitle("🔐 " + t("Numer i PIN do nowego telefonu", "Number and PIN for a new phone"))
            .setMessage(t("Po zmianie telefonu wpiszesz ten numer i PIN – serwer rozpozna, że to Ty, i odda Twoje kontakty i rozmowy. Zapamiętaj PIN.",
                "After changing phones you enter this number and PIN – the server recognises you and gives back your contacts and chats. Remember the PIN."))
            .setView(box)
            .setPositiveButton(t("Zapisz", "Save")) { _, _ ->
                val m = when {
                    p1.text.toString().trim() != p2.text.toString().trim() -> t("PIN-y się różnią – nic nie zapisano", "The PINs differ – nothing saved")
                    k.setLogin(nr.full(), p1.text.toString()) -> t("🔐 Zapisano – kopia idzie na serwery", "🔐 Saved – the backup goes to the servers")
                    else -> t("Wpisz numer telefonu i PIN (min. 4 cyfry)", "Enter the phone number and a PIN (min. 4 digits)")
                }
                Toast.makeText(a, m, Toast.LENGTH_LONG).show()
            }.setNegativeButton(android.R.string.cancel, null).show()
    }

    // ✉ kod zaproszenia (VELIVO1:…) od kogoś - połączenie z zapraszającym
    private fun joinWith(code: String) {
        val wait = Dlg().setTitle("✉ " + t("Zaproszenie", "Invitation")).setMessage(t("Łączę z zapraszającym…", "Connecting to the inviter…")).show()
        Thread {
            val r = k.join(code) { c -> a.runOnUiThread { wait.setMessage(t("Kod: $c\n\nZapraszający widzi ten sam kod – czekam, aż przyjmie.", "Code: $c\n\nThe inviter sees the same code – waiting for them to accept.")) } }
            if (r == "ok") { k.upForce = true }
            a.runOnUiThread {
                wait.dismiss()
                Toast.makeText(a, if (r == "ok") t("✉ Dodano kontakt – możecie rozmawiać przez internet", "✉ Contact added – you can chat over the internet") else t("✉ Nie dodano: ", "✉ Not added: ") + r, Toast.LENGTH_LONG).show()
                if (r == "ok") show()
            }
        }.start()
    }

    // 🫧 bąbelek rozmowy; wyłączone w telefonie - ustawienia „Dymki” tej aplikacji z objaśnieniem
    private fun bubble(c: Komunikator.Contact) {
        when (k.showBubble(c)) {
            "" -> Toast.makeText(a, t("🫧 Bąbelek „${c.name}” jest na ekranie – przeciągnij go, gdzie chcesz; na ✕ na dole – zamknij", "🫧 “${c.name}” bubble is on screen – drag it anywhere; onto ✕ at the bottom – close"), Toast.LENGTH_LONG).show()
            "ustawienia" -> {
                Toast.makeText(a, t("Włącz dymki: „Wszystkie rozmowy mogą tworzyć dymki”, potem wróć i wybierz 🫧 jeszcze raz", "Turn on bubbles: “All conversations can bubble”, then come back and choose 🫧 again"), Toast.LENGTH_LONG).show()
                runCatching { a.startActivity(Intent(android.provider.Settings.ACTION_APP_NOTIFICATION_BUBBLE_SETTINGS).putExtra(android.provider.Settings.EXTRA_APP_PACKAGE, a.packageName)) }
            }
            else -> Toast.makeText(a, t("Ten telefon nie pokazuje bąbelków (potrzebny Android 11 i dymki włączone przez producenta)", "This phone doesn't show bubbles (needs Android 11 and bubbles enabled by the maker)"), Toast.LENGTH_LONG).show()
        }
    }

    private fun manage(c: Komunikator.Contact) {
        val items = arrayOf("✏ " + t("Zmień nazwę", "Rename"), "🗑 " + t("Usuń kontakt i rozmowę", "Delete contact and chat"),
            if (k.pinned(c.id)) "📌 " + t("Odepnij", "Unpin") else "📌 " + t("Przypnij na górze", "Pin to top"),
            if (k.muted(c.id)) "🔔 " + t("Wyłącz wyciszenie", "Unmute") else "🔕 " + t("Wycisz…", "Mute…"),
            "⏳ " + t("Znikające wiadomości…", "Disappearing messages…"), "💾 " + t("Eksport rozmowy (TXT)", "Export chat (TXT)")) + if (c.isGroup) emptyArray() else arrayOf("🛡 " + t("Kod bezpieczeństwa", "Safety code"), "📋 " + t("Wspólny schowek z tym urządzeniem: ", "Shared clipboard with this device: ") + if (k.clipOn(c.id)) t("wł.", "on") else t("wył.", "off")) + arrayOf("🧹 " + t("Wyczyść rozmowę…", "Clear chat…"), "♿ " + t("Ułatwienia: niewidomi, niesłyszący, brajl", "Accessibility: blind, deaf, Braille")) +
            if (k.bubbleIntent != null && android.os.Build.VERSION.SDK_INT >= 30) (if (k.bubblesOff) arrayOf("🫧 " + t("Włącz bąbelki", "Turn bubbles on")) else arrayOf(if (k.bubbleShown(c.id)) "🫧 " + t("Bąbelek tej rozmowy jest na ekranie – stuknij, aby go zamknąć", "This chat's bubble is on screen – tap to close it") else "🫧 " + t("Bąbelek na ekranie (rozmowa nad innymi aplikacjami)", "Chat bubble (over other apps)"), "🫧 " + t("Wyłącz bąbelki (wszystkie rozmowy)", "Turn bubbles off (all chats)"))) else emptyArray()
        Dlg().setTitle(c.name).setItems(items) { _, i ->
            if (items[i].startsWith("🫧")) {
                when {
                    k.bubblesOff -> { k.bubblesOff = false; Toast.makeText(a, t("Bąbelki włączone", "Bubbles on"), Toast.LENGTH_SHORT).show() }
                    items[i].contains(t("Wyłącz", "off")) -> { k.bubblesOff = true; k.closeBubbles(); Toast.makeText(a, t("Bąbelki wyłączone – otwarte zniknęły, nowe się nie pojawią", "Bubbles off – open ones closed, no new ones"), Toast.LENGTH_LONG).show() }
                    items[i].contains(t("zamknąć", "close")) -> { k.closeBubble(c.id); Toast.makeText(a, t("Bąbelek zamknięty", "Bubble closed"), Toast.LENGTH_SHORT).show() }
                    else -> bubble(c)
                }
                return@setItems
            }
            if (items[i].startsWith("♿")) { accessibility(); return@setItems }
            if (items[i].startsWith("🧹")) { clearChat(c); return@setItems }
            if (i == 2) { k.setPinned(c.id, !k.pinned(c.id)); return@setItems }
            if (i == 7) { k.setClip(c.id, !k.clipOn(c.id))
                Toast.makeText(a, "📋 " + (if (k.clipOn(c.id)) t("Wspólny schowek z „${c.name}” włączony – włącz go też tam. Kopie z telefonu wysyła klawiatura Velivo.", "Shared clipboard with “${c.name}” on – turn it on there too. Copies from the phone are sent by the Velivo keyboard.") else t("Wspólny schowek wyłączony", "Shared clipboard off")), Toast.LENGTH_LONG).show(); return@setItems }
            if (i == 3) {
                if (k.muted(c.id)) k.mute(c.id, 0)
                else { val ms = longArrayOf(8 * 3600000L, 7 * 86400000L, Long.MAX_VALUE)
                    Dlg().setTitle("🔕 " + c.name).setItems(arrayOf(t("8 godzin", "8 hours"), t("Tydzień", "A week"), t("Zawsze", "Always"))) { _, j -> k.mute(c.id, ms[j]) }.show() }
                return@setItems
            }
            if (i == 4) {
                val hs = intArrayOf(0, 24, 7 * 24, 90 * 24)
                Dlg().setTitle("⏳ " + t("Znikające wiadomości – u obu stron", "Disappearing messages – for both sides"))
                    .setSingleChoiceItems(arrayOf(t("Wyłączone", "Off"), "24 h", t("7 dni", "7 days"), t("90 dni", "90 days")), hs.indexOf(k.ttl(c.id)).coerceAtLeast(0)) { d, j -> d.dismiss(); Thread { k.setTtl(c, hs[j]) }.start() }.show()
                return@setItems
            }
            if (i == 5) { exportChat(c); return@setItems }
            if (i == 6) {
                Dlg().setTitle("🛡 " + t("Kod bezpieczeństwa", "Safety code") + " – " + c.name)
                    .setMessage(k.safety(c) + "\n\n" + t("Porównajcie ten kod (u ${c.name}: menu rozmowy z Tobą). Ten sam = rozmowa szyfrowana tylko między Wami, nikt się nie podszywa.",
                        "Compare this code (on ${c.name}'s device: your chat menu). The same = the chat is encrypted only between you, no one is impersonating."))
                    .setPositiveButton(android.R.string.ok, null).show()
                return@setItems
            }
            if (i == 0) {
                val e = EditText(a).apply { setText(c.name); setSingleLine(); hint = c.device }
                Dlg().setTitle(t("Nazwa", "Name")).setMessage(t("Urządzenie: ", "Device: ") + c.device + t("\nPuste pole – nazwa urządzenia", "\nEmpty field – device name")).setView(e)
                    .setPositiveButton(android.R.string.ok) { _, _ -> k.rename(c, e.text.toString()) }
                    .setNegativeButton(android.R.string.cancel, null).show()
            } else Dlg().setMessage(t("Usunąć „${c.name}” i całą rozmowę?", "Delete “${c.name}” and the whole chat?"))
                .setPositiveButton(t("Usuń", "Delete")) { _, _ -> k.remove(c) }.setNegativeButton(android.R.string.cancel, null).show()
        }.show()
    }

    // 🧹 wyczyść rozmowę: pliki do Pobranych (zostają w telefonie) albo usunięte; kontakt zostaje
    private fun clearChat(c: Komunikator.Contact) {
        fun go(del: Boolean) = Thread {
            var n = 0
            k.clearChat(c).forEach { p -> if (del || toDownloads(p) != null) { java.io.File(p).delete(); n++ } }
            a.runOnUiThread { Toast.makeText(a, "🧹 " + (if (del) t("Rozmowa wyczyszczona, usunięte pliki: ", "Chat cleared, files deleted: ") else t("Rozmowa wyczyszczona, pliki w Pobranych: ", "Chat cleared, files in Downloads: ")) + n, Toast.LENGTH_LONG).show() }
        }.start()
        Dlg().setTitle("🧹 " + c.name).setItems(arrayOf(t("Wyczyść – pliki zostają (w Pobranych)", "Clear – keep files (in Downloads)"), t("Wyczyść i usuń pliki z telefonu", "Clear and delete files from the phone"))) { _, j ->
            if (j == 0) go(false)
            else Dlg().setMessage(t("Wyczyścić rozmowę z „${c.name}” i usunąć z telefonu jej zdjęcia, głosówki i pliki?", "Clear the chat with “${c.name}” and delete its photos, voice messages and files from the phone?"))
                .setPositiveButton(t("Usuń", "Delete")) { _, _ -> go(true) }.setNegativeButton(android.R.string.cancel, null).show()
        }.show()
    }

    // szukanie urządzeń w sieci i wybór jednego
    private fun choosePeer(title: String, then: (Komunikator.Peer) -> Unit) {
        val wait = Dlg().setTitle(title).setMessage(t("Szukam urządzeń z Velivo w tej sieci…", "Looking for Velivo devices on this network…")).show()
        Thread {
            val peers = k.find()
            a.runOnUiThread {
                wait.dismiss()
                if (peers.isEmpty()) Dlg().setTitle(title)
                    .setMessage(t("Nie znaleziono. Na drugim urządzeniu otwórz komunikator Velivo (albo przeglądarkę Velivo) w tej samej sieci Wi-Fi i spróbuj ponownie.",
                        "Nothing found. Open Velivo messenger (or the Velivo browser) on the other device on the same Wi-Fi and try again."))
                    .setPositiveButton(t("Ponów", "Retry")) { _, _ -> choosePeer(title, then) }.setNegativeButton(android.R.string.cancel, null).show()
                else Dlg().setTitle(title).setItems(peers.map { (if (k.contact(it.id) != null) "👤 " else "📱 ") + it.name }.toTypedArray()) { _, i -> then(peers[i]) }
                    .setNegativeButton(android.R.string.cancel, null).show()
            }
        }.start()
    }

    private fun codeDialog(title: String, code: String) = Dlg().setTitle(title)
        .setMessage(t("Kod: $code\n\nSprawdź, czy drugie urządzenie pokazuje ten sam kod, i przyjmij tam.", "Code: $code\n\nCheck that the other device shows the same code and accept there.")).show()

    private fun addContact() = choosePeer("➕ " + t("Dodaj kontakt", "Add contact")) { p ->
        var d: AlertDialog? = null
        Thread {
            val r = k.pair(p) { code -> a.runOnUiThread { d = codeDialog("➕ " + p.name, code) } }
            a.runOnUiThread {
                d?.dismiss()
                Toast.makeText(a, if (r == "ok") t("Dodano: ", "Added: ") + p.name else t("Nie dodano: ", "Not added: ") + r, Toast.LENGTH_LONG).show()
                if (r == "ok") k.contact(p.id)?.let { openChat(it) }
            }
        }.start()
    }

    // pliki wybrane w aplikacji -> wybór telefonu -> wysyłka po kolei z kodem
    // 📎 w rozmowie: pliki dla tego kontaktu (wybór w aplikacji, potem sendFiles)
    var attachTo: Komunikator.Contact? = null

    fun sendFiles(uris: List<Uri>, confirmed: Boolean = false) {
        if (uris.isEmpty()) return
        if (pickingPhoto) { pickingPhoto = false; setPhotoFrom(uris[0]); return }
        if (pickingBackup) { pickingBackup = false; restoreFrom(uris[0]); return }
        signFor?.let { key -> signFor = null; Thread { val ok = runCatching {   // 🤟 własne zdjęcie znaku (litera / słowo) zamiast rysunku
            val b = upright(a.contentResolver.openInputStream(uris[0])!!.use { android.graphics.BitmapFactory.decodeStream(it) }!!, runCatching { a.contentResolver.openInputStream(uris[0])!!.use { android.media.ExifInterface(it) } }.getOrNull())
            val sc = minOf(1f, 900f / maxOf(b.width, b.height)); Palce.savePhoto(a, key).outputStream().use { android.graphics.Bitmap.createScaledBitmap(b, (b.width * sc).toInt(), (b.height * sc).toInt(), true).compress(android.graphics.Bitmap.CompressFormat.JPEG, 85, it) }
        }.isSuccess; a.runOnUiThread { Toast.makeText(a, if (ok) "🤟 " + t("Zapisane: ", "Saved: ") + key else t("To nie jest zdjęcie", "This is not a photo"), Toast.LENGTH_SHORT).show(); signDone?.invoke() } }.start(); return }
        val c = attachTo; attachTo = null
        if (c != null && !confirmed) { preview(c, uris); return }   // 👁 najpierw podgląd i „Wyślij” (jak w WhatsApp)
        if (c != null) sailSound()
        if (c != null && c.isGroup) {   // 👥 do każdego w grupie osobno
            Thread {
                for (u in uris) {
                    val name = runCatching { a.contentResolver.query(u, arrayOf(android.provider.OpenableColumns.DISPLAY_NAME), null, null, null)?.use { q -> if (q.moveToFirst()) q.getString(0) else null } }.getOrNull() ?: u.lastPathSegment ?: "plik"
                    val size = runCatching { a.contentResolver.openAssetFileDescriptor(u, "r")?.use { it.length } ?: -1L }.getOrDefault(-1L)
                    if (size < 0) continue
                    a.runOnUiThread { Toast.makeText(a, t("Wysyłam do grupy: ", "Sending to the group: ") + name, Toast.LENGTH_SHORT).show() }
                    val r = k.sendGroupFile(c, name, size) { a.contentResolver.openInputStream(u)!! }
                    a.runOnUiThread { Toast.makeText(a, name + ": " + if (r == "ok") t("wysłano", "sent") else "📬 " + t("dla nieobecnych czeka na serwerze", "waits on the server for those away"), Toast.LENGTH_LONG).show() }
                }
            }.start()
            return
        }
        if (c != null) {
            Thread {
                val known = runCatching { InetAddress.getByName(c.addr.ifEmpty { null } ?: throw Exception()) }.getOrNull()?.takeIf { !it.isLoopbackAddress }
                // 🟢 w sieci i znany adres - od razu, bez szukania
                // odbiorca poza domem (🌍) - tunel przez pośrednika; stary adres z sieci domowej już nie działa (plik szedł do skrzynki, choć odbiorca był w sieci)
                val addr = if (k.online(c.id) && k.viaInternet(c.id)) InetAddress.getLoopbackAddress()
                    else (if (k.online(c.id)) known else null) ?: k.find().firstOrNull { it.id == c.id }?.addr ?: known ?: if (k.viaInternet(c.id)) InetAddress.getLoopbackAddress() else null
                a.runOnUiThread {
                    // nie ma w sieci - i tak wysyłka: 📬 do skrzynki pośrednika albo czeka u nas i idzie sama
                    sendFilesTo(uris, Komunikator.Peer(c.id, c.name, addr ?: InetAddress.getLoopbackAddress()), c)
                }
            }.start()
            return
        }
        // kontakty (w domu i poza domem) - jak 📎 w rozmowie; inne urządzenie w tej sieci - wyszukanie z kodem
        val cs = k.contacts.sortedByDescending { k.online(it.id) }
        if (cs.isEmpty()) { choosePeer("📤 " + t("Wyślij pliki do…", "Send files to…")) { p -> sendFilesTo(uris, p, k.contact(p.id)) }; return }
        Dlg().setTitle("📤 " + t("Wyślij pliki do…", "Send files to…"))
            .setItems((cs.map { (if (k.online(it.id)) "🟢 " else "⚪ ") + it.name } + ("📶 " + t("Inne urządzenie w tej sieci…", "Other device on this network…"))).toTypedArray()) { _, i ->
                if (i < cs.size) { attachTo = cs[i]; sendFiles(uris) } else choosePeer("📤 " + t("Wyślij pliki do…", "Send files to…")) { p -> sendFilesTo(uris, p, k.contact(p.id)) }
            }.setNegativeButton(android.R.string.cancel, null).show()
    }

    // 👁 przed wysłaniem: zdjęcie / ▶ odsłuchaj głosówkę / obejrzyj film; Wyślij albo Anuluj (nagranie z Velivo - usuwane)
    private fun preview(c: Komunikator.Contact, uris: List<Uri>) {
        fun name(u: Uri) = runCatching { a.contentResolver.query(u, arrayOf(android.provider.OpenableColumns.DISPLAY_NAME), null, null, null)?.use { q -> if (q.moveToFirst()) q.getString(0) else null } }.getOrNull() ?: u.lastPathSegment ?: "plik"
        val names = uris.map { name(it) }
        val box = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(18), px(8), px(18), 0) }
        if (uris.size == 1 && k.isImage(names[0])) runCatching {
            val bmp = upright(a.contentResolver.openInputStream(uris[0])!!.use { android.graphics.BitmapFactory.decodeStream(it, null, android.graphics.BitmapFactory.Options().apply { inSampleSize = 4 }) }!!,
                runCatching { a.contentResolver.openInputStream(uris[0])!!.use { android.media.ExifInterface(it) } }.getOrNull())
            box.addView(android.widget.ImageView(a).apply { setImageBitmap(bmp); adjustViewBounds = true; maxHeight = px(360) })
        }
        // ✏ opis (jak w WhatsApp) - idzie zaraz po pliku jako wiadomość
        val cap = android.widget.EditText(a).apply { hint = t("Dodaj opis…", "Add a caption…"); setTextColor(ink); setHintTextColor(0xFF8B93A7.toInt()); textSize = 16f
            inputType = android.text.InputType.TYPE_CLASS_TEXT or android.text.InputType.TYPE_TEXT_FLAG_CAP_SENTENCES or android.text.InputType.TYPE_TEXT_FLAG_MULTI_LINE }
        box.addView(TextView(a).apply { text = names.joinToString("\n") { (if (k.isImage(it)) "🖼 " else if (it.startsWith("Glosowa-")) "🎤 " else "📎 ") + it }; setTextColor(ink); textSize = 15f; setPadding(0, px(8), 0, 0) })
        box.addView(cap)
        fun look(u: Uri, n: String) {
            if (u.scheme == "file") { if (n.startsWith("Glosowa-")) play(u.path!!) else openFile(u.path!!); return }
            runCatching { a.startActivity(Intent(Intent.ACTION_VIEW).setDataAndType(u, a.contentResolver.getType(u) ?: "*/*").addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)) }
                .onFailure { Toast.makeText(a, t("Brak programu do podglądu", "No app to preview"), Toast.LENGTH_SHORT).show() }
        }
        val d = Dlg().setTitle("📤 " + c.name).setView(ScrollView(a).apply { addView(box) })
            .setPositiveButton("➤ " + t("Wyślij", "Send")) { _, _ -> attachTo = c; sendFiles(uris, true)
                cap.text.toString().trim().takeIf { it.isNotEmpty() }?.let { s -> android.os.Handler(android.os.Looper.getMainLooper()).postDelayed({ k.send(c, s); k.onChange() }, 1500) } }   // opis po pliku (plik pierwszy w rozmowie)
            .setNegativeButton(t("Anuluj", "Cancel")) { _, _ -> uris.filter { it.scheme == "file" && it.path?.startsWith(a.cacheDir.path) == true }.forEach { java.io.File(it.path!!).delete() } }
        if (uris.size == 1) d.setNeutralButton(if (names[0].startsWith("Glosowa-")) "▶ " + t("Odsłuchaj", "Listen") else "👁 " + t("Podgląd", "Preview"), null)
        val dlg = d.show()
        // podgląd nie zamyka okienka - po odsłuchaniu dalej Wyślij / Anuluj
        dlg.getButton(AlertDialog.BUTTON_NEUTRAL)?.setOnClickListener { look(uris[0], names[0]) }
    }

    private fun sendFilesTo(uris: List<Uri>, p: Komunikator.Peer, c: Komunikator.Contact?) {
            Thread {
                for (u in uris) {
                    val name = runCatching { a.contentResolver.query(u, arrayOf(android.provider.OpenableColumns.DISPLAY_NAME), null, null, null)?.use { c -> if (c.moveToFirst()) c.getString(0) else null } }.getOrNull()
                        ?: u.lastPathSegment ?: "plik"
                    val size = runCatching { a.contentResolver.openAssetFileDescriptor(u, "r")?.use { it.length } ?: -1L }.getOrDefault(-1L).let { s ->
                        if (s >= 0) s else runCatching { a.contentResolver.openInputStream(u)!!.use { st -> var n = 0L; val b = ByteArray(1 shl 16); while (true) { val r = st.read(b); if (r < 0) break; n += r }; n } }.getOrDefault(-1L)
                    }
                    if (size < 0) { a.runOnUiThread { Toast.makeText(a, t("Nie można odczytać: ", "Cannot read: ") + name, Toast.LENGTH_LONG).show() }; continue }
                    var d: AlertDialog? = null
                    if (c != null) a.runOnUiThread { Toast.makeText(a, t("Wysyłam: ", "Sending: ") + name, Toast.LENGTH_SHORT).show() }
                    val r = k.sendFile(p.addr, name, size, { a.contentResolver.openInputStream(u)!! }, { code -> if (c == null) a.runOnUiThread { d = codeDialog("📤 $name → ${p.name}", code) } }, c)
                    a.runOnUiThread {
                        d?.dismiss()
                        Toast.makeText(a, name + ": " + when (r) { "ok" -> t("wysłano", "sent"); "odrzucono" -> t("odrzucono", "declined")
                            "skrzynka" -> "📬 " + t("czeka na serwerze – dojdzie, gdy odbiorca się pojawi", "waiting on the server – arrives when the recipient appears")
                            "czeka" -> "⏳ " + t("wyślę sama, gdy odbiorca będzie w sieci", "will send when the recipient is online")
                            else -> t("błąd - ", "error - ") + r }, Toast.LENGTH_LONG).show()
                    }
                }
            }.start()
    }

    // rozmowa
    fun openChat(c: Komunikator.Contact) {
        if (locked { openChat(c) }) return
        val root = page()
        listRefresh = null
        k.markRead(c.id); chatWith = c.id; k.chatOpen = c.id; k.clearNotification(c.id); k.tidy(c.id)   // ⏳ stare znikające - usunięte
        var query = ""   // 🔍 szukanie w rozmowie
        var loadingThumbs = false   // ⚡ miniatury i długości głosówek liczone w tle - rozmowa pokazuje się od razu
        var shownN = 60   // ⚡ jak WhatsApp: przy otwarciu tylko ostatnie wiadomości (300 dymków z miniaturami otwierało rozmowę coraz dłużej), starsze przyciskiem
        k.sendRead(c)
        val msgs = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setPadding(px(8), px(4), px(8), px(4)) }
        val scroll = ScrollView(a).apply { addView(msgs); layoutParams = LinearLayout.LayoutParams(-1, 0, 1f) }
        val fmt = java.text.SimpleDateFormat("HH:mm", Locale.getDefault())
        val dayFmt = java.text.SimpleDateFormat("EEEE, d MMMM", Locale.getDefault())
        // ☑ zaznaczanie jak w WhatsApp: przytrzymanie zaznacza wiadomość, stuknięcia dodają / odznaczają, u góry pasek akcji z podpisami
        val picked = mutableListOf<Komunikator.Msg>()
        val selBar = LinearLayout(a).apply { visibility = View.GONE; setPadding(px(4), px(4), px(4), px(4)); setBackgroundColor(Color.rgb(0x4C, 0x1D, 0x95)); gravity = Gravity.CENTER_VERTICAL }   // pełne tło (nie przezroczyste) - czytelne dla słabszego wzroku
        lateinit var fillRef: () -> Unit
        fun selEnd() { picked.clear(); fillRef() }
        fun selAct(icon: String, label: String, run: () -> Unit) = TextView(a).apply {
            text = android.text.SpannableString(icon + "\n" + label).apply { setSpan(android.text.style.RelativeSizeSpan(1.6f), 0, icon.length, 0) }   // duża ikona, napis pod nią
            gravity = Gravity.CENTER; textSize = 13f; setTextColor(Color.WHITE); typeface = android.graphics.Typeface.DEFAULT_BOLD; setPadding(px(1), px(4), px(1), px(4)); maxLines = 3
            setAutoSizeTextTypeUniformWithConfiguration(9, 14, 1, android.util.TypedValue.COMPLEX_UNIT_SP)   // długie napisy (Odpowiedz, U wszystkich) mniejsze zamiast łamania w środku słowa
            background = GradientDrawable().apply { setColor(Color.argb(0x55, 0, 0, 0)); cornerRadius = px(10).toFloat() }
            layoutParams = LinearLayout.LayoutParams(0, -2, 1f).apply { setMargins(px(2), 0, px(2), 0) }
            setOnClickListener { run() }
        }
        fun selUpdate() {
            val headV = (selBar.parent as? android.widget.FrameLayout)?.getChildAt(0)   // pasek zamiast nagłówka (rozmowa nie przesuwa się w dół)
            selBar.removeAllViews(); if (picked.isEmpty()) { selBar.visibility = View.GONE; headV?.visibility = View.VISIBLE; return }
            selBar.visibility = View.VISIBLE; headV?.visibility = View.INVISIBLE
            val one = picked.singleOrNull(); val list = picked.sortedBy { it.ts }
            selBar.addView(selAct("✕", picked.size.toString()) { selEnd() })
            if (one != null) selBar.addView(selAct("↩", t("Odpowiedz", "Reply")) { selEnd(); onReply?.invoke(one) })
            selBar.addView(selAct("📋", t("Kopiuj", "Copy")) {
                val txt = if (one != null) one.text else list.joinToString("\n") { (if (it.mine) t("Ja", "Me") else c.name) + ": " + it.text }
                (a.getSystemService(Context.CLIPBOARD_SERVICE) as android.content.ClipboardManager).setPrimaryClip(android.content.ClipData.newPlainText("Velivo", txt)); Toast.makeText(a, t("Skopiowano", "Copied"), Toast.LENGTH_SHORT).show(); selEnd() })
            selBar.addView(selAct("↪", t("Przekaż", "Forward")) { selEnd(); forwardAll(c, list) })
            selBar.addView(selAct("🗑", t("U mnie", "For me")) { Dlg().setMessage(t("Usunąć zaznaczone u mnie: ", "Delete selected for me: ") + list.size + "?")
                .setPositiveButton(t("Usuń", "Delete")) { _, _ -> list.forEach { k.deleteLocal(c, it) }; selEnd() }.setNegativeButton(android.R.string.cancel, null).show() })
            val mine = list.filter { it.mine && !it.text.startsWith("🚫") }; val other = list.filter { !it.mine }
            if (mine.isNotEmpty()) selBar.addView(selAct("🚫", t("U wszystkich", "For all")) {
                Dlg().setMessage(t("Usunąć u wszystkich Twoje zaznaczone wiadomości: ", "Delete for everyone your selected messages: ") + mine.size +
                        (if (other.isNotEmpty()) t("\nWiadomości rozmówcy (${other.size}) znikną tylko u Ciebie.", "\nThe other person's messages (${other.size}) will disappear only for you.") else "") + "?")
                    .setPositiveButton(t("Usuń", "Delete")) { _, _ -> other.forEach { k.deleteLocal(c, it) }; Thread { mine.forEach { k.deleteForAll(c, it) } }.start(); selEnd() }.setNegativeButton(android.R.string.cancel, null).show() })
            if (one != null) selBar.addView(selAct("⋯", t("Więcej", "More")) { selEnd(); msgMenu(c, one) })
        }
        // każdy dymek / zdjęcie: przytrzymanie zaznacza; w trybie zaznaczania stuknięcie zaznacza / odznacza zamiast otwierać
        fun selectable(v: View, m: Komunikator.Msg) {
            v.setOnLongClickListener { if (picked.none { it === m }) picked.add(m); fillRef(); true }
            // ↩ przesunięcie dymka w prawo = odpowiedz (jak WhatsApp) - zdjęcie, tekst, głosówka; stuknięcie i przytrzymanie działają dalej
            var sx = 0f; var sy = 0f; var swiping = false
            v.setOnTouchListener { vv, e ->
                when (e.actionMasked) {
                    android.view.MotionEvent.ACTION_DOWN -> { sx = e.rawX; sy = e.rawY; swiping = false }
                    android.view.MotionEvent.ACTION_MOVE -> { val dx = e.rawX - sx; if (!swiping && dx > px(16) && dx > 2 * Math.abs(e.rawY - sy)) { swiping = true; vv.parent?.requestDisallowInterceptTouchEvent(true); vv.cancelLongPress() }
                        if (swiping) vv.translationX = minOf(dx, px(90).toFloat()) }
                    android.view.MotionEvent.ACTION_UP, android.view.MotionEvent.ACTION_CANCEL -> if (swiping) { val go = vv.translationX >= px(60); vv.animate().translationX(0f).setDuration(120).start(); swiping = false; if (go && picked.isEmpty()) onReply?.invoke(m); return@setOnTouchListener true }
                }
                swiping
            }
            if (picked.isNotEmpty()) v.setOnClickListener { if (picked.removeAll { it === m }) Unit else picked.add(m); fillRef() }
            if (picked.any { it === m }) v.foreground = android.graphics.drawable.ColorDrawable(Color.argb(0x70, 0x22, 0xD3, 0xEE))
        }
        fun fill() {
            selUpdate()
            msgs.removeAllViews()
            var lastDay = ""; var prevMine: Boolean? = null
            val all = k.chat(c.id).filter { query.isEmpty() || it.text.contains(query, true) }; val part = all.takeLast(shownN)
            if (all.size > part.size) msgs.addView(TextView(a).apply {
                text = "⬆ " + t("Starsze wiadomości", "Older messages") + " (" + (all.size - part.size) + ")"; textSize = 14f * fs; setTextColor(ink); gravity = Gravity.CENTER
                setPadding(px(14), px(8), px(14), px(8)); background = bg(Color.argb(60, 0, 0, 0), 14)
                layoutParams = LinearLayout.LayoutParams(-2, -2).apply { gravity = Gravity.CENTER_HORIZONTAL; topMargin = px(8) }
                setOnClickListener { shownN += 100; fill() }
            })
            val miss = part.mapNotNull { it.path }.filter { pth -> if (pth.contains("Glosowa-")) !lengths.containsKey(pth) else !thumbs.containsKey(pth) && (k.isImage(pth) || pth.substringAfterLast('.').lowercase() in setOf("mp4", "3gp", "webm", "mkv", "mov")) }.distinct()
            if (miss.isNotEmpty() && !loadingThumbs) { loadingThumbs = true
                Thread { miss.forEach { pth -> runCatching { if (pth.contains("Glosowa-")) voiceLength(pth) else if (k.isImage(pth)) thumb(pth) else if (java.io.File(pth).exists()) vthumb(pth) }
                    if (pth.contains("Glosowa-")) { if (!lengths.containsKey(pth)) lengths[pth] = "" } else if (!thumbs.containsKey(pth)) thumbs[pth] = null }   // brak pliku też zapamiętany - bez ponownego liczenia w kółko
                    msgs.post { loadingThumbs = false; if (chatWith == c.id) fill() } }.start() }
            for (m in part) {
                val day = dayFmt.format(java.util.Date(m.ts))
                if (day != lastDay) {
                    lastDay = day; prevMine = null
                    msgs.addView(TextView(a).apply {
                        text = when (daysAgo(m.ts)) { 0L -> t("Dzisiaj", "Today"); 1L -> t("Wczoraj", "Yesterday"); else -> day }; textSize = 12f; setTextColor(dim)
                        setPadding(px(10), px(3), px(10), px(3)); background = bg(Color.argb(60, 0, 0, 0), 10)
                        layoutParams = LinearLayout.LayoutParams(-2, -2).apply { gravity = Gravity.CENTER_HORIZONTAL; topMargin = px(10); bottomMargin = px(4) }
                    })
                }
                // zdjęcie: miniatura nad dymkiem; stuknięcie - pełny ekran
                val vid = m.path?.takeIf { it.substringAfterLast('.').lowercase() in setOf("mp4", "3gp", "webm", "mkv", "mov") && java.io.File(it).exists() }   // 🎬 film - klatka z ▶ i długością (jak WhatsApp)
                val img = m.path?.let { pth -> if (vid == null && !k.isImage(pth)) null else if (thumbs.containsKey(pth)) thumbs[pth] else waitBmp() }   // ⚡ jeszcze nieobliczona miniatura - szare miejsce, obraz dochodzi za chwilę (w tle)
                if (img != null) msgs.addView(android.widget.ImageView(a).apply {
                    setImageBitmap(img); m.path?.let { gif(this, it) }   // 🎞 GIF rusza się w rozmowie
                    adjustViewBounds = true; maxWidth = px(240); maxHeight = px(280); scaleType = android.widget.ImageView.ScaleType.FIT_CENTER
                    clipToOutline = true; outlineProvider = object : android.view.ViewOutlineProvider() { override fun getOutline(v: View, o: android.graphics.Outline) { o.setRoundRect(0, 0, v.width, v.height, px(14).toFloat()) } }
                    layoutParams = LinearLayout.LayoutParams(-2, -2).apply { gravity = if (m.mine) Gravity.END else Gravity.START; topMargin = px(6) }
                    contentDescription = (if (vid != null) t("Film: ", "Video: ") else t("Zdjęcie: ", "Photo: ")) + m.text
                    setOnClickListener { if (vid != null) openFile(vid) else showPhoto(m.path!!, photos(c)) }
                    selectable(this, m)
                })
                msgs.addView(TextView(a).apply {
                    val tick = if (m.mine) "  \uFFFC" else ""   // znak stanu z ikony Velivo (VStan) zamiast ptaszków
                    // jak WhatsApp: zdjęcie / film - tylko obraz i godzina (bez nazwy, rozmiaru, „odebrano”); głosówka - 🎤 i długość
                    val isVoice = m.path?.contains("Glosowa-") == true && java.io.File(m.path!!).exists()
                    val shown = if (img != null || isVoice) "" else m.text   // 🎤 głosówka: ▶, fala i długość w osobnym układzie (niżej), tu tylko godzina i stan
                    text = android.text.SpannableStringBuilder(shown).apply {
                        if (m.text.startsWith("› ")) { val e = m.text.indexOf('\n').let { if (it < 0) length else it }; setSpan(android.text.style.QuoteSpan(violet), 0, e, 0); setSpan(android.text.style.StyleSpan(android.graphics.Typeface.ITALIC), 0, e, 0) }   // ↩ cytat
                        append(if (shown.isEmpty()) "" else if ((m.path == null || shown != m.text) && length <= 28 && !shown.contains('\n')) "   " else "\n"); val st = length; append((k.sendPct[m.mid]?.let { "⬆ $it% · " } ?: "") + fmt.format(java.util.Date(m.ts)) + tick)   // krótka wiadomość: godzina i ptaszki w tej samej linijce (jak WhatsApp); reakcje - osobny dymek pod spodem
                        setSpan(android.text.style.RelativeSizeSpan(0.75f), st, length, 0)
                        val p = pal(); val base = if (m.mine) p.mineFg else p.dim
                        setSpan(android.text.style.ForegroundColorSpan(Color.argb(0xC0, Color.red(base), Color.green(base), Color.blue(base))), st, length, 0)   // godzina zawsze w kolorze dymka
                        if (m.mine) setSpan(android.text.style.ImageSpan(VStan(VStan.of(m.read, m.ok, m.text), p.mineFg, (16f * fs * 0.85f * resources.displayMetrics.scaledDensity).toInt()), android.text.style.DynamicDrawableSpan.ALIGN_CENTER), length - 1, length, 0)   // 1 czeka, 2 w drodze, 3 dostarczona, 4 przeczytana
                    }
                    textSize = 16f * fs; setTextColor(if (m.mine) pal().mineFg else ink)
                    setPadding(px(12), px(7), px(12), px(7))
                    // pierwszy dymek z serii - „ogonek” (ostry róg od strony nadawcy); kolejne od tej samej osoby bliżej siebie
                    val series = prevMine == m.mine; val r = px(16).toFloat(); val s = if (series) r else px(4).toFloat()
                    background = GradientDrawable().apply { setColor(if (m.mine) violet else pal().theirs); cornerRadii = if (m.mine) floatArrayOf(r, r, s, s, r, r, r, r) else floatArrayOf(s, s, r, r, r, r, r, r) }
                    layoutParams = LinearLayout.LayoutParams(-2, -2).apply { gravity = if (m.mine) Gravity.END else Gravity.START; topMargin = if (series) px(2) else px(8); if (m.mine) leftMargin = px(48) else rightMargin = px(48) }
                    contentDescription = (if (m.mine) t("Ty: ", "You: ") else c.name + ": ") + m.text + ", " + fmt.format(java.util.Date(m.ts)) +
                        if (m.mine) ", " + (if (m.heard) t("odsłuchane", "listened") else if (m.read) t("przeczytane", "read") else if (m.ok) t("doręczone", "delivered") else t("czeka na doręczenie", "waiting")) else ""
                    // 🔗 adresy w wiadomości - stuknięcie otwiera przeglądarkę
                    if (m.path == null && android.text.util.Linkify.addLinks(this, android.text.util.Linkify.WEB_URLS)) (text as? android.text.Spannable)?.let { sp ->
                        sp.getSpans(0, sp.length, android.text.style.URLSpan::class.java).forEach { u ->
                            val st = sp.getSpanStart(u); val en = sp.getSpanEnd(u); sp.removeSpan(u)
                            sp.setSpan(object : android.text.style.ClickableSpan() { override fun onClick(v: View) { openLink(u.url) } }, st, en, 0)
                        }
                    }
                    if (vid != null) setOnClickListener { openFile(vid) }
                    else if (img != null) setOnClickListener { showPhoto(m.path!!, photos(c)) }
                    else if (m.path != null && java.io.File(m.path!!).exists() && java.io.File(m.path!!).name.contains("Glosowa-")) setOnClickListener { play(m.path!!); k.sendHeard(c, m) }   // 🎤 głosowa: odtwarzanie w rozmowie
                    else if (m.path != null && java.io.File(m.path!!).exists()) setOnClickListener { openFile(m.path!!) }   // plik: stuknięcie otwiera
                    else if (m.path != null) setOnClickListener { Toast.makeText(a, t("Nie ma już tego pliku na telefonie: ", "This file is no longer on the phone: ") + java.io.File(m.path!!).name, Toast.LENGTH_LONG).show() }   // brak pliku - powód zamiast ciszy
                    else if (!m.file && (text as? android.text.Spanned)?.getSpans(0, text.length, android.text.style.ClickableSpan::class.java).isNullOrEmpty()) setOnClickListener { speak(m.text) }   // 🔊 tekst: stuknięcie czyta na głos (ponownie - stop)
                    selectable(this, m)
                })
                if (m.path?.contains("Glosowa-") == true && java.io.File(m.path!!).exists()) {   // 🎤 głosówka jak WhatsApp: zdjęcie z mikrofonem, ▶, fala z kropką postępu, pod spodem długość (mała) i godzina ze stanem
                    val vp = m.path!!
                    val bv = msgs.getChildAt(msgs.childCount - 1) as TextView; val lp = bv.layoutParams; val bub = bv.background
                    msgs.removeView(bv); bv.background = null; bv.setPadding(0, 0, 0, 0)
                    val who = if (m.mine) k.myId else c.id
                    val face = android.widget.FrameLayout(a).apply {
                        val bmp = voiceFaces.getOrPut(who) { k.photo(who)?.let { decode(it.path, px(48)) } }
                        addView(if (bmp != null) android.widget.ImageView(a).apply { setImageBitmap(bmp); scaleType = android.widget.ImageView.ScaleType.CENTER_CROP; clipToOutline = true; outlineProvider = object : android.view.ViewOutlineProvider() { override fun getOutline(v: View, o: android.graphics.Outline) { o.setOval(0, 0, v.width, v.height) } } }
                            else TextView(a).apply { text = (if (m.mine) "🙂" else c.name.trim().take(1).uppercase().ifEmpty { "?" }); textSize = 18f; gravity = Gravity.CENTER; setTextColor(Color.WHITE); background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.HSVToColor(floatArrayOf((who.hashCode() and 0x7fffffff) % 360f, 0.55f, 0.75f))) } },
                            android.widget.FrameLayout.LayoutParams(px(48), px(48)))
                        addView(TextView(a).apply { text = if (m.mine && m.heard) "🎧" else "🎤"; textSize = 13f }, android.widget.FrameLayout.LayoutParams(-2, -2, Gravity.END or Gravity.BOTTOM))
                        layoutParams = LinearLayout.LayoutParams(px(54), px(52)).apply { rightMargin = px(6) }
                    }
                    val fg = if (m.mine) pal().mineFg else ink
                    val playV = TextView(a).apply { text = "▶"; textSize = 26f * fs; setTextColor(fg); setPadding(px(4), 0, px(8), 0) }
                    val wave = VoiceWave(a, vp, fg).apply { layoutParams = LinearLayout.LayoutParams(px(140), px(26)) }
                    val durV = TextView(a).apply { text = voiceLength(vp) ?: ""; textSize = 12f * fs; setTextColor(Color.argb(0xC0, Color.red(fg), Color.green(fg), Color.blue(fg))); layoutParams = LinearLayout.LayoutParams(-2, -2).apply { rightMargin = px(10) } }
                    val col = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; layoutParams = LinearLayout.LayoutParams(-2, -2)
                        addView(wave); addView(LinearLayout(a).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL; addView(durV); addView(bv, LinearLayout.LayoutParams(-2, -2)) }) }
                    val box = LinearLayout(a).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL; background = bub; setPadding(px(8), px(6), px(12), px(4))
                        addView(face); addView(playV); addView(col)
                        contentDescription = bv.contentDescription; setOnClickListener { bv.performClick() } }
                    playV.setOnClickListener { bv.performClick() }
                    selectable(box, m)
                    voiceViews[vp] = VoiceUi(durV, playV, wave)
                    val sp = TextView(a).apply {
                        text = "⏩ " + speedText(k.voiceSpeed); textSize = 13f * fs; setTextColor(ink); setPadding(px(10), px(6), px(10), px(6)); background = bg(pal().theirs, 14)
                        contentDescription = t("Szybkość odtwarzania głosówek", "Voice playback speed")
                        setOnClickListener { k.voiceSpeed = nextSpeed(); text = "⏩ " + speedText(k.voiceSpeed); player?.let { p -> runCatching { p.playbackParams = p.playbackParams.setSpeed(k.voiceSpeed) } } }
                    }
                    val row = LinearLayout(a).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL; layoutParams = lp }
                    val gap = LinearLayout.LayoutParams(-2, -2).apply { if (m.mine) rightMargin = px(6) else leftMargin = px(6) }
                    if (m.mine) { row.addView(sp, gap); row.addView(box) } else { row.addView(box); row.addView(sp, gap) }
                    msgs.addView(row)
                }
                // 😀 reakcje jak w WhatsApp: osobny mały dymek pod wiadomością (nie w jej tekście); stuknięcie - kto zareagował
                val reacts = m.re.split(',').filter { it.length > 33 }
                if (reacts.isNotEmpty()) msgs.addView(TextView(a).apply {
                    text = reacts.joinToString("") { it.substring(33) } + (if (reacts.size > 1) " " + reacts.size else ""); textSize = 16f * fs; setTextColor(ink); setPadding(px(8), px(2), px(8), px(3))
                    background = GradientDrawable().apply { setColor(pal().theirs); cornerRadius = px(14).toFloat(); setStroke(px(2), Color.argb(0x80, 0, 0, 0)) }
                    layoutParams = LinearLayout.LayoutParams(-2, -2).apply { gravity = if (m.mine) Gravity.END else Gravity.START; topMargin = -px(6); if (m.mine) rightMargin = px(12) else leftMargin = px(12) }
                    val who = reacts.joinToString("\n") { r -> (if (r.substring(0, 32) == k.myId) t("Ty", "You") else k.contact(r.substring(0, 32))?.name ?: c.name) + ": " + r.substring(33) }
                    contentDescription = t("Reakcje: ", "Reactions: ") + who
                    setOnClickListener { Toast.makeText(a, who, Toast.LENGTH_LONG).show() }
                })
                if (!m.mine && m.path == null) Ochrona.messageWarning(m.text, pl)?.let { w -> msgs.addView(TextView(a).apply {   // 🛡 podejrzany link / prośba o kod lub dane karty
                    text = w; textSize = 14f * fs; setTextColor(if (w.startsWith("⚠")) Color.WHITE else ink); setPadding(px(12), px(6), px(12), px(7))
                    background = bg(if (w.startsWith("⚠")) Color.rgb(0xDC, 0x26, 0x26) else Color.argb(0x40, 0xF5, 0x9E, 0x0B), 12)
                    layoutParams = LinearLayout.LayoutParams(-2, -2).apply { gravity = Gravity.START; topMargin = px(3); rightMargin = px(48) }
                }) }
                if (!m.mine && m.path == null && m.text.contains("VELIVO-KONTAKT:")) msgs.addView(pill("👤 " + t("Wyślij prośbę o kontakt", "Send a contact request"), t("Ta osoba dostanie prośbę i zdecyduje: Dodaj / Odrzuć", "This person gets the request and decides: Add / Decline")) {   // 🔗 czyjś „Mój adres Velivo” w rozmowie - jedno stuknięcie
                    Toast.makeText(a, if (k.requestByLink(m.text)) "👤 " + t("Prośba wysłana – kontakt pojawi się, gdy ta osoba ją przyjmie", "Request sent – the contact appears when they accept") else t("To nie jest adres Velivo", "This is not a Velivo address"), Toast.LENGTH_LONG).show()
                }.apply { layoutParams = LinearLayout.LayoutParams(-2, px(40)).apply { gravity = Gravity.START; topMargin = px(4) } })
                prevMine = m.mine
            }
            if (picked.isEmpty()) scroll.post { scroll.fullScroll(View.FOCUS_DOWN) }   // przy zaznaczaniu rozmowa stoi w miejscu
        }
        fillRef = { fill() }
        val input = EditText(a).also { chatInput = it }.apply {
            hint = t("Wiadomość", "Message"); inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_SENTENCES or InputType.TYPE_TEXT_FLAG_AUTO_CORRECT
            imeOptions = android.view.inputmethod.EditorInfo.IME_ACTION_SEND; setHorizontallyScrolling(false); maxLines = 5; layoutParams = LinearLayout.LayoutParams(0, -2, 1f)
            setTextColor(ink); setHintTextColor(dim); textSize = 16f * fs
            background = GradientDrawable().apply { setColor(pal().input); cornerRadius = px(22).toFloat(); setStroke(px(1), pal().border) }; setPadding(px(16), px(11), px(16), px(11))
        }
        // 🎞 GIF-y i naklejki z klawiatury (Gboard i inne) - wysyłane jak plik
        if (Build.VERSION.SDK_INT >= 31) input.setOnReceiveContentListener(arrayOf("image/*", "video/*")) { _, p ->
            val clip = p.clip; val uris = (0 until clip.itemCount).mapNotNull { clip.getItemAt(it).uri }
            if (uris.isEmpty()) p else { attachTo = c; sendFiles(uris); null }
        }
        fun round(text: String, tip: String, color: Int, act: () -> Unit) = Button(a).apply {
            this.text = text; textSize = 19f; setTextColor(if (color == violet) pal().mineFg else ink); contentDescription = tip; tooltipText = tip; setPadding(0, 0, 0, 0)
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(color) }
            layoutParams = LinearLayout.LayoutParams(px(48), px(48)).apply { leftMargin = px(3); rightMargin = px(3) }   // trochę mniejsze (było 54), dalej łatwo trafić
            setOnClickListener { act() }
        }
        // ↩ odpowiedź na wiadomość: cytat nad polem, idzie przed tekstem
        var replyTo: Komunikator.Msg? = null
        val replyBar = TextView(a).apply { textSize = 13f; setTextColor(dim); maxLines = 2; ellipsize = android.text.TextUtils.TruncateAt.END; visibility = View.GONE; setPadding(px(16), px(6), px(16), px(2))
            contentDescription = t("Anuluj odpowiedź", "Cancel reply"); setOnClickListener { replyTo = null; visibility = View.GONE } }
        onReply = { m -> replyTo = m; replyBar.text = "↩ " + k.quote(m).trim() + "   ✕"; replyBar.visibility = View.VISIBLE; input.requestFocus() }
        fun send() { val s = input.text.toString().trim(); if (s.isEmpty()) return; input.setText(""); sailSound(); k.send(c, (replyTo?.let { k.quote(it) } ?: "") + s); replyTo = null; replyBar.visibility = View.GONE; fill() }
        // 📎 plik albo 🎬 wiadomość wideo (aparat telefonu; nagranie idzie jak plik - także do skrzynki 📬)
        var camShot: () -> Unit = {}
        val clip = round("📎", t("Załącz plik albo nagraj wiadomość wideo", "Attach a file or record a video message"), pal().button) {
            Dlg().setItems(arrayOf("📎 " + t("Plik / zdjęcie", "File / photo"), "🎬 " + t("Nagraj wiadomość wideo", "Record a video message"), "📍 " + t("Moja lokalizacja", "My location"), "📷 " + t("Zrób zdjęcie aparatem (pełna jakość)", "Take a photo (full quality)"))) { _, i ->
                if (i == 3) { camShot(); return@setItems }
                if (i == 2) { sendLocation(c) { fill() }; return@setItems }
                attachTo = c
                if (i == 0) pickFiles()
                else if (a.checkSelfPermission(android.Manifest.permission.CAMERA) != android.content.pm.PackageManager.PERMISSION_GRANTED) { attachTo = null; a.requestPermissions(arrayOf(android.Manifest.permission.CAMERA, android.Manifest.permission.RECORD_AUDIO), 4713) }
                else runCatching { a.startActivityForResult(android.content.Intent(android.provider.MediaStore.ACTION_VIDEO_CAPTURE).putExtra(android.provider.MediaStore.EXTRA_DURATION_LIMIT, 180), 32) }   // wynik: MainActivity (REQ_P2PFILE) -> sendFiles
                    .onFailure { attachTo = null; Toast.makeText(a, t("Brak aplikacji aparatu", "No camera app"), Toast.LENGTH_SHORT).show() }
            }.show()
        }
        // 📷 zdjęcie aparatem - jak w WhatsApp, ale w pełnej jakości (oryginał z aparatu, bez zmniejszania); kopia w Galerii (Obrazy/Velivo)
        val cam = round("📷", t("Stuknij – zdjęcie (pełna jakość), przytrzymaj – film", "Tap – photo (full quality), hold – video"), pal().button) {
            if (a.checkSelfPermission(android.Manifest.permission.CAMERA) != android.content.pm.PackageManager.PERMISSION_GRANTED) { a.requestPermissions(arrayOf(android.Manifest.permission.CAMERA), 4714); return@round }
            val u = runCatching { a.contentResolver.insert(android.provider.MediaStore.Images.Media.EXTERNAL_CONTENT_URI, android.content.ContentValues().apply {
                put(android.provider.MediaStore.Images.Media.DISPLAY_NAME, "Velivo-" + java.text.SimpleDateFormat("yyyy-MM-dd-HHmmss", Locale.ROOT).format(java.util.Date()) + ".jpg")
                put(android.provider.MediaStore.Images.Media.RELATIVE_PATH, android.os.Environment.DIRECTORY_PICTURES + "/Velivo") }) }.getOrNull()
            if (u == null || runCatching { a.startActivityForResult(android.content.Intent(android.provider.MediaStore.ACTION_IMAGE_CAPTURE).putExtra(android.provider.MediaStore.EXTRA_OUTPUT, u)
                    .addFlags(android.content.Intent.FLAG_GRANT_WRITE_URI_PERMISSION), Komunikator.REQ_PHOTO) }.isFailure) {
                u?.let { runCatching { a.contentResolver.delete(it, null, null) } }; Toast.makeText(a, t("Brak aplikacji aparatu", "No camera app"), Toast.LENGTH_SHORT).show()
            } else { attachTo = c; photoUri = u }
        }
        // 🎬 przytrzymanie 📷 - nagranie filmu (jak w WhatsApp); potem okienko podglądu i „Wyślij”
        cam.setOnLongClickListener {
            if (a.checkSelfPermission(android.Manifest.permission.CAMERA) != android.content.pm.PackageManager.PERMISSION_GRANTED || a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) != android.content.pm.PackageManager.PERMISSION_GRANTED) {
                a.requestPermissions(arrayOf(android.Manifest.permission.CAMERA, android.Manifest.permission.RECORD_AUDIO), 4713); return@setOnLongClickListener true }
            attachTo = c
            runCatching { a.startActivityForResult(android.content.Intent(android.provider.MediaStore.ACTION_VIDEO_CAPTURE).putExtra(android.provider.MediaStore.EXTRA_DURATION_LIMIT, 180), 32) }
                .onFailure { attachTo = null; Toast.makeText(a, t("Brak aplikacji aparatu", "No camera app"), Toast.LENGTH_SHORT).show() }
            true
        }
        // 🎤 wiadomość głosowa: stuknij - nagrywanie, stuknij ponownie - wysyłka (jak plik: w domu, przez internet, do skrzynki)
        var rec: android.media.MediaRecorder? = null; var recFile: java.io.File? = null; var recAt = 0L; var sendNow = false; var sendOrMic: () -> Unit = {}
        val mic = round("🎤", t("Wiadomość głosowa: stuknij i mów; ⏹ – koniec, potem Wyślij / Odsłuchaj / Usuń; ➤ w trakcie – od razu wyślij", "Voice message: tap and speak; ⏹ – stop, then Send / Listen / Delete; ➤ while recording – send now"), pal().button) {}
        // 🎤 po nagraniu (jak WhatsApp): pasek ➤ Wyślij / ▶ Odsłuchaj / 🗑 Usuń - nagranie nie leci od razu
        val voiceBar = LinearLayout(a).apply { visibility = View.GONE; setPadding(px(8), px(6), px(8), px(4)); gravity = Gravity.CENTER_VERTICAL }
        fun voiceAct(label: String, color: Int, run: () -> Unit) = TextView(a).apply {
            text = label; gravity = Gravity.CENTER; textSize = 15f; setTextColor(Color.WHITE); setPadding(px(6), px(10), px(6), px(10))
            background = GradientDrawable().apply { setColor(color); cornerRadius = px(22).toFloat() }
            layoutParams = LinearLayout.LayoutParams(0, -2, 1f).apply { setMargins(px(3), 0, px(3), 0) }; setOnClickListener { run() }
        }
        fun voiceReady(f: java.io.File) {
            voiceBar.removeAllViews(); voiceBar.visibility = View.VISIBLE
            voiceBar.addView(voiceAct("🗑 " + t("Usuń", "Delete"), Color.rgb(0xB9, 0x1C, 0x1C)) { player?.let { runCatching { it.stop() } }; f.delete(); voiceBar.visibility = View.GONE })
            voiceBar.addView(voiceAct("▶ " + t("Odsłuchaj", "Listen"), pal().button) { play(f.path) })
            voiceBar.addView(voiceAct("➤ " + t("Wyślij", "Send"), violet) { player?.let { runCatching { it.stop() } }; voiceBar.visibility = View.GONE; attachTo = c; sendFiles(listOf(Uri.fromFile(f))) })
        }
        mic.setOnClickListener {
            val r = rec
            if (r == null) {
                if (a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) != android.content.pm.PackageManager.PERMISSION_GRANTED) { a.requestPermissions(arrayOf(android.Manifest.permission.RECORD_AUDIO), 4712); return@setOnClickListener }
                playing?.let { play(it) }   // nowe nagranie zatrzymuje odsłuchiwanie (play tej samej ścieżki = stop)
                audioNormal()
                val f = java.io.File(a.cacheDir, "Glosowa-" + java.text.SimpleDateFormat("yyyy-MM-dd-HHmmss", Locale.ROOT).format(java.util.Date()) + ".m4a")
                // źródło „rozmowa” (VOICE_COMMUNICATION): telefon sam wyrównuje głośność mowy i tłumi szum - z gołego mikrofonu (MIC) nagrania były bardzo ciche
                // (na telefonie +12 dB przy odtwarzaniu to ukrywało, na Windows było „strasznie cicho”); gdy telefon go nie ma - zwykły mikrofon
                fun recorder(src: Int) = runCatching {
                    @Suppress("DEPRECATION") (if (Build.VERSION.SDK_INT >= 31) android.media.MediaRecorder(a) else android.media.MediaRecorder()).apply {
                        setAudioSource(src); setOutputFormat(android.media.MediaRecorder.OutputFormat.MPEG_4)
                        setAudioEncoder(android.media.MediaRecorder.AudioEncoder.AAC); setAudioEncodingBitRate(64000); setAudioSamplingRate(44100)
                        setOutputFile(f.path); prepare(); start()
                    }
                }.getOrNull()
                rec = recorder(android.media.MediaRecorder.AudioSource.VOICE_COMMUNICATION) ?: recorder(android.media.MediaRecorder.AudioSource.MIC)
                if (rec != null) { sendOrMic(); recFile = f; recAt = System.currentTimeMillis(); mic.text = "⏹"; (mic.background as? GradientDrawable)?.setColor(Color.rgb(229, 57, 53))
                    Toast.makeText(a, "🎤 " + t("Nagrywam… ⏹ – koniec, ➤ – wyślij od razu", "Recording… ⏹ – stop, ➤ – send now"), Toast.LENGTH_SHORT).show() }
                else Toast.makeText(a, t("Nie udało się włączyć mikrofonu", "Could not start the microphone"), Toast.LENGTH_SHORT).show()
            } else {
                rec = null; val ok = runCatching { r.stop() }.isSuccess; r.release()
                mic.text = "🎤"; (mic.background as? GradientDrawable)?.setColor(pal().button); sendOrMic()
                val f = recFile; recFile = null
                if (ok && f != null && System.currentTimeMillis() - recAt > 700) { if (sendNow) { sendNow = false; attachTo = c; sendFiles(listOf(Uri.fromFile(f))) } else voiceReady(f) } else f?.delete()
            }
        }
        val btn = round("➤", t("Wyślij", "Send"), violet) {   // klawiatura Velivo najpierw poprawia ostatnie słowo, potem wysyłka
            if (rec != null) { sendNow = true; mic.performClick(); return@round }   // ➤ w trakcie nagrywania - od razu wysyła głosówkę (jak WhatsApp)
            (a.getSystemService(Context.INPUT_METHOD_SERVICE) as android.view.inputmethod.InputMethodManager).sendAppPrivateCommand(input, "pl.velivo.slowo", null); input.postDelayed({ send() }, 150) }
        input.setOnEditorActionListener { _, id, _ -> if (id == android.view.inputmethod.EditorInfo.IME_ACTION_SEND) { send(); true } else false }
        val row = LinearLayout(a).apply { gravity = Gravity.CENTER_VERTICAL; setPadding(px(4), px(6), px(4), px(8)); addView(clip); addView(input); addView(mic); addView(btn) }   // jak Windows: 📷 w menu 📎 - więcej miejsca na tekst
        camShot = { cam.performClick() }
        // jak WhatsApp: pusty tekst - 🎤 w miejscu ➤ (więcej miejsca na pisanie); ➤ widać przy tekście i w trakcie nagrywania (wyślij od razu)
        sendOrMic = { val txt = input.text.isNotEmpty(); btn.visibility = if (txt || rec != null) View.VISIBLE else View.GONE; mic.visibility = if (txt && rec == null) View.GONE else View.VISIBLE }
        val back = icon("←", t("Rozmowy", "Chats"), 22f) { show() }.apply { (layoutParams as LinearLayout.LayoutParams).apply { leftMargin = px(6); rightMargin = px(6) } }
        val tName = TextView(a).apply { textSize = 17f; maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END; setTextColor(ink) }   // jak WhatsApp: nazwa w 1 linii (bez nazwy urządzenia), pod nią stan w 1 linii
        val tSub = TextView(a).apply { textSize = 12.5f; maxLines = 1; ellipsize = android.text.TextUtils.TruncateAt.END }
        val title = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; layoutParams = LinearLayout.LayoutParams(0, -2, 1f); addView(tName); addView(tSub) }
        fun status() {
            if (c.isGroup) {   // 👥 grupa: skład zamiast „w sieci”
                tName.text = "👥 " + c.name; tSub.text = k.members(c).map { id -> k.contact(id)?.name ?: "…" }.joinToString(", "); tSub.setTextColor(Color.GRAY); return
            }
            val on = k.online(c.id); tName.text = c.name
            if (k.typing(c.id)) { tSub.text = "✍ " + t("pisze…", "typing…"); tSub.setTextColor(green); return }   // ✍ „pisze…”
            // jak WhatsApp: „w sieci” albo „widziano dzisiaj o 17:07 / wczoraj o … / dnia …”; rodzaj połączenia tylko w opisie dla czytnika
            val seen = k.lastSeenAt(c.id)?.let { ts -> val hm = java.text.SimpleDateFormat("HH:mm", Locale.getDefault()).format(java.util.Date(ts))
                when (daysAgo(ts)) { 0L -> t("widziano dzisiaj o ", "last seen today at ") + hm; 1L -> t("widziano wczoraj o ", "last seen yesterday at ") + hm
                    in 2L..6L -> t("widziano ", "last seen ") + java.text.SimpleDateFormat("EEEE", Locale.getDefault()).format(java.util.Date(ts)) + t(" o ", " at ") + hm
                    else -> t("widziano ", "last seen ") + java.text.SimpleDateFormat("dd.MM.yyyy", Locale.getDefault()).format(java.util.Date(ts)) + t(" o ", " at ") + hm } }
            tSub.text = if (on) t("w sieci", "online") else seen ?: t("poza siecią", "offline")
            tSub.setTextColor(if (on) green else Color.GRAY)
            title.contentDescription = c.name + ", " + tSub.text + (if (on) ", " + (if (k.viaInternet(c.id)) t("przez internet", "over the internet") else t("w sieci domowej", "on the home network")) else ", " + t("wiadomości dojdą, gdy wróci", "messages arrive when back"))
        }
        val head = LinearLayout(a).apply { gravity = Gravity.CENTER_VERTICAL; setPadding(0, px(4), px(8), px(6)); background = ColorDrawableCompat(Color.argb(50, 0, 0, 0)); addView(back)
            addView(avatar(c, !c.isGroup && k.online(c.id)))   // 🖼 zdjęcie profilowe rozmówcy (bez zdjęcia - litera)
            addView(title)
            addView(icon("🔍", t("Szukaj w rozmowie", "Search in chat")) {
                if (query.isNotEmpty()) { query = ""; fill(); return@icon }   // ponownie - wszystkie wiadomości
                val e = EditText(a).apply { setSingleLine(); hint = t("Słowo…", "Word…") }
                Dlg().setTitle("🔍 " + t("Szukaj w rozmowie", "Search in chat")).setView(e).setPositiveButton(android.R.string.ok) { _, _ ->
                    query = e.text.toString().trim(); fill()
                    Toast.makeText(a, t("Znaleziono: ", "Found: ") + k.chat(c.id).count { query.isNotEmpty() && it.text.contains(query, true) } + t(" (🔍 ponownie – wszystkie)", " (🔍 again – all)"), Toast.LENGTH_LONG).show()
                }.setNegativeButton(android.R.string.cancel, null).show()
            })
            addView(icon("🖼", t("Zdjęcia, filmy i pliki z rozmowy", "Photos, videos and files in this chat")) { gallery(c) })
            if (!c.isGroup) { addView(icon("📞", t("Rozmowa głosowa", "Voice call")) { openCall(c, true, true) }.apply { background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(green) } }); addView(icon("📹", t("Rozmowa wideo", "Video call")) { openCall(c, true) }) } }   // 📞 wyraźna, zielona
        for (i in 0 until head.childCount) (head.getChildAt(i) as? TextView)?.takeIf { it.layoutParams?.width == px(44) }?.apply { setTextSize(android.util.TypedValue.COMPLEX_UNIT_PX, textSize * 0.85f); layoutParams = (layoutParams as LinearLayout.LayoutParams).apply { width = px(38); height = px(38) } }   // ikony nagłówka trochę mniejsze
        input.setText(k.draft(c.id)); input.setSelection(input.text.length); sendOrMic()
        fill(); status(); ringPending(c)
        input.addTextChangedListener(object : android.text.TextWatcher {
            override fun beforeTextChanged(x: CharSequence?, st: Int, n: Int, af: Int) {}
            override fun onTextChanged(x: CharSequence?, st: Int, b: Int, n: Int) { if (n > 0) k.sendTyping(c) }   // ✍ druga osoba widzi „pisze…”
            override fun afterTextChanged(x: android.text.Editable?) { sendOrMic(); k.setDraft(c.id, x?.toString() ?: "") }   // ✏ szkic zostaje po wyjściu   // pisanie - więcej miejsca na tekst (jak w WhatsApp)
        })
        k.onTyping = { id -> if (id == c.id && chatWith == c.id) { status(); input.postDelayed({ if (chatWith == c.id) status() }, 6500) } }
        chatRefresh = { k.markRead(c.id); k.sendRead(c); fill(); status() }
        root.removeAllViews()
        root.addView(LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; addView(android.widget.FrameLayout(a).apply { addView(head); addView(selBar, android.widget.FrameLayout.LayoutParams(-1, -1)) }); addView(scroll); addView(replyBar); addView(voiceBar); addView(row) })
    }

    // przytrzymanie wiadomości: kopiuj, (zdjęcie) zapisz w Galerii, usuń u mnie
    private fun msgMenu(c: Komunikator.Contact, m: Komunikator.Msg) {
        val photo = m.path?.takeIf { k.isImage(it) && java.io.File(it).exists() }
        val file = m.path?.takeIf { !k.isImage(it) && java.io.File(it).exists() && !it.substringAfterLast('/').startsWith("wyslane-") }
        val items = mutableListOf("↩ " + t("Odpowiedz", "Reply"), "📋 " + t("Kopiuj", "Copy"), "↪ " + t("Przekaż…", "Forward…"), "😀 " + t("Reakcja", "React"))
        if (!m.file && m.text.any { Palce.has(it) }) items.add(1, "🤟 " + t("Pokaż na palcach", "Show in fingerspelling"))
        if (m.mine && !m.file && !m.text.startsWith("🚫") && System.currentTimeMillis() - m.ts < 15 * 60000) items.add("✏ " + t("Edytuj", "Edit"))   // jak w WhatsApp: do 15 min
        if (m.path?.contains("Glosowa-") == true) items.add("⏩ " + t("Szybkość głosówek: ", "Voice speed: ") + speedText(k.voiceSpeed) + " → " + speedText(nextSpeed()))
        if (photo != null || file != null) items.add("📤 " + t("Udostępnij (WhatsApp i inne)", "Share (WhatsApp and others)"))
        if (photo != null) items.add("💾 " + t("Zapisz w Galerii", "Save to Gallery"))
        if (file != null) items.add("💾 " + t("Zapisz w Pobranych", "Save to Downloads"))
        if (m.mine && !m.text.startsWith("🚫")) items.add("🚫 " + t("Usuń u wszystkich", "Delete for everyone"))
        items.add("🗑 " + t("Usuń u mnie", "Delete for me"))
        items.add("☑ " + t("Zaznacz kilka…", "Select several…"))
        items.add("♿ " + t("Ułatwienia: niewidomi, niesłyszący, brajl", "Accessibility: blind, deaf, Braille"))
        Dlg().setItems(items.toTypedArray()) { _, i ->
            if (items[i].startsWith("⏩")) { k.voiceSpeed = nextSpeed(); Toast.makeText(a, "⏩ " + speedText(k.voiceSpeed), Toast.LENGTH_SHORT).show(); return@setItems }
            when (items[i].substringAfter(' ')) {
                t("Odpowiedz", "Reply") -> onReply?.invoke(m)
                t("Pokaż na palcach", "Show in fingerspelling") -> fingers(m.text)
                t("Ułatwienia: niewidomi, niesłyszący, brajl", "Accessibility: blind, deaf, Braille") -> accessibility()
                t("Reakcja", "React") -> { val e = arrayOf("👍", "❤️", "😂", "😮", "😢", "🙏"); Dlg().setItems(e) { _, j -> Thread { k.react(c, m, e[j]) }.start() }.show() }
                t("Przekaż…", "Forward…") -> forward(c, m)
                t("Udostępnij (WhatsApp i inne)", "Share (WhatsApp and others)") -> shareOut(photo ?: file!!)
                t("Zaznacz kilka…", "Select several…") -> select(c, m)
                t("Edytuj", "Edit") -> { val e = EditText(a).apply { setText(m.text.removeSuffix(" ✏")); setSelection(text.length) }
                    Dlg().setTitle("✏ " + t("Edytuj wiadomość", "Edit message")).setView(e)
                        .setPositiveButton(t("Zapisz", "Save")) { _, _ -> val s2 = e.text.toString().trim(); if (s2.isNotEmpty()) Thread { k.edit(c, m, s2) }.start() }.setNegativeButton(android.R.string.cancel, null).show() }
                t("Kopiuj", "Copy") -> { (a.getSystemService(Context.CLIPBOARD_SERVICE) as android.content.ClipboardManager).setPrimaryClip(android.content.ClipData.newPlainText("Velivo", m.text)); Toast.makeText(a, t("Skopiowano", "Copied"), Toast.LENGTH_SHORT).show() }
                t("Zapisz w Galerii", "Save to Gallery") -> saveToGallery(photo!!)
                t("Zapisz w Pobranych", "Save to Downloads") -> Toast.makeText(a, if (toDownloads(file!!) != null) t("Zapisano w Pobranych", "Saved to Downloads") else t("Nie udało się zapisać", "Could not save"), Toast.LENGTH_SHORT).show()
                t("Usuń u wszystkich", "Delete for everyone") -> Dlg().setMessage(t("Usunąć tę wiadomość u wszystkich?", "Delete this message for everyone?"))
                    .setPositiveButton(t("Usuń", "Delete")) { _, _ -> Thread { k.deleteForAll(c, m) }.start() }.setNegativeButton(android.R.string.cancel, null).show()
                else -> k.deleteLocal(c, m)
            }
        }.show()
    }

    private fun capIntent() = android.content.Intent(android.speech.RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
        .putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE_MODEL, android.speech.RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
        .putExtra(android.speech.RecognizerIntent.EXTRA_PARTIAL_RESULTS, true).putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE, Locale.getDefault().toLanguageTag())

    // 🤟 wiadomość na palcach: litera po literze (rysunek dłoni albo własne zdjęcie), słowo ze zdjęciem - całe naraz; ◀ ⏯ ▶, 📷 własne zdjęcie
    private var signFor: String? = null; private var signDone: (() -> Unit)? = null
    private fun fingers(text: String) {
        val words = Regex("[\\p{L}\\p{N}]+").findAll(text).map { it.value }.toList(); if (words.isEmpty()) return
        val steps = ArrayList<Pair<Int, String>>()   // (słowo, litera albo całe słowo)
        fun build() { steps.clear(); words.forEachIndexed { i, w -> if (Palce.photo(a, w) != null) steps.add(i to w) else w.filter { Palce.has(it) }.forEach { steps.add(i to it.toString()) } } }
        build(); if (steps.isEmpty()) return
        var pos = 0; var play = true
        val d = android.app.Dialog(a, android.R.style.Theme_Black_NoTitleBar_Fullscreen)
        val top = TextView(a).apply { textSize = 22f; setTextColor(Color.WHITE); setPadding(px(16), px(16), px(16), px(8)) }
        val hand = Palce.Dlon(a).apply { layoutParams = LinearLayout.LayoutParams(-1, 0, 1f) }
        fun btn(l: String, tip: String, act: () -> Unit) = Button(a).apply { setText(l); textSize = 22f; isAllCaps = false; contentDescription = tip; tooltipText = tip; setTextColor(Color.WHITE)
            background = bg(Color.rgb(0x3A, 0x2F, 0x6B), 14); layoutParams = LinearLayout.LayoutParams(0, px(60), 1f).apply { setMargins(px(4), px(4), px(4), px(4)) }; setOnClickListener { act() } }
        lateinit var pp: Button; lateinit var camL: Button; lateinit var camW: Button
        fun show() {
            val (wi, s) = steps[pos]; val w = words[wi]
            top.text = android.text.SpannableStringBuilder().apply { words.forEachIndexed { i, x -> if (i > 0) append(' '); val st = length; append(x); if (i == wi) { setSpan(android.text.style.ForegroundColorSpan(Color.rgb(0x22, 0xD3, 0xEE)), st, length, 0); setSpan(android.text.style.StyleSpan(android.graphics.Typeface.BOLD), st, length, 0) } } }
            hand.set(if (s.length == 1) s[0] else 'a', Palce.photo(a, s), if (s.length == 1) s.uppercase() else "")
            pp.text = if (play) "⏸" else "▶"; camL.visibility = if (s.length == 1) View.VISIBLE else View.GONE
            camL.text = "📷 " + t("litera ", "letter ") + Palce.base(s[0]).uppercase(); camW.text = "📷 " + t("słowo ", "word ") + w
            camL.setOnClickListener { signFor = Palce.base(s[0]).toString(); pickFiles() }; camW.setOnClickListener { signFor = w; pickFiles() }
        }
        val tick = object : Runnable { override fun run() { if (play && d.isShowing) { pos = (pos + 1) % steps.size; show(); hand.postDelayed(this, 1300) } } }
        pp = btn("⏸", t("Odtwarzaj / zatrzymaj", "Play / pause")) { play = !play; show(); if (play) hand.postDelayed(tick, 1300) }
        camL = btn("📷", t("Moje zdjęcie tej litery (zamiast rysunku)", "My photo of this letter (instead of the drawing)")) {}
        camW = btn("📷", t("Moje zdjęcie znaku całego słowa (słowniczek)", "My photo of the sign for the whole word (glossary)")) {}
        camL.textSize = 15f; camW.textSize = 15f
        signDone = { build(); pos = pos.coerceAtMost(steps.size - 1); if (d.isShowing) show() }
        d.setContentView(LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; setBackgroundColor(Color.rgb(0x13, 0x10, 0x26))
            addView(top); addView(hand)
            addView(LinearLayout(a).apply { addView(btn("◀", t("Poprzednia", "Previous")) { play = false; pos = (pos - 1 + steps.size) % steps.size; show() }); addView(pp)
                addView(btn("▶▶", t("Następna", "Next")) { play = false; pos = (pos + 1) % steps.size; show() }); addView(btn("✕", t("Zamknij", "Close")) { d.dismiss() }) })
            addView(LinearLayout(a).apply { addView(camL); addView(camW) }) })
        d.setOnDismissListener { play = false; signDone = null }
        d.show(); show(); hand.postDelayed(tick, 1300)
    }

    // ☑ kilka wiadomości naraz (jak w WhatsApp): krótkie pozycje, pod listą rząd dużych przycisków z podpisami – przekaż, kopiuj, usuń u mnie, usuń u wszystkich
    private fun select(c: Komunikator.Contact, first: Komunikator.Msg) {
        val ms = k.chat(c.id).takeLast(100).reversed(); val pick = BooleanArray(ms.size) { ms[it] === first }
        val fmt = java.text.SimpleDateFormat("d.MM HH:mm", Locale.getDefault())
        val sel = { ms.filterIndexed { i, _ -> pick[i] }.reversed() }
        var dlg: AlertDialog? = null
        fun act(icon: String, label: String, run: () -> Unit) = TextView(a).apply {
            text = icon + "\n" + label; gravity = Gravity.CENTER; textSize = 13f; setTextColor(Color.WHITE); setPadding(px(2), px(8), px(2), px(8))
            background = GradientDrawable().apply { setColor(Color.argb(0x50, 0x8B, 0x5C, 0xF6)); cornerRadius = px(12).toFloat() }
            setOnClickListener { if (sel().isEmpty()) Toast.makeText(a, t("Zaznacz wiadomości", "Select messages"), Toast.LENGTH_SHORT).show() else { dlg?.dismiss(); run() } }
            layoutParams = LinearLayout.LayoutParams(0, -2, 1f).apply { setMargins(px(3), 0, px(3), 0) }
        }
        val bar = LinearLayout(a).apply {
            setPadding(px(10), px(6), px(10), px(10))
            addView(act("↪", t("Przekaż", "Forward")) { forwardAll(c, sel()) })
            addView(act("📋", t("Kopiuj", "Copy")) {
                val txt = sel().joinToString("\n") { "[" + fmt.format(java.util.Date(it.ts)) + "] " + (if (it.mine) t("Ja", "Me") else c.name) + ": " + it.text }
                (a.getSystemService(Context.CLIPBOARD_SERVICE) as android.content.ClipboardManager).setPrimaryClip(android.content.ClipData.newPlainText("Velivo", txt)); Toast.makeText(a, t("Skopiowano", "Copied"), Toast.LENGTH_SHORT).show() })
            addView(act("🗑", t("U mnie", "For me")) { val s0 = sel()
                Dlg().setMessage(t("Usunąć zaznaczone u mnie: ", "Delete selected for me: ") + s0.size + "?")
                    .setPositiveButton(t("Usuń", "Delete")) { _, _ -> s0.forEach { k.deleteLocal(c, it) } }.setNegativeButton(android.R.string.cancel, null).show() })
            addView(act("🚫", t("U wszystkich", "For everyone")) { val s0 = sel(); val mine = s0.filter { it.mine && !it.text.startsWith("🚫") }; val other = s0.filter { !it.mine }
                Dlg().setMessage(t("Usunąć u wszystkich Twoje zaznaczone wiadomości: ", "Delete for everyone your selected messages: ") + mine.size +
                        (if (other.isNotEmpty()) t("\nWiadomości rozmówcy (${other.size}) znikną tylko u Ciebie.", "\nThe other person's messages (${other.size}) will disappear only for you.") else "") + "?")
                    .setPositiveButton(t("Usuń", "Delete")) { _, _ -> other.forEach { k.deleteLocal(c, it) }; Thread { mine.forEach { k.deleteForAll(c, it) } }.start() }.setNegativeButton(android.R.string.cancel, null).show() })
        }
        // pozycja: godzina i początek wiadomości w jednej linii (pełne wiadomości były wysokie na pół ekranu)
        dlg = Dlg().setTitle("☑ " + c.name).setMultiChoiceItems(ms.map { (if (it.mine) "› " else "") + fmt.format(java.util.Date(it.ts)) + "  " + it.text.replace('\n', ' ').let { x -> if (x.length > 48) x.take(46) + "…" else x } }.toTypedArray(), pick) { _, i, on -> pick[i] = on }
            .setView(bar).show()
    }

    private var onReply: ((Komunikator.Msg) -> Unit)? = null
    // ↪ przekazanie: tekst albo plik do wybranych osób / grup
    private fun forward(from: Komunikator.Contact, m: Komunikator.Msg) = forwardAll(from, listOf(m))
    // 🔗 Udostępnij → Komunikator: link / tekst z przeglądarki i innych aplikacji - wybór rozmowy, tekst w polu wiadomości (jak WhatsApp), ➤ wysyła z podglądem linku
    fun shareText(text: String) {
        val cs = k.contacts.toList(); if (text.isBlank()) return
        if (cs.isEmpty()) { show(); Toast.makeText(a, t("Najpierw dodaj kontakt", "Add a contact first"), Toast.LENGTH_LONG).show(); return }
        Dlg().setTitle("🔗 " + t("Wyślij do…", "Send to…")).setItems(cs.map { (if (it.isGroup) "👥 " else "") + it.name }.toTypedArray()) { _, i ->
            val c = cs[i]; k.setDraft(c.id, k.draft(c.id).let { if (it.isBlank()) text.trim() else it.trimEnd() + " " + text.trim() }); show(); openChat(c)
        }.setNegativeButton(android.R.string.cancel, null).show()
    }
    private fun forwardAll(from: Komunikator.Contact, ms: List<Komunikator.Msg>) {
        val cs = k.contacts.filter { it.id != from.id }; if (cs.isEmpty() || ms.isEmpty()) return
        val pick = BooleanArray(cs.size)
        Dlg().setTitle("↪ " + t("Przekaż do…", "Forward to…")).setMultiChoiceItems(cs.map { (if (it.isGroup) "👥 " else "") + it.name }.toTypedArray(), pick) { _, i, on -> pick[i] = on }
            .setPositiveButton(t("Wyślij", "Send")) { _, _ ->
                for (to in cs.filterIndexed { i, _ -> pick[i] }) {
                    val fs = ms.mapNotNull { m -> m.path?.let { java.io.File(it) }?.takeIf { m.file && it.exists() } }
                    if (fs.isNotEmpty()) { attachTo = to; sendFiles(fs.map { Uri.fromFile(it) }, true) }   // przekazanie - bez drugiego pytania
                    val txt = ms.filter { m -> !(m.file && m.path?.let { java.io.File(it).exists() } == true) }.map { it.text }
                    if (txt.isNotEmpty()) Thread { txt.forEach { k.send(to, "↪ " + it) } }.start()
                }
            }.setNegativeButton(android.R.string.cancel, null).show()
    }
    // 🖼 zdjęcia, filmy, głosówki i pliki z rozmowy w jednym miejscu (najnowsze u góry)
    private fun gallery(c: Komunikator.Contact) {
        val ms = k.chat(c.id).filter { m -> m.path?.let { java.io.File(it).exists() } == true }.reversed()
        if (ms.isEmpty()) { Toast.makeText(a, t("Brak plików w tej rozmowie", "No files in this chat"), Toast.LENGTH_SHORT).show(); return }
        // jak WhatsApp: siatka miniatur (zdjęcie / klatka filmu), pod spodem tylko data; inne pliki - ikona i rodzaj
        var dlg: AlertDialog? = null
        val sel = HashSet<Int>()   // 🗑 przytrzymanie - zaznaczanie (potem stuknięcia dokładają / zdejmują), usuwanie wybranych
        val vids = setOf("mp4", "3gp", "webm", "mkv", "mov")
        val grid = android.widget.GridView(a).apply {
            numColumns = 3; horizontalSpacing = px(4); verticalSpacing = px(4); setPadding(px(8), px(4), px(8), px(4)); stretchMode = android.widget.GridView.STRETCH_COLUMN_WIDTH
            adapter = object : android.widget.BaseAdapter() {
                override fun getCount() = ms.size; override fun getItem(i: Int) = ms[i]; override fun getItemId(i: Int) = i.toLong()
                override fun getView(i: Int, v: View?, parent: android.view.ViewGroup): View {
                    val m = ms[i]; val p = m.path!!; val vid = p.substringAfterLast('.').lowercase() in vids
                    val box = LinearLayout(a).apply { orientation = LinearLayout.VERTICAL; gravity = Gravity.CENTER_HORIZONTAL }
                    val img = android.widget.ImageView(a).apply { scaleType = android.widget.ImageView.ScaleType.CENTER_CROP; layoutParams = LinearLayout.LayoutParams(-1, px(104))
                        background = GradientDrawable().apply { setColor(Color.argb(60, 128, 128, 128)); cornerRadius = px(8).toFloat() }; clipToOutline = true }
                    val emo = TextView(a).apply { textSize = 34f; gravity = Gravity.CENTER; setTextColor(ink); layoutParams = LinearLayout.LayoutParams(-1, px(104))
                        background = GradientDrawable().apply { setColor(Color.argb(60, 128, 128, 128)); cornerRadius = px(8).toFloat() }
                        text = if (p.contains("Glosowa-")) "🎤" else if (p.endsWith(".apk", true)) "📲" else "📄" }
                    if (k.isImage(p) || vid) { box.addView(img); Thread { val b = synchronized(thumbs) { if (vid) vthumb(p) else thumb(p) }; img.post { if (b != null) img.setImageBitmap(b) else { box.removeView(img); box.addView(emo, 0) } } }.start() }
                    else box.addView(emo)
                    box.addView(TextView(a).apply { text = (if (i in sel) "✅ " else "") + when_(m.ts); textSize = 12f; setTextColor(if (i in sel) green else dim); gravity = Gravity.CENTER; maxLines = 1; setPadding(0, px(2), 0, px(4)) })
                    if (i in sel) { box.background = GradientDrawable().apply { setStroke(px(3), green); cornerRadius = px(10).toFloat() }; box.setPadding(px(3), px(3), px(3), 0) }
                    return box
                }
            }
        }
        fun mark(i: Int) {
            if (!sel.add(i)) sel.remove(i)
            (grid.adapter as android.widget.BaseAdapter).notifyDataSetChanged()
            dlg?.setTitle("🖼 " + c.name + if (sel.isEmpty()) "" else "  ·  " + t("zaznaczone: ", "selected: ") + sel.size)
            dlg?.getButton(AlertDialog.BUTTON_POSITIVE)?.visibility = if (sel.isEmpty()) View.GONE else View.VISIBLE
        }
        grid.setOnItemLongClickListener { _, _, i, _ -> mark(i); true }
        grid.setOnItemClickListener { _, _, i, _ ->
            if (sel.isNotEmpty()) { mark(i); return@setOnItemClickListener }
            val p = ms[i].path!!; dlg?.dismiss()
            if (k.isImage(p)) showPhoto(p, photos(c)) else if (p.contains("Glosowa-")) play(p) else openFile(p)
        }
        dlg = Dlg().setTitle("🖼 " + c.name).setView(grid).setPositiveButton("✅ " + t("Zaznaczone…", "Selected…"), null).setNegativeButton(t("Zamknij", "Close"), null).show()
        dlg?.getButton(AlertDialog.BUTTON_POSITIVE)?.apply {
            visibility = View.GONE
            setOnClickListener {
                val pick = sel.sorted().map { ms[it] }
                val acts = arrayOf("📥 " + t("Przenieś do Galerii (i usuń z Velivo)", "Move to Gallery (and remove from Velivo)"), "↪ " + t("Przekaż", "Forward"), "🗑 " + t("Usuń", "Delete"))
                Dlg().setTitle(t("Zaznaczone: ", "Selected: ") + pick.size).setItems(acts) { _, w ->
                    when (w) {
                        0 -> { dlg?.dismiss(); Thread {
                            val done = pick.filter { m -> toGallery(m.path!!) }
                            a.runOnUiThread {
                                done.forEach { m -> k.deleteLocal(c, m) }
                                Toast.makeText(a, "📥 " + t("Przeniesiono: ", "Moved: ") + done.size + (if (done.size < pick.size) "  ·  " + t("nie udało się: ", "failed: ") + (pick.size - done.size) else "") + "\n" + t("Zdjęcia: Obrazy/Velivo, filmy: Filmy/Velivo, inne: Pobrane", "Photos: Pictures/Velivo, videos: Movies/Velivo, other: Downloads"), Toast.LENGTH_LONG).show()
                            }
                        }.start() }
                        1 -> { dlg?.dismiss(); forwardAll(c, pick) }
                        else -> Dlg().setMessage(t("Usunąć ${pick.size} z rozmowy i z telefonu? Tego nie da się cofnąć. (Kopie zapisane w Galerii / Pobranych zostają.)", "Delete ${pick.size} from the chat and the phone? This cannot be undone. (Copies saved in Gallery / Downloads stay.)"))
                            .setPositiveButton(t("Usuń", "Delete")) { _, _ ->
                                pick.forEach { m -> k.deleteLocal(c, m) }; dlg?.dismiss()
                                Toast.makeText(a, "🗑 " + t("Usunięto: ", "Deleted: ") + pick.size, Toast.LENGTH_SHORT).show()
                            }.setNegativeButton(android.R.string.cancel, null).show()
                    }
                }.show()
            }
        }
        Toast.makeText(a, t("Przytrzymaj, aby zaznaczyć – potem przenieś do Galerii, przekaż albo usuń", "Hold to select – then move to Gallery, forward or delete"), Toast.LENGTH_SHORT).show()
    }

    // 💾 rozmowa jako tekst w Pobranych
    private fun exportChat(c: Komunikator.Contact) {
        val fmt = java.text.SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.getDefault())
        val f = java.io.File(a.cacheDir, "Velivo " + c.name.filter { it.isLetterOrDigit() || it == ' ' }.trim() + " " + java.text.SimpleDateFormat("yyyy-MM-dd HH-mm", Locale.getDefault()).format(java.util.Date()) + ".txt")
        f.writeText(k.chat(c.id).joinToString("\n") { "[" + fmt.format(java.util.Date(it.ts)) + "] " + (if (it.mine) t("Ja", "Me") else c.name) + ": " + it.text })
        Toast.makeText(a, if (toDownloads(f.path) != null) t("Zapisano w Pobranych: ", "Saved to Downloads: ") + f.name else t("Nie udało się zapisać", "Could not save"), Toast.LENGTH_LONG).show()
        f.delete()
    }

    // plik z rozmowy w Pobranych (raz) - stamtąd otwiera go inna aplikacja
    private val downloaded = HashMap<String, Uri>()
    // 📦 instalacja aplikacji z pliku w rozmowie: sesja PackageInstaller (Android pyta „Zainstalować?”), wynik i powód błędu słowami
    private fun installApk(path: String) {
        val f = java.io.File(path)
        Toast.makeText(a, t("Przygotowuję instalację…", "Preparing the installation…"), Toast.LENGTH_SHORT).show()
        Thread {
            val err = runCatching {
                val pi = a.packageManager.packageInstaller
                val id = pi.createSession(android.content.pm.PackageInstaller.SessionParams(android.content.pm.PackageInstaller.SessionParams.MODE_FULL_INSTALL))
                val act = "pl.velivo.komunikator.INSTALL.$id"
                val rcv = object : android.content.BroadcastReceiver() {
                    override fun onReceive(c0: Context, i: android.content.Intent) {
                        when (i.getIntExtra(android.content.pm.PackageInstaller.EXTRA_STATUS, -999)) {
                            android.content.pm.PackageInstaller.STATUS_PENDING_USER_ACTION -> {
                                @Suppress("DEPRECATION") val ui = i.getParcelableExtra<android.content.Intent>(android.content.Intent.EXTRA_INTENT)
                                ui?.let { runCatching { a.startActivity(it.addFlags(android.content.Intent.FLAG_ACTIVITY_NEW_TASK)) } }
                            }
                            android.content.pm.PackageInstaller.STATUS_SUCCESS -> { runCatching { a.unregisterReceiver(this) }; Toast.makeText(a, t("Zainstalowano", "Installed"), Toast.LENGTH_LONG).show() }
                            else -> { runCatching { a.unregisterReceiver(this) }
                                Toast.makeText(a, t("Nie zainstalowano: ", "Not installed: ") + (i.getStringExtra(android.content.pm.PackageInstaller.EXTRA_STATUS_MESSAGE) ?: "?"), Toast.LENGTH_LONG).show() }
                        }
                    }
                }
                if (Build.VERSION.SDK_INT >= 33) a.registerReceiver(rcv, android.content.IntentFilter(act), Context.RECEIVER_NOT_EXPORTED) else a.registerReceiver(rcv, android.content.IntentFilter(act))
                pi.openSession(id).use { ss ->
                    ss.openWrite("app.apk", 0, f.length()).use { o -> f.inputStream().use { it.copyTo(o) }; ss.fsync(o) }
                    val flags = android.app.PendingIntent.FLAG_UPDATE_CURRENT or (if (Build.VERSION.SDK_INT >= 31) android.app.PendingIntent.FLAG_MUTABLE else 0)
                    ss.commit(android.app.PendingIntent.getBroadcast(a, id, android.content.Intent(act).setPackage(a.packageName), flags).intentSender)
                }
            }.exceptionOrNull()
            if (err != null) a.runOnUiThread { Toast.makeText(a, t("Nie zainstalowano: ", "Not installed: ") + (err.message ?: err.javaClass.simpleName), Toast.LENGTH_LONG).show() }
        }.start()
    }

    private fun toDownloads(path: String): Uri? = downloaded[path] ?: runCatching {
        val f = java.io.File(path)
        val v = android.content.ContentValues().apply {
            put(android.provider.MediaStore.Downloads.DISPLAY_NAME, f.name)
            put(android.provider.MediaStore.Downloads.RELATIVE_PATH, android.os.Environment.DIRECTORY_DOWNLOADS)
        }
        val uri = a.contentResolver.insert(android.provider.MediaStore.Downloads.EXTERNAL_CONTENT_URI, v)!!
        a.contentResolver.openOutputStream(uri)!!.use { o -> f.inputStream().use { it.copyTo(o) } }
        uri
    }.getOrNull()?.also { downloaded[path] = it }

    // 🔊 czytanie wiadomości na głos (syntezator mowy telefonu)
    private var tts: android.speech.tts.TextToSpeech? = null
    private fun speak(text: String) {
        val say = { t0: android.speech.tts.TextToSpeech -> if (t0.isSpeaking) t0.stop() else t0.speak(text, android.speech.tts.TextToSpeech.QUEUE_FLUSH, null, "kom") }
        tts?.let { say(it); return }
        tts = android.speech.tts.TextToSpeech(a) { st -> if (st == android.speech.tts.TextToSpeech.SUCCESS) tts?.let { it.language = Locale.getDefault(); say(it) } }
    }

    // 📥 kopia pliku w Galerii (zdjęcia: Obrazy/Velivo, filmy: Filmy/Velivo), inne do Pobranych; true = zapisane
    private fun toGallery(path: String): Boolean = runCatching {
        val f = java.io.File(path); val ext = f.extension.lowercase()
        val vid = ext in setOf("mp4", "3gp", "webm", "mkv", "mov")
        if (!k.isImage(path) && !vid) return@runCatching toDownloads(path) != null
        val v = android.content.ContentValues().apply {
            put(android.provider.MediaStore.MediaColumns.DISPLAY_NAME, f.name.removePrefix("wyslane-"))
            put(android.provider.MediaStore.MediaColumns.RELATIVE_PATH, (if (vid) android.os.Environment.DIRECTORY_MOVIES else android.os.Environment.DIRECTORY_PICTURES) + "/Velivo")
        }
        val uri = a.contentResolver.insert(if (vid) android.provider.MediaStore.Video.Media.EXTERNAL_CONTENT_URI else android.provider.MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v)!!
        a.contentResolver.openOutputStream(uri)!!.use { o -> f.inputStream().use { it.copyTo(o) } }
        true
    }.getOrDefault(false)

    // 🎤 odtwarzanie wiadomości głosowej w rozmowie (stuknięcie ponownie - stop)
    private var player: android.media.MediaPlayer? = null; private var playing: String? = null
    private fun nextSpeed() = when (k.voiceSpeed) { 1f -> 1.5f; 1.5f -> 2f; else -> 1f }
    private fun speedText(x: Float) = if (x == 1.5f) t("1,5×", "1.5×") else "${x.toInt()}×"
    // ⏳ odliczanie w dymku głosówki: „🎤 ⏸ · 0:04” zamiast „🎤 ▶ · 0:06”; left < 0 - powrót do zwykłego napisu
    private class VoiceUi(val dur: TextView, val play: TextView, val wave: VoiceWave)
    private val voiceViews = HashMap<String, VoiceUi>(); private val voiceTick = Handler(Looper.getMainLooper())
    private val voiceFaces = HashMap<String, android.graphics.Bitmap?>()   // zdjęcia przy głosówkach - raz na osobę
    private fun voiceShow(path: String?, left: Long) {
        val v = voiceViews[path ?: return] ?: return; val full = voiceLength(path) ?: ""
        if (left < 0) { v.dur.text = full; v.play.text = "▶"; v.wave.at = 0f; v.wave.invalidate(); return }
        val tot = full.split(':').let { p -> (p.getOrNull(0)?.toLongOrNull() ?: 0L) * 60000 + (p.getOrNull(1)?.toLongOrNull() ?: 0L) * 1000 }
        v.dur.text = "%d:%02d".format(Locale.ROOT, left / 60000, left / 1000 % 60); v.play.text = "⏸"
        v.wave.at = if (tot > 0) (1f - left.toFloat() / tot).coerceIn(0f, 1f) else 0f; v.wave.invalidate()
    }
    // 〰 fala głosówki: słupki (wzór stały dla pliku - nie z dźwięku), odsłuchana część jaśniejsza, kropka = miejsce odtwarzania
    class VoiceWave(ctx: Context, path: String, private val col: Int) : View(ctx) {
        var at = 0f
        private val bars = java.util.Random(path.hashCode().toLong()).let { r -> FloatArray(32) { 0.25f + 0.75f * r.nextFloat() } }
        private val pt = android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG)
        override fun onDraw(cv: android.graphics.Canvas) {
            val w = width.toFloat(); val h = height.toFloat(); val r = h * 0.18f; val x0 = r; val bw = (w - 2 * r) / bars.size
            for (i in bars.indices) {
                val x = x0 + i * bw + bw / 2; val bh = bars[i] * h * 0.8f
                pt.color = if ((i + 0.5f) / bars.size <= at) col else Color.argb(0x80, Color.red(col), Color.green(col), Color.blue(col)); pt.strokeWidth = bw * 0.55f; pt.strokeCap = android.graphics.Paint.Cap.ROUND
                cv.drawLine(x, (h - bh) / 2, x, (h + bh) / 2, pt)
            }
            pt.color = col; cv.drawCircle(x0 + at * (w - 2 * r), h / 2, r, pt)
        }
    }
    // 🎤 długość głosówki (raz na plik)
    private val lengths: MutableMap<String, String> = java.util.Collections.synchronizedMap(HashMap<String, String>())
    // ⛵ dźwięk wysłania: Velivo (łac. velivolus – „lecący na żaglach”) - krótki, miękki powiew wiatru w żaglu z lekko wznoszącym się tonem.
    // Liczony w programie raz (bez pliku dźwiękowego), cicho (kanał dźwięków systemu), nie gra w trybie cichym ani wibracji.
    private var sail: ShortArray? = null
    private fun sailSound() {
        val am = a.getSystemService(Context.AUDIO_SERVICE) as android.media.AudioManager
        if (am.ringerMode != android.media.AudioManager.RINGER_MODE_NORMAL) return
        Thread {
            runCatching {
                val rate = 44100
                val pcm = sail ?: run {
                    val n = rate * 26 / 100; val out = ShortArray(n); val rnd = java.util.Random(7); var lp = 0.0; var lp2 = 0.0; var ph = 0.0
                    for (i in 0 until n) {
                        val x = i.toDouble() / n
                        val env = Math.sin(Math.PI * Math.pow(x, 0.7)).let { it * it }   // narasta i łagodnie gaśnie
                        val cut = 0.04 + 0.10 * x   // szum coraz jaśniejszy - powiew
                        lp += cut * (rnd.nextGaussian() - lp); lp2 += cut * (lp - lp2)
                        val f = 520.0 + 380.0 * x * x; ph += 2 * Math.PI * f / rate   // ton żagla 520 → 900 Hz
                        val tone = Math.sin(ph) * 0.22 * Math.sin(Math.PI * x)
                        out[i] = ((lp2 * 2.2 * env + tone * env) * 9000).coerceIn(-32000.0, 32000.0).toInt().toShort()
                    }
                    out.also { sail = it }
                }
                val tr = android.media.AudioTrack.Builder()
                    .setAudioAttributes(android.media.AudioAttributes.Builder().setUsage(android.media.AudioAttributes.USAGE_ASSISTANCE_SONIFICATION).setContentType(android.media.AudioAttributes.CONTENT_TYPE_SONIFICATION).build())
                    .setAudioFormat(android.media.AudioFormat.Builder().setEncoding(android.media.AudioFormat.ENCODING_PCM_16BIT).setSampleRate(rate).setChannelMask(android.media.AudioFormat.CHANNEL_OUT_MONO).build())
                    .setTransferMode(android.media.AudioTrack.MODE_STATIC).setBufferSizeInBytes(pcm.size * 2).build()
                tr.write(pcm, 0, pcm.size); tr.play()
                Thread.sleep(400); tr.release()
            }
        }.start()
    }
    private fun voiceLength(path: String?): String? {
        if (path == null || !path.contains("Glosowa-") || !java.io.File(path).exists()) return null
        return lengths.getOrPut(path) {
            val ms = runCatching { android.media.MediaMetadataRetriever().run { setDataSource(path); (extractMetadata(android.media.MediaMetadataRetriever.METADATA_KEY_DURATION)?.toLong() ?: 0L).also { release() } } }.getOrDefault(0L)
            if (ms <= 0) "" else "%d:%02d".format(Locale.ROOT, ms / 60000, ms / 1000 % 60)
        }.ifEmpty { null }
    }
    // 📍 lokalizacja jednorazowo: link do mapy (stuknięcie u odbiorcy otwiera Mapy); bez śledzenia
    @android.annotation.SuppressLint("MissingPermission")
    private fun sendLocation(c: Komunikator.Contact, done: () -> Unit) {
        val perms = arrayOf(android.Manifest.permission.ACCESS_FINE_LOCATION, android.Manifest.permission.ACCESS_COARSE_LOCATION)
        if (perms.none { a.checkSelfPermission(it) == android.content.pm.PackageManager.PERMISSION_GRANTED }) {
            a.requestPermissions(perms, 4715); Toast.makeText(a, t("Zezwól na lokalizację i wybierz 📍 jeszcze raz", "Allow location and choose 📍 again"), Toast.LENGTH_LONG).show(); return }
        val lm = a.getSystemService(android.location.LocationManager::class.java) ?: return
        // jak Mapy: słuchamy naraz wszystkich dozwolonych źródeł (lokalizacja telefonu, sieć, GPS) i bierzemy pierwszy wynik;
        // po 40 s - ostatnie znane położenie z dowolnego źródła (w budynku GPS często milczy, sieć bywa wyłączona w ustawieniach)
        val provs = runCatching { lm.getProviders(true) }.getOrDefault(emptyList())
        val live = listOf("fused", android.location.LocationManager.NETWORK_PROVIDER, android.location.LocationManager.GPS_PROVIDER).filter { it in provs }
        if (live.isEmpty()) { Toast.makeText(a, t("Włącz lokalizację w telefonie", "Turn on location on the phone"), Toast.LENGTH_LONG).show(); return }
        Toast.makeText(a, "📍 " + t("Ustalam położenie…", "Finding location…"), Toast.LENGTH_LONG).show()
        val h = Handler(Looper.getMainLooper()); var sent = false
        lateinit var listener: android.location.LocationListener
        fun send(l: android.location.Location?) {
            if (sent) return
            sent = true; h.removeCallbacksAndMessages(null); runCatching { lm.removeUpdates(listener) }
            if (l == null) {   // co telefon ma - przyczyna widoczna od razu
                val fine = a.checkSelfPermission(android.Manifest.permission.ACCESS_FINE_LOCATION) == android.content.pm.PackageManager.PERMISSION_GRANTED
                Toast.makeText(a, t("Nie udało się ustalić położenia – podejdź do okna albo włącz Wi-Fi", "Could not get the location – move near a window or turn on Wi-Fi") +
                    " (" + live.joinToString(", ") + "; " + t("dokładna: ", "precise: ") + (if (fine) t("tak", "yes") else t("nie", "no")) + ")", Toast.LENGTH_LONG).show(); return }
            k.send(c, "📍 " + t("Moja lokalizacja", "My location") + "\nhttps://maps.google.com/?q=" + String.format(Locale.ROOT, "%.6f,%.6f", l.latitude, l.longitude)); done()
        }
        listener = object : android.location.LocationListener {   // wszystkie metody - Android 10 nie ma domyślnych
            override fun onLocationChanged(l: android.location.Location) = send(l)
            override fun onProviderEnabled(p: String) {}
            override fun onProviderDisabled(p: String) {}
            @Deprecated("Android 10") override fun onStatusChanged(p: String?, st: Int, e: android.os.Bundle?) {}
        }
        // świeże ostatnie położenie (do 2 min) - od razu, bez czekania
        provs.mapNotNull { p -> runCatching { lm.getLastKnownLocation(p) }.getOrNull() }.maxByOrNull { it.time }
            ?.takeIf { System.currentTimeMillis() - it.time < 120000 }?.let { send(it); return }
        live.forEach { p -> runCatching { lm.requestLocationUpdates(p, 0L, 0f, listener, Looper.getMainLooper()) } }
        h.postDelayed({ send(provs.mapNotNull { p -> runCatching { lm.getLastKnownLocation(p) }.getOrNull() }.maxByOrNull { it.time }) }, 40000)
    }

    private var voiceBoost: android.media.audiofx.LoudnessEnhancer? = null
    // tryb rozmowy pozostały po przerwanej rozmowie (Velivo / inna aplikacja) - głosówki nagrywały i grały cicho, przez słuchawkę rozmów
    private fun audioNormal() { if (callView == null) runCatching { (a.getSystemService(Context.AUDIO_SERVICE) as android.media.AudioManager).let { if (it.mode == android.media.AudioManager.MODE_IN_COMMUNICATION) it.mode = android.media.AudioManager.MODE_NORMAL } } }
    private fun play(path: String) {
        audioNormal()
        val was = playing; player?.let { runCatching { it.stop() }; it.release() }; player = null; playing = null
        voiceTick.removeCallbacksAndMessages(null); voiceShow(was, -1)
        if (was == path) return
        player = runCatching { android.media.MediaPlayer().apply { setDataSource(path); setOnCompletionListener { it.release(); if (player === it) { player = null; playing = null; voiceTick.removeCallbacksAndMessages(null); voiceShow(path, -1) } }; prepare(); start()
            if (k.voiceSpeed != 1f) playbackParams = playbackParams.setSpeed(k.voiceSpeed)
            // 🔊 głosówki z mikrofonu telefonu bywają bardzo ciche (surowy mikrofon, bez wzmocnienia) - głośniej o 12 dB, ogranicznik nie przesteruje
            runCatching { voiceBoost?.release(); voiceBoost = android.media.audiofx.LoudnessEnhancer(audioSessionId).apply { setTargetGain(1200); enabled = true } } } }.getOrNull()   // ⏩ 1,5× / 2×
        if (player != null) { playing = path; Toast.makeText(a, "▶ " + t("Wiadomość głosowa (stuknij, by zatrzymać)", "Voice message (tap to stop)"), Toast.LENGTH_SHORT).show()
            voiceTick.post(object : Runnable { override fun run() {
                val p = player ?: return; if (playing != path) return
                voiceShow(path, runCatching { ((p.duration - p.currentPosition) / k.voiceSpeed).toLong() + 999 }.getOrDefault(0L)); voiceTick.postDelayed(this, 250)
            } }) }
        else Toast.makeText(a, t("Nie udało się odtworzyć", "Could not play"), Toast.LENGTH_SHORT).show()
    }

    // link: najpierw aplikacja przypisana do takich linków (np. YouTube), inaczej domyślna przeglądarka
    private fun openLink(url: String, sure: Boolean = false) {
        if (!sure) Ochrona.linkFake(url)?.let { d ->   // 🛡 podróbka znanej firmy - najpierw ostrzeżenie (inne przeglądarki tego nie sprawdzają)
            Dlg().setTitle("⚠ " + t("Uwaga – możliwe oszustwo", "Warning – possible scam"))
                .setMessage(t("Ten link udaje ", "This link imitates ") + (if (d == "xn") t("znaną stronę (podmienione litery)", "a known site (look-alike letters)") else d) + t(".\n\nNie podawaj tam haseł, kodów BLIK ani danych karty.", ".\n\nDon't enter passwords, codes or card details there."))
                .setPositiveButton(t("Nie otwieraj", "Don't open"), null).setNegativeButton(t("Otwórz mimo to", "Open anyway")) { _, _ -> openLink(url, true) }.show()
            return
        }
        val i = android.content.Intent(android.content.Intent.ACTION_VIEW, Uri.parse(url)).addCategory(android.content.Intent.CATEGORY_BROWSABLE)
        if (Build.VERSION.SDK_INT >= 30 && runCatching { a.startActivity(android.content.Intent(i).addFlags(android.content.Intent.FLAG_ACTIVITY_REQUIRE_NON_BROWSER)) }.isSuccess) return
        // przeglądarką jest samo Velivo - komunikator się zamyka, żeby strona była widoczna (inaczej otwierała się pod nim)
        if (a.packageManager.resolveActivity(i, android.content.pm.PackageManager.MATCH_DEFAULT_ONLY)?.activityInfo?.packageName == a.packageName) screen?.dismiss()
        runCatching { a.startActivity(i) }.onFailure { Toast.makeText(a, t("Nie udało się otworzyć", "Could not open"), Toast.LENGTH_SHORT).show() }
    }

    private fun openFile(path: String) {
        if (k.isImage(path) && java.io.File(path).exists()) { showPhoto(path); return }   // 🔍 zdjęcie zawsze w Velivo (pełny ekran, powiększanie) - nie w obcej aplikacji
        // 📦 aplikacja (.apk): instalator Androida; za pierwszym razem zgoda „Instaluj nieznane aplikacje” dla Velivo
        if (path.endsWith(".apk", true) && !a.packageManager.canRequestPackageInstalls()) {
            Toast.makeText(a, t("Pozwól Velivo instalować aplikacje, wróć i stuknij plik jeszcze raz", "Allow Velivo to install apps, then come back and tap the file again"), Toast.LENGTH_LONG).show()
            runCatching { a.startActivity(android.content.Intent(android.provider.Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + a.packageName))) }
            return
        }
        // 📦 ta sama aplikacja podpisana innym kluczem (zbudowana na innym komputerze) - Android jej nie zainstaluje; powiedz wprost zamiast cichej porażki
        if (path.endsWith(".apk", true)) runCatching {
            val pm = a.packageManager; val f = android.content.pm.PackageManager.GET_SIGNING_CERTIFICATES
            val apk = pm.getPackageArchiveInfo(path, f); val pkg = apk?.packageName
            val have = pkg?.let { runCatching { pm.getPackageInfo(it, f) }.getOrNull() }
            fun sig(i: android.content.pm.PackageInfo?) = i?.signingInfo?.apkContentsSigners?.map { it.toCharsString() }?.toSet()
            if (have != null && sig(apk) != null && sig(apk) != sig(have)) {
                Dlg().setTitle("📦 " + t("Inny podpis aplikacji", "Different app signature"))
                    .setMessage(t("Ta wersja została zbudowana na innym komputerze (innym kluczem). Android nie zainstaluje jej na obecną.\n\nPoproś o plik z komputera, na którym zbudowano Twoją obecną wersję – albo odinstaluj aplikację i zainstaluj tę (wcześniej zrób kopię zapasową rozmów).",
                        "This version was built on another computer (another key). Android will not install it over the current one.\n\nAsk for the file from the computer that built your current version – or uninstall the app and install this one (back up your chats first)."))
                    .setPositiveButton(android.R.string.ok, null).show()
                return
            }
        }
        if (path.endsWith(".apk", true)) { installApk(path); return }   // 📦 instalacja wprost z pliku (PackageInstaller) - bez kopii w Pobranych, błąd słowami
        val uri = toDownloads(path) ?: run { Toast.makeText(a, t("Nie udało się otworzyć", "Could not open"), Toast.LENGTH_SHORT).show(); return }
        val mime = android.webkit.MimeTypeMap.getSingleton().getMimeTypeFromExtension(path.substringAfterLast('.', "").lowercase()) ?: if (path.endsWith(".apk", true)) "application/vnd.android.package-archive" else "*/*"
        // 🎬 film - najpierw odtwarzacz Velivo (VLC, wszystkie kodeki: H.265, MKV, WebM…), gdy jest przeglądarka Velivo; inaczej odtwarzacz telefonu
        if (mime.startsWith("video/") || mime.startsWith("audio/")) for (pk in listOf("pl.velivo.odtwarzacz", "pl.velivo.browser", "pl.velivo"))   // Velivo Odtwarzacz, przeglądarka Velivo, wersja ze sklepu - ten sam odtwarzacz (film i muzyka)
            if (runCatching { a.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW).setDataAndType(uri, mime)
                .setClassName(pk, "pl.velivo.browser.PlayerActivity").addFlags(android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION)) }.isSuccess) return
        runCatching { a.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW).setDataAndType(uri, mime).addFlags(android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION)) }
            .onFailure { Toast.makeText(a, t("Zapisano w Pobranych – brak aplikacji do otwarcia", "Saved to Downloads – no app to open it"), Toast.LENGTH_LONG).show() }
    }

    // 📤 plik z rozmowy do innej aplikacji (WhatsApp, Gmail…) - jak „Udostępnij” w WhatsApp; ten sam adres co „Otwórz” (kopia w Pobranych, zapamiętana)
    private fun shareOut(path: String) {
        val uri = toDownloads(path) ?: run { Toast.makeText(a, t("Nie udało się udostępnić", "Could not share"), Toast.LENGTH_SHORT).show(); return }
        val mime = android.webkit.MimeTypeMap.getSingleton().getMimeTypeFromExtension(path.substringAfterLast('.', "").lowercase()) ?: "*/*"
        runCatching { a.startActivity(android.content.Intent.createChooser(android.content.Intent(android.content.Intent.ACTION_SEND).setType(mime).putExtra(android.content.Intent.EXTRA_STREAM, uri)
            .addFlags(android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION), t("Udostępnij", "Share"))) }
            .onFailure { Toast.makeText(a, t("Brak aplikacji do udostępnienia", "No app to share with"), Toast.LENGTH_LONG).show() }
    }
    private fun saveToGallery(path: String) {
        val ok = runCatching {
            val f = java.io.File(path)
            val v = android.content.ContentValues().apply {
                put(android.provider.MediaStore.Images.Media.DISPLAY_NAME, f.name.removePrefix("wyslane-"))
                put(android.provider.MediaStore.Images.Media.RELATIVE_PATH, android.os.Environment.DIRECTORY_PICTURES + "/Velivo")
            }
            val uri = a.contentResolver.insert(android.provider.MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v)!!
            a.contentResolver.openOutputStream(uri)!!.use { o -> f.inputStream().use { it.copyTo(o) } }
        }.isSuccess
        Toast.makeText(a, if (ok) t("Zapisano w Galerii (Obrazy/Velivo)", "Saved to Gallery (Pictures/Velivo)") else t("Nie udało się zapisać", "Could not save"), Toast.LENGTH_SHORT).show()
    }

    // miniatury raz na plik (rozmowa odświeża się często)
    private val thumbs: MutableMap<String, android.graphics.Bitmap?> = java.util.Collections.synchronizedMap(HashMap<String, android.graphics.Bitmap?>())
    private var waitB: android.graphics.Bitmap? = null
    private fun waitBmp(): android.graphics.Bitmap = waitB ?: android.graphics.Bitmap.createBitmap(px(240), px(160), android.graphics.Bitmap.Config.ARGB_8888).apply { eraseColor(Color.argb(60, 128, 128, 128)) }.also { waitB = it }   // miejsce na miniaturę, zanim policzy się w tle
    private fun thumb(path: String): android.graphics.Bitmap? = if (thumbs.containsKey(path)) thumbs[path] else decode(path, px(240)).also { thumbs[path] = it }   // nieudane też zapamiętane (getOrPut z null dekodował za każdym razem)
    // 🎬 miniatura filmu: pierwsza klatka (z obrotem z telefonu), na środku ▶, w rogu 🎥 i długość
    private fun vthumb(path: String): android.graphics.Bitmap? = if (thumbs.containsKey(path)) thumbs[path] else vthumbMake(path).also { thumbs[path] = it }
    private fun vthumbMake(path: String): android.graphics.Bitmap? = run { runCatching {
        val r = android.media.MediaMetadataRetriever(); r.setDataSource(path)
        val fr = r.getFrameAtTime(500_000) ?: r.frameAtTime; val ms = r.extractMetadata(android.media.MediaMetadataRetriever.METADATA_KEY_DURATION)?.toLongOrNull() ?: 0L; r.release()
        fr ?: return@runCatching null
        val sc = px(240).toFloat() / maxOf(fr.width, fr.height); val b = android.graphics.Bitmap.createScaledBitmap(fr, (fr.width * sc).toInt().coerceAtLeast(1), (fr.height * sc).toInt().coerceAtLeast(1), true).copy(android.graphics.Bitmap.Config.ARGB_8888, true)
        val cv = android.graphics.Canvas(b); val p = android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG)
        val cx = b.width / 2f; val cy = b.height / 2f; val rad = px(26).toFloat()
        p.color = Color.argb(0x90, 0, 0, 0); cv.drawCircle(cx, cy, rad, p)
        p.color = Color.WHITE; cv.drawPath(android.graphics.Path().apply { moveTo(cx - rad * 0.35f, cy - rad * 0.5f); lineTo(cx + rad * 0.55f, cy); lineTo(cx - rad * 0.35f, cy + rad * 0.5f); close() }, p)
        val txt = "🎥 " + (ms / 60000) + ":" + "%02d".format((ms / 1000) % 60); p.textSize = px(14).toFloat(); p.setShadowLayer(px(3).toFloat(), 0f, 0f, Color.BLACK)
        cv.drawText(txt, px(8).toFloat(), b.height - px(8).toFloat(), p); b
    }.getOrNull() }
    private fun decode(path: String, maxSide: Int): android.graphics.Bitmap? = runCatching {
        val o = android.graphics.BitmapFactory.Options().apply { inJustDecodeBounds = true }
        android.graphics.BitmapFactory.decodeFile(path, o)
        if (o.outWidth <= 0) return null
        var smp = 1; while (maxOf(o.outWidth, o.outHeight) / (smp * 2) >= maxSide) smp *= 2
        upright(android.graphics.BitmapFactory.decodeFile(path, android.graphics.BitmapFactory.Options().apply { inSampleSize = smp }), runCatching { android.media.ExifInterface(path) }.getOrNull())
    }.getOrNull()

    // zdjęcie na cały ekran (stuknięcie zamyka)
    // 🎞 ruchomy GIF (Android 9+: AnimatedImageDrawable); inne obrazy - bez zmian
    private val gifs = android.util.LruCache<String, android.graphics.drawable.AnimatedImageDrawable>(12)   // ruchome GIF-y - dekodowane raz, nie przy każdym odświeżeniu
    private fun gif(v: android.widget.ImageView, path: String) {
        if (!path.endsWith(".gif", true)) return
        runCatching {
            val d = gifs.get(path) ?: (android.graphics.ImageDecoder.decodeDrawable(android.graphics.ImageDecoder.createSource(java.io.File(path))) as? android.graphics.drawable.AnimatedImageDrawable)?.also { gifs.put(path, it) } ?: return
            v.setImageDrawable(d); d.start()
        }
    }
    private fun photos(c: Komunikator.Contact) = k.chat(c.id).mapNotNull { m -> m.path?.takeIf { k.isImage(it) && java.io.File(it).exists() } }
    // przesunięcie palcem ←/→ - poprzednie/następne zdjęcie z rozmowy
    private fun showPhoto(path: String, all: List<String> = listOf(path)) {
        if (!java.io.File(path).exists()) { Toast.makeText(a, t("Nie ma już tego zdjęcia na telefonie: ", "This photo is no longer on the phone: ") + java.io.File(path).name, Toast.LENGTH_LONG).show(); return }
        runCatching { showPhotoNow(path, all) }.onFailure { Toast.makeText(a, t("Nie udało się otworzyć zdjęcia: ", "Could not open the photo: ") + it.javaClass.simpleName + " " + (it.message ?: ""), Toast.LENGTH_LONG).show() }   // powód zamiast ciszy
    }
    private fun showPhotoNow(path: String, all: List<String>) {
        var i = all.indexOf(path).coerceAtLeast(0); val list = if (all.contains(path)) all else listOf(path)
        val max = maxOf(a.resources.displayMetrics.widthPixels, a.resources.displayMetrics.heightPixels)
        val d = android.app.Dialog(a, android.R.style.Theme_Black_NoTitleBar_Fullscreen)
        val v = android.widget.ImageView(a).apply { scaleType = android.widget.ImageView.ScaleType.FIT_CENTER; setBackgroundColor(Color.BLACK)
            contentDescription = t("Zdjęcie – dwa palce: powiększ i obróć, dwa stuknięcia: powiększ, przesuń: następne", "Photo – two fingers: zoom and rotate, double tap: zoom, swipe: next") }
        // 🔍 powiększanie (dwa palce / dwa stuknięcia), przesuwanie powiększonego, ↻ obrót dwoma palcami i ⟳ co 90°
        fun reset() { v.animate().scaleX(1f).scaleY(1f).translationX(0f).translationY(0f).rotation(0f).setDuration(150).start() }
        fun show() { v.scaleX = 1f; v.scaleY = 1f; v.translationX = 0f; v.translationY = 0f; v.rotation = 0f; v.setImageBitmap(decode(list[i], max)); gif(v, list[i]) }
        val sg = android.view.ScaleGestureDetector(a, object : android.view.ScaleGestureDetector.SimpleOnScaleGestureListener() {
            override fun onScale(det: android.view.ScaleGestureDetector): Boolean { val z = (v.scaleX * det.scaleFactor).coerceIn(1f, 6f); v.scaleX = z; v.scaleY = z; return true }
        })
        val g = android.view.GestureDetector(a, object : android.view.GestureDetector.SimpleOnGestureListener() {
            override fun onDown(e: android.view.MotionEvent) = true
            override fun onSingleTapConfirmed(e: android.view.MotionEvent): Boolean { if (v.scaleX <= 1.01f && v.rotation % 360f == 0f) d.dismiss(); return true }
            override fun onDoubleTap(e: android.view.MotionEvent): Boolean { if (v.scaleX > 1.01f) reset() else v.animate().scaleX(2.5f).scaleY(2.5f).setDuration(150).start(); return true }
            override fun onLongPress(e: android.view.MotionEvent) { if (v.scaleX <= 1.01f) saveToGallery(list[i]) }
            override fun onScroll(e1: android.view.MotionEvent?, e2: android.view.MotionEvent, dx: Float, dy: Float): Boolean {
                if (v.scaleX <= 1.01f || e2.pointerCount > 1) return false; v.translationX -= dx; v.translationY -= dy; return true }
            override fun onFling(e1: android.view.MotionEvent?, e2: android.view.MotionEvent, vx: Float, vy: Float): Boolean {
                if (v.scaleX > 1.01f || Math.abs(vx) < Math.abs(vy)) return false
                val n = if (vx < 0) i + 1 else i - 1; if (n in list.indices) { i = n; show() }; return true
            }
        })
        var a0 = 0f; var r0 = 0f
        fun ang(e: android.view.MotionEvent) = Math.toDegrees(Math.atan2((e.getY(1) - e.getY(0)).toDouble(), (e.getX(1) - e.getX(0)).toDouble())).toFloat()
        v.setOnTouchListener { _, e ->
            if (e.pointerCount == 2) when (e.actionMasked) {
                android.view.MotionEvent.ACTION_POINTER_DOWN -> { a0 = ang(e); r0 = v.rotation }
                android.view.MotionEvent.ACTION_MOVE -> v.rotation = r0 + ang(e) - a0
            }
            sg.onTouchEvent(e); g.onTouchEvent(e); true
        }
        fun btn(l: String, tip: String, act: () -> Unit) = TextView(a).apply { text = l; textSize = 24f; setTextColor(Color.WHITE); gravity = Gravity.CENTER; contentDescription = tip; tooltipText = tip
            background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.argb(0x90, 0x30, 0x30, 0x30)) }; setOnClickListener { act() } }
        val bar = LinearLayout(a).apply { setPadding(px(12), px(12), px(12), px(12))
            addView(btn("⟳", t("Obróć o 90°", "Rotate 90°")) { v.animate().rotation(Math.round(v.rotation / 90f) * 90f + 90f).setDuration(150).start() }, LinearLayout.LayoutParams(px(52), px(52)).apply { rightMargin = px(10) })
            addView(btn("1:1", t("Pierwotny wygląd", "Reset")) { reset() }, LinearLayout.LayoutParams(px(52), px(52)).apply { rightMargin = px(10) })
            addView(btn("✕", t("Zamknij", "Close")) { d.dismiss() }, LinearLayout.LayoutParams(px(52), px(52))) }
        show(); d.setContentView(android.widget.FrameLayout(a).apply { setBackgroundColor(Color.BLACK); clipChildren = true; addView(v); addView(bar, android.widget.FrameLayout.LayoutParams(-2, -2, Gravity.TOP or Gravity.END)) }); d.show()
    }

    private fun ColorDrawableCompat(c: Int) = android.graphics.drawable.ColorDrawable(c)
}

// 🖥 ekran telefonu w rozmowie (pomoc zdalna): Android pyta o zgodę, pasek powiadomień pokazuje, że ekran jest pokazywany.
// Klatki JPEG (ok. 3 na sekundę, szerokość do 720) idą do strony rozmowy, stamtąd kanałem danych WebRTC prosto do rozmówcy.
class EkranUsluga : Service() {
    private var mp: android.media.projection.MediaProjection? = null
    private var vd: android.hardware.display.VirtualDisplay? = null
    private var reader: android.media.ImageReader? = null
    private var th: android.os.HandlerThread? = null
    override fun onBind(i: Intent?): IBinder? = null
    override fun onStartCommand(i: Intent?, flags: Int, id: Int): Int {
        val pl = Locale.getDefault().language == "pl"
        val nm = getSystemService(NotificationManager::class.java)
        nm?.createNotificationChannel(NotificationChannel("ekran", if (pl) "Pokazywanie ekranu" else "Screen sharing", NotificationManager.IMPORTANCE_LOW))
        val n = Notification.Builder(this, "ekran").setSmallIcon(android.R.drawable.ic_menu_view).setOngoing(true)
            .setContentTitle(if (pl) "Velivo pokazuje ekran rozmówcy" else "Velivo is sharing your screen")
            .setContentText(if (pl) "Zakończ w rozmowie (🖥) albo kończąc rozmowę" else "Stop in the call (🖥) or by ending the call").build()
        runCatching {
            // 🎤 z mikrofonem - rozmowę słychać dalej, gdy ktoś przejdzie do innej aplikacji (Android wycisza mikrofon w tle)
            val mic = if (Build.VERSION.SDK_INT >= 30 && checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) == android.content.pm.PackageManager.PERMISSION_GRANTED) android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE else 0
            startForeground(41921, n, android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION or mic)
            val data = if (Build.VERSION.SDK_INT >= 33) i?.getParcelableExtra("data", Intent::class.java) else @Suppress("DEPRECATION") i?.getParcelableExtra("data")
            val p = getSystemService(android.media.projection.MediaProjectionManager::class.java).getMediaProjection(i!!.getIntExtra("code", 0), data!!)!!
            mp = p
            val t = android.os.HandlerThread("velivo-ekran").also { it.start() }; th = t; val h = Handler(t.looper)
            p.registerCallback(object : android.media.projection.MediaProjection.Callback() { override fun onStop() { stopSelf() } }, h)
            val r = newReader(h)
            vd = p.createVirtualDisplay("velivo-ekran", r.width, r.height, resources.displayMetrics.densityDpi, android.hardware.display.DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, r.surface, null, h)
            hd = h
        }.onFailure { stopSelf() }
        return START_NOT_STICKY
    }
    private var hd: Handler? = null
    private var last = 0L
    @Volatile private var busy = false
    // obraz w rozmiarze ekranu teraz (pion albo poziom), szerokość/wysokość do 720
    private fun newReader(h: Handler): android.media.ImageReader {
        val sz = size(this); val sc = minOf(1f, 720f / minOf(sz.x, sz.y))
        val w = (sz.x * sc).toInt() and 1.inv(); val hh = (sz.y * sc).toInt() and 1.inv()
        val r = android.media.ImageReader.newInstance(w, hh, android.graphics.PixelFormat.RGBA_8888, 2); reader = r
        // klatka najwyżej co 330 ms; po przerwie bierzemy najnowszą (nieruchomy ekran też dojdzie)
        val grab = Runnable {
            busy = false
            runCatching {
                val img = r.acquireLatestImage() ?: return@runCatching
                img.use {
                    val cb = onFrame; if (r !== reader || cb == null) return@use
                    last = System.currentTimeMillis()
                    val pl0 = it.planes[0]; val rw = pl0.rowStride / pl0.pixelStride
                    val src = pl0.buffer; val need = pl0.rowStride * hh
                    val buf = if (src.remaining() >= need) src else java.nio.ByteBuffer.allocate(need).apply { put(src); rewind() }   // ostatni wiersz bywa krótszy
                    val full = android.graphics.Bitmap.createBitmap(rw, hh, android.graphics.Bitmap.Config.ARGB_8888); full.copyPixelsFromBuffer(buf)
                    val bmp = if (rw == w) full else android.graphics.Bitmap.createBitmap(full, 0, 0, w, hh)
                    val o = java.io.ByteArrayOutputStream(); bmp.compress(android.graphics.Bitmap.CompressFormat.JPEG, 55, o)
                    if (bmp !== full) bmp.recycle(); full.recycle()
                    cb(Base64.encodeToString(o.toByteArray(), Base64.NO_WRAP))
                }
            }
        }
        r.setOnImageAvailableListener({ _ ->
            if (!busy) { busy = true; h.postDelayed(grab, maxOf(0L, 330 - (System.currentTimeMillis() - last))) }
        }, h)
        return r
    }
    // 🔄 autoobracanie: telefon obrócony - obraz dalej w dobrych proporcjach
    override fun onConfigurationChanged(c: android.content.res.Configuration) {
        super.onConfigurationChanged(c)
        val h = hd ?: return
        h.post { runCatching {
            val v = vd ?: return@runCatching; val old = reader; val r = newReader(h)
            if (old != null && old.width == r.width && old.height == r.height) { reader = old; r.close(); return@runCatching }
            v.resize(r.width, r.height, resources.displayMetrics.densityDpi); v.surface = r.surface; old?.close()
        } }
    }
    override fun onDestroy() {
        runCatching { vd?.release() }; runCatching { mp?.stop() }; runCatching { reader?.close() }; th?.quitSafely()
        onStop?.invoke()
        super.onDestroy()
    }
    companion object {
        @Volatile var onFrame: ((String) -> Unit)? = null
        @Volatile var onStop: (() -> Unit)? = null
        private var hint: View? = null
        // ❓ pytanie o zgodę widoczne także nad inną aplikacją (osoba pokazuje np. Ustawienia); bez zgody „nad aplikacjami” - zwykłe okno Velivo
        fun ask(act: Activity, text: String, yes: String, no: String, cb: (Boolean) -> Unit) = Handler(Looper.getMainLooper()).post {
            val ctx = act.applicationContext
            if (!android.provider.Settings.canDrawOverlays(ctx)) {
                AlertDialog.Builder(act).setMessage(text).setPositiveButton(yes) { _, _ -> cb(true) }.setNegativeButton(no) { _, _ -> cb(false) }.setOnCancelListener { cb(false) }.show(); return@post
            }
            val wm = ctx.getSystemService(android.view.WindowManager::class.java) ?: return@post
            val m = ctx.resources.displayMetrics; fun px(v: Int) = (v * m.density).toInt()
            lateinit var box: LinearLayout
            fun btn(t: String, c: Int, ok: Boolean) = Button(ctx).apply { this.text = t; isAllCaps = false; setTextColor(Color.WHITE); textSize = 16f
                background = GradientDrawable().apply { setColor(c); cornerRadius = px(22).toFloat() }
                layoutParams = LinearLayout.LayoutParams(0, px(48), 1f).apply { leftMargin = px(6); rightMargin = px(6) }
                setOnClickListener { runCatching { wm.removeView(box) }; cb(ok) } }
            box = LinearLayout(ctx).apply { orientation = LinearLayout.VERTICAL; setPadding(px(18), px(16), px(18), px(14))
                background = GradientDrawable().apply { setColor(Color.rgb(31, 41, 55)); cornerRadius = px(18).toFloat() }
                addView(TextView(ctx).apply { this.text = text; textSize = 17f; setTextColor(Color.WHITE); setPadding(0, 0, 0, px(14)) })
                addView(LinearLayout(ctx).apply { addView(btn(no, Color.rgb(107, 114, 128), false)); addView(btn(yes, Color.rgb(34, 197, 94), true)) }) }
            val lp = android.view.WindowManager.LayoutParams((m.widthPixels * 0.9).toInt(), -2, android.view.WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
                android.view.WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE, android.graphics.PixelFormat.TRANSLUCENT).apply { gravity = Gravity.CENTER }
            if (runCatching { wm.addView(box, lp) }.isFailure) cb(false)
        }
        // cały ekran (z paskami systemu) - tak jak widzi go nagrywanie
        fun size(ctx: Context): android.graphics.Point = if (Build.VERSION.SDK_INT >= 30) ctx.getSystemService(android.view.WindowManager::class.java).maximumWindowMetrics.bounds.let { android.graphics.Point(it.width(), it.height()) }
            else ctx.resources.displayMetrics.let { android.graphics.Point(it.widthPixels, it.heightPixels) }
        // 👆 wskazówka rozmówcy: czerwone kółko nad wszystkimi aplikacjami na 3 s (gdy jest zgoda „nad innymi aplikacjami”)
        fun point(ctx: Context, fx: Double, fy: Double) = Handler(Looper.getMainLooper()).post {
            if (!android.provider.Settings.canDrawOverlays(ctx)) return@post
            val wm = ctx.getSystemService(android.view.WindowManager::class.java) ?: return@post
            hint?.let { runCatching { wm.removeView(it) } }
            val m = ctx.resources.displayMetrics; val d = (48 * m.density).toInt()
            val v = TextView(ctx).apply { text = "👆"; textSize = 22f; gravity = Gravity.CENTER
                background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(Color.argb(110, 229, 57, 53)); setStroke((3 * m.density).toInt(), Color.rgb(229, 57, 53)) } }
            val lp = android.view.WindowManager.LayoutParams(d, d, android.view.WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
                android.view.WindowManager.LayoutParams.FLAG_NOT_TOUCHABLE or android.view.WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or android.view.WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or android.view.WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS,
                android.graphics.PixelFormat.TRANSLUCENT).apply { gravity = Gravity.TOP or Gravity.START
                    val sz = size(ctx); x = (fx.coerceIn(0.0, 1.0) * sz.x).toInt() - d / 2; y = (fy.coerceIn(0.0, 1.0) * sz.y).toInt() - d / 2
                    if (Build.VERSION.SDK_INT >= 28) layoutInDisplayCutoutMode = android.view.WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES }
            if (runCatching { wm.addView(v, lp) }.isFailure) return@post
            hint = v
            v.postDelayed({ if (hint === v) { runCatching { wm.removeView(v) }; hint = null } }, 3000)
        }
    }
}

// 🖱 sterowanie telefonem w pomocy zdalnej: stuknięcia i przesunięcia rozmówcy (dispatchGesture); nie czyta ekranu.
// Włączana raz w Ułatwieniach dostępu; wykonuje ruchy tylko, gdy osoba zgodziła się w rozmowie (allowed), do końca rozmowy.
class SterowanieUsluga : android.accessibilityservice.AccessibilityService() {
    override fun onServiceConnected() { on = this }
    override fun onUnbind(i: Intent?): Boolean { on = null; return super.onUnbind(i) }
    override fun onDestroy() { on = null; super.onDestroy() }
    override fun onAccessibilityEvent(e: android.view.accessibility.AccessibilityEvent?) {}
    override fun onInterrupt() {}
    companion object {
        @Volatile var on: SterowanieUsluga? = null
        @Volatile var allowed = false
        private var downX = 0f; private var downY = 0f; private var downAt = 0L
        private val path = ArrayList<android.graphics.PointF>()
        // x, y - ułamek ekranu; d - palec w dół, m - ruch, u - w górę (wtedy stuknięcie, przytrzymanie albo przesunięcie); k - Esc = Wstecz, Home = ekran główny
        fun input(o: JSONObject) {
            val s = on ?: return; if (!allowed) return
            when (o.optString("t")) {
                "k" -> if (!o.optBoolean("up")) when (o.optInt("v")) { 27, 8 -> s.performGlobalAction(android.accessibilityservice.AccessibilityService.GLOBAL_ACTION_BACK); 36 -> s.performGlobalAction(android.accessibilityservice.AccessibilityService.GLOBAL_ACTION_HOME); 9 -> s.performGlobalAction(android.accessibilityservice.AccessibilityService.GLOBAL_ACTION_RECENTS) }
                "d", "m", "u" -> {
                    val sz = EkranUsluga.size(s); val x = (o.optDouble("x").coerceIn(0.0, 1.0) * (sz.x - 1)).toFloat(); val y = (o.optDouble("y").coerceIn(0.0, 1.0) * (sz.y - 1)).toFloat()
                    when (o.optString("t")) {
                        "d" -> { downX = x; downY = y; downAt = System.currentTimeMillis(); path.clear(); path.add(android.graphics.PointF(x, y)) }
                        "m" -> if (downAt > 0 && path.size < 200) path.add(android.graphics.PointF(x, y))
                        "u" -> {
                            if (downAt == 0L) return
                            val ms = (System.currentTimeMillis() - downAt).coerceIn(40L, 3000L); downAt = 0
                            val p = android.graphics.Path().apply { moveTo(downX, downY) }
                            val far = Math.hypot((x - downX).toDouble(), (y - downY).toDouble()) > 24 * s.resources.displayMetrics.density
                            if (far) { path.drop(1).forEach { p.lineTo(it.x, it.y) }; p.lineTo(x, y) }
                            val st = android.accessibilityservice.GestureDescription.StrokeDescription(p, 0, if (far) ms.coerceAtMost(1500L) else if (ms > 500) 800L else 60L)
                            s.dispatchGesture(android.accessibilityservice.GestureDescription.Builder().addStroke(st).build(), null, null)
                        }
                    }
                }
            }
        }
    }
}

// 📷 zdjęcie z aparatu: piksele „na boku” + znacznik obrotu (EXIF) - BitmapFactory go nie czyta, obracamy sami
// 🔊 nazwa do czytania na głos: NUCBOX → Nucbox (syntezator literował wielkie litery), bez emotek, „_” i „-” jako odstęp
internal fun spokenName(n: String): String = n.replace(Regex("[_\\-]+"), " ").split(' ').joinToString(" ") { w ->
    val l = w.filter { it.isLetterOrDigit() || it == '.' }; if (l.length > 1 && l.all { !it.isLetter() || it.isUpperCase() }) l.lowercase().replaceFirstChar { it.uppercase() } else l }.trim().ifEmpty { n }

internal fun upright(b: android.graphics.Bitmap, e: android.media.ExifInterface?): android.graphics.Bitmap {
    val deg = when (e?.getAttributeInt(android.media.ExifInterface.TAG_ORIENTATION, 1)) { 3 -> 180f; 6 -> 90f; 8 -> 270f; else -> 0f }
    if (deg == 0f) return b
    return android.graphics.Bitmap.createBitmap(b, 0, 0, b.width, b.height, android.graphics.Matrix().apply { postRotate(deg) }, true)
}

// usługa w tle: gdy aplikacja zamknięta, komunikator czeka na wiadomości (stałe ciche powiadomienie, jak w innych komunikatorach)
class KomunikatorUsluga : Service() {
    private var lock: android.net.wifi.WifiManager.MulticastLock? = null
    private var net: android.net.ConnectivityManager.NetworkCallback? = null
    override fun onBind(i: Intent?): IBinder? = null
    override fun onStartCommand(i: Intent?, flags: Int, id: Int): Int {
        val k = Komunikator.get(this) { (android.os.Build.MANUFACTURER + " " + android.os.Build.MODEL).trim() }
        runCatching {
            if (Build.VERSION.SDK_INT >= 34) startForeground(41919, k.listenNotification(), android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE)
            else startForeground(41919, k.listenNotification())
        }.onFailure { stopSelf(); return START_NOT_STICKY }
        // klawiatura w telefonie z przeglądarką Velivo (np. po restarcie usługi): komunikator jest w przeglądarce - tu nic nie nasłuchuje
        started = true
        if (otherOwner(this) || stopAsked) { stopAsked = false; stopForeground(STOP_FOREGROUND_REMOVE); stopSelf(); return START_NOT_STICKY }
        if (lock == null) lock = (applicationContext.getSystemService(WIFI_SERVICE) as android.net.wifi.WifiManager).createMulticastLock("velivo-czat").apply { setReferenceCounted(false); acquire() }
        k.listen()
        if (net == null) net = object : android.net.ConnectivityManager.NetworkCallback() {
            // powrót do domowego Wi-Fi (np. po wyjściu z domu): ogłoszenie - nadawcy dosyłają, co czekało
            override fun onAvailable(n: android.net.Network) { k.listen(); k.announce() }
        }.also { cb -> runCatching { getSystemService(android.net.ConnectivityManager::class.java)?.registerNetworkCallback(
            android.net.NetworkRequest.Builder().addTransportType(android.net.NetworkCapabilities.TRANSPORT_WIFI).build(), cb) } }
        return START_STICKY
    }
    override fun onDestroy() {
        net?.let { cb -> runCatching { getSystemService(android.net.ConnectivityManager::class.java)?.unregisterNetworkCallback(cb) } }
        started = false; runCatching { lock?.release() }; super.onDestroy()
    }

    companion object {
        const val BROWSER = "pl.velivo.browser"
        // aplikacja schodzi z ekranu: nasłuch przejmuje usługa (tylko z kontaktami i włączonym odbiorem w tle)
        fun otherOwner(ctx: Context) = Komunikator.owner(ctx) != ctx.packageName
        fun start(ctx: Context, k: Komunikator) {
            if (k.contacts.isEmpty() || !k.background || otherOwner(ctx)) return
            stopAsked = false
            runCatching { ctx.startForegroundService(Intent(ctx, KomunikatorUsluga::class.java)); asked = true }
        }
        // usługa uruchomiona, a jeszcze nie pokazała powiadomienia - zatrzymanie teraz kończy się błędem Androida; zatrzyma się sama zaraz po starcie
        @Volatile private var asked = false
        @Volatile private var started = false
        @Volatile private var stopAsked = false
        // aplikacja na ekranie: gniazda wracają do aplikacji
        fun stop(ctx: Context, k: Komunikator) {
            k.close()
            if (asked && !started) { stopAsked = true; return }
            asked = false; runCatching { ctx.stopService(Intent(ctx, KomunikatorUsluga::class.java)) }
        }
    }
}

// przyciski w powiadomieniu: „Odpowiedz” (pisane w powiadomieniu) i „Przeczytane” - Velivo się nie otwiera
// 📋 wspólny schowek: klawiatura Velivo (tylko ona czyta schowek w tle) podaje skopiowany tekst komunikatorowi (tylko aplikacje Velivo - uprawnienie „signature”)
class KomunikatorSchowek : android.content.BroadcastReceiver() {
    override fun onReceive(ctx: Context, i: android.content.Intent) { val t = i.getStringExtra("t") ?: return; Komunikator.get(ctx) { (Build.MANUFACTURER + " " + Build.MODEL).trim() }.shareClip(t) }
}

class KomunikatorAkcja : android.content.BroadcastReceiver() {
    override fun onReceive(ctx: Context, i: Intent) {
        val k = Komunikator.get(ctx) { (Build.MANUFACTURER + " " + Build.MODEL).trim() }
        if (i.action == REJECT) { k.contact(i.getStringExtra("id") ?: return)?.let { c -> k.sendCall(c, JSONObject().put("k", "reject")) }; ctx.getSystemService(NotificationManager::class.java)?.cancel("rozmowa".hashCode()); return }
        if (i.action == NEW_OFF) { k.newDeviceNotifications = false; ctx.getSystemService(NotificationManager::class.java)?.cancel("nowe-urz".hashCode()); return }
        val c = k.contact(i.getStringExtra("id") ?: return) ?: return
        when (i.action) {
            READ -> { k.markRead(c.id); k.clearNotification(c.id) }
            REPLY -> {
                val text = android.app.RemoteInput.getResultsFromIntent(i)?.getCharSequence(TEXT)?.toString()?.trim().orEmpty()
                if (text.isEmpty()) return
                val done = goAsync()
                // aplikacja zamknięta i usługa nie działa - na chwilę własne gniazda, żeby wiadomość wyszła
                if (k.idle) k.listen()
                k.send(c, text); k.markRead(c.id)
                k.notifyMessage(c, quiet = true)   // odpowiedź widać w powiadomieniu, bez ponownego dźwięku
                android.os.Handler(android.os.Looper.getMainLooper()).postDelayed({ done.finish() }, 8000)
            }
        }
    }
    companion object {
        const val REPLY = "pl.velivo.komunikator.ODPOWIEDZ"
        const val READ = "pl.velivo.komunikator.PRZECZYTANE"
        const val NEW_OFF = "pl.velivo.komunikator.NOWE_WYL"
        const val REJECT = "pl.velivo.komunikator.ODRZUC"
        const val TEXT = "tekst"
    }
}

// znak stanu mojej wiadomości (z ikony Velivo): 1 czeka na serwerze (przygaszone V), 2 w drodze (V z liniami ruchu), 3 dostarczona (dwa V), 4 przeczytana (dwa V w kolorach logo)
class VStan(private val st: Int, private val fg: Int, private val h: Int) : android.graphics.drawable.Drawable() {
    companion object { fun of(read: Boolean, ok: Boolean, text: String) = if (read) 4 else if (text.contains("📬")) 1 else if (ok) 3 else 2 }
    private val w = h * 40 / 32
    init { setBounds(0, 0, w, h) }
    override fun getIntrinsicWidth() = w
    override fun getIntrinsicHeight() = h
    override fun draw(c: android.graphics.Canvas) {
        val b = bounds; val k = b.height() / 32f
        val pn = android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG).apply { style = android.graphics.Paint.Style.STROKE; strokeCap = android.graphics.Paint.Cap.ROUND; strokeJoin = android.graphics.Paint.Join.ROUND; color = fg; if (st == 1) alpha = 140 }
        if (st == 4) pn.shader = android.graphics.LinearGradient(b.left.toFloat(), b.top.toFloat(), b.right.toFloat(), b.bottom.toFloat(), Color.rgb(0xA8, 0x55, 0xF7), Color.rgb(0x06, 0xB6, 0xD4), android.graphics.Shader.TileMode.CLAMP)
        c.save(); c.translate(b.left.toFloat(), b.top.toFloat()); c.scale(k, k)
        if (st == 2) { pn.strokeWidth = 2.2f; val a0 = pn.alpha; pn.alpha = 190; c.drawLine(2f, 12f, 8f, 12f, pn); c.drawLine(4f, 17f, 10f, 17f, pn); c.drawLine(6f, 22f, 11f, 22f, pn); pn.alpha = a0 }
        pn.strokeWidth = 4.6f
        fun v(x: Float) { val p = android.graphics.Path(); p.moveTo(11f + x, 8f); p.lineTo(17f + x, 23f); p.lineTo(23f + x, 8f); c.drawPath(p, pn) }
        if (st >= 3) { v(-6f); v(12f) } else v(4f)   // dwa V rozsunięte - zachodzące wyglądały jak „W”
        c.restore()
    }
    override fun setAlpha(alpha: Int) {}
    override fun setColorFilter(cf: android.graphics.ColorFilter?) {}
    @Deprecated("Deprecated in Java") override fun getOpacity() = android.graphics.PixelFormat.TRANSLUCENT
}
