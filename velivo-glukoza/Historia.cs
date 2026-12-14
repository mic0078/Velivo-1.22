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

namespace VelivoGlukoza
{
    // wiersz dziennika odczytów (publiczny – wiązanie WPF)
    public sealed class PozDziennika { public string Data { get; set; } public string Godz { get; set; } public string Wart { get; set; } public string Strz { get; set; } public string Stan { get; set; } public Brush Kol { get; set; } }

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
            try { var l = await Task.Run(() => Dane.Historia(TimeSpan.FromDays(3660))); if (hist == null) return; histWsz = l; HistPokaz(); }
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
            var pdf = Przycisk(T("🩺 Raport dla lekarza (PDF)"), () => Eksport("pdf"), true, T("Podsumowanie, wykres, profil dobowy, średnie godzinowe i dni z wybranego okresu – gotowe do wydruku")); pdf.Margin = new Thickness(0); eks.Children.Add(pdf);
            gora.Children.Add(eks);
            var lewo = new StackPanel { Orientation = Orientation.Horizontal };
            lewo.Children.Add(Wybor(new[] { T("1 dzień"), T("7 dni"), T("14 dni"), T("30 dni"), T("90 dni") }, Array.IndexOf(HistOpcje, histDni), i => { histDni = HistOpcje[i]; histKoniec = DateTime.Today.AddDays(1); HistPokaz(); }));
            var wstecz = Przycisk("◀", () => { histKoniec = histKoniec.AddDays(-histDni); HistPokaz(); }, false, T("Wcześniejszy okres")); wstecz.Margin = new Thickness(12, 0, 6, 0);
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
                if (histTab == 0) { cv.SizeChanged += (s, e) => Wykres(cv, p, od, doW, null); opis = T("Kolor linii: zielony – w normie · żółty – wysoko · czerwony – nisko · najedź myszą – wartość i godzina"); }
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

        // profil dobowy: 48 półgodzin, percentyle 5/25/50/75/95 (z sąsiednimi półgodzinami – gładko)
        static double[][] Profil(List<Dane.Odczyt> p)
        {
            var kos = Enumerable.Range(0, 48).Select(_ => new List<double>()).ToArray();
            foreach (var o in p) kos[(o.Ts.Hour * 60 + o.Ts.Minute) / 30].Add(o.Mg);
            var w = new double[48][];
            for (int i = 0; i < 48; i++) { var l = kos[(i + 47) % 48].Concat(kos[i]).Concat(kos[(i + 1) % 48]).OrderBy(x => x).ToList(); if (l.Count >= 5) w[i] = new[] { Pct(l, .05), Pct(l, .25), Pct(l, .5), Pct(l, .75), Pct(l, .95) }; }
            return w;
        }

