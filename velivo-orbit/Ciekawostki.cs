using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔭 ciekawostki po najechaniu na planetę, czarną dziurę i brzeg Słońca (właściciel 2026-12-27). Wybiera wygląd planety, a nie to, co na niej leży; nasze wymyślone światy opowiadają o prawdziwych planetach przy innych gwiazdach
    static class Ciekawostki
    {
        const string Nasze = "_";
        internal static readonly Dictionary<string, string[]> O = new Dictionary<string, string[]>
        {
            ["Księżyc"] = new[]
            {
                "Księżyc co roku oddala się od Ziemi o prawie 4 centymetry",
                "Ślady butów astronautów wciąż tam są, bo na Księżycu nie ma wiatru ani deszczu",
                "Zawsze widzimy tę samą stronę Księżyca",
                "Na Księżycu ważysz sześć razy mniej niż na Ziemi",
                "Niebo na Księżycu jest czarne nawet w dzień",
                "Po Księżycu chodziło dotąd dwanaście osób",
            },
            ["Mars"] = new[]
            {
                "Na Marsie stoi Olympus Mons, wulkan ponad dwa razy wyższy od Mount Everestu",
                "Zachód słońca na Marsie jest niebieski",
                "Mars jest czerwony, bo jego skały po prostu rdzewieją",
                "Doba na Marsie trwa tylko 40 minut dłużej niż na Ziemi",
                "Mars ma dwa małe księżyce: Fobosa i Deimosa",
                "Rok na Marsie trwa prawie dwa ziemskie lata",
            },
            ["Ziemia"] = new[]
            {
                "Ziemia pędzi wokół Słońca z prędkością około 30 kilometrów na sekundę",
                "Woda pokrywa około 70 procent Ziemi",
                "W środku Ziemi jest prawie tak gorąco jak na powierzchni Słońca",
                "Ziemia to jedyne znane nam miejsce, w którym jest życie",
                "Ziemia nie jest idealną kulą, jest trochę spłaszczona na biegunach",
                "Ziemia ma około 4,5 miliarda lat",
            },
            ["Jowisz"] = new[]
            {
                "W Jowiszu zmieściłoby się ponad tysiąc Ziem",
                "Wielka Czerwona Plama to burza większa od Ziemi, obserwowana od ponad 150 lat",
                "Doba na Jowiszu trwa niecałe 10 godzin, najkrócej ze wszystkich planet",
                "Jowisz nie ma twardej powierzchni, na której dałoby się stanąć",
                "Cztery największe księżyce Jowisza widać przez zwykłą lornetkę",
                "Pod lodem Europy, księżyca Jowisza, prawdopodobnie kryje się ocean",
            },
            ["Wenus"] = new[]
            {
                "Wenus obraca się tak wolno, że jeden obrót trwa dłużej niż jej rok",
                "Wenus jest najgorętszą planetą: około 460 stopni przez całą dobę",
                "Wenus obraca się w drugą stronę, więc Słońce wschodzi tam na zachodzie",
                "Chmury na Wenus są z kwasu siarkowego",
                "Wenus to najjaśniejsza planeta na naszym niebie",
                "Ciśnienie na Wenus jest takie jak na Ziemi 900 metrów pod wodą",
            },
            ["Neptun"] = new[]
            {
                "Na Neptunie wieją najszybsze wiatry w Układzie Słonecznym, około 2000 km/h",
                "Neptuna najpierw obliczono na papierze, a dopiero potem zobaczono przez teleskop",
                "Rok na Neptunie trwa 165 ziemskich lat",
                "Neptuna odwiedziła dotąd tylko jedna sonda: Voyager 2 w 1989 roku",
                "Światło ze Słońca leci do Neptuna ponad 4 godziny",
                "Tryton, księżyc Neptuna, ma gejzery azotu",
            },
            ["Saturn"] = new[]
            {
                "Saturn jest tak lekki, że unosiłby się na wodzie",
                "Pierścienie Saturna są z lodu i skał, a grube są zwykle na kilkadziesiąt metrów",
                "Saturn ma prawie 300 znanych księżyców, najwięcej ze wszystkich planet",
                "Na biegunie Saturna wiruje burza w kształcie sześciokąta",
                "Na Tytanie, księżycu Saturna, są jeziora z płynnego metanu",
                "Pierścienie Saturna powoli znikają: opadają na planetę jak deszcz",
            },
            ["Lawowa"] = new[]
            {
                "Takie światy istnieją: na planecie 55 Cancri e prawdopodobnie jest ocean lawy",
                "Na planecie K2-141b może padać deszcz ze skał",
                "Młoda Ziemia też była kiedyś kulą roztopionych skał",
                "Najwięcej czynnych wulkanów w Układzie Słonecznym ma Io, księżyc Jowisza",
            },
            ["Lodowa"] = new[]
            {
                "Ziemia też bywała prawie cała pokryta lodem, ponad 600 milionów lat temu",
                "Na planecie OGLE-2005-BLG-390Lb jest około 220 stopni mrozu",
                "Enceladus, księżyc Saturna, wyrzuca wodę w kosmos przez pęknięcia w lodzie",
                "Pod lodem zamarzniętych księżyców może być ciepły ocean",
            },
            ["Fioletowa"] = new[]
            {
                "Według jednej z hipotez pierwsze życie na Ziemi było fioletowe, a nie zielone",
                "Kolor planety zależy od tego, jakie światło pochłania jej atmosfera",
                "Planeta GJ 504 b świeci prawdopodobnie na różowo",
                "Pod innym słońcem rośliny mogłyby mieć zupełnie inny kolor niż u nas",
            },
            ["_"] = new[]
            {
                "Tę planetę wymyśliliśmy w Velivo Labs",
                "Znamy już kilka tysięcy planet krążących wokół innych gwiazd",
                "Niektóre planety nie mają swojej gwiazdy i wędrują przez kosmos samotnie",
                "Na planecie HD 189733 b może padać deszcz ze szkła",
                "Planeta TrES-2b jest ciemniejsza od węgla",
                "Są planety z dwoma słońcami na niebie, na przykład Kepler-16b",
            },
            ["Słońce"] = new[]
            {
                "W Słońcu zmieściłoby się ponad milion Ziem",
                "Światło ze Słońca leci do Ziemi około 8 minut",
                "Powierzchnia Słońca ma około 5500 stopni, a jego środek 15 milionów",
                "Korona Słońca jest setki razy gorętsza niż jego powierzchnia",
                "Słońce to ponad 99 procent masy całego Układu Słonecznego",
                "Co sekundę Słońce staje się lżejsze o około 4 miliony ton: zamienia je w światło",
                "Paliwa wystarczy Słońcu jeszcze na około 5 miliardów lat",
                "Zorzę polarną powoduje wiatr wiejący od Słońca",
            },
            ["Czarna dziura"] = new[]
            {
                "Z czarnej dziury nie ucieknie nawet światło",
                "W środku naszej galaktyki jest czarna dziura cięższa niż 4 miliony Słońc",
                "Pierwsze zdjęcie czarnej dziury pokazano w 2019 roku",
                "Blisko czarnej dziury czas płynie wolniej",
                "Żeby Ziemia stała się czarną dziurą, trzeba by ją ścisnąć do wielkości orzecha",
                "Czarne dziury nie wciągają wszystkiego: z daleka przyciągają jak zwykła gwiazda",
                "Jasny pierścień to rozgrzany gaz, który krąży tuż przed wpadnięciem do środka",
                "Gdy zderzają się dwie czarne dziury, drży cała przestrzeń, także u nas",
            },
            ["Wszechświat"] = new[]
            {
                "Wszechświat ma około 13,8 miliarda lat",
                "Wszystko, co widać, to tylko około 5 procent Wszechświata",
                "Droga Mleczna ma około 100 tysięcy lat świetlnych szerokości i ponad 100 miliardów gwiazd",
                "Światło z galaktyki Andromedy leci do nas około 2,5 miliona lat",
                "Około trzech czwartych gwiazd w naszej galaktyce to czerwone karły, mniejsze od Słońca",
                "Łyżeczka materii z gwiazdy neutronowej ważyłaby około miliarda ton",
                "Mgławica Krab to ślad po wybuchu gwiazdy, który ludzie widzieli w 1054 roku",
                "W środku Mgławicy Krab jest gwiazda, która obraca się 30 razy na sekundę",
                "Znamy już ponad 6 tysięcy planet poza Układem Słonecznym",
                "Voyager 1 to najdalszy przedmiot zrobiony przez człowieka. Leci już między gwiazdami",
                "W zderzeniu dwóch gwiazd neutronowych powstało złoto. Zobaczono to w 2017 roku",
                "Uran krąży wokół Słońca przechylony na bok, jakby się toczył",
                "Na stacji kosmicznej Słońce wschodzi i zachodzi 16 razy na dobę",
                "W próbkach z asteroidy Bennu jest 14 z 20 aminokwasów, z których zbudowane jest życie",
                "W 2022 roku sonda DART celowo uderzyła w planetoidę i zmieniła jej drogę",
            },
        };
        internal static string Temat(string swiat) => swiat == null ? null : O.ContainsKey(swiat) ? swiat : Nasze;
        // gotowy tekst w wybranym języku; ta sama kolejka co w oknie świata
        internal static string Nastepna(string swiat) => BazaWiedzy.Fakty(Temat(swiat)).Nastepna().Tekst;
        // zwykle = to, co dymek mówił dotąd (null, gdy nic); ciekawostki losują się przy każdym otwarciu
        internal static ToolTip Dymek(FrameworkElement przy, string swiat, string zwykle)
        {
            var d = Listwa.Dymek(""); var sp = new StackPanel { MaxWidth = 330 }; d.Content = sp; ToolTipService.SetInitialShowDelay(przy, 700); ToolTipService.SetShowDuration(przy, 60000);
            d.Opened += (s, e) =>
            {
                sp.Children.Clear(); void T(string x, double pt, FontWeight g, Brush b, double gora) { var t = Kolo.T(x, pt, g, b); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Left; t.HorizontalAlignment = HorizontalAlignment.Left; t.Margin = new Thickness(0, gora, 0, 0); sp.Children.Add(t); }
                T(Tr(swiat), 17, FontWeights.Bold, Kolo.Mieta, 0); for (int i = 0; i < 2; i++) T(Nastepna(swiat), 14, FontWeights.Normal, Kolo.Napis, 5); if (zwykle != null) T(zwykle, 12.5, FontWeights.Normal, Kolo.Szary, 8);
            };
            return d;
        }
    }

    sealed partial class Okno
    {
        // świat = to, jak planeta wygląda; zwykła kula i własny obraz nie mają ciekawostek
        string SwiatMiejsca(string m) => U.Ciekawostki && int.TryParse(WygladMiejsca(m), out int i) && i > 0 && i < WygladPlanet.Nazwy.Length ? WygladPlanet.Nazwy[i] : null;
        // brzeg Słońca: tylko pas przy krawędzi, żeby dymek nie zasłaniał rzeczy w środku
        void BrzegSlonca(Point c, double d)
        {
            if (!U.Ciekawostki || U.KulaTu != KulaCentralna.Slonce) return; var b = new Ellipse { Width = d, Height = d, Stroke = Brushes.Transparent, StrokeThickness = d * 0.055 }; DymekSwiata.Podepnij(this, b, "Słońce", null, true);
            b.MouseLeftButtonUp += (s, e) => { if (wziete != null && !e.Handled) { e.Handled = true; Poloz("", null); } }; Canvas.SetLeft(b, c.X - d / 2); Canvas.SetTop(b, c.Y - d / 2); pole.Children.Add(b);
        }
    }
}
