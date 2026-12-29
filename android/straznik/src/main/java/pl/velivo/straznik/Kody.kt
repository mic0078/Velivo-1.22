package pl.velivo.straznik

import android.annotation.SuppressLint
import android.app.Notification
import android.content.ComponentName
import android.content.Context
import android.content.res.Resources
import android.os.PowerManager
import android.provider.Settings
import android.provider.Telephony
import android.service.notification.NotificationListenerService
import android.service.notification.StatusBarNotification

// 🔐 Kody logowania (właściciel 2026-12-29). Powiadomienie czytane tylko w pamięci telefonu:
// treść nie jest nigdzie zapisywana ani wysyłana. Sam decyduje Android: bez „Dostępu do powiadomień” ta usługa w ogóle nie działa.
class Kody : NotificationListenerService() {
    private val byly = LinkedHashSet<Int>(); private val kiedy = HashMap<String, Long>()

    companion object {
        fun wlaczone(ctx: Context) = (Settings.Secure.getString(ctx.contentResolver, "enabled_notification_listeners") ?: "").split(':').any { ComponentName.unflattenFromString(it) == ComponentName(ctx, Kody::class.java) }
        // Android 15 i nowszy sam zakrywa treść powiadomień z kodem i wstawia ten napis - to też znak, że przyszedł kod
        @SuppressLint("DiscouragedApi")
        private fun zakryte(): String? = runCatching { val r = Resources.getSystem(); r.getString(r.getIdentifier("redacted_notification_message", "string", "android")) }.getOrNull()?.takeIf { it.isNotBlank() }
    }

    override fun onNotificationPosted(n: StatusBarNotification) {
        runCatching {
            val sms = n.packageName == Telephony.Sms.getDefaultSmsPackage(this); if (!sms && n.packageName !in KodyReguly.ROZMOWY || n.notification.flags and Notification.FLAG_GROUP_SUMMARY != 0) return
            val e = n.notification.extras; val tekst = listOf(Notification.EXTRA_TEXT, Notification.EXTRA_BIG_TEXT).mapNotNull { e.getCharSequence(it)?.toString() }.distinct().joinToString("\n")
            val kto = e.getCharSequence(Notification.EXTRA_TITLE)?.toString() ?: ""; val r = KodyReguly.rozpoznaj(n.packageName, kto, tekst, zakryte()?.let { it in tekst } == true, getSystemService(PowerManager::class.java).isInteractive)
            if (r == KodyReguly.Rodzaj.NIC || !byly.add((n.key + tekst).hashCode())) return
            if (byly.size > 60) byly.remove(byly.first())
            // prośba o kod znika od razu (właściciel 2026-12-29), a ostrzeżenie mówi, od kogo była; sama wiadomość zostaje w tamtej aplikacji, bo Android nie pozwala jej skasować. Prawdziwy kod zostaje na miejscu, żeby dało się zalogować
            val prosba = r == KodyReguly.Rodzaj.PROSBA; if (prosba) cancelNotification(n.key)
            // ta sama rozmowa w kilku powiadomieniach = jedno ostrzeżenie na 10 minut
            val k = n.packageName + r + if (prosba) kto else ""; val teraz = System.currentTimeMillis(); if (teraz - (kiedy[k] ?: 0L) < 600_000L) return; kiedy[k] = teraz
            val (tytul, opis) = KodyReguly.opis(r); Ostrzezenie.powiadom(this, "🔐 $tytul", if (prosba) "$kto (${aplikacja(n.packageName)}). $opis" else opis, null, null, r.name, n.packageName, if (prosba) kto else null)
        }
    }
    private fun aplikacja(p: String) = runCatching { packageManager.getApplicationLabel(packageManager.getApplicationInfo(p, 0)).toString() }.getOrDefault(p)
}

// same reguły, bez Androida - sprawdza je testy/straznik/KodyProba.kt
object KodyReguly {
    enum class Rodzaj { NIC, WHATSAPP, PROSBA, KOD }
    private val WHATSAPP = setOf("com.whatsapp", "com.whatsapp.w4b")
    val ROZMOWY = WHATSAPP + setOf("com.facebook.orca", "org.telegram.messenger", "org.thoughtcrime.securesms", "com.viber.voip", "com.instagram.android")

