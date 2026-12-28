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
                case "planety": return U.RuchDuzych != BezRuchu; case "male": return U.Male > 0; case "obrot": return U.Kula > 0 && (U.ObrotKuli > 0 || U.Kula == Gwiazda.Numer); case "swiatlo": return U.RuchKuli > 0;
                case "tlo": return U.RuchTla > 0 && U.Tlo > 0 && U.Tlo != TloKosmosu.Czarne; case "kosz": return U.Dziura > 0; case "kokpit": return U.Kokpit > 0 || LampkiWlaczone; case "filmy": return U.Filmy < 2;
                case "skok": return U.Skok != Tunel.Wylaczony; case "efekt": return U.Efekt != Efekt.Bez; case "powitanie": return U.Powitanie < 3; default: return U.Kursor > 0 || U.KursorWindows > 0;
            }
        }
        bool WolnoRuszac(string id) => RuchuNieMa ? U.RuchMimo.Contains(id) : !U.RuchBez.Contains(id);
        internal bool Rusza(string id) => WolnoRuszac(id) && MaRuch(id);
        // dopisek przy ustawieniu, gdy wybrany ruch akurat stoi
        string Stoi(string id) => MaRuch(id) && !WolnoRuszac(id) ? Tr(", stoi") : "";

        List<ElementRuchu> WszystkoRuchome()
        {
            void Z(Action a) { a(); Zapisz(); } ImageSource R(string n) => Kolo.Rysunek(n); var bez = new Uklad(); var ws = WszystkieUstawienia(); Action Jak(string pocz) => () => ws.First(x => x.T.StartsWith(Tr(pocz), StringComparison.Ordinal)).A(Srodek()); string brakTla = U.Tlo == 0 || U.Tlo == TloKosmosu.Czarne ? "To tło jest gładkie. Wybierz inne" : null;
            return new List<ElementRuchu>
            {
                new ElementRuchu { Id = "planety", Grupa = "planety", Nazwa = "Planety", Obraz = R("pl-10"), Rodzaj = Tr(Ruchy[U.RuchDuzych]), Zmien = Jak("Ruch planet: "), Domyslny = () => Z(() => U.RuchDuzych = PowolnaOrbita) },
                new ElementRuchu { Id = "male", Grupa = "planety", Nazwa = "Małe planety na orbitach", Obraz = R("r-1"), Rodzaj = Tr(Male[U.Male]), Zmien = Jak("Małe planety: "), Domyslny = () => Z(() => U.Male = bez.Male) },
                new ElementRuchu { Id = "obrot", Grupa = "planety", Nazwa = "Obrót kuli w środku", Obraz = R("kc-" + U.Kula), Rodzaj = Tr(Obroty[U.ObrotKuli]), Brak = U.Kula == 0 ? "Zwykła kula jest gładka. Wybierz inną" : null, Zmien = U.Kula == 0 ? (Action)WybierzKule : WybierzObrot, Domyslny = () => Z(() => U.ObrotKuli = bez.ObrotKuli) },
                new ElementRuchu { Id = "swiatlo", Grupa = "planety", Nazwa = "Światło kuli", Obraz = R(RysunkiKuli[U.RuchKuli]), Rodzaj = Tr(RuchyKuli[U.RuchKuli]), Zmien = Jak("Światło kuli: "), Domyslny = () => Z(() => U.RuchKuli = Blask) },
                new ElementRuchu { Id = "tlo", Grupa = "tlo", Nazwa = "Tło", Obraz = R("t-" + U.Tlo), Rodzaj = brakTla != null ? "" : Tr(RuchTegoTla[RuchTlaNr]), Brak = brakTla, Zmien = brakTla != null ? (Action)ListaTel : WybierzRuchTla, Domyslny = () => Z(() => U.RuchTla = bez.RuchTla) },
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
        // szybki przycisk: gdy część rusza się mimo zatrzymania, jedno kliknięcie nie zgaduje, o co chodzi
        void PrzyciskRuchu()
        {
            if (!RuchuNieMa || !U.RuchMimo.Any(MaRuch)) { WszystkieAnimacje(RuchuNieMa); return; }
            Krag(Srodek(), Tr("Część animacji się rusza"), new List<(string, Action)> { (Tr("Zatrzymaj ponownie wszystkie"), () => WszystkieAnimacje(false)), (Tr("Włącz wszystkie"), () => WszystkieAnimacje(true)), (Tr("Wybierz po kolei"), OtworzRuch) }, true, "ruch-stoj", "ruch-graj", "u-animacje");
        }

        // ---------- okno „Ruch i animacje” ----------
        bool ruchWidac;
        internal void OtworzRuch() { Dzwiek.Graj("menu"); Nakladka(); ruchWidac = true; RysujRuch(); poZamknieciu = () => ruchWidac = false; }
        // po wyborze rodzaju, a także po „Wróć”, z powrotem do tego okna
        void DoZmianyRuchu(ElementRuchu x)
        {
            ZamknijNakladke(); x.Zmien(); if (nakladka.Visibility != Visibility.Visible) { OtworzRuch(); return; } var bylo = poZamknieciu; poZamknieciu = () => { bylo?.Invoke(); Dispatcher.BeginInvoke(new Action(() => { if (nakladka.Visibility != Visibility.Visible && WidacKosmos && !zamyka) OtworzRuch(); }), DispatcherPriority.Background); };
        }
        void RysujRuch()
        {
            const double W = 1180, H = 700, Kw = 540, Rh = 62; nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H)); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c); void Na(FrameworkElement e, double x, double y, bool zPrawej = false) { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
            var l = WszystkoRuchome(); var ruszaja = l.Where(x => x.Brak == null && Rusza(x.Id)).ToList(); int rusza = ruszaja.Count; bool mimo = RuchuNieMa && rusza > 0; Button P(string t, Action a, bool wyb, string opis) { var b = Przycisk(t, 16, a, wyb); b.Height = 44; b.Padding = new Thickness(20, 0, 20, 1); b.ToolTip = Listwa.Dymek(opis); return b; }
            Na(NapisOkna(Tr("Ruch i animacje"), 34, true, Kolo.Mieta, 0), 42, 22); Na(NapisOkna(rusza == 0 ? Tr("Wszystko stoi") : rusza == l.Count(x => x.Brak == null) ? Tr("Wszystko się rusza") : rusza > 6 ? Tr("Stoi: ") + string.Join(", ", l.Where(x => x.Brak == null && !Rusza(x.Id)).Select(x => Tr(x.Nazwa).Split(',')[0].ToLower())) : Tr("Rusza się: ") + string.Join(", ", ruszaja.Select(x => Tr(x.Nazwa).Split(',')[0].ToLower())), 16, false, Kolo.Szary, 0).Jeden(W - 84), 42, 72); var zam = ZamknijOkno(); Na(zam, 36, 26, true);
            var gora = new StackPanel { Orientation = Orientation.Horizontal }; gora.Children.Add(P(Tr("Włącz wszystkie"), () => WszystkieAnimacje(true), false, Tr("Ruszą wszystkie elementy z listy"))); var st = P(Tr(mimo ? "Zatrzymaj ponownie wszystkie" : "Zatrzymaj wszystkie"), () => WszystkieAnimacje(false), false, Tr("Stanie wszystko z listy. Potem możesz włączyć tylko to, co chcesz")).Czynny(rusza > 0); st.Margin = new Thickness(12, 0, 0, 0); gora.Children.Add(st); Na(gora, 42, 620, true); var dol = new[] { 112.0, 112.0 };   // na dole, bo u góry wysuwają się komunikaty
            for (int g = 0; g < _grupyRuchu.Length; g++)
            {
                var m = l.Where(x => x.Grupa == _grupyRuchu[g].id).ToList(); double x0 = g % 2 == 0 ? 42 : W - 42 - Kw, y0 = dol[g % 2], wys = 44 + m.Count * Rh; dol[g % 2] += wys + 14; Na(new Border { Width = Kw, Height = wys, CornerRadius = new CornerRadius(30), Background = Kolo.Wiersz, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }, x0, y0); Na(NapisOkna(Tr(_grupyRuchu[g].nazwa), 18, true, Kolo.Napis, 0), x0 + 22, y0 + 8);
                for (int i = 0; i < m.Count; i++) Na(Wiersz1(m[i]), x0, y0 + 36 + i * Rh);
            }
            Na(NapisOkna(Tr("Zawsze się ruszają: komunikaty, postęp, menu i długie napisy. Pokazują, co się właśnie dzieje, więc nie da się ich zatrzymać."), 14.5, false, Kolo.Szary, 540), 42, 620);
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
