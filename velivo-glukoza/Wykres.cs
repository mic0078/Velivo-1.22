using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using static VelivoGlukoza.Logika;

namespace VelivoGlukoza
{
    sealed partial class App
    {
        static CultureInfo Kul => Velivo.Jezyk.EnG ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL");
        static string Os(double mg) => MgDl ? Math.Round(mg).ToString(CultureInfo.InvariantCulture) : Mmol(mg).ToString("0.#", Kul);
        const double MgN = 3.9 * 18.018, MgW = 10.0 * 18.018, MgBW = 13.9 * 18.018;
        static Color A(byte a, Brush b) { var c = ((SolidColorBrush)b).Color; return Color.FromArgb(a, c.R, c.G, c.B); }

        // skala pionowa dopasowana do danych (zawsze z zakresem docelowym 3,9–10)
        static (double lo, double hi) Skala(IEnumerable<double> mg)
        {
            var l = mg.ToList(); double mn = l.Count > 0 ? l.Min() : 70, mx = l.Count > 0 ? l.Max() : 180;
            return (Math.Max(18, Math.Min(3.0 * 18.018, mn - 0.6 * 18.018)), Math.Min(30 * 18.018, Math.Max(12 * 18.018, mx + 1.2 * 18.018)));
        }

        // tło wykresu: strefy zakresów, siatka, opisy osi; zwraca funkcję Y(mg)
        static Func<double, double> Tlo(Canvas c, double lo, double hi, double L, double R, double Gr, double Bm)
        {
            double W = c.ActualWidth, H = c.ActualHeight;
            double Y(double mg) => Gr + (H - Bm - Gr) * (1 - (Math.Max(lo, Math.Min(hi, mg)) - lo) / (hi - lo));
            void Pas(double a, double b, Color k) { double y1 = Y(Math.Min(b, hi)), y2 = Y(Math.Max(a, lo)); if (y2 - y1 < 0.5) return; var r = new Rectangle { Width = W - L - R, Height = y2 - y1, Fill = new SolidColorBrush(k), IsHitTestVisible = false }; Canvas.SetLeft(r, L); Canvas.SetTop(r, y1); c.Children.Add(r); }
            Pas(lo, MgN, A(0x24, Bad)); Pas(MgN, MgW, A(0x1C, Ok)); Pas(MgW, MgBW, A(0x16, Hi)); Pas(MgBW, hi, A(0x1C, Bad));
            void Opis(double mg, Brush k, bool kres) { var y = Y(mg); c.Children.Add(new Line { X1 = L, X2 = W - R, Y1 = y, Y2 = y, Stroke = kres ? new SolidColorBrush(A(0x90, k)) : new SolidColorBrush(Color.FromArgb(0x14, 255, 255, 255)), StrokeThickness = 1, StrokeDashArray = kres ? new DoubleCollection { 4, 4 } : null, IsHitTestVisible = false }); var t = Txt(Os(mg), 11, k); t.IsHitTestVisible = false; t.Width = L - 6; t.TextAlignment = TextAlignment.Right; Canvas.SetLeft(t, 0); Canvas.SetTop(t, y - 8); c.Children.Add(t); var t2 = Txt(Os(mg), 11, k); t2.IsHitTestVisible = false; Canvas.SetLeft(t2, W - R + 6); Canvas.SetTop(t2, y - 8); c.Children.Add(t2); }   // wartości po obu stronach - najnowszy pomiar jest przy prawej krawędzi
            double krok = MgDl ? 50 : 2 * 18.018;
            for (double v = Math.Ceiling(lo / krok) * krok; v < hi; v += krok) if (Math.Abs(v - MgN) > krok * 0.3 && Math.Abs(v - MgW) > krok * 0.3) Opis(v, Dim, false);
            Opis(MgN, Ok, true); Opis(MgW, Ok, true);
            return Y;
        }

