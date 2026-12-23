package pl.velivo.klawiatura

import kotlin.math.ln
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sqrt

// Słownik klawiatury Velivo - przeniesiony 1:1 z Windows (SwipeTyping.cs): autokorekta, propozycje, dokończenia,
// pisanie przeciągnięciem (ślad palca porównany z idealną ścieżką przez środki klawiszy), nauka słów, par, zdań i kształtów.
object Slownik {
    class P(val x: Double, val y: Double)

    // polskie litery przeciąga się przez literę podstawową - także "ź" przez "z"
    fun baseKey(c: Char): Char { val i = "ąćęłńóśżź".indexOf(c); return if (i >= 0) "acelnoszz"[i] else c }

    // wolny ruch ręki z drżeniem: wygładzenie i pominięcie drobnych drgań
    fun steady(pts: List<P>, keyW: Double): List<P> {
        val sm = ArrayList<P>()
        for (i in pts.indices) {
            var x = 0.0; var y = 0.0; var n = 0
            for (j in max(0, i - 3)..min(pts.size - 1, i + 3)) if (dist(pts[j], pts[i]) <= keyW * 0.35) { x += pts[j].x; y += pts[j].y; n++ }
            sm.add(P(x / n, y / n))
        }
        val res = arrayListOf(sm[0])
        for (p in sm) if (dist(p, res.last()) >= keyW * 0.45) res.add(p)
        if (dist(res.last(), sm.last()) > 0.5) res.add(sm.last())
        res[0] = pts[0]; res[res.size - 1] = pts.last()
        return res
    }

    private class Entry(val word: String, val keys: String, val rank: Int)
    @Volatile private var words: MutableList<Entry>? = null
    private var byEnds: MutableMap<String, MutableList<Entry>> = HashMap()

    // słownik: jedno słowo w wierszu, od najczęstszego
    @Synchronized fun load(list: List<String>) {
        val l = ArrayList<Entry>(); val ends = HashMap<String, MutableList<Entry>>()
        var rank = 0
        for (w0 in list) {
            val w = w0.trim().lowercase(); if (w.isEmpty()) continue
            val keys = w.map(::baseKey).joinToString("")
            if (!keys.all { it in 'a'..'z' }) continue
            val e = Entry(w, collapse(keys), rank++)
            l.add(e)
            ends.getOrPut("" + e.keys[0] + e.keys.last()) { ArrayList() }.add(e)
        }
        words = l; byEnds = ends; fold = null; main = null; byLen = null
        synchronized(ownFold) { ownFold.clear() }
        correct("xx")
    }

    val loaded get() = words != null

    fun inMain(word: String): Boolean { correct("xx"); val m = main; return m != null && word.isNotEmpty() && m.contains(word.lowercase()) }
    fun isKnown(word: String): Boolean { val w = word.lowercase(); return words?.any { it.word == w } == true }

    // własny słownik: słowo wpisane litera po literze od razu da się pisać przeciągnięciem
    @Synchronized fun addUserWord(word: String) {
        val w = word.trim().lowercase(); val ws = words ?: return
        if (w.length < 2 || isKnown(w)) return
        val keys = w.map(::baseKey).joinToString("")
        if (!keys.all { it in 'a'..'z' }) return
        val e = Entry(w, collapse(keys), 3000)
        ws.add(e)
        synchronized(ownFold) { ownFold[fold(w)] = w }
        byEnds.getOrPut("" + e.keys[0] + e.keys.last()) { ArrayList() }.add(e)
    }

    @Synchronized fun removeUserWord(word: String) {
        val w = word.lowercase(); val ws = words ?: return
        ws.removeAll { it.word == w && it.rank == 3000 }
        synchronized(ownFold) { val f = fold(w); if (ownFold[f] == w) ownFold.remove(f) }
        byEnds.values.forEach { l -> l.removeAll { it.word == w && it.rank == 3000 } }
    }

    fun ownWords(): List<String> = synchronized(ownFold) { ownFold.values.sorted() }

    private var fold: HashMap<String, Entry>? = null
    @Volatile var foreign: Map<String, Int>? = null   // 🇬🇧 angielskie słowa przy pisaniu po polsku (Store, Sync, Text) - zostają; liczba = miejsce na liście od najczęstszych
    fun obce(lista: Sequence<String>): Map<String, Int> { val d = HashMap<String, Int>(); for (l in lista) { val x = l.trim(); if (x.length > 2 && x !in d) d[x] = d.size }; return d }
    @Volatile var full: Hunspell? = null   // 📖 pełny słownik (każda odmiana) - null, dopóki się wczytuje albo inny język
    private var main: HashSet<String>? = null
    private var foldAll: HashMap<String, MutableList<Entry>>? = null
    private var sortedFold: Array<String>? = null; private var sortedEntry: Array<Entry>? = null
    private val ownFold = HashMap<String, String>()
    // nauka wyborów: ile razy użytkownik napisał / wybrał słowo - częściej używane wyżej
    var useCount: ((String) -> Int)? = null
    // wyuczone słowa (także spoza słownika: nazwiska, miejsca, słowa użytkownika) - przegląd w podpowiedziach; tylko w telefonie
    var learnedEach: (((String, Int) -> Unit) -> Unit)? = null
    // 🕘 ostatnio używane słowa - nieco wyżej (nie tylko one)
    private val recent = LinkedHashSet<String>()
    fun noteRecent(w: String) = synchronized(recent) { recent.remove(w); recent.add(w); if (recent.size > 150) recent.remove(recent.first()) }
    private fun isRecent(w: String) = synchronized(recent) { w in recent }
    fun clearRecent() = synchronized(recent) { recent.clear() }
    // kontekst zdania: poprzednie słowo (ustawia klawiatura przed poprawką) - para, którą piszesz („na stole”), wygrywa z samą częstością („na stile”)
    @Volatile var prev: String? = null
    private fun score(e: Entry): Double {
        val n = runCatching { useCount?.invoke(e.word) ?: 0 }.getOrDefault(0)
        val pr = prev?.let { p -> synchronized(pairs) { pairs[p.lowercase() + " " + e.word] ?: 0 } } ?: 0
        return e.rank / (1.0 + 3.0 * min(n, 50)) * (if (isRecent(e.word)) 0.6 else 1.0) / (1.0 + 10.0 * min(pr, 20))
    }
    fun fold(w: String) = w.lowercase().map(::baseKey).joinToString("")
    // sąsiednie klawisze (QWERTY) - typowa pomyłka palca
    private val rows = listOf("qwertyuiop", "asdfghjkl", "zxcvbnm")
    private fun near(c: Char): List<Char> = rows.flatMap { r -> val i = r.indexOf(c); if (i < 0) emptyList() else listOfNotNull(r.getOrNull(i - 1), r.getOrNull(i + 1)) }
    // wielkość liter jak wpisana: DZIALA → DZIAŁA, Dziala → Działa
    private fun cap(typed: String, r: String) = if (typed.length > 1 && typed.all { it.isUpperCase() }) r.uppercase() else if (typed[0].isUpperCase()) r[0].uppercaseChar() + r.substring(1) else r

    private fun index(): Boolean {
        val ws = words ?: return false
        if (fold != null && main != null) return true
        synchronized(this) {
            if (fold != null && main != null) return true
            val base = ws.filter { it.rank != 3000 }
            val m = HashSet<String>(base.size * 2); base.forEach { m.add(it.word) }
            val f = HashMap<String, Entry>(base.size * 2)
            val all = HashMap<String, MutableList<Entry>>(base.size * 2)
            for (e in base) { val k = fold(e.word); val b = f[k]; if (b == null || e.rank < b.rank) f[k] = e; all.getOrPut(k) { ArrayList(1) }.add(e) }
            val sorted = base.map { fold(it.word) to it }.sortedBy { it.first }
            foldAll = all; sortedFold = Array(sorted.size) { sorted[it].first }; sortedEntry = Array(sorted.size) { sorted[it].second }
            main = m; fold = f
        }
        return true
    }

    // odmiana znanego czasownika (słownik jej nie ma): naprawiaj(cie) <- naprawiać, kupuj(cie) / instaluje / instalujesz <- -ować
    private val owy = arrayOf("owy", "owa", "owe", "owego", "owej", "owemu", "owym", "owych", "owymi", "ową", "owi")
    // „budowac / budowąc” to bezokolicznik budować, nie imiesłów (budując): gdy istnieje słowo na -ać, nigdy nie robimy z niego „-ąc”
    private fun bezok(w: String, m: Set<String>): Boolean { val b = w.dropLast(2) + "ać"; return b in m || full?.let { it.known(b) && !it.known(w.dropLast(2) + "ąc") } == true }
    // wulgarne słowo nigdy nie jest poprawką literówki ani dokończeniem (dzwiki → dźwięki); wpisane świadomie zostaje
    private val brzydkie = arrayOf("dziwk", "dziwek", "kurw", "skurw", "chuj", "huj", "pizd", "pierdol", "spierd", "wypierd", "jeb", "zajeb", "pojeb", "kutas", "ćpun", "cipa", "cipk", "cipy", "cipę", "cipą", "dupa", "dupy", "dupę", "dupie", "dupą")
    private fun brzydkie(w: String) = brzydkie.any { w.startsWith(it) } || w in setOf("suka", "suki", "sukę", "suko", "suką")
    // oba słowa poprawne i częste - rozstrzyga poprzednie słowo: „on chce” zostaje, „nie chce” → „nie chcę”; „pomoc” zostaje, „mogę pomoc” → „mogę pomóc”
    private val jaPrzed = setOf("", "ja", "nie", "że", "i", "a", "ale", "bo", "więc", "też", "tylko", "nadal", "dalej", "bardzo", "naprawdę", "czego", "teraz")
    private val majac = setOf("mam", "masz", "ma", "mamy", "mają", "miał", "miała", "miałem", "miałam", "mieć", "też", "taką", "swoją", "daje", "dać", "mając")
    private val dwa = mapOf("chce" to jaPrzed, "potrzebuje" to jaPrzed, "racje" to majac, "nadzieje" to majac,
        "pomoc" to setOf("może", "mogę", "możesz", "mógł", "mogła", "chcę", "chce", "chciałem", "chciałam", "mi", "ci", "mu", "jej", "nam", "im", "trzeba", "musi", "musisz", "muszę", "się", "by", "żeby", "aby", "sobie"))
    private fun dwuznaczne(w: String) = dwa[w]?.let { (prev?.lowercase() ?: "") !in it } == true
    // bardzo częste słowo bez ogonków (tez, byc, sie, moze): jedno cofnięcie poprawki nie wyłącza jej na zawsze
    fun czesteBezOgonkow(w0: String): Boolean {
        val w = w0.lowercase(); if (lang != "pl" || w.length < 2 || !w.all { it.code < 128 } || !index()) return false
        val l = foldAll?.get(w) ?: return false
        return l.all { it.word != w } && l.any { it.rank < 1000 }
    }
    private fun imperative(w: String, m: Set<String>): Boolean {
        if (w.length >= 4 && w.endsWith("ąc") && !bezok(w, m) && w.dropLast(1) in m && !(w.endsWith("iąc") && w.dropLast(3) + "iać" in m)) return true   // psując <- psują; poprawiąc to literówka „poprawiać” (imiesłów: poprawiając)
        val b = w.removeSuffix("cie")
        // czasownik na -ować także z przedrostkiem (instaluje <- zainstalować)
        val prz = arrayOf("", "za", "po", "prze", "wy", "do", "od", "na", "z", "s", "u", "roz", "przy", "w")
        fun owac(stem: String) = prz.any { it + stem + "ować" in m } || prz.any { q -> q.isNotEmpty() && stem.length > q.length + 2 && stem.startsWith(q) && prz.any { it + stem.substring(q.length) + "ować" in m } }   // odinstaluj <- (za)instalować
        if (b.length >= 4 && (b.endsWith("aj") && b.dropLast(1) + "ć" in m || b.endsWith("uj") && owac(b.dropLast(2)))) return true
        for (e in arrayOf("uje", "ujesz", "ujemy", "ujecie", "ują", "ujący", "ująca", "ujące")) if (w.length > e.length + 2 && w.endsWith(e) && owac(w.dropLast(e.length))) return true
        for (e in arrayOf("ów", "om", "ami", "ach", "owi", "em")) if (w.length >= e.length + 4 && w.endsWith(e) && w.dropLast(e.length) in m) return true   // odmiana znanego rzeczownika: modułów <- moduł (jak Windows)
        for (e in owy) if (w.length >= e.length + 3 && w.endsWith(e) && w.dropLast(e.length) in m) return true   // przymiotnik od znanego rzeczownika: sprzętowy <- sprzęt
        return false
    }

