package pl.velivo.straznik

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.database.ContentObserver
import android.os.Handler
import android.os.HandlerThread
import android.provider.Settings

// 🛡 Pilnowanie w tle, po cichu: nowa aplikacja z ułatwieniami dostępu / administracją / nakładką = ostrzeżenie od razu,
// oryginalność co tydzień (ostrzeżenie tylko, gdy gorzej), lista fałszywych stron raz dziennie.
class Straz : Service() {
    private val watek = HandlerThread("Strażnik").apply { start() }
    private val h = Handler(watek.looper)
    private var obs: ContentObserver? = null

    companion object {
        fun start(ctx: Context) { if (ctx.getSharedPreferences("straznik", Context.MODE_PRIVATE).getBoolean("pilnuj", true)) ctx.startForegroundService(Intent(ctx, Straz::class.java)) }
    }

    override fun onBind(i: Intent?) = null
    override fun onStartCommand(i: Intent?, f: Int, id: Int): Int {
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel("cicho", Tekst.t("Ochrona w tle", "Background protection"), NotificationManager.IMPORTANCE_MIN))
        startForeground(2, Notification.Builder(this, "cicho").setSmallIcon(android.R.drawable.ic_lock_lock).setContentTitle(Tekst.t("Strażnik pilnuje telefonu", "Guard watches the phone"))
            .setContentIntent(PendingIntent.getActivity(this, 0, Intent(this, Glowna::class.java), PendingIntent.FLAG_IMMUTABLE)).build())
        if (obs == null) {
            obs = object : ContentObserver(h) { override fun onChange(s: Boolean) { uprawnienia() } }
            contentResolver.registerContentObserver(Settings.Secure.getUriFor(Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES), false, obs!!)
            h.post { cykl() }
        }
        return START_STICKY
    }

    private val sp get() = getSharedPreferences("straznik", MODE_PRIVATE)

    private fun cykl() {
        uprawnienia()
        val teraz = System.currentTimeMillis()
        if (teraz - sp.getLong("lista-czas", 0) > 24 * 3600_000L) Linki.aktualizuj(this) else if (Linki.ile() == 0) Linki.wczytaj(this)
        if (sp.getBoolean("tydzien", true) && teraz - sp.getLong("orygin-czas", 0) > 7 * 24 * 3600_000L) {
            val w = Oryginalnosc.sprawdz(this); val stary = sp.getInt("orygin-poziom", 0)
            sp.edit().putLong("orygin-czas", teraz).putInt("orygin-poziom", w.poziom.ordinal).apply()
            if (w.poziom.ordinal > stary) Ostrzezenie.powiadom(this, w.naglowek, w.opis, null, null)
        }
        h.postDelayed({ cykl() }, 30 * 60_000L)
    }

    // ostrzega tylko o NOWYCH ryzykach (raz), nie przypomina co pół godziny
    private fun uprawnienia() {
        if (!sp.getBoolean("pilnuj", true)) return
        val r = Uprawnienia.sprawdz(this); val znane = sp.getStringSet("znane", emptySet())!!
        val klucze = r.map { it.pakiet + "|" + it.co }.toSet()
        for (x in r) if (x.pakiet + "|" + x.co !in znane && x.ciezkie) Ostrzezenie.powiadom(this, "⚠ " + x.nazwa, x.co + Tekst.t(" – jeśli tego nie robiłeś, wyłącz w Ustawieniach.", " – if you did not do this, turn it off in Settings."), null, null)
        sp.edit().putStringSet("znane", klucze).apply()
    }

    override fun onDestroy() { obs?.let { contentResolver.unregisterContentObserver(it) }; watek.quitSafely(); super.onDestroy() }
}
