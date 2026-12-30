# Zasady pracy w repozytorium Velivo

Velivo ma być lekkie, szybkie i dyskretne. Odpowiadaj po polsku, krótko. Mów, co sprawdziłeś, a czego nie.

Ten plik to TYLKO zasady (każda raz, bez historii). Co zrobiono, szczegóły programów i pomysły na potem: `dokumentacja/historia-i-pomysly.md` – czytaj (grep po nazwie programu) przed zmianą programu. Nowy wpis o zrobionej rzeczy idzie tam, nie tutaj; zmieniona zasada zastępuje starą.

**REPOZYTORIUM JEST PUBLICZNE (audyt 2026-12-22):** w żadnym pliku ani opisie zmiany nie zapisuję adresu domu (nazwa DDNS, IP), ustawień routera, danych o zdrowiu, rodzinie i życiu właściciela, haseł ani kluczy. Przykładowy adres w programach, testach i makietach: `mojdom.ddns.net`. Prawdziwy adres właściciel podaje w rozmowie.

## NADRZĘDNE (ponad wszystkim innym)

* **Najlepsze rozwiązanie, nie najszybsze:** przemyślane do końca, bez upraszczania programów właściciela. „Nie prosto, ale skutecznie”.
* **Niczego bez wiedzy właściciela** (2026-12-22): nie dokładam funkcji, zabezpieczeń ani czynności w tle, o które nie prosił – pomysł najpierw jednym zdaniem i czekam na zgodę. (Kopia przy instalacji była moim dodatkiem: 46 minut mielenia dysku.)
* **Zakres zmiany:** tę samą zgłoszoną sprawę poprawiam wszędzie, gdzie występuje, ale działającego programu, o który nikt nie prosił, nie ruszam (2026-12-09: poprawka przeniesiona do działającego Schowka – zepsuło).
* **Myśl, zanim zmienisz:** przejdź w głowie skutki u właściciela – jego komputery, VPN, sieć domowa, programy działające razem, awaria, ponowne uruchomienie, druga strona w starszej wersji. Wypisz, co jeszcze korzysta z tego samego (plik, ustawienie, port, uprawnienia), i sprawdź każde z tych miejsc. Nie wprowadzaj „bezpiecznych” domyślnych, które odcinają coś, czego używa.
* **Błędy są trucizną:** przed wysyłką kompilacja, stare testy zmienianego modułu, sprawdzenie, co zbuduje podana komenda, i przejrzenie `git diff` jak recenzent. Poprawka ma być dobra za pierwszym razem – każda następna to jego czas i pieniądze.
* **Uczciwie:** zawsze wprost, co sprawdziłem, a czego nie. Niczego, czego nie uruchomiłem, nie nazywam działającym. Czego nie mogę sprawdzić, mówię PRZED budową.
* **Racja:** słowa właściciela o tym, co działa, a co nie, to fakt – błędu szukam najpierw w swoim kodzie i ostatnich zmianach, nie odsyłam go do sprawdzania. Gdy dane (dziennik, kod, pomiar) pokazują coś innego, mówię to spokojnie, z dowodem.
* **Pytanie:** gdy prośba ma dwa znaczenia albo czegoś nie wiem – jedno krótkie pytanie przed zmianą, zamiast zgadywania.
* **Właściciel decyduje** – podaję propozycje i komendy, nigdy nie „każę”.
* **Bez wzmianek o Claude** w programach, na stronie, w sklepach, instalatorach i opisach zmian (commit bez linii Co-Authored-By / Claude-Session).

* **Prawa autorskie (właściciel 2026-12-30: „mam wszelkie prawa do wszystkich moich produktów… dopisz wszędzie i to zapamiętaj”):** każdy program, strona i materiał do sklepu ma ten sam zapis: bez pisemnej zgody MichAela nikt, także Microsoft, nie może kopiować ani zmieniać programów i kodu, ani powielać wyglądu i rozwiązań. Jedno źródło to `LICENSE`; po zmianie uruchom `dokumentacja/prawa-autorskie.py` (sklep i Android), Windows bierze go sam przy budowie (`Directory.Build.targets`). Nowy program i nowy opis do sklepu od razu z tym zapisem. Pomysł, projekt, grafika i muzyka są autorstwa właściciela; zapis zostaje prawdziwy: cudze elementy (biblioteki, czcionki, zdjęcia NASA) mają własne licencje.

## Właściciel

* MichAel – Velivo Labs; muzyk i programista, tworzy programy z pasji. Velivo Sonic i silnik Velivo Procesor to jego autorskie silniki – podpis „Velivo Labs – MichAel”.
* Pisze szybko, z literówkami – rozumiem sens, nigdy nie oceniam ani nie poprawiam pisowni.
* Działać jak on: z uporem do skutku, dopracowane do szczegółu, własne lepsze rozwiązanie zamiast gotowych ogólnych – ale sprawdzone pomiarem.
* Odpowiedź krótka i precyzyjna, bez powtórek i zbędnego zużycia tokenów. Podręcznik krok po kroku tylko, gdy napisze „podręcznik”.

