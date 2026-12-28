using System;
using System.Windows;
using System.Windows.Media;

namespace VelivoOrbit
{
    // 🌌 kosmiczna obwódka okien (właściciel 2026-12-28: „zrób piękną obwódkę jak z kosmosu”): wypukły szklany pierścień jak w 3D, w nim mgławica i drobne gwiazdy, a w dwóch miejscach rozbłysk. Rysuje się raz i stoi, więc niczego nie obciąża
    sealed class Obwodka : FrameworkElement
    {
        readonly DrawingGroup rys = new DrawingGroup();
        static Color C(uint k) => Color.FromArgb((byte)(k >> 24), (byte)(k >> 16), (byte)(k >> 8), (byte)k);
        static Brush Skos(double x1, double y1, double x2, double y2, params (double p, uint k)[] l) { var g = new LinearGradientBrush { StartPoint = new Point(x1, y1), EndPoint = new Point(x2, y2) }; foreach (var (p, k) in l) g.GradientStops.Add(new GradientStop(C(k), p)); g.Freeze(); return g; }
        // ksztalt(d): brzeg okna odsunięty o d na zewnątrz; blyski: gdzie na obwodzie (0-1) świecą dwie gwiazdy
        internal Obwodka(Func<double, Geometry> ksztalt, double grubosc, params double[] blyski)
        {
            IsHitTestVisible = false; bool ja = Kolo.Jasny; double g = grubosc; using (var d = rys.Open())
            {
                void Linia(double na, double gr, Brush b) => d.DrawGeometry(null, new Pen(b, gr), ksztalt(na));
                // poświata mgławicy dookoła
                for (int n = 1; n <= 9; n++) Linia(g * 0.12 * n, g * 0.36 * n, Kolo.B((ja ? 0x0Du : 0x0Au) << 24 | (n % 2 == 0 ? 0x6FA8FFu : 0x7C62F0u)));
                Linia(g * 0.12, g * 1.25, Kolo.B(ja ? 0xFF8D84B8 : 0xFF05060F));
                // mgławica: srebro i błękit po stronie światła, dalej fiolet, granat, purpura i turkus
                Linia(0, g, Skos(0.06, 0, 0.94, 1, ja ? new[] { (0, 0xFFFFFFFFu), (0.14, 0xFFBFD0FFu), (0.3, 0xFFA193F0u), (0.46, 0xFF8C80C8u), (0.6, 0xFFB08AD6u), (0.74, 0xFFB79AE8u), (0.87, 0xFF7CCFDCu), (1, 0xFFFFFFFFu) } : new[] { (0, 0xFFF2F6FFu), (0.12, 0xFF9DB9FFu), (0.28, 0xFF5A4BC4u), (0.42, 0xFF241E52u), (0.55, 0xFF1A1740u), (0.68, 0xFF6B3591u), (0.8, 0xFF3A55B8u), (0.9, 0xFF45B9C4u), (1, 0xFFEAF6FFu) }));
                // cień, który pierścień rzuca na szkło okna
                foreach (var (na, k) in new[] { (0.62, 0x70u), (0.85, 0x48u), (1.15, 0x2Cu), (1.55, 0x16u) }) Linia(-g * na, g * 0.34, Kolo.B((ja ? k / 2 : k) << 24 | (ja ? 0x4A3F80u : 0x03040Cu)));
                // wypukłość: przekrój to rurka, światło pada z góry z lewej. Każdy cienki pas ma jasność z kąta swojej powierzchni: u góry świeci zewnętrzny brzeg, na dole wewnętrzny
                const int Pasy = 13; for (int n = 0; n < Pasy; n++)
                {
                    double u = -1 + 2 * (n + 0.5) / Pasy, przod = Math.Sqrt(1 - u * u); var l = new (double, uint)[7]; for (int s = 0; s < 7; s++) { double jasno = 0.66 * u * (1 - s / 3.0) + 0.72 * przod, blask = Math.Pow(Math.Max(0, jasno), 9), v = jasno - 0.5; l[s] = (s / 6.0, v < 0 ? (uint)Math.Min(225, -v * (ja ? 130 : 235)) << 24 | (ja ? 0x3A2F70u : 0x02030Au) : (uint)Math.Min(245, v * 190 + blask * 190) << 24 | 0xF6F9FFu); }
                    Linia(u * g / 2, g / Pasy * 1.35, Skos(0.08, 0, 0.92, 1, l));
                }
                // gwiazdy leżą w samej obwódce, zawsze w tych samych miejscach
                var droga = ksztalt(0).GetFlattenedPathGeometry(0.4, ToleranceType.Absolute); var los = new Random(7); var bo = droga.Bounds; int ile = (int)Math.Min(150, (bo.Width + bo.Height) / 20);
                for (int i = 0; i < ile; i++) { droga.GetPointAtFractionLength((i + los.NextDouble() * 0.9) / ile, out var p, out var kier); var st = (Vector)kier; st.Normalize(); double bok = (los.NextDouble() - 0.5) * g * 0.7, m = los.NextDouble(), r = 0.45 + m * m * m * g * 0.14; uint barwa = los.Next(5) == 0 ? 0xBFE9FFu : los.Next(4) == 0 ? 0xFFE9C9u : 0xFFFFFFu; d.DrawEllipse(Kolo.B((uint)(110 + 145 * m) << 24 | barwa), null, new Point(p.X - st.Y * bok, p.Y + st.X * bok), r, r); }
                for (int i = 0; i < blyski.Length; i++) { droga.GetPointAtFractionLength(blyski[i], out var p, out _); Blysk(d, p, g * (i == 0 ? 3.4 : 2.3), i == 0 ? 0xFFFFFFu : 0x9FF5E4u, ja); }
            }
            rys.Freeze();
        }
        static void Blysk(DrawingContext d, Point p, double r, uint barwa, bool ja)
        {
            var po = new RadialGradientBrush(); foreach (var (gdzie, moc) in new[] { (0.0, 0xE6u), (0.16, 0x80u), (0.45, 0x22u), (1.0, 0u) }) po.GradientStops.Add(new GradientStop(C((ja ? moc * 3 / 4 : moc) << 24 | barwa), gdzie)); po.Freeze(); d.DrawEllipse(po, null, p, r, r);
            foreach (var (dl, kat) in new[] { (r * 1.25, 0.0), (r * 0.95, 90.0), (r * 0.45, 45.0), (r * 0.45, 135.0) }) { d.PushTransform(new RotateTransform(kat, p.X, p.Y)); var g = new StreamGeometry(); using (var c = g.Open()) { double s = Math.Max(0.7, r * 0.035); c.BeginFigure(new Point(p.X - dl, p.Y), true, true); c.QuadraticBezierTo(new Point(p.X - s, p.Y - s * 0.4), new Point(p.X, p.Y - s), false, false); c.QuadraticBezierTo(new Point(p.X + s, p.Y - s * 0.4), new Point(p.X + dl, p.Y), false, false); c.QuadraticBezierTo(new Point(p.X + s, p.Y + s * 0.4), new Point(p.X, p.Y + s), false, false); c.QuadraticBezierTo(new Point(p.X - s, p.Y + s * 0.4), new Point(p.X - dl, p.Y), false, false); } g.Freeze(); d.DrawGeometry(Kolo.B(0xE6000000u | barwa), null, g); d.Pop(); }
            d.DrawEllipse(Brushes.White, null, p, r * 0.07, r * 0.07);
        }
        protected override void OnRender(DrawingContext d) => d.DrawDrawing(rys);
    }
}
