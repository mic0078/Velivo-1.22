using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🪟 żywy obraz okna rysowany przez samego Windows (DWM) na karcie graficznej: tyle klatek, ile daje program, bez kopiowania w Orbicie
    sealed class Miniatura
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Pole { internal int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Ustawienia { internal uint Co; internal Pole Dokad, Skad; internal byte Krycie; internal int Widac, SamaTresc; }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr gdzie, IntPtr czego, out IntPtr m);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr m);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr m, ref Ustawienia u);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Pole p);
        IntPtr m; string byly = ""; internal bool Jest => m != IntPtr.Zero;
        internal Miniatura(IntPtr gdzie, IntPtr czego) { if (DwmRegisterThumbnail(gdzie, czego, out m) != 0) m = IntPtr.Zero; }
        internal void Ustaw(Pole p, byte krycie, bool widac)
        {
            var n = p.L + "," + p.T + "," + p.R + "," + p.B + "," + krycie + widac; if (!Jest || n == byly) return; byly = n;
            var u = new Ustawienia { Co = 0x1 | 0x4 | 0x8 | 0x10, Dokad = p, Krycie = krycie, Widac = widac ? 1 : 0, SamaTresc = 1 }; DwmUpdateThumbnailProperties(m, ref u);
        }
        internal void Koniec() { if (Jest) DwmUnregisterThumbnail(m); m = IntPtr.Zero; }
        // kształt treści programu (szerokość przez wysokość)
        internal static double Ksztalt(IntPtr h) => GetClientRect(h, out var p) && p.R > 40 && p.B > 40 ? Math.Max(1.1, Math.Min(2.4, (double)p.R / p.B)) : 16 / 9.0;
    }

    // 📌 małe okna w rogach Kosmosu (właściciel 2026-12-25, wybór „z paskiem”): program zostaje pełnej wielkości pod Kosmosem i działa dalej, a w rogu widać jego żywy obraz z paskiem: przywróć, zwiń, zamknij.
    // Kliknięcie obrazu też przywraca program. Na planetach i nad innymi programami to samo okno jest osobnym małym oknem Windows na wierzchu (OknoRogu; wybór w Ustawieniach)
    // własne miejsce małego okna: X i Y to część wolnego miejsca (0 = lewo albo góra, 1 = prawo albo dół), więc pasuje do każdego ekranu; puste = zostaje w rogu. W = szerokość, 0 = zwykła. Wlasne = false: na razie jak na początku, ale pamiętane
    public sealed class MiejsceOkna { public double? X { get; set; } public double? Y { get; set; } public double W { get; set; } public bool Wlasne { get; set; } }

    sealed partial class Okno
    {
        internal const int LewyGorny = 0, LewyDolny = 1, PrawyDolny = 2, PrawyGorny = 3; internal static readonly string[] NazwyRogow = { "Lewy górny", "Lewy dolny", "Prawy dolny", "Prawy górny" };
        internal sealed class MaleOkno { internal IntPtr H; internal DockPanel Pasek; internal Border Rama; internal FrameworkElement Obszar; internal Miniatura Obraz; internal TextBlock Nazwa; internal double Ksztalt; }
        readonly Dictionary<int, IntPtr> rogi = new Dictionary<int, IntPtr>(); readonly Dictionary<int, MaleOkno> maleOkna = new Dictionary<int, MaleOkno>(); DateTime rogiCzekaj;   // po powrocie z pulpitu Windows okna dopiero się rozwijają
        internal const string ZnakPowieksz = "M5,10 V5 H10 M19,14 V19 H14 M5,5 L11,11 M19,19 L13,13"; const double PasekM = 34, BrzegM = 6;
        internal bool WRogu(IntPtr h) => rogi.ContainsValue(h); internal string KtoWRogu(int nr) => rogi.TryGetValue(nr, out var h) && Win.Widoczne(h) ? Win.Tytul(h) : null;

        // przycisk w oprawie programu; gdy w tym rogu ktoś stoi, okna zamieniają się miejscami: tamto idzie tam, skąd przyszło to (także gdy było już otwarte na cały ekran), albo do innego wolnego rogu. Zwija się dopiero, gdy wszystkie rogi są zajęte
        readonly Dictionary<IntPtr, int> ostatniRog = new Dictionary<IntPtr, int>();
        internal void DoRogu(IntPtr h, int nr)
        {
            Dzwiek.Graj("powrot"); foreach (var x in ostatniRog.Keys.Where(x => !Win.Jest(x)).ToList()) ostatniRog.Remove(x); if (rogi.TryGetValue(nr, out var byl) && byl == h) byl = IntPtr.Zero; foreach (var k in rogi.Where(x => x.Value == h).Select(x => x.Key).ToList()) rogi.Remove(k); rogi[nr] = h;
            if (byl != IntPtr.Zero) { int skad = ostatniRog.TryGetValue(h, out var s) ? s : -1; var wolne = Enumerable.Range(0, NazwyRogow.Length).Where(x => !rogi.ContainsKey(x)).OrderBy(x => x == skad ? 0 : 1).ToList(); if (wolne.Count > 0) rogi[wolne[0]] = byl; else { Win.Zwin(byl); PoZwinieciu(byl); } }
            ZapamietajRogi(); PilnujStale(); Win.Uchyl(h); if (naZywo.Contains(h)) Koniec(h); Odslon(true);
            ThreadPool.QueueUserWorkItem(_ => { try { var p = Podglad.Zlap(h, 220); if (p != null) { var o = Podglad.Obraz(p, 220); Dispatcher.BeginInvoke(new Action(() => pamiecOkien[h] = o)); } } catch (Exception ex) { Dziennik.Blad(ex, "obraz okna"); } });
            var drugi = przestrzen?.Rozlacz(h) ?? IntPtr.Zero; if (drugi == IntPtr.Zero) DoKregow(); else IdzDo(drugi); RysujRogi(); PokazZwiniete(true);
            if (w.T == Typ.Srodek && drugi == IntPtr.Zero && pole.ActualWidth > 10) foreach (var x in rogi.Where(x => (x.Value == h || x.Value == byl) && GdzieWRogu(x.Key, Miniatura.Ksztalt(x.Value)).IsEmpty).ToList()) { ZRogu(x.Key); Win.Zwin(x.Value); PoZwinieciu(x.Value); Powiedz(Tr("W tym rogu brakuje miejsca. Program krąży na orbicie")); }
        }
        void ZapamietajRogi() { foreach (var x in rogi) ostatniRog[x.Value] = x.Key; }
        void ZRogu(int nr) { rogi.Remove(nr); if (rogi.Count == 0) Odslon(naZywo.Count > 0); RysujRogi(); UstawOknaRogow(); }
        // przeciągnięte do innego rogu; gdy ktoś tam jest, zamieniają się miejscami
        internal void PrzestawRog(int z, int na) { if (z != na && rogi.TryGetValue(z, out var h)) { if (rogi.TryGetValue(na, out var inny)) rogi[z] = inny; else rogi.Remove(z); rogi[na] = h; ZapamietajRogi(); } NowoRogi(); }
        internal void NowoRogi() { oknaRogow.Clear(); RysujRogi(); UstawOknaRogow(); }

        // ---------- poza środkiem Kosmosu ----------
        readonly Dictionary<int, OknoRogu> oknaRogow = new Dictionary<int, OknoRogu>(); System.Windows.Threading.DispatcherTimer rogZ;
        void PilnujStale() { if (rogZ == null) { rogZ = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; rogZ.Tick += Dziennik.Pewnie(() => { if (rogi.Count == 0 || zamyka) rogZ.Stop(); PilnujRogow(); UstawOknaRogow(); }); } rogZ.Start(); }
        // osobne okna tylko tam, gdzie nie widać tych z Kosmosu: planety, listy i inne programy; nie nad grą na całym ekranie i nie na pulpicie Windows
        void UstawOknaRogow()
        {
            if (ruszaMale) return; if (ustawiaRogi) { rogiJeszcze = true; return; }
            ustawiaRogi = true; try { int n = 0; do { rogiJeszcze = false; UstawOknaTeraz(); } while (rogiJeszcze && ++n < 4); } finally { ustawiaRogi = false; }
        }
        // pokazanie i zamknięcie okna potrafi wywołać tę samą funkcję jeszcze raz, w środku pierwszej (Windows zgłasza zmianę okna na wierzchu). Robiły się wtedy kopie, których nikt nie pamiętał i nie dało się ich zamknąć (właściciel 2026-12-25):
        // drugi raz czeka na koniec pierwszego, a każde okno spoza spisu jest zamykane
        bool ustawiaRogi, rogiJeszcze;
        void UstawOknaTeraz()
        {
            bool nowe = false, wolno = U.RogiWszedzie && !zamyka && !naPulpicieW && przestrzen != null && powitanie == null && !(WidacKosmos && w.T == Typ.Srodek) && WindowState != WindowState.Minimized && !Przestrzen.CudzyPelnyEkran(); var b = przestrzen?.Biezacy ?? IntPtr.Zero;
            foreach (var x in oknaRogow.Where(x => !wolno || !rogi.TryGetValue(x.Key, out var h) || h != x.Value.H || h == b || !Win.Widoczne(h) || !Pulpit.Tutaj(h) || Math.Abs(Miniatura.Ksztalt(h) - x.Value.Ksztalt) > 0.03 || Math.Abs(x.Value.Bok - BokTu) > 1).ToList()) oknaRogow.Remove(x.Key); foreach (var x in Application.Current.Windows.OfType<OknoRogu>().Where(x => !oknaRogow.ContainsValue(x)).ToList()) x.Close(); if (!wolno) return;
            foreach (var x in rogi.Where(x => x.Value != b && !oknaRogow.ContainsKey(x.Key) && Win.Widoczne(x.Value) && Pulpit.Tutaj(x.Value)).ToList()) { var n = oknaRogow[x.Key] = new OknoRogu(this, x.Key, x.Value, przestrzen.Skala, przestrzen.Ekran(), BokTu); n.Show(); nowe = true; } foreach (var x in oknaRogow.Values.ToList()) x.Odswiez(); if (nowe && kokpitTu && U.Kokpit == Osobne) RysujKokpit();
        }

        internal static double WysokoscM(double s, double ksztalt) => PasekM + (s - 2 * BrzegM) / ksztalt + BrzegM;
        // miejsce małego okna; pusty = nie ma go w tym rogu. Szerokość jest jedna dla wszystkich rogów (właściciel 2026-12-25): największa, która mieści się w każdym i nie dotyka żadnej planety (ani jej drogi, gdy planety krążą)
        Rect MiejsceWRogu(int nr, double ksztalt)
        {
            double W = pole.ActualWidth, H = pole.ActualHeight; var kule = pole.Children.OfType<Kolo>().Where(k => k.Miejsce != null).Select(k => (p: k.Srodek, r: k.D / 2)).ToList();
            if (KuleKraza && tarczaZ != null) for (int i = 0; i < 240; i++) { double a = i * Math.PI / 120; kule.Add((new Point(srodekTarczy.X + tarczaZ.Rx * Math.Cos(a), srodekTarczy.Y + tarczaZ.Ry * Math.Sin(a)), tarczaZ.R)); }
            Rect R(int n, double s, double ks) => WRogu(n, s, ks, W, H, BokKosmosu);
            double Najwiecej(int n, double ks)
            {
                for (double s = Math.Min(360, W * 0.2); s >= 150; s -= 4) { var r = R(n, s, ks); if (r.Top >= 4 && kule.All(k => { double dx = k.p.X - Math.Max(r.Left, Math.Min(r.Right, k.p.X)), dy = k.p.Y - Math.Max(r.Top, Math.Min(r.Bottom, k.p.Y)); return dx * dx + dy * dy >= (k.r + 6) * (k.r + 6); })) return s; }
                return 0;
            }
            double ile = Najwiecej(nr, ksztalt); if (ile == 0) return Rect.Empty;
            for (int n = 0; n < NazwyRogow.Length; n++) if (n != nr) { double s = Najwiecej(n, rogi.TryGetValue(n, out var h) ? Miniatura.Ksztalt(h) : 16 / 9.0); if (s > 0) ile = Math.Min(ile, s); }
            szerRogow = ile; return R(nr, ile, ksztalt);
        }
        // pasek i miejsce na obraz - to samo w Kosmosie i w osobnym oknie
        internal MaleOkno ZbudujMale(int nr, IntPtr h, double ks, double rog, double szer)
        {
            var m = new MaleOkno { H = h, Ksztalt = ks, Nazwa = Kolo.T(Win.Tytul(h), 13.5) }; m.Nazwa.HorizontalAlignment = HorizontalAlignment.Left; m.Nazwa.TextAlignment = TextAlignment.Left; var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(PasekM) }); g.RowDefinitions.Add(new RowDefinition());
            var pas = new DockPanel { Margin = new Thickness(10, 0, 4, 0), LastChildFill = true }; void P(object znak, string opis, Action a) { var k = new Kolo(szer < 230 ? 24 : 26, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(szer < 230 ? 2 : 4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Listwa.Dymek(opis) }; k.Content = znak; System.Windows.Automation.AutomationProperties.SetName(k, opis); k.Click += (s, e) => a(); DockPanel.SetDock(k, Dock.Right); pas.Children.Add(k); }
            Path Znak(string d, Brush b) => new Path { Data = Geometry.Parse(d), Stroke = b, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 13, Height = 13, Stretch = Stretch.Uniform };
            P(Znak("M0,0 L9,9 M9,0 L0,9", Kolo.Napis), Tr("Zamknij ten program"), () => Win.Zamknij(new[] { h })); P(Oprawa.ZnakZwin(), Tr("Zwiń na orbitę"), () => { ZRogu(nr); Dzwiek.Graj("powrot"); Win.Zwin(h); PoZwinieciu(h); }); P(Znak(ZnakPowieksz, Kolo.Mieta), Tr("Przywróć do normalnej wielkości"), () => ZRoguNaEkran(nr));
            P(Znak(ZnakWielkosc, Kolo.Napis), Tr("Większe albo mniejsze"), () => InnaWielkosc(nr)); if (U.MaleMiejsca.TryGetValue(nr.ToString(), out var moje)) P(Znak(ZnakNaMiejsce, Kolo.Napis), Tr(moje.Wlasne ? "Miejsce i wielkość jak na początku" : "Moje miejsce i wielkość"), () => { moje.Wlasne = !moje.Wlasne; Zapisz(); Dzwiek.Graj("powrot"); NowoRogi(); });
            var zn = new Image { Width = 18, Height = 18, Margin = new Thickness(0, 0, 7, 0) }; RenderOptions.SetBitmapScalingMode(zn, BitmapScalingMode.HighQuality); zn.Source = IkonaProgramu(Win.Program(h), i => zn.Source = i); DockPanel.SetDock(zn, Dock.Left); pas.Children.Add(zn); pas.Children.Add(new Przewijany(m.Nazwa) { VerticalAlignment = VerticalAlignment.Center }); g.Children.Add(pas);
            // pod żywym obrazem ostatnie zdjęcie okna - widać je, zanim Windows zacznie rysować
            pamiecOkien.TryGetValue(h, out var zdj); var ob = new Border { Margin = new Thickness(BrzegM, 0, BrzegM, BrzegM), Cursor = System.Windows.Input.Cursors.Hand, Background = zdj == null ? Kolo.TloPola : new ImageBrush(zdj) { Stretch = Stretch.UniformToFill }, ToolTip = Listwa.Dymek(Tr("Kliknij, żeby przywrócić")) }; Grid.SetRow(ob, 1); g.Children.Add(ob); m.Obszar = ob; ob.MouseLeftButtonUp += (s, e) => { e.Handled = true; ZRoguNaEkran(nr); };
            m.Rama = new Border { CornerRadius = new CornerRadius(rog), BorderThickness = new Thickness(2), BorderBrush = Oprawa.Obwod, Background = Kolo.TloDymka, Child = g }; m.Pasek = pas; pas.Background = Brushes.Transparent; pas.Cursor = System.Windows.Input.Cursors.SizeAll; pas.ToolTip = Listwa.Dymek(Tr("Przeciągnij, gdzie chcesz. Za brzeg zmienisz wielkość")); return m;
        }
        void RysujRogi() { if (ruszaMale) return; RysujRogiTeraz(); RysujKokpit(); PodpisObok(); }
        // podpis w prawym dolnym rogu odsuwa się w lewo, gdy stoi tam małe okno
        void PodpisObok()
        {
            double W = pole.ActualWidth, H = pole.ActualHeight, x = maleOkna.Values.Select(m => new Rect(Canvas.GetLeft(m.Rama), Canvas.GetTop(m.Rama), m.Rama.Width, m.Rama.Height)).Where(r => r.Bottom > H - 26 && r.Right > W - podpis.ActualWidth - 14).Select(r => r.X).DefaultIfEmpty(W).Min();
            var z = new Thickness(0, 0, W - x + 10, Pasek.Wys + 4); if (podpis.Margin != z) podpis.Margin = z;
        }
        void RysujRogiTeraz()
        {
            foreach (var m in maleOkna.Values) { m.Obraz?.Koniec(); pole.Children.Remove(m.Rama); } maleOkna.Clear(); if (w.T != Typ.Srodek || zamyka || tarczaZ == null || pole.ActualWidth < 10) return;
            foreach (var x in rogi.ToList())
            {
                var h = x.Value; int nr = x.Key; if (!Pulpit.Tutaj(h)) continue; double ks = Miniatura.Ksztalt(h); var r = GdzieWRogu(nr, ks); if (r.IsEmpty) continue;
                var m = maleOkna[nr] = ZbudujMale(nr, h, ks, 18, r.Width); m.Rama.Width = r.Width; m.Rama.Height = r.Height; Canvas.SetLeft(m.Rama, r.X); Canvas.SetTop(m.Rama, r.Y); Panel.SetZIndex(m.Rama, 30); pole.Children.Add(m.Rama); m.Obraz = new Miniatura(new WindowInteropHelper(this).Handle, h);
                Ruchome(m, nr, new Scena { Obszar = ObszarKosmosu(), Skala = () => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1, Domyslne = n => WRogu(n, szerRogow > 0 ? szerRogow : 190, ks, pole.ActualWidth, pole.ActualHeight, BokKosmosu), Gdzie = () => new Rect(Canvas.GetLeft(m.Rama), Canvas.GetTop(m.Rama), m.Rama.Width, m.Rama.Height), Inne = () => maleOkna.Where(y => y.Key != nr).ToDictionary(y => y.Key, y => (new Rect(Canvas.GetLeft(y.Value.Rama), Canvas.GetTop(y.Value.Rama), y.Value.Rama.Width, y.Value.Rama.Height), y.Value)), Ustaw = g => { m.Rama.Width = g.Width; m.Rama.Height = g.Height; Canvas.SetLeft(m.Rama, g.X); Canvas.SetTop(m.Rama, g.Y); pole.UpdateLayout(); UstawMiniatury(); } });
            }
            if (maleOkna.Count > 0) { pole.UpdateLayout(); UstawMiniatury(); }
        }
        bool PodSzybkimi(FrameworkElement e) { if (!SzybkieWidac) return false; var g = (Grid)szybkiRzad.Parent; szybkiRzad.UpdateLayout(); var a = new Rect(szybkiRzad.TranslatePoint(new Point(0, 0), g), szybkiRzad.RenderSize); a.Intersect(new Rect(e.TranslatePoint(new Point(0, 0), g), e.RenderSize)); return !a.IsEmpty; }
        void ZRoguNaEkran(int nr) { if (!rogi.TryGetValue(nr, out var h)) return; ZRogu(nr); IdzDo(h); }
        void PoZwinieciu(IntPtr h) { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; int ile = 0; t.Tick += (s, e) => { if (Win.Zwiniete(h) || ++ile > 7) t.Stop(); PokazZwiniete(false); }; t.Start(); }

        // obraz z Windows leży nad wszystkim w tym oknie: pod menu przygasa razem z Kosmosem, a gdy w tym rogu stoi coś innego (wyniki szukania, litery), znika
        void UstawMiniatury()
        {
            if (maleOkna.Count == 0) return; bool kosmos = WidacKosmos && w.T == Typ.Srodek && powitanie == null, menu = nakladka.Visibility == Visibility.Visible; var sk = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
            foreach (var x in maleOkna)
            {
                var m = x.Value; if (m.Obraz == null || !IsAncestorOf(m.Obszar)) continue; var a = m.Obszar.TranslatePoint(new Point(0, 0), this); var b = m.Obszar.TranslatePoint(new Point(m.Obszar.ActualWidth, m.Obszar.ActualHeight), this);
                m.Obraz.Ustaw(new Miniatura.Pole { L = (int)Math.Round(a.X * sk.M11), T = (int)Math.Round(a.Y * sk.M22), R = (int)Math.Round(b.X * sk.M11), B = (int)Math.Round(b.Y * sk.M22) }, (byte)(menu ? 60 : 255), kosmos && litery == null && !PodSzybkimi(m.Rama) && !(x.Key == LewyDolny && wynikiR.Visibility == Visibility.Visible));
            }
        }
        // co sekundę i po zmianie programu na wierzchu: zamknięte, zwinięte albo przywrócone okno zwalnia róg
        void PilnujRogow()
        {
            if (rogi.Count == 0 || naPulpicieW || DateTime.Now < rogiCzekaj) return; var b = przestrzen?.Biezacy ?? IntPtr.Zero; var precz = rogi.Where(x => x.Value == b || !Win.Widoczne(x.Value)).Select(x => x.Key).ToList(); foreach (var k in precz) rogi.Remove(k);
            if (precz.Count > 0) { if (rogi.Count == 0) Odslon(naZywo.Count > 0); RysujRogi(); PokazZwiniete(false); return; }
            foreach (var m in maleOkna.Values) { var t = Win.Tytul(m.H); if (m.Nazwa.Text != t) m.Nazwa.Text = t; } if (maleOkna.Values.Any(m => Math.Abs(Miniatura.Ksztalt(m.H) - m.Ksztalt) > 0.03)) RysujRogi(); else UstawMiniatury();
        }
    }

    // małe okno nad planetami i innymi programami: zawsze na wierzchu, nie zabiera klawiatury. Rozmiar ten sam co w Kosmosie
    sealed class OknoRogu : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr r, bool rysuj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int w, int h);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int ile);
        readonly Okno.MaleOkno m; readonly double sk; IntPtr ja; internal IntPtr H => m.H; internal double Ksztalt => m.Ksztalt; internal Okno.MaleOkno M => m; internal Rect Gdzie { get; private set; } internal readonly double Bok;   // tyle zajmuje z boku kokpit

        internal OknoRogu(Okno o, int nr, IntPtr h, double skala, Przestrzen.Prostokat ekran, double bok)
        {
            Bok = bok;             sk = skala; Title = "Velivo Orbit – małe okno"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; FontFamily = Kolo.Czcionka; Foreground = Kolo.Napis; Background = Kolo.Jasny ? Brushes.White : Kolo.B(0xFF15172A);
            double W = ekran.W / skala, H = ekran.H / skala, ks = Miniatura.Ksztalt(h), w = o.SzerRogow > 0 ? o.SzerRogow : Math.Max(190, Math.Min(360, W * 0.17)); var obszar = new Rect(8 + bok, 8, W - 16 - 2 * bok, H - Pasek.Wys - 16);
            Rect Domyslne(int n) { double wy = Okno.WysokoscM(w, ks); return new Rect(n >= Okno.PrawyDolny ? W - w - (bok > 0 ? bok + 8 : 24) : bok > 0 ? bok + 8 : 24, n == Okno.LewyGorny || n == Okno.PrawyGorny ? 60 : H - Pasek.Wys - 22 - wy, w, wy); }
            Gdzie = o.Ulozone(nr, Domyslne(nr), obszar, ks); m = o.ZbudujMale(nr, h, ks, 8, Gdzie.Width); Content = m.Rama; Width = Gdzie.Width; Height = Gdzie.Height;
            int P(double x) => (int)Math.Round(x * skala); bool samZaokragla = false;
            // Windows 11 zaokrągla sam i gładko, starszy dostaje wycinek
            void Postaw(Rect g) { Gdzie = g; SetWindowPos(ja, new IntPtr(-1), ekran.L + P(g.X), ekran.T + P(g.Y), P(g.Width), P(g.Height), 0x10); if (!samZaokragla) SetWindowRgn(ja, CreateRoundRectRgn(0, 0, P(g.Width) + 1, P(g.Height) + 1, P(16), P(16)), true); }
            SourceInitialized += (s, e) =>
            {
                ja = new WindowInteropHelper(this).Handle; Przestrzen.ZwykleOkno(ja); SetWindowLong(ja, -20, GetWindowLong(ja, -20) | 0x08000000 | 0x80);
                int okragle = 2; try { samZaokragla = DwmSetWindowAttribute(ja, 33, ref okragle, 4) == 0; } catch (DllNotFoundException) { } Postaw(Gdzie);
                m.Obraz = new Miniatura(ja, h);
            };
            Loaded += (s, e) => Odswiez(); Closed += (s, e) => m.Obraz?.Koniec();
            o.Ruchome(m, nr, new Okno.Scena { Obszar = obszar, Skala = () => skala, Domyslne = Domyslne, Gdzie = () => Gdzie, Inne = () => o.InneOkna(nr), Ustaw = g => { Postaw(g); UpdateLayout(); Odswiez(); } });
        }
        internal void Odswiez()
        {
            if (ja == IntPtr.Zero || !IsLoaded) return; var t = Win.Tytul(m.H); if (m.Nazwa.Text != t) m.Nazwa.Text = t; var a = m.Obszar.TranslatePoint(new Point(0, 0), this); var b = m.Obszar.TranslatePoint(new Point(m.Obszar.ActualWidth, m.Obszar.ActualHeight), this);
            m.Obraz?.Ustaw(new Miniatura.Pole { L = (int)Math.Round(a.X * sk), T = (int)Math.Round(a.Y * sk), R = (int)Math.Round(b.X * sk), B = (int)Math.Round(b.Y * sk) }, 255, true);
            // oprawa programu, który właśnie wszedł, też jest „na wierzchu” - wracamy nad nią
            foreach (var x in Application.Current.Windows.OfType<Window>()) if ((x is Oprawa || x is Listwa) && x.IsVisible && Przestrzen.Nad(new WindowInteropHelper(x).Handle, ja)) { SetWindowPos(ja, new IntPtr(-1), 0, 0, 0, 0, 0x13); break; }
        }
    }
}
