using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace VelivoOrbit
{
    // 🪐 cały ekran w kręgach: środek (pulpit użytkownika albo tytuł miejsca) i koła wokół niego. Bez okien, siatek i list Windows.
    sealed partial class Okno : Window
    {
        enum Typ { Srodek, Miejsce, Folder, Dostosuj, Ustawienia, Temat, Dzwieki, Reka, Problem, Dodaj, Otwarte, Usuniete, WTle, Kosz, Pulpit, Zarzadca, Biblioteki, Biblioteka, Ogladane, Zestawy, Zestaw, Statystyki }
        sealed class Widok { internal Typ T; internal string Id = "", Tytul = "", Sciezka, Pokaz; internal int Obrot; internal List<Rzecz> Tresc; internal string Blad; internal Action<Rzecz> Wybor; internal bool Kazdy, Cel, Nowy, Muzyka, Zdjecia, Filmy, Nagrania; internal HashSet<string> Zazn; internal string Filtr = "", Lit, Tak; }   // Pokaz - rzecz w tym folderze, do której widok ma od razu przeskoczyć; Wybor - folder otwarty po to, żeby wskazać plik dźwięku albo obraz

        internal readonly Uklad U; readonly Czytnik cz; internal List<Rzecz> Wszystko = new List<Rzecz>();
        readonly Stack<Widok> droga = new Stack<Widok>(); Widok w = new Widok(); int obrotSrodka; bool czyta = true;
        readonly DispatcherTimer pasek = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; int pasekN, ucisza;   // pilnuje paska Windows, gdy kręgi są na wierzchu
        readonly Canvas pole = new Canvas { Background = Brushes.Transparent, ClipToBounds = true }, nakladka = new Canvas { Visibility = Visibility.Collapsed };
        readonly TextBlock stan = Kolo.T("", 15, FontWeights.Normal, Kolo.Szary), dymekT = Kolo.T("", 16); readonly Border dymek; readonly TextBox szukaj; readonly StackPanel wyniki = new StackPanel(); readonly Border wynikiR;
        readonly Dictionary<string, Point> gdzie = new Dictionary<string, Point>();
        Dictionary<string, List<IntPtr>> dziala = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }, dymekZ = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) }, zmiana = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        readonly List<FileSystemWatcher> nasluch = new List<FileSystemWatcher>(); TextBlock godzina; Border tarczaSrodka; Canvas kulaSrodka; double srSrodka; IInputElement przedNakladka;

        readonly TextBlock podpis;
        internal Okno(Czytnik c, Uklad u)
        {
            cz = c; U = u; SrebrneRamki = u.OknaElipsy; BazaWiedzy.Wolno = () => U.Nowosci; Zestaw.Realne = u.ObrazkiRealne; Czytnik.Ukryte = u.UkrytePliki; FilmTla.Przejmij(u.TloPlik); TloKosmosu.Start(u.Tlo, u.TloPlik); Kolo.Wyglad(u.Jasny); Dzwiek.Glosnosc = u.Dzwieki; Title = "Velivo Orbit"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; Z(this, BackgroundProperty, "Tapeta"); FontFamily = Kolo.Czcionka; Z(this, ForegroundProperty, "Napis"); Z(nakladka, Panel.BackgroundProperty, "Zaslona"); Z(stan, TextBlock.ForegroundProperty, "Szary"); Z(dymekT, TextBlock.ForegroundProperty, "Napis"); UseLayoutRounding = true;
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/VelivoOrbit;component/orbit.ico"));
            var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var gora = new DockPanel { Margin = new Thickness(20, 14, 20, 0), LastChildFill = true }; Pigulka(gora, Tr("Wróć do zwykłego Windows"), Close); Pigulka(gora, Tr("Ustawienia"), () => OtworzUstawienia("", null)); przWyglad = Pigulka(gora, Tr(u.Jasny ? "Ciemny" : "Jasny"), ZmienWyglad); przReka = Pigulka(gora, Tr("Pod ręką"), () => PodReka(IntPtr.Zero)); przUkladaj = Pigulka(gora, Tr("Układaj"), () => Ukladaj(!uklada)); przDodaj = Pigulka(gora, Tr("Dodaj"), () => { if (w.T == Typ.Miejsce && w.Id != "programy") DodajDo(w.Id); else Dodaj(); }); przWiecej = Pigulka(gora, Tr("Co jeszcze?"), () => { var t = wziete; wziete = null; Trzyma(); if (t != null) Menu(t, Srodek()); }); przDodaj.Visibility = przWiecej.Visibility = Visibility.Collapsed;
            stan.HorizontalAlignment = HorizontalAlignment.Left; stan.VerticalAlignment = VerticalAlignment.Center; stanOslona = new Przewijany(stan) { HorizontalAlignment = HorizontalAlignment.Left }; DockPanel.SetDock(kosmosP, Dock.Left); gora.Children.Add(kosmosP); GoraDoOkna(gora, g); gora.Children.Add(stanOslona); g.Children.Add(gora); gorne = gora.Children.OfType<Button>().ToList(); gora.SizeChanged += (s, e) => { UstawGore(); UlozGore(); };
            Grid.SetRow(pole, 1); g.Children.Add(pole);
            var (linia, pt) = PoleSzukania(); szukaj = pt; dolny = new Pasek(this, true, linia) { Height = Pasek.Wys + 1 }; Z(dolny, Border.BackgroundProperty, "Tapeta"); Grid.SetRow(dolny, 2); g.Children.Add(dolny);
            wynikiR = new Border { Width = 500, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1), Padding = new Thickness(10), Margin = new Thickness(20, 0, 20, 8), VerticalAlignment = VerticalAlignment.Bottom, Child = wyniki, Visibility = Visibility.Collapsed }; Z(wynikiR, Border.BackgroundProperty, "TloDymka"); Z(wynikiR, Border.BorderBrushProperty, "Linia"); Grid.SetRow(wynikiR, 1); g.Children.Add(wynikiR);
            PrzyciskiKosmosu(); Grid.SetRowSpan(pokaz, 3); g.Children.Add(pokaz); Grid.SetRowSpan(pokazPrzyciski, 3); g.Children.Add(pokazPrzyciski); Grid.SetRowSpan(lotPl, 3); g.Children.Add(lotPl); Grid.SetRowSpan(elOdlot, 3); g.Children.Add(elOdlot); Grid.SetRowSpan(nakladka, 3); g.Children.Add(nakladka);
            dymekT.MaxWidth = 640; dymek = new Border { CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1), Padding = new Thickness(22, 10, 22, 11), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20, 64, 20, 0), Child = dymekT, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; Z(dymek, Border.BackgroundProperty, "TloDymka"); Z(dymek, Border.BorderBrushProperty, "Mieta"); Grid.SetRowSpan(dymek, 3); g.Children.Add(dymek);
            Grid.SetRowSpan(przygaszenie, 3); g.Children.Add(przygaszenie); TloDoOkna(g); Content = g; UstawTlo(); Velivo.VelivoTlo.Podpis(this); podpis = ((Grid)Content).Children.OfType<TextBlock>().Last(); Z(podpis, TextBlock.ForegroundProperty, "Podpis"); podpis.Margin = new Thickness(0, 0, 10, Pasek.Wys + 4);

            szukaj.TextChanged += (s, e) => { Szukaj(); if (szukaj.Text.Length > 1) Zrobil(Rada.Napisz); };
            szukaj.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && wyniki.Children.Count > 0) { e.Handled = true; ((Button)wyniki.Children[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); } else if (e.Key == Key.Down && wyniki.Children.Count > 0) { e.Handled = true; ((Button)wyniki.Children[0]).Focus(); } };
            pole.SizeChanged += (s, e) => { dolny.Szerokosc(pole.ActualWidth); przWyglad.Visibility = pole.ActualWidth < 900 ? Visibility.Collapsed : Visibility.Visible; gdzie.Clear(); Rysuj(null, false); };
            pole.MouseWheel += (s, e) => Obroc(e.Delta < 0 ? 1 : -1, e.GetPosition(pole));
            pole.MouseLeftButtonDown += (s, e) => { if (ReferenceEquals(e.OriginalSource, pole)) PusteKlikniecie(); }; pole.PreviewMouseMove += (s, e) => Ciagnij(e); pole.PreviewMouseLeftButtonUp += (s, e) => Pusc(e); pole.LostMouseCapture += (s, e) => { if (ciagniete != null && pole.IsMouseCaptured == false && ruch) Porzuc(); };
            pole.MouseRightButtonUp += (s, e) => { if (ReferenceEquals(e.OriginalSource, pole) || e.OriginalSource is Shape) { e.Handled = true; Przejdz(e.GetPosition(Ekran)); } };
            // kliknięcie w tło zamyka tylko wtedy, gdy zaczęło się na tym, co teraz widać; drugie z podwójnego kliknięcia trafiało w tło świeżo otwartej grupy i zaraz ją zamykało (właściciel 2026-12-28)
            nakladka.MouseLeftButtonDown += (s, e) => naTle = ReferenceEquals(e.OriginalSource, nakladka) && unchecked(Environment.TickCount - nakladkaOd) > 500; nakladka.MouseLeftButtonUp += (s, e) => { bool tak = naTle; naTle = false; if (tak && ReferenceEquals(e.OriginalSource, nakladka)) ZamknijNakladke(); }; nakladka.MouseRightButtonUp += (s, e) => { e.Handled = true; ZamknijNakladke(); };
            PreviewMouseDown += (s, e) => { if (NaDrugiKosmos(e)) return; Boczny(e); }; PreviewKeyDown += Klawisz; PreviewTextInput += (s, e) => { if (w.T == Typ.Zarzadca && !zSzuka && nakladka.Visibility != Visibility.Visible && !szukaj.IsKeyboardFocused && e.Text.Length > 0 && char.IsLetterOrDigit(e.Text[0])) { e.Handled = true; zSzuka = true; zTu.Filtr = e.Text; zTu.Y = 0; Uloz(zTu); Rysuj(null, false); return; } if (nakladka.Visibility != Visibility.Visible && !szukaj.IsKeyboardFocused && szukajTu?.IsKeyboardFocused != true && e.Text.Length > 0 && char.IsLetterOrDigit(e.Text[0])) { szukaj.Focus(); szukaj.Text += e.Text; szukaj.CaretIndex = szukaj.Text.Length; e.Handled = true; } };
            dymekZ.Tick += (s, e) => { dymekZ.Stop(); dymek.Visibility = Visibility.Collapsed; }; int tyk = 0; zegar.Tick += Dziennik.Pewnie(() => { if (godzina != null && godzina.Text != Godzina()) { godzina.Text = Godzina(); Podsun(false); } OdswiezZnaki(); RuszKokpit(); if (U.Nowosci && WidacKosmos) DzienKosmosu.Sprawdz(); if (IsActive && ++tyk % 60 == 0) { SprawdzCzySa(); ZapytajOUlubione(); } if (IsActive && tyk % 3 == 0) { SprawdzDziala(); dolny.Odswiez(); RysujKsiezyce(); if (NaPlikach) SprawdzNowe(); Ikonki.Ukryj(); if (ciagniete == null && nakladka.Visibility != Visibility.Visible) PokazZwiniete(false); SzukajFilmow(); } }); zmiana.Tick += (s, e) => { zmiana.Stop(); Wczytaj(); };
            InputManager.Current.PreProcessInput += KlikMyszy; Closed += (s, e) => InputManager.Current.PreProcessInput -= KlikMyszy;
            Activated += (s, e) => { Waznosc.Ustaw(!Laduje); zegar.Start(); SprawdzDziala(); dolny.Odswiez(); if (IsLoaded) { ZlapOkna(); if (ciagniete == null) PokazZwiniete(false); OdswiezZywe(); SzukajFilmow(); SprawdzKosz(); SprawdzPolozenie(); SprawdzCzySa(); } if (w.T == Typ.Otwarte) Podgladaj(); if (w.T == Typ.Zarzadca) { CzytajDyski(); Czytaj(zL); Czytaj(zP); } if (IsLoaded && !zamyka && !U.ZwykleOkna && !naPulpicieW) Wlacz(); }; StateChanged += (s, e) => { if (naPulpicieW && WindowState != WindowState.Minimized) ZPulpituWindows(); }; Deactivated += (s, e) => { zegar.Stop(); Dispatcher.BeginInvoke(new Action(() => { if (kosOkienko != null && Win.InnyNaWierzchu()) ZamknijKosmos(); })); OdswiezZywe(); if (przestrzen == null) Waznosc.Ustaw(false); }; SizeChanged += (s, e) => { if (odsloniete) Odslon(true); };   // w tle program nie robi nic
            wynikiR.IsVisibleChanged += (s, e) => UstawMiniatury(); SourceInitialized += (s, e) => Przestrzen.ZwykleOkno(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            pasek.Tick += Dziennik.Pewnie(() => { var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; Przestrzen.PasekPodKregi(h); if (++pasekN % 10 == 0 && ucisza < 2 && Przestrzen.Uciszone(h)) { Dziennik.Uwaga(ucisza++ == 0 ? "Windows uznaje Orbita za pełny ekran i ucisza powiadomienia: okno niższe o jeden punkt" : "Windows dalej ucisza powiadomienia"); Przestrzen.NizszeOPunkt(h, ucisza == 1); } });
            StateChanged += (s, e) => { if (ucisza == 1) ucisza = 0; };   // po zwinięciu i powrocie okno ma znowu pełną wielkość
            Activated += (s, e) => { Przestrzen.PasekPodKregi(new System.Windows.Interop.WindowInteropHelper(this).Handle); pasek.Start(); }; Deactivated += (s, e) => { pasek.Stop(); if (przestrzen == null && !zamyka) Dispatcher.BeginInvoke(new Action(Przestrzen.PasekOddajProgramowi), DispatcherPriority.Background); };
            Przewijany.Wolno = MozePrzewijac; Loaded += (s, e) => { StartStatystyk(); KlawiszWindows.Ile = () => zamyka || powitanie != null || przestrzen == null || naPulpicieW ? 0 : Pulpit.Ile; KlawiszWindows.BezNarratora = SkrotNarratoraMilczy; KlawiszWindows.Zatrzymany = () => Dispatcher.BeginInvoke(new Action(NarratorZatrzymany)); KlawiszWindows.Skok = (nr, kier) => Dispatcher.BeginInvoke(new Action(() => SkokPulpitu(nr, kier))); KlawiszWindows.Wlacz(() => Dispatcher.BeginInvoke(new Action(() => { if (!zamyka && powitanie == null) KlawiszemDoKregow(); }))); Focus(); if ((U.Podklad != Podklad.Bez || U.TonGra) && !startWTle) WlaczPodklad(); if (startWTle) { Ikonki.Pokaz(); PokazKule(); } else { Dzwiek.Graj("start"); Powitanie(); Ikonki.Ukryj(); } Wczytaj(); ProponujPrzyStarcie(); StartSieci(); Dispatcher.BeginInvoke(new Action(() => { if (Rusza("skok")) Tunel.Przygotuj(U.Skok); }), DispatcherPriority.ApplicationIdle); Nasluchuj(); StartBudzikow(); StartPowiadomien(); StartOstrzezen(); StartSpisu(); PamietajUstawienia(); BlaskPrzyciskow.Stoi = RuchuNieMa; WlaczPada(); Microsoft.Win32.SystemEvents.SessionSwitch += Blokada; Microsoft.Win32.SystemEvents.DisplaySettingsChanged += NowyEkran; if (!u.ZwykleOkna && !startWTle) Wlacz(); }; Closing += (s, e) => { if (!PozwolZamknac() || !ZapisPrzedKoncem()) { e.Cancel = true; return; } zamyka = true; DokonczNagranie(); KoniecPodgladu(); Biblioteki.ZachowajCzasy(); Ogladane.Dane.Zapisz(); Biblioteki.Dane.Zapisz(); RuszKokpit(); ZPulpituWindows(); budzikZ.Stop(); Microsoft.Win32.SystemEvents.PowerModeChanged -= PoWybudzeniu; ZapiszHistorie(); Uzywane.Zapisz(); Statystyki.Zapisz(); Microsoft.Win32.SystemEvents.SessionSwitch -= Blokada; pasek.Stop(); KoniecOstrzezen(); KoniecSpisu(); KoniecPowiadomien(); KoniecSieci(); Wylacz(); Przestrzen.PasekOddaj(); Ikonki.Pokaz(); Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= NowyEkran; KursorOrbita.Przywroc(); }; Closed += (s, e) => { foreach (var n in nasluch) n.Dispose(); dolny.Koniec(); zegar.Stop(); zmiana.Stop(); ikony.Set(); };
            Dopowiedz();
        }
        // pole szukania z lupą - to samo na kręgach i na listwie
        internal static (Border linia, TextBox pole) PoleSzukania(string podpis = "Napisz, czego szukasz")
        {
            var x = new TextBox { FontSize = 16, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, FontFamily = Kolo.Czcionka }; Z(x, Control.ForegroundProperty, "Napis"); Z(x, System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Mieta"); System.Windows.Automation.AutomationProperties.SetName(x, Tr(podpis));
            var podp = Kolo.T(Tr(podpis), 16, FontWeights.Normal); Z(podp, TextBlock.ForegroundProperty, "Szary"); podp.HorizontalAlignment = HorizontalAlignment.Left; podp.VerticalAlignment = VerticalAlignment.Center; podp.Margin = new Thickness(3, 0, 0, 0); var podpis1 = new Przewijany(podp) { IsHitTestVisible = false }; x.TextChanged += (s, e) => podpis1.Visibility = x.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            var lupa = new System.Windows.Shapes.Path { Data = Geometry.Parse("M7,0.8 A6.2,6.2 0 1 1 6.99,0.8 Z M11.6,11.6 L16.5,16.5"), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false }; Z(lupa, Shape.StrokeProperty, "Mieta");
            var g = new Grid { Background = Brushes.Transparent }; foreach (var e in new FrameworkElement[] { podpis1, x }) { e.Margin = new Thickness(e.Margin.Left + 27, 0, 0, 0); g.Children.Add(e); } g.Children.Add(lupa);
            var linia = new Border { Height = 44, CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1.5), Padding = new Thickness(16, 0, 14, 0), Child = g, Cursor = Cursors.IBeam }; Z(linia, Border.BackgroundProperty, "TloPola"); Z(linia, Border.BorderBrushProperty, "PoleBrzeg"); x.GotKeyboardFocus += (s, e) => Z(linia, Border.BorderBrushProperty, "Mieta"); x.LostKeyboardFocus += (s, e) => Z(linia, Border.BorderBrushProperty, "PoleBrzeg"); return (linia, x);
        }
        // barwa z zasobów programu - zmienia się razem z wyglądem jasnym i ciemnym
        static void Z(FrameworkElement e, DependencyProperty p, string barwa) => e.SetResourceReference(p, barwa);
        internal void OtworzTemat(string n) { if (n == "W tle") { ProgramyWTle(); return; } if (w.T == Typ.Temat && w.Id == n) return; Wejdz(new Widok { T = Typ.Temat, Id = n, Tytul = Tr(n) }, null); }
        bool zamyka; List<Button> gorne; FrameworkElement stanOslona; Button przWyglad; readonly Pasek dolny;
        internal void ZmienWyglad()
        {
            U.Jasny = !U.Jasny; Odnow();
        }
        // po zmianie wyglądu albo tła: te same kolory we wszystkich oknach
        void Odnow()
        {
            Zapisz(); Kolo.Wyglad(U.Jasny); UstawTlo(); dolny.Buduj(); PrzyciskiKosmosu(); UlozGore(); Napis(przWyglad).Text = Tr(U.Jasny ? "Ciemny" : "Jasny"); Ukladaj(uklada); ZamknijNakladke(); Rysuj(null, false); Szukaj();
            if (listwa != null) { listwa.Close(); listwa = new Listwa(this, przestrzen); przestrzen.Listwa(listwa.Policz(), listwa.Skala); if (przestrzen.Biezacy != IntPtr.Zero) listwa.Pokaz(true); }   // zmienione z oprawy programu - oprawa i Stery wracają od razu
            foreach (var e in ekrany) e.Buduj();
        }
        // ---------- przestrzeń programów ----------
        void ZwykleOkna(bool tak) { U.ZwykleOkna = tak; Zapisz(); if (tak) Wylacz(); else Wlacz(); Rysuj(null, false); }
        Przestrzen przestrzen; Listwa listwa; System.Windows.Interop.HwndSource zrodlo; internal Przestrzen P => przestrzen;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint vk);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        internal void Wlacz()
        {
            if (przestrzen != null) return; var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; przestrzen = NowaPrzestrzen(h, 1); przestrzen.WidacDookola = () => U.WokolPlanety; przestrzen.Uciekl += PoszloSamo; przestrzen.NaInnym += NaGlowny; przestrzen.Odsloniete += UstawPolowe; listwa = new Listwa(this, przestrzen); DymekZrzutu();
            przestrzen.Listwa(listwa.Policz(), listwa.Skala);
            // pod programem sama tapeta, bez kręgów
            przestrzen.Zmiana += () => { if (przestrzen?.Czeka != true && !ekrany.Any(e => e.P.Czeka)) BezMeldunku(KluczObok); var b = przestrzen.Biezacy; try { NaWierzchuTeraz(b); PulpitZaProgramem(b); PamietajOkna(b != IntPtr.Zero); if (b != IntPtr.Zero && naZywo.Contains(b)) Zwiniete(); } catch (Exception ex) { Dziennik.Blad(ex, "program na wierzchu"); } bool prog = b != IntPtr.Zero; PilnujRogow(); UstawMiniatury(); UstawOknaRogow(); ZaProgramem(prog); UstawPolowe(); ZaProgramem(prog); listwa?.Pokaz(prog); UstawPrzypiete(); ZanotujKrok(); SluchajMyszy(); PoZmianieProgramu(b); };
            przestrzen.Zauwazone = Okienko1; przestrzen.Tyk += () => { PrzeczytaneWProgramie(); PamietajPole(); UstawWaznosc(); Usypianie.NaWierzchu(); UstawPrzypiete(); SluchajMyszy(); UlozWidzety(); }; Usypianie.Ustaw(U.Usypia); przestrzen.Pusto += () => DoKregow(true); przestrzen.Znika += () => { if (!naPulpicieW) ZaProgramem(false); }; przestrzen.Nieposluszne += x => Powiedz(Path.GetFileNameWithoutExtension(x) + Tr(" działa jako administrator, więc zostaje w swoim oknie"));
            zrodlo = System.Windows.Interop.HwndSource.FromHwnd(h); zrodlo.AddHook(Komunikat); shell = RegisterWindowMessage("SHELLHOOK"); RegisterShellHookWindow(h); if (!RegisterHotKey(h, 1, 3, 0x20)) Dziennik.Blad(new InvalidOperationException("Ctrl+Alt+Spacja zajęte przez inny program"));
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += Monitor; UstawEkrany();
        }
        // za programem na cały ekran nie rysujemy nic; wokół programu w jego wielkości widać tło albo - na życzenie - lekko przygaszone planety: stoją, a kliknięta otwiera się od razu
        readonly Border przygaszenie = new Border { Background = Kolo.B(0x59060714), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        internal bool PlanetyWokol => U.WokolPlanety && przestrzen != null && przestrzen.Teraz != IntPtr.Zero && przestrzen.Wlasna(przestrzen.Teraz);
        void ZaProgramem(bool prog) { prog &= polowa < 0; bool planety = prog && PlanetyWokol; ((UIElement)Content).Visibility = prog && !planety ? Visibility.Hidden : Visibility.Visible; przygaszenie.Visibility = planety ? Visibility.Visible : Visibility.Collapsed; }
        internal void ZmienWielkosc(IntPtr h) { var p = PrzO(h); bool caly = p.Wlasna(h); bool byl = Przypiety(h); if (byl) OdepnijOkno(h); var prog = Win.Program(h).ToLowerInvariant(); U.WOknie.Remove(prog); if (!caly && prog != "") U.WOknie.Add(prog); Zapisz(); Dzwiek.Graj("odlozenie"); p.Wielkosc(h, caly); ZapamietajTunel(h); Powiedz(Tr(caly ? "Ten program będzie się otwierał na cały ekran" : "Ten program będzie się otwierał w oknie")); if (byl) { Win.Pokaz(h); przestrzen.Pokaz(h); } }
        // okna wracają tam, gdzie stały; pasek Windows był tylko zasłonięty
        void NowyEkran(object s, EventArgs e) => Dispatcher.BeginInvoke(new Action(KursorOrbita.Podmien));   // inna skala ekranu - kursor w nowym rozmiarze
        static void Blokada(object s, Microsoft.Win32.SessionSwitchEventArgs e) => Podklad.Zablokowany(e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock || e.Reason == Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect);
        internal void Wylacz() { DymkiWindows.Przywroc(); foreach (var h in naZywo.ToList()) Koniec(h); OdswiezZywe(); Odslon(false); if (przestrzen == null) return; KoniecMiejsca(); OddajEkrany(); Usypianie.Ustaw(false); Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= Monitor; UnregisterHotKey(zrodlo.Handle, 1); zrodlo.RemoveHook(Komunikat); BoczneMyszy.Ustaw(null); foreach (var x in przypiete.Values) x.Close(); przypiete.Clear(); var l = listwa; listwa = null; l.Close(); przestrzen.Dispose(); przestrzen = null; UstawPolowe(); ((UIElement)Content).Visibility = Visibility.Visible; }
        void Monitor(object s, EventArgs e) => Dispatcher.BeginInvoke(new Action(() => { przestrzen?.Listwa(listwa.Policz(), listwa.Skala); if (listwa != null && listwa.IsVisible) listwa.Pokaz(true); UstawEkrany(); }));
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int RegisterWindowMessage(string s); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h); int shell;   // 0x8006 = okno prosi o uwagę
        IntPtr Komunikat(IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) { if (m == shell && m != 0 && w.ToInt32() == 0x8006) { Miga(l); przestrzen?.Prosi(l); } if (m == 0x312 && w.ToInt32() == 1) { ok = true; if (IsActive && przestrzen.Ostatni != IntPtr.Zero) { var o = przestrzen.Ostatni; Win.Pokaz(o); przestrzen.Pokaz(o); } else DoKregow(); } return IntPtr.Zero; }   // Ctrl+Alt+Spacja: kręgi i z powrotem do programu
        // na wyraźną prośbę pasek Windows schodzi pod Orbita zawsze, także gdy Windows uważa, że ktoś z niego właśnie korzysta (zostawał na wierzchu po otwarciu menu Start, właściciel 2026-12-28)
        void KlawiszemDoKregow() { DoKregow(); var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; Przestrzen.PasekPodKregi(h, true); Potem(300, () => { if (zamyka || naPulpicieW || !Przestrzen.PasekMaKlawiature()) return; Activate(); Win.Pokaz(h); Przestrzen.PasekPodKregi(h, true); }); }
        internal void DoKregow() => DoKregow(false);
        // tuJakBylo: program zwinięty albo zamknięty odsłania to miejsce, w którym się było, np. Gry (właściciel 2026-12-28: „już nie widać poprzedniego, gdzie byłem w grach, i znowu trzeba wracać”); przycisk Kosmosu i klawisz Windows prowadzą na początek
        void DoKregow(bool tuJakBylo)
        {
            Zastoj.Slad("powrót do Kosmosu: " + new System.Diagnostics.StackFrame(tuJakBylo ? 1 : 2).GetMethod()?.Name); if (naPulpicieW) { ZPulpituWindows(); return; } bool naPol = KosmosPolowy(tuJakBylo), bezTunelu = this.bezTunelu || naPol; if (!bezTunelu && przestrzen != null && przestrzen.Teraz != IntPtr.Zero && Win.Zwiniete(przestrzen.Teraz)) ZwinalSie(przestrzen.Teraz); else if (!bezTunelu && przestrzen != null && przestrzen.Teraz != IntPtr.Zero && !Win.Istnieje(przestrzen.Teraz)) Zniknal(przestrzen.Teraz, false); if (WindowState == WindowState.Minimized) WindowState = WindowState.Maximized; if (naPol) UstawPolowe(); ZaProgramem(false); Activate(); Win.Pokaz(new System.Windows.Interop.WindowInteropHelper(this).Handle); if (przestrzen != null) { if (przestrzen.Biezacy != IntPtr.Zero && (tuJakBylo || w.T == Typ.Srodek)) Dzwiek.Graj("powrot"); przestrzen.Kregi(); } UstawPolowe(); if (w.T == Typ.Srodek) Podsun(false); else if (!tuJakBylo) DoSrodka();
        }
        // program działa z innego komputera: znak sieci ma mieć wszędzie, „obojętnie gdzie” (właściciel 2026-12-29)
        internal bool ProgramWSieci(string prog) => Rozpoznanie.WSieci(prog) || Wszystko.FirstOrDefault(x => x.Cel.Equals(prog, StringComparison.OrdinalIgnoreCase))?.Siec == true;
        internal ImageSource IkonaProgramu(string prog, Action<ImageSource> potem) { var r = Wszystko.FirstOrDefault(x => x.Cel.Equals(prog, StringComparison.OrdinalIgnoreCase)) ?? ZnanyProgram(prog); if (r?.Ikona != null) return r.Ikona; if (r != null && !bezIkony.Contains(r.Id)) { DajIkone(r, potem); return null; } var n = new Rzecz { Id = "okno:" + prog.ToLowerInvariant(), Otworz = r?.Otworz ?? prog, Cel = prog }; if (listaIkon.TryGetValue(n.Id, out var i)) return i; DajIkone(n, potem); return null; }
        // program po aktualizacji ma nowy folder, ale to dalej ten sam program: aplikację ze sklepu poznaje się po nazwie pakietu, resztę po pliku (właściciel 2026-12-28: przy Claude zamiast ikony zostało „C”)
        Rzecz ZnanyProgram(string prog) { var p = Pakiet(prog); if (p == "") return RzeczProgramu(prog); var l = Wszystko.Where(x => x.Program && x.Aumid?.StartsWith(p + "!", StringComparison.OrdinalIgnoreCase) == true).ToList(); return l.FirstOrDefault(x => Win.Plik(x.Cel).Equals(Win.Plik(prog), StringComparison.OrdinalIgnoreCase)) ?? (l.Count == 1 ? l[0] : null) ?? RzeczProgramu(prog); }
        readonly Dictionary<string, ImageSource> listaIkon = new Dictionary<string, ImageSource>(); readonly Dictionary<string, Action<ImageSource>> naIkone = new Dictionary<string, Action<ImageSource>>();
        internal List<Rzecz> NaListwie() => (U.Listwa ?? new List<string>()).Select(id => Wszystko.FirstOrDefault(r => r.Id == id)).Where(r => r != null).ToList();
        // ta sama ścieżka albo ten sam plik w innym folderze (program po aktualizacji), o ile nie jest to inny znany program
        internal bool ToSamo(Rzecz r, string prog) => r.Cel != "" && (r.Cel.Equals(prog, StringComparison.OrdinalIgnoreCase) || Win.Plik(r.Cel).Equals(Win.Plik(prog), StringComparison.OrdinalIgnoreCase) && !Wszystko.Any(x => x.Cel.Equals(prog, StringComparison.OrdinalIgnoreCase)));
        internal void DajIkone(Rzecz r, Action<ImageSource> potem) { if (bezIkony.Contains(r.Id)) return; naIkone.TryGetValue(r.Id, out var byla); naIkone[r.Id] = byla + potem; ChceIkone(r); }   // kto pierwszy prosił, też dostanie
        (string, Action) ListwaMenu(Rzecz r) => U.Listwa.Contains(r.Id) ? (Tr("Zdejmij ze Sterów"), (Action)(() => ZdejmijZeSterow(Krotka(r.Nazwa).Split('\n')[0], new[] { KluczSterow(r, null) }))) : (Tr("Połóż w Sterach"), () => NaSteryDoGrupy(r));
        // dwa programy naraz: najpierw jak mają stać, potem użytkownik klika ten drugi
        internal void Obok(IntPtr h)
        {
            if (EkranOkna(h) is DrugiEkran de) { de.Obok(); return; }
            if (przestrzen == null) { Powiedz(Tr("Programy są w zwykłych oknach. Zmienisz to w Ustawieniach")); return; } DoKregow();
            void Ustaw(bool pion) { Win.Pokaz(h); przestrzen?.Pokaz(h); przestrzen?.CzekajNaDrugi(h, pion); DoKregow(); CoTerazObok(pion, null, () => przestrzen?.NieCzekajNaDrugi()); }
            Krag(Srodek(), Tr("Jak ustawić?"), new List<(string, Action)> { (Tr("W poziomie: obok siebie"), () => Ustaw(false)), (Tr("W pionie: jeden nad drugim"), () => Ustaw(true)) }, true, "obok-poziom", "obok-pion");
        }
        // prawy przycisk na kole w listwie
        internal void MenuOkna(IntPtr h, string prog)
        {
            DoKregow(); var r = Wszystko.FirstOrDefault(x => x.Cel.Equals(prog, StringComparison.OrdinalIgnoreCase)); var n = r != null ? Krotka(r.Nazwa) : Path.GetFileNameWithoutExtension(prog);
            var l = new List<(string, Action)> { (Tr("Przejdź"), () => { Win.Pokaz(h); przestrzen?.Pokaz(h); }), (Tr(przestrzen?.Zwykle(h) == true ? "W oprawie Orbit" : "Zwykłe okno"), () => { if (przestrzen?.Zwykle(h) == true) ZwykleOkno(h, false); else WyborZwyklego(() => ZwykleOkno(h, true, true), () => ZwykleOkno(h, true)); }), (Tr("Zamknij"), () => Win.Zamknij(new[] { h })) };
            if (MoznaWyslac(h)) { var wy = Wysylki(h); l.Insert(1, wy.Length == 1 ? (wy[0].nazwa, () => ZapytajIWyslij(h, n, Drugi(h), wy[0].a)) : (Tr("Na inny pulpit"), () => DokadOkno(h))); } if (!ObaTeraz) l.Insert(1, (Tr("Obok"), () => Obok(h))); if (r != null) l.Insert(ObaTeraz ? 1 : 2, (Tr("Nowe okno"), () => Puszczaj(r.Otworz, r.Nazwa, false))); if (r != null && r.Program) l.Add(ListwaMenu(r)); l.Add(GrupaMenu(r ?? RzeczProgramu(prog), prog));
            var z = r ?? RzeczProgramu(prog) ?? Nieznany(prog); if (z != null && z.Program) { if (r == null) l.Add(ListwaMenu(z)); if (!z.Id.StartsWith("sys:", StringComparison.Ordinal)) l.Add((Tr(U.WSkrotach(z) ? "Na księżyc" : "Dodaj do ulubionych"), () => DoSkrotow(z))); } Krag(Srodek(), n, l, (r ?? RzeczProgramu(prog))?.Ikona, null);
        }
        // działa, a Orbit go nie zna (nie ma skrótu w Windows): można go położyć w Sterach albo na księżycu i od tej chwili Orbit go pamięta (właściciel 2026-12-29). Program ze sklepu Windows nie da się uruchomić z samego pliku
        static Rzecz Nieznany(string prog) => prog.Length > 3 && prog[1] == ':' && prog.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && prog.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0 && !Win.Plik(prog).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ? new Rzecz { Id = prog.ToLowerInvariant(), Nazwa = Path.GetFileNameWithoutExtension(prog), Otworz = prog, Cel = prog, Program = true } : null;
        // uruchomiony razem z Windows: pulpit i pasek Windows wczytują się w tym samym czasie i potrafią wejść na wierzch - przez pierwsze 25 s kręgi wracają przed nie (nie przed programy)
        internal void ZWindows()
        {
            Topmost = true; int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += (s, e) => { if (++n == 6) Topmost = false; if (n == 14 && U.Powrot == 1) PokazOstatnio(); if (n == 30 && U.Powrot == 2) OtworzOstatnio(); if (n > 50 || !IsLoaded && n > 6) { t.Stop(); return; } if (!naPulpicieW && Przestrzen.WindowsNaWierzchu()) DoKregow(); }; t.Start();
        }
        static string Godzina() => DateTime.Now.ToString("HH:mm");

        Button Pigulka(DockPanel p, string t, Action a) { var b = Przycisk(t, 15, a, false); b.Height = GornyD; b.Margin = new Thickness(10, 0, 0, 0); Z(b, BackgroundProperty, "TloProgram"); Z(b, BorderBrushProperty, "Linia"); Z(Napis(b), TextBlock.ForegroundProperty, "Napis"); DockPanel.SetDock(b, Dock.Right); p.Children.Add(b); return b; }
        // „Układaj”: klikasz rzecz, klikasz, gdzie ma być - to samo co przeciąganie, bez trzymania przycisku. Zostaje włączone, więc można ułożyć kilka rzeczy po kolei, aż do „Gotowe”
        Button przUkladaj, przDodaj, przWiecej, przReka; bool uklada, wzieteZeSrodka; Kolo wziete;
        void Ukladaj(bool tak)
        {
            uklada = tak; if (!tak) wziete = null; Z(przUkladaj, BackgroundProperty, tak ? "Mieta" : "TloProgram"); var t = Napis(przUkladaj); t.Text = Tr(tak ? "Gotowe" : "Układaj"); if (tak) t.Foreground = Kolo.Ciemny; else Z(t, TextBlock.ForegroundProperty, "Napis"); Trzyma(); if (tak) Zrobil(Rada.Ukladaj);
        }
        // co trzymam: obwód na kole, podpowiedź słowami i „Co jeszcze?” (nazwa, usunięcie, ukrycie…)
        void Trzyma() { UstawGore(); if (GoraGlowna) przReka.Visibility = uklada && pole.ActualWidth < 900 ? Visibility.Collapsed : Visibility.Visible; przDodaj.Visibility = GoraGlowna && wziete == null && w.T != Typ.Dodaj && !w.Kazdy && (uklada || pole.ActualWidth >= 900) ? Visibility.Visible : Visibility.Collapsed; przWiecej.Visibility = wziete != null ? Visibility.Visible : Visibility.Collapsed; foreach (var k in pole.Children.OfType<Kolo>().Where(x => x.R != null || x.Miejsce != null)) { Obwod(k); if (Trzymane(k)) { k.BorderBrush = PanelWindows.Barwa(Pom); k.Tag = 5.0; } } Dopowiedz(); }
        bool Trzymane(Kolo k) => wziete != null && (k.R != null ? wziete.R != null && k.R.Id == wziete.R.Id : k.Miejsce != null && k.Miejsce == wziete.Miejsce);
        void KlikUkladania(Kolo k)
        {
            if (wziete == null) { wziete = k; wzieteZeSrodka = k.Srodkowe; Dzwiek.Graj("menu"); Zrobil(Rada.Wybierz); if (w.T != Typ.Srodek && k.R != null && !(w.T == Typ.Miejsce && w.Id == "skroty" && U.KolejKolek.Count > 0)) { var t = wziete; DoSrodka(); wziete = t; } Trzyma(); return; }
            if (Trzymane(k)) { wziete = null; Trzyma(); return; }
            Poloz(k.Miejsce ?? "", k);
        }
        // cel: nazwa miejsca albo "" = środek; na = koło, na które kliknięto
        void Poloz(string cel, Kolo na)
        {
            var t = wziete; wziete = null; Zrobil(Rada.Poloz);
            if (t.Miejsce != null) { if (cel == "") Powiedz(Tr("Planeta zostaje dookoła. Kliknij inną, żeby je zamienić.")); else { U.Zamien(Wszystko, t.Miejsce, cel, w.T == Typ.Srodek); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); } }
            else if (wzieteZeSrodka && na?.R != null) { ZamienSrodek(t.R, na.R); }
            else if (wzieteZeSrodka) { if (cel != "") Upusc(t, cel); }
            else if (cel == "") NaPulpit(t.R); else if (cel == "programy") Powiedz(Tr("W Programach i tak są wszystkie. Wybierz inną planetę.")); else if (cel == "dyski") Powiedz(Tr("Tu są tylko dyski. Wybierz inną planetę.")); else if (Uklad.Kolko(cel)) NaKsiezyc(t.R, U.Nazwa(cel), () => cel); else Przenies(t.R, cel);
            Trzyma();
        }
        void Dodaj() => Krag(Srodek(), Tr("Co dodać?"), new List<(string, Action)> { (Tr("Program do Moich skrótów"), () => DodajDo("skroty")), (Tr("Program na środek"), () => DodajDo("")), (Tr("Plik albo folder z dysku"), () => ZDysku("skroty")), (Tr("Nowa planeta"), NowyKrag) });
        // własny skrót do dowolnego pliku, gry albo folderu: wskazujesz i gotowe. Nazwa bierze się sama, zmienić ją można z „Co jeszcze?”
        void ZDysku(string m) { Ukladaj(false); Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Skąd dodać?"), Kazdy = true, Wybor = r => { if (m == DoZestawu) { while (droga.Count > 0 && w.Kazdy) w = droga.Pop(); DoZestawuTego(Znana(r) ?? r); Rysuj(null, true); return; } var x = Skrot(r); if (x == null) return; while (droga.Count > 0 && w.Kazdy) w = droga.Pop(); if (m == DoNarzedzi) { U.Usuniete.Remove(x.Id); DoNarzedziowni("r:" + x.Id); } else if (m == "") NaPulpit(x); else Przenies(x, m); Rysuj(null, true); } }, null); }
        // rzecz z folderu dostaje własne miejsce w kręgach jako skrót; to, co Orbit już zna, zostaje jednym kołem
        Rzecz Znana(Rzecz r) => Wszystko.FirstOrDefault(x => x.Id == r.Id) ?? (r.Program && r.Cel != "" && !r.Argumenty() ? Wszystko.FirstOrDefault(x => x.Program && x.Cel.Equals(r.Cel, StringComparison.OrdinalIgnoreCase) && !x.Argumenty()) : null);
        Rzecz Skrot(Rzecz r)
        {
            var jest = Znana(r); if (jest != null) return jest;
            Rzecz n = null; try { n = new Czytnik().Wlasna(r.Otworz, r.Nazwa.Split('\n')[0]); } catch (Exception ex) { Dziennik.Blad(ex, "skrót"); } if (n == null) { Powiedz(Tr("Nie udało się zrobić skrótu. Sprawdź, czy ten plik jeszcze istnieje")); return null; }
            jest = Znana(n); if (jest != null) return jest;
            U.Wlasne[n.Otworz] = n.Nazwa; Wszystko.Add(n); return n;
        }
        // lista programów; każde kliknięcie dokłada jeden, można dodać kilka po kolei
        void UsunSkrot(Rzecz r) { BazaProgramow.Zapomnij(r.Id); U.Wlasne.Remove(r.Otworz); U.Miejsca.Remove(r.Id); U.Przypiete.Remove(r.Id); foreach (var q in U.Kolka.Values) q.Remove(r.Id); Wszystko.Remove(r); Zapisz(); Rysuj(null, false); Zrobione(Tr("Skrót usunięty. Oryginał został na dysku.")); }
        void DodajDo(string m) { Ukladaj(false); Wejdz(new Widok { T = Typ.Dodaj, Id = m, Tytul = Tr("Dodaj: ") + (m == "" ? Tr("środek") : m == DoNarzedzi ? Tr("narzędzia pokładowe") : m == DoZestawu ? zmienianyZ?.Nazwa ?? Tr("nowy zestaw") : U.Nazwa(m)) }, null); }
        // przyciski są ze szkła jak kule: ten sam cień, światło i połysk (wybór właściciela 2026-12-25). Przezroczyste (wiersze list, godzina) zostają płaskie - krycie szkła idzie za kryciem tła
        static readonly ControlTemplate _pigulka = Szablon(PigulkaX), _kafel = Szablon(PigulkaX.Replace("'28'", "'42'").Replace("'25'", "'39'").Replace("'23'", "'37'").Replace("'22'", "'36'")); static ControlTemplate Szablon(string x) => (ControlTemplate)System.Windows.Markup.XamlReader.Parse(x);   // kafel - to samo szkło, większe zaokrąglenie
        const string PigulkaX = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Grid><Grid x:Name='blask' IsHitTestVisible='False'/><Grid Opacity='{Binding Background.Color.A, RelativeSource={RelativeSource TemplatedParent}, FallbackValue=1}' IsHitTestVisible='False'><Border CornerRadius='28' Margin='-4,3,-4,-9' Background='{DynamicResource PigulkaCien}' Opacity='0.1'/><Border CornerRadius='25' Margin='-2,2,-2,-6' Background='{DynamicResource PigulkaCien}' Opacity='0.2'/><Border CornerRadius='23' Margin='-1,1,-1,-3' Background='{DynamicResource PigulkaCien}' Opacity='0.34'/></Grid><Border x:Name='b' CornerRadius='22' Background='{TemplateBinding Background}'/><Grid Opacity='{Binding Background.Color.A, RelativeSource={RelativeSource TemplatedParent}, FallbackValue=1}' IsHitTestVisible='False'><Border CornerRadius='22' Background='{DynamicResource KulaBrzeg}'/><Border CornerRadius='22' Background='{DynamicResource KulaOdbicie}'/><Border CornerRadius='22' Background='{DynamicResource KulaPolysk}'/></Grid><Border x:Name='k' CornerRadius='22' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Najechane}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='k' Property='BorderBrush' Value='{DynamicResource Mieta}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
        internal static TextBlock Napis(Button b) => (TextBlock)((Przewijany)b.Content).Child;
        internal static Button Przycisk(string t, double pismo, Action a, bool mieta) { var b = new Button { Template = _pigulka, Content = new Przewijany(Kolo.T(t, pismo)), Background = Kolo.TloProgram, BorderBrush = mieta ? Kolo.Mieta : Kolo.Linia, Padding = new Thickness(18, 4, 18, 5), Foreground = Kolo.Napis, Cursor = Cursors.Hand, FocusVisualStyle = null }; BlaskPrzyciskow.Dolacz(b); b.Click += (s, e) => a(); return b; }

        // ---------- odczyt ----------
        string znane;   // ostatnio pokazana lista (z pamięci albo z odczytu) - bez zmian nie ma czego rysować
        void Wczytaj()
        {
            var wlasne = U.Wlasne.ToArray(); var foldery = U.FolderySkrotow.ToArray(); bool start = czyta, cicho = cichyOdczyt; cichyOdczyt = false;
            var t = new Thread(() =>
            {
                // przy starcie od razu to, co było ostatnio; prawdziwy odczyt zaraz potem
                if (start && ZPamieci) { var p = Pamiec.Wczytaj(out var tekst); if (p != null) { znane = tekst; Dispatcher.BeginInvoke(new Action(() => Przyjmij(p, new string[0], wlasne))); } }
                List<Rzecz> l; string[] bl; try { lock (cz) { cz.Wlasne = wlasne; cz.FolderySkrotow = foldery; cz.Bledy.Clear(); l = cz.Czytaj(); bl = cz.Bledy.ToArray(); } } catch (Exception ex) { Dziennik.Blad(ex, "odczyt"); l = Wszystko; bl = new[] { Tr("pulpit") }; }
                var znikle = cz.Znikniete.ToArray(); Dispatcher.BeginInvoke(new Action(() => CzyWrocily(znikle, 5))); var noweP = bl.Length == 0 ? ZnaneProgramy.Nowe(l, wlasne.Select(x => x.Key).ToList()) : new List<string>();
                var nowy = Pamiec.Zapis(l); if (nowy != znane || bl.Length > 0) { znane = nowy; Dispatcher.BeginInvoke(new Action(() => Przyjmij(l, bl, wlasne))); if (bl.Length == 0) Pamiec.Zachowaj(nowy); }
                if (noweP.Count > 0 && !cicho) Dispatcher.BeginInvoke(new Action(() => NoweProgramy(noweP)));
                // dyski osobno i na końcu: uśpiony budzi się kilka sekund, a kręgi mają być od razu
                try { var dy = Czytnik.Dyski(); Dispatcher.BeginInvoke(new Action(() => dyski = dy)); } catch (Exception ex) { Dziennik.Blad(ex, "dyski"); } if (start) Pamiec.Porzadek();
            }) { IsBackground = true, Name = "Velivo-odczyt" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        internal static bool ZPamieci = true;
        void Przyjmij(List<Rzecz> l, string[] bl, KeyValuePair<string, string>[] znaneWlasne)
        {
            if (ciagniete != null) { znane = null; zmiana.Stop(); zmiana.Start(); return; }   // nie wyrywamy koła z ręki - za chwilę jeszcze raz
            var st = new Dictionary<string, Rzecz>(); foreach (var r in Wszystko) st[r.Id] = r; foreach (var r in l) if (st.TryGetValue(r.Id, out var s) && s.IkonaZ == r.IkonaZ) r.Ikona = s.Ikona; foreach (var r in Wszystko) if (U.Wlasne.ContainsKey(r.Otworz) && !znaneWlasne.Any(x => x.Key == r.Otworz) && !l.Any(x => x.Id == r.Id)) l.Add(r);   // skrót dodany w trakcie odczytu; brakujący z wcześniejszych nie wraca, bo pliku już nie ma
            if (bl.Length == 0 && U.Przemianuj(l)) Zapisz();
            foreach (var r in l) if (U.Nazwane.TryGetValue(r.Id, out var moja)) Nazwij(r, moja); Wszystko = l; if (U.Listwa == null) { U.Listwa = l.Where(r => r.Pasek && r.Program).Select(r => r.Id).ToList(); Zapisz(); } PierwszeGrupy(); bool pierwszy = czyta; czyta = false; if (bl.Length > 0) Powiedz(Tr("Nie udało się odczytać: ") + string.Join(", ", bl) + Tr(". Reszta działa, spróbuję znowu przy następnym starcie")); SprawdzDziala(); Rysuj(null, pierwszy); Szukaj(); if (programyWidac) CzytajProgramy(); if (pierwszy) SprawdzPolozenie(true); if (pierwszy) Odinstalowanie.Przygotuj(); if (pierwszy && !U.Poznane) PoPowitaniu(Podpowiedzi);
        }
        // program w trakcie aktualizacji też na chwilę traci plik: sprawdzane po 5, 15 i 45 minutach, potem dopiero przy następnym odczycie
        DispatcherTimer wrocily;
        void CzyWrocily(string[] l, int minut)
        {
            wrocily?.Stop(); if (l.Length == 0 || minut > 45 || zamyka) return; wrocily = new DispatcherTimer { Interval = TimeSpan.FromMinutes(minut) }; wrocily.Tick += (s, e) => { wrocily.Stop(); ThreadPool.QueueUserWorkItem(_ => { bool jest = l.Any(File.Exists); Dispatcher.BeginInvoke(new Action(() => { if (jest) Wczytaj(); else CzyWrocily(l, minut * 3); })); }); }; wrocily.Start();
        }
        // Program usunięty czymkolwiek (właściciel 2026-12-28: „jak usunę aplikację nawet innym programem, Orbit powinien wiedzieć, że już jej nie ma”). Sprawdzane po powrocie do Kosmosu i co minutę, gdy go widać: listy gier, pliki programów i spis aplikacji ze sklepu Microsoft
        bool saPracuje; string pakiety;
        void SprawdzCzySa()
        {
            if (saPracuje || czyta) return; saPracuje = true; var l = Wszystko.Where(r => r.Program && !r.Niedostepny && r.Cel != "").Select(r => r.Cel).Distinct().ToList();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool inne = false; try { inne = GryZeSklepow.Zmienione(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } inne |= l.Any(p => Czytnik.Zniknal(p));
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")) if (k != null) { var n = string.Join("|", k.GetSubKeyNames()); inne |= pakiety != null && pakiety != n; pakiety = n; } } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
                Dispatcher.BeginInvoke(new Action(() => { saPracuje = false; if (inne && !zamyka) { zmiana.Stop(); zmiana.Start(); } }));
            });
        }
        void Nasluchuj()
        {
            foreach (var f in cz.Pulpity.Concat(cz.MenuStart).Concat(U.FolderySkrotow.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
                try
                {
                    if (!Directory.Exists(f)) continue; var n = new FileSystemWatcher(f) { IncludeSubdirectories = !cz.Pulpity.Contains(f), NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                    void Z() => Dispatcher.BeginInvoke(new Action(() => { zmiana.Stop(); zmiana.Start(); })); n.Created += (s, e) => Z(); n.Deleted += (s, e) => Z(); n.Renamed += (s, e) => Z(); n.EnableRaisingEvents = true; nasluch.Add(n);
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, f); }
        }
        void SprawdzDziala()
        {
            var d = Win.Dzialajace(); bool inne = d.Count != dziala.Count || d.Any(x => !dziala.TryGetValue(x.Key, out var b) || b.Count != x.Value.Count); dziala = d; oknaRzeczy.Clear(); Przypisz(); if (!inne) { foreach (var k in pole.Children.OfType<Kolo>()) NumerRzeczy(k); return; }
            foreach (var k in pole.Children.OfType<Kolo>()) if (k.Klucz?.StartsWith("l:", StringComparison.Ordinal) != true) Obwod(k); spis?.Odnow();
        }
        // na którym pulpicie jest działający program: ten, na który prowadzi kliknięcie jego kuli
        void NumerRzeczy(Kolo k) { if (k.R == null) return; var l = Pulpit.Ile > 1 ? OknaRzeczy(k.R) : null; if (l == null) { k.Numer(0); return; } var h = OknoDo(k.R); k.Numer(Pulpit.Gdzie(h != IntPtr.Zero ? h : l[0]) + 1); }
        bool Dziala(Rzecz r) => OknaRzeczy(r) != null;
        // okna programu, ostatnio używane pierwsze; null = nie działa. Skrót nie zawsze wskazuje plik, do którego należy okno (właściciel 2026-12-27: Claude zwinięty, a kliknięcie ikony uruchamiało go drugi raz):
        // program ze sklepu nie ma pliku, tylko identyfikator, a programy, które same się aktualizują, mają w skrócie mały plik startowy i właściwy program w folderze obok
        readonly Dictionary<string, List<IntPtr>> oknaRzeczy = new Dictionary<string, List<IntPtr>>();
        List<IntPtr> OknaRzeczy(Rzecz r)
        {
            if (!r.Program) return null; if (r.Cel != "" && dziala.TryGetValue(r.Cel, out var l)) return l; if (r.Cel == "" && string.IsNullOrEmpty(r.Aumid) || oknaRzeczy.TryGetValue(r.Id, out l) && l == null) return null; if (l != null) return l;
            l = dziala.Where(x => ZFolderuSkrotu(r, x.Key)).SelectMany(x => x.Value).ToList(); if (l.Count == 0 && !string.IsNullOrEmpty(r.Aumid)) l = dziala.SelectMany(x => x.Value.Where(h => TenZeSklepu(r, h, x.Key))).ToList(); return oknaRzeczy[r.Id] = l.Count == 0 ? null : l;
        }
        // C:\…\claude.exe i C:\…\app-1.2\claude.exe albo Update.exe --processStart Discord.exe i app-1.0\Discord.exe
        internal static bool ZFolderuSkrotu(Rzecz r, string prog)
        {
            int i = r.Cel.LastIndexOf('\\'); if (i < 3 || !prog.StartsWith(r.Cel.Substring(0, i + 1), StringComparison.OrdinalIgnoreCase)) return false; var reszta = prog.Substring(i + 1).Split('\\'); return reszta.Length == 2 && (reszta[0].StartsWith("app-", StringComparison.OrdinalIgnoreCase) || reszta[0].Equals("current", StringComparison.OrdinalIgnoreCase)) && reszta[1].Equals(PrzezAktualizator(r) ?? Win.Plik(r.Cel), StringComparison.OrdinalIgnoreCase);
        }
        internal static string PrzezAktualizator(Rzecz r) { if (!Win.Plik(r.Cel).Equals("Update.exe", StringComparison.OrdinalIgnoreCase)) return null; var m = System.Text.RegularExpressions.Regex.Match(r.Arg ?? "", "^\\s*--processStart[ =]+\"?([^\"\\s]+\\.exe)\"?\\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; }
        // skrót z własnymi ustawieniami (profil przeglądarki, gra z wyborem) ma ten sam plik co inne skróty, więc pamiętamy, które okno otworzył; okna sprzed kliknięcia nie są jego
        readonly Dictionary<IntPtr, string> otworzylo = new Dictionary<IntPtr, string>(); readonly List<(Rzecz r, HashSet<IntPtr> byly)> otwierane = new List<(Rzecz, HashSet<IntPtr>)>();
        void Przypisz()
        {
            foreach (var h in otworzylo.Keys.Where(h => !Win.Istnieje(h)).ToList()) otworzylo.Remove(h);
            foreach (var x in otwierane.ToList()) { var h = (OknaRzeczy(x.r) ?? new List<IntPtr>()).FirstOrDefault(q => !x.byly.Contains(q) && !otworzylo.ContainsKey(q)); if (h == IntPtr.Zero) continue; otworzylo[h] = x.r.Id; otwierane.Remove(x); }
        }
        // okno, do którego wraca kliknięcie ikony, obojętnie jaki to program (właściciel 2026-12-27: „skoro jest zminimalizowany, to powinno przywracać, a nie otwierać na nowo”); nowe jest pod prawym przyciskiem. Zero = tego jeszcze nie ma, trzeba uruchomić
        IntPtr OknoDo(Rzecz r)
        {
            var l = OknaRzeczy(r); if (l == null) return IntPtr.Zero; var moje = l.FirstOrDefault(h => otworzylo.TryGetValue(h, out var id) && id == r.Id); if (moje != IntPtr.Zero) return moje; var wolne = l.FirstOrDefault(h => !otworzylo.ContainsKey(h));
            if (!r.Argumenty() || PrzezAktualizator(r) != null) return wolne != IntPtr.Zero ? wolne : l[0]; var ten = string.IsNullOrEmpty(r.Aumid) ? IntPtr.Zero : l.FirstOrDefault(h => r.Aumid.Equals(AumidOkna(h), StringComparison.OrdinalIgnoreCase)); if (ten != IntPtr.Zero) return ten;
            // skrót do pliku albo strony, wspólny plik systemu i kilka skrótów do jednego programu: cudze okno byłoby pomyłką
            return r.Arg.Contains(@":\") || r.Arg.Contains("://") || Czytnik.Wspolny(r.Cel) || Wszystko.Any(x => x.Program && x.Id != r.Id && x.Cel.Equals(r.Cel, StringComparison.OrdinalIgnoreCase)) ? IntPtr.Zero : wolne;
        }
        void Obwod(Kolo k) { if (ToPulpit(k.Miejsce)) { bool tu = k.Miejsce == "p:" + Pulpit.Teraz; k.Background = Kolo.TloMiejsce; k.BorderBrush = tu ? Kolo.Mieta : Kolo.Linia; k.Tag = tu ? 3.5 : 1.0; return; } if (k.Miejsce != null) Ubierz(k); if (k.R?.Niedostepny == true && k.Content is UIElement tr) tr.Opacity = 0.4; bool z = k.R != null ? Dziala(k.R) : k.Miejsce != null && k.Miejsce != "programy" && Wszystko.Any(r => Dziala(r) && (Uklad.Kolko(k.Miejsce) ? U.Lezy(r, k.Miejsce) : U.Miejsce(r) == k.Miejsce)); k.BorderBrush = z ? Kolo.Mieta : k.Srodkowe ? Brushes.Transparent : k.Barwa ?? Kolo.Linia; k.Tag = z ? k.Srodkowe ? 2.0 : 3.0 : k.Barwa != null ? 2.0 : 1.0; NumerRzeczy(k); }

        // ikony: jeden wątek, tylko te, które widać; najnowsza prośba pierwsza
        readonly Stack<Rzecz> kolejka = new Stack<Rzecz>(); readonly AutoResetEvent ikony = new AutoResetEvent(false); Thread watekIkon; readonly HashSet<string> bezIkony = new HashSet<string>(); readonly Dictionary<string, int> probyIkon = new Dictionary<string, int>(); internal static int ProbaIkony = 5000;
        readonly Queue<Rzecz> zdjecia = new Queue<Rzecz>();   // najwyżej 300 miniatur w pamięci; starsze wczytają się znowu, gdy będą na ekranie
        void DajWszedzie(Rzecz x, ImageSource i)
        {
            // zajęty plik albo trwająca aktualizacja to nie brak ikony: jeszcze trzy próby, coraz rzadziej
            if (i == null) { probyIkon.TryGetValue(x.Id, out int ile); if (ile >= 3 || !naIkone.ContainsKey(x.Id)) { bezIkony.Add(x.Id); naIkone.Remove(x.Id); probyIkon.Remove(x.Id); return; } probyIkon[x.Id] = ile + 1; Potem(ProbaIkony << (2 * ile), () => { if (!zamyka) ChceIkone(x); }); return; } probyIkon.Remove(x.Id); x.Ikona = i; if (x.Id.StartsWith(TloId, StringComparison.Ordinal)) ikonyTla[x.Otworz] = i; if (Ikony.Miniatura(i)) { zdjecia.Enqueue(x); if (zdjecia.Count > 300) zdjecia.Dequeue().Ikona = null; } if (naIkone.TryGetValue(x.Id, out var na)) { listaIkon[x.Id] = i; naIkone.Remove(x.Id); na(i); } foreach (var k in pole.Children.OfType<Kolo>()) if (k.R != null && k.R.Id == x.Id) { k.R.Ikona = i; k.Obraz(i); }
        }
        void ChceIkone(Rzecz r)
        {
            if (r.Id == "sys:wylacz" && r.Ikona == null) { Dispatcher.BeginInvoke(new Action(() => DajWszedzie(r, Kolo.Rysunek("wylacz")))); return; }
            if (r.Id == "sys:kosz" && r.Ikona == null) { Dispatcher.BeginInvoke(new Action(() => DajWszedzie(r, Kolo.Rysunek(RysunekKosza)))); return; }
            if (r.Ikona != null || r.Otworz == "" || bezIkony.Contains(r.Id)) return; lock (kolejka) kolejka.Push(r); ikony.Set();
            if (watekIkon != null) return;
            watekIkon = new Thread(() =>
            {
                while (true)
                {
                    Rzecz x = null; lock (kolejka) if (kolejka.Count > 0) x = kolejka.Pop();
                    if (x == null)
                    {
                        bool nowe = Pamiec.SaStare ? ikony.WaitOne(400) : ikony.WaitOne(); if (Dispatcher.HasShutdownStarted) return; if (nowe) continue;
                        try { var sw = Pamiec.OdswiezStara(out var st, Ikony.Pobierz); if (sw != null) Dispatcher.BeginInvoke(new Action(() => DajWszedzie(st, sw)), DispatcherPriority.Background); } catch (Exception ex) { Dziennik.Blad(ex, "ikona"); } continue;
                    }
                    if (x.Ikona != null) continue; ImageSource i = null; try { i = Zestaw.Rzeczy(x) ?? Ikony.ZOkna(x) ?? Ikony.Zdjecie(x) ?? WygladFolderow.Ikona(x, U.Foldery) ?? Pamiec.Ikona(x, () => Ikony.Pobierz(x)); } catch (Exception ex) { Dziennik.Blad(ex, "ikona"); }
                    Dispatcher.BeginInvoke(new Action(() => DajWszedzie(x, i)), DispatcherPriority.Background); if (Zestaw.Realne && i != null) SprawdzDysk(x);
                }
            }) { IsBackground = true, Name = "Velivo-ikony", Priority = ThreadPriority.BelowNormal }; watekIkon.SetApartmentState(ApartmentState.STA); watekIkon.Start();
        }

        void SprawdzDysk(Rzecz x) => ThreadPool.QueueUserWorkItem(_ => { try { if (Zestaw.Odlaczony(x)) Dispatcher.BeginInvoke(new Action(() => { if (Zestaw.Daj("dysk-siec-brak") is ImageSource i) DajWszedzie(x, i); })); } catch (Exception ex) { Dziennik.Blad(ex, "dysk sieciowy"); } });

        // ---------- widoki ----------
        void Wejdz(Widok n, Point? skad) { int nr = n.T == Typ.Miejsce ? U.Kregi(Wszystko).IndexOf(n.Id) : droga.Count + 2; Dzwiek.Graj("miejsce", Math.Max(0, nr)); if (w.T != Typ.Srodek || droga.Count == 0) droga.Push(w); w = n; DoHistorii(KluczHistorii(n)); ZamknijNakladke(); szukaj.Text = ""; if (n.T == Typ.Folder && n.Tresc == null) CzytajFolder(n); Rysuj(skad, true); if (skad != null) Fala(skad.Value); Zrobil(Rada.Kliknij); if (n.T == Typ.Dostosuj) Zrobil(Rada.Ustawienia); }
        // miękka fala od klikniętego koła
        void Fala(Point p)
        {
            double d = Najwieksze(9); var s = new ScaleTransform(0.6, 0.6); var e = new Ellipse { Width = d, Height = d, Stroke = Kolo.Mieta, StrokeThickness = 2.5, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = s }; Canvas.SetLeft(e, p.X - d / 2); Canvas.SetTop(e, p.Y - d / 2); pole.Children.Insert(0, e);
            var t = TimeSpan.FromMilliseconds(620); var q = new CubicEase { EasingMode = EasingMode.EaseOut }; s.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(3.2, t) { EasingFunction = q }); s.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(3.2, t) { EasingFunction = q }); var o = new DoubleAnimation(0.7, 0, t); o.Completed += (x, y) => pole.Children.Remove(e); e.BeginAnimation(OpacityProperty, o);
        }
        void Wstecz() { if (droga.Count == 0) return; Dzwiek.Graj("powrot"); w = droga.Pop(); if (w.T == Typ.Srodek) droga.Clear(); Rysuj(null, true); if (w.T == Typ.Srodek) Zrobil(Rada.Wroc); }
        void DoSrodka() { if (w.T != Typ.Srodek) Dzwiek.Graj("powrot"); droga.Clear(); w = new Widok(); szukaj.Text = ""; Rysuj(null, true); Zrobil(Rada.Wroc); }
        internal void OtworzMiejsce(string m, Point? skad = null) { if (m == "dyski") { OtworzDyski(U.Nazwa(m), skad); DoHistorii("m:dyski"); } else Wejdz(new Widok { T = Typ.Miejsce, Id = m, Tytul = U.Nazwa(m) }, skad); }
        // folder bez ścieżki = lista dysków, czytana w tle (uśpiony dysk potrafi budzić się kilka sekund) i za każdym razem od nowa - podłączony pendrive od razu widać
        void OtworzDyski(string tytul, Point? skad) => Wejdz(new Widok { T = Typ.Folder, Tytul = tytul }, skad);

        // litera dysku kliknięta w kokpicie albo w lampkach (właściciel 2026-12-27)
        internal void OtworzDysk(string l, Point? skad) { var s = l + @":\"; Wejdz(new Widok { T = Typ.Folder, Tytul = dyski.FirstOrDefault(r => r.Otworz.Equals(s, StringComparison.OrdinalIgnoreCase))?.Nazwa.Split('\n')[0] ?? Tr("Dysk ") + l + ":", Sciezka = s }, skad); }

        List<Rzecz> dyski = new List<Rzecz>();   // ostatnio odczytane - dla szukania
        // „dysk D”, „D:”, „D” albo nazwa dysku
        static bool ToDysk(Rzecz r, string q) { var l = r.Otworz.Substring(0, 1); return q.TrimEnd(':', '\\').Equals(l, StringComparison.OrdinalIgnoreCase) || q.Length > 1 && Ma("dysk " + l + ": " + Tr("dysk") + " " + l + ": drive " + l + ": " + r.Nazwa.Split('\n')[0], q.TrimEnd('\\')); }
        // cicho = folder zmienił się sam (PilnowanieFolderu.cs): rysujemy tylko przy prawdziwej różnicy, a chwilowy brak dysku niczego nie kasuje z ekranu
        void CzytajFolder(Widok n, bool cicho = false)
        {
            // najpierw pamięć, potem prawdziwy odczyt w tle; rysujemy drugi raz tylko wtedy, gdy coś się zmieniło
            bool pam = n.Sciezka != null && n.Wybor == null, pusty = n.Tresc == null, uk = Czytnik.Ukryte; string pokazane = null, gdzieF = n.Sciezka; if (n.Sciezka == null && n.Wybor == null && pusty && dyski.Count > 0) n.Tresc = new List<Rzecz>(dyski); else if (pam && pusty && PamiecFolderow.Daj(gdzieF, uk, out pokazane) is List<Rzecz> z) { n.Tresc = z; n.Blad = null; }
            var t = new Thread(() =>
            {
                if (pam && pusty && pokazane == null && PamiecFolderow.ZDysku(gdzieF, uk, out pokazane) is List<Rzecz> zd) Dispatcher.BeginInvoke(new Action(() => { if (n.Tresc != null || n.Sciezka != gdzieF) return; n.Tresc = zd; if (w == n) Rysuj(null, true); }));
                List<Rzecz> l = null; string b = null, wyzej = null; try { l = n.Sciezka == null ? n.Wybor != null ? Czytnik.SkadWziac(n.Zdjecia, n.Filmy) : Czytnik.Dyski() : new Czytnik().Folder(n.Sciezka); }
                catch (UnauthorizedAccessException) { b = Tr("Brak dostępu do tego folderu"); } catch (DirectoryNotFoundException) { b = Tr("Tego folderu już nie ma"); try { for (wyzej = Path.GetDirectoryName(n.Sciezka); wyzej != null && !Directory.Exists(wyzej);) wyzej = Path.GetDirectoryName(wyzej); } catch (ArgumentException) { } } catch (IOException) { b = Tr("Dysk niedostępny"); } catch (Exception ex) { Dziennik.Blad(ex, n.Sciezka); b = Tr("Nie udało się otworzyć tego folderu"); }
                if (l != null && n.Wybor != null && !n.Kazdy) { l = l.Where(r => r.Folder || ToDzwiek(n, r)).ToList(); if (l.Count == 0) b = Tr(n.Nagrania ? "Nie ma tu filmów ani dźwięków" : n.Filmy ? "Nie ma tu zdjęć ani filmów" : n.Zdjecia ? "Nie ma tu zdjęć" : n.Muzyka ? "Nie ma tu dźwięków" : "Nie ma tu dźwięków WAV"); }
                bool samo = false; if (cicho) { var tr = n.Tresc; if (tr != null) pokazane = Pamiec.Zapis(tr.ToList()); if (b != null && wyzej == null) return; } if (pam && l != null) { var te = Pamiec.Zapis(l); samo = te == pokazane; l = PamiecFolderow.Zapamietaj(gdzieF, uk, l, te); }
                Dispatcher.BeginInvoke(new Action(() => { if (samo && b == null && n.Tresc != null) { n.Blad = null; return; } if (wyzej != null && w == n && WLadowni) { Powiedz(b); n.Sciezka = wyzej; n.Tytul = NazwaFolderu(wyzej); CzytajFolder(n); return; } n.Tresc = l ?? new List<Rzecz>(); n.Blad = b; bool dy = n.Sciezka == null && n.Wybor == null && l != null; if (dy) dyski = l; if (cicho && w == n) wraca = szukajTu?.IsKeyboardFocused == true; if (w == n) Rysuj(null, pusty && pokazane == null && !dy); }));
            }) { IsBackground = true, Name = "Velivo-folder" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // zwykły folder: najpierw podfoldery. Gdy coś wybieramy: najpierw to, czego się szuka (aplikacje, przy dźwiękach dźwięki), potem podfoldery, na końcu reszta plików
        int Kolejka(Rzecz r) => w.Wybor == null ? r.Folder ? 0 : 1 : r.Folder ? 1 : !w.Kazdy || Aplikacja(r) ? 0 : 2;
        static readonly System.Text.RegularExpressions.Regex _pomocniczy = new System.Text.RegularExpressions.Regex(@"^(unins|uninst|vc_?redist|dxsetup|dxwebsetup|dotnetfx|ndp\d|crash|unitycrash|ue4prereq|ueprereq)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);   // pliki dokładane do gier i programów, nie one same
        static bool Aplikacja(Rzecz r) { if (r.Folder) return false; var n = Path.GetFileName(r.Otworz); return (r.Program || n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) && !_pomocniczy.IsMatch(n) && !Czytnik.Zbedny(r.Nazwa); }

        internal List<Rzecz> Lista()
        {
            if (w.T == Typ.Folder) { if (w.Tresc == null) return new List<Rzecz>(); int so = Sortowanie(w.Tresc.Count); if (duzyTeraz && so == 2 && JakTu() != PlanetyLiter || w.Lit != null) return Alfabetycznie(w.Tresc, x => Krotka(x.Nazwa)).Select(x => x.x).ToList(); var f = w.Tresc.OrderBy(Kolejka); return (so == 0 ? f.ThenByDescending(r => r.Ostatnio) : so == 1 ? f.ThenByDescending(r => r.Dodano) : f.ThenBy(r => r.Nazwa, StringComparer.CurrentCultureIgnoreCase)).ToList(); }
            if (w.T != Typ.Miejsce) return new List<Rzecz>();
            var l = Wszystko.Where(r => U.Lezy(r, w.Id)).ToList(); int sm = Sortowanie(l.Count);
            return (sm == 0 ? l.OrderByDescending(r => r.Ile).ThenByDescending(r => r.Ostatnio) : sm == 1 ? l.OrderByDescending(r => r.Ostatnio) : sm == Dodane ? l.OrderByDescending(r => r.Dodano) : Alfabetycznie(l, r => Krotka(r.Nazwa)).Select(x => x.x)).ToList();
        }
        string NazwaSort() => Tr(w.T == Typ.Pulpit || w.T == Typ.Folder || w.T == Typ.Kosz ? new[] { "Najnowsze", "Ostatnio dodane", "Nazwa A–Z" }[sortTeraz % 3] : new[] { "Najczęściej używane", "Ostatnio używane", "Nazwa A–Z", "Ostatnio dodane" }[sortTeraz & 3]);
        static string Krotka(string n) => n.StartsWith("Velivo ", StringComparison.Ordinal) ? n.Substring(7) : n;

        double Najwieksze(int n) { if (w.T == Typ.Otwarte) return Math.Min(pole.ActualWidth, pole.ActualHeight) * (n <= 4 ? 0.36 : n <= 8 ? 0.28 : 0.22); double m = Math.Min(pole.ActualWidth, pole.ActualHeight); return Math.Max(84, Math.Min(210, m * (n <= 9 ? 0.225 : n == 10 ? 0.212 : n == 11 ? 0.198 : 0.185))) * new[] { 0.84, 1, 1.16 }[Math.Max(0, Math.Min(2, U.Wielkosc))]; }

        void Rysuj(Point? skad, bool rozwin)
        {
            double W = pole.ActualWidth, H = pole.ActualHeight; if (W < 200 || H < 200) return; naPolu = (U.KulaTu, U.TloTu == TloKosmosu.Czas); ZanotujKrok(); DrugiNieaktualny(); UstawGore(); PilnujFolderu(); if (ciagniete != null) Porzuc();
            foreach (var r in ruszane) if (r.K.Klucz != null) gdzie[r.K.Klucz] = r.K.Srodek; var stare = new Dictionary<string, Point>(gdzie); gdzie.Clear(); pole.Children.Clear(); BezMostka(); NowyRuch(); gwiazdka = oko = null; ksiezyce = null; przyOknie.Clear(); godzina = null; znaki = null; podsuwane = null; lukSrodka = null; var c = srodekTarczy = new Point(W / 2, H / 2); spis = null; dolny.Zaznacz(w.T == Typ.Srodek, w.T == Typ.Otwarte, w.T == Typ.Miejsce && w.Id == "programy"); var start = skad ?? c; bool bylTu = kokpitTu; kokpitTu = false;
            var kola = new List<Kolo>(); double d0; int ile = 0, wszystkich = 0; Tarcza t;
            Kolo Dodaj(string kl, double d, Brush tlo) { var k = new Kolo(d, tlo, Kolo.Linia) { Klucz = kl }; kola.Add(k); return k; }

            if (w.T == Typ.Reka) { RysujReke(W, H); OdswiezZywe(); Dopowiedz(); PokazRade(); return; }
            if (w.T == Typ.Statystyki) { RysujStatystyki(W, H); OdswiezZywe(); Dopowiedz(); PokazRade(); return; }
            if (w.T == Typ.Zestawy || w.T == Typ.Zestaw) { RysujZestawy(W, H); OdswiezZywe(); Dopowiedz(); PokazRade(); return; }
            if (w.T == Typ.Zarzadca) { RysujZarzadce(W, H); OdswiezZywe(); Dopowiedz(); PokazRade(); return; }
            SprawdzWybor(); if (WLadowni) { RysujLadownie(W, H); OdswiezZywe(); Dopowiedz(); if (szukaj.Text != "") Przygas(); PokazRade(); return; }
            if (RysujNagrania(W, H, stare, start, rozwin) || RysujKafle(W, H, stare, start, rozwin)) { OdswiezZywe(); Dopowiedz(); Trzyma(); if (szukaj.Text != "") Przygas(); PokazRade(); return; }
            if (Alfabet) { foreach (var z in stare) if (!rozwin && skad == null) gdzie[z.Key] = z.Value; RysujProgramy(W, H, skad, rozwin); OdswiezZywe(); Trzyma(); if (szukaj.Text != "") Przygas(); PokazRade(); return; }
            var rozmiary = new Dictionary<string, double>(); naSrodkuK = null; bool karuzela = WidokDuzy(Karuzela); if (karuzela) RysujKaruzele(W, H, stare, rozmiary, rozwin); bylyRozmiary = rozmiary; if (karuzela || WidokDuzy(Najczesciej)) { if (!karuzela) RysujNajczesciej(W, H, skad, rozwin); Dopowiedz(); OdswiezZywe(); Trzyma(); if (szukaj.Text != "") Przygas(); PokazRade(); return; }
            galaktykaMiesci = 0; bool sloneczne = WidokDuzy(Sloneczne); if (sloneczne || WidokDuzy(Galaktyka)) { if (!sloneczne || !RysujSlonca(W, H, stare, start, rozwin)) RysujGalaktyke(W, H, stare, start, rozwin); Dopowiedz(); OdswiezZywe(); Trzyma(); if (szukaj.Text != "") Przygas(); PokazRade(); return; }
            if (w.T == Typ.Srodek)
            {
                // na połowie ekranu kula, ikony i planety są mniejsze, więc obok kuli jest miejsce na półksiężyce (makieta zatwierdzona przez właściciela 2026-12-29)
                bool mala = polowa >= 0; var m = U.Kregi(Wszystko); kokpitTu = true; double nw = Najwieksze(m.Count) * (mala ? 0.83 : 1), bok = BokKosmosu, dol = m.Any(x => NazwaWygladu(WygladMiejsca(x)) != null) ? Math.Max(0, nw * NazwaPlanety.Wysokosc - 8) : 0; t = Tarcza.Zewnetrzna(W - 2 * bok, H - 2 * dol, m.Count, nw, Math.Min(W, H) * (mala ? 0.43 : 0.56)); if (mala) t.Srednica = Math.Min(t.Srednica, Math.Min(W, H) * 0.44); if (bok + dol > 0) t.Punkty = t.Punkty?.Select(x => new Point(x.X + bok, x.Y + dol)).ToArray(); Przeplyn(t, c); d0 = 2 * t.R; Tlo(t.Rx, t.Ry, c, t.Srednica); tarczaZ = tarczaKokpitu = t;
                for (int i = 0; i < m.Count; i++) { var k = Dodaj("m:" + m[i], d0, Kolo.TloMiejsce); k.Miejsce = m[i]; var r = ObrazMiejsca(m[i]); k.Tresc(r, U.Nazwa(m[i]), d0 * 0.56, Math.Max(13, d0 * 0.115), d0 * 0.88, 1); k.Postaw(pole, t.Punkty[i]); string id = m[i]; Podlacz(k, () => OtworzMiejsce(id, k.Srodek)); }
                var s = U.Srodkowe(Wszystko).ToList(); double q = t.Srednica * 0.355; int na = Math.Max(4, Math.Min(12, (int)(2 * Math.PI * q / Math.Max(mala ? 70 : 86, t.Srednica * 0.185)))); wszystkich = s.Count; if (obrotSrodka >= U.Ruchome(Wszystko)) obrotSrodka = 0; var wid = naSrodku = U.NaSrodku(Wszystko, na, obrotSrodka); ile = wid.Count;
                double ds = Math.Min(Math.Max(t.Srednica * 0.2, mala ? 64 : 80), wid.Count > 1 ? 2 * q * Math.Sin(Math.PI / Math.Max(4, wid.Count)) - 4 : 200), io = ds * 0.52;
                for (int i = 0; i < wid.Count; i++) { double a = 2 * Math.PI * i / wid.Count - Math.PI / 2; var r = wid[i]; var k = Dodaj("s:" + r.Id, ds, Kolo.Pusty); k.R = r; k.Srodkowe = true; k.Stoi = U.Stoi.ContainsKey(r.Id); k.Tresc(r.Ikona, Krotka(r.Nazwa), io, Math.Max(12, ds * 0.125), ds * 0.98, 2); k.Postaw(pole, new Point(c.X + q * Math.Cos(a), c.Y + q * Math.Sin(a))); Podlacz(k, () => Otworz(r, k.Srodek)); }
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; godzina = Kolo.T(Godzina(), t.Srednica * 0.115); var zeg = Przycisk("", 12, () => Kalendarz(DateTime.Today), false); zeg.Content = godzina; zeg.Background = zeg.BorderBrush = Brushes.Transparent; zeg.Padding = new Thickness(12, 0, 12, 0); zeg.HorizontalAlignment = HorizontalAlignment.Center; zeg.ToolTip = Listwa.Dymek(Tr("Kalendarz")); System.Windows.Automation.AutomationProperties.SetName(zeg, Tr("Kalendarz")); sp.Children.Add(ZnakiNadZegarem(t.Srednica)); sp.Children.Add(zeg); podsuwane = new StackPanel { Tag = t.Srednica }; sp.Children.Add(podsuwane); Podsun(true); sp.Width = t.Srednica * 0.44; var naKuli = new List<Czynnosc>(); void NaKuli(string co, string znak, Action a) => naKuli.Add(new Czynnosc { T = co, Znak = znak, A = a }); if (CalyPulpit().Count > ile) NaKuli(Tr("Pokaż więcej"), null, OtworzPulpit); if (polowa >= 0) NaKuli(Tr("Tylko ten pulpit"), ZnakPulpitu, () => PrzejdzNaPulpit(Pulpit.Teraz)); else if (Pulpit.Ile > 1) NaKuli(Tr("Dwa pulpity obok siebie"), ZnakOba, ObaPulpity);
                if (U.KulaTu == SerceTwarz.Numer) { sp.Children.Remove(zeg); sp.Children.Remove(podsuwane); sp.Margin = new Thickness(0, t.Srednica * 0.34, 0, 0); }   // twarz zostaje odsłonięta: godzina jest w Sterach, a przyciski w kapsule pod brodą
                LukSrodka(c, t.Srednica, WolneDoIkon(wid.Count, q, ds, io), sp, naKuli);
                tarczaSrodka.Child = sp; Polksiezyce(c, t.Srednica, kola); if (SaKsiezyce) Podsun(true); KolkaCzasu(c, t.Srednica, t, t.R, Dodaj); PolozDziure(kola, t, c, bok);
            }
            else if (Gwiazdozbiory(W, H, out double dg, out double sg) is List<Gwiazdozbior> gw)
            {
                Tlo(0, 0, c, sg); RysujGwiazdozbiory(gw, c, dg, sg, Dodaj); t = new Tarcza { Srednica = sg }; Srodkowy(sg, 0, 0);
            }
            else if (DwieKule)
            {
                t = new Tarcza { Srednica = RysujDwieKule(W, H, c, Dodaj) }; ile = wszystkich = Pasujace().Count; SrodekOtwarte(c, t.Srednica, ile, wszystkich, Dodaj);
            }
            else
            {
                var p = Pasujace(); if (WidokDuzy(PlanetyLiter)) p = PunktyLiter(p); int na = Tarcza.Ile(W, H, Najwieksze(p.Count)); if (w.Pokaz != null && w.Tresc != null) { int gdzieJest = p.FindIndex(x => x.R?.Id == w.Pokaz); w.Pokaz = null; if (gdzieJest >= na) w.Obrot = gdzieJest; } if (w.Obrot >= p.Count) w.Obrot = 0;
                // kokpit zostaje, gdy w węższym polu mieści się wszystko naraz; przy większej liczbie rzeczy ustępuje im miejsca
                kokpitTu = U.Kokpit > 0 && U.KokpitPlanety && MiejsceNaUklad && (w.T == Typ.Miejsce && !WidokDuzy(PlanetyLiter) && p.Count <= Tarcza.Ile(W - 2 * BokKosmosu, H, Najwieksze(p.Count)) || w.T == Typ.Folder && (w.Tresc == null ? bylTu : !WidokDuzy(PlanetyLiter) && p.Count <= Tarcza.Ile(W - 2 * BokKosmosu, H, Najwieksze(p.Count)))); double bok = kokpitTu ? BokKosmosu : 0;
                t = p.Count > na && w.T != Typ.Otwarte ? Tarcza.Podwojna(W, H, p.Count, new[] { 0.9, 1, 1.1 }[Math.Max(0, Math.Min(2, U.Wielkosc))]) : null; if (t != null && t.Punkty.Length <= na) t = null; var wid = Okienko(p, t?.Punkty.Length ?? na, w.Obrot); ile = wid.Count; wszystkich = p.Count;
                if (t == null) { t = Tarcza.Zewnetrzna(W - 2 * bok, H, wid.Count, Najwieksze(wid.Count), Math.Min(W, H) * 0.42); t.Srednica = Math.Min(t.Srednica, Math.Min(W, H) * 0.52); if (bok > 0) t.Punkty = t.Punkty?.Select(x => new Point(x.X + bok, x.Y)).ToArray(); } tarczaKokpitu = t; Przeplyn(t, c); Tlo(t.Rx, t.Ry, c, t.Srednica, t.Rx2, t.Ry2);
                for (int i = 0; i < wid.Count; i++) { d0 = 2 * (t.R2 > 0 && i >= t.Zewn ? t.R2 : t.R); var x = wid[i]; var k = Dodaj((x.R != null ? "r:" + x.R.Id : x.Miejsce != null ? "m:" + x.Miejsce : x.H != IntPtr.Zero ? "o:" + x.H : "x:" + x.T), d0, x.R != null ? Kolo.TloProgram : Kolo.TloMiejsce); k.R = x.R; k.Miejsce = x.Miejsce; if (x.L != null) TrescLitery(k, x, d0); else if (x.H != IntPtr.Zero) TrescOkna(k, x, d0); else if (x.Miejsce != null) k.Tresc(x.Obraz, x.T, d0 * 0.56, Math.Max(13, d0 * 0.115), d0 * 0.88, 1); else if (x.R != null) k.Tresc(x.R.Ikona, x.T ?? Krotka(x.R.Nazwa), d0 * 0.42, Math.Max(12.5, d0 * 0.105), d0 * 0.8, x.Pod != null ? 1 : 2); else if (x.Obraz != null) { bool u = w.T == Typ.Dostosuj; k.Tresc(x.Obraz, x.T, d0 * (u ? 0.46 : 0.4), Math.Max(12.5, d0 * (u ? 0.095 : 0.105)), d0 * 0.8); if (x.Pod != null) k.Dopisz(x.Pod); } else k.Sam(x.T, Math.Max(13, d0 * 0.12)); k.Postaw(pole, t.Punkty[i]); Podlacz(k, () => x.A(k.Srodek)); }
                if (w.T == Typ.Otwarte) SrodekOtwarte(c, t.Srednica, ile, wszystkich, Dodaj); else Srodkowy(t.Srednica, ile, wszystkich);
            }
            srSrodka = t.Srednica;
            for (int i = 0; i < kola.Count; i++)
            {
                var k = kola[i]; gdzie[k.Klucz] = k.Srodek; if (k.R != null || k.Miejsce != null) Obwod(k); if (k.R != null) ChceIkone(k.R);
                bool znane = stare.TryGetValue(k.Klucz, out var z); if (znane) { if ((z - k.Srodek).Length > 1) k.Wplyn(z, true, 0); } else if (rozwin || skad != null) k.Wplyn(start, false, i * 14);
            }
            PokazZwiniete(true); Trzyma(); if (szukaj.Text != "") Przygas(); PokazRade(); if (w.T == Typ.Otwarte) Podgladaj();
        }
        static List<T> Okienko<T>(List<T> l, int n, int od) => l.Count <= n ? l : Enumerable.Range(0, n).Select(i => l[(od + i) % l.Count]).ToList();

        void Tlo(double rx0, double ry0, Point c, double d, double rx2 = 0, double ry2 = 0)
        {
            void E(double rx, double ry, Brush o, double g) { var e = new Ellipse { Width = 2 * rx, Height = 2 * ry, Stroke = o, StrokeThickness = g, IsHitTestVisible = false }; Canvas.SetLeft(e, c.X - rx); Canvas.SetTop(e, c.Y - ry); pole.Children.Add(e); }
            if (rx0 > 0) { Orbita(c, rx0, ry0); if (rx2 > 0) Orbita(c, rx2, ry2); else Orbita(c, rx0 * 0.82, ry0 * 0.86); }
            if (rx0 > 0) E(rx0, ry0, Kolo.Orbita1, 2); if (rx2 > 0) E(rx2, ry2, Kolo.Orbita1, 2); else if (rx0 > 0) E(rx0 * 0.82, ry0 * 0.86, Kolo.Orbita2, 1.5);
            kulaSrodka = new Canvas { IsHitTestVisible = false, Opacity = U.KoloWidac / 100.0 }; pole.Children.Add(kulaSrodka); void Pod(double s, double y, Brush f) { var e = new Ellipse { Width = s, Height = s, Fill = f }; Canvas.SetLeft(e, c.X - s / 2); Canvas.SetTop(e, y); kulaSrodka.Children.Add(e); }
            Pod(d + 22, c.Y - d / 2 - 11, Kolo.Poswiata); Pod(d * 1.16, c.Y - d * 0.545, Kolo.KulaCien);
            ZywaKula(pole, c, d, kulaSrodka); tarczaSrodka = new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d / 2), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Background = Brushes.Transparent };
            tarczaSrodka.MouseLeftButtonUp += (s, e) => { if (wziete != null && !e.Handled && !(e.OriginalSource is TextBlock z && z.Parent is ContentPresenter)) { e.Handled = true; Poloz("", null); } }; tarczaSrodka.MouseRightButtonUp += (s, e) => { if (!e.Handled) { e.Handled = true; Przejdz(e.GetPosition(Ekran)); } }; Canvas.SetLeft(tarczaSrodka, c.X - d / 2); Canvas.SetTop(tarczaSrodka, c.Y - d / 2); pole.Children.Add(tarczaSrodka); BrzegSlonca(c, d);
        }
        // 🫧 pokrętło obok okręgu, bez przyciemnienia ekranu: skutek widać od razu na prawdziwym okręgu (właściciel 2026-12-25: „od 10 do 100”)
        void UstawPrzezroczystosc()
        {
            Nakladka(); nakladka.Background = Brushes.Transparent; poZamknieciu = () => { Z(nakladka, Panel.BackgroundProperty, "Zaslona"); CienNapisow(); }; double W = Ekran.ActualWidth, H = Ekran.ActualHeight;
            var k = new Pokretlo(Math.Max(190, Math.Min(270, Math.Min(W, H) * 0.27)), 90, 10, U.KoloWidac - 10, Kolo.Mieta, Kolo.Rysunek("u-ukryte"), Tr("Przezroczystość"), v => v + 10 + " %", true, null);
            k.Zmiana += (v, koniec) => { U.KoloWidac = v + 10; if (kulaSrodka != null) kulaSrodka.Opacity = U.KoloWidac / 100.0; if (koniec) Zapisz(); };
            double r = (tarczaSrodka?.Width ?? 0) / 2; var c = tarczaSrodka?.TranslatePoint(new Point(r, r), nakladka) ?? Srodek(); double x = c.X + r + 12; if (x + k.Width > W - 8) x = c.X - r - 12 - k.Width; x = Math.Max(8, Math.Min(W - k.Width - 8, x)); double y = Math.Max(8, Math.Min(H - k.Height - 60, c.Y - k.Height / 2));
            Canvas.SetLeft(k, x); Canvas.SetTop(k, y); nakladka.Children.Add(k); var g = Przycisk(Tr("Gotowe"), 16, ZamknijNakladke, true); g.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(g, x + (k.Width - g.DesiredSize.Width) / 2); Canvas.SetTop(g, y + k.Height - 6); nakladka.Children.Add(g); k.Focus();
        }
        Point SrodekKuli(double d) => new Point(Canvas.GetLeft(tarczaSrodka) + d / 2, Canvas.GetTop(tarczaSrodka) + d / 2);
        void Srodkowy(double d, int ile, int z)
        {
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = d * 0.8 }; bool pulpit = w.T == Typ.Pulpit, szuka = pulpit || w.Filtr != "" || (w.T == Typ.Kosz || w.T == Typ.WTle || w.T == Typ.Usuniete) && z > 9 || w.T == Typ.Miejsce && z > 9 || w.T == Typ.Folder && w.Tresc != null && z > 9, dwie = ile > 16; double pt = Kolo.Miesci(w.Tytul, Math.Max(18, d * 0.09), d * 0.74); var ty = Kolo.T(w.Tytul, pt); var typ = new Przewijany(ty, d * (szuka ? 0.62 : 0.76), pt * (szuka ? 1.4 : 2.9)); if (w.T == Typ.Kosz && d > 250) { var ik = new Image { Source = Kolo.Rysunek(RysunekKosza), Height = szuka ? pt * 1.5 : d * 0.22, Margin = new Thickness(0, 0, szuka ? 8 : 0, 2) }; if (szuka) { var ra = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; ra.Children.Add(ik); ra.Children.Add(typ); sp.Children.Add(ra); } else { sp.Children.Add(ik); sp.Children.Add(typ); } } else sp.Children.Add(typ);
            string op = w.Blad ?? (w.T == Typ.Folder && w.Tresc == null ? Tr("Czytam…") : z == 0 && w.T == Typ.WTle ? Tr(wTle == null ? "Sprawdzam…" : "W dalekiej galaktyce nic teraz nie działa") : pulpit && w.Filtr == "" && w.Id == "" ? Tr("Rzeczy: ") + CalyPulpit().Count : w.T == Typ.Kosz && w.Filtr == "" ? kosz == null ? Tr("Sprawdzam…") : z == 0 ? Tr("Kosz jest pusty") : Tr("Rzeczy: ") + (ile < z ? ile + Tr(" z ") : "") + z + ", " + KoszWindows.Rozmiar(kosz.Sum(x => x.Ile)) : z == 0 ? Tr(w.Filtr != "" ? "Nic tu nie pasuje" : w.T == Typ.Folder ? "Ten folder jest pusty" : "Tu jeszcze nic nie ma") : w.Filtr != "" ? Tr("Znalezione: ") + z : dwie && ile < z ? ile + Tr(" z ") + z : null);
            if (szuka) sp.Children.Add(PoleTutaj(d));
            if (op != null) { var o = Kolo.T(op, Math.Max(12.5, Math.Min(16, d * 0.036)), FontWeights.Normal, Kolo.Szary); o.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(o); }
            var guziki = ZLukami(pole, SrodekKuli(d), sp, d, Math.Max(13, Math.Min(17, d * 0.034)), CzynnosciWidoku(ile < z ? (Action)(() => Obroc(dwie ? ile / 2 : 2, new Point(0, 0))) : null, z)); poczatek = guziki[guziki.Count - 1];
            tarczaSrodka.Child = sp; FokusTutaj();
        }
        // 🔎 szukanie wewnątrz planety albo folderu: zostają tylko pasujące. To samo pole przechodzi do nowego rysunku, więc pisanie się nie przerywa
        TextBox szukajTu; Border liniaTu; Widok tuDla; bool wraca;
        List<Punkt> Pasujace() { var l = Punkty(); if (w.Lit?.StartsWith(Czasowy, StringComparison.Ordinal) == true) l = Slonca(l).FirstOrDefault(x => Czasowy + x.nazwa == w.Lit).l ?? new List<Punkt>(); else if (w.Lit != null) l = l.Where(x => Litera(NazwaPunktu(x)) == w.Lit).ToList(); return w.Filtr == "" ? l : l.Where(x => Ma(x.R?.Nazwa ?? x.T ?? "", w.Filtr)).ToList(); }
        FrameworkElement PoleTutaj(double d, string podpis = null)
        {
            if (tuDla != w)
            {
                tuDla = w; var (l, x) = PoleSzukania(podpis ?? (w.T == Typ.Pulpit ? "Szukaj na pulpicie" : "Szukaj tutaj")); liniaTu = l; szukajTu = x; var ten = w; x.Text = w.Filtr; var kasuj = Kolo.T("×", 20, FontWeights.Bold); Z(kasuj, TextBlock.ForegroundProperty, "Szary"); kasuj.HorizontalAlignment = HorizontalAlignment.Right; kasuj.VerticalAlignment = VerticalAlignment.Center; kasuj.Padding = new Thickness(6, 0, 4, 3); kasuj.Background = Brushes.Transparent; kasuj.Cursor = Cursors.Hand; kasuj.ToolTip = Listwa.Dymek(Tr("Pokaż wszystko")); kasuj.Visibility = x.Text == "" ? Visibility.Collapsed : Visibility.Visible;
                kasuj.MouseEnter += (s, e) => Z(kasuj, TextBlock.ForegroundProperty, "Mieta"); kasuj.MouseLeave += (s, e) => Z(kasuj, TextBlock.ForegroundProperty, "Szary"); kasuj.MouseLeftButtonDown += (s, e) => { e.Handled = true; x.Text = ""; x.Focus(); }; ((Grid)l.Child).Children.Add(kasuj); x.Margin = new Thickness(x.Margin.Left, 0, 24, 0);
                x.TextChanged += (s, e) => { kasuj.Visibility = x.Text == "" ? Visibility.Collapsed : Visibility.Visible; var q = x.Text.Trim(); if (w != ten || q == ten.Filtr) return; ten.Filtr = q; ten.Obrot = 0; wraca = x.IsKeyboardFocused; Rysuj(null, false); };
                x.PreviewKeyDown += (s, e) => { if (e.Key != Key.Enter || ten.Filtr == "" || WLadowni) return; e.Handled = true; var p = Pasujace(); if (p.Count > 0) p[0].A?.Invoke(Srodek()); };
            }
            if (liniaTu.Parent is Panel r) r.Children.Remove(liniaTu); liniaTu.Width = d * 0.74; liniaTu.Height = Math.Max(36, Math.Min(44, d * 0.12)); liniaTu.CornerRadius = new CornerRadius(liniaTu.Height / 2); liniaTu.Margin = new Thickness(0, 8, 0, 2); return liniaTu;
        }
        // przyciski bieżącego widoku, te same w kuli na środku, w karuzeli i przy liście; ostatni wraca na początek
        List<Button> GuzikiWidoku(double pismo, double szer, Action wiecej, int z = 99) { var l = CzynnosciWidoku(wiecej, z).Select(g => Prosty(g, pismo, szer)).ToList(); poczatek = l[l.Count - 1]; return l; }
        List<Czynnosc> CzynnosciWidoku(Action wiecej, int z)
        {
            bool pulpit = w.T == Typ.Pulpit; var guziki = new List<Czynnosc>(); void P(string t, Action a, bool m) => guziki.Add(new Czynnosc { T = t, A = a, Mieta = m });
            if ((w.T == Typ.Miejsce || w.T == Typ.Folder && w.Sciezka != null || w.T == Typ.Kosz) && z > 1 || pulpit) if (!(duzyTeraz && WgUzycia)) P(NazwaSort(), ZmienSort, false); if ((z > 2 || z > 0 && w.T == Typ.Folder) && w.Lit == null && KluczUkladu() != null && MiejsceNaUklad || WKaflach) { P(Tr("Układ"), ZmienUklad, false); guziki[guziki.Count - 1].Dymek = DymekUkladu; }
            if (w.T == Typ.Kosz && kosz?.Count > 0) { P(Tr("Opróżnij kosz"), OproznijKosz, false); guziki[guziki.Count - 1].Obwod = Kolo.B(0xFFFF8F6B); P(Tr("Przywróć wszystko"), PrzywrocKosz, false); }
            if ((w.T == Typ.Folder || pulpit) && w.Filtr == "" && (w.Wybor == null || w.Nowy) && GdzieFolder() != null) P(Tr("Nowy folder"), NowyFolder, false);
            if (w.Nowy && w.Sciezka == null) P(Tr("Nowy folder"), GdzieNowyFolder, false);   // na liście miejsc i dysków, zanim użytkownik gdzieś wejdzie
            if (w.T == Typ.Folder && w.Wybor == null && w.Filtr == "") P(Tr("Zarządca plików"), () => OtworzZarzadce(w.Sciezka), false);
            if (w.T == Typ.Biblioteki) P(Tr("Nowa biblioteka"), () => NowaBiblioteka(b => OtworzBiblioteke(b, null)), false); if (PlanetaNagran && !SiatkaNagran) { P(Tr("Moje biblioteki"), () => OtworzBiblioteki(null), false); P(Tr("Historia"), () => OtworzOgladane(null), false); } if (w.Nagrania) P(Tr("Gotowe"), ZamknijWybor, true);
            if (w.T == Typ.Miejsce && w.Id == "programy" && w.Lit == null) { P(Tr("Zestawy"), OtworzZestawy, false); P(Tr("Zarządca programów"), OtworzProgramy, false); }
            if (w.T == Typ.Miejsce && w.Id != "programy") P(Tr("Dodaj"), () => DodajDo(w.Id), false); if (w.T == Typ.Miejsce && w.Id == "skroty") P(Tr("Nowy księżyc"), () => NoweKolko(null), false); if (w.Kazdy && w.Sciezka != null) P(w.Tak ?? Tr(w.Cel ? "Rozpakuj tutaj" : "Dodaj ten folder"), () => w.Wybor(new Rzecz { Id = w.Sciezka.ToLowerInvariant(), Nazwa = w.Tytul, Otworz = w.Sciezka, Folder = true }), true);
            if (wiecej != null) P(Tr("Pokaż więcej"), wiecej, false); if (w.T == Typ.Ustawienia) { P(Tr("Pod ręką"), () => Wejdz(new Widok { T = Typ.Reka, Tytul = Tr("Pod ręką") }, null), false); P(Tr("Co chcesz zmienić?"), () => Wejdz(new Widok { T = Typ.Problem, Tytul = Tr("Co chcesz zmienić?") }, null), false); } if (w.T == Typ.Dostosuj && w.Id == "") P(Tr("Wszystkie A–Z"), () => OtworzUstawienia("*", null), false); if (droga.Count > 1) P(Tr("Wstecz"), Wstecz, false); P(Tr(pulpit ? "Twoje rzeczy" : "Początek"), DoSrodka, true);
            return guziki;
        }
        // pisanie w polu szukania nie przerywa się przy nowym rysunku
        void FokusTutaj()
        {
            if (wraca && szukajTu != null) { var x = szukajTu; x.Focus(); Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { int i = x.CaretIndex; if (i == 0 || x.SelectionLength > 0) return; x.CaretIndex = 0; x.CaretIndex = i; })); } wraca = false;
        }
        FrameworkElement poczatek;   // przycisk powrotu na bieżącym ekranie
        void Dopowiedz() => stan.Text = czyta ? Tr("Sprawdzam, co masz na komputerze…") : w.T == Typ.Usuniete ? Tr("Kliknij to, co ma wrócić na listę") : naSrodkuK != null && !ZUstawien && w.T != Typ.WTle && w.T != Typ.Kosz ? Tr("Kliknij kulę z boku, żeby ją wybrać, a środkową, żeby otworzyć") : w.T == Typ.Pulpit || duzyTeraz && (w.T == Typ.Miejsce || w.T == Typ.Folder && w.Wybor == null) ? Tr("Kliknij rzecz, żeby ją otworzyć") : w.T == Typ.Zarzadca || w.T == Typ.Zestaw || w.T == Typ.Statystyki ? "" : w.T == Typ.Zestawy ? Tr("Kliknij zestaw, a otworzą się wszystkie jego programy") : w.Zazn != null ? Tr("Kliknij te, które mają zniknąć") : w.T == Typ.Biblioteki ? Tr("Kliknij bibliotekę, żeby ją otworzyć") : w.T == Typ.Biblioteka ? Tr("Kliknij nagranie, a zagra tutaj, w Orbicie") : w.T == Typ.Ogladane ? Tr("Kliknij, żeby oglądać albo słuchać dalej") : w.Nagrania ? Tr("Klikaj pliki, jeden po drugim. Na koniec „Gotowe”") : w.T == Typ.Kosz ? Tr("Kliknij rzecz, żeby ją przywrócić albo usunąć na zawsze") : w.T == Typ.WTle ? Tr("Te programy działają schowane. Kliknij, żeby je pokazać albo wyłączyć") : wziete != null ? (wziete.R != null ? Krotka(wziete.R.Nazwa).Split('\n')[0] : U.Nazwa(wziete.Miejsce)) + ": " + Tr(wziete.R != null ? "kliknij, gdzie ma teraz być" : "kliknij drugie, żeby je zamienić") : uklada ? Tr("Kliknij rzecz, którą chcesz przełożyć") : w.Kazdy ? w.Sciezka == null ? Tr(w.Cel ? "Wejdź do folderu, w którym mają być pliki" : "Wejdź tam, gdzie to leży") : w.Cel ? Tr("Wejdź głębiej albo kliknij: ") + (w.Tak ?? Tr("Rozpakuj tutaj")) : Tr("Kliknij plik, żeby go dodać, albo „Dodaj ten folder”") : w.T == Typ.Dodaj ? Tr("Kliknij program, żeby go dodać") : Alfabet ? Tr("Kliknij literę albo kręć kółkiem myszy") : w.T == Typ.Srodek ? Tr(U.ZwykleOkna ? "Programy są w zwykłych oknach. Zmienisz to w Ustawieniach" : "Kliknij planetę, żeby ją otworzyć") : w.T == Typ.Otwarte ? Tr("Kliknij program, żeby do niego przejść") : w.T == Typ.Reka ? Tr("Przekręć pokrętło albo kliknij plus i minus") : w.T == Typ.Problem ? Tr("Kliknij to, co Ci przeszkadza") : Tr("„Początek” wraca do Twoich rzeczy");

        // ---------- treść kręgów ----------
        bool startPyta;
        sealed class Punkt { internal Rzecz R; internal string T, Pod, Miejsce, Prog, G; internal IntPtr H; internal ImageSource Obraz; internal Action<Point> A; internal List<Punkt> L; internal int Nr; }
        // po kolei: nie, od razu Orbit, w tle. Zadanie w Windows jest to samo, więc przejście „od razu” → „w tle” zmienia tylko ustawienie
        void ZmienStart()
        {
            if (startStan == null) return; bool tak = !startStan.Value; if (!tak && !U.StartWTle) { U.StartWTle = true; Zapisz(); Rysuj(null, false); Zrobione(Tr("Start z Windows: ").TrimEnd(' ', ':'), Tr("Orbit ruszy w tle: zobaczysz pulpit Windows i kulę. Jedno kliknięcie w nią otworzy Orbita")); return; }
            U.StartWTle = false; Zapisz(); startStan = null; Rysuj(null, false); ThreadPool.QueueUserWorkItem(_ => { int k = 0; try { k = Start.Ustaw(tak); } catch (Exception ex) { Dziennik.Blad(ex, "start"); } Dispatcher.BeginInvoke(new Action(() => { startStan = k > 0; Rysuj(null, false); MeldujZmiane(k == 0 && tak ? Meldunki.Blad : Meldunki.Gotowe, Tr("Start z Windows: ").TrimEnd(' ', ':'), k == 1 ? Tr("Orbit ruszy od razu po zalogowaniu, przed innymi programami") : k == 2 ? Tr("Windows nie pozwolił na start przed innymi. Orbit ruszy razem z nimi") : tak ? Tr("Nie udało się włączyć startu z Windows") : Tr("Orbit nie ruszy sam z Windows")); })); });
        }
        bool? startStan;   // null = jeszcze sprawdzam
        // ⚙ ustawienia w grupach (właściciel 2026-12-24: „pogrupować, by się nie gubić”; 2026-12-26: „wszystko powinno być czytelne i jasne” - grupa to rzecz, którą widać na ekranie, a w niej wszystko o tej rzeczy, nic głębiej); „*” = wszystkie na jednej liście A–Z
        static readonly (string id, string nazwa, string rys)[] _grupyUstawien = { ("srodek", "Kula i tło", "kc-7"), ("planety", "Planety", "pl-10"), ("ruch", "Ruch i animacje", "u-animacje"), ("ikony", "Ikony, foldery i kursor", "folder:1:foto"), ("kokpit", "Kokpit i lampki", "kokpit-1"), ("muzyka", "Muzyka i dźwięki", "a-synth"), ("okna", "Programy i okna", "u-przestrzen"), ("pomoc", "Nauka i pomoc", "u-jak") };
        void OtworzUstawienia(string id, Point? p) => Wejdz(new Widok { T = Typ.Dostosuj, Id = id, Tytul = Tr(id == "*" ? "Ustawienia" : _grupyUstawien.Where(g => g.id == id).Select(g => g.nazwa).FirstOrDefault() ?? "Ustawienia") }, p);
        List<Punkt> PunktyUstawien()
        {
            var l = WszystkieUstawienia(); if (w.Id == "*") return l; if (w.Id != "") return l.Where(x => x.G == w.Id).ToList();
            return _grupyUstawien.Select(g => new Punkt { Obraz = Kolo.Rysunek(g.rys), T = Tr(g.nazwa), A = p => { if (g.id == "ruch") OtworzRuch(); else OtworzUstawienia(g.id, p); } }).Concat(l.Where(x => x.G == null)).ToList();   // Panel sterowania Windows stoi obok grup
        }
        List<Punkt> WszystkieUstawienia()
        {
            var u = new List<Punkt>
        {
            new Punkt { Obraz = Kolo.Rysunek("kc-" + U.KulaTu), G = "srodek", T = Tr("Wygląd kuli: ") + Tr(KulaCentralna.Nazwy[U.KulaTu]) + NaTymPulpicie, A = p => WybierzKule() },
            new Punkt { Obraz = Kolo.Rysunek(new[] { "r-0", "r-2", "r-3", "r-4" }[U.ObrotKuli]), G = "ruch", T = Tr("Obrót kuli: ") + NazwaObrotu() + Stoi("obrot"), A = p => WybierzObrot() },
            new Punkt { Obraz = Kolo.Rysunek(RysunkiKuli[U.RuchKuli]), G = "ruch", T = Tr("Światło kuli: ") + Tr(RuchyKuli[U.RuchKuli]) + Stoi("swiatlo"), A = p => Wybierz(Tr("Jakie światło ma mieć kula?"), U.RuchKuli, RuchyKuli.Select((n, i) => (Tr(n), (Action)(() => { U.RuchKuli = i; WybranyRuch("swiatlo"); }))).ToList(), RysunkiKuli) },
            new Punkt { Obraz = Kolo.Rysunek("u-ukryte"), G = "srodek", T = Tr("Przezroczystość kuli: ") + U.KoloWidac + " %", A = p => UstawPrzezroczystosc() },
            new Punkt { Obraz = Kolo.Rysunek("pl-10"), G = "planety", T = Tr("Wygląd planet"), A = p => WygladWszystkich() },
            new Punkt { Obraz = Kolo.Rysunek("u-rozmiar"), G = "planety", T = Tr("Wielkość planet: ") + Tr(new[] { "małe", "średnie", "duże" }[Math.Max(0, Math.Min(2, U.Wielkosc))]), A = p => { U.Wielkosc = (U.Wielkosc + 1) % 3; Zapisz(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek(RysunkiRuchu[U.RuchDuzych]), G = "ruch", T = Tr("Ruch planet: ") + Tr(Ruchy[U.RuchDuzych]) + Stoi("planety"), A = p => Wybierz(Tr("Jak mają się ruszać duże planety?"), U.RuchDuzych, Ruchy.Select((n, i) => (Tr(n), (Action)(() => { U.RuchDuzych = i; WybranyRuch("planety"); }))).ToList(), RysunkiRuchu) },
            new Punkt { Obraz = Kolo.Rysunek(new[] { "o-planeta", "e-iskra", "e-zorza", "e-pyl" }[U.Efekt]), G = "ruch", T = Tr("Planeta pod kursorem: ") + Tr(Efekt.Nazwy[U.Efekt]) + Stoi("efekt"), A = p => Wybierz(Tr("Planeta pod kursorem"), Array.IndexOf(new[] { Efekt.Iskra, Efekt.Zorza, Efekt.Pyl, Efekt.Bez }, U.Efekt), new[] { Efekt.Iskra, Efekt.Zorza, Efekt.Pyl, Efekt.Bez }.Select(n => (Tr(Efekt.Nazwy[n]), (Action)(() => { U.Efekt = n; WybranyRuch("efekt"); if (n != Efekt.Bez) Powiedz(Tr("Wróć na początek i najedź na planetę")); }))).ToList()) },
            new Punkt { Obraz = Kolo.Rysunek(U.Male == 0 ? "r-0" : "r-1"), G = "ruch", T = Tr("Małe planety: ") + Tr(Male[U.Male]) + Stoi("male"), A = p => Wybierz(Tr("Małe planety na orbitach"), U.Male, Male.Select((n, i) => (Tr(n), (Action)(() => { U.Male = i; WybranyRuch("male"); }))).ToList(), "r-0", "r-1", "r-1", "r-1") },
            new Punkt { Obraz = Kolo.Rysunek("duzo-" + U.Duzo), G = "planety", T = Tr("Dużo rzeczy: ") + Tr(Ukladanie[U.Duzo]), A = p => Wybierz(Tr("Jak pokazać dużo rzeczy naraz?"), U.Duzo, Ukladanie.Select((n, i) => (Tr(n), (Action)(() => { U.Duzo = i; Zapisz(); Rysuj(null, false); }))).ToList(), RysunkiUkladu) },
            new Punkt { Obraz = Kolo.Rysunek("p-pytanie"), G = "planety", T = Tr("Ciekawostki: ") + Tr(U.Ciekawostki ? "włączone" : "wyłączone"), A = p => { U.Ciekawostki = !U.Ciekawostki; Zapisz(); dolny.Buduj(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("zdjecia"), G = "planety", T = Tr("Nowości z kosmosu: ") + Tr(U.Nowosci ? "włączone" : "wyłączone"), A = p => UstawNowosci() },
            new Punkt { Obraz = Kolo.Rysunek("u-nowa"), G = "planety", T = Tr("Nowa planeta"), A = p => NowyKrag() },
            new Punkt { Obraz = Kolo.Rysunek("u-ukryte"), G = "planety", T = Tr("Ukryte planety: ") + U.Ukryte.Count, A = p => { if (U.Ukryte.Count == 0) { Powiedz(Tr("Żadna planeta nie jest ukryta. Żeby ukryć: prawy przycisk na planecie i „Ukryj”")); return; } Krag(Srodek(), Tr("Pokaż znów"), U.Ukryte.Select(k => (U.Nazwa(k), (Action)(() => { U.Ukryte.Remove(k); Zapisz(); Rysuj(null, false); }))).ToList()); } },
            new Punkt { Obraz = Kolo.Rysunek("t-" + U.TloTu), G = "srodek", T = Tr("Tło: ") + Tr(TloKosmosu.Nazwy[U.TloTu]) + NaTymPulpicie, A = p => ListaTel() },
            new Punkt { Obraz = Kolo.Rysunek("u-wyglad"), G = "srodek", T = Tr("Jasny czy ciemny: ") + Tr(U.Jasny ? "jasny" : "ciemny"), A = p => ZmienWyglad() },
            new Punkt { Obraz = Kolo.Rysunek("u-animacje"), G = "ruch", T = Tr("Ruch i animacje: ") + StanRuchu(), A = p => OtworzRuch() },
            new Punkt { Obraz = Kolo.Rysunek("kino"), G = "ruch", T = Tr("Filmy w kulach: ") + Tr(JakieFilmy[U.Filmy]) + Stoi("filmy"), A = p => Wybierz(Tr("Jak mają grać filmy w kulach?"), U.Filmy, JakieFilmy.Select((n, i) => (Tr(n), (Action)(() => UstawFilmy(i)))).ToList(), new[] { "ruch-graj", "kino", "ruch-stoj" }) },
            new Punkt { Obraz = Kolo.Rysunek("u-powitanie"), G = "ruch", T = Tr("Powitanie: ") + Tr(Powitania[U.Powitanie]) + Stoi("powitanie"), A = p => { U.Powitanie = (U.Powitanie + 1) % 4; WybranyRuch("powitanie"); if (U.Powitanie < 3) { Dzwiek.Graj("start"); Powitanie(); } } },
            new Punkt { Obraz = Kolo.Rysunek("zagiecie"), G = "ruch", T = Tr("Skok przez tunel: ") + Tr(Tunel.Nazwy[U.Skok]) + Stoi("skok"), A = p => WybierzSkok() },
            new Punkt { Obraz = Kolo.Rysunek("zdjecia"), G = "ikony", T = Tr("Obrazki: ") + Tr(U.ObrazkiRealne ? "realistyczne" : "rysunkowe"), A = p => PrzelaczObrazki() },
            new Punkt { Obraz = Kolo.Rysunek("folder:" + U.Foldery + ":foto"), G = "ikony", T = Tr("Foldery: ") + Tr(WygladFolderow.Wersje[U.Foldery]), A = p => Wybierz(Tr("Jak mają wyglądać foldery?"), U.Foldery, WygladFolderow.Wersje.Select((n, i) => (Tr(n), (Action)(() => { U.Foldery = i; NoweIkony(r => r.Folder); }))).ToList(), "folder:0:foto", "folder:1:foto", "folder:2:foto") },
            new Punkt { Obraz = Kolo.Rysunek("kosz:3:1"), G = "ikony", T = Tr("Czarna dziura: ") + Tr(Dziury[U.Dziura]), A = p => Wybierz(Tr("Gdzie ma być kosz jako czarna dziura?"), U.Dziura, Dziury.Select((n, i) => (Tr(n), (Action)(() => { U.Dziura = i; UstawDziure(); }))).ToList(), "o-zamknij", "kosz:3:1", "o-planeta", "joystick") },
            new Punkt { Obraz = Kolo.Rysunek("kosz:" + U.Kosz + ":1"), G = "ikony", T = Tr("Kosz: ") + Tr(WygladFolderow.WersjeKosza[U.Kosz]), A = p => Wybierz(Tr("Jak ma wyglądać kosz?"), U.Kosz, WygladFolderow.WersjeKosza.Select((n, i) => (Tr(n), (Action)(() => { U.Kosz = i; NoweIkony(r => r.Id == "sys:kosz"); }))).ToList(), WygladFolderow.WersjeKosza.Select((n, i) => "kosz:" + i + ":1").ToArray()) },
            new Punkt { Obraz = Kolo.Rysunek("k-" + U.Kursor), G = "ikony", T = Tr("Kursor w Orbicie: ") + Tr(KursorOrbita.Nazwy[U.Kursor]), A = p => Wybierz(Tr("Jaki kursor w Orbicie?"), U.Kursor, KursorOrbita.Nazwy.Select((n, i) => (Tr(n), (Action)(() => { U.Kursor = i; Zapisz(); KursorOrbita.Wlacz(i); Rysuj(null, false); }))).ToList(), KursorOrbita.Nazwy.Select((n, i) => "k-" + i).ToArray()) },
            new Punkt { Obraz = Kolo.Rysunek("k-" + U.KursorWindows), G = "ikony", T = Tr("Kursor w Windows: ") + Tr(U.KursorWindows == 0 ? "Bez zmian" : KursorOrbita.Nazwy[U.KursorWindows]), A = p => Wybierz(Tr("Jaki kursor w Windows i programach?"), U.KursorWindows, KursorOrbita.Nazwy.Select((n, i) => (Tr(i == 0 ? "Bez zmian" : n), (Action)(() => { U.KursorWindows = i; Zapisz(); KursorOrbita.WlaczWWindows(i); Rysuj(null, false); }))).ToList(), KursorOrbita.Nazwy.Select((n, i) => "k-" + i).ToArray()) },
            new Punkt { Obraz = Kolo.Rysunek("p-mysz"), G = "ikony", T = Tr("Wielkość kursora: ") + Tr(WielkosciKursora[KursorOrbita.Wielkosc]), A = p => WybierzWielkoscKursora() },
            new Punkt { Obraz = Kolo.Rysunek(U.UkrytePliki ? "o-oko" : "u-ukryte"), G = "ikony", T = Tr("Ukryte pliki i foldery: ") + Tr(U.UkrytePliki ? "widoczne" : "schowane"), A = p => PrzelaczUkryte() },
            new Punkt { Obraz = Kolo.Rysunek("pliki"), G = "ikony", T = Tr("Foldery ze skrótami: ") + U.FolderySkrotow.Count, A = p => ListaFolderowSkrotow() },
            new Punkt { Obraz = Kolo.Rysunek("u-usuniete"), G = "ikony", T = Tr("Usunięte z listy: ") + Wszystko.Count(r => U.Usuniete.Contains(r.Id)), A = p => { if (!Wszystko.Any(r => U.Usuniete.Contains(r.Id))) { Powiedz(Tr("Nic nie jest usunięte z listy.")); return; } Wejdz(new Widok { T = Typ.Usuniete, Tytul = Tr("Usunięte z listy") }, p); } },
            new Punkt { Obraz = Kolo.Rysunek("odinstaluj"), G = "okna", T = Tr("Zarządca programów w Sterach: ") + Tr(U.ProgramyWSterach ? "tak" : "nie"), A = p => { ZarzadcaWSterach(!U.ProgramyWSterach); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("u-przestrzen"), G = "okna", T = Tr("Programy: ") + Tr(U.ZwykleOkna ? "zwykłe okna" : "w oprawie Orbit"), A = p => { if (U.ZwykleOkna) ZwykleOkna(false); else Pytanie(Tr("Programy będą w zwykłych oknach Windows, bez oprawy i Sterów. Wróci pasek Windows. Zmienić?"), Tr("Zmień"), () => ZwykleOkna(true)); } },
            new Punkt { Obraz = Kolo.Rysunek(U.WokolPlanety ? "o-planeta" : "p-tapeta"), G = "okna", T = Tr("Wokół programu: ") + Tr(U.WokolPlanety ? "planety" : "tło"), A = p => Wybierz(Tr("Co ma być widać wokół programu w jego wielkości?"), U.WokolPlanety ? 1 : 0, new List<(string, Action)> { (Tr("Tło"), () => { U.WokolPlanety = false; Zapisz(); Rysuj(null, false); }), (Tr("Planety"), () => { U.WokolPlanety = true; Zapisz(); Rysuj(null, false); }) }, "p-tapeta", "o-planeta") },
            new Punkt { Obraz = PanelWindows.Obraz(ZnakEkranow, 0xFF5FE3C0), G = "okna", T = Tr("Drugi ekran: ") + (IleEkranow < 2 ? Tr("niepodłączony") : Tr(U.JedenEkran ? "wyłączony" : U.DrugiZwykly ? "zwykły Windows" : "z Orbitem")), A = p => { if (IleEkranow < 2) { Powiedz(Tr("Podłącz drugi ekran, a Orbit sam go obejmie")); return; } Wybierz(Tr("Co na drugim ekranie?"), U.JedenEkran ? 2 : U.DrugiZwykly ? 1 : 0, new List<(string, Action)> { (Tr("Orbit"), () => WybierzEkrany(false, false)), (Tr("Zwykły Windows"), () => WybierzEkrany(false, true)), (Tr("Nic, używam jednego"), () => WybierzEkrany(true, U.DrugiZwykly)) }, "u-przestrzen", "pulpit-w", "o-okno"); } },
            new Punkt { Obraz = Kolo.Rysunek(U.FolderyPlanety ? "o-planeta" : "pliki"), G = "okna", T = Tr("Foldery otwierają się: ") + Tr(U.FolderyPlanety ? "jako planety" : "w Ładowni"), A = p => { U.FolderyPlanety = !U.FolderyPlanety; Zapisz(); Rysuj(null, false); Powiedz(Tr(U.FolderyPlanety ? "Foldery i dyski otwierają się teraz jako planety" : "Foldery i dyski otwierają się teraz w Ładowni")); } },
            new Punkt { Obraz = Kolo.Rysunek("p-tarcza"), G = "okna", T = Tr("Wygląd okien: ") + Tr(U.OknaElipsy ? "nowy, w elipsie" : "dotychczasowy, prostokątny"), A = p => { SrebrneRamki = U.OknaElipsy = !U.OknaElipsy; Zapisz(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("u-okna"), G = "okna", T = Tr("Zwykłe okna: ") + U.Wolne.Count, A = p => OtworzZwykleOkna() },
            new Punkt { Obraz = Kolo.Rysunek("u-satelity"), G = "okna", T = Tr("Zminimalizowane: ") + Tr(Zwijanie[U.Zminimalizowane]), A = p => Wybierz(Tr("Gdzie zminimalizowane programy?"), U.Zminimalizowane, Zwijanie.Select((n, i) => (Tr(n), (Action)(() => { U.Zminimalizowane = i; Zapisz(); Rysuj(null, false); }))).ToList()) },
            new Punkt { Obraz = Kolo.Rysunek("okno-w-rogu"), G = "okna", T = Tr("Iluminatory w rogach: ") + Tr(U.RogiWszedzie ? "nad wszystkim" : "tylko w Kosmosie"), A = p => { U.RogiWszedzie = !U.RogiWszedzie; Zapisz(); UstawOknaRogow(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("u-widzety"), G = "okna", T = Tr("Moje widżety: ") + Tr(WygladyWidzetow[U.WidzetyWyglad]), A = p => WybierzMiejsce() },
            new Punkt { Obraz = Kolo.Rysunek("p-litery"), G = "okna", T = Tr("Napisy w Sterach: ") + Tr(U.SteryNapisy ? "tak" : "nie"), A = p => { U.SteryNapisy = !U.SteryNapisy; Zapisz(); OdswiezStery(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("o-listwa"), G = "okna", T = Tr("Kolejność w Sterach: ") + Tr(U.KolejSterow.Count > 0 ? "Twoja" : "zwykła"), A = p => { if (U.KolejSterow.Count == 0) Powiedz(Tr("Przytrzymaj przycisk w Sterach i przesuń go w lewo albo w prawo")); else Pytanie(Tr("Wrócić do zwykłej kolejności w Sterach? Grupy zostaną."), Tr("Tak"), ZwyklaKolejnosc); } },
            new Punkt { Obraz = Kolo.Rysunek("u-ostatnio"), G = "okna", T = Tr("Po włączeniu komputera: ") + Tr(new[] { "nic", "pyta o programy", "programy wracają" }[U.Powrot]), A = p => { U.Powrot = (U.Powrot + 2) % 3; U.Wczoraj = U.Powrot > 0; if (!U.Wczoraj) { zapisana = null; SchowajOstatnio(); try { File.Delete(PlikOstatnio); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "ostatnio.json"); } } Zapisz(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("u-start"), G = "okna", T = Tr("Start z Windows: ") + (startStan == null ? "…" : Tr(!startStan.Value ? "nie" : U.StartWTle ? "cicho w tle" : "od razu Orbit")), A = p => ZmienStart() },
            new Punkt { Obraz = Kolo.Rysunek("uspij"), G = "okna", T = Tr("Zbędne w Windows: ") + Tr(U.Usypia ? "śpi" : "pracuje"), A = p => { U.Usypia = !U.Usypia; Zapisz(); if (przestrzen != null) Usypianie.Ustaw(U.Usypia); Rysuj(null, false); Powiedz(Tr(U.Usypia ? "Menu Start, widżety, telefon, Copilot i Teams pracują wolniej w tle. Otwarte od razu się budzą" : "Windows pracuje jak zwykle")); } },
            new Punkt { Obraz = PanelWindows.Obraz(ZnakDzwonka, Zol), G = "okna", T = Tr("Powiadomienia pokazuje: ") + (DymkiWindows.Mozna && U.Powiadomienia == 0 ? "Orbit" : "Windows"), A = p => { if (!DymkiWindows.Mozna) { Strona("notifications"); return; } KtoPokazuje(U.Powiadomienia == 0 ? 1 : 0); Rysuj(null, false); } },
            new Punkt { Obraz = PanelWindows.Obraz(ZnakDzwonka, Ziel), G = "okna", T = Tr("Skupienie na pełnym ekranie: ") + Tr(U.Skupienie ? "włączone" : "wyłączone"), A = p => { U.Skupienie = !U.Skupienie; Zapisz(); Rysuj(null, false); Powiedz(Tr(U.Skupienie ? "Przy grze, filmie i programie na pełnym ekranie będzie cisza. Powiadomienia czekają pod dzwonkiem" : "Powiadomienia wysuną się także nad grą i filmem")); } },
            new Punkt { Obraz = Kolo.Rysunek("p-ulatwienia"), G = "okna", T = Tr("Narrator: ") + Tr(U.NarratorSkrotem ? "także skrótem Windows" : "tylko na życzenie"), A = p => WybierzNarratora() },
            new Punkt { Obraz = PanelWindows.Obraz(ZDysk, CzerO), G = "okna", T = Tr("Ostrzeżenia o komputerze: ") + Tr(U.Ostrzezenia ? "włączone" : "wyłączone"), A = p => { PrzelaczOstrzezenia(); Rysuj(null, false); } },
            new Punkt { Obraz = Kolo.Rysunek("u-statystyki"), G = "pomoc", T = Tr("Moje statystyki"), A = p => OtworzStatystyki(p) },
            new Punkt { Obraz = Kolo.Rysunek("u-uczenie"), G = "pomoc", T = Tr("Uczenie się: ") + Tr(nauka.Wylaczona ? "wyłączone" : "włączone"), A = p => MenuNauki() },
            new Punkt { Obraz = Kolo.Rysunek("p-klodka"), G = "pomoc", T = Tr("Prawa autorskie"), A = p => Pytanie(Tr("Prawa do Velivo Orbit i wszystkich programów Velivo należą do autora: MichAel, Velivo Labs.\n\nBez wiedzy i pisemnej zgody autora nikt, także firma ani sklep z aplikacjami, nie może kopiować ani zmieniać programu i jego kodu, ani powielać jego wyglądu i autorskich rozwiązań chronionych prawem.\n\nZdjęcia NASA, czcionka i biblioteki należą do swoich autorów. Pełny tekst jest w pliku „Prawa autorskie.txt” obok programu.") + "\n\n© 2026 Velivo Labs - MichAel", Tr("Rozumiem"), () => { }, true, 640, 0.031) },
            new Punkt { Obraz = Kolo.Rysunek("u-uczenie"), G = "pomoc", T = Tr("Jak myśli Orbit"), A = p => JakMysli() },
            new Punkt { Obraz = Kolo.Rysunek("u-dzwieki"), G = "muzyka", T = Tr("Dźwięki"), A = p => Wejdz(new Widok { T = Typ.Dzwieki, Tytul = Tr("Dźwięki") }, p) },
            new Punkt { Obraz = Kolo.Rysunek("komputer"), G = "pomoc", T = Tr("Dobierz do komputera"), A = p => ProponujTeraz() },
            new Punkt { Obraz = Kolo.Rysunek("dyski"), G = "pomoc", T = Tr("Pliki robocze: ") + StanRoboczych(), A = p => MiejsceRoboczych() },
            new Punkt { Obraz = Kolo.Rysunek("u-jak"), G = "pomoc", T = Tr("Jak to działa"), A = p => WybierzLekcje() },
            new Punkt { Obraz = Kolo.Rysunek("p-pytanie"), G = "pomoc", T = Tr("Podpowiedzi: ") + Tr(Radzenie[U.Rady]).ToLower(), A = p => WybierzRadzenie() },
            new Punkt { Obraz = Kolo.Rysunek("u-szybciej"), G = "pomoc", T = Tr("Szybsze sposoby"), A = p => Pytanie(Tr("Prawy przycisk myszy: co można zrobić z rzeczą.\nKółko myszy: pokazuje więcej.\nPrzytrzymaj i przesuń: przekłada.\nEsc: wstecz.\nKlawisz Windows: z programu na początek.\nCtrl + Windows + strzałka albo cyfra: inny pulpit.\nF5: czyta folder od nowa. F1: pomoc."), Tr("Rozumiem"), () => { }, true) },
            new Punkt { Obraz = Kolo.Rysunek("u-odnowa"), G = "pomoc", T = Tr("Układ od nowa"), A = p => Pytanie(Tr("Ułożyć wszystko od nowa? Zniknie tylko Twoje układanie na planetach, pliki zostają."), Tr("Ułóż od nowa"), () => { U.Miejsca.Clear(); U.Przypiete.Clear(); U.Zdjete.Clear(); U.Stoi.Clear(); U.Nazwy.Clear(); U.Kolejnosc.Clear(); U.Ukryte.Clear(); U.Usuniete.Clear(); U.NaGlownym.Clear(); Zapisz(); DoSrodka(); }) },
            new Punkt { Obraz = Kolo.Rysunek("p-konto"), T = Tr("Moje ustawienia"), A = p => MojeUstawienia() },
            new Punkt { Obraz = Kolo.Rysunek("u-odnowa"), T = Tr("Przywróć domyślne"), A = p => PrzywrocDomyslne() },
            new Punkt { Obraz = Kolo.Rysunek("u-panel"), T = Tr("Panel sterowania"), A = p => Ustawienia(p) },
            PunktPada()
        };
            u.InsertRange(u.FindIndex(x => x.G == "okna"), PunktyKokpitu().Concat(PunktyMuzyki()));
            if (U.RuchDuzych == PowolnaOrbita) u.Insert(u.FindIndex(x => x.T.StartsWith(Tr("Ruch planet: "), StringComparison.Ordinal)) + 1, new Punkt { Obraz = Kolo.Rysunek("u-szybciej"), G = "ruch", T = Tr("Tempo planet: ") + Tr(Tempa[U.Tempo]), A = p => { U.Tempo = (U.Tempo + 1) % 3; Zapisz(); Rysuj(null, false); } });
            if (U.TloTu > 0 && U.TloTu != TloKosmosu.Czarne) u.Insert(u.FindIndex(x => x.G == "ruch") + 1, new Punkt { Obraz = Kolo.Rysunek(U.RuchTla == 0 ? "r-0" : "r-3"), G = "ruch", T = Tr("Ruch tła: ") + Tr(RuchTegoTla[RuchTlaNr]) + Stoi("tlo"), A = p => WybierzRuchTla() });
            return u;
        }
        List<Punkt> PunktyMiejsca()
        {
            if (w.T == Typ.Dostosuj && startStan == null && !startPyta) { startPyta = true; ThreadPool.QueueUserWorkItem(_ => { bool t = false; try { t = Start.Wlaczony(); } catch (Exception ex) { Dziennik.Blad(ex, "start"); } Dispatcher.BeginInvoke(new Action(() => { startStan = t; startPyta = false; if (w.T == Typ.Dostosuj) Rysuj(null, false); })); }); }
            if (w.T == Typ.Dostosuj) return PunktyUstawien();
            if (w.T == Typ.Biblioteki) return PunktyBibliotek();
            if (w.T == Typ.Dzwieki) return PunktyDzwieki(); if (w.T == Typ.Problem) return PunktyProblemu();
            if (w.T == Typ.Otwarte) return PunktyOtwarte(); if (w.T == Typ.WTle) return PunktyWTle(); if (w.T == Typ.Kosz) return PunktyKosza(); if (w.T == Typ.Pulpit) return PunktyPulpitu();
            if (w.T == Typ.Usuniete) { var us = Wszystko.Where(r => U.Usuniete.Contains(r.Id)).ToList(); Sortowanie(us.Count); return Alfabetycznie(us, r => Krotka(r.Nazwa)).Select(x => new Punkt { R = x.x, A = p => Przywroc(x.x) }).ToList(); }   // jedno kliknięcie = wraca
            if (w.T == Typ.Dodaj) return Wszystko.Where(r => r.Program && (w.Id == DoZestawu ? !TrescZestawu.Any(x => x.Id == r.Id) && !r.Id.StartsWith("sys:", StringComparison.Ordinal) : w.Id == DoNarzedzi ? !ListaNarzedzi.Contains("r:" + r.Id) : w.Id == "" ? !U.Srodek(r) : w.Id == "skroty" ? !U.WSkrotach(r) : !U.Lezy(r, w.Id))).OrderByDescending(r => r.Ile).ThenByDescending(r => r.Ostatnio).Select(r => new Punkt { R = r, A = p => { if (w.Id == DoZestawu) { DoZestawuTego(r); Rysuj(null, false); } else if (w.Id == DoNarzedzi) { DoNarzedziowni("r:" + r.Id); Rysuj(null, false); } else if (w.Id == "") { NaPulpit(r); Rysuj(null, false); } else Przenies(r, w.Id); } }).ToList();
            if (w.T == Typ.Ustawienia) return PanelWindows.Tematy.Select(t => new Punkt { T = Tr(t.Nazwa), Obraz = ObrazPanelu(t.Nazwa), A = p => Wejdz(new Widok { T = Typ.Temat, Id = t.Nazwa, Tytul = Tr(t.Nazwa) }, p) }).ToList();
            if (w.T == Typ.Temat) return PanelWindows.Tematy.First(t => t.Nazwa == w.Id).Rzeczy.Select(PunktTematu).ToList();
            var l = Lista().Select(r => new Punkt { R = r, A = p => Otworz(r, p) }); if (NaPlikach) { var na = l.ToList(); if (duzyTeraz && JakTu() == Najczesciej) return na; na.AddRange(PunktyNowe(6)); return sortTeraz == 2 ? Alfabetycznie(na, NazwaPunktu).Select(x => x.x).ToList() : na; } if (w.T != Typ.Miejsce || w.Id != "skroty") return l.ToList();
            return U.KolejKolek.Select(m => new Punkt { Miejsce = m, T = U.Nazwa(m), Obraz = ObrazMiejsca(m), A = p => OtworzMiejsce(m, p) }).Concat(l).ToList();   // własne kółka stoją pierwsze
        }
        // ---------- dźwięki ----------
        // muzyka w tle: wybór, a gdy gra - także losowanie i głośność; w Ustawieniach i w „Dźwiękach” to samo
        List<Punkt> PunktyMuzyki()
        {
            var l = new List<Punkt> { new Punkt { Obraz = Kolo.Rysunek(_podklady[U.Podklad]), G = "muzyka", T = Tr("Muzyka w tle: ") + (U.Podklad == Podklad.Wlasny ? NazwaPliku(U.PodkladPlik) : Tr(Podklad.Nazwy[U.Podklad])), A = p => Wybierz(Tr("Co ma grać w tle?"), Array.IndexOf(_muzyka, U.Podklad), _muzyka.Select(i => (Tr(Podklad.Nazwy[i]), (Action)(() => { if (i == Podklad.Wlasny) MojaMuzyka(); else { OcenMuzyke(i, 1.5); UstawPodklad(i); } }))).ToList(), _muzyka.Select(i => _podklady[i]).ToArray()) } };
            if (U.Podklad != Podklad.Bez) l.Add(new Punkt { Obraz = Kolo.Rysunek(U.PodkladLosowo ? "o-zamien" : "u-odnowa"), G = "muzyka", T = Tr("Muzyka w tle, granie: ") + Tr(U.PodkladLosowo ? "losowo" : "jeden w pętli"), A = p => { U.PodkladLosowo = !U.PodkladLosowo; UstawPodklad(U.Podklad); Powiedz(Tr(U.PodkladLosowo ? "Co kilkanaście minut powoli wejdzie inny dźwięk" : "Zostaje jeden dźwięk")); } });
            if (U.Podklad != Podklad.Bez || U.TonGra) l.Add(new Punkt { Obraz = Kolo.Rysunek("p-suwaki"), G = "muzyka", T = Tr("Muzyka w tle, głośność: ") + Tr(new[] { "", "cicho", "średnio", "głośno" }[U.PodkladGlos]), A = p => { U.PodkladGlos = U.PodkladGlos % 3 + 1; UstawPodklad(U.Podklad); } }); if (U.Podklad != Podklad.Bez) l.Add(new Punkt { Obraz = Kolo.Rysunek(U.PodkladStoi ? "muz-graj" : "muz-stoj"), G = "muzyka", T = Tr("Muzyka teraz: ") + Tr(U.PodkladStoi ? "zatrzymana" : "gra"), A = p => ZatrzymajMuzyke(!U.PodkladStoi) });
            // ton do relaksu: włącznik, wybór i głośność; gra pod muzyką, a gdy ona stoi - sam
            l.Add(new Punkt { Obraz = Kolo.Rysunek(U.TonGra ? "a-ton" : "a-ton-stoi"), G = "muzyka", T = Tr("Ton do relaksu: ") + Tr(!U.TonGra ? "wyłączony" : U.TonStoi ? "zatrzymany" : "włączony"), A = p => PrzelaczTon() });
            l.Add(new Punkt { Obraz = Kolo.Rysunek(U.TonTla >= Podklad.Binauralne ? "a-sluchawki" : "a-hz"), G = "muzyka", T = Tr("Jaki ton: ") + Tr(Podklad.Tony[U.TonTla]), A = p => Wybierz(Tr("Jaki ton do relaksu?"), U.TonTla - 1, Podklad.Tony.Skip(1).Select((n, i) => (Tr(n), (Action)(() => { U.TonTla = i + 1; U.TonGra = false; PrzelaczTon(); }))).ToList(), Podklad.Tony.Skip(1).Select((n, i) => i + 1 >= Podklad.Binauralne ? "a-sluchawki" : "a-hz").ToArray()) });
            if (U.TonGra) l.Add(new Punkt { Obraz = Kolo.Rysunek("p-suwaki"), G = "muzyka", T = Tr("Ton do relaksu, głośność: ") + Tr(new[] { "", "cicho", "średnio", "głośno" }[U.TonGlos]), A = p => { U.TonGlos = U.TonGlos % 3 + 1; Zapisz(); WlaczPodklad(); Rysuj(null, false); } }); return l;
        }
        List<Punkt> PunktyDzwieki()
        {
            var l = new List<Punkt> { new Punkt { Obraz = Kolo.Rysunek(Dzwiek.Glosnosc == 0 ? "o-cisza" : "o-glos"), T = Tr("Głośność: ") + Tr(new[] { "bez dźwięku", "cicho", "średnio", "głośno" }[Dzwiek.Glosnosc]), A = p => { U.Dzwieki = Dzwiek.Glosnosc = (Dzwiek.Glosnosc + 1) % 4; Zapisz(); Rysuj(null, false); Dzwiek.Graj("miejsce", 4); } } };
            l.AddRange(PunktyMuzyki());
            l.Add(new Punkt { Obraz = Kolo.Rysunek("p-mysz"), T = Tr("Kliknięcie: ") + NazwaKliku(false) + (NazwaKliku(false) == NazwaKliku(true) ? "" : " · " + NazwaKliku(true)), A = p => OtworzKlik() });
            foreach (var z in Dzwiek.Zdarzenia) l.Add(new Punkt { Obraz = ObrazPanelu(z.Nazwa), T = Tr(z.Nazwa) + (Dzwiek.Wlasny(z.Id) ? "\n" + Tr("Twój") : ""), A = p => MenuDzwieku(z.Id, Tr(z.Nazwa)) }); return l;
        }
        void MenuDzwieku(string z, string nazwa)
        {
            var l = new List<(string, Action)> { (Tr("Posłuchaj"), () => { Dzwiek.Graj(z, 0, true); MenuDzwieku(z, nazwa); }), (Tr("Wgraj swój"), () => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Skąd wziąć dźwięk?"), Wybor = r => WgrajDzwiek(z, nazwa, r) }, null)) };
            if (Dzwiek.Wlasny(z)) l.Add((Tr("Dźwięk z Orbit"), () => { try { Dzwiek.Przywroc(z); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, z); Powiedz(Tr("Nie udało się zmienić dźwięku. Poczekaj, aż przestanie grać, i spróbuj jeszcze raz")); return; } Rysuj(null, false); Dzwiek.Graj(z, 0, true); Powiedz(nazwa + Tr(": znów dźwięk z Orbit")); }));
            Krag(Srodek(), nazwa, l, false);
        }
        // ---------- podkład w pętli ----------
        static readonly string[] _podklady = { "o-cisza", "e-zorza", "u-przestrzen", "e-pyl", "a-samotne", "a-akordy", "a-synth", "muzyka", "a-niewazkosc", "a-chor", "a-swiatlo", "a-zacmienie", "a-kometa", "a-wschod" };
        static readonly int[] _muzyka = new[] { Podklad.Bez }.Concat(Podklad.Nasze).Concat(new[] { Podklad.Wlasny }).ToArray();   // kolejność na ekranie
        static bool ToDzwiek(Widok v, Rzecz r) => v.Nagrania ? !r.Folder && DoBiblioteki(r.Otworz) : v.Zdjecia ? JakiPlik(r) == Rodzaj.Zdjecie || v.Filmy && FilmTla.ToFilm(r.Otworz) : v.Muzyka ? Podklad.Rozszerzenia.Any(x => r.Otworz.EndsWith(x, StringComparison.OrdinalIgnoreCase)) : r.Otworz.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
        void PrzelaczTon() { if (!U.TonGra || !U.TonStoi) U.TonGra = !U.TonGra; U.TonStoi = false; Zapisz(); WlaczPodklad(); Rysuj(null, false); Powiedz(!U.TonGra ? Tr("Ton do relaksu wyłączony") : Tr("Ton do relaksu: ") + Tr(Podklad.Tony[U.TonTla]) + (U.TonTla >= Podklad.Binauralne ? "\n" + Tr("Ten ton działa tylko w słuchawkach") : "")); }
        void WlaczPodklad() { Podklad.Moje = Utwory().ToArray(); Podklad.Wagi = nauka.WagiMuzyki(DateTime.Now); Podklad.Grane = U.PodkladGrane; Podklad.Zmieniono = nr => Dispatcher.BeginInvoke(new Action(() => { OcenMuzyke(nr, 0.3); U.PodkladGrane = Podklad.Grane; U.Zapisz(); })); bool ton = U.TonGra && !U.TonStoi, sam = U.PodkladStoi && ton; Podklad.Zatrzymany(U.PodkladStoi && !sam); Podklad.UstawTon(ton ? U.TonTla : 0, U.TonGlos); Podklad.Ustaw(sam ? Podklad.Bez : U.Podklad, U.PodkladPlik, U.PodkladGlos, U.PodkladLosowo, p => Dispatcher.BeginInvoke(new Action(() => { U.Podklad = Podklad.Bez; Zapisz(); if (w.T == Typ.Dzwieki || w.T == Typ.Dostosuj) Rysuj(null, false); Powiedz(Tr("Nie udało się zagrać muzyki w tle: ") + Path.GetFileName(p ?? "") + Tr(". Wybierz inną w Dźwiękach")); }))); }
        void UstawPodklad(int i) { U.PodkladStoi = U.TonStoi = false; U.Podklad = i; Zapisz(); WlaczPodklad(); Rysuj(null, false); }
        void WgrajDzwiek(string z, string nazwa, Rzecz r)
        {
            Powiedz(Tr("Wgrywam: ") + r.Nazwa); ThreadPool.QueueUserWorkItem(_ =>
            {
                string b = null; bool skrocony = false; try { skrocony = Dzwiek.Wgraj(z, r.Otworz); }
                catch (InvalidDataException ex) { Dziennik.Blad(ex, "dźwięk użytkownika"); b = Tr("Tego pliku nie umiem odczytać. Wybierz zwykły plik WAV."); }
                catch (Exception ex) { Dziennik.Blad(ex, "dźwięk użytkownika"); b = Tr("Nie udało się wgrać dźwięku."); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (b != null) { Powiedz(b); return; } Dzwiek.Zapomnij(z); if (w.Wybor != null) { while (droga.Count > 0 && w.T != Typ.Dzwieki) w = droga.Pop(); Rysuj(null, true); }
                    Dzwiek.Graj(z, 0, true); Powiedz(nazwa + Tr(": gra teraz Twój dźwięk") + (skrocony ? Tr(", skrócony do 10 sekund") : ""));
                }));
            });
        }
        void Ustawienia(Point p) => Wejdz(new Widok { T = Typ.Ustawienia, Tytul = Tr("Panel sterowania") }, p);

        // ---------- otwieranie ----------
        internal void Otworz(Rzecz r, Point p)
        {
            Zastoj.Krok("otwieranie " + r.Nazwa); FilmUstap(); SprawdzDziala();   // stan z tej chwili: program zamknięty przed sekundą trzeba uruchomić, a nie do niego przechodzić
            if (r.Niedostepny) { ThreadPool.QueueUserWorkItem(_ => { var dysk = BazaProgramow.OdlaczonyDysk(r.Id); Dispatcher.BeginInvoke(new Action(() => { if (dysk != null) { Powiedz(Krotka(r.Nazwa) + Tr(" jest na dysku, który nie jest teraz podłączony: ") + dysk); return; } r.Niedostepny = false; Otworz(r, p); })); }); return; }   // dysk mógł wrócić przed chwilą; pytanie o sieciowy potrafi trwać
            if (w.Wybor == null) Uzyta(r);
            if (r.Id == "sys:komputer") { OtworzDyski(r.Nazwa, p); return; }
            if (r.Id == "sys:ustawienia" || PanelWindows.Skrot(r)) { Ustawienia(p); return; }
            if (r.Id == "sys:wylacz") { Wylaczanie(); return; }
            if (r.Id == "sys:kosz") { OtworzKosz(p); return; }
            if (r.Folder) { Wejdz(new Widok { T = Typ.Folder, Tytul = r.Nazwa.Split('\n')[0], Sciezka = r.Cel != "" ? r.Cel : r.Otworz, Wybor = w.Wybor, Kazdy = w.Kazdy, Cel = w.Cel, Nowy = w.Nowy, Muzyka = w.Muzyka, Zdjecia = w.Zdjecia, Filmy = w.Filmy, Nagrania = w.Nagrania, Tak = w.Tak }, p); return; }
            if (w.Wybor != null && w.Kazdy || w.Wybor != null && !r.Folder && ToDzwiek(w, r)) { w.Wybor(r); return; }
            ZapamietajCel(r); var h = r.Program ? OknoDo(r) : IntPtr.Zero; if (h != IntPtr.Zero) { NaCel(h); if (pole.Children.OfType<Kolo>().FirstOrDefault(k => k.H == h && k.Klucz?.StartsWith(ZnakZ, StringComparison.Ordinal) == true) is Kolo sat) { ZOrbity(sat, h); return; } Dzwiek.Graj("program"); void Pokaz() { PokazProgram(h); Tunel.Otworz(); } if (!Skok(false, r.Ikona, p, () => Dispatcher.BeginInvoke(new Action(Pokaz)), null, OknoTunelu(h))) Pokaz(); return; }   // już działa - przejście do niego; krążący na orbicie wraca stamtąd
            if (U.Skok == Tunel.DoOkna) SkokDoOkna(r.Ikona, p, r.Nazwa, Gramy(r), OknoTunelu(r), KluczCzasu(r)); else Skok(r.Program, r.Ikona, p, null, null, OknoTunelu(r), KluczCzasu(r), Gramy(r)); if (r.Program) { Otwieram(r); PamietajOkno(r); } Puszczaj(r.Otworz, r.Nazwa, false, null, r.Program ? r : null);
        }
        void Otwieram(Rzecz r) { PrzeczytaneW(r); otwierane.RemoveAll(x => x.r.Id == r.Id); if (otwierane.Count > 20) otwierane.RemoveAt(0); otwierane.Add((r, new HashSet<IntPtr>(OknaRzeczy(r) ?? new List<IntPtr>()))); }
        internal void SkokDoOkna(ImageSource ikona, Point p, string nazwa, bool gra, Przestrzen.Prostokat? wOknie = null, string klucz = null) { if (Skok(true, ikona, p, null, Krotka(nazwa).Split('\n')[0], wOknie, klucz, gra)) Gotowosc.Czekaj(gra, gra ? Tunel.NajdluzejGra : Tunel.NajdluzejProgram, () => Tunel.Otworz(true)); }
        // tunel leci obok: niczego nie wstrzymuje, a kończy się, gdy jest okno. false = bez tunelu, więc od razu do rzeczy
        internal bool Skok(bool program, ImageSource ikona, Point p, Action zakryty = null, string nazwa = null, Przestrzen.Prostokat? wOknie = null, string klucz = null, bool gra = false) => polowa < 0 && Rusza("skok") && WidacKosmos && PresentationSource.FromVisual(pole) != null && Tunel.Skocz(U.Skok, program, wOknie ?? PoleOkna(), pole.PointToScreen(p), ikona, zakryty, nazwa, wOknie != null ? RogOkna : 0, klucz == null ? 0 : TypowyCzas(klucz, gra), s => Dispatcher.BeginInvoke(new Action(() => ZapamietajCzas(klucz, s))));
        Przestrzen.Prostokat PoleOkna() { var g = (FrameworkElement)Content; var a = g.PointToScreen(new Point(0, 0)); var b = g.PointToScreen(new Point(g.ActualWidth, g.ActualHeight)); return new Przestrzen.Prostokat { L = (int)Math.Round(a.X), T = (int)Math.Round(a.Y), R = (int)Math.Round(b.X), B = (int)Math.Round(b.Y) }; }
        // program, który już działał schowany przy zegarze, pokazuje okno sam, ale Windows nie daje mu wyjść na wierzch - zostałoby za kręgami.
        // Przez 20 s po otwarciu Orbit podnosi nowe okno; po 1,5 s także stare okno o tej nazwie. Gdy na wierzch wyszło już cokolwiek innego, nie robi nic
        DispatcherTimer pilnuje, pilnujeW;
        // okienko startowe (Steam, Xbox, ładowanie) zamyka się, a właściwe okno przychodzi dopiero po nim i Windows zostawia je pod Kosmosem (właściciel 2026-12-28: „uruchomiłem grę ze Sterów i musiałem kliknąć w nią w otwartych”).
        // Czekamy więc dalej, gra najwyżej 2 minuty. Każde okno pokazujemy raz, więc zwinięte przez użytkownika zostaje zwinięte, a po jego kliknięciu liczy się już tylko okno tego programu
        void DopilnujWlasciwego(Rzecz r, string nazwa, HashSet<IntPtr> byly)
        {
            int od = Environment.TickCount, naj = Gramy(r) ? 120000 : 45000, spokoj = 0; var t = pilnujeW = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; bool Jego(IntPtr h) => r != null && JegoOkno(r, h, Win.Program(h)) || nazwa.Length > 3 && Win.Tytul(h).IndexOf(nazwa, StringComparison.CurrentCultureIgnoreCase) >= 0;
            t.Tick += Dziennik.Pewnie(() =>
            {
                if (zamyka || unchecked(Environment.TickCount - od) > naj) { t.Stop(); return; } if (Win.InnyNaWierzchu()) { var g = Win.NaWierzchu(); if (!Jego(g) || przestrzen?.Biezacy == g) byly.Add(g); if (Jego(g) && ++spokoj > 20) t.Stop(); return; } spokoj = 0;
                int k = BoczneMyszy.Klikniete; bool klikal = k != 0 && unchecked(k - od) > 700; var h = Win.Otwarte().FirstOrDefault(x => !byly.Contains(x) && (!klikal || Jego(x))); if (h == IntPtr.Zero) return; byly.Add(h); Win.Pokaz(h); Win.WezKlawiature(h); przestrzen?.Podnies(h);
            }); t.Start();
        }
        void Dopilnuj(string nazwa, Rzecz r = null)
        {
            pilnujeW?.Stop(); pilnuje?.Stop(); UstapProgramowi(); Win.PozwolNaWierzch(); var byly = new HashSet<IntPtr>(Win.Otwarte()); nazwa = nazwa.Split('\n')[0].Trim(); int n = 0; var t = pilnuje = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += (s, e) =>
            {
                if (n == 24) KursorOrbita.Czekaj(false); if (++n > 80 || Win.InnyNaWierzchu()) { t.Stop(); ProgramJest(); KursorOrbita.Czekaj(false); Tunel.Otworz(); if (r != null) DopilnujWlasciwego(r, nazwa, byly); return; } var l = Win.Otwarte(); var h = l.FirstOrDefault(x => !byly.Contains(x)); if (h == IntPtr.Zero && n >= 6 && nazwa.Length > 3) h = l.FirstOrDefault(x => Win.Tytul(x).IndexOf(nazwa, StringComparison.CurrentCultureIgnoreCase) >= 0);
                if (h == IntPtr.Zero) return; t.Stop(); ProgramJest(); KursorOrbita.Czekaj(false); NaCel(h); Win.Pokaz(h); przestrzen?.Podnies(h); Tunel.Otworz(); byly.Add(h); if (r != null) DopilnujWlasciwego(r, nazwa, byly);
            }; KursorOrbita.Czekaj(true); t.Start();
        }
        void Puszczaj(string co, string nazwa, bool admin, string arg = null, Rzecz r = null) { Dzwiek.Graj("program"); Powiedz(Tr("Otwieram: ") + nazwa); FilmUstap(); Dopilnuj(nazwa, r); var cel1 = !string.IsNullOrEmpty(r?.Cel) ? r.Cel : co; var strony = SilnikStron.DlaProgramu(cel1); if (strony != null) { if (co.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && File.Exists(cel1)) { co = cel1; arg = r.Arg; } PilnujPrzeciekow(nazwa, cel1); } Win.Uruchom(co, admin, p => Dispatcher.BeginInvoke(new Action(() => { if (p != null) { NieLaduje(); Tunel.Otworz(true); } if (p == "") dymek.Visibility = Visibility.Collapsed; else if (p != null) Powiedz(Tr("Nie otwarto: ") + nazwa + ". " + p); })), arg); }
        internal (string nazwa, string rys, Action a)[] OpcjeWylaczania() => new (string, string, Action)[] { (Tr("Uśpij"), "uspij", () => Pytanie(Tr("Uśpić komputer?"), Tr("Uśpij"), Win.Uspij)), (Tr("Uruchom ponownie"), "ponownie", () => Zasilanie(Tr("Uruchomić komputer ponownie?"), Tr("Uruchom ponownie"), "shutdown.exe", "/r /t 0")), (Tr("Wyłącz"), "wylacz", () => Zasilanie(Tr("Wyłączyć komputer?"), Tr("Wyłącz"), "shutdown.exe", "/s /t 0")), (Tr("Wyloguj"), "wyloguj", () => Zasilanie(Tr("Wylogować?"), Tr("Wyloguj"), "shutdown.exe", "/l")), (Tr("Pulpit Windows"), "pulpit-w", PokazPulpitWindows) };
        internal void Wylaczanie() { var l = OpcjeWylaczania(); Krag(Srodek(), Tr("Dobranoc, kosmosie"), l.Select(x => (x.nazwa, x.a)).ToList(), true, l.Select(x => x.rys).ToArray()); }
        // program uruchomiony jako administrator: Windows wymaga zgody. Zwinięty można też tylko schować - wróci, gdy znowu się go otworzy
        readonly HashSet<IntPtr> schowane = new HashSet<IntPtr>();
        internal void ZamknijAdministratora(List<IntPtr> l) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (przestrzen?.Biezacy != IntPtr.Zero) DoKregow(); var n = Win.Tytul(l[0]); var w1 = new List<(string, Action)> { (Tr("Zamknij, Windows zapyta"), () => ThreadPool.QueueUserWorkItem(_ => { string b; try { b = Win.ZamknijZaZgoda(l); } catch (Exception ex) { Dziennik.Blad(ex, "zamykanie za zgodą"); b = ex.Message; } Dispatcher.BeginInvoke(new Action(() => { Powiedz(b ?? Tr("Zamykam: ") + n); PokazZwiniete(false); dolny.Odswiez(); })); })) }; var rys = new List<string> { "bezpieczenstwo" };
            if (l.All(Win.Zwiniete)) { w1.Add((Tr("Tylko schowaj"), () => { schowane.UnionWith(l); PokazZwiniete(false); dolny.Odswiez(); Powiedz(n + Tr(" działa dalej. Wróci, gdy go otworzysz")); })); rys.Add("u-ukryte"); }
            Krag(Srodek(), n, w1, true, rys.ToArray()); Powiedz(Tr("Ten program działa jako administrator, więc Windows wymaga zgody"));
        }));
        void Zasilanie(string pyt, string tak, string co, string arg) => Pytanie(pyt, tak, () => Puszczaj(co, tak, false, arg));

        void WybierzSkok() => Wybierz(Tr("Tunel przy otwieraniu"), U.Skok, Tunel.Nazwy.Select((n, i) => (Tr(n), (Action)(() => { U.Skok = i; Zapisz(); Rysuj(null, false); if (i == Tunel.Wylaczony) return; if (!Tunel.Karta()) { Powiedz(Tr("Ten komputer nie ma do tego dość mocnej karty graficznej")); return; } WybranyRuch("skok"); Skok(true, Kolo.Rysunek("u-start"), Srodek()); Tunel.Otworz(true); }))).ToList(), "r-0", "r-2", "zagiecie", "u-start");

        // ---------- menu prawego przycisku ----------
        internal void Menu(Kolo k, Point p)
        {
            if (k.H != IntPtr.Zero) { var h = k.H; var lo = new List<(string, Action)> { (Tr("Przejdź"), () => IdzDo(h)), (Tr("Na inny pulpit"), () => DokadOkno(h)), (Tr("Zamknij"), () => Win.Zamknij(new[] { h })) }; { var pr = Win.Program(h); var rz = Wszystko.FirstOrDefault(x => x.Program && !x.Argumenty() && JegoOkno(x, h, pr)); if (rz != null && MoznaDoZestawu(rz)) lo.Insert(2, (Tr("Dodaj do zestawu"), () => DodajDoZestawu(rz))); } if (naZywo.Contains(h)) { lo.Insert(1, (Tr("Wycisz"), () => Dzwiek1(h, true))); lo.Insert(2, (Tr("Włącz dźwięk"), () => Dzwiek1(h, false))); } var kto = Win.Program(h); Krag(p, Win.Tytul(h), lo, Wszystko.FirstOrDefault(x => x.Cel.Equals(kto, StringComparison.OrdinalIgnoreCase))?.Ikona, null); return; }
            if (ToPulpit(k.Miejsce)) { MenuPulpitu(int.Parse(k.Miejsce.Substring(2)), p); return; }
            if (k.R?.Id.StartsWith(KoszId, StringComparison.Ordinal) == true) { var x = kosz?.FirstOrDefault(q => KoszId + q.Plik.ToLowerInvariant() == k.R.Id); if (x != null) MenuKosza(x, p); return; }
            if (k.R?.Id.StartsWith(TloId, StringComparison.Ordinal) == true) { var x = wTle?.FirstOrDefault(q => q.Plik == k.R.Cel); if (x != null) MenuTla(x, p); return; }
            if (JestNowy(k.R)) { MenuNowego(k.R, p); return; }
            SprawdzDziala(); var l = new List<(string, Action)>(); var r = k.R;
            if (r != null)
            {
                l.Add((Tr(Dziala(r) ? "Przejdź" : "Otwórz"), () => Otworz(r, k.Srodek)));
                if (w.Wybor != null && w.Kazdy) { var wez = w.Wybor; l.Insert(0, (Tr("Dodaj to"), () => wez(r))); }   // w trakcie wskazywania z dysku
                if (!U.WSkrotach(r) && !r.Id.StartsWith("sys:", StringComparison.Ordinal)) l.Add((Tr("Dodaj do ulubionych"), () => DoSkrotow(r)));
                if (JakiPlik(r) != Rodzaj.Nic) l.Add((Tr("Zobacz bez otwierania"), () => Zobacz(r)));
                if (Archiwum.Jest(r) && w.Wybor == null) l.Insert(1, (Tr("Rozpakuj"), () => RozpakujMenu(r)));
                if (r.Program && MozliwePulpity(r)) l.Add(MenuWyslania(r));
                if (r.Program && Dziala(r)) l.Add((Tr("Nowe okno"), () => { Otwieram(r); Puszczaj(r.Otworz, r.Nazwa, false); }));
                bool zFolderu = w.T == Typ.Folder && !Wszystko.Any(x => x.Id == r.Id);
                if (zFolderu) { l.Add((Tr("Połóż na środku"), () => NaPulpit(r))); if (w.Wybor != null) l.Add((Tr("Dodaj na planetę"), () => ZmienKrag(r))); }
                if (U.Wlasne.ContainsKey(r.Otworz)) { l.Add((Tr("Zmień nazwę"), () => Wpisz(Tr("Nazwa skrótu"), r.Nazwa, n => { r.Nazwa = U.Wlasne[r.Otworz] = n; Zapisz(); Rysuj(null, false); }))); l.Add((Tr("Usuń skrót"), () => UsunSkrot(r))); }
                if (U.WSkrotach(r) && !r.Id.StartsWith("sys:", StringComparison.Ordinal)) l.Add((Tr("Na księżyc"), () => DoSkrotow(r)));
                if (w.T == Typ.Miejsce && Uklad.Kolko(w.Id)) { var tu = w.Id; l.Add((Tr("Zdejmij z księżyca"), () => { U.ZKolka(r, tu); Zapisz(); Rysuj(null, false); })); }
                if (w.T == Typ.Miejsce && w.Id == "skroty" && U.Skroty.Contains(r.Id)) l.Add((Tr("Usuń z Moich skrótów"), () => { U.Skroty.Remove(r.Id); Zapisz(); Rysuj(null, false); }));
                if (k.Srodkowe && w.T == Typ.Srodek) l.Add(k.Stoi ? (Tr("Odepnij"), (Action)(() => { U.Stoi.Remove(r.Id); Zapisz(); Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" może się znowu przestawiać")); }))
                    : (Tr("Przypnij tutaj"), () => { int i = naSrodku.FindIndex(x => x.Id == r.Id); if (i < 0) return; U.Stoi[r.Id] = i; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" stoi teraz zawsze w tym miejscu")); }));
                if (!zFolderu) l.Add(U.Srodek(r) ? (Tr("Zdejmij ze środka"), (Action)(() => { U.Zdejmij(r); Zapisz(); Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" zeszło ze środka. Na komputerze zostaje bez zmian")); })) : (Tr("Połóż na środku"), () => NaPulpit(r)));
                if (!zFolderu && r.Program) { l.Add(ListwaMenu(r)); if (U.Listwa.Contains(r.Id) || Dziala(r)) l.Add(GrupaMenu(r, r.Cel)); }
                if (MoznaDoZestawu(r)) l.Add((Tr("Dodaj do zestawu"), () => DodajDoZestawu(r)));
                if (!zFolderu && !r.Id.StartsWith("sys:", StringComparison.Ordinal)) l.Add((Tr("Przełóż"), () => ZmienKrag(r)));
                if (r.Program && !zFolderu && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && !U.Wlasne.ContainsKey(r.Otworz)) { l.Add((Tr("Zmień nazwę"), () => Wpisz(Tr("Jak ma się nazywać?"), r.Nazwa.Split('\n')[0], n => PrzemianujProgram(r, n), 60))); if (U.Nazwane.ContainsKey(r.Id)) l.Add((Tr("Dawna nazwa"), () => PrzemianujProgram(r, null))); }
                if (U.Usuniete.Contains(r.Id)) l.Add((Tr("Wróć na listę"), () => Przywroc(r)));
                else if (!zFolderu && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && !U.Wlasne.ContainsKey(r.Otworz)) l.Add((Tr("Usuń z listy"), () => UsunZListy(r)));
                if (Odinstalowanie.ZeSklepu(r) is Odinstalowanie.Wpis sk) l.Add((Tr("Odinstaluj"), () => PytajOdinstaluj(r, sk)));
                if (DlaTarczy(r) is Chroniony ch) l.Add((Tr("Dostęp do sieci"), () => DostepDoSieci(ch)));
                if (r.Program && !r.Otworz.StartsWith("ms-", StringComparison.Ordinal)) l.Add((Tr("Jako administrator"), () => Puszczaj(r.Cel != "" && !r.Cel.Contains("://") ? r.Cel : r.Otworz, r.Nazwa, true, r.Arg)));
                var plik = r.Program && r.Cel.Length > 2 && r.Cel[1] == ':' ? r.Cel : BazaProgramow.Nasza(r.Otworz) ? "" : r.Otworz; if (plik.Length > 3 && (plik[1] == ':' || plik.StartsWith(@"\\", StringComparison.Ordinal))) l.Add((Tr("Gdzie leży"), () => { string f = null; try { f = Path.GetDirectoryName(plik); } catch (ArgumentException) { } if (f != null) DoFolderu(f, plik); }));
                if (w.Wybor == null && r.Otworz.Length > 3 && (r.Otworz[1] == ':' || r.Otworz.StartsWith(@"\\", StringComparison.Ordinal))) {
                    // z własnej kopii skrótu nie da się nic kopiować ani wyrzucać: opcje dotyczą wtedy samego programu, a podstawy to tylko „Otwórz”
                    bool kopia = BazaProgramow.Nasza(r.Otworz); var pl = kopia && r.Cel.Length > 3 && r.Cel[1] == ':' ? r.Cel : r.Otworz; l.Add((Tr("Więcej opcji"), () => WiecejOpcji(new List<string> { pl }, Krotka(r.Nazwa).Split('\n')[0], kopia ? new List<(string, Action)> { l[0] } : MenuPlikow(new List<string> { pl }, r.Folder, p, l[0].Item2, null, r), r.Cel.Length > 3 && r.Cel[1] == ':' ? r.Cel : pl, r)));
                }
                if (r.Program && przestrzen != null)
                {
                    // także przed uruchomieniem: program od razu otworzy się tak, jak wybrano
                    var h = Dziala(r) ? OknaRzeczy(r)[0] : IntPtr.Zero; var pr = h != IntPtr.Zero ? Win.KluczOkna(h).ToLowerInvariant() : KluczPrzed(r); bool wo = h != IntPtr.Zero ? przestrzen.Zwykle(h) : U.Wolne.Contains(pr) || przestrzen.CzekaRaz(pr);
                    if (pr != "") l.Add((Tr(wo ? "W oprawie Orbit" : "Zwykłe okno"), () =>
                    {
                        void Zrob(bool zwykle, bool raz) { if (h != IntPtr.Zero) { ZwykleOkno(h, zwykle, raz); return; } przestrzen.RazNastepne(pr, zwykle && raz); if (!raz) ZapamietajZwykle(pr, zwykle); Dzwiek.Graj("odlozenie"); Powiedz(Krotka(r.Nazwa) + Tr(!zwykle ? ": będzie się otwierać w oprawie Orbit" : raz ? ": następnym razem otworzy się w zwykłym oknie Windows" : ": będzie się otwierać w zwykłym oknie Windows")); }
                        if (wo) Zrob(false, false); else WyborZwyklego(() => Zrob(true, true), () => Zrob(true, false));
                    }));
                }
                if (Dziala(r)) l.Add((Tr("Zamknij"), () => { if (OknaRzeczy(r) is List<IntPtr> ok) Win.Zamknij(ok); Powiedz(Tr("Zamykam: ") + r.Nazwa); }));
                if (!r.Program && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && r.Otworz.Length > 3) l.Add((Tr("Do kosza"), () => WyrzucPliki(new List<string> { r.Otworz })));
                if (r.Id == "sys:kosz" && koszPelny) l.Add((Tr("Opróżnij kosz"), OproznijKosz));
                if (w.Wybor == null) l = MenuNaDysku(r, l, plik, zFolderu, p); Krag(p, Krotka(r.Nazwa).Split('\n')[0] + (r.Siec ? "\n" + Tr("leży na innym komputerze") : ""), l, r.Ikona, PlikRzeczy(r)); return;
            }
            string m = k.Miejsce; if (m == null) return; bool glowny = w.T == Typ.Srodek;
            l.Add((Tr("Otwórz"), () => OtworzMiejsce(m, k.Srodek))); if (m != "programy" && m != "dyski") l.Add((Tr("Dodaj"), () => DodajDo(m))); { var inne = (glowny ? U.Kregi(Wszystko) : U.KolejKolek).Where(x => x != m).ToList(); if (inne.Count > 0) l.Add((Tr("Zamień miejsce"), () => Krag(Srodek(), Tr("Z czym zamienić?"), inne.Select(x => (U.Nazwa(x), (Action)(() => { U.Zamien(Wszystko, m, x, glowny); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); }))).ToList()))); } l.Add((Tr("Zmień nazwę"), () => Wpisz(Tr(Uklad.Kolko(m) ? "Nazwa księżyca" : "Nazwa planety"), U.Nazwa(m), n => { U.Nazwy[m] = n; Zapisz(); Rysuj(null, false); })));
            l.Add((Tr(Uklad.Kolko(m) ? "Wygląd księżyca" : "Wygląd planety"), () => ZmienWygladMiejsca(m)));
            if (Uklad.Kolko(m)) l.Add(U.NaGlownym.Contains(m) ? (Tr("Zdejmij z głównego"), (Action)(() => { U.NaGlownym.Remove(m); Zapisz(); Rysuj(null, false); Zrobione(U.Nazwa(m), Tr(" zostaje w Moich skrótach")); })) : (Tr("Na główny ekran"), () => { U.NaGlownym.Add(m); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Zrobione(U.Nazwa(m), Tr(" krąży teraz na głównym ekranie")); }));
            if (Uklad.Kolko(m)) { l.Add((Tr("Usuń księżyc"), () => Pytanie(Tr("Usunąć księżyc ") + U.Nazwa(m) + Tr("? To, co w nim jest, zostanie w Moich skrótach."), Tr("Usuń księżyc"), () => { U.UsunKolko(m, Wszystko); Zapisz(); Rysuj(null, false); }))); l.Add((Tr("Nowy księżyc"), () => NoweKolko(null))); Krag(p, U.Nazwa(m), l, ObrazMiejsca(m), null); return; }
            if (m.StartsWith("w:", StringComparison.Ordinal)) l.Add((Tr("Usuń planetę"), () => Pytanie(Tr("Usunąć planetę ") + U.Nazwa(m) + Tr("? Programy i pliki zostają, wrócą na swoje miejsca."), Tr("Usuń planetę"), () => { U.UsunKrag(m); Zapisz(); Rysuj(null, false); })));
            else if (m != "programy" && m != "komputer") l.Add((Tr("Ukryj"), () => { U.Ukryte.Add(m); Zapisz(); Rysuj(null, false); Zrobione(Tr("Ukryta planeta wróci z Ustawień.")); }));
            l.Add((Tr("Nowa planeta"), NowyKrag)); Krag(p, U.Nazwa(m), l, ObrazMiejsca(m), null);
        }
        void ZmienKrag(Rzecz r, string nowy = null) { var zn = Znana(r); var tu = zn == null || U.Usuniete.Contains(zn.Id) ? null : U.Miejsce(zn); var kr = U.Kregi(Wszystko); if (nowy != null) kr = kr.Union(new[] { "muzyka", "gry", "kino", "praca", "rozmowy", "internet", "komputer" }.Where(m => !U.Ukryte.Contains(m))).ToList(); var l = kr.Where(m => m != "programy" && m != "dyski" && m != tu).Select(m => (U.Nazwa(m), (Action)(() => Przenies(r, m)))).ToList(); if (nowy != null) l.Add((Tr("Zostaw w Programach"), () => { })); l.Add((Tr("Nowa planeta"), () => Wpisz(Tr("Nazwa planety"), "", n => Przenies(r, U.Nowy(n))))); Krag(Srodek(), nowy ?? JuzJest(Tr("Gdzie ma mieszkać?"), U.Kregi(Wszystko).Where(m => m == tu).Select(U.Nazwa)), l); }
        // sam napis w Orbicie; skrót i pliki zostają. null = nazwa, jaką program miał przedtem
        static void Nazwij(Rzecz r, string n) { if (r.Automat == null) r.Automat = r.Nazwa; r.Nazwa = n; }
        void PrzemianujProgram(Rzecz r, string n)
        {
            foreach (var x in Wszystko.Where(q => q.Id == r.Id).Concat(new[] { r }).Distinct().ToList()) if (n == null || n == (x.Automat ?? x.Nazwa)) { if (x.Automat != null) x.Nazwa = x.Automat; x.Automat = null; U.Nazwane.Remove(r.Id); } else { Nazwij(x, n); U.Nazwane[r.Id] = n; }
            Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); dolny.Buduj(); Zrobione(Krotka(r.Nazwa), Tr(" to teraz jego nazwa w Orbicie. Pliki zostały bez zmian"));
        }
        void Przywroc(Rzecz r) { U.Usuniete.Remove(r.Id); Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" jest teraz tutaj: ") + U.Nazwa(U.Miejsce(r))); }
        internal void Przenies(Rzecz r, string m, bool samFolder = false) { if (!samFolder && PytajOFolder(r, m)) return; r = Skrot(r); if (r == null) return; U.Usuniete.Remove(r.Id); if (m == "skroty") { if (!U.WSkrotach(r)) U.Skroty.Add(r.Id); } else if (Uklad.Kolko(m)) U.DoKolka(r, m); else U.Miejsca[r.Id] = m; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" jest teraz tutaj: ") + U.Nazwa(m)); }
        List<Rzecz> naSrodku = new List<Rzecz>();   // to, co teraz widać w środku, w kolejności miejsc
        // przypięte przestawia tylko ten, kto weźmie właśnie je; upuszczenie czegoś na przypięte nic nie rusza
        void ZamienSrodek(Rzecz a, Rzecz b)
        {
            if (U.Stoi.ContainsKey(b.Id) && !U.Stoi.ContainsKey(a.Id)) { Rysuj(null, false); Powiedz(Krotka(b.Nazwa) + Tr(" jest przypięte i zostaje na swoim miejscu")); return; }
            U.ZamienWidoczne(naSrodku, a, b); obrotSrodka = 0; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false);
        }
        internal void NaPulpit(Rzecz r) { if (U.Srodek(r)) { Powiedz(Krotka(r.Nazwa) + Tr(" już leży na środku")); return; } r = Skrot(r); if (r == null) return; U.Usuniete.Remove(r.Id); U.Poloz(r); obrotSrodka = 0; Dzwiek.Graj("odlozenie"); Zapisz(); if (w.T == Typ.Srodek) Rysuj(null, false); Zrobione(Krotka(r.Nazwa), Tr(" leży teraz na środku")); }
        // rzecz leży już na innym księżycu: pytamy, czy ma tam zostać (właściciel 2026-12-25). „Wróć” niczego nie zmienia, także nie zakłada nowego księżyca
        internal void NaKsiezyc(Rzecz r, string nazwa, Func<string> dokad)
        {
            var sa = U.KolejKolek.Where(m => U.Lezy(r, m)).ToList(); if (sa.Count == 0 || sa.Any(m => U.Nazwa(m) == nazwa)) { Przenies(r, dokad()); return; } Rysuj(null, false);
            void Zdejmij(IEnumerable<string> z) { foreach (var m in z) U.Kolka[m].Remove(r.Id); }
            var l = new List<(string, Action)> { (Tr("Zostaw też tam"), () => Przenies(r, dokad())), (Tr("Tylko na: ") + nazwa, () => { Zdejmij(sa); Przenies(r, dokad()); }) }; var rys = new List<string> { "o-ksiezyc+", "o-ksiezyc" };
            if (sa.Count > 1 && w.T == Typ.Miejsce && sa.Contains(w.Id)) { var tu = w.Id; l.Add((Tr("Zdejmij z: ") + U.Nazwa(tu), () => { Zdejmij(new[] { tu }); Przenies(r, dokad()); })); rys.Add("o-ksiezyc-"); }
            Krag(Srodek(), Tr("Zostawić też tam?") + "\n" + string.Join(", ", sa.Select(U.Nazwa)), l, true, rys.ToArray());
        }
        // kółko w „Moich skrótach”: użytkownik nadaje nazwę i od razu wybiera, co ma w nim być
        // gotowe nazwy, które mają swój obrazek (właściciel 2026-12-28: „mamy już gotowe księżyce z obrazkami”); własna nazwa zostaje obok
        static readonly string[] Gotowe = { "Muzyka", "Gry", "Kino", "Zdjęcia", "Wideo", "Książki", "Praca", "Nauka", "Rozmowy", "Internet", "Rodzina", "Dom", "Kuchnia", "Ogród", "Zwierzęta", "Zdrowie", "Sport", "Podróże", "Samochód", "Zakupy", "Finanse", "Pogoda", "Grafika", "Programowanie", "Narzędzia", "Bezpieczeństwo" };
        void WybierzNazwe(string tytul, string wlasna, IEnumerable<string> sa, Action<string> a)
        {
            var maja = new HashSet<string>(sa.Select(U.Nazwa), StringComparer.CurrentCultureIgnoreCase); var l = Gotowe.Select(x => Tr(x)).Where(x => !maja.Contains(x)).ToList(); Dzwiek.Graj("menu"); Nakladka(); const double d = 112, kx = 138, ky = 134; int kol = 9, rz = (l.Count + 1 + kol - 1) / kol; double W = kol * kx + 90, H = 104 + rz * ky + 24; var kap = Kapsula(new Size(W, H), true); var c = new Canvas(); kap.Children.Add(c);
            var t = NapisOkna(tytul, 32, true, Kolo.Mieta, 0); Canvas.SetLeft(t, 52); Canvas.SetTop(t, 22); c.Children.Add(t); var z = ZamknijOkno(); Canvas.SetRight(z, 36); Canvas.SetTop(z, 24); c.Children.Add(z); c.Width = W; c.Height = H; for (int i = 0; i <= l.Count; i++) { bool moja = i == l.Count; var n = moja ? Tr("Własna nazwa") : l[i]; var k = new Kolo(d, Kolo.TloMenu, moja ? Kolo.Mieta : Kolo.Linia).Tresc(moja ? Kolo.Rysunek("o-olowek") : Kolo.Rysunek(Rysunki.DlaNazwy(n) ?? ""), n, d * 0.5, 13, d * 0.86); k.Click += (s, e) => { ZamknijNakladke(); if (moja) Wpisz(wlasna, "", a); else a(n); }; k.Postaw(c, new Point(45 + kx * (i % kol + 0.5), 104 + ky * (i / kol + 0.5) - 6)); if (i == 0) k.Focus(); }
            NaSrodek(kap, W, H);
        }
        void NoweKolko(Rzecz r) => WybierzNazwe(Tr("Jaki księżyc?"), Tr("Nazwa księżyca"), U.KolejKolek, n => { if (r != null) { NaKsiezyc(r, n, () => U.NoweKolko(n)); return; } var m = U.NoweKolko(n); Zapisz(); DodajDo(m); Zrobione(Tr("Księżyc gotowy. Kliknij, co ma na nim być.")); });
        // dokąd w „Moich skrótach”: najpierw kółko pasujące do rodzaju rzeczy (gra -> Gry, program do muzyki -> Muzyka; gdy go jeszcze nie ma, powstaje od razu), potem pozostałe
        internal List<(string, Action)> KolkaDla(Rzecz r)
        {
            var l = new List<(string, Action)>(); var dom = U.Miejsce(r); var rodzaj = dom == "" || dom == "pliki" || dom == "skroty" || dom == "programy" ? null : U.Nazwa(dom); var pas = rodzaj == null ? null : U.KolejKolek.FirstOrDefault(m => string.Equals(U.Nazwa(m), rodzaj, StringComparison.CurrentCultureIgnoreCase));
            if (rodzaj != null && pas == null) l.Add((Tr("Pasuje: ") + rodzaj, () => NaKsiezyc(r, rodzaj, () => U.NoweKolko(rodzaj)))); else if (pas != null && !U.Lezy(r, pas)) l.Add((Tr("Pasuje: ") + rodzaj, () => NaKsiezyc(r, U.Nazwa(pas), () => pas)));
            l.AddRange(U.KolejKolek.Where(m => m != pas && !U.Lezy(r, m)).Select(m => (U.Nazwa(m), (Action)(() => NaKsiezyc(r, U.Nazwa(m), () => m))))); if (!U.WSkrotach(r)) l.Add((Tr("Bez księżyca"), () => Przenies(r, "skroty")));
            // gotowe propozycje, żeby było z czego wybrać, zanim powstaną własne kółka
            foreach (var n in new[] { "muzyka", "gry", "kino", "praca", "rozmowy", "internet" }.Select(U.Nazwa).Where(n => !string.Equals(n, rodzaj, StringComparison.CurrentCultureIgnoreCase) && !U.KolejKolek.Any(m => string.Equals(U.Nazwa(m), n, StringComparison.CurrentCultureIgnoreCase)))) if (l.Count < 8) l.Add((n, () => NaKsiezyc(r, n, () => U.NoweKolko(n))));
            l.Add((Tr("Nowy księżyc"), () => NoweKolko(r))); if (!r.Id.StartsWith("sys:", StringComparison.Ordinal)) l.Add((Tr("Dodaj na planetę"), () => ZmienKrag(r)));
            if (U.WSkrotach(r) && !U.Wlasne.ContainsKey(r.Otworz)) l.Add((Tr("Wyjmij z ulubionych"), () => ZUlubionych(r))); return l;
        }
        // miejsca, w których rzecz już leży, znikają z wyboru - mówi o nich napis w środku
        static string JuzJest(string pytanie, IEnumerable<string> gdzie) { var g = string.Join(", ", gdzie); return g == "" ? pytanie : pytanie + "\n" + Tr("Już jest: ") + g; }
        void DoSkrotow(Rzecz r) => Krag(Srodek(), JuzJest(Tr("Na który księżyc?"), U.KolejKolek.Where(m => U.Lezy(r, m)).Select(U.Nazwa)), KolkaDla(r));
        // gwiazdka przy kole, nad którym jest mysz: jedno kliknięcie i rzecz trafia do „Moich skrótów”
        Kolo gwiazdka;
        // na dole kuli, bo góra jest zajęta: z lewej monitorek z numerem pulpitu, z prawej licznik (właściciel 2026-12-29)
        void PokazGwiazdke(Kolo k)
        {
            SchowajGwiazdke(); if (uklada || ciagniete != null || k.R.Id.StartsWith("sys:", StringComparison.Ordinal) || w.Wybor != null || w.T == Typ.Dodaj) return; bool jest = U.WSkrotach(k.R); double d = Math.Max(30, Math.Min(42, k.D * 0.26)); var g = gwiazdka = new Kolo(d, Kolo.TloProgram, jest ? Kolo.Mieta : Kolo.Linia); Panel.SetZIndex(g, 40);
            g.Sama(PanelWindows.Obraz(PanelWindows.Gwiazda, jest ? Ziel : Zol), Tr(jest ? "Na księżyc" : "Dodaj do ulubionych"), d * 0.6); g.ToolTip = Listwa.Dymek(Tr(jest ? "Na księżyc" : "Dodaj do ulubionych")); var r = k.R; g.Click += (s, e) => DoSkrotow(r); g.MouseLeave += (s, e) => { if (!k.IsMouseOver) SchowajGwiazdke(); }; g.Postaw(pole, new Point(k.Srodek.X, Math.Min(pole.ActualHeight - d / 2 - 1, k.Srodek.Y + k.D * 0.5)));
        }
        void SchowajGwiazdke() { if (gwiazdka == null) return; pole.Children.Remove(gwiazdka); gwiazdka = null; }
        // kółko nazwane jak znane miejsce (Gry, Muzyka…) dostaje jego obrazek, inne - pierwszą literę
        // własna planeta i kółko dostają obrazek po nazwie
        ImageSource ObrazMiejsca(string m) { var r = Rysunki.Dane.ContainsKey(m) ? m : Rysunki.DlaNazwy(U.Nazwa(m)); return r == null ? null : Kolo.Rysunek(r); }
        void NowyKrag() => WybierzNazwe(Tr("Jaka planeta?"), Tr("Nazwa planety"), U.Kregi(Wszystko).Concat(U.Ukryte), n => { var id = U.Nowy(n); Zapisz(); DoSrodka(); DodajDo(id); Zrobione(Tr("Nowa planeta gotowa. Kliknij, co ma na niej zamieszkać.")); });
        void Zapisz() { if (!U.Zapisz()) Powiedz(Tr("Nie zapisano układu – sprawdź miejsce na dysku.")); ZmienioneUstawienie(); Lustro(); }
        FrameworkElement Ekran => (FrameworkElement)nakladka.Parent;   // sama nakładka, dopóki ukryta, nie ma wymiarów
        Point Srodek() => new Point(Ekran.ActualWidth / 2, Ekran.ActualHeight / 2);

        // ---------- nakładka: menu, pytania, wpisywanie ----------
        // zasłona rozjaśnia się tylko wtedy, gdy jej nie było; przejście z menu do menu i z kalendarza do alarmu nie odsłania tego, co pod spodem (właściciel 2026-12-25)
        int nakladkaZeszla = Environment.TickCount - 60000, nakladkaOd; bool naTle;
        void Nakladka() { DokonczPowrot(); nakladkaOd = Environment.TickCount; naTle = false; pole.BeginAnimation(OpacityProperty, null); ZdejmijKarte(); bool byla = nakladka.Visibility == Visibility.Visible || unchecked(Environment.TickCount - nakladkaZeszla) < 150; KoniecPodgladu(); pokaz.Children.Clear(); pokazPrzyciski.Children.Clear(); if (nakladka.Visibility != Visibility.Visible) przedNakladka = Keyboard.FocusedElement; nakladka.Children.Clear(); swiatla.RemoveAll(s => s.Gdzie == nakladka); nakladka.Visibility = Visibility.Visible; if (byla) nakladka.BeginAnimation(OpacityProperty, null); else nakladka.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))); UstawMiniatury(); }
        void ZamknijNakladke() { if (nakladka.Visibility != Visibility.Visible) return; KoniecPodgladu(); PowrotElipsy(); nakladkaZeszla = Environment.TickCount; nakladka.Visibility = Visibility.Collapsed; pole.BeginAnimation(OpacityProperty, null); cofnijOkno = null; nakladka.Children.Clear(); swiatla.RemoveAll(s => s.Gdzie == nakladka); ZdejmijKarte(); UstawMiniatury(); przedNakladka?.Focus(); przedNakladka = null; PokazRade(); var po = poZamknieciu; poZamknieciu = null; po?.Invoke(); }
        void Krag(Point p, string tytul, List<(string t, Action a)> l, bool dzwiek = true, params string[] rysunki) => Krag(p, tytul, l, null, null, dzwiek, rysunki);
        // z ikoną: menu jednej rzeczy, plik = czego podgląd pokazać. Drugi wiersz nazwy ma tylko rzecz z innego komputera. W środku stoi ona sama i najczęstsza czynność (pierwsza z listy) jako główna kula, dookoła reszta (makieta właściciela 2026-12-28, wersja 2: środek był wielką pustą kulą)
        void Krag(Point p, string tytul, List<(string t, Action a)> l, ImageSource ikona, string plik, bool dzwiek = true, params string[] rysunki)
        {
            bool podglad = JakiPodglad(plik) != Co.Nic; srodekListy = null; wybranyListy = null; if (rysunki.Length == 0) rysunki = Obrazki(l); if (dzwiek) Dzwiek.Graj("menu"); Nakladka(); bool glowna = ikona != null && l.Count > 1; int n = l.Count - (glowna ? 1 : 0); double W = Ekran.ActualWidth, H = Ekran.ActualHeight, d = Math.Max(92, Math.Min(124, Math.Min(W, H) * 0.125)) * (rysunki.Length > 0 ? 1.25 : 1), r = Math.Max(glowna ? d * 1.6 : d * 1.12, n * (d + 12) / (2 * Math.PI)); double z = Math.Min(1, (Math.Min(W, H) / 2 - 8) / (r + d / 2)); d *= z; r *= z; double o = r + d / 2 + 8;
            p = new Point(Math.Max(o, Math.Min(W - o, p.X)), Math.Max(o, Math.Min(H - o, p.Y))); double s = Math.Max(60, 2 * (r - d / 2) - 14); var dy = Dysk(p, s, tytul, glowna ? Math.Max(13, s * 0.08) : Math.Max(12, Math.Min(Math.Max(20, s * (rysunki.Length == 0 ? 0.095 : 0.064)), s * 0.13)));
            if (s > 90)
            {
                var na = (TextBlock)dy.Child; dy.Child = null; double pw = Math.Max(12, Math.Min(16, s * 0.046)); var wr = new List<Czynnosc> { new Czynnosc { T = Tr("Wróć"), A = ZamknijNakladke, Mieta = true } };   // wyjście z menu widoczne - nie trzeba wiedzieć, że wystarczy kliknąć obok
                if (glowna) { int nl = tytul.IndexOf('\n'); if (nl > 0) na.Text = tytul.Substring(0, nl); var g = new Grid(); na.TextWrapping = TextWrapping.NoWrap; na.MaxWidth = double.PositiveInfinity; g.Children.Add(new Przewijany(na, s * 0.66) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, s * (podglad || nl > 0 ? 0.075 : 0.12), 0, 0) }); if (nl > 0) { var pod = Kolo.T(tytul.Substring(nl + 1), Math.Max(12, s * 0.045), FontWeights.Normal); pod.VerticalAlignment = VerticalAlignment.Top; pod.Margin = new Thickness(0, s * 0.18, 0, 0); g.Children.Add(pod); } dy.Child = g; Luki(nakladka, p, s * 0.48 - GrubLuku(pw) - 2, GrubLuku(pw), pw, wr); }
                else { var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = s * 0.84 }; if (s > 230 && rysunki.Length == l.Count) { srodekListy = new Image { Width = s * 0.42, Height = s * 0.42, Margin = new Thickness(0, 0, 0, s * 0.02) }; RenderOptions.SetBitmapScalingMode(srodekListy, BitmapScalingMode.HighQuality); sp.Children.Add(srodekListy); } if (s < 230) na.FontSize = Math.Max(12, na.FontSize * 0.78); sp.Children.Add(new Przewijany(na, s * 0.8, s * (s < 230 ? 0.42 : 0.5))); ZLukami(nakladka, p, sp, s, pw, wr); dy.Child = sp; }
            }
            for (int i = 0; i < l.Count; i++)
            {
                var x = l[i]; bool ta = glowna && i == 0; double a = glowna ? 2 * Math.PI * (i - 0.5) / n - Math.PI / 2 : 2 * Math.PI * i / n - Math.PI / 2, sr = ta ? s * (podglad ? 0.6 : 0.45) : d; var k = new Kolo(sr, Kolo.TloMenu, ta ? Kolo.Mieta : Kolo.Linia) { WSieci = ta && tytul.IndexOf('\n') > 0 };
                if (ta) k.Tresc(ikona, x.t, sr * 0.48, Math.Max(12, sr * 0.125), sr * 0.8); else if (rysunki.Length == l.Count) k.Tresc(string.IsNullOrEmpty(rysunki[i]) ? null : Kolo.Rysunek(rysunki[i]), x.t, d * (n > 8 ? 0.48 : 0.55), Math.Max(12, d * 0.105), d * 0.8); else k.Sam(x.t, Math.Max(12, d * 0.135));
                k.Click += (q, e) => { ZamknijNakladke(); x.a(); }; k.Postaw(nakladka, ta ? new Point(p.X, p.Y + s * 0.01) : new Point(p.X + r * Math.Cos(a), p.Y + r * Math.Sin(a))); if (!ta) k.Wplyn(p, false, i * 12);
                if (srodekListy != null) WskazywanyWSrodku(k, rysunki[i]); if (ta && podglad) PodgladDoMenu(k, plik, x.t); if (i == 0) k.Focus();
            }
        }
        // wybór jednego z kilku: to, co jest teraz, ma ptaszek, obwódkę i nazwę w środku (właściciel 2026-12-24: „gra, ale nie pokazuje, co gra” - zielona była zawsze pierwsza kula)
        static readonly string[] WielkosciKursora = { "mały", "średni", "duży" };
        void WybierzWielkoscKursora()
        {
            if (U.Kursor == 0 && U.KursorWindows == 0) { Powiedz(Tr("Najpierw wybierz kursor Orbita. Wielkość zwykłego ustawia się w Windows")); return; }
            Wybierz(Tr("Wielkość kursora"), KursorOrbita.Wielkosc, WielkosciKursora.Select((n, i) => (Tr(n), (Action)(() => { U.KursorWielkosc = i; Zapisz(); KursorOrbita.UstawWielkosc(i); Dzwiek.Graj("odlozenie"); Rysuj(null, false); }))).ToList(), "p-mysz", "p-mysz", "p-mysz");
            int j = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { k.Tresc(Kolo.Rysunek("k-" + (U.Kursor > 0 ? U.Kursor : U.KursorWindows)), Tr(WielkosciKursora[j]), k.D * new[] { 0.28, 0.38, 0.55 }[j], Math.Max(12, k.D * 0.105), k.D * 0.8); j++; }
        }
        void Wybierz(string tytul, int teraz, List<(string t, Action a)> l, params string[] rysunki) => WybierzTu(Srodek(), tytul, teraz, l, rysunki);
        void WybierzTu(Point p, string tytul, int teraz, List<(string t, Action a)> l, params string[] rysunki)
        {
            bool jest = teraz >= 0 && teraz < l.Count; Krag(p, jest ? tytul + "\n" + Tr("Teraz: ") + l[teraz].t : tytul, l, true, rysunki); if (!jest) return; WybranyWSrodku(rysunki.Length == l.Count ? rysunki[teraz] : null);
            var k = nakladka.Children.OfType<Kolo>().ElementAt(teraz); k.Focus(); k.BorderBrush = Kolo.Mieta; k.Tag = 4.0; double b = Math.Max(24, k.D * 0.2), kat = Math.PI / 4; var pt = Ptaszek(b);
            Canvas.SetLeft(pt, k.Srodek.X + k.D / 2 * Math.Cos(kat) - b / 2); Canvas.SetTop(pt, k.Srodek.Y - k.D / 2 * Math.Sin(kat) - b / 2); Panel.SetZIndex(pt, 5); nakladka.Children.Add(pt); pt.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)) { BeginTime = TimeSpan.FromMilliseconds(300) });
        }
        Border Dysk(Point p, double s, string t, double pismo) { var n = Kolo.T(t, pismo); n.VerticalAlignment = VerticalAlignment.Center; n.MaxWidth = s * 0.8; n.MaxHeight = s * 0.8; var b = new Border { Width = s, Height = s, CornerRadius = new CornerRadius(s / 2), Background = Brushes.Transparent, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Child = n }; ZywaKula(nakladka, p, s); Canvas.SetLeft(b, p.X - s / 2); Canvas.SetTop(b, p.Y - s / 2); nakladka.Children.Add(b); return b; }
        // tekst na środku i w całości wewnątrz kuli: pole wpisane w koło (0,76 x 0,62 średnicy), dłuższy sam się przewija (właściciel 2026-12-29)
        TextBlock Pytanie(string t, string tak, Action a, bool tylkoOk = false, double naj = 400, double pismo = 0.055, string nie = null)
        {
            Dzwiek.Graj("menu"); Nakladka(); var c = Srodek(); double s = Math.Min(naj, Math.Min(Ekran.ActualWidth, Ekran.ActualHeight) * 0.6), d = Math.Min(400, s) * 0.36; var pyt = Dysk(c, s, t, Math.Max(naj > 400 ? 13 : 15, s * pismo)); var pyn = (TextBlock)pyt.Child; pyt.Child = null; pyn.TextAlignment = TextAlignment.Center; pyt.Child = new Przewijany(pyn, s * 0.76, s * 0.62); double dx = Math.Min(s / 2 + d * 0.28, Ekran.ActualWidth / 2 - d / 2 - 6);
            var n = new Kolo(d, Kolo.TloMenu, Kolo.Linia).Sam(nie ?? Tr("Nie"), d * 0.13); var y = new Kolo(d, Kolo.Mieta, Kolo.Mieta).Sam(tak, d * 0.13); ((TextBlock)y.Content).Foreground = Kolo.Ciemny; n.Click += (q, e) => ZamknijNakladke(); y.Click += (q, e) => { ZamknijNakladke(); a(); };
            if (!tylkoOk) n.Postaw(nakladka, new Point(c.X - dx, c.Y + s * 0.38)); y.Postaw(nakladka, new Point(c.X + dx, c.Y + s * 0.38)); if (!tylkoOk) n.Wplyn(c, false, 0); y.Wplyn(c, false, 40); (tylkoOk ? y : n).Focus(); return pyn;
        }
        void Wpisz(string t, string bylo, Action<string> a, int naj = 24, int zaznacz = -1)
        {
            Dzwiek.Graj("menu"); Nakladka(); var c = Srodek(); double s = Math.Min(400, Math.Min(Ekran.ActualWidth, Ekran.ActualHeight) * 0.6); var d = Dysk(c, s, t, s * 0.06); var n = (TextBlock)d.Child; d.Child = null; n.VerticalAlignment = VerticalAlignment.Top; var x = new TextBox { Text = bylo, MaxLength = naj, FontSize = 21, FontFamily = Kolo.Czcionka, TextAlignment = TextAlignment.Center, Foreground = Kolo.Napis, CaretBrush = Kolo.Mieta, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(x, t);
            void Ok() { var v = x.Text.Trim(); if (v == "") { Powiedz(Tr("Wpisz nazwę.")); return; } ZamknijNakladke(); a(v); }
            x.PreviewKeyDown += (q, e) => { if (e.Key == Key.Enter) { e.Handled = true; Ok(); } }; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = s * 0.72 }; sp.Children.Add(n); sp.Children.Add(new Border { Height = 50, CornerRadius = new CornerRadius(25), Background = Kolo.TloPola, BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 12, 0, 12), Padding = new Thickness(14, 0, 14, 0), Child = x }); var b = Przycisk(Tr("Gotowe"), 16, Ok, true); b.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(b); d.Child = sp; x.Focus(); if (zaznacz < 0) x.SelectAll(); else x.Select(0, zaznacz);
        }
        // schowek bywa chwilę zajęty przez inny program - kilka prób bez zatrzymywania okna
        void Skopiuj(string t, int proba = 0) { try { Clipboard.SetDataObject(t, true); Powiedz(Tr("Skopiowane: ") + t); } catch (System.Runtime.InteropServices.ExternalException ex) { if (proba > 8) { Dziennik.Blad(ex, "schowek"); Powiedz(Tr("Nie udało się skopiować. Spróbuj jeszcze raz.")); return; } var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; z.Tick += (s, e) => { z.Stop(); Skopiuj(t, proba + 1); }; z.Start(); } }
        internal void Powiedz(string t) { powiedziane = t; powiedzianeO = Environment.TickCount; bool wKosmosie = polowa >= 0 && przestrzen?.Pracuje() == polowa; if (!wKosmosie) { listwa?.Powiedz(t); if (polowa >= 0) return; } dymekT.Text = t; dymek.Visibility = Visibility.Visible; dymekZ.Stop(); dymekZ.Start(); }

        // ---------- szukanie: niepasujące przygasa ----------
        void Przygas() { var q = szukaj.Text.Trim(); foreach (var k in pole.Children.OfType<Kolo>()) k.Przygas(q != "" && !(k.R != null ? Ma(k.R.Nazwa, q) : ToPulpit(k.Miejsce) ? true : k.Miejsce != null ? Ma(U.Nazwa(k.Miejsce), q) || Wszystko.Any(r => (k.Miejsce == "skroty" ? U.WSkrotach(r) : U.Lezy(r, k.Miejsce)) && Ma(r.Nazwa, q)) : true)); }
        static bool Ma(string t, string q) => System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(t, q, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
        internal void Szukaj()
        {
            Przygas(); var q = szukaj.Text.Trim(); wyniki.Children.Clear(); if (q == "") { wynikiR.Visibility = Visibility.Collapsed; return; }
            ZrobWyniki(q, wyniki, true, () => szukaj.Text = ""); wynikiR.Margin = new Thickness(Math.Max(10, Math.Min(pole.ActualWidth - 510, szukaj.TranslatePoint(new Point(-46, 0), pole).X)), 0, 0, 8); wynikiR.Visibility = Visibility.Visible;
        }
        // ta sama lista wyników na kręgach i nad listwą; spod programu do kręgów wraca tylko to, co się w nich ogląda (miejsce, folder, ustawienia w kręgach, wybór kółka)
        internal void ZrobWyniki(string q, StackPanel wyniki, bool naKregach, Action wybrane)
        {
            wyniki.Children.Clear();
            void Wykonaj(Action a, bool doKregow) { wybrane(); if (!naKregach && (doKregow || w.Wybor != null)) DoKregow(); a(); }
            bool pierwszy = true;   // przy najlepszym wyniku propozycja słowami, przy pozostałych sama gwiazdka
            void D(string t, string o, Action a, Rzecz r = null, bool doKregow = false, Rzecz menuR = null, string menuM = null)
            {
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var n = Kolo.T(t, 16); n.HorizontalAlignment = HorizontalAlignment.Left; var pn = new Przewijany(n); g.Children.Add(pn); if (r?.Siec == true) { pn.Margin = new Thickness(27, 0, 0, 0); var zs = Kolo.ZnakS(19); zs.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(zs); } var m = Kolo.T(o, 14, FontWeights.Normal, Kolo.Szary); m.Margin = new Thickness(12, 0, 0, 0); m.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(m, 1); g.Children.Add(m);
                if (r != null && (w.Wybor == null || !naKregach) && !r.Id.StartsWith("sys:", StringComparison.Ordinal))
                {
                    bool jest = U.WSkrotach(r); var op = Tr(jest ? "Na księżyc" : "Dodaj do ulubionych"); var gw = Przycisk("", 13, () => Wykonaj(() => DoSkrotow(r), true), false); gw.Click += (s, e) => e.Handled = true; var gz = new StackPanel { Orientation = Orientation.Horizontal }; gz.Children.Add(new Image { Source = PanelWindows.Obraz(PanelWindows.Gwiazda, jest ? Ziel : Zol), Width = 19, Height = 19 });
                    if (pierwszy && !jest) { var gt = Kolo.T(op, 13); gt.Margin = new Thickness(7, 0, 0, 0); gz.Children.Add(gt); } pierwszy = false; gw.Content = gz; gw.Height = 34; gw.Padding = new Thickness(10, 0, 10, 0); gw.Margin = new Thickness(12, 0, -8, 0); gw.ToolTip = Listwa.Dymek(op); System.Windows.Automation.AutomationProperties.SetName(gw, op);
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(gw, 2); g.Children.Add(gw);   // kliknięcie gwiazdki nie idzie dalej do wiersza - ten otworzyłby program
                }
                var b = Przycisk("", 16, () => Wykonaj(a, doKregow), false); b.Content = g; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Height = 46; b.BorderBrush = Brushes.Transparent; b.Background = Kolo.Wiersz; b.Margin = new Thickness(0, wyniki.Children.Count == 0 ? 0 : 4, 0, 0); wyniki.Children.Add(b);
                // prawy przycisk na znalezionej rzeczy: to samo menu co wszędzie - Stery, środek, księżyc, planeta (właściciel 2026-12-29)
                if ((r ?? menuR) != null || menuM != null) if (w.Wybor == null || !naKregach) b.MouseRightButtonUp += (s, e) => { e.Handled = true; Wykonaj(() => Menu(new Kolo(60, Kolo.TloMiejsce, Kolo.Linia) { R = r ?? menuR, Miejsce = menuM, Srodek = new Point(pole.ActualWidth / 2, pole.ActualHeight / 2) }, Srodek()), true); };
            }
            var li = Liczenie.Wynik(q); if (li != null) D("= " + li, Tr("kliknij, żeby skopiować"), () => Skopiuj(li.Replace(System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberGroupSeparator, "").Replace(" ", "")));
            foreach (var r in dyski.Where(r => ToDysk(r, q)).Take(5)) D(Tr("Dysk ") + r.Nazwa.Split('\n')[0], Tr("dysk"), () => Otworz(r, new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)), null, true, r);
            foreach (var m in U.Kregi(Wszystko).Concat(U.KolejKolek).Distinct().Where(m => Ma(U.Nazwa(m), q)).Take(2)) D(U.Nazwa(m), Tr(Uklad.Kolko(m) ? "księżyc" : "planeta"), () => OtworzMiejsce(m), null, true, null, m);
            var z = naKregach && w.T == Typ.Folder && w.Tresc != null ? w.Tresc.Concat(Wszystko.Where(r => !w.Tresc.Any(x => x.Id == r.Id))) : Wszystko;
            foreach (var r in z.Select(r => (r, o: Math.Max(Szukanie.Ocena(r, q), Szukanie.Ocena(Krotka(r.Nazwa), q)))).Where(x => x.o > 0).OrderByDescending(x => x.o).ThenByDescending(x => x.r.Ile).Select(x => x.r).Take(Math.Max(0, 6 - wyniki.Children.Count))) D(r.Nazwa.Split('\n')[0], r.Program ? U.Miejsce(r) == "" ? Tr("Programy") : U.Nazwa(U.Miejsce(r)) : Tr(r.Folder ? "folder" : "plik"), () => Otworz(r, new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)), r, r.Folder || r.Id.StartsWith("sys:", StringComparison.Ordinal) || PanelWindows.Skrot(r));
            if (q.Length > 2) foreach (var x in WszystkieUstawienia().Where(u => u.G != null && Ma(NazwaPunktu(u), q)).Take(3)) D(NazwaPunktu(x), Tr("ustawienie"), () => OtworzUstawienia(x.G, null), null, true);   // otwiera grupę, niczego nie zmienia
            // 📖 baza wiedzy: świat z nazwy, a słowo z ciekawostki otwiera ją od razu
            if (q.Length > 2 && U.Ciekawostki) { foreach (var s in Swiat.Kolej.Where(s => Ma(Tr(s), q)).Take(1)) D(Tr(s), Tr("baza wiedzy"), () => WiecejOSwiecie(s), null, true); if (q.Length > 3) foreach (var x in BazaWiedzy.Szukaj(t => Ma(t, q)).Take(Math.Max(0, Math.Min(3, 6 - wyniki.Children.Count)))) D(x.f.Tekst, Tr("ciekawostka"), () => WiecejOSwiecie(x.swiat, x.f.Klucz), null, true); }
            if (q.Length > 2) foreach (var x in PanelWindows.Tematy.Where(t => Ma(Tr(t.Nazwa), q)).Select(t => (Tr(t.Nazwa), (Action)(() => Wejdz(new Widok { T = Typ.Temat, Id = t.Nazwa, Tytul = Tr(t.Nazwa) }, null)), true)).Concat(PanelWindows.Tematy.SelectMany(t => t.Rzeczy).Where(r => Ma(NazwaRzeczy(r), q)).Select(r => (NazwaRzeczy(r), (Action)(() => Strona(r.Co)), false))).Take(Math.Max(0, 6 - wyniki.Children.Count))) D(x.Item1, Tr("ustawienia"), x.Item2, null, x.Item3);
            if (wyniki.Children.Count == 0) D(Tr("Szukaj w internecie: ") + q, "", () => Puszczaj("https://www.google.com/search?q=" + Uri.EscapeDataString(q), q, false));
        }

        // ---------- mysz i klawisze ----------
        void Obroc(int k, Point p)
        {
            if (ciagniete != null || w.T == Typ.Reka || w.T == Typ.Zarzadca || w.T == Typ.Zestawy || w.T == Typ.Zestaw || w.T == Typ.Statystyki || WLadowni) return; if (Alfabet) { spis?.Przesun(k * 3); return; }
            if (w.T == Typ.Srodek) { int n = U.Ruchome(Wszystko); if (n == 0 || (p - new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)).Length > srSrodka / 2 || pole.Children.OfType<Kolo>().Count(x => x.Srodkowe && !x.Stoi) >= n) return; obrotSrodka = ((obrotSrodka + k * 2) % n + n) % n; Dzwiek.Graj("wiecej", obrotSrodka / 2); Rysuj(null, true); return; }
            if (widacNagran > 0) { int z1 = wszystkichNagran; if (widacNagran >= z1) return; w.Obrot = ((w.Obrot + k * 2) % z1 + z1) % z1; Dzwiek.Graj("wiecej", w.Obrot / 2); Rysuj(null, false); return; } if (ObrocDuzy(k)) return; int l = Pasujace().Count; if (pole.Children.OfType<Kolo>().Count() >= l) return; w.Obrot = ((w.Obrot + k * 2) % l + l) % l; Dzwiek.Graj("wiecej", w.Obrot / 2); Rysuj(null, true);
        }
        Kolo ciagniete; Point chwyt; bool ruch;
        Efekt efekt;
        void Podlacz(Kolo k, Action klik)
        {
            OznaczKule(k);
            ToolTipService.SetInitialShowDelay(k, 700); if (k.H != IntPtr.Zero || ToPulpit(k.Miejsce)) { k.ToolTip = Listwa.Dymek((k.H != IntPtr.Zero ? Win.Tytul(k.H) : Pulpit.Nazwa(int.Parse(k.Miejsce.Substring(2)))) + "\n" + Tr(k.H != IntPtr.Zero ? "Kliknij, żeby przejść" : k.Miejsce == "p:" + Pulpit.Teraz ? "Jesteś tutaj. Kliknij, żeby zmienić nazwę albo usunąć" : "Kliknij, żeby tu przejść")); if (k.H != IntPtr.Zero) { if (w.T == Typ.Otwarte && MoznaWyslac(k.H)) { k.ToolTip = null; PanelPrzyOknie(k, k.H); } k.MouseEnter += (s, e) => PokazPrzyOknie(k); k.MouseLeave += (s, e) => { if (!przyOknie.Any(m => m.IsMouseOver)) SchowajPrzyOknie(null); }; } } else if (k.R?.Id.StartsWith(TloId, StringComparison.Ordinal) == true) k.ToolTip = Listwa.Dymek(k.R.Nazwa + "\n" + Tr("Kliknij: pokaż, menu, wyłącz")); else if (k.R != null && !k.R.Program && !k.R.Id.StartsWith("sys:", StringComparison.Ordinal) && DymekPliku.NaDysku(k.R.Otworz)) k.ToolTip = DymekPliku.Daj(k, k.R.Nazwa.Split('\n')[0], k.R.Otworz, (k.R.Siec ? Tr("leży na innym komputerze") + "\n" : "") + Tr("Kliknij, żeby otworzyć")); else if (k.R != null) { var m = U.Miejsce(k.R); k.ToolTip = Listwa.Dymek(k.R.Nazwa.Replace('\n', ' ') + (k.R.Program && m != "" && w.Id != m ? "\n" + U.Nazwa(m) : "") + (k.R.Siec ? "\n" + Tr("leży na innym komputerze") : "") + "\n" + Tr("Kliknij, żeby otworzyć")); } else if (k.Miejsce != null) { var o = U.Nazwa(k.Miejsce) + (k.Miejsce == "dyski" ? "" : ": " + Wszystko.Count(r => k.Miejsce == "skroty" ? U.WSkrotach(r) : U.Lezy(r, k.Miejsce))) + "\n" + Tr("Kliknij, żeby otworzyć"); var sw = SwiatMiejsca(k.Miejsce); if (sw != null && Swiat.O.ContainsKey(sw)) DymekSwiata.Podepnij(this, k, sw, o); else k.ToolTip = sw == null ? Listwa.Dymek(o) : Ciekawostki.Dymek(k, sw, o); }
            k.Click += (s, e) => { if (uklada && (k.R != null || k.Miejsce != null)) KlikUkladania(k); else klik(); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; if (k.R != null || k.Miejsce != null || k.H != IntPtr.Zero) Menu(k, e.GetPosition(Ekran)); };
            if (k.Miejsce != null && !ToPulpit(k.Miejsce)) k.MouseEnter += (s, e) => { if (Rusza("efekt") && ciagniete == null) (efekt = efekt ?? new Efekt(pole)).Wejdz(k, U.Efekt); };
            if (k.R != null) { k.MouseEnter += (s, e) => { PokazGwiazdke(k); PokazOko(k); }; k.MouseLeave += (s, e) => { if (gwiazdka != null && !gwiazdka.IsMouseOver) SchowajGwiazdke(); if (oko != null && !oko.IsMouseOver) SchowajOko(); }; }
            k.PreviewMouseLeftButtonDown += (s, e) => { if (w.T == Typ.WTle || w.T == Typ.Kosz || k.Klucz?.StartsWith(ZnakZ, StringComparison.Ordinal) == true || k.R == null && k.Miejsce == null && k.H == IntPtr.Zero || ToPulpit(k.Miejsce)) return; ciagniete = k; chwyt = e.GetPosition(pole); ruch = false; };
        }
        void Ciagnij(MouseEventArgs e)
        {
            if (ciagniete == null) return; if (e.LeftButton != MouseButtonState.Pressed) { Porzuc(); return; }
            var d = e.GetPosition(pole) - chwyt; if (!ruch) { if (d.Length < 9) return; ruch = true; KursorOrbita.Przesuwaj(true); SchowajGwiazdke(); SchowajOko(); SchowajPrzyOknie(null); var k = ciagniete; pole.CaptureMouse(); ciagniete = k; ruch = true; Panel.SetZIndex(k, 50); k.IsHitTestVisible = false; k.Unies(true); }
            ciagniete.Przesun(d.X, d.Y); var c = Cel(e.GetPosition(pole)); if (nadDziura != (c == DoDziury)) { nadDziura = !nadDziura; dziuraBlysk = nadDziura ? 0.5 : 0; dziuraO?.Ustaw(dziuraKat, dziuraPelna, dziuraBlysk); dolny.Dziura?.Ustaw(dziuraKat, dziuraPelna, dziuraBlysk); } var na = NadSrodkowym(e.GetPosition(pole)); foreach (var k in pole.Children.OfType<Kolo>()) { if (k == ciagniete) continue; if (k.Miejsce != null) { bool tu = c == k.Miejsce; k.Background = tu ? Kolo.CelTlo : k.TloMoje; if (tu) { k.BorderBrush = Kolo.Mieta; k.Tag = 5.0; } else Obwod(k); } else if (k.Srodkowe) { if (k == na) { k.BorderBrush = Kolo.Mieta; k.Tag = 3.0; } else Obwod(k); } } stan.Text = CoSieStanie(c, na); tarczaSrodka.BorderBrush = c == "" ? Kolo.Mieta : Kolo.Linia; tarczaSrodka.BorderThickness = new Thickness(c == "" ? 4 : 1); e.Handled = true;
        }
        // inna rzecz na środku, nad którą trzymam tę ze środka - zamienią się miejscami
        Kolo NadSrodkowym(Point p) => ciagniete == null || !ciagniete.Srodkowe ? null : pole.Children.OfType<Kolo>().FirstOrDefault(k => k.Srodkowe && k != ciagniete && (p - k.Srodek).Length < k.D / 2);
        // zwykłymi słowami, co będzie po puszczeniu przycisku
        string CoSieStanie(string cel, Kolo na)
        {
            if (cel == DoDziury) return CoZDziura(ciagniete);
            if (ciagniete.H != IntPtr.Zero) return ToPulpit(cel) ? Tr("Puść, a przejdzie tutaj: ") + Pulpit.Nazwa(int.Parse(cel.Substring(2))) : Tr("Przesuń na pulpit"); if (ciagniete.Miejsce != null) return string.IsNullOrEmpty(cel) ? Tr("Przesuń na drugie, żeby je zamienić") : Tr("Puść, a zamieni się z: ") + U.Nazwa(cel); if (na != null) return Tr("Puść, a zamieni się z: ") + Krotka(na.R.Nazwa).Split('\n')[0];
            if (cel == null) return ciagniete.Srodkowe ? Tr("Puść, a zejdzie ze środka. Nic nie zniknie z komputera") : Tr("Przesuń na środek"); if (cel == "") return ciagniete.Srodkowe ? Tr("Puść, a zostanie na środku") : Tr("Puść, a będzie leżeć na środku pierwszego ekranu"); return Tr("Puść, a zamieszka tutaj: ") + U.Nazwa(cel);
        }
        // "" = środek, nazwa kręgu, null = poza wszystkim
        string Cel(Point p) { if (NadDziura(p)) return DoDziury; foreach (var k in pole.Children.OfType<Kolo>()) if (k.Miejsce != null && k != ciagniete && (p - k.Srodek).Length <= k.D / 2 + 8) return k.Miejsce; return (p - srodekTarczy).Length <= srSrodka / 2 ? "" : null; }
        void Pusc(MouseButtonEventArgs e)
        {
            if (ciagniete == null) return; if (!ruch) { ciagniete = null; return; }
            e.Handled = true; var k = ciagniete; var cel = Cel(e.GetPosition(pole)); var na = NadSrodkowym(e.GetPosition(pole)); gdzie[k.Klucz] = e.GetPosition(pole); ciagniete = null; ruch = nadDziura = false; KursorOrbita.Przesuwaj(false); pole.ReleaseMouseCapture(); if (na != null) { ZamienSrodek(k.R, na.R); } else Upusc(k, cel);
        }
        internal void Upusc(Kolo k, string cel)
        {
            if (cel == DoDziury) { Rysuj(null, false); WDziure(pole.Children.OfType<Kolo>().FirstOrDefault(x => x.Klucz == k.Klucz) ?? k); return; }
            if (k.H != IntPtr.Zero) { if (ToPulpit(cel)) { int na = int.Parse(cel.Substring(2)); Rysuj(null, false); if (Pulpit.Gdzie(k.H) != na) ZapytajIWyslij(k.H, Win.Tytul(k.H), Pulpit.Nazwa(na), () => NaPulpitNr(k.H, na)); return; } }
            else if (k.Miejsce != null) { if (!string.IsNullOrEmpty(cel)) { U.Zamien(Wszystko, k.Miejsce, cel, w.T == Typ.Srodek); Dzwiek.Graj("odlozenie"); Zapisz(); } }
            else if (w.T != Typ.Srodek) { if (cel == "") NaPulpit(k.R); else if (Uklad.Kolko(cel)) { NaKsiezyc(k.R, U.Nazwa(cel), () => cel); return; } }
            else if (cel == "dyski") Powiedz(Tr("Tu są tylko dyski. Wybierz inną planetę."));
            else if (cel == "programy") Powiedz(Tr("W Programach i tak są wszystkie. Wybierz inną planetę."));
            else if (!string.IsNullOrEmpty(cel)) { if (k.R.Id.StartsWith("sys:", StringComparison.Ordinal)) Powiedz(Tr("To zostaje w miejscu Komputer.")); else if (Uklad.Kolko(cel)) { NaKsiezyc(k.R, U.Nazwa(cel), () => { U.Zdejmij(k.R); return cel; }); return; } else { U.Zdejmij(k.R); Przenies(k.R, cel); return; } }
            else if (cel == null) { U.Zdejmij(k.R); Dzwiek.Graj("odlozenie"); Zapisz(); Zrobione(Krotka(k.R.Nazwa), Tr(" zdjęte ze środka. Nic nie zostało usunięte")); }
            Rysuj(null, false);
        }
        void Porzuc() { var k = ciagniete; ciagniete = null; if (!ruch) return; ruch = false; KursorOrbita.Przesuwaj(false); if (pole.IsMouseCaptured) pole.ReleaseMouseCapture(); k.Przesun(0, 0); k.Unies(false); k.IsHitTestVisible = true; Panel.SetZIndex(k, 0); Trzyma(); }

        // Esc na klawiaturze i B na kontrolerze: zawsze jeden krok wstecz
        bool Cofnij() { if (ciagniete != null && ruch) { Porzuc(); Rysuj(null, false); } else if (nakladka.Visibility == Visibility.Visible) { if (cofnijOkno != null) cofnijOkno(); else ZamknijNakladke(); } else if (wziete != null) { wziete = null; Trzyma(); } else if (uklada) Ukladaj(false); else if (szukaj.Text != "") szukaj.Text = ""; else if (zaznL.Count > 0) OdznaczL(); else if (w.Filtr != "" && szukajTu != null) szukajTu.Text = ""; else if (przestrzen != null && przestrzen.Czeka) { przestrzen.NieCzekajNaDrugi(); Powiedz(Tr("Zostaje jeden program")); } else if (w.T != Typ.Srodek) Wstecz(); else return false; return true; }
        void Klawisz(object s, KeyEventArgs e)
        {
            if (powitanie != null) { e.Handled = true; pominPowitanie(); return; }
            if (e.Key == Key.F1) { e.Handled = true; Pomoc(); return; }
            if (e.Key == Key.Escape) { e.Handled = true; Cofnij(); return; }
            if (nakladka.Visibility == Visibility.Visible || szukaj.IsKeyboardFocused || szukajTu?.IsKeyboardFocused == true && e.Key != Key.PageDown && e.Key != Key.PageUp) return;
            if (w.T == Typ.Zarzadca) { if (KlawiszObok(e.Key)) e.Handled = true; return; } if (WLadowni && KlawiszLadowni(e.Key)) { e.Handled = true; return; }
            if (e.Key == Key.PageDown || e.Key == Key.PageUp) { e.Handled = true; Obroc(e.Key == Key.PageDown ? 2 : -2, new Point(pole.ActualWidth / 2, pole.ActualHeight / 2)); }
            else if ((e.Key == Key.Left || e.Key == Key.Right) && naSrodkuK != null) { e.Handled = true; Obroc(e.Key == Key.Right ? 1 : -1, new Point(0, 0)); }
            else if (e.Key == Key.Back && w.T != Typ.Srodek) { e.Handled = true; Wstecz(); }
            else if (e.Key == Key.Apps && Keyboard.FocusedElement is Kolo k) { e.Handled = true; Menu(k, k.TranslatePoint(new Point(k.D / 2, k.D / 2), Ekran)); }
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] a) => a.Length == 2 && a[0] == "--sluza" ? Sluza.Praca(a[1]) : Orbit(a);   // śluza bez okien: osobno, żeby nie wczytywała całego Orbita
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Orbit(string[] a)
        {
            if (a.Contains("--siec-koniec")) return Tarcza1.Odinstaluj();
            // --koniec: instalator prosi o zamknięcie (okna programów wracają na swoje miejsca); --start-wl / --start-wyl: wybór z instalatora
            if (a.Length == 2 && a[0] == "--menu") try { return MenuWindows.Proces(a[1]); } catch (Exception ex) { Dziennik.Blad(ex, "menu Windows"); return 1; }
            if (a.Length > 1 && a[0] == "--zamknij") return Win.ZamknijTe(a.Skip(1));
            if (a.Contains("--alarmy-usun")) return Budziki.UsunZWindows();
            if (a.Length == 2 && a[0] == "--alarm") { using (var orbit = new Mutex(false, "Velivo.Orbit", out bool sam)) if (!sam) return 0; return Okno.SamAlarm(a[1]); }   // działający Orbit zadzwoni sam
            if (a.Contains("--start-wl")) return Start.Ustaw(true) > 0 ? 0 : 1; if (a.Contains("--start-wyl")) return Start.Ustaw(false);
            using (var jeden = new Mutex(true, "Velivo.Orbit", out bool pierwszy)) using (var pokaz = new EventWaitHandle(false, EventResetMode.AutoReset, "Velivo.Orbit.Pokaz")) using (var koniec = new EventWaitHandle(false, EventResetMode.AutoReset, "Velivo.Orbit.Koniec"))
            {
                if (a.Contains("--koniec")) { if (pierwszy) { KursorOrbita.Przywroc(); DymkiWindows.Przywroc(); return 0; } koniec.Set(); try { if (jeden.WaitOne(8000)) jeden.ReleaseMutex(); } catch (AbandonedMutexException) { } return 0; }
                bool zWindows = a.Contains("--start") || Paczka.Jest && Velivo.StartZWindows.ZAutostartu(); if (!pierwszy) { if (!zWindows) pokaz.Set(); return 0; }
                if (zWindows) Zaslona.Postaw();
                // Windows zapisuje, z jakiego kodu korzysta start, i następnym razem przygotowuje go z wyprzedzeniem na wolnych rdzeniach; po aktualizacji programu układa to od nowa
                try { Directory.CreateDirectory(Pamiec.Folder); System.Runtime.ProfileOptimization.SetProfileRoot(Pamiec.Folder); System.Runtime.ProfileOptimization.StartProfile("start.jit"); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pamięć startu"); }
                PlikiRobocze.Start(); var ap = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; KursorOrbita.Podepnij(); var o = new Okno(new Czytnik(), Uklad.Wczytaj()); o.ContentRendered += (s, e) => o.Dispatcher.BeginInvoke(new Action(Zaslona.Zdejmij), DispatcherPriority.Background); Zastoj.Pilnuj(o.Dispatcher); Win.Odmowa = o.ZamknijAdministratora; KursorOrbita.Wielkosc = Math.Max(0, Math.Min(2, o.U.KursorWielkosc)); KursorOrbita.Wlacz(o.U.Kursor); KursorOrbita.WlaczWWindows(o.U.KursorWindows); KursorOrbita.Zywe = o.Rusza("kursor"); if (zWindows) { if (o.U.StartWTle) o.RuszWTle(); else o.ZWindows(); }
                AppDomain.CurrentDomain.UnhandledException += (s, e) => { Dziennik.Blad(e.ExceptionObject as Exception ?? new Exception("?"), "awaria"); try { o.KoniecMiejsca(); } catch (Exception x) { Dziennik.Blad(x, "widżety"); } try { o.OddajEkrany(); o.P?.Dispose(); Usypianie.Ustaw(false); Przestrzen.PasekOddaj(); Ikonki.Pokaz(); KursorOrbita.Przywroc(); DymkiWindows.Przywroc(); } catch (Exception) { } };   // okna programów wracają na miejsca nawet przy awarii
                ap.DispatcherUnhandledException += (s, e) => { Dziennik.Blad(e.Exception, "okno"); e.Handled = true; o.Powiedz(Tr("Coś się nie udało, ale Orbit działa dalej. Spróbuj jeszcze raz: ") + e.Exception.Message); }; ap.SessionEnding += (s, e) => { o.KonczyWindows = true; o.KoniecNotowania(); o.ZapiszHistorie(); Uzywane.Zapisz(); Statystyki.Zapisz(); o.KoniecPodgladu(); Ogladane.Dane.Zapisz(); Biblioteki.Dane.Zapisz(); RuchSieci.Koniec(); o.Wylacz(); };
                var c1 = ThreadPool.RegisterWaitForSingleObject(pokaz, (s, e) => o.Dispatcher.BeginInvoke(new Action(o.DoKregow)), null, -1, false); var c2 = ThreadPool.RegisterWaitForSingleObject(koniec, (s, e) => o.Dispatcher.BeginInvoke(new Action(o.Close)), null, -1, true);
                ap.Run(o); c1.Unregister(null); c2.Unregister(null); jeden.ReleaseMutex(); return 0;
            }
        }
    }
}
