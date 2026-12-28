using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // 🎚 pokrętło: duże koło z łukiem dookoła. Kręci się myszą po łuku, kółkiem, strzałkami albo przyciskami − i + (pojedyncze kliknięcie wystarcza do wszystkiego)
    sealed class Pokretlo : Canvas
    {
        const double Od = -135, Do = 135; readonly double d, r, g; readonly int krokow; readonly Brush kolor; readonly TextBlock liczba; readonly Path tor, luk; readonly Ellipse galka; readonly Func<int, string> opis; bool kreci; int v;
        internal event Action<int, bool> Zmiana;   // wartość, koniec ruchu

        // d - średnica koła bez łuku; wartości 0…krokow; skok - o ile zmieniają przyciski
        internal Pokretlo(double d, int krokow, int skok, int start, Brush kolor, ImageSource znak, string nazwa, Func<int, string> opis, bool dziala, string czemuNie)
        {
            this.d = d; this.krokow = krokow; this.kolor = kolor; this.opis = opis; g = Math.Max(9, d * 0.045); r = d / 2 + g * 0.9; double m = r + g * 1.4; Width = Height = 2 * m; Background = Brushes.Transparent; Focusable = dziala; FocusVisualStyle = null;
            var ci = new Ellipse { Width = d * 1.14, Height = d * 1.14, Fill = Kolo.KulaCien, IsHitTestVisible = false }; SetLeft(ci, m - d * 0.57); SetTop(ci, m - d * 0.53); Children.Add(ci);
            var k = new Ellipse { Width = d, Height = d, Fill = Kolo.Kula(), Stroke = Kolo.Linia, StrokeThickness = 1 }; SetLeft(k, m - d / 2); SetTop(k, m - d / 2); Children.Add(k);
            tor = new Path { Data = Luk(m, Od, Do), Stroke = Kolo.Tor, StrokeThickness = g, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }; Children.Add(tor);
            var sp = new StackPanel { Width = d * 0.8 }; var gr = new Grid { Width = d, Height = d }; sp.VerticalAlignment = VerticalAlignment.Center; gr.Children.Add(sp); SetLeft(gr, m - d / 2); SetTop(gr, m - d / 2);
            sp.Children.Add(obraz = new Image { Source = znak, Width = d * 0.15, Height = d * 0.15 }); this.znak = znak; liczba = Kolo.T("", d * 0.19); System.Windows.Automation.AutomationProperties.SetName(this, nazwa);
            if (dziala) sp.Children.Add(liczba); sp.Children.Add(Kolo.T(nazwa, Math.Max(13, d * 0.06)));
            if (!dziala) { var c = Kolo.T(czemuNie, Math.Max(12, d * 0.05), FontWeights.Normal, Kolo.Szary); c.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(c); Children.Add(gr); return; }
            var pp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, d * 0.03, 0, 0) };
            foreach (var (z, s, o) in new[] { ("−", -skok, Tr("Mniej: ")), ("+", skok, Tr("Więcej: ")) }) { var b = Okno.Przycisk(z, Math.Max(17, d * 0.065), () => Ustaw(v + s, true), true); b.Padding = new Thickness(0); b.Width = Math.Max(44, d * 0.17); b.Height = Math.Max(34, d * 0.12); b.Margin = new Thickness(5, 0, 5, 0); System.Windows.Automation.AutomationProperties.SetName(b, o + nazwa); pp.Children.Add(b); }
            sp.Children.Add(pp); Children.Add(gr); luk = new Path { Stroke = kolor, StrokeThickness = g, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }; Children.Add(luk);
            galka = new Ellipse { Width = g * 2.2, Height = g * 2.2, Fill = Brushes.White, Stroke = kolor, StrokeThickness = g * 0.32, IsHitTestVisible = false }; Children.Add(galka); v = Math.Max(0, Math.Min(krokow, start)); Pokaz();
            MouseLeftButtonDown += (s, e) => { if (Odleglosc(e.GetPosition(this)) < d / 2 - 4) return; Focus(); ruszone = false; kreci = CaptureMouse(); Krec(e.GetPosition(this)); e.Handled = true; }; MouseMove += (s, e) => { var q = Odleglosc(e.GetPosition(this)); Cursor = kreci || q > d / 2 - 4 ? Cursors.Hand : null; if (kreci) Krec(e.GetPosition(this)); };
            MouseLeftButtonUp += (s, e) => { if (!kreci) return; kreci = false; ReleaseMouseCapture(); Zmiana?.Invoke(v, true); }; LostMouseCapture += (s, e) => kreci = false;
            MouseWheel += (s, e) => { e.Handled = true; Ustaw(v + (e.Delta > 0 ? 1 : -1) * Math.Max(1, skok / 2), true); }; KeyDown += (s, e) => { int z = e.Key == Key.Right || e.Key == Key.Up ? 1 : e.Key == Key.Left || e.Key == Key.Down ? -1 : 0; if (z == 0) return; e.Handled = true; Ustaw(v + z * skok, true); };
            GotKeyboardFocus += (s, e) => galka.Stroke = Kolo.Mieta; LostKeyboardFocus += (s, e) => galka.Stroke = kolor;
        }
        // głośniczek w środku wycisza i przywraca (właściciel 2026-12-28); ruszenie pokrętłem też przywraca dźwięk
        readonly Image obraz; readonly ImageSource znak; bool cisza; internal bool Cicho { get => cisza; set { if (cisza == value || luk == null) return; cisza = value; obraz.Source = value ? PanelWindows.Obraz(Oprawa.ZnakCiszy, Oprawa.BarwaCiszy) : znak; luk.Opacity = galka.Opacity = value ? 0.35 : 1; Pokaz(); } }
        internal void Glosniczek(Action a) { obraz.Cursor = Cursors.Hand; obraz.MouseLeftButtonDown += (s, e) => e.Handled = true; obraz.MouseLeftButtonUp += (s, e) => { e.Handled = true; a(); }; }
        internal int Wartosc => v; internal bool Kreci => kreci;
        double Odleglosc(Point p) => (p - new Point(Width / 2, Height / 2)).Length;
        void Krec(Point p)
        {
            double a = Math.Atan2(p.X - Width / 2, Height / 2 - p.Y) * 180 / Math.PI; if (a > Do || a < Od) a = v * 2 > krokow ? Do : Od;   // przerwa na dole: zostaje na tym końcu, przy którym była gałka
            int n = (int)Math.Round((a - Od) / (Do - Od) * krokow); if (ruszone && krokow > 4 && Math.Abs(n - v) > krokow * 0.6) return;   // w trakcie ruchu nie przeskakuje z cicho na głośno przez przerwę
            ruszone = true; Ustaw(n, false);
        }
        bool ruszone;
        internal void Ustaw(int n, bool koniec) { n = Math.Max(0, Math.Min(krokow, n)); if (n == v && !(cisza && koniec)) return; v = n; if (n > 0) Cicho = false; Pokaz(); Zmiana?.Invoke(v, koniec); }
        void Pokaz()
        {
            double m = Width / 2, a = Od + (Do - Od) * v / krokow, z = (a - 90) * Math.PI / 180; liczba.Text = cisza ? Tr("Cisza") : opis(v); liczba.FontSize = liczba.Text.Length > 4 ? d * 0.11 : d * 0.19; luk.Data = v == 0 ? null : Luk(m, Od, a); SetLeft(galka, m + r * Math.Cos(z) - galka.Width / 2); SetTop(galka, m + r * Math.Sin(z) - galka.Height / 2);
        }
        Geometry Luk(double m, double a, double b) { Point P(double u) { double z = (u - 90) * Math.PI / 180; return new Point(m + r * Math.Cos(z), m + r * Math.Sin(z)); } var f = new PathFigure { StartPoint = P(a) }; f.Segments.Add(new ArcSegment(P(b), new Size(r, r), 0, b - a > 180, SweepDirection.Clockwise, true)); var g2 = new PathGeometry(new[] { f }); g2.Freeze(); return g2; }
    }
}
