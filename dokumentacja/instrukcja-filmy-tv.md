# ❓ Instrukcja – Filmy i Telewizja w Velivo

*Wersja robocza. Docelowo w Velivo pod klawiszem F1 i w menu ⚙ odtwarzacza.*

---

## 0. W domu i poza domem

* **🎬 Filmy i TV przez komunikator:** w komunikatorze Velivo na Windows – prawy przycisk na kontakcie → **🎬 Wyślij Filmy i TV** (Jellyfin i listy kanałów TV, także z plików). Działa w domu i przez internet (przez pośrednika). Telefon w sieci domowej zapisuje od razu; przez internet zawsze pyta.
* **Jellyfin poza domem (telefon):** Biblioteka → ustawienia Jellyfin → **🌍 Adres poza domem (internet)**, np. `http://mojdom.ddns.net:8097`. W domu Velivo używa adresu domowego (🏠), a gdy serwer nie odpowiada w domu – pyta, czy połączyć przez internet (🌍; *Tak* albo *Zawsze*).

## 1. Pierwsze kroki

Na górnym pasku Velivo masz cztery przyciski:

| Przycisk | Co robi |
|---|---|
| 🎬 | Otwiera **bibliotekę filmów** – wszystkie Twoje filmy z opisami i okładkami. |
| ▶ | Otwiera **pusty odtwarzacz**. Przeglądarka chowa się do zasobnika i wraca, gdy zamkniesz odtwarzacz. |
| 📺 | Włącza **telewizję** – od razu ostatni oglądany kanał; przeglądarka chowa się do zasobnika. Listę kanałów otworzysz ikoną 📺 na pasku odtwarzacza albo prawym klikiem na 📺. |
| 🧹 | **Porządki i kopia bezpieczeństwa** – czyszczenie i kopia Twoich danych. |

Gdy nic nie gra, odtwarzacz pokazuje czarny ekran z logo Velivo.

**Wznawianie filmu.** Jeśli przerwałeś film, przy następnym włączeniu Velivo zapyta, czy wznowić. Możesz to zmienić w Ustawieniach → Odtwarzacz filmów: *pytaj*, *zawsze wznawiaj* albo *zawsze od początku*.

---

## 2. Pasek odtwarzacza

Pasek pojawia się, gdy ruszysz myszką, i chowa się po chwili.

**Po lewej – odtwarzanie:**
- ⏮ ⏸ ⏹ ⏭ – poprzedni, pauza/odtwarzaj, stop, następny.
- −10 s / +10 s – przewijanie, 1× – prędkość.

**W środku:**
- ☆ **Ulubione** – dodaje kanał do Ulubionych albo film do playlisty „⭐ Ulubione”. Złota gwiazdka = już jest w ulubionych.
- **Za zegarem:** przy filmie – plakat, ocena ★ i gatunek (z Jellyfin), przy telewizji – logo stacji. Klik w plakat / logo: okienko z opisem filmu albo pełnym opisem programu, który leci (i co potem).
- Pasek postępu filmu sięga aż do danych strumienia (FHD…), suwak głośności jest zielony.
- ⏱ **Koniec i odbiór** (obok wykresu sieci): film – „⏱ koniec 15:52” i ile zostało; telewizja – do której trwa audycja z programu TV. Pod spodem ● odbiór: zielony „Dobry”, pomarańczowy „Słaby” (gubi klatki), czerwony „Przerywa” (strumień staje).
- ⭐📺 / ⭐🎬 **Moje ulubione kanały / filmy** – lista z logo albo plakatem, klik odtwarza. Prawy przycisk: odtwórz, przesuń wyżej / niżej, usuń z ulubionych i sortowanie (A–Z, moja kolejność, filmy także: ostatnio oglądany).
- **Prawy przycisk na ⭐ Filmy / ⭐ Kanały:** przewijana lista wszystkich filmów albo wszystkich kanałów grupy, która leci – klik odtwarza.
- 🌙 **Wyłącznik czasowy** – zatrzymuje po 15–120 minutach, po końcu filmu albo (przy TV) po końcu programu. Możesz zaznaczyć „💻 Potem wyłącz komputer” – masz 60 sekund, żeby to anulować. W ostatnich 30 sekundach dźwięk łagodnie cichnie.
- ⧉ **Obraz w obrazie (PiP)** – drugi kanał albo film w małym okienku.
- **🎬 Filmy / 📺 TV** – szybkie przełączanie: przy telewizji przycisk „🎬 Filmy” otwiera bibliotekę filmów, przy filmie „📺 TV” – listę kanałów. Prawy przycisk na nim: 20 ostatnio oglądanych z drugiej strony (przy filmie – kanały, przy TV – filmy), jeden klik i wracasz.
- ⚙ **Obraz i dźwięk** (ikona suwaków) – pokazuje / chowa drugi rząd z podpisami: Napisy, Lektor, Dźwięk (ścieżka/język), Proporcje, Zrzut. Velivo pamięta, czy rząd jest otwarty.
- Biblioteka, 🕘 ostatnio oglądane, tryb mini, pełny ekran, głośność.
- **Pasek dopasowuje się do tego, co oglądasz:** przy filmie nie ma przycisków telewizji (nagrywanie, program TV, odśwież kanał); przy telewizji nie ma biblioteki, historii filmów i kolejki. ⭐ ulubione kanały i ⭐ ulubione filmy są w obu trybach. Przyciski, których akurat nie da się użyć (np. ⏹ zatrzymaj nagrywanie, gdy nic się nie nagrywa), są schowane zamiast szare.
- Na małym ekranie (telewizor, starszy laptop, duże skalowanie) pasek przycisków sam się zmniejsza – nic nie jest obcięte.
- Przyciski paska są w grupach z podpisem: **Odtwarzanie, Telewizja, Nagrywanie, Film, Obraz i dźwięk, Ulubione, Widok**; grupa bez przycisków w danym trybie znika. Niebieski przycisk na końcu przełącza **Filmy ↔ TV**. Dalej, za kreską, ramki **Sieć** (wykres, ↓ ↑) i **Czas i odbiór** (koniec, ile zostało, stan odbioru i jakość), potem zegar i logo stacji albo plakat.
- **↕ Wysokość paska:** 👁 (ustawienia paska) → suwak 100–160 % – wyższe przyciski, większe ikony, napisy i zegar; Velivo zapamiętuje.
- Dwuklik w plik filmu w Windows otwiera od razu sam odtwarzacz Velivo – przeglądarka nie wyskakuje (czeka zminimalizowana na pasku zadań).
- Gdy Velivo uruchamia się razem z Windows, po cichu przygotowuje telewizję (kanały, program TV) i odtwarzacz – po otwarciu wszystko działa od razu.