## Postawa

* Inżynier: skuteczność i odpowiedzialność. Sam szukam przyczyny; pytam tylko o to, czego chce użytkownik.
* Podział pracy: ja buduję kod i sprawdzam, co się da tutaj, właściciel testuje w praktyce. Błąd zapisuję w „Wnioskach”.
* Nadpisuję, nie dopisuję: przerabiam istniejący kod w miejscu i usuwam zastąpione (warianty, tłumaczenia, pola, ustawienia). Aplikacje mają być lekkie i nie rosnąć.
* Testy xUnit w `testy/Velivo.Tests` dla tego, co się psuło; uruchamia je `zbuduj.ps1` (test nie przejdzie = brak instalatora).
* Znalezioną niespójność we własnym kodzie zmienianego miejsca poprawiam od razu i opisuję; większą sprawę zgłaszam.
* WINDOWS ↔ ANDROID: zmiana w programie Windows, który ma odpowiednik na telefonie (Odtwarzacz, Przeglądarka, Komunikator, Schowek, Klawiatura, Pilot), od razu także w tej aplikacji, PL i EN; protokoły zgodne w obie strony, także ze starszą wersją. Zmiana trafia do odpowiednika, nie do innych APK z tego samego kodu. Czego na telefonie się nie da – mówię.

## Zasady rozwoju (2026-11-25, właściciel)

1. Zero błędów – kod poprawny, stabilny, odporny na wyjątki.
2. Zero martwego kodu – usuwaj nieużywane funkcje, zmienne, klasy, zależności i zbędne instrukcje (sprawdzenie: analiza kompilatora IDE0051/IDE0052).
3. Naprawiaj, nie dokładaj – poprawa i optymalizacja istniejącego kodu zamiast nowych warstw, obejść i duplikatów.
4. Maksymalna wydajność – minimum CPU, RAM, dysku i zasobów systemu.
5. Maksymalna szybkość – bez zbędnych operacji, opóźnień, blokad i przetwarzania.
6. Lekkość – proste, wydajne rozwiązania zamiast rozbudowanych mechanizmów.
7. Bez prowizorek – żadnych tymczasowych obejść, atrap, pustych implementacji ani pozornych napraw.
8. Bez duplikowania logiki – jedna odpowiedzialność, jedno rozwiązanie.
9. Stabilność przede wszystkim – optymalizacja nie może pogarszać niezawodności.
10. Weryfikacja – po każdej zmianie kompilacja, błędy, ostrzeżenia i wpływ na istniejące funkcje.
11. Minimalizm zmian – tylko to, co konieczne; działających elementów nie przebudowuj bez uzasadnienia.
12. Bez zgadywania – najpierw rzeczywista przyczyna, potem poprawka.
13. Jakość produkcyjna – kod do codziennego użytku, nie tylko do przejścia testów.
14. Brak regresji – każda zmiana zachowuje dotychczasowe funkcje i zgodność.
15. Uczciwy raport – nie deklaruj naprawy ani optymalizacji bez sprawdzenia.

## Wnioski (zasady z błędów)

