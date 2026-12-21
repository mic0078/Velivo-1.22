using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using static VelivoGlukoza.Logika;

namespace VelivoGlukoza
{
    // ⚖❤ Waga i ciśnienie (makieta zaakceptowana 2026-12-16): kafelki z ostatnim pomiarem i zmianą, wykres wagi ze średnią,
    // wykres ciśnienia (skurczowe, rozkurczowe, tętno) na tle stref ESC/ESH, wartość po najechaniu, okres 7 dni … wszystko, CSV
    sealed partial class App
    {
        Window wc; int wcDni = 30;
        static readonly int[] WcOpcje = { 7, 30, 90, 365, 0 };   // 0 = wszystko
        static readonly Brush KSkurcz = B(0xF8, 0x71, 0x71), KRozkurcz = B(0x60, 0xA5, 0xFA), KTetno = B(0xFA, 0xCC, 0x15), KWaga = B(0x9B, 0x82, 0xFF);

        void WagaCisnienie()
        {
            if (wc != null) { if (wc.WindowState == WindowState.Minimized) wc.WindowState = WindowState.Normal; wc.Activate(); return; }
            var wa = SystemParameters.WorkArea;
            wc = new Window { Title = T("Waga i ciśnienie") + " – Velivo Glucose Monitor", Width = Math.Min(1120, wa.Width - 20), Height = Math.Min(630, wa.Height - 20), MinWidth = 900, MinHeight = 520, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { wc.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            wc.Closed += (s, e) => wc = null;
            WcPokaz(); wc.Show();
        }

        // ocena ciśnienia wg wytycznych ESC/ESH (informacja, nie diagnoza): 0 prawidłowe, 1 podwyższone prawidłowe, 2 nadciśnienie
        static int CisStrefa(double s, double r) => s >= 140 || r >= 90 ? 2 : s >= 130 || r >= 85 ? 1 : 0;
        static Brush CisKolor(int z) => z == 2 ? Bad : z == 1 ? Hi : Ok;
        static string CisOpis(int z) => z == 2 ? T("nadciśnienie") : z == 1 ? T("podwyższone prawidłowe") : T("prawidłowe");

        void WcPokaz()
        {
            if (wc == null) return;
            var od = wcDni == 0 ? DateTime.MinValue : DateTime.Today.AddDays(1 - wcDni);
            var wsz = Wpisy.Wszystkie;
            var wag = wsz.Where(x => x.Rodzaj == "waga" && x.Ts >= od).OrderBy(x => x.Ts).ToList();
            var cis = wsz.Where(x => x.Rodzaj == "cisnienie" && x.Ts >= od).OrderBy(x => x.Ts).ToList();
            var g = new DockPanel { Margin = new Thickness(14) };

            // pasek: okres, nowy wpis, CSV
            var gora = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(gora, Dock.Top);
            var csv = Przycisk(T("⬇ CSV"), () => WcCsv(wag, cis), false, T("Waga i ciśnienie z wybranego okresu do pliku CSV (Excel)")); csv.Margin = new Thickness(0); DockPanel.SetDock(csv, Dock.Right); gora.Children.Add(csv);
            var lewo = new StackPanel { Orientation = Orientation.Horizontal };
            var okr = Wybor(new[] { T("7 dni"), T("30 dni"), T("90 dni"), T("Rok"), T("Wszystko") }, Array.IndexOf(WcOpcje, wcDni), i => { wcDni = WcOpcje[i]; WcPokaz(); }); okr.Margin = new Thickness(0, 0, 10, 0);
            lewo.Children.Add(okr);
            lewo.Children.Add(Przycisk(T("＋ Wpis"), () => NowyWpis(cis.Count > 0 && (wag.Count == 0 || cis[cis.Count - 1].Ts > wag[wag.Count - 1].Ts) ? "cisnienie" : "waga"), false, T("Dodaj pomiar wagi albo ciśnienia"), Zielony, ZielonyH));
            gora.Children.Add(lewo); g.Children.Add(gora);

            // lewa kolumna: kafelki
            var kaf = new StackPanel { Width = 250, Margin = new Thickness(0, 0, 12, 0) }; DockPanel.SetDock(kaf, Dock.Left);
            string okres = wcDni == 0 ? T("od początku") : wcDni == 365 ? T("w ciągu roku") : T("w ") + wcDni + T(" dni");
            {
                var sp = new StackPanel();
                if (wag.Count == 0) { sp.Children.Add(Txt(T("⚖ WAGA"), 11.5, Dim)); sp.Children.Add(Txt(T("Brak pomiarów w tym okresie – dodaj przyciskiem ＋ Wpis."), 12.5, Dim)); }
                else
                {
                    var o = wag[wag.Count - 1]; double zm = o.Wart - wag[0].Wart;
                    sp.Children.Add(Txt(T("⚖ WAGA – ostatnia (") + o.Ts.ToString("d.MM HH:mm", Kul) + ")", 11.5, Dim));
                    var w1 = new TextBlock { FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Fg }; w1.Inlines.Add(o.Wart.ToString("0.0", Kul)); w1.Inlines.Add(new System.Windows.Documents.Run(" kg") { FontSize = 16 }); sp.Children.Add(w1);
                    if (wag.Count > 1) sp.Children.Add(Txt((Math.Abs(zm) < 0.05 ? "→ " + T("bez zmian") : (zm < 0 ? "↓ " : "↑ ") + Math.Abs(zm).ToString("0.0", Kul) + " kg") + " " + okres, 12.5, Math.Abs(zm) < 0.05 ? Dim : zm < 0 ? Ok : Hi));
                    sp.Children.Add(Txt(T("najmniej ") + wag.Min(x => x.Wart).ToString("0.0", Kul) + T(" · najwięcej ") + wag.Max(x => x.Wart).ToString("0.0", Kul), 12.5, Dim));
                }
                var k = Karta(sp, new Thickness(12)); k.Margin = new Thickness(0, 0, 0, 10); kaf.Children.Add(k);
            }
            {
                var sp = new StackPanel();
                if (cis.Count == 0) { sp.Children.Add(Txt(T("❤ CIŚNIENIE"), 11.5, Dim)); sp.Children.Add(Txt(T("Brak pomiarów w tym okresie – dodaj przyciskiem ＋ Wpis."), 12.5, Dim)); }
                else
                {
                    var o = cis[cis.Count - 1]; int z = CisStrefa(o.Wart, o.Wart2);
                    sp.Children.Add(Txt(T("❤ CIŚNIENIE – ostatnie (") + o.Ts.ToString("d.MM HH:mm", Kul) + ")", 11.5, Dim));
                    sp.Children.Add(new TextBlock { Text = o.Wart.ToString("0") + "/" + o.Wart2.ToString("0"), FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Fg });
                    sp.Children.Add(Txt((o.Wart3 > 0 ? T("tętno ") + o.Wart3.ToString("0") + " · " : "") + "mmHg", 12.5, Dim));
                    sp.Children.Add(Txt("● " + CisOpis(z), 12.5, CisKolor(z)));
                    sp.Children.Add(Txt(T("średnio ") + okres + ": " + cis.Average(x => x.Wart).ToString("0") + "/" + cis.Average(x => x.Wart2).ToString("0"), 12.5, Dim));
                }
                var k = Karta(sp, new Thickness(12)); k.Margin = new Thickness(0, 0, 0, 10); kaf.Children.Add(k);
            }
            { var t = Txt(T("Najedź na wykres – wartość i godzina pomiaru.\nStrefy ciśnienia wg wytycznych ESC/ESH: zielona < 130/85, żółta 130–139/85–89, czerwona ≥ 140/90. To informacja, nie diagnoza."), 12, Dim); t.TextWrapping = TextWrapping.Wrap; kaf.Children.Add(Karta(t, new Thickness(12))); }
            g.Children.Add(kaf);

            // prawa część: dwa wykresy
            var pr = new Grid(); pr.RowDefinitions.Add(new RowDefinition()); pr.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) }); pr.RowDefinitions.Add(new RowDefinition());
            Border Panel(string tyt, (string, Brush)[] leg, Canvas c)
            {
                var d = new DockPanel(); var h = new TextBlock { Margin = new Thickness(0, 0, 0, 4), FontSize = 13 }; DockPanel.SetDock(h, Dock.Top);
                h.Inlines.Add(new System.Windows.Documents.Run(tyt) { FontWeight = FontWeights.SemiBold, Foreground = Fg });
                foreach (var (n, b) in leg) h.Inlines.Add(new System.Windows.Documents.Run("   " + n) { Foreground = b, FontSize = 11.5 });
                d.Children.Add(h); d.Children.Add(c); return Karta(d, new Thickness(12, 10, 12, 8));
            }
            var cw = new Canvas { ClipToBounds = true }; var cc = new Canvas { ClipToBounds = true };
            var pw = Panel(T("⚖ Waga (kg)"), new[] { (T("━ waga"), KWaga), (T("┅ średnia"), Tq) }, cw);
            var pc = Panel(T("❤ Ciśnienie (mmHg)"), new[] { (T("━ skurczowe"), KSkurcz), (T("━ rozkurczowe"), KRozkurcz), (T("┅ tętno"), KTetno) }, cc);
            Grid.SetRow(pc, 2); pr.Children.Add(pw); pr.Children.Add(pc); g.Children.Add(pr);
            var doT = DateTime.Now.AddMinutes(1);
            DateTime Od(List<Wpis> l) => wcDni == 0 ? (l.Count > 0 ? l[0].Ts.Date : DateTime.Today.AddDays(-6)) : od;
            cw.SizeChanged += (s, e) => WcWykres(cw, Od(wag), doT, new[] { (wag, 1, KWaga, false) }, wag.Count > 0 ? wag.Average(x => x.Wart) : (double?)null, false, " kg");
            cc.SizeChanged += (s, e) => WcWykres(cc, Od(cis), doT, new[] { (cis, 1, KSkurcz, false), (cis, 2, KRozkurcz, false), (cis.Where(x => x.Wart3 > 0).ToList(), 3, KTetno, true) }, null, true, "");
            wc.Content = g;
        }

