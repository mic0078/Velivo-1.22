using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ✨ „Pokaż więcej” na głównym ekranie (makieta zatwierdzona przez właściciela 2026-12-23): cały pulpit Windows naraz, poukładany w gwiazdozbiory - programy, foldery, dokumenty, zdjęcia i filmy.
    // Pliki zostają na pulpicie. Na wąskim ekranie, gdzie gwiazdozbiory by się nie zmieściły, grupy są zwykłymi kulami; szukanie i cała grupa używają tego samego układu co planety
    sealed partial class Okno
    {
        static readonly (string Id, string Nazwa, uint Barwa, string Rysunek)[] _grupy = { ("programy", "Programy", 0xFF8FB4FF, "programy"), ("foldery", "Foldery", 0xFFFFD36B, "folder:0:"), ("dokumenty", "Dokumenty", 0xFF5FE3C0, "praca"), ("obrazy", "Zdjęcia i filmy", 0xFFF08BB5, "kino") };
        static readonly string[] _filmy = { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".mpg", ".mpeg", ".ts" };
        internal static string Grupa(Rzecz r)
        {
            if (r.Program) return "programy"; if (r.Folder) return "foldery"; var p = r.Otworz.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && r.Cel != "" ? r.Cel : r.Otworz; string e; try { e = System.IO.Path.GetExtension(p).ToLowerInvariant(); } catch (ArgumentException) { return "dokumenty"; }
            return Array.IndexOf(_filmy, e) >= 0 || Ikony.JestZdjeciem(e) ? "obrazy" : "dokumenty";
        }
        // to, co leży na pulpicie Windows, i to, co użytkownik sam położył na środku - żeby po „Pokaż więcej” nic ze środka nie było nieosiągalne
        List<Rzecz> CalyPulpit() { var l = Wszystko.Where(r => !U.Usuniete.Contains(r.Id) && (r.Pulpit || U.Srodek(r))); return Posortuj(l, w.Id == "" ? sortTeraz = Sort(U.Sort) : Sort(U.Sort)); }
        static List<Rzecz> Posortuj(IEnumerable<Rzecz> l, int jak) => jak == 0 ? l.OrderByDescending(r => r.Ostatnio).ToList() : jak == 1 ? l.OrderByDescending(r => r.Dodano).ToList() : Alfabetycznie(l, r => Krotka(r.Nazwa)).Select(x => x.x).ToList();
        void OtworzPulpit() => Wejdz(new Widok { T = Typ.Pulpit, Tytul = Tr("Pulpit") }, null);
        void OtworzGrupe(string g, Point p) => Wejdz(new Widok { T = Typ.Pulpit, Id = g, Tytul = Tr(_grupy.First(x => x.Id == g).Nazwa) }, p);
        List<Punkt> PunktyPulpitu()
        {
            var l = CalyPulpit(); var gr = l.Select(Grupa).Distinct().Count(); if (w.Id != "") { l = l.Where(r => Grupa(r) == w.Id).ToList(); if (Sortowanie(l.Count) != Sort(U.Sort)) l = Posortuj(l, sortTeraz); } else if (w.Filtr == "" && gr > 1) return _grupy.Where(g => l.Any(r => Grupa(r) == g.Id)).Select(g => new Punkt { T = Tr(g.Nazwa) + ": " + l.Count(r => Grupa(r) == g.Id), Obraz = Kolo.Rysunek(g.Rysunek), A = p => OtworzGrupe(g.Id, p) }).ToList();
            return l.Select(r => new Punkt { R = r, A = p => Otworz(r, p) }).ToList();
        }

        sealed class Gwiazdozbior { internal string Id, Nazwa; internal Brush Barwa; internal List<Rzecz> L; internal Point C; internal Point[] P; internal int Reszta; }
        // null = za ciasno albo jedna grupa; wtedy zwykły układ
        List<Gwiazdozbior> Gwiazdozbiory(double W, double H, out double d, out double sr)
        {
            d = 0; sr = Math.Max(250, H * 0.415); if (w.T != Typ.Pulpit || w.Id != "" || w.Filtr != "") return null; var l = CalyPulpit(); var gr = _grupy.Select(g => new Gwiazdozbior { Id = g.Id, Nazwa = Tr(g.Nazwa), Barwa = Kolo.Jasny ? Ciemniej(g.Barwa) : Kolo.B(g.Barwa), L = l.Where(r => Grupa(r) == g.Id).ToList() }).Where(g => g.L.Count > 0).ToList(); if (gr.Count < 2) return null;
            double bok = (W - sr) / 2 - 14, hx = bok / 2 - 4, hy = H / 4 - 5; var c = new Point(W / 2, H / 2);
            // kule tak duże, jak się da; im większy ekran, tym więcej widać od razu, reszta pod „+N”
            for (d = Math.Min(150, H * 0.135); d >= 78; d -= 2)
            {
                double ry = hy - d / 2, rx = Math.Min(hx - d / 2, ry * 1.4); if (ry < d * 1.03 + 10 || rx < d * 1.03 + 10) continue; int miesci = 5; while (miesci < 12 && Odstep(rx, ry, miesci + 1) >= d + 10) miesci++; if (Odstep(rx, ry, miesci) < d + 10 || miesci < Math.Min(7, gr.Max(g => g.L.Count)) && d > 80) continue;
                for (int i = 0; i < gr.Count; i++)
                {
                    var g = gr[i]; bool lewa = i % 2 == 0, sam = i / 2 == 0 && i + 2 >= gr.Count; g.C = new Point(lewa ? bok / 2 + 4 : W - bok / 2 - 4, sam ? c.Y : i < 2 ? H / 4 : H * 3 / 4); int n = Math.Min(miesci, g.L.Count); g.Reszta = g.L.Count > n ? g.L.Count - n + 1 : 0;
                    g.P = n == 1 ? new[] { new Point(g.C.X, g.C.Y - ry) } : Tarcza.Rowno(g.C.X, g.C.Y, rx, ry, n, 0);
                }
                return gr;
            }
            return null;
        }
        static double Odstep(double rx, double ry, int n) { var p = Tarcza.Rowno(0, 0, rx, ry, n, 0); double m = double.MaxValue; for (int i = 0; i < n; i++) m = Math.Min(m, (p[i] - p[(i + 1) % n]).Length); return m; }
        static Brush Ciemniej(uint b) => Kolo.B(0xFF000000u | (uint)((b >> 16 & 255) * 0.62) << 16 | (uint)((b >> 8 & 255) * 0.62) << 8 | (uint)((b & 255) * 0.62));
        static Brush Prz(Brush b, double k) { var x = b.Clone(); x.Opacity = k; x.Freeze(); return x; }

        void RysujGwiazdozbiory(List<Gwiazdozbior> gr, Point c, double d, double sr, Func<string, double, Brush, Kolo> dodaj)
        {
            void Linia(Geometry g, Brush kreska, double grubosc, Brush tlo = null, bool kropki = false) { var p = new System.Windows.Shapes.Path { Data = g, Stroke = kreska, StrokeThickness = grubosc, Fill = tlo, IsHitTestVisible = false }; if (kropki) { p.StrokeDashArray = new DoubleCollection { 0.1, 4.5 }; p.StrokeDashCap = PenLineCap.Round; } pole.Children.Insert(0, p); }
            foreach (var g in gr)
            {
                if (g.P.Length > 1) { var f = new PathFigure { StartPoint = g.P[0], IsClosed = g.P.Length > 2 }; f.Segments.Add(new PolyLineSegment(g.P.Skip(1), true)); Linia(new PathGeometry(new[] { f }), Prz(g.Barwa, 0.45), 2, g.P.Length > 2 ? Prz(g.Barwa, 0.06) : null); }
                Linia(new LineGeometry(c, g.C), Prz(g.Barwa, 0.4), 2, null, true);
                double s = d * 1.06; var hub = dodaj("g:" + g.Id, s, Kolo.TloProgram); hub.Barwa = hub.BorderBrush = g.Barwa; hub.Tag = 2.5; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; double pt = Kolo.Miesci(g.Nazwa, Math.Max(13, s * 0.145), s * 0.84); var n = Kolo.T(g.Nazwa, pt); n.MaxWidth = s * 0.86; sp.Children.Add(n); sp.Children.Add(Kolo.T(g.L.Count.ToString(), Math.Max(13, s * 0.13), null, g.Barwa)); hub.Content = sp;
                System.Windows.Automation.AutomationProperties.SetName(hub, g.Nazwa + " " + g.L.Count); hub.ToolTip = Listwa.Dymek(Tr("Pokaż całą grupę")); string id = g.Id; hub.Click += (q, e) => OtworzGrupe(id, hub.Srodek); hub.Postaw(pole, g.C);
                for (int i = 0; i < g.P.Length; i++)
                {
                    if (g.Reszta > 0 && i == g.P.Length - 1) { var wi = dodaj("g+" + g.Id, d, Kolo.TloProgram); wi.Barwa = wi.BorderBrush = Prz(g.Barwa, 0.6); wi.Tag = 2.0; wi.Sam("+" + g.Reszta, d * 0.24); wi.ToolTip = Listwa.Dymek(Tr("Pokaż całą grupę")); wi.Click += (q, e) => OtworzGrupe(id, wi.Srodek); wi.Postaw(pole, g.P[i]); break; }
                    var r = g.L[i]; var k = dodaj("r:" + r.Id, d, Kolo.TloProgram); k.R = r; k.Barwa = Prz(g.Barwa, 0.6); k.Tresc(r.Ikona, Krotka(r.Nazwa), d * 0.42, Math.Max(12, d * 0.105), d * 0.82); k.Postaw(pole, g.P[i]); Podlacz(k, () => Otworz(r, k.Srodek));
                }
            }
        }
    }
}
