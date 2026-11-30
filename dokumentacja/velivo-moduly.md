# Velivo – moduły i ich możliwości (szczegółowo)

**Autor:** MichAel, z pomocą Claude · **Stan:** 2026-11-30 · **Wersje:** 1.22 (każdy program z wbudowanym .NET) i 1.23 (wspólny .NET 10, mniejsze instalatory)

Velivo to zestaw prywatnych programów na Windows i Androida, które działają razem, ale każdy da się zainstalować osobno. Wspólne zasady wszystkich modułów:

- **Sparowane = zaufane.** Moje komputery i telefony mają jeden klucz grupy, więc moduły znają się same, bez wpisywania portów i adresów.
- **Bez cudzych chmur.** Dane zostają na moich urządzeniach i moich serwerach w domu. Przez internet wszystko idzie szyfrowane.
- **Wygląd Velivo.** Tapeta (granat → fiolet → zieleń), czytelne napisy, podpowiedzi PL i EN, ikony przy zegarze.
- **Stan słowami.** Każde okno mówi, co się dzieje i dlaczego, a błąd ma przyczynę i czynność naprawczą.

---

## Spis

1. [Velivo (pełne)](#1-velivo-pełne)
2. [Velivo Przeglądarka](#2-velivo-przeglądarka)
3. [Velivo Odtwarzacz – filmy i TV](#3-velivo-odtwarzacz--filmy-i-tv)
4. [Velivo Serwer filmów](#4-velivo-serwer-filmów)
5. [Velivo Komunikator](#5-velivo-komunikator)
6. [Velivo Klawiatura](#6-velivo-klawiatura)
7. [Velivo Audio Balance + Velivo Sonic](#7-velivo-audio-balance--velivo-sonic-by-michael)
8. [Velivo Procesor](#8-velivo-procesor)
9. [Velivo Monitor](#9-velivo-monitor)
10. [Velivo Schowek](#10-velivo-schowek)
11. [Velivo Kopia](#11-velivo-kopia)
12. [Velivo Firewall](#12-velivo-firewall)
13. [Velivo Kursory](#13-velivo-kursory)
14. [Velivo Centrum](#14-velivo-centrum)
15. [Aplikacje na telefon](#15-aplikacje-na-telefon-android)
16. [Pakiety (od 1.24)](#16-pakiety-od-124)
17. [Jak moduły współpracują](#17-jak-moduły-współpracują)

---

## 1. Velivo (pełne)

Jeden program, który łączy przeglądarkę, odtwarzacz filmów i TV, komunikator z serwerem, klawiaturę i synchronizację. Moduły z pełnego Velivo są też dostępne jako osobne programy (Przeglądarka, Odtwarzacz, Klawiatura, Komunikator, Serwer).

**Co potrafi:**
- **Synchronizacja moich komputerów** – ulubione, historia, Szybki Dostęp, ustawienia, listy TV, serwery Jellyfin. W domu przez sieć lokalną, poza domem przez mój serwer; zaszyfrowane kluczem grupy.
- **Parowanie komputerów** – nowy komputer dołącza do grupy jednym potwierdzeniem; dostaje ten sam klucz.
- **Profile** – osobne dane dla różnych osób na jednym komputerze.
- **Praca w tle** – ikona przy zegarze, start z Windows, jedno uruchomienie (drugie otwiera okno pierwszego).
- **Dziennik „Poważne błędy”** – wspólny dla wszystkich programów Velivo, z przyczyną słowami.

## 2. Velivo Przeglądarka

Prywatna przeglądarka na silniku WebView2 (Edge).

**Bezpieczeństwo i prywatność**
- Blokada reklam i śledzenia; na YouTube reklamy usuwane skryptem (bez wykrywania „blokera”).
- Ostrzeżenia przed oszustwami: fałszywe sklepy, podszywanie się pod banki, podejrzane adresy.
- **Tryb bankowy** – osobne okno, sejf na dane karty (zaszyfrowany), wpisywanie danych karty w formularze płatności, także w nietypowych (Worldpay, listy wyboru miesiąca i roku). Komunikat mówi, ile pól naprawdę wpisano.
- Tryb prywatny.

**Wygoda**
- **Szybki Dostęp** – kafelki stron, wspólne z telefonem i innymi komputerami.
- **Czytanie stron głosem** – Supertonic (F1 / M1, PL i EN), Piper albo głos Windows; tempo i głośność.
- **Okienko filmu na wierzchu** – film z YouTube i innych stron w małym oknie nad wszystkimi programami: pełny ekran (F / dwuklik), przewijanie, powrót do karty w tym samym miejscu.
- **Podgląd PDF** (PDF.js), pobieranie plików, karty, historia.
- **Porządki 🧹** – czyszczenie danych przeglądania i kopia bezpieczeństwa.

## 3. Velivo Odtwarzacz – filmy i TV

Odtwarzacz na własnych kodekach (VLC). Odtwarza każdy format, niezależnie od kodeków Windows.

**Biblioteka filmów**
- Dwie niezależne biblioteki: 📚 wspólna (dla domu) i 🔒 własna.
- Plakaty, opisy, obsada, gatunki, oceny; sortowanie i szukanie.
- „Oglądaj dalej” (zapamiętane miejsce), ulubione, ostatnio oglądane.
- Dodawanie filmów z dysku, z innego źródła (pytanie w rogu odtwarzacza) albo z Jellyfin.
- Usuwanie „tylko z Velivo” albo z dysku, osobno dla każdej biblioteki.

**Jellyfin**
- Kilka serwerów naraz; każdy film pamięta, z którego serwera jest.
- Strumień albo plik z dysku; w domu i przez internet (kompresja i równoległe pobieranie plakatów).
- Zapasowy adres domowy, krótki test połączenia i przyczyna błędu słowami.

**Telewizja (IPTV)**
- Listy kanałów (M3U), grupy, ulubione, historia kanałów, sortowanie.
- Program TV (EPG): „co teraz leci”, siatka programu, opis audycji.
- Aktualizacja listy kanałów według harmonogramu (domyślnie co 3 dni), nie przy każdym otwarciu.
- Nagrywanie TV ręcznie i zaplanowane, lista nagrań.
- Token dostawcy nigdy nie trafia do dziennika.

**Napisy i lektor AI**
- Napisy z pliku i z filmu, przesuwanie, wielkość.
- **Lektor** czyta napisy głosem: Supertonic M1 / F1 (PL, EN), Piper, Windows. Kwestie liczone z wyprzedzeniem, kolejka bez pomijania i urywania, nadrabianie tempa, głośność i tempo pamiętane dla filmu, ściszanie filmu na czas kwestii.

**Kanapa** (widok na telewizor)
- Duże kafelki: Oglądaj dalej, Ulubione kanały, Nowe w bibliotece, Filmy, Telewizja.
- Opisy jak w Jellyfin, sortowanie, gatunki i grupy z listy (zapamiętane), „🎲 Co dziś”.
- Sterowanie strzałkami, pilotem albo kontrolerem (XInput); grający film w okienku obok zegara.

**Pilot z telefonu**
- Telefon steruje odtwarzaczem: odtwarzanie, dźwięk, napisy, obraz.
- Listy kanałów i filmów z logo i plakatami, program TV, ulubione, opis po przytrzymaniu.
- Szyfrowane kluczem grupy; duże listy przez TCP, sterowanie przez UDP.

**Inne**
- **Odtwórz na / Oglądaj razem** – film na innym komputerze Velivo.
- **Pasek sterowania** – dopasowuje się do okna i ekranu (także TV o małej rozdzielczości), ulubione zawsze widoczne.
- **Kontroler w odtwarzaczu** – własne przypisania przycisków i układy.
- **Obraz i dźwięk** – przesunięcie dźwięku (J/K), wyrównanie (R), Audio Balance odtwarzacza, korektor.
- **Okienko na wierzchu (PiP)**.

## 4. Velivo Serwer filmów

Biblioteka filmów na jednym komputerze jako serwer dla wszystkich moich komputerów, jak Jellyfin, ale bez Jellyfin.

- Foldery z filmami przeglądane co 10 min; nowe pliki trafiają same do biblioteki.
- Informacje o filmach same (Wikidane i Wikipedia, najpierw po polsku): opis, obsada, plakat.
- Seriale w sezonach, znaczek Lektor / Napisy PL.
- Cała biblioteka widoczna na sparowanych komputerach; działa w tle przy zegarze.
- Może też udostępniać filmy z Jellyfin (gdy włączone w oknie serwera).

## 5. Velivo Komunikator

Prywatny komunikator jak WhatsApp, **bez cudzych serwerów**. Szyfrowanie od nadawcy do odbiorcy; serwery przechowują tylko zaszyfrowane dane.

**Wiadomości**
- Tekst, zdjęcia, filmy, pliki bez limitu wielkości, głosówki (fala, 1,5×, „odsłuchana” 🎧), wiadomości wideo, lokalizacja 📍, GIF-y animowane.
- **Stan wiadomości** (znak Velivo): czeka na serwerze / w drodze / dostarczona / przeczytana; postęp wysyłania pliku.
- Odpowiedzi (przesunięcie dymka w prawo), reakcje z informacją, kto zareagował, przekazywanie, kopiowanie, przypinanie, wyciszanie, wiadomości znikające, szkic.
- Grupy, szukanie w rozmowach, kod bezpieczeństwa kontaktu.

**Rozmowy**
- Głosowe i wideo (WebRTC, własny TURN na porcie serwera); włączanie wideo w trakcie rozmowy, także ze starszą wersją po drugiej stronie.
- Dźwięki dzwonienia, połączenia i końca; dzwonek nad ekranem blokady telefonu.
- **Napisy na żywo** dla niesłyszących (rozpoznawanie mowy na telefonie).
- **Pomoc zdalna** – pokazywanie ekranu i sterowanie po zgodzie (Windows ↔ Windows, ekran telefonu, sterowanie telefonem przez ułatwienia dostępu).

**Własne serwery** (2–20 komputerów w domu i poza nim)
- Skrzynka 📬 dla nieobecnych: wiadomości i pliki czekają i są doręczane, gdy odbiorca się pojawi (z ponawianiem).
- Serwery tworzą jedną całość: wspólne kontakty i klucze, kopia skrzynki na każdym, „doręczone” kasuje kopie wszędzie.
- **Zastępstwo** – wyłączony serwer zastępuje inny (także jego porty w routerze przez UPnP); wysyłka w imieniu serwera, który odbiorca zna.
- Serwer sam otwiera zaporę Windows i porty w routerze, ma zapasowy port 443.
- **Panel administratora** – zarządzanie wszystkimi serwerami z dowolnego: polecenia (restart, porty, zapora, kolejki, synchronizacja), dziennik operacji, skrzynka, osoby i urządzenia, konta, klucze sprzętowe, ustawienia; logowanie kluczem sprzętowym albo hasłem. **API serwera** HTTP.

**Konta i kontakty**
- Konto numerem telefonu (z kierunkowym) i PIN-em; kopia na serwerach; przywracanie na nowym telefonie.
- Dodawanie: Ktoś obok, link „Mój adres”, zaproszenie (WhatsApp, SMS), polecanie znajomych; moje nowe urządzenia poznają się same.
- Osobny program na Windows i Androida; w Velivo wbudowany.

## 6. Velivo Klawiatura

Ta sama klawiatura i te same reguły na Windows i na telefonie.

- **Autokorekta po polsku** – do 2 pomyłek poprawia sama, większe pokazuje jako propozycje.
- **Nie psuje dobrych słów** – odmiany, formy rozkazujące, imiona, słowa z pełnego słownika.
- **Reguły zamiast wielkich list** – sklejone i rozdzielone słowa, przecinek przed „że”, „na prawdę” → „naprawdę”, „z poza” → „spoza”, pomylony sąsiedni klawisz w częstym słowie („orzez” → „przez”).
- **Pasek propozycji** – 6 propozycji (przewijane), dokończenia, inne formy słowa, ➕ dodaj słowo.
- **Uczy się** – Mój słownik, cofnięte poprawki (⌫), częste słowa i pary, frazy (od drugiego użycia); wszystko zaszyfrowane na urządzeniu, do wyczyszczenia.
- **Telefon** – pisanie przesuwaniem palca, Caps Lock dwoma stuknięciami Shift (⇪), brajl i ułatwienia dostępu, ➤ wysyła z poprawką ostatniego słowa.

## 7. Velivo Audio Balance + Velivo Sonic by MichAel

Cały dźwięk Windows (gry, filmy, muzyka, przeglądarka, komunikator) wyrównany i poprawiony w jednym miejscu.

**Velivo Sonic – autorski silnik dźwięku**
- Własny filtr Windows (APO) wpięty w głośniki, słuchawki i HDMI; dźwięk przechodzi przez Audio Balance po drodze.
- Bez wirtualnego kabla i bez przełączania urządzeń – zmieniasz słuchawki ↔ głośniki jak zwykle.
- Stałe opóźnienie 30 ms; gdy Audio Balance nie działa, dźwięk gra bez zmian (nigdy cisza); przejścia bez trzasków.
- Wpinanie jednym „Tak”, bez restartu komputera; efekty producenta (Realtek, NVIDIA) zostają; „Usuń filtr” przywraca ustawienia sprzed wpięcia.
- Dziennik każdego kroku (`C:\ProgramData\Velivo\APO\filtr.log`), przyczyna słowami w oknie.
- Ograniczenie: na razie stereo 48 kHz (przy innym ustawieniu dźwięk bez zmian, okno mówi, co ustawić).

**Przetwarzanie**
- **Wyrównywanie głośności (LUFS)** – Auto / Tylko szczyty; siła Lekko / Normalnie / Noc; cel LUFS.
- **Kompresor wstępny** – Film / kino, Noc / ciche nagrania, Bardzo ciche filmy, Delikatnie (równoległa); próg, stopień, atak, powrót, kolano, ekspander; wykres na żywo.
- **Ustawienia dla programu** – rozpoznaje, który program gra, i przełącza jego ustawienia.
- **Wyraźne dialogi** (Średnio / Mocno), **korektor 10 pasm** z gotowymi ustawieniami.
- **Bardzo ciche nagrania** – podbicie do +12 dB z ogranicznikiem.
- **Wtyczki VST3** przed Audio Balance (kolejność, okno wtyczki).

**Narzędzia**
- Nagrywanie dźwięku po poprawkach (WAV 32-bit, 48 kHz).
- Poprawianie plików (WAV, MP3, FLAC, M4A i wideo) tymi samymi ustawieniami, z odsłuchem.
- Widżet na pulpicie, animowana ikona przy zegarze.
- Współpraca z Velivo: wskaźniki w Velivo, film zgrany z obrazem, lektor wstrzymuje pomiar, suwak głośności odtwarzacza.

## 8. Velivo Procesor

Sam dobiera moc procesora: pełna moc, gdy pracujesz, cicho i chłodno, gdy można.

**Tryby:** Auto (AI), Cichy (do 1,6 GHz), Zrównoważony, Turbo, Wstrzymaj (steruje inny program, np. Armoury Crate), Windows (ustawienia domyślne).

**AI i SI**
- **Głosowanie AI** – nauka skutków (która decyzja dała płynną pracę), profil programu (zwykłe i szczytowe obciążenie), przewidywanie obciążenia, pora dnia; każdy głos ma trafność.
- **SI** – bandyta kontekstowy LinUCB: widzi całą sytuację naraz (procesor, karta, rdzeń programu, dysk, RAM, temperatura, bateria) i sam sprawdza mniej znane tryby.
- **Praca zlecona** – rozpoznaje programy uruchomione przez Ciebie (budowa, kompilacja, eksport z terminala) i nie dławi ich.
- **Zasady bezpieczeństwa** – temperatura (przewidywanie wzrostu), duże obciążenie od razu Turbo, wczytywanie i kopiowanie, grafika w procesorze, bateria bez Turbo.

**Dodatkowo**
- **ProBalance** – programy w tle, które zjadają procesor, dostają niższy priorytet i tryb wydajności Windows 11; okno, z którym pracujesz, się nie przycina.
- **Tryb gry**, **priorytet dla programu**, „zawsze ten tryb” (np. Studio One).
- **Karta graficzna** – NVIDIA, AMD, Intel: użycie, pamięć, temperatura, limit mocy.
- **Temperatura procesora** (PawnIO), granica temperatury, najniższy zegar, suwak „Tryb zasilania” Windows 11.
- Okno **„Jak myśli AI”** – co który głos mówi i dlaczego, nauka programów (zapomnij, wyzeruj).

## 9. Velivo Monitor

Stan komputera zawsze na widoku.

- **Napis na pasku zadań** obok zegara: wysyłanie ↑ i pobieranie ↓ z jednostkami, zegar procesora (GHz), użycie procesora; wybór kolumn.
- Strzałki świecą jak diody LED, gdy płyną dane (żółta ↑, zielona ↓; fioletowe – internet wyłączony, działa sama sieć domowa).
- **Widżet na pulpicie** z wykresem z ostatniej minuty; kilka wyglądów (tabelka, kafelki, jedna linia, paski); wiersz Audio Balance, gdy działa.
- **Ikona przy zegarze** – słupki obciążenia z ostatnich 5 s.
- **🌐 Internet wył./wł.** jednym kliknięciem, sieć domowa działa dalej.
- Skróty do Velivo Procesor i okna Audio Balance.

## 10. Velivo Schowek

Wspólne pliki moich komputerów.

- **Wspólne foldery** – te same pliki na kilku komputerach, zmiany w obie strony na bieżąco.
- **Lustro** – źródło to prawda, cele są jego dokładną kopią w czasie rzeczywistym; to, czego nie ma w źródle, trafia do Kosza celu (30 dni), dymek na celu mówi, co się zmieniło.
- **Przeciągnij – upuść – skopiowane** – strefa w oknie; pliki idą do folderu na wybranym komputerze, z postępem dla każdego komputera.
- **Wspólny schowek i historia** między komputerami.
- **W domu i poza domem** bez ustawiania: UPnP, port serwera Velivo, pośrednik; „Zapisz i sprawdź” adres domu; szyfrowanie z kluczem sesji (ECDH) dla każdego połączenia.
- Dymki postępu przy zegarze (nazwa, komputer, %, prędkość), ikona z animacją, ostrzeżenie o starszej wersji na innym komputerze.

## 11. Velivo Kopia

Kopia i przywracanie danych i ustawień wszystkich programów Velivo.

- **Kopia sama** według harmonogramu, w tle przy zegarze, także gdy inne programy Velivo są zamknięte; termin, który minął (wyłączony komputer), nadrabia po włączeniu.
- **Przyrosty** – kolejne kopie zapisują tylko zmiany.
- **Hasło przeniesienia albo klucz sprzętowy** – kopia zabezpieczona, do przeniesienia na nowy komputer (zamiana ścieżek konta).
- **Wybór** – które programy w kopii; każdy nowy moduł Velivo trafia do kopii sam.
- **Przywracanie** – zamyka programy Velivo, przywraca, uruchamia z powrotem.

## 12. Velivo Firewall

Dostęp programów do internetu w czytelnym oknie, zamiast ustawień Zapory Windows.

- Lista programów ze stanem z zapory, ikony, szukanie i filtr, sortowanie.
- **Blokada jednym kliknięciem**; menu po prawym przycisku na pliku .exe, skrócie albo folderze („zablokuj / odblokuj dostęp do internetu”).
- Zmiany bez pytania Windows przy każdej zmianie (zadanie z uprawnieniami przy logowaniu, jedno „Tak”).
- Wynik zawsze sprawdzony w zaporze; dymek z wynikiem przy zegarze.

## 13. Velivo Kursory

Komplet kursorów Windows w stylu Velivo.

- Gradient fiolet → turkus, poświata i biały obrys – czytelne na każdym tle.
- Animacje: czekanie, praca w tle z pulsującym pierścieniem, łącze, „niedostępne”.
- Dwa rozmiary (32 i 48 px), podgląd na żywo, przywrócenie kursorów Windows.
- Nie działa w tle – Windows sam pamięta kursory.

## 14. Velivo Centrum

Jedno miejsce na wszystkie programy Velivo.

- **Ikona V przy zegarze** – lista zainstalowanych programów ze stanem „działa / wyłączony” i informacją na żywo (poziom Audio Balance, procesor); zielona kropka = coś działa, miga = trwa praca (kopia).
- Inne programy Velivo chowają swoje ikony przy zegarze (można przypiąć „też przy zegarze”); prawy przycisk przy programie = jego własne menu.
- **🧹 Konserwacja** – porządki osobno dla każdego programu (zamyka i uruchamia programy na czas sprzątania), kopia bezpieczeństwa, przywracanie, zamykanie programów i procesów pomocniczych.
- **🔒 Prywatność** – co Windows wysyła do Microsoftu (dane diagnostyczne, reklamy, Recall i inne) i wyłączanie jednym kliknięciem; co 6 h sprawdza, czy Windows czegoś nie przywrócił. Windows Update i licencji nie rusza.
- **Odinstaluj Velivo** – usuwanie wybranych programów albo wszystkich.
- Nowe moduły widoczne same (ze spisu instalatorów).

## 15. Aplikacje na telefon (Android)

| Aplikacja | Co potrafi |
|---|---|
| **Velivo** (przeglądarka pełna) | Przeglądarka z blokadą reklam, filmy i TV (VLC), Jellyfin (w domu i przez internet), Pilot do komputera, Szybki Dostęp wspólny z komputerem, synchronizacja z komputerami. |
| **Velivo Komunikator** | Ten sam komunikator co na Windows: wiadomości, pliki, głosówki, rozmowy, pomoc zdalna (ekran i sterowanie), bąbelki rozmów, udostępnianie plików i linków z innych aplikacji, konto numerem i PIN-em, kopia na serwerach, instalacja APK z rozmowy. |
| **Velivo Klawiatura** | Ta sama klawiatura co na Windows: autokorekta, przesuwanie palca, nauka słów, brajl. |
| **Velivo Schowek** (od 1.24) | Osobna, lekka aplikacja tylko do plików: telefon ↔ moje komputery w domu i przez internet (serwer Velivo, tunel), szyfrowane; Udostępnij → Velivo Schowek z każdej aplikacji; odbiór do Pobrane/Velivo Schowek; klucz przejmowany z Velivo na telefonie albo parowanie z kodem. |

## 16. Pakiety (od 1.24)

Jeden instalator dla wszystkich; pakiet z licencji na komputerze: **🆓 Free** (naprawdę użyteczne – przeglądarka, filmy i TV, komunikator, klawiatura, narzędzia), **💎 Premium** (abonament) i **♾ Dożywotnie** (jednorazowo) – wszystko, w tym Velivo Sonic, AI i SI Procesora, lektor Supertonic, Kanapa, Pilot, nagrywanie TV, kilka serwerów, synchronizacja przez internet. 14 dni pełnego Premium na start. Szczegóły: [pakiety-free-premium-dozywotnie.md](pakiety-free-premium-dozywotnie.md).

## 17. Jak moduły współpracują

- **Jeden klucz grupy** – parowanie raz; moje komputery i telefony ufają sobie nawzajem.
- **Wspólna pamięć modułów** – adres domu, port serwera, ustawienia; moduły wiedzą o sobie bez konfiguracji.
- **Własne serwery** – kilka naraz, wymieniają się danymi, zastępują się przy awarii, działają w domu i przez internet.
- **Synchronizacja** – zmiana na jednym urządzeniu od razu na pozostałych.
- **Jeden wygląd** – tapeta, kolory, ikony i czytelne komunikaty we wszystkich programach.

---

Biblioteki innych autorów i ich licencje: [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) · Licencja Velivo: [LICENSE](../LICENSE)