        // oś czasu: godziny (do doby), dni (dłużej), z delikatnymi pionowymi liniami
        static void OsCzasu(Canvas c, DateTime od, DateTime doT, Func<DateTime, double> X, double Gr, double Bm)
        {
            double H = c.ActualHeight, h = (doT - od).TotalHours;
            void Kres(DateTime t, string s) { var x = X(t); c.Children.Add(new Line { X1 = x, X2 = x, Y1 = Gr, Y2 = H - Bm, Stroke = new SolidColorBrush(Color.FromArgb(0x10, 255, 255, 255)), IsHitTestVisible = false }); var tb = Txt(s, 11, Dim); tb.IsHitTestVisible = false; tb.Width = 70; tb.TextAlignment = TextAlignment.Center; Canvas.SetLeft(tb, x - 35); Canvas.SetTop(tb, H - Bm + 4); c.Children.Add(tb); }
            if (h <= 32) { int k = h <= 6.5 ? 1 : h <= 16 ? 2 : 4; for (var t = new DateTime(od.Year, od.Month, od.Day, od.Hour, 0, 0).AddHours(1); t < doT; t = t.AddHours(1)) if (t.Hour % k == 0) Kres(t, t.ToString("HH:mm")); }   // do 32 h godziny (24 h + ćwierć w przód), dłużej – dni
            else { int k = (int)Math.Ceiling(h / 24 / 8); for (var t = od.Date.AddDays(1); t < doT; t = t.AddDays(1)) if ((t - od.Date).Days % k == 0) Kres(t, t.ToString(h <= 24 * 8 ? "ddd d.MM" : "d.MM", Kul)); }
        }

        // 📈 wykres glukozy (okno główne i historia): linia w kolorze zakresu z poświatą, wypełnienie, przerwy w danych, punkt „teraz”, prognoza, wartość po najechaniu
        static void Wykres(Canvas c, List<Dane.Odczyt> dane, DateTime od, DateTime doT, double? tempo, Action<Wpis> usun = null)
        {
            c.Children.Clear(); if (c.ActualWidth < 80 || c.ActualHeight < 60) return;
            c.Background = Brushes.Transparent;
            double W = c.ActualWidth, H = c.ActualHeight, L = 38, R = 38, Gr = 6, Bm = 22;
            var p = dane.Where(x => x.Ts >= od && x.Ts <= doT && x.Mg > 10).OrderBy(x => x.Ts).ToList();
            var (lo, hi) = Skala(p.Select(x => x.Mg).Concat(Wpisy.Wszystkie.Where(x => x.Rodzaj == "glukometr" && x.Ts >= od && x.Ts <= doT).Select(x => x.Wart)));   // skala obejmuje też pomiary glukometrem
            var Y = Tlo(c, lo, hi, L, R, Gr, Bm);
            double X(DateTime t) => L + (t - od).TotalMinutes / (doT - od).TotalMinutes * (W - L - R);
            OsCzasu(c, od, doT, X, Gr, Bm);
            bool teraz = doT > DateTime.Now && od < DateTime.Now;
            if (teraz && X(doT) - X(DateTime.Now) > 4) { var fu = new Rectangle { Width = X(doT) - X(DateTime.Now), Height = H - Bm - Gr, Fill = new SolidColorBrush(Color.FromArgb(0x22, 0, 0, 0)), IsHitTestVisible = false }; Canvas.SetLeft(fu, X(DateTime.Now)); Canvas.SetTop(fu, Gr); c.Children.Add(fu); }   // przyszłość lekko przygaszona
            if (teraz) { var xn = X(DateTime.Now); c.Children.Add(new Line { X1 = xn, X2 = xn, Y1 = Gr, Y2 = H - Bm, Stroke = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)), StrokeDashArray = new DoubleCollection { 2, 3 }, IsHitTestVisible = false }); }
            if (p.Count == 0) { var t = Txt(T("Brak odczytów z sensora w tym okresie"), 13, Dim); Canvas.SetLeft(t, L + 12); Canvas.SetTop(t, Gr + 10); c.Children.Add(t); ZnacznikiWpisow(c, od, doT, X, Y, H - Bm, usun); c.Tag = null; return; }   // bez sensora wpisy (glukometr, insulina, przypomnienia, sensor) i tak na wykresie

