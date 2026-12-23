using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // 🌌 tło do wyboru (właściciel 2026-12-23: „tapety Drogi Mlecznej i tym podobne”). Obrazy własne, wyliczone od zera (dokumentacja/tla-orbit.py).
    // W pamięci jest tylko wybrane, w szerokości ekranu. Jasny wygląd kładzie na obraz jasną mgłę, żeby ciemne napisy były czytelne
    static class TloKosmosu
    {
        internal static readonly string[] Nazwy = { "Barwy Velivo", "Droga Mleczna", "Mgławica", "Spokojne gwiazdy", "Galaktyka", "Zorza nad planetą" };
        internal static int Wybrane;
        static BitmapImage Obraz(int i, int szer) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/VelivoOrbit;component/tla/" + i + ".jpg"); b.DecodePixelWidth = szer; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        static Brush gotowy; static (int, bool) dla;
        // wyrównane do dołu: pasek pod programem pokazuje ten sam fragment co dół Orbita
        internal static Brush Pedzel()
        {
            if (gotowy != null && dla == (Wybrane, Kolo.Jasny)) return gotowy; var o = Obraz(Wybrane, (int)Math.Min(1920, SystemParameters.PrimaryScreenWidth * 1.5)); TileBrush p;
            if (!Kolo.Jasny) p = new ImageBrush(o); else { var r = new Rect(0, 0, 1920, 1080); var g = new DrawingGroup(); g.Children.Add(new ImageDrawing(o, r)); g.Children.Add(new GeometryDrawing(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xD0, 0xDD, 0xEA, 0xFB), 0), new GradientStop(Color.FromArgb(0xD0, 0xEC, 0xE2, 0xFA), 0.6), new GradientStop(Color.FromArgb(0xD0, 0xDC, 0xF3, 0xE8), 1) }, new Point(0, 0), new Point(1, 1)), null, new RectangleGeometry(r))); p = new DrawingBrush(g); }
            p.Stretch = Stretch.UniformToFill; p.AlignmentY = AlignmentY.Bottom; p.Freeze(); dla = (Wybrane, Kolo.Jasny); return gotowy = p;
        }
        static readonly ImageSource[] _male = new ImageSource[6];
        internal static ImageSource Miniatura(int i)
        {
            if (_male[i] != null) return _male[i]; Brush p; if (i == 0) p = Velivo.VelivoTlo.Tlo(); else { p = new ImageBrush(Obraz(i, 420)) { Stretch = Stretch.UniformToFill }; p.Freeze(); }
            var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 200, 200)))); var pen = new Pen(Kolo.B(0xFFB5A6FF), 6); pen.Freeze(); g.Children.Add(new GeometryDrawing(p, pen, new EllipseGeometry(new Point(100, 100), 88, 88))); var d = new DrawingImage(g); d.Freeze(); return _male[i] = d;
        }
    }
}
