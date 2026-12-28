using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ↔ własna kolejność w Sterach (właściciel 2026-12-27: „możliwość ręcznego ustawiania pozycji w sterach przesuwaniem zamiana miejsc, bo teraz jest na sztywno”). Przytrzymaj i przesuń: sąsiad ustępuje miejsca. Program puszczony na grupie do niej wpada.
    // W trybie „Układaj” to samo da się zrobić bez przeciągania: kliknij jedno, potem drugie. Każda część Sterów (lewa, programy, prawa) układa się osobno
    sealed partial class Pasek
    {
        static readonly DependencyProperty KluczP = DependencyProperty.RegisterAttached("KluczSterow", typeof(string), typeof(Pasek)); static string Klucz(DependencyObject e) => (string)e.GetValue(KluczP);
        static T Znacz<T>(T e, string k) where T : FrameworkElement { e.SetValue(KluczP, k); return e; }
        StackPanel panel; FrameworkElement ciagniony, wziety, nadGrupa; Point start; double chwyt; bool rusza;

        // zapisana kolejność obejmuje też to, czego teraz nie widać; nowe rzeczy stają za swoim zwykłym sąsiadem
        internal static List<string> Ulozone(List<string> zwykle, List<string> zapis)
        {
            var l = zapis.Where(zwykle.Contains).Distinct().ToList(); for (int i = 0; i < zwykle.Count; i++) if (!l.Contains(zwykle[i])) l.Insert(i == 0 ? 0 : l.IndexOf(zwykle[i - 1]) + 1, zwykle[i]); return l;
        }
        internal static void Zapamietaj(List<string> zapis, List<string> teraz)
        {
            var q = new Queue<string>(teraz.Where(zapis.Contains)); for (int i = 0; i < zapis.Count; i++) if (teraz.Contains(zapis[i])) zapis[i] = q.Dequeue(); for (int i = 0; i < teraz.Count; i++) if (!zapis.Contains(teraz[i])) zapis.Insert(i == 0 ? 0 : zapis.IndexOf(teraz[i - 1]) + 1, teraz[i]);
        }
        static List<FrameworkElement> Rzeczy(StackPanel p) => p.Children.OfType<FrameworkElement>().Where(e => Klucz(e) != null).ToList();
        void Uloz(StackPanel p, List<string> zwykle)
        {
            var l = Rzeczy(p); var kolej = Ulozone(zwykle, o.U.KolejSterow); var nowe = l.OrderBy(e => kolej.IndexOf(Klucz(e))).ToList(); if (nowe.SequenceEqual(l)) return; p.Children.Clear(); foreach (var e in nowe) p.Children.Add(e);
        }

        void Przesuwalny(StackPanel p)
        {
            p.PreviewMouseLeftButtonDown += (s, e) => { Pusc(false); var d = e.OriginalSource as DependencyObject; if (WPolu(d)) return; panel = p; ciagniony = Rzeczy(p).FirstOrDefault(x => x == d || d is Visual && x.IsAncestorOf(d)); start = e.GetPosition(p); if (ciagniony != null) chwyt = start.X - Lewy(ciagniony); };
            p.PreviewMouseMove += (s, e) =>
            {
                if (ciagniony == null || panel != p) return; if (e.LeftButton != MouseButtonState.Pressed) { Pusc(false); return; } var m = e.GetPosition(p);
                if (!rusza) { if ((m - start).Length < 9 || ciagniony.Parent != p) return; rusza = true; podglad.Schowaj(); ZamknijGrupe(); if (ciagniony.ToolTip is ToolTip t) t.IsOpen = false; p.CaptureMouse(); Panel.SetZIndex(ciagniony, 10); ciagniony.Opacity = 0.85; }
                e.Handled = true; Prowadz(m.X);
            };
            p.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (rusza) { e.Handled = true; Pusc(true); return; } var k = ciagniony; ciagniony = null; if (k == null || !o.UkladaTeraz || !dom) return;
                e.Handled = true; Mouse.Capture(null); if (wziety == null || wziety.Parent != p) { if (wziety != null) wziety.Opacity = 1; wziety = k; k.Opacity = 0.55; o.Powiedz(Tr("Teraz kliknij to, z czym zamienić miejsce")); return; }
                var w = wziety; wziety = null; w.Opacity = 1; if (w == k) return; int a = p.Children.IndexOf(w), b = p.Children.IndexOf(k); p.Children.Remove(w); p.Children.Remove(k); if (a < b) { p.Children.Insert(a, k); p.Children.Insert(b, w); } else { p.Children.Insert(b, w); p.Children.Insert(a, k); } Zapisz1(p);
            };
            p.LostMouseCapture += (s, e) => { if (rusza && panel == p && Mouse.Captured != p) Pusc(false); };
        }
        static bool WPolu(DependencyObject d) { for (; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d is System.Windows.Controls.Primitives.TextBoxBase) return true; return false; }
        static double Lewy(FrameworkElement e) => VisualTreeHelper.GetOffset(e).X;
        static void Odsun(FrameworkElement e, double x, bool wroc = false)
        {
            if (e is Kolo k) { if (wroc) k.Dosun(x); else k.Przesun(x, 0); return; } var t = e.RenderTransform as TranslateTransform; if (t == null || t.IsFrozen) e.RenderTransform = t = new TranslateTransform(); t.BeginAnimation(TranslateTransform.XProperty, null); t.X = wroc ? 0 : x; if (wroc) t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, 0, TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop });
        }
        // środek przesuwanego mija środek sąsiada: zamieniają się miejscami
        internal void Prowadz(double x)
        {
            for (int raz = 0; raz < 20; raz++)
            {
                double w = ciagniony.ActualWidth, srodek = x - chwyt + w / 2; var l = Rzeczy(panel).Where(e => e.ActualWidth > 0 && e.IsVisible).ToList(); int i = l.IndexOf(ciagniony); double S(FrameworkElement e) => Lewy(e) + e.ActualWidth / 2;
                var cel = i + 1 < l.Count && srodek > S(l[i + 1]) ? l[i + 1] : i > 0 && srodek < S(l[i - 1]) ? l[i - 1] : null;
                if (cel == null)
                {
                    Odsun(ciagniony, x - chwyt - Lewy(ciagniony)); var g = panel == kola && !Klucz(ciagniony).StartsWith("g:", StringComparison.Ordinal) ? new[] { i > 0 ? l[i - 1] : null, i + 1 < l.Count ? l[i + 1] : null }.FirstOrDefault(e => e != null && Klucz(e).StartsWith("g:", StringComparison.Ordinal) && Math.Abs(S(e) - srodek) < 30) : null;
                    if (g != nadGrupa) { (nadGrupa as Kolo)?.Unies(false); nadGrupa = g; (g as Kolo)?.Unies(true); } return;
                }
                double bylo1 = Lewy(cel); int nowy = panel.Children.IndexOf(cel); panel.Children.Remove(ciagniony); panel.Children.Insert(nowy, ciagniony); panel.UpdateLayout(); Odsun(cel, bylo1 - Lewy(cel), true);
            }
        }
        void Pusc(bool zapisz)
        {
            var k = ciagniony; var p = panel; var g = nadGrupa; bool byl = rusza; ciagniony = null; rusza = false; nadGrupa = null; if (!byl) return; if (p.IsMouseCaptured) p.ReleaseMouseCapture(); (g as Kolo)?.Unies(false); Panel.SetZIndex(k, 0); k.Opacity = 1; Odsun(k, 0); if (!zapisz) { stan = ""; Odswiez(); return; }
            if (g != null) { var x = WszystkieWpisy.FirstOrDefault(q => q.K == Klucz(k)); stan = ""; if (x != null) { if (Klucz(g) == KluczGrup) { Odswiez(); Kregi(() => o.WybierzGrupe(x.K, o.NazwaWpisu(x))); } else o.DoGrupy(x.K, o.NazwaWpisu(x), Klucz(g).Substring(2)); return; } } Zapisz1(p);
        }
        void Zapisz1(StackPanel p) { Zapamietaj(o.U.KolejSterow, Rzeczy(p).Select(Klucz).Distinct().ToList()); Dzwiek.Graj("odlozenie"); o.U.Zapisz(); stan = ""; o.OdswiezStery(); }
    }
}
