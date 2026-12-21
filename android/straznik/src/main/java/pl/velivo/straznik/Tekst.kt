package pl.velivo.straznik

import java.util.Locale

// napisy po polsku i angielsku (język telefonu)
object Tekst {
    fun t(pl: String, en: String) = if (Locale.getDefault().language == "pl") pl else en
}
