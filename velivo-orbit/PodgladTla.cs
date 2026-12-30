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
        void UstawTlo(int i) { if (i == TloKosmosu.Wlasne) WlasneTlo(); else UstawWybraneTlo(i); }
        // nowy wygląd: tła jako duże elipsy na orbicie, a w środku jeszcze większy podgląd tego, na które się wskazuje (właściciel 2026-12-28: „mamy tła, ale tak naprawdę nie widać, co na nich jest”)
        void TlaWElipsie()
        {
            Dzwiek.Graj("menu"); Nakladka(); var w = new OknoElipsy(this); var e = w.E; double s = w.S, A = e.A, B = e.B, sz = 168 * s, wy = 100 * s, rx = A * 0.81, ry = B * 0.735, sy = e.Y - 8 * s; var kolej = TloKosmosu.Kolej; bool jasny = Kolo.Jasny; var plik = U.TloPlikTu; double m = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; int nr = 0, teraz = -1;
            // środek: podgląd, pod nim nazwa i „Wróć”
            double dw = 800 * s, dh = 400 * s, dy = sy - 36 * s; var duzy = new Grid { Width = dw, Height = dh, IsHitTestVisible = false }; Canvas.SetLeft(duzy, e.X - dw / 2); Canvas.SetTop(duzy, dy - dh / 2); w.C.Children.Add(duzy); w.C.Children.Add(new Obwodka(d => new EllipseGeometry(new Point(e.X, dy), dw / 2 + d, dh / 2 + d), 9 * s, 0.625, 0.12)); TextBlock Napis(double pt, bool gruby, Brush b, double y) { var t = Kolo.T("", w.F(pt), gruby ? FontWeights.Bold : FontWeights.Normal, b); t.TextWrapping = TextWrapping.NoWrap; var g = new Grid { Width = dw, IsHitTestVisible = false }; g.Children.Add(t); Canvas.SetLeft(g, e.X - dw / 2); Canvas.SetTop(g, y); w.C.Children.Add(g); return t; }
            var nazwa = Napis(24, true, Kolo.Mieta, dy + dh / 2 + 12 * s); var wr = Przycisk(Tr("Wróć"), w.F(16), ZamknijNakladke, true); wr.Height = 40 * s; wr.Padding = new Thickness(22 * s, 0, 22 * s, 2); Canvas.SetLeft(wr, e.X - Szer(wr) / 2); Canvas.SetTop(wr, dy + dh / 2 + 50 * s); w.C.Children.Add(wr);
            void Obraz(int i, int szer, Action<Brush> potem)
            {
                if (i == 0) { potem(Kolo.BarwyVelivo()); return; } ThreadPool.QueueUserWorkItem(_ => { ImageSource o = null; try { o = TloKosmosu.Podglad(i, szer, jasny, plik); } catch (Exception ex) { Dziennik.Blad(ex, "podgląd tła"); } Dispatcher.BeginInvoke(new Action(() => { if (o == null) { potem(null); return; } var b = new ImageBrush(o) { Stretch = Stretch.UniformToFill }; b.Freeze(); potem(b); })); });
            }
            void Pokaz(int i)
            {
                if (i == teraz) return; teraz = i; int moj = ++nr; nazwa.Text = Tr(TloKosmosu.Nazwy[i]) + (i == U.TloTu ? "  ·  " + Tr("Teraz wybrane") : ""); Obraz(i, (int)Math.Min(1920, dw * m), b => { if (moj != nr) return; var n = new Ellipse { Fill = b ?? Kolo.Kula() }; duzy.Children.Add(n); var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)); a.Completed += (q, z) => { while (duzy.Children.Count > 0 && duzy.Children[0] != n && duzy.Children.Contains(n)) duzy.Children.RemoveAt(0); }; n.BeginAnimation(OpacityProperty, a); });
            }
            // na orbicie w równych odstępach mierzonych po łuku, nie po kącie - inaczej przy bokach by się ścisnęły
            const int Ile = 720; var dl = new double[Ile + 1]; Point O(double k) => new Point(e.X + rx * Math.Sin(k), sy - ry * Math.Cos(k)); for (int i = 1; i <= Ile; i++) dl[i] = dl[i - 1] + (O(2 * Math.PI * i / Ile) - O(2 * Math.PI * (i - 1) / Ile)).Length;
            for (int j = 0; j < kolej.Length; j++)
            {
                int i = kolej[j], q = Array.BinarySearch(dl, dl[Ile] * j / kolej.Length); if (q < 0) q = ~q; var p = O(2 * Math.PI * q / Ile); bool tu = i == U.TloTu; var obraz = new Ellipse { Width = sz, Height = wy, Fill = Kolo.TloPola }; var brzeg = new Ellipse { Width = sz, Height = wy }; var g = new Grid { Width = sz, Height = wy }; g.Children.Add(obraz); g.Children.Add(brzeg); if (tu) { var pt = Ptaszek(30 * s); pt.HorizontalAlignment = HorizontalAlignment.Right; pt.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(pt); }
                var na = new Przewijany(Kolo.T(Tr(TloKosmosu.Nazwy[i]), w.F(13.5), FontWeights.Bold), sz * 0.98) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2 * s, 0, 0) }; na.Tekst.TextWrapping = TextWrapping.NoWrap; var sp = new StackPanel { Width = sz }; sp.Children.Add(g); sp.Children.Add(na); var b = new Button { Template = _goly, Content = sp, Cursor = Cursors.Hand, FocusVisualStyle = null, RenderTransformOrigin = new Point(0.5, 0.4) }; System.Windows.Automation.AutomationProperties.SetName(b, Tr(TloKosmosu.Nazwy[i]) + (tu ? ", " + Tr("Teraz wybrane") : ""));
                void Stan() { bool nad = b.IsMouseOver || b.IsKeyboardFocused; brzeg.Stroke = tu || nad ? Kolo.Mieta : Kolo.Linia; brzeg.StrokeThickness = nad ? 4 : tu ? 3 : 1.5; b.RenderTransform = nad ? new ScaleTransform(1.08, 1.08) : null; Panel.SetZIndex(b, nad ? 2 : 1); if (nad) Pokaz(i); } b.MouseEnter += (x, z) => Stan(); b.MouseLeave += (x, z) => Stan(); b.IsKeyboardFocusedChanged += (x, z) => Stan(); b.Click += (x, z) => { ZamknijNakladke(); UstawTlo(i); }; Stan(); Canvas.SetLeft(b, p.X - sz / 2); Canvas.SetTop(b, p.Y - wy / 2 - 10 * s); w.C.Children.Add(b); if (tu) b.Loaded += (x, z) => b.Focus();
                if (i == TloKosmosu.Wlasne && plik == "") { obraz.Fill = Kolo.TloMiejsce; g.Children.Add(new Image { Source = Kolo.Rysunek("folder:" + U.Foldery + ":foto"), Width = wy * 0.62, Height = wy * 0.62 }); } else Obraz(i, (int)(sz * m * 1.2), x => { if (x != null) obraz.Fill = x; });
            }
            Pokaz(U.TloTu);
        }
        void ListaTel()
        {
            if (WElipsie) { TlaWElipsie(); return; }
            var kolej = TloKosmosu.Kolej; Wybierz(Tr("Jakie tło?"), Array.IndexOf(kolej, U.TloTu), kolej.Select(i => (Tr(TloKosmosu.Nazwy[i]), (Action)(() => UstawTlo(i)))).ToList(), kolej.Select(i => "t-" + i).ToArray());
            var srodek = nakladka.Children.OfType<Border>().First(b => b.Child is StackPanel); var opis = (StackPanel)srodek.Child; var napis = ((Przewijany)opis.Children[0]).Tekst; double s = srodek.Width; if (s < 200) return;
            // napis schodzi na dół, na własną tabliczkę, żeby nie zasłaniał obrazu i dał się czytać na każdym tle
            srodek.Child = null; opis.Width = double.NaN; var tabliczka = new Border { Child = opis, CornerRadius = new CornerRadius(22), Padding = new Thickness(20, 8, 20, 10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, s * 0.11) }; Z(tabliczka, Border.BackgroundProperty, "TloDymka");
            var obrazy = new Grid(); var cien = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.25), Center = new Point(0.45, 0.42), RadiusX = 0.62, RadiusY = 0.62 }; foreach (var (g, m) in new[] { (0.0, 0), (0.7, 0), (1.0, 0x8C) }) cien.GradientStops.Add(new GradientStop(Color.FromArgb((byte)m, 0x07, 0x08, 0x18), g)); cien.Freeze();
            var g1 = new Grid(); g1.Children.Add(obrazy); g1.Children.Add(new Ellipse { Fill = cien, IsHitTestVisible = false }); g1.Children.Add(tabliczka); srodek.Child = g1; int nr = 0, teraz = -1; var m2 = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; int szer = (int)Math.Min(1920, s * m2 * 16 / 9);

            void Poloz(Brush b)
            {
                if (srodek.Parent != nakladka) return; var e = new Ellipse { Fill = b, IsHitTestVisible = false }; obrazy.Children.Add(e); void Sprzataj() { while (obrazy.Children.Count > 0 && obrazy.Children[0] != e && obrazy.Children.Contains(e)) obrazy.Children.RemoveAt(0); }
                var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)); a.Completed += (q, z) => Sprzataj(); e.BeginAnimation(OpacityProperty, a);
            }
            void Pokaz(int i)
            {
                if (i == teraz) return; teraz = i; int moj = ++nr; napis.Text = Tr(TloKosmosu.Nazwy[i]) + (i == U.TloTu ? "\n" + Tr("Teraz wybrane") : ""); if (i == 0) { Poloz(Kolo.BarwyVelivo()); return; }
                bool jasny = Kolo.Jasny; var plik = U.TloPlikTu; ThreadPool.QueueUserWorkItem(_ =>
                {
                    ImageSource o = null; try { o = TloKosmosu.Podglad(i, szer, jasny, plik); } catch (Exception ex) { Dziennik.Blad(ex, "podgląd tła"); }
                    Dispatcher.BeginInvoke(new Action(() => { if (moj != nr) return; if (o == null) { Poloz(Kolo.Kula()); return; } var b = new ImageBrush(o) { Stretch = Stretch.UniformToFill }; b.Freeze(); Poloz(b); }));
                });
            }
            // kule wlatują przez środek, więc przelatują pod nieruchomym kursorem; liczy się dopiero jego ruch
            var start = Mouse.GetPosition(nakladka); int j = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { int i = kolej[j++]; k.MouseMove += (q, z) => { if ((z.GetPosition(nakladka) - start).Length > 3) Pokaz(i); }; k.GotKeyboardFocus += (q, z) => Pokaz(i); }
            Pokaz(U.TloTu);
        }
    }
}
