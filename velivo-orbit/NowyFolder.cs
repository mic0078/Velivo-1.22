using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📁 prawdziwy nowy folder na dysku (właściciel 2026-12-23): w otwartym folderze powstaje właśnie w nim; na głównym ekranie i na planecie - na pulpicie Windows, i od razu widać go tam, gdzie został utworzony
    sealed partial class Okno
    {
        static readonly string[] _zajeteNazwy = { "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9" };
        // gdzie powstałby folder; null = z tego ekranu nie ma gdzie
        string GdzieFolder() => w.T == Typ.Folder ? w.Sciezka != null && w.Tresc != null && w.Blad == null && w.Sciezka.Length > 2 && (w.Sciezka[1] == ':' || w.Sciezka.StartsWith(@"\\", StringComparison.Ordinal)) ? w.Sciezka : null
            : w.T == Typ.Srodek || w.T == Typ.Pulpit || w.T == Typ.Miejsce && w.Id != "programy" && w.Id != "dyski" ? cz.Pulpity[0] : null;
        void NowyFolder() { var gdzie = GdzieFolder(); if (gdzie == null) return; var tu = w; Wpisz(Tr("Nazwa folderu"), Tr("Nowy folder"), n => ZrobFolder(tu, gdzie, n), 120); }
        // wybierając, dokąd skopiować albo rozpakować, nowy folder da się zrobić od razu, bez wchodzenia gdziekolwiek; po utworzeniu Orbit wchodzi do niego i zostaje jedno kliknięcie
        void GdzieNowyFolder()
        {
            var l = new List<(string, Action)>(); var rys = new List<string>(); foreach (var r in Czytnik.SkadWziac(true).Where(x => x.Dom == "pliki" && x.Id.StartsWith("skad:", StringComparison.Ordinal))) { l.Add((r.Nazwa, () => Wpisz(Tr("Nowy folder tutaj: ") + r.Nazwa, Tr("Nowy folder"), n => ZrobFolder(w, r.Otworz, n), 120))); rys.Add("folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(r.Nazwa, null)); }
            Krag(Srodek(), Tr("Gdzie zrobić nowy folder?"), l, true, rys.ToArray());
        }
        void ZrobFolder(Widok tu, string gdzie, string nazwa) => ThreadPool.QueueUserWorkItem(_ =>
        {
            string p = null, zle = null; try { zle = UtworzFolder(gdzie, nazwa, out p); } catch (Exception ex) { Dziennik.Blad(ex, "nowy folder"); zle = Tr("Nie udało się: ") + ex.Message; }
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (zle != null) { Powiedz(zle); return; } Dzwiek.Graj("odlozenie"); Zrobione(Tr("Nowy folder gotowy: ") + Path.GetFileName(p) + (tu.T == Typ.Folder ? "" : Tr(" (na pulpicie Windows)")));
                if (tu.T == Typ.Folder && tu.Nowy) { if (w == tu) Otworz(new Rzecz { Id = p.ToLowerInvariant(), Nazwa = Path.GetFileName(p), Otworz = p, Folder = true, Dom = "pliki" }, Srodek()); return; }
                if (tu.T == Typ.Folder) { if (w != tu) return; if (tuDla == tu && szukajTu != null) szukajTu.Text = ""; tu.Obrot = 0; CzytajFolder(tu); return; }
                var id = p.ToLowerInvariant(); U.Usuniete.Remove(id); if (tu.T == Typ.Miejsce) { if (tu.Id == "skroty") { if (!U.Skroty.Contains(id)) U.Skroty.Add(id); } else if (!Uklad.Kolko(tu.Id)) U.Miejsca[id] = tu.Id; else if (U.Kolka.TryGetValue(tu.Id, out var k) && !k.Contains(id)) k.Add(id); } Zapisz(); zmiana.Stop(); zmiana.Start();   // lista odczytuje pulpit na nowo
            }));
        });
        // null = zrobione; inaczej powód słowami. Istniejącego folderu ani pliku nigdy nie rusza
        internal static string UtworzFolder(string gdzie, string nazwa, out string p)
        {
            p = null; nazwa = nazwa.Trim().TrimEnd('.', ' '); if (nazwa == "" || _zajeteNazwy.Contains(nazwa.Split('.')[0].Trim().ToLowerInvariant())) return Tr("Windows nie pozwala na taką nazwę. Wpisz inną."); if (nazwa.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return Tr("W nazwie nie może być żadnego z tych znaków: ") + "\\ / : * ? \" < > |";
            var pr = Paczka.Prywatne(gdzie); if (pr != null) return pr; p = Path.Combine(gdzie, nazwa); if (Directory.Exists(p) || File.Exists(p)) return Tr("Coś o tej nazwie już tu jest. Wpisz inną.");
            try { Directory.CreateDirectory(p); return null; } catch (UnauthorizedAccessException) { return Tr("Windows nie pozwala utworzyć tu folderu."); } catch (IOException ex) { return Tr("Nie udało się: ") + ex.Message; }
        }
    }
}
