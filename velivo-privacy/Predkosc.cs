using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace VelivoPrivacy
{
    // 🚀 pomiar prędkości pobierania i opóźnienia (serwer pomiarowy Cloudflare): przez VPN i zwykłym łączem domu (gniazdo przypięte do karty sieciowej, jak telewizja)
    // - porównanie pokazuje, ile zabiera tunel i serwer VPN. Najwyżej 8 s i 200 MB na pomiar.
    internal static class Predkosc
    {
        const string Serwer = "https://speed.cloudflare.com/__down?bytes=";
        const int Sekundy = 8; const long Limit = 200L * 1024 * 1024;

        internal readonly struct Wynik { public readonly string Mb, Opis; public Wynik(string mb, string opis) { Mb = mb; Opis = opis; } }

        // (przez VPN, bez VPN); VPN wyłączony - mierzone tylko zwykłe łącze
        internal static async Task<(Wynik vpn, Wynik dom)> Zmierz(Action<string> postep)
        {
            if (!Vpn.Dziala) { postep(Tr("Mierzę prędkość łącza (VPN wyłączony)…")); return (new Wynik("–", Tr("VPN wyłączony")), await Jeden(null)); }
            postep(Tr("Mierzę prędkość przez VPN (do ") + Sekundy + " s)…");
            var vpn = await Jeden(null);
            vpn = new Wynik(vpn.Mb, vpn.Opis + " · " + Vpn.Aktywna + ", MTU " + (Vpn.Mtu(Vpn.Aktywna)?.ToString() ?? Tr("domyślne")));
            Wynik dom;
            if (await KillSwitch.Aktywny()) dom = new Wynik("–", Tr("Kill Switch nie wypuszcza ruchu poza VPN – wyłącz VPN i zmierz, żeby porównać"));
            else
            {
                var zr = Posrednik.AdresDomu();
                postep(Tr("Mierzę prędkość zwykłym łączem, poza VPN (do ") + Sekundy + " s)…");
                dom = zr == null ? new Wynik("–", Tr("brak zwykłej karty sieciowej z bramą")) : await Jeden(zr);
            }
            return (vpn, dom);
        }

        // 🌐 adres widziany w internecie i miejsce (ipinfo.io; zapasowo Cloudflare - sam adres i kraj): przez VPN (zrodlo = null) albo zwykłym łączem
        internal static async Task<Wynik> Adres(IPAddress zrodlo)
        {
            using var c = new HttpClient(Obsluga(zrodlo)) { Timeout = TimeSpan.FromSeconds(8) };
            try
            {
                using var j = System.Text.Json.JsonDocument.Parse(await c.GetStringAsync("https://ipinfo.io/json"));
                string P(string k) => j.RootElement.TryGetProperty(k, out var v) ? v.GetString() ?? "" : "";
                var org = System.Text.RegularExpressions.Regex.Replace(P("org"), @"^AS\d+\s*", "");
                return new Wynik(P("ip"), string.Join(", ", new[] { P("city"), P("country") }.Where(x => x.Length > 0)) + (org.Length > 0 ? " · " + org : ""));
            }
            catch (Exception)
            {
                try
                {
                    var t = await c.GetStringAsync("https://www.cloudflare.com/cdn-cgi/trace");
                    string P(string k) => t.Split('\n').Select(l => l.Split('=', 2)).Where(x => x.Length == 2 && x[0] == k).Select(x => x[1].Trim()).FirstOrDefault() ?? "";
                    return new Wynik(P("ip"), P("loc"));
                }
                catch (Exception ex) { return new Wynik("–", Tr("brak odpowiedzi – ") + (ex.InnerException?.Message ?? ex.Message)); }
            }
        }

        // zrodlo = null: zwykła droga Windows (przy włączonym VPN - tunel); adres karty: gniazdo przypięte do niej (poza tunelem)
        static SocketsHttpHandler Obsluga(IPAddress zrodlo) => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromSeconds(30),
            ConnectCallback = async (ctx, ct) =>
            {
                var ipy = (await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct)).Where(x => x.AddressFamily == (zrodlo?.AddressFamily ?? AddressFamily.InterNetwork)).ToArray();   // IPv4 - ten sam adres, który pokazuje okno
                var s = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try { if (zrodlo != null) s.Bind(new IPEndPoint(zrodlo, 0)); await s.ConnectAsync(ipy, ctx.DnsEndPoint.Port, ct); return new NetworkStream(s, true); }
                catch { s.Dispose(); throw; }
            }
        };

        static async Task<Wynik> Jeden(IPAddress zrodlo)
        {
            using var c = new HttpClient(Obsluga(zrodlo)) { Timeout = TimeSpan.FromSeconds(Sekundy + 7) };
            try
            {
                long ping = long.MaxValue;
                for (int i = 0; i < 4; i++)   // opóźnienie: najkrótsza z kilku odpowiedzi (pierwsza zestawia połączenie)
                {
                    var sw = Stopwatch.StartNew(); using (var r = await c.GetAsync(Serwer + "0")) r.EnsureSuccessStatusCode(); sw.Stop();
                    if (i > 0) ping = Math.Min(ping, sw.ElapsedMilliseconds);
                }
                long bajty = 0; var czas = Stopwatch.StartNew();
                using var koniec = new CancellationTokenSource(TimeSpan.FromSeconds(Sekundy));
                async Task Watek()
                {
                    var buf = new byte[81920];
                    while (!koniec.IsCancellationRequested && Interlocked.Read(ref bajty) < Limit)
                    {
                        using var r = await c.GetAsync(Serwer + "25000000", HttpCompletionOption.ResponseHeadersRead, koniec.Token);
                        using var st = await r.Content.ReadAsStreamAsync(koniec.Token);
                        int n; while ((n = await st.ReadAsync(buf, 0, buf.Length, koniec.Token)) > 0) if (Interlocked.Add(ref bajty, n) >= Limit) return;
                    }
                }
                try { await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Watek())); } catch (OperationCanceledException) { }   // 4 połączenia naraz, jak w testach prędkości
                var sek = czas.Elapsed.TotalSeconds;
                if (bajty == 0) return new Wynik("–", Tr("nic nie przyszło"));
                return new Wynik((bajty * 8 / 1e6 / sek).ToString("0") + " Mb/s", Tr("opóźnienie ") + ping + " ms · " + (bajty / 1048576) + Tr(" MB w ") + sek.ToString("0.0") + " s");
            }
            catch (Exception ex) { return new Wynik("–", Tr("nie udało się – ") + (ex.InnerException?.Message ?? ex.Message)); }
        }
    }
}
