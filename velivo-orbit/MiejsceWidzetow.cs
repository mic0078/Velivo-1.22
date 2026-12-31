using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🧩 miejsce na widżety Velivo (makieta zatwierdzona 2026-12-30: „ustawiane rozmiarem przeze mnie, widoczne albo niewidoczne, albo w okienku tylko dla widżetów”). Orbit tylko przestawia ich okna, samych programów nie zmienia
    sealed partial class Okno
    {
        internal const int WidzWidoczne = 1, WidzOkienko = 3; internal static readonly string[] WygladyWidzetow = { "wyłączone", "widoczne", "niewidoczne", "okienko" }; static readonly string[] _rysMiejsca = { "o-zdejmij", "u-okna", "u-ukryte", "o-okno" };
        internal const double BrzegW = 14, GoraW = 40, OdstepW = 8; RamkaWidzetow ramkaW; UstawianieMiejsca ustawianieW;
        // okno widżetu -> gdzie Orbit je postawił; inne miejsce znaczy, że przestawił je użytkownik
        readonly Dictionary<IntPtr, Int32Rect> stojaW = new Dictionary<IntPtr, Int32Rect>();
        readonly Dictionary<IntPtr, (int x, int y)> ostatnioW = new Dictionary<IntPtr, (int, int)>();
        double SkalaW => przestrzen?.Skala ?? 1; bool MiejsceDziala => U.WidzetyWyglad > 0 && U.WidzetyPole.Length == 4 && przestrzen != null; double NadW => U.WidzetyWyglad == WidzOkienko ? GoraW : BrzegW;

        void WybierzMiejsce()
        {
            var l = WygladyWidzetow.Select((n, i) => (Tr(Duza(n)), (Action)(() => UstawWygladMiejsca(i, i > 0)))).ToList(); if (U.WidzetyWyglad > 0) l.Add((Tr("Przesuń albo powiększ"), Ustawiaj)); Wybierz(Tr("Moje widżety"), U.WidzetyWyglad, l, _rysMiejsca.Concat(new[] { "o-zamien" }).ToArray());
        }
        internal void UstawWygladMiejsca(int i, bool ustawiaj)
        {
            bool bylo = U.WidzetyWyglad > 0; U.WidzetyWyglad = i; U.WidzetyZwiniete = false; if (i > 0 && U.WidzetyPole.Length != 4) DomyslnePole(); Zapisz(); Dzwiek.Graj("odlozenie"); UlozWidzety(); if (WidacKosmos) Rysuj(null, false);
            if (ustawiaj && !bylo) Ustawiaj(); else if (i == 0) Powiedz(Tr("Widżety stoją znowu tam, gdzie je położysz"));
        }
        // pierwszy raz: w prawym dolnym rogu, tyle, ile trzeba na obecne widżety w dwóch kolumnach
        void DomyslnePole()
        {
            var l = przestrzen == null ? new List<(IntPtr, Przestrzen.Prostokat)>() : przestrzen.Widzety(); double s = SkalaW; int sz = l.Count == 0 ? (int)(150 * s) : l.Max(x => x.Item2.W); int naSz = sz * Math.Min(2, Math.Max(1, l.Count)) + (int)(OdstepW * s);
            Rozloz(l.Select(x => (x.Item2.W, x.Item2.H)).ToList(), naSz, (int)(OdstepW * s), out _, out int wy); U.WidzetyPole = new[] { 0.99, 0.97, naSz / s + 2 * BrzegW, Math.Max(60, wy / s) + 2 * BrzegW };
        }
        // miejsce w punktach ekranu: zawsze w całości na ekranie i nad Sterami; zapisane jako część wolnego miejsca, więc działa też przy innej rozdzielczości
        internal Przestrzen.Prostokat PoleWidzetow()
        {
            var e = przestrzen.Ekran(); int dol = przestrzen.LiniaSterow; double s = SkalaW; int w = Math.Min(e.W, (int)(U.WidzetyPole[2] * s)), h = Math.Min(dol - e.T, (int)(U.WidzetyPole[3] * s)); int l = e.L + (int)Math.Round(U.WidzetyPole[0] * (e.W - w)), t = e.T + (int)Math.Round(U.WidzetyPole[1] * (dol - e.T - h));
            return new Przestrzen.Prostokat { L = l, T = t, R = l + w, B = t + h };
        }
        internal void NowePole(double l, double t, double w, double h)
        {
            var e = przestrzen.Ekran(); int dol = przestrzen.LiniaSterow; double s = SkalaW; w = Math.Max(90 * s, Math.Min(e.W, w)); h = Math.Max((NadW + BrzegW + 24) * s, Math.Min(dol - e.T, h)); double wx = e.W - w, wy = dol - e.T - h;
            U.WidzetyPole = new[] { wx < 1 ? 0 : Math.Max(0, Math.Min(1, (l - e.L) / wx)), wy < 1 ? 0 : Math.Max(0, Math.Min(1, (t - e.T) / wy)), w / s, h / s }; stojaW.Clear(); UlozWidzety();
        }
        // od lewej do prawej, w następnym rzędzie, gdy zabraknie szerokości
        internal static List<Point> Rozloz(List<(int w, int h)> l, int szer, int odstep, out int zajW, out int zajH)
        {
            var p = new List<Point>(); int x = 0, y = 0, rzad = 0; zajW = zajH = 0; foreach (var (w, h) in l) { if (x > 0 && x + w > szer) { x = 0; y += rzad + odstep; rzad = 0; } p.Add(new Point(x, y)); x += w + odstep; rzad = Math.Max(rzad, h); zajW = Math.Max(zajW, x - odstep); zajH = y + rzad; } return p;
        }
        // co 0,4 s i od razu przy ustawianiu
        internal void UlozWidzety()
        {
            bool widac = !zamyka && !naPulpicieW && powitanie == null && (WidacKosmos || listwa?.IsVisible == true) && przestrzen?.FilmNaCalymEkranie != true; if (!MiejsceDziala) { if (stojaW.Count > 0 || ramkaW != null) KoniecMiejsca(); if (widac) przestrzen?.WidzetyNadStery(); return; }
            if (!widac) { ramkaW?.Hide(); return; } if (ustawianieW == null && ramkaW?.Ciagnie != true && Przestrzen.MyszWcisnieta) return;
            double s = SkalaW; int od = (int)(OdstepW * s), br = (int)(BrzegW * s), gora = (int)(NadW * s); var pole = PoleWidzetow(); var l = przestrzen.Widzety(); foreach (var h in stojaW.Keys.Where(h => l.All(x => x.h != h)).ToList()) stojaW.Remove(h);
            // nad oknem administratora Windows nie mówi, że mysz jest wciśnięta: widżet, który właśnie jedzie, dostaje spokój, aż stanie
            bool jedzie = l.Any(x => ostatnioW.TryGetValue(x.h, out var q) && (q.x != x.r.L || q.y != x.r.T) && !(stojaW.TryGetValue(x.h, out var c) && c.X == x.r.L && c.Y == x.r.T)); ostatnioW.Clear(); foreach (var (h, r) in l) ostatnioW[h] = (r.L, r.T); if (jedzie && ustawianieW == null && ramkaW?.Ciagnie != true) return;
            string K(IntPtr h) => Win.Tytul(h); int Nr(IntPtr h) { int i = U.WidzetyKolej.IndexOf(K(h)); return i < 0 ? int.MaxValue : i; } l = l.OrderBy(x => Nr(x.h)).ThenBy(x => K(x.h), StringComparer.Ordinal).ThenBy(x => x.h.ToInt64()).ToList(); int W = pole.W - 2 * br, H = pole.H - gora - br;
            bool zwin = WidzetySchowane; Rozmiesc(out var gdzie, out int bx, out int by, out int zajH);
            void Rozmiesc(out List<Point> g, out int x0, out int y0, out int zh) { g = Rozloz(l.Select(x => (x.r.W, x.r.H)).ToList(), W, od, out int zw, out zh); x0 = pole.L + br + Math.Max(0, (W - zw) / 2); y0 = pole.T + gora + Math.Max(0, (H - zh) / 2); y0 = Math.Max(przestrzen.Ekran().T, Math.Min(y0, przestrzen.LiniaSterow - zh)); }
            // upuszczony w ramce na miejsce innego zamienia kolejność; upuszczony obok wraca
            if (!zwin) for (int i = 0; i < l.Count; i++)
            {
                var (h, r) = l[i]; if (!stojaW.TryGetValue(h, out var b) || b.Width != r.W || b.Height != r.H || Math.Abs(b.X - r.L) + Math.Abs(b.Y - r.T) < 4) continue; double sx = (r.L + r.R) / 2.0, sy = (r.T + r.B) / 2.0; if (sx < pole.L || sx > pole.R || sy < pole.T || sy > pole.B) break;
                int na = Enumerable.Range(0, l.Count).OrderBy(j => Math.Pow(bx + gdzie[j].X + l[j].r.W / 2.0 - sx, 2) + Math.Pow(by + gdzie[j].Y + l[j].r.H / 2.0 - sy, 2)).First(); if (na == i) break; var x = l[i]; l.RemoveAt(i); l.Insert(na, x); U.WidzetyKolej = l.Select(q => K(q.h)).Concat(U.WidzetyKolej).Distinct().Take(30).ToList(); Zapisz(); Rozmiesc(out gdzie, out bx, out by, out zajH); break;
            }
            var doSluzy = new List<(IntPtr, int, int)>(); uparteW.RemoveWhere(h => l.All(x => x.h != h)); podniesioneW.RemoveWhere(h => l.All(x => x.h != h));
            for (int i = 0; i < l.Count; i++) { var (h, r) = l[i]; int x = zwin ? Przestrzen.PozaEkranami : bx + (int)gdzie[i].X, y = zwin ? pole.T : by + (int)gdzie[i].Y; bool tuJuz = r.L == x && r.T == y, nisko = !Przestrzen.NaWierzchuZawsze(h); if (nisko && !uparteW.Contains(h)) { podniesioneW.Add(h); if (!Przestrzen.Wierzch(h, true)) uparteW.Add(h); } if (!tuJuz && !uparteW.Contains(h) && (!Przestrzen.PrzestawOkno(h, x, y) || Nieruchomy(h, r))) uparteW.Add(h); if (tuJuz || !uparteW.Contains(h)) stojaW[h] = new Int32Rect(x, y, r.W, r.H); else stojaW.Remove(h); if (uparteW.Contains(h) && (!tuJuz || nisko)) doSluzy.Add((h, x, y)); }
            if (doSluzy.Count > 0) PrzezSluze(doSluzy, false);
            if (U.WidzetyWyglad == WidzWidoczne || U.WidzetyWyglad == WidzOkienko) { if (ramkaW == null) ramkaW = new RamkaWidzetow(this); ramkaW.Uloz(pole, s, U.WidzetyWyglad == WidzOkienko || zwin, zwin, l.Count == 0); if (!zwin) foreach (var (h, _) in l) ramkaW.Pod(h, uparteW.Contains(h)); } else { ramkaW?.Close(); ramkaW = null; }
            if (!zwin && ustawianieW == null && (zajH > H + 2 || l.Any(x => x.r.W > W + 2)) && Urosnij(l.Select(x => (x.r.W, x.r.H)).ToList(), pole)) UlozWidzety();
        }
        // przybyło widżetów albo któryś jest większy: ramka sama rośnie, a one zachowują swój rozmiar (właściciel 2026-12-30: „tam zostają, a wielkość się dopasuje”). false = większa już nie będzie
        bool Urosnij(List<(int w, int h)> l, Przestrzen.Prostokat p)
        {
            double s = SkalaW; int br = (int)Math.Ceiling(2 * BrzegW * s) + 2, gora = (int)Math.Ceiling((NadW + BrzegW) * s) + 2, naj = przestrzen.LiniaSterow - przestrzen.Ekran().T, najW = przestrzen.Ekran().W, W = Math.Max(p.W - br, l.Max(x => x.w)), wy;
            for (; ; W += 20) { Rozloz(l, W, (int)(OdstepW * s), out _, out wy); if (wy + gora <= naj || W + br >= najW) break; } int nw = Math.Min(najW, Math.Max(p.W, W + br)), nh = Math.Min(naj, Math.Max(p.H, wy + gora)); if (nw <= p.W + 1 && nh <= p.H + 1) return false; U.WidzetyPole = new[] { U.WidzetyPole[0], U.WidzetyPole[1], (nw + 0.5) / s, (nh + 0.5) / s }; stojaW.Clear(); Zapisz(); return true;
        }
        // ---------- widżety programów z prawami administratora (Velivo Procesor): zwykły program ich nie przesunie, robi to pomocnik Orbita ----------
        readonly HashSet<IntPtr> uparteW = new HashSet<IntPtr>(), podniesioneW = new HashSet<IntPtr>(); readonly Dictionary<IntPtr, (int x, int y, int ile, int od)> probyW = new Dictionary<IntPtr, (int, int, int, int)>(); bool sluzaW, bezZgodyW;
        bool Nieruchomy(IntPtr h, Przestrzen.Prostokat r) { int t = Environment.TickCount; var p = probyW.TryGetValue(h, out var q) && q.x == r.L && q.y == r.T ? (q.x, q.y, q.ile + 1, q.od) : (r.L, r.T, 1, t); probyW[h] = p; return p.Item3 > 3 && unchecked(t - p.Item4) > 1500; }
        void PrzezSluze(List<(IntPtr h, int x, int y)> l, bool zgoda)
        {
            if (sluzaW || bezZgodyW && !zgoda) return; sluzaW = true; System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                string b = null; try { foreach (var (h, x, y) in l) if ((b = Sluza.Okno(h, x, y, 1, zgoda)) != null) break; } catch (Exception ex) { Dziennik.Blad(ex, "widżet administratora"); b = ex.Message; }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    sluzaW = false; if (zamyka) return; if (b == null) { bezZgodyW = false; return; } if (bezZgodyW) { Powiedz(b == "ZGODA" ? Tr("Bez zgody Windows nic się nie zmieniło") : b); return; } bezZgodyW = true; if (b != "ZGODA") Dziennik.Uwaga("widżet administratora: " + b);
                    Melduj(Meldunki.Nowe, Tr("Ten widżet ma prawa administratora"), string.Join(", ", l.Select(x => Win.Tytul(x.h)).Distinct()) + ". " + Tr("Żeby Orbit mógł go ułożyć, Windows zapyta o zgodę"), Tr("Ułóż"), () => { if (MiejsceDziala) PrzezSluze(l, true); }, klucz: "widzety");
                }));
            });
        }
        // ramka bez belki też się chowa: zostaje po niej mały pasek z nazwą, na którym jest to samo menu
        internal bool WidzetySchowane => U.WidzetyZwiniete && (U.WidzetyWyglad == WidzOkienko || U.WidzetyWyglad == WidzWidoczne);
        internal (string, string, string, Action)[] MenuRamki() => new (string, string, string, Action)[]
        {
            WidzetySchowane ? (Tr("Pokaż"), Tr("Widżety wrócą na swoje miejsce"), "M2.5,12 C6,6.5 18,6.5 21.5,12 C18,17.5 6,17.5 2.5,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12", ZwinWidzety) : (Tr("Schowaj"), Tr("Zostanie mały pasek. Prawy przycisk na nim znowu je pokaże"), "M2.5,12 C6,6.5 18,6.5 21.5,12 C18,17.5 6,17.5 2.5,12 Z M4,20 L20,4", ZwinWidzety),
            (Tr("Przesuń"), Tr("Przesuń albo powiększ"), "M12,3 V21 M3,12 H21 M9,6 L12,3 L15,6 M9,18 L12,21 L15,18 M6,9 L3,12 L6,15 M18,9 L21,12 L18,15", Ustawiaj),
            (Tr("Wyłącz ramkę"), Tr("Widżety zostaną luzem na ekranie"), "M7.5,6.5 A7.5,7.5 0 1 0 16.5,6.5 M12,3 V12", WylaczRamke)
        };
        void WylaczRamke() { int byl = U.WidzetyWyglad; UstawWygladMiejsca(0, false); Melduj(Meldunki.Gotowe, Tr("Ramka na widżety wyłączona"), Tr("Włączysz ją też w Ustawieniach: Moje widżety"), Tr("Włącz"), () => UstawWygladMiejsca(byl, false)); }
        internal void ZwinWidzety() { U.WidzetyZwiniete = !U.WidzetyZwiniete; Zapisz(); Dzwiek.Graj("menu"); UlozWidzety(); }
        internal void Ustawiaj()
        {
            if (!MiejsceDziala || ustawianieW != null) { if (przestrzen == null) Powiedz(Tr("Miejsce na widżety działa, gdy programy są w oprawie Orbit")); return; } U.WidzetyZwiniete = false; ustawianieW = new UstawianieMiejsca(this); ustawianieW.Closed += (s, e) => { ustawianieW = null; stojaW.Clear(); Zapisz(); UlozWidzety(); if (WidacKosmos && !zamyka) Rysuj(null, false); }; UlozWidzety(); ustawianieW.Show(); ustawianieW.Activate();
        }
        // zwinięte widżety zawsze wracają na ekran: przy wyłączeniu miejsca, zwykłym pulpicie Windows, zamknięciu i awarii Orbita
        internal void KoniecMiejsca()
        {
            ustawianieW?.Close(); if (przestrzen != null && U.WidzetyPole.Length == 4 && stojaW.Values.Any(r => r.X >= Przestrzen.PozaEkranami - 1)) { var p = PoleWidzetow(); int y = p.T; foreach (var (h, r) in przestrzen.Widzety()) { int ny = Math.Min(y, przestrzen.LiniaSterow - r.H); if (!uparteW.Contains(h)) Przestrzen.PrzestawOkno(h, p.L, ny); else { var h1 = h; System.Threading.Tasks.Task.Run(() => Sluza.Okno(h1, p.L, ny, 0, false)).Wait(1500); } y += r.H + 4; } }
            foreach (var h in podniesioneW) if (!uparteW.Contains(h)) Przestrzen.Wierzch(h, false); podniesioneW.Clear(); uparteW.Clear(); probyW.Clear(); bezZgodyW = false;
            stojaW.Clear(); ramkaW?.Close(); ramkaW = null;
        }
    }

    // szklana ramka albo okienko; leży zawsze pod widżetami
    sealed class RamkaWidzetow : Window
    {
        const double Cien = 14; readonly Okno o; readonly IntPtr ja; readonly Border szklo = new Border { CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(1), Margin = new Thickness(Cien), Cursor = Cursors.Hand }; readonly Grid gora = new Grid { Height = Okno.GoraW, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
        readonly TextBlock pusto = Kolo.T(Tr("Tu staną widżety"), 14, FontWeights.Normal, Kolo.Szary); readonly Path strzalka = new Path { StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }; readonly TextBlock tytul = Kolo.T(Tr("Moje widżety"), 15, FontWeights.Bold); readonly Button zwin; string stan = ""; bool jasny; Przestrzen.Prostokat pole, start; double skala = 1; Point chwyt; internal bool Ciagnie { get; private set; }
        internal RamkaWidzetow(Okno o)
        {
            this.o = o; Title = "Velivo Orbit – miejsce na widżety"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; WindowStartupLocation = WindowStartupLocation.Manual; Width = Height = 100;
            var g = new Grid(); szklo.Child = g; Content = szklo; pusto.HorizontalAlignment = HorizontalAlignment.Center; pusto.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(pusto); szklo.ToolTip = Listwa.Dymek(Tr("Kliknij, żeby przesunąć albo powiększyć") + "\n" + Tr("Prawy przycisk: pokaż, schowaj, wyłącz")); szklo.MouseRightButtonUp += (s, e) => { e.Handled = true; Menu(); }; IsVisibleChanged += (s, e) => { if (!IsVisible) ZamknijMenu(); }; Closed += (s, e) => ZamknijMenu(); szklo.MouseLeftButtonUp += (s, e) => { if (!e.Handled && !Ciagnie) o.Ustawiaj(); };
            tytul.Margin = new Thickness(18, 0, 50, 0); tytul.VerticalAlignment = VerticalAlignment.Center; tytul.HorizontalAlignment = HorizontalAlignment.Left; gora.Children.Add(tytul); zwin = Okno.Przycisk("", 12, o.ZwinWidzety, false); zwin.Content = strzalka; zwin.Padding = new Thickness(0); zwin.Width = 34; zwin.Height = 28; zwin.HorizontalAlignment = HorizontalAlignment.Right; zwin.VerticalAlignment = VerticalAlignment.Center; zwin.Margin = new Thickness(0, 0, 10, 0); gora.Children.Add(zwin); g.Children.Add(gora);
            gora.MouseLeftButtonDown += (s, e) => { chwyt = Przestrzen.Mysz(); start = pole; Ciagnie = gora.CaptureMouse(); e.Handled = true; }; gora.MouseMove += (s, e) => { if (!Ciagnie) return; var m = Przestrzen.Mysz(); o.NowePole(start.L + m.X - chwyt.X, start.T + m.Y - chwyt.Y, start.W, start.H); };
            gora.MouseLeftButtonUp += (s, e) => { e.Handled = true; gora.ReleaseMouseCapture(); }; gora.LostMouseCapture += (s, e) => { if (!Ciagnie) return; Ciagnie = false; o.U.Zapisz(); };
            ja = new WindowInteropHelper(this).EnsureHandle(); Przestrzen.NarzedzieBezKlawiatury(ja);
        }
        // to samo szklane okienko co przyciski nad programem
        System.Windows.Controls.Primitives.Popup menu; System.Windows.Threading.DispatcherTimer menuZ;
        void ZamknijMenu() { menuZ?.Stop(); if (menu == null) return; menu.IsOpen = false; menu.Child = null; menu = null; }
        void Menu()
        {
            if (menu != null) { ZamknijMenu(); return; } if (szklo.ToolTip is ToolTip d) d.IsOpen = false; Dzwiek.Graj("menu"); var pl = Oprawa.WyborDwoch(ZamknijMenu, o.MenuRamki());
            (menu, menuZ) = Oprawa.NoweOkienko(pl, szklo, () => false, z => { if (z == menuZ) ZamknijMenu(); }); menu.PlacementTarget = szklo; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top; menu.HorizontalOffset = (szklo.ActualWidth - pl.Width) / 2; menu.VerticalOffset = -4; menu.IsOpen = true;
        }
        internal void Uloz(Przestrzen.Prostokat p, double sk, bool okienko, bool zwiniete, bool pusta)
        {
            pole = p; skala = sk; var n = p.L + "," + p.T + "," + p.W + "," + p.H + sk + okienko + zwiniete + pusta + Kolo.Jasny; if (n != stan)
            {
                if (stan == "" || jasny != Kolo.Jasny) { jasny = Kolo.Jasny; szklo.Background = Szklo(); szklo.BorderBrush = Kolo.Linia; tytul.Foreground = Kolo.Napis; pusto.Foreground = Kolo.Szary; strzalka.Stroke = Kolo.Mieta; zwin.Background = Kolo.TloProgram; zwin.BorderBrush = Kolo.Linia; szklo.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = Kolo.Jasny ? 0.25 : 0.5, Color = Kolo.Jasny ? Color.FromRgb(0x5A, 0x4F, 0x9A) : Colors.Black }; }
                stan = n; gora.Visibility = okienko ? Visibility.Visible : Visibility.Collapsed; pusto.Visibility = pusta && !zwiniete ? Visibility.Visible : Visibility.Collapsed; strzalka.Data = Geometry.Parse(zwiniete ? "M0,7 L6,1 L12,7" : "M0,1 L6,7 L12,1"); zwin.ToolTip = Listwa.Dymek(Tr(zwiniete ? "Pokaż widżety" : "Schowaj widżety")); System.Windows.Automation.AutomationProperties.SetName(zwin, Tr(zwiniete ? "Pokaż widżety" : "Schowaj widżety"));
                double w = p.W / sk + 2 * Cien, h = (zwiniete ? Okno.GoraW : p.H / sk) + 2 * Cien; Width = w; Height = h; int c = (int)Math.Round(Cien * sk); Przestrzen.PrzestawSwoje(ja, p.L - c, p.T - c, (int)Math.Round(w * sk), (int)Math.Round(h * sk));
            }
            if (!IsVisible) Show();
        }
        internal static Brush Szklo() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var (p, k) in Kolo.Jasny ? new[] { (0.0, 0xF2FFFFFFu), (0.3, 0xD9F3EFFFu), (1.0, 0xD9E3DBF7u) } : new[] { (0.0, 0xCC4A4E86u), (0.3, 0xCC23264Fu), (1.0, 0xD915172Fu) }) g.GradientStops.Add(new GradientStop(((SolidColorBrush)Kolo.B(k)).Color, p)); g.Freeze(); return g; }
        internal void Pod(IntPtr widzet, bool uparty) { if (!Przestrzen.Nad(widzet, ja)) Przestrzen.PodOkno(ja, widzet, uparty); }
    }

    // ustawianie: ramkę przeciąga się całą, a za kropki w rogach zmienia jej wielkość; widżety układają się na bieżąco
    sealed class UstawianieMiejsca : Window
    {
        readonly Okno o; readonly Canvas c = new Canvas(); readonly Rectangle ramka = new Rectangle { RadiusX = 26, RadiusY = 26, StrokeThickness = 2.5, StrokeDashArray = new DoubleCollection { 4, 3 }, Cursor = Cursors.SizeAll }; readonly Ellipse[] rogi = new Ellipse[4]; readonly StackPanel gora = new StackPanel { Orientation = Orientation.Horizontal }; readonly Border opis; readonly Button[] wyglady = new Button[3];
        int lapie = -1; Point chwyt; Przestrzen.Prostokat start; bool koniec;
        internal UstawianieMiejsca(Okno o)
        {
            this.o = o; Title = "Velivo Orbit – ustawianie miejsca na widżety"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; FontFamily = Kolo.Czcionka; WindowStartupLocation = WindowStartupLocation.Manual; Content = c; var h = new WindowInteropHelper(this).EnsureHandle(); Przestrzen.ZwykleOkno(h); var e0 = o.P.Ekran(); double s = o.P.Skala; Width = e0.W / s; Height = e0.H / s; Przestrzen.PrzestawSwoje(h, e0.L, e0.T, e0.W, e0.H);
            ramka.Stroke = Kolo.Mieta; ramka.Fill = Kolo.B(0x245FE3C0); c.Children.Add(ramka); Lap(ramka, 4); for (int i = 0; i < 4; i++) { rogi[i] = new Ellipse { Width = 34, Height = 34, Fill = Kolo.Mieta, Stroke = Kolo.B(0x01000000), StrokeThickness = 9, Cursor = i == 0 || i == 3 ? Cursors.SizeNWSE : Cursors.SizeNESW }; c.Children.Add(rogi[i]); Lap(rogi[i], i); }
            for (int i = 0; i < 3; i++) { int nr = i + 1; var b = Okno.Przycisk(Tr(new[] { "Widoczne", "Niewidoczne", "Okienko" }[i]), 15, () => { o.UstawWygladMiejsca(nr, false); Postaw(); }, false); b.Margin = new Thickness(0, 0, 6, 0); wyglady[i] = b; gora.Children.Add(b); } var g = Okno.Przycisk(Tr("Gotowe"), 15, Close, true); g.Margin = new Thickness(12, 0, 0, 0); gora.Children.Add(g); c.Children.Add(gora);
            opis = new Border { CornerRadius = new CornerRadius(16), Background = Kolo.TloDymka, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1), Padding = new Thickness(16, 5, 16, 6), IsHitTestVisible = false, Child = Kolo.T(Tr("Przeciągnij ramkę. Za kropki zmienisz jej wielkość"), 14) }; c.Children.Add(opis);
            PreviewKeyDown += (a, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter && !(e.OriginalSource is Button)) { e.Handled = true; Close(); } }; Deactivated += (a, e) => Dispatcher.BeginInvoke(new Action(() => { if (!koniec) Close(); })); Closing += (a, e) => koniec = true; Loaded += (a, e) => { Postaw(); g.Focus(); };
        }
        void Lap(Shape x, int co)
        {
            x.MouseLeftButtonDown += (s, e) => { chwyt = Przestrzen.Mysz(); start = o.PoleWidzetow(); lapie = x.CaptureMouse() ? co : -1; e.Handled = true; }; x.MouseLeftButtonUp += (s, e) => { x.ReleaseMouseCapture(); }; x.LostMouseCapture += (s, e) => lapie = -1;
            x.MouseMove += (s, e) => { if (lapie == co) { var m = Przestrzen.Mysz(); Zmien(co, m.X - chwyt.X, m.Y - chwyt.Y, start); } };
        }
        // co: 0 lewy górny, 1 prawy górny, 2 lewy dolny, 3 prawy dolny róg, 4 całość; przeciwny róg stoi w miejscu
        internal void Zmien(int co, double dx, double dy, Przestrzen.Prostokat p)
        {
            double l = p.L, t = p.T, r = p.R, b = p.B, sz = 90 * o.P.Skala, wy = 90 * o.P.Skala; var e = o.P.Ekran(); if (co == 4) { l += dx; t += dy; r += dx; b += dy; } else { if (co % 2 == 0) l = Math.Max(e.L, Math.Min(l + dx, r - sz)); else r = Math.Min(e.R, Math.Max(r + dx, l + sz)); if (co < 2) t = Math.Max(e.T, Math.Min(t + dy, b - wy)); else b = Math.Min(o.P.LiniaSterow, Math.Max(b + dy, t + wy)); }
            o.NowePole(l, t, r - l, b - t); Postaw();
        }
        void Postaw()
        {
            var e = o.P.Ekran(); double s = o.P.Skala; var p = o.PoleWidzetow(); double l = (p.L - e.L) / s, t = (p.T - e.T) / s, w = p.W / s, h = p.H / s, dol = (o.P.LiniaSterow - e.T) / s; void K(UIElement x, double a, double b) { Canvas.SetLeft(x, a); Canvas.SetTop(x, b); } ramka.Width = w; ramka.Height = h; K(ramka, l, t); for (int i = 0; i < 4; i++) K(rogi[i], l + (i % 2) * w - 17, t + (i / 2) * h - 17);
            for (int i = 0; i < 3; i++) wyglady[i].BorderBrush = o.U.WidzetyWyglad == i + 1 ? Kolo.Mieta : Kolo.Linia; gora.Measure(new Size(9999, 99)); opis.Measure(new Size(9999, 99)); double gw = gora.DesiredSize.Width, gh = gora.DesiredSize.Height, oh = opis.DesiredSize.Height, razem = gh + oh + 10, y = t - razem - 22; if (y < 6) y = t + h + 22; if (y + razem > dol) y = Math.Max(6, t + 30);
            double X(double sz) => Math.Max(8, Math.Min(Width - sz - 8, l + (w - sz) / 2)); K(opis, X(opis.DesiredSize.Width), y); K(gora, X(gw), y + oh + 10);
        }
    }
}