        // wykres pomiarów: serie (lista, które pole 1/2/3, kolor, przerywana), średnia (waga), strefy ciśnienia, wartość po najechaniu
        void WcWykres(Canvas c, DateTime od, DateTime doT, (List<Wpis> l, int pole, Brush k, bool przer)[] serie, double? sred, bool strefy, string jedn)
        {
            c.Children.Clear(); if (c.ActualWidth < 80 || c.ActualHeight < 50) return;
            c.Background = Brushes.Transparent;
            double W = c.ActualWidth, H = c.ActualHeight, L = 38, R = 40, Gr = 6, Bm = 20;
            double V(Wpis w, int p) => p == 1 ? w.Wart : p == 2 ? w.Wart2 : w.Wart3;
            var wart = serie.SelectMany(s => s.l.Select(w => V(w, s.pole))).ToList();
            if (wart.Count == 0) { var t = Txt(T("Brak pomiarów w tym okresie"), 13, Dim); Canvas.SetLeft(t, 12); Canvas.SetTop(t, 10); c.Children.Add(t); c.Tag = null; return; }
            double lo = wart.Min(), hi = wart.Max();
            if (strefy) { lo = Math.Min(lo, 60); hi = Math.Max(hi, 150); }
            double pad = Math.Max(strefy ? 5 : 0.5, (hi - lo) * 0.1); lo -= pad; hi += pad;
            double Y(double v) => Gr + (hi - v) / (hi - lo) * (H - Gr - Bm);
            double X(DateTime t) => L + (t - od).TotalMinutes / Math.Max(1, (doT - od).TotalMinutes) * (W - L - R);
            if (strefy)   // strefy ESC/ESH dla skurczowego: czerwona ≥ 140, żółta 130–139, zielona niżej
            {
                void Pas(double a, double b, Color k) { double y1 = Y(Math.Min(b, hi)), y2 = Y(Math.Max(a, lo)); if (y2 <= y1) return; var r = new Rectangle { Width = W - L - R, Height = y2 - y1, Fill = new SolidColorBrush(k), IsHitTestVisible = false }; Canvas.SetLeft(r, L); Canvas.SetTop(r, y1); c.Children.Add(r); }
                Pas(140, hi, Color.FromArgb(0x1C, 0xF8, 0x71, 0x71)); Pas(130, 140, Color.FromArgb(0x1C, 0xFA, 0xCC, 0x15)); Pas(lo, 130, Color.FromArgb(0x12, 0x4A, 0xDE, 0x80));
            }
            // podziałka: 4 poziomy, oś czasu dniami
            for (int i = 0; i <= 3; i++)
            {
                double v = lo + (hi - lo) * i / 3, y = Y(v);
                c.Children.Add(new Line { X1 = L, X2 = W - R, Y1 = y, Y2 = y, Stroke = new SolidColorBrush(Color.FromArgb(0x18, 255, 255, 255)), IsHitTestVisible = false });
                var t = Txt(v.ToString(hi - lo < 10 ? "0.0" : "0", Kul), 11, Dim); t.IsHitTestVisible = false; Canvas.SetLeft(t, 0); Canvas.SetTop(t, y - 8); c.Children.Add(t);
                var t2 = Txt(t.Text, 11, Dim); t2.IsHitTestVisible = false; Canvas.SetLeft(t2, W - R + 6); Canvas.SetTop(t2, y - 8); c.Children.Add(t2);   // także po prawej - przy najnowszym pomiarze
            }
            double dni = (doT - od).TotalDays; int krok = Math.Max(1, (int)Math.Ceiling(dni / 7));
            for (var d = od.Date; d < doT; d = d.AddDays(krok)) { if (d < od) continue; var t = Txt(d.ToString(dni > 400 ? "MM.yyyy" : "d.MM", Kul), 11, Dim); t.IsHitTestVisible = false; Canvas.SetLeft(t, Math.Min(W - R - 40, X(d))); Canvas.SetTop(t, H - Bm + 3); c.Children.Add(t); }
            if (sred is double sr) c.Children.Add(new Line { X1 = L, X2 = W - R, Y1 = Y(sr), Y2 = Y(sr), Stroke = Tq, StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 5, 4 }, IsHitTestVisible = false });
            foreach (var (l, p, k, przer) in serie)
            {
                if (l.Count == 0) continue;
                var pl = new Polyline { Stroke = k, StrokeThickness = przer ? 1.4 : 2.5, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false };
                if (przer) pl.StrokeDashArray = new DoubleCollection { 4, 3 }; else pl.Effect = new DropShadowEffect { Color = ((SolidColorBrush)k).Color, BlurRadius = 8, ShadowDepth = 0, Opacity = 0.6 };
                foreach (var w in l) pl.Points.Add(new Point(X(w.Ts), Y(V(w, p))));
                c.Children.Add(pl);
                if (!przer) foreach (var w in l) { double r = w == l[l.Count - 1] ? 4.5 : 3; var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = w == l[l.Count - 1] ? Brushes.White : k, IsHitTestVisible = false }; Canvas.SetLeft(e, X(w.Ts) - r); Canvas.SetTop(e, Y(V(w, p)) - r); c.Children.Add(e); }
            }
            // po najechaniu: najbliższy pomiar – data, godzina, wartości
            var wsz = serie[0].l; var kres = new Line { Y1 = Gr, Y2 = H - Bm, Stroke = new SolidColorBrush(Color.FromArgb(0x60, 255, 255, 255)), IsHitTestVisible = false, Visibility = Visibility.Hidden };
            var dt = Txt("", 12.5, Fg); var dym = new Border { Background = new SolidColorBrush(Color.FromArgb(0xF0, 0x1C, 0x20, 0x30)), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 4, 8, 4), Child = dt, IsHitTestVisible = false, Visibility = Visibility.Hidden };
            PasekPrzypomnien(c, od, doT, X, H - Bm - 12, x => x.Rodzaj == (strefy ? "cisnienie" : "waga"));   // ⏰ przypomnienia o pomiarze – w tym samym pasku co na wykresie glukozy
            c.Children.Add(kres); c.Children.Add(dym);
            if (!(c.Tag is Action<Point>)) { c.MouseMove += (s, e) => (c.Tag as Action<Point>)?.Invoke(e.GetPosition(c)); c.MouseLeave += (s, e) => (c.Tag as Action<Point>)?.Invoke(new Point(-1, -1)); }
            Wpis Blisko(Point m) { var q0 = m.X < L || m.X > W - R ? null : wsz.OrderBy(w => Math.Abs(X(w.Ts) - m.X)).FirstOrDefault(); return q0 != null && Math.Abs(X(q0.Ts) - m.X) <= 30 ? q0 : null; }
            c.DataContext = new Func<Point, Wpis>(Blisko);   // ✏ klik w pomiar = popraw albo usuń (pomyłka przy wpisywaniu)
            if (c.Cursor == null) { c.Cursor = Cursors.Hand; c.MouseLeftButtonUp += (s, e) => { if ((c.DataContext as Func<Point, Wpis>)?.Invoke(e.GetPosition(c)) is Wpis q1) EdytujWpis(q1, wc); }; }
            c.Tag = new Action<Point>(m =>
            {
                var q = m.X < L || m.X > W - R ? null : wsz.OrderBy(w => Math.Abs(X(w.Ts) - m.X)).FirstOrDefault();
                if (q == null || Math.Abs(X(q.Ts) - m.X) > 30) { kres.Visibility = dym.Visibility = Visibility.Hidden; return; }
                double x = X(q.Ts); kres.X1 = kres.X2 = x;
                dt.Inlines.Clear(); dt.Inlines.Add(new System.Windows.Documents.Run(q.Ts.ToString("ddd d.MM.yyyy HH:mm", Kul) + "   ") { Foreground = Dim });
                if (strefy) { dt.Inlines.Add(new System.Windows.Documents.Run(q.Wart.ToString("0") + "/" + q.Wart2.ToString("0") + " mmHg") { FontWeight = FontWeights.SemiBold, Foreground = CisKolor(CisStrefa(q.Wart, q.Wart2)) }); if (q.Wart3 > 0) dt.Inlines.Add(new System.Windows.Documents.Run(T("  tętno ") + q.Wart3.ToString("0")) { Foreground = KTetno }); }
                else dt.Inlines.Add(new System.Windows.Documents.Run(q.Wart.ToString("0.0", Kul) + jedn) { FontWeight = FontWeights.SemiBold, Foreground = KWaga });
                dt.Inlines.Add(new System.Windows.Documents.Run(T("   · kliknij – popraw / usuń")) { Foreground = Dim, FontSize = 11 });
                dym.Measure(new Size(500, 60)); double dw = dym.DesiredSize.Width;
                Canvas.SetLeft(dym, x + 12 + dw > W - R ? x - 12 - dw : x + 12); Canvas.SetTop(dym, Gr + 2);
                kres.Visibility = dym.Visibility = Visibility.Visible;
            });
        }

        void WcCsv(List<Wpis> wag, List<Wpis> cis)
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = T("Zapisz wagę i ciśnienie"), FileName = T("waga i ciśnienie ") + DateTime.Now.ToString("yyyy-MM-dd") + ".csv", Filter = "CSV|*.csv", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            if (d.ShowDialog(wc) != true) return;
            var sb = new StringBuilder(); var ci = CultureInfo.InvariantCulture;
            sb.Append(CsvWiersz(T("Data;Godzina;Rodzaj;Waga (kg);Skurczowe;Rozkurczowe;Tętno;Notatka").Split(';')));
            foreach (var w in wag.Concat(cis).OrderBy(x => x.Ts))
                sb.Append(CsvWiersz(w.Ts.ToString("yyyy-MM-dd", ci), w.Ts.ToString("HH:mm", ci), w.Rodzaj == "waga" ? T("waga") : T("ciśnienie"),
                    w.Rodzaj == "waga" ? w.Wart.ToString("0.0", Kul) : "", w.Rodzaj == "cisnienie" ? w.Wart.ToString("0", ci) : "", w.Rodzaj == "cisnienie" ? w.Wart2.ToString("0", ci) : "",
                    w.Rodzaj == "cisnienie" && w.Wart3 > 0 ? w.Wart3.ToString("0", ci) : "", w.Notatka));
            try { File.WriteAllText(d.FileName, sb.ToString(), new UTF8Encoding(true)); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.GetDirectoryName(d.FileName)) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(wc, T("Nie udało się zapisać pliku: ") + ex.Message, "Velivo Glucose Monitor", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }
}
