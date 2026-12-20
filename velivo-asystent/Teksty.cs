using System.Collections.Generic;

namespace VelivoAsystent
{
    // 🌐 teksty angielskie (polskie w kodzie); przełącznik PL / EN w programie, domyślnie wspólny wybór Velivo (HKCU\Software\Velivo\Wspolne\jezyk)
    static class Jezyk
    {
        internal static bool En;
        internal static string T(string pl) => En && pl != null && Ang.TryGetValue(pl, out var en) ? en : pl;

        internal static void Ustal()
        {
            string v = null;
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Asystent")) v = r?.GetValue("jezyk") as string; } catch (System.Exception) { }
            if (v != "pl" && v != "en") try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Wspolne")) v = (r?.GetValue("jezyk") as string)?.Trim().ToLowerInvariant(); } catch (System.Exception) { }
            En = v == "en" || (v != "pl" && System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "pl");
        }

        internal static void Zapisz(bool en)
        {
            En = en;
            try { using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Asystent")) r.SetValue("jezyk", en ? "en" : "pl"); } catch (System.Exception) { }
        }

        static readonly Dictionary<string, string> Ang = new Dictionary<string, string>
        {
            { "🗣 Velivo Asystent", "🗣 Velivo Assistant" },
            { " · Windows dla słabo widzących · mówisz – asystent robi", " · Windows for the visually impaired · you speak – the assistant acts" },
            { "🎤 Komendy głosem", "🎤 Voice commands" },
            { "💬 Co mówisz i co robi asystent", "💬 What you say and what the assistant does" },
            { "🔲 Duże kafelki – kliknij albo strzałki i Enter", "🔲 Large tiles – click, or use the arrow keys and Enter" },
            { "Lupa", "Magnifier" },
            { "Czyta najbliższe przypomnienia z Velivo Glucose Monitor", "Reads the upcoming reminders from Velivo Glucose Monitor" },
            { "Wysyła prośbę o pomoc wybranej osobie przez Velivo Komunikator (5 s na odwołanie – Esc)", "Sends a request for help to the chosen person via Velivo Messenger (5 s to cancel – Esc)" },
            { "Pomoc wysyłam do: ", "Help goes to: " },
            { "nikogo – wybierz", "nobody – choose" },
            { "Nie widzę przypomnień Velivo Glucose Monitor na tym komputerze.", "I can't see any Velivo Glucose Monitor reminders on this computer." },
            { "Nie udało się odczytać przypomnień: ", "Could not read the reminders: " },
            { "przypomnienie", "reminder" },
            { "Nie masz ustawionych przypomnień.", "You have no reminders set." },
            { "Czeka od ", "Waiting since " },
            { "Dziś o ", "Today at " },
            { "Jutro o ", "Tomorrow at " },
            { " o ", " at " },
            { "Velivo ani Velivo Komunikator nie działa na tym komputerze – uruchom jeden z nich.", "Neither Velivo nor Velivo Messenger is running on this computer – start one of them." },
            { "Nie masz jeszcze nikogo w rozmowach Velivo – dodaj osobę w Velivo Komunikator.", "You don't have anyone in your Velivo chats yet – add a person in Velivo Messenger." },
            { "🆘 Komu wysłać prośbę o pomoc?", "🆘 Who should get your request for help?" },
            { "Za 5 sekund wyślę prośbę o pomoc do: ", "In 5 seconds I will send a request for help to: " },
            { ". Esc – odwołaj.", ". Esc – cancel." },
            { "🆘 Potrzebuję pomocy! (Velivo Asystent, ", "🆘 I need help! (Velivo Assistant, " },
            { "✓ Wysłano prośbę o pomoc do: ", "✓ Request for help sent to: " },
            { "Nie udało się wysłać prośby o pomoc: ", "Could not send the request for help: " },
            { "Odwołane – prośba o pomoc nie została wysłana.", "Cancelled – the request for help was not sent." },
            { "Kliknij albo naciśnij Spację i powiedz polecenie", "Click or press Space and say a command" },
            { "Spacja albo „Velivo” – mów · Esc – stop", "Space or “Velivo” – speak · Esc – stop" },
            { "Powiedz na przykład: cukier, filmy, poczta, lupa.", "Say for example: sugar, movies, mail, magnifier." },
            { "Naucz słowo „Velivo” (Twój głos)", "Teach the word “Velivo” (your voice)" },
            { "Słuchaj słowa „Velivo” w tle", "Listen for the word “Velivo” in the background" },
            { "Słucham…", "Listening…" },
            { "Mówię…", "Speaking…" },
            { "Powiedz „Velivo”…", "Say “Velivo”…" },
            { "Czekam – powiedz „Velivo” albo naciśnij Spację", "Waiting – say “Velivo” or press Space" },
            { "Czekam – naciśnij Spację albo kliknij mikrofon", "Waiting – press Space or click the microphone" },
            { "Velivo Asystent – czeka (kliknij, aby otworzyć)", "Velivo Assistant – waiting (click to open)" },
            { "Velivo Asystent – słucha", "Velivo Assistant – listening" },
            { "Velivo Asystent – mówi", "Velivo Assistant – speaking" },
            { "Nie usłyszałem polecenia. Naciśnij Spację i powiedz na przykład: cukier.", "I did not hear a command. Press Space and say, for example: sugar." },
            { "nie", "no" },
            { "Dobrze.", "OK." },
            { "Wyłączyć komputer? Potwierdź w okienku.", "Turn off the computer? Confirm in the window." },
            { "Wyłączyć komputer teraz?", "Turn off the computer now?" },
            { "Otwieram pocztę.", "Opening mail." },
            { "Otwieram internet.", "Opening the internet." },
            { "Otwieram filmy.", "Opening movies." },
            { "Otwieram muzykę.", "Opening music." },
            { "Otwieram rozmowy.", "Opening chats." },
            { "Włączam lupę.", "Turning on the magnifier." },
            { "Włączam czytanie ekranu.", "Turning on screen reading." },
            { "Tego jeszcze nie umiem – to następne kroki Velivo Asystenta.", "I can't do that yet – it is one of the next steps of Velivo Assistant." },
            { "Nie zrozumiałem. Powiedz na przykład: cukier, filmy, poczta, lupa.", "I did not understand. Say for example: sugar, movies, mail, magnifier." },
            { "Nie widzę odczytów Velivo Glucose Monitor na tym komputerze.", "I can't see any Velivo Glucose Monitor readings on this computer." },
            { ", spada", ", falling" },
            { ", lekko spada", ", falling slowly" },
            { ", stabilnie", ", stable" },
            { ", lekko rośnie", ", rising slowly" },
            { ", rośnie", ", rising" },
            { "Glukoza ", "Glucose " },
            { "Odczyt z tej chwili.", "Reading from just now." },
            { "Ostatni odczyt ", "Last reading " },
            { " minut temu.", " minutes ago." },
            { "Nie udało się odczytać glukozy: ", "Could not read glucose: " },
            { "🎙 Naucz słowo „Velivo”", "🎙 Teach the word “Velivo”" },
            { "Naciśnij „Nagraj” i powiedz „Velivo” tak, jak zwykle mówisz. 5 razy. Nagrania zostają tylko na tym komputerze.", "Press “Record” and say “Velivo” the way you normally speak. 5 times. The recordings stay only on this computer." },
            { "Nagranie ", "Recording " },
            { " z 5", " of 5" },
            { "Nagraj", "Record" },
            { "Zapomnij słowo", "Forget the word" },
            { "Zapomniane.", "Forgotten." },
            { "Za krótko albo za długo – powtórz.", "Too short or too long – try again." },
            { "✓ Gotowe. Powiedz „Velivo”, a asystent zacznie słuchać.", "✓ Done. Say “Velivo” and the assistant will start listening." },
            { "Słowo jest już nauczone – nagrania zastąpią wzór.", "The word is already learned – new recordings will replace it." },
            { "Pobieram model mowy (raz, ok. 50 MB)…", "Downloading the speech model (once, about 50 MB)…" },
            { "Pobieram model mowy: ", "Downloading the speech model: " },
            { "Wczytuję model mowy…", "Loading the speech model…" },
            { "Model mowy niedostępny: ", "Speech model unavailable: " },
            { " – sprawdź internet i uruchom Asystenta ponownie.", " – check the internet connection and restart the Assistant." },
            { "Mikrofon przestał działać: ", "The microphone stopped working: " },
            { "Brak mikrofonu: ", "No microphone: " },
            { " – podłącz mikrofon i zezwól na niego w Ustawieniach Windows (Prywatność → Mikrofon).", " – connect a microphone and allow it in Windows Settings (Privacy → Microphone)." },
            { "Chwila – model mowy jeszcze się wczytuje.", "One moment – the speech model is still loading." },
            { "Model mowy niedostępny – uruchom Asystenta ponownie.", "Speech model unavailable – restart the Assistant." },
            { "Muzyka", "Music" },
            { "Przypomnienia", "Reminders" },
            { "Zadzwoń", "Call" },
            { "Pomoc", "Help" },
            { "Jeszcze nie zaimplementowane", "Not implemented yet" },
            { "Otwiera Velivo Odtwarzacz (gra też pliki muzyczne)", "Opens Velivo Player (also plays music files)" },
            { " – jeszcze nie zaimplementowane (następne kroki Velivo Asystenta).", " – not implemented yet (next steps of Velivo Assistant)." },
            { "Poczta", "Mail" },
            { "Internet", "Internet" },
            { "Rozmowy", "Chats" },
            { "Czytaj ekran", "Read screen" },
            { "kontrast", "contrast" },
            { "Otwiera program pocztowy Windows", "Opens the Windows mail app" },
            { "Otwiera Velivo Przeglądarkę", "Opens Velivo Browser" },
            { "Otwiera Velivo Komunikator", "Opens Velivo Messenger" },
            { "Narrator Windows czyta to, co na ekranie (Ctrl + Win + Enter wyłącza)", "Windows Narrator reads what is on the screen (Ctrl + Win + Enter turns it off)" },
            { "Wysoki kontrast Windows – otwiera ustawienia kontrastu", "Windows high contrast – opens the contrast settings" },
            { "Mniejsze kafelki", "Smaller tiles" },
            { "Większe kafelki (do 300 %)", "Larger tiles (up to 300 %)" },
            { "Filmy", "Movies" },
            { "Cukier", "Glucose" },
            { "Ustawienia", "Settings" },
            { "Powiększa ekran w miejscu kursora (Lupa Windows; Win + Esc zamyka)", "Magnifies the screen around the cursor (Windows Magnifier; Win + Esc closes it)" },
            { "Otwiera Velivo Odtwarzacz (filmy i kanały TV)", "Opens Velivo Player (movies and TV channels)" },
            { "Otwiera Velivo Glucose Monitor", "Opens Velivo Glucose Monitor" },
            { "Język, start z Windows", "Language, start with Windows" },
            { "Nie znaleziono programu: ", "Program not found: " },
            { " – zainstaluj go z pakietu Velivo.", " – install it from the Velivo package." },
            { "Nie udało się otworzyć: ", "Could not open: " },
            { "Uruchamiaj z Windows", "Start with Windows" },
            { "Otwórz", "Open" },
            { "Zamknij Velivo Asystent", "Close Velivo Assistant" },
            { "Język", "Language" },
            { "⚙ Ustawienia", "⚙ Settings" },
            { "Zamknij", "Close" },
        };
    }
}
