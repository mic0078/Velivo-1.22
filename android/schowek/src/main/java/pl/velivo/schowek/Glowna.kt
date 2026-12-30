package pl.velivo.schowek

import android.Manifest
import android.app.Activity
import android.app.AlertDialog
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.Gravity
import android.view.View
import android.widget.Button
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView

// 📋 Velivo Schowek - ekran (makieta dokumentacja/makieta-schowek-android.html): moje komputery, „Wybierz pliki”, przesyłanie z postępem, parowanie.
// Udostępnij → Velivo Schowek z każdej aplikacji wysyła pliki na wybrany komputer.
class Glowna : Activity() {
    private val ui = Handler(Looper.getMainLooper())
    private lateinit var lista: LinearLayout; private lateinit var komputery: LinearLayout; private lateinit var stan: TextView
    private var czekajace: List<Uri> = emptyList()

    private fun dp(v: Int) = (v * resources.displayMetrics.density).toInt()
    private fun karta(): GradientDrawable = GradientDrawable().apply { cornerRadius = dp(14).toFloat(); setColor(0x8C14102A.toInt()); setStroke(dp(1), 0x1FFFFFFF) }
    private fun napis(t: String, sp: Float = 15f, kolor: Int = Color.parseColor("#ECE8FF"), gruby: Boolean = false) = TextView(this).apply { text = t; textSize = sp; setTextColor(kolor); if (gruby) setTypeface(typeface, Typeface.BOLD) }
    private fun przycisk(t: String, glowny: Boolean, co: () -> Unit) = Button(this).apply {
        text = t; isAllCaps = false; textSize = 16f; setTextColor(Color.WHITE)
        background = GradientDrawable().apply { cornerRadius = dp(12).toFloat(); setColor(if (glowny) Color.parseColor("#7C5CFF") else 0x26FFFFFF) }
        setOnClickListener { co() }
        layoutParams = LinearLayout.LayoutParams(-1, -2).apply { setMargins(0, dp(8), 0, 0) }
    }

