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
    sealed class KsztaltElipsy
    {
        internal readonly double X, Y, A, B; internal KsztaltElipsy(double x, double y, double a, double b) { X = x; Y = y; A = a; B = b; }
        internal double Zwezenie(double x) => Math.Sqrt(Math.Max(0, 1 - x / A * (x / A)));
        internal Point P(double x, double t) => new Point(X + x, Y + t * B * Zwezenie(x));
        internal double Kat(double x, double t) { var a = P(x - 2, t); var b = P(x + 2, t); return Math.Atan2(b.Y - a.Y, 4) * 180 / Math.PI; }
        // pas od x1 do x2 wzdłuż równoleżnika, z okrągłymi końcami; ht - połowa grubości w części wysokości
        internal Geometry Pas(double t, double x1, double x2, double ht)
        {
            double r = Math.Min(ht * B, (x2 - x1) / 2); var xs = new List<double>(); for (int i = 0; i <= 12; i++) xs.Add(x1 + r * (1 - Math.Cos(i / 12.0 * Math.PI / 2))); for (int i = 1; i < 24; i++) xs.Add(x1 + r + (x2 - x1 - 2 * r) * i / 24); for (int i = 12; i >= 0; i--) xs.Add(x2 - r * (1 - Math.Cos(i / 12.0 * Math.PI / 2)));
            double H(double x) { double e = Math.Min(x - x1, x2 - x); return e >= r ? ht : ht * Math.Sqrt(Math.Max(0, 1 - (r - e) / r * ((r - e) / r))); } var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P(xs[0], t - H(xs[0])), true, true); c.PolyLineTo(xs.Skip(1).Select(x => P(x, t - H(x))).Concat(Enumerable.Reverse(xs).Select(x => P(x, t + H(x)))).ToList(), true, true); } g.Freeze(); return g;
        }
    }

    // napis po łuku: litery to gotowe kształty, układane raz
    sealed class NapisLuku : FrameworkElement
    {
        static readonly Dictionary<(string, double, bool), (Geometry g, double sz)> _litery = new Dictionary<(string, double, bool), (Geometry, double)>(); readonly Geometry litery; Brush b; internal readonly bool Skrocony; internal Brush Barwa { set { b = value; InvalidateVisual(); } }
        static (Geometry g, double sz) Litera(string z, double w, bool gruba)
        {
            var k = (z, w, gruba); if (_litery.TryGetValue(k, out var x)) return x; var f = new FormattedText(z, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Kolo.Czcionka, FontStyles.Normal, gruba ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), w, Brushes.White, 1.0); var g = f.BuildGeometry(new Point(0, -f.Baseline + w * 0.36)); g.Freeze(); if (_litery.Count > 1500) _litery.Clear(); return _litery[k] = (g, f.WidthIncludingTrailingWhitespace);
        }
        internal static double Szer(string s, double w, bool gruba) => Znaki(s).Sum(z => Litera(z, w, gruba).sz);
        static IEnumerable<string> Znaki(string s) { var e = StringInfo.GetTextElementEnumerator(s); while (e.MoveNext()) yield return e.GetTextElement(); }
        // gdzie: -1 zaczyna się w x, 0 ma tam środek, 1 kończy; dłuższy od naj dostaje wielokropek
        internal NapisLuku(KsztaltElipsy e, string s, double t, double x, int gdzie, double w, bool gruba, Brush b, double naj = double.PositiveInfinity)
        {
            this.b = b; IsHitTestVisible = false; w = Math.Round(w * 2) / 2; var l = Znaki(s).ToList(); double Cale() => l.Sum(z => Litera(z, w, gruba).sz); if (Cale() > naj) { Skrocony = true; while (l.Count > 1 && Cale() + Litera("…", w, gruba).sz > naj) l.RemoveAt(l.Count - 1); while (l.Count > 1 && l[l.Count - 1] == " ") l.RemoveAt(l.Count - 1); l.Add("…"); }
            if (gdzie >= 0) x -= Cale() * (gdzie == 0 ? 0.5 : 1) * Math.Cos(e.Kat(x, t) * Math.PI / 180); var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var z in l) { var (k, sz) = Litera(z, w, gruba); double kat = e.Kat(x, t), krok = sz * Math.Cos(kat * Math.PI / 180), sr = x + krok / 2; if (!k.IsEmpty()) { kat = e.Kat(sr, t); var p = e.P(sr, t); var m = Matrix.Identity; m.Translate(-sz / 2, 0); m.Rotate(kat); m.Translate(p.X, p.Y); var c = k.Clone(); c.Transform = new MatrixTransform(m); g.Children.Add(c); } x += krok; }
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
        Button GuzikLuku(Canvas c, KsztaltElipsy e, string t, double r, double x, double szer, double ht, double pismo, bool akcent, Action a, ImageSource znak = null, Brush obwod = null)
        {
            var g = e.Pas(r, x - szer / 2, x + szer / 2, ht); var q = g.Bounds; var linia = obwod ?? (akcent ? Kolo.Mieta : Kolo.Linia); var tlo = new Path { Data = g, Fill = SzkloGuzika, Stroke = linia, StrokeThickness = akcent || obwod != null ? 2 : 1.2 }; var w = new Canvas { Width = q.Width, Height = q.Height, RenderTransform = new TranslateTransform(-q.X, -q.Y) }; w.Children.Add(tlo); double od = znak == null ? 0 : pismo * 0.85; w.Children.Add(new NapisLuku(e, t, r, x + od, 0, pismo, true, Kolo.Napis, szer - 24 - 2 * od)); if (znak != null) ObrazLuku(w, e, znak, x - Math.Min(szer - 24 - 2 * od, NapisLuku.Szer(t, pismo, true)) / 2 - pismo * 0.4, r, pismo * 1.5);
            var b = new Button { Template = _luk, Content = w, Width = q.Width, Height = q.Height, Cursor = Cursors.Hand, FocusVisualStyle = null }; void Stan() { bool nad = b.IsMouseOver || b.IsKeyboardFocused; tlo.Stroke = nad ? Kolo.Mieta : linia; tlo.StrokeThickness = b.IsKeyboardFocused ? 3 : nad || akcent || obwod != null ? 2 : 1.2; } b.MouseEnter += (s, z) => Stan(); b.MouseLeave += (s, z) => Stan(); b.GotKeyboardFocus += (s, z) => Stan(); b.LostKeyboardFocus += (s, z) => Stan(); b.Click += (s, z) => a(); System.Windows.Automation.AutomationProperties.SetName(b, t); Canvas.SetLeft(b, q.X); Canvas.SetTop(b, q.Y); c.Children.Add(b); return b;
        }
        static Image ObrazLuku(Canvas c, KsztaltElipsy e, ImageSource i, double x, double t, double d) { var p = e.P(x, t); var im = new Image { Source = i, Width = d, Height = d, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(e.Kat(x, t)), IsHitTestVisible = false }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Canvas.SetLeft(im, p.X - d / 2); Canvas.SetTop(im, p.Y - d / 2); c.Children.Add(im); return im; }

        // na całą szerokość ekranu, między górnymi przyciskami a Sterami; poświata obwódki też się w tym mieści. Na małym ekranie napisy byłyby za drobne - wtedy zostaje prostokąt
        const double Poswiata = 26; KsztaltElipsy ElipsaOkna() { double W = Ekran.ActualWidth, dol = Ekran.ActualHeight - dolny.ActualHeight - 6, gora = 62; return new KsztaltElipsy(W / 2, (gora + dol) / 2, W / 2 - 5, (dol - gora) / 2 - Poswiata); }
        bool WElipsie { get { if (!U.TarczaElipsa) return false; var e = ElipsaOkna(); return e.A >= 640 && e.B >= 280; } }

        // szkło i obwódka jak przy kuli z obrazem właściciela: srebrny blask u góry z lewej, ciemny rant i delikatna poświata, równo na całym brzegu
        static void RamaElipsy(Canvas c, KsztaltElipsy e)
        {
            Ellipse E(double d, Brush linia, double gr, Brush tlo = null) { var x = new Ellipse { Width = 2 * (e.A - d) + gr, Height = 2 * (e.B - d) + gr, Stroke = linia, StrokeThickness = gr, Fill = tlo, IsHitTestVisible = tlo != null }; Canvas.SetLeft(x, e.X - x.Width / 2); Canvas.SetTop(x, e.Y - x.Height / 2); c.Children.Add(x); return x; }
            LinearGradientBrush G(Point a, Point b, params (double p, uint k)[] l) { var g = new LinearGradientBrush { StartPoint = a, EndPoint = b }; foreach (var (p, k) in l) g.GradientStops.Add(new GradientStop(((SolidColorBrush)Kolo.B(k)).Color, p)); g.Freeze(); return g; } bool ja = Kolo.Jasny;
            var wn = new RadialGradientBrush { Center = new Point(0.42, 0.2), GradientOrigin = new Point(0.42, 0.2), RadiusX = 0.95, RadiusY = 0.95 }; foreach (var (p, k) in ja ? new[] { (0.0, 0xFFFFFFFFu), (0.4, 0xFFF7F4FFu), (0.8, 0xFFE6DFF8u), (1.0, 0xFFD0C5EEu) } : new[] { (0.0, 0xFF454A86u), (0.38, 0xFF23264Fu), (0.8, 0xFF14162Fu), (1.0, 0xFF0B0C1Eu) }) wn.GradientStops.Add(new GradientStop(((SolidColorBrush)Kolo.B(k)).Color, p)); wn.Freeze();
            E(-13, Kolo.B(ja ? 0x408F86C8u : 0x18C9C8FFu), 26); E(0, null, 0, wn); E(-3, Kolo.B(ja ? 0xFF8D84B8 : 0xFF05060F), 8); E(4, G(new Point(0.12, 0), new Point(0.88, 1), (0, 0xFFDDE6FF), (0.2, 0xFF8FA0D8), (0.42, ja ? 0xFFB9B2DCu : 0xFF2B2F55), (0.66, ja ? 0xFFA69DD0u : 0xFF15172E), (0.86, 0xFF6C74A8), (1, 0xFFC6D2F5)), 9); E(10.5, Kolo.B(ja ? 0x908D84B8 : 0xD907081A), 5); E(15, G(new Point(0.1, 0), new Point(0.7, 1), (0, 0x70FFFFFF), (0.3, 0x14FFFFFF), (0.8, 0x00FFFFFF), (1, 0x30FFFFFF)), 4); E(1.2, G(new Point(0, 0), new Point(1, 1), (0, 0xF2FFFFFF), (0.35, 0x59B9C6FF), (0.7, 0x597C5CFF), (1, 0xCC5FE3C0)), 2);
        }

        // ---------- wyjazd i powrót ----------
        // okno wyrasta ze środka ekranu, a zamknięte zwija się tam z powrotem (właściciel 2026-12-28); przy zatrzymanym ruchu jest od razu. Rusza się gotowy obraz, więc karta graficzna pracuje tylko przez chwilę
        readonly Canvas elOdlot = new Canvas { IsHitTestVisible = false }; Canvas oknoElipsy; const double Najmniej = 0.04;
        static void SkalaElipsy(Canvas o, KsztaltElipsy e, double od, double na, int ms, bool wyjazd, Action potem)
        {
            var sk = new ScaleTransform(na, na, e.X, e.Y); o.RenderTransform = sk; o.CacheMode = new BitmapCache(1); var cz = TimeSpan.FromMilliseconds(ms); IEasingFunction f = new CubicEase { EasingMode = wyjazd ? EasingMode.EaseOut : EasingMode.EaseIn }; var a = new DoubleAnimation(od, na, cz) { EasingFunction = f }; a.Completed += (s, z) => potem();
            sk.BeginAnimation(ScaleTransform.ScaleXProperty, a); sk.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(od, na, cz) { EasingFunction = f }); o.BeginAnimation(OpacityProperty, new DoubleAnimation(wyjazd ? 0.25 : 1, wyjazd ? 1 : 0.25, cz));
        }
        // nakładka zamyka się od razu i można już pracować dalej; zwija się tylko obraz okna
        void PowrotElipsy()
        {
            var o = oknoElipsy; oknoElipsy = null; if (o == null || !nakladka.Children.Contains(o) || U.RuchStoi) return; double teraz = (o.RenderTransform as ScaleTransform)?.ScaleX ?? 1; nakladka.Children.Remove(o); elOdlot.Children.Clear(); elOdlot.Children.Add(o); SkalaElipsy(o, ElipsaOkna(), teraz, Najmniej, 300, false, () => elOdlot.Children.Remove(o));
        }

        // ---------- wspólne klocki okna ----------
        // S - ile razy mniejsze od wzoru na ekran 1920×1080; X() i F() przeliczają miejsce w poziomie i pismo (nigdy mniejsze niż 11,5)
        const double RzadGora = -0.715, RzadDol = 0.715, GruboscGuzika = 0.05;
        sealed class OknoElipsy
        {
            readonly Okno o; internal readonly KsztaltElipsy E; internal readonly double S; readonly double kx; internal readonly Canvas Cale, C = new Canvas();
            internal OknoElipsy(Okno o, bool wjazd)
            {
                this.o = o; E = o.ElipsaOkna(); kx = E.A / 955; S = Math.Min(kx, E.B / 446); Cale = new Canvas { Width = o.Ekran.ActualWidth, Height = o.Ekran.ActualHeight }; o.nakladka.Children.Clear(); RamaElipsy(Cale, E); Cale.Children.Add(C); o.nakladka.Children.Add(Cale); o.oknoElipsy = Cale; var z = o.ZamknijOkno(); Poloz(z, 46, E.P(X(585), -0.9));
                if (wjazd && !o.U.RuchStoi) { o.elOdlot.Children.Clear(); SkalaElipsy(Cale, E, Najmniej, 1, 380, true, () => { Cale.CacheMode = null; Cale.RenderTransform = Transform.Identity; }); }
            }
            internal double X(double x) => x * kx; internal double F(double w) => Math.Max(11.5, w * S);
            internal void Poloz(FrameworkElement k, double d, Point p) { Canvas.SetLeft(k, p.X - d / 2); Canvas.SetTop(k, p.Y - d / 2); C.Children.Add(k); }
            internal void Napis(string t, double r, double x, int gdzie, double w, bool gruba, Brush b, double naj = double.PositiveInfinity) => C.Children.Add(new NapisLuku(E, t, r, x, gdzie, F(w), gruba, b, naj));
            internal double Szer(string t, bool rys = false) => NapisLuku.Szer(t, F(17), true) + 44 * S + (rys ? F(17) * 1.7 : 0); internal double Odstep => 12 * S;
            // przyciski jeden za drugim od x; odstep - dodatkowa przerwa przed przyciskiem
            internal List<Button> Rzad(double r, double x, params (string t, string rys, bool akcent, double odstep, Action a)[] l) { var w = new List<Button>(); foreach (var g in l) { x += g.odstep; double sz = Szer(g.t, g.rys != null); w.Add(o.GuzikLuku(C, E, g.t, r, x + sz / 2, sz, GruboscGuzika, F(17), g.akcent, g.a, g.rys == null ? null : Kolo.Rysunek(g.rys))); x += sz + Odstep; } return w; }
            internal double Cala(params (string t, string rys, bool akcent, double odstep, Action a)[] l) => l.Sum(g => Szer(g.t, g.rys != null) + g.odstep) + Odstep * (l.Length - 1);

            // pole szukania: ramka, lupa i napis idą po łuku jak przyciski; tekst prostuje się tylko na czas pisania, bo to zwykłe pole
            internal TextBox Szukaj(double srodek, double szer, string teraz, Action<string> zmiana)
            {
                var (linia, x) = PoleSzukania("Szukaj programu"); double r = RzadGora; linia.Width = szer; linia.Height = Math.Max(36, 46 * S); linia.CornerRadius = new CornerRadius(linia.Height / 2); linia.RenderTransformOrigin = new Point(0.5, 0.5); linia.RenderTransform = new RotateTransform(E.Kat(srodek, r)); linia.BorderThickness = new Thickness(0); linia.Background = Brushes.Transparent; x.Text = teraz; x.FontSize = F(17);
                var ramka = new Path { Data = E.Pas(r, srodek - szer / 2, srodek + szer / 2, GruboscGuzika), Fill = Kolo.Jasny ? Szklo(0xFFDCD3F0, 0xFFF1ECFC, 0xFFFBF9FF) : Szklo(0xFF07081A, 0xFF0B0C1E, 0xFF14162F), StrokeThickness = 1.5, IsHitTestVisible = false }; C.Children.Add(ramka); var poLuku = new Canvas { IsHitTestVisible = false }; C.Children.Add(poLuku); var p = E.P(srodek, r); Canvas.SetLeft(linia, p.X - szer / 2); Canvas.SetTop(linia, p.Y - linia.Height / 2); C.Children.Add(linia);
                void Stan() { bool pisze = x.IsKeyboardFocused, pusto = x.Text == ""; ramka.Stroke = pisze || linia.IsMouseOver ? Kolo.Mieta : Kolo.Linia; linia.Child.Opacity = pisze ? 1 : 0; poLuku.Children.Clear(); if (pisze) return; double lw = srodek - szer / 2; ObrazLuku(poLuku, E, PanelWindows.Obraz("M10.5,4 A6.5,6.5 0 1 1 10.49,4 M15.3,15.3 L20.5,20.5", 0xFF5FE3C0), lw + 26 * S, r, 24 * S); poLuku.Children.Add(new NapisLuku(E, pusto ? Tr("Szukaj programu") : x.Text, r, lw + 46 * S, -1, F(17), false, pusto ? Kolo.Szary : Kolo.Napis, szer - 70 * S)); }
                x.GotKeyboardFocus += (s, z) => Stan(); x.LostKeyboardFocus += (s, z) => Stan(); linia.MouseEnter += (s, z) => Stan(); linia.MouseLeave += (s, z) => Stan(); x.TextChanged += (s, z) => { Stan(); zmiana(x.Text.Trim()); }; Stan(); return x;
            }
        }

        // dwie kolumny wygiętych wierszy; ile się mieści, zależy od wysokości ekranu. Kółko myszy przewija po jednym, z prawej łuk pokazuje, gdzie się jest
        sealed class ListaElipsy
        {
            readonly OknoElipsy w; readonly bool stoi; readonly Canvas c = new Canvas(); readonly double krok; internal readonly int Naraz; internal int Od, Ile; internal Action<Canvas, int, double, double, double, double> Wiersz; internal Action<bool, bool> Mozna; internal string Pusto = "";
            internal ListaElipsy(OknoElipsy w, bool stoi) { this.w = w; this.stoi = stoi; Naraz = Math.Max(4, Math.Min(8, (int)(1.26 * w.E.B / 54))); krok = 1.264 / Naraz; w.C.Children.Add(c); w.Cale.MouseWheel += (s, z) => { z.Handled = true; Przesun(z.Delta > 0 ? -1 : 1); }; }
            int Rzedow => (Ile + 1) / 2;
            internal void Przesun(int o) { int byl = Od; Od += o; Rysuj(o); if (Od == byl) c.BeginAnimation(OpacityProperty, null); }
            internal void Rysuj(int skad = 0)
            {
                Od = Math.Max(0, Math.Min(Rzedow - Naraz, Od)); c.Children.Clear(); Mozna?.Invoke(Od > 0, Od < Rzedow - Naraz); var e = w.E; double s = w.S; if (Ile == 0) { c.Children.Add(new NapisLuku(e, Pusto, -0.2, 0, 0, w.F(20), false, Kolo.Szary, e.A * 1.5)); return; }
                for (int i = 0; i < Naraz; i++) for (int j = 0; j < 2; j++) { int nr = (Od + i) * 2 + j; if (nr < Ile) Wiersz(c, nr, -0.632 + krok * (i + 0.5), j == 0 ? -e.A * 0.83 : 14 * s, j == 0 ? -14 * s : e.A * 0.83, krok * 0.43); }
                if (Rzedow > Naraz) { double sz = 1.1 * Naraz / Rzedow, g = -0.55 + (1.1 - sz) * Od / (Rzedow - Naraz); Tor(-0.55, 0.55, Kolo.Tor); Tor(g, g + sz, Kolo.Mieta); }
                if (skad == 0 || stoi) return; var cz = TimeSpan.FromMilliseconds(170); var tt = new TranslateTransform(); c.RenderTransform = tt; tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Math.Sign(skad) * krok * e.B * 0.8, 0, cz) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); c.BeginAnimation(OpacityProperty, new DoubleAnimation(0.45, 1, cz));
            }
            void Tor(double a, double b, Brush k) { var e = w.E; Point P(double t) => e.P(e.A * 0.9 * Math.Sqrt(1 - t * t * 0.35), t); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(P(a), false, false); x.PolyLineTo(Enumerable.Range(1, 20).Select(q => P(a + (b - a) * q / 20)).ToList(), true, true); } g.Freeze(); c.Children.Add(new Path { Data = g, Stroke = k, StrokeThickness = 5 * w.S, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }); }
        }

        // ---------- Tarcza w elipsie ----------
        void RysujElipse(bool wjazd)
        {
            var w = new OknoElipsy(this, wjazd); listaTarczy = w.Cale; var e = w.E; double s = w.S; var wsz = SpisTarczy(); int za = oslony?.Count(q => q.Value.Poziom > 0) ?? 0;
            // góra: tytuł, tarcza i ile za osłoną; niżej dodawanie, szukanie i co znaczą trzy kule
            ObrazLuku(w.C, e, ObrazTarczy(za > 0 ? 1 : -1, Kolo.Rysunek("internet")), 0, -0.88, 70 * s); w.Napis(Tr(za > 0 ? "Tarcza podniesiona" : "Tarcza opuszczona"), -0.875, w.X(-55), 1, 32, true, Kolo.Mieta, w.X(420)); w.Napis(oslony == null ? Tr("Sprawdzam Zaporę Windows…") : Tr("Programy za osłoną: ") + za, -0.875, w.X(60), -1, 19, false, Kolo.Szary, w.X(400));
            var dod = new (string, string, bool, double, Action)[] { (Tr("Dodaj program"), "o-dodaj", true, 0, WybierzProgramy), (Tr("Dodaj cały folder"), "folder:" + U.Foldery + ":+", true, 0, WskazFolderTarczy) }; var d1 = w.Rzad(RzadGora, w.X(-105) - w.Cala(dod), dod)[0]; if (wjazd) d1.Loaded += (q, z) => d1.Focus();
            var li = new ListaElipsy(w, U.RuchStoi) { Od = (int)Math.Round(tarczaY) }; List<Chroniony> l = null; void Lista() { l = UlozTarcze(wsz.Where(q => (!tarczaTylko || q.Poziom > 0) && (tarczaSzuka == "" || Ma(q.Nazwa, tarczaSzuka)))).ToList(); li.Ile = l.Count; li.Rysuj(); }
            w.Szukaj(w.X(80), w.X(340), tarczaSzuka, t => { tarczaSzuka = t; li.Od = 0; Lista(); }); double lx = w.X(275); var krotkie = new[] { "Internet", "Dom", "Odcięty" }; for (int i = 0; i < 3; i++) { ObrazLuku(w.C, e, Kolo.Rysunek(_osRys[i]), lx + 13 * s, RzadGora, 28 * s); var t = Tr(krotkie[i]); w.Napis(t, RzadGora, lx + 32 * s, -1, 16, false, Kolo.Napis); lx += 54 * s + NapisLuku.Szer(t, w.F(16), false); }
            li.Pusto = Tr(tarczaTylko ? "Żaden program nie jest za osłoną" : "Nie ma takiego programu. Możesz go wskazać na dysku: Dodaj program"); li.Wiersz = (c, nr, t, x1, x2, ht) => WierszLuku(c, w, l[nr], t, x1, x2, ht);
            // dół: co pokazać, przewijanie, przywracanie i powrót
            void Pokaz1(bool tylko) { tarczaTylko = tylko; tarczaY = 0; RysujTarcze(false); } double pr = 24 * s; var dol = new List<(string, string, bool, double, Action)> { (Tr("Wszystkie"), null, !tarczaTylko, 0, () => Pokaz1(false)), (Tr("Za osłoną"), null, tarczaTylko, 0, () => Pokaz1(true)), (KolejTarczy, null, false, 0, () => { ZmienKolejTarczy(); tarczaY = 0; RysujTarcze(false); }), (Tr("Wyżej"), null, false, pr, () => li.Przesun(1 - li.Naraz)), (Tr("Niżej"), null, false, 0, () => li.Przesun(li.Naraz - 1)) };
            if (za > 0) dol.Add((Tr("Przywróć wszystkim"), null, false, pr, PrzywrocWszystkim)); if (!zaporaDziala && !tarczaPracuje) dol.Add((Tr("Włącz Zaporę Windows"), null, true, za > 0 ? 0 : pr, WlaczZapore)); dol.Add((Tr("Wróć"), null, true, 0, ZamknijNakladke)); var rz = w.Rzad(RzadDol, -w.Cala(dol.ToArray()) / 2, dol.ToArray());
            li.Mozna = (wyzej, nizej) => { tarczaY = li.Od; rz[3].Czynny(wyzej); rz[4].Czynny(nizej); }; w.Napis(StanTarczy(out var kolor, out bool gruby), 0.885, 0, 0, 18, gruby, kolor, e.A * 0.95); Lista();
        }
        static double Mniej(KsztaltElipsy e, double x) => Math.Min(1, e.Zwezenie(x) * 1.08);
        void WierszLuku(Canvas c, OknoElipsy w, Chroniony x, double t, double x1, double x2, double ht)
        {
            var e = w.E; double s = w.S, xi = x1 + 62 * s, od = x1 + 100 * s, kule = x2 - 176 * s, nw = kule - 34 * s - od; var pas = new Path { Data = e.Pas(t, x1, x2, ht), Fill = SzkloWiersza, Stroke = Kolo.Linia, StrokeThickness = 1.1 }; pas.MouseEnter += (q, z) => pas.Stroke = Kolo.Mieta; pas.MouseLeave += (q, z) => pas.Stroke = Kolo.Linia; c.Children.Add(pas); IkonaDo(ObrazLuku(c, e, null, xi, t, 44 * s * Mniej(e, xi)), x);
            var n = x.Nazwa.Split('\n')[0]; var (o, kolor) = OpisOslony(x); c.Children.Add(new NapisLuku(e, n, t - ht * 0.36, od, -1, w.F(20.5), true, Kolo.Napis, nw)); c.Children.Add(new NapisLuku(e, o, t + ht * 0.46, od, -1, w.F(14.5), false, kolor, nw)); pas.ToolTip = Listwa.Dymek(n + "\n" + o);
            for (int i = 0; i < 3; i++) { double xk = kule + i * 55 * s, d = Math.Max(26, 49 * s * Mniej(e, xk)); var k = KulaOslony(x, i, d); var p = e.P(xk, t); Canvas.SetLeft(k, p.X - d / 2); Canvas.SetTop(k, p.Y - d / 2); c.Children.Add(k); }
        }

        // „Które programy?”: ten sam układ, a wiersz zaznacza się jednym kliknięciem
        void WybierzWElipsie(List<Chroniony> wsz, Func<Chroniony, string> klucz)
        {
            var zazn = new HashSet<string>(); string szuka = ""; int od = 0; Rys(true);
            void Rys(bool pierwszy)
            {
                var w = new OknoElipsy(this, false); var e = w.E; double s = w.S; List<Chroniony> l = null; w.Napis(Tr("Które programy?"), -0.885, 0, 0, 32, true, Kolo.Mieta); var li = new ListaElipsy(w, U.RuchStoi) { Od = od, Pusto = Tr("Nie ma takiego programu na liście") }; void Lista() { l = UlozTarcze(wsz.Where(q => szuka == "" || Ma(q.Nazwa, szuka))).ToList(); li.Ile = l.Count; li.Rysuj(); }
                var x = w.Szukaj(w.X(-330), w.X(320), szuka, t => { szuka = t; li.Od = 0; Lista(); }); if (pierwszy) x.Loaded += (q, z) => x.Focus(); w.Rzad(RzadGora, w.X(-150), (KolejTarczy, null, false, 0, () => { ZmienKolejTarczy(); od = 0; Rys(false); }), (Tr("Nie ma go tutaj, wskażę na dysku"), "dyski", false, 0, WskazProgramTarczy));
                var gora = new[] { (Tr("Wyżej"), (string)null, false, 0.0, (Action)(() => li.Przesun(1 - li.Naraz))), (Tr("Niżej"), null, false, 0, () => li.Przesun(li.Naraz - 1)), (Tr("Dalej"), null, true, 40 * s, () => { var g = wsz.Where(q => zazn.Contains(klucz(q))).ToList(); if (g.Count > 0) JakaOslona(g); }), (Tr("Wróć"), null, true, 0, () => RysujTarcze(false)) }; var rz = w.Rzad(RzadDol, -w.Cala(gora) / 2, gora); li.Mozna = (wy, ni) => { od = li.Od; rz[0].Czynny(wy); rz[1].Czynny(ni); };
                NapisLuku ile = null; void Stan() { if (ile != null) w.C.Children.Remove(ile); w.C.Children.Add(ile = new NapisLuku(e, zazn.Count == 0 ? Tr("Zaznacz jeden albo kilka. Orbit zna już Twoje programy, nie trzeba szukać plików.") : Tr("Zaznaczone: ") + zazn.Count, 0.885, 0, 0, w.F(18), zazn.Count > 0, zazn.Count > 0 ? Kolo.Mieta : Kolo.Szary, e.A * 0.95)); rz[2].Czynny(zazn.Count > 0); } Stan();
                li.Wiersz = (c, nr, t, x1, x2, ht) =>
                {
                    var q = l[nr]; var g = e.Pas(t, x1, x2, ht); var r = g.Bounds; var pas = new Path { Data = g, Fill = SzkloWiersza }; var k = new Canvas { Width = r.Width, Height = r.Height, RenderTransform = new TranslateTransform(-r.X, -r.Y) }; k.Children.Add(pas); double xi = x1 + 62 * s, xp = x2 - 62 * s; IkonaDo(ObrazLuku(k, e, null, xi, t, 44 * s * Mniej(e, xi)), q); k.Children.Add(new NapisLuku(e, q.Nazwa.Split('\n')[0], t, x1 + 100 * s, -1, w.F(20.5), true, Kolo.Napis, xp - 34 * s - x1 - 100 * s));
                    double d = 32 * s; var pp = e.P(xp, t); var kol = new Ellipse { Width = d, Height = d, Stroke = Kolo.Linia, StrokeThickness = 2, IsHitTestVisible = false }; var pt = Ptaszek(d); foreach (var z in new FrameworkElement[] { kol, pt }) { Canvas.SetLeft(z, pp.X - d / 2); Canvas.SetTop(z, pp.Y - d / 2); k.Children.Add(z); }
                    var b = new Button { Template = _luk, Content = k, Width = r.Width, Height = r.Height, Cursor = Cursors.Hand, FocusVisualStyle = null }; void Zn() { bool on = zazn.Contains(klucz(q)); pas.Stroke = on || b.IsMouseOver || b.IsKeyboardFocused ? Kolo.Mieta : Kolo.Linia; pas.StrokeThickness = b.IsKeyboardFocused ? 3 : on ? 2 : 1.1; pt.Opacity = on ? 1 : 0; System.Windows.Automation.AutomationProperties.SetItemStatus(b, on ? Tr("Zaznaczone") : ""); }
                    b.Click += (q1, z) => { if (!zazn.Remove(klucz(q))) zazn.Add(klucz(q)); Dzwiek.Graj("wiecej", 3); Zn(); Stan(); }; b.MouseEnter += (q1, z) => Zn(); b.MouseLeave += (q1, z) => Zn(); b.IsKeyboardFocusedChanged += (q1, z) => Zn(); System.Windows.Automation.AutomationProperties.SetName(b, q.Nazwa.Split('\n')[0]); Zn(); Canvas.SetLeft(b, r.X); Canvas.SetTop(b, r.Y); c.Children.Add(b);
                }; Lista();
            }
        }

        // „Jaka osłona?”: trzy duże tarcze, podpisy po łuku
        void OslonaWElipsie(bool wjazd, ImageSource znak, string opis, int teraz, bool mozna, (int p, string t, string o)[] co, Action<int> wybor, string dol, Action wroc)
        {
            var w = new OknoElipsy(this, wjazd); var e = w.E; double s = w.S; w.Napis(Tr("Jaka osłona?"), -0.88, 0, 0, 32, true, Kolo.Mieta); w.Napis(opis, -0.755, 0, 0, 19, false, Kolo.Szary, e.A * 1.05);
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
