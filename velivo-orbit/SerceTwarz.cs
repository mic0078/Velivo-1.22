using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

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
}
