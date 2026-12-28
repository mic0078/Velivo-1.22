using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VelivoOrbit
{
    // 📊 ile danych przeszło przez ten komputer: teraz, dziś, w miesiącu i od pierwszego dnia liczenia (właściciel 2026-12-28). Liczniki prowadzi Windows dla każdej karty, także gdy Orbit jest zamknięty; Orbit raz na minutę dodaje przyrost.
    // Tylko liczby, tylko na tym komputerze: bez nazw programów i adresów stron
    static class RuchSieci
    {
        internal sealed class Dzien { public long WiFiO { get; set; } public long WiFiW { get; set; } public long KabelO { get; set; } public long KabelW { get; set; } internal long O => WiFiO + KabelO; internal long W => WiFiW + KabelW; internal long Razem => O + W; internal void Dodaj(bool wifi, long o, long w) { if (wifi) { WiFiO += o; WiFiW += w; } else { KabelO += o; KabelW += w; } } }
        public sealed class Licznik { public long O { get; set; } public long W { get; set; } }
        sealed class Stan { public string Od { get; set; } public string Start { get; set; } public long Czas { get; set; } public Dictionary<string, Licznik> Karty { get; set; } = new Dictionary<string, Licznik>(); public Dictionary<string, Dzien> Dni { get; set; } = new Dictionary<string, Dzien>(); public Dictionary<string, Dzien> Miesiace { get; set; } = new Dictionary<string, Dzien>(); }
        internal static string Plik = Path.Combine(Dziennik.Folder, "ruch-sieci.json"); internal static Func<DateTime> Teraz = () => DateTime.Now;
        internal static Func<List<(string id, bool wifi, long o, long w)>> Karty = CzytajKarty; internal static Func<string> NrStartu = CzytajStart;
        static readonly object _kl = new object(); static Stan s; static Timer zegar; static int zapisane;

        static List<(string, bool, long, long)> CzytajKarty() { var l = new List<(string, bool, long, long)>(); foreach (var n in Pomiary.Karty()) { var i = n.GetIPStatistics(); l.Add((n.Id, n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211, i.BytesReceived, i.BytesSent)); } return l; }
        // numer uruchomienia komputera: po nim liczniki kart idą od zera
        static string CzytajStart() { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters")) return k?.GetValue("BootId")?.ToString() ?? ""; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64(); internal static Func<long> Dziala = () => (long)GetTickCount64();

        internal static void Start() { if (zegar == null) zegar = new Timer(_ => { try { Policz(); } catch (Exception ex) when (ex is NetworkInformationException || ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { Dziennik.Pewnie(() => throw ex)(null, null); } }, null, 3000, 60000); }
        internal static void Koniec() { zegar?.Dispose(); zegar = null; try { Policz(); } catch (NetworkInformationException ex) { Dziennik.Blad(ex, "ruch w sieci"); } lock (_kl) if (s != null) Zapisz(); }
        internal static void Wczytaj()
        {
            if (s != null) return; try { if (File.Exists(Plik)) s = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Stan>(File.ReadAllText(Plik, Encoding.UTF8)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { Dziennik.Blad(ex, "ruch w sieci"); }
            if (s?.Karty == null || s.Dni == null || s.Miesiace == null) s = new Stan(); if (s.Od == null) s.Od = Teraz().ToString("yyyy-MM-dd");
        }
        internal static void Zapomnij() { lock (_kl) s = null; }
        internal static void Policz()
        {
            var k = Karty(); var nr = NrStartu(); long czas = Dziala(); lock (_kl)
            {
                Wczytaj(); bool nowyStart = s.Start != null && (nr != s.Start || czas < s.Czas), pierwszy = s.Start == null; var d = Teraz(); string dz = d.ToString("yyyy-MM-dd"), mi = d.ToString("yyyy-MM"); if (nowyStart) s.Karty.Clear();
                foreach (var (id, wifi, o, w) in k)
                {
                    bool byla = s.Karty.TryGetValue(id, out var l); long po = byla && o >= l.O ? o - l.O : o, pw = byla && w >= l.W ? w - l.W : w; s.Karty[id] = new Licznik { O = o, W = w }; if (pierwszy || po + pw == 0) continue;   // licznik cofnięty = karta ruszyła od zera
                    if (!s.Dni.TryGetValue(dz, out var a)) s.Dni[dz] = a = new Dzien(); if (!s.Miesiace.TryGetValue(mi, out var b)) s.Miesiace[mi] = b = new Dzien(); a.Dodaj(wifi, po, pw); b.Dodaj(wifi, po, pw);
                }
                s.Start = nr; s.Czas = czas; foreach (var x in s.Dni.Keys.OrderByDescending(x => x, StringComparer.Ordinal).Skip(62).ToList()) s.Dni.Remove(x);
                int t = Environment.TickCount; if (pierwszy || nowyStart || unchecked(t - zapisane) > 900000) Zapisz();   // po awarii i tak dolicza się od ostatniego zapisu
            }
        }
        static void Zapisz()
        {
            zapisane = Environment.TickCount; try { Directory.CreateDirectory(Path.GetDirectoryName(Plik)); var t = Plik + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer().Serialize(s), new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "ruch w sieci"); }
        }
        internal static Dzien Dnia(DateTime d) { lock (_kl) { Wczytaj(); return s.Dni.TryGetValue(d.ToString("yyyy-MM-dd"), out var x) ? Kopia(x) : new Dzien(); } }
        internal static Dzien Miesiaca(DateTime d) { lock (_kl) { Wczytaj(); return s.Miesiace.TryGetValue(d.ToString("yyyy-MM"), out var x) ? Kopia(x) : new Dzien(); } }
        internal static Dzien Razem() { lock (_kl) { Wczytaj(); var r = new Dzien(); foreach (var x in s.Miesiace.Values) { r.Dodaj(true, x.WiFiO, x.WiFiW); r.Dodaj(false, x.KabelO, x.KabelW); } return r; } }
        internal static DateTime Od() { lock (_kl) { Wczytaj(); return DateTime.TryParseExact(s.Od, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : Teraz().Date; } }
        static Dzien Kopia(Dzien x) => new Dzien { WiFiO = x.WiFiO, WiFiW = x.WiFiW, KabelO = x.KabelO, KabelW = x.KabelW };
        // jednostki dziesiętne, takie jak u dostawców internetu
        internal static string Ile(double b) { var j = new[] { "B", "kB", "MB", "GB", "TB" }; int i = 0; while (b >= 999.5 && i < 4) { b /= 1000; i++; } return (i == 0 || b >= 99.5 ? b.ToString("0") : b >= 9.95 || i < 3 ? b.ToString("0.#") : b.ToString("0.##")) + " " + j[i]; }
        internal static string Szybko(double bajtyNaSek) { double b = bajtyNaSek * 8; return b >= 1e9 ? (b / 1e9).ToString("0.0") + " Gb/s" : b >= 1e6 ? (b / 1e6).ToString(b >= 1e8 ? "0" : "0.0") + " Mb/s" : (b / 1e3).ToString("0") + " kb/s"; }
    }
}
