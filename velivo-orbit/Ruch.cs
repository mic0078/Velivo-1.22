using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🪐 spokojny ruch (właściciel 2026-12-23): małe planety płynące za kulami po liniach orbit albo jeden z trzech ruchów samych kul.
    // Jeden zegar 30 razy na sekundę, przesuwa tylko gotowe obrazy; stoi, gdy Orbit jest zasłonięty, zminimalizowany, otwarte jest menu albo coś się układa
    sealed partial class Okno
    {
        internal const int BezRuchu = 0, MalePlanety = 1, Unoszenie = 2, PowolnaOrbita = 3, OddechSwiatla = 4; internal static readonly string[] Ruchy = { "Bez ruchu", "Małe planety na orbitach", "Unoszenie", "Powolna orbita", "Oddech światła" }, Tempa = { "bardzo powoli", "spokojnie", "żywiej" };
        static readonly double[] _okrazenie = { 150, 90, 55 };

        // elipsa mierzona długością drogi: ta sama prędkość na całym obwodzie
        sealed class Elipsa
        {
            const int K = 720; internal readonly Point C; internal readonly double Rx, Ry; readonly double[] dl = new double[K + 1];
            internal Elipsa(Point c, double rx, double ry) { C = c; Rx = rx; Ry = ry; for (int i = 1; i <= K; i++) dl[i] = dl[i - 1] + (P(i) - P(i - 1)).Length; }
            Point P(double i) { double t = 2 * Math.PI * i / K - Math.PI / 2; return new Point(C.X + Rx * Math.Cos(t), C.Y + Ry * Math.Sin(t)); }
            internal Point Miejsce(double czesc) { double s = (czesc - Math.Floor(czesc)) * dl[K]; int j = Array.BinarySearch(dl, s); if (j < 0) j = ~j; j = Math.Max(1, Math.Min(K, j)); return P(j - 1 + (s - dl[j - 1]) / Math.Max(1e-9, dl[j] - dl[j - 1])); }
            internal double Czesc(Point p) { double t = Math.Atan2((p.Y - C.Y) / Ry, (p.X - C.X) / Rx) + Math.PI / 2; if (t < 0) t += 2 * Math.PI; double i = t * K / (2 * Math.PI); int j = Math.Min(K - 1, (int)i); return (dl[j] + (i - j) * (dl[j + 1] - dl[j])) / dl[K]; }
            internal bool Lezy(Point p) { double x = (p.X - C.X) / Rx, y = (p.Y - C.Y) / Ry; return Math.Abs(x * x + y * y - 1) < 0.03; }
        }
        readonly List<Elipsa> orbity = new List<Elipsa>(); double przebyta; bool zbierze;   // przebyta: jaką część okrążenia przebyły kule w „Powolnej orbicie”; przetrwa przerysowanie
        void Orbita(Point c, double rx, double ry) { if (rx > 20 && ry > 20) orbity.Add(new Elipsa(c, rx, ry)); }
        bool KuleKraza => U.Ruch == PowolnaOrbita && Anim;
        // kule stają tam, dokąd już dopłynęły; środek trochę maleje, żeby przepłynęły nad nim bez dotykania
        void Przeplyn(Tarcza t, Point c)
        {
            if (!KuleKraza || t.Punkty == null || t.Punkty.Length == 0) return; if (t.R2 <= 0) t.Srednica = Math.Max(120, Math.Min(t.Srednica, 2 * (t.Ry - t.R - 8))); var a = new Elipsa(c, t.Rx, t.Ry); var b = t.R2 > 0 ? new Elipsa(c, t.Rx2, t.Ry2) : null;
            t.Punkty = t.Punkty.Select((p, i) => { var e = b != null && i >= t.Zewn ? b : a; return e.Miejsce(e.Czesc(p) + przebyta); }).ToArray();
        }

        // ---------- zegar ----------
        sealed class Ruszany { internal Kolo K; internal Elipsa E; internal double Czesc, Moc = 1, Nr; internal Ellipse Swiatlo; internal Point Baza; }
        sealed class Mala { internal Elipsa E; internal double Czesc, Wolniej; internal TranslateTransform T; }
        readonly List<Ruszany> ruszane = new List<Ruszany>(); readonly List<Mala> male = new List<Mala>(); DispatcherTimer ruchZ; readonly System.Diagnostics.Stopwatch ruchCzas = new System.Diagnostics.Stopwatch(); double ruchT, ruchPoprz, ruchMoc = 1, malaDroga, drogaBazy;
        // tuż przed pokazaniem nowego rysunku, więc nic nie mignie
        void NowyRuch() { ruszane.Clear(); male.Clear(); orbity.Clear(); if (zbierze) return; zbierze = true; Dispatcher.BeginInvoke(new Action(ZbierzRuch), DispatcherPriority.DataBind); }
        void ZbierzRuch()
        {
            zbierze = false; ruszane.Clear(); male.Clear(); foreach (var e in pole.Children.OfType<FrameworkElement>().Where(x => ReferenceEquals(x.Tag, _ozdoba)).ToList()) pole.Children.Remove(e); if (!Anim || U.Ruch == BezRuchu || zamyka) { ruchZ?.Stop(); return; } drogaBazy = przebyta;
            if (U.Ruch == MalePlanety) { for (int i = 0; i < orbity.Count; i++) { bool mala = orbity[i].Rx < H1() * 0.4; int ile = mala ? 1 : i % 2 == 0 ? 3 : 2; for (int j = 0; j < ile; j++) DodajMala(orbity[i], (i * 0.37 + j / (double)ile + (j % 2) * 0.07) % 1, i * 2 + j, i % 2 == 0 ? 1 : 1.35); } }
            else
            {
                int nr = 0; foreach (var k in pole.Children.OfType<Kolo>().Where(k => !k.Srodkowe && k.D >= 60 && (k.R != null || k.Miejsce != null || k.Klucz?.StartsWith("x:", StringComparison.Ordinal) == true)).ToList())
                {
                    var r = new Ruszany { K = k, Nr = nr++, Baza = k.Srodek, E = orbity.FirstOrDefault(e => e.Lezy(k.Srodek)) }; if (U.Ruch == PowolnaOrbita && r.E == null) continue; if (r.E != null) r.Czesc = r.E.Czesc(k.Srodek);
                    if (U.Ruch == OddechSwiatla) { double d = k.D * 1.1; r.Swiatlo = new Ellipse { Width = d, Height = d, Stroke = _swiatla[(nr - 1) % 3], StrokeThickness = k.D * 0.055, Opacity = 0, IsHitTestVisible = false, Tag = _ozdoba }; Canvas.SetLeft(r.Swiatlo, k.Srodek.X - d / 2); Canvas.SetTop(r.Swiatlo, k.Srodek.Y - d / 2); Panel.SetZIndex(r.Swiatlo, -1); pole.Children.Add(r.Swiatlo); } ruszane.Add(r);
                }
            }
            if (ruchZ == null) { ruchZ = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) }; ruchZ.Tick += Dziennik.Pewnie(KrokRuchu); ruchCzas.Start(); } ruchPoprz = ruchCzas.Elapsed.TotalSeconds; if (male.Count + ruszane.Count > 0) { Rusz(0); ruchZ.Start(); } else ruchZ.Stop();
        }
        double H1() => Math.Min(pole.ActualHeight, pole.ActualWidth); static readonly object _ozdoba = new object();
        static readonly Brush[] _swiatla = new[] { 0xFF5FE3C0u, 0xFFB5A6FFu, 0xFFFFD36Bu }.Select(k => { var b = new SolidColorBrush(Color.FromRgb((byte)(k >> 16), (byte)(k >> 8), (byte)k)); b.Freeze(); return (Brush)b; }).ToArray();
        // widać Kosmos i nic się na nim teraz nie dzieje
        bool MozeRuszac => WindowState != WindowState.Minimized && IsVisible && (przestrzen == null ? IsActive : przestrzen.Biezacy == IntPtr.Zero) && nakladka.Visibility != Visibility.Visible && ciagniete == null && !uklada;
        void KrokRuchu()
        {
            double t = ruchCzas.Elapsed.TotalSeconds, dt = Math.Min(0.1, t - ruchPoprz); ruchPoprz = t; if (!MozeRuszac) { ruchZ.Interval = TimeSpan.FromMilliseconds(400); return; } if (ruchZ.Interval.TotalMilliseconds > 100) ruchZ.Interval = TimeSpan.FromMilliseconds(33); Rusz(dt);
        }
        void Rusz(double dt)
        {
            ruchT += dt; double okr = _okrazenie[U.Tempo]; malaDroga += dt / okr; foreach (var m in male) { var p = m.E.Miejsce(m.Czesc + malaDroga / m.Wolniej); m.T.X = p.X; m.T.Y = p.Y; } if (ruszane.Count == 0) return;
            bool nad = pole.IsMouseOver && ruszane.Any(r => r.K.IsMouseOver) || gwiazdka?.IsMouseOver == true || oko?.IsMouseOver == true; ruchMoc += ((nad ? 0 : 1) - ruchMoc) * Math.Min(1, dt * 5);   // kula pod kursorem nie ucieka
            if (U.Ruch == PowolnaOrbita) { przebyta = (przebyta + dt * ruchMoc / (okr * 8)) % 1; foreach (var r in ruszane) { var p = r.E.Miejsce(r.Czesc + przebyta - drogaBazy); r.K.Odsun(p.X - r.Baza.X, p.Y - r.Baza.Y); } }
            else if (U.Ruch == Unoszenie) foreach (var r in ruszane) { r.Moc += ((r.K.IsMouseOver ? 0 : 1) - r.Moc) * Math.Min(1, dt * 5); r.K.Odsun(2.5 * Math.Cos(ruchT * 2 * Math.PI / (8 + r.Nr % 3) + r.Nr * 2.3) * r.Moc, 5 * Math.Sin(ruchT * 2 * Math.PI / (6 + r.Nr % 4) + r.Nr * 1.7) * r.Moc); }
            else if (U.Ruch == OddechSwiatla) foreach (var r in ruszane) { double s = Math.Max(0, Math.Sin(ruchT * 2 * Math.PI / 9 - r.Nr * 2 * Math.PI / ruszane.Count)); r.Swiatlo.Opacity = s * s * s * 0.5; }
        }

        // ---------- małe planety ----------
        static readonly (uint a, uint b, uint c)[] _planety = { (0xFFFFD9B0, 0xFFE08A5A, 0xFF5A2A34), (0xFFC8F5FF, 0xFF4D8FE0, 0xFF16275A), (0xFFE8DCFF, 0xFF9A7FF0, 0xFF33206E), (0xFFC9FFE9, 0xFF3FBF9F, 0xFF0F4A48), (0xFFFFF3C4, 0xFFE8BD55, 0xFF6A4418) }; static readonly double[] _wielkosci = { 13, 8, 10, 9, 11 }; static readonly ImageSource[] _maleObrazy = new ImageSource[5];
        void DodajMala(Elipsa e, double czesc, int nr, double wolniej)
        {
            int i = nr % 5; double s = 5.4 * _wielkosci[i] * Math.Max(0.7, Math.Min(1.4, H1() / 1000)); var t = new TranslateTransform(); var o = new Image { Source = ObrazMalej(i), Width = s, Height = s, IsHitTestVisible = false, Tag = _ozdoba, RenderTransform = t, CacheMode = new BitmapCache(2) };
            Canvas.SetLeft(o, -s / 2); Canvas.SetTop(o, -s / 2); Panel.SetZIndex(o, -1); pole.Children.Add(o); male.Add(new Mala { E = e, Czesc = czesc, Wolniej = wolniej, T = t });
        }
        // co druga z pierścieniem; pierścień przechodzi za i przed planetą
        internal static ImageSource ObrazMalej(int i)
        {
            if (_maleObrazy[i] != null) return _maleObrazy[i]; var (a, b, c) = _planety[i]; Color K(uint k) => Color.FromRgb((byte)(k >> 16), (byte)(k >> 8), (byte)k); var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(-54, -54, 108, 108))));
            var f = new RadialGradientBrush { Center = new Point(0.33, 0.28), GradientOrigin = new Point(0.33, 0.28), RadiusX = 0.85, RadiusY = 0.85 }; f.GradientStops.Add(new GradientStop(K(a), 0)); f.GradientStops.Add(new GradientStop(K(b), 0.55)); f.GradientStops.Add(new GradientStop(K(c), 1));
            bool pierscien = i == 0 || i == 4; Pen P(byte k) => new Pen(new SolidColorBrush(Color.FromArgb(k, 0xFF, 0xE0, 0xA8)), 4); void Luk(bool przod) { var l = Geometry.Parse("M-39,0A39,12 0 0 " + (przod ? "0" : "1") + " 39,0").Clone(); l.Transform = new RotateTransform(-22); g.Children.Add(new GeometryDrawing(null, P((byte)(przod ? 215 : 130)), l)); }
            if (pierscien) Luk(false); g.Children.Add(new GeometryDrawing(f, null, new EllipseGeometry(new Point(0, 0), 20, 20))); if (pierscien) Luk(true); var d = new DrawingImage(g); d.Freeze(); return _maleObrazy[i] = d;
        }
    }
}
