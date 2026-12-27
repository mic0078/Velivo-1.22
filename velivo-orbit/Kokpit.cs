using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🚀 kokpit statku po bokach Kosmosu (pomysł właściciela 2026-12-25, zbudowane wszystkie trzy): burty, osobne wskaźniki, lekkie szyny.
    // Każdy kokpit ma swój wybór wskaźników, ich miejsca i wielkość. Gdy Kosmosu nie widać, nic nie jest mierzone ani rysowane
    sealed partial class Okno
    {
        internal static readonly string[] Kokpity = { "bez kokpitu", "burty statku", "osobne wskaźniki", "lekkie szyny" };
        const int Burty = 1, Osobne = 2, Szyny = 3; const double BurtaNaj = 330, BurtaMin = 150;
        readonly List<Wskaznik> wskazniki = new List<Wskaznik>(); readonly List<BokKokpitu> boki = new List<BokKokpitu>(); readonly Dictionary<string, StanWskaznika> stanyKokpitu = new Dictionary<string, StanWskaznika>(); Takt kokpitZ; readonly System.Diagnostics.Stopwatch kokpitCzas = System.Diagnostics.Stopwatch.StartNew(); double kokpitPoprz; bool ruszaKokpit, kokpitTu;   // kokpitTu: na tym widoku jest kokpit (Kosmos, planeta albo folder, gdzie nie robi się przez to ciasno)

        // ile z każdej strony oddają planety; na małym oknie kokpitu nie ma
        double BokKosmosu => U.Kokpit == 0 || !MiejsceNaUklad || U.Kokpit == Osobne ? 0 : U.Kokpit == Burty ? Math.Max(BurtaMin * 0.8, Math.Min(U.KokpitSzer, pole.ActualWidth * 0.2)) : Math.Max(118, Math.Min(150, pole.ActualWidth * 0.082));
        static readonly string[] Lewe = { "ram", "cpu", "gpu", "bat" };
        List<string> WszystkieWskazniki() => Lewe.Where(x => x != "bat" || Pomiary.JestBateria).Concat(Pomiary.Lista.Select(d => "d:" + d.L)).Concat(new[] { "siec", "dzwiek" }).ToList();
        string KluczK(string id) => U.Kokpit + ":" + id;
        bool WidacWskaznik(string id) => !U.KokpitUkryte.Contains(KluczK(id));
        MiejsceWskaznika MojeK(string id) => U.KokpitMiejsca.TryGetValue(KluczK(id), out var m) ? m : null;

        void ZabierzKokpit() { foreach (var x in wskazniki) pole.Children.Remove(x); foreach (var x in boki) pole.Children.Remove(x); wskazniki.Clear(); boki.Clear(); }
        Tarcza tarczaKokpitu;
        double BokTu => kokpitTu && WidacKosmos ? BokKosmosu : 0;   // o ile małe okna odsuwają się od brzegu
        void RysujKokpit()
        {
            if (ruszaKokpit) return; ZabierzKokpit(); if (U.Kokpit == 0 || !kokpitTu || !MiejsceNaUklad || zamyka) { RuszKokpit(); return; }
            double W = pole.ActualWidth, H = pole.ActualHeight, b = BokKosmosu; if (b > 0) foreach (var p in new[] { false, true }) { var x = new BokKokpitu(U.Kokpit, p, U.Kokpit == Szyny ? b - 12 : b, H); Canvas.SetLeft(x, p ? W - x.Width : 0); Canvas.SetTop(x, 0); Panel.SetZIndex(x, 1); pole.Children.Add(x); boki.Add(x); if (U.Kokpit == Burty) ZywaBurta(x, p); }
            var widac = WszystkieWskazniki().Where(WidacWskaznik).ToList(); var miejsca = new List<(string id, Point p, double r, bool prawo)>(); var wolne = widac.Where(x => MojeK(x)?.X == null).ToList(); double S(string id) => Math.Max(0.6, Math.Min(2.2, MojeK(id)?.S ?? 1));
            foreach (var id in widac.Except(wolne)) { var m = MojeK(id); double r = Zwykly(id, W, H) * S(id); var p = new Point(m.X.Value * W, m.Y * H); miejsca.Add((id, new Point(Math.Max(r + 2, Math.Min(W - r - 2, p.X)), Math.Max(r + 2, Math.Min(H - r - 2, p.Y))), r, p.X > W / 2)); }
            if (U.Kokpit == Osobne) UlozOsobne(wolne, miejsca, W, H, S); else foreach (var p in new[] { false, true }) UlozBok(wolne.Where(x => Lewe.Contains(x) != p).ToList(), miejsca, p, b, W, H, S);
            foreach (var (id, p, r, prawo) in miejsca)
            {
                if (!stanyKokpitu.TryGetValue(id, out var st)) st = stanyKokpitu[id] = new StanWskaznika(); var x = new Wskaznik(id, r, U.Kokpit != Szyny, prawo, st) { Srodek = p, Cursor = Cursors.Hand }; Canvas.SetLeft(x, p.X - x.Width / 2); Canvas.SetTop(x, p.Y - x.Height / 2); Panel.SetZIndex(x, 25); System.Windows.Automation.AutomationProperties.SetName(x, Wskaznik.Nazwa(id)); pole.Children.Add(x); wskazniki.Add(x); ZywyWskaznik(x);
            }
            RuszKokpit(); KrokKokpitu(0.001);
        }
        // zwykły promień: burta - część jej szerokości, osobne - część ekranu, szyna - 50 = projekt
        double Zwykly(string id, double W, double H)
        {
            bool dysk = id.StartsWith("d:", StringComparison.Ordinal), duzy = id == "cpu" || id == "siec"; if (U.Kokpit == Burty) return BokKosmosu * (dysk ? 0.16 : duzy ? 0.36 : 0.275);
            if (U.Kokpit == Szyny) return (BokKosmosu - 32) / 118 * 50 * (id == "siec" || id == "dzwiek" ? 0.98 : 1); double u = Math.Max(0.7, Math.Min(1.5, Math.Min(W / 1920, H / 945))); return u * (dysk ? 44 : id == "bat" ? 56 : duzy ? 65 : 51);
        }
        // kolumna przy boku: sama się rozkłada, więc po wyłączeniu wskaźnika nie zostaje dziura
        void UlozBok(List<string> l, List<(string, Point, double, bool)> wynik, bool prawo, double b, double W, double H, Func<string, double> S)
        {
            if (l.Count == 0) return; var rzedy = new List<List<string>>(); foreach (var id in l) { bool d = id.StartsWith("d:", StringComparison.Ordinal); if (U.Kokpit == Burty && d && rzedy.Count > 0 && rzedy.Last().Count == 1 && rzedy.Last()[0].StartsWith("d:", StringComparison.Ordinal)) rzedy.Last().Add(id); else rzedy.Add(new List<string> { id }); }
            // „sieć” jest największa, więc przy burcie stoi tam, gdzie burta jest najszersza - zaraz za dyskami
            double Wys(string id) { double r = Zwykly(id, W, H) * S(id); return U.Kokpit == Burty || id == "siec" || id == "dzwiek" ? 2 * r : (id.StartsWith("d:", StringComparison.Ordinal) ? 52 : 92) * r / 50; }
            var wy = rzedy.Select(r => r.Max(Wys)).ToList(); double suma = wy.Sum(), pole1 = H * (U.Kokpit == Burty ? 0.72 : 0.86), odstep = rzedy.Count < 2 ? 0 : Math.Max(6, Math.Min(U.Kokpit == Burty ? b * 0.16 : 58, (pole1 - suma) / (rzedy.Count - 1))), f = Math.Min(1, (pole1 - odstep * (rzedy.Count - 1)) / suma), y = (H - suma * f - odstep * (rzedy.Count - 1)) / 2;
            for (int i = 0; i < rzedy.Count; i++)
            {
                double h = wy[i] * f, sy = y + h / 2; y += h + odstep; for (int j = 0; j < rzedy[i].Count; j++)
                {
                    var id = rzedy[i][j]; double r = Zwykly(id, W, H) * S(id) * f, x;
                    if (U.Kokpit == Burty) { double g = Math.Min(BokKokpitu.Glebokosc(b, H, sy - r * 0.8), BokKokpitu.Glebokosc(b, H, sy + r * 0.8)); int ile = rzedy[i].Count; r = Math.Max(12, Math.Min(r, (g - 14 - (ile - 1) * 6) / 2 / ile)); x = ile == 1 ? Math.Max(r + 6, g * 0.44) : (j == 0) != prawo ? g * 0.47 - r - 3 : g * 0.47 + r + 3; }
                    else x = 14 + (id == "siec" || id == "dzwiek" ? r : 118 * r / 100);
                    wynik.Add((id, new Point(prawo ? W - x : x, sy), r, prawo));
                }
            }
        }
        // osobne kule: każda ma swój ulubiony róg i staje w najbliższym miejscu, w którym niczego nie dotyka; gdy nigdzie się nie mieści, maleje
        void UlozOsobne(List<string> l, List<(string id, Point p, double r, bool prawo)> wynik, double W, double H, Func<string, double> S)
        {
            var zajete = pole.Children.OfType<Kolo>().Where(k => !k.Srodkowe).Select(k => (p: k.Srodek, r: k.D / 2)).Concat(wynik.Select(x => (x.p, x.r))).ToList(); zajete.Add((srodekTarczy, srSrodka / 2 + 6)); var okna = maleOkna.Values.Select(m => new Rect(Canvas.GetLeft(m.Rama), Canvas.GetTop(m.Rama), m.Rama.Width, m.Rama.Height)).ToList();
            if (w.T != Typ.Srodek && oknaRogow.Count > 0) { var g0 = pole.TranslatePoint(new Point(0, 0), this); okna.AddRange(oknaRogow.Values.Select(x => { var g = x.Gdzie; g.Offset(-g0.X, -g0.Y); return g; })); }   // na planecie małe okna są osobnymi oknami Windows
            var tarczaZ = tarczaKokpitu; if (KuleKraza && tarczaZ != null) for (int i = 0; i < 180; i++) { double a = i * Math.PI / 90; zajete.Add((new Point(srodekTarczy.X + tarczaZ.Rx * Math.Cos(a), srodekTarczy.Y + tarczaZ.Ry * Math.Sin(a)), tarczaZ.R)); }
            double u = Math.Min(W / 1920, H / 945); int nd = 0; var rogiK = new Dictionary<string, Point> { ["cpu"] = new Point(86 * u, 126 * u), ["ram"] = new Point(218 * u, 80 * u), ["gpu"] = new Point(76 * u, 280 * u), ["siec"] = new Point(86 * u, H - 117 * u), ["dzwiek"] = new Point(222 * u, H - 69 * u), ["bat"] = new Point(W - 86 * u, H - 117 * u) };
            foreach (var id in l.OrderByDescending(x => x == "cpu" || x == "siec"))
            {
                double r = Zwykly(id, W, H) * S(id); if (!rogiK.TryGetValue(id, out var ch)) { var d = new[] { new Point(80, 126), new Point(190, 82), new Point(76, 240) }; ch = nd < 3 ? new Point(W - d[nd].X * u, d[nd].Y * u) : new Point(W - 90 * u, H - 90 * u); nd++; }
                for (int proba = 0; proba < 5; proba++, r *= 0.85)
                {
                    bool Wolne(Point p) => zajete.All(z => (z.p - p).Length >= z.r + r + 8) && okna.All(o => { double dx = p.X - Math.Max(o.Left, Math.Min(o.Right, p.X)), dy = p.Y - Math.Max(o.Top, Math.Min(o.Bottom, p.Y)); return dx * dx + dy * dy >= (r + 8) * (r + 8); }); var naj = default(Point?); double od = double.MaxValue;
                    var start = new Point(Math.Max(r + 6, Math.Min(W - r - 6, ch.X)), Math.Max(r + 6, Math.Min(H - r - 6, ch.Y))); if (Wolne(start)) naj = start; else for (double y = r + 6; y <= H - r - 6; y += 16) for (double x = r + 6; x <= W - r - 6; x += 16) { var p = new Point(x, y); double g = (p - start).Length; if (g < od && Wolne(p)) { od = g; naj = p; } }
                    if (naj is Point m) { wynik.Add((id, m, r, m.X > W / 2)); zajete.Add((m, r)); break; }
                }
            }
        }

        // ---------- życie ----------
        int Potrzebne() { int c = WidacMostek ? PomiaryMostka : 0; foreach (var x in wskazniki) c |= x.Id == "cpu" ? Pomiary.Procesor : x.Id == "ram" ? Pomiary.Pamiec : x.Id == "gpu" ? Pomiary.Grafika : x.Id == "bat" ? Pomiary.Bateria : x.Id == "siec" ? Pomiary.Siec : x.Id == "dzwiek" ? Pomiary.Dzwiek : Pomiary.Dyski; return c; }
        // wołane też co sekundę z zegara: po powrocie z programu kokpit rusza sam
        internal void RuszKokpit()
        {
            bool jest = WidacKokpit || WidacMostek; int lampki = 0; foreach (var x in WidoczneLampki()) lampki |= x.Co; RuszLampki(lampki != 0); if (!jest) kokpitZ?.Stop(); DostrojTempo(); Pomiary.Start((jest ? Potrzebne() : 0) | lampki | (WspolnyTakt || jest && !KokpitStoi ? Pomiary.Nasza : 0)); if (!jest) return; if (kokpitZ == null) { kokpitZ = new Takt(OdstepKlatek, () => { if (!WidacKokpit && !WidacMostek) { RuszKokpit(); return; } if (Laduje || WspolnyTakt && !KokpitStoi) return; double t = kokpitCzas.Elapsed.TotalSeconds; KrokKokpitu(Math.Min(0.5, t - kokpitPoprz)); kokpitPoprz = t; }); Pomiary.InneDyski += () => Dispatcher.BeginInvoke(new Action(() => { RysujKokpit(); PokazLampki(); })); }
            kokpitZ.Co = KokpitStoi ? 1000 : OdstepKlatek; if (!kokpitZ.IsEnabled) { kokpitPoprz = kokpitCzas.Elapsed.TotalSeconds; kokpitZ.Start(); }
        }
        // w takcie Kosmosu: ta sama klatka rusza planety, kokpit i lampki
        void KokpitZRuchem()
        {
            double t = kokpitCzas.Elapsed.TotalSeconds; if (kokpitZ != null && kokpitZ.IsEnabled && !KokpitStoi && (WidacKokpit || WidacMostek) && (!BezKarty || t - kokpitPoprz > 0.05)) { KrokKokpitu(Math.Min(0.5, t - kokpitPoprz)); kokpitPoprz = t; }
            if (lampkiZ != null && lampkiZ.IsEnabled && !KokpitStoi && t - lampkiPoprz > 0.08) KrokLampek();
        }
        bool WidacKokpit => wskazniki.Count + boki.Count > 0 && kokpitTu && WidacKosmos && !zamyka && !naPulpicieW;
        // wyłączone animacje Orbita nie zatrzymują kokpitu (właściciel 2026-12-25): Kosmos stoi i nie obciąża słabszego komputera, a kokpit żyje. Ma własny wybór
        // Windows rysuje bez karty graficznej (stary komputer, zdalny pulpit): połowa klatek, bo wtedy każda obciąża procesor
        static bool BezKarty => RenderCapability.Tier >> 16 == 0 || RenderOptions.ProcessRenderMode == System.Windows.Interop.RenderMode.SoftwareOnly;
        bool KokpitStoi => U.KokpitBezRuchu;
        void KrokKokpitu(double dt) { double t = kokpitCzas.Elapsed.TotalSeconds; if (KokpitStoi) dt = 0; foreach (var x in wskazniki) x.Krok(t, dt); foreach (var x in boki) x.Krok(t, KokpitStoi); KrokMostka(t, dt); }

        // ---------- przestawianie i wielkość ----------
        // za środek przestawiasz, za brzeg zmieniasz wielkość; samo kliknięcie otwiera menu z tym samym
        void ZywyWskaznik(Wskaznik x)
        {
            Point od = default(Point), start = x.Srodek; bool ruszyl = false, brzeg = false; double skala = 1; bool dysk = x.Id.StartsWith("d:", StringComparison.Ordinal); x.ToolTip = Listwa.Dymek(Wskaznik.Nazwa(x.Id) + "\n" + Tr(dysk ? "Kliknij: otwórz dysk. Przeciągnij: przestaw. Prawy przycisk: więcej" : "Kliknij: więcej. Przeciągnij: przestaw"));
            bool NaBrzegu(Point p) => x.Kula && (p - new Point(x.R, x.R)).Length > x.R - Math.Max(6, x.R * 0.12);
            x.MouseMove += (s, e) =>
            {
                if (!x.IsMouseCaptured) { x.Cursor = NaBrzegu(e.GetPosition(x)) ? Cursors.SizeAll : Cursors.Hand; return; } e.Handled = true; var p = e.GetPosition(pole); if (!ruszyl && (p - od).Length < 5) return; ruszyl = true; double W = pole.ActualWidth, H = pole.ActualHeight;
                if (brzeg) { skala = Math.Max(0.5, Math.Min(2.5, (p - x.Srodek).Length / x.R)); x.RenderTransform = new ScaleTransform(skala, skala, x.Width / 2, x.Height / 2); return; }
                double w2 = x.Width / 2, h2 = x.Height / 2, nx = start.X + p.X - od.X, ny = start.Y + p.Y - od.Y; double M(double v, IEnumerable<double> cele) { var c = cele.OrderBy(q => Math.Abs(q - v)).FirstOrDefault(); return Math.Abs(c - v) <= 10 ? c : v; }
                nx = M(nx, wskazniki.Where(q => q != x).Select(q => q.Srodek.X).Concat(new[] { w2 + 8, W - w2 - 8 })); ny = M(ny, wskazniki.Where(q => q != x).Select(q => q.Srodek.Y).Concat(new[] { h2 + 8, H - h2 - 8, H / 2 }));
                x.Srodek = new Point(Math.Max(w2 + 2, Math.Min(W - w2 - 2, nx)), Math.Max(h2 + 2, Math.Min(H - h2 - 2, ny))); Canvas.SetLeft(x, x.Srodek.X - w2); Canvas.SetTop(x, x.Srodek.Y - h2);
            };
            x.MouseLeftButtonDown += (s, e) => { e.Handled = true; od = e.GetPosition(pole); start = x.Srodek; brzeg = NaBrzegu(e.GetPosition(x)); ruszyl = false; skala = 1; ruszaKokpit = x.CaptureMouse(); };
            x.MouseLeftButtonUp += (s, e) => { if (!x.IsMouseCaptured) return; e.Handled = true; bool klik = !ruszyl; x.ReleaseMouseCapture(); if (klik && dysk) OtworzDysk(x.Id.Substring(2), x.Srodek); else if (klik) MenuWskaznika(x); };
            x.LostMouseCapture += (s, e) => { ruszaKokpit = false; if (!ruszyl) return; ruszyl = false; Dzwiek.Graj("odlozenie"); ZapamietajWskaznik(x, brzeg ? skala : 1, !brzeg); };
            x.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuWskaznika(x); };
        }
        void ZapamietajWskaznik(Wskaznik x, double razy, bool miejsce)
        {
            var m = MojeK(x.Id) ?? new MiejsceWskaznika(); m.S = Math.Max(0.6, Math.Min(2.2, m.S * razy)); if (miejsce) { m.X = x.Srodek.X / pole.ActualWidth; m.Y = x.Srodek.Y / pole.ActualHeight; } U.KokpitMiejsca[KluczK(x.Id)] = m; Zapisz(); RysujKokpit();
        }
        void ZywaBurta(BokKokpitu x, bool prawo)
        {
            Point od = default(Point); double bylo = 0; bool ruszyl = false, brzeg = false; bool NaBrzegu(Point p) => Math.Abs((prawo ? x.Width - p.X : p.X) - BokKokpitu.Glebokosc(x.Szerokosc, x.Height, p.Y)) < 11;
            void Swieci(bool tak) { if (x.Najechany == tak) return; x.Najechany = tak; x.InvalidateVisual(); }
            x.ToolTip = Listwa.Dymek(Tr("Brzeg burty: przeciągnij, żeby była szersza albo węższa.\nKliknij: więcej"));
            x.MouseMove += (s, e) =>
            {
                if (!x.IsMouseCaptured) { bool n = NaBrzegu(e.GetPosition(x)); x.Cursor = n ? Cursors.SizeWE : Cursors.Hand; Swieci(n); return; } e.Handled = true; double d = e.GetPosition(pole).X - od.X; if (!ruszyl && Math.Abs(d) < 4) return; if (!brzeg) return; ruszyl = true;
                U.KokpitSzer = Math.Max(BurtaMin, Math.Min(Math.Min(BurtaNaj, pole.ActualWidth * 0.2), bylo + (prawo ? -d : d))); foreach (var y in boki) { y.Szerokosc = BokKosmosu; if (y != x || prawo) Canvas.SetLeft(y, boki.IndexOf(y) == 1 ? pole.ActualWidth - y.Width : 0); }
            };
            x.MouseLeave += (s, e) => { if (!x.IsMouseCaptured) Swieci(false); };
            x.MouseLeftButtonDown += (s, e) => { e.Handled = true; od = e.GetPosition(pole); bylo = BokKosmosu; brzeg = NaBrzegu(e.GetPosition(x)); ruszyl = false; ruszaKokpit = x.CaptureMouse(); };
            x.MouseLeftButtonUp += (s, e) => { if (!x.IsMouseCaptured) return; e.Handled = true; bool klik = !ruszyl; x.ReleaseMouseCapture(); if (klik) MenuKokpitu(); };
            x.LostMouseCapture += (s, e) => { ruszaKokpit = false; if (!ruszyl) return; ruszyl = false; Dzwiek.Graj("odlozenie"); Zapisz(); Rysuj(null, false); };
            x.MouseRightButtonUp += (s, e) => { e.Handled = true; MenuKokpitu(); };
        }

        // ---------- menu ----------
        void KragK(string tytul, List<(string t, ImageSource o, Action a)> l) { Krag(Srodek(), tytul, l.Select(x => (x.t, x.a)).ToList(), true, "bez"); int i = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { var x = l[i++]; k.Tresc(x.o, x.t, k.D * 0.48, Math.Max(12, k.D * 0.105), k.D * 0.8); } }
        // ruch kokpitu pod ręką także w jego własnym menu (właściciel 2026-12-24: „czemu nie działają mi animacje burty” - był ustawiony spokojny, a przełącznik stał tylko w Ustawieniach)
        (string, ImageSource, Action) RuchK() => (Tr(U.KokpitBezRuchu ? "Włącz ruch kokpitu" : "Zatrzymaj ruch kokpitu"), Kolo.Rysunek(U.KokpitBezRuchu ? "ruch-graj" : "ruch-stoj"), PrzelaczRuchK);
        void PrzelaczRuchK() { U.KokpitBezRuchu = !U.KokpitBezRuchu; Zapisz(); RuszKokpit(); Rysuj(null, false); Powiedz(Tr(U.KokpitBezRuchu ? "Kokpit stoi, liczby zmieniają się co sekundę" : "Kokpit ożył")); }
        static ImageSource ZnakK(string d, uint b) => PanelWindows.Obraz(d, b);
        const string Plus = "M12,5 V19 M5,12 H19", Minus = "M5,12 H19", NaDruga = "M4,12 H20 M16,8 L20,12 L16,16", Nazad = "M4,4 V10 H10 M4.6,9.5 A8,8 0 1 1 4.5,15", Oko = "M2.5,12 C6,5.5 18,5.5 21.5,12 C18,18.5 6,18.5 2.5,12 Z M4,4 L20,20", Blisko = "M3,12 H9 M6,9 L9,12 L6,15 M21,12 H15 M18,9 L15,12 L18,15", Szerzej = "M9,12 H3 M6,9 L3,12 L6,15 M15,12 H21 M18,9 L21,12 L18,15";
        void MenuWskaznika(Wskaznik x)
        {
            var l = new List<(string, ImageSource, Action)> { (Tr("Większy"), ZnakK(Plus, Ziel), () => ZapamietajWskaznik(x, 1.2, false)), (Tr("Mniejszy"), ZnakK(Minus, Ziel), () => ZapamietajWskaznik(x, 1 / 1.2, false)), (Tr("Na drugą stronę"), ZnakK(NaDruga, Zol), () => { x.Srodek = new Point(pole.ActualWidth - x.Srodek.X, x.Srodek.Y); ZapamietajWskaznik(x, 1, true); }) };
            if (MojeK(x.Id) != null) l.Add((Tr("Jak na początku"), ZnakK(Nazad, Nieb), () => { U.KokpitMiejsca.Remove(KluczK(x.Id)); Zapisz(); RysujKokpit(); })); l.Add((Tr("Schowaj"), ZnakK(Oko, Pom), () => { PokazWskaznik(x.Id, false); Powiedz(Wskaznik.Nazwa(x.Id).TrimEnd(':') + Tr(": schowane. Wróci z „Wskaźniki kokpitu”")); })); l.Add(RuchK()); l.Add((Tr("Wskaźniki kokpitu"), Wskaznik.Obrazek("cpu"), MenuWskaznikow)); l.Add((Tr("Inny kokpit"), Kolo.Rysunek("o-planeta"), WybierzKokpit)); l.Add((Tr("Przywróć domyślny kokpit"), ZnakK(Nazad, Pom), PytajOdNowa)); KragK(Wskaznik.Nazwa(x.Id), l);
        }
        void PokazWskaznik(string id, bool tak) { if (tak) U.KokpitUkryte.Remove(KluczK(id)); else if (WidacWskaznik(id)) U.KokpitUkryte.Add(KluczK(id)); Zapisz(); RysujKokpit(); PokazLampki(); }
        // każdy osobno; menu zostaje otwarte, więc można przełączyć kilka po kolei
        void MenuWskaznikow() { if (U.Kokpit == 0) { WybierzKokpit(); return; } var l = WszystkieWskazniki(); KragK(Tr("Co ma być widać?"), l.Select(id => (Wskaznik.Nazwa(id).TrimEnd(':') + ": " + Tr(WidacWskaznik(id) ? "tak" : "nie"), Wskaznik.Obrazek(id), (Action)(() => { PokazWskaznik(id, !WidacWskaznik(id)); MenuWskaznikow(); }))).ToList()); int i = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { bool jest = WidacWskaznik(l[i++]); k.BorderBrush = jest ? Kolo.Mieta : Kolo.Linia; k.Tag = jest ? 3.0 : 1.0; k.BorderThickness = new Thickness(jest ? 3 : 1); if (k.Content is UIElement u) u.Opacity = jest ? 1 : 0.5; } }
        void UstawKokpit(int i) { U.Kokpit = i; if (i > 0 && U.Lampki == null) U.Lampki = true; Zapisz(); Rysuj(null, false); PokazLampki(); Powiedz(Tr("Kokpit: ") + Tr(Kokpity[i]) + (i > 0 && !MiejsceNaUklad ? Tr(". Pokaże się na większym ekranie") : "")); }
        void WybierzKokpit() { Wybierz(Tr("Jaki kokpit?"), U.Kokpit, Kokpity.Select((n, i) => (Tr(n), (Action)(() => UstawKokpit(i)))).ToList(), "bez"); int j = 0; foreach (var k in nakladka.Children.OfType<Kolo>().ToList()) { k.Tresc(ObrazKokpitu(j), Tr(Kokpity[j]), k.D * 0.5, Math.Max(12, k.D * 0.105), k.D * 0.8); j++; } }
        void MenuKokpitu()
        {
            void Szer(double o) { U.KokpitSzer = Math.Max(BurtaMin, Math.Min(BurtaNaj, BokKosmosu + o)); Zapisz(); Rysuj(null, false); }
            KragK(Tr("Burty statku"), new List<(string, ImageSource, Action)> { (Tr("Szersze"), ZnakK(Szerzej, Ziel), () => Szer(28)), (Tr("Węższe"), ZnakK(Blisko, Ziel), () => Szer(-28)), RuchK(), (Tr("Wskaźniki kokpitu"), Wskaznik.Obrazek("cpu"), MenuWskaznikow), (Tr("Inny kokpit"), Kolo.Rysunek("o-planeta"), WybierzKokpit), (Tr("Przywróć domyślny kokpit"), ZnakK(Nazad, Pom), PytajOdNowa) });
        }
        // tylko ten kokpit, który teraz widać: miejsca, wielkość, schowane wskaźniki i szerokość burt; pozostałe dwa zostają, jak były
        void PytajOdNowa() => Pytanie(Tr("Przywrócić ten kokpit jak na początku? Wrócą miejsca, wielkość i schowane wskaźniki."), Tr("Przywróć"), KokpitOdNowa);
        void KokpitOdNowa() { var p = U.Kokpit + ":"; if (U.Kokpit == Burty) U.KokpitSzer = 226; U.KokpitUkryte.RemoveAll(x => x.StartsWith(p, StringComparison.Ordinal)); foreach (var k in U.KokpitMiejsca.Keys.Where(x => x.StartsWith(p, StringComparison.Ordinal)).ToList()) U.KokpitMiejsca.Remove(k); Zapisz(); Rysuj(null, false); PokazLampki(); Powiedz(Tr("Kokpit wygląda jak na początku")); }
        // mały ekran z planetą i kokpitem po bokach
        internal static ImageSource ObrazKokpitu(int i)
        {
            var g = new DrawingGroup(); using (var d = g.Open())
            {
                Brush m = PanelWindows.Barwa(Ziel), f = PanelWindows.Barwa(Fiol), z = PanelWindows.Barwa(Zol), p = PanelWindows.Barwa(Pom); d.PushClip(new RectangleGeometry(new Rect(0, 0, 100, 72), 14, 14)); d.DrawRectangle(Kolo.TloPola, null, new Rect(0, 0, 100, 72)); d.DrawEllipse(Kolo.Kula(), null, new Point(50, 36), 15, 15); d.DrawEllipse(null, new Pen(Kolo.Szary, 1.4), new Point(50, 36), i == 0 ? 38 : 27, 25);
                if (i == 1) foreach (var x in new[] { -14, 114 }) { d.DrawEllipse(Kolo.TloMenu, new Pen(m, 3), new Point(x, 36), 31, 40); d.DrawEllipse(null, new Pen(x < 0 ? z : p, 3), new Point(x < 0 ? 8 : 92, 36), 4.5, 4.5); }
                if (i == 2) { d.DrawEllipse(Kolo.TloMenu, new Pen(m, 3), new Point(13, 14), 7, 7); d.DrawEllipse(Kolo.TloMenu, new Pen(f, 3), new Point(13, 57), 7, 7); d.DrawEllipse(Kolo.TloMenu, new Pen(p, 3), new Point(87, 14), 7, 7); d.DrawEllipse(Kolo.TloMenu, new Pen(z, 3), new Point(87, 57), 7, 7); }
                if (i == 3) foreach (var x in new[] { 18, 82 }) { d.DrawLine(new Pen(f, 2.4), new Point(x, 9), new Point(x, 63)); for (int j = 0; j < 4; j++) d.DrawRectangle(new[] { m, f, z, p }[j], null, new Rect(x < 50 ? 5 : 86, 15 + j * 12, 9, 4)); }
                d.Pop(); d.DrawRoundedRectangle(null, new Pen(Kolo.Linia, 2), new Rect(1, 1, 98, 70), 13, 13);
            }
            var o = new DrawingImage(g); o.Freeze(); return o;
        }
        IEnumerable<Punkt> PunktyKokpitu()
        {
            yield return new Punkt { Obraz = PanelWindows.Obraz(ZnakBlysk, Ziel), G = "kokpit", T = Tr("Błyskawica: ") + Tr(U.BlyskX == null ? "przeciągnij ją, gdzie chcesz" : "przywróć domyślne miejsce"), A = p => { if (U.BlyskX != null) BlyskawicaNaMiejsce(); else Powiedz(Tr("Złap błyskawicę i przeciągnij ją tam, gdzie chcesz")); } };
            yield return new Punkt { Obraz = ObrazKokpitu(U.Kokpit), G = "kokpit", T = Tr("Kokpit: ") + Tr(Kokpity[U.Kokpit]), A = p => WybierzKokpit() };
            yield return new Punkt { Obraz = Wskaznik.Obrazek("d:C"), G = "kokpit", T = Tr("Lampki w Sterach: ") + Tr(LampkiWlaczone ? "tak" : "nie"), A = p => { WlaczLampki(!LampkiWlaczone); Rysuj(null, false); } };
            yield return new Punkt { Obraz = Wskaznik.Obrazek("siec"), G = "kokpit", T = Tr("Które lampki w Sterach: ") + LampkiCo().Count + "/" + WszystkieLampki().Count, A = p => MenuLampek() };
            if (U.Kokpit == 0) yield break; var l = WszystkieWskazniki(); yield return new Punkt { Obraz = Wskaznik.Obrazek("cpu"), G = "kokpit", T = Tr("Wskaźniki kokpitu: ") + l.Count(WidacWskaznik) + "/" + l.Count, A = p => MenuWskaznikow() };
            yield return new Punkt { Obraz = Kolo.Rysunek("o-planeta"), G = "kokpit", T = Tr("Kokpit widać: ") + Tr(U.KokpitPlanety ? "także na planetach" : "tylko w Kosmosie"), A = p => { U.KokpitPlanety = !U.KokpitPlanety; Zapisz(); Rysuj(null, false); } };
            yield return new Punkt { Obraz = Kolo.Rysunek(U.KokpitBezRuchu ? "ruch-graj" : "ruch-stoj"), G = "kokpit", T = Tr("Ruch kokpitu: ") + Tr(U.KokpitBezRuchu ? "zatrzymany" : "włączony"), A = p => PrzelaczRuchK() };
            yield return new Punkt { Obraz = Kolo.Rysunek("u-odnowa"), G = "kokpit", T = Tr("Przywróć domyślny kokpit"), A = p => PytajOdNowa() };
        }
    }
}
