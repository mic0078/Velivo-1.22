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
        internal const string Klucz = @"Software\Policies\Microsoft\Edge\WebView2\AdditionalBrowserArguments", Znak = "--velivo-tarcza", Silnik = "msedgewebview2.exe", Zmienna = "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS";
        // zapis dla całego komputera: zapis użytkownika silnik pomija, gdy program działa jako administrator, a nowsze wersje podobno częściej
        internal static Func<RegistryKey> Korzen = () => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        internal static string Polecenie(int poziom) => Znak + " --proxy-server=127.0.0.1:9 --force-webrtc-ip-handling-policy=disable_non_proxied_udp" + (poziom == Zapora.Internet ? " --proxy-bypass-list=<local>;10.0.0.0/8;172.16.0.0/12;192.168.0.0/16;169.254.0.0/16;*.local;*.lan;*.home" : "");
        // odczyt bez zgody administratora
        internal static Func<int, List<string>, bool> Jest = (poziom, pliki) => { using (var u = Korzen()) using (var k = u.OpenSubKey(Klucz)) return pliki.Select(Path.GetFileName).All(n => { var s = k?.GetValue(n) as string ?? ""; return poziom == 0 ? !s.Contains(Znak) : s.EndsWith(Polecenie(poziom), StringComparison.Ordinal); }); };
        internal static void Ustaw(string sid, int poziom, IEnumerable<string> pliki)
        {
            var l = pliki.Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); using (var u = Korzen()) Wpisz(u, poziom, l); using (var u = Registry.Users.OpenSubKey(sid, true)) if (u != null) Wpisz(u, 0, l);   // to drugie sprząta po pierwszej wersji Tarczy
        }
        // cudze polecenia dla tego programu zostają; nasze jest zawsze na końcu
        static void Wpisz(RegistryKey u, int poziom, List<string> nazwy)
        {
            using (var k = poziom == 0 ? u.OpenSubKey(Klucz, true) : u.CreateSubKey(Klucz)) if (k != null) foreach (var n in nazwy)
            {
                var bylo = k.GetValue(n) as string ?? ""; int i = bylo.IndexOf(Znak, StringComparison.Ordinal); var obce = (i < 0 ? bylo : bylo.Substring(0, i)).Trim(); var ma = (obce + (poziom == 0 ? "" : " " + Polecenie(poziom))).Trim(); if (ma == "") k.DeleteValue(n, false); else if (ma != bylo) k.SetValue(n, ma);
            }
        }
        // druga, niezależna droga: program otwierany z Orbita dostaje polecenie wprost od niego (Velivo Przeglądarka sama przekazuje je silnikowi)
        internal static string DlaProgramu(string plik) { var f = FolderyTarczy.Lista.Where(x => x.Poziom > 0 && x.Znane.Contains(plik, StringComparer.OrdinalIgnoreCase)).OrderByDescending(x => x.Poziom).FirstOrDefault(); return f == null ? null : Polecenie(f.Poziom); }
        // wiersze poleceń działających silników: silnik podaje w nich, który program go uruchomił. Zostają w tle także po zamknięciu programu, a nowe okno podpina się do nich bez osłony (odczyt właściciela 2026-12-28: pomógł dopiero restart komputera)
        static readonly System.Text.RegularExpressions.Regex Czyj = new System.Text.RegularExpressions.Regex("--webview-exe-name=\"?(.+?\\.exe)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        internal static string CzyjSilnik(string polecenie) { var m = Czyj.Match(polecenie ?? ""); return m.Success ? m.Groups[1].Value : null; }
        internal static Func<Dictionary<uint, string>> Polecenia = () =>
        {
            var d = new Dictionary<uint, string>(); try { using (var s = new System.Management.ManagementObjectSearcher("SELECT ProcessId,CommandLine FROM Win32_Process WHERE Name='" + Silnik + "'")) foreach (System.Management.ManagementObject o in s.Get()) using (o) if (o["CommandLine"] is string c) d[Convert.ToUInt32(o["ProcessId"])] = c; } catch (Exception ex) when (ex is System.Management.ManagementException || ex is COMException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "silnik stron"); } return d;
        };
        // silniki uruchomione przez te programy
        internal static List<uint> Procesy(IEnumerable<string> pliki) { var n = new HashSet<string>(pliki.Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase); return Polecenia().Where(x => CzyjSilnik(x.Value) is string k && n.Contains(k)).Select(x => x.Key).ToList(); }
        // czy silnik naprawdę dostał polecenie; null = nie da się odczytać
        internal static bool? Przyjal(string polecenie) => polecenie == null ? (bool?)null : polecenie.Contains(Znak) || polecenie.Contains("--proxy-server=127.0.0.1:9");
    }

    // które programy mają teraz połączenia z internetem: po założeniu osłony sprawdzamy, czy naprawdę działa
    static class Polaczenia
    {
        [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr t, ref int ile, bool sort, int rodzina, int co, uint z);
        internal static Func<List<(uint pid, int port, string adres)>> Teraz = Czytaj;
        internal static bool Internet(IPAddress a)
        {
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); var b = a.GetAddressBytes(); if (b.Length == 16) return (b[0] & 0xE0) == 0x20;
            return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 || b[0] == 172 && (b[1] & 0xF0) == 16 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254);
        }
        // proces i port naszej strony połączenia nawiązanego z adresem w internecie
        static List<(uint, int, string)> Czytaj()
        {
            var l = new List<(uint, int, string)>(); int Port(int x) => (x & 0xFF) << 8 | x >> 8 & 0xFF; foreach (int r in new[] { 2, 23 })
            {
                int n = 0; GetExtendedTcpTable(IntPtr.Zero, ref n, false, r, 5, 0); if (n == 0) continue; n += 4096; var m = Marshal.AllocHGlobal(n);
                try
                {
                    if (GetExtendedTcpTable(m, ref n, false, r, 5, 0) != 0) continue; int ile = Marshal.ReadInt32(m), dl = r == 2 ? 24 : 56; for (int i = 0; i < ile; i++)
                    {
                        var w = m + 4 + i * dl; int stan = Marshal.ReadInt32(w, r == 2 ? 0 : 48), port = Port(Marshal.ReadInt32(w, r == 2 ? 8 : 20)); uint pid = (uint)Marshal.ReadInt32(w, r == 2 ? 20 : 52); if (stan != 5) continue;   // 5 = połączone
                        var a = new byte[r == 2 ? 4 : 16]; Marshal.Copy(w + (r == 2 ? 12 : 24), a, 0, a.Length); var ip = new IPAddress(a); if (Internet(ip)) l.Add((pid, port, ip.ToString()));
                    }
                }
                finally { Marshal.FreeHGlobal(m); }
            }
            return l;
        }
    }
}
