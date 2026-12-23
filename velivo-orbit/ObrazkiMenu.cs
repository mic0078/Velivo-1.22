using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // obrazki w kręgach wyboru: każda czynność ma stały rysunek, a planeta i księżyc - swój własny
    sealed partial class Okno
    {
        static readonly Dictionary<string, string> _obrazki = new Dictionary<string, string>
        {
            ["Otwórz"] = "o-otworz", ["Przejdź"] = "o-otworz", ["Pokaż"] = "o-oko", ["Zobacz bez otwierania"] = "o-oko", ["Początek"] = "o-planeta", ["Dodaj"] = "o-dodaj", ["Dodaj tutaj"] = "o-dodaj", ["Dodaj to"] = "o-dodaj",
            ["Dodaj do ulubionych"] = "o-gwiazda+", ["Wyjmij z ulubionych"] = "o-gwiazda-", ["Dodaj na planetę"] = "u-nowa", ["Nowa planeta"] = "u-nowa", ["Usuń planetę"] = "o-planeta-", ["Nowy księżyc"] = "o-ksiezyc+", ["Na księżyc"] = "o-ksiezyc", ["Bez księżyca"] = "o-gwiazda", ["Zdejmij z księżyca"] = "o-ksiezyc-", ["Usuń księżyc"] = "o-ksiezyc-",
            ["Rozpakuj"] = "o-paczka", ["Nowe okno"] = "o-okno+", ["Zwykłe okno"] = "o-okno", ["W naszej oprawie"] = "u-przestrzen", ["Obok"] = "obok-poziom", ["Zamknij"] = "o-zamknij", ["Wyłącz program"] = "o-zamknij", ["Zmień nazwę"] = "o-olowek", ["Zamień miejsce"] = "o-zamien", ["Przełóż"] = "o-zamien",
            ["Połóż na środku"] = "o-srodek+", ["Program na środek"] = "o-srodek+", ["Zdejmij ze środka"] = "o-srodek-", ["Przypnij tutaj"] = "przypiete", ["Odepnij"] = "przypiete-", ["Połóż na listwie"] = "o-listwa+", ["Zdejmij z listwy"] = "o-listwa-", ["Na główny ekran"] = "o-planeta+", ["Zdejmij z głównego"] = "o-planeta-",
            ["Usuń skrót"] = "o-zdejmij", ["Usuń z listy"] = "o-zdejmij", ["Usuń z Moich skrótów"] = "o-gwiazda-", ["Wróć na listę"] = "u-odnowa", ["Przywróć"] = "u-odnowa", ["Ukryj"] = "u-ukryte", ["Jako administrator"] = "bezpieczenstwo", ["Gdzie leży"] = "o-lupa", ["Skąd to jest"] = "o-lupa", ["Więcej opcji"] = "o-wiecej", ["Menu programu"] = "o-wiecej", ["Ikona przy zegarze"] = "o-zegar",
            ["Na inny pulpit"] = "o-pulpit", ["Nowy pulpit"] = "o-pulpit+", ["Usuń pulpit"] = "o-pulpit-", ["Wycisz"] = "o-cisza", ["Włącz dźwięk"] = "o-glos", ["Posłuchaj"] = "o-glos", ["Wgraj swój"] = "muzyka", ["Dźwięk z Orbit"] = "u-dzwieki", ["Program do Moich skrótów"] = "skroty", ["Plik albo folder z dysku"] = "dyski",
            ["Włącz"] = "o-otworz", ["Wyłącz"] = "wylacz", ["Co wie Orbit?"] = "u-uczenie", ["Zapomnij wszystko"] = "u-usuniete", ["Nie podpowiadaj tego"] = "u-ukryte", ["Uruchom ponownie"] = "ponownie", ["Co go zajmuje"] = "o-lupa", ["Co rusza z Windows"] = "u-start", ["Miejsce na dysku"] = "dyski",
            ["Bez kabla"] = "o-sluchawki", ["Z kablem"] = "o-kabel", ["Tutaj, w Orbicie"] = "u-przestrzen", ["Wszędzie"] = "o-pulpit",
            ["Satelity"] = "u-satelity", ["Stacja kosmiczna"] = "u-okna", ["Między planetami"] = "u-odnowa", ["Bez efektu"] = "o-planeta", ["Iskra na orbicie"] = "e-iskra", ["Zorza"] = "e-zorza", ["Gwiezdny pył"] = "e-pyl",
        };
        // null = nic pewnego; "" = planeta albo księżyc bez rysunku (dostaje pierwszą literę, jak wszędzie)
        string ObrazekWyboru(string t, Dictionary<string, string> czynnosci)
        {
            if (czynnosci.TryGetValue(t, out var r)) return r; if (t == Tr("Nowy folder")) return "folder:" + U.Foldery + ":+"; if (t == Tr("Do kosza") || t == Tr("Usuń na zawsze")) return "kosz:" + U.Kosz + ":1"; if (t == Tr("Opróżnij kosz")) return "kosz:" + U.Kosz + ":0";
            var pas = Tr("Pasuje: "); if (t.StartsWith(pas, StringComparison.Ordinal)) t = t.Substring(pas.Length); var m = U.Kregi(Wszystko).Concat(U.KolejKolek).Concat(U.Ukryte).FirstOrDefault(x => U.Nazwa(x) == t); if (m != null) return RysunekDla(m);
            if (Enumerable.Range(0, Pulpit.Ile).Any(i => Pulpit.Nazwa(i) == t)) return "o-pulpit"; return Rysunki.DlaNazwy(t);
        }
        // obrazki tylko wtedy, gdy ma je co najmniej połowa wyborów - pojedynczy rysunek wśród samych napisów by mylił
        string[] Obrazki(List<(string t, Action a)> l) { var c = new Dictionary<string, string>(); foreach (var x in _obrazki) c[Tr(x.Key)] = x.Value; var r = l.Select(x => ObrazekWyboru(x.t, c)).ToArray(); return r.Count(x => x != null) * 2 >= r.Length ? r : new string[0]; }
    }
}
