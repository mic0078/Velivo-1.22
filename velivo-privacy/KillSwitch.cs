using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🧱 strona okna (zwykłe konto): przygotowuje ustawienia i wysyła je usłudze „Ochrona” potokiem; filtry zakłada wyłącznie usługa
    internal static class KillSwitch
    {
        internal static async Task<JsonObject> Stan() => await Ochrona.Wyslij(new JsonObject { ["op"] = "status" });
        internal static async Task<bool> Aktywny() { try { return (bool?)(await Stan())?["wlaczona"] == true; } catch (Exception) { return false; } }

        // włącza albo odświeża Kill Switch; „dodatkowe” = endpointy, które mają być dozwolone obok obecnego (zmiana lokalizacji)
        internal static async Task<(bool ok, string tekst)> Zastosuj(IEnumerable<string> dodatkowe = null)
        {
            var ep = await Vpn.Endpointy(Vpn.Conf); if (dodatkowe != null) ep.AddRange(dodatkowe);
            if (ep.Count == 0) return (false, Tr("w pliku VPN nie ma adresu serwera (Endpoint) – Kill Switch nie mógłby zestawić tunelu"));
            var ip = await Vpn.IptvAdresy();
            var req = new JsonObject
            {
                ["op"] = "wlacz", ["tunel"] = "velivo", ["lan"] = Vpn.LanAktywnej(),
                ["endpointy"] = new JsonArray(ep.Distinct().Select(x => (JsonNode)x).ToArray()),
                ["iptv"] = new JsonArray(ip.Select(x => (JsonNode)x.ToString()).ToArray())
            };
            var o = await Ochrona.Wyslij(req, 15000);
            return ((bool?)o?["ok"] == true, (string)o?["blad"] ?? "");
        }

        // 🙈 blokada telemetrii Windows - robi usługa (SYSTEM); "" = wszystko się udało
        internal static async Task<(bool ok, string tekst)> Telemetria(bool blokuj)
        {
            var o = await Ochrona.Wyslij(new JsonObject { ["op"] = "telemetria", ["blokuj"] = blokuj }, 90000);
            if ((bool?)o?["brak"] == true) return (false, (string)o["blad"]);
            return (string.IsNullOrEmpty((string)o?["teleBlad"]), (string)o?["teleBlad"] ?? "");
        }

        internal static async Task<(bool ok, string tekst)> Wylacz()
        {
            var o = await Ochrona.Wyslij(new JsonObject { ["op"] = "wylacz" }, 15000);
            return ((bool?)o?["ok"] == true, (string)o?["blad"] ?? "");
        }

        // usługę zakłada instalator; tu tylko naprawa, gdy jej brak albo jest starsza (jedno „Tak” w Windows)
        internal static async Task<bool> ZainstalujUsluge()
        {
            var kod = await Task.Run(() => Zarzadzanie.Uruchom(new[] { "--zainstaluj" }));
            for (int i = 0; i < 20 && kod == 0; i++) { var s = await Stan(); if ((bool?)s?["brak"] != true) return true; await Task.Delay(500); }
            return false;
        }

        // opis stanu słowami, dla okna (z jednego zapytania o stan usługi)
        internal static (string tekst, bool dziala) Opis(JsonObject s)
        {
            if ((bool?)s?["brak"] == true) return (Ochrona.UslugaJest() ? Tr("⚪ Kill Switch: usługa nie odpowiada") : Tr("⚪ Kill Switch: wyłączony (usługa nie jest zainstalowana)"), false);
            if ((bool?)s?["wlaczona"] != true) return (Tr("⚪ Kill Switch: wyłączony"), false);
            if (!string.IsNullOrEmpty((string)s?["blad"])) return (Tr("🔴 Kill Switch: błąd – ") + (string)s["blad"], true);
            return ((bool?)s?["tunel"] == true ? Tr("🟢 Kill Switch włączony – internet idzie tylko przez VPN (") + (int?)s["filtry"] + Tr(" filtrów)") : Tr("🔴 Kill Switch: VPN nie działa – internet zablokowany, czekam na tunel"), true);
        }
    }
}
