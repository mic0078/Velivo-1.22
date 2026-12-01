package pl.velivo.straznik

import android.Manifest
import android.app.Activity
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.net.VpnService
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.provider.Settings
import android.text.format.DateUtils
import android.view.Gravity
import android.view.View
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast

// 🛡 Velivo Strażnik - ekran wg makiety dokumentacja/makieta-straznik.html: Główna / Szczegóły / Linki / Ustawienia.
class Glowna : Activity() {
    private val ui = Handler(Looper.getMainLooper())
    private lateinit var tresc: LinearLayout; private lateinit var pasek: LinearLayout
    private var zakladka = 0; private var trwa = false
    private var ryzyka: List<Uprawnienia.Ryzyko> = emptyList()
    private val sp get() = getSharedPreferences("straznik", MODE_PRIVATE)
    private val t = Tekst::t
    private val JASNY = Color.parseColor("#E8EEF6"); private val SZARY = Color.parseColor("#A9B7C9")
    private val ZIEL = Color.parseColor("#3DDC97"); private val ZOLT = Color.parseColor("#FFC857"); private val CZER = Color.parseColor("#FF6B6B")

    private fun dp(v: Int) = (v * resources.displayMetrics.density).toInt()
    private fun karta() = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(14), dp(10), dp(14), dp(10))
        background = GradientDrawable().apply { cornerRadius = dp(16).toFloat(); setColor(0x8C0A101C.toInt()) }
        layoutParams = LinearLayout.LayoutParams(-1, -2).apply { bottomMargin = dp(10) } }
    private fun napis(s: String, sp: Float = 15f, k: Int = JASNY, gruby: Boolean = false) = TextView(this).apply { text = s; textSize = sp; setTextColor(k); if (gruby) setTypeface(typeface, Typeface.BOLD) }
    private fun wiersz(kolor: Int, a: String, b: String) = LinearLayout(this).apply {
        setPadding(0, dp(7), 0, dp(7))
        addView(View(context).apply { background = GradientDrawable().apply { shape = GradientDrawable.OVAL; setColor(kolor) }; layoutParams = LinearLayout.LayoutParams(dp(12), dp(12)).apply { topMargin = dp(5); rightMargin = dp(10) } })
        addView(LinearLayout(context).apply { orientation = LinearLayout.VERTICAL; addView(napis(a)); if (b.isNotEmpty()) addView(napis(b, 13f, SZARY)) })
    }
    private fun przycisk(s: String, glowny: Boolean = false, co: () -> Unit) = TextView(this).apply {
        text = s; textSize = 16f; gravity = Gravity.CENTER; setTypeface(typeface, Typeface.BOLD); setPadding(0, dp(13), 0, dp(13))
        setTextColor(if (glowny) Color.parseColor("#062A1A") else Color.WHITE)
        background = GradientDrawable().apply { cornerRadius = dp(12).toFloat(); setColor(if (glowny) ZIEL else 0x26FFFFFF) }
        setOnClickListener { co() }; layoutParams = LinearLayout.LayoutParams(-1, -2).apply { topMargin = dp(8) }
    }
    private fun kolor(p: Oryginalnosc.Poziom) = when (p) { Oryginalnosc.Poziom.OK -> ZIEL; Oryginalnosc.Poziom.UWAGA -> ZOLT; else -> CZER }

    override fun onCreate(b: Bundle?) {
        super.onCreate(b)
        window.statusBarColor = Color.parseColor("#1E3A5F")
        tresc = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(16), dp(16), dp(16), dp(16)) }
        pasek = LinearLayout(this).apply { setBackgroundColor(0xCC0A101C.toInt()) }
        listOf("🏠 " + t("Główna", "Home"), "📋 " + t("Szczegóły", "Details"), "🔗 " + t("Linki", "Links"), "⚙ " + t("Ustawienia", "Settings")).forEachIndexed { i, s ->
            pasek.addView(TextView(this).apply { text = s; textSize = 13f; gravity = Gravity.CENTER; setPadding(0, dp(14), 0, dp(14)); setOnClickListener { zakladka = i; rysuj() }
                layoutParams = LinearLayout.LayoutParams(0, -2, 1f) })
        }
        setContentView(LinearLayout(this).apply { orientation = LinearLayout.VERTICAL
            background = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(Color.parseColor("#1E3A5F"), Color.parseColor("#4B2A6B"), Color.parseColor("#24553F")))
            addView(ScrollView(context).apply { addView(tresc) }, LinearLayout.LayoutParams(-1, 0, 1f)); addView(pasek) })
        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 1)
        Straz.start(this); Ochrona.start(this)
        sprawdz()
    }
    override fun onResume() { super.onResume(); Thread { val r = Uprawnienia.sprawdz(this); ui.post { ryzyka = r; rysuj() } }.start() }
    override fun onDestroy() { ui.removeCallbacksAndMessages(null); super.onDestroy() }

    private fun sprawdz() {
        if (trwa) return; trwa = true; rysuj()
        Thread { val w = runCatching { Oryginalnosc.sprawdz(this) }.getOrNull(); val r = Uprawnienia.sprawdz(this)
            if (w != null) sp.edit().putLong("orygin-czas", w.czas).putInt("orygin-poziom", w.poziom.ordinal).apply()
            ui.post { trwa = false; ryzyka = r; rysuj() } }.start()
    }

    private fun rysuj() {
        for (i in 0 until pasek.childCount) (pasek.getChildAt(i) as TextView).setTextColor(if (i == zakladka) ZIEL else SZARY)
        tresc.removeAllViews()
        when (zakladka) { 0 -> glowna(); 1 -> szczegoly(); 2 -> linki(); else -> ustawienia() }
    }

    private fun glowna() {
        val w = Oryginalnosc.ostatni
        tresc.addView(karta().apply { gravity = Gravity.CENTER_HORIZONTAL; setPadding(dp(14), dp(22), dp(14), dp(22))
            addView(napis(if (trwa) "⏳" else if (w == null) "🛡" else if (w.poziom == Oryginalnosc.Poziom.OK) "🛡" else if (w.poziom == Oryginalnosc.Poziom.UWAGA) "⚠" else "⛔", 46f).apply { gravity = Gravity.CENTER })
            addView(napis(if (trwa) t("Sprawdzam telefon…", "Checking the phone…") else w?.naglowek ?: t("Nie sprawdzono", "Not checked"), 20f, if (w == null || trwa) JASNY else kolor(w.poziom), true).apply { gravity = Gravity.CENTER })
            if (!trwa && w != null) addView(napis(w.opis, 13f, SZARY).apply { gravity = Gravity.CENTER }) })
        tresc.addView(karta().apply {
            w?.punkty?.filter { it.poziom != Oryginalnosc.Poziom.OK }?.take(3)?.forEach { addView(wiersz(kolor(it.poziom), it.tytul, it.opis)) }
            val zle = ryzyka.filter { it.ciezkie }
            addView(if (zle.isEmpty()) wiersz(ZIEL, t("Uprawnienia aplikacji w porządku", "App permissions OK"), t("nikt obcy nie czyta ekranu", "no stranger reads the screen"))
                else wiersz(CZER, t("Niebezpieczne aplikacje: ${zle.size}", "Dangerous apps: ${zle.size}"), zle.joinToString { it.nazwa }))
            val dzis = Ostrzezenie.lista(this@Glowna).count { DateUtils.isToday(it[0].toLongOrNull() ?: 0) }
            addView(if (Ochrona.aktywna) wiersz(ZIEL, t("Ochrona linków włączona", "Link protection on"), t("dziś zablokowane: $dzis", "blocked today: $dzis"))
                else wiersz(ZOLT, t("Ochrona linków wyłączona", "Link protection off"), t("włącz w ⚙ Ustawienia", "turn on in ⚙ Settings")))
        })
        tresc.addView(przycisk("🔍 " + t("Sprawdź teraz", "Check now"), true) { sprawdz() })
        if (!getSystemService(android.os.PowerManager::class.java).isIgnoringBatteryOptimizations(packageName))
            tresc.addView(napis(t("⚠ Telefon może usypiać Strażnika w tle – ⚙ Ustawienia → „Nie usypiaj Strażnika”.", "⚠ The phone may put the Guard to sleep – ⚙ Settings → “Don't put the Guard to sleep”."), 13f, ZOLT).apply { setPadding(0, dp(10), 0, 0) })
    }

    private fun szczegoly() {
        val w = Oryginalnosc.ostatni
        tresc.addView(napis(t("Oryginalność", "Originality"), 13f, SZARY))
        tresc.addView(karta().apply { if (w == null) addView(napis(t("Najpierw „Sprawdź teraz”.", "Tap “Check now” first."))) else w.punkty.forEach { addView(wiersz(kolor(it.poziom), it.tytul, it.opis)) } })
        tresc.addView(napis(t("Uprawnienia aplikacji", "App permissions"), 13f, SZARY))
        tresc.addView(karta().apply {
            if (ryzyka.isEmpty()) addView(wiersz(ZIEL, t("Brak aplikacji spoza Sklepu z groźnymi uprawnieniami", "No non-Store apps with dangerous permissions"), ""))
            for (r in ryzyka) addView(wiersz(if (r.ciezkie) CZER else ZOLT, r.nazwa, r.co).apply { if (r.pakiet.isNotEmpty()) setOnClickListener {
                startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:" + r.pakiet))) } })
            if (ryzyka.any { it.pakiet.isNotEmpty() }) addView(napis(t("Stuknij aplikację, aby ją wyłączyć albo odinstalować.", "Tap an app to turn it off or uninstall it."), 12f, SZARY))
        })
        if (w != null) tresc.addView(przycisk("📋 " + t("Kopiuj raport (do sprzedawcy)", "Copy report (for the seller)")) {
            getSystemService(ClipboardManager::class.java).setPrimaryClip(ClipData.newPlainText("Velivo Strażnik", Oryginalnosc.raport(w)))
            Toast.makeText(this, t("Raport skopiowany", "Report copied"), Toast.LENGTH_SHORT).show() })
    }

    private fun linki() {
        if (Settings.Global.getString(contentResolver, "private_dns_mode") == "hostname")
            tresc.addView(karta().apply { addView(wiersz(ZOLT, t("Ustawiony „Prywatny DNS”", "“Private DNS” is set"), t("Telefon pyta o strony własnym serwerem z pominięciem Strażnika – ochrona linków nie działa. Ustawienia → Sieć → Prywatny DNS → Automatycznie.", "The phone bypasses the Guard – link protection does not work. Settings → Network → Private DNS → Automatic."))) })
        val l = Ostrzezenie.lista(this)
        tresc.addView(napis(t("Ostatnio zablokowane", "Recently blocked"), 13f, SZARY))
        tresc.addView(karta().apply {
            if (l.isEmpty()) addView(napis(t("Nic nie zablokowano.", "Nothing blocked."), 14f, SZARY))
            for (x in l.take(30)) addView(wiersz(CZER, x[1], DateUtils.getRelativeTimeSpanString(x[0].toLongOrNull() ?: 0).toString() + " · " + x[2]))
        })
        val czas = sp.getLong("lista-czas", 0)
        tresc.addView(napis(if (czas == 0L) t("Lista fałszywych stron jeszcze nie pobrana (potrzebny internet).", "Fake-site list not downloaded yet (needs internet).")
            else t("Lista fałszywych stron: ${Linki.ile()} nazw, ", "Fake-site list: ${Linki.ile()} names, ") + DateUtils.getRelativeTimeSpanString(czas), 12f, SZARY))
    }

    private fun przelacznik(s: String, klucz: String, dom: Boolean, co: (Boolean) -> Unit) = Switch(this).apply {
        text = s; textSize = 15f; setTextColor(JASNY); isChecked = sp.getBoolean(klucz, dom); setPadding(0, dp(8), 0, dp(8))
        setOnCheckedChangeListener { _, v -> sp.edit().putBoolean(klucz, v).apply(); co(v) }
    }

    private fun ustawienia() {
        tresc.addView(karta().apply {
            addView(przelacznik(t("Ochrona linków (wszystkie aplikacje)", "Link protection (all apps)"), "linki", false) { v ->
                if (v) { val i = VpnService.prepare(this@Glowna); if (i != null) startActivityForResult(i, 7) else Ochrona.start(this@Glowna) } else Ochrona.stop(this@Glowna) })
            addView(przelacznik(t("Pilnuj uprawnień aplikacji", "Watch app permissions"), "pilnuj", true) { v -> if (v) Straz.start(this@Glowna) else stopService(Intent(this@Glowna, Straz::class.java)) })
            addView(przelacznik(t("Sprawdzaj oryginalność co tydzień", "Check originality weekly"), "tydzien", true) {})
        })
        tresc.addView(napis(t("Ochrona linków działa jak lokalny VPN: widzi tylko nazwy stron w samym telefonie – nie widzi treści, haseł ani wiadomości i niczego nie wysyła. Android pozwala na jeden VPN naraz.", "Link protection works as a local VPN: it only sees site names on the phone – not content, passwords or messages, and sends nothing. Android allows one VPN at a time."), 12f, SZARY))
        val pm = getSystemService(android.os.PowerManager::class.java)
        if (!pm.isIgnoringBatteryOptimizations(packageName)) tresc.addView(przycisk("🔋 " + t("Nie usypiaj Strażnika (ważne na Oppo, Xiaomi, Huawei)", "Don't put the Guard to sleep (important on Oppo, Xiaomi, Huawei)"), true) {
            runCatching { startActivity(Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, Uri.parse("package:$packageName"))) } })
        tresc.addView(przycisk("🔒 " + t("Żeby ochrona była zawsze: VPN → Velivo Strażnik → Zawsze włączony", "To keep it always on: VPN → Velivo Strażnik → Always-on")) { runCatching { startActivity(Intent(Settings.ACTION_VPN_SETTINGS)) } })
    }

    @Deprecated("Activity API")
    override fun onActivityResult(k: Int, w: Int, d: Intent?) {
        super.onActivityResult(k, w, d)
        if (k == 7) { if (w == RESULT_OK) Ochrona.start(this) else { sp.edit().putBoolean("linki", false).apply(); Toast.makeText(this, t("Bez zgody Androida ochrona linków nie działa.", "Link protection needs Android's permission."), Toast.LENGTH_LONG).show() }; ui.postDelayed({ rysuj() }, 500) }
    }
}
