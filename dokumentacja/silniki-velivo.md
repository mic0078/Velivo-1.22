# Autorskie silniki Velivo: Velivo Sonic i Velivo Procesor

**Właściciel i autor:** Velivo Labs - MichAel (github.com/mic0078)
**Stan dokumentu:** 15 grudnia 2026
**Prawa:** © 2026 Velivo Labs - MichAel. Wszelkie prawa zastrzeżone (zobacz `LICENSE` i `TRADEMARKS.md`).

Ten dokument opisuje oba autorskie silniki Velivo: skąd się wzięły, z czego się składają, co jest częścią autora, a co pochodzi od innych, i jak są chronione. Dowodem dat i autorstwa jest historia zmian tego repozytorium (git): każda zmiana ma datę, autora i treść.

---

## 1. Velivo Sonic – silnik dźwięku

### 1.1 Skąd się wziął
Pomysł autora: dźwięk w domu (filmy, telewizja, muzyka) ma mieć stałą, wygodną głośność bez ciągłego sięgania po pilota. Nie chodzi o głośność ustawioną na sztywno, tylko o regulację dopasowaną do treści. Gotowe programy (płatny AudioBalance z wirtualnym kablem VB-Cable, Dolby) zostały przesłuchane i z nich wyciągnięto wnioski. Silnik Velivo Sonic jest jednak napisany od zera, bez cudzych modeli i bibliotek dźwięku.

### 1.2 Daty (z historii zmian)
| Część | Pierwsza zmiana | Ostatnia zmiana (stan dokumentu) |
|---|---|---|
| Silnik pomiaru i regulacji (`src/AudioBalanceDsp.cs`) | 2026-11-09 | 2026-12-14 |
| Kompresor wstępny (`src/AudioBalanceDynamics.cs`) | 2026-11-15 | 2026-12-12 |
| Program Velivo Audio Balance for Windows (`audio-balance-windows/`) | 2026-11-15 | 2026-12-15 |
| Filtr Windows Velivo Sonic (APO, `audio-apo/`) | 2026-11-30 | 2026-12-15 |

### 1.3 Z czego się składa
1. **Filtr Windows (APO), C++:** `audio-apo/Filtr/VelivoApo.cpp`. Wpina się w prawdziwe głośniki jako efekt urządzenia, bez wirtualnego kabla. Przez wspólną pamięć („most”) oddaje dźwięk do Audio Balance i odbiera przetworzony. Gdy Audio Balance nie zdąży, przepuszcza oryginał w tej samej głośności, więc nigdy nie ma ciszy ani trzasku. Potwierdzony przez autora na 4 komputerach.
2. **Instalator filtra:** `audio-apo/Instalator/`. Rejestruje filtr z kopią ustawień urządzenia i przywraca je przy usunięciu.
3. **Pomiar głośności:** ITU-R BS.1770-4 / EBU R128 (K-weighting, LUFS chwilowy 400 ms, krótkookresowy 3 s, zintegrowany z bramkami), True Peak przez 4× nadpróbkowanie.
4. **Regulacja:** powolny wyrównywacz poziomu do celu LUFS, kompresor z miękkim kolanem, limiter True Peak z wyprzedzeniem. Pomiar steruje osobnym procesorem dynamiki, więc nie jest prostą normalizacją.
5. **Kompresor wstępny i korektor:** RMS/Peak, ekspander, Mix, korektor 10 pasm z brzmieniami.
6. **SI Velivo Sonic:** `audio-balance-windows/AbSi.cs`, własny model bez plików z zewnątrz. Rozpoznaje mowę, muzykę, efekty i ciszę. Liczy obok toru dźwięku, w osobnym wątku. Ma bezpiecznik: przy przeciążeniu wyłącza się do końca sesji. Uczy się z napisów filmu i pamięta cel głośności dla programu, filmu i kanału.
7. **Pamięć źródeł i Full Auto:** nauka głośności każdego źródła, tryb w pełni automatyczny (`AbAuto.cs`).

