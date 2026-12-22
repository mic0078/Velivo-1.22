package pl.velivo.browser

import pl.velivo.komunikator.*
import android.os.Build
import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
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
import java.security.MessageDigest
import java.security.SecureRandom
import java.security.spec.ECGenParameterSpec
import java.security.spec.X509EncodedKeySpec
import java.util.UUID
import java.util.zip.GZIPInputStream
import javax.crypto.Cipher
import javax.crypto.KeyAgreement
import javax.crypto.Mac
import javax.crypto.SecretKeyFactory
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.PBEKeySpec
import javax.crypto.spec.SecretKeySpec

// Synchronizacja z Velivo na Windows w sieci domowej - ten sam protokół co LanSync.cs / LanPairing.cs:
// UDP 41919, pakiety JSON, AES-GCM kluczem z parowania, duży stan przez TCP na ten sam port.
// Telefon na razie tylko ODBIERA zakładki i hasła (nie wysyła stanu - Windows przyjmuje cały profil z ustawieniami).
class LanSync(
    private val lanKey: () -> String?,
    private val saveKey: (String) -> Unit,
    private val profile: () -> String,
    private val deviceName: () -> String,
    private val saveProfile: (String) -> Unit,
    private val ui: (Runnable) -> Unit,
    private val confirmPair: (device: String, code: String, accept: () -> Unit) -> Unit,
    private val onPaired: (device: String) -> Unit,
    private val onState: (device: String, bookmarks: String?, passwords: String?) -> Unit,
    private val onQuickAccess: (device: String, zip: ByteArray) -> Unit = { _, _ -> },
    // plik z komputera: pytanie (odpowiedź przez accept(true/false)), potem zapis
    private val askFile: (device: String, name: String, size: Long, accept: (Boolean) -> Unit) -> Unit = { _, _, _, a -> a(false) },
    private val saveFile: (name: String, data: ByteArray, device: String) -> Unit = { _, _, _ -> },
    // karta wysłana z komputera (📺 Wyślij do… w Velivo na Windows)
    private val onTab: (device: String, url: String, title: String, time: Double) -> Unit = { _, _, _, _ -> },
    // ustawienia Filmów i TV z komputera (Jellyfin, listy kanałów) - telefon zawsze pyta
    private val onMedia: (device: String, jellyfin: JSONObject?, tv: JSONArray?) -> Unit = { _, _, _ -> },
    // Filmy i TV udostępnione bez parowania - z kodem do porównania z komputerem
    private val onMediaShared: (device: String, code: String, jellyfin: JSONObject?, tv: JSONArray?) -> Unit = { _, _, _, _ -> },
    // duży plik (file2, po kawałkach): zapis z pliku tymczasowego; tmpDir - gdzie go składać
    private val tmpDir: java.io.File? = null,
    private val saveFileFrom: (name: String, tmp: java.io.File, device: String) -> Unit = { _, t, _ -> t.delete() },
    // komunikator i pliki telefon <-> telefon (Komunikator.kt) - na gniazdach tej synchronizacji
    private val p2p: Komunikator? = null,
    // 🔄 nauka klawiatury Velivo: null - wydaj (JSON), tekst - przyjmij
    private val keyboard: (String?) -> String? = { null },
    // 🔑 nazwy kluczy sprzętowych: (null, null) - moje do wysłania; (urządzenie, lista) - zapis kluczy komputera
    private val hwKeys: (String?, JSONArray?) -> JSONArray? = { _, _ -> null },
) {
    // Nowe id przy każdym uruchomieniu: Windows traktuje telefon jak nowe urządzenie i od razu wysyła mu cały stan.
    private val id = UUID.randomUUID().toString().replace("-", "")
    @Volatile private var encKey: ByteArray? = null
    @Volatile private var authKey: ByteArray? = null
    @Volatile private var running = false
    @Volatile var pairingUntil = 0L
    // Diagnostyka dla okna parowania: ile pakietów Velivo przyszło z sieci i od kogo.
    @Volatile var rxCount = 0
    @Volatile var lastFrom = ""
    @Volatile var lastType = ""
    @Volatile var socketError: String? = null
    @Volatile var pairStep = ""
    @Volatile var qaStep = ""     // Szybki Dostęp: ostatni krok odbioru (do okna synchronizacji)
    @Volatile var tcpError: String? = null   // ostatni krok parowania (do okna oczekiwania)
    private var udp: DatagramSocket? = null
    private var tcp: ServerSocket? = null
    private val pending = HashMap<String, Pair<KeyPair, ByteArray>>()   // pairId -> (moje klucze ECDH, klucz transportu)
    // Windows wysyła prośbę na kilka adresów rozgłoszeniowych - ta sama prośba dochodzi kilka razy.
    // Każda kopia dawałaby nowe okno z innym kodem i innym kluczem (potem "bad decrypt") - pytamy tylko raz.
    private val seenOffers = HashSet<String>()
    private val random = SecureRandom()

    val paired get() = lanKey() != null

    fun start() {
        if (running) return
        running = true
        Thread {
            runCatching { deriveKeys() }
            runCatching {
                socketError = null
                udp = DatagramSocket(null).apply { reuseAddress = true; broadcast = true; bind(InetSocketAddress(PORT)) }
                Thread { tcpLoop() }.start()
                Thread { helloLoop() }.start()
                val buf = ByteArray(65536)
                while (running) {
                    val p = DatagramPacket(buf, buf.size)
                    udp?.receive(p) ?: break
                    val data = p.data.copyOf(p.length)
                    val from = p.address
                    runCatching { handle(data, from) }.onFailure { if (pairStep.isNotEmpty()) pairStep = "błąd: " + (it.message ?: it.javaClass.simpleName) }
                }
            }.onFailure { if (running) socketError = it.message ?: it.javaClass.simpleName }
        }.start()
    }

    fun stop() {
        running = false
        runCatching { udp?.close() }
        runCatching { tcp?.close() }
        udp = null
        tcp = null
    }

    fun syncNow() = Thread { runCatching { hello() } }.start()

    private var derivedFor: String? = null
    // 🏠 dowód dla Velivo Serwer filmów: to urządzenie jest sparowane w sieci domowej (ten sam klucz co Pilot) - logowanie bez hasła
    fun dowodSerwera(odcisk: String): String? { deriveKeys(); val a = authKey ?: return null; return hmac(a, ("velivo-serwer|" + odcisk).toByteArray(Charsets.UTF_8)).joinToString("") { "%02X".format(it) } }

    // PBKDF2 250 000 razy (jak na Windows) - liczone tylko, gdy klucz się zmienił, nie przy każdym powrocie do aplikacji.
    private fun deriveKeys() {
        val key = lanKey()?.trim() ?: run { encKey = null; authKey = null; derivedFor = null; return }
        if (key == derivedFor && encKey != null) return
        val spec = PBEKeySpec(key.toCharArray(), "Velivo LAN sync v1".toByteArray(), 250000, 512)
        val m = SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(spec).encoded
        encKey = m.copyOfRange(0, 32)
        authKey = m.copyOfRange(32, 64)
        derivedFor = key
    }

    private fun helloLoop() {
        while (running) {
            runCatching { hello() }
            Thread.sleep(12000)
        }
    }

    private fun hello() {
        val a = authKey ?: return
        val p = packet("hello")
        p.put("key", b64(hmac(a, ad(p))))
        send(p)
    }

    // "kind": "phone" - Windows rozpoznaje telefon (📱) i nie przyjmuje od niego pakietów, które wysyłają tylko komputery
    private fun packet(t: String) = JSONObject()
        .put("t", t).put("id", id).put("device", deviceName()).put("profile", profile())
        .put("ts", System.currentTimeMillis()).put("kind", "phone")

    // Dane powiązane z pakietem (jak LanAssociatedData): t, id, device, profile, ts, hash - po jednym w linii.
    private fun ad(p: JSONObject) = listOf(
        p.optString("t"), p.optString("id"), p.optString("device"), p.optString("profile"),
        p.optLong("ts").toString(), if (p.isNull("hash")) "" else p.optString("hash")
    ).joinToString("\n").toByteArray(Charsets.UTF_8)

    private fun send(p: JSONObject) {
        val data = p.toString().toByteArray(Charsets.UTF_8)
        val s = udp ?: return
        for (target in broadcastTargets())
            runCatching { s.send(DatagramPacket(data, data.size, target, PORT)) }
    }

    // pakiet komunikatora (gotowe bajty) przez gniazdo synchronizacji
    fun sendRaw(data: ByteArray, target: InetAddress) { udp?.send(DatagramPacket(data, data.size, target, PORT)) }

    private fun sendTo(p: JSONObject, target: InetAddress) {
        val data = p.toString().toByteArray(Charsets.UTF_8)
        udp?.send(DatagramPacket(data, data.size, target, PORT))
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

    private fun handle(data: ByteArray, sender: InetAddress? = null, zMostu: Boolean = false) {
        val p = JSONObject(String(data, Charsets.UTF_8))
        if (p2p?.handleUdp(p, sender) == true) return   // komunikator: własny identyfikator i własna kontrola
        val from = p.optString("id")
        if (from == id || from.length != 32) return
        val now = System.currentTimeMillis()
        rxCount++
        lastFrom = p.optString("device").filter { !it.isISOControl() }.take(64)
        lastType = p.optString("t")
        if (Math.abs(p.optLong("ts") - now) > 300000) return
        if (!zMostu && p.optString("kind") != "phone" && p.optString("t") == "hello") domAt = now   // komputer z Velivo obok, w tej samej sieci
        when (p.optString("t")) {
            "pair-offer" -> pairOffer(p)
            "pair-key" -> pairKey(p, sender)
            "state" -> state(p, sender)
            "tab" -> tab(p)
            "rekey" -> rekey(p)
            "kb" -> kb(p)
            "media-conf" -> mediaConf(p)
            "media-give" -> mediaGive(p)
            "pilot-st" -> pilotSt(p, sender, zMostu)
            "dom" -> openBlob(p)?.let { o -> if (o.optString("to") == id) o.optJSONArray("dom")?.let { a -> onDom?.invoke((0 until a.length()).map { a.optString(it) }, o.optInt("port").takeIf { x -> x > 0 }?.let { x -> sender?.hostAddress?.let { h -> "$h:$x" } }) } }
            "pilot-list" -> openBlob(p)?.let { o -> if (o.optString("to") == id) onPilotList?.invoke(p.optString("id"), o) }
        }
    }

    // --- Zaproszenie: parowanie zawsze zaczyna telefon - co 4 s przez 3 minuty "pair-invite" (bez danych, sama nazwa);
    // komputer pyta „Telefon … prosi o połączenie”, po zgodzie wysyła ofertę, a dalej - ten sam 6-cyfrowy kod na obu ekranach.
    fun startPairing() {
        pairingUntil = System.currentTimeMillis() + 3 * 60 * 1000
        Thread {
            while (running && System.currentTimeMillis() < pairingUntil) {
                runCatching { send(packet("pair-invite").put("hash", "")) }
                Thread.sleep(4000)
            }
        }.start()
    }

    // --- Parowanie: telefon zaprasza, Windows wysyła ofertę (Ustawienia → Synchronizacja LAN → Sparuj), telefon odpowiada --------
    private fun pairOffer(p: JSONObject) {
        if (System.currentTimeMillis() > pairingUntil) return
        val pairId = p.optString("pairId")
        val pub = p.optString("pub")
        if (pairId.length != 32 || pub.isEmpty() || pub.length > 2048) return
        if (!synchronized(seenOffers) { seenOffers.add(pairId) }) return
        val kpg = KeyPairGenerator.getInstance("EC").apply { initialize(ECGenParameterSpec("secp256r1")) }
        val mine = kpg.generateKeyPair()
        val remote = KeyFactory.getInstance("EC").generatePublic(X509EncodedKeySpec(unb64(pub)))
        val ka = KeyAgreement.getInstance("ECDH").apply { init(mine.private); doPhase(remote, true) }
        // .NET DeriveKeyMaterial = SHA-256 ze wspólnego sekretu
        val agreement = MessageDigest.getInstance("SHA-256").digest(ka.generateSecret())
        val transport = hmac(agreement, "Velivo LAN pairing v1\n$pairId".toByteArray())
        val digest = hmac(transport, "Velivo LAN pairing code v1\n$pairId".toByteArray())
        val n = ((digest[0].toLong() and 0xff) or ((digest[1].toLong() and 0xff) shl 8) or
            ((digest[2].toLong() and 0xff) shl 16) or ((digest[3].toLong() and 0xff) shl 24)) % 1000000
        val code = n.toString().padStart(6, '0')
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64).ifBlank { "?" }
        val winProfile = p.optString("profile")
        ui(Runnable {
            confirmPair(dev, code) {
                Thread {
                    pairStep = "kod potwierdzony, czekam na klucz z komputera"
                    synchronized(pending) { if (pending.containsKey(pairId)) return@Thread; pending[pairId] = mine to transport }
                    saveProfile(winProfile)
                    send(packet("pair-response").put("pairId", pairId).put("pub", b64(mine.public.encoded)))
                }.start()
            }
        })
    }

    private fun pairKey(p: JSONObject, sender: InetAddress?) {
        val pairId = p.optString("pairId")
        val (_, transport) = synchronized(pending) { pending.remove(pairId) } ?: return
        pairStep = "odebrano klucz"
        val nonce = unb64(p.optString("nonce"))
        val cipher = unb64(p.optString("data"))
        val tag = unb64(p.optString("tag"))
        if (nonce.size != 12 || tag.size != 16 || cipher.size != 32) return
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(transport, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(pairId.toByteArray())
        val key = c.doFinal(cipher + tag)
        saveKey(b64(key))
        val proof = b64(hmac(transport, "ack\n$pairId\n$id\n${p.optString("id")}".toByteArray()))
        val ack = packet("pair-ack").put("pairId", pairId).put("proof", proof)
        // Potwierdzenie prosto do komputera, który przysłał klucz (pewniejsze niż rozgłoszenie w Wi-Fi);
        // rozgłoszenie tylko, gdy adres nieznany. Jeden pakiet - Windows przy każdym potwierdzeniu pyta o ustawienia.
        if (sender != null) sendTo(ack, sender) else send(ack)
        pairStep = "wysłano potwierdzenie do komputera"
        pairingUntil = 0
        deriveKeys()
        hello()
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64)
        ui(Runnable { onPaired(dev) })
    }

    // --- Stan z Windows: zakładki i hasła ------------------------------------
    // Komputer, z którym ostatnio się zsynchronizowano - do niego idą nowe zakładki i hasła z telefonu.
    @Volatile private var pcId: String? = null
    @Volatile private var pcAddress: InetAddress? = null
    // 🔑 komputer ma inny klucz synchronizacji (zmiana klucza bez telefonu) - nic z nim nie przechodzi; widoczne w oknie synchronizacji i raz na 6 h w okienku
    @Volatile var innyKluczOd: String? = null
    @Volatile var onInnyKlucz: ((device: String) -> Unit)? = null
    @Volatile private var innyKluczAt = 0L
    private fun innyKlucz(p: JSONObject) {
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64)
        innyKluczOd = dev
        if (System.currentTimeMillis() - innyKluczAt < 6 * 3600_000L) return
        innyKluczAt = System.currentTimeMillis()
        ui(Runnable { onInnyKlucz?.invoke(dev) })
    }

    private fun state(p: JSONObject, sender: InetAddress?) {
        val k = encKey ?: return
        val winProfile = p.optString("profile")
        if (winProfile != profile()) saveProfile(winProfile)
        val nonce = unb64(p.optString("nonce"))
        val tag = unb64(p.optString("tag"))
        val cipher = unb64(p.optString("data"))
        if (nonce.size != 12 || tag.size != 16 || cipher.isEmpty() || cipher.size > TCP_LIMIT) return
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(ad(p))
        val plain = runCatching { c.doFinal(cipher + tag) }.getOrNull() ?: run { innyKlucz(p); return }   // zły klucz - komputer zmienił klucz grupy, telefon go nie dostał
        innyKluczOd = null
        val json = JSONObject(String(gunzip(plain), Charsets.UTF_8))
        pcId = p.optString("id")
        if (sender != null) pcAddress = sender
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64)
        ui(Runnable { onState(dev, json.optString("bookmarks", null), json.optString("passwords", null)) })
        sendKb(false)   // 🔄 po synchronizacji: nauka klawiatury z telefonu do komputera (komputer odsyła swoją)
    }

    // 🔄 klawiatura Velivo telefon <-> komputer: Mój słownik, cofnięte poprawki, pary słów, Twoje poprawki - łączone po obu stronach
    @Volatile private var kbSent = 0L
    private fun sendKb(reply: Boolean) {
        val to = pcId ?: return
        if (!reply && System.currentTimeMillis() - kbSent < 600000) return   // co najwyżej co 10 min
        kbSent = System.currentTimeMillis()
        Thread {
            runCatching {
                val o = JSONObject(keyboard(null) ?: return@runCatching).put("to", to).put("reply", reply)
                hwKeys(null, null)?.let { o.put("keys", it) }   // 🔑 nazwy moich kluczy - komputer wie, gdzie klucz jest dodany
                val pkt = sealBlob("kb", o) ?: return@runCatching
                pcAddress?.let { sendTo(pkt, it) } ?: send(pkt)
            }
        }.start()
    }
    private fun kb(p: JSONObject) {
        val j = openBlob(p) ?: return
        if (j.optString("to") != id) return
        j.optJSONArray("keys")?.let { k -> runCatching { hwKeys(p.optString("device").filter { !it.isISOControl() }.take(64), k) } }
        Thread { runCatching { keyboard(j.toString()) } }.start()
    }

    // Paczka zaszyfrowana kluczem z parowania (DecryptLanBlob w Velivo na Windows).
    private fun openBlob(p: JSONObject): JSONObject? {
        val k = encKey ?: return null
        val nonce = unb64(p.optString("nonce"))
        val tag = unb64(p.optString("tag"))
        val cipher = unb64(p.optString("data"))
        if (nonce.size != 12 || tag.size != 16 || cipher.isEmpty() || cipher.size > 60000) return null
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(ad(p))
        val plain = runCatching { c.doFinal(cipher + tag) }.getOrNull() ?: return null
        return runCatching { JSONObject(String(gunzip(plain), Charsets.UTF_8)) }.getOrNull()
    }

    private fun sealBlob(type: String, payload: JSONObject): JSONObject? {
        val k = encKey ?: return null
        val pkt = packet(type).put("hash", "")
        val zipped = ByteArrayOutputStream().also { o -> java.util.zip.GZIPOutputStream(o).use { it.write(payload.toString().toByteArray(Charsets.UTF_8)) } }.toByteArray()
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        val nonce = ByteArray(12).also { random.nextBytes(it) }
        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(ad(pkt))
        val out = c.doFinal(zipped)
        return pkt.put("nonce", b64(nonce)).put("data", b64(out.copyOfRange(0, out.size - 16))).put("tag", b64(out.copyOfRange(out.size - 16, out.size)))
    }

    // 🔑 nowy klucz grupy od komputera (Windows: LanSendRekey / LanRekeyStraggler) - zaszyfrowany obecnym kluczem telefonu,
    // więc telefon zostaje w grupie, gdy komputery zmieniły klucz (nowy komputer, telefon wyłączony w czasie zmiany)
    private fun rekey(p: JSONObject) {
        val k = openBlob(p)?.optString("k") ?: return
        if (k.trim().toByteArray(Charsets.UTF_8).size < 24 || k == lanKey()) return
        saveKey(k)
        deriveKeys()
        hello()
    }

    private fun tab(p: JSONObject) {
        val j = openBlob(p) ?: return
        val url = j.optString("url")
        if (j.optString("to") != id || url.length > 4000 || !(url.startsWith("http://") || url.startsWith("https://"))) return
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64)
        ui(Runnable { onTab(dev, url, j.optString("title").take(300), j.optDouble("time", 0.0)) })
    }

    private fun mediaConf(p: JSONObject) {
        val j = openBlob(p) ?: return
        if (j.optString("to") != id) return
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64)
        ui(Runnable { onMedia(dev, j.optJSONObject("jellyfin"), j.optJSONArray("tv")) })
    }

    // --- Filmy i TV bez parowania (np. telefon mamy): prośba z jednorazowym kluczem ECDH, komputer pyta właściciela
    // i pokazuje kod; odpowiedź (listy TV, adres Jellyfin - bez haseł i zakładek) przychodzi w kawałkach, szyfrowana tym kluczem.
    private var mediaAsk: Triple<String, java.security.KeyPair, Long>? = null   // pairId, moje klucze, do kiedy
    private val mediaParts = HashMap<Int, String>()

    fun askMedia() {
        val kp = KeyPairGenerator.getInstance("EC").apply { initialize(ECGenParameterSpec("secp256r1")) }.generateKeyPair()
        val pairId = UUID.randomUUID().toString().replace("-", "")
        mediaAsk = Triple(pairId, kp, System.currentTimeMillis() + 3 * 60 * 1000)
        synchronized(mediaParts) { mediaParts.clear() }
        Thread {
            while (running && mediaAsk?.first == pairId && System.currentTimeMillis() < (mediaAsk?.third ?: 0)) {
                runCatching { send(packet("media-ask").put("hash", "").put("pairId", pairId).put("pub", b64(kp.public.encoded))) }
                Thread.sleep(4000)
            }
        }.start()
    }

    private fun mediaGive(p: JSONObject) {
        val ask = mediaAsk ?: return
        if (p.optString("pairId") != ask.first || p.optString("hash") != id || System.currentTimeMillis() > ask.third) return
        val parts = p.optInt("parts"); val part = p.optInt("part")
        if (parts !in 1..200 || part !in 0 until parts) return
        val all = synchronized(mediaParts) { mediaParts[part] = p.optString("data"); if (mediaParts.size == parts) (0 until parts).joinToString("") { mediaParts[it] ?: "" } else null } ?: return
        mediaAsk = null
        val remote = KeyFactory.getInstance("EC").generatePublic(X509EncodedKeySpec(unb64(p.optString("pub"))))
        val ka = KeyAgreement.getInstance("ECDH").apply { init(ask.second.private); doPhase(remote, true) }
        val agreement = MessageDigest.getInstance("SHA-256").digest(ka.generateSecret())   // jak .NET DeriveKeyMaterial
        val key = hmac(agreement, "Velivo LAN pairing v1\n${ask.first}".toByteArray())
        val digest = hmac(key, "Velivo LAN pairing code v1\n${ask.first}".toByteArray())
        val n = ((digest[0].toLong() and 0xff) or ((digest[1].toLong() and 0xff) shl 8) or ((digest[2].toLong() and 0xff) shl 16) or ((digest[3].toLong() and 0xff) shl 24)) % 1000000
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, unb64(p.optString("nonce"))))
        c.updateAAD(ask.first.toByteArray(Charsets.UTF_8))
        val plain = runCatching { c.doFinal(unb64(all) + unb64(p.optString("tag"))) }.getOrNull() ?: return
        val j = runCatching { JSONObject(String(gunzip(plain), Charsets.UTF_8)) }.getOrNull() ?: return
        val dev = p.optString("device").filter { !it.isISOControl() }.take(64)
        ui(Runnable { onMediaShared(dev, n.toString().padStart(6, '0'), j.optJSONObject("jellyfin"), j.optJSONArray("tv")) })
    }

    // Telefon → komputer: karta (ten sam format co "📺 Wyślij do…" na Windows).
    fun sendTab(url: String, title: String, time: Double): Boolean {
        val to = pcId ?: return false
        if (encKey == null) return false
        val target = pcAddress
        Thread {
            runCatching {
                val pkt = sealBlob("tab", JSONObject().put("url", url).put("title", title).put("time", time).put("to", to)) ?: return@runCatching
                if (target != null) sendTo(pkt, target) else send(pkt)
            }
        }.start()
        return true
    }

    // Telefon → komputer: zaszyfrowana paczka "phone-add" (jak "tab" w Velivo na Windows - LanPhone.cs).
    // Komputer pyta użytkownika i dodaje dopiero po potwierdzeniu. Zwraca false, gdy nie ma do kogo wysłać.
    fun sendPhoneAdd(bookmarks: List<Pair<String, String>>, passwords: List<Triple<String, String, String>>): Boolean {
        if (encKey == null) return false
        val to = pcId ?: return false
        val target = pcAddress
        Thread {
            runCatching {
                val items = bookmarks.map { (url, title) -> "b" to JSONObject().put("url", url).put("title", title) } +
                    passwords.map { (h, u, pw) -> "p" to JSONObject().put("host", h).put("user", u).put("pass", pw) }
                for (chunk in items.chunked(100)) {
                    val payload = JSONObject().put("to", to)
                        .put("bookmarks", JSONArray(chunk.filter { it.first == "b" }.map { it.second }))
                        .put("passwords", JSONArray(chunk.filter { it.first == "p" }.map { it.second }))
                    val pkt = sealBlob("phone-add", payload) ?: return@runCatching
                    if (target != null) sendTo(pkt, target) else send(pkt)
                    Thread.sleep(150)
                }
            }
        }.start()
        return true
    }

    private fun gunzip(d: ByteArray): ByteArray {
        if (d.size < 2 || d[0] != 0x1f.toByte() || d[1] != 0x8b.toByte()) return d
        val out = ByteArrayOutputStream()
        GZIPInputStream(ByteArrayInputStream(d)).use { z ->
            val buf = ByteArray(8192)
            while (true) {
                val n = z.read(buf)
                if (n <= 0) break
                out.write(buf, 0, n)
                if (out.size() > TCP_LIMIT) throw IllegalStateException("za duży stan")
            }
        }
        return out.toByteArray()
    }

    // Duży stan (np. z trybem bankowym) Windows wysyła TCP: 4 bajty długości nagłówka, nagłówek JSON, pakiet.
    private fun tcpLoop() {
        tcpError = null
        runCatching {
            tcp = ServerSocket().apply { reuseAddress = true; bind(InetSocketAddress(PORT)) }
            while (running) {
                val s = tcp?.accept() ?: break
                Thread {
                    runCatching {
                        qaStep = qaStep.ifEmpty { "połączenie TCP z " + s.inetAddress.hostAddress }
                        s.use {
                            it.soTimeout = 15000
                            val inp = DataInputStream(it.getInputStream())
                            val lb = ByteArray(4).also { b -> inp.readFully(b) }
                            val hl = (lb[0].toInt() and 0xff) or ((lb[1].toInt() and 0xff) shl 8) or
                                ((lb[2].toInt() and 0xff) shl 16) or ((lb[3].toInt() and 0xff) shl 24)
                            if (hl <= 0 || hl > 4096) return@use
                            val header = JSONObject(String(ByteArray(hl).also { b -> inp.readFully(b) }, Charsets.UTF_8))
                            if (header.optString("Type") == "quick-access") { quickAccess(header, inp, it.getOutputStream()); return@use }
                            if (header.optString("Type") == "file") { receiveFile(header, inp, it); return@use }
                            if (header.optString("Type") == "file2") { receiveFile2(header, inp, it); return@use }
                            if (p2p?.handleTcp(header, inp, it) == true) return@use
                            val len = header.optInt("Length")
                            if (header.optString("Type") != "lan-state" || len <= 0 || len > TCP_LIMIT) return@use
                            val data = ByteArray(len).also { b -> inp.readFully(b) }
                            handle(data, it.inetAddress)
                        }
                    }.onFailure { qaStep = "błąd: " + (it.message ?: it.javaClass.simpleName) }
                }.start()
            }
        }.onFailure { if (running) tcpError = it.message ?: it.javaClass.simpleName }
    }

    // Szybki Dostęp z Windows (QuickAccessLanSync.cs): ZIP folderu "Szybki Dostęp", AES-GCM, nagłówek podpisany HMAC.
    // Po odebraniu odsyłamy potwierdzenie - inaczej komputer co minutę zapisuje w logu błąd wysyłki.
    private fun quickAccess(h: JSONObject, inp: DataInputStream, out: java.io.OutputStream) {
        qaStep = "połączenie od " + h.optString("Device").take(40)
        val k = encKey ?: run { qaStep = "brak klucza"; return }
        val a = authKey ?: return
        val len = h.optInt("Length")
        if (len <= 0 || len > QA_LIMIT || h.optString("Id").length != 32 || h.optString("Id") == id) { qaStep = "zły rozmiar: $len"; return }
        if (Math.abs(h.optLong("Timestamp") - System.currentTimeMillis()) > 300000) { qaStep = "różnica zegarów"; return }
        val ad = listOf(h.optString("Type"), h.optString("Id"), h.optString("Device"), h.optString("Profile"),
            h.optLong("Timestamp").toString(), h.optString("Hash"), len.toString()).joinToString("\n").toByteArray(Charsets.UTF_8)
        if (!MessageDigest.isEqual(unb64(h.optString("Mac")), hmac(a, ad))) { qaStep = "zły podpis"; return }   // nie od sparowanego komputera
        val nonce = unb64(h.optString("Nonce"))
        val tag = unb64(h.optString("Tag"))
        if (nonce.size != 12 || tag.size != 16) return
        val cipher = ByteArray(len).also { inp.readFully(it) }
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(ad)
        val zip = c.doFinal(cipher + tag)
        val hash = MessageDigest.getInstance("SHA-256").digest(zip).joinToString("") { "%02X".format(it) }
        if (hash != h.optString("Hash")) { qaStep = "zła suma kontrolna"; return }
        val dev = h.optString("Device").filter { !it.isISOControl() }.take(64)
        qaStep = "odebrano " + (zip.size / 1024) + " KB"
        onQuickAccess(dev, zip)
        out.write(hmac(a, "ack\n$hash".toByteArray(Charsets.UTF_8)))
        out.flush()
        qaStep = "odebrano i potwierdzono (" + (zip.size / 1024) + " KB) " + java.text.DateFormat.getTimeInstance().format(java.util.Date())
    }

    // --- Pliki (LanFiles.cs na Windows): nagłówek podpisany HMAC, pytanie, 1 bajt zgody, plik AES-GCM, potwierdzenie ---
    private fun fileAd(h: JSONObject) = listOf(h.optString("Type"), h.optString("Id"), h.optString("Device"), h.optString("Profile"),
        h.optLong("Timestamp").toString(), h.optString("Hash"), h.optInt("Length").toString(), h.optString("Name")).joinToString("\n").toByteArray(Charsets.UTF_8)

    private fun receiveFile(h: JSONObject, inp: DataInputStream, sock: java.net.Socket) {
        val k = encKey ?: return
        val a = authKey ?: return
        val len = h.optInt("Length")
        if (len <= 16 || len > FILE_LIMIT + 16 || h.optString("Id").length != 32 || h.optString("Id") == id) return
        if (Math.abs(h.optLong("Timestamp") - System.currentTimeMillis()) > 300000) return
        val ad = fileAd(h)
        if (!MessageDigest.isEqual(unb64(h.optString("Mac")), hmac(a, ad))) return
        val name = h.optString("Name").replace('\\', '/').substringAfterLast('/').filter { !it.isISOControl() && it !in "<>:\"|?*" }
            .trim().trimStart('.').ifEmpty { "plik" }.takeLast(120)
        val dev = h.optString("Device").filter { !it.isISOControl() }.take(64)
        val latch = java.util.concurrent.CountDownLatch(1)
        var ok = false
        ui(Runnable { askFile(dev, name, (len - 16).toLong()) { yes -> ok = yes; latch.countDown() } })
        if (!latch.await(3, java.util.concurrent.TimeUnit.MINUTES)) ok = false
        val out = sock.getOutputStream()
        out.write(if (ok) 1 else 0); out.flush()
        if (!ok) return
        sock.soTimeout = 60000
        val data = ByteArray(len).also { inp.readFully(it) }
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, unb64(h.optString("Nonce"))))
        c.updateAAD(ad)
        val plain = c.doFinal(data)
        val hash = MessageDigest.getInstance("SHA-256").digest(plain).joinToString("") { "%02X".format(it) }
        if (!hash.equals(h.optString("Hash"), ignoreCase = true)) return
        saveFile(name, plain, dev)
        out.write(hmac(a, ("file-ack\n" + h.optString("Hash")).toByteArray(Charsets.UTF_8))); out.flush()
    }

    // --- file2: duże pliki po kawałkach 1 MB (AES-GCM każdy kawałek, nonce = bazowy XOR numer, AAD z numerem i znacznikiem końca) ---
    private fun file2Ad(h: JSONObject) = listOf(h.optString("Type"), h.optString("Id"), h.optString("Device"), h.optString("Profile"),
        h.optLong("Timestamp").toString(), h.optString("Hash"), h.optLong("Size").toString(), h.optString("Name")).joinToString("\n").toByteArray(Charsets.UTF_8)
    private fun chunkNonce(base: ByteArray, i: Int) = base.copyOf().also { n -> for (b in 0..3) n[8 + b] = (n[8 + b].toInt() xor (i shr (24 - 8 * b))).toByte() }
    private fun chunkAad(ad: ByteArray, i: Int, last: Boolean) = ad + ("\n$i\n" + (if (last) "1" else "0")).toByteArray(Charsets.UTF_8)
    private fun chunks(size: Long) = maxOf(1L, (size + CHUNK - 1) / CHUNK).toInt()

    private fun receiveFile2(h: JSONObject, inp: DataInputStream, sock: java.net.Socket) {
        val k = encKey ?: return; val a = authKey ?: return
        val size = h.optLong("Size")
        if (size < 0 || size > FILE2_LIMIT || h.optString("Id").length != 32 || h.optString("Id") == id) return
        if (Math.abs(h.optLong("Timestamp") - System.currentTimeMillis()) > 300000) return
        val ad = file2Ad(h)
        if (!MessageDigest.isEqual(unb64(h.optString("Mac")), hmac(a, ad))) return
        val base = unb64(h.optString("Nonce")); if (base.size != 12) return
        val name = h.optString("Name").replace('\\', '/').substringAfterLast('/').filter { !it.isISOControl() && it !in "<>:\"|?*" }
            .trim().trimStart('.').ifEmpty { "plik" }.takeLast(120)
        val dev = h.optString("Device").filter { !it.isISOControl() }.take(64)
        val latch = java.util.concurrent.CountDownLatch(1)
        var ok = false
        ui(Runnable { askFile(dev, name, size) { yes -> ok = yes; latch.countDown() } })
        if (!latch.await(3, java.util.concurrent.TimeUnit.MINUTES)) ok = false
        val out = sock.getOutputStream()
        out.write(if (ok) 1 else 0); out.flush()
        if (!ok) return
        sock.soTimeout = 60000
        val tmp = java.io.File(tmpDir ?: return, "odbior-" + UUID.randomUUID() + ".part")
        var good = false
        try {
            val md = MessageDigest.getInstance("SHA-256")
            java.io.FileOutputStream(tmp).use { fo ->
                val n = chunks(size); var got = 0L
                for (i in 0 until n) {
                    val lb = ByteArray(4).also { b -> inp.readFully(b) }
                    val l = (lb[0].toInt() and 0xff) or ((lb[1].toInt() and 0xff) shl 8) or ((lb[2].toInt() and 0xff) shl 16) or ((lb[3].toInt() and 0xff) shl 24)
                    if (l < 16 || l > CHUNK + 16) return
                    val enc = ByteArray(l).also { b -> inp.readFully(b) }
                    val c = Cipher.getInstance("AES/GCM/NoPadding")
                    c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, chunkNonce(base, i)))
                    c.updateAAD(chunkAad(ad, i, i == n - 1))
                    val plain = c.doFinal(enc)
                    got += plain.size; if (got > size) return
                    md.update(plain); fo.write(plain)
                }
                if (got != size) return
            }
            if (!md.digest().joinToString("") { "%02X".format(it) }.equals(h.optString("Hash"), ignoreCase = true)) return
            good = true
            saveFileFrom(name, tmp, dev)
            out.write(hmac(a, ("file-ack\n" + h.optString("Hash")).toByteArray(Charsets.UTF_8))); out.flush()
        } finally { if (!good) tmp.delete() }
    }

    // wysłanie dużego pliku do komputera: open() - strumień od początku (dwa razy: suma, potem wysyłka)
    fun sendFile2(name: String, size: Long, open: () -> java.io.InputStream): String {
        val k = encKey ?: return "brak parowania"
        val a = authKey ?: return "brak parowania"
        val target = pcAddress ?: return "brak komputera w sieci"
        val md = MessageDigest.getInstance("SHA-256")
        open().use { s -> val b = ByteArray(1 shl 16); while (true) { val r = s.read(b); if (r < 0) break; md.update(b, 0, r) } }
        val hash = md.digest().joinToString("") { "%02X".format(it) }
        val base = ByteArray(12).also { random.nextBytes(it) }
        val h = JSONObject().put("Type", "file2").put("Id", id).put("Device", deviceName()).put("Profile", profile())
            .put("Timestamp", System.currentTimeMillis()).put("Hash", hash).put("Size", size).put("Length", 0).put("Name", name).put("Nonce", b64(base))
        val ad = file2Ad(h)
        h.put("Mac", b64(hmac(a, ad)))
        return runCatching {
            java.net.Socket().use { s ->
                s.connect(InetSocketAddress(target, PORT), 5000)
                s.soTimeout = 180000
                val out = java.io.BufferedOutputStream(s.getOutputStream(), 1 shl 16)
                val hb = h.toString().toByteArray(Charsets.UTF_8)
                out.write(byteArrayOf(hb.size.toByte(), (hb.size shr 8).toByte(), (hb.size shr 16).toByte(), (hb.size shr 24).toByte()))
                out.write(hb); out.flush()
                val inp = DataInputStream(s.getInputStream())
                if (inp.read() != 1) return@use "odrzucono"
                s.soTimeout = 300000
                val n = chunks(size); var sent = 0L
                open().use { src ->
                    val buf = ByteArray(CHUNK)
                    for (i in 0 until n) {
                        var len = 0
                        while (len < CHUNK) { val r = src.read(buf, len, CHUNK - len); if (r < 0) break; len += r }
                        sent += len
                        val c = Cipher.getInstance("AES/GCM/NoPadding")
                        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, chunkNonce(base, i)))
                        c.updateAAD(chunkAad(ad, i, i == n - 1))
                        val enc = c.doFinal(buf, 0, len)
                        out.write(byteArrayOf(enc.size.toByte(), (enc.size shr 8).toByte(), (enc.size shr 16).toByte(), (enc.size shr 24).toByte()))
                        out.write(enc)
                    }
                    out.flush()
                }
                if (sent != size) return@use "plik zmienił się w trakcie"
                val ack = ByteArray(32).also { inp.readFully(it) }
                if (MessageDigest.isEqual(ack, hmac(a, "file-ack\n$hash".toByteArray(Charsets.UTF_8)))) "ok" else "błąd potwierdzenia"
            }
        }.getOrElse { it.message ?: it.javaClass.simpleName }
    }

    // Wysłanie pliku do komputera, z którym telefon się synchronizuje. Wynik: "ok", "odrzucono" albo opis błędu.
    fun sendFile(name: String, plain: ByteArray): String {
        val k = encKey ?: return "brak parowania"
        val a = authKey ?: return "brak parowania"
        val target = pcAddress ?: return "brak komputera w sieci"
        if (plain.size > FILE_LIMIT) return "plik większy niż 100 MB"
        val hash = MessageDigest.getInstance("SHA-256").digest(plain).joinToString("") { "%02X".format(it) }
        val nonce = ByteArray(12).also { random.nextBytes(it) }
        val h = JSONObject().put("Type", "file").put("Id", id).put("Device", deviceName()).put("Profile", profile())
            .put("Timestamp", System.currentTimeMillis()).put("Hash", hash).put("Length", plain.size + 16).put("Name", name)
            .put("Nonce", b64(nonce))
        val ad = fileAd(h)
        h.put("Mac", b64(hmac(a, ad)))
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(ad)
        val data = c.doFinal(plain)
        return runCatching {
            java.net.Socket().use { s ->
                s.connect(InetSocketAddress(target, PORT), 5000)
                s.soTimeout = 180000
                val out = s.getOutputStream()
                val hb = h.toString().toByteArray(Charsets.UTF_8)
                out.write(byteArrayOf(hb.size.toByte(), (hb.size shr 8).toByte(), (hb.size shr 16).toByte(), (hb.size shr 24).toByte()))
                out.write(hb); out.flush()
                val inp = DataInputStream(s.getInputStream())
                if (inp.read() != 1) return@use "odrzucono"
                out.write(data); out.flush()
                val ack = ByteArray(32).also { inp.readFully(it) }
                if (MessageDigest.isEqual(ack, hmac(a, "file-ack\n$hash".toByteArray(Charsets.UTF_8)))) "ok" else "błąd potwierdzenia"
            }
        }.getOrElse { it.message ?: it.javaClass.simpleName }
    }

    // Szybki Dostęp telefon → komputer (ten sam protokół "quick-access" co komputer → telefon, QuickAccessLanSync.cs).
    fun sendQuickAccess(zip: ByteArray): String {
        val k = encKey ?: return "brak parowania"
        val a = authKey ?: return "brak parowania"
        val target = pcAddress ?: return "brak komputera w sieci"
        if (zip.isEmpty() || zip.size > QA_LIMIT) return "zły rozmiar"
        val hash = MessageDigest.getInstance("SHA-256").digest(zip).joinToString("") { "%02X".format(it) }
        val nonce = ByteArray(12).also { random.nextBytes(it) }
        val h = JSONObject().put("Type", "quick-access").put("Id", id).put("Device", deviceName()).put("Profile", profile())
            .put("Timestamp", System.currentTimeMillis()).put("Hash", hash).put("Length", zip.size).put("Nonce", b64(nonce))
        val ad = listOf(h.optString("Type"), h.optString("Id"), h.optString("Device"), h.optString("Profile"),
            h.optLong("Timestamp").toString(), hash, zip.size.toString()).joinToString("\n").toByteArray(Charsets.UTF_8)
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce))
        c.updateAAD(ad)
        val sealed = c.doFinal(zip)
        h.put("Tag", b64(sealed.copyOfRange(zip.size, sealed.size))).put("Mac", b64(hmac(a, ad)))
        return runCatching {
            java.net.Socket().use { s ->
                s.connect(InetSocketAddress(target, PORT), 5000)
                s.soTimeout = 30000
                val out = s.getOutputStream()
                val hb = h.toString().toByteArray(Charsets.UTF_8)
                out.write(byteArrayOf(hb.size.toByte(), (hb.size shr 8).toByte(), (hb.size shr 16).toByte(), (hb.size shr 24).toByte()) + hb)
                out.write(sealed, 0, zip.size); out.flush()
                val ack = ByteArray(32).also { DataInputStream(s.getInputStream()).readFully(it) }
                if (MessageDigest.isEqual(ack, hmac(a, "ack\n$hash".toByteArray(Charsets.UTF_8)))) "ok" else "błąd potwierdzenia"
            }
        }.getOrElse { it.message ?: it.javaClass.simpleName }
    }

    // 🌍 Szybki Dostęp poza domem (QuickAccessInternet.cs): przez mój serwer w domu, tylko brakujące i nowsze pliki, w obie strony
    @Volatile private var domAt = 0L
    val wDomu get() = System.currentTimeMillis() - domAt < 45_000   // komputery odzywają się co 12 s
    private fun qaRamka(out: java.io.OutputStream, k: ByteArray, ad: String, d: ByteArray) {
        val nonce = ByteArray(12).also { random.nextBytes(it) }; val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.ENCRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, nonce)); c.updateAAD("velivo-qa-net|$ad".toByteArray()); val x = c.doFinal(d)
        java.io.DataOutputStream(out).apply { writeInt(12 + x.size); write(nonce); write(x, d.size, 16); write(x, 0, d.size); flush() }
    }
    private fun qaCzytaj(inp: DataInputStream, k: ByteArray, ad: String): ByteArray {
        val n = inp.readInt(); if (n < 28 || n > QA_LIMIT * 2) throw java.io.IOException("zły rozmiar"); val b = ByteArray(n); inp.readFully(b)
        val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, b.copyOfRange(0, 12))); c.updateAAD("velivo-qa-net|$ad".toByteArray())
        return c.doFinal(b.copyOfRange(28, n) + b.copyOfRange(12, 28))
    }
    private fun qaKomputery(srv: String): List<Pair<String, String>>? = wejscie(srv, "L", "0.0.0.0")?.use { so -> runCatching {
        val inp = DataInputStream(so.getInputStream()); val b = ByteArray(inp.readUnsignedShort()); inp.readFully(b); TvDom.komputery(lanKey()!!, b) }.getOrNull() }
    // z ilu komputerów wymieniono; -1 = serwer w domu nie odpowiada albo ma starszą wersję (w wątku w tle)
    fun qaInternet(serwery: List<String>, qa: QuickAccess, nowe: () -> Unit): Int {
        deriveKeys(); val k = encKey ?: return 0
        val (srv, pc) = serwery.firstNotNullOfOrNull { s -> qaKomputery(s)?.let { s to it } } ?: return -1
        var ile = 0
        for ((_, ip) in pc) runCatching { stanWymiana(srv, ip, k) }   // 🔖 zakładki i hasła z komputera - jak w domu
        for ((_, ip) in pc) for (i in 0 until 6) {
            val r = runCatching { qaWymiana(srv, ip, k, qa) }.getOrNull() ?: break
            if (i == 0) ile++
            if (r.first) { nowe(); Thread.sleep(6000) }   // strona scala z-sieci.json co 5 s - zanim następny komputer ją podmieni
            if (!r.second) break
        }
        return ile
    }
    @Volatile private var stanOdcisk = ""   // ostatni stan przyjęty przez internet - ten sam nie idzie drugi raz
    private fun stanWymiana(srv: String, ip: String, k: ByteArray) = wejscie(srv, "Q", ip)?.use { so ->
        so.soTimeout = 60000; val out = so.getOutputStream(); val ts = System.currentTimeMillis()
        naglowek(out, "stan-net", ts); val s = ByteArray(16).also { random.nextBytes(it) }.joinToString("") { "%02X".format(it) }
        qaRamka(out, k, "s1|$id|$ts", "$stanOdcisk|$s".toByteArray())
        val d = qaCzytaj(DataInputStream(so.getInputStream()), k, "s2|$s")
        if (d.isNotEmpty()) { handle(d, null, true); stanOdcisk = JSONObject(String(d, Charsets.UTF_8)).optString("hash") }
    }
    private fun naglowek(out: java.io.OutputStream, typ: String, ts: Long) {
        val hb = JSONObject().put("Type", typ).put("Id", id).put("Device", deviceName()).put("Profile", profile()).put("Timestamp", ts).toString().toByteArray(Charsets.UTF_8)
        out.write(byteArrayOf(hb.size.toByte(), (hb.size shr 8).toByte(), (hb.size shr 16).toByte(), (hb.size shr 24).toByte()) + hb)
    }
    private fun qaWymiana(srv: String, ip: String, k: ByteArray, qa: QuickAccess): Pair<Boolean, Boolean>? = wejscie(srv, "Q", ip)?.use { so ->
        so.soTimeout = 60000; val out = so.getOutputStream(); val inp = DataInputStream(java.io.BufferedInputStream(so.getInputStream())); val ts = System.currentTimeMillis()
        naglowek(out, "qa-net", ts)
        val s = ByteArray(16).also { random.nextBytes(it) }.joinToString("") { "%02X".format(it) }
        qaRamka(out, k, "1|$id|$ts", JSONObject().put("s", s).put("pliki", qa.spis()).toString().toByteArray(Charsets.UTF_8))
        val o = JSONObject(String(qaCzytaj(inp, k, "2|$s"), Charsets.UTF_8)); val r = o.getString("r"); val chce = o.getJSONArray("chce")
        qaRamka(out, k, "3|$s$r", qa.paczka((0 until chce.length()).map { chce.getString(it) }))
        qaCzytaj(inp, k, "4|$s$r")
        qa.importFromComputer(unb64(o.getString("zip"))) to o.optBoolean("wiecej")
    }

    // 🎮 Velivo Pilot (Pilot.kt ↔ Pilot.cs na Windows): polecenie albo „ping” zaszyfrowane kluczem z parowania,
    // komputer odpowiada stanem odtwarzacza („pilot-st”) na adres telefonu
    @Volatile var onPilot: ((pc: String, device: String, st: JSONObject?, from: InetAddress?) -> Unit)? = null
    @Volatile var onPilotPc: ((pc: String, vol: Int, mute: Boolean) -> Unit)? = null   // 🖱 sterowanie komputerem: głośność główna
    @Volatile var onPilotList: ((pc: String, list: JSONObject) -> Unit)? = null   // 📺🎬 lista kanałów / filmów z komputera
    val hasKey get() = encKey != null

    fun sendPilot(to: String, op: String, v: String? = null, n: Double = 0.0, target: InetAddress? = null, q: String? = null, g: String? = null, sort: String? = null): Boolean {
        if (encKey == null) return false
        Thread {
            runCatching {
                val pkt = sealBlob("pilot", JSONObject().put("to", to).put("op", op).put("v", v ?: "").put("n", n).put("q", q ?: "").put("g", g ?: "").put("s", sort ?: "")) ?: return@runCatching
                val m = most
                if (m != null) m.wyslij(pkt, target)
                if (target == null) { send(pkt); pcAddress?.let { sendTo(pkt, it) } } else if (m == null) sendTo(pkt, target)   // szukanie komputerów zawsze także w Wi-Fi (powrót do domu)
            }
        }.start()
        return true
    }

    // 🌍 Pilot spoza domu: przez mój serwer Velivo w domu (KomunikatorPilot.cs) - te same zaszyfrowane pakiety, serwer tylko je przekazuje
    @Volatile var onDom: ((List<String>, String?) -> Unit)? = null   // adresy serwerów w domu od komputera
    @Volatile private var most: Most? = null
    val przezInternet get() = most != null
    private class Most(val srv: String, val so: java.net.Socket) {
        private val out = java.io.DataOutputStream(java.io.BufferedOutputStream(so.getOutputStream()))
        fun wyslij(p: JSONObject, do_: InetAddress?) = synchronized(this) {
            val d = p.toString().toByteArray(Charsets.UTF_8); val ip = (do_ as? java.net.Inet4Address)?.address ?: ByteArray(4)
            out.writeInt(d.size + 4); out.write(ip); out.write(d); out.flush()
        }
    }
    // połączenie przyjęte przez serwer ('K') albo null (nie odpowiada, starsza wersja, inny klucz)
    private fun wejscie(srv: String, tryb: String, ip: String): java.net.Socket? {
        val k = lanKey()?.trim()?.takeIf { it.isNotEmpty() } ?: return null; val so = java.net.Socket()
        return runCatching {
            so.connect(java.net.InetSocketAddress(srv.substringBeforeLast(':'), srv.substringAfterLast(':').toInt()), 5000); so.soTimeout = 10000; so.tcpNoDelay = true
            so.getOutputStream().apply { write(TvDom.pilotWejscie(k, tryb, ip).toByteArray(Charsets.US_ASCII)); flush() }
            if (so.getInputStream().read() == 'K'.code) so else null
        }.getOrNull() ?: run { runCatching { so.close() }; null }
    }
    // w wątku w tle; true = połączono (pierwszy serwer, który przyjął)
    fun mostStart(serwery: List<String>, wolno: () -> Boolean): Boolean {
        if (most != null) return true
        val m = serwery.firstNotNullOfOrNull { s -> wejscie(s, "U", "0.0.0.0")?.let { Most(s, it) } } ?: return false
        if (!wolno()) { runCatching { m.so.close() }; return false }   // Pilot zamknięty w czasie łączenia
        m.so.soTimeout = 45000; most = m
        Thread {
            runCatching {
                val inp = java.io.DataInputStream(java.io.BufferedInputStream(m.so.getInputStream()))
                while (most === m) {
                    val n = inp.readInt(); if (n <= 4 || n > 70000) break
                    val b = ByteArray(n); inp.readFully(b)
                    val from = InetAddress.getByAddress(b.copyOf(4)); val d = b.copyOfRange(4, n)
                    runCatching { if (JSONObject(String(d, Charsets.UTF_8)).optString("t").startsWith("pilot-")) handle(d, from, true) }   // z internetu tylko odpowiedzi Pilota
                }
            }
            if (most === m) most = null
            runCatching { m.so.close() }
        }.start()
        sendPilot("*", "ping")
        return true
    }
    fun mostStop() { val m = most ?: return; most = null; Thread { runCatching { m.so.close() } }.start() }

    // 🔌 Pilot przez TCP (komputer: port 41916) - jedno połączenie, cała lista naraz; duże pakiety UDP w Wi-Fi gubią się kawałkami.
    // null = komputer nie odpowiada przez TCP (starsza wersja) - wtedy zwykłe sendPilot.
    fun pilotTcp(to: String, addr: InetAddress, op: String, v: String? = null, n: Double = 0.0, q: String? = null, g: String? = null, sort: String? = null): List<JSONObject>? = runCatching {
        val k = encKey ?: return null
        val pkt = sealBlob("pilot", JSONObject().put("to", to).put("op", op).put("v", v ?: "").put("n", n).put("q", q ?: "").put("g", g ?: "").put("s", sort ?: "")) ?: return null
        val m = most
        (if (m != null) wejscie(m.srv, "T", addr.hostAddress ?: return null) ?: return null else java.net.Socket()).use { so ->
            if (m == null) so.connect(java.net.InetSocketAddress(addr, 41916), 3000)
            so.soTimeout = 60000; so.tcpNoDelay = true
            val body = pkt.toString().toByteArray(Charsets.UTF_8)
            val out = java.io.DataOutputStream(so.getOutputStream()); out.writeInt(body.size); out.write(body); out.flush()
            val inp = java.io.DataInputStream(so.getInputStream()); val len = inp.readInt()
            if (len < 28 || len > 64 * 1024 * 1024) return null
            val buf = ByteArray(len); inp.readFully(buf)
            val c = Cipher.getInstance("AES/GCM/NoPadding")
            c.init(Cipher.DECRYPT_MODE, SecretKeySpec(k, "AES"), GCMParameterSpec(128, buf.copyOfRange(0, 12)))
            c.updateAAD("velivo-pilot-tcp".toByteArray(Charsets.US_ASCII))
            val plain = c.doFinal(buf.copyOfRange(28, len) + buf.copyOfRange(12, 28))
            val a = JSONObject(String(gunzip(plain), Charsets.UTF_8)).getJSONArray("r")
            (0 until a.length()).map { a.getJSONObject(it) }
        }
    }.getOrNull()

    private fun pilotSt(p: JSONObject, sender: InetAddress?, zMostu: Boolean) {
        val o = openBlob(p) ?: return
        if (o.optString("to") != id) return
        if (!zMostu) mostStop()   // komputer odpowiada w sieci domowej - internet niepotrzebny
        onPilot?.invoke(p.optString("id"), p.optString("device").filter { !it.isISOControl() }.take(64), o.optJSONObject("st"), sender)
        if (o.has("pcv")) onPilotPc?.invoke(p.optString("id"), o.optInt("pcv", -1), o.optBoolean("pcm"))   // 🔊 głośność główna komputera
    }

    val computer get() = pcAddress

    private fun hmac(key: ByteArray, data: ByteArray) =
        Mac.getInstance("HmacSHA256").apply { init(SecretKeySpec(key, "HmacSHA256")) }.doFinal(data)

    companion object {
        const val PORT = 41919
        val MODEL = (Build.MANUFACTURER + " " + Build.MODEL).trim()
        const val TCP_LIMIT = 8 * 1024 * 1024
        const val QA_LIMIT = 24 * 1024 * 1024
        const val FILE_LIMIT = 100 * 1024 * 1024
        const val CHUNK = 1 shl 20                          // kawałek dużego pliku: 1 MB
        const val FILE2_LIMIT = 1L shl 40   // bez praktycznego limitu (1 TB - tylko ochrona przed błędnym nagłówkiem)

        fun b64(b: ByteArray): String = Base64.encodeToString(b, Base64.NO_WRAP)
        fun unb64(s: String): ByteArray = runCatching { Base64.decode(s, Base64.DEFAULT) }.getOrDefault(ByteArray(0))

        // Plik odzyskiwania parowania z Velivo na Windows (.vlpair): klucz LAN zaszyfrowany hasłem (PBKDF2 + AES-GCM).
        // Wczytanie nie zmienia klucza - inne komputery zostają sparowane.
        fun readRecovery(text: String, pass: String): String? = runCatching {
            val o = JSONObject(text)
            val it = o.getInt("iterations")
            if (o.getInt("v") != 1 || it < 300000 || it > 1000000) return null
            val salt = unb64(o.getString("salt"))
            val nonce = unb64(o.getString("nonce"))
            val tag = unb64(o.getString("tag"))
            val data = unb64(o.getString("data"))
            if (salt.size != 16 || nonce.size != 12 || tag.size != 16 || data.isEmpty()) return null
            val key = SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(PBEKeySpec(pass.toCharArray(), salt, it, 256)).encoded
            val c = Cipher.getInstance("AES/GCM/NoPadding")
            c.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(128, nonce))
            val payload = JSONObject(String(c.doFinal(data + tag), Charsets.UTF_8))
            val k = payload.optString("Key")
            if (payload.optInt("Version") != 1 || k.trim().toByteArray().size < 24) null else k
        }.getOrNull()

        // Hasła z Windows: [{Host, Url, Username, Password, ...}]
        fun parsePasswords(json: String): List<Triple<String, String, String>> = runCatching {
            val arr = JSONArray(json)
            (0 until arr.length()).mapNotNull { i ->
                val o = arr.getJSONObject(i)
                var host = o.optString("Host").trim().lowercase()
                if (host.isEmpty()) host = android.net.Uri.parse(o.optString("Url")).host ?: ""
                val pass = o.optString("Password")
                if (host.isEmpty() || pass.isEmpty()) null else Triple(host, o.optString("Username"), pass)
            }
        }.getOrDefault(emptyList())
    }
}
