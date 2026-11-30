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
        static (byte[] Ke, byte[] Km) Klucze() { using (var h = SHA256.Create()) return (h.ComputeHash(sekret.Concat(new byte[] { 1 }).ToArray()), h.ComputeHash(sekret.Concat(new byte[] { 2 }).ToArray())); }
        static (string, string, string) Szyfruj(byte[] p)
        {
            var (ke, km) = Klucze();
            using (var a = Aes.Create()) { a.Key = ke; a.GenerateIV(); var c = a.CreateEncryptor().TransformFinalBlock(p, 0, p.Length); using (var h = new HMACSHA256(km)) return (Convert.ToBase64String(c), Convert.ToBase64String(a.IV), Convert.ToBase64String(h.ComputeHash(a.IV.Concat(c).ToArray()))); }
        }
        static string Odszyfruj(string c64, string iv64, string mac64)
        {
            var (ke, km) = Klucze(); var c = Convert.FromBase64String(c64); var iv = Convert.FromBase64String(iv64);
            using (var h = new HMACSHA256(km)) if (!h.ComputeHash(iv.Concat(c).ToArray()).SequenceEqual(Convert.FromBase64String(mac64))) return null;
            using (var a = Aes.Create()) { a.Key = ke; a.IV = iv; return Encoding.UTF8.GetString(a.CreateDecryptor().TransformFinalBlock(c, 0, c.Length)); }
        }
    }
}
