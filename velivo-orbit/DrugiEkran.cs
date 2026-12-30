using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🖥 drugi ekran (makieta zatwierdzona 2026-12-27: „Buduj wszystko”): to samo tło, okna w oprawie Orbit i małe Stery z programami tylko z tego ekranu.
    // Ma własną przestrzeń programów, więc powrót do Kosmosu na głównym ekranie niczego tu nie rusza - muzyka gra dalej
    sealed class DrugiEkran
    {
        const int BezAktywacji = 0x10, Narzedzie = 0x80, BezKlawiatury = 0x08000000;
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);

        readonly Okno o; internal readonly IntPtr Monitor; internal readonly int Nr; internal Przestrzen.Prostokat Pole { get; private set; } internal Przestrzen P { get; }
        readonly Window tlo; readonly IntPtr tloH; Window stery; IntPtr steryH; Oprawa oprawa, pytanie; MaleStery male; double skala = 1; int wys; bool pusty, gotowe; readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        internal DrugiEkran(Okno o, IntPtr monitor, Przestrzen.Prostokat pole, int nr, Func<IntPtr, int, Przestrzen> przestrzen)
        {
            this.o = o; Nr = nr; Monitor = monitor; Pole = pole; tlo = Nowe("Velivo Orbit – drugi ekran", false, out var h); tloH = h; HwndSource.FromHwnd(h).AddHook((IntPtr a, int m, IntPtr w, IntPtr l, ref bool ok) => { if (m != 0x21) return IntPtr.Zero; ok = true; return new IntPtr(3); });   // kliknięte tło nie wychodzi przed programy
            tlo.Show(); SetWindowPos(tloH, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); P = przestrzen(h, nr); Buduj(); P.Zmiana += Zmiana; P.Tyk += Tyk; P.Pusto += Nastepny; P.Nieposluszne += x => o.Powiedz(System.IO.Path.GetFileNameWithoutExtension(x) + Tr(" działa jako administrator, więc zostaje w swoim oknie")); zegar.Tick += Dziennik.Pewnie(() => { if (Przestrzen.NakladkaTeraz) return; P.Pilnuj(); Odswiez(); }); zegar.Start(); Nastepny(); gotowe = true; Zmiana();   // Stery na końcu, nad gotowym tłem
        }
        // okno od razu na swoim ekranie, żeby dostało jego skalę, zanim się narysuje
        Window Nowe(string tytul, bool wierzch, out IntPtr h)
        {
            var w = new Window { Title = tytul, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = wierzch, FontFamily = Kolo.Czcionka, Foreground = Kolo.Napis, UseLayoutRounding = true, WindowStartupLocation = WindowStartupLocation.Manual }; w.SetResourceReference(Control.BackgroundProperty, "Tapeta");
            h = new WindowInteropHelper(w).EnsureHandle(); Przestrzen.ZwykleOkno(h); SetWindowLong(h, -20, GetWindowLong(h, -20) | Narzedzie | (wierzch ? BezKlawiatury : 0)); Rozloz(h, Pole, false); return w;
        }
        static void Rozloz(IntPtr h, Przestrzen.Prostokat r, bool wierzch) { for (int i = 0; i < 2; i++) SetWindowPos(h, new IntPtr(-1), r.L, r.T, r.W, r.H, (uint)(BezAktywacji | (wierzch ? 0 : 0x4))); }   // drugi raz, bo przejście na ekran o innej skali samo zmienia wielkość okna
        // od nowa także po zmianie wyglądu
        internal void Buduj()
        {
            oprawa?.Close(); pytanie?.Close(); stery?.Close(); oprawa = new Oprawa(o, 28, this); pytanie = new Oprawa(o, 18, this); male = new MaleStery(o, this); stery = Nowe("Velivo Orbit – Stery drugiego ekranu", true, out steryH); stery.Content = male; Ustaw(Pole);
        }
        internal void Ustaw(Przestrzen.Prostokat pole)
        {
            Pole = pole; Rozloz(tloH, pole, false); skala = VisualTreeHelper.GetDpi(tlo).DpiScaleY; wys = Math.Max((int)Math.Round(Pasek.Wys * skala), P.PasekWindows()); P.Listwa(wys, skala); Zmiana();
        }
        bool Zajety => P.FilmNaCalymEkranie || P.PelneObce;
        void Zmiana()
        {
            if (!gotowe || Przestrzen.NakladkaTeraz) return; if (P.Biezacy != IntPtr.Zero) pusty = false; if (Zajety) { oprawa.Schowaj(); pytanie.Schowaj(); stery.Hide(); return; }
            var r = Pole; r.T = r.B - wys; if (!stery.IsVisible) stery.Show(); Rozloz(steryH, r, true); male.Szerokosc(r.W / skala); Opraw(); P.PasekPodListwe(steryH);
        }
        void Odswiez() { if (Zajety == stery.IsVisible) Zmiana(); else if (stery.IsVisible) { male.Odswiez(); Opraw(); } }
        void Tyk()
        {
            if (Przestrzen.NakladkaTeraz) return; var h = P.Teraz; if (h != IntPtr.Zero && !Win.Widoczne(h)) { Nastepny(); return; } if (Zajety == stery.IsVisible || stery.IsVisible && Przestrzen.Nad(tloH, steryH)) Zmiana(); else if (stery.IsVisible) P.PasekPodListwe(steryH); if (!pusty && P.Biezacy == IntPtr.Zero && !P.PelneObce) Nastepny(); if (stery.IsVisible) P.WidzetyNadStery();
        }
        // program zwinięty albo zamknięty: na wierzch wychodzi następny z tego ekranu, a gdy go nie ma - samo tło. Klawiatura zostaje tam, gdzie była
        void Nastepny() { if (P.Teraz != IntPtr.Zero && Win.Widoczne(P.Teraz)) return; var h = Win.Otwarte().FirstOrDefault(x => Win.Widoczne(x) && P.Tu(x) && !P.Zwykle(x)); if (h != IntPtr.Zero) P.Pokaz(h); if (h != IntPtr.Zero && P.Teraz == h) return; pusty = true; P.Kregi(); }
        internal void DoKosmosu() { Dzwiek.Graj("powrot"); pusty = true; tlo.Activate(); Win.WezKlawiature(tloH); P.Kregi(); }
        internal void Opraw()
        {
            var l = Zajety ? new List<Oprawa.Otwor>() : Listwa.Otwory(o, P); if (l.Count == 0) { oprawa.Schowaj(); pytanie.Schowaj(); return; } var e = Pole; e.B -= wys;
            oprawa.Pokaz(e, l, skala, false, o.IkonaProgramu(Win.Program(P.Teraz), i => Opraw())); Listwa.OprawPytanie(P, pytanie, skala, oprawa);
        }
        // dwa okna naraz, tak samo jak na głównym ekranie: najpierw jak mają stać, potem drugi program (właściciel 2026-12-28). Gdy otwarty jest tylko jeden inny, staje obok od razu
        internal void Obok() => male.Obok();
        internal void Ustaw(bool pion)
        {
            var h = P.Teraz; if (h == IntPtr.Zero) return; P.CzekajNaDrugi(h, pion); var inne = Win.Otwarte().Where(x => x != h && P.Tu(x) && Win.Widoczne(x) && !P.Zwykle(x)).ToList(); Dzwiek.Graj("odlozenie"); if (inne.Count == 1) { o.PokazProgram(inne[0]); return; } male.Odswiez(); o.CoTerazObok(pion, Tr(inne.Count == 0 ? "Przenieś na drugi ekran okno, które ma stanąć obok" : "Kliknij na dole drugiego ekranu program, który ma stanąć obok"), () => { P.NieCzekajNaDrugi(); male.Odswiez(); });
        }
        internal void Dzwonek() => male.Dzwonek();
        // odlaczony = ekranu już nie ma, więc okna zostają tam, gdzie przeniósł je Windows
        internal void Zamknij(bool odlaczony) { zegar.Stop(); P.Zmiana -= Zmiana; P.Tyk -= Tyk; P.Pusto -= Nastepny; if (odlaczony) P.Rozwiaz(); P.Dispose(); oprawa.Close(); pytanie.Close(); stery.Close(); tlo.Close(); }
    }

    // Kosmos, programy z tego ekranu, joystick, dzwonek i godzina
    sealed class MaleStery : Border
    {
        const double D = 46; readonly Okno o; readonly DrugiEkran e; readonly StackPanel kola = Rzad(), prawa = Rzad(), para = Rzad(); readonly Button kosmos, czas; readonly TextBlock godzina = Kolo.T("", 17); readonly KoloDzwonka dzwonek; readonly List<IntPtr> kolej = new List<IntPtr>(); string stan = ""; double szer;
        static StackPanel Rzad() => new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        internal MaleStery(Okno o, DrugiEkran e)
        {
            this.o = o; this.e = e; BorderThickness = new Thickness(0, 1, 0, 0); SetResourceReference(BorderBrushProperty, "Linia");
            kosmos = Okno.Przycisk(Tr("Kosmos"), 15, e.DoKosmosu, true); kosmos.Height = 44; kosmos.Padding = new Thickness(14, 0, 14, 1); kosmos.VerticalAlignment = VerticalAlignment.Center; kosmos.ToolTip = Listwa.Dymek(Tr("Odsłania Kosmos na tym ekranie. Nic się nie zamyka"));
            var reka = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; reka.Sama(Kolo.Rysunek("joystick"), Tr("Pod ręką"), 32); reka.ToolTip = Listwa.Dymek(Tr("Pod ręką: głośność, jasność, Wi-Fi i inne")); reka.Click += (s, a) => { o.DoKregow(); o.PodReka(IntPtr.Zero); }; reka.MouseWheel += (s, a) => o.GlosniejCiszej(a.Delta > 0 ? 4 : -4);
            dzwonek = new KoloDzwonka(o, () => { o.DoKregow(); o.OtworzPowiadomienia(); }); czas = Okno.Przycisk("", 17, () => { o.DoKregow(); o.Kalendarz(DateTime.Today); }, false); czas.Content = godzina; czas.Height = 48; czas.Padding = new Thickness(12, 0, 12, 1); czas.VerticalAlignment = VerticalAlignment.Center; czas.BorderBrush = czas.Background = Brushes.Transparent; czas.ToolTip = Listwa.Dymek(Tr("Kalendarz")); System.Windows.Automation.AutomationProperties.SetName(czas, Tr("Kalendarz"));
            prawa.Children.Add(para); prawa.Children.Add(reka); prawa.Children.Add(dzwonek); prawa.Children.Add(czas); var g = new Grid { Margin = new Thickness(14, 0, 14, 0) }; foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); kola.Margin = new Thickness(9, 0, 0, 0); Grid.SetColumn(kola, 1); Grid.SetColumn(prawa, 2); g.Children.Add(kosmos); g.Children.Add(kola); g.Children.Add(prawa); Child = g;
        }
        internal void Szerokosc(double w) { if (w != szer) { szer = w; stan = ""; } Odswiez(); }
        internal void Dzwonek() => dzwonek.Odswiez();
        internal void Odswiez()
        {
            var t = DateTime.Now.ToString("HH:mm"); if (godzina.Text != t) godzina.Text = t; var l = Win.Dzialajace().SelectMany(x => x.Value.Select(h => (h, prog: x.Key))).Where(x => e.P.Tu(x.h)).ToList(); kolej.RemoveAll(h => !l.Any(x => x.h == h)); foreach (var x in l) if (!kolej.Contains(x.h)) kolej.Add(x.h);   // stałe miejsca: nowe dochodzą z prawej
            var teraz = e.P.Biezacy; kosmos.SetResourceReference(Control.BorderBrushProperty, teraz == IntPtr.Zero ? "Mieta" : "Linia"); var nowy = string.Join("|", kolej) + "#" + teraz + "," + szer + e.P.Para + e.P.Pion + e.P.Czeka; if (nowy == stan) { foreach (var k in kola.Children.OfType<Kolo>()) Nazwij(k); return; } stan = nowy; kola.Children.Clear(); Para();
            double d = Math.Max(24, Math.Min(D, (szer - 520) / Math.Max(1, kolej.Count) - 10));   // przy wielu programach mniejsze kule, żeby żadna nie zniknęła
            foreach (var h in kolej)
            {
                var prog = l.First(x => x.h == h).prog; var k = new Kolo(d, Kolo.TloProgram, Kolo.Mieta) { Margin = new Thickness(5, 0, 5, 0), H = h, VerticalAlignment = VerticalAlignment.Center, WSieci = o.ProgramWSieci(prog) }; var kk = k; k.Sama(o.IkonaProgramu(prog, i => { if (i != null) kk.Obraz(i); }), System.IO.Path.GetFileNameWithoutExtension(prog), d * 0.6); bool wid = h == teraz || e.P.WParze(h) && e.P.WParze(teraz); k.Tag = wid ? 3.5 : 1.2; Nazwij(k); k.Click += (s, a) => o.IdzDo(h); kola.Children.Add(k);
            }
        }
        // „Obok”, a gdy dwa okna już stoją razem: zmiana kierunku i „Tylko ten”
        System.Windows.Controls.Primitives.Popup wybor; DispatcherTimer wyborZ; Kolo obok;
        void Para()
        {
            Zamknij(); para.Children.Clear(); obok = null; var p = e.P; if (p.Teraz == IntPtr.Zero) return; bool razem = p.WParze(p.Teraz); Kolo K(string rys, string opis, Action a) { var k = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; k.Sama(Kolo.Rysunek(rys), opis, 30); k.ToolTip = Listwa.Dymek(opis); k.Click += (s, z) => a(); para.Children.Add(k); return k; }
            if (razem) { K(p.Pion ? "obok-poziom" : "obok-pion", Tr(p.Pion ? "Ustaw obok siebie" : "Ustaw jeden nad drugim"), () => { Dzwiek.Graj("odlozenie"); p.Obroc(); }); var t = Okno.Przycisk(Tr("Tylko ten"), 15, p.Sam, false); t.Height = 44; t.Margin = new Thickness(0, 0, 8, 0); para.Children.Add(t); return; }
            if (p.Czeka) { var t = Okno.Przycisk(Tr("Wybierz drugi program"), 15, () => { p.NieCzekajNaDrugi(); Odswiez(); }, true); t.Height = 44; t.Margin = new Thickness(0, 0, 8, 0); t.ToolTip = Listwa.Dymek(Tr("Kliknij program w Sterach. Kliknij tutaj, żeby zrezygnować")); para.Children.Add(t); return; }
            obok = K("obok-poziom", Tr("Obok: dwa okna naraz"), () => Obok());
        }
        void Zamknij() { wyborZ?.Stop(); if (wybor != null) { wybor.IsOpen = false; wybor.Child = null; wybor = null; } }
        internal void Obok()
        {
            var przy = obok; if (przy == null) return; if (wybor != null) { Zamknij(); return; } Dzwiek.Graj("menu"); var pl = Oprawa.WyborDwoch(Zamknij, (Tr("Obok siebie"), Tr("Dwa okna obok siebie"), "M3,5 H11 V19 H3 Z M13,5 H21 V19 H13 Z", () => e.Ustaw(false)), (Tr("Jeden nad drugim"), Tr("Jedno okno nad drugim"), "M4,3 H20 V11 H4 Z M4,13 H20 V21 H4 Z", () => e.Ustaw(true)));
            (wybor, wyborZ) = Oprawa.NoweOkienko(pl, przy, () => false, z => Zamknij()); wybor.PlacementTarget = przy; wybor.Placement = System.Windows.Controls.Primitives.PlacementMode.Top; wybor.HorizontalOffset = -(pl.Width - przy.D) / 2; wybor.VerticalOffset = -8; wybor.IsOpen = true;
        }
        static void Nazwij(Kolo k) { var t = Win.Tytul(k.H); if (k.Dymek1 == t) return; k.Dymek1 = t; k.ToolTip = Listwa.Dymek(t); System.Windows.Automation.AutomationProperties.SetName(k, t); }
    }

    // 🔔 ile czeka nieprzeczytanych; liczba zmienia się bez rysowania całych Sterów
    sealed class KoloDzwonka : Grid
    {
        readonly Okno o; readonly Kolo k = new Kolo(44, Kolo.TloProgram, Kolo.Linia); readonly TextBlock n = Kolo.T("", 12.5, FontWeights.Bold, Kolo.Ciemny); readonly Border ile;
        internal KoloDzwonka(Okno o, Action klik)
        {
            this.o = o; Width = Height = 44; Margin = new Thickness(0, 0, 4, 0); VerticalAlignment = VerticalAlignment.Center; k.Sama(PanelWindows.Obraz(Okno.ZnakDzwonka, 0xFFFFD36B), Tr("Powiadomienia"), 25); k.Click += (s, e) => klik(); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center;
            ile = new Border { MinWidth = 20, Height = 20, CornerRadius = new CornerRadius(10), Padding = new Thickness(5, 0, 5, 1), Background = Kolo.B(0xFFFF8F6B), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -3, -4, 0), IsHitTestVisible = false, Child = n }; Children.Add(k); Children.Add(ile); bylo = o.Nieprzeczytane; Odswiez();
        }
        // nowe powiadomienie: dzwonek się kołysze, a potem świeci na złoto, dopóki nie zostanie otwarty (właściciel 2026-12-28)
        int bylo;
        void Zakolysz()
        {
            if (!(k.Content is FrameworkElement z)) return; var r = new RotateTransform(); z.RenderTransformOrigin = new Point(0.5, 0.12); z.RenderTransform = r; var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1100), RepeatBehavior = new System.Windows.Media.Animation.RepeatBehavior(3) };
            var katy = new[] { 0, 20, -17, 13, -9, 5, 0, 0 }; for (int i = 0; i < katy.Length; i++) a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(katy[i], System.Windows.Media.Animation.KeyTime.FromPercent(i / (katy.Length - 1.0)), new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut })); r.BeginAnimation(RotateTransform.AngleProperty, a);
        }
        internal void Odswiez() { int x = o.Nieprzeczytane; if (x > bylo) Zakolysz(); bylo = x; k.BorderBrush = x > 0 ? Kolo.B(0xFFFFD36B) : Kolo.Linia; k.Tag = x > 0 ? 3.0 : 1.0; ile.Visibility = x == 0 ? Visibility.Collapsed : Visibility.Visible; n.Text = x > 99 ? "99+" : x.ToString(); var t = x == 0 ? Tr("Powiadomienia") : Tr("Powiadomienia, nieprzeczytane: ") + x; if (k.Dymek1 == t) return; k.Dymek1 = t; k.ToolTip = Listwa.Dymek(t); System.Windows.Automation.AutomationProperties.SetName(k, t); }
    }

    sealed partial class Okno
    {
        [StructLayout(LayoutKind.Sequential)] struct DaneEkranu { internal int Dl; internal Przestrzen.Prostokat Caly, Roboczy; internal int Fl; }
        delegate bool Ekran1(IntPtr m, IntPtr dc, IntPtr r, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr r, Ekran1 f, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref DaneEkranu d);
        [DllImport("user32.dll", EntryPoint = "MonitorFromWindow")] static extern IntPtr EkranZ(IntPtr h, uint fl);
        internal const string ZnakEkranu = "M4,5 H20 V15.5 H4 Z M12,15.5 V19.5 M8,19.5 H16", ZnakEkranow = "M3,5 H13 V13 H3 Z M8,13 V16 M5.5,16 H10.5 M16,9 H21 V17 H12.5 M16.5,17 V20 M14,20 H19";

        readonly List<DrugiEkran> ekrany = new List<DrugiEkran>(); List<(IntPtr m, Przestrzen.Prostokat p)> monitory = new List<(IntPtr, Przestrzen.Prostokat)>();   // pierwszy = ten z Kosmosem
        internal int IleEkranow { get { if (przestrzen == null) CzytajEkrany(); return monitory.Count; } } internal bool KilkaEkranow => monitory.Count > 1; internal bool DwaEkrany => KilkaEkranow && !U.JedenEkran;
        void CzytajEkrany()
        {
            var nasz = EkranZ(new WindowInteropHelper(this).Handle, 2); var l = new List<(IntPtr m, Przestrzen.Prostokat p)>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, dc, r, x) => { var d = new DaneEkranu { Dl = Marshal.SizeOf(typeof(DaneEkranu)) }; if (GetMonitorInfo(m, ref d)) l.Add((m, d.Caly)); return true; }, IntPtr.Zero); monitory = l.OrderBy(x => x.m == nasz ? 0 : 1).ToList();
        }
        // przy starcie, po podłączeniu i odłączeniu ekranu, po zmianie rozdzielczości i po wyborze w Ustawieniach
        void UstawEkrany()
        {
            if (przestrzen == null) return; CzytajEkrany(); var maja = U.DrugiZwykly || U.JedenEkran ? new List<(IntPtr m, Przestrzen.Prostokat p)>() : monitory.Skip(1).ToList();
            foreach (var e in ekrany.Where(x => !maja.Any(y => y.m == x.Monitor)).ToList()) { ekrany.Remove(e); e.Zamknij(!U.DrugiZwykly && !U.JedenEkran); } if (U.JedenEkran && KilkaEkranow) WszystkoNaGlowny();
            foreach (var (m, p) in maja) { var e = ekrany.FirstOrDefault(x => x.Monitor == m); if (e != null) { e.Ustaw(p); continue; } e = new DrugiEkran(this, m, p, Enumerable.Range(2, 8).First(n => !ekrany.Any(x => x.Nr == n)), NowaPrzestrzen); ekrany.Add(e); e.P.Uciekl += PoszloSamo; }
            if (listwa != null && listwa.IsVisible) listwa.Opraw();
        }
        internal void OddajEkrany() { foreach (var e in ekrany.ToList()) e.Zamknij(false); ekrany.Clear(); }
        Przestrzen NowaPrzestrzen(IntPtr h, int nr) => new Przestrzen(h, x => x != "" && U.Wolne.Contains(x.ToLowerInvariant()), x => U.MiejscaOkien.TryGetValue(x.ToLowerInvariant(), out var c) ? c : null, x => U.WOknie.Contains(x.ToLowerInvariant()), nr);
        // null = okno jest na ekranie z Kosmosem
        internal DrugiEkran EkranOkna(IntPtr h) => ekrany.FirstOrDefault(x => x.P.Tu(h)); internal Przestrzen PrzO(IntPtr h) => EkranOkna(h)?.P ?? przestrzen;
        int NastepnyEkran(IntPtr h) { var e = EkranOkna(h); int i = e == null ? 0 : monitory.FindIndex(x => x.m == e.Monitor); return (i + 1) % monitory.Count; }
        internal bool WLewo(IntPtr h) { int n = NastepnyEkran(h); return monitory[n].p.L < monitory[(n + monitory.Count - 1) % monitory.Count].p.L; }
        // jeden ekran albo dwa (właściciel 2026-12-28: „brakuje przełącznika”): monitor wyłączony własnym przyciskiem Windows często dalej uważa za podłączony, więc okna zostawałyby tam, gdzie ich nie widać
        internal void PrzelaczEkrany() => WybierzEkrany(!U.JedenEkran, U.DrugiZwykly);
        void WybierzEkrany(bool jeden, bool zwykly)
        {
            U.JedenEkran = jeden; U.DrugiZwykly = zwykly; Zapisz(); Dzwiek.Graj("odlozenie"); UstawEkrany(); OdswiezStery(); if (w.T == Typ.Dostosuj) Rysuj(null, false); Zrobione(Tr(jeden ? "Teraz używasz jednego ekranu. Okna z drugiego są tutaj" : zwykly ? "Drugi ekran jest teraz zwykłym Windowsem" : "Drugi ekran ma teraz tło Orbita, oprawę okien i małe Stery"));
        }
        // okna wracają na główny ekran pod to, co na nim teraz widać; niczego nie zasłaniają i czekają w Sterach
        void WszystkoNaGlowny()
        {
            var teraz = przestrzen.Biezacy; bool byly = false; foreach (var h in Win.Otwarte().Where(x => Win.Widoczne(x) && !przestrzen.Tu(x)).ToList()) { byly = true; przestrzen.NaMoj(h); } if (!byly) return; if (teraz != IntPtr.Zero) PokazProgram(teraz); else przestrzen.Kregi();
        }
        // przy jednym ekranie okno otwarte na tym drugim od razu przechodzi tutaj
        void NaGlowny(IntPtr h) { if (!U.JedenEkran || !KilkaEkranow || !Win.Widoczne(h) || !Win.Otwarte().Contains(h)) return; przestrzen.NaMoj(h); przestrzen.Przyjmij(h, false); Win.Pokaz(h); }
        // jedno kliknięcie w oprawie: okno przechodzi na drugi ekran i z powrotem; program działa dalej, a klawiatura idzie za nim
        internal void NaDrugiEkran(IntPtr h)
        {
            if (przestrzen == null || !DwaEkrany) return; if (!PrzO(h).Ustawialne(h)) { Powiedz(Tr("Windows nie pozwala przenieść tego okna. Inne programy przeniesiesz normalnie")); return; } Dzwiek.Graj("odlozenie"); NaEkran(h, PrzO(h), monitory[NastepnyEkran(h)]);
        }
        void NaEkran(IntPtr h, Przestrzen skad, (IntPtr m, Przestrzen.Prostokat p) cel)
        {
            bool wlasna = skad.Wlasna(h); if (Przypiety(h)) OdepnijOkno(h); skad.Wypusc(h, cel.p); if (skad == przestrzen && skad.Biezacy == IntPtr.Zero) skad.Kregi();
            var dokad = cel.m == monitory[0].m ? przestrzen : ekrany.FirstOrDefault(x => x.Monitor == cel.m)?.P; if (dokad != null) dokad.Przyjmij(h, wlasna); else Przestrzen.PostawZwykle(h); Win.Pokaz(h);
        }
        // okno przeniesione skrótem Windows albo przez sam program
        void PoszloSamo(IntPtr h) { var m = EkranZ(h, 2); int i = monitory.FindIndex(x => x.m == m); if (i < 0 || przestrzen == null) return; var skad = ekrany.FirstOrDefault(x => x.P.Teraz == h)?.P ?? przestrzen; NaEkran(h, skad, monitory[i]); }
    }
}
