# Velivo – moduły i ich możliwości

**Autor:** MichAel, z pomocą Claude · **Stan:** 2026-11-30 · Wersje: 1.22 (z wbudowanym .NET) i 1.23 (wspólny .NET 10)

Velivo to zestaw prywatnych programów na Windows i Androida. Wszystkie moduły znają się same (sparowane = zaufane), działają w domu i poza domem przez **własne serwery** – bez cudzych chmur i bez ustawiania portów.

---

## Spis

1. [Velivo (pełne)](#1-velivo-pełne)
2. [Velivo Przeglądarka](#2-velivo-przeglądarka)
3. [Velivo Odtwarzacz – filmy i TV](#3-velivo-odtwarzacz--filmy-i-tv)
4. [Velivo Komunikator](#4-velivo-komunikator)
5. [Velivo Klawiatura](#5-velivo-klawiatura)
6. [Velivo Audio Balance + Velivo Sonic](#6-velivo-audio-balance--velivo-sonic-by-michael)
7. [Velivo Procesor](#7-velivo-procesor)
8. [Velivo Schowek](#8-velivo-schowek)
9. [Velivo Kopia](#9-velivo-kopia)
10. [Velivo Firewall](#10-velivo-firewall)
11. [Velivo Monitor](#11-velivo-monitor)
12. [Velivo Kursory](#12-velivo-kursory)
13. [Velivo Centrum](#13-velivo-centrum)
14. [Serwer Velivo](#14-serwer-velivo)
15. [Aplikacje na telefon](#15-aplikacje-na-telefon-android)
16. [Jak moduły współpracują](#16-jak-moduły-współpracują)

---

## 1. Velivo (pełne)

Wszystko w jednym programie: przeglądarka, odtwarzacz filmów i TV, komunikator (z serwerem), klawiatura i synchronizacja.

- **Synchronizacja między komputerami** – ulubione, historia, Szybki Dostęp, ustawienia; w domu (sieć lokalna) i przez internet, szyfrowane kluczem grupy.
- **Profile** – osobne dane dla różnych osób.
- **Zasobnik** – działa w tle, startuje z Windows.

## 2. Velivo Przeglądarka

Przeglądarka oparta na WebView2 (silnik Edge), nastawiona na prywatność.

- **Blokada reklam i śledzenia**, ostrzeżenia przed oszustwami (fałszywe sklepy, podszywanie).
- **Tryb bankowy** – osobne okno, sejf na dane karty, wpisywanie danych karty w formularze płatności (także Worldpay).
- **Czytanie stron głosem** – Piper, Supertonic albo głos Windows.
- **Okienko filmu na wierzchu** – YouTube i inne filmy w małym oknie nad innymi programami, pełny ekran, powrót do karty.
- **Szybki Dostęp** – kafelki ulubionych stron, wspólne z telefonem.
- **Podgląd PDF** (PDF.js).

## 3. Velivo Odtwarzacz – filmy i TV

Odtwarzacz na własnych kodekach (VLC) – odtwarza wszystko, niezależnie od kodeków Windows.

- **Biblioteka filmów** – 📚 wspólna i 🔒 własna, plakaty, opisy, „oglądaj dalej”, ulubione.
- **Jellyfin** – kilka serwerów naraz, strumień albo plik z dysku, w domu i przez internet.
- **Telewizja (IPTV)** – listy kanałów, program TV (EPG), „co teraz leci”, ulubione, grupy, aktualizacja listy wg harmonogramu.
- **Nagrywanie TV** – ręcznie i zaplanowane.
- **Napisy i lektor AI** – lektor czyta napisy (Supertonic M1 / F1 PL i EN, Piper, Windows), kolejka kwestii bez urywania, głośność i tempo lektora.
- **Kanapa** – widok na telewizor: duże kafelki, sortowanie, gatunki, „🎲 Co dziś”, obsługa kontrolerem (XInput).
- **Pilot** – sterowanie odtwarzaczem z telefonu (listy kanałów i filmów z plakatami, program TV).
- **Odtwórz na / Oglądaj razem** – film na innym komputerze Velivo.
- **Pasek sterowania** – dopasowuje się do rozmiaru okna, ulubione, przesunięcie dźwięku (J/K).

## 4. Velivo Komunikator

Prywatny komunikator jak WhatsApp – **bez cudzych serwerów**, szyfrowanie od nadawcy do odbiorcy.

- **Wiadomości, pliki, zdjęcia, filmy, głosówki** (z falą jak w WhatsApp, „odsłuchana” 🎧).
- **Stan wiadomości** – znak Velivo: czeka na serwerze / w drodze / dostarczona / przeczytana.
- **Odpowiedzi, reakcje, przekazywanie**, przesunięcie dymka = odpowiedz.
- **Rozmowy głosowe i wideo** (WebRTC, własny TURN), napisy na żywo dla niesłyszących.
- **Pomoc zdalna** – pokazywanie ekranu i sterowanie (Windows ↔ Windows, telefon).
- **Grupy**, lokalizacja 📍, bąbelki rozmów (pulpit Windows i Android).
- **Własne serwery** (2–20): skrzynka 📬 dla nieobecnych, zastępstwo przy wyłączonym serwerze (także porty przez UPnP), wspólne kontakty i klucze, jedna całość.
- **Panel administratora** – zarządzanie wszystkimi serwerami (polecenia, dziennik, kopie, konta, klucze sprzętowe, API).
- **Konto numerem telefonu i PIN-em**, kopia na serwerach, przywracanie na nowym telefonie.
- **Dodawanie kontaktów** – ktoś obok, link „Mój adres”, zaproszenie, polecanie znajomych.

## 5. Velivo Klawiatura

Te same reguły na Windows i telefonie.

- **Autokorekta po polsku** – do 2 pomyłek sama, większe jako propozycje; nie zmienia dobrych słów (odmiany, formy rozkazujące).
- **Sklejone i rozdzielone słowa**, przecinek przed „że”, „na prawdę” → „naprawdę”, częste słowa wygrywają z rzadkimi.
- **Pisanie przesuwaniem palca** (telefon).
- **Uczy się** – Mój słownik, cofnięte poprawki, częste słowa i frazy; zaszyfrowane na urządzeniu.
- **Pasek propozycji** – 6 propozycji, dokończenia, ➕ dodaj słowo.
- **Brajl** i ułatwienia dostępu (telefon).

## 6. Velivo Audio Balance + Velivo Sonic by MichAel

Cały dźwięk Windows (gry, filmy, muzyka, przeglądarka) wyrównany i poprawiony.

- **Velivo Sonic** – własny, autorski silnik dźwięku: filtr Windows (APO) wpięty w głośniki i słuchawki. Bez wirtualnego kabla, bez przełączania urządzeń, stałe opóźnienie 30 ms; gdy Audio Balance nie działa – dźwięk gra bez zmian (nigdy cisza).
- **Wyrównywanie głośności (LUFS)** – Auto / Tylko szczyty, siła (Lekko, Normalnie, Noc), cel LUFS.
- **Kompresor wstępny** – gotowe ustawienia (Film / kino, Noc, Bardzo ciche filmy, Delikatnie), własne ustawienia dla każdego programu.
- **Wyraźne dialogi**, **korektor 10 pasm**, **bardzo ciche nagrania** (podbicie do +12 dB).
- **Wtyczki VST3** przed Audio Balance.
- **Nagrywanie** dźwięku po poprawkach (WAV 32-bit), **poprawianie plików** (WAV, MP3, FLAC, M4A).
- **Współpraca z Velivo** – wskaźniki w Velivo, film zgrany z obrazem, lektor wstrzymuje pomiar.
- **Widżet** na pulpicie, ikona z animowanymi słupkami.
- Ograniczenie: na razie stereo 48 kHz (inne ustawienia – dźwięk bez zmian).

## 7. Velivo Procesor

Sam dobiera moc procesora – szybko, gdy trzeba, cicho i chłodno, gdy można.

- **Tryby:** Auto, Cichy, Zrównoważony, Turbo, Wstrzymaj (steruje inny program), Windows.
- **AI (głosowanie)** – nauka skutków, profil programu, przewidywanie obciążenia, pora dnia; każdy głos ma trafność.
- **SI** – bandyta kontekstowy LinUCB: cała sytuacja naraz (procesor, karta, dysk, RAM, temperatura, bateria).
- **Rozpoznaje pracę zleconą** (budowa, kompilacja z terminala) – nie dławi jej.
- **ProBalance** – programy w tle nie przycinają tego, z czym pracujesz.
- **Tryb gry**, **karta graficzna** (NVIDIA, AMD, Intel), **temperatura** (PawnIO), limit temperatury.
- **Okno „Jak myśli AI”** – co który głos mówi i dlaczego, nauka programów.

## 8. Velivo Schowek

- **Wspólne foldery** – te same pliki na wielu komputerach, zmiany w obie strony.
- **Lustro** – źródło to prawda, cele są jego kopią w czasie rzeczywistym; usunięte trafia do Kosza celu (30 dni).
- **Schowek** między komputerami, przeciąganie plików z postępem na dymkach.
- **W domu i przez internet** – bez ustawiania: UPnP, port serwera Velivo, pośrednik; szyfrowanie z kluczem sesji (ECDH).

## 9. Velivo Kopia

- Kopie zapasowe wszystkich danych Velivo według harmonogramu, w tle, z autostartem.
- Przywracanie z Velivo Centrum.

## 10. Velivo Firewall

- Zapora: które programy mogą korzystać z internetu, czytelne okno zamiast ustawień Windows.

## 11. Velivo Monitor

- Pomiar komputera na żywo: procesor, pamięć, dysk, sieć, temperatura.

## 12. Velivo Kursory

- Własne kursory myszy Velivo.

## 13. Velivo Centrum

- Jedno miejsce na wszystkie programy Velivo: uruchamianie, menu kontekstowe dla każdego programu, aktualizacje, przywracanie kopii, „Odinstaluj Velivo”.

## 14. Serwer Velivo

- Serwer filmów w domu: seriale w sezonach, znaczek Lektor / Napisy PL.
- Serwer komunikatora (pośrednik) – wbudowany w Velivo i Komunikator.

## 15. Aplikacje na telefon (Android)

| Aplikacja | Co potrafi |
|---|---|
| **Velivo** (przeglądarka pełna) | przeglądarka, filmy i TV, Jellyfin, Pilot do komputera, Szybki Dostęp |
| **Velivo Komunikator** | ten sam komunikator co na Windows, bąbelki, konto numerem i PIN-em |
| **Velivo Klawiatura** | ta sama klawiatura co na Windows, przesuwanie palcem, brajl |

## 16. Jak moduły współpracują

- **Sparowane = zaufane** – jeden klucz grupy dla wszystkich moich urządzeń.
- **Wspólna pamięć modułów** – adres domu, port serwera; moduły wiedzą o sobie bez konfiguracji.
- **Własne serwery** – kilka naraz, wymieniają się danymi, zastępują się przy awarii.
- **Bez cudzych chmur** – dane zostają u Ciebie.

---

Biblioteki innych autorów i ich licencje: [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) · Licencja Velivo: [LICENSE](../LICENSE)
