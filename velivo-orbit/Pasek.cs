using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 〰 zawartość listwy, jedna dla obu miejsc: na dole kręgów i pod programem (Listwa). Kręgi, otwarte, programy, szukanie, koła programów, głośność, sieć, bateria, godzina
    sealed partial class Pasek : Border
    {
        internal const double Wys = 62; const double D = 46;
        readonly Okno o; readonly bool dom; readonly FrameworkElement szukanie; readonly StackPanel lewa, prawa, kola; readonly Dictionary<IntPtr, Kolo> bylo = new Dictionary<IntPtr, Kolo>(); readonly Dictionary<string, Kolo> czekaja = new Dictionary<string, Kolo>();   // czekaja - ulubione, które teraz nie działają
        TextBlock godzina; StackPanel znaki; string znakiJakie; Button czas, otwarte, programy, kregi; Kolo hi; internal FrameworkElement Otwarte1 => otwarte; internal FrameworkElement Siec1 => kacik.Siec1; internal FrameworkElement Historia1 => hi.IsVisible ? hi : (FrameworkElement)kregi; internal FrameworkElement Zegar1 => czas; internal LampkiSterow Lampki { get; private set; } string lampkiCo; Kacik kacik; string stan = ""; double szer; readonly PodgladListwy podglad;
        Przestrzen P => o.P;

        // dom = na kręgach; inaczej pod programem, wtedy klik w kręgi, otwarte i programy najpierw do nich wraca
        internal Pasek(Okno o, bool dom, FrameworkElement szukanie)
        {
            this.o = o; this.dom = dom; podglad = new PodgladListwy(o); this.szukanie = szukanie; BorderThickness = new Thickness(0, 1, 0, 0); SetResourceReference(BorderBrushProperty, "Linia"); szukanie.Margin = new Thickness(8, 0, 0, 0); szukanie.VerticalAlignment = VerticalAlignment.Center; StackPanel S() => new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; lewa = S(); prawa = S(); kola = S(); kola.HorizontalAlignment = HorizontalAlignment.Left; kola.Margin = new Thickness(4, 0, 0, 0);
            var g = new Grid { Margin = new Thickness(14, 0, 14, 0) }; foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); Grid.SetColumn(kola, 1); Grid.SetColumn(prawa, 2); g.Children.Add(lewa); g.Children.Add(kola); g.Children.Add(prawa); Child = g; lewa.Margin = new Thickness(-8, 0, 0, 0); foreach (var p in new[] { lewa, kola, prawa }) Przesuwalny(p); Buduj();
            Loaded += (s, e) => { stan = ""; Odswiez(); };   // przed pokazaniem okna napisy nie mają jeszcze szerokości i kół wychodziło za dużo
        }
        // mały monitor z numerem pulpitu
        internal static Grid ZnakNumeru(int nr) { var g = new Grid { Width = 30, Height = 30 }; g.Children.Add(new Image { Source = PanelWindows.Obraz(Okno.ZnakPulpitu, 0xFF5FE3C0) }); var n = Kolo.T(nr.ToString(), 13, FontWeights.Bold); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Top; n.Margin = new Thickness(0, 4.5, 0, 0); g.Children.Add(n); return g; }
        // 🖥 numer pulpitu, na którym się jest; kliknięcie pokazuje wybór: pulpity, oba naraz, nowy
        System.Windows.Controls.Primitives.Popup pulpityO; Kolo pulpityK; string pulpityKl = ""; System.Windows.Threading.DispatcherTimer pulpityZ;
        // otwarte okienko nad Sterami zostaje nad ramkami programów
        internal void NadOprawa() { foreach (var x in new[] { pulpityO, grupaOkno }) if (x != null && x.IsOpen && x.Child != null && PresentationSource.FromVisual(x.Child) is System.Windows.Interop.HwndSource z) P?.NaWierzch(z.Handle); }
        void ZamknijPulpity() { pulpityZ?.Stop(); if (pulpityO == null) return; pulpityO.IsOpen = false; pulpityO.Child = null; pulpityO = null; }
        Kolo KoloPulpitow()
        {
            int teraz = o.Pulpit.Teraz; bool oba = o.ObaTeraz; UIElement g = oba ? new Image { Width = 29, Height = 29, Source = PanelWindows.Obraz(Okno.ZnakOba, 0xFF5FE3C0) } : (UIElement)ZnakNumeru(teraz + 1);
            var k = new Kolo(44, Kolo.TloProgram, oba ? Kolo.Mieta : Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Content = g }; System.Windows.Automation.AutomationProperties.SetName(k, Tr("Pulpity")); k.ToolTip = Listwa.Dymek((oba ? Tr("Oba naraz") : o.Pulpit.Nazwa(teraz)) + "\n" + Tr("Kliknij, żeby zmienić pulpit albo dodać nowy"));
            void Wybor()
            {
                if (pulpityO != null) { ZamknijPulpity(); return; } Dzwiek.Graj("menu"); if (k.ToolTip is ToolTip d) d.IsOpen = false; var pl = Oprawa.WyborDwoch(ZamknijPulpity, o.DoWyboruPulpitu(Tr("Kliknij, żeby tu przejść"), true, o.PrzejdzNaPulpit, true)); var tu = pl.Children.OfType<Kolo>().ElementAt(oba ? o.Pulpit.Ile : teraz); tu.BorderBrush = Kolo.Mieta; tu.Tag = 3.0;
                (pulpityO, pulpityZ) = Oprawa.NoweOkienko(pl, k, () => false, z => { if (z == pulpityZ) ZamknijPulpity(); }); pulpityO.PlacementTarget = k; pulpityO.Placement = System.Windows.Controls.Primitives.PlacementMode.Top; pulpityO.HorizontalOffset = -(pl.Width - k.D) / 2; pulpityO.VerticalOffset = -8; pulpityO.IsOpen = true;
            }
            k.Click += (s, e) => Wybor(); return k;
        }
        void Kregi(Action a) { if (!dom) o.DoKregow(); a(); }
        Button Guzik(string t, Action a, string opis, bool mieta = false) { var b = Okno.Przycisk(t, 15, a, mieta); b.Height = 44; b.Padding = new Thickness(14, 0, 14, 1); b.Margin = new Thickness(8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = Listwa.Dymek(opis); lewa.Children.Add(b); return b; }
        internal static UIElement Strzalka(bool lewo) => new System.Windows.Shapes.Path { Data = Geometry.Parse(lewo ? "M15,6 H1 M7,0.5 L1,6 L7,11.5" : "M0,6 H14 M8,0.5 L14,6 L8,11.5"), Stroke = Kolo.Mieta, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        // od nowa także po zmianie wyglądu jasny/ciemny
        internal void Buduj()
        {
            Pusc(false); ZamknijGrupe(); podglad.Schowaj(); kacik?.Koniec(); lewa.Children.Clear(); prawa.Children.Clear(); kola.Children.Clear(); bylo.Clear(); czekaja.Clear(); stan = ""; Lampki = null; lampkiCo = null;
            // „Wróć” z ikoną tego, dokąd prowadzi, zawsze na początku (właściciel 2026-12-27)
            wroc = Guzik("", () => o.Kroczek(-1), Tr("Wróć"), true); var ws = new StackPanel { Orientation = Orientation.Horizontal }; ws.Children.Add(Strzalka(true)); wrocI = new Image { Width = 24, Height = 24, Margin = new Thickness(9, 0, 0, 0) }; RenderOptions.SetBitmapScalingMode(wrocI, BitmapScalingMode.HighQuality); ws.Children.Add(wrocI); wrocT = Kolo.T(Tr("Wróć"), 15); wrocT.Margin = new Thickness(8, 0, 0, 0); ws.Children.Add(wrocT); wroc.Content = ws; System.Windows.Automation.AutomationProperties.SetName(wroc, Tr("Wróć")); Znacz(wroc, "wroc");
            dalej = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Content = Strzalka(false) }; dalej.Click += (s, e) => o.Kroczek(1); System.Windows.Automation.AutomationProperties.SetName(dalej, Tr("Dalej")); lewa.Children.Add(dalej); Znacz(dalej, "dalej"); krokiJakie = null;
            kregi = Guzik(Tr("Kosmos"), o.DoKregow, Tr("Wraca na początek. Nic się nie zamyka"), true); if (!dom && !o.U.ZnaPowrot)
            {
                kregi.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.45, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(8) });   // pulsuje przez chwilę po wejściu do programu, dopóki ktoś raz nie wróci - nie bez końca, bo to obciąża komputer
                kregi.Click += (s, e) => { if (o.U.ZnaPowrot) return; o.U.ZnaPowrot = true; o.U.Zapisz(); kregi.BeginAnimation(OpacityProperty, null); };
            }
            hi = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; hi.Sama(Kolo.Rysunek("u-ostatnio"), Tr("Ostatnie miejsca"), 33); hi.ToolTip = Listwa.Dymek(Tr("Ostatnie miejsca")); hi.Click += (s, e) => Kregi(o.OstatnieMiejsca);
            otwarte = Guzik("", () => Kregi(o.Otwarte), Tr("Otwarte programy i pulpity")); otwarte.MaxWidth = 122; programy = Guzik(Tr("Programy"), () => Kregi(o.Programy), Tr("Wszystkie programy od A do Z")); lewa.Children.Add(hi); lewa.Children.Add(szukanie); Znacz(kregi, "kosmos"); Znacz(otwarte, "otwarte"); Znacz(programy, "programy"); Znacz(hi, "historia"); Znacz(szukanie, "szukaj");   // historia za napisami, tuż przed wyszukiwaniem (właściciel 2026-12-25)
            kacik = new Kacik(44, t => Kregi(() => o.OtworzTemat(t)), Odswiez); godzina = Kolo.T("", 17); czas = Okno.Przycisk("", 17, () => Kregi(() => o.Kalendarz(DateTime.Today)), false); znaki = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; znakiJakie = null; var gz = new StackPanel { Orientation = Orientation.Horizontal }; gz.Children.Add(znaki); gz.Children.Add(godzina); czas.Content = gz; czas.Height = 48; czas.Padding = new Thickness(12, 0, 12, 1); czas.VerticalAlignment = VerticalAlignment.Center; czas.BorderBrush = czas.Background = Brushes.Transparent; czas.ToolTip = Listwa.Dymek(Tr("Kalendarz")); System.Windows.Automation.AutomationProperties.SetName(czas, Tr("Kalendarz"));
            Szerokosc(szer);
        }
        Button wroc; Image wrocI; TextBlock wrocT; Kolo dalej; string krokiJakie;
        // rysowane tylko przy zmianie celu
        internal void Kroki()
        {
            if (szer <= 0) return; var c = o.CelKroku(-1); var d = o.CelKroku(1); var jakie = c?.nazwa + "|" + (c?.ikona?.GetHashCode() ?? 0) + "|" + d?.nazwa + "|" + szer; if (jakie == krokiJakie) return; krokiJakie = jakie; wrocI.Source = c?.ikona; wrocI.Visibility = c?.ikona == null || szer < 800 ? Visibility.Collapsed : Visibility.Visible; wrocT.Visibility = szer < 1500 ? Visibility.Collapsed : Visibility.Visible; dalej.Visibility = szer < 1400 ? Visibility.Collapsed : Visibility.Visible;
            wroc.Opacity = c == null ? 0.45 : 1; dalej.Opacity = d == null ? 0.45 : 1; wroc.ToolTip = Listwa.Dymek(c == null ? Tr("Nie ma dokąd wrócić") : Tr("Wróć do: ") + c.Value.nazwa); dalej.ToolTip = Listwa.Dymek(d == null ? Tr("Dalej nic już nie ma") : Tr("Dalej do: ") + d.Value.nazwa); stan = ""; Odswiez();
        }
        internal void Koniec() { ZamknijGrupe(); podglad.Schowaj(); kacik.Koniec(); }
        double SzerSzukania => szer < 800 ? 84 : Math.Min(262, 130 + (szer - 700) * 0.12);
        internal void Szerokosc(double w) { if (w == szer && stan != "") { Odswiez(); return; } szer = w; if (w <= 0) return; hi.Visibility = w < 1000 ? Visibility.Collapsed : Visibility.Visible; szukanie.Width = SzerSzukania; programy.Visibility = w < 1000 ? Visibility.Collapsed : Visibility.Visible; Odswiez(); }
        // gdzie jestem na kręgach
        internal void Zaznacz(bool poczatek, bool naOtwartych, bool naProgramach) { void M(Button b, bool t) => b.SetResourceReference(BorderBrushProperty, t ? "Mieta" : "Linia"); M(kregi, poczatek); M(otwarte, naOtwartych); M(programy, naProgramach); }
        // kółko myszy nad „Pod ręką” zmienia głośność; wartość widać chwilę zamiast godziny
        // 🗂 zarządca plików obok drążka (właściciel 2026-12-25); podczas kopiowania dookoła biegnie postęp, także gdy pracujesz w innym programie
        PierscienPostepu postep; Kolo pliki;
        FrameworkElement Pliki()
        {
            pliki = new Kolo(44, Kolo.TloProgram, Kolo.Linia); pliki.Sama(Kolo.Rysunek("zarzadca"), Tr("Zarządca plików"), 31); pliki.Click += (s, e) => Kregi(() => o.OtworzZarzadce()); postep = new PierscienPostepu(20, 4) { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var g = new Grid { Width = 44, Height = 44, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(pliki); g.Children.Add(postep); Postep(o.PostepKopii); return g;
        }
        // 🕳 kosz pod ręką także na planetach i w folderach
        internal ObrazDziury Dziura { get; private set; } internal Kolo DziuraK { get; private set; }
        internal void Postep(double p, string co = null) { if (postep == null) return; postep.Visibility = p < 0 ? Visibility.Collapsed : Visibility.Visible; postep.P = Math.Max(0, p); var t = p < 0 ? Tr("Zarządca plików: kopiuj i przenoś") : (co == null ? Tr("Kopiowanie: ") : co + ": ") + (int)(p * 100) + "%"; if (pliki.Dymek1 != t) { pliki.Dymek1 = t; pliki.ToolTip = Listwa.Dymek(t); } }
        KoloDzwonka dzwonek; Kolo jezyk;
        internal void Dzwonek() => dzwonek?.Odswiez();
        IntPtr DoPisania => dom ? IntPtr.Zero : P?.Biezacy ?? IntPtr.Zero;
        internal void Jezyk() { if (jezyk == null) return; var t = o.SkrotJezyka; if (((TextBlock)jezyk.Content).Text == t && jezyk.Dymek1 == o.NazwaJezyka) return; ((TextBlock)jezyk.Content).Text = t; jezyk.Dymek1 = o.NazwaJezyka; jezyk.ToolTip = Listwa.Dymek(Tr("Klawiatura: ") + o.NazwaJezyka + "\n" + Tr("Kliknij, żeby zmienić")); System.Windows.Automation.AutomationProperties.SetName(jezyk, Tr("Klawiatura: ") + o.NazwaJezyka); }
        Button nagranie; internal void TykNagrania() { if (nagranie != null && o.Nagrywa) Okno.Napis(nagranie).Text = "REC " + o.CzasNagrania; }
        internal void Glosnosc(int v) => godzina.Text = v + "%";

        // ustawiony minutnik, alarm i przypomnienie: ikony przy godzinie, szczegóły w dymku
        void Znaki()
        {
            var l = Okno.Ustawione(DateTime.Now); var jakie = string.Join("\n", l.Select(x => x.Opis)); if (jakie == znakiJakie) return; znakiJakie = jakie; znaki.Children.Clear();
            foreach (var x in l) znaki.Children.Add(new Image { Source = Kolo.Rysunek(x.Rys), Width = 20, Height = 20, Margin = new Thickness(0, 0, 6, 0) }); czas.ToolTip = Listwa.Dymek(jakie == "" ? Tr("Kalendarz") : jakie);
        }
        internal void Odswiez()
        {
            if (szer <= 0 || rusza) return; Kroki(); var t = DateTime.Now.ToString("HH:mm"); if (godzina.Text != t) godzina.Text = t; Znaki(); kacik.Odswiez(); IntPtr biezacy = P?.Biezacy ?? IntPtr.Zero;
            var l = o.OtwarteTutaj().OrderBy(x => bylo.ContainsKey(x.h) ? 0 : 1).ToList(); var kolej = bylo.Keys.Where(h => l.Any(x => x.h == h)).Concat(l.Select(x => x.h)).Distinct().ToList();   // stałe miejsca: nowe dochodzą z prawej
            // ulubione stoją zawsze pierwsze i na swoich miejscach: działające jako swoje okna, reszta czeka na kliknięcie; dalej pozostałe działające
            var ul = o.NaListwie(); var wpisy = new List<(IntPtr h, Rzecz r)>(); foreach (var r in ul) { var ok = kolej.Where(h => o.JegoOkno(r, h, l.First(x => x.h == h).prog)).ToList(); if (ok.Count == 0) wpisy.Add((IntPtr.Zero, r)); foreach (var h in ok) wpisy.Add((h, r)); } wpisy = wpisy.Concat(kolej.Where(h => !dom || !o.NaOrbicie(h)).Select(h => (h, (Rzecz)null))).GroupBy(x => x.h != IntPtr.Zero ? x.h.ToString() : x.Item2.Id).Select(x => x.First()).ToList();
            var wszystkie = wpisy.Select(x => { var prog = x.h == IntPtr.Zero ? x.r.Cel : l.First(y => y.h == x.h).prog; return new WpisSterow { H = x.h, R = x.r, Prog = prog, K = Okno.KluczSterow(x.r ?? o.RzeczProgramu(prog), prog), Teraz = x.h != IntPtr.Zero && (x.h == biezacy || P != null && P.WParze(x.h) && P.WParze(P.Teraz)) }; }).ToList(); WszystkieWpisy = wszystkie; var (luzem, grupy) = o.PodzielStery(wszystkie); Uloz(lewa, _lewe);
            var no = o.NapisOtwarte(l.Count); if (Okno.Napis(otwarte).Text != no) Okno.Napis(otwarte).Text = no;
            var lam = szer < 1100 ? new List<string>() : o.LampkiCo(); var lamS = string.Join(",", lam); if (lamS != lampkiCo) { lampkiCo = lamS; if (Lampki != null) prawa.Children.Remove(Lampki); Lampki = null; if (lam.Count > 0) { var x = Lampki = new LampkiSterow(lam); x.IsVisibleChanged += (s, e) => o.RuszKokpit(); x.MouseLeftButtonUp += (s, e) => { e.Handled = true; var d = x.DyskPod(e.GetPosition(x).X); if (d != null) Kregi(() => o.OtworzDysk(d, null)); else x.PokazIle(); }; x.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(o.MenuLampek); }; } }
            bool pulpityTu = P != null && szer >= 1000 && o.PulpityNaWierzchu, jezyki = szer >= 1000 && o.SprawdzJezyk(DoPisania); Jezyk(); string nowy = (jezyki ? "J" : "") + (o.KilkaEkranow ? o.U.JedenEkran ? "E1" : "E2" : "") + (pulpityTu ? "P" + o.Pulpit.Teraz + "/" + o.Pulpit.Ile + o.ObaTeraz : "") + o.U.Dziura + lamS + "@" + string.Join("|", luzem.Select(x => x.K + x.H)) + "/" + string.Join("|", grupy.Select(g => g.m + ":" + string.Join(";", g.l.Select(x => x.K + x.H)))) + "/" + string.Join("|", o.U.KolejSterow) + "#" + biezacy + (P?.Para ?? false) + (P?.Pion ?? false) + (P?.Czeka ?? false) + szer + "," + znaki.Children.Count + "," + kacik.Nr + no.Length + (o.Nagrywa ? "*" : ""); if (nowy == stan) { Tytuly(); return; } stan = nowy;

            prawa.Children.Clear(); void Dodaj(string n, Action a, string kl) { var b = Znacz(Okno.Przycisk(n, 15, a, false), kl); b.Height = 44; b.Margin = new Thickness(0, 0, 8, 0); prawa.Children.Add(b); }
            nagranie = null; if (o.Nagrywa)
            {
                // trwa nagrywanie ekranu: czas i zakończenie są pod ręką także nad programem
                nagranie = Znacz(Okno.Przycisk("REC " + o.CzasNagrania, 15, o.PrzelaczNagrywanie, false), "nagranie"); nagranie.Height = 44; nagranie.MinWidth = 92; nagranie.Margin = new Thickness(0, 0, 8, 0); nagranie.BorderBrush = Kolo.B(0xFFFF6B6B); nagranie.ToolTip = Listwa.Dymek(Tr("Zakończ nagrywanie")); System.Windows.Automation.AutomationProperties.SetName(nagranie, Tr("Zakończ nagrywanie")); prawa.Children.Add(nagranie);
            }
            if (!dom && P.Teraz != IntPtr.Zero && P.WParze(P.Teraz)) { var op = Tr(P.Pion ? "Ustaw obok siebie" : "Ustaw jeden nad drugim"); var ob = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; ob.Sama(Kolo.Rysunek(P.Pion ? "obok-poziom" : "obok-pion"), op, 30); ob.ToolTip = Listwa.Dymek(op); ob.Click += (s, e) => { Dzwiek.Graj("odlozenie"); P.Obroc(); }; prawa.Children.Add(Znacz(ob, "uklad")); }
            if (!dom && P.Teraz != IntPtr.Zero && P.Oba) Dodaj(Tr("Tylko ten"), () => o.PrzejdzNaPulpit(o.Pulpit.Teraz), "obok"); else if (!dom && P.Teraz != IntPtr.Zero) Dodaj(P.Para && P.WParze(P.Teraz) ? Tr("Tylko ten") : Tr("Obok"), () => { if (P.Para && P.WParze(P.Teraz)) P.Sam(); else o.Obok(P.Teraz); }, "obok"); if (!dom && biezacy != IntPtr.Zero) Dodaj(Tr("Zamknij"), () => o.ZamknijOkno(biezacy), "zamknij");
            if (Lampki != null) prawa.Children.Add(Znacz(Lampki, "lampki"));
            // to samo koło po każdym rysowaniu Sterów: otwarty wybór nie znika, gdy w tym czasie zmieni się coś innego
            var klP = !pulpityTu ? "" : o.Pulpit.Teraz + "/" + o.ObaTeraz + Kolo.Jasny + string.Join("|", Enumerable.Range(0, o.Pulpit.Ile).Select(o.Pulpit.Nazwa)); if (klP != pulpityKl) { ZamknijPulpity(); pulpityKl = klP; pulpityK = pulpityTu ? KoloPulpitow() : null; } if (pulpityK != null) prawa.Children.Add(Znacz(pulpityK, "pulpity"));
            if (o.KilkaEkranow && szer >= 1000) { bool dwa = !o.U.JedenEkran; var ek = new Kolo(44, Kolo.TloProgram, dwa ? Kolo.Mieta : Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; ek.Sama(PanelWindows.Obraz(dwa ? Okno.ZnakEkranow : Okno.ZnakEkranu, 0xFF5FE3C0), Tr(dwa ? "Dwa ekrany" : "Jeden ekran"), 27); ek.ToolTip = Listwa.Dymek(Tr(dwa ? "Dwa ekrany" : "Jeden ekran") + "\n" + Tr(dwa ? "Kliknij, gdy wyłączasz drugi monitor: jego okna wrócą tutaj" : "Kliknij, żeby znowu używać drugiego")); ek.Click += (s, e) => o.PrzelaczEkrany(); prawa.Children.Add(Znacz(ek, "ekrany")); }
            var pr = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; pr.Sama(Kolo.Rysunek("joystick"), Tr("Pod ręką"), 32); pr.ToolTip = Listwa.Dymek(Tr("Pod ręką: głośność, jasność, Wi-Fi i inne")); pr.Click += (s, e) => o.PodReka(P?.Biezacy ?? IntPtr.Zero); pr.MouseWheel += (s, e) => o.GlosniejCiszej(e.Delta > 0 ? 4 : -4); prawa.Children.Add(Znacz(pr, "reka")); postep = null; if (szer >= (dom ? 800 : 900)) prawa.Children.Add(Znacz(Pliki(), "pliki")); Dziura = null; DziuraK = null; if (o.DziuraWSterach && szer >= 960) { (DziuraK, Dziura) = ObrazDziury.Kula(50, Tr("Kosz")); DziuraK.Margin = new Thickness(0, 0, 4, 0); DziuraK.VerticalAlignment = VerticalAlignment.Center; o.PodlaczDziure(DziuraK, () => Kregi(o.OtworzKosz)); prawa.Children.Add(Znacz(DziuraK, "dziura")); o.UstawDziureSterow(Dziura); } foreach (var (kl, kk) in kacik.Kola) { (kk.Parent as Panel)?.Children.Remove(kk); prawa.Children.Add(Znacz(kk, kl)); } dzwonek = null; if (szer >= (dom ? 700 : 800)) prawa.Children.Add(Znacz(dzwonek = new KoloDzwonka(o, () => Kregi(o.OtworzPowiadomienia)), "dzwonek")); jezyk = null; if (jezyki) { jezyk = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Content = Kolo.T("", 15) }; jezyk.Click += (s, e) => o.ZmienJezyk(DoPisania); Jezyk(); prawa.Children.Add(Znacz(jezyk, "jezyk")); } prawa.Children.Add(Znacz(czas, "czas"));
            var wy = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { VerticalAlignment = VerticalAlignment.Center }; wy.Sama(Kolo.Rysunek("wylacz"), Tr("Wyłączanie"), 33); wy.ToolTip = Listwa.Dymek(Tr("Uśpij, wyłącz, uruchom ponownie albo wyloguj")); wy.Click += (s, e) => Kregi(o.Wylaczanie); if (dom || szer >= 900) prawa.Children.Add(Znacz(wy, "wylacz"));   // na wąskim ekranie pod programem brakuje miejsca - zostaje w Kosmosie

            Uloz(prawa, Rzeczy(prawa).Select(Klucz).ToList());

            // tyle kół, ile naprawdę zostaje miejsca; program na wierzchu jest zawsze widoczny
            var bez = new Size(double.PositiveInfinity, double.PositiveInfinity); szukanie.Width = SzerSzukania; lewa.InvalidateMeasure(); lewa.Measure(bez); prawa.Measure(bez); int Miesci() => Math.Max(1, (int)((szer - 44 - lewa.DesiredSize.Width - prawa.DesiredSize.Width - 4 * (grupy.Count + 1)) / (D + 10))); int razem = luzem.Count + grupy.Count, ile = Miesci(); if (razem > ile && Lampki != null) { prawa.Children.Remove(Lampki); prawa.Measure(bez); ile = Miesci(); } if (razem > ile && szukanie.Width > 112) { szukanie.Width = 112; lewa.InvalidateMeasure(); lewa.Measure(bez); ile = Miesci(); }   // programy są ważniejsze niż lampki i szerokie wyszukiwanie
            if (razem > ile)
            {
                // za ciasno: programy z końca wchodzą do „Pozostałych”, a ten na wierzchu zostaje
                bool sa = grupy.Any(g => g.m == Okno.Pozostale); int miejsca = Math.Max(0, ile - grupy.Count - (sa ? 0 : 1)); var zostaje = luzem.OrderByDescending(x => x.Teraz).Take(miejsca).ToList(); var reszta = luzem.Where(x => !zostaje.Contains(x)).ToList(); luzem = luzem.Where(zostaje.Contains).ToList();
                grupy = grupy.Where(g => g.m != Okno.Pozostale).Concat(new[] { (Okno.Pozostale, reszta.Concat(grupy.Where(g => g.m == Okno.Pozostale).SelectMany(g => g.l)).ToList()) }).ToList(); while (grupy.Count > ile && grupy.Count > 1) { var g = grupy[grupy.Count - 2]; grupy.RemoveAt(grupy.Count - 2); grupy[grupy.Count - 1].l.InsertRange(0, g.l); }
            }
            wGrupie.Clear(); kola.Children.Clear(); var stareK = new Dictionary<IntPtr, Kolo>(bylo); bylo.Clear();
            foreach (var x in luzem)
            {
                var h = x.H; var r = x.R; if (h == IntPtr.Zero)
                {
                    if (!czekaja.TryGetValue(r.Id, out var c)) { c = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0), R = r, Srodek = new Point(o.ActualWidth / 2, o.ActualHeight / 2) }; var ck = c; c.Sama(r.Ikona, r.Nazwa, D * 0.6); if (r.Ikona == null) o.DajIkone(r, z => ck.Obraz(z)); c.ToolTip = Listwa.Dymek(r.Nazwa); c.Click += (s, e) => o.Otworz(r, ck.Srodek); c.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(() => o.Menu(ck, ck.Srodek)); }; czekaja[r.Id] = c; }
                    kola.Children.Add(Znacz(c, x.K)); continue;
                }
                var prog = x.Prog; bool swieze = !stareK.TryGetValue(h, out var k);
                if (swieze) { var uch = h; k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0) }; var n = System.IO.Path.GetFileNameWithoutExtension(prog); k.Sama(o.IkonaProgramu(prog, i => { if (i != null) k.Obraz(i); }), n, D * 0.6); k.Click += (s, e) => { if (!dom) P?.NieCzekajNaDrugi(); o.ZeSterow(uch, k); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; o.MenuOkna(uch, prog); }; podglad.Podlacz(k, uch, prog); }
                k.BorderBrush = Kolo.Mieta; k.Tag = x.Teraz ? 3.5 : 1.2; Kreska(k, x.Teraz ? 18 : 8); bylo[h] = k; kola.Children.Add(Znacz(k, x.K)); if (swieze) k.Wplyn(new Point(k.Srodek.X, k.Srodek.Y + 30), false, 0);
            }
            foreach (var (m, gl) in grupy) { var gk = Grupa(m, gl); foreach (var x in gl) wGrupie[x.H] = gk; kola.Children.Add(Znacz(gk, "g:" + m)); }
            Uloz(kola, Rzeczy(kola).Select(Klucz).Distinct().ToList());
            Tytuly();
        }
        // kółko programu albo jego grupy: tam wlatuje zwijane okno
        readonly Dictionary<IntPtr, Kolo> wGrupie = new Dictionary<IntPtr, Kolo>(); internal Kolo KoloProgramu(IntPtr h) { if (!IsVisible) return null; var k = bylo.TryGetValue(h, out var a) ? a : wGrupie.TryGetValue(h, out var b) ? b : null; return k != null && k.IsVisible && k.ActualWidth > 0 ? k : null; }
        internal Kolo KoloCzekajace(string prog) => czekaja.Values.FirstOrDefault(k => k.IsVisible && k.ActualWidth > 0 && o.ToSamo(k.R, prog));   // program przypięty w Sterach, który nie działa
        static readonly List<string> _lewe = new List<string> { "wroc", "dalej", "kosmos", "otwarte", "programy", "historia", "szukaj" };
        internal List<WpisSterow> WszystkieWpisy { get; private set; } = new List<WpisSterow>();
        // kreska pod kulą: krótka - działa, dłuższa - jest na wierzchu, żadnej - czeka
        internal static void Kreska(Kolo k, double szer)
        {
            var g = k.Content as Grid; var kr = g?.Children.OfType<Border>().FirstOrDefault(b => ReferenceEquals(b.Tag, _kreska)); if (kr == null) { if (szer <= 0) return; var c = (UIElement)k.Content; k.Content = null; g = new Grid { Width = k.D, Height = k.D }; g.Children.Add(c); kr = new Border { Tag = _kreska, Height = 3.5, CornerRadius = new CornerRadius(1.75), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, -7), IsHitTestVisible = false }; g.Children.Add(kr); k.Content = g; }
            kr.Width = Math.Max(0, szer); kr.Background = Kolo.Mieta;
        }
        static readonly object _kreska = new object();
        // grupa: planeta z pierścieniem, liczba programów i kreska, gdy któryś działa
        Kolo Grupa(string m, List<WpisSterow> l)
        {
            bool dziala = l.Any(x => x.H != IntPtr.Zero), teraz = l.Any(x => x.Teraz); var nazwa = o.NazwaGrupy(m); int ile = l.Select(x => x.K).Distinct().Count(); var k = new Kolo(D, Kolo.TloProgram, teraz ? Kolo.Mieta : Kolo.Linia) { Margin = new Thickness(szer < 760 ? 5 : 7, 0, szer < 760 ? 5 : 7, 0), ToolTip = Listwa.Dymek(nazwa + ": " + string.Join(", ", l.Select(o.NazwaWpisu).Distinct())) }; k.Tag = teraz ? 3.5 : 1.2; k.Sama(o.ObrazGrupy(m), nazwa, D * 0.62); Kreska(k, dziala ? teraz ? 18 : 8 : 0);
            if (!(k.Content is Grid g && g.Width == D)) { var c = (UIElement)k.Content; k.Content = null; g = new Grid { Width = D, Height = D }; g.Children.Add(c); k.Content = g; }
            double rx = D * 0.64, ry = D * 0.2; System.Windows.Shapes.Path Pol(bool przod) => new System.Windows.Shapes.Path { Data = Geometry.Parse(FormattableString.Invariant($"M{D / 2 - rx},{D / 2}A{rx},{ry} 0 0 {(przod ? 0 : 1)} {D / 2 + rx},{D / 2}")), Stroke = Kolo.B(0xBFB5A6FF), StrokeThickness = 1.6, IsHitTestVisible = false, RenderTransform = new RotateTransform(-20, D / 2, D / 2), Stretch = Stretch.None }; var pr = new Canvas { IsHitTestVisible = false }; pr.Children.Add(Pol(false)); g.Children.Insert(0, pr); pr = new Canvas { IsHitTestVisible = false }; pr.Children.Add(Pol(true)); g.Children.Add(pr);
            var li = Kolo.T(ile.ToString(), 11.5, null, Kolo.Ciemny); li.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(new Border { Child = li, MinWidth = 19, Height = 19, CornerRadius = new CornerRadius(9.5), Background = dziala ? Kolo.Mieta : Kolo.B(0xFFB5A6FF), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, -5, 0), IsHitTestVisible = false });
            System.Windows.Automation.AutomationProperties.SetName(k, nazwa); k.Click += (s, e) => { podglad.Schowaj(); if (dom) o.PokazGrupe(m, l, k); else if (grupaTeraz == m) ZamknijGrupe(); else NadProgramem(m, l, k); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(() => o.UlozGrupe(m, l)); }; return k;
        }
        // pod programem otwarta grupa jest osobnym okienkiem, które nie zabiera klawiatury; znika po wyborze albo chwilę po zjechaniu kursorem
        System.Windows.Controls.Primitives.Popup grupaOkno; string grupaTeraz; System.Windows.Threading.DispatcherTimer grupaZ;
        void ZamknijGrupe() { grupaZ?.Stop(); grupaTeraz = null; if (grupaOkno == null) return; grupaOkno.IsOpen = false; grupaOkno.Child = null; grupaOkno = null; }
        void NadProgramem(string m, List<WpisSterow> l, Kolo k)
        {
            ZamknijGrupe(); const double brzeg = 12; var s = Okno.RozmiarGrupy(l.Count, szer); double w = s.Width + 2 * brzeg, wys = s.Height + brzeg + Okno.NadSterami + (Wys - D) / 2; var pl = new Canvas { Width = w, Height = wys }; o.RysujGrupe(pl, brzeg, brzeg, s, szer, new Point(w / 2, wys + D / 2), m, l, ZamknijGrupe, Kregi); grupaTeraz = m;
            grupaZ = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; var zeg = grupaZ; zeg.Tick += Dziennik.Pewnie(() => { zeg.Stop(); if (!k.IsMouseOver && !pl.IsMouseOver) ZamknijGrupe(); }); pl.MouseEnter += (s, e) => zeg.Stop(); pl.MouseLeave += (s, e) => zeg.Start(); k.MouseLeave += (s, e) => { if (zeg == grupaZ) zeg.Start(); };
            grupaOkno = new System.Windows.Controls.Primitives.Popup { AllowsTransparency = true, StaysOpen = true, PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.Fade, PlacementTarget = k, Placement = System.Windows.Controls.Primitives.PlacementMode.Top, HorizontalOffset = -(w - D) / 2, Child = pl, IsOpen = true };
        }
        void Tytuly() { foreach (var x in bylo) { System.Windows.Automation.AutomationProperties.SetName(x.Value, Win.Tytul(x.Key)); } }
    }
}
