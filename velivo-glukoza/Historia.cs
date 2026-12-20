using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using static VelivoGlukoza.Logika;

namespace VelivoGlukoza
{
    // wiersz dziennika odczytów (publiczny – wiązanie WPF)
    public sealed class PozDziennika { public string Data { get; set; } public string Godz { get; set; } public string Wart { get; set; } public string Strz { get; set; } public string Stan { get; set; } public Brush Kol { get; set; } public string Kosz { get; set; } public object W { get; set; } public DateTime Ts { get; set; } }   // W = wpis użytkownika (insulina, glukometr, waga, ciśnienie) – można go usunąć 🗑

    // 📈 Historia i raporty (makieta: dokumentacja/makieta-glucose.html, część 3–4): jedno okno z zakładkami, okres 1–90 dni, raport dla lekarza
    sealed partial class App
    {
        Window hist; int histDni = 14, histTab, histFiltr; DateTime histKoniec; List<Dane.Odczyt> histWsz; TextBlock histInfo;
        static readonly int[] HistOpcje = { 1, 7, 14, 30, 90 };

        async void Historia()
        {
            if (hist != null) { if (hist.WindowState == WindowState.Minimized) hist.WindowState = WindowState.Normal; hist.Activate(); return; }
            var wa = SystemParameters.WorkArea;
            hist = new Window { Title = T("Historia i raporty") + " – Velivo Glucose Monitor", Width = Math.Min(1120, wa.Width - 20), Height = Math.Min(630, wa.Height - 20), MinWidth = 900, MinHeight = 520, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { hist.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            hist.Closed += (s, e) => { hist = null; histWsz = null; };
            histKoniec = DateTime.Today.AddDays(1); HistPokaz(); hist.Show();
            try { var l = await Task.Run(() => Dane.Historia(TimeSpan.FromDays(Dane.DniHistorii + 1))); if (hist == null) return; histWsz = l; HistPokaz(); }
            catch (Exception ex) { Dane.Log("historia: " + ex.Message); }
        }

        (DateTime od, DateTime doT) HistOkres() => (histKoniec.AddDays(-histDni), histKoniec);
        void HistInfo(string t, Brush b) { if (histInfo == null) return; histInfo.Text = t; histInfo.Foreground = b; }

        void HistPokaz()
        {
            if (hist == null) return;
            var (od, doT) = HistOkres(); var p = histWsz?.Where(x => x.Ts >= od && x.Ts < doT && x.Mg > 10).ToList();
            var g = new DockPanel { Margin = new Thickness(14) };

            // pasek: okres, przewijanie, zapis raportów
            var gora = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(gora, Dock.Top);
            var eks = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(eks, Dock.Right);
            eks.Children.Add(Przycisk(T("⬇ CSV"), () => Eksport("csv"), false, T("Odczyty z wybranego okresu do pliku CSV (Excel)")));
            eks.Children.Add(Przycisk(T("⬇ HTML"), () => Eksport("html"), false, T("Raport z wybranego okresu do otwarcia w przeglądarce")));
            var pdf = Przycisk(T("📄 Raport dla lekarza (PDF)"), () => Eksport("pdf"), true, T("Podsumowanie, wykres, profil dobowy, średnie godzinowe i dni z wybranego okresu – gotowe do wydruku")); pdf.Margin = new Thickness(0); eks.Children.Add(pdf);
            gora.Children.Add(eks);
            var lewo = new StackPanel { Orientation = Orientation.Horizontal };
            lewo.Children.Add(Wybor(new[] { T("1 dzień"), T("7 dni"), T("14 dni"), T("30 dni"), T("90 dni") }, Array.IndexOf(HistOpcje, histDni), i => { histDni = HistOpcje[i]; histKoniec = DateTime.Today.AddDays(1); HistPokaz(); }));
            bool poczatek = od <= DateTime.Today.AddDays(-Dane.DniHistorii);   // historia sięga 90 dni wstecz
            var wstecz = Przycisk("◀", () => { if (histKoniec.AddDays(-histDni) > DateTime.Today.AddDays(1 - Dane.DniHistorii)) { histKoniec = histKoniec.AddDays(-histDni); HistPokaz(); } }, false, T("Wcześniejszy okres")); wstecz.Opacity = poczatek ? 0.35 : 1; wstecz.Margin = new Thickness(12, 0, 6, 0);
            bool koniec = histKoniec >= DateTime.Today.AddDays(1);
            var dalej = Przycisk("▶", () => { if (histKoniec < DateTime.Today.AddDays(1)) { histKoniec = histKoniec.AddDays(histDni); if (histKoniec > DateTime.Today.AddDays(1)) histKoniec = DateTime.Today.AddDays(1); HistPokaz(); } }, false, T("Późniejszy okres")); dalej.Opacity = koniec ? 0.35 : 1;
            var okres = Txt(histDni == 1 ? od.ToString("dddd, d MMMM yyyy", Kul) : od.ToString("d.MM", Kul) + " – " + doT.AddDays(-1).ToString("d.MM.yyyy", Kul), 14, Fg, true); okres.VerticalAlignment = VerticalAlignment.Center; okres.Margin = new Thickness(4, 0, 10, 0);
            lewo.Children.Add(wstecz); lewo.Children.Add(okres); lewo.Children.Add(dalej);
            gora.Children.Add(lewo); g.Children.Add(gora);

            // komunikat (zapis raportu) na dole
            histInfo = Txt("", 12.5, Dim); histInfo.Margin = new Thickness(2, 8, 0, 0); DockPanel.SetDock(histInfo, Dock.Bottom); g.Children.Add(histInfo);

            // statystyki okresu
            var st = new WrapPanel();
            void Pole(string n, string v, Brush b, string tip = null) { var s = new StackPanel { Margin = new Thickness(0, 0, 26, 0), ToolTip = tip }; s.Children.Add(Txt(n, 11.5, Dim)); s.Children.Add(Txt(v, 19, b, true)); st.Children.Add(s); }
            if (p == null) Pole(T("Historia"), T("Wczytuję…"), Dim);
            else if (p.Count < 2) Pole(T("Historia"), T("Brak odczytów w tym okresie"), Dim);
            else
            {
                var s = Sta.Z(p);
                Pole(T("Średnia"), Fmt(s.Avg), Kolor(s.Avg)); Pole(T("Min"), Fmt(s.Min), Kolor(s.Min)); Pole(T("Max"), Fmt(s.Max), Kolor(s.Max));
                Pole(T("W normie"), Pr(s.Tir), s.Tir >= 70 ? Ok : Hi, T("Czas w zakresie 3,9–10,0 mmol/L (cel: powyżej 70 %)"));
                Pole(T("Nisko"), Pr(s.Low + s.VLow), s.Low + s.VLow > 4 ? Bad : Fg, T("Poniżej 3,9 mmol/L (cel: poniżej 4 %)"));
                Pole(T("Wysoko"), Pr(s.High + s.VHigh), s.High + s.VHigh > 25 ? Hi : Fg, T("Powyżej 10,0 mmol/L (cel: poniżej 25 %)"));
                Pole(T("eHbA1c"), s.Hba.ToString("0.0", Kul) + " %", Fg, T("Szacunek HbA1c ze średniej glukozy (wzór ADAG) – nie zastępuje badania krwi"));
                Pole(T("SD"), Fmt(s.Sd), Fg, T("Odchylenie standardowe"));
                Pole(T("CV"), Pr(s.Cv), s.Cv <= 36 ? Fg : Hi, T("Zmienność glukozy (cel: do 36 %)"));
                Pole(T("Odczytów"), s.N.ToString(Kul), Dim);
            }
            var sk = Karta(st, new Thickness(16, 10, 6, 8)); sk.Margin = new Thickness(0, 0, 0, 10); DockPanel.SetDock(sk, Dock.Top); g.Children.Add(sk);

            // zakładki
            var zak = Wybor(new[] { T("📈 Wykres"), T("🕒 Profil dobowy (AGP)"), T("📊 Średnie godzinowe"), T("📓 Dziennik") }, histTab, i => { histTab = i; HistPokaz(); });
            zak.Margin = new Thickness(0, 0, 0, 10); DockPanel.SetDock(zak, Dock.Top); g.Children.Add(zak);
            var tr = new DockPanel(); UIElement w;
            string opis = "";
            if (p == null) w = Txt(T("Wczytuję historię…"), 14, Dim);
            else if (histTab == 3) w = Dziennik(p);
            else
            {
                var cv = new Canvas { ClipToBounds = true }; var doW = doT > DateTime.Now ? DateTime.Now.AddMinutes(20) : doT;
                if (histTab == 0) { cv.SizeChanged += (s, e) => Wykres(cv, p, od, doW, null, UsunWpis); opis = T("Kolor linii: zielony – w normie · żółty – wysoko · czerwony – nisko · najedź myszą – wartość i godzina"); }
                else if (histTab == 1) { cv.SizeChanged += (s, e) => Agp(cv, p); opis = T("Wszystkie dni okresu nałożone na jedną dobę · linia – mediana · ciemniejsze pasmo – połowa odczytów (25–75 %) · jasne – 90 % odczytów (5–95 %)"); }
                else { cv.SizeChanged += (s, e) => Slupki(cv, p); opis = T("Średnia glukoza w każdej godzinie doby z całego okresu · kreska – zakres od 10 do 90 % odczytów · najedź myszą na słupek – szczegóły"); }
                w = cv;
            }
            if (opis.Length > 0) { var o = Txt(opis, 12, Dim); o.Margin = new Thickness(0, 8, 0, 0); DockPanel.SetDock(o, Dock.Bottom); tr.Children.Add(o); }
            tr.Children.Add(w);
            g.Children.Add(Karta(tr, new Thickness(14, 12, 14, 10)));
            hist.Content = g;
        }

        static string Pr(double v) => Math.Round(v).ToString(CultureInfo.InvariantCulture) + " %";
        static double Pct(List<double> s, double q) { double i = q * (s.Count - 1); int a = (int)Math.Floor(i), b = Math.Min(s.Count - 1, a + 1); return s[a] + (s[b] - s[a]) * (i - a); }

        // statystyki okresu (jak raporty AGP: czas w zakresach, zmienność, eHbA1c)
        sealed class Sta
        {
            public double Avg, Min, Max, Sd, Cv, Tir, Low, VLow, High, VHigh, Hba; public int N;
            public static Sta Z(List<Dane.Odczyt> p)
            {
                var l = p.Select(x => x.Mg).ToList(); double a = l.Average(), sd = Math.Sqrt(l.Sum(x => (x - a) * (x - a)) / l.Count), n = l.Count;
                return new Sta { N = l.Count, Avg = a, Min = l.Min(), Max = l.Max(), Sd = sd, Cv = 100 * sd / a, Hba = (a + 46.7) / 28.7,
                    VLow = 100 * l.Count(x => x < 3.0 * 18.018) / n, Low = 100 * l.Count(x => x >= 3.0 * 18.018 && x < MgN) / n, Tir = 100 * l.Count(x => x >= MgN && x <= MgW) / n,
                    High = 100 * l.Count(x => x > MgW && x <= MgBW) / n, VHigh = 100 * l.Count(x => x > MgBW) / n };
            }
        }

        // pędzel linii w kolorze zakresu (czerwony – nisko, zielony – norma, żółty – wysoko, czerwony – bardzo wysoko)
        static LinearGradientBrush Pedzel(Func<double, double> Y, double lo, double hi)
        {
            var lb = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, Y(hi)), EndPoint = new Point(0, Y(lo)) };
            double Off(double mg) => (Y(mg) - Y(hi)) / Math.Max(1, Y(lo) - Y(hi));
            void St(double o, Brush b) => lb.GradientStops.Add(new GradientStop(((SolidColorBrush)b).Color, Math.Max(0, Math.Min(1, o))));
            St(0, Bad); St(Off(MgBW), Bad); St(Off(MgBW), Hi); St(Off(MgW), Hi); St(Off(MgW), Ok); St(Off(MgN), Ok); St(Off(MgN), Bad); St(1, Bad);
            return lb;
        }

