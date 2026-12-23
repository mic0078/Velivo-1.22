using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 👋 nauka przez pokazywanie (filozofia Velivo Orbit): strzałka na ekranie wykonuje ruch, użytkownik robi to samo na prawdziwych kołach, a następna rzecz pojawia się dopiero,
    // gdy mu się uda. Jedna czynność naraz, kilka prostych słów, nic nie jest zablokowane - można robić co innego albo pominąć. Wraca z Ustawień („Jak to działa”)
    sealed partial class Okno
    {
        enum Rada { Brak, Kliknij, Wroc, Ukladaj, Wybierz, Poloz, Napisz, Koniec }
        Rada rada; readonly Canvas pokaz = new Canvas { IsHitTestVisible = false }; readonly Canvas pokazPrzyciski = new Canvas();

        internal void Podpowiedzi() { ZamknijNakladke(); DoSrodka(); szukaj.Text = ""; rada = Rada.Kliknij; PokazRade(); }
        void KoniecRad() { rada = Rada.Brak; pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (!U.Poznane) { U.Poznane = true; Zapisz(); } }

        // wywoływane po każdej czynności użytkownika: czy właśnie zrobił to, co pokazujemy
        void Zrobil(Rada co)
        {
            if (rada == Rada.Brak || co != rada) return; rada = co + 1;
            if (rada == Rada.Koniec) { PokazRade(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; t.Tick += (s, e) => { t.Stop(); if (rada == Rada.Koniec) { szukaj.Text = ""; KoniecRad(); } }; t.Start(); return; }
            PokazRade();
        }

        void PokazRade() { pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (rada != Rada.Brak) Dispatcher.BeginInvoke(new Action(RysujRade), DispatcherPriority.Loaded); }   // po ułożeniu kół
        void RysujRade()
        {
            pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (rada == Rada.Brak || nakladka.Visibility == Visibility.Visible) return; double W = Ekran.ActualWidth, H = Ekran.ActualHeight; if (W < 200) return;
            Point N(FrameworkElement e) => e.TranslatePoint(new Point(e.ActualWidth / 2, e.ActualHeight / 2), Ekran); Point K(Kolo k) => pole.TranslatePoint(k.Srodek, Ekran);
            var m = pole.Children.OfType<Kolo>().Where(k => k.Miejsce != null).ToList(); Point? cel = null; double d = 0; string t = null;
            if (rada == Rada.Kliknij) { var k = m.FirstOrDefault(x => x.Miejsce == "programy") ?? m.FirstOrDefault(); if (k == null) { t = null; } else { cel = K(k); d = k.D; t = Tr("Kliknij tę planetę"); } }
            else if (rada == Rada.Wroc) { if (poczatek == null) return; cel = N(poczatek); d = 0; t = Tr("A tak wracasz"); }
            else if (rada == Rada.Ukladaj) { cel = N(przUkladaj); t = Tr("Chcesz coś przełożyć? Kliknij tu"); }
            else if (rada == Rada.Wybierz) { var k = pole.Children.OfType<Kolo>().FirstOrDefault(x => x.R != null) ?? m.FirstOrDefault(); if (k == null) return; cel = K(k); d = k.D; t = Tr("A teraz to, co przekładasz"); }
            else if (rada == Rada.Poloz) { if (wziete == null) return; var k = m.FirstOrDefault(x => !Trzymane(x) && x.Miejsce != "programy" && x.Miejsce != "dyski"); if (k == null) return; cel = K(k); d = k.D; t = Tr("I tam, gdzie ma być"); }
            else if (rada == Rada.Napisz) { cel = szukaj.TranslatePoint(new Point(szukaj.ActualWidth * 0.3, szukaj.ActualHeight / 2), Ekran); t = Tr("Szukasz czegoś? Napisz"); }
            else { Dymek_(Tr("I to wszystko. Miłego dnia!"), new Point(W / 2, H * 0.12)); return; }
            if (cel == null) return; var c = cel.Value; if (d > 0) Pierscien(c, d + 20);
            // napis tuż przy miejscu, po stronie środka ekranu, żeby nic nie wyszło poza ekran
            double dy = Math.Max(d / 2, 24) + 44; Dymek_(t, new Point(c.X, c.Y + (c.Y > H / 2 ? -dy : dy))); Strzalka(c, new Point(W / 2 + (c.X > W / 2 ? -60 : 60), H * 0.62));
            var p = Przycisk(Tr("Pomiń"), 15, KoniecRad, false); p.Height = 44; p.Background = Kolo.TloDymka; pokazPrzyciski.Children.Add(p); Canvas.SetLeft(p, 24); Canvas.SetBottom(p, Pasek.Wys + 14);
        }

        void Dymek_(string t, Point p)
        {
            var b = new Border { CornerRadius = new CornerRadius(24), Background = Kolo.Mieta, Padding = new Thickness(22, 9, 22, 11), Child = Kolo.T(t, 20, null, Kolo.Ciemny) }; b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); var s = b.DesiredSize;
            Canvas.SetLeft(b, Math.Max(10, Math.Min(Ekran.ActualWidth - s.Width - 10, p.X - s.Width / 2))); Canvas.SetTop(b, Math.Max(10, Math.Min(Ekran.ActualHeight - s.Height - 10, p.Y - s.Height / 2))); pokaz.Children.Add(b);
        }
        void Pierscien(Point p, double d)
        {
            var e = new Ellipse { Width = d, Height = d, Stroke = Kolo.Mieta, StrokeThickness = 4, RenderTransformOrigin = new Point(0.5, 0.5) }; Canvas.SetLeft(e, p.X - d / 2); Canvas.SetTop(e, p.Y - d / 2); pokaz.Children.Add(e); if (!Anim) return;
            var s = new ScaleTransform(1, 1); e.RenderTransform = s; var a = new DoubleAnimation(1, 1.05, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        // strzałka podpływa i naciska (fala); pętla 3 s. Zawsze pojedyncze kliknięcie lewym przyciskiem - przeciągania ani skrótów nikt nie musi znać
        void Strzalka(Point cel, Point start)
        {
            const double C = 3.0;
            var f = new Path { Data = new EllipseGeometry(new Point(0, 0), 26, 26), Stroke = Kolo.Mieta, StrokeThickness = 4, Opacity = 0 }; Canvas.SetLeft(f, cel.X); Canvas.SetTop(f, cel.Y); pokaz.Children.Add(f);
            var a = new Path { Data = Geometry.Parse("M0,0 L0,30 L7,23 L12,34 L18,31 L13,21 L23,21 Z"), Fill = Brushes.White, Stroke = Kolo.Ciemny, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round }; Canvas.SetLeft(a, cel.X); Canvas.SetTop(a, cel.Y); pokaz.Children.Add(a);
            if (!Anim) { f.Opacity = 1; return; }
            var tr = new TranslateTransform(); var sk = new ScaleTransform(1, 1); a.RenderTransform = new TransformGroup { Children = { sk, tr } }; var e = new CubicEase { EasingMode = EasingMode.EaseInOut };
            DoubleAnimationUsingKeyFrames R(params (double t, double v)[] k) { var x = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(C), RepeatBehavior = RepeatBehavior.Forever }; foreach (var z in k) x.KeyFrames.Add(new EasingDoubleKeyFrame(z.v, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(z.t)), e)); return x; }
            tr.BeginAnimation(TranslateTransform.XProperty, R((0, start.X - cel.X), (0.9, 0), (C, 0))); tr.BeginAnimation(TranslateTransform.YProperty, R((0, start.Y - cel.Y), (0.9, 0), (C, 0)));
            var n = R((0, 1), (0.95, 1), (1.1, 0.75), (1.3, 1), (C, 1)); sk.BeginAnimation(ScaleTransform.ScaleXProperty, n); sk.BeginAnimation(ScaleTransform.ScaleYProperty, n);
            a.BeginAnimation(OpacityProperty, R((0, 0), (0.25, 1), (2.7, 1), (C, 0)));
            var fs = new ScaleTransform(0.4, 0.4); f.RenderTransform = fs; var fa = R((0, 0.4), (1.05, 0.4), (1.7, 1.7), (C, 1.7)); fs.BeginAnimation(ScaleTransform.ScaleXProperty, fa); fs.BeginAnimation(ScaleTransform.ScaleYProperty, fa); f.BeginAnimation(OpacityProperty, R((0, 0), (1.04, 0), (1.1, 1), (1.7, 0), (C, 0)));
        }
    }
}