            // odcinki bez przerw (> 35 min = brak danych), przy wielu punktach średnia na piksel
            double px = (doT - od).TotalMinutes / (W - L - R); var odc = new List<List<Point>>(); List<Point> cur = null; DateTime? pop = null;
            for (int i = 0; i < p.Count;)
            {
                if (cur == null || (pop is DateTime pp && (p[i].Ts - pp).TotalMinutes > Math.Max(35, px * 3))) { cur = new List<Point>(); odc.Add(cur); }
                int j = i; double s = 0, st = 0; var t0 = p[i].Ts;
                do { s += p[j].Mg; st += (p[j].Ts - t0).TotalMinutes; pop = p[j].Ts; j++; } while (j < p.Count && px > 1.5 && (p[j].Ts - t0).TotalMinutes < px * 1.5 && (p[j].Ts - p[j - 1].Ts).TotalMinutes <= 35);
                cur.Add(new Point(X(t0.AddMinutes(st / (j - i))), Y(s / (j - i)))); i = j;
            }
            var lb = Pedzel(Y, lo, hi);
            var wyp = new LinearGradientBrush(Color.FromArgb(0x48, 0x2E, 0xD3, 0xC6), Color.FromArgb(0x00, 0x7C, 0x5C, 0xFF), 90);
            foreach (var o in odc)
            {
                if (o.Count == 1) { var k = new Ellipse { Width = 5, Height = 5, Fill = lb, IsHitTestVisible = false }; Canvas.SetLeft(k, o[0].X - 2.5); Canvas.SetTop(k, o[0].Y - 2.5); c.Children.Add(k); continue; }
                var lin = new PathFigure { StartPoint = o[0] }; var pole = new PathFigure { StartPoint = new Point(o[0].X, H - Bm), IsClosed = true }; pole.Segments.Add(new LineSegment(o[0], false));
                for (int i = 0; i < o.Count - 1; i++)   // krzywa Catmull-Rom → Béziera: gładko przez każdy punkt
                {
                    Point a = o[Math.Max(0, i - 1)], b = o[i], d = o[i + 1], e = o[Math.Min(o.Count - 1, i + 2)];
                    var bz = new BezierSegment(new Point(b.X + (d.X - a.X) / 6, b.Y + (d.Y - a.Y) / 6), new Point(d.X - (e.X - b.X) / 6, d.Y - (e.Y - b.Y) / 6), d, true);
                    lin.Segments.Add(bz); pole.Segments.Add(bz.Clone());
                }
                pole.Segments.Add(new LineSegment(new Point(o[o.Count - 1].X, H - Bm), false));
                c.Children.Add(new Path { Data = new PathGeometry(new[] { pole }), Fill = wyp, IsHitTestVisible = false });
                var geo = new PathGeometry(new[] { lin }); geo.Freeze();
                c.Children.Add(new Path { Data = geo, Stroke = lb, StrokeThickness = 7, Opacity = 0.75, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false, Effect = new BlurEffect { Radius = 10 } });   // poświata w kolorze zakresu (rozmyta kopia linii)
                c.Children.Add(new Path { Data = geo, Stroke = lb, StrokeThickness = 2.6, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false });
            }

