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
            { "Rozpoznawanie mowy – NIE ZAIMPLEMENTOWANE", "Speech recognition – NOT IMPLEMENTED" },
            { "Następny krok: polski model mowy na tym komputerze, bez chmury.", "Next step: a speech model on this computer, without the cloud." },
            { "💬 Co mówisz i co robi asystent", "💬 What you say and what the assistant does" },
            { "Tu pojawi się rozmowa z asystentem: Twoje polecenie i odpowiedź, czytana na głos.", "Your conversation with the assistant will appear here: your command and the answer, read aloud." },
            { "🔲 Duże kafelki – kliknij albo strzałki i Enter", "🔲 Large tiles – click, or use the arrow keys and Enter" },
            { "Lupa", "Magnifier" },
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
            { "Velivo Asystent – czeka (kliknij, aby otworzyć)", "Velivo Assistant – waiting (click to open)" },
        };
    }
}
