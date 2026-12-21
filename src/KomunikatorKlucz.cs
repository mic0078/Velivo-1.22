using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Velivo
{
    // 🔐 własny klucz rozmowy: kontakt przedstawiony przez kogoś trzeciego (serwer, „Połącz moich znajomych”) dostał klucz od przedstawiającego -
    // urządzenia obu osób same wymieniają nowy klucz ECDH (P-256, jak parowanie w domu). Przedstawiający (administrator) go nie zna.
    // Tylko między osobami: rozmowy z serwerem (jego klucz znają moje inne serwery - zastępstwo) zostają bez zmian. Starsza wersja drugiej strony (bez „rk”) - stary klucz.
    // k=1 (inicjator - mniejszy identyfikator): jego klucz publiczny; k=2: odpowiedź z kluczem drugiej strony (nowy klucz czeka); k=3: inicjator już nowym kluczem - druga strona przełącza się,
    // gdy wiadomość odczyta nowym kluczem. Wiadomości w trakcie zamiany są ponawiane (każda próba szyfrowana bieżącym kluczem), więc nic nie ginie.
    public partial class MainWindow
    {
        const string KomRekeyTag = "\u0001velivo-klucz\n";
        const string KomRekeyLabel = "velivo-klucz";
        readonly ConcurrentDictionary<string, bool> _komRk = new ConcurrentDictionary<string, bool>();   // kontakt umie wymienić klucz (ogłasza „rk”)
        readonly ConcurrentDictionary<string, (ECDiffieHellman eph, byte[] pub, string r, DateTime at)> _komRekeyEph = new ConcurrentDictionary<string, (ECDiffieHellman, byte[], string, DateTime)>();

        bool KomRekeyDone(string id) => (_komOpt["kluczWlasny"] as JsonArray)?.Any(x => (string)x == id) == true;
        // osoba ↔ osoba: ani ja, ani kontakt nie jesteśmy serwerem; grupa i ja sam - nie
        bool KomRekeyFor(KomContact c) => c != null && !c.IsGroup && c.Id != _komId && _komRelayListener == null && string.IsNullOrEmpty(c.Relay) && _komRk.ContainsKey(c.Id) && !KomRekeyDone(c.Id);

        // kontakt ogłosił się (p2p-here z „rk”) - inicjator zaczyna zamianę (najwyżej raz na 10 min, aż się uda)
        void KomRekeyStart(KomContact c)
        {
            try
            {
                if (KomRekeyDone(c.Id)) { if (KomRekeyOld(c.Id) != null) KomRekeyRepeat(c); return; }   // druga strona jeszcze nie napisała nowym kluczem - przypomnienie
                if (!KomRekeyFor(c) || string.CompareOrdinal(_komId, c.Id) > 0) return;
                if (_komRekeyEph.TryGetValue(c.Id, out var e0) && DateTime.UtcNow - e0.at < TimeSpan.FromMinutes(10)) return;
                var eph = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256); var pub = eph.ExportSubjectPublicKeyInfo(); var r = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
                if (_komRekeyEph.TryRemove(c.Id, out var old)) old.eph.Dispose();
                _komRekeyEph[c.Id] = (eph, pub, r, DateTime.UtcNow);
                KomRekeySend(c, new JsonObject { ["k"] = 1, ["pub"] = Convert.ToBase64String(pub), ["r"] = r });
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        void KomRekeySend(KomContact c, JsonObject o) => KomDeliver(c, new KomMsg { Mine = true, Text = KomRekeyTag + o.ToJsonString(), Ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Mid = Guid.NewGuid().ToString("N") });

        void KomRekeyIn(KomContact c, string body)
        {
            try
            {
                var o = JsonNode.Parse(body) as JsonObject; if (o == null || c.IsGroup) return;
                int k = (int?)o["k"] ?? 0; var r = (string)o["r"] ?? "";
                if (k == 1 && string.CompareOrdinal(c.Id, _komId) < 0 && _komRelayListener == null && string.IsNullOrEmpty(c.Relay))
                {   // druga strona: mój klucz publiczny w odpowiedzi, nowy klucz czeka, aż inicjator napisze nim pierwszą wiadomość
                    var pa = Convert.FromBase64String((string)o["pub"] ?? "");
                    using var eph = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256); var pb = eph.ExportSubjectPublicKeyInfo();
                    var nk = KomAgree(eph, pa, KomRekeyLabel, pa, pb);
                    if (_komOpt["kluczNowy"] is not JsonObject nw) _komOpt["kluczNowy"] = nw = new JsonObject();
                    nw[c.Id] = Convert.ToBase64String(nk); KomSave();
                    KomRekeySend(c, new JsonObject { ["k"] = 2, ["pub"] = Convert.ToBase64String(pb), ["r"] = r });
                }
                else if (k == 2 && _komRekeyEph.TryGetValue(c.Id, out var e) && e.r == r)
                {   // inicjator: nowy klucz od razu, potwierdzenie już nim zaszyfrowane
                    var nk = KomAgree(e.eph, Convert.FromBase64String((string)o["pub"] ?? ""), KomRekeyLabel, e.pub, Convert.FromBase64String((string)o["pub"] ?? ""));
                    _komRekeyEph.TryRemove(c.Id, out _); e.eph.Dispose();
                    KomRekeyUse(c, nk);
                    KomRekeySend(c, new JsonObject { ["k"] = 3, ["r"] = r });
                }
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        // wiadomość nie dała się odczytać bieżącym kluczem - może to już nowy klucz (druga strona przełączyła się pierwsza)
        byte[] KomRekeyPending(string id) { try { return _komOpt["kluczNowy"] is JsonObject nw && (string)nw[id] is string s ? Convert.FromBase64String(s) : null; } catch (Exception) { return null; } }
        byte[] KomRekeyOld(string id) { try { return _komOpt["kluczStary"] is JsonObject st && (string)st[id] is string s ? Convert.FromBase64String(s) : null; } catch (Exception) { return null; } }
        // druga strona napisała nowym kluczem - stary klucz (znany przedstawiającemu) przestaje być przyjmowany
        void KomRekeyConfirm(string id) { if (_komOpt["kluczStary"] is JsonObject st && st.ContainsKey(id)) { st.Remove(id); KomSave(); } }
        readonly ConcurrentDictionary<string, DateTime> _komRekeyRep = new ConcurrentDictionary<string, DateTime>();
        void KomRekeyRepeat(KomContact c)
        {
            if (_komRekeyRep.TryGetValue(c.Id, out var at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(1)) return;
            _komRekeyRep[c.Id] = DateTime.UtcNow; Dispatcher.BeginInvoke(new Action(() => KomRekeySend(c, new JsonObject { ["k"] = 3 })));
        }
        void KomRekeyUse(KomContact c, byte[] nk)
        {
            if (_komOpt["kluczStary"] is not JsonObject st) _komOpt["kluczStary"] = st = new JsonObject();
            st[c.Id] = Convert.ToBase64String(c.Key);   // stary - tylko do odczytu spóźnionych wiadomości od drugiej strony
            c.Key = nk;
            if (_komOpt["kluczNowy"] is JsonObject nw) nw.Remove(c.Id);
            if (_komOpt["kluczWlasny"] is not JsonArray a) _komOpt["kluczWlasny"] = a = new JsonArray();
            if (!a.Any(x => (string)x == c.Id)) a.Add(c.Id);
            KomSave(); App.LogInfo("Komunikator: " + c.Name + " – własny klucz rozmowy (wymieniony między urządzeniami)");
        }
    }
}