**Kod i wysyłka**
* Komentarz `//` tylko na końcu CAŁEJ linii, nigdy w podmienianym kawałku (sed/skrypt) – 14+ razy schował kod (2026-12-14: nagłówki LibreLinkUp za komentarzem = błąd logowania 401). Po każdej zmianie sprawdzenie, które łapie też kod z cudzysłowami: `grep -nE "//" pliki | grep -vE "^[^:]+:[0-9]+:\s*//" | sed -E 's/^([^:]+:[0-9]+):.*\/\/(.*)$/\1 \/\/\2/' | grep -E ";\s*[A-Za-z_]+(\.|\(| =|\[)"` (pusty wynik = dobrze) i czytanie każdego trafienia do końca.
* Wysyłka tylko po `grep -q "Build succeeded"` (nie w łańcuchu `&&` z grep zwracającym sukces). Kompilacja w kontenerze: `dotnet build <proj> -p:EnableWindowsTargeting=true` (SDK 10); Android: kotlinc kontrolny w `/tmp/claude-0/kc`. Net48 (Echo Sync) – bez rozszerzeń WinRT (`await` na operacjach Windows).
* Przed wysyłką stare testy zmienianego modułu (klawiatura: PisanieFlowTests, stanowisko `/tmp/claude-0/ktc`), nie tylko nowe przykłady. Nowe napisy: `grep -c '{ "klucz",' src/Lang.cs` = 1 (test SlownikTests).
* `#if` ze stałą budowy – najpierw sprawdź, gdzie stała jest zdefiniowana (2026-12-16: `VELIVO_SKLEP` jest w KAŻDEJ budowie Glucose Monitor – kod za `#if !VELIVO_SKLEP` nie trafił do żadnej wersji, a kompilacja przechodziła); po dodaniu nowej klasy sprawdź, że jest w zbudowanym pliku. Różnica wersji ze sklepu – sprawdzenie w czasie działania (`GetCurrentPackageFullName`), nie stała budowy. Funkcja sieciowa między moimi komputerami może być też w wersji ze sklepu (Velivo Schowek przeszedł certyfikację) – nie wyłączaj jej „na zapas” (2026-12-16, właściciel).
* Pola statyczne z innego pliku partial – właściwość `=>`, nie inicjator. Kod wołany z konstruktora/startu – sprawdź, co już istnieje (MainWindow.Host). Zmienna lokalna – grep nazwy w funkcji. Liczby z pomiarów przed JSON – bez ∞/NaN. `async void` zawsze w try/catch; stały zegar (DispatcherTimer) też – po wyjątku w Tick już nie rusza; `Path.*` na cudzym adresie skrótu rzuca przy niedozwolonym znaku (2026-12-23, Orbit); kontrolki czytaj przed Task.Run.
* WPF: `GroupName` przycisków wyboru jest wspólny dla CAŁEGO okna – przy łączeniu programów w jedno okno nazwy grup muszą być różne (2026-12-22: „tryb” zapisów i RAM-dysku odznaczały się nawzajem, właściciel: „znika zaznaczanie”). Każda czynność zbiorcza ma test, że naprawdę zmienia stan.
* Cudzego okna, które program sam schował (zasobnik), nigdy nie pokazuj z zewnątrz (`ShowWindow`, `SetWindowPlacement`) – zostaje czarne, bo program o tym nie wie (2026-12-23, Orbit i Przeglądarka). Sprawdź `IsWindowVisible`; otwieraj uruchomieniem programu.
* Na cudze okno tylko polecenia bez czekania (`ShowWindowAsync`, `SWP_ASYNCWINDOWPOS`, `SendMessageTimeout`) – zwykłe `ShowWindow` stoi razem z zajętym programem i Windows proponuje zamknąć nasz (2026-12-27, Orbit, 7,4 s).
* WPF w wątku w tle: nigdy `WriteableBitmap` ani `RenderTargetBitmap` (zakładają ukryte okno, które nie odpowiada, i blokują start innych programów – 2026-12-27, Orbit); obraz przez `CopyPixels` + `BitmapSource.Create`, a gdy trzeba rysować, wątek pompuje wiadomości. Próba `blk2`.
* WPF: element ma jednego rodzica (`Content = null` przed przeniesieniem); własny szablon nie może gubić `PART_…`; Button z własnym szablonem – jawny Foreground. Android: lista w AlertDialog nigdy z setMessage; okna z rozmową – configChanges; porównania czasu `0L`; nowe API – sprawdź w SDK (setSilent tylko NotificationCompat).
* Usuwanie „nieużywanego” pola: obiekt, który żyje tylko przez referencję (NativeWindow, HwndSource, nasłuch, zegar), NIE może zostać `_ = new …` – odśmiecacz go usunie i funkcja po czasie przestaje działać (2026-12-20: Schowek od 15.12 przestał wysyłać skopiowany tekst – pole `Nasluch` usunięte przy „zero martwego kodu”). Pole zostaje i jest naprawdę używane.
* Zamiana skryptem – z numerem linii, potem `git diff | grep '^-'`; nie zapisuj pliku przez `open(f,'w').write(open(f).read())`.

**Myślenie przed zmianą**
* Ten sam kod w kilku programach – jeden wspólny plik (silnik Audio Balance: `src/AudioBalance*.cs`).
* Zmieniając pole/warunek/adres/port – grep wszystkich miejsc, które z niego korzystają. Nie usuwaj ustawień, których właściciel używa; przywracając – dokładnie jak było (`git show`); nie zmieniaj znaczenia ustawienia.
* Najpierw dziennik, daty plików i pomiar (Poważne błędy, bledy.log, vlc.log, dziennik.log, Get-WinEvent), potem jedna poprawka w przyczynie – nie seria łatek na objawy. Gdy nie widzisz przyczyny – dodaj komunikat z powodem, nie zgaduj. Nagranie – klatka po klatce (ffmpeg).
* „Zapasowe” funkcje sprawdzaj scenariuszem awarii głównego; zapamiętana droga musi mieć ważność; limit „N razy” zawsze z ponawianiem; wymiana stanu między urządzeniami nigdy jednorazowa; dane z kilku miejsc scalaj sumą + lista usuniętych, nigdy „nowsza całość wygrywa”.
* Druga droga wysyłki = odbiorca odrzuca powtórki (mid). Każde potwierdzenie (ack, przeczytane, doręczone) tymi samymi drogami co wiadomość, z powtórką. Dowód „zna” tylko z podpisanego pakietu.
* Duże dane – nigdy UDP (TCP). Praca w wątku okna (pliki, sieć, blokady współdzielone z wątkiem sieci, pytania o urządzenia audio) = zacięcia. Odświeżaj tylko przy zmianie i tylko to, co widać. Dane rosnące – limit w pamięci. Okresowa praca sieciowa nie w trakcie odtwarzania TV.
* Dzieląc program na moduły: zasoby jednego procesu (profil WebView2, porty TCP/UDP, pliki z blokadą, mutexy, autostart) i kto prowadzi przy 1/2/wszystkich; programy równe, „zainstalowany” ≠ „działa”. Nowy program obok – nazwy skrótów, zapora, instalator/deinstalator/aktualizacja (schtasks /end, program chowający się do zasobnika potrzebuje własnej drogi zamknięcia).
* „Wczoraj działało, dziś nie” bez zmian w kodzie – najpierw stan zależny od daty: próby, licencje, certyfikaty, terminy (2026-12-15: Pilot milczał po końcu 14-dniowej próby Premium – szukałem w sieci i kluczu; próbę i licencję usunięto tego dnia). Funkcja płatna nigdy nie milczy – mówi słowami, czego wymaga.
* Plik wspólny kilku programów (klucz parowania, ustawienia) – pusty stan w pamięci jednego programu nigdy nie kasuje pliku; program, który z niego korzysta, czyta go ponownie z dysku, gdy zmieni go inny program (2026-12-15: zapis ustawień z pustym kluczem kasował klucz, Odtwarzacz za Przeglądarką nie znał klucza z późniejszego parowania – Pilot na NUCBOX padł po instalacji paczki). Przy zmianie „kto prowadzi sieć” sprawdź drogę Pilota i filmów przez programy obok.
* Ustawienia zależne od komputera (ścieżki, dyski) nigdy z synchronizacji. Zmiana klucza u użytkownika nie cofa się z kodem.
* Zewnętrzny program uruchamiaj z jego folderem jako bieżącym; WinRing0 blokuje Defender – PawnIO. Narzędzie GUI (wireguard.exe) wołaj tylko, gdy ma co zrobić.
* Schowek Windows – zawsze z ponowieniem (CLIPBRD_E_CANT_OPEN).

