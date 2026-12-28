using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace VelivoOrbit
{
    // 🌍 program ze stronami w środku (Velivo Przeglądarka, komunikatory) wyświetla je wspólnym silnikiem WebView2, który jest osobnym programem Windows, więc blokada samego pliku programu stron nie zatrzymuje (właściciel 2026-12-28: „zablokowałem przeglądarkę i puszcza do internetu”).
    // Zablokowanie silnika odcięłoby wszystkie takie programy naraz. Windows pozwala jednak dać silnikowi osobne polecenie dla każdego programu: osłonięty dostaje pośrednika, którego nie ma. Działa od następnego uruchomienia programu. Pisze śluza, bo zasady Windows zmienia tylko administrator
    static class SilnikStron
    {
        internal const string Klucz = @"Software\Policies\Microsoft\Edge\WebView2\AdditionalBrowserArguments", Znak = "--velivo-tarcza", Silnik = "msedgewebview2.exe"; internal static Func<string, RegistryKey> Korzen = sid => Registry.Users.OpenSubKey(sid, true);
        internal static string Polecenie(int poziom) => Znak + " --proxy-server=127.0.0.1:9 --force-webrtc-ip-handling-policy=disable_non_proxied_udp" + (poziom == Zapora.Internet ? " --proxy-bypass-list=<local>;10.0.0.0/8;172.16.0.0/12;192.168.0.0/16;169.254.0.0/16;*.local;*.lan;*.home" : "");
        // odczyt bez zgody administratora
        internal static Func<int, List<string>, bool> Jest = (poziom, pliki) => { using (var k = Registry.CurrentUser.OpenSubKey(Klucz)) return pliki.Select(Path.GetFileName).All(n => { var s = k?.GetValue(n) as string ?? ""; return poziom == 0 ? !s.Contains(Znak) : s.EndsWith(Polecenie(poziom), StringComparison.Ordinal); }); };
        // cudze polecenia dla tego programu zostają; nasze jest zawsze na końcu
        internal static void Ustaw(string sid, int poziom, IEnumerable<string> pliki)
        {
            using (var u = Korzen(sid)) using (var k = poziom == 0 ? u?.OpenSubKey(Klucz, true) : u?.CreateSubKey(Klucz)) if (k != null) foreach (var n in pliki.Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var bylo = k.GetValue(n) as string ?? ""; int i = bylo.IndexOf(Znak, StringComparison.Ordinal); var obce = (i < 0 ? bylo : bylo.Substring(0, i)).Trim(); var ma = (obce + (poziom == 0 ? "" : " " + Polecenie(poziom))).Trim(); if (ma == "") k.DeleteValue(n, false); else if (ma != bylo) k.SetValue(n, ma);
            }
        }
    }

    // które programy mają teraz połączenia z internetem: po założeniu osłony sprawdzamy, czy naprawdę działa
    static class Polaczenia
    {
        [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr t, ref int ile, bool sort, int rodzina, int co, uint z);
        internal static Func<List<(uint pid, int port)>> Teraz = Czytaj;
        internal static bool Internet(IPAddress a)
        {
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); var b = a.GetAddressBytes(); if (b.Length == 16) return (b[0] & 0xE0) == 0x20;
            return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 || b[0] == 172 && (b[1] & 0xF0) == 16 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254);
        }
        // proces i port naszej strony połączenia nawiązanego z adresem w internecie
        static List<(uint, int)> Czytaj()
        {
            var l = new List<(uint, int)>(); int Port(int x) => (x & 0xFF) << 8 | x >> 8 & 0xFF; foreach (int r in new[] { 2, 23 })
            {
                int n = 0; GetExtendedTcpTable(IntPtr.Zero, ref n, false, r, 5, 0); if (n == 0) continue; n += 4096; var m = Marshal.AllocHGlobal(n);
                try
                {
                    if (GetExtendedTcpTable(m, ref n, false, r, 5, 0) != 0) continue; int ile = Marshal.ReadInt32(m), dl = r == 2 ? 24 : 56; for (int i = 0; i < ile; i++)
                    {
                        var w = m + 4 + i * dl; int stan = Marshal.ReadInt32(w, r == 2 ? 0 : 48), port = Port(Marshal.ReadInt32(w, r == 2 ? 8 : 20)); uint pid = (uint)Marshal.ReadInt32(w, r == 2 ? 20 : 52); if (stan != 5) continue;   // 5 = połączone
                        var a = new byte[r == 2 ? 4 : 16]; Marshal.Copy(w + (r == 2 ? 12 : 24), a, 0, a.Length); if (Internet(new IPAddress(a))) l.Add((pid, port));
                    }
                }
                finally { Marshal.FreeHGlobal(m); }
            }
            return l;
        }
    }
}
