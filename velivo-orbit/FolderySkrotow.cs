using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📂 foldery, w których użytkownik trzyma skróty (właściciel 2026-12-28: „dodaj też foldery po skrótach”). Orbit czyta je tak jak pulpit, a planetę wskazuje użytkownik, więc niczego nie trzeba zgadywać: folder ze skrótami do gier to same gry
    static class SkrotyZFolderu
    {
        const int Glebokosc = 3, Najwiecej = 1500;   // ktoś może wskazać cały dysk
        internal static List<string> Pliki(string folder)
        {
            var l = new List<string>(); void Czytaj(string f, int poziom)
            {
                try { foreach (var p in Directory.EnumerateFiles(f)) { if (l.Count >= Najwiecej) return; if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) l.Add(p); } if (poziom < Glebokosc) foreach (var d in new DirectoryInfo(f).EnumerateDirectories()) if ((d.Attributes & FileAttributes.ReparsePoint) == 0) Czytaj(d.FullName, poziom + 1); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "folder ze skrótami"); }
            }
            if (Directory.Exists(folder)) Czytaj(folder, 0); return l;
        }
    }

    sealed partial class Okno
    {
        bool cichyOdczyt;   // sto gier z wskazanego folderu to nie sto nowych programów
        static string SciezkaFolderu(Rzecz r) => r.Cel != "" ? r.Cel : r.Otworz;
        // tylko planety: księżyc i ulubione trzymają pojedyncze rzeczy
        bool PlanetaNaFolder(string m) => m != "" && m != "skroty" && m != "programy" && m != "dyski" && m != DoSzybkich && m != DoNarzedzi && !Uklad.Kolko(m);
        void WskazFolderSkrotow(string m) { Ukladaj(false); Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Który folder ze skrótami?"), Kazdy = true, Cel = true, Tak = Tr("Ten folder"), Wybor = f => { if (!f.Folder) return; while (droga.Count > 0 && (w.Kazdy || w.T == Typ.Dodaj)) w = droga.Pop(); Rysuj(null, true); if (m == null) PlanetaDlaFolderu(SciezkaFolderu(f)); else PoliczSkroty(SciezkaFolderu(f), n => { if (n == 0) Melduj(Meldunki.Blad, Tr("Nic nie dodane"), Tr("W tym folderze nie ma skrótów do programów")); else DodajFolderSkrotow(SciezkaFolderu(f), m, n); }); } }, null); }
        void PlanetaDlaFolderu(string f) => Krag(Srodek(), Tr("Na której planecie pokazać te programy?"), U.Kregi(Wszystko).Union(new[] { "gry" }.Where(x => !U.Ukryte.Contains(x))).Where(PlanetaNaFolder).Select(x => (U.Nazwa(x), (Action)(() => PoliczSkroty(f, n => { if (n == 0) Melduj(Meldunki.Blad, Tr("Nic nie dodane"), Tr("W tym folderze nie ma skrótów do programów")); else DodajFolderSkrotow(f, x, n); })))).ToList());
        void PoliczSkroty(string f, Action<int> po) => ThreadPool.QueueUserWorkItem(_ => { int n = 0; try { n = SkrotyZFolderu.Pliki(f).Count(p => !Czytnik.Zbedny(Path.GetFileNameWithoutExtension(p))); } catch (Exception ex) { Dziennik.Blad(ex, "folder ze skrótami"); } Dispatcher.BeginInvoke(new Action(() => po(n))); });
        void DodajFolderSkrotow(string f, string m, int ile)
        {
            foreach (var k in U.FolderySkrotow.Keys.Where(k => k.Equals(f, StringComparison.OrdinalIgnoreCase)).ToList()) U.FolderySkrotow.Remove(k); U.FolderySkrotow[f] = m; ZmienioneFoldery(); Melduj(Meldunki.Gotowe, Tr("Skróty z folderu ") + NazwaFolderu(f), Tr("Skróty: ") + ile + " · " + Tr("planeta ") + U.Nazwa(m), Tr("Pokaż"), () => OtworzMiejsce(m));
        }
        void ZmienioneFoldery() { cichyOdczyt = true; Dzwiek.Graj("odlozenie"); Zapisz(); foreach (var n in nasluch) n.Dispose(); nasluch.Clear(); Nasluchuj(); Wczytaj(); }
        // folder położony na planecie: sam folder czy to, co w nim leży?
        bool PytajOFolder(Rzecz r, string m)
        {
            if (!r.Folder || !PlanetaNaFolder(m) || r.Id.StartsWith("sys:", StringComparison.Ordinal)) return false; var f = SciezkaFolderu(r); if (f.Length <= 3 || U.FolderySkrotow.Keys.Any(k => k.Equals(f, StringComparison.OrdinalIgnoreCase))) return false;
            PoliczSkroty(f, n => { if (n < 2) { Przenies(r, m, true); return; } Krag(Srodek(), Tr("Skróty: ") + n + "\n" + Tr("Co dodać?"), new List<(string, Action)> { (Tr("Programy z folderu"), () => DodajFolderSkrotow(f, m, n)), (Tr("Sam folder"), () => Przenies(r, m, true)) }, true, "programy", "pliki"); }); return true;
        }
        void ListaFolderowSkrotow()
        {
            var l = U.FolderySkrotow.OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase).ToList(); if (l.Count == 0) { WskazFolderSkrotow(null); return; } var m = l.Select(x => (NazwaFolderu(x.Key) + (x.Value == "" ? "" : ": " + U.Nazwa(x.Value)), (Action)(() => FolderSkrotow(x.Key)))).ToList(); m.Add((Tr("Dodaj folder"), () => WskazFolderSkrotow(null)));
            Krag(Srodek(), Tr("Foldery ze skrótami"), m, true, l.Select(x => "pliki").Concat(new[] { "folder:" + U.Foldery + ":+" }).ToArray());
        }
        void FolderSkrotow(string f) => Krag(Srodek(), f, new List<(string, Action)> { (Tr("Otwórz"), () => DoFolderu(f)), (Tr("Inna planeta"), () => PlanetaDlaFolderu(f)), (Tr("Przestań czytać"), () => Pytanie(Tr("Przestać czytać folder ") + NazwaFolderu(f) + Tr("? Programy z niego zejdą z planety, na komputerze nic się nie zmieni."), Tr("Przestań"), () => { U.FolderySkrotow.Remove(f); BazaProgramow.ZapomnijFolder(f); ZmienioneFoldery(); Zrobione(NazwaFolderu(f), Tr(" nie jest już czytany")); })) }, true, "o-otworz", "o-planeta", "o-zdejmij");
    }
}
