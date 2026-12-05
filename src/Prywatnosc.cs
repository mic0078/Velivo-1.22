using System;
using System.Linq;
using System.Net;
using Microsoft.Win32;

namespace Velivo
{
    // 🛡 Velivo Privacy (osobna aplikacja): włączona = telewizja (kanały, listy, program TV, logo, nagrania) tylko przez nią (localhost:41935 → pośrednik SOCKS5).
    // Program zamknięty = adres nie odpowiada i obraz staje - nic wprost z adresu domu.
    static class Prywatnosc
    {
        internal static MainWindow Dom;   // telewizja przez mój dom (KomunikatorTvDom.cs)
        static bool IsLan(IPAddress a) { var b = a.GetAddressBytes(); return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31); }
        static bool _wl; static DateTime _kiedy;
        static bool Odpowiada() { try { using var t = new System.Net.Sockets.TcpClient(); return t.ConnectAsync("127.0.0.1", 41935).Wait(300) && t.Connected; } catch (Exception) { return false; } }
        static bool Wlaczona
        {
            get
            {
                if ((DateTime.UtcNow - _kiedy).TotalSeconds > 3) { _kiedy = DateTime.UtcNow; try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Wspolne"); _wl = (k?.GetValue("privacy") as string == "1" || System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(n => n.Name == "velivo" && n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)) && Odpowiada(); } catch (Exception) { _wl = false; } }   // VPN Velivo albo pośrednik włączony i Velivo Privacy odpowiada - telewizja przez nie (łączem domu); inaczej wprost
                return _wl;
            }
        }
        internal static string Owin(string url)
        {
            if (string.IsNullOrEmpty(url) || !(url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) return url;
            var u = new Uri(url);
            if (u.IsLoopback || IPAddress.TryParse(u.Host, out var ip) && IsLan(ip)) return url;   // sieć domowa (Jellyfin, serwer w domu) - wprost
            if (Wlaczona) return "http://localhost:41935/v/" + u.Scheme + "/" + u.Authority + u.PathAndQuery;
            try { return Dom?.TvDomOwin(url) ?? url; } catch (Exception) { return url; }   // 🏠 poza domem przez mój serwer w domu - dostawca widzi adres domu
        }
    }
}