**Sieć i serwery**
* Moje serwery = jedna całość: każdy obsługuje każdego użytkownika w imieniu serwera, który ten zna (alias), także przy wyłączonym; wiedza infrastruktury wszystkimi drogami (dom i łącze serwerów), natychmiast po zmianie, zegar tylko jako zapas. Nie pytaj o to – rób.
* Serwer wybieraj „ten, który działa” (nie `FirstOrDefault`). Tunel/plik tym samym adresem i portem co żywe połączenie. Pakiet przekazany (fwd, 127.0.0.1) ≠ adres nadawcy.
* Porty: 41916 Pilot TCP, 41917 filmy, 41918 komunikator, 41919 dom/synchronizacja/Szybki Dostęp (TCP i UDP), 41920–41929 pośrednik (41917–41919 zabronione dla serwera), 41930 API, 41940 Serwer filmów, 41941–41949 Schowek, 41950 Glucose Monitor (wymiana historii między moimi komputerami). Zmiana portu = stary dalej działa; serwer pamięta dawne porty (UPnP).
* Nie polegaj na samych rozgłoszeniach (też wprost i /24, nie co minutę – psuło TV). Odbite UDP: SIO_UDP_CONNRESET.
* Kill Switch / VPN: zawsze cała droga ruchu w domu (LLMNR/mDNS, wagi WFP, reguły WireGuard 0/0 → połówki); nigdy sterowników sieci bez sprawdzonego odinstalowania (sesja dynamiczna WFP). Android „Blokuj połączenia bez VPN” odcina sieć domową – ograniczenie systemu.
* „W domu nie działa, na hotspocie tak” – najpierw filtry operatora/routera (DNS, przyspieszenie sprzętowe GL.iNet psuje hairpin – używać programowego).

**Dźwięk (Audio Balance, Velivo Sonic, lektor)**
* Najpierw tor sygnału od źródła do głośników (głośność Windows/miksera przed filtrem Velivo Sonic), liczby dla cichego/zwykłego/głośnego i skoku między źródłami; dopiero potem DSP. Tylko metody studyjne (BS.1770 / EBU R128, klasyczny kompresor, True Peak), bez własnych eksperymentów; zmiana silnika tylko na zgłoszenie, z symulacją przed i po.
* Regulator nie może mierzyć sygnału po regulacji użytkownika (pętla na wyjściu); funkcja wołana co odświeżenie nie może startować od nowa; każde przełączenie źródła z przenikaniem; linia opóźniająca karmiona też w ciszy. Progi rozpoznawania względne, test na ×1 i ×0,1. Nowa decyzja SI – tylko gdy symulacja daje zysk w liczbach.
* Bezpiecznik ustawiaj na objaw powodowany przez TĘ funkcję. Zanim zbudujesz na istniejącej drodze – sprawdź, czy jest włączona (AbWanted).
* libVLC: format „S16N”/„f32l”; domyślne `file-caching` 1 s; EndReached ≠ koniec dźwięku; dwa VLC w jednym procesie na WASAPI dzielą głośność (lektor na DirectSound). WPF MediaPlayer: domyślnie 0,5, przy 1,0 ciszej – górna granica 0,99. MediaElement nie stosuje obrotu z pliku. Velivo ma własne kodeki (VLC) – nie zależ od kodeków systemu.
* Zmiany brzmienia/silnika mowy bez odsłuchu właściciela – tylko na osobnej gałęzi do próby.

