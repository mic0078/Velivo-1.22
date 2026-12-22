package pl.velivo.schowek

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.net.Uri
import android.net.wifi.WifiManager
import android.os.Environment
import android.os.IBinder
import android.provider.MediaStore
import android.provider.OpenableColumns
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.BufferedOutputStream
import java.io.IOException
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.Inet4Address
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.CopyOnWriteArrayList
import java.util.concurrent.Executors

// 📋 praca w tle: ogłoszenia „jestem” co 15 s, odbiór ogłoszeń komputerów, przyjmowanie plików z komputera (TCP 41914), wysyłanie plików z telefonu.
// Usługa pierwszoplanowa z cichym powiadomieniem - Android nie zamyka jej w trakcie przesyłania.
class Usluga : Service() {
    // ---------- przesyłanie widoczne w oknie ----------
    class Przesyl(val nazwa: String, val kto: String, val rozmiar: Long, val wysylam: Boolean) { @Volatile var zrobione = 0L; @Volatile var stan = 0; @Volatile var opis = ""; @Volatile var uri: Uri? = null; val start = System.currentTimeMillis() }   // uri - pobrany plik (stuknięcie na liście otwiera)   // stan: 0 trwa, 1 gotowe, -1 błąd
    companion object {
        val przesyly = CopyOnWriteArrayList<Przesyl>()
        @Volatile var dziala = false
        var poZmianie: (() -> Unit)? = null
        private var gniazdo: DatagramSocket? = null
        private val wysylka = Executors.newFixedThreadPool(2)
        fun start(ctx: Context) { if (!dziala) ctx.startForegroundService(Intent(ctx, Usluga::class.java)) }
        fun zmiana() { while (przesyly.size > 40) przesyly.removeAt(0); poZmianie?.invoke() }

        fun wyslijJawny(b: ByteArray, cel: InetAddress?) {
            val g = gniazdo ?: return
            val cele = if (cel != null) listOf(cel) else celeRozgloszenia()
            for (c in cele) runCatching { g.send(DatagramPacket(b, b.size, c, Siec.PORT)) }
        }
        fun celeRozgloszenia(): List<InetAddress> {
            val l = mutableListOf<InetAddress>(InetAddress.getByName("255.255.255.255"))
            runCatching { for (ni in NetworkInterface.getNetworkInterfaces()) if (ni.isUp && !ni.isLoopback) for (a in ni.interfaceAddresses) if (a.address is Inet4Address) a.broadcast?.let { l.add(it) } }
            return l.distinct()
        }

        // 📤 pliki z telefonu do wybranych komputerów - każdy plik osobno, kawałki po 1 MB, odbiorca potwierdza
        // folder (id, nazwa) - wspólny folder Velivo Schowek na tym komputerze zamiast jego Pobranych
        fun wyslij(ctx: Context, pliki: List<Uri>, cele: List<Siec.Urz>, folder: Pair<String, String>? = null) {
            for (u in cele) for (uri in pliki) {
                val (nazwa, rozmiar) = opis(ctx, uri)
                val p = Przesyl(nazwa, u.nazwa + (folder?.let { " · 📁 " + it.second } ?: ""), rozmiar, true); przesyly.add(p); zmiana()
                wysylka.execute {
                    try {
                        Siec.polacz(u).use { s ->
                            val wej = BufferedInputStream(s.getInputStream()); val wyj = BufferedOutputStream(s.getOutputStream(), 1 shl 16)
                            val ses = Siec.uzgodnij(wej, wyj, true)
                            Siec.wyslijJson(wyj, ses, Siec.zapytanie("plik", JSONObject().put("p", nazwa).put("s", rozmiar).put("pierwszy", true).apply { folder?.let { put("f", it.first) } }))
                            ctx.contentResolver.openInputStream(uri)!!.use { f ->
                                val b = ByteArray(1 shl 20); var ost = 0L
                                while (true) { val r = f.read(b); if (r <= 0) break; Siec.wyslij(wyj, ses, b.copyOf(r)); p.zrobione += r; if (System.currentTimeMillis() - ost > 300) { ost = System.currentTimeMillis(); zmiana() } }
                            }
                            val odp = Siec.odbierzJson(wej, ses)
                            if (!odp.optBoolean("ok")) throw IOException(odp.optString("e", Tekst.t("komputer odmówił", "the computer refused")))
                            if (folder != null && !odp.optBoolean("dok")) throw IOException(Tekst.t("starsza wersja Velivo Schowek na ${u.nazwa} zapisała plik w Pobranych, nie w folderze – zaktualizuj ją", "an older Velivo Schowek on ${u.nazwa} saved the file to Downloads, not the folder – update it"))
                        }
                        p.stan = 1
                    } catch (e: Exception) { p.stan = -1; p.opis = e.message ?: e.javaClass.simpleName }
                    zmiana()
                }
            }
        }
        fun opis(ctx: Context, uri: Uri): Pair<String, Long> {
            var n = "plik"; var s = -1L
            runCatching { ctx.contentResolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE), null, null, null)?.use { c -> if (c.moveToFirst()) { c.getString(0)?.let { n = it }; if (!c.isNull(1)) s = c.getLong(1) } } }
            if (s < 0) s = runCatching { ctx.contentResolver.openAssetFileDescriptor(uri, "r")?.use { it.length } }.getOrNull() ?: 0L
            return n.replace('/', '_').replace('\\', '_') to s
        }
    }

    private var lock: WifiManager.MulticastLock? = null
    private var serwer: ServerSocket? = null

    override fun onBind(i: Intent?): IBinder? = null
    override fun onStartCommand(i: Intent?, f: Int, id: Int): Int {
        if (dziala) return START_STICKY
        dziala = true
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel("praca", Tekst.t("Gotowy na pliki", "Ready for files"), NotificationManager.IMPORTANCE_MIN))
        nm.createNotificationChannel(NotificationChannel("pliki", Tekst.t("Odebrane pliki", "Received files"), NotificationManager.IMPORTANCE_DEFAULT))
        val otworz = PendingIntent.getActivity(this, 0, Intent(this, Glowna::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n = Notification.Builder(this, "praca").setSmallIcon(android.R.drawable.stat_sys_upload_done).setContentTitle("Velivo Schowek")
            .setContentText(Tekst.t("Gotowy – pliki z Twoich komputerów trafią do Pobrane/Velivo Schowek", "Ready – files from your computers go to Download/Velivo Schowek")).setContentIntent(otworz).setOngoing(true).build()
        startForeground(1, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC)
        Siec.start(this); Siec.wczytajUrzadzenia(this)
        lock = (applicationContext.getSystemService(Context.WIFI_SERVICE) as WifiManager).createMulticastLock("velivo-schowek").apply { setReferenceCounted(false); acquire() }
        Thread(::udp, "Schowek UDP").start()
        Thread(::tcp, "Schowek TCP").start()
        Thread({ while (dziala) { runCatching { if (Siec.maKlucz) wyslijJawny(Siec.ogloszenie(), null) }; Thread.sleep(15_000) } }, "Schowek jestem").start()
        return START_STICKY
    }
    override fun onDestroy() { dziala = false; runCatching { gniazdo?.close() }; runCatching { serwer?.close() }; lock?.release(); super.onDestroy() }

    private fun udp() {
        val g = runCatching { DatagramSocket(null).apply { reuseAddress = true; broadcast = true; bind(InetSocketAddress(Siec.PORT)) } }.getOrNull() ?: return
        gniazdo = g
        val b = ByteArray(65535)
        while (dziala) {
            try {
                val p = DatagramPacket(b, b.size); g.receive(p)
                if (p.length > 4 && b[0] == 'V'.code.toByte() && b[1] == 'S'.code.toByte() && b[2] == 'P'.code.toByte() && b[3] == '1'.code.toByte()) { Parowanie.pakiet(b, p.length, p.address); continue }
                val plain = Siec.odszyfruj(b.copyOf(p.length)) ?: continue
                val m = JSONObject(String(Siec.ungzip(plain), Charsets.UTF_8)); val id = m.optString("id")
                if (id.isEmpty() || id == Siec.mojeId || Siec.odlaczone.containsKey(id) || !Siec.swiezy(m)) continue
                val u = Siec.urzadzenia.getOrPut(id) { Siec.Urz(id) }
                val nowy = System.currentTimeMillis() - u.widziany > 50_000
                u.nazwa = m.optString("n", "?"); u.ip = p.address; u.widziany = System.currentTimeMillis(); u.w = m.optInt("w", 1)
                m.optJSONArray("wan")?.let { a -> val l = (0 until minOf(a.length(), 4)).map { a.optString(it) }.filter { it.isNotEmpty() && it.length < 200 }; if (l.isNotEmpty() && l != u.adresy) { u.adresy = l; Siec.zapiszUrzadzenia(this) } }
                m.optString("dom").let { d -> if (d != Siec.dom && Regex("[A-Za-z0-9.-]{3,119}").matches(d)) { Siec.dom = d; Siec.zapiszUrzadzenia(this) } }
                if (nowy) { Siec.zapiszUrzadzenia(this); poZmianie?.invoke() }
            } catch (e: Exception) { if (!dziala) return }
        }
    }

    private fun tcp() {
        val s = runCatching { ServerSocket().apply { reuseAddress = true; bind(InetSocketAddress(Siec.PORT)) } }.getOrNull() ?: return
        serwer = s
        while (dziala) { try { val c = s.accept(); Thread { obsluz(c) }.start() } catch (e: Exception) { if (!dziala) return } }
    }

    // komputer wysyła plik („Skopiuj na moje urządzenia”, strefa „przeciągnij – upuść”) - zapis w Pobrane/Velivo Schowek
    private fun obsluz(c: Socket) {
        c.use {
            try {
                c.tcpNoDelay = true; c.soTimeout = 30_000
                val wej = BufferedInputStream(c.getInputStream()); val wyj = BufferedOutputStream(c.getOutputStream(), 1 shl 16)
                val ses = Siec.uzgodnij(wej, wyj, false)
                val m = Siec.odbierzJson(wej, ses, 16 shl 20)
                if (!Siec.swiezy(m)) return
                when (m.optString("t")) {
                    "ping" -> Siec.wyslijJson(wyj, ses, JSONObject().put("ok", true).put("id", Siec.mojeId))
                    "plik" -> { c.soTimeout = 120_000; przyjmij(m, wej, wyj, ses) }
                    "schowek" -> { Siec.wyslijJson(wyj, ses, JSONObject().put("ok", true)); schowek(m) }
                    else -> Siec.wyslijJson(wyj, ses, JSONObject().put("ok", false))   // wspólne foldery - jeszcze nie na telefonie
                }
            } catch (e: Exception) { }
        }
    }

    private fun przyjmij(m: JSONObject, wej: BufferedInputStream, wyj: BufferedOutputStream, ses: Siec.Sesja) {
        val rel = m.optString("p").replace('\\', '/'); val size = m.optLong("s"); val kto = m.optString("n", "?")
        if (rel.isEmpty() || rel.contains("..") || rel.startsWith("/")) { Siec.wyslijJson(wyj, ses, JSONObject().put("ok", false).put("e", "zła nazwa")); return }
        val wolne = Environment.getExternalStorageDirectory().usableSpace
        if (wolne - size < 500L shl 20) { Siec.wyslijJson(wyj, ses, JSONObject().put("ok", false).put("e", Tekst.t("za mało miejsca w telefonie", "not enough space on the phone"))); return }
        val nazwa = rel.substringAfterLast('/'); val podfolder = rel.substringBeforeLast('/', "").let { if (it.isEmpty()) "" else "/$it" }
        val cv = ContentValues().apply {
            put(MediaStore.Downloads.DISPLAY_NAME, nazwa)
            put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/Velivo Schowek" + podfolder)
            put(MediaStore.Downloads.IS_PENDING, 1)
        }
        val uri = contentResolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, cv) ?: throw IOException("zapis")
        val p = Przesyl(nazwa, kto, size, false); przesyly.add(p); zmiana()
        try {
            contentResolver.openOutputStream(uri)!!.use { o ->
                var ost = 0L
                while (p.zrobione < size) { val ch = Siec.odbierz(wej, ses); o.write(ch); p.zrobione += ch.size; if (System.currentTimeMillis() - ost > 300) { ost = System.currentTimeMillis(); zmiana() } }
            }
            contentResolver.update(uri, ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }, null, null)
            Siec.wyslijJson(wyj, ses, JSONObject().put("ok", true))
            p.uri = uri; p.stan = 1; zmiana(); powiadom("📥 " + Tekst.t("Z ", "From ") + kto + ": " + nazwa, Tekst.t("Zapisano w Pobrane/Velivo Schowek", "Saved in Download/Velivo Schowek"), uri)
        } catch (e: Exception) { runCatching { contentResolver.delete(uri, null, null) }; p.stan = -1; p.opis = e.message ?: ""; zmiana(); throw e }
    }

    // 📋 tekst ze schowka komputera - powiadomienie (stuknięcie kopiuje); Android nie pozwala aplikacji w tle wpisać do schowka
    private fun schowek(m: JSONObject) {
        val tekst = m.optString("x", m.optString("tekst", "")); if (tekst.isEmpty()) return
        val kopiuj = PendingIntent.getActivity(this, tekst.hashCode(), Intent(this, Glowna::class.java).putExtra("kopiuj", tekst), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        getSystemService(NotificationManager::class.java).notify(tekst.hashCode(), Notification.Builder(this, "pliki").setSmallIcon(android.R.drawable.ic_menu_edit)
            .setContentTitle("📋 " + Tekst.t("Schowek z ", "Clipboard from ") + m.optString("n", "?")).setContentText(tekst.take(200)).setContentIntent(kopiuj).setAutoCancel(true).build())
    }
    private fun powiadom(tytul: String, tekst: String, uri: Uri) {
        val otworz = PendingIntent.getActivity(this, uri.hashCode(), Intent(this, Glowna::class.java).putExtra("otworz", uri.toString()).putExtra("nazwa", tytul.substringAfter(": ")), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)   // otwiera Schowek: obraz, tekst, APK - jak stuknięcie na liście
        getSystemService(NotificationManager::class.java).notify(uri.hashCode(), Notification.Builder(this, "pliki").setSmallIcon(android.R.drawable.stat_sys_download_done)
            .setContentTitle(tytul).setContentText(tekst).setContentIntent(otworz).setAutoCancel(true).build())
    }
}