    @Volatile private var byLen: HashMap<Int, ArrayList<Pair<String, Entry>>>? = null
    // odległość (zamiana, brak, nadmiar, przestawienie liter); od "max" wzwyż - wynik = max
    // sąsiednie klawisze (także w rzędzie wyżej / niżej) - palec na ekranie trafia obok: b/n, u/i, s/d
    private val keyPos = HashMap<Char, Pair<Double, Double>>().also { m -> rows.forEachIndexed { r, row -> row.forEachIndexed { i, c -> m[c] = r.toDouble() to i + doubleArrayOf(0.0, 0.25, 0.75)[r] } } }
    private fun adj(x: Char, y: Char): Boolean { val a = keyPos[x] ?: return false; val b = keyPos[y] ?: return false; return Math.abs(a.first - b.first) <= 1 && Math.abs(a.second - b.second) <= 1.3 }
    // odległość w połówkach: litera obok na klawiaturze = 1, inna litera / brak / nadmiar / przestawienie = 2; od "max" wzwyż - wynik = max
    private fun dist(a: String, b: String, max: Int, soft: Boolean = true): Int {
        if (Math.abs(a.length - b.length) * 2 >= max) return max
        var p2 = IntArray(b.length + 1); var p = IntArray(b.length + 1) { it * 2 }; var c = IntArray(b.length + 1)
        for (i in 1..a.length) {
            c[0] = i * 2; var low = c[0]
            for (j in 1..b.length) {
                val sub = if (a[i - 1] == b[j - 1]) 0 else if (soft && adj(a[i - 1], b[j - 1])) 1 else 2
                var v = minOf(p[j] + 2, c[j - 1] + 2, p[j - 1] + sub)
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) v = minOf(v, p2[j - 2] + 2)
                c[j] = v; if (v < low) low = v
            }
            if (low >= max) return max
            val t = p2; p2 = p; p = c; c = t
        }
        return minOf(p[b.length], max)
    }

    private fun variants(fw: String, cand: (String) -> Unit) {
        val abc = "abcdefghijklmnopqrstuvwxyz"
        for (i in fw.indices) {
            cand(fw.removeRange(i, i + 1))
            if (i + 1 < fw.length) cand(fw.substring(0, i) + fw[i + 1] + fw[i] + fw.substring(i + 2))
            for (c in abc) { if (c != fw[i]) cand(fw.substring(0, i) + c + fw.substring(i + 1)); cand(fw.substring(0, i) + c + fw.substring(i)) }
        }
        for (c in abc) cand(fw + c)
    }

    // bardzo częste słowo (z listy) o jedną literę dalej - także z polskimi znakami (wlanie -> właśnie)
    private fun nearCommon(w: String, f: Map<String, Entry>): Boolean {
        val fw = w.map(::baseKey).joinToString("")
        fun c(v: String) = v != fw && (f[v]?.rank ?: Int.MAX_VALUE) < 300   // tylko bardzo częste (wlanie / właśnie) - przy 3000 poprawne słowa szły w częstsze (szablony → szalony)
        if (c(fw)) return true
        for (i in 0..fw.length) {
            if (i < fw.length && c(fw.removeRange(i, i + 1))) return true
            for (ch in 'a'..'z') if (c(fw.substring(0, i) + ch + fw.substring(i)) || (i < fw.length && ch != fw[i] && c(fw.substring(0, i) + ch + fw.substring(i + 1)))) return true
        }
        return false
    }

    // autokorekta: słowo spoza słownika -> najczęstsze znane słowo różniące się polskimi znakami albo jedną literą; null = zostaw
    @Volatile var lang = "pl"
    private val enFix = mapOf("dont" to "don\'t", "doesnt" to "doesn\'t", "didnt" to "didn\'t", "cant" to "can\'t", "wont" to "won\'t", "isnt" to "isn\'t", "arent" to "aren\'t", "wasnt" to "wasn\'t", "werent" to "weren\'t", "havent" to "haven\'t", "hasnt" to "hasn\'t", "hadnt" to "hadn\'t", "couldnt" to "couldn\'t", "shouldnt" to "shouldn\'t", "wouldnt" to "wouldn\'t", "mustnt" to "mustn\'t", "neednt" to "needn\'t", "im" to "I\'m", "ive" to "I\'ve", "youre" to "you\'re", "youve" to "you\'ve", "youll" to "you\'ll", "youd" to "you\'d", "theyre" to "they\'re", "theyve" to "they\'ve", "theyll" to "they\'ll", "weve" to "we\'ve", "thats" to "that\'s", "whats" to "what\'s", "wheres" to "where\'s", "whos" to "who\'s", "theres" to "there\'s", "heres" to "here\'s", "hes" to "he\'s", "shes" to "she\'s", "lets" to "let\'s", "itll" to "it\'ll", "thatll" to "that\'ll", "wouldve" to "would\'ve", "couldve" to "could\'ve", "shouldve" to "should\'ve", "aint" to "ain\'t", "yall" to "y\'all")
    // jedna litera zamieniona na odległą na klawiaturze - rzadsza pomyłka niż zgubiona albo przestawiona: zruty → zrzuty albo rzuty (co częściej piszesz), nie „druty”
    private fun innaLitera(w: String, v: String): Boolean { if (w.length != v.length) return false; val r = w.indices.filter { baseKey(w[it]) != baseKey(v[it]) }; return r.size == 1 && !adj(baseKey(w[r[0]]), baseKey(v[r[0]])) }
    // litera obok (v, x, q) wciśnięta razem z sąsiednią: budxet → budzet, ludxzka → ludzka
    private fun odbity(w: String, cel: String) = w.indices.any { i -> w[i] in "vxq" && w.removeRange(i, i + 1) == cel && (i > 0 && adj(w[i], w[i - 1]) || i + 1 < w.length && adj(w[i], w[i + 1])) }
    // litery przestawione i jedna zgubiona naraz, w częstym słowie (te same reguły co na Windows): dziwki → dźwięki, dziwk → dźwięk, utowryc → utworzyć, rozozanwac → rozpoznawać
    private fun przestawione(w: String, limit: Int): String? {
        val all = foldAll ?: return null; val fw = fold(w); var b: String? = null; var bs = Double.MAX_VALUE
        fun c(v: String, lim: Int) { all[v]?.forEach { e -> if (e.rank < lim && !brzydkie(e.word) && score(e) < bs) { bs = score(e); b = e.word } } }
        for (i in 1 until fw.length - 1) {   // pierwsza litera jest wpisana dobrze (kurwa - nie „ukrywa”)
            if (fw[i] == fw[i + 1]) continue
            val v = fw.substring(0, i) + fw[i + 1] + fw[i] + fw.substring(i + 2); c(v, limit / 3)
            for (j in 1..v.length) for (z in 'a'..'z') c(v.substring(0, j) + z + v.substring(j), limit)
        }
        return b
    }
    fun correct(typed: String, keep: Collection<String>? = null, anyRank: Boolean = false, split: Boolean = true): String? {
        if (words == null || typed.length < 2 || !typed.all { it.isLetter() }) return null
        if (!index()) return null
        val w = typed.lowercase()
        if (keep != null && w in keep) return null
        for (i in 1 until typed.length) if (typed[i].isUpperCase() && typed[i - 1].isLowerCase()) return null   // nazwa z wielką literą w środku (AppData, PowerShell) - bez zmian
        val f = fold!!; val m = main!!
        val poprawne = w in m || full?.known(w) == true   // poprawne słowo (taka, moja, wola, kanapa) nigdy nie zmieniane przez zapamiętaną poprawkę
        if (lang == "en") enFix[w]?.let { return if (it[0] == 'I') it else cap(typed, it) }   // 🇬🇧 skróty z apostrofem (dont -> don't, im -> I'm)
        if (!poprawne) synchronized(myFix) { myFix[w] }?.let { return cap(typed, it) }
        if (w !in m && !czesteBezOgonkow(w) && runCatching { useCount?.invoke(w) ?: 0 }.getOrDefault(0) >= 3) return null   // często pisane przez użytkownika (nazwisko, miejsce, termin) - zostaje
        if (lang == "pl" && (foreign?.containsKey(w) == true || w.length > 4 && w.last() == 's' && foreign?.containsKey(w.dropLast(1)) == true) && foldAll?.get(fold(w))?.any { it.word != w && it.rank < (if (poprawne) 5000 else 2000) } != true) return null   // angielskie słowo - bez zmian; chyba że to częste polskie słowo bez ogonków (slow -> słów)
        if (w == "ze") return null
        if (w in polite) return if (typed[0] == typed[0].uppercaseChar()) null else polite(w)
        phraseFix[fold(w)]?.let { if (it != w) return cap(typed, it) }
        // bez polskich znaków, a ta sama litera po literze to bardzo częste słowo z polskimi znakami: tez -> też (nie „tezę”), juz -> już; rzadkie „tez” (dopełniacz od teza) przegrywa
        if (lang == "pl" && dwuznaczne(w)) return null
        val moje = synchronized(ownFold) { ownFold[fold(w)] == w }   // słowo z Mojego słownika – zostaje jak jest
        // brzydkie słowo, które jest zwykłą pomyłką palców („dziwki” zamiast „dźwięki”); ⌫ przywraca wpisane
        if (!moje && !anyRank && lang == "pl" && w.length >= 5 && brzydkie(w)) przestawione(w, 20000)?.let { return cap(typed, it) }
        // zrut, zruty, zrutów → zrzut…: polskie słowo nie zaczyna się od „zru”
        if (!moje && !poprawne && lang == "pl" && w.length >= 4 && w.startsWith("zru")) full?.let { h -> val zr = "zrz" + w.substring(2); (if (h.known(zr)) zr else h.ogonki(zr) { 500000 })?.let { return cap(typed, it) } }
        // rzadkie słowo na -l, a z „ł” częsty czasownik: znal → znał; stal, szal, oddal to osobne słowa (częste są też ich odmiany)
        if (!moje && w !in m && lang == "pl" && w.length >= 4 && w.last() == 'l' && listOf("em", "ą", "a", "ić").none { w + it in m }) foldAll?.get(fold(w))?.filter { it.rank < 20000 && it.word.last() == 'ł' }?.minByOrNull { it.rank }?.let { return cap(typed, it.word) }
        if (!moje && lang == "pl" && w.all { it.code < 128 }) foldAll?.get(fold(w))?.let { fq ->
            val prog = if (poprawne && foreign?.containsKey(w) != true) 300 else 5000   // poprawna polska forma (druga, decyzje) zmieniana tylko na bardzo częste słowo (tez → też); słowo angielskie albo nieznane (slow, byc) – na średnio częste (słów)
            val cz = if (fq.any { it.word == w }) null else fq.filter { it.word != w && it.rank < prog }.minByOrNull { it.rank }
            if (cz != null) return cap(typed, mnoga(cz.word))
        }
        // 🧠 SI (bez internetu): słowo poprawne, ale niepasujące do Twojego zdania – po „wkurwia” piszesz „mnie”, nie „minie”; tylko z Twojej nauki (para słów ≥ 5 razy), sąsiad o jedną literę
        if (!moje) kontekstSi(w, m)?.let { return cap(typed, it) }
        // poprawna polska forma spoza listy częstych słów (wstawiało, niezaplanowany, pulpicie) - bez zmian; rzadkie słowo obok bardzo częstego (wlanie / właśnie) - poprawka jak dotąd
        full?.let { if (w !in m && it.known(w) && !nearCommon(w, f)) return null }
        if (w.length >= 5 && w.startsWith("ni") && (w == "niema" || full?.known(w) != true) && (w.startsWith("nie") || foldAll?.containsKey(fold(w)) == false)) {   // też bez „e” (tylko nieznane słowo - nikogo, nigdy zostają): niwiem -> nie wiem (nie „ni wiem”)
            val rest = w.substring(if (w.startsWith("nie")) 3 else 2)
            val restOk = foldAll?.get(fold(rest))?.filter { it.rank < 4000 && (it.word == rest || w !in m) }?.minByOrNull { if (it.word == rest) -1.0 else score(it) }?.word
            if (restOk != null && (isVerbish(restOk) || foldAll?.containsKey(fold(w)) != true)) return (if (typed[0].isUpperCase()) "Nie " else "nie ") + restOk
        }
        val znane = foldAll?.containsKey(fold(w)) == true
        if (w in m || (poprawne || !znane || full == null) && imperative(w, m)) return null   // budowe → budowę, zamknąc → zamknąć (nie „odmiana” od „bud”, „zamkną”)
        // podwójna pierwsza litera (wwyglądało, zzmianę, pproszę) - klawisz odbity dwa razy, nie „w wyglądało”
        if (!poprawne && !anyRank && w.length >= 4 && w[0] == w[1] && (!znane || foldAll?.get(fold(w.substring(1)))?.any { it.word == w.substring(1) && it.rank < 300 } == true)) {
            val v = w.substring(1); val vr = if (v in m || full?.known(v) == true) v else correct(v, null, false, false)?.lowercase()
            if (vr != null && (vr == v || dist(fold(v), fold(vr), 3) <= 2)) return cap(if (typed.substring(1).all { it.isUpperCase() }) typed else typed.substring(0, 1) + v, polite(vr))
        }
        // poprawne słowo z pełnego słownika, brakuje tylko polskich znaków (zaburzac → zaburzać, modulow → modułów) - przed zgadywaniem innych słów
        if (!znane && !poprawne && !anyRank && w.length >= 4) full?.ogonki(w) { v -> foldAll?.get(fold(v))?.minOfOrNull { it.rank } ?: 500000 }?.let { return cap(typed, it) }
        // skrót: WERSALIKI (LUFS, CPU, RAM) albo bez samogłosek (msvc, ddns) - poza polskimi znakami bez zgadywania
        if (!znane && !anyRank && (typed.all { it.isUpperCase() } || w.length <= 5 && w.none { it in "aeiouyąęó" })) return null
        // imiesłów bez polskich znaków: psujac -> psując, robiac -> robiąc (gdy jest „psują”)
        if (w.length >= 5 && w.endsWith("ac") && !bezok(w, m) && w.dropLast(2) + "ą" in m) return cap(typed, w.dropLast(2) + "ąc")
        if (split && w.length >= 4 && !anyRank && foldAll?.containsKey(w.map(::baseKey).joinToString("")) != true && full?.known(w) != true) {   // poprawne słowo (przycięcia) - nie rozdzielać
            // sklejone dwa znane słowa (otym -> o tym, nastole -> na stole, sietak -> się tak) - przed poprawianiem liter
            val all = foldAll; var sp: String? = null; var sk = Int.MAX_VALUE
            for (i in 1..minOf(6, w.length - 2)) {   // najczęstsza para: jakto -> jak to (nie „ja kto”)
                val l = all?.get(fold(w.substring(0, i)))?.filter { it.rank < 300 }?.minByOrNull { it.rank } ?: continue
                val r = all[fold(w.substring(i))]?.filter { it.rank < (if (w.length - i < 3) 300 else 120000) }?.minByOrNull(::score) ?: continue   // robiac - nie „robi ac”
                if (l.rank + r.rank < sk) { sk = l.rank + r.rank; sp = l.word + " " + r.word }
            }
            // jedna literówka w częstym słowie wygrywa z rozdzieleniem (wlanie -> właśnie, nie „w lanie”)
            var one: Entry? = null; variants(w.map(::baseKey).joinToString("")) { v -> f[v]?.let { e -> if (e.rank < 20000 && (one == null || e.rank < one!!.rank)) one = e } }
            if (sp != null && one == null) return cap(typed, sp)
        }
        synchronized(ownFold) { if (ownFold.containsValue(w)) return null }
        val fw = w.map(::baseKey).joinToString("")
        var best: Entry? = foldAll?.get(fw)?.minByOrNull(::score) ?: f[fw]
        val ownSame = synchronized(ownFold) { ownFold[fw] }
        if (best == null && ownSame != null && ownSame != w) best = Entry(ownSame, "", 3000)
        // podwójna litera wciśnięta przypadkiem (kottek -> kotek) - przed zamianą litery na sąsiednią (nie „kostek”)
        if (best == null && w.length >= 4) for (i in 0 until fw.length - 1) if (fw[i] == fw[i + 1]) f[fw.removeRange(i, i + 1)]?.let { e -> if (e.rank < 60000 && (best == null || score(e) < score(best!!))) best = e }
        if (best == null && w.length >= 4) {
            // ostatnia litera zwykle wpisana dobrze: dzialc -> działać (nie działce)
            var bk = Double.MAX_VALUE
            variants(fw) { v -> val e = f[v]; if (e != null && (anyRank || e.rank < (if (w.length == 4) 5000 else 15000) && !brzydkie(e.word))) { val key = score(e) * (if (v.last() == fw.last()) 1.0 else 50.0); if (key < bk) { bk = key; best = e } } }
        }
        if (best == null && w.length == 3 && !anyRank && full?.known(w) != true)   // krótkie nieznane słowo: tylko pominięta litera w bardzo częstym słowie (pna -> pana)
            for (i in 1 until fw.length) for (c in 'a'..'z') f[fw.substring(0, i) + c + fw.substring(i)]?.let { e -> if (e.rank < 1000 && (best == null || e.rank < best!!.rank)) best = e }
        if (best == null && w.length >= 6 && !anyRank) {
            // dłuższe słowo: najbliższe znane słowo (także rzadsze): jedna pomyłka (windos -> windows) albo dwie, gdy zgadza się początek
            // (literokem -> literówek; dobre słowo spoza słownika, np. kompiluje, zostaje)
            val idx = byLen ?: HashMap<Int, ArrayList<Pair<String, Entry>>>().also { m -> f.forEach { (k, e) -> m.getOrPut(k.length) { ArrayList() }.add(k to e) }; byLen = m }
            var bd = 5; var bl = 0   // w połówkach: do 2 pomyłek (4), pomyłka o sąsiedni klawisz = pół
            // odmiana znanego słowa spoza słownika (pulpicie od „pulpit”) - przy dwóch pomyłkach bez samej poprawki
            val stem = fw.take(maxOf(5, fw.length - 3)); val stemKnown = fw.length >= 7 && f.keys.any { it.startsWith(stem) }
            for (len in fw.length - 1..fw.length + 1) for ((k, e) in idx[len] ?: continue) {
                if (k[0] != fw[0] && !adj(k[0], fw[0]) || e.rank >= 120000 || brzydkie(e.word)) continue
                val d = dist(fw, k, minOf(bd + 1, 5))
                if (d > 2 && (e.rank >= 20000 || dist(fw, k, 9, false) > 4)) continue   // dwie pomyłki - tylko częste słowo i naprawdę dwie litery (nucbox to nie „nachos”)
                // dwie pomyłki „nie obok” (kompiluje / kombinuje) - tylko przy zgodnym początku albo końcówce (idelelnie -> idealnie)
                if (d > 2 && d - dist(fw, k, 9, false) / 2 >= 2 && fw.commonPrefixWith(k).length * 2 < fw.length && fw.commonSuffixWith(k).length < 4) continue
                // remis: ta sama długość (zamiana litery) przed brakiem / nadmiarem, potem częstsze
                if (d > 2 && stemKnown) continue
                if (d < 5 && (d < bd || (d == bd && (k.length == fw.length) > (bl == fw.length) || d == bd && (k.length == fw.length) == (bl == fw.length) && score(e) < score(best!!)))) { bd = d; best = e; bl = k.length }
            }
        }
        if (best == null && w.length >= 4 && !anyRank) {
            // dwie pomyłki palca: litera sąsiada na klawiaturze + jedna inna (eicej -> więcej) - tylko bardzo częste słowa
            val abc = "abcdefghijklmnopqrstuvwxyz"
            fun cand(v: String) { val e = f[v]; if (e != null && e.rank < (if (w.length >= 6) 15000 else 3000) && !brzydkie(e.word) && (best == null || score(e) < score(best!!))) best = e }
            for (i in fw.indices) for (nb in near(fw[i])) {
                val x = fw.substring(0, i) + nb + fw.substring(i + 1)
                for (j in 0..x.length) {
                    if (j < x.length) { cand(x.removeRange(j, j + 1)); if (j != i) for (c in abc) if (c != x[j]) cand(x.substring(0, j) + c + x.substring(j + 1)) }
                    for (c in abc) cand(x.substring(0, j) + c + x.substring(j))
                }
            }
        }
        if (best == null && split && w.length >= 6 && !anyRank && !poprawne && lang == "pl") przestawione(w, 60000)?.let { best = Entry(it, "", 3000) }
        if (best == null && split && w.length >= 5 && !anyRank && full?.known(w) != true && full?.suggest(w) { 500000 }?.let { dist(fold(w), fold(it), 5) <= 4 } != true) {   // słowo z literówkami (domyslne) - całe, nie „do myślę”
            // sklejone słowa (michodziloe -> mi chodziło): częste krótkie słowo + znane albo poprawione słowo
            for (i in 2..minOf(4, w.length - 3)) {   // z poprawką drugiej części tylko po dłuższym słowie (mi chodziło; nie „o danielowi”)
                val l = w.substring(0, i)
                if ((foldAll?.get(fold(l))?.firstOrNull { it.word == l }?.rank ?: Int.MAX_VALUE) >= 300) continue
                val r = w.substring(i)
                val rw = if (r in m) r else correct(r, keep, false, false)?.lowercase()?.takeIf { !it.contains(' ') && (it == r || dist(fold(r), fold(it), 3) <= 2) } ?: continue   // druga część tylko z jedną literówką (microsoft - nie „mi dorosły”)
                return cap(typed, "$l $rw")
            }
        }
        if (best == null && !anyRank && w.length >= 4) full?.let { h ->   // literówka w rzadszym słowie spoza listy (wstwaialo -> wstawiało): pełny słownik, częstsze słowo z listy wygrywa
            val sg = h.suggest(w) { v -> (foldAll?.get(fold(v))?.minOfOrNull(::score)?.toInt() ?: 500000) * (if (innaLitera(w, v)) 4 else 1) }
            if (sg != null && sg != w && !brzydkie(sg) && (w.length >= 6 || foldAll?.containsKey(fold(sg)) == true)) best = Entry(sg, "", 3000)
        }
        val b = best ?: return null
        if (b.word == w) return null
        // 🇬🇧 literówka w angielskim słowie: częstsze angielskie o jedną literę wygrywa z rzadszym polskim (machien → machine, nie „machinę”; valut → vault, nie „salut”);
        // zapis obcy polszczyźnie (sh-, v, x, q) nie zamienia się w rzadsze polskie słowo ani w inne angielskie (shadery, shaderów i shader zostają, nie „spacery”, „shade”)
        val fob = foreign; val pf = fold(b.word)
        if (!poprawne && !anyRank && lang == "pl" && pf != fw && fob != null) {
            val pr = minOf(foldAll?.get(pf)?.minOfOrNull { it.rank } ?: 500000, fob[b.word] ?: 500000); val pd = dist(fw, pf, 9)   // polskie i angielskie naraz (windows)
            val obcy = pr > 5000 && (w.startsWith("sh") && !pf.startsWith("sch") || w == fw && w.any { it in "vxq" } && pd > 1 && !odbity(fw, pf))
            var ob: String? = null; var or = Int.MAX_VALUE
            fun o(v: String, waga: Int = 10) { val n = (fob[v] ?: return) * waga / 10; if (n < or) { or = n; ob = v } }
            if (w.length >= 5 && pr > 12000 && w == fw) for (i in 0..fw.length) {   // słowo z polską literą nie jest angielskie
                if (i + 1 < fw.length) o(fw.substring(0, i) + fw[i + 1] + fw[i] + fw.substring(i + 2), 1)   // przestawione litery - najczęstsza pomyłka
                if (obcy) continue
                if (i < fw.length) o(fw.removeRange(i, i + 1))
                for (c in 'a'..'z') { o(fw.substring(0, i) + c + fw.substring(i)); if (i < fw.length && c != fw[i]) o(fw.substring(0, i) + c + fw.substring(i + 1)) }
            }
            ob?.let { x -> if (or < pr / 3) { val od = dist(fw, x, 9); if (od < pd || od == pd && pd > 1) return cap(typed, x) } }   // remis o sąsiedni klawisz - polskie (audut → audyt)
            if (obcy) return null
        }
        if (poprawne && fold(b.word) == fold(w)) return null   // poprawne słowo nie zmienia końcówki (druga → drugą)
        val r = polite(mnoga(b.word))
        if (typed.length > 1 && typed.all { it.isUpperCase() }) return r.uppercase()
        return cap(typed, r)
    }

    // 🇬🇧/🇺🇸 angielski: pisownia brytyjska albo amerykańska regułami (colour/color, realise/realize, centre/center, catalogue/catalog) -
    // tylko gdy druga forma jest w słowniku; bez list słów
    fun enVariant(word: String, uk: Boolean): String? {
        val w = word.lowercase(); if (w.length < 5 || !inMain(w)) return null
        val rules = if (uk) listOf("or" to "our", "ors" to "ours", "ize" to "ise", "izes" to "ises", "ized" to "ised", "izing" to "ising", "ization" to "isation", "yze" to "yse", "ter" to "tre", "ters" to "tres", "og" to "ogue")
            else listOf("our" to "or", "ours" to "ors", "ise" to "ize", "ises" to "izes", "ised" to "ized", "ising" to "izing", "isation" to "ization", "yse" to "yze", "tre" to "ter", "tres" to "ters", "ogue" to "og")
        for ((from, to) in rules) if (w.endsWith(from) && (w.length >= 7 || !(from.contains('z') || from.startsWith("is")))) {   // krótkie (prize, seize) bez zmian
            val v = w.dropLast(from.length) + to; if (v != w && inMain(v)) return cap(word, v)
        }
        return null
    }

    // spacja: poprawka, a gdy jej nie ma - dokończenie widoczne w pasku propozycji (klawi -> klawiatura)
    fun complete(typed: String, keep: Collection<String>? = null): String? {
        if (keep == null || typed.lowercase() !in keep) prev?.let { p -> synchronized(myFix) { myFix[p.lowercase() + " " + typed.lowercase()] } }?.let { return cap(typed, it) }   // Twoja poprawka w tym miejscu zdania - przed dokańczaniem
        if (sklej(prev, typed) != null) return null   // „s iecią” - połączy joinPair, nie „cięcia”
        val fix = correct(typed, keep)
        if (fix != null && (fix.contains(' ') || fold(fix) == fold(typed))) return fix
        val m = main ?: return fix
        if (typed.length < 3 || !typed.all { it.isLetter() }) return fix
        val w = typed.lowercase()
        if (keep != null && w in keep) return fix
        if (imperative(w, m)) return fix   // naprawiaj - dobre słowo, bez dokańczania do „naprawiają”
        if (full?.known(w) == true || typed.all { it.isUpperCase() } || lang == "pl" && foreign?.containsKey(w) == true) return fix   // poprawne słowo (jaka), skrót (LUFS) i angielskie (the) - bez dokańczania do innego
        synchronized(ownFold) { if (ownFold.containsValue(w)) return fix }
        val p = predict(typed, false, 3).firstOrNull { it.length > typed.length && !brzydkie(it.lowercase()) && fold(it).startsWith(fold(w)) } ?: return fix
        val all = foldAll ?: return fix
        val ownP = synchronized(ownFold) { ownFold.containsValue(p.lowercase()) }
        val pl = all[fold(p)] ?: return if (ownP) p else fix
        val pe = pl.minByOrNull(::score)!!; if (pe.rank >= (if (w.length == 3) 1000 else 10000) && !ownP && runCatching { useCount?.invoke(pe.word) ?: 0 }.getOrDefault(0) < 3) return fix   // rzadkie słowo (andro → andromeda) - nie zgadujemy, chyba że sam go używasz
        // brakująca albo pomylona (sąsiedni klawisz) litera częstego słowa wygrywa z dokończeniem rzadszego: zarz -> zaraz (nie zarzuty), orzez -> przez (nie orzeźwiające); komp -> komputer zostaje
        if (fix != null && (fix.length == typed.length + 1 || fix.length == typed.length)) all[fold(fix)]?.minByOrNull(::score)?.let { if (score(it) <= score(pe)) return fix }
        if (w in m) {
            val we = all[fold(w)]?.firstOrNull { it.word == w }
            if (we == null || score(we) < 5000 || score(pe) * 4 > score(we)) return fix
        }
        return p
    }

    // wątpliwość: do 3 propozycji - polskie znaki albo jedna litera, także rzadkie słowa
    fun suggest(typed: String, keep: Collection<String>? = null, count: Int = 3): List<String> {
        val res = ArrayList<String>()
        if (words == null || typed.length < 3 || !typed.all { it.isLetter() }) return res
        val w = typed.lowercase()
        if (keep != null && w in keep) return res
        if (!index()) return res
        val f = fold!!; if (w in main!! || imperative(w, main!!)) return res
        val fw = w.map(::baseKey).joinToString("")
        val found = HashMap<String, Entry>()
        f[fw]?.let { found[it.word] = it }
        variants(fw) { v -> f[v]?.let { found[it.word] = it } }
        if (found.isEmpty() && fw.length >= 6) {
            // dużo błędów (interezuskdal): najbliższe słowa tylko jako propozycje - bez zamiany
            if (byLen == null) correct("xxxxxxx")
            val near = ArrayList<Pair<Int, Entry>>()
            for (len in fw.length - 2..fw.length + 2) for ((k, e) in byLen?.get(len) ?: continue) {
                if (k[0] != fw[0] && !adj(k[0], fw[0]) || e.rank >= 120000) continue
                val d = dist(fw, k, 9); if (d < 9) near.add(d to e)
            }
            near.sortedWith(compareBy({ it.first }, { score(it.second) })).take(count).forEach { res.add(cap(typed, it.second.word)) }
            return res
        }
        found.values.sortedBy(::score).take(count).forEach { res.add(cap(typed, it.word)) }
        return res
    }

    // pasek propozycji: inne formy słowa (droga -> drogą) i dokończenia (klaw -> klawiatura)
    fun predict(typed: String, done: Boolean, count: Int = 3): List<String> {
        val res = ArrayList<String>()
        if (words == null || typed.isEmpty() || !typed.all { it.isLetter() }) return res
        if (!index()) return res
        val all = foldAll ?: return res; val sf = sortedFold ?: return res; val se = sortedEntry!!
        val w = typed.lowercase(); val fw = fold(w)
        fun add(x: String) { if (x != w && x !in res && res.size < count) res.add(x) }
        all[fw]?.sortedBy(::score)?.forEach { add(it.word) }
        synchronized(ownFold) { ownFold[fw] }?.let { add(it) }
        if (!done && fw.length >= 2 && res.size < count) {
            val mm = main
            val userWords = ArrayList<Pair<String, Int>>()
            learnedEach?.invoke { k, n -> if (n >= 2 && k.length > fw.length && k[0].let(::baseKey) == fw[0] && (mm == null || k !in mm) && fold(k).startsWith(fw)) userWords.add(k to n) }
            userWords.sortedByDescending { it.second }.take(3).forEach { add(it.first) }
            synchronized(recent) { recent.toList().asReversed().filter { it.length > fw.length && fold(it).startsWith(fw) }.take(2) }.forEach { add(it) }   // 🕘 ostatnio użyte (najnowsze najpierw)
            var lo = 0; var hi = sf.size
            while (lo < hi) { val mid = (lo + hi) / 2; if (sf[mid] < fw) lo = mid + 1 else hi = mid }
            val comp = ArrayList<Entry>()
            var i = lo
            while (i < sf.size && i < lo + 4000 && sf[i].startsWith(fw)) { if (sf[i].length > fw.length) comp.add(se[i]); i++ }
            comp.sortedBy(::score).forEach { add(it.word) }
            synchronized(ownFold) { ownFold.filter { it.key.startsWith(fw) && it.key.length > fw.length }.values.sorted() }.forEach { add(it) }
        }
        if (typed[0].isUpperCase()) for (i in res.indices) res[i] = res[i][0].uppercaseChar() + res[i].substring(1)
        return res
    }

    fun isTypo(w: String) = w.isNotEmpty() && (isMisspelling(w) || w.none { it in "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ" } && correct(w, null, true) != null)
    fun isMisspelling(w: String): Boolean { val c = if (w.isEmpty()) null else correct(w); return c != null && (c.contains(' ') || czesteBezOgonkow(w)) }   // także tez, byc, sie: cofnięcie działa tylko ten raz

    private val verbs = setOf("ma", "jest", "są", "może", "musi", "chce", "wie", "będzie", "było", "trzeba", "wolno", "umie", "zna", "lubi", "widzi", "mówi", "robi", "idzie", "je", "pije", "śpi", "daje", "da", "żyje", "działa", "pasuje", "wiadomo", "warto", "boli", "mam", "wiem", "umiem", "jem", "dam", "znam", "chcę", "mogę", "lubię", "rozumiem", "pamiętam")
    fun isVerbish(w0: String): Boolean {
        if (w0.isEmpty()) return false
        val w = w0.lowercase()
        return w in verbs || listOf("ć", "ł", "ła", "ło", "li", "ły", "my", "cie", "sz", "ę", "em", "am").any { w.endsWith(it) && w.length > it.length + 1 }
    }

    private val phraseFix = mapOf(
        "napewno" to "na pewno", "narazie" to "na razie", "wogole" to "w ogóle", "poprostu" to "po prostu", "naprzyklad" to "na przykład",
        "conajmniej" to "co najmniej", "conajwyzej" to "co najwyżej", "spowrotem" to "z powrotem", "zpowrotem" to "z powrotem", "wkoncu" to "w końcu",
        "napoczatku" to "na początku", "wszczegolnosci" to "w szczególności", "pozatym" to "poza tym", "wrazie" to "w razie",
        "nazewnatrz" to "na zewnątrz", "dowidzenia" to "do widzenia", "naszczescie" to "na szczęście", "przedewszystkim" to "przede wszystkim",
        "ztad" to "stąd", "zkad" to "skąd", "pokolei" to "po kolei", "iw" to "i w")
    private val polite = setOf("ty", "ci", "cię", "ciebie", "tobie", "tobą", "twój", "twoja", "twoją", "twoje", "twojego", "twojej", "twojemu", "twoim", "twoich", "twoimi")
    private fun polite(r: String) = if (r in polite) r[0].uppercaseChar() + r.substring(1) else r
    private val pairFix = mapOf(
        "na prawde" to "naprawdę", "na przeciwko" to "naprzeciwko", "na przeciw" to "naprzeciw", "z posrod" to "spośród", "z pod" to "spod",
        "z nad" to "znad", "po mimo" to "pomimo", "z reszta" to "zresztą", "na reszcie" to "nareszcie", "do okola" to "dookoła", "z poza" to "spoza", "milo byc" to "miało być", "w tedy" to "wtedy",
        "since fiction" to "science fiction", "sience fiction" to "science fiction", "scene fiction" to "science fiction", "panel sterownia" to "panel sterowania", "panelu sterownia" to "panelu sterowania", "cos nowotarskiego" to "coś nowatorskiego", "poddaj kolejnosc" to "podaj kolejność", "zbyt ekranu" to "zrzut ekranu", "rzut ekranu" to "zrzut ekranu", "rzuty ekranu" to "zrzuty ekranu", "rzutow ekranu" to "zrzutów ekranu", "rzutu ekranu" to "zrzutu ekranu", "oczy mowie" to "o czym mówię", "oczy mowisz" to "o czym mówisz")
    fun joinPair(prev: String?, word: String?): String? {
        if (prev.isNullOrEmpty() || word.isNullOrEmpty()) return null
        val j = pairFix[fold(prev) + " " + fold(word)] ?: return caseFix(prev, word) ?: zgoda(prev, word) ?: literowka(prev, word) ?: odstep(prev, word)
        return cap(prev, j)
    }
    // 📐 zgoda przymiotnika z rzeczownikiem (te same reguły co na Windows): kolejna próbę → kolejną próbę, paczkę najnowsza → paczkę najnowszą, te grafikę → tę grafikę, są różnicę → są różnice.
    // Bez list form: przymiotnik = istnieje „kolejny” i „kolejnego”, rzeczownik na -ę = istnieje „próba” i nie jest to czasownik (proszę, wolę, robię)
    private fun jest(w: String) = main?.contains(w) == true || full?.known(w) == true
    private fun przymiotnik(r: String) = r.length >= 2 && !r.endsWith("ąc") && (r in setOf("moj", "twoj", "swoj", "jedn") || (jest(r + "ego") || jest(r + "iego")) && (jest(r + "y") || jest(r + "i") || jest(r)))
    private fun rzeczownikE(w: String): Boolean { if (w.length < 4 || w.last() != 'ę' || w == "trochę") return false; val r = w.dropLast(1); return jest(r + "a") && listOf("isz", "esz", "ysz", "sz", "asz").none { jest(r + it) } }
    private val mnogie = setOf("są", "te", "tamte", "dwie", "trzy", "cztery", "obie", "wszystkie", "niektóre", "różne", "jakieś"); private val liczebniki = setOf("są", "dwie", "trzy", "cztery")
    private val niePoRz = setOf("która", "jaka", "sama", "moja", "twoja", "swoja", "nasza", "wasza", "każda", "inna", "żadna", "druga", "jedna", "cała", "nowa", "dobra", "pewna", "taka")   // „aplikacje, która…”, „opcje, każda…” - zaczynają nową myśl
    private fun liczbaMnoga(r: String) = listOf("e", "y", "i").map { r + it }.firstOrNull(::jest)   // różnice, godziny, książki
    private fun zgoda(prev: String, word: String): String? {
        val p = prev.lowercase(); val w = word.lowercase()
        if (lang != "pl" || full == null || p.length < 2 || w.length < 3 || !p.all { it.isLetter() } || !w.all { it.isLetter() }) return null
        val pr = p.dropLast(1); val wr = w.dropLast(1)
        fun wielka(z: String, x: String): String { return if (z[0].isUpperCase()) x[0].uppercaseChar() + x.substring(1) else x }
        fun a(x: String, y: String) = wielka(prev, x) + " " + wielka(word, y)
        if (w.last() == 'ę') {
            if (!rzeczownikE(w)) return null
            if (p == "te") return a("tę", w)
            if (p in liczebniki) liczbaMnoga(wr)?.let { return a(p, it) }
            return if (p.last() == 'a' && p !in setOf("sama", "dobra", "pewna") && !brzydkie(p) && przymiotnik(pr) && jest(pr + "ą")) a(pr + "ą", w) else null   // „dobra, paczkę wysłałem” - dobra = zgoda, nie przymiotnik
        }
        // swoją animacje → swoją animację; animacje powitalna → animację powitalną
        if (w.last() == 'e' && p.last() == 'ą' && rzeczownikE(wr + "ę") && przymiotnik(pr) && jest(pr + "a")) return a(p, wr + "ę")
        if (w.last() == 'a' && p.endsWith("cje") && rzeczownikE(pr + "ę") && w !in niePoRz && przymiotnik(wr) && jest(wr + "ą")) return a(pr + "ę", wr + "ą")
        return if (w.last() == 'a' && (p == "tę" || rzeczownikE(p)) && w != "sama" && przymiotnik(wr) && jest(wr + "ą")) a(p, wr + "ą") else null
    }
    // literówki widoczne dopiero z poprzednim słowem (te same reguły co na Windows): prze program → przez program, s iecią → siecią, do klepu → do sklepu, w senie → w sensie
    private val poPrze = setOf("do", "na", "ku", "w", "we", "naprzód", "dalej", "wciąż", "się", "przed", "i", "a")   // „tłum prze do przodu” - prawdziwe „prze”
    private fun sklej(prev: String?, word: String): String? {   // sama spółgłoska i nieistniejące słowo, razem dobre: spacja w środku słowa
        if (lang != "pl" || full == null || prev?.length != 1 || word.length < 3 || !prev[0].isLetter() || prev[0].lowercaseChar() in "aiouwz" || !word.all { it.isLowerCase() }) return null
        return if (!jest(word) && foreign?.containsKey(word) != true && jest(prev.lowercase() + word)) prev + word else null
    }
    private fun literowka(prev: String, word: String): String? {
        sklej(prev, word)?.let { return it }
        val p = prev.lowercase(); val w = word.lowercase(); val all = foldAll; if (lang != "pl" || full == null || all == null || !w.all { it.isLetter() }) return null
        if (p == "prze") return if (w.length < 3 || w in poPrze || jest(p + w)) null else (if (prev[0].isUpperCase()) "Przez " else "przez ") + word
        // po przyimku: rzadkie słowo spoza listy częstych, a z jedną brakującą literą bardzo częste; nie na końcu (o pomoc - nie „o pomocy”)
        if (w.length < 4 || w == "tylu" || p !in przyimki || main?.contains(w) == true || !jest(w) || pairCount("$p $w") >= 2 || synchronized(ownFold) { ownFold.containsValue(w) }) return null   // tak piszesz albo to Twoje słowo - zostaje
        var b: String? = null; var br = 3000
        for (i in w.indices) for (c in "aąbcćdeęfghijklłmnńoóprsśtuwyzźż") { val v = w.substring(0, i) + c + w.substring(i); all[fold(v)]?.firstOrNull { it.word == v }?.let { e -> if (e.rank < br) { br = e.rank; b = v } } }
        return b?.takeIf { !brzydkie(it) }?.let { prev + " " + cap(word, it) }
    }
    // wpisane bez ogonków po słowie w liczbie mnogiej: są roznice → różnice (nie „różnicę”), nowe piosenki…
    private fun mnoga(r: String): String {
        val p = prev?.lowercase(); if (lang != "pl" || p.isNullOrEmpty() || r.length < 4 || r.last() != 'ę' || !(p in mnogie || p.length > 3 && p.last() == 'e' && przymiotnik(p.dropLast(1))) || !rzeczownikE(r)) return r
        val rd = r.dropLast(1); return if (p in liczebniki) liczbaMnoga(rd) ?: r else if (jest(rd + "e")) rd + "e" else r
    }
    // odstęp o jedną literę za późno: tom iec → to mieć - tylko gdy drugie „słowo” nic nie znaczy, a po przesunięciu oba są częste
    private fun odstep(prev: String, word: String): String? {
        val w = word.lowercase(); val p = prev.lowercase(); val all = foldAll ?: return null
        if (lang != "pl" || w.length < 2 || p.length < 2 || !word.all { it.isLowerCase() } || !p.all { it.isLetter() } || all.containsKey(fold(w)) || full?.known(w) == true || foreign?.containsKey(w) == true) return null
        if (synchronized(ownFold) { ownFold.containsKey(fold(w)) }) return null
        val a = all[fold(p.dropLast(1))]?.minByOrNull { it.rank } ?: return null; val b = all[fold(p.last() + w)]?.minByOrNull { it.rank } ?: return null
        return if (a.rank < 300 && b.rank < 5000) cap(prev, a.word) + " " + b.word else null
    }
    // przypadek po przyimku (kontekst): poza / przed / nad / pod / między łączą się z narzędnikiem, nigdy z dopełniaczem na -u:
    // poza domu -> poza domem, przed sklepu -> przed sklepem (tylko gdy forma na -em jest w słowniku)
    private val zNarzednikiem = setOf("poza", "przed", "przede", "nad", "nade", "pod", "pode", "między")
    private fun caseFix(prev: String, word: String): String? {
        val w = word.lowercase()
        if (prev.lowercase() !in zNarzednikiem || w.length < 3 || !w.endsWith("u") || !word.all { it.isLetter() }) return null
        val v = w.dropLast(1) + "em"; if (!inMain(v)) return null
        return prev + " " + cap(word, v)
    }

    // "nie" + słowo pisane razem (nie dobry -> niedobry) - propozycja
    fun joinNie(prev: String?, word: String?): String? {
        val m = main ?: return null
        if (word.isNullOrEmpty() || !prev.equals("nie", true) || !word.all { it.isLetter() }) return null
        val j = "nie" + word.lowercase()
        return if (j in m && !isVerbish(word)) (if (prev!![0].isUpperCase()) "N" + j.substring(1) else j) else null
    }

    private val commaBefore = setOf("że", "żeby", "aby", "bo", "ale", "lecz", "gdyż", "ponieważ", "jeśli", "jeżeli", "chociaż", "choć", "czyli", "a", "więc", "zatem", "natomiast", "gdy", "kiedy", "gdzie", "dlaczego", "jakby", "gdyby", "zanim", "dopóki", "póki", "odkąd", "dokąd", "skąd", "czemu", "jakoby",
        "który", "która", "które", "którego", "której", "któremu", "którym", "którą", "których", "którzy", "którymi")
    private val poCzasowniku = setOf("jak", "czy", "co", "ile", "kto", "kogo", "komu", "kim", "czym", "czego", "by", "jaki", "jaka", "jakie", "jakim", "jakiego", "jakiej")
    private val noCommaAfter = setOf("mimo", "pomimo", "chyba", "zwłaszcza", "tylko", "dlatego", "tak", "podczas", "zanim", "nim", "przy", "po", "w", "z", "na", "do", "o", "od", "za", "przez", "dla", "u", "tam", "wtedy", "zawsze", "nawet", "właśnie", "jak", "jakby", "kiedy", "gdy", "gdzie", "dlaczego", "więc", "zatem", "natomiast",
        "i", "a", "oraz", "lub", "albo", "czy", "ani", "ni", "bądź", "że", "bo", "ale", "aby", "żeby", "lecz", "co", "niż")   // bez „to”: „chodzi o to, że”
    private val zeHeads = setOf("myślę", "myśli", "myślisz", "myślał", "myślała", "myśleliśmy", "wiem", "wiesz", "wie", "wiemy", "wiedział", "wiedziała",
        "mówię", "mówi", "mówisz", "mówił", "mówiła", "mówią", "powiem", "powiedział", "powiedziała", "powiedziałem", "powiedziałam", "sądzę", "sądzi", "uważam", "uważa", "uważasz",
        "czuję", "widzę", "widać", "widzisz", "słyszę", "słyszałem", "słyszałam", "nadzieję", "wydaje", "wydawało", "okazało", "okazuje", "pamiętam", "pamiętaj", "zapomniałem", "zapomniałam",
        "cieszę", "obiecuję", "obiecałem", "twierdzi", "twierdzę", "przyznaję", "wierzę", "wątpię", "rozumiem", "napisał", "napisała", "pisze", "dowiedziałem", "dowiedziałam",
        "prawda", "pewnie", "jasne", "ważne", "możliwe", "szkoda", "dobrze", "fakt", "znaczy", "chodzi", "tak", "chyba", "mimo", "pomimo", "to", "dlatego", "zwłaszcza", "tylko", "się", "sam", "sama")
    fun zeNow(ze: String, prev: String?): String? {
        if (!ze.equals("ze", true) || prev.isNullOrEmpty() || !prev.all { it.isLetter() }) return null
        if (prev.lowercase() !in zeHeads && !isVerbish(prev)) return null
        if (pairCount(prev.lowercase() + " ze") > pairCount(prev.lowercase() + " że")) return null
        return if (ze[0].isUpperCase()) "Że" else "że"
    }

    // "ze" zamiast "że" rozpoznane po następnym słowie; przyimek zostaje (ze mną, ze szkoły)
    private val poZe = listOf("a", "ą", "y", "i", "u", "ej", "ego", "ych", "ich", "ów", "em", "im", "ym")
    private val zePrzed = setOf("skoro", "znowu", "znów", "zwłaszcza", "wróci", "wraca", "wstawia", "wskakuj", "wzywa", "włącza", "włączy", "wyłączy", "sprawdza", "sprawdzi", "spotka", "spotyka", "spada", "spowalnia", "sprawi", "sprawia", "skończy", "skacze", "stoi", "stawia", "strzela", "szuka", "szkodzi", "słucha", "słyszy", "służy", "zgadza", "zgodzi", "zgłasza", "zdarza", "zdarzy", "zmienia", "zmieni", "znika", "zniknęli", "znaczy", "znajdzie", "zrobi", "zwraca", "zwróci", "zdąży", "zbliża", "świeci", "zna", "śpi", "zwalnia")
    fun zeAsZe(ze: String, next: String?, before: String?): String? {
        if (!ze.equals("ze", true) || next.isNullOrEmpty() || !next.all { it.isLetter() }) return null
        val n = next.lowercase(); val v = "aąeęioóuy"; val nf = fold(n)
        var prep = nf == "mna" || n == "mnie" || nf == "soba" ||   // ze mną, ze sobą - także bez ogonków; „że sobie” to zawsze „że”
            n.startsWith("wszystk") && n != "wszystko" && n != "wszystkie" ||
            n.length > 1 && n[0] in "szśźżwfł" && n[1] !in v && !n.startsWith("wszys") && (n[0] != 'w' || n[1] in "szłrnśżź") &&
            listOf("ł", "łem", "łam", "łeś", "łaś", "ć", "ę", "sz", "my", "cie", "ają", "ują", "eją", "iła", "yła", "ęła", "ili", "yli", "ęli", "iły", "yły").none { n.endsWith(it) } && n !in zePrzed && poZe.any { n.endsWith(it) }
        // pewne z gramatyki - nauka tego nie zmienia (jak na Windows)
        val pewnePrep = prep && (nf == "mna" || nf == "soba" || listOf("u", "ej", "ego", "ych", "ich", "ami", "imi", "ymi", "im", "ym", "em").any { n.endsWith(it) })
        val pewneZe = !prep && (n[0] in v || n.length > 1 && n[1] in v && n[0] !in "szśźż" || nf == "sie" || nf == "sobie")
        if (!pewnePrep && !pewneZe) { val ze2 = pairCount("ze $n"); val zz = pairCount("że $n"); if (ze2 != zz) prep = ze2 > zz }
        if (prep) return null
        val r = if (ze[0].isUpperCase()) "Że" else "że"
        return if (needsComma("że", before)) ", $r" else r
    }

    // „dom, w którym”, „ludzie, z którymi”: przecinek przed przyimkiem, gdy po nim „który”
    private val przyimki = setOf("w", "we", "na", "z", "ze", "do", "o", "od", "przez", "dla", "przy", "po", "za", "pod", "nad", "przed", "u", "między", "bez", "obok", "wobec", "dzięki", "według", "mimo", "około", "spośród")
    private val ktory = setOf("który", "która", "które", "którego", "której", "któremu", "którym", "którą", "których", "którzy", "którymi")
    fun prepKtory(word: String, prev: String?, prev2: String?): Boolean {
        if (prev.isNullOrEmpty() || prev2.isNullOrEmpty() || !prev2.all { it.isLetter() }) return false
        val p2 = prev2.lowercase()
        return word.lowercase() in ktory && prev.lowercase() in przyimki && p2 !in przyimki && p2 !in noCommaAfter
    }
    fun needsComma(word: String?, prev: String?): Boolean {
        if (word.isNullOrEmpty() || prev.isNullOrEmpty() || !prev.all { it.isLetter() }) return false
        val wl = word.lowercase(); val pl = prev.lowercase()
        if (wl in poCzasowniku) return isVerbish(pl) && pl !in noCommaAfter && !(wl == "by" && pl in setOf("był", "była", "było", "byli", "były"))   // pytanie zależne po czasowniku: „nie wiem, jak / czy / co”; „taki jak”, „ty czy ja” - bez przecinka
        return wl in commaBefore && pl !in noCommaAfter
    }

    private fun collapse(keys: String): String { val sb = StringBuilder(); for (c in keys) if (sb.isEmpty() || sb.last() != c) sb.append(c); return sb.toString() }
    private fun dist(a: P, b: P): Double { val dx = a.x - b.x; val dy = a.y - b.y; return sqrt(dx * dx + dy * dy) }

    fun resample(pts: List<P>, n: Int): Array<P> {
        if (pts.isEmpty()) return Array(n) { P(0.0, 0.0) }
        var total = 0.0; for (i in 1 until pts.size) total += dist(pts[i - 1], pts[i])
        if (total < 1e-6) return Array(n) { pts[0] }
        val res = arrayOfNulls<P>(n)
        val step = total / (n - 1); var acc = 0.0; var seg = 1; var prev = pts[0]; res[0] = pts[0]; var k = 1
        while (k < n - 1 && seg < pts.size) {
            val d = dist(prev, pts[seg])
            if (acc + d >= step && d > 0) { val t = (step - acc) / d; val q = P(prev.x + t * (pts[seg].x - prev.x), prev.y + t * (pts[seg].y - prev.y)); res[k++] = q; prev = q; acc = 0.0 }
            else { acc += d; prev = pts[seg]; seg++ }
        }
        while (k < n) res[k++] = pts.last()
        @Suppress("UNCHECKED_CAST") return res as Array<P>
    }

    @Volatile var lastUncertain = false

    // najlepsze słowa dla śladu; keys - środki klawiszy liter a-z, keyW - odstęp klawiszy; learned - ile razy wybrane
    fun recognize(trace0: List<P>, keys: Map<Char, P>, keyW: Double, learned: Map<String, Int>? = null, count: Int = 3, prev: String? = null): List<String> {
        val result = ArrayList<String>()
        if (words == null || trace0.size < 2 || keys.isEmpty()) return result
        val N = 32
        val trace = steady(trace0, keyW)
        val g = resample(trace, N)
        fun near(p: P): List<Char> { val l = keys.filter { dist(it.value, p) <= keyW * 0.95 }.keys.toMutableList(); if (l.isEmpty()) l.add(keys.minByOrNull { dist(it.value, p) }!!.key); return l }
        val starts = near(trace[0]); val ends = near(trace.last())
        var gLen = 0.0; for (i in 1 until trace.size) gLen += dist(trace[i - 1], trace[i])
        val scored = ArrayList<Pair<String, Double>>()
        val be = synchronized(this) { byEnds }
        for (s in starts) for (e in ends) {
            val list = synchronized(this) { be["" + s + e]?.toList() } ?: continue
            for (w in list) {
                if (w.keys.length == 1 && gLen > keyW) continue
                val path = w.keys.map { keys[it] }
                if (path.any { it == null }) continue
                val pp = path.map { it!! }
                var d = Double.MAX_VALUE
                synchronized(mine) { mine[w.word]?.forEach { m -> d = min(d, distance(g, m, keyW) * 0.8) } }
                var tLen = 0.0; for (i in 1 until pp.size) tLen += dist(pp[i - 1], pp[i])
                var ok = !(tLen > gLen * 1.8 + keyW || gLen > tLen * 1.8 + keyW)
                if (ok) for (p in pp) if (g.minOf { dist(p, it) } > keyW * 1.1) { ok = false; break }
                if (ok) d = min(d, distance(g, resample(pp, N), keyW))
                if (d == Double.MAX_VALUE) continue
                val used = learned?.get(w.word) ?: 0
                val pair = if (prev != null) synchronized(pairs) { pairs[prev + " " + w.word] ?: 0 } else 0
                scored.add(w.word to d + 0.06 * ln(w.rank + 2.0) - min(0.5, 0.15 * used) - min(0.4, 0.2 * pair))
            }
        }
        val best = scored.minOfOrNull { it.second } ?: 0.0
        val order = scored.map { it.second }.sorted()
        lastUncertain = order.size > 1 && order[1] - order[0] < 0.08
        for (x in scored.sortedBy { it.second }) { if (x.second > best + 0.25) break; if (x.first !in result) result.add(x.first); if (result.size >= count) break }
        return result
    }

    private val pairs = HashMap<String, Int>()
    private fun kontekstSi(w: String, m: Set<String>): String? {
        val p = prev?.lowercase(); if (p.isNullOrEmpty() || w.length < 2) return null
        fun pc(k: String) = synchronized(pairs) { pairs[k] ?: 0 }
        if (pc("$p $w") > 0) return null   // tak już pisałeś - zostaje
        var best: String? = null; var bn = 4   // najmniej 5 razy tak pisałeś
        fun sp(v: String) { if (v == w || v !in m) return; val n = pc("$p $v"); if (n > bn) { bn = n; best = v } }
        val lit = "aąbcćdeęfghijklłmnńoóprsśtuwyzźż"
        for (i in 0..w.length) {
            if (i < w.length) sp(w.removeRange(i, i + 1))   // litera za dużo (minie → mnie)
            for (c in lit) { sp(w.substring(0, i) + c + w.substring(i)); if (i < w.length && c != w[i]) sp(w.substring(0, i) + c + w.substring(i + 1)) }   // litery brak albo pomylona
            if (i + 1 < w.length) sp(w.substring(0, i) + w[i + 1] + w[i] + w.substring(i + 2))   // zamienione miejscami
        }
        return best
    }
    fun learnPair(prev: String?, word: String?) {
        if (prev.isNullOrEmpty() || word.isNullOrEmpty()) return
        val k = prev.lowercase() + " " + word.lowercase()
        synchronized(pairs) { pairs[k] = (pairs[k] ?: 0) + 1; if (pairs.size > 21000) pairs.entries.sortedBy { it.value }.take(1000).map { it.key }.forEach { pairs.remove(it) } }   // pełne - 1000 najrzadszych naraz
    }
    fun learnTriple(prev2: String?, prev: String?, word: String?) {
        if (prev2.isNullOrEmpty() || prev.isNullOrEmpty() || word.isNullOrEmpty()) return
        learnPair(prev2.lowercase() + " " + prev.lowercase(), word)
    }

    // Twoje poprawki: słowo skasowane i wpisane od nowa (kmoputer -> komputer) - następnym razem poprawiane samo
    private val myFix = LinkedHashMap<String, String>()

    // 🔄 wymiana nauki z drugą klawiaturą Velivo (telefon <-> komputer): pary słów i Twoje poprawki - łączone, nic nie kasowane
    fun syncPairs(n: Int = 1000): Map<String, Int> = synchronized(pairs) { pairs.entries.sortedByDescending { it.value }.take(n).associate { it.key to it.value } }
    fun syncFixes(): Map<String, String> = synchronized(myFix) { HashMap(myFix) }
    fun syncMerge(p: Map<String, Int>, fx: Map<String, String>) {
        synchronized(pairs) { p.forEach { (k, v) -> if (k.count { it == ' ' } == 1 && (pairs[k] ?: 0) < v) pairs[k] = minOf(v, 1000) } }
        synchronized(myFix) { fx.forEach { (k, v) -> if (k.length in 2..40 && v.length in 2..40) myFix.putIfAbsent(k, v) } }
    }
    fun learnFix(typo: String, fix: String, prev: String? = null): Boolean {
        if (typo.length < 3 || fix.length < 2 || !typo.all { it.isLetter() } || !fix.all { it.isLetter() }) return false
        val t = typo.lowercase(); val f = fix.lowercase(); val m = main
        // dobre słowo przepisane na inne podobne (miło -> miało po „być”) - zapamiętane z poprzednim słowem: następnym razem w tym miejscu poprawi samo
        if (t != f && !prev.isNullOrEmpty() && prev.all { it.isLetter() } && (m?.contains(t) == true || full?.known(t) == true) && edits(t, f) <= 2) {
            synchronized(myFix) { myFix[prev.lowercase() + " " + t] = f; if (myFix.size > 2000) myFix.remove(myFix.keys.first()) }; return true }
        if (t == f || m == null || t in m || full?.known(t) == true || edits(t, f) > max(1, min(2, t.length / 3))) return false
        synchronized(myFix) { myFix[t] = f; if (myFix.size > 2000) myFix.remove(myFix.keys.first()) }
        return true
    }
    private fun edits(a: String, b: String): Int {
        val d = Array(a.length + 1) { IntArray(b.length + 1) }
        for (i in 0..a.length) d[i][0] = i
        for (j in 0..b.length) d[0][j] = j
        for (i in 1..a.length) for (j in 1..b.length) {
            d[i][j] = minOf(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + if (a[i - 1] == b[j - 1]) 0 else 1)
            if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i][j] = min(d[i][j], d[i - 2][j - 2] + 1)
        }
        return d[a.length][b.length]
    }

    // 💬 frazy: zdanie napisane co najmniej 2 razy - za pierwszym razem tylko skrót (bez treści), więc jednorazowe wiadomości nie zostają w telefonie;
    // nieużywane słabną (co 60 dni o połowę) i znikają; Moje frazy (dodane ręcznie, także „skrót = fraza”) zostają zawsze
    private val sentences = HashMap<String, Int>()
    private val sentDay = HashMap<String, Int>()
    private val seenOnce = LinkedHashMap<Int, Int>()
    private val ownPhrases = LinkedHashMap<String, String>()   // fraza -> skrót („” bez skrótu)
    @Volatile var phrasesOn = true
    var today: () -> Int = { (System.currentTimeMillis() / 86_400_000L).toInt() }
    fun learnSentence(text0: String?) {
        val text = text0?.trim() ?: return
        if (!phrasesOn || text.length < 8 || text.length > 120 || text.count { it == ' ' } < 2) return
        val d = today(); val h = text.lowercase().hashCode()
        synchronized(sentences) {
            sentences[text]?.let { sentences[text] = min(it + 1, 1000); sentDay[text] = d; return }
            if (seenOnce.remove(h) == null) { seenOnce[h] = d; if (seenOnce.size > 1000) seenOnce.remove(seenOnce.keys.first()); return }
            sentences[text] = 2; sentDay[text] = d
            if (sentences.size > 500) sentences.minByOrNull { it.value }!!.key.let { sentences.remove(it); sentDay.remove(it) }
        }
    }
    // reszta frazy do zaczętego zdania (od 4 znaków): Moje frazy przed wyuczonymi, częstsze wyżej
    fun sentenceRest(prefix0: String?): String? {
        val prefix = prefix0?.trimStart() ?: return null
        if (!phrasesOn || prefix.length < 4) return null
        synchronized(sentences) {
            ownPhrases.keys.firstOrNull { it.length > prefix.length + 2 && it.startsWith(prefix, true) }?.let { return it.substring(prefix.length) }
            return sentences.filter { it.value >= 2 && it.key.length > prefix.length + 2 && it.key.startsWith(prefix, true) }.maxByOrNull { it.value }?.key?.substring(prefix.length)
        }
    }
    // wstawiona z paska: wyuczona fraza odświeżona (nie wygasa, póki używana)
    fun usedPhrase(t: String) = synchronized(sentences) { sentences[t]?.let { sentences[t] = min(it + 1, 1000); sentDay[t] = today() } }
    // skrót z Moich fraz (adr -> cały adres)
    fun phraseFor(short: String): String? = if (!phrasesOn || short.length < 2) null else synchronized(sentences) { ownPhrases.entries.firstOrNull { it.value.equals(short, true) }?.key }
    // przegląd i edycja: jedna fraza w linii, „skrót = fraza” dla skrótu; skasowana linia - fraza zapomniana, nowa - Moja fraza
    fun phraseLines(): List<String> = synchronized(sentences) { ownPhrases.map { (f, k) -> if (k.isEmpty()) f else "$k = $f" } + sentences.entries.sortedByDescending { it.value }.map { it.key }.filter { it !in ownPhrases } }
    fun setPhrases(lines: List<String>) = synchronized(sentences) {
        val keepL = HashSet<String>(); val own = LinkedHashMap<String, String>()
        for (l0 in lines) { val l = l0.trim(); if (l.isEmpty()) continue
            val i = l.indexOf(" = "); val k = if (i in 1..15 && !l.substring(0, i).contains(' ')) l.substring(0, i) else ""; val f = if (k.isEmpty()) l else l.substring(i + 3).trim()
            if (f.length < 2 || f.length > 500 || f.contains('\t')) continue
            if (k.isEmpty() && f in sentences) keepL.add(f) else own[f] = k }
        sentences.keys.retainAll(keepL); sentDay.keys.retainAll(keepL); ownPhrases.clear(); ownPhrases.putAll(own)
    }
    // wygasanie: nieużywana fraza co 60 dni traci połowę, poniżej 2 - zapomniana; skróty jednorazowych zdań po 30 dniach
    fun decayPhrases() = synchronized(sentences) {
        val d = today()
        for (k in sentences.keys.toList()) { val age = d - (sentDay[k] ?: d.also { sentDay[k] = it }); if (age < 60) continue
            val n = sentences[k]!! shr (age / 60); if (n < 2) { sentences.remove(k); sentDay.remove(k) } else { sentences[k] = n; sentDay[k] = d - age % 60 } }
        seenOnce.entries.removeAll { d - it.value > 30 }
    }

    private fun pairCount(k: String) = synchronized(pairs) { pairs[k] ?: 0 }

    // kontekst z Twojego pisania: po tym słowie zwykle piszesz inne, bardzo podobne (to pewni -> to pewnie) - po co najmniej 3 razach
    private val zbyt = setOf("mała", "duża", "droga", "długa", "krótka", "gruba", "cienka", "ciężka", "lekka", "wysoka", "niska", "szeroka", "wąska", "ciepła", "zimna", "gorąca", "młoda", "stara", "wolna", "szybka", "głośna", "cicha", "jasna", "ciemna", "słaba", "mocna", "tania", "bogata", "biedna", "daleka", "bliska", "późna", "wczesna", "ostra", "słodka", "kwaśna", "pełna", "pusta", "trudna", "łatwa", "dobra", "zła", "ładna", "brzydka", "mądra", "głupia", "grzeczna", "miła", "chuda", "wielka")   // „za mała” = zbyt mała - bez zmiany
    private val narz = setOf("za", "pod", "nad", "przed", "z", "ze", "między", "pomiędzy", "przede", "nade", "pode", "poza", "zza")
    fun contextFix(prev: String?, word: String, keep: Collection<String>? = null): String? {
        if (prev.isNullOrEmpty() || word.length < 3 || !word.all { it.isLetter() }) return null
        val p = prev.lowercase(); val w = word.lowercase()
        if (keep != null && w in keep) return null
        synchronized(myFix) { myFix["$p $w"] }?.let { return cap(word, it) }   // Twoja poprawka w tym miejscu zdania
        // 📐 gramatyka a/ą (słowo bez polskiej litery): po „za, pod, nad, przed, z, między…” narzędnik (za kanapa → za kanapą), po słowie na „ą” zgoda (taką moja → taką moją)
        if (w.length >= 3 && w.last() == 'a' && pairCount("$p $w") < 2 && (p in narz && !((p == "za" || p == "z") && w in zbyt) && !(p == "z" && w in setOf("osobna", "dawna", "grubsza", "polska", "angielska")) || p.length >= 3 && p.last() == 'ą' && p != "są")) {
            val wa = w.dropLast(1) + "ą"
            if (main?.contains(wa) == true || full?.known(wa) == true) return cap(word, wa)
        }
        if (pairCount("$p $w") > 0) return null
        // poprawne słowo nigdy nie zmieniane z nawyku („Velivo klawiatura” → „klawiaturą” - obie formy dobre); tylko literówka - po 3 razach tej samej pary
        if (main?.contains(w) == true || full?.known(w) == true) return null
        var best: String? = null; var bn = 2
        synchronized(pairs) {
            for ((k, n) in pairs) {
                if (n <= bn || !k.startsWith("$p ")) continue
                val c = k.substring(p.length + 1); if (c == w || c.contains(' ')) continue
                if (dist(fold(w), fold(c), 3) <= 2) { best = c; bn = n }
            }
        }
        return best?.let { cap(word, it) }
    }
    private fun following(ctx: String): List<Map.Entry<String, Int>> {
        val k = "$ctx "
        return synchronized(pairs) { pairs.entries.filter { it.key.startsWith(k) && it.key.indexOf(' ', k.length) < 0 }.sortedByDescending { it.value }.map { java.util.AbstractMap.SimpleEntry(it.key, it.value) } }
    }

    // następne słowo: najpierw po dwóch poprzednich (zwrot), potem po jednym; plus cały zwrot, gdy pisany często
    fun nextWords(prev: String?, prev2: String? = null, count: Int = 3): List<String> {
        val res = ArrayList<String>()
        if (prev.isNullOrEmpty()) return res
        val p = prev.lowercase(); val p2 = prev2?.lowercase()
        val cands = ArrayList<Pair<String, Int>>()
        if (!p2.isNullOrEmpty()) following("$p2 $p").forEach { cands.add(it.key to it.value + 1000) }
        following(p).forEach { cands.add(it.key to it.value) }
        for ((k, _) in cands) { val w = k.substring(k.lastIndexOf(' ') + 1); if (w !in res) res.add(w) }
        if (res.isNotEmpty()) {
            val phrase = arrayListOf(res[0]); var a = p; var b = res[0]
            for (i in 0 until 4) {
                val nx = following("$a $b").firstOrNull() ?: break
                if (nx.value < 2) break   // cały zwrot po 2 razach, następne słowo już po pierwszym (jak Gboard)
                val w = nx.key.substring(nx.key.lastIndexOf(' ') + 1); if (w == p || w == p2 || w in phrase) break   // zwrot nie zawija się w kółko
                phrase.add(w); a = b; b = w
            }
            if (phrase.size >= 2) res.add(0, phrase.joinToString(" "))
        }
        return res.take(count)
    }

    // dopasowanie elastyczne w czasie (DTW)
    private fun distance(a: Array<P>, b: Array<P>, keyW: Double): Double {
        val n = a.size; val m = b.size; val band = 6
        val d = Array(n + 1) { DoubleArray(m + 1) { Double.MAX_VALUE } }
        d[0][0] = 0.0
        for (i in 1..n) for (j in max(1, i - band)..min(m, i + band))
            d[i][j] = dist(a[i - 1], b[j - 1]) + minOf(d[i - 1][j - 1], d[i - 1][j], d[i][j - 1])
        return d[n][m] / (n * keyW)
    }

    // nauka ruchu ręki: przyjęte słowo zapamiętuje Twój ślad (do 3 na słowo); poprawione - zapomina zły
    private val mine = HashMap<String, MutableList<Array<P>>>()
    fun learnShape(word: String?, trace: List<P>?, keyW: Double) {
        if (word.isNullOrEmpty() || trace == null || trace.size < 2) return
        synchronized(mine) { val l = mine.getOrPut(word.lowercase()) { ArrayList() }; l.add(resample(steady(trace, keyW), 32)); if (l.size > 3) l.removeAt(0) }
    }
    fun forgetShape(word: String?) {
        val w = (word ?: "").lowercase()
        synchronized(mine) { val l = mine[w]; if (l != null && l.isNotEmpty()) { l.removeAt(l.size - 1); if (l.isEmpty()) mine.remove(w) } }
    }

    // zapis nauki (ten sam format co na Windows), szyfrowany kluczem z Android Keystore
    fun saveText(learned: Map<String, Int>, own: Set<String>): String {
        val lines = ArrayList<String>()
        learned.filter { it.value > 0 }.entries.sortedByDescending { it.value }.take(5000).forEach { lines.add(it.key + "\t" + it.value) }
        own.forEach { lines.add("+$it") }
        synchronized(mine) { mine.forEach { (w, l) -> l.forEach { sh -> lines.add("~" + w + "\t" + sh.joinToString(" ") { String.format(java.util.Locale.ROOT, "%.1f,%.1f", it.x, it.y) }) } } }
        synchronized(pairs) { pairs.forEach { lines.add("=" + it.key + "\t" + it.value) } }
        synchronized(myFix) { myFix.forEach { lines.add(">" + it.key + "\t" + it.value) } }
        synchronized(sentences) { sentences.forEach { lines.add("*" + it.value + "\t" + it.key + "\t" + (sentDay[it.key] ?: today())) }; ownPhrases.forEach { lines.add("&" + it.value + "\t" + it.key) }; seenOnce.forEach { lines.add("#" + it.key + "\t" + it.value) } }
        return lines.joinToString("\n")
    }

    fun loadText(text: String, learned: MutableMap<String, Int>, own: MutableSet<String>) {
        for (line in text.split('\n')) {
            when {
                line.startsWith("+") -> { if (line.length > 2) own.add(line.substring(1)) }
                line.startsWith("~") -> {
                    val t = line.substring(1).split('\t'); if (t.size != 2) continue
                    val pts = t[1].split(' ').map { it.split(',') }.filter { it.size == 2 }.mapNotNull { q -> val x = q[0].toDoubleOrNull(); val y = q[1].toDoubleOrNull(); if (x != null && y != null) P(x, y) else null }
                    if (pts.size != 32) continue
                    synchronized(mine) { val l = mine.getOrPut(t[0]) { ArrayList() }; if (l.size < 3) l.add(pts.toTypedArray()) }
                }
                // dawne zapisy: zdania użyte raz nie są wczytywane (bez treści jednorazowych wiadomości)
                line.startsWith("*") -> { val q = line.substring(1).split('\t'); val sc = q.getOrNull(0)?.toIntOrNull(); if (q.size in 2..3 && sc != null && sc >= 2 && q[1].length in 8..200) synchronized(sentences) { sentences[q[1]] = sc; sentDay[q[1]] = q.getOrNull(2)?.toIntOrNull() ?: today() } }
                line.startsWith("&") -> { val q = line.substring(1).split('\t'); if (q.size == 2 && q[1].isNotEmpty()) synchronized(sentences) { ownPhrases[q[1]] = q[0] } }
                line.startsWith("#") -> { val q = line.substring(1).split('\t'); val h = q.getOrNull(0)?.toIntOrNull(); val d = q.getOrNull(1)?.toIntOrNull(); if (h != null && d != null) synchronized(sentences) { seenOnce[h] = d } }
                line.startsWith(">") -> { val q = line.substring(1).split('\t'); if (q.size == 2 && q[0].isNotEmpty() && q[1].isNotEmpty()) synchronized(myFix) { if (">" + q[0] !in usuniete) myFix[q[0]] = q[1] } }
                line.startsWith("=") -> { val q = line.substring(1).split('\t'); val pc = q.getOrNull(1)?.toIntOrNull(); if (q.size == 2 && pc != null) synchronized(pairs) { if ("=" + q[0] !in usuniete) pairs[q[0]] = pc } }
                else -> { val p = line.split('\t'); val n = p.getOrNull(1)?.toIntOrNull(); if (p.size == 2 && n != null && p[0].isNotEmpty()) learned[p[0]] = n }
            }
        }
    }

    // nowy język: nauka zostaje (słowa, pary), słownik główny od nowa
    // 📒 „Czego nauczyła się klawiatura”: poprawki i zwroty do przejrzenia i usunięcia pojedynczo (usunięte nie wracają przy wczytaniu)
    private val usuniete = HashSet<String>()
    fun naukaPoprawki(): List<Pair<String, String>> = synchronized(myFix) { myFix.map { it.key to it.value }.sortedBy { it.first } }
    fun naukaZwroty(): List<Pair<String, Int>> = synchronized(pairs) { pairs.map { it.key to it.value }.sortedByDescending { it.second } }
    fun zapomnijPoprawke(t: String) { synchronized(myFix) { myFix.remove(t); usuniete.add(">$t") } }
    fun zapomnijZwrot(k: String) { synchronized(pairs) { pairs.remove(k); usuniete.add("=$k") } }
    fun zamianaPoprawnego(t: String) = main?.contains(t) == true || full?.known(t) == true   // taka → taką - błąd starej wersji
    fun clearLearned() { synchronized(mine) { mine.clear() }; synchronized(pairs) { pairs.clear() }; synchronized(myFix) { myFix.clear() }; synchronized(sentences) { sentences.clear(); sentDay.clear(); seenOnce.clear() }; synchronized(recent) { recent.clear() } }
}
