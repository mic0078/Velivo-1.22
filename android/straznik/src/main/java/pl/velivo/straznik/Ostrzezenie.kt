package pl.velivo.straznik

import android.app.Activity
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Bundle
import android.view.Gravity
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast

// ⛔ Jedyne, co Strażnik pokazuje sam: zablokowana strona, nowe niebezpieczne uprawnienie albo kod logowania, o który ktoś mógł prosić za Ciebie. Słowami, z czynnością.
class Ostrzezenie : Activity() {
    companion object {
        private var nr = 100
        fun powiadom(ctx: Context, tytul: String, tekst: String, domena: String?, powod: String?, kod: String? = null, pakiet: String? = null, kto: String? = null) {
            val nm = ctx.getSystemService(NotificationManager::class.java)
            nm.createNotificationChannel(NotificationChannel("ostrzezenia", Tekst.t("Ostrzeżenia", "Warnings"), NotificationManager.IMPORTANCE_HIGH))
            val i = if (domena != null) Intent(ctx, Ostrzezenie::class.java).putExtra("d", domena).putExtra("p", powod) else if (kod != null) Intent(ctx, Ostrzezenie::class.java).putExtra("k", kod).putExtra("a", pakiet).putExtra("o", kto) else Intent(ctx, Glowna::class.java)
            val pi = PendingIntent.getActivity(ctx, nr, i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
            nm.notify(nr++, Notification.Builder(ctx, "ostrzezenia").setSmallIcon(android.R.drawable.stat_sys_warning).setContentTitle(tytul).setContentText(tekst)
                .setStyle(Notification.BigTextStyle().bigText(tekst)).setContentIntent(pi).setAutoCancel(true).setVisibility(Notification.VISIBILITY_PUBLIC).build())
        }
        // ostatnie 50 zablokowanych (czas|nazwa|powód) - tylko zablokowane, zwykłe strony nie są nigdzie zapisywane
        fun zapisz(ctx: Context, d: String, p: String) {
            val sp = ctx.getSharedPreferences("straznik", Context.MODE_PRIVATE)
            synchronized(this) { val l = (sp.getString("blokady", "") ?: "").lines().filter { it.isNotBlank() }.take(49)
                sp.edit().putString("blokady", (listOf("${System.currentTimeMillis()}|$d|$p") + l).joinToString("\n")).apply() }
        }
        fun lista(ctx: Context) = (ctx.getSharedPreferences("straznik", Context.MODE_PRIVATE).getString("blokady", "") ?: "").lines().filter { it.isNotBlank() }.map { it.split('|', limit = 3) }.filter { it.size == 3 }
    }

    override fun onNewIntent(i: Intent) { super.onNewIntent(i); setIntent(i); rysuj() }
    override fun onCreate(b: Bundle?) { super.onCreate(b); rysuj() }
    private fun rysuj() {
        val kod = intent.getStringExtra("k")?.let { n -> KodyReguly.Rodzaj.entries.firstOrNull { it.name == n } }; val d = intent.getStringExtra("d") ?: if (kod == null) { finish(); return } else ""; val p = intent.getStringExtra("p") ?: ""
        fun dp(v: Int) = (v * resources.displayMetrics.density).toInt()
        val t = Tekst::t
        window.statusBarColor = Color.parseColor("#1E3A5F")
        val kol = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; gravity = Gravity.CENTER; setPadding(dp(24), dp(24), dp(24), dp(24))
            background = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(Color.parseColor("#1E3A5F"), Color.parseColor("#4B2A6B"), Color.parseColor("#24553F"))) }
        fun napis(s: String, sp: Float, k: Int) = TextView(this).apply { text = s; textSize = sp; setTextColor(k); gravity = Gravity.CENTER; setPadding(0, dp(6), 0, dp(6)) }
        fun przycisk(s: String, kolor: Int, tk: Int, co: () -> Unit) = TextView(this).apply { text = s; textSize = 17f; setTextColor(tk); gravity = Gravity.CENTER; setPadding(0, dp(14), 0, dp(14))
            background = GradientDrawable().apply { cornerRadius = dp(12).toFloat(); setColor(kolor) }; setOnClickListener { co() }
            layoutParams = LinearLayout.LayoutParams(-1, -2).apply { topMargin = dp(12) } }
        if (kod != null) {
            val (tytul, opis) = KodyReguly.opis(kod)
            kol.addView(napis("🔐", 54f, Color.WHITE)); kol.addView(napis(tytul, 22f, Color.parseColor("#FFC857"))); intent.getStringExtra("o")?.let { kol.addView(napis(it, 19f, Color.WHITE)) }; kol.addView(napis(opis, 16f, Color.parseColor("#E8EEF6")))
            kol.addView(napis(if (kod == KodyReguly.Rodzaj.KOD) t("Jeśli to Twoje logowanie, wszystko jest w porządku.", "If this is your own sign-in, everything is fine.")
                else if (kod == KodyReguly.Rodzaj.PROSBA) t("Powiadomienie usunięte. Wiadomość została w aplikacji: otwórz rozmowę, zgłoś ją i zablokuj nadawcę.", "Notification removed. The message is still in the app: open the chat, report it and block the sender.")
                else t("Sprawdź w WhatsApp:\nUstawienia → Połączone urządzenia: wyloguj obce.\nUstawienia → Konto → Weryfikacja dwuetapowa: ustaw PIN.", "Check in WhatsApp:\nSettings → Linked devices: sign out any you do not know.\nSettings → Account → Two-step verification: set a PIN."), 15f, Color.parseColor("#A9B7C9")))
            kol.addView(przycisk(t("Rozumiem", "Got it"), Color.parseColor("#3DDC97"), Color.parseColor("#062A1A")) { finish() })
            val cel = (if (kod == KodyReguly.Rodzaj.PROSBA) listOfNotNull(intent.getStringExtra("a")) else listOf("com.whatsapp", "com.whatsapp.w4b")).firstNotNullOfOrNull { packageManager.getLaunchIntentForPackage(it) }
            if (kod != KodyReguly.Rodzaj.KOD && cel != null) kol.addView(przycisk(if (kod == KodyReguly.Rodzaj.PROSBA) t("Otwórz aplikację", "Open the app") else t("Otwórz WhatsApp", "Open WhatsApp"), 0x26FFFFFF, Color.WHITE) { startActivity(cel); finish() })
            setContentView(ScrollView(this).apply { isFillViewport = true; addView(kol) }); return
        }
        kol.addView(napis("⛔", 54f, Color.WHITE))
        kol.addView(napis(t("Zablokowałem stronę", "I blocked a site"), 22f, Color.parseColor("#FF6B6B")))
        kol.addView(napis("$d\n$p", 16f, Color.parseColor("#E8EEF6")))
        kol.addView(napis(t("Telefon jest bezpieczny. Nic nie pobieraj, nic nie instaluj i nie dzwoń pod numery z tej strony.", "Your phone is safe. Do not download, install or call numbers from this site."), 15f, Color.parseColor("#A9B7C9")))
        kol.addView(przycisk(t("Rozumiem, wróć", "Got it, go back"), Color.parseColor("#3DDC97"), Color.parseColor("#062A1A")) { finish() })
        kol.addView(przycisk(t("Otwórz mimo to (10 minut)", "Open anyway (10 minutes)"), 0x26FFFFFF, Color.WHITE) {
            Linki.zezwol(d); Toast.makeText(this, t("Odblokowane na 10 minut – otwórz link jeszcze raz.", "Unblocked for 10 minutes – open the link again."), Toast.LENGTH_LONG).show(); finish() })
        setContentView(kol)
    }
}