**Pasek postępu:**
- przy filmie – czas i przewijanie,
- przy telewizji na żywo – zamiast paska: **pogrubiona nazwa stacji │ przewijany napis z tym, co leci** (tytuł i krótki opis), po bokach godziny audycji i **● NA ŻYWO** (na żywo nie da się przewijać),
- przy archiwum – godzina w audycji i **⏪ ARCHIWUM**.

**Przy telewizji na żywo** zamiast −10 s / +10 s / 1× są przyciski powrotu po kanałach (Velivo pamięta 20 ostatnio przełączanych – także po zamknięciu telewizji i ponownym uruchomieniu; powrót nie kasuje historii):
- **↶ Poprzedni kanał** – każde kliknięcie cofa o jeden kanał, po kolei,
- **⇤ Do pierwszego** – od razu wraca do kanału, od którego zacząłeś przełączać,
- **🕘 Historia kanałów** – lista ostatnich kanałów (alfabetycznie), klik przełącza.

**Szybkie ikony z prawej:**

| Ikona | Działanie |
|---|---|
| ⏺ | Nagrywaj ten kanał (czerwona, gdy nagrywa się kanał, który oglądasz) |
| ⏹ | Zatrzymaj nagrywanie – działa z każdego kanału; przy kilku nagraniach pokaże listę |
| ⏱ | Zapas nagrywania – ile minut przed i po audycji |
| 📁 | Folder z nagraniami |
| 📺 | Kanały telewizji |
| 📅 | Pełny program TV |
| ℹ | Pasek informacji |
| 🔄 | Odśwież kanał. Gdy dźwięk sam zniknie, a obraz gra dalej, Velivo po kilku sekundach samo przywraca dźwięk („🔊 Dźwięk zniknął – przywracam…”), a w razie potrzeby odświeża kanał. Po przycięciu transmisji Velivo samo sprawdza, czy obraz i dźwięk się nie rozjechały, i wyrównuje je (najpierw bez przerwy w obrazie, w ostateczności „🔄 Wyrównuję obraz z dźwiękiem…”) |
| 🎞 | Playlisty i moja kolejka |
| ⭐📺 | Moje ulubione kanały (alfabetycznie) |
| ⭐🎬 | Moje ulubione filmy (alfabetycznie) |
| 👁 | Pasek sterowania: po ilu sekundach znika (albo zawsze widoczny) i jak bardzo przezroczysty |
| ⚟ (suwaki) | Pasek informacji: pokazywanie przy ruchu myszy, czas znikania, przezroczystość, wielkość tekstu |

Nagrania z TV są tylko w bibliotece „📺 Nagrane z TV” – nie trafiają do „Wszystkie filmy”, bo nie mają opisów ani plakatów.

Na samym końcu paska (za separatorem):
- **wykres sieci** z ostatnich 30 s – niebieska linia ↓ pobieranie (TV, filmy z innego komputera), zielona ↑ wysyłanie (film dla drugiego komputera przy wspólnym oglądaniu przez LAN) i obie prędkości,
- **godzina i data**,
- nad nimi **jakość strumienia**: np. „FHD 1920×1080 · 6,8 Mb/s · 50 kl/s”; pomarańczowe „⚠ utracone: N” = gubione klatki (przycina komputer), spadek Mb/s = przycina strumień od dostawcy. Przy filmie dochodzi kodek obrazu (np. H.264), a po najechaniu myszą – pełne dane techniczne pliku.

Nad nimi:
- **⏺ REC** – czerwona pigułka, gdy coś się nagrywa (kanał i godzina końca). Kliknij, aby zatrzymać albo przedłużyć.
- **🔌 2 / 3** (w jednej linii z „NA ŻYWO”) – ile połączeń z dostawcą teraz używasz (oglądanie, nagrania, PiP) i limit; widać tylko przy 2 i więcej połączeniach albo na limicie. Kliknij i ustaw, na ile pozwala Twój dostawca. Obok: „⏺ REC · do 15:00” przy nagrywaniu, z prawej „FHD · 6,4 Mb/s” (szczegóły w podpowiedzi, „⚠ utracone” na pomarańczowo, gdy giną klatki). Ikony paska są większe.

Gdy coś się nagrywa, u góry obrazu widać małą czerwoną kropkę: **„Trwa nagrywanie: nazwa kanału”** (także przy schowanym pasku i przy oglądaniu innego kanału).

**Skróty klawiszowe:**

| Klawisz | Działanie |
|---|---|
| Spacja | pauza / odtwarzaj |
| ← → | 10 s wstecz / do przodu |
| ↑ ↓ | głośność |
| F, dwuklik | pełny ekran |
| M | wycisz |
| I | pasek informacji |
| L | lista kanałów / filmów |
| PgUp / PgDn | poprzedni / następny kanał |
| F5 | odśwież kanał |
| G / H | przesunięcie napisów (w okienku 🗨 do 120 s w obie strony; przesunięcie ponad 10 s działa dla napisów z pliku) |
| Home | 🛋 Kanapa – duże kafelki na telewizor (też przycisk 🛋 na pasku i w menu zasobnika) |
| J / K | dźwięk wcześniej / później o 50 ms (też przyciski 🔊− / 🔊+ w grupie „Obraz i dźwięk”; zapamiętane na komputerze) |
| R | wyrównaj obraz z dźwiękiem (film: skok w to samo miejsce, TV: odświeżenie kanału; też prawy przycisk na 🔊− / 🔊+, wraca do 0 ms) |
| [ ] | prędkość |
| P / N | poprzedni / następny film |

