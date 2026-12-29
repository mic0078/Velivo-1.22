using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🛰 zminimalizowane programy na głównym ekranie (właściciel 2026-12-23, trzy do wyboru w Ustawieniach): satelity z podglądem między środkiem a planetami,
    // jedna stacja kosmiczna, która je rozwija, albo małe ikony na dużej orbicie między planetami. Miejsca liczone tak, żeby nic się nie stykało; co się nie mieści, jest pod „+3”
    sealed partial class Okno
    {
        internal const int Satelity = 0, Stacja = 1, MiedzyPlanetami = 2; internal static readonly string[] Zwijanie = { "Satelity", "Stacja kosmiczna", "Między planetami" };
        const string ZnakZ = "z:"; string zwiniete = ""; Border podpisZ; Tarcza tarczaZ; Kolo stacja; readonly List<Kolo> rozwiniete = new List<Kolo>(); DispatcherTimer rozwijaZ;
        // Windows nie daje obrazu okna, które jest już zwinięte, więc pamiętamy ostatni sprzed zwinięcia; zamknięte programy znikają z pamięci
        readonly Dictionary<IntPtr, ImageSource> pamiecOkien = new Dictionary<IntPtr, ImageSource>(); bool lapieOkna; DispatcherTimer zdjeciaOkien;

        internal List<(IntPtr h, string prog)> Zwiniete() { var l = OtwarteStrony(StronaKosmosu); UaktualnijZywe(); return l.Where(x => !WRogu(x.h) && (naZywo.Contains(x.h) || x.h == zwijany || Win.Zwiniete(x.h))).OrderBy(x => naZywo.Contains(x.h) ? 0 : 1).ToList(); }   // filmy pierwsze: dostają najlepsze, większe miejsca
        string SpisZ(List<(IntPtr h, string prog)> l) => string.Join("|", l.Select(x => x.h + (naZywo.Contains(x.h) ? "*" : "")));

        // program, który krąży teraz na orbicie, nie powtarza się na dolnym pasku (właściciel 2026-12-23). Na planetach i pod programem orbity nie widać, więc tam pasek go pokazuje; ulubione na pasku zostają zawsze
        HashSet<IntPtr> orbita = new HashSet<IntPtr>(); internal bool NaOrbicie(IntPtr h) => orbita.Contains(h);
        void PasekBezOrbity()
        {
            var n = new HashSet<IntPtr>(w.T != Typ.Srodek ? new IntPtr[0] : stacja != null ? Zwiniete().Select(x => x.h) : pole.Children.OfType<Kolo>().Where(k => k.H != IntPtr.Zero && k.Klucz?.StartsWith(ZnakZ, StringComparison.Ordinal) == true).Select(k => k.H)); if (w.T == Typ.Srodek) n.UnionWith(maleOkna.Values.Select(m => m.H)); if (n.SetEquals(orbita)) return; orbita = n; dolny.Odswiez();
        }

        // ---------- ostatni obraz programu ----------
        void PamietajOkna(bool program)
        {
            if (zdjeciaOkien == null) { zdjeciaOkien = new DispatcherTimer(); zdjeciaOkien.Tick += Dziennik.Pewnie(() => { zdjeciaOkien.Interval = TimeSpan.FromSeconds(20); ZlapOkna(); }); }
            zdjeciaOkien.Stop(); if (!program) return; zdjeciaOkien.Interval = TimeSpan.FromSeconds(1.5); zdjeciaOkien.Start();   // chwilę po wejściu do programu, potem rzadko
        }
        void ZlapOkna()
        {
            if (lapieOkna) return; var b = przestrzen?.Biezacy ?? IntPtr.Zero; var l = Win.Dzialajace().SelectMany(x => x.Value).ToList(); foreach (var h in pamiecOkien.Keys.Where(h => !l.Contains(h)).ToList()) pamiecOkien.Remove(h);
            var co = (b != IntPtr.Zero ? przestrzen.Widoczne.DefaultIfEmpty(b) : l).Where(h => !Win.Zwiniete(h)).ToList(); if (co.Count == 0) return; lapieOkna = true;
            ThreadPool.QueueUserWorkItem(_ => { try { foreach (var h in co) { var p = Podglad.Zlap(h, 220); if (p != null) { var o = Podglad.Obraz(p, 220); Dispatcher.BeginInvoke(new Action(() => pamiecOkien[h] = o)); } } } catch (Exception ex) { Dziennik.Blad(ex, "obraz okna"); } finally { lapieOkna = false; } });
        }

        // ---------- rysowanie ----------
        // po narysowaniu głównego ekranu i co chwilę, gdy jest na wierzchu; bez zmian nic nie robi
        IntPtr zwijany;   // zwijany w tej chwili: miejsce na orbicie dostaje od razu, a nie dopiero, gdy Windows zwinie okno i sprawdzimy, czy gra w nim film
        HashSet<IntPtr> policzone = new HashSet<IntPtr>();   // zwinięte programy, dla których szukaliśmy już miejsca na orbicie
        void PokazZwiniete(bool odNowa)
        {
            if (w.T != Typ.Srodek || tarczaZ == null) { OdswiezZywe(); return; } var l = Zwiniete(); policzone = new HashSet<IntPtr>(l.Select(x => x.h)); var n = SpisZ(l) + "#" + U.Zminimalizowane; if (!odNowa && n == zwiniete) return; bool nowe = n != zwiniete; zwiniete = n;
            SchowajPrzyOknie(null); SchowajRozwiniete(); PodpisZ(null); foreach (var k in pole.Children.OfType<Kolo>().Where(k => k.Klucz?.StartsWith(ZnakZ, StringComparison.Ordinal) == true).ToList()) { pole.Children.Remove(k); gdzie.Remove(k.Klucz); } stacja = null; if (l.Count == 0) { OdswiezZywe(); return; }
            if (U.Zminimalizowane == Stacja) { var m = Wolne(1, 124, 76, out double ds); if (m.Count > 0) PostawStacje(m[0], ds, l); OdswiezZywe(); return; }
            bool ikony = U.Zminimalizowane == MiedzyPlanetami; double d = 0; int filmy = 0; var zajete = new List<(Point p, double r)>();
            if (!ikony && naZywo.Count > 0) { filmy = l.Count(x => naZywo.Contains(x.h)); var pf = Wolne(filmy, 148, 84, out double df); for (int i = 0; i < pf.Count && i < filmy; i++) { var k = Satelita(l[i], df, false); k.Postaw(pole, pf[i]); zajete.Add((pf[i], df / 2)); if (nowe && k.H != lotH) k.Wplyn(srodekTarczy, false, 0); } l = l.Skip(Math.Min(filmy, pf.Count)).ToList(); }
            var p = l.Count == 0 ? new List<Point>() : Wolne2(l.Count); if (p.Count == 0) { OdswiezZywe(); return; }   // bardzo wąskie okno: zostają na pasku i w „Otwarte”
            List<Point> Wolne2(int ile) => ikony ? Przerwy(ile, out d) : Wolne(ile, 100, 54, out d, zajete);
            for (int i = 0; i < p.Count; i++)
            {
                if (i == p.Count - 1 && l.Count > p.Count) { var r = new Kolo(d, Kolo.TloMenu, Kolo.Linia) { Klucz = ZnakZ + "+", ToolTip = Listwa.Dymek(Tr("Pozostałe zminimalizowane")) }; r.Sam("+" + (l.Count - i), Math.Max(13, d * 0.26)); r.Click += (s, e) => Otwarte(); r.Postaw(pole, p[i]); break; }
                var k = Satelita(l[i], d, ikony); k.Postaw(pole, p[i]); if (nowe && k.H != lotH) k.Wplyn(srodekTarczy, false, i * 30);
            }
            OdswiezZywe();
        }
        Kolo Satelita((IntPtr h, string prog) x, double d, bool ikona)
        {
            var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia, 1.5) { Klucz = ZnakZ + x.h, H = x.h }; var g = new Grid { Width = d, Height = d }; pamiecOkien.TryGetValue(x.h, out var obraz); if (naZywo.Contains(x.h) && zyweObrazy.TryGetValue(x.h, out var film)) obraz = film; if (ikona) obraz = null;
            var znak = new Image { Width = d * (obraz == null ? 0.56 : 0.36), Height = d * (obraz == null ? 0.56 : 0.36), IsHitTestVisible = false }; RenderOptions.SetBitmapScalingMode(znak, BitmapScalingMode.HighQuality); znak.Source = IkonaProgramu(x.prog, i => znak.Source = i);
            if (obraz != null)
            {
                k.Podglad = new Ellipse { Margin = new Thickness(1.5), Fill = new ImageBrush(obraz) { Stretch = Stretch.UniformToFill } }; g.Children.Add(k.Podglad); foreach (var s in new[] { "KulaBrzeg", "KulaPolysk" }) { var e = new Ellipse { IsHitTestVisible = false, Opacity = s == "KulaPolysk" ? 0.55 : 1 }; Z(e, Shape.FillProperty, s); g.Children.Add(e); }
                znak.HorizontalAlignment = HorizontalAlignment.Right; znak.VerticalAlignment = VerticalAlignment.Bottom; znak.Margin = new Thickness(0, 0, -d * 0.02, -d * 0.02);
            }
            g.Children.Add(Kolo.ZSiecia(znak, ProgramWSieci(x.prog))); k.Content = g; var t = Win.Tytul(x.h); System.Windows.Automation.AutomationProperties.SetName(k, t); Podlacz(k, () => ZOrbity(k, x.h)); k.ToolTip = null;
            k.MouseEnter += (s, e) => PodpisZ(k); k.MouseLeave += (s, e) => { if (!przyOknie.Any(m => m.IsMouseOver)) PodpisZ(null); }; return k;
        }
        // nazwa pod kulą od razu po najechaniu, nad wszystkim
        void PodpisZ(Kolo k)
        {
            if (podpisZ != null) { pole.Children.Remove(podpisZ); podpisZ = null; } if (k == null || k.Parent != pole) return; var t = Kolo.T(Win.Tytul(k.H), 14);
            podpisZ = new Border { CornerRadius = new CornerRadius(15), Background = Kolo.TloDymka, BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1), Padding = new Thickness(13, 3, 13, 5), Child = new Przewijany(t, 240), IsHitTestVisible = false }; podpisZ.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double s = podpisZ.DesiredSize.Width;
            Panel.SetZIndex(podpisZ, 60); Canvas.SetLeft(podpisZ, Math.Max(4, Math.Min(pole.ActualWidth - s - 4, k.Srodek.X - s / 2))); Canvas.SetTop(podpisZ, Math.Min(pole.ActualHeight - podpisZ.DesiredSize.Height, k.Srodek.Y + k.D / 2 + 7)); pole.Children.Add(podpisZ);
        }

        // ---------- stacja ----------
        void PostawStacje(Point p, double d, List<(IntPtr h, string prog)> l)
        {
            var k = stacja = new Kolo(d, Kolo.TloMenu, Kolo.Linia) { Klucz = ZnakZ + "stacja" }; k.Tresc(Kolo.Rysunek("u-okna"), Tr("Stacja: ") + l.Count, d * 0.56, Math.Max(12, d * 0.115), d * 0.8, 1); k.ToolTip = Listwa.Dymek(Tr("Zminimalizowane programy")); k.Postaw(pole, p);
            if (rozwijaZ == null) { rozwijaZ = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; rozwijaZ.Tick += Dziennik.Pewnie(PilnujStacji); }
            k.MouseEnter += (s, e) => rozwijaZ.Start(); k.Click += (s, e) => { if (rozwiniete.Count > 0) SchowajRozwiniete(); else Rozwin(); };
        }
        // rozwija po chwili nad stacją, zwija po zjechaniu z niej i z rozwiniętych programów
        int pozaStacja;
        void PilnujStacji()
        {
            if (stacja == null || stacja.Parent != pole) { rozwijaZ.Stop(); return; } bool nad = stacja.IsMouseOver || rozwiniete.Any(k => k.IsMouseOver) || przyOknie.Any(k => k.IsMouseOver);
            if (nad) { pozaStacja = 0; if (rozwiniete.Count == 0 && stacja.IsMouseOver) Rozwin(); } else if (rozwiniete.Count == 0) rozwijaZ.Stop(); else if (++pozaStacja > 2) { SchowajRozwiniete(); rozwijaZ.Stop(); }
        }
        void Rozwin()
        {
            SchowajRozwiniete(); var l = Zwiniete(); if (l.Count == 0 || stacja == null) return; pozaStacja = 0; rozwijaZ.Start(); int n = Math.Min(l.Count, 8); double d = 88, r = Math.Max(stacja.D / 2 + d / 2 + 8, n * (d + 8) / (2 * Math.PI)); var c = stacja.Srodek;
            c = new Point(Math.Max(r + d / 2 + 4, Math.Min(pole.ActualWidth - r - d / 2 - 4, c.X)), Math.Max(r + d / 2 + 4, Math.Min(pole.ActualHeight - r - d / 2 - 4, c.Y)));
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n - Math.PI / 2; Kolo k; if (i == n - 1 && l.Count > n) { k = new Kolo(d, Kolo.TloMenu, Kolo.Linia) { Klucz = ZnakZ + "+" }; k.Sam("+" + (l.Count - i), 22); k.Click += (s, e) => Otwarte(); } else k = Satelita(l[i], d, false);
                Panel.SetZIndex(k, 45); k.Postaw(pole, new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a))); k.Wplyn(stacja.Srodek, false, i * 18); rozwiniete.Add(k);
            }
            OdswiezZywe();
        }
        void SchowajRozwiniete() { if (rozwiniete.Count == 0) return; SchowajPrzyOknie(null); PodpisZ(null); foreach (var k in rozwiniete) pole.Children.Remove(k); rozwiniete.Clear(); OdswiezZywe(); }

        // ---------- wolne miejsca ----------
        // między środkiem a planetami, po bokach: na zmianę z lewej i z prawej, od środka wysokości w górę i w dół; kule tak duże, jak się da, żeby zmieściły się wszystkie
        List<Point> Wolne(int ile, double naj, double min, out double d, List<(Point p, double r)> zajete = null)
        {
            var c = srodekTarczy; double wew = srSrodka / 2 + 14, rx = (wew + tarczaZ.Rx - tarczaZ.R) / 2, ry = tarczaZ.Ry * 0.86; List<Point> l = null; var wokol = pole.Children.OfType<Kolo>().Where(k => k.Miejsce != null || k == dziura || k.Klucz?.StartsWith(NaObwodce, StringComparison.Ordinal) == true).Select(k => (k.Srodek, r: k.D / 2)).ToList(); if (zajete != null) wokol.AddRange(zajete.Select(x => (x.p, x.r)));
            for (d = naj; ; d -= 4)
            {
                l = new List<Point>(); double r = d / 2; bool byl = true;
                while (l.Count < ile && byl)
                {
                    byl = false; foreach (var strona in new[] { Math.PI, 0.0 })
                    {
                        if (l.Count >= ile) break; for (int s = 0; s <= 45; s++) foreach (var zn in new[] { -1, 1 })
                            {
                                double a = strona + zn * s * Math.PI / 90; var p = new Point(c.X + rx * Math.Cos(a), c.Y + ry * Math.Sin(a)); if (p.X < r + 4 || p.Y < r + 4 || p.X > pole.ActualWidth - r - 4 || p.Y > pole.ActualHeight - r - 4 || (p - c).Length < wew + r) continue;
                                if (wokol.Any(k => (k.Srodek - p).Length < k.r + r + 8) || l.Any(x => (x - p).Length < 2 * r + 10)) continue; l.Add(p); byl = true; goto nastepna;
                            }
                        nastepna:;
                    }
                }
                if (l.Count >= ile || d - 4 < min) return l;
            }
        }
        // na dużej orbicie, w połowie drogi między sąsiednimi planetami
        List<Point> Przerwy(int ile, out double d)
        {
            var c = srodekTarczy; var p = tarczaZ.Punkty; var l = new List<(Point p, double d)>(); for (int i = 0; i < p.Length && p.Length > 1; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length]; double ka = Math.Atan2((a.Y - c.Y) / tarczaZ.Ry, (a.X - c.X) / tarczaZ.Rx), kb = Math.Atan2((b.Y - c.Y) / tarczaZ.Ry, (b.X - c.X) / tarczaZ.Rx); while (kb < ka) kb += 2 * Math.PI; double lo = ka, hi = kb; for (int q = 0; q < 20; q++) { double s = (lo + hi) / 2; var x = Na(s); if ((x - a).Length < (x - b).Length) lo = s; else hi = s; }
                var m = Na(lo); l.Add((m, Math.Min(64, 2 * (Math.Min((m - a).Length, (m - b).Length) - tarczaZ.R - 6))));
            }
            if (dziura?.Parent == pole) l = l.Select(x => (x.p, Math.Min(x.d, 2 * ((x.p - dziura.Srodek).Length - dziura.D / 2 - 6)))).ToList();   // satelita nie wchodzi na czarną dziurę
            Point Na(double k) => new Point(c.X + tarczaZ.Rx * Math.Cos(k), c.Y + tarczaZ.Ry * Math.Sin(k)); var ok = l.Where(x => x.d >= 34).Take(ile).ToList(); d = ok.Count == 0 ? 0 : ok.Min(x => x.d); return ok.Select(x => x.p).ToList();
        }
    }
}
