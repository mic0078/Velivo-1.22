using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace VelivoOrbit
{
    // ♥ okrąg centralny z obrazem właściciela: gipsowe serce z twarzą, dookoła kosmos (właściciel 2026-12-28: „to jest mój obraz”, „mogą być dwa warianty, wahadłowy jak teraz i 360 stopni”).
    // Prawdziwa bryła 3D: przód z wypukłością twarzy, bok i tył. WPF wysyła siatkę karcie w porcjach po 20 001 trójkątów, więc całość razem z połyskiem mieści się w jednej (160 promieni, 30 pierścieni). kule/8.siatka: obrys serca i wysokość gipsu w pierścieniach od środka do brzegu, 8p.jpg - przód, 8t.jpg - tył, 8s.png - wnętrze kuli, 8o.png - szkło
    sealed class SerceTwarz
    {
        internal const int Numer = 8; const double Skala = 1.548, Dol = 6 / 950.0, Przod = -9.7 / 950, Tyl = -42 / 950.0, Wychylenie = 20;
        static Model3DGroup bryla;
        readonly AxisAngleRotation3D kat = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0); readonly DirectionalLight swiatlo = new DirectionalLight(Color.FromRgb(158, 158, 158), Kierunek(0));

        internal SerceTwarz(Canvas gdzie, Point c, double d, bool podNapisy)
        {
            void P(FrameworkElement e) { e.Width = e.Height = d; e.IsHitTestVisible = false; Canvas.SetLeft(e, c.X - d / 2); Canvas.SetTop(e, c.Y - d / 2); gdzie.Children.Add(e); }
            P(new Image { Source = KulaCentralna.Obraz("8s.png") }); if (bryla == null) bryla = Bryla();
            var g = new Model3DGroup(); g.Children.Add(new AmbientLight(Color.FromRgb(112, 112, 112))); g.Children.Add(swiatlo); g.Children.Add(new Model3DGroup { Children = { bryla }, Transform = new RotateTransform3D(kat) });
            var v = new Viewport3D { ClipToBounds = false, Camera = new PerspectiveCamera(new Point3D(0, 0, 8), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 2 * Math.Atan(1 / 8.0) * 180 / Math.PI) }; v.Children.Add(new ModelVisual3D { Content = g }); P(v);
            P(new Image { Source = KulaCentralna.Obraz("8o.png") }); if (podNapisy) P(new Ellipse { Fill = Kolo.B(0x96100A22) });   // na planecie i w folderze w środku stoją napisy i przyciski, więc serce jest tam przygaszone
            double gr = Math.Max(4, d * 0.024); gdzie.Children.Add(new Obwodka(q => new EllipseGeometry(c, d / 2 - gr * 0.4 + q, d / 2 - gr * 0.4 + q), gr, 0.625, 0.12));   // ta sama kosmiczna obwódka co przy oknach, tylko na kuli z obrazem (właściciel 2026-12-28)
        }
        static Vector3D Kierunek(double a) => new Vector3D(-0.55 * Math.Cos(a + 1.2), -0.45, -0.8);
        // obrot: część całego obrotu, 0,5 = twarzą do przodu; światło wędruje osobno
        internal void Ustaw(double obrot, bool calyObrot, double katSwiatla) { kat.Angle = calyObrot ? (obrot - 0.5) * 360 : Wychylenie * Math.Sin(obrot * 8 * Math.PI); swiatlo.Direction = Kierunek(katSwiatla); }
        internal static void Zapomnij() => bryla = null;

        static Model3DGroup Bryla()
        {
            int n, m; double naj, srodek; double[] obrys; double[,] h;
            using (var r = new BinaryReader(Application.GetResourceStream(KulaCentralna.Adres("8.siatka")).Stream))
            {
                n = r.ReadUInt16(); m = r.ReadUInt16(); naj = r.ReadSingle(); srodek = r.ReadSingle(); obrys = new double[n]; h = new double[m, n];
                for (int i = 0; i < n; i++) obrys[i] = r.ReadUInt16() / 65535.0; for (int j = 0; j < m; j++) for (int i = 0; i < n; i++) h[j, i] = r.ReadUInt16() / 65535.0 * naj;
            }
            var p = new MeshGeometry3D(); var b = new MeshGeometry3D(); var t = new MeshGeometry3D(); Point3D W(double x, double y, double z) => new Point3D(x * Skala, (y - Dol) * Skala, z * Skala);
            p.Positions.Add(W(0, 0, srodek + Przod)); p.TextureCoordinates.Add(new Point(0.5, 0.5)); t.Positions.Add(W(0, 0, Tyl)); t.TextureCoordinates.Add(new Point(0.5, 0.5));
            for (int j = 0; j < m; j++) for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, x = Math.Sin(a) * obrys[i], y = Math.Cos(a) * obrys[i], q = (j + 1.0) / m; int k = (i + 1) % n; p.Positions.Add(W(x * q, y * q, h[j, i] + Przod)); p.TextureCoordinates.Add(new Point(0.5 + x * q, 0.5 - y * q));
                int Nr(int pierscien, int promien) => 1 + pierscien * n + promien; void T(MeshGeometry3D s, int a1, int a2, int a3) { s.TriangleIndices.Add(a1); s.TriangleIndices.Add(a2); s.TriangleIndices.Add(a3); }
                if (j == 0) T(p, 0, Nr(0, k), Nr(0, i)); else { T(p, Nr(j - 1, i), Nr(j, k), Nr(j, i)); T(p, Nr(j - 1, i), Nr(j - 1, k), Nr(j, k)); }
                if (j < m - 1) continue; t.Positions.Add(W(x, y, Tyl)); t.TextureCoordinates.Add(new Point(0.5 - x, 0.5 - y)); T(t, 0, 1 + i, 1 + k); b.Positions.Add(W(x, y, h[j, i] + Przod)); b.Positions.Add(W(x, y, Tyl)); T(b, 2 * i, 2 * k, 2 * k + 1); T(b, 2 * i, 2 * k + 1, 2 * i + 1);
            }
            // obrys idzie dookoła raz, a obrazy rozciągają się na cały prostokąt, więc granice są podane wprost
            Brush O(string plik) { var o = new ImageBrush(KulaCentralna.Obraz(plik)) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) }; RenderOptions.SetBitmapScalingMode(o, BitmapScalingMode.HighQuality); o.Freeze(); return o; }
            var przod = new MaterialGroup(); przod.Children.Add(new DiffuseMaterial(O("8p.jpg"))); przod.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(42, 42, 42)), 40));   // połysk lakieru idzie po gipsie razem z obrotem
            var c = new Model3DGroup(); c.Children.Add(new GeometryModel3D(p, przod)); c.Children.Add(new GeometryModel3D(b, new DiffuseMaterial(Kolo.B(0xFF241A22)))); c.Children.Add(new GeometryModel3D(t, new DiffuseMaterial(O("8t.jpg")))); c.Freeze(); return c;
        }
    }

    // łuk w kształcie litery U, równo z kulą: x to długość łuku od samego dołu, t liczone od środka paska na zewnątrz
    sealed class KsztaltU : KsztaltElipsy
    {
        internal KsztaltU(double x, double y, double r) : base(x, y, r, r) { }
        internal override Point P(double x, double t) { double a = x / A, r = A * (1 + t); return new Point(X + r * Math.Sin(a), Y + r * Math.Cos(a)); }
        internal override double Kat(double x, double t) => -x / A * 180 / Math.PI;
        internal override double Krok(double x, double t) => 1;
    }

    sealed partial class Okno
    {
        // odległość od środka kuli do najbliższej ikony albo jej napisu w dolnej części kręgu; napis ma najwyżej dwa wiersze
        static double WolneDoIkon(int n, double q, double ds, double io)
        {
            double naj = q, h = io + 2.8 * Math.Max(12, ds * 0.125) + 4; for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n - Math.PI / 2, x = Math.Abs(q * Math.Cos(a)), y = q * Math.Sin(a); if (Math.Sin(a) < 0.35) continue; void B(double pol, double gora) { double u = Math.Max(0, x - pol); naj = Math.Min(naj, Math.Sqrt(u * u + gora * gora)); } B(io / 2, y - h / 2); B(ds * 0.49, y - h / 2 + io); } return naj;
        }
        // kapsuła pod brodą twarzy, wygięta jak litera U (makieta zatwierdzona przez właściciela 2026-12-29): leży między twarzą a ikonami, a każda część działa osobno. Na małej kuli ikony stoją bliżej środka, więc łuk schodzi bliżej brody, a druga część ma sam znak z nazwą w dymku
        void KapsulaU(Canvas k, double d, double wolne, List<(string t, string znak, Action a)> l)
        {
            if (l.Count == 0) return; double pismo = Math.Max(12.5, Math.Min(16, d * 0.027)), gr = Math.Max(11.5, Math.Min(15, d * 0.025)), R = Math.Min(d * 0.24, wolne - gr - 3); var e = new KsztaltU(d / 2, d / 2, R); const double Kat = 150 * Math.PI / 180;
            var sz = l.Select(x => NapisLuku.Szer(x.t, pismo, true) + 26).ToList(); bool znak = l.Count > 1 && sz.Sum() > R * Kat; if (znak) sz[1] = 40; double cale = sz.Sum(), x0 = -cale / 2;
            foreach (var (g, o, y) in new[] { (9.0, 0.1, 5.0), (5.0, 0.2, 3.0), (2.0, 0.34, 2.0) }) { var c = new Path { Data = e.Pas(0, -cale / 2, cale / 2, gr / R), StrokeThickness = g, Opacity = o, IsHitTestVisible = false, RenderTransform = new TranslateTransform(0, y) }; c.SetResourceReference(Shape.FillProperty, "PigulkaCien"); c.SetResourceReference(Shape.StrokeProperty, "PigulkaCien"); k.Children.Add(c); }
            for (int i = 0; i < l.Count; i++) { bool sam = znak && i == 1; var (t, z, a) = l[i]; double x = x0 + sz[i] / 2; var b = GuzikLuku(k, e, sam ? "" : t, 0, x, sz[i], gr / R, pismo, false, a, null, null, i == 0, i == l.Count - 1); if (sam) { ObrazLuku(k, e, PanelWindows.Obraz(z, 0xFF5FE3C0), x, 0, pismo * 1.35); b.ToolTip = Listwa.Elipsa(t); ToolTipService.SetInitialShowDelay(b, 250); System.Windows.Automation.AutomationProperties.SetName(b, t); } x0 += sz[i]; }
            k.Children.Add(new Path { Data = e.Pas(-gr / R * 0.5, -cale / 2 + gr * 0.8, cale / 2 - gr * 0.8, gr / R * 0.2), Fill = Kolo.B(0x22FFFFFF), IsHitTestVisible = false });
        }
    }
}
