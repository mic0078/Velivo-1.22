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
        static string KluczHistorii(Widok v) => v.Wybor != null || v.Lit != null ? null : v.T == Typ.Miejsce ? "m:" + v.Id : v.T == Typ.Folder && v.Sciezka != null ? "f:" + v.Sciezka + "|" + v.Tytul : v.T == Typ.Kosz ? "k:" : v.T == Typ.WTle ? "t:" : v.T == Typ.Dostosuj ? "o:" : null;
        void DoHistorii(string k)
        {
            if (k == null || U.Historia.Count > 0 && U.Historia[0] == k) return;
            string bez(string x) => x.Split('|')[0]; U.Historia.RemoveAll(x => string.Equals(bez(x), bez(k), StringComparison.OrdinalIgnoreCase)); U.Historia.Insert(0, k); if (U.Historia.Count > HistoriaNaj) U.Historia.RemoveRange(HistoriaNaj, U.Historia.Count - HistoriaNaj); historiaNowa = true;
        }
        internal void ZapiszHistorie() { if (!historiaNowa) return; historiaNowa = false; U.Zapisz(); }
        internal void OstatnieMiejsca()
        {
            Zrobil(Rada.Ostatnie);             var tu = KluczHistorii(w); var l = new List<(string, Action)>(); var rys = new List<string>(); void D(string t, string r, Action a) { l.Add((t, a)); rys.Add(r); } var sa = new HashSet<string>(U.Kregi(Wszystko).Concat(U.KolejKolek).Concat(U.Ukryte)) { "programy" };
            foreach (var k in U.Historia.Where(x => x != tu))
            {
                if (l.Count == 8) break; var r = k.Substring(2); if (k[0] == 'm') { if (sa.Contains(r)) D(U.Nazwa(r), RysunekDla(r), () => OtworzMiejsce(r)); }
                else if (k[0] == 'f') { int i = r.LastIndexOf('|'); if (i < 0) continue; string s = r.Substring(0, i), n = r.Substring(i + 1); D(n == "" ? s : n, s.Length <= 3 ? "dyski" : "folder:" + U.Foldery + ":" + WygladFolderow.Rodzaj(n, null), () => Wejdz(new Widok { T = Typ.Folder, Tytul = n, Sciezka = s }, null)); }
                else if (k[0] == 'k') D(Tr("Kosz"), RysunekKosza, () => OtworzKosz(null)); else if (k[0] == 't') D(Tr("W tle"), "o-wiecej", ProgramyWTle); else if (k[0] == 'o') D(Tr("Ustawienia"), "u-panel", () => Wejdz(new Widok { T = Typ.Dostosuj, Tytul = Tr("Ustawienia") }, null));
            }
            if (l.Count == 0) { Powiedz(Tr("Tu pojawią się odwiedzone miejsca")); return; } D(Tr("Wyczyść"), "u-usuniete", () => { U.Historia.Clear(); historiaNowa = false; Zapisz(); Powiedz(Tr("Historia miejsc jest pusta")); });
            Krag(new Point(0, Ekran.ActualHeight), Tr("Ostatnie miejsca"), l, true, rys.ToArray());
        }
    }
}