            // ostatni odczyt: kropka z poświatą, wartość obok; prognoza 15 min
            var ost = p[p.Count - 1]; double ox = X(ost.Ts), oy = Y(ost.Mg); var kol = Kolor(ost.Mg);
            if (teraz && tempo is double tt) c.Children.Add(new Line { X1 = ox, Y1 = oy, X2 = X(ost.Ts.AddMinutes(15)), Y2 = Y(Math.Max(40, Math.Min(400, ost.Mg + tt * 15))), Stroke = Brushes.White, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 1.5, 2 }, StrokeDashCap = PenLineCap.Round, IsHitTestVisible = false });
            if (teraz)
            {
                var halo = new Ellipse { Width = 24, Height = 24, Fill = new RadialGradientBrush(A(0x70, kol), A(0x00, kol)), IsHitTestVisible = false }; Canvas.SetLeft(halo, ox - 12); Canvas.SetTop(halo, oy - 12); c.Children.Add(halo);
                var kr = new Ellipse { Width = 11, Height = 11, Fill = kol, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false }; Canvas.SetLeft(kr, ox - 5.5); Canvas.SetTop(kr, oy - 5.5); c.Children.Add(kr);
                var wt = Txt(Fmt(ost.Mg), 13, kol, true); wt.IsHitTestVisible = false; wt.Measure(new Size(200, 50)); Canvas.SetLeft(wt, Math.Min(W - R - wt.DesiredSize.Width, ox + 10)); Canvas.SetTop(wt, oy - (oy > Gr + 26 ? 26 : -8)); c.Children.Add(wt);
            }

            // wartość po najechaniu myszą: pionowa linia, kropka, dymek z godziną i wartością
            var kres = new Line { Y1 = Gr, Y2 = H - Bm, Stroke = new SolidColorBrush(Color.FromArgb(0x60, 255, 255, 255)), IsHitTestVisible = false, Visibility = Visibility.Hidden };
            var pk = new Ellipse { Width = 10, Height = 10, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false, Visibility = Visibility.Hidden };
            var dt = Txt("", 12.5, Fg); var dym = new Border { Background = new SolidColorBrush(Color.FromArgb(0xF0, 0x1C, 0x20, 0x30)), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 4, 9, 5), Child = dt, IsHitTestVisible = false, Visibility = Visibility.Hidden };
            ZnacznikiWpisow(c, od, doT, X, Y, H - Bm, usun);
            c.Children.Add(kres); c.Children.Add(pk); c.Children.Add(dym);
            bool dni = (doT - od).TotalHours > 32;
            if (!(c.Tag is Action<Point>)) { c.MouseMove += (s, e) => (c.Tag as Action<Point>)?.Invoke(e.GetPosition(c)); c.MouseLeave += (s, e) => (c.Tag as Action<Point>)?.Invoke(new Point(-1, -1)); }
            c.Tag = new Action<Point>(m =>
            {
                if (m.X < L || m.X > W - R) { kres.Visibility = pk.Visibility = dym.Visibility = Visibility.Hidden; return; }
                var t = od.AddMinutes((m.X - L) / (W - L - R) * (doT - od).TotalMinutes);
                int lo2 = 0, hi2 = p.Count - 1; while (lo2 < hi2) { int s = (lo2 + hi2) / 2; if (p[s].Ts < t) lo2 = s + 1; else hi2 = s; }
                if (lo2 > 0 && (t - p[lo2 - 1].Ts) < (p[lo2].Ts - t)) lo2--;
                var q = p[lo2]; if (Math.Abs((q.Ts - t).TotalMinutes) > Math.Max(40, px * 12)) { kres.Visibility = pk.Visibility = dym.Visibility = Visibility.Hidden; return; }
                double x = X(q.Ts), y = Y(q.Mg); var k = Kolor(q.Mg);
                kres.X1 = kres.X2 = x; pk.Fill = k; Canvas.SetLeft(pk, x - 5); Canvas.SetTop(pk, y - 5);
                dt.Inlines.Clear(); dt.Inlines.Add(new System.Windows.Documents.Run(q.Ts.ToString(dni ? "ddd d.MM HH:mm" : "HH:mm", Kul) + "   ") { Foreground = Dim }); dt.Inlines.Add(new System.Windows.Documents.Run(Fmt(q.Mg) + " " + Jedn) { Foreground = k, FontWeight = FontWeights.SemiBold });
                dym.Measure(new Size(400, 60)); double dw = dym.DesiredSize.Width;
                Canvas.SetLeft(dym, x + 12 + dw > W - R ? x - 12 - dw : x + 12); Canvas.SetTop(dym, Math.Max(Gr, Math.Min(H - Bm - 30, y - 34)));
                kres.Visibility = pk.Visibility = dym.Visibility = Visibility.Visible;
            });
        }
    }
}
