using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // ☀ okrąg centralny jako żywa gwiazda (właściciel 2026-12-25: „dokładnie coś takiego, ale musi być w dobrej jakości i animowane jak na filmie”). Dwie warstwy liczy karta graficzna: powierzchnię z płynącymi żyłkami (kule/slonce.ps) i płomienie wokół (kule/korona.ps); procesor podaje im w każdej klatce tylko kilka liczb.
    // Ruch bez końca z dwóch fal: jedna gaśnie, gdy druga jest najsilniejsza, a zgaszona zaczyna w innym miejscu wzoru, więc ogień się nie powtarza. Obrót idzie jak u innych kul; ogień płonie zawsze, gdy animacje są włączone
    sealed class Gwiazda
    {
        internal const int Numer = 7; const double Korona = 1.36;   // płomienie sięgają tyle razy dalej niż brzeg kuli
        static PixelShader gwiazda, plomienie; static Brush tlo, ogien; static double dla;
        readonly Warstwa kula, korona; readonly double cwierc;

        sealed class Warstwa : ShaderEffect
        {
            internal static readonly DependencyProperty Wzor = RegisterPixelShaderSamplerProperty("Wzor", typeof(Warstwa), 0, SamplingMode.Bilinear); static readonly DependencyProperty[] L = new DependencyProperty[5];
            static Warstwa() { for (int i = 0; i < L.Length; i++) L[i] = DependencyProperty.Register("L" + i, typeof(Point4D), typeof(Warstwa), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i))); }
            internal Warstwa(PixelShader p, Brush b) { PixelShader = p; SetValue(Wzor, b); UpdateShaderValue(Wzor); foreach (var l in L) UpdateShaderValue(l); }
            internal void Daj(int i, double x, double y, double z, double w) => SetValue(L[i], new Point4D(x, y, z, w));
        }

        internal Gwiazda(Canvas gdzie, Point c, double d, double doKrawedzi)
        {
            if (gwiazda == null) { gwiazda = Program("slonce.ps"); plomienie = Program("korona.ps"); } if (tlo == null || Math.Abs(dla - d) > 1) { tlo = KulaCentralna.Gesty(KulaCentralna.Obraz("7p.jpg"), KulaCentralna.Obwod(d)); ogien = KulaCentralna.Gesty(KulaCentralna.Obraz("7o.jpg"), 1024); dla = d; }
            cwierc = d / 4; kula = new Warstwa(gwiazda, tlo); korona = new Warstwa(plomienie, ogien); korona.Daj(4, Math.Max(1, (Korona - 1) * d / 2 / Math.Max(6, doKrawedzi)), 0, 0, 0);   // płomienie nigdy nie są ucięte krawędzią, najwyżej niższe
            void P(double s, Effect e) { var r = new Rectangle { Width = s, Height = s, Fill = Brushes.Black, Effect = e, IsHitTestVisible = false }; Canvas.SetLeft(r, c.X - s / 2); Canvas.SetTop(r, c.Y - s / 2); gdzie.Children.Add(r); }
            P(d * Korona, korona); P(d, kula);
            if (Kolo.Jasny) kula.Daj(4, 0.76, 0.6, 0.44, 0.32); else kula.Daj(4, 0, 0, 0, 1);   // w jasnym wyglądzie gwiazda jest rozjaśniona, żeby ciemne napisy dało się czytać
        }
        static PixelShader Program(string n) { var p = new PixelShader { UriSource = KulaCentralna.Adres(n) }; p.Freeze(); return p; }
        internal static void Zapomnij() => tlo = ogien = null;

        // część fali, jej siła i miejsce wzoru; miejsce zmienia się tylko wtedy, gdy fali nie widać
        static void Fala(double t, double okres, int ktora, out double q, out double sila, out double x, out double y)
        {
            double f = t / okres + ktora * 0.5, nr = Math.Floor(f); q = f - nr; sila = 1 - Math.Abs(2 * q - 1); nr = nr * 2 + ktora; x = nr * 0.6180339887 % 1; y = nr * 0.7548776662 % 1;
        }
        internal void Ustaw(double obrot, double t)
        {
            double ob = 0.5 - obrot; ob -= Math.Floor(ob); kula.Daj(0, ob, cwierc, 0, 0);
            Fala(t, 4, 0, out var q, out var s, out var x, out _); Fala(t, 4, 1, out var q2, out var s2, out var x2, out _); double a = (q - 0.5) * 0.05, b = (q2 - 0.5) * 0.05;
            kula.Daj(1, ob + a + x + 0.21, ob - a + x * 0.5, ob + b + x2 + 0.21, ob - b + x2 * 0.5); kula.Daj(2, a * 0.25, a * -0.3, b * 0.25, b * -0.3); kula.Daj(3, s, s2, Kolo.Jasny ? 0.62 : 0.55, 0.42);
            Fala(t, 2, 0, out q, out s, out x, out var y); Fala(t, 2, 1, out q2, out s2, out x2, out var y2); Fala(t, 4, 0, out var q3, out var s3, out var x3, out var y3); Fala(t, 4, 1, out var q4, out var s4, out var x4, out var y4);
            korona.Daj(0, (1 - 0.13 * (q - 0.5)) / 2.3, (1 - 0.13 * (q2 - 0.5)) / 2.3, (1 - 0.1 * (q3 - 0.5)) / 3.1, (1 - 0.1 * (q4 - 0.5)) / 3.1);
            korona.Daj(1, x, y, x2, y2); korona.Daj(2, x3, y3, x4, y4); korona.Daj(3, 1.8 * s, 1.8 * s2, 0.6 * s3, 0.6 * s4);
        }
    }
}
