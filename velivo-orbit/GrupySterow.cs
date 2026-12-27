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
    sealed class WpisSterow { internal string K; internal IntPtr H; internal Rzecz R; internal string Prog; internal bool Teraz; }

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
        internal string NazwaWpisu(WpisSterow x) => x.R != null ? Krotka(x.R.Nazwa).Split('\n')[0] : RzeczProgramu(x.Prog) is Rzecz r ? Krotka(r.Nazwa).Split('\n')[0] : System.IO.Path.GetFileNameWithoutExtension(x.Prog);

        internal void DoGrupy(string klucz, string nazwa, string m)
        {
            U.SteryGrupy = U.SteryGrupy ?? new Dictionary<string, string>(); U.SteryGrupy[klucz] = m; if (klucz.StartsWith("r:", StringComparison.Ordinal) && !U.Listwa.Contains(klucz.Substring(2))) U.Listwa.Add(klucz.Substring(2));   // wybrany ręcznie zostaje w Sterach także wtedy, gdy nie działa
            Dzwiek.Graj("odlozenie"); Zapisz(); OdswiezStery(); Powiedz(m == NaWierzchu ? nazwa + Tr(" stoi teraz na wierzchu Sterów") : nazwa + Tr(" jest teraz w grupie: ") + NazwaGrupy(m));
        }
        void WybierzGrupe(string klucz, string nazwa)
        {
            var l = new[] { NaWierzchu }.Concat(PlanetySterow()).Concat(new[] { Pozostale }).ToList(); string jest = null; U.SteryGrupy?.TryGetValue(klucz, out jest);
            Wybierz(Tr("Gdzie w Sterach?"), jest == null ? -1 : l.IndexOf(jest), l.Select(m => (NazwaGrupy(m), (Action)(() => DoGrupy(klucz, nazwa, m)))).ToList(), l.Select(m => m == Pozostale ? "o-wiecej" : m == NaWierzchu ? "o-listwa" : RysunekDla(m)).ToArray());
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
            }, true, "o-dodaj", "o-listwa", "o-zamien");
        }

        // ---------- łuk ----------
        const double WpisD = 62, Pierwszy = 158, CoIle = 104;
        internal static double ZasiegLuku(int ile) { double r = Pierwszy; while ((ile -= WRzedzie(r)) > 0 && r < Pierwszy + 2 * CoIle) r += CoIle; return r + 62; }
        static int WRzedzie(double r) => (int)(0.66 * Math.PI * r / 92) + 1;
        // c = środek grupy na płótnie; łuk rozwija się nad nim
        internal void RysujLuk(Canvas pl, Point c, string m, List<WpisSterow> l, Action zamknij, Action<Action> wKosmosie)
        {
            double zew = ZasiegLuku(l.Count), we = Pierwszy - 58; Point P(double r, double a) => new Point(c.X + r * Math.Cos(a), c.Y - 10 + r * Math.Sin(a)); double a0 = 1.04 * Math.PI, a1 = 1.96 * Math.PI; var g = new StreamGeometry();
            using (var s = g.Open()) { s.BeginFigure(P(zew, a0), true, true); s.ArcTo(P(zew, a1), new Size(zew, zew), 0, false, SweepDirection.Clockwise, true, false); s.LineTo(P(we, a1), true, false); s.ArcTo(P(we, a0), new Size(we, we), 0, false, SweepDirection.Counterclockwise, true, false); } g.Freeze();
            pl.Children.Add(new Path { Data = g, Fill = Kolo.TloDymka, Stroke = Kolo.Mieta, StrokeThickness = 1.4 }); double r1 = Pierwszy;
            int nr = 0; while (nr < l.Count && r1 < zew)
            {
                int tu = Math.Min(WRzedzie(r1), l.Count - nr); for (int i = 0; i < tu; i++)
                {
                    var x = l[nr + i]; double a = Math.PI * (tu == 1 ? 1.5 : tu == 2 ? 1.36 + 0.28 * i : 1.17 + 0.66 * i / (tu - 1)); var p = new Point(c.X + r1 * Math.Cos(a), c.Y - 18 + r1 * Math.Sin(a)); var nazwa = l.Count(q => q.K == x.K) > 1 && x.H != IntPtr.Zero ? Win.Tytul(x.H) : NazwaWpisu(x);
                    var k = new Kolo(WpisD, Kolo.TloProgram, x.H != IntPtr.Zero ? Kolo.Mieta : Kolo.Linia) { ToolTip = Listwa.Dymek(nazwa) }; k.Tag = x.Teraz ? 3.5 : 1.2; k.Sama(x.R?.Ikona ?? (x.H != IntPtr.Zero ? IkonaProgramu(x.Prog, z => { if (z != null) k.Obraz(z); }) : null), nazwa, WpisD * 0.6); if (x.H == IntPtr.Zero && x.R.Ikona == null) DajIkone(x.R, z => k.Obraz(z)); Pasek.Kreska(k, x.H == IntPtr.Zero ? 0 : x.Teraz ? 18 : 8);
                    k.Click += (s, e) => { zamknij(); if (x.H != IntPtr.Zero) IdzDo(x.H); else Otworz(x.R, Srodek()); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; zamknij(); if (x.H != IntPtr.Zero) MenuOkna(x.H, x.Prog); else wKosmosie(() => Menu(new Kolo(WpisD, Kolo.TloProgram, Kolo.Linia) { R = x.R, Srodek = Srodek() }, Srodek())); };
                    k.Postaw(pl, p); if (Anim) k.Wplyn(new Point(c.X, c.Y - 18), false, (nr + i) * 14); if (nr + i == 0) k.Focus();
                    var t = Kolo.T(nazwa, 13); t.MaxWidth = 92; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.IsHitTestVisible = false; t.Measure(new Size(92, 40)); Canvas.SetLeft(t, p.X - t.DesiredSize.Width / 2); Canvas.SetTop(t, p.Y + WpisD / 2 + 8); pl.Children.Add(t);
                }
                nr += tu; r1 += CoIle;
            }
            var na = Kolo.T(NazwaGrupy(m), 17); na.MaxWidth = 150; na.TextWrapping = TextWrapping.NoWrap; na.TextTrimming = TextTrimming.CharacterEllipsis; var ul = Przycisk(Tr("Ułóż"), 13, () => { zamknij(); wKosmosie(() => UlozGrupe(m, l)); }, false); ul.Padding = new Thickness(12, 1, 12, 3); ul.HorizontalAlignment = HorizontalAlignment.Center; ul.Margin = new Thickness(0, 4, 0, 0);
            var sp = new StackPanel(); sp.Children.Add(na); sp.Children.Add(ul); var tab = new Border { Child = sp, CornerRadius = new CornerRadius(20), Background = Kolo.TloDymka, Padding = new Thickness(12, 4, 12, 7) }; tab.Measure(new Size(200, 90)); Canvas.SetLeft(tab, c.X - tab.DesiredSize.Width / 2); Canvas.SetTop(tab, c.Y - 34 - tab.DesiredSize.Height); pl.Children.Add(tab);
        }
        // w Kosmosie łuk leży na zwykłej nakładce: Esc, kontroler i kliknięcie obok działają jak w każdym menu
        internal void PokazGrupe(string m, List<WpisSterow> l, FrameworkElement przy)
        {
            var c = przy.TranslatePoint(new Point(przy.ActualWidth / 2, przy.ActualHeight / 2), Ekran); Dzwiek.Graj("menu"); Nakladka(); double z = ZasiegLuku(l.Count) + 8; c.X = Math.Max(z, Math.Min(Ekran.ActualWidth - z, c.X)); RysujLuk(nakladka, c, m, l, ZamknijNakladke, a => a());
        }
        internal bool UkladaTeraz => uklada;
        internal void ZwyklaKolejnosc() { U.KolejSterow.Clear(); Dzwiek.Graj("odlozenie"); Zapisz(); OdswiezStery(); Rysuj(null, false); Powiedz(Tr("Stery mają znowu zwykłą kolejność")); }
        internal void UstawDziureSterow(ObrazDziury o) => o.Ustaw(dziuraKat, Pelnosc(koszIle), 0);
    }
}
