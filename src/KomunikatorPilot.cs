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
    // Wejście: „VPI1 <ważność> <losowe> <tryb> <adres> <podpis>\n” (podpis kluczem z parowania, każdy tylko raz) → 'K'; tryb U = pakiety UDP 41919, T = listy TCP 41916.
    public partial class MainWindow
    {
        static readonly Dictionary<string, long> _pilotWejscia = new Dictionary<string, long>();
        static int _pilotMosty;

        internal static string PilotPodpis(byte[] k, string tresc) => Convert.ToHexString(new HMACSHA256(k).ComputeHash(Encoding.UTF8.GetBytes("pilot|" + tresc))).ToLowerInvariant();

        // null = odrzucone (zły podpis, po czasie, powtórzone, adres spoza domu)
        internal static (char Tryb, IPAddress Adres)? PilotWejscie(string linia, byte[] k, long teraz)
        {
            var p = (linia ?? "").Split(' ');
            if (k == null || p.Length != 6 || p[0] != "VPI1" || !long.TryParse(p[1], out var exp) || exp < teraz || exp > teraz + 900 || p[2].Length != 32 || (p[3] != "U" && p[3] != "T") || !IPAddress.TryParse(p[4], out var ip)) return null;
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(PilotPodpis(k, string.Join(" ", p.Skip(1).Take(4)))), Encoding.ASCII.GetBytes(p[5]))) return null;
            if (p[3] == "T" && !PilotDomowy(ip)) return null;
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
                try { if (w.Value.Tryb == 'T') await PilotLista(s, w.Value.Adres, cts); else await PilotMost(s, cts); }
                finally { Interlocked.Decrement(ref _pilotMosty); }
            }
        }

        // listy, plakaty, polecenia: jedno połączenie do komputera w domu (port 41916), bajty w obie strony
        static async Task PilotLista(NetworkStream s, IPAddress ip, CancellationTokenSource cts)
        {
            using var t = new TcpClient { NoDelay = true };
            try { cts.CancelAfter(TimeSpan.FromSeconds(4)); await t.ConnectAsync(ip, 41916, cts.Token); } catch (Exception) { return; }   // komputer wyłączony albo starsza wersja - telefon idzie drogą U
            cts.CancelAfter(TimeSpan.FromSeconds(120));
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
