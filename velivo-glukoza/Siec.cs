using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoGlukoza
{
    // 🏠 moje komputery uzupełniają sobie historię (właściciel 2026-12-16): luka na jednym (był wyłączony) z odczytów drugiego.
    // Tylko komputery sparowane kluczem sieci domowej Velivo (ten sam co Pilot i synchronizacja), TCP 41950 w sieci domowej,
    // obie strony dowodzą znajomości klucza (wyzwanie HMAC), dane szyfrowane AES-256 + HMAC; brak klucza = nic nie robi.
    // Wymiana godzinami: wysyłam, ile odczytów mam w każdej godzinie 90 dni, drugi odsyła tylko godziny, w których ma ich więcej.
    // W wersji ze sklepu Microsoft wyłączone (program w pakiecie bez nasłuchu w sieci) - sprawdzane przy starcie, nie stałą budowy (VELIVO_SKLEP jest w każdej budowie).
    static class Siec
    {
        internal const int Port = 41950;
        static byte[] kAuth, kAes, kMac; static DateTime kluczZ;
        static readonly string PlikKlucza = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Dane", "lan-sync-key.dpapi");
        internal static event Action Uzupelniono;   // nowe odczyty z innego komputera - okno odświeża wykres
        static readonly HashSet<string> Rozmowcy = new HashSet<string>();
        // 🏠 lustro (wpisy, przypomnienia, usunięte): paczka i scalenie w wątku okna (ustawia App)
        internal static Func<string> Pakiet; internal static Func<string, bool> Scal;
        static readonly AutoResetEvent zmiana = new AutoResetEvent(false);
        internal static void Zmiana() => zmiana.Set();   // zmiana u mnie - wyślij moim komputerom od razu (po 3 s, zbiera kilka zmian naraz)

        // klucz sieci domowej Velivo (zapisany przez Velivo / Odtwarzacz przy parowaniu, DPAPI konta) - ponownie z dysku po zmianie pliku
        static bool Klucz()
        {
            try
            {
                if (!File.Exists(PlikKlucza)) { kAuth = null; return false; }
                var t = File.GetLastWriteTimeUtc(PlikKlucza); if (kAuth != null && t == kluczZ) return true;
                var k = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(PlikKlucza), Encoding.UTF8.GetBytes("Velivo.LanSyncKey.v1"), DataProtectionScope.CurrentUser)).Trim();
                if (Encoding.UTF8.GetByteCount(k) < 24) { kAuth = null; return false; }
                byte[] m; using (var d = new Rfc2898DeriveBytes(k, Encoding.UTF8.GetBytes("Velivo LAN sync v1"), 250000, HashAlgorithmName.SHA256)) m = d.GetBytes(64);
                byte[] H(string s) { using (var h = new HMACSHA256(m)) return h.ComputeHash(Encoding.UTF8.GetBytes(s)); }
                kAuth = H("glukoza-auth"); kAes = H("glukoza-aes"); kMac = H("glukoza-mac"); kluczZ = t; return true;
            }
            catch (Exception ex) { Dane.Log("sieć: klucz - " + ex.Message); kAuth = null; return false; }
        }

        static byte[] Hm(byte[] k, params byte[][] cz) { using (var h = new HMACSHA256(k)) { foreach (var c in cz) h.TransformBlock(c, 0, c.Length, null, 0); h.TransformFinalBlock(new byte[0], 0, 0); return h.Hash; } }
        static byte[] B(string s) => Encoding.UTF8.GetBytes(s);
        static bool Rowne(byte[] a, byte[] b) { if (a == null || b == null || a.Length != b.Length) return false; int r = 0; for (int i = 0; i < a.Length; i++) r |= a[i] ^ b[i]; return r == 0; }

        // ramka: długość (4 bajty) + treść; limit 16 MB
        static void Wyslij(Stream s, byte[] d) { s.Write(BitConverter.GetBytes(d.Length), 0, 4); s.Write(d, 0, d.Length); }
        static byte[] Czytaj(Stream s, int max = 16 << 20)
        {
            var n = Dokladnie(s, 4); int len = BitConverter.ToInt32(n, 0);
            if (len < 0 || len > max) throw new IOException("ramka " + len); return Dokladnie(s, len);
        }
        static byte[] Dokladnie(Stream s, int n) { var b = new byte[n]; for (int o = 0; o < n;) { int r = s.Read(b, o, n - o); if (r <= 0) throw new IOException("koniec połączenia"); o += r; } return b; }

        // szyfrowanie: AES-256-CBC (losowy IV) + HMAC-SHA256 z wyzwaniem tej rozmowy (nie da się odtworzyć starej rozmowy)
        static byte[] Szyfruj(byte[] d, byte[] wiaz)
        {
            using (var a = Aes.Create())
            {
                a.Key = kAes; a.GenerateIV(); byte[] c; using (var e = a.CreateEncryptor()) c = e.TransformFinalBlock(d, 0, d.Length);
                var mac = Hm(kMac, wiaz, a.IV, c); return a.IV.Concat(c).Concat(mac).ToArray();
            }
        }
        static byte[] Odszyfruj(byte[] d, byte[] wiaz)
        {
            if (d.Length < 16 + 16 + 32) throw new CryptographicException("za krótkie");
            var iv = d.Take(16).ToArray(); var c = d.Skip(16).Take(d.Length - 48).ToArray(); var mac = d.Skip(d.Length - 32).ToArray();
            if (!Rowne(mac, Hm(kMac, wiaz, iv, c))) throw new CryptographicException("zły podpis");
            using (var a = Aes.Create()) { a.Key = kAes; a.IV = iv; using (var x = a.CreateDecryptor()) return x.TransformFinalBlock(c, 0, c.Length); }
        }

        // ile odczytów mam w każdej godzinie (90 dni)
        static Dictionary<string, int> Godziny(List<Dane.Odczyt> l) => l.GroupBy(x => x.Ts.ToString("yyyy-MM-ddTHH", CultureInfo.InvariantCulture)).ToDictionary(g => g.Key, g => g.Count());
        static List<Dane.Odczyt> Moje() => Dane.Historia(TimeSpan.FromDays(Dane.DniHistorii + 1));

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int len, StringBuilder name);
        static bool ZeSklepu() { try { int n = 0; return GetCurrentPackageFullName(ref n, null) != 15700; } catch (Exception) { return false; } }   // 15700 = APPMODEL_ERROR_NO_PACKAGE (zwykła instalacja)

        // --- serwer: odpowiada sparowanym komputerom ---
        internal static void Start()
        {
            if (ZeSklepu()) return;
            new Thread(() =>
            {
                TcpListener l = null;
                for (int proba = 0; l == null; proba++)
                    try { l = new TcpListener(IPAddress.Any, Port); l.Start(); }
                    catch (Exception ex) { l = null; if (proba == 0) Dane.Log("sieć: port " + Port + " zajęty – ponawiam co minutę (" + ex.Message + ")"); Thread.Sleep(60000); }
                while (true)
                    try { var c = l.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(_ => Obsluz(c)); }
                    catch (Exception ex) { Dane.Log("sieć: " + ex.Message); Thread.Sleep(1000); }
            }) { IsBackground = true, Name = "Glukoza sieć" }.Start();
            // pętla: cała sieć domowa minutę po starcie i co 30 min; znane komputery co 2 min i 3 s po każdej mojej zmianie
            new Thread(() =>
            {
                Thread.Sleep(60000); var szukano = DateTime.MinValue;
                while (true)
                {
                    try { bool cala = DateTime.Now - szukano > TimeSpan.FromMinutes(30); if (cala) szukano = DateTime.Now; Uzupelnij(cala); } catch (Exception ex) { Dane.Log("sieć: " + ex.Message); }
                    if (zmiana.WaitOne(TimeSpan.FromMinutes(2))) Thread.Sleep(3000);
                }
            }) { IsBackground = true, Name = "Glukoza uzupełnianie", Priority = ThreadPriority.BelowNormal }.Start();
        }

        static void Obsluz(TcpClient c)
        {
            using (c)
                try
                {
                    c.ReceiveTimeout = c.SendTimeout = 15000; var s = c.GetStream();
                    var h = Czytaj(s, 64); if (h.Length != 20 || Encoding.ASCII.GetString(h, 0, 4) != "VGM1" || !Klucz()) return;
                    var nc = h.Skip(4).ToArray(); var ns = new byte[16]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(ns);
                    Wyslij(s, ns.Concat(Hm(kAuth, B("S"), nc, ns)).ToArray());
                    var dow = Czytaj(s, 64); if (!Rowne(dow, Hm(kAuth, B("C"), nc, ns))) { Dane.Log("sieć: odrzucono " + c.Client.RemoteEndPoint + " (inny klucz)"); return; }
                    var wiaz = nc.Concat(ns).ToArray();
                    var jego = Encoding.UTF8.GetString(Odszyfruj(Czytaj(s), wiaz)).Split('\n').Select(x => x.Split(' ')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => int.Parse(x[1], CultureInfo.InvariantCulture));
                    var sb = new StringBuilder();
                    foreach (var g in Moje().GroupBy(x => x.Ts.ToString("yyyy-MM-ddTHH", CultureInfo.InvariantCulture)))
                        if (!jego.TryGetValue(g.Key, out var n) || g.Count() > n)
                            foreach (var o in g) sb.Append(o.Ts.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)).Append(' ').Append(o.Mg.ToString("0.#", CultureInfo.InvariantCulture)).Append('\n');
                    Wyslij(s, Szyfruj(B(sb.ToString()), wiaz.Concat(B("odp")).ToArray()));
                    // lustro: paczka drugiego komputera → scalam → odsyłam swoją (już scaloną); starsza wersja kończy rozmowę tutaj
                    byte[] jp; try { jp = Czytaj(s); } catch (IOException) { return; }
                    bool zm = Scal?.Invoke(Encoding.UTF8.GetString(Odszyfruj(jp, wiaz.Concat(B("dane-c")).ToArray()))) == true;
                    Wyslij(s, Szyfruj(B(Pakiet?.Invoke() ?? "{}"), wiaz.Concat(B("dane-s")).ToArray()));
                    if (zm) Dane.Log("sieć: lustro – zmiany od " + c.Client.RemoteEndPoint);
                }
                catch (Exception ex) { Dane.Log("sieć: rozmowa - " + ex.Message); }
        }

        // --- klient: pyta moje komputery o brakujące godziny (najpierw znane, potem cała sieć domowa /24) ---
        static void Uzupelnij(bool cala)
        {
            if (!Klucz()) return;
            if (!cala) { string[] zn; lock (Rozmowcy) zn = Rozmowcy.ToArray(); if (zn.Length == 0) return; Rozmowa(zn); return; }
            var moje = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses).Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && Prywatny(a.Address)).Select(a => a.Address).ToList();
            var kandydaci = new HashSet<string>(); lock (Rozmowcy) kandydaci.UnionWith(Rozmowcy);
            foreach (var a in moje) { var b = a.GetAddressBytes(); for (int i = 1; i < 255; i++) if (i != b[3]) kandydaci.Add(b[0] + "." + b[1] + "." + b[2] + "." + i); }
            var otwarte = new System.Collections.Concurrent.ConcurrentBag<string>();
            Parallel.ForEach(kandydaci, new ParallelOptions { MaxDegreeOfParallelism = 32 }, ip =>
            {
                try { using (var t = new TcpClient()) if (t.ConnectAsync(ip, Port).Wait(300) && t.Connected) otwarte.Add(ip); } catch (Exception) { }
            });
            Rozmowa(otwarte);
        }
        static void Rozmowa(IEnumerable<string> ips)
        {
            int razem = 0;
            foreach (var ip in ips)
                try { int n = Zapytaj(ip); lock (Rozmowcy) { if (n >= 0) Rozmowcy.Add(ip); else Rozmowcy.Remove(ip); } if (n > 0) { razem += n; Dane.Log("sieć: uzupełniono " + n + " odczytów z " + ip); } }
                catch (Exception ex) { lock (Rozmowcy) Rozmowcy.Remove(ip); Dane.Log("sieć: " + ip + " - " + ex.Message); }
            if (razem > 0) Uzupelniono?.Invoke();
        }
        static bool Prywatny(IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168); }

        static int Zapytaj(string ip)
        {
            using (var c = new TcpClient())
            {
                if (!c.ConnectAsync(ip, Port).Wait(3000)) return -1;
                c.ReceiveTimeout = c.SendTimeout = 30000; var s = c.GetStream();
                var nc = new byte[16]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(nc);
                Wyslij(s, B("VGM1").Concat(nc).ToArray());
                var o = Czytaj(s, 64); if (o.Length != 48) return -1;
                var ns = o.Take(16).ToArray(); if (!Rowne(o.Skip(16).ToArray(), Hm(kAuth, B("S"), nc, ns))) return -1;   // drugi komputer nie zna mojego klucza
                Wyslij(s, Hm(kAuth, B("C"), nc, ns));
                var wiaz = nc.Concat(ns).ToArray();
                var moje = Moje();
                Wyslij(s, Szyfruj(B(string.Join("\n", Godziny(moje).Select(x => x.Key + " " + x.Value))), wiaz));
                var odp = Encoding.UTF8.GetString(Odszyfruj(Czytaj(s), wiaz.Concat(B("odp")).ToArray()));
                var nowe = new List<Dane.Odczyt>(); var gr = DateTime.Now.AddDays(-Dane.DniHistorii);
                foreach (var w in odp.Split('\n'))
                {
                    var p = w.Split(' ');
                    if (p.Length == 2 && DateTime.TryParseExact(p[0], "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && t > gr && t <= DateTime.Now.AddMinutes(5)
                        && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var mg) && mg >= 20 && mg <= 600) nowe.Add(new Dane.Odczyt { Ts = t, Mg = mg });
                }
                int n = nowe.Count > 0 ? Dane.DopiszHistorie(nowe) : 0;
                // lustro: moja paczka → jego scalona; zmiany od niego scalam u siebie
                if (Pakiet != null)
                {
                    Wyslij(s, Szyfruj(B(Pakiet()), wiaz.Concat(B("dane-c")).ToArray()));
                    if (Scal(Encoding.UTF8.GetString(Odszyfruj(Czytaj(s), wiaz.Concat(B("dane-s")).ToArray())))) Dane.Log("sieć: lustro – zmiany z " + ip);
                }
                return n;
            }
        }
    }
}
