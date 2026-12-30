using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 💾 wybory użytkownika (osobno dla każdego konta Windows): co gdzie mieszka, co jest w środku. Pliki i skróty na dysku zostają nietknięte.
    // tło i kula w środku na drugim i dalszych pulpitach; pierwszy ma swoje w samym układzie
    sealed class WygladPulpitu { public int Tlo { get; set; } public string TloPlik { get; set; } = ""; public int Kula { get; set; } }

    sealed class Uklad
    {
        public Dictionary<string, string> Miejsca { get; set; } = new Dictionary<string, string>();   // rzecz -> krąg wybrany ręcznie
        public List<string> Przypiete { get; set; } = new List<string>();   // położone w środku przez użytkownika (idą pierwsze)
        public Dictionary<string, int> Stoi { get; set; } = new Dictionary<string, int>();   // przypięte w środku: rzecz -> które miejsce zajmuje zawsze
        public List<string> Zdjete { get; set; } = new List<string>();      // są na pulpicie Windows, ale użytkownik zdjął je ze środka
        public Dictionary<string, string> Nazwy { get; set; } = new Dictionary<string, string>();   // krąg -> nazwa nadana przez użytkownika; własne kręgi mają identyfikator „w:…”
        public List<string> Kolejnosc { get; set; } = new List<string>();
        public List<string> Ukryte { get; set; } = new List<string>();
        public List<string> Usuniete { get; set; } = new List<string>();   // rzeczy zdjęte z list i ze środka; plik zostaje na dysku, szukanie nadal je znajduje
        public int Sort { get; set; }
        public int Wielkosc { get; set; } = 1;   // 0 małe, 1 średnie, 2 duże
        public int Powitanie { get; set; }   // 0 planety, 1 wschód, 2 dźwięk, 3 bez
        public int Podklad { get; set; } = VelivoOrbit.Podklad.NaStart;   // dźwięk w tle w pętli: 0 bez, 7 plik użytkownika, reszta nasze
        public bool TonGra { get; set; }   // ton do relaksu pod muzyką, na życzenie
        public int TonTla { get; set; } = 7;   // który: 1-6 zwykłe, 7 i 8 binauralne; na start theta (właściciel 2026-12-24: „standardowo binauralny, prawdziwy relaks”)
        public int TonGlos { get; set; } = 2;
        public string PodkladPlik { get; set; } = "";
        public int[] PodkladGrane { get; set; } = new int[0];   // co już zagrało w losowej kolejce
        public bool PodkladLosowo { get; set; } = true;   // nasze dźwięki same się zmieniają co kilkanaście minut
        public int PodkladGlos { get; set; } = 2;
        public int Male { get; set; } = 1;   // małe planety na liniach orbit: 0 wyłączone, 1 bardzo powoli (właściciel 2026-12-24: „jak najwolniej”), 2 spokojnie, 3 żywiej
        public int RuchKuli { get; set; } = 4;   // wielkie środkowe kule: 0 bez ruchu, 1 wędrujące światło, 2 zorza, 3 oddech światła, 4 zagięcie czasoprzestrzeni (właściciel 2026-12-24: domyślnie)
        public int KoloWidac { get; set; } = 100;   // jak mocno widać okrąg centralny, 10-100 %; napisy i ikony zawsze pełne
        public int Kula { get; set; }   // wygląd okręgu centralnego: 0 zwykła kula, dalej KulaCentralna.Nazwy
        public bool PelnyObrot { get; set; }   // kula z sercem: false = wahadło, true = dookoła
        public int ObrotKuli { get; set; } = 1;   // 0 wyłączony, 1 bardzo powoli, 2 spokojnie, 3 żywiej
        public int Skok { get; set; } = Tunel.Krotki;   // tunel przy otwieraniu: numer z Tunel.Nazwy
        public int RuchTla { get; set; } = 3;   // 0 bez, 1 obraca się, 2 płynie, 3 losowo
        public int TempoTla { get; set; } = 1;   // żywa mgławica: 0 bardzo powoli, 1 powoli, 2 szybciej
        public string TloPlik { get; set; } = "";   // własny obraz albo film jako tło
        public int RuchDuzych { get; set; }   // 0 bez, 1 unoszenie, 2 powolna orbita, 3 oddech światła
        public int Tempo { get; set; }   // powolna orbita: 0 bardzo powoli, 1 spokojnie, 2 żywiej
        public bool TonStoi { get; set; }   // ton zatrzymany razem z muzyką; wybór tonu zostaje
        public bool KursorNagrania { get; set; } = true;   // czy na filmie widać kursor
        public int DzwiekNagrania { get; set; }   // 0 = z komputera, 1 = z komputera i mikrofonu, 2 = bez
        public int KlikLewy { get; set; } = 1;   // dźwięk kliknięcia: numer z Dzwiek.Kliki, 0 = bez dźwięku
        public int KlikPrawy { get; set; } = 1;
        public bool PodkladStoi { get; set; }   // muzyka zatrzymana jednym kliknięciem; wybór dźwięku zostaje
        public bool RuchStoi { get; set; }   // wszystkie ruchy Kosmosu zatrzymane jednym kliknięciem; wybrane efekty zostają
        public bool StartWTle { get; set; }   // start z Windows: false = od razu Orbit, true = pulpit Windows z kulą, Orbit gotowy w tle
        public double? KulaX { get; set; }   // gdzie na pulpicie Windows stoi kula powrotu; puste = prawy dolny róg
        public double? KulaY { get; set; }
        public Dictionary<string, MiejsceOkna> MaleMiejsca { get; set; } = new Dictionary<string, MiejsceOkna>();   // małe okna ustawione i powiększone po swojemu, osobno każdy róg
        public Dictionary<string, string> Wyglady { get; set; } = new Dictionary<string, string>();   // wygląd planety albo księżyca: numer (0 = zwykła kula) albo ścieżka własnego obrazu
        public string DobraneDla { get; set; } = "";   // komputer, dla którego Orbit już zaproponował ustawienia; * = nie pytaj
        public bool Ciekawostki { get; set; } = true;   // w dymku planety, czarnej dziury i na brzegu Słońca
        public int Filmy { get; set; }   // filmy w kulach: 0 płynne, 1 - 15 klatek na sekundę, 2 bez ruchu
        public int Powiadomienia { get; set; }   // nowe powiadomienia programów pokazuje: 0 Orbit, 1 Windows
        public bool NadWszystkim { get; set; } = true;   // meldunki i powiadomienia także nad filmem i programem na pełnym ekranie
        public bool Skupienie { get; set; } = true;   // gra, film albo program na pełnym ekranie: żadnych meldunków ani dźwięków, wszystko czeka pod dzwonkiem (właściciel 2026-12-29); wyjątek: Glucose Monitor
        public bool NiePrzeszkadzaj { get; set; }   // powiadomienia programów tylko na liście pod dzwonkiem
        public bool Ostrzezenia { get; set; } = true;   // mało miejsca, bateria, internet, zawieszony program, podłączony dysk
        public bool Nowosci { get; set; } = true;   // „Zdjęcie dnia” i nowości o planetach z internetu
        public bool NazwyPlanet { get; set; } = true;   // nazwa grafiki po łuku pod planetą
        public bool ObrazkiRealne { get; set; }   // obrazki na planetach: false rysunkowe, true realistyczne
        public List<string> ObokUlubione { get; set; } = new List<string>();   // ulubione foldery w zarządcy plików
        public bool UkrytePliki { get; set; }   // widać ukryte i systemowe pliki i foldery
        public string ObokL { get; set; }   // zarządca plików: ostatni folder po lewej i po prawej; puste = Miejsca
        public string ObokP { get; set; }
        public int ObokSort { get; set; }   // układ listy w lewej kuli: 0 nazwa, 1 najnowsze, 2 największe, 3 rodzaj, 4 najstarsze, 5 najmniejsze
        public int? ObokSortP { get; set; }   // w prawej; brak = jak w lewej
        public int Kokpit { get; set; }   // 0 = bez, 1 = burty statku, 2 = osobne wskaźniki, 3 = lekkie szyny
        public bool KokpitBezRuchu { get; set; }   // true = liczby raz na sekundę, bez ruchu. Nowa nazwa (2026-12-24): dawny wybór „spokojny” był łatwy do włączenia przez pomyłkę, więc po aktualizacji każdy kokpit żyje
        public bool Usypia { get; set; } = true;   // menu Start, widżety, telefon, Copilot i Teams wolniej w tle, gdy działa Orbit
        public bool KokpitPlanety { get; set; } = true;   // kokpit także na planetach i w folderach, o ile rzeczy mają tam dość miejsca
        public bool? Lampki { get; set; }   // mały kokpit w Sterach; puste = razem z kokpitem
        public double KokpitSzer { get; set; } = 226;   // szerokość burty
        internal static readonly string[] LampkiNaStart = { "ram", "gpu" };   // te są schowane, dopóki ktoś ich nie wybierze
        public List<string> LampkiUkryte { get; set; }   // schowane lampki na pasku; własny wybór, niezależny od kokpitu (właściciel 2026-12-25)
        public List<string> KokpitUkryte { get; set; } = new List<string>();   // „kokpit:wskaźnik”, każdy kokpit ma swój wybór
        public Dictionary<string, MiejsceWskaznika> KokpitMiejsca { get; set; } = new Dictionary<string, MiejsceWskaznika>();   // „kokpit:wskaźnik” ustawione po swojemu
        public bool RogiWszedzie { get; set; } = true;   // małe okna w rogach także na planetach i nad innymi programami (właściciel 2026-12-25)
        public bool Pad { get; set; }   // kontroler do gier steruje Orbitem - tylko na wyraźne życzenie
        public bool PadPowrot { get; set; } = true;   // przytrzymane Widok i Menu wracają z programu
        public bool ChorNaStart { get; set; }   // dawny domyślny Płynący synth raz ustępuje Dalekiemu chórowi (właściciel 2026-12-27); wybrany później zostaje
        public bool NoweDomyslne { get; set; }   // zapisane przed zmianą domyślnych (Płynący synth, najwolniejsze tempo) przechodzi na nowe raz
        public List<string> Historia { get; set; } = new List<string>();   // ostatnie miejsca, najnowsze pierwsze: m: planeta, f: folder|nazwa, k: kosz, t: w tle, o: ustawienia
        public int Tlo { get; set; }   // tło kosmosu: 0 barwy Velivo, 1-5 obrazy
        public int Kursor { get; set; } = 1;   // własna strzałka nad oknami Orbita: numer z KursorOrbita.Nazwy
        public int KursorWielkosc { get; set; } = 1;   // obu strzałek: 0 mała, 1 średnia, 2 duża
        public int KursorWindows { get; set; } = 1;   // osobny wybór strzałki nad Windows i programami, dopóki Orbit działa (właściciel 2026-12-24)
        public int Efekt { get; set; } = VelivoOrbit.Efekt.Iskra;   // co dzieje się dookoła planety pod kursorem
        public int Zminimalizowane { get; set; }   // 0 satelity, 1 stacja kosmiczna, 2 między planetami
        public int Duzo { get; set; } = 2;   // gdy rzeczy jest dużo: 0 planety liter, 1 karuzela, 2 najczęstsze i lista A–Z
        public Dictionary<string, int> Uklady { get; set; } = new Dictionary<string, int>();   // układ wybrany osobno dla planety (m:), folderu (f:) albo grupy pulpitu (p:)
        public int SortDuzo { get; set; } = 2;   // sortowanie w tych widokach, domyślnie nazwa
        public int Foldery { get; set; }   // wygląd folderów: 0 teczka na orbicie, 1 planeta w teczce, 2 kula-teczka
        public int Dziura { get; set; } = 1;   // kosz jako czarna dziura: 0 nie, 1 na orbicie i w Sterach, 2 tylko na orbicie, 3 tylko w Sterach
        public double? DziuraX { get; set; } public double? DziuraY { get; set; }   // własne miejsce na orbicie (część pola); puste = najluźniejsze
        public int Kosz { get; set; } = WygladFolderow.ZOrbity;   // wygląd kosza: 0 czarna dziura, 1 kosz na orbicie, 2 kosz z czarną dziurą, 3 czarna dziura z orbity (domyślna od 2026-12-27)
        public bool KoszZOrbity { get; set; }   // wcześniejszy zapis przeszedł już raz na nowy domyślny kosz; późniejszy wybór zostaje
        public int Dzwieki { get; set; } = 2;   // 0 wyłączone, 1 cicho, 2 średnio, 3 głośno
        public Dictionary<string, string> FolderySkrotow { get; set; } = new Dictionary<string, string>();   // folder ze skrótami -> planeta, na której leżą jego programy
        public Dictionary<string, string> Wlasne { get; set; } = new Dictionary<string, string>();   // własne skróty: ścieżka pliku albo folderu -> nazwa; oryginał zostaje tam, gdzie leży
        public List<string> Skroty { get; set; } = new List<string>();   // programy dołożone do „Moich skrótów”; zostają też w swoim miejscu
        public Dictionary<string, List<string>> Kolka { get; set; } = new Dictionary<string, List<string>>();   // własne kółka w „Moich skrótach” („s:…” -> co w nim leży); rzecz może być w kilku i zostaje też w swoim miejscu
        public Dictionary<string, string> Nazwane { get; set; } = new Dictionary<string, string>();   // program -> nazwa, którą wpisał użytkownik; sam napis, plik się nie zmienia
        public Dictionary<string, string> Dawne { get; set; } = new Dictionary<string, string>();   // program przejęty przez skrót -> jego identyfikator, gdy tego skrótu zabraknie
        public List<string> KolejKolek { get; set; } = new List<string>();
        public List<string> NaGlownym { get; set; } = new List<string>();   // księżyce, które krążą też na głównym ekranie
        internal static bool Kolko(string m) => m != null && m.StartsWith("s:", StringComparison.Ordinal);
        internal bool WKolku(Rzecz r) => Kolka.Values.Any(k => k.Contains(r.Id));
        internal bool WSkrotach(Rzecz r) => Skroty.Contains(r.Id) || Miejsce(r) == "skroty" || WKolku(r);
        // co widać po wejściu w miejsce; rzecz włożona do kółka nie leży już luzem w „Moich skrótach”
        internal bool Lezy(Rzecz r, string m) => !Usuniete.Contains(r.Id) && (m == "programy" ? r.Program : m == "skroty" ? WSkrotach(r) && !WKolku(r) : Kolko(m) ? Kolka.TryGetValue(m, out var k) && k.Contains(r.Id) : Miejsce(r) == m);
        internal string NoweKolko(string nazwa) { int i = 1; while (Nazwy.ContainsKey("s:" + i)) i++; var m = "s:" + i; Nazwy[m] = nazwa; Kolka[m] = new List<string>(); KolejKolek.Add(m); return m; }
        internal void DoKolka(Rzecz r, string m) { if (!Kolka[m].Contains(r.Id)) Kolka[m].Add(r.Id); Skroty.Remove(r.Id); }
        internal void ZKolka(Rzecz r, string m) { Kolka[m].Remove(r.Id); if (!WSkrotach(r)) Skroty.Add(r.Id); }   // wraca luzem do „Moich skrótów”
        internal void ZUlubionych(Rzecz r) { foreach (var k in Kolka.Values) k.Remove(r.Id); Skroty.Remove(r.Id); BezOkienka.Remove(r.Id); if (Miejsca.TryGetValue(r.Id, out var m) && m == "skroty") Miejsca.Remove(r.Id); }
        internal void UsunKolko(string m, IEnumerable<Rzecz> l) { foreach (var r in l.Where(r => Kolka[m].Contains(r.Id)).ToList()) ZKolka(r, m); Kolka.Remove(m); KolejKolek.Remove(m); NaGlownym.Remove(m); Kolejnosc.Remove(m); Nazwy.Remove(m); Uklady.Remove("m:" + m); }
        public bool Pomoc { get; set; } = true;   // krąg pomocy po kilku kliknięciach w puste miejsce
        public int Powrot { get; set; } = 2;   // po włączeniu komputera: 0 nic, 1 pyta, 2 programy wracają same (właściciel 2026-12-23: „jak było przed restartem”)
        public bool Wczoraj { get; set; } = true;   // po włączeniu komputera proponuje otworzyć to, co było ostatnio
        public List<string> Pulpity { get; set; } = new List<string>();   // nazwy pulpitów; pusto = jest jeden
        // miejsce na widżety (MiejsceWidzetow.cs): wygląd, położenie jako część wolnego miejsca i wielkość, kolejność po nazwach okien
        public int WidzetyWyglad { get; set; } public double[] WidzetyPole { get; set; } = new double[0]; public List<string> WidzetyKolej { get; set; } = new List<string>(); public bool WidzetyZwiniete { get; set; }
        // każdy pulpit ma swoje tło i swoją kulę (właściciel 2026-12-30: „dwa różne tła w pulpitach”, „i różne kule też”, „niech pamięta po restarcie”). „Tu” znaczy: na pulpicie, na którym się teraz jest
        public List<WygladPulpitu> InnePulpity { get; set; } = new List<WygladPulpitu>(); internal int Strona; WygladPulpitu Inny(int p) => p > 0 && p <= InnePulpity.Count ? InnePulpity[p - 1] : null;
        internal (int nr, string plik) TloPulpitu(int p) => Inny(p) is WygladPulpitu i ? (i.Tlo, i.TloPlik) : (Tlo, TloPlik);
        internal int TloTu { get => Inny(Strona)?.Tlo ?? Tlo; set { if (Inny(Strona) is WygladPulpitu i) i.Tlo = value; else Tlo = value; } }
        internal string TloPlikTu { get => Inny(Strona)?.TloPlik ?? TloPlik; set { if (Inny(Strona) is WygladPulpitu i) i.TloPlik = value; else TloPlik = value; } }
        internal int KulaTu { get => Inny(Strona)?.Kula ?? Kula; set { if (Inny(Strona) is WygladPulpitu i) i.Kula = value; else Kula = value; } }
        // tyle wyglądów, ile pulpitów; nowy pulpit zaczyna od tego, co widać teraz
        internal void WyrownajPulpity() { int ile = Math.Max(0, Pulpity.Count - 1); if (InnePulpity.Count > ile) InnePulpity.RemoveRange(ile, InnePulpity.Count - ile); while (InnePulpity.Count < ile) InnePulpity.Add(new WygladPulpitu { Tlo = TloTu, TloPlik = TloPlikTu, Kula = KulaTu }); }
        internal void BezPulpitu(int p) { if (p > InnePulpity.Count) return; if (p == 0) { if (InnePulpity.Count == 0) return; var i = InnePulpity[0]; Tlo = i.Tlo; TloPlik = i.TloPlik; Kula = i.Kula; p = 1; } InnePulpity.RemoveAt(p - 1); }
        // własny obraz usunięty z Orbita znika ze wszystkich pulpitów
        internal void BezTla(string plik)
        {
            if (WlasnePliki.TenSam(TloPlik, plik)) { TloPlik = ""; if (Tlo == TloKosmosu.Wlasne) Tlo = 0; } foreach (var i in InnePulpity.Where(i => WlasnePliki.TenSam(i.TloPlik, plik))) { i.TloPlik = ""; if (i.Tlo == TloKosmosu.Wlasne) i.Tlo = 0; }
        }
        public List<string> Listwa { get; set; }   // ulubione na listwie pod programem; null = jeszcze nie ułożone (pierwszy odczyt bierze przypięte na pasku zadań)
        public string Zestaw { get; set; } = "";   // ostatnio wczytany albo zapisany zestaw własnych ustawień
        public Dictionary<string, string> SteryGrupy { get; set; }   // program w Sterach -> „!” na wierzchu, „*” pozostałe albo planeta; czego tu nie ma, układa się samo
        public List<string> Narzedzia { get; set; }   // podstawowe narzędzia w oprawie: gotowe albo „r:” program lub plik; puste = nasze osiem
        public int SortOkienka { get; set; }   // ulubione w okienku z narzędziami: 0 ostatnio używane, 1 A–Z, 2 własna kolejność z „Organizuj”
        public List<string> BezOkienka { get; set; } = new List<string>();   // ulubione zdjęte z okienka z narzędziami; na księżycach leżą dalej (właściciel 2026-12-29)
        public List<string> KolejUlubionych { get; set; } = new List<string>();   // własna kolejność ulubionych pod gwiazdką
        public List<string> KolejSterow { get; set; } = new List<string>();   // własna kolejność w Sterach
        public Dictionary<string, VelivoOrbit.Rogi.Wiedza> Rogi { get; set; } = new Dictionary<string, VelivoOrbit.Rogi.Wiedza>();   // program (plik) -> ile wolno go zaokrąglić
        internal VelivoOrbit.Rogi.Wiedza Rog(string prog) { prog = prog.ToLowerInvariant(); if (!Rogi.TryGetValue(prog, out var w)) { w = new VelivoOrbit.Rogi.Wiedza(); if (prog != "") Rogi[prog] = w; } return w; }
        public bool Jasny { get; set; } = true;   // podstawowy wygląd jest jasny (właściciel 2026-12-23)
        public List<string> RuchMimo { get; set; } = new List<string>();   // co się rusza mimo zatrzymania reszty (Animacje.cs)
        public List<string> RuchBez { get; set; } = new List<string>();   // co stoi, choć reszta się rusza
        public bool RuchNowy { get; set; }   // zapis ma już jeden wyłącznik; dawne „BezAnimacji” i „KokpitBezRuchu” są w nim tylko do przeniesienia
        public bool BezAnimacji { get; set; }
        public bool NarratorSkrotem { get; set; }   // Ctrl + Windows + Enter włącza Narratora Windows; domyślnie nie
        public bool ZnaPowrot { get; set; }   // choć raz wrócił z programu listwą
        public bool Poznane { get; set; }   // podpowiedzi na start już pokazane
        public bool SteryNapisy { get; set; }   // napisy przy głównych przyciskach w Sterach; nowa osoba ma je, dopóki Orbit ją prowadzi
        public int Rady { get; set; } = 1;   // podpowiedzi: 0 bez, 1 rzadko (w każdym miejscu, aż do „Rozumiem”), 2 zawsze (po każdym uruchomieniu od nowa, też do „Rozumiem”); właściciel 2026-12-29
        public bool Prowadz { get; set; }   // przewodnik w nowych miejscach (Przewodnik.cs); włącza się po pierwszych krokach nowego użytkownika
        public List<string> Zna { get; set; } = new List<string>();   // miejsca, które przewodnik już opisał
        public int LadWidok { get; set; }   // Ładownia: 0 duże kafle, 1 małe, 2 lista
        public int UkladOkien { get; set; } = 1;   // okno „Zwykłe okna”: numer z RozkladGrupy.Uklady
        public Dictionary<string, int> UkladyGrup { get; set; }   // grupa Sterów -> jak leżą w niej programy (RozkladGrupy); brak = w rzędach
        public int ProgramyKolej { get; set; } = 2;   // zarządca programów: 0 nazwa A-Z, 1 najnowsze, 2 największe
        public Dictionary<string, string> GrupyProgramow { get; set; }   // program -> grupa wybrana przez użytkownika
        public bool ProgramyWSterach { get; set; }
        public int RuchKolej { get; set; }   // Ruch w sieci, aplikacje: 0 najwięcej, 1 teraz działające, 2 nazwa A-Z
        public int TarczaKolej { get; set; }   // Tarcza: 0 nazwa A-Z, 1 ostatnio dodane
        public bool OknaElipsy { get; set; } = true;   // wygląd okien: nowy (elipsa, srebrna obwódka) albo dotychczasowy (prostokąt, zielona linia) - właściciel 2026-12-28
        public bool FolderyPlanety { get; set; }   // foldery jako planety zamiast Ładowni
        public bool JedenEkran { get; set; }   // drugi ekran nieużywany: wszystkie okna są na głównym
        public bool DrugiZwykly { get; set; }   // drugi ekran zostaje zwykłym Windowsem
        public bool ZwykleOkna { get; set; }   // programy w zwykłych oknach Windows (bez naszej przestrzeni)
        public Dictionary<string, double> CzasyOtwierania { get; set; } = new Dictionary<string, double>();   // program (plik) -> ile sekund zwykle się otwiera
        public Dictionary<string, double[]> OknaTunelu { get; set; } = new Dictionary<string, double[]>();   // program (plik) -> gdzie jest jego okno razem z ramką (część ekranu)
        public List<string> WOknie { get; set; } = new List<string>();   // programy (pliki) ustawione przez użytkownika w oknie: tak się też otwierają
        public bool Statystyki { get; set; } = true; public bool StatystykiRazy { get; set; } public int StatystykiOkres { get; set; } = 1;   // „Moje statystyki”: czy zbierać, kolejność (od najdłużej albo najczęściej) i okres (dziś, 7 dni, 30 dni, cały czas)
        public List<ZestawProgramow> Zestawy { get; set; } = new List<ZestawProgramow>();   // programy otwierane jednym kliknięciem, każdy na swoim miejscu
        public Dictionary<string, double[]> MiejscaOkien { get; set; } = new Dictionary<string, double[]>();   // program (plik) -> gdzie stoi jego przesunięte okno (część wolnego pola); brak = środek
        public bool WokolPlanety { get; set; }   // wokół programu w swojej wielkości: false tło, true planety
        public List<string> Wolne { get; set; } = new List<string>();   // programy (plik), którym użytkownik zostawił zwykłe okno

        public List<string> NowePliki { get; set; } = new List<string>(); public List<string> NoweUkryte { get; set; } = new List<string>();   // co Orbit ostatnio spakował, rozpakował i skopiował („jak|kiedy|plik”) i czego użytkownik nie chce widzieć w „Nowych plikach”

        internal static string Plik = Path.Combine(Dziennik.Folder, "uklad.json");

        internal static Uklad Wczytaj()
        {
            if (!File.Exists(Plik)) return new Uklad { NoweDomyslne = true, KoszZOrbity = true, ChorNaStart = true };
            try { var u = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Uklad>(BezPustych(File.ReadAllText(Plik, Encoding.UTF8))); if (u != null) { u = Popraw(u); if (!u.ChorNaStart) { u.ChorNaStart = true; if (u.Podklad == VelivoOrbit.Podklad.Synth) u.Podklad = VelivoOrbit.Podklad.NaStart; } return u; } }
            catch (Exception ex) { Dziennik.Blad(ex, "uklad.json"); try { File.Copy(Plik, Plik + ".zly", true); } catch (IOException) { } }
            return new Uklad { NoweDomyslne = true, ChorNaStart = true };
        }
        // brakujące listy i liczby spoza zakresu
        internal static Uklad Popraw(Uklad u)
        {
            u.Nazwane = u.Nazwane ?? new Dictionary<string, string>(); u.FolderySkrotow = u.FolderySkrotow ?? new Dictionary<string, string>(); u.RuchMimo = u.RuchMimo ?? new List<string>(); u.RuchBez = u.RuchBez ?? new List<string>(); if (!u.RuchNowy) { u.RuchNowy = true; u.RuchStoi |= u.BezAnimacji; if (u.RuchStoi && !u.KokpitBezRuchu) u.RuchMimo.Add("kokpit"); else if (!u.RuchStoi && u.KokpitBezRuchu) u.RuchBez.Add("kokpit"); u.BezAnimacji = u.KokpitBezRuchu = false; }
            if (!u.NoweDomyslne) Przejdz(u); if (!u.KoszZOrbity) { u.KoszZOrbity = true; u.Kosz = WygladFolderow.ZOrbity; } u.RuchKuli = Math.Max(0, Math.Min(4, u.RuchKuli)); u.Dziura = Math.Max(0, Math.Min(3, u.Dziura)); u.Filmy = Math.Max(0, Math.Min(2, u.Filmy)); u.Skok = Math.Max(0, Math.Min(Tunel.Nazwy.Length - 1, u.Skok)); u.Kula = Math.Max(0, Math.Min(KulaCentralna.Nazwy.Length - 1, u.Kula)); u.ObrotKuli = Math.Max(0, Math.Min(3, u.ObrotKuli)); u.KoloWidac = Math.Max(10, Math.Min(100, u.KoloWidac)); u.RuchTla = Math.Max(0, Math.Min(3, u.RuchTla)); u.TloPlik = u.TloPlik ?? ""; u.WOknie = u.WOknie ?? new List<string>(); u.OknaTunelu = u.OknaTunelu ?? new Dictionary<string, double[]>(); u.MiejscaOkien = (u.MiejscaOkien ?? new Dictionary<string, double[]>()).Where(x => (x.Value?.Length == 2 || x.Value?.Length == 4) && x.Value.All(y => y >= 0 && y <= 1)).ToDictionary(x => x.Key, x => x.Value); u.KolejUlubionych = u.KolejUlubionych ?? new List<string>(); u.KolejSterow = u.KolejSterow ?? new List<string>(); u.TempoTla = Math.Max(0, Math.Min(2, u.TempoTla)); u.KursorWindows = Math.Max(0, Math.Min(KursorOrbita.Nazwy.Length - 1, u.KursorWindows)); u.Pulpity = u.Pulpity ?? new List<string>(); u.Dawne = u.Dawne ?? new Dictionary<string, string>(); u.Kolka = u.Kolka ?? new Dictionary<string, List<string>>(); u.KolejKolek = u.KolejKolek ?? new List<string>(); u.Miejsca = u.Miejsca ?? new Dictionary<string, string>(); u.Przypiete = u.Przypiete ?? new List<string>(); u.Zdjete = u.Zdjete ?? new List<string>(); u.Uklady = u.Uklady ?? new Dictionary<string, int>(); u.Rady = Math.Max(0, Math.Min(2, u.Rady)); u.SortOkienka = Math.Max(0, Math.Min(2, u.SortOkienka)); u.BezOkienka = u.BezOkienka ?? new List<string>(); u.Duzo = Math.Max(0, Math.Min(5, u.Duzo)); u.Podklad = Math.Max(0, Math.Min(VelivoOrbit.Podklad.Nazwy.Length - 1, u.Podklad)); u.PodkladGlos = Math.Max(1, Math.Min(3, u.PodkladGlos)); if (u.Lampki == null && u.Kokpit > 0) u.Lampki = true; if (u.LampkiUkryte == null) u.LampkiUkryte = LampkiNaStart.Concat(u.Kokpit == 0 || u.KokpitUkryte == null ? new List<string>() : u.KokpitUkryte.Where(x => x.StartsWith(u.Kokpit + ":", StringComparison.Ordinal)).Select(x => x.Substring(x.IndexOf(':') + 1))).Distinct().ToList(); u.TonTla = Math.Max(1, Math.Min(VelivoOrbit.Podklad.Tony.Length - 1, u.TonTla)); u.TonGlos = Math.Max(1, Math.Min(3, u.TonGlos)); u.RuchDuzych = Math.Max(0, Math.Min(3, u.RuchDuzych)); u.Male = Math.Max(0, Math.Min(3, u.Male)); u.Tempo = Math.Max(0, Math.Min(2, u.Tempo)); u.Powrot = !u.Wczoraj ? 0 : Math.Max(1, Math.Min(2, u.Powrot)); u.Historia = u.Historia ?? new List<string>(); u.Tlo = Math.Max(0, Math.Min(TloKosmosu.Nazwy.Length - 1, u.Tlo)); u.InnePulpity = (u.InnePulpity ?? new List<WygladPulpitu>()).Where(i => i != null).ToList(); foreach (var i in u.InnePulpity) { i.Tlo = Math.Max(0, Math.Min(TloKosmosu.Nazwy.Length - 1, i.Tlo)); i.Kula = Math.Max(0, Math.Min(KulaCentralna.Nazwy.Length - 1, i.Kula)); i.TloPlik = i.TloPlik ?? ""; } u.Kursor = Math.Max(0, Math.Min(KursorOrbita.Nazwy.Length - 1, u.Kursor)); u.Stoi = u.Stoi ?? new Dictionary<string, int>(); u.Nazwy = u.Nazwy ?? new Dictionary<string, string>(); u.Kolejnosc = u.Kolejnosc ?? new List<string>(); u.Ukryte = u.Ukryte ?? new List<string>(); u.Usuniete = u.Usuniete ?? new List<string>(); u.NaGlownym = u.NaGlownym ?? new List<string>(); u.Wolne = u.Wolne ?? new List<string>(); u.Skroty = u.Skroty ?? new List<string>(); u.Wlasne = u.Wlasne ?? new Dictionary<string, string>(); u.Rogi = u.Rogi ?? new Dictionary<string, VelivoOrbit.Rogi.Wiedza>(); u.Powitanie = Math.Max(0, Math.Min(3, u.Powitanie)); u.Dzwieki = Math.Max(0, Math.Min(3, u.Dzwieki)); u.Efekt = Math.Max(0, Math.Min(3, u.Efekt)); u.Zminimalizowane = Math.Max(0, Math.Min(2, u.Zminimalizowane)); u.WyrownajPulpity(); u.WidzetyWyglad = Math.Max(0, Math.Min(3, u.WidzetyWyglad)); u.WidzetyKolej = u.WidzetyKolej ?? new List<string>(); u.CzasyOtwierania = u.CzasyOtwierania ?? new Dictionary<string, double>(); if (u.WidzetyPole?.Length != 4 || u.WidzetyPole.Any(x => double.IsNaN(x) || double.IsInfinity(x)) || u.WidzetyPole[2] < 60 || u.WidzetyPole[3] < 40) { u.WidzetyPole = new double[0]; u.WidzetyWyglad = 0; } return u;
        }
        // zapis sprzed zmiany domyślnych: stary „Ruch” był jednym wyborem dla małych i dużych planet
        static void Przejdz(Uklad u)
        {
            u.NoweDomyslne = true; u.PodkladLosowo = true; u.KursorWindows = u.Kursor; if (u.Podklad == VelivoOrbit.Podklad.Bez) u.Podklad = VelivoOrbit.Podklad.NaStart; if (u.Tempo == 1) u.Tempo = 0;
            if (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(Plik, Encoding.UTF8)).TryGetValue("Ruch", out var r) && r is int ruch) { u.Male = ruch == 0 ? 0 : 1; u.RuchDuzych = Math.Max(0, Math.Min(3, ruch - 1)); }
        }
        // plik albo folder zmienił nazwę lub miejsce na dysku: zostaje na swojej planecie, księżycu i w ulubionych, a razem z folderem wszystko, co w nim leży
        internal void Przemianuj(string stara, string nowa)
        {
            string N(string k) { if (k == null || !k.StartsWith(stara, StringComparison.OrdinalIgnoreCase) || k.Length > stara.Length && k[stara.Length] != '\\') return k; var n = nowa + k.Substring(stara.Length); return k == k.ToLowerInvariant() ? n.ToLowerInvariant() : n; }
            void L(List<string> l) { for (int i = 0; i < l.Count; i++) l[i] = N(l[i]); }
            void D<T>(Dictionary<string, T> d) { foreach (var k in d.Keys.Where(k => N(k) != k).ToList()) { var v = d[k]; d.Remove(k); d[N(k)] = v; } }
            foreach (var p in typeof(Uklad).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) switch (p.GetValue(this)) { case List<string> l: L(l); break; case Dictionary<string, string> d: D(d); break; case Dictionary<string, int> d: D(d); break; case Dictionary<string, List<string>> d: D(d); foreach (var l in d.Values) L(l); break; }
            BazaProgramow.Przemianuj(N); Biblioteki.Przemianuj(N); Ogladane.Przemianuj(N); ObokL = N(ObokL); ObokP = N(ObokP); if (Wlasne.TryGetValue(nowa, out var w) && w == Path.GetFileName(stara)) Wlasne[nowa] = Path.GetFileName(nowa);
        }
        // false = nie zapisano (komunikat w oknie)
        // wpis bez nazwy programu (okno zamknięte w chwili sprawdzania) psuł odczyt całego pliku; starsze wersje Orbita mogły go zapisać
        internal static string BezPustych(string t) => !t.Contains("\"\":") ? t : System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(t, ",\"\":(\\{[^{}]*\\}|\\[[^\\[\\]]*\\])", ""), "\"\":(\\{[^{}]*\\}|\\[[^\\[\\]]*\\]),?", "");
        internal bool Zapisz()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(this), new UTF8Encoding(false));
                if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "uklad.json"); return false; }
        }

        // to, co leży na dysku, jest dokładnie tym, co w pamięci
        internal bool NaDysku() { try { return File.ReadAllText(Plik, Encoding.UTF8) == new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(this); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "uklad.json"); return false; } }

        internal static readonly string[] Stale = { "muzyka", "gry", "programy", "skroty", "kino", "praca", "rozmowy", "pliki", "internet", "dyski", "komputer" };
        internal string Nazwa(string m) => Nazwy.TryGetValue(m, out var n) ? n : Tr(m == "" ? "Programy" : m == "skroty" ? "Moje skróty" : char.ToUpperInvariant(m[0]) + m.Substring(1));
        // kręgi wokół środka: tylko te, w których coś jest (Programy, Pliki, Komputer i własne zawsze), w kolejności użytkownika
        internal List<string> Kregi(IEnumerable<Rzecz> l)
        {
            var pelne = new HashSet<string>(l.Where(r => !Usuniete.Contains(r.Id)).Select(Miejsce)); var w = Kolejnosc.Where(k => Stale.Contains(k) || Nazwy.ContainsKey(k)).Concat(Stale).Concat(Nazwy.Keys.Where(k => k.StartsWith("w:", StringComparison.Ordinal))).Concat(NaGlownym).Distinct();
            return w.Where(k => Kolko(k) ? NaGlownym.Contains(k) : !Ukryte.Contains(k) && (pelne.Contains(k) || k == "programy" || k == "skroty" || k == "pliki" || k == "dyski" || k == "komputer" || k.StartsWith("w:", StringComparison.Ordinal))).ToList();
        }
        internal string Nowy(string nazwa) { int i = 1; while (Nazwy.ContainsKey("w:" + i)) i++; Nazwy["w:" + i] = nazwa; return "w:" + i; }
        internal void UsunKrag(string k) { Nazwy.Remove(k); Uklady.Remove("m:" + k); Kolejnosc.Remove(k); Ukryte.Remove(k); foreach (var f in FolderySkrotow.Where(x => x.Value == k).Select(x => x.Key).ToList()) FolderySkrotow[f] = ""; foreach (var r in Miejsca.Where(x => x.Value == k).Select(x => x.Key).ToList()) Miejsca.Remove(r); }

        internal void Zamien(IEnumerable<Rzecz> l, string a, string b, bool glowny) { if (!glowny) { int x = KolejKolek.IndexOf(a), y = KolejKolek.IndexOf(b); if (x >= 0 && y >= 0) { KolejKolek[x] = b; KolejKolek[y] = a; } return; } var k = Kregi(l); int i = k.IndexOf(a), j = k.IndexOf(b); if (i < 0 || j < 0) return; k[i] = b; k[j] = a; Kolejnosc = k.Concat(Ukryte).ToList(); }
        internal string Miejsce(Rzecz r) => Miejsca.TryGetValue(r.Id, out var m) ? m : r.Dom;
        internal bool Srodek(Rzecz r) => !Usuniete.Contains(r.Id) && (Przypiete.Contains(r.Id) || r.Pulpit && !Zdjete.Contains(r.Id));
        internal void Poloz(Rzecz r) { Zdjete.Remove(r.Id); if (!Przypiete.Contains(r.Id)) Przypiete.Insert(0, r.Id); }   // nowe na początek - od razu je widać
        // ten sam program przyszedł z innego miejsca (doszedł albo zniknął skrót na pulpicie): zostaje tam, gdzie położył go użytkownik
        internal bool Przemianuj(List<Rzecz> l)
        {
            var sa = new HashSet<string>(l.Select(r => r.Id)); bool zmiana = false;
            foreach (var r in l) foreach (var s in r.Scalone ?? new List<string>()) if (!sa.Contains(s) && Zastap(s, r.Id)) { Dawne[r.Id] = s; zmiana = true; }
            foreach (var d in Dawne.Where(d => !sa.Contains(d.Key) && sa.Contains(d.Value)).ToList()) { Zastap(d.Key, d.Value); Dawne.Remove(d.Key); zmiana = true; }
            return zmiana;
        }
        bool Zastap(string stary, string nowy)
        {
            bool zmiana = false; foreach (var x in Kolka.Values.Concat(new[] { Skroty, Przypiete, Usuniete, Listwa ?? new List<string>() })) { int i = x.IndexOf(stary); if (i < 0) continue; zmiana = true; if (x.Contains(nowy)) x.RemoveAt(i); else x[i] = nowy; }
            if (Miejsca.TryGetValue(stary, out var m)) { zmiana = true; Miejsca.Remove(stary); if (!Miejsca.ContainsKey(nowy)) Miejsca[nowy] = m; }
            if (Nazwane.TryGetValue(stary, out var na)) { zmiana = true; Nazwane.Remove(stary); if (!Nazwane.ContainsKey(nowy)) Nazwane[nowy] = na; }
            if (Stoi.TryGetValue(stary, out var n)) { zmiana = true; Stoi.Remove(stary); if (!Stoi.ContainsKey(nowy)) Stoi[nowy] = n; } return zmiana;
        }
        internal void Zdejmij(Rzecz r) { Stoi.Remove(r.Id); Przypiete.Remove(r.Id); if (r.Pulpit && !Zdjete.Contains(r.Id)) Zdjete.Add(r.Id); }
        internal IEnumerable<Rzecz> Srodkowe(IEnumerable<Rzecz> l) => l.Where(Srodek).OrderBy(r => { int i = Przypiete.IndexOf(r.Id); return i < 0 ? int.MaxValue : i; }).ThenByDescending(r => r.Ile).ThenByDescending(r => r.Ostatnio);
        // co widać w środku: przypięte zawsze na swoich miejscach, reszta po kolei w wolnych; „Pokaż więcej” (od) przewija tylko resztę
        internal List<Rzecz> NaSrodku(IEnumerable<Rzecz> l, int na, int od)
        {
            var s = Srodkowe(l).ToList(); var w = new Rzecz[Math.Min(na, s.Count)];
            foreach (var r in s.Where(r => Stoi.ContainsKey(r.Id)).OrderBy(r => Stoi[r.Id]).ToList())
            {
                int i = Math.Max(0, Math.Min(Stoi[r.Id], w.Length - 1)); while (i >= 0 && w[i] != null) i--; if (i < 0) i = Array.IndexOf(w, null); if (i < 0) break; w[i] = r; s.Remove(r);   // mniejsze okno ma mniej miejsc - najbliższe wolne
            }
            for (int i = 0, k = 0; i < w.Length; i++) if (w[i] == null) w[i] = s[(od + k++) % s.Count]; return w.ToList();
        }
        internal int Ruchome(IEnumerable<Rzecz> l) => Srodkowe(l).Count(r => !Stoi.ContainsKey(r.Id));
        // zamiana na tym, co widać: dokładnie te dwie rzeczy, przypięte pamiętają nowe miejsce
        internal void ZamienWidoczne(List<Rzecz> widac, Rzecz a, Rzecz b)
        {
            var k = widac.Select(r => r.Id).ToList(); int i = k.IndexOf(a.Id), j = k.IndexOf(b.Id); if (i < 0 || j < 0) return; k[i] = b.Id; k[j] = a.Id;
            foreach (var x in new[] { i, j }) if (Stoi.ContainsKey(k[x])) Stoi[k[x]] = x; Przypiete = k.Concat(Przypiete.Where(x => !k.Contains(x))).ToList();
        }
    }
}
