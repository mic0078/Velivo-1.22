using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace VelivoOrbit
{
    // 🫧 oprawa programu: nasza tapeta z miękko zaokrąglonym otworem, w którym widać program; zasłania jego prostokątne rogi i pasek tytułu Windows, nad otworem tytuł i okrągłe „zamknij”.
    // Program nie jest zmieniany ani przycinany - to osobne okno nad nim; przezroczysty środek przepuszcza mysz. Rysowane tylko przy zmianie.
    sealed class Oprawa : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);

        internal struct Otwor { internal IntPtr H; internal Przestrzen.Prostokat P; internal string Tytul; internal bool Teraz; internal double Rog; }
        readonly Okno o; readonly double rog; readonly Canvas c = new Canvas(); IntPtr ja; string stan = "";
        internal static readonly Brush Obwod = Zamroz(new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0));
        static Brush Zamroz(Brush b) { b.Freeze(); return b; }

        // rog = zaokrąglenie zewnętrznego brzegu; mała oprawa (pytania programów) ma też zaokrąglony zewnętrzny brzeg
        internal Oprawa(Okno o, double rog)
        {
            this.o = o; this.rog = rog; Title = "Velivo Orbit – oprawa"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; Content = c;
            szybkieZ.Tick += (s, e) => { szybkieZ.Stop(); if (szybkie != null) ZwinSzybkie(blysk); }; Closed += (s, e) => szybkieZ.Stop();
            SourceInitialized += (s, e) => { ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80); };
        }

        // pole = cała oprawa, otwory = programy (punkty ekranu), skala monitora
        internal void Pokaz(Przestrzen.Prostokat pole, List<Otwor> otwory, double skala, bool zewnetrznyRog, ImageSource ikona)
        {
            var nowy = pole.L + "," + pole.T + "," + pole.W + "," + pole.H + "," + skala + string.Join("|", otwory.Select(x => x.H + ":" + x.P.L + "," + x.P.T + "," + x.P.W + "," + x.P.H + x.Tytul + x.Teraz + x.Rog)) + (ikona != null); bool byla = IsVisible, inna = nowy != stan;
            if (nowy != stan) { stan = nowy; Rysuj(pole, otwory, skala, zewnetrznyRog, ikona); Width = pole.W / skala; Height = pole.H / skala; }
            if (!byla) { Show(); if (o.Anim) c.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))); }
            // na wierzch tylko, gdy trzeba - inaczej co chwilę zasłaniałaby widżety i inne rzeczy „zawsze na wierzchu”
            if (!byla || inna || otwory.Any(x => Przestrzen.Nad(x.H, ja))) SetWindowPos(ja, new IntPtr(-1), pole.L, pole.T, pole.W, pole.H, 0x10);
        }
        internal void Schowaj() { if (!IsVisible) return; if (szybkie != null) { c.Children.Remove(szybkie); c.Children.Remove(niebo); szybkie = null; szybkieNr++; szybkieZ.Stop(); o.SzybkieNad = IntPtr.Zero; stan = ""; } Hide(); }

        void Rysuj(Przestrzen.Prostokat pole, List<Otwor> otwory, double s, bool zewn, ImageSource ikona)
        {
            c.Children.Clear(); wybor = null; szybkie = null; szybkieNr++; szybkieZ.Stop(); Action otwarte = null; double W = pole.W / s, H = pole.H / s; Geometry g = zewn ? new RectangleGeometry(new Rect(0, 0, W, H), rog + 10, rog + 10) : new RectangleGeometry(new Rect(0, 0, W, H));
            Rect R(Otwor x) => new Rect((x.P.L - pole.L) / s, (x.P.T - pole.T) / s, x.P.W / s, x.P.H / s);
            foreach (var x in otwory) g = new CombinedGeometry(GeometryCombineMode.Exclude, g, new RectangleGeometry(R(x), x.Rog, x.Rog)); g.Freeze();
            c.Children.Add(new Path { Data = g, Fill = Kolo.Tapeta() });
            if (zewn) c.Children.Add(new Rectangle { Width = W, Height = H, RadiusX = rog + 10, RadiusY = rog + 10, Stroke = Kolo.Linia, StrokeThickness = 1 });
            foreach (var x in otwory)
            {
                var r = R(x); var ob = new Rectangle { Width = r.Width + 4, Height = r.Height + 4, RadiusX = x.Rog + 2, RadiusY = x.Rog + 2, Stroke = x.Teraz ? Obwod : Kolo.Linia, StrokeThickness = x.Teraz ? 2.5 : 1.5, IsHitTestVisible = false }; Canvas.SetLeft(ob, r.X - 2); Canvas.SetTop(ob, r.Y - 2); c.Children.Add(ob);
                double od = otwory.Where(q => q.H != x.H && q.P.B <= x.P.T).Select(q => R(q).Bottom + 3).DefaultIfEmpty(0).Max(), gora = Math.Max(30, r.Y - od - 4), d = Math.Min(34, gora - 6); var uch = x.H;
                var t = Kolo.T(x.Tytul, 15.5); t.VerticalAlignment = VerticalAlignment.Center; var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                if (ikona != null && x.Teraz) { var i = new Image { Source = ikona, Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); sp.Children.Add(i); } sp.Children.Add(new Przewijany(t, Math.Max(40, r.Width - 340)));
                var gr = new Grid { Width = r.Width, Height = gora, IsHitTestVisible = false }; gr.Children.Add(sp); Canvas.SetLeft(gr, r.X); Canvas.SetTop(gr, od); c.Children.Add(gr);
                var z = new Kolo(d, Kolo.TloProgram, Kolo.Linia); z.Content = new Path { Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; System.Windows.Automation.AutomationProperties.SetName(z, Tr("Zamknij")); z.ToolTip = Listwa.Dymek(Tr("Zamknij")); z.Click += (q, e) => Win.Zamknij(new[] { uch });
                Canvas.SetLeft(z, r.Right - d - 12); Canvas.SetTop(z, od + (gora - d) / 2); c.Children.Add(z); if (zewn) continue;
                // zwijanie: kawałek orbity z satelitą - program staje się satelitą na głównym ekranie
                var na = new Kolo(d, Kolo.TloProgram, Kolo.Linia);
                na.Content = ZnakZwin(); System.Windows.Automation.AutomationProperties.SetName(na, Tr("Zwiń na orbitę")); na.ToolTip = Listwa.Dymek(Tr("Zwiń na orbitę")); na.Click += (q, e) => o.NaOrbite(uch); Canvas.SetLeft(na, r.Right - 2 * d - 20); Canvas.SetTop(na, od + (gora - d) / 2); c.Children.Add(na);
                // w róg Kosmosu: mały ekran z oknem w rogu
                var ro = new Kolo(d, Kolo.TloProgram, Kolo.Linia); var ek = new Grid { Width = 17, Height = 14 }; ek.Children.Add(new Rectangle { RadiusX = 3, RadiusY = 3, Stroke = Kolo.Napis, StrokeThickness = 2 }); ek.Children.Add(new Rectangle { Width = 6.5, Height = 5, RadiusX = 1.2, RadiusY = 1.2, Fill = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 3) });
                ro.Content = ek; System.Windows.Automation.AutomationProperties.SetName(ro, Tr("Małe okno w rogu")); ro.ToolTip = Listwa.Dymek(Tr("Małe okno w rogu Kosmosu")); double px = r.Right, py = r.Y + 10; ro.Click += (q, e) => WyborRogu(uch, px, py); Canvas.SetLeft(ro, r.Right - 3 * d - 28); Canvas.SetTop(ro, od + (gora - d) / 2); c.Children.Add(ro);
                // szybkie przyciski: ta sama błyskawica co w Kosmosie
                var bl = new Kolo(d, Kolo.TloProgram, Kolo.Linia); bl.Sama(PanelWindows.Obraz(Okno.ZnakBlysk, 0xFF5FE3C0), Tr("Szybkie przyciski"), d * 0.58); bl.ToolTip = Listwa.Dymek(Tr("Szybkie przyciski")); Canvas.SetLeft(bl, r.Right - 4 * d - 36); Canvas.SetTop(bl, od + (gora - d) / 2); c.Children.Add(bl);
                bl.Click += (q, e) => { if (o.SzybkieNad == uch) { ZwinSzybkie(bl); return; } o.SzybkieNad = uch; RozwinSzybkie(uch, r, bl, true); }; if (o.SzybkieNad == uch) otwarte = () => RozwinSzybkie(uch, r, bl, false);
            }
            otwarte?.Invoke();
        }
        internal static UIElement ZnakZwin() { var rys = new Grid { Width = 16, Height = 14 }; rys.Children.Add(new Path { Data = Geometry.Parse("M1,7 Q8,13.5 15,7"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); rys.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }); return rys; }

        // ---------- szybkie przyciski ----------
        Border szybkie; Canvas niebo; int szybkieNr; Kolo blysk; readonly System.Windows.Threading.DispatcherTimer szybkieZ = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; internal Border Szybkie => szybkie;
        void RozwinSzybkie(IntPtr h, Rect r, Kolo bl, bool wylot)
        {
            if (wybor != null) { c.Children.Remove(wybor); wybor = null; } if (szybkie != null) { c.Children.Remove(szybkie); c.Children.Remove(niebo); } int nr = ++szybkieNr; blysk = bl; bl.BorderBrush = Kolo.Mieta;
            // po kliknięciu nazwy mówią już co innego (zatrzymaj - włącz), więc rząd rysuje się od nowa; gdy czynność go zamknęła, znika
            var wr = o.RzadWOprawie(h, r.Width - 24, () => Dispatcher.BeginInvoke(new Action(() => { if (nr != szybkieNr) return; if (o.SzybkieNad == h) RozwinSzybkie(h, r, bl, false); else ZwinSzybkie(bl); }), System.Windows.Threading.DispatcherPriority.Background));
            var x = szybkie = new Border { CornerRadius = new CornerRadius(30), BorderThickness = new Thickness(1.5), Padding = new Thickness(14, 12, 14, 10), Background = Kolo.TloDymka, BorderBrush = Kolo.Mieta, Child = wr }; double sz = wr.Width + 31; niebo = new Canvas { IsHitTestVisible = false };
            Canvas.SetLeft(x, Math.Max(r.X + 8, r.Right - sz - 12)); Canvas.SetTop(x, r.Y + 10); c.Children.Add(x); c.Children.Add(niebo); c.UpdateLayout(); if (wylot) { Dzwiek.Graj("menu"); Okno.Lot(x, niebo, c, wr.Children.OfType<Panel>().ToList(), Srodek(bl), true, () => nr == szybkieNr, () => { }); }
            x.MouseEnter += (s, e) => szybkieZ.Stop(); x.MouseLeave += (s, e) => { szybkieZ.Stop(); szybkieZ.Start(); }; szybkieZ.Stop(); if (!x.IsMouseOver) { szybkieZ.Interval = TimeSpan.FromSeconds(wylot ? 3 : 1.5); szybkieZ.Start(); }
        }
        Point Srodek(Kolo k) => new Point(Canvas.GetLeft(k) + k.D / 2, Canvas.GetTop(k) + k.D / 2);
        void ZwinSzybkie(Kolo bl)
        {
            szybkieZ.Stop(); o.SzybkieNad = IntPtr.Zero; bl.BorderBrush = Kolo.Linia; if (szybkie == null) return; int nr = ++szybkieNr; var x = szybkie; var n = niebo; szybkie = null; n.Children.Clear(); x.IsHitTestVisible = false; Okno.Lot(x, n, c, ((WrapPanel)x.Child).Children.OfType<Panel>().ToList(), Srodek(bl), false, () => true, () => { c.Children.Remove(x); c.Children.Remove(n); });
        }

        // „W który róg lecimy?”: mały obraz ekranu z czterema rogami; zajęty mówi, kto tam jest (tamten zwinie się na orbitę). Drugie kliknięcie przycisku albo zjechanie myszą zamyka
        Border wybor; internal Border Wybor => wybor;
        void WyborRogu(IntPtr h, double prawo, double gora)
        {
            if (szybkie != null) ZwinSzybkie(blysk); if (wybor != null) { c.Children.Remove(wybor); wybor = null; return; } const double w = 440, wy = 280; var sp = new StackPanel(); var t = Kolo.T(Tr("W który róg lecimy?"), 19); t.Margin = new Thickness(0, 10, 0, 10); sp.Children.Add(t); var g = new Grid { Width = w - 40, Height = wy - 76 };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = Kolo.TloPola, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }); g.Children.Add(new Ellipse { Width = 96, Height = 96, Fill = Kolo.Kula(), IsHitTestVisible = false });
            for (int i = 0; i < Okno.NazwyRogow.Length; i++)
            {
                int nr = i; var kto = o.KtoWRogu(i); var b = Okno.Przycisk("", 14, () => { c.Children.Remove(wybor); wybor = null; o.DoRogu(h, nr); }, false); var tx = Kolo.T(Tr(Okno.NazwyRogow[i]), 14); var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; st.Children.Add(tx); if (kto != null) st.Children.Add(new Przewijany(Kolo.T(Tr("teraz: ") + kto, 11.5, FontWeights.Normal, Kolo.Szary), 116));
                b.Content = st; b.Width = 140; b.Height = 60; b.Padding = new Thickness(8, 0, 8, 0); b.Margin = new Thickness(12); b.HorizontalAlignment = i >= Okno.PrawyDolny ? HorizontalAlignment.Right : HorizontalAlignment.Left; b.VerticalAlignment = i == Okno.LewyGorny || i == Okno.PrawyGorny ? VerticalAlignment.Top : VerticalAlignment.Bottom; System.Windows.Automation.AutomationProperties.SetName(b, Tr(Okno.NazwyRogow[i])); g.Children.Add(b);
            }
            sp.Children.Add(g); var x = wybor = new Border { Width = w, Height = wy, CornerRadius = new CornerRadius(28), Background = Kolo.TloDymka, BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Child = sp }; Canvas.SetLeft(x, Math.Max(8, prawo - w - 12)); Canvas.SetTop(x, gora); c.Children.Add(x);
            var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; x.MouseEnter += (s, e) => z.Stop(); x.MouseLeave += (s, e) => z.Start(); z.Tick += (s, e) => { z.Stop(); if (wybor == x) { c.Children.Remove(x); wybor = null; } }; z.Start();
        }
    }
}
