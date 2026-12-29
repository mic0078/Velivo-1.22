using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace VelivoOrbit
{
    // 🛸 góra okna (właściciel 2026-12-28): duże przyciski tylko na głównym ekranie Orbita, a na każdym innym ten sam układ co nad programem: po lewej głośność, aparat i narzędzia, na środku nazwa z ikoną, po prawej Kosmos, Wróć, Dalej i zamknij.
    // W trakcie układania zostają duże przyciski, bo tam jest „Gotowe”
    sealed partial class Okno
    {
        readonly StackPanel widokP = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        readonly StackPanel tytulW = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; Kolo widokWroc, widokDalej; DockPanel gora1;
        bool GoraGlowna => w.T == Typ.Srodek || uklada;

        internal static Kolo PrzyciskGory(double d, string opis, string dymek, UIElement znak, Action a) { var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Content = znak, ToolTip = Listwa.Dymek(opis + (dymek == "" ? "" : "\n" + dymek)) }; System.Windows.Automation.AutomationProperties.SetName(k, opis); k.Click += (s, e) => a(); return k; }
        // ta sama planeta co w Sterach
        internal static Kolo PrzyciskKosmosu(double d, Action a) => PrzyciskGory(d, Tr("Kosmos"), Tr("Wraca na początek. Nic się nie zamyka"), new Image { Source = Kolo.Rysunek("o-planeta"), Width = d * 0.68, Height = d * 0.68 }, a);
        internal static UIElement Krzyzyk() => new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };

        void GoraDoOkna(DockPanel gora, Grid g) { gora1 = gora; DockPanel.SetDock(widokP, Dock.Right); gora.Children.Add(widokP); tytulW.Margin = new Thickness(0, 14, 0, 0); g.Children.Add(tytulW); }
        void PrzyciskiWidoku()
        {
            widokP.Children.Clear(); void D(FrameworkElement k) { k.Margin = new Thickness(GornyW - GornyD, 0, 0, 0); widokP.Children.Add(k); } D(PrzyciskKosmosu(GornyD, DoSrodka)); D(widokWroc = PrzyciskGory(GornyD, Tr("Wróć"), "", Pasek.Strzalka(true), () => Kroczek(-1))); D(widokDalej = PrzyciskGory(GornyD, Tr("Dalej"), "", Pasek.Strzalka(false), () => Kroczek(1))); D(PrzyciskGory(GornyD, Tr("Zamknij"), Tr("Wraca na początek"), Krzyzyk(), DoSrodka)); StrzalkiWidoku();
        }
        void StrzalkiWidoku() { if (widokWroc != null) UstawStrzalki(widokWroc, widokDalej); }
        // strzałka mówi, dokąd prowadzi; gdy nie ma dokąd, jest przygaszona
        internal void UstawStrzalki(Kolo wroc, Kolo dalej, int strona = -1) { foreach (var (k, o) in new[] { (wroc, -1), (dalej, 1) }) { k.ToolTip = Listwa.Dymek(OpisKroku(o, strona)); ((UIElement)k.Content).Opacity = CelKroku(o, strona) == null ? 0.4 : 1; } }

        // wołane przy każdej zmianie widoku; na wąskim ekranie najpierw znika nazwa, bo ma ją też kula na środku
        string goraBylo;
        void UstawGore()
        {
            if (widokP.Children.Count == 0) PrzyciskiWidoku(); bool gl = GoraGlowna; double W = gora1.ActualWidth; foreach (var b in gorne) if (b != przDodaj && b != przWiecej && b != przReka) b.Visibility = gl ? Visibility.Visible : Visibility.Collapsed; if (!gl) przDodaj.Visibility = przWiecej.Visibility = przReka.Visibility = Visibility.Collapsed; widokP.Visibility = gl ? Visibility.Collapsed : Visibility.Visible;
            var (n, i) = gl ? ("", null) : NazwaWidoku(w); bool tyt = !gl && W >= 900; tytulW.Visibility = tyt ? Visibility.Visible : Visibility.Collapsed; if (tyt) { tytulW.Children.Clear(); var im = new Image { Source = i, Width = 22, Height = 22, Margin = new Thickness(0, 0, 9, 0) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); tytulW.Children.Add(im); var t = Kolo.T(n, 15.5); t.VerticalAlignment = VerticalAlignment.Center; tytulW.Children.Add(new Przewijany(t, W * 0.3)); tytulW.Height = polowa < 0 ? 44 : GornyD; }
            var jest = gl + n + W; if (jest == goraBylo) return; goraBylo = jest; ((FrameworkElement)gora1.Parent).UpdateLayout(); UlozGore();
        }
        // przyciski po lewej i napis biorą tyle miejsca, ile zostaje przed tytułem albo pierwszym przyciskiem z prawej
        void UlozGore()
        {
            if (gora1 == null) return; var g = (Grid)gora1.Parent; double prawy = g.ActualWidth; foreach (var b in gorne.Where(b => b.IsVisible && b.ActualWidth > 0)) prawy = Math.Min(prawy, b.TranslatePoint(new Point(0, 0), g).X);
            double wolne = Math.Max(0, GoraGlowna ? prawy - 30 : (tytulW.IsVisible ? (g.ActualWidth - tytulW.ActualWidth) / 2 : widokP.TranslatePoint(new Point(0, 0), g).X) - 50); stanOslona.MaxWidth = Math.Max(0, wolne - UlozPrzyciskiKosmosu(wolne));
        }
    }
}
