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
import android.widget.EditText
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
        listOf("🏠 " + t("Główna", "Home"), "📋 " + t("Szczegóły", "Details"), "🔗 " + t("Linki", "Links"), "🌍 VPN", "⚙ " + t("Ustawienia", "Settings")).forEachIndexed { i, s ->
            pasek.addView(TextView(this).apply { text = s; textSize = 12f; gravity = Gravity.CENTER; setPadding(0, dp(14), 0, dp(14)); setOnClickListener { zakladka = i; rysuj() }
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
        when (zakladka) { 0 -> glowna(); 1 -> szczegoly(); 2 -> linki(); 3 -> vpn(); else -> ustawienia() }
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
            if (Vpn.dziala) addView(wiersz(ZIEL, t("VPN włączony – ", "VPN on – ") + Vpn.aktywna(this@Glowna), if (Ochrona.wlaczona(this@Glowna)) t("strony sprawdza DNS Quad9 w tunelu", "sites checked by Quad9 DNS in the tunnel") else ""))
            else addView(if (Ochrona.aktywna) wiersz(ZIEL, t("Ochrona linków włączona", "Link protection on"), t("dziś zablokowane: $dzis", "blocked today: $dzis"))
                else wiersz(ZOLT, t("Ochrona linków wyłączona", "Link protection off"), t("włącz w ⚙ Ustawienia", "turn on in ⚙ Settings")))
            addView(if (Kody.wlaczone(this@Glowna)) wiersz(ZIEL, t("Kody logowania pilnowane", "Sign-in codes watched"), t("ostrzegę, gdy przyjdzie kod, o który nie prosisz", "I will warn you about codes you did not ask for"))
                else wiersz(ZOLT, t("Kody logowania bez ochrony", "Sign-in codes not watched"), t("włącz w ⚙ Ustawienia", "turn on in ⚙ Settings")))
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

    // ---------- 🌍 VPN (wg makiety: stan, adres, lokalizacja z krajami Mullvad, prędkość i MTU, Kill Switch Androida) ----------
    private var vpnInfo = ""; private var praca = false; private var czekaVpn: (() -> String)? = null
    private var kraje: List<Vpn.Kraj> = emptyList(); private var krajeWczytane = false; private var wybranyKraj: Vpn.Kraj? = null
    private var adresy: Pair<Pair<String, String>, Pair<String, String>>? = null; private var adresyDla: Boolean? = null
    private val krajeBox by lazy { LinearLayout(this).apply { orientation = LinearLayout.VERTICAL } }
    private val szukaj by lazy { EditText(this).apply { hint = t("Szukaj kraju albo miasta…", "Search a country or city…"); setSingleLine(); textSize = 15f; setTextColor(JASNY); setHintTextColor(SZARY)
        background = GradientDrawable().apply { cornerRadius = dp(10).toFloat(); setColor(0xB30A101C.toInt()); setStroke(dp(1), 0x33FFFFFF) }; setPadding(dp(10), dp(9), dp(10), dp(9))
        addTextChangedListener(object : android.text.TextWatcher { override fun afterTextChanged(e: android.text.Editable?) { wybranyKraj = null; rysujKraje() }
            override fun beforeTextChanged(a: CharSequence?, b: Int, c: Int, d: Int) {}; override fun onTextChanged(a: CharSequence?, b: Int, c: Int, d: Int) {} }) } }

    private fun wTle(co: () -> String) {
        if (praca) return; praca = true; vpnInfo = "⏳ " + t("Chwileczkę…", "One moment…"); rysuj()
        Thread { val w = runCatching(co).getOrElse { "❌ " + (it.message ?: "") }; ui.post { praca = false; vpnInfo = w; adresyDla = null; rysuj() } }.start()
    }
    // zgoda Androida na VPN (raz) - potem czynność w tle
    private fun zVpn(co: () -> String) { val i = VpnService.prepare(this); if (i != null) { czekaVpn = co; startActivityForResult(i, 8) } else wTle(co) }
    private fun chip(s: String, wybrany: Boolean, co: () -> Unit) = TextView(this).apply {
        text = s; textSize = 14f; setTextColor(JASNY); gravity = Gravity.CENTER; setPadding(dp(12), dp(9), dp(12), dp(9)); setOnClickListener { co() }
        background = GradientDrawable().apply { cornerRadius = dp(10).toFloat(); setColor(if (wybrany) 0x383DDC97 else 0x14FFFFFF); if (wybrany) setStroke(dp(1), ZIEL) }
    }
    private fun rzad(n: Int, el: List<View>) = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL
        el.chunked(n).forEach { r -> addView(LinearLayout(context).apply { r.forEach { v -> addView(v, LinearLayout.LayoutParams(0, -2, 1f).apply { setMargins(0, 0, dp(6), dp(6)) }) }
            repeat(n - r.size) { addView(View(context), LinearLayout.LayoutParams(0, 0, 1f)) } }) } }
    private fun kafel(tytul: String, wartosc: String, maly: String) = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(10), dp(8), dp(10), dp(8))
        background = GradientDrawable().apply { cornerRadius = dp(10).toFloat(); setColor(0x0FFFFFFF) }
        addView(napis(tytul, 11f, SZARY)); addView(napis(wartosc, 17f, JASNY, true)); addView(napis(maly, 11f, SZARY)) }

    private fun vpn() {
        val c = this; val akt = Vpn.aktywna(c); val wl = Vpn.dziala
        if (adresyDla != wl) { adresyDla = wl; Thread { val a = Vpn.adres(); ui.post {
            if (!wl && a.first != "–") sp.edit().putString("ip-dom", a.first).putString("ip-dom-g", a.second).apply()
            adresy = (if (wl) a else "–" to t("VPN wyłączony", "VPN off")) to (sp.getString("ip-dom", "–")!! to (sp.getString("ip-dom-g", "").orEmpty() + if (wl) t(" · ostatnio bez VPN", " · last seen without VPN") else "")); if (zakladka == 3) rysuj() } }.start() }
        // 1. stan
        tresc.addView(karta().apply { gravity = Gravity.CENTER_HORIZONTAL; setPadding(dp(14), dp(16), dp(14), dp(14))
            addView(napis(if (wl) "🛡" else "⚪", 40f).apply { gravity = Gravity.CENTER })
            addView(napis(if (wl) t("VPN włączony", "VPN on") else t("VPN wyłączony", "VPN off"), 20f, if (wl) ZIEL else JASNY, true).apply { gravity = Gravity.CENTER })
            addView(napis(if (wl) "$akt · " + t("cały ruch telefonu ukryty", "all phone traffic hidden") else if (akt.isEmpty()) t("wybierz lokalizację niżej", "pick a location below") else akt, 13f, SZARY).apply { gravity = Gravity.CENTER })
            addView(przycisk(if (wl) t("Wyłącz VPN", "Turn VPN off") else t("Włącz VPN", "Turn VPN on"), !wl) {
                if (!wl) zVpn { Vpn.wlacz(c) }
                else if (Vpn.blokada() == true) android.app.AlertDialog.Builder(c).setMessage(t("W Androidzie włączone jest „Blokuj połączenia bez VPN” – po wyłączeniu VPN internet stanie, dopóki go nie włączysz albo nie wyłączysz blokady.", "“Block connections without VPN” is on – the internet will stop until you turn the VPN back on or turn the block off."))
                    .setPositiveButton(t("Wyłącz", "Turn off")) { _, _ -> wTle { Vpn.wylacz(c) } }.setNegativeButton(t("Anuluj", "Cancel"), null).show()
                else wTle { Vpn.wylacz(c) } })
            if (vpnInfo.isNotEmpty()) addView(napis(vpnInfo, 13f, if (vpnInfo.startsWith("❌")) CZER else ZOLT).apply { setPadding(0, dp(8), 0, 0); gravity = Gravity.CENTER })
        })
        // 2. adres
        tresc.addView(karta().apply { addView(napis(t("Adres w internecie", "Address on the internet"), 13f, SZARY))
            val a = adresy; addView(rzad(2, listOf(kafel(t("Przez VPN", "Through VPN"), a?.first?.first ?: "…", a?.first?.second ?: ""), kafel(t("Prawdziwy", "Real"), a?.second?.first ?: "…", a?.second?.second ?: "")))) })
        // 3. lokalizacja
        tresc.addView(karta().apply { addView(napis(t("Lokalizacja", "Location"), 13f, SZARY))
            addView(LinearLayout(c).apply { orientation = LinearLayout.VERTICAL; for (n in Vpn.lokalizacje(c)) addView(chip(n, n == akt) {
                sp.edit().putString("vpn-akt", n).apply(); zVpn { Vpn.wlacz(c) } }.apply {
                setOnLongClickListener { android.app.AlertDialog.Builder(c).setMessage(t("Usunąć lokalizację „$n”?", "Delete location “$n”?")).setPositiveButton(t("Usuń", "Delete")) { _, _ -> Vpn.usun(c, n); rysuj() }.setNegativeButton(t("Anuluj", "Cancel"), null).show(); true } },
                LinearLayout.LayoutParams(-2, -2).apply { bottomMargin = dp(6) }) })
            addView(przycisk("✨ " + t("Darmowy WARP (najbliższy kraj)", "Free WARP (nearest country)")) { zVpn { val w = Vpn.utworzWarp(c); if (w.startsWith("✅")) Vpn.wlacz(c) else w } })
            if (!Vpn.maKonto(c)) {
                addView(napis(t("Wybór kraju i miasta daje Mullvad (płatny VPN na WireGuard, ok. 5 € miesięcznie). Wpisz numer konta (16 cyfr, mullvad.net → Konto) – telefon zajmie jedno z 5 urządzeń.", "Countries and cities come from Mullvad (paid WireGuard VPN). Enter the 16-digit account number."), 12f, SZARY).apply { setPadding(0, dp(10), 0, dp(6)) })
                val pole = EditText(c).apply { hint = t("numer konta Mullvad", "Mullvad account number"); inputType = android.text.InputType.TYPE_CLASS_NUMBER; textSize = 15f; setTextColor(JASNY); setHintTextColor(SZARY)
                    background = GradientDrawable().apply { cornerRadius = dp(10).toFloat(); setColor(0xB30A101C.toInt()); setStroke(dp(1), 0x33FFFFFF) }; setPadding(dp(10), dp(9), dp(10), dp(9)) }
                addView(pole); addView(przycisk("💾 " + t("Zapisz konto Mullvad", "Save Mullvad account")) { val k = pole.text.toString(); wTle { Vpn.zaloguj(c, k).also { if (Vpn.maKonto(c)) { kraje = Vpn.kraje(c); krajeWczytane = true } } } })
            } else {
                (szukaj.parent as? android.view.ViewGroup)?.removeView(szukaj); (krajeBox.parent as? android.view.ViewGroup)?.removeView(krajeBox)
                addView(szukaj, LinearLayout.LayoutParams(-1, -2).apply { topMargin = dp(10); bottomMargin = dp(8) }); addView(krajeBox)
                if (!krajeWczytane) { krajeWczytane = true; Thread { val k = Vpn.kraje(c); ui.post { kraje = k; rysujKraje() } }.start() }
                rysujKraje()
                addView(napis(t("Wyloguj konto Mullvad", "Sign out of Mullvad"), 12f, SZARY).apply { setPadding(0, dp(8), 0, 0); setOnClickListener {
                    android.app.AlertDialog.Builder(c).setMessage(t("Usunąć numer konta i klucz z telefonu? Urządzenie zostaje na koncie – usuniesz je na mullvad.net.", "Remove the account number and key from the phone?"))
                        .setPositiveButton(t("Wyloguj", "Sign out")) { _, _ -> Vpn.wyloguj(c); rysuj() }.setNegativeButton(t("Anuluj", "Cancel"), null).show() } })
            }
        })
        // 4. prędkość i MTU
        tresc.addView(karta().apply { addView(napis(t("Prędkość", "Speed"), 13f, SZARY))
            addView(rzad(2, listOf(kafel(t("Przez VPN", "Through VPN"), sp.getString("p-vpn", "–")!!, sp.getString("p-vpn-o", "")!!), kafel(t("Bez VPN", "Without VPN"), sp.getString("p-dom", "–")!!, sp.getString("p-dom-o", "")!!))))
            addView(przycisk("🚀 " + t("Zmierz prędkość", "Measure speed")) { val v = Vpn.dziala; wTle { val (m, o) = Vpn.pomiar()
                sp.edit().putString(if (v) "p-vpn" else "p-dom", m).putString(if (v) "p-vpn-o" else "p-dom-o", o).apply()
                if (v) t("Zmierzone przez VPN. Bez VPN – wyłącz VPN i zmierz, żeby porównać.", "Measured through the VPN. Turn it off and measure to compare.") else t("Zmierzone bez VPN.", "Measured without VPN.") } })
            if (akt.isNotEmpty() && akt in Vpn.lokalizacje(c)) { val m = Vpn.mtu(c, akt)
                addView(napis("MTU – " + t("większe = szybciej, mniejsze = pewniej w słabych sieciach", "bigger = faster, smaller = safer on weak networks"), 12f, SZARY).apply { setPadding(0, dp(10), 0, dp(6)) })
                addView(rzad(4, listOf(1280, 1380, 1420, null).map { w -> chip(w?.toString() ?: "auto", w == m) { if (w != Vpn.mtu(c, akt)) wTle { Vpn.ustawMtu(c, akt, w) } } })) }
        })
        // 5. Kill Switch
        tresc.addView(karta().apply { addView(napis(t("Kill Switch (robi go Android)", "Kill Switch (done by Android)"), 13f, SZARY))
            val z = Vpn.zawsze(); val b = Vpn.blokada()
            addView(wiersz(if (z == null) SZARY else if (z) ZIEL else ZOLT, t("Zawsze włączony VPN: ", "Always-on VPN: ") + (if (z == null) "–" else if (z) t("tak", "yes") else t("nie", "no")), if (z == true) t("VPN wraca sam po restarcie telefonu i zamknięciu aplikacji", "the VPN comes back by itself after restarts") else if (z == false) t("włącz – VPN wróci sam po restarcie telefonu", "turn on – the VPN comes back after restarts") else ""))
            // „Blokuj połączenia bez VPN” Android odcina też sieć domową (trasy poza tunelem) - Pilot, Schowek, synchronizacja, drukarka milkną; ograniczenie Androida, tak samo w WireGuard i Mullvad
            addView(wiersz(if (b == null) SZARY else if (b) ZOLT else ZIEL, t("Blokuj połączenia bez VPN: ", "Block connections without VPN: ") + (if (b == null) "–" else if (b) t("tak", "yes") else t("nie (zalecane)", "no (recommended)")),
                if (b == true) t("Android odcina wtedy też sieć domową – Pilot, Schowek, synchronizacja z komputerem i drukarka nie działają. Wyłącz tę opcję.", "Android then also cuts the home network – Pilot, Clipboard, sync and printer stop. Turn it off.")
                else if (b == null) "" else t("Bez niej sieć domowa działa. Zerwanie połączenia z serwerem VPN i tak nie odsłania adresu – ruch zostaje w tunelu, a „Zawsze włączony” sam przywraca VPN.", "The home network works. A dropped VPN server does not leak – traffic stays in the tunnel and Always-on restores the VPN.")))
            if (z == null || b == null) addView(napis(if (Build.VERSION.SDK_INT < 29) t("Ten Android nie podaje aplikacjom tego stanu – sprawdź w ustawieniach.", "This Android does not tell apps – check in settings.") else t("Android podaje ten stan tylko działającej ochronie – włącz VPN albo ochronę linków, a pokaże się tutaj.", "Android tells only a running VPN – turn the VPN or link protection on."), 12f, SZARY))
            addView(przycisk(t("Otwórz ustawienia VPN Androida", "Open Android VPN settings"), true) { runCatching { startActivity(Intent(Settings.ACTION_VPN_SETTINGS)) } })
        })
        tresc.addView(napis(t("Ochrona linków przy włączonym VPN: nazwy stron sprawdza DNS Quad9 (blokuje złośliwe strony) w tunelu – listy Strażnika (CERT Polska, URLhaus) działają, gdy VPN jest wyłączony.", "Link protection with the VPN on: Quad9 DNS in the tunnel blocks malicious sites – the Guard's lists work when the VPN is off."), 12f, SZARY))
    }

    private fun rysujKraje() {
        krajeBox.removeAllViews(); val c = this
        if (kraje.isEmpty()) { krajeBox.addView(napis(if (krajeWczytane) t("Pobieram listę krajów…", "Loading countries…") else "", 12f, SZARY)); return }
        val f = szukaj.text.toString().trim()
        val k0 = wybranyKraj
        if (k0 != null) {
            krajeBox.addView(napis("📍 " + k0.nazwa + " – " + t("miasto:", "city:"), 13f, SZARY).apply { setPadding(0, 0, 0, dp(6)) })
            krajeBox.addView(rzad(2, k0.miasta.map { m -> chip(m.nazwa, false) { zVpn { Vpn.polacz(c, k0, m) } } }))
            krajeBox.addView(napis("← " + t("wszystkie kraje", "all countries"), 13f, ZIEL).apply { setPadding(0, dp(6), 0, 0); setOnClickListener { wybranyKraj = null; rysujKraje() } })
            return
        }
        val l = kraje.filter { f.isEmpty() || it.nazwa.contains(f, true) || it.miasta.any { m -> m.nazwa.contains(f, true) } }
        krajeBox.addView(rzad(2, l.map { k -> chip(k.kod.uppercase() + "  " + k.nazwa, Vpn.aktywna(c).startsWith("Mullvad – ${k.nazwa},")) {
            if (k.miasta.size == 1) zVpn { Vpn.polacz(c, k, k.miasta[0]) } else { wybranyKraj = k; rysujKraje() } } }))
    }

    private fun przelacznik(s: String, klucz: String, dom: Boolean, co: (Boolean) -> Unit) = Switch(this).apply {
        text = s; textSize = 15f; setTextColor(JASNY); isChecked = sp.getBoolean(klucz, dom); setPadding(0, dp(8), 0, dp(8))
        setOnCheckedChangeListener { _, v -> sp.edit().putBoolean(klucz, v).apply(); co(v) }
    }

    private fun ustawienia() {
        tresc.addView(karta().apply {
            addView(przelacznik(t("Ochrona linków (wszystkie aplikacje)", "Link protection (all apps)"), "linki", false) { v ->
                if (Vpn.wlaczony(this@Glowna)) Thread { Vpn.wlacz(this@Glowna) }.start()   // włączony VPN: tunel od nowa z DNS Quad9 albo DNS dostawcy
                else if (v) { val i = VpnService.prepare(this@Glowna); if (i != null) startActivityForResult(i, 7) else Ochrona.start(this@Glowna) } else Ochrona.stop(this@Glowna) })
            addView(przelacznik(t("Pilnuj uprawnień aplikacji", "Watch app permissions"), "pilnuj", true) { v -> if (v) Straz.start(this@Glowna) else stopService(Intent(this@Glowna, Straz::class.java)) })
            addView(przelacznik(t("Sprawdzaj oryginalność co tydzień", "Check originality weekly"), "tydzien", true) {})
        })
        tresc.addView(napis(t("Ochrona linków działa jak lokalny VPN: widzi tylko nazwy stron w samym telefonie – nie widzi treści, haseł ani wiadomości i niczego nie wysyła. Android pozwala na jeden VPN naraz.", "Link protection works as a local VPN: it only sees site names on the phone – not content, passwords or messages, and sends nothing. Android allows one VPN at a time."), 12f, SZARY))
        // stan prosto z Androida; włącza i wyłącza go tylko użytkownik, w ustawieniach systemu
        val kody = Kody.wlaczone(this)
        tresc.addView(karta().apply {
            addView(wiersz(if (kody) ZIEL else ZOLT, if (kody) t("Pilnuję kodów logowania", "Watching sign-in codes") else t("Kody logowania bez ochrony", "Sign-in codes not watched"),
                t("Gdy ktoś w wiadomości prosi Cię o kod, od razu usuwam to powiadomienie i mówię, kto pisał. Ostrzegam też, gdy przychodzi kod do WhatsApp i gdy inny kod przychodzi przy zgaszonym ekranie. Powiadomienia sprawdzam tylko w telefonie – nic nie zapisuję ani nie wysyłam.", "When a message asks you for a code, I remove that notification at once and tell you who wrote. I also warn you when a WhatsApp code arrives, and when another code arrives while the screen is off. Notifications are checked only on the phone – nothing is saved or sent.")))
            addView(przycisk("🔐 " + if (kody) t("Zmień w ustawieniach Androida", "Change in Android settings") else t("Włącz pilnowanie kodów", "Watch my codes"), !kody) {
                if (runCatching { startActivity(Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS)) }.isFailure) Toast.makeText(this@Glowna, t("Otwórz Ustawienia telefonu i wpisz: dostęp do powiadomień", "Open phone Settings and search: notification access"), Toast.LENGTH_LONG).show() })
            if (!kody && Build.VERSION.SDK_INT >= 33) { addView(napis(t("Na liście wybierz Velivo Strażnik i zezwól. Gdy przełącznik jest szary: otwórz „Informacje o aplikacji”, trzy kropki u góry → „Zezwól na ustawienia z ograniczeniami” i spróbuj jeszcze raz.", "Pick Velivo Strażnik on the list and allow it. If the switch is grey: open “App info”, three dots at the top → “Allow restricted settings”, then try again."), 13f, SZARY).apply { setPadding(0, dp(8), 0, 0) })
                addView(przycisk(t("Informacje o aplikacji", "App info")) { runCatching { startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName"))) } }) }
        })
        val pm = getSystemService(android.os.PowerManager::class.java)
        if (!pm.isIgnoringBatteryOptimizations(packageName)) tresc.addView(przycisk("🔋 " + t("Nie usypiaj Strażnika (ważne na Oppo, Xiaomi, Huawei)", "Don't put the Guard to sleep (important on Oppo, Xiaomi, Huawei)"), true) {
            runCatching { startActivity(Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, Uri.parse("package:$packageName"))) } })
        tresc.addView(przycisk("🔒 " + t("Żeby ochrona była zawsze: VPN → Velivo Strażnik → Zawsze włączony", "To keep it always on: VPN → Velivo Strażnik → Always-on")) { runCatching { startActivity(Intent(Settings.ACTION_VPN_SETTINGS)) } })
        tresc.addView(napis("Velivo Strażnik · © 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone. / All rights reserved.", 11f).apply { setPadding(0, dp(14), 0, 0) })
    }

    @Deprecated("Activity API")
    override fun onActivityResult(k: Int, w: Int, d: Intent?) {
        super.onActivityResult(k, w, d)
        if (k == 8) { if (w == RESULT_OK) czekaVpn?.let { wTle(it) } else vpnInfo = "❌ " + t("Bez zgody Androida VPN nie działa.", "The VPN needs Android's permission."); czekaVpn = null; rysuj() }
        if (k == 7) { if (w == RESULT_OK) Ochrona.start(this) else { sp.edit().putBoolean("linki", false).apply(); Toast.makeText(this, t("Bez zgody Androida ochrona linków nie działa.", "Link protection needs Android's permission."), Toast.LENGTH_LONG).show() }; ui.postDelayed({ rysuj() }, 500) }
    }
}
