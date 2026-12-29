using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🧲 małe okna po swojemu (właściciel 2026-12-25): za pasek przestawiasz, za brzeg zmieniasz wielkość; przy krawędziach ekranu, rogach i innych małych oknach łapie magnes.
    // Upuszczone na inne małe okno - zamieniają się miejscami. To samo w Kosmosie i nad innymi programami: jedno zapamiętane miejsce na każdy róg
    sealed partial class Okno
    {
        // prosto z Windows: okno ucieka spod myszy razem z przeciąganiem, więc położenie liczone względem niego się spóźnia
        struct Mysz { internal int X, Y; } [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out Mysz p); static Point NaEkranie() { GetCursorPos(out var p); return new Point(p.X, p.Y); }
        const double Magnes = 14, MagnesRogu = 44, OdstepM = 8, NajmniejM = 150; bool ruszaMale; double szerRogow; internal double SzerRogow => szerRogow;
        internal const string ZnakWielkosc = "M4,10 H14 V20 H4 Z M8,4 H20 V16", ZnakNaMiejsce = "M4,4 V10 H10 M4.6,9.5 A8,8 0 1 1 4.5,15";
        // gdzie rysowane są małe okna: Kosmos albo cały ekran (wtedy każde jest osobnym oknem Windows)
        internal sealed class Scena { internal Rect Obszar; internal Func<double> Skala; internal Func<int, Rect> Domyslne; internal Func<Rect> Gdzie; internal Func<Dictionary<int, (Rect r, MaleOkno m)>> Inne; internal Action<Rect> Ustaw; }

        // oba dolne tak samo nisko; to podpis Velivo Labs ustępuje im miejsca (właściciel 2026-12-25)
        static Rect WRogu(int n, double s, double ks, double W, double H, double bok) { double h = WysokoscM(s, ks); return new Rect(n >= PrawyDolny ? W - s - 8 - bok : 8 + bok, n == LewyGorny || n == PrawyGorny ? 6 : H - h - 8, s, h); }
        Rect ObszarKosmosu() => new Rect(8 + BokKosmosu, 6, Math.Max(0, pole.ActualWidth - 16 - 2 * BokKosmosu), Math.Max(0, pole.ActualHeight - 14));
        internal Dictionary<int, (Rect r, MaleOkno m)> InneOkna(int nr) => oknaRogow.Where(x => x.Key != nr).ToDictionary(x => x.Key, x => (x.Value.Gdzie, x.Value.M));
        // połowa ekranu ma osobne własne miejsca: to z całego ekranu wypadało na środku kuli (właściciel 2026-12-29)
        string MiejsceKl(int nr) => nr + (polowa >= 0 ? "p" : "");
        MiejsceOkna Moje(int nr) => U.MaleMiejsca.TryGetValue(MiejsceKl(nr), out var m) && m != null && m.Wlasne ? m : null;
        Rect GdzieWRogu(int nr, double ks) { var d = MiejsceWRogu(nr, ks); if (polowa >= 0 && d.IsEmpty) d = WRogu(nr, NajmniejM, ks, pole.ActualWidth, pole.ActualHeight, BokKosmosu); if (Moje(nr) == null) return d; return Ulozone(nr, d.IsEmpty ? WRogu(nr, 190, ks, pole.ActualWidth, pole.ActualHeight, BokKosmosu) : d, ObszarKosmosu(), ks); }
        // największa szerokość, przy której całe okno mieści się w obszarze
        static double NajwiecejM(Rect ob, double ks) => Math.Max(NajmniejM, Math.Min(ob.Width * 0.6, (ob.Height - PasekM - BrzegM) * ks + 2 * BrzegM));
        internal Rect Ulozone(int nr, Rect d, Rect ob, double ks)
        {
            var m = Moje(nr); if (m == null) return d; double w = m.W > 0 ? Math.Max(NajmniejM, Math.Min(NajwiecejM(ob, ks), m.W)) : d.Width, h = WysokoscM(w, ks);
            double x = m.X is double a ? ob.X + a * (ob.Width - w) : nr >= PrawyDolny ? d.Right - w : d.X, y = m.Y is double b ? ob.Y + b * (ob.Height - h) : nr == LewyGorny || nr == PrawyGorny ? d.Y : d.Bottom - h; return Wewnatrz(new Rect(x, y, w, h), ob);
        }
        static Rect Wewnatrz(Rect r, Rect ob) => new Rect(Math.Max(ob.X, Math.Min(ob.Right - r.Width, r.X)), Math.Max(ob.Y, Math.Min(ob.Bottom - r.Height, r.Y)), r.Width, r.Height);

        // bez przeciągania: każde kliknięcie większe, po największym znowu zwykłe
        void InnaWielkosc(int nr)
        {
            if (!rogi.TryGetValue(nr, out var h)) return; var k = MiejsceKl(nr); var byl = Moje(nr); double z = szerRogow > 0 ? szerRogow : 190, w = byl?.W > 0 ? byl.W : z, max = NajwiecejM(ObszarKosmosu(), Miniatura.Ksztalt(h)); var kroki = new[] { z * 1.4, z * 1.9 }.Select(x => Math.Min(max, x)).ToList();
            double n = kroki.FirstOrDefault(x => x > w + 6); if (byl == null) U.MaleMiejsca[k] = byl = new MiejsceOkna { Wlasne = true }; byl.W = n; if (n == 0 && byl.X == null) U.MaleMiejsca.Remove(k); Zapisz(); Dzwiek.Graj("menu"); NowoRogi();
        }

        // magnes: krawędzie i środek obszaru, krawędzie innych małych okien (równo albo obok); zwraca przesunięcie, 0 = nic blisko
        static double Przyciagnij(double od, double dl, double a, double b, IEnumerable<(double a, double b)> inne)
        {
            var cele = new List<double> { a, b - dl, (a + b - dl) / 2 }; foreach (var x in inne) { cele.Add(x.a); cele.Add(x.b - dl); cele.Add(x.b + OdstepM); cele.Add(x.a - dl - OdstepM); }
            double d = cele.Select(c => c - od).OrderBy(Math.Abs).First(); return Math.Abs(d) <= Magnes ? d : 0;
        }
        internal Rect ZMagnesem(Rect r, Scena s, int nr, IEnumerable<Rect> inne)
        {
            for (int n = 0; n < NazwyRogow.Length; n++) if (n == nr || !rogi.ContainsKey(n)) { var d = NaRog(s, n, r); if (Math.Abs(d.X - r.X) <= MagnesRogu && Math.Abs(d.Y - r.Y) <= MagnesRogu) return d; }
            var l = inne.ToList(); r.X += Przyciagnij(r.X, r.Width, s.Obszar.X, s.Obszar.Right, l.Select(o => (o.X, o.Right))); r.Y += Przyciagnij(r.Y, r.Height, s.Obszar.Y, s.Obszar.Bottom, l.Select(o => (o.Y, o.Bottom))); return Wewnatrz(r, s.Obszar);
        }
        // to samo okno (także powiększone) przystawione do rogu
        static Rect NaRog(Scena s, int n, Rect r) { var d = s.Domyslne(n); return Wewnatrz(new Rect(n >= PrawyDolny ? d.Right - r.Width : d.X, n == LewyGorny || n == PrawyGorny ? d.Y : d.Bottom - r.Height, r.Width, r.Height), s.Obszar); }
        // bok: -1 lewy, 1 prawy; pion: -1 górny, 1 dolny; kształt programu zostaje. Magnes do zwykłej wielkości i do wielkości innych małych okien
        internal static Rect ZaBrzeg(Rect r, int bok, int pion, Vector d, Scena s, double ks, IEnumerable<double> szerokosci)
        {
            bool prawy = bok != 0 ? bok < 0 : r.X + r.Width / 2 > s.Obszar.X + s.Obszar.Width / 2, dolny = pion != 0 ? pion < 0 : r.Y + r.Height / 2 > s.Obszar.Y + s.Obszar.Height / 2;   // ten brzeg stoi w miejscu
            double w = bok != 0 ? r.Width + bok * d.X : (r.Height + pion * d.Y - PasekM - BrzegM) * ks + 2 * BrzegM; foreach (var x in szerokosci.OrderBy(x => Math.Abs(x - w)).Take(1)) if (Math.Abs(x - w) <= 10) w = x;
            double wys = dolny ? r.Bottom - s.Obszar.Y : s.Obszar.Bottom - r.Y; w = Math.Max(NajmniejM, Math.Min(w, Math.Min(NajwiecejM(s.Obszar, ks), Math.Min(prawy ? r.Right - s.Obszar.X : s.Obszar.Right - r.X, (wys - PasekM - BrzegM) * ks + 2 * BrzegM)))); double h = WysokoscM(w, ks);
            return new Rect(prawy ? r.Right - w : r.X, dolny ? r.Bottom - h : r.Y, w, h);
        }

        internal void Ruchome(MaleOkno m, int nr, Scena s)
        {
            var ra = m.Rama; Point od = default(Point); Rect start = default(Rect); int bok = 0, pion = 0; bool trzyma = false, ruszyl = false; MaleOkno cel = null; int celNr = -1;
            // -1/0/1 w bok i w pionie = brzeg; pasek = przestawianie; obraz = nic (kliknięcie przywraca program)
            (int b, int p, bool pas) Gdzie(Point p) { int b = p.X < 8 ? -1 : p.X > ra.ActualWidth - 8 ? 1 : 0, v = p.Y < 5 ? -1 : p.Y > ra.ActualHeight - 8 ? 1 : 0; return (b, v, b == 0 && v == 0 && p.Y <= PasekM + 2); }
            Cursor Kursor(int b, int v) => b == 0 ? Cursors.SizeNS : v == 0 ? Cursors.SizeWE : b == v ? Cursors.SizeNWSE : Cursors.SizeNESW;
            void Cel(MaleOkno x, int n) { if (cel == x) return; if (cel != null) cel.Rama.BorderBrush = Oprawa.Obwod; cel = x; celNr = n; if (cel != null) cel.Rama.BorderBrush = PanelWindows.Barwa(Zol); }
            ra.PreviewMouseMove += (q, e) =>
            {
                if (!trzyma) { var g = Gdzie(e.GetPosition(ra)); bool brzeg = g.b != 0 || g.p != 0; ra.ForceCursor = brzeg; ra.Cursor = brzeg ? Kursor(g.b, g.p) : null; } else e.Handled = true;
            };
            // zegar zamiast zdarzeń ruchu: okno jedzie razem z myszą, więc jej położenie względem niego się nie zmienia i WPF takie ruchy pomija
            var z = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) }; Point bylo = default(Point); z.Tick += Dziennik.Pewnie(Krok);
            void Krok()
            {
                var teraz = NaEkranie(); if (!trzyma || teraz == bylo) return; bylo = teraz; var d = (teraz - od) / s.Skala(); if (!ruszyl && d.Length < 4) return; ruszyl = true; var inne = s.Inne();
                if (bok != 0 || pion != 0) { s.Ustaw(ZaBrzeg(start, bok, pion, d, s, m.Ksztalt, inne.Values.Select(x => x.r.Width).Concat(new[] { s.Domyslne(nr).Width }))); return; }
                var r = Wewnatrz(new Rect(start.X + d.X, start.Y + d.Y, start.Width, start.Height), s.Obszar); var sr = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); var nad = inne.Where(x => x.Value.r.Contains(sr)).Select(x => (KeyValuePair<int, (Rect r, MaleOkno m)>?)x).FirstOrDefault();
                Cel(nad?.Value.m, nad?.Key ?? -1); s.Ustaw(cel != null ? r : ZMagnesem(r, s, nr, inne.Values.Select(x => x.r)));
            }
            ra.PreviewMouseLeftButtonDown += (q, e) =>
            {
                for (var x = e.OriginalSource as DependencyObject; x != null && x != ra; x = x is Visual ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x)) if (x is Kolo) return;
                var g = Gdzie(e.GetPosition(ra)); if (g.b == 0 && g.p == 0 && !g.pas) return; e.Handled = true; bok = g.b; pion = g.p; od = NaEkranie(); start = s.Gdzie(); ruszyl = false; trzyma = ruszaMale = ra.CaptureMouse(); if (trzyma) { bylo = od; z.Start(); }
            };
            ra.PreviewMouseLeftButtonUp += (q, e) => { if (!trzyma) return; e.Handled = true; Krok(); Pusc(); };
            ra.LostMouseCapture += (q, e) => { if (e.OriginalSource == ra) Pusc(); };
            void Pusc()
            {
                if (!trzyma) return; trzyma = ruszaMale = false; z.Stop(); ra.ReleaseMouseCapture(); int na = celNr; Cel(null, -1); if (!ruszyl) return; Dzwiek.Graj("odlozenie");
                Dispatcher.BeginInvoke(new Action(() => { if (na >= 0) PrzestawRog(nr, na); else ZapamietajMiejsce(nr, s.Gdzie(), s, bok != 0 || pion != 0); }));
            }
        }
        // upuszczone: w rogu - zwykłe miejsce tego rogu; gdzie indziej - własne, przypisane do najbliższego wolnego rogu
        internal void ZapamietajMiejsce(int nr, Rect r, Scena s, bool wielkosc)
        {
            if (!rogi.ContainsKey(nr)) return; bool Tu(int n) { var d = NaRog(s, n, r); return Math.Abs(d.X - r.X) < 1.5 && Math.Abs(d.Y - r.Y) < 1.5; }
            var sr = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); bool prawo = sr.X > s.Obszar.X + s.Obszar.Width / 2, dol = sr.Y > s.Obszar.Y + s.Obszar.Height / 2; int na = prawo ? dol ? PrawyDolny : PrawyGorny : dol ? LewyDolny : LewyGorny; if (na != nr && (wielkosc || rogi.ContainsKey(na))) na = nr;
            var byl = Moje(nr); double w = wielkosc ? Math.Abs(r.Width - s.Domyslne(nr).Width) < 1 ? 0 : r.Width : byl?.W ?? 0; bool wRogu = Tu(na);
            if (na != nr) U.MaleMiejsca.Remove(MiejsceKl(nr)); double lx = s.Obszar.Width - r.Width, ly = s.Obszar.Height - r.Height;
            if (wRogu && w == 0) { if (na == nr && U.MaleMiejsca.TryGetValue(MiejsceKl(nr), out var m)) m.Wlasne = false; else U.MaleMiejsca.Remove(MiejsceKl(na)); }
            else U.MaleMiejsca[MiejsceKl(na)] = new MiejsceOkna { Wlasne = true, W = w, X = wRogu ? (double?)null : lx > 0 ? (r.X - s.Obszar.X) / lx : 0, Y = wRogu ? (double?)null : ly > 0 ? (r.Y - s.Obszar.Y) / ly : 0 };
            Zapisz(); PrzestawRog(nr, na);
        }
    }
}
