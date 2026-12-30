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
    // 🪐 spokojny ruch (właściciel 2026-12-23): małe planety płynące za kulami po liniach orbit i, niezależnie od nich, jeden z trzech ruchów samych kul (rozdzielone 2026-12-24: „to dwa różne efekty”).
    // Jeden zegar (Takt.cs), przesuwa tylko gotowe obrazy; stoi, gdy Orbit jest zasłonięty, zminimalizowany, otwarte jest menu albo coś się układa
    sealed partial class Okno
    {
        internal const int BezRuchu = 0, Unoszenie = 1, PowolnaOrbita = 2, OddechSwiatla = 3; internal static readonly string[] Male = { "wyłączone", "bardzo powoli", "spokojnie", "żywiej" }, RysunkiRuchu = { "r-0", "r-2", "r-3", "r-4" }, Ruchy = { "Bez ruchu", "Unoszenie", "Powolna orbita", "Oddech światła" }, Tempa = { "bardzo powoli", "spokojnie", "żywiej" };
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
        bool KuleKraza => U.RuchDuzych == PowolnaOrbita;
        // kule stają tam, dokąd już dopłynęły; środek trochę maleje, żeby przepłynęły nad nim bez dotykania
        void Przeplyn(Tarcza t, Point c)
        {
            if (!KuleKraza || t.Punkty == null || t.Punkty.Length == 0) return; if (t.R2 <= 0) t.Srednica = Math.Max(120, Math.Min(t.Srednica, 2 * (t.Ry - t.R - 8))); var a = new Elipsa(c, t.Rx, t.Ry); var b = t.R2 > 0 ? new Elipsa(c, t.Rx2, t.Ry2) : null;
            t.Punkty = t.Punkty.Select((p, i) => { var e = b != null && i >= t.Zewn ? b : a; return e.Miejsce(e.Czesc(p) + przebyta); }).ToArray();
        }

        // ---------- zegar ----------
        sealed class Ruszany { internal Kolo K; internal Elipsa E; internal double Czesc, Moc = 1, Nr; internal Ellipse Swiatlo; internal Point Baza; }
        sealed class Mala { internal Elipsa E; internal double Czesc, Wolniej; internal TranslateTransform T; }
        readonly List<Ruszany> ruszane = new List<Ruszany>(); readonly List<Mala> male = new List<Mala>(); Takt ruchZ; readonly System.Diagnostics.Stopwatch ruchCzas = new System.Diagnostics.Stopwatch(); double ruchT, ruchPoprz, ruchMoc = 1, malaDroga, drogaBazy;
        // tuż przed pokazaniem nowego rysunku, więc nic nie mignie
        void NowyRuch() { dal.Children.Clear(); ruszane.Clear(); swiatla.RemoveAll(s => s.Gdzie == pole); male.Clear(); orbity.Clear(); if (zbierze) return; zbierze = true; Dispatcher.BeginInvoke(new Action(ZbierzRuch), DispatcherPriority.DataBind); }
        void ZbierzRuch()
        {
            UlozGore(); RysujRogi(); UstawOknaRogow(); CienNapisow(); zbierze = false; foreach (var k in pole.Children.OfType<Kolo>()) k.NaKarte(true); ruszane.Clear(); male.Clear(); foreach (var e in pole.Children.OfType<FrameworkElement>().Where(x => ReferenceEquals(x.Tag, _ozdoba)).ToList()) pole.Children.Remove(e); if (zamyka) { ruchZ?.Stop(); return; } drogaBazy = przebyta;
            if (U.Male > 0) { for (int i = 0; i < orbity.Count; i++) { bool mala = orbity[i].Rx < H1() * 0.4; int ile = mala ? 1 : i % 2 == 0 ? 3 : 2; for (int j = 0; j < ile; j++) DodajMala(orbity[i], (i * 0.37 + j / (double)ile + (j % 2) * 0.07) % 1, i * 2 + j, i % 2 == 0 ? 1 : 1.35); } }
            if (U.RuchDuzych != BezRuchu)
            {
                int nr = 0; foreach (var k in pole.Children.OfType<Kolo>().Where(k => !k.Srodkowe && k.D >= 60 && (k.R != null || k.Miejsce != null || k.Klucz?.StartsWith("x:", StringComparison.Ordinal) == true)).ToList())
                {
                    var r = new Ruszany { K = k, Nr = nr++, Baza = k.Srodek, E = orbity.FirstOrDefault(e => e.Lezy(k.Srodek)) }; if (U.RuchDuzych == PowolnaOrbita && r.E == null) continue; if (r.E != null) r.Czesc = r.E.Czesc(k.Srodek);
                    if (U.RuchDuzych == OddechSwiatla) { double d = k.D * 1.1; r.Swiatlo = new Ellipse { Width = d, Height = d, Stroke = _swiatla[(nr - 1) % 3], StrokeThickness = k.D * 0.055, Opacity = 0, IsHitTestVisible = false, Tag = _ozdoba }; Canvas.SetLeft(r.Swiatlo, k.Srodek.X - d / 2); Canvas.SetTop(r.Swiatlo, k.Srodek.Y - d / 2); Panel.SetZIndex(r.Swiatlo, -1); pole.Children.Add(r.Swiatlo); } ruszane.Add(r);
                }
            }
            if (ruchZ == null) { ruchZ = new Takt(Klatka, KrokRuchu); ruchCzas.Start(); } ruchPoprz = ruchCzas.Elapsed.TotalSeconds; Rusz(0); film?.Graj(Rusza("tlo") && WidacKosmos); if (ruszane.Count > 0 && Rusza("planety") || male.Count > 0 && Rusza("male") || swiatla.Any(s => Rusza(s.Co)) || TloRusza && Rusza("tlo") || Rusza("kosz")) ruchZ.Start(); else ruchZ.Stop();
        }
        double H1() => Math.Min(pole.ActualHeight, pole.ActualWidth); static readonly object _ozdoba = new object();
        static readonly Brush[] _swiatla = new[] { 0xFF5FE3C0u, 0xFFB5A6FFu, 0xFFFFD36Bu }.Select(k => { var b = new SolidColorBrush(Color.FromRgb((byte)(k >> 16), (byte)(k >> 8), (byte)k)); b.Freeze(); return (Brush)b; }).ToArray();
        // napisy przewijają się też w otwartym menu; pod programem Kosmos ich nie rusza, a listwa i jej wyniki są wtedy na wierzchu
        bool MozePrzewijac(Window o) => o != this || WindowState != WindowState.Minimized && (przestrzen == null ? IsActive : przestrzen.Biezacy == IntPtr.Zero);
        // widać Kosmos i nic się na nim teraz nie dzieje
        bool MozeRuszac => WidacKosmos && nakladka.Visibility != Visibility.Visible && ciagniete == null && !uklada;
        bool WidacKosmos => WindowState != WindowState.Minimized && IsVisible && (przestrzen == null ? IsActive : przestrzen.Biezacy == IntPtr.Zero);
        // Każda klatka to praca karty graficznej, a słabsza, wbudowana w procesor, zabiera mu wtedy moc (właściciel 2026-12-25: „procesor w ogóle nie schodzi”). Dlatego kule i tarcze leżą na karcie jako gotowe obrazy (Kolo.NaKarte), wszystko rusza się w jednym takcie (Takt.cs), 30 razy na sekundę, a gdy pracujesz w innym oknie - 20
        internal static int Klatka = 33; internal const int KlatkaZBoku = 50; internal double OdstepKlatek => IsActive && tempo.Stopien == 0 ? Klatka : Math.Max(Klatka, KlatkaZBoku);
        // 🌿 Orbit sam pilnuje, ile bierze karcie graficznej. Nigdy nie schodzi poniżej 20 klatek, bo ruch by szarpał (właściciel 2026-12-25): gdy to za mało, staje samo tło z siatką, najdroższe, bo zajmuje całe okno, a kule i kokpit płyną dalej
        readonly Tempo tempo = new Tempo(); int tempoNr;
        internal sealed class Tempo
        {
            // Procent zależy od zegara karty: mocna karta na najniższym zegarze (Velivo Procesor w trybie Cichym) pokazuje 25 %, choć prawie nic nie robi. Próg 25 / powrót poniżej 10 zatrzymywał jej tło na stałe (właściciel 2026-12-25), dlatego progi są wyższe, osobne dla każdego stopnia i powrót jest blisko nich
            static readonly double[] Duzo = { 40, 60 }, Malo = { 0, 22, 45 }; internal int Stopien { get; private set; } int duzo, malo, czeka = 8;   // odczyt co 2 s: w dół po 6 s, z powrotem po 16 s, a gdy znów było za dużo, coraz później - nic nie miga
            internal void Odczyt(double nasza)
            {
                if (nasza < 0) return; duzo = Stopien < 2 && nasza > Duzo[Stopien] ? duzo + 1 : 0; malo = nasza < Malo[Stopien] ? malo + 1 : 0;
                if (duzo >= 3) { Stopien++; duzo = malo = 0; if (wrocil) czeka = Math.Min(240, czeka * 2); wrocil = false; } else if (malo >= czeka && Stopien > 0) { Stopien--; duzo = malo = 0; wrocil = true; }
            }
            bool wrocil;
        }
        void DostrojTempo() { if (Pomiary.GpuNr == tempoNr) return; tempoNr = Pomiary.GpuNr; if (!WspolnyTakt) return; tempo.Odczyt(Pomiary.GpuNasz); if (tempo.Stopien == 2) CiezkiRuch(Tr("Grafika ma dużo pracy")); }
        bool TloStoi => tempo.Stopien == 2;
        bool WspolnyTakt => ruchZ != null && ruchZ.IsEnabled && MozeRuszac;
        void KrokRuchu()
        {
            double t = ruchCzas.Elapsed.TotalSeconds, dt = Math.Min(0.5, t - ruchPoprz); ruchPoprz = t; if (Laduje) { film?.Graj(false); ruchZ.Co = 200; return; } film?.Graj(Rusza("tlo") && WidacKosmos && !TloStoi); if (!MozeRuszac && WidacKosmos && swiatla.Any(s => s.Gdzie == nakladka)) { ruchZ.Co = OdstepKlatek; CzasSwiatel(dt); RuszTlo(dt); RuszSwiatla(nakladka); return; } if (!MozeRuszac) { ruchZ.Co = 400; return; } ruchZ.Co = OdstepKlatek; Rusz(dt); KokpitZRuchem();
        }
        // każde światło ma zegar tego, do czego należy: zatrzymane zostaje w miejscu, a reszta płynie dalej
        readonly Dictionary<string, double> czasS = new Dictionary<string, double> { ["swiatlo"] = 0, ["obrot"] = 0, ["tlo"] = 0 }; static readonly string[] _zegarySwiatel = { "swiatlo", "obrot", "tlo" };
        void CzasSwiatel(double dt) { if (dt > 0) foreach (var z in _zegarySwiatel) if (Rusza(z)) czasS[z] += dt; }
        void Rusz(double dt)
        {
            CzasSwiatel(dt); if (KulaObraca && Rusza("obrot")) katKuli = (katKuli + dt / KulaCentralna.Okres[U.ObrotKuli - 1]) % 1; RuszTlo(dt); if (Rusza("male")) malaDroga += dt / _okrazenie[U.Male - 1]; foreach (var m in male) { var p = m.E.Miejsce(m.Czesc + malaDroga / m.Wolniej); m.T.X = p.X; m.T.Y = p.Y; }
            RuszSwiatla(pole); if (Rusza("kosz")) KrokDziury(dt); if (ruszane.Count == 0 || dt > 0 && !Rusza("planety")) return; ruchT += dt;
            bool nad = pole.IsMouseOver && ruszane.Any(r => r.K.IsMouseOver) || gwiazdka?.IsMouseOver == true || oko?.IsMouseOver == true; ruchMoc += ((nad ? 0 : 1) - ruchMoc) * Math.Min(1, dt * 5);   // kula pod kursorem nie ucieka
            if (U.RuchDuzych == PowolnaOrbita) { przebyta = (przebyta + dt * ruchMoc / (_okrazenie[U.Tempo] * 8)) % 1; foreach (var r in ruszane) { var p = r.E.Miejsce(r.Czesc + przebyta - drogaBazy); r.K.Odsun(p.X - r.Baza.X, p.Y - r.Baza.Y); } }
            else if (U.RuchDuzych == Unoszenie) foreach (var r in ruszane) { r.Moc += ((r.K.IsMouseOver ? 0 : 1) - r.Moc) * Math.Min(1, dt * 5); r.K.Odsun(2.5 * Math.Cos(ruchT * 2 * Math.PI / (8 + r.Nr % 3) + r.Nr * 2.3) * r.Moc, 5 * Math.Sin(ruchT * 2 * Math.PI / (6 + r.Nr % 4) + r.Nr * 1.7) * r.Moc); }
            else if (U.RuchDuzych == OddechSwiatla) foreach (var r in ruszane) { double s = Math.Max(0, Math.Sin(ruchT * 2 * Math.PI / 9 - r.Nr * 2 * Math.PI / ruszane.Count)); r.Swiatlo.Opacity = s * s * s * 0.5; }
        }

        // ---------- wielka kula ----------
        // trzy ruchy do wyboru (właściciel 2026-12-24): blask okrąża kulę, zorza płynie w środku, poświata oddycha albo wokół zagina się czasoprzestrzeń (Czasoprzestrzen.cs); napisy i ikony stoją. Zorza nie wychodzi poza kulę, więc nie trzeba niczego przycinać
        internal const int Blask = 1, Zorza = 2, Oddech = 3, Zagiecia = 4; static readonly string[] RysunkiKuli = { "r-0", "u-powitanie", "e-zorza", "r-4", "zagiecie" }; internal static readonly string[] RuchyKuli = { "Bez ruchu", "Wędrujące światło", "Zorza", "Oddech światła", "Zagięcie czasoprzestrzeni" };
        sealed class Swiatlo { internal string Co = "swiatlo"; internal Canvas Gdzie; internal UIElement E; internal TranslateTransform T; internal RotateTransform Kat; internal ScaleTransform Skala; internal KulaCentralna Kula; internal Gwiazda Ogien; internal SerceTwarz Serce; internal double Wahanie, R, Okres, Faza, Od, Do; }
        readonly List<Swiatlo> swiatla = new List<Swiatlo>();
        void ZywaKula(Canvas gdzie, Point c, double d, Canvas warstwa = null)
        {
            int jak = U.RuchKuli; Ellipse Kolko(double s, Brush f, Transform t) { var e = new Ellipse { Width = s, Height = s, Fill = f, IsHitTestVisible = false, RenderTransform = t }; if (t != null) e.CacheMode = new BitmapCache(s > d * 0.9 ? 1 : 0.5); Canvas.SetLeft(e, c.X - s / 2); Canvas.SetTop(e, c.Y - s / 2); (warstwa ?? gdzie).Children.Add(e); return e; }
            RadialGradientBrush G(params (double gdzieS, byte moc, uint barwa)[] p) { var b = new RadialGradientBrush(); foreach (var (g, m, k) in p) b.GradientStops.Add(new GradientStop(Color.FromArgb(m, (byte)(k >> 16), (byte)(k >> 8), (byte)k), g)); b.Freeze(); return b; }
            if (jak == Oddech) { uint k = U.Jasny ? 0x9C84F0u : 0xA99BFFu; swiatla.Add(new Swiatlo { Gdzie = gdzie, E = Kolko(d * 1.18, G((0.8, 0, k), (0.85, 230, k), (0.92, 90, k), (1, 0, k)), null), Okres = 8, Od = 0.08, Do = 0.85 }); }
            if (jak == Zagiecia) Zagiecie(gdzie, c, d); else if (gdzie == pole && U.TloTu == TloKosmosu.Czas) { int ile = swiatla.Count; Siatka(gdzie, c, d / 2); foreach (var x in swiatla.Skip(ile)) x.Co = "tlo"; RuszSwiatla(gdzie); }
            if (gdzie == pole && U.KulaTu == Gwiazda.Numer) { var o = new Gwiazda(warstwa, c, d, Math.Min(c.Y, pole.ActualHeight - c.Y) - d / 2); o.Ustaw(katKuli, czasS["obrot"]); swiatla.Add(new Swiatlo { Co = "obrot", Gdzie = gdzie, Ogien = o, Okres = 60 }); }
            else if (gdzie == pole && U.KulaTu == SerceTwarz.Numer) { var o = new SerceTwarz(warstwa, c, d, w.T != Typ.Srodek); o.Ustaw(katKuli, U.PelnyObrot, 0); if (KulaObraca || jak == Blask) swiatla.Add(new Swiatlo { Co = jak == Blask && !Rusza("obrot") ? "swiatlo" : "obrot", Gdzie = gdzie, Serce = o, Okres = 60 }); }
            else if (gdzie == pole && U.KulaTu > 0) { var kc = KulaCentralna.Poloz(warstwa, U.KulaTu, c, d); kc.Ustaw(katKuli, 0); if (KulaObraca || jak == Blask) swiatla.Add(new Swiatlo { Co = jak == Blask && !Rusza("obrot") ? "swiatlo" : "obrot", Gdzie = gdzie, Kula = kc, Okres = 60 }); } else Gladka();
            void Gladka() { var obrot = jak == Blask ? new RotateTransform(0, d / 2, d / 2) : null; var kula = Kolko(d, jak == Blask ? Kolo.KulaBlask() : Kolo.Kula(), obrot); if (jak == Blask) swiatla.Add(new Swiatlo { Gdzie = gdzie, E = kula, Kat = obrot, Okres = 60, Od = 1, Do = 1 }); }
            void S(uint barwa, double wielkosc, double okres, double faza) { var t = new TranslateTransform(); swiatla.Add(new Swiatlo { Gdzie = gdzie, E = Kolko(d * wielkosc, G((0, 255, barwa), (0.45, 120, barwa), (1, 0, barwa)), t), T = t, R = d * (0.49 - wielkosc / 2), Okres = okres, Faza = faza, Od = U.Jasny ? 0.2 : 0.16, Do = U.Jasny ? 0.38 : 0.32 }); }
            if (jak == Zorza) { S(U.Jasny ? 0x7FE8D0u : 0x4FE0C8u, 0.62, 26, 0.1); S(U.Jasny ? 0xFFB4DCu : 0xE07BD0u, 0.54, -34, 0.6); } if (jak > 0) RuszSwiatla(gdzie);
        }
        void RuszSwiatla(Canvas gdzie)
        {
            foreach (var s in swiatla) { if (s.Gdzie != gdzie || TloStoi && s.Wahanie > 0) continue; double t = czasS[s.Co], a = 2 * Math.PI * (t / s.Okres + s.Faza); if (s.Ogien != null) { s.Ogien.Ustaw(katKuli, t); continue; } if (s.Serce != null) { s.Serce.Ustaw(katKuli, U.PelnyObrot, U.RuchKuli == Blask ? 2 * Math.PI * czasS["swiatlo"] / s.Okres : 0); continue; } if (s.Kula != null) { s.Kula.Ustaw(katKuli, U.RuchKuli == Blask ? 2 * Math.PI * czasS["swiatlo"] / s.Okres : 0); continue; } if (s.Kat != null) { s.Kat.Angle = s.Wahanie > 0 ? s.Wahanie * Math.Sin(a) : a * 180 / Math.PI % 360; continue; }
                if (s.Skala != null) { double u = (t / s.Okres + s.Faza) % 1; s.Skala.ScaleX = s.Skala.ScaleY = 1 - (1 - s.R) * Math.Pow(u, 1.9); s.E.Opacity = s.Do * Math.Sin(Math.PI * u); continue; }
                if (s.T != null) { s.T.X = s.R * Math.Sin(a); s.T.Y = -s.R * Math.Cos(a); } s.E.Opacity = s.Od + (s.Do - s.Od) * (0.5 + 0.5 * Math.Sin(s.T == null ? a : a * 1.7)); }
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
