using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌌 dwa układy, w których miejsce mówi, jak często i kiedy coś było używane (makiety 7 i 9, właściciel 2026-12-23)
    sealed partial class Okno
    {
        // księżyc jest tak świeży jak to, co w nim leży
        Func<Punkt, (int ile, DateTime kiedy)> Uzycie()
        {
            var pam = new Dictionary<string, (int, DateTime)>(); return x =>
            {
                if (x.R != null) return (x.R.Ile, x.R.Ostatnio); if (x.Miejsce == null) return (0, default); if (pam.TryGetValue(x.Miejsce, out var g)) return g;
                var l = Wszystko.Where(r => U.Lezy(r, x.Miejsce)).ToList(); return pam[x.Miejsce] = l.Count == 0 ? (0, default) : (l.Max(r => r.Ile), l.Max(r => r.Ostatnio));
            };
        }
        // jedna kula z pełną obsługą: klik, menu, przeciąganie, ikona, obwódka działającego
        Kolo Kula(Punkt p, double d, Point m, Dictionary<string, Point> stare, Point skad, int nr, bool rozwin)
        {
            var k = new Kolo(d, p.R != null ? Kolo.TloProgram : Kolo.TloMiejsce, Kolo.Linia) { Klucz = p.R != null ? "r:" + p.R.Id : "m:" + p.Miejsce, R = p.R, Miejsce = p.Miejsce }; var o = p.R != null ? p.R.Ikona : p.Obraz;
            if (d >= 64) k.Tresc(o, NazwaPunktu(p), d * (d < 84 ? 0.36 : 0.42), Math.Max(11, d * 0.105), d * 0.82); else k.Sama(o, NazwaPunktu(p), d * 0.5); k.Postaw(pole, m); Podlacz(k, () => p.A(k.Srodek)); if (d < 84 && k.ToolTip == null) k.ToolTip = Listwa.Dymek(NazwaPunktu(p)); Obwod(k); if (k.R != null) ChceIkone(k.R); gdzie[k.Klucz] = k.Srodek;
            if (Anim) { if (stare.TryGetValue(k.Klucz, out var z)) { if ((z - m).Length > 1) k.Wplyn(z, true, 0); } else if (rozwin) k.Wplyn(skad, false, nr * 12); } return k;
        }

        // ---------- galaktyka: trzy ramiona, najczęściej używane duże i przy środku ----------
        int galaktykaMiesci;
        void RysujGalaktyke(double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            var uz = Uzycie(); var l = Pasujace().Select(x => (x, u: uz(x))).OrderByDescending(x => x.u.ile).ThenByDescending(x => x.u.kiedy).Select(x => x.x).ToList(); int n = l.Count; var c = srodekTarczy = new Point(W / 2, H / 2); double D = srSrodka = Math.Max(275, H * 0.36);
            List<(Point m, double d)> m1 = null; foreach (var s in new[] { 1.4, 1.2, 1.0, 0.88 }) { m1 = Ramiona(W, H, D, s); if (m1.Count >= n) break; } galaktykaMiesci = m1.Count; if (n <= m1.Count) w.Obrot = 0;
            for (int j = 0; j < 3; j++) { var pk = new PointCollection(Enumerable.Range(0, 70).Select(i => NaRamieniu(W, H, D, 1, j, i / 69.0).m)); foreach (var (g, o) in new[] { (H * 0.04, 0.16), (2.0, 0.75) }) pole.Children.Add(new Polyline { Points = pk, Stroke = Kolo.Orbita1, StrokeThickness = g, Opacity = o, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }); }
            Tlo(0, 0, c, D); var wid = Okienko(l, m1.Count, w.Obrot); for (int i = 0; i < wid.Count; i++) Kula(wid[i], m1[i].d, m1[i].m, stare, skad, i, rozwin); Srodkowy(D, wid.Count, n);
        }
        static (Point m, double d) NaRamieniu(double W, double H, double D, double skala, int ramie, double t)
        {
            double d0 = H * 0.137 * skala, d1 = Math.Max(H * 0.084 * skala, 66), a = ramie * 2 * Math.PI / 3 + t * 3.5, y0 = D / 2 + d0 * 0.62, y1 = H / 2 - d1 / 2 - 5, x0 = y0 * 1.5, x1 = W / 2 - d1 / 2 - 8, d = d0 + (d1 - d0) * t;
            return (new Point(W / 2 + (x0 + (x1 - x0) * t) * Math.Cos(a), H / 2 + (y0 + (y1 - y0) * t) * Math.Sin(a)), d);
        }
        // miejsca od środka na zewnątrz, po kolei na każdym ramieniu; bez zachodzenia na siebie i poza ekran
        static List<(Point m, double d)> Ramiona(double W, double H, double D, double skala)
        {
            var r = new List<(Point, double, double)>(); for (int j = 0; j < 3; j++) { Point z = default; double droga = 0, nast = 0; for (int i = 0; i <= 700; i++) { var (m, d) = NaRamieniu(W, H, D, skala, j, i / 700.0); if (i > 0) droga += (m - z).Length; z = m; if (droga >= nast) { r.Add((m, d, i)); nast = droga + d * 1.1; } } }
            var w = new List<(Point m, double d)>(); var c = new Point(W / 2, H / 2); foreach (var (m, d, _) in r.OrderBy(x => x.Item3)) if (m.X - d / 2 > 3 && m.X + d / 2 < W - 3 && m.Y - d / 2 > 2 && m.Y + d / 2 < H - 2 && (m - c).Length > (D + d) / 2 + 5 && w.All(q => (q.m - m).Length > (q.d + d) / 2 + 3)) w.Add((m, d)); return w;
        }

        // ---------- układy słoneczne: dzisiaj, ten tydzień, dawniej ----------
        List<(string nazwa, List<Punkt> l)> Slonca(List<Punkt> l)
        {
            foreach (var x in l) if (x.R?.Program == true && x.R.Ostatnio.Date < DateTime.Today && Dziala(x.R)) Uzywane.Teraz(x.R, DateTime.Today);   // otwarty jeszcze z wczoraj albo razem z Windows też jest dzisiejszy, tylko na końcu
            var uz = Uzycie(); var dzis = DateTime.Today; var pr = new[] { ("Dzisiaj", dzis), ("Ten tydzień", dzis.AddDays(-6)), ("Ten miesiąc", dzis.AddDays(-30)), ("Ten rok", dzis.AddDays(-365)), ("Dawniej", DateTime.MinValue) };
            var g = l.Select(x => (x, k: uz(x).kiedy)).OrderByDescending(x => x.k).GroupBy(x => pr.First(q => x.k >= q.Item2).Item1).Select(x => (x.Key, x.Select(y => y.x).ToList())).ToList();
            if (g.Count > 3) g = g.Take(2).Append(("Dawniej", g.Skip(2).SelectMany(x => x.Item2).ToList())).ToList(); return g;
        }
        // false = wszystko z jednego czasu, nie ma czego dzielić (pokaże się galaktyka)
        bool RysujSlonca(double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            var g = Slonca(Pasujace()); if (g.Count < 2) return false; double u = Math.Min(H, W / 1.85), lewo = (W - Math.Min(W, H * 2.1)) / 2, Wu = W - 2 * lewo; srSrodka = 0; srodekTarczy = new Point(W / 2, H / 2); var tu = w;
            UkladSlonc(g, W, H, g.Count == 3 ? new[] { (0.245, 0.5, 0.113, 0.300, 0.136), (0.56, 0.305, 0.09, 0.208, 0.104), (0.832, 0.66, 0.097, 0.258, 0.1) } : new[] { (0.21, 0.5, 0.12, 0.320, 0.136), (0.79, 0.5, 0.12, 0.320, 0.12) }, 68, (p, d, m, nr) => Kula(p, d, m, stare, skad, nr, rozwin),
                (nazwa, k) => Wejdz(new Widok { T = tu.T, Id = tu.Id, Tytul = tu.Tytul + ": " + Tr(nazwa), Sciezka = tu.Sciezka, Tresc = tu.Tresc, Lit = Czasowy + nazwa }, k.Srodek));
            // tytuł, szukanie i przyciski w wolnym miejscu między słońcami
            double px = lewo + (g.Count == 3 ? 0.553 : 0.5) * Wu, py = g.Count == 3 ? H / 2 + 0.115 * u : H / 2 - 100, sz = Math.Max(190, Math.Min(400, (g.Count == 3 ? 0.42 : 0.36) * u)); var p = new StackPanel { Width = sz }; var na = Kolo.T(w.Tytul, Kolo.Miesci(w.Tytul, Math.Max(20, u * 0.04), sz * 0.95)); p.Children.Add(new Przewijany(na, sz, u * 0.06 + 10)); p.Children.Add(PoleTutaj(sz / 0.8));
            StackPanel rz = null; double zaj = 0; foreach (var b in GuzikiWidoku(Math.Max(13, Math.Min(16, u * 0.019)), sz * 0.9, null)) { b.Margin = new Thickness(4, 6, 4, 0); b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); if (rz == null || zaj + b.DesiredSize.Width > sz + 30) { p.Children.Add(rz = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(-15, 0, -15, 0) }); zaj = 0; } zaj += b.DesiredSize.Width; rz.Children.Add(b); } NaPolu(p, px, py); FokusTutaj(); return true;
        }
        // słońca z kulami dookoła; miejsca: środek w poziomie i pionie, promień słońca, orbity i średnica kuli - wszystko jako część ekranu
        void UkladSlonc<T>(List<(string nazwa, List<T> l)> g, double W, double H, (double, double, double, double, double)[] gdzieS, double najmniej, Action<T, double, Point, int> kula, Action<string, Kolo> slonce)
        {
            double u = Math.Min(H, W / 1.85), lewo = (W - Math.Min(W, H * 2.1)) / 2, Wu = W - 2 * lewo, dMin = Math.Min(najmniej, u * 0.116); int nr = 0;
            for (int i = 0; i < g.Count; i++)
            {
                var (fx, fy, fr, fo, fd) = gdzieS[i]; var c = new Point(lewo + fx * Wu, H / 2 + (fy - 0.5) * u); double R = fr * u, o = fo * u, d = Math.Max(dMin, fd * u); o = Math.Min(o, Math.Min(c.Y, H - c.Y) - d / 2 - 2); var (nazwa, lp) = g[i]; int Miesci(double x) => (int)(Math.PI / Math.Asin(Math.Min(1, (x + 4) / (2 * o)))); while (i == 0 && lp.Count > Miesci(d) && d > Math.Max(dMin, 0.1 * u)) d *= 0.98; int m = Math.Min(lp.Count, Miesci(d)); if (m < 6) d = Math.Min(d * 1.12, (Math.Min(c.Y, H - c.Y) - o) * 2 - 2);
                void E(double r, Brush f, Brush s, double gr) { var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = f, Stroke = s, StrokeThickness = gr, IsHitTestVisible = false }; Canvas.SetLeft(e, c.X - r); Canvas.SetTop(e, c.Y - r); pole.Children.Add(e); } E(o, null, Kolo.Orbita1, 2); Orbita(c, o, o); E(R * 1.3, Kolo.B(0x24FFD36B), null, 0);
                var k = new Kolo(2 * R, Kolo.Kula(), Slonce) { Klucz = "s:" + nazwa, Tag = 3.0 }; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var ty = Kolo.T(Tr(nazwa), Kolo.Miesci(Tr(nazwa), Math.Max(14, R * 0.27), R * 1.6)); sp.Children.Add(ty); sp.Children.Add(Kolo.T(lp.Count > m ? lp.Count + Tr(", pokaż") : lp.Count.ToString(), Math.Max(12.5, R * 0.18), FontWeights.Normal, Kolo.Jasny ? Kolo.Szary : Slonce)); k.Content = sp;
                System.Windows.Automation.AutomationProperties.SetName(k, Tr(nazwa) + ", " + lp.Count); k.ToolTip = Listwa.Dymek(Tr("Pokaż wszystko z tego czasu")); k.Postaw(pole, c); k.Click += (s, e) => slonce(nazwa, k);
                for (int j = 0; j < m; j++) { double a = 2 * Math.PI * (j / (double)m + (KuleKraza ? przebyta : 0)) - Math.PI / 2; kula(lp[j], d, new Point(c.X + o * Math.Cos(a), c.Y + o * Math.Sin(a)), nr++); }
            }
        }
        const string Czasowy = "\u0001"; static Brush Slonce => Kolo.B(0xFFFFC04D);   // Czasowy: widok z jednego słońca zamiast z jednej litery
    }
}
