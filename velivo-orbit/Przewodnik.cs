using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🧭 przewodnik dla nowego użytkownika (właściciel 2026-12-28: „żeby Orbit go prowadził”): po pierwszych krokach ze strzałką, gdy ktoś pierwszy raz wejdzie w nowe miejsce, karta w rogu mówi w dwóch zdaniach, do czego ono jest i co kliknąć.
    // Każda raz, jedna naraz, niczego nie zasłania na siłę. Na środku proponuje następną rzecz do poznania. Kto zna już Orbita, włączy to sam w „Jak to działa”
    sealed partial class Okno
    {
        static readonly Dictionary<string, (string t, string o, string rys)> _miejscaP = new Dictionary<string, (string, string, string)>
        {
            ["programy"] = ("Wszystkie programy", "Kliknij nazwę, a program się otworzy. Litery dookoła przenoszą do programów na tę literę.", "programy"),
            ["planeta"] = ("Jesteś na planecie", "Leżą tu rzeczy z jednego tematu. Kliknij coś, żeby to otworzyć. „Układaj” u góry pozwala przełożyć to gdzie indziej.", "o-planeta"),
            ["ladownia"] = ("To jest Ładownia", "Tu są pliki i foldery. Kliknij jeden, żeby go otworzyć. Przyciski u góry i z boku pozwalają kopiować, przenosić i usuwać.", "dyski"),
            ["zarzadca"] = ("Pliki obok siebie", "Dwie kule to dwa miejsca na komputerze. Zaznacz coś w jednej, a skopiujesz albo przeniesiesz to do drugiej.", "zarzadca"),
            ["reka"] = ("Pod ręką", "Najczęstsze rzeczy w jednym miejscu: głośność, internet, jasność. Kliknij kulę, a zmiana działa od razu.", "u-panel"),
            ["ustawienia"] = ("Ustawienia", "Wybierz temat, a zobaczysz, co można zmienić. Niczego nie zepsujesz: po zmianie Orbit mówi u góry, co się zmieniło.", "u-panel"),
            ["dzwieki"] = ("Dźwięki", "Kliknij dźwięk, żeby go usłyszeć i zmienić. Muzykę w tle też wybierasz tutaj.", "u-dzwieki"),
            ["otwarte"] = ("Otwarte programy", "To, co teraz działa. Kliknij program, żeby do niego wrócić. Wskaż go myszą, a wyślesz go na drugi pulpit. Numer mówi, na którym jest. Krzyżyk zamyka.", "programy"),
            ["zestawy"] = ("Zestawy", "Jedno kliknięcie otwiera kilka programów, każdy na swoim miejscu. Ustaw je tak, jak lubisz, i kliknij „Nowy zestaw”.", "u-okna"),
            ["statystyki"] = ("Moje statystyki", "Widać tu, z czego korzystasz, jak często i jak długo. Wszystko zostaje tylko na tym komputerze.", "u-statystyki"),
            ["wtle"] = ("Daleka galaktyka", "Te programy działają schowane, bez okna. Kliknij któryś, żeby go otworzyć albo wyłączyć.", "programy"),
            ["kosz"] = ("Czarna dziura", "Jest tu to, co zostało usunięte. Kliknij rzecz, żeby ją przywrócić. Po opróżnieniu nie da się już nic odzyskać.", "u-usuniete"),
            ["biblioteki"] = ("Moje biblioteki", "Zbierz tu filmy i muzykę z różnych folderów. Pliki zostają na swoich miejscach, biblioteka to tylko spis.", "u-dzwieki"),
            ["klik"] = ("Dźwięk kliknięcia", "Klikaj kule lewym i prawym przyciskiem, żeby posłuchać. „Na lewy” i „Na prawy” ustawiają dźwięk. Możesz mieć dwa różne.", "p-mysz"),
            ["zwykleokna"] = ("Zwykłe okna", "Są tu programy, które działają lepiej bez oprawy Orbita. Kliknij program, a potem „Przywróć do Orbita”, żeby wrócił.", "u-okna"),
            ["programyz"] = ("Zarządca programów", "To spis wszystkiego, co jest zainstalowane. Po lewej wybierasz grupę, u góry kolejność. „Odinstaluj” zawsze najpierw zapyta.", "odinstaluj"),
            ["wylacznik"] = ("Wyłącznik internetu", "Jednym kliknięciem odcinasz cały komputer od internetu, drugim włączasz go z powrotem. Drukarka i telewizor w domu mogą działać dalej.", "internet"),
            ["ruch"] = ("Ruch w sieci", "Widać tu, ile danych pobrał i wysłał komputer. „Aplikacje” pokazują, które programy zużywają najwięcej.", "internet"),
            ["folder"] = ("Folder jako planeta", "Każda kula to plik albo folder. Wolisz zwykłą listę z podglądem? Kliknij „Układ”, a potem „Pokaż jako Ładownię”. Tak samo wrócisz.", "pliki"),
            ["dyski"] = ("Twoje dyski", "Kliknij dysk, żeby zajrzeć do środka. „Układ” zmienia widok: planety, kafle albo Ładownia z listą plików.", "dyski"),
            ["usuniete"] = ("Usunięte z listy", "To rzeczy zdjęte z planet, a nie skasowane. Kliknij którąś, a wróci na swoje miejsce.", "u-usuniete"),
            ["biblioteka"] = ("To jest biblioteka", "Kliknij film albo utwór, a zagra. Potem same włączą się następne. Dodawanie i odejmowanie nie rusza plików na dysku.", "u-dzwieki"),
            ["historia"] = ("Historia", "Tu wrócisz do filmu albo utworu w miejscu, w którym został przerwany.", "u-ostatnio"),
            ["windows"] = ("Ustawienia Windows", "Wybierz temat, a potem rzecz do zmiany. Orbit otworzy właściwe miejsce w Windows.", "p-suwaki"),
            ["dodaj"] = ("Dodawanie programów", "Kliknij program, żeby go dodać. Możesz wybrać kilka po kolei. „Gotowe” kończy.", "o-dodaj"),
            ["pulpit"] = ("Rzeczy z pulpitu", "Leży tu to samo, co na zwykłym pulpicie Windows. Kliknij rzecz, żeby ją otworzyć.", "o-pulpit"),
            ["powiadomienia"] = ("Powiadomienia", "Czeka tu wszystko, co przyszło. „Skupienie” ucisza je przy grze i filmie na całym ekranie, a „Nie przeszkadzaj” cały czas.", "p-pytanie"),
            ["czas"] = ("Kalendarz i alarmy", "Cztery kule obok to kalendarz, alarmy, minutnik i stoper. Kliknij dzień, żeby dodać przypomnienie.", "p-kalendarz"),
            ["tarcza"] = ("Tarcza", "Tu odcinasz wybrany program od internetu. Przy każdym są trzy kule: internet i dom, tylko dom, odcięty. Zdejmiesz osłonę tak samo.", "p-klodka"),
        };
        // co proponować na środku, po kolei: od najczęściej potrzebnego
        (string id, string t, string o, Action a)[] Dalej => new (string, string, string, Action)[]
        {
            ("inaczej", "Trochę inaczej niż w Windows", "Wystarczy jedno kliknięcie. Na planetach leżą Twoje rzeczy, a „Kosmos” na dole zawsze wraca tutaj.", () => { U.Zna.Add("inaczej"); Zapisz(); InaczejNizWindows(); }),
            ("programy", "Gdzie są programy?", "Wszystkie leżą na jednej planecie, ułożone od A do Z.", () => OtworzMiejsce("programy")),
            ("reka", "Głośność i internet pod ręką", "Najczęstsze rzeczy zmienisz w jednym miejscu, bez szukania.", () => PodReka(IntPtr.Zero)),
            ("ustawienia", "Zrób to miejsce swoim", "Wybierz tło, ruch planet, kursor i dźwięki.", () => OtworzUstawienia("*", null)),
            ("wtle", "Co działa schowane?", "Niektóre programy pracują bez okna. Zobacz, które to są.", ProgramyWTle),
            ("tarcza", "Prywatność: Tarcza", "Możesz odciąć wybrany program od internetu.", OtworzTarcze),
        };
        Border kartaP; string kartaId; bool dalejBylo;
        string MiejsceP()
        {
            if (WLadowni) return "ladownia"; switch (w.T) { case Typ.Miejsce: return w.Id == "programy" ? "programy" : "planeta"; case Typ.Zarzadca: return "zarzadca"; case Typ.Reka: return "reka"; case Typ.Dostosuj: return "ustawienia"; case Typ.Dzwieki: return "dzwieki"; case Typ.Otwarte: return "otwarte"; case Typ.WTle: return "wtle"; case Typ.Zestawy: return "zestawy"; case Typ.Statystyki: return "statystyki"; case Typ.Kosz: return "kosz"; case Typ.Biblioteki: return "biblioteki"; case Typ.Biblioteka: return "biblioteka"; case Typ.Ogladane: return "historia"; case Typ.Folder: return w.Wybor != null || w.Lit != null ? null : w.Sciezka == null ? "dyski" : "folder"; case Typ.Usuniete: return "usuniete"; case Typ.Ustawienia: case Typ.Temat: return "windows"; case Typ.Dodaj: return "dodaj"; case Typ.Pulpit: return "pulpit"; case Typ.Srodek: return ""; default: return null; }
        }
        // po każdym narysowaniu miejsca
        void Prowadz()
        {
            if (nakladka.Visibility == Visibility.Visible) return; if (rada != Rada.Brak || uklada || czyta || powitanie != null || U.Rady == 0) { ZdejmijKarte(); return; } var id = MiejsceP(); if (czekaP != null && (string.IsNullOrEmpty(id) || Znane(id))) id = czekaP; if (kartaP != null && id == kartaId) return; ZdejmijKarte(); if (id == null) return; if (id != "") { PierwszyRaz(id); return; } if (!U.Prowadz) return;
            if (dalejBylo) return; var n = Dalej.FirstOrDefault(x => !U.Zna.Contains(x.id)); if (n.id == null) { U.Prowadz = false; Zapisz(); return; } Karta("", Tr(n.t), Tr(n.o), _miejscaP.TryGetValue(n.id, out var mp) ? mp.rys : "o-zamien", Tr("Pokaż mi"), () => { dalejBylo = false; n.a(); }, Tr("Później"), () => dalejBylo = true);
        }
        // miejsce jest poznane dopiero po „Rozumiem”. Do tego czasu karta zostaje na ekranie, także po kliknięciu w puste i po przejściu dalej; ustępuje tylko oknu albo opisowi nowego miejsca, a potem wraca (właściciel 2026-12-29)
        string czekaP; bool Znane(string id) => U.Rady == 1 ? U.Zna.Contains(id) : terazP.Contains(id);
        internal void PierwszyRaz(string id)
        {
            if (U.Rady == 0 || Znane(id)) return; czekaP = id; dalejBylo = false; var (t, o, rys) = _miejscaP[id]; Karta(id, Tr(t), Tr(o), rys, Tr("Rozumiem"), () => { czekaP = null; terazP.Add(id); if (!U.Zna.Contains(id)) { U.Zna.Add(id); Zapisz(); } }, Tr("Bez podpowiedzi"), () => Radz(0));
        }
        // jeden wybór na wszystkie podpowiedzi: karty w miejscach i pomoc po kilku kliknięciach w puste. Krótkie dymki z nazwą i ostrzeżenia przed utratą pracy zostają zawsze
        internal static readonly string[] Radzenie = { "Bez podpowiedzi", "Rzadko", "Zawsze" }; readonly HashSet<string> terazP = new HashSet<string>();   // terazP - „Rozumiem” od uruchomienia
        void WybierzRadzenie() { var l = new[] { 2, 1, 0 }; Wybierz(Tr("Kiedy podpowiadać?"), Array.IndexOf(l, U.Rady), l.Select(i => (Tr(Radzenie[i]), (Action)(() => Radz(i)))).ToList(), "u-jak", "p-pytanie", "u-ukryte"); }
        void Radz(int ile)
        {
            U.Rady = ile; U.Pomoc = ile > 0; if (ile == 0) { U.Prowadz = false; czekaP = null; ZdejmijKarte(); } terazP.Clear(); Zapisz(); if (nakladka.Visibility != Visibility.Visible) Rysuj(null, false);
            MeldujZmiane(Meldunki.Gotowe, Tr("Podpowiedzi: ") + Tr(Radzenie[ile]).ToLower(), Tr(ile == 2 ? "Orbit opisze każde miejsce po każdym uruchomieniu" : ile == 1 ? "Opis miejsca wraca, dopóki nie klikniesz „Rozumiem”" : "Włączysz je znowu w Ustawieniach: Nauka i pomoc"));
        }
        void Prowadzenie(bool tak) { if (!tak) { Radz(0); return; } U.Prowadz = U.Pomoc = true; U.Rady = Math.Max(1, U.Rady); terazP.Clear(); czekaP = null; U.Zna.Clear(); dalejBylo = false; Zapisz(); MeldujZmiane(Meldunki.Gotowe, Tr("Orbit będzie Cię prowadzić"), Tr("Powie, do czego jest każde nowe miejsce")); DoSrodka(); }
        void ZdejmijKarte() { if (kartaP == null) return; ((Grid)Content).Children.Remove(kartaP); kartaP = null; kartaId = null; }
        void Karta(string id, string t, string o, string rys, string tak, Action a, string nie, Action b)
        {
            ZdejmijKarte(); kartaId = id; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var im = new Image { Source = Kolo.Rysunek(rys), Width = 46, Height = 46, Margin = new Thickness(0, 2, 14, 0), VerticalAlignment = VerticalAlignment.Top }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); g.Children.Add(im); var ti = Kolo.T(t, 20); var op = Kolo.T(o, 16, FontWeights.Normal, Kolo.Szary); foreach (var x in new[] { ti, op }) { x.TextAlignment = TextAlignment.Left; x.HorizontalAlignment = HorizontalAlignment.Left; x.TextWrapping = TextWrapping.Wrap; } op.Margin = new Thickness(0, 6, 0, 14);
            var pr = new WrapPanel(); void P(string n, Action co, bool gl) { var q = Przycisk(n, 15, () => { ZdejmijKarte(); co(); }, gl); q.Height = 42; q.Margin = new Thickness(0, 0, 8, 0); pr.Children.Add(q); } P(tak, a, true); P(nie, b, false); var s = new StackPanel(); s.Children.Add(ti); s.Children.Add(op); s.Children.Add(pr); Grid.SetColumn(s, 1); g.Children.Add(s);
            var ruch = new TranslateTransform(0, 30); kartaP = new Border { Width = 400, CornerRadius = new CornerRadius(30), Background = Kolo.TloDymka, BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Padding = new Thickness(22, 18, 18, 18), Child = g, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(24, 0, 0, Pasek.Wys + 16), RenderTransform = ruch, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = 0.4 } };
            System.Windows.Automation.AutomationProperties.SetName(kartaP, t + ". " + o); Grid.SetRowSpan(kartaP, 3); ((Grid)Content).Children.Add(kartaP); ruch.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(30, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); kartaP.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
        }
    }
}
