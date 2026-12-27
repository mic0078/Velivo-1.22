using System.Collections.Generic;

namespace VelivoOrbit
{
    // 📚 zdjęcia, liczby i opisy światów z okna „Więcej o planecie” (właściciel 2026-12-27). Wszystko wbudowane, działa bez internetu; zdjęcia i ich licencje: dokumentacja/zdjecia-orbit.md
    sealed class Swiat
    {
        internal readonly string Podtytul; internal readonly (string plik, string opis, string autor)[] Zdjecia; internal readonly (string nazwa, string ile, string porownanie)[] Liczby; internal readonly string[] Opis;
        Swiat(string p, (string, string, string)[] z, (string, string, string)[] l, string[] o) { Podtytul = p; Zdjecia = z; Liczby = l; Opis = o; }
        internal static readonly string[] Kolej = { "Słońce", "Wenus", "Ziemia", "Księżyc", "Mars", "Jowisz", "Saturn", "Neptun", "Czarna dziura", "Wszechświat" };
        internal static readonly Dictionary<string, Swiat> O = new Dictionary<string, Swiat>
        {
            ["Słońce"] = new Swiat("nasza gwiazda",
                new[] { ("sl1", "Wybuch na brzegu Słońca", "NASA/SDO"), ("sl2", "Rozbłysk w ultrafiolecie", "NASA/SDO"), ("sl3", "Gorąca korona", "NASA/GSFC/SDO"), ("sl4", "Zaćmienie widziane zza Księżyca, Artemis II", "NASA") },
                new[] { ("Średnica", "1,39 mln km", "109 razy Ziemia"), ("Od Ziemi", "150 mln km", "światło leci 8 minut"), ("Powierzchnia", "5500 °C", "topi każdy metal"), ("Środek", "15 mln °C", "tu powstaje światło"), ("Obrót", "około 25 dni", "przy biegunach wolniej"), ("Wiek", "4,6 mld lat", "mniej więcej połowa życia") },
                new[] { "Słońce świeci, bo w jego środku wodór łączy się w hel. Ta energia przebija się na powierzchnię przez tysiące lat, a potem w 8 minut dolatuje do nas.", "Ciemne plamy to miejsca trochę chłodniejsze od otoczenia. Raz jest ich więcej, raz mniej, w rytmie około 11 lat.", "Wiele zdjęć Słońca robi się w ultrafiolecie, którego oko nie widzi, więc kolory są umowne. Nigdy nie patrz na Słońce bez specjalnych okularów." }),
            ["Wenus"] = new Swiat("najgorętsza planeta",
                new[] { ("we1", "Chmury Wenus, sonda Mariner 10", "NASA/JPL-Caltech"), ("we2", "Powierzchnia pod chmurami, obraz z radaru", "NASA/JPL"), ("we3", "Wulkan Maat Mons, widok z danych radaru", "NASA/JPL"), ("we4", "Wenus przechodzi przed Słońcem, 2012 rok", "NASA/GSFC/SDO") },
                new[] { ("Średnica", "12 104 km", "prawie jak Ziemia"), ("Od Słońca", "108 mln km", "bliżej niż Ziemia"), ("Temperatura", "około 460 °C", "topi ołów"), ("Obrót", "243 dni", "w drugą stronę niż Ziemia"), ("Rok", "225 dni", "krótszy niż jeden obrót"), ("Księżyce", "brak", "tak samo jak Merkury") },
                new[] { "Gęste powietrze zatrzymuje ciepło jak szklarnia. Dlatego Wenus jest gorętsza niż Merkury, choć ten krąży bliżej Słońca.", "Przez chmury nie widać powierzchni. Mapę zrobiła radarem sonda Magellan, więc pomarańczowe kolory na takich obrazach są umowne.", "Radzieckie sondy Wenera wylądowały tam i przysłały zdjęcia. Najwytrwalsza działała w tym upale około dwóch godzin." }),
            ["Ziemia"] = new Swiat("nasz dom",
                new[] { ("zi1", "Ziemia z odległości półtora miliona kilometrów", "NASA"), ("zi2", "Księżyc przelatuje przed Ziemią", "NASA/NOAA"), ("zi3", "Światła miast wzdłuż Nilu", "NASA"), ("zi4", "Zorza widziana ze stacji kosmicznej", "NASA") },
                new[] { ("Średnica", "12 756 km", "na równiku"), ("Od Słońca", "150 mln km", "światło leci 8 minut"), ("Temperatura", "średnio 15 °C", "w sam raz na wodę"), ("Doba", "24 godziny", "sam obrót: 23 godz. 56 min"), ("Rok", "365 i ćwierć dnia", "stąd rok przestępny"), ("Księżyce", "jeden", "nasz Księżyc") },
                new[] { "To jedyne znane nam miejsce, w którym jest życie, i jedyna planeta z oceanami płynnej wody na powierzchni.", "Pole magnetyczne osłania nas przed wiatrem wiejącym od Słońca. Część jego cząstek spływa ku biegunom i tam świecą zorze.", "Lądy wciąż się przesuwają, o kilka centymetrów na rok, mniej więcej tak szybko, jak rosną paznokcie." }),
            ["Księżyc"] = new Swiat("jedyny księżyc Ziemi",
                new[] { ("ks1", "Pełnia widziana z Apollo 11", "NASA"), ("ks2", "Druga strona, której z Ziemi nie widać", "NASA/Goddard/Arizona State University"), ("ks3", "Ziemia chowa się za Księżycem, Artemis II", "NASA"), ("ks4", "Ślad buta astronauty, 1969 rok", "NASA") },
                new[] { ("Średnica", "3475 km", "cztery razy mniej niż Ziemia"), ("Od Ziemi", "384 400 km", "zmieściłoby się tam 30 Ziem"), ("Temperatura", "od −133 do 121 °C", "noc i dzień przy równiku"), ("Dzień z nocą", "29 i pół dnia", "od pełni do pełni"), ("Obieg", "27 dni", "wokół Ziemi"), ("Byli tam", "12 osób", "w latach 1969–1972") },
                new[] { "Księżyc powstał około 4,5 miliarda lat temu, najpewniej po zderzeniu młodej Ziemi z planetą wielkości Marsa.", "Ciemne plamy nazywa się morzami, ale to równiny zastygłej lawy. Kratery wybiły spadające skały.", "Jego przyciąganie porusza oceanami i daje przypływy i odpływy. W kwietniu 2026 roku obleciała go załoga Artemis II." }),
            ["Mars"] = new Swiat("Czerwona Planeta",
                new[] { ("ma1", "Mars w całości, teleskop Hubble’a", "NASA, ESA, Hubble Heritage Team (STScI/AURA)"), ("ma2", "Łazik Curiosity robi sobie zdjęcie", "NASA/JPL-Caltech/MSSS"), ("ma3", "Niebieski zachód słońca", "NASA/JPL-Caltech/MSSS/Texas A&M Univ."), ("ma4", "Wielki kanion Valles Marineris", "NASA/JPL/USGS") },
                new[] { ("Średnica", "6779 km", "około połowy Ziemi"), ("Od Słońca", "228 mln km", "półtora raza dalej niż Ziemia"), ("Temperatura", "średnio −65 °C", "latem w dzień bywa 20 °C"), ("Doba", "24 godz. 40 min", "prawie jak u nas"), ("Rok", "687 dni", "prawie dwa ziemskie lata"), ("Księżyce", "dwa", "Fobos i Deimos") },
                new[] { "Mars to zimna pustynia z bardzo rzadkim powietrzem, głównie z dwutlenku węgla. Kolor daje mu rdza w pyle i skałach.", "Miliardy lat temu płynęły tam rzeki i były jeziora. Dziś woda została głównie jako lód na biegunach i pod ziemią.", "Od 2012 roku pracuje tam łazik Curiosity, najdłużej ze wszystkich, a od 2021 Perseverance. Wulkan Olympus Mons ma około 22 kilometrów wysokości." }),
            ["Jowisz"] = new Swiat("największa planeta Układu Słonecznego",
                new[] { ("jo1", "Zorza na biegunie, teleskop Hubble’a", "NASA, ESA, J. Nichols (University of Leicester)"), ("jo2", "Jowisz z bliska, sonda Cassini", "NASA/JPL/Space Science Institute"), ("jo3", "Wielka Czerwona Plama, Voyager 1", "NASA/JPL"), ("jo4", "Księżyce Io i Europa na tle Jowisza", "NASA/JPL") },
                new[] { ("Średnica", "139 822 km", "11 razy Ziemia"), ("Od Słońca", "778 mln km", "5 razy dalej niż Ziemia"), ("Temperatura", "około −110 °C", "przy ciśnieniu jak na Ziemi"), ("Doba", "9 godz. 56 min", "najkrótsza ze wszystkich"), ("Rok", "prawie 12 lat", "tyle trwa jedno okrążenie"), ("Księżyce", "115", "cztery widać przez lornetkę") },
                new[] { "Jowisz to kula gazu, głównie wodoru i helu. Nie ma twardej powierzchni, więc nie dałoby się na nim stanąć. Kolorowe pasy to chmury, które wiatr rozciąga dookoła planety.", "Wielka Czerwona Plama to burza większa od Ziemi. Ludzie obserwują ją od ponad 150 lat i widać, że powoli się zmniejsza.", "Od 2016 roku krąży wokół niego sonda Juno. To ona pierwsza pokazała z bliska bieguny pełne wirujących burz." }),
            ["Saturn"] = new Swiat("planeta z pierścieniami",
                new[] { ("sa1", "Saturn z pierścieniami, sonda Cassini", "NASA/JPL-Caltech/Space Science Institute"), ("sa2", "Saturn zasłania Słońce", "NASA/JPL-Caltech/SSI"), ("sa3", "Sześciokątna burza na biegunie", "NASA/JPL-Caltech/Space Science Institute/Hampton University"), ("sa4", "Enceladus wyrzuca wodę w kosmos", "NASA/JPL/Space Science Institute") },
                new[] { ("Średnica", "116 460 km", "9 razy Ziemia"), ("Od Słońca", "1,4 mld km", "prawie 10 razy dalej niż Ziemia"), ("Temperatura", "około −140 °C", "przy ciśnieniu jak na Ziemi"), ("Doba", "około 10 i pół godziny", "tylko Jowisz ma krótszą"), ("Rok", "ponad 29 lat", "tyle trwa jedno okrążenie"), ("Księżyce", "293", "najwięcej ze wszystkich planet") },
                new[] { "Główne pierścienie mają około 280 tysięcy kilometrów szerokości, a grubość zwykle kilkudziesięciu metrów. To niezliczone kawałki lodu, od pyłków po bryły wielkie jak dom.", "Sonda Cassini krążyła tam od 2004 do 2017 roku. Na koniec wleciała w chmury Saturna i do ostatniej chwili wysyłała pomiary.", "Enceladus, mały lodowy księżyc, wyrzuca parę wodną z oceanu ukrytego pod lodem. To jedno z miejsc, w których szuka się warunków do życia." }),
            ["Neptun"] = new Swiat("najdalsza planeta",
                new[] { ("ne1", "Neptun, sonda Voyager 2", "NASA/JPL"), ("ne2", "Wielka Ciemna Plama, burza z 1989 roku", "NASA/JPL"), ("ne3", "Tryton, największy księżyc", "NASA/JPL"), ("ne4", "Neptun nad Trytonem, obraz złożony ze zdjęć", "NASA/JPL/USGS") },
                new[] { ("Średnica", "49 244 km", "prawie cztery Ziemie"), ("Od Słońca", "4,5 mld km", "30 razy dalej niż Ziemia"), ("Temperatura", "około −200 °C", "przy ciśnieniu jak na Ziemi"), ("Doba", "około 16 godzin", "krótsza niż na Ziemi"), ("Rok", "165 lat", "od odkrycia minął dopiero jeden"), ("Księżyce", "16", "największy to Tryton") },
                new[] { "Neptun to lodowy olbrzym. Pod chmurami ma gęstą, gorącą mieszaninę wody, metanu i amoniaku.", "Naprawdę jest bledszy, zielononiebieski. Na dawnych zdjęciach z Voyagera kolor wzmocniono, żeby było widać chmury.", "Ciemnej plamy z 1989 roku już nie ma. Gdy pięć lat później spojrzał tam teleskop Hubble’a, zdążyła zniknąć." }),
            ["Czarna dziura"] = new Swiat("nie ucieknie z niej nawet światło",
                new[] { ("cz1", "Pierwsze zdjęcie czarnej dziury, galaktyka M87", "EHT Collaboration, CC BY 4.0, creativecommons.org/licenses/by/4.0"), ("cz2", "Środek naszej galaktyki, tu kryje się nasza czarna dziura", "NASA/JPL-Caltech/ESA/CXC/STScI"), ("cz3", "Strumień wyrzucany z okolic czarnej dziury M87", "NASA, Hubble Heritage Team (STScI/AURA)"), ("cz4", "Galaktyka M87, w której mieszka", "NASA/JPL-Caltech/IPAC/Event Horizon Telescope Collaboration") },
                new[] { ("Masa tej z M87", "6,5 mld Słońc", "to ta z pierwszego zdjęcia"), ("Droga do M87", "55 mln lat świetlnych", "tyle leciało do nas to światło"), ("Masa naszej", "4 mln Słońc", "w środku Drogi Mlecznej"), ("Droga do naszej", "27 tys. lat świetlnych", "nic nam nie grozi"), ("Pierwsze zdjęcie", "2019 rok", "obserwacje z 2017 roku"), ("Najbliższa znana", "650 lat świetlnych", "Gaia BH21, od grudnia 2026") },
                new[] { "Czarna dziura to ogromna masa ściśnięta na bardzo małej przestrzeni. Przyciąga tak mocno, że nie wypuszcza nawet światła.", "Samej dziury nie widać. Widać rozgrzany gaz, który krąży dookoła, i ciemny cień w środku.", "Pierwsze zdjęcie czarnej dziury powstało z połączenia radioteleskopów z różnych stron świata. Razem działały jak jeden teleskop wielkości Ziemi." }),
            ["Wszechświat"] = new Swiat("wszystko, co istnieje",
                new[] { ("ws1", "Tysiące galaktyk na skrawku nieba", "NASA, ESA, H. Teplitz, M. Rafelski (IPAC/Caltech), A. Koekemoer (STScI), R. Windhorst (ASU), Z. Levay (STScI)"), ("ws2", "Galaktyka Andromedy w podczerwieni", "NASA/JPL-Caltech"), ("ws3", "Kosmiczne Klify, tu rodzą się gwiazdy", "NASA, ESA, CSA, STScI"), ("ws4", "Mgławica Krab, ślad po wybuchu gwiazdy", "NASA, ESA, J. Hester (Arizona State Univ.)") },
                new[] { ("Wiek", "13,8 mld lat", "od Wielkiego Wybuchu"), ("Droga Mleczna", "100 tys. lat świetlnych", "od brzegu do brzegu"), ("Gwiazdy w naszej galaktyce", "ponad 100 mld", "Słońce to jedna z nich"), ("Do Andromedy", "2,5 mln lat świetlnych", "to najbliższa duża galaktyka"), ("Zwykła materia", "tylko 5 procent", "resztę znamy słabo"), ("Znane planety", "ponad 6 tysięcy", "poza Układem Słonecznym") },
                new[] { "Wszechświat zaczął się około 13,8 miliarda lat temu od Wielkiego Wybuchu i od tamtej pory wciąż się powiększa.", "Gwiazdy łączą się w galaktyki. Nasza to Droga Mleczna, a takich galaktyk są miliardy.", "Im dalej patrzymy, tym dawniejsze światło widzimy. Teleskopy pokazują więc Wszechświat taki, jaki był dawno temu." }),
        };
        // co widać na każdym wbudowanym zdjęciu; pokazuje się w miejscu opisu, gdy ktoś to zdjęcie wybierze (źródło: opisy NASA, własne słowa)
        internal static readonly Dictionary<string, string> OZdjeciu = new Dictionary<string, string>
        {
            ["sl1"] = "8 września 2010 roku z brzegu Słońca wystrzelił łuk gorącego gazu, a za nim obłok cząstek poleciał w kosmos. Tym razem nie w stronę żadnej planety.",
            ["sl2"] = "Jasne miejsce po lewej to rozbłysk z 20 czerwca 2013 roku. Zaraz potem to samo miejsce wyrzuciło w kosmos ogromny obłok cząstek, który leciał w stronę Ziemi.",
            ["sl3"] = "Tak wyglądało Słońce 10 września 2025 roku. Aparat sondy SDO patrzy w ultrafiolecie, więc widać gorącą koronę, której oko nie zobaczy.",
            ["sl4"] = "6 kwietnia 2026 roku załoga Artemis II leciała za Księżycem i Słońce schowało się za jego tarczą. Zdjęcie zrobił aparat na skrzydle statku Orion. Uczeni sprawdzają, skąd wzięła się poświata dookoła.",
            ["we1"] = "Sonda Mariner 10 zrobiła to zdjęcie, odlatując od Wenus. Wygląda spokojnie, ale pod chmurami panuje upał, ogromne ciśnienie, a same chmury są z kwasu.",
            ["we2"] = "To obraz z radaru sondy Magellan. Radar przechodzi przez chmury, więc widać góry, równiny i zastygłą lawę. Kolor jest umowny.",
            ["we3"] = "To nie zwykłe zdjęcie, tylko widok obliczony przez komputer z pomiarów sondy Magellan. Właśnie na Maat Mons znaleziono ślady niedawnego wybuchu.",
            ["we4"] = "Czarna kropka na tle Słońca to Wenus, 5 czerwca 2012 roku. Takie przejścia zdarzają się parami co osiem lat, a potem trzeba czekać ponad sto. Następne będzie w 2117 roku.",
            ["zi1"] = "To jedno z pierwszych zdjęć aparatu EPIC, zrobione 6 lipca 2015 roku. Na środku jest Afryka, a u góry Europa. Satelita wisi między Ziemią a Słońcem, więc zawsze widzi stronę, na której jest dzień.",
            ["zi2"] = "Aparat EPIC złapał chwilę, gdy Księżyc przeleciał między nim a Ziemią. Widać tę stronę Księżyca, której z Ziemi nigdy nie zobaczymy.",
            ["zi3"] = "Światła pokazują, gdzie mieszkają ludzie. Dolina i delta Nilu to mniej niż 5 procent Egiptu, a żyje tam około 97 procent jego mieszkańców. Zdjęcie z 13 października 2012 roku.",
            ["zi4"] = "Zielono-czerwone światło to zorza nad Kanadą, sfotografowana 30 października 2024 roku ze stacji kosmicznej, z wysokości ponad 400 kilometrów.",
            ["ks1"] = "Załoga Apollo 11 zrobiła to zdjęcie 21 lipca 1969 roku w drodze do domu, gdy była już ponad 18 tysięcy kilometrów od Księżyca.",
            ["ks2"] = "To mapa drugiej strony Księżyca złożona ze zdjęć sondy LRO. Prawie nie ma tu ciemnych plam, za to kraterów jest mnóstwo.",
            ["ks3"] = "6 kwietnia 2026 roku załoga Artemis II zobaczyła, jak Ziemia znika za brzegiem Księżyca. Zdjęcie nawiązuje do słynnego „wschodu Ziemi” z Apollo 8 z 1968 roku.",
            ["ks4"] = "Ten ślad zostawił astronauta z Apollo 11 w lipcu 1969 roku. Zrobiono mu zbliżenie, żeby zbadać, jak zachowuje się księżycowy pył pod naciskiem.",
            ["ma1"] = "Teleskop Hubble’a zrobił ten portret 12 maja 2016 roku, gdy Mars był blisko Ziemi. Widać jasne, oszronione bieguny i chmury.",
            ["ma2"] = "Curiosity zrobił sobie zdjęcie aparatem na końcu ramienia w miejscu nazwanym Mary Anning. Wywiercił tam trzy próbki skał. Dawno temu mogły tam być dobre warunki do życia.",
            ["ma3"] = "Łazik Curiosity sfotografował ten zachód 15 kwietnia 2015 roku. Drobny pył w powietrzu przepuszcza niebieskie światło najlepiej tuż obok Słońca, dlatego tam niebo jest niebieskie.",
            ["ma4"] = "Obraz złożono ze 102 zdjęć sond Viking. Długa blizna na środku to największy kanion w Układzie Słonecznym, prawie 4 tysiące kilometrów. Kolory są trochę wzmocnione.",
            ["jo1"] = "Niebieska korona to zorza na biegunie Jowisza. Świeci w ultrafiolecie, więc nałożono ją na zwykłe zdjęcie planety.",
            ["jo2"] = "Sonda Cassini złożyła ten portret z wielu zdjęć, mijając Jowisza w drodze do Saturna. Kolory są prawdziwe.",
            ["jo3"] = "Voyager 1 zrobił to zdjęcie 25 lutego 1979 roku. Na lewo od Wielkiej Czerwonej Plamy chmury układają się w skomplikowane, zmienne fale.",
            ["jo4"] = "Voyager 1 zrobił to zdjęcie 13 lutego 1979 roku. Io jest po lewej, nad Wielką Czerwoną Plamą, a Europa po prawej.",
            ["sa1"] = "Sonda Cassini patrzyła na północną półkulę, gdy zbliżało się tam lato. Dzięki innemu kątowi światła widać też sześciokąt na biegunie.",
            ["sa2"] = "19 lipca 2013 roku Cassini wleciała w cień Saturna i sfotografowała go pod światło. Na całym obrazie jest też siedem księżyców i maleńka Ziemia.",
            ["sa3"] = "Prąd powietrza na północnym biegunie Saturna układa się w sześciokąt. Między 2013 a 2017 rokiem jego wnętrze zmieniło kolor z niebieskiego na złotawy.",
            ["sa4"] = "Cassini zrobiła to zdjęcie 27 listopada 2005 roku, patrząc pod światło. Jasne smugi to fontanny drobnego lodu z pęknięć przy południowym biegunie Enceladusa.",
            ["ne1"] = "Voyager 2 zrobił to zdjęcie niecałe 5 dni przed najbliższym przelotem, z odległości około 7 milionów kilometrów. Widać Wielką Ciemną Plamę i jasny obłok obok niej.",
            ["ne2"] = "Voyager 2 był wtedy 2,8 miliona kilometrów od planety. Białe, pierzaste chmury leżą na granicy ciemnej burzy, a jej kształt pokazuje, że wiruje.",
            ["ne3"] = "Voyager 2 sfotografował Trytona 20 sierpnia 1989 roku. Był wtedy jeszcze 5,4 miliona kilometrów od Neptuna.",
            ["ne4"] = "Tak wyglądałby Neptun z wysokości około 45 kilometrów nad Trytonem. To widok złożony przez komputer ze zdjęć Voyagera 2.",
            ["cz1"] = "To czarna dziura w galaktyce M87. Ciemne miejsce to jej cień, a pomarańczowy pierścień to rozgrzany gaz. Obraz pokazano w 2019 roku, powstał z połączonych radioteleskopów z różnych stron świata.",
            ["cz2"] = "Obraz złożono ze zdjęć trzech teleskopów: Hubble’a, Spitzera i Chandry. Czarna dziura, której nie widać, siedzi w najjaśniejszym miejscu.",
            ["cz3"] = "Z okolic czarnej dziury w galaktyce M87 wylatuje wąski strumień rozpędzonych cząstek. Sfotografował go teleskop Hubble’a.",
            ["cz4"] = "Teleskop Spitzera sfotografował galaktykę M87 w podczerwieni. W ramce widać z bliska strumień z okolic czarnej dziury i falę, którą wywołał.",
            ["ws1"] = "Prawie każda plamka to cała galaktyka. Teleskop Hubble’a zbierał światło z tego skrawka nieba w latach 2003–2012.",
            ["ws2"] = "Teleskop Spitzera pokazał Andromedę w podczerwieni. Czerwone pasma to pył, w którym rodzą się gwiazdy. Na niebie galaktyka jest szeroka jak osiem Księżyców w pełni obok siebie.",
            ["ws3"] = "Wygląda jak góry w świetle Księżyca, ale to brzeg ogromnej jamy w obłoku gazu, około 7600 lat świetlnych od nas. Teleskop Webba patrzy w podczerwieni, więc widzi gwiazdy ukryte w pyle.",
            ["ws4"] = "Teleskop Hubble’a złożył ten obraz z 24 zdjęć. To resztki gwiazdy, której wybuch ludzie widzieli na niebie w 1054 roku.",
        };
    }
}
