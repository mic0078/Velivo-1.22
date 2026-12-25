using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace VelivoOrbit
{
    // ✍ nazwa planety wygięta po łuku pod kulą (wybór właściciela 2026-12-25 z czterech propozycji): mała, innym pismem niż reszta Orbita (Audiowide, licencja OFL). Litery to gotowe kształty, układane raz
    sealed class NazwaPlanety : FrameworkElement
    {
        static readonly Typeface pismo = new Typeface(new FontFamily(new Uri("pack://application:,,,/VelivoOrbit;component/"), "./czcionka/#Audiowide"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        internal const double Wysokosc = 0.15;   // ile miejsca zajmuje pod kulą, w częściach jej średnicy
        readonly Geometry litery; readonly double gr;
        // środek kuli jest w punkcie (0,0) elementu
        internal NazwaPlanety(string t, double d)
        {
            IsHitTestVisible = false; double w = Math.Max(10.5, d * 0.081), odst = w * 0.15, r = d / 2 + d * 0.058 + w * 0.74; gr = Math.Max(2.4, w * 0.24); var f = t.Select(z => new FormattedText(z.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, pismo, w, Brushes.White, 1.0)).ToArray(); double cale = f.Sum(x => x.WidthIncludingTrailingWhitespace) + odst * (t.Length - 1), od = -cale / 2; var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var x in f)
            {
                double s = x.WidthIncludingTrailingWhitespace, kat = -(od + s / 2) / r; var l = x.BuildGeometry(new Point(-s / 2, -x.Baseline)); od += s + odst; if (l.IsEmpty()) continue; l = l.Clone(); var m = Matrix.Identity; m.Translate(0, r); m.Rotate(kat * 180 / Math.PI); l.Transform = new MatrixTransform(m); g.Children.Add(l);
            }
            g.Freeze(); litery = g;
        }
        protected override void OnRender(DrawingContext d) { bool ja = Kolo.Jasny; d.DrawGeometry(null, new Pen(Kolo.B(ja ? 0xD9FFFFFFu : 0xCC0A0B1Du), gr) { LineJoin = PenLineJoin.Round }, litery); d.DrawGeometry(Kolo.B(ja ? 0xFF3B3380u : 0xFFDCD6FFu), null, litery); }
    }
}
