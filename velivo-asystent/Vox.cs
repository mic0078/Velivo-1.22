using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VelivoAsystent
{
    // 🧠 Velivo Vox - własny silnik rozumienia głosu (Velivo Labs - MichAel; właściciel 2026-12-22: bez obcych modeli, nazwa jak Velivo Sonic).
    // Zdanie porównane z przykładami każdej czynności: rzadkie słowa ważą więcej niż częste, liczy się każde słowo zdania, a kierunek czasownika
    // (otwórz / zamknij) musi się zgadzać - „zamknij przeglądarkę” otwierało ją, bo liczyła się tylko „przeglądarka”.
    // Reszta zdania = nazwa (kanał, tytuł, osoba, program); gdy jej brakuje - pytanie. Za małe podobieństwo = rozmowa, nie polecenie.
    // Niewyraźne słowo → najbliższe po brzmieniu słowo poleceń (seplenienie: sz=s, cz=c, r=l, w=f); nazwy zostają tak, jak je usłyszano.
    static class Vox
    {
        internal sealed class Wynik { public string Akcja, X; public double Ile; public bool Brak, Stala, Pewne, Pytaj; }
        internal const double Prog = 0.52;   // same przykłady (zanim AI się nauczy)
        const double WagaRegul = 0.35; internal const double ProgAi = 0.2, ProgPewny = 0.55;   // między nimi: „Czy chodziło o…?” zamiast zgadywania

        // czynność: przykłady; „_” = tu jest nazwa, „?” = nazwy brakuje (zapytaj), „=x” na początku = nazwa wynika ze zdania
        const string Pl = @"
kanal: włącz kanał _|kanał _|przełącz na _|przełącz na kanał _|chcę oglądać kanał _|chcę obejrzeć kanał _|puść program telewizyjny _|daj kanał _|daj _ na kanale|włącz telewizję ?|chcę oglądać telewizję ?|coś w telewizji ?|włącz telewizor ?|zmień kanał ?|przełącz na inny kanał ?|włącz inny kanał ?|zmień kanał na _|puść wiadomości na _|włącz program na _
film: włącz film _|puść film _|film _|chcę obejrzeć _|chcę zobaczyć film _|mam ochotę na film _|włącz serial _|puść _|włącz film ?|obejrzę film ?|chcę obejrzeć film ?|puść film ?|filmy ?|włącz _|chcę film _
muzyka: włącz muzykę|puść muzykę|zagraj muzykę|chcę posłuchać muzyki|zagraj coś|puść piosenkę|posłucham piosenek
strona: otwórz stronę _|wejdź na stronę _|wejdź na _|strona _|pokaż stronę _|otwórz stronę internetową _|otwórz stronę ?|otwórz stronę internetową ?
szukaj: wyszukaj _|poszukaj _|znajdź _|znajdź w internecie _|poszukaj w internecie _|sprawdź w internecie _|=pogoda jaka będzie pogoda|=pogoda jaka jest pogoda|sprawdź _|=pogoda sprawdź pogodę
przegladarka: otwórz przeglądarkę|włącz internet|otwórz internet|przeglądarka|wejdź do internetu|pokaż internet
otworz: otwórz _|uruchom _|uruchom program _|otwórz program _|włącz program _|otwórz aplikację _|włącz aplikację _|=kalkulator włącz kalkulator|=notatnik otwórz notatnik|otwórz program ?|uruchom program ?|otwórz aplikację ?
folder: otwórz folder _|pokaż folder _|folder _|pokaż pliki _|gdzie są pliki _|otwórz katalog _|=dokumenty otwórz dokumenty|=dokumenty gdzie są dokumenty|=pobrane pokaż pobrane pliki|=pobrane otwórz pobrane|=zdjęcia pokaż zdjęcia|=komputer pokaż pliki|otwórz folder ?|otwórz katalog ?
zamknij: zamknij _|zamknij program _|wyłącz program _|zamknij okno _|zamknij aplikację _|zamknij folder _|zamknij stronę _|=przeglądarka zamknij przeglądarkę|=przeglądarka zamknij internet|=odtwarzacz zamknij odtwarzacz|=poczta zamknij pocztę|zamknij to|zamknij okno|zamknij program|zamknij stronę
ciszej: ciszej|ścisz|ścisz głos|ścisz głośność|zmniejsz głośność|zmniejsz dźwięk|przycisz|za głośno|zrób ciszej|zmniejsz głos
glosniej: głośniej|podgłośnij|zwiększ głośność|zwiększ dźwięk|zrób głośniej|za cicho|nic nie słyszę|nie słychać|podgłośnij dźwięk|ustaw głośność|zwiększ głos
wycisz: wycisz|wycisz dźwięk|wyłącz dźwięk|wyłącz głos
pauza: pauza|zatrzymaj|zatrzymaj na chwilę|wstrzymaj film|zatrzymaj film|zrób pauzę
dalej: dalej|wznów|graj dalej|puść dalej|kontynuuj|odtwarzaj dalej|wznów film
stop: wyłącz film|wyłącz telewizję|wyłącz telewizor|wyłącz muzykę|zakończ film|wyłącz kanał|wyłącz serial|zamknij film
nastepny: następny|daj następny|daj kolejny kanał|następny kanał|następna piosenka|kolejny kanał|kolejny
poprzedni: poprzedni|poprzedni kanał|poprzednia piosenka|wróć do poprzedniego
co_leci: co leci|co jest w telewizji|co jest teraz w telewizji|co grają w telewizji|co teraz leci|co leci w telewizji|co teraz gra|jaki to film|jaki to kanał
cukier: cukier|jaki mam cukier|ile mam cukru|poziom cukru|sprawdź cukier|glukoza|sprawdź glukozę|jaka jest glukoza|podaj glukozę|czy mam wysoki cukier|czy mam niski cukier|sensor glukozy|pokaż cukier|co pokazuje sensor
przypomnienia: przypomnienia|jakie leki|jakie tabletki wziąć|co mam wziąć|co mam dziś zaplanowane|co mam do zrobienia|o której mam lekarza|kiedy mam wizytę|o której mam wizytę|moje przypomnienia|czy brałem tabletki|pokaż przypomnienia
poczta: poczta|otwórz pocztę|sprawdź pocztę|sprawdź maile|czy mam nowe maile|czy dostałem maila|pokaż pocztę|otwórz maile|czy przyszedł mail|czy przyszła poczta
ostatni_list: pokaż ostatni list|przeczytaj ostatni list|ostatni mail
zadzwon: zadzwoń do _|zadzwoń _|połącz z _|połącz mnie z _|dzwoń do _|chcę zadzwonić do _|chcę porozmawiać z _|zadzwoń ?
wiadomosci: pokaż wiadomości|otwórz rozmowy|rozmowy|pokaż rozmowy|komunikator|otwórz komunikator|czy ktoś napisał|czy mam wiadomości|nowe wiadomości|czy ktoś pisał|kto do mnie napisał
czytaj: przeczytaj|przeczytaj to|czytaj|czytaj na głos|przeczytaj na głos|przeczytaj ekran|przeczytaj tekst|co tu pisze|co jest napisane|nie widzę przeczytaj
lupa: lupa|włącz lupę|powiększ|powiększ ekran|powiększ litery|powiększ tekst|za małe litery|litery są małe|tekst za mały|źle widzę
lupa_wieksza: lupa większa|większe|powiększ bardziej
lupa_mniejsza: lupa mniejsza|mniejsze|pomniejsz
lupa_zamknij: wyłącz lupę|zamknij lupę
pulpit: pokaż pulpit|pulpit|schowaj okna|zminimalizuj okna|zamknij wszystkie okna|otwórz pulpit
panel: panel sterowania|otwórz panel sterowania
ustawienia: ustawienia windows|ustawienia komputera|otwórz ustawienia windows
moje_ustawienia: ustawienia|otwórz ustawienia|twoje ustawienia|ustawienia asystenta
godzina: która godzina|która jest godzina|jaka jest godzina|podaj godzinę
data: jaki dzień|który dzisiaj jest|którego dzisiaj mamy|jaki dziś dzień|jaka jest data|jaki mamy dzień
wylacz: wyłącz komputer|zamknij komputer|zgaś komputer|zamknij system
narrator: narrator|włącz narratora
powtorz: powtórz|powiedz jeszcze raz
wolniej: wolniej|mów wolniej|czytaj wolniej
szybciej: szybciej|mów szybciej|czytaj szybciej
schowaj: schowaj się|schowaj okno|zamknij się|idź sobie
odwolaj: stop|nieważne|anuluj|nic nie rób|przestań|cicho bądź
pomoc: pomoc|pomocy|pomóż|ratunku|źle się czuję|słabo mi|wezwij pomoc|wezwij karetkę|wezwij kogoś|wezwij pogotowie|zadzwoń po pogotowie|nie mogę wstać|nie mogę oddychać|nie mogę złapać oddechu|upadłem|przewróciłem się|przewróciłam się|kręci mi się w głowie|boli mnie serce|boli mnie w klatce|boli mnie w piersiach|duszno mi
zle: źle|to nie to|nie o to chodzi|nie o to mi chodziło|pomyliłeś się|źle zrozumiałeś|źle zrobiłeś
dziekuje: dziękuję|dziękuję bardzo|dzięki";
        const string Ang = @"
kanal: play channel _|channel _|switch to _|switch to channel _|watch channel _|turn on tv ?|watch television ?|change channel ?
film: play movie _|play film _|movie _|watch _|i want to watch _|play _|play a movie ?|watch a movie ?
muzyka: play music|play some music|listen to music
strona: open website _|go to _|open page _|website _|open website ?|open page ?
szukaj: search for _|search _|find _|look up _|=weather what is the weather|=weather check the weather
przegladarka: open browser|open the internet|browser|internet
otworz: open _|start _|launch _|run _|open app _|open program _|open app ?|open program ?
folder: open folder _|show folder _|folder _|=documents open documents|=downloads open downloads|=pictures show pictures|=computer show my files|open folder ?
zamknij: close _|quit _|close app _|close program _|close window _|=browser close browser|close this|close window|close it
ciszej: quieter|volume down|turn the volume down|turn it down|too loud
glosniej: louder|volume up|turn the volume up|turn it up|too quiet|set volume
wycisz: mute|mute sound|turn off sound
pauza: pause|pause movie|pause for a moment
dalej: resume|continue|keep playing
stop: stop movie|turn off tv|turn off music|turn off movie
nastepny: next|next channel|next song
poprzedni: previous|previous channel|previous song
co_leci: what's on|what is playing|what's on tv
cukier: sugar|what is my sugar|blood sugar|glucose|check my glucose|my sugar level
przypomnienia: reminders|my reminders|what medicine|which pills|what do i have today|when is my appointment
poczta: mail|email|open mail|check my mail|do i have mail
ostatni_list: show last mail|read last mail
zadzwon: call _|phone _|call ?
wiadomosci: messages|open chats|messenger|show messages|did anyone write
czytaj: read|read this|read the screen|read aloud|what does it say
lupa: magnifier|open magnifier|zoom|make text bigger|letters too small
lupa_wieksza: bigger|zoom in
lupa_mniejsza: smaller|zoom out
lupa_zamknij: close magnifier|turn off magnifier
pulpit: desktop|show desktop|hide windows|open desktop
panel: control panel|open control panel
ustawienia: windows settings|computer settings
moje_ustawienia: settings|open settings|your settings
godzina: what time is it|what is the time|time
data: what day is it|what is the date|today's date
wylacz: turn off computer|shut down computer|shut down
narrator: narrator|start narrator
powtorz: repeat|say it again
wolniej: slower|speak slower
szybciej: faster|speak faster
schowaj: hide|go away
odwolaj: stop|cancel|never mind|do nothing
pomoc: help|help me|i feel sick|call an ambulance|i fell|i can't get up|i can't breathe|chest pain
zle: wrong|not that|that's wrong|you got it wrong
dziekuje: thank you|thanks";

        static readonly HashSet<string> Puste = new HashSet<string>("mi mnie ci cie mu jej prosze chce chcialbym chcialabym bym by to ten ta te no a i o u w we z ze na do po sie jest sa mozesz moglbys moglabys teraz juz jeszcze tylko jakis jakas jakies jakiegos cos bo oraz tam tu tutaj procent dzisiaj dzis dla od moj moja moje mam za jaki jaka jakie co czy the a an my me please is it to i can you of on in for this that nie jestem".Split(' '));

        // kierunek czasownika: 1 = otwórz / włącz, -1 = zamknij / wyłącz, 0 = brak
        static readonly string[] Otworz = { "otw", "wlacz", "uruch", "pusc", "puszcz", "odpal", "wejdz", "zagraj", "przelacz", "open", "play", "launch" }, Zamknij = { "zamk", "zamyk", "wylacz", "zakoncz", "zgas", "skoncz", "close", "quit", "shut" };
        static int Kierunek(IEnumerable<string> sl)
        {
            foreach (var s in sl) { var b = Bez(s); if (Zamknij.Any(b.StartsWith)) return -1; if (Otworz.Any(b.StartsWith)) return 1; }
            return 0;
        }
        internal static int Kierunek(string zdanie) { Przygotuj(); var l = Slowa(zdanie); return l.Contains("turn") && l.Contains("off") ? -1 : Kierunek(l.Select(Slowo)); }

        static HashSet<string> polecen; static Dictionary<string, double> waga; static Dictionary<string, HashSet<string>> slowaAkcji; static bool ang;
        sealed class Zdanie { public string Akcja, X; public string[] Sl; public bool Nazwa, Brak; public int Kier; }
        static List<Zdanie> zdania; static readonly object blok = new object();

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

        // słowo usłyszane → słowo poleceń, gdy brzmi prawie tak samo; inne zostaje bez zmian
        static readonly Dictionary<string, string> pamiec = new Dictionary<string, string>();
        internal static string Slowo(string w)
        {
            w = w.ToLowerInvariant(); if (polecen.Contains(w)) return w; var kl = Klawiatura.Teraz;
            if (kl.Poprawki.TryGetValue(w, out var dobrze) && dobrze.IndexOf(' ') < 0) { w = dobrze.ToLowerInvariant(); if (polecen.Contains(w)) return w; }   // Twoja poprawka z klawiatury
            if (w.Length < 4 || w.Any(char.IsDigit) || w.Contains('.') || kl.Slowa.Contains(w)) return w;   // słowo z Mojego słownika (imię, nazwa) to nie przekręcone polecenie
            lock (pamiec) if (pamiec.TryGetValue(w, out var g)) return g;
            string naj = w; double wyn = w.Length >= 10 ? 0.67 : w.Length >= 7 ? 0.8 : 0.78;
            foreach (var p in polecen) { if (p.Length < 4 || Math.Abs(p.Length - w.Length) > 4) continue; double s = Brzmi(w, p); if (s > wyn) { wyn = s; naj = p; } }
            lock (pamiec) { if (pamiec.Count > 2000) pamiec.Clear(); pamiec[w] = naj; }
            return naj;
        }

        static void Przygotuj()
        {
            lock (blok)
            {
                if (zdania != null && ang == Jezyk.En) return;
                ang = Jezyk.En; Ai = null; polecen = new HashSet<string>(); waga = new Dictionary<string, double>(); lock (pamiec) pamiec.Clear();
                var l = new List<Zdanie>();
                foreach (var w in (ang ? Ang : Pl).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int d = w.IndexOf(':'); var ak = w.Substring(0, d);
                    foreach (var z0 in w.Substring(d + 1).Split('|'))
                    {
                        var z = z0.Trim(); string x = null; if (z[0] == '=') { int o = z.IndexOf(' '); x = z.Substring(1, o - 1); z = z.Substring(o + 1); }
                        var sl = Slowa(z.Replace("_", " ").Replace("?", " "));
                        l.Add(new Zdanie { Akcja = ak, X = x, Sl = sl, Nazwa = z.EndsWith("_"), Brak = z.EndsWith("?"), Kier = z.Contains("turn off") ? -1 : Kierunek(sl) });
                    }
                }
                foreach (var z in l) foreach (var s in z.Sl) polecen.Add(s);
                slowaAkcji = l.GroupBy(z => z.Akcja).ToDictionary(g => g.Key, g => new HashSet<string>(g.SelectMany(z => z.Sl)));
                int czyn = l.Select(z => z.Akcja).Distinct().Count();
                foreach (var s in polecen) { int ile = l.Where(z => z.Sl.Any(x => Podobne(x, s) > 0.8)).Select(z => z.Akcja).Distinct().Count(); waga[s] = (Puste.Contains(Bez(s)) ? 0.2 : 1) * Math.Log(1 + czyn / (double)Math.Max(1, ile)); }
                zdania = l;
            }
        }
        static string[] Slowa(string z) => new string((z ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '\'' ? c : ' ').ToArray()).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim('.')).Where(x => x.Length > 0).ToArray();

        // dwa słowa: to samo, ta sama rodzina („cukier / cukru”, „tabletki / tabletkę”) albo podobne brzmienie
        static double Podobne(string a, string b)
        {
            if (a == b) return 1; var x = Bez(a); var y = Bez(b); if (x == y) return 0.95; if (ang) return 0;
            int k = 0; while (k < x.Length && k < y.Length && x[k] == y[k]) k++; int dl = Math.Max(x.Length, y.Length);
            if (k >= 5 && dl - k <= 4 || k == 4 && dl <= 7) return 0.88; if (k == 3 && dl <= 5) return 0.82;
            if (Math.Min(a.Length, b.Length) < 5) return 0; double s = Brzmi(a, b); return s >= 0.82 ? s * 0.9 : 0;
        }

        // „Velivo” na początku zdania - Windows zapisuje je jako zwykłe słowo („leniwo”, „weliwo”)
        internal static string BezVelivo(string zdanie)
        {
            var l = (zdanie ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            while (l.Count > 0 && l[0].Trim(',', '.', '!', '?') is var p && p.Length >= 4 && p.Length <= 8 && Brzmi(p, "weliwo") >= 0.62) l.RemoveAt(0);
            return string.Join(" ", l);
        }

        // 🧠 nauka własnej AI: przykłady poleceń, zdania codzienne i zdania użytkownika; nazwy wstawiane różne, część słów opuszczana i przekręcana - jak w prawdziwej mowie
        static readonly string[] Nazwy = "polsat|tvn|tvp1|eurosport|discovery|tvn turbo|potop|titanic|sami swoi|ranczo|rejs|vabank|onet|allegro|facebook|youtube|bank|worda|excela|painta|spotify|skype|faktury|umowy|wakacje|mamy|anny|tomka|syna|córki|brata|pana jana|przepis na zupę|apteka|dentysta|chleb|przeglądarki|notatnika|kalkulatora".Split('|');
        static readonly string[] Wtracenia = "proszę|mi|weź|no|teraz|może|to|dobra|czy możesz|chciałbym".Split('|');
        static VoxAi[] NowaAi(List<(string zdanie, string akcja)> moje)
        {
            Przygotuj(); var l = new List<(string, IList<string>, float)>();
            foreach (var w in ((ang ? Ang : Pl) + (ang ? VoxNauka.Ang : VoxNauka.Pl)).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int d = w.IndexOf(':'); foreach (var z0 in w.Substring(d + 1).Split('|')) { var z = z0.Trim().TrimEnd('?').Trim(); if (z[0] == '=') z = z.Substring(z.IndexOf(' ') + 1); l.Add((w.Substring(0, d), z.Split(' '), 1f)); }
            }
            foreach (var m in moje) l.Add((m.akcja, Slowa(m.zdanie), 3f));
            var nazwy = Nazwy.Concat(Klawiatura.Teraz.Slowa.Where(s => !polecen.Contains(s)).Take(300)).ToArray();   // w miejsce nazwy także Twoje słowa z klawiatury
            var sn = new Dictionary<string, HashSet<string>>(); foreach (var z in l) { if (!sn.TryGetValue(z.Item1, out var hs)) sn[z.Item1] = hs = new HashSet<string>(); if (z.Item3 == 1f) foreach (var s in z.Item2) hs.Add(Bez(s)); }
            slowaNauki = sn;
            var ai = Enumerable.Range(1, 3).Select(n => new VoxAi(l.Select(x => x.Item1), n * 7)).ToArray();   // trzy sieci uczone inaczej głosują razem - jedna myli się częściej
            var watki = ai.Select(n => new System.Threading.Thread(() => n.Ucz(l, 40, 0.12f, (sl, los) =>
            {
                var o = new List<string>();
                foreach (var s in sl)
                {
                    if (s == "_") { o.AddRange((los.Next(2) == 0 ? Nazwy[los.Next(Nazwy.Length)] : nazwy[los.Next(nazwy.Length)]).Split(' ')); continue; }
                    if (sl.Count > 2 && los.Next(12) == 0) continue; if (!ang && los.Next(14) == 0) o.AddRange(Wtracenia[los.Next(Wtracenia.Length)].Split(' '));
                    o.Add(los.Next(10) == 0 ? s.Replace("sz", "s").Replace("cz", "c").Replace("rz", "z").Replace("ś", "s").Replace("ż", "z").Replace("ć", "c") : s);
                }
                return o;
            })) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }).ToList(); watki.ForEach(t => t.Start()); watki.ForEach(t => t.Join());   // cicho w tle - 2-3 s
            return ai;
        }
        static VoxAi[] Ai; static readonly object nauka = new object();
        // nauka od nowa po starcie i po każdym nowym zdaniu użytkownika (polecenie zapisane słowami → jego czynność)
        internal static string Naucz(IEnumerable<(string zdanie, string polecenie)> moje)
        {
            lock (nauka)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); Przygotuj(); lock (pamiec) pamiec.Clear(); bool en = ang;
                var l = moje.Select(m => (m.zdanie, w: Reguly(m.polecenie, out _, out _).Values.OrderByDescending(x => x.Ile).FirstOrDefault())).Where(m => m.w != null && m.w.Ile >= Prog).Select(m => (m.zdanie, m.w.Akcja)).ToList();
                var ai = NowaAi(l); if (en == Jezyk.En) Ai = ai;
                return ai[0].Zdan + " zdań, w tym Twoich " + l.Count + ", " + sw.ElapsedMilliseconds + " ms";
            }
        }
        // czynność z powrotem jako zwykłe zdanie - do zapamiętania po „tak”
        internal static string Slowami(Wynik w) { var z = zdania.First(x => x.Akcja == w.Akcja && x.Nazwa == (w.X != null && !w.Stala && ZNazwa.Contains(w.Akcja)) && (w.Stala ? x.X == w.X : x.X == null)); return string.Join(" ", z.Sl) + (z.Nazwa ? " " + w.X : ""); }
        static Dictionary<string, float> Glosy(VoxAi[] ai, IList<string> sl) => ai.SelectMany(n => n.Ocena(sl)).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Average(x => x.Value));

        // czynności, które coś otwierają / zamykają - czasownik w przeciwną stronę je wyklucza, choćby AI była pewna
        static readonly HashSet<string> Otwiera = new HashSet<string> { "kanal", "film", "muzyka", "strona", "przegladarka", "otworz", "folder", "zadzwon" }, Zamyka = new HashSet<string> { "zamknij", "wylacz", "lupa_zamknij", "stop" };
        static readonly HashSet<string> ZNazwa = new HashSet<string> { "kanal", "film", "strona", "szukaj", "otworz", "folder", "zadzwon", "zamknij" };

        // decyzja: przykłady (dokładne podobieństwo) + własna AI (zdania mówione inaczej); nazwę zawsze wycinają reguły - AI jej nie zmyśla
        // wybór z listy zwykłymi słowami: „z punktu pierwszego”, „druga”, „Odyseja 2026”, „ta najnowsza”, sama nazwa; -1 = nie wiadomo, -2 = żaden z nich
        internal static int Ktory(string odp, IList<string> nazwy)
        {
            var q = Regex.Replace(Regex.Replace(Velivo.Dopasowanie.Norm(odp), @"\b2 tysiace\b ?(\d\d?)?\b", m => (2000 + (m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : 0)).ToString()), @"\b(19|20) (\d\d)\b", "$1$2").Split(' ').Where(x => x.Length > 0).ToList();
            if (q.Any(x => x == "zaden" || x == "zadne" || x == "zadna" || x == "anuluj" || x == "none" || x == "cancel") || q.Count == 1 && (q[0] == "nie" || q[0] == "no")) return -2;
            var n = nazwy.Select(x => Velivo.Dopasowanie.Norm(x)).ToList(); var rok = n.Select(x => Regex.Matches(x, @"\b(19|20)\d\d\b").Cast<Match>().Select(m => int.Parse(m.Value)).LastOrDefault()).ToList();
            foreach (var x in q.Where(x => Regex.IsMatch(x, @"^\d{4}$"))) { var i = Enumerable.Range(0, n.Count).Where(k => n[k].Split(' ').Contains(x)).ToList(); if (i.Count == 1) return i[0]; }
            if (q.Any(x => x.StartsWith("najnowsz") || x == "newest")) return rok.IndexOf(rok.Max()); if (q.Any(x => x.StartsWith("najstarsz") || x == "oldest")) return rok.IndexOf(rok.Where(x => x > 0).DefaultIfEmpty(0).Min());
            var rzad = new[] { "pierw|first", "drug|second", "trzec|third", "czwart|fourth", "piat|fifth", "szost|sixth" };
            for (int i = 0; i < rzad.Length && i < n.Count; i++) if (q.Any(x => x == (i + 1).ToString() || rzad[i].Split('|').Any(x.StartsWith))) return i;
            if (q.Any(x => x.StartsWith("ostatni") || x == "last")) return n.Count - 1;
            var pom = new HashSet<string> { "z", "punktu", "punkt", "ta", "ten", "to", "te", "numer", "film", "kanal", "wlacz", "pusc", "poprosze", "prosze", "chce", "o", "mi", "do", "the", "play", "please", "tak" };
            var tx = string.Join(" ", q.Where(x => !pom.Contains(x))); if (tx.Length == 0) return -1;
            var oc = n.Select((x, i) => { var bez = Regex.Replace(x, @" (19|20)\d\d$", ""); return (i, w: (tx == bez ? 1.1 : Velivo.Dopasowanie.Podobne(tx, bez)) - 0.02 * Math.Max(0, bez.Split(' ').Length - tx.Split(' ').Length)); }).OrderByDescending(x => x.w).ToList();
            return oc[0].w >= 0.6 && (oc.Count == 1 || oc[0].w - oc[1].w >= 0.02) ? oc[0].i : -1;
        }

        internal static Wynik Polecenie(string zdanie)
        {
            var reg = Reguly(zdanie, out var org, out var sl0); if (sl0 == null) return null; var sl = sl0;
            var naj = reg.Values.OrderByDescending(x => x.Ile).FirstOrDefault(); if (naj != null) naj.Pewne = naj.Ile >= Prog; var ai = Ai; if (ai == null || sl.Length == 0) return naj;
            int kier = Kierunek(zdanie); string ak = "nic"; double wyn = 0;
            foreach (var o in Glosy(ai, sl))
            {
                if (kier == -1 && Otwiera.Contains(o.Key) || kier == 1 && Zamyka.Contains(o.Key)) continue;
                double w = o.Value + (reg.TryGetValue(o.Key, out var g) ? Math.Max(0, Math.Min(1, g.Ile)) * WagaRegul : 0); if (w > wyn) { wyn = w; ak = o.Key; }
            }
            if (ak == "nic") return new Wynik { Akcja = "nic", Ile = wyn };
            reg.TryGetValue(ak, out var rw); var wy = new Wynik { Akcja = ak, Ile = wyn, Pewne = wyn >= ProgAi, Pytaj = wyn < ProgPewny }; if (!ZNazwa.Contains(ak)) return wy;
            if (rw != null && rw.Stala && rw.Ile > 0.2) { wy.X = rw.X; return wy; }
            bool Nie(int i) => Puste.Contains(Bez(sl[i])) || Kierunek(new[] { sl[i] }) != 0 || Ogolne.Contains(Bez(sl[i])) || slowaNauki[ak].Contains(Bez(sl[i])) && (ak != "folder" || Regex.IsMatch(Bez(sl[i]), "^(folder|katalog|plik|gdzie|pokaz|zobacz|zajrz|jest|zapisa|obejrz)"));
            var n = Enumerable.Range(0, sl.Length).Where(i => !Nie(i)).ToList();   // nazwa = od pierwszego do ostatniego słowa, które nie należy do samego polecenia
            wy.X = n.Count == 0 ? null : string.Join(" ", Enumerable.Range(n[0], n[n.Count - 1] - n[0] + 1).Select(i => org[i]));
            if (wy.X == null && ak == "szukaj") wy.X = string.Join(" ", org); wy.Brak = wy.X == null && ak != "zamknij";
            if (ak == "zamknij" && wy.X != null && slowaAkcji["przegladarka"].Any(p => p.Length > 6 && Podobne(wy.X, p) > 0.8)) wy.X = ang ? "browser" : "przeglądarka";
            return wy;
        }

        static readonly HashSet<string> Ogolne = new HashSet<string>("dobry dobrego fajny fajnego ciekawy ciekawego ladny inny sobie swoje swoj no weź wez chyba szybko good nice some".Split(' '));   // „jakiś dobry film” - to nie tytuł
        static Dictionary<string, HashSet<string>> slowaNauki;   // słowa ze zdań nauki danej czynności - nie są nazwą
        static Dictionary<string, Wynik> Reguly(string zdanie, out string[] orgW, out string[] slW)
        {
            slW = null; orgW = null; var wynik = new Dictionary<string, Wynik>(); Przygotuj(); var org = orgW = Slowa(BezVelivo(zdanie)); if (org.Length == 0) return wynik; var sl = slW = org.Select(Slowo).ToArray();
            for (int i = 0; i + 1 < sl.Length; i++) if ((Bez(sl[i]) == "nie" || sl[i] == "don't") && Kierunek(new[] { sl[i + 1] }) != 0) { slW = null; return wynik; }   // „nie otwieraj”
            int kier = Kierunek(sl); if (ang && sl.Contains("turn") && sl.Contains("off")) kier = -1;
            foreach (var z in zdania)
            {
                if (kier != z.Kier && (kier == -1 || z.Kier == -1)) continue;   // zamknij ≠ otwórz
                var uz = new bool[sl.Length]; double traf = 0, cal = 0;
                foreach (var p in z.Sl)
                {
                    double w = waga[p], n = 0; int ki = -1; cal += w;
                    for (int i = 0; i < sl.Length; i++) if (!uz[i]) { double s = Podobne(sl[i], p); if (s > n) { n = s; ki = i; } }
                    if (ki < 0 && Kierunek(new[] { p }) is int kp && kp != 0) for (int i = 0; i < sl.Length; i++) if (!uz[i] && Kierunek(new[] { sl[i] }) == kp) { n = 0.8; ki = i; break; }   // inny czasownik w tę samą stronę: puść = włącz
                    if (n > 0.6) { uz[ki] = true; traf += w * n; }
                }
                if (traf <= 0) continue;
                double reszta = 0; int obce = 0, przed = 0; double znane = 0; int pierwsze = Array.IndexOf(uz, true); var nazwa = new List<int>();
                for (int i = 0; i < sl.Length; i++) if (!uz[i])
                {
                    bool pusty = Puste.Contains(Bez(sl[i])), czas = Kierunek(new[] { sl[i] }) != 0;
                    if (!pusty && !czas) { obce++; bool swoje = slowaAkcji[z.Akcja].Any(x => Podobne(sl[i], x) > 0.8); if (waga.TryGetValue(sl[i], out var wz)) { znane += Math.Min(0.2, wz * 0.06); reszta += swoje ? 0.3 : wz; } else reszta += swoje ? 0.3 : 1.3; if (z.Nazwa && i < pierwsze) przed++; }
                    else if (czas && !z.Nazwa) reszta += 1.5;   // czasownik, którego przykład nie zna
                    if (!czas) nazwa.Add(i);
                }
                while (nazwa.Count > 0 && Puste.Contains(Bez(sl[nazwa[0]]))) nazwa.RemoveAt(0); while (nazwa.Count > 0 && Puste.Contains(Bez(sl[nazwa[nazwa.Count - 1]]))) nazwa.RemoveAt(nazwa.Count - 1);
                if (z.Brak && obce > 0) continue;   // nazwa jednak jest - pasuje przykład z „_”
                double kara;   // słowa innych poleceń w nazwie i słowa przed poleceniem („wczoraj oglądałem film”) - to raczej rozmowa
                if (z.Nazwa) { if (nazwa.Count == 0) continue; kara = znane + przed * 0.4 + Math.Max(0, obce - 4) * 0.12 + 0.06; }
                else kara = reszta / (reszta + traf) * 0.8;
                double ocena = traf / cal - kara + Math.Min(0.15, traf * 0.02);
                if (!wynik.TryGetValue(z.Akcja, out var by) || ocena > by.Ile) wynik[z.Akcja] = new Wynik { Akcja = z.Akcja, Stala = z.X != null, X = z.X ?? (z.Nazwa ? string.Join(" ", nazwa.Select(i => org[i])) : null), Ile = ocena, Brak = z.Brak };
            }
            return wynik;
        }
    }
}
