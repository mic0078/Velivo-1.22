using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🎛 „Pod ręką”: głośność, jasność i wielkość kół na pokrętłach, a pod nimi rzeczy, które zmienia się jednym kliknięciem. „Co chcesz zmienić?”: problem zwykłymi słowami zamiast nazwy ustawienia
    sealed partial class Okno
    {
        Sterowanie.Stan reka = new Sterowanie.Stan(); Widok rekaDla;
        const uint Nieb = 0xFF8FB4FF, Pom = 0xFFFF8F6B, Ziel = 0xFF5FE3C0, Zol = 0xFFFFD36B, Fiol = 0xFFB5A6FF, Czer = 0xFFFF8098;

        IntPtr rekaWraca;   // program, spod którego otwarto „Pod ręką” z listwy - pierwsze koło wraca prosto do niego
        internal void PodReka(IntPtr program) { if (program != IntPtr.Zero) DoKregow(); if (w.T == Typ.Reka) return; Wejdz(new Widok { T = Typ.Reka, Tytul = Tr("Pod ręką") }, null); rekaWraca = program; Rysuj(null, false); }
        internal void GlosniejCiszej(int o) => Sterowanie.GlosnoscO(o, v => Dispatcher.BeginInvoke(new Action(() => { listwa?.Glosnosc(v); dolny.Glosnosc(v); })));

        // kalendarz: miesiąc w dużym kole, dni w małych; dzisiejszy miętowy
        internal void Kalendarz(DateTime m)
        {
            Dzwiek.Graj("menu"); Nakladka(); var c = Srodek(); double s = Math.Min(620, Math.Min(Ekran.ActualWidth, Ekran.ActualHeight) * 0.86), d = s * 0.088; var ku = System.Globalization.CultureInfo.GetCultureInfo(Tr("pl-PL")); var pierwszy = new DateTime(m.Year, m.Month, 1); int od = ((int)pierwszy.DayOfWeek + 6) % 7, dni = DateTime.DaysInMonth(m.Year, m.Month);
            var dy = Dysk(c, s, "", 12); var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dy.Child = sp; var na = ku.DateTimeFormat.GetMonthName(m.Month); sp.Children.Add(Kolo.T(char.ToUpper(na[0], ku) + na.Substring(1) + " " + m.Year, s * 0.05)); var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, s * 0.015, 0, s * 0.015) }; sp.Children.Add(g);
            for (int i = 0; i < 7; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(d) }); var n = Kolo.T(ku.DateTimeFormat.GetShortestDayName((DayOfWeek)((i + 1) % 7)), s * 0.026, FontWeights.Normal, Kolo.Szary); Grid.SetColumn(n, i); g.Children.Add(n); } int ty = (od + dni + 6) / 7; for (int i = 0; i <= ty; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 0 ? GridLength.Auto : new GridLength(d) });
            for (int i = 1; i <= dni; i++) { bool dzis = pierwszy.AddDays(i - 1) == DateTime.Today; var t = Kolo.T(i.ToString(), s * 0.032, dzis ? FontWeights.Bold : FontWeights.Normal, dzis ? Kolo.Ciemny : null); t.VerticalAlignment = VerticalAlignment.Center; var b = new Border { Margin = new Thickness(d * 0.06), CornerRadius = new CornerRadius(d / 2), Background = dzis ? Kolo.Mieta : Brushes.Transparent, Child = t }; Grid.SetColumn(b, (od + i - 1) % 7); Grid.SetRow(b, (od + i - 1) / 7 + 1); g.Children.Add(b); }
            var pp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; sp.Children.Add(pp); void P(string t, Action a, bool mi) { var b = Przycisk(t, Math.Max(13, s * 0.026), a, mi); b.Margin = new Thickness(4, 0, 4, 0); pp.Children.Add(b); if (mi) b.Focus(); } P(Tr("Wcześniej"), () => Kalendarz(pierwszy.AddMonths(-1)), false); P(Tr("Wróć"), ZamknijNakladke, true); P(Tr("Później"), () => Kalendarz(pierwszy.AddMonths(1)), false);
        }

        void CzytajReke() { var dla = w; Sterowanie.Czytaj(s => Dispatcher.BeginInvoke(new Action(() => { if (w != dla || pole.Children.OfType<Pokretlo>().Any(p => p.Kreci)) return; reka = s; Rysuj(null, false); }))); }
        // po zmianie: komunikat tylko z tego, co odpowiedział Windows
        Action<bool> Skutek(string ok, string strona) => t => Dispatcher.BeginInvoke(new Action(() => { if (t) { Powiedz(ok); if (w.T == Typ.Reka) CzytajReke(); } else { Powiedz(Tr("Windows nie pozwolił zmienić tego stąd")); Strona(strona); } }));
        void Strona(string s) { var c = PanelWindows.Polecenie(s); Puszczaj(c.co, Tr("Panel sterowania"), false, c.arg); }

        void RysujReke(double W, double H)
        {
            bool nowe = rekaDla != w; if (nowe) { rekaDla = w; reka = new Sterowanie.Stan(); CzytajReke(); }
            bool szeroko = W > H * 1.15; double D = szeroko ? Math.Min(H * 0.48, W * 0.27) : Math.Min(W * 0.46, H * 0.28), m = D * (szeroko ? 0.68 : 0.78), k = szeroko ? Math.Min(H * 0.185, W / 9.2) : Math.Min(W / 4.5, H * 0.118), n = szeroko ? Math.Min(H * 0.15, m * 0.6) : Math.Min(W * 0.19, H * 0.1);
            Point g = szeroko ? new Point(W / 2, H * 0.4) : new Point(W / 2, H * 0.2), l = szeroko ? new Point(W * 0.2, H * 0.45) : new Point(W * 0.27, H * 0.53), p = szeroko ? new Point(W * 0.8, H * 0.45) : new Point(W * 0.73, H * 0.53);
            void P(Pokretlo x, Point c, int nr) { Canvas.SetLeft(x, c.X - x.Width / 2); Canvas.SetTop(x, c.Y - x.Height / 2); pole.Children.Add(x); if (nowe && Anim) x.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = TimeSpan.FromMilliseconds(nr * 70), FillBehavior = FillBehavior.Stop }); }
            var gl = new Pokretlo(D, 100, 5, reka.Cisza ? 0 : reka.Glosnosc, PanelWindows.Barwa(Pom), PanelWindows.Obraz(PanelWindows.T("Dźwięk")), Tr("Głośność"), v => v.ToString(), reka.Glosnosc >= 0, reka.Gotowy ? Tr("Nie widzę głośników") : Tr("Chwileczkę…")); gl.Zmiana += (v, koniec) => { reka.Glosnosc = v; reka.Cisza = false; Sterowanie.Glosnosc(v); if (koniec) Dzwiek.Graj("wiecej", v / 21); }; P(gl, g, 0);
            var ja = new Pokretlo(m, 100, 10, reka.Jasnosc, PanelWindows.Barwa(Zol), PanelWindows.Obraz(PanelWindows.Slonce, Zol), Tr("Jasność"), v => v.ToString(), reka.Jasnosc >= 0, reka.Gotowy ? Tr("Ten monitor ma ją na swoich przyciskach") : Tr("Chwileczkę…")); ja.Zmiana += (v, koniec) => { reka.Jasnosc = v; Sterowanie.Jasnosc(v); }; P(ja, l, 1);
            var wi = new Pokretlo(m, 2, 1, U.Wielkosc, PanelWindows.Barwa(Nieb), PanelWindows.Obraz(PanelWindows.Litery, Nieb), Tr("Koła i litery"), v => Tr(new[] { "małe", "średnie", "duże" }[v]), true, null); wi.Zmiana += (v, koniec) => { U.Wielkosc = v; if (koniec) Zapisz(); }; P(wi, p, 2);

            var kola = new List<Kolo>(); Kolo Dodaj(double d, Point c, bool jest, Action a) { var x = new Kolo(d, Kolo.TloProgram, jest ? Kolo.Mieta : Kolo.Linia, jest ? 3 : 1); x.Postaw(pole, c); x.Click += (s, e) => a(); kola.Add(x); return x; }
            Point naL = szeroko ? new Point(l.X, n / 2 + 4) : new Point(n / 2 + 8, n / 2 + 8), naP = szeroko ? new Point(p.X, n / 2 + 4) : new Point(W - n / 2 - 8, n / 2 + 8);
            bool doProg = rekaWraca != IntPtr.Zero && przestrzen != null && przestrzen.Ostatni == rekaWraca; var po = Dodaj(n, naL, true, () => { if (doProg) { var h = rekaWraca; DoSrodka(); Win.Pokaz(h); przestrzen.Pokaz(h); } else DoSrodka(); }).Sam(doProg ? Tr("Wróć do programu") : Tr("Początek"), Math.Max(12, n * 0.15)); poczatek = po; Dodaj(n, naP, false, () => { if (droga.Count > 0 && droga.Peek().T == Typ.Ustawienia) Wstecz(); else Ustawienia(naP); }).Sam(Tr("Więcej ustawień"), Math.Max(12, n * 0.15));
            var r = new List<(string t, string s, string z, uint b, bool jest, Action a)>(); string Wl(int v) => v < 0 ? Tr(reka.Gotowy ? "brak" : "…") : Tr(v == 1 ? "włączone" : "wyłączone");
            r.Add(("Wi-Fi", Wl(reka.WiFi), PanelWindows.T("Internet i sieć").Znak, Ziel, reka.WiFi == 1, () => { if (!reka.Gotowy) return; if (reka.WiFi < 0) { Strona("network-status"); return; } bool tak = reka.WiFi == 0; if (tak) Sterowanie.WiFi(true, Skutek(Tr("Wi-Fi włączone"), "network-wifi")); else Pytanie(Tr("Wyłączyć Wi-Fi? Komputer może stracić internet."), Tr("Wyłącz"), () => Sterowanie.WiFi(false, Skutek(Tr("Wi-Fi wyłączone"), "network-wifi"))); }));
            r.Add(("Bluetooth", Wl(reka.Bluetooth), PanelWindows.Bt, Nieb, reka.Bluetooth == 1, () => { if (!reka.Gotowy) return; if (reka.Bluetooth < 0) { Strona("bluetooth"); return; } bool tak = reka.Bluetooth == 0; if (tak) Sterowanie.Bluetooth(true, Skutek(Tr("Bluetooth włączony"), "bluetooth")); else Pytanie(Tr("Wyłączyć Bluetooth? Rozłączy się mysz, klawiatura i słuchawki, które go używają."), Tr("Wyłącz"), () => Sterowanie.Bluetooth(false, Skutek(Tr("Bluetooth wyłączony"), "bluetooth"))); }));
            r.Add((Tr("Dźwięk słychać w"), reka.Wyjscie == "" ? Tr(reka.Gotowy ? "brak" : "…") : reka.Wyjscie, PanelWindows.Sluchawki, Pom, reka.Wyjscie != "", () => { if (reka.Wyjscia.Count == 0) { Strona("sound"); return; } Krag(Srodek(), Tr("Gdzie ma być słychać?"), reka.Wyjscia.Select(x => (x.nazwa, (Action)(() => Sterowanie.Wyjscie(x.id, Skutek(Tr("Dźwięk słychać teraz w: ") + x.nazwa, "sound"))))).ToList()); }));
            r.Add((Tr("Nocne światło"), Tr("ustaw"), PanelWindows.Noc, Fiol, false, () => Strona("nightlight")));
            r.Add((Tr("Drukarka"), reka.Drukarka == "" ? Tr(reka.Gotowy ? "brak" : "…") : reka.Drukarka, PanelWindows.T("Urządzenia").Znak, Zol, reka.Drukarka != "", () => Strona("printers")));
            string Minuty(int v) => v == 0 ? Tr("nigdy") : v < 60 ? v + " min" : (v / 60.0).ToString("0.#") + Tr(" godz.");
            r.Add((Tr("Zasypia po"), reka.Sen < 0 ? Tr(reka.Gotowy ? "ustaw" : "…") : Minuty(reka.Sen), PanelWindows.T("Zasilanie").Znak, Ziel, reka.Sen > 0, () => Krag(Srodek(), Tr("Po ilu minutach ma zasypiać?"), new[] { 5, 15, 30, 60, 120, 0 }.Select(v => (Minuty(v), (Action)(() => Sterowanie.Zasypianie(v, Skutek(v == 0 ? Tr("Komputer nie będzie sam zasypiał") : Tr("Komputer zaśnie po: ") + Minuty(v), "powersleep"))))).ToList())));
            r.Add((Tr("Powiadomienia"), Tr("pokaż"), "M6,17 V11 A6,6 0 0 1 18,11 V17 L20,19 H4 Z M10,21.5 H14 M12,5 V3", Zol, false, () => Puszczaj("ms-actioncenter:", Tr("Powiadomienia"), false)));
            r.Add((Tr("Ikony przy zegarze"), Tr("pokaż pasek"), "M3,7 H21 V17 H3 Z M7,12 V12.1 M11,12 V12.1 M15.5,12 H18", Nieb, false, () => { if (!Przestrzen.PasekNaWierzch()) Powiedz(Tr("Nie udało się pokazać paska Windows")); }));
            for (int i = 0; i < r.Count; i++) { var x = r[i]; var c = szeroko ? new Point(W * (0.5 + (i - 3.5) * Math.Min(0.12, 1.0 / 8.6)), H - k / 2 - 8) : new Point(W * (0.5 + (i % 4 - 1.5) * 0.24), H - k * (1.62 - i / 4 * 1.1) - 6); var q = Dodaj(k, c, x.jest, x.a).Tresc(PanelWindows.Obraz(x.z, x.b), x.t + "\n" + x.s, k * 0.27, Math.Max(11.5, k * 0.095), k * 0.8, 3); q.ToolTip = Listwa.Dymek(x.t + ": " + x.s); if (nowe && Anim) q.Wplyn(g, false, i * 20); }
        }

        List<Punkt> PunktyProblemu()
        {
            Punkt P(string t, string z, uint b, Action<Point> a) => new Punkt { T = Tr(t), Obraz = PanelWindows.Obraz(z, b), A = a }; void Reka(Point p) => Wejdz(new Widok { T = Typ.Reka, Tytul = Tr("Pod ręką") }, p); void Temat(string n, Point p) => Wejdz(new Widok { T = Typ.Temat, Id = n, Tytul = Tr(n) }, p);
            return new List<Punkt>
            {
                P("Jest za cicho", PanelWindows.T("Dźwięk").Znak, Pom, Reka), P("Nie ma internetu", PanelWindows.T("Internet i sieć").Znak, Ziel, p => Temat("Internet i sieć", p)),
                P("Za małe litery", PanelWindows.Litery, Nieb, p => Krag(Srodek(), Tr("Gdzie za małe?"), new List<(string, Action)> { (Tr("Tutaj, w kręgach"), () => Reka(p)), (Tr("Wszędzie"), () => Strona("easeofaccess-display")) })),
                P("Drukarka nie drukuje", PanelWindows.T("Urządzenia").Znak, Zol, p => Strona("printers")), P("Podłączyć słuchawki", PanelWindows.Sluchawki, Nieb, p => Krag(Srodek(), Tr("Jakie słuchawki?"), new List<(string, Action)> { (Tr("Bez kabla"), () => Strona("bluetooth")), (Tr("Z kablem"), () => Reka(p)) })),
                P("Za jasno albo za ciemno", PanelWindows.Slonce, Zol, Reka), P("Usunąć program", PanelWindows.Kosz, Czer, p => Strona("appsfeatures")),
                P("Komputer działa wolno", PanelWindows.Zegar, Pom, p => Krag(Srodek(), Tr("Od czego zacząć?"), new List<(string, Action)> { (Tr("Uruchom ponownie"), () => Zasilanie(Tr("Uruchomić komputer ponownie?"), Tr("Uruchom ponownie"), "shutdown.exe", "/r /t 0")), (Tr("Co go zajmuje"), () => Strona("=taskmgr.exe")), (Tr("Co rusza z Windows"), () => Strona("startupapps")), (Tr("Miejsce na dysku"), () => Strona("storagesense")) })),
                P("Zmienić hasło", PanelWindows.KluczZ, Fiol, p => Strona("signinoptions")), P("Zmienić tapetę", PanelWindows.Zdjecie, Ziel, p => Strona("personalization-background")), P("Zły czas albo język", PanelWindows.T("Czas i język").Znak, Fiol, p => Temat("Czas i język", p))
            };
        }
    }
}
