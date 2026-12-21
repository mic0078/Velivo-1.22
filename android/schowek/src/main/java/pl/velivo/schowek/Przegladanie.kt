package pl.velivo.schowek

import android.app.AlertDialog
import android.content.ContentValues
import android.net.Uri
import android.os.Environment
import android.provider.MediaStore
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.IOException

// 📂 przeglądanie folderów komputera z telefonu: komputer → foldery → podfoldery i pliki; stuknięcie w plik = pobranie do Pobrane/Velivo Schowek/<folder> i otwarcie.
// Komputer podaje spis („spis”, ten sam co do synchronizacji) i plik („pobierz”); te same połączenie i szyfrowanie co wysyłanie plików.
object Przegladanie {
    class Plik(val p: String, val s: Long, val m: Long)

    private fun <T> zapytaj(u: Siec.Urz, t: String, d: JSONObject, co: (BufferedInputStream, BufferedOutputStream, Siec.Sesja, JSONObject) -> T): T =
        Siec.polacz(u).use { s ->
            val wej = BufferedInputStream(s.getInputStream()); val wyj = BufferedOutputStream(s.getOutputStream(), 1 shl 16)
            val ses = Siec.uzgodnij(wej, wyj, true)
            Siec.wyslijJson(wyj, ses, Siec.zapytanie(t, d))
            val odp = Siec.odbierzJson(wej, ses)
            if (!odp.optBoolean("ok")) throw IOException(odp.optString("e", Tekst.t("komputer odmówił (zaktualizuj Velivo Schowek na komputerze)", "the computer refused (update Velivo Schowek on the computer)")))
            co(wej, wyj, ses, odp)
        }

    // wspólne foldery komputera (te, które ma u siebie); pusta lista = komunikat, co zrobić na komputerze
    private fun foldery(a: Glowna, u: Siec.Urz, dalej: (List<Pair<String, String>>) -> Unit) {
        a.info(Tekst.t("Otwieram foldery ${u.nazwa}…", "Opening folders of ${u.nazwa}…"))
        Thread {
            try {
                val f = zapytaj(u, "foldery", JSONObject()) { _, _, _, o -> o.optJSONArray("f").let { l -> (0 until (l?.length() ?: 0)).map { l!!.getJSONObject(it).let { x -> x.getString("id") to x.optString("n", "?") } } } }
                a.runOnUiThread {
                    a.info("")
                    if (f.isEmpty()) a.info(Tekst.t("${u.nazwa} nie ma wspólnych folderów. Dodaj folder w Velivo Schowek na komputerze.", "${u.nazwa} has no shared folders. Add a folder in Velivo Schowek on the computer."))
                    else dalej(f)
                }
            } catch (e: Exception) { a.runOnUiThread { a.info(Tekst.t("Nie udało się otworzyć folderów ${u.nazwa}: ", "Could not open folders of ${u.nazwa}: ") + (e.message ?: "")) } }
        }.start()
    }

    fun pokaz(a: Glowna, u: Siec.Urz) = foldery(a, u) { f ->
        AlertDialog.Builder(a).setTitle("🖥 " + u.nazwa).setItems(f.map { "📁 " + it.second }.toTypedArray()) { _, i -> folder(a, u, f[i].first, f[i].second) }
            .setNegativeButton(Tekst.t("Zamknij", "Close"), null).show()
    }

    // 📤 przytrzymanie komputera: wybór wspólnego folderu (jeden - od razu), potem pliki z telefonu trafiają do niego
    fun doFolderu(a: Glowna, u: Siec.Urz, wybrano: (String, String) -> Unit) = foldery(a, u) { f ->
        if (f.size == 1) wybrano(f[0].first, f[0].second)
        else AlertDialog.Builder(a).setTitle(Tekst.t("📤 Wyślij do folderu na ${u.nazwa}", "📤 Send to a folder on ${u.nazwa}")).setItems(f.map { "📁 " + it.second }.toTypedArray()) { _, i -> wybrano(f[i].first, f[i].second) }
            .setNegativeButton(Tekst.t("Anuluj", "Cancel"), null).show()
    }

    private fun folder(a: Glowna, u: Siec.Urz, fid: String, nazwa: String) {
        a.info(Tekst.t("Wczytuję $nazwa…", "Loading $nazwa…"))
        Thread {
            try {
                val pliki = zapytaj(u, "spis", JSONObject().put("f", fid)) { _, _, _, o ->
                    val w = o.optJSONArray("w"); (0 until (w?.length() ?: 0)).map { w!!.getJSONObject(it) }.filter { !it.optBoolean("D") }.map { Plik(it.getString("P").replace('\\', '/'), it.optLong("S"), it.optLong("M")) }
                }
                a.runOnUiThread { a.info(""); katalog(a, u, fid, nazwa, pliki, "") }
            } catch (e: Exception) { a.runOnUiThread { a.info(Tekst.t("Nie udało się wczytać $nazwa: ", "Could not load $nazwa: ") + (e.message ?: "")) } }
        }.start()
    }

