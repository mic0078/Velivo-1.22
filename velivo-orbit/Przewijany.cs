using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // napis, który się nie mieści, powoli przesuwa się tam i z powrotem (właściciel 2026-12-24: „wszędzie, jak się nie mieści, niech się przewija”): jeden wiersz w bok, kilka wierszy w kuli w górę; mieszczący się stoi i nic nie kosztuje. Przy wyłączonych animacjach kończy się wielokropkiem, a całość pokazuje dymek
    sealed class Przewijany : Decorator
    {
        const double Predkosc = 26, WGore = 9, Postoj = 2;
        static readonly List<Przewijany> zywe = new List<Przewijany>(); static readonly Stopwatch czas = Stopwatch.StartNew(); static DispatcherTimer zegar; static double poprz;
        internal static Func<Window, bool> Wolno = o => true;   // schowany albo zasłonięty Kosmos nie przesuwa napisów
        internal static Func<bool> Rusza = () => true;   // animacje włączone
        readonly TextBlock n; readonly TranslateTransform t = new TranslateTransform(); readonly bool pion; double nadmiar, minelo; int strona = -1; readonly bool zawsze;   // zawsze: przyciski pod błyskawicą przewijają napis także przy wyłączonych animacjach, szybciej i po krótszym postoju, bo rząd widać tylko chwilę (właściciel 2026-12-24)

        // wys > 0: kilka wierszy, najwyżej tyle wysokości; inaczej jeden wiersz
        internal Przewijany(TextBlock n, double max = double.PositiveInfinity, double wys = 0, bool zawsze = false)
        {
            this.n = n; this.zawsze = zawsze; pion = wys > 0; HorizontalAlignment = n.HorizontalAlignment; VerticalAlignment = n.VerticalAlignment; Margin = n.Margin; MaxWidth = max; if (pion) MaxHeight = wys; n.Margin = new Thickness(0); n.MaxWidth = n.MaxHeight = double.PositiveInfinity; n.TextWrapping = pion ? TextWrapping.Wrap : TextWrapping.NoWrap; if (!pion) n.HorizontalAlignment = HorizontalAlignment.Left; n.VerticalAlignment = VerticalAlignment.Top; n.RenderTransform = t; ClipToBounds = true; Child = n;
            Loaded += (s, e) => { if (!zywe.Contains(this)) zywe.Add(this); Pilnuj(); }; Unloaded += (s, e) => { zywe.Remove(this); Pilnuj(); };
        }
        internal double Nadmiar => nadmiar; internal double Przesuniecie => pion ? -t.Y : -t.X;
        protected override Size MeasureOverride(Size s)
        {
            bool rusza = zawsze || Rusza(); n.TextTrimming = rusza ? TextTrimming.None : TextTrimming.CharacterEllipsis; n.Measure(new Size(pion || !rusza ? s.Width : double.PositiveInfinity, pion && rusza ? double.PositiveInfinity : s.Height)); return new Size(Math.Min(s.Width, n.DesiredSize.Width), Math.Min(s.Height, n.DesiredSize.Height));
        }
        protected override Size ArrangeOverride(Size s)
        {
            double w = Math.Max(s.Width, pion ? 0 : n.DesiredSize.Width), h = Math.Max(s.Height, pion ? n.DesiredSize.Height : 0), za = pion ? h - s.Height : w - s.Width; n.Arrange(new Rect(0, 0, w, h));
            if (!zawsze && !Rusza()) { za = 0; if (ToolTip == null) ToolTip = Listwa.Dymek(n.Text); } if (za < 1) za = 0; if (Math.Abs(za - nadmiar) > 0.5) { nadmiar = za; minelo = 0; t.X = t.Y = 0; strona = -1; Oslon(); Pilnuj(); } return s;
        }
        // litery znikają na brzegu łagodnie, a nie ucięte w połowie
        void Oslon()
        {
            double szer = pion ? ActualHeight : ActualWidth, brzeg = pion ? 5 : 14, gdzie = Przesuniecie; int teraz = nadmiar == 0 || szer <= 2 * brzeg ? 0 : (gdzie > 0.5 ? 1 : 0) + (gdzie < nadmiar - 0.5 ? 2 : 0); if (teraz == strona) return; strona = teraz; if (teraz == 0) { OpacityMask = null; return; }
            double b = brzeg / szer; var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = pion ? new Point(0, 1) : new Point(1, 0) }; g.GradientStops.Add(new GradientStop((teraz & 1) != 0 ? Colors.Transparent : Colors.Black, 0)); g.GradientStops.Add(new GradientStop(Colors.Black, b)); g.GradientStops.Add(new GradientStop(Colors.Black, 1 - b)); g.GradientStops.Add(new GradientStop((teraz & 2) != 0 ? Colors.Transparent : Colors.Black, 1)); g.Freeze(); OpacityMask = g;
        }
        // jeden wspólny zegar i tylko wtedy, gdy na ekranie jest za długi napis
        static void Pilnuj()
        {
            bool trzeba = zywe.Any(x => x.nadmiar > 0); if (!trzeba) { zegar?.Stop(); return; } if (zegar?.IsEnabled == true) return;
            if (zegar == null) { zegar = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(Okno.Klatka) }; zegar.Tick += Dziennik.Pewnie(Krok); } poprz = czas.Elapsed.TotalSeconds; zegar.Start();
        }
        static void Krok()
        {
            double teraz = czas.Elapsed.TotalSeconds, dt = Math.Min(0.1, teraz - poprz); poprz = teraz;
            foreach (var x in zywe) { if (x.nadmiar <= 0 || !x.IsVisible || !Wolno(Window.GetWindow(x))) continue; x.minelo += dt; double g = -Gdzie(x.minelo, x.nadmiar, x.zawsze ? 15 : x.pion ? WGore : Predkosc, x.zawsze ? 0.9 : Postoj); if (x.pion) x.t.Y = g; else x.t.X = g; x.Oslon(); }
        }
        // postój na początku, przesunięcie, postój na końcu, powrót
        internal static double Gdzie(double s, double nadmiar, double v = Predkosc, double postoj = Postoj) { double droga = nadmiar / v; s %= 2 * (droga + postoj); return s < postoj ? 0 : s < postoj + droga ? (s - postoj) * v : s < 2 * postoj + droga ? nadmiar : Math.Max(0, nadmiar - (s - 2 * postoj - droga) * v); }
    }
}
