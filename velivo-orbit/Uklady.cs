using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace VelivoPulpit
{
    // 📐 rozkład kół dla dowolnego ekranu: szeroki - elipsa na boki, wąski - w pionie. Równe odstępy po łuku, koła nigdy się nie stykają ani nie wchodzą na środek
    sealed class Tarcza
    {
        internal double R, Rx, Ry, Srednica; internal Point[] Punkty;

        // n kół w polu w×h; najwieksze = największa średnica koła; srodek = najmniejsza średnica środka
        internal static Tarcza Zewnetrzna(double w, double h, int n, double najwieksze, double srodek)
        {
            for (double r = najwieksze / 2; ; r -= 2)
            {
                var t = new Tarcza { R = r, Rx = Math.Max(10, Math.Min(w / 2 - r - 12, h * 0.98)), Ry = Math.Max(10, h / 2 - r - 10) };
                // obrót początkowy, przy którym koła są najdalej od środka (nieparzysta liczba nie wciska się nad ani pod środek)
                double naj = -1; foreach (var o in new[] { 0.5, 0.25, 0.75, 0.0 }) { var p = Rowno(w / 2, h / 2, t.Rx, t.Ry, n, o); double bl = n == 0 ? 0 : p.Min(x => (x - new Point(w / 2, h / 2)).Length); if (bl > naj + 1) { naj = bl; t.Punkty = p; } }
                double odstep = double.MaxValue, blisko = Math.Min(t.Rx, t.Ry); for (int i = 0; i < n && n > 1; i++) { var a = t.Punkty[i]; var b = t.Punkty[(i + 1) % n]; odstep = Math.Min(odstep, (a - b).Length); }
                if (n > 0) blisko = t.Punkty.Min(p => (p - new Point(w / 2, h / 2)).Length);
                t.Srednica = Math.Min(2 * (blisko - r - 18), Math.Min(w, h) * 0.66);
                if (odstep >= 2 * r + 12 && t.Srednica >= Math.Min(srodek, Math.Min(w, h) * 0.5) || r <= 24) { t.Srednica = Math.Max(t.Srednica, 120); return t; }
            }
        }
        // ile kół zmieści się na obwodzie przy danej średnicy
        internal static int Ile(double w, double h, double d) { double a = Math.Min(w / 2 - d / 2 - 12, h * 0.98), b = h / 2 - d / 2 - 10, o = Math.PI * (3 * (a + b) - Math.Sqrt((3 * a + b) * (a + 3 * b))); return Math.Max(6, Math.Min(16, (int)(o / (d * 1.24)))); }

        internal static Point[] Rowno(double cx, double cy, double rx, double ry, int n, double od)
        {
            const int K = 1440; var dl = new double[K + 1]; Point P(int i) { double t = 2 * Math.PI * i / K - Math.PI / 2; return new Point(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)); }
            for (int i = 1; i <= K; i++) dl[i] = dl[i - 1] + (P(i) - P(i - 1)).Length;
            var w = new Point[n]; int j = 0; for (int i = 0; i < n; i++) { double c = dl[K] * (i + od) / n; while (j < K && dl[j] < c) j++; w[i] = P(j); }
            return w;
        }
    }
}
