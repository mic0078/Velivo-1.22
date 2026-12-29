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
    // 〰 Stery, jedne dla obu miejsc: na dole kręgów i pod programem (Listwa). Układ „C2” (makiety właściciela 2026-12-28, „coś tu się ciasno robi”): cztery wyspy - poruszanie się, programy na środku, otwarte okno, komputer.
    // Przyciski są kulami (napisy dla nowej osoby albo z Ustawień), to, co działa, wychodzi z grup na środek z nazwą, grupy mieszkają w jednej kuli, a ekran, sieć, bateria, programy w tle i język w kapsule „Stan”.
    // Gdy brakuje miejsca, ustępują kolejno: nazwy programów, napisy przycisków, programy z końca (do grup), a kontrolki procesora i dysków na samym końcu (właściciel: „powinny być widoczne nawet jak jest okno jakieś otwarte”)
    sealed partial class Pasek : Border
    {
        internal const double Wys = 62; const double D = 46, G = 44, Lupa = 44, NazwaW = 116, BrzegW = 10; const string KluczGrup = "g:+";
        readonly Okno o; readonly bool dom; readonly FrameworkElement szukanie; readonly TextBox pole; readonly StackPanel lewa, prawa, kola, oknoP; readonly Dictionary<IntPtr, Kolo> bylo = new Dictionary<IntPtr, Kolo>(); readonly Dictionary<string, Kolo> czekaja = new Dictionary<string, Kolo>();   // czekaja - ulubione, które teraz nie działają
        TextBlock godzina, otwarteT; StackPanel znaki; string znakiJakie; Button czas, otwarte, programy, kregi, hi, lupa, stanK; readonly Grid szuk = new Grid { VerticalAlignment = VerticalAlignment.Center }; bool napisy, szuka; double napisyW; internal Action NaSzukanie;
        internal FrameworkElement Otwarte1 => otwarte; internal FrameworkElement Siec1 => stanK; internal FrameworkElement Historia1 => hi.IsVisible ? hi : (FrameworkElement)kregi; internal FrameworkElement Zegar1 => czas; internal LampkiSterow Lampki { get; private set; } string lampkiCo; Kacik kacik; string stan = ""; double szer; readonly PodgladListwy podglad;
        Przestrzen P => o.P;

        // dom = na kręgach; inaczej pod programem, wtedy klik w kręgi, otwarte i programy najpierw do nich wraca
        internal Pasek(Okno o, bool dom, FrameworkElement szukanie)
        {
            this.o = o; this.dom = dom; podglad = new PodgladListwy(o); this.szukanie = szukanie; pole = ((Panel)((Border)szukanie).Child).Children.OfType<TextBox>().First(); BorderThickness = new Thickness(0, 1, 0, 0); SetResourceReference(BorderBrushProperty, "Linia"); szukanie.HorizontalAlignment = HorizontalAlignment.Left; szuk.Children.Add(szukanie);
            var g = new Grid { Margin = new Thickness(BrzegW, 0, BrzegW, 0) }; StackPanel Wyspa(int kolumna, HorizontalAlignment gdzie)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = kolumna == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto }); var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var b = new Border { Child = s, Height = 52, CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1), Padding = new Thickness(2, 0, 2, 0), Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = gdzie, Background = Kolo.B(0x0CFFFFFF) }; b.SetResourceReference(BorderBrushProperty, "Tor"); Grid.SetColumn(b, kolumna); g.Children.Add(b); Przesuwalny(s); return s;
            }
            lewa = Wyspa(0, HorizontalAlignment.Left); kola = Wyspa(1, HorizontalAlignment.Center); oknoP = Wyspa(2, HorizontalAlignment.Right); prawa = Wyspa(3, HorizontalAlignment.Right); Child = g;
            pole.GotKeyboardFocus += (s, e) => Szukaj(true); pole.LostKeyboardFocus += (s, e) => { if (pole.Text == "") Szukaj(false); }; pole.TextChanged += (s, e) => { if (pole.Text != "") Szukaj(true); else if (!pole.IsKeyboardFocused) Szukaj(false); }; Buduj();
            Loaded += (s, e) => { stan = ""; Odswiez(); };   // przed pokazaniem okna napisy nie mają jeszcze szerokości i kół wychodziło za dużo
        }
        // lupa rozwija się w pole, gdy ktoś szuka, i zwija, gdy skończy. Pole jest na miejscu cały czas, więc pisanie z klawiatury trafia do niego od razu
        void Szukaj(bool tak) { if (szuka == tak) return; szuka = tak; PokazPole(); stan = ""; Odswiez(); }
        void PokazPole() { szukanie.Width = szuka ? SzerSzukania : Lupa; szukanie.Opacity = szuka ? 1 : 0; if (lupa != null) lupa.Visibility = szuka ? Visibility.Collapsed : Visibility.Visible; }
        double SzerSzukania => szer < 800 ? 84 : Math.Min(262, 130 + (szer - 700) * 0.12);

        // mały monitor z numerem pulpitu
        internal static Grid ZnakNumeru(int nr, bool pelny = false) { var g = new Grid { Width = 30, Height = 30 }; if (pelny) g.Children.Add(new Border { Margin = new Thickness(3.75, 6.25, 3.75, 8.75), Background = Kolo.Mieta }); g.Children.Add(new Image { Source = PanelWindows.Obraz(Okno.ZnakPulpitu, 0xFF5FE3C0) }); var n = Kolo.T(nr.ToString(), 13, FontWeights.Bold, pelny ? Kolo.Ciemny : null); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Top; n.Margin = new Thickness(0, 4.5, 0, 0); g.Children.Add(n); return g; }
        static ImageSource ObrazNumeru(int nr)
        {
            var g = new DrawingGroup(); g.Children.Add(new ImageDrawing(PanelWindows.Obraz(Okno.ZnakPulpitu, 0xFF5FE3C0), new Rect(0, 0, 24, 24))); var t = new FormattedText(nr.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Kolo.Czcionka, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 9.5, Kolo.Napis, 1);
            g.Children.Add(new GeometryDrawing(Kolo.Napis, null, t.BuildGeometry(new Point(12 - t.Width / 2, 11 - t.Height / 2)))); var i = new DrawingImage(g); if (i.CanFreeze) i.Freeze(); return i;
        }
        // otwarte okienko nad Sterami zostaje nad ramkami programów
        internal void NadOprawa() { if (grupaOkno != null && grupaOkno.IsOpen && grupaOkno.Child != null && PresentationSource.FromVisual(grupaOkno.Child) is System.Windows.Interop.HwndSource z) P?.NaWierzch(z.Handle); }
        // przy dwóch pulpitach obok siebie każda połowa ma własne Stery ze swoimi programami (właściciel 2026-12-29: „to nie działa jak dwa pulpity”): 0 = lewa, 1 = prawa, -1 = cały ekran
        int strona = -1; internal int Strona { get => dom ? o.StronaKosmosu : strona; set { if (strona == value) return; strona = value; stan = ""; } }
        void Kregi(Action a) { if (!dom) o.KosmosStrony(Strona); a(); }
        internal static System.Windows.Shapes.Path Strzalka(bool lewo) => new System.Windows.Shapes.Path { Data = Geometry.Parse(lewo ? "M15,6 H1 M7,0.5 L1,6 L7,11.5" : "M0,6 H14 M8,0.5 L14,6 L8,11.5"), Stroke = Kolo.Mieta, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        // przycisk z lewej wyspy: kula z rysunkiem albo rysunek z napisem
        Button Nawiguj(string klucz, string nazwa, string rys, Action a, string opis, bool mieta = false, UIElement znak = null)
        {
            Button b; UIElement z = znak; if (z == null) { var im = new Image { Source = Kolo.Rysunek(rys), Width = napisy ? 26 : 31, Height = napisy ? 26 : 31, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); z = im; }
            if (napisy) { b = Okno.Przycisk("", 15, a, mieta); b.Height = G; b.Padding = new Thickness(12, 0, 15, 1); var s = new StackPanel { Orientation = Orientation.Horizontal }; s.Children.Add(z); var t = Kolo.T(nazwa, 15); t.Margin = new Thickness(8, 0, 0, 0); s.Children.Add(t); b.Content = s; }
            else { var g = new Grid { Width = G, Height = G }; g.Children.Add(z); b = new Kolo(G, Kolo.TloProgram, mieta ? Kolo.Mieta : Kolo.Linia) { Content = g }; b.Click += (q, e) => a(); }
            b.Margin = new Thickness(2, 0, 2, 0); b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = Listwa.Dymek(napisy || opis == nazwa ? opis : nazwa + "\n" + opis); System.Windows.Automation.AutomationProperties.SetName(b, nazwa); if (klucz != null) lewa.Children.Add(Znacz(b, klucz)); return b;
        }
        static Border Liczba(string t, bool mieta) { var li = Kolo.T(t, 11.5, null, Kolo.Ciemny); li.VerticalAlignment = VerticalAlignment.Center; return new Border { Child = li, MinWidth = 19, Height = 19, CornerRadius = new CornerRadius(9.5), Background = mieta ? Kolo.Mieta : Kolo.B(0xFFB5A6FF), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, -5, 0), IsHitTestVisible = false }; }

        bool ChceNapisy => szer >= 1400 && (o.U.SteryNapisy || o.U.Prowadz);
        // od nowa także po zmianie wyglądu jasny/ciemny
        internal void Buduj()
        {
            Pusc(false); ZamknijGrupe(); podglad.Schowaj(); kacik?.Koniec(); prawa.Children.Clear(); oknoP.Children.Clear(); kola.Children.Clear(); bylo.Clear(); czekaja.Clear(); stan = ""; Lampki = null; lampkiCo = null;
            kacik = new Kacik(Odswiez); godzina = Kolo.T("", 17); czas = Okno.Przycisk("", 17, () => Kregi(() => o.Kalendarz(DateTime.Today)), false); znaki = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; znakiJakie = null; var gz = new StackPanel { Orientation = Orientation.Horizontal }; gz.Children.Add(znaki); gz.Children.Add(godzina); czas.Content = gz; czas.Height = 48; czas.Padding = new Thickness(12, 0, 12, 1); czas.VerticalAlignment = VerticalAlignment.Center; czas.BorderBrush = czas.Background = Brushes.Transparent; czas.ToolTip = Listwa.Dymek(Tr("Kalendarz")); System.Windows.Automation.AutomationProperties.SetName(czas, Tr("Kalendarz"));
            napisyW = 0; BudujLewa(ChceNapisy); Szerokosc(szer);
        }
        // pole szukania jest zawsze to samo, więc ktoś, kto właśnie pisze, nie traci liter
        void BudujLewa(bool zNapisami)
        {
            napisy = zNapisami; bool pisze = pole.IsKeyboardFocused; foreach (var x in lewa.Children.OfType<UIElement>().Where(x => x != szuk).ToList()) lewa.Children.Remove(x); if (lupa != null) szuk.Children.Remove(lupa); if (!lewa.Children.Contains(szuk)) lewa.Children.Add(szuk);
            Strzalki(); krokiJakie = null;
            kregi = Nawiguj("kosmos", Tr("Kosmos"), "o-planeta", () => { if (dom) o.DoKregow(); else o.KosmosStrony(Strona); }, Tr("Wraca na początek. Nic się nie zamyka"), true); if (!dom && !o.U.ZnaPowrot)
            {
                kregi.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.45, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(8) });   // pulsuje przez chwilę po wejściu do programu, dopóki ktoś raz nie wróci - nie bez końca, bo to obciąża komputer
                kregi.Click += (s, e) => { if (o.U.ZnaPowrot) return; o.U.ZnaPowrot = true; o.U.Zapisz(); kregi.BeginAnimation(OpacityProperty, null); };
            }
            otwarte = Nawiguj("otwarte", Tr("Otwarte"), "o-okno", () => Kregi(o.Otwarte), Tr("Otwarte programy i pulpity")); if (napisy) otwarteT = (TextBlock)((Panel)otwarte.Content).Children[1]; else { var li = Liczba("0", true); otwarteT = (TextBlock)li.Child; ((Panel)otwarte.Content).Children.Add(li); }
            programy = Nawiguj("programy", Tr("Programy"), "programy", () => Kregi(o.Programy), Tr("Wszystkie programy od A do Z")); bool n = napisy; napisy = false; hi = Nawiguj("historia", Tr("Ostatnie miejsca"), "u-ostatnio", () => Kregi(o.OstatnieMiejsca), Tr("Ostatnie miejsca")); napisy = n;
            lupa = Nawiguj(null, Tr("Szukaj"), "o-lupa", () => { Szukaj(true); if (NaSzukanie != null) NaSzukanie(); else pole.Focus(); }, Tr("Szukaj")); lupa.Margin = new Thickness(); szuk.Margin = new Thickness(2, 0, 2, 0); szuk.Children.Add(lupa); Znacz(szuk, "szukaj"); PokazPole(); Uloz(lewa, _lewe); if (pisze) pole.Focus(); if (napisy) { lewa.InvalidateMeasure(); lewa.Measure(_bez); napisyW = lewa.DesiredSize.Width; } Widocznosc();
        }
        static readonly Size _bez = new Size(double.PositiveInfinity, double.PositiveInfinity);
        Button wroc, dalej; string krokiJakie;
        // „Wróć” i „Dalej” to jedna kapsuła, także z napisami; każda połowa działa osobno (właściciel 2026-12-29: „połącz to w jedno”).
        // Szkło jak w kulach obok; miętowa jest tylko strzałka, której można teraz użyć, a pod myszą jaśnieje cała połowa (makieta zatwierdzona 2026-12-29). Obwódka klawiatury pokazuje się tylko przy chodzeniu klawiszami
        static ControlTemplate Polowa(string rogi) => (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='b' CornerRadius='" + rogi + "' Background='Transparent' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Halo}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Wcisniete}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        static Style Klawisze(string rogi) => (Style)System.Windows.Markup.XamlReader.Parse("<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Control'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Control'><Border CornerRadius='" + rogi + "' BorderThickness='2' BorderBrush='{DynamicResource Mieta}'/></ControlTemplate></Setter.Value></Setter></Style>");
        const string RogiL = "22,0,0,22", RogiP = "0,22,22,0"; static readonly ControlTemplate _lewaPol = Polowa(RogiL), _prawaPol = Polowa(RogiP); static readonly Style _klawL = Klawisze(RogiL), _klawP = Klawisze(RogiP);
        void Strzalki()
        {
            Button B(string nazwa, bool lewo, Action a)
            {
                var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; var z = Strzalka(lewo); s.Children.Add(z); if (napisy) { var t = Kolo.T(nazwa, 15); t.Margin = lewo ? new Thickness(8, 0, 0, 0) : new Thickness(0, 0, 8, 0); s.Children.Insert(lewo ? 1 : 0, t); }
                var b = new Button { Template = lewo ? _lewaPol : _prawaPol, FocusVisualStyle = lewo ? _klawL : _klawP, Content = s, Tag = z, Height = G, MinWidth = 42, Padding = napisy ? new Thickness(14, 0, 14, 1) : new Thickness(11, 0, 11, 0), Cursor = System.Windows.Input.Cursors.Hand }; b.Click += (q, e) => a(); System.Windows.Automation.AutomationProperties.SetName(b, nazwa); return b;
            }
            wroc = B(Tr("Wróć"), true, () => o.Kroczek(-1, Strona)); dalej = B(Tr("Dalej"), false, () => o.Kroczek(1, Strona)); var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(wroc); p.Children.Add(new Border { Width = 1, Height = 22, Background = Kolo.Linia, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }); p.Children.Add(dalej);
            var g = new Grid { Height = G, Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center }; void W(string tlo, double x, double gora, double dol, double moc) { var w = new Border { CornerRadius = new CornerRadius(G / 2 + x), Margin = new Thickness(-x, gora, -x, -dol), Opacity = moc, IsHitTestVisible = false }; w.SetResourceReference(Border.BackgroundProperty, tlo); g.Children.Add(w); }
            W("PigulkaCien", 4, 3, 9, 0.1); W("PigulkaCien", 2, 2, 6, 0.2); W("PigulkaCien", 1, 1, 3, 0.34); foreach (var szklo in new[] { "TloProgram", "KulaBrzeg", "KulaOdbicie", "KulaPolysk" }) W(szklo, 0, 0, 0, 1);
            g.Children.Add(p); g.Children.Add(new Border { CornerRadius = new CornerRadius(G / 2), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), IsHitTestVisible = false }); lewa.Children.Add(Znacz(g, "wroc"));
        }
        // rysowane tylko przy zmianie celu
        internal void Kroki()
        {
            if (szer <= 0) return; var c = o.CelKroku(-1, Strona); var d = o.CelKroku(1, Strona); var jakie = c?.nazwa + "|" + d?.nazwa; if (jakie == krokiJakie) return; krokiJakie = jakie;
            foreach (var (b, jest) in new[] { (wroc, c != null), (dalej, d != null) }) { ((UIElement)b.Content).Opacity = jest ? 1 : 0.45; ((System.Windows.Shapes.Path)b.Tag).Stroke = jest ? Kolo.Mieta : Kolo.Napis; } wroc.ToolTip = Listwa.Dymek(o.OpisKroku(-1, Strona)); dalej.ToolTip = Listwa.Dymek(o.OpisKroku(1, Strona));
        }
        internal void Koniec() { ZamknijGrupe(); podglad.Schowaj(); kacik.Koniec(); }
        void Widocznosc() { void W(UIElement e, double od) => e.Visibility = szer < od ? Visibility.Collapsed : Visibility.Visible; W(hi, 1000); W(programy, 860); }
        internal void Szerokosc(double w) { if (w == szer && stan != "") { Odswiez(); return; } szer = w; if (w <= 0) return; Widocznosc(); PokazPole(); stan = ""; Odswiez(); }
        // gdzie jestem na kręgach
        internal void Zaznacz(bool poczatek, bool naOtwartych, bool naProgramach) { gdzieJestem = (poczatek, naOtwartych, naProgramach); void M(Button b, bool t) => b.SetResourceReference(BorderBrushProperty, t ? "Mieta" : "Linia"); M(kregi, poczatek); M(otwarte, naOtwartych); M(programy, naProgramach); }
        (bool, bool, bool)? gdzieJestem;
        // 🗂 zarządca plików obok drążka (właściciel 2026-12-25); podczas kopiowania dookoła biegnie postęp, także gdy pracujesz w innym programie
        PierscienPostepu postep; Kolo pliki;
        FrameworkElement Pliki()
        {
            pliki = new Kolo(44, Kolo.TloProgram, Kolo.Linia); pliki.Sama(Kolo.Rysunek("zarzadca"), Tr("Zarządca plików"), 31); pliki.Click += (s, e) => Kregi(() => o.OtworzZarzadce()); postep = new PierscienPostepu(20, 4) { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var g = new Grid { Width = 44, Height = 44, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(pliki); g.Children.Add(postep); Postep(o.PostepKopii); return g;
        }
        // 🕳 kosz pod ręką także na planetach i w folderach
        internal ObrazDziury Dziura { get; private set; } internal Kolo DziuraK { get; private set; }
        internal void Postep(double p, string co = null) { if (postep == null) return; postep.Visibility = p < 0 ? Visibility.Collapsed : Visibility.Visible; postep.P = Math.Max(0, p); var t = p < 0 ? Tr("Zarządca plików: kopiuj i przenoś") : (co == null ? Tr("Kopiowanie: ") : co + ": ") + (int)(p * 100) + "%"; if (pliki.Dymek1 != t) { pliki.Dymek1 = t; pliki.ToolTip = Listwa.Dymek(t); } }
        KoloDzwonka dzwonek;
        internal void Dzwonek() => dzwonek?.Odswiez();
        IntPtr DoPisania => dom ? IntPtr.Zero : P?.Biezacy ?? IntPtr.Zero;
        internal void Jezyk() { if (jezykT != null && jezykT.Text != o.SkrotJezyka) { stan = ""; Odswiez(); } }
        Button nagranie; internal void TykNagrania() { if (nagranie != null && o.Nagrywa) Okno.Napis(nagranie).Text = "REC " + o.CzasNagrania; }
        // kółko myszy nad „Pod ręką” zmienia głośność; wartość widać chwilę zamiast godziny
        internal void PokazCzas(bool tak) => godzina.Opacity = tak ? 1 : 0;
        internal void Glosnosc(int v) => godzina.Text = v + "%";

        // ustawiony minutnik, alarm i przypomnienie: ikony przy godzinie, szczegóły w dymku
        void Znaki()
        {
            var l = Okno.Ustawione(DateTime.Now); var jakie = string.Join("\n", l.Select(x => x.Opis)); if (jakie == znakiJakie) return; znakiJakie = jakie; znaki.Children.Clear();
            foreach (var x in l) znaki.Children.Add(new Image { Source = Kolo.Rysunek(x.Rys), Width = 20, Height = 20, Margin = new Thickness(0, 0, 6, 0) }); czas.ToolTip = Listwa.Dymek(jakie == "" ? Tr("Kalendarz") : jakie);
        }
        // 🎛 kapsuła „Stan”: małe znaki, na które zerka się rzadziej; kliknięcie rozwija je nad Sterami z podpisami, a każdy robi to, co dotąd jego kula
        TextBlock jezykT; Kolo programyK;
        Button KapsulaStanu(bool pulpity, bool jezyki)
        {
            var l = new List<(UIElement znak, WpisSterow x, string opis)>(); void D(UIElement znak, ImageSource obraz, string nazwa, string opis, Action a) => l.Add((znak, new WpisSterow { K = "stan:" + nazwa, Nazwa = nazwa, Obraz = obraz, A = a }, opis)); Image I(ImageSource z) => new Image { Source = z, Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center }; Button b = null;
            if (pulpity)
            {
                // wszystkie pulpity od razu: ten, na którym się jest, cały wypełniony kolorem (makieta A, właściciel 2026-12-29), przejście jednym kliknięciem (właściciel 2026-12-28: „nie pokazuje, że są dwa”)
                bool oba = o.ObaTeraz; int tu = Strona >= 0 ? o.PulpitStrony(Strona) : o.Pulpit.Teraz, ile = o.Pulpit.Ile; var ikony = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                for (int i = 0; i < ile; i++)
                {
                    int nr = i; bool widac = i == tu || oba && (o.PulpitStrony(0) == i || o.PulpitStrony(1) == i); if (ile <= 3 || widac) ikony.Children.Add(new Viewbox { Child = ZnakNumeru(i + 1, i == tu), Width = 24, Height = 24, Opacity = widac ? 1 : 0.45, Margin = new Thickness(ikony.Children.Count == 0 ? 0 : 5, 0, 0, 0) });
                    l.Add((i == 0 ? ikony : null, new WpisSterow { K = "stan:pulpit" + i, Nazwa = o.Pulpit.Nazwa(i), Obraz = ObrazNumeru(i + 1), Teraz = i == tu && !oba, A = () => o.PrzejdzNaPulpit(nr) }, o.Pulpit.Nazwa(i) + (i == tu ? " – " + Tr("Jesteś tutaj") : "") + (ile > 1 && i == ile - 1 ? "\n" + Okno.OpisSkrotu(ile) : "")));
                }
                if (ile > 1) l.Add((null, new WpisSterow { K = "stan:oba", Nazwa = Tr("Oba naraz"), Obraz = PanelWindows.Obraz(Okno.ZnakOba, 0xFF5FE3C0), Teraz = oba, A = o.ObaPulpity }, null)); if (ile < Pulpity.Najwiecej) l.Add((null, new WpisSterow { K = "stan:nowy", Nazwa = Tr("Nowy pulpit"), Obraz = PanelWindows.Obraz(Okno.ZnakPlus, 0xFF5FE3C0), A = () => o.PrzejdzNaPulpit(o.KolejnyPulpit()) }, null));
                if (ile > 1) l.Add((null, new WpisSterow { K = "stan:zamknij", Nazwa = Tr("Zamknij pulpit"), Obraz = PanelWindows.Obraz(Okno.ZnakBezPulpitu, 0xFFFF6B7A), A = () => Kregi(o.KtoryZamknac) }, null));
            }
            if (o.KilkaEkranow) { bool dwa = !o.U.JedenEkran; var z = PanelWindows.Obraz(dwa ? Okno.ZnakEkranow : Okno.ZnakEkranu, 0xFF5FE3C0); D(I(z), z, Tr(dwa ? "Dwa ekrany" : "Jeden ekran"), Tr(dwa ? "Dwa ekrany" : "Jeden ekran"), o.PrzelaczEkrany); }
            foreach (var s in kacik.Stany) { UIElement z = I(s.Obraz); if (s.Liczba != "") { var t = Kolo.T(s.Liczba, 12.5, null, Kolo.Mieta); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(3, 0, 0, 0); var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(z); p.Children.Add(t); z = p; } var te = s.Klucz; D(z, s.Obraz, s.Nazwa, s.Opis, () => Kregi(() => o.OtworzTemat(te))); }
            jezykT = null; if (jezyki) { jezykT = Kolo.T(o.SkrotJezyka, 14); jezykT.VerticalAlignment = VerticalAlignment.Center; D(jezykT, Kolo.Rysunek("p-klawiatura"), o.NazwaJezyka, Tr("Klawiatura: ") + o.NazwaJezyka, () => o.ZmienJezyk(DoPisania)); }
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var (z, _, _) in l) if (z != null) { ((FrameworkElement)z).Margin = new Thickness(sp.Children.Count == 0 ? 0 : 13, 0, 0, 0); sp.Children.Add(z); }
            b = Okno.Przycisk("", 14, () => { if (grupaTeraz == "stan") { ZamknijGrupe(); return; } Panel1("stan", Tr("Stan"), l.Select(x => x.x).ToList(), b, null, Okno.WpisH); }, false); b.Content = sp; b.Height = G; b.Padding = new Thickness(15, 0, 15, 1); b.Margin = new Thickness(2, 0, 2, 0); b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = Listwa.Dymek(string.Join("\n", l.Where(x => x.opis != null).Select(x => x.opis))); System.Windows.Automation.AutomationProperties.SetName(b, Tr("Stan komputera")); return b;
        }
        void KoszIWylaczanie(FrameworkElement przy)
        {
            if (grupaTeraz == "koszw") { ZamknijGrupe(); return; } var l = new List<WpisSterow> { new WpisSterow { K = "stan:kosz", Nazwa = Tr("Kosz") + (o.WKoszu > 0 ? " (" + o.WKoszu + ")" : ""), Obraz = ObrazDziury.Ikona(o.WKoszu > 0), A = () => Kregi(o.OtworzKosz) } };
            foreach (var (nazwa, rys, a) in o.OpcjeWylaczania()) l.Add(new WpisSterow { K = "stan:" + rys, Nazwa = nazwa, Obraz = Kolo.Rysunek(rys), A = () => Kregi(a) }); Panel1("koszw", Tr("Kosz i wyłączanie"), l, przy, (c, k, x, p) => { if (x.K == "stan:kosz") c.Children.Add(new System.Windows.Shapes.Line { X1 = p.X + 50, X2 = p.X + 50, Y1 = p.Y - 24, Y2 = p.Y + 40, Stroke = Kolo.Linia, StrokeThickness = 1.2, IsHitTestVisible = false }); }, Okno.WpisH);
        }
        void Panel1(string klucz, string nazwa, List<WpisSterow> l, FrameworkElement przy, Action<Canvas, Kolo, WpisSterow, Point> ozdob, double wysW)
        {
            podglad.Schowaj(); if (dom) o.PokazGrupe(klucz, l, przy, nazwa, ozdob, wysW); else NadProgramem(klucz, l, przy, nazwa, ozdob, wysW);
        }

        internal void Odswiez()
        {
            if (szer <= 0 || rusza) return; Kroki(); var t = DateTime.Now.ToString("HH:mm"); if (godzina.Text != t) godzina.Text = t; Znaki(); kacik.Odswiez(); int st = Strona; IntPtr biezacy = st < 0 ? P?.Biezacy ?? IntPtr.Zero : dom ? IntPtr.Zero : P.OknoStrony(st);
            var l = (st < 0 && !o.ObaTeraz ? o.OtwarteWszedzie() : o.OtwarteStrony(st)).OrderBy(x => bylo.ContainsKey(x.h) ? 0 : 1).ToList(); var kolej = bylo.Keys.Where(h => l.Any(x => x.h == h)).Concat(l.Select(x => x.h)).Distinct().ToList();   // stałe miejsca: nowe dochodzą z prawej
            // ulubione stoją zawsze pierwsze i na swoich miejscach: działające jako swoje okna, reszta czeka na kliknięcie; dalej pozostałe działające
            var ul = o.NaListwie(); var wpisy = new List<(IntPtr h, Rzecz r)>(); foreach (var r in ul) { var ok = kolej.Where(h => o.JegoOkno(r, h, l.First(x => x.h == h).prog)).ToList(); if (ok.Count == 0) wpisy.Add((IntPtr.Zero, r)); foreach (var h in ok) wpisy.Add((h, r)); } wpisy = wpisy.Concat(kolej.Where(h => !dom || !o.NaOrbicie(h)).Select(h => (h, (Rzecz)null))).GroupBy(x => x.h != IntPtr.Zero ? x.h.ToString() : x.Item2.Id).Select(x => x.First()).ToList();
            var wszystkie = wpisy.Select(x => { var prog = x.h == IntPtr.Zero ? x.r.Cel : l.First(y => y.h == x.h).prog; return new WpisSterow { H = x.h, R = x.r, Prog = prog, K = Okno.KluczSterow(x.r ?? o.RzeczProgramu(prog), prog), Teraz = x.h != IntPtr.Zero && (x.h == biezacy || P != null && P.WParze(x.h) && P.WParze(biezacy)) }; }).ToList(); WszystkieWpisy = wszystkie; var (naWierzchu, grupy) = o.PodzielStery(wszystkie);
            // co działa, wychodzi na środek; grupa zostaje, jeśli ma coś swojego, a nie tylko program, który jest tu, bo działa
            var luzem = wszystkie.Where(x => x.H != IntPtr.Zero || naWierzchu.Contains(x)).ToList(); bool Swoj(WpisSterow x) => x.H == IntPtr.Zero || x.K.StartsWith("r:", StringComparison.Ordinal) && o.U.Listwa.Contains(x.K.Substring(2)); var widoczne = grupy.Where(g => g.l.Any(Swoj)).ToList();
            int tuIle = st < 0 ? l.Count(x => o.Pulpit.Tutaj(x.h)) : l.Count; var ot = o.NapisOtwarte(tuIle, st); var no = napisy ? ot : tuIle.ToString(); if (otwarteT.Text != no) { otwarteT.Text = no; if (!napisy) ((UIElement)otwarteT.Parent).Visibility = tuIle > 0 ? Visibility.Visible : Visibility.Collapsed; System.Windows.Automation.AutomationProperties.SetName(otwarte, ot); otwarte.ToolTip = Listwa.Dymek(ot + "\n" + Tr("Otwarte programy i pulpity")); }
            var lam = szer < 900 ? new List<string>() : o.LampkiCo(); var lamS = string.Join(",", lam); if (lamS != lampkiCo) { lampkiCo = lamS; stan = ""; if (Lampki != null) prawa.Children.Remove(Lampki); Lampki = null; if (lam.Count > 0) { var x = Lampki = new LampkiSterow(lam) { Margin = new Thickness(2, 0, 2, 0) }; x.IsVisibleChanged += (s, e) => o.RuszKokpit(); x.MouseLeftButtonUp += (s, e) => { e.Handled = true; var d = x.DyskPod(e.GetPosition(x).X); if (d != null) Kregi(() => o.OtworzDysk(d, null)); else x.PokazIle(); }; x.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(o.MenuLampek); }; } }
            bool pulpityTu = P != null && o.PulpityNaWierzchu, jezyki = o.SprawdzJezyk(DoPisania); string nowy = (jezyki ? "J" + o.SkrotJezyka : "") + (o.KilkaEkranow ? o.U.JedenEkran ? "E1" : "E2" : "") + (pulpityTu ? "P" + o.Pulpit.Teraz + "/" + o.Pulpit.Ile + o.ObaTeraz + string.Join(",", Enumerable.Range(0, o.Pulpit.Ile).Select(o.Pulpit.Nazwa)) : "") + o.U.Dziura + (o.U.ProgramyWSterach ? "Z" : "") + "@" + string.Join("|", luzem.Select(x => x.K + x.H + "." + o.Pulpit.Gdzie(x.H))) + "/" + string.Join("|", widoczne.Select(g => g.m + ":" + string.Join(";", g.l.Select(x => x.K + x.H)))) + "/" + string.Join("|", o.U.KolejSterow) + "#" + biezacy + (P?.Teraz ?? IntPtr.Zero) + (P?.Oba ?? false) + st + (P?.Para ?? false) + (P?.Pion ?? false) + (P?.Czeka ?? false) + szer + "," + znaki.Children.Count + "," + kacik.Nr + ChceNapisy + szuka + (o.Nagrywa ? "*" : ""); if (nowy == stan) { Tytuly(); return; } stan = nowy;

            Uloz(lewa, _lewe);
            // ---------- otwarte okno ----------
            oknoP.Children.Clear(); void Oknowy(string kl, string nazwa, string rys, Action a) { var k = new Kolo(G, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Listwa.Dymek(nazwa) }; k.Sama(Kolo.Rysunek(rys), nazwa, 30); k.Click += (s, e) => a(); oknoP.Children.Add(Znacz(k, kl)); }
            var tw = st < 0 ? P?.Teraz ?? IntPtr.Zero : biezacy; if (!dom && tw != IntPtr.Zero)
            {
                bool para = P.WParze(tw); if (para) Oknowy("uklad", Tr(P.Pion ? "Ustaw obok siebie" : "Ustaw jeden nad drugim"), P.Pion ? "obok-poziom" : "obok-pion", () => { Dzwiek.Graj("odlozenie"); P.Obroc(); });
                if (para) Oknowy("obok", Tr("Tylko ten"), "o-okno", P.Sam); else if (st < 0) Oknowy("obok", Tr("Obok"), "obok-poziom", () => o.Obok(tw));   // „Obok” tylko na jednym pulpicie (właściciel 2026-12-29)
            }
            if (!dom && biezacy != IntPtr.Zero) Oknowy("zamknij", Tr("Zamknij ten program"), "o-zamknij", () => o.ZamknijOkno(biezacy)); Uloz(oknoP, Rzeczy(oknoP).Select(Klucz).ToList()); ((UIElement)oknoP.Parent).Visibility = oknoP.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            // ---------- komputer ----------
            prawa.Children.Clear(); nagranie = null; T Dodaj<T>(T e, string kl) where T : FrameworkElement { e.Margin = new Thickness(2, 0, 2, 0); e.VerticalAlignment = VerticalAlignment.Center; prawa.Children.Add(Znacz(e, kl)); return e; } if (o.Nagrywa)
            {
                // trwa nagrywanie ekranu: czas i zakończenie są pod ręką także nad programem
                nagranie = Dodaj(Okno.Przycisk("REC " + o.CzasNagrania, 15, o.PrzelaczNagrywanie, false), "nagranie"); nagranie.Height = G; nagranie.MinWidth = 92; nagranie.BorderBrush = Kolo.B(0xFFFF6B6B); nagranie.ToolTip = Listwa.Dymek(Tr("Zakończ nagrywanie")); System.Windows.Automation.AutomationProperties.SetName(nagranie, Tr("Zakończ nagrywanie"));
            }
            var pr = Dodaj(new Kolo(G, Kolo.TloProgram, Kolo.Linia), "reka"); pr.Sama(Kolo.Rysunek("joystick"), Tr("Pod ręką"), 32); pr.ToolTip = Listwa.Dymek(Tr("Pod ręką: głośność, jasność, Wi-Fi i inne")); pr.Click += (s, e) => Kregi(() => o.PodReka(IntPtr.Zero)); pr.MouseWheel += (s, e) => o.GlosniejCiszej(e.Delta > 0 ? 4 : -4); postep = null; bool pol = o.ObaTeraz, razem = o.DziuraZWylaczaniem;   // na połowie ekranu zarządcy ustępują miejsca otwartym programom; są w Kosmosie
            if (!pol && szer >= (dom ? 800 : 900)) Dodaj(Pliki(), "pliki"); programyK = null; if (!pol && o.U.ProgramyWSterach && szer >= 900) { programyK = Dodaj(new Kolo(G, Kolo.TloProgram, Kolo.Linia), "programyz"); programyK.Sama(Kolo.Rysunek("odinstaluj"), Tr("Zarządca programów"), 30); programyK.ToolTip = Listwa.Dymek(Tr("Zarządca programów")); programyK.Click += (s, e) => Kregi(o.OtworzProgramy); } if (Lampki != null) Dodaj(Lampki, "lampki");
            stanK = Dodaj(KapsulaStanu(pulpityTu, jezyki), "stan"); Dziura = null; DziuraK = null; if (!razem && o.DziuraWSterach && szer >= 960) { (DziuraK, Dziura) = ObrazDziury.Kula(50, Tr("Kosz")); Dodaj(DziuraK, "dziura"); o.PodlaczDziure(DziuraK, () => Kregi(o.OtworzKosz)); o.UstawDziureSterow(Dziura); }
            dzwonek = null; if (szer >= (dom ? 700 : 800)) dzwonek = Dodaj(new KoloDzwonka(o, () => Kregi(o.OtworzPowiadomienia)), "dzwonek"); Dodaj(czas, "czas"); czas.Margin = new Thickness();
            if (razem) { (DziuraK, Dziura) = ObrazDziury.Kula(48, Tr("Kosz i wyłączanie")); var dz = Dodaj(DziuraK, "wylacz"); dz.ToolTip = Listwa.Dymek(Tr("Kosz i wyłączanie") + "\n" + Tr("Przeciągnij tu plik, a wpadnie do kosza")); dz.Click += (s, e) => KoszIWylaczanie(dz); dz.MouseRightButtonUp += (s, e) => { e.Handled = true; KoszIWylaczanie(dz); }; o.UstawDziureSterow(Dziura); }
            else if (dom || szer >= 900) { var wy = Dodaj(new Kolo(G, Kolo.TloProgram, Kolo.Linia), "wylacz"); wy.Sama(Kolo.Rysunek("wylacz"), Tr("Wyłączanie"), 33); wy.ToolTip = Listwa.Dymek(Tr("Uśpij, wyłącz, uruchom ponownie albo wyloguj")); wy.Click += (s, e) => Kregi(o.Wylaczanie); }   // na wąskim ekranie pod programem brakuje miejsca - zostaje w Kosmosie
            Uloz(prawa, Rzeczy(prawa).Select(Klucz).ToList());

            // ---------- programy: ile naprawdę zostaje miejsca ----------
            Widocznosc(); double Szer(StackPanel p) { if (p.Children.Count == 0) return 0; p.InvalidateMeasure(); p.Measure(_bez); return p.DesiredSize.Width + 12; } if (napisy != ChceNapisy && (!ChceNapisy || napisyW == 0)) BudujLewa(ChceNapisy);
            double stale = Szer(oknoP) + Szer(prawa); double Zostaje(double lewy) => szer - 2 * BrzegW - lewy - stale - 12; var nazwyW = luzem.Select(x => { if (x.H == IntPtr.Zero) return D + 10; var n = Kolo.T(Nazwa(x, luzem), 15); n.TextWrapping = TextWrapping.NoWrap; n.Measure(_bez); return D + 8 + Math.Min(NazwaW, n.DesiredSize.Width) + 16 + 10; }).Sum(); double grupaW = widoczne.Count > 0 ? D + 14 : 0, ikonyW = luzem.Count * (D + 10), lewaW = Szer(lewa);
            if (napisy && ikonyW + grupaW > Zostaje(lewaW)) { BudujLewa(false); lewaW = Szer(lewa); } else if (!napisy && ChceNapisy && ikonyW + grupaW <= Zostaje(napisyW + 12)) { BudujLewa(true); lewaW = Szer(lewa); } if (napisy && otwarteT.Text != ot) otwarteT.Text = ot; else if (!napisy) { otwarteT.Text = l.Count.ToString(); ((UIElement)otwarteT.Parent).Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; } Kroki(); if (gdzieJestem is var (g1, g2, g3)) Zaznacz(g1, g2, g3);
            bool zNazwa = nazwyW + grupaW <= Zostaje(lewaW); int ile = (int)((Zostaje(lewaW) - (D + 14)) / (D + 10)); int trzeba = Math.Min(luzem.Count, pol ? 3 : 1); foreach (var x in new UIElement[] { programyK, hi, razem ? null : DziuraK, pliki?.Parent as UIElement }) { if (ile >= trzeba) break; if (x == null) continue; x.Visibility = Visibility.Collapsed; lewaW = Szer(lewa); stale = Szer(oknoP) + Szer(prawa); ile = (int)((Zostaje(lewaW) - (D + 14)) / (D + 10)); }   // to, co jest też w Kosmosie, ustępuje programom i kontrolkom
            if (ile < 1 && Lampki != null) { prawa.Children.Remove(Lampki); stale = Szer(oknoP) + Szer(prawa); ile = (int)((Zostaje(lewaW) - (D + 14)) / (D + 10)); }
            if (!zNazwa && ikonyW + grupaW > Zostaje(lewaW))
            {
                // za ciasno: programy z końca czekają w swoich grupach, a ten na wierzchu zostaje na środku
                var zostaje = luzem.OrderByDescending(x => x.Teraz).Take(Math.Max(1, ile)).ToList(); var reszta = luzem.Where(x => !zostaje.Contains(x)).ToList(); luzem = luzem.Where(zostaje.Contains).ToList(); var bez = reszta.Where(naWierzchu.Contains).ToList(); widoczne = grupy.Where(g => g.l.Any(x => Swoj(x) || reszta.Contains(x))).ToList(); if (bez.Count > 0) widoczne = widoczne.Where(g => g.m != Okno.Pozostale).Concat(new[] { (Okno.Pozostale, bez.Concat(grupy.Where(g => g.m == Okno.Pozostale).SelectMany(g => g.l)).ToList()) }).ToList();
            }
            wGrupie.Clear(); foreach (var g in kola.Children.OfType<Grid>()) foreach (var b in g.Children.OfType<Button>()) if (b.Content is StackPanel sp) sp.Children.Clear(); kola.Children.Clear(); var stareK = new Dictionary<IntPtr, Kolo>(bylo); bylo.Clear();
            foreach (var x in luzem)
            {
                var h = x.H; var r = x.R; if (h == IntPtr.Zero)
                {
                    if (!czekaja.TryGetValue(r.Id, out var c)) { c = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0), R = r, Srodek = new Point(o.ActualWidth / 2, o.ActualHeight / 2) }; var ck = c; c.Sama(r.Ikona, r.Nazwa, D * 0.6); if (r.Ikona == null) o.DajIkone(r, z => ck.Obraz(z)); c.ToolTip = Listwa.Dymek(r.Nazwa); c.Click += (s, e) => { o.PracujTu(Strona); o.Otworz(r, ck.Srodek); }; c.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(() => o.Menu(ck, ck.Srodek)); }; czekaja[r.Id] = c; }
                    kola.Children.Add(Znacz(c, x.K)); continue;
                }
                var prog = x.Prog; bool swieze = !stareK.TryGetValue(h, out var k); void Klik() { if (!dom) P?.NieCzekajNaDrugi(); o.ZeSterow(h, k); }
                if (swieze) { k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { WSieci = o.ProgramWSieci(prog) }; var kk = k; k.Sama(o.IkonaProgramu(prog, i => { if (i != null) kk.Obraz(i); }), System.IO.Path.GetFileNameWithoutExtension(prog), D * 0.6); k.Click += (s, e) => { if (!dom) P?.NieCzekajNaDrugi(); o.ZeSterow(h, kk); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; o.MenuOkna(h, prog); }; podglad.Podlacz(k, h, prog); }
                k.IsHitTestVisible = !zNazwa; k.Focusable = !zNazwa; k.BorderBrush = zNazwa ? Kolo.Linia : Kolo.Mieta; k.Tag = x.Teraz && !zNazwa ? 3.5 : 1.2; Kreska(k, zNazwa ? 0 : x.Teraz ? 18 : 8); k.Numer(o.Pulpit.Ile > 1 ? o.Pulpit.Gdzie(h) + 1 : 0); bylo[h] = k; if (!zNazwa) { k.Margin = new Thickness(5, 0, 5, 0); kola.Children.Add(Znacz(k, x.K)); }
                else
                {
                    // kafel: kula programu i nazwa w jednej kapsule
                    k.Margin = new Thickness(); var nazwa = Nazwa(x, luzem); var n = Kolo.T(nazwa, 15); n.TextWrapping = TextWrapping.NoWrap; var s1 = new StackPanel { Orientation = Orientation.Horizontal }; s1.Children.Add(k); s1.Children.Add(new Przewijany(n, NazwaW) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) }); var b = Okno.Przycisk("", 15, Klik, x.Teraz); b.Content = s1; b.Height = D + 2; b.Padding = new Thickness(0, 0, 15, 0); if (x.Teraz) b.BorderThickness = new Thickness(2); System.Windows.Automation.AutomationProperties.SetName(b, nazwa); b.MouseRightButtonUp += (s, e) => { e.Handled = true; o.MenuOkna(h, prog); }; podglad.Podlacz(b, h, prog);
                    var g = new Grid { Margin = new Thickness(5, 0, 5, 0) }; g.Children.Add(b); g.Children.Add(new Border { Width = x.Teraz ? 22 : 10, Height = 3.5, CornerRadius = new CornerRadius(1.75), Background = Kolo.Mieta, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, -5), IsHitTestVisible = false }); kola.Children.Add(Znacz(g, x.K));
                }
                if (swieze) k.Wplyn(new Point(k.Srodek.X, k.Srodek.Y + 30), false, 0);
            }
            // jedna grupa stoi sama, bo wspólna kula byłaby tylko dodatkowym kliknięciem
            if (widoczne.Count > 0) { var gk = widoczne.Count == 1 ? Grupa(widoczne[0].m, widoczne[0].l) : KulaGrup(widoczne); foreach (var g in widoczne) foreach (var x in g.l) if (!bylo.ContainsKey(x.H)) wGrupie[x.H] = gk; kola.Children.Add(Znacz(gk, widoczne.Count == 1 ? "g:" + widoczne[0].m : KluczGrup)); }
            Uloz(kola, Rzeczy(kola).Select(Klucz).Distinct().ToList()); ((UIElement)kola.Parent).Visibility = kola.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Tytuly();
        }
        // dwa okna tego samego programu rozróżnia ich własny tytuł
        string Nazwa(WpisSterow x, List<WpisSterow> l) => l.Count(q => q.K == x.K) > 1 && x.H != IntPtr.Zero && Win.Tytul(x.H) is string t && t != "" ? t : o.NazwaWpisu(x);
        // kółko programu albo jego grupy: tam wlatuje zwijane okno
        readonly Dictionary<IntPtr, Kolo> wGrupie = new Dictionary<IntPtr, Kolo>(); internal Kolo KoloProgramu(IntPtr h) { if (!IsVisible) return null; var k = bylo.TryGetValue(h, out var a) ? a : wGrupie.TryGetValue(h, out var b) ? b : null; return k != null && k.IsVisible && k.ActualWidth > 0 ? k : null; }
        internal Kolo KoloCzekajace(string prog) => czekaja.Values.FirstOrDefault(k => k.IsVisible && k.ActualWidth > 0 && o.ToSamo(k.R, prog));   // program przypięty w Sterach, który nie działa
        static readonly List<string> _lewe = new List<string> { "wroc", "kosmos", "otwarte", "programy", "historia", "szukaj" };
        internal List<WpisSterow> WszystkieWpisy { get; private set; } = new List<WpisSterow>();
        // kreska pod kulą: krótka - działa, dłuższa - jest na wierzchu, żadnej - czeka
        internal static void Kreska(Kolo k, double szer)
        {
            var g = k.Content as Grid; var kr = g?.Children.OfType<Border>().FirstOrDefault(b => ReferenceEquals(b.Tag, _kreska)); if (kr == null) { if (szer <= 0) return; var c = (UIElement)k.Content; k.Content = null; g = new Grid { Width = k.D, Height = k.D }; g.Children.Add(c); kr = new Border { Tag = _kreska, Height = 3.5, CornerRadius = new CornerRadius(1.75), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, -7), IsHitTestVisible = false }; g.Children.Add(kr); k.Content = g; }
            kr.Width = Math.Max(0, szer); kr.Background = Kolo.Mieta;
        }
        static readonly object _kreska = new object();
        // planeta z pierścieniem i liczbą; treść kuli zostaje między tylną a przednią połową pierścienia
        static void Pierscien(Kolo k, string liczba, bool mieta)
        {
            double d = k.D, rx = d * 0.64, ry = d * 0.2; if (!(k.Content is Grid g && g.Width == d)) { var c = (UIElement)k.Content; k.Content = null; g = new Grid { Width = d, Height = d }; g.Children.Add(c); k.Content = g; }
            Canvas Pol(bool przod) { var p = new Canvas { IsHitTestVisible = false }; p.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(FormattableString.Invariant($"M{d / 2 - rx},{d / 2}A{rx},{ry} 0 0 {(przod ? 0 : 1)} {d / 2 + rx},{d / 2}")), Stroke = Kolo.B(0xBFB5A6FF), StrokeThickness = 1.6, IsHitTestVisible = false, RenderTransform = new RotateTransform(-20, d / 2, d / 2), Stretch = Stretch.None }); return p; }
            g.Children.Insert(0, Pol(false)); g.Children.Add(Pol(true)); if (liczba != "") g.Children.Add(Liczba(liczba, mieta));
        }
        static int Programow(IEnumerable<WpisSterow> l) => l.Select(x => x.K).Distinct().Count();
        static string IleDziala(List<WpisSterow> l) { int n = Programow(l.Where(x => x.H != IntPtr.Zero)); return n == 0 ? Tr("nic nie działa") : n + Tr(n == 1 ? " działa" : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? " działają" : " działa "); }
        void Otworz(string m, List<WpisSterow> l, FrameworkElement k) { podglad.Schowaj(); if (dom) o.PokazGrupe(m, l, k); else if (grupaTeraz == m) ZamknijGrupe(); else NadProgramem(m, l, k); }
        // grupa: planeta z pierścieniem, liczba programów i kreska, gdy któryś działa
        Kolo Grupa(string m, List<WpisSterow> l)
        {
            bool dziala = l.Any(x => x.H != IntPtr.Zero), teraz = l.Any(x => x.Teraz && !bylo.ContainsKey(x.H)); var nazwa = o.NazwaGrupy(m); var k = new Kolo(D, Kolo.TloProgram, teraz ? Kolo.Mieta : Kolo.Linia) { Margin = new Thickness(szer < 760 ? 5 : 7, 0, szer < 760 ? 5 : 7, 0), ToolTip = Listwa.Dymek(nazwa + ": " + string.Join(", ", l.Select(o.NazwaWpisu).Distinct())) }; k.Tag = teraz ? 3.5 : 1.2; k.Sama(o.ObrazGrupy(m), nazwa, D * 0.62); Kreska(k, dziala ? teraz ? 18 : 8 : 0); Pierscien(k, Programow(l).ToString(), dziala);
            System.Windows.Automation.AutomationProperties.SetName(k, nazwa); k.Click += (s, e) => Otworz(m, l, k); k.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(() => o.UlozGrupe(m, l)); }; return k;
        }
        // 🪐 wszystkie grupy w jednej kuli: trzy małe obrazki, a liczba mówi, ile programów z grup działa. Kliknięcie wysuwa grupy z nazwami
        Kolo KulaGrup(List<(string m, List<WpisSterow> l)> grupy)
        {
            int dziala = Programow(grupy.SelectMany(g => g.l).Where(x => x.H != IntPtr.Zero)); var ob = new Canvas { Width = D, Height = D, IsHitTestVisible = false }; double w = D * 0.42; var gdzie = grupy.Count == 2 ? new[] { new Point(D * 0.29, D * 0.5), new Point(D * 0.71, D * 0.5) } : new[] { new Point(D * 0.5, D * 0.3), new Point(D * 0.3, D * 0.64), new Point(D * 0.7, D * 0.64) };
            for (int i = 0; i < gdzie.Length; i++) { var im = new Image { Source = o.ObrazGrupy(grupy[i].m), Width = w, Height = w }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Canvas.SetLeft(im, gdzie[i].X - w / 2); Canvas.SetTop(im, gdzie[i].Y - w / 2); ob.Children.Add(im); }
            var k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(szer < 760 ? 5 : 7, 0, szer < 760 ? 5 : 7, 0), Content = ob, ToolTip = Listwa.Dymek(Tr("Grupy: ") + string.Join(", ", grupy.Select(g => o.NazwaGrupy(g.m)))) }; Pierscien(k, dziala > 0 ? dziala.ToString() : "", true); Kreska(k, dziala > 0 ? 8 : 0); System.Windows.Automation.AutomationProperties.SetName(k, Tr("Grupy"));
            k.Click += (s, e) =>
            {
                if (grupaTeraz == KluczGrup) { ZamknijGrupe(); return; } var l = grupy.Select(g => new WpisSterow { K = "g:" + g.m, Nazwa = o.NazwaGrupy(g.m), Obraz = o.ObrazGrupy(g.m), A = () => Otworz(g.m, g.l, k) }).ToList();
                Panel1(KluczGrup, Tr("Grupy"), l, k, (pl, q, x, p) => { var g = grupy.First(z => "g:" + z.m == x.K); Pierscien(q, Programow(g.l).ToString(), g.l.Any(z => z.H != IntPtr.Zero)); q.MouseRightButtonUp += (s1, e1) => { e1.Handled = true; if (dom) o.SchowajNakladke(); else ZamknijGrupe(); Kregi(() => o.UlozGrupe(g.m, g.l)); }; var t = Kolo.T(IleDziala(g.l).Trim(), 12, FontWeights.Normal, Kolo.Szary); t.IsHitTestVisible = false; t.Measure(_bez); Canvas.SetLeft(t, p.X - t.DesiredSize.Width / 2); Canvas.SetTop(t, p.Y + q.D / 2 + 25); pl.Children.Add(t); }, Okno.WpisH + 14);
            };
            return k;
        }
        // pod programem otwarta grupa jest osobnym okienkiem, które nie zabiera klawiatury; znika po wyborze albo chwilę po zjechaniu kursorem
        System.Windows.Controls.Primitives.Popup grupaOkno; string grupaTeraz; System.Windows.Threading.DispatcherTimer grupaZ;
        void ZamknijGrupe() { grupaZ?.Stop(); grupaTeraz = null; if (grupaOkno == null) return; grupaOkno.IsOpen = false; grupaOkno.Child = null; grupaOkno = null; }
        void NadProgramem(string m, List<WpisSterow> l, FrameworkElement k, string nazwa = null, Action<Canvas, Kolo, WpisSterow, Point> ozdob = null, double wysW = Okno.WpisH)
        {
            ZamknijGrupe(); const double brzeg = 12; var s = o.Rozklad(m, l.Count, szer, wysW)?.S ?? Okno.RozmiarGrupy(l.Count, szer, wysW); void Uklad1() => NadProgramem(Okno.ZnakUkladu + m, o.WyborUkladu(m, l.Count, szer, wysW, () => NadProgramem(m, l, k, nazwa, ozdob, wysW)), k, Tr("Układ")); double kw = k.ActualWidth; double w = s.Width + 2 * brzeg, wys = s.Height + brzeg + Okno.NadSterami + (Wys - D) / 2; var pl = new Canvas { Width = w, Height = wys }; o.RysujGrupe(pl, brzeg, brzeg, s, szer, new Point(w / 2, wys + D / 2), m, l, ZamknijGrupe, Kregi, nazwa == null ? ((string, (string, Action)[])?)null : (nazwa, new (string, Action)[0]), null, 0, ozdob, wysW, Uklad1); grupaTeraz = m;
            grupaZ = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; var zeg = grupaZ; zeg.Tick += Dziennik.Pewnie(() => { zeg.Stop(); if (zeg == grupaZ && !k.IsMouseOver && !pl.IsMouseOver) ZamknijGrupe(); });
            // okienko schowane spod kursora też zgłasza, że kursor zjechał; jego zegar nie może zamknąć następnego (właściciel 2026-12-28: grupa z kuli „Grupy” znikała, zanim dało się coś włączyć)
            void Odlicz(double ms) { if (zeg != grupaZ) return; zeg.Stop(); zeg.Interval = TimeSpan.FromMilliseconds(ms); zeg.Start(); } pl.MouseEnter += (s, e) => zeg.Stop(); pl.MouseLeave += (s, e) => Odlicz(900); k.MouseLeave += (s, e) => Odlicz(900); if (!k.IsMouseOver) Odlicz(5000);   // otwarte wyżej niż kursor: jest czas do niego dojechać
            grupaOkno = new System.Windows.Controls.Primitives.Popup { AllowsTransparency = true, StaysOpen = true, PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.Fade, PlacementTarget = k, Placement = System.Windows.Controls.Primitives.PlacementMode.Top, HorizontalOffset = -(w - kw) / 2, Child = pl, IsOpen = true };
        }
        void Tytuly() { foreach (var x in bylo) if (x.Value.IsHitTestVisible) System.Windows.Automation.AutomationProperties.SetName(x.Value, Win.Tytul(x.Key)); }
    }
}
