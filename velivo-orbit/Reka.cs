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

        void CzytajReke() { var dla = w; Sterowanie.Czytaj(s => Dispatcher.BeginInvoke(new Action(() => { if (w != dla || pole.Children.OfType<Pokretlo>().Any(p => p.Kreci)) return; reka = s; Rysuj(null, false); }))); }
        // po zmianie: komunikat tylko z tego, co odpowiedział Windows
        Action<bool> Skutek(string ok, string strona) => t => Dispatcher.BeginInvoke(new Action(() => { if (t) { Powiedz(ok); if (w.T == Typ.Reka) CzytajReke(); } else { Powiedz(Tr("Windows nie pozwolił zmienić tego stąd. Otwieram ustawienia, tam to zmienisz")); Strona(strona); } }));
        void Strona(string s) { if (s[0] == '*') { NaszaStrona(s); return; } var c = PanelWindows.Polecenie(s); Puszczaj(c.co, Tr("Panel sterowania"), false, c.arg); }

        // Wi-Fi i Bluetooth z „Pod ręką” i z szybkich przycisków; stan < 0 = nie ma takiego urządzenia, więc jego strona
        void PrzelaczRadio(bool wifi, int stan)
        {
            if (stan < 0) { Strona(wifi ? "network-status" : "bluetooth"); return; }
            if (wifi) { if (stan == 0) Sterowanie.WiFi(true, Skutek(Tr("Wi-Fi włączone"), "network-wifi")); else Pytanie(Tr("Wyłączyć Wi-Fi? Komputer może stracić internet."), Tr("Wyłącz"), () => Sterowanie.WiFi(false, Skutek(Tr("Wi-Fi wyłączone"), "network-wifi"))); }
            else if (stan == 0) Sterowanie.Bluetooth(true, Skutek(Tr("Bluetooth włączony"), "bluetooth")); else Pytanie(Tr("Wyłączyć Bluetooth? Rozłączy się mysz, klawiatura i słuchawki, które go używają."), Tr("Wyłącz"), () => Sterowanie.Bluetooth(false, Skutek(Tr("Bluetooth wyłączony"), "bluetooth")));
        }

        // długa nazwa bez stanu: ostatnie słowo w osobnym wierszu, żeby zmieściła się w kółku
        static string Lamana(string t) { int i = t.LastIndexOf(' '); return i < 0 ? t : t.Substring(0, i) + "\n" + t.Substring(i + 1); }
        void RysujReke(double W, double H)
        {
            bool nowe = rekaDla != w; if (nowe) { rekaDla = w; reka = new Sterowanie.Stan(); CzytajReke(); }
            bool szeroko = W > H * 1.15; double D = szeroko ? Math.Min(H * 0.48, W * 0.27) : Math.Min(W * 0.46, H * 0.28), m = D * (szeroko ? 0.68 : 0.78), k = szeroko ? Math.Min(H * 0.185, W / 10.2) : Math.Min(W / 5.6, H * 0.118), n = szeroko ? Math.Min(H * 0.15, m * 0.6) : Math.Min(W * 0.19, H * 0.1);
            Point g = szeroko ? new Point(W / 2, H * 0.4) : new Point(W / 2, H * 0.2), l = szeroko ? new Point(W * 0.2, H * 0.45) : new Point(W * 0.27, H * 0.53), p = szeroko ? new Point(W * 0.8, H * 0.45) : new Point(W * 0.73, H * 0.53);
            void P(Pokretlo x, Point c, int nr) { Canvas.SetLeft(x, c.X - x.Width / 2); Canvas.SetTop(x, c.Y - x.Height / 2); pole.Children.Add(x); if (nowe) x.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = TimeSpan.FromMilliseconds(nr * 70), FillBehavior = FillBehavior.Stop }); }
            var gl = new Pokretlo(D, 100, 5, reka.Cisza ? 0 : reka.Glosnosc, PanelWindows.Barwa(Pom), PanelWindows.Obraz(PanelWindows.T("Dźwięk")), Tr("Głośność"), v => v.ToString(), reka.Glosnosc >= 0, reka.Gotowy ? Tr("Nie widzę głośników") : Tr("Chwileczkę…")); gl.Zmiana += (v, koniec) => { reka.Glosnosc = v; reka.Cisza = false; Sterowanie.Glosnosc(v); if (koniec) Dzwiek.Graj("wiecej", v / 21); }; P(gl, g, 0);
            var ja = new Pokretlo(m, 100, 10, reka.Jasnosc, PanelWindows.Barwa(Zol), PanelWindows.Obraz(PanelWindows.Slonce, Zol), Tr("Jasność"), v => v.ToString(), reka.Jasnosc >= 0, reka.Gotowy ? Tr("Ten monitor ma ją na swoich przyciskach") : Tr("Chwileczkę…")); ja.Zmiana += (v, koniec) => { reka.Jasnosc = v; Sterowanie.Jasnosc(v); }; P(ja, l, 1);
            var wi = new Pokretlo(m, 2, 1, U.Wielkosc, PanelWindows.Barwa(Nieb), PanelWindows.Obraz(PanelWindows.Litery, Nieb), Tr("Planety i litery"), v => Tr(new[] { "małe", "średnie", "duże" }[v]), true, null); wi.Zmiana += (v, koniec) => { U.Wielkosc = v; if (koniec) Zapisz(); }; P(wi, p, 2);

            var kola = new List<Kolo>(); Kolo Dodaj(double d, Point c, bool jest, Action a) { var x = new Kolo(d, Kolo.TloProgram, jest ? Kolo.Mieta : Kolo.Linia, jest ? 3 : 1); x.Postaw(pole, c); x.Click += (s, e) => a(); kola.Add(x); return x; }
            // powrót po prawej, prosto nad drążkiem „Pod ręką” w Sterach; ustawienia po lewej (właściciel 2026-12-25)
            Point naL = szeroko ? new Point(l.X, n / 2 + 4) : new Point(n / 2 + 8, n / 2 + 8), naP = szeroko ? new Point(p.X, n / 2 + 4) : new Point(W - n / 2 - 8, n / 2 + 8);
            bool doProg = rekaWraca != IntPtr.Zero && przestrzen != null && przestrzen.Ostatni == rekaWraca; var po = Dodaj(n, naP, true, () => { if (doProg) { var h = rekaWraca; DoSrodka(); Win.Pokaz(h); przestrzen.Pokaz(h); } else DoSrodka(); }).Sam(doProg ? Tr("Wróć do programu") : Tr("Początek"), Math.Max(12, n * 0.15)); poczatek = po; Dodaj(n, naL, false, () => { if (droga.Count > 0 && droga.Peek().T == Typ.Ustawienia) Wstecz(); else Ustawienia(naL); }).Sam(Tr("Więcej ustawień"), Math.Max(12, n * 0.15));
            var r = new List<(string t, string s, string z, uint b, bool jest, Action a)>(); string Wl(int v) => v < 0 ? Tr(reka.Gotowy ? "brak" : "…") : Tr(v == 1 ? "włączone" : "wyłączone");
            r.Add(("Wi-Fi", Wl(reka.WiFi), PanelWindows.T("Internet i sieć").Znak, Ziel, reka.WiFi == 1, () => { if (reka.Gotowy) PrzelaczRadio(true, reka.WiFi); }));
            r.Add(("Bluetooth", Wl(reka.Bluetooth), PanelWindows.Bt, Nieb, reka.Bluetooth == 1, () => { if (reka.Gotowy) PrzelaczRadio(false, reka.Bluetooth); }));
            r.Add((Tr("Dźwięk słychać w"), reka.Wyjscie == "" ? Tr(reka.Gotowy ? "brak" : "…") : reka.Wyjscie, PanelWindows.Sluchawki, Pom, reka.Wyjscie != "", () => { if (reka.Wyjscia.Count == 0) { Strona("sound"); return; } Wybierz(Tr("Gdzie ma być słychać?"), reka.Wyjscia.FindIndex(x => x.nazwa == reka.Wyjscie), reka.Wyjscia.Select(x => (x.nazwa, (Action)(() => Sterowanie.Wyjscie(x.id, Skutek(Tr("Dźwięk słychać teraz w: ") + x.nazwa, "sound"))))).ToList(), reka.Wyjscia.Select(x => new[] { "słuchaw", "headph", "headset", "buds" }.Any(q => x.nazwa.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ? "o-sluchawki" : "o-glos").ToArray()); }));
            r.Add((Tr("Nocne światło"), Tr("ustaw"), PanelWindows.Noc, Fiol, false, () => Strona("nightlight")));
            r.Add((Tr("Drukarka"), reka.Drukarka == "" ? Tr(reka.Gotowy ? "brak" : "…") : reka.Drukarka, PanelWindows.T("Urządzenia").Znak, Zol, reka.Drukarka != "", () => Strona("printers")));
            string Minuty(int v) => v == 0 ? Tr("nigdy") : v < 60 ? v + " min" : (v / 60.0).ToString("0.#") + Tr(" godz.");
            r.Add((Tr("Zasypia po"), reka.Sen < 0 ? Tr(reka.Gotowy ? "ustaw" : "…") : Minuty(reka.Sen), PanelWindows.T("Zasilanie").Znak, Ziel, reka.Sen > 0, () => Wybierz(Tr("Po ilu minutach ma zasypiać?"), Array.IndexOf(new[] { 5, 15, 30, 60, 120, 0 }, reka.Sen), new[] { 5, 15, 30, 60, 120, 0 }.Select(v => (Minuty(v), (Action)(() => Sterowanie.Zasypianie(v, Skutek(v == 0 ? Tr("Komputer nie będzie sam zasypiał") : Tr("Komputer zaśnie po: ") + Minuty(v), "powersleep"))))).ToList(), "o-zegar", "o-zegar", "o-zegar", "o-zegar", "o-zegar", "p-slonce")));
            r.Add((Tr("Powiadomienia"), Tr("pokaż"), "M6,17 V11 A6,6 0 0 1 18,11 V17 L20,19 H4 Z M10,21.5 H14 M12,5 V3", Zol, false, OtworzPowiadomienia));
            r.Add((Tr("Programy w dalekiej galaktyce"), "", TloZnak, Nieb, false, ProgramyWTle));
            // zapis wyglądu Orbita pod własną nazwą także stąd (właściciel 2026-12-27: „to też powinno być pod ręką”)
            var moj = ZapisaneUstawienia.Lista().FirstOrDefault(z => z.Id == U.Zestaw); r.Add((Tr("Moje ustawienia"), moj?.Nazwa ?? Tr("zapisz"), "M5,4 H16 L20,8 V20 H4 V5 A1,1 0 0 1 5,4 M8,4 V9 H15 V4 M7.5,20 V14 H16.5 V20", Fiol, moj != null, () => ZapiszPodReka(moj))); r.Add((Tr("Przywróć domyślne"), Tr("jak na początku"), "M5,12 A7,7 0 1 0 7.5,6.6 M4,4 L7.5,6.6 L4.5,10", Nieb, false, PrzywrocDomyslne));
            for (int i = 0; i < r.Count; i++) { var x = r[i]; int wR = i < 5 ? 5 : r.Count - 5; var c = szeroko ? new Point(W * (0.5 + (i - (r.Count - 1) / 2.0) * Math.Min(0.12, 1.0 / (r.Count + 0.6))), H - k / 2 - 8) : new Point(W * (0.5 + (i % 5 - (wR - 1) / 2.0) * 0.195), H - k * (1.62 - i / 5 * 1.1) - 6); var q = Dodaj(k, c, x.jest, x.a).Tresc(PanelWindows.Obraz(x.z, x.b), x.s == "" ? Lamana(x.t) : x.t + "\n" + x.s, k * 0.27, Math.Max(11.5, k * 0.095), k * 0.8, 3); q.ToolTip = Listwa.Dymek(x.s == "" ? x.t : x.t + ": " + x.s); if (nowe) q.Wplyn(g, false, i * 20); }
        }

        List<Punkt> PunktyProblemu()
        {
            Punkt P(string t, Action<Point> a) => new Punkt { T = Tr(t), Obraz = ObrazPanelu(t), A = a }; void Reka(Point p) => Wejdz(new Widok { T = Typ.Reka, Tytul = Tr("Pod ręką") }, p); void Temat(string n, Point p) => Wejdz(new Widok { T = Typ.Temat, Id = n, Tytul = Tr(n) }, p);
            return new List<Punkt>
            {
                P("Jest za cicho", Reka), P("Nie ma internetu", p => Temat("Internet i sieć", p)),
                P("Za małe litery", p => Krag(Srodek(), Tr("Gdzie za małe?"), new List<(string, Action)> { (Tr("Tutaj, w Orbicie"), () => Reka(p)), (Tr("Wszędzie"), () => Strona("easeofaccess-display")) })),
                P("Drukarka nie drukuje", p => Strona("printers")), P("Podłączyć słuchawki", p => Krag(Srodek(), Tr("Jakie słuchawki?"), new List<(string, Action)> { (Tr("Bez kabla"), () => Strona("bluetooth")), (Tr("Z kablem"), () => Reka(p)) })),
                P("Za jasno albo za ciemno", Reka), P("Usunąć program", p => Strona("appsfeatures")),
                P("Komputer działa wolno", p => Krag(Srodek(), Tr("Od czego zacząć?"), new List<(string, Action)> { (Tr("Uruchom ponownie"), () => Zasilanie(Tr("Uruchomić komputer ponownie?"), Tr("Uruchom ponownie"), "shutdown.exe", "/r /t 0")), (Tr("Co go zajmuje"), () => Strona("=taskmgr.exe")), (Tr("Co rusza z Windows"), () => Strona("startupapps")), (Tr("Miejsce na dysku"), () => Strona("storagesense")) })),
                P("Zmienić hasło", p => Strona("signinoptions")), P("Zmienić tapetę", p => Strona("personalization-background")), P("Zły czas albo język", p => Temat("Czas i język", p))
            };
        }
    }
}
