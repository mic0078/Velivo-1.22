using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌙 dwa przezroczyste półksiężyce przy kuli głównego Kosmosu (makiety zatwierdzone przez właściciela 2026-12-29): po lewej otwarte programy z przełączaniem pulpitów, po prawej „Może teraz”. Pierwsza warstwa to ikony, druga, zewnętrzna, mówi, co to jest.
    // Sama cienka obwódka bez tła, więc widać gwiazdy i płomienie Słońca. Gdy obok kuli nie ma na nie miejsca (mały ekran), nie ma ich wcale, a „Może teraz” wraca pod zegar
    sealed partial class Okno
    {
        const double KatK = 40, KatO = 27; Canvas ksiezyce; Point ksC; double ksR, ksS; string ksStan = ""; readonly Dictionary<IntPtr, Point> ksGdzie = new Dictionary<IntPtr, Point>();
        double GrubK(double a) => 46 * ksS * Math.Pow(Math.Max(0, Math.Cos(a / KatK * Math.PI / 2)), 0.55); double GrubO(double a) => 25 * ksS * Math.Pow(Math.Max(0, Math.Cos(a / KatO * Math.PI / 2)), 0.5);
        // a rośnie po lewej w górę, po prawej w dół
        Point NaKrzywej(bool lewy, double a, double r) { double k = (lewy ? 180 + a : a) * Math.PI / 180; return new Point(ksC.X + r * Math.Cos(k), ksC.Y + r * Math.Sin(k)); }

        void Polksiezyce(Point c, double d, List<Kolo> kola)
        {
            ksiezyce = null; ksStan = ""; ksC = c; ksS = Math.Max(0.72, Math.Min(1.25, d / 612)); ksR = d / 2 + 7 * ksS; if (ObaTeraz && polowa < 0 || d < 340) { ksGdzie.Clear(); return; }
            foreach (var lewy in new[] { true, false }) for (double a = -KatK; a <= KatK; a += 4) { var p = NaKrzywej(lewy, a, ksR + GrubK(a) + (Math.Abs(a) < KatO ? GrubO(a) : 0)); if (p.X < 4 || p.X > pole.ActualWidth - 4 || kola.Any(k => !k.Srodkowe && (p - k.Srodek).Length < k.D / 2 + 3)) { ksGdzie.Clear(); return; } }
            ksiezyce = new Canvas(); Panel.SetZIndex(ksiezyce, 3); pole.Children.Add(ksiezyce); RysujKsiezyce();
        }
        bool SaKsiezyce => ksiezyce != null;
        // kula czarnej dziury szuka miejsca poza nimi
        IEnumerable<(Point, double)> ZajeteKsiezycami() { if (ksiezyce != null) foreach (var lewy in new[] { true, false }) for (double a = -30; a <= 30; a += 15) yield return (NaKrzywej(lewy, a, ksR + 30 * ksS), 44 * ksS); }

        void RysujKsiezyce()
        {
            if (ksiezyce == null) return; if (ObaTeraz && polowa < 0) { ksiezyce.Children.Clear(); ksStan = ""; return; } var l = OtwarteWszedzie(); int strona1 = StronaKosmosu, ile = Pulpit.Ile, tu = strona1 >= 0 ? PulpitStrony(strona1) : Pulpit.Teraz, gora = ile == 2 ? 0 : tu, dol = ile == 2 ? 1 : strona1 >= 0 ? PulpitStrony(1 - strona1) : (tu + 1) % ile;
            var pod = czyta ? new List<(string id, string powod)>() : nauka.Podpowiedz(DateTime.Now, ostatniaRzecz, id => Wszystko.Any(r => r.Id == id && !Dziala(r) && !U.Usuniete.Contains(id)), 5);
            foreach (var r in Wszystko.Where(r => r.Program && r.Ostatnio > DateTime.MinValue && !U.Usuniete.Contains(r.Id) && !Dziala(r)).OrderByDescending(r => r.Ostatnio)) { if (pod.Count >= 5) break; if (pod.All(x => x.id != r.Id)) pod.Add((r.Id, null)); }
            string N(IntPtr h, string prog) { var r = DoLicznika(h, prog); return r == null ? "" : NoweW(r).ToString(); }
            var stan1 = Kolo.Jasny + "/" + tu + "/" + string.Join("|", Enumerable.Range(0, ile).Select(Pulpit.Nazwa)) + "/" + string.Join("|", l.Select(x => x.h + "." + Pulpit.Gdzie(x.h) + "." + N(x.h, x.prog))) + "/" + string.Join("|", pod.Select(x => { var r = Wszystko.First(q => q.Id == x.id); return x.id + x.powod + (DoLiczenia(r) ? NoweW(r).ToString() : ""); }));
            if (stan1 == ksStan) return; ksStan = stan1; ksiezyce.Children.Clear(); var byly = new Dictionary<IntPtr, Point>(ksGdzie); ksGdzie.Clear(); var linia = Kolo.Jasny ? Kolo.B(0xB06A5FA8) : Kolo.B(0xB3FFFFFF); var linia2 = Kolo.Jasny ? Kolo.B(0x806A5FA8) : Kolo.B(0x73FFFFFF);
            foreach (var lewy in new[] { true, false })
            {
                if (!lewy && pod.Count == 0) continue; ksiezyce.Children.Add(Ksztalt(lewy, KatK, a => ksR, a => ksR + GrubK(a), linia, 1.2)); ksiezyce.Children.Add(Ksztalt(lewy, KatO, a => ksR + GrubK(a), a => ksR + GrubK(a) + GrubO(a), linia2, 1)); ksiezyce.Children.Add(Napis1(lewy, Tr(lewy ? "Otwarte programy" : "Może teraz")));
            }
            double b = 33 * ksS, krok = (b + 7 * ksS) / (ksR + 24 * ksS) * 180 / Math.PI;
            // otwarte programy: jeden pulpit bierze cały półksiężyc, dwa dzielą się nim kreską
            if (ile < 2) Rzad(l, 0, krok, 7, true);
            else
            {
                Rzad(l.Where(x => Pulpit.Gdzie(x.h) == gora).ToList(), 1, krok, 4, gora == tu); Rzad(l.Where(x => Pulpit.Gdzie(x.h) == dol).ToList(), -1, krok, 4, dol == tu); var k1 = NaKrzywej(true, 0, ksR + 9 * ksS); var k2 = NaKrzywej(true, 0, ksR + 37 * ksS);
                ksiezyce.Children.Add(new Line { X1 = k1.X, X2 = k2.X, Y1 = k1.Y, Y2 = k2.Y, Stroke = linia, StrokeThickness = 1.3, IsHitTestVisible = false }); Numer(gora, 31.5); Numer(dol, -31.5);
            }
            for (int i = 0; i < pod.Count; i++)
            {
                var (id, powod) = pod[i]; var r = Wszystko.First(x => x.Id == id); double a = (i - (pod.Count - 1) / 2.0) * krok * 1.3; var k = Ikona(r.Ikona, Krotka(r.Nazwa).Split('\n')[0], NaKrzywej(false, a, ksR + GrubK(a) / 2), r.Siec); if (r.Ikona == null) DajIkone(r, z => { r.Ikona = z; k.Obraz(z); });
                var zNim = string.IsNullOrEmpty(powod) ? null : Wszystko.FirstOrDefault(x => x.Id == powod); k.ToolTip = Listwa.Dymek(Krotka(r.Nazwa).Split('\n')[0] + "\n" + (powod == null ? Tr("Ostatnio używane") : zNim == null ? Tr("Zwykle otwierasz o tej porze") : Tr("Zwykle otwierasz razem z: ") + Krotka(zNim.Nazwa).Split('\n')[0]));
                k.Click += (s, e) => { if (uklada) OpcjePodpowiedzi(r); else Otworz(r, k.Srodek); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; OpcjePodpowiedzi(r); }; Licznik(k, DoLiczenia(r) ? r : null);
            }

            Kolo Ikona(ImageSource i, string nazwa, Point p, bool siec = false) { var k = new Kolo(b, Kolo.Pusty, Kolo.Pusty, 1.5) { WSieci = siec, SiecNaDole = true }; k.Sama(i, nazwa, b * 0.9); k.Postaw(ksiezyce, p); return k; }
            void Licznik(Kolo k, Rzecz r) { int n = r == null ? 0 : NoweW(r); if (n != 0) k.Znaczek(n < 0 ? "•" : n > 99 ? "99+" : n.ToString(), n < 0 ? Tr("nowe wiadomości") : Tr("nowe wiadomości: ") + n); }
            // strona: 1 - górna połowa, -1 - dolna, 0 - całość; pierwsze stoją najbliżej kreski
            void Rzad(List<(IntPtr h, string prog)> m, int strona, double kr, int naj, bool jasne)
            {
                bool wiecej = m.Count > naj; int n = wiecej ? naj : m.Count; for (int i = 0; i < n; i++)
                {
                    double a = strona == 0 ? ((n - 1) / 2.0 - i) * kr : strona * (kr * 0.72 + i * kr); var p = NaKrzywej(true, a, ksR + GrubK(a) / 2); if (wiecej && i == n - 1) { var w1 = Ikona(PanelWindows.Obraz("M5,12 H5.1 M12,12 H12.1 M19,12 H19.1", 0xFF5FE3C0), Tr("Pokaż więcej"), p); w1.ToolTip = Listwa.Dymek(Tr("Pokaż więcej") + ": " + (m.Count - n + 1)); w1.Click += (s, e) => Otwarte(); break; }
                    var (h, prog) = m[i]; Kolo k = null; k = Ikona(IkonaProgramu(prog, z => { if (z != null) k?.Obraz(z); }), Win.Tytul(h), p, ProgramWSieci(prog)); if (!jasne) ((UIElement)k.Content).Opacity = 0.62; ksGdzie[h] = p; k.Click += (s, e) => ZKsiezyca(h); k.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuOkna(h, prog); }; if (MoznaWyslac(h)) PanelPrzyOknie(k, h, 62 * ksS, true); else k.ToolTip = Listwa.Dymek(Win.Tytul(h)); Licznik(k, DoLicznika(h, prog));
                    if (byly.TryGetValue(h, out var z1) && (z1 - p).Length > 2 && Rusza("skok")) k.Wplyn(z1, true, 0);
                }
            }
            void Numer(int i, double a)
            {
                // ten sam monitorek co w Sterach (właściciel 2026-12-30): wypełniony = jesteś tutaj; kółka z cyfrą zostają dla powiadomień. Mieści się między liniami półksiężyca, a klika się w większe koło dookoła
                bool t = i == tu; double w1 = 34 * ksS, wm = Math.Min(w1, (GrubK(a) - 5 * ksS) / 0.93); var k = new Kolo(w1, Kolo.Pusty, Kolo.Pusty, 1.2); var m = Pasek.ZnakNumeru(i + 1, t); if (!t) m.Children.Insert(0, new Border { Margin = new Thickness(3.75, 6.25, 3.75, 8.75), Background = Kolo.TloDymka }); k.Content = new Viewbox { Child = m, Width = wm, Height = wm }; System.Windows.Automation.AutomationProperties.SetName(k, Pulpit.Nazwa(i));
                k.ToolTip = Listwa.Dymek(Pulpit.Nazwa(i) + "\n" + Tr(t ? "Jesteś tutaj" : "Kliknij, żeby tu przejść")); k.Click += (s, e) => { if (i == tu) return; if (ObaTeraz) { PracujNaStronie(i == obaL ? 0 : 1); return; } Pulpit.Przejdz(i); Dzwiek.Graj("miejsce", i); PoZmianiePulpitu(); RysujKsiezyce(); }; k.Postaw(ksiezyce, NaKrzywej(true, a, ksR + GrubK(a) / 2));
            }
        }
        void ZKsiezyca(IntPtr h) { przyOtwartych?.Schowaj(); IdzDo(h); }
        void OpcjePodpowiedzi(Rzecz r) => Krag(Srodek(), Krotka(r.Nazwa).Split('\n')[0], new List<(string, Action)> { (Tr("Otwórz"), () => Otworz(r, Srodek())), MenuWyslania(r), (Tr("Nie podpowiadaj tego"), () => { nauka.Nigdy.Add(r.Id); nauka.Zapisz(); if (SaKsiezyce) { ksStan = ""; RysujKsiezyce(); } else Podsun(true); Powiedz(Krotka(r.Nazwa).Split('\n')[0] + Tr(": nie będę tego podpowiadać")); }) }, r.Ikona, PlikRzeczy(r));
        // liczba nowych przy ikonie: każdy program, który coś przysłał (właściciel 2026-12-30: „powiadomienia na aplikacjach swoje małe cyferki”)
        bool DoLiczenia(Rzecz r) => r.Program || Komunikator(r);
        Rzecz DoLicznika(IntPtr h, string prog) => Wszystko.FirstOrDefault(x => x.Program && NoweW(x) != 0 && JegoOkno(x, h, prog));

        Path Ksztalt(bool lewy, double kat, Func<double, double> od, Func<double, double> po, Brush b, double g)
        {
            var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(NaKrzywej(lewy, -kat, po(-kat)), false, true); for (double a = -kat + 1; a <= kat; a++) c.LineTo(NaKrzywej(lewy, a, po(a)), true, true); for (double a = kat; a >= -kat; a--) c.LineTo(NaKrzywej(lewy, a, od(a)), true, true); } s.Freeze();
            return new Path { Data = s, Stroke = b, StrokeThickness = g, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false };
        }
        // napis idzie po krzywej zewnętrznej warstwy; ciemna obwódka liter trzyma go czytelnym także na płomieniach
        UIElement Napis1(bool lewy, string t)
        {
            var g = new GeometryGroup { FillRule = FillRule.Nonzero }; double pismo = 15 * ksS; var kroj = new Typeface(Kolo.Czcionka, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal); FormattedText F(string z) => new FormattedText(z, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, kroj, pismo, Brushes.White, 1);
            double R(double a) => ksR + GrubK(a) + 12 * ksS; var znaki1 = t.Select(z => (z: z.ToString(), sz: F(z.ToString()).WidthIncludingTrailingWhitespace + 0.6 * ksS)).ToList(); double kat = -znaki1.Sum(x => x.sz) / R(0) * 90 / Math.PI;
            foreach (var (z, sz) in znaki1)
            {
                double pol = sz / R(kat) * 90 / Math.PI; kat += pol; var p = NaKrzywej(lewy, kat, R(kat)); var p2 = NaKrzywej(lewy, kat + 0.5, R(kat + 0.5)); var f = F(z); var l = f.BuildGeometry(new Point(-f.WidthIncludingTrailingWhitespace / 2, -f.Baseline + pismo * 0.34)).Clone(); var m = Matrix.Identity; m.Rotate(Math.Atan2(p2.Y - p.Y, p2.X - p.X) * 180 / Math.PI); m.Translate(p.X, p.Y); l.Transform = new MatrixTransform(m); g.Children.Add(l); kat += pol;
            }
            g.Freeze(); var c = new Canvas { IsHitTestVisible = false }; c.Children.Add(new Path { Data = g, Stroke = Kolo.Jasny ? Kolo.B(0xB0FFFFFF) : Kolo.B(0x90000014), StrokeThickness = 3.2, StrokeLineJoin = PenLineJoin.Round }); c.Children.Add(new Path { Data = g, Fill = Kolo.Napis }); return c;
        }

        // ---------- wysyłanie z każdego miejsca: najpierw pytanie (właściciel 2026-12-29: „każda aplikacja, nieważne skąd, i powinien się o to zapytać najpierw”) ----------
        void ZapytajIWyslij(IntPtr h, string nazwa, string pulpit, Action a) => Pytanie(nazwa + "\n\n" + Tr("Wysłać ten program na: ") + pulpit + "?", Tr("Wyślij"), a);
        // program, który działa, przechodzi; ten, który nie działa, otwiera się od razu na tamtym pulpicie
        (string, Action) MenuWyslania(Rzecz r)
        {
            var nazwa = Krotka(r.Nazwa).Split('\n')[0]; if (Dziala(r)) { var h = OknaRzeczy(r)[0]; var wy = Wysylki(h); return wy.Length == 1 ? (wy[0].nazwa, (Action)(() => ZapytajIWyslij(h, nazwa, Drugi(h), wy[0].a))) : (Tr("Na inny pulpit"), () => DokadOkno(h)); }
            void Tam(int i) { przestrzen?.KoniecOba(); Pulpit.Przejdz(i); PoZmianiePulpitu(); Otworz(r, Srodek()); }
            if (Pulpit.Ile < 3) { int i = 1 - Pulpit.Teraz; var n = Pulpit.Ile < 2 ? Tr("Pulpit ") + 2 : Pulpit.Nazwa(i); return (Tr("Otwórz na: ") + n, () => Pytanie(nazwa + "\n\n" + Tr("Otworzyć ten program na: ") + n + "?" + (Pulpit.Ile < 2 ? "\n\n" + Tr("Drugi pulpit powstanie sam") : ""), Tr("Otwórz"), () => Tam(Pulpit.Ile < 2 ? KolejnyPulpit() : i))); }
            return (Tr("Otwórz na innym pulpicie"), () => Krag(Srodek(), Tr("Na który pulpit?"), Enumerable.Range(0, Pulpit.Ile).Where(i => i != Pulpit.Teraz).Select(i => (Pulpit.Nazwa(i), (Action)(() => Tam(i)))).ToList()));
        }
        bool MozliwePulpity(Rzecz r) => przestrzen != null && w.Wybor == null && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && (Dziala(r) ? MoznaWyslac(OknaRzeczy(r)[0]) : PulpityNaWierzchu);
        string Drugi(IntPtr h) => Pulpit.Ile < 2 ? Tr("Pulpit ") + 2 : Pulpit.Nazwa(1 - Pulpit.Gdzie(h));
    }
}
