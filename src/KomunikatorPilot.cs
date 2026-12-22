using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Velivo
{
    // 🌍 Pilot przez internet (właściciel 2026-12-22): telefon sparowany w domu steruje komputerem także spoza domu - przez mój serwer w domu (ten sam port co komunikator).
    // Serwer tylko przekazuje: pakiety Pilota są zaszyfrowane kluczem z parowania, komputery w domu działają bez zmian (odpowiadają serwerowi jak telefonowi w Wi-Fi).
    // Wejście: „VPI1 <ważność> <losowe> <tryb> <adres> <podpis>\n” (podpis kluczem z parowania, każdy tylko raz) → 'K'; tryb U = pakiety UDP 41919, T = listy TCP 41916,
    // L = komputery w domu (zaszyfrowana lista adresów), Q = Szybki Dostęp TCP 41919 (QuickAccessInternet.cs).
    public partial class MainWindow
    {
        static readonly Dictionary<string, long> _pilotWejscia = new Dictionary<string, long>();
        static int _pilotMosty;

        internal static string PilotPodpis(byte[] k, string tresc) => Convert.ToHexString(new HMACSHA256(k).ComputeHash(Encoding.UTF8.GetBytes("pilot|" + tresc))).ToLowerInvariant();

        // null = odrzucone (zły podpis, po czasie, powtórzone, adres spoza domu)
        internal static (char Tryb, IPAddress Adres)? PilotWejscie(string linia, byte[] k, long teraz)
        {
            var p = (linia ?? "").Split(' ');
            if (k == null || p.Length != 6 || p[0] != "VPI1" || !long.TryParse(p[1], out var exp) || exp < teraz || exp > teraz + 900 || p[2].Length != 32 || !(p[3] is "U" or "T" or "L" or "Q") || !IPAddress.TryParse(p[4], out var ip)) return null;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(PilotPodpis(k, string.Join(" ", p.Skip(1).Take(4)))), Encoding.ASCII.GetBytes(p[5]))) return null;
            if (p[3] is "T" or "Q" && !PilotDomowy(ip)) return null;
            lock (_pilotWejscia)
            {
                foreach (var s in _pilotWejscia.Where(x => x.Value < teraz).Select(x => x.Key).ToList()) _pilotWejscia.Remove(s);
                if (!_pilotWejscia.TryAdd(p[2], exp)) return null;
            }
            return (p[3][0], ip);
        }
        static bool PilotDomowy(IPAddress ip) => ip.AddressFamily == AddressFamily.InterNetwork && (IPAddress.IsLoopback(ip) || KomPrivateIp(ip.ToString()));

        static async Task KomPilotServe(TcpClient cl, CancellationToken token)
        {
            using (cl)
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                cl.NoDelay = true; var s = cl.GetStream(); cts.CancelAfter(TimeSpan.FromSeconds(15));
                var sb = new StringBuilder(); var b1 = new byte[1];
                while (true) { if (await s.ReadAsync(b1, 0, 1, cts.Token) <= 0 || sb.Length > 200) return; if (b1[0] == '\n') break; sb.Append((char)b1[0]); }
                var w = PilotWejscie(sb.ToString(), TvDomKlucz(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                if (w == null || Volatile.Read(ref _pilotMosty) >= 16) { await s.WriteAsync(new[] { (byte)'N' }, 0, 1, cts.Token); return; }
                Interlocked.Increment(ref _pilotMosty);
                try { if (w.Value.Tryb == 'T') await PilotLista(s, w.Value.Adres, 41916, 120, cts); else if (w.Value.Tryb == 'Q') await PilotLista(s, w.Value.Adres, LanPort, 600, cts); else if (w.Value.Tryb == 'L') await PilotKomputery(s, cts.Token); else await PilotMost(s, cts); }
                finally { Interlocked.Decrement(ref _pilotMosty); }
            }
        }

        // komputery z Velivo w domu: ten, na którym działa serwer, i widziane w sieci w ostatnich 5 minutach (siec-komputery.json od programu, który prowadzi sieć)
        static async Task PilotKomputery(NetworkStream s, CancellationToken token)
        {
            var l = new List<string[]> { new[] { "", "127.0.0.1" } };
            try
            {
                var f = System.IO.Path.Combine(DataDir, "siec-komputery.json");
                if (System.IO.File.Exists(f)) using (var j = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(f)))
                    foreach (var k in j.RootElement.EnumerateArray())
                    {
                        string P(string n) => k.TryGetProperty(n, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : "";
                        if (P("Device").StartsWith("📱", StringComparison.Ordinal) || !DateTime.TryParse(P("LanUtc"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) || DateTime.UtcNow - t > TimeSpan.FromMinutes(5)) continue;
                        if (IPAddress.TryParse(P("Address").Split(':')[0], out var ip) && PilotDomowy(ip) && l.All(x => x[1] != ip.ToString())) l.Add(new[] { P("Id"), ip.ToString() });
                    }
            }
            catch (Exception) { }   // plik właśnie zapisywany - zostaje sam serwer
            var o = PilotSzyfr(TvDomKlucz(), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(l), true);
            await s.WriteAsync(new[] { (byte)'K', (byte)(o.Length >> 8), (byte)o.Length }, 0, 3, token); await s.WriteAsync(o, 0, o.Length, token);
        }
        internal static byte[] PilotSzyfr(byte[] k, byte[] d, bool zaszyfruj)
        {
            using var g = new AesGcm(new HMACSHA256(k).ComputeHash(Encoding.ASCII.GetBytes("komputery")), 16);
            if (!zaszyfruj) { var j = new byte[d.Length - 28]; g.Decrypt(d.AsSpan(0, 12), d.AsSpan(28), d.AsSpan(12, 16), j); return j; }
            var o = new byte[28 + d.Length]; RandomNumberGenerator.Fill(o.AsSpan(0, 12)); g.Encrypt(o.AsSpan(0, 12), d, o.AsSpan(28), o.AsSpan(12, 16)); return o;
        }

        // 💻 mój komputer poza domem: wejście na serwer w domu; null = nie odpowiada albo nie przyjął
        internal static async Task<TcpClient> PilotPolacz(string srv, byte[] k, char tryb, string ip, CancellationToken token)
        {
            int i = srv.LastIndexOf(':'); if (i <= 0 || !int.TryParse(srv.Substring(i + 1), out var port)) return null;
            var c = new TcpClient { NoDelay = true };
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(token); cts.CancelAfter(TimeSpan.FromSeconds(12)); await c.ConnectAsync(srv.Substring(0, i), port, cts.Token);
                var t = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds() + " " + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + " " + tryb + " " + ip;
                var b = Encoding.ASCII.GetBytes("VPI1 " + t + " " + PilotPodpis(k, t) + "\n"); await c.GetStream().WriteAsync(b, 0, b.Length, cts.Token);
                var o = new byte[1]; if (await c.GetStream().ReadAsync(o, 0, 1, cts.Token) == 1 && o[0] == 'K') return c;
            }
            catch (Exception ex) when (ex is SocketException || ex is System.IO.IOException || ex is OperationCanceledException) { }
            c.Dispose(); return null;
        }
        internal static async Task<List<(string Id, string Adres)>> QaNetLista(string srv, byte[] k, CancellationToken token)
        {
            using var c = await PilotPolacz(srv, k, 'L', "0.0.0.0", token); if (c == null) return null;
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(token); cts.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                var l = new byte[2]; if (!await ReadExactAsync(c.GetStream(), l, 2, cts.Token)) return null; var b = new byte[(l[0] << 8) | l[1]]; if (b.Length < 28 || !await ReadExactAsync(c.GetStream(), b, b.Length, cts.Token)) return null;
                return System.Text.Json.JsonSerializer.Deserialize<List<string[]>>(PilotSzyfr(k, b, false)).Where(x => x?.Length == 2).Select(x => (x[0], x[1])).ToList();
            }
            catch (Exception ex) when (ex is SocketException || ex is System.IO.IOException || ex is OperationCanceledException || ex is CryptographicException) { return null; }
        }

        // jedno połączenie do komputera w domu, bajty w obie strony: listy, plakaty i polecenia (41916) albo Szybki Dostęp (41919)
        static async Task PilotLista(NetworkStream s, IPAddress ip, int port, int sekund, CancellationTokenSource cts)
        {
            using var t = new TcpClient { NoDelay = true };
            try { cts.CancelAfter(TimeSpan.FromSeconds(4)); await t.ConnectAsync(ip, port, cts.Token); } catch (Exception) { return; }   // komputer wyłączony albo starsza wersja - telefon idzie drogą U
            cts.CancelAfter(TimeSpan.FromSeconds(sekund));
            await s.WriteAsync(new[] { (byte)'K' }, 0, 1, cts.Token); var ts = t.GetStream();
            var tam = s.CopyToAsync(ts, 1 << 16, cts.Token); var tu = ts.CopyToAsync(s, 1 << 16, cts.Token);
            try { await await Task.WhenAny(tam, tu); } finally { cts.Cancel(); try { await Task.WhenAll(tam, tu); } catch (Exception) { } }
        }

        // pakiety: ramka = 4 bajty długości, 4 bajty adresu (od telefonu: komputer albo 0.0.0.0 = wszystkie w domu; do telefonu: który komputer odpowiada), pakiet Pilota
        static async Task PilotMost(NetworkStream s, CancellationTokenSource cts)
        {
            using var u = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true }.BezResetu();
            await s.WriteAsync(new[] { (byte)'K' }, 0, 1, cts.Token);
            var odbior = Task.Run(async () =>
            {
                while (true)
                {
                    var r = await u.ReceiveAsync(cts.Token); if (!PilotDomowy(r.RemoteEndPoint.Address)) continue;
                    var d = r.Buffer; int n = d.Length + 4; var o = new byte[4 + n]; o[0] = (byte)(n >> 24); o[1] = (byte)(n >> 16); o[2] = (byte)(n >> 8); o[3] = (byte)n;
                    r.RemoteEndPoint.Address.GetAddressBytes().CopyTo(o, 4); d.CopyTo(o, 8); await s.WriteAsync(o, 0, o.Length, cts.Token);
                }
            });
            try
            {
                async Task<byte[]> Czytaj(int ile) { var b = new byte[ile]; int j = 0; while (j < ile) { int r = await s.ReadAsync(b, j, ile - j, cts.Token); if (r <= 0) return null; j += r; } return b; }
                while (!odbior.IsCompleted)
                {
                    cts.CancelAfter(TimeSpan.FromSeconds(45));   // telefon odzywa się co 3 s; cisza = Pilot zamknięty albo brak zasięgu
                    var l = await Czytaj(4); if (l == null) return; int n = (l[0] << 24) | (l[1] << 16) | (l[2] << 8) | l[3]; if (n <= 4 || n > 60000) return;
                    var d = await Czytaj(n); if (d == null) return; var ip = new IPAddress(d.Take(4).ToArray()); var p = d.Skip(4).ToArray();
                    if (!ip.Equals(IPAddress.Any) && !PilotDomowy(ip)) continue;
                    foreach (var t in ip.Equals(IPAddress.Any) ? KomBroadcastTargets().Append(IPAddress.Loopback) : new[] { ip })   // 127.0.0.1 - także komputer, na którym działa ten serwer
                        try { u.Send(p, p.Length, new IPEndPoint(t, LanPort)); } catch (SocketException) { }   // np. wyłączona karta sieciowa - pozostałe adresy dalej
                }
            }
            finally { cts.Cancel(); try { await odbior; } catch (Exception) { } }
        }
    }
}