    override fun onCreate(b: Bundle?) {
        super.onCreate(b)
        window.statusBarColor = Color.parseColor("#1E3A5F")
        val tlo = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(Color.parseColor("#1E3A5F"), Color.parseColor("#4B2A6B"), Color.parseColor("#24553F")))
        val kol = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(16), dp(16), dp(16), dp(24)) }
        kol.addView(LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            addView(TextView(context).apply { text = "V"; textSize = 18f; setTextColor(Color.WHITE); gravity = Gravity.CENTER; setTypeface(typeface, Typeface.BOLD)
                background = GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(Color.parseColor("#7C3AED"), Color.parseColor("#22B8D8"))).apply { cornerRadius = dp(9).toFloat() }
                layoutParams = LinearLayout.LayoutParams(dp(34), dp(34)).apply { rightMargin = dp(10) } })
            addView(napis("Velivo Schowek", 20f, gruby = true))
        })
        kol.addView(napis("© 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone. / All rights reserved.", 11f, Color.parseColor("#A9A3CC")))
        kol.addView(napis(Tekst.t("Pliki między telefonem a Twoimi komputerami – w domu i przez internet, szyfrowane.", "Files between your phone and your computers – at home and over the internet, encrypted."), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, dp(8)) })
        stan = napis("", 13f, Color.parseColor("#FCD34D")).apply { setPadding(0, 0, 0, dp(4)) }; kol.addView(stan)
        kol.addView(napis(Tekst.t("Moje komputery", "My computers"), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(8), 0, 0) })
        komputery = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }; kol.addView(komputery)
        kol.addView(przycisk("📤 " + Tekst.t("Wybierz pliki albo zdjęcia", "Choose files or photos"), true) { wybierz() })
        kol.addView(napis(Tekst.t("albo z dowolnej aplikacji: Udostępnij → Velivo Schowek. Pliki z komputera trafiają do Pobrane/Velivo Schowek.", "or from any app: Share → Velivo Schowek. Files from a computer go to Download/Velivo Schowek."), 12f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, 0) })
        kol.addView(napis(Tekst.t("Przesyłanie", "Transfers"), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(16), 0, 0) })
        lista = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }; kol.addView(lista)
        kol.addView(przycisk("🔗 " + Tekst.t("Połącz z moim serwerem", "Connect to my server"), false) { paruj() })
        setContentView(ScrollView(this).apply { background = tlo; addView(kol) })

        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 1)
        Siec.start(this)
        if (!Siec.maKlucz) kluczZVelivo()
        Usluga.start(this)
        Parowanie.wynik = { t, ok -> ui.post { stan.setTextColor(Color.parseColor(if (ok) "#86EFAC" else "#FCA5A5")); if (!ok && cicho) { cicho = false; return@post }; stan.text = t; odswiez(); if (!ok && sam) { sam = false; adres() } } }
        Usluga.poZmianie = { ui.post { odswiez() } }
        // komputer z Velivo w tym Wi-Fi = jest obok: telefon sam prosi o dołączenie (jak komputery w sieci), bez stukania, najwyżej raz na 12 h (po „Nie” okienko nie wraca przy każdym otwarciu); nie znalazł - cisza, przycisk zostaje
        val sp = getSharedPreferences("schowek", MODE_PRIVATE)
        if (!Siec.maKlucz && System.currentTimeMillis() - sp.getLong("auto-prosba", 0L) > 12 * 3600_000L) ui.postDelayed({ if (!Siec.maKlucz) { sp.edit().putLong("auto-prosba", System.currentTimeMillis()).apply(); cicho = true; Parowanie.dolacz(this, "", { b, cel -> Usluga.wyslijJawny(b, cel) }) { t -> ui.post { if (!cicho) return@post; stan.setTextColor(Color.parseColor("#FCD34D")); stan.text = t } } } }, 1500)
        obsluzIntent(intent)
        petla()
    }
    override fun onNewIntent(i: Intent) { super.onNewIntent(i); obsluzIntent(i) }
    override fun onDestroy() { Usluga.poZmianie = null; Parowanie.wynik = null; ui.removeCallbacksAndMessages(null); super.onDestroy() }

    private fun petla() { odswiez(); ui.postDelayed({ petla() }, 2000) }

    // 🔗 telefon ma już aplikację Velivo sparowaną z komputerem - ten sam klucz moich urządzeń, bez kodu (dostęp tylko dla aplikacji Velivo z tym samym podpisem)
    private fun kluczZVelivo() {
        for (a in listOf("pl.velivo.browser.komunikator")) runCatching {
            val k = contentResolver.call(Uri.parse("content://$a"), "kluczGrupy", null, null)?.getString("klucz")
            if (k != null && k.toByteArray().size >= 24) { Siec.zapiszKlucz(this, k); return }
        }
    }

    private fun obsluzIntent(i: Intent?) {
        i ?: return
        i.getStringExtra("otworz")?.let { u -> val n = i.getStringExtra("nazwa") ?: "plik"; i.removeExtra("otworz"); ui.post { Otworz.otworz(this, Uri.parse(u), n) } }
        i.getStringExtra("kopiuj")?.let { (getSystemService(CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Velivo", it)); i.removeExtra("kopiuj") }
        val uris = when (i.action) {
            Intent.ACTION_SEND -> listOfNotNull(if (Build.VERSION.SDK_INT >= 33) i.getParcelableExtra(Intent.EXTRA_STREAM, Uri::class.java) else @Suppress("DEPRECATION") i.getParcelableExtra(Intent.EXTRA_STREAM))
            Intent.ACTION_SEND_MULTIPLE -> (if (Build.VERSION.SDK_INT >= 33) i.getParcelableArrayListExtra(Intent.EXTRA_STREAM, Uri::class.java) else @Suppress("DEPRECATION") i.getParcelableArrayListExtra(Intent.EXTRA_STREAM)) ?: emptyList()
            else -> emptyList()
        } + (i.clipData?.let { c -> (0 until c.itemCount).mapNotNull { c.getItemAt(it).uri } } ?: emptyList())
        i.action = null
        if (uris.isNotEmpty()) { czekajace = uris.distinct(); ui.postDelayed({ wybierzKomputer() }, 600) }
    }

    // 2 - pliki, potem wybór komputera; 3 - pliki do wspólnego folderu wybranego przytrzymaniem komputera (doFolderu)
    private var doFolderu: Triple<Siec.Urz, String, String>? = null
    private fun wybierz(req: Int = 2) {
        startActivityForResult(Intent(Intent.ACTION_OPEN_DOCUMENT).apply { addCategory(Intent.CATEGORY_OPENABLE); type = "*/*"; putExtra(Intent.EXTRA_ALLOW_MULTIPLE, true) }, req)
    }
    @Deprecated("Activity API") override fun onActivityResult(req: Int, res: Int, d: Intent?) {
        super.onActivityResult(req, res, d)
        val cel = if (req == 3) doFolderu.also { doFolderu = null } else null
        if ((req != 2 && req != 3) || res != RESULT_OK || d == null) return
        val l = d.clipData?.let { c -> (0 until c.itemCount).map { c.getItemAt(it).uri } } ?: listOfNotNull(d.data)
        if (l.isEmpty()) return
        if (cel != null) Usluga.wyslij(this, l, listOf(cel.first), cel.second to cel.third) else { czekajace = l; wybierzKomputer() }   // okno odtworzone przez Androida w trakcie wyboru - zwykły wybór komputera
    }

    // wybór komputera: jeden albo wszystkie
    private fun wybierzKomputer() {
        val pliki = czekajace; if (pliki.isEmpty()) return
        if (!Siec.maKlucz) { stan.text = Tekst.t("Najpierw połącz telefon z serwerem (przycisk na dole).", "Connect the phone to your server first (button at the bottom)."); return }
        val k = Siec.wSieci
        if (k.isEmpty()) { stan.text = Tekst.t("Żaden z Twoich komputerów nie jest teraz widoczny. Włącz na komputerze Velivo Schowek.", "None of your computers is visible now. Start Velivo Schowek on the computer."); return }
        val nazwy = k.map { (if (it.wDomu) "🖥 " else "🌍 ") + it.nazwa + if (it.wDomu) "" else Tekst.t(" (przez internet)", " (over the internet)") }.toMutableList()
        if (k.size > 1) nazwy.add("📤 " + Tekst.t("Na wszystkie", "To all"))
        AlertDialog.Builder(this).setTitle(Tekst.t("Wyślij ${pliki.size} plik(ów) na…", "Send ${pliki.size} file(s) to…"))
            .setItems(nazwy.toTypedArray()) { _, w -> czekajace = emptyList(); Usluga.wyslij(this, pliki, if (w >= k.size) k else listOf(k[w])) }
            .setNegativeButton(Tekst.t("Anuluj", "Cancel"), null).show()
    }

    // 🔗 dołączenie: adres serwera (puste = Wi-Fi), prośba, zgoda właściciela na komputerze - bez kodów
    @Volatile private var sam = false
    @Volatile private var cicho = false
    // jedno stuknięcie: telefon sam szuka komputera (zapamiętany adres albo Wi-Fi) i wysyła prośbę; pole adresu tylko, gdy sam nie znalazł
    private fun paruj() {
        val zap = getSharedPreferences("schowek", MODE_PRIVATE).getString("serwer", "") ?: ""
        if (Siec.maKlucz) { adres(); return }
        sam = true; cicho = false; stan.setTextColor(Color.parseColor("#FCD34D"))
        Parowanie.dolacz(this, zap, { b, cel -> Usluga.wyslijJawny(b, cel) }) { t -> ui.post { stan.setTextColor(Color.parseColor("#FCD34D")); stan.text = t } }
    }

    private fun adres() {
        val pole = android.widget.EditText(this).apply {
            hint = Tekst.t("adres serwera, np. mojdom.ddns.net (puste = szukaj w Wi-Fi)", "server address, e.g. myhome.ddns.net (empty = search Wi-Fi)")
            setText(getSharedPreferences("schowek", MODE_PRIVATE).getString("serwer", "")); isSingleLine = true
            inputType = android.text.InputType.TYPE_CLASS_TEXT or android.text.InputType.TYPE_TEXT_VARIATION_URI
        }
        val ramka = LinearLayout(this).apply { setPadding(dp(20), dp(8), dp(20), 0); addView(pole, LinearLayout.LayoutParams(-1, -2)) }
        AlertDialog.Builder(this).setTitle(Tekst.t("Połącz z moim serwerem", "Connect to my server"))
            .setMessage(Tekst.t("Wpisz adres swojego serwera Velivo (ten sam co w komunikatorze) albo zostaw puste, gdy telefon jest w domowym Wi-Fi. Na komputerze-serwerze pojawi się prośba – zatwierdź ją jednym kliknięciem.",
                "Enter your Velivo server address (the same as in the messenger) or leave it empty when the phone is on your home Wi-Fi. A request appears on the server computer – approve it with one click."))
            .setView(ramka)
            .setPositiveButton(Tekst.t("Wyślij prośbę", "Send request")) { _, _ ->
                val a = pole.text.toString().trim(); getSharedPreferences("schowek", MODE_PRIVATE).edit().putString("serwer", a).apply()
                stan.setTextColor(Color.parseColor("#FCD34D"))
                Parowanie.dolacz(this, a, { b, cel -> Usluga.wyslijJawny(b, cel) }) { t -> ui.post { stan.setTextColor(Color.parseColor("#FCD34D")); stan.text = t } }
            }
            .apply { if (Siec.maKlucz) setNeutralButton(Tekst.t("Rozłącz ten telefon", "Disconnect this phone")) { _, _ -> Siec.zapomnij(this@Glowna); odswiez() } }
            .setNegativeButton(Tekst.t("Anuluj", "Cancel"), null).show()
    }

    private fun odlacz(u: Siec.Urz) {
        AlertDialog.Builder(this).setTitle(Tekst.t("Odłączyć komputer ", "Disconnect computer ") + u.nazwa + "?")
            .setMessage(Tekst.t("Zniknie z listy na tym telefonie. Pliki i foldery na komputerze zostają. Przywrócisz go stuknięciem w „↩ odłączony” pod listą.",
                "It disappears from the list on this phone. Files and folders on the computer stay. Restore it by tapping “↩ disconnected” below the list."))
            .setPositiveButton(Tekst.t("Odłącz", "Disconnect")) { _, _ -> Siec.odlacz(this, u); odswiez() }
            .setNegativeButton(Tekst.t("Anuluj", "Cancel"), null).show()
    }

    fun info(t: String) { stan.setTextColor(Color.parseColor("#FCD34D")); stan.text = t }
    fun wielkosc(b: Long) = when { b >= 1L shl 30 -> String.format("%.1f GB", b / 1073741824.0); b >= 1L shl 20 -> String.format("%.1f MB", b / 1048576.0); else -> "${maxOf(1, b / 1024)} KB" }

    private fun odswiez() {
        if (!Siec.maKlucz && stan.text.isEmpty()) stan.text = Tekst.t("Telefon nie jest jeszcze połączony z Twoimi komputerami – stuknij „🔗 Połącz z moim serwerem”.", "The phone is not connected to your computers yet – tap “🔗 Connect to my server”.")
        else if (Siec.maKlucz && stan.text.startsWith(Tekst.t("Telefon nie jest", "The phone is not"))) stan.text = ""
        komputery.removeAllViews()
        val k = Siec.wSieci
        if (Siec.maKlucz && k.isEmpty()) komputery.addView(napis(Tekst.t("Szukam Twoich komputerów… (Velivo Schowek musi działać na komputerze)", "Looking for your computers… (Velivo Schowek must run on the computer)"), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, 0) })
        for (u in k) komputery.addView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; background = karta(); setPadding(dp(12), dp(10), dp(12), dp(10))
            layoutParams = LinearLayout.LayoutParams(-1, -2).apply { setMargins(0, dp(6), 0, 0) }
            addView(LinearLayout(this@Glowna).apply {
                gravity = Gravity.CENTER_VERTICAL
                addView(napis("🖥 " + u.nazwa, 15f, gruby = true), LinearLayout.LayoutParams(0, -2, 1f))
                addView(napis("✕", 18f, Color.parseColor("#A9A3CC")).apply {
                    setPadding(dp(14), dp(2), dp(4), dp(2)); contentDescription = Tekst.t("Odłącz ten komputer", "Disconnect this computer")
                    setOnClickListener { odlacz(u) }
                })
            })
            addView(napis(if (u.wDomu) "● " + Tekst.t("w domu", "at home") else "🌍 " + Tekst.t("poza domem – przez internet", "away – over the internet"), 12f, Color.parseColor(if (u.wDomu) "#86EFAC" else "#9CC3FF")))
            addView(napis("📂 " + Tekst.t("Stuknij – przeglądaj foldery i pobieraj pliki", "Tap – browse folders and download files"), 12f, Color.parseColor("#A9A3CC")))
            addView(napis("📤 " + Tekst.t("Przytrzymaj – wyślij pliki do wspólnego folderu", "Hold – send files to a shared folder"), 12f, Color.parseColor("#A9A3CC")))
            isClickable = true; setOnClickListener { Przegladanie.pokaz(this@Glowna, u) }
            setOnLongClickListener { performHapticFeedback(android.view.HapticFeedbackConstants.LONG_PRESS); Przegladanie.doFolderu(this@Glowna, u) { id, n -> doFolderu = Triple(u, id, n); wybierz(3) }; true }
        })
        for ((id, n) in Siec.odlaczone) komputery.addView(napis("↩ " + n + Tekst.t(" – odłączony, stuknij, aby przywrócić", " – disconnected, tap to restore"), 12f, Color.parseColor("#A9A3CC")).apply {
            setPadding(0, dp(8), 0, 0); setOnClickListener { Siec.przywroc(this@Glowna, id); stan.text = Tekst.t("Przywrócono: ", "Restored: ") + n + Tekst.t(" – pojawi się, gdy komputer się odezwie.", " – it will appear when the computer responds."); odswiez() }
        })
        for (u in Siec.stare) komputery.addView(napis("⚠ " + u.nazwa + Tekst.t(" – starsza wersja Velivo Schowek, zaktualizuj ją na komputerze", " – older Velivo Schowek, update it on the computer"), 12f, Color.parseColor("#FCD34D")))
        lista.removeAllViews()
        val p = Usluga.przesyly.reversed().take(15)
        if (p.isEmpty()) lista.addView(napis(Tekst.t("Nic jeszcze nie przesłano.", "Nothing transferred yet."), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, 0) })
        for (x in p) lista.addView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; background = karta(); setPadding(dp(12), dp(10), dp(12), dp(10))
            layoutParams = LinearLayout.LayoutParams(-1, -2).apply { setMargins(0, dp(6), 0, 0) }
            val ikona = when (x.stan) { 1 -> "✅"; -1 -> "⚠"; else -> if (x.wysylam) "📤" else "📥" }
            x.uri?.let { u -> if (x.stan == 1) { isClickable = true; setOnClickListener { Otworz.otworz(this@Glowna, u, x.nazwa) } } }   // stuknięcie w pobrany plik = otwórz
            addView(napis(ikona + " " + x.nazwa, 14f, gruby = true).apply { maxLines = 2 })
            val proc = if (x.rozmiar > 0) (x.zrobione * 100 / x.rozmiar).toInt() else 0
            val opis = (if (x.wysylam) "→ " else "← ") + x.kto + " · " + when (x.stan) {
                1 -> wielkosc(x.rozmiar) + if (x.wysylam) "" else Tekst.t(" · Pobrane/Velivo Schowek", " · Download/Velivo Schowek")
                -1 -> Tekst.t("nie udało się: ", "failed: ") + x.opis
                else -> { val s = (System.currentTimeMillis() - x.start) / 1000.0; "$proc % · " + wielkosc(x.zrobione) + " / " + wielkosc(x.rozmiar) + if (s > 1) " · " + wielkosc((x.zrobione / s).toLong()) + "/s" else "" }
            }
            addView(napis(opis, 12f, Color.parseColor(if (x.stan == -1) "#FCA5A5" else "#A9A3CC")))
            if (x.stan == 0) addView(View(context).apply {
                background = GradientDrawable(GradientDrawable.Orientation.LEFT_RIGHT, intArrayOf(Color.parseColor("#7C3AED"), Color.parseColor("#22B8D8"))).apply { cornerRadius = dp(3).toFloat() }
                layoutParams = LinearLayout.LayoutParams(0, dp(5)).apply { topMargin = dp(6) }
            }.also { v -> v.post { v.layoutParams = (v.layoutParams as LinearLayout.LayoutParams).apply { width = ((v.parent as View).width - dp(24)) * proc / 100 } } })
        })
    }

    override fun onResume() { super.onResume(); if (!Siec.maKlucz) kluczZVelivo(); odswiez() }
}
