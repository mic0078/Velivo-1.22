package pl.velivo.straznik

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.net.VpnService
import android.os.Build
import android.os.ParcelFileDescriptor
import java.io.FileInputStream
import java.io.FileOutputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.Inet4Address
import java.net.InetAddress
import java.util.concurrent.Executors

// 🔗 Ochrona linków we wszystkich aplikacjach: lokalny „VPN”, przez który idą tylko pytania o nazwy stron (DNS, adres 10.111.0.2).
// Reszta ruchu idzie zwykłą drogą. Fałszywa strona dostaje odpowiedź „nie istnieje”, a telefon pokazuje ostrzeżenie (najwyżej raz na minutę
// dla tej samej strony). Zwykłe strony - pytanie idzie do DNS sieci, w której jest telefon. Nic nie jest zapisywane poza zablokowanymi.
class Ochrona : VpnService() {
    private var tun: ParcelFileDescriptor? = null
    @Volatile private var dziala = false
    private val pula = Executors.newFixedThreadPool(8)
    private val ostatnie = HashMap<String, Long>()

    companion object {
        fun wlaczona(ctx: Context) = ctx.getSharedPreferences("straznik", Context.MODE_PRIVATE).getBoolean("linki", false)
        fun start(ctx: Context) { if (wlaczona(ctx) && !Vpn.wlaczony(ctx) && prepare(ctx) == null) ctx.startForegroundService(Intent(ctx, Ochrona::class.java)) }   // włączony VPN Strażnika zastępuje filtr (jeden VPN naraz)
        fun stop(ctx: Context) { if (aktywna) runCatching { ctx.startService(Intent(ctx, Ochrona::class.java).setAction("stop")) } }   // tylko działający - bez uruchamiania usługi w tle (Android 8+ odmawia)
        @Volatile var aktywna = false
        @Volatile var inst: Ochrona? = null   // działający filtr - Vpn pyta go o „Zawsze włączony” i blokadę Androida
    }

