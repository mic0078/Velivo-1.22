using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace VelivoSchowek
{
    // 🔗 dołączenie bez kodów (komputer i telefon tak samo): urządzenie bez grupy samo znajduje w sieci domowej mój komputer („szukam” → „tu”),
    // wysyła prośbę (VSJ1, klucz ECDH), właściciel klika „Tak” na tamtym komputerze - dopiero wtedy idzie klucz moich urządzeń (zaszyfrowany sekretem tej prośby).
    static class Parowanie
    {
        static readonly byte[] Znak = Encoding.ASCII.GetBytes("VSP1");
        static byte[] sekret;
        internal static Action<string, bool> Wynik;
        internal static Action<string, string, Action<bool>> Prosba;   // (nazwa urządzenia, skąd) - właściciel zatwierdza albo odrzuca
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (IPAddress Ip, bool K)> tu = new System.Collections.Concurrent.ConcurrentDictionary<string, (IPAddress, bool)>();
        static volatile bool dolaczam;
        internal static volatile bool Wyslana;   // prośba doszła do właściciela - samoczynne ponawianie się kończy (po „Nie” okienko nie wraca)

        static byte[] Pakiet(Dictionary<string, object> m) => Znak.Concat(Encoding.UTF8.GetBytes(Siec.Json.Serialize(m))).ToArray();

        internal static void Pakiet(byte[] b, IPEndPoint ep)
        {
            try
            {
                var m = Siec.Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(b, 4, b.Length - 4)); var t = m["t"] as string; var id = m.TryGetValue("id", out var x) ? x as string : null;
                if (id == null || id == Siec.MojeId) return;
                // ktoś szuka mojego komputera: odpowiadam, gdy mam grupę albo pyta telefon (telefon nigdy nie zakłada grupy); dwa nowe komputery bez grupy - dołącza ten o większym id (bez prośby w obie strony)
                if (t == "szukam" && (Siec.MaKlucz || m.ContainsKey("tel") || (!dolaczam && string.CompareOrdinal(Siec.MojeId, id) < 0))) Siec.WyslijJawny(Pakiet(new Dictionary<string, object> { ["t"] = "tu", ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["k"] = Siec.MaKlucz }), ep.Address);
                else if (t == "tu" && dolaczam) tu[id] = (ep.Address, m.TryGetValue("k", out var k) && k is bool kb && kb);
            }
            catch (Exception ex) { Log.Pisz("parowanie: " + ex.Message); }
        }

        // nowy komputer: szuka mojego komputera w sieci domowej i prosi o dołączenie (cicho = przy starcie, bez komunikatu, gdy nikogo nie ma)
        internal static void Dolacz(bool cicho = false)
        {
            if (dolaczam) return; dolaczam = true;
            new System.Threading.Thread(() =>
            {
                try
                {
                    tu.Clear(); var znak = Pakiet(new Dictionary<string, object> { ["t"] = "szukam", ["id"] = Siec.MojeId });
                    for (int i = 0; i < 8 && !tu.Values.Any(v => v.K); i++) { Siec.WyslijJawny(znak); System.Threading.Thread.Sleep(700); }
                    if (tu.IsEmpty) { if (!cicho) Wynik?.Invoke(Tr("Nie widzę w sieci domowej żadnego komputera z Velivo Schowek. Włącz Schowek na drugim komputerze i kliknij jeszcze raz."), false); return; }
                    var cel = tu.Values.OrderByDescending(v => v.K).First().Ip; string blad = null;
                    using (var ja = new ECDiffieHellmanCng(256) { KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash, HashAlgorithm = CngAlgorithm.Sha256 })
                    using (var c = new System.Net.Sockets.TcpClient())
                    {
                        if (!c.ConnectAsync(cel, Siec.Port).Wait(5000)) throw new Exception(Tr("komputer ") + cel + Tr(" nie odpowiada"));
                        c.ReceiveTimeout = 200000; var s = c.GetStream();
                        var zap = Encoding.UTF8.GetBytes(Siec.Json.Serialize(new Dictionary<string, object> { ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["pub"] = Convert.ToBase64String(ja.PublicKey.ToByteArray()) }));
                        var w = Encoding.ASCII.GetBytes("VSJ1").Concat(new[] { (byte)(zap.Length >> 8), (byte)zap.Length }).Concat(zap).ToArray(); s.Write(w, 0, w.Length); s.Flush();
                        Wyslana = true;
                        Wynik?.Invoke(Tr("Prośba wysłana – kliknij „Tak” na drugim komputerze (okienko „Velivo – prośba o dołączenie”)."), true);
                        byte[] Czytaj(int n) { var b = new byte[n]; for (int o = 0; o < n;) { int r = s.Read(b, o, n - o); if (r <= 0) throw new Exception(Tr("połączenie przerwane")); o += r; } return b; }
                        int dl = BitConverter.ToInt32(Czytaj(4), 0); if (dl <= 0 || dl > 65536) throw new Exception(Tr("zła odpowiedź"));
                        var m = Siec.Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(Czytaj(dl)));
                        if (!(m["ok"] is bool ok && ok)) blad = m.TryGetValue("e", out var e) ? e as string : "odmowa";
                        else
                        {
                            sekret = ja.DeriveKeyMaterial(ECDiffieHellmanCngPublicKey.FromByteArray(Convert.FromBase64String(m["pub"] as string), CngKeyBlobFormat.EccPublicBlob));
                            var key = Odszyfruj(m["c"] as string, m["iv"] as string, m["mac"] as string); sekret = null;
                            if (key == null) throw new Exception(Tr("klucz nieprawidłowy"));
                            Siec.ZapiszWlasny(key);
                            Wynik?.Invoke(Tr("✓ Ten komputer dołączył do Twoich urządzeń Velivo (") + (m["n"] as string) + Tr("). Wspólne foldery i schowek działają."), true); return;
                        }
                    }
                    Wynik?.Invoke(Tr("Nie udało się dołączyć: ") + blad, false);
                }
                catch (Exception ex) { Log.Pisz("dołączam: " + ex.Message); if (!cicho) Wynik?.Invoke(Tr("Nie udało się dołączyć: ") + ex.Message, false); }
                finally { dolaczam = false; }
            }) { IsBackground = true }.Start();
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
                if (Prosba == null) { Odp(new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("Schowek jeszcze się uruchamia") }); return; }
                if ((DateTime.UtcNow - ostatniaProsba).TotalSeconds < 5) { Odp(new Dictionary<string, object> { ["ok"] = false, ["e"] = Tr("spróbuj za chwilę") }); return; }   // bez zalewania okienkami
                ostatniaProsba = DateTime.UtcNow;
                bool? zgoda = null; var gotowe = new System.Threading.ManualResetEventSlim();
                var lokalny = skad.StartsWith("192.168.") || skad.StartsWith("10.") || skad.StartsWith("172.") || skad == "127.0.0.1";
                Prosba(nazwa, lokalny && skad != "127.0.0.1" ? Tr("z sieci domowej (") + skad + ")" : Tr("z internetu (przez serwer Velivo)"), ok => { zgoda = ok; gotowe.Set(); });
                c.ReceiveTimeout = 0; gotowe.Wait(TimeSpan.FromMinutes(3));
                if (zgoda != true) { Odp(new Dictionary<string, object> { ["ok"] = false, ["e"] = zgoda == false ? Tr("właściciel odrzucił prośbę") : Tr("nikt nie zatwierdził prośby (3 min)") }); Log.Pisz("dołączenie " + nazwa + " (" + skad + "): " + (zgoda == false ? "odrzucone" : "bez odpowiedzi")); return; }
                if (Siec.KluczGrupy == null) Siec.ZapiszWlasny(Convert.ToBase64String(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray()));   // pierwszy komputer - nowa grupa
                using (var ja2 = new ECDiffieHellmanCng(256) { KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash, HashAlgorithm = CngAlgorithm.Sha256 })
                {
                    var sek = ja2.DeriveKeyMaterial(ECDiffieHellmanCngPublicKey.FromByteArray(Convert.FromBase64String(m["pub"] as string), CngKeyBlobFormat.EccPublicBlob));
                    var (cc, iv, mac) = Szyfruj(Encoding.UTF8.GetBytes(Siec.KluczGrupy), sek);
                    Odp(new Dictionary<string, object> { ["ok"] = true, ["pub"] = Convert.ToBase64String(ja2.PublicKey.ToByteArray()), ["c"] = cc, ["iv"] = iv, ["mac"] = mac, ["id"] = Siec.MojeId, ["n"] = Siec.MojaNazwa, ["wan"] = Internet.MojeAdresy() });
                }
                Log.Pisz("dołączenie " + nazwa + " (" + skad + "): zatwierdzone");
                Wynik?.Invoke("✓ " + nazwa + Tr(" dołączył do Twoich urządzeń Velivo."), true);
            }
            catch (Exception ex) { Log.Pisz("dołączenie (" + skad + "): " + ex.Message); }
        }
    }
}
