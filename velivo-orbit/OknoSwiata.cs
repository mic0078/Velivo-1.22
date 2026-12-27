using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔭 zaokrąglone zdjęcie świata; następne przenika się z poprzednim. Obraz czytany w tle, w pamięci zostaje tylko kilka ostatnich, a minutę po ostatnim oglądaniu żaden
    sealed class FotoSwiata : Grid
    {
        static readonly List<(string k, ImageSource i)> ostatnie = new List<(string, ImageSource)>(); static DispatcherTimer sprzatanie; readonly double r; readonly int szer; string teraz;
        internal FotoSwiata(double w, double h, double r) { Width = w; Height = h; this.r = r; szer = (int)Math.Min(1080, w * 2); Children.Add(new Rectangle { RadiusX = r, RadiusY = r, Fill = Brushes.Black }); Children.Add(new Rectangle { RadiusX = r, RadiusY = r, Stroke = Kolo.Linia, StrokeThickness = 1.2, IsHitTestVisible = false }); }
        internal string Plik => teraz;
        internal void Pokaz(string plik, bool plynnie, bool caly = false, int kx = 0, int ky = 0)
        {
            if (teraz == plik) return; teraz = plik; Daj(plik, szer, i =>
            {
                if (teraz != plik) return; var n = new Rectangle { RadiusX = r, RadiusY = r, Fill = new ImageBrush(i) { Stretch = caly ? Stretch.Uniform : Stretch.UniformToFill, AlignmentX = (AlignmentX)(kx + 1), AlignmentY = (AlignmentY)(ky + 1) } }; RenderOptions.SetBitmapScalingMode(n, BitmapScalingMode.HighQuality); Children.Insert(Children.Count - 1, n); void Porzadek() { while (Children.Count > 3 && Children[1] != n) Children.RemoveAt(1); }
                if (!plynnie) { Porzadek(); return; } var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(900)); a.Completed += (s, e) => Porzadek(); n.BeginAnimation(OpacityProperty, a);
            });
        }
        static void Daj(string plik, int szer, Action<ImageSource> potem)
        {
            if (sprzatanie == null) { sprzatanie = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; sprzatanie.Tick += (s, e) => { sprzatanie.Stop(); ostatnie.Clear(); }; } sprzatanie.Stop(); sprzatanie.Start(); var kl = plik + szer; var j = ostatnie.FindIndex(x => x.k == kl); if (j >= 0) { potem(ostatnie[j].i); return; } var d = Dispatcher.CurrentDispatcher; var m = new MemoryStream(); bool zDysku = plik.EndsWith(".jpg", StringComparison.Ordinal); if (!zDysku) using (var s = Application.GetResourceStream(new Uri("pack://application:,,,/VelivoOrbit;component/swiaty/" + plik + ".jpg")).Stream) s.CopyTo(m);
            ThreadPool.QueueUserWorkItem(_ => { try { if (zDysku) m = new MemoryStream(File.ReadAllBytes(plik)); m.Position = 0; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = szer; b.StreamSource = m; b.EndInit(); b.Freeze(); d.BeginInvoke(new Action(() => { ostatnie.Add((kl, b)); if (ostatnie.Count > 10) ostatnie.RemoveAt(0); potem(b); })); } catch (Exception ex) { Dziennik.Blad(ex, "zdjęcie świata"); } });
        }
    }

    // 🪐 dymek po najechaniu na świat, który ma prawdziwe zdjęcia: trzy zdjęcia na zmianę, dwie ciekawostki i przycisk. Zwykły dymek Windows znika, gdy sięgnie się po niego myszą, a w tym jest co kliknąć
    static class DymekSwiata
    {
        const double Szer = 440, Brzeg = 22, Cien = 12; static Popup okno; static FrameworkElement nad; static DispatcherTimer pilnuje, zdjecia, czeka;
        internal static void Podepnij(Okno o, FrameworkElement przy, string swiat, string zwykle, bool przyMyszy = false)
        {
            przy.MouseEnter += (s, e) => { if (nad == przy) return; czeka?.Stop(); var z = czeka = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); if (przy.IsMouseOver && Mouse.LeftButton == MouseButtonState.Released && o.WolnoDymek) Otworz(o, przy, swiat, zwykle, przyMyszy); }); z.Start(); };
            przy.MouseLeave += (s, e) => czeka?.Stop(); przy.PreviewMouseDown += (s, e) => { czeka?.Stop(); Zamknij(); }; przy.Unloaded += (s, e) => { if (nad == przy) Zamknij(); };
        }
        internal static Popup Otwarty => okno;
        internal static void Zamknij() { pilnuje?.Stop(); zdjecia?.Stop(); nad = null; if (okno == null) return; okno.IsOpen = false; okno.Child = null; okno = null; }
        internal static void Otworz(Okno o, FrameworkElement przy, string swiat, string zwykle, bool przyMyszy)
        {
            Zamknij(); nad = przy; var sw = Swiat.O[swiat]; var sp = new StackPanel { Width = Szer, Margin = new Thickness(Brzeg, 14, Brzeg, 18) }; TextBlock T(string x, double pt, FontWeight g, Brush b, double gora) { var t = Kolo.T(x, pt, g, b); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Left; t.HorizontalAlignment = HorizontalAlignment.Left; t.Margin = new Thickness(0, gora, 0, 0); sp.Children.Add(t); return t; }
            T(Tr(swiat), 22, FontWeights.Bold, Kolo.Mieta, 0); var f = new FotoSwiata(Szer, SystemParameters.PrimaryScreenHeight < 760 ? 190 : 240, 22) { Margin = new Thickness(0, 8, 0, 0) }; sp.Children.Add(f); const int Ile = 3; int nr = 0;
            var kropki = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) }; for (int i = 0; i < Ile; i++) kropki.Children.Add(new Ellipse { Width = 9, Height = 9, Margin = new Thickness(5, 0, 5, 0) }); sp.Children.Add(kropki);
            var op = T("", 13.5, FontWeights.Normal, Kolo.Szary, 5); op.HorizontalAlignment = HorizontalAlignment.Center; op.TextAlignment = TextAlignment.Center; op.TextWrapping = TextWrapping.NoWrap; op.TextTrimming = TextTrimming.CharacterEllipsis;
            void Zdjecie(bool plynnie) { var z = sw.Zdjecia[nr]; f.Pokaz(z.plik, plynnie); op.Text = Tr(z.opis); for (int i = 0; i < Ile; i++) ((Ellipse)kropki.Children[i]).Fill = i == nr ? Kolo.Mieta : Kolo.Tor; } Zdjecie(false);
            for (int i = 0; i < 2; i++) T(Tr(Ciekawostki.Nastepna(swiat)), 15, FontWeights.Normal, Kolo.Napis, i == 0 ? 12 : 6);
            var dol = new DockPanel { Margin = new Thickness(0, 14, 0, 0), LastChildFill = true }; var g1 = Okno.Przycisk(Tr(Okno.Planeta(swiat) ? "Więcej o planecie" : "Dowiedz się więcej"), 15, () => { Zamknij(); o.WiecejOSwiecie(swiat); }, true); g1.Height = 42; g1.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(g1, Dock.Left); dol.Children.Add(g1);
            if (zwykle != null) { var t = Kolo.T(zwykle, 12.5, FontWeights.Normal, Kolo.Szary); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Right; t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(14, 0, 0, 0); dol.Children.Add(t); } sp.Children.Add(dol);
            sp.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); var roz = sp.DesiredSize; var kap = Okno.Kapsula(roz); kap.Margin = new Thickness(Cien, 6, Cien, Cien + 4); kap.Children.Add(sp); double w = roz.Width + 2 * Cien, h = roz.Height + Cien + 10; bool maly = przy.ActualWidth < 70;
            var p = okno = new Popup { AllowsTransparency = true, StaysOpen = true, PopupAnimation = o.Anim ? PopupAnimation.Fade : PopupAnimation.None, PlacementTarget = przy, Child = kap, Placement = przyMyszy ? PlacementMode.MousePoint : maly ? PlacementMode.Top : PlacementMode.Right, HorizontalOffset = przyMyszy ? 6 : maly ? -(w - przy.ActualWidth) / 2 : -Cien, VerticalOffset = przyMyszy ? 6 : maly ? 0 : (przy.ActualHeight - h) / 2 }; p.IsOpen = true;
            var zz = zdjecia = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; zz.Tick += Dziennik.Pewnie(() => { nr = (nr + 1) % Ile; Zdjecie(o.Anim); }); if (!o.RuchuNieMa) zz.Start();
            // chwila na przejście myszą z planety na dymek
            int poza = 0; var pi = pilnuje = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; pi.Tick += Dziennik.Pewnie(() => { if (przy.IsMouseOver || kap.IsMouseOver) poza = 0; else if (++poza > 2) Zamknij(); }); pi.Start();
        }
    }

    sealed partial class Okno
    {
        internal bool WolnoDymek => ciagniete == null && nakladka.Visibility != Visibility.Visible && wziete == null && !uklada;
        internal static bool Planeta(string swiat) => swiat != "Słońce" && swiat != "Księżyc" && swiat != "Czarna dziura";
        static readonly ControlTemplate _sam = Sam1(); static ControlTemplate Sam1() { var t = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }; t.Seal(); return t; }

        // 📚 duże okno o świecie: zdjęcia, sześć liczb i opis; na mniejszym ekranie zmniejsza się w całości, więc nic się nie przewija
        internal void WiecejOSwiecie(string swiat)
        {
            if (!WidacKosmos) DoKregow(); DymekSwiata.Zamknij(); Dzwiek.Graj("menu"); Nakladka(); RysujSwiat(swiat);
        }
        void RysujSwiat(string swiat)
        {
            const double W = 1230, H = 880; nakladka.Children.Clear(); var sw = Swiat.O[swiat]; var kap = Kapsula(new Size(W, H)); var c = new Canvas(); kap.Children.Add(c); void Na(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            TextBlock T(string x, double pt, bool gruby, Brush b, double w) => NapisOkna(x, pt, gruby, b, w);
            var ty = T(Tr(swiat), 38, true, Kolo.Mieta, 0); ty.Measure(new Size(900, 100)); Na(ty, 44, 22); var po = T(Tr(sw.Podtytul), 19, false, Kolo.Szary, 0); Na(po, 44 + ty.DesiredSize.Width + 22, 41);
            Na(ZamknijOkno(), W - 80, 28);

            var f = new FotoSwiata(560, 467, 30); Na(f, 44, 94); TextBlock Podpis(double pt, bool gruby, Brush b, double y) { var t = T("", pt, gruby, b, 0); t.HorizontalAlignment = HorizontalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; var g = new Grid { Width = 560 }; g.Children.Add(t); Na(g, 44, y); return t; } var op = Podpis(15, true, Kolo.Napis, 567); var au = Podpis(12, false, Kolo.Szary, 590); var ramki = new List<Rectangle>();
            void Zdjecie(int nr, bool plynnie) { var x = sw.Zdjecia[nr]; f.Pokaz(x.plik, plynnie && Anim); op.Text = Tr(x.opis); au.Text = Tr("Zdjęcie: ") + x.autor; for (int i = 0; i < ramki.Count; i++) { ramki[i].Stroke = i == nr ? Kolo.Mieta : Kolo.Linia; ramki[i].StrokeThickness = i == nr ? 3 : 1.2; } }
            for (int i = 0; i < sw.Zdjecia.Length; i++)
            {
                int nr = i; var m = new FotoSwiata(128, 107, 20); m.Pokaz(sw.Zdjecia[i].plik, false); var ra = new Rectangle { RadiusX = 20, RadiusY = 20 }; ramki.Add(ra); var g = new Grid { Background = Brushes.Transparent }; g.Children.Add(m); g.Children.Add(ra); var b = new Button { Template = _sam, Content = g, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = Listwa.Dymek(Tr(sw.Zdjecia[i].opis)) }; System.Windows.Automation.AutomationProperties.SetName(b, Tr(sw.Zdjecia[i].opis)); b.Click += (s, e) => Zdjecie(nr, true); b.MouseEnter += (s, e) => ra.Stroke = Kolo.Mieta; b.MouseLeave += (s, e) => { if (f.Plik != sw.Zdjecia[nr].plik) ra.Stroke = Kolo.Linia; }; b.GotKeyboardFocus += (s, e) => ra.Stroke = Kolo.Mieta; b.LostKeyboardFocus += (s, e) => { if (f.Plik != sw.Zdjecia[nr].plik) ra.Stroke = Kolo.Linia; }; Na(b, 44 + i * 144, 622);
            }
            Zdjecie(0, false); int tu = Array.IndexOf(Swiat.Kolej, swiat), ile = Swiat.Kolej.Length; string Obok(int o) => Swiat.Kolej[(tu + o + ile) % ile];
            Button G(int o) { var s = Obok(o); var b = Przycisk(o < 0 ? "‹  " + Tr(s) : Tr(s) + "  ›", 16, () => { Dzwiek.Graj("wiecej", 4); RysujSwiat(s); }, false); b.Height = 46; b.Width = 172; b.ToolTip = Listwa.Dymek(Tr(o < 0 ? "Poprzedni świat" : "Następny świat")); return b; }
            var pn = new StackPanel { Orientation = Orientation.Horizontal, Width = 560 }; var dal = G(1); dal.Margin = new Thickness(14, 0, 0, 0); pn.Children.Add(G(-1)); pn.Children.Add(dal); var dz = Przycisk(Tr("Zdjęcie dnia"), 16, () => OtworzZdjecieDnia(), false); dz.Height = 46; dz.Width = 188; dz.Margin = new Thickness(14, 0, 0, 0); pn.Children.Add(dz); Na(pn, 44, 754); Na(T(Tr("Zdjęcia przycięte. NASA ani inni autorzy zdjęć nie promują tego programu."), 12, false, Kolo.Szary, 560), 44, 822);

            for (int i = 0; i < sw.Liczby.Length; i++)
            {
                var (n, l, p) = sw.Liczby[i]; var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 12, 0) }; s.Children.Add(T(Tr(n), 14, false, Kolo.Szary, 0)); s.Children.Add(new Przewijany(T(Tr(l), 22, true, Kolo.Napis, 0), 232) { HorizontalAlignment = HorizontalAlignment.Left }); s.Children.Add(new Przewijany(T(Tr(p), 13, false, Kolo.Mieta, 0), 232) { HorizontalAlignment = HorizontalAlignment.Left });
                Na(new Border { Width = 266, Height = 108, CornerRadius = new CornerRadius(26), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Child = s }, 636 + i % 2 * 280, 94 + i / 2 * 121);
            }
            // z nowością z internetu tekst bywa dłuższy, wtedy pismo jest trochę mniejsze
            var nowe = U.Nowosci ? DzienKosmosu.Nowe(swiat) : null; var opis = new StackPanel { Width = 546 };
            for (double pt = 20; ; pt--)
            {
                opis.Children.Clear(); void Akapit(string a, Brush b) { var t = T(a, pt, false, b, 0); t.LineHeight = Math.Round(pt * 1.45); t.Margin = new Thickness(0, 0, 0, pt * 0.8); opis.Children.Add(t); }
                foreach (var a in sw.Opis) Akapit(Tr(a), Kolo.Napis); if (nowe != null) Akapit(Tr("Nowe: ") + nowe, Zloty); opis.Measure(new Size(546, double.PositiveInfinity)); if (opis.DesiredSize.Height <= 376 || pt <= 15) break;
            }
            Na(opis, 636, 474);

            NaSrodek(kap, W, H); dal.Focus();
        }
        void NaSrodek(FrameworkElement co, double w, double h)
        {
            double k = Math.Min(1.25, Math.Min((Ekran.ActualWidth - 32) / w, (Ekran.ActualHeight - 32) / h)); var v = new Viewbox { Width = w * k, Height = h * k, Child = co, Stretch = Stretch.Uniform }; Canvas.SetLeft(v, (Ekran.ActualWidth - v.Width) / 2); Canvas.SetTop(v, (Ekran.ActualHeight - v.Height) / 2); nakladka.Children.Add(v);
        }
    }
}
