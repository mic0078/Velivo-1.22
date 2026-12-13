# Velivo Schowek – zgłoszenie do Microsoft Store (krok po kroku)

1. **Partner Center → Apps and games → + New product → MSIX or PWA app** → nazwa **Velivo Schowek** → Reserve.
   Potem w tym programie: **Product management → Product identity / Manage app names → Reserve another name** → **Velivo Clipboard** (nazwa angielska – paczka ma obie: polski Windows pokazuje „Velivo Schowek”, angielski „Velivo Clipboard”; obie muszą być zarezerwowane, inaczej sklep odrzuci paczkę).
2. W nowym programie: **Product identity** → przepisz do pliku `sklep\Schowek\tozsamosc.txt`:
   ```
   Name=… (Package/Identity/Name)
   Publisher=CN=… (Package/Identity/Publisher – ten sam co Echo Sync)
   PublisherName=Velivo Labs - MichAel
   ```
3. Zbuduj pakiet (PowerShell w `D:\Velivo 1.24 folder dla claude`): `.\zbuduj-sklep.ps1 -Program Schowek`
   → `build\sklep\Schowek\Velivo-Schowek-1.24.N.0.msix` (kopia w `Velivo-wydania\Sklep\Schowek`).
4. **Start your submission**:
   - **Pricing and availability:** Free, rynki: wszystkie (albo Polska + Wielka Brytania), widoczność: dostępny i wyszukiwalny.
   - **Properties:** kategoria *Productivity* (albo *Utilities & tools*), Privacy policy URL: `https://mic0078.github.io/Velivo-1.22/polityka-prywatnosci.html`.
   - **Age ratings:** ankieta IARC – brak treści dla dorosłych, program wymienia pliki tylko między urządzeniami użytkownika (nie jest czatem z obcymi).
   - **Packages:** wgraj plik `.msix` z kroku 3.
   - **Store listings:** Polski (pl-PL) – nazwa **Velivo Schowek**, English (en-US) – nazwa **Velivo Clipboard**; teksty z `do-wklejenia.txt`, grafiki z folderu `obrazy-sklep` (pl-… dla polskiego, en-… dla angielskiego), zrzuty ekranu (min. 1, najlepiej 4: okno z folderami, schowek, telefon, ustawienia), logo 300×300 z `Assets` w razie potrzeby.
   - **Submission options → Notes for certification:** blok „Notes for certification” z `do-wklejenia.txt`.
5. **Submit to the Store.** Certyfikacja trwa zwykle 1–3 dni robocze.

## Czym wersja ze sklepu różni się od wersji z instalatora Velivo
- Zapora: reguła dla portu 41914 jest w pakiecie (Windows nie pyta).
- Start z Windows: przez zadanie pakietu (włącz/wyłącz w programie albo w Ustawieniach Windows → Aplikacje → Uruchamianie).
- Dane i ustawienia są prywatne dla pakietu – nie łączą się z innymi programami Velivo na tym samym komputerze (Velivo Centrum nie widzi wersji ze sklepu). Na komputerze z pakietem Velivo instaluj Schowek z instalatora Velivo, nie ze sklepu.
- Brak polecenia „Kopiuj na moje urządzenia” w menu Eksploratora (dodaje je instalator Velivo).
