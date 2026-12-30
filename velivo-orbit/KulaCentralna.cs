using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔮 powierzchnia okręgu centralnego (właściciel 2026-12-25): kratery, płyty i ścianki 3D, które obracają się w poziomie wokół własnej osi jak planeta. Całe liczenie robi karta graficzna (kule/kula.ps, źródło: dokumentacja/kula-orbit.hlsl), procesor podaje jej w każdej klatce tylko kąt.
    // Światło, zegar i ikony stoją. Obrazy powstają w dokumentacja/kule-orbit.py; w pamięci jest tylko wybrana kula
    sealed class KulaCentralna : ShaderEffect
    {
        internal const int Mglawica = 2, Slonce = 7; internal static readonly string[] Nazwy = { "Zwykła kula", "Neonowy Księżyc", "Szklana mgławica", "Reaktor", "Żar pod skorupą", "Oczopląs", "Kryształ", "Słońce", "Serce i twarz" };
        internal static readonly double[] Okres = { 120, 60, 30 };   // sekundy na cały obrót: bardzo powoli, spokojnie, żywiej
        static readonly PixelShader program = Program(); static int gotowa; static double gotowaD; static Brush swiatlo, barwa, relief; static (int nr, double d, Brush s, Brush b, Brush r) poprzednia;   // przy kilku pulpitach pamięta też kulę z poprzedniego
        static PixelShader Program() { var p = new PixelShader { UriSource = Adres("kula.ps") }; p.Freeze(); return p; }
        internal static Uri Adres(string n) => new Uri("pack://application:,,,/VelivoOrbit;component/kule/" + n);
        internal static BitmapImage Obraz(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = Adres(n); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        // Zwykły ImageBrush Windows ściska do wielkości elementu, zanim odda go karcie: z obrazu dookoła kuli zostawał w poziomie co trzeci punkt i krawędzie płytek miały ząbki (właściciel 2026-12-27). BitmapCacheBrush oddaje obraz w takiej gęstości, jaką mu się poda.
        // Gęstość dobrana do średnicy: trochę więcej punktów niż na obwodzie kuli, bo dużo za gęsty obraz migocze w ruchu
        internal static Brush Gesty(ImageSource o, double punktow)
        {
            var i = (BitmapSource)o; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var c = v.RenderOpen()) c.DrawImage(i, new Rect(0, 0, i.PixelWidth, i.PixelHeight));
            double naj = RenderCapability.Tier >> 16 == 0 ? 2048 : 4096; return new BitmapCacheBrush(v) { BitmapCache = new BitmapCache(Math.Min(1, Math.Min(punktow, naj) / i.PixelWidth)) };
        }
        internal static double Obwod(double d) => 1.2 * Math.PI * d * (Application.Current?.MainWindow is Window w ? VisualTreeHelper.GetDpi(w).DpiScaleX : 1);
        internal static ImageBrush Pedzel(string n) { var b = new ImageBrush(Obraz(n)); b.Freeze(); return b; }

        public static readonly DependencyProperty SwiatloProperty = RegisterPixelShaderSamplerProperty("Swiatlo", typeof(KulaCentralna), 0, SamplingMode.Bilinear), BarwaProperty = RegisterPixelShaderSamplerProperty("Barwa", typeof(KulaCentralna), 1, SamplingMode.Bilinear), ReliefProperty = RegisterPixelShaderSamplerProperty("Relief", typeof(KulaCentralna), 2, SamplingMode.Bilinear);
        public static readonly DependencyProperty UstawieniaProperty = DependencyProperty.Register("Ustawienia", typeof(Point4D), typeof(KulaCentralna), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(0))), ObrotSwiatlaProperty = DependencyProperty.Register("ObrotSwiatla", typeof(Point4D), typeof(KulaCentralna), new UIPropertyMetadata(new Point4D(1, 0, 0, 1), PixelShaderConstantCallback(1))),
            RozjasnienieProperty = DependencyProperty.Register("Rozjasnienie", typeof(Point4D), typeof(KulaCentralna), new UIPropertyMetadata(new Point4D(0, 0, 0, 1), PixelShaderConstantCallback(2))), SrodekProperty = DependencyProperty.Register("Srodek", typeof(Point4D), typeof(KulaCentralna), new UIPropertyMetadata(new Point4D(0.4, 0.6, 0, 0), PixelShaderConstantCallback(3)));   // pod zegarem i podpisami wzór jest przygaszony
        readonly double srednica;
        KulaCentralna(double d) { srednica = d; if (Kolo.Jasny) { SetValue(RozjasnienieProperty, new Point4D(0.68, 0.65, 0.78, 0.36)); SetValue(SrodekProperty, new Point4D(0.6, 0.6, 0, 0)); } PixelShader = program; SetValue(BarwaProperty, barwa); SetValue(ReliefProperty, relief); foreach (var p in new[] { SwiatloProperty, BarwaProperty, ReliefProperty, UstawieniaProperty, ObrotSwiatlaProperty, RozjasnienieProperty, SrodekProperty }) UpdateShaderValue(p); }
        // obrót: część całego obrotu kuli; swiatlo: kąt, o jaki wędrują same światła
        internal void Ustaw(double obrot, double katSwiatla) { SetValue(UstawieniaProperty, new Point4D(obrot, srednica / 4, 0, 0)); double c = Math.Cos(katSwiatla), s = Math.Sin(katSwiatla); SetValue(ObrotSwiatlaProperty, new Point4D(c, s, -s, c)); }

        internal static KulaCentralna Poloz(Canvas gdzie, int ktora, Point c, double d)
        {
            if ((gotowa != ktora || Math.Abs(gotowaD - d) > 1) && TloKosmosu.Pamieta > 1) { var p = poprzednia; poprzednia = (gotowa, gotowaD, swiatlo, barwa, relief); (gotowa, gotowaD, swiatlo, barwa, relief) = p; }
            if (gotowa != ktora || Math.Abs(gotowaD - d) > 1) { swiatlo = Pedzel(ktora + "s.png"); barwa = Gesty(Obraz(ktora + "p.jpg"), Obwod(d)); relief = Gesty(Obraz(ktora + "r.jpg"), Obwod(d)); gotowa = ktora; gotowaD = d; }
            var k = new KulaCentralna(d); void P(FrameworkElement e) { e.Width = e.Height = d; e.IsHitTestVisible = false; Canvas.SetLeft(e, c.X - d / 2); Canvas.SetTop(e, c.Y - d / 2); gdzie.Children.Add(e); }
            P(new Rectangle { Fill = swiatlo, Effect = k }); if (ktora == Mglawica) P(new Image { Source = Obraz(ktora + "o.png") }); return k;   // odblaski szkła stoją, obraca się tylko wnętrze
        }
        internal static void Zapomnij() { gotowa = 0; swiatlo = barwa = relief = null; poprzednia = default; Gwiazda.Zapomnij(); SerceTwarz.Zapomnij(); }
        static readonly ImageSource[] male = new ImageSource[Nazwy.Length];
        internal static ImageSource Miniatura(int i) => male[i] ?? (male[i] = i == 0 ? WygladPlanet.Miniatura(0) : Obraz(i + "m.png"));
    }

    sealed partial class Okno
    {
        double katKuli = 0.5;   // zostaje przy każdym nowym rysunku i zmianie prędkości, więc kula nie przeskakuje
        bool KulaObraca => U.KulaTu > 0 && U.ObrotKuli > 0;
        static readonly string[] Obroty = { "wyłączony", "bardzo powoli", "spokojnie", "żywiej" };
        void WybierzKule() => Wybierz(Tr("Wygląd kuli"), U.KulaTu, KulaCentralna.Nazwy.Select((n, i) => (Tr(n), (Action)(() => { if (i != U.KulaTu) KulaCentralna.Zapomnij(); U.KulaTu = i; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); }))).ToList(), Enumerable.Range(0, KulaCentralna.Nazwy.Length).Select(i => "kc-" + i).ToArray());
        void WybierzObrot()
        {
            if (U.KulaTu != SerceTwarz.Numer) { Wybierz(Tr("Obrót kuli"), U.ObrotKuli, Obroty.Select((n, i) => (Tr(n), (Action)(() => { U.ObrotKuli = i; WybranyRuch("obrot"); if (i > 0 && U.KulaTu == 0) Powiedz(Tr("Zwykła kula jest gładka, więc obrotu na niej nie widać. Wybierz jej inny wygląd")); }))).ToList(), "r-0", "r-2", "r-3", "r-4"); return; }
            // serce ma dwa ruchy: wahadło pokazuje cały czas twarz, pełny obrót także kosmos z tyłu
            var l = new List<(string, Action)>(); for (int i = 0; i < 7; i++) { int ile = i == 0 ? 0 : (i - 1) % 3 + 1; bool pelny = i > 3; l.Add((NazwaObrotu(ile, pelny), () => { U.ObrotKuli = ile; if (ile > 0) U.PelnyObrot = pelny; katKuli = 0.5; WybranyRuch("obrot"); })); }
            Wybierz(Tr("Ruch serca"), U.ObrotKuli == 0 ? 0 : U.ObrotKuli + (U.PelnyObrot ? 3 : 0), l, "r-0", "r-2", "r-2", "r-2", "r-3", "r-3", "r-3");
        }
        string NazwaObrotu() => NazwaObrotu(U.ObrotKuli, U.PelnyObrot);
        string NazwaObrotu(int ile, bool pelny) => U.KulaTu != SerceTwarz.Numer || ile == 0 ? Tr(Obroty[ile]) : Tr(pelny ? "Dookoła, " : "Wahadło, ") + Tr(Obroty[ile]);

        // napisy na wzorzystej albo mocno przezroczystej kuli dostają cień, żeby zawsze dało się je przeczytać; serce jest ciemne także w jasnym wyglądzie
        void CienNapisow()
        {
            if (tarczaSrodka == null) return; bool cien = U.KulaTu > 0 || U.KoloWidac < 70; double r = tarczaSrodka.Width / 2; var c = new Point(Canvas.GetLeft(tarczaSrodka) + r, Canvas.GetTop(tarczaSrodka) + r);
            var naSercu = U.KulaTu == SerceTwarz.Numer ? Kolo.B(0xFFF4F2FF) : null; void N(TextBlock t) { if (naSercu != null) { t.Foreground = naSercu; t.Effect = new DropShadowEffect { BlurRadius = Math.Max(5, t.FontSize * 0.35), ShadowDepth = 0, Opacity = 1, Color = Colors.Black }; return; } if (cien && ReferenceEquals(t.Foreground, Kolo.Szary)) t.Foreground = Kolo.Napis; t.Effect = cien ? new DropShadowEffect { BlurRadius = Math.Max(5, t.FontSize * 0.35), ShadowDepth = 0, Opacity = 1, Color = Kolo.Jasny ? Colors.White : Colors.Black } : null; }
            void W(object o) { if (o is TextBlock t) N(t); else if (o is Kolo) return; else if (o is Button b) { if (ReferenceEquals(b.Background, Brushes.Transparent) && b.Content is TextBlock z) N(z); } else if (o is DependencyObject d) foreach (var x in LogicalTreeHelper.GetChildren(d)) W(x); }
            W(tarczaSrodka.Child); foreach (var k in pole.Children.OfType<Kolo>()) if ((k.Srodek - c).Length < r) k.Cien(N);
        }
    }
}
