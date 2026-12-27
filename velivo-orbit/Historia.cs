using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🕘 ostatnie miejsca (właściciel 2026-12-23): planety, księżyce i foldery, w których użytkownik był. Przycisk na dolnym pasku obok „Kosmos”.
    // Zapis przy okazji innych zmian i na koniec, nie przy każdym wejściu
    sealed partial class Okno
    {
        const int HistoriaNaj = 16; bool historiaNowa;
        static string KluczHistorii(Widok v) => v.Wybor != null || v.Lit != null ? null : v.T == Typ.Miejsce ? "m:" + v.Id : v.T == Typ.Folder && v.Sciezka != null ? "f:" + v.Sciezka + "|" + v.Tytul : v.T == Typ.Zarzadca ? "z:" : v.T == Typ.Kosz ? "k:" : v.T == Typ.WTle ? "t:" : v.T == Typ.Dostosuj && v.Id != "*" ? "o:" + v.Id : null;
        void DoHistorii(string k)
        {
            if (k == null || U.Historia.Count > 0 && U.Historia[0] == k) return;
            string bez(string x) => x.Split('|')[0]; U.Historia.RemoveAll(x => string.Equals(bez(x), bez(k), StringComparison.OrdinalIgnoreCase)); U.Historia.Insert(0, k); if (U.Historia.Count > HistoriaNaj) U.Historia.RemoveRange(HistoriaNaj, U.Historia.Count - HistoriaNaj); historiaNowa = true;
        }
        internal void ZapiszHistorie() { if (!historiaNowa) return; historiaNowa = false; U.Zapisz(); }
        internal void OstatnieMiejsca() => OstatnieMiejsca(true);
        void OstatnieMiejsca(bool dzwiek)
        {
            Zrobil(Rada.Ostatnie); var tu = KluczHistorii(w); var l = new List<(string, Action)>(); var rys = new List<string>(); var klucze = new List<string>(); string kl = null; void D(string t, string r, Action a) { l.Add((t, a)); rys.Add(r); klucze.Add(kl); } var sa = new HashSet<string>(U.Kregi(Wszystko).Concat(U.KolejKolek).Concat(U.Ukryte)) { "programy" };
            foreach (var k in U.Historia.Where(x => x != tu))
            {
                if (l.Count == 8) break; kl = k; var r = k.Substring(2); if (k[0] == 'm') { if (sa.Contains(r)) D(U.Nazwa(r), RysunekDla(r), () => OtworzMiejsce(r)); }
                else if (k[0] == 'f') { int i = r.LastIndexOf('|'); if (i < 0) continue; string s = r.Substring(0, i), n = r.Substring(i + 1); D(n == "" ? s : n, s.Length <= 3 ? "dyski" : "folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(n, null), () => Wejdz(new Widok { T = Typ.Folder, Tytul = n, Sciezka = s }, null)); }
                else if (k[0] == 'z') D(Tr("Zarządca plików"), "zarzadca", () => OtworzZarzadce()); else if (k[0] == 'k') D(Tr("Kosz"), RysunekKosza, () => OtworzKosz(null)); else if (k[0] == 't') D(Tr("Daleka galaktyka"), "o-wiecej", ProgramyWTle); else if (k[0] == 'o') { var g = _grupyUstawien.FirstOrDefault(x => x.id == r); D(Tr(g.nazwa ?? "Ustawienia"), g.rys ?? "u-panel", () => OtworzUstawienia(g.id ?? "", null)); }
            }
            if (l.Count == 0) { ZamknijNakladke(); Powiedz(Tr("Tu pojawią się odwiedzone miejsca")); return; } kl = null; D(Tr("Wyczyść"), "u-usuniete", () => { U.Historia.Clear(); historiaNowa = false; Zapisz(); Powiedz(Tr("Historia miejsc jest pusta")); });
            Krag(new Point(0, Ekran.ActualHeight), Tr("Ostatnie miejsca"), l, dzwiek, rys.ToArray()); var kola = nakladka.Children.OfType<Kolo>().ToList(); for (int i = 0; i < kola.Count; i++) if (klucze[i] != null) ZdejmijNaNajechanie(kola[i], klucze[i]);
        }
        // ✕ przy kuli pod myszą zdejmuje tylko to jedno miejsce z ostatnich (właściciel 2026-12-24); samo miejsce zostaje
        void ZdejmijNaNajechanie(Kolo k, string klucz)
        {
            Kolo x = null; void Schowaj() { if (x == null || k.IsMouseOver || x.IsMouseOver) return; nakladka.Children.Remove(x); x = null; }
            k.MouseEnter += (s, e) =>
            {
                if (x != null) return; double d = Math.Max(30, k.D * 0.24); x = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(Tr("Zdejmij z ostatnich")), Focusable = false, Content = new System.Windows.Shapes.Path { Data = System.Windows.Media.Geometry.Parse("M0,0L11,11M11,0L0,11"), Stroke = Kolo.Napis, StrokeThickness = 2.2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                System.Windows.Automation.AutomationProperties.SetName(x, Tr("Zdejmij z ostatnich")); System.Windows.Controls.Panel.SetZIndex(x, 6); x.Postaw(nakladka, new Point(k.Srodek.X + k.D * 0.36, k.Srodek.Y - k.D * 0.36)); x.MouseLeave += (q, z) => Schowaj();
                x.Click += (q, z) => { U.Historia.Remove(klucz); historiaNowa = true; Dzwiek.Graj("odlozenie"); OstatnieMiejsca(false); };
            };
            k.MouseLeave += (s, e) => Schowaj();
        }
    }
}
