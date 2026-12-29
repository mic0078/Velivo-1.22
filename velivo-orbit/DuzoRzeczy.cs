using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🔭 planeta albo folder, w którym jest dużo rzeczy (więcej, niż mieści jedna orbita). Właściciel 2026-12-23: „ciężko coś znaleźć”, trzy makiety do wyboru w Ustawieniach.
    // Kolejność A–Z, dopóki użytkownik nie zmieni; na wąskim oknie i przy szukaniu zostaje zwykły układ
    sealed partial class Okno
    {
        const int PlanetyLiter = 0, Karuzela = 1, Najczesciej = 2, Orbity = 3, Galaktyka = 4, Sloneczne = 5, DuzoOd = 17; internal static readonly string[] Ukladanie = { "Planety liter", "Karuzela", "Najczęstsze i lista A–Z", "Orbity", "Galaktyka", "Układy słoneczne" };
        internal static readonly string[] RysunkiUkladu = { "duzo-0", "duzo-1", "duzo-2", "duzo-3", "duzo-4", "duzo-5" };
        int sortTeraz; bool duzyTeraz; Kolo naSrodkuK;   // naSrodkuK - wybrana kula karuzeli
        // układ wybrany dla tego jednego miejsca przyciskiem „Układ”; null = miejsce, którego nie da się układać
        string KluczUkladu() => w.Wybor != null ? null : w.T == Typ.Miejsce ? "m:" + w.Id : w.T == Typ.Folder ? w.Sciezka == null ? w.Id == "" ? "f:" : null : "f:" + w.Sciezka.ToLowerInvariant() : w.T == Typ.Pulpit && w.Id != "" ? "p:" + w.Id : w.T == Typ.WTle ? "t:" : w.T == Typ.Kosz ? "k:" : w.T == Typ.Usuniete ? "u:" : w.T == Typ.Dostosuj ? w.Id == "" ? "o:grupy" : w.Id == "*" ? "o:" : "o:" + w.Id : w.T == Typ.Dzwieki ? "d:" : w.T == Typ.Ustawienia ? "w:" : w.T == Typ.Temat ? "w:" + w.Id : w.T == Typ.Problem ? "q:" : null;
        bool ZUstawien => w.T == Typ.Dostosuj || w.T == Typ.Dzwieki || w.T == Typ.Ustawienia || w.T == Typ.Temat || w.T == Typ.Problem;   // zostają na orbitach, dopóki użytkownik sam nie wybierze; bez układów według używania
        List<Punkt> Punkty()
        {
            var l = PunktyMiejsca(); if (!ZUstawien) return l; Sortowanie(l.Count); if (!duzyTeraz && w.Lit == null) return l; for (int i = 0; i < l.Count; i++) l[i].Nr = i; return Alfabetycznie(l, NazwaPunktu).Select(x => x.x).ToList();
        }
        bool MiejsceNaUklad => pole.ActualWidth >= 1000 && pole.ActualHeight >= 520;
        int? WlasnyUklad() { var k = KluczUkladu(); return k != null && U.Uklady.TryGetValue(k, out int i) ? i : (int?)null; }
        int JakTu() => w.Lit != null ? w.Lit.StartsWith(Czasowy, StringComparison.Ordinal) ? Galaktyka : Orbity : WlasnyUklad() is int wl ? wl == Kafle ? Orbity : wl : (w.T == Typ.Dostosuj && w.Id == "*" ? Najczesciej : ZUstawien || w.T == Typ.Miejsce && w.Id == "programy" ? Orbity : U.Duzo);
        // wybrany ręcznie działa od trzech rzeczy, domyślny dopiero, gdy jest ich dużo
        bool Duzy(int ile) => !SiatkaNagran && !WLadowni && ile >= (w.Lit == null && WlasnyUklad() != null ? 3 : DuzoOd) && JakTu() != Orbity && (w.T == Typ.Folder || KluczUkladu() != null) && MiejsceNaUklad;
        string DymekUkladu => Tr("Zmień, jak wygląda to miejsce") + (w.T == Typ.Folder ? "\n" + Tr(WLadowni ? "Możesz też pokazać foldery jako planety" : "Możesz też pokazać foldery w Ładowni, jako listę z podglądem") : "");
        void ZmienUklad()
        {
            Zrobil(Rada.Uklad); var k = KluczUkladu(); if (k == null) return; bool pr = k == "m:programy"; void Ustaw(int? i) { if (i == null) U.Uklady.Remove(k); else U.Uklady[k] = i.Value; w.Obrot = 0; Zapisz(); Rysuj(null, true); }
            var l = Ukladanie.Select((n, i) => (Tr(pr && i == Orbity || ZUstawien && i == Najczesciej ? "Lista A–Z" : n), (Action)(() => Ustaw(i)))).ToList(); var rys = RysunkiUkladu.ToList(); if (pr) rys[Orbity] = "programy"; if (ZUstawien) { l.RemoveRange(Galaktyka, 2); rys.RemoveRange(Galaktyka, 2); }
            bool folder = w.T == Typ.Folder; int teraz = SiatkaNagran || WLadowni ? -1 : JakTu(); if (!PlanetaNagran) { if (WlasnyUklad() == Kafle) teraz = l.Count; l.Add((Tr("Kafle i kule"), () => Ustaw(Kafle))); rys.Add("duzo-6"); }
            // foldery i dyski: przejście między planetami a Ładownią jest od razu pod ręką, a nie tylko w Ustawieniach (właściciel 2026-12-29)
            if (folder) { bool lad = WLadowni; l.Add((Tr(lad ? "Pokaż jako planety" : "Pokaż jako Ładownię"), () => { U.FolderyPlanety = lad; Ustaw(null); MeldujZmiane(Meldunki.Gotowe, Tr(lad ? "Foldery i dyski otwierają się teraz jako planety" : "Foldery i dyski otwierają się teraz w Ładowni"), Tr("Wrócisz przyciskiem „Układ” albo w Ustawieniach: Programy i okna")); })); rys.Add(lad ? "o-planeta" : "pliki"); }
            if (U.Uklady.ContainsKey(k) && (!folder || U.FolderyPlanety)) { l.Add((Tr(PlanetaNagran ? "Kafle i kule" : "Jak w Ustawieniach"), () => Ustaw(null))); rys.Add("u-panel"); } Wybierz(w.Tytul, teraz, l, rys.ToArray());
        }
        // sortowanie obowiązujące w tym widoku; duże mają własne, bo przy setce rzeczy szuka się po nazwie
        int Sortowanie(int ile) { duzyTeraz = Duzy(ile); return sortTeraz = w.Lit != null || duzyTeraz && WgUzycia ? 2 : duzyTeraz ? TylkoNazwa ? 2 : Sort(U.SortDuzo) : Sort(U.Sort); }
        const int Dodane = 3; int Sort(int s) => s == Dodane && w.T != Typ.Miejsce ? 1 : s;   // na planetach „Ostatnio dodane” jest czwarte, w folderach i na pulpicie to ich drugie
        int Nastepny(int s) => w.T != Typ.Miejsce ? (Sort(s) + 1) % 3 : new[] { 1, Dodane, 0, 2 }[s & 3];
        bool WgUzycia { get { int j = JakTu(); return j == Galaktyka || j == Sloneczne; } }   // same układają według używania
        bool TylkoNazwa => w.T == Typ.WTle || w.T == Typ.Usuniete || ZUstawien;   // te miejsca nie mają sortowania - zawsze A–Z
        void ZmienSort() { if (duzyTeraz) U.SortDuzo = Nastepny(U.SortDuzo); else U.Sort = Nastepny(U.Sort); w.Obrot = 0; Zapisz(); Rysuj(null, false); }
        static string NazwaPunktu(Punkt x) => Krotka(x.R?.Nazwa ?? x.T ?? "").Split('\n')[0];
        bool WidokDuzy(int ktory) { if (w.Filtr != "" || JakTu() != ktory) return false; duzyTeraz = false; Punkty(); return duzyTeraz && (ktory != PlanetyLiter || sortTeraz == 2); }

        // ---------- planety liter ----------
        List<Punkt> PunktyLiter(List<Punkt> l)
        {
            var g = Alfabetycznie(l, NazwaPunktu).GroupBy(x => x.litera).ToList(); if (g.Count < 3) return l; var tu = w;
            return g.Select(x => new Punkt { T = x.Key, L = x.Select(y => y.x).ToList(), A = p => Wejdz(new Widok { T = tu.T, Id = tu.Id, Tytul = tu.Tytul + ": " + x.Key, Sciezka = tu.Sciezka, Tresc = tu.Tresc, Wybor = tu.Wybor, Kazdy = tu.Kazdy, Cel = tu.Cel, Tak = tu.Tak, Muzyka = tu.Muzyka, Zdjecia = tu.Zdjecia, Filmy = tu.Filmy, Nagrania = tu.Nagrania, Lit = x.Key }, p) }).ToList();
        }
        void TrescLitery(Kolo k, Punkt x, double d)
        {
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(Kolo.T(x.T, d * 0.3)); var rz = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, d * 0.02) };
            foreach (var p in x.L.Take(4)) { double s = d * 0.155; var i = new Image { Width = s, Height = s, Margin = new Thickness(d * 0.012, 0, d * 0.012, 0) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); if (p.R == null) i.Source = p.Obraz; else if (p.R.Ikona != null) i.Source = p.R.Ikona; else DajIkone(p.R, z => i.Source = z); rz.Children.Add(i); }
            sp.Children.Add(rz); sp.Children.Add(Kolo.T(x.L.Count.ToString(), Math.Max(13, d * 0.095), null, Kolo.Mieta)); k.Content = sp; System.Windows.Automation.AutomationProperties.SetName(k, x.T + ", " + x.L.Count); k.ToolTip = Listwa.Dymek(string.Join(", ", x.L.Take(6).Select(NazwaPunktu)) + (x.L.Count > 6 ? "…" : ""));
        }

        // ---------- litery jako kule ----------
        void Litery(List<Punkt> l, HashSet<string> widac, double s, Func<int, int, Point> gdzieLitera, Action<int> idz)
        {
            var lit = l.Select(x => Litera(NazwaPunktu(x))).ToList(); var r = lit.Distinct().ToList();
            for (int i = 0; i < r.Count; i++) { var z = r[i]; int nr = lit.IndexOf(z); bool tu = widac.Contains(z); var k = new Kolo(s, tu ? Kolo.Mieta : Kolo.TloMiejsce, tu ? Kolo.Mieta : Kolo.Linia) { Klucz = "l:" + z }; k.Sam(z, s * 0.42); if (tu) ((TextBlock)k.Content).Foreground = Kolo.Ciemny; System.Windows.Automation.AutomationProperties.SetName(k, z); k.Click += (q, e) => { Dzwiek.Graj("wiecej", nr % 8); idz(nr); }; k.Postaw(pole, gdzieLitera(i, r.Count)); }
        }
        void Idz(int nr) { w.Obrot = nr; Rysuj(null, false); }
        void NaPolu(FrameworkElement e, double x, double y) { e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(e, x - e.DesiredSize.Width / 2); Canvas.SetTop(e, y); pole.Children.Add(e); }
        bool Gramy(Rzecz r) => r?.Program == true && (w.Id == "gry" || U.Miejsce(r) == "gry" || WygladFolderow.Rodzaj(w.Tytul, null) == "gry");

        // ---------- karuzela ----------
        static readonly double[] _kd = { 330, 236, 186, 152, 126, 106, 90 }, _kx = { 0, 300, 528, 712, 858, 966, 1040 };
        void RysujKaruzele(double W, double H, Dictionary<string, Point> stare, Dictionary<string, double> rozmiary, bool rozwin)
        {
            var l = Pasujace(); int n = l.Count; w.Obrot = ((w.Obrot % n) + n) % n; int m = w.Obrot; double s = Math.Min(W / 1920, H / 945), cy = H * 0.395; var c = srodekTarczy = new Point(W / 2, cy); srSrodka = _kd[0] * s;
            NaPolu(Kolo.T(w.Tytul, Math.Max(22, 40 * s)), c.X, 12 * s); NaPolu(Kolo.T(m + 1 + Tr(" z ") + n, Math.Max(13, 17 * s), FontWeights.Normal, Kolo.Szary), c.X, 12 * s + Math.Max(22, 40 * s) * 1.4);
            var ob = new Ellipse { Width = srSrodka + 16, Height = srSrodka + 16, Stroke = Kolo.Mieta, StrokeThickness = 4, IsHitTestVisible = false }; Canvas.SetLeft(ob, c.X - ob.Width / 2); Canvas.SetTop(ob, c.Y - ob.Height / 2); pole.Children.Add(ob);
            for (int a = _kd.Length - 1; a >= 0; a--) foreach (int zn in a == 0 ? new[] { 1 } : new[] { -1, 1 })
                {
                    if (2 * a > n || 2 * a == n && zn < 0) continue; double d = _kd[a] * s, x = c.X + zn * _kx[a] * s; if (Math.Abs(x - c.X) + d / 2 > W / 2 - 2) continue; int nr = ((m + zn * a) % n + n) % n; var p = l[nr];
                    var k = new Kolo(d, p.R != null ? Kolo.TloProgram : Kolo.TloMiejsce, Kolo.Linia) { Klucz = p.R != null ? "r:" + p.R.Id : p.Miejsce != null ? "m:" + p.Miejsce : "x:" + p.T, R = p.R, Miejsce = p.Miejsce }; var obraz = p.R != null ? p.R.Ikona : p.Obraz; if (d >= 84 && a < 5) k.Tresc(obraz, NazwaPunktu(p), d * 0.42, Math.Max(12, d * (a == 0 ? 0.085 : 0.1)), d * 0.8); else { k.Sama(obraz, NazwaPunktu(p), d * 0.45); } if (a > 2) ((UIElement)k.Content).Opacity = 1 - (a - 2) * 0.17;
                    k.Postaw(pole, new Point(x, cy + a * 6 * s)); if (a == 0) { naSrodkuK = k; Podlacz(k, () => p.A(k.Srodek)); } else Podlacz(k, () => Idz(nr)); Obwod(k); if (k.R != null) ChceIkone(k.R); gdzie[k.Klucz] = k.Srodek; rozmiary[k.Klucz] = d;
                    if (stare.TryGetValue(k.Klucz, out var z)) { k.Wplyn(z, true, 0); if (bylyRozmiary.TryGetValue(k.Klucz, out var bd)) k.Rosnij(bd / d); } else if (rozwin) k.Wplyn(c, false, a * 20);
                }
            var t = l[m]; double y = cy + srSrodka / 2 + 34 * s; var na = Kolo.T(NazwaPunktu(t), Math.Max(24, 46 * s)); NaPolu(new Przewijany(na, W * 0.7), c.X, y); y += Math.Max(24, 46 * s) * 1.36;
            var kiedy = t.R == null ? "" : Dziala(t.R) ? Tr("działa") : Kiedy(t.R, DateTime.Now); if (kiedy != "") NaPolu(Kolo.T(kiedy, Math.Max(13, 18 * s), FontWeights.Normal, Kolo.Szary), c.X, y); y += Math.Max(13, 18 * s) * 1.5 + 6 * s;
            var rzad = new StackPanel { Orientation = Orientation.Horizontal }; void P(string q, Action a, bool mi) { var b = Przycisk(q, Math.Max(15, 20 * s), a, mi); b.Margin = new Thickness(6, 0, 6, 0); rzad.Children.Add(b); }
            bool menu = w.T == Typ.WTle || w.T == Typ.Kosz || ZUstawien; P(Tr(ZUstawien ? "Wybierz" : menu ? "Co zrobić?" : w.T == Typ.Usuniete ? "Wróć na listę" : t.R != null && Dziala(t.R) ? "Przejdź" : Gramy(t.R) ? "Graj" : "Otwórz"), () => t.A(c), true); if (!menu) P(Tr("Więcej opcji"), () => Menu(naSrodkuK, naSrodkuK.TranslatePoint(new Point(naSrodkuK.D / 2, naSrodkuK.D / 2), Ekran)), false); NaPolu(rzad, c.X, y); y += Math.Max(15, 20 * s) * 1.36 + 34 * s + 8;
            double ls = Math.Max(30, 50 * s); if (sortTeraz == 2) { Litery(l, new HashSet<string> { Litera(NazwaPunktu(t)) }, ls, (i, ile) => { double k = Math.Min(62 * s + 4, (W - 40) / ile); return new Point(c.X + (i - (ile - 1) / 2.0) * k, y + ls / 2); }, Idz); } y += ls + 18 * s + 4;
            var dol = new StackPanel { Orientation = Orientation.Horizontal }; var pt = PoleTutaj(Math.Max(300, 440 * s)); pt.Margin = new Thickness(0, 0, 8, 0); dol.Children.Add(pt); foreach (var b in GuzikiWidoku(Math.Max(13, 16 * s + 1), 240, null)) { b.Margin = new Thickness(4, 0, 4, 0); b.VerticalAlignment = VerticalAlignment.Center; dol.Children.Add(b); } NaPolu(dol, c.X, Math.Min(y, H - 48)); FokusTutaj();
            if (szukajTu?.IsKeyboardFocused != true && !szukaj.IsKeyboardFocused && IsActive) naSrodkuK.Focus();   // Enter otwiera, strzałki przesuwają
        }
        Dictionary<string, double> bylyRozmiary = new Dictionary<string, double>();

        // ---------- najczęstsze i lista ----------
        void RysujNajczesciej(double W, double H, Point? skad, bool rozwin)
        {
            var l = Pasujace(); int n = l.Count; bool az = sortTeraz == 2; double r = Math.Min(H * 0.475, W * 0.24), ls = Math.Max(24, r * 0.08), cx = W - r - ls * 1.7 - Math.Max(8, W * 0.02); var c = srodekTarczy = new Point(cx, H / 2); srSrodka = 2 * r; Tlo(0, 0, c, 2 * r);
            // lewa strona: osiem rzeczy, po które sięga się najczęściej; gdy nic o tym nie wiadomo (folder) - najnowsze
            var ul = l.Where(x => x.R?.Ile > 0).OrderByDescending(x => x.R.Ile).ThenByDescending(x => x.R.Ostatnio).Take(8).ToList(); bool czeste = ul.Count >= 3; if (!czeste) ul = l.Where(x => x.R != null).OrderByDescending(x => x.R.Ostatnio).Take(8).ToList(); if (ZUstawien) ul = l.OrderBy(x => x.Nr).Take(8).ToList();
            // na planecie niżej: ostatnio dodane (właściciel 2026-12-26: „w grach brakuje ostatnio dodane to też ważne”); rząd albo dwa, gdy najczęstszych jest mało
            var nowe = w.T != Typ.Miejsce ? new List<Punkt>() : l.Where(x => x.R?.Dodano.Year > 2000).OrderByDescending(x => x.R.Dodano).Take(ul.Count > 3 ? 3 : 6).ToList(); if (nowe.Count > 0) ul = ul.Take(6).ToList(); var np = NaPlikach ? PunktyNowe(3) : new List<Punkt>(); if (np.Count > 0) { ul = ul.Take(3).ToList(); nowe = nowe.Take(3).ToList(); } double tytul = (nowe.Count > 0 ? 120 : 60) + (np.Count > 0 ? 60 : 0);   // ustawienia: najważniejsze są pierwsze na orbicie
            double L = cx - r - 24, pk = Math.Min(L / 3.12, (H - 30 - tytul) / 3.3), d = pk * 0.92, lx = L / 2 + 4, ty = (H - 3 * pk - tytul) / 2; var tn = Kolo.T(!czeste && (ul.Count == 0 || ul[0].R == null || ul[0].R.Ostatnio.Year < 2000) ? w.Tytul : Tr(!czeste ? "Najnowsze" : Gramy(ul[0].R) ? "Najczęściej grane" : "Najczęściej używane"), Math.Max(18, H * 0.034)); if (np.Count > 0) { NaPolu(Kolo.T(Tr("Nowe pliki"), tn.FontSize), lx, ty + 4); ty += 56; Kule(np, "np:"); ty += pk + 4; } NaPolu(tn, lx, ty); ty += 60;
            void Kule(List<Punkt> co, string klucz) { for (int i = 0; i < co.Count; i++)
            {
                var x = co[i]; int rz = i / 3, wRzedzie = Math.Min(3, co.Count - rz * 3); var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Klucz = klucz + (x.R?.Id ?? x.T), R = x.R }; k.Tresc(x.R != null ? x.R.Ikona : x.Obraz, NazwaPunktu(x), d * (x.Pod != null ? 0.36 : 0.42), Math.Max(12, d * (x.Pod != null ? 0.09 : 0.1)), d * 0.8); if (x.Pod != null) k.Dopisz(x.Pod); k.Postaw(pole, new Point(lx + (i % 3 - (wRzedzie - 1) / 2.0) * pk, ty + (rz + 0.5) * pk)); Podlacz(k, () => x.A(k.Srodek)); Obwod(k); if (x.R != null) ChceIkone(x.R); gdzie[k.Klucz] = k.Srodek; if (rozwin) k.Wplyn(skad ?? c, false, i * 14);
            } }
            Kule(ul, "u:"); if (nowe.Count > 0) { ty += (ul.Count + 2) / 3 * pk; NaPolu(Kolo.T(Tr("Ostatnio dodane"), tn.FontSize), lx, ty + 6); ty += 60; Kule(nowe, "n:"); }
            // duża kula: dwie kolumny po kolei w dół
            double rh = Math.Max(36, Math.Min(58, r * 0.124)), kol = r * 0.73; int wierszy = Math.Max(4, (int)(r * 1.26 / rh)), strona = 2 * wierszy; w.Obrot = Math.Max(0, Math.Min(w.Obrot, n - 1)); int od = w.Obrot; var teraz = DateTime.Now; var g = new Grid(); tarczaSrodka.Child = g;
            var gora = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, r * 0.09, 0, 0) }; var ti = Kolo.T(w.Tytul + (az ? Tr(": wszystkie A–Z") : ": " + n), Math.Max(16, r * 0.072)); gora.Children.Add(new Przewijany(ti, r)); var pt = PoleTutaj(r * 0.95); pt.Margin = new Thickness(0, 5, 0, 0); gora.Children.Add(pt); g.Children.Add(gora);
            var kolumny = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, r * 0.345, 0, 0) }; g.Children.Add(kolumny); var widac = new HashSet<string>();
            for (int q = 0; q < 2; q++)
            {
                var sp = new StackPanel { Width = kol }; kolumny.Children.Add(sp); for (int i = od + q * wierszy; i < Math.Min(n, od + (q + 1) * wierszy); i++) { var li = Litera(NazwaPunktu(l[i])); widac.Add(li); bool nowa = az && (i == od + q * wierszy || Litera(NazwaPunktu(l[i - 1])) != li); var wi = l[i].R != null ? Wiersz(l[i], nowa ? li : "", rh, teraz, w.T == Typ.Usuniete) : WierszKsiezyca(l[i], nowa ? li : "", rh); wi.Height = rh; sp.Children.Add(wi); }
            }
            var dol = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, r * 0.075) }; StackPanel Rz() { var x = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) }; dol.Children.Add(x); return x; } double pf = Math.Max(12.5, Math.Min(16, r * 0.036)); var r1 = Rz(); var rk = w.T == Typ.Kosz ? Rz() : null; var r2 = Rz(); if (rk != null) dol.Margin = new Thickness(0, 0, 0, r * 0.045);   // kosz ma o dwa przyciski więcej - osobny rząd
            void P(string t, Action a) { var b = Przycisk(t, pf, a, false); b.Padding = new Thickness(13, 2, 13, 3); b.Margin = new Thickness(3, 0, 3, 0); r1.Children.Add(b); } if (od > 0) P(Tr("Wcześniej"), () => Idz(Math.Max(0, od - strona))); if (od + strona < n) P(Tr("Dalej"), () => Idz(od + strona));
            var gu = GuzikiWidoku(pf, 220, null); for (int i = 0; i < gu.Count; i++) { gu[i].Padding = new Thickness(13, 2, 13, 3); gu[i].Margin = new Thickness(3, 0, 3, 0); (rk != null && i >= gu.Count - (droga.Count > 1 ? 4 : 3) && i < gu.Count - (droga.Count > 1 ? 2 : 1) ? rk : (rk != null ? i < 2 : i < gu.Count - 2) && r1.Children.Count < 4 ? r1 : r2).Children.Add(gu[i]); } g.Children.Add(dol);
            if (az) Litery(l, widac, ls, (i, ile) => { double a = (-64 + 128.0 * i / Math.Max(1, ile - 1)) * Math.PI / 180, pr = r + 11 + ls * 0.75; return new Point(c.X + pr * Math.Cos(a), c.Y + pr * Math.Sin(a)); }, Idz); FokusTutaj();
        }
        // własny księżyc na liście (w „Moich skrótach”)
        FrameworkElement WierszKsiezyca(Punkt x, string litera, double rh)
        {
            double pismo = Math.Max(14, Math.Min(18, rh * 0.33)); var sp = new DockPanel(); void D(FrameworkElement e) { e.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(e); } var li = Kolo.T(litera, pismo, null, Kolo.Mieta); li.Width = rh * 0.5; D(li); D(new Image { Source = x.Obraz, Width = rh * 0.62, Height = rh * 0.62, Margin = new Thickness(0, 0, 12, 0) }); var na = Kolo.T(NazwaPunktu(x), pismo); na.HorizontalAlignment = HorizontalAlignment.Left; D(new Przewijany(na));
            var b = Przycisk("", pismo, () => x.A(Srodek()), false); b.Content = sp; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Background = b.BorderBrush = Brushes.Transparent; b.Padding = new Thickness(8, 0, 8, 0); System.Windows.Automation.AutomationProperties.SetName(b, NazwaPunktu(x)); return b;
        }
        // kółko myszy i PageUp/PageDown; prawda = obsłużone tutaj
        bool ObrocDuzy(int k)
        {
            if (WidokDuzy(Karuzela)) { int n = Punkty().Count; w.Obrot = ((w.Obrot + (Math.Abs(k) > 2 ? k : Math.Sign(k))) % n + n) % n; Dzwiek.Graj("wiecej", w.Obrot % 8); Rysuj(null, false); return true; }
            if (WidokDuzy(Galaktyka) || WidokDuzy(Sloneczne)) { int n = Punkty().Count; if (w.Lit != null) n = Pasujace().Count; if (galaktykaMiesci > 0 && n > galaktykaMiesci) Idz(((w.Obrot + Math.Sign(k) * 3) % n + n) % n); return true; }
            if (WidokDuzy(Najczesciej)) { int n = Punkty().Count, nowy = Math.Max(0, Math.Min(Math.Max(0, n - 8), w.Obrot + Math.Sign(k) * 4)); if (nowy != w.Obrot) Idz(nowy); return true; } return false;
        }
    }
}