    private val I = RegexOption.IGNORE_CASE
    private val SLOWO = Regex("""(?<!\p{L})(kod|kodu|kody|kodem|kodów|code|codes|passcode|otp)(?!\p{L})""", I)
    private val INNY = Regex("""kod\p{L}* (pocztow|rabatow|promocyjn|kreskow|qr|źródłow|zrodlow|błędu|bledu|do (furtki|bramy|domofonu|drzwi|klatki|paczkomatu|skrytki))|(zip|postal|promo|discount|coupon|source|qr|bar|error|door|gate|dress) ?code|kod odbioru|pickup code""", I)
    private val CYFRY = Regex("""(?<!\d)(\d{3}[- ]\d{3}|\d{4,8})(?!\d)""")
    private val NIE = Regex("""(?<!\p{L})(nie|nigdy|nikomu|never|not|don['’]t)(?!\p{L})""", I)
    private val PROSI = Regex("""(?<!\p{L})(wy[śs]lij|prze[śs]lij|ode[śs]lij|podaj|podasz|napisz|przeka[żz]|podyktuj|wy[śs]lesz|prze[śs]lesz|send|forward|give|tell)(?!\p{L}).{0,60}(?<!\p{L})(kod|kodu|kody|code|codes)(?!\p{L})""", setOf(I, RegexOption.DOT_MATCHES_ALL))
    private val POMYLKA = Regex("""(?<!\p{L})(kod|kodu|code)(?!\p{L}).{0,80}(pomyłk|pomylk|przypadk|by mistake|by accident)|(pomyłk|pomylk|przypadk|by mistake|by accident).{0,80}(?<!\p{L})(kod|kodu|code)(?!\p{L})""", setOf(I, RegexOption.DOT_MATCHES_ALL))
    private val KONTO = Regex("""rejestr|weryfik|połącz|polacz|urządze|urzadze|zalog|logowan|regist|verif|link|device|log ?in""", I)

    // zakryty: Android sam rozpoznał kod i schował treść; naEkranie: telefon jest w użyciu, więc zwykły kod to pewnie własne logowanie
    fun rozpoznaj(pakiet: String, tytul: String, tekst: String, zakryty: Boolean, naEkranie: Boolean): Rodzaj {
        val zwykly = SLOWO.containsMatchIn(tekst) && !INNY.containsMatchIn(tekst); val wa = pakiet in WHATSAPP
        if (zakryty) return if (wa || tytul.contains("whatsapp", true)) Rodzaj.WHATSAPP else if (naEkranie) Rodzaj.NIC else Rodzaj.KOD
        if (!zwykly) return Rodzaj.NIC
        if (PROSI.containsMatchIn(tekst) && !NIE.containsMatchIn(tekst) || POMYLKA.containsMatchIn(tekst)) return Rodzaj.PROSBA
        val oWhatsApp = tytul.contains("whatsapp", true) || tekst.contains("whatsapp", true)
        if (wa && oWhatsApp && KONTO.containsMatchIn(tekst) || wa && tytul.isBlank() && KONTO.containsMatchIn(tekst) || !wa && oWhatsApp && CYFRY.containsMatchIn(tekst)) return Rodzaj.WHATSAPP
        return if (!naEkranie && CYFRY.containsMatchIn(tekst)) Rodzaj.KOD else Rodzaj.NIC
    }
    fun opis(r: Rodzaj): Pair<String, String> = when (r) {
        Rodzaj.WHATSAPP -> Tekst.t("Kod do WhatsApp – nikomu go nie podawaj", "WhatsApp code – never share it") to Tekst.t("Jeśli to nie Ty właśnie logujesz się do WhatsApp, ktoś próbuje wejść na Twoje konto. Nie wpisuj kodu i nikomu go nie wysyłaj.", "If you are not signing in to WhatsApp right now, someone is trying to get into your account. Do not enter the code or send it to anyone.")
        Rodzaj.PROSBA -> Tekst.t("Ktoś prosi Cię o kod", "Someone is asking you for a code") to Tekst.t("Tak przejmuje się cudze konta, także pisząc z konta znajomego. Nie wysyłaj kodu – najpierw zadzwoń do tej osoby.", "This is how accounts get stolen, even from a friend's account. Do not send the code – call that person first.")
        else -> Tekst.t("Przyszedł kod logowania", "A sign-in code has arrived") to Tekst.t("Jeśli to nie Ty się teraz logujesz, ktoś próbuje się zalogować na Twoje konto. Nikomu go nie podawaj.", "If you did not ask for it, someone is trying to sign in to your account. Do not share it with anyone.")
    }
}
