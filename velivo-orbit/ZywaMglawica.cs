using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace VelivoOrbit
{
    // 🌌 żywa mgławica (właściciel 2026-12-27: „brakuje nam takiej żywej tapety w pięknej wyraźnej rozdzielczości”, „tylko powoli niech się przesuwa”). Obłoki falują, a cztery warstwy gwiazd lecą ku patrzącemu, bliższe szybciej.
    // Całe okno liczy karta graficzna w jednym przebiegu (mglawica/mglawica.ps); procesor podaje w każdej klatce kilka liczb. Obrazy: dokumentacja/mglawica-orbit.py
    sealed class ZywaMglawica : ShaderEffect
    {
        internal const int Numer = 18; const int Warstw = 4; static PixelShader program; static ImageBrush gwiazdy, szum;
        internal static bool Umie { get; set; } = RenderCapability.Tier >> 16 > 0 && RenderCapability.IsPixelShaderVersionSupported(2, 0);   // bez karty graficznej (pulpit zdalny) liczyłby to procesor, więc zostaje nieruchomy obraz
        static DependencyProperty Obraz(string n, int nr) => RegisterPixelShaderSamplerProperty(n, typeof(ZywaMglawica), nr, SamplingMode.Bilinear);
        static readonly DependencyProperty Mgla = Obraz("Mgla", 0), Gwiazdy = Obraz("Gwiazdy", 1), Szum = Obraz("Szum", 2); static readonly DependencyProperty[] L = new DependencyProperty[9];
        static ZywaMglawica() { for (int i = 0; i < L.Length; i++) L[i] = DependencyProperty.Register("L" + i, typeof(Point4D), typeof(ZywaMglawica), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i))); }

        internal ZywaMglawica(bool jasny)
        {
            if (program == null) { program = new PixelShader { UriSource = Adres("mglawica/mglawica.ps") }; program.Freeze(); gwiazdy = Pedzel("mglawica/gwiazdy.png"); szum = Pedzel("mglawica/szum.png"); }
            PixelShader = program; SetValue(Mgla, KulaCentralna.Gesty(Pedzel("tla/18" + (jasny ? "j" : "") + ".jpg").ImageSource, 4096)); SetValue(Gwiazdy, gwiazdy); SetValue(Szum, szum); foreach (var o in new[] { Mgla, Gwiazdy, Szum }) UpdateShaderValue(o); foreach (var l in L) UpdateShaderValue(l);
            double k = jasny ? 0.5 : 1; Daj(8, k, k, k, 1);
        }
        static Uri Adres(string n) => new Uri("pack://application:,,,/VelivoOrbit;component/" + n);
        static ImageBrush Pedzel(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = Adres(n); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); var p = new ImageBrush(b); p.Freeze(); return p; }
        void Daj(int i, double x, double y, double z, double w) => SetValue(L[i], new Point4D(x, y, z, w));
        static double Czesc(double x) => x - Math.Floor(x);

        // t w sekundach; W i H to wielkość okna. Mgławica zakrywa całe okno przy każdych proporcjach i nigdy nie wychodzi poza swój brzeg
        internal void Ustaw(double W, double H, double t)
        {
            double o = 2 * Math.PI * t / 36, ile = 0.92 - 0.045 * Math.Sin(o), bok = W / H * 9 / 16, sx = ile * Math.Min(1, bok), sy = ile * Math.Min(1, 1 / bok);
            Daj(0, sx, sy, 0.5 - sx / 2 + 0.012 * Math.Sin(o), 0.5 - sy / 2 + 0.012 * Math.Cos(o)); Daj(1, 0.009 * Math.Cos(2 * o), 0.009 * Math.Sin(2 * o), 16 / 9.0, 0); var moc = new double[Warstw];
            for (int i = 0; i < Warstw; i++)
            {
                double f = t / 24 + i / (double)Warstw + 0.1, nr = Math.Floor(f), p = f - nr, k = 1.45 - 1.1 * p, kx = k * Math.Max(1, bok), ky = k * Math.Max(1, 1 / bok); nr = nr * Warstw + i;   // nowe miejsce na kaflu dostaje tylko warstwa, której właśnie nie widać
                Daj(2 + i, kx, ky, Czesc(nr * 0.6180339887) - kx / 2, Czesc(nr * 0.7548776662) - ky / 2); moc[i] = Math.Min(1, p * 5) * Math.Min(1, (1 - p) * 6);
            }
            Daj(6, moc[0], moc[1], moc[2], moc[3]); Daj(7, 9 * W / H, 9, Czesc(t * 0.11), Czesc(t * 0.07));
        }
    }
}
