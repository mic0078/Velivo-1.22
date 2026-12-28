using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📊 „Ruch w sieci”: cały komputer w dniach i miesiącach oraz poszczególne aplikacje (makiety właściciela 2026-12-28). Liczy RuchSieci i RuchAplikacji, tu jest tylko okno
    sealed partial class Okno
    {
        sealed class RuchA { internal string Klucz, Nazwa; internal Rzecz R; internal ImageSource Obraz; internal RuchAplikacji.Aplikacja A; internal double O, W; internal RuchSieci.Dzien Zakres; }
        static RuchAplikacji.Spis ruchOstatni; int ruchWidok, ruchZakres; bool ruchLaczy;   // 0 dni, 1 miesiące, 2 aplikacje; 0 dziś, 1 ten miesiąc, 2 od początku
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _nazwyA = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        static RuchSieci.Dzien Ruch1(long[] x) => new RuchSieci.Dzien { KabelO = x?[0] ?? 0, KabelW = x?[1] ?? 0 };
        static RuchSieci.Dzien RuchDnia(RuchAplikacji.Aplikacja a, DateTime d) { a.Dni.TryGetValue(d.ToString("yyyy-MM-dd"), out var x); return Ruch1(x); }
        static RuchSieci.Dzien RuchMiesiaca(RuchAplikacji.Aplikacja a, DateTime d) { a.Miesiace.TryGetValue(d.ToString("yyyy-MM"), out var x); return Ruch1(x); }
        static RuchSieci.Dzien RuchCaly(RuchAplikacji.Aplikacja a) => Ruch1(new[] { a.Miesiace.Values.Sum(x => x[0]), a.Miesiace.Values.Sum(x => x[1]) });
        static string PobraneWyslane(RuchSieci.Dzien x) => Tr("pobrano ") + RuchSieci.Ile(x.O) + "\n" + Tr("wysłano ") + RuchSieci.Ile(x.W);

        // program z listy Orbita, po nazwie i ikonie; czego Orbit nie zna, przedstawia się opisem ze swojego pliku
        RuchA OpiszA(string klucz, RuchAplikacji.Aplikacja a)
        {
            var x = new RuchA { Klucz = klucz, A = a }; if (klucz == RuchAplikacji.Windows1 || klucz == RuchAplikacji.System1) { x.Nazwa = Tr(klucz == RuchAplikacji.Windows1 ? "Windows" : "System i urządzenia"); x.Obraz = Kolo.Rysunek(klucz == RuchAplikacji.Windows1 ? "u-panel" : "komputer"); return x; }
            if (klucz.StartsWith("sklep:", StringComparison.Ordinal)) { var ro = klucz.Substring(6).Split('\\')[0]; x.R = Wszystko.FirstOrDefault(r => r.Aumid != null && r.Aumid.StartsWith(ro + "!", StringComparison.OrdinalIgnoreCase)); } else x.R = Wszystko.FirstOrDefault(r => r.Program && r.Cel != "" && Zapora.Norm(r.Cel) == klucz) ?? Wszystko.FirstOrDefault(r => r.Program && r.Cel != "" && ToSamo(r, a.Sciezka ?? klucz));
            x.Nazwa = x.R != null ? Krotka(x.R.Nazwa).Split('\n')[0] : _nazwyA.TryGetValue(klucz, out var n) ? n : System.IO.Path.GetFileNameWithoutExtension(a.Sciezka ?? klucz); if (x.R == null) x.R = new Rzecz { Id = "ruch:" + klucz, Nazwa = x.Nazwa, Otworz = a.Sciezka ?? "", Cel = a.Sciezka ?? "", Program = true }; return x;
        }
        static void NazwijA(RuchAplikacji.Spis s) { foreach (var x in s.Aplikacje) if (!_nazwyA.ContainsKey(x.Key) && !string.IsNullOrEmpty(x.Value.Sciezka)) try { var v = FileVersionInfo.GetVersionInfo(x.Value.Sciezka); var n = (v.FileDescription ?? "").Trim(); _nazwyA[x.Key] = n.Length > 1 ? n : System.IO.Path.GetFileNameWithoutExtension(x.Value.Sciezka); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { _nazwyA[x.Key] = System.IO.Path.GetFileNameWithoutExtension(x.Value.Sciezka); } }

        const string OZgodzie = "Windows pokazuje to tylko administratorowi, dlatego zapyta o zgodę. Raz na zawsze: mały pomocnik Orbita będzie ruszał razem z Windows i liczył także wtedy, gdy Orbit jest zamknięty. Wyłącznik internetu i Tarcza też przestaną pytać. Zapisuje tylko nazwę programu i ilość danych, bez adresów i treści, wyłącznie na tym komputerze.";
        internal void OtworzRuchSieci()
        {
            Dzwiek.Graj("menu"); Nakladka(); bool jest = true, pyta = false, byl = false; TextBlock teraz = null, wys = null; long o0 = 0, w0 = 0; var st = Stopwatch.StartNew(); var z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; int nr = 0;
            RuchAplikacji.Spis spisA = Sluza.Stala() ? ruchOstatni : null; Dictionary<string, long[]> chwila = null; var tempo = new Dictionary<string, (double o, double w)>(); string jedna = null, szuka = ""; double miejsce = 0; Action naChwile = null;
            void Odczyt()
            {
                if (pyta) return; pyta = true; bool chce = ruchWidok == 2 && Sluza.Stala(); ThreadPool.QueueUserWorkItem(_ =>
                {
                    long o = 0, wy = 0; double s = 0; bool ok = false; RuchAplikacji.Spis sp = null; string ch = null; try { if (nr++ % 20 == 0) RuchSieci.Policz(); foreach (var k in RuchSieci.Karty()) { o += k.o; wy += k.w; } if (chce) { if (spisA == null || nr % 5 == 0) { var t = Sluza.Zapytaj("RUCH"); sp = t == null ? null : RuchAplikacji.Odczytaj(t); if (sp != null) NazwijA(sp); } ch = Sluza.Zapytaj("TERAZ"); } s = st.Elapsed.TotalSeconds; st.Restart(); ok = true; } catch (NetworkInformationException ex) { Dziennik.Blad(ex, "ruch w sieci"); }
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        pyta = false; if (!jest || !ok) return; bool pierwszyA = sp != null && spisA == null; if (sp != null) spisA = ruchOstatni = sp; if (ch != null) { var c = RuchAplikacji.OdczytajChwile(ch); tempo.Clear(); if (chwila != null && s > 0.2) foreach (var x in c) { chwila.TryGetValue(x.Key, out var b); double a1 = x.Value[0] - (b?[0] ?? 0), a2 = x.Value[1] - (b?[1] ?? 0); if (a1 > 0 || a2 > 0) tempo[x.Key] = (Math.Max(0, a1) / s, Math.Max(0, a2) / s); } chwila = c; }
                        if (byl && s > 0.2 && teraz != null && jedna == null) { teraz.Text = RuchSieci.Szybko(Math.Max(0, o - o0) / s); wys.Text = Tr("pobieranie") + "\n" + Tr("wysyłanie ") + RuchSieci.Szybko(Math.Max(0, wy - w0) / s); } o0 = o; w0 = wy; if (!byl || pierwszyA) { byl = true; Rysuj1(); } else naChwile?.Invoke();
                    }));
                });
            }
            void Rysuj1() { naChwile = null; if (nakladka.Visibility != Visibility.Visible) return; if (jedna != null && spisA != null && spisA.Aplikacje.TryGetValue(jedna, out var a)) RysujJedna(OpiszA(jedna, a)); else { jedna = null; RysujR(); } }
            void Kule((string t, string ile, string pod)[] l, Action<FrameworkElement, double, double, bool> Na, double W) { const double D = 182; Kule1(l, D, 1, (k, i) => Na(k, 52 + i * (W - 104 - D) / 3, 126, false)); }
            void Kule1((string t, string ile, string pod)[] l, double D, double s, Action<Kolo, int> poloz)
            {
                for (int i = 0; i < 4; i++) { var k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { IsHitTestVisible = false, Focusable = false }; var a = Kolo.T(l[i].t, 17 * s, null, Kolo.Szary); var b = Kolo.T(l[i].ile, 27 * s); b.TextWrapping = TextWrapping.NoWrap; var e = Kolo.T(l[i].pod, 14 * s, FontWeights.Normal, Kolo.Szary); if (i == 0) { teraz = b; wys = e; } k.Content = Pion(a, b, e); System.Windows.Automation.AutomationProperties.SetName(k, l[i].t + ": " + l[i].ile); poloz(k, i); }
            }
            double Przyciski(Action<FrameworkElement, double, double, bool> Na, double x, double y, IEnumerable<(string t, bool on, Action a)> l, bool fokus) { foreach (var (t, on, a) in l) { var b = Przycisk(Tr(t), 17, a, on); b.Height = 46; Na(b, x, y, false); x += Szer(b) + 12; if (on && fokus) b.Loaded += (s, e) => b.Focus(); } return x; }
            void Legenda(Action<FrameworkElement, double, double, bool> Na) { double xl = 52; foreach (var (t, br) in new[] { ("Wysłane", PanelWindows.Barwa(Zol)), ("Pobrane", Kolo.Mieta) }) { var n = NapisOkna(Tr(t), 17, false, Kolo.Napis, 0); Na(n, xl, 330, true); xl += Szer(n) + 10; Na(new Ellipse { Width = 15, Height = 15, Fill = br }, xl, 334, true); xl += 15 + 20; } }
            void Wykres(Action<FrameworkElement, double, double, bool> Na, double W, bool miesiace, Func<DateTime, RuchSieci.Dzien> dane)
            {
                var d = DateTime.Now; Brush cO = Kolo.Mieta, cW = PanelWindows.Barwa(Zol); int ile = miesiace ? 12 : 14; var s1 = Enumerable.Range(0, ile).Select(i => { var q = miesiace ? new DateTime(d.Year, d.Month, 1).AddMonths(i - ile + 1) : d.Date.AddDays(i - ile + 1); return (q, v: dane(q)); }).ToList();
                double naj = Math.Max(1e6, s1.Max(q => Math.Max(q.v.O, q.v.W))), rzad = Math.Pow(10, Math.Floor(Math.Log10(naj))), krok = naj / rzad > 5 ? 5 * rzad : naj / rzad > 2 ? 2 * rzad : rzad; if (naj / krok < 1.4) krok /= 2; const double h = 306, y0 = 386; double lx = 128, lw = W - 52 - lx, kol = lw / ile, sk = h / naj;
                for (double v = krok; v <= naj * 1.001; v += krok) { Na(new Rectangle { Width = lw, Height = 1, Fill = Kolo.Tor }, lx, y0 + h - v * sk, false); var n = Kolo.T(RuchSieci.Ile(v), 14, FontWeights.Normal, Kolo.Szary); n.Width = 74; n.TextAlignment = TextAlignment.Right; Na(n, 46, y0 + h - v * sk - 10, false); }
                for (int i = 0; i < ile; i++) { var (q, v) = s1[i]; double sz = Math.Min(28, kol * 0.33), sx = lx + (i + 0.5) * kol; foreach (var (il, br, px) in new[] { (v.O, cO, sx - sz - 1.5), (v.W, cW, sx + 1.5) }) { if (il == 0) continue; double wy = Math.Max(4, il * sk); Na(new Rectangle { Width = sz, Height = wy, RadiusX = Math.Min(7, wy / 2), RadiusY = Math.Min(7, wy / 2), Fill = br }, px, y0 + h - wy, false); } bool ost = i == ile - 1; var n = Kolo.T(ost && !miesiace ? Tr("Dziś") : miesiace ? q.ToString("MMM", Ku) : q.Day.ToString(), 15, ost ? FontWeights.Bold : FontWeights.Normal, ost ? null : Kolo.Szary); n.Width = kol; Na(n, sx - kol / 2, y0 + h + 6, false); Na(new Rectangle { Width = kol, Height = h + 30, Fill = Brushes.Transparent, ToolTip = Listwa.Dymek(q.ToString(miesiace ? "MMMM yyyy" : "d MMMM", Ku) + "\n" + PobraneWyslane(v)) }, sx - kol / 2, y0, false); }
            }
            string Tempo1(RuchA a, out string pod) { tempo.TryGetValue(a.Klucz, out var t); pod = Tr("pobieranie") + "\n" + Tr("wysyłanie ") + RuchSieci.Szybko(t.w); return RuchSieci.Szybko(t.o); }
            (string, string, string)[] KuleR() { var d = DateTime.Now; var dzis = RuchSieci.Dnia(d); var mies = RuchSieci.Miesiaca(d); var raz = RuchSieci.Razem(); return new[] { (Tr("Teraz"), teraz?.Text ?? "…", wys?.Text ?? Tr("pobieranie") + "\n" + Tr("wysyłanie ") + "…"), (Tr("Dziś"), RuchSieci.Ile(dzis.Razem), PobraneWyslane(dzis)), (Tr("Ten miesiąc"), RuchSieci.Ile(mies.Razem), PobraneWyslane(mies)), (Tr("Od początku"), RuchSieci.Ile(raz.Razem), PobraneWyslane(raz)) }; }
            (string, string, string)[] KuleA(RuchA a) { var d = DateTime.Now; var dz = RuchDnia(a.A, d); var mi = RuchMiesiaca(a.A, d); var ca = RuchCaly(a.A); string Udzial(long ile, long cale) => cale <= 0 ? "" : Math.Min(100, Math.Round(100.0 * ile / cale)) + "% " + Tr("całego ruchu"); var te = Tempo1(a, out var p0); return new[] { (Tr("Teraz"), te, p0), (Tr("Dziś"), RuchSieci.Ile(dz.Razem), Udzial(dz.Razem, spisA.Aplikacje.Values.Sum(q => RuchDnia(q, d).Razem))), (Tr("Ten miesiąc"), RuchSieci.Ile(mi.Razem), Udzial(mi.Razem, spisA.Aplikacje.Values.Sum(q => RuchMiesiaca(q, d).Razem))), (Tr("Od początku"), RuchSieci.Ile(ca.Razem), PobraneWyslane(ca)) }; }
            string StopkaR() { var dzis = RuchSieci.Dnia(DateTime.Now); return Tr("Wi-Fi dziś ") + RuchSieci.Ile(dzis.WiFiO + dzis.WiFiW) + "   •   " + Tr("Kabel dziś ") + RuchSieci.Ile(dzis.KabelO + dzis.KabelW) + "   •   " + Tr("Liczone od ") + RuchSieci.Od().ToString("d MMMM yyyy", Ku) + "   •   " + Tr("Tylko na tym komputerze"); }
            string StopkaA() => Tr("Liczone od ") + (DateTime.TryParse(spisA.Od, out var od) ? od : DateTime.Now).ToString("d MMMM yyyy", Ku) + "   •   " + Tr("Tylko na tym komputerze");
            void Widok1(int v) { ruchWidok = v; miejsce = 0; Rysuj1(); if (v == 2) Odczyt(); }
            // nowy wygląd: a = jedna aplikacja, null = cały komputer albo lista aplikacji. Wykres zostaje prosty, bo wygięty źle się czyta
            void RysujRE(RuchA a)
            {
                bool apl = a == null && ruchWidok == 2; var w = new OknoElipsy(this); var e = w.E; double s = w.S; w.Tytul(a?.Nazwa ?? Tr("Ruch w sieci"), Tr(a != null ? "Ile danych przeszło przez tę aplikację: internet i sieć domowa razem." : apl ? "Które aplikacje używają internetu i sieci domowej. Kliknij aplikację, żeby zobaczyć więcej." : "Ile danych przeszło przez ten komputer: internet i sieć domowa razem."), a == null ? null : a.Obraz ?? a.R?.Ikona ?? Kolo.Rysunek("programy"));
                double D = 164 * s; Kule1(a == null ? KuleR() : KuleA(a), D, 0.92 * s, (k, i) => w.Poloz(k, D, e.P((i - 1.5) * e.A * 0.28, -0.5))); const double R = -0.24; double x = -e.A * 0.7; bool zakresy = apl && Sluza.Stala();
                (string, string, bool, double, Action) G(string t, bool on, Action b, double od = 0) => (Tr(t), null, on, od, b); var gora = a != null ? new[] { G("Dni", ruchZakres == 0, () => { ruchZakres = 0; Rysuj1(); }), G("Miesiące", ruchZakres != 0, () => { ruchZakres = 1; Rysuj1(); }) } : new[] { G("Dni", ruchWidok == 0, () => Widok1(0)), G("Miesiące", ruchWidok == 1, () => Widok1(1)), G("Aplikacje", apl, () => Widok1(2)) }; if (zakresy) gora = gora.Concat(new[] { ("Dziś", 0), ("Ten miesiąc", 1), ("Od początku", 2) }.Select(q => G(q.Item1, ruchZakres == q.Item2, () => { ruchZakres = q.Item2; miejsce = 0; Rysuj1(); }, q.Item2 == 0 ? 26 * s : 0))).ToArray(); var rz = w.Rzad(R, x, gora); if (szuka == "") { var fo = rz[Math.Max(0, Array.FindIndex(gora, q => q.Item3))]; fo.Loaded += (q, z1) => fo.Focus(); }
                double xl = e.A * 0.7; foreach (var (t, br) in new[] { ("Wysłane", PanelWindows.Barwa(Zol)), ("Pobrane", Kolo.Mieta) }) { w.Napis(Tr(t), R, xl, 1, 16, false, Kolo.Napis); xl -= NapisLuku.Szer(Tr(t), w.F(16), false) + 16 * s; w.Poloz(new Ellipse { Width = 14 * s, Height = 14 * s, Fill = br }, 14 * s, e.P(xl, R)); xl -= 26 * s; }
                if (!apl)
                {
                    bool m = a != null ? ruchZakres != 0 : ruchWidok == 1; Wykres(w.Plaskie(OknoW, 378, 350, -0.12, 0.7), OknoW, m, q => a != null ? m ? RuchMiesiaca(a.A, q) : RuchDnia(a.A, q) : m ? RuchSieci.Miesiaca(q) : RuchSieci.Dnia(q)); if (a == null) w.Napis(StopkaR(), 0.76, 0, 0, 16, false, Kolo.Szary, e.A * 1.25);
                    var dol = new List<(string, string, bool, double, Action)>(); if (a?.R != null && DlaTarczy(a.R) is Chroniony ch) dol.Add((Tr("Osłona tej aplikacji"), null, true, 0, () => { ZamknijNakladke(); DostepDoSieci(ch); })); dol.Add((Tr("Wróć"), null, true, 0, a == null ? ZamknijNakladke : (Action)(() => { jedna = null; teraz = wys = null; Rysuj1(); }))); w.Rzad(a == null ? 0.87 : 0.82, -w.Cala(dol.ToArray()) / 2, dol.ToArray()); if (a != null) naChwile = () => { teraz.Text = Tempo1(a, out var p); wys.Text = p; }; return;
                }
                var wr = (Tr("Wróć"), (string)null, true, 0.0, (Action)ZamknijNakladke); if (!Sluza.Stala())
                {
                    w.Napis(Tr(ruchLaczy ? "Czekam na Twoją zgodę w oknie Windows…" : "Orbit może policzyć każdą aplikację osobno"), -0.04, 0, 0, 25, true, Kolo.Mieta, e.A * 1.5); double r = 0.09; foreach (var q in Wiersze(Tr(OZgodzie), w.F(17), e.A * 1.25)) { w.Napis(q, r, 0, 0, 17, false, Kolo.Szary); r += 0.075; } double sw = w.Szer(Tr("Włącz liczenie aplikacji")) + 40 * s; GuzikLuku(w.C, e, Tr("Włącz liczenie aplikacji"), Math.Max(0.6, r + 0.06), 0, sw, 0.062, w.F(19), true, WlaczLiczenie).Czynny(!ruchLaczy); w.Rzad(0.82, -w.Szer(wr.Item1) / 2, wr); return;
                }
                List<RuchA> l = null; string slad = ""; long naj = 1; var li = new ListaElipsy(w, U.RuchStoi, -0.165, 0.625, wys: 64) { Od = (int)Math.Round(miejsce) }; void Lista() { l = spisA == null || spisA.Blad != null ? new List<RuchA>() : Dane(); slad = string.Join("|", l.Select(q => q.Klucz)); naj = Math.Max(1, l.Count == 0 ? 1 : l.Max(q => q.Zakres.Razem)); li.Pusto = PustoA(); li.Ile = l.Count; li.Rysuj(); }
                li.Wiersz = (c, t, x1, x2, ht) =>
                {
                    RuchA q = null; var b = PasekLuku(c, e, t, x1, x2, ht, () => { jedna = q.Klucz; Dzwiek.Graj("menu"); Rysuj1(); }, out var k, out _); double xi = x1 + 62 * s, od = x1 + 100 * s, kon = x2 - 60 * s, b2 = kon - 100 * s, b1 = b2 - 150 * s, bh = ht * 0.17; var im = ObrazLuku(k, e, null, xi, t, 42 * s * Mniej(e, xi)); var (n1, n2) = DwieLinijki(k, w, t, od, ht, b1 - od - 16 * s); var ile = new NapisLuku(e, "", t, kon, 1, w.F(17), true, Kolo.Napis); k.Children.Add(ile); Pasek1(k, e, t, b1, b2, bh, Kolo.Tor, null); var pw = Pasek1(k, e, t, b1, b2, bh, PanelWindows.Barwa(Zol), null); var po = Pasek1(k, e, t, b1, b2, bh, Kolo.Mieta, null); var dymek = Listwa.Dymek(""); b.ToolTip = dymek;
                    // żółty (wysłane) leży pod miętowym (pobrane) i wystaje za nim
                    void Dl(System.Windows.Shapes.Path p, double ile1) { p.Visibility = ile1 > 0 ? Visibility.Visible : Visibility.Hidden; if (ile1 > 0) p.Data = e.Pas(t, b1, b1 + Math.Min(b2 - b1, Math.Max(5 * s, (b2 - b1) * ile1 / naj)), bh); }
                    return nr => { q = l[nr]; if (q.Obraz != null) { im.Tag = q; im.Source = q.Obraz; } else IkonaDo(im, new Chroniony { R = q.R }); n1.Zmien(q.Nazwa, Kolo.Napis); var (co, br) = StanA(q, q.O + q.W); n2.Zmien(co, br); ile.Zmien(RuchSieci.Ile(q.Zakres.Razem), Kolo.Napis); Dl(pw, q.Zakres.W > 0 ? q.Zakres.Razem : 0); Dl(po, q.Zakres.O); ((TextBlock)dymek.Content).Text = q.Nazwa + "\n" + PobraneWyslane(q.Zakres); System.Windows.Automation.AutomationProperties.SetName(b, q.Nazwa + ": " + RuchSieci.Ile(q.Zakres.Razem)); };
                };
                double sp = w.X(230); var kolej = new[] { ("Najwięcej", 0), ("Teraz działające", 1), ("Nazwa A–Z", 2) }.Select(q => G(q.Item1, U.RuchKolej == q.Item2, () => { U.RuchKolej = q.Item2; Zapisz(); miejsce = 0; Rysuj1(); })).Concat(new[] { G("Wyżej", false, () => li.Przesun(1 - li.Naraz), 20 * s), G("Niżej", false, () => li.Przesun(li.Naraz - 1)) }).ToArray(); double cale = w.Cala(kolej) + w.Odstep + sp, x0 = -cale / 2; var dr = w.Rzad(0.7, x0, kolej); var pole = w.Szukaj(x0 + cale - sp / 2, sp, szuka, t => { szuka = t; li.Od = 0; Lista(); }, "Szukaj aplikacji", 0.7); if (szuka != "") pole.Loaded += (q, z1) => { pole.Focus(); pole.CaretIndex = pole.Text.Length; };
                li.Mozna = (g, d) => { miejsce = li.Od; dr[3].Czynny(g); dr[4].Czynny(d); }; if (spisA != null) { var st = StopkaA(); double sz = NapisLuku.Szer(st, w.F(16), false), sg = w.Szer(Tr("Wyłącz liczenie")), xs = -(sz + sg + w.Szer(wr.Item1) + w.Odstep + 20 * s) / 2; w.Napis(st, 0.84, xs, -1, 16, false, Kolo.Szary); w.Rzad(0.84, xs + sz + 20 * s, (Tr("Wyłącz liczenie"), null, false, 0, WylaczLiczenie), wr); } else w.Rzad(0.84, -w.Szer(wr.Item1) / 2, wr); Lista();
                // kolejność zmienia się sama tylko wtedy, gdy nikt akurat nie celuje w listę
                naChwile = () => { if (spisA == null) return; var nowe = Dane(); if (l.Count == 0 || !li.Zajeta && string.Join("|", nowe.Select(q => q.Klucz)) != slad) { Lista(); return; } var po = nowe.ToDictionary(q => q.Klucz); for (int i = 0; i < l.Count; i++) if (po.TryGetValue(l[i].Klucz, out var n)) l[i] = n; naj = Math.Max(1, l.Max(q => q.Zakres.Razem)); li.Rysuj(); };
            }
            void RysujR()
            {
                if (WElipsie) { RysujRE(null); return; }
                bool apl = ruchWidok == 2; const double W = OknoW, H = OknoH; PanelSieci(W, H, Tr("Ruch w sieci"), Tr(apl ? "Które aplikacje używają internetu i sieci domowej. Kliknij aplikację, żeby zobaczyć więcej." : "Ile danych przeszło przez ten komputer: internet i sieć domowa razem."), null, ZamknijNakladke, out var Na, SkalaOkna(H));
                Kule(KuleR(), Na, W);
                double x = Przyciski(Na, 52, 318, new[] { ("Dni", ruchWidok == 0, (Action)(() => Widok1(0))), ("Miesiące", ruchWidok == 1, () => Widok1(1)), ("Aplikacje", apl, () => Widok1(2)) }, szuka == ""); Legenda(Na);
                if (!apl) { bool m = ruchWidok == 1; Wykres(Na, W, m, q => m ? RuchSieci.Miesiaca(q) : RuchSieci.Dnia(q)); Na(new Przewijany(NapisOkna(StopkaR(), 17, false, Kolo.Szary, 0), W - 260), 56, H - 68, false); return; }
                if (!Sluza.Stala()) { RysujZgode(Na, W); return; } Na(new Rectangle { Width = 1, Height = 30, Fill = Kolo.Linia }, x + 2, 326, false); Przyciski(Na, x + 15, 318, new[] { ("Dziś", 0), ("Ten miesiąc", 1), ("Od początku", 2) }.Select(q => (q.Item1, ruchZakres == q.Item2, (Action)(() => { ruchZakres = q.Item2; miejsce = 0; Rysuj1(); }))), false);
                RysujListe(Na, W, H);
            }
            // bez zgody nie ma czego pokazać: mówimy dlaczego i co się stanie po kliknięciu
            void RysujZgode(Action<FrameworkElement, double, double, bool> Na, double W)
            {
                var g = new Border { Width = W - 104, Height = 320, CornerRadius = new CornerRadius(40), Background = Kolo.TloPola, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }; var t = Kolo.T(Tr(ruchLaczy ? "Czekam na Twoją zgodę w oknie Windows…" : "Orbit może policzyć każdą aplikację osobno"), 26, null, Kolo.Mieta); var o = Kolo.T(Tr(OZgodzie), 18, FontWeights.Normal, Kolo.Szary); o.Width = W - 200; o.Margin = new Thickness(0, 14, 0, 22); var b = Przycisk(Tr("Włącz liczenie aplikacji"), 20, WlaczLiczenie, true); b.Height = 58; b.HorizontalAlignment = HorizontalAlignment.Center; b.Czynny(!ruchLaczy); g.Child = Pion(t, o, b); Na(g, 52, 392, false);
            }
            void WlaczLiczenie()
            {
                if (ruchLaczy) return; ruchLaczy = true; Rysuj1(); string sid; using (var ja = System.Security.Principal.WindowsIdentity.GetCurrent()) sid = ja.User.Value;
                ThreadPool.QueueUserWorkItem(_ => { var blad = Sluza.Zrob("STALE", sid); Dispatcher.BeginInvoke(new Action(() => { ruchLaczy = false; if (jest) { Rysuj1(); Odczyt(); } if (blad == null && Sluza.Stala()) MeldujZmiane(Meldunki.Gotowe, Tr("Liczenie aplikacji włączone"), Tr("Windows nie będzie już pytać o zgodę")); else MeldujZmiane(Meldunki.Blad, Tr("Liczenie aplikacji nie ruszyło"), blad ?? Tr("Windows nie pozwolił założyć pomocnika")); })); });
            }
            void WylaczLiczenie() => Pytanie(Tr("Wyłączyć liczenie aplikacji? Zebrane liczby znikną, a Windows znowu będzie pytać o zgodę przy wyłączniku internetu i Tarczy."), Tr("Wyłącz liczenie"), () => ThreadPool.QueueUserWorkItem(_ => { var blad = Sluza.Zrob("NIESTALE"); Dispatcher.BeginInvoke(new Action(() => MeldujZmiane(blad == null ? Meldunki.Gotowe : Meldunki.Blad, Tr(blad == null ? "Liczenie aplikacji wyłączone" : "Liczenie aplikacji działa dalej"), blad ?? Tr("Pomocnik Orbita zniknie z komputera za chwilę")))); }));
            List<RuchA> Dane() { var w = spisA.Aplikacje.Select(q => { var a = OpiszA(q.Key, q.Value); a.Zakres = ruchZakres == 0 ? RuchDnia(q.Value, DateTime.Now) : ruchZakres == 1 ? RuchMiesiaca(q.Value, DateTime.Now) : RuchCaly(q.Value); if (tempo.TryGetValue(q.Key, out var t)) { a.O = t.o; a.W = t.w; } return a; }).Where(a => (a.Zakres.Razem > 0 || a.O + a.W > 0) && (szuka == "" || Ma(a.Nazwa, szuka))); return (U.RuchKolej == 2 ? w.OrderBy(a => a.Nazwa, StringComparer.CurrentCultureIgnoreCase) : U.RuchKolej == 1 ? w.OrderByDescending(a => a.O + a.W).ThenByDescending(a => a.Zakres.Razem) : w.OrderByDescending(a => a.Zakres.Razem)).ToList(); }
            (string, Brush) StanA(RuchA a, double szybko) { bool osl = a.R != null && PoziomPliku(a.R.Cel) > 0; return (szybko > 0 ? Tr("teraz ") + RuchSieci.Szybko(szybko) : Tr(osl ? "za osłoną" : "teraz cicho"), osl ? PanelWindows.Barwa(Zol) : Kolo.Szary); }
            string PustoA() => spisA == null ? Tr("Pytam pomocnika…") : spisA.Blad != null ? Tr("Windows nie pozwala teraz liczyć aplikacji: ") + spisA.Blad : Tr(szuka != "" ? "Nie ma takiej aplikacji" : "Żadna aplikacja jeszcze nic nie wysłała ani nie pobrała");
            void RysujListe(Action<FrameworkElement, double, double, bool> Na, double W, double H)
            {
                var d = DateTime.Now; var (linia, x) = PoleSzukania("Szukaj aplikacji"); linia.Width = 270; linia.Height = 46; linia.CornerRadius = new CornerRadius(23); x.Text = szuka; Na(linia, 52, 684, true); if (szuka != "") x.Loaded += (s, e) => { x.Focus(); x.CaretIndex = x.Text.Length; };
                var pole1 = new Canvas(); Na(pole1, 52, 380, false); global::VelivoOrbit.Spis sp = null; const double Rz = 57, LH = 5 * Rz, Sz = (OknoW - 122) / 2, Pas = 130; Button wy = null, ni = null; var odswiez = new List<Action>(); List<RuchA> l = null; string slad = "";
                void Lista()
                {
                    pole1.Children.Clear(); odswiez.Clear(); if (spisA == null || spisA.Blad != null || (l = Dane()).Count == 0) { var pu = NapisOkna(PustoA(), 19, false, Kolo.Szary, 0); Canvas.SetTop(pu, 40); pole1.Children.Add(pu); l = l ?? new List<RuchA>(); if (spisA == null || l.Count == 0 || spisA.Blad != null) { sp = null; wy?.Czynny(false); ni?.Czynny(false); return; } }
                    slad = string.Join("|", l.Select(q => q.Klucz)); long naj = Math.Max(1, l.Max(q => q.Zakres.Razem)); sp = new global::VelivoOrbit.Spis((l.Count + 1) / 2, Rz, W - 104, Math.Min(LH, (l.Count + 1) / 2 * Rz), miejsce, i => { var c = new Canvas(); for (int j = 0; j < 2 && i * 2 + j < l.Count; j++) { var e = WierszA(l[i * 2 + j], naj); Canvas.SetLeft(e, j * (Sz + 18)); Canvas.SetTop(e, 3); c.Children.Add(e); } return c; }, 1); pole1.Children.Add(sp); void Str() { miejsce = sp.Teraz; ni?.Czynny(sp.VerticalOffset < sp.ScrollableHeight - 1); wy?.Czynny(sp.VerticalOffset > 1); } sp.ScrollChanged += (s, e) => Str(); sp.Loaded += (s, e) => Str();
                }
                Button WierszA(RuchA a, long naj)
                {
                    var b = Przycisk("", 18, () => { jedna = a.Klucz; Dzwiek.Graj("menu"); Rysuj1(); }, false); b.Template = _kafel; b.Width = Sz; b.Height = 51; b.Padding = new Thickness(18, 0, 18, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left; var c = new Canvas { Width = Sz - 38, Height = 45 }; void N(FrameworkElement e, double px, double py) { Canvas.SetLeft(e, px); Canvas.SetTop(e, py); c.Children.Add(e); }
                    var im = new Image { Width = 36, Height = 36 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); if (a.Obraz != null) im.Source = a.Obraz; else IkonaDo(im, new Chroniony { R = a.R }); N(im, 0, 4); N(new Przewijany(Lad(a.Nazwa, 17, true), 172), 48, 1); var pod = Lad("", 13.5, false, Kolo.Szary); N(new Przewijany(pod, 172), 48, 23); N(new Border { Width = Pas, Height = 10, CornerRadius = new CornerRadius(5), Background = Kolo.Tor }, 232, 17.5);
                    var po = new Border { Height = 10, Background = Kolo.Mieta }; var ws = new Border { Height = 10, Background = PanelWindows.Barwa(Zol) }; var pas = new StackPanel { Orientation = Orientation.Horizontal, Height = 10, Clip = new RectangleGeometry(new Rect(0, 0, Pas, 10), 5, 5) }; pas.Children.Add(po); pas.Children.Add(ws); N(pas, 232, 17.5); var ile = Lad("", 17, true); var gi = new Grid { Width = 92, Height = 30 }; ile.HorizontalAlignment = HorizontalAlignment.Right; gi.Children.Add(ile); N(gi, Sz - 38 - 92, 10);
                    void Od() { if (spisA.Aplikacje.TryGetValue(a.Klucz, out var ap)) a.Zakres = ruchZakres == 0 ? RuchDnia(ap, d) : ruchZakres == 1 ? RuchMiesiaca(ap, d) : RuchCaly(ap); tempo.TryGetValue(a.Klucz, out var t); var (co, br) = StanA(a, t.o + t.w); pod.Text = co; pod.Foreground = br; ile.Text = RuchSieci.Ile(a.Zakres.Razem); po.Width = Math.Min(Pas, Pas * a.Zakres.O / naj); ws.Width = Math.Min(Pas - po.Width, Pas * a.Zakres.W / naj); System.Windows.Automation.AutomationProperties.SetName(b, a.Nazwa + ": " + ile.Text); }
                    Od(); odswiez.Add(Od); b.ToolTip = Listwa.Dymek(a.Nazwa + "\n" + PobraneWyslane(a.Zakres)); b.Content = c; return b;
                }
                double nx = Przyciski(Na, 52, 684, new[] { ("Najwięcej", 0), ("Teraz działające", 1), ("Nazwa A–Z", 2) }.Select(q => (q.Item1, U.RuchKolej == q.Item2, (Action)(() => { U.RuchKolej = q.Item2; Zapisz(); miejsce = 0; Rysuj1(); }))), false); wy = Przycisk(Tr("Wyżej"), 17, () => sp?.Przesun(-4), false); ni = Przycisk(Tr("Niżej"), 17, () => sp?.Przesun(4), false); wy.Height = ni.Height = 46; Na(wy, nx + 12, 684, false); Na(ni, nx + 24 + Szer(wy), 684, false);
                x.TextChanged += (s, e) => { szuka = x.Text.Trim(); miejsce = 0; Lista(); }; Lista(); if (spisA != null) { var no = NapisOkna(StopkaA(), 17, false, Kolo.Szary, 0); Na(no, 56, H - 68, false); var wl = Przycisk(Tr("Wyłącz liczenie"), 15, WylaczLiczenie, false); wl.Height = 40; Na(wl, 56 + Szer(no) + 24, H - 77, false); }
                // kolejność zmienia się sama tylko wtedy, gdy nikt akurat nie celuje w listę
                naChwile = () => { if (spisA == null) return; if (sp == null || !pole1.IsMouseOver && !pole1.IsKeyboardFocusWithin && string.Join("|", Dane().Select(q => q.Klucz)) != slad) { Lista(); return; } foreach (var a in odswiez) a(); };
            }
            void RysujJedna(RuchA a)
            {
                if (WElipsie) { RysujRE(a); return; }
                const double W = OknoW, H = OknoH; var d = DateTime.Now; int m1 = ruchZakres == 0 ? 0 : 1; PanelSieci(W, H, a.Nazwa, Tr("Ile danych przeszło przez tę aplikację: internet i sieć domowa razem."), a.Obraz ?? a.R?.Ikona ?? Kolo.Rysunek("programy"), () => { jedna = null; teraz = wys = null; Rysuj1(); }, out var Na, SkalaOkna(H));
                Kule(KuleA(a), Na, W);
                Przyciski(Na, 52, 318, new[] { ("Dni", m1 == 0, (Action)(() => { ruchZakres = 0; Rysuj1(); })), ("Miesiące", m1 == 1, () => { ruchZakres = 1; Rysuj1(); }) }, true); Legenda(Na); Wykres(Na, W, m1 == 1, q => m1 == 1 ? RuchMiesiaca(a.A, q) : RuchDnia(a.A, q)); if (a.R != null && DlaTarczy(a.R) is Chroniony ch) { var b = Przycisk(Tr("Osłona tej aplikacji"), 18, () => { ZamknijNakladke(); DostepDoSieci(ch); }, true); b.Height = 50; Na(b, 52, H - 82, false); }
                naChwile = () => { teraz.Text = Tempo1(a, out var p); wys.Text = p; };
            }
            if (oslony == null) CzytajOslony(null); poZamknieciu = () => { jest = false; z.Stop(); PoPowrocie(() => { if (WidacSiec) Rysuj(null, false); }); }; z.Tick += Dziennik.Pewnie(Odczyt); z.Start(); Rysuj1(); Odczyt(); PierwszyRaz("ruch", true);
        }
    }
}
