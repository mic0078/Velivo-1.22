# Velivo Vox – plan (2026-12-22)

Zasada właściciela: „bez przesady, na podstawowym poziomie zrozumienia”. Własny kod, bez żadnych dodatków z zewnątrz – tylko nasz silnik (właściciel 2026-12-22). Każdy etap: pomiar → zgoda → budowa → próba właściciela.

| Część | Co jest | Czego brakuje |
|---|---|---|
| Słuch | własny (`Sluch.cs`): zdania nagrane głosem użytkownika, bez internetu | dowolne nowe słowa (tytuły) – trzeba raz wpisać |
| Czyj głos | słowo „Velivo” + wysokość + barwa głosu + porównanie z głośnikami | nagranie głosu właściciela odtworzone z telefonu – nie do odróżnienia, dlatego czynności groźne z potwierdzeniem |
| Rozumienie | przykłady + własna mała AI, uczy się z poprawek | cel 95 % na nowych zdaniach (jest 87 %) |
| Mowa | głos Velivo, przerywany głosem użytkownika | – |
| Czynności | filmy, kanały, okna, foldery, głośność, cukier, poczta, telefon, SOS | – |
| Pamięć | nauczone polecenia | „zapamiętaj, że…”, „co mówiłem o…” |
| Języki | polski albo angielski (wybór) | samo rozpoznanie języka zdania |

## Kolejność
1. Podstawy: budzi się tylko na „Velivo”, „stop”, przerywanie. (kod gotowy, próba właściciela)
2. Dziennik z prawdziwej mowy właściciela → nauka Voxa.
3. Szybkość mowy: dłuższe czekanie, gdy ktoś mówi wolno.
4. Prosta pamięć: „zapamiętaj, że…” (tylko na tym komputerze, zaszyfrowana, z listą do usuwania).
5. Dalej etapy A–D niżej (specyfikacja właściciela: Velivo Vox zostaje podstawą, uczy się użytkownika).

## Analiza obecnego Velivo Vox (z kodu, 2026-12-22)

**Jak rozpoznaje.** Trzy różne rzeczy:
- `Slowo.cs` (własne): słowo „Velivo” i nagrane polecenia – porównanie dźwięku z nagraniami użytkownika, wysokość i barwa głosu. Zna tylko to, co nagrano.
- Zdania → tekst: własne (`Sluch.cs`) – tylko te, które użytkownik raz nagrał. Dyktowanie Windows i Vosk usunięte 2026-12-22.
- `Vox.cs`, `VoxAi.cs`, `VoxNauka.cs` (własne): tekst → znaczenie. Przykłady + trzy małe sieci uczone na komputerze użytkownika (2–3 s).

**Czy da się dodać uczenie.** Tak, w dwóch miejscach: poprawianie tekstu przed zrozumieniem (pamięć korekt) i zdania użytkownika w nauce sieci (już działa).

**Dane głosowe.** Nagrań dźwięku nie ma na dysku. Są cechy (widmo, wysokość, barwa): `velivo-wzor.bin`, `velivo-nie.bin`, `zdanie-*.bin`. Nauczone zdania: `moje-polecenia.json`. Wszystko w `%LOCALAPPDATA%\Velivo\Asystent`, niezaszyfrowane. `dziennik.log` zawiera jawnym tekstem to, co usłyszał.

**Czego brakuje do specyfikacji właściciela:** pamięć korekt, własne nazwy, pamięć rozmów, szyfrowanie.

## Etapy rozwoju (każdy: zgoda → budowa → próba)

**A. Pamięć korekt.** „źle, powiedziałem …” → para: co usłyszał / co powiedziałeś + brzmienie. Stosowana dopiero, gdy ta sama poprawka padła 2 razy albo została potwierdzona „tak”; użyta źle i poprawiona z powrotem – znika. Porównanie po brzmieniu i sąsiednich słowach, nie zwykła zamiana.
**B. Twoje nazwy.** Programy, kanały, filmy, osoby i foldery z komputera + słowa i zwroty z klawiatury Velivo. Niejasne słowo dopasowane do tego, czego naprawdę używasz; częstsze ma pierwszeństwo.
**C. Pamięć.** „zapamiętaj, że…”, „co wiesz o…”, „zapomnij…”; krótka historia rozmów (data, temat, zdanie) z wyszukiwaniem po słowach i dacie: „to urządzenie, o którym wczoraj mówiliśmy”. Nowa informacja zastępuje starą. Zaszyfrowane kontem Windows, lista do przeglądania i usuwania.
**D. Nauka tylko z zatwierdzonych danych.** Sieć uczy się z poleceń potwierdzonych, nie z przypadkowych słów; przed podmianą sprawdzian na stałych zdaniach – gorsza wersja nie wchodzi, poprzednia zostaje.
**Nie do zrobienia własnym małym silnikiem:** zamiana dowolnej polskiej mowy na tekst (takie modele uczy się na tysiącach godzin nagrań). Vox może z czasem przejąć stałe polecenia, nie wszystkie zdania.

## Stan i dalsza kolejność (2026-12-22)

1. Nauka głosu i pamięć poprawek – zbudowane (`Nauka.cs`, `Skarbiec.cs`), niesprawdzone na Windows.
2. Samodzielność bez myszy i klawiatury.
3. Prosta pamięć („zapamiętaj, że…”).
4. Kontekst („a teraz ciszej”).
5. Własne nazwy: programy, kontakty i słownik klawiatury Velivo.

Prostota okna zostaje bez zmian.