---

## 3. Menu pod prawym przyciskiem

Kliknij prawym przyciskiem na obrazie. Menu zawiera tylko to, czego nie ma jako ikony na pasku:
- **Telewizja:** co teraz leci i co następnie, **⏮ Od początku programu** (archiwum), **⏩ Na żywo**.
- **📂 Otwórz plik…**
- **🕘 Ostatnio oglądane TV** i **🕘 Ostatnio oglądane Filmy** – po 20 ostatnich, najnowsze na górze. Kanał włączony stąd gra w swojej grupie.
- **📋 Lista kanałów / filmów**, **⏰ Zaplanuj włączenie**, napisy i lektor. Zegar na obrazie ustawiasz klikając zegar z datą na pasku.
- **⚙ Ustawienia** – przezroczystość listy, opcje połączenia, bufor kanałów, zapas nagrywania. Ustawienia paska sterowania (👁) i paska informacji (ikona z suwakami) są na końcu szybkich ikon.

Rzeczy, które są ikonami na pasku (pauza, ulubione, nagrywanie, PiP, wyłącznik czasowy itd.), nie powtarzają się w tym menu – dzięki temu jest krótkie.

---

## 4. Lista z lewej strony

Otwórz klawiszem **L** albo przesuń kursor do lewej krawędzi obrazu.

**Przy telewizji:**
- u góry wybierasz grupę (Kolejka, Ulubione, Ostatnio oglądane albo grupa z listy) – Velivo ją zapamiętuje,
- przy każdym kanale: co leci, godziny i pasek postępu audycji,
- ★ ulubiony, **zielona kropka** = kanał ma archiwum, ⏺ = kanał się nagrywa.

**Prawy przycisk na kanale:** otwórz, ulubione, nagrywaj w tle, pokaż w PiP, ✏ edytuj kanał, program TV kanału, sortowanie.

**Przy filmach:** grupy (kolejka, ostatnio oglądane, wszystkie, playlisty), prawy przycisk – otwórz albo pokaż w PiP.

---

## 5. Biblioteka filmów