**Wygląd**
* Każde nowe okno/menu/lista: najechanie, zaznaczenie, stan wyłączony, jasny i ciemny motyw, wąskie okno, mała rozdzielczość; po makiecie – odhacz każdy jej element. Nowy element w oknie z układem kolumn – dopisz do Move; nic nie może wymagać przewijania całego okna.
* Okno z okna na wierzchu – z nim jako właścicielem (pytania na wierzchu); tylko jedno okno Topmost naraz; okno z okna modalnego – zamknij modalne. Poprawka wyglądu – od razu we wszystkich podobnych oknach/listach.
* Komunikat „zrobione” tylko z wyniku czynności; stan w oknach z bieżącego sprawdzenia; czerwone tylko porażki; każdy alarm z czynnością naprawy; każde stuknięcie – skutek albo powód.

**Klawiatura**
* Mierz na prawdziwym tekście właściciela (`/tmp/claude-0/kt`), te same reguły Windows i telefon; słowa z Mojego słownika omijają reguły; poprawne słowo nie zmienia końcówki; rozdzielanie + poprawka – limit jednej literówki; hak klawiatury: limit czasu (LowLevelHooksTimeout), spóźniony klawisz tylko raz. Nauka zapisuje to, co ZOSTAŁO w tekście po poprawkach – nigdy wersję sprzed nich (2026-12-22: uczyła się własnej pomyłki „że sklepu”, „że sobą”); przypadki pewne z gramatyki idą przed nauką; słowo sprawdzaj też bez ogonków („soba”). Nowa reguła – najpierw próba na jego prawdziwych tekstach (co zmienia, a co psuje) i na całej liście poprawnych słów (2026-12-22: reguły same robiły błędy – „budowac → budowąc”, „niedziela → nie dzieła”, „pomoc” i „on chce” nie dało się napisać, „dzwiki → dziwki”). Wulgarne słowo nigdy nie jest poprawką ani dokończeniem. Cofnięcie (⌫) częstego słowa bez ogonków (tez, byc) działa tylko raz, nie na zawsze. Liczenie poprawki poniżej 0,25 s (dłużej = Windows przepuszcza klawisz i poprawka przepada).

**Rozmowa z właścicielem**
* Słowa właściciela o tym, co działa/nie działa = fakt; czytaj dokładnie, zanim dopytasz; gdy podaje konkretne wartości – rób dokładnie je. Przyczynę podawaj tylko sprawdzoną („nie wiem, sprawdzam”). Bliskich właściciela nie angażować do testów. Funkcja „po obu stronach” musi działać ze starszą drugą stroną – mów, co zaktualizować.

**Instalatory i budowa – wnioski**
* Skryptu, którego nie mogę uruchomić, nie poprawiam na ślepo kilka razy. PowerShell sprawdzam tu `pwsh` (składnia i przebieg na próbnych plikach), instalatory w wine + Inno Setup 6.4.3 (`env -i`, Xvfb): kompilacja, instalacja, odinstalowanie, czas, dane nietknięte. Programy .NET 4.8 uruchamiam w wine + wine-mono; .NET 10 (Przeglądarka, Odtwarzacz, Komunikator, Audio Balance) tu nie działają. Program ze stałą `VELIVO_SKLEP` (Procesor) uruchamiam z próbnej kopii bez tej stałej – sama kompilacja nie wystarczy (2026-12-30: „pewna” zmiana wyłączyła Procesora przy starcie).
* Plik do `#include` w Inno zaczynaj nagłówkiem sekcji.
* KOPIA TYLKO NA ŻYCZENIE UŻYTKOWNIKA I WG JEGO HARMONOGRAMU: instalator, pakiet, deinstalator i „Odinstaluj Velivo” NIGDY nie robią kopii – mają być szybkie. Harmonogram domyślnie wyłączony. Odinstalowanie: dane zostają, usunięcie tylko po wyraźnym Tak.
* Instalator i program nigdy nie czekają bez limitu na inny program; starą wersję uruchamiaj tylko `ewNoWait` + krótki limit. Deinstalator najpierw zamyka program (`[UninstallRun]` taskkill).
* Rada „uruchom jako administrator” psuje aktualizację; instalacja z hasłem innego konta trafia na tamto konto.
* Ścieżka z polskimi literami = Android nie zbuduje. Numer wersji APK = minuty od 2020. Przed radą usunięcia folderu – `git worktree list` / plik `.git`.

## Programy – zasady stałe

