using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace VelivoSklep
{
    // Microsoft Store submission API (manage.devcenter.microsoft.com) - token Microsoft Entra, nowe zgłoszenie, podmiana paczki, wysyłka do certyfikacji
    sealed class Api
    {
        const string Baza = "https://manage.devcenter.microsoft.com/v1.0/my/";
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        readonly string tenant, klient, klucz; string token; DateTime tokenDo;
        public Api(string tenant, string klient, string klucz) { this.tenant = tenant; this.klient = klient; this.klucz = klucz; }

        public async Task Test() => await Token();

        async Task<string> Token()
        {
            if (token != null && DateTime.UtcNow < tokenDo) return token;
            var r = await Http.PostAsync($"https://login.microsoftonline.com/{tenant}/oauth2/token", new FormUrlEncodedContent(new Dictionary<string, string> {
                ["grant_type"] = "client_credentials", ["client_id"] = klient, ["client_secret"] = klucz, ["resource"] = "https://manage.devcenter.microsoft.com" }));
            var t = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new Exception("Logowanie do Partner Center nie powiodło się: " + Opis(t));
            var j = JsonNode.Parse(t); token = (string)j["access_token"];
            tokenDo = DateTime.UtcNow.AddMinutes(50);
            return token;
        }

        async Task<JsonNode> Wyslij(HttpMethod m, string adres, JsonNode tresc = null)
        {
            var q = new HttpRequestMessage(m, Baza + adres);
            q.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await Token());
            if (tresc != null) q.Content = new StringContent(tresc.ToJsonString(), Encoding.UTF8, "application/json");
            else if (m == HttpMethod.Post) q.Content = new StringContent("", Encoding.UTF8, "application/json");
            var r = await Http.SendAsync(q); var t = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new Exception($"Partner Center ({(int)r.StatusCode}): {Opis(t)}");
            return string.IsNullOrWhiteSpace(t) ? null : JsonNode.Parse(t);
        }

        static string Opis(string t)
        {
            try { var j = JsonNode.Parse(t); return (string)(j["error_description"] ?? j["message"] ?? j["error"]?["message"] ?? j["code"]) ?? t; } catch { return t.Length > 300 ? t.Substring(0, 300) : t; }
        }

        public async Task<string> Stan(string appId)
        {
            var a = await Wyslij(HttpMethod.Get, "applications/" + appId);
            var opub = (string)a?["lastPublishedApplicationSubmission"]?["id"];
            var otw = (string)a?["pendingApplicationSubmission"]?["id"];
            if (otw == null) return opub != null ? "w sklepie · brak zgłoszeń w toku" : "brak wersji w sklepie";
            var s = await Wyslij(HttpMethod.Get, $"applications/{appId}/submissions/{otw}/status");
            return "zgłoszenie w toku: " + Nazwa((string)s?["status"]);
        }

        public static string Nazwa(string s) => s switch
        {
            "PendingCommit" => "szkic (niewysłane)", "CommitStarted" => "przyjmowanie paczki", "CommitFailed" => "BŁĄD przyjęcia",
            "PreProcessing" => "przygotowanie", "PreProcessingFailed" => "BŁĄD przygotowania", "Certification" => "w certyfikacji",
            "CertificationFailed" => "NIE PRZESZŁO certyfikacji", "Release" => "publikowanie", "ReleaseFailed" => "BŁĄD publikacji",
            "Published" => "opublikowane", _ => s ?? "?"
        };

        // nowa paczka do sklepu: szkic (stary szkic jest kasowany; zgłoszenia w certyfikacji nie ruszamy), podmiana paczek, wgranie, wysłanie
        public async Task WyslijPaczke(string appId, string msix, string notatka, Action<string> log)
        {
            var a = await Wyslij(HttpMethod.Get, "applications/" + appId);
            var otw = (string)a?["pendingApplicationSubmission"]?["id"];
            if (otw != null)
            {
                var st = (string)(await Wyslij(HttpMethod.Get, $"applications/{appId}/submissions/{otw}/status"))?["status"];
                if (st != "PendingCommit" && st != "CommitFailed") throw new Exception("Poprzednie zgłoszenie jest jeszcze w toku (" + Nazwa(st) + ") – poczekaj na wynik albo anuluj je w Partner Center.");
                log("Kasuję niewysłany szkic zgłoszenia…");
                await Wyslij(HttpMethod.Delete, $"applications/{appId}/submissions/{otw}");
            }
            log("Tworzę nowe zgłoszenie (kopia obecnej strony w sklepie)…");
            var z = await Wyslij(HttpMethod.Post, $"applications/{appId}/submissions");
            var id = (string)z["id"]; var url = (string)z["fileUploadUrl"];
            var paczki = z["applicationPackages"] as JsonArray ?? new JsonArray();
            foreach (var p in paczki) p["fileStatus"] = "PendingDelete";
            var nazwa = Path.GetFileName(msix);
            paczki.Add(new JsonObject { ["fileName"] = nazwa, ["fileStatus"] = "PendingUpload", ["minimumDirectXVersion"] = "None", ["minimumSystemRam"] = "None" });
            z["applicationPackages"] = paczki;
            if (!string.IsNullOrWhiteSpace(notatka)) z["notesForCertification"] = notatka;
            log("Podmieniam paczkę w zgłoszeniu: " + nazwa);
            await Wyslij(HttpMethod.Put, $"applications/{appId}/submissions/{id}", z);

            log($"Wgrywam paczkę ({new FileInfo(msix).Length / 1024} KB)…");
            var zip = Path.Combine(Path.GetTempPath(), "velivo-sklep-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                using (var arch = ZipFile.Open(zip, ZipArchiveMode.Create)) arch.CreateEntryFromFile(msix, nazwa);
                using var fs = File.OpenRead(zip);
                var q = new HttpRequestMessage(HttpMethod.Put, url) { Content = new StreamContent(fs) };
                q.Headers.Add("x-ms-blob-type", "BlockBlob");
                var r = await Http.SendAsync(q);
                if (!r.IsSuccessStatusCode) throw new Exception($"Wgranie paczki nie powiodło się ({(int)r.StatusCode}): {Opis(await r.Content.ReadAsStringAsync())}");
            }
            finally { try { File.Delete(zip); } catch { } }

            log("Wysyłam do certyfikacji…");
            await Wyslij(HttpMethod.Post, $"applications/{appId}/submissions/{id}/commit");
            for (int i = 0; i < 90; i++)
            {
                await Task.Delay(10000);
                var s = await Wyslij(HttpMethod.Get, $"applications/{appId}/submissions/{id}/status");
                var st = (string)s?["status"];
                if (st == "CommitStarted") continue;
                if (st != null && st.EndsWith("Failed"))
                {
                    var b = new StringBuilder();
                    foreach (var e in s["statusDetails"]?["errors"] as JsonArray ?? new JsonArray()) b.Append("\n• ").Append((string)e?["details"] ?? (string)e?["code"]);
                    throw new Exception(Nazwa(st) + b);
                }
                log("Gotowe: " + Nazwa(st) + ". Wynik certyfikacji przyjdzie e-mailem (zwykle do 3 dni).");
                return;
            }
            log("Paczka wysłana, sklep jeszcze ją przyjmuje – stan sprawdzisz przyciskiem „Odśwież”.");
        }
    }
}
