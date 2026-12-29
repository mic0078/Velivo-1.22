using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // 🛸 okno w kształcie elipsy (pomysł i makieta właściciela 2026-12-28): równoleżniki t od -1 (góra) do 1 (dół) wyginają się razem z brzegiem i zbliżają do siebie przy bokach, więc napisy, przyciski i wiersze idą po łuku. x liczone od środka
    class KsztaltElipsy
    {
        internal readonly double X, Y, A, B; internal KsztaltElipsy(double x, double y, double a, double b) { X = x; Y = y; A = a; B = b; }
        internal double Zwezenie(double x) => Math.Sqrt(Math.Max(0, 1 - x / A * (x / A)));
        internal virtual Point P(double x, double t) => new Point(X + x, Y + t * B * Zwezenie(x));
        internal virtual double Krok(double x, double t) => Math.Cos(Kat(x, t) * Math.PI / 180);   // ile x przypada na jednostkę długości napisu
        internal virtual double Kat(double x, double t) { var a = P(x - 2, t); var b = P(x + 2, t); return Math.Atan2(b.Y - a.Y, 4) * 180 / Math.PI; }
        // pas od x1 do x2 wzdłuż równoleżnika, z okrągłymi końcami (w kapsule prosty jest ten, za którym stoi sąsiad); ht - połowa grubości w części wysokości
        internal Geometry Pas(double t, double x1, double x2, double ht, bool okL = true, bool okP = true)
        {
            double r = Math.Min(ht * B, (x2 - x1) / 2); var xs = new List<double>(); for (int i = 0; i <= 12; i++) xs.Add(x1 + r * (1 - Math.Cos(i / 12.0 * Math.PI / 2))); for (int i = 1; i < 24; i++) xs.Add(x1 + r + (x2 - x1 - 2 * r) * i / 24); for (int i = 12; i >= 0; i--) xs.Add(x2 - r * (1 - Math.Cos(i / 12.0 * Math.PI / 2)));
            double H(double x) { double e = Math.Min(okL ? x - x1 : r, okP ? x2 - x : r); return e >= r ? ht : ht * Math.Sqrt(Math.Max(0, 1 - (r - e) / r * ((r - e) / r))); } var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P(xs[0], t - H(xs[0])), true, true); c.PolyLineTo(xs.Skip(1).Select(x => P(x, t - H(x))).Concat(Enumerable.Reverse(xs).Select(x => P(x, t + H(x)))).ToList(), true, true); } g.Freeze(); return g;
        }
    }

    // napis po łuku: każda litera spłaszczona raz do punktów, a cały napis to jeden kształt - dla karty graficznej jeden rysunek zamiast kilkudziesięciu
    sealed class NapisLuku : FrameworkElement
    {
        static readonly Dictionary<(string, double, bool), (Point[][] k, double sz)> _litery = new Dictionary<(string, double, bool), (Point[][], double)>(); readonly KsztaltElipsy e; readonly double t, x0, w, naj; readonly int gdzie; readonly bool gruba; Geometry litery; Brush b; string tekst;
        static (Point[][] k, double sz) Litera(string z, double w, bool gruba)
        {
            var n = (z, w, gruba); if (_litery.TryGetValue(n, out var x)) return x; var f = new FormattedText(z, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Kolo.Czcionka, FontStyles.Normal, gruba ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), w, Brushes.White, 1.0); if (_litery.Count > 1500) _litery.Clear();
            var k = f.BuildGeometry(new Point(0, -f.Baseline + w * 0.36)).GetFlattenedPathGeometry(0.03, ToleranceType.Absolute).Figures.Select(q => new[] { q.StartPoint }.Concat(q.Segments.SelectMany(s => s is PolyLineSegment p ? p.Points : (IEnumerable<Point>)new[] { ((LineSegment)s).Point })).ToArray()).ToArray(); return _litery[n] = (k, f.WidthIncludingTrailingWhitespace);
        }
        internal static double Szer(string s, double w, bool gruba) => Znaki(s).Sum(z => Litera(z, w, gruba).sz);
        static IEnumerable<string> Znaki(string s) { var e = StringInfo.GetTextElementEnumerator(s); while (e.MoveNext()) yield return e.GetTextElement(); }
        // gdzie: -1 zaczyna się w x, 0 ma tam środek, 1 kończy; dłuższy od naj dostaje wielokropek
        internal NapisLuku(KsztaltElipsy e, string s, double t, double x, int gdzie, double w, bool gruba, Brush b, double naj = double.PositiveInfinity) { this.e = e; this.t = t; x0 = x; this.gdzie = gdzie; this.w = Math.Round(w * 2) / 2; this.gruba = gruba; this.naj = naj; IsHitTestVisible = false; Zmien(s, b); }
        internal void Zmien(string s, Brush br)
        {
            if (s == tekst && ReferenceEquals(br, b)) return; b = br; InvalidateVisual(); if (s == tekst) return; tekst = s; var l = Znaki(s).ToList(); double cale = Szer(s, w, gruba), x = x0;
            if (cale > naj) { cale += Litera("…", w, gruba).sz; while (l.Count > 1 && (cale > naj || l[l.Count - 1] == " ")) { cale -= Litera(l[l.Count - 1], w, gruba).sz; l.RemoveAt(l.Count - 1); } l.Add("…"); }
            if (gdzie >= 0) x -= cale * (gdzie == 0 ? 0.5 : 1) * e.Krok(x, t); var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var c = g.Open()) foreach (var z in l)
                {
                    var (k, sz) = Litera(z, w, gruba); double krok = sz * e.Krok(x, t), sr = x + krok / 2; x += krok; if (k.Length == 0) continue; double kat = e.Kat(sr, t) * Math.PI / 180, cs = Math.Cos(kat), sn = Math.Sin(kat); var p = e.P(sr, t); Point M(Point q) { double a = q.X - sz / 2; return new Point(p.X + a * cs - q.Y * sn, p.Y + a * sn + q.Y * cs); }
                    foreach (var f in k) { c.BeginFigure(M(f[0]), true, true); c.PolyLineTo(f.Skip(1).Select(M).ToList(), false, false); }
                }
            g.Freeze(); litery = g;
        }
        protected override void OnRender(DrawingContext d) => d.DrawGeometry(b, null, litery);
    }

    sealed partial class Okno
    {
        static readonly ControlTemplate _luk = Szablon("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><ContentPresenter/></ControlTemplate>");
        static Brush Szklo(uint a, uint b, uint c) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var (p, k) in new[] { (0.0, a), (0.45, b), (1.0, c) }) g.GradientStops.Add(new GradientStop(((SolidColorBrush)Kolo.B(k)).Color, p)); g.Freeze(); return g; }
        static Brush SzkloGuzika => Kolo.Jasny ? Szklo(0xFFFFFFFF, 0xFFF3EFFF, 0xFFD9CFF3) : Szklo(0xF24A4E86, 0xF223264F, 0xF215172F); static Brush SzkloWiersza => Kolo.Jasny ? Szklo(0xE6FFFFFF, 0xD9F6F2FF, 0xD9E4DCF7) : Szklo(0xC03A3E72, 0xCC1D2044, 0xD915172F);

        // przycisk wygięty razem z oknem; zajmuje tylko swoje miejsce, więc kontroler i klawiatura trafiają w niego jak w każdy inny
        Button GuzikLuku(Canvas c, KsztaltElipsy e, string t, double r, double x, double szer, double ht, double pismo, bool akcent, Action a, ImageSource znak = null, Brush obwod = null, bool okL = true, bool okP = true)
        {
            var g = e.Pas(r, x - szer / 2, x + szer / 2, ht, okL, okP); var q = g.Bounds; var linia = obwod ?? (akcent ? Kolo.Mieta : Kolo.Linia); var tlo = new Path { Data = g, Fill = SzkloGuzika, Stroke = linia, StrokeThickness = akcent || obwod != null ? 2 : 1.2 }; var w = new Canvas { Width = q.Width, Height = q.Height, RenderTransform = new TranslateTransform(-q.X, -q.Y) }; w.Children.Add(tlo); double od = znak == null ? 0 : pismo * 0.85; var na = new NapisLuku(e, t, r, x + od, 0, pismo, true, Kolo.Napis, szer - 24 - 2 * od); w.Children.Add(na); if (znak != null) ObrazLuku(w, e, znak, x - Math.Min(szer - 24 - 2 * od, NapisLuku.Szer(t, pismo, true)) / 2 - pismo * 0.4, r, pismo * 1.5);
            var b = new Button { Template = _luk, Content = w, Width = q.Width, Height = q.Height, Cursor = Cursors.Hand, FocusVisualStyle = null, Tag = na }; void Stan() { bool nad = b.IsMouseOver || b.IsKeyboardFocused; tlo.Stroke = nad ? Kolo.Mieta : linia; tlo.StrokeThickness = b.IsKeyboardFocused ? 3 : nad || akcent || obwod != null ? 2 : 1.2; } b.MouseEnter += (s, z) => Stan(); b.MouseLeave += (s, z) => Stan(); b.GotKeyboardFocus += (s, z) => Stan(); b.LostKeyboardFocus += (s, z) => Stan(); b.Click += (s, z) => a(); System.Windows.Automation.AutomationProperties.SetName(b, t); Canvas.SetLeft(b, q.X); Canvas.SetTop(b, q.Y); c.Children.Add(b); return b;
        }
        static Image ObrazLuku(Canvas c, KsztaltElipsy e, ImageSource i, double x, double t, double d) { var p = e.P(x, t); var im = new Image { Source = i, Width = d, Height = d, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(e.Kat(x, t)), IsHitTestVisible = false }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Canvas.SetLeft(im, p.X - d / 2); Canvas.SetTop(im, p.Y - d / 2); c.Children.Add(im); return im; }

        // między górnymi przyciskami a Sterami; po bokach trochę węższa niż ekran, za to litery są większe (właściciel 2026-12-28). Poświata obwódki też się w tym mieści. Na małym ekranie napisy byłyby za drobne - wtedy zostaje prostokąt
        const double Poswiata = 26; KsztaltElipsy ElipsaOkna() { double W = Ekran.ActualWidth, dol = Ekran.ActualHeight - dolny.ActualHeight - 6, gora = 62; return new KsztaltElipsy(W / 2, (gora + dol) / 2, W * 0.46, (dol - gora) / 2 - Poswiata); }
        bool WElipsie { get { if (!U.OknaElipsy) return false; var e = ElipsaOkna(); return e.A >= 600 && e.B >= 280; } }

        // ta sama obwódka dla okien, które zostają prostokątne
        static void SrebrnaRamka(Grid g, double r) => g.Children.Add(new Obwodka(d => new RectangleGeometry(new Rect(-d, -d, g.Width + 2 * d, g.Height + 2 * d), Math.Max(0, r + d), Math.Max(0, r + d)), 10, 0.985, 0.485));
        // szkło okna i kosmiczna obwódka równo na całym brzegu
        static void RamaElipsy(Canvas c, KsztaltElipsy e, double grubosc = 14)
        {
            bool ja = Kolo.Jasny;
            var wn = new RadialGradientBrush { Center = new Point(0.42, 0.2), GradientOrigin = new Point(0.42, 0.2), RadiusX = 0.95, RadiusY = 0.95 }; foreach (var (p, k) in ja ? new[] { (0.0, 0xFFFFFFFFu), (0.4, 0xFFF7F4FFu), (0.8, 0xFFE6DFF8u), (1.0, 0xFFD0C5EEu) } : new[] { (0.0, 0xFF454A86u), (0.38, 0xFF23264Fu), (0.8, 0xFF14162Fu), (1.0, 0xFF0B0C1Eu) }) wn.GradientStops.Add(new GradientStop(((SolidColorBrush)Kolo.B(k)).Color, p)); wn.Freeze();
            var tlo = new Ellipse { Width = 2 * e.A, Height = 2 * e.B, Fill = wn }; Canvas.SetLeft(tlo, e.X - e.A); Canvas.SetTop(tlo, e.Y - e.B); c.Children.Add(tlo); c.Children.Add(new Obwodka(d => new EllipseGeometry(new Point(e.X, e.Y), e.A + d - 2, e.B + d - 2), grubosc, 0.625, 0.12));
        }

        // ---------- wyjazd i powrót ----------
        // okno wyrasta ze środka ekranu, a zamknięte zwija się tam z powrotem (właściciel 2026-12-28); przy zatrzymanym ruchu jest od razu. Rusza się gotowy obraz, więc karta graficzna pracuje tylko przez chwilę
        // Start czeka, aż ten obraz naprawdę stanie na ekranie: inaczej zegar ruchu mija, zanim cokolwiek widać
        readonly Canvas elOdlot = new Canvas { IsHitTestVisible = false }; Canvas oknoElipsy; const double Najmniej = 0.04; bool elipsaRusza; Action poElipsie;
        static void SkalaElipsy(Canvas o, KsztaltElipsy e, double od, double na, int ms, bool wyjazd, Action potem)
        {
            var sk = new ScaleTransform(od, od, e.X, e.Y); o.RenderTransform = sk; o.CacheMode = new BitmapCache(1); var cz = TimeSpan.FromMilliseconds(ms); IEasingFunction f = new CubicEase { EasingMode = wyjazd ? EasingMode.EaseOut : EasingMode.EaseIn };
            void Rusz() { var a = new DoubleAnimation(od, na, cz) { EasingFunction = f }; a.Completed += (s, z) => { if (ReferenceEquals(o.RenderTransform, sk)) potem(); }; sk.BeginAnimation(ScaleTransform.ScaleXProperty, a); sk.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(od, na, cz) { EasingFunction = f }); o.BeginAnimation(OpacityProperty, new DoubleAnimation(wyjazd ? 0.25 : 1, wyjazd ? 1 : 0.25, cz)); }
            if (!wyjazd) { Rusz(); return; } o.Opacity = 0.25; int klatka = 0; EventHandler k = null; k = (s, z) => { if (++klatka < 2) return; CompositionTarget.Rendering -= k; if (ReferenceEquals(o.RenderTransform, sk)) Rusz(); }; CompositionTarget.Rendering += k;
        }
        // nakładka zamyka się od razu i można już pracować dalej; zwija się tylko obraz okna
        void PowrotElipsy()
        {
            var o = oknoElipsy; oknoElipsy = null; elipsaRusza = false; poElipsie = null; if (o == null || !nakladka.Children.Contains(o) || U.RuchStoi) return; double teraz = (o.RenderTransform as ScaleTransform)?.ScaleX ?? 1; nakladka.Children.Remove(o); elOdlot.Children.Clear(); elOdlot.Children.Add(o); SkalaElipsy(o, ElipsaOkna(), teraz, Najmniej, 300, false, () => { elOdlot.Children.Remove(o); DokonczPowrot(); });
        }
        // odświeżenie ekranu pod oknem czeka, aż okno się zwinie, żeby nie szarpnęło jego ruchem
        Action poPowrocie; void PoPowrocie(Action a) { if (elOdlot.Children.Count > 0) poPowrocie = a; else a(); } void DokonczPowrot() { var a = poPowrocie; poPowrocie = null; a?.Invoke(); }

        // ---------- wspólne klocki okna ----------
        // S - ile razy mniejsze od wzoru na ekran 1920×1080; X() i F() przeliczają miejsce w poziomie i pismo (nigdy mniejsze niż 11,5)
        const double RzadGora = -0.715, RzadDol = 0.715, GruboscGuzika = 0.05;
        sealed class OknoElipsy
        {
            readonly Okno o; internal readonly KsztaltElipsy E; internal readonly double S; readonly double kx; internal readonly Canvas Cale; internal Canvas C = new Canvas(); internal readonly bool Wjazd;   // C - gdzie trafiają następne elementy; Wjazd - okno dopiero się otwiera
            internal OknoElipsy(Okno o)
            {
                this.o = o; bool wjazd = Wjazd = o.oknoElipsy == null || !o.nakladka.Children.Contains(o.oknoElipsy); E = o.ElipsaOkna(); kx = E.A / 955; S = Math.Min(E.A / 883, E.B / 446); Cale = new Canvas { Width = o.Ekran.ActualWidth, Height = o.Ekran.ActualHeight }; o.nakladka.Children.Clear(); RamaElipsy(Cale, E); Cale.Children.Add(C); o.nakladka.Children.Add(Cale); o.oknoElipsy = Cale; var z = o.ZamknijOkno(); Canvas.SetLeft(z, E.X - 22); Canvas.SetTop(z, E.Y + E.B - 24); Cale.Children.Add(z);   // krzyżyk na środku dolnej obwódki, zawsze w tym samym miejscu (pomysł właściciela 2026-12-28)
                o.poElipsie = null; o.elipsaRusza = wjazd && !o.U.RuchStoi; if (o.elipsaRusza) { o.elOdlot.Children.Clear(); SkalaElipsy(Cale, E, Najmniej, 1, 380, true, () => { Cale.CacheMode = null; Cale.RenderTransform = Transform.Identity; o.elipsaRusza = false; var p = o.poElipsie; o.poElipsie = null; p?.Invoke(); }); }
            }
            internal double X(double x) => x * kx; internal double F(double w) => Math.Max(11.5, w * S * 1.1);
            internal void Poloz(FrameworkElement k, double d, Point p) { Canvas.SetLeft(k, p.X - d / 2); Canvas.SetTop(k, p.Y - d / 2); C.Children.Add(k); }
            internal void Napis(string t, double r, double x, int gdzie, double w, bool gruba, Brush b, double naj = double.PositiveInfinity) => C.Children.Add(new NapisLuku(E, t, r, x, gdzie, F(w), gruba, b, naj));
            internal double Szer(string t, bool rys = false) => NapisLuku.Szer(t, F(17), true) + 44 * S + (rys ? F(17) * 1.7 : 0); internal double Odstep => 12 * S;
            internal static ImageSource Rys(string r) => r == null ? null : r[0] == 'M' && r.Contains(",") ? PanelWindows.Obraz(r, 0xFF5FE3C0) : Kolo.Rysunek(r);
            internal void Tytul(string t, string opis, ImageSource znak = null) { Napis(t, -0.88, 0, 0, 32, true, Kolo.Mieta, E.A); if (znak != null) ObrazLuku(C, E, znak, -Math.Min(E.A, NapisLuku.Szer(t, F(32), true)) / 2 - 42 * S, -0.88, 58 * S); var l = NapisLuku.Szer(opis, F(18), false) > E.A ? Wiersze(opis, F(17), E.A * 0.75) : new List<string> { opis }; for (int i = 0; i < l.Count; i++) Napis(l[i], (l.Count > 1 ? -0.785 : -0.765) + 0.066 * i, 0, 0, l.Count > 1 ? 17 : 18, false, Kolo.Szary, E.A * 1.25); }   // długi opis w dwóch krótszych linijkach, inaczej jego końce opadają na to, co stoi niżej
            // kilka barw w jednym napisie, razem na środku
            internal void Barwne(double r, double w, params (string t, bool gruba, Brush b)[] l) { double x = -l.Sum(q => NapisLuku.Szer(q.t, F(w), q.gruba)) / 2; foreach (var (t, g, b) in l) { Napis(t, r, x, -1, w, g, b); x += NapisLuku.Szer(t, F(w), g); } }
            // proste rzeczy (wykres, kule w układach) stoją na zwykłym płótnie szerokim na W; bierze ono tyle miejsca między g i d, ile mieści się w elipsie razem z rogami. y0 - od jakiej wysokości liczy je autor
            internal Action<FrameworkElement, double, double, bool> Plaskie(double W, double y0, double h, double g, double d)
            {
                double sr = (g + d) / 2 * E.B, k = Math.Min(1.15 * S, (d - g) * E.B / h); while (k > 0.2 && W * k / 2 > E.A * 0.955 * Math.Sqrt(Math.Max(0, 1 - Math.Pow((Math.Abs(sr) + h * k / 2) / E.B, 2)))) k -= 0.005; var c = new Canvas { Width = W, Height = h }; var v = new Viewbox { Width = W * k, Height = h * k, Child = c, Stretch = Stretch.Uniform }; Canvas.SetLeft(v, E.X - W * k / 2); Canvas.SetTop(v, E.Y + sr - h * k / 2); C.Children.Add(v);
                return (e, x, y, zPrawej) => { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y - y0); c.Children.Add(e); };
            }
            // przyciski jeden za drugim od x; odstep - dodatkowa przerwa przed przyciskiem
            internal List<Button> Rzad(double r, double x, params (string t, string rys, bool akcent, double odstep, Action a)[] l) { var w = new List<Button>(); foreach (var g in l) { x += g.odstep; double sz = Szer(g.t, g.rys != null); w.Add(o.GuzikLuku(C, E, g.t, r, x + sz / 2, sz, GruboscGuzika, F(17), g.akcent, g.a, Rys(g.rys))); x += sz + Odstep; } return w; }
            internal double Cala(params (string t, string rys, bool akcent, double odstep, Action a)[] l) => l.Sum(g => Szer(g.t, g.rys != null) + g.odstep) + Odstep * (l.Length - 1);

            // pole szukania: ramka, lupa i napis idą po łuku jak przyciski; tekst prostuje się tylko na czas pisania, bo to zwykłe pole
            internal TextBox Szukaj(double srodek, double szer, string teraz, Action<string> zmiana, string podpis = "Szukaj programu", double r = RzadGora)
            {
                var (linia, x) = PoleSzukania(podpis); linia.Width = szer; linia.Height = Math.Max(36, 46 * S); linia.CornerRadius = new CornerRadius(linia.Height / 2); linia.RenderTransformOrigin = new Point(0.5, 0.5); linia.RenderTransform = new RotateTransform(E.Kat(srodek, r)); linia.BorderThickness = new Thickness(0); linia.Background = Brushes.Transparent; x.Text = teraz; x.FontSize = F(17);
                var ramka = new Path { Data = E.Pas(r, srodek - szer / 2, srodek + szer / 2, GruboscGuzika), Fill = Kolo.Jasny ? Szklo(0xFFDCD3F0, 0xFFF1ECFC, 0xFFFBF9FF) : Szklo(0xFF07081A, 0xFF0B0C1E, 0xFF14162F), StrokeThickness = 1.5, IsHitTestVisible = false }; C.Children.Add(ramka); var poLuku = new Canvas { IsHitTestVisible = false }; C.Children.Add(poLuku); var p = E.P(srodek, r); Canvas.SetLeft(linia, p.X - szer / 2); Canvas.SetTop(linia, p.Y - linia.Height / 2); C.Children.Add(linia);
                void Stan() { bool pisze = x.IsKeyboardFocused, pusto = x.Text == ""; ramka.Stroke = pisze || linia.IsMouseOver ? Kolo.Mieta : Kolo.Linia; linia.Child.Opacity = pisze ? 1 : 0; poLuku.Children.Clear(); if (pisze) return; double lw = srodek - szer / 2; ObrazLuku(poLuku, E, PanelWindows.Obraz("M10.5,4 A6.5,6.5 0 1 1 10.49,4 M15.3,15.3 L20.5,20.5", 0xFF5FE3C0), lw + 26 * S, r, 24 * S); poLuku.Children.Add(new NapisLuku(E, pusto ? Tr(podpis) : x.Text, r, lw + 46 * S, -1, F(17), false, pusto ? Kolo.Szary : Kolo.Napis, szer - 70 * S)); }
                x.GotKeyboardFocus += (s, z) => Stan(); x.LostKeyboardFocus += (s, z) => Stan(); linia.MouseEnter += (s, z) => Stan(); linia.MouseLeave += (s, z) => Stan(); x.TextChanged += (s, z) => { Stan(); zmiana(x.Text.Trim()); }; Stan(); return x;
            }
        }

        // dwie kolumny wygiętych wierszy; ile się mieści, zależy od wysokości ekranu. Kółko myszy przewija po jednym, z prawej łuk pokazuje, gdzie się jest.
        // Wiersze powstają raz i stoją na swoich miejscach, a przewijanie zmienia tylko ich treść. Każdy leży na karcie graficznej jako gotowy obraz, więc ruch to samo przesuwanie obrazów
        sealed class ListaElipsy
        {
            sealed class Miejsce { internal Canvas C; internal Action<int> Ustaw; }
            readonly OknoElipsy w; readonly bool stoi; readonly Canvas c = new Canvas(); readonly double krok, g, d; readonly (double wew, double zew)[] kol; internal readonly int Naraz; internal int Od, Ile; internal Func<Canvas, double, double, double, double, Action<int>> Wiersz; internal Action<bool, bool> Mozna; internal string Pusto = "";
            Miejsce[,] m; int ktoryRuch; NapisLuku nic; Path suwak, tor; readonly SkewTransform[] skos; readonly TranslateTransform[] ruch;
            // g i d - pas okna dla listy, lewa i prawa - część szerokości, wys - najmniejsza wysokość wiersza
            internal ListaElipsy(OknoElipsy w, bool stoi, double g = -0.632, double d = 0.632, int kolumn = 2, double lewa = -0.83, double prawa = 0.83, double wys = 54, int najwiecej = 8)
            {
                this.w = w; this.stoi = stoi; this.g = g; this.d = d; double A = w.E.A, sr = 14 * w.S; kol = kolumn == 1 ? new[] { (lewa * A, prawa * A) } : new[] { (-sr, lewa * A), (sr, prawa * A) }; skos = kol.Select(k => new SkewTransform { CenterX = w.E.X + k.Item1 }).ToArray(); ruch = kol.Select(k => new TranslateTransform()).ToArray();
                Naraz = Math.Max(3, Math.Min(najwiecej, (int)((d - g) * w.E.B / wys))); krok = (d - g) / Naraz; w.C.Children.Add(c); w.Cale.MouseWheel += (s, z) => { z.Handled = true; Przesun(z.Delta > 0 ? -1 : 1); };
            }
            int Rzedow => (Ile + kol.Length - 1) / kol.Length;
            internal bool Zajeta => c.IsMouseOver || c.IsKeyboardFocusWithin; internal void PoWyjsciu(Action a) { MouseEventHandler h = null; h = (s, z) => { c.MouseLeave -= h; a(); }; c.MouseLeave += h; }
            internal string Ktore => Ile == 0 ? "" : Od * kol.Length + 1 + "–" + Math.Min(Ile, (Od + Naraz) * kol.Length) + Tr(" z ") + Ile;
            internal void Przesun(int o) { int byl = Od; Od = Math.Max(0, Math.Min(Rzedow - Naraz, Od + o)); if (Od != byl) Rysuj(Od - byl); }
            // miejsca -1 i Naraz są poza listą: pokazują się tylko na chwilę ruchu, z wierszem, który właśnie odjeżdża
            void Zbuduj()
            {
                m = new Miejsce[Naraz + 2, kol.Length]; for (int j = 0; j < kol.Length; j++) { var t = new TransformGroup(); t.Children.Add(skos[j]); t.Children.Add(ruch[j]); for (int i = 0; i < Naraz + 2; i++) { var k = new Canvas { CacheMode = new BitmapCache(2), RenderTransform = t, Visibility = Visibility.Hidden }; m[i, j] = new Miejsce { C = k, Ustaw = Wiersz(k, g + krok * (i - 0.5), Math.Min(kol[j].wew, kol[j].zew), Math.Max(kol[j].wew, kol[j].zew), krok * 0.43) }; k.IsHitTestVisible = i > 0 && i <= Naraz; c.Children.Add(k); } }
                c.Children.Add(nic = new NapisLuku(w.E, "", (g + d) / 2 - 0.15, (kol[0].wew + kol[0].zew + (kol.Length > 1 ? kol[1].wew + kol[1].zew : kol[0].wew + kol[0].zew)) / 4, 0, w.F(20), false, Kolo.Szary, w.E.A * (kol.Length > 1 ? 1.5 : 1.1))); c.Children.Add(tor = Tor(Kolo.Tor)); c.Children.Add(suwak = Tor(Kolo.Mieta)); tor.Data = Luk(g * 0.87, d * 0.87);
            }
            void Pokaz(int i, int rzad) { for (int j = 0; j < kol.Length; j++) { int nr = rzad * kol.Length + j; bool jest = rzad >= 0 && nr < Ile; if (jest) m[i, j].Ustaw(nr); m[i, j].C.Visibility = jest ? Visibility.Visible : Visibility.Hidden; } }
            internal void Rysuj(int skad = 0)
            {
                if (m == null) Zbuduj(); Od = Math.Max(0, Math.Min(Rzedow - Naraz, Od)); Mozna?.Invoke(Od > 0, Od < Rzedow - Naraz); nic.Zmien(Ile == 0 ? Pusto : "", Kolo.Szary); for (int i = 0; i < Naraz; i++) Pokaz(i + 1, Od + i);
                bool wiecej = Rzedow > Naraz; tor.Visibility = suwak.Visibility = wiecej ? Visibility.Visible : Visibility.Hidden; if (wiecej) { double cale = (d - g) * 0.87, sz = cale * Math.Max(0.06, (double)Naraz / Rzedow), p = g * 0.87 + (cale - sz) * Od / (Rzedow - Naraz); suwak.Data = Luk(p, p + sz); }
                if (skad != 0 && !stoi) Rusz(Math.Sign(skad));
            }
            // lista rusza z miejsca, w którym ją oko widzi, i dojeżdża do swojego; przy bokach krócej, bo tam wiersze leżą gęściej. Szybkie kręcenie kółkiem dokłada się do trwającego ruchu
            void Rusz(int strona)
            {
                var e = w.E; double h = krok * e.B, od = Math.Max(-1.4, Math.Min(1.4, ruch[0].Y / (h * e.Zwezenie(kol[0].wew)) + strona)); var cz = TimeSpan.FromMilliseconds(230); DoubleAnimation A(double x) => new DoubleAnimation(x, 0, cz) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                int po = ++ktoryRuch; for (int j = 0; j < kol.Length; j++) { double z0 = e.Zwezenie(kol[j].wew), sk = h * (e.Zwezenie(kol[j].zew) - z0) / (kol[j].zew - kol[j].wew); var a = A(od * h * z0); if (j == 0) a.Completed += (s, z) => { if (po == ktoryRuch) for (int q = 0; q < kol.Length; q++) m[0, q].C.Visibility = m[Naraz + 1, q].C.Visibility = Visibility.Hidden; }; ruch[j].BeginAnimation(TranslateTransform.YProperty, a); skos[j].BeginAnimation(SkewTransform.AngleYProperty, A(Math.Atan(od * sk) * 180 / Math.PI)); }
                int nowy = strona > 0 ? Naraz : 1, stary = strona > 0 ? 0 : Naraz + 1; Pokaz(stary, strona > 0 ? Od - 1 : Od + Naraz); DoubleAnimationUsingKeyFrames O(params (double v, int ms)[] l) { var a = new DoubleAnimationUsingKeyFrames(); foreach (var (v, ms) in l) a.KeyFrames.Add(new LinearDoubleKeyFrame(v, TimeSpan.FromMilliseconds(ms))); return a; }
                // skrajny wiersz znika od razu, a nowy pojawia się dopiero blisko swojego miejsca: żaden nie przejeżdża pod przyciskami
                for (int j = 0; j < kol.Length; j++) { m[nowy, j].C.BeginAnimation(OpacityProperty, O((0, 0), (0, 70), (1, 190))); m[Naraz + 1 - nowy, j].C.BeginAnimation(OpacityProperty, null); m[stary, j].C.BeginAnimation(OpacityProperty, O((0.7, 0), (0, 50))); }
            }
            Geometry Luk(double a, double b) { var e = w.E; Point P(double t) => e.P(e.A * 0.9 * Math.Sqrt(1 - t * t * 0.35), t); var x = new StreamGeometry(); using (var y = x.Open()) { y.BeginFigure(P(a), false, false); y.PolyLineTo(Enumerable.Range(1, 20).Select(q => P(a + (b - a) * q / 20)).ToList(), true, true); } x.Freeze(); return x; }
            Path Tor(Brush k) => new Path { Stroke = k, StrokeThickness = 5 * w.S, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
        }

        // ---------- Tarcza w elipsie ----------
        void RysujElipse()
        {
            var w = new OknoElipsy(this); listaTarczy = w.Cale; var e = w.E; double s = w.S; var wsz = SpisTarczy(); int za = oslony?.Count(q => q.Value.Poziom > 0) ?? 0;
            // góra: tytuł, tarcza i ile za osłoną; niżej dodawanie, szukanie i co znaczą trzy kule
            ObrazLuku(w.C, e, ObrazTarczy(za > 0 ? 1 : -1, Kolo.Rysunek("internet")), 0, -0.88, 70 * s); w.Napis(Tr(za > 0 ? "Tarcza podniesiona" : "Tarcza opuszczona"), -0.875, w.X(-55), 1, 32, true, Kolo.Mieta, w.X(420)); w.Napis(oslony == null ? Tr("Sprawdzam Zaporę Windows…") : Tr("Programy za osłoną: ") + za, -0.875, w.X(60), -1, 19, false, Kolo.Szary, w.X(400));
            var dod = new (string, string, bool, double, Action)[] { (Tr("Dodaj program"), "o-dodaj", true, 0, WybierzProgramy), (Tr("Dodaj cały folder"), "folder:" + U.Foldery + ":+", true, 0, WskazFolderTarczy) }; var d1 = w.Rzad(RzadGora, w.X(-105) - w.Cala(dod), dod)[0]; if (w.Wjazd) d1.Loaded += (q, z) => d1.Focus();
            var li = new ListaElipsy(w, U.RuchStoi) { Od = (int)Math.Round(tarczaY) }; List<Chroniony> l = null; void Lista() { l = UlozTarcze(wsz.Where(q => (!tarczaTylko || q.Poziom > 0) && (tarczaSzuka == "" || Ma(q.Nazwa, tarczaSzuka)))).ToList(); li.Ile = l.Count; li.Rysuj(); }
            w.Szukaj(w.X(80), w.X(340), tarczaSzuka, t => { tarczaSzuka = t; li.Od = 0; Lista(); }); double lx = w.X(275); var krotkie = new[] { "Internet", "Dom", "Odcięty" }; for (int i = 0; i < 3; i++) { ObrazLuku(w.C, e, Kolo.Rysunek(_osRys[i]), lx + 13 * s, RzadGora, 28 * s); var t = Tr(krotkie[i]); w.Napis(t, RzadGora, lx + 32 * s, -1, 16, false, Kolo.Napis); lx += 54 * s + NapisLuku.Szer(t, w.F(16), false); }
            li.Pusto = Tr(tarczaTylko ? "Żaden program nie jest za osłoną" : "Nie ma takiego programu. Możesz go wskazać na dysku: Dodaj program"); li.Wiersz = (c, t, x1, x2, ht) => WierszLuku(c, w, nr => l[nr], t, x1, x2, ht);
            // dół: co pokazać, przewijanie, przywracanie i powrót
            void Pokaz1(bool tylko) { tarczaTylko = tylko; tarczaY = 0; RysujTarcze(false); } double pr = 24 * s; var dol = new List<(string, string, bool, double, Action)> { (Tr("Wszystkie"), null, !tarczaTylko, 0, () => Pokaz1(false)), (Tr("Za osłoną"), null, tarczaTylko, 0, () => Pokaz1(true)), (KolejTarczy, null, false, 0, () => { ZmienKolejTarczy(); tarczaY = 0; RysujTarcze(false); }), (Tr("Wyżej"), null, false, pr, () => li.Przesun(1 - li.Naraz)), (Tr("Niżej"), null, false, 0, () => li.Przesun(li.Naraz - 1)) };
            if (za > 0) dol.Add((Tr("Przywróć wszystkim"), null, false, pr, PrzywrocWszystkim)); if (!zaporaDziala && !tarczaPracuje) dol.Add((Tr("Włącz Zaporę Windows"), null, true, za > 0 ? 0 : pr, WlaczZapore)); dol.Add((Tr("Wróć"), null, true, 0, ZamknijNakladke)); var rz = w.Rzad(RzadDol, -w.Cala(dol.ToArray()) / 2, dol.ToArray());
            li.Mozna = (wyzej, nizej) => { tarczaY = li.Od; rz[3].Czynny(wyzej); rz[4].Czynny(nizej); }; w.Napis(StanTarczy(out var kolor, out bool gruby), 0.885, 0, 0, 18, gruby, kolor, e.A * 0.95); Lista();
        }
        static Image ZnakLuku(Canvas c, KsztaltElipsy e, double xi, double t, double s) { var p = e.P(xi, t); var z = Kolo.ZnakS(Math.Max(15, 20 * s)); Canvas.SetLeft(z, p.X - 30 * s); Canvas.SetTop(z, p.Y - 26 * s * Mniej(e, xi)); c.Children.Add(z); return z; }   // program leży na innym komputerze
        // obie linijki wiersza stoją od siebie tak daleko, jak każą litery - przy bokach wiersz jest niższy, więc sama jego wysokość by nie wystarczyła
        static (NapisLuku, NapisLuku) DwieLinijki(Canvas c, OknoElipsy w, double t, double od, double ht, double nw) { var e = w.E; double f1 = w.F(20.5), f2 = w.F(14.5), pion = e.B * e.Zwezenie(od); var n1 = new NapisLuku(e, "", t - Math.Max(ht * 0.4, f1 * 0.53 / pion), od, -1, f1, true, Kolo.Napis, nw); var n2 = new NapisLuku(e, "", t + Math.Max(ht * 0.5, f2 * 0.76 / pion), od, -1, f2, false, Kolo.Szary, nw); c.Children.Add(n1); c.Children.Add(n2); return (n1, n2); }
        static double Mniej(KsztaltElipsy e, double x) => Math.Min(1, e.Zwezenie(x) * 1.08);
        Action<int> WierszLuku(Canvas c, OknoElipsy w, Func<int, Chroniony> ktory, double t, double x1, double x2, double ht)
        {
            Chroniony x = null; var e = w.E; double s = w.S, xi = x1 + 62 * s, od = x1 + 100 * s, kule = x2 - 176 * s, nw = kule - 34 * s - od; var pas = new Path { Data = e.Pas(t, x1, x2, ht), Fill = SzkloWiersza, Stroke = Kolo.Linia, StrokeThickness = 1.1 }; pas.MouseEnter += (q, z) => pas.Stroke = Kolo.Mieta; pas.MouseLeave += (q, z) => pas.Stroke = Kolo.Linia; c.Children.Add(pas);
            var im = ObrazLuku(c, e, null, xi, t, 44 * s * Mniej(e, xi)); var (n1, n2) = DwieLinijki(c, w, t, od, ht, nw); var zn = ZnakLuku(c, e, xi, t, s); var dymek = Listwa.Dymek(""); pas.ToolTip = dymek; var k = new Kolo[3];
            for (int i = 0; i < 3; i++) { double xk = kule + i * 55 * s, d = Math.Max(26, 49 * s * Mniej(e, xk)); var p = e.P(xk, t); k[i] = KulaOslony(() => x, i, d); Canvas.SetLeft(k[i], p.X - d / 2); Canvas.SetTop(k[i], p.Y - d / 2); c.Children.Add(k[i]); }
            return nr => { x = ktory(nr); var n = x.Nazwa.Split('\n')[0]; var (o, kolor) = OpisOslony(x); IkonaDo(im, x); n1.Zmien(n, Kolo.Napis); n2.Zmien(o, kolor); zn.Visibility = x.R?.Siec == true ? Visibility.Visible : Visibility.Hidden; ((TextBlock)dymek.Content).Text = n + "\n" + o; for (int i = 0; i < 3; i++) StanKuli(k[i], x, i); };
        }

        // „Które programy?”: ten sam układ, a wiersz zaznacza się jednym kliknięciem
        void WybierzWElipsie(List<Chroniony> wsz, Func<Chroniony, string> klucz)
        {
            var zazn = new HashSet<string>(); string szuka = ""; int od = 0; Rys(true);
            void Rys(bool pierwszy)
            {
                var w = new OknoElipsy(this); var e = w.E; double s = w.S; List<Chroniony> l = null; w.Napis(Tr("Które programy?"), -0.885, 0, 0, 32, true, Kolo.Mieta); var li = new ListaElipsy(w, U.RuchStoi) { Od = od, Pusto = Tr("Nie ma takiego programu na liście") }; void Lista() { l = UlozTarcze(wsz.Where(q => szuka == "" || Ma(q.Nazwa, szuka))).ToList(); li.Ile = l.Count; li.Rysuj(); }
                var x = w.Szukaj(w.X(-330), w.X(320), szuka, t => { szuka = t; li.Od = 0; Lista(); }); if (pierwszy) x.Loaded += (q, z) => x.Focus(); w.Rzad(RzadGora, w.X(-150), (KolejTarczy, null, false, 0, () => { ZmienKolejTarczy(); od = 0; Rys(false); }), (Tr("Nie ma go tutaj, wskażę na dysku"), "dyski", false, 0, WskazProgramTarczy));
                var gora = new[] { (Tr("Wyżej"), (string)null, false, 0.0, (Action)(() => li.Przesun(1 - li.Naraz))), (Tr("Niżej"), null, false, 0, () => li.Przesun(li.Naraz - 1)), (Tr("Dalej"), null, true, 40 * s, () => { var g = wsz.Where(q => zazn.Contains(klucz(q))).ToList(); if (g.Count > 0) JakaOslona(g); }), (Tr("Wróć"), null, true, 0, () => RysujTarcze(false)) }; var rz = w.Rzad(RzadDol, -w.Cala(gora) / 2, gora); li.Mozna = (wy, ni) => { od = li.Od; rz[0].Czynny(wy); rz[1].Czynny(ni); };
                var ile = new NapisLuku(e, "", 0.885, 0, 0, w.F(18), true, Kolo.Mieta, e.A * 0.95); w.C.Children.Add(ile); void Stan() { ile.Zmien(zazn.Count == 0 ? Tr("Zaznacz jeden albo kilka. Orbit zna już Twoje programy, nie trzeba szukać plików.") : Tr("Zaznaczone: ") + zazn.Count, zazn.Count > 0 ? Kolo.Mieta : Kolo.Szary); rz[2].Czynny(zazn.Count > 0); } Stan();
                li.Wiersz = (c, t, x1, x2, ht) =>
                {
                    Chroniony q = null; var g = e.Pas(t, x1, x2, ht); var r = g.Bounds; var pas = new Path { Data = g, Fill = SzkloWiersza }; var k = new Canvas { Width = r.Width, Height = r.Height, RenderTransform = new TranslateTransform(-r.X, -r.Y) }; k.Children.Add(pas); double xi = x1 + 62 * s, xp = x2 - 62 * s; var im = ObrazLuku(k, e, null, xi, t, 44 * s * Mniej(e, xi)); var (n1, n2) = DwieLinijki(k, w, t, x1 + 100 * s, ht, xp - 34 * s - x1 - 100 * s); var zs = ZnakLuku(k, e, xi, t, s);
                    double d = 32 * s; var pp = e.P(xp, t); var kol = new Ellipse { Width = d, Height = d, Stroke = Kolo.Linia, StrokeThickness = 2, IsHitTestVisible = false }; var pt = Ptaszek(d); foreach (var z in new FrameworkElement[] { kol, pt }) { Canvas.SetLeft(z, pp.X - d / 2); Canvas.SetTop(z, pp.Y - d / 2); k.Children.Add(z); }
                    var b = new Button { Template = _luk, Content = k, Width = r.Width, Height = r.Height, Cursor = Cursors.Hand, FocusVisualStyle = null }; void Zn() { bool on = zazn.Contains(klucz(q)); pas.Stroke = on || b.IsMouseOver || b.IsKeyboardFocused ? Kolo.Mieta : Kolo.Linia; pas.StrokeThickness = b.IsKeyboardFocused ? 3 : on ? 2 : 1.1; pt.Opacity = on ? 1 : 0; System.Windows.Automation.AutomationProperties.SetItemStatus(b, on ? Tr("Zaznaczone") : ""); }
                    b.Click += (q1, z) => { if (!zazn.Remove(klucz(q))) zazn.Add(klucz(q)); Dzwiek.Graj("wiecej", 3); Zn(); Stan(); }; b.MouseEnter += (q1, z) => Zn(); b.MouseLeave += (q1, z) => Zn(); b.IsKeyboardFocusedChanged += (q1, z) => Zn(); Canvas.SetLeft(b, r.X); Canvas.SetTop(b, r.Y); c.Children.Add(b);
                    return nr => { q = l[nr]; var nz = q.Nazwa.Split('\n')[0]; var (o, kolor) = OpisOslony(q); IkonaDo(im, q); n1.Zmien(nz, Kolo.Napis); n2.Zmien(o, kolor); zs.Visibility = q.R?.Siec == true ? Visibility.Visible : Visibility.Hidden; System.Windows.Automation.AutomationProperties.SetName(b, nz); Zn(); };
                }; Lista();
            }
        }

        // „Jaka osłona?”: trzy duże tarcze, podpisy po łuku
        void OslonaWElipsie(ImageSource znak, string opis, int teraz, bool mozna, (int p, string t, string o)[] co, Action<int> wybor, string dol, Action wroc)
        {
            var w = new OknoElipsy(this); var e = w.E; double s = w.S; w.Napis(Tr("Jaka osłona?"), -0.88, 0, 0, 32, true, Kolo.Mieta); w.Napis(opis, -0.755, 0, 0, 19, false, Kolo.Szary, e.A * 1.05);
            for (int i = 0; i < 3; i++)
            {
                var (p, t, o) = co[i]; double x = (i - 1) * e.A * 0.5, d = 235 * s; var b = new Button { Template = _goly, Content = new Image { Source = ObrazTarczy(p, znak), Width = d, Height = d }, Width = d, Height = d, Cursor = Cursors.Hand, FocusVisualStyle = null, RenderTransformOrigin = new Point(0.5, 0.5), IsEnabled = mozna, Opacity = mozna ? 1 : 0.45 }; void Nad() => b.RenderTransform = b.IsMouseOver || b.IsKeyboardFocused ? new ScaleTransform(1.07, 1.07) : null; b.MouseEnter += (q, z) => Nad(); b.MouseLeave += (q, z) => Nad(); b.IsKeyboardFocusedChanged += (q, z) => Nad(); System.Windows.Automation.AutomationProperties.SetName(b, Tr(t)); b.Click += (q, z) => wybor(p); if (i == 0) b.Loaded += (q, z) => b.Focus(); w.Poloz(b, d, e.P(x, -0.27));
                w.Napis(Tr(t), 0.15, x, 0, 24, true, teraz == p ? Kolo.Mieta : Kolo.Napis, e.A * 0.48); int nr = 0; foreach (var z in Wiersze((teraz == p ? Tr("Tak jest teraz") + ". " : "") + Tr(o), w.F(17), e.A * 0.44)) w.Napis(z, 0.26 + 0.075 * nr++, x, 0, 17, false, Kolo.Szary, e.A * 0.47);
            }
            w.Napis(dol, 0.615, 0, 0, 18, false, Kolo.Napis, e.A * 1.3); w.Rzad(0.745, -w.Szer(Tr("Wróć")) / 2, (Tr("Wróć"), null, true, 0, wroc)); w.Napis(Tr("Osłona zostaje na stałe, także bez Orbita. Windows pyta o zgodę raz."), 0.895, 0, 0, 17, false, Kolo.Szary, e.A * 0.9);
        }
        static List<string> Wiersze(string t, double pismo, double szer) { var l = new List<string> { "" }; foreach (var z in t.Split(' ')) { var n = l[l.Count - 1] == "" ? z : l[l.Count - 1] + " " + z; if (l[l.Count - 1] != "" && NapisLuku.Szer(n, pismo, false) > szer) l.Add(z); else l[l.Count - 1] = n; } return l; }
    }
}
