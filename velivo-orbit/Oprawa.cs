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

        internal struct Otwor { internal IntPtr H; internal Przestrzen.Prostokat P; internal string Tytul; internal bool Teraz, Wlasne, Stala, Przypiete; internal double Rog; }
        readonly Okno o; readonly DrugiEkran druga; Przestrzen P => druga?.P ?? o.P; readonly double rog; readonly Canvas c = new Canvas(); IntPtr ja; internal IntPtr Uchwyt => ja; string stan = "", gdzie = ""; double poleL, poleT, skalaO = 1;
        internal static readonly Brush Obwod = Zamroz(new LinearGradientBrush(Color.FromRgb(0x7C, 0x5C, 0xFF), Color.FromRgb(0x2E, 0xD3, 0xC6), 0));
        static Brush Zamroz(Brush b) { b.Freeze(); return b; }

        // rog = zaokrąglenie zewnętrznego brzegu; mała oprawa (pytania programów) ma też zaokrąglony zewnętrzny brzeg
        internal Oprawa(Okno o, double rog, DrugiEkran druga = null)
        {
            this.o = o; this.druga = druga; this.rog = rog; Title = "Velivo Orbit – oprawa"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; Content = c;
            szybkieZ.Tick += (s, e) => { szybkieZ.Stop(); if (szybkie != null) ZwinSzybkie(blysk); }; Closed += (s, e) => { CompositionTarget.Rendering -= Gotowa; ZamknijRzad(); ZamknijOkienko(); }; Ciagniecie();
            SourceInitialized += (s, e) => { ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80); };
        }

        // pole = cała oprawa, otwory = programy (punkty ekranu), skala monitora
        internal void Pokaz(Przestrzen.Prostokat pole, List<Otwor> otwory, double skala, bool zewnetrznyRog, ImageSource ikona)
        {
            programy = otwory.Select(x => x.H).ToList();
            // samo przesunięcie nie rysuje niczego od nowa
            var nowy = pole.W + "," + pole.H + "," + skala + Kolo.Jasny + o.Nagrywa + o.Pulpit.Ile + o.DwaEkrany + (Obie ? "#" + o.Pulpit.Teraz + string.Join("/", Enumerable.Range(0, 2).Select(q => o.Pulpit.Nazwa(o.PulpitStrony(q)) + string.Join(",", P.NaPulpicieStrony(q).Select(Win.Tytul)))) : "") + string.Join("|", otwory.Select(x => x.H + ":" + (x.P.L - pole.L) + "," + (x.P.T - pole.T) + "," + x.P.W + "," + x.P.H + x.Tytul + x.Teraz + x.Wlasne + x.Przypiete + x.Rog)) + (ikona != null); var tu = pole.L + "," + pole.T; bool byla = IsVisible, inna = nowy != stan || tu != gdzie; gdzie = tu; poleL = pole.L; poleT = pole.T;
            if (nowy != stan) { stan = nowy; Rysuj(pole, otwory, skala, zewnetrznyRog, ikona); Width = pole.W / skala; Height = pole.H / skala; }
            if (!byla) { naMiejsce = pole; klatek = 0; Left = pole.L / skala; Top = -30000; Show(); CompositionTarget.Rendering -= Gotowa; CompositionTarget.Rendering += Gotowa; }   // od razu, bez rozjaśniania: to okno na cały ekran i każda klatka kosztowała tyle co cały ekran
            // na wierzch tylko, gdy trzeba - inaczej co chwilę zasłaniałaby widżety i inne rzeczy „zawsze na wierzchu”
            if (naMiejsce != null) naMiejsce = pole; else if (inna || Spadla || otwory.Any(x => Przestrzen.Nad(x.H, ja))) SetWindowPos(ja, NadCzym, pole.L, pole.T, pole.W, pole.H, 0x10);
        }
        // pytanie programu (na przykład „Zapisz jako”) bywa większe od samego programu; jego ramka schodzi wtedy pod to pytanie, a po zamknięciu wraca na wierzch (nagranie właściciela 2026-12-28: ramka Claude z przyciskami leżała na oknie zapisu)
        IntPtr podTym; List<IntPtr> programy = new List<IntPtr>(); IntPtr NadCzym { get { if (podTym != IntPtr.Zero && !Win.Istnieje(podTym)) podTym = IntPtr.Zero; return podTym != IntPtr.Zero ? podTym : new IntPtr(-1); } } bool Spadla => podTym == IntPtr.Zero && (GetWindowLong(ja, -20) & 0x8) == 0;
        internal void PodOknem(IntPtr h) { if (podTym == h && !Spadla && (h == IntPtr.Zero || !IsVisible || Przestrzen.Nad(h, ja) && !programy.Any(x => x != h && Przestrzen.Nad(x, ja)))) return; podTym = h; if (IsVisible && naMiejsce == null) SetWindowPos(ja, NadCzym, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
        internal void Nad(Oprawa x) { if (Widac && x.Widac && Przestrzen.Nad(x.ja, ja)) SetWindowPos(ja, NadCzym, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
        // schowane okno pamięta ostatni obraz i pokazane od razu na swoim miejscu przez moment miało starą ramkę (nagranie właściciela 2026-12-27). Rysuje się więc najpierw nad ekranem, a na miejsce trafia gotowe, po drugiej klatce
        Przestrzen.Prostokat? naMiejsce; int klatek; internal Action Stoi; internal bool Widac => IsVisible;
        void Gotowa(object s, EventArgs e) { if (++klatek < 3) return; CompositionTarget.Rendering -= Gotowa; if (naMiejsce is Przestrzen.Prostokat p && IsVisible) { naMiejsce = null; SetWindowPos(ja, NadCzym, p.L, p.T, p.W, p.H, 0x10); o.PrzypieteNadOprawa(this); Stoi?.Invoke(); } }
        // zamyka je tylko Orbit: polecenie zamknięcia z zewnątrz zostawiało działający program z zamkniętym oknem i przy następnej zmianie kończył się awarią (2026-12-28)
        bool wolnoZamknac; internal new void Close() { wolnoZamknac = true; base.Close(); } protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { if (!wolnoZamknac) e.Cancel = true; base.OnClosing(e); }
        internal void Schowaj() { podTym = IntPtr.Zero; if (!IsVisible) return; ZamknijOkienko(); if (szybkie != null) { o.SzybkieNad = IntPtr.Zero; stan = ""; } ZamknijRzad(); naMiejsce = null; CompositionTarget.Rendering -= Gotowa; Hide(); }

        readonly List<(Kolo wroc, Kolo dalej, IntPtr h)> strzalki = new List<(Kolo, Kolo, IntPtr)>();
        internal void Kroki() { foreach (var (ws, da, h) in strzalki) o.UstawStrzalki(ws, da, P.Strona(h)); }

        void Rysuj(Przestrzen.Prostokat pole, List<Otwor> otwory, double s, bool zewn, ImageSource ikona)
        {
            c.Children.Clear(); strzalki.Clear(); wybor = null; skalaO = s; Action otwarte = null; double W = pole.W / s, H = pole.H / s; Geometry g = zewn ? new RectangleGeometry(new Rect(0, 0, W, H), rog + 10, rog + 10) : new RectangleGeometry(new Rect(0, 0, W, H));
            Rect R(Otwor x) => new Rect((x.P.L - pole.L) / s, (x.P.T - pole.T) / s, x.P.W / s, x.P.H / s);
            // program w swojej wielkości dostaje kadłub dookoła, a dalej jest tło (albo nic, gdy widać planety)
            var kadluby = otwory.Where(x => x.Wlasne).Select(x => { var r = R(x); return (Geometry)new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(r.X - 8, r.Y - 46, r.Width + 16, r.Height + 54), rog, rog), new RectangleGeometry(r, x.Rog, x.Rog)); }).ToList(); bool samKadlub = kadluby.Count > 0 && W < otwory[0].P.W / s + 40;
            foreach (var x in otwory) g = new CombinedGeometry(GeometryCombineMode.Exclude, g, new RectangleGeometry(R(x), x.Rog, x.Rog)); g.Freeze();
            if (!samKadlub) c.Children.Add(new Path { Data = g, Fill = Kolo.Tapeta() }); foreach (var k in kadluby) { k.Freeze(); c.Children.Add(new Path { Data = k, Fill = Kolo.Kadlub }); }
            if (!zewn && Obie) Polowy(pole, s);
            // pasek z nazwą z tego samego szkła co przyciski
            foreach (var x in otwory.Where(x => x.Wlasne)) { var r = R(x); var b = new Border { Width = r.Width + 16, Height = 46, CornerRadius = new CornerRadius(rog, rog, 0, 0), Background = Kolo.TloDymka }; Canvas.SetLeft(b, r.X - 8); Canvas.SetTop(b, r.Y - 46); c.Children.Add(b); }
            if (zewn) c.Children.Add(new Rectangle { Width = W, Height = H, RadiusX = rog + 10, RadiusY = rog + 10, Stroke = Kolo.Linia, StrokeThickness = 1 });
            foreach (var x in otwory)
            {
                var r = R(x); bool wl = x.Wlasne; if (wl) { var ka = new Rectangle { Width = r.Width + 16, Height = r.Height + 54, RadiusX = rog, RadiusY = rog, Stroke = Obwod, StrokeThickness = 2.5, IsHitTestVisible = false }; Canvas.SetLeft(ka, r.X - 8); Canvas.SetTop(ka, r.Y - 46); c.Children.Add(ka); } var ob = new Rectangle { Width = r.Width + 4, Height = r.Height + 4, RadiusX = x.Rog + 2, RadiusY = x.Rog + 2, Stroke = x.Teraz && !wl ? Obwod : Kolo.Linia, StrokeThickness = x.Teraz && !wl ? 2.5 : 1.5, IsHitTestVisible = false }; Canvas.SetLeft(ob, r.X - 2); Canvas.SetTop(ob, r.Y - 2); c.Children.Add(ob);
                double od = wl ? r.Y - 44 : otwory.Where(q => q.H != x.H && q.P.B <= x.P.T).Where(q => q.P.L < x.P.R && q.P.R > x.P.L).Select(q => R(q).Bottom + 3).DefaultIfEmpty(P.WOba(x.H) ? r.Y - 42 : 0).Max(), gora = Math.Max(30, r.Y - od - 4), d = Math.Min(34, gora - 6); var uch = x.H; bool waskie = r.Width < 540 || r.Height < 300;
                if (wl && !zewn && P.Ustawialne(uch)) { var za = new Border { Width = r.Width + 16, Height = 46, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.SizeAll }; Canvas.SetLeft(za, r.X - 8); Canvas.SetTop(za, r.Y - 46); za.MouseLeftButtonDown += (q, e) => { e.Handled = true; Chwyc(uch); }; c.Children.Add(za); if (!x.Stala) Brzegi(uch, new Rect(r.X - 8, r.Y - 46, r.Width + 16, r.Height + 54)); }
                // od prawej: zamknij, wielkość, zwiń, róg, szybkie; od lewej: głośność, aparat, pinezka (właściciel 2026-12-27)
                int np = 0, nl = 0; double szNapisu = 0; void Poloz(FrameworkElement k, double lewy) { Canvas.SetLeft(k, lewy); Canvas.SetTop(k, od + (gora - d) / 2); c.Children.Add(k); } void Prawy(Kolo k) => Poloz(k, r.Right - 12 - d - szNapisu - np++ * (d + 8)); void Lewy(Kolo k) => Poloz(k, r.X + 12 + nl++ * (d + 8));
                // tytuł na środku okna, a gdy zawadzałby o przyciski - na środku miejsca między nimi
                void Napis1()
                {
                    double L = 12 + nl * (d + 8) + 6, Pr = 12 + szNapisu + np * (d + 8) + 6, wolne = r.Width - L - Pr; bool zn = x.Teraz ? ikona != null : !zewn; if (wolne < 60) return; var t = Kolo.T(x.Tytul, 15.5); t.VerticalAlignment = VerticalAlignment.Center; var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                    if (zn) { var i = new Image { Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0) }; i.Source = x.Teraz ? ikona : o.IkonaProgramu(Win.Program(uch), q => i.Source = q); RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); sp.Children.Add(i); } sp.Children.Add(new Przewijany(t, wolne - (zn ? 29 : 0)));
                    sp.Measure(new Size(double.PositiveInfinity, gora)); double bok = Math.Max(L, Pr); bool srodek = sp.DesiredSize.Width <= r.Width - 2 * bok; var gr = new Grid { Width = srodek ? r.Width - 2 * bok : wolne, Height = gora, IsHitTestVisible = false }; gr.Children.Add(sp); Canvas.SetLeft(gr, r.X + (srodek ? bok : L)); Canvas.SetTop(gr, od); c.Children.Add(gr);
                }
                Kolo G(string opis, UIElement znak, Action a) { var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Content = znak, ToolTip = Listwa.Dymek(opis) }; System.Windows.Automation.AutomationProperties.SetName(k, opis); k.Click += (q, e) => a(); return k; }
                Kolo Z(string opis, string znak, double ile, Action a) { var k = G(opis, null, a); k.Sama(PanelWindows.Obraz(znak, 0xFF5FE3C0), opis, d * ile); return k; }
                Prawy(G(Tr("Zamknij ten program"), Okno.Krzyzyk(), () => o.ZamknijOkno(uch)));
                if (P.WParze(uch) && !x.Teraz) { Prawy(G(Tr("Zwiń na orbitę"), ZnakZwin(), () => o.NaOrbite(uch))); Napis1(); continue; }   // w „Obok” pełny zestaw jest raz, nad programem, w którym się pracuje; drugi ma tytuł, „Zwiń” i „Zamknij” dla siebie (właściciel 2026-12-29)
                if (zewn) { Napis1(); continue; }
                if (!x.Stala && !P.WOba(uch) && !P.WParze(uch)) Prawy(Z(Tr(wl ? "Na cały ekran" : "Oryginalna wielkość"), wl ? "M4,9 V4 H9 M4,4 L10,10 M20,15 V20 H15 M20,20 L14,14" : "M10,4 V10 H4 M10,10 L4,4 M14,20 V14 H20 M14,14 L20,20", 0.56, () => o.ZmienWielkosc(uch)));
                // drugi ekran: z napisem, gdy jest na niego miejsce
                if (o.DwaEkrany && !x.Przypiete && P.Ustawialne(uch) && r.Width >= 420)
                {
                    bool wLewo = o.WLewo(uch); const string opis = "Przenosi okno na drugi ekran. Program działa dalej"; if (r.Width < 900) { var k2 = Z(Tr("Na drugi ekran"), Okno.ZnakEkranow, 0.6, () => o.NaDrugiEkran(uch)); k2.ToolTip = Listwa.Dymek(Tr("Na drugi ekran") + "\n" + Tr(opis)); Prawy(k2); }
                    else { var b2 = Okno.Przycisk("", 14, () => o.NaDrugiEkran(uch), false); var ns = new StackPanel { Orientation = Orientation.Horizontal }; var nt = Kolo.T(Tr("Na drugi ekran"), 14); nt.Margin = new Thickness(wLewo ? 9 : 0, 0, wLewo ? 0 : 9, 0); ns.Children.Add(nt); ns.Children.Insert(wLewo ? 0 : 1, Pasek.Strzalka(wLewo)); b2.Content = ns; b2.Height = d; b2.Padding = new Thickness(14, 0, 14, 1); b2.ToolTip = Listwa.Dymek(Tr(opis)); System.Windows.Automation.AutomationProperties.SetName(b2, Tr("Na drugi ekran")); b2.Measure(new Size(400, d)); double sz2 = b2.DesiredSize.Width; Poloz(b2, r.Right - 12 - np * (d + 8) - sz2); szNapisu = sz2 + 8; }
                }
                // zwijanie: kawałek orbity z satelitą - program staje się satelitą na głównym ekranie
                Prawy(G(Tr("Zwiń na orbitę"), ZnakZwin(), () => o.NaOrbite(uch))); Lewy(PrzyciskGlosu(uch, Z));
                bool mini = r.Width < 420; if (!mini) Lewy(PrzyciskAparatu(uch, x.P, Z));
                if (druga == null && (!mini || x.Przypiete) && P.Ustawialne(uch) && !P.WParze(uch) && !P.WOba(uch)) { var pi = Z(Tr(x.Przypiete ? "Odepnij: okno nie będzie już zawsze na wierzchu" : "Przypnij: okno zostanie zawsze na wierzchu"), "M8.5,4 H15.5 M10,4 V10 L7,13.5 H17 L14,10 V4 M12,13.5 V20.5", 0.6, () => o.Przypnij(uch)); if (x.Przypiete) { pi.BorderBrush = Kolo.Mieta; pi.Tag = 3.0; } Lewy(pi); }
                if (druga == null && r.Width >= 480) Lewy(PrzyciskNarzedzi(uch, r.X)); if (!mini && !x.Przypiete && P.Ustawialne(uch)) Lewy(PrzyciskZwykly(uch, Z)); if (druga != null || x.Przypiete || waskie) { Napis1(); continue; }   // na wąskim oknie nie ma miejsca na więcej
                // w róg Kosmosu: mały ekran z oknem w rogu
                var ek = new Grid { Width = 17, Height = 14 }; ek.Children.Add(new Rectangle { RadiusX = 3, RadiusY = 3, Stroke = Kolo.Napis, StrokeThickness = 2 }); ek.Children.Add(new Rectangle { Width = 6.5, Height = 5, RadiusX = 1.2, RadiusY = 1.2, Fill = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 3) });
                double px = r.Right, py = r.Y + 10; var ro = G(Tr("Iluminator w rogu"), ek, () => WyborRogu(uch, px, py)); ro.ToolTip = Listwa.Dymek(Tr("Iluminator w rogu") + "\n" + Tr("Małe okno w rogu Kosmosu")); Prawy(ro);
                if (o.PulpityNaWierzchu && !P.WParze(uch) && r.Width >= 620) Prawy(PrzyciskPulpitu(uch, Z));
                // szybkie przyciski: ta sama błyskawica co w Kosmosie
                var bl = new Kolo(d, Kolo.TloProgram, Kolo.Linia); bl.Sama(PanelWindows.Obraz(Okno.ZnakBlysk, 0xFF5FE3C0), Tr("Szybkie przyciski"), d * 0.58); bl.ToolTip = Listwa.Dymek(Tr("Szybkie przyciski")); Prawy(bl);
                // przed błyskawicą Kosmos i te same strzałki co w Sterach (właściciel 2026-12-28); na węższym oknie miejsce należy do tytułu
                if (r.Width >= 700) { var da = G(Tr("Dalej"), Pasek.Strzalka(false), () => o.Kroczek(1, P.Strona(uch))); var ws = G(Tr("Wróć"), Pasek.Strzalka(true), () => o.Kroczek(-1, P.Strona(uch))); Prawy(da); Prawy(ws); strzalki.Add((ws, da, uch)); Prawy(Okno.PrzyciskKosmosu(d, () => o.KosmosTutaj(uch))); } Napis1();
                bl.MouseEnter += (q, e) => { if (okno == null) (okno = new OknoSzybkich()).Przygotuj(poleL, poleT); };   // okienko powstaje przy najechaniu, więc po kliknięciu przyciski ruszają od razu
                bl.Click += (q, e) => { if (o.SzybkieNad == uch) { ZwinSzybkie(bl); return; } o.SzybkieNad = uch; RozwinSzybkie(uch, r, bl, true); }; if (o.SzybkieNad == uch) otwarte = () => { if (szybkie == null || okno?.IsVisible != true || rzadPrzy != r) RozwinSzybkie(uch, r, bl, false); else { blysk = bl; bl.BorderBrush = Kolo.Mieta; } };   // sam tytuł się zmienił - rząd zostaje, jak stoi, także w locie
            }
            Kroki(); if (otwarte != null) otwarte(); else if (szybkie != null) { szybkie = null; szybkieNr++; szybkieZ.Stop(); okno?.Hide(); }
        }
        // ---------- dwa pulpity obok siebie ----------
        bool Obie => druga == null && P?.Oba == true;
        // ramka połowy, nazwa jej pulpitu i „tylko ten pulpit”: tak samo nad programami i nad Kosmosem
        internal const double WysNaglowka = 56;
        // rząd przycisków nad programem na połowie ekranu: wielkość kółek i ich górna krawędź; Kosmos na drugiej połowie bierze te same liczby
        internal const double PrzyciskPolowy = 32, RzadPolowy = 69;
        internal static void Naglowek(Okno o, Canvas c, int i, Rect r)
        {
            int nr = i, pu = o.PulpitStrony(i); bool tu = o.Pulpit.Teraz == pu; var ra = new Rectangle { Width = r.Width, Height = r.Height, RadiusX = 40, RadiusY = 40, Stroke = tu ? Kolo.Mieta : Kolo.Linia, StrokeThickness = tu ? 2.5 : 1.5, IsHitTestVisible = false }; Canvas.SetLeft(ra, r.X); Canvas.SetTop(ra, r.Y); c.Children.Add(ra);
            // nazwa pulpitu: tu się pracuje
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(Pasek.ZnakNumeru(pu + 1)); var n = Kolo.T(o.Pulpit.Nazwa(pu), 16); n.Margin = new Thickness(9, 0, 0, 1); n.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(n); if (tu && r.Width >= 560) { var t = Kolo.T(Tr("tutaj pracujesz"), 13, FontWeights.Normal, Kolo.Mieta); t.Margin = new Thickness(10, 1, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(t); }
            var b = Okno.Przycisk("", 16, () => o.PracujNaStronie(nr), tu); b.Content = sp; b.Height = 44; b.MinWidth = 220; b.Padding = new Thickness(16, 0, 18, 0); b.ToolTip = Listwa.Dymek(Tr(tu ? "Tutaj otworzy się to, co teraz uruchomisz" : "Kliknij, żeby tu pracować")); System.Windows.Automation.AutomationProperties.SetName(b, o.Pulpit.Nazwa(pu)); b.Measure(new Size(r.Width - 130, 44)); Canvas.SetLeft(b, r.X + (r.Width - b.DesiredSize.Width) / 2); Canvas.SetTop(b, r.Y + 8); c.Children.Add(b);
            var k = new Kolo(40, Kolo.TloProgram, Kolo.Linia); k.Sama(PanelWindows.Obraz("M4,9 V4 H9 M4,4 L10,10 M20,15 V20 H15 M20,20 L14,14", 0xFF5FE3C0), Tr("Tylko ten pulpit"), 22); k.ToolTip = Listwa.Dymek(Tr("Tylko ten pulpit")); k.Click += (z, e) => o.PrzejdzNaPulpit(pu); Canvas.SetLeft(k, r.Right - 58); Canvas.SetTop(k, r.Y + 10); c.Children.Add(k);
        }
        void Polowy(Przestrzen.Prostokat pole, double s)
        {
            for (int i = 0; i < 2; i++)
            {
                if (i == P.KosmosTu) continue;   // tu widać Kosmos
                var q = P.Polowa(i); var r = new Rect((q.L - pole.L) / s, (q.T - pole.T) / s, q.W / s, q.H / s); Naglowek(o, c, i, r);
                var okna = P.NaPulpicieStrony(i); var wid = P.WidoczneStrony(i);
                if (wid.Count == 0) { var pu1 = Kolo.T(Tr(okna.Count > 0 ? "Okna tego pulpitu są zwinięte" : "Nic tu nie jest otwarte"), 20, FontWeights.Normal, Kolo.Szary); pu1.IsHitTestVisible = false; pu1.Measure(new Size(r.Width, 60)); Canvas.SetLeft(pu1, r.X + (r.Width - pu1.DesiredSize.Width) / 2); Canvas.SetTop(pu1, r.Y + r.Height / 2 - 14); c.Children.Add(pu1); }
                if (okna.Count <= wid.Count) continue;
                // pozostałe okna tego pulpitu: jedno kliknięcie zmienia to, co widać; czego nie da się pokazać z nazwą, zostaje samą ikoną
                double miejsce = r.Width - 60, naJedno = Math.Min(190, miejsce / okna.Count - 8); var rz = new StackPanel { Orientation = Orientation.Horizontal }; int ile = Math.Max(1, (int)(miejsce / 52)); bool nazwy = naJedno >= 96;
                foreach (var h in okna.OrderBy(x => x.ToInt64()).Take(ile))
                {
                    var hh = h; bool wi = wid.Contains(h); var im = new Image { Width = 24, Height = 24 }; im.Source = o.IkonaProgramu(Win.Program(h), z => im.Source = z); var w = new StackPanel { Orientation = Orientation.Horizontal }; w.Children.Add(im); if (nazwy) { var pz = new Przewijany(Kolo.T(Win.Tytul(h), 14), naJedno - 64) { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; w.Children.Add(pz); }
                    var g = Okno.Przycisk("", 14, () => o.IdzDo(hh), false); g.Content = w; g.Height = 42; g.Margin = new Thickness(4, 0, 4, 0); g.Padding = new Thickness(nazwy ? 14 : 9, 0, nazwy ? 14 : 9, 0); if (wi) g.BorderBrush = Kolo.Mieta; g.ToolTip = Listwa.Dymek(Win.Tytul(h)); System.Windows.Automation.AutomationProperties.SetName(g, Win.Tytul(h)); rz.Children.Add(g);
                }
                rz.Measure(new Size(double.PositiveInfinity, 60)); Canvas.SetLeft(rz, r.X + (r.Width - rz.DesiredSize.Width) / 2); Canvas.SetTop(rz, r.Bottom - 58); c.Children.Add(rz);
            }
        }
        internal static UIElement ZnakZwin() { var rys = new Grid { Width = 16, Height = 14 }; rys.Children.Add(new Path { Data = Geometry.Parse("M1,7 Q8,13.5 15,7"), Stroke = Kolo.Napis, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); rys.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = Kolo.Mieta, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }); return rys; }

        // ---------- przesuwanie ----------
        // chwyt trzyma płótno, a nie pasek: oprawa w trakcie ruchu może się przerysować. Program i oprawa jadą razem, bez rysowania od nowa
        [StructLayout(LayoutKind.Sequential)] struct Punkt { internal int X, Y; } [DllImport("user32.dll")] static extern bool GetCursorPos(out Punkt p);
        IntPtr ciagniony; Punkt chwyt; Przestrzen.Prostokat chwytP; bool jedzie;
        int bok, krokT; (int, int, int, int) granice;   // przeciągany brzeg albo róg; 0 = całe okno
        void Chwyc(IntPtr h, int ktory = 0, System.Windows.Input.Cursor kursor = null) { if (!GetCursorPos(out chwyt)) return; ciagniony = h; bok = ktory; if (bok != 0) granice = P.Dopuszcza(h); chwytP = P.Pole(h); jedzie = false; c.Cursor = kursor; c.CaptureMouse(); }
        // brzegi i rogi kadłuba, za które zmienia się wielkość; leżą na samej ramce, więc nie zabierają kliknięć programowi
        void Brzegi(IntPtr h, Rect r)
        {
            void Pas(double x, double y, double w, double wy, int ktory, System.Windows.Input.Cursor k) { var b = new Border { Width = Math.Max(0, w), Height = Math.Max(0, wy), Background = Brushes.Transparent, Cursor = k }; Canvas.SetLeft(b, x); Canvas.SetTop(b, y); b.MouseLeftButtonDown += (q, e) => { e.Handled = true; Chwyc(h, ktory, k); }; c.Children.Add(b); }
            const double g = 8, n = 28; int L = Przestrzen.Lewy, T = Przestrzen.Gorny, P = Przestrzen.Prawy, D = Przestrzen.Dolny; var ns = System.Windows.Input.Cursors.SizeNS; var we = System.Windows.Input.Cursors.SizeWE; var nw = System.Windows.Input.Cursors.SizeNWSE; var ne = System.Windows.Input.Cursors.SizeNESW;
            Pas(r.X + n, r.Y, r.Width - 2 * n, 6, T, ns); Pas(r.X + n, r.Bottom - g, r.Width - 2 * n, g, D, ns); Pas(r.X, r.Y + n, g, r.Height - 2 * n, L, we); Pas(r.Right - g, r.Y + n, g, r.Height - 2 * n, P, we);
            Pas(r.X, r.Y, n, 6, L | T, nw); Pas(r.X, r.Y, g, n, L | T, nw); Pas(r.Right - n, r.Y, n, 6, P | T, ne); Pas(r.Right - g, r.Y, g, n, P | T, ne); Pas(r.X, r.Bottom - g, n, g, L | D, ne); Pas(r.X, r.Bottom - n, g, n, L | D, ne); Pas(r.Right - n, r.Bottom - g, n, g, P | D, nw); Pas(r.Right - g, r.Bottom - n, g, n, P | D, nw);
        }
        void Rozciagaj(int dx, int dy) { var p = chwytP; if ((bok & Przestrzen.Lewy) != 0) p.L += dx; if ((bok & Przestrzen.Prawy) != 0) p.R += dx; if ((bok & Przestrzen.Gorny) != 0) p.T += dy; if ((bok & Przestrzen.Dolny) != 0) p.B += dy; P.Rozciagnij(ciagniony, p, bok, granice); o.OprawOkno(ciagniony); }
        void Ciagniecie()
        {
            c.MouseMove += (s, e) =>
            {
                if (ciagniony == IntPtr.Zero || P == null || !GetCursorPos(out var k)) return; int dx = k.X - chwyt.X, dy = k.Y - chwyt.Y; if (!jedzie) { if (Math.Abs(dx) + Math.Abs(dy) < 6 * skalaO) return; jedzie = true; if (szybkie != null) ZwinSzybkie(blysk); ZamknijOkienko(); o.Przeciagaj(ciagniony, true); }
                if (bok != 0) { if (unchecked(Environment.TickCount - krokT) < 25) return; krokT = Environment.TickCount; Rozciagaj(dx, dy); return; }   // oprawa rysuje się od nowa, więc najwyżej 40 razy na sekundę
                Przesun(P.Przesun(ciagniony, chwytP.L + dx, chwytP.T + dy));
            };
            c.MouseLeftButtonUp += (s, e) => c.ReleaseMouseCapture(); c.LostMouseCapture += (s, e) => { var h = ciagniony; if (h != IntPtr.Zero && jedzie && bok != 0 && GetCursorPos(out var k)) Rozciagaj(k.X - chwyt.X, k.Y - chwyt.Y); ciagniony = IntPtr.Zero; bok = 0; c.Cursor = null; if (h != IntPtr.Zero && jedzie) o.Przeciagaj(h, false); jedzie = false; };
        }
        void Przesun(Przestrzen.Prostokat p) { int l = p.L - (int)Math.Round(8 * skalaO), t = p.T - (int)Math.Round(46 * skalaO); poleL = l; poleT = t; gdzie = l + "," + t; SetWindowPos(ja, IntPtr.Zero, l, t, 0, 0, 0x1 | 0x4 | 0x10); }   // 0x1 bez zmiany wielkości, 0x4 bez zmiany kolejności

        // ---------- głośność jednego programu ----------
        // pokrętło w osobnym okienku: oprawa małego okna jest za mała, żeby je zmieścić; znika chwilę po zjechaniu myszą
        System.Windows.Controls.Primitives.Popup okienko; System.Windows.Threading.DispatcherTimer okienkoZ; Pokretlo glos; IntPtr glosH; static readonly HashSet<string> gra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void ZamknijOkienko() { okienkoZ?.Stop(); glos = null; glosH = ulubH = aparatH = zwykleH = pulpitH = IntPtr.Zero; if (okienko == null) return; okienko.IsOpen = false; okienko.Child = null; okienko = null; }
        Kolo PrzyciskGlosu(IntPtr h, Func<string, string, double, Action, Kolo> Z)
        {
            // klik wycisza i przywraca, a pokrętło otwiera się po najechaniu, jak błyskawica (właściciel 2026-12-28); klik też je pokazuje, więc dotykiem i padem jest tak samo
            var prog = Win.Program(h); Kolo k = null; k = Z(Tr("Głośność tego programu"), ZnakGlosu, 0.62, () => Glos(prog, (v, c1) => { if (v < 0) { o.Powiedz(Tr("Ten program teraz nic nie gra")); return; } Wycisz(h, prog, k, !c1); if (glosH != h) PokazGlos(h, prog, k, v, !c1); }));
            void Stan(bool ma, bool c1) { k.Opacity = ma ? 1 : 0.45; Znak(k, ma && c1); k.ToolTip = Listwa.Dymek(Tr("Głośność tego programu") + "\n" + (ma ? OpisGlosu(c1) : Tr("Ten program teraz nic nie gra"))); } Stan(gra.Contains(prog), cicho.Contains(prog)); Glos(prog, (v, c1) => Stan(v >= 0, c1));
            k.MouseEnter += (s, e) => Glos(prog, (v, c1) => Stan(v >= 0, c1)); PoNajechaniu(k, () => glosH != h, () => Glos(prog, (v, c1) => { if (v >= 0 && glosH != h && k.IsMouseOver) PokazGlos(h, prog, k, v, c1); }));
            k.MouseWheel += (s, e) => { e.Handled = true; int o1 = e.Delta > 0 ? 5 : -5; if (glosH == h && glos != null) { glos.Ustaw(glos.Wartosc + o1, true); return; } Glos(prog, (v, c1) => { if (v < 0) { o.Powiedz(Tr("Ten program teraz nic nie gra")); return; } int n = Math.Max(0, Math.Min(100, v + o1)); if (glosH != h) PokazGlos(h, prog, k, v, c1); glos?.Ustaw(n, true); }); }; return k;
        }
        static readonly HashSet<string> cicho = new HashSet<string>(StringComparer.OrdinalIgnoreCase); internal const string ZnakCiszy = "M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15.5,9.5 L20.5,14.5 M20.5,9.5 L15.5,14.5"; internal const uint BarwaCiszy = 0xFFFF8F6B;
        internal static string OpisGlosu(bool c1) => Tr(c1 ? "Kliknij, żeby przywrócić dźwięk" : "Kliknij, żeby wyciszyć") + "\n" + Tr("Kółko myszy: głośniej, ciszej"); internal static void Znak(Kolo k, bool c1) => k.Obraz(c1 ? PanelWindows.Obraz(ZnakCiszy, BarwaCiszy) : PanelWindows.Obraz(ZnakGlosu, 0xFF5FE3C0));
        // samo przejechanie myszą po przyciskach nic nie otwiera
        internal static void PoNajechaniu(Kolo k, Func<bool> wolno, Action a) { var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); if (k.IsMouseOver && wolno()) a(); }); k.MouseEnter += (s, e) => { z.Stop(); z.Start(); }; k.MouseLeave += (s, e) => z.Stop(); k.Unloaded += (s, e) => z.Stop(); }
        void Wycisz(IntPtr h, string prog, Kolo k, bool tak)
        {
            if (tak) cicho.Add(prog); else cicho.Remove(prog); Znak(k, tak); k.ToolTip = Listwa.Dymek(Tr("Głośność tego programu") + "\n" + OpisGlosu(tak)); if (glosH == h && glos != null) glos.Cicho = tak; Sterowanie.Zadanie("cisza:" + prog, () => { if (!GlosProgramu.Wycisz(prog, tak)) Glos(prog, (v, c1) => { Znak(k, v >= 0 && c1); if (glosH == h && glos != null) glos.Cicho = c1; }); });
        }
        void Glos(string prog, Action<int, bool> wynik) => Sterowanie.Zadanie("glos:" + prog + wynik.GetHashCode(), () => { int v = -1; bool c1 = false; try { v = GlosProgramu.Glosnosc(prog); c1 = GlosProgramu.Wyciszony(prog); } catch (Exception ex) when (ex is COMException || ex is InvalidCastException) { } Dispatcher.BeginInvoke(new Action(() => { if (v >= 0) gra.Add(prog); else gra.Remove(prog); if (c1) cicho.Add(prog); else cicho.Remove(prog); wynik(v, c1); })); });   // bez karty dźwiękowej Windows nie ma czego podać
        void PokazGlos(IntPtr h, string prog, Kolo k, int v, bool c1)
        {
            ZamknijOkienko(); if (!IsVisible || !c.Children.Contains(k)) return; glosH = h; var g = glos = new Pokretlo(170, 100, 5, v, Kolo.Mieta, PanelWindows.Obraz("M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15,9.5 Q17,12 15,14.5", 0xFF5FE3C0), Tr("Głośność"), x => x + " %", true, null); g.Zmiana += (x, koniec) => Sterowanie.Zadanie("glosP:" + prog, () => GlosProgramu.Ustaw(prog, x)); g.Zmiana += (x, koniec) => { if (x > 0 && cicho.Remove(prog)) Znak(k, false); }; g.Cicho = c1; g.Glosniczek(() => Wycisz(h, prog, k, !g.Cicho)); if (k.ToolTip is ToolTip d) d.IsOpen = false;
            Okienko(g, poleL / skalaO + Srodek(k).X - g.Width / 2, k, () => g.Kreci);
        }
        // pod przyciskiem, chowa się samo chwilę po zjechaniu myszą
        void Okienko(FrameworkElement t, double lewy, Kolo k, Func<bool> trzyma)
        {
            (okienko, okienkoZ) = NoweOkienko(t, k, trzyma, z => { if (z == okienkoZ) ZamknijOkienko(); }); okienko.Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute; okienko.HorizontalOffset = lewy; okienko.VerticalOffset = poleT / skalaO + Srodek(k).Y + k.D / 2 + 2; okienko.IsOpen = true;
        }
        // to samo okienko mają przyciski w Kosmosie
        internal static (System.Windows.Controls.Primitives.Popup, System.Windows.Threading.DispatcherTimer) NoweOkienko(FrameworkElement t, FrameworkElement k, Func<bool> trzyma, Action<System.Windows.Threading.DispatcherTimer> zamknij)
        {
            var zeg = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) }; zeg.Tick += Dziennik.Pewnie(() => { zeg.Stop(); if (t.IsMouseOver || trzyma() || k.IsMouseOver) { zeg.Start(); return; } zamknij(zeg); }); zeg.Start();
            return (new System.Windows.Controls.Primitives.Popup { AllowsTransparency = true, StaysOpen = true, PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.Fade, Child = t }, zeg);
        }
        internal const string ZnakGlosu = "M4,9.5 H7.5 L12,5.5 V18.5 L7.5,14.5 H4 Z M15,9.5 Q17,12 15,14.5 M17.6,6.8 Q21.6,12 17.6,17.2", ZnakFoto = "M4.5,8 H8 L9.6,5.5 H14.4 L16,8 H19.5 A1.5,1.5 0 0 1 21,9.5 V17 A1.5,1.5 0 0 1 19.5,18.5 H4.5 A1.5,1.5 0 0 1 3,17 V9.5 A1.5,1.5 0 0 1 4.5,8 Z M15.2,13 A3.2,3.2 0 1 1 8.8,13 A3.2,3.2 0 1 1 15.2,13";

        // ---------- zdjęcie i nagrywanie ----------
        // pod aparatem wybór: zdjęcie okna albo nagranie całego ekranu; w trakcie nagrywania ta sama ikona to stop (właściciel 2026-12-27)
        IntPtr aparatH, zwykleH;
        // na inny pulpit: przy dwóch od razu, przy większej liczbie wybór (właściciel 2026-12-28)
        IntPtr pulpitH;
        Kolo PrzyciskPulpitu(IntPtr h, Func<string, string, double, Action, Kolo> Z)
        {
            Kolo k = null; k = Z(Tr("Na inny pulpit"), "M3,6 H11 V18 H3 Z M14,12 H21 M18,9 L21,12 L18,15", 0.6, () =>
            {
                if (pulpitH == h) { ZamknijOkienko(); return; } ZamknijOkienko(); if (k.ToolTip is ToolTip d) d.IsOpen = false; if (o.Pulpit.Ile < 3) { o.NaDrugiPulpit(h); return; } pulpitH = h; Dzwiek.Graj("menu"); var pl = WyborDwoch(ZamknijOkienko, o.DoWyboruPulpitu(Tr("Okno przejdzie tutaj, a program działa dalej"), i => o.OknoNaPulpit(h, i)));
                var ek = P.Ekran(); Okienko(pl, Math.Max(ek.L / skalaO, Math.Min(ek.R / skalaO - pl.Width, poleL / skalaO + Srodek(k).X - pl.Width / 2)), k, () => false);
            });
            k.ToolTip = Listwa.Dymek(Tr("Na inny pulpit") + "\n" + (o.Pulpit.Ile > 2 ? Tr("Wybierzesz, na który") : o.Pulpit.Ile == 2 ? Tr("Okno przejdzie tutaj: ") + o.Pulpit.Nazwa(1 - o.Pulpit.Gdzie(h)) : Tr("Powstanie drugi pulpit i okno przejdzie na niego"))); return k;
        }
        // zwykłe okno Windows: raz, dla tego jednego okna, albo dla programu do odwołania (właściciel 2026-12-27)
        const string ZnakOknaWindows = "M4,5 H20 V19 H4 Z M4,9.5 H20 M15,7.3 H17.5";
        Kolo PrzyciskZwykly(IntPtr h, Func<string, string, double, Action, Kolo> Z)
        {
            Kolo k = null; k = Z(Tr("Zwykłe okno Windows"), ZnakOknaWindows, 0.56, () =>
            {
                if (zwykleH == h) { ZamknijOkienko(); return; } ZamknijOkienko(); zwykleH = h; Dzwiek.Graj("menu"); if (k.ToolTip is ToolTip d) d.IsOpen = false; var pl = WyborDwoch(ZamknijOkienko, (Tr("Tylko raz"), Tr("Zwykłe okno, dopóki go nie zamkniesz"), "M12,4 A8,8 0 1 1 11.99,4 M10.3,10 L12.6,8.3 V16", () => o.ZwykleOkno(h, true, true)), (Tr("Do odwołania"), Tr("Ten program będzie się tak otwierał za każdym razem"), ZnakOknaWindows, () => o.ZwykleOkno(h, true)));
                var ek = P.Ekran(); Okienko(pl, Math.Max(ek.L / skalaO, Math.Min(ek.R / skalaO - pl.Width, poleL / skalaO + Srodek(k).X - pl.Width / 2)), k, () => false);
            });
            return k;
        }
        Kolo PrzyciskAparatu(IntPtr h, Przestrzen.Prostokat pole, Func<string, string, double, Action, Kolo> Z)
        {
            if (o.Nagrywa) { var st = Z(Tr("Zakończ nagrywanie"), Okno.ZnakStop, 0.6, o.PrzelaczNagrywanie); st.Obraz(PanelWindows.Obraz(Okno.ZnakStop, 0xFFFF6B6B)); st.BorderBrush = Kolo.B(0xFFFF6B6B); st.Tag = 2.5; return st; }
            Kolo k = null; k = Z(Tr("Zdjęcie albo nagranie"), ZnakFoto, 0.6, () =>
            {
                if (aparatH == h) { ZamknijOkienko(); return; } ZamknijOkienko(); aparatH = h; Dzwiek.Graj("menu"); if (k.ToolTip is ToolTip d) d.IsOpen = false; var pl = o.WyborAparatu(ZamknijOkienko, () => o.ZdjecieOkna(h, pole));
                var ek = P.Ekran(); Okienko(pl, Math.Max(ek.L / skalaO, Math.Min(ek.R / skalaO - pl.Width, poleL / skalaO + Srodek(k).X - pl.Width / 2)), k, () => false);
            });
            return k;
        }

        internal static Canvas WyborDwoch(Action zamknij, params (string nazwa, string opis, string znak, Action a)[] co)
        {
            double kol = Math.Max(co.Length > 4 ? 104 : 122, co.Max(x => Okno.Szer(Kolo.T(x.nazwa, 13))) + 18); var s = new Size(co.Length * kol + 44, Okno.WpisH + 18); var pl = new Canvas { Width = s.Width + 24, Height = s.Height + 20 }; var kap = Okno.Kapsula(s); Canvas.SetLeft(kap, 12); Canvas.SetTop(kap, 6); pl.Children.Add(kap);
            void Wpis(int nr, string nazwa, string opis, string znak, Action a)
            {
                var p = new Point(12 + 22 + (nr + 0.5) * kol, 6 + 17 + Okno.WpisD / 2); var k = new Kolo(Okno.WpisD, Kolo.TloProgram, Kolo.Linia) { ToolTip = Listwa.Dymek(nazwa + "\n" + opis) }; k.Sama(PanelWindows.Obraz(znak, 0xFF5FE3C0), nazwa, Okno.WpisD * 0.56); k.Click += (q, e) => { zamknij(); a(); }; k.Postaw(pl, p);
                var t = new Przewijany(Kolo.T(nazwa, 13), kol - 8) { IsHitTestVisible = false }; t.Measure(new Size(kol - 8, 40)); Canvas.SetLeft(t, p.X - t.DesiredSize.Width / 2); Canvas.SetTop(t, p.Y + Okno.WpisD / 2 + 7); pl.Children.Add(t);
            }
            for (int i = 0; i < co.Length; i++) Wpis(i, co[i].nazwa, co[i].opis, co[i].znak, co[i].a); return pl;
        }

        // ---------- narzędzia i ulubione ----------
        IntPtr ulubH; internal const string Skrzynka = "M4,9 H20 V19 A1,1 0 0 1 19,20 H5 A1,1 0 0 1 4,19 Z M9,9 V6 A1,1 0 0 1 10,5 H14 A1,1 0 0 1 15,6 V9 M4,13.5 H10 M14,13.5 H20 M10,12 H14 V15 H10 Z";
        Kolo PrzyciskNarzedzi(IntPtr h, double lewy)
        {
            var k = new Kolo(34, Kolo.TloProgram, Kolo.Linia); k.Sama(PanelWindows.Obraz(Skrzynka, 0xFFFFD36B), Tr("Narzędzia pokładowe i ulubione"), 21); k.ToolTip = Listwa.Dymek(Tr("Narzędzia pokładowe i ulubione"));
            k.Click += (s, e) =>
            {
                if (ulubH == h) { ZamknijOkienko(); return; } ZamknijOkienko(); var ek = P.Ekran(); double W = ek.W / skalaO; var pl = new Canvas(); bool uklada = false; double x = Math.Max(ek.L / skalaO, Math.Min(ek.L / skalaO + W - o.SzerokoscOkienka(W - 24), poleL / skalaO + lewy - 12)); ulubH = h; Dzwiek.Graj("menu");
                o.RysujNarzedzia(pl, W - 24, new Point(poleL / skalaO + Srodek(k).X - x, 0), ZamknijOkienko, t => uklada = t); Okienko(pl, x, k, () => uklada);
            };
            return k;
        }

        // ---------- szybkie przyciski ----------
        // w osobnym, małym oknie: oprawa jest przezroczysta i wielka jak ekran, więc każda klatka meteorytów przerysowywała cały ekran i rząd się przycinał (właściciel 2026-12-25)
        OknoSzybkich okno; Border szybkie; Canvas niebo; int szybkieNr; Kolo blysk; Rect rzadPrzy; readonly System.Windows.Threading.DispatcherTimer szybkieZ = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; internal Border Szybkie => szybkie; internal Window OknoRzedu => okno;
        void RozwinSzybkie(IntPtr h, Rect r, Kolo bl, bool wylot)
        {
            if (wybor != null) { c.Children.Remove(wybor); wybor = null; } int nr = ++szybkieNr; blysk = bl; rzadPrzy = r; bl.BorderBrush = Kolo.Mieta; if (okno == null) okno = new OknoSzybkich();
            // po kliknięciu nazwy mówią już co innego (zatrzymaj - włącz), więc rząd rysuje się od nowa; gdy czynność go zamknęła, znika
            var wr = o.RzadWOprawie(h, r.Width - 24, () => Dispatcher.BeginInvoke(new Action(() => { if (nr != szybkieNr) return; if (o.SzybkieNad == h) RozwinSzybkie(h, r, blysk, false); else ZwinSzybkie(blysk); }), System.Windows.Threading.DispatcherPriority.Background));
            var x = szybkie = new Border { CornerRadius = new CornerRadius(30), BorderThickness = new Thickness(1.5), Padding = new Thickness(14, 12, 14, 10), Background = Kolo.TloDymka, BorderBrush = Kolo.Mieta, Child = wr }; niebo = new Canvas { IsHitTestVisible = false }; double sz = wr.Width + 31; x.Width = sz; x.Measure(new Size(sz, double.PositiveInfinity));
            // okno obejmuje rząd i błyskawicę, z której wylatują meteoryty
            var s0 = Srodek(bl); double x0 = Math.Max(r.X + 8, r.Right - sz - 12), y0 = r.Y + 10; var ob = new Rect(new Point(Math.Min(x0, s0.X - 24) - 8, s0.Y - 24), new Point(Math.Max(x0 + sz, s0.X + 24) + 8, y0 + x.DesiredSize.Height + 12)); Canvas.SetLeft(x, x0 - ob.X); Canvas.SetTop(x, y0 - ob.Y);
            okno.X0 = ob.X; okno.Y0 = ob.Y; okno.Postaw(x, niebo, new Rect(poleL + ob.X * skalaO, poleT + ob.Y * skalaO, ob.Width * skalaO, ob.Height * skalaO), ob.Size); if (wylot) { Dzwiek.Graj("menu"); Okno.Lot(x, niebo, okno.Plotno, wr.Children.OfType<Panel>().ToList(), new Point(s0.X - ob.X, s0.Y - ob.Y), true, () => nr == szybkieNr, () => { }); }
            x.MouseEnter += (s, e) => szybkieZ.Stop(); x.MouseLeave += (s, e) => { szybkieZ.Stop(); szybkieZ.Start(); }; szybkieZ.Stop(); if (!x.IsMouseOver) { szybkieZ.Interval = TimeSpan.FromSeconds(wylot ? 3 : 1.5); szybkieZ.Start(); }
        }
        Point Srodek(Kolo k) => new Point(Canvas.GetLeft(k) + k.D / 2, Canvas.GetTop(k) + k.D / 2);
        void ZwinSzybkie(Kolo bl)
        {
            szybkieZ.Stop(); o.SzybkieNad = IntPtr.Zero; bl.BorderBrush = Kolo.Linia; if (szybkie == null) return; int nr = ++szybkieNr; var x = szybkie; szybkie = null; niebo.Children.Clear(); x.IsHitTestVisible = false; var s0 = blysk == null ? new Point() : Srodek(blysk);
            Okno.Lot(x, niebo, okno.Plotno, ((WrapPanel)x.Child).Children.OfType<Panel>().ToList(), new Point(s0.X - okno.X0, s0.Y - okno.Y0), false, () => nr == szybkieNr, () => okno?.Hide());
        }
        void ZamknijRzad() { szybkieNr++; szybkieZ.Stop(); szybkie = null; okno?.Close(); okno = null; }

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

    // małe przezroczyste okno na rząd szybkich przycisków; nie zabiera klawiatury programowi
    sealed class OknoSzybkich : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);
        internal readonly Canvas Plotno = new Canvas(); internal double X0, Y0; IntPtr ja;
        internal OknoSzybkich()
        {
            Title = "Velivo Orbit – szybkie przyciski"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; Content = Plotno;
            SourceInitialized += (s, e) => { ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80); };
        }
        internal void Przygotuj(double x, double y) { Width = Height = 1; Show(); SetWindowPos(ja, new IntPtr(-1), (int)x, (int)y, 1, 1, 0x10); }
        internal void Postaw(Border rzad, Canvas niebo, Rect px, Size s) { Plotno.Children.Clear(); Plotno.Children.Add(rzad); Plotno.Children.Add(niebo); Width = s.Width; Height = s.Height; if (!IsVisible) Show(); SetWindowPos(ja, new IntPtr(-1), (int)Math.Round(px.X), (int)Math.Round(px.Y), (int)Math.Ceiling(px.Width), (int)Math.Ceiling(px.Height), 0x10); Plotno.UpdateLayout(); }
    }
}
