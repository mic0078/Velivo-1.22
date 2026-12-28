using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌐 „Internet i sieć” (makiety właściciela 2026-12-28, „Buduj wszystko”): wyłącznik internetu i sieci domowej oraz ruch w sieci. Tarcza programów jest w Tarcza.cs
    sealed partial class Okno
    {
        bool siecPracuje, wylacznikWidac, tarczaWidac, ruchMiesiace; string siecCzeka;

        internal void StartSieci()
        {
            Sluza.Zmiana += ZmianaSluzy; Sluza.Dolacz(); RuchSieci.Start(); PilnujFolderow();
        }
        void KoniecSieci() { Sluza.Zmiana -= ZmianaSluzy; RuchSieci.Koniec(); foreach (var f in straze) f.Dispose(); straze.Clear(); }
        void ZmianaSluzy(bool sama) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (zamyka) return; if (sama) Melduj(Meldunki.Nowe, Tr("Internet i sieć domowa znowu działają"), Tr("Windows zakończył wyłącznik, więc wszystko wróciło"), Tr("Pokaż"), OtworzWylacznik, Kolo.Rysunek("internet"));
            Kacik.Zglos(); if (wylacznikWidac) RysujWylacznik(); else if (WidacSiec && nakladka.Visibility != Visibility.Visible) Rysuj(null, false);
        }));
        bool WidacSiec => w.T == Typ.Temat && w.Id == "Internet i sieć" && WidacKosmos;
        // rzeczy Orbita wśród stron ustawień Windows: gwiazdka zamiast nazwy strony
        void NaszaStrona(string co) { if (co == "*wylacznik") OtworzWylacznik(); else if (co == "*ruch") OtworzRuchSieci(); else OtworzTarcze(); }
        internal static string NazwaRzeczy((string Nazwa, string Co) x) => Tr(x.Co == "*wylacznik" ? "Wyłącznik internetu" : x.Co == "*tarcza" ? "Tarcza (firewall)" : x.Nazwa);
        Punkt PunktTematu((string Nazwa, string Co) x)
        {
            if (x.Co[0] != '*') return new Punkt { T = Tr(x.Nazwa), Obraz = ObrazPanelu(x.Nazwa), A = p => { var c = PanelWindows.Polecenie(x.Co); Puszczaj(c.co, Tr(x.Nazwa), false, c.arg); } };
            var q = new Punkt { T = Tr(x.Nazwa), A = p => NaszaStrona(x.Co) };
            if (x.Co == "*wylacznik") { q.Obraz = Kolo.Rysunek(_stany[Sluza.Stan].rys); q.Pod = Tr(new[] { "Wszystko działa", "Tylko sieć domowa", "Wszystko odcięte" }[Sluza.Stan]); }
            else if (x.Co == "*ruch") { q.Obraz = ObrazRuchu(); q.Pod = Tr("Dziś ") + RuchSieci.Ile(RuchSieci.Dnia(DateTime.Now).Razem); }
            else { int n = oslony?.Count ?? 0; q.Obraz = ObrazTarczy(n > 0 ? 1 : -1, Kolo.Rysunek("internet")); if (oslony != null) q.Pod = n == 0 ? Tr("Opuszczona") : Tr("Za osłoną: ") + n; else CzytajOslony(() => { if (WidacSiec && nakladka.Visibility != Visibility.Visible) Rysuj(null, false); }); }
            return q;
        }
        static ImageSource _ruch; static ImageSource ObrazRuchu()
        {
            if (_ruch != null) return _ruch; Brush G(uint a, uint b) => new LinearGradientBrush(((SolidColorBrush)Kolo.B(a)).Color, ((SolidColorBrush)Kolo.B(b)).Color, 90); var g = new DrawingGroup(); g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 74, 74))));
            g.Children.Add(new GeometryDrawing(G(0xFF8FF5D9, 0xFF2AA98C), null, Geometry.Parse("M22,8 h14 v30 h12 L29,62 10,38 h12 Z"))); g.Children.Add(new GeometryDrawing(G(0xFFFFD08A, 0xFFE0893A), null, Geometry.Parse("M50,66 h12 V36 h9 L56,14 41,36 h9 Z"))); var i = new DrawingImage(g); i.Freeze(); return _ruch = i;
        }

        // wspólna rama paneli: tytuł, zdanie, krzyżyk i „Wróć”
        Canvas PanelSieci(double W, double H, string tytul, string opis, ImageSource znak, Action wroc, out Action<FrameworkElement, double, double, bool> Na)
        {
            nakladka.Children.Clear(); var kap = Kapsula(new Size(W, H)); var c = new Canvas { Width = W, Height = H }; kap.Children.Add(c);
            Na = (e, x, y, zPrawej) => { if (zPrawej) Canvas.SetRight(e, x); else Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }; double x0 = 52;
            if (znak != null) { var im = new Image { Source = znak, Width = 96, Height = 96 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Na(im, 48, 22, false); x0 = 162; }
            var ty = NapisOkna(tytul, 34, true, Kolo.Mieta, 0); ty.TextWrapping = TextWrapping.NoWrap; Na(new Przewijany(ty, W - x0 - 120), x0, znak == null ? 30 : 32, false); var op = NapisOkna(opis, 19, false, Kolo.Szary, 0); Na(new Przewijany(op, W - x0 - 60), x0, znak == null ? 80 : 82, false);
            Na(ZamknijOkno(), 38, 30, true); var b = Przycisk(Tr("Wróć"), 18, wroc, true); b.Height = 50; b.MinWidth = 120; Na(b, 48, H - 82, true); NaSrodek(kap, W, H); return c;
        }
        static StackPanel Pion(params UIElement[] l) { var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var x in l) s.Children.Add(x); return s; }

        // ---------- wyłącznik ----------
        static readonly (string rys, string t, string o)[] _stany = { ("internet", "Wszystko\nwłączone", "Internet działa. Sieć domowa działa."), ("dom", "Tylko\nsieć domowa", "Strony i programy nie mają internetu. Drukarka, telewizor i komputery w domu działają."), ("p-klodka", "Wszystko\nodcięte", "Komputer jest sam. Nic nie wychodzi i nic nie wchodzi, także z domu.") };
        internal void OtworzWylacznik() { Dzwiek.Graj("menu"); Nakladka(); wylacznikWidac = true; poZamknieciu = () => { wylacznikWidac = false; if (WidacSiec) Rysuj(null, false); }; RysujWylacznik(); }
        void RysujWylacznik()
        {
            const double W = 1300, H = 790; PanelSieci(W, H, Tr("Internet i sieć domowa"), Tr("Kliknij kulę. Zmiana działa od razu, dla wszystkich programów."), null, ZamknijNakladke, out var Na); double kol = (W - 104) / 3;
            for (int i = 0; i < 3; i++)
            {
                int s = i; var (rys, t, o) = _stany[i]; bool on = Sluza.Stan == i; double x = 52 + (i + 0.5) * kol; var k = new Kolo(280, Kolo.TloProgram, on ? Kolo.Mieta : Kolo.Linia, on ? 4 : 1); var im = new Image { Source = Kolo.Rysunek(rys), Width = 108, Height = 108, Margin = new Thickness(0, 0, 0, 10) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); k.Content = Pion(im, Kolo.T(Tr(t), 25)); System.Windows.Automation.AutomationProperties.SetName(k, Tr(t).Replace('\n', ' ')); k.Click += (q, e) => ZmienSiec(s); Na(k, x - 140, 138, false); if (on) k.Loaded += (q, e) => k.Focus();
                var op = Kolo.T(Tr(o), 18, FontWeights.Normal); op.Width = kol - 34; double y = 436; if (on) { var te = Kolo.T(Tr("Tak jest teraz"), 19, null, Kolo.Mieta); te.Width = kol; Na(te, x - kol / 2, y, false); y += 32; } Na(op, x - op.Width / 2, y, false);
            }
            var pas = new Border { Width = W - 104, Height = 62, CornerRadius = new CornerRadius(31), Background = Kolo.TloPola, BorderBrush = Kolo.Linia, BorderThickness = new Thickness(1) }; var n = Kolo.T("", 19, FontWeights.Normal); n.TextWrapping = TextWrapping.NoWrap; n.VerticalAlignment = VerticalAlignment.Center; var wlk = Kolo.Mieta; var wyl = PanelWindows.Barwa(Pom);
            void R(string t, Brush b = null) => n.Inlines.Add(b == null ? new System.Windows.Documents.Run(t) : new System.Windows.Documents.Run(t) { Foreground = b, FontWeight = FontWeights.Bold }); var od = Sluza.Od; string kiedy = Tr("wyłączony od ") + (od.Date == DateTime.Today ? "" : od.ToString("d MMMM, ", Ku)) + od.ToString("HH:mm");
            if (siecPracuje) R(siecCzeka, wlk); else { R(Tr("Internet") + ": "); R(Sluza.Stan == 0 ? Tr("włączony") : kiedy, Sluza.Stan == 0 ? wlk : wyl); R("          " + Tr("Sieć domowa") + ": "); R(Tr(Sluza.Stan == 2 ? "odcięta" : "włączona"), Sluza.Stan == 2 ? wyl : wlk); } pas.Child = new Przewijany(n) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 20, 0) }; Na(pas, 52, 596, false);
            Na(new Przewijany(NapisOkna(Tr("Po ponownym uruchomieniu komputera wszystko wraca samo. Windows pyta o zgodę raz."), 17, false, Kolo.Szary, 0), W - 260), 56, H - 68, false);
        }
        internal void ZmienSiec(int stan)
        {
            if (siecPracuje || stan == Sluza.Stan) return; siecPracuje = true; siecCzeka = Tr(Sluza.Dziala() ? "Przełączam…" : "Czekam na Twoją zgodę w oknie Windows…"); Dzwiek.Graj("menu"); if (wylacznikWidac) RysujWylacznik();
            ThreadPool.QueueUserWorkItem(_ => { var blad = Sluza.Zrob("SIEC", stan.ToString()); Dispatcher.BeginInvoke(new Action(() =>
            {
                siecPracuje = false; if (zamyka) return; if (wylacznikWidac) RysujWylacznik(); if (blad != null) { MeldujZmiane(Meldunki.Blad, Tr("Internet i sieć zostają bez zmian"), blad, Tr("Spróbuj ponownie"), () => ZmienSiec(stan)); return; }
                MeldujZmiane(Meldunki.Gotowe, Tr(new[] { "Internet i sieć domowa włączone", "Internet wyłączony", "Internet i sieć domowa odcięte" }[stan]), Tr(new[] { "Wszystkie programy mają dostęp", "Sieć domowa działa dalej", "Komputer jest sam, aż włączysz sieć z powrotem" }[stan]));
            })); });
        }

        // ---------- ruch w sieci ----------
        internal void OtworzRuchSieci()
        {
            Dzwiek.Graj("menu"); Nakladka(); bool jest = true; TextBlock teraz = null, wys = null; long o0 = 0, w0 = 0; var st = Stopwatch.StartNew(); bool pyta = false, byl = false; var z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; int nr = 0;
            void Odczyt()
            {
                if (pyta) return; pyta = true; ThreadPool.QueueUserWorkItem(_ =>
                {
                    long o = 0, wy = 0; double s = 0; bool ok = false; try { if (nr++ % 20 == 0) RuchSieci.Policz(); foreach (var k in RuchSieci.Karty()) { o += k.o; wy += k.w; } s = st.Elapsed.TotalSeconds; st.Restart(); ok = true; } catch (NetworkInformationException ex) { Dziennik.Blad(ex, "ruch w sieci"); }
                    Dispatcher.BeginInvoke(new Action(() => { pyta = false; if (!jest || !ok) return; if (!byl) { byl = true; o0 = o; w0 = wy; RysujR(); return; } if (s > 0.2 && teraz != null) { teraz.Text = RuchSieci.Szybko(Math.Max(0, o - o0) / s); wys.Text = Tr("pobieranie") + "\n" + Tr("wysyłanie ") + RuchSieci.Szybko(Math.Max(0, wy - w0) / s); } o0 = o; w0 = wy; }));
                });
            }
            void RysujR()
            {
                const double W = 1300, H = 860; PanelSieci(W, H, Tr("Ruch w sieci"), Tr("Ile danych przeszło przez ten komputer: internet i sieć domowa razem."), null, ZamknijNakladke, out var Na); var d = DateTime.Now; var dzis = RuchSieci.Dnia(d);
                string Dwa1(RuchSieci.Dzien x) => Tr("pobrano ") + RuchSieci.Ile(x.O) + "\n" + Tr("wysłano ") + RuchSieci.Ile(x.W); var mies = RuchSieci.Miesiaca(d); var raz = RuchSieci.Razem(); var l = new[] { (Tr("Teraz"), teraz?.Text ?? "…", wys?.Text ?? Tr("pobieranie") + "\n" + Tr("wysyłanie ") + "…"), (Tr("Dziś"), RuchSieci.Ile(dzis.Razem), Dwa1(dzis)), (Tr("Ten miesiąc"), RuchSieci.Ile(mies.Razem), Dwa1(mies)), (Tr("Od początku"), RuchSieci.Ile(raz.Razem), Dwa1(raz)) };
                for (int i = 0; i < 4; i++) { var k = new Kolo(236, Kolo.TloProgram, Kolo.Linia) { IsHitTestVisible = false, Focusable = false }; var a = Kolo.T(l[i].Item1, 19, null, Kolo.Szary); var b = Kolo.T(l[i].Item2, 33); b.TextWrapping = TextWrapping.NoWrap; var e = Kolo.T(l[i].Item3, 16, FontWeights.Normal, Kolo.Szary); if (i == 0) { teraz = b; wys = e; } k.Content = Pion(a, b, e); System.Windows.Automation.AutomationProperties.SetName(k, l[i].Item1 + ": " + l[i].Item2); Na(k, 52 + i * (W - 104 - 236) / 3, 126, false); }
                double x = 52; foreach (var (t, m) in new[] { ("Dni", false), ("Miesiące", true) }) { bool mm = m; var b = Przycisk(Tr(t), 17, () => { ruchMiesiace = mm; RysujR(); }, ruchMiesiace == m); b.Height = 46; Na(b, x, 388, false); x += Szer(b) + 12; if (ruchMiesiace == m) b.Loaded += (s, e) => b.Focus(); }
                Brush cO = Kolo.Mieta, cW = PanelWindows.Barwa(Zol); double xl = 52; foreach (var (t, br) in new[] { ("Wysłane", cW), ("Pobrane", cO) }) { var n = NapisOkna(Tr(t), 17, false, Kolo.Napis, 0); Na(n, xl, 400, true); xl += Szer(n) + 10; Na(new Ellipse { Width = 15, Height = 15, Fill = br }, xl, 404, true); xl += 15 + 24; }
                int ile = ruchMiesiace ? 12 : 14; var s1 = Enumerable.Range(0, ile).Select(i => { var q = ruchMiesiace ? new DateTime(d.Year, d.Month, 1).AddMonths(i - ile + 1) : d.Date.AddDays(i - ile + 1); return (q, ruchMiesiace ? RuchSieci.Miesiaca(q) : RuchSieci.Dnia(q)); }).ToList();
                double naj = Math.Max(1e6, s1.Max(q => Math.Max(q.Item2.O, q.Item2.W))), rzad = Math.Pow(10, Math.Floor(Math.Log10(naj))), krok = naj / rzad > 5 ? 5 * rzad : naj / rzad > 2 ? 2 * rzad : rzad; if (naj / krok < 1.4) krok /= 2; const double h = 236, y0 = 460; double lx = 128, lw = W - 52 - lx, kol = lw / ile, sk = h / naj;
                for (double v = krok; v <= naj * 1.001; v += krok) { Na(new Rectangle { Width = lw, Height = 1, Fill = Kolo.Tor }, lx, y0 + h - v * sk, false); var n = Kolo.T(RuchSieci.Ile(v), 14, FontWeights.Normal, Kolo.Szary); n.Width = 74; n.TextAlignment = TextAlignment.Right; Na(n, 46, y0 + h - v * sk - 10, false); }
                for (int i = 0; i < ile; i++) { var (q, v) = s1[i]; double sz = Math.Min(28, kol * 0.33), sx = lx + (i + 0.5) * kol; foreach (var (il, br, px) in new[] { (v.O, cO, sx - sz - 1.5), (v.W, cW, sx + 1.5) }) { if (il == 0) continue; double wy = Math.Max(4, il * sk); Na(new Rectangle { Width = sz, Height = wy, RadiusX = Math.Min(7, wy / 2), RadiusY = Math.Min(7, wy / 2), Fill = br }, px, y0 + h - wy, false); } bool ost = i == ile - 1; var n = Kolo.T(ost && !ruchMiesiace ? Tr("Dziś") : ruchMiesiace ? q.ToString("MMM", Ku) : q.Day.ToString(), 15, ost ? FontWeights.Bold : FontWeights.Normal, ost ? null : Kolo.Szary); n.Width = kol; Na(n, sx - kol / 2, y0 + h + 6, false); var po = new Rectangle { Width = kol, Height = h + 30, Fill = Brushes.Transparent, ToolTip = Listwa.Dymek(q.ToString(ruchMiesiace ? "MMMM yyyy" : "d MMMM", Ku) + "\n" + Dwa1(v)) }; Na(po, sx - kol / 2, y0, false); }
                Na(new Przewijany(NapisOkna(Tr("Wi-Fi dziś ") + RuchSieci.Ile(dzis.WiFiO + dzis.WiFiW) + "   •   " + Tr("Kabel dziś ") + RuchSieci.Ile(dzis.KabelO + dzis.KabelW) + "   •   " + Tr("Liczone od ") + RuchSieci.Od().ToString("d MMMM yyyy", Ku) + "   •   " + Tr("Tylko na tym komputerze"), 17, false, Kolo.Szary, 0), W - 260), 56, H - 68, false);
            }
            poZamknieciu = () => { jest = false; z.Stop(); if (WidacSiec) Rysuj(null, false); }; z.Tick += Dziennik.Pewnie(Odczyt); z.Start(); RysujR(); Odczyt();
        }
    }
}
