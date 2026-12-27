using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 👁 wybór tła z podglądem w środku (właściciel 2026-12-27: „w środku mógłby wyświetlać się podgląd”): kula w środku pokazuje tło, na które najedziesz albo na które przejdziesz klawiszami lub kontrolerem; kliknięcie je wybiera.
    // Obraz wczytuje się obok, w wielkości kuli, i w pamięci jest tylko ten, który widać
    sealed partial class Okno
    {
        // własne tło można też usunąć (właściciel 2026-12-27); plik zostaje na dysku
        void WlasneTlo()
        {
            if (U.TloPlik == "") { WybierzTlo(); return; } string n; try { n = System.IO.Path.GetFileName(U.TloPlik); } catch (ArgumentException) { n = U.TloPlik; } var l = new List<(string, Action)>(); var rys = new List<string>();
            if (U.Tlo != TloKosmosu.Wlasne) { l.Add((Tr("Ustaw to tło"), () => { if (TloKosmosu.Wczytaj(U.TloPlik)) UstawWybraneTlo(TloKosmosu.Wlasne); else Powiedz(Tr("Nie ma już tego pliku albo dysk jest odłączony")); })); rys.Add("o-otworz"); }
            l.Add((Tr("Wybierz inny plik"), WybierzTlo)); rys.Add("zdjecia"); l.Add((Tr("Usuń to tło"), UsunWlasneTlo)); rys.Add("o-zdejmij"); Krag(Srodek(), n, l, true, rys.ToArray());
        }
        void UsunWlasneTlo()
        {
            bool film1 = FilmTla.ToFilm(U.TloPlik); U.TloPlik = ""; TloKosmosu.ZapomnijWlasne(); if (U.Tlo == TloKosmosu.Wlasne) U.Tlo = TloKosmosu.Wybrane = 0; if (film1) try { System.IO.File.Delete(FilmTla.Klatka); } catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "film tła"); }
            Dzwiek.Graj("odlozenie"); Zapisz(); Odnow(); Powiedz(Tr("Własne tło usunięte. Plik został na dysku"));
        }
        void ListaTel()
        {
            var kolej = TloKosmosu.Kolej; Wybierz(Tr("Jakie tło?"), Array.IndexOf(kolej, U.Tlo), kolej.Select(i => (Tr(TloKosmosu.Nazwy[i]), (Action)(() => { if (i == TloKosmosu.Wlasne) WlasneTlo(); else UstawWybraneTlo(i); }))).ToList(), kolej.Select(i => "t-" + i).ToArray());
            var srodek = nakladka.Children.OfType<Border>().First(b => b.Child is StackPanel); var opis = (StackPanel)srodek.Child; var napis = ((Przewijany)opis.Children[0]).Tekst; double s = srodek.Width; if (s < 200) return;
            // napis schodzi na dół, na własną tabliczkę, żeby nie zasłaniał obrazu i dał się czytać na każdym tle
            srodek.Child = null; opis.Width = double.NaN; var tabliczka = new Border { Child = opis, CornerRadius = new CornerRadius(22), Padding = new Thickness(20, 8, 20, 10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, s * 0.11) }; Z(tabliczka, Border.BackgroundProperty, "TloDymka");
            var obrazy = new Grid(); var cien = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.25), Center = new Point(0.45, 0.42), RadiusX = 0.62, RadiusY = 0.62 }; foreach (var (g, m) in new[] { (0.0, 0), (0.7, 0), (1.0, 0x8C) }) cien.GradientStops.Add(new GradientStop(Color.FromArgb((byte)m, 0x07, 0x08, 0x18), g)); cien.Freeze();
            var g1 = new Grid(); g1.Children.Add(obrazy); g1.Children.Add(new Ellipse { Fill = cien, IsHitTestVisible = false }); g1.Children.Add(tabliczka); srodek.Child = g1; int nr = 0, teraz = -1; var m2 = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; int szer = (int)Math.Min(1920, s * m2 * 16 / 9);

            void Poloz(Brush b)
            {
                if (srodek.Parent != nakladka) return; var e = new Ellipse { Fill = b, IsHitTestVisible = false }; obrazy.Children.Add(e); void Sprzataj() { while (obrazy.Children.Count > 0 && obrazy.Children[0] != e && obrazy.Children.Contains(e)) obrazy.Children.RemoveAt(0); }
                if (!Anim) { Sprzataj(); return; } var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)); a.Completed += (q, z) => Sprzataj(); e.BeginAnimation(OpacityProperty, a);
            }
            void Pokaz(int i)
            {
                if (i == teraz) return; teraz = i; int moj = ++nr; napis.Text = Tr(TloKosmosu.Nazwy[i]) + (i == U.Tlo ? "\n" + Tr("Teraz wybrane") : ""); if (i == 0) { Poloz(Kolo.BarwyVelivo()); return; }
                bool jasny = Kolo.Jasny; var plik = U.TloPlik; ThreadPool.QueueUserWorkItem(_ =>
                {
                    ImageSource o = null; try { o = TloKosmosu.Podglad(i, szer, jasny, plik); } catch (Exception ex) { Dziennik.Blad(ex, "podgląd tła"); }
                    Dispatcher.BeginInvoke(new Action(() => { if (moj != nr) return; if (o == null) { Poloz(Kolo.Kula()); return; } var b = new ImageBrush(o) { Stretch = Stretch.UniformToFill }; b.Freeze(); Poloz(b); }));
                });
            }
            // kule wlatują przez środek, więc przelatują pod nieruchomym kursorem; liczy się dopiero jego ruch
            var start = Mouse.GetPosition(nakladka); int j = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { int i = kolej[j++]; k.MouseMove += (q, z) => { if ((z.GetPosition(nakladka) - start).Length > 3) Pokaz(i); }; k.GotKeyboardFocus += (q, z) => Pokaz(i); }
            Pokaz(U.Tlo);
        }
    }
}
