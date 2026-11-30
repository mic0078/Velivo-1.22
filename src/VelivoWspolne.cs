using System;

namespace Velivo
{
    // 🤝 wspólna pamięć programów i modułów Velivo na tym komputerze (HKCU\Software\Velivo\Wspolne): co wie jeden, wiedzą wszystkie -
    // adres domu, sprawdzony port serwera Velivo (Schowek wchodzi przez niego, bez własnego portu w routerze), adres IP domu
    static class VelivoWspolne
    {
        const string Klucz = @"Software\Velivo\Wspolne";
        internal static string Get(string k) { try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Klucz)) return r?.GetValue(k) as string; } catch (Exception) { return null; } }
        internal static void Put(string k, string v) { try { if (Get(k) == v) return; using (var r = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Klucz)) { if (v == null) r.DeleteValue(k, false); else r.SetValue(k, v); } } catch (Exception) { } }
        // port serwera Velivo sprawdzony połączeniem z internetu w ostatniej dobie (0 - brak)
        internal static int SerwerPort() { var v = Get("SerwerPort"); var t = Get("SerwerPortOd"); return int.TryParse(v, out var p) && long.TryParse(t, out var ts) && DateTime.UtcNow.Ticks - ts < TimeSpan.FromHours(24).Ticks ? p : 0; }   // Schowek i tak sprawdza połączeniem
    }
}
