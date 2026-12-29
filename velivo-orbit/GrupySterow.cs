using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // program w Sterach: działające okno albo ulubiony, który czeka na kliknięcie
    sealed class WpisSterow { internal string K; internal IntPtr H; internal Rzecz R; internal string Prog; internal bool Teraz; internal string Nazwa; internal ImageSource Obraz; internal Action A; }

    // 🗂 porządek w Sterach (właściciel 2026-12-27, wybrana propozycja „Ulubione i grupy”, „z możliwością ręcznego wrzucenia do grupy”): kilka ulubionych stoi na wierzchu, reszta jest w grupach według planet. Kliknięta grupa rozwija łuk nad Sterami.
    // Wybór użytkownika jest ważniejszy niż planeta; jedyny program z planety nie dostaje własnej grupy, tylko trafia do „Pozostałych”
    sealed partial class Okno
    {
        internal const string NaWierzchu = "!", Pozostale = "*"; const int NaStart = 3;
        internal Rzecz RzeczProgramu(string prog) => Wszystko.FirstOrDefault(x => x.Program && x.Cel.Equals(prog, StringComparison.OrdinalIgnoreCase)) ?? Wszystko.FirstOrDefault(x => x.Program && ToSamo(x, prog));
        internal static string KluczSterow(Rzecz r, string prog) => r != null ? "r:" + r.Id : "w:" + Win.Plik(prog).ToLowerInvariant();
        List<string> PlanetySterow() => U.Kregi(Wszystko).Concat(U.KolejKolek).Distinct().Where(m => m != "programy").ToList();
        // pierwsze trzy przypięte zostają na wierzchu; dalej decyduje użytkownik
        void PierwszeGrupy() { if (U.SteryGrupy != null || U.Listwa == null) return; U.SteryGrupy = U.Listwa.Take(NaStart).ToDictionary(id => "r:" + id, id => NaWierzchu); Zapisz(); }
        internal (List<WpisSterow> luzem, List<(string m, List<WpisSterow> l)> grupy) PodzielStery(List<WpisSterow> l)
        {
            var planety = PlanetySterow(); var gdzieJest = new Dictionary<string, string>(); var reczne = new HashSet<string>();
            foreach (var x in l) { if (gdzieJest.ContainsKey(x.K)) continue; if (U.SteryGrupy != null && U.SteryGrupy.TryGetValue(x.K, out var g) && (g == NaWierzchu || g == Pozostale || planety.Contains(g))) { gdzieJest[x.K] = g; reczne.Add(g); } else { var r = x.R ?? RzeczProgramu(x.Prog); var m = r == null ? "" : U.Miejsce(r); gdzieJest[x.K] = planety.Contains(m) ? m : ""; } }
            var ile = gdzieJest.Values.GroupBy(m => m).ToDictionary(g => g.Key, g => g.Count()); var same = gdzieJest.Where(x => x.Value == "" || x.Value != NaWierzchu && x.Value != Pozostale && ile[x.Value] < 2 && !reczne.Contains(x.Value)).Select(x => x.Key).ToList();
            foreach (var k in same) gdzieJest[k] = same.Count > 1 || reczne.Contains(Pozostale) ? Pozostale : NaWierzchu;
            return (l.Where(x => gdzieJest[x.K] == NaWierzchu).ToList(), planety.Concat(new[] { Pozostale }).Select(m => (m, l.Where(x => gdzieJest[x.K] == m).ToList())).Where(x => x.Item2.Count > 0).ToList());
        }
        internal string NazwaGrupy(string m) => m == Pozostale ? Tr("Pozostałe") : m == NaWierzchu ? Tr("Na wierzchu") : U.Nazwa(m);
        internal ImageSource ObrazGrupy(string m) { var r = m == Pozostale ? "o-wiecej" : m == NaWierzchu ? "o-listwa" : RysunekDla(m); return r == "" ? null : Kolo.Rysunek(r); }
        internal string NazwaWpisu(WpisSterow x) => x.Nazwa ?? (x.R != null ? Krotka(x.R.Nazwa).Split('\n')[0] : RzeczProgramu(x.Prog) is Rzecz r ? Krotka(r.Nazwa).Split('\n')[0] : System.IO.Path.GetFileNameWithoutExtension(x.Prog));

        internal void DoGrupy(string klucz, string nazwa, string m)
        {
            U.SteryGrupy = U.SteryGrupy ?? new Dictionary<string, string>(); U.SteryGrupy[klucz] = m; if (klucz.StartsWith("r:", StringComparison.Ordinal) && !U.Listwa.Contains(klucz.Substring(2))) U.Listwa.Add(klucz.Substring(2));   // wybrany ręcznie zostaje w Sterach także wtedy, gdy nie działa
            Dzwiek.Graj("odlozenie"); Zapisz(); OdswiezStery(); Zrobione(nazwa, m == NaWierzchu ? Tr(" stoi teraz na wierzchu Sterów") : Tr(" jest teraz w grupie: ") + NazwaGrupy(m));
        }
        internal void WybierzGrupe(string klucz, string nazwa)
        {
            var l = new[] { NaWierzchu }.Concat(PlanetySterow()).Concat(new[] { Pozostale }).ToList(); string jest = null; U.SteryGrupy?.TryGetValue(klucz, out jest);
            Wybierz(Tr("Gdzie w Sterach?"), jest == null ? -1 : l.IndexOf(jest), l.Select(m => (NazwaGrupy(m), (Action)(() => DoGrupy(klucz, nazwa, m)))).ToList(), l.Select(m => m == Pozostale ? "o-wiecej" : m == NaWierzchu ? "o-listwa" : RysunekDla(m)).ToArray());
        }
        // nowy program w Sterach od razu dostaje miejsce (właściciel 2026-12-28: „nie proponuje do jakiej grupy”): jego planeta, grupy, które już tam stoją, a cała lista pod „Inna grupa”
        void NaSteryDoGrupy(Rzecz r)
        {
            void Na(Action<string> a) { var x = Skrot(r); if (x != null) a(KluczSterow(x, null)); }   // program, którego Orbit jeszcze nie zna, zostaje zapamiętany dopiero po wyborze miejsca
            string n = Krotka(r.Nazwa).Split('\n')[0]; var planety = PlanetySterow(); var l = new[] { NaWierzchu }.Concat(new[] { U.Miejsce(r) }.Where(planety.Contains)).Concat(PodzielStery(dolny.WszystkieWpisy).grupy.Select(g => g.m)).Where(m => m != Pozostale).Concat(new[] { Pozostale }).Distinct().ToList(); bool wszystkie = planety.All(l.Contains);
            Wybierz(Tr("Gdzie w Sterach?"), -1, l.Select(m => (NazwaGrupy(m), (Action)(() => Na(x => DoGrupy(x, n, m))))).Concat(wszystkie ? new (string, Action)[0] : new[] { (Tr("Inna grupa"), (Action)(() => Na(x => WybierzGrupe(x, n)))) }).ToList(), l.Select(m => m == Pozostale ? "o-wiecej" : m == NaWierzchu ? "o-listwa" : RysunekDla(m)).Concat(wszystkie ? new string[0] : new[] { "o-zamien" }).ToArray());
        }
        (string, Action) GrupaMenu(Rzecz r, string prog) => (Tr("Grupa w Sterach"), () => WybierzGrupe(KluczSterow(r, prog), r != null ? Krotka(r.Nazwa).Split('\n')[0] : System.IO.Path.GetFileNameWithoutExtension(prog)));
        internal void OdswiezStery() { dolny.Odswiez(); listwa?.OdswiezPasek(); }

        // co można zrobić z grupą bez prawego przycisku i przeciągania
        internal void UlozGrupe(string m, List<WpisSterow> l)
        {
            void Ktory(string t, List<WpisSterow> z, Action<WpisSterow> a) { var x = z.GroupBy(q => q.K).Select(q => q.First()).ToList(); Krag(Srodek(), t, x.Select(q => (NazwaWpisu(q), (Action)(() => a(q)))).ToList()); }
            var inne = dolny.WszystkieWpisy.Where(x => l.All(q => q.K != x.K)).ToList();
            Krag(Srodek(), NazwaGrupy(m), new List<(string, Action)>
            {
                (Tr("Wrzuć program"), () => { if (inne.Count == 0) { Powiedz(Tr("Wszystkie programy ze Sterów już tu są. Inny program: prawy przycisk na nim i „Połóż w Sterach”")); return; } Ktory(Tr("Który program wrzucić?"), inne, x => DoGrupy(x.K, NazwaWpisu(x), m)); }),
                (Tr("Wyjmij program"), () => Ktory(Tr("Który program na wierzch?"), l, x => DoGrupy(x.K, NazwaWpisu(x), NaWierzchu))),
                (Tr("Do innej grupy"), () => Ktory(Tr("Który program przełożyć?"), l, x => WybierzGrupe(x.K, NazwaWpisu(x)))),
                (Tr("Zdejmij ze Sterów"), () =>
                {
                    var p = l.GroupBy(q => q.K).Select(q => q.First()).Where(q => q.K.StartsWith("r:", StringComparison.Ordinal) && U.Listwa.Contains(q.K.Substring(2))).ToList(); if (p.Count == 0) { Powiedz(Tr("Te programy są w Sterach tylko dlatego, że działają. Znikną, gdy je zamkniesz")); return; }
                    Krag(Srodek(), Tr("Co zdjąć ze Sterów?"), new[] { (Tr("Cała grupa"), (Action)(() => ZdejmijZeSterow(NazwaGrupy(m), p.Select(q => q.K).ToArray()))) }.Concat(p.Select(q => (NazwaWpisu(q), (Action)(() => ZdejmijZeSterow(NazwaWpisu(q), new[] { q.K }))))).ToList(), true, "o-listwa-");
                }),
            }, true, "o-dodaj", "o-listwa", "o-zamien", "o-listwa-");
        }
        // przypięte znika ze Sterów, a po pomyłce wraca jednym kliknięciem na to samo miejsce i do tej samej grupy (właściciel 2026-12-28); działający program widać, dopóki jest otwarty
        internal void ZdejmijZeSterow(string nazwa, string[] klucze)
        {
            var bylo = klucze.Select(k => (k, id: k.Substring(2), i: U.Listwa.IndexOf(k.Substring(2)), g: U.SteryGrupy != null && U.SteryGrupy.TryGetValue(k, out var g) ? g : null)).Where(x => x.i >= 0).OrderBy(x => x.i).ToList(); foreach (var x in bylo) { U.Listwa.Remove(x.id); U.SteryGrupy?.Remove(x.k); } bool dziala1 = bylo.Any(x => Wszystko.FirstOrDefault(r => r.Id == x.id) is Rzecz r && Dziala(r));
            Dzwiek.Graj("odlozenie"); Zapisz(); OdswiezStery(); MeldujZmiane(Meldunki.Gotowe, nazwa, Tr(bylo.Count > 1 ? "Grupa zdjęta ze Sterów" : "Nie leży już w Sterach") + (dziala1 ? ". " + Tr("Co działa, widać do zamknięcia") : ""), Tr("Przywróć"), () =>
            {
                foreach (var x in bylo) { if (!U.Listwa.Contains(x.id)) U.Listwa.Insert(Math.Min(x.i, U.Listwa.Count), x.id); if (x.g != null) { U.SteryGrupy = U.SteryGrupy ?? new Dictionary<string, string>(); U.SteryGrupy[x.k] = x.g; } } Dzwiek.Graj("odlozenie"); Zapisz(); OdswiezStery(); Zrobione(nazwa, Tr("Wszystko wróciło na swoje miejsce"));
            });
        }

        // ---------- otwarta grupa ----------
        // kapsuła z tego samego szkła co przyciski w Sterach, równo nad nimi (właściciel 2026-12-27: „ten łuk nie pasuje do reszty”); nazwa i „Ułóż” z lewej, programy w rzędach
        internal const double WpisD = 62, WpisW = 100, WpisH = 100, NadSterami = 8; const double NazwaW = 142;
        static int Kolumny(int ile, double miejsce) { int naj = Math.Max(1, (int)((miejsce - NazwaW - 60) / WpisW)); return Math.Min(ile, Math.Min(naj, Math.Max(6, (int)Math.Ceiling(Math.Sqrt(ile * 2.5))))); }
        internal static Size RozmiarGrupy(int ile, double miejsce, double wysW = WpisH) { int k = Kolumny(ile, miejsce); return new Size(NazwaW + k * WpisW + 44, Math.Ceiling(ile / (double)k) * wysW + 18); }
        internal static bool SrebrneRamki; internal static Grid Kapsula(Size s, bool okno = false)
        {
            double r = Math.Min(s.Height / 2, 56); var g = new Grid { Width = s.Width, Height = s.Height }; Border B(double bok, double gora, double dol, string p, double k) { var b = new Border { CornerRadius = new CornerRadius(r + bok), Margin = new Thickness(-bok, gora, -bok, -dol), Opacity = k, IsHitTestVisible = false }; b.SetResourceReference(Border.BackgroundProperty, p); g.Children.Add(b); return b; }
            B(4, 3, 9, "PigulkaCien", 0.1); B(2, 2, 6, "PigulkaCien", 0.2); B(1, 1, 3, "PigulkaCien", 0.34); B(0, 0, 0, "TloDymka", 1).IsHitTestVisible = true;
            if (okno && SrebrneRamki) SrebrnaRamka(g, r); else g.Children.Add(new Border { CornerRadius = new CornerRadius(r), BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1), IsHitTestVisible = false }); return g;
        }
        // x, y = lewy górny róg kapsuły na płótnie; skad = środek grupy, z której wypływają programy
        internal void RysujGrupe(Canvas pl, double x0, double y0, Size s, double miejsce, Point skad, string m, List<WpisSterow> l, Action zamknij, Action<Action> wKosmosie, (string nazwa, (string t, Action a)[] guziki)? inna = null, Action<Kolo, WpisSterow> klik = null, int kolumn = 0, Action<Canvas, Kolo, WpisSterow, Point> ozdob = null, double wysW = WpisH, Action uklad = null, bool wlot = true)
        {
            var wzor = l; var ro = kolumn > 0 ? null : Rozklad(m, l.Count, miejsce, wysW); if (ro != null) l = KolejWGrupie(m, l); var kap = kolumn > 0 ? new Grid { Width = NazwaW + 20, Height = s.Height } : Kapsula(s); Canvas.SetLeft(kap, x0); Canvas.SetTop(kap, y0); pl.Children.Add(kap); int kol = kolumn > 0 ? kolumn : Kolumny(l.Count, miejsce);
            var na = Kolo.T(inna?.nazwa ?? NazwaGrupy(m), 17); na.MaxWidth = NazwaW - 14; na.TextWrapping = kolumn > 0 ? TextWrapping.Wrap : TextWrapping.NoWrap; na.TextAlignment = TextAlignment.Center; var guziki = inna?.guziki ?? new (string t, Action a)[] { (Tr("Ułóż"), () => { zamknij(); wKosmosie(() => UlozGrupe(m, l)); }) };
            var sp = new StackPanel { Width = NazwaW, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(20, 0, 0, 0) }; sp.Children.Add(kolumn > 0 ? (UIElement)na : new Przewijany(na, NazwaW - 14)); foreach (var (gt, ga) in guziki) { var ul = Przycisk(gt, 14, ga, false); ul.Height = kolumn > 0 ? 30 : 34; ul.HorizontalAlignment = HorizontalAlignment.Center; ul.Margin = new Thickness(0, kolumn > 0 ? 4 : 6, 0, 0); sp.Children.Add(ul); } if (uklad != null && MaUklad(m, l.Count)) { var uk = Przycisk(Tr("Układ"), 14, uklad, false); uk.Height = 34; uk.HorizontalAlignment = HorizontalAlignment.Center; uk.Margin = new Thickness(0, 6, 0, 0); uk.ToolTip = Listwa.Dymek(Tr("Jak mają leżeć programy w tej grupie")); sp.Children.Add(uk); }
            if (ro?.Tytul is Point st1) { sp.HorizontalAlignment = HorizontalAlignment.Left; sp.VerticalAlignment = VerticalAlignment.Top; sp.Measure(new Size(NazwaW, double.PositiveInfinity)); sp.Margin = new Thickness(st1.X - NazwaW / 2, Math.Max(4, st1.Y - sp.DesiredSize.Height / 2), 0, 0); foreach (var to in ro.Tory.Where(x => x.Height > 0)) { var el = new Ellipse { Width = to.Width, Height = to.Height, Stroke = Kolo.Linia, StrokeThickness = 1, IsHitTestVisible = false }; Canvas.SetLeft(el, x0 + st1.X - to.Width / 2); Canvas.SetTop(el, y0 + st1.Y - to.Height / 2); pl.Children.Add(el); } } kap.Children.Add(sp);
            if (ro?.Obraca == true && l.Count > 2)
            {
                void Obroc1(int o) { obrotGrupy.TryGetValue(m, out int b); obrotGrupy[m] = b + o; Dzwiek.Graj("wiecej", 4); pl.Children.Clear(); RysujGrupe(pl, x0, y0, s, miejsce, skad, m, wzor, zamknij, wKosmosie, inna, klik, 0, ozdob, wysW, uklad, false); }
                foreach (var lewo in new[] { true, false }) { var st = new Kolo(38, Kolo.TloProgram, Kolo.Linia) { Content = Pasek.Strzalka(lewo), ToolTip = Listwa.Dymek(Tr(lewo ? "Poprzedni" : "Następny")) }; System.Windows.Automation.AutomationProperties.SetName(st, Tr(lewo ? "Poprzedni" : "Następny")); st.Click += (a, e) => Obroc1(lewo ? -1 : 1); st.Postaw(pl, new Point(x0 + (lewo ? 190 : s.Width - 30), y0 + ro.M[0].P.Y)); } kap.MouseWheel += (a, e) => { e.Handled = true; Obroc1(e.Delta < 0 ? 1 : -1); };
            }
            for (int i = 0; i < (ro?.M.Count ?? l.Count); i++)
            {
                var x = l[i]; int rz = i / kol, wRzedzie = Math.Min(kol, l.Count - rz * kol); var p = new Point(x0 + 20 + NazwaW + (kolumn > 0 ? 0 : (kol - wRzedzie) * WpisW / 2) + (i % kol + 0.5) * WpisW, y0 + 9 + rz * wysW + 8 + WpisD / 2); double sr = WpisD, pod = 92; bool obok = false; if (ro != null) { var mi = ro.M[i]; p = new Point(x0 + mi.P.X, y0 + mi.P.Y); sr = mi.D; pod = mi.Podpis; obok = mi.Obok; } var nazwa = l.Count(q => q.K == x.K) > 1 && x.H != IntPtr.Zero ? Win.Tytul(x.H) : NazwaWpisu(x);
                var k = new Kolo(sr, Kolo.TloProgram, x.H != IntPtr.Zero || x.A != null && x.Teraz ? Kolo.Mieta : Kolo.Linia) { ToolTip = Listwa.Dymek(nazwa), WSieci = x.R?.Siec == true || x.Prog != null && ProgramWSieci(x.Prog) }; k.Tag = x.Teraz ? 3.5 : 1.2; k.Sama(x.Obraz ?? x.R?.Ikona ?? (x.H != IntPtr.Zero ? IkonaProgramu(x.Prog, z => { if (z != null) k.Obraz(z); }) : null), nazwa, sr * 0.6); if (x.H == IntPtr.Zero && x.R != null && x.R.Ikona == null) DajIkone(x.R, z => k.Obraz(z)); Pasek.Kreska(k, x.H == IntPtr.Zero ? 0 : x.Teraz ? 18 : 8);
                k.Click += (s, e) => { if (klik != null) { klik(k, x); return; } zamknij(); if (x.A != null) x.A(); else if (x.H != IntPtr.Zero) IdzDo(x.H); else if (x.R.Folder || x.R.Id.StartsWith("sys:", StringComparison.Ordinal)) wKosmosie(() => Otworz(x.R, Srodek())); else Otworz(x.R, Srodek()); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; if (x.A != null) return; zamknij(); if (x.H != IntPtr.Zero) MenuOkna(x.H, x.Prog); else wKosmosie(() => Menu(new Kolo(WpisD, Kolo.TloProgram, Kolo.Linia) { R = x.R, Srodek = Srodek() }, Srodek())); };
                k.Postaw(pl, p); if (klik == null && wlot) k.Wplyn(skad, false, i * 14); if (i == Math.Max(0, l.FindIndex(q => q.A != null && q.Teraz))) k.Focus(); if (pod <= 0) continue;
                var t = new Przewijany(Kolo.T(nazwa, obok ? 15 : 13), pod); t.IsHitTestVisible = false; t.Measure(new Size(pod, 40)); Canvas.SetLeft(t, obok ? p.X + sr / 2 + 12 : p.X - t.DesiredSize.Width / 2); Canvas.SetTop(t, obok ? p.Y - t.DesiredSize.Height / 2 : p.Y + sr / 2 + 7); pl.Children.Add(t); ozdob?.Invoke(pl, k, x, p);
            }
        }
        // w Kosmosie grupa leży na zwykłej nakładce: Esc, kontroler i kliknięcie obok działają jak w każdym menu
        internal void PokazGrupe(string m, List<WpisSterow> l, FrameworkElement przy, string nazwa = null, Action<Canvas, Kolo, WpisSterow, Point> ozdob = null, double wysW = WpisH)
        {
            var c = przy.TranslatePoint(new Point(przy.ActualWidth / 2, przy.ActualHeight / 2), Ekran); double W = Ekran.ActualWidth, gora = dolny.TranslatePoint(new Point(), Ekran).Y; var s = Rozklad(m, l.Count, W, wysW)?.S ?? RozmiarGrupy(l.Count, W, wysW); void Uklad1() => PokazGrupe(ZnakUkladu + m, WyborUkladu(m, l.Count, W, wysW, () => PokazGrupe(m, l, przy, nazwa, ozdob, wysW)), przy, Tr("Układ")); Dzwiek.Graj("menu"); Nakladka(); RysujGrupe(nakladka, Math.Max(12, Math.Min(W - s.Width - 12, c.X - s.Width / 2)), Math.Max(8, gora - NadSterami - s.Height), s, W, c, m, l, ZamknijNakladke, a => a(), nazwa == null ? ((string, (string, Action)[])?)null : (nazwa, new (string, Action)[0]), null, 0, ozdob, wysW, Uklad1);
        }
        internal void SchowajNakladke() => ZamknijNakladke();
        internal bool UkladaTeraz => uklada;
        internal void ZwyklaKolejnosc() { U.KolejSterow.Clear(); Dzwiek.Graj("odlozenie"); Zapisz(); OdswiezStery(); Rysuj(null, false); Zrobione(Tr("Stery mają znowu zwykłą kolejność")); }
        internal void UstawDziureSterow(ObrazDziury o) => o.Ustaw(dziuraKat, Pelnosc(koszIle), 0);
    }
}
