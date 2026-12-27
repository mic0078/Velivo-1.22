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
            var op = T("", 13.5, FontWeights.Normal, Kolo.Szary, 5); op.HorizontalAlignment = HorizontalAlignment.Center; op.TextAlignment = TextAlignment.Center; sp.Children.Remove(op); sp.Children.Add(new Przewijany(op, Szer));
            void Zdjecie(bool plynnie) { var z = sw.Zdjecia[nr]; f.Pokaz(z.plik, plynnie); op.Text = Tr(z.opis); for (int i = 0; i < Ile; i++) ((Ellipse)kropki.Children[i]).Fill = i == nr ? Kolo.Mieta : Kolo.Tor; } Zdjecie(false);
            for (int i = 0; i < 2; i++) T(Ciekawostki.Nastepna(swiat), 15, FontWeights.Normal, Kolo.Napis, i == 0 ? 12 : 6);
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
        internal static bool Planeta(string swiat) => swiat != "Słońce" && swiat != "Księżyc" && swiat != "Czarna dziura" && swiat != BazaWiedzy.Wszechswiat;
        static readonly ControlTemplate _sam = Sam1(); static ControlTemplate Sam1() { var t = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }; t.Seal(); return t; }

        // 📚 duże okno o świecie: zdjęcia, sześć liczb i opis; na mniejszym ekranie zmniejsza się w całości, więc nic się nie przewija
        internal void WiecejOSwiecie(string swiat, string wybrana = null)
        {
            if (!WidacKosmos) DoKregow(); DymekSwiata.Zamknij(); Dzwiek.Graj("menu"); Nakladka(); RysujSwiat(swiat, wybrana);
        }
        void RysujSwiat(string swiat, string wybrana = null)
        {
            const double W = 1230, H = 880; nakladka.Children.Clear(); var sw = Swiat.O[swiat]; var kap = Kapsula(new Size(W, H)); var c = new Canvas(); kap.Children.Add(c); void Na(FrameworkElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            TextBlock T(string x, double pt, bool gruby, Brush b, double w) => NapisOkna(x, pt, gruby, b, w);
            var ty = T(Tr(swiat), 38, true, Kolo.Mieta, 0); ty.Measure(new Size(900, 100)); Na(ty, 44, 22); var po = T(Tr(sw.Podtytul), 19, false, Kolo.Szary, 0); Na(po, 44 + ty.DesiredSize.Width + 22, 41);
            Na(ZamknijOkno(), W - 80, 28);

            var f = new FotoSwiata(560, 467, 30); Na(f, 44, 94); TextBlock Podpis(double pt, bool gruby, Brush b, double y) { var t = T("", pt, gruby, b, 0); t.HorizontalAlignment = HorizontalAlignment.Center; var g = new Grid { Width = 560 }; g.Children.Add(new Przewijany(t, 560)); Na(g, 44, y); return t; } var op = Podpis(15, true, Kolo.Napis, 567); var au = Podpis(12, false, Kolo.Szary, 590); var ramki = new List<Rectangle>();
            string widok = swiat; int pobiera = 0; Action<string, string> oZdjeciu = null; void Zdjecie(int nr, bool plynnie) { pobiera++; widok = swiat; var x = sw.Zdjecia[nr]; f.Pokaz(x.plik, plynnie && Anim); op.Text = Tr(x.opis); au.Text = Tr("Zdjęcie: ") + x.autor; for (int i = 0; i < ramki.Count; i++) { ramki[i].Stroke = i == nr ? Kolo.Mieta : Kolo.Linia; ramki[i].StrokeThickness = i == nr ? 3 : 1.2; } }
            for (int i = 0; i < sw.Zdjecia.Length; i++)
            {
                int nr = i; var m = new FotoSwiata(128, 107, 20); m.Pokaz(sw.Zdjecia[i].plik, false); var ra = new Rectangle { RadiusX = 20, RadiusY = 20 }; ramki.Add(ra); var g = new Grid { Background = Brushes.Transparent }; g.Children.Add(m); g.Children.Add(ra); var b = new Button { Template = _sam, Content = g, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = Listwa.Dymek(Tr(sw.Zdjecia[i].opis)) }; System.Windows.Automation.AutomationProperties.SetName(b, Tr(sw.Zdjecia[i].opis)); b.Click += (s, e) => { Zdjecie(nr, true); oZdjeciu(Tr(sw.Zdjecia[nr].opis), Tr(Swiat.OZdjeciu[sw.Zdjecia[nr].plik])); }; b.MouseEnter += (s, e) => ra.Stroke = Kolo.Mieta; b.MouseLeave += (s, e) => { if (f.Plik != sw.Zdjecia[nr].plik) ra.Stroke = Kolo.Linia; }; b.GotKeyboardFocus += (s, e) => ra.Stroke = Kolo.Mieta; b.LostKeyboardFocus += (s, e) => { if (f.Plik != sw.Zdjecia[nr].plik) ra.Stroke = Kolo.Linia; }; Na(b, 44 + i * 144, 622);
            }
            Zdjecie(0, false); int tu = Array.IndexOf(Swiat.Kolej, swiat), ile = Swiat.Kolej.Length; string Obok(int o) => Swiat.Kolej[(tu + o + ile) % ile];
            Button G(int o) { var s = Obok(o); var b = Przycisk(o < 0 ? "‹  " + Tr(s) : Tr(s) + "  ›", 16, () => { Dzwiek.Graj("wiecej", 4); RysujSwiat(s); }, false); b.Height = 46; b.Width = 172; b.ToolTip = Listwa.Dymek(Tr(o < 0 ? "Poprzedni świat" : "Następny świat")); return b; }
            var pn = new StackPanel { Orientation = Orientation.Horizontal, Width = 560 }; var dal = G(1); dal.Margin = new Thickness(14, 0, 0, 0); pn.Children.Add(G(-1)); pn.Children.Add(dal); var dz = Przycisk(Tr("Zdjęcie dnia"), 16, () => OtworzZdjecieDnia(), false); dz.Height = 46; dz.Width = 188; dz.Margin = new Thickness(14, 0, 0, 0); pn.Children.Add(dz); Na(pn, 44, 754); Na(T(Tr("Zdjęcia przycięte. NASA ani inni autorzy zdjęć nie promują tego programu."), 12, false, Kolo.Szary, 560), 44, 822);

            for (int i = 0; i < sw.Liczby.Length; i++)
            {
                var (n, l, p) = sw.Liczby[i]; var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 12, 0) }; s.Children.Add(T(BazaWiedzy.Swieze(swiat, n), 14, false, Kolo.Szary, 0)); s.Children.Add(new Przewijany(T(BazaWiedzy.Swieze(swiat, l), 22, true, Kolo.Napis, 0), 232) { HorizontalAlignment = HorizontalAlignment.Left }); s.Children.Add(new Przewijany(T(BazaWiedzy.Swieze(swiat, p), 13, false, Kolo.Mieta, 0), 232) { HorizontalAlignment = HorizontalAlignment.Left });
                Na(new Border { Width = 266, Height = 108, CornerRadius = new CornerRadius(26), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Child = s }, 636 + i % 2 * 280, 94 + i / 2 * 121);
            }
            // z nowością z internetu tekst bywa dłuższy, wtedy pismo jest trochę mniejsze
            var nowe = U.Nowosci ? DzienKosmosu.Nowe(swiat) : null; var opis = new StackPanel { Width = 546 };
            for (double pt = 20; ; pt--)
            {
                opis.Children.Clear(); void Akapit(string a, Brush b) { var t = T(a, pt, false, b, 0); t.LineHeight = Math.Round(pt * 1.45); t.Margin = new Thickness(0, 0, 0, pt * 0.8); opis.Children.Add(t); }
                foreach (var a in sw.Opis) Akapit(BazaWiedzy.Swieze(swiat, a), Kolo.Napis); if (nowe != null) Akapit(Tr("Nowe: ") + nowe, Zloty); opis.Measure(new Size(546, double.PositiveInfinity)); if (opis.DesiredSize.Height <= 270 || pt <= 14) break;
            }
            Na(opis, 636, 468);

            // odpowiedź z sieci wraca z priorytetem Background: inaczej szybka lista wyprzedzała pokazanie okna, Moje() mówiło „nie” i zostawały stare liczby
            // 🎲 ciekawostki i zdjęcia na życzenie. Zdjęcie pobiera się dopiero po kliknięciu, w tle nic się samo nie ściąga
            var karta = new Grid(); Na(karta, 636, 466); var rzad = new StackPanel { Orientation = Orientation.Horizontal }; Na(rzad, 636, 754); var stan = NapisOkna("", 14, false, Zloty, 0); stan.HorizontalAlignment = HorizontalAlignment.Center; var pod = new Grid { Width = 546 }; pod.Children.Add(stan); Na(pod, 636, 818); const string Kosmos = BazaWiedzy.Wszechswiat; string mowi = null;
            bool Moje() => kap.IsLoaded && nakladka.Visibility == Visibility.Visible; void NaOkno(Action a) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (Moje()) a(); })); void Napisz() => stan.Text = Tr("Nie ma internetu. Losuję z tego, co jest w Orbicie"); void BezSieci() { BazaWiedzy.BrakSieci = true; Napisz(); }
            // kto otwiera okno, ten chce czytać: lista starsza niż 10 minut odświeża się od razu
            void SwiezaLista(Action potem = null) { if (!U.Nowosci || !DzienKosmosu.Stary(DzienKosmosu.NaZyczenie)) return; if (BazaWiedzy.BrakSieci) { if (potem == null) Napisz(); return; } DzienKosmosu.Pobierz(0, ok => NaOkno(() => { if (ok) { BazaWiedzy.BrakSieci = false; stan.Text = ""; potem?.Invoke(); } else if (potem == null) BezSieci(); })); }
            Button P(string znak, uint barwa, string t, double szer, Action a, bool wybrany) { var b = PrzyciskZ(znak, t, a, false, 15, barwa); b.Height = 46; b.Width = szer; b.Padding = new Thickness(8, 0, 8, 0); if (rzad.Children.Count > 0) b.Margin = new Thickness(14, 0, 0, 0); if (wybrany) { b.BorderBrush = Kolo.Mieta; b.BorderThickness = new Thickness(1.8); } rzad.Children.Add(b); return b; }
            var losuj = PrzyciskZ(ZnakKostki, Tr("Losuj zdjęcie"), () => { }, false, 14.5, MietaZnak); losuj.Height = 44; losuj.HorizontalAlignment = HorizontalAlignment.Right; losuj.VerticalAlignment = VerticalAlignment.Bottom; losuj.Margin = new Thickness(0, 0, 16, 16); var naZdjeciu = new Grid { Width = 560, Height = 467 }; naZdjeciu.Children.Add(losuj); Na(naZdjeciu, 44, 94);
            void Wstaw(BazaWiedzy.Foto z, Talia<BazaWiedzy.Foto> t, string plik)
            {
                f.Pokaz(plik, Anim, z.W?.caly ?? false, z.W?.x ?? 0, z.W?.y ?? 0); op.Text = z.Opis; au.Text = Tr("Zdjęcie: ") + z.Autor + " · " + Tr(widok) + ", " + KtoraZ(t.Nr, t.Ile, z.W != null); for (int i = 0; i < ramki.Count; i++) { bool to = sw.Zdjecia[i].plik == plik; ramki[i].Stroke = to ? Kolo.Mieta : Kolo.Linia; ramki[i].StrokeThickness = to ? 3 : 1.2; } oZdjeciu(z.Opis, z.OZdjeciu);
            }
            // po zmianie zdjęcia obok stoi opis właśnie tego zdjęcia; otwartej ciekawostki nie zabiera
            bool zdjecie = false; oZdjeciu = (tytul, tekst) =>
            {
                if (mowi != null) return; var o = new StackPanel { Width = 546 }; for (double pt = 20; ; pt--)
                {
                    o.Children.Clear(); void A(string a, double w, bool gruby, Brush b) { var t = T(a, w, gruby, b, 0); t.LineHeight = Math.Round(w * 1.45); t.Margin = new Thickness(0, 0, 0, w * 0.6); o.Children.Add(t); } A(tytul, pt + 2, true, Kolo.Mieta); foreach (var a in tekst.Split('\n')) A(a, pt, false, Kolo.Napis); o.Measure(new Size(546, double.PositiveInfinity)); if (o.DesiredSize.Height <= 270 || pt <= 14) break;
                }
                opis.Visibility = Visibility.Collapsed; karta.Children.Clear(); karta.Children.Add(o); if (!zdjecie) { zdjecie = true; Przyciski(); }
            };
            void LosujZdjecie(string s)
            {
                widok = s; int moje = ++pobiera; stan.Text = ""; bool bez = U.Nowosci && BazaWiedzy.BrakSieci; if (bez) Napisz(); else SwiezaLista(); var t = BazaWiedzy.Zdjecia(s, bez); var z = t.Nastepna(); var p = z.Plik ?? DzienKosmosu.Gotowe(z.W); if (p != null) { Wstaw(z, t, p); return; }
                op.Text = Tr("Pobieram zdjęcie…"); au.Text = ""; DzienKosmosu.DoGalerii(z.W, q => NaOkno(() => { if (moje != pobiera) return; if (q != null) { Wstaw(z, t, q); return; } BezSieci(); var t2 = BazaWiedzy.Zdjecia(s, true); var z2 = t2.Nastepna(); Wstaw(z2, t2, z2.Plik ?? DzienKosmosu.Gotowe(z2.W)); }));
            }
            losuj.Click += (s, e) => { Dzwiek.Graj("wiecej", 4); LosujZdjecie(widok); if (losuj.Content is StackPanel p) ((TextBlock)p.Children[1]).Text = Tr("Następne zdjęcie"); System.Windows.Automation.AutomationProperties.SetName(losuj, Tr("Następne zdjęcie")); losuj.BorderBrush = Kolo.Mieta; };
            void Ciekawostka(string s, string ta = null)
            {
                SwiezaLista(); zdjecie = false; var fa = BazaWiedzy.Czytaj(s, ta); opis.Visibility = Visibility.Collapsed; karta.Children.Clear(); karta.Children.Add(KartaCiekawostki(s, fa, 546, 272)); if (Anim) karta.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(260)));
                if (mowi == s) return; bool zmiana = (mowi == Kosmos) != (s == Kosmos) && swiat != Kosmos && (mowi ?? swiat) != s; mowi = s; Przyciski(); if (!zmiana) return;
                // „Cały wszechświat” pokazuje od razu zdjęcie wszechświata z tych wbudowanych; powrót do planety przywraca jej własne
                if (s == swiat) { Zdjecie(0, true); return; } pobiera++; widok = s; var x = Swiat.O[s].Zdjecia[0]; f.Pokaz(x.plik, Anim); op.Text = Tr(x.opis); au.Text = Tr("Zdjęcie: ") + x.autor; foreach (var r in ramki) { r.Stroke = Kolo.Linia; r.StrokeThickness = 1.2; }
            }
            void Opisz() { mowi = null; zdjecie = false; karta.Children.Clear(); opis.Visibility = Visibility.Visible; if (widok != swiat) Zdjecie(0, true); Przyciski(); }
            void Przyciski()
            {
                bool ognisko = rzad.IsKeyboardFocusWithin; rzad.Children.Clear(); bool kosmos = swiat == Kosmos; Button fo; void Klik(string s) { Dzwiek.Graj("wiecej", 4); Ciekawostka(s); }
                if (mowi == null && !zdjecie) { fo = P(ZnakKostki, MietaZnak, TytulCiekawostki(swiat), kosmos ? 546 : 266, () => Klik(swiat), true); if (!kosmos) P(ZnakSwiata, ZlotyZnak, Tr("Cały wszechświat"), 266, () => Klik(Kosmos), false); }
                else { fo = P(ZnakKostki, MietaZnak, kosmos ? Tr("Następna ciekawostka") : Tr(OCzym[swiat]), kosmos ? 402 : 183, () => Klik(swiat), mowi == swiat); if (!kosmos) { var b = P(ZnakSwiata, ZlotyZnak, Tr("Cały wszechświat"), 205, () => Klik(Kosmos), mowi == Kosmos); if (mowi == Kosmos) fo = b; } P(ZnakOpisu, 0xFFF4F2FF, Tr("Opis"), 130, () => { Dzwiek.Graj("wiecej", 4); Opisz(); }, false); }
                if (ognisko) fo.Focus();
            }
            Przyciski(); NaSrodek(kap, W, H); dal.Focus(); if (wybrana != null) Ciekawostka(swiat, wybrana); int poczatek = pobiera; string Teksty() => string.Join("|", sw.Liczby.SelectMany(x => new[] { x.nazwa, x.ile, x.porownanie }).Concat(sw.Opis).Select(x => BazaWiedzy.Swieze(swiat, x))) + DzienKosmosu.Nowe(swiat); var bylo = Teksty(); SwiezaLista(() => { if (mowi == null && pobiera == poczatek && Teksty() != bylo) RysujSwiat(swiat); });
        }
        void NaSrodek(FrameworkElement co, double w, double h)
        {
            double k = Math.Min(1.25, Math.Min((Ekran.ActualWidth - 32) / w, (Ekran.ActualHeight - 32) / h)); var v = new Viewbox { Width = w * k, Height = h * k, Child = co, Stretch = Stretch.Uniform }; Canvas.SetLeft(v, (Ekran.ActualWidth - v.Width) / 2); Canvas.SetTop(v, (Ekran.ActualHeight - v.Height) / 2); nakladka.Children.Add(v);
        }
    }
}
