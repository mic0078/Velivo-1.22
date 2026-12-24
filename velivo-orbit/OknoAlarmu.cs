using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔔 kula z alarmem na wierzchu, na środku ekranu. Dźwięk narasta przez pół minuty; po dziesięciu minutach milknie, kula zostaje
    sealed class OknoAlarmu : Window
    {
        static Thread dzwonek; static volatile bool gra; internal static volatile bool Dzwoni; bool cicho; readonly DispatcherTimer koniec = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        internal OknoAlarmu(Budzik b, Action<int> drzemka, bool dzwiek = true)
        {
            double s = Math.Min(460, SystemParameters.PrimaryScreenHeight * 0.6); Title = "Velivo Orbit – alarm"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; Width = Height = s + 40; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Kolo.Czcionka;
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; void D(FrameworkElement e, double g = 0) { e.Margin = new Thickness(0, g, 0, 0); e.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(e); }
            D(new Image { Source = Kolo.Rysunek(b.Rodzaj == "minutnik" ? "z-minutnik" : b.Rodzaj == "przypomnienie" ? "p-kalendarz" : "o-zegar"), Height = s * 0.24 }); D(Kolo.T(b.Rodzaj == "minutnik" ? Tr("Czas minął") : b.Chwila.ToString("HH:mm"), s * (b.Rodzaj == "minutnik" ? 0.1 : 0.15)), 4);
            var n = Kolo.T(b.Nazwa != "" ? b.Nazwa : Tr(b.Rodzaj == "minutnik" ? "Minutnik" : b.Rodzaj == "przypomnienie" ? "Przypomnienie" : "Alarm"), s * 0.052, FontWeights.Normal, Kolo.Szary); n.MaxWidth = s * 0.76; n.MaxHeight = s * 0.15; n.TextTrimming = TextTrimming.CharacterEllipsis; D(n, 2); if (b.Rodzaj == "przypomnienie" && b.Wczesniej > 0) D(Kolo.T(Okno.IleWczesniej(b.Wczesniej), s * 0.038, FontWeights.Normal, Kolo.Szary), 2);
            var p1 = Okno.Przycisk(Tr("Wyłącz"), 20, Close, true); D(p1, 14); if (drzemka != null) D(Okno.Przycisk(Tr("Jeszcze 10 minut"), 16, () => { drzemka(10); Close(); }, false), 8);
            Content = new Border { Width = s, Height = s, CornerRadius = new CornerRadius(s / 2), Background = Kolo.Kula(), BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(4), Child = sp };
            Loaded += (o, e) => { p1.Focus(); if (dzwiek) { cicho = true; Zadzwon(); koniec.Start(); } }; koniec.Tick += (o, e) => { koniec.Stop(); Ucisz(); }; Closed += (o, e) => { koniec.Stop(); if (cicho) Ucisz(); }; PreviewKeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
        }
        static void Zadzwon()
        {
            Dzwoni = gra = true; if (dzwonek?.IsAlive == true) return; dzwonek = new Thread(() => { try { while (gra) Podklad.Dzwonek("alarm", () => gra); } catch (Exception ex) { Dziennik.Blad(ex, "dźwięk alarmu"); } finally { Dzwoni = false; } }) { IsBackground = true, Name = "Velivo-alarm" }; dzwonek.Start();
        }
        static void Ucisz() => gra = false;
    }
}
