using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🎞 ruch w jednym miejscu (właściciel 2026-12-28: „pogrupuj to inteligentnie, żeby wszystko było jasne”). Jeden wyłącznik na wszystko, a od niego wyjątki: element włączony osobno rusza się mimo zatrzymania reszty, a zatrzymany osobno stoi, choć reszta się rusza.
    // Dotyczy tylko wyglądu. Komunikaty, postęp, menu, przewijane napisy i wszystko, co pokazuje, co się właśnie dzieje, rusza się zawsze i tych ustawień w ogóle nie czyta („tu mówimy o funkcjonalności i czytelności”)
    sealed partial class Okno
    {
        sealed class ElementRuchu { internal string Id, Nazwa, Grupa, Rodzaj, Brak; internal ImageSource Obraz; internal Action Zmien, Domyslny; }
        static readonly (string id, string nazwa)[] _grupyRuchu = { ("planety", "Planety i kula"), ("tlo", "Tło i kosz"), ("kokpit", "Kokpit i filmy"), ("otwieranie", "Otwieranie i efekty") };

        // zatrzymane tutaj albo w całym Windows
        internal bool RuchuNieMa => U.RuchStoi || !SystemParameters.ClientAreaAnimation;
        // czy element ma w ogóle wybrany jakiś ruch
        bool MaRuch(string id)
        {
            switch (id)
            {
                case "planety": return U.RuchDuzych != BezRuchu; case "male": return U.Male > 0; case "obrot": return U.KulaTu > 0 && (U.ObrotKuli > 0 || U.KulaTu == Gwiazda.Numer); case "swiatlo": return U.RuchKuli > 0;
                case "tlo": return U.RuchTla > 0 && U.TloTu > 0 && U.TloTu != TloKosmosu.Czarne; case "kosz": return U.Dziura > 0; case "kokpit": return U.Kokpit > 0 || LampkiWlaczone; case "filmy": return U.Filmy < 2;
                case "skok": return U.Skok != Tunel.Wylaczony; case "efekt": return U.Efekt != Efekt.Bez; case "powitanie": return U.Powitanie < 3; default: return U.Kursor > 0 || U.KursorWindows > 0;
            }
        }
        bool WolnoRuszac(string id) => RuchuNieMa ? U.RuchMimo.Contains(id) : !U.RuchBez.Contains(id);
        internal bool Rusza(string id) => WolnoRuszac(id) && MaRuch(id);
        // dopisek przy ustawieniu, gdy wybrany ruch akurat stoi
        string Stoi(string id) => MaRuch(id) && !WolnoRuszac(id) ? Tr(", stoi") : "";

        List<ElementRuchu> WszystkoRuchome()
        {
            void Z(Action a) { a(); Zapisz(); } ImageSource R(string n) => Kolo.Rysunek(n); var bez = new Uklad(); var ws = WszystkieUstawienia(); Action Jak(string pocz) => () => ws.First(x => x.T.StartsWith(Tr(pocz), StringComparison.Ordinal)).A(Srodek()); string brakTla = U.TloTu == 0 || U.TloTu == TloKosmosu.Czarne ? "To tło jest gładkie. Wybierz inne" : null;
            return new List<ElementRuchu>
            {
                new ElementRuchu { Id = "planety", Grupa = "planety", Nazwa = "Planety", Obraz = R("pl-10"), Rodzaj = Tr(Ruchy[U.RuchDuzych]), Zmien = Jak("Ruch planet: "), Domyslny = () => Z(() => U.RuchDuzych = PowolnaOrbita) },
                new ElementRuchu { Id = "male", Grupa = "planety", Nazwa = "Małe planety na orbitach", Obraz = R("r-1"), Rodzaj = Tr(Male[U.Male]), Zmien = Jak("Małe planety: "), Domyslny = () => Z(() => U.Male = bez.Male) },
                new ElementRuchu { Id = "obrot", Grupa = "planety", Nazwa = "Obrót kuli w środku", Obraz = R("kc-" + U.KulaTu), Rodzaj = NazwaObrotu(), Brak = U.KulaTu == 0 ? "Zwykła kula jest gładka. Wybierz inną" : null, Zmien = U.KulaTu == 0 ? (Action)WybierzKule : WybierzObrot, Domyslny = () => Z(() => U.ObrotKuli = bez.ObrotKuli) },
                new ElementRuchu { Id = "swiatlo", Grupa = "planety", Nazwa = "Światło kuli", Obraz = R(RysunkiKuli[U.RuchKuli]), Rodzaj = Tr(RuchyKuli[U.RuchKuli]), Zmien = Jak("Światło kuli: "), Domyslny = () => Z(() => U.RuchKuli = Blask) },
                new ElementRuchu { Id = "tlo", Grupa = "tlo", Nazwa = "Tło", Obraz = R("t-" + U.TloTu), Rodzaj = brakTla != null ? "" : Tr(RuchTegoTla[RuchTlaNr]), Brak = brakTla, Zmien = brakTla != null ? (Action)ListaTel : WybierzRuchTla, Domyslny = () => Z(() => U.RuchTla = bez.RuchTla) },
                new ElementRuchu { Id = "kosz", Grupa = "tlo", Nazwa = "Czarna dziura, czyli kosz", Obraz = R("kosz:3:1"), Rodzaj = Tr(Dziury[U.Dziura]), Brak = U.Dziura == 0 ? "Czarna dziura jest schowana" : null, Zmien = Jak("Czarna dziura: ") },
                new ElementRuchu { Id = "kokpit", Grupa = "kokpit", Nazwa = "Kokpit i lampki", Obraz = ObrazKokpitu(U.Kokpit), Rodzaj = Tr(Kokpity[U.Kokpit]), Brak = !MaRuch("kokpit") ? "Kokpit jest wyłączony" : null, Zmien = WybierzKokpit },
                new ElementRuchu { Id = "filmy", Grupa = "kokpit", Nazwa = "Filmy w kulach", Obraz = R("kino"), Rodzaj = Tr(JakieFilmy[U.Filmy]), Zmien = Jak("Filmy w kulach: "), Domyslny = () => UstawFilmy(0) },
                new ElementRuchu { Id = "skok", Grupa = "otwieranie", Nazwa = "Tunel przy otwieraniu", Obraz = R("zagiecie"), Rodzaj = Tr(Tunel.Nazwy[U.Skok]), Brak = Tunel.Karta() ? null : "Karta graficzna jest na to za słaba", Zmien = WybierzSkok, Domyslny = () => Z(() => U.Skok = bez.Skok) },
                new ElementRuchu { Id = "efekt", Grupa = "otwieranie", Nazwa = "Planeta pod kursorem", Obraz = R("e-iskra"), Rodzaj = Tr(Efekt.Nazwy[U.Efekt]), Zmien = Jak("Planeta pod kursorem: "), Domyslny = () => Z(() => U.Efekt = bez.Efekt) },
                new ElementRuchu { Id = "kursor", Grupa = "otwieranie", Nazwa = "Kursor", Obraz = R("k-" + Math.Max(U.Kursor, U.KursorWindows)), Rodzaj = Tr(KursorOrbita.Nazwy[Math.Max(U.Kursor, U.KursorWindows)]), Brak = !MaRuch("kursor") ? "Kursor jest zwykły. Wybierz inny" : null, Zmien = Jak("Kursor w Orbicie: ") },
                new ElementRuchu { Id = "powitanie", Grupa = "otwieranie", Nazwa = "Powitanie przy starcie", Obraz = R("u-powitanie"), Rodzaj = Tr(Powitania[U.Powitanie]), Zmien = Jak("Powitanie: "), Domyslny = () => Z(() => U.Powitanie = 0) },
            };
        }
        // co się rusza: do przycisku, ustawień i „Jak myśli Orbit”
        string StanRuchu()
        {
            if (!RuchuNieMa) return Tr(U.RuchBez.Any(MaRuch) ? "włączone, część stoi" : "włączone"); return Tr(U.RuchMimo.Any(MaRuch) ? "zatrzymane, część się rusza" : "zatrzymane");
        }

        // ---------- zmiany ----------
        void PrzelaczRuch(ElementRuchu x)
        {
            if (x.Brak != null) { DoZmianyRuchu(x); return; }
            if (Rusza(x.Id)) { U.RuchMimo.Remove(x.Id); if (!RuchuNieMa) U.RuchBez.Add(x.Id); } else { if (!MaRuch(x.Id)) x.Domyslny?.Invoke(); PozwolNaRuch(x.Id); } Dzwiek.Graj("odlozenie"); PoZmianieRuchu(); Zrobione(Tr(x.Nazwa), Tr(Rusza(x.Id) ? "Rusza się" : "Stoi"));
        }
        void PozwolNaRuch(string id) { U.RuchBez.Remove(id); if (RuchuNieMa && !U.RuchMimo.Contains(id)) U.RuchMimo.Add(id); }
        // wybór rodzaju ruchu gdziekolwiek w ustawieniach: skoro ktoś go wybrał, ma się ruszać, także gdy reszta stoi
        void WybranyRuch(string id) { if (MaRuch(id)) PozwolNaRuch(id); else { U.RuchMimo.Remove(id); U.RuchBez.Remove(id); } PoZmianieRuchu(); }
        void PoZmianieRuchu() { Zapisz(); KursorOrbita.Zywe = Rusza("kursor"); BlaskPrzyciskow.Stoi = RuchuNieMa; if (!Rusza("filmy")) FilmyStoja(); if (Rusza("tlo") && !TloRusza) UstawTlo(); RuszKokpit(); dolny.Buduj(); Rysuj(null, false); if (ruchWidac) RysujRuch(); }
        void WszystkieAnimacje(bool tak)
        {
            U.RuchStoi = !tak; U.RuchMimo.Clear(); U.RuchBez.Clear(); PoZmianieRuchu(); PamietajPotem();
            if (tak) RuchWlaczony(); else MeldujZmiane(Meldunki.Gotowe, Tr("Ruch zatrzymany"), Tr("Komunikaty i postęp widać dalej"), Tr("Włącz"), () => WszystkieAnimacje(true));
        }
        // cztery profile (makieta właściciela 2026-12-28): każdy następny dokłada ruch do poprzedniego. Minimalne to drobiazgi, które rysują się tylko przy myszy; średnie bez tego, co przerysowuje cały ekran bez przerwy: tła, światła kuli, kokpitu i małych planet
        static readonly (string nazwa, string opis, string rysunek)[] Profile = { ("Wyłączone", "Kosmos stoi nieruchomo", "ruch-stoj"), ("Minimalne", "Kursor, planeta pod nim i powitanie", "e-iskra"), ("Średnie", "Także planety, czarna dziura, tunel i filmy", "r-2"), ("Pełne", "Także słońce, tło, kokpit i małe planety", "kc-7") };
        // kokpit włącza tylko użytkownik, więc bez niego opis o nim nie mówi (właściciel 2026-12-25: „ustawiłem, jak zaproponował, kokpitu nie ma”)
        string OpisProfilu(int nr) => Tr(nr == 3 && U.Kokpit == 0 ? "Także słońce, tło i małe planety" : Profile[nr].opis);
        static readonly Dictionary<string, int> _odProfilu = new Dictionary<string, int> { ["kursor"] = 1, ["efekt"] = 1, ["powitanie"] = 1, ["planety"] = 2, ["obrot"] = 2, ["kosz"] = 2, ["filmy"] = 2, ["skok"] = 2 };
        // płonące słońce to najcięższy ruch, więc należy dopiero do pełnego; inne kule obracają się już w średnim
        static bool WProfilu(string id, int nr, int kula) => nr >= (id == "obrot" && kula == Gwiazda.Numer ? 3 : _odProfilu.TryGetValue(id, out int od) ? od : 3);
        // który profil jest teraz; -1 = własny wybór. Czego na tym komputerze nie da się ruszyć, to się nie liczy
        int ProfilRuchu() { var l = WszystkoRuchome().Where(x => x.Brak == null).ToList(); for (int i = 0; i < Profile.Length; i++) if (l.All(x => Rusza(x.Id) == WProfilu(x.Id, i, U.KulaTu))) return i; return -1; }
        // rodzaje ruchu wybrane wcześniej zostają; rzecz z ruchem „wyłączonym” dostaje domyślny, bo inaczej profil nic by jej nie zmienił
        void UstawProfilRuchu(int nr)
        {
            int kula = U.KulaTu; Dobierz(U, nr); if (U.KulaTu != kula) KulaCentralna.Zapomnij(); foreach (var x in WszystkoRuchome()) if (WProfilu(x.Id, nr, U.KulaTu) && x.Brak == null && !MaRuch(x.Id)) x.Domyslny?.Invoke();
            Dzwiek.Graj("odlozenie"); PoZmianieRuchu(); MeldujZmiane(Meldunki.Gotowe, Tr("Ruch i animacje: ") + Tr(Profile[nr].nazwa).ToLower(), OpisProfilu(nr));
        }
        static readonly string[] _ruchome = { "planety", "male", "obrot", "swiatlo", "tlo", "kosz", "kokpit", "filmy", "skok", "efekt", "kursor", "powitanie" };
        // sam zapis profilu w ustawieniach, także tych, które dopiero mają wejść (Przywróć domyślne); pełny ma w środku słońce
        internal static void Dobierz(Uklad u, int nr)
        {
            if (nr == 3) u.KulaTu = Gwiazda.Numer; u.RuchStoi = nr < 2; bool stoi = u.RuchStoi || !SystemParameters.ClientAreaAnimation; u.RuchMimo.Clear(); u.RuchBez.Clear(); foreach (var id in _ruchome) if (WProfilu(id, nr, u.KulaTu) == stoi) (stoi ? u.RuchMimo : u.RuchBez).Add(id);
        }
        // ---------- okno „Ruch i animacje” ----------
        bool ruchWidac;
        internal void OtworzRuch() { Dzwiek.Graj("menu"); Nakladka(); ruchWidac = true; RysujRuch(); if (ten == null) PoznajKomputer(() => { if (ruchWidac) RysujRuch(); }); poZamknieciu = () => ruchWidac = false; }
        // po wyborze rodzaju, a także po „Wróć”, z powrotem do tego okna
        void DoZmianyRuchu(ElementRuchu x)
        {
            ZamknijNakladke(); x.Zmien(); if (nakladka.Visibility != Visibility.Visible) { OtworzRuch(); return; } var bylo = poZamknieciu; poZamknieciu = () => { bylo?.Invoke(); Dispatcher.BeginInvoke(new Action(() => { if (nakladka.Visibility != Visibility.Visible && WidacKosmos && !zamyka) OtworzRuch(); }), DispatcherPriority.Background); };
        }
        void RysujRuch()
        {
            const double W = 1260, H = 822, Kw = 578, Rh = 54; nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H), true); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); void Na(FrameworkElement e, double x, double y, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            var l = WszystkoRuchome(); var ruszaja = l.Where(x => x.Brak == null && Rusza(x.Id)).ToList(); int rusza = ruszaja.Count;
            Na(NapisOkna(Tr("Ruch i animacje"), 34, true, Kolo.Mieta, 0), 42, 22); Na(NapisOkna(rusza == 0 ? Tr("Wszystko stoi") : rusza == l.Count(x => x.Brak == null) ? Tr("Wszystko się rusza") : rusza > 6 ? Tr("Stoi: ") + string.Join(", ", l.Where(x => x.Brak == null && !Rusza(x.Id)).Select(x => Tr(x.Nazwa).Split(',')[0].ToLower())) : Tr("Rusza się: ") + string.Join(", ", ruszaja.Select(x => Tr(x.Nazwa).Split(',')[0].ToLower())), 16, false, Kolo.Szary, 0).Jeden(W - 84), 42, 72); var zam = ZamknijOkno(); Na(zam, 36, 26, true);
            int prof = ProfilRuchu(), pasuje = ten == null || ten.Karta == "" ? -1 : ten.Moc; for (int i = 0; i < Profile.Length; i++)
            {
                int nr = i; var (na1, _, rys) = Profile[i]; var opis = OpisProfilu(i); bool on = i == prof; double sr = 42 + 138 + i * 300; var k = new Kolo(100, Kolo.TloMenu, on ? Kolo.Mieta : Kolo.Linia, on ? 4 : 1) { ToolTip = Listwa.Dymek(Tr(na1) + "\n" + opis + (i == 3 ? "\n" + Tr("Najmniej: osobna karta graficzna albo grafika jak w Ryzen 7 5825U") : "")) }; k.Sama(Kolo.Rysunek(rys), Tr(na1), 56); System.Windows.Automation.AutomationProperties.SetItemStatus(k, on ? Tr("wybrane") : ""); k.Click += (s, e) => UstawProfilRuchu(nr); k.Postaw(c, new Point(sr, 164));
                var op = new StackPanel { Width = 284, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand }; foreach (var t in new[] { Kolo.T(Tr(na1), 18.5, FontWeights.Bold, on ? Kolo.Mieta : Kolo.Napis), Kolo.T(opis, 13.5, FontWeights.Normal, Kolo.Szary), i == pasuje ? Kolo.T(Tr("Najlepsze dla tego komputera"), 13.5, FontWeights.Bold, Kolo.Mieta) : null }.Where(t => t != null)) { t.TextAlignment = TextAlignment.Center; op.Children.Add(t); } op.MouseLeftButtonUp += (s, e) => UstawProfilRuchu(nr); Na(op, sr - 142, 222);
            }
            var dol = new[] { 312.0, 312.0 };
            for (int g = 0; g < _grupyRuchu.Length; g++)
            {
                var m = l.Where(x => x.Grupa == _grupyRuchu[g].id).ToList(); double x0 = g % 2 == 0 ? 42 : W - 42 - Kw, y0 = dol[g % 2], wys = 44 + m.Count * Rh; dol[g % 2] += wys + 14; Na(new Border { Width = Kw, Height = wys, CornerRadius = new CornerRadius(30), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }, x0, y0); Na(NapisOkna(Tr(_grupyRuchu[g].nazwa), 18, true, Kolo.Napis, 0), x0 + 22, y0 + 8);
                for (int i = 0; i < m.Count; i++) Na(Wiersz1(m[i]), x0, y0 + 37 + i * Rh);
            }
            Na(NapisOkna(Tr("Zawsze się ruszają: komunikaty, postęp, menu i długie napisy. Pokazują, co się właśnie dzieje, więc nie da się ich zatrzymać."), 14.5, false, Kolo.Szary, 0).Jeden(W - 84), 42, 772);
            FrameworkElement Wiersz1(ElementRuchu x)
            {
                bool tak = Rusza(x.Id); var w = new Grid { Width = Kw, Height = Rh }; w.Children.Add(new Image { Source = x.Obraz, Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(22, 0, 0, 0), Opacity = tak ? 1 : 0.55 });
                var pr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) }; var zm = Przycisk(Tr("Zmień"), 14, () => DoZmianyRuchu(x), false); zm.Height = 38; zm.ToolTip = Listwa.Dymek(Tr("Wybierz inny rodzaj")); System.Windows.Automation.AutomationProperties.SetName(zm, Tr("Zmień") + ": " + Tr(x.Nazwa)); pr.Children.Add(zm);
                if (x.Brak == null) { var s = Przycisk("", 14, () => PrzelaczRuch(x), tak); var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(new Image { Source = PanelWindows.Obraz(tak ? ZnakGraj : "M8,5 V19 M16,5 V19", tak ? Ziel : 0xFFB5A6FF), Width = 18, Height = 18, Margin = new Thickness(0, 0, 7, 0) }); var na = Kolo.T(Tr(tak ? "Rusza się" : "Stoi"), 14, FontWeights.Bold, tak ? Kolo.Mieta : Kolo.Szary); na.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(na); s.Content = sp; s.Width = 122; s.Height = 38; s.Margin = new Thickness(8, 0, 0, 0); s.ToolTip = Listwa.Dymek(Tr(tak ? "Kliknij, żeby zatrzymać" : "Kliknij, żeby się ruszało")); System.Windows.Automation.AutomationProperties.SetName(s, Tr(x.Nazwa) + ": " + Tr(tak ? "Rusza się" : "Stoi")); pr.Children.Add(s); }
                w.Children.Add(pr); pr.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double wolne = Kw - 72 - pr.DesiredSize.Width - 28; var op = new StackPanel { Width = wolne, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(72, 0, 0, 0) }; op.Children.Add(NapisOkna(Tr(x.Nazwa), 16.5, true, Kolo.Napis, 0).Jeden(wolne)); op.Children.Add(NapisOkna(x.Brak != null ? Tr(x.Brak) : Duza(x.Rodzaj), 13.5, false, Kolo.Szary, 0).Jeden(wolne)); w.Children.Add(op); return w;
            }
            NaSrodek(kap, W, H); zam.Focus();
        }

        // ---------- komunikat po każdej zmianie ustawienia ----------
        // właściciel 2026-12-28: „jak użytkownik zmienia jakiekolwiek ustawienie, żeby wiedział, co zmienił”. Zamiast dopisywać go do każdego przycisku, porównujemy to, co pokazują ustawienia, przed zapisem i po nim. Kilka szybkich zmian daje jeden komunikat, najnowszy
        internal const string KluczUst = "ustawienie"; Dictionary<string, string> ustBylo; string ustWartosci; DispatcherTimer ustZ; string powiedziane = ""; int powiedzianeO; bool ustMaSwoj;
        // zależą też od komputera, a nie tylko od wyboru; ich zmiana ma własny komunikat
        static readonly string[] _samoSieZmienia = { "Start z Windows: ", "Drugi ekran: ", "Usunięte z listy: ", "Pliki robocze: ", "Ukryte planety: " };
        Dictionary<string, string> UstawieniaTeraz() { var d = new Dictionary<string, string>(); foreach (var p in WszystkieUstawienia()) { int i = p.T.IndexOf(": ", StringComparison.Ordinal); if (i > 0) d[p.T.Substring(0, i)] = p.T.Substring(i + 2); } foreach (var k in _samoSieZmienia) d.Remove(Tr(k).TrimEnd(' ', ':')); return d; }
        void PamietajUstawienia() { ustBylo = UstawieniaTeraz(); ustWartosci = ZapisaneUstawienia.Wybory(U); }
        void ZmienioneUstawienie()
        {
            if (ustBylo == null || zamyka) return; if (ustZ == null) { ustZ = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(350) }; ustZ.Tick += Dziennik.Pewnie(MeldujUstawienie); } ustZ.Stop(); ustZ.Start();
        }
        // ważna czynność użytkownika: co się stało i z czym; zawsze tylko najnowsza, żeby komunikaty nie stały w kolejce
        void MeldujZmiane(Meldunki r, string t, string o, string guzik = null, Action a = null) { PamietajPotem(); BezMeldunku(KluczUst); Melduj(r, t, o, guzik, a, klucz: KluczUst); }
        void Zrobione(string kto, string co) => MeldujZmiane(Meldunki.Gotowe, kto, Duza(co.Trim()));
        // z jednego zdania: „W ulubionych: Zdjęcia” albo „Księżyc gotowy. Kliknij, co ma na nim być.”
        void Zrobione(string zdanie) { int i = zdanie.IndexOf(": ", StringComparison.Ordinal), j = zdanie.IndexOf(". ", StringComparison.Ordinal); int k = i > 0 && (j < 0 || i < j) ? i : j; if (k < 0) Zrobione(zdanie.TrimEnd('.'), ""); else Zrobione(zdanie.Substring(0, k), zdanie.Substring(k + 2)); }
        // czynność z własnym komunikatem: ten o ustawieniu już się nie pokaże, ale porównanie zaczyna się od nowego stanu
        void PamietajPotem() { ustMaSwoj = true; ZmienioneUstawienie(); }
        void MeldujUstawienie()
        {
            ustZ.Stop(); bool swoj = ustMaSwoj; ustMaSwoj = false; if (zamyka) return; var w0 = ZapisaneUstawienia.Wybory(U); if (w0 == ustWartosci) return; ustWartosci = w0; var teraz = UstawieniaTeraz(); var inne = teraz.Where(x => ustBylo.TryGetValue(x.Key, out var b) && b != x.Value).ToList(); ustBylo = teraz; if (inne.Count > 1) inne.RemoveAll(x => x.Key == Tr("Ruch i animacje"));   // to tylko zbiorczy stan
            if (inne.Count == 0 || swoj) return;   // czynność ma już swój dokładniejszy komunikat
            string dopisek = unchecked(Environment.TickCount - powiedzianeO) < 900 && !inne.Any(x => powiedziane.IndexOf(x.Value, StringComparison.CurrentCultureIgnoreCase) >= 0) ? powiedziane : ""; string t = inne.Count == 1 ? inne[0].Key : Tr("Zmienione ustawienia: ") + inne.Count, o = inne.Count == 1 ? inne[0].Value + (dopisek == "" ? "" : " · " + dopisek) : string.Join(", ", inne.Select(x => x.Key));
            BezMeldunku(KluczUst); Melduj(Meldunki.Gotowe, t, Duza(o), klucz: KluczUst);
        }
    }

    static class DoRuchu
    {
        // jeden wiersz; za długi się przewija
        internal static Przewijany Jeden(this TextBlock t, double w) { t.TextAlignment = TextAlignment.Left; t.HorizontalAlignment = HorizontalAlignment.Left; t.TextWrapping = TextWrapping.NoWrap; return new Przewijany(t, w) { HorizontalAlignment = HorizontalAlignment.Left }; }
    }
}
