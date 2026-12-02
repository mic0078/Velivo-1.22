using System;
using Microsoft.Win32;

namespace Velivo
{
    // 🛡 Velivo Privacy (osobna aplikacja): włączona = telewizja (kanały, listy, program TV, logo, nagrania) tylko przez nią (localhost:41940 → pośrednik SOCKS5).
    // Program zamknięty = adres nie odpowiada i obraz staje - nic wprost z adresu domu.
    static class Prywatnosc
    {
        static bool _wl; static DateTime _kiedy;
        static bool Wlaczona
        {
            get
            {
                if ((DateTime.UtcNow - _kiedy).TotalSeconds > 3) { _kiedy = DateTime.UtcNow; try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Wspolne"); _wl = k?.GetValue("privacy") as string == "1"; } catch (Exception) { _wl = false; } }
                return _wl;
            }
        }
        internal static string Owin(string url)
        {
            if (string.IsNullOrEmpty(url) || !Wlaczona || !(url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))) return url;
            var u = new Uri(url);
            if (u.IsLoopback) return url;
            return "http://localhost:41940/v/" + u.Scheme + "/" + u.Authority + u.PathAndQuery;
        }
    }
}
