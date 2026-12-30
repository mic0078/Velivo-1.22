using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // obrazki w kręgach wyboru: każda czynność ma stały rysunek, a planeta i księżyc - swój własny
    sealed partial class Okno
    {
        static readonly Dictionary<string, string> _obrazki = new Dictionary<string, string>
        {
            ["Dodaj do zestawu"] = "o-dodaj", ["Otwórz"] = "o-otworz", ["Przejdź"] = "o-otworz", ["Pokaż"] = "o-oko", ["Zobacz bez otwierania"] = "o-oko", ["Początek"] = "o-planeta", ["Dodaj"] = "o-dodaj", ["Dodaj tutaj"] = "o-dodaj", ["Dodaj to"] = "o-dodaj",
            ["Dodaj do ulubionych"] = "o-gwiazda+", ["Wyjmij z ulubionych"] = "o-gwiazda-", ["Dodaj na planetę"] = "u-nowa", ["Nowa planeta"] = "u-nowa", ["Zostaw w Programach"] = "programy", ["Usuń planetę"] = "o-planeta-", ["Nowy księżyc"] = "o-ksiezyc+", ["Na księżyc"] = "o-ksiezyc", ["Bez księżyca"] = "o-gwiazda", ["Zdejmij z księżyca"] = "o-ksiezyc-", ["Usuń księżyc"] = "o-ksiezyc-",
            ["Do biblioteki"] = "ksiazki", ["Rozpakuj"] = "o-paczka", ["Spakuj"] = "o-paczka", ["Nowe okno"] = "o-okno+", ["Zwykłe okno"] = "o-okno", ["W oprawie Orbit"] = "u-przestrzen", ["Obok"] = "obok-poziom", ["Zamknij"] = "o-zamknij", ["Wyłącz program"] = "o-zamknij", ["Zmień nazwę"] = "o-olowek", ["Dawna nazwa"] = "u-odnowa", ["Zamień miejsce"] = "o-zamien", ["Przełóż"] = "o-zamien",
            ["Połóż na środku"] = "o-srodek+", ["Program na środek"] = "o-srodek+", ["Zdejmij ze środka"] = "o-srodek-", ["Przypnij tutaj"] = "przypiete", ["Odepnij"] = "przypiete-", ["Połóż w Sterach"] = "o-listwa+", ["Grupa w Sterach"] = "o-zamien", ["Zdejmij ze Sterów"] = "o-listwa-", ["Na główny ekran"] = "o-planeta+", ["Zdejmij z głównego"] = "o-planeta-",
            ["Usuń skrót"] = "o-zdejmij", ["Usuń z listy"] = "o-zdejmij", ["Odinstaluj"] = "odinstaluj", ["Usuń z Moich skrótów"] = "o-gwiazda-", ["Wróć na listę"] = "u-odnowa", ["Przywróć"] = "u-odnowa", ["Ukryj"] = "u-ukryte", ["Schowaj z orbity"] = "u-ukryte", ["Schowaj ze Sterów"] = "u-ukryte", ["Jako administrator"] = "bezpieczenstwo", ["Dostęp do sieci"] = "p-tarcza", ["Gdzie leży"] = "o-lupa", ["Wygląd planety"] = "pl-10", ["Wygląd księżyca"] = "pl-1", ["Kopiuj"] = "o-kopiuj", ["Wytnij"] = "o-wytnij", ["Wklej"] = "o-wklej", ["Wklej tutaj"] = "o-wklej", ["Kopiuj do…"] = "o-kopiuj-do", ["Przenieś do…"] = "o-przenies-do", ["Przenieś"] = "o-przenies-do", ["Informacje"] = "o-info", ["Zarządca plików"] = "zarzadca", ["W Orbicie"] = "o-planeta", ["Folder wyżej"] = "p-powrot", ["Odśwież"] = "ponownie", ["Zaznacz wszystko"] = "o-wiecej", ["Zostaw oba"] = "o-kopiuj", ["Pomiń"] = "o-zdejmij", ["Zastąp"] = "o-zamien", ["Skąd to jest"] = "o-lupa", ["Więcej opcji"] = "o-wiecej", ["Menu programu"] = "o-wiecej", ["Ikona przy zegarze"] = "o-zegar",
            ["Na inny pulpit"] = "o-pulpit", ["Nowy pulpit"] = "o-pulpit+", ["Zamknij pulpit"] = "o-pulpit-", ["Wycisz"] = "o-cisza", ["Włącz dźwięk"] = "o-glos", ["Posłuchaj"] = "o-glos", ["Wgraj swój"] = "muzyka", ["Dźwięk z Orbit"] = "u-dzwieki", ["Program do Moich skrótów"] = "skroty", ["Plik albo folder z dysku"] = "dyski",
            ["Włącz"] = "o-otworz", ["Wyłącz"] = "wylacz", ["Co wie Orbit?"] = "u-uczenie", ["Zapomnij wszystko"] = "u-usuniete", ["Nie podpowiadaj tego"] = "u-ukryte", ["Uruchom ponownie"] = "ponownie", ["Co go zajmuje"] = "o-lupa", ["Co rusza z Windows"] = "u-start", ["Miejsce na dysku"] = "dyski",
            ["Bez kabla"] = "o-sluchawki", ["Z kablem"] = "o-kabel", ["Tutaj, w Orbicie"] = "u-przestrzen", ["Wszędzie"] = "o-pulpit",
            ["Satelity"] = "u-satelity", ["Stacja kosmiczna"] = "u-okna", ["Między planetami"] = "u-odnowa", ["Bez efektu"] = "o-planeta", ["Iskra na orbicie"] = "e-iskra", ["Zorza"] = "e-zorza", ["Gwiezdny pył"] = "e-pyl",
        };
        // Panel sterowania, „Co chcesz zmienić?” i Dźwięki (właściciel 2026-12-23: obrazki wszędzie, jasne i czytelne)
        static readonly Dictionary<string, string> _panel = new Dictionary<string, string>
        {
            ["Ekran i wygląd"] = "o-pulpit", ["Dźwięk"] = "o-glos", ["Internet i sieć"] = "p-wifi", ["Urządzenia"] = "p-drukarka", ["Programy"] = "programy", ["Konta"] = "p-konto", ["Bezpieczeństwo"] = "p-tarcza", ["Aktualizacje"] = "ponownie", ["Czas i język"] = "o-zegar", ["Zasilanie"] = "p-bateria", ["Ułatwienia"] = "p-ulatwienia", ["O komputerze"] = "komputer",
            ["Jasność i wielkość"] = "p-slonce", ["Tapeta"] = "p-tapeta", ["Kolory"] = "grafika", ["Ekran blokady"] = "p-klodka", ["Nocne światło"] = "uspij", ["Czcionki"] = "p-litery", ["Głośność"] = "o-glos", ["Głośność programów"] = "p-suwaki", ["Głośniki i mikrofony"] = "p-mikrofon",
            ["Wi-Fi"] = "p-wifi", ["Internet z kabla"] = "p-kabel", ["Stan sieci"] = "internet", ["VPN"] = "bezpieczenstwo", ["Hotspot"] = "p-telefon", ["Karty sieciowe"] = "p-karta", ["Bluetooth"] = "p-bluetooth", ["Drukarki"] = "p-drukarka", ["Mysz"] = "p-mysz", ["Klawiatura"] = "p-klawiatura", ["Wszystkie części komputera"] = "komputer",
            ["Zarządca programów"] = "odinstaluj", ["Czym otwierać pliki"] = "praca", ["Start z Windows"] = "u-start", ["Dodatki Windows"] = "programy+", ["Twoje konto"] = "p-konto", ["Hasło i logowanie"] = "p-klucz", ["Inne osoby"] = "rodzina", ["Ochrona przed wirusami"] = "p-tarcza", ["Zapora"] = "p-mur", ["Prywatność"] = "o-oko-", ["Kopia zapasowa"] = "dyski+",
            ["Sprawdź aktualizacje"] = "ponownie", ["Co już wgrano"] = "u-ostatnio", ["Naprawa Windows"] = "narzedzia", ["Rozwiązywanie problemów"] = "p-pytanie", ["Data i godzina"] = "p-kalendarz", ["Język"] = "rozmowy", ["Zapis dat i liczb"] = "p-liczby", ["Kiedy ma zasypiać"] = "uspij", ["Plany zasilania"] = "p-bateria",
            ["Większy tekst"] = "p-litery", ["Lupa"] = "o-lupa", ["Czytanie na głos"] = "ksiazki", ["Mocny kontrast"] = "p-kontrast", ["Co jest w środku"] = "p-procesor", ["Miejsce na dysku"] = "p-tort", ["Dyski"] = "dyski", ["Cały panel Windows"] = "u-panel",
            ["Jest za cicho"] = "o-glos", ["Nie ma internetu"] = "p-wifi", ["Za małe litery"] = "p-litery", ["Drukarka nie drukuje"] = "p-drukarka", ["Podłączyć słuchawki"] = "o-sluchawki", ["Za jasno albo za ciemno"] = "p-slonce", ["Usunąć program"] = "programy-", ["Komputer działa wolno"] = "u-szybciej", ["Zmienić hasło"] = "p-klucz", ["Zmienić tapetę"] = "p-tapeta", ["Zły czas albo język"] = "o-zegar",
            ["Start Orbita"] = "p-start", ["Wejście na planetę"] = "o-planeta", ["Powrót"] = "p-powrot", ["Otwieranie"] = "o-okno+", ["Zamykanie"] = "o-zamknij", ["Wybór"] = "o-srodek", ["Przekładanie"] = "o-zamien", ["Pokaż więcej"] = "o-wiecej",
        };
        internal static ImageSource ObrazPanelu(string nazwa) => _panel.TryGetValue(nazwa, out var r) ? Kolo.Rysunek(r) : null;
        // null = nic pewnego; "" = planeta albo księżyc bez rysunku (dostaje pierwszą literę, jak wszędzie)
        string ObrazekWyboru(string t, Dictionary<string, string> czynnosci)
        {
            if (czynnosci.TryGetValue(t, out var r)) return r; if (t.StartsWith(Tr("Wyślij na "), StringComparison.Ordinal) || t.StartsWith(Tr("Otwórz na: "), StringComparison.Ordinal) || t == Tr("Otwórz na innym pulpicie") || t == Tr("Wyślij na drugi pulpit")) return "o-pulpit"; if (t == Tr("Nowy folder")) return "folder:" + U.Foldery + ":+"; if (t == Tr("Do kosza") || t == Tr("Usuń na zawsze")) return "kosz:" + U.Kosz + ":1"; if (t == Tr("Opróżnij kosz")) return "kosz:" + U.Kosz + ":0";
            var pas = Tr("Pasuje: "); if (t.StartsWith(pas, StringComparison.Ordinal)) t = t.Substring(pas.Length); var m = U.Kregi(Wszystko).Concat(U.KolejKolek).Concat(U.Ukryte).FirstOrDefault(x => U.Nazwa(x) == t); if (m != null) return RysunekDla(m);
            if (Enumerable.Range(0, Pulpit.Ile).Any(i => Pulpit.Nazwa(i) == t)) return "o-pulpit"; return Rysunki.DlaNazwy(t);
        }
        // obrazki tylko wtedy, gdy ma je co najmniej połowa wyborów - pojedynczy rysunek wśród samych napisów by mylił
        string[] Obrazki(List<(string t, Action a)> l) { var c = new Dictionary<string, string>(); foreach (var x in _obrazki) c[Tr(x.Key)] = x.Value; var r = l.Select(x => ObrazekWyboru(x.t, c)).ToArray(); return r.Count(x => x != null) * 2 >= r.Length ? r : new string[0]; }
    }
}
