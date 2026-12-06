using System;
using System.Net;

namespace Velivo
{
    // 🏠 adresy telewizji: w domu wprost, poza domem przez mój serwer Velivo w domu (dostawca widzi adres domu) - KomunikatorTvDom.cs
    static class Prywatnosc
    {
        internal static MainWindow Dom;
        static bool IsLan(IPAddress a) { var b = a.GetAddressBytes(); return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31); }
        internal static string Owin(string url)
        {
            if (string.IsNullOrEmpty(url) || !(url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) return url;
            var u = new Uri(url);
            if (u.IsLoopback || IPAddress.TryParse(u.Host, out var ip) && IsLan(ip)) return url;   // sieć domowa (Jellyfin, serwer w domu) - wprost
            try { return Dom?.TvDomOwin(url) ?? url; } catch (Exception) { return url; }
        }
    }
}