### 1.4 Co pochodzi od innych
- **Normy pomiaru:** ITU-R BS.1770-4 i EBU R128. To publiczne normy, z których korzysta każdy; Velivo Sonic ich nie „posiada”.
- **NAudio:** biblioteka do obsługi urządzeń dźwięku w Windows (licencja MIT). Służy tylko do dostępu do urządzeń, nie przetwarza dźwięku.
- **Wtyczki VST3:** to wtyczki użytkownika. Velivo Sonic tylko je uruchamia.
- **Pełna lista:** `THIRD-PARTY-NOTICES.md`.

---

## 2. Velivo Procesor – silnik zarządzania procesorem i kartą graficzną

### 2.1 Skąd się wziął
Autor kupił komputer NUCBOX M5 Plus i jego wentylator był za głośny: przy komponowaniu muzyki i przy oglądaniu filmów. Windows nie rozpoznawał dobrze tego sprzętu, a jego ustawienia zasilania są stałe i takie same dla każdego komputera. Autor napisał więc własny program, **CPU Manager** (skrypty PowerShell, 40 wersji sprawdzanych na jego komputerach). Z niego wyrósł silnik Velivo Procesor. Zasada: tyle prądu, ile naprawdę potrzeba – pełna moc, kiedy praca tego wymaga, najniższa, kiedy wystarczy.

### 2.2 Daty (z historii zmian)
| Część | Data |
|---|---|
| CPU Manager (PowerShell, 40 wersji) | ok. rok przed Velivo Procesor (wg autora) |
| Velivo Procesor (`velivo-procesor/`), pierwsza zmiana | 2026-11-22 |
| Stan dokumentu | 2026-12-15 (146 zmian) |

Wnioski z CPU Manager są opisane w kodzie (komentarze „CPU Manager v40”): hierarchia decyzji, przerwa przed powrotem do trybu Cichy, nauka skutków, głosowanie trybów.

### 2.3 Z czego się składa
1. **Silnik decyzji (`Silnik.cs`):** pomiar i decyzja co sekundę. Hierarchia: temperatura → wczytywanie → obciążenie / gra na karcie → znany program → spoczynek. 20 s przerwy przed powrotem do Cichego, żeby tryby nie skakały.
2. **SI (`Si.cs`):** uczy się przez pierwsze 300 s, potem ocenia, który tryb pasuje, i głosuje razem z algorytmem.
3. **Przewidywanie (`Uczenie.cs`):** obciążenie za 5 s, pora dnia, głosowanie metod.
4. **Nauka programów:** ile mocy naprawdę potrzebuje każdy program.
5. **Ustawienia Windows zmieniane co sekundę:** stan procesora min/max, limit zegara, Turbo Boost, EPP, rdzenie wydajne i oszczędne (Intel), progi reakcji, parkowanie rdzeni. Zmiany są transakcyjne: program wie, co sam zmienił, i przywraca to po wyłączeniu. Ustawienie zmienione później przez użytkownika zostaje.
6. **AMD Ryzen (`AmdSilnik.cs`):** limity mocy STAPM, Fast, Slow i temperatury przez sterownik PawnIO. W trybach Cichy i Zrównoważony w granicach fabrycznych, w Turbo wyżej.
7. **Karta NVIDIA (`Nvidia.cs`, `OknoGpu.cs`):** górny zegar i limit mocy według użycia i docelowej temperatury, razem z procesorem. Także w laptopach.
8. **Temperatura procesora (`PawnTemp.cs`):** Intel i AMD przez PawnIO.
9. **Tryb gry i porządek programów w tle (`TrybGry.cs`, `ProBalance.cs`).**

### 2.4 Wynik zmierzony przez autora
Intel Core i7-10750H z kartą NVIDIA, ta sama lekka praca, średnia z 4 minut:
- **Zwykła zrównoważona praca:** 3,17 GHz, 53 °C, wentylator przyspiesza.
- **Velivo Procesor (Auto):** 1,40 GHz, 48 °C, wentylator prawie niesłyszalny.

Na laptopie z GeForce RTX 3070 Laptop gry są płynne, a wentylator spokojny.

