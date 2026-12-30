using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // jeden program w zestawie: gdzie ma stanąć. Jak: patrz Okno.CalyE i dalej; Miejsce to części pola (x, y, szerokość, wysokość)
    public sealed class WZestawie { public string Id { get; set; } public int Pulpit { get; set; } public int Ekran { get; set; } public int Jak { get; set; } public double[] Miejsce { get; set; } public string Sciezka { get; set; } }   // Sciezka - plik albo folder, a nie program
    public sealed class ZestawProgramow { public string Nazwa { get; set; } = ""; public int Na { get; set; } public int Drugi { get; set; } = -1; public List<WZestawie> Programy { get; set; } = new List<WZestawie>(); }   // Na - pulpit, na którym się kończy; Drugi - ten obok, gdy oba były widoczne naraz

    // 🚀 zestawy (makieta zatwierdzona przez właściciela 2026-12-30): kilka programów otwieranych jednym kliknięciem, każdy na swoim pulpicie i miejscu. Zestaw to zapamiętany stan tego, co otwarte; program, który już działa, tylko wraca na swoje miejsce
    sealed partial class Okno
    {
        const int CalyE = 0, WOknieE = 1, PierwszyE = 2, DrugiE = 3, PierwszyPionE = 4, DrugiPionE = 5, ZwinietyE = 6, ZwykleE = 7, JakZawszeE = 8; internal const string KluczZest = "zestaw"; const int NajZestawow = 11;
        internal void OtworzZestawy() { if (w.T != Typ.Zestawy) Wejdz(new Widok { T = Typ.Zestawy, Tytul = Tr("Zestawy") }, null); }

        void LekcjaZestawow() { U.Zna.Remove("zestawy"); terazP.Remove("zestawy"); DoSrodka(); OtworzZestawy(); }

        // ---------- zapamiętywanie ----------
        List<WZestawie> CoOtwarte(out List<string> obce)
        {
            var prog = Win.Dzialajace().SelectMany(x => x.Value.Select(h => (h, x.Key))).ToDictionary(x => x.h, x => x.Key); OtwarteWszedzie(); var para = przestrzen?.ParaTeraz ?? default; var l = new List<WZestawie>(); obce = new List<string>();
            foreach (var h in Win.Otwarte().Where(h => prog.ContainsKey(h) && !schowane.Contains(h)))   // od okna na wierzchu
            {
                var r = Wszystko.Where(x => x.Program && JegoOkno(x, h, prog[h])).OrderBy(x => x.Argumenty() ? 1 : 0).FirstOrDefault(); if (r == null) { obce.Add(Win.Tytul(h)); continue; } if (l.Any(x => x.Id == r.Id)) continue;
                var e = EkranOkna(h); var p = PrzO(h); var x1 = new WZestawie { Id = r.Id, Pulpit = Pulpit.Gdzie(h), Ekran = e == null ? 0 : monitory.FindIndex(m => m.m == e.Monitor) }; l.Add(x1);
                if (Win.Zwiniete(h) || odlozone.Contains(h)) x1.Jak = ZwinietyE; else if (h == para.a) x1.Jak = para.pion ? PierwszyPionE : PierwszyE; else if (h == para.b) x1.Jak = para.pion ? DrugiPionE : DrugiE;
                else if (p == null || p.Zwykle(h)) { x1.Jak = ZwykleE; x1.Miejsce = Przestrzen.NaMonitorze(h); } else if ((x1.Miejsce = p.WPolu(h)) != null || U.WOknie.Contains(prog[h].ToLowerInvariant())) x1.Jak = WOknieE;
            }
            return l;
        }
        string OpisMiejsca(WZestawie x)
        {
            var jak = Tr(new[] { "cały ekran", "w oknie", "po lewej", "po prawej", "na górze", "na dole", "zminimalizowany", "zwykłe okno", "otworzy się jak zwykle" }[Math.Max(0, Math.Min(8, x.Jak))]); return x.Ekran > 0 ? Tr("drugi ekran") + ", " + jak : Pulpit.Ile > 1 || x.Pulpit > 0 ? (x.Pulpit < Pulpit.Ile ? Pulpit.Nazwa(x.Pulpit) : Tr("Pulpit ") + (x.Pulpit + 1)) + ", " + jak : jak;
        }
        static string IleProgramow(int n) => n + " " + Tr(n == 1 ? "program" : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? "programy" : "programów");
        readonly Dictionary<string, Rzecz> plikiZ = new Dictionary<string, Rzecz>();
        // pliku z dysku Orbit nie musi mieć na żadnej planecie: zestaw pamięta, gdzie leży
        Rzecz RzeczZestawu(WZestawie x) { var r = Wszystko.FirstOrDefault(q => q.Id == x.Id); if (r != null || x.Sciezka == null) return r; if (!plikiZ.TryGetValue(x.Id, out r)) plikiZ[x.Id] = r = new Rzecz { Id = x.Id, Nazwa = System.IO.Path.GetFileName(x.Sciezka.TrimEnd('\\')) is string n && n != "" ? n : x.Sciezka, Otworz = x.Sciezka, Folder = x.Jak == JakZawszeE && !System.IO.Path.HasExtension(x.Sciezka) }; return r; }
        string NazwaWZestawie(WZestawie x) { var r = RzeczZestawu(x); return r == null ? Tr("Tego programu już nie ma") : Krotka(r.Nazwa).Split('\n')[0]; }

        List<WZestawie> szkicZ; List<string> obceZ; ZestawProgramow zmienianyZ;
        void NowyZestaw() { if (U.Zestawy.Count >= NajZestawow) { Powiedz(Tr("Zestawów jest już 11. Najpierw usuń któryś")); return; } zmienianyZ = null; szkicZ = CoOtwarte(out obceZ); Wejdz(new Widok { T = Typ.Zestaw, Tytul = Tr("Nowy zestaw") }, null); }
        void EdytujZestaw(ZestawProgramow z) { zmienianyZ = z; szkicZ = null; Wejdz(new Widok { T = Typ.Zestaw, Tytul = z.Nazwa }, null); }
        void Zapelnij(ZestawProgramow z, List<WZestawie> l) { foreach (var x in z.Programy.Where(x => x.Sciezka != null && !l.Any(q => q.Id == x.Id)).ToList()) l.Add(x); z.Programy = l; z.Na = l.Any(x => x.Pulpit == Pulpit.Teraz) ? Pulpit.Teraz : l[0].Pulpit; z.Drugi = !ObaTeraz ? -1 : z.Na == obaL ? obaP : z.Na == obaP ? obaL : -1; Zapisz(); Dzwiek.Graj("odlozenie"); }
        void ZachowajZestaw() { if (szkicZ.Count == 0) { Powiedz(Tr("Najpierw dodaj choć jedną rzecz")); return; } Wpisz(Tr("Nazwa zestawu"), U.Zestawy.Any(z => z.Nazwa == Tr("Muzyka")) ? U.Zestawy.Any(z => z.Nazwa == Tr("Praca")) ? Tr("Zestaw ") + (U.Zestawy.Count + 1) : Tr("Praca") : Tr("Muzyka"), n => { var z = new ZestawProgramow { Nazwa = n }; Zapelnij(z, szkicZ); U.Zestawy.Add(z); Zapisz(); Wstecz(); Zrobione(Tr("Zestaw zapamiętany: ") + n); }); }
        void ZapamietajOdNowa(ZestawProgramow z) { var l = CoOtwarte(out _); if (l.Count == 0) { Powiedz(Tr("Najpierw otwórz programy i ustaw je tak, jak lubisz. Potem wróć tutaj")); return; } Pytanie(Tr("Zamiast tego, co jest w zestawie, zapamiętać to, co masz teraz otwarte?") + "\n\n" + string.Join(", ", l.Take(6).Select(NazwaWZestawie)) + (l.Count > 6 ? " +" + (l.Count - 6) : ""), Tr("Zapamiętaj"), () => { Zapelnij(z, l); Rysuj(null, false); Zrobione(Tr("Zestaw zapamiętany: ") + z.Nazwa); }, false, 560, 0.036); }
        void WyjmijZZestawu(WZestawie x) { var l = szkicZ ?? zmienianyZ.Programy; if (szkicZ == null && l.Count == 1) { Powiedz(Tr("W zestawie musi zostać choć jedna rzecz")); return; } l.Remove(x); if (szkicZ == null) Zapisz(); Dzwiek.Graj("powrot"); Rysuj(null, false); }

        // ---------- dodawanie (właściciel 2026-12-30: „brakuje dodaj do zestawu”) ----------
        // w zestawie wybiera się z listy wszystkich programów, a z menu programu dodaje się jego samego. Otwarty dostaje miejsce, na którym stoi, zamknięty otworzy się tak jak zwykle
        const string DoZestawu = "zestaw:"; List<WZestawie> TrescZestawu => szkicZ ?? zmienianyZ?.Programy ?? new List<WZestawie>();
        WZestawie WpisDoZestawu(Rzecz r, int pulpit) => !r.Program ? new WZestawie { Id = r.Id, Pulpit = pulpit, Jak = JakZawszeE, Sciezka = r.Otworz } : (Dziala(r) ? CoOtwarte(out _).FirstOrDefault(x => x.Id == r.Id) : null) ?? new WZestawie { Id = r.Id, Pulpit = pulpit, Jak = r.Cel != "" && U.WOknie.Contains(r.Cel.ToLowerInvariant()) ? WOknieE : CalyE };
        void DoZestawuTego(Rzecz r) { var l = TrescZestawu; if (l.Any(x => x.Id == r.Id)) return; l.Add(WpisDoZestawu(r, zmienianyZ?.Na ?? Pulpit.Teraz)); if (szkicZ == null) Zapisz(); Dzwiek.Graj("odlozenie"); Powiedz(Krotka(r.Nazwa).Split('\n')[0] + ": " + Tr("jest w zestawie")); }
        List<ZestawProgramow> BezTego(Rzecz r) => U.Zestawy.Where(z => !z.Programy.Any(x => x.Id == r.Id)).ToList();
        bool MoznaDoZestawu(Rzecz r) => r.Otworz != "" && w.Wybor == null && !r.Id.StartsWith("sys:", StringComparison.Ordinal) && BezTego(r).Count > 0;
        void DodajDoZestawu(Rzecz r)
        {
            void Do(ZestawProgramow z) { z.Programy.Add(WpisDoZestawu(r, z.Na)); Zapisz(); Dzwiek.Graj("odlozenie"); Zrobione(Tr("Dodane do zestawu: ") + z.Nazwa); } var l = BezTego(r); if (l.Count == 1) Do(l[0]); else if (l.Count > 1) Krag(Srodek(), Tr("Do którego zestawu?"), l.Select(z => (z.Nazwa, (Action)(() => Do(z)))).ToList());
        }

        // ---------- rysowanie ----------
        void RysujZestawy(double W, double H)
        {
            srSrodka = 0; naSrodkuK = null; var c = new Point(W / 2, H / 2); if (w.T == Typ.Zestaw && szkicZ == null && !U.Zestawy.Contains(zmienianyZ)) w = new Widok { T = Typ.Zestawy, Tytul = Tr("Zestawy") }; if (w.T == Typ.Zestaw) RysujZestaw(c, Math.Min(W, H) * 0.9); else if (otwieranyZ != null) RysujOtwieranie(c, W, H); else ListaZestawow(W, H);
        }
        // kółko z ikoną programu; dzwiek i wejście jak przy innych kulach
        Kolo KulaProgramu(Rzecz r, string nazwa, double d, Point p) { var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { R = r }; k.Sama(r?.Ikona ?? (r == null ? Kolo.Rysunek("p-pytanie") : null), nazwa, d * 0.56); k.Postaw(pole, p); if (r != null) ChceIkone(r); return k; }
        void ListaZestawow(double W, double H)
        {
            int n = U.Zestawy.Count + 1, kol = 1; double R = 0; for (int k = 1; k <= n; k++) { int rz = (n + k - 1) / k; double r = Math.Min(Math.Min(W / k / 3.6, (H / rz - 58) / 2.85), Math.Min(W, H) * 0.17); if (r > R + 0.5) { R = r; kol = k; } }
            R = Math.Max(34, R); int rzedow = (n + kol - 1) / kol; double pismo = Math.Max(12, Math.Min(16, R * 0.13)), gr = GrubLuku(pismo);
            for (int i = 0; i < n; i++)
            {
                int rz = i / kol, wR = Math.Min(kol, n - rz * kol); var p = new Point(W / 2 + (i % kol - (wR - 1) / 2.0) * W / Math.Max(kol, 1), H * (rz + 0.5) / rzedow + (R * 0.66 - 2 * gr) / 2); Orbita(p, R * 1.42, R * 1.42); { var o = new Ellipse { Width = R * 2.84, Height = R * 2.84, Stroke = Kolo.Orbita2, StrokeThickness = 1.5, IsHitTestVisible = false }; Canvas.SetLeft(o, p.X - R * 1.42); Canvas.SetTop(o, p.Y - R * 1.42); pole.Children.Add(o); }
                var k = new Kolo(2 * R, Kolo.TloMiejsce, Kolo.Linia) { Klucz = "x:zestaw" + i }; if (i == n - 1) { k.Tresc(Kolo.Rysunek("o-dodaj"), Tr("Nowy zestaw"), R * 0.8, Math.Max(12.5, R * 0.18), R * 1.7, 1); k.ToolTip = Listwa.Dymek(Tr("Zapamiętuje to, co masz teraz otwarte")); k.Click += (s, e) => NowyZestaw(); k.Postaw(pole, p); poczatek = k; continue; }
                var z = U.Zestawy[i]; k.Tresc(Kolo.Rysunek(Rysunki.DlaNazwy(z.Nazwa) ?? "programy"), z.Nazwa, R * 0.86, Math.Max(12.5, R * 0.2), R * 1.7, 1); k.Dopisz(z.Programy.Any(x => x.Sciezka != null) ? Tr("Rzeczy: ") + z.Programy.Count : IleProgramow(z.Programy.Count)); k.ToolTip = Listwa.Dymek(Tr("Otwiera: ") + string.Join(", ", z.Programy.Select(NazwaWZestawie))); k.Click += (s, e) => OtworzZestaw(z); k.MouseRightButtonUp += (s, e) => { e.Handled = true; EdytujZestaw(z); }; k.Postaw(pole, p);
                int ile = Math.Min(5, z.Programy.Count); double krok = 46 * Math.PI / 180; for (int j = 0; j < ile; j++) { double a = -Math.PI / 2 + (j - (ile - 1) / 2.0) * krok; var q = new Point(p.X + R * 1.42 * Math.Cos(a), p.Y + R * 1.42 * Math.Sin(a)); if (j == 4 && z.Programy.Count > 5) { var wi = new Kolo(R * 0.5, Kolo.TloMenu, Kolo.Linia); wi.Sam("+" + (z.Programy.Count - 4), Math.Max(11, R * 0.16)); wi.Click += (s, e) => EdytujZestaw(z); wi.Postaw(pole, q); break; } var x = z.Programy[j]; var m = KulaProgramu(RzeczZestawu(x), NazwaWZestawie(x), R * 0.5, q); m.ToolTip = Listwa.Dymek(NazwaWZestawie(x) + "\n" + OpisMiejsca(x)); m.Click += (s, e) => EdytujZestaw(z); }
                Luki(1, pole, p, R + gr + 6, gr, pismo, new List<Czynnosc> { new Czynnosc { T = Tr("Otwórz"), A = () => OtworzZestaw(z), Mieta = true }, new Czynnosc { T = Tr("Zmień"), A = () => EdytujZestaw(z), Znak = "M4,20 L5,15.5 L16,4.5 L19.5,8 L8.5,19 Z" } }, _ => NajKat);
            }
        }
        // co jest w zestawie i gdzie stanie; ta sama kula przy nowym i przy zmienianym
        void RysujZestaw(Point c, double d)
        {
            var l = szkicZ ?? zmienianyZ.Programy; Tlo(0, 0, c, d); double pt = Math.Max(14, Math.Min(26, d * 0.036)), pm = Math.Max(12, Math.Min(16, d * 0.022)), gr = GrubLuku(pm), y = c.Y - d * 0.385;
            void Nap(string t, double p, Brush b, FontWeight g, double szer) { var q = Kolo.T(t, p, g, b); q.IsHitTestVisible = false; var v = new Przewijany(q, szer, p * 2.8); v.Measure(new Size(szer, double.PositiveInfinity)); Canvas.SetLeft(v, c.X - v.DesiredSize.Width / 2); Canvas.SetTop(v, y); pole.Children.Add(v); y += v.DesiredSize.Height; }
            Nap(szkicZ != null ? Tr(l.Count == 0 ? "Nowy zestaw" : "Zapamiętać to, co masz teraz otwarte?") : zmienianyZ.Nazwa, pt, Kolo.Napis, FontWeights.Bold, d * 0.54); y += 3; Nap(Tr(l.Count == 0 ? "Dodaj to, co ma się razem otwierać: programy, pliki albo foldery" : "Wszystko stanie dokładnie tak samo"), pm, Kolo.Szary, FontWeights.Normal, d * 0.7); y += pm * 0.8;
            double wys = Math.Max(40, Math.Min(74, d * 0.088)); int miesci = Math.Max(1, (int)((c.Y + d * 0.24 - y) / wys)); if (w.Obrot >= l.Count) w.Obrot = 0; var tu = l.OrderBy(x => x.Pulpit).Skip(w.Obrot).Take(miesci).ToList(); double lewy = c.X - d * 0.3, prawy = c.X + d * 0.3;
            foreach (var x in tu)
            {
                var r = RzeczZestawu(x); double sr = wys * 0.8; KulaProgramu(r, NazwaWZestawie(x), sr, new Point(lewy + sr / 2, y + wys / 2)).IsHitTestVisible = false; double szer = d * 0.6 - sr * 1.75 - 26; var sp = new StackPanel { IsHitTestVisible = false }; sp.Children.Add(new Przewijany(Kolo.T(NazwaWZestawie(x), pm * 1.18), szer) { HorizontalAlignment = HorizontalAlignment.Left }); sp.Children.Add(new Przewijany(Kolo.T(OpisMiejsca(x), pm * 0.92, FontWeights.Normal, Kolo.Szary), szer) { HorizontalAlignment = HorizontalAlignment.Left }); sp.Measure(new Size(szer, double.PositiveInfinity)); Canvas.SetLeft(sp, lewy + sr + 14); Canvas.SetTop(sp, y + (wys - sp.DesiredSize.Height) / 2); pole.Children.Add(sp);
                var u = new Kolo(Math.Max(30, sr * 0.62), Kolo.TloProgram, Kolo.Linia); u.Sama(PanelWindows.Obraz("M7,7 L17,17 M17,7 L7,17", Czer), Tr("Wyjmij z zestawu: ") + NazwaWZestawie(x), u.D * 0.5); u.ToolTip = Listwa.Dymek(Tr("Wyjmij z zestawu. Sam program zostaje")); u.Click += (s, e) => WyjmijZZestawu(x); u.Postaw(pole, new Point(prawy - u.D / 2, y + wys / 2)); y += wys;
            }
            if (szkicZ != null && obceZ.Count > 0) { y += 4; Nap(Tr("Tego nie da się zapamiętać: ") + string.Join(", ", obceZ), pm * 0.92, Kolo.Szary, FontWeights.Normal, d * 0.56); }
            var g = new List<Czynnosc>(); void P(string t, Action a, bool m) => g.Add(new Czynnosc { T = t, A = a, Mieta = m }); if (tu.Count < l.Count) P(Tr("Pokaż więcej"), () => { w.Obrot = w.Obrot + miesci >= l.Count ? 0 : w.Obrot + miesci; Rysuj(null, false); }, false);
            if (szkicZ != null) { P(Tr("Wstecz"), Wstecz, false); P(Tr("Dodaj"), () => DodajDo(DoZestawu), false); P(Tr("Zapamiętaj zestaw"), ZachowajZestaw, true); }
            else { var z = zmienianyZ; P(Tr("Usuń zestaw"), () => Pytanie(Tr("Usunąć zestaw ") + z.Nazwa + Tr("? Programy zostają."), Tr("Usuń zestaw"), () => { U.Zestawy.Remove(z); Zapisz(); Wstecz(); }), false); P(Tr("Zmień nazwę"), () => Wpisz(Tr("Nazwa zestawu"), z.Nazwa, n => { z.Nazwa = w.Tytul = n; Zapisz(); Rysuj(null, false); }), false); P(Tr("Zapamiętaj od nowa"), () => ZapamietajOdNowa(z), false); P(Tr("Dodaj"), () => DodajDo(DoZestawu), false); P(Tr("Gotowe"), Wstecz, true); }
            var lu = Luki(pole, c, d * 0.48 - gr - 4, gr, pm, g, (d * 0.3, y - c.Y)) ?? Luki(3, pole, c, d * 0.48 - gr - 4, gr, 12, g, _ => NajKat); if (lu?.Count > 0) poczatek = lu[lu.Count - 1];
        }
        void RysujOtwieranie(Point c, double W, double H)
        {
            var z = otwieranyZ; int gotowe = stanyZ.Count(s => s.Stan >= GotowyZ), n = stanyZ.Count; double R = Math.Min(W, H) * 0.2, sr = Math.Min(R * 0.42, 62), rx = Math.Min(W / 2 - sr - 30, R * 2.5), ry = Math.Min(H / 2 - sr - 46, R * 1.78); Tlo(rx, ry, c, 2 * R);
            void Pier(Brush b, double ile) { double g = Math.Max(5, R * 0.045), D = 2 * R + 6 * g, ob = Math.PI * (D - g) / g; var e = new Ellipse { Width = D, Height = D, Stroke = b, StrokeThickness = g, IsHitTestVisible = false, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-90) }; if (ile < 1) { e.StrokeDashArray = new DoubleCollection { ob * ile, ob * 2 }; } Canvas.SetLeft(e, c.X - D / 2); Canvas.SetTop(e, c.Y - D / 2); pole.Children.Add(e); }
            Pier(Kolo.Tor, 1); if (gotowe > 0) Pier(Kolo.Mieta, (double)gotowe / n); var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 1.7 * R }; sp.Children.Add(new Image { Source = Kolo.Rysunek(Rysunki.DlaNazwy(z.Nazwa) ?? "programy"), Height = R * 0.7 }); sp.Children.Add(new Przewijany(Kolo.T(z.Nazwa, Math.Max(16, R * 0.17)), 1.6 * R)); sp.Children.Add(Kolo.T(Tr("Otwieram: ") + gotowe + Tr(" z ") + n, Math.Max(12.5, R * 0.1), FontWeights.Normal, Kolo.Mieta)); double pi = Math.Max(12.5, Math.Min(16, R * 0.09)); ZLukami(pole, c, sp, 2 * R, pi, new List<Czynnosc> { new Czynnosc { T = Tr("Zatrzymaj"), A = ZatrzymajZestaw } }); tarczaSrodka.Child = sp;
            // programy na orbicie, od lewej przez górę i dół; przy wielu kule maleją
            sr = Math.Min(sr, n < 3 ? sr : Math.PI * (rx + ry) / n * 0.36); sr = Math.Max(16, Math.Min(sr, Enumerable.Range(0, n).Min(i => { double a = Math.PI + 2 * Math.PI * i / n, x = rx * Math.Cos(a), y = ry * Math.Sin(a); return Math.Sqrt(x * x + y * y); }) - R * 1.16)); for (int i = 0; i < n; i++) { var s = stanyZ[i]; double a = Math.PI + 2 * Math.PI * i / n; var p = new Point(c.X + rx * Math.Cos(a), c.Y + ry * Math.Sin(a)); var k = KulaProgramu(s.R, NazwaWZestawie(s.Z), 2 * sr, p); k.IsHitTestVisible = false; if (s.Stan == CzekaZ) k.Opacity = 0.5; k.BorderBrush = s.Stan == GotowyZ ? Kolo.Mieta : s.Stan == NieudanyZ ? Kolo.B(Czer) : Kolo.Linia; var o = new StackPanel { IsHitTestVisible = false, Width = 170 }; o.Children.Add(new Przewijany(Kolo.T(NazwaWZestawie(s.Z), 15), 170)); o.Children.Add(Kolo.T(Tr(s.Stan == GotowyZ ? "gotowe" : s.Stan == NieudanyZ ? "nie otwarty" : s.Stan == CzekaZ ? "za chwilę" : "otwiera się"), 13, FontWeights.Normal, s.Stan == GotowyZ ? Kolo.Mieta : s.Stan == NieudanyZ ? Kolo.B(Czer) : Kolo.Szary)); Canvas.SetLeft(o, p.X - 85); Canvas.SetTop(o, p.Y + sr + 3); pole.Children.Add(o); }
        }

        // ---------- otwieranie ----------
        const int CzekaZ = 0, OtwieraZ = 1, GotowyZ = 2, NieudanyZ = 3; internal static int NajdluzejZ = 60000;
        sealed class StanZ { internal WZestawie Z; internal Rzecz R; internal int Stan, Od, Widac; internal IntPtr H; internal string Tytul;   // Tytul - po czym poznać okno pliku albo folderu
             internal HashSet<IntPtr> Byly; }
        ZestawProgramow otwieranyZ; List<StanZ> stanyZ; DispatcherTimer zegarZ; int jedenPoZ;
        void OtworzZestaw(ZestawProgramow z)
        {
            if (otwieranyZ != null) { Powiedz(Tr("Najpierw skończę otwierać: ") + otwieranyZ.Nazwa); return; } if (czyta) { Powiedz(Tr("Sprawdzam, co masz na komputerze…")); return; } if (ObaTeraz) PrzejdzNaPulpit(Pulpit.Teraz); celPulpit = -1; SprawdzDziala(); int naj = Math.Min(Pulpity.Najwiecej, z.Programy.Max(x => x.Pulpit) + 1); while (Pulpit.Ile < naj) KolejnyPulpit();
            var okna = Win.Dzialajace().SelectMany(x => x.Value.Select(h => (h, prog: x.Key))).ToList(); var kolej = Win.Otwarte(); otwieranyZ = z; stanyZ = z.Programy.OrderBy(x => x.Pulpit).Select(x => new StanZ { Z = x, R = RzeczZestawu(x) }).ToList(); foreach (var s in stanyZ) if (s.R?.Program == false) s.Tytul = s.R.Folder ? s.R.Nazwa : System.IO.Path.GetFileNameWithoutExtension(s.R.Nazwa);
            foreach (var s in stanyZ) { if (s.R == null) { s.Stan = NieudanyZ; continue; } var jego = okna.Where(o => JegoZ(s, o.h, o.prog) && !stanyZ.Any(q => q.H == o.h)).Select(o => o.h).OrderBy(h => { int i = kolej.IndexOf(h); return i < 0 ? int.MaxValue : i; }).ToList(); if (jego.Count == 0) continue; schowane.Remove(jego[0]); Widzi(s, jego[0]); }
            Dzwiek.Graj("program"); FilmUstap(); if (zegarZ == null) { zegarZ = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; zegarZ.Tick += Dziennik.Pewnie(PilnujZestawu); } zegarZ.Start(); if (w.T == Typ.Zestawy) Rysuj(null, false); PilnujZestawu();
        }
        bool JegoZ(StanZ s, IntPtr h, string prog) => s.Tytul == null ? JegoOkno(s.R, h, prog) : s.Tytul.Length > 1 && Win.Tytul(h).IndexOf(s.Tytul, StringComparison.CurrentCultureIgnoreCase) >= 0;
        void Widzi(StanZ s, IntPtr h) { s.H = h; s.Stan = OtwieraZ; s.Widac = Environment.TickCount; PostawWZestawie(s, false); }
        void PilnujZestawu()
        {
            if (zamyka || otwieranyZ == null) { zegarZ.Stop(); return; } int teraz = Environment.TickCount; string Spis() => string.Join("", stanyZ.Select(s => s.Stan)); var bylo = Spis();
            foreach (var s in stanyZ.Where(s => (s.Stan == OtwieraZ || s.Stan == GotowyZ) && s.H != IntPtr.Zero && !Win.Istnieje(s.H))) { s.H = IntPtr.Zero; s.Stan = OtwieraZ; if (s.Byly == null) { s.Byly = new HashSet<IntPtr>(); s.Od = teraz; } }   // było to tylko okno startowe; właściwe przyjdzie po nim
            // następny rusza, gdy poprzedni stoi albo po chwili, żeby programy nie dusiły się nawzajem
            if (!stanyZ.Any(s => s.Stan == OtwieraZ) || unchecked(teraz - jedenPoZ) > 2500) { var n = stanyZ.FirstOrDefault(s => s.Stan == CzekaZ); if (n != null) { jedenPoZ = n.Od = teraz; n.Stan = OtwieraZ; n.Byly = new HashSet<IntPtr>(Win.Dzialajace().SelectMany(x => x.Value)); UstapProgramowi(); Win.PozwolNaWierzch(); Win.Uruchom(n.R.Otworz, false, p => Dispatcher.BeginInvoke(new Action(() => { if (p != null && n.H == IntPtr.Zero) n.Stan = NieudanyZ; }))); } }
            // plik mógł otworzyć się w programie, który już działał, i okna nie da się poznać: po 8 sekundach uznajemy go za otwarty
            if (stanyZ.Any(s => s.Stan == OtwieraZ && s.H == IntPtr.Zero)) { var l = Win.Dzialajace(); foreach (var s in stanyZ.Where(s => s.Stan == OtwieraZ && s.H == IntPtr.Zero)) { var h = l.SelectMany(x => x.Value.Where(q => !s.Byly.Contains(q) && !stanyZ.Any(i => i.H == q) && JegoZ(s, q, x.Key))).FirstOrDefault(); if (h != IntPtr.Zero) Widzi(s, h); else if (s.Tytul != null && unchecked(teraz - s.Od) > 8000) s.Stan = GotowyZ; else if (unchecked(teraz - s.Od) > NajdluzejZ) s.Stan = NieudanyZ; } }
            foreach (var s in stanyZ.Where(s => s.Stan == OtwieraZ && s.H != IntPtr.Zero && unchecked(teraz - s.Widac) > 1500)) { PostawWZestawie(s, true); s.Stan = GotowyZ; }   // program sam się jeszcze ustawia, więc drugi raz po chwili
            bool zmiana1 = Spis() != bylo; if (zmiana1 && w.T == Typ.Zestawy && WidacKosmos && nakladka.Visibility != Visibility.Visible) Rysuj(null, false); if (!WidacKosmos && meldunek?.Klucz != KluczZest && !meldunki.Any(m => m.k == KluczZest)) Melduj(Meldunki.Nowe, Tr("Otwieram zestaw"), otwieranyZ.Nazwa, Tr("Zatrzymaj"), ZatrzymajZestaw, klucz: KluczZest); if (zmiana1) PostepZestawu();
            if (stanyZ.All(s => s.Stan >= GotowyZ)) SkonczZestaw();
        }
        void PostepZestawu() { if (meldunek?.Klucz == KluczZest && otwieranyZ != null) { int g = stanyZ.Count(s => s.Stan >= GotowyZ); meldunek.Postep((double)g / stanyZ.Count, otwieranyZ.Nazwa + "  " + g + Tr(" z ") + stanyZ.Count); } }
        void PostawWZestawie(StanZ s, bool gotowy)
        {
            var x = s.Z; if (x.Pulpit < Pulpit.Ile) Pulpit.Przenies(s.H, x.Pulpit); if (x.Ekran > 0 && x.Ekran < monitory.Count && DwaEkrany && EkranOkna(s.H) == null && gotowy) NaEkran(s.H, przestrzen, monitory[x.Ekran]);
            if (x.Jak == JakZawszeE) { if (Win.Zwiniete(s.H)) Win.Pokaz(s.H); return; } if (x.Jak == ZwinietyE) { if (gotowy && !Win.Zwiniete(s.H)) Win.Zwin(s.H); return; } var p = PrzO(s.H); if (p == null || p.Zwykle(s.H)) { if (x.Miejsce != null && x.Jak == ZwykleE) Przestrzen.PostawNaMonitorze(s.H, x.Miejsce); else if (Win.Zwiniete(s.H)) Win.Pokaz(s.H); return; } if (x.Jak != ZwykleE) p.UstawWPolu(s.H, x.Jak == WOknieE ? x.Miejsce : null, x.Jak == WOknieE);
        }
        void SkonczZestaw()
        {
            var z = otwieranyZ; var l = stanyZ; otwieranyZ = null; zegarZ.Stop(); BezMeldunku(KluczZest); ProgramJest(); StanZ Ten(params int[] jak) => l.FirstOrDefault(s => s.Stan == GotowyZ && s.H != IntPtr.Zero && jak.Contains(s.Z.Jak)); var a = Ten(PierwszyE, PierwszyPionE); var b = Ten(DrugiE, DrugiPionE); if (przestrzen != null && przestrzen.ParaTeraz.a != IntPtr.Zero) przestrzen.Sam();
            if (a != null && b != null && przestrzen != null) { IdzDo(a.H); przestrzen.CzekajNaDrugi(a.H, a.Z.Jak == PierwszyPionE); IdzDo(b.H); }
            var tu = z.Programy.Select(x => l.FirstOrDefault(s => s.Z == x)).Where(s => s?.Stan == GotowyZ && s.H != IntPtr.Zero && s.Z.Jak != ZwinietyE && s.Z.Ekran == 0).ToList(); var gl = tu.FirstOrDefault(s => s.Z.Pulpit == z.Na) ?? tu.FirstOrDefault(); if (gl != null) IdzDo(gl.H); else if (z.Na < Pulpit.Ile) Pulpit.Przejdz(z.Na);
            if (z.Drugi >= 0 && z.Drugi < Pulpit.Ile && z.Drugi != z.Na && gl != null) { Pulpit.Przejdz(z.Drugi); Pulpit.Przejdz(z.Na); ObaPulpity(); } if (w.T == Typ.Zestawy) Rysuj(null, false); dolny.Odswiez();
            foreach (var s in l.Where(s => s.Stan == GotowyZ && s.Z.Jak == ZwinietyE && s.H != IntPtr.Zero)) { var h = s.H; Potem(700, () => { if (!zamyka && !Win.Zwiniete(h) && przestrzen?.Biezacy != h) Win.Zwin(h); }); }   // program, który przed chwilą był na wierzchu, Windows potrafi jeszcze podnieść
            var zle = l.Where(s => s.Stan == NieudanyZ).Select(s => NazwaWZestawie(s.Z)).ToList(); if (zle.Count > 0) Melduj(Meldunki.Blad, Tr("Nie wszystko otwarte"), string.Join(", ", zle)); else Melduj(Meldunki.Gotowe, Tr("Wszystko na swoim miejscu"), z.Nazwa);
        }
        void ZatrzymajZestaw() { if (otwieranyZ == null) return; otwieranyZ = null; zegarZ.Stop(); BezMeldunku(KluczZest); ProgramJest(); if (w.T == Typ.Zestawy) Rysuj(null, false); Powiedz(Tr("Zatrzymane. To, co już otwarte, działa dalej")); }
    }
}
