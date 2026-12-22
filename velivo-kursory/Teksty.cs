using System.Collections.Generic;

namespace Velivo
{
    // teksty angielskie tego programu (polskie są w kodzie); wybór języka: src/Jezyk.cs
    static partial class Jezyk
    {
        static readonly Dictionary<string, string> Ang = new Dictionary<string, string>
        {
            { "Uruchamiaj zminimalizowany", "Start minimized" },
            { "24 px – mała", "24 px – small" },
            { "28 px – trochę mniejsza", "28 px – slightly smaller" },
            { "32 px – normalna (jak Windows)", "32 px – normal (like Windows)" },
            { "40 px – trochę większa", "40 px – slightly larger" },
            { "48 px – duża", "48 px – large" },
            { "64 px – bardzo duża", "64 px – very large" },
            { "96 px – największa (słaby wzrok)", "96 px – largest (low vision)" },
            { "Strzałka", "Arrow" },
            { "Łącze", "Link" },
            { "Tekst", "Text" },
            { "Czekanie", "Busy" },
            { "Praca w tle", "Working in background" },
            { "Przesuń", "Move" },
            { "Rozmiar ↔", "Resize ↔" },
            { "Rozmiar ↕", "Resize ↕" },
            { "Rozmiar ⤡", "Resize ⤡" },
            { "Rozmiar ⤢", "Resize ⤢" },
            { "Niedostępne", "Unavailable" },
            { "Precyzja", "Precision" },
            { "Pomoc", "Help" },
            { "Wybór", "Alternate select" },
            { "Pismo", "Handwriting" },
            { "Miejsce", "Location" },
            { "Osoba", "Person" },
            { "🖱 Ustawienia kursorów…", "🖱 Cursor settings…" },
            { "Wielkość kursorów", "Cursor size" },
            { "Uruchamiaj z Windows", "Start with Windows" },
            { "✕ Zamknij Velivo Kursory (kursory zostają)", "✕ Close Velivo Cursors (cursors stay)" },
            { "↺ Przywróć kursory Windows", "↺ Restore Windows cursors" },
            { "✔ Włącz kursory Velivo", "✔ Turn on Velivo cursors" },
            { "Kursory myszy w stylu Velivo – strzałka z falą wody w środku, trzy kreski przy czekaniu, łącze i „niedostępne” z animacją. Windows je pamięta: program nie musi działać w tle.", "Velivo-style mouse cursors – an arrow with a water wave inside, three bars while busy, animated link and “unavailable”. Windows remembers them: the program doesn't have to run in the background." },
            { "Wielkość:", "Size:" },
            { "✔ Zastosuj kursory Velivo", "✔ Apply Velivo cursors" },
            { "Nie udało się: ", "Failed: " },
            { "✔ Kursory Velivo są włączone (", "✔ Velivo cursors are on (" },
            { "Teraz: kursory Windows.", "Now: Windows cursors." },
            { "Velivo Kopia", "Velivo Backup" },
            { "Velivo Procesor", "Velivo Processor" },
            { "Velivo Kursory", "Velivo Cursors" },
            { "Velivo Schowek", "Velivo Clipboard" },
            { "Velivo Centrum", "Velivo Center" },
            { "Velivo Odtwarzacz", "Velivo Player" },
            { "Velivo Klawiatura", "Velivo Keyboard" },
            { "Velivo Przeglądarka", "Velivo Browser" },
            { "Velivo Komunikator", "Velivo Messenger" },
        };
    }
}
