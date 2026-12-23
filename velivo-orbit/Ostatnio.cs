using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌙 co było otwarte przed wyłączeniem komputera: same programy i ich pulpity (Orbit\ostatnio.json), bez tytułów i treści. Przy następnym włączeniu jeden przycisk otwiera je z powrotem - nigdy samo
    sealed partial class Okno
    {
        public sealed class Bylo { public string Id { get; set; } public int Pulpit { get; set; } }
        internal static string PlikOstatnio = Path.Combine(Dziennik.Folder, "ostatnio.json");
        List<Bylo> ostatnio; string notatka, zapisana; DateTime odKiedy; bool notuje = true; readonly Dictionary<string, (int pulpit, DateTime kiedy)> oczekiwane = new Dictionary<string, (int, DateTime)>(StringComparer.OrdinalIgnoreCase);

        List<Bylo> Ostatnio() { if (ostatnio != null) return ostatnio; try { ostatnio = File.Exists(PlikOstatnio) ? new JavaScriptSerializer().Deserialize<List<Bylo>>(File.ReadAllText(PlikOstatnio, Encoding.UTF8)) : null; } catch (Exception ex) { Dziennik.Blad(ex, "ostatnio.json"); } return ostatnio = (ostatnio ?? new List<Bylo>()).Where(b => b?.Id != null).ToList(); }
        // zapis dopiero, gdy nic się nie zmienia od 20 s: przy wyłączaniu komputera programy znikają jeden po drugim i zostałaby pusta lista
        internal void Zanotuj(List<(IntPtr h, string prog)> l, DateTime teraz)
        {
            Ostatnio(); if (!notuje || !U.Wczoraj || czyta || Wszystko.Count == 0) return;
            var b = l.Select(x => (r: Wszystko.FirstOrDefault(r => r.Program && ToSamo(r, x.prog)), p: Pulpit.Gdzie(x.h))).Where(x => x.r != null).GroupBy(x => x.r.Id).Select(g => new Bylo { Id = g.Key, Pulpit = g.First().p }).OrderBy(x => x.Id, StringComparer.Ordinal).ToList();
            var n = string.Join("|", b.Select(x => x.Id + "#" + x.Pulpit)); if (n != notatka) { notatka = n; odKiedy = teraz; return; } if (n == zapisana || (teraz - odKiedy).TotalSeconds < 20) return; zapisana = n;
            try { Directory.CreateDirectory(Dziennik.Folder); File.WriteAllText(PlikOstatnio, new JavaScriptSerializer().Serialize(b), new UTF8Encoding(false)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "ostatnio.json"); }
        }
        internal void KoniecNotowania() => notuje = false;
        internal List<Rzecz> DoOtwarcia() => Ostatnio().Select(b => Wszystko.FirstOrDefault(r => r.Id == b.Id)).Where(r => r != null && !Dziala(r)).ToList();

        StackPanel ostatnioP;
        void PokazOstatnio()
        {
            SchowajOstatnio(); if (!U.Wczoraj) return; SprawdzDziala(); var l = DoOtwarcia(); if (l.Count == 0) return; var b = Przycisk(Tr("Otwórz to, co ostatnio"), 15, OtworzOstatnio, true); b.Height = 44; b.ToolTip = Listwa.Dymek(Nazwy(l));
            var x = Przycisk("×", 18, SchowajOstatnio, false); x.Height = x.Width = 44; x.Padding = new Thickness(0, 0, 0, 3); x.Margin = new Thickness(6, 0, 0, 0); x.ToolTip = Listwa.Dymek(Tr("Nie tym razem")); System.Windows.Automation.AutomationProperties.SetName(x, Tr("Nie tym razem"));
            ostatnioP = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 0, 8) }; ostatnioP.Children.Add(b); ostatnioP.Children.Add(x); Grid.SetRow(ostatnioP, 1); var g = (Grid)pole.Parent; g.Children.Insert(g.Children.IndexOf(pole) + 1, ostatnioP);
        }
        static string Nazwy(List<Rzecz> l) => string.Join(", ", l.Take(6).Select(r => Krotka(r.Nazwa).Split('\n')[0])) + (l.Count > 6 ? " +" + (l.Count - 6) : "");
        void SchowajOstatnio() { if (ostatnioP == null) return; ((Grid)pole.Parent).Children.Remove(ostatnioP); ostatnioP = null; }
        // wszystkie naraz, każdy na swój pulpit
        void OtworzOstatnio()
        {
            SchowajOstatnio(); SprawdzDziala(); var l = DoOtwarcia(); if (l.Count == 0) return; Dzwiek.Graj("program"); Powiedz(Tr("Otwieram: ") + Nazwy(l)); Win.PozwolNaWierzch();
            foreach (var r in l) { var x = r; if (r.Cel != "") oczekiwane[Path.GetFileName(r.Cel)] = (Ostatnio().First(b => b.Id == r.Id).Pulpit, DateTime.Now); Win.Uruchom(r.Otworz, false, p => { if (!string.IsNullOrEmpty(p)) Dispatcher.BeginInvoke(new Action(() => Powiedz(Tr("Nie otwarto: ") + x.Nazwa + ". " + p))); }); }
        }
        // okno programu otwartego z powrotem trafia na pulpit, na którym było
        void NaSwojPulpit(List<(IntPtr h, string prog)> nowe) { foreach (var (h, prog) in nowe) if (oczekiwane.TryGetValue(Path.GetFileName(prog), out var o)) { oczekiwane.Remove(Path.GetFileName(prog)); if ((DateTime.Now - o.kiedy).TotalMinutes < 3 && o.pulpit < Pulpit.Ile) Pulpit.Przenies(h, o.pulpit); } }
    }
}
