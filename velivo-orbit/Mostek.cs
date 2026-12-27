using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚀 mostek zarządcy plików (właściciel 2026-12-27, film zatwierdzony): kadłub z tą samą świecącą krawędzią co burty kokpitu, szyny na dyski i przyrządy, które kokpit już zna.
    // Nieruchome rysuje się raz, w ruchu są tylko światła: praca dysków, światło na krawędzi i strumień kopiowania
    sealed class Mostek : FrameworkElement
    {
        internal sealed class Dysk { internal string L; internal Point P; internal double R; internal bool Lewa; internal TextBlock Opis; internal string Zwykly; internal double Lampa; }
        internal readonly List<Dysk> Dyski = new List<Dysk>(); internal Rect Strumien; internal double GoraY, DolY;   // głębokość kadłuba na środku
        readonly List<(Point c, double od, double gr, double kat, bool lewa)> szyny = new List<(Point, double, double, double, bool)>(); readonly DrawingVisual kadlub = new DrawingVisual(), ruch = new DrawingVisual();
        internal Mostek(double w, double h) { Width = w; Height = h; IsHitTestVisible = false; AddVisualChild(kadlub); }
        protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => kadlub;
        protected override Size MeasureOverride(Size a) => new Size(Width, Height);
        internal void Szyna(Point c, double od, double grubosc, double kat, bool lewa) => szyny.Add((c, od, grubosc, kat, lewa));

        // światła leżą nad dyskami i kulami, więc mają osobną warstwę
        sealed class Warstwa : FrameworkElement { readonly Visual v; internal Warstwa(Visual v, double w, double h) { this.v = v; Width = w; Height = h; IsHitTestVisible = false; AddVisualChild(v); } protected override int VisualChildrenCount => 1; protected override Visual GetVisualChild(int i) => v; }
        internal FrameworkElement Swiatla() => new Warstwa(ruch, Width, Height);

        const double Bok = 0.335;   // od brzegu do prostej części
        static double B(double t, double a, double b, double c, double d) { double q = 1 - t; return q * q * q * a + 3 * q * q * t * b + 3 * q * t * t * c + t * t * t * d; }
        // punkt krawędzi; u - część drogi od lewej do prawej
        internal Point Krawedz(bool dol, double u)
        {
            double x = u * Width, W = Width, b = W * Bok, g = dol ? DolY : GoraY, z = dol ? DolY - (Height - DolY) * 0.58 : 2; if (x >= b && x <= W - b) return new Point(x, g); double q = x < b ? x : W - x, lo = 0, hi = 1;
            for (int i = 0; i < 16; i++) { double m = (lo + hi) / 2; if (B(m, 0, b * 0.42, b * 0.68, b) < q) lo = m; else hi = m; } return new Point(x, B(lo, z, z + (g - z) * 0.35, g, g));
        }
        StreamGeometry Ksztalt(bool dol, bool pelny)
        {
            double W = Width, b = W * Bok, g = dol ? DolY : GoraY, z = dol ? DolY - (Height - DolY) * 0.58 : 2, brzeg = dol ? Height + 1 : -1; var s = new StreamGeometry(); using (var c = s.Open())
            {
                c.BeginFigure(new Point(0, z), pelny, pelny); c.BezierTo(new Point(b * 0.42, z + (g - z) * 0.35), new Point(b * 0.68, g), new Point(b, g), true, true); c.LineTo(new Point(W - b, g), true, false); c.BezierTo(new Point(W - b * 0.68, g), new Point(W - b * 0.42, z + (g - z) * 0.35), new Point(W, z), true, true); if (pelny) { c.LineTo(new Point(W, brzeg), false, false); c.LineTo(new Point(0, brzeg), false, false); }
            }
            s.Freeze(); return s;
        }
        static Point Na(Point c, double r, double a) => new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
        static Geometry Luk(Point c, double r, double a0, double a1) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(Na(c, r, a0), false, false); x.ArcTo(Na(c, r, a1), new Size(r, r), 0, Math.Abs(a1 - a0) > Math.PI, a1 > a0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false); } g.Freeze(); return g; }
        protected override void OnRender(DrawingContext dc)
        {
            Color K(byte a, uint c) => Color.FromArgb(a, (byte)(c >> 16), (byte)(c >> 8), (byte)c); bool j = Kolo.Jasny; uint fi = 0x7C5CFF, mi = j ? 0x18A98Cu : 0x5FE3C0u; using (var d = kadlub.RenderOpen())
            {
                var ob = new LinearGradientBrush(new GradientStopCollection { new GradientStop(K(255, fi), 0), new GradientStop(K(255, mi), 0.5), new GradientStop(K(255, fi), 1) }, new Point(0, 0), new Point(1, 0)); ob.Freeze(); var ciemny = K(j ? (byte)245 : (byte)248, j ? 0xFFFFFFu : 0x0C0D22u); var jasny = K(j ? (byte)228 : (byte)244, j ? 0xE4DCFAu : 0x222454u);
                var sz = Kolo.B(j ? 0xD8EFE9FFu : 0xE0121432u); var zew = Kolo.B(0xC07C5CFF); foreach (var s in szyny) { double sr = s.lewa ? Math.PI : 0; d.DrawGeometry(null, new Pen(sz, s.gr), Luk(s.c, s.od, sr - s.kat, sr + s.kat)); d.PushOpacity(0.2); d.DrawGeometry(null, new Pen(zew, 8), Luk(s.c, s.od + s.gr / 2, sr - s.kat, sr + s.kat)); d.Pop(); d.DrawGeometry(null, new Pen(zew, 2.2), Luk(s.c, s.od + s.gr / 2, sr - s.kat, sr + s.kat)); }
                foreach (bool dol in new[] { false, true }) { var t = new LinearGradientBrush(dol ? jasny : ciemny, dol ? ciemny : jasny, 90); t.Freeze(); var kr = Ksztalt(dol, false); d.DrawGeometry(t, null, Ksztalt(dol, true)); d.PushOpacity(0.2); d.DrawGeometry(null, new Pen(ob, 9), kr); d.Pop(); d.DrawGeometry(null, new Pen(ob, 2.6), kr); }
            }
        }

        const uint Odczyt = 0xFF5FE3C0, Zapis = 0xFFFF8F6B;
        // czyta, pisze: dyski, na których coś robi sam Orbit - dla sieciowych Windows nie ma licznika; strumien: 0 nie ma, 1 w prawo, -1 w lewo
        internal void Krok(double t, double dt, string czyta, string pisze, double tempo, int strumien)
        {
            int teraz = Environment.TickCount; double Swieze(int kiedy) { double ms = unchecked(teraz - kiedy); return ms < 0 || ms > 60000 ? 0 : dt <= 0 ? (ms < 1200 ? 1 : 0) : Math.Exp(-Math.Max(0, ms - 80) / 160); }
            var lista = Pomiary.Lista; using (var d = ruch.RenderOpen())
            {
                foreach (var x in Dyski)
                {
                    var y = lista.FirstOrDefault(q => x.L.StartsWith(q.L, StringComparison.OrdinalIgnoreCase)); bool r = x.L == czyta, w = x.L == pisze; double o = Math.Max(r ? 1 : 0, y == null ? 0 : Swieze(y.Odczyt)), z = Math.Max(w ? 1 : 0, y == null ? 0 : Swieze(y.Zapis)), v = Math.Max(o, z); x.Lampa = dt <= 0 || v > x.Lampa ? v : Math.Max(v, x.Lampa - dt * 3); bool pisanie = z > o; double mb = pisanie ? Math.Max(w ? tempo / 1e6 : 0, y?.PiszeMB ?? 0) : Math.Max(r ? tempo / 1e6 : 0, y?.CzytaMB ?? 0);
                    var n = v > 0.05 && mb >= 0.05 ? Tr(pisanie ? "zapis " : "odczyt ") + Wskaznik.Ile(mb) : x.Zwykly; if (x.Opis.Text != n) { x.Opis.Text = n; x.Opis.Foreground = n == x.Zwykly ? Kolo.Szary : pisanie ? Kolo.Jasny ? Kolo.Napis : PanelWindows.Barwa(Zapis) : Kolo.Mieta; }
                    var b = PanelWindows.Barwa(pisanie ? Zapis : Odczyt); double m = x.Lampa; if (dt > 0 && m > 0) m *= 0.55 + 0.45 * Math.Sin(t * 26 + x.L[0] * 1.7); var lp = Na(x.P, x.R * 1.02, x.Lewa ? -Math.PI * 0.75 : -Math.PI * 0.25); if (m > 0.03) { d.DrawEllipse(null, new Pen(Wskaznik.Przy(b, m), 4), x.P, x.R + 3, x.R + 3); Wskaznik.Swiatlo(d, b, lp, 13, m); } d.DrawEllipse(m > 0.03 ? Wskaznik.Przy(b, 0.35 + 0.65 * m) : Kolo.Tor, null, lp, 4.6, 4.6);
                }
                if (dt > 0)
                {
                    var bl = Kolo.Jasny ? PanelWindows.Barwa(0xFF7C5CFF) : Brushes.White; foreach (bool dol in new[] { false, true }) for (int i = 0; i < 9; i++) { double u = (t * 0.075 + (dol ? 0.5 : 0) - i * 0.0028 + 2) % 1, moc = (1 - i / 9.0) * Math.Min(1, Math.Sin(u * Math.PI) * 3); var p = Krawedz(dol, dol ? u : 0.13 + 0.74 * u); if (i == 0) Wskaznik.Swiatlo(d, PanelWindows.Barwa(Odczyt), p, 18, moc); d.DrawEllipse(Wskaznik.Przy(bl, moc * 0.9), null, p, 2.8 - i * 0.2, 2.8 - i * 0.2); }
                    if (strumien != 0) for (int i = 0; i < 36; i++) { double f = (t * 0.62 + i * 0.6180339) % 1, y = Strumien.Y + Strumien.Height * (0.5 + 0.5 * Math.Sin(i * 12.9) * (0.35 + Math.Abs(f - 0.5) * 1.2)), x = Strumien.X + Strumien.Width * (strumien > 0 ? f : 1 - f), dl = strumien > 0 ? -26 : 26; d.DrawLine(Wskaznik.Kreska(Wskaznik.Przy(i % 4 == 0 ? bl : PanelWindows.Barwa(Odczyt), Math.Sin(Math.PI * f) * 0.85), 1.6 + i % 3 * 0.8), new Point(x, y), new Point(Math.Max(Strumien.X, Math.Min(Strumien.Right, x + dl)), y)); }
                }
            }
        }
    }

    // 📈 odczyt i zapis wszystkich dysków: liczby i wykres z ostatnich piętnastu sekund
    sealed class WykresDyskow : FrameworkElement
    {
        const int Ile = 60; readonly double[] r = new double[Ile], w = new double[Ile]; double od; readonly DrawingVisual v = new DrawingVisual(), tlo = new DrawingVisual();
        internal WykresDyskow(double s, double h) { Width = s; Height = h; AddVisualChild(tlo); AddVisualChild(v); ToolTip = Listwa.Dymek(Tr("Dyski: ile teraz czytają i zapisują")); }
        protected override int VisualChildrenCount => 2; protected override Visual GetVisualChild(int i) => i == 0 ? tlo : v; protected override Size MeasureOverride(Size a) => new Size(Width, Height);
        protected override void OnRender(DrawingContext dc) { using (var d = tlo.RenderOpen()) { var ra = Height / 2; d.DrawRoundedRectangle(Kolo.TloPola, new Pen(Kolo.Linia, 1), new Rect(0, 0, Width, Height), ra, ra); } Rysuj(); }
        internal void Krok(double dt) { od += dt; if (od < 0.25 && dt > 0) return; od = 0; double a = 0, b = 0; foreach (var x in Pomiary.Lista) { a += x.CzytaMB; b += x.PiszeMB; } Array.Copy(r, 1, r, 0, Ile - 1); Array.Copy(w, 1, w, 0, Ile - 1); r[Ile - 1] = a; w[Ile - 1] = b; Rysuj(); }
        void Rysuj()
        {
            double h = Height, W = Width, x0 = W * 0.52, sz = W * 0.42, naj = Math.Max(5, Math.Max(r.Max(), w.Max())); var zi = PanelWindows.Barwa(0xFF5FE3C0); var po = PanelWindows.Barwa(0xFFFF8F6B); using (var d = v.RenderOpen())
            {
                void Li(double[] q, Brush b) { var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < Ile; i++) { var p = new Point(x0 + sz * i / (Ile - 1), h * 0.84 - h * 0.62 * Math.Sqrt(q[i] / naj)); if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true); } g.Freeze(); d.DrawGeometry(null, Wskaznik.Kreska(Wskaznik.Przy(b, 0.25), 6), g); d.DrawGeometry(null, Wskaznik.Kreska(b, 2.2), g); }
                Li(r, zi); Li(w, po); double sr = W * 0.29, f = Math.Max(11, h * 0.165), m = Math.Max(10, h * 0.125); Wskaznik.Napis(d, Tr("odczyt"), m, Kolo.Szary, sr, h * 0.2, W * 0.4); Wskaznik.Napis(d, Wskaznik.Ile(r[Ile - 1]) + " MB/s", f, Kolo.Mieta, sr, h * 0.38, W * 0.42); Wskaznik.Napis(d, Tr("zapis"), m, Kolo.Szary, sr, h * 0.6, W * 0.4); Wskaznik.Napis(d, Wskaznik.Ile(w[Ile - 1]) + " MB/s", f, po, sr, h * 0.78, W * 0.42);
            }
        }
    }

    sealed partial class Okno
    {
        Mostek mostek; WykresDyskow mostekW; readonly List<Wskaznik> przyrzady = new List<Wskaznik>();
        bool WidacMostek => mostek != null && w.T == Typ.Zarzadca && WidacKosmos && !zamyka && !naPulpicieW; const int PomiaryMostka = Pomiary.Procesor | Pomiary.Pamiec | Pomiary.Grafika | Pomiary.Siec | Pomiary.Dyski;
        void BezMostka() { mostek = null; mostekW = null; przyrzady.Clear(); }
        // przyrządy w dolnych rogach kadłuba; wolne - szerokość dla przycisków pośrodku
        double Przyrzady(double W, double H, double k)
        {
            double x = 12; void Z(string id, double r, double cx, bool prawo) { if (!stanyKokpitu.TryGetValue("m:" + id, out var st)) st = stanyKokpitu["m:" + id] = new StanWskaznika(); var q = new Wskaznik(id, r, true, prawo, st) { Srodek = new Point(cx, H - r - 18) }; Canvas.SetLeft(q, cx - r); Canvas.SetTop(q, H - 2 * r - 18); q.ToolTip = Listwa.Dymek(Wskaznik.Nazwa(id)); System.Windows.Automation.AutomationProperties.SetName(q, Wskaznik.Nazwa(id)); pole.Children.Add(q); przyrzady.Add(q); }
            foreach (var (id, r) in new[] { ("cpu", 58 * k), ("ram", 50 * k), ("gpu", 44 * k) }) { Z(id, r, x + r, false); x += 2 * r + 8; } double rs = 58 * k; Z("siec", rs, W - 12 - rs, true); mostekW = new WykresDyskow(220 * k, 92 * k); double lx = W - 12 - 2 * rs - 10 - 220 * k; Canvas.SetLeft(mostekW, lx); Canvas.SetTop(mostekW, H - 92 * k - 20); pole.Children.Add(mostekW); return 2 * (Math.Min(W / 2 - x, lx - W / 2) - 12);
        }
        void KrokMostka(double t, double dt)
        {
            if (mostek == null) return; foreach (var x in przyrzady) x.Krok(t, dt); if (dt > 0) mostekW?.Krok(dt); else mostekW?.Krok(0); var k = trwa; string Lit(string p) => p != null && p.Length > 1 && p[1] == ':' ? p.Substring(0, 2).ToUpperInvariant() : ""; bool idzie = k != null && !k.Liczy; string cz = idzie ? Lit(k.Skad.FirstOrDefault()) : "", pi = idzie ? Lit(k.Dokad) : "";
            bool P(Bok s) => k != null && string.Equals(s.Folder, k.Dokad, StringComparison.OrdinalIgnoreCase); mostek.Krok(t, dt, cz, pi, tempoKopii, !idzie ? 0 : P(zP) ? 1 : P(zL) ? -1 : 0);
        }
    }
}