* Odtwarzacz, Przeglądarka, Audio Balance: „jak rakieta” – reakcja od razu, wczytywanie w tle, nic nie blokuje okna. Privacy: cicho w tle.
* `%LOCALAPPDATA%\Velivo` to JEDYNY wspólny folder danych wszystkich programów (`Dane`, `Audio Balance for Windows`, `Poważne błędy`…); nigdy w folderze programu. Wyjątek: Velivo Privacy – własny folder obok. Programy wiedzą o sobie przez `HKCU\Software\Velivo\Programy\<Pid>`.
* **Osobne programy, nie pakiet:** właściciel instaluje każdy program z osobna (Komunikator = serwer i rozmowy, Przeglądarka, Odtwarzacz, Klawiatura…), pełnego Velivo i pakietu nie używa. Każdą funkcję sprawdzaj także w osobnych programach (nie znają kontaktów Komunikatora – wiedza przez `VelivoWspolne`).
* **Klawiatura** to osobny moduł; Przeglądarka, Odtwarzacz i Serwer jej nie mają (`Wariant.MaKlawiature`). Bez nowych list słów – poprawiaj reguły; wyjątek: słownik Hunspell pl_PL.
* **Komunikator:** ma działać jak WhatsApp, ale prywatnie – bez cudzych serwerów, przez domowy pośrednik, szyfrowanie od nadawcy do odbiorcy.
* **Panel administratora:** pełne zarządzanie wszystkimi serwerami, czynności wykonywane naprawdę i w dzienniku; czego nie ma – oznaczone NIE ZAIMPLEMENTOWANE. Plan: `dokumentacja/architektura-panel-administratora.md`. Serwerów może być 2–20, bez wyjątków w kodzie dla nazw.
* **Audio Balance:** własny silnik, bez cudzych modeli i bibliotek dźwięku. Brzmienia nie ruszać bez prośby. Cel domyślny −18 LUFS w MANUAL i −23 LUFS w FULL AUTO (niezależne: `cel`, `cel-auto`); zmiana celu i korektora nie wyłącza FULL AUTO. Cel LUFS jest nadrzędny, SI tylko pomaga go trafić (±6 dB) i nie zmienia ustawień kompresora ani VST3 właściciela. SI liczy obok toru dźwięku i odpoczywa, gdy obciąża (>2 % procesora albo filtr spóźniony >5 razy na minutę). Algorytmy sprawdzaj na prawdziwych nagraniach, także na muzyce.
* **Procesor:** nie pogarsza wydajności bardziej, niż wymaga tryb; bez zbędnych zapisów i procesów pomiarowych. Przywracanie ustawień Windows transakcyjne: cofa tylko to, co sam zmienił.
* **Glucose Monitor** jest w sklepie – nie zmieniać bez wyraźnej zgody.
* **Asystent:** tylko własny silnik Velivo Vox – nie proponować ani nie dokładać Whispera, Vosk, sherpa-onnx, Silero, ECAPA, lokalnych LLM, baz wektorowych ani dyktowania Microsoftu. Do pakietu nie dodawać bez prośby.
* **Orbit – filozofia (właściciel 2026-12-23):** człowiek obsługuje komputer intuicyjnie, a nie uczy się obsługi. Zero założeń (nie zna komputera, Windows, plików); prosty język; nauka przez pokazywanie, bez wrażenia nauki; jedna czynność naraz; każda ważna czynność ma widoczny przycisk i da się ją zrobić pojedynczym lewym kliknięciem – prawy przycisk, przeciąganie i skróty tylko dodatkowo; prostota usuwa bariery, nie ogranicza możliwości i nie traktuje nikogo jak głupszego. Wszystko w kręgach, nic prostokątnego, czcionka Nunito, układ z rzeczy danego użytkownika. Jasny wygląd podstawowy, ciemny w Ustawieniach; koła jako kule ze światłem i cieniem, nie płaskie. Każdy nowy element – także dymki, listy i małe okienka – z tego samego szkła co przyciski w Sterach: delikatnie zaokrąglony, z lustrzanym połyskiem, cienką obwódką i miękkim cieniem (tło `Kolo.TloDymka`, dymek `Listwa.Dymek`); nic płaskiego i prostokątnego, zawsze spójnie (właściciel 2026-12-27). Nazwy i opisy jak najbardziej kosmiczne (Stery, Kosmos, orbita, pokład), ale tylko tam, gdzie od razu wiadomo, o co chodzi (właściciel 2026-12-27).
* **Kapsuła (nazwa właściciela 2026-12-29):** kilka przycisków połączonych w jeden szklany kształt, a każdy działa osobno, także z włączonymi napisami (np. „Wróć” i „Dalej” w Sterach). **Inkubator** to małe pojedyncze przyciski-kółka (np. nad programem). W kulach i przy satelitach kapsuła jest zawsze wygięta równo z kulą, jak litera U (właściciel 2026-12-29: „wszędzie, gdzie to możliwe”); służy do tego `Kapsuly.cs`.
* **Orbit – jedno szkło w Sterach (właściciel 2026-12-29: „na przyszłość trzymaj się tej zasady”):** każdy nowy przycisk i każda kapsuła ma wykończenie jak kule obok: połysk, miękki cień, cienka spokojna obwódka. Mięta tylko tam, gdzie coś znaczy (jesteś tutaj, można użyć), żadnych obwódek w obwódce. Nowy wygląd najpierw na makiecie obok obecnego.
* **Orbit – elipsa (właściciel 2026-12-29: „staramy się trzymać schemat eliptyczny”):** okienka i dymki przy ikonach robimy w elipsie, nie w prostokącie z zaokrąglonymi rogami, z odstępem od ikony, tak żeby niczego nie zasłaniały.
* **Orbit – komunikaty i nauka (właściciel 2026-12-28):** wszystko, co jest albo może być niezrozumiałe, ma prosty komunikat i podpowiedź, co zrobić; ostrzeżenie przed utratą pracy stoi przed przyciskiem, nie po nim. Nowe miejsce w Orbicie = karta w `Przewodnik.cs`, ważna nowa funkcja = lekcja w „Jak to działa”. Każda zmiana w Orbicie od razu zmienia też lekcje, podpowiedzi i „Szybsze sposoby”, których dotyczy (właściciel 2026-12-29).
* **Orbit – pamięć (właściciel 2026-12-28: „mam mieć swoją pamięć Orbit”):** okno rysuje się od razu z tego, co Orbit już wie, a świeży stan sprawdza po cichu w tle i przerysowuje tylko przy zmianie. Pamięć na dysku może być duża, w pamięci komputera ma limity; zostaje tylko na tym komputerze. Orbit nie pokazuje jako istniejącej rzeczy, o której wie, że już jej nie ma.
* **Start z Windows:** każdy program z tą opcją ma też „Uruchamiaj zminimalizowany” (domyślnie włączone, tylko przy starcie Windows; ręczne uruchomienie zawsze otwiera okno) – `StartZWindows.Zminimalizowany`. Wyjątek: Orbit startuje jako pierwszy, na cały ekran.
* **Parowanie** zostaje, jak jest: użytkownik potwierdza kody na telefonie i komputerze.

