using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace VelivoOrbit
{
    // 🚀 kursory z prawdziwych modeli 3D (właściciel 2026-12-25: „bardziej realistyczne, nie kreskówka, związane z kosmosem i animowane”): metal, cienie i ogień są policzone wcześniej (dokumentacja/kursory-orbit.html i .py), tu tylko składane z gotowych klatek.
    // Pisanie i przesuwanie są wspólne; nad czymś do kliknięcia obiekt dostaje miętową poświatę, a przy czekaniu okrąża Ziemię
    static partial class KursorOrbita
    {
        const int Rysunkowe = 3, WRzedzie = 8, Bok = 128, Kreska = 7, Krzyz = 8;
        static readonly double[] _czubek = { 4.7, 2.3, 4.8, 4.4, 4.1, 4.8 };   // w polu 60 x 60, tak samo w poziomie i w pionie
        static readonly Dictionary<int, BitmapSource> _arkusze = new Dictionary<int, BitmapSource>(); static BitmapSource _planeta;

        static BitmapImage Plik(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/VelivoOrbit;component/kursory/" + n); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        static byte[] Punkty(BitmapSource s, PixelFormat f, int naPunkt) { var o = new FormatConvertedBitmap(s, f, null, 0); var p = new byte[s.PixelWidth * s.PixelHeight * naPunkt]; o.CopyPixels(p, s.PixelWidth * naPunkt, 0); return p; }
        // wszystkie klatki jednego obiektu: barwa i krycie leżą w osobnych plikach, bo tak zajmują kilka razy mniej
        static BitmapSource Arkusz(int n)
        {
            lock (_arkusze)
            {
                if (_arkusze.TryGetValue(n, out var g)) return g; var b = Plik(n + "b.jpg"); int w = b.PixelWidth, h = b.PixelHeight; byte[] p = Punkty(b, PixelFormats.Bgr32, 4), a = Punkty(Plik(n + "a.jpg"), PixelFormats.Gray8, 1);
                for (int i = 0, j = 0; i < a.Length; i++, j += 4) { byte k = a[i] < 5 ? (byte)0 : a[i]; p[j + 3] = k; if (p[j] > k) p[j] = k; if (p[j + 1] > k) p[j + 1] = k; if (p[j + 2] > k) p[j + 2] = k; }
                g = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, p, w * 4); g.Freeze(); return _arkusze[n] = g;
            }
        }
        // klatki są już w kursorach, więc arkusze nie zostają w pamięci
        static void Zwolnij() { lock (_arkusze) _arkusze.Clear(); }
        static ImageSource Klatka3D(int n, double f) { int t = (int)Math.Round((f < 0 ? 0 : f) * Klatek) % Klatek; var k = new CroppedBitmap(Arkusz(n), new Int32Rect(t % WRzedzie * Bok, t / WRzedzie * Bok, Bok, Bok)); k.Freeze(); return k; }

        static BitmapSource Obraz3D(int n, int i, int px, double f)
        {
            Visual Warstwa(Action<DrawingContext> a, Effect e = null) { var v = new DrawingVisual { Effect = e }; RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var c = v.RenderOpen()) { c.PushTransform(new ScaleTransform(px / 60.0, px / 60.0)); a(c); } return v; }
            var pole = new Rect(0, 0, 60, 60); var r = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); double fala = 0.5 + 0.5 * Math.Cos(2 * Math.PI * Math.Max(0, f));
            if (i == Pisze || i == Przesuwa) r.Render(Warstwa(c => c.DrawImage(Klatka3D(i == Pisze ? Kreska : Krzyz, f), pole)));
            else if (i == Czeka)
            {
                if (_planeta == null) _planeta = Plik("planeta.png"); double kat = 360 * Math.Max(0, f);
                r.Render(Warstwa(c => { c.DrawImage(_planeta, new Rect(16.5, 16.5, 27, 27)); c.PushTransform(new RotateTransform(kat, 30, 30)); c.PushTransform(new RotateTransform(135, 30, 10)); c.DrawImage(Klatka3D(n, f), new Rect(19.5, -0.5, 21, 21)); }));
            }
            else { var k = Klatka3D(n, f); r.Render(Warstwa(c => c.DrawImage(k, pole), i == Klik ? new DropShadowEffect { Color = Color.FromRgb(0x5F, 0xE3, 0xC0), ShadowDepth = 0, BlurRadius = px * (0.10 + 0.07 * fala), Opacity = 1 } : null)); if (i == Klik) r.Render(Warstwa(c => c.DrawImage(k, pole), new DropShadowEffect { Color = Color.FromRgb(0x5F, 0xE3, 0xC0), ShadowDepth = 0, BlurRadius = px * 0.06, Opacity = 1 })); }
            return new FormatConvertedBitmap(r, PixelFormats.Bgra32, null, 0);
        }
    }
}
