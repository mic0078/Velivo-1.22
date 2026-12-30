using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // na którym pulpicie jest które okno. Pulpit to tylko podział otwartych programów: żadnego cudzego okna nie chowamy (schowane bywa potem czarne), więc nic nie może zginąć nawet przy awarii.
    // Nazwy pulpitów są w układzie, przydział okien żyje tyle, co same okna
    sealed class Pulpity
    {
        internal const int Najwiecej = 6;
        readonly Uklad u; readonly Dictionary<IntPtr, int> gdzie = new Dictionary<IntPtr, int>(); internal int Teraz { get; private set; } internal void NaChwile(int p) => Teraz = p;
        internal Action Zmieniony;   // inny pulpit ma swoje tło i swoją kulę
        internal Pulpity(Uklad u) { this.u = u; Wyrownaj(); }
        // po zmianie liczby pulpitów albo całych ustawień
        internal void Wyrownaj() { if (Teraz >= Ile) Teraz = 0; if (u.Strona >= Ile) u.Strona = Teraz; u.WyrownajPulpity(); TloKosmosu.Pamieta = Ile > 1 ? 2 : 1; }
        internal int Ile => Math.Max(1, u.Pulpity.Count);
        internal string Nazwa(int i) => i < u.Pulpity.Count ? u.Pulpity[i] : Tr("Pulpit ") + (i + 1);
        internal int Poprzedni { get; private set; } = -1;   // na którym był przedtem
        internal void Przejdz(int i) { i = Math.Max(0, Math.Min(Ile - 1, i)); if (i == Teraz) return; Poprzedni = Teraz; Teraz = i; Zmieniony?.Invoke(); }
        // nowe okna należą do pulpitu, na którym się otworzyły; zamknięte wypadają (Windows używa uchwytów ponownie)
        internal List<IntPtr> Uaktualnij(IEnumerable<IntPtr> otwarte) { var o = new HashSet<IntPtr>(otwarte); foreach (var h in gdzie.Keys.Where(h => !o.Contains(h)).ToList()) gdzie.Remove(h); var nowe = o.Where(h => !gdzie.ContainsKey(h)).ToList(); foreach (var h in nowe) gdzie[h] = Teraz; return nowe; }
        internal int Gdzie(IntPtr h) => gdzie.TryGetValue(h, out var i) ? i : Teraz;
        internal bool Tutaj(IntPtr h) => Gdzie(h) == Teraz;
        internal void Przenies(IntPtr h, int i) => gdzie[h] = i;
        // pierwszy nowy nadaje też nazwę temu, który był od zawsze
        internal int Nowy(string nazwa) { if (u.Pulpity.Count == 0) u.Pulpity.Add(Nazwa(0)); u.Pulpity.Add(nazwa); Wyrownaj(); return u.Pulpity.Count - 1; }
        // programy z usuniętego pulpitu przechodzą na sąsiedni
        internal void Usun(int i) { if (Ile < 2) return; Poprzedni = -1; int n = Math.Max(0, i - 1); u.Pulpity.RemoveAt(i); u.BezPulpitu(i); int Po(int x) => x == i ? n : x > i ? x - 1 : x; foreach (var h in gdzie.Keys.ToList()) gdzie[h] = Po(gdzie[h]); Teraz = Po(Teraz); if (u.Pulpity.Count == 1) u.Pulpity.Clear(); Wyrownaj(); Zmieniony?.Invoke(); }
    }

    // 🖼 obraz okna programu do kuli w podglądzie; tylko w pamięci i tylko, gdy podgląd jest otwarty
    static class Podglad
    {
        internal const int Bok = 420;
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint co);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr d, int m);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        // środkowy kwadrat okna w punktach; null = Windows nie dał obrazu (schowane, zawieszone albo chronione)
        internal static int[] Zlap(IntPtr h, int bok = Bok) { using (var s = new Stale()) return s.Zlap(h, bok, null); }
        // jedno okno łapane wiele razy z rzędu (film na żywo): te same miejsca w pamięci na każdą klatkę
        internal sealed class Stale : IDisposable
        {
            readonly Rogi.Plotno okno = new Rogi.Plotno(), kula = new Rogi.Plotno(); int[] zapas;
            // cel = tablica do ponownego użycia; inna wielkość albo null = nowa
            internal int[] Zlap(IntPtr h, int bok, int[] cel)
            {
                if (!IsWindowVisible(h) || IsIconic(h) || !Rogi.NaPlotno(h, okno)) return null; int w = okno.W, wy = okno.H, b = Math.Min(w, wy); if (b < 60 || !kula.Ustaw(bok, bok)) return null;
                SetStretchBltMode(kula.Dc, 4); if (!StretchBlt(kula.Dc, 0, 0, bok, bok, okno.Dc, (w - b) / 2, (wy - b) / 2, b, b, 0x00CC0020)) return null; GdiFlush(); int n = bok * bok; var p = cel?.Length == n ? cel : zapas?.Length == n ? zapas : new int[n]; zapas = null; Marshal.Copy(kula.Bity, p, 0, p.Length);
                for (int i = 0; i < p.Length; i += 7) if ((p[i] & 0xFFFFFF) != 0) return p; if (p != cel) zapas = p; return null;
            }
            public void Dispose() { okno.Dispose(); kula.Dispose(); }
        }
        internal static ImageSource Obraz(int[] p, int bok = Bok) { var b = BitmapSource.Create(bok, bok, 96, 96, PixelFormats.Bgr32, null, p, bok * 4); b.Freeze(); return b; }
    }

    sealed partial class Okno
    {
        Pulpity pulpity; internal Pulpity Pulpit => pulpity ?? (pulpity = new Pulpity(U) { Zmieniony = ZmienionyPulpit });
        internal const string ZnakZestawu = "M12,3 L21,8 L12,13 L3,8 Z M3,12 L12,17 L21,12 M3,16 L12,21 L21,16"; const string ZnakOkien = "M3,5 H14 V13 H3 Z M10,13 V19 H21 V9.5 H14";
        static bool ToPulpit(string m) => m != null && m.StartsWith("p:", StringComparison.Ordinal);
        internal List<(IntPtr h, string prog)> OtwarteTutaj() => OtwarteWszedzie().Where(x => Pulpit.Tutaj(x.h) || Strona(x.h) >= 0).ToList();
        internal List<(IntPtr h, string prog)> OtwarteWszedzie() { var l = Win.Dzialajace().SelectMany(x => x.Value.Select(h => (h, prog: x.Key))).ToList(); var nowe = Pulpit.Uaktualnij(l.Select(x => x.h)); if (CelTrwa) foreach (var h in nowe) Pulpit.Przenies(h, celPulpit); if (nowe.Count > 0 && oczekiwane.Count > 0) NaSwojPulpit(l.Where(x => nowe.Contains(x.h)).ToList()); Zanotuj(l, DateTime.Now); schowane.RemoveWhere(h => !Win.Zwiniete(h)); return l.Where(x => !schowane.Contains(x.h) && EkranOkna(x.h) == null).ToList(); }

        // „Otwarte: 3” na listwie; przy kilku pulpitach nazwa tego, na którym jesteś
        internal string NapisOtwarte(int ile, int strona = -1) => (strona >= 0 ? Pulpit.Nazwa(PulpitStrony(strona)) : Pulpit.Ile > 1 ? Pulpit.Nazwa(Pulpit.Teraz) : Tr("Otwarte")) + ": " + ile;
        // Program otwiera się na tym pulpicie, na którym się go kliknęło, także gdy działa już na drugim (przechodzi stamtąd) i gdy przed pokazaniem okna Windows na chwilę wróci do programu z drugiej połowy: wszystko trafiało na lewą (dziennik właściciela 2026-12-29)
        int celPulpit = -1, celOd; bool CelTrwa => ObaTeraz && celPulpit >= 0 && celPulpit < Pulpit.Ile && unchecked(Environment.TickCount - celOd) < 40000;
        Rzecz celRzecz; void ZapamietajCel(Rzecz r) { celPulpit = ObaTeraz ? Pulpit.Teraz : -1; celOd = Environment.TickCount; celRzecz = r; }
        // połowa, na której właśnie otwiera się ten program: jego pierwsze okienko (powitanie, pytanie) staje od razu na niej
        int StronaOtwieranego(IntPtr h) => CelTrwa && celRzecz != null && ToSamo(celRzecz, Win.Program(h)) ? celPulpit == obaL ? 0 : celPulpit == obaP ? 1 : -1 : -1;
        void NaCel(IntPtr h) { if (CelTrwa && Pulpit.Gdzie(h) != celPulpit) Pulpit.Przenies(h, celPulpit); }
        internal void PracujTu(int strona) { if (strona >= 0 && ObaTeraz) Pulpit.Przejdz(PulpitStrony(strona)); }
        // przy dwóch pulpitach obok siebie: tylko programy jednej połowy
        internal List<(IntPtr h, string prog)> OtwarteStrony(int s) { var l = OtwarteTutaj(); return s < 0 ? l : l.Where(x => Strona(x.h) == s).ToList(); }
        internal int StronaKosmosu => !ObaTeraz || polowa < 0 ? -1 : rysujeDrugi ? 1 - polowa : polowa;
        internal void KosmosStrony(int s) { if (s >= 0 && ObaTeraz) { Pulpit.Przejdz(PulpitStrony(s)); polowaChciana = s; } DoKregow(); }
        internal void Otwarte() { Ukladaj(false); if (w.T == Typ.Otwarte) { Rysuj(null, true); return; } Wejdz(new Widok { T = Typ.Otwarte, Tytul = Tr("Otwarte programy") }, null); }

        // ---------- podgląd ----------
        readonly Dictionary<IntPtr, ImageSource> obrazy = new Dictionary<IntPtr, ImageSource>(); DispatcherTimer podglad; bool lapie; string widac = "";
        static string Spis(IEnumerable<(IntPtr h, string prog)> l) => string.Join("|", l.Select(x => x.h.ToString()).OrderBy(x => x));
        List<Punkt> PunktyOtwarte() { var l = WOtwartych(); widac = Spis(l); return l.Select(x => new Punkt { H = x.h, T = Win.Tytul(x.h), Prog = x.prog, A = p => IdzDo(x.h) }).ToList(); }
        internal void IdzDo(IntPtr h) { Dzwiek.Graj("program"); if (EkranOkna(h) == null) Pulpit.Przejdz(Pulpit.Gdzie(h)); PokazProgram(h); }
        // najpierw miejsce i nasza ramka, potem okno na wierzch: w odwrotnej kolejności przez chwilę widać było pasek tytułu Windows (nagranie właściciela 2026-12-27)
        internal void PokazProgram(IntPtr h) { var p = PrzO(h); bool nasz = p?.Zwykle(h) == false, od = nasz && Win.Widoczne(h); if (od) p.Pokaz(h); Win.Pokaz(h); if (nasz && !od) p.Pokaz(h); }
        // obraz programu w kuli: przycięty do koła, z tym samym światłem co inne kule, u dołu ikona i nazwa
        void TrescOkna(Kolo k, Punkt x, double d)
        {
            var g = new Grid { Width = d - 4, Height = d - 4 }; var obraz = new Ellipse { Visibility = Visibility.Collapsed }; var ikona = new Image { Width = d * 0.4, Height = d * 0.4, Margin = new Thickness(0, 0, 0, d * 0.12) }; g.Children.Add(ikona); g.Children.Add(obraz);
            foreach (var s in new[] { "KulaBrzeg", "KulaOdbicie" }) { var e = new Ellipse { IsHitTestVisible = false }; Z(e, Shape.FillProperty, s); g.Children.Add(e); }
            var mala = new Image { Width = 18, Height = 18, Margin = new Thickness(0, 0, 6, 0) }; void Ikona(ImageSource i) { ikona.Source = i; mala.Source = i; mala.Visibility = i == null ? Visibility.Collapsed : Visibility.Visible; } Ikona(IkonaProgramu(x.Prog, Ikona));
            var t = Kolo.T(x.T, Math.Max(12, d * 0.072)); t.VerticalAlignment = VerticalAlignment.Center; var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(Kolo.ZSiecia(mala, ProgramWSieci(x.Prog))); sp.Children.Add(new Przewijany(t, d * 0.5));
            g.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Kolo.TloDymka, Padding = new Thickness(9, 3, 10, 4), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, d * 0.15), Child = sp });
            k.H = x.H; k.Podglad = obraz; k.Content = g; System.Windows.Automation.AutomationProperties.SetName(k, x.T); k.Numer(Pulpit.Ile > 1 ? Pulpit.Gdzie(x.H) + 1 : 0); if (obrazy.TryGetValue(x.H, out var o)) Naloz(k, o);
        }
        // ta sama kula nad listwą; ostatni znany obraz od razu, świeży dochodzi za chwilę
        internal Kolo KulaOkna(IntPtr h, string prog, double d) { var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia, 1.5); TrescOkna(k, new Punkt { H = h, T = Win.Tytul(h), Prog = prog }, d); if (!obrazy.ContainsKey(h) && pamiecOkien.TryGetValue(h, out var o)) Naloz(k, o); return k; }
        internal void NowyObraz(IntPtr h, Kolo k, ImageSource o) { if (obrazy.ContainsKey(h)) obrazy[h] = o; Naloz(k, o); }
        static void Naloz(Kolo k, ImageSource o) { k.Podglad.Fill = new ImageBrush(o) { Stretch = Stretch.UniformToFill }; k.Podglad.Visibility = Visibility.Visible; }
        // tylko gdy podgląd jest na ekranie: co sekundę nowe obrazy, po jednym, w tle; po wyjściu obrazy znikają z pamięci
        void Podgladaj()
        {
            if (podglad == null) { podglad = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; podglad.Tick += Dziennik.Pewnie(Podgladaj); }
            if (w.T != Typ.Otwarte || !IsActive) { podglad.Stop(); obrazy.Clear(); return; } podglad.Start(); if (ciagniete != null || nakladka.Visibility == Visibility.Visible) return;
            if (Spis(WOtwartych()) != widac) { Rysuj(null, false); return; } if (lapie) return; lapie = true; var l = pole.Children.OfType<Kolo>().Where(k => k.H != IntPtr.Zero && !naZywo.Contains(k.H)).Select(k => k.H).ToList();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { foreach (var h in l) { var p = Podglad.Zlap(h); if (p != null) Dispatcher.BeginInvoke(new Action(() => { if (w.T != Typ.Otwarte) return; var o = obrazy[h] = Podglad.Obraz(p); foreach (var k in pole.Children.OfType<Kolo>().Where(k => k.H == h)) Naloz(k, o); })); } }
                catch (Exception ex) { Dziennik.Blad(ex, "podgląd"); } finally { lapie = false; }
            });
        }
        // środek podglądu: tytuł, pulpity jako małe kule, przyciski
        void SrodekOtwarte(Point c, double d, int ile, int z, Func<string, double, Brush, Kolo> dodaj)
        {
            var g = new Grid(); var ty = Kolo.T(w.Tytul, Math.Max(16, d * 0.07)); ty.MaxWidth = d * 0.62; var gora = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, d * 0.09, 0, 0) }; gora.Children.Add(ty); g.Children.Add(gora);
            if (z == 0) { var o = Kolo.T(Tr("Nic tu nie jest otwarte"), Math.Max(12.5, d * 0.038), FontWeights.Normal, Kolo.Szary); gora.Children.Add(o); }
            var dol = new List<Czynnosc>(); void P(string t, Action a, bool m, string znak = null) => dol.Add(new Czynnosc { T = t, A = a, Mieta = m, Znak = znak });
            P(Tr("Zestawy"), OtworzZestawy, false, ZnakZestawu); if (z == 0 && U.Wczoraj && DoOtwarcia().Count > 0) P(Tr("Otwórz to, co ostatnio"), OtworzOstatnio, true); if (ile < z) P(Tr("Pokaż więcej"), () => Obroc(2, new Point(0, 0)), false); if (ObaTeraz) P(Tr("Tylko ten pulpit"), () => PrzejdzNaPulpit(Pulpit.Teraz), false, ZnakPulpitu); else if (Pulpit.Ile > 1) P(Tr("Dwa pulpity obok siebie"), ObaPulpity, false, ZnakOba); if (Pulpit.Ile < Pulpity.Najwiecej) P(Tr("Nowy pulpit"), NowyPulpit, false, ZnakPulpitu + " M12,8 V14 M9,11 H15"); P(Tr("Początek"), DoSrodka, true); tarczaSrodka.Child = g;
            int n = Pulpit.Ile < 2 || DwieKule ? 0 : Pulpit.Ile, wrz = n <= 3 ? n : (n + 1) / 2; double s = n <= 3 ? d * 0.23 : d * 0.185, krok = s * 1.12, pd = Math.Max(12.5, Math.Min(16, d * 0.034)), gr = GrubLuku(pd);
            var lu = Luki(pole, SrodekKuli(d), d * 0.48 - gr - 4, gr, pd, dol, n == 0 ? (d * 0.1, -d * 0.1) : ((wrz - 1) / 2.0 * krok + s / 2, d * -0.03 + (n <= 3 ? 0 : krok / 2) + s / 2)); if (lu == null) { var sd = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, d * 0.07) }; lu = Prosto(sd, d * 0.8, pd, dol); g.Children.Add(sd); } poczatek = lu[lu.Count - 1];
            for (int i = 0; i < n; i++)
            {
                int nr = i, rz = i / wrz, wRz = rz == 0 ? wrz : n - wrz; double y = c.Y - d * 0.03 + (n <= 3 ? 0 : (rz - 0.5) * krok); var k = dodaj("m:p:" + i, s, Kolo.TloMiejsce); k.Miejsce = "p:" + i; k.Sam(Pulpit.Nazwa(i), Math.Max(11, s * 0.19)); k.Postaw(pole, new Point(c.X + (i % wrz - (wRz - 1) / 2.0) * krok, y));
                Podlacz(k, () => { if (nr == Pulpit.Teraz) Menu(k, k.TranslatePoint(new Point(k.D / 2, k.D / 2), Ekran)); else { Pulpit.Przejdz(nr); Dzwiek.Graj("miejsce", nr); w.Obrot = 0; Rysuj(null, true); dolny.Odswiez(); } });
            }
        }
        void NowyPulpit() { Zrobil(Rada.Pulpity); Wpisz(Tr("Nazwa pulpitu"), Tr("Pulpit ") + (Pulpit.Ile + 1), n => { Pulpit.Przejdz(Pulpit.Nowy(n)); Zapisz(); w.Obrot = 0; Rysuj(null, true); dolny.Odswiez(); Zrobione(Tr("Pulpit gotowy. Co teraz otworzysz, zostanie na nim.")); }); }
        void NaPulpitNr(IntPtr h, int i) { Pulpit.Przenies(h, i); Dzwiek.Graj("odlozenie"); Rysuj(null, false); dolny.Odswiez(); Zrobione(Win.Tytul(h), Tr(" jest teraz tutaj: ") + Pulpit.Nazwa(i)); }
        void DokadOkno(IntPtr h) => Krag(Srodek(), Tr("Na który pulpit?"), Enumerable.Range(0, Pulpit.Ile).Where(i => i != Pulpit.Gdzie(h)).Select(i => (Pulpit.Nazwa(i), (Action)(() => NaPulpitNr(h, i)))).Concat(Pulpit.Ile < Pulpity.Najwiecej ? new[] { (Tr("Nowy pulpit"), (Action)(() => Wpisz(Tr("Nazwa pulpitu"), Tr("Pulpit ") + (Pulpit.Ile + 1), n => { int i = Pulpit.Nowy(n); Zapisz(); NaPulpitNr(h, i); }))) } : new (string, Action)[0]).ToList());
        void MenuPulpitu(int i, Point p)
        {
            var l = new List<(string, Action)>(); if (i != Pulpit.Teraz) l.Add((Tr("Przejdź"), () => { Pulpit.Przejdz(i); Rysuj(null, true); dolny.Odswiez(); })); l.Add((Tr("Zmień nazwę"), () => Wpisz(Tr("Nazwa pulpitu"), Pulpit.Nazwa(i), n => { U.Pulpity[i] = n; Zapisz(); Rysuj(null, false); dolny.Odswiez(); })));
            l.Add((Tr("Zamknij pulpit"), () => ZamknijPulpit(i))); Krag(p, Pulpit.Nazwa(i), l);
        }
        // „to nie okno, to drugi pulpit” (właściciel 2026-12-29): zamyka się tylko miejsce, programy idą na sąsiedni, a pliki są wspólne
        internal void KtoryZamknac() => Krag(Srodek(), Tr("Który pulpit zamknąć?"), Enumerable.Range(0, Pulpit.Ile).Select(i => (Pulpit.Nazwa(i), (Action)(() => ZamknijPulpit(i)))).ToList());
        void ZamknijPulpit(int i) => Pytanie(Tr("Zamknąć: ") + Pulpit.Nazwa(i) + "?\n\n" + Tr("To nie okno, tylko osobny pulpit. Otwarte programy przejdą na: ") + Pulpit.Nazwa(i == 0 ? 1 : i - 1) + "\n\n" + Tr("Nic nie zginie"), Tr("Zamknij pulpit"), () =>
        {
            przestrzen?.KoniecOba(); miejscaPulpitow.Clear(); foreach (var x in drogi.Keys.Where(x => x >= 0).ToList()) drogi.Remove(x); Pulpit.Usun(i); Zapisz(); Dzwiek.Graj("odlozenie"); if (w.T == Typ.Otwarte) Rysuj(null, false); else ZostanTutaj(); PoZmianiePulpitu();
        }, false, 560, 0.036);
        // małe koło przy programie pod myszą: zamknij - to samo, co w menu prawego przycisku
        readonly List<Canvas> przyOknie = new List<Canvas>();
        void PokazPrzyOknie(Kolo k)
        {
            SchowajPrzyOknie(k); if (ciagniete != null || przyOknie.Count > 0) return; double gr = Math.Max(15, Math.Min(19, k.D * 0.12)), R = k.D / 2 + gr - 2; var h = k.H; if (k.Srodek.Y - R - gr < 2) R = k.D / 2 - gr - 2; var l = new List<(Czynnosc, double, bool)>(); void M(string znak, uint barwa, string opis, Action a) => l.Add((new Czynnosc { T = opis, Znak = znak, Barwa = barwa, A = a }, gr * 2.4, true));
            if (w.T != Typ.Otwarte && Pulpit.Ile > 1) M("M4,12 H19 M13,6 L19,12 L13,18", 0xFF5FE3C0, Tr("Na inny pulpit"), () => DokadOkno(h)); M("M6,6 L18,18 M18,6 L6,18", Czer, Tr("Zamknij ten program"), () => Win.Zamknij(new[] { h }));
            var luk = new Canvas(); Panel.SetZIndex(luk, 50); luk.MouseLeave += (s, e) => { if (!k.IsMouseOver) SchowajPrzyOknie(null); }; Kapsula(luk, new KsztaltU(k.Srodek, R, true), gr, gr * 0.9, l); pole.Children.Add(luk); przyOknie.Add(luk);
        }
        void SchowajPrzyOknie(Kolo zostaw) { if (zostaw != null && przyOknie.Count > 0 && przyOknie.Any(m => m.IsMouseOver)) return; foreach (var m in przyOknie) pole.Children.Remove(m); przyOknie.Clear(); }

        // ---------- pod ręką: przenoszenie z oprawy i przełączanie w Sterach (właściciel 2026-12-28: „to jest schowane”) ----------
        // przy dwóch monitorach drugim pulpitem jest drugi ekran, więc przyciski są tylko wtedy, gdy ktoś i tak ma kilka pulpitów
        internal bool PulpityNaWierzchu => Pulpit.Ile > 1 || !DwaEkrany;
        internal const string ZnakPulpitu = "M3,5 H21 V17 H3 Z M9,20 H15", ZnakBezPulpitu = ZnakPulpitu + " M9.5,8.5 L14.5,13.5 M14.5,8.5 L9.5,13.5";
        internal (string, string, string, Action)[] DoWyboruPulpitu(string opis, Action<int> a) => Enumerable.Range(0, Pulpit.Ile).Where(i => i != Pulpit.Teraz).Select(i => (Pulpit.Nazwa(i), opis, ZnakPulpitu, (Action)(() => a(i)))).Concat(Pulpit.Ile < Pulpity.Najwiecej ? new[] { (Tr("Nowy pulpit"), Tr("Puste miejsce na inne programy"), ZnakPlus, (Action)(() => a(KolejnyPulpit()))) } : new (string, string, string, Action)[0]).ToArray();
        internal int KolejnyPulpit() { int i = Pulpit.Nowy(Tr("Pulpit ") + (Pulpit.Ile + 1)); Zapisz(); return i; }
        internal void OknoNaPulpit(IntPtr h, int i) { Pulpit.Przenies(h, i); Dzwiek.Graj("odlozenie"); if (Strona(h) >= 0) { Pulpit.Przejdz(i); przestrzen.Pokaz(h); } else ZostanTutaj(); PoZmianiePulpitu(); Zrobione(Win.Tytul(h), Tr(" jest teraz tutaj: ") + Pulpit.Nazwa(i)); }
        // klawisze: sąsiedni pulpit (z ostatniego na pierwszy) albo ten o numerze; przy „Oba naraz” pulpit, który już widać, tylko przejmuje pracę
        void SkokPulpitu(int nr, int kier)
        {
            if (zamyka || Pulpit.Ile < 2) return; int i = nr > 0 ? nr - 1 : (Pulpit.Teraz + kier + Pulpit.Ile) % Pulpit.Ile; if (i >= Pulpit.Ile) return; if (nakladka.Visibility == Visibility.Visible) ZamknijNakladke();
            int s = !ObaTeraz ? -1 : i == obaL ? 0 : i == obaP ? 1 : -1; if (s >= 0) PracujNaStronie(s); else if (i == Pulpit.Teraz) Powiedz(Pulpit.Nazwa(i) + " – " + Tr("Jesteś tutaj")); else PrzejdzNaPulpit(i);
        }
        internal static string OpisSkrotu(int ile) => Tr("Ctrl + Windows + ← albo →: sąsiedni pulpit") + "\n" + Tr("Ctrl + Windows + ") + string.Join(ile > 2 ? ", " : Tr(" albo "), Enumerable.Range(1, ile)) + Tr(": od razu ten pulpit");
        internal void PrzejdzNaPulpit(int i)
        {
            if (i == Pulpit.Teraz && !ObaTeraz) return; int s = !ObaTeraz ? -1 : i == obaL ? 0 : i == obaP ? 1 : -1; bool kosmos = s >= 0 && przestrzen.KosmosNa(s); if (kosmos && polowa != s) { Pulpit.Przejdz(i); UstawPolowe(); }
            // z dwóch pulpitów na jeden: Kosmos zostaje w tym miejscu, w którym był na swojej połowie (nagranie właściciela 2026-12-29: z „Gier” wracał na początek)
            przestrzen?.KoniecOba(); Pulpit.Przejdz(i); Dzwiek.Graj("miejsce", i); if (kosmos) DoKregowBezTunelu(); else if (w.T != Typ.Otwarte || przestrzen?.Biezacy != IntPtr.Zero) ZostanTutaj(); PoZmianiePulpitu(); Powiedz(Pulpit.Nazwa(i) + (OtwarteTutaj().Count == 0 ? ": " + Tr("Nic tu nie jest otwarte") : ""));
        }
        // ---------- dwa pulpity naraz: „Oba naraz” (makieta zatwierdzona 2026-12-28) ----------
        internal const string ZnakOba = "M2.5,6 H11 V17 H2.5 Z M13,6 H21.5 V17 H13 Z M5,20 H9 M15,20 H19"; int obaL, obaP = 1;
        internal bool ObaTeraz => przestrzen?.Oba == true;
        int Strona(IntPtr h) { if (!ObaTeraz) return -1; int g = Pulpit.Gdzie(h); return g == obaL ? 0 : g == obaP ? 1 : -1; }
        internal int PulpitStrony(int s) => s == 0 ? obaL : obaP;
        // od okna używanego ostatnio
        List<IntPtr> OknaStrony(int s) { var l = new HashSet<IntPtr>(OtwarteTutaj().Where(x => Strona(x.h) == s).Select(x => x.h)); return Win.Otwarte().Where(l.Contains).ToList(); }
        internal void ObaPulpity()
        {
            Zrobil(Rada.Pulpity); if (przestrzen == null || Pulpit.Ile < 2) return; int a = Pulpit.Teraz, b = Pulpit.Poprzedni >= 0 && Pulpit.Poprzedni < Pulpit.Ile && Pulpit.Poprzedni != a ? Pulpit.Poprzedni : (a + 1) % Pulpit.Ile; obaL = Math.Min(a, b); obaP = Math.Max(a, b); przestrzen.Strona = Strona; przestrzen.Pracuje = () => Pulpit.Teraz == obaP ? 1 : 0; przestrzen.OknaStrony = OknaStrony; przestrzen.StronaOtwieranego = StronaOtwieranego; Dzwiek.Graj("odlozenie");
            var bylo = przestrzen.Biezacy; przestrzen.NieCzekajNaDrugi(); przestrzen.DwaPulpity(); DrogaTu(0); DrogaTu(1); var l = przestrzen.WidoczneStrony(a == obaL ? 0 : 1).Concat(przestrzen.WidoczneStrony(a == obaL ? 1 : 0)).ToList(); if (l.Count == 0) { DoKregow(); PoZmianiePulpitu(); return; }   // oba puste: dwa Kosmosy
            PokazProgram(l.Contains(bylo) ? bylo : l[0]); Pulpit.Przejdz(a); PoZmianiePulpitu(); listwa?.Opraw();
        }
        // ---------- Kosmos na jednym z dwóch pulpitów ----------
        // Orbit mieści się wtedy w swojej połowie, a w miejscu okien drugiego pulpitu jego okno ma otwory: żadna zmiana kolejności okien ich nie zasłoni.
        // Dwa puste pulpity to dwa Kosmosy: każdy pamięta, gdzie w nim byliśmy, a pracuje tylko ten, na którym się jest - drugi stoi jako obraz i budzi się kliknięciem, więc nic nie liczy się podwójnie
        int polowa = -1; [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h); readonly Dictionary<int, (Widok w, Widok[] droga)> miejscaPulpitow = new Dictionary<int, (Widok, Widok[])>(); int pulpitPolowy; ImageSource drugiObraz;
        internal void KosmosTutaj(IntPtr h) => KosmosStrony(Strona(h));
        // Przy dwóch pulpitach nie ma jednego dużego Kosmosu: każda droga do niego (przycisk, klawisz Windows, zwinięcie i zamknięcie programu) prowadzi na jedną połowę, a druga zostaje, jak była (właściciel 2026-12-29: „gubią się nawzajem”).
        // Gdzie: tam, gdzie kliknięto, przy zwiniętym i zamkniętym programie na jego połowie, a poza tym tam, gdzie Kosmos już widać, albo na tej, na której się pracuje
        int polowaChciana = -1;
        bool KosmosPolowy(bool tuJakBylo)
        {
            int s = polowaChciana; polowaChciana = -1; if (!ObaTeraz) return false; if (s < 0) s = !tuJakBylo && przestrzen.KosmosTu >= 0 ? przestrzen.KosmosTu : przestrzen.Pracuje(); Pulpit.Przejdz(PulpitStrony(s)); przestrzen.PolowaDlaKosmosu(s); return true;
        }
        // każda zmiana układu połów zostawia wiersz w dzienniku (dziennik.log), razem z tym, co na nich stało: łatwiej znaleźć błąd (właściciel 2026-12-28)
        string opisPolow = "";
        void UstawPolowe()
        {
            try
            {
                UlozPolowe(); if (przestrzen == null) return; string Okna(int i) => (PulpitStrony(i) + 1) + (przestrzen.KosmosTu == i || przestrzen.DwaKosmosy ? " Kosmos" : "") + " [" + string.Join(", ", przestrzen.WidoczneStrony(i).Select(h => Win.Plik(Win.Program(h)) + " " + Miejsce(h))) + "]"; string Miejsce(IntPtr h) { var q = przestrzen.Pole(h); return q.L + "," + q.T + " " + q.W + "x" + q.H; }
                var t = !przestrzen.Oba ? "" : "lewy " + Okna(0) + ", prawy " + Okna(1) + ", praca na " + (Pulpit.Teraz + 1) + (polowa < 0 ? "" : ", żywa połowa " + (polowa == 0 ? "lewa" : "prawa")); if (t == opisPolow) return; opisPolow = t; Dziennik.Uwaga(t == "" ? "dwa pulpity: koniec" : "dwa pulpity: " + t);
            }
            catch (Exception ex) { Dziennik.Blad(ex, "dwa pulpity"); }
        }
        double granicaPolowy; void MarginesPolowy(int s, double gr) { granicaPolowy = gr; ((FrameworkElement)Content).Margin = s < 0 ? new Thickness(0) : s == 0 ? new Thickness(0, Oprawa.WysNaglowka, Math.Max(0, ActualWidth - gr), 0) : new Thickness(gr, Oprawa.WysNaglowka, 0, 0); }
        void UlozPolowe()
        {
            int s = przestrzen?.KosmosTu ?? -1; bool dwa = s >= 0 && przestrzen.DwaKosmosy; if (s >= 0 && !dwa && przestrzen.Teraz == IntPtr.Zero) Pulpit.Przejdz(PulpitStrony(s));
            // otwór zostaje także wtedy, gdy widać dwa programy (dwa pulpity albo „Obok”): okno drugiego pulpitu nie znika nawet na chwilę, zanim Windows wyniesie je nad Kosmos (właściciel 2026-12-29: czarny błysk)
            if (s >= 0 && !dwa) foreach (var h in przestrzen.WidoczneStrony(1 - s)) przestrzen.TuzPodKosmosem(h);
            var przedtem = okna; okna = przestrzen == null || dwa ? new List<IntPtr>() : (s >= 0 ? przestrzen.WidoczneStrony(1 - s) : przestrzen.Widoczne.Count() > 1 ? przestrzen.Widoczne.Where(przestrzen.Odslonieta) : new IntPtr[0]).ToList(); if (s >= 0 || polowa >= 0) PrzytrzymajOtwory(przedtem);
            otwory = okna.Select(przestrzen == null ? h => default : (Func<IntPtr, Przestrzen.Prostokat>)przestrzen.Pole).ToList(); if (s < 0 && polowa < 0) { UstawObszar(); return; }
            double gr = s < 0 ? 0 : (przestrzen.Granica - przestrzen.Ekran().L) / (PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1); if (s == polowa && s >= 0 && PulpitStrony(s) == pulpitPolowy && Math.Abs(gr - granicaPolowy) > 0.5) MarginesPolowy(s, gr);   // ten sam Kosmos, przesunięta granica
            if (s != polowa || s >= 0 && PulpitStrony(s) != pulpitPolowy)
            {
                var g = (FrameworkElement)Content; if (polowa >= 0) { miejscaPulpitow[pulpitPolowy] = (w, droga.Reverse().ToArray()); drugiObraz = dwa ? ObrazPolowy() : null; } else drugiObraz = null;
                polowa = s; MarginesPolowy(s, gr); tloWarstwa.Margin = new Thickness(0, -g.Margin.Top, 0, 0); GoraPolowy(); if (nakladka.Visibility == Visibility.Visible) ZamknijNakladke();
                if (s >= 0) { pulpitPolowy = PulpitStrony(s); droga.Clear(); if (miejscaPulpitow.TryGetValue(pulpitPolowy, out var m)) { w = m.w; foreach (var x in m.droga) droga.Push(x); } else w = new Widok(); }
                DopasujWyglad(false); g.Visibility = Visibility.Visible; UpdateLayout(); gdzie.Clear(); Rysuj(null, false);
            }
            if (dwa && drugiObraz == null)   // drugi Kosmos jeszcze bez obrazu: rysuję na chwilę jego miejsce
            {
                rysujeDrugi = true; var moje = w; int mojP = Pulpit.Teraz; try { Pulpit.NaChwile(PulpitStrony(1 - polowa)); U.Strona = Pulpit.Teraz; w = miejscaPulpitow.TryGetValue(PulpitStrony(1 - polowa), out var d) ? d.w : new Widok(); if (TloKosmosu.Inne(U.TloTu, U.TloPlikTu)) { tloWarstwa.Opacity = 0; Application.Current.Resources["Tapeta"] = TapetaPulpitu(Pulpit.Teraz); } Rysuj(null, false); UpdateLayout(); drugiObraz = ObrazPolowy(); } finally { Pulpit.NaChwile(mojP); StronaWygladu(); w = moje; if (tloWarstwa.Opacity == 0) { tloWarstwa.Opacity = 1; Application.Current.Resources["Tapeta"] = Kolo.Tapeta(); } Rysuj(null, false); rysujeDrugi = false; }
            }
            if (!dwa) drugiObraz = null; TloPolow(); NaglowkiKosmosu(dwa); UstawObszar();
        }
        // pliki, planety i skróty są na obu pulpitach te same: zmiana na jednym po chwili odświeża obraz drugiego (właściciel 2026-12-28); samo przejście w inne miejsce niczego w nim nie zmienia
        bool rysujeDrugi; Widok widokObrazu; DispatcherTimer drugiZegar;
        // zmiana czegoś wspólnego (planety, wygląd, ustawienia) widać na drugim od razu, jak w lustrze (właściciel 2026-12-29)
        void Lustro() { if (rysujeDrugi || drugiObraz == null) return; widokObrazu = w; DrugiNieaktualny(); }
        void DrugiNieaktualny()
        {
            if (rysujeDrugi) return; bool to = ReferenceEquals(widokObrazu, w); widokObrazu = w; if (!to || drugiObraz == null) return;
            if (drugiZegar == null) { drugiZegar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; drugiZegar.Tick += Dziennik.Pewnie(() => { if (przestrzen?.DwaKosmosy != true || drugiObraz == null) { drugiZegar.Stop(); return; } if (nakladka.Visibility == Visibility.Visible || System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed || ciagniete != null) return; drugiZegar.Stop(); drugiObraz = null; UstawPolowe(); }); }
            drugiZegar.Stop(); drugiZegar.Start();
        }
        // to, co widać na mojej połowie, jako gotowy obraz; bez zegarów, bo w obrazie by stały
        ImageSource ObrazPolowy() { var g = (FrameworkElement)Content; double sk = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1, wys = g.ActualHeight + g.Margin.Top; int sz = (int)(g.ActualWidth * sk), wy = (int)(wys * sk); if (sz < 2 || wy < 2) return null; if (godzina != null) godzina.Opacity = 0; dolny.PokazCzas(false); naglowki.Children.Clear(); var d = new DrawingVisual(); using (var c = d.RenderOpen()) { var r = new Rect(0, 0, g.ActualWidth, wys); c.DrawRectangle(new VisualBrush(g) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(g.Margin.Left, 0, r.Width, r.Height) }, null, r); } var b = new RenderTargetBitmap(sz, wy, 96 * sk, 96 * sk, PixelFormats.Pbgra32); b.Render(d); b.Freeze(); if (godzina != null) godzina.Opacity = 1; dolny.PokazCzas(true); return b; }
        void TloPolow()
        {
            if (polowa < 0) { UstawTlo(); return; } double W = ActualWidth, H = ActualHeight; var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(TapetaRamy(W, H), null, new RectangleGeometry(new Rect(0, 0, W, H)))); if (drugiObraz != null) { g.Children.Add(new ImageDrawing(drugiObraz, new Rect(polowa == 0 ? W / 2 : 0, 0, W / 2, H))); } g.Freeze(); var b = new DrawingBrush(g) { Stretch = Stretch.Fill }; b.Freeze(); Background = b;
        }
        // nad każdym Kosmosem ta sama nazwa pulpitu co nad programami: wiadomo, gdzie się jest (właściciel 2026-12-28)
        readonly Canvas naglowki = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        void NaglowkiKosmosu(bool dwa)
        {
            var g = (Grid)Content; naglowki.Children.Clear(); if (polowa < 0) { g.Children.Remove(naglowki); return; } if (naglowki.Parent == null) { Grid.SetColumnSpan(naglowki, 99); Grid.SetRowSpan(naglowki, 99); Panel.SetZIndex(naglowki, 50); g.Children.Add(naglowki); }
            double sk = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; var e = przestrzen.Ekran(); for (int i = 0; i < 2; i++) if (i == polowa || dwa) { var p = przestrzen.Polowa(i); Oprawa.Naglowek(this, naglowki, i, new Rect((p.L - e.L) / sk - g.Margin.Left, (p.T - e.T) / sk - g.Margin.Top, p.W / sk, p.H / sk)); }
        }
        bool NaDrugiKosmos(System.Windows.Input.MouseButtonEventArgs e)
        {
            if (polowa >= 0 && przestrzen?.DwaKosmosy != true) Pulpit.Przejdz(PulpitStrony(polowa)); if (polowa < 0 || przestrzen?.DwaKosmosy != true || (e.GetPosition(this).X < ActualWidth / 2 ? 0 : 1) == polowa || e.GetPosition(this).Y < Oprawa.WysNaglowka) return false; e.Handled = true; var pt = e.GetPosition(this); bool lewy = e.ChangedButton == System.Windows.Input.MouseButton.Left; DrugiKosmos();
            // to samo kliknięcie od razu działa na to, w co trafiło: druga połowa nie wymaga budzenia
            if (lewy) Dispatcher.BeginInvoke(new Action(() => { UpdateLayout(); var x = InputHitTest(pt) as DependencyObject; while (x != null && !(x is System.Windows.Controls.Primitives.ButtonBase)) x = x is Visual ? VisualTreeHelper.GetParent(x) : LogicalTreeHelper.GetParent(x); if (x is System.Windows.Controls.Primitives.ButtonBase b && b.IsEnabled) b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }), DispatcherPriority.Input); return true;
        }
        void DrugiKosmos() { Dzwiek.Graj("miejsce", PulpitStrony(1 - polowa)); Pulpit.Przejdz(PulpitStrony(1 - polowa)); UstawPolowe(); dolny.Odswiez(); }
        // nazwa pulpitu nad jego połową: tu będzie to, co się teraz otworzy
        internal void PracujNaStronie(int s) { if (s == polowa) { Activate(); Pulpit.Przejdz(PulpitStrony(s)); UstawPolowe(); return; } if (przestrzen.DwaKosmosy) { DrugiKosmos(); return; } int i = PulpitStrony(s); var l = przestrzen.WidoczneStrony(s); Dzwiek.Graj("miejsce", i); if (l.Count > 0) IdzDo(l[0]); Pulpit.Przejdz(i); dolny.Odswiez(); listwa?.OdswiezPasek(); listwa?.Opraw(); }
        void PoZmianiePulpitu() { UstawPolowe(); RysujKsiezyce(); if (w.T == Typ.Otwarte) { w.Obrot = 0; Rysuj(null, false); } dolny.Odswiez(); }

        // ---------- pulpit idzie za programem ----------
        IntPtr poprzednie;
        // gdy po zamknięciu programu Windows sam wyciągnie okno z innego pulpitu, zostajemy tu, gdzie był użytkownik
        void PulpitZaProgramem(IntPtr h)
        {
            if (h == IntPtr.Zero) { poprzednie = h; return; } var byl = poprzednie; poprzednie = h; OtwarteTutaj();
            if (przestrzen.WParze(h)) { var drugi = przestrzen.Widoczne.First(x => x != h); if (byl == IntPtr.Zero || byl == drugi) Pulpit.Przenies(h, Pulpit.Gdzie(drugi)); }   // ustawione obok siebie są razem
            if (ObaTeraz && Strona(h) >= 0) { if (h != byl) Pulpit.Przejdz(Pulpit.Gdzie(h)); return; }
            if (Pulpit.Tutaj(h)) return; if (byl != IntPtr.Zero && byl != h && !Win.Widoczne(byl)) { poprzednie = IntPtr.Zero; Dispatcher.BeginInvoke(new Action(ZostanTutaj)); return; }
            Pulpit.Przejdz(Pulpit.Gdzie(h));
        }
        void ZostanTutaj() { if (przestrzen == null) return; var tu = new HashSet<IntPtr>(OtwarteTutaj().Select(x => x.h)); var h = Win.Otwarte().FirstOrDefault(x => tu.Contains(x) && !Win.Zwiniete(x)); if (h == IntPtr.Zero) DoKregow(); else { Win.Pokaz(h); przestrzen.Pokaz(h); } }
    }
}