        // profil dobowy: 48 półgodzin, percentyle 5/10/25/50/75/90/95 (z sąsiednimi półgodzinami – gładko)
        static double[][] Profil(List<Dane.Odczyt> p)
        {
            var kos = Enumerable.Range(0, 48).Select(_ => new List<double>()).ToArray();
            foreach (var o in p) kos[(o.Ts.Hour * 60 + o.Ts.Minute) / 30].Add(o.Mg);
            var w = new double[48][];
            for (int i = 0; i < 48; i++) { var l = kos[(i + 47) % 48].Concat(kos[i]).Concat(kos[(i + 1) % 48]).OrderBy(x => x).ToList(); if (l.Count >= 5) w[i] = new[] { Pct(l, .05), Pct(l, .1), Pct(l, .25), Pct(l, .5), Pct(l, .75), Pct(l, .9), Pct(l, .95) }; }
            var g = new double[48][];   // wygładzenie 1-2-1 z sąsiednimi półgodzinami (mniej poszarpane pasma przy krótkim okresie)
            for (int i = 0; i < 48; i++) { if (w[i] == null) continue; var a = w[(i + 47) % 48] ?? w[i]; var b = w[(i + 1) % 48] ?? w[i]; g[i] = new double[7]; for (int k = 0; k < 7; k++) g[i][k] = (a[k] + 2 * w[i][k] + b[k]) / 4; }
            return g;
        }

