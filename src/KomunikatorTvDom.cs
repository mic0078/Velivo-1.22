using System;
using System.Collections.Generic;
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

        // 🌍 adresy moich serwerów w domu (nazwa:port): przez nie telefon i laptop wracają do domu z internetu (Pilot, Szybki Dostęp)
        List<string> SerweryDomu()
        {
            var l = new List<string>(); int port = VelivoWspolne.SerwerPort(); var host = VelivoWspolne.Get("Dom") ?? VelivoWspolne.Get("IpDomu");
            if (port > 0 && !string.IsNullOrEmpty(host)) l.Add(host + ":" + port);
            l.AddRange((VelivoWspolne.Get("DomSerwery") ?? "").Split(' ').Where(x => x.Length > 0));   // od komputera z serwerem - osobna Przeglądarka i Odtwarzacz nie znają kontaktów Komunikatora
            l.AddRange(_komContacts.Where(c => c.Dom && !string.IsNullOrEmpty(c.Relay)).Select(c => c.Relay));
            return l.Distinct().Take(6).ToList();
        }

        // 📡 klient: mój serwer w domu, który teraz odpowiada (najpierw adres w sieci domowej, potem przez internet); sprawdzane w tle co minutę
        string _tvDomCel; DateTime _tvDomSpr = DateTime.MinValue; int _tvDomBusy;
        string TvDomCel()
        {
            if (_komRelayListener != null || VelivoWspolne.SerwerPort() > 0) return null;   // ten komputer sam jest serwerem w domu (także w osobnym Komunikatorze) - wprost
            if (DateTime.UtcNow - _tvDomSpr > TimeSpan.FromSeconds(60) && Interlocked.Exchange(ref _tvDomBusy, 1) == 0)
            {
                var kand = _komContacts.Where(c => c.Dom && !string.IsNullOrEmpty(c.Relay)).SelectMany(c =>
                {
                    var rp = c.Relay.Split(':'); var port = rp.Length == 2 ? rp[1] : "";
                    var lan = (c.Addr ?? "").Split(':')[0];
                    return new[] { IPAddress.TryParse(lan, out _) && port.Length > 0 ? "L" + lan + ":" + port : null, "I" + c.Relay };
                }).Where(x => x != null).ToList();
                bool kontakty = kand.Count > 0;   // osobny Odtwarzacz nie zna kontaktów Komunikatora - adresy dostał w domu od komputera z serwerem
                kand = kand.Concat((VelivoWspolne.Get("DomLan") ?? "").Split(' ').Where(x => x.Length > 0).Select(x => "L" + x)).Concat(SerweryDomu().Select(x => "I" + x)).Distinct().OrderBy(x => x[0] == 'I').ToList();
                var t = Task.Run(async () =>
                {
                    try
                    {
                        foreach (var a in kand)
                        {
                            var hp = a.Substring(1).Split(':'); if (hp.Length != 2 || !int.TryParse(hp[1], out var p)) continue;
                            try { using var tc = new TcpClient(); using var cts = new CancellationTokenSource(1500); await tc.ConnectAsync(hp[0], p, cts.Token); _tvDomCel = a[0] == 'L' ? null : a.Substring(1); return; } catch (Exception) { }   // serwer w sieci domowej = jestem w domu - kanał wprost (ten sam adres domu)
                        }
                        _tvDomCel = kontakty ? "" : null;   // "" = mam serwer, ale nie odpowiada: kanał nie gra z obcego adresu; osobny Odtwarzacz - wprost, jak dotąd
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
