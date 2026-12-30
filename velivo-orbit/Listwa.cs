using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // listwa pod programem zamiast paska Windows. Klawiatura zostaje w programie, dopóki ktoś nie kliknie w szukanie; przy filmie na całym ekranie chowa się i wysuwa po zjechaniu myszą na dół
    sealed class Listwa : Window
    {
        [StructLayout(LayoutKind.Sequential)] struct Punkt { internal int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Punkt p);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);

        const int BezKlawiatury = 0x08000000;
        readonly Okno o; readonly Przestrzen p; readonly Pasek pasek; readonly TextBox szukaj; readonly StackPanel wyniki = new StackPanel(); readonly Popup okienko, wiadomosc; readonly TextBlock tresc = Kolo.T("", 16);
        readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }, mysz = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }, wiad = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) }, oddaj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }; readonly Oprawa oprawa, pytanie, tlem; IntPtr ja; double skala = 1; int wysPx;
        internal double Skala => skala;

        // zPary: druga listwa, tylko ze Sterami, pod prawą połową przy dwóch pulpitach; oprawą i filmem zajmuje się główna
        readonly bool zPary; Listwa druga;
        internal Listwa(Okno o, Przestrzen p, bool zPary = false)
        {
            this.zPary = zPary;
            this.o = o; this.p = p; oprawa = new Oprawa(o, 28); pytanie = new Oprawa(o, 18); tlem = new Oprawa(o, 28); tlem.Stoi = () => oprawa.Nad(tlem); Title = "Velivo Orbit – listwa"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Background = Kolo.Tapeta(); FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; UseLayoutRounding = true;
            var (linia, pole) = Okno.PoleSzukania(); szukaj = pole; Content = pasek = new Pasek(o, false, linia) { NaSzukanie = WezPole };
            Popup Nad(UIElement c, UIElement przy) => new Popup { AllowsTransparency = true, StaysOpen = true, PopupAnimation = PopupAnimation.Fade, Placement = PlacementMode.Top, PlacementTarget = przy, VerticalOffset = -10, Child = new Border { CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1), BorderBrush = Kolo.Linia, Background = Kolo.TloDymka, Padding = new Thickness(10), Child = c } };
            okienko = Nad(wyniki, linia); wyniki.Width = 480; tresc.MaxWidth = 640; tresc.Margin = new Thickness(12, 0, 12, 1); wiadomosc = Nad(tresc, linia); wiad.Tick += (s, e) => { wiad.Stop(); wiadomosc.IsOpen = false; };
            SourceInitialized += (s, e) => { ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | BezKlawiatury | 0x80); };   // kliknięcie nie zabiera klawiatury programowi; listwy nie ma w Alt+Tab
            PreviewMouseDown += (s, e) => o.Boczny(e); linia.PreviewMouseLeftButtonDown += (s, e) => WezPole(); Deactivated += (s, e) => KoniecSzukania();
            szukaj.TextChanged += (s, e) => { oddaj.Stop(); wiadomosc.IsOpen = false; var q = szukaj.Text.Trim(); if (q == "") { okienko.IsOpen = false; return; } o.ZrobWyniki(q, wyniki, false, () => { szukaj.Text = ""; oddaj.Start(); }); okienko.IsOpen = true; };
            szukaj.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Oddaj(); } else if (e.Key == Key.Enter && wyniki.Children.Count > 0 && okienko.IsOpen) { e.Handled = true; ((Button)wyniki.Children[0]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); } };
            oddaj.Tick += (s, e) => { oddaj.Stop(); if (IsActive) Oddaj(); };   // nic nie weszło na wierzch (wynik działania, nieudane otwarcie) - klawiatura wraca do programu
            if (zPary) { zegar.Tick += Dziennik.Pewnie(() => { if (!Przestrzen.NakladkaTeraz) pasek.Odswiez(); }); p.Tyk += PodDruga; return; }
            p.Tyk += Pilnuj; mysz.Tick += Dziennik.Pewnie(Krawedz); zegar.Tick += Dziennik.Pewnie(() => { if (Przestrzen.NakladkaTeraz) return; p.Pilnuj(); if (p.FilmNaCalymEkranie) { if (!wysunieta) { Pokaz(true); return; } } else if (IsVisible) { Opraw(); Obejrzyj(); } pasek.Odswiez(); });
        }
        // o klawiaturę pytamy Windows, nie WPF: IsActive mówi „tak” także wtedy, gdy Windows jej nie oddał - pole świeciło, a litery szły do programu pod spodem (właściciel 2026-12-25)
        void WezPole()
        {
            if (Win.MaKlawiature(ja) && szukaj.IsKeyboardFocused) return; SetWindowLong(ja, -20, GetWindowLong(ja, -20) & ~BezKlawiatury); Win.WezKlawiature(ja); szukaj.Focus(); int n = 0;
            var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; z.Tick += Dziennik.Pewnie(() => { if (Win.MaKlawiature(ja)) { z.Stop(); if (!szukaj.IsKeyboardFocused) szukaj.Focus(); return; } if (++n < 3) { Win.WezKlawiature(ja); return; } z.Stop(); Keyboard.ClearFocus(); KoniecSzukania(); }); z.Start();   // nie udało się - pole nie udaje, że słucha
        }
        void KoniecSzukania() { oddaj.Stop(); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | BezKlawiatury); if (szukaj.Text != "") szukaj.Text = ""; okienko.IsOpen = false; }
        void Oddaj() { KoniecSzukania(); if (p.Biezacy != IntPtr.Zero) Win.Pokaz(p.Biezacy); }
        // to, co kręgi mówią u góry, pod programem widać nad listwą
        internal void Powiedz(string t) { if (o.ObaTeraz && druga != null && druga.IsVisible && druga.pasek.Strona == p.Pracuje()) { druga.Powiedz(t); return; } if (!IsVisible) return; tresc.Text = t; wiadomosc.IsOpen = true; wiad.Stop(); wiad.Start(); }
        // meldunek pokładowy nad programem: ten sam co w Kosmosie, wysuwa się u góry ekranu i nie zabiera klawiatury
        Popup meldunek;
        internal void Pokaz(Meldunek m) => meldunek = Okno.NadWszystko(m);
        internal void BezMeldunku() { if (meldunek == null) return; meldunek.IsOpen = false; meldunek.Child = null; meldunek = null; }
        internal LampkiSterow Lampki => pasek.Lampki; internal void OdswiezPasek() { pasek.Odswiez(); druga?.OdswiezPasek(); } internal void Kroki() { pasek.Kroki(); oprawa.Kroki(); druga?.Kroki(); } internal Kolo KoloCzekajace(string prog) => pasek.KoloCzekajace(prog) ?? druga?.KoloCzekajace(prog); internal Kolo KoloProgramu(IntPtr h) => (IsVisible ? pasek.KoloProgramu(h) : null) ?? druga?.KoloProgramu(h);
        internal void Glosnosc(int v) { pasek.Glosnosc(v); druga?.Glosnosc(v); } internal void TykNagrania() { pasek.TykNagrania(); druga?.TykNagrania(); } internal void Dzwonek() { pasek.Dzwonek(); druga?.Dzwonek(); } internal void Jezyk() { pasek.Jezyk(); druga?.Jezyk(); }
        internal void Postep(double p, string co = null) { pasek.Postep(p, co); druga?.Postep(p, co); }

        // narożniki programu oglądane 2, 6 i 20 s po wyjściu na wierzch - potem spokój, żeby nic nie zużywać
        IntPtr ogladany; int raz;
        void Obejrzyj()
        {
            var h = p.Teraz; if (h == IntPtr.Zero || p.FilmNaCalymEkranie) return; if (h != ogladany) { ogladany = h; raz = 0; } raz++; if (raz != 1 && raz != 3 && raz != 10) return; var prog = Win.Program(h); if (prog == "") return;
            Rogi.Zmierz(h, p.Pole(h), skala, r => Dispatcher.BeginInvoke(new Action(() => { var w = o.U.Rog(prog); int byl = w.R; if (Rogi.Naucz(w, r)) Opraw(); if (byl != w.R || w.Zgodnych > 0) o.U.Zapisz(); })));
        }
        // dymek wygląda jak przyciski w Sterach: szkło, zaokrąglenie, obwódka i cień
        static readonly ControlTemplate _dymek = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'><Grid Margin='8,4,8,12'><Border CornerRadius='22' Margin='-4,3,-4,-9' Background='{DynamicResource PigulkaCien}' Opacity='0.1'/><Border CornerRadius='20' Margin='-2,2,-2,-6' Background='{DynamicResource PigulkaCien}' Opacity='0.2'/><Border CornerRadius='19' Margin='-1,1,-1,-3' Background='{DynamicResource PigulkaCien}' Opacity='0.34'/><Border CornerRadius='18' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border></Grid></ControlTemplate>");
        // po najechaniu pełne zdanie: co się stanie i z czym, także przy krótkich nazwach przycisków (właściciel 2026-12-29: „ale co obok, ale co zamknij”)
        static readonly Dictionary<string, string> _jasno = new Dictionary<string, string>
        {
            ["Obok"] = "Ustaw obok tego programu drugi. Za chwilę go wskażesz", ["Obok: dwa okna naraz"] = "Ustaw obok tego programu drugi. Za chwilę go wskażesz", ["Tylko ten"] = "Zostaw tylko ten program, bez drugiego obok",
            ["Ustaw obok siebie"] = "Ustaw te dwa programy obok siebie", ["Ustaw jeden nad drugim"] = "Ustaw te dwa programy jeden nad drugim", ["Zamknij"] = "Zamknij to okienko", ["Zwiń na orbitę"] = "Zwiń ten program. Działa dalej i krąży w Kosmosie jako mała kula",
            ["Na cały ekran"] = "Powiększ ten program na cały ekran", ["Oryginalna wielkość"] = "Pokaż ten program w jego zwykłej wielkości", ["Na drugi ekran"] = "Przenieś ten program na drugi ekran", ["Na inny pulpit"] = "Przenieś ten program na inny pulpit",
            ["Tylko ten pulpit"] = "Pokaż tylko ten pulpit, na całym ekranie", ["Kalendarz"] = "Otwórz kalendarz", ["Wróć"] = "Wróć do poprzedniego miejsca", ["Dalej"] = "Idź do przodu, tam, skąd było „Wróć”",
            ["Ostatnie miejsca"] = "Pokaż ostatnio odwiedzone miejsca", ["Szukaj"] = "Szukaj na tym komputerze", ["Zarządca programów"] = "Otwórz listę programów, żeby je sprawdzić albo odinstalować", ["Większe albo mniejsze"] = "Zmień wielkość tego małego okna", ["Przywróć do normalnej wielkości"] = "Przywróć ten program do normalnej wielkości"
        };
        static string Jasno(string t) { foreach (var x in _jasno) if (t == Tr(x.Key)) return Tr(x.Value); return t; }
        // krótka nazwa w elipsie, z odstępem od kółka (właściciel 2026-12-29: „staramy się trzymać schemat eliptyczny”)
        static readonly ControlTemplate _elipsa = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'><Grid Margin='8,12,8,12'><Ellipse Margin='-3,3,-3,-7' Fill='{DynamicResource PigulkaCien}' Opacity='0.16'/><Ellipse Margin='-1,1,-1,-3' Fill='{DynamicResource PigulkaCien}' Opacity='0.34'/><Ellipse Fill='{TemplateBinding Background}' Stroke='{TemplateBinding BorderBrush}' StrokeThickness='1'/><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></ControlTemplate>");
        internal static ToolTip Elipsa(string t) => new ToolTip { Template = _elipsa, HasDropShadow = false, Content = Kolo.T(t, 14, FontWeights.SemiBold), Background = Kolo.TloDymka, BorderBrush = Kolo.Linia, Padding = new Thickness(26, 10, 26, 12), Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        internal static ToolTip Dymek(string t) => new ToolTip { Template = _dymek, HasDropShadow = false, Content = Kolo.T(Jasno(t), 14, FontWeights.Normal), Background = Kolo.TloDymka, BorderBrush = Kolo.Linia, Padding = new Thickness(16, 7, 16, 8), Placement = System.Windows.Controls.Primitives.PlacementMode.Top };

        // wysokość listwy w punktach ekranu: zawsze zasłania cały pasek Windows, gdy jest na dole
        // przy programie bez oprawy (Luzem) tylko tyle, ile ma pasek - zmaksymalizowane okno kończy się dokładnie nad nim
        internal int Policz() { skala = PresentationSource.FromVisual(o)?.CompositionTarget?.TransformToDevice.M22 ?? 1; return Math.Max((int)Math.Round(Pasek.Wys * skala), p.PasekWindows()); }

        internal void Pokaz(bool tak)
        {
            bool film = p.FilmNaCalymEkranie; tak |= p.KosmosTu >= 0 && !p.DwaKosmosy; if (!film) { wysunieta = false; mysz.Stop(); }
            if (!tak || film && !wysunieta) { druga?.Zejdz(); zegar.Stop(); oprawa.Schowaj(); tlem.Schowaj(); pytanie.Schowaj(); if (IsVisible) { KoniecSzukania(); wiadomosc.IsOpen = false; Hide(); } if (tak) { przy = 0; mysz.Start(); } else { wysunieta = false; mysz.Stop(); } return; }
            bool luzem = p.Teraz == IntPtr.Zero && !p.Oba; int px = luzem && p.PasekWindows() is int pw && pw >= 40 * skala ? pw : Policz(); if (px != wysPx && luzem) { wysPx = px; Height = px / skala; } else if (px != wysPx) { wysPx = px; p.Listwa(px, skala); } int ks = p.KosmosTu; bool dwie = p.Oba && !film; Poloz(px, !dwie ? -1 : ks == 0 ? 1 : 0); if (dwie && ks < 0) { if (druga == null) druga = new Listwa(o, p, true); druga.skala = skala; druga.Poloz(px, 1); } else druga?.Zejdz(); if (film) { oprawa.Schowaj(); tlem.Schowaj(); pytanie.Schowaj(); } else Opraw();
        }
        // strona: pod którą połową ma stać, -1 = pod całym ekranem; nad paskiem Windows także wtedy, gdy ten sam się podniósł
        // Stery mają tło swojego pulpitu
        internal void Maluj() { Background = o.TapetaPulpitu(pasek.Strona < 0 ? o.Pulpit.Teraz : o.PulpitStrony(pasek.Strona)); druga?.Maluj(); }
        void Poloz(int px, int strona)
        {
            var e = p.Ekran(); int sr = p.Granica; if (strona == 0) e.R = sr; else if (strona == 1) e.L = sr; pasek.Strona = strona; Maluj(); bool nowa = !IsVisible;
            if (nowa) { Height = px / skala; Width = e.W / skala; Show(); var t = new TranslateTransform(); pasek.RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(px / skala, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); }
            SetWindowPos(ja, new IntPtr(-1), e.L, e.B - px, e.W, px, 0x10); zegar.Start(); pasek.Szerokosc(e.W / skala); pasek.Odswiez();
        }
        void Zejdz() { zegar.Stop(); if (!IsVisible) return; KoniecSzukania(); wiadomosc.IsOpen = false; Hide(); }
        void PodDruga() { if (IsVisible && !Przestrzen.NakladkaTeraz) p.PasekPodListwe(ja); }
        // film na całym ekranie: mysz przytrzymana chwilę na dolnej krawędzi wysuwa listwę, odsunięta chowa ją z powrotem
        bool wysunieta; int przy;
        void Krawedz()
        {
            if (!p.FilmNaCalymEkranie) { mysz.Stop(); return; } if (!GetCursorPos(out var c)) return; var e = p.Ekran(); bool tu = c.X >= e.L && c.X < e.R;
            if (!wysunieta) { if (tu && c.Y >= e.B - 2 && c.Y <= e.B) { if (++przy >= 3) { przy = 0; wysunieta = true; Pokaz(true); } } else przy = 0; return; }
            if (IsActive || okienko.IsOpen || tu && c.Y >= e.B - wysPx - (int)(24 * skala)) przy = 0; else if (++przy >= 6) { przy = 0; wysunieta = false; Pokaz(true); }
        }

        // oprawa wokół programów i małych pytań; wołane przy zmianie i co 2 s (tytuł, przesunięte pytanie)
        internal void Opraw()
        {
            var e = p.Ekran(); e.B -= wysPx; int ks = p.KosmosTu; var l = Otwory(o, p); if (ks >= 0) { int sr = p.Granica; if (ks == 0) e.L = sr; else e.R = sr; }   // na połowie z Kosmosem nie ma czego oprawiać
            if (l.Count == 0) { oprawa.Schowaj(); tlem.Schowaj(); pytanie.Schowaj(); return; }
            var pod = l.Count != 1 || !l[0].Wlasne ? IntPtr.Zero : p.FilmPod != IntPtr.Zero ? p.PodCaly ? IntPtr.Zero : p.FilmPod : o.PlanetyWokol ? p.Tlo : IntPtr.Zero; if (pod == IntPtr.Zero) tlem.Schowaj(); else
            {
                var pp = p.Pole(pod); bool pw = p.Wlasna(pod); int pb = (int)Math.Round(8 * skala); tlem.Pokaz(pw ? new Przestrzen.Prostokat { L = pp.L - pb, T = pp.T - (int)Math.Round(46 * skala), R = pp.R + pb, B = pp.B + pb } : e, new List<Oprawa.Otwor> { new Oprawa.Otwor { H = pod, P = pp, Wlasne = pw, Tytul = Win.Tytul(pod), Rog = o.U.Rog(Win.Program(pod)).R } }, skala, false, null); o.PrzypieteNadOprawa(tlem);
            }   // duży program pod oknem też ma swoją ramkę
            if ((o.PlanetyWokol || o.Przeciaga || p.FilmPod != IntPtr.Zero) && l.Count == 1 && l[0].Wlasne) { var r = l[0].P; int b = (int)Math.Round(8 * skala); e = new Przestrzen.Prostokat { L = r.L - b, T = r.T - (int)Math.Round(46 * skala), R = r.R + b, B = r.B + b }; }   // planety zostają odsłonięte i klikalne
            oprawa.Pokaz(e, l, skala, false, o.IkonaProgramu(Win.Program(p.Teraz), i => { if (IsVisible) Opraw(); })); if (pod != IntPtr.Zero) oprawa.Nad(tlem); o.PrzypieteNadOprawa(oprawa);
            pasek.NadOprawa(); druga?.pasek.NadOprawa(); OprawPytanie(p, pytanie, skala, oprawa, tlem);
        }
        internal static List<Oprawa.Otwor> Otwory(Okno o, Przestrzen p) => (p.Teraz == IntPtr.Zero && p.KosmosTu >= 0 && !p.DwaKosmosy ? p.WidoczneStrony(1 - p.KosmosTu) : p.Widoczne).Select(h => new Oprawa.Otwor { H = h, P = p.Pole(h), Tytul = Win.Tytul(h), Teraz = h == p.Teraz, Rog = o.U.Rog(Win.Program(h)).R, Wlasne = p.Wlasna(h), Stala = p.Stala(h) || p.Wlasna(h) && !p.Ustawialne(h) }).ToList();
        internal static void OprawPytanie(Przestrzen p, Oprawa pytanie, double skala, params Oprawa[] programu)
        {
            bool jest = p.Pytanie(out var q, out var t); var wy = jest ? q : p.Wystaje(); foreach (var x in programu) x.PodOknem(wy); if (!jest) { pytanie.Schowaj(); return; } p.ZmniejszPytanie(q); int k = (int)Math.Round(12 * skala), g = (int)Math.Round(42 * skala);
            pytanie.Pokaz(new Przestrzen.Prostokat { L = t.L - k, T = t.T - g, R = t.R + k, B = t.B + k }, new List<Oprawa.Otwor> { new Oprawa.Otwor { H = q, P = t, Tytul = Win.Tytul(q), Teraz = true, Rog = Rogi.Najmniej } }, skala, true, null);
        }
        // pełny ekran (film, F11) nie zmienia okna na wierzchu, więc wejście i wyjście zauważamy sami
        void Pilnuj() { if (Przestrzen.NakladkaTeraz) return; if ((p.Biezacy != IntPtr.Zero || p.KosmosTu >= 0 && !p.DwaKosmosy) && (p.FilmNaCalymEkranie && !wysunieta) == IsVisible) Pokaz(true); else if (IsVisible) p.PasekPodListwe(ja); }
        // zamyka je tylko Orbit: polecenie zamknięcia z zewnątrz zostawiało działający program z zamkniętym oknem i przy następnej zmianie kończył się awarią (2026-12-28)
        bool wolnoZamknac; internal new void Close() { wolnoZamknac = true; base.Close(); } protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { if (!wolnoZamknac) e.Cancel = true; base.OnClosing(e); }
        protected override void OnClosed(EventArgs e) { druga?.Close(); druga = null; p.Tyk -= Pilnuj; p.Tyk -= PodDruga; foreach (var t in new[] { zegar, mysz, wiad, oddaj }) t.Stop(); okienko.IsOpen = wiadomosc.IsOpen = false; BezMeldunku(); pasek.Koniec(); oprawa.Close(); tlem.Close(); pytanie.Close(); base.OnClosed(e); }
    }
}
