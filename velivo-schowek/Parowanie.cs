using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace VelivoSchowek
{
    // 🔗 parowanie bez Velivo (gdy komputery nie są sparowane w Velivo albo go nie ma): na komputerze w grupie „Sparuj nowy komputer”, na nowym „Dołącz”.
    // Wymiana kluczy ECDH (P-256) i 6-cyfrowy kod liczony z tego samego sekretu - na obu ekranach ten sam kod, potwierdzony na OBU komputerach („Tak, ten sam”).
    // Dopiero po potwierdzeniu klucz grupy idzie (zaszyfrowany sekretem). Inny kod = ktoś trzeci w sieci - „Nie” i nic nie przechodzi.
    static class Parowanie
    {
        static readonly byte[] Znak = Encoding.ASCII.GetBytes("VSP1");
        internal static DateTime OtwarteDo, DolaczamDo;   // A: przyjmuje prośby do; B: prosi do
        static ECDiffieHellmanCng ja; static byte[] sekret; static string drugiId; static IPEndPoint drugiEp;
        static bool potwierdzilem; static string czekajacyKlucz;
        // (nazwa drugiego komputera, kod, odpowiedź Tak/Nie) - okno pyta; Wynik - komunikat słowami
        internal static Action<string, string, Action<bool>> Pytaj; internal static Action<string, bool> Wynik;
        internal static Action<string, string, Action<bool>> Prosba;   // (nazwa urządzenia, skąd) - właściciel zatwierdza albo odrzuca

        static byte[] Pakiet(Dictionary<string, object> m) => Znak.Concat(Encoding.UTF8.GetBytes(Siec.Json.Serialize(m))).ToArray();
        static void Nowy() { ja?.Dispose(); ja = new ECDiffieHellmanCng(256) { KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash, HashAlgorithm = CngAlgorithm.Sha256 }; sekret = null; drugiId = null; potwierdzilem = false; czekajacyKlucz = null; }
        static string Kod(byte[] s) { using (var h = SHA256.Create()) { var d = h.ComputeHash(s.Concat(Encoding.ASCII.GetBytes("kod")).ToArray()); return (BitConverter.ToUInt32(d, 0) % 1000000).ToString("000 000"); } }
        static byte[] Licz(string pub) => ja.DeriveKeyMaterial(ECDiffieHellmanCngPublicKey.FromByteArray(Convert.FromBase64String(pub), CngKeyBlobFormat.EccPublicBlob));

        // A: komputer w grupie (albo pierwszy) przyjmuje prośby przez 3 min
        internal static void Otworz() { Nowy(); OtwarteDo = DateTime.UtcNow.AddMinutes(3); DolaczamDo = DateTime.MinValue; }
        // B: nowy komputer prosi co 2 s przez 3 min
        internal static void Dolacz()
        {
            Nowy(); DolaczamDo = DateTime.UtcNow.AddMinutes(3); OtwarteDo = DateTime.MinValue;
            var pub = Convert.ToBase64String(ja.PublicKey.ToByteArray());
            new System.Threading.Thread(() =>
            {
                while (DateTime.UtcNow < DolaczamDo && sekret == null) { Siec.WyslijJawny(Pakiet(new Dictionary<string, object> { ["t"] = "prosba", ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["pub"] = pub })); System.Threading.Thread.Sleep(2000); }
                if (sekret == null && DateTime.UtcNow >= DolaczamDo) Wynik?.Invoke("Nie znaleziono komputera z otwartym parowaniem. Na komputerze, który już jest w grupie, kliknij „🔗 Sparuj nowy komputer” i spróbuj jeszcze raz.", false);
            }) { IsBackground = true }.Start();
        }

        internal static void Pakiet(byte[] b, IPEndPoint ep)
        {
            try
            {
                var m = Siec.Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(b, 4, b.Length - 4)); var t = m["t"] as string;
                if (t == "szukam" && Siec.MaKlucz) { Siec.WyslijJawny(Pakiet(new Dictionary<string, object> { ["t"] = "tu", ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa }), ep.Address); return; }   // 📱 telefon szuka mnie w Wi-Fi, żeby poprosić o dołączenie
                if (t == "prosba" && DateTime.UtcNow < OtwarteDo && sekret == null)
                {   // A: nowy komputer prosi
                    var id = m["id"] as string; var n = m["n"] as string ?? "?"; if (id == Siec.MojeId) return;
                    sekret = Licz(m["pub"] as string); drugiId = id; drugiEp = ep;
                    Siec.WyslijJawny(Pakiet(new Dictionary<string, object> { ["t"] = "odp", ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["do"] = id, ["pub"] = Convert.ToBase64String(ja.PublicKey.ToByteArray()) }), ep.Address);
                    var s0 = sekret;
                    Pytaj?.Invoke(n, Kod(sekret), ok =>
                    {
                        if (s0 != sekret) return;
                        if (!ok) { OtwarteDo = DateTime.MinValue; Wynik?.Invoke("Parowanie z " + n + " odrzucone – nic nie zostało wysłane.", false); return; }
                        var key = Siec.KluczGrupy; if (key == null) { key = Convert.ToBase64String(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray()); Siec.ZapiszWlasny(key); }   // pierwszy komputer - nowa grupa
                        var (c, iv, mac) = Szyfruj(Encoding.UTF8.GetBytes(key));
                        for (int i = 0; i < 3; i++) Siec.WyslijJawny(Pakiet(new Dictionary<string, object> { ["t"] = "klucz", ["id"] = Siec.MojeId, ["do"] = drugiId, ["c"] = c, ["iv"] = iv, ["mac"] = mac }), drugiEp.Address);
                        OtwarteDo = DateTime.MinValue;
                        Wynik?.Invoke("✓ " + n + " dołączył do Twoich komputerów (gdy na nim też potwierdzono kod).", true);
                    });
                }
                else if (t == "odp" && m["do"] as string == Siec.MojeId && DateTime.UtcNow < DolaczamDo && sekret == null)
                {   // B: komputer w grupie odpowiedział
                    sekret = Licz(m["pub"] as string); drugiId = m["id"] as string; var n = m["n"] as string ?? "?"; var s0 = sekret;
                    Pytaj?.Invoke(n, Kod(sekret), ok =>
                    {
                        if (s0 != sekret) return;
                        if (!ok) { DolaczamDo = DateTime.MinValue; Wynik?.Invoke("Parowanie przerwane – inny kod oznacza obcy komputer w sieci. Nic nie zostało przyjęte.", false); return; }
                        potwierdzilem = true; if (czekajacyKlucz != null) Przyjmij(czekajacyKlucz, n);
                    });
                }
                else if (t == "klucz" && m["do"] as string == Siec.MojeId && m["id"] as string == drugiId && sekret != null && DateTime.UtcNow < DolaczamDo)
                {   // B: klucz grupy - przyjęty tylko po moim „Tak, ten sam kod”
                    var key = Odszyfruj(m["c"] as string, m["iv"] as string, m["mac"] as string); if (key == null) return;
                    if (potwierdzilem) Przyjmij(key, "komputer"); else czekajacyKlucz = key;
                }
            }
            catch (Exception ex) { Log.Pisz("parowanie: " + ex.Message); }
        }
        static void Przyjmij(string key, string n)
        {
            if (DolaczamDo == DateTime.MinValue) return;
            Siec.ZapiszWlasny(key); DolaczamDo = DateTime.MinValue;
            Wynik?.Invoke("✓ Sparowano – ten komputer jest w grupie Twoich komputerów. Wspólne foldery i schowek działają.", true);
        }
        static (byte[] Ke, byte[] Km) Klucze(byte[] s = null) { s = s ?? sekret; using (var h = SHA256.Create()) return (h.ComputeHash(s.Concat(new byte[] { 1 }).ToArray()), h.ComputeHash(s.Concat(new byte[] { 2 }).ToArray())); }
        static (string, string, string) Szyfruj(byte[] p, byte[] s = null)
        {
            var (ke, km) = Klucze(s);
            using (var a = Aes.Create()) { a.Key = ke; a.GenerateIV(); var c = a.CreateEncryptor().TransformFinalBlock(p, 0, p.Length); using (var h = new HMACSHA256(km)) return (Convert.ToBase64String(c), Convert.ToBase64String(a.IV), Convert.ToBase64String(h.ComputeHash(a.IV.Concat(c).ToArray()))); }
        }
        static string Odszyfruj(string c64, string iv64, string mac64)
        {
            var (ke, km) = Klucze(); var c = Convert.FromBase64String(c64); var iv = Convert.FromBase64String(iv64);
            using (var h = new HMACSHA256(km)) if (!h.ComputeHash(iv.Concat(c).ToArray()).SequenceEqual(Convert.FromBase64String(mac64))) return null;
            using (var a = Aes.Create()) { a.Key = ke; a.IV = iv; return Encoding.UTF8.GetString(a.CreateDecryptor().TransformFinalBlock(c, 0, c.Length)); }
        }

        // 📱 prośba o dołączenie przez sieć (w domu albo z internetu przez serwer Velivo): urządzenie podaje nazwę i klucz ECDH, właściciel tego komputera zatwierdza,
        // dopiero wtedy idzie klucz moich urządzeń (zaszyfrowany wspólnym sekretem). Odpowiedź: 4 B długości + JSON. Bez kodu - zaufany = zatwierdzony przez właściciela.
        static DateTime ostatniaProsba;
        internal static void ProsbaPrzezSiec(System.Net.Sockets.TcpClient c, System.IO.Stream s)
        {
            var skad = (c.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "?";
            void Odp(Dictionary<string, object> o) { var b = Encoding.UTF8.GetBytes(Siec.Json.Serialize(o)); s.Write(BitConverter.GetBytes(b.Length), 0, 4); s.Write(b, 0, b.Length); s.Flush(); }
            try
            {
                var l = new byte[2]; for (int o = 0; o < 2;) { int r = s.Read(l, o, 2 - o); if (r <= 0) return; o += r; }
                int n = l[0] << 8 | l[1]; if (n <= 0 || n > 4096) return;
                var b = new byte[n]; for (int o = 0; o < n;) { int r = s.Read(b, o, n - o); if (r <= 0) return; o += r; }
                var m = Siec.Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(b));
                var nazwa = (m.TryGetValue("n", out var nn) ? nn as string : null) ?? "?"; if (nazwa.Length > 60) nazwa = nazwa.Substring(0, 60);
                if (!Siec.MaKlucz || Prosba == null) { Odp(new Dictionary<string, object> { ["ok"] = false, ["e"] = "ten komputer nie ma jeszcze grupy urządzeń" }); return; }
                if ((DateTime.UtcNow - ostatniaProsba).TotalSeconds < 5) { Odp(new Dictionary<string, object> { ["ok"] = false, ["e"] = "spróbuj za chwilę" }); return; }   // bez zalewania okienkami
                ostatniaProsba = DateTime.UtcNow;
                bool? zgoda = null; var gotowe = new System.Threading.ManualResetEventSlim();
                var lokalny = skad.StartsWith("192.168.") || skad.StartsWith("10.") || skad.StartsWith("172.") || skad == "127.0.0.1";
                Prosba(nazwa, lokalny && skad != "127.0.0.1" ? "z sieci domowej (" + skad + ")" : "z internetu (przez serwer Velivo)", ok => { zgoda = ok; gotowe.Set(); });
                c.ReceiveTimeout = 0; gotowe.Wait(TimeSpan.FromMinutes(3));
                if (zgoda != true) { Odp(new Dictionary<string, object> { ["ok"] = false, ["e"] = zgoda == false ? "właściciel odrzucił prośbę" : "nikt nie zatwierdził prośby (3 min)" }); Log.Pisz("dołączenie " + nazwa + " (" + skad + "): " + (zgoda == false ? "odrzucone" : "bez odpowiedzi")); return; }
                using (var ja2 = new ECDiffieHellmanCng(256) { KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash, HashAlgorithm = CngAlgorithm.Sha256 })
                {
                    var sek = ja2.DeriveKeyMaterial(ECDiffieHellmanCngPublicKey.FromByteArray(Convert.FromBase64String(m["pub"] as string), CngKeyBlobFormat.EccPublicBlob));
                    var (cc, iv, mac) = Szyfruj(Encoding.UTF8.GetBytes(Siec.KluczGrupy), sek);
                    Odp(new Dictionary<string, object> { ["ok"] = true, ["pub"] = Convert.ToBase64String(ja2.PublicKey.ToByteArray()), ["c"] = cc, ["iv"] = iv, ["mac"] = mac, ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["wan"] = Internet.MojeAdresy() });
                }
                Log.Pisz("dołączenie " + nazwa + " (" + skad + "): zatwierdzone");
                Wynik?.Invoke("✓ " + nazwa + " dołączył do Twoich urządzeń Velivo.", true);
            }
            catch (Exception ex) { Log.Pisz("dołączenie (" + skad + "): " + ex.Message); }
        }
    }
}
