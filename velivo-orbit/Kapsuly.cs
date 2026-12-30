using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // przycisk w kuli, zanim wiadomo, czy stanie na łuku, czy prosto. Znak sam zastępuje napis, gdy na łuku brakuje miejsca
    sealed class Czynnosc { internal string T, Dymek, Znak; internal Action A; internal bool Mieta, ZNapisem; internal Brush Obwod; internal uint Barwa = 0xFF5FE3C0; }

    // łuk równo z kulą, w kształcie litery U albo (Gora) nad kulą: x to długość łuku od środka, t liczone od środka paska w dół
    sealed class KsztaltU : KsztaltElipsy
    {
        readonly int zn; internal KsztaltU(Point c, double r, bool gora = false) : base(c.X, c.Y, r, r) { zn = gora ? -1 : 1; }
        internal override Point P(double x, double t) { double a = x / A, r = A * (1 + zn * t); return new Point(X + r * Math.Sin(a), Y + zn * r * Math.Cos(a)); }
        internal override double Kat(double x, double t) => -zn * x / A * 180 / Math.PI;
        internal override double Krok(double x, double t) => 1;
    }

    // kapsuły po łuku we wszystkich kulach i przy satelitach (makieta zatwierdzona przez właściciela 2026-12-29). Leżą na dole kuli równo z brzegiem, a gdy przycisków jest dużo, w dwóch albo trzech łukach
    sealed partial class Okno
    {
        const double NajKat = 70 * Math.PI / 180;

        // jedna kapsuła: wspólny cień i połysk, każda część działa osobno
        List<Button> Kapsula(Canvas k, KsztaltU e, double gr, double pismo, List<(Czynnosc g, double sz, bool znak)> l)
        {
            double cale = l.Sum(x => x.sz), x0 = -cale / 2; var w = new List<Button>();
            foreach (var (g, o, y) in new[] { (9.0, 0.1, 5.0), (5.0, 0.2, 3.0), (2.0, 0.34, 2.0) }) { var c = new Path { Data = e.Pas(0, -cale / 2, cale / 2, gr / e.A), StrokeThickness = g, Opacity = o, IsHitTestVisible = false, RenderTransform = new TranslateTransform(0, y) }; c.SetResourceReference(Shape.FillProperty, "PigulkaCien"); c.SetResourceReference(Shape.StrokeProperty, "PigulkaCien"); k.Children.Add(c); }
            for (int i = 0; i < l.Count; i++)
            {
                var (g, sz, znak) = l[i]; double x = x0 + sz / 2; var b = GuzikLuku(k, e, znak ? "" : g.T, 0, x, sz, gr / e.A, pismo, false, g.A, g.ZNapisem && !znak ? PanelWindows.Obraz(g.Znak, g.Barwa) : null, g.Obwod, i == 0, i == l.Count - 1); AutomationProperties.SetName(b, g.T);
                if (znak) ObrazLuku((Canvas)b.Content, e, PanelWindows.Obraz(g.Znak, g.Barwa), x, 0, pismo * 1.35); if (znak || g.Dymek != null) { b.ToolTip = Listwa.Elipsa(g.Dymek ?? g.T); ToolTipService.SetInitialShowDelay(b, 250); } w.Add(b); x0 += sz;
            }
            k.Children.Add(new Path { Data = e.Pas(-gr / e.A * 0.5, -cale / 2 + gr * 0.8, cale / 2 - gr * 0.8, gr / e.A * 0.2), Fill = Kolo.B(0x22FFFFFF), IsHitTestVisible = false }); return w;
        }

        // przyciski na łukach o promieniu R i coraz mniejszych; zajete: treść w środku (połowa szerokości, dolny brzeg od środka kuli), na którą nie wolno wejść. null = nie mieszczą się
        List<Button> Luki(Canvas gdzie, Point c, double R, double gr, double pismo, List<Czynnosc> l, params (double pol, double dol)[] zajete) => Luki(3, gdzie, c, R, gr, pismo, l, NajDlaTresci(gr, zajete));
        // jak daleko od dołu kuli może sięgać łuk o promieniu r
        static Func<double, double> NajDlaTresci(double gr, (double pol, double dol)[] zajete) => r => zajete.Aggregate(NajKat, (n, z) => { double wew = r - gr - 4; return z.dol <= 0 || z.pol * z.pol + z.dol * z.dol <= wew * wew ? n : Math.Min(n, z.dol >= wew ? 0 : Math.Acos(z.dol / wew)); });
        List<Button> Luki(int najRzedow, Canvas gdzie, Point c, double R, double gr, double pismo, List<Czynnosc> l, Func<double, double> Naj)
        {
            if (l.Count == 0) return new List<Button>(); int zeZnakiem = l.Count(g => g.Znak != null);
            for (int zn = 0; zn <= zeZnakiem; zn++) foreach (var skala in new[] { 1, 0.9, 0.8 })
            {
                double p = Math.Round(2 * Math.Max(12, pismo * skala)) / 2; int doZnaku = zn; var cz = Enumerable.Reverse(l).Select(g => { bool z = g.Znak != null && doZnaku-- > 0; return (g, sz: z ? p * 2.9 : NapisLuku.Szer(g.T, p, true) + 27 + (g.ZNapisem ? p * 1.7 : 0), znak: z); }).ToList();
                // od zewnętrznego łuku do środka, a najważniejsze (ostatnie) na samym dole
                var rzedy = new List<(double r, List<(Czynnosc, double, bool)> l)>(); int i = 0; for (int q = 0; q < najRzedow && i < cz.Count; q++) { double r = R - q * (2 * gr + 7), miejsce = 2 * Naj(r) * r, zaj = 0; if (r < 2.2 * gr) break; var rz = new List<(Czynnosc, double, bool)>(); while (i < cz.Count && zaj + cz[i].sz <= miejsce) { zaj += cz[i].sz; rz.Insert(0, cz[i++]); } if (rz.Count == 0) break; rzedy.Add((r, rz)); }
                if (i < cz.Count) continue; rzedy.Reverse(); return rzedy.SelectMany(x => Kapsula(gdzie, new KsztaltU(c, x.r), gr, p, x.l)).ToList();
            }
            return null;
        }
        static double GrubLuku(double pismo) => Math.Max(11.5, pismo * 0.95);

        // treść kuli o średnicy d i kapsuły pod nią: gdy trzeba, treść idzie trochę wyżej. Gdy i tak brakuje miejsca, przyciski stoją prosto pod treścią
        List<Button> ZLukami(Canvas gdzie, Point c, StackPanel sp, double d, double pismo, List<Czynnosc> l)
        {
            sp.VerticalAlignment = VerticalAlignment.Center; double gr = GrubLuku(pismo), wys = 0; sp.Measure(new Size(double.IsNaN(sp.Width) ? d * 0.8 : sp.Width, double.PositiveInfinity)); var cz = sp.Children.Cast<UIElement>().Where(e => e.Visibility != Visibility.Collapsed && e.DesiredSize.Height > 0).Select(e => { double y = wys; wys += e.DesiredSize.Height; return (pol: e.DesiredSize.Width / 2, g: y, d: wys); }).ToList();
            for (double w = 0; w <= d * 0.3; w += d * 0.02)
            {
                double y0 = -wys / 2 - w; if (cz.Any(q => { double y = Math.Min(0, y0 + q.g); return q.pol * q.pol + y * y > d * d * 0.2304; })) break; var b = Luki(gdzie, c, d * 0.48 - gr - 4, gr, pismo, l, cz.Select(q => (q.pol, y0 + q.d)).ToArray()); if (b != null) { sp.Margin = new Thickness(0, 0, 0, 2 * w); return b; }
            }
            return Prosto(sp, d, pismo, l);
        }
        // po dwa albo trzy obok siebie, żeby zmieściły się w kuli
        List<Button> Prosto(StackPanel sp, double d, double pismo, List<Czynnosc> l)
        {
            var w = l.Select(g => Prosty(g, pismo, d * 0.76)).ToList(); StackPanel rzad = null; double zajete = 0;
            foreach (var b in w) { b.Padding = new Thickness(13, 2, 13, 3); b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double s = b.DesiredSize.Width + 8; if (rzad == null || rzad.Children.Count == 3 || zajete + s > d * 0.78) { sp.Children.Add(rzad = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) }); zajete = 0; } zajete += s; b.Margin = new Thickness(4, 0, 4, 0); rzad.Children.Add(b); }
            return w;
        }
        Button Prosty(Czynnosc g, double pismo, double naj)
        {
            var b = g.ZNapisem ? PrzyciskZ(g.Znak, g.T, g.A, g.Mieta, pismo, g.Barwa) : Przycisk(g.T, pismo, g.A, g.Mieta); b.HorizontalAlignment = HorizontalAlignment.Center; b.MaxWidth = naj; if (g.Obwod != null) b.BorderBrush = g.Obwod; if (g.Dymek != null) b.ToolTip = Listwa.Dymek(g.Dymek); return b;
        }

        // odległość od środka kuli do najbliższej ikony albo jej napisu w dolnej części kręgu; napis ma najwyżej dwa wiersze
        static double WolneDoIkon(int n, double q, double ds, double io)
        {
            double naj = q, h = io + 2.8 * Math.Max(12, ds * 0.125) + 4; for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n - Math.PI / 2, x = Math.Abs(q * Math.Cos(a)), y = q * Math.Sin(a); if (Math.Sin(a) < 0.35) continue; void B(double pol, double gora) { double u = Math.Max(0, x - pol); naj = Math.Min(naj, Math.Sqrt(u * u + gora * gora)); } B(io / 2, y - h / 2); B(ds * 0.49, y - h / 2 + io); } return naj;
        }
        // łuk na środku Kosmosu jest jeden, a dopiero gdy brakuje miejsca, dwa; leży między treścią (godzina, podpowiedzi albo twarz) a ikonami, nad ich polem kliknięcia. Podpowiedzi pojawiają się i znikają same, więc wtedy układa się od nowa
        Action lukSrodka; bool lukCzeka;
        void LukSrodka(Point c, double d, double wolne, StackPanel sp, List<Czynnosc> l)
        {
            Canvas luk = null; double pismo = Math.Max(12.5, Math.Min(16, d * 0.027)), gr = Math.Max(11.5, Math.Min(15, d * 0.025)); lukSrodka = () =>
            {
                pole.Children.Remove(luk); luk = new Canvas(); pole.Children.Add(luk); var liczniki = pole.Children.OfType<Kolo>().Where(k => k.Srodkowe).Select(k => k.Licznik).Where(q => q != null).Select(q => q.Value).ToList();
                // licznik przy ikonie nie może zniknąć pod łukiem
                Func<double, double> Bez(params (double, double)[] tresc) => r => liczniki.Aggregate(NajDlaTresci(gr, tresc)(r), (n, q) => { var v = q.p - c; double ile = v.Length; return v.Y < 0 || Math.Abs(ile - r) > gr + q.r + 2 ? n : Math.Min(n, Math.Max(0, Math.Atan2(Math.Abs(v.X), v.Y) - (q.r + 4) / r)); });
                double R = Math.Min(d * 0.24, wolne - gr - 3), y = 0; if (U.KulaTu == SerceTwarz.Numer) { if (Luki(1, luk, c, R, gr, pismo, l, Bez()) == null) Luki(1, luk, c, R, gr, pismo, l, _ => 1.6); return; }
                sp.Measure(new Size(d * 0.44, double.PositiveInfinity)); double wys = sp.Children.Cast<UIElement>().Sum(e => e.DesiredSize.Height); var cz = sp.Children.Cast<UIElement>().Select(e => { y += e.DesiredSize.Height; return (e.DesiredSize.Width / 2, y); }).ToList();
                foreach (int rz in new[] { 1, 2 }) for (double w = 0; w <= d * 0.06; w += d * 0.01) if (Luki(rz, luk, c, R, gr, pismo, l, Bez(cz.Select(q => (q.Item1, q.y - wys / 2 - w)).ToArray())) != null) { sp.Margin = new Thickness(0, 0, 0, 2 * w); return; }
                Luki(1, luk, c, R, gr, pismo, l, _ => 1.6);   // najmniejsza kula: łuk sięga wyżej, ale przyciski nigdy nie znikają
            }; lukSrodka();
        }
    }
}