        static void Agp(Canvas c, List<Dane.Odczyt> p)
        {
            c.Children.Clear(); if (c.ActualWidth < 80 || c.ActualHeight < 60) return;
            double W = c.ActualWidth, H = c.ActualHeight, L = 38, R = 10, Gr = 6, Bm = 22;
            var pr = Profil(p); var wsz = pr.Where(x => x != null).ToList();
            if (wsz.Count == 0) { var t = Txt(T("Za mało odczytów na profil dobowy"), 13, Dim); Canvas.SetLeft(t, 12); Canvas.SetTop(t, 10); c.Children.Add(t); return; }
            var (lo, hi) = Skala(wsz.SelectMany(x => new[] { x[0], x[4] }));
            var Y = Tlo(c, lo, hi, L, R, Gr, Bm); double X(int i) => L + (i + 0.5) / 48 * (W - L - R);
            for (int h = 0; h <= 24; h += 3) { double x = L + h / 24.0 * (W - L - R); c.Children.Add(new Line { X1 = x, X2 = x, Y1 = Gr, Y2 = H - Bm, Stroke = new SolidColorBrush(Color.FromArgb(0x10, 255, 255, 255)) }); var tb = Txt(h.ToString("00") + ":00", 11, Dim); tb.Width = 50; tb.TextAlignment = TextAlignment.Center; Canvas.SetLeft(tb, x - 25); Canvas.SetTop(tb, H - Bm + 4); c.Children.Add(tb); }
            var lb = Pedzel(Y, lo, hi);
            for (int i = 0; i < 48;)
            {
                if (pr[i] == null) { i++; continue; }
                int j = i; while (j < 48 && pr[j] != null) j++;
                void Pasmo(int a, int b, Color k) { var pg = new Polygon { Fill = new SolidColorBrush(k) }; for (int q = i; q < j; q++) pg.Points.Add(new Point(X(q), Y(pr[q][b]))); for (int q = j - 1; q >= i; q--) pg.Points.Add(new Point(X(q), Y(pr[q][a]))); c.Children.Add(pg); }
                Pasmo(0, 4, Color.FromArgb(0x30, 0x7C, 0x5C, 0xFF)); Pasmo(1, 3, Color.FromArgb(0x55, 0x2E, 0xD3, 0xC6));
                var m = new Polyline { Stroke = lb, StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round, Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 9, Opacity = 0.5, Color = Color.FromRgb(0x2E, 0xD3, 0xC6) } };
                for (int q = i; q < j; q++) m.Points.Add(new Point(X(q), Y(pr[q][2]))); c.Children.Add(m);
                i = j;
            }
        }

        // średnie godzinowe: słupek w kolorze zakresu, kreska 10–90 %, wartość nad słupkiem
        static void Slupki(Canvas c, List<Dane.Odczyt> p)
        {
            c.Children.Clear(); if (c.ActualWidth < 80 || c.ActualHeight < 60) return;
            double W = c.ActualWidth, H = c.ActualHeight, L = 38, R = 10, Gr = 18, Bm = 22;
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
                lista.Add(new PozDziennika { Data = o.Ts.ToString("ddd d.MM.yyyy", Kul), Godz = o.Ts.ToString("HH:mm"), Wart = Fmt(o.Mg) + " " + Jedn, Strz = Strzalka(o.Trend), Stan = Status(o.Mg), Kol = Kolor(o.Mg) });
            }
            var lt = Txt(lista.Count + T(" odczytów"), 13, Dim); lt.VerticalAlignment = VerticalAlignment.Center; gora.Children.Add(lt); d.Children.Add(gora);
            FrameworkElementFactory Kol(string sciezka, double szer, bool kolor, bool gruby = false)
            {
                var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetBinding(TextBlock.TextProperty, new Binding(sciezka)); t.SetValue(FrameworkElement.WidthProperty, szer); t.SetValue(TextBlock.FontSizeProperty, 13.0);
                if (kolor) t.SetBinding(TextBlock.ForegroundProperty, new Binding("Kol")); else t.SetValue(TextBlock.ForegroundProperty, sciezka == "Data" ? Dim : Fg);
                if (gruby) t.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); return t;
            }
            var nag = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 4) };
            foreach (var (n, s) in new[] { (T("Data"), 150.0), (T("Godzina"), 80.0), (T("Wartość"), 130.0), (T("Trend"), 60.0), (T("Stan"), 160.0) }) { var t = Txt(n, 11.5, Dim); t.Width = s; nag.Children.Add(t); }
            DockPanel.SetDock(nag, Dock.Top); d.Children.Add(nag);
            var wiersz = new FrameworkElementFactory(typeof(Border)); wiersz.SetValue(Border.PaddingProperty, new Thickness(10, 5, 0, 5)); wiersz.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(0x16, 255, 255, 255))); wiersz.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            var sp = new FrameworkElementFactory(typeof(StackPanel)); sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            sp.AppendChild(Kol("Data", 150, false)); sp.AppendChild(Kol("Godz", 80, false)); sp.AppendChild(Kol("Wart", 130, true, true)); sp.AppendChild(Kol("Strz", 60, true)); sp.AppendChild(Kol("Stan", 160, true));
            wiersz.AppendChild(sp);
            var ic = new ItemsControl { ItemTemplate = new DataTemplate { VisualTree = wiersz }, ItemsSource = lista, ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel))) };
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
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = T("glukoza ") + od.ToString("yyyy-MM-dd") + (histDni > 1 ? "_" + doT.AddDays(-1).ToString("yyyy-MM-dd") : "") + "." + typ, Filter = typ.ToUpperInvariant() + "|*." + typ, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            if (dlg.ShowDialog(hist) != true) return;
            string f = dlg.FileName;
            try
            {
                if (typ == "csv") await Task.Run(() => File.WriteAllText(f, Csv(p), new UTF8Encoding(true)));
                else
                {
                    string html = Raport(p, od, doT);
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

        static string Csv(List<Dane.Odczyt> p)
        {
            var sb = new StringBuilder(); sb.Append(T("Data;Godzina;mmol/L;mg/dL;Trend")).Append("\r\n");
            foreach (var o in p) sb.Append(o.Ts.ToString("yyyy-MM-dd")).Append(';').Append(o.Ts.ToString("HH:mm")).Append(';').Append(Mmol(o.Mg).ToString("0.0", Kul)).Append(';').Append(Math.Round(o.Mg).ToString(CultureInfo.InvariantCulture)).Append(';').Append(Strzalka(o.Trend)).Append("\r\n");
            return sb.ToString();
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

        // 🩺 raport dla lekarza: jasny, do druku A4 – podsumowanie, czas w zakresach, wykres, profil dobowy, średnie godzinowe, dni
        string Raport(List<Dane.Odczyt> p, DateTime od, DateTime doT)
        {
            var s = Sta.Z(p); var iv = CultureInfo.InvariantCulture; string E(string t) => System.Net.WebUtility.HtmlEncode(t);
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html lang=\"").Append(Velivo.Jezyk.EnG ? "en" : "pl").Append("\"><meta charset=\"utf-8\"><title>").Append(E(T("Raport glukozy"))).Append("</title><style>");
            sb.Append("@page{size:A4;margin:14mm}body{font-family:'Segoe UI',Arial,sans-serif;color:#1d2233;margin:0;font-size:12px}h1{font-size:20px;margin:0}h2{font-size:14px;margin:18px 0 6px;color:#4B2A6B}.top{display:flex;justify-content:space-between;align-items:flex-end;border-bottom:3px solid #7C5CFF;padding-bottom:8px}.m{color:#5b6178}");
            sb.Append(".g{display:grid;grid-template-columns:repeat(5,1fr);gap:6px}.k{border:1px solid #dde0ea;border-radius:8px;padding:6px 8px}.k b{display:block;font-size:17px}table{border-collapse:collapse;width:100%}td,th{border-bottom:1px solid #e4e6ee;padding:3px 5px;text-align:center}th{color:#5b6178;font-weight:600}.bar{display:flex;height:22px;border-radius:6px;overflow:hidden}.bar div{color:#fff;font-size:11px;display:flex;align-items:center;justify-content:center}svg{width:100%;height:auto}.st{page-break-inside:avoid}</style><body>");
            sb.Append("<div class=top><div><h1>").Append(E(T("Raport glukozy"))).Append("</h1><div class=m>Velivo Glucose Monitor · LibreLinkUp</div></div><div style=\"text-align:right\"><b>").Append(E(libre.Pacjent ?? "")).Append("</b><div class=m>")
              .Append(E(od.ToString("d.MM.yyyy", Kul) + " – " + doT.AddDays(-1).ToString("d.MM.yyyy", Kul) + " · " + T("dni: ") + histDni + " · " + Jedn)).Append("</div><div class=m>").Append(E(T("utworzono ") + DateTime.Now.ToString("d.MM.yyyy HH:mm", Kul))).Append("</div></div></div>");
            sb.Append("<h2>").Append(E(T("Podsumowanie"))).Append("</h2><div class=g>");
            void K(string n, string v) => sb.Append("<div class=k>").Append(E(n)).Append("<b>").Append(E(v)).Append("</b></div>");
            K(T("Średnia"), Fmt(s.Avg) + " " + Jedn); K(T("eHbA1c"), s.Hba.ToString("0.0", Kul) + " %"); K(T("W normie (3,9–10,0)"), Pr(s.Tir)); K(T("Zmienność (CV)"), Pr(s.Cv)); K(T("SD"), Fmt(s.Sd));
            K(T("Min"), Fmt(s.Min)); K(T("Max"), Fmt(s.Max)); K(T("Nisko (< 3,9)"), Pr(s.Low + s.VLow)); K(T("Wysoko (> 10,0)"), Pr(s.High + s.VHigh)); K(T("Odczytów"), s.N.ToString(Kul));
            sb.Append("</div><h2>").Append(E(T("Czas w zakresach"))).Append("</h2><div class=bar>");
            foreach (var (v, k, n) in new[] { (s.VLow, "#b91c3c", T("bardzo nisko")), (s.Low, "#ef4444", T("nisko")), (s.Tir, "#22a55b", T("w normie")), (s.High, "#e0a800", T("wysoko")), (s.VHigh, "#d9480f", T("bardzo wysoko")) })
                if (v > 0.05) sb.Append("<div style=\"width:").Append(v.ToString("0.##", iv)).Append("%;background:").Append(k).Append("\" title=\"").Append(E(n)).Append("\">").Append(v >= 6 ? E(Pr(v)) : "").Append("</div>");
            sb.Append("</div><div class=m style=\"margin-top:4px\">").Append(E(T("bardzo nisko < 3,0 · nisko 3,0–3,9 · w normie 3,9–10,0 · wysoko 10,0–13,9 · bardzo wysoko > 13,9 mmol/L · cele: w normie > 70 %, nisko < 4 %"))).Append("</div>");
            sb.Append("<div class=st><h2>").Append(E(T("Glukoza w okresie"))).Append("</h2>").Append(SvgOkres(p, od, doT)).Append("</div>");
            sb.Append("<div class=st><h2>").Append(E(T("Profil dobowy (AGP)"))).Append("</h2>").Append(SvgAgp(p)).Append("<div class=m>").Append(E(T("linia – mediana · ciemniejsze pasmo – 25–75 % · jasne – 5–95 % odczytów"))).Append("</div></div>");
            sb.Append("<div class=st><h2>").Append(E(T("Średnie godzinowe"))).Append("</h2><table><tr>");
            for (int h = 0; h < 24; h++) sb.Append("<th>").Append(h.ToString("00")).Append("</th>");
            sb.Append("</tr><tr>");
            for (int h = 0; h < 24; h++) { var l = p.Where(x => x.Ts.Hour == h).ToList(); sb.Append("<td>").Append(l.Count > 0 ? E(Fmt(l.Average(x => x.Mg))) : "–").Append("</td>"); }
            sb.Append("</tr></table></div><div class=st><h2>").Append(E(T("Dni"))).Append("</h2><table><tr><th>").Append(E(T("Dzień"))).Append("</th><th>").Append(E(T("Średnia"))).Append("</th><th>Min</th><th>Max</th><th>").Append(E(T("W normie"))).Append("</th><th>").Append(E(T("Nisko"))).Append("</th><th>").Append(E(T("Odczytów"))).Append("</th></tr>");
            foreach (var d in p.GroupBy(x => x.Ts.Date).OrderByDescending(x => x.Key)) { var ds = Sta.Z(d.ToList()); sb.Append("<tr><td>").Append(E(d.Key.ToString("ddd d.MM.yyyy", Kul))).Append("</td><td>").Append(E(Fmt(ds.Avg))).Append("</td><td>").Append(E(Fmt(ds.Min))).Append("</td><td>").Append(E(Fmt(ds.Max))).Append("</td><td>").Append(Pr(ds.Tir)).Append("</td><td>").Append(Pr(ds.Low + ds.VLow)).Append("</td><td>").Append(ds.N).Append("</td></tr>"); }
            sb.Append("</table></div><p class=m style=\"margin-top:16px\">").Append(E(T("Raport informacyjny z odczytów LibreLinkUp – nie zastępuje porady lekarza. eHbA1c to szacunek ze średniej glukozy (wzór ADAG), nie wynik badania krwi."))).Append("</p></body></html>");
            return sb.ToString();
        }

        // wykresy do raportu (SVG, jasne tło)
        static void SvgTlo(StringBuilder sb, double lo, double hi, Func<double, double> Y, double W, double L, double R)
        {
            string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
            void Pas(double a, double b, string k) { double y1 = Y(Math.Min(b, hi)), y2 = Y(Math.Max(a, lo)); if (y2 - y1 > 0.5) sb.Append("<rect x=\"").Append(F(L)).Append("\" y=\"").Append(F(y1)).Append("\" width=\"").Append(F(W - L - R)).Append("\" height=\"").Append(F(y2 - y1)).Append("\" fill=\"").Append(k).Append("\"/>"); }
            Pas(lo, MgN, "#fde8ea"); Pas(MgN, MgW, "#e6f6ec"); Pas(MgW, MgBW, "#fdf5dc"); Pas(MgBW, hi, "#fde8ea");
            foreach (var v in new[] { MgN, MgW }) sb.Append("<line x1=\"").Append(F(L)).Append("\" x2=\"").Append(F(W - R)).Append("\" y1=\"").Append(F(Y(v))).Append("\" y2=\"").Append(F(Y(v))).Append("\" stroke=\"#22a55b\" stroke-dasharray=\"4 3\"/><text x=\"").Append(F(L - 4)).Append("\" y=\"").Append(F(Y(v) + 4)).Append("\" text-anchor=\"end\" font-size=\"11\" fill=\"#22a55b\">").Append(Os(v)).Append("</text>");
        }

        static string SvgOkres(List<Dane.Odczyt> p, DateTime od, DateTime doT)
        {
            const double W = 1000, H = 260, L = 40, R = 8, Gr = 6, Bm = 20; string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
            var (lo, hi) = Skala(p.Select(x => x.Mg)); double Y(double mg) => Gr + (H - Bm - Gr) * (1 - (Math.Max(lo, Math.Min(hi, mg)) - lo) / (hi - lo)); double X(DateTime t) => L + (t - od).TotalMinutes / (doT - od).TotalMinutes * (W - L - R);
            var sb = new StringBuilder("<svg viewBox=\"0 0 1000 260\" xmlns=\"http://www.w3.org/2000/svg\" font-family=\"Segoe UI,Arial\">"); SvgTlo(sb, lo, hi, Y, W, L, R);
            double h = (doT - od).TotalHours;
            if (h <= 26) { for (int g = 0; g <= 24; g += 3) { var x = X(od.AddHours(g)); sb.Append("<text x=\"").Append(F(x)).Append("\" y=\"").Append(F(H - 5)).Append("\" text-anchor=\"middle\" font-size=\"11\" fill=\"#5b6178\">").Append(g.ToString("00")).Append(":00</text>"); } }
            else { int k = (int)Math.Ceiling(h / 24 / 10); for (var t = od.Date; t <= doT; t = t.AddDays(k)) { var x = X(t); sb.Append("<line x1=\"").Append(F(x)).Append("\" x2=\"").Append(F(x)).Append("\" y1=\"").Append(F(Gr)).Append("\" y2=\"").Append(F(H - Bm)).Append("\" stroke=\"#e4e6ee\"/><text x=\"").Append(F(x)).Append("\" y=\"").Append(F(H - 5)).Append("\" text-anchor=\"middle\" font-size=\"11\" fill=\"#5b6178\">").Append(t.ToString("d.MM")).Append("</text>"); } }
            DateTime? pop = null; bool start = true; sb.Append("<path fill=\"none\" stroke=\"#5b4bd6\" stroke-width=\"1.6\" stroke-linejoin=\"round\" d=\"");
            foreach (var o in p) { if (pop is DateTime pp && (o.Ts - pp).TotalMinutes > 35) start = true; sb.Append(start ? "M" : "L").Append(F(X(o.Ts))).Append(' ').Append(F(Y(o.Mg))).Append(' '); start = false; pop = o.Ts; }
            return sb.Append("\"/></svg>").ToString();
        }

        static string SvgAgp(List<Dane.Odczyt> p)
        {
            const double W = 1000, H = 240, L = 40, R = 8, Gr = 6, Bm = 20; string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
            var pr = Profil(p); var wsz = pr.Where(x => x != null).ToList(); if (wsz.Count == 0) return "<p>" + System.Net.WebUtility.HtmlEncode(T("Za mało odczytów na profil dobowy")) + "</p>";
            var (lo, hi) = Skala(wsz.SelectMany(x => new[] { x[0], x[4] })); double Y(double mg) => Gr + (H - Bm - Gr) * (1 - (Math.Max(lo, Math.Min(hi, mg)) - lo) / (hi - lo)); double X(int i) => L + (i + 0.5) / 48 * (W - L - R);
            var sb = new StringBuilder("<svg viewBox=\"0 0 1000 240\" xmlns=\"http://www.w3.org/2000/svg\" font-family=\"Segoe UI,Arial\">"); SvgTlo(sb, lo, hi, Y, W, L, R);
            for (int g = 0; g <= 24; g += 3) sb.Append("<text x=\"").Append(F(L + g / 24.0 * (W - L - R))).Append("\" y=\"").Append(F(H - 5)).Append("\" text-anchor=\"middle\" font-size=\"11\" fill=\"#5b6178\">").Append(g.ToString("00")).Append(":00</text>");
            for (int i = 0; i < 48;)
            {
                if (pr[i] == null) { i++; continue; }
                int j = i; while (j < 48 && pr[j] != null) j++;
                void Pasmo(int a, int b, string k) { sb.Append("<polygon fill=\"").Append(k).Append("\" points=\""); for (int q = i; q < j; q++) sb.Append(F(X(q))).Append(',').Append(F(Y(pr[q][b]))).Append(' '); for (int q = j - 1; q >= i; q--) sb.Append(F(X(q))).Append(',').Append(F(Y(pr[q][a]))).Append(' '); sb.Append("\"/>"); }
                Pasmo(0, 4, "rgba(124,92,255,.18)"); Pasmo(1, 3, "rgba(46,211,198,.40)");
                sb.Append("<polyline fill=\"none\" stroke=\"#3b2fa8\" stroke-width=\"2.4\" points=\""); for (int q = i; q < j; q++) sb.Append(F(X(q))).Append(',').Append(F(Y(pr[q][2]))).Append(' '); sb.Append("\"/>");
                i = j;
            }
            return sb.Append("</svg>").ToString();
        }
    }
}
