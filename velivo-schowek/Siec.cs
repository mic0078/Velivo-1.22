using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoSchowek
{
    // 🔐 sieć Velivo Schowek: tylko moje urządzenia - klucz grupy z parowania sieci domowej Velivo (lan-sync-key.dpapi, ten sam co synchronizacja),
    // z niego własne klucze (PBKDF2, inna sól niż synchronizacja): AES-256-CBC + HMAC-SHA256 (najpierw szyfrowanie, potem podpis). Obcy nie odczyta i nie podrobi.
    // UDP 41914: „jestem” co 15 s (rozgłoszenie + znane adresy), TCP 41914: spisy folderów, pliki kawałkami po 1 MB, schowek.
    static class Siec
    {
        internal const int Port = 41914;
        internal const int Wersja = 2;   // protokół: 2 = klucze jednorazowe (rdzeń); starsza wersja nie połączy się - pokazujemy to wprost, nie w dzienniku
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        static byte[] kEnc, kMac; static string kZrodlo;
        internal static bool MaKlucz => kEnc != null;
        internal static bool ZVelivo;   // klucz z parowania Velivo (false - z parowania w Velivo Schowek)
        internal static string KluczGrupy => kZrodlo;
        internal static byte[] MacGrupy => kMac;   // potwierdzenie uzgodnienia kluczy sesji (rdzeń Velivo)
        internal static readonly byte[] WlasnyEntropia = Encoding.UTF8.GetBytes("Velivo.Schowek.Klucz.v1");
        static void Ustaw(string key)
        {
            using (var p = new Rfc2898DeriveBytes(key, Encoding.UTF8.GetBytes("Velivo Schowek v1"), 100000, HashAlgorithmName.SHA256))
            { var m = p.GetBytes(64); var e = new byte[32]; var a = new byte[32]; Buffer.BlockCopy(m, 0, e, 0, 32); Buffer.BlockCopy(m, 32, a, 0, 32); kEnc = e; kMac = a; }
            kZrodlo = key;
        }
        internal static void ZapiszWlasny(string key)
        {
            Directory.CreateDirectory(Log.Dir);
            File.WriteAllBytes(Path.Combine(Log.Dir, "klucz.dpapi"), ProtectedData.Protect(Encoding.UTF8.GetBytes(key), WlasnyEntropia, DataProtectionScope.CurrentUser));
            WczytajKlucz();
        }

        // klucz grupy z danych Velivo (folder danych ze spisu, domyślny i dawne miejsca)
        internal static void WczytajKlucz()
        {
            try
            {
                // 🔗 najpierw klucz z parowania w Velivo Schowek (wybór właściciela na tym komputerze - także gdy Velivo jest, ale niesparowane), potem klucz Velivo
                var own = Path.Combine(Log.Dir, "klucz.dpapi");
                if (File.Exists(own)) { var key = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(own), WlasnyEntropia, DataProtectionScope.CurrentUser)).Trim(); if (Encoding.UTF8.GetByteCount(key) >= 24) { if (key != kZrodlo) Ustaw(key); return; } }
                var kand = new List<string>();
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Velivo")) if (k?.GetValue("Dane") is string d) kand.Add(d); } catch (Exception) { }
                var la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); var ra = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                kand.Add(Path.Combine(la, "Velivo", "Dane")); kand.Add(Path.Combine(la, "Velivo")); kand.Add(Path.Combine(ra, "Velivo"));
                foreach (var d in kand)
                {
                    var f = Path.Combine(d, "lan-sync-key.dpapi"); if (!File.Exists(f)) continue;
                    var key = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(f), Encoding.UTF8.GetBytes("Velivo.LanSyncKey.v1"), DataProtectionScope.CurrentUser)).Trim();
                    if (Encoding.UTF8.GetByteCount(key) < 24) continue;
                    if (key != kZrodlo) Ustaw(key);
                    ZVelivo = true; return;
                }
                kEnc = kMac = null; kZrodlo = null;
            }
            catch (Exception ex) { Log.Pisz("klucz: " + ex.Message); }
        }

        internal static byte[] Szyfruj(byte[] plain)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = kEnc; aes.GenerateIV(); aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                byte[] c; using (var t = aes.CreateEncryptor()) c = t.TransformFinalBlock(plain, 0, plain.Length);
                var o = new byte[16 + c.Length + 32]; Buffer.BlockCopy(aes.IV, 0, o, 0, 16); Buffer.BlockCopy(c, 0, o, 16, c.Length);
                using (var h = new HMACSHA256(kMac)) Buffer.BlockCopy(h.ComputeHash(o, 0, 16 + c.Length), 0, o, 16 + c.Length, 32);
                return o;
            }
        }
        // null = nie od mojego urządzenia (zły klucz albo zmieniony w drodze)
        internal static byte[] Odszyfruj(byte[] o, int n)
        {
            if (kEnc == null || n < 16 + 16 + 32) return null;
            byte[] mac; using (var h = new HMACSHA256(kMac)) mac = h.ComputeHash(o, 0, n - 32);
            int r = 0; for (int i = 0; i < 32; i++) r |= mac[i] ^ o[n - 32 + i]; if (r != 0) return null;
            using (var aes = Aes.Create())
            {
                aes.Key = kEnc; var iv = new byte[16]; Buffer.BlockCopy(o, 0, iv, 0, 16); aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                using (var t = aes.CreateDecryptor()) return t.TransformFinalBlock(o, 16, n - 16 - 32);
            }
        }
        internal static byte[] Gzip(byte[] b) { using (var ms = new MemoryStream()) { using (var g = new GZipStream(ms, CompressionLevel.Fastest)) g.Write(b, 0, b.Length); return ms.ToArray(); } }
        internal static byte[] Ungzip(byte[] b) { using (var i = new GZipStream(new MemoryStream(b), CompressionMode.Decompress)) using (var o = new MemoryStream()) { i.CopyTo(o); return o.ToArray(); } }

        // ramka TCP: długość (4 B) + zaszyfrowana treść
        internal static void Wyslij(Stream s, byte[] plain) { var k = Velivo.Rdzen.Sesja.Dla(s); var e = k != null ? Velivo.Rdzen.Sesja.Szyfruj(k, plain) : Szyfruj(plain); var l = BitConverter.GetBytes(e.Length); s.Write(l, 0, 4); s.Write(e, 0, e.Length); s.Flush(); }
        internal static void WyslijJson(Stream s, object o) => Wyslij(s, Gzip(Encoding.UTF8.GetBytes(Json.Serialize(o))));
        internal static byte[] Odbierz(Stream s, int max = 80 << 20)
        {
            var l = Czytaj(s, 4); int n = BitConverter.ToInt32(l, 0); if (n <= 0 || n > max) throw new IOException("zła ramka");
            var b = Czytaj(s, n); var k = Velivo.Rdzen.Sesja.Dla(s); return (k != null ? Velivo.Rdzen.Sesja.Odszyfruj(k, b, n) : Odszyfruj(b, n)) ?? throw new IOException("nie od mojego urządzenia");
        }
        internal static Dictionary<string, object> OdbierzJson(Stream s, int max = 80 << 20) => Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(Ungzip(Odbierz(s, max))));
        static byte[] Czytaj(Stream s, int n) { var b = new byte[n]; int o = 0; while (o < n) { int r = s.Read(b, o, n - o); if (r <= 0) throw new EndOfStreamException(); o += r; } return b; }

        // ---------- urządzenia ----------
        internal sealed class Urz
        {
            public string Id, Nazwa; public IPAddress Ip; public DateTime Widziany, Lan; public List<Dictionary<string, object>> Foldery = new List<Dictionary<string, object>>();
            public List<string> Adresy = new List<string>(); public volatile string EpZew, Przez; public volatile bool Zdalny; public int ZwrotneWolne; public int W = Wersja;   // W: wersja protokołu tamtego komputera   // Przez: id mojego komputera w jego domu, który przekazuje (tunel)   // 🌍 poza domem: adresy z internetu, działający adres, połączenia zwrotne
            public readonly ConcurrentQueue<Tuple<TcpClient, DateTime>> Zwrotne = new ConcurrentQueue<Tuple<TcpClient, DateTime>>();
            public bool PrzezInternet => (DateTime.UtcNow - Lan).TotalSeconds >= 50 && Zdalny;
        }
        internal static readonly ConcurrentDictionary<string, Urz> Urzadzenia = new ConcurrentDictionary<string, Urz>();
        internal static IEnumerable<Urz> WSieci => Urzadzenia.Values.Where(u => (DateTime.UtcNow - u.Widziany).TotalSeconds < 50 && u.W >= Wersja);
        internal static IEnumerable<Urz> Stare => Urzadzenia.Values.Where(u => (DateTime.UtcNow - u.Widziany).TotalSeconds < 50 && u.W < Wersja);   // włączone, ale ze starszym Schowkiem - do aktualizacji
        internal static string MojeId, MojaNazwa = Environment.MachineName;
        internal static Action<string, string> PoZmianie;   // (id urządzenia, id folderu) - inny komputer coś zmienił
        static UdpClient udp;

        internal static void Start(Func<List<Dictionary<string, object>>> moje, Action<TcpClient> obsluz)
        {
            try { udp = new UdpClient(new IPEndPoint(IPAddress.Any, Port)) { EnableBroadcast = true }; udp.Client.IOControl(-1744830452, new byte[4], null); } catch (Exception ex) { Log.Pisz("UDP: " + ex.Message); }
            if (udp != null) new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        IPEndPoint ep = null; var b = udp.Receive(ref ep);
                        if (b.Length > 4 && b[0] == 'V' && b[1] == 'S' && b[2] == 'P' && b[3] == '1') { Parowanie.Pakiet(b, ep); continue; }   // 🔗 parowanie (bez klucza grupy)
                        var p = Odszyfruj(b, b.Length); if (p == null) continue;
                        var m = Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(Ungzip(p)));
                        var id = m["id"] as string; if (id == null || id == MojeId) continue;
                        if (Math.Abs(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond - Convert.ToInt64(m["ts"])) > 600) continue;   // stary pakiet (powtórka) - pomijam
                        var u = Urzadzenia.GetOrAdd(id, _ => new Urz { Id = id });
                        u.Nazwa = m["n"] as string ?? "?"; u.Ip = ep.Address; u.Widziany = u.Lan = DateTime.UtcNow; u.Zdalny = false; u.EpZew = null; u.Przez = null; u.W = m.TryGetValue("w", out var wv) && wv != null ? Convert.ToInt32(wv) : 1; Internet.Adresy(u, m);
                        if (m.TryGetValue("f", out var f) && f is System.Collections.ArrayList al) Foldery.OdUrzadzenia(u, al);
                        if (m["t"] as string == "zmiana") PoZmianie?.Invoke(id, m["fid"] as string);
                    }
                    catch (SocketException) { Thread.Sleep(200); }
                    catch (Exception) { }
                }
            }) { IsBackground = true, Name = "Schowek UDP" }.Start();
            var tl = new TcpListener(IPAddress.Any, Port);
            try { tl.Start(); new Thread(() => { while (true) { try { var c = tl.AcceptTcpClient(); new Thread(() => obsluz(c)) { IsBackground = true }.Start(); } catch (Exception) { Thread.Sleep(500); } } }) { IsBackground = true, Name = "Schowek TCP" }.Start(); }
            catch (Exception ex) { Log.Pisz("TCP: " + ex.Message); }
            // „jestem” co 15 s: rozgłoszenie i znane adresy (rozgłoszenia bywają blokowane w Wi-Fi); co 10 min cała sieć /24
            new Thread(() =>
            {
                int n = 0;
                while (true)
                {
                    try { ZVelivo = false; WczytajKlucz(); if (MaKlucz) Ogloszenie("jestem", null, moje(), n % 40 == 0); } catch (Exception) { }
                    n++; Thread.Sleep(15000);
                }
            }) { IsBackground = true, Name = "Schowek jestem" }.Start();
        }
        internal static void Ogloszenie(string t, string fid, List<Dictionary<string, object>> foldery, bool caleSiec = false)
        {
            if (udp == null || !MaKlucz) return;
            var b = Szyfruj(Gzip(Encoding.UTF8.GetBytes(Json.Serialize(new Dictionary<string, object> { ["t"] = t, ["id"] = MojeId, ["n"] = MojaNazwa, ["ts"] = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond, ["f"] = foldery, ["fid"] = fid, ["wan"] = Internet.MojeAdresy(), ["dom"] = Internet.Dom, ["w"] = Wersja }))));
            var cele = new HashSet<IPAddress> { IPAddress.Broadcast };
            foreach (var u in Urzadzenia.Values) if (u.Ip != null) cele.Add(u.Ip);
            if (caleSiec)
                foreach (var ip in MojeIp()) { var a = ip.GetAddressBytes(); for (int i = 1; i < 255; i++) { var c = (byte[])a.Clone(); c[3] = (byte)i; if (i != a[3]) cele.Add(new IPAddress(c)); } }
            foreach (var c in cele) try { udp.Send(b, b.Length, new IPEndPoint(c, Port)); } catch (Exception) { }
        }
        // pakiet parowania: jawny (znacznik VSP1), wysyłany rozgłoszeniem i wprost
        internal static void WyslijJawny(byte[] b, IPAddress cel = null)
        {
            if (udp == null) return;
            var cele = new HashSet<IPAddress>(); if (cel != null) cele.Add(cel); else { cele.Add(IPAddress.Broadcast); foreach (var ip in MojeIp()) { var a = ip.GetAddressBytes(); a[3] = 255; cele.Add(new IPAddress(a)); } }
            foreach (var c in cele) try { udp.Send(b, b.Length, new IPEndPoint(c, Port)); } catch (Exception) { }
        }
        static IEnumerable<IPAddress> MojeIp()
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                foreach (var a in ni.GetIPProperties().UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && a.IPv4Mask?.ToString() == "255.255.255.0") yield return a.Address;
            }
        }

        // połączenie z urządzeniem: zapytanie (JSON) i strumień do odpowiedzi
        internal static TcpClient Polacz(Urz u)
        {
            if (u.PrzezInternet || u.Ip == null)
            {   // 🌍 poza domem: wprost na adres z internetu, a gdy go nie ma albo nie odpowiada - połączenie zwrotne od tamtego komputera
                return Internet.DoZdalnego(u) ?? Internet.WezZwrotne(u);
            }
            var c = new TcpClient { NoDelay = true, ReceiveTimeout = 30000, SendTimeout = 30000 };
            var ar = c.BeginConnect(u.Ip, Port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(4000)) { c.Close(); throw new IOException(u.Nazwa + " nie odpowiada"); }
            c.EndConnect(ar);
            try { Velivo.Rdzen.Sesja.Klient(c.GetStream(), kMac); } catch (Exception) { c.Close(); throw; }   // 🔐 klucze jednorazowe tego połączenia
            return c;
        }
        internal static Dictionary<string, object> Zapytanie(string t, Dictionary<string, object> d = null)
        {
            var m = d ?? new Dictionary<string, object>(); m["t"] = t; m["id"] = MojeId; m["n"] = MojaNazwa; m["ts"] = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond; return m;
        }
        internal static bool Swiezy(Dictionary<string, object> m) => m.TryGetValue("ts", out var ts) && Math.Abs(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond - Convert.ToInt64(ts)) <= 600;
    }

    static class Log
    {
        internal static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Schowek");
        static readonly object zamek = new object();
        internal static void Pisz(string t)
        {
            lock (zamek) try
            {
                Directory.CreateDirectory(Dir); var f = Path.Combine(Dir, "dziennik.log");
                if (File.Exists(f) && new FileInfo(f).Length > 2 << 20) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + t + Environment.NewLine);
            }
            catch (Exception) { }
        }
    }
}
