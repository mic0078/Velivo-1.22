using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🖼 najechanie na działający program na listwie pokazuje nad nim kulę z obrazem jego okna (właściciel 2026-12-24: „miniaturki jak w Windows”). Kliknięcie przechodzi do programu, ✕ go zamyka.
    // Pod kulą stoi okienko „Przejdź / Wyślij na Pulpit 2”; w „Otwartych programach”, gdzie kula już jest, samo okienko obok niej (p = null).
    // Obraz odświeża się tylko wtedy, gdy kula jest otwarta; okno zminimalizowane pokazuje ostatni zapamiętany widok, a gdy go nie ma - ikonę
    sealed class PodgladListwy
    {
        const double Sr = 236;
        readonly Okno o; readonly Popup okienko = new Popup { AllowsTransparency = true, StaysOpen = true, PopupAnimation = PopupAnimation.Fade, Placement = PlacementMode.Top, VerticalOffset = -14 };
        readonly DispatcherTimer otworz = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }, zamknij = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) }, odswiez = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        FrameworkElement nad; IntPtr okno; string prog; bool lapie, lewo; double odstep; Kolo kula;

        internal PodgladListwy(Okno o)
        {
            this.o = o; otworz.Tick += Dziennik.Pewnie(() => { otworz.Stop(); Pokaz(); }); zamknij.Tick += Dziennik.Pewnie(Schowaj); odswiez.Tick += Dziennik.Pewnie(Zlap);
        }
        internal void Podlacz(FrameworkElement k, IntPtr h, string p, double zaIkona = 0, bool zLewej = false)
        {
            k.MouseEnter += (s, e) => { zamknij.Stop(); nad = k; okno = h; prog = p; lewo = zLewej; odstep = zaIkona; if (okienko.IsOpen) Pokaz(); else { otworz.Stop(); otworz.Start(); } };
            k.MouseLeave += (s, e) => { otworz.Stop(); if (okienko.IsOpen) zamknij.Start(); };
            k.PreviewMouseDown += (s, e) => Schowaj(); k.IsVisibleChanged += (s, e) => { if (!k.IsVisible && k == nad) Schowaj(); };
        }
        internal void Schowaj() { otworz.Stop(); zamknij.Stop(); odswiez.Stop(); okienko.IsOpen = false; okienko.Child = null; kula = null; }
        void Pokaz()
        {
            if (nad == null || !nad.IsVisible || !Win.Widoczne(okno) && !Win.Zwiniete(okno)) { Schowaj(); return; }
            var h = okno; var panel = o.MoznaWyslac(h) ? o.PanelWyslania(h, Schowaj) : null; void Otworz(FrameworkElement e1) { e1.MouseEnter += (s, e) => zamknij.Stop(); e1.MouseLeave += (s, e) => zamknij.Start(); okienko.PlacementTarget = nad; okienko.Child = e1; okienko.IsOpen = true; }
            if (prog == null)
            {
                // elipsa stoi obok ikony, na jej wysokości, za napisem i obwódką półksiężyca; niewidoczny pomost między nimi trzyma ją otwartą, gdy mysz przechodzi
                if (panel == null) return; bool prawo = !lewo && nad.TranslatePoint(new Point(nad.ActualWidth / 2, 0), o).X < o.ActualWidth / 2; var d = new DockPanel(); var pomost = new Border { Width = odstep, Height = Math.Min(44, nad.ActualHeight), Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(pomost, prawo ? Dock.Left : Dock.Right); d.Children.Add(pomost); d.Children.Add(panel);
                okienko.Placement = prawo ? PlacementMode.Right : PlacementMode.Left; okienko.HorizontalOffset = 0; okienko.VerticalOffset = (nad.ActualHeight - panel.Height - panel.Margin.Top - panel.Margin.Bottom) / 2; Otworz(d); return;
            }
            kula = o.KulaOkna(h, prog, Sr); kula.Margin = new Thickness(8); kula.Click += (s, e) => { Schowaj(); o.IdzDo(h); };
            var x = new Kolo(36, Kolo.TloProgram, Kolo.Linia) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 26, 26, 0) }; x.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0L11,11M11,0L0,11"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(x, Tr("Zamknij ten program")); x.ToolTip = Listwa.Dymek(Tr("Zamknij ten program")); x.Click += (s, e) => { Schowaj(); Win.Zamknij(new[] { h }); };
            var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center }; g.Children.Add(kula); g.Children.Add(x); var sp = new StackPanel { Background = Brushes.Transparent }; sp.Children.Add(g); if (panel != null) sp.Children.Add(panel); Otworz(sp); odswiez.Start(); Zlap();
        }
        void Zlap()
        {
            if (nad == null || !nad.IsVisible) { Schowaj(); return; } if (lapie) return; lapie = true; var h = okno;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int[] p = null; try { p = Podglad.Zlap(h); } catch (Exception ex) { Dziennik.Blad(ex, "podgląd na listwie"); }
                nad.Dispatcher.BeginInvoke(new Action(() => { lapie = false; if (p != null && kula != null && okienko.IsOpen && h == okno) o.NowyObraz(h, kula, Podglad.Obraz(p)); }));
            });
        }
    }
}
