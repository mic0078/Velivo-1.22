using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace VelivoOrbit
{
    // ✨ efekt dookoła planety albo księżyca tam, gdzie jest kursor (właściciel 2026-12-23, trzy do wyboru w Ustawieniach).
    // Jeden element pod kulami; rysuje tylko, gdy kursor jest na planecie i chwilę po zjechaniu - poza tym nie zajmuje procesora.
    // Idzie w jednym takcie z planetami i słońcem (Takt.cs). Gdy rysował się przy każdym odświeżeniu ekranu, karta liczyła przez niego także słońce do 100 razy na sekundę: karta 49 % zamiast 36 %, procesor 73 % zamiast 47 % jednego rdzenia (pomiar właściciela, 2026-12-29)
    sealed class Efekt : FrameworkElement
    {
        internal const int Bez = 0, Iskra = 1, Zorza = 2, Pyl = 3;
        internal static readonly string[] Nazwy = { "Bez efektu", "Iskra na orbicie", "Zorza", "Gwiezdny pył" };
        const double Tau = Math.PI * 2; struct Ziarno { internal double A, M, Szyb, Obrot, Wiel, T, Czas; internal int Barwa; internal bool Gwiazda; }
        readonly Canvas pole; readonly Random los = new Random(); readonly List<(double a, double t)> slad = new List<(double, double)>(); readonly List<Ziarno> pyl = new List<Ziarno>();
        Kolo kolo; int jaki; double kat, moc, sypie, teraz, cel, stoi, byla; readonly Takt takt; readonly System.Diagnostics.Stopwatch zegar = System.Diagnostics.Stopwatch.StartNew();

        internal Efekt(Canvas pole) { this.pole = pole; takt = new Takt(Okno.Klatka, Klatka); IsHitTestVisible = false; Panel.SetZIndex(this, -1); }
        internal bool Dziala => takt.IsEnabled;

        internal void Wejdz(Kolo k, int ktory)
        {
            if (ktory == Bez) return; if (kolo != k || moc < 0.02) { slad.Clear(); pyl.Clear(); moc = 0; } kolo = k; jaki = ktory; kat = Kierunek();
            if (Parent != pole) { (Parent as Panel)?.Children.Remove(this); pole.Children.Add(this); } Width = Height = k.D * 1.9; Canvas.SetLeft(this, k.Srodek.X - Width / 2); Canvas.SetTop(this, k.Srodek.Y - Height / 2);
            if (!Dziala) { byla = zegar.Elapsed.TotalSeconds; takt.Start(); }
        }
        internal void Stop() { if (!Dziala) return; takt.Stop(); moc = 0; slad.Clear(); pyl.Clear(); kolo = null; InvalidateVisual(); }
        double Kierunek() { var p = Mouse.GetPosition(pole); return Math.Atan2(p.Y - kolo.Srodek.Y, p.X - kolo.Srodek.X); }

        void Klatka()
        {
            teraz = zegar.Elapsed.TotalSeconds; double dt = Math.Min(0.1, teraz - byla); byla = teraz;
            if (Parent != pole || kolo == null || !kolo.IsVisible || kolo.Parent != pole) { Stop(); return; }   // ekran narysowany od nowa
            if (Window.GetWindow(this) is Okno o) takt.Co = o.OdstepKlatek;
            bool nad = kolo.IsMouseOver && kolo.IsHitTestVisible && Window.GetWindow(this)?.IsActive == true; Krok(dt, nad);   // pod innym programem gaśnie i przestaje pracować
            if (moc < 0.01 && !nad && pyl.Count == 0) { Stop(); return; } InvalidateVisual();
        }
        internal void Krok(double dt, bool nad)
        {
            moc += ((nad ? 1 : 0) - moc) * Math.Min(1, dt * (nad ? 6 : 3)); double r = nad ? ((Kierunek() - kat + Math.PI * 3) % Tau + Tau) % Tau - Math.PI : 0;
            if (jaki == Iskra)
            {
                // kursor stoi - iskra krąży sama; ruszył się - goni go
                if (nad) { double c = Kierunek(); if (Math.Abs(c - cel) > 0.02) { cel = c; stoi = 0; } else stoi += dt; } kat += stoi > 0.5 ? dt * 2.4 : r * Math.Min(1, dt * 5) + dt * 0.5 * moc; slad.Add((kat, teraz)); slad.RemoveAll(x => teraz - x.t > 0.75);
            }
            else if (jaki == Zorza) kat += r * Math.Min(1, dt * 7);
            else
            {
                kat += r * Math.Min(1, dt * 9); if (nad) sypie += dt * 34;
                for (; sypie > 1; sypie--) pyl.Add(new Ziarno { A = kat + (los.NextDouble() + los.NextDouble() - 1) * 0.75, M = 103, Szyb = 14 + los.NextDouble() * 26, Obrot = (los.NextDouble() - 0.5) * 0.35, Wiel = 1.2 + los.NextDouble() * 3.2, Czas = 1.1 + los.NextDouble() * 1.1, Barwa = los.Next(5), Gwiazda = los.NextDouble() < 0.3 });
                for (int i = pyl.Count - 1; i >= 0; i--) { var z = pyl[i]; z.T += dt; if (z.T >= z.Czas) { pyl.RemoveAt(i); continue; } z.M += z.Szyb * dt; z.A += z.Obrot * dt; pyl[i] = z; }
            }
        }

        // ---------- rysowanie: planeta ma tu zawsze promień 105 ----------
        static Color C(uint k) => Color.FromArgb((byte)(k >> 24), (byte)(k >> 16), (byte)(k >> 8), (byte)k);
        static Brush Plama(uint a, uint b, uint c, double p) { var g = new RadialGradientBrush { GradientStops = { new GradientStop(C(a), 0), new GradientStop(C(b), p), new GradientStop(C(c), 1) } }; g.Freeze(); return g; }
        static Pen Pioro(uint k, double w, PenLineCap c = PenLineCap.Round) { var p = new Pen(Kolo.B(k), w) { StartLineCap = c, EndLineCap = c }; p.Freeze(); return p; }
        static readonly Brush _blask = Plama(0xFFFFF0CF, 0xCCFFD36B, 0x00FFD36B, 0.25); static readonly Brush[] _zorza = { Plama(0xF25FE3C0, 0x595FE3C0, 0x005FE3C0, 0.45), Plama(0xF28FB4FF, 0x598FB4FF, 0x008FB4FF, 0.45), Plama(0xF2B5A6FF, 0x59B5A6FF, 0x00B5A6FF, 0.45), Plama(0xF2FF8F6B, 0x59FF8F6B, 0x00FF8F6B, 0.45) };
        static readonly uint[] _ciemne = { 0xFFFFF0CF, 0xFFFFD36B, 0xFFB5A6FF, 0xFF5FE3C0, 0xFF8FB4FF }, _jasne = { 0xFFFF8F6B, 0xFFE0A020, 0xFF6A4BD6, 0xFF1FA586, 0xFF2F66B4 };
        static readonly Brush[] _pylC = Array.ConvertAll(_ciemne, Kolo.B), _pylJ = Array.ConvertAll(_jasne, Kolo.B); static readonly Geometry _gwiazda = Gwiazda();
        static Geometry Gwiazda() { var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < 8; i++) { double l = i % 2 == 0 ? 1 : 0.32, b = i * Math.PI / 4; var p = new Point(Math.Cos(b) * l, Math.Sin(b) * l); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, false, false); } g.Freeze(); return g; }
        static Point Na(double a, double r) => new Point(Math.Cos(a) * r, Math.Sin(a) * r);

        protected override void OnRender(DrawingContext d)
        {
            if (moc < 0.01 && pyl.Count == 0 || kolo == null) return; bool j = Kolo.Jasny; double sk = kolo.D * 1.06 / 210; d.PushTransform(new MatrixTransform(sk, 0, 0, sk, Width / 2, Height / 2)); if (jaki != Pyl) d.PushOpacity(moc);
            if (jaki == Iskra)
            {
                const double Q = 124; d.DrawEllipse(null, Pioro(j ? 0x666D62B0u : 0x3AFFFFFFu, 1.5), new Point(), Q, Q);
                for (int i = 1; i < slad.Count; i++) { double q = (double)i / slad.Count; uint alfa = (uint)(q * q * 0.9 * 255) << 24; d.DrawLine(Pioro(alfa | (q > 0.7 ? j ? 0xFF8F6Bu : 0xFFD36Bu : j ? 0x1FA586u : 0x5FE3C0u), 1 + q * 5), Na(slad[i - 1].a, Q), Na(slad[i].a, Q)); }
                var p = Na(kat, Q); d.DrawEllipse(_blask, null, p, 20, 20); d.DrawEllipse(j ? _pylJ[0] : Brushes.White, null, p, 4.5, 4.5);
            }
            else if (jaki == Zorza)
            {
                for (int i = 0; i < 4; i++) { double z = 52 + Math.Sin(teraz / 0.8 + i) * 8; d.PushOpacity(0.75); d.DrawEllipse(_zorza[i], null, Na(kat + (i - 1.5) * 0.34 + Math.Sin(teraz / 0.9 + i * 1.7) * 0.16, 109 + Math.Sin(teraz / 0.7 + i * 2) * 6), z, z); d.Pop(); }
                for (int i = 0; i < 24; i++) { double q = (i - 11.5) / 12, a = kat + q * 1.1; d.DrawLine(Pioro((uint)(Math.Pow(1 - Math.Abs(q), 1.6) * 255) << 24 | (j ? 0x1FA586u : 0xC9FFF0u), 3, PenLineCap.Flat), Na(a - 0.047, 106), Na(a + 0.047, 106)); }
            }
            else foreach (var z in pyl)
                {
                    double u = z.T / z.Czas; var p = Na(z.A, z.M); d.PushOpacity(Math.Min(1, u * 6) * (1 - u) * (0.75 + 0.25 * Math.Sin(teraz / 0.09 + z.Szyb))); var b = (j ? _pylJ : _pylC)[z.Barwa];
                    if (z.Gwiazda) { d.PushTransform(new MatrixTransform(z.Wiel * 2, 0, 0, z.Wiel * 2, p.X, p.Y)); d.DrawGeometry(b, null, _gwiazda); d.Pop(); } else d.DrawEllipse(b, null, p, z.Wiel * 0.7, z.Wiel * 0.7); d.Pop();
                }
            if (jaki != Pyl) d.Pop(); d.Pop();
        }
    }
}
