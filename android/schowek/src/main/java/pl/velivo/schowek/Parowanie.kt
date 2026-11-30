package pl.velivo.schowek

import android.content.Context
import android.util.Base64
import org.json.JSONObject
import java.net.InetAddress
import java.security.KeyPair

// 🔗 parowanie telefonu z moimi komputerami - ten sam przebieg co w Velivo Schowek na Windows (velivo-schowek/Parowanie.cs):
// na komputerze „🔗 Sparuj nowy komputer”, na telefonie „Połącz z moim komputerem”. ECDH P-256, ten sam 6-cyfrowy kod na obu ekranach,
// klucz grupy przychodzi zaszyfrowany i jest przyjmowany dopiero po potwierdzeniu kodu na telefonie.
object Parowanie {
    private val ZNAK = "VSP1".toByteArray(Charsets.US_ASCII)
    @Volatile var dolaczamDo = 0L
    private var ja: KeyPair? = null; private var sekret: ByteArray? = null; private var drugiId: String? = null
    private var potwierdzilem = false; private var czekajacyKlucz: String? = null
    // (nazwa komputera, kod, odpowiedź) - okno pyta; wynik słowami
    var pytaj: ((String, String, (Boolean) -> Unit) -> Unit)? = null
    var wynik: ((String, Boolean) -> Unit)? = null

    private fun pakiet(m: JSONObject) = ZNAK + m.toString().toByteArray(Charsets.UTF_8)
    private fun kod(s: ByteArray): String { val d = Siec.sha256(s, "kod".toByteArray(Charsets.US_ASCII)); val v = ((d[0].toLong() and 0xFF) or ((d[1].toLong() and 0xFF) shl 8) or ((d[2].toLong() and 0xFF) shl 16) or ((d[3].toLong() and 0xFF) shl 24)) % 1000000; return String.format("%03d %03d", v / 1000, v % 1000) }

    // telefon prosi co 2 s przez 3 min (rozgłoszenie w Wi-Fi)
    fun dolacz(ctx: Context, wyslij: (ByteArray, InetAddress?) -> Unit) {
        ja = Siec.nowaPara(); sekret = null; drugiId = null; potwierdzilem = false; czekajacyKlucz = null
        dolaczamDo = System.currentTimeMillis() + 180_000
        val pub = Base64.encodeToString(Siec.blob(ja!!), Base64.NO_WRAP)
        Thread {
            while (System.currentTimeMillis() < dolaczamDo && sekret == null) {
                wyslij(pakiet(JSONObject().put("t", "prosba").put("id", Siec.mojeId).put("n", Siec.mojaNazwa).put("pub", pub)), null)
                Thread.sleep(2000)
            }
            if (sekret == null && System.currentTimeMillis() >= dolaczamDo)
                wynik?.invoke(Tekst.t("Nie znaleziono komputera. Na komputerze w Velivo Schowek kliknij „🔗 Sparuj nowy komputer” i spróbuj jeszcze raz (telefon i komputer w tym samym Wi-Fi).",
                    "No computer found. On the computer, in Velivo Schowek, click “🔗 Pair a new computer” and try again (phone and computer on the same Wi-Fi)."), false)
        }.start()
    }

    fun pakiet(ctx: Context, b: ByteArray, n: Int) {
        runCatching {
            if (n < 5 || !b.copyOfRange(0, 4).contentEquals(ZNAK)) return
            val m = JSONObject(String(b, 4, n - 4, Charsets.UTF_8)); val t = m.optString("t")
            if (t == "odp" && m.optString("do") == Siec.mojeId && System.currentTimeMillis() < dolaczamDo && sekret == null) {
                val s = Siec.wspolny(ja!!, Base64.decode(m.getString("pub"), Base64.NO_WRAP)); sekret = s; drugiId = m.optString("id"); val nazwa = m.optString("n", "?")
                pytaj?.invoke(nazwa, kod(s)) { ok ->
                    if (s !== sekret) return@invoke
                    if (!ok) { dolaczamDo = 0; wynik?.invoke(Tekst.t("Parowanie przerwane – inny kod oznacza obcy komputer w sieci. Nic nie zostało przyjęte.", "Pairing stopped – a different code means a stranger's computer on the network. Nothing was accepted."), false); return@invoke }
                    potwierdzilem = true; czekajacyKlucz?.let { przyjmij(ctx, it) }
                }
            } else if (t == "klucz" && m.optString("do") == Siec.mojeId && m.optString("id") == drugiId && sekret != null && System.currentTimeMillis() < dolaczamDo) {
                val key = odszyfruj(m.getString("c"), m.getString("iv"), m.getString("mac")) ?: return
                if (potwierdzilem) przyjmij(ctx, key) else czekajacyKlucz = key
            }
        }
    }
    private fun przyjmij(ctx: Context, key: String) {
        if (dolaczamDo == 0L) return
        Siec.zapiszKlucz(ctx, key); dolaczamDo = 0
        wynik?.invoke(Tekst.t("✓ Sparowano – telefon zna teraz wszystkie Twoje komputery z Velivo Schowek.", "✓ Paired – the phone now knows all your computers with Velivo Schowek."), true)
    }
    private fun odszyfruj(c64: String, iv64: String, mac64: String): String? {
        val s = sekret ?: return null
        val ke = Siec.sha256(s, byteArrayOf(1)); val km = Siec.sha256(s, byteArrayOf(2))
        val c = Base64.decode(c64, Base64.NO_WRAP); val iv = Base64.decode(iv64, Base64.NO_WRAP)
        if (!java.security.MessageDigest.isEqual(Siec.hmac(km, iv, c), Base64.decode(mac64, Base64.NO_WRAP))) return null
        return String(Siec.aesCbc(false, ke, iv, c), Charsets.UTF_8)
    }
}