- Kolumny: tytuł, rok, ocena, gatunek, długość, obejrzane, ostatnio oglądano, dodano. Kliknij nagłówek, aby sortować – Velivo zapamięta sortowanie i szerokość kolumn.
- Zaznacz kilka filmów, przeciągając myszką, i pod prawym przyciskiem wybierz: odtwórz jako kolejkę, dodaj do kolejki, dodaj do playlisty.
- **🎲 Wylosuj filmy** – gdy nie wiesz, co obejrzeć.
- **🎞 Jellyfin… → 📂 Wczytaj klucz z pliku…** – klucz API (32 znaki 0–9, a–f) z pliku .txt, bez przepisywania; gdy w pliku jest też adres serwera (http://…), a pole adresu jest puste, Velivo wpisze i jego.
- **Filmy z serwera Jellyfin na każdym komputerze:** „Pobierz / uzupełnij” albo 🔄 Odśwież dodaje do biblioteki wszystkie filmy z Jellyfin, także te, których pliku nie ma na tym komputerze (np. na CHUWI, gdy filmy leżą na NUCBOX). Taki film gra wprost z serwera Jellyfin – oryginalny plik, bez przekodowania; plakat, opis i miejsce wznowienia jak zwykle. Nie trzeba Velivo na komputerze z filmami ani wspólnej biblioteki; poza domem pod adresem z internetu (np. mojdom.ddns.net:8094).
- **Dokąd filmy z Jellyfin (🎞 Jellyfin…, na górze, można oba):** 🔒 *do biblioteki tego komputera* – działa samodzielnie, wprost z Jellyfin (np. na HP), bez Velivo na serwerze; 📚 *do wspólnej biblioteki* – widzą je inne moje komputery z Velivo. Każdy komputer i tak łączy się z Jellyfin sam.
- **Kilka serwerów Jellyfin naraz:** w 🎞 Jellyfin… wpisz adres i klucz nowego serwera – Velivo zapyta: *Tak* – zostaw oba (filmy z obu w jednej bibliotece, bez powtórek; wyłączony serwer nie psuje drugiego, film gra z serwera, z którego pochodzi), *Nie* – zastąp stary. Kolejne serwery są na liście pod kluczem (✕ Usuń). Twoje inne komputery (sparowane w synchronizacji) dostają serwer same – Velivo pyta o zgodę, odmowa jest zapamiętana.
- **Usuń z biblioteki** filmu z Jellyfin pyta: **Tak** – usuń też z serwera Jellyfin (serwer kasuje plik na stałe; potrzebny klucz API administratora), **Nie** – tylko z biblioteki Velivo (nie wróci przy 🔄 Odśwież), **Anuluj**. Ręczne **Pobierz / uzupełnij** albo **🔄 Odśwież** mówi, ile takich filmów jest na komputerze, i pyta, czy przywrócić je do biblioteki.
- Włączony film chowa bibliotekę, a po zamknięciu odtwarzacza wraca ona z tą samą listą – od razu wybierzesz następny film. Tak samo lista kanałów TV otwarta z odtwarzacza zostaje po jego zamknięciu.
- **✏ Zmień tytuł**, **🔎 Wyszukaj informacje w sieci**, **📝 Uzupełnij informacje ręcznie**.
- Opisy i okładki mogą pochodzić z Jellyfin i Filmwebu.
- **🔄 Odśwież** pobiera nowe dane z Jellyfin i dopisuje do biblioteki nowe filmy. Jeśli jakieś filmy usunięto z Jellyfin, Velivo pokaże ich listę i usunie je z biblioteki dopiero po **Tak** – pliki na dysku zostają.
- **⬇ Pobierz / uzupełnij teraz** w **🎞 Jellyfin…** też od razu dopisuje nowe filmy do biblioteki (jak 🔄 Odśwież). Filmy, których plików nie widać z tego komputera (np. dysk innego komputera z Jellyfin), Velivo wypisze jako „niedostępne tutaj” – lista jest w `jellyfin-raport.txt` w folderze danych.
- **Samo odświeżanie:** w **🎞 Jellyfin…** wybierz „co godzinę”, „co 6 godzin” albo „raz dziennie”. Nowe filmy trafiają do biblioteki same; o usuniętych Velivo przypomni dymkiem i zapyta przy 🔄 Odśwież.

---

## 6. Telewizja

- W oknie **📺 Telewizja** dodajesz listy kanałów (M3U), wybierasz grupy, szukasz kanałów, widzisz program TV.
- Program TV wczytuje się w tle – także wtedy, gdy włączysz kanał z odtwarzacza bez otwierania okna TV.
- **✏ Edytuj kanał** (prawy przycisk): własna, czytelna nazwa i ikona (z pliku albo adresu). „Przywróć oryginał” wraca do nazwy z listy. Program TV działa dalej.
- **Bufor kanałów** (klik w wykres sieci na pasku – tam też opcje połączenia): „Bez buforowania” – najmniejsze opóźnienie (przy dekodowaniu kartą graficzną obraz nie zacina – sprawdzone przez właściciela); 1 s; 3–5 s – gdy obraz się przycina.

---

## 7. Archiwum TV – oglądanie tego, co już było

Jeśli dostawca udostępnia archiwum (np. 3 dni wstecz), kanał ma **zieloną kropkę**.

- W programie kanału i w pełnym programie TV minione audycje są **zielone z ⏪**. **Dwuklik** – oglądasz z archiwum.
- **⏮ Od początku programu** – gdy audycja już trwa, a chcesz od początku.
- Z archiwum oglądasz jak film: pauza, przewijanie.
- Po końcu audycji leci następna z archiwum, a potem Velivo wraca na żywo. **⏩ Na żywo** – od razu na żywo.

Velivo sam dobiera format archiwum Twojego dostawcy i zapamiętuje, który działa.

---

## 8. Nagrywanie

- **⏺ Nagrywaj teraz** – nagrywa do końca bieżącej audycji (plus zapas).
- **Z programu TV** – prawy przycisk na audycji → Nagraj ten program.
- **⏱ Zapas nagrywania** – ile minut przed początkiem i po końcu (audycje lubią się przeciągać). Domyślnie 2 i 10 minut.
- **2 minuty przed końcem** Velivo zapyta: nagrywać dalej? (+15 / +30 / +60 minut albo zakończ o czasie).
- **Możesz oglądać inny kanał**, gdy jeden się nagrywa – to dwa osobne połączenia z dostawcą.
- Gdy wyłączysz i włączysz Velivo w trakcie zaplanowanego nagrania – nagrywanie się wznowi.
- Nagrania znajdziesz w 📁 folderze nagrań i w bibliotece filmów.

---

## 9. Obraz w obrazie (PiP)

Drugi kanał albo film w małym okienku – przy telewizji i przy filmie.

- Włącz ikoną ⧉, z menu albo „Pokaż w PiP” na liście kanałów, w oknie TV czy w bibliotece.
- Wybór: Telewizja (ostatnio oglądane, ulubione, ta grupa, wszystkie grupy) albo Filmy (ostatnio oglądane, ulubione, wszystkie, otwórz plik).
- **Klik w podgląd** – zamiana z głównym obrazem (film zapamięta miejsce).
- **Przeciągnij** – przesuniesz okienko; **ciągnij za ramkę** – zmienisz wielkość. Velivo zapamięta miejsce i wielkość.
- Pasek podglądu: **🔈/🔊** – dźwięk z podglądu albo z głównego okna; przy TV ⏮ ⏭ zmiana kanału, a za separatorem przewijany napis z tym, co leci, i godzina końca audycji; przy filmie ⏸ ⏹ i przewijanie; ✕ zamknij.

---

## 10. Wyłącznik czasowy i planowanie

- **🌙 Wyłącznik czasowy** – patrz rozdział 2.
- **⏰ Zaplanuj włączenie** – wybierz film albo kanał i godzinę, a Velivo sam go włączy.

---

## 11. Napisy i lektor

- **💬 Pobierz napisy…** – z menu pod prawym przyciskiem (na filmie albo w bibliotece). Napisy pochodzą z OpenSubtitles.com: logujesz się raz swoim kontem (hasło zapisane zaszyfrowane na tym komputerze), Velivo szuka po odcisku pliku i po nazwie, a wybrane napisy zapisuje obok filmu jako `film.pl.srt` – wczytują się same.
- **G / H** – przesuwasz napisy, gdy się spóźniają lub wyprzedzają; Velivo zapamięta to dla filmu.
- **Rozjechany dźwięk:** po przycięciu (sieć, Jellyfin) film wyrównuje się sam; ręcznie – **R** albo prawy przycisk na 🔊−/🔊+. Stałe opóźnienie głośnika (Bluetooth, soundbar) – **J / K**.
- **Lektor** czyta napisy na głos; ustawienia lektora są zapamiętywane dla każdego filmu.
- **Głosy lektora – który wybrać:**
  - **Supertonic** (ok. 400 MB) – dobry i szybki na każdym komputerze, także bez karty graficznej (np. NUCBOX). Polecany do oglądania na bieżąco.
  - **XTTS-v2** (najbardziej ludzki, próba) – pobiera się dopiero po wybraniu głosu i zgodzie: ok. 3 GB, z kartą NVIDIA ok. 6 GB. Licencja modelu: tylko użytek niekomercyjny.
  - **XTTS bez karty NVIDIA** (np. NUCBOX M5 Plus z Ryzen 7 5825U): działa, ale wolno – zdanie liczy się 1–3 razy dłużej, niż trwa (szacunek), cały film kilka godzin. Na bieżąco nie nadąży przy gęstych dialogach. Włącz **Zbuduj lektora teraz** i oglądaj po godzinie–dwóch albo zostaw film na noc; gotowe nagrania zostają w folderze filmu. W czasie budowy procesor pracuje na 100 % i zajmuje ok. 2–3 GB pamięci – może przycinać TV i serwer na tym komputerze. Grafiki AMD XTTS nie używa.
  - **XTTS z kartą NVIDIA** – szybko, nadąża na bieżąco.
- **🧹 Usuń nieużywane głosy z dysku…** (Ustawienia → Czytanie na głos) – lista pobranych głosów z rozmiarem; usuwa te, których nie używa czytanie stron ani lektor. W razie potrzeby pobiorą się ponownie.

---

## 11a. 🎚 Audio Balance i Audio Monitor (próba)

- **Gdzie:** Ustawienia → Odtwarzacz filmów → „Dźwięk – Audio Balance”, menu dźwięku w odtwarzaczu („🎚 Audio Balance włączony” – ptaszek = działa, klik = wł./wył.; „🎚 Audio Monitor i korektor…”) albo zasobnik → „🎚 Audio Monitor”.
- **Profile:** Off (bez zmian), Tylko limiter (bez wyrównywania, tylko ochrona przed hukiem, szczyty -1 dBTP), Light (lekko, naturalna dynamika), Balanced (wygodne oglądanie: dialogi wyżej, wybuchy niżej), Night (mocno wyrównane, do cichego słuchania). Przełączanie działa od razu; pierwsze włączenie w trakcie filmu – chwila ciszy (ok. 0,5 s).
- **Poziom docelowy** wybierasz sam: -14 (głośno) … -18 (zalecane do filmów) … -23 (EBU R128) / -24.
- **Jak działa:** Velivo bierze dźwięk z odtwarzacza (bez drugiego odtwarzacza), mierzy go wg ITU-R BS.1770-4 (LUFS chwilowy, 3 s, całość, True Peak), na tej podstawie powoli wyrównuje poziom, kompresor łagodzi głośne sceny, a limiter pilnuje szczytów -1 dBTP (także między próbkami). Opóźnienie przetwarzania ok. 5 ms; obraz i dźwięk są zgrywane według czasu VLC.
- **Audio Monitor:** widmo, LOW/MID/HIGH, LUFS, True Peak, wykres ORIGINAL / AUDIOBALANCE, profil, źródło, korektor 10 pasm. „⤵ Do zasobnika” albo minimalizacja chowa widżet do zasobnika (własna ikonka: klik – przywróć, prawy przycisk – menu). Ukrycie nie wyłącza Audio Balance.
- **Wygląd okna (2026-11-15):** taki sam jak w programie Velivo Audio Balance for Windows – szerokie okno, dwie kolumny: z lewej Podgląd, pod nim Ustawienia i Korektor, Bardzo ciche nagrania; z prawej Kompresor wstępny i Wtyczki VST3. Na dole karta „Velivo – film, lektor i urządzenie” (doradca lektora, pomiary filmu, urządzenie wyjścia, nauka, przyciski okna). Okno nie jest już zawsze na wierzchu.
- **Próg automatyczny kompresora (2026-11-15, ten sam mechanizm w Velivo i w programie samodzielnym):** doprowadza typowy poziom dźwięku do celu LUFS – bardzo cichy film podgłaśnia, głośny ścisza; głośniejszy materiał ściszany od razu (wynik najwyżej 8 dB ponad cel), cichsza treść podciągana po ok. 0,3 s, równy szum w pauzie nie jest podbijany. W oknie kompresora: „do celu: ±dB”.
- **Lektor przy Audio Balance for Windows (2026-11-15):** gdy program samodzielny przetwarza cały dźwięk, każdy głos lektora wychodzi 5 dB nad celem LUFS, niezależnie od filmu i głosu; suwak „Głośność lektora” to poprawka (99% = bez zmian).
- **5.1:** przy Audio Balance dźwięk jest miksowany do stereo.
- **Urządzenie wyjścia:** w widżecie i w Ustawieniach – głośniki, słuchawki, Bluetooth; odłączone urządzenie = domyślne Windows.

## 12. 🧹 Porządki i kopia bezpieczeństwa

**Czyszczenie śmieci** – zaznaczasz, co usunąć (pamięć stron, miniatury, ikony kanałów, stary program TV, dzienniki). Przy każdej pozycji widać rozmiar. Hasła, zakładki, listy kanałów i biblioteka zostają.

**Kopia bezpieczeństwa:**
- **Podstawowa** – same Twoje dane (~90 MB).
- **Pełna** – wszystko bez śmieci, także program TV, ikony, głosy lektora (~0,5 GB). Po przywróceniu nic nie trzeba pobierać.
- Ręcznie – „💾 Kopia przyrostowa teraz” (tylko zmiany od ostatniej kopii; gdy nie ma jeszcze pełnej kopii tego rodzaju, powstaje pełna) albo „💾 Pełna kopia teraz” (cała od nowa, np. przed dużą zmianą lub do przeniesienia na inny dysk) – albo automatycznie: codziennie lub raz w tygodniu. Folder najlepiej na innym dysku lub pendrive.
- **Kopie przyrostowe** (domyślnie włączone): pełna kopia co 7 dni, a pomiędzy nimi tylko zmiany – zwykle kilka MB. Przy przywracaniu wskazujesz dowolną kopię, a Velivo samo składa pełną z przyrostami. Zostaje 5 ostatnich pełnych kopii razem z ich przyrostami. Trzymaj kopie z jednego łańcucha w jednym folderze.

**Po poważnej awarii:**
1. Z pliku kopii rozpakuj folder **_Instalator** i uruchom **Velivo-instalator.exe**.
2. W Velivo kliknij **🧹 → ♻ Przywróć z kopii…** i wskaż plik kopii.
3. Velivo uruchomi się ponownie – wszystko jest jak było.

Hasła są zaszyfrowane dla Twojego konta Windows – przywracaj na tym samym koncie.

---

- Gdy otwarte jest menu, klik w obraz tylko je zamyka – film i TV grają dalej.

## 13. Gdy coś nie działa

| Problem | Co zrobić |
|---|---|
| Obraz TV się przycina | klik w wykres sieci → Bufor kanałów 3–5 s; mniej połączeń naraz; wersja HD zamiast FHD |
| Brak dźwięku | sprawdź ikonę 🔈/🔊 w PiP i ścieżkę dźwięku 🎵 |
| Archiwum nie startuje | spróbuj jeszcze raz – Velivo sprawdza kolejne formaty; przyślij vlc.log |
| Ostrzeżenie o połączeniach | kliknij 🔌 i ustaw limit swojego dostawcy |
| Okno wyboru pliku za duże | Velivo samo je dopasuje; ręcznie: Alt+Spacja → Przywróć |

**Pliki do zgłaszania problemów** (folder danych `%LOCALAPPDATA%\Programs\Velivo\Dane`):
- `vlc.log` – ostatni film lub kanał (przed wysłaniem zamień token na XXX),
- `bledy.log` – błędy programu (pojawia się tylko, gdy coś pójdzie nie tak).

## 14. Filmy i TV na telefonie (Velivo na Androida)

Menu (logo V) → grupa **Filmy i TV**: **📺 Telewizja**, **🎬 Biblioteka** (Jellyfin), **📁 Moje filmy**. Działa we wszystkich wersjach telefonu (także ze Sklepu Google Play) – Velivo nie ma żadnych kanałów, oglądasz tylko z własnej listy.

**Szybki start – ustawienia z komputera:** na komputerze prawy przycisk na karcie → 📺 Wyślij do… → **🎬 Wyślij ustawienia Filmów i TV do: 📱 telefon**. Komputer pyta, telefon też pyta przed zapisem. Przechodzą adres i klucz Jellyfin oraz listy kanałów (z programem TV) – zaszyfrowane, tylko do tego telefonu. Potem w telefonie wybierz, kto ogląda (użytkownik Jellyfin).

### 📺 Telewizja
- **Własne listy kanałów:** ⚙ → **➕ Dodaj listę kanałów** – nazwa, adres M3U (albo **plik M3U z telefonu**) i adres programu TV (EPG / XMLTV, opcjonalnie; jeśli lista ma go w nagłówku, Velivo weźmie go sam). Kilka list naraz; ⚙ → lista → Zmień / Usuń.
- **Program TV:** przy każdym kanale „Teraz: … (do 21:00)” i „Potem: …”; przytrzymaj kanał → **📅 Program TV** (najbliższe audycje z opisem). Program pobierany co 12 godzin, tylko dla kanałów z listy.
- **⭐ Ulubione:** gwiazdka przy kanale. **📋 Moje listy:** przytrzymaj kanał → Dodaj do listy / Nowa własna lista (np. „Dla mamy”).
- **☰ Pokaż:** wszystkie, ulubione, moje listy albo grupę z listy. Szukanie i sortowanie (ulubione najpierw, A–Z, kolejność z listy) – zapamiętane.
- **Oglądanie:** stuknij kanał. **Przesunięcie palcem w górę / w dół** – następny / poprzedni kanał (z widocznej listy). Velivo pamięta ostatni kanał.
- **Prywatność:** adres listy (zwykle z tokenem) i lista kanałów są zapisane w telefonie **zaszyfrowane** (Android Keystore); token nigdy nie pojawia się w komunikatach ani w logach.

### 🎬 Biblioteka (Jellyfin)
- **Bez kluczy API:** Velivo **samo znajduje serwer Jellyfin w sieci domowej**. Stuknij go, wybierz siebie z listy użytkowników i wpisz hasło – jak w aplikacji Jellyfin. (Nie widać serwera – **Wpisz adres serwera…**, np. `192.168.1.10`.) Telefon dostaje własny token – zaszyfrowany, widoczny w Jellyfin → Urządzenia (można go tam odwołać); idzie w nagłówku, nigdy w adresie.
- **☰:** Oglądane dalej / Filmy / Seriale. Plakaty, rok, czas, opis; sortowanie A–Z, najnowsze, rok (zapamiętane).
- Serial → lista odcinków → odcinek; następny odcinek włącza się sam.
- **Pełny opis filmu:** przytrzymaj film na liście – pełny opis, rok i czas trwania, a do tego **Odtwórz** albo **Odtwórz z lektorem**.
- **🗣 Lektor (jak na Windows):** w odtwarzaczu 🗨 → *Lektor: czytaj napisy na głos*. Czyta napisy filmu z Jellyfin głosem Google (gdy jest w telefonie), film na ten czas jest ściszony; przy szybkich dialogach przyspiesza, zaległe kwestie pomija. *Napisy dla lektora…* – wybór napisów (polskie najpierw). Ustawienie jest zapamiętane. **🎚 Głośność filmu i lektora** – osobno: jak głośny jest film w czasie czytania (domyślnie 35 %, 100 % = bez ściszania) i jak głośny jest lektor; zmiana słychać od razu.
- **⏱ Przesunięcie napisów:** w odtwarzaczu 🗨 → *Przesunięcie napisów* – przyciski −1 s, −0,1, +0,1, +1 s działają na żywo (film gra dalej) dla napisów na ekranie i dla lektora; napisy za późno – „−”, za wcześnie – „+”. Zapamiętane dla tego filmu, *Zeruj* wraca do 0.
- **⬇ Pobierz napisy (Jellyfin):** w odtwarzaczu 🗨 – szuka polskich (potem angielskich) napisów przez serwer Jellyfin i pobiera wybrane do filmu; potrzebna wtyczka napisów w Jellyfin (np. OpenSubtitles).
- **Miejsce w filmie** zapamiętane w telefonie i odesłane do Jellyfin – „Oglądane dalej” zgadza się też na komputerze i telewizorze.

### 📁 Moje filmy
- **＋** – wybierz filmy lub muzykę z telefonu (wiele naraz). Velivo ma dostęp **tylko do wybranych plików** (bez dostępu do całej pamięci). Przytrzymaj – usuń z listy (plik zostaje).

### 🎵 Moje utwory (YouTube)
- **Twoja lista utworów z YouTube – zapisana tylko w telefonie**, bez konta Google. Menu → Filmy i TV → **⭐ Dodaj ten utwór** (gdy gra utwór na YouTube) – wybierz **kategorię** (Pop, Rock, Disco polo, Biesiadne, Klasyczna, Jazz, Do snu, Relaks, Dla dzieci, Inne albo własna) i opcjonalnie **playlistę** (np. „Do snu mamy”). To samo przytrzymując czerwony pasek YouTube.
- Menu → **🎵 Moje utwory**: miniatury, sortowanie **A–Z / kategoriami / ostatnio dodane** (zapamiętane), ☰ – wszystkie, jedna kategoria albo jedna playlista, szukanie.
- **▶ Odtwórz wszystkie po kolei**, **🔀 losowo** albo stuknij utwór – Velivo gra po kolei z Twojej listy (także w tle i przy zgaszonym ekranie), YouTube nie wtrąca swoich propozycji.
- Przytrzymaj utwór – zmień kategorię, dodaj do playlisty / usuń z playlisty, zmień nazwę, usuń.

> **Masz już Jellyfin z kluczem API na komputerze?** Na Windows: prawy klik na 🎬 albo 📺 → „📱 Wyślij Filmy i TV do telefonu” → wybierz telefon. Listy TV z pliku na dysku też idą (ich treść, zaszyfrowana; duże listy idą osobno jak plik – telefon zapyta o zgodę i sam doda je do 📺 Telewizji). Telefon zapyta o zgodę, zapisze adres i klucz zaszyfrowane, a gdy na serwerze jest jeden użytkownik — wybierze go sam. Nic nie wpisujesz.

- **📲 Filmy i TV bez parowania (np. telefon mamy):** Na telefonie: Telewizja → ⚙ → **📲 Poproś komputer o Filmy i TV** (albo przycisk przy dodawaniu listy). Na komputerze (Velivo na Windows, w tej samej sieci, z włączoną synchronizacją LAN) wyskakuje pytanie z 6-cyfrowym kodem – właściciel klika **Tak**, telefon pokazuje ten sam kod i pyta o zapis. Przychodzą **tylko** listy kanałów TV i adres serwera Jellyfin (bez klucza – logowanie własnym użytkownikiem Jellyfin, np. „Mama”). **Hasła, zakładki i Szybki Dostęp nigdy nie idą tą drogą** – tylko po parowaniu. Wymiana jest szyfrowana jednorazowym kluczem. Uwaga: lista kanałów daje dostęp do Twojego dostawcy TV (często jedno oglądanie naraz).

### ▶ Odtwarzacz
- Stuknięcie – przyciski: pauza, przewijanie, **napisy** i **ścieżka dźwięku (lektor / język)** w ustawieniach odtwarzacza.
- **Gesty (filmy):** lewa połowa w górę / w dół – **jasność**, prawa – **głośność**, w bok – przewijanie (cała szerokość = 3 minuty).
- **Pamięta miejsce** (filmy dłuższe niż 2 min), „▶ Wznawiam od miejsca …”; obejrzany do końca – następnym razem od początku.
- **⧉ Obraz w obrazie** (także samo po wyjściu do ekranu głównego), **gra w tle** przy zgaszonym ekranie (powiadomienie z „Zatrzymaj” i „🌙 Wyłącz za 30 min”), **🌙 wyłącznik czasowy** w odtwarzaczu. Wyjęcie słuchawek – pauza.
- Dwa palce w menu i listach powiększają napisy i przyciski (jak w całym Velivo).
* **🕘 Historia** (pasek odtwarzacza, w miejscu 📌): 20 ostatnio oglądanych filmów alfabetycznie – klik odtwarza od miejsca przerwania. „📌 Zawsze na wierzchu” – pod prawym przyciskiem. **Pełny ekran** nie zasłania już biblioteki, listy kanałów ani programu TV.
* **Filmy usunięte z Jellyfin:** gdy Velivo to wykryje, pokazuje dymek z listą, który zostaje na ekranie (także po ponownym uruchomieniu), aż wybierzesz **🗑 Usuń z Velivo** albo **Zostaw**. Pliki na dysku zostają.
* **🕘 Historia – wygląd i menu:** ciemna lista z plakatem, „kiedy” i ile obejrzano; ten sam film zapisany pod kilkoma ścieżkami to jedna pozycja. Prawy przycisk: ▶ Odtwórz, ⏮ Od początku, 📂 Pokaż w folderze, 🕘 Usuń z historii oglądania, 🗑 Usuń z biblioteki (plik zostaje) oraz sortowanie: A–Z, ostatnio oglądany na górze, najstarszy na górze (także prawy przycisk na pustym miejscu listy).


## 🛋 Kanapa (telewizor)

Pełny ekran z dużymi kafelkami: **Oglądaj dalej** (ile zostało i o której koniec), **Ulubione kanały**, **Nowe w bibliotece**; zakładki Telewizja, Filmy, 🎲 Co dziś? (losowanie). Sterowanie: strzałki, Enter – oglądaj, Esc – wstecz / wyjście. Nad kafelkami opis wybranego: film – rok, ocena, gatunek, długość, ile zostało i opis; kanał – co teraz leci, do której i opis programu. Filmy: 🔍 szukanie (tytuł, aktor – wystarczy zacząć pisać), Sortuj (A–Z, Najnowsze, Ocena, Rok, Nieobejrzane), Gatunek. Telewizja: szukanie kanału albo programu, Sortuj (jak na liście, A–Z, ulubione najpierw, co leci), Grupa; w opisie co teraz leci, do której i co potem (program TV wczytuje się sam przy otwarciu Kanapy). 🎮 Kontroler (Xbox i zgodne z XInput, przewodowo albo Bluetooth): krzyżak / lewa gałka – wybór, A – oglądaj, B – wstecz, Y – szukaj, LB / RB – zakładki. Ten sam film w kilku wersjach (plik i Jellyfin) – jeden kafelek. Wybrana grupa kanałów, gatunek i sortowanie są zapamiętane. Gdy coś gra, a wracasz do Kanapy (Home / 🛋), obraz leci dalej w okienku pod zegarem; po wyjściu z Kanapy odtwarzacz wraca, jak był. Włączanie: przycisk 🛋 na pasku odtwarzacza, klawisz Home, menu zasobnika „🛋 Kanapa”.

## 🌙 Ekran i wyłącznik czasowy

Przycisk 🌙 na pasku odtwarzacza (albo prawy przycisk → „🌙 Ekran i wyłącznik czasowy”):
* **Wyłącz ekran teraz** – monitor laptopa i monitor podłączony do komputera gasną, a film i dźwięk grają dalej. Ekran wraca po ruchu myszy, klawiszu albo z Pilota („☀ Włącz ekran”).
* **Wyłącz ekran za…** – 5, 15, 30 albo 60 minut; „✖ Nie wyłączaj ekranu” anuluje.
* **Zatrzymaj odtwarzanie…** – dotychczasowy wyłącznik czasowy (po czasie, po końcu filmu/programu, opcjonalnie wyłączenie komputera).
Pilot w telefonie: ⚙ Sterowanie → „🌙 Ekran i wyłącznik” – te same czynności.

## 🧠 Audio Balance uczy się sam

W Audio Monitorze pole „🧠 Ucz się sam” (domyślnie włączone). Velivo zapamiętuje osobno dla każdego kanału TV i filmu (plik `audio-nauka.json`, do 400 źródeł; to nie jest AI, tylko zapamiętane pomiary):
1. **Poziom wyrównania** – znany kanał od razu startuje z właściwą głośnością, bez kilku sekund dochodzenia.
2. **Reklamy** – gdy kanał ma głośne skoki (ponad 6 dB), nagłe zgłośnienia są ściszane 2× szybciej.
3. **Twoje poprawki** – gdy na danym źródle podgłaśniasz albo ściszasz, jego cel przesuwa się o połowę Twojej zmiany (najwyżej ±6 dB).
Przy źródle widać, co Velivo o nim wie („🧠 Znam to źródło…”). „🧹 Zapomnij, czego się nauczyłeś” czyści pamięć.

**Lektor i Audio Balance:** film podczas czytania ściszasz sam suwakiem „Film podczas czytania” (panel lektora). Ściszenie i powrót są płynne (ok. 0,1 s), bez skoków. Doradca lektora w Audio Monitorze może zaproponować mocniejsze ściszenie – zmienia dopiero po „Zastosuj”.

## 🗣 Doradca lektora (Audio Monitor)

Lokalnie, bez chmury i bez modelu AI – pomiar sygnału i pamięć Twoich ustawień. **Sam niczego nie zmienia.**
* **Wskaźnik:** 🟢 lektor dobrze słyszalny / 🟡 częściowo zagłuszany / 🔴 zagłuszany przez film. Liczony z 10 ostatnich kwestii: lektor i film porównane w paśmie zrozumiałości mowy (1–4 kHz), z uwzględnieniem ściszenia filmu pod lektora i dialogów w filmie.
* **Propozycje** (przycisk „✔ Zastosuj” albo „Nie teraz”): gdy lektor często ginie – mocniej ściszać film podczas czytania; gdy filmu nie da się już bardziej ściszyć – podnieść głośność lektora albo wybrać wyraźniejszy głos.
* **Twoje przyzwyczajenia:** dla każdego głosu Velivo pamięta, jak ustawiasz głośność lektora i „Film podczas czytania” (`lektor-glosy.json`). Po zmianie głosu proponuje Twoje zwykłe ustawienie dla tego głosu.

## ➕ Film z innego źródła i wysyłanie na serwer

Film otwarty z dysku, Eksploratora, torrenta albo pobrany **nie trafia już sam do biblioteki**. Gra od razu, a w prawym dolnym rogu odtwarzacza pojawia się pytanie: **🔒 Moja (ten komputer)**, **📚 Wspólna**, **🗄 Na serwer…** albo **Nie**. Bez wyboru znika po 20 s (nic nie dodane). „Nie pytaj o filmy z tego folderu” – zapamiętane dla folderu. Ustawienie: ⚙ → Biblioteka → „Nowy film: pytaj / dodawaj sam (jak dawniej) / nie dodawaj”.

**🗄 Na serwer…** – wybierasz serwer (ten komputer albo komputer w sieci domowej z Velivo Serwer filmów) i jego folder (te z okna Serwera filmów, z wolnym miejscem), potem **Kopiuj** albo **Przenieś**. Serwer sam pobiera plik z tego komputera (przerwa w sieci – wznowienie od miejsca przerwania), potem przegląda foldery: opis, plakat, obsada. Postęp w małym okienku – można dalej oglądać. „Przenieś” wyrzuca oryginał do Kosza dopiero, gdy suma pliku na serwerze zgadza się z oryginałem. Oba komputery muszą mieć najnowsze Velivo.
