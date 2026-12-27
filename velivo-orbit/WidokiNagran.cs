using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 📚 planety Kino i Muzyka z kaflami u góry, własne biblioteki filmów i dźwięków oraz historia oglądania (makieta z czterema ekranami, właściciel 2026-12-27: „Buduj biblioteki”)
    sealed partial class Okno
    {
        internal const string ZnakBiblioteki = "M4,4 H8.5 V20 H4 Z M8.5,4 H13 V20 H8.5 Z M14,5.2 L18,4.2 L21.5,18.8 L17.5,19.8 Z", ZnakHistorii = "M4,12 A8,8 0 1 0 6.6,6.1 M3.6,4.2 L6.4,6.4 L4.2,9.2 M12,8 V12.4 L15,14.2", ZnakNuty = "M9,17.5 V6 L19,4 V15.5 M9,17.5 A2.6,2.4 0 1 1 8.99,17.4 M19,15.5 A2.6,2.4 0 1 1 18.99,15.4", ZnakFilmu = "M3.5,6 H20.5 V18 H3.5 Z M10,9.3 L14.8,12 L10,14.7 Z",
            ZnakLosowo = "M3,7 H7 L16,17 H21 M18,14 L21,17 L18,20 M3,17 H7 L9.6,14.1 M13.4,9.9 L16,7 H21 M18,4 L21,7 L18,10", ZnakGraj = "M8,5 L18,12 L8,19 Z", ZnakPlus = "M12,5 V19 M5,12 H19", ZnakKosza = "M5,7 H19 M9,7 V4 H15 V7 M7,7 L8,20 H16 L17,7";
        internal static bool DoBiblioteki(string p) { var r = JakiPlik(new Rzecz { Otworz = p }); return r == Rodzaj.Film || r == Rodzaj.Dzwiek; }
        bool PlanetaNagran => w.T == Typ.Miejsce && (w.Id == "kino" || w.Id == "muzyka") && w.Lit == null;
        bool SiatkaNagran => PlanetaNagran && WlasnyUklad() == null && pole.ActualWidth >= 700 && pole.ActualHeight >= 460;   // przy własnym układzie i w małym oknie biblioteki i historia są przyciskami w środku
        int widacNagran, wszystkichNagran; readonly List<(string p, Action a)> naNagranie = new List<(string, Action)>(); bool nagraniaPodpiete;

        static string Ile(int n, string jedna, string kilka, string wiele) => n + " " + Tr(n == 1 ? jedna : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? kilka : wiele);
        static string IleBibliotek(int n) => Ile(n, "biblioteka", "biblioteki", "bibliotek"); static string IlePozycji(int n) => Ile(n, "pozycja", "pozycje", "pozycji");
        internal static string Zegarowo(double s) { var t = TimeSpan.FromSeconds(Math.Max(0, s)); return t.TotalHours >= 1 ? (int)t.TotalHours + t.ToString(@"\:mm\:ss") : t.ToString(@"m\:ss"); }
        internal static string Slownie(double s) { if (s < 59.5) return Math.Max(1, (int)Math.Round(s)) + " s"; int m = (int)Math.Round(s / 60); return m < 60 ? m + " min" : m / 60 + " h" + (m % 60 == 0 ? "" : " " + m % 60 + " min"); }

        // ---------- wspólne ----------
        Button PrzyciskZ(string znak, string t, Action a, bool mieta, double pismo = 15, uint barwa = 0xFF5FE3C0)
        {
            var b = Przycisk("", pismo, a, mieta); var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(new Image { Source = PanelWindows.Obraz(znak, barwa), Width = pismo * 1.2, Height = pismo * 1.2, Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Center }); var n = Kolo.T(t, pismo); n.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(n);
            b.Content = p; System.Windows.Automation.AutomationProperties.SetName(b, t); return b;
        }
        static Border Ptaszek(double b) => new Border { Width = b, Height = b, CornerRadius = new CornerRadius(b / 2), Background = Kolo.Mieta, IsHitTestVisible = false, Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,5L4,9L12,0"), Stroke = Kolo.Ciemny, StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        // napis wprost na tle: poświata w barwie wyglądu, więc czyta się go i na jasnym, i na ciemnym kosmosie
        static TextBlock NaTle(TextBlock t) { t.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = Math.Max(6, t.FontSize * 0.5), ShadowDepth = 0, Opacity = 1, Color = Kolo.Jasny ? Colors.White : Colors.Black }; if (Kolo.Jasny) t.Foreground = Kolo.Napis; return t; }
        // tytuł i zdanie pod nim; zwraca, gdzie się kończą
        double Naglowek(double W, double H, string t, string pod)
        {
            double pt = Math.Max(20, Math.Min(36, H * 0.038)); NaPolu(new Przewijany(NaTle(Kolo.T(t, pt)), W - 60), W / 2, 2); double y = pt * 1.4 + 2; if (string.IsNullOrEmpty(pod)) return y; double p2 = Math.Max(13, Math.Min(17, H * 0.018)); NaPolu(new Przewijany(NaTle(Kolo.T(pod, p2, FontWeights.Normal, Kolo.Szary)), W - 60), W / 2, y); return y + p2 * 1.6;
        }
        // przyciski na dole, w razie potrzeby w dwóch rzędach; zwraca, gdzie się zaczynają
        double RzadDolny(double W, double H, IEnumerable<FrameworkElement> l, string pod = null)
        {
            var sp = new StackPanel(); StackPanel rz = null; double zaj = 0; foreach (var b in l) { b.Margin = new Thickness(5, 3, 5, 3); if (b is Button) b.Height = 42; b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); if (rz == null || zaj + b.DesiredSize.Width > W - 30) { sp.Children.Add(rz = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }); zaj = 0; } zaj += b.DesiredSize.Width; rz.Children.Add(b); }
            if (pod != null) { var t = NaTle(Kolo.T(pod, 14, FontWeights.Normal, Kolo.Szary)); t.Margin = new Thickness(0, 3, 0, 0); sp.Children.Add(t); } sp.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double y = H - sp.DesiredSize.Height - 8; NaPolu(sp, W / 2, y); return y;
        }
        // równe rzędy kul, tak dużych, jak się da; reszta pod „Pokaż więcej” i kółkiem myszy
        void Siatka<T>(List<T> l, double W, double y0, double y1, Action<T, double, Point, int> kula)
        {
            double h = Math.Max(90, y1 - y0), d = 0; int rz = 1, kol = 1; const double Od = 1.36; for (; ; rz++) { double x = Math.Min(224, (h - (rz - 1) * 16) / rz); if (rz > 1 && x < 128) { rz--; break; } d = x; kol = Math.Max(1, (int)((W - 30 + (Od - 1) * d) / (Od * d))); if (kol * rz >= l.Count) break; }
            var wid = Okienko(l, kol * rz, w.Obrot); widacNagran = wid.Count; wszystkichNagran = l.Count; if (wid.Count == l.Count) w.Obrot = 0; int wRzedzie = (int)Math.Ceiling(wid.Count / (double)rz); double kr = Math.Min(d * 1.42, (W - 30 - d) / Math.Max(1, wRzedzie - 1)), od = Math.Min(d + 44, rz > 1 ? (h - d) / (rz - 1) : 0), g = y0 + (h - d - od * (rz - 1)) / 2 + d / 2;
            for (int i = 0; i < wid.Count; i++) { int r = i / wRzedzie, ile = Math.Min(wRzedzie, wid.Count - r * wRzedzie); kula(wid[i], d, new Point(W / 2 + (i % wRzedzie - (ile - 1) / 2.0) * kr, g + r * od), i); }
        }
        // klatka, nazwa i podpis; gdy przyjdą nowe wiadomości o pliku, kula poprawia się sama
        Kolo KulaNagrania(string p, string nazwa, double d, Point m, Func<OPliku, string> pod, Action<Kolo> klik, Dictionary<string, Point> stare, Point skad, int nr, bool rozwin, Rzecz r = null)
        {
            var k = new Kolo(d, Kolo.TloMiejsce, Kolo.Linia) { Klucz = r != null ? "r:" + r.Id : "n:" + p.ToLowerInvariant(), R = r }; bool zazn = w.Zazn?.Contains(p) == true, film1 = FilmTla.ToFilm(p); var ten = w;
            void Ubierz() { var n = Nagrania.Znane(p); k.Nagranie(n?.Klatka, PanelWindows.Obraz(film1 ? ZnakFilmu : ZnakNuty, film1 ? 0xFF8FB4FF : 0xFFB5A6FF), nazwa, n?.Brak != null ? Tr(n.Brak) : pod(n), n?.Brak != null); }
            Ubierz(); naNagranie.Add((p, Ubierz)); k.Postaw(pole, m); if (r != null) { Podlacz(k, () => klik(k)); Obwod(k); } else { k.Click += (s, e) => klik(k); k.ToolTip = DymekPliku.Daj(k, nazwa, p, null); } gdzie[k.Klucz] = m; Nagrania.Chce(p, true, () => w == ten);
            if (zazn) { k.BorderBrush = Kolo.Mieta; k.Tag = 4.0; double b = Math.Max(24, d * 0.2); var z = Ptaszek(b); Canvas.SetLeft(z, m.X + d * 0.354 - b / 2); Canvas.SetTop(z, m.Y - d * 0.354 - b / 2); Panel.SetZIndex(z, 5); pole.Children.Add(z); }
            if (Anim) { if (stare.TryGetValue(k.Klucz, out var bylo1)) { if ((bylo1 - m).Length > 1) k.Wplyn(bylo1, true, 0); } else if (rozwin) k.Wplyn(skad, false, nr * 12); } return k;
        }
        void SluchajNagran()
        {
            if (nagraniaPodpiete) return; nagraniaPodpiete = true; Nagrania.Gotowe = n => Dispatcher.BeginInvoke(new Action(() => { Biblioteki.Czas(n); foreach (var x in naNagranie.ToList()) if (x.p == null || x.p.Equals(n.Plik, StringComparison.OrdinalIgnoreCase)) x.a(); }), DispatcherPriority.Background);
        }
        bool RysujNagrania(double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            naNagranie.Clear(); widacNagran = wszystkichNagran = 0; Biblioteki.ZachowajCzasy(); if (w.T == Typ.Biblioteka && Biblioteki.Znajdz(w.Id) == null) { w.T = Typ.Biblioteki; w.Tytul = Tr("Moje biblioteki"); }
            if (!SiatkaNagran && w.T != Typ.Biblioteka && w.T != Typ.Ogladane) return false; SluchajNagran(); srSrodka = 0; naSrodkuK = null; galaktykaMiesci = 0;
            if (w.T == Typ.Biblioteka) RysujBiblioteke(Biblioteki.Znajdz(w.Id), W, H, stare, skad, rozwin); else if (w.T == Typ.Ogladane) RysujOgladane(W, H, stare, skad, rozwin); else RysujPlanete(W, H, stare, skad, rozwin); return true;
        }

        // ---------- planeta Kino i Muzyka ----------
        void OtworzBiblioteki(Point? p) => Wejdz(new Widok { T = Typ.Biblioteki, Tytul = Tr("Moje biblioteki") }, p); void OtworzOgladane(Point? p) => Wejdz(new Widok { T = Typ.Ogladane, Tytul = Tr("Historia") }, p);
        void RysujPlanete(double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            bool kino = w.Id == "kino"; var l = Pasujace(); double y = Naglowek(W, H, w.Tytul, H < 560 ? null : Tr(kino ? "Twoje filmy, biblioteki i to, co ostatnio oglądane" : "Twoja muzyka, biblioteki i to, co ostatnio słuchane")) + H * 0.02, kh = Math.Max(76, Math.Min(130, H * 0.135)), kw = Math.Min(470, (W - 60) / 2.1), od = Math.Min(35, W * 0.018);
            void Kafel(int str, string znak, uint barwa, string t, string pod, Action<Point?> a)
            {
                Button b = null; b = Przycisk("", 15, () => a(new Point(W / 2 + str * (kw / 2 + od), y + kh / 2)), true); b.Template = _kafel; b.Width = kw; b.Height = kh; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(kh * 0.16, 0, 16, 0); var p = new StackPanel { Orientation = Orientation.Horizontal }; double s = kh * 0.68;
                p.Children.Add(new Border { Width = s, Height = s, CornerRadius = new CornerRadius(s / 2), Background = Kolo.Kula(), BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Child = new Image { Source = PanelWindows.Obraz(znak, barwa), Width = s * 0.5, Height = s * 0.5 } }); double sz = kw - s - kh * 0.16 - 46;
                var n = new StackPanel { Margin = new Thickness(kh * 0.16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; foreach (var (x, wi, bold) in new[] { (t, Math.Max(17, kh * 0.215), true), (pod, Math.Max(13, kh * 0.13), false) }) { var q = Kolo.T(x, wi, bold ? FontWeights.Bold : FontWeights.Normal, bold ? null : Kolo.Szary); q.HorizontalAlignment = HorizontalAlignment.Left; n.Children.Add(new Przewijany(q, sz)); } p.Children.Add(n); b.Content = p; System.Windows.Automation.AutomationProperties.SetName(b, t); NaPolu(b, W / 2 + str * (kw / 2 + od), y);
            }
            int ile = Biblioteki.Lista.Count; Kafel(-1, ZnakBiblioteki, 0xFFFFD36B, Tr("Moje biblioteki"), ile == 0 ? Tr("Utwórz pierwszą") : IleBibliotek(ile), OtworzBiblioteki); Kafel(1, ZnakHistorii, 0xFF5FE3C0, Tr("Historia"), Tr("oglądane i słuchane"), OtworzOgladane); y += kh + H * 0.022;
            if (H >= 620) { double pt = Math.Max(15, Math.Min(21, H * 0.022)); NaPolu(new Przewijany(NaTle(Kolo.T(Tr(kino ? "Filmy na planecie " : "Na planecie ") + w.Tytul, pt, FontWeights.SemiBold, Kolo.Szary)), W - 60), W / 2, y); y += pt * 1.7; }
            var dol = new List<FrameworkElement>(); if (l.Count > 9 || w.Filtr != "") dol.Add(PoleTutaj(360)); int nr1 = dol.Count; double y1 = H - 62; void Kula1(Punkt x, double d, Point m, int nr) { if (x.R != null && DoBiblioteki(x.R.Otworz)) KulaNagrania(x.R.Otworz, Krotka(x.R.Nazwa), d, m, n => n?.Dl > 0 ? Zegarowo(n.Dl) : "", k => x.A(k.Srodek), stare, skad, nr, rozwin, x.R); else Kula(x, d, m, stare, skad, nr, rozwin); }
            // rząd przycisków może mieć dwa wiersze, więc najpierw on
            var guz = GuzikiWidoku(15, 320, () => Obroc(Math.Max(1, widacNagran / 2), new Point(0, 0)), l.Count); var wiecej = guz.FirstOrDefault(b => Napis(b).Text == Tr("Pokaż więcej")); dol.AddRange(guz); y1 = RzadDolny(W, H, dol) - 10; if (l.Count == 0) { NaPolu(NaTle(Kolo.T(Tr(w.Filtr != "" ? "Nic tu nie pasuje" : "Tu jeszcze nic nie ma"), 18, FontWeights.Normal, Kolo.Szary)), W / 2, (y + y1) / 2 - 12); } else Siatka(l, W, y, y1, Kula1);
            if (wiecej != null && widacNagran >= wszystkichNagran) wiecej.Visibility = Visibility.Collapsed; FokusTutaj();
        }

        // ---------- lista bibliotek (kule na orbicie, jak ustawienia) ----------
        List<Punkt> PunktyBibliotek() => Biblioteki.Lista.OrderBy(b => b.Nazwa, StringComparer.CurrentCultureIgnoreCase).Select(b => new Punkt { Obraz = PanelWindows.Obraz(ZnakBiblioteki, 0xFFFFD36B), T = b.Nazwa + "\n" + IlePozycji(Biblioteki.Pliki(b).Count), A = p => OtworzBiblioteke(b, p) }).ToList();
        void OtworzBiblioteke(Biblioteka b, Point? p) { Wejdz(new Widok { T = Typ.Biblioteka, Id = b.Id, Tytul = b.Nazwa }, p); PrzejrzyjFoldery(b, false); }
        void NowaBiblioteka(Action<Biblioteka> potem) => Wpisz(Tr("Jak ma się nazywać biblioteka?"), "", n => { if (WolnaNazwa(n, null)) potem(Biblioteki.Nowa(n)); }, 40);
        bool WolnaNazwa(string n, Biblioteka oprocz) { if (!Biblioteki.Lista.Any(x => x != oprocz && x.Nazwa.Equals(n, StringComparison.CurrentCultureIgnoreCase))) return true; Powiedz("„" + n + "” " + Tr("już jest. Wybierz inną nazwę")); return false; }
        // nowe pliki w dodanych folderach; powiedz - pierwszy raz, więc z liczbą znalezionych
        void PrzejrzyjFoldery(Biblioteka b, bool powiedz, string tylko = null)
        {
            var l = tylko != null ? new List<string> { tylko } : b.Foldery.Keys.ToList(); foreach (var f in l) { var fo = f; new Thread(() =>
                {
                    List<string> pl = null; try { pl = Biblioteki.Przejrzyj(fo); } catch (Exception ex) { Dziennik.Blad(ex, "folder biblioteki"); }
                    Dispatcher.BeginInvoke(new Action(() => { if (!Biblioteki.Lista.Contains(b)) return; bool nowy = tylko != null; if (powiedz) Powiedz(pl == null ? Tr("Ten folder jest teraz niedostępny") : pl.Count == 0 ? Tr("W tym folderze nie ma jeszcze filmów ani dźwięków. Gdy przybędą, pokażą się same") : Tr("Dodane do biblioteki: ") + b.Nazwa + ", " + IlePozycji(pl.Count)); if (pl == null || !nowy && (!b.Foldery.TryGetValue(fo, out var st) || st != null && st.SequenceEqual(pl))) return; Biblioteki.Folder(b, fo, pl); if (w.T == Typ.Biblioteka && w.Id == b.Id || w.T == Typ.Biblioteki) Rysuj(null, false); }));
                }) { IsBackground = true, Name = "Velivo-biblioteka", Priority = ThreadPriority.BelowNormal }.Start(); }
        }

        // ---------- jedna biblioteka ----------
        void RysujBiblioteke(Biblioteka b, double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            var l = Biblioteki.Pliki(b); var ten = w; double y0 = H < 600 ? 4 : Naglowek(W, H, b.Nazwa, Tr("Moje biblioteki") + " · " + Tr("pliki zostają na swoim miejscu")) + 4; var guz = new List<FrameworkElement>(); void G(Button x) => guz.Add(x);
            if (w.Zazn != null) GuzikiZaznaczania(G, () => { Biblioteki.Wyjmij(b, w.Zazn); Powiedz(Tr("Wyjęte z biblioteki. Pliki zostały na dysku")); }, Tr("Wyjmij z biblioteki"));
            else { G(PrzyciskZ(ZnakPlus, Tr("Dodaj pliki"), () => DodajPliki(b), false)); G(PrzyciskZ(ZnakPlus, Tr("Dodaj folder"), () => DodajFolder(b), false)); G(Przycisk(Tr("Zmień nazwę"), 15, () => Wpisz(Tr("Jak ma się nazywać biblioteka?"), b.Nazwa, n => { if (!WolnaNazwa(n, b)) return; b.Nazwa = ten.Tytul = n; Biblioteki.Zachowaj(); Rysuj(null, false); }, 40), false)); G(Przycisk(Tr("Usuń…"), 15, () => UsunZBiblioteki(b, l.Count), false)); }
            int miejsce = guz.Count; var wroc = Przycisk(Tr("Wróć"), 15, Wstecz, true); poczatek = wroc; guz.Add(wroc); double dolH = RzadDolnyWys(W, guz, false), hp = H - y0 - dolH; int na = Tarcza.Ile(W, hp, Najwieksze(l.Count)); var t = l.Count > na ? Tarcza.Podwojna(W, hp, l.Count, 1) : null; if (t != null && t.Punkty.Length <= na) t = null; if (l.Count > (t?.Punkty.Length ?? na)) guz.Insert(miejsce, Przycisk(Tr("Pokaż więcej"), 15, () => Obroc(Math.Max(1, widacNagran / 2), new Point(0, 0)), false));
            dolH = RzadDolnyWys(W, guz, false); hp = H - y0 - dolH; var wid = Okienko(l, t?.Punkty.Length ?? na, w.Obrot); if (wid.Count == l.Count) w.Obrot = 0; widacNagran = wid.Count; wszystkichNagran = l.Count; if (t == null) { t = Tarcza.Zewnetrzna(W, hp, wid.Count, Najwieksze(wid.Count), Math.Min(W, hp) * 0.42); t.Srednica = Math.Min(t.Srednica, Math.Min(W, hp) * 0.5); }
            var c = srodekTarczy = new Point(W / 2, y0 + hp / 2); double D = srSrodka = Math.Max(t.Srednica, Math.Min(230, hp * 0.5)); Tlo(wid.Count == 0 ? 0 : t.Rx, t.Ry, c, D, t.Rx2, t.Ry2); tarczaSrodka.BorderBrush = Kolo.Mieta; tarczaSrodka.BorderThickness = new Thickness(2.5);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = D * 0.86 }; if (D > 200) sp.Children.Add(new Image { Source = PanelWindows.Obraz(ZnakBiblioteki, 0xFFFFD36B), Width = D * 0.13, Height = D * 0.13, Margin = new Thickness(0, 0, 0, D * 0.02) }); double pt = Kolo.Miesci(b.Nazwa, Math.Max(18, D * 0.105), D * 0.74); sp.Children.Add(new Przewijany(Kolo.T(b.Nazwa, pt), D * 0.78)); var stan1 = Kolo.T("", Math.Max(13, D * 0.05), FontWeights.Normal, Kolo.Szary); stan1.Margin = new Thickness(0, 3, 0, 0); sp.Children.Add(stan1);
            void Policz() { double s = 0; int zna = 0; foreach (var p in l) { double x = Nagrania.Znane(p)?.Dl ?? 0; if (x > 0) { s += x; zna++; } } stan1.Text = l.Count == 0 ? Tr("Tu jeszcze nic nie ma") : IlePozycji(l.Count) + (zna == 0 ? "" : " · " + (zna < l.Count ? Tr("ponad ") : "") + Slownie(s)); } Policz();
            // wiadomości o tysiącu plików przychodzą jedna po drugiej, więc suma liczy się najwyżej dwa razy na sekundę
            bool liczy = false; naNagranie.Add((null, () => { if (liczy) return; liczy = true; Potem(500, () => { liczy = false; if (w == ten) Policz(); }); }));
            if (l.Count > 0) { var rz = new StackPanel { Orientation = D < 300 ? Orientation.Vertical : Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, D * 0.03, 0, 0) }; double pg = Math.Max(13, Math.Min(16, D * 0.042)); foreach (var g in new[] { PrzyciskZ(ZnakGraj, Tr("Odtwarzaj"), () => GrajBiblioteke(b, 0, false), true, pg), PrzyciskZ(ZnakLosowo, Tr("Losowo"), () => GrajBiblioteke(b, -1, true), false, pg) }) { g.Margin = new Thickness(4, 3, 4, 3); g.Padding = new Thickness(14, 3, 14, 4); rz.Children.Add(g); } sp.Children.Add(rz); }
            tarczaSrodka.Child = sp; RzadDolnyWys(W, guz, true, H);
            for (int i = 0; i < wid.Count; i++) { var p = wid[i]; double d = 2 * (t.R2 > 0 && i >= t.Zewn ? t.R2 : t.R); KulaNagrania(p, NazwaPliku(p), d, new Point(t.Punkty[i].X, t.Punkty[i].Y + y0), n => n?.Dl > 0 ? Zegarowo(n.Dl) : "", k => { if (w.Zazn != null) Zaznacz(p); else GrajBiblioteke(b, l.IndexOf(p), false); }, stare, skad, i, rozwin); }
            foreach (var p in l) Nagrania.Chce(p, false, () => w == ten);
        }
        double RzadDolnyWys(double W, List<FrameworkElement> l, bool rysuj, double H = 0)
        {
            if (rysuj) return RzadDolny(W, H, l); double zaj = 0; int rz = 1; foreach (var b in l) { b.Margin = new Thickness(5, 3, 5, 3); b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); if (zaj > 0 && zaj + b.DesiredSize.Width > W - 30) { rz++; zaj = 0; } zaj += b.DesiredSize.Width; } return rz * 48 + 14;
        }
        void Zaznacz(string p) { if (!w.Zazn.Remove(p)) w.Zazn.Add(p); Dzwiek.Graj("wiecej", w.Zazn.Count % 8); Rysuj(null, false); }
        // zaznaczanie klikaniem, wspólne dla biblioteki i historii
        void GuzikiZaznaczania(Action<Button> G, Action zrob, string nazwa)
        {
            int n = w.Zazn.Count; var b = PrzyciskZ(ZnakKosza, nazwa + (n > 0 ? ": " + n : ""), () => { if (w.Zazn.Count == 0) { Powiedz(Tr("Najpierw kliknij te, które mają zniknąć")); return; } zrob(); w.Zazn = null; Dzwiek.Graj("odlozenie"); Rysuj(null, false); }, false, 15, 0xFFFF8F6B); b.Opacity = n > 0 ? 1 : 0.6; G(b); G(Przycisk(Tr("Zrezygnuj"), 15, () => { w.Zazn = null; Rysuj(null, false); }, false));
        }
        void Zaznaczaj() { w.Zazn = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Rysuj(null, false); }
        void UsunZBiblioteki(Biblioteka b, int ile)
        {
            void Cala() => Pytanie(Tr("Usunąć bibliotekę ") + "„" + b.Nazwa + "”? " + Tr("Zniknie tylko spis. Pliki zostaną na dysku."), Tr("Usuń"), () => { Biblioteki.Usun(b); Dzwiek.Graj("odlozenie"); Powiedz(Tr("Usunięta biblioteka: ") + b.Nazwa); if (w.T == Typ.Biblioteka) Wstecz(); }); if (ile == 0) { Cala(); return; }
            Krag(Srodek(), Tr("Co usunąć?"), new List<(string, Action)> { (Tr("Wybrane pozycje"), Zaznaczaj), (Tr("Całą bibliotekę"), Cala) }, true, "o-zdejmij", "u-usuniete");
        }
        void DodajPliki(Biblioteka b) => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Co dodać do biblioteki?"), Muzyka = true, Filmy = true, Nagrania = true, Wybor = r => { int n = Biblioteki.Dodaj(b, new[] { r.Otworz }); if (n > 0) Dzwiek.Graj("odlozenie"); Powiedz((n > 0 ? Tr("Dodane do biblioteki: ") : Tr("To już jest w bibliotece: ")) + r.Nazwa); } }, null);
        void DodajFolder(Biblioteka b) => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Który folder dodać?"), Kazdy = true, Cel = true, Filmy = true, Tak = Tr("Dodaj ten folder"), Wybor = f => { if (!f.Folder) return; ZamknijWybor(); DodajFolder(b, f.Otworz); } }, null);
        void DodajFolder(Biblioteka b, string f) { Powiedz(Tr("Sprawdzam, co jest w tym folderze…")); PrzejrzyjFoldery(b, true, f); }

        // ---------- historia ----------
        static readonly (double, double, double, double, double)[][] _sloncaHistorii = { new[] { (0.5, 0.53, 0.139, 0.285, 0.155) }, new[] { (0.24, 0.54, 0.139, 0.3, 0.16), (0.76, 0.54, 0.139, 0.3, 0.16) }, new[] { (0.233, 0.545, 0.139, 0.3, 0.165), (0.567, 0.46, 0.09, 0.208, 0.125), (0.832, 0.627, 0.118, 0.235, 0.13) } };
        void RysujOgladane(double W, double H, Dictionary<string, Point> stare, Point skad, bool rozwin)
        {
            var dzis = DateTime.Today; string Kiedy(Slad x) { var t = new DateTime(x.Kiedy); return t >= dzis ? "Dzisiaj" : t >= dzis.AddDays(-6) ? "Ten tydzień" : "Dawniej"; }
            var l = Ogladane.Lista.Where(x => w.Id == "" || FilmTla.ToFilm(x.P) == (w.Id == "film")).OrderByDescending(x => x.Kiedy).ToList(); if (w.Lit != null) l = l.Where(x => Czasowy + Kiedy(x) == w.Lit).ToList(); double y = Naglowek(W, H, w.Tytul, Tr("Kliknięcie wraca do miejsca, w którym skończyłeś"));
            var fi = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var (id, t, znak) in new[] { ("", Tr("Wszystko"), ""), ("film", Tr("Filmy"), ZnakFilmu), ("dzwiek", Tr("Dźwięki"), ZnakNuty) }) { Action a = () => { w.Id = id; w.Obrot = 0; Rysuj(null, false); }; var b = znak == "" ? Przycisk(t, 15, a, w.Id == id) : PrzyciskZ(znak, t, a, w.Id == id); b.Height = 40; b.Margin = new Thickness(5, 0, 5, 0); fi.Children.Add(b); } NaPolu(fi, W / 2, y + 6); y += 52;
            var guz = new List<FrameworkElement>(); if (w.Zazn != null) GuzikiZaznaczania(b => guz.Add(b), () => Ogladane.Usun(w.Zazn), Tr("Usuń z historii"));
            else
            {
                if (l.Count > 0) { guz.Add(Przycisk(Tr("Usuń wybrane"), 15, Zaznaczaj, false)); guz.Add(PrzyciskZ(ZnakKosza, Tr("Wyczyść wszystko"), () => Pytanie(Tr("Wyczyścić całą historię? Pliki zostaną na dysku."), Tr("Wyczyść"), () => { Ogladane.Wyczysc(); Dzwiek.Graj("odlozenie"); Rysuj(null, false); }), false)); }
                guz.Add(Przycisk(Tr(Ogladane.Wlaczona ? "Historia: włączona" : "Historia: wyłączona"), 15, () => { Ogladane.Wlaczona = !Ogladane.Wlaczona; Powiedz(Tr(Ogladane.Wlaczona ? "Orbit zapamięta, co było oglądane i gdzie się skończyło" : "Od teraz nic nowego się nie zapisze")); Rysuj(null, false); }, Ogladane.Wlaczona));
            }
            var g = l.GroupBy(Kiedy).Select(x => (x.Key, x.ToList())).ToList(); bool slonca = w.Lit == null && w.Zazn == null && l.Count > 0 && W >= 1000 && H >= 560; var wroc = Przycisk(Tr("Wróć"), 15, Wstecz, !Ogladane.Wlaczona); poczatek = wroc; var wiecej = Przycisk(Tr("Pokaż więcej"), 15, () => Obroc(Math.Max(1, widacNagran / 2), new Point(0, 0)), false); if (!slonca && l.Count > 0) guz.Add(wiecej); guz.Add(wroc);
            double y1 = RzadDolny(W, H, guz, Tr("Zapis zostaje tylko na Twoim komputerze")); var kolej = l.Select(x => NagranieJakoRzecz(x.P)).ToList();
            void K1(Slad x, double d, Point m, int nr)
            {
                double pr = x.Dl > 0 ? Math.Min(1, x.Poz / x.Dl) : 0; bool kon = Ogladane.DoKonca(x); double g1 = Math.Max(4, d * 0.032); KulaNagrania(x.P, NazwaPliku(x.P), d - 3 * g1, m, n => kon ? Tr("do końca") : x.Dl > 0 ? Tr("zostało ") + Slownie(x.Dl - x.Poz) : "", k => { if (w.Zazn != null) { Zaznacz(x.P); return; } GrajPlik(new Kolejnosc { L = kolej, Nr = l.IndexOf(x) }, true); }, stare, skad, nr, rozwin);
                var pi = new PierscienPostepu(d / 2 - g1 / 2, g1) { P = kon ? 1 : pr }; Canvas.SetLeft(pi, m.X - pi.Width / 2); Canvas.SetTop(pi, m.Y - pi.Height / 2); pole.Children.Add(pi); if (Anim && rozwin) pi.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { BeginTime = TimeSpan.FromMilliseconds(420 + nr * 12), FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
            }
            if (l.Count == 0) { NaPolu(NaTle(Kolo.T(Tr(Ogladane.Wlaczona ? "Tu pojawi się to, co obejrzysz i posłuchasz w Orbicie" : "Historia jest wyłączona"), 18, FontWeights.Normal, Kolo.Szary)), W / 2, (y + y1) / 2 - 12); return; }
            if (!slonca) { Siatka(l, W, y + 6, y1 - 8, K1); if (widacNagran >= wszystkichNagran) wiecej.Visibility = Visibility.Collapsed; return; }
            var tu = w; UkladSlonc(g, W, H, _sloncaHistorii[g.Count - 1], 96, K1, (nazwa, k) => Wejdz(new Widok { T = Typ.Ogladane, Id = tu.Id, Tytul = tu.Tytul + ": " + Tr(nazwa), Lit = Czasowy + nazwa }, k.Srodek));
        }
        static Rzecz NagranieJakoRzecz(string p) => new Rzecz { Id = p.ToLowerInvariant(), Nazwa = NazwaZKoncowka(p), Otworz = p }; static string NazwaZKoncowka(string p) { try { return Path.GetFileName(p); } catch (ArgumentException) { return p; } }

        // ---------- odtwarzanie po kolei ----------
        // od = -1: losowo od dowolnego; to, czego teraz nie ma, jest pomijane
        void GrajBiblioteke(Biblioteka b, int od, bool losowo)
        {
            var l = Biblioteki.Pliki(b).Select(NagranieJakoRzecz).ToList(); if (l.Count == 0) return; var q = new Kolejnosc { L = l, Nr = Math.Max(0, od), Nazwa = b.Nazwa }; if (losowo) { q.Potasuj(); if (Brak(q.L[0]) != null) q.Nr = Math.Max(0, q.Nastepny()); } else if (od == 0 && Brak(l[0]) != null) q.Nr = Math.Max(0, q.Nastepny()); GrajPlik(q, false);
        }
        static string Brak(Rzecz r) => Nagrania.Znane(r.Otworz)?.Brak;
        void GrajPlik(Kolejnosc q, bool wznow) { var brak = Brak(q.L[q.Nr]); if (brak != null) { Powiedz(Tr("Tego teraz nie da się odtworzyć: ") + Tr(brak)); Nagrania.Chce(q.L[q.Nr].Otworz, true, () => true); return; } Podejrzyj(q, wznow, true, false); }
        sealed class Kolejnosc
        {
            internal List<Rzecz> L; internal int Nr, Zle; internal string Nazwa; internal bool Losowo; List<Rzecz> zwykla; static readonly Random los = new Random();   // Nazwa - biblioteka, z której to jest; null = pliki obok
            internal int Nastepny() { for (int i = Nr + 1; i < L.Count; i++) if (Brak(L[i]) == null) return i; return -1; }
            // to, co gra, zostaje; reszta w losowej kolejności, a drugie kliknięcie wraca do zwykłej
            internal void Potasuj(bool zostaw = false) { zwykla = L; Losowo = true; var x = zostaw ? L[Nr] : null; L = L.Where(r => r != x).OrderBy(r => los.Next()).ToList(); if (x != null) L.Insert(0, x); Nr = 0; }
            internal void Uloz() { var x = L[Nr]; L = zwykla; Losowo = false; Nr = L.IndexOf(x); }
        }

        // ---------- „Do której biblioteki?” ----------
        // nad podglądem (odtwarzanie trwa) albo samodzielnie, gdy pliki wybrano w zarządcy
        void DoBibliotekiZMenu(List<string> l) { ThreadPool.QueueUserWorkItem(_ => { var pl = new List<string>(); var fo = new List<string>(); foreach (var p in l) if (Directory.Exists(p)) fo.Add(p); else if (DoBiblioteki(p)) pl.Add(p); Dispatcher.BeginInvoke(new Action(() => { if (pl.Count + fo.Count == 0) { Powiedz(Tr("Do biblioteki można dodać filmy i dźwięki")); return; } Nakladka(); double sz = Math.Min(440, Ekran.ActualWidth - 30); var pa = PanelBibliotek(pl, fo, sz, Math.Min(520, Ekran.ActualHeight - 40), ZamknijNakladke); pa.Measure(new Size(sz, double.PositiveInfinity)); Canvas.SetLeft(pa, (Ekran.ActualWidth - sz) / 2); Canvas.SetTop(pa, Math.Max(10, (Ekran.ActualHeight - pa.DesiredSize.Height) / 2)); nakladka.Children.Add(pa); })); }); }
        Border PanelBibliotek(List<string> pliki, List<string> foldery, double szer, double wys, Action zamknij)
        {
            var sp = new StackPanel(); var pa = new Border { Width = szer, MaxHeight = wys, CornerRadius = new CornerRadius(30), BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Padding = new Thickness(16, 14, 16, 16), Child = sp }; Z(pa, Border.BackgroundProperty, "TloDymka"); pa.MouseLeftButtonUp += (s, e) => e.Handled = true; pa.MouseLeftButtonDown += (s, e) => e.Handled = true;
            void Dodaj(Biblioteka b) { int n = pliki.Count == 0 ? 0 : Biblioteki.Dodaj(b, pliki); if (n > 0) { Dzwiek.Graj("odlozenie"); Powiedz(Tr("Dodane do biblioteki: ") + b.Nazwa); } foreach (var f in foldery) DodajFolder(b, f); }
            void Lista1()
            {
                sp.Children.Clear(); var ty = Kolo.T(Tr("Do której biblioteki?"), 18); ty.Margin = new Thickness(0, 0, 0, 10); sp.Children.Add(ty); var li = new StackPanel(); var sv = new ScrollViewer { Content = li, MaxHeight = Math.Max(100, wys - 170), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, FocusVisualStyle = null }; sp.Children.Add(sv);
                foreach (var b in Biblioteki.Lista.OrderBy(x => x.Nazwa, StringComparer.CurrentCultureIgnoreCase))
                {
                    var bb = b; bool jest = foldery.All(f => b.Foldery.Keys.Any(k => k.Equals(f, StringComparison.OrdinalIgnoreCase))) && pliki.All(p => Biblioteki.Ma(b, p)); var x = Przycisk("", 16, () => { if (jest) { Powiedz(Tr("To już jest w bibliotece: ") + bb.Nazwa); return; } Dodaj(bb); if (foldery.Count > 0) zamknij(); else Lista1(); }, jest); x.HorizontalContentAlignment = HorizontalAlignment.Stretch; x.Height = 46; x.Margin = new Thickness(2, 3, 2, 3); if (!jest) x.Background = Brushes.Transparent;
                    var g = new DockPanel { Width = szer - 78, LastChildFill = true }; var ik = new Image { Source = PanelWindows.Obraz(ZnakBiblioteki, 0xFFFFD36B), Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0) }; DockPanel.SetDock(ik, Dock.Left); g.Children.Add(ik); var ile = Kolo.T(jest ? Tr("już tu jest") : IlePozycji(Biblioteki.Pliki(b).Count), 13.5, FontWeights.Normal, jest ? Kolo.Mieta : Kolo.Szary); ile.VerticalAlignment = VerticalAlignment.Center; ile.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(ile, Dock.Right); g.Children.Add(ile);
                    var na = Kolo.T(b.Nazwa, 16); na.HorizontalAlignment = HorizontalAlignment.Left; na.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(new Przewijany(na)); x.Content = g; System.Windows.Automation.AutomationProperties.SetName(x, b.Nazwa); li.Children.Add(x);
                }
                if (Biblioteki.Lista.Count == 0) { var br = Kolo.T(Tr("Nie masz jeszcze żadnej biblioteki"), 14, FontWeights.Normal, Kolo.Szary); br.Margin = new Thickness(0, 4, 0, 8); li.Children.Add(br); }
                var dolP = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) }; var no = PrzyciskZ(ZnakPlus, Tr("Nowa biblioteka"), Nowa1, false); no.Height = 42; dolP.Children.Add(no); var za = Przycisk(Tr("Wróć"), 15, zamknij, true); za.Height = 42; za.Margin = new Thickness(10, 0, 0, 0); dolP.Children.Add(za); sp.Children.Add(dolP);
            }
            void Nowa1()
            {
                sp.Children.Clear(); var ty = Kolo.T(Tr("Jak ma się nazywać biblioteka?"), 18); ty.Margin = new Thickness(0, 0, 0, 10); sp.Children.Add(ty); var x = new TextBox { MaxLength = 40, FontSize = 19, FontFamily = Kolo.Czcionka, TextAlignment = TextAlignment.Center, Foreground = Kolo.Napis, CaretBrush = Kolo.Mieta, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(x, Tr("Jak ma się nazywać biblioteka?"));
                void Ok() { var n = x.Text.Trim(); if (n == "") { Powiedz(Tr("Wpisz nazwę.")); return; } if (!WolnaNazwa(n, null)) return; Dodaj(Biblioteki.Nowa(n)); if (foldery.Count > 0) zamknij(); else Lista1(); } x.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Ok(); } else if (e.Key == Key.Escape) { e.Handled = true; Lista1(); } };
                sp.Children.Add(new Border { Height = 48, CornerRadius = new CornerRadius(24), Background = Kolo.TloPola, BorderBrush = Kolo.Mieta, BorderThickness = new Thickness(1.5), Padding = new Thickness(14, 0, 14, 0), Child = x }); var dolP = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) }; foreach (var b in new[] { Przycisk(Tr("Gotowe"), 15, Ok, true), Przycisk(Tr("Wróć"), 15, Lista1, false) }) { b.Height = 42; b.Margin = new Thickness(5, 0, 5, 0); dolP.Children.Add(b); } sp.Children.Add(dolP); x.Focus();
            }
            Lista1(); return pa;
        }
    }
}
