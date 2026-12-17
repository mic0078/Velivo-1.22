# Velivo – podręcznik obsługi wszystkich modułów

**Autor:** MichAel · **Stan:** 2026-11-30

Ten podręcznik mówi przy każdym module: **do czego służy**, **jak zacząć**, **jak używać na co dzień**, **jakie ma możliwości** i **co zrobić, gdy coś nie działa**. Szczegółowe instrukcje dwóch największych części są osobno:

- Filmy i telewizja (Windows i telefon): [instrukcja-filmy-tv.md](instrukcja-filmy-tv.md)
- Telefon (przeglądarka, komunikator, klawiatura): [instrukcja-telefon.md](instrukcja-telefon.md)
- Krótki przegląd możliwości: [velivo-moduly.md](velivo-moduly.md)

---

## Spis

0. [Instalacja i pierwsze uruchomienie](#0-instalacja-i-pierwsze-uruchomienie)
1. [Velivo Centrum](#1-velivo-centrum)
2. [Velivo (pełne) i synchronizacja](#2-velivo-pełne-i-synchronizacja)
3. [Velivo Przeglądarka](#3-velivo-przeglądarka)
4. [Velivo Odtwarzacz – filmy i TV](#4-velivo-odtwarzacz--filmy-i-tv)
5. [Velivo Serwer filmów](#5-velivo-serwer-filmów)
6. [Velivo Komunikator](#6-velivo-komunikator)
7. [Serwery komunikatora i panel administratora](#7-serwery-komunikatora-i-panel-administratora)
8. [Velivo Klawiatura](#8-velivo-klawiatura)
9. [Velivo Audio Balance i silnik Velivo Sonic](#9-velivo-audio-balance-i-silnik-velivo-sonic)
10. [Velivo Procesor](#10-velivo-procesor)
11. [Velivo Monitor](#11-velivo-monitor)
12. [Velivo Schowek](#12-velivo-schowek)
13. [Velivo Kopia](#13-velivo-kopia)
14. [Velivo Firewall](#14-velivo-firewall)
15. [Velivo Kursory](#15-velivo-kursory)
16. [Telefon](#16-telefon-android)
17. [Gdy coś nie działa – ogólnie](#17-gdy-coś-nie-działa--ogólnie)
18. [Pierwszy dzień z Velivo](#18-pierwszy-dzień-z-velivo--krok-po-kroku)
19. [Pakiety i licencja](#19-pakiety-i-licencja-od-wersji-124)
20. [Aktualizacje i wersje](#20-aktualizacje-i-wersje)
21. [Najczęstsze pytania](#21-najczęstsze-pytania)
22. [Słowniczek](#22-słowniczek)

---

## 0. Instalacja i pierwsze uruchomienie

**Pakiet Velivo** instaluje wszystkie programy naraz. Każdy moduł ma też osobny instalator.

1. Uruchom instalator (np. `Velivo-Pakiet-Setup-1.23.exe`). Wersja **1.23** jest mniejsza i raz pobiera wspólny .NET 10 od Microsoftu, a wersja **1.22** ma .NET w każdym programie.
2. Wybierz programy albo „Pełny – wszystkie programy Velivo”.
3. Windows zapyta raz o zgodę („Tak”) na otwarcie portów w zaporze i na wpięcie silnika dźwięku Velivo Sonic.
4. Programy startują same z Windows, cicho, w tle przy zegarze. Pakiet pyta tylko, czy ten komputer ma być serwerem filmów.

**Aktualizacja:** uruchom nowy instalator na starej wersji. Ustawienia i dane zostają.
**Odinstalowanie:** Velivo Centrum → „Odinstaluj Velivo” albo Ustawienia Windows → Aplikacje.

---

## 1. Velivo Centrum

**Do czego:** jedno miejsce na wszystkie programy Velivo.

**Jak zacząć:** kliknij ikonę **V** przy zegarze. Pojawi się lista zainstalowanych programów.

**Na co dzień**
- **Kliknięcie programu** otwiera jego okno (albo uruchamia go, jeśli był wyłączony).
- **Prawy przycisk przy programie** otwiera jego własne menu (to samo co przy jego ikonie).
- **📌 „też przy zegarze”** pokazuje ikonę programu obok Centrum.
- **Zielona kropka** na ikonie V oznacza, że działa co najmniej jeden program. **Miganie** oznacza, że trwa praca (np. kopia).

**Możliwości**
- **🧹 Konserwacja:** porządki osobno dla każdego programu (Centrum samo zamyka programy na czas sprzątania i uruchamia je ponownie), kopia bezpieczeństwa, przywracanie, zamykanie zawieszonych programów i procesów pomocniczych.
- **🔒 Prywatność:** lista tego, co Windows wysyła do Microsoftu (dane diagnostyczne, identyfikator reklam, Recall i inne), ze stanem odczytanym z systemu. Wyłączasz jednym kliknięciem (raz „Tak” administratora). Co 6 h Centrum sprawdza, czy Windows czegoś nie przywrócił, i mówi o tym. Windows Update i licencji nie rusza.
- **Odinstaluj Velivo:** wybrane programy albo wszystkie.

---

## 2. Velivo (pełne) i synchronizacja

**Do czego:** przeglądarka, filmy i TV, komunikator i klawiatura w jednym programie oraz synchronizacja moich komputerów.

**Parowanie komputerów (raz)**
1. Na obu komputerach musi działać Velivo.
2. Na nowym komputerze wybierz parowanie z komputerem w sieci domowej.
3. Na drugim komputerze potwierdź pytanie (pojawia się na wierzchu).
4. Od teraz oba komputery mają ten sam klucz grupy i ufają sobie. Kolejny komputer dołącza do grupy tak samo.

**Co się synchronizuje:** ulubione, historia, Szybki Dostęp, ustawienia, listy TV, serwery Jellyfin, biblioteka wspólna. W domu przez sieć lokalną, poza domem przez mój serwer, zawsze zaszyfrowane.

**Profile:** osobne dane dla różnych osób na jednym komputerze. Synchronizacja z internetu nigdy sama nie przełącza profilu.

---

## 3. Velivo Przeglądarka

**Jak zacząć:** otwórz Velivo albo Velivo Przeglądarkę. Strona startowa to **Szybki Dostęp** (kafelki ulubionych stron).

**Na co dzień**
- Pasek adresu, karty, historia, pobrane pliki – jak w każdej przeglądarce.
- **Kafelek do Szybkiego Dostępu:** dodaj bieżącą stronę; kafelki są wspólne z telefonem.
- **🔊 Czytaj na głos:** przeczyta stronę wybranym głosem (Supertonic, Piper, Windows). Tempo i głośność ustawisz w oknie czytania.
- **Okienko filmu na wierzchu:** przy filmie (YouTube i inne) przycisk otwiera film w małym oknie nad wszystkimi programami.
  - **F** albo dwuklik – pełny ekran, **Esc** – powrót.
  - Zamknięcie okienka wraca do karty w tym samym miejscu filmu.

**Bezpieczeństwo**
- Reklamy i śledzenie są blokowane same.
- Ostrzeżenie o oszustwie (fałszywy sklep, podszywanie się pod bank) pojawia się nad stroną. Nie wpisuj tam danych.
- **Tryb bankowy:**
  - otwiera bank w osobnym, czystym oknie;
  - **sejf karty** przechowuje dane karty zaszyfrowane;
  - na stronie płatności przycisk wpisuje dane karty, a komunikat mówi, ile pól wpisano.

**Porządki 🧹:** czyszczenie historii, pamięci stron i ciasteczek; kopia bezpieczeństwa danych Velivo.

**Gdy coś nie działa**
- **Strona się nie wczytuje w domu, a na hotspocie tak:** sprawdź filtr operatora albo routera (DNS, kontrola rodzicielska).
- **YouTube w okienku pokazuje błąd:** zamknij okienko i otwórz ponownie. Okienko zawsze otwiera pełną stronę filmu.

---

## 4. Velivo Odtwarzacz – filmy i TV

Pełna instrukcja: **[instrukcja-filmy-tv.md](instrukcja-filmy-tv.md)**. Najważniejsze w skrócie:

**Jak zacząć**
1. Otwórz Odtwarzacz (albo w Velivo: Filmy i TV).
2. **Telewizja:** dodaj listę kanałów (adres M3U od dostawcy) i kliknij **„🔍 Sprawdź listę”**, a dla programu TV podaj adres EPG.
3. **Filmy:** wskaż folder z filmami albo dodaj serwer Jellyfin (adres + klucz API, przycisk **„💾 Zapisz i sprawdź”**).

**Na co dzień**
- **Pasek odtwarzacza:** odtwarzanie, przewijanie, głośność, napisy, lektor, ulubione, PiP, pełny ekran, nagrywanie. Pasek dopasowuje się do szerokości okna.
- **Lista z lewej:** kanały albo filmy, grupy, szukanie, sortowanie.
- **Klawisze:**
  - **Spacja** – pauza;
  - **strzałki** – przewijanie i głośność;
  - **J / K** – przesunięcie dźwięku względem obrazu;
  - **R** – wyrównanie dźwięku z obrazem;
  - **F** – pełny ekran.
- **Prawy przycisk na obrazie:** menu (napisy, ścieżka dźwięku, obraz, wyłącznik czasowy).

**Napisy i lektor:** włącz napisy, potem lektora.
- Lektor czyta napisy głosem Supertonic (domyślnie M1 PL), Piper albo Windows.
- Głośność i tempo lektora zapamiętuje dla każdego filmu.
- Pierwsze włączenie Supertonic pobiera model raz (ok. 400 MB).

**Biblioteka:** 📚 wspólna i 🔒 własna, niezależne od siebie. „Oglądaj dalej” wraca w tym samym miejscu. Prawy przycisk na filmie: ulubione, usuń z Velivo albo z dysku, „Odtwórz na” innym komputerze, „Oglądaj razem”.

**Nagrywanie TV:** przycisk ⏺ podczas oglądania albo **Zaplanuj** w programie TV. Nagrania znajdziesz w zakładce Nagrania.

**Kanapa (telewizor):** klawisz Home, ikona 🛋 albo menu przy zegarze.
- Sterowanie: strzałki, Enter, Esc, pilot albo kontroler.
- Zaznaczony kafelek ma złotą ramkę.
- „🎲 Co dziś” losuje film.

**Pilot z telefonu:** w aplikacji Velivo na telefonie: Filmy i TV → 🎮 Pilot → wybierz komputer. Komputer i telefon muszą być sparowane.

---

## 5. Velivo Serwer filmów

**Do czego:** jeden komputer w domu udostępnia swoje filmy wszystkim moim komputerom.

**Jak zacząć**
1. Zainstaluj Velivo Serwer (albo wybierz „ten komputer jest serwerem filmów” w pakiecie).
2. W oknie serwera wskaż foldery z filmami.
3. Serwer co 10 min sam dodaje nowe pliki i pobiera opisy, obsadę i plakaty (Wikidane, Wikipedia, najpierw po polsku).

**Na co dzień:** nic nie trzeba robić. Biblioteka serwera jest widoczna na każdym sparowanym komputerze w Odtwarzaczu. Seriale są pogrupowane w sezony, ze znaczkiem Lektor / Napisy PL.

---

## 6. Velivo Komunikator

Szczegóły na telefonie: [instrukcja-telefon.md – Komunikator](instrukcja-telefon.md). Na Windows działa w Velivo albo jako osobny program Velivo Komunikator.

**Jak zacząć**
- **Dodaj kontakt (➕ Dodaj):**
  - **Ktoś obok** – ta sama sieć Wi-Fi, kod na ekranie;
  - **Mój adres** – link dla każdego, wysyłasz go SMS-em albo WhatsAppem; prośba przychodzi do Ciebie do zatwierdzenia;
  - **Mam adres albo zaproszenie** – wklejasz link od kogoś;
  - **Grupa**;
  - **Połącz znajomych** – przedstawiasz sobie dwie osoby.
- **Moje nowe urządzenie** poznaje się z moimi pozostałymi samo.

**Na co dzień**
- **Wiadomości:** pisz i wysyłaj ➤ albo Enter. 📎 wysyła pliki, zdjęcia i filmy (bez limitu wielkości). Pliki możesz też przeciągnąć do okna albo wkleić (Ctrl+V).
- **Głosówka:** 🎤. Wiadomość wideo: 📹.
- **Odpowiedź:** przesuń dymek w prawo (telefon) albo użyj menu dymka (Windows) → Odpowiedz.
- **Reakcja:** z menu dymka. Najechanie lub stuknięcie w reakcję pokazuje, kto zareagował.
- **Menu dymka:** Przekaż, Kopiuj, Usuń.
- **Stan wiadomości (znak V):**
  - przygaszone V – czeka na serwerze;
  - V z liniami – w drodze;
  - dwa V – dostarczona;
  - kolorowe dwa V – przeczytana.
- **Rozmowa:** 📞 głos albo 📹 wideo.
  - W trakcie: „📷 Włącz wideo”, 💬 napisy na żywo, 🖥 pokaż ekran.
  - Pomoc zdalna: druga osoba może sterować dopiero po Twojej zgodzie. Czerwony pasek „Zakończ sterowanie” zawsze to przerywa.
- **🔝 rozmowa na wierzchu** (Windows) – małe okno rozmowy nad innymi programami.
- **Bąbelki** – rozmowa jako bąbelek na pulpicie albo na telefonie; wyłączysz je w ⋮ Więcej.
- **Menu kontaktu:** przypnij, wycisz, wiadomości znikające, kod bezpieczeństwa, 🧹 wyczyść rozmowę, usuń.

**Konto (telefon):** 👤 Mój profil → konto numerem telefonu (z kierunkowym) i PIN-em.
- Kopia rozmów jest na serwerach.
- Na nowym telefonie: ♻ Przywróć → numer i PIN.

---

## 7. Serwery komunikatora i panel administratora

**Do czego:** moje komputery w domu (2–20) pośredniczą w rozmowach, gdy ktoś jest poza domem, przechowują wiadomości dla nieobecnych (📬) i zastępują się przy awarii.

**Jak zacząć**
1. Velivo / Komunikator → **🌍 Rozmowy poza domem** → włącz serwer na tym komputerze.
2. Serwer sam otwiera zaporę Windows i porty w routerze (UPnP). Gdy router nie ma UPnP, okno mówi, jakie przekierowanie ustawić.
3. **Adres domu:** zostaw automatyczny albo wpisz nazwę domu (np. z No-IP) i kliknij **„Zapisz i sprawdź”**. Okno potwierdza, czy z internetu da się wejść.

**Panel administratora** (🌍 → Panel administratora…)
- **Logowanie:** klucz sprzętowy albo hasło administratora. „Nie pamiętam hasła…” ustawia nowe po Windows Hello tego komputera.
- **Zakładki:**
  - **Przegląd** – wszystkie serwery naraz, wersje zgodne lub różne;
  - **Serwery** – włącz / wyłącz, uruchom od nowa, sprawdź porty, zapora;
  - **Skrzynka**, **Osoby i urządzenia**, **Dziennik**, **Błędy Velivo**, **Infrastruktura** (polecenia dla jednego albo wszystkich serwerów), **Pliki**, **Diagnostyka**, **Konta**, **Klucze**, **Operacje** (dziennik wykonanych czynności), **Ustawienia**.
- **„Wymaga uwagi”** – każdy alarm ma przycisk, który go naprawia (np. „Wyrównaj teraz”).
- **API serwera** (dla programistów): `http://127.0.0.1:41930/api`, opis w [api-serwerow.md](api-serwerow.md).

---

## 8. Velivo Klawiatura

**Windows:** działa w Velivo przy pisaniu w polach tekstowych. **Telefon:** Ustawienia → Klawiatura → wybierz Velivo Klawiatura.

**Na co dzień**
- Pisz zwyczajnie. Klawiatura sama poprawia do 2 pomyłek, a przy większych pokazuje propozycje na pasku (do 6, przewijane).
- **Spacja** wstawia poprawkę albo dokończenie z paska.
- **⌫ zaraz po poprawce** ją cofa i zapamiętuje, że to słowo ma zostać.
- **➕ na pasku** dodaje nowe słowo (np. nazwisko) do Mojego słownika.
- **Telefon:**
  - pisanie przesuwaniem palca;
  - dwa szybkie stuknięcia Shift włączają duże litery na stałe (⇪);
  - ➤ wysyła i poprawia ostatnie słowo.

**Ustawienia:** Mój słownik (dodaj, usuń), czyszczenie nauki, frazy włącz / wyłącz. Wszystko, czego się uczy, jest zaszyfrowane na urządzeniu.

---

## 9. Velivo Audio Balance i silnik Velivo Sonic

**Do czego:** cały dźwięk Windows wyrównany: ciche dialogi głośniej, wybuchy i reklamy ciszej, wszystko na tym samym poziomie.

**Jak zacząć**
1. Zainstaluj Audio Balance z zaznaczonym **„Włącz Velivo Sonic (zalecane)”**. Windows zapyta raz („Tak”).
2. Jeśli silnik nie jest jeszcze wpięty, w oknie jest przycisk **„🎚 Włącz Velivo Sonic”**.
3. W nagłówku powinno być **„✅ cały dźwięk Windows przez Audio Balance (Velivo Sonic, 48 kHz)”**.
4. Słuchawki, głośniki i HDMI przełączasz w Windows jak zwykle. Silnik jest w każdym z nich.

**Na co dzień**
- **Ustawienia (lewa kolumna):**
  - **Wyrównywanie:** Wył. / Auto / Tylko szczyty;
  - **Siła:** Lekko / Normalnie / Noc;
  - **Wyraźne dialogi:** Wył. / Średnio / Mocno;
  - **Cel (LUFS):** Auto albo konkretny poziom.
- **Bez przetwarzania** – dźwięk bez zmian, do porównania.
- **Korektor (EQ)** – włącznik, 10 suwaków, gotowe ustawienia: Płasko, Dialogi, Bas, Muzyka.
- **Kompresor wstępny** – gotowe ustawienia: Film / kino, Noc, Bardzo ciche filmy, Delikatnie.
  - „Własne ustawienia dla tego programu” zapamiętuje osobne ustawienia dla gry, przeglądarki, odtwarzacza.
  - „Zapisz jako…” tworzy własne ustawienie.
- **Bardzo ciche nagrania** – włącznik, podbicie do +12 dB.
- **Wtyczki VST3** – „Dodaj z folderu VST3…” albo „Dodaj z pliku…”, kolejność strzałkami, „Okno” otwiera wtyczkę.
- **⏺ Nagrywaj** – zapis dźwięku po poprawkach do Muzyka\Velivo Audio Balance.
- **🎵 Popraw pliki…** – poprawia utwory i zapisuje obok oryginału, z odsłuchem przed zapisem.
- **📌 Widżet** – mały wskaźnik na pulpicie. **Do zasobnika** chowa okno, a dźwięk dalej jest przetwarzany.

**Zdjęcia – co widać / Screenshots – what you see**

![Pasek SI i FULL AUTO / AI bar and FULL AUTO](zdjecia/audiobalance-pasek-si.png)

- **PL:** Wiersz **Velivo Sonic · SI** – co SI słyszy teraz i z jaką pewnością (np. „muzyka 61 %”). Gdy pewność jest poniżej progu, napis mówi „niepewna – Velivo Sonic działa jak bez SI”: dźwięk nie jest zmieniany na podstawie zgadywania. Wiersz **🤖 FULL AUTO** – co silnik robi z filmem (np. „dobry miks – Twoje brzmienie bez zmian”, „cichy film: +2 dB”). Kolorowy pasek to ostatnie sekundy: 🟩 mowa, 🟪 muzyka, 🟧 efekty, ⬛ cisza. Pod spodem: **Audio Balance (LUFS)** wzmacnia ↑ / ścisza ↓, **Kompresor** ścisza głośne fragmenty.
- **EN:** The **Velivo Sonic · AI** line shows what the AI hears now and how sure it is (e.g. "music 61 %"). Below the confidence threshold it says "unsure – Velivo Sonic works as without AI": nothing is changed on a guess. The **🤖 FULL AUTO** line says what the engine does with the film (e.g. "good mix – your sound unchanged", "quiet film: +2 dB"). The coloured strip is the last seconds: 🟩 speech, 🟪 music, 🟧 effects, ⬛ silence. Below: **Audio Balance (LUFS)** boosts ↑ / attenuates ↓, **Compressor** lowers loud parts.

![Panel Velivo Sonic SI / Velivo Sonic AI panel](zdjecia/audiobalance-panel-si.png)

- **PL:** Zakładka **Velivo Sonic SI** (obok **Wtyczki VST3**). „● wpięty” – silnik działa w dźwięku Windows; **Usuń Velivo Sonic** go wypina. **Teraz – SI** – bieżące rozpoznanie. **Inne programy** – czego SI nauczyła się o każdym programie (czas słuchania i udział mowy, muzyki, efektów, ciszy). **Jak reaguje** – mowa → dialog trzymany na celu, cisza → wzmocnienie stoi, muzyka po dialogach → bez podciągania, efekty → szybsze ściszanie; obok poprawka z nauki dla programu i próg pewności (90 %). **Nauka rozpoznawania z napisów** – liczba próbek i trafność modelu oraz reguł (uczy się na filmach z napisami w Odtwarzaczu Velivo). **🗑 Zapomnij naukę** – usuwa wszystko, czego SI się nauczyła.
- **EN:** The **Velivo Sonic AI** tab (next to **VST3 plugins**). "● attached" – the engine runs in Windows sound; **Remove Velivo Sonic** detaches it. **Now – AI** – current recognition. **Other apps** – what the AI learned about each app (listening time and share of speech, music, effects, silence). **How it reacts** – speech → dialogue held at the target, silence → gain holds, music after dialogue → not raised, effects → faster lowering; plus the learned correction for the app and the confidence threshold (90 %). **Recognition learning from subtitles** – sample count and accuracy of the model and the rules (it learns from films with subtitles in Velivo Player). **🗑 Forget learning** – erases everything the AI has learned.

**Gdy coś nie działa**
- **Żółty napis pod nagłówkiem:** kliknij go. Wpina Velivo Sonic od nowa. Napis pokazuje też ostatni wpis dziennika silnika (co zrobił Windows).
- **„głośniki mają X kanały / częstotliwość Y Hz”:** ustaw w Windows: Dźwięk → urządzenie → Właściwości → Zaawansowane → **2 kanały, 48000 Hz**.
- **Dziennik silnika:** `C:\ProgramData\Velivo\APO\filtr.log`.
- **Usunięcie silnika:** odinstalowanie Audio Balance wypina go i przywraca ustawienia dźwięku sprzed instalacji.

---

## 10. Velivo Procesor

**Do czego:** sam ustawia moc procesora: szybko, gdy pracujesz, cicho i chłodno, gdy można.

**Jak zacząć:** zainstaluj. Windows zapyta raz o uprawnienia (zadanie przy logowaniu). Zostaw tryb **Auto**.

**Na co dzień**
- **Tryby (przyciski):**
  - **Auto** – AI wybiera sam (zalecane);
  - **Cichy** – do 1,6 GHz, chłodno, cicho;
  - **Zrównoważony** – zwykła praca;
  - **Turbo** – pełna moc;
  - **Wstrzymaj** – steruje inny program, np. Armoury Crate albo Vantage;
  - **Windows** – ustawienia domyślne Windows.
- **Pasek opisu** mówi słowami, co AI zrobiło i dlaczego, np. „Duże obciążenie – pełna moc od razu”.
- **Ostatnie 2 minuty:** wykres obciążenia, trybu, temperatury, dysku. Najedź kursorem, żeby zobaczyć wartość.
- **Programy (zapamiętane):** co AI wie o programach. **Prawy przycisk:**
  - „Zawsze ten tryb”;
  - priorytet ⬆⬇;
  - 🎚 Studio (program muzyczny – pełna moc, także w tle);
  - ⚖✕ bez ProBalance;
  - Zapomnij.
- **Jak myśli AI:** głosy (nauka skutków, profil programu, przewidywanie, pora dnia, SI), ich trafność, nauka programów. Przyciski: „Zapomnij zaznaczone”, „Wyzeruj trafność”, „Wyzeruj całą naukę”.

**Ustawienia**
- **Start z Windows.**
- **ProBalance** – tło nie przycina tego, z czym pracujesz.
- **Ostrzegaj o innych programach** – sterujących zasilaniem.
- **Suwak „Tryb zasilania” Windows 11.**
- **Najniższy zegar.**
- **Temperatura graniczna** – domyślnie 90 °C.
- **Dioda dysku.**

**Gdy coś nie działa**
- **Komputer wolny przy ciężkiej pracy:** zobacz „Jak myśli AI”. Przy pełnym procesorze ma być Turbo albo Zrównoważony. Błędną naukę programu usuń przyciskiem „Zapomnij zaznaczone”.
- **„Intel / AMD: hamuje: limit mocy”:** to ograniczenie samego laptopa (BIOS albo program producenta), nie Velivo.

---

## 11. Velivo Monitor

**Do czego:** stan komputera zawsze na widoku.

**Na co dzień**
- **Napis przy zegarze:** ↑ wysyłanie, ↓ pobieranie, GHz, % procesora. Strzałki migają, gdy płyną dane: żółta ↑ i zielona ↓ to internet, fioletowe to sama sieć domowa, gdy internet jest wyłączony.
- **Widżet na pulpicie:** wykres z ostatniej minuty i wiersz Audio Balance. Wygląd wybierasz w menu (tabelka, kafelki, jedna linia, paski).
- **Menu (prawy przycisk):**
  - co pokazuje pasek;
  - wygląd widżetu;
  - **🌐 Internet wył./wł.** – odcina internet jednym kliknięciem, sieć domowa działa dalej;
  - skróty do Velivo Procesor i Audio Balance.

---

## 12. Velivo Schowek

**Do czego:** te same pliki na moich komputerach, w domu i poza domem.

**Jak zacząć**
1. Zainstaluj na każdym komputerze. Sparowane komputery Velivo widzą się same.
2. **Dodaj folder:**
   - **🔁 Wspólny folder** – zmiany w obie strony;
   - **🪞 Lustro** – wybierasz źródło (prawda) i cele (kopie).
3. Na drugim komputerze pojawi się zaproszenie: wybierz, gdzie zapisać folder.

**Na co dzień**
- Pracujesz na plikach jak zwykle, a Schowek przenosi zmiany sam, po chwili.
- **Przeciągnij pliki na strefę w oknie.** Trafiają na wybrany komputer (przy kilku folderach Schowek pyta, do którego). Postęp widać przy każdym komputerze i w dymku przy zegarze.
- **Lustro:**
  - zmiany w źródle idą do celów od razu;
  - to, czego nie ma w źródle, trafia do Kosza celu na 30 dni;
  - dymek na celu mówi, co się zmieniło.
- **Menu wiersza (prawy przycisk):** Otwórz, Kosz, Zamień kierunek, Przestań udostępniać.

**Poza domem:** karta **🌍 Poza domem** w oknie. Zwykle działa sama (router, serwer Velivo, pośrednik). „⚙ Adres domu i szczegóły” → wpisz nazwę domu i **„Zapisz i sprawdź”**. Okno potwierdza, czy działa.

**Gdy coś nie działa:** ostrzeżenie o starszej wersji na innym komputerze oznacza, że trzeba tam zaktualizować Schowek.

---

## 13. Velivo Kopia

**Do czego:** kopia zapasowa danych i ustawień wszystkich programów Velivo.

**Jak zacząć**
1. Otwórz Velivo Kopia. Wybierz, które programy mają być w kopii (domyślnie wszystkie).
2. **📁 Gdzie:** wybierz dysk albo folder (najlepiej inny dysk albo pendrive).
3. **⏰ Kopia sama:** wybierz, jak często i o której godzinie.
4. **🔐 Hasło przeniesienia albo klucz sprzętowy:** zabezpiecza kopię do przeniesienia na nowy komputer.

**Na co dzień:** kopia robi się sama. Jeśli komputer był wyłączony w terminie, zrobi ją po włączeniu. Postęp widać w oknie i przy zegarze. **„💾 Zrób kopię teraz”** zrobi ją od razu.

**Przywracanie:** **♻ Przywróć** → wybierz kopię (i hasło). Program zamyka programy Velivo, przywraca dane i uruchamia je z powrotem. Na nowym komputerze ścieżki konta są zmieniane same.

---

## 14. Velivo Firewall

**Do czego:** który program może korzystać z internetu.

**Jak zacząć:** zainstaluj. Windows zapyta raz o uprawnienia, potem zmiany idą bez pytania.

**Na co dzień**
- **Lista programów:** stan (dostęp / zablokowany), szukanie, filtr, sortowanie po kliknięciu w nagłówek.
- **Blokuj / Odblokuj** jednym kliknięciem.
- **Prawy przycisk na pliku .exe, skrócie albo folderze** w Eksploratorze (z Shift): zablokuj lub odblokuj dostęp do internetu. Wynik pojawia się w dymku przy zegarze.
- **Prawy przycisk na liście:** otwórz folder, kopiuj ścieżkę, usuń z listy.

---

## 15. Velivo Kursory

**Do czego:** kursory myszy w stylu Velivo, czytelne na każdym tle.

**Jak używać:** otwórz Velivo Kursory, wybierz rozmiar (32 albo 48 px) i obejrzyj podgląd na żywo, potem kliknij **Zastosuj**. **Przywróć** wraca do kursorów Windows. Program nie musi działać w tle, bo Windows sam pamięta kursory.

---

## 16. Telefon (Android)

Pełna instrukcja: **[instrukcja-telefon.md](instrukcja-telefon.md)**.

| Aplikacja | Najważniejsza obsługa |
|---|---|
| **Velivo** | Przeglądarka (karty, czytnik, czytanie na głos, usuwanie elementów palcem), Filmy i TV (VLC, Telewizja, Jellyfin, moje filmy), 🎮 Pilot do komputera, połączenie z komputerem, prywatność, powiększanie dla słabszego wzroku. |
| **Velivo Komunikator** | Jak na Windows (rozdział 6) i dodatkowo: bąbelki, udostępnianie z innych aplikacji (Udostępnij → Komunikator Velivo), konto numerem i PIN-em, ♻ przywracanie, sterowanie telefonem w pomocy zdalnej (ułatwienia dostępu – w Androidzie 13+ odblokuj „ustawienia z ograniczeniami”). |
| **Velivo Klawiatura** | Jak na Windows (rozdział 8) i dodatkowo przesuwanie palca, ⇪, brajl. |
| **Velivo Schowek** (`Velivo-schowek.apk`, od 1.24) | Osobna, lekka aplikacja tylko do plików telefon ↔ moje komputery – bez pełnego Velivo. **Pierwsze uruchomienie:** gdy na telefonie jest Velivo sparowane z komputerem, Schowek przejmuje klucz sam (bez kodu); inaczej „🔗 Połącz z moim komputerem” → na komputerze w Velivo Schowek „🔗 Sparuj nowy komputer” → ten sam 6-cyfrowy kod na obu. **Wysyłanie:** „📤 Wybierz pliki albo zdjęcia” albo z każdej aplikacji **Udostępnij → Velivo Schowek** → wybierz komputer albo „Na wszystkie”. **Odbieranie:** na komputerze przeciągnij plik na strefę Schowka – trafia do telefonu, do **Pobrane/Velivo Schowek** (powiadomienie, stuknięcie otwiera). **Poza domem:** przez serwer Velivo (ten sam co komunikator) – wprost albo tunelem przez mój komputer w domu, szyfrowane od końca do końca. Na razie: z komputera na telefon tylko w domu; wspólne foldery i lustro na telefonie – w kolejnym kroku. |

**Instalacja APK:** pobierz plik i stuknij go. Przy pierwszej instalacji Android zapyta o zgodę na instalację z tego źródła. Aktualizacja: nowy APK na starą wersję, dane zostają.

---

## 17. Gdy coś nie działa – ogólnie

1. **Przeczytaj komunikat w oknie programu.** Velivo mówi słowami, co jest nie tak, i często ma przycisk, który to naprawia.
2. **Dziennik błędów:** `%LOCALAPPDATA%\Velivo\Poważne błędy` (wspólny dla wszystkich programów). Velivo Centrum → Konserwacja też go pokazuje.
3. **Program nie odpowiada:** Velivo Centrum → Konserwacja → zamknij program i uruchom ponownie.
4. **Nie widać innego komputera:** oba muszą mieć Velivo, być sparowane i najlepiej mieć tę samą wersję. Zapora Windows musi przepuszczać Velivo (instalator ją otwiera).
5. **Poza domem nie działa:** 🌍 → „Zapisz i sprawdź” adres domu. Komunikat powie, czy przyczyną jest router, zapora czy adres.

---

## 18. Pierwszy dzień z Velivo – krok po kroku

1. **Zainstaluj pakiet** na głównym komputerze i odpowiedz „Tak” na pytania Windows (zapora, silnik dźwięku Velivo Sonic).
2. **Velivo Centrum** (ikona V przy zegarze): sprawdź, czy wszystkie programy mają zieloną kropkę „działa”.
3. **Audio Balance:** w nagłówku ma być „✅ cały dźwięk Windows przez Audio Balance (Velivo Sonic)”. Puść muzykę albo film – wskaźniki się ruszają.
4. **Velivo Procesor:** zostaw tryb **Auto**. Pierwsze minuty AI się uczy – to normalne.
5. **Drugi komputer:** zainstaluj pakiet i sparuj go z pierwszym (rozdział 2). Od teraz synchronizacja, Schowek i filmy działają same.
6. **Telefon:** zainstaluj Velivo (przeglądarka), Komunikator, Klawiaturę i – w 1.24 – Velivo Schowek. W Velivo na telefonie: Menu → Synchronizacja z komputerem → Połącz z komputerem.
7. **Rozmowy poza domem:** na komputerze, który najczęściej jest włączony, włącz serwer (rozdział 7) i kliknij „Zapisz i sprawdź” adres domu.
8. **Kopia:** w Velivo Kopia wybierz dysk i harmonogram (rozdział 13).

---

## 19. Pakiety i licencja (od wersji 1.24)

- **Jeden instalator dla wszystkich.** Pakiet zależy od licencji na komputerze:
  - **🆓 Free** – przeglądarka, odtwarzacz, telewizja, komunikator, klawiatura, Centrum, Monitor, Firewall, Kursory, ręczne tryby Procesora, Schowek w domu;
  - **💎 Premium** (abonament) i **♾ Dożywotnie** (jednorazowo) – wszystko, m.in. Velivo Sonic, AI i SI w Procesorze, lektor Supertonic, Kanapa, Pilot, nagrywanie TV, kilka serwerów, synchronizacja i Schowek przez internet.
- **14 dni pełnego Premium** od pierwszego uruchomienia, bez karty. Potem – Free; dane, ustawienia i rozmowy zostają.
- **Funkcja Premium w Free** pokazuje „💎 … – w Velivo Premium” (zamiast cicho nie działać).
- **Licencja** (etap 2): klucz w Velivo Centrum → 💎 Licencja, praca offline po aktywacji, 5 komputerów + telefony, zwalnianie urządzeń jednym kliknięciem.
- Szczegóły: [pakiety-free-premium-dozywotnie.md](pakiety-free-premium-dozywotnie.md).

---

## 20. Aktualizacje i wersje

- **1.22** – każdy program ma w sobie .NET (większe instalatory, działa wszędzie od razu).
- **1.23** – programy na wspólnym .NET 10 (mniejsze instalatory; .NET pobierany raz od Microsoftu).
- **1.24** – pakiety Free / Premium / Dożywotnie, Velivo Schowek na Androida.
- **Aktualizacja** = nowy instalator na starą wersję; ustawienia i dane zostają. Moje komputery najlepiej mieć w tej samej wersji – programy ostrzegają o starszej wersji na innym komputerze.

---

## 21. Najczęstsze pytania

**Czy Velivo wysyła moje dane do kogoś?** Nie. Dane zostają na Twoich urządzeniach i Twoich serwerach w domu. Przez internet wszystko idzie zaszyfrowane, a serwer przekazuje zaszyfrowane dane, których nie odczyta.

**Czy muszę ustawiać router?** Zwykle nie – serwer Velivo sam otwiera porty (UPnP) i zaporę Windows. Gdy router tego nie potrafi, okno 🌍 mówi dokładnie, jakie przekierowanie ustawić.

**Wyłączyłem komputer-serwer – czy rozmowy działają?** Tak, jeśli masz drugi serwer: przejmuje pracę sam. Wiadomości dla nieobecnych czekają w skrzynce 📬 na każdym serwerze.

**Czy Velivo Sonic to sterownik jak VB-CABLE?** Nie – to własny filtr dźwięku Windows (APO) w Twoich głośnikach i słuchawkach. Nie tworzy dodatkowego urządzenia, nie wymaga przełączania, a gdy Audio Balance nie działa – dźwięk gra bez zmian.

**Komputer jest wolny przy ciężkiej pracy.** Velivo Procesor → „Jak myśli AI”: przy pełnym procesorze ma być Turbo albo Zrównoważony. Stare oceny programu: „Zapomnij zaznaczone”. Napis „hamuje: limit mocy” to ograniczenie samego laptopa.

**Telefon nie widzi komputera.** Ta sama sieć Wi-Fi, na komputerze działa program (Velivo / Velivo Schowek), urządzenia sparowane. Na niektórych telefonach (Xiaomi, Oppo) ustaw dla aplikacji Velivo: Oszczędzanie baterii → Brak ograniczeń.

**Jak przenieść Velivo na nowy komputer?** Velivo Kopia → kopia z hasłem przeniesienia → na nowym komputerze ♻ Przywróć. Komunikator: konto numerem i PIN-em przywraca rozmowy z serwerów.

**Gdzie są pliki, które przyszły?** Komputer: `Pobrane\Velivo Schowek` (Schowek) albo folder wybrany w rozmowie (Komunikator). Telefon: `Pobrane/Velivo Schowek`.

---

## 22. Słowniczek

| Słowo | Znaczenie |
|---|---|
| **Sparowanie** | jednorazowe połączenie urządzeń (ten sam kod na obu ekranach) – potem ufają sobie same |
| **Serwer Velivo** | Twój komputer w domu, który pośredniczy w rozmowach i plikach poza domem |
| **Skrzynka 📬** | wiadomości i pliki czekające na serwerze, aż odbiorca się pojawi |
| **Velivo Sonic** | autorski silnik dźwięku Velivo – filtr w głośnikach i słuchawkach Windows |
| **LUFS** | miara odczuwalnej głośności – Audio Balance wyrównuje do wybranego poziomu |
| **ProBalance** | uspokajanie programów w tle, żeby nie przycinały tego, z czym pracujesz |
| **Lustro** | folder, który na innym komputerze jest dokładną kopią źródła |
| **UPnP** | sposób, w jaki program sam otwiera port w routerze |
| **Free / Premium / Dożywotnie** | pakiety Velivo (od 1.24) |

---

Biblioteki innych autorów: [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) · Licencja: [LICENSE](../LICENSE)
