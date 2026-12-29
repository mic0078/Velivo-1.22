using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🛰 zwijany program zmniejsza się i leci łukiem na swoje miejsce na orbicie, a kliknięty wraca tą samą drogą (właściciel 2026-12-27: „nie potrzebna jest animacja tunelu, kiedy minimalizuję program”).
    // Gdy orbity nie widać (pod spodem jest inny program), wlatuje do swojego kółka w Sterach, w osobnym okienku nad programem. Leci sam obraz, więc nic cudzego się nie rusza; klatki tylko przez pół sekundy lotu; bez karty graficznej program jest od razu na miejscu
    sealed partial class Okno
    {
        const double LotTam = 0.56, LotNazad = 0.42; const int ObrazowLotu = 8;
        readonly Canvas lotPl = new Canvas { IsHitTestVisible = false }; readonly Dictionary<IntPtr, ImageSource> obrazyLotu = new Dictionary<IntPtr, ImageSource>(); IntPtr lotH; LotOkna lot; bool bezTunelu;
        bool MozeLeciec => Tunel.Karta() && przestrzen != null && PresentationSource.FromVisual(lotPl) != null;

        sealed class LotOkna
        {
            internal readonly Rectangle R = new Rectangle { StrokeThickness = 3 }; internal readonly Ellipse[] Slad = new Ellipse[7]; internal readonly System.Diagnostics.Stopwatch Zegar = System.Diagnostics.Stopwatch.StartNew(); internal Rect Od, Do; internal double Start = -1, Trwa; internal bool Nazad; internal string Dom; internal OknoLotu Nad; internal Action Koniec; internal readonly List<(Point p, double r)> Droga = new List<(Point, double)>();
            internal Rect Teraz; internal bool Ruszyl;
            internal void Ustaw(Rect r, double kolo) { Teraz = r; R.Width = Math.Max(1, r.Width); R.Height = Math.Max(1, r.Height); R.RadiusX = R.RadiusY = 22 + (Math.Min(r.Width, r.Height) / 2 - 22) * kolo; if (Nad != null) { Nad.Postaw(r); return; } Canvas.SetLeft(R, r.X); Canvas.SetTop(R, r.Y); }
        }
        static double Miekko(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
        // środek łuku leży niżej niż obie strony drogi, jak tor satelity
        internal static Rect NaLuku(Rect a, Rect b, double e, double dol)
        {
            Point A = new Point(a.X + a.Width / 2, a.Y + a.Height / 2), B = new Point(b.X + b.Width / 2, b.Y + b.Height / 2), C = new Point((A.X + B.X) / 2, Math.Min(dol, Math.Max(A.Y, B.Y) + Math.Abs(A.X - B.X) * 0.5)); double u = 1 - e, x = u * u * A.X + 2 * e * u * C.X + e * e * B.X, y = u * u * A.Y + 2 * e * u * C.Y + e * e * B.Y, w = a.Width + (b.Width - a.Width) * e, h = a.Height + (b.Height - a.Height) * e; return new Rect(x - w / 2, y - h / 2, w, h);
        }
        Rect NaPlotnie(Przestrzen.Prostokat r) => new Rect(lotPl.PointFromScreen(new Point(r.L, r.T)), lotPl.PointFromScreen(new Point(r.R, r.B)));
        Kolo CelLotu(IntPtr h) { var l = pole.Children.OfType<Kolo>().Where(k => k.Klucz?.StartsWith(ZnakZ, StringComparison.Ordinal) == true).ToList(); return l.FirstOrDefault(k => k.H == h) ?? stacja ?? l.FirstOrDefault(k => k.Klucz == ZnakZ + "+"); }
        // zamknięty program wraca tam, skąd się go otwiera (właściciel 2026-12-27): do swojej ikony w Kosmosie albo w Sterach, a gdy jej nie widać - do swojej planety; gdy nie ma ani jednego, niknie w środku. null = Kosmos jeszcze się układa
        Rect? DomLotu(string prog, double t)
        {
            if (!WidacKosmos && lot.Nad == null) return null; if (WidacKosmos && pole.Children.OfType<Kolo>().FirstOrDefault(k => k.R != null && ToSamo(k.R, prog)) is Kolo w1) return KoloNaPlotnie(w1);
            if ((WidacKosmos ? dolny.KoloCzekajace(prog) : listwa?.KoloCzekajace(prog)) is Kolo s) return KoloSterow(s); if (t < 0.25) return null;
            if (WidacKosmos && RzeczProgramu(prog) is Rzecz r && pole.Children.OfType<Kolo>().FirstOrDefault(k => k.Miejsce != null && k.Miejsce == U.Miejsce(r)) is Kolo p) return KoloNaPlotnie(p); var c = WidacKosmos ? pole.TranslatePoint(Srodek(), lotPl) : new Point(lotPl.ActualWidth / 2, lotPl.ActualHeight - 31); return new Rect(c.X - 12, c.Y - 12, 24, 24);
        }
        // gdzie program naprawdę ląduje: satelita, Stacja, a gdy orbity nie widać albo zabrakło miejsca - kółko w Sterach. null = jeszcze nie wiadomo
        Rect? MiejsceLotu(IntPtr h, double t)
        {
            // zwinięty już ma swoje miejsce policzone, a na orbicie go nie ma: na połowie ekranu brakuje na nie miejsca. Od razu do Sterów, bez czekania (właściciel 2026-12-29: „minimalizowanie przycina się”)
            bool bezOrbity = policzone.Contains(h); if (WidacKosmos) { if (CelLotu(h) is Kolo k) return KoloNaPlotnie(k); if (t < 1.4 && w.T == Typ.Srodek && !bezOrbity) return null; } var s = WidacKosmos ? dolny.KoloProgramu(h) : listwa?.KoloProgramu(h); if (s != null) return KoloSterow(s); if (t < (bezOrbity || !WidacKosmos ? 0.3 : 1.4)) return null; return new Rect(lotPl.ActualWidth / 2 - 23, lotPl.ActualHeight - 54, 46, 46);
        }
        Rect KoloSterow(Kolo k) => new Rect(lotPl.PointFromScreen(k.PointToScreen(new Point())), lotPl.PointFromScreen(k.PointToScreen(new Point(k.D, k.D))));
        Rect KoloNaPlotnie(Kolo k) { var c = pole.TranslatePoint(k.Srodek, lotPl); return new Rect(c.X - k.D / 2, c.Y - k.D / 2, k.D, k.D); }

        void Wystartuj(IntPtr h, Rect od, bool nazad, bool nad = false, Rect cel = default(Rect))
        {
            KoniecLotu(); lotH = h; var x = lot = new LotOkna { Od = od, Nazad = nazad, Trwa = nazad ? LotNazad : LotTam }; obrazyLotu.TryGetValue(h, out var o); if (o == null) pamiecOkien.TryGetValue(h, out o);
            if (nad) x.Nad = new OknoLotu(this, x.R, new Size(Math.Max(od.Width, cel.Width), Math.Max(od.Height, cel.Height)), lotPl); x.R.Fill = o != null ? (Brush)new ImageBrush(o) { Stretch = Stretch.UniformToFill } : Kolo.TloDymka; x.R.Stroke = Kolo.Mieta; var s = new RadialGradientBrush(Color.FromArgb(46, 95, 227, 192), Color.FromArgb(0, 95, 227, 192)); s.Freeze(); for (int i = 0; i < x.Slad.Length; i++) { x.Slad[i] = new Ellipse { Fill = s, Visibility = Visibility.Collapsed }; if (!nad) lotPl.Children.Add(x.Slad[i]); } if (!nad) lotPl.Children.Add(x.R); x.Ustaw(od, nazad ? 1 : 0); x.Nad?.Show(); CompositionTarget.Rendering += Lec;
        }
        void KoniecLotu() { if (lot == null) return; CompositionTarget.Rendering -= Lec; lotPl.Children.Clear(); var h = lotH; bool zniknal = lot.Dom != null; lot.Nad?.Close(); lot = null; lotH = IntPtr.Zero; if (!zniknal && CelLotu(h) is Kolo k) k.Opacity = 1; }
        void Lec(object s, EventArgs e)
        {
            try
            {
                var x = lot; if (x == null) return; if (!x.Ruszyl) { x.Ruszyl = true; x.Zegar.Restart(); } double t = x.Zegar.Elapsed.TotalSeconds; if (x.Dom != null && x.Nad == null && !WidacKosmos && t > 0.3) { KoniecLotu(); return; } var cel = x.Nazad ? x.Do : x.Dom != null ? DomLotu(x.Dom, t) : MiejsceLotu(lotH, t); if (!x.Nazad && x.Dom == null && CelLotu(lotH) is Kolo k && k.H == lotH) k.Opacity = 0;
                if (x.Start < 0)
                {
                    // zanim Windows zwinie okno i satelita dostanie miejsce, obraz już się odrywa - nic nie stoi w miejscu
                    if (cel == null) { double m = 1 - 0.07 * (1 - Math.Exp(-t * 5)); var o = x.Od; x.Ustaw(new Rect(o.X + o.Width * (1 - m) / 2, o.Y + o.Height * (1 - m) / 2, o.Width * m, o.Height * m), 0); return; }
                    x.Od = x.Teraz; x.Start = t; if (!x.Nazad && x.Dom == null && klikZwin != 0) { int ms = unchecked(Environment.TickCount - klikZwin); klikZwin = 0; if (ms > 350 && ms < 20000) Dziennik.Uwaga("wolne zwijanie: " + Win.Plik(Win.Program(lotH)) + ", lot ruszył " + ms + " ms po kliknięciu, z tego na cel czekał " + (int)(t * 1000) + " ms"); }
                }
                if (cel != null) x.Do = cel.Value; double p = Math.Min(1, (t - x.Start) / x.Trwa), f = x.Nazad ? Miekko(p) : (1 - Math.Cos(Math.PI * p)) / 2; var r = NaLuku(x.Od, x.Do, x.Nazad ? 1 - Miekko(1 - p) : f, lotPl.ActualHeight - (x.Nad != null ? 160 : 120)); x.Ustaw(r, Math.Pow(x.Nazad ? 1 - f : f, 1.6));
                x.Droga.Insert(0, (new Point(r.X + r.Width / 2, r.Y + r.Height / 2), Math.Max(12, Math.Min(r.Width, r.Height) * 0.5))); for (int i = 0; i < x.Slad.Length; i++) { int n = 1 + i; var z = x.Slad[i]; if (n >= x.Droga.Count || p >= 1) { z.Visibility = Visibility.Collapsed; continue; } var (q, pr) = x.Droga[n]; z.Visibility = Visibility.Visible; z.Opacity = Math.Sin(Math.PI * p) * (1 - i / 8.0); z.Width = z.Height = 2 * pr; Canvas.SetLeft(z, q.X - pr); Canvas.SetTop(z, q.Y - pr); }
                if (p < 1) return; if (x.Koniec != null) { CompositionTarget.Rendering -= Lec; x.Koniec(); return; } var c = x.Do; bool wKosmosie = x.Nad == null; KoniecLotu(); if (wKosmosie) Fala1(c);
            }
            catch (Exception ex) { Dziennik.Blad(ex, "lot okna"); KoniecLotu(); }
        }
        // pierścień w chwili, gdy satelita staje na miejscu
        void Fala1(Rect c)
        {
            var s = new ScaleTransform(1, 1); var e = new Ellipse { Width = c.Width, Height = c.Height, Stroke = Kolo.Mieta, StrokeThickness = 3, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = s }; Canvas.SetLeft(e, c.X); Canvas.SetTop(e, c.Y); lotPl.Children.Add(e); var t = TimeSpan.FromMilliseconds(520);
            var a = new System.Windows.Media.Animation.DoubleAnimation(1.8, t); s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a); var o = new System.Windows.Media.Animation.DoubleAnimation(0.8, 0, t); o.Completed += (q, z) => lotPl.Children.Remove(e); e.BeginAnimation(OpacityProperty, o);
        }
        // obraz do lotu: mniejszy, bo i tak się zmniejsza; tylko dla kilku ostatnich okien. Liczone w tle, więc bez WriteableBitmap i RenderTargetBitmap: te zakładają w swoim wątku ukryte okno, którego nikt tam nie obsługuje, a Windows pyta wszystkie okna i czeka
        // (właściciel 2026-12-27: „jakby inna aplikacja blokowała wczytywanie drugiej”)
        static ImageSource DoLotu(BitmapSource b)
        {
            if (b == null || b.PixelWidth <= 960) return b; double s = 960.0 / b.PixelWidth; var t = new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(s, s)), PixelFormats.Bgr32, null, 0); int w = t.PixelWidth, h = t.PixelHeight; var p = new int[w * h]; t.CopyPixels(p, w * 4, 0);
            var m = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, w * 4); m.Freeze(); return m;
        }
        void ZapamietajLot(IntPtr h, ImageSource o) { if (o == null) return; foreach (var x in obrazyLotu.Keys.Where(q => !Win.Istnieje(q)).ToList()) obrazyLotu.Remove(x); obrazyLotu.Remove(h); if (obrazyLotu.Count >= ObrazowLotu) obrazyLotu.Remove(obrazyLotu.Keys.First()); obrazyLotu[h] = o; }

        // kliknięty satelita: ta sama droga z powrotem, a na jej końcu prawdziwe okno
        void ZOrbity(Kolo k, IntPtr h)
        {
            if (!MozeLeciec || !WidacKosmos || lot != null || k.Parent != pole || (przestrzen?.Zwykle(h) ?? true)) { IdzDo(h); return; } var cel = NaPlotnie(przestrzen.Pole(h)); var od = KoloNaPlotnie(k); PodpisZ(null); SchowajPrzyOknie(null); k.Opacity = 0;
            Wracaj(h, od, cel, false);
        }
        void Wracaj(IntPtr h, Rect od, Rect cel, bool nad)
        {
            Wystartuj(h, od, true, nad, cel); var x = lot; x.Do = cel; x.Start = 0; x.Koniec = () => { IdzDo(h); int n = 0; var z = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(40) }; z.Tick += Dziennik.Pewnie(() => { if (lot != x) { z.Stop(); return; } if ((przestrzen?.Biezacy ?? IntPtr.Zero) == h && !Win.Zwiniete(h) && ++n > 2 || ++n > 25) { z.Stop(); KoniecLotu(); } }); z.Start(); };
        }
        // to samo z kółka w Sterach; program, który nie jest zwinięty, po prostu wychodzi na wierzch
        internal void ZeSterow(IntPtr h, Kolo k)
        {
            if (!Win.Zwiniete(h) || !MozeLeciec || lot != null || !Pulpit.Tutaj(h) || (przestrzen?.Zwykle(h) ?? true)) { IdzDo(h); return; } Wracaj(h, KoloSterow(k), NaPlotnie(przestrzen.Pole(h)), !WidacKosmos);
        }
        // program zwinięty własnym przyciskiem: okna już nie ma, zostaje jego ostatni obraz
        void ZwinalSie(IntPtr h, bool nad = false) { if (MozeLeciec && lotH != h && (obrazyLotu.ContainsKey(h) || pamiecOkien.ContainsKey(h))) Wystartuj(h, NaPlotnie(przestrzen.Pole(h)), false, nad); }
        // Windows po zwinięciu sam wyciąga to, co było pod spodem: Kosmos - okno leci na orbitę, inny program - do Sterów
        IntPtr przedtem; string przedtemProg = ""; Przestrzen.Prostokat przedtemPole;
        void PoZmianieProgramu(IntPtr b)
        {
            var p = przedtem; var prog = przedtemProg; if (p != IntPtr.Zero && b != p) { if (Win.Zwiniete(p)) ZwinalSie(p, b != IntPtr.Zero); else if (!Win.Istnieje(p) && (b == IntPtr.Zero || !Win.Program(b).Equals(prog, StringComparison.OrdinalIgnoreCase))) Zniknal(p, b != IntPtr.Zero); }
            var t = przestrzen?.Teraz ?? IntPtr.Zero; if (t == przedtem) return; przedtem = t; przedtemProg = t == IntPtr.Zero ? "" : Win.Program(t); PamietajPole();
        }
        // po zamknięciu okna nie ma już kogo zapytać, gdzie stało
        void PamietajPole() { var t = przestrzen?.Teraz ?? IntPtr.Zero; if (t != IntPtr.Zero && t == przedtem && Win.Widoczne(t)) przedtemPole = przestrzen.Pole(t); }
        // program zamknięty albo schowany przez siebie (np. koło zegara): zostaje jego ostatni obraz, a tunelu nie ma. Nad innym programem leci tylko wtedy, gdy ma dokąd: do swojego kółka w Sterach
        void Zniknal(IntPtr h, bool nad)
        {
            if (h != przedtem || przedtemPole.W < 1 || !MozeLeciec || lotH == h || Tunel.Leci || !obrazyLotu.ContainsKey(h) && !pamiecOkien.ContainsKey(h) || nad && !ZostajeWSterach(przedtemProg)) return; Wystartuj(h, NaPlotnie(przedtemPole), false, nad); lot.Dom = przedtemProg;
        }
        bool ZostajeWSterach(string prog) => NaListwie().Any(r => ToSamo(r, prog));
        // nasz przycisk „Zamknij”: najpierw ostry obraz okna do lotu, potem prośba o zamknięcie; program może jeszcze zapytać o zapis i zostać
        internal void ZamknijOkno(IntPtr h)
        {
            if (!MozeLeciec || h != przestrzen.Teraz || !Win.Widoczne(h)) { Win.Zamknij(new[] { h }); return; } PamietajPole(); var r = przestrzen.Pole(h);
            ThreadPool.QueueUserWorkItem(_ => { ImageSource o = null; try { o = DoLotu(Zlap(h, r)); } catch (Exception ex) { Dziennik.Blad(ex, "obraz okna"); } Dispatcher.BeginInvoke(new Action(() => { ZapamietajLot(h, o); Win.Zamknij(new[] { h }); })); });
        }
    }

    // przezroczyste okienko wielkości lecącego okna: jedzie nad programami, nie zabiera klawiatury ani myszy
    sealed class OknoLotu : Window
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);
        readonly Visual uklad; IntPtr ja; Rect teraz;
        internal OknoLotu(Okno o, Rectangle r, Size s, Visual uklad)
        {
            this.uklad = uklad; Title = "Velivo Orbit – lot"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; IsHitTestVisible = false; Width = s.Width + 8; Height = s.Height + 8; r.HorizontalAlignment = HorizontalAlignment.Center; r.VerticalAlignment = VerticalAlignment.Center; Content = new Grid { Children = { r } };
            SourceInitialized += (q, e) => { ja = new System.Windows.Interop.WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80 | 0x20); Postaw(teraz); };   // bez klawiatury, bez Alt+Tab, mysz przechodzi na wylot
        }
        internal void Postaw(Rect r) { teraz = r; if (ja == IntPtr.Zero) return; var p = uklad.PointToScreen(new Point(r.X + r.Width / 2 - Width / 2, r.Y + r.Height / 2 - Height / 2)); SetWindowPos(ja, new IntPtr(-1), (int)Math.Round(p.X), (int)Math.Round(p.Y), 0, 0, 0x1 | 0x10); }
    }
}
