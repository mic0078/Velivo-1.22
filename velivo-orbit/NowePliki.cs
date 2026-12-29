using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📥 „Nowe pliki” na planecie Pliki (właściciel 2026-12-29: „to powinno moje pliki też uwzględniać”, makieta zatwierdzona): to, co Orbit przed chwilą spakował, rozpakował albo skopiował, i ostatnie rzeczy z folderu Pobrane.
    // Sam podgląd: nic się nie przenosi, dysku nikt nie przeszukuje. Pliki sprawdza wątek w tle, więc odłączony dysk niczego nie zatrzymuje, a to, czego już nie ma, znika z listy
    sealed partial class Okno
    {
        const string PlanetaPlikow = "pliki"; const int NowychNaj = 12, DniPobranych = 14, DniSwoich = 30; List<(Rzecz r, string jak, DateTime kiedy)> nowe1 = new List<(Rzecz, string, DateTime)>(); bool noweCzyta; int noweO; string noweStan = "";
        bool NaPlikach => w.T == Typ.Miejsce && w.Id == PlanetaPlikow && w.Lit == null;
        void ZanotujNowy(string plik, string jak)
        {
            if (string.IsNullOrEmpty(plik)) return; U.NowePliki.RemoveAll(x => x.EndsWith("|" + plik, StringComparison.OrdinalIgnoreCase)); U.NowePliki.Insert(0, jak + "|" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + plik); if (U.NowePliki.Count > 30) U.NowePliki.RemoveRange(30, U.NowePliki.Count - 30); U.NoweUkryte.RemoveAll(x => x.Equals(plik, StringComparison.OrdinalIgnoreCase)); Zapisz(); noweO = 0; if (NaPlikach) SprawdzNowe();
        }
        // najwyżej raz na 4 sekundy i tylko wtedy, gdy ta planeta jest na ekranie
        void SprawdzNowe()
        {
            if (noweCzyta || noweO != 0 && unchecked(Environment.TickCount - noweO) < 4000) return; noweCzyta = true; noweO = Environment.TickCount | 1; var swoje = U.NowePliki.ToList(); var ukryte = new HashSet<string>(U.NoweUkryte, StringComparer.OrdinalIgnoreCase);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var l = new List<(string plik, string jak, DateTime kiedy, bool folder)>();
                try
                {
                    foreach (var x in swoje) { var c = x.Split(new[] { '|' }, 3); if (c.Length != 3 || !long.TryParse(c[1], out var t) || t < 0 || t > DateTime.MaxValue.Ticks || new DateTime(t) < DateTime.Now.AddDays(-DniSwoich) || ukryte.Contains(c[2])) continue; bool f = Directory.Exists(c[2]); if (f || File.Exists(c[2])) l.Add((c[2], c[0], new DateTime(t), f)); }
                    var po = SpisPlikow.Pobrane(); if (Directory.Exists(po)) foreach (var i in new DirectoryInfo(po).EnumerateFileSystemInfos().Take(5000).Where(i => (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !Niegotowy(i.Name) && i.CreationTime > DateTime.Now.AddDays(-DniPobranych) && !ukryte.Contains(i.FullName)).OrderByDescending(i => i.CreationTime).Take(NowychNaj)) if (!l.Any(x => x.plik.Equals(i.FullName, StringComparison.OrdinalIgnoreCase))) l.Add((i.FullName, "pobrane", i.CreationTime, (i.Attributes & FileAttributes.Directory) != 0));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException) { Dziennik.Blad(ex, "nowe pliki"); }
                l = l.OrderByDescending(x => x.kiedy).Take(NowychNaj).ToList();
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    noweCzyta = false; var s = string.Join("|", l.Select(x => x.plik + x.jak + x.kiedy.Ticks)); if (s == noweStan || zamyka) return; noweStan = s; var byly = nowe1.ToDictionary(x => x.r.Id, x => x.r);
                    nowe1 = l.Select(x => { var id = x.plik.ToLowerInvariant(); if (!byly.TryGetValue(id, out var r)) r = new Rzecz { Id = id, Nazwa = Path.GetFileName(x.plik), Otworz = x.plik, Folder = x.folder }; r.Ostatnio = r.Dodano = x.kiedy; r.Ile = 1; return (r, x.jak, x.kiedy); }).ToList(); if (NaPlikach && ciagniete == null && nakladka.Visibility != System.Windows.Visibility.Visible) Rysuj(null, false);
                }));
            });
        }
        // przeglądarka jeszcze pobiera
        static bool Niegotowy(string n) => n.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".part", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".partial", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".download", StringComparison.OrdinalIgnoreCase);
        // to, co leży już na planecie na stałe, nie stoi tam drugi raz
        List<Punkt> PunktyNowe(int ile) { SprawdzNowe(); return nowe1.Where(x => !NaStale(x.r)).Take(ile).Select(x => new Punkt { R = x.r, Pod = Tr(x.jak) + " · " + KiedyNowy(x.kiedy), A = p => Otworz(x.r, p) }).ToList(); }
        bool NaStale(Rzecz r) => Wszystko.Any(x => x.Id == r.Id && U.Lezy(x, PlanetaPlikow));
        static string KiedyNowy(DateTime t) { int d = (DateTime.Today - t.Date).Days; return (DateTime.Now - t).TotalMinutes < 10 ? Tr("teraz") : d <= 0 ? Tr("dzisiaj") : d == 1 ? Tr("wczoraj") : t.ToString("d MMMM", CultureInfo.GetCultureInfo(En ? "en-GB" : "pl-PL")); }
        bool JestNowy(Rzecz r) => r != null && NaPlikach && nowe1.Any(x => x.r == r);
        void MenuNowego(Rzecz r, System.Windows.Point p) => Krag(p, r.Nazwa, new List<(string, Action)>
        {
            (Tr("Otwórz"), () => Otworz(r, p)), (Tr("Pokaż, gdzie leży"), () => PokazWZarzadcy(Path.GetDirectoryName(r.Otworz), r.Otworz)), (Tr("Połóż na planecie"), () => Przenies(new Rzecz { Id = r.Id, Nazwa = r.Nazwa, Otworz = r.Otworz, Folder = r.Folder }, PlanetaPlikow)),
            (Tr("Nie pokazuj tutaj"), () => { U.NoweUkryte.Insert(0, r.Otworz); if (U.NoweUkryte.Count > 200) U.NoweUkryte.RemoveRange(200, U.NoweUkryte.Count - 200); nowe1.RemoveAll(x => x.r == r); noweO = 0; Zapisz(); Rysuj(null, false); Zrobione(r.Nazwa, Tr(" zniknęło z Nowych plików. Na dysku zostaje")); })
        }, r.Ikona, PlikRzeczy(r));
    }
}
