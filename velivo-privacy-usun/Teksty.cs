using System.Collections.Generic;

namespace Velivo
{
    // teksty angielskie tego programu (polskie są w kodzie); wybór języka: src/Jezyk.cs
    static partial class Jezyk
    {
        static readonly Dictionary<string, string> Ang = new Dictionary<string, string>
        {
            { "Velivo Privacy – usuwanie (tylko elementy Velivo Privacy).", "Velivo Privacy – removal (Velivo Privacy items only)." },
            { "1/7 Kopia ustawień sieci: ", "1/7 Network settings backup: " },
            { "1/7 Kopia ustawień sieci – nie udało się: ", "1/7 Network settings backup – failed: " },
            { "2/7 Program Velivo Privacy zamknięty.", "2/7 Velivo Privacy program closed." },
            { "3/7 Usługa VelivoPrivacyOchrona usunięta.", "3/7 VelivoPrivacyOchrona service removed." },
            { "3/7 Usługi VelivoPrivacyOchrona nie ma.", "3/7 VelivoPrivacyOchrona service is not present." },
            { "4/7 Filtry blokady Velivo Privacy usunięte: ", "4/7 Velivo Privacy blocking filters removed: " },
            { "4/7 Filtry – błąd: ", "4/7 Filters – error: " },
            { "5/7 Tunel „velivo” usunięty.", "5/7 Tunnel “velivo” removed." },
            { "   WireGuard odinstalowany.", "   WireGuard uninstalled." },
            { "   WireGuard nie jest zainstalowany.", "   WireGuard is not installed." },
            { "   nie usunięto ", "   not removed " },
            { "6/7 Pliki, autostart i wpisy Velivo Privacy usunięte.", "6/7 Velivo Privacy files, autostart and entries removed." },
            { "7/7 Internet: ", "7/7 Internet: " },
            { "działa", "works" },
            { "NIE odpowiada", "NOT responding" },
            { ", nazwy (DNS): ", ", names (DNS): " },
            { "działają", "work" },
            { "NIE działają", "DO NOT work" },
            { "Jeśli internet dalej nie działa: uruchom komputer ponownie (filtry startowe Windows znikają po restarcie). Kopia ustawień sieci jest na Pulpicie.", "If the internet still doesn't work: restart the computer (Windows boot-time filters disappear after a restart). The network settings backup is on the Desktop." },
            { "Gotowe. Naciśnij Enter, aby zamknąć.", "Done. Press Enter to close." },
            { ": błąd WFP 0x", ": WFP error 0x" },
            { "silnik filtrów (BFE)", "filter engine (BFE)" },
            { "lista filtrów", "filter list" },
            { "odczyt filtrów", "reading filters" },
            { "początek transakcji", "transaction start" },
            { "usunięcie filtra", "filter removal" },
            { "usunięcie podwarstwy", "sublayer removal" },
            { "zatwierdzenie transakcji", "transaction commit" },
        };
    }
}
