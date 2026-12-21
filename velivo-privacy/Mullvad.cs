using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🌍 Mullvad (płatny VPN na WireGuard): numer konta → jeden klucz tego komputera zarejestrowany raz (jedno urządzenie na koncie Mullvad),
    // lista krajów i miast z publicznej listy serwerów, klik = lokalizacja „Mullvad – kraj, miasto” i połączenie. Konto i klucz zaszyfrowane (DPAPI, tylko to konto Windows).
    internal static class Mullvad
    {
        static string Plik => Path.Combine(Vpn.Dir, "mullvad.bin");
        static string Zapas => Path.Combine(Vpn.Dir, "mullvad-serwery.json");   // ostatnia lista serwerów (gdy API chwilowo nie odpowiada)
        const string Api = "https://api.mullvad.net";

        internal sealed class Serwer { public string Host, Ip, Klucz; }
        internal sealed class Miasto { public string Nazwa; public List<Serwer> Serwery = new List<Serwer>(); }
        internal sealed class Kraj { public string Kod, Nazwa; public List<Miasto> Miasta = new List<Miasto>(); }

        static JsonObject Dane()
        {
            try { return File.Exists(Plik) ? JsonNode.Parse(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Plik), null, DataProtectionScope.CurrentUser))) as JsonObject : null; }
            catch (Exception) { return null; }
        }
        static void Zapisz(JsonObject j) { Directory.CreateDirectory(Vpn.Dir); File.WriteAllBytes(Plik, ProtectedData.Protect(Encoding.UTF8.GetBytes(j.ToJsonString()), null, DataProtectionScope.CurrentUser)); }
        internal static bool MaKonto => Dane()?["adres"] != null;
        internal static string Konto { get { var k = (string)Dane()?["konto"] ?? ""; return k.Length > 4 ? "•••• " + k.Substring(k.Length - 4) : k; } }
        internal static void Wyloguj() { try { File.Delete(Plik); } catch (Exception) { } }

        // nazwa kraju po polsku (język Windows), gdy system ją zna; inaczej angielska z listy Mullvad
        static string NazwaKraju(string kod, string ang) { try { var n = new RegionInfo(kod.ToUpperInvariant()).DisplayName; return string.IsNullOrWhiteSpace(n) ? ang : n; } catch (Exception) { return ang; } }

        internal static async Task<List<Kraj>> Lista()
        {
            string t;
            try { using var h = Vpn.Klient(TimeSpan.FromSeconds(20)); t = await h.GetStringAsync(Api + "/public/relays/wireguard/v1/"); Directory.CreateDirectory(Vpn.Dir); File.WriteAllText(Zapas, t); }
            catch (Exception) when (File.Exists(Zapas)) { t = File.ReadAllText(Zapas); }
            var wynik = new List<Kraj>();
            using var j = JsonDocument.Parse(t);
            foreach (var c in j.RootElement.GetProperty("countries").EnumerateArray())
            {
                var k = new Kraj { Kod = c.GetProperty("code").GetString(), Nazwa = NazwaKraju(c.GetProperty("code").GetString(), c.GetProperty("name").GetString()) };
                foreach (var m in c.GetProperty("cities").EnumerateArray())
                {
                    var mm = new Miasto { Nazwa = m.GetProperty("name").GetString() };
                    foreach (var r in m.GetProperty("relays").EnumerateArray())
                        if (r.TryGetProperty("ipv4_addr_in", out var ip) && r.TryGetProperty("public_key", out var pk))
                            mm.Serwery.Add(new Serwer { Host = r.GetProperty("hostname").GetString(), Ip = ip.GetString(), Klucz = pk.GetString() });
                    if (mm.Serwery.Count > 0) k.Miasta.Add(mm);
                }
                if (k.Miasta.Count > 0) wynik.Add(k);
            }
            return wynik.OrderBy(x => x.Nazwa, StringComparer.Create(CultureInfo.CurrentCulture, true)).ToList();
        }

        // 🔑 klucz tego komputera na koncie Mullvad (raz): najpierw sposób z oficjalnego skryptu Mullvad (/wg), zapasowo konto i urządzenia (v1)
        internal static async Task<string> Zaloguj(string konto, Action<string> postep)
        {
            konto = new string((konto ?? "").Where(char.IsDigit).ToArray());
            if (konto.Length != 16) return Tr("❌ Numer konta Mullvad ma 16 cyfr (znajdziesz go na mullvad.net → Konto).");
            var b = await Vpn.Silnik(postep); if (b != null) return b;
            postep(Tr("Rejestruję klucz tego komputera na koncie Mullvad…"));
            var priv = await Task.Run(() => Vpn.Uruchom("genkey")); var pub = await Task.Run(() => Vpn.Uruchom("pubkey", priv + "\n"));
            if (priv.Length < 40 || pub.Length < 40) return Tr("❌ Nie udało się utworzyć klucza VPN.");
            using var h = Vpn.Klient(TimeSpan.FromSeconds(30));
            string adres = null, blad = "";
            try
            {
                var r = await h.PostAsync(Api + "/wg/", new FormUrlEncodedContent(new Dictionary<string, string> { ["account"] = konto, ["pubkey"] = pub }));
                var odp = (await r.Content.ReadAsStringAsync()).Trim();
                if (r.IsSuccessStatusCode && Regex.IsMatch(odp, "^[0-9a-f:/.,]+$")) adres = odp; else blad = odp.Length > 200 ? odp.Substring(0, 200) : odp;
            }
            catch (Exception ex) { blad = ex.Message; }
            if (adres == null)
                try
                {
                    var r = await h.PostAsync(Api + "/auth/v1/token", new StringContent(new JsonObject { ["account_number"] = konto }.ToJsonString(), Encoding.UTF8, "application/json"));
                    if (!r.IsSuccessStatusCode) return Tr("❌ Mullvad nie przyjął numeru konta (") + (int)r.StatusCode + Tr(") – sprawdź numer i czy konto ma opłacony czas.");
                    var tok = (string)JsonNode.Parse(await r.Content.ReadAsStringAsync())?["access_token"];
                    var req = new HttpRequestMessage(HttpMethod.Post, Api + "/accounts/v1/devices") { Content = new StringContent(new JsonObject { ["pubkey"] = pub, ["hijack_dns"] = false }.ToJsonString(), Encoding.UTF8, "application/json") };
                    req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tok);
                    var d = await h.SendAsync(req); var t = await d.Content.ReadAsStringAsync();
                    if (!d.IsSuccessStatusCode) return t.Contains("MAX_DEVICES", StringComparison.OrdinalIgnoreCase) ? Tr("❌ Na koncie Mullvad jest już 5 urządzeń – usuń jedno na mullvad.net (Konto → Urządzenia) i spróbuj ponownie.") : Tr("❌ Mullvad odmówił dodania tego komputera (") + (int)d.StatusCode + "). " + blad;
                    var o = JsonNode.Parse(t);
                    adres = (string)o?["ipv4_address"] + ((string)o?["ipv6_address"] is string v6 ? "," + v6 : "");
                }
                catch (Exception ex) { return Tr("❌ Brak połączenia z Mullvad: ") + ex.Message + (blad.Length > 0 ? " (" + blad + ")" : ""); }
            if (string.IsNullOrWhiteSpace(adres) || !adres.Contains('/')) return Tr("❌ Mullvad nie podał adresu w tunelu – spróbuj ponownie.");
            Zapisz(new JsonObject { ["konto"] = konto, ["prywatny"] = priv, ["adres"] = adres });
            return Tr("✅ Konto Mullvad zapisane – wybierz kraj.");
        }

        // lokalizacja „Mullvad – kraj, miasto” (losowy serwer w mieście - rozkład obciążenia) i od razu połączenie
        internal static async Task<string> Polacz(Kraj k, Miasto m, bool dom, Action<string> postep)
        {
            var d = Dane(); if (d == null) return Tr("❌ Najpierw wpisz numer konta Mullvad.");
            var s = m.Serwery[Random.Shared.Next(m.Serwery.Count)];
            var adres = string.Join(", ", ((string)d["adres"]).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
            var conf = "[Interface]\nPrivateKey = " + (string)d["prywatny"] + "\nAddress = " + adres + "\nDNS = 10.64.0.1\n\n[Peer]\nPublicKey = " + s.Klucz + "\nAllowedIPs = 0.0.0.0/0, ::/0\nEndpoint = " + s.Ip + ":51820\nPersistentKeepalive = 25\n";
            var nazwa = "Mullvad – " + k.Nazwa + ", " + m.Nazwa;
            var tmp = Path.Combine(Path.GetTempPath(), "velivo-mullvad.conf"); File.WriteAllText(tmp, conf);
            try { Vpn.Wczytaj(tmp, dom, nazwa); } finally { File.Delete(tmp); }
            var w = await Vpn.Wybierz(string.Concat(nazwa.Where(c => !Path.GetInvalidFileNameChars().Contains(c))), postep);
            return Vpn.Dziala ? w : await Vpn.Wlacz(postep);
        }
    }
}
