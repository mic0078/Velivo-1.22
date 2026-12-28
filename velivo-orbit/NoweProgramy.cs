using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🆕 nowo zainstalowany program (właściciel 2026-12-27): rozpoznany leży od razu na swojej planecie i Orbit o tym mówi, nierozpoznany - Orbit pyta, gdzie go położyć.
    // Znane programy pamięta plik, więc widać też to, co przybyło, gdy Orbit był wyłączony. Program po aktualizacji ma tę samą nazwę albo ten sam plik, więc nowy nie jest
    static class ZnaneProgramy
    {
        static string Plik => Path.Combine(Dziennik.Folder, "znane-programy.txt"); static HashSet<string> znane;
        static IEnumerable<string> Klucze(Rzecz r) { yield return r.Id; yield return "n:" + r.Nazwa.ToLowerInvariant(); if (r.Cel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !r.Argumenty()) yield return "c:" + r.Cel.ToLowerInvariant(); }

        // w wątku odczytu; pierwszy raz zapamiętuje po cichu wszystko, co jest
        internal static List<string> Nowe(List<Rzecz> l, ICollection<string> wlasne)
        {
            var nowe = new List<string>(); bool pierwszy = false;
            try
            {
                if (znane == null) { pierwszy = !File.Exists(Plik); znane = new HashSet<string>(pierwszy ? new string[0] : File.ReadAllLines(Plik, Encoding.UTF8)); }
                bool zmiana = false; foreach (var r in l.Where(r => r.Program && !r.Id.StartsWith("sys:", StringComparison.Ordinal)))
                {
                    var k = Klucze(r).ToList(); bool jest = k.Any(znane.Contains); foreach (var x in k) zmiana |= znane.Add(x); if (!jest && !pierwszy && !wlasne.Contains(r.Otworz) && !Czytnik.Zbedny(r.Nazwa)) nowe.Add(r.Id);
                }
                if (zmiana) { Directory.CreateDirectory(Dziennik.Folder); var t = Plik + ".tmp"; File.WriteAllLines(t, znane, new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(t, Plik, null); else File.Move(t, Plik); }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "znane programy"); }
            return nowe;
        }
    }

    sealed partial class Okno
    {
        const int NaRaz = 8;   // więcej naraz to nie instalacja, tylko np. przywrócony dysk albo nowe konto - wtedy bez pytań
        readonly List<string> nowePytania = new List<string>(), noweGotowe = new List<string>(); DispatcherTimer noweZ;
        void NoweProgramy(List<string> id)
        {
            if (id.Count == 0) return; if (id.Count > NaRaz) { var gdzie = id.Select(i => Wszystko.FirstOrDefault(x => x.Id == i)).Where(r => r != null).Select(U.Miejsce).Distinct().ToList(); Melduj(Meldunki.Nowe, Tr("Nowe programy: ") + id.Count, gdzie.Count == 1 && gdzie[0] != "" ? Tr("Leżą na planecie ") + U.Nazwa(gdzie[0]) : Tr("Wszystkie są na planecie Programy")); return; }
            foreach (var r in id.Select(i => Wszystko.FirstOrDefault(x => x.Id == i)).Where(r => r != null)) (U.Miejsce(r) == "" ? nowePytania : noweGotowe).Add(r.Id);
            if (noweZ == null) { noweZ = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; noweZ.Tick += Dziennik.Pewnie(PokazNowe); } noweZ.Start();
        }
        // instalator bywa jeszcze na wierzchu, więc wiadomość czeka, aż będzie ją widać, a pytanie - aż Kosmos stoi spokojnie przed użytkownikiem
        void PokazNowe()
        {
            if (zamyka || nowePytania.Count + noweGotowe.Count == 0) { noweZ.Stop(); return; } if (powitanie != null || czyta || ciagniete != null) return; bool kosmos = IsActive && WidacKosmos;
            if (noweGotowe.Count > 0)
            {
                if (!kosmos && listwa?.IsVisible != true) return; var l = noweGotowe.Select(i => Wszystko.FirstOrDefault(x => x.Id == i)).Where(r => r != null && U.Miejsce(r) != "").ToList(); noweGotowe.Clear(); if (l.Count == 0) return;
                if (l.Count == 1) Melduj(Meldunki.Nowe, Tr("Nowy program: ") + Krotka(l[0].Nazwa), Tr("Leży na planecie ") + U.Nazwa(U.Miejsce(l[0])), Tr("Pokaż"), () => OtworzMiejsce(U.Miejsce(l[0]))); else Melduj(Meldunki.Nowe, Tr("Nowe programy: ") + l.Count, string.Join(", ", l.Select(r => Krotka(r.Nazwa) + " → " + U.Nazwa(U.Miejsce(r))))); return;
            }
            if (!kosmos || w.T != Typ.Srodek || nakladka.Visibility == Visibility.Visible || dymek.Visibility == Visibility.Visible || meldunek != null) return; var id = nowePytania[0]; nowePytania.RemoveAt(0); var n = Wszystko.FirstOrDefault(x => x.Id == id); if (n == null || U.Miejsce(n) != "") return;
            ZmienKrag(n, Tr("Nowy program: ") + Krotka(n.Nazwa) + "\n" + Tr("Gdzie go położyć?"));
        }
    }
}
