using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🖥 chwila na zwykłym pulpicie Windows bez zamykania Orbita (właściciel 2026-12-25): okna wracają na swoje miejsca i się zwijają, widać ikony i pasek. Wraca kula w rogu, ikona Orbita na pasku albo kontroler
    sealed partial class Okno
    {
        bool naPulpicieW; KulaPowrotu kulaPowrotu; readonly List<IntPtr> zwinieteNaPulpit = new List<IntPtr>();
        internal void PokazPulpitWindows()
        {
            if (naPulpicieW) return; naPulpicieW = true; ZamknijNakladke(); UstawOknaRogow(); Dzwiek.Graj("powrot"); Wylacz(); Ikonki.Pokaz(); Przestrzen.PasekOddaj();
            zwinieteNaPulpit.Clear(); foreach (var h in Win.Otwarte().Where(h => !Win.Zwiniete(h))) { zwinieteNaPulpit.Add(h); Win.Zwin(h); }
            WindowState = WindowState.Minimized; PokazKule();
        }
        void PokazKule() { kulaPowrotu = new KulaPowrotu(this, DoKregow); kulaPowrotu.Show(); }
        // start z Windows w tle (właściciel 2026-12-25): od razu stan „Pulpit Windows” - rzeczy wczytane, Orbit gotowy pod kulą. Podkład i to, co ostatnio, czekają na pierwsze wejście
        bool startWTle; internal void RuszWTle() { startWTle = naPulpicieW = true; ShowActivated = false; WindowState = WindowState.Minimized; }
        // programy zwinięte przy wejściu na pulpit stają tak jak przedtem; zwinięte wcześniej przez użytkownika zostają zwinięte
        void ZPulpituWindows()
        {
            if (!naPulpicieW) return; naPulpicieW = false; kulaPowrotu?.Close(); kulaPowrotu = null; if (zamyka) return; bool pierwszy = startWTle; startWTle = false; if (pierwszy) { WindowState = WindowState.Maximized; if (U.Podklad != Podklad.Bez || U.TonGra) WlaczPodklad(); }
            foreach (var h in Enumerable.Reverse(zwinieteNaPulpit)) if (Win.Zwiniete(h)) Win.Rozwin(h); zwinieteNaPulpit.Clear(); SprawdzPolozenie(true); Ikonki.Ukryj(); rogiCzekaj = DateTime.Now.AddSeconds(3); if (!U.ZwykleOkna) Wlacz(); Dispatcher.BeginInvoke(new Action(DoKregow), DispatcherPriority.Background);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; t.Tick += (s, e) => { t.Stop(); if (!naPulpicieW && !zamyka && przestrzen?.Biezacy == IntPtr.Zero) DoKregow(); if (!pierwszy || naPulpicieW || zamyka) return; if (U.Powrot == 1) PokazOstatnio(); if (U.Powrot == 2) OtworzOstatnio(); }; t.Start();   // rozwijane programy potrafią wejść nad Kosmos
        }
    }

    // ruchoma kula na pulpicie Windows: kliknięcie wraca do Orbita, przeciągnięcie przestawia ją i Orbit pamięta to miejsce; okrąża ją mały księżyc. Przy grze albo filmie na całym ekranie znika
    sealed class KulaPowrotu : Window
    {
        readonly DispatcherTimer z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; Point chwyt; bool przesunieta;
        internal KulaPowrotu(Okno o, Action wroc)
        {
            const double d = 88, bok = 132; Title = "Velivo Orbit – powrót"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; Width = Height = bok;
            var m = Miejsce(o.U.KulaX, o.U.KulaY, bok); Left = m.X; Top = m.Y; var g = new Grid(); Content = g;
            g.Children.Add(new Ellipse { Width = d + 26, Height = d + 26, Stroke = Kolo.Orbita1, StrokeThickness = 1.2, IsHitTestVisible = false });
            Kula = new Kolo(d, Kolo.TloMenu, Kolo.Mieta, 2.5) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = Listwa.Dymek(Tr("Kliknij: wróć do Orbita\nPrzeciągnij: przestaw")) }; Kula.Tresc(Kolo.Rysunek("o-planeta"), Tr("Do Orbita"), d * 0.5, 13, d * 0.84); g.Children.Add(Kula);
            var kat = new RotateTransform(-40, 7, (d + 26) / 2 + 7); g.Children.Add(new Ellipse { Width = 14, Height = 14, Fill = Kolo.Planeta(Kolo.B(0xFFFFD36B)), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, (bok - d - 26) / 2 - 7, 0, 0), RenderTransform = kat, IsHitTestVisible = false });
            if (!o.RuchuNieMa) { var a = new DoubleAnimation(-40, 320, TimeSpan.FromSeconds(70)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 5); Loaded += (s, e) => kat.BeginAnimation(RotateTransform.AngleProperty, a); }
            Kula.PreviewMouseLeftButtonDown += (s, e) => { chwyt = e.GetPosition(this); przesunieta = false; };
            Kula.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || przesunieta || (e.GetPosition(this) - chwyt).Length < 6) return; przesunieta = true; Kula.ReleaseMouseCapture(); DragMove(); var n = Miejsce(Left, Top, bok); Left = n.X; Top = n.Y; o.U.KulaX = n.X; o.U.KulaY = n.Y; o.U.Zapisz(); Dispatcher.BeginInvoke(new Action(() => przesunieta = false), DispatcherPriority.Background);
            };
            Kula.Click += (s, e) => { if (!przesunieta) wroc(); };
            z.Tick += Dziennik.Pewnie(() => { var v = Przestrzen.CudzyPelnyEkran() ? Visibility.Hidden : Visibility.Visible; if (Visibility != v) Visibility = v; }); Loaded += (s, e) => z.Start(); Closed += (s, e) => z.Stop();
        }
        internal readonly Kolo Kula;
        // zapamiętane, o ile dalej jest na którymś ekranie (odłączony monitor); inaczej prawy dolny róg nad paskiem
        internal static Point Miejsce(double? x, double? y, double bok)
        {
            var w = SystemParameters.WorkArea; if (x == null || y == null) return new Point(w.Right - bok - 6, w.Bottom - bok - 6);
            double l = SystemParameters.VirtualScreenLeft, t = SystemParameters.VirtualScreenTop; return new Point(Math.Max(l, Math.Min(l + SystemParameters.VirtualScreenWidth - bok, x.Value)), Math.Max(t, Math.Min(t + SystemParameters.VirtualScreenHeight - bok, y.Value)));
        }
    }
}
