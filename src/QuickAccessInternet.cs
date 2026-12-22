using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Velivo
{
    // 🌍 Szybki Dostęp przez internet (właściciel 2026-12-22): telefon i laptop poza domem wymieniają go z komputerami w domu przez mój serwer (KomunikatorPilot.cs, tryb Q).
    // Jedno połączenie, obie strony: spis plików → tylko brakujące i nowsze (nie cała paczka jak w domu - oszczędza dane komórkowe). Wszystko zaszyfrowane kluczem z parowania.
    // Po stronie strony Szybkiego Dostępu bez zmian: kopia.json drugiej strony trafia jako z-sieci.json i strona ją scala.
    // 1 klient: nagłówek jak w sieci domowej (Type „qa-net”) + spis; 2 serwer: czego chce + paczka; 3 klient: paczka; 4 serwer: „ok”
    public partial class MainWindow
    {
        internal const int QaNetPaczka = 8 * 1024 * 1024;   // jedna wymiana najwyżej tyle w jedną stronę, reszta w następnej
        internal sealed class QaPlik { public string h { get; set; } public long r { get; set; } public long t { get; set; } }   // skrót, rozmiar, czas zmiany (ms)
        internal sealed class QaSpis { public string s { get; set; } public Dictionary<string, QaPlik> pliki { get; set; } }
        internal sealed class QaOdp { public string r { get; set; } public List<string> chce { get; set; } public bool wiecej { get; set; } public byte[] zip { get; set; } }

        static async Task QaNetWyslij(Stream s, byte[] klucz, string ad, byte[] dane, CancellationToken token)
        {
            var nonce = RandomNumberGenerator.GetBytes(12); var tag = new byte[16]; var c = new byte[dane.Length];
            using (var g = new AesGcm(klucz, 16)) g.Encrypt(nonce, dane, c, tag, Encoding.UTF8.GetBytes("velivo-qa-net|" + ad));
            int n = 28 + c.Length; var o = new byte[4 + n]; o[0] = (byte)(n >> 24); o[1] = (byte)(n >> 16); o[2] = (byte)(n >> 8); o[3] = (byte)n;
            nonce.CopyTo(o, 4); tag.CopyTo(o, 16); c.CopyTo(o, 32); await s.WriteAsync(o, 0, o.Length, token);
        }
        // null = rozłączone; zły klucz albo podmienione dane - wyjątek
        static async Task<byte[]> QaNetOdbierz(Stream s, byte[] klucz, string ad, CancellationToken token)
        {
            var l = new byte[4]; if (!await ReadExactAsync(s, l, 4, token)) return null;
            int n = (l[0] << 24) | (l[1] << 16) | (l[2] << 8) | l[3]; if (n < 28 || n > QuickAccessArchiveLimitBytes * 2) throw new InvalidDataException("Szybki Dostęp: zły rozmiar");
            var b = new byte[n]; if (!await ReadExactAsync(s, b, n, token)) return null;
            var d = new byte[n - 28]; using (var g = new AesGcm(klucz, 16)) g.Decrypt(b.AsSpan(0, 12), b.AsSpan(28), b.AsSpan(12, 16), d, Encoding.UTF8.GetBytes("velivo-qa-net|" + ad));
            return d;
        }

        static bool QaKopia(string rel) => rel.EndsWith("/kopia.json", StringComparison.OrdinalIgnoreCase);
        static string QaZSieci(string rel) => rel.Substring(0, rel.Length - "kopia.json".Length) + "z-sieci.json";

        internal static Dictionary<string, QaPlik> QaNetSpis(string folder)
        {
            var d = new Dictionary<string, QaPlik>(StringComparer.OrdinalIgnoreCase); if (!Directory.Exists(folder)) return d;
            foreach (var f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0) continue;
                var rel = Path.GetRelativePath(folder, f).Replace('\\', '/'); if (!rel.StartsWith("dane/", StringComparison.OrdinalIgnoreCase) || !IsSafeQuickAccessArchivePath(rel) || rel.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                using (var s = OpenShared(f)) d[rel] = new QaPlik { h = Convert.ToHexString(SHA256.HashData(s)).Substring(0, 32), r = s.Length, t = new DateTimeOffset(File.GetLastWriteTimeUtc(f)).ToUnixTimeMilliseconds() };
            }
            return d;
        }

        // co „od” ma dać „do”: kopia.json - gdy druga strona nie ma jej jeszcze jako z-sieci.json; ikony i miniatury - brakujące albo nowsze
        internal static List<string> QaNetBrakuje(Dictionary<string, QaPlik> od, Dictionary<string, QaPlik> doKogo, out bool wiecej)
        {
            var l = new List<string>(); long suma = 0; wiecej = false;
            foreach (var x in od.Where(x => !x.Key.EndsWith("/z-sieci.json", StringComparison.OrdinalIgnoreCase)).OrderBy(x => QaKopia(x.Key) ? 0 : 1).ThenBy(x => x.Value.r))
            {
                bool ma = doKogo.TryGetValue(QaKopia(x.Key) ? QaZSieci(x.Key) : x.Key, out var y);
                if (ma && (y.h == x.Value.h || !QaKopia(x.Key) && y.t >= x.Value.t)) continue;
                if (l.Count > 0 && suma + x.Value.r > QaNetPaczka) { wiecej = true; break; }
                suma += x.Value.r; l.Add(x.Key);
            }
            return l;
        }

        internal static byte[] QaNetZip(string folder, IEnumerable<string> pliki)
        {
            using var o = new MemoryStream();
            using (var a = new ZipArchive(o, ZipArchiveMode.Create, true))
                foreach (var rel in pliki)
                {
                    if (!IsSafeQuickAccessArchivePath(rel) || !rel.StartsWith("dane/", StringComparison.OrdinalIgnoreCase)) continue;
                    var f = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar)); if (!File.Exists(f)) continue;
                    using var z = OpenShared(f); using var d = a.CreateEntry(rel, CompressionLevel.Optimal).Open(); z.CopyTo(d);
                }
            return o.ToArray();
        }

        // komputer w domu: jedna wymiana; zwraca, czy coś przyszło
        internal static async Task<bool> QaNetSerwer(Stream s, string id, long czas, byte[] klucz, string folder, Action<byte[]> przyjmij, CancellationToken token)
        {
            var b = await QaNetOdbierz(s, klucz, "1|" + id + "|" + czas, token); if (b == null) return false;
            var on = JsonSerializer.Deserialize<QaSpis>(b); if (on?.pliki == null || string.IsNullOrEmpty(on.s)) return false;
            var jego = new Dictionary<string, QaPlik>(on.pliki, StringComparer.OrdinalIgnoreCase); var moje = QaNetSpis(folder);
            var odp = new QaOdp { r = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), chce = QaNetBrakuje(jego, moje, out var w1), zip = QaNetZip(folder, QaNetBrakuje(moje, jego, out var w2)), wiecej = w1 || w2 };
            await QaNetWyslij(s, klucz, "2|" + on.s, JsonSerializer.SerializeToUtf8Bytes(odp), token);
            var zip = await QaNetOdbierz(s, klucz, "3|" + on.s + odp.r, token); if (zip == null) return false;   // „r” z tego połączenia - nagranego nie da się powtórzyć
            if (odp.chce.Count > 0) przyjmij(zip);
            await QaNetWyslij(s, klucz, "4|" + on.s + odp.r, Encoding.ASCII.GetBytes("ok"), token);
            return odp.chce.Count > 0;
        }

        // poza domem: wymiana z jednym komputerem; null = nie udało się (starsza wersja, wyłączony), inaczej (czy przyszła kopia, czy jest więcej)
        internal static async Task<(bool Nowe, bool Wiecej)?> QaNetKlient(Stream s, object naglowek, string id, long czas, byte[] klucz, string folder, Action<byte[]> przyjmij, CancellationToken token)
        {
            var h = JsonSerializer.SerializeToUtf8Bytes(naglowek); await s.WriteAsync(BitConverter.GetBytes(h.Length), 0, 4, token); await s.WriteAsync(h, 0, h.Length, token);
            var los = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            await QaNetWyslij(s, klucz, "1|" + id + "|" + czas, JsonSerializer.SerializeToUtf8Bytes(new QaSpis { s = los, pliki = QaNetSpis(folder) }), token);
            var b = await QaNetOdbierz(s, klucz, "2|" + los, token); if (b == null) return null;
            var o = JsonSerializer.Deserialize<QaOdp>(b); if (o?.chce == null || o.zip == null) return null;
            await QaNetWyslij(s, klucz, "3|" + los + o.r, QaNetZip(folder, o.chce), token);
            if (await QaNetOdbierz(s, klucz, "4|" + los + o.r, token) == null) return null;
            bool nowe; using (var z = new ZipArchive(new MemoryStream(o.zip), ZipArchiveMode.Read)) nowe = z.Entries.Count > 0;
            if (nowe) przyjmij(o.zip);
            return (nowe, o.wiecej);
        }

        // telefon i komputery w domu dostają je same, zaszyfrowane, najwyżej co 10 minut (starsza wersja pomija ten pakiet)
        readonly Dictionary<string, DateTime> _serweryWyslane = new Dictionary<string, DateTime>();
        void LanSerweryWyslij(string id, IPEndPoint ep, bool telefon)
        {
            if (_lanTx == null || _lanEncryptionKey == null || (telefon && ep.Port != LanPort) || (_serweryWyslane.TryGetValue(id, out var t) && DateTime.UtcNow - t < TimeSpan.FromMinutes(10))) return;
            var l = SerweryDomu(); if (l.Count == 0) return; _serweryWyslane[id] = DateTime.UtcNow;
            try
            {
                var pkt = new LanStatePacket { t = "dom", id = _lanId, device = _lanDeviceName, profile = SelectedProfileName, ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), hash = "" };
                EncryptLanBlob(pkt, JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["to"] = id, ["dom"] = l, ["port"] = VelivoWspolne.SerwerPort() })); var b = JsonSerializer.SerializeToUtf8Bytes(pkt); _lanTx.Send(b, b.Length, new IPEndPoint(ep.Address, LanPort));
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        void LanSerweryPrzyjmij(LanStatePacket pkt, IPEndPoint ep)
        {
            var o = DecryptLanBlob<Dictionary<string, JsonElement>>(pkt); if (o == null || !o.TryGetValue("to", out var t) || t.GetString() != _lanId || !o.TryGetValue("dom", out var d)) return;
            var l = d.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => System.Text.RegularExpressions.Regex.IsMatch(x, @"^[A-Za-z0-9.-]+:\d{2,5}$")).Concat((VelivoWspolne.Get("DomSerwery") ?? "").Split(' ')).Where(x => x.Length > 0).Distinct().Take(6);
            VelivoWspolne.Put("DomSerwery", string.Join(" ", l));
            if (ep != null && o.TryGetValue("port", out var p) && p.TryGetInt32(out var port) && port > 0)   // ten komputer jest serwerem: jego adres w sieci domowej = po czym poznaję, że jestem w domu
                VelivoWspolne.Put("DomLan", string.Join(" ", new[] { ep.Address + ":" + port }.Concat((VelivoWspolne.Get("DomLan") ?? "").Split(' ')).Where(x => x.Length > 0).Distinct().Take(2)));
        }

        // 🔖 zakładki, hasła i ustawienia tą samą drogą (Type „stan-net”): osobna Przeglądarka nie ma kontaktów Komunikatora, więc stan przez jego serwer do niej nie szedł.
        // 1 klient: odcisk swojego stanu; 2 serwer: pusto = to samo, inaczej jego stan; 3 klient (komputer): stan po połączeniu. Pakiet i łączenie te same co w sieci domowej.
        async Task<(byte[] Pakiet, string Odcisk)> StanNet()
        {
            (byte[], string) r = (null, ""); await Dispatcher.InvokeAsync(() => { var p = LanBroadcastState(true, false); if (p != null) r = (JsonSerializer.SerializeToUtf8Bytes(p), p.hash); }); return r;
        }
        async Task StanNetSerwer(Stream s, string id, long czas, byte[] klucz, CancellationToken token)
        {
            var b = await QaNetOdbierz(s, klucz, "s1|" + id + "|" + czas, token); if (b == null) return;
            var q = Encoding.UTF8.GetString(b).Split('|'); if (q.Length != 2) return;   // odcisk | losowe
            var m = await StanNet(); await QaNetWyslij(s, klucz, "s2|" + q[1], m.Pakiet == null || q[0] == m.Odcisk ? new byte[0] : m.Pakiet, token);
            var jego = await QaNetOdbierz(s, klucz, "s3|" + q[1], token); if (jego != null && jego.Length > 0) await HandleLanPacketAsync(jego, null, true);
        }
        async Task StanNetKlient(Stream s, object naglowek, string id, long czas, byte[] klucz, CancellationToken token)
        {
            var h = JsonSerializer.SerializeToUtf8Bytes(naglowek); await s.WriteAsync(BitConverter.GetBytes(h.Length), 0, 4, token); await s.WriteAsync(h, 0, h.Length, token);
            var los = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)); var m = await StanNet(); if (m.Pakiet == null) return;
            await QaNetWyslij(s, klucz, "s1|" + id + "|" + czas, Encoding.UTF8.GetBytes(m.Odcisk + "|" + los), token);
            var jego = await QaNetOdbierz(s, klucz, "s2|" + los, token); if (jego == null || jego.Length == 0) return;
            await HandleLanPacketAsync(jego, null, true);
            await QaNetWyslij(s, klucz, "s3|" + los, (await StanNet()).Pakiet ?? new byte[0], token); await s.ReadAsync(new byte[1], 0, 1, token);   // koniec po drugiej stronie - dopiero wtedy rozłączam
        }

        int _qaNetOdbiory;
        async Task QaNetPrzyjmij(NetworkStream s, QuickAccessLanHeader h, CancellationToken token)
        {
            if (!Guid.TryParseExact(h.Id, "N", out _) || h.Id == _lanId || Math.Abs(h.Timestamp - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) > 300000) return;
            byte[] klucz = null; await Dispatcher.InvokeAsync(() => { if (string.Equals(h.Profile ?? "", SelectedProfileName, StringComparison.OrdinalIgnoreCase)) klucz = (byte[])_lanEncryptionKey?.Clone(); });
            if (klucz == null) return;
            if (Interlocked.Increment(ref _qaNetOdbiory) > 3) { Interlocked.Decrement(ref _qaNetOdbiory); return; }
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(token); cts.CancelAfter(TimeSpan.FromMinutes(5));
            try { if (h.Type == "stan-net") await StanNetSerwer(s, h.Id, h.Timestamp, klucz, cts.Token); else if (await QaNetSerwer(s, h.Id, h.Timestamp, klucz, QuickAccessDataDir, ImportQuickAccessArchive, cts.Token)) await Dispatcher.InvokeAsync(() => LanLog(L.T("🌍 Szybki Dostęp przez internet: przyjęto zmiany z ") + h.Device + ".")); }
            catch (CryptographicException) { }   // nie od sparowanego urządzenia
            finally { Interlocked.Decrement(ref _qaNetOdbiory); CryptographicOperations.ZeroMemory(klucz); }
        }

        // 💻 laptop poza domem: żaden mój komputer nie odzywa się w sieci lokalnej, a serwer w domu jest znany - po zmianie i co 10 minut
        DateTime _qaNetAt; bool _qaNetTrwa, _qaNetZmiana, _qaNetBladLog;
        void QaNetSprawdz()
        {
            if (_qaNetTrwa || _lanEncryptionKey == null || _komRelayListener != null || DateTime.UtcNow - _lanStartedUtc < TimeSpan.FromSeconds(60)) return;
            if (DateTime.UtcNow - _qaNetAt < (_qaNetZmiana ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(10))) return;
            if (_lanPeers.Values.Any(p => DateTime.UtcNow - p.LanUtc < TimeSpan.FromSeconds(60))) return;   // w domu - zwykła synchronizacja
            var serwery = SerweryDomu(); if (serwery.Count == 0) return;
            _qaNetAt = DateTime.UtcNow; _qaNetZmiana = false; _qaNetTrwa = true;
            var klucz = (byte[])_lanEncryptionKey.Clone(); var tvd = Convert.FromBase64String(TvDomKluczZ(_settings.LanSyncKey)); var id = _lanId; var device = _lanDeviceName; var profil = SelectedProfileName; var token = _lanCts?.Token ?? CancellationToken.None;
            _ = Task.Run(async () =>
            {
                int ile = 0; bool polaczony = false;
                try
                {
                    foreach (var srv in serwery)
                    {
                        var lista = await QaNetLista(srv, tvd, token); if (lista == null) continue;
                        polaczony = true;
                        foreach (var k in lista.Where(x => x.Id != id))
                        {
                            try
                            {
                                using var cs = CancellationTokenSource.CreateLinkedTokenSource(token); cs.CancelAfter(TimeSpan.FromMinutes(2));
                                using var c = await PilotPolacz(srv, tvd, 'Q', k.Adres, cs.Token); long t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                                if (c != null) await StanNetKlient(c.GetStream(), new QuickAccessLanHeader { Type = "stan-net", Id = id, Device = device, Profile = profil, Timestamp = t }, id, t, klucz, cs.Token);
                            }
                            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is OperationCanceledException || ex is CryptographicException) { }
                            for (int i = 0; i < 6; i++)
                            {
                                (bool Nowe, bool Wiecej)? r = null;
                                try
                                {
                                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(token); cts.CancelAfter(TimeSpan.FromMinutes(5));
                                    using var c = await PilotPolacz(srv, tvd, 'Q', k.Adres, cts.Token); if (c == null) break;
                                    long t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                                    r = await QaNetKlient(c.GetStream(), new QuickAccessLanHeader { Type = "qa-net", Id = id, Device = device, Profile = profil, Timestamp = t }, id, t, klucz, QuickAccessDataDir, ImportQuickAccessArchive, cts.Token);
                                }
                                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is OperationCanceledException || ex is CryptographicException) { }
                                if (r == null) break;
                                if (i == 0) ile++;
                                if (r.Value.Nowe) await Task.Delay(6000, token);   // strona scala z-sieci.json co 5 s - zanim następny komputer ją podmieni
                                if (!r.Value.Wiecej) break;
                            }
                        }
                        break;   // jeden działający serwer widzi wszystkie komputery w domu
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { App.LogError(ex); }
                finally
                {
                    CryptographicOperations.ZeroMemory(klucz);
                    _ = Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _qaNetTrwa = false;
                        if (ile > 0) { _qaNetBladLog = false; LanLog(L.T("🌍 Szybki Dostęp przez internet: wymieniono z komputerami w domu: ") + ile + "."); }
                        else if (!_qaNetBladLog) { _qaNetBladLog = true; LanLog(polaczony ? L.T("🌍 Szybki Dostęp przez internet: komputery w domu są wyłączone albo wymagają nowej wersji Velivo.") : L.T("🌍 Szybki Dostęp przez internet: serwer Velivo w domu nie odpowiada albo wymaga nowej wersji.")); }
                    }));
                }
            });
        }
    }
}