    override fun onStartCommand(i: Intent?, f: Int, id: Int): Int {
        if (i?.action == "stop") { zamknij(); stopSelf(); return START_NOT_STICKY }
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel("cicho", Tekst.t("Ochrona w tle", "Background protection"), NotificationManager.IMPORTANCE_MIN))
        startForeground(1, Notification.Builder(this, "cicho").setSmallIcon(android.R.drawable.ic_lock_lock).setContentTitle(Tekst.t("Strażnik chroni linki", "Guard protects links"))
            .setContentIntent(PendingIntent.getActivity(this, 0, Intent(this, Glowna::class.java), PendingIntent.FLAG_IMMUTABLE)).build())
        if (tun == null) uruchom()
        return START_STICKY
    }

    private fun uruchom() {
        if (Linki.ile() == 0) Linki.wczytaj(this)
        val b = Builder().setSession("Velivo Strażnik").addAddress("10.111.0.1", 32).addDnsServer("10.111.0.2").addRoute("10.111.0.2", 32).setBlocking(true)
        if (Build.VERSION.SDK_INT >= 29) b.setMetered(false)
        tun = b.establish() ?: return
        dziala = true; aktywna = true; inst = this
        Thread({ petla() }, "Strażnik DNS").start()
    }

    // DNS sieci, w której telefon jest naprawdę (nie nasz); zapasowo Quad9 (też odcina złośliwe strony)
    private fun dnsSieci(): InetAddress {
        val cm = getSystemService(ConnectivityManager::class.java)
        for (n in cm.allNetworks) {
            val c = cm.getNetworkCapabilities(n) ?: continue
            if (c.hasTransport(NetworkCapabilities.TRANSPORT_VPN) || !c.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)) continue
            cm.getLinkProperties(n)?.dnsServers?.firstOrNull { it is Inet4Address }?.let { return it }
        }
        return InetAddress.getByName("9.9.9.9")
    }

    private fun petla() {
        val fd = tun ?: return
        val we = FileInputStream(fd.fileDescriptor); val wy = FileOutputStream(fd.fileDescriptor)
        val buf = ByteArray(32767)
        while (dziala) {
            val n = try { we.read(buf) } catch (e: Exception) { break }
            if (n < 28) continue
            val pkt = buf.copyOf(n)
            if (pkt[0].toInt() shr 4 != 4 || pkt[9].toInt() != 17) continue   // tylko IPv4 UDP
            val ihl = (pkt[0].toInt() and 15) * 4
            if (((pkt[ihl + 2].toInt() and 255) shl 8 or (pkt[ihl + 3].toInt() and 255)) != 53) continue
            pula.execute { runCatching { obsluz(pkt, ihl, wy) } }
        }
    }

    private fun obsluz(pkt: ByteArray, ihl: Int, wy: FileOutputStream) {
        val q = pkt.copyOfRange(ihl + 8, pkt.size)
        if (q.size < 17) return
        var p = 12; val sb = StringBuilder()
        while (p < q.size) { val l = q[p].toInt() and 255; if (l == 0) { p++; break }; if (l >= 64) return; if (sb.isNotEmpty()) sb.append('.'); sb.append(String(q, p + 1, l, Charsets.US_ASCII)); p += l + 1 }
        val nazwa = sb.toString(); val koniecPytania = p + 4
        val powod = Linki.ocen(nazwa)
        val odp = if (powod != null) {
            ostrzez(nazwa, powod)
            q.copyOf(koniecPytania).also { it[2] = (0x80 or (q[2].toInt() and 1)).toByte(); it[3] = 0x83.toByte(); for (k in 6..11) it[k] = 0 }   // „nie istnieje” (NXDOMAIN)
        } else {
            DatagramSocket().use { s -> protect(s); s.soTimeout = 5000
                s.send(DatagramPacket(q, q.size, dnsSieci(), 53))
                val r = ByteArray(4096); val dp = DatagramPacket(r, r.size); s.receive(dp); r.copyOf(dp.length) }
        }
        val dl = 28 + odp.size; val o = ByteArray(dl)
        o[0] = 0x45; o[2] = (dl shr 8).toByte(); o[3] = dl.toByte(); o[8] = 64; o[9] = 17
        System.arraycopy(pkt, 16, o, 12, 4); System.arraycopy(pkt, 12, o, 16, 4)   // odpowiedź: adresy zamienione
        var sum = 0; for (k in 0 until 20 step 2) sum += (o[k].toInt() and 255 shl 8) or (o[k + 1].toInt() and 255)
        while (sum shr 16 != 0) sum = (sum and 0xffff) + (sum shr 16); sum = sum.inv() and 0xffff
        o[10] = (sum shr 8).toByte(); o[11] = sum.toByte()
        o[20] = pkt[ihl + 2]; o[21] = pkt[ihl + 3]; o[22] = pkt[ihl]; o[23] = pkt[ihl + 1]   // porty zamienione
        val ul = 8 + odp.size; o[24] = (ul shr 8).toByte(); o[25] = ul.toByte()            // suma kontrolna UDP 0 = brak (dozwolone w IPv4)
        System.arraycopy(odp, 0, o, 28, odp.size)
        synchronized(wy) { wy.write(o) }
    }

    private fun ostrzez(nazwa: String, powod: String) {
        val teraz = System.currentTimeMillis()
        synchronized(ostatnie) { if (teraz - (ostatnie[nazwa] ?: 0) < 60_000) return; ostatnie[nazwa] = teraz }
        Ostrzezenie.zapisz(this, nazwa, powod)
        Ostrzezenie.powiadom(this, Tekst.t("Zablokowałem fałszywą stronę", "Blocked a fake site"), "$nazwa – $powod", nazwa, powod)
    }

    private fun zamknij() { dziala = false; aktywna = false; inst = null; runCatching { tun?.close() }; tun = null }
    override fun onRevoke() { zamknij(); stopSelf() }
    override fun onDestroy() { zamknij(); pula.shutdownNow(); super.onDestroy() }
}