        // gładka krzywa przez punkty (Catmull-Rom → Bézier), jak linia wykresu głównego
        static void Bez(PathFigure f, IList<Point> o)
        {
            for (int i = 0; i < o.Count - 1; i++) { Point a = o[Math.Max(0, i - 1)], b = o[i], d = o[i + 1], e = o[Math.Min(o.Count - 1, i + 2)]; f.Segments.Add(new BezierSegment(new Point(b.X + (d.X - a.X) / 6, b.Y + (d.Y - a.Y) / 6), new Point(d.X - (e.X - b.X) / 6, d.Y - (e.Y - b.Y) / 6), d, true)); }
        }
        static string SvgBez(IList<Point> o)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < o.Count - 1; i++) { Point a = o[Math.Max(0, i - 1)], b = o[i], d = o[i + 1], e = o[Math.Min(o.Count - 1, i + 2)]; sb.Append(" C").Append(F1(b.X + (d.X - a.X) / 6)).Append(' ').Append(F1(b.Y + (d.Y - a.Y) / 6)).Append(' ').Append(F1(d.X - (e.X - b.X) / 6)).Append(' ').Append(F1(d.Y - (e.Y - b.Y) / 6)).Append(' ').Append(F1(d.X)).Append(' ').Append(F1(d.Y)); }
            return sb.ToString();
        }

        static void Agp(Canvas c, List<Dane.Odczyt> p)
        {
            c.Children.Clear(); if (c.ActualWidth < 80 || c.ActualHeight < 60) return;
            double W = c.ActualWidth, H = c.ActualHeight, L = 38, R = 38, Gr = 6, Bm = 22;
            var pr = Profil(p); var wsz = pr.Where(x => x != null).ToList();
            if (wsz.Count == 0) { var t = Txt(T("Za mało odczytów na profil dobowy"), 13, Dim); Canvas.SetLeft(t, 12); Canvas.SetTop(t, 10); c.Children.Add(t); return; }
            var (lo, hi) = Skala(wsz.SelectMany(x => new[] { x[0], x[6] }));
            var Y = Tlo(c, lo, hi, L, R, Gr, Bm); double X(int i) => L + (i + 0.5) / 48 * (W - L - R);
            for (int h = 0; h <= 24; h += 3) { double x = L + h / 24.0 * (W - L - R); c.Children.Add(new Line { X1 = x, X2 = x, Y1 = Gr, Y2 = H - Bm, Stroke = new SolidColorBrush(Color.FromArgb(0x10, 255, 255, 255)) }); var tb = Txt(h.ToString("00") + ":00", 11, Dim); tb.Width = 50; tb.TextAlignment = h == 24 ? TextAlignment.Right : h == 0 ? TextAlignment.Left : TextAlignment.Center; Canvas.SetLeft(tb, h == 24 ? x - 50 : h == 0 ? x : x - 25); Canvas.SetTop(tb, H - Bm + 4); c.Children.Add(tb); }
            var lb = Pedzel(Y, lo, hi);
            for (int i = 0; i < 48;)
            {
                if (pr[i] == null) { i++; continue; }
                int j = i; while (j < 48 && pr[j] != null) j++;
                List<Point> Lin(int k) { var l = new List<Point>(); for (int q = i; q < j; q++) l.Add(new Point(X(q), Y(pr[q][k]))); return l; }
                void Pasmo(int a, int b, Color k) { var gora = Lin(b); var dol = Lin(a); dol.Reverse(); var f = new PathFigure { StartPoint = gora[0], IsClosed = true }; Bez(f, gora); f.Segments.Add(new LineSegment(dol[0], true)); Bez(f, dol); c.Children.Add(new System.Windows.Shapes.Path { Data = new PathGeometry(new[] { f }), Fill = new SolidColorBrush(k) }); }
                Pasmo(0, 6, Color.FromArgb(0x30, 0x7C, 0x5C, 0xFF)); Pasmo(2, 4, Color.FromArgb(0x55, 0x2E, 0xD3, 0xC6));
                var med = Lin(3); var mf = new PathFigure { StartPoint = med[0] }; Bez(mf, med); var mg = new PathGeometry(new[] { mf }); mg.Freeze();
                c.Children.Add(new System.Windows.Shapes.Path { Data = mg, Stroke = lb, StrokeThickness = 8, Opacity = 0.75, StrokeLineJoin = PenLineJoin.Round, Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 10 } });
                c.Children.Add(new System.Windows.Shapes.Path { Data = mg, Stroke = lb, StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                i = j;
            }
        }

        // średnie godzinowe: słupek w kolorze zakresu, kreska 10–90 %, wartość nad słupkiem
        static void Slupki(Canvas c, List<Dane.Odczyt> p)
        {
            c.Children.Clear(); if (c.ActualWidth < 80 || c.ActualHeight < 60) return;
            double W = c.ActualWidth, H = c.ActualHeight, L = 38, R = 38, Gr = 18, Bm = 22;
            var g = Enumerable.Range(0, 24).Select(h => p.Where(x => x.Ts.Hour == h).Select(x => x.Mg).OrderBy(x => x).ToList()).ToArray();
            if (g.All(x => x.Count == 0)) { var t = Txt(T("Brak odczytów w tym okresie"), 13, Dim); Canvas.SetLeft(t, 12); Canvas.SetTop(t, 10); c.Children.Add(t); return; }
            var (lo, hi) = Skala(g.Where(x => x.Count > 0).SelectMany(x => new[] { Pct(x, .1), Pct(x, .9) }));
            var Y = Tlo(c, lo, hi, L, R, Gr, Bm); double kol = (W - L - R) / 24, bw = Math.Max(6, kol * 0.6);
            for (int h = 0; h < 24; h++)
            {
                double xc = L + (h + 0.5) * kol;
                if (kol >= 30 || h % 2 == 0) { var tb = Txt(h.ToString("00"), 11, Dim); tb.Width = 30; tb.TextAlignment = TextAlignment.Center; Canvas.SetLeft(tb, xc - 15); Canvas.SetTop(tb, H - Bm + 4); c.Children.Add(tb); }
                var l = g[h]; if (l.Count == 0) continue;
                double avg = l.Average(), y = Y(avg); var k = Kolor(avg);
                var r = new Rectangle { Width = bw, Height = Math.Max(2, H - Bm - y), RadiusX = 4, RadiusY = 4, Fill = new LinearGradientBrush(A(0xE6, k), A(0x50, k), 90), Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = h.ToString("00") + ":00–" + ((h + 1) % 24).ToString("00") + ":00\n" + T("średnio ") + Fmt(avg) + " " + Jedn + "\n" + T("od ") + Fmt(Pct(l, .1)) + T(" do ") + Fmt(Pct(l, .9)) + T(" (10–90 %)") + "\n" + T("odczytów: ") + l.Count };
                Canvas.SetLeft(r, xc - bw / 2); Canvas.SetTop(r, y); c.Children.Add(r);
                c.Children.Add(new Line { X1 = xc, X2 = xc, Y1 = Y(Pct(l, .9)), Y2 = Y(Pct(l, .1)), Stroke = new SolidColorBrush(Color.FromArgb(0xA0, 255, 255, 255)), StrokeThickness = 1.5, IsHitTestVisible = false });
                if (kol >= 26) { var v = Txt(Fmt(avg), 10.5, k, true); v.IsHitTestVisible = false; v.Width = 40; v.TextAlignment = TextAlignment.Center; Canvas.SetLeft(v, xc - 20); Canvas.SetTop(v, Math.Min(y, Y(Pct(l, .9))) - 16); c.Children.Add(v); }
            }
        }

        // dziennik odczytów: najnowsze na górze, lista przewijana w ramce (wirtualna – szybka także dla 90 dni)
        UIElement Dziennik(List<Dane.Odczyt> p)
        {
            var d = new DockPanel();
            var gora = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(gora, Dock.Top);
            var f = Wybor(new[] { T("Wszystkie"), T("Co 15 min"), T("Co 1 h") }, histFiltr, i => { histFiltr = i; HistPokaz(); }); DockPanel.SetDock(f, Dock.Right); gora.Children.Add(f);
            int krok = histFiltr == 1 ? 15 : histFiltr == 2 ? 60 : 0; var lista = new List<PozDziennika>(); DateTime? byl = null;
            foreach (var o in p.OrderByDescending(x => x.Ts))
            {
                if (krok > 0 && byl is DateTime b && (b - o.Ts).TotalMinutes < krok - 1) continue; byl = o.Ts;
                lista.Add(new PozDziennika { Ts = o.Ts, Data = o.Ts.ToString("ddd d.MM.yyyy", Kul), Godz = o.Ts.ToString("HH:mm"), Wart = Fmt(o.Mg) + " " + Jedn, Strz = Strzalka(o.Trend), Stan = Status(o.Mg), Kol = Kolor(o.Mg), Kosz = "" });
            }
            var (od, doT) = HistOkres();
            foreach (var w in Wpisy.Wszystkie.Where(x => x.Ts >= od && x.Ts < doT))   // wpisy użytkownika – zawsze wszystkie, z 🗑 do usunięcia pomyłki
                lista.Add(new PozDziennika { Ts = w.Ts, W = w, Data = w.Ts.ToString("ddd d.MM.yyyy", Kul), Godz = w.Ts.ToString("HH:mm"), Wart = OpisWpisu(w), Strz = "", Stan = RodzajWpisu(w) + (string.IsNullOrEmpty(w.Notatka) ? "" : " · " + w.Notatka), Kol = KolorWpisu(w), Kosz = "🗑" });
            lista = lista.OrderByDescending(x => x.Ts).ToList();
            var lt = Txt(lista.Count(x => x.W == null) + T(" odczytów") + (lista.Any(x => x.W != null) ? " · " + lista.Count(x => x.W != null) + T(" wpisów") : ""), 13, Dim); lt.VerticalAlignment = VerticalAlignment.Center; gora.Children.Add(lt); d.Children.Add(gora);
            FrameworkElementFactory Kol(string sciezka, double szer, bool kolor, bool gruby = false)
            {
                var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetBinding(TextBlock.TextProperty, new Binding(sciezka)); t.SetValue(FrameworkElement.WidthProperty, szer); t.SetValue(TextBlock.FontSizeProperty, 13.0);
                if (kolor) t.SetBinding(TextBlock.ForegroundProperty, new Binding("Kol")); else t.SetValue(TextBlock.ForegroundProperty, sciezka == "Data" ? Dim : Fg);
                if (gruby) t.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); return t;
            }
            var nag = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 4) };
            foreach (var (n, s) in new[] { (T("Data"), 150.0), (T("Godzina"), 80.0), (T("Wartość"), 130.0), (T("Trend"), 60.0), (T("Stan"), 260.0), ("", 30.0) }) { var t = Txt(n, 11.5, Dim); t.Width = s; nag.Children.Add(t); }
            DockPanel.SetDock(nag, Dock.Top); d.Children.Add(nag);
            var wiersz = new FrameworkElementFactory(typeof(Border)); wiersz.SetValue(Border.PaddingProperty, new Thickness(10, 5, 0, 5)); wiersz.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(0x16, 255, 255, 255))); wiersz.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            var sp = new FrameworkElementFactory(typeof(StackPanel)); sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            sp.AppendChild(Kol("Data", 150, false)); sp.AppendChild(Kol("Godz", 80, false)); sp.AppendChild(Kol("Wart", 130, true, true)); sp.AppendChild(Kol("Strz", 60, true)); sp.AppendChild(Kol("Stan", 260, true)); var kosz = Kol("Kosz", 30, false); kosz.SetValue(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand); kosz.SetValue(FrameworkElement.TagProperty, "usun"); kosz.SetValue(FrameworkElement.ToolTipProperty, T("Usuń ten wpis (pomyłka)")); sp.AppendChild(kosz);
            wiersz.AppendChild(sp);
            var ic = new ItemsControl { ItemTemplate = new DataTemplate { VisualTree = wiersz }, ItemsSource = lista, ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel))) };
            ic.MouseLeftButtonUp += (s, e) => { if (e.OriginalSource is TextBlock tb && tb.Tag as string == "usun" && tb.DataContext is PozDziennika pd && pd.W is Wpis w) UsunWpis(w); };
            VirtualizingPanel.SetIsVirtualizing(ic, true); VirtualizingPanel.SetVirtualizationMode(ic, VirtualizationMode.Recycling);
            var sv = new FrameworkElementFactory(typeof(ScrollViewer)); sv.SetValue(ScrollViewer.CanContentScrollProperty, true); sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto); sv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
            ic.Template = new ControlTemplate(typeof(ItemsControl)) { VisualTree = sv };
            d.Children.Add(ic); return d;
        }

        // ---------- zapis: CSV, HTML, PDF (raport dla lekarza; PDF drukuje Microsoft Edge z Windows, bez dodatkowych programów) ----------
        async void Eksport(string typ)
        {
            if (histWsz == null) return;
            var (od, doT) = HistOkres(); var p = histWsz.Where(x => x.Ts >= od && x.Ts < doT && x.Mg > 10).ToList();
            if (p.Count < 2) { HistInfo(T("Brak odczytów w tym okresie – nie ma czego zapisać"), Hi); return; }
            string osoba = null; bool en = Velivo.Jezyk.EnG;
            if (typ != "csv") { var dp = DanePacjenta(); if (dp == null) return; (osoba, en) = dp.Value; }
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = T("glukoza ") + od.ToString("yyyy-MM-dd") + (histDni > 1 ? "_" + doT.AddDays(-1).ToString("yyyy-MM-dd") : "") + "." + typ, Filter = typ.ToUpperInvariant() + "|*." + typ, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            if (dlg.ShowDialog(hist) != true) return;
            string f = dlg.FileName;
            try
            {
                if (typ == "csv") { var wp = Wpisy.Wszystkie.Where(x => x.Ts >= od && x.Ts < doT).ToList(); await Task.Run(() => File.WriteAllText(f, Csv(p, wp), new UTF8Encoding(true))); }
                else
                {
                    string html = Raport(p, od, doT, osoba, en);
                    if (typ == "html") File.WriteAllText(f, html, new UTF8Encoding(false));
                    else
                    {
                        HistInfo(T("Tworzę PDF…"), Dim);
                        if (!await Task.Run(() => Pdf(html, f)))
                        {
                            f = System.IO.Path.ChangeExtension(f, ".html"); File.WriteAllText(f, html, new UTF8Encoding(false));
                            HistInfo(T("Nie udało się utworzyć PDF (brak Microsoft Edge) – zapisałem raport HTML: ") + f + T(" · w przeglądarce Ctrl+P → Zapisz jako PDF"), Hi); Otworz(f); return;
                        }
                    }
                }
                HistInfo(T("Zapisano: ") + f, Ok); Otworz(f);
            }
            catch (Exception ex) { Dane.Log("zapis raportu: " + ex); HistInfo(T("Nie udało się zapisać: ") + ex.Message, Bad); }
        }
        static void Otworz(string f) { try { if (f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", "/select,\"" + f + "\""); else Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception ex) { Dane.Log("otwieranie: " + ex.Message); } }

        // CSV: każda komórka w cudzysłowie - spacja („Waga (kg)”, „insulina szybka”) ani średnik nie rozbijają kolumn (LibreOffice dzieli też po spacji)
        internal static string CsvWiersz(params string[] k) => string.Join(";", k.Select(x => "\"" + (x ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"")) + "\r\n";
        static string Csv(List<Dane.Odczyt> p, List<Wpis> wp)
        {
            var sb = new StringBuilder(); string[] Kol(string t) => T(t).Split(';');
            if (wp.Count > 0)
            {
                sb.Append(CsvWiersz(T("Wpisy"))).Append(CsvWiersz(Kol("Data;Godzina;Rodzaj;Nazwa;Wartość;Notatka")));
                foreach (var w in wp.OrderBy(x => x.Ts)) sb.Append(CsvWiersz(w.Ts.ToString("yyyy-MM-dd"), w.Ts.ToString("HH:mm"), RodzajWpisu(w).Substring(2).Trim(), w.Rodzaj == "sensor" ? "" : w.Nazwa, OpisWpisu(w), w.Notatka));
                sb.Append("\r\n").Append(CsvWiersz(T("Odczyty")));
            }
            sb.Append(CsvWiersz(Kol("Data;Godzina;mmol/L;mg/dL;Trend")));
            foreach (var o in p) sb.Append(CsvWiersz(o.Ts.ToString("yyyy-MM-dd"), o.Ts.ToString("HH:mm"), Mmol(o.Mg).ToString("0.0", Kul), Math.Round(o.Mg).ToString(CultureInfo.InvariantCulture), Strzalka(o.Trend)));
            return sb.ToString();
        }

        // 💾 kopia zapasowa historii (ten sam plik .jsonl co dawny Glucose Monitor) i przywracanie – łączy z obecną historią, bez powtórek
        void KopiaHistorii()
        {
            if (!File.Exists(Dane.PlikHist)) { MessageBox.Show(T("Historia jest jeszcze pusta – nie ma czego zapisać."), "Velivo Glucose Monitor"); return; }
            var d = new Microsoft.Win32.SaveFileDialog { Title = T("Zapisz kopię zapasową historii"), FileName = "glucose_backup_" + DateTime.Now.ToString("yyyyMMdd") + ".jsonl", Filter = "JSONL|*.jsonl", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            if (d.ShowDialog() != true) return;
            try { File.Copy(Dane.PlikHist, d.FileName, true); var wl = Wpisy.Wszystkie; if (wl.Count > 0) File.AppendAllLines(d.FileName, wl.Select(x => Dane.Json.Serialize(new Dictionary<string, object> { ["wpis"] = Wpisy.Do(x) })), new UTF8Encoding(false));   // wpisy (insulina, glukometr, waga, ciśnienie) w tym samym pliku – dawny program je pomija
 tray?.ShowBalloonTip(5000, "Velivo Glucose Monitor", T("Kopia historii zapisana: ") + d.FileName, System.Windows.Forms.ToolTipIcon.Info); }
            catch (Exception ex) { Dane.Log("kopia historii: " + ex.Message); MessageBox.Show(T("Nie udało się zapisać: ") + ex.Message, "Velivo Glucose Monitor", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
        async void PrzywrocHistorie()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("Wybierz kopię zapasową historii"), Filter = "JSONL|*.jsonl|" + T("Wszystkie pliki") + "|*.*" };
            if (d.ShowDialog() != true) return;
            try
            {
                string f = d.FileName; int n = await Task.Run(() => Dane.DopiszHistorie(Dane.Historia(TimeSpan.FromDays(Dane.DniHistorii), f)) + Wpisy.Dolacz(File.ReadLines(f).Where(l => l.StartsWith("{\"wpis\"", StringComparison.Ordinal)).Select(l => { try { return Wpisy.Z(Dane.Json.Deserialize<Dictionary<string, Dictionary<string, object>>>(l)["wpis"]); } catch (Exception) { return null; } }).Where(x => x != null).ToList()));   // tylko ostatnie 90 dni - starsze i tak by zniknęły
                wykres = Dane.Historia(TimeSpan.FromHours(24)); Pokazuj(); if (hist != null) { histWsz = await Task.Run(() => Dane.Historia(TimeSpan.FromDays(Dane.DniHistorii + 1))); HistPokaz(); }
                MessageBox.Show(n > 0 ? T("Przywrócono odczytów: ") + n : T("Wszystkie odczyty z tej kopii są już w historii."), "Velivo Glucose Monitor", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { Dane.Log("przywracanie historii: " + ex.Message); MessageBox.Show(T("Nie udało się wczytać kopii: ") + ex.Message, "Velivo Glucose Monitor", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        static bool Pdf(string html, string f)
        {
            string edge = new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }
                .Select(d => System.IO.Path.Combine(d, "Microsoft", "Edge", "Application", "msedge.exe")).FirstOrDefault(File.Exists);
            if (edge == null) return false;
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "velivo-glukoza-raport"); Directory.CreateDirectory(tmp);
            string zr = System.IO.Path.Combine(tmp, "raport.html"); File.WriteAllText(zr, html, new UTF8Encoding(false));
            try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { return false; }
            var ps = new ProcessStartInfo(edge, "--headless --disable-gpu --no-first-run --user-data-dir=\"" + System.IO.Path.Combine(tmp, "profil") + "\" --no-pdf-header-footer --print-to-pdf=\"" + f + "\" \"" + new Uri(zr).AbsoluteUri + "\"") { UseShellExecute = false, CreateNoWindow = true };   // osobny profil – działa także przy otwartym Edge
            using (var pr = Process.Start(ps)) if (!pr.WaitForExit(60000)) { try { pr.Kill(); } catch (Exception) { } }
            return File.Exists(f) && new FileInfo(f).Length > 0;
        }

        // 🩺 raport dla lekarza (wzór: raport PDF dawnego Glucose Monitor): dane pacjenta, karty wyników, historia, wzorzec dobowy, średnie 3 h, percentyle, analiza kliniczna
        (string osoba, bool en)? DanePacjenta()
        {
            var w = new Window { Title = T("Dane pacjenta do raportu"), Owner = hist, WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), ShowInTaskbar = false };
            var sp = new StackPanel { Margin = new Thickness(22, 18, 22, 18), Width = 340 };
            sp.Children.Add(Txt(T("Dane pacjenta do raportu"), 16, Fg, true));
            var op = Txt(T("Imię i nazwisko pojawią się w nagłówku raportu (można zostawić puste)."), 12, Dim); op.Margin = new Thickness(0, 4, 0, 14); sp.Children.Add(op);
            var cz = (libre.Pacjent ?? "").Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            TextBox Pole(string n, string v) { sp.Children.Add(Txt(n, 11.5, Dim)); var t = new TextBox { Text = v ?? "", Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 3, 0, 10), FontSize = 14 }; sp.Children.Add(t); return t; }
            var im = Pole(T("Imię"), Dane.Get("raport-imie") ?? (cz.Length > 0 ? cz[0] : ""));
            var na = Pole(T("Nazwisko"), Dane.Get("raport-nazwisko") ?? (cz.Length > 1 ? cz[1] : ""));
            bool en = Velivo.Jezyk.EnG; var jw = new Border();
            void Jez() => jw.Child = Wybor(new[] { "PL", "EN" }, en ? 1 : 0, i => { en = i == 1; Jez(); });
            Jez(); var jr = new DockPanel { Margin = new Thickness(0, 2, 0, 18) }; DockPanel.SetDock(jw, Dock.Right); jr.Children.Add(jw); var jt = Txt(T("Język raportu"), 12.5, Dim); jt.VerticalAlignment = VerticalAlignment.Center; jr.Children.Add(jt); sp.Children.Add(jr);
            bool ok = false; var przy = new StackPanel { Orientation = Orientation.Horizontal };
            przy.Children.Add(Przycisk(T("Utwórz raport"), () => { ok = true; w.Close(); }, true)); przy.Children.Add(Przycisk(T("Anuluj"), () => w.Close()));
            sp.Children.Add(przy); w.Content = sp;
            w.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { ok = true; w.Close(); } else if (e.Key == System.Windows.Input.Key.Escape) w.Close(); };
            w.Loaded += (s, e) => im.Focus(); w.ShowDialog();
            if (!ok) return null;
            Dane.Put("raport-imie", im.Text.Trim()); Dane.Put("raport-nazwisko", na.Text.Trim());
            return ((im.Text.Trim() + " " + na.Text.Trim()).Trim(), en);
        }

        string Raport(List<Dane.Odczyt> p, DateTime od, DateTime doT, string osoba, bool en)
        {
            bool byl = Velivo.Jezyk.EnG; Velivo.Jezyk.EnG = en;   // liczby, daty i jednostki w języku raportu
            try { return RaportHtml(p, od, doT, osoba, en); } finally { Velivo.Jezyk.EnG = byl; }
        }

        const string RTeal = "#0B3D4C", RPas = "#BFE3C5", RLo = "#B3261E", RHi = "#8A5A00";
        static string F1(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        string RaportHtml(List<Dane.Odczyt> p, DateTime od, DateTime doT, string osoba, bool en)
        {
            string L(string pl, string an) => en ? an : pl; string E(string t) => System.Net.WebUtility.HtmlEncode(t);
            var s = Sta.Z(p); string J = Jedn; string P(double v) => v.ToString("0.#", Kul) + "%";
            int dni = (int)Math.Round((doT - od).TotalDays); var teraz = DateTime.Now;
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html lang=\"").Append(en ? "en" : "pl").Append("\"><meta charset=\"utf-8\"><title>").Append(E(L("Raport glikemii", "Glycemic report"))).Append("</title><style>");
            sb.Append("@page{size:A4;margin:12mm}body{font-family:'Segoe UI',Arial,sans-serif;color:#1d2a33;margin:0;font-size:12.5px}.hd{display:flex;justify-content:space-between;align-items:flex-end;border-bottom:2px solid ").Append(RTeal).Append(";padding-bottom:10px}");
            sb.Append(".t{font-size:24px;font-weight:700;color:").Append(RTeal).Append("}.st{color:#4a5a63}.r{text-align:right;color:#4a5a63;font-size:11.5px;line-height:1.6}.pt{background:#E3EEF1;border-left:4px solid ").Append(RTeal).Append(";border-radius:4px;padding:10px 14px;margin:14px 0}.nm{font-size:17px;font-weight:700;color:").Append(RTeal).Append("}");
            sb.Append(".g{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}.k{border:1px solid #C9DDE3;border-radius:6px;text-align:center;padding:8px 4px}.k .n{font-size:10.5px;color:#4a5a63;text-transform:uppercase;letter-spacing:.5px}.k .v{font-size:19px;font-weight:700;color:").Append(RTeal).Append("}.k .u{font-size:11.5px;color:#4a5a63;font-weight:400}");
            sb.Append("h3{font-size:12px;letter-spacing:.6px;text-transform:uppercase;color:").Append(RTeal).Append(";border-bottom:1px solid #C9DDE3;padding-bottom:4px;margin:18px 0 8px}.pn{background:#F0F5F7;border:1px solid #C9DDE3;border-radius:6px;padding:8px 10px}.sec{page-break-inside:avoid}svg{width:100%;height:auto;display:block}");
            sb.Append(".lg{display:flex;gap:18px;font-size:11px;color:#4a5a63;margin-top:4px;flex-wrap:wrap}.lg i{display:inline-block;width:14px;height:10px;margin-right:5px;vertical-align:middle;border-radius:2px}.an p{margin:0 0 8px;line-height:1.55}.an ul{margin:0 0 8px 20px;padding:0}.ft{margin-top:14px;border-top:1px solid #C9DDE3;padding-top:6px;text-align:center;color:#8a99a3;font-size:10.5px}</style><body>");
            sb.Append("<div class=hd><div><div class=t>Velivo Glucose Monitor</div><div class=st>").Append(E(L("Raport glikemii", "Glycemic report"))).Append("</div></div><div class=r>")
              .Append(E(L("Wygenerowano: ", "Generated: ") + teraz.ToString("dd.MM.yyyy HH:mm"))).Append("<br>").Append(E(L("Okres: ", "Period: ") + od.ToString("dd.MM.yyyy") + " – " + doT.AddDays(-1).ToString("dd.MM.yyyy"))).Append("<br>")
              .Append(E(dni + L(" dni • ", " days • ") + s.N + L(" odczytów", " readings"))).Append("</div></div>");
            sb.Append("<div class=pt><div class=nm>").Append(E(string.IsNullOrEmpty(osoba) ? "—" : osoba)).Append("</div><div class=st>").Append(E(L("Jednostka: ", "Unit: ") + J + " • " + L("Norma: ", "Target range: ") + Os(MgN) + " – " + Os(MgW) + " " + J)).Append("</div></div>");
            sb.Append("<div class=g>");
            void K(string n, string v, string u, string kol = null) => sb.Append("<div class=k><div class=n>").Append(E(n)).Append("</div><div class=v").Append(kol != null ? " style=\"color:" + kol + "\"" : "").Append(">").Append(E(v)).Append(u.Length > 0 ? " <span class=u>" + E(u) + "</span>" : "").Append("</div></div>");
            K(L("Średnia", "Average"), Fmt(s.Avg), J); K(L("TIR w normie", "Time in range"), P(s.Tir), "", s.Tir >= 70 ? "#2E7D4F" : RHi); K("eHbA1c", P(s.Hba), ""); K("CV%", P(s.Cv), "", s.Cv < 36 ? "#2E7D4F" : RHi);
            K("Min", Fmt(s.Min), J, s.Min < MgN ? RLo : null); K("Max", Fmt(s.Max), J, s.Max > MgW ? RHi : null); K("SD", Fmt(s.Sd), J); K(L("Odczyty", "Readings"), s.N.ToString(Kul), "");
            sb.Append("</div>");
            string Lg(params (string kol, string txt, bool kropka)[] el) { var b = new StringBuilder("<div class=lg>"); foreach (var x in el) b.Append("<span><i style=\"background:").Append(x.kol).Append(x.kropka ? ";border-radius:50%;width:9px;height:9px" : "").Append("\"></i>").Append(E(x.txt)).Append("</span>"); return b.Append("</div>").ToString(); }
            string norma = L("Norma (", "Target (") + Os(MgN) + "–" + Os(MgW) + " " + J + ")";
            sb.Append("<div class=sec><h3>").Append(E(L("Historia glukozy", "Glucose history"))).Append("</h3><div class=pn>").Append(SvgHistoria(p, od, doT)).Append(Lg((RTeal, L("Odczyty glukozy", "Glucose readings"), false), (RPas, norma, false), (RLo, L("Hipoglikemia", "Hypoglycemia"), true), (RHi, L("Hiperglikemia", "Hyperglycemia"), true))).Append("</div></div>");
            sb.Append("<div class=sec><h3>").Append(E(L("Wzorzec dobowy (AGP)", "Daily pattern (AGP)"))).Append("</h3><div class=pn>").Append(SvgGodziny(p)).Append(Lg((RTeal, L("Średnia godzinowa", "Hourly average"), false), (RPas, L("Norma", "Target"), false), ("#E8F3EB;border:1px solid #6E9A86", L("Słupki: zakres min–max w godzinie", "Bars: min–max range per hour"), false))).Append("</div></div>");
            sb.Append("<div class=sec><h3>").Append(E(L("Średnie stężenie glukozy (przedziały 3 h)", "Average glucose (3-hour intervals)"))).Append("</h3><div class=pn>").Append(Svg3h(p)).Append(Lg((RPas, norma.Replace(L("Norma", "Target"), L("W normie", "In range")), false), (RLo, L("Poniżej normy", "Below range"), true), (RHi, L("Powyżej normy", "Above range"), true))).Append("</div></div>");
            sb.Append("<div class=sec><h3>").Append(E(L("Wzorzec dobowy glukozy (percentyle)", "Daily glucose pattern (percentiles)"))).Append("</h3><div class=pn>").Append(SvgPercentyle(p)).Append(Lg(("#D3E3E8", L("Percentyl 10–90", "Percentile 10–90"), false), ("#9FBCC6", L("Percentyl 25–75 (IQR)", "Percentile 25–75 (IQR)"), false), (RTeal, L("Mediana (percentyl 50)", "Median (50th percentile)"), false))).Append("</div></div>");
            var wp = Wpisy.Wszystkie.Where(x => x.Ts >= od && x.Ts < doT).ToList();
            if (wp.Count > 0)
            {
                sb.Append("<div class=sec><h3>").Append(E(L("Dzienniczek: insulina, glukometr, waga i ciśnienie", "Diary: insulin, meter, weight and blood pressure"))).Append("</h3><div class=pn><table style=\"width:100%;border-collapse:collapse;font-size:11.5px\"><tr style=\"color:#4a5a63;text-align:left\">");
                foreach (var h in new[] { L("Dzień", "Day"), L("Insulina szybka", "Rapid insulin"), L("Insulina długa", "Long-acting insulin"), L("Glukometr", "Meter"), L("Waga", "Weight"), L("Ciśnienie", "Blood pressure") }) sb.Append("<th style=\"padding:4px 6px;border-bottom:1px solid #C9DDE3\">").Append(E(h)).Append("</th>");
                sb.Append("</tr>");
                foreach (var dz in wp.GroupBy(x => x.Ts.Date).OrderByDescending(x => x.Key))
                {
                    string Ins(string r) { var l = dz.Where(x => x.Rodzaj == r).OrderBy(x => x.Ts).ToList(); return l.Count == 0 ? "–" : string.Join(", ", l.Select(x => x.Ts.ToString("HH:mm") + " " + x.Wart.ToString("0.#", Kul))) + (l.Count > 1 ? " (" + L("razem ", "total ") + l.Sum(x => x.Wart).ToString("0.#", Kul) + ")" : "") + L(" j.", " U"); }
                    string Lst(string r, Func<Wpis, string> f) { var l = dz.Where(x => x.Rodzaj == r).OrderBy(x => x.Ts).ToList(); return l.Count == 0 ? "–" : string.Join(", ", l.Select(x => x.Ts.ToString("HH:mm") + " " + f(x))); }
                    sb.Append("<tr>");
                    foreach (var c in new[] { dz.Key.ToString("ddd dd.MM", Kul), Ins("szybka"), Ins("dluga"), Lst("glukometr", x => Fmt(x.Wart)), Lst("waga", x => x.Wart.ToString("0.0", Kul) + " kg"), Lst("cisnienie", x => x.Wart.ToString("0") + "/" + x.Wart2.ToString("0") + (x.Wart3 > 0 ? " (" + x.Wart3.ToString("0") + ")" : "")) })
                        sb.Append("<td style=\"padding:4px 6px;border-bottom:1px solid #e3ecef;vertical-align:top\">").Append(E(c)).Append("</td>");
                    sb.Append("</tr>");
                }
                sb.Append("</table><div style=\"font-size:10.5px;color:#4a5a63;margin-top:4px\">").Append(E(L("Wpisy wprowadzone ręcznie przez pacjenta w programie. Glukometr w ", "Entries made manually by the patient in the app. Meter in ") + J + L(", ciśnienie w mmHg (w nawiasie tętno).", ", blood pressure in mmHg (pulse in brackets)."))).Append("</div></div></div>");
            }
            sb.Append("<div class=sec><h3>").Append(E(L("Analiza kliniczna", "Clinical analysis"))).Append("</h3><div class=\"pn an\">").Append(Analiza(p, s, dni, en)).Append("</div></div>");
            sb.Append("<div class=ft>Velivo Glucose Monitor • ").Append(E(teraz.ToString("dd.MM.yyyy HH:mm"))).Append(string.IsNullOrEmpty(osoba) ? "" : " • " + E(osoba)).Append("</div></body></html>");
            return sb.ToString();
        }

        // analiza kliniczna – te same progi i zdania co raport dawnego Glucose Monitor (PL / EN)
        static string Analiza(List<Dane.Odczyt> p, Sta s, int dni, bool en)
        {
            string L(string pl, string an) => en ? an : pl; string P(double v) => v.ToString("0.#", Kul) + "%"; string B(string t) => "<strong>" + System.Net.WebUtility.HtmlEncode(t) + "</strong>";
            string J = Jedn; double tir = Math.Round(s.Tir, 1), tbr = Math.Round(s.Low + s.VLow, 1), tbrV = Math.Round(s.VLow, 1), tar = Math.Round(s.High + s.VHigh, 1), tarV = Math.Round(s.VHigh, 1), cv = Math.Round(s.Cv, 1), hba = Math.Round(s.Hba, 1);
            double? Godz(params int[] h) { var l = p.Where(x => h.Contains(x.Ts.Hour)).ToList(); return l.Count > 3 ? l.Average(x => x.Mg) : (double?)null; }
            double? czczo = Godz(5, 6, 7), noc = Godz(0, 1, 2, 3, 4), posilek = Godz(8, 9, 12, 13, 18, 19);
            var sb = new StringBuilder();
            string ctrl = tir >= 70 ? L("dobra", "good") : tir >= 50 ? L("umiarkowana, wymagająca optymalizacji", "moderate, requiring optimization") : L("niewystarczająca, wymagająca weryfikacji leczenia", "suboptimal, requiring significant therapeutic review");
            string hbc = hba < 7 ? L("w granicach zalecanego celu terapeutycznego (<7,0%)", "within the recommended target (<7.0%)") : hba < 8 ? L("nieznacznie powyżej zalecanego celu", "slightly above the recommended target") : hba < 9 ? L("powyżej celu terapeutycznego — wymaga uwagi", "above target — requires attention") : L("znacznie powyżej celu — zalecana pilna weryfikacja leczenia", "significantly above target — immediate therapeutic review recommended");
            string Esc(string t) => System.Net.WebUtility.HtmlEncode(t);
            sb.Append("<p>").Append(en
                ? "The analysis covers " + B(dni + " days") + " of continuous glucose monitoring comprising " + B(s.N + " readings") + ". Mean glucose was " + B(Fmt(s.Avg) + " " + J) + ", corresponding to an estimated HbA1c of " + B(P(hba)) + ", which is " + Esc(hbc) + ". Overall glycemic control is " + B(ctrl) + "; time in range (TIR) was " + B(P(tir)) + " (recommended target ≥70%)."
                : "Analiza obejmuje " + B(dni + " dni") + " ciągłego monitorowania glikemii, łącznie " + B(s.N + " odczytów") + ". Średnia glikemia wyniosła " + B(Fmt(s.Avg) + " " + J) + ", co odpowiada szacowanemu HbA1c " + B(P(hba)) + " — " + Esc(hbc) + ". Ogólna kontrola glikemii jest " + B(ctrl) + "; czas w zakresie docelowym (TIR) wyniósł " + B(P(tir)) + " (zalecany cel ≥70%).").Append("</p>");
            string hypo = tbr < 1 ? L("Hipoglikemia była nieistotna (" + P(tbr) + " odczytów poniżej zakresu docelowego).", "Hypoglycemia was negligible (" + P(tbr) + " of readings below target range).")
                : tbr < 4 ? L("Odnotowano nieznaczną hipoglikemię (" + P(tbr) + " poniżej zakresu; zalecany cel <4%). Wskazana dalsza redukcja.", "Minor hypoglycemia was observed (" + P(tbr) + " of readings below target; recommended <4%). Further reduction is advisable.")
                : L("Odnotowano klinicznie istotną hipoglikemię: ", "Clinically significant hypoglycemia was recorded: ") + P(tbr) + L(" czasu poniżej zakresu", " of time below target") + (tbrV > 1 ? L(", w tym ", ", including ") + P(tbrV) + L(" w zakresie bardzo niskim (<", " in the very low range (<") + Os(3.0 * 18.018) + " " + J + ")" : "") + L(" — wymagana pilna weryfikacja leczenia.", " — urgent therapeutic adjustment recommended.");
            string hyper = tar < 10 ? L("Hiperglikemia była minimalna (" + P(tar) + " powyżej zakresu docelowego).", "Hyperglycemia was minimal (" + P(tar) + " above target).")
                : tar < 25 ? L("Odnotowano umiarkowaną hiperglikemię (" + P(tar) + " czasu powyżej zakresu); wskazana optymalizacja terapii.", "Moderate hyperglycemia was present (" + P(tar) + " of time above target); therapy optimisation is advisable.")
                : L("Stwierdzono istotną hiperglikemię: ", "Significant hyperglycemia was recorded: ") + P(tar) + L(" czasu powyżej zakresu", " of time above target") + (tarV > 5 ? L(", w tym ", ", including ") + P(tarV) + L(" w zakresie bardzo wysokim (>", " in the very high range (>") + Os(MgBW) + " " + J + ")" : "") + L(" — należy rozważyć intensyfikację leczenia.", " — intensification of treatment should be considered.");
            sb.Append("<p>").Append(Esc(hypo + " " + hyper)).Append("</p>");
            string cva = cv < 27 ? L("bardzo dobrą stabilnością glikemii", "excellent glycemic stability") : cv < 36 ? L("akceptowalną stabilnością glikemii", "acceptable glycemic stability") : L("podwyższoną zmiennością glikemii", "elevated glycemic variability");
            cva += " (CV = " + P(cv) + L("; cel <36%)", "; target <36%)") + (cv >= 36 ? L(" — niezależnie zwiększa ryzyko sercowo-naczyniowe i może wiązać się z nierozpoznanymi epizodami hipoglikemii", " — this independently increases cardiovascular risk and may reflect undetected hypoglycemia") : "");
            var p3 = new StringBuilder(L("Odchylenie standardowe wyniosło ", "Standard deviation was ") + B(Fmt(s.Sd) + " " + J) + L(". Profil cechował się ", ". The profile demonstrates ") + Esc(cva) + ".");
            if (czczo is double f) p3.Append(L(" Średnia glikemia na czczo (05:00–08:00): ", " Mean fasting glucose (05:00–08:00): ")).Append(B(Fmt(f) + " " + J)).Append('.');
            if (noc is double n) p3.Append(L(" Średnia glikemia nocna (00:00–05:00): ", " Nocturnal average (00:00–05:00): ")).Append(B(Fmt(n) + " " + J)).Append(Esc(n < MgN ? L(" — ryzyko hipoglikemii nocnej", " — nocturnal hypoglycemia risk") : n > MgW ? L(" — hiperglikemia nocna", " — nocturnal hyperglycemia") : L(" — w zakresie docelowym", " — within target"))).Append('.');
            if (posilek is double pp) p3.Append(L(" Średnia poposiłkowa: ", " Postprandial average: ")).Append(B(Fmt(pp) + " " + J)).Append('.');
            sb.Append("<p>").Append(p3).Append("</p>");
            var z = new List<string>();
            if (tir < 70) z.Add(L("Weryfikacja i optymalizacja leczenia w celu poprawy TIR (aktualnie " + P(tir) + ", cel ≥70%)", "Review therapy to improve Time in Range (current " + P(tir) + " vs target ≥70%)"));
            if (tbr >= 4) z.Add(L("Analiza i redukcja ryzyka hipoglikemii — rozważenie korekty dawek insuliny/dawki podstawowej (TBR " + P(tbr) + ", cel <4%)", "Investigate hypoglycemia — consider adjusting insulin doses/basal rates (TBR " + P(tbr) + ", target <4%)"));
            if (tbrV > 1) z.Add(L("Zarejestrowano epizody bardzo niskiej glikemii (" + P(tbrV) + ") — pilna weryfikacja strategii prewencji hipoglikemii", "Very low glucose episodes recorded (" + P(tbrV) + ") — urgent hypoglycemia prevention strategy review"));
            if (tar >= 25) z.Add(L("Istotna hiperglikemia (" + P(tar) + " TAR) — rozważenie intensyfikacji leczenia", "Significant hyperglycemia (" + P(tar) + " TAR) — consider treatment intensification"));
            if (cv >= 36) z.Add(L("Wysoka zmienność glikemii (CV " + P(cv) + ") — analiza składu posiłków, aktywności fizycznej i harmonogramu podawania insuliny", "High variability (CV " + P(cv) + ") — review meal composition, activity patterns and insulin timing"));
            if (noc is double n1 && n1 < MgN) z.Add(L("Ryzyko hipoglikemii nocnej — weryfikacja dawki insuliny podstawowej i węglowodanów przed snem", "Nocturnal hypoglycemia risk — review bedtime insulin and pre-sleep carbohydrate intake"));
            if (noc is double n2 && n2 > MgW) z.Add(L("Hiperglikemia nocna — rozważenie korekty dawki insuliny podstawowej lub zarządzania kolacją", "Nocturnal hyperglycemia — consider adjusting basal insulin or evening meal management"));
            if (z.Count == 0) z.Add(L("Kontynuacja aktualnego leczenia — parametry glikemii mieszczą się w granicach zalecanych lub są bliskie celom terapeutycznym", "Continue current therapy — glycemic parameters are within or close to recommended targets"));
            sb.Append("<p style=\"margin-bottom:4px\"><strong>").Append(L("Zalecenia kliniczne:", "Clinical recommendations:")).Append("</strong></p><ul>");
            foreach (var x in z) sb.Append("<li>").Append(Esc(x)).Append("</li>");
            sb.Append("</ul><p style=\"font-size:10.5px;color:#8a99a3;font-style:italic;margin:8px 0 0\">").Append(Esc(L("Niniejsza analiza została wygenerowana automatycznie przez program Velivo Glucose Monitor na podstawie danych CGM. Ma charakter pomocniczy i nie zastępuje oceny klinicznej lekarza.", "This analysis was generated automatically by Velivo Glucose Monitor from CGM data. It is a decision-support aid and does not replace a physician's clinical judgment."))).Append("</p>");
            return sb.ToString();
        }

        // wykresy raportu (SVG): wspólna oś z siatką, opisem jednostki i pasem normy
        static (StringBuilder sb, Func<double, double> Y) SvgOs(double lo, double hi, double H)
        {
            const double W = 1000, L = 52, R = 12, Gr = 22, Bm = 24;
            double Y(double mg) => Gr + (H - Bm - Gr) * (1 - (Math.Max(lo, Math.Min(hi, mg)) - lo) / (hi - lo));
            var sb = new StringBuilder("<svg viewBox=\"0 0 1000 " + F1(H) + "\" xmlns=\"http://www.w3.org/2000/svg\" font-family=\"Segoe UI,Arial\" font-size=\"11\" fill=\"#4a5a63\">");
            sb.Append("<text x=\"").Append(F1(L - 44)).Append("\" y=\"12\">").Append(Jedn).Append("</text>");
            sb.Append("<rect x=\"").Append(F1(L)).Append("\" y=\"").Append(F1(Y(MgW))).Append("\" width=\"").Append(F1(W - L - R)).Append("\" height=\"").Append(F1(Y(MgN) - Y(MgW))).Append("\" fill=\"").Append(RPas).Append("\" opacity=\".85\"/>");
            double krok = MgDl ? 50 : 2 * 18.018;
            for (double v = Math.Ceiling(lo / krok) * krok; v <= hi; v += krok) sb.Append("<line x1=\"").Append(F1(L)).Append("\" x2=\"").Append(F1(W - R)).Append("\" y1=\"").Append(F1(Y(v))).Append("\" y2=\"").Append(F1(Y(v))).Append("\" stroke=\"#dfe7ea\"/><text x=\"").Append(F1(L - 6)).Append("\" y=\"").Append(F1(Y(v) + 4)).Append("\" text-anchor=\"end\">").Append(MgDl ? Math.Round(v).ToString(CultureInfo.InvariantCulture) : Mmol(v).ToString("0.0", Kul)).Append("</text>");
            sb.Append("<line x1=\"").Append(F1(L)).Append("\" x2=\"").Append(F1(W - R)).Append("\" y1=\"").Append(F1(H - Bm)).Append("\" y2=\"").Append(F1(H - Bm)).Append("\" stroke=\"#4a5a63\"/>");
            return (sb, Y);
        }
        static double SvgX(double u) => 52 + u * (1000 - 52 - 12);
        static void SvgEt(StringBuilder sb, double x, double H, string t) => sb.Append("<text x=\"").Append(F1(x)).Append("\" y=\"").Append(F1(H - 7)).Append("\" text-anchor=\"middle\">").Append(t).Append("</text>");

        static string SvgHistoria(List<Dane.Odczyt> p, DateTime od, DateTime doT)
        {
            const double H = 250; var (lo, hi) = Skala(p.Select(x => x.Mg)); var (sb, Y) = SvgOs(lo, hi, H);
            double X(DateTime t) => SvgX((t - od).TotalMinutes / (doT - od).TotalMinutes); double h = (doT - od).TotalHours;
            if (h <= 26) for (int g = 0; g <= 24; g += 3) SvgEt(sb, X(od.AddHours(g)), H, g.ToString("00") + ":00");
            else { int k = (int)Math.Ceiling(h / 24 / 16); for (var t = od.Date; t < doT; t = t.AddDays(k)) SvgEt(sb, X(t), H, t.ToString("dd.MM")); }
            DateTime? pop = null; bool start = true; sb.Append("<path fill=\"none\" stroke=\"").Append(RTeal).Append("\" stroke-width=\"1.3\" stroke-linejoin=\"round\" d=\"");
            foreach (var o in p) { if (pop is DateTime pp && (o.Ts - pp).TotalMinutes > 35) start = true; sb.Append(start ? "M" : "L").Append(F1(X(o.Ts))).Append(' ').Append(F1(Y(o.Mg))).Append(' '); start = false; pop = o.Ts; }
            sb.Append("\"/>");
            foreach (var o in p) if (o.Mg < MgN || o.Mg > MgW) sb.Append("<circle cx=\"").Append(F1(X(o.Ts))).Append("\" cy=\"").Append(F1(Y(o.Mg))).Append("\" r=\"2.6\" fill=\"").Append(o.Mg < MgN ? RLo : RHi).Append("\"/>");
            return sb.Append("</svg>").ToString();
        }

        static string SvgGodziny(List<Dane.Odczyt> p)
        {
            const double H = 230; var g = Enumerable.Range(0, 24).Select(h => p.Where(x => x.Ts.Hour == h).Select(x => x.Mg).ToList()).ToArray();
            var (lo, hi) = Skala(g.Where(x => x.Count > 0).SelectMany(x => new[] { x.Min(), x.Max() })); var (sb, Y) = SvgOs(lo, hi, H); double kol = (1000 - 64) / 24.0;
            for (int h = 0; h < 24; h += 3) SvgEt(sb, SvgX(h / 24.0), H, h + "h");
            var sr = new StringBuilder();
            for (int h = 0; h < 24; h++)
            {
                if (g[h].Count == 0) continue; double xc = SvgX((h + 0.5) / 24), y1 = Y(g[h].Max()), y2 = Y(g[h].Min());
                sb.Append("<rect x=\"").Append(F1(xc - kol * 0.28)).Append("\" y=\"").Append(F1(y1)).Append("\" width=\"").Append(F1(kol * 0.56)).Append("\" height=\"").Append(F1(Math.Max(1, y2 - y1))).Append("\" fill=\"#E8F3EB\" fill-opacity=\".75\" stroke=\"#6E9A86\"/>");
                sr.Append(sr.Length == 0 ? "M" : "L").Append(F1(xc)).Append(' ').Append(F1(Y(g[h].Average()))).Append(' ');
            }
            sb.Append("<path fill=\"none\" stroke=\"").Append(RTeal).Append("\" stroke-width=\"2\" d=\"").Append(sr).Append("\"/>");
            for (int h = 0; h < 24; h++) if (g[h].Count > 0) sb.Append("<circle cx=\"").Append(F1(SvgX((h + 0.5) / 24))).Append("\" cy=\"").Append(F1(Y(g[h].Average()))).Append("\" r=\"3\" fill=\"").Append(RTeal).Append("\"/>");
            return sb.Append("</svg>").ToString();
        }

        static string Svg3h(List<Dane.Odczyt> p)
        {
            const double H = 230; var g = Enumerable.Range(0, 8).Select(i => p.Where(x => x.Ts.Hour / 3 == i).Select(x => x.Mg).ToList()).ToArray();
            var sr = g.Where(x => x.Count > 0).Select(x => x.Average()).ToList(); if (sr.Count == 0) return "";
            var (lo, hi) = Skala(sr); var (sb, Y) = SvgOs(lo, hi, H); double kol = (1000 - 64) / 8.0;
            for (int i = 0; i <= 8; i++) SvgEt(sb, SvgX(i / 8.0), H, (i * 3) + ":00");
            for (int i = 0; i < 8; i++)
            {
                if (g[i].Count == 0) continue; double a = g[i].Average(), xc = SvgX((i + 0.5) / 8), y = Y(a);
                string f = a < MgN ? "#F3C7C3" : a > MgW ? "#F2DFB8" : RPas, k = a < MgN ? RLo : a > MgW ? RHi : "#2E7D4F";
                sb.Append("<rect x=\"").Append(F1(xc - kol * 0.3)).Append("\" y=\"").Append(F1(y)).Append("\" width=\"").Append(F1(kol * 0.6)).Append("\" height=\"").Append(F1(H - 24 - y)).Append("\" rx=\"3\" fill=\"").Append(f).Append("\" stroke=\"").Append(k).Append("\"/>");
                sb.Append("<text x=\"").Append(F1(xc)).Append("\" y=\"").Append(F1(y - 6)).Append("\" text-anchor=\"middle\" font-weight=\"700\" font-size=\"12\" fill=\"#1d2a33\">").Append(Fmt(a)).Append("</text>");
            }
            return sb.Append("</svg>").ToString();
        }

        static string SvgPercentyle(List<Dane.Odczyt> p)
        {
            const double H = 220; var pr = Profil(p); var wsz = pr.Where(x => x != null).ToList(); if (wsz.Count == 0) return "<p>" + System.Net.WebUtility.HtmlEncode(T("Za mało odczytów na profil dobowy")) + "</p>";
            var (lo, hi) = Skala(wsz.SelectMany(x => new[] { x[1], x[5] })); var (sb, Y) = SvgOs(lo, hi, H); double X(int i) => SvgX((i + 0.5) / 48);
            for (int h = 0; h <= 24; h += 3) SvgEt(sb, SvgX(h / 24.0), H, h.ToString("00") + ":00");
            for (int i = 0; i < 48;)
            {
                if (pr[i] == null) { i++; continue; }
                int j = i; while (j < 48 && pr[j] != null) j++;
                List<Point> Lin(int k) { var l = new List<Point>(); for (int q = i; q < j; q++) l.Add(new Point(X(q), Y(pr[q][k]))); return l; }
                void Pasmo(int a, int b, string k) { var gora = Lin(b); var dol = Lin(a); dol.Reverse(); sb.Append("<path fill=\"").Append(k).Append("\" fill-opacity=\".8\" d=\"M").Append(F1(gora[0].X)).Append(' ').Append(F1(gora[0].Y)).Append(SvgBez(gora)).Append(" L").Append(F1(dol[0].X)).Append(' ').Append(F1(dol[0].Y)).Append(SvgBez(dol)).Append("Z\"/>"); }
                Pasmo(1, 5, "#D3E3E8"); Pasmo(2, 4, "#9FBCC6");
                var med = Lin(3); sb.Append("<path fill=\"none\" stroke=\"").Append(RTeal).Append("\" stroke-width=\"2.4\" d=\"M").Append(F1(med[0].X)).Append(' ').Append(F1(med[0].Y)).Append(SvgBez(med)).Append("\"/>");
                i = j;
            }
            return sb.Append("</svg>").ToString();
        }
    }
}