    // jeden poziom: najpierw podfoldery, potem pliki (od najnowszych); „⬆” = poziom wyżej
    private fun katalog(a: Glowna, u: Siec.Urz, fid: String, nazwa: String, pliki: List<Plik>, sciezka: String) {
        val pre = if (sciezka.isEmpty()) "" else "$sciezka/"
        val tu = pliki.filter { it.p.startsWith(pre, true) }
        val dirs = tu.mapNotNull { it.p.substring(pre.length).substringBefore('/', "").ifEmpty { null } }.distinct().sortedBy { it.lowercase() }
        val files = tu.filter { !it.p.substring(pre.length).contains('/') }.sortedByDescending { it.m }
        val wpisy = mutableListOf<String>(); val akcje = mutableListOf<() -> Unit>()
        if (sciezka.isNotEmpty()) { wpisy.add("⬆  " + Tekst.t("Wyżej", "Up")); akcje.add { katalog(a, u, fid, nazwa, pliki, sciezka.substringBeforeLast('/', "")) } }
        for (d in dirs) { wpisy.add("📁  $d"); akcje.add { katalog(a, u, fid, nazwa, pliki, pre + d) } }
        for (f in files) { wpisy.add(ikona(f.p) + "  " + f.p.substringAfterLast('/') + "  ·  " + a.wielkosc(f.s)); akcje.add { pobierz(a, u, fid, nazwa, f) } }
        if (wpisy.isEmpty()) wpisy.add(Tekst.t("(pusty folder)", "(empty folder)")).also { akcje.add { } }
        AlertDialog.Builder(a).setTitle("📁 " + nazwa + if (sciezka.isEmpty()) "" else " / $sciezka").setItems(wpisy.toTypedArray()) { _, i -> akcje[i]() }
            .setNegativeButton(Tekst.t("Zamknij", "Close"), null).show()
    }

    private fun ikona(p: String) = when (p.substringAfterLast('.', "").lowercase()) {
        "jpg", "jpeg", "png", "gif", "webp", "heic", "bmp" -> "🖼"; "mp4", "mkv", "avi", "mov", "webm", "ts" -> "🎬"; "mp3", "m4a", "flac", "wav", "ogg", "opus" -> "🎵"
        "pdf" -> "📕"; "doc", "docx", "odt", "txt", "rtf" -> "📄"; "xls", "xlsx", "ods", "csv" -> "📊"; "zip", "rar", "7z" -> "🗜"; "apk" -> "📦"; else -> "📄"
    }

    // pobranie: postęp na liście „Przesyłanie”, zapis w Pobrane/Velivo Schowek/<folder>/<podfolder>, potem otwarcie
    private fun pobierz(a: Glowna, u: Siec.Urz, fid: String, nazwa: String, f: Plik) {
        val n = f.p.substringAfterLast('/'); val pod = f.p.substringBeforeLast('/', "").let { if (it.isEmpty()) "" else "/$it" }
        val pr = Usluga.Przesyl(n, u.nazwa, f.s, false); Usluga.przesyly.add(pr); Usluga.zmiana()
        Thread {
            var uri: Uri? = null
            try {
                val cv = ContentValues().apply { put(MediaStore.Downloads.DISPLAY_NAME, n); put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/Velivo Schowek/" + nazwa + pod); put(MediaStore.Downloads.IS_PENDING, 1) }
                uri = a.contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, cv) ?: throw IOException(Tekst.t("nie można zapisać w Pobranych", "cannot save to Downloads"))
                zapytaj(u, "pobierz", JSONObject().put("f", fid).put("p", f.p).put("o", 0)) { wej, _, ses, o ->
                    val size = o.optLong("s", f.s)
                    a.contentResolver.openOutputStream(uri!!)!!.use { out ->
                        var ost = 0L
                        while (pr.zrobione < size) { val ch = Siec.odbierz(wej, ses); out.write(ch); pr.zrobione += ch.size; if (System.currentTimeMillis() - ost > 300) { ost = System.currentTimeMillis(); Usluga.zmiana() } }
                    }
                }
                a.contentResolver.update(uri!!, ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }, null, null)
                pr.uri = uri; pr.stan = 1; Usluga.zmiana()
                a.runOnUiThread { Otworz.otworz(a, uri!!, n) }
            } catch (e: Exception) {
                uri?.let { x -> runCatching { a.contentResolver.delete(x, null, null) } }
                pr.stan = -1; pr.opis = e.message ?: ""; Usluga.zmiana()
            }
        }.start()
    }
}
