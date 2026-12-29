package pl.velivo.straznik

// próba reguł kodów logowania: kotlinc Kody.kt Tekst.kt KodyProba.kt -cp android.jar, potem java pl.velivo.straznik.KodyProbaKt
fun main() {
    val wa = "com.whatsapp"; val sms = "com.google.android.apps.messaging"; val fb = "com.facebook.orca"; var zle = 0
    fun s(o: KodyReguly.Rodzaj, p: String, ty: String, te: String, ekran: Boolean = false, zakryty: Boolean = false) { val r = KodyReguly.rozpoznaj(p, ty, te, zakryty, ekran); if (r != o) { zle++; println("ZLE $r zamiast $o: $ty / $te (ekran $ekran)") } }
    val N = KodyReguly.Rodzaj.NIC; val W = KodyReguly.Rodzaj.WHATSAPP; val P = KodyReguly.Rodzaj.PROSBA; val K = KodyReguly.Rodzaj.KOD
    for (e in listOf(true, false)) {
        s(W, wa, "WhatsApp", "Wpisz kod, aby połączyć urządzenie", e); s(W, wa, "WhatsApp", "Enter code to link new device", e); s(W, wa, "", "Zarejestruj telefon: wpisz kod weryfikacyjny", e)
        s(W, sms, "WhatsApp", "Twój kod do WhatsApp: 123-456. Nie udostępniaj go nikomu.", e); s(W, sms, "+48500100200", "Your WhatsApp code: 123-456. Don't share this code with others", e); s(W, sms, "WhatsApp", "Ukryto poufną treść", e, true)
        s(P, wa, "Ania", "Hej, przez pomyłkę wysłałam Ci kod SMS, możesz mi go przesłać?", e); s(P, wa, "Ania", "Wyślij mi proszę ten kod z smsa", e); s(P, fb, "Tom", "Can you send me the 6-digit code you just got?", e); s(P, sms, "Mama", "Podaj mi kod który dostałeś", e); s(P, wa, "Jan", "przeslij mi szybko kod", e)
        s(N, wa, "Ania", "Wyślij mi kod pocztowy", e); s(N, wa, "Ania", "Podaj kod do domofonu", e); s(N, wa, "Ania", "Kod rabatowy 2026 na buty", e); s(N, wa, "Ania", "Będę o 1830, kup chleb", e); s(N, wa, "Ania", "zakodowałem to wczoraj", e); s(N, wa, "Jan", "Piszę kod do Orbita, wersja 1024", true); s(N, sms, "InPost", "Paczka czeka. Kod odbioru: 123456", e); s(N, wa, "Ania", "Dzień dobry", e)
        s(N, wa, "Ania", "Send me the zip code", e)
    }
    s(K, sms, "Bank", "Kod: 482913. Nie podawaj nikomu.", false); s(N, sms, "Bank", "Kod: 482913. Nie podawaj nikomu.", true); s(K, sms, "Google", "G-482913 is your verification code. Do not share it.", false); s(N, sms, "Google", "G-482913 is your verification code.", true)
    s(K, sms, "Bank", "x", false, true); s(N, sms, "Bank", "x", true, true)
    println(if (zle == 0) "reguly kodow: OK" else "reguly kodow: bledow $zle"); if (zle > 0) kotlin.system.exitProcess(1)
}
