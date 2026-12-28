using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎯 fragment ekranu do zdjęcia i do nagrania oraz odliczanie przed nagraniem (właściciel 2026-12-28: „zaznaczanie fragmentu ekranu albo cały i to samo w video”, „odliczanie jak do startu pojazdu kosmicznego 3… 2… 1… GO!!”)
    // Żadne z tych okien nie zabiera klawiatury, więc program pod spodem zostaje na swoim miejscu; Esc działa mimo to, jako skrót Windows na czas trwania okna
    abstract class OknoKadru : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);
        [DllImport("user32.dll")] protected static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint vk); [DllImport("user32.dll")] protected static extern bool UnregisterHotKey(IntPtr h, int id);
        protected IntPtr Ja; readonly DispatcherTimer gora = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; bool zamkniete;
        protected OknoKadru(Przestrzen.Prostokat r, bool przezroczyste, bool naWylot, bool zEsc)
        {
            Title = "Velivo Orbit – kadr"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; AllowsTransparency = przezroczyste; Background = przezroczyste ? Brushes.Transparent : Brushes.Black; FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; WindowStartupLocation = WindowStartupLocation.Manual;
            SourceInitialized += (s, e) =>
            {
                Ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(Ja); SetWindowLong(Ja, -20, GetWindowLong(Ja, -20) | 0x08000000 | 0x80 | (naWylot ? 0x20 : 0)); for (int i = 0; i < 2; i++) SetWindowPos(Ja, new IntPtr(-1), r.L, r.T, r.W, r.H, 0x10);   // drugi raz, bo przejście na ekran o innej skali samo zmienia wielkość okna
                if (!zEsc) return; HwndSource.FromHwnd(Ja).AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) => { if (m == 0x312) { ok = true; Esc(); } return IntPtr.Zero; }); RegisterHotKey(Ja, 1, 0x4000, 0x1B); gora.Tick += Dziennik.Pewnie(() => SetWindowPos(Ja, new IntPtr(-1), 0, 0, 0, 0, 0x13)); gora.Start();   // Stery i ramki też są na wierzchu i czasem się podnoszą
            };
            Closed += (s, e) => { zamkniete = true; gora.Stop(); if (zEsc) UnregisterHotKey(Ja, 1); };
        }
        protected virtual void Esc() { }
        internal void Zamknij() { if (!zamkniete) Close(); }
        protected bool Otwarte => !zamkniete;
    }

    // zatrzymany obraz ekranu, na którym wskazuje się prostokąt: dwa kliknięcia w rogi albo przeciągnięcie
    sealed class WyborFragmentu : OknoKadru
    {
        readonly Action<Przestrzen.Prostokat?> wynik; readonly Przestrzen.Prostokat ekran; readonly int minW, minH; readonly RectangleGeometry dziura = new RectangleGeometry(); readonly RectangleGeometry calosc = new RectangleGeometry(); readonly Border obwod, rozmiar; readonly TextBlock ile; readonly FrameworkElement pomoc; Point? rog; Point wcisniete; bool wcisniety;
        internal WyborFragmentu(BitmapSource obraz, Przestrzen.Prostokat ekran, bool film, Action<Przestrzen.Prostokat?> wynik) : base(ekran, false, false, true)
        {
            this.wynik = wynik; this.ekran = ekran; minW = film ? 160 : 8; minH = film ? 120 : 8; Cursor = Cursors.Cross; var g = new Grid(); Content = g; g.Children.Add(new Image { Source = obraz, Stretch = Stretch.Fill }); RenderOptions.SetBitmapScalingMode(g.Children[0], BitmapScalingMode.NearestNeighbor);
            var ciemno = new GeometryGroup { FillRule = FillRule.EvenOdd }; ciemno.Children.Add(calosc); ciemno.Children.Add(dziura); g.Children.Add(new System.Windows.Shapes.Path { Data = ciemno, Fill = Kolo.B(0x99060814) }); var c = new Canvas(); g.Children.Add(c);
            obwod = new Border { BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(2), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; c.Children.Add(obwod); ile = Kolo.T("", 16, FontWeights.Bold); rozmiar = new Border { Background = Kolo.TloDymka, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(15), Padding = new Thickness(14, 4, 14, 5), Child = ile, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; c.Children.Add(rozmiar);
            var kap = Okno.Kapsula(new Size(720, 78)); kap.HorizontalAlignment = HorizontalAlignment.Center; kap.VerticalAlignment = VerticalAlignment.Top; kap.Margin = new Thickness(0, 26, 0, 0); kap.Cursor = Cursors.Arrow; var t = Kolo.T(Tr(film ? "Co nagrać? Kliknij jeden róg, potem drugi" : "Co zapisać? Kliknij jeden róg, potem drugi") + "\n" + Tr("Możesz też przeciągnąć myszą"), 17); t.HorizontalAlignment = HorizontalAlignment.Left; t.TextAlignment = TextAlignment.Left; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(34, 0, 0, 2); kap.Children.Add(t);
            var nie = Okno.Przycisk(Tr("Anuluj"), 17, () => Koniec(null), false); nie.HorizontalAlignment = HorizontalAlignment.Right; nie.VerticalAlignment = VerticalAlignment.Center; nie.Margin = new Thickness(0, 0, 24, 0); kap.Children.Add(nie); kap.MouseLeftButtonDown += (s, e) => e.Handled = true; g.Children.Add(kap); pomoc = kap;
            SizeChanged += (s, e) => calosc.Rect = new Rect(0, 0, ActualWidth, ActualHeight); MouseRightButtonUp += (s, e) => { if (rog != null) Od(); else Koniec(null); };
            MouseLeftButtonDown += (s, e) => { wcisniety = true; wcisniete = e.GetPosition(this); if (rog == null) { rog = wcisniete; pomoc.Visibility = Visibility.Hidden; } CaptureMouse(); Pokaz(wcisniete); };
            MouseMove += (s, e) => { if (rog != null) Pokaz(e.GetPosition(this)); };
            MouseLeftButtonUp += (s, e) =>
            {
                if (!wcisniety) return; wcisniety = false; ReleaseMouseCapture(); if (rog == null) return; var p = e.GetPosition(this); bool pierwszy = (rog.Value - wcisniete).Length < 1; if (pierwszy && (p - wcisniete).Length < 8) return;   // sam pierwszy róg, czekamy na drugi
                var r = Piksele(p); if (r.W < minW || r.H < minH) { Od(); ile.Text = Tr("Zaznacz trochę większy fragment"); rozmiar.Visibility = Visibility.Visible; return; } Koniec(r);
            };
        }
        protected override void Esc() => Koniec(null);
        void Od() { rog = null; dziura.Rect = Rect.Empty; obwod.Visibility = rozmiar.Visibility = Visibility.Collapsed; pomoc.Visibility = Visibility.Visible; }
        // z miejsca w oknie na punkty ekranu
        Przestrzen.Prostokat Piksele(Point p)
        {
            double kx = ekran.W / Math.Max(1, ActualWidth), ky = ekran.H / Math.Max(1, ActualHeight); int X(double v) => (int)Math.Round(Math.Max(0, Math.Min(ekran.W, v * kx))); int Y(double v) => (int)Math.Round(Math.Max(0, Math.Min(ekran.H, v * ky))); var a = rog ?? p;
            return new Przestrzen.Prostokat { L = ekran.L + X(Math.Min(a.X, p.X)), T = ekran.T + Y(Math.Min(a.Y, p.Y)), R = ekran.L + X(Math.Max(a.X, p.X)), B = ekran.T + Y(Math.Max(a.Y, p.Y)) };
        }
        void Pokaz(Point p)
        {
            var r = new Rect(rog.Value, p); r.Intersect(new Rect(0, 0, ActualWidth, ActualHeight)); if (r.IsEmpty) return; dziura.Rect = r; obwod.Visibility = rozmiar.Visibility = Visibility.Visible; Canvas.SetLeft(obwod, r.X - 2); Canvas.SetTop(obwod, r.Y - 2); obwod.Width = r.Width + 4; obwod.Height = r.Height + 4; var w = Piksele(p); ile.Text = w.W + " × " + w.H; rozmiar.Measure(new Size(500, 100)); var s = rozmiar.DesiredSize;
            Canvas.SetLeft(rozmiar, Math.Max(6, Math.Min(ActualWidth - s.Width - 6, r.X + r.Width / 2 - s.Width / 2))); Canvas.SetTop(rozmiar, r.Bottom + 10 + s.Height < ActualHeight ? r.Bottom + 10 : r.Bottom - s.Height - 10);
        }
        void Koniec(Przestrzen.Prostokat? r) { if (!Otwarte) return; Zamknij(); wynik(r); }
    }

    // 3… 2… 1… GO!! nad tym, co się zaraz nagra. Zawsze animowane, bo pokazuje, co się dzieje, a nie zdobi
    sealed class Odliczanie : OknoKadru
    {
        const double Bok = 400; internal static int Co = 1000; readonly DispatcherTimer z = new DispatcherTimer(); readonly Action<bool> koniec; readonly TextBlock cyfra; readonly ScaleTransform skala = new ScaleTransform(1, 1); readonly System.Windows.Shapes.Ellipse pier; const double Obwod = Math.PI * (300 - 28) / 9; readonly System.Windows.Shapes.Ellipse fala; internal int Zostalo { get; private set; } = 3; readonly Action<int> zmiana;
        internal static Przestrzen.Prostokat Srodek(Przestrzen.Prostokat p, double sk) { int b = (int)(Bok * sk), x = p.L + (p.W - b) / 2, y = p.T + (p.H - b) / 2; return new Przestrzen.Prostokat { L = x, T = y, R = x + b, B = y + b }; }
        internal Odliczanie(Przestrzen.Prostokat gdzie, Action<int> zmiana, Action<bool> koniec) : base(gdzie, true, false, true)
        {
            this.koniec = koniec; this.zmiana = zmiana; const double d = 300; var g = new Grid { Cursor = Cursors.Hand }; Content = new Viewbox { Child = g }; g.Width = g.Height = Bok; var tlo = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.25), Center = new Point(0.4, 0.35), RadiusX = 0.75, RadiusY = 0.75 }; tlo.GradientStops.Add(new GradientStop(Color.FromRgb(0x5A, 0x48, 0xB0), 0)); tlo.GradientStops.Add(new GradientStop(Color.FromRgb(0x24, 0x20, 0x56), 0.55)); tlo.GradientStops.Add(new GradientStop(Color.FromRgb(0x0C, 0x0D, 0x26), 1));
            fala = new System.Windows.Shapes.Ellipse { Width = d, Height = d, Stroke = Kolo.B(0xFFFFD36B), StrokeThickness = 6, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1), IsHitTestVisible = false }; g.Children.Add(fala); g.Children.Add(new System.Windows.Shapes.Ellipse { Width = d, Height = d, Fill = tlo, Stroke = Kolo.B(0x66FFFFFF), StrokeThickness = 1.5 });
            g.Children.Add(new System.Windows.Shapes.Ellipse { Width = d - 19, Height = d - 19, Stroke = Kolo.B(0x33FFFFFF), StrokeThickness = 9, IsHitTestVisible = false }); pier = new System.Windows.Shapes.Ellipse { Width = d - 19, Height = d - 19, Stroke = Kolo.B(0xFF5FE3C0), StrokeThickness = 9, StrokeDashArray = new DoubleCollection { Obwod, Obwod + 1 }, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-90), IsHitTestVisible = false }; g.Children.Add(pier); cyfra = Kolo.T("3", 150, FontWeights.Bold, Brushes.White); cyfra.VerticalAlignment = VerticalAlignment.Center; cyfra.Margin = new Thickness(0, 0, 0, 26); cyfra.RenderTransformOrigin = new Point(0.5, 0.5); cyfra.RenderTransform = skala; cyfra.IsHitTestVisible = false; g.Children.Add(cyfra);
            var t = Kolo.T(Tr("Kliknij, żeby przerwać"), 15, FontWeights.Normal, Kolo.B(0xFFC9C8E4)); t.VerticalAlignment = VerticalAlignment.Bottom; t.Margin = new Thickness(0, 0, 0, (Bok - d) / 2 + 46); t.IsHitTestVisible = false; g.Children.Add(t); g.MouseLeftButtonUp += (s, e) => Przerwij(); z.Interval = TimeSpan.FromMilliseconds(Co); z.Tick += Dziennik.Pewnie(Dalej); ContentRendered += (s, e) => { if (z.IsEnabled || !Otwarte) return; Krok(); z.Start(); };
        }
        protected override void Esc() => Przerwij();
        internal void Przerwij() { if (!Otwarte) return; z.Stop(); Zamknij(); koniec(false); }
        void Dalej() { if (!Otwarte) { z.Stop(); return; } if (Zostalo == 0) { z.Stop(); Zamknij(); koniec(true); return; } Zostalo--; if (Zostalo == 0) z.Interval = TimeSpan.FromMilliseconds(Co * 0.7); Krok(); }
        void Krok()
        {
            bool go = Zostalo == 0; cyfra.Text = go ? "GO!!" : Zostalo.ToString(); cyfra.FontSize = go ? 98 : 150; cyfra.Foreground = go ? Kolo.B(0xFFFFD36B) : Brushes.White; Dzwiek.Graj("wiecej", go ? 4 : 3 - Zostalo); zmiana(Zostalo); var t = TimeSpan.FromMilliseconds(Co * 0.32);
            var a = new DoubleAnimation(go ? 0.4 : 1.7, 1, t) { EasingFunction = new BackEase { Amplitude = go ? 0.9 : 0.3, EasingMode = EasingMode.EaseOut } }; skala.BeginAnimation(ScaleTransform.ScaleXProperty, a); skala.BeginAnimation(ScaleTransform.ScaleYProperty, a); cyfra.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, t));
            pier.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, go ? new DoubleAnimation(0, TimeSpan.FromMilliseconds(Co * 0.2)) : new DoubleAnimation(0, Obwod, TimeSpan.FromMilliseconds(Co))); if (!go) return; var f = new DoubleAnimation(1, 1.32, TimeSpan.FromMilliseconds(Co * 0.6)); ((ScaleTransform)fala.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, f); ((ScaleTransform)fala.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, f); fala.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, f.Duration));
        }
    }

    // cienka ramka dookoła nagrywanego fragmentu; sama leży poza nim, więc w filmie jej nie ma
    sealed class RamkaNagrania : OknoKadru
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b); [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr d, IntPtr a, IntPtr b, int jak); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr r, bool rysuj);
        const int G = 3; static Przestrzen.Prostokat Wieksze(Przestrzen.Prostokat p) => new Przestrzen.Prostokat { L = p.L - G, T = p.T - G, R = p.R + G, B = p.B + G };
        internal RamkaNagrania(Przestrzen.Prostokat p) : base(Wieksze(p), false, true, false)
        {
            Background = Kolo.B(0xFFFF6B6B); SourceInitialized += (s, e) => { var a = CreateRectRgn(0, 0, p.W + 2 * G, p.H + 2 * G); var b = CreateRectRgn(G, G, p.W + G, p.H + G); CombineRgn(a, a, b, 4); DeleteObject(b); SetWindowRgn(Ja, a, true); };   // środek wycięty: mysz i obraz przechodzą, jakby jej nie było
        }
    }
}
