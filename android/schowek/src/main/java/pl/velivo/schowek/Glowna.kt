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
        kol.addView(napis(Tekst.t("Pliki między telefonem a Twoimi komputerami – w domu i przez internet, szyfrowane.", "Files between your phone and your computers – at home and over the internet, encrypted."), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, dp(8)) })
        stan = napis("", 13f, Color.parseColor("#FCD34D")).apply { setPadding(0, 0, 0, dp(4)) }; kol.addView(stan)
        kol.addView(napis(Tekst.t("Moje komputery", "My computers"), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(8), 0, 0) })
        komputery = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }; kol.addView(komputery)
        kol.addView(przycisk("📤 " + Tekst.t("Wybierz pliki albo zdjęcia", "Choose files or photos"), true) { wybierz() })
        kol.addView(napis(Tekst.t("albo z dowolnej aplikacji: Udostępnij → Velivo Schowek. Pliki z komputera trafiają do Pobrane/Velivo Schowek.", "or from any app: Share → Velivo Schowek. Files from a computer go to Download/Velivo Schowek."), 12f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, 0) })
        kol.addView(napis(Tekst.t("Przesyłanie", "Transfers"), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(16), 0, 0) })
        lista = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }; kol.addView(lista)
        kol.addView(przycisk("🔗 " + Tekst.t("Połącz z moim komputerem", "Connect to my computer"), false) { paruj() })
        setContentView(ScrollView(this).apply { background = tlo; addView(kol) })

        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 1)
        Siec.start(this)
        if (!Siec.maKlucz) kluczZVelivo()
        Usluga.start(this)
        Parowanie.pytaj = { n, kod, odp -> ui.post { AlertDialog.Builder(this).setTitle(Tekst.t("Ten sam kod?", "Same code?"))
            .setMessage(Tekst.t("Komputer „$n” pokazuje kod:\n\n$kod\n\nCzy na komputerze jest TEN SAM kod? Potwierdź też na komputerze.", "Computer “$n” shows the code:\n\n$kod\n\nIs the SAME code on the computer? Confirm on the computer too."))
            .setPositiveButton(Tekst.t("Tak, ten sam", "Yes, the same")) { _, _ -> Thread { odp(true) }.start() }.setNegativeButton(Tekst.t("Nie", "No")) { _, _ -> Thread { odp(false) }.start() }.setCancelable(false).show() } }
        Parowanie.wynik = { t, ok -> ui.post { stan.setTextColor(Color.parseColor(if (ok) "#86EFAC" else "#FCA5A5")); stan.text = t; odswiez() } }
        Usluga.poZmianie = { ui.post { odswiez() } }
        obsluzIntent(intent)
        petla()
    }
    override fun onNewIntent(i: Intent) { super.onNewIntent(i); obsluzIntent(i) }
    override fun onDestroy() { Usluga.poZmianie = null; Parowanie.pytaj = null; Parowanie.wynik = null; ui.removeCallbacksAndMessages(null); super.onDestroy() }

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
        i.getStringExtra("kopiuj")?.let { (getSystemService(CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Velivo", it)); i.removeExtra("kopiuj") }
        val uris = when (i.action) {
            Intent.ACTION_SEND -> listOfNotNull(if (Build.VERSION.SDK_INT >= 33) i.getParcelableExtra(Intent.EXTRA_STREAM, Uri::class.java) else @Suppress("DEPRECATION") i.getParcelableExtra(Intent.EXTRA_STREAM))
            Intent.ACTION_SEND_MULTIPLE -> (if (Build.VERSION.SDK_INT >= 33) i.getParcelableArrayListExtra(Intent.EXTRA_STREAM, Uri::class.java) else @Suppress("DEPRECATION") i.getParcelableArrayListExtra(Intent.EXTRA_STREAM)) ?: emptyList()
            else -> emptyList()
        } + (i.clipData?.let { c -> (0 until c.itemCount).mapNotNull { c.getItemAt(it).uri } } ?: emptyList())
        i.action = null
        if (uris.isNotEmpty()) { czekajace = uris.distinct(); ui.postDelayed({ wybierzKomputer() }, 600) }
    }

    private fun wybierz() {
        startActivityForResult(Intent(Intent.ACTION_OPEN_DOCUMENT).apply { addCategory(Intent.CATEGORY_OPENABLE); type = "*/*"; putExtra(Intent.EXTRA_ALLOW_MULTIPLE, true) }, 2)
    }
    @Deprecated("Activity API") override fun onActivityResult(req: Int, res: Int, d: Intent?) {
        super.onActivityResult(req, res, d)
        if (req != 2 || res != RESULT_OK || d == null) return
        val l = d.clipData?.let { c -> (0 until c.itemCount).map { c.getItemAt(it).uri } } ?: listOfNotNull(d.data)
        if (l.isNotEmpty()) { czekajace = l; wybierzKomputer() }
    }

    // wybór komputera: jeden albo wszystkie
    private fun wybierzKomputer() {
        val pliki = czekajace; if (pliki.isEmpty()) return
        if (!Siec.maKlucz) { stan.text = Tekst.t("Najpierw połącz telefon z komputerem (przycisk na dole).", "Connect the phone to a computer first (button at the bottom)."); return }
        val k = Siec.wSieci
        if (k.isEmpty()) { stan.text = Tekst.t("Żaden z Twoich komputerów nie jest teraz widoczny. Włącz na komputerze Velivo Schowek.", "None of your computers is visible now. Start Velivo Schowek on the computer."); return }
        val nazwy = k.map { (if (it.wDomu) "🖥 " else "🌍 ") + it.nazwa + if (it.wDomu) "" else Tekst.t(" (przez internet)", " (over the internet)") }.toMutableList()
        if (k.size > 1) nazwy.add("📤 " + Tekst.t("Na wszystkie", "To all"))
        AlertDialog.Builder(this).setTitle(Tekst.t("Wyślij ${pliki.size} plik(ów) na…", "Send ${pliki.size} file(s) to…"))
            .setItems(nazwy.toTypedArray()) { _, w -> czekajace = emptyList(); Usluga.wyslij(this, pliki, if (w >= k.size) k else listOf(k[w])) }
            .setNegativeButton(Tekst.t("Anuluj", "Cancel"), null).show()
    }

    private fun paruj() {
        AlertDialog.Builder(this).setTitle(Tekst.t("Połącz z moim komputerem", "Connect to my computer"))
            .setMessage(Tekst.t("1. Telefon i komputer w tym samym Wi-Fi.\n2. Na komputerze otwórz Velivo Schowek i kliknij „🔗 Sparuj nowy komputer”.\n3. Stuknij „Szukaj komputera” – na obu ekranach pojawi się ten sam 6-cyfrowy kod; potwierdź na obu.\n\nPo połączeniu telefon zna wszystkie Twoje komputery – także poza domem.",
                "1. Phone and computer on the same Wi-Fi.\n2. On the computer open Velivo Schowek and click “🔗 Pair a new computer”.\n3. Tap “Find computer” – the same 6-digit code appears on both screens; confirm on both.\n\nOnce connected, the phone knows all your computers – also away from home."))
            .setPositiveButton(Tekst.t("Szukaj komputera", "Find computer")) { _, _ ->
                stan.setTextColor(Color.parseColor("#FCD34D")); stan.text = Tekst.t("Szukam komputera z otwartym parowaniem (do 3 min)…", "Looking for a computer with pairing open (up to 3 min)…")
                Parowanie.dolacz(this) { b, cel -> Usluga.wyslijJawny(b, cel) }
            }
            .apply { if (Siec.maKlucz) setNeutralButton(Tekst.t("Rozłącz ten telefon", "Disconnect this phone")) { _, _ -> Siec.zapomnij(this@Glowna); odswiez() } }
            .setNegativeButton(Tekst.t("Anuluj", "Cancel"), null).show()
    }

    private fun wielkosc(b: Long) = when { b >= 1L shl 30 -> String.format("%.1f GB", b / 1073741824.0); b >= 1L shl 20 -> String.format("%.1f MB", b / 1048576.0); else -> "${maxOf(1, b / 1024)} KB" }

    private fun odswiez() {
        if (!Siec.maKlucz && stan.text.isEmpty()) stan.text = Tekst.t("Telefon nie jest jeszcze połączony z Twoimi komputerami – stuknij „🔗 Połącz z moim komputerem”.", "The phone is not connected to your computers yet – tap “🔗 Connect to my computer”.")
        else if (Siec.maKlucz && stan.text.startsWith(Tekst.t("Telefon nie jest", "The phone is not"))) stan.text = ""
        komputery.removeAllViews()
        val k = Siec.wSieci
        if (Siec.maKlucz && k.isEmpty()) komputery.addView(napis(Tekst.t("Szukam Twoich komputerów… (Velivo Schowek musi działać na komputerze)", "Looking for your computers… (Velivo Schowek must run on the computer)"), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, 0) })
        for (u in k) komputery.addView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; background = karta(); setPadding(dp(12), dp(10), dp(12), dp(10))
            layoutParams = LinearLayout.LayoutParams(-1, -2).apply { setMargins(0, dp(6), 0, 0) }
            addView(napis("🖥 " + u.nazwa, 15f, gruby = true))
            addView(napis(if (u.wDomu) "● " + Tekst.t("w domu", "at home") else "🌍 " + Tekst.t("poza domem – przez internet", "away – over the internet"), 12f, Color.parseColor(if (u.wDomu) "#86EFAC" else "#9CC3FF")))
        })
        for (u in Siec.stare) komputery.addView(napis("⚠ " + u.nazwa + Tekst.t(" – starsza wersja Velivo Schowek, zaktualizuj ją na komputerze", " – older Velivo Schowek, update it on the computer"), 12f, Color.parseColor("#FCD34D")))
        lista.removeAllViews()
        val p = Usluga.przesyly.reversed().take(15)
        if (p.isEmpty()) lista.addView(napis(Tekst.t("Nic jeszcze nie przesłano.", "Nothing transferred yet."), 13f, Color.parseColor("#A9A3CC")).apply { setPadding(0, dp(6), 0, 0) })
        for (x in p) lista.addView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL; background = karta(); setPadding(dp(12), dp(10), dp(12), dp(10))
            layoutParams = LinearLayout.LayoutParams(-1, -2).apply { setMargins(0, dp(6), 0, 0) }
            val ikona = when (x.stan) { 1 -> "✅"; -1 -> "⚠"; else -> if (x.wysylam) "📤" else "📥" }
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
