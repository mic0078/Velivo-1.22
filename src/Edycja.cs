using System;
using System.Collections.Generic;

namespace Velivo
{
    // 💎 Edycja Velivo: Premium (płatna) albo Podstawowa (bezpłatna) - ten sam kod, wybór przy budowie: .\zbuduj-wszystko.ps1 -Podstawowa
    // Premium: Audio Balance (normalizacja, Audio Monitor, widżety, nauka, korektor, dialogi), VST3, głosy Supertonic i XTTS,
    //          Pilot (telefon steruje odtwarzaczem), Kanapa, nagrywanie TV, Oglądaj razem. Reszta Velivo - bezpłatna.
    internal static class Edycja
    {
        public static bool Premium => Pakiet.MaPremium;   // 💎 1.24: z licencji (Pakiet.cs) - Free / Próba / Premium / Dożywotnie
    }

    public partial class MainWindow
    {
        // funkcja Premium w Velivo bezpłatnym: krótka informacja zamiast cichego „nic” (false = nie wykonuj)
        // 🎮 Pilot bez Premium: telefon (sparowany) dostaje powód słowami - najwyżej raz na 2 minuty, żeby okno nie wracało przy każdym stuknięciu
        readonly Dictionary<string, DateTime> _pilotBezPremium = new Dictionary<string, DateTime>();
        void PilotBezPremium(string telefon, System.Net.IPEndPoint ep)
        {
            if (_lanTx == null || _lanEncryptionKey == null || ep == null) return;
            telefon ??= "";
            if (_pilotBezPremium.TryGetValue(telefon, out var t) && DateTime.UtcNow - t < TimeSpan.FromMinutes(2)) return;
            _pilotBezPremium[telefon] = DateTime.UtcNow;
            var o = new Dictionary<string, object> { ["kind"] = "info", ["to"] = telefon, ["title"] = "💎 " + _lanDeviceName,
                ["text"] = L.T("Pilot z telefonu") + L.T(" – w Velivo Premium (próba 14 dni się skończyła – Velivo Centrum → 💎 Licencja)") };
            var pkt = new LanStatePacket { t = "pilot-list", id = _lanId, device = _lanDeviceName, profile = SelectedProfileName, ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), hash = "" };
            EncryptLanBlob(pkt, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(o));
            var b = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(pkt);
            try { _lanTx.Send(b, b.Length, ep); } catch (Exception ex) { App.LogError(ex); }
        }

        internal bool PremiumOk(string co)
        {
            if (Edycja.Premium) return true;
            ShowToast("💎 " + co + L.T(" – w Velivo Premium (próba 14 dni się skończyła – Velivo Centrum → 💎 Licencja)"), null); return false;
        }
    }
}
