using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🧱 strona okna (zwykłe konto): przygotowuje ustawienia i wysyła je usłudze „Ochrona” potokiem; filtry zakłada wyłącznie usługa
    internal static class KillSwitch
    {
        internal static async Task<JsonObject> Stan() => await Ochrona.Wyslij(new JsonObject { ["op"] = "status" });
        internal static async Task<bool> Aktywny() { try { return (bool?)(await Stan())?["wlaczona"] == true; } catch (Exception) { return false; } }

        static IEnumerable<string> Programy()
        {
            foreach (var pid in new[] { "Velivo", "VelivoOdtwarzacz", "VelivoTV" })
            {
                string exe = null;
                try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Programy\" + pid); exe = k?.GetValue("Exe") as string; } catch (Exception) { }
                if (!string.IsNullOrEmpty(exe) && File.Exists(exe)) yield return exe;
            }
            if (Environment.ProcessPath is string ja) yield return ja;   // ten program przekazuje telewizję łączem domu
        }

        // włącza albo odświeża Kill Switch; „dodatkowe” = endpointy, które mają być dozwolone obok obecnego (zmiana lokalizacji)
        internal static async Task<(bool ok, string tekst)> Zastosuj(IEnumerable<string> dodatkowe = null)
        {
            var ep = await Vpn.Endpointy(Vpn.Conf); if (dodatkowe != null) ep.AddRange(dodatkowe);
            if (ep.Count == 0) return (false, "w pliku VPN nie ma adresu serwera (Endpoint) – Kill Switch nie mógłby zestawić tunelu");
            var ip = await Vpn.IptvAdresy();
            var req = new JsonObject
            {
                ["op"] = "wlacz", ["tunel"] = "velivo", ["lan"] = Vpn.LanAktywnej(),
                ["endpointy"] = new JsonArray(ep.Distinct().Select(x => (JsonNode)x).ToArray()),
                ["iptv"] = new JsonArray(ip.Select(x => (JsonNode)x.ToString()).ToArray()),
                ["aplikacje"] = new JsonArray(Programy().Select(x => (JsonNode)x).ToArray())
            };
            var o = await Ochrona.Wyslij(req, 15000);
            return ((bool?)o?["ok"] == true, (string)o?["blad"] ?? "");
        }

        internal static async Task<(bool ok, string tekst)> Wylacz()
        {
            var o = await Ochrona.Wyslij(new JsonObject { ["op"] = "wylacz" }, 15000);
            return ((bool?)o?["ok"] == true, (string)o?["blad"] ?? "");
        }

        // jedno „Tak” w Windows: kopia programu do Program Files i usługa (tylko pierwszy raz albo po aktualizacji programu)
        internal static async Task<bool> ZainstalujUsluge()
        {
            var sid = WindowsIdentity.GetCurrent().User?.Value ?? "";
            var kod = await Task.Run(() => Zarzadzanie.Uruchom(new[] { "--zainstaluj-usluge", sid }));
            for (int i = 0; i < 20 && kod == 0; i++) { var s = await Stan(); if ((bool?)s?["brak"] != true) return true; await Task.Delay(500); }
            return false;
        }

        // opis stanu słowami, dla okna
        internal static async Task<(string tekst, bool dziala)> Opis()
        {
            var s = await Stan();
            if ((bool?)s?["brak"] == true) return (Ochrona.UslugaJest() ? "⚪ Kill Switch: usługa nie odpowiada" : "⚪ Kill Switch: wyłączony (usługa nie jest zainstalowana)", false);
            if ((bool?)s?["wlaczona"] != true) return ("⚪ Kill Switch: wyłączony", false);
            if (!string.IsNullOrEmpty((string)s?["blad"])) return ("🔴 Kill Switch: błąd – " + (string)s["blad"], true);
            return ((bool?)s?["tunel"] == true ? "🟢 Kill Switch włączony – internet idzie tylko przez VPN (" + (int?)s["filtry"] + " filtrów)" : "🔴 Kill Switch: VPN nie działa – internet zablokowany, czekam na tunel", true);
        }
    }
}
