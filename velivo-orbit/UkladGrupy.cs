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
    // 🪐 jak leżą programy w otwartej grupie Sterów (właściciel 2026-12-28: „tutaj też powinno się wybrać układ, a nie tylko dymek, lista ikon”). Te same układy, które mają planety; każda grupa pamięta swój.
    // Tu są same miejsca w kapsule, rysuje RysujGrupe
    sealed class RozkladGrupy
    {
        internal struct Miejsce { internal Point P; internal double D, Podpis; internal bool Obok; }   // P - środek kuli, D - średnica, Podpis - szerokość nazwy (0 = tylko w dymku), Obok - nazwa z prawej zamiast pod kulą
        internal const int Rzedy = 0, Orbity = 1, Karuzela = 2, Galaktyka = 3, Lista = 4; internal static readonly (string nazwa, string rys)[] Uklady = { ("W rzędach", "l-rodzaj"), ("Orbity", "duzo-3"), ("Karuzela", "duzo-1"), ("Galaktyka", "duzo-4"), ("Lista A–Z", "l-nazwa") };
        internal Size S; internal List<Miejsce> M = new List<Miejsce>(); internal Point? Tytul; internal List<Size> Tory = new List<Size>(); internal bool Obraca;   // Tytul - środek nazwy; null = z lewej

        // null = na tym ekranie się nie mieści, wtedy zostają rzędy
        internal static RozkladGrupy Zrob(int uklad, int n, double miejsce, double wysokosc, double dod)
        {
            if (n < 2) return null; var r = uklad == Orbity ? NaOrbitach(n, dod) : uklad == Karuzela ? Kolem(n, dod) : uklad == Galaktyka ? Spirala(n, dod) : uklad == Lista && dod == 0 ? Spis(n) : null; return r == null || r.S.Width > miejsce - 24 || r.S.Height > wysokosc ? null : r;
        }
        // dod - dodatkowy wiersz pod nazwą (w kuli „Grupy”: ile działa)
        static RozkladGrupy NaOrbitach(int n, double dod)
        {
            if (n > 24) return null; var r = new RozkladGrupy(); int n1 = n > 10 ? 8 : n, n2 = n - n1; double rx = n1 == 2 ? 170 : n1 <= 6 ? 190 : 190 + (n1 - 6) * 22, ry = n1 == 2 ? 0 : n1 <= 4 ? 112 : 122 + Math.Max(0, n1 - 6) * 10; ry += ry > 0 ? dod : 0; var pp = new List<Point>();
            void Tor(int ile, double a, double b, double skad) { r.Tory.Add(new Size(2 * a, 2 * b)); for (int i = 0; i < ile; i++) { double k = skad + 2 * Math.PI * i / ile; pp.Add(new Point(a * Math.Cos(k), b * Math.Sin(k))); } } Tor(n1, rx, ry, n1 == 2 ? Math.PI : -Math.PI / 2); if (n2 > 0) Tor(n2, rx + 130, ry + 108, -Math.PI / 2 + Math.PI / Math.Max(2, n2));
            double x = pp.Max(p => Math.Abs(p.X)) + 70, g = Math.Max(66, -pp.Min(p => p.Y) + 46), d = Math.Max(66, pp.Max(p => p.Y) + 66 + dod); r.S = new Size(2 * x, g + d); r.Tytul = new Point(x, g); r.M = pp.Select(p => new Miejsce { P = new Point(x + p.X, g + p.Y), D = Okno.WpisD, Podpis = 92 }).ToList(); return r;
        }
        static readonly double[] _kd = { 104, 78, 62, 52, 44 }, _kx = { 0, 116, 210, 286, 346 };
        static RozkladGrupy Kolem(int n, double dod)
        {
            int widac = Math.Min(n, 9), lewo = (widac - 1) / 2, prawo = widac / 2; double x0 = 190 + 46 + _kx[lewo] + _kd[lewo] / 2, y = 74; var r = new RozkladGrupy { S = new Size(x0 + _kx[prawo] + _kd[prawo] / 2 + 62, 168 + dod), Obraca = true };
            for (int i = 0; i < widac; i++) { int k = i <= prawo ? i : i - widac; int a = Math.Abs(k); r.M.Add(new Miejsce { P = new Point(x0 + Math.Sign(k) * _kx[a], y), D = _kd[a], Podpis = a == 0 ? 116 : a == 1 ? 92 : a == 2 ? 82 : 0 }); } return r;   // wybrany na środku, dalsze na przemian dookoła
        }
        static RozkladGrupy Spirala(int n, double dod)
        {
            if (n > 30) return null; var pp = new List<(Rect r, double d)>(); double t = 0; for (int i = 0; i < n; i++)
            {
                double d = i == 0 ? 88 : i < 4 ? 70 : i < 10 ? 60 : 50, w = Math.Max(98, d + 18), h = d + 34 + dod; for (; ; t += 0.12) { var c = new Point(8 * t * Math.Cos(t) * 1.35, 8 * t * Math.Sin(t)); var q = new Rect(c.X - w / 2, c.Y - h / 2, w, h); if (pp.Any(z => z.r.IntersectsWith(q))) continue; pp.Add((q, d)); break; }
            }
            double l = pp.Min(p => p.r.Left), g = pp.Min(p => p.r.Top), pr = pp.Max(p => p.r.Right), dl = pp.Max(p => p.r.Bottom), wys = Math.Max(124, dl - g + 24), dy = (wys - (dl - g)) / 2 - g; return new RozkladGrupy { S = new Size(pr - l + 190 + 28, wys), M = pp.Select(p => new Miejsce { P = new Point(190 - l + p.r.Left + p.r.Width / 2, dy + p.r.Top + 2 + p.d / 2), D = p.d, Podpis = 94 }).ToList() };
        }
        static RozkladGrupy Spis(int n)
        {
            int kol = n <= 5 ? 1 : n <= 16 ? 2 : 3, rz = (n + kol - 1) / kol; const double W = 226, H = 50; double wys = Math.Max(124, rz * H + 24), y0 = (wys - rz * H) / 2; var r = new RozkladGrupy { S = new Size(190 + kol * W + 20, wys) }; for (int i = 0; i < n; i++) r.M.Add(new Miejsce { P = new Point(190 + i / rz * W + 22, y0 + i % rz * H + H / 2), D = 40, Podpis = W - 66, Obok = true }); return r;
        }
    }

    sealed partial class Okno
    {
        readonly Dictionary<string, int> obrotGrupy = new Dictionary<string, int>(); internal const string ZnakUkladu = "uklad:"; static bool MaUklad(string m, int n) => m != "stan" && n >= 2 && !m.StartsWith(ZnakUkladu, StringComparison.Ordinal);
        double WysokoscNaGrupe => Math.Max(200, SystemParameters.PrimaryScreenHeight - 190);
        internal RozkladGrupy Rozklad(string m, int n, double miejsce, double wysW) => MaUklad(m, n) && U.UkladyGrup != null && U.UkladyGrup.TryGetValue(m, out int u) ? RozkladGrupy.Zrob(u, n, miejsce, WysokoscNaGrupe, wysW - WpisH) : null;
        int UkladGrupy(string m) => U.UkladyGrup != null && U.UkladyGrup.TryGetValue(m, out int u) ? u : 0;
        // wybór w tym samym okienku, więc działa też nad programem, bez wracania do Kosmosu; „pokaz” otwiera grupę od nowa
        internal List<WpisSterow> WyborUkladu(string m, int n, double miejsce, double wysW, Action pokaz) => RozkladGrupy.Uklady.Select((q, i) => (q, i)).Where(x => x.i == 0 || RozkladGrupy.Zrob(x.i, n, miejsce, WysokoscNaGrupe, wysW - WpisH) != null).Select(x => new WpisSterow { K = ZnakUkladu + x.i, Nazwa = Tr(x.q.nazwa), Obraz = Kolo.Rysunek(x.q.rys), Teraz = UkladGrupy(m) == x.i, A = () => { U.UkladyGrup = U.UkladyGrup ?? new Dictionary<string, int>(); if (x.i == 0) U.UkladyGrup.Remove(m); else U.UkladyGrup[m] = x.i; Zapisz(); pokaz(); } }).ToList();
        List<WpisSterow> KolejWGrupie(string m, List<WpisSterow> l)
        {
            int u = UkladGrupy(m); if (u == RozkladGrupy.Lista) return l.OrderBy(NazwaWpisu, StringComparer.CurrentCultureIgnoreCase).ToList(); if (u == RozkladGrupy.Galaktyka) return l.OrderByDescending(x => x.R?.Ile ?? 0).ToList(); if (u != RozkladGrupy.Karuzela) return l; obrotGrupy.TryGetValue(m, out int o); o = ((o % l.Count) + l.Count) % l.Count; return l.Skip(o).Concat(l.Take(o)).ToList();
        }
    }
}