### 2.5 Co pochodzi od innych
- **PawnIO (namazso):** podpisany sterownik dostępu do sprzętu (rejestry procesora). To tylko „drzwi” do sprzętu: o tym, co i kiedy zmienić, decyduje silnik Velivo.
- **NVML (NVIDIA):** biblioteka sterownika karty NVIDIA, do odczytu i ustawień karty.
- **Interfejs zasilania Windows:** publiczne funkcje Windows (PowrProf).
- **Wiedza o parametrach AMD:** numery poleceń sprzętu poznane z dokumentacji i z otwartego programu RyzenAdj (opis w `dokumentacja/velivo-procesor-silnik-amd-intel.md`). Kodu RyzenAdj nie skopiowano.

---

## 3. Ochrona – co jest zastrzeżone i jak

### 3.1 Co chroni prawo autorskie
- **Kod źródłowy i programy** obu silników, ich dokumentacja, opisy, wygląd i ikony. Ochrona powstaje sama, z chwilą napisania, bez rejestracji.
- **Licencja (`LICENSE`):** bez wiedzy i pisemnej zgody autora nie wolno silników wykorzystywać, kopiować, przenosić do innych programów, przerabiać ani rozpowszechniać.

### 3.2 Czego prawo autorskie nie chroni – uczciwie
- **Sam pomysł, algorytm ani metoda działania** (np. „zmieniać plan zasilania co sekundę według obciążenia”) nie są chronione prawem autorskim. Mówi to polska ustawa (art. 1 ust. 2¹) i prawo brytyjskie. Ktoś może napisać od zera własny program działający podobnie i nie złamie licencji. Nie wolno mu jedynie użyć Twojego kodu.
- **Metodę chroni dopiero patent.** Jest drogi (tysiące złotych / funtów) i wymaga, żeby rozwiązanie nie było wcześniej publiczne.
- **Kod jest publiczny.** Repozytorium `mic0078/Velivo-1.22` na GitHub jest publiczne, więc każdy może kod przeczytać. Licencja zakazuje jego użycia, ale nie ukrywa go. Żeby kod nie był widoczny, repozytorium trzeba ustawić jako prywatne. Uwaga: polityki prywatności programów publikują się z niego przez GitHub Pages.

### 3.3 Nazwy
- „Velivo”, „Velivo Sonic”, „Velivo Procesor” i logo Velivo są oznaczeniami autora (`TRADEMARKS.md`). Pierwsze użycie dokumentuje historia zmian i sklep Microsoft.
- **Pełną ochronę nazwy daje rejestracja znaku towarowego:** w Wielkiej Brytanii UK IPO (od ok. 170 £ za jedną klasę), w Unii Europejskiej EUIPO (od ok. 850 € za jedną klasę). Bez rejestracji nazwa jest chroniona słabiej (w Wielkiej Brytanii przez „passing off”, trzeba wykazać renomę).

### 3.4 Dowody autorstwa – gdzie są
1. **Historia zmian repozytorium:** każda zmiana z datą (git, GitHub).
2. **Podpis w programach:** właściwości plików .exe i .dll („Velivo Labs - MichAel”), filtr Velivo Sonic (`VelivoApo.rc`), instalatory (AppPublisher).
3. **Microsoft Store:** wydawca „Velivo Labs - MichAel”, daty certyfikacji (Echo Sync, Schowek; Audio Balance, Glucose Monitor i Procesor w przygotowaniu).
4. **Ten dokument, `LICENSE` i `TRADEMARKS.md`.**

### 3.5 Gdy ktoś użyje kodu bez zgody
1. Zachowaj dowód: zrzut, adres, data.
2. Zgłoś naruszenie tam, gdzie kod opublikowano. GitHub ma formularz DMCA (github.com/contact/dmca), Microsoft Store ma formularz zgłoszenia naruszenia praw.
3. Przy większej sprawie: prawnik od własności intelektualnej.

---

*Ten dokument nie jest poradą prawną. Opisuje stan programów i ogólne zasady prawa autorskiego; w konkretnej sprawie decyduje prawnik.*
