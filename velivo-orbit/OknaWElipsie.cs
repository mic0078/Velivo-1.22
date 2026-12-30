using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🛸 nowy wygląd okien: te same dane i czynności co w prostokątnych, tylko inne ułożenie (właściciel 2026-12-28: „dodaj wszędzie, gdzie to się nadaje”)
    sealed partial class Okno
    {
        static readonly Brush Czerwony = PanelWindows.Barwa(0xFFFF6B81);
        // wygięty pasek, który w całości jest przyciskiem; na oddanym płótnie leży to, co ma być w środku
        Button PasekLuku(Canvas c, KsztaltElipsy e, double t, double x1, double x2, double ht, Action a, out Canvas k, out Action<bool> wybrany)
        {
            var g = e.Pas(t, x1, x2, ht); var r = g.Bounds; var pas = new Path { Data = g, Fill = SzkloWiersza }; k = new Canvas { Width = r.Width, Height = r.Height, RenderTransform = new TranslateTransform(-r.X, -r.Y) }; k.Children.Add(pas); bool on = false; var b = new Button { Template = _luk, Content = k, Width = r.Width, Height = r.Height, Cursor = Cursors.Hand, FocusVisualStyle = null };
            void Stan() { pas.Stroke = on || b.IsMouseOver || b.IsKeyboardFocused ? Kolo.Mieta : Kolo.Linia; pas.StrokeThickness = b.IsKeyboardFocused ? 3 : on ? 2 : 1.1; } wybrany = q => { on = q; Stan(); }; b.MouseEnter += (s, z) => Stan(); b.MouseLeave += (s, z) => Stan(); b.IsKeyboardFocusedChanged += (s, z) => Stan(); b.Click += (s, z) => a(); Stan(); Canvas.SetLeft(b, r.X); Canvas.SetTop(b, r.Y); c.Children.Add(b); return b;
        }
        static Path Pasek1(Canvas c, KsztaltElipsy e, double t, double x1, double x2, double ht, Brush tlo, Brush linia) { var p = new Path { Data = e.Pas(t, x1, x2, ht), Fill = tlo, Stroke = linia, StrokeThickness = 1.1 }; c.Children.Add(p); return p; }

        // ---------- zarządca programów ----------
        void ProgramyWElipsie()
        {
            var w = new OknoElipsy(this); var e = w.E; double s = w.S, A = e.A; w.Napis(Tr("Zarządca programów"), -0.88, 0, 0, 32, true, Kolo.Mieta); var cale = w.C; var dol = new Canvas(); cale.Children.Add(dol); var grupy = new Canvas(); cale.Children.Add(grupy); List<Zainstalowany> l = null; long naj = 1; string stareGrupy = null; Button wy = null, ni = null; NapisLuku ktore = null;
            var li = new ListaElipsy(w, U.RuchStoi, -0.625, 0.625, 1, -0.475, 0.83, 50, 10) { Od = (int)Math.Round(miejsceP) }; var razem = new NapisLuku(e, "", RzadGora, w.X(385), -1, w.F(16), false, Kolo.Szary, w.X(225)); cale.Children.Add(razem);
            double kx = w.X(-430); foreach (var (t, nr) in new[] { ("Nazwa A–Z", 0), ("Najnowsze", 1), ("Największe", 2) }) { double sz = w.Szer(Tr(t)); GuzikLuku(cale, e, Tr(t), RzadGora, kx + sz / 2, sz, GruboscGuzika, w.F(17), U.ProgramyKolej == nr, () => { if (U.ProgramyKolej == nr) return; U.ProgramyKolej = nr; Zapisz(); miejsceP = 0; RysujProgramy(); }); kx += sz + w.Odstep; }
            DispatcherTimer pisze = null; double sp = w.X(370) - kx; var pole1 = w.Szukaj(kx + sp / 2, sp, szukaP, q => { if (pisze == null) { pisze = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; pisze.Tick += Dziennik.Pewnie(() => { pisze.Stop(); li.Od = 0; Lista(true); }); } szukaP = q; pisze.Stop(); pisze.Start(); }, "Szukaj po nazwie");
            void Grupy1()
            {
                var ile = SpisProgramow.Grupy.Select(g => IleP(g.id)).ToArray(); var stan = grupaP + string.Join(",", ile) + (programyZ == null); if (stan == stareGrupy) return; stareGrupy = stan; bool ognisko = grupy.IsKeyboardFocusWithin; grupy.Children.Clear(); double krok = 1.06 / ile.Length, x1 = -A * 0.83, x2 = -A * 0.5; for (int i = 0; i < ile.Length; i++)
                {
                    var g = SpisProgramow.Grupy[i]; double t = -0.53 + krok * (i + 0.5); var b = PasekLuku(grupy, e, t, x1, x2, krok * 0.44, () => { if (grupaP == g.id) return; grupaP = g.id; li.Od = 0; Dzwiek.Graj("menu"); Lista(true); }, out var k, out var wybrany); wybrany(g.id == grupaP); ObrazLuku(k, e, Kolo.Rysunek(g.rys), x1 + 48 * s, t, 28 * s); k.Children.Add(new NapisLuku(e, Tr(g.nazwa), t, x1 + 74 * s, -1, w.F(16), true, Kolo.Napis, x2 - x1 - 132 * s)); if (programyZ != null) k.Children.Add(new NapisLuku(e, ile[i].ToString(), t, x2 - 20 * s, 1, w.F(15), false, Kolo.Szary));
                    AutomationProperties.SetName(b, Tr(g.nazwa) + ": " + ile[i]); if (g.id == SpisProgramow.Skladniki) b.ToolTip = Listwa.Dymek(Tr("Korzystają z nich inne programy. Zostaw je, jeśli nie wiesz, do czego służą")); if (ognisko && g.id == grupaP) b.Focus();
                }
            }
            void Lista(bool grupyTez)
            {
                if (grupyTez) Grupy1(); l = programyZ == null ? new List<Zainstalowany>() : DaneP(); naj = Math.Max(1, l.Count == 0 ? 1 : l.Max(q => q.Rozmiar)); li.Pusto = Tr(programyZ == null ? "Sprawdzam, co jest zainstalowane…" : szukaP != "" ? "Nie ma takiego programu" : "W tej grupie nie ma programów"); razem.Zmien(RazemP(l), Kolo.Szary); li.Ile = l.Count; li.Rysuj(); Dol();
            }
            li.Mozna = (a, b) => { miejsceP = li.Od; wy?.Czynny(a); ni?.Czynny(b); ktore?.Zmien(li.Ktore, Kolo.Szary); };
            void Dol()
            {
                bool ognisko = dol.IsKeyboardFocusWithin; dol.Children.Clear(); w.C = dol; double x0 = w.X(-505); var st = w.Rzad(RzadDol, x0, (Tr("Wyżej"), null, false, 0, () => li.Przesun(1 - li.Naraz)), (Tr("Niżej"), null, false, 0, () => li.Przesun(li.Naraz - 1))); wy = st[0]; ni = st[1]; wy.Czynny(li.Od > 0); ni.Czynny(li.Od + li.Naraz < li.Ile); x0 += w.Szer(Tr("Wyżej")) + w.Szer(Tr("Niżej")) + 2 * w.Odstep; dol.Children.Add(ktore = new NapisLuku(e, li.Ktore, RzadDol, x0 + 6 * s, -1, w.F(16), false, Kolo.Szary));
                double kon = w.X(505), sw = w.Szer(Tr("Wróć")); w.Rzad(RzadDol, kon - sw, (Tr("Wróć"), null, true, 0, ZamknijNakladke)); kon -= sw + w.Odstep; string pod = Tr("Kliknij ikony, żeby zaznaczyć kilka programów"); if (programyZ != null)
                    if (zaznP.Count > 0)
                    {
                        var za = programyZ.Where(z => zaznP.Contains(z.Klucz)).ToList(); long suma = za.Sum(z => Math.Max(0, z.Rozmiar)); double so = w.Szer(Tr("Odznacz")); w.Rzad(RzadDol, kon - so, (Tr("Odznacz"), null, false, 0, () => { zaznP.Clear(); li.Rysuj(); Dol(); })); kon -= so + w.Odstep; var od = Tr("Odinstaluj zaznaczone: ") + za.Count + (suma > 0 ? " · " + KoszWindows.Rozmiar(suma) : ""); double sz = w.Szer(od, true); var b = GuzikLuku(dol, e, od, RzadDol, kon - sz / 2, sz, GruboscGuzika, w.F(17), false, () => PytajKilka(za), Kolo.Rysunek("odinstaluj"), Czerwony); if (ognisko) b.Focus(); pod = Tr("Zaznaczone: ") + za.Count;
                    }
                    else if (usuwanieIle > 0) { double so = w.Szer(Tr("Przerwij")); w.Rzad(RzadDol, kon - so, (Tr("Przerwij"), null, false, 0, () => { KoniecKolejki(); Dol(); })); pod = Tr("Trwa odinstalowanie: ") + usuwanieNr + Tr(" z ") + usuwanieIle; }
                    else { bool ws = U.ProgramyWSterach; var t = Tr(ws ? "Zdejmij ze Sterów" : "Połóż w Sterach"); double so = w.Szer(t, true); w.Rzad(RzadDol, kon - so, (t, ws ? "o-zdejmij" : "o-listwa", false, 0, () => { ZarzadcaWSterach(!U.ProgramyWSterach); Dol(); }))[0].ToolTip = Listwa.Dymek(Tr(ws ? "Przycisk Zarządcy programów zniknie ze Sterów" : "Zarządca programów będzie na dole ekranu, na jedno kliknięcie")); }
                w.Napis(pod, 0.86, 0, 0, 17, false, zaznP.Count > 0 || usuwanieIle > 0 ? Kolo.Mieta : Kolo.Szary); w.C = cale;
            }
            li.Wiersz = (c, t, x1, x2, ht) =>
            {
                Zainstalowany z = null; c.MouseRightButtonUp += (q, f) => { f.Handled = true; MenuZainstalowanego(z); }; var pas = Pasek1(c, e, t, x1, x2, ht, SzkloWiersza, Kolo.Linia); void Ramka() { bool za = z != null && zaznP.Contains(z.Klucz); pas.Stroke = za || c.IsMouseOver ? Kolo.Mieta : Kolo.Linia; pas.StrokeThickness = za ? 2 : 1.1; } c.MouseEnter += (q, f) => Ramka(); c.MouseLeave += (q, f) => Ramka(); double X(double v) => x1 + v * s; void N(FrameworkElement k, double v, double d) { var p = e.P(X(v), t); Canvas.SetLeft(k, p.X - d / 2); Canvas.SetTop(k, p.Y - d / 2); c.Children.Add(k); }
                double di = Math.Max(24, 38 * s); var ik = new Kolo(di, Kolo.TloProgram, Kolo.Linia); ik.Sama(Kolo.Rysunek("programy"), "", di * 0.72); N(ik, 34, di); ik.Click += (q, f) => { if (!zaznP.Remove(z.Klucz)) zaznP.Add(z.Klucz); li.Rysuj(); Dol(); }; var siec = Kolo.ZnakS(Math.Max(13, 16 * s)); N(siec, 19, 30 * s);
                var n = new NapisLuku(e, "", t, X(66), -1, w.F(17.5), true, Kolo.Napis, 262 * s); c.Children.Add(n); double wg = 34.0 / 50 * ht; var gr = GuzikLuku(c, e, "", t, X(418), 158 * s, wg, w.F(13.5), false, () => WybierzGrupeP(z)); gr.ToolTip = Listwa.Dymek(Tr("Kliknij, żeby przenieść do innej grupy")); var op = new NapisLuku(e, "", t, X(512), -1, w.F(14.5), false, Kolo.Szary, 176 * s); c.Children.Add(op);
                double b1 = X(700), b2 = X(768), bh = ht * 0.2; Pasek1(c, e, t, b1, b2, bh, Kolo.Tor, null); var ile = Pasek1(c, e, t, b1, b2, bh, Kolo.Mieta, null); var ro = new NapisLuku(e, "", t, X(864), 1, w.F(16), true, Kolo.Napis); c.Children.Add(ro);
                double so = NapisLuku.Szer(Tr("Odinstaluj"), w.F(14.5), true) + 34 * s, st = NapisLuku.Szer(Tr("Otwórz"), w.F(14.5), true) + 34 * s, kon = x2 - 46 * s; var od = GuzikLuku(c, e, Tr("Odinstaluj"), t, kon - so / 2, so, ht * 0.78, w.F(14.5), false, () => PytajOdinstaluj(z.Ikona, z.W, z), null, Czerwony); var ot = GuzikLuku(c, e, Tr("Otwórz"), t, kon - so - 9 * s - st / 2, st, ht * 0.78, w.F(14.5), false, () => { ZamknijNakladke(); Otworz(z.R, Srodek()); });
                return nr =>
                {
                    var q = z = l[nr]; bool za = zaznP.Contains(q.Klucz); ik.BorderBrush = za ? Kolo.Mieta : Kolo.Linia; ik.Tag = za ? 3.0 : 1.0; if (za) ik.Obraz(PanelWindows.Obraz(PtaszekL, 0xFF5FE3C0)); else { ik.Obraz(q.Ikona.Ikona ?? Kolo.Rysunek("programy")); if (q.Ikona.Ikona == null && (q.R != null || q.W.Ikona != "")) DajIkone(q.Ikona, i => { if (i != null && ReferenceEquals(q, z) && !zaznP.Contains(q.Klucz)) ik.Obraz(i); }); } ik.ToolTip = Listwa.Dymek(Tr(za ? "Odznacz" : "Zaznacz, żeby odinstalować kilka naraz")); AutomationProperties.SetName(ik, Tr("Zaznacz: ") + q.Nazwa);
                    siec.Visibility = NaInnymP(q) ? Visibility.Visible : Visibility.Hidden; n.Zmien(q.Nazwa, Kolo.Napis); var g = GrupaP(q); ((NapisLuku)gr.Tag).Zmien(Tr(SpisProgramow.Grupy.First(f => f.id == g).nazwa), Kolo.Napis); AutomationProperties.SetName(gr, Tr("Grupa: ") + q.Nazwa); op.Zmien(OpisP(q, out bool dz), dz ? Kolo.Mieta : Kolo.Szary); ile.Visibility = q.Rozmiar > 0 ? Visibility.Visible : Visibility.Hidden; if (q.Rozmiar > 0) ile.Data = e.Pas(t, b1, b1 + Math.Max(4 * s, (b2 - b1) * q.Rozmiar / naj), bh);
                    ro.Zmien(RozmiarP(q), Kolo.Napis); AutomationProperties.SetName(od, Tr("Odinstaluj") + ": " + q.Nazwa); ot.Visibility = q.R != null ? Visibility.Visible : Visibility.Hidden; AutomationProperties.SetName(ot, Tr("Otwórz") + ": " + q.Nazwa); Ramka();
                };
            };
            // gdy przychodzą rozmiary, kolejność zmienia się tylko wtedy, gdy nikt akurat nie celuje w listę
            bool czekaL = false; listaP1 = () => { if (U.ProgramyKolej == 2 && li.Zajeta) { if (!czekaL) { czekaL = true; li.PoWyjsciu(() => { czekaL = false; Lista(true); }); } li.Rysuj(); return; } Lista(true); }; Lista(true); pole1.Loaded += (q, f) => { pole1.Focus(); pole1.CaretIndex = pole1.Text.Length; };
        }

        // ---------- wyłącznik internetu ----------
        void WylacznikWElipsie()
        {
            var w = new OknoElipsy(this); var e = w.E; double s = w.S; w.Tytul(Tr("Internet i sieć domowa"), Tr("Kliknij kulę. Zmiana działa od razu, dla wszystkich programów."));
            for (int i = 0; i < 3; i++)
            {
                int nr = i; var (rys, t, o) = _stany[i]; bool on = Sluza.Stan == i; double x = (i - 1) * e.A * 0.48, d = 246 * s; var k = new Kolo(d, Kolo.TloProgram, on ? Kolo.Mieta : Kolo.Linia, on ? 4 : 1); var im = new Image { Source = Kolo.Rysunek(rys), Width = 92 * s, Height = 92 * s, Margin = new Thickness(0, 0, 0, 8 * s) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); k.Content = Pion(im, Kolo.T(Tr(t), w.F(21))); AutomationProperties.SetName(k, Tr(t).Replace('\n', ' ')); k.Click += (q, z) => ZmienSiec(nr); if (on) k.Loaded += (q, z) => k.Focus(); w.Poloz(k, d, e.P(x, -0.3));
                double r = 0.13; if (on) w.Napis(Tr("Tak jest teraz"), r, x, 0, 18, true, Kolo.Mieta); r += 0.085; foreach (var z in Wiersze(Tr(o), w.F(17), e.A * 0.42)) { w.Napis(z, r, x, 0, 17, false, Kolo.Napis, e.A * 0.46); r += 0.075; }
            }
            Pasek1(w.C, e, 0.6, -e.A * 0.5, e.A * 0.5, 0.058, Kolo.TloPola, Kolo.Linia).IsHitTestVisible = false; var wlk = Kolo.Mieta; var wyl = PanelWindows.Barwa(Pom); if (siecPracuje) w.Barwne(0.6, 18, (siecCzeka, true, wlk)); else w.Barwne(0.6, 18, (Tr("Internet") + ": ", false, Kolo.Napis), (Sluza.Stan == 0 ? Tr("włączony") : KiedyWylaczony(), true, Sluza.Stan == 0 ? wlk : wyl), ("          " + Tr("Sieć domowa") + ": ", false, Kolo.Napis), (Tr(Sluza.Stan == 2 ? "odcięta" : "włączona"), true, Sluza.Stan == 2 ? wyl : wlk));
            w.Rzad(0.745, -w.Szer(Tr("Wróć")) / 2, (Tr("Wróć"), null, true, 0, ZamknijNakladke)); w.Napis(Tr("Po ponownym uruchomieniu komputera wszystko wraca samo. Windows pyta o zgodę raz."), 0.875, 0, 0, 17, false, Kolo.Szary, e.A * 1.0);
        }

        // ---------- inaczej niż w Windows ----------
        void InaczejWElipsie((string rys, string t, string o)[] co)
        {
            var w = new OknoElipsy(this); var e = w.E; double s = w.S; w.Tytul(Tr("Inaczej niż w Windows"), Tr("Pięć rzeczy, które warto wiedzieć na start."), Kolo.Rysunek("o-zamien")); double krok = 1.26 / co.Length; for (int i = 0; i < co.Length; i++)
            {
                double t = -0.63 + krok * (i + 0.5), x1 = -e.A * 0.62, x2 = e.A * 0.62, od = x1 + 124 * s; Pasek1(w.C, e, t, x1, x2, krok * 0.44, SzkloWiersza, Kolo.Linia).IsHitTestVisible = false; ObrazLuku(w.C, e, ObrazInaczej(co[i].rys), x1 + 72 * s, t, 60 * s); w.Napis(Tr(co[i].t), t - 0.04, od, -1, 21, true, Kolo.Napis, x2 - od - 40 * s); w.Napis(Tr(co[i].o), t + 0.045, od, -1, 17, false, Kolo.Szary, x2 - od - 40 * s);
            }
            var b = w.Rzad(0.77, -w.Szer(Tr("Wróć")) / 2, (Tr("Wróć"), null, true, 0, ZamknijNakladke))[0]; b.Loaded += (q, z) => b.Focus();
        }
        static ImageSource ObrazInaczej(string rys) => rys == "dziura" ? ObrazDziury.Ikona(true) : Kolo.Rysunek(rys == "okna" ? "u-okna" : rys);

        // ---------- zwykłe okna: wiersz listy ----------
        Func<Canvas, double, double, double, double, Action<int>> WierszOkna(OknoElipsy w, string guzik, string rys, Func<int, (string k, Rzecz r, string n, string stan)> dane, Action<int> klik) => (c, t, x1, x2, ht) =>
        {
            var e = w.E; double s = w.S, sz = NapisLuku.Szer(guzik, w.F(15.5), true) + 64 * s, kon = x2 - 40 * s; int nr = 0; string klucz = null; var pas = Pasek1(c, e, t, x1, x2, ht, SzkloWiersza, Kolo.Linia); c.MouseEnter += (q, z) => pas.Stroke = Kolo.Mieta; c.MouseLeave += (q, z) => pas.Stroke = Kolo.Linia; var im = ObrazLuku(c, e, null, x1 + 56 * s, t, 38 * s); var zs = ZnakLuku(c, e, x1 + 56 * s, t, s); var n = new NapisLuku(e, "", t, x1 + 92 * s, -1, w.F(18.5), true, Kolo.Napis, 400 * s); var st = new NapisLuku(e, "", t, x1 + 512 * s, -1, w.F(15.5), false, Kolo.Szary, kon - sz - x1 - 530 * s); c.Children.Add(n); c.Children.Add(st); var b = GuzikLuku(c, e, guzik, t, kon - sz / 2, sz, ht * 0.8, w.F(15.5), true, () => klik(nr), Kolo.Rysunek(rys));
            return i => { nr = i; var (k, r, na, sta) = dane(i); klucz = k; void Daj(ImageSource q) { if (q != null && klucz == k) im.Source = q; } im.Source = Kolo.Rysunek("programy"); if (r != null) { Daj(r.Ikona); if (r.Ikona == null) DajIkone(r, Daj); } else if (!k.StartsWith("app:", StringComparison.Ordinal)) Daj(IkonaProgramu(k, Daj)); zs.Visibility = r?.Siec == true ? Visibility.Visible : Visibility.Hidden; n.Zmien(na, Kolo.Napis); st.Zmien(sta, Kolo.Szary); AutomationProperties.SetName(b, guzik + ": " + na); };
        };
    }
}
