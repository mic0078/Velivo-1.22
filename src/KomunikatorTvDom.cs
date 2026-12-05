using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Velivo
{
    // 🏠 telewizja przez mój dom: poza domem (szpital, dane komórkowe) kanały, listy i program TV z laptopa i telefonu idą przez mój serwer Velivo w domu
    // (ten sam port co komunikator) - dostawca widzi zawsze adres domu. Dostęp tylko z kluczem z parowania Velivo (podpis z czasem ważności w ścieżce).
    public partial class MainWindow
    {
        // klucz z parowania (wspólny dla moich komputerów i telefonów) - zapisany we wspólnej pamięci, żeby serwer działał też w samym Komunikatorze
        static byte[] TvDomKlucz() { try { var v = VelivoWspolne.Get("TvDomKlucz"); var b = v == null ? null : Convert.FromBase64String(v); return b?.Length == 32 ? b : null; } catch (Exception) { return null; } }
        internal static string TvDomKluczZ(string lanKey) => string.IsNullOrWhiteSpace(lanKey) ? null : Convert.ToBase64String(new HMACSHA256(Encoding.UTF8.GetBytes(lanKey.Trim())).ComputeHash(Encoding.UTF8.GetBytes("velivo-tv-dom")));
        internal static string TvDomPodpis(byte[] k, long exp) => Convert.ToHexString(new HMACSHA256(k).ComputeHash(Encoding.UTF8.GetBytes(exp.ToString()))).Substring(0, 32).ToLowerInvariant();

        static readonly HttpClient TvDomHttp = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = Timeout.InfiniteTimeSpan };
        static readonly Regex TvDomAbs = new Regex(@"https?://[^\s""'<>]+", RegexOptions.Compiled);
        static DateTime _tvDomLog;

        // GET /tvd/<ważność>/<podpis>/<http|https>/<serwer>/<ścieżka> → pobranie z adresu domu i oddanie; listy odcinków (m3u8/mpd) z adresami przez ten sam serwer
        static async Task KomTvDomServe(TcpClient cl, CancellationToken token)
        {
            using (cl)
            {
                var s = cl.GetStream(); s.ReadTimeout = 15000;
                var buf = new byte[8192]; int n = 0;
                while (n < buf.Length) { int r = await s.ReadAsync(buf, n, buf.Length - n, token); if (r <= 0) return; n += r; if (Encoding.ASCII.GetString(buf, 0, n).Contains("\r\n\r\n")) break; }
                var head = Encoding.ASCII.GetString(buf, 0, n); var lines = head.Split("\r\n");
                async Task Odp(int code, string txt) { var b = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " " + txt + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"); await s.WriteAsync(b, 0, b.Length, token); }
                var m = Regex.Match(lines[0], @"^GET (/tvd/(\d+)/([0-9a-f]{32}))/(https?)/([^/ ]+)(/[^ ]*)? HTTP");
                var k = TvDomKlucz();
                if (!m.Success || k == null) { await Odp(404, "Not Found"); return; }
                long exp = long.Parse(m.Groups[2].Value);
                if (exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds() || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(TvDomPodpis(k, exp)), Encoding.ASCII.GetBytes(m.Groups[3].Value))) { await Odp(403, "Forbidden"); return; }
                var url = m.Groups[4].Value + "://" + m.Groups[5].Value + (m.Groups[6].Success ? m.Groups[6].Value : "/");
                string host = lines.FirstOrDefault(l => l.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))?.Substring(5).Trim() ?? "";
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    foreach (var l in lines.Skip(1))
                    {
                        var i = l.IndexOf(':'); if (i <= 0) continue; var hn = l.Substring(0, i);
                        if (hn.Equals("User-Agent", StringComparison.OrdinalIgnoreCase) || hn.Equals("Referer", StringComparison.OrdinalIgnoreCase) || hn.Equals("Range", StringComparison.OrdinalIgnoreCase) || hn.Equals("Origin", StringComparison.OrdinalIgnoreCase) || hn.Equals("Cookie", StringComparison.OrdinalIgnoreCase))
                            req.Headers.TryAddWithoutValidation(hn, l.Substring(i + 1).Trim());
                    }
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(token); cts.CancelAfter(TimeSpan.FromSeconds(30));
                    using var r = await TvDomHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                    var typ = r.Content.Headers.ContentType?.MediaType ?? "";
                    var sb = new StringBuilder("HTTP/1.1 " + (int)r.StatusCode + " " + r.ReasonPhrase + "\r\nConnection: close\r\n");
                    if (typ.Length > 0) sb.Append("Content-Type: " + typ + "\r\n");
                    if (typ.Contains("mpegurl") || typ.Contains("dash+xml") || url.Contains(".m3u8") || url.Contains(".mpd"))
                    {
                        var pre = "http://" + host + m.Groups[1].Value + "/";   // adresy pełne też przez dom (względne działają same - ścieżka zachowana)
                        var t = TvDomAbs.Replace(await r.Content.ReadAsStringAsync(token), x => { var u = new Uri(x.Value); return pre + u.Scheme + "/" + u.Authority + u.PathAndQuery; });
                        var b = Encoding.UTF8.GetBytes(t); sb.Append("Content-Length: " + b.Length + "\r\n\r\n");
                        var h = Encoding.ASCII.GetBytes(sb.ToString()); await s.WriteAsync(h, 0, h.Length, token); await s.WriteAsync(b, 0, b.Length, token);
                    }
                    else
                    {
                        if (r.Content.Headers.ContentLength is long len) sb.Append("Content-Length: " + len + "\r\n");
                        if (r.Content.Headers.ContentRange != null) sb.Append("Content-Range: " + r.Content.Headers.ContentRange + "\r\n");
                        sb.Append("\r\n"); var h = Encoding.ASCII.GetBytes(sb.ToString()); await s.WriteAsync(h, 0, h.Length, token);
                        s.WriteTimeout = 30000; using var src = await r.Content.ReadAsStreamAsync(token); await src.CopyToAsync(s, 1 << 16, token);
                    }
                }
                catch (Exception ex)
                {
                    if (DateTime.UtcNow - _tvDomLog > TimeSpan.FromMinutes(1)) { _tvDomLog = DateTime.UtcNow; App.LogInfo("Telewizja przez dom: " + (ex.InnerException?.Message ?? ex.Message)); }
                    try { await Odp(502, "Bad Gateway"); } catch (Exception) { }
                }
            }
        }

        // 🔄 synchronizacja przeglądarek bez osobnego parowania: moje urządzenia (Dom w komunikatorze) same przekazują sobie klucz synchronizacji
        // w sieci domowej (pakiet p2p-lankey, AES-GCM kluczem pary; starsze wersje pomijają nieznany pakiet). Dwie grupy z różnymi kluczami
        // przechodzą na ten sam - mniejszy (porządek bajtów), więc wszystkie moje urządzenia kończą z jednym kluczem.
        static readonly byte[] LanKeyEnt = Encoding.UTF8.GetBytes("Velivo.LanSyncKey.v1");
        string KomLanKey() { try { var f = Path.Combine(DataDir, "lan-sync-key.dpapi"); return File.Exists(f) ? Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(f), LanKeyEnt, System.Security.Cryptography.DataProtectionScope.CurrentUser)) : null; } catch (Exception) { return null; } }
        static bool KomLanMocny(string k) => !string.IsNullOrWhiteSpace(k) && Encoding.UTF8.GetByteCount(k.Trim()) >= 24;
        readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _komLanSent = new();
        void KomSendLan(KomContact c, bool teraz = false)
        {
            if (c == null || !c.Dom || c.IsGroup || c.Key == null || c.Key.Length != 32) return;
            var k = KomLanKey(); if (!KomLanMocny(k)) return;
            var znak = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(k))).Substring(0, 16) + (teraz ? "" : "|" + DateTime.UtcNow.Ticks / TimeSpan.TicksPerHour);   // raz na godzinę i od razu po zmianie klucza
            if (!teraz && _komLanSent.TryGetValue(c.Id, out var z) && z == znak) return;
            _komLanSent[c.Id] = znak;
            var n = RandomNumberGenerator.GetBytes(12); var pt = Encoding.UTF8.GetBytes(k); var ct = new byte[pt.Length]; var tag = new byte[16];
            using (var g = new AesGcm(c.Key, 16)) g.Encrypt(n, pt, ct, tag, Encoding.UTF8.GetBytes("lan\n" + c.Id));
            var p = KomPacket("p2p-lankey"); p["to"] = c.Id; p["n"] = Convert.ToBase64String(n); p["c"] = Convert.ToBase64String(ct.Concat(tag).ToArray());
            IPAddress.TryParse((c.Addr ?? "").Split(':')[0], out var adr);
            _ = Task.Run(async () => { for (int i = 0; i < 2; i++) { if (adr != null) KomSendUdp(p, adr); KomSendUdp(p, null); await Task.Delay(1500); } });
        }
        void KomLanIn(KomContact c, System.Text.Json.Nodes.JsonNode p)
        {
            string k;
            try
            {
                var n = Convert.FromBase64String((string)p["n"] ?? ""); var b = Convert.FromBase64String((string)p["c"] ?? "");
                if (n.Length != 12 || b.Length < 40 || c.Key == null || c.Key.Length != 32) return;
                var pt = new byte[b.Length - 16];
                using (var g = new AesGcm(c.Key, 16)) g.Decrypt(n, b.AsSpan(0, pt.Length), b.AsSpan(pt.Length), pt, Encoding.UTF8.GetBytes("lan\n" + _komId));
                k = Encoding.UTF8.GetString(pt);
            }
            catch (Exception) { return; }
            if (!KomLanMocny(k)) return;
            var moj = KomLanKey();
            if (moj == k) return;
            if (KomLanMocny(moj) && string.CompareOrdinal(k, moj) > 0) { KomSendLan(c, true); return; }   // mój klucz wygrywa - oddaję go nadawcy
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllBytes(Path.Combine(DataDir, "lan-sync-key.dpapi"), System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(k), LanKeyEnt, System.Security.Cryptography.DataProtectionScope.CurrentUser));
                VelivoWspolne.Put("TvDomKlucz", TvDomKluczZ(k)); VelivoWspolne.Put("lan-klucz", DateTime.UtcNow.Ticks.ToString());   // działające programy Velivo wczytają nowy klucz
                App.LogInfo("Synchronizacja: klucz grupy od mojego urządzenia " + c.Name);
            }
            catch (Exception) { return; }
            _komLanSent.Clear();
            foreach (var x in _komContacts.Where(x => x.Dom && x.Id != c.Id).ToList()) KomSendLan(x, true);   // dalej do moich pozostałych urządzeń
        }

        // 📡 klient: mój serwer w domu, który teraz odpowiada (najpierw adres w sieci domowej, potem przez internet); sprawdzane w tle co minutę
        string _tvDomCel; DateTime _tvDomSpr = DateTime.MinValue; int _tvDomBusy;
        string TvDomCel()
        {
            if (_komRelayListener != null) return null;   // ten komputer sam jest serwerem w domu - wprost
            if (DateTime.UtcNow - _tvDomSpr > TimeSpan.FromSeconds(60) && Interlocked.Exchange(ref _tvDomBusy, 1) == 0)
            {
                var kand = _komContacts.Where(c => c.Dom && !string.IsNullOrEmpty(c.Relay)).SelectMany(c =>
                {
                    var rp = c.Relay.Split(':'); var port = rp.Length == 2 ? rp[1] : "";
                    var lan = (c.Addr ?? "").Split(':')[0];
                    return new[] { IPAddress.TryParse(lan, out _) && port.Length > 0 ? "L" + lan + ":" + port : null, "I" + c.Relay };
                }).Where(x => x != null).Distinct().OrderBy(x => x[0] == 'I').ToList();
                var t = Task.Run(async () =>
                {
                    try
                    {
                        foreach (var a in kand)
                        {
                            var hp = a.Substring(1).Split(':'); if (hp.Length != 2 || !int.TryParse(hp[1], out var p)) continue;
                            try { using var tc = new TcpClient(); using var cts = new CancellationTokenSource(1500); await tc.ConnectAsync(hp[0], p, cts.Token); _tvDomCel = a[0] == 'L' ? null : a.Substring(1); return; } catch (Exception) { }   // serwer w sieci domowej = jestem w domu - kanał wprost (ten sam adres domu)
                        }
                        _tvDomCel = kand.Count > 0 ? "" : null;   // "" = mam serwer, ale nie odpowiada: kanał nie gra z obcego adresu
                    }
                    finally { _tvDomSpr = DateTime.UtcNow; Interlocked.Exchange(ref _tvDomBusy, 0); }
                });
                if (_tvDomSpr == DateTime.MinValue) t.Wait(4000);   // pierwszy raz - czekam na wynik, żeby kanał nie poszedł wprost
            }
            return _tvDomCel;
        }

        // adres kanału / listy przez dom (null = wprost)
        internal string TvDomOwin(string url)
        {
            var k = TvDomKlucz(); if (k == null) return null;
            var cel = TvDomCel(); if (cel == null) return null;
            if (cel.Length == 0) cel = "127.0.0.1:9";   // serwer w domu nie odpowiada - nic nie idzie z adresu, w którym jestem
            var u = new Uri(url); long exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds();
            return "http://" + cel + "/tvd/" + exp + "/" + TvDomPodpis(k, exp) + "/" + u.Scheme + "/" + u.Authority + u.PathAndQuery;
        }
    }
}
