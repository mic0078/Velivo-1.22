using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // ✨ zwykłe przyciski co kilka sekund delikatnie rozbłyskują dookoła: raz jeden, raz kilka naraz, losowo i z przerwami (właściciel 2026-12-24). Pod programem, przy grze i bez animacji - nic
    static class BlaskPrzyciskow
    {
        static readonly List<Button> zywe = new List<Button>(); static readonly Random los = new Random(); static DispatcherTimer zegar;
        static readonly Brush[] _barwy = new[] { 0xFF5FE3C0u, 0xFFB5A6FFu, 0xFFFFD36Bu, 0xFF8FB4FFu }.Select(Kolo.B).ToArray();
        internal static bool Stoi;   // ruch zatrzymany przyciskiem
        internal static int Ostatnio;   // ile rozbłysło w ostatniej turze

        internal static void Dolacz(Button b) { b.Loaded += (s, e) => { if (!zywe.Contains(b)) zywe.Add(b); Pilnuj(); }; b.Unloaded += (s, e) => { zywe.Remove(b); Pilnuj(); }; }
        static void Pilnuj()
        {
            if (zywe.Count == 0) { zegar?.Stop(); return; } if (zegar == null) { zegar = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) }; zegar.Tick += Dziennik.Pewnie(Tura); } if (!zegar.IsEnabled) zegar.Start();
        }
        internal static void Tura()
        {
            zegar.Interval = TimeSpan.FromSeconds(3.5 + 5 * los.NextDouble()); Ostatnio = 0; if (Stoi || !Przewijany.Rusza()) return;
            // przezroczyste to wiersze list i godzina - te nie mają brzegu, który mógłby się świecić
            var l = zywe.Where(b => b.IsVisible && b.ActualWidth > 0 && b.Background is SolidColorBrush t && t.Color.A > 0 && !b.IsMouseOver && Window.GetWindow(b) is Okno o && Przewijany.Wolno(o)).ToList(); if (l.Count == 0) return;
            double x = los.NextDouble(); int ile = Math.Min(l.Count, x < 0.45 ? 1 : x < 0.7 ? 2 : x < 0.88 ? 3 : 4); foreach (var b in l.OrderBy(_ => los.Next()).Take(ile)) if (Blysnij(b, 0.9 * los.NextDouble())) Ostatnio++;
        }
        static bool Blysnij(Button b, double za)
        {
            if (!(b.Template?.FindName("blask", b) is Grid g) || g.Children.Count > 0) return false; var ko = _barwy[los.Next(_barwy.Length)];
            for (int i = 1; i <= 4; i++) g.Children.Add(new Border { Margin = new Thickness(-1.6 * i), CornerRadius = new CornerRadius(22 + 1.6 * i), BorderThickness = new Thickness(2), BorderBrush = ko, Opacity = 0.62 - 0.14 * i }); g.Opacity = 0;
            var a = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromSeconds(za) }; a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero))); a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1))) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }); a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.8))) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
            Timeline.SetDesiredFrameRate(a, 30); a.Completed += (s, e) => { g.BeginAnimation(UIElement.OpacityProperty, null); g.Children.Clear(); }; g.BeginAnimation(UIElement.OpacityProperty, a); return true;
        }
    }
}
