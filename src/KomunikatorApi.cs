using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Velivo
{
    // 🔌 API serwera (HTTP, tylko ten komputer: 127.0.0.1:41930) - inne programy pytają serwer o stan i wydają polecenia administratora.
    // Klucz API w pliku api-klucz.txt (folder danych); każde zapytanie: nagłówek „Authorization: Bearer <klucz>” albo ?klucz=<klucz>.
    // Polecenia idą tą samą drogą co z panelu (KomAdmSend: podpisane, w dzienniku operacji adm.log). Opis: dokumentacja/api-serwerow.md
    public partial class MainWindow
    {
        public const int KomApiPort = 41930;
        // ⏱ pomiar zacięć: każda czynność w wątku okna dłuższa niż 0,1 s (tymczasowo, audyt przycięć; było 0,5 s) - wpis w Błędach Velivo z nazwą funkcji (zamiast zgadywania, co zawiesza Velivo)
        bool _komUiWatch; long _komOpT; System.Windows.Threading.DispatcherOperation _komOpCur; readonly Dictionary<string, DateTime> _komUiLast = new Dictionary<string, DateTime>();
        void KomUiWatch()
        {   // bez przydziałów pamięci na każdą czynność: tylko znacznik czasu; nazwa funkcji odczytywana dopiero przy zacięciu > 0,1 s
            if (_komUiWatch) return; _komUiWatch = true;
            Dispatcher.Hooks.OperationStarted += (s, e) => { _komOpCur = e.Operation; _komOpT = System.Diagnostics.Stopwatch.GetTimestamp(); };
            Dispatcher.Hooks.OperationCompleted += (s, e) =>
            {
                if (!ReferenceEquals(e.Operation, _komOpCur)) return; _komOpCur = null;
                var ms = (System.Diagnostics.Stopwatch.GetTimestamp() - _komOpT) * 1000 / System.Diagnostics.Stopwatch.Frequency; if (ms < 100) return;
                try
                {
                    string name = "?"; var d = e.Operation.GetType().GetField("_method", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(e.Operation) as Delegate;
                    if (d != null)
                    {   // pełna nazwa: klasa zewnętrzna i biblioteka (samo „<>c.<Restart>” nie mówiło, czyj to kod); przy menu - podpis klikniętej pozycji
                        var t = d.Method.DeclaringType; var outer = t; while (outer?.DeclaringType != null) outer = outer.DeclaringType;
                        name = (outer != null && outer != t ? outer.Name + "+" : "") + t?.Name + "." + d.Method.Name;
                        var asm = t?.Assembly.GetName().Name; if (asm != null && asm != "Velivo") name += " [" + asm + "]";
                        if (d.Target is System.Windows.Controls.MenuItem mi) name += " „" + mi.Header + "”";
                        else if (e.Operation.GetType().GetField("_args", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(e.Operation) is System.Windows.Controls.MenuItem ma) name += " „" + ma.Header + "”";
                    }
                    if (_komUiLast.TryGetValue(name, out var lt) && DateTime.UtcNow - lt < TimeSpan.FromMinutes(1)) return; _komUiLast[name] = DateTime.UtcNow;
                    App.LogInfo("ZACIĘCIE okna Velivo: " + ms + " ms – " + name);
                }
                catch (Exception) { }
            };
        }
        TcpListener _komApi;
        string KomApiKey()
        {
            if ((string)_komOpt["apiKey"] is not { Length: 43 } k) { _komOpt["apiKey"] = k = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_'); KomSave(); }
            try { var f = Path.Combine(DataDir, "api-klucz.txt"); if (!File.Exists(f) || File.ReadAllText(f).Trim() != k) File.WriteAllText(f, k); } catch (Exception) { }
            return k;
        }
        void KomApiStart()
        {
            if (_komApi != null || KomOddany) return;   // każde Velivo (polecenia innym serwerom i konta - gdy jest serwerem)
            try { var l = new TcpListener(IPAddress.Loopback, KomApiPort); l.Start(); _komApi = l; } catch (Exception ex) { App.LogInfo("API serwera: port " + KomApiPort + " zajęty – " + ex.Message); return; }
            var key = KomApiKey();
            App.LogInfo("API serwera: http://127.0.0.1:" + KomApiPort + "/api (klucz w api-klucz.txt)");
            _ = Task.Run(async () =>
            {
                while (_komApi != null)
                {
                    TcpClient cl; try { cl = await _komApi.AcceptTcpClientAsync(); } catch (Exception) { break; }
                    _ = Task.Run(() => KomApiServe(cl, key));
                }
            });
        }
        async Task KomApiServe(TcpClient cl, string key)
        {
            using (cl)
            try
            {
                cl.ReceiveTimeout = 5000; var s = cl.GetStream(); var r = new StreamReader(s, Encoding.UTF8);
                var first = (await r.ReadLineAsync()) ?? ""; var parts = first.Split(' '); if (parts.Length < 2) return;
                string auth = null; string line;
                while (!string.IsNullOrEmpty(line = await r.ReadLineAsync())) if (line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase)) auth = line.Substring(14).Trim();
                var url = parts[1]; var path = url.Split('?')[0].TrimEnd('/');
                var q = (url.Contains('?') ? url.Substring(url.IndexOf('?') + 1) : "").Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Split('=', 2)).ToDictionary(x => Uri.UnescapeDataString(x[0]), x => x.Length > 1 ? Uri.UnescapeDataString(x[1]) : "");
                var given = auth != null && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth.Substring(7).Trim() : q.GetValueOrDefault("klucz");
                int code = 200; JsonNode body;
                if (path == "/api/wyzwanie" || path == "/api/zaloguj") body = KomApiHw(path, q, ref code);   // 🔑 logowanie kluczem sprzętowym - bez klucza API
                else if (given == null || !(CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(key)) || KomApiTokenOk(given))) { code = 401; body = new JsonObject { ["blad"] = "zły albo brak klucza API (api-klucz.txt w folderze danych Velivo)" }; }
                else body = await Dispatcher.InvokeAsync(() => KomApiRun(path, q, ref code)).Task;
                var d = Encoding.UTF8.GetBytes(body.ToJsonString());
                var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + (code == 200 ? " OK" : " Error") + "\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: " + d.Length + "\r\nConnection: close\r\n\r\n");
                await s.WriteAsync(h); await s.WriteAsync(d);
            }
            catch (Exception) { }
        }
        // 🔑 klucz sprzętowy administratora (te same klucze co w panelu, WebAuthn/FIDO2, rpId velivo.local):
        // 1) GET /api/wyzwanie → challenge; 2) klient FIDO2 podpisuje kluczem (dotknięcie); 3) GET /api/zaloguj?id=&authData=&clientData=&sig= (base64url)
        // → token; token działa jak klucz API i wygasa po 15 min bez zapytań (jak sesja panelu)
        readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> _komApiCh = new(), _komApiTok = new();
        bool KomApiTokenOk(string t)
        {
            if (!_komApiTok.TryGetValue(t, out var at)) return false;
            if (DateTime.UtcNow - at > TimeSpan.FromMinutes(15)) { _komApiTok.TryRemove(t, out _); return false; }
            _komApiTok[t] = DateTime.UtcNow; return true;
        }
        static byte[] KomB64u(string s) { if (s == null) return null; s = s.Replace('-', '+').Replace('_', '/').Replace(' ', '+'); s += new string('=', (4 - s.Length % 4) % 4); try { return Convert.FromBase64String(s); } catch (Exception) { return null; } }
        static string KomB64uOut(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        JsonNode KomApiHw(string path, Dictionary<string, string> q, ref int code)
        {
            var keys = KomHwKeys();
            if (keys.Count == 0) { code = 404; return new JsonObject { ["blad"] = "brak kluczy sprzętowych administratora – dodaj w panelu (zakładka Klucze)" }; }
            foreach (var old in _komApiCh.Where(x => DateTime.UtcNow - x.Value > TimeSpan.FromMinutes(2)).ToList()) _komApiCh.TryRemove(old.Key, out _);
            if (path == "/api/wyzwanie")
            {
                var ch = KomB64uOut(RandomNumberGenerator.GetBytes(32)); _komApiCh[ch] = DateTime.UtcNow;
                return new JsonObject { ["challenge"] = ch, ["rpId"] = BankRpId, ["allowCredentials"] = new JsonArray(keys.Select(k => (JsonNode)KomB64uOut(Convert.FromBase64String(k.Id))).ToArray()), ["waznosc"] = "2 min" };
            }
            var id = KomB64u(q.GetValueOrDefault("id")); var ad = KomB64u(q.GetValueOrDefault("authData")); var cd = KomB64u(q.GetValueOrDefault("clientData")); var sig = KomB64u(q.GetValueOrDefault("sig"));
            JsonNode Fail(string why) { KomAdmLog("API", Guid.NewGuid().ToString("N"), "logowanie-klucz", "API", KomSrvTag(_komId), "odrzucono: " + why); return new JsonObject { ["blad"] = why }; }
            code = 401;
            if (id == null || ad == null || cd == null || sig == null || ad.Length < 37) return Fail("brak pól id, authData, clientData, sig");
            var key = keys.FirstOrDefault(k => Convert.FromBase64String(k.Id).AsSpan().SequenceEqual(id)); if (key == null) return Fail("nieznany klucz sprzętowy");
            JsonNode c; try { c = JsonNode.Parse(cd); } catch (Exception) { return Fail("zły clientData"); }
            var ch2 = (string)c?["challenge"];
            if ((string)c?["type"] != "webauthn.get" || ch2 == null || !_komApiCh.TryRemove(ch2, out _)) return Fail("nieznane albo przeterminowane wyzwanie");
            if (!ad.AsSpan(0, 32).SequenceEqual(SHA256.HashData(Encoding.UTF8.GetBytes(BankRpId))) || (ad[32] & 1) == 0) return Fail("klucz nie potwierdził dotknięcia albo inny rpId");
            bool ok;
            using (var ec = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = Convert.FromBase64String(key.X), Y = Convert.FromBase64String(key.Y) } }))
                ok = ec.VerifyData(ad.Concat(SHA256.HashData(cd)).ToArray(), sig, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            if (!ok) return Fail("zły podpis klucza");
            code = 200; var tok = KomB64uOut(RandomNumberGenerator.GetBytes(32)); _komApiTok[tok] = DateTime.UtcNow;
            KomAdmLog("API", Guid.NewGuid().ToString("N"), "logowanie-klucz", "API", KomSrvTag(_komId), "zalogowano kluczem: " + (key.Name ?? "?"));
            return new JsonObject { ["token"] = tok, ["klucz"] = key.Name, ["wygasa"] = "po 15 min bez zapytań" };
        }
        JsonNode KomApiRun(string path, System.Collections.Generic.Dictionary<string, string> q, ref int code)
        {
            switch (path)
            {
                case "/api": case "/api/pomoc":
                    return new JsonObject { ["api"] = "Velivo – serwer " + Environment.MachineName, ["zapytania"] = new JsonArray("GET /api/stan", "GET /api/serwery", "GET /api/polecenia", "GET /api/polecenie?serwer=<id|*>&op=<czynność>[&arg=…]", "GET /api/dziennik", "GET /api/konta", "GET /api/konto/usun?id=<id konta>", "GET /api/klucze", "GET /api/kontakty", "GET /api/wyslij?do=<id kontaktu>&tekst=<wiadomość>", "GET /api/dzwon?kto=<imię jak powiedziane>|do=<id>[&wideo=1]", "GET /api/wyzwanie (bez klucza API)", "GET /api/zaloguj?id=&authData=&clientData=&sig= (bez klucza API)") };
                case "/api/stan": return KomSrvInfoNow();
                case "/api/serwery":
                    var a = new JsonArray();
                    a.Add(new JsonObject { ["id"] = _komId, ["ten"] = true, ["stan"] = KomSrvInfoNow() });
                    foreach (var kv in _komSrvInfo.Where(x => x.Key != _komId)) a.Add(new JsonObject { ["id"] = kv.Key, ["ostatnio"] = kv.Value.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), ["dziala"] = DateTime.UtcNow - kv.Value.At < TimeSpan.FromMinutes(3), ["stan"] = kv.Value.Info.DeepClone() });
                    return a;
                case "/api/polecenia": return new JsonArray(KomAdmOps.Select(o => (JsonNode)new JsonObject { ["op"] = o.Op, ["opis"] = o.Name }).ToArray());
                case "/api/polecenie":
                    var op = q.GetValueOrDefault("op"); var to = q.GetValueOrDefault("serwer") ?? _komId;
                    if (op == null || !KomAdmOps.Any(o => o.Op == op)) { code = 400; return new JsonObject { ["blad"] = "nieznana czynność – lista: /api/polecenia" }; }
                    if (to != "*" && to != _komId && !_komSrvInfo.ContainsKey(to)) { code = 404; return new JsonObject { ["blad"] = "nie znam takiego serwera – lista: /api/serwery" }; }
                    KomAdmSend(to, op, q.GetValueOrDefault("arg"));
                    return new JsonObject { ["wyslane"] = true, ["op"] = op, ["serwer"] = to, ["wynik"] = "w dzienniku operacji: /api/dziennik" };
                case "/api/konta":   // 📝 konta (numer + PIN) - wspólne dla moich serwerów; bez PIN-u
                    return new JsonArray(KomAccounts().Select(kv => (JsonNode)new JsonObject { ["id"] = kv.Key, ["imie"] = (string)kv.Value?["name"], ["numer"] = (string)kv.Value?["nr"], ["zalozone"] = DateTimeOffset.FromUnixTimeMilliseconds((long?)kv.Value?["at"] ?? 0).LocalDateTime.ToString("yyyy-MM-dd HH:mm"), ["wSieci"] = KomOnlineAny(kv.Key) }).ToArray());
                case "/api/konto/usun":   // jak w panelu: konto, skrzynka i osoba na wszystkich moich serwerach
                    var id = q.GetValueOrDefault("id");
                    if (id == null || !KomAccounts().ContainsKey(id)) { code = 404; return new JsonObject { ["blad"] = "nie ma takiego konta – lista: /api/konta" }; }
                    KomAccounts().Remove(id); _komStore.TryRemove(id, out _); try { Directory.Delete(KomBoxDir(id), true); } catch (Exception) { } KomForget(id, true); KomSave();
                    KomAdmLog("API", Guid.NewGuid().ToString("N"), "konto-usun", "API", KomSrvTag(_komId), "usunięto konto " + id.Substring(0, Math.Min(6, id.Length)) + " na wszystkich moich serwerach");
                    return new JsonObject { ["usuniete"] = true, ["id"] = id };
                case "/api/kontakty":   // 🆘 osoby z rozmów (bez grup) - np. dla Velivo Asystenta (wybór, komu wysłać prośbę o pomoc)
                    return new JsonArray(_komContacts.Where(c => !c.IsGroup).Select(c => (JsonNode)new JsonObject { ["id"] = c.Id, ["nazwa"] = c.Name }).ToArray());
                case "/api/wyslij":   // ✉ wiadomość do osoby jak wpisana w oknie rozmowy (ta sama droga, szyfrowanie i skrzynka serwera)
                    var kto = _komContacts.FirstOrDefault(c => !c.IsGroup && c.Id == q.GetValueOrDefault("do")); var tekst = q.GetValueOrDefault("tekst")?.Trim();
                    if (kto == null) { code = 404; return new JsonObject { ["blad"] = "nie ma takiej osoby – lista: /api/kontakty" }; }
                    if (string.IsNullOrEmpty(tekst)) { code = 400; return new JsonObject { ["blad"] = "pusta wiadomość" }; }
                    KomSend(kto, tekst); KomSave(); _komRefresh?.Invoke();
                    return new JsonObject { ["wyslane"] = true, ["do"] = kto.Name };
                case "/api/dzwon":   // 📞 rozmowa głosowa (albo wideo) z osobą - po id albo po imieniu powiedzianym do Velivo Asystenta (to samo okno rozmowy co z komunikatora)
                    {
                        var osoby = _komContacts.Where(c => !c.IsGroup).ToList(); KomContact cel = osoby.FirstOrDefault(c => c.Id == q.GetValueOrDefault("do"));
                        if (cel == null && q.GetValueOrDefault("kto") is string imie && imie.Trim().Length > 0)
                        {
                            var nq = Dopasowanie.Norm(imie); var traf = osoby.Select(c => (c, s: Dopasowanie.Podobne(nq, Dopasowanie.Norm(c.Name)))).Where(x => x.s >= 0.6).OrderByDescending(x => x.s).ToList();
                            if (traf.Count == 1 || (traf.Count > 1 && traf[0].s >= 0.95 && traf[0].s - traf[1].s >= 0.04)) cel = traf[0].c;
                            else if (traf.Count > 1) return new JsonObject { ["kandydaci"] = new JsonArray(traf.Take(6).Select(x => (JsonNode)new JsonObject { ["id"] = x.c.Id, ["nazwa"] = x.c.Name }).ToArray()) };
                        }
                        if (cel == null) { code = 404; return new JsonObject { ["blad"] = "nie ma takiej osoby w rozmowach" }; }
                        KomOpenCall(cel, true, q.GetValueOrDefault("wideo") != "1");
                        return new JsonObject { ["dzwonie"] = cel.Name };
                    }
                case "/api/klucze": return new JsonArray(KomHwKeys().Select(k => (JsonNode)new JsonObject { ["nazwa"] = k.Name, ["id"] = KomB64uOut(Convert.FromBase64String(k.Id)) }).ToArray());
                case "/api/dziennik":
                    var f = Path.Combine(DataDir, "adm.log");
                    return new JsonArray((File.Exists(f) ? File.ReadAllLines(f).Where(x => x.Length > 0).TakeLast(200) : Enumerable.Empty<string>()).Select(x => (JsonNode)x).ToArray());
                default: code = 404; return new JsonObject { ["blad"] = "nie ma takiego zapytania – lista: /api" };
            }
        }
    }
}