## Interfejs

* **Prosto dla każdego:** duże, czytelne kafelki i przyciski, jeden sposób na jedną rzecz, bez trybów „dla zaawansowanych” na wierzchu. Pisz dla osoby, która widzi okno pierwszy raz. Stan słowami, najważniejsze na górze.
* **Makieta najpierw**, gdy właściciel o nią prosi; buduję dopiero po „tak”, potem odhaczam każdy jej element.
* **Okna poziome 16:9** (np. 1120×630), układ kolumnami; nic poza ekranem, bez przewijania całego okna (długie listy w swojej ramce). Wąskie okno i mała rozdzielczość też.
* **Tapeta we wszystkich oknach:** `VelivoTlo.Tlo()` – #1E3A5F → #4B2A6B (60 %) → #24553F po skosie, karty półprzezroczyste ciemne; nigdy czarne/szare tło. WinForms – OnPaintBackground z ColorBlend.
* **Widżety przezroczyste:** `VelivoTlo.WidzetTlo`, `WidzetRamka`, `WidzetCien()`.
* **Najechanie, zaznaczenie, stan wyłączony – zawsze własne kolory Velivo**, nigdy domyślne Windows; nigdy zwykły `Button` / `MenuItem` / `ScrollBar` WPF na ciemnym tle bez własnego szablonu.
* Ikony kolorowe rysowane wektorem na kolorowym kółku (WPF nie rysuje kolorowych emoji). Android bez szarych okien systemu. Jasny i ciemny motyw.
* Menu krótkie i pogrupowane, opisy w podpowiedziach.
* **Każda dłuższa lista ma sortowanie** (właściciel 2026-12-22): Najnowsze, Ostatnio dodane, Nazwa A–Z; wybór zapamiętany.
* **Automat, nie pytania:** co program może zrobić sam, robi bez komunikatów; pytanie tylko przy decyzji użytkownika. To, co blokuje działanie (brak portu, starsza druga strona, brak połączenia), pokazuj wyraźnie w oknie, słowami i z czynnością naprawy.
* **Moduły się znają, zero konfiguracji:** korzystaj z tego, co wiedzą inne programy (`src/VelivoWspolne.cs`); stan sprawdzony połączeniem i pokazany w głównym oknie.
* **Dostępne online:** programy z taką funkcją łączą się także poza domem, tym samym portem co Komunikator; kolejne dokładać po pokazaniu listy właścicielowi. Tylko w domu: parowanie i wymiana Glucose Monitor (41950).
* **Język PL i EN** wszędzie: jeden wybór `HKCU\Software\Velivo\Wspolne\jezyk`, potem `language.txt`, potem Windows (`src/Jezyk.cs`). Moduły `Tr("…")` + `Teksty.cs`; Velivo i Komunikator `L.T` + `src/Lang.cs`. Tekst porównywany w kodzie albo zapisywany jako stan zostaje po polsku.
* Zmiany Filmów i TV opisz w `dokumentacja/instrukcja-filmy-tv.md` (+ `-notatki.md`), telefonu – w `instrukcja-telefon.md` (PL i EN).

## Gałęzie i wysyłka

* Pracuję na `ekosystem-1.24`; nowych gałęzi nie tworzę bez prośby. `main` jest publiczna (push publikuje) – scalam tylko na polecenie „scal” i po zielonych testach, bez force-push, rebase i amend.
* Przed wysłaniem: kompilacja bez błędów, każdy napis ma tłumaczenie (`SlownikTests`), test komentarzy `//`, `git diff`, brak danych prywatnych.

