using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace Velivo
{
    // Pisanie przeciagnieciem (jak "Flow"): slad palca / myszy po klawiszach porownany z idealna sciezka
    // przez srodki klawiszy kazdego slowa ze slownika; wygrywa najblizszy slad, a przy podobnych - czestsze slowo.
    internal static class SwipeTyping
    {
        // polskie litery przeciaga sie przez litere podstawowa - takze "ź" przez "z" (jak w telefonie)
        // odmiana znanego czasownika (slownik jej nie ma): naprawiaj(cie) <- naprawiać, kupuj(cie) / instaluje / instalujesz <- -ować
        static readonly string[] Owy = { "owy", "owa", "owe", "owego", "owej", "owemu", "owym", "owych", "owymi", "ową", "owi" };
        // „budowac / budowąc” to bezokolicznik budować, nie imiesłów (budując): gdy istnieje słowo na -ać, nigdy nie robimy z niego „-ąc”
        static bool Bezok(string w, ICollection<string> m) { var b = w.Substring(0, w.Length - 2) + "ać"; return m.Contains(b) || Full is Hunspell f && f.Known(b) && !f.Known(w.Substring(0, w.Length - 2) + "ąc"); }
        static bool Imperative(string w, ICollection<string> m)
        {
            if (w.Length >= 4 && w.EndsWith("ąc") && !Bezok(w, m) && m.Contains(w.Substring(0, w.Length - 1)) && !(w.EndsWith("iąc") && m.Contains(w.Substring(0, w.Length - 3) + "iać"))) return true;   // psując <- psują; poprawiąc to literówka „poprawiać” (imiesłów: poprawiając)
            var b = w.EndsWith("cie") ? w.Substring(0, w.Length - 3) : w;
            // czasownik na -ować takze z przedrostkiem (instaluje <- zainstalować)
            var prz = new[] { "", "za", "po", "prze", "wy", "do", "od", "na", "z", "s", "u", "roz", "przy", "w" };
            bool Owac(string stem) => prz.Any(p => m.Contains(p + stem + "ować")) || prz.Any(q => q.Length > 0 && stem.Length > q.Length + 2 && stem.StartsWith(q) && prz.Any(p => m.Contains(p + stem.Substring(q.Length) + "ować")));   // odinstaluj <- (za)instalować
            if (b.Length >= 4 && (b.EndsWith("aj") && m.Contains(b.Substring(0, b.Length - 1) + "ć") || b.EndsWith("uj") && Owac(b.Substring(0, b.Length - 2)))) return true;
            foreach (var e in new[] { "uje", "ujesz", "ujemy", "ujecie", "ują", "ujący", "ująca", "ujące" })   // instaluje, instalujesz <- instalować
                if (w.Length > e.Length + 2 && w.EndsWith(e) && Owac(w.Substring(0, w.Length - e.Length))) return true;
            foreach (var e in new[] { "ów", "om", "ami", "ach", "owi", "em" })   // odmiana znanego rzeczownika (słownik ma tylko niektóre formy): modułów <- moduł, plikami <- plik
                if (w.Length >= e.Length + 4 && w.EndsWith(e) && m.Contains(w.Substring(0, w.Length - e.Length))) return true;
            foreach (var e in Owy)   // przymiotnik od znanego rzeczownika: sprzętowy <- sprzęt, domowa <- dom
                if (w.Length >= e.Length + 3 && w.EndsWith(e) && m.Contains(w.Substring(0, w.Length - e.Length))) return true;
            return false;
        }

        static Dictionary<int, List<KeyValuePair<string, Entry>>> _byLen;
        // sasiednie klawisze (takze w rzedzie wyzej / nizej) - palec na ekranie trafia obok: b/n, u/i, s/d
        static readonly Dictionary<char, (double R, double C)> _keyPos = new[] { "qwertyuiop", "asdfghjkl", "zxcvbnm" }.SelectMany((row, r) => row.Select((c, i) => (c, r, i)))
            .ToDictionary(x => x.c, x => ((double)x.r, x.i + new[] { 0.0, 0.25, 0.75 }[x.r]));
        static bool Adj(char x, char y) => _keyPos.TryGetValue(x, out var a) && _keyPos.TryGetValue(y, out var b) && Math.Abs(a.R - b.R) <= 1 && Math.Abs(a.C - b.C) <= 1.3;
        // odleglosc w polowkach: litera obok na klawiaturze = 1, inna litera / brak / nadmiar / przestawienie = 2; od "max" wzwyz - wynik = max
        static int Dist(string a, string b, int max, bool soft = true)
        {
            if (Math.Abs(a.Length - b.Length) * 2 >= max) return max;
            var p2 = new int[b.Length + 1]; var p = new int[b.Length + 1]; var c = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) p[j] = j * 2;
            for (int i = 1; i <= a.Length; i++)
            {
                c[0] = i * 2; int low = c[0];
                for (int j = 1; j <= b.Length; j++)
                {
                    int sub = a[i - 1] == b[j - 1] ? 0 : soft && Adj(a[i - 1], b[j - 1]) ? 1 : 2;
                    int v = Math.Min(Math.Min(p[j] + 2, c[j - 1] + 2), p[j - 1] + sub);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) v = Math.Min(v, p2[j - 2] + 2);
                    c[j] = v; if (v < low) low = v;
                }
                if (low >= max) return max;
                var t = p2; p2 = p; p = c; c = t;
            }
            return Math.Min(p[b.Length], max);
        }

        internal static char BaseKey(char c)
        {
            var i = "ąćęłńóśżź".IndexOf(c);
            return i >= 0 ? "acelnoszz"[i] : c;
        }

        // wolny ruch reki z drzeniem: wygladzenie (srednia z sasiednich punktow) i pominiecie drobnych drgan
        // (punkt dopiero co ok. pol klawisza) - zostaje sam ksztalt sladu, jak przy szybkim przeciagnieciu
        internal static List<Point> Steady(IList<Point> pts, double keyW)
        {
            var sm = new List<Point>();
            for (int i = 0; i < pts.Count; i++)
            {   // srednia tylko z bliskich punktow (wolny ruch) - szybki slad z rzadkimi punktami zostaje bez zmian, zakrety nie sa scinane
                double x = 0, y = 0; int n = 0;
                for (int j = Math.Max(0, i - 3); j <= Math.Min(pts.Count - 1, i + 3); j++)
                    if (Dist(pts[j], pts[i]) <= keyW * 0.35) { x += pts[j].X; y += pts[j].Y; n++; }
                sm.Add(new Point(x / n, y / n));
            }
            var res = new List<Point> { sm[0] };
            foreach (var p in sm) if (Dist(p, res[res.Count - 1]) >= keyW * 0.45) res.Add(p);
            if (Dist(res[res.Count - 1], sm[sm.Count - 1]) > 0.5) res.Add(sm[sm.Count - 1]);
            res[0] = pts[0]; res[res.Count - 1] = pts[pts.Count - 1];   // poczatek i koniec - tam, gdzie naprawde
            return res;
        }

        static readonly byte[] Entropy = System.Text.Encoding.UTF8.GetBytes("Velivo.Keyboard.v1");

        sealed class Entry { public string Word; public string Keys; public int Rank; }
        static List<Entry> _words;
        static Dictionary<string, List<Entry>> _byEnds;   // klucz: pierwszy + ostatni klawisz

        // slownik: jedno slowo w wierszu, od najczestszego
        internal static void Load(IEnumerable<string> words)
        {
            var list = new List<Entry>(); var ends = new Dictionary<string, List<Entry>>();
            int rank = 0;
            foreach (var w0 in words)
            {
                var w = (w0 ?? "").Trim().ToLowerInvariant(); if (w.Length == 0) continue;
                var keys = new string(w.Select(BaseKey).ToArray());
                if (!keys.All(k => k >= 'a' && k <= 'z')) continue;
                var e = new Entry { Word = w, Keys = Collapse(keys), Rank = rank++ };
                list.Add(e);
                var k2 = "" + e.Keys[0] + e.Keys[e.Keys.Length - 1];
                if (!ends.TryGetValue(k2, out var l)) ends[k2] = l = new List<Entry>();
                l.Add(e);
            }
            _words = list; _byEnds = ends; _fold = null; _main = null; _byLen = null;
            lock (_ownFold) _ownFold.Clear();   // Moje slowa dodawane po wczytaniu od nowa (inny jezyk - bez slow z poprzedniego)
            Correct("xx");   // indeks autokorekty od razu (w tle) - przy pisaniu sprawdzenie slowa trwa ulamek milisekundy
        }

        internal static bool Loaded => _words != null;

        // slowo z wbudowanego slownika (bez Moich slow) - w Moim slowniku zbedne
        internal static bool InMain(string word) { Correct("xx"); var m = _main; return m != null && !string.IsNullOrEmpty(word) && m.Contains(word.ToLowerInvariant()); }

        internal static bool IsKnown(string word) { var w = word.ToLowerInvariant(); return _words != null && _words.Any(e => e.Word == w); }

        // wlasny slownik (jak na Androidzie): slowo wpisane litera po literze, ktorego nie ma w slowniku, od razu da sie pisac przeciagnieciem
        internal static void AddUserWord(string word)
        {
            var w = (word ?? "").Trim().ToLowerInvariant();
            lock (_ownRemoved) _ownRemoved.Remove(w);   // dodane znowu - znowu łączone
            if (_words == null || w.Length < 2 || IsKnown(w)) return;
            var keys = new string(w.Select(BaseKey).ToArray());
            if (!keys.All(k => k >= 'a' && k <= 'z')) return;
            var e = new Entry { Word = w, Keys = Collapse(keys), Rank = 3000 };   // jak srednio czeste slowo
            _words.Add(e);
            lock (_ownFold) _ownFold[Fold(w)] = w;
            var k2 = "" + e.Keys[0] + e.Keys[e.Keys.Length - 1];
            if (!_byEnds.TryGetValue(k2, out var l)) _byEnds[k2] = l = new List<Entry>();
            l.Add(e);
        }

        internal static void RemoveUserWord(string word)
        {
            var w = (word ?? "").ToLowerInvariant();
            lock (_ownRemoved) _ownRemoved.Add(w);   // nie wraca z pliku przy łączeniu zapisu z innym programem
            if (_words == null) return;
            _words.RemoveAll(e => e.Word == w && e.Rank == 3000);
            lock (_ownFold) { var f = Fold(w); if (_ownFold.TryGetValue(f, out var o) && o == w) _ownFold.Remove(f); }
            foreach (var l in _byEnds.Values) l.RemoveAll(e => e.Word == w && e.Rank == 3000);
        }

        // autokorekta pisania litera po literze: slowo spoza slownika -> najczestsze znane slowo, ktore rozni sie tylko polskimi znakami
        // (zolw -> żółw) albo jedna litera (brakujaca, nadmiarowa, inna, zamienione dwie sasiednie); null = zostaw jak jest
        static Dictionary<string, Entry> _fold;   // slowo bez polskich znakow -> najczestsze slowo slownika
        internal static volatile Dictionary<string, int> Foreign;   // 🇬🇧 angielskie słowa przy pisaniu po polsku (Store, Sync, Text) - zostają, nie „Które / Syn / Test”; liczba = miejsce na liście od najczęstszych
        internal static Dictionary<string, int> Obce(IEnumerable<string> lista) { var d = new Dictionary<string, int>(); foreach (var l in lista) { var x = l.Trim(); if (x.Length > 2 && !d.ContainsKey(x)) d[x] = d.Count; } return d; }
        internal static volatile Hunspell Full;     // 📖 pełny słownik (każda odmiana) - null, dopóki się wczytuje albo inny język
        static HashSet<string> _main;               // slowa slownika glownego (bez wyuczonych z pisania)
        static Dictionary<string, List<Entry>> _foldAll;   // bez polskich znakow -> wszystkie slowa (droga: droga, drogą)
        static string[] _sortedFold; static Entry[] _sortedEntry;   // do dopowiadania slowa w trakcie pisania
        static readonly Dictionary<string, string> _ownFold = new Dictionary<string, string>();   // Moj slownik: bez polskich znakow -> slowo
        // nauka wyborow: ile razy uzytkownik napisal / wybral slowo (ustawia klawiatura) - czesciej uzywane slowa wyzej
        internal static Func<string, int> UseCount;
        // kontekst zdania: poprzednie słowo (ustawia klawiatura przed poprawką) - para, którą piszesz („na stole”), wygrywa z samą częstością („na stile”)
        [ThreadStatic] internal static string Prev;
        static double Score(Entry e)
        {
            int n = 0; try { n = UseCount?.Invoke(e.Word) ?? 0; } catch (Exception) { }
            int pr = 0; var p = Prev; if (!string.IsNullOrEmpty(p)) lock (_pairs) _pairs.TryGetValue(p.ToLowerInvariant() + " " + e.Word, out pr);
            return e.Rank / (1.0 + 3.0 * Math.Min(n, 50)) / (1.0 + 10.0 * Math.Min(pr, 20));
        }
        internal static string Fold(string w) { return new string(w.ToLowerInvariant().Select(BaseKey).ToArray()); }
        // sasiednie klawisze (QWERTY) - typowa pomylka palca
        static readonly string[] _rows = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        static IEnumerable<char> Near(char c)
        {
            for (int r = 0; r < 3; r++)
            {
                int i = _rows[r].IndexOf(c); if (i < 0) continue;
                if (i > 0) yield return _rows[r][i - 1];
                if (i + 1 < _rows[r].Length) yield return _rows[r][i + 1];
            }
        }
        // anyRank: literowka tez do rzadkiego slowa (do rozpoznania literowek w Moim slowniku, nie do poprawiania w trakcie pisania)
        // bardzo częste słowo (z listy) o jedną literę dalej - także z polskimi znakami (wlanie -> właśnie)
        static bool NearCommon(string w)
        {
            var fd = _fold; if (fd == null) return false; var fw = new string(w.Select(BaseKey).ToArray());
            bool C(string v) => v != fw && fd.TryGetValue(v, out var e) && e.Rank < 300;   // tylko bardzo częste (wlanie / właśnie) - przy 3000 poprawne słowa szły w częstsze (szablony → szalony, grzał → grał)
            if (C(fw)) return true;
            for (int i = 0; i <= fw.Length; i++)
            {
                if (i < fw.Length && C(fw.Remove(i, 1))) return true;
                foreach (var c in "abcdefghijklmnopqrstuvwxyz") if (C(fw.Insert(i, c.ToString())) || i < fw.Length && c != fw[i] && C(fw.Substring(0, i) + c + fw.Substring(i + 1))) return true;
            }
            return false;
        }

        // wielkość liter jak wpisana: DZIALA → DZIAŁA, Dziala → Działa
        static string Wielk(string typed, string r) => typed.Length > 1 && typed.All(char.IsUpper) ? r.ToUpperInvariant() : char.IsUpper(typed[0]) ? char.ToUpperInvariant(r[0]) + r.Substring(1) : r;
        // wulgarne słowo nigdy nie jest poprawką literówki ani dokończeniem (dzwiki → dźwięki, nie „dziwki”; właściciel 2026-12-22); wpisane przez Ciebie zostaje
        static readonly string[] _brzydkie = { "dziwk", "kurw", "skurw", "chuj", "huj", "pizd", "pierdol", "spierd", "wypierd", "jeb", "zajeb", "pojeb", "kutas", "ćpun", "cipa", "cipk", "cipy", "cipę", "cipą", "dupa", "dupy", "dupę", "dupie", "dupą", "dziwek" };
        static bool Brzydkie(string w) => _brzydkie.Any(b => w.StartsWith(b, StringComparison.Ordinal)) || w == "suka" || w == "suki" || w == "sukę" || w == "suko" || w == "suką";
        // oba słowa poprawne i częste - rozstrzyga poprzednie słowo: „on chce” zostaje, „nie chce” → „nie chcę”; „pomoc” zostaje, „mogę pomoc” → „mogę pomóc” (dotąd „pomoc” i „on chce” nie dało się napisać)
        static readonly string[] _jaPrzed = { "", "ja", "nie", "że", "i", "a", "ale", "bo", "więc", "też", "tylko", "nadal", "dalej", "bardzo", "naprawdę", "czego", "teraz" }, _majac = { "mam", "masz", "ma", "mamy", "mają", "miał", "miała", "miałem", "miałam", "mieć", "też", "taką", "swoją", "daje", "dać", "mając" };
        static readonly Dictionary<string, string[]> _dwa = new Dictionary<string, string[]> { ["chce"] = _jaPrzed, ["potrzebuje"] = _jaPrzed, ["racje"] = _majac, ["nadzieje"] = _majac,
            ["pomoc"] = new[] { "może", "mogę", "możesz", "mógł", "mogła", "chcę", "chce", "chciałem", "chciałam", "mi", "ci", "mu", "jej", "nam", "im", "trzeba", "musi", "musisz", "muszę", "się", "by", "żeby", "aby", "sobie" } };
        static bool Dwuznaczne(string w) => _dwa.TryGetValue(w, out var po) && !po.Contains(Prev?.ToLowerInvariant() ?? "");
        // bardzo częste słowo bez ogonków (tez, byc, sie, moze): jedno cofnięcie poprawki (⌫) nie wyłącza jej na zawsze i takie słowo nie trafia do Mojego słownika
        internal static bool CzesteBezOgonkow(string w)
        {
            w = w.ToLowerInvariant(); if (Lang != "pl" || w.Length < 2 || !w.All(c => c < 128)) return false;
            Correct("xx"); return _foldAll != null && _foldAll.TryGetValue(w, out var l) && l.All(e => e.Word != w) && l.Any(e => e.Rank < 1000);
        }

        // jedna litera zamieniona na odległą na klawiaturze - rzadsza pomyłka niż zgubiona albo przestawiona: zruty → zrzuty albo rzuty (co częściej piszesz), nie „druty”
        static bool InnaLitera(string w, string v) { if (w.Length != v.Length) return false; int n = 0; bool daleko = false; for (int i = 0; i < w.Length; i++) { char a = BaseKey(w[i]), b = BaseKey(v[i]); if (a != b) { n++; daleko = !Adj(a, b); } } return n == 1 && daleko; }
        // litera obok (v, x, q) wciśnięta razem z sąsiednią: budxet → budzet, ludxzka → ludzka
        static bool Odbity(string w, string cel) { for (int i = 0; i < w.Length; i++) if ("vxq".IndexOf(w[i]) >= 0 && w.Remove(i, 1) == cel && (i > 0 && Adj(w[i], w[i - 1]) || i + 1 < w.Length && Adj(w[i], w[i + 1]))) return true; return false; }
        // litery przestawione i jedna zgubiona naraz, w częstym słowie: dziwki → dźwięki, dziwk → dźwięk, utowryc → utworzyć, rozozanwac → rozpoznawać
        static string Przestawione(string w, int limit)
        {
            var fw = Fold(w); string b = null; double bs = double.MaxValue;
            void C(string v, int lim) { if (_foldAll.TryGetValue(v, out var l)) foreach (var e in l) if (e.Rank < lim && !Brzydkie(e.Word) && Score(e) < bs) { bs = Score(e); b = e.Word; } }
            for (int i = 1; i + 1 < fw.Length; i++)   // pierwsza litera jest wpisana dobrze (kurwa - nie „ukrywa”)
            {
                if (fw[i] == fw[i + 1]) continue; var v = fw.Substring(0, i) + fw[i + 1] + fw[i] + fw.Substring(i + 2); C(v, limit / 3);
                for (int j = 1; j <= v.Length; j++) foreach (var c in "abcdefghijklmnopqrstuvwxyz") C(v.Insert(j, c.ToString()), limit);
            }
            return b;
        }
        internal static string Correct(string typed, ICollection<string> keep = null, bool anyRank = false, bool split = true)
        {
            if (_words == null || string.IsNullOrEmpty(typed) || typed.Length < 2 || !typed.All(char.IsLetter)) return null;
            var w = typed.ToLowerInvariant();
            if (keep != null && keep.Contains(w)) return null;   // slowo, ktorego poprawke uzytkownik cofnal
            for (int i = 1; i < typed.Length; i++) if (char.IsUpper(typed[i]) && char.IsLower(typed[i - 1])) return null;   // nazwa z wielką literą w środku (AppData, PowerShell) - bez zmian
            var fold = _fold;
            var main = _main;
            if (fold == null || main == null)
            {
                main = new HashSet<string>(_words.Where(x => x.Rank != 3000).Select(x => x.Word));
                fold = new Dictionary<string, Entry>();
                foreach (var e in _words.Where(x => x.Rank != 3000)) { var f = new string(e.Word.Select(BaseKey).ToArray()); if (!fold.TryGetValue(f, out var b) || e.Rank < b.Rank) fold[f] = e; }
                var all = new Dictionary<string, List<Entry>>();
                foreach (var e in _words.Where(x => x.Rank != 3000)) { var f = Fold(e.Word); if (!all.TryGetValue(f, out var l)) all[f] = l = new List<Entry>(); l.Add(e); }
                var sorted = _words.Where(x => x.Rank != 3000).Select(e => (F: Fold(e.Word), E: e)).OrderBy(x => x.F, StringComparer.Ordinal).ToArray();
                _foldAll = all; _sortedFold = sorted.Select(x => x.F).ToArray(); _sortedEntry = sorted.Select(x => x.E).ToArray();
                _main = main; _fold = fold;
            }
            bool poprawne = main.Contains(w) || Full is Hunspell fullP && fullP.Known(w);   // poprawne słowo (taka, moja, wola, kanapa) nigdy nie zmieniane przez zapamiętaną poprawkę
            lock (_myFix) if (!poprawne && _myFix.TryGetValue(w, out var mf)) return Wielk(typed, mf);   // Twoja poprawka (skasowane i wpisane od nowa)
            if (Lang == "en" && _enFix.TryGetValue(w, out var ef)) return char.IsUpper(typed[0]) && ef[0] != 'I' ? char.ToUpperInvariant(ef[0]) + ef.Substring(1) : ef;
            if (Lang == "pl" && Foreign is Dictionary<string, int> fe0 && (fe0.ContainsKey(w) || w.Length > 4 && w[w.Length - 1] == 's' && fe0.ContainsKey(w.Substring(0, w.Length - 1))) && !(_foldAll != null && _foldAll.TryGetValue(Fold(w), out var fp) && fp.Any(e => e.Word != w && e.Rank < (poprawne ? 5000 : 2000)))) return null;   // angielskie słowo - bez zmian; chyba że to częste polskie słowo bez ogonków (slow -> słów)
            if (w == "ze") return null;
            if (_polite.Contains(w)) return typed[0] == char.ToUpperInvariant(typed[0]) ? null : Polite(w);   // ty -> Ty   // ze / że - rozstrzyga nastepne slowo (ZeAsZe): ze mną, że to
            // stale zwroty pisane blednie razem albo bez polskich znakow: napewno -> na pewno, wogole -> w ogóle
            if (_phraseFix.TryGetValue(Fold(w), out var ph) && ph != w)
                return Wielk(typed, ph);
            // bez polskich znaków, a ta sama litera po literze to bardzo częste słowo z polskimi znakami: tez -> też (nie „tezę”), juz -> już; rzadkie „tez” (dopełniacz od teza) przegrywa
            if (Lang == "pl" && Dwuznaczne(w)) return null;
            bool moje; lock (_ownFold) moje = _ownFold.TryGetValue(Fold(w), out var ow) && ow == w;   // słowo z Mojego słownika – zostaje jak jest
            // brzydkie słowo, które jest zwykłą pomyłką palców (właściciel 2026-12-23: trzy razy „dziwki” zamiast „dźwięki”); ⌫ przywraca wpisane
            if (!moje && !anyRank && Lang == "pl" && w.Length >= 5 && Brzydkie(w) && Przestawione(w, 20000) is string pw) return Wielk(typed, pw);
            // zrut, zruty, zrutów → zrzut…: polskie słowo nie zaczyna się od „zru”
            if (!moje && !poprawne && Lang == "pl" && w.Length >= 4 && w.StartsWith("zru", StringComparison.Ordinal) && Full is Hunspell fz) { var zr = "zrz" + w.Substring(2); if ((fz.Known(zr) ? zr : fz.Ogonki(zr, v => 500000)) is string zo) return Wielk(typed, zo); }
            // rzadkie słowo na -l, a z „ł” częsty czasownik: znal → znał; stal, szal, oddal to osobne słowa (częste są też ich odmiany)
            if (!moje && !main.Contains(w) && Lang == "pl" && w.Length >= 4 && w[w.Length - 1] == 'l' && !new[] { "em", "ą", "a", "ić" }.Any(k => main.Contains(w + k)) && _foldAll != null && _foldAll.TryGetValue(Fold(w), out var fl) && fl.Where(e => e.Rank < 20000 && e.Word[e.Word.Length - 1] == 'ł').OrderBy(e => e.Rank).FirstOrDefault() is Entry el) return Wielk(typed, el.Word);
            if (!moje && Lang == "pl" && _foldAll != null && w.All(c => c < 128) && _foldAll.TryGetValue(Fold(w), out var fq))
            {
                int prog = poprawne && !(Foreign is Dictionary<string, int> fe1 && fe1.ContainsKey(w)) ? 300 : 5000;   // poprawna polska forma (druga, decyzje) zmieniana tylko na bardzo częste słowo (tez → też); słowo angielskie albo nieznane (slow, byc) – na średnio częste (słów)
                var cz = fq.FirstOrDefault(e => e.Word == w) != null ? null : fq.Where(e => e.Word != w && e.Rank < prog).OrderBy(e => e.Rank).FirstOrDefault();
                if (cz != null) return Wielk(typed, Mnoga(cz.Word));
            }
            // 🧠 SI (bez internetu): słowo poprawne, ale niepasujące do Twojego zdania – po „wkurwia” piszesz „mnie”, nie „minie”; tylko z Twojej nauki (para słów ≥ 5 razy), sąsiad o jedną literę
            if (!moje && KontekstSi(w) is string si) return Wielk(typed, si);
            // poprawna polska forma spoza listy częstych słów (wstawiało, niezaplanowany, pulpicie) - bez zmian
            if (Full is Hunspell fullD && !main.Contains(w) && fullD.Known(w) && !NearCommon(w)) return null;   // rzadkie słowo obok bardzo częstego (wlanie / właśnie) - poprawka jak dotąd
            // "nie" z czasownikiem osobno: niewiem -> nie wiem (sklejonego nie ma w slowniku, reszta to czeste slowo); tez bez polskich znakow (niemoge -> nie mogę)
            if (w.Length >= 5 && w.StartsWith("ni", StringComparison.Ordinal) && (w == "niema" || !(Full is Hunspell fn && fn.Known(w))) && (w.StartsWith("nie", StringComparison.Ordinal) || _foldAll != null && !_foldAll.ContainsKey(Fold(w))))   // też bez „e” (tylko nieznane słowo - nikogo, nigdy zostają): niwiem -> nie wiem (nie „ni wiem”)
            {
                var rest = w.Substring(w.StartsWith("nie", StringComparison.Ordinal) ? 3 : 2); string restOk = null;
                if (_foldAll != null && _foldAll.TryGetValue(Fold(rest), out var rl))   // tylko bardzo czeste slowo (wiem, mam, mogę) - rzadkie "niezaplanowany" zostaje razem
                    restOk = rl.Where(e => e.Rank < 4000 && (e.Word == rest || !main.Contains(w))).OrderBy(e => e.Word == rest ? -1 : Score(e)).Select(e => e.Word).FirstOrDefault();
                if (restOk != null && (IsVerbish(restOk) || !_foldAll.ContainsKey(Fold(w))))   // czasownik - osobno, nawet gdy blad "niewiem" jest w slowniku z tekstow
                    return (char.IsUpper(typed[0]) ? "Nie " : "nie ") + restOk;
            }
            bool znane = _foldAll != null && _foldAll.ContainsKey(Fold(w));
            if (main.Contains(w) || (poprawne || !znane || Full == null) && Imperative(w, main)) return null;   // budowe → budowę, zamknąc → zamknąć (nie „odmiana” od „bud”, „zamkną”)
            // podwójna pierwsza litera (wwyglądało, zzmianę, pproszę) - klawisz odbity dwa razy, nie „w wyglądało”
            if (!poprawne && !anyRank && w.Length >= 4 && w[0] == w[1] && (!znane || _foldAll.TryGetValue(Fold(w.Substring(1)), out var l1) && l1.Any(e => e.Word == w.Substring(1) && e.Rank < 300)))
            {
                var v = w.Substring(1); var vr = main.Contains(v) || Full is Hunspell fv && fv.Known(v) ? v : Correct(v, null, false, false)?.ToLowerInvariant();
                if (vr != null && (vr == v || Dist(Fold(v), Fold(vr), 3) <= 2)) return Wielk(typed.Substring(1).All(char.IsUpper) ? typed : typed.Substring(0, 1) + v, Polite(vr));
            }
            // poprawne słowo z pełnego słownika, brakuje tylko polskich znaków (zaburzac → zaburzać, modulow → modułów) - przed zgadywaniem innych słów (zanudzać, modłów)
            if (!znane && !poprawne && !anyRank && w.Length >= 4 && Full is Hunspell fo && fo.Ogonki(w, v => _foldAll != null && _foldAll.TryGetValue(Fold(v), out var fe) ? fe.Min(x => x.Rank) : 500000) is string og) return Wielk(typed, og);
            // skrót: WERSALIKI (LUFS, CPU, RAM) albo bez samogłosek (msvc, ddns) - poza polskimi znakami bez zgadywania
            if (!znane && !anyRank && (typed.All(char.IsUpper) || w.Length <= 5 && w.IndexOfAny("aeiouyąęó".ToCharArray()) < 0)) return null;
            // imieslow bez polskich znakow: psujac -> psując, robiac -> robiąc (gdy jest "psują")
            if (w.Length >= 5 && w.EndsWith("ac") && !Bezok(w, main) && main.Contains(w.Substring(0, w.Length - 2) + "ą"))
            {
                var pc = w.Substring(0, w.Length - 2) + "ąc";
                return Wielk(typed, pc);
            }
            if (split && w.Length >= 4 && !anyRank && _foldAll != null && !_foldAll.ContainsKey(Fold(w)) && !(Full is Hunspell fk && fk.Known(w)))   // poprawne słowo z pełnego słownika (przycięcia) - nie rozdzielać na „przy cięcia”
            {   // sklejone dwa znane slowa (otym -> o tym, nastole -> na stole, sietak -> się tak) - przed poprawianiem liter
                string sp = null; int sk = int.MaxValue;
                for (int i = 1; i <= Math.Min(6, w.Length - 2); i++)   // najczestsza para: jakto -> jak to (nie "ja kto")
                {
                    if (!_foldAll.TryGetValue(Fold(w.Substring(0, i)), out var ll) || !_foldAll.TryGetValue(Fold(w.Substring(i)), out var rl)) continue;
                    var le = ll.Where(e => e.Rank < 300).OrderBy(e => e.Rank).FirstOrDefault(); var re = rl.Where(e => e.Rank < (w.Length - i < 3 ? 300 : 120000)).OrderBy(Score).FirstOrDefault();   // robiac - nie "robi ac"
                    if (le == null || re == null) continue;
                    if (le.Rank + re.Rank < sk) { sk = le.Rank + re.Rank; sp = le.Word + " " + re.Word; }
                }
                // jedna literowka w czestym slowie wygrywa z rozdzieleniem (wlanie -> właśnie, nie "w lanie")
                // brakująca albo zmieniona litera - także na końcu słowa (zadział -> zadziała, nie „za dział”); bez usuwania litery (jakto -> jak to, nie „jako”)
                var fw1 = new string(w.Select(BaseKey).ToArray()); bool one = false;
                bool F1(string v) => fold.TryGetValue(v, out var e1) && e1.Rank < 20000;
                for (int i = 0; i < fw1.Length && !one; i++)
                {
                    foreach (var c in "abcdefghijklmnopqrstuvwxyz") if (F1(fw1.Insert(i, c.ToString())) || c != fw1[i] && F1(fw1.Substring(0, i) + c + fw1.Substring(i + 1))) { one = true; break; }
                }
                if (!one) foreach (var c in "abcdefghijklmnopqrstuvwxyz") if (F1(fw1 + c)) { one = true; break; }
                if (sp != null && !one) return Wielk(typed, sp);
            }
            lock (_ownFold) if (_ownFold.ContainsValue(w)) return null;   // Moje slowo - bez zmian   // slowo ze slownika - bez zmian (wyuczone z pisania nie blokuje poprawki: dawniej uczyly sie tez literowki, np. zolw)
            var fw = new string(w.Select(BaseKey).ToArray());
            Entry best = null;
            if (_foldAll != null && _foldAll.TryGetValue(fw, out var sameAll)) best = sameAll.OrderBy(Score).First();   // tylko polskie znaki (najczesciej wybierane przez Ciebie najpierw)
            else if (fold.TryGetValue(fw, out var same)) best = same;
            string ownSame; lock (_ownFold) _ownFold.TryGetValue(fw, out ownSame);
            if (best == null && ownSame != null && ownSame != w) best = new Entry { Word = ownSame, Rank = 3000 };   // Moje slowo bez polskich znakow
            else if (best == null && w.Length >= 4)   // jedna litera rozni (krotkich slow nie zgadujemy)
            {
                const string abc = "abcdefghijklmnopqrstuvwxyz";
                double bk = double.MaxValue;   // ostatnia litera zwykle wpisana dobrze: dzialc -> działać (nie działce)
                Action<string> cand = v => { if (fold.TryGetValue(v, out var e) && (anyRank || e.Rank < (w.Length == 4 ? 5000 : 15000) && !Brzydkie(e.Word))) { var key = Score(e) * (v.Length > 0 && v[v.Length - 1] == fw[fw.Length - 1] ? 1.0 : 50.0); if (key < bk) { bk = key; best = e; } } };   // literowka -> tylko czeste slowo (rzadkie poprawne slowo spoza slownika zostaje)
                for (int i = 0; i < fw.Length; i++)
                {
                    cand(fw.Remove(i, 1));
                    if (i + 1 < fw.Length) cand(fw.Substring(0, i) + fw[i + 1] + fw[i] + fw.Substring(i + 2));
                    foreach (var c in abc) { if (c != fw[i]) cand(fw.Substring(0, i) + c + fw.Substring(i + 1)); cand(fw.Insert(i, c.ToString())); }
                }
                foreach (var c in abc) cand(fw + c);
            }
            if (best == null && w.Length == 3 && !anyRank && !(Full is Hunspell f3 && f3.Known(w)))
            {   // krótkie nieznane słowo: tylko pominięta litera w bardzo częstym słowie (pna -> pana, nei zostaje do propozycji)
                for (int i = 1; i < fw.Length; i++) foreach (var c in "abcdefghijklmnopqrstuvwxyz") if (fold.TryGetValue(fw.Insert(i, c.ToString()), out var e) && e.Rank < 1000 && (best == null || e.Rank < best.Rank)) best = e;
            }
            if (best == null && w.Length >= 6 && !anyRank)
            {   // dluzsze slowo: najblizsze znane slowo (takze rzadsze): jedna pomylka (windos -> windows) albo dwie, gdy zgadza sie poczatek
                // (literokem -> literówek; dobre slowo spoza slownika, np. kompiluje, zostaje)
                var idx = _byLen;
                if (idx == null) { idx = new Dictionary<int, List<KeyValuePair<string, Entry>>>(); foreach (var kv in fold) { if (!idx.TryGetValue(kv.Key.Length, out var l)) idx[kv.Key.Length] = l = new List<KeyValuePair<string, Entry>>(); l.Add(kv); } _byLen = idx; }
                int bd = 5, bl = 0;   // w polowkach: do 2 pomylek (4), pomylka o sasiedni klawisz = pol
                // odmiana znanego slowa spoza slownika (pulpicie od "pulpit") - przy dwoch pomylkach bez samej poprawki
                var stem = fw.Substring(0, Math.Min(fw.Length, Math.Max(5, fw.Length - 3))); bool stemKnown = false; if (fw.Length >= 7 && _sortedFold is string[] sfo) { int ix = Array.BinarySearch(sfo, stem, StringComparer.Ordinal); if (ix < 0) ix = ~ix; stemKnown = ix < sfo.Length && sfo[ix].StartsWith(stem, StringComparison.Ordinal); }
                for (int len = fw.Length - 1; len <= fw.Length + 1; len++)
                    if (idx.TryGetValue(len, out var group))
                        foreach (var kv in group)
                        {
                            if (kv.Key[0] != fw[0] && !Adj(kv.Key[0], fw[0]) || kv.Value.Rank >= 120000) continue;
                            int d = Dist(fw, kv.Key, Math.Min(bd + 1, kv.Value.Rank >= 20000 || stemKnown ? 3 : 5));
                            if (d >= Math.Min(bd + 1, kv.Value.Rank >= 20000 || stemKnown ? 3 : 5) || Brzydkie(kv.Value.Word)) continue;
                            if (d > 2 && (kv.Value.Rank >= 20000 || Dist(fw, kv.Key, 9, false) > 4)) continue;   // dwie pomyłki - tylko częste słowo i naprawdę dwie litery (nucbox to nie „nachos”)
                            // dwie pomylki "nie obok" (kompiluje / kombinuje) - tylko przy zgodnym poczatku albo koncowce (idelelnie -> idealnie)
                            if (d > 2 && d - Dist(fw, kv.Key, 9, false) / 2 >= 2) { int p = 0, q = 0; while (p < fw.Length && p < kv.Key.Length && fw[p] == kv.Key[p]) p++; while (q < fw.Length && q < kv.Key.Length && fw[fw.Length - 1 - q] == kv.Key[kv.Key.Length - 1 - q]) q++; if (p * 2 < fw.Length && q < 4) continue; }   // idelelnie -> idealnie, kompiluje zostaje
                            // remis: ta sama dlugosc (zamiana litery) przed brakiem / nadmiarem, potem czestsze
                            if (d > 2 && stemKnown) continue;
                            bool same = kv.Key.Length == fw.Length, bsame = bl == fw.Length;
                            if (d < 5 && (d < bd || d == bd && (same && !bsame || same == bsame && Score(kv.Value) < Score(best)))) { bd = d; best = kv.Value; bl = kv.Key.Length; }
                        }
            }
            if (best == null && w.Length >= 4 && !anyRank)
            {   // dwie pomylki palca: litera sasiada na klawiaturze + jedna inna (eicej -> więcej) - tylko bardzo czeste slowa
                const string abc = "abcdefghijklmnopqrstuvwxyz";
                Action<string> cand = v => { if (fold.TryGetValue(v, out var e) && e.Rank < (w.Length >= 6 ? 15000 : 3000) && !Brzydkie(e.Word) && (best == null || Score(e) < Score(best))) best = e; };
                for (int i = 0; i < fw.Length; i++)
                    foreach (var nb in Near(fw[i]))
                    {
                        var x = fw.Substring(0, i) + nb + fw.Substring(i + 1);
                        for (int j = 0; j <= x.Length; j++)
                        {
                            if (j < x.Length) { cand(x.Remove(j, 1)); if (j != i) foreach (var c in abc) if (c != x[j]) cand(x.Substring(0, j) + c + x.Substring(j + 1)); }
                            foreach (var c in abc) cand(x.Insert(j, c.ToString()));
                        }
                    }
            }
            if (best == null && split && w.Length >= 6 && !anyRank && !poprawne && Lang == "pl" && Przestawione(w, 60000) is string pr2) best = new Entry { Word = pr2, Rank = 3000 };
            // pełny słownik pytany raz (dawniej do pięciu razy: długa literówka liczyła się do 0,6 s, Windows przestawał czekać i poprawka przepadała)
            var sg = best == null && split && !anyRank && w.Length >= 4 && Full is Hunspell fullS && !fullS.Known(w) ? fullS.Suggest(w, v => (_foldAll != null && _foldAll.TryGetValue(Fold(v), out var fe) ? (int)fe.Min(Score) : 500000) * (InnaLitera(w, v) ? 4 : 1)) : null;
            if (best == null && split && w.Length >= 5 && !anyRank && !poprawne && !(sg != null && Dist(Fold(w), Fold(sg), 5) <= 4))   // słowo z jedną-dwiema literówkami (domyslne) - całe, nie „do myślę”
            {   // sklejone slowa (michodziloe -> mi chodziło): czeste krotkie slowo + znane albo poprawione slowo
                for (int i = 2; i <= Math.Min(4, w.Length - 3); i++)   // z poprawka drugiej czesci tylko po dluzszym slowie (mi chodziło; nie "o danielowi")
                {
                    var l = w.Substring(0, i);
                    if (_foldAll == null || !_foldAll.TryGetValue(Fold(l), out var le) || !le.Any(e => e.Word == l && e.Rank < 300)) continue;
                    var rest = w.Substring(i);
                    var rw = main.Contains(rest) ? rest : Correct(rest, keep, false, false)?.ToLowerInvariant();
                    if (rw == null || rw.Contains(' ') || rw != rest && Dist(Fold(rest), Fold(rw), 3) > 2) continue;   // druga część tylko z jedną literówką (microsoft - nie „mi dorosły”)
                    var sp = l + " " + rw;
                    return Wielk(typed, sp);
                }
            }
            // literówka w rzadszym słowie spoza listy (wstwaialo -> wstawiało): pełny słownik, częstsze słowo z listy wygrywa
            if (best == null && sg != null && sg != w && !Brzydkie(sg) && (w.Length >= 6 || _foldAll != null && _foldAll.ContainsKey(Fold(sg)))) best = new Entry { Word = sg, Rank = 3000 };
            if (best == null || best.Word == w) return null;
            // 🇬🇧 literówka w angielskim słowie: częstsze angielskie o jedną literę wygrywa z rzadszym polskim (machien → machine, nie „machinę”; valut → vault, nie „salut”);
            // zapis obcy polszczyźnie (sh-, v, x, q) nie zamienia się w rzadsze polskie słowo ani w inne angielskie (shadery, shaderów i shader zostają, nie „spacery”, „shade”)
            if (!poprawne && !anyRank && Lang == "pl" && Fold(best.Word) != fw && Foreign is Dictionary<string, int> fob)
            {
                var pf = Fold(best.Word); int pr = _foldAll != null && _foldAll.TryGetValue(pf, out var bl0) ? bl0.Min(x => x.Rank) : 500000, pd = Dist(fw, pf, 9); if (fob.TryGetValue(best.Word, out var pe)) pr = Math.Min(pr, pe);   // polskie i angielskie naraz (windows)
                bool obcy = pr > 5000 && (w.StartsWith("sh", StringComparison.Ordinal) && !pf.StartsWith("sch", StringComparison.Ordinal) || w == fw && w.IndexOfAny("vxq".ToCharArray()) >= 0 && pd > 1 && !Odbity(fw, pf));
                string ob = null; int or = int.MaxValue; void O(string v, int waga = 10) { if (fob.TryGetValue(v, out var n) && n * waga / 10 < or) { or = n * waga / 10; ob = v; } }
                if (w.Length >= 5 && pr > 12000 && w == fw)   // słowo z polską literą nie jest angielskie
                    for (int i = 0; i <= fw.Length; i++)
                    {
                        if (i + 1 < fw.Length) O(fw.Substring(0, i) + fw[i + 1] + fw[i] + fw.Substring(i + 2), 1);   // przestawione litery - najczęstsza pomyłka
                        if (obcy) continue;
                        if (i < fw.Length) O(fw.Remove(i, 1));
                        foreach (var c in "abcdefghijklmnopqrstuvwxyz") { O(fw.Insert(i, c.ToString())); if (i < fw.Length && c != fw[i]) O(fw.Substring(0, i) + c + fw.Substring(i + 1)); }
                    }
                if (ob != null && or < pr / 3 && Dist(fw, ob, 9) is int od && (od < pd || od == pd && pd > 1)) return Wielk(typed, ob);   // remis o sąsiedni klawisz - polskie (audut → audyt)
                if (obcy) return null;
            }
            if (poprawne && Fold(best.Word) == Fold(w)) return null;   // poprawne słowo nie zmienia końcówki (druga → drugą, decyzje → decyzję)
            var r = Polite(Mnoga(best.Word));
            if (typed.All(char.IsUpper) && typed.Length > 1) return r.ToUpperInvariant();
            return Wielk(typed, r);
        }

        // spacja: poprawka, a gdy jej nie ma - dokonczenie widoczne w pasku propozycji (klawi -> klawiatura).
        // Poprawne slowo (dom, nie) i Moje slowa zostaja jak sa; dokonczenie tylko do czestego slowa
        internal static string Complete(string typed, ICollection<string> keep = null)
        {
            if (!string.IsNullOrEmpty(Prev) && !string.IsNullOrEmpty(typed) && (keep == null || !keep.Contains(typed.ToLowerInvariant()))) lock (_myFix) if (_myFix.TryGetValue(Prev.ToLowerInvariant() + " " + typed.ToLowerInvariant(), out var mc)) return Wielk(typed, mc);   // Twoja poprawka w tym miejscu zdania - przed dokańczaniem
            if (Sklej(Prev, typed) != null) return null;   // „s iecią” - połączy JoinPair, nie „cięcia”
            var fix = Correct(typed, keep);
            if (fix != null && (fix.Contains(' ') || Fold(fix) == Fold(typed))) return fix;   // polskie znaki, napewno, niewiem - pewna poprawka
            if (_main == null || typed.Length < 3 || !typed.All(char.IsLetter)) return fix;
            var w = typed.ToLowerInvariant();
            if (keep != null && keep.Contains(w)) return fix;
            if (Imperative(w, _main)) return fix;   // naprawiaj - dobre slowo, bez dokanczania do "naprawiają"
            if (Full is Hunspell fullC && fullC.Known(w) || typed.All(char.IsUpper) || Lang == "pl" && Foreign is Dictionary<string, int> fc && fc.ContainsKey(w)) return fix;   // poprawne słowo (jaka, potrzeb), skrót (LUFS) i angielskie (the, has) - bez dokańczania do innego (jakąś, potrzebuję, Theo)
            lock (_ownFold) if (_ownFold.ContainsValue(w)) return fix;
            var p = Predict(typed, false, 3).FirstOrDefault(x => x.Length > typed.Length && !Brzydkie(x.ToLowerInvariant()) && Fold(x).StartsWith(Fold(w), StringComparison.Ordinal));   // pierwsze dokonczenie w pasku propozycji
            if (p == null || _foldAll == null) return fix;
            bool ownP; lock (_ownFold) ownP = _ownFold.ContainsValue(p.ToLowerInvariant());
            if (!_foldAll.TryGetValue(Fold(p), out var pl)) return ownP ? p : fix;   // Moje slowo (imie, nazwisko) - tez wstawiamy
            var pe = pl.OrderBy(Score).First(); int uz = 0; try { uz = UseCount?.Invoke(pe.Word) ?? 0; } catch (Exception) { } if (pe.Rank >= (w.Length == 3 ? 1000 : 10000) && uz < 3 && !ownP) return fix;   // rzadkie słowo (andro → andromeda) - nie zgadujemy, chyba że sam go używasz
            // brakujaca albo pomylona (sasiedni klawisz) litera czestego slowa wygrywa z dokonczeniem rzadszego: zarz -> zaraz (nie zarzuty), orzez -> przez (nie orzezwiajace); komp -> komputer zostaje
            if (fix != null && (fix.Length == typed.Length + 1 || fix.Length == typed.Length) && _foldAll.TryGetValue(Fold(fix), out var fl) && Score(fl.OrderBy(Score).First()) <= Score(pe)) return fix;
            if (_main.Contains(w))
            {   // wpisane to tez slowo: zostaje, chyba ze rzadkie, a dokonczenie duzo czestsze (pra -> prawda; dom, nie, kot zostaja)
                var we = _foldAll.TryGetValue(Fold(w), out var wl) ? wl.FirstOrDefault(e => e.Word == w) : null;
                if (we == null || Score(we) < 5000 || Score(pe) * 4 > Score(we)) return fix;
            }
            return p;
        }

        // watpliwosc (slowa nie ma w slowniku, a pewnej poprawki brak): do 3 propozycji - polskie znaki albo jedna litera, takze rzadkie slowa
        internal static List<string> Suggest(string typed, ICollection<string> keep = null, int count = 3)
        {
            var res = new List<string>();
            if (_words == null || string.IsNullOrEmpty(typed) || typed.Length < 3 || !typed.All(char.IsLetter)) return res;
            var w = typed.ToLowerInvariant();
            if (keep != null && keep.Contains(w)) return res;
            Correct("xx"); var fold = _fold; var main = _main; if (fold == null || main == null || main.Contains(w) || Imperative(w, main)) return res;
            var fw = new string(w.Select(BaseKey).ToArray());
            var found = new Dictionary<string, Entry>();
            Action<string> cand = v => { if (fold.TryGetValue(v, out var e)) found[e.Word] = e; };
            cand(fw);
            const string abc = "abcdefghijklmnopqrstuvwxyz";
            for (int i = 0; i < fw.Length; i++)
            {
                cand(fw.Remove(i, 1));
                if (i + 1 < fw.Length) cand(fw.Substring(0, i) + fw[i + 1] + fw[i] + fw.Substring(i + 2));
                foreach (var c in abc) { if (c != fw[i]) cand(fw.Substring(0, i) + c + fw.Substring(i + 1)); cand(fw.Insert(i, c.ToString())); }
            }
            foreach (var c in abc) cand(fw + c);
            if (found.Count == 0 && fw.Length >= 6)
            {   // duzo bledow (interezuskdal): najblizsze slowa tylko jako propozycje - bez zamiany
                if (_byLen == null) Correct("xxxxxxx");
                var near = new List<(int D, Entry E)>();
                for (int len = fw.Length - 2; len <= fw.Length + 2; len++)
                    if (_byLen != null && _byLen.TryGetValue(len, out var group))
                        foreach (var kv in group) { if (kv.Key[0] != fw[0] && !Adj(kv.Key[0], fw[0]) || kv.Value.Rank >= 120000) continue; int d = Dist(fw, kv.Key, 9); if (d < 9) near.Add((d, kv.Value)); }
                foreach (var e in near.OrderBy(x => x.D).ThenBy(x => Score(x.E)).Take(count).Select(x => x.E))
                    res.Add(char.IsUpper(typed[0]) ? char.ToUpperInvariant(e.Word[0]) + e.Word.Substring(1) : e.Word);
                return res;
            }
            foreach (var e in found.Values.OrderBy(Score).Take(count))
                res.Add(char.IsUpper(typed[0]) ? char.ToUpperInvariant(e.Word[0]) + e.Word.Substring(1) : e.Word);
            return res;
        }

        // pasek propozycji: w trakcie pisania - inne formy tego slowa (droga -> drogą) i dokonczenia (klaw -> klawiatura);
        // po skonczonym slowie (done) - tylko inne formy z polskimi znakami. Najczestsze najpierw, Moje slowa tez.
        internal static List<string> Predict(string typed, bool done, int count = 3)
        {
            var res = new List<string>();
            if (_words == null || string.IsNullOrEmpty(typed) || !typed.All(char.IsLetter)) return res;
            Correct("xx"); var all = _foldAll; var sf = _sortedFold; var se = _sortedEntry; if (all == null || sf == null) return res;
            var w = typed.ToLowerInvariant(); var fw = Fold(w);
            Action<string> add = x => { if (x != w && !res.Contains(x) && res.Count < count) res.Add(x); };
            if (all.TryGetValue(fw, out var same)) foreach (var e in same.OrderBy(Score)) add(e.Word);
            lock (_ownFold) if (_ownFold.TryGetValue(fw, out var ow)) add(ow);
            if (!done && fw.Length >= 2 && res.Count < count)
            {
                int lo = 0, hi = sf.Length;
                while (lo < hi) { int mid = (lo + hi) / 2; if (string.CompareOrdinal(sf[mid], fw) < 0) lo = mid + 1; else hi = mid; }
                var comp = new List<Entry>();
                for (int i = lo; i < sf.Length && i < lo + 4000 && sf[i].StartsWith(fw, StringComparison.Ordinal); i++) if (sf[i].Length > fw.Length) comp.Add(se[i]);
                foreach (var e in comp.OrderBy(Score)) add(e.Word);
                lock (_ownFold) foreach (var o in _ownFold.Where(kv => kv.Key.StartsWith(fw, StringComparison.Ordinal) && kv.Key.Length > fw.Length).Select(kv => kv.Value).OrderBy(x => x)) add(o);
            }
            if (typed.Length > 0 && char.IsUpper(typed[0])) for (int i = 0; i < res.Count; i++) res[i] = char.ToUpperInvariant(res[i][0]) + res[i].Substring(1);
            return res;
        }

        // literowka znanego slowa (zolw, zzolw) - nie do Mojego slownika; slowo z polskimi znakami (klawiaturą) piszesz swiadomie - to nie literowka
        internal static bool IsTypo(string w) { return !string.IsNullOrEmpty(w) && (IsMisspelling(w) || w.IndexOfAny("ąćęłńóśźżĄĆĘŁŃÓŚŹŻ".ToCharArray()) < 0 && Correct(w, null, true) != null); }
        // bledna pisownia (napewno, niewiem) - nigdy do Mojego slownika ani do slow bez poprawiania
        internal static bool IsMisspelling(string w) { var c = string.IsNullOrEmpty(w) ? null : Correct(w); return c != null && (c.Contains(' ') || CzesteBezOgonkow(w)); }   // także tez, byc, sie: cofnięcie działa tylko ten raz

        // czasownik (po koncowce albo jedna z najczestszych form) - z "nie" zawsze osobno (slownik z tekstow ma tez bledy: niewiem, niemam)
        static readonly HashSet<string> _verbs = new HashSet<string> { "ma", "jest", "są", "może", "musi", "chce", "wie", "będzie", "było", "trzeba", "wolno", "umie", "zna", "lubi", "widzi", "mówi", "robi", "idzie", "je", "pije", "śpi", "daje", "da", "żyje", "działa", "pasuje", "wiadomo", "warto", "boli", "mam", "wiem", "umiem", "jem", "dam", "znam", "chcę", "mogę", "lubię", "rozumiem", "pamiętam" };
        internal static bool IsVerbish(string w)
        {
            if (string.IsNullOrEmpty(w)) return false;
            w = w.ToLowerInvariant();
            return _verbs.Contains(w) || new[] { "ć", "ł", "ła", "ło", "li", "ły", "my", "cie", "sz", "ę", "em", "am" }.Any(x => w.EndsWith(x, StringComparison.Ordinal) && w.Length > x.Length + 1);
        }

        // czeste bledy w pisowni stalych zwrotow (klucz bez polskich znakow)
        // 🇬🇧 angielski (tylko klawiatura po angielsku - po polsku „im” to zwykłe słowo): skróty z apostrofem i duże „I”
        internal static volatile string Lang = "pl";
        static readonly Dictionary<string, string> _enFix = new Dictionary<string, string> { { "dont", "don't" }, { "doesnt", "doesn't" }, { "didnt", "didn't" }, { "cant", "can't" }, { "wont", "won't" }, { "isnt", "isn't" }, { "arent", "aren't" }, { "wasnt", "wasn't" }, { "werent", "weren't" }, { "havent", "haven't" }, { "hasnt", "hasn't" }, { "hadnt", "hadn't" }, { "couldnt", "couldn't" }, { "shouldnt", "shouldn't" }, { "wouldnt", "wouldn't" }, { "mustnt", "mustn't" }, { "neednt", "needn't" }, { "im", "I'm" }, { "ive", "I've" }, { "youre", "you're" }, { "youve", "you've" }, { "youll", "you'll" }, { "youd", "you'd" }, { "theyre", "they're" }, { "theyve", "they've" }, { "theyll", "they'll" }, { "weve", "we've" }, { "thats", "that's" }, { "whats", "what's" }, { "wheres", "where's" }, { "whos", "who's" }, { "theres", "there's" }, { "heres", "here's" }, { "hes", "he's" }, { "shes", "she's" }, { "lets", "let's" }, { "itll", "it'll" }, { "thatll", "that'll" }, { "wouldve", "would've" }, { "couldve", "could've" }, { "shouldve", "should've" }, { "aint", "ain't" }, { "yall", "y'all" } };
        static readonly Dictionary<string, string> _phraseFix = new Dictionary<string, string> {
            ["napewno"] = "na pewno", ["narazie"] = "na razie", ["wogole"] = "w ogóle", ["poprostu"] = "po prostu", ["naprzyklad"] = "na przykład",
            ["conajmniej"] = "co najmniej", ["conajwyzej"] = "co najwyżej", ["spowrotem"] = "z powrotem", ["zpowrotem"] = "z powrotem", ["wkoncu"] = "w końcu",
            ["napoczatku"] = "na początku", ["wszczegolnosci"] = "w szczególności", ["pozatym"] = "poza tym", ["wrazie"] = "w razie",
            ["nazewnatrz"] = "na zewnątrz", ["dowidzenia"] = "do widzenia", ["naszczescie"] = "na szczęście", ["przedewszystkim"] = "przede wszystkim",
            ["ztad"] = "stąd", ["zkad"] = "skąd", ["pokolei"] = "po kolei", ["iw"] = "i w" };
        // zwracajac sie do kogos - wielka litera (grzecznosc w listach i wiadomosciach): ty -> Ty, cie -> Cię, twoja -> Twoja
        static readonly HashSet<string> _polite = new HashSet<string> { "ty", "ci", "cię", "ciebie", "tobie", "tobą", "twój", "twoja", "twoją", "twoje", "twojego", "twojej", "twojemu", "twoim", "twoich", "twoimi" };
        static string Polite(string r) { return r != null && _polite.Contains(r) ? char.ToUpperInvariant(r[0]) + r.Substring(1) : r; }
        // dwa slowa, ktore piszemy razem: na prawdę -> naprawdę (klucz bez polskich znakow)
        static readonly Dictionary<string, string> _pairFix = new Dictionary<string, string> {
            ["na prawde"] = "naprawdę", ["na przeciwko"] = "naprzeciwko", ["na przeciw"] = "naprzeciw", ["z posrod"] = "spośród", ["z pod"] = "spod",
            ["z nad"] = "znad", ["po mimo"] = "pomimo", ["z reszta"] = "zresztą", ["na reszcie"] = "nareszcie", ["do okola"] = "dookoła", ["z poza"] = "spoza", ["milo byc"] = "miało być", ["w tedy"] = "wtedy",
            ["since fiction"] = "science fiction", ["sience fiction"] = "science fiction", ["scene fiction"] = "science fiction", ["panel sterownia"] = "panel sterowania", ["panelu sterownia"] = "panelu sterowania", ["cos nowotarskiego"] = "coś nowatorskiego", ["poddaj kolejnosc"] = "podaj kolejność", ["zbyt ekranu"] = "zrzut ekranu", ["rzut ekranu"] = "zrzut ekranu", ["rzuty ekranu"] = "zrzuty ekranu", ["rzutow ekranu"] = "zrzutów ekranu", ["rzutu ekranu"] = "zrzutu ekranu", ["oczy mowie"] = "o czym mówię", ["oczy mowisz"] = "o czym mówisz" };
        internal static string JoinPair(string prev, string word)
        {
            if (string.IsNullOrEmpty(prev) || string.IsNullOrEmpty(word)) return null;
            if (!_pairFix.TryGetValue(Fold(prev.ToLowerInvariant()) + " " + Fold(word.ToLowerInvariant()), out var j)) return CaseFix(prev, word) ?? Zgoda(prev, word) ?? Literowka(prev, word) ?? Odstep(prev, word);
            return char.IsUpper(prev[0]) ? char.ToUpperInvariant(j[0]) + j.Substring(1) : j;
        }

        // odstęp o jedną literę za późno: tom iec → to mieć, niem a → nie ma - tylko gdy drugie „słowo” nic nie znaczy, a po przesunięciu oba są częste
        static string Odstep(string prev, string word)
        {
            var w = word.ToLowerInvariant(); var p = prev.ToLowerInvariant();
            if (Lang != "pl" || _main == null || _foldAll == null || w.Length < 2 || p.Length < 2 || !word.All(char.IsLower) || !p.All(char.IsLetter)
                || _foldAll.ContainsKey(Fold(w)) || Full is Hunspell f && f.Known(w) || Foreign is Dictionary<string, int> fo && fo.ContainsKey(w)) return null;
            lock (_ownFold) if (_ownFold.ContainsKey(Fold(w))) return null;
            string a = p.Substring(0, p.Length - 1), b = p[p.Length - 1] + w;
            if (!_foldAll.TryGetValue(Fold(a), out var la) || !_foldAll.TryGetValue(Fold(b), out var lb)) return null;
            var ea = la.OrderBy(e => e.Rank).First(); var eb = lb.OrderBy(e => e.Rank).First();
            return ea.Rank < 300 && eb.Rank < 5000 ? Wielk(prev, ea.Word) + " " + eb.Word : null;
        }

        // przypadek po przyimku (kontekst): poza / przed / nad / pod / między łączą się z narzędnikiem, nigdy z dopełniaczem na -u:
        // poza domu -> poza domem, przed sklepu -> przed sklepem (tylko gdy forma na -em jest w słowniku)
        static readonly HashSet<string> _zNarzednikiem = new HashSet<string> { "poza", "przed", "przede", "nad", "nade", "pod", "pode", "między" };
        static string CaseFix(string prev, string word)
        {
            var w = word.ToLowerInvariant();
            if (!_zNarzednikiem.Contains(prev.ToLowerInvariant()) || w.Length < 3 || !w.EndsWith("u") || !word.All(char.IsLetter)) return null;
            var v = w.Substring(0, w.Length - 1) + "em"; if (!InMain(v)) return null;
            return prev + " " + (char.IsUpper(word[0]) ? char.ToUpperInvariant(v[0]) + v.Substring(1) : v);
        }

        // 📐 zgoda przymiotnika z rzeczownikiem (właściciel 2026-12-23): kolejna próbę → kolejną próbę, paczkę najnowsza → paczkę najnowszą, te grafikę → tę grafikę, są różnicę → są różnice.
        // Bez list form: przymiotnik = istnieje „kolejny” i „kolejnego”, rzeczownik na -ę = istnieje „próba” i nie jest to czasownik (proszę, wolę, robię)
        static bool Jest(string w) => _main != null && _main.Contains(w) || Full is Hunspell h && h.Known(w);
        static bool Przymiotnik(string rdzen) => rdzen.Length >= 2 && !rdzen.EndsWith("ąc", StringComparison.Ordinal) && (rdzen == "moj" || rdzen == "twoj" || rdzen == "swoj" || rdzen == "jedn" || (Jest(rdzen + "ego") || Jest(rdzen + "iego")) && (Jest(rdzen + "y") || Jest(rdzen + "i") || Jest(rdzen)));
        static bool RzeczownikE(string w) { if (w.Length < 4 || w[w.Length - 1] != 'ę' || w == "trochę") return false; var r = w.Substring(0, w.Length - 1); return Jest(r + "a") && !Jest(r + "isz") && !Jest(r + "esz") && !Jest(r + "ysz") && !Jest(r + "sz") && !Jest(r + "asz"); }
        static readonly HashSet<string> _mnogie = new HashSet<string> { "są", "te", "tamte", "dwie", "trzy", "cztery", "obie", "wszystkie", "niektóre", "różne", "jakieś" };
        static readonly HashSet<string> _liczebniki = new HashSet<string> { "są", "dwie", "trzy", "cztery" };
        static readonly HashSet<string> _niePoRz = new HashSet<string> { "która", "jaka", "sama", "moja", "twoja", "swoja", "nasza", "wasza", "każda", "inna", "żadna", "druga", "jedna", "cała", "nowa", "dobra", "pewna", "taka" };   // „aplikacje, która…”, „opcje, każda…” - zaczynają nową myśl
        static string LiczbaMnoga(string rdzen) => new[] { "e", "y", "i" }.Select(k => rdzen + k).FirstOrDefault(Jest);   // różnice, godziny, książki
        static string Zgoda(string prev, string word)
        {
            var p = prev.ToLowerInvariant(); var w = word.ToLowerInvariant();
            if (Lang != "pl" || Full == null || p.Length < 2 || w.Length < 3 || !p.All(char.IsLetter) || !w.All(char.IsLetter)) return null;
            string pr = p.Substring(0, p.Length - 1), wr = w.Substring(0, w.Length - 1); string A(string x, string y) => (char.IsUpper(prev[0]) ? char.ToUpperInvariant(x[0]) + x.Substring(1) : x) + " " + (char.IsUpper(word[0]) ? char.ToUpperInvariant(y[0]) + y.Substring(1) : y);
            if (w[w.Length - 1] == 'ę')
            {
                if (!RzeczownikE(w)) return null;
                if (p == "te") return A("tę", w);
                if (_liczebniki.Contains(p) && LiczbaMnoga(wr) is string lm) return A(p, lm);
                return p[p.Length - 1] == 'a' && p != "sama" && p != "dobra" && p != "pewna" && !Brzydkie(p) && Przymiotnik(pr) && Jest(pr + "ą") ? A(pr + "ą", w) : null;   // „dobra, paczkę wysłałem” - dobra = zgoda, nie przymiotnik
            }
            // swoją animacje → swoją animację; animacje powitalna → animację powitalną
            if (w[w.Length - 1] == 'e' && p[p.Length - 1] == 'ą' && RzeczownikE(wr + "ę") && Przymiotnik(pr) && Jest(pr + "a")) return A(p, wr + "ę");
            if (w[w.Length - 1] == 'a' && p.EndsWith("cje", StringComparison.Ordinal) && RzeczownikE(pr + "ę") && !_niePoRz.Contains(w) && Przymiotnik(wr) && Jest(wr + "ą")) return A(pr + "ę", wr + "ą");
            return w[w.Length - 1] == 'a' && (p == "tę" || RzeczownikE(p)) && w != "sama" && Przymiotnik(wr) && Jest(wr + "ą") ? A(p, wr + "ą") : null;
        }
        // literówki widoczne dopiero z poprzednim słowem (właściciel 2026-12-23): prze program → przez program, s iecią → siecią, do klepu → do sklepu, w senie → w sensie
        static readonly HashSet<string> _poPrze = new HashSet<string> { "do", "na", "ku", "w", "we", "naprzód", "dalej", "wciąż", "się", "przed", "i", "a" };   // „tłum prze do przodu” - prawdziwe „prze”
        static string Sklej(string prev, string word)
        {   // sama spółgłoska i nieistniejące słowo, razem dobre: spacja w środku słowa
            if (Lang != "pl" || Full == null || prev?.Length != 1 || string.IsNullOrEmpty(word) || word.Length < 3 || !char.IsLetter(prev[0]) || "aiouwz".IndexOf(char.ToLowerInvariant(prev[0])) >= 0 || !word.All(char.IsLower)) return null;
            return !Jest(word) && !(Foreign is Dictionary<string, int> fo && fo.ContainsKey(word)) && Jest(prev.ToLowerInvariant() + word) ? prev + word : null;
        }
        static string Literowka(string prev, string word)
        {
            if (Sklej(prev, word) is string sk) return sk;
            var p = prev.ToLowerInvariant(); var w = word.ToLowerInvariant(); if (Lang != "pl" || Full == null || _foldAll == null || !w.All(char.IsLetter)) return null;
            if (p == "prze") return w.Length < 3 || _poPrze.Contains(w) || Jest(p + w) ? null : (char.IsUpper(prev[0]) ? "Przez " : "przez ") + word;
            // po przyimku: rzadkie słowo spoza listy częstych, a z jedną brakującą literą bardzo częste; nie na końcu (o pomoc - nie „o pomocy”)
            if (w.Length < 4 || w == "tylu" || !_przyimki.Contains(p) || _main.Contains(w) || !Jest(w) || PairCount(p + " " + w) >= 2) return null; lock (_ownFold) if (_ownFold.ContainsValue(w)) return null;   // tak piszesz albo to Twoje słowo - zostaje
            string b = null; int br = 3000; for (int i = 0; i < w.Length; i++) foreach (var c in "aąbcćdeęfghijklłmnńoóprsśtuwyzźż") { var v = w.Insert(i, c.ToString()); if (_foldAll.TryGetValue(Fold(v), out var l) && l.FirstOrDefault(e => e.Word == v) is Entry e1 && e1.Rank < br) { br = e1.Rank; b = v; } }
            return b == null || Brzydkie(b) ? null : prev + " " + Wielk(word, b);
        }
        // wpisane bez ogonków po słowie w liczbie mnogiej: są roznice → różnice (nie „różnicę”), nowe piosenki…
        static string Mnoga(string r)
        {
            var p = Prev?.ToLowerInvariant(); if (Lang != "pl" || string.IsNullOrEmpty(p) || r.Length < 4 || r[r.Length - 1] != 'ę' || !(_mnogie.Contains(p) || p.Length > 3 && p[p.Length - 1] == 'e' && Przymiotnik(p.Substring(0, p.Length - 1)))) return r;
            if (!RzeczownikE(r)) return r; var rd = r.Substring(0, r.Length - 1); return _liczebniki.Contains(p) ? LiczbaMnoga(rd) ?? r : Jest(rd + "e") ? rd + "e" : r;
        }

        // "nie" + slowo, ktore piszemy razem (przymiotnik, przyslowek, rzeczownik): nie dobry -> niedobry - propozycja, nie automat (bywa "nie ma" / "niema")
        internal static string JoinNie(string prev, string word)
        {
            if (_main == null || string.IsNullOrEmpty(word) || !string.Equals(prev, "nie", StringComparison.OrdinalIgnoreCase) || !word.All(char.IsLetter)) return null;
            var j = "nie" + word.ToLowerInvariant();
            return _main.Contains(j) && !IsVerbish(word) ? (char.IsUpper(prev[0]) ? "N" + j.Substring(1) : j) : null;
        }

        // interpunkcja: przecinek przed spojnikami i zaimkami wzglednymi (wiem, że...; dom, który...; idę, bo...).
        // Bez przecinka, gdy slowo zaczyna zdanie albo poprzednie slowo to czesc spojnika (mimo że, chyba że, zwłaszcza że)
        // albo spojnik laczacy (i że, a że, oraz że, lub że, czy że, albo że) - tam przecinka nie stawiamy.
        static readonly HashSet<string> _commaBefore = new HashSet<string> { "że", "żeby", "aby", "bo", "ale", "lecz", "gdyż", "ponieważ", "jeśli", "jeżeli", "chociaż", "choć", "czyli", "a", "więc", "zatem", "natomiast", "gdy", "kiedy", "gdzie", "dlaczego", "jakby", "gdyby", "zanim", "dopóki", "póki", "odkąd", "dokąd", "skąd", "czemu", "jakoby",
            "który", "która", "które", "którego", "której", "któremu", "którym", "którą", "których", "którzy", "którymi" };
        static readonly HashSet<string> _poCzasowniku = new HashSet<string> { "jak", "czy", "co", "ile", "kto", "kogo", "komu", "kim", "czym", "czego", "by", "jaki", "jaka", "jakie", "jakim", "jakiego", "jakiej" };
        static readonly HashSet<string> _noCommaAfter = new HashSet<string> { "mimo", "pomimo", "chyba", "zwłaszcza", "tylko", "dlatego", "tak", "podczas", "zanim", "nim", "przy", "po", "w", "z", "na", "do", "o", "od", "za", "przez", "dla", "u", "tam", "wtedy", "zawsze", "nawet", "właśnie", "jak", "jakby", "kiedy", "gdy", "gdzie", "dlaczego", "więc", "zatem", "natomiast",
            "i", "a", "oraz", "lub", "albo", "czy", "ani", "ni", "bądź", "że", "bo", "ale", "aby", "żeby", "lecz", "co", "jak", "niż" };   // bez „to”: „chodzi o to, że”, „to, który”
        // po tych slowach "ze" to prawie zawsze "że" - poprawiamy od razu po spacji (myślę ze -> myślę, że), bez czekania na nastepne slowo
        static readonly HashSet<string> _zeHeads = new HashSet<string> { "myślę", "myśli", "myślisz", "myślał", "myślała", "myśleliśmy", "wiem", "wiesz", "wie", "wiemy", "wiedział", "wiedziała",
            "mówię", "mówi", "mówisz", "mówił", "mówiła", "mówią", "powiem", "powiedział", "powiedziała", "powiedziałem", "powiedziałam", "sądzę", "sądzi", "uważam", "uważa", "uważasz",
            "czuję", "widzę", "widać", "widzisz", "słyszę", "słyszałem", "słyszałam", "nadzieję", "wydaje", "wydawało", "okazało", "okazuje", "pamiętam", "pamiętaj", "zapomniałem", "zapomniałam",
            "cieszę", "obiecuję", "obiecałem", "twierdzi", "twierdzę", "przyznaję", "wierzę", "wątpię", "rozumiem", "napisał", "napisała", "pisze", "dowiedziałem", "dowiedziałam",
            "prawda", "pewnie", "jasne", "ważne", "możliwe", "szkoda", "dobrze", "fakt", "znaczy", "chodzi", "tak", "chyba", "mimo", "pomimo", "to", "dlatego", "zwłaszcza", "tylko", "się", "sam", "sama" };
        internal static string ZeNow(string ze, string prev)
        {
            if (!string.Equals(ze, "ze", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(prev) || !prev.All(char.IsLetter)) return null;
            if (!_zeHeads.Contains(prev.ToLowerInvariant()) && !IsVerbish(prev)) return null;   // po czasowniku (powiedzieć ze, wiedział ze) - tez "że"; "ze mną" dalej wraca do "ze"
            if (PairCount(prev.ToLowerInvariant() + " ze") > PairCount(prev.ToLowerInvariant() + " że")) return null;   // u Ciebie po tym slowie zwykle "ze" (wyuczone)
            return char.IsUpper(ze[0]) ? "Że" : "że";
        }

        // "ze" zamiast "że" (bez AltGr): rozpoznane po nastepnym slowie. Przyimek zostaje: ze mną, ze szkoły, ze względu, ze wszystkimi;
        // "że" przed zwyklym slowem albo czasownikiem: ze to -> że to, ze zrobił -> że zrobił. Zwraca zamiennik "ze" (z przecinkiem) albo null
        static readonly string[] _poZe = { "a", "ą", "y", "i", "u", "ej", "ego", "ych", "ich", "ów", "em", "im", "ym" };
        static readonly HashSet<string> _zePrzed = new HashSet<string> { "skoro", "znowu", "znów", "zwłaszcza", "wróci", "wraca", "wstawia", "wskakuj", "wzywa", "włącza", "włączy", "wyłączy", "sprawdza", "sprawdzi", "spotka", "spotyka", "spada", "spowalnia", "sprawi", "sprawia", "skończy", "skacze", "stoi", "stawia", "strzela", "szuka", "szkodzi", "słucha", "słyszy", "służy", "zgadza", "zgodzi", "zgłasza", "zdarza", "zdarzy", "zmienia", "zmieni", "znika", "zniknęli", "znaczy", "znajdzie", "zrobi", "zwraca", "zwróci", "zdąży", "zbliża", "świeci", "zna", "śpi", "zwalnia" };   // zaczynają się jak „ze sklepu”, ale zawsze po „że”
        internal static string ZeAsZe(string ze, string next, string before)
        {
            if (!string.Equals(ze, "ze", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(next) || !next.All(char.IsLetter)) return null;
            var n = next.ToLowerInvariant(); const string v = "aąeęioóuy"; var nf = Fold(n);
            bool prep = nf == "mna" || n == "mnie" || nf == "soba"   // ze mną, ze sobą - także napisane bez ogonków (soba); „że sobie” to zawsze „że”
                || n.StartsWith("wszystk", StringComparison.Ordinal) && n != "wszystko" && n != "wszystkie"
                || n.Length > 1 && "szśźżwfł".IndexOf(n[0]) >= 0 && v.IndexOf(n[1]) < 0 && !n.StartsWith("wszys", StringComparison.Ordinal)
                    && (n[0] != 'w' || "szłrnśżź".IndexOf(n[1]) >= 0)   // ze wsi, ze względu, ze włosów; ale że wpisywanie, że wcale
                    && !new[] { "ł", "łem", "łam", "łeś", "łaś", "ć", "ę", "sz", "my", "cie", "ają", "ują", "eją", "iła", "yła", "ęła", "ili", "yli", "ęli", "iły", "yły" }.Any(x => n.EndsWith(x, StringComparison.Ordinal)) && !_zePrzed.Contains(n)
                    && _poZe.Any(x => n.EndsWith(x, StringComparison.Ordinal));   // po „ze” tylko odmiana (ze sklepu, ze strony, ze słownika) - „ze szybko”, „ze schowek”, „ze sprawdzone”, „ze zrobił” to „że”
            // pewne z gramatyki - nauka tego nie zmienia: „ze sobą”, „ze sklepu”, „ze starymi”; „że to”, „że jest” (przed samogłoską i zwykłą sylabą „ze” nie występuje)
            bool pewnePrep = prep && (nf == "mna" || nf == "soba" || new[] { "u", "ej", "ego", "ych", "ich", "ami", "imi", "ymi", "im", "ym", "em" }.Any(x => n.EndsWith(x, StringComparison.Ordinal)));
            bool pewneZe = !prep && (v.IndexOf(n[0]) >= 0 || n.Length > 1 && v.IndexOf(n[1]) >= 0 && "szśźż".IndexOf(n[0]) < 0 || nf == "sie" || nf == "sobie");
            if (!pewnePrep && !pewneZe) { int ze2 = PairCount("ze " + n), zz = PairCount("że " + n); if (ze2 != zz) prep = ze2 > zz; }   // reszta - tak, jak zwykle piszesz
            if (prep) return null;
            var r = char.IsUpper(ze[0]) ? "Że" : "że";
            return NeedsComma("że", before) ? ", " + r : r;
        }

        // „dom, w którym”, „ludzie, z którymi”: przecinek przed przyimkiem, gdy po nim „który” (i przed „czego / kogo” po przyimku: „nie wiem, o czym”)
        static readonly HashSet<string> _przyimki = new HashSet<string> { "w", "we", "na", "z", "ze", "do", "o", "od", "przez", "dla", "przy", "po", "za", "pod", "nad", "przed", "u", "między", "bez", "obok", "wobec", "dzięki", "według", "mimo", "około", "spośród" };
        static readonly HashSet<string> _ktory = new HashSet<string> { "który", "która", "które", "którego", "której", "któremu", "którym", "którą", "których", "którzy", "którymi" };
        internal static bool PrepKtory(string word, string prev, string prev2)
        {
            if (string.IsNullOrEmpty(word) || string.IsNullOrEmpty(prev) || string.IsNullOrEmpty(prev2) || !prev2.All(char.IsLetter)) return false;
            var p2 = prev2.ToLowerInvariant();
            return _ktory.Contains(word.ToLowerInvariant()) && _przyimki.Contains(prev.ToLowerInvariant()) && !_przyimki.Contains(p2) && !_noCommaAfter.Contains(p2);
        }
        internal static bool NeedsComma(string word, string prev)
        {
            if (string.IsNullOrEmpty(word) || string.IsNullOrEmpty(prev) || !prev.All(char.IsLetter)) return false;
            var wl = word.ToLowerInvariant(); var pl = prev.ToLowerInvariant();
            // pytanie zależne po czasowniku: „nie wiem, jak / czy / co / ile / kto”, „chcę, by”; bez czasownika - porównanie albo zwykłe słowo („taki jak”, „ty czy ja”, „co dzień”)
            if (_poCzasowniku.Contains(wl)) return IsVerbish(pl) && !_noCommaAfter.Contains(pl) && !(wl == "by" && (pl == "był" || pl == "była" || pl == "było" || pl == "byli" || pl == "były"));
            return _commaBefore.Contains(wl) && !_noCommaAfter.Contains(pl);
        }

        // podwojne litery to ten sam klawisz - na sladzie jeden punkt
        static string Collapse(string keys)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in keys) if (sb.Length == 0 || sb[sb.Length - 1] != c) sb.Append(c);
            return sb.ToString();
        }

        static double Dist(Point a, Point b) { var dx = a.X - b.X; var dy = a.Y - b.Y; return Math.Sqrt(dx * dx + dy * dy); }

        // n punktow rowno rozlozonych na lamanej
        internal static Point[] Resample(IList<Point> pts, int n)
        {
            var res = new Point[n];
            if (pts.Count == 0) return res;
            double total = 0; for (int i = 1; i < pts.Count; i++) total += Dist(pts[i - 1], pts[i]);
            if (total < 1e-6) { for (int i = 0; i < n; i++) res[i] = pts[0]; return res; }
            double step = total / (n - 1), acc = 0; int seg = 1; var prev = pts[0]; res[0] = pts[0]; int k = 1;
            while (k < n - 1 && seg < pts.Count)
            {
                var d = Dist(prev, pts[seg]);
                if (acc + d >= step && d > 0)
                {
                    var t = (step - acc) / d;
                    var q = new Point(prev.X + t * (pts[seg].X - prev.X), prev.Y + t * (pts[seg].Y - prev.Y));
                    res[k++] = q; prev = q; acc = 0;
                }
                else { acc += d; prev = pts[seg]; seg++; }
            }
            while (k < n) res[k++] = pts[pts.Count - 1];
            return res;
        }

        // najlepsze slowa dla sladu; keys - srodki klawiszy liter a-z, keyW - odstep miedzy klawiszami,
        // learned - ile razy uzytkownik wybral slowo (wyzej na liscie)
        internal static List<string> Recognize(IList<Point> trace, IDictionary<char, Point> keys, double keyW, IDictionary<string, int> learned = null, int count = 3, string prev = null)
        {
            var result = new List<string>();
            if (_words == null || trace.Count < 2 || keys.Count == 0) return result;
            const int N = 32;
            trace = Steady(trace, keyW);
            var g = Resample(trace, N);
            // klawisze w poblizu poczatku i konca sladu
            Func<Point, List<char>> near = p =>
            {
                var l = keys.Where(kv => Dist(kv.Value, p) <= keyW * 0.95).Select(kv => kv.Key).ToList();
                if (l.Count == 0) l.Add(keys.OrderBy(kv => Dist(kv.Value, p)).First().Key);
                return l;
            };
            var starts = near(trace[0]); var ends = near(trace[trace.Count - 1]);
            double gLen = 0; for (int i = 1; i < trace.Count; i++) gLen += Dist(trace[i - 1], trace[i]);
            var scored = new List<(string W, double S)>();
            foreach (var s in starts)
                foreach (var e in ends)
                {
                    if (!_byEnds.TryGetValue("" + s + e, out var list)) continue;
                    foreach (var w in list)
                    {
                        if (w.Keys.Length == 1 && gLen > keyW) continue;   // jedna litera - tylko przy krotkim sladzie
                        var path = w.Keys.Select(c => keys.TryGetValue(c, out var p) ? p : new Point(double.NaN, 0)).ToList();
                        if (path.Any(p => double.IsNaN(p.X))) continue;
                        // nauka: Twoj wlasny ksztalt przeciagniecia tego slowa (zapamietany przy wczesniejszym pisaniu) - sprawdzany przed filtrami,
                        // bo Twoj ruch moze omijac klawisze, ktore "powinny" byc na sladzie
                        double d = double.MaxValue;
                        lock (_mine) if (_mine.TryGetValue(w.Word, out var mine)) foreach (var m in mine) d = Math.Min(d, Distance(g, m, keyW) * 0.8);
                        double tLen = 0; for (int i = 1; i < path.Count; i++) tLen += Dist(path[i - 1], path[i]);
                        bool ok = !(tLen > gLen * 1.8 + keyW || gLen > tLen * 1.8 + keyW);   // zupelnie inna dlugosc
                        // kazda litera slowa musi lezec blisko sladu
                        if (ok) foreach (var p in path) if (g.Min(q => Dist(p, q)) > keyW * 1.1) { ok = false; break; }
                        if (ok) d = Math.Min(d, Distance(g, Resample(path, N), keyW));
                        if (d == double.MaxValue) continue;
                        int used = 0; learned?.TryGetValue(w.Word, out used);
                        // nauka kolejnosci: slowo, ktore zwykle piszesz po poprzednim, wygrywa z podobnym ksztaltem (np. "jestem" -> "michał")
                        int pair = 0; if (prev != null) lock (_pairs) _pairs.TryGetValue(prev + " " + w.Word, out pair);
                        scored.Add((w.Word, d + 0.06 * Math.Log(w.Rank + 2) - Math.Min(0.5, 0.15 * used) - Math.Min(0.4, 0.2 * pair)));
                    }
                }
            // propozycje tylko bliskie najlepszemu - bez przypadkowych, dziwnych slow
            double best = scored.Count > 0 ? scored.Min(x => x.S) : 0;
            // niepewnie: drugie slowo pasuje prawie tak samo - klawiatura zapyta "Poprawic na:"
            var order = scored.Select(x => x.S).OrderBy(x => x).ToList();
            LastUncertain = order.Count > 1 && order[1] - order[0] < 0.08;
            foreach (var x in scored.OrderBy(x => x.S)) { if (x.S > best + 0.25) break; if (!result.Contains(x.W)) result.Add(x.W); if (result.Count >= count) break; }
            return result;
        }

        internal static volatile bool LastUncertain;
        static readonly Dictionary<string, int> _pairs = new Dictionary<string, int>();
        internal static void LearnPair(string prev, string word)
        {
            if (string.IsNullOrEmpty(prev) || string.IsNullOrEmpty(word)) return;
            var k = prev.ToLowerInvariant() + " " + word.ToLowerInvariant();
            lock (_pairs) { _pairs[k] = (_pairs.TryGetValue(k, out var n) ? n : 0) + 1; if (_pairs.Count > 21000) foreach (var old in _pairs.OrderBy(x => x.Value).Take(1000).Select(x => x.Key).ToList()) _pairs.Remove(old); }   // pelne - 1000 najrzadszych naraz (nie sortowanie przy kazdym slowie)
        }

        // trojki slow (zwroty): "daj znać" -> "jak"; ten sam zapis co pary (klucz z dwiema spacjami)
        // Twoje poprawki: slowo skasowane i wpisane od nowa (kmoputer -> komputer) - nastepnym razem poprawiane samo
        static readonly Dictionary<string, string> _myFix = new Dictionary<string, string>();

        // 🔄 wymiana nauki z klawiatura telefonu: pary slow i Twoje poprawki - laczone, nic nie kasowane
        internal static Dictionary<string, int> SyncPairs() { lock (_pairs) return _pairs.OrderByDescending(x => x.Value).Take(1000).ToDictionary(x => x.Key, x => x.Value); }
        internal static Dictionary<string, string> SyncFixes() { lock (_myFix) return new Dictionary<string, string>(_myFix); }
        internal static void SyncMerge(IDictionary<string, int> p, IDictionary<string, string> fx)
        {
            if (p != null) lock (_pairs) foreach (var kv in p) if (kv.Key.Count(c => c == ' ') == 1 && (!_pairs.TryGetValue(kv.Key, out var n) || n < kv.Value)) _pairs[kv.Key] = Math.Min(kv.Value, 1000);
            if (fx != null) lock (_myFix) foreach (var kv in fx) if (kv.Key.Length is >= 2 and <= 40 && kv.Value?.Length is >= 2 and <= 40 && !_myFix.ContainsKey(kv.Key)) _myFix[kv.Key] = kv.Value;
        }
        internal static bool LearnFix(string typo, string fix, string prev = null)
        {
            if (string.IsNullOrEmpty(typo) || string.IsNullOrEmpty(fix) || typo.Length < 3 || fix.Length < 2 || !typo.All(char.IsLetter) || !fix.All(char.IsLetter)) return false;
            string t = typo.ToLowerInvariant(), f = fix.ToLowerInvariant();
            // dobre słowo przepisane na inne podobne (miło -> miało po „być”, klawiaturą -> klawiatura) - zapamiętane z poprzednim słowem: następnym razem w tym miejscu poprawi samo
            if (t != f && !string.IsNullOrEmpty(prev) && prev.All(char.IsLetter) && (_main != null && _main.Contains(t) || Full is Hunspell fk && fk.Known(t)) && Edits(t, f) <= 2)
            { lock (_myFix) { _myFix[prev.ToLowerInvariant() + " " + t] = f; if (_myFix.Count > 2000) _myFix.Remove(_myFix.Keys.First()); } return true; }
            if (t == f || _main == null || _main.Contains(t) || Full is Hunspell fl && fl.Known(t) || Edits(t, f) > Math.Max(1, Math.Min(2, t.Length / 3))) return false;   // poprawne slowo zmienione na inne albo zupelnie inne slowo - to nie literowka
            lock (_myFix) { _myFix[t] = f; if (_myFix.Count > 2000) _myFix.Remove(_myFix.Keys.First()); }
            return true;
        }
        // odleglosc edycyjna z zamiana sasiednich liter (kmoputer / komputer = 1)
        static int Edits(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                {
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            return d[a.Length, b.Length];
        }
        static IEnumerable<string> FixLines() { lock (_myFix) return _myFix.Select(kv => ">" + kv.Key + "\t" + kv.Value).ToList(); }

        // cale zdania: czesto powtarzane (co najmniej 2 razy) podsuwane na pasku nad propozycjami, Ctrl+Spacja wstawia reszte.
        // Za pierwszym razem tylko skrot zdania (bez tresci) - jednorazowe wiadomosci nie zostaja w pliku nauki (jak w telefonie)
        static readonly Dictionary<string, int> _sentences = new Dictionary<string, int>();
        static readonly HashSet<int> _seenOnce = new HashSet<int>();
        static int SentHash(string t) { unchecked { int h = 0; foreach (var c in t.ToLowerInvariant()) h = h * 31 + c; return h; } }
        internal static void LearnSentence(string text)
        {
            text = text?.Trim(); if (string.IsNullOrEmpty(text) || text.Length < 8 || text.Length > 200 || text.Count(c => c == ' ') < 2) return;
            lock (_sentences)
            {
                if (_sentences.TryGetValue(text, out var n)) { _sentences[text] = Math.Min(n + 1, 1000); return; }
                if (_seenOnce.Add(SentHash(text))) { if (_seenOnce.Count > 1000) _seenOnce.Clear(); return; }
                _sentences[text] = 2; if (_sentences.Count > 500) _sentences.Remove(_sentences.OrderBy(x => x.Value).First().Key);
            }
        }
        internal static string SentenceRest(string prefix)
        {
            prefix = prefix?.TrimStart(); if (string.IsNullOrEmpty(prefix) || prefix.Length < 4) return null;
            lock (_sentences)
            {
                var best = _sentences.Where(kv => kv.Value >= 2 && kv.Key.Length > prefix.Length + 2 && kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).OrderByDescending(kv => kv.Value).FirstOrDefault();
                return best.Key?.Substring(prefix.Length);
            }
        }
        static IEnumerable<string> SentenceLines() { lock (_sentences) return _sentences.Where(kv => kv.Value >= 2).Select(kv => "*" + kv.Value + "\t" + kv.Key).Concat(_seenOnce.Select(h => "#" + h)).ToList(); }
        // biezace zdanie (slowa juz w tekscie, z przecinkami) - do nauki i podpowiedzi zdan
        internal sealed class SentenceBuf
        {
            readonly List<string> _w = new List<string>(); readonly List<bool> _comma = new List<bool>();
            internal void Word(string w, bool commaBefore, bool commaAfter)
            {
                lock (_w) { if (commaBefore && _comma.Count > 0) _comma[_comma.Count - 1] = true; _w.Add(w); _comma.Add(commaAfter); if (_w.Count > 40) Clear(); }
            }
            internal void Replace(string last, bool commaBefore) { lock (_w) if (_w.Count > 0) { _w[_w.Count - 1] = last; if (commaBefore && _w.Count > 1) _comma[_w.Count - 2] = true; } }
            internal void RemoveLast() { lock (_w) if (_w.Count > 0) { _w.RemoveAt(_w.Count - 1); _comma.RemoveAt(_comma.Count - 1); } }
            internal void Clear() { lock (_w) { _w.Clear(); _comma.Clear(); } }
            internal string Text(bool trailing) { lock (_w) return string.Concat(_w.Select((x, i) => x + (i < _w.Count - 1 || trailing ? (_comma[i] ? ", " : " ") : ""))); }
        }

        static int PairCount(string k) { lock (_pairs) return _pairs.TryGetValue(k, out var c) ? c : 0; }
        static string KontekstSi(string w)
        {
            var p = Prev?.ToLowerInvariant(); if (string.IsNullOrEmpty(p) || w.Length < 2 || _main == null || PairCount(p + " " + w) > 0) return null;   // tak już pisałeś - zostaje
            string best = null; int bn = 4;   // najmniej 5 razy tak pisałeś
            void Sp(string v) { if (v == w || !_main.Contains(v)) return; int n = PairCount(p + " " + v); if (n > bn) { bn = n; best = v; } }
            const string lit = "aąbcćdeęfghijklłmnńoóprsśtuwyzźż";
            for (int i = 0; i <= w.Length; i++)
            {
                if (i < w.Length) Sp(w.Remove(i, 1));   // litera za dużo (minie → mnie)
                foreach (var c in lit) { Sp(w.Insert(i, c.ToString())); if (i < w.Length && c != w[i]) Sp(w.Substring(0, i) + c + w.Substring(i + 1)); }   // litery brak albo pomylona
                if (i + 1 < w.Length) Sp(w.Substring(0, i) + w[i + 1] + w[i] + w.Substring(i + 2));   // zamienione miejscami
            }
            return best;
        }

        // kontekst z Twojego pisania: po tym slowie zwykle piszesz inne, bardzo podobne (to pewni -> to pewnie) - po co najmniej 3 razach
        static readonly HashSet<string> _zbyt = new HashSet<string> { "mała", "duża", "droga", "długa", "krótka", "gruba", "cienka", "ciężka", "lekka", "wysoka", "niska", "szeroka", "wąska", "ciepła", "zimna", "gorąca", "młoda", "stara", "wolna", "szybka", "głośna", "cicha", "jasna", "ciemna", "słaba", "mocna", "tania", "bogata", "biedna", "daleka", "bliska", "późna", "wczesna", "ostra", "słodka", "kwaśna", "pełna", "pusta", "trudna", "łatwa", "dobra", "zła", "ładna", "brzydka", "mądra", "głupia", "grzeczna", "miła", "chuda", "wielka" };   // „za mała” = zbyt mała - bez zmiany
        static readonly HashSet<string> _narz = new HashSet<string> { "za", "pod", "nad", "przed", "z", "ze", "między", "pomiędzy", "przede", "nade", "pode", "poza", "zza" };
        internal static string ContextFix(string prev, string word, ICollection<string> keep = null)
        {
            if (string.IsNullOrEmpty(prev) || word == null || word.Length < 3 || !word.All(char.IsLetter)) return null;
            var p = prev.ToLowerInvariant(); var w = word.ToLowerInvariant();
            if (keep != null && keep.Contains(w)) return null;
            lock (_myFix) if (_myFix.TryGetValue(p + " " + w, out var mc)) return char.IsUpper(word[0]) ? char.ToUpperInvariant(mc[0]) + mc.Substring(1) : mc;   // Twoja poprawka w tym miejscu zdania
            // 📐 gramatyka a/ą (słowo bez polskiej litery): po „za, pod, nad, przed, z, między…” narzędnik (za kanapa → za kanapą), po słowie na „ą” zgoda (taką moja → taką moją);
            // tylko gdy forma z „ą” istnieje i Ty nie piszesz tej pary (wtedy zostaje jak piszesz)
            if (w.Length >= 3 && w[w.Length - 1] == 'a' && PairCount(p + " " + w) < 2 && (_narz.Contains(p) && !((p == "za" || p == "z") && _zbyt.Contains(w)) && !(p == "z" && (w == "osobna" || w == "dawna" || w == "grubsza" || w == "polska" || w == "angielska")) || p.Length >= 3 && p[p.Length - 1] == 'ą' && p != "są"))
            {
                var wa = w.Substring(0, w.Length - 1) + "ą";
                if (_main != null && _main.Contains(wa) || Full is Hunspell fg && fg.Known(wa)) return char.IsUpper(word[0]) ? char.ToUpperInvariant(wa[0]) + wa.Substring(1) : wa;
            }
            if (PairCount(p + " " + w) > 0) return null;
            // poprawne słowo nigdy nie zmieniane z nawyku (właściciel 2026-11-29: „Velivo klawiatura” → „klawiaturą” - obie formy dobre, liczy się, co piszesz);
            // tylko literówka - po 3 razach tej samej pary
            if (_main != null && _main.Contains(w) || Full is Hunspell fc && fc.Known(w)) return null;
            string best = null; int bn = 2;
            lock (_pairs)
                foreach (var kv in _pairs)
                {
                    if (kv.Value <= bn || !kv.Key.StartsWith(p + " ", StringComparison.Ordinal)) continue;
                    var c = kv.Key.Substring(p.Length + 1); if (c == w || c.Contains(' ')) continue;
                    if (Dist(Fold(w), Fold(c), 3) <= 2) { best = c; bn = kv.Value; }
                }
            return best == null ? null : char.IsUpper(word[0]) ? char.ToUpperInvariant(best[0]) + best.Substring(1) : best;
        }
        internal static void LearnTriple(string prev2, string prev, string word)
        {
            if (string.IsNullOrEmpty(prev2) || string.IsNullOrEmpty(prev) || string.IsNullOrEmpty(word)) return;
            LearnPair(prev2.ToLowerInvariant() + " " + prev.ToLowerInvariant(), word);
        }

        static List<KeyValuePair<string, int>> Following(string ctx)
        {
            var k = ctx + " ";
            lock (_pairs) return _pairs.Where(kv => kv.Key.StartsWith(k, StringComparison.Ordinal) && kv.Key.IndexOf(' ', k.Length) < 0).OrderByDescending(kv => kv.Value).ToList();   // jak Gboard / SwiftKey: następne słowo podpowiadane już po pierwszym razie (częstsze wyżej)
        }

        // nastepne slowo: najpierw po dwoch poprzednich (zwrot), potem po jednym; plus caly zwrot, gdy pisany co najmniej 2 razy
        internal static List<string> NextWords(string prev, string prev2 = null, int count = 3)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(prev)) return res;
            string p = prev.ToLowerInvariant(), p2 = prev2?.ToLowerInvariant();
            var cands = new List<KeyValuePair<string, int>>();
            if (!string.IsNullOrEmpty(p2)) cands.AddRange(Following(p2 + " " + p).Select(kv => new KeyValuePair<string, int>(kv.Key, kv.Value + 1000)));   // zwrot ma pierwszenstwo
            cands.AddRange(Following(p));
            foreach (var kv in cands) { var w = kv.Key.Substring(kv.Key.LastIndexOf(' ') + 1); if (!res.Contains(w)) res.Add(w); }
            // caly zwrot: od najpewniejszego slowa dalej, poki kolejne slowo jest czeste (najwyzej 5 slow)
            if (res.Count > 0)
            {
                var phrase = new List<string> { res[0] }; string a = p, b = res[0];
                for (int i = 0; i < 4; i++)
                {
                    var nx = Following(a + " " + b).FirstOrDefault();
                    if (nx.Key == null || nx.Value < 2) break;   // cały zwrot po 2 razach (było 3)
                    var w = nx.Key.Substring(nx.Key.LastIndexOf(' ') + 1); if (w == p || w == p2 || phrase.Contains(w)) break;   // zwrot nie zawija się w kółko (… dotrzesz daj znać)
                    phrase.Add(w); a = b; b = w;
                }
                if (phrase.Count >= 2) res.Insert(0, string.Join(" ", phrase));
            }
            return res.Take(count).ToList();
        }

        static IEnumerable<string> ShapeLines()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            lock (_mine) return _mine.SelectMany(kv => kv.Value.Select(sh => "~" + kv.Key + "\t" + string.Join(" ", sh.Select(p => p.X.ToString("0.#", ci) + "," + p.Y.ToString("0.#", ci))))).ToList();
        }
        static IEnumerable<string> PairLines() { lock (_pairs) return _pairs.Select(kv => "=" + kv.Key + "\t" + kv.Value).ToList(); }

        static void ReadShape(string line)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var t = line.Substring(1).Split('\t'); if (t.Length != 2) return;
            var pts = t[1].Split(' ').Select(q => q.Split(',')).Where(q => q.Length == 2).Select(q => new Point(double.Parse(q[0], ci), double.Parse(q[1], ci))).ToArray();
            if (pts.Length != 32) return;
            lock (_mine) { if (!_mine.TryGetValue(t[0], out var l)) _mine[t[0]] = l = new List<Point[]>(); if (l.Count < 3) l.Add(pts); }
        }

        // 📒 okno „Czego nauczyła się klawiatura”: poprawki i zwroty do przejrzenia i usunięcia pojedynczo (usunięte nie wracają z pliku innego programu)
        static readonly HashSet<string> _usuniete = new HashSet<string>();
        internal static List<(string Typo, string Fix)> NaukaPoprawki() { lock (_myFix) return _myFix.Select(kv => (kv.Key, kv.Value)).OrderBy(x => x.Key).ToList(); }
        internal static List<(string Key, int N)> NaukaZwroty() { lock (_pairs) return _pairs.Select(kv => (kv.Key, kv.Value)).OrderByDescending(x => x.Value).ToList(); }
        internal static void ZapomnijPoprawke(string t) { lock (_myFix) { _myFix.Remove(t); _usuniete.Add(">" + t); } }
        internal static void ZapomnijZwrot(string k) { lock (_pairs) { _pairs.Remove(k); _usuniete.Add("=" + k); } }
        // zamiana poprawnego słowa (taka → taką, pisze → piszę) - błąd starej wersji
        internal static bool ZamianaPoprawnego(string t) { var m = _main; return m != null && m.Contains(t) || Full is Hunspell h && h.Known(t); }
        static readonly HashSet<string> _ownRemoved = new HashSet<string>();   // usunięte w tym programie z Mojego słownika - nie wracają z pliku przy łączeniu
        // program bez klawiatury (Przeglądarka, Odtwarzacz) dopisuje naukę z telefonu do wspólnego pliku: zawsze od tego, co jest teraz na dysku,
        // nigdy ze swojej starej pamięci (inaczej wróciłyby słowa usunięte w Velivo Klawiaturze)
        internal static void ZapomnijPamiec()
        {
            lock (_pairs) _pairs.Clear(); lock (_myFix) _myFix.Clear(); lock (_sentences) { _sentences.Clear(); _seenOnce.Clear(); } lock (_mine) _mine.Clear();
        }
        internal static void SaveLearned(string file, IDictionary<string, int> learned, ISet<string> own)
        {
            try
            {
                // 🔀 kilka programów Velivo z klawiaturą (Klawiatura, Komunikator, Odtwarzacz, Velivo) zapisuje ten sam plik - najpierw dołączam to,
                // co zapisał inny program (słowa ze słownika, liczniki - większy wygrywa, pary, zdania), żeby nie nadpisać jego nowych słów
                if (File.Exists(file))
                {
                    var diskOwn = new HashSet<string>(); var disk = LoadLearned(file, diskOwn);
                    foreach (var w in diskOwn) { bool rm; lock (_ownRemoved) rm = _ownRemoved.Contains(w); if (!rm && own.Add(w)) AddUserWord(w); }
                    foreach (var kv in disk) if (!learned.TryGetValue(kv.Key, out var n) || n < kv.Value) learned[kv.Key] = kv.Value;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var text = string.Join("\n", learned.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Take(5000).Select(kv => kv.Key + "\t" + kv.Value)
                    .Concat(own.Select(w => "+" + w))
                    .Concat(ShapeLines())
                    .Concat(PairLines())
                    .Concat(FixLines())
                    .Concat(SentenceLines()));
                // zaszyfrowane kontem Windows - w folderze danych nie ma jawnej listy wpisywanych slow
                VelivoData.SafeWrite(file, System.Security.Cryptography.ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(text), Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser));
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        // dopasowanie elastyczne w czasie (DTW): przestrzelenie na zakrecie, zatrzymanie czy nierowne tempo reki nie psuja porownania
        // (punkty sladu i wzorca moga sie "przesunac" o kilka pozycji); wynik w odstepach klawiszy na punkt
        static double Distance(Point[] a, Point[] b, double keyW)
        {
            int n = a.Length, m = b.Length; const int band = 6;
            var D = new double[n + 1, m + 1];
            for (int i = 0; i <= n; i++) for (int j = 0; j <= m; j++) D[i, j] = double.MaxValue;
            D[0, 0] = 0;
            for (int i = 1; i <= n; i++)
                for (int j = Math.Max(1, i - band); j <= Math.Min(m, i + band); j++)
                    D[i, j] = Dist(a[i - 1], b[j - 1]) + Math.Min(D[i - 1, j - 1], Math.Min(D[i - 1, j], D[i, j - 1]));
            return D[n, m] / (n * keyW);
        }

        // nauka ruchu reki: przyjete slowo zapamietuje Twoj slad (do 3 ostatnich na slowo); poprawione - zapomina zly
        static readonly Dictionary<string, List<Point[]>> _mine = new Dictionary<string, List<Point[]>>();
        internal static void LearnShape(string word, IList<Point> trace, double keyW)
        {
            if (string.IsNullOrEmpty(word) || trace == null || trace.Count < 2) return;
            var w = word.ToLowerInvariant();
            lock (_mine)
            {
                if (!_mine.TryGetValue(w, out var l)) _mine[w] = l = new List<Point[]>();
                l.Add(Resample(Steady(trace, keyW), 32)); if (l.Count > 3) l.RemoveAt(0);
            }
        }
        internal static void ForgetShape(string word)
        {
            var w = (word ?? "").ToLowerInvariant();
            lock (_mine) if (_mine.TryGetValue(w, out var l) && l.Count > 0) { l.RemoveAt(l.Count - 1); if (l.Count == 0) _mine.Remove(w); }
        }

        // slowa wybierane przez uzytkownika: "slowo<TAB>ile", a wlasne slowa: "+slowo" w pliku danych
        internal static Dictionary<string, int> LoadLearned(string file, ISet<string> own = null)
        {
            var d = new Dictionary<string, int>();
            try
            {
                if (File.Exists(file))
                    foreach (var line in System.Text.Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(file), Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser)).Split('\n'))
                    {
                        if (line.StartsWith("+")) { if (line.Length > 2) own?.Add(line.Substring(1)); continue; }
                        if (line.StartsWith("~")) { ReadShape(line); continue; }
                        if (line.StartsWith("*")) { var q = line.Substring(1).Split('\t'); if (q.Length == 2 && int.TryParse(q[0], out var sc) && sc >= 2 && q[1].Length > 0) lock (_sentences) _sentences[q[1]] = sc; continue; }   // zdania uzyte raz (dawny zapis) - pominiete
                        if (line.StartsWith("#")) { if (int.TryParse(line.Substring(1), out var sh)) lock (_sentences) _seenOnce.Add(sh); continue; }
                        if (line.StartsWith(">")) { var q = line.Substring(1).Split('\t'); if (q.Length == 2 && q[0].Length > 0 && q[1].Length > 0) lock (_myFix) if (!_usuniete.Contains(">" + q[0])) _myFix[q[0]] = q[1]; continue; }
                        if (line.StartsWith("=")) { var q = line.Substring(1).Split('\t'); if (q.Length == 2 && int.TryParse(q[1], out var pc)) lock (_pairs) if (!_usuniete.Contains("=" + q[0])) _pairs[q[0]] = pc; continue; }
                        var p = line.Split('\t');
                        if (p.Length == 2 && int.TryParse(p[1], out var n) && p[0].Length > 0) d[p[0]] = n;
                    }
            }
            catch (Exception) { }
            return d;
        }
    }
}
