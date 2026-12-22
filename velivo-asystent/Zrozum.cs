using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace VelivoAsystent
{
    // 🧠 własny silnik Velivo rozumienia poleceń (właściciel 2026-12-22: bez obcych modeli, ze słownika i nauki klawiatury Velivo).
    // 1) słowo: nieznane słowo → najbliższe PO BRZMIENIU (seplenienie: sz=s, cz=c, r=l, w=f, ł=w…) z poleceń, Twoich słów i słownika klawiatury;
    // 2) zdanie: porównane ze zdaniami przykładowymi każdej czynności (rzadkie słowa ważą więcej niż częste) i ze zdaniami, których nauczył użytkownik;
    // 3) reszta zdania = nazwa (kanał, tytuł, osoba…); gdy jej brakuje - pytanie. Za małe podobieństwo = rozmowa, nie polecenie.
    static class Zrozum
    {
        internal sealed class Wynik { public string Akcja, X; public double Ile; public bool Brak; }

        // „_” = miejsce na nazwę; zdania bez „_” przy czynności, która nazwy wymaga = pytanie o nią
        static readonly Dictionary<string, string[]> Przyklady = new Dictionary<string, string[]>
        {
            ["kanal"] = new[] { "włącz kanał _", "kanał _", "przełącz na _", "przełącz na kanał _", "chcę oglądać kanał _", "puść program _", "daj kanał _", "włącz telewizję", "obejrzę telewizję", "włącz telewizor", "zmień kanał" },
            ["film"] = new[] { "włącz film _", "puść film _", "film _", "chcę obejrzeć _", "chcę zobaczyć film _", "obejrzyjmy _", "mam ochotę na film _", "włącz serial _", "puść _" , "włącz jakiś film", "obejrzę film" },
            ["muzyka"] = new[] { "włącz muzykę", "puść muzykę", "zagraj muzykę", "chcę posłuchać muzyki", "zagraj coś", "puść piosenkę", "posłucham piosenek" },
            ["strona"] = new[] { "otwórz stronę _", "wejdź na stronę _", "wejdź na _", "strona _", "pokaż stronę _" },
            ["szukaj"] = new[] { "wyszukaj _", "poszukaj _", "znajdź _", "znajdź w internecie _", "poszukaj w internecie _", "sprawdź w internecie _", "jaka będzie pogoda" },
            ["przegladarka"] = new[] { "otwórz przeglądarkę", "włącz internet", "otwórz internet", "przeglądarka", "uruchom przeglądarkę" },
            ["program"] = new[] { "uruchom _", "uruchom program _", "otwórz program _", "włącz program _", "otwórz aplikację _", "włącz kalkulator", "otwórz notatnik" },
            ["folder"] = new[] { "otwórz folder _", "pokaż folder _", "folder _", "pokaż pliki _", "gdzie są pliki _", "otwórz katalog _", "pokaż dokumenty", "gdzie są dokumenty", "otwórz pobrane", "pokaż pobrane pliki", "pokaż zdjęcia", "moje zdjęcia" },
            ["ciszej"] = new[] { "ciszej", "ścisz", "ścisz głos", "ścisz głośność", "zmniejsz głośność", "przycisz dźwięk", "za głośno", "jest za głośno", "zrób ciszej" },
            ["glosniej"] = new[] { "głośniej", "podgłośnij", "zwiększ głośność", "zrób głośniej", "za cicho", "nic nie słyszę", "nie słychać", "podgłośnij dźwięk", "ustaw głośność" },
            ["wycisz"] = new[] { "wycisz", "wycisz dźwięk", "wyłącz dźwięk", "wyłącz głos" },
            ["pauza"] = new[] { "pauza", "zatrzymaj", "zatrzymaj na chwilę", "wstrzymaj film", "poczekaj z filmem", "zatrzymaj film" },
            ["dalej"] = new[] { "dalej", "wznów", "graj dalej", "puść dalej", "kontynuuj", "odtwarzaj dalej" },
            ["stop"] = new[] { "stop", "wyłącz film", "wyłącz telewizję", "wyłącz telewizor", "wyłącz muzykę", "zakończ film", "wyłącz kanał" },
            ["nastepny"] = new[] { "następny", "następny kanał", "następna piosenka", "kolejny kanał" },
            ["poprzedni"] = new[] { "poprzedni", "poprzedni kanał", "poprzednia piosenka", "cofnij kanał" },
            ["co_leci"] = new[] { "co leci", "co teraz leci", "co leci w telewizji", "co teraz gra", "jaki to film", "jaki to kanał" },
            ["cukier"] = new[] { "cukier", "jaki mam cukier", "ile mam cukru", "poziom cukru", "sprawdź cukier", "glukoza", "jaka jest glukoza", "podaj glukozę", "czy mam wysoki cukier", "sensor glukozy" },
            ["przypomnienia"] = new[] { "przypomnienia", "jakie leki", "jakie tabletki wziąć", "co mam wziąć", "co mam dziś zaplanowane", "o której mam lekarza", "kiedy mam wizytę", "moje przypomnienia", "czy brałem tabletki" },
            ["poczta"] = new[] { "poczta", "otwórz pocztę", "sprawdź pocztę", "sprawdź maile", "czy mam nowe maile", "przeczytaj pocztę", "czy dostałem maila" },
            ["zadzwon"] = new[] { "zadzwoń do _", "zadzwoń _", "połącz z _", "połącz mnie z _", "dzwoń do _", "chcę zadzwonić do _" },
            ["wiadomosci"] = new[] { "pokaż wiadomości", "otwórz rozmowy", "rozmowy", "komunikator", "otwórz komunikator", "czy ktoś napisał", "czy ktoś pisał" },
            ["czytaj"] = new[] { "przeczytaj", "przeczytaj to", "czytaj", "czytaj na głos", "przeczytaj ekran", "przeczytaj tekst", "co tu pisze", "co jest napisane" },
            ["lupa"] = new[] { "lupa", "włącz lupę", "powiększ", "powiększ ekran", "powiększ litery", "za małe litery", "małe literki", "źle widzę" },
            ["lupa_wieksza"] = new[] { "lupa większa", "większe", "powiększ bardziej" }, ["lupa_mniejsza"] = new[] { "lupa mniejsza", "mniejsze", "pomniejsz" }, ["lupa_zamknij"] = new[] { "wyłącz lupę", "zamknij lupę" },
            ["pulpit"] = new[] { "pokaż pulpit", "pulpit", "schowaj okna", "zminimalizuj okna" },
            ["panel"] = new[] { "panel sterowania", "otwórz panel sterowania" },
            ["ustawienia"] = new[] { "ustawienia windows", "ustawienia komputera", "otwórz ustawienia" },
            ["godzina"] = new[] { "która godzina", "która jest godzina", "jaka godzina", "podaj godzinę" },
            ["data"] = new[] { "jaki dzień", "jaki dziś dzień", "jaka jest data", "jaki mamy dzień" },
            ["pomoc"] = new[] { "pomoc", "pomocy", "pomóż", "ratunku", "źle się czuję", "słabo mi", "wezwij pomoc", "wezwij karetkę", "wezwij kogoś", "nie mogę wstać", "nie mogę oddychać", "upadłem", "przewróciłem się", "przewróciłam się", "kręci mi się w głowie", "boli mnie serce", "boli mnie w piersi" },
            ["wylacz"] = new[] { "wyłącz komputer", "zamknij komputer", "zgaś komputer" },
            ["dziekuje"] = new[] { "dziękuję", "dziękuję bardzo", "dzięki" },
        };
        static readonly HashSet<string> ZNazwa = new HashSet<string> { "kanal", "film", "strona", "szukaj", "program", "folder", "zadzwon" };
        static readonly HashSet<string> Puste = new HashSet<string>("velivo mi mnie ci cie mu jej prosze chce chcialbym chcialabym bym by to ten ta te no a i o u w we z ze na do po sie jest są sa bardzo troche mozesz moglbys moglabys teraz juz jeszcze tylko jakis jakas jakies jaki taki cos bo ze oraz tam tu tutaj procent dzisiaj dzis dla od moj moja moje swoj".Split(' '));

        // 🔤 słownik klawiatury: słowo → miejsce (0 = najczęstsze); Twoje słowa i zwroty z klawiatury mają pierwszeństwo
        static Dictionary<string, int> slownik = new Dictionary<string, int>(); static List<(string s, char[] f, int r)> brzmienia = new List<(string, char[], int)>();
        static readonly HashSet<string> polecen = new HashSet<string>(); static readonly Dictionary<string, double> waga = new Dictionary<string, double>();
        static List<(string akcja, string[] slowa, bool nazwa)> zdania;
        static readonly object blok = new object();

        internal static void Wczytaj(IEnumerable<string> czeste, IEnumerable<string> moje)
        {
            var d = new Dictionary<string, int>(); int i = 0;
            foreach (var w in moje ?? new string[0]) if (w.Length > 1) d[w.ToLowerInvariant()] = 0;
            foreach (var w in czeste) { i++; if (w.Length > 1 && !d.ContainsKey(w)) d[w] = i; }
            var b = d.Where(x => x.Key.Length >= 4 && x.Value < 40000).Select(x => (x.Key, Fonemy(x.Key), x.Value)).ToList();
            lock (blok) { slownik = d; brzmienia = b; }
        }

        internal static string Bez(string s)
        {
            var b = new StringBuilder(); foreach (var ch in (s ?? "").ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) b.Append(ch);
            return b.ToString();
        }

        // zapis brzmienia: jedna litera = jedna głoska
        static char[] Fonemy(string w)
        {
            w = w.ToLowerInvariant().Replace("ch", "h").Replace("dzi", "Ji").Replace("dź", "J").Replace("dż", "J").Replace("dz", "J").Replace("sz", "S").Replace("cz", "C").Replace("rz", "Z").Replace("si", "Si").Replace("ci", "Ci").Replace("zi", "Zi")
                .Replace("ś", "S").Replace("ć", "C").Replace("ż", "Z").Replace("ź", "Z").Replace("ó", "u").Replace("ą", "on").Replace("ę", "en").Replace("ń", "n").Replace("x", "ks").Replace("q", "k").Replace("v", "w").Replace("y", "i");
            var b = new StringBuilder(); foreach (var c in w) if (b.Length == 0 || b[b.Length - 1] != c) b.Append(c);
            return b.ToString().ToCharArray();
        }

        // koszt zamiany głosek: częste przy niewyraźnej wymowie (seplenienie, miękkie r, głuche zamiast dźwięcznych) - tanie
        static readonly Dictionary<(char, char), double> Zamiany = Tanie();
        static Dictionary<(char, char), double> Tanie()
        {
            var d = new Dictionary<(char, char), double>();
            void Z(string g, double k) { foreach (var a in g) foreach (var b in g) if (a != b && !d.ContainsKey((a, b))) d[(a, b)] = k; }
            Z("sS", 0.1); Z("cC", 0.1); Z("zZ", 0.1); Z("sScCzZJ", 0.35); Z("wf", 0.2); Z("wł", 0.3); Z("fł", 0.4); Z("rl", 0.3); Z("rł", 0.4); Z("lł", 0.35); Z("pb", 0.3); Z("td", 0.3); Z("kg", 0.3); Z("tc", 0.5); Z("tC", 0.5); Z("hk", 0.5); Z("mn", 0.4); Z("ij", 0.2); Z("aeiou", 0.55); Z("gh", 0.4);
            return d;
        }
        static double Odl(char[] a, char[] b, double max)
        {
            int n = a.Length, m = b.Length; var p = new double[m + 1]; var c = new double[m + 1];
            double Usun(char x) => x == 'r' || x == 'j' || x == 'h' || x == 'ł' || x == 'i' || x == 'l' || x == 'Z' ? 0.6 : 0.85;
            for (int j = 1; j <= m; j++) p[j] = p[j - 1] + Usun(b[j - 1]);
            for (int i = 1; i <= n; i++)
            {
                c[0] = p[0] + Usun(a[i - 1]); double naj = c[0];
                for (int j = 1; j <= m; j++)
                {
                    double z = a[i - 1] == b[j - 1] ? 0 : Zamiany.TryGetValue((a[i - 1], b[j - 1]), out var k) ? k : 1;
                    c[j] = Math.Min(p[j - 1] + z, Math.Min(p[j] + Usun(a[i - 1]), c[j - 1] + Usun(b[j - 1]))); if (c[j] < naj) naj = c[j];
                }
                if (naj > max) return double.MaxValue;
                var t = p; p = c; c = t;
            }
            return p[m];
        }
        internal static double Brzmi(string a, string b) { var x = Fonemy(a); var y = Fonemy(b); return Math.Max(0, 1 - Odl(x, y, 99) / Math.Max(x.Length, y.Length)); }

        // słowo usłyszane → właściwe: znane zostaje; nieznane - najbliższe po brzmieniu (słowo polecenia ma przewagę nad resztą słownika)
        static readonly Dictionary<string, string> pamiec = new Dictionary<string, string>();
        internal static string Slowo(string w)
        {
            Przygotuj(); w = w.ToLowerInvariant();
            if (w.Length < 3 || polecen.Contains(w) || w.Any(char.IsDigit) || w.Contains('.')) return w;
            bool znane = slownik.TryGetValue(w, out var r) && r < 20000;
            lock (pamiec) if (pamiec.TryGetValue(w, out var g)) return g;
            string naj = w; double wyn = znane ? 0.86 : 0.70;   // znane słowo zmienia tylko prawie identycznie brzmiące słowo polecenia („scis” - „ścisz”)
            foreach (var p in polecen) { if (Math.Abs(p.Length - w.Length) > 5) continue; double s = Brzmi(w, p); if (s > wyn) { wyn = s; naj = p; } }
            if (!znane && naj == w && w.Length >= 4)
            {
                var f = Fonemy(w); double lim = 0.76; wyn = 0;
                foreach (var x in brzmienia)
                {
                    if (Math.Abs(x.f.Length - f.Length) > 2) continue; int dl = Math.Max(f.Length, x.f.Length); double s = 1 - Odl(f, x.f, dl * 0.24) / dl; if (s < lim) continue;
                    s -= Math.Log10(10 + x.r) * 0.03; if (s > wyn) { wyn = s; naj = x.s; }
                }
            }
            lock (pamiec) { if (pamiec.Count > 2000) pamiec.Clear(); pamiec[w] = naj; }
            return naj;
        }

        static void Przygotuj()
        {
            if (zdania != null) return;
            lock (blok)
            {
                if (zdania != null) return;
                var l = Przyklady.SelectMany(p => p.Value.Select(z => (p.Key, Slowa(z).Where(x => x != "_").ToArray(), z.Contains("_")))).ToList();
                foreach (var z in l) foreach (var s in z.Item2) polecen.Add(s);
                foreach (var s in polecen) { int ile = l.Where(z => z.Item2.Any(x => Podobne(x, s) > 0.8)).Select(z => z.Key).Distinct().Count(); waga[s] = (Puste.Contains(Bez(s)) ? 0.15 : 1) * Math.Log(1 + Przyklady.Count / (double)Math.Max(1, ile)); }
                zdania = l;
            }
        }
        static string[] Slowa(string z) => new string((z ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '.' ? c : ' ').ToArray()).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim('.')).Where(x => x.Length > 0).ToArray();

        // dwa słowa: to samo, ta sama rodzina („cukier / cukru”, „tabletki / tabletkę”) albo podobne brzmienie
        static double Podobne(string a, string b)
        {
            if (a == b) return 1; var x = Bez(a); var y = Bez(b); if (x == y) return 0.95;
            int k = 0; while (k < x.Length && k < y.Length && x[k] == y[k]) k++; int dl = Math.Max(x.Length, y.Length);
            if (k >= 4 && dl - k <= 3) return 0.88; if (dl >= 5 && dl - k <= 2 && k >= 3) return 0.82;
            if (Math.Min(a.Length, b.Length) < 4) return 0; double s = Brzmi(a, b); return s >= 0.78 ? s * 0.9 : 0;
        }

        // nauczone = zdania użytkownika → czynność (przykłady z najwyższą wagą)
        internal static Wynik Polecenie(string zdanie)
        {
            Przygotuj(); var sl = Slowa(zdanie).Select(Slowo).Where(x => x != "velivo").ToArray(); if (sl.Length == 0) return null;
            Wynik naj = null; double drugi = 0;
            foreach (var z in zdania)
            {
                var uz = new bool[sl.Length]; double traf = 0, cal = 0;
                foreach (var p in z.slowa)
                {
                    double w = waga[p], n = 0; int ki = -1; cal += w;
                    for (int i = 0; i < sl.Length; i++) if (!uz[i]) { double s = Podobne(sl[i], p); if (s > n) { n = s; ki = i; } }
                    if (n > 0.6) { uz[ki] = true; traf += w * n; }
                }
                if (traf <= 0) continue;
                double reszta = 0; int ileR = 0; var nazwa = new List<string>();
                for (int i = 0; i < sl.Length; i++) if (!uz[i]) { bool pusty = Puste.Contains(Bez(sl[i])); if (!pusty) { ileR++; reszta += waga.TryGetValue(sl[i], out var wp) ? wp : 1.2; } nazwa.Add(sl[i]); }
                while (nazwa.Count > 0 && Puste.Contains(Bez(nazwa[0]))) nazwa.RemoveAt(0); while (nazwa.Count > 0 && Puste.Contains(Bez(nazwa[nazwa.Count - 1]))) nazwa.RemoveAt(nazwa.Count - 1);
                double pokr = traf / cal, kara = z.nazwa ? (ileR == 0 ? 0.12 : Math.Max(0, ileR - 4) * 0.12) : reszta / (reszta + traf) * 0.75;
                double ocena = pokr - kara + Math.Min(0.12, traf * 0.02);
                if (naj == null || ocena > naj.Ile) { if (naj != null && naj.Akcja != z.akcja) drugi = naj.Ile; naj = new Wynik { Akcja = z.akcja, X = z.nazwa && nazwa.Count > 0 ? string.Join(" ", nazwa) : null, Ile = ocena, Brak = ZNazwa.Contains(z.akcja) && (!z.nazwa || nazwa.Count == 0) }; if (z.nazwa == false) naj.X = null; }
                else if (naj.Akcja != z.akcja && ocena > drugi) drugi = ocena;
            }
            return naj;
        }
    }
}
