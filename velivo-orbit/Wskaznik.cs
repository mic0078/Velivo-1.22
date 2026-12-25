using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // X i Y środka jako część ekranu Kosmosu (pusty X = samo dobiera miejsce), S = wielkość, 1 = zwykła
    public sealed class MiejsceWskaznika { public double? X { get; set; } public double Y { get; set; } public double S { get; set; } = 1; }

    // to, co wskaźnik pokazuje w tej chwili; przeżywa przerysowanie Kosmosu, więc nic nie skacze
    sealed class StanWskaznika { internal double V, Ped, Liczba, OdLiczby, A, B, FazaA, FazaB, Lampa; internal readonly double[] Slupki = new double[10]; internal bool Zna; internal string Slad = ""; }

    // 🧭 jeden wskaźnik kokpitu: tarcza (Kula) albo napis z paskiem (szyna). Nieruchome tło rysuje się raz, ruchoma część tylko wtedy, gdy coś się zmieni
    sealed class Wskaznik : FrameworkElement
    {
        internal readonly string Id; internal readonly double R; internal readonly bool Kula, Prawo; readonly StanWskaznika s; readonly DrawingVisual tlo = new DrawingVisual { CacheMode = new BitmapCache(2) }, ruch = new DrawingVisual(), napisy = new DrawingVisual(); string sladN;   // napisy na osobnej warstwie: liczenie liter jest najdroższe, więc tylko przy zmianie liczby
        internal Point Srodek;
        internal Wskaznik(string id, double r, bool kula, bool prawo, StanWskaznika s) { Id = id; R = r; Kula = kula || id == "siec" || id == "dzwiek"; Prawo = prawo; this.s = s; Width = Kula ? 2 * r : 118 * r / 50; Height = Kula ? 2 * r : (id.StartsWith("d:", StringComparison.Ordinal) ? 52 : 92) * r / 50; AddVisualChild(tlo); AddVisualChild(ruch); AddVisualChild(napisy); s.Slad = ""; }
        protected override int VisualChildrenCount => 3; protected override Visual GetVisualChild(int i) => i == 0 ? tlo : i == 1 ? ruch : napisy;
        protected override Size MeasureOverride(Size a) => new Size(Width, Height);

        internal static string Nazwa(string id) => id == "cpu" ? Tr("Procesor") : id == "ram" ? Tr("Pamięć") : id == "gpu" ? Tr("Grafika") : id == "bat" ? Tr("Bateria") : id == "siec" ? Tr("Sieć") : id == "dzwiek" ? Tr("Dźwięk") : Tr("Dysk ") + id.Substring(2) + ":";
        internal static uint Barwa(string id) => id == "ram" ? 0xFFB5A6FF : id == "gpu" ? 0xFF8FB4FF : id == "bat" ? 0xFFFFD36B : 0xFF5FE3C0;
        internal static float Wartosc(string id) => id == "cpu" ? Pomiary.Cpu : id == "ram" ? Pomiary.Ram : id == "gpu" ? Pomiary.Gpu : Pomiary.Bat;
        const uint Zielona = 0xFF5FE3C0, Pomarancz = 0xFFFF8F6B, Czerwona = 0xFFFF6B81;
        static readonly Typeface pismo = new Typeface(Kolo.Czcionka, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        static FormattedText Pisz(string t, double w, Brush b) => new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, pismo, Math.Max(1, w), b, 1.0);
        internal static void Napis(DrawingContext d, string t, double w, Brush b, double x, double y, double maks = 0) { var f = Pisz(t, w, b); if (maks > 0 && f.Width > maks) f = Pisz(t, w * maks / f.Width, b); d.DrawText(f, new Point(x - f.Width / 2, y - f.Height / 2)); }
        internal static Pen Kreska(Brush b, double g) { var p = new Pen(b, g) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; if (b.IsFrozen) p.Freeze(); return p; }
        // pędzle liczone raz: kokpit rysuje się 30 razy na sekundę i nie może przy tym śmiecić w pamięci
        static readonly Dictionary<(Brush, int), Brush> przygaszone = new Dictionary<(Brush, int), Brush>(); static readonly Dictionary<(Color, int), Brush> blaski = new Dictionary<(Color, int), Brush>();
        internal static Brush Przy(Brush b, double o)
        {
            int p = (int)Math.Round(Math.Max(0, Math.Min(1, o)) * 32); if (p == 32) return b; if (przygaszone.TryGetValue((b, p), out var g)) return g; if (przygaszone.Count > 1500) przygaszone.Clear(); var n = b.Clone(); n.Opacity = p / 32.0; n.Freeze(); return przygaszone[(b, p)] = n;
        }
        internal static void Swiatlo(DrawingContext d, Brush b, Point p, double wr, double moc)
        {
            var z = ((SolidColorBrush)b).Color; int m = (int)Math.Round(Math.Max(0, Math.Min(1, moc)) * 16); if (m == 0) return; if (!blaski.TryGetValue((z, m), out var g)) { if (blaski.Count > 400) blaski.Clear(); var n = new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb((byte)(200 * m / 16), z.R, z.G, z.B), 0), new GradientStop(Color.FromArgb((byte)(90 * m / 16), z.R, z.G, z.B), 0.45), new GradientStop(Color.FromArgb(0, z.R, z.G, z.B), 1) } }; n.Freeze(); g = blaski[(z, m)] = n; } d.DrawEllipse(g, null, p, wr, wr);
        }
        static Point NaKole(Point c, double r, double stopnie) { double a = stopnie * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
        static void Wycinek(DrawingContext d, Pen p, Point c, double r, double od, double ile) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(NaKole(c, r, od), false, false); x.ArcTo(NaKole(c, r, od + ile), new Size(r, r), 0, ile > 180, SweepDirection.Clockwise, true, false); } g.Freeze(); d.DrawGeometry(null, p, g); }
        internal static Geometry Luk(Point c, double r, double czesc)
        {
            czesc = Math.Max(0.004, Math.Min(0.9999, czesc)); Point P(double k) { double a = (135 + 270 * k) * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
            var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(P(0), false, false); x.ArcTo(P(czesc), new Size(r, r), 0, czesc > 2 / 3.0, SweepDirection.Clockwise, true, false); } g.Freeze(); return g;
        }

        // ---------- nieruchome ----------
        protected override void OnRender(DrawingContext d) { using (var t = tlo.RenderOpen()) Tlo(t); }   // osobna warstwa, bo tylko taka może leżeć na karcie jako gotowy obraz
        void Tlo(DrawingContext d)
        {
            var c = new Point(Width / 2, Height / 2); double r = R;
            if (!Kula) { d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); double k = r / 50; if (!Id.StartsWith("d:", StringComparison.Ordinal)) { var f = Pisz(Nazwa(Id), 16 * k, Kolo.Szary); d.DrawText(f, new Point(Prawo ? Width - f.Width : 0, 0)); } else { var f = Pisz(Id.Substring(2) + ":", 31 * k, Kolo.Napis); d.DrawText(f, new Point(Prawo ? Width - 36 * k - f.Width : 36 * k, (Height - f.Height) / 2)); } return; }
            Brush Z(string n) => Application.Current?.TryFindResource(n) as Brush; d.DrawEllipse(Kolo.KulaCien, null, new Point(c.X, c.Y + r * 0.07), r * 1.18, r * 1.18); d.DrawEllipse(Kolo.TloProgram, new Pen(Kolo.Linia, 1), c, r, r); foreach (var n in new[] { "KulaBrzeg", "KulaOdbicie", "KulaPolysk" }) if (Z(n) is Brush b) d.DrawEllipse(b, null, c, r, r);
            if (Id.StartsWith("d:", StringComparison.Ordinal)) { Napis(d, Id.Substring(2) + ":", r * 0.74, Kolo.Napis, c.X, c.Y - r * 0.06); return; }
            double w = r - Math.Max(6, r * 0.12);
            if (Id == "siec") { Napis(d, Nazwa(Id), Math.Max(10.5, r * 0.18), Kolo.Szary, c.X, c.Y + r * 0.72, r * 0.9); Napis(d, "MB/s", Math.Max(9.5, r * 0.13), Kolo.Szary, c.X, c.Y + r * 0.54); return; } if (Id == "dzwiek") { Napis(d, Nazwa(Id), Math.Max(10.5, r * 0.2), Kolo.Szary, c.X, c.Y + r * 0.56, r * 1.3); return; }
            for (int i = 0; i <= 20; i++) { double a = (135 + 13.5 * i) * Math.PI / 180, k = w - r * (i % 5 == 0 ? 0.15 : 0.11), z = w - r * 0.075; d.DrawLine(new Pen(Przy(Kolo.Napis, i % 5 == 0 ? 0.5 : 0.22), 1.3), new Point(c.X + k * Math.Cos(a), c.Y + k * Math.Sin(a)), new Point(c.X + z * Math.Cos(a), c.Y + z * Math.Sin(a))); }
            d.DrawGeometry(null, Kreska(Kolo.Tor, r * 0.075), Luk(c, w, 1)); Napis(d, Nazwa(Id), Math.Max(10.5, r * 0.19), Kolo.Szary, c.X, c.Y + r * 0.36, r * 1.12);
        }

        // ---------- ruchome ----------
        // dt = 0: bez animacji (właściciel zatrzymał ruch) - od razu na miejsce, bez mrugania, rysowane tylko przy zmianie.
        // W ruchu wskaźnik żyje cały czas, nie tylko przy nowej liczbie (właściciel 2026-12-25: „jakby spały”): sprężysta wskazówka, światło biegnące po łuku, wirujący pierścień - tym szybciej, im więcej się dzieje
        internal void Krok(double t, double dt)
        {
            string slad = null; double Do(double jest, double ma, double v) => dt <= 0 ? ma : jest + (ma - jest) * Math.Min(1, dt * v);
            if (Id.StartsWith("d:", StringComparison.Ordinal))
            {
                var y = Pomiary.Lista.FirstOrDefault(x => x.L == Id.Substring(2)); int teraz = Environment.TickCount; double M(int kiedy) { double ms = unchecked(teraz - kiedy); return ms < 0 || ms > 60000 ? 0 : dt <= 0 ? (ms < 1200 ? 1 : 0) : Math.Exp(-Math.Max(0, ms - 60) / 110); }
                s.A = y == null ? 0 : M(y.Odczyt); s.B = y == null ? 0 : M(y.Zapis); double v = Math.Max(s.A, s.B); s.Lampa = dt <= 0 ? v : v * (0.62 + 0.38 * Math.Sin(t * 47 + Id[2])); if (s.Lampa < 0.02) s.Lampa = 0; s.V = Do(s.V, v, v > s.V ? 12 : 2.2); s.FazaA = (s.FazaA + dt * (28 + 430 * s.V)) % 360; slad = (s.B > s.A ? "z" : "o") + v;
            }
            else if (Id == "siec")
            {
                s.A = Do(s.A, Pomiary.Pobiera, 5); s.B = Do(s.B, Pomiary.Wysyla, 5); double P(double mb) => mb < 0.002 ? 0.1 : 0.28 + Math.Min(1.7, Math.Sqrt(mb) * 0.42); s.FazaA = (s.FazaA + dt * P(s.A)) % 1; s.FazaB = (s.FazaB + dt * P(s.B)) % 1; slad = Ile(s.A) + "|" + Ile(s.B);
            }
            else if (Id == "dzwiek")
            {
                // fala z ostatnich chwil płynie w lewo; głośność w decybelach, więc widać też ciche miejsca
                double g = Pomiary.Glosno, ma = g < 0.0025 ? 0 : Math.Max(0, Math.Min(1, 1 + 20 * Math.Log10(g) / 46)); s.V = dt <= 0 ? ma : ma > s.V ? s.V + (ma - s.V) * Math.Min(1, dt * 30) : Math.Max(ma, s.V - dt * 2.4); s.FazaA += dt / 0.075; s.FazaB = (s.FazaB + dt * 3.4) % (2 * Math.PI);
                while (s.FazaA >= 1) { s.FazaA -= 1; for (int i = 0; i < 9; i++) s.Slupki[i] = s.Slupki[i + 1]; s.Slupki[9] = s.V; } if (dt <= 0) for (int i = 0; i < 10; i++) s.Slupki[i] = ma; else s.Slupki[9] = Math.Max(s.Slupki[9], s.V); slad = (int)(ma * 40) + "";
            }
            else
            {
                double w = Wartosc(Id); brak = w < 0; if (brak) { slad = "brak"; s.V = s.Ped = 0; }
                else
                {
                    if (dt <= 0) { s.V = w; s.Ped = 0; } else for (double z = dt; z > 0; z -= 0.02) { double k = Math.Min(0.02, z); s.Ped += ((w - s.V) * 42 - s.Ped * 8.5) * k; s.V += s.Ped * k; } s.V = Math.Max(0, Math.Min(100, s.V)); s.OdLiczby += dt; if (dt <= 0 || !s.Zna || s.OdLiczby > 0.3) { s.Liczba = Math.Round(dt <= 0 ? w : s.V); s.OdLiczby = 0; }
                    s.Lampa = Alarm ? dt <= 0 || Math.Sin(t * 9) > 0 ? 1 : 0.2 : 0; s.FazaA = (s.FazaA + dt * (Id == "bat" ? Pomiary.Laduje ? 0.45 : 0.12 : 0.2 + s.V / 100 * 0.95)) % 1; s.FazaB = (s.FazaB + dt * (Id == "bat" || Id == "ram" ? 14 : 22 + s.V * 3.4)) % 360; slad = s.Liczba + "|" + s.Lampa + Pomiary.Laduje;
                }
            }
            s.Zna = true; stoi = dt <= 0; if (stoi && slad == s.Slad) return; s.Slad = stoi ? slad : ""; using (var d = ruch.RenderOpen()) Ruchome(d);
            var n = Id.StartsWith("d:", StringComparison.Ordinal) || Id == "dzwiek" ? "" : Id == "siec" ? Ile(s.A) + "|" + Ile(s.B) : brak ? "–" : s.Liczba + "%"; if (n == sladN) return; sladN = n; if (n != "") using (var d = napisy.RenderOpen()) Napisy(d);
        }
        void Napisy(DrawingContext d)
        {
            var c = new Point(Width / 2, Height / 2); if (Id.StartsWith("d:", StringComparison.Ordinal) || Id == "dzwiek") return;
            if (Id == "siec") { Napis(d, Ile(s.A), Math.Max(10.5, R * 0.25), PanelWindows.Barwa(Zielona), c.X - R * 0.33, c.Y + R * 0.36, R * 0.62); Napis(d, Ile(s.B), Math.Max(10.5, R * 0.25), PanelWindows.Barwa(Pomarancz), c.X + R * 0.33, c.Y + R * 0.36, R * 0.62); return; }
            var t = brak ? "–" : s.Liczba + "%"; if (Kula) { Napis(d, t, R * 0.46, Kolo.Napis, c.X, c.Y - R * 0.02); return; } var n = Pisz(t, 31 * R / 50, Kolo.Napis); d.DrawText(n, new Point(Prawo ? Width - n.Width : 0, 20 * R / 50));
        }
        bool brak, stoi;
        bool Alarm => Id == "bat" ? s.V < 15 && !Pomiary.Laduje : s.V > 85;
        internal static string Ile(double mb) => mb < 0.05 ? "0" : mb < 10 ? mb.ToString("0.0", CultureInfo.CurrentCulture) : mb.ToString("0", CultureInfo.CurrentCulture);
        void Ruchome(DrawingContext d)
        {
            var c = new Point(Width / 2, Height / 2); double r = R, k = r / 50; Brush B(uint x) => PanelWindows.Barwa(x);
            if (Id.StartsWith("d:", StringComparison.Ordinal))
            {
                var b = B(s.B > s.A ? Pomarancz : Zielona); double v = s.Lampa;
                if (Kula) { if (v > 0) { double w = r * 0.88; d.DrawEllipse(null, new Pen(Przy(b, v * 0.35), r * 0.24), c, w + r * 0.1, w + r * 0.1); } d.DrawEllipse(null, new Pen(Przy(b, 0.16 + 0.6 * v), Math.Max(2, r * 0.07)), c, r * 0.86, r * 0.86); if (!stoi) { var pw = Kreska(Przy(b, 0.42 + 0.58 * s.V), Math.Max(2, r * 0.085)); Wycinek(d, pw, c, r * 0.86, s.FazaA, 62); Wycinek(d, pw, c, r * 0.86, s.FazaA + 180, 62); } var p = new Point(c.X, c.Y + r * 0.55); if (v > 0) Swiatlo(d, b, p, r * 0.36, v); d.DrawEllipse(v > 0.08 ? Przy(b, 0.35 + 0.65 * v) : Kolo.Tor, null, p, r * 0.11, r * 0.11); return; }
                double lx = Prawo ? Width - 13 * k : 13 * k; if (v > 0) Swiatlo(d, b, new Point(lx, c.Y), 26 * k, v); d.DrawEllipse(v > 0.08 ? Przy(b, 0.35 + 0.65 * v) : Kolo.Tor, new Pen(Kolo.Linia, 1), new Point(lx, c.Y), 9 * k, 9 * k); if (!stoi) { var pw = Kreska(Przy(b, 0.4 + 0.6 * s.V), 2 * k); Wycinek(d, pw, new Point(lx, c.Y), 12 * k, s.FazaA, 80); Wycinek(d, pw, new Point(lx, c.Y), 12 * k, s.FazaA + 180, 80); } return;
            }
            if (Id == "siec")
            {
                void Strona(double x, uint barwa, double faza, double ile, bool wDol)
                {
                    var b = B(barwa); double moc = ile < 0.002 ? 0.3 : 0.45 + 0.55 * Math.Min(1, Math.Sqrt(ile) / 2.5); for (int i = 0; i < 5; i++) { double q = (i / 5.0 + faza) % 1, y = c.Y - r * 0.68 + (wDol ? q : 1 - q) * r * 0.86, h = r * 0.065 * (wDol ? 1 : -1); var g = new StreamGeometry(); using (var z = g.Open()) { z.BeginFigure(new Point(x - r * 0.1, y - h), false, false); z.PolyLineTo(new[] { new Point(x, y + h), new Point(x + r * 0.1, y - h) }, true, true); } g.Freeze(); d.DrawGeometry(null, Kreska(Przy(b, Math.Sin(q * Math.PI) * moc), r * 0.048), g); }
                }
                Strona(c.X - r * 0.33, Zielona, s.FazaA, s.A, true); Strona(c.X + r * 0.33, Pomarancz, s.FazaB, s.B, false); return;
            }
            if (Id == "dzwiek")
            {
                for (int i = 0; i < 9; i++) { double v = s.Slupki[i] + (s.Slupki[i + 1] - s.Slupki[i]) * (stoi ? 0 : s.FazaA), h = r * (0.07 + 0.8 * v + (stoi ? 0 : 0.028 * (1 + Math.Sin(s.FazaB - i * 0.7)))), x = c.X + (i - 4) * r * 0.15; d.DrawRoundedRectangle(B(v > 0.88 ? Pomarancz : v > 0.7 ? 0xFFFFD36B : Zielona), null, new Rect(x - r * 0.05, c.Y + r * 0.33 - h, r * 0.1, h), r * 0.05, r * 0.05); } return;
            }
            var ba = B(Alarm && !brak ? Czerwona : Barwa(Id));
            if (Kula)
            {
                double w = r - Math.Max(6, r * 0.12); if (!brak) { var l = Luk(c, w, s.V / 100); d.DrawGeometry(null, Kreska(Przy(ba, 0.28), r * 0.15), l); d.DrawGeometry(null, Kreska(ba, r * 0.075), l); if (!stoi)
                    {
                        // pierścień przy samym brzegu, iskra biegnąca po łuku i świecący koniec wskazówki
                        var pw = Kreska(Przy(ba, 0.5), Math.Max(1.3, r * 0.026)); for (int i = 0; i < 3; i++) Wycinek(d, pw, c, r * 0.965, s.FazaB + i * 120, 44);
                        double konc = 135 + 270 * s.V / 100; for (int i = 0; i < 6; i++) { double q = s.FazaA - i * 0.022; if (q < 0) continue; d.DrawEllipse(Przy(Kolo.Jasny ? ba : Brushes.White, (1 - i / 6.0) * Math.Sin(Math.Max(0.05, s.FazaA) * Math.PI)), null, NaKole(c, w, 135 + 270 * s.V / 100 * q), r * 0.036, r * 0.036); } Swiatlo(d, ba, NaKole(c, w, konc), r * 0.17, 0.75 + 0.25 * Math.Sin(s.FazaA * 2 * Math.PI)); d.DrawEllipse(Brushes.White, null, NaKole(c, w, konc), r * 0.03, r * 0.03);
                    }
                }
                var p = new Point(c.X, c.Y + r * 0.66); if (s.Lampa > 0) { Swiatlo(d, ba, p, r * 0.24, s.Lampa); d.DrawEllipse(Przy(ba, s.Lampa), null, p, r * 0.06, r * 0.06); } else if (Id == "bat" && Pomiary.Laduje) d.DrawEllipse(B(Zielona), null, p, r * 0.06, r * 0.06); return;
            }
            for (int i = 0; i < 16; i++) { double pelne = s.V / 100 * 16 - i; bool pali = !brak && pelne > 0; double fala = stoi ? 1 : 0.62 + 0.38 * Math.Pow(Math.Max(0, Math.Cos((i / 16.0 * 1.2 - s.FazaA) * 2 * Math.PI)), 3); d.DrawRoundedRectangle(pali ? Przy(ba, (s.Lampa > 0 ? 0.35 + 0.65 * s.Lampa : 1) * fala * Math.Min(1, 0.25 + pelne)) : stoi ? Kolo.Tor : Przy(ba, 0.1 + 0.42 * (fala - 0.62)), null, new Rect((Prawo ? Width - 110 * k : 0) + i * 6.9 * k, 66 * k, 4.6 * k, 19 * k), 2.3 * k, 2.3 * k); }
        }

        // rysunek do menu i ustawień: ten sam wskaźnik z przykładową wartością
        internal static ImageSource Obrazek(string id)
        {
            var w = new Wskaznik(id, 50, true, false, new StanWskaznika { Liczba = id == "ram" ? 58 : id == "gpu" ? 32 : 72, V = id == "ram" ? 58 : id == "gpu" ? 32 : 72, A = id == "siec" ? 8 : 0.9, B = id == "siec" ? 2 : 0, Lampa = id.StartsWith("d:", StringComparison.Ordinal) ? 0.9 : 0, FazaA = 0.1 }); for (int i = 0; i < 9; i++) w.s.Slupki[i] = new[] { 0.3, 0.55, 0.8, 0.5, 0.95, 0.65, 0.4, 0.7, 0.45 }[i];
            w.stoi = true; var g = new DrawingGroup(); using (var d = g.Open()) { w.Tlo(d); w.Ruchome(d); w.Napisy(d); } var o = new DrawingImage(g); o.Freeze(); return o;
        }
    }

    // bok kokpitu: szklana burta (1) albo cienka świecąca linia z podziałką (3); lampki na burcie tylko zdobią
    sealed class BokKokpitu : FrameworkElement
    {
        readonly int rodzaj; readonly bool prawo; readonly DrawingVisual tlo = new DrawingVisual { CacheMode = new BitmapCache(1.5) }, lampki = new DrawingVisual(); double B; internal bool Najechany;
        internal BokKokpitu(int rodzaj, bool prawo, double b, double h) { this.rodzaj = rodzaj; this.prawo = prawo; Height = h; Szerokosc = b; AddVisualChild(tlo); AddVisualChild(lampki); }
        internal double Szerokosc { get => B; set { B = value; Width = B + 14; InvalidateMeasure(); InvalidateVisual(); slad = -1; } }   // 14: brzeg do chwycenia i blask
        protected override int VisualChildrenCount => 2; protected override Visual GetVisualChild(int i) => i == 0 ? tlo : lampki;
        protected override Size MeasureOverride(Size a) => new Size(Width, Height);
        // kształt burty: połówka krzywej Béziera od góry do środka, dół jest odbiciem
        static double Bz(double t, double a, double b, double c, double e) { double q = 1 - t; return q * q * q * a + 3 * q * q * t * b + 3 * q * t * t * c + t * t * t * e; }
        internal static double Glebokosc(double b, double h, double y) { double z = y / h; if (z > 0.5) z = 1 - z; if (z <= 0.03) return 0; double lo = 0, hi = 1; for (int i = 0; i < 18; i++) { double m = (lo + hi) / 2; if (Bz(m, 0.03, 0.06, 0.25, 0.5) < z) lo = m; else hi = m; } return b * Bz(lo, 0, 0.53, 1, 1); }
        double X(double x) => prawo ? Width - x : x;
        StreamGeometry Krzywa(double b, bool pelna) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(X(0), Height * 0.03), pelna, pelna); c.BezierTo(new Point(X(b * 0.53), Height * 0.06), new Point(X(b), Height * 0.25), new Point(X(b), Height * 0.5), true, true); c.BezierTo(new Point(X(b), Height * 0.75), new Point(X(b * 0.53), Height * 0.94), new Point(X(0), Height * 0.97), true, true); } g.Freeze(); return g; }
        protected override void OnRender(DrawingContext d) { using (var t = tlo.RenderOpen()) Tlo(t); }
        void Tlo(DrawingContext d)
        {
            Color K(byte a, uint c) => Color.FromArgb(a, (byte)(c >> 16), (byte)(c >> 8), (byte)c); var ob = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), GradientStops = { new GradientStop(K(0, 0x7C5CFF), 0.02), new GradientStop(K(255, 0x7C5CFF), 0.3), new GradientStop(K(255, 0x2ED3C6), 0.7), new GradientStop(K(0, 0x2ED3C6), 0.98) } };
            if (rodzaj == 3)
            {
                ob.MappingMode = BrushMappingMode.Absolute; ob.EndPoint = new Point(0, Height); ob.Freeze(); double x = X(B); d.DrawLine(new Pen(ob, 2.6), new Point(x, Height * 0.05), new Point(x, Height * 0.96)); var j = Kolo.Linia; int n = (int)(Height * 0.88 / 20); for (int i = 0; i <= n; i++) { double y = Height * 0.065 + i * 20, l = i % 5 == 0 ? 17 : 8; d.DrawLine(new Pen(j, i % 5 == 0 ? 1.8 : 1.2), new Point(x, y), new Point(X(B - l), y)); } return;
            }
            var t = new LinearGradientBrush { StartPoint = new Point(prawo ? 1 : 0, 0), EndPoint = new Point(prawo ? 0 : 1, 0) }; if (Kolo.Jasny) { t.GradientStops.Add(new GradientStop(K(245, 0xFFFFFF), 0)); t.GradientStops.Add(new GradientStop(K(235, 0xF1ECFF), 0.7)); t.GradientStops.Add(new GradientStop(K(215, 0xDCD0F8), 1)); } else { t.GradientStops.Add(new GradientStop(K(246, 0x0E1024), 0)); t.GradientStops.Add(new GradientStop(K(230, 0x1D1E48), 0.7)); t.GradientStops.Add(new GradientStop(K(210, 0x3A2F78), 1)); } t.Freeze(); ob.Freeze();
            var kr = Krzywa(B, false); d.DrawGeometry(t, null, Krzywa(B, true)); d.DrawGeometry(null, new Pen(Kolo.Linia, 1.3), Krzywa(B * 0.91, false)); d.PushOpacity(Najechany ? 0.5 : 0.22); d.DrawGeometry(null, new Pen(ob, Najechany ? 13 : 9), kr); d.Pop(); d.DrawGeometry(null, new Pen(ob, 3), kr); d.DrawGeometry(null, new Pen(Brushes.Transparent, 20), kr);
        }
        static readonly uint[] barwy = { 0xFF5FE3C0, 0xFFB5A6FF, 0xFFFFD36B, 0xFF8FB4FF }; int slad = -1;
        // lampki przebiegają jedna po drugiej, a po brzegu wędruje światło: po lewej w dół, po prawej w górę
        internal void Krok(double t, bool stoi)
        {
            if (stoi && slad == 0) return; slad = stoi ? 0 : 1; using (var d = lampki.RenderOpen())
            {
                if (rodzaj == 1) for (int i = 0; i < 10; i++) { double z = i < 5 ? 0.085 + i * 0.028 : 0.803 + (i - 5) * 0.028, y = Height * z, v = stoi ? 0.55 : 0.14 + 0.86 * Math.Pow(Math.Max(0, Math.Cos((t * 0.55 - i * 0.1 + (prawo ? 0.5 : 0)) * 2 * Math.PI)), 5); var p = new Point(X(Glebokosc(B, Height, y) * 0.5), y); var b = PanelWindows.Barwa(barwy[i % 4]); if (v > 0.4 && !stoi) Wskaznik.Swiatlo(d, b, p, 12, v * 0.7); d.DrawEllipse(Wskaznik.Przy(b, v), null, p, 3.8, 3.8); }
                if (stoi) return; for (int n = 0; n < 2; n++) for (int i = 0; i < 9; i++) { double q = (t * 0.13 + n * 0.5 - i * 0.0075 + 2) % 1, z = 0.05 + 0.9 * (prawo ? 1 - q : q), y = Height * z, moc = (1 - i / 9.0) * Math.Min(1, Math.Sin(q * Math.PI) * 2.5); var p = new Point(X(rodzaj == 1 ? Glebokosc(B, Height, y) : B), y); var b = PanelWindows.Barwa(z < 0.5 ? barwy[1] : barwy[0]); if (i == 0) Wskaznik.Swiatlo(d, b, p, 20, moc); d.DrawEllipse(Wskaznik.Przy(Kolo.Jasny ? b : Brushes.White, moc * 0.9), null, p, 2.9 - i * 0.2, 2.9 - i * 0.2); }
            }
        }
    }
}