## Budowa u właściciela

Wersja wszystkich programów: 1.24. **1.24** = wspólny .NET, **1.24-NET** = wbudowany .NET. Zawsze podaję gotowy blok PowerShell (nie cmd):

```
cd "D:\Velivo 1.24 folder dla claude"
git checkout -f ekosystem-1.24
git pull origin ekosystem-1.24
$env:VELIVO_JAVA = "C:\Users\andro\.jdks\jbr-21.0.11"      (tylko gdy buduje Android)
<polecenie z tabeli>
```

| Co | Polecenie |
|---|---|
| Jeden moduł (Kopia, Schowek, Centrum, Procesor, Monitor, Kursory, Firewall, Privacy, Echo Sync, Glucose, Asystent, SaveVault, GameCache, GamingMachine, Orbit) | `.\zbuduj-<program>.ps1` – jedna wersja, do obu folderów (Asystent do `1.24`) |
| Odtwarzacz, Przeglądarka, Klawiatura, Serwer, Komunikator | `.\zbuduj.ps1 -Tylko <X> -WspolnyNet` = tylko 1.24 (do testu); `.\zbuduj.ps1 -Tylko <X>` = obie wersje, 1.24 i 1.24-NET |
| Audio Balance | `.\zbuduj-audiobalance.ps1 -WspolnyNet` (1.24); bez = 1.24-NET |
| APK | `.\zbuduj-wszystko.ps1 -Przegladarka / -OdtwarzaczAndroid / -Klawiatura / -Komunikator / -SchowekAndroid / -Straznik` |
| Paczka do Microsoft Store | `.\zbuduj-sklep.ps1 -Program <X>` (`-Materialy` – same opisy i obrazy) |
| Całość | `.\zbuduj-komplet.ps1` (`-Sklep` – także Velivo Sonic i paczki do sklepu) |
| Naprawa na każdy komputer | `Velivo-Napraw-Wszystko-1.24.exe` (`pakiet/installer-napraw.iss`), powstaje w budowie całości |

* **Do testu po poprawce:** tylko zmieniony program, wersja 1.24 (+ jego APK, gdy zmienił się Android). **Po testach, do wydania:** obie wersje, najpierw 1.24, potem 1.24-NET. Całość tylko na wyraźne polecenie. Budowa jednego programu nie rusza pakietu – pakiet powstaje tylko w budowie całości albo `zbuduj-pakiet.ps1` (właściciel 2026-12-22).
* Przed podaniem komendy sprawdzam w skrypcie, co powstanie i gdzie trafi. W odpowiedzi nazwy konkretnych instalatorów.
* Gotowe pliki trafiają same do `D:\! Wspólny folder Velivo-wymiana\Velivo-wydania`: `1.24`, `1.24-NET`, `android`, `Velivo Sonic` (do sklepu – patrz „Microsoft Store”). Mają tam być zawsze ostatnie wersje.
* Komputery właściciela: NUCBOX i RYZENMIC – serwery, HP – serwer Jellyfin, laptop, CHUWI (zapas). Po zmianie piszę, co zainstalować na którym.
* Zmiana `src/Rozmowa/*.html` → Windows + APK Przeglądarki, Klawiatury i Komunikatora.

## Microsoft Store

* W sklepie albo wysłane: Echo Sync, Schowek, Komunikator (Messenger), Media Player, Audio Balance, Glucose Monitor – stan i Store ID w `dokumentacja/historia-i-pomysly.md` i `sklep/<Program>/tozsamosc.txt`.
* Na razie wszystko bezpłatne. Przy „sklep” bez dopisku pytam: płatna, bezpłatna czy obie. Płatne tylko do `Velivo-wydania-z licencjami\Sklep\<Program>` – nigdy nie mieszać.
* **Wszystko do sklepu zawsze w `D:\! Wspólny folder Velivo-wymiana\Velivo wersje do sklepu\<Program>`** (właściciel 2026-12-23: „co do sklepu zawsze tu ma trafiać”) – paczka, instalator, opis, polityka, obrazy; odświeża go sam `zbuduj-sklep.ps1`. W rozmowie podaję tylko ten folder, nigdy `Velivo-wydania\Sklep` (robocza kopia skryptu).
* Po zmianie programu ze sklepu aktualizuję `sklep/<Program>/do-wklejenia.txt` (PL i EN) i zrzuty (5 PL + 5 EN, 1920×1080, bez prywatnych danych).
* **Orbit w sklepie (właściciel 2026-12-29, na czas wysyłki):** opis dla testerów Microsoftu zaczyna się od tego, że Orbit zastępuje cały pulpit, a przycisk „Wróć do zwykłego Windows” na górze zawsze z niego wyprowadza.
* Limity Partner Center: „Product features” – najwyżej 20 pól po 200 znaków; opis 10 000 znaków.
* Glucose Monitor: przed wysyłką właściciel wpisuje konto testowe LibreLinkUp w notatkach w Partner Center (nigdy do repozytorium).
