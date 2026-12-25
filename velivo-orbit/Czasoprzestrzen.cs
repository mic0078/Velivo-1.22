using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // 🕳 zagięcie czasoprzestrzeni (podgląd przyjęty przez właściciela 2026-12-24, potem uspokojone: „troszkę za szybko i za dużo naraz”): siatka skręca się i zapada ku wielkiej kuli jak przy czarnej dziurze, pierścienie spływają coraz szybciej, brzeg świeci zagiętym światłem.
    // Wszystko to gotowe obrazy na karcie graficznej - co klatkę zmienia się tylko obrót, skala i przezroczystość
    sealed partial class Okno
    {
        readonly Canvas dal = new Canvas { ClipToBounds = true, IsHitTestVisible = false };   // na całe okno, za kulami - także pod górnymi przyciskami i dolną listwą
        // to, co należy do planszy, rysuje się w głębi okna; w menu zostaje w menu
        Canvas WGlebi(Canvas gdzie, ref Point c) { if (gdzie != pole) return gdzie; if (dal.IsLoaded) c = pole.TranslatePoint(c, dal); return dal; }
        const double Zasieg = 2.15;   // skąd ruszają pierścienie, w promieniach kuli
        static DrawingImage siatkaObraz; static (double, double, double, bool) siatkaDla;

        static Color Barwa(uint k, double moc) => Color.FromArgb((byte)Math.Round(255 * Math.Max(0, Math.Min(1, moc))), (byte)(k >> 16), (byte)(k >> 8), (byte)k);
        static Brush Wokol(double r, params (double gdzie, uint barwa, double moc)[] p) { var b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(0, 0), GradientOrigin = new Point(0, 0), RadiusX = r, RadiusY = r }; foreach (var (g, k, m) in p) b.GradientStops.Add(new GradientStop(Barwa(k, m), g)); b.Freeze(); return b; }
        // rysunek o środku w (0,0) i połowach boków hx, hy; po położeniu na płótnie środek wypada dokładnie w c
        static Image Polozony(Canvas gdzie, Drawing d, Point c, double hx, double hy, Transform t, double ostrosc)
        {
            var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(-hx, -hy, 2 * hx, 2 * hy)))); g.Children.Add(d); g.ClipGeometry = new RectangleGeometry(new Rect(-hx, -hy, 2 * hx, 2 * hy)); g.Freeze(); var o = new DrawingImage(g); o.Freeze(); return Obrazek(gdzie, o, c, hx, hy, t, ostrosc);
        }
        static Image Obrazek(Canvas gdzie, ImageSource o, Point c, double hx, double hy, Transform t, double ostrosc)
        {
            var i = new Image { Source = o, Width = 2 * hx, Height = 2 * hy, Stretch = Stretch.Fill, IsHitTestVisible = false, RenderTransform = t }; if (t != null) i.CacheMode = new BitmapCache(ostrosc); Canvas.SetLeft(i, c.X - hx); Canvas.SetTop(i, c.Y - hy); Panel.SetZIndex(i, -2); gdzie.Children.Add(i); return i;
        }

        // siatka na cały ekran; nad menu nie ma po co jej rysować - tam zostają pierścienie i brzeg
        void Siatka(Canvas gdzie, Point c, double r)
        {
            var pl = WGlebi(gdzie, ref c); double W = pl.ActualWidth, H = pl.ActualHeight, hx = Math.Max(c.X, W - c.X) * 1.06 + H * 0.08, hy = Math.Max(c.Y, H - c.Y) * 1.06 + W * 0.08; var klucz = (r, hx, hy, U.Jasny);
            if (siatkaObraz == null || !siatkaDla.Equals(klucz))
            {
                uint k = U.Jasny ? 0x6A4FC8u : 0xB2BEFFu; double moc = U.Jasny ? 0.6 : 0.68, bok = r * 0.44, dal = 3 * r; var pi = new Pen(Wokol(dal, (0.33, k, 0.62 * moc), (0.57, k, 0.27 * moc), (1, k, 0.06 * moc)), 1.2); pi.Freeze();
                Point Zagnij(double x, double y) { double o = Math.Sqrt(x * x + y * y), e = Math.Max(0, o - r) / (r * 0.55), n = o < r * 1.02 ? Math.Min(o, r * 0.98) : o - r * 0.46 * Math.Exp(-Math.Pow(e, 1.15)), a = Math.Atan2(y, x) + 1.05 * Math.Exp(-e * 1.15); return new Point(n * Math.Cos(a), n * Math.Sin(a)); }
                var li = new StreamGeometry(); using (var g = li.Open())
                {
                    void Linia(double x0, double y0, double x1, double y1) { int ile = (int)Math.Ceiling((Math.Abs(x1 - x0) + Math.Abs(y1 - y0)) / (r * 0.07)); bool pisze = false; for (int i = 0; i <= ile; i++) { double x = x0 + (x1 - x0) * i / ile, y = y0 + (y1 - y0) * i / ile; if (x * x + y * y < r * r * 0.9) { pisze = false; continue; } var p = Zagnij(x, y); if (!pisze) { g.BeginFigure(p, false, false); pisze = true; } else g.LineTo(p, true, true); } }
                    int nx = (int)Math.Ceiling(hx / bok) + 1, ny = (int)Math.Ceiling(hy / bok) + 1; for (int i = -nx; i <= nx; i++) Linia((i + 0.5) * bok, -ny * bok, (i + 0.5) * bok, ny * bok); for (int i = -ny; i <= ny; i++) Linia(-nx * bok, (i + 0.5) * bok, nx * bok, (i + 0.5) * bok);
                }
                li.Freeze(); var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(-hx, -hy, 2 * hx, 2 * hy)))); d.Children.Add(new GeometryDrawing(null, pi, li)); d.ClipGeometry = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(-hx, -hy, 2 * hx, 2 * hy)), new EllipseGeometry(new Point(0, 0), r, r)); d.Freeze(); siatkaObraz = new DrawingImage(d); siatkaObraz.Freeze(); siatkaDla = klucz;
            }
            var kat = new RotateTransform(0, hx, hy); swiatla.Add(new Swiatlo { Gdzie = gdzie, E = Obrazek(pl, siatkaObraz, c, hx, hy, kat, 1), Kat = kat, Okres = 90, Wahanie = 2.5 });   // siatka się kołysze, a nie obraca - prostokąt nie pokazuje rogów
        }

        void Zagiecie(Canvas gdzie, Point c, double d)
        {
            double r = d / 2, z = r * Zasieg; bool ja = U.Jasny; if (gdzie == pole) Siatka(gdzie, c, r); var pl = WGlebi(gdzie, ref c);
            for (int i = 0; i < 3; i++)
            {
                var sk = new ScaleTransform(1, 1, z, z); var e = new Ellipse { Width = 2 * z, Height = 2 * z, Stroke = new SolidColorBrush(Barwa(ja ? 0x7A5FD6u : 0xA9B8FFu, 1)), StrokeThickness = 2, IsHitTestVisible = false, RenderTransform = sk, Opacity = 0, CacheMode = new BitmapCache(1) }; e.Stroke.Freeze(); Canvas.SetLeft(e, c.X - z); Canvas.SetTop(e, c.Y - z); Panel.SetZIndex(e, -2); pl.Children.Add(e);
                swiatla.Add(new Swiatlo { Gdzie = gdzie, E = e, Skala = sk, R = 1.02 / Zasieg, Okres = 48, Faza = i / 3.0, Do = 0.34 });
            }
            // światło gwiazd rozciągnięte w łuki
            {
                var los = new Random(11);

                double od = 1.09, po = 1.5; var gr = new DrawingGroup(); for (int i = 0; i < 9; i++) { double o = r * (od + (po - od) * los.NextDouble()), a = 2 * Math.PI * los.NextDouble(), l = 0.22 * (0.5 + 0.7 * los.NextDouble()); var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(new Point(o * Math.Cos(a), o * Math.Sin(a)), false, false); s.ArcTo(new Point(o * Math.Cos(a + l), o * Math.Sin(a + l)), new Size(o, o), 0, false, SweepDirection.Clockwise, true, false); } g.Freeze(); var pi = new Pen(new SolidColorBrush(Barwa(ja ? 0x4B3A9Au : 0xFFFFFFu, 0.18 + 0.32 * los.NextDouble())), 0.9 + los.NextDouble()) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; pi.Freeze(); gr.Children.Add(new GeometryDrawing(null, pi, g)); }
                double h = r * 1.75; var kat = new RotateTransform(0, h, h); swiatla.Add(new Swiatlo { Gdzie = gdzie, E = Polozony(pl, gr, c, h, h, kat, 1), Kat = kat, Okres = 260 });
            }
            var lu = new GeometryDrawing(Wokol(r * 1.22, (0.79, 0xBEB4FF, 0), (0.795, ja ? 0x9C84F0u : 0xBEB4FFu, 0.6), (0.86, ja ? 0x9C84F0u : 0xA096FFu, 0.22), (1, 0xA096FF, 0)), null, new EllipseGeometry(new Point(0, 0), r * 1.22, r * 1.22)); Polozony(pl, lu, c, r * 1.24, r * 1.24, null, 1);
            // brzeg: złoto przechodzi w róż i gaśnie w fiolecie; obiega kulę
            var br = new DrawingGroup(); var ko = new LinearGradientBrush { StartPoint = new Point(0.5, 1), EndPoint = new Point(0.5, 0) }; foreach (var (g, k, m) in new[] { (0.0, ja ? 0xE59A1Cu : 0xFFD36Bu, 0.95), (0.35, ja ? 0xE0628Au : 0xFF9BBEu, 0.6), (0.75, 0xA99BFFu, 0.14), (1.0, 0xA99BFFu, 0.1) }) ko.GradientStops.Add(new GradientStop(Barwa(k, m), g)); ko.Freeze();
            foreach (var (sz, m) in new[] { (r * 0.058, 0.16), (r * 0.029, 0.32), (Math.Max(1.6, r * 0.01), 1.0) }) { var p = new Pen(ko, sz); p.Freeze(); var dg = new DrawingGroup { Opacity = m }; dg.Children.Add(new GeometryDrawing(null, p, new EllipseGeometry(new Point(0, 0), r * 1.03, r * 1.03))); br.Children.Add(dg); }
            { double h = r * 1.1; var kat = new RotateTransform(0, h, h); var e = Polozony(pl, br, c, h, h, kat, 1); Panel.SetZIndex(e, 0); swiatla.Add(new Swiatlo { Gdzie = gdzie, E = e, Kat = kat, Okres = 75 }); }
        }
    }
}
