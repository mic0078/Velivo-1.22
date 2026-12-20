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
using System.Windows.Shapes;
using static VelivoGlukoza.Logika;

namespace VelivoGlukoza
{
    // 💉 wpisy użytkownika: insulina szybka / długa i pomiar glukometrem (makieta zaakceptowana 2026-12-14) – na wykresie, w dzienniku, raporcie i CSV; 90 dni jak historia
    sealed class Wpis { public string Id, Rodzaj, Nazwa, Notatka; public DateTime Ts; public double Wart, Wart2, Wart3; }   // Rodzaj: szybka | dluga | glukometr | waga | cisnienie; Wart: jednostki / mg/dL / kg / skurczowe; Wart2 rozkurczowe, Wart3 tętno

    static class Wpisy
    {
        static string Plik => System.IO.Path.Combine(Dane.Dir, "wpisy.json");
        static List<Wpis> lista;
        internal static readonly string[] Szybkie = { "NovoRapid", "Fiasp", "Humalog", "Lyumjev", "Apidra", "Admelog", "Actrapid", "Humulin R", "Insuman Rapid", "Gensulin R" };
        internal static readonly string[] Dlugie = { "Lantus", "Toujeo", "Abasaglar", "Semglee", "Levemir", "Tresiba", "Insulatard", "Humulin N", "Insuman Basal" };

        internal static List<Wpis> Wszystkie { get { if (lista == null) Wczytaj(); lock (lista) return lista.ToList(); } }
        static void Wczytaj()
        {
            lista = new List<Wpis>();
            try
            {
                if (!File.Exists(Plik)) return;
                foreach (var d in Dane.Json.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(Plik)) ?? new List<Dictionary<string, object>>()) if (Z(d) is Wpis w) lista.Add(w);
            }
            catch (Exception ex) { Dane.Log("wpisy: " + ex.Message); }
        }
        internal static Wpis Z(Dictionary<string, object> d)
        {
            try
            {
                if (!DateTime.TryParseExact(d["ts"] as string, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var ts)) return null;
                return new Wpis { Id = d.TryGetValue("id", out var i) ? i as string : Guid.NewGuid().ToString("N"), Ts = ts, Rodzaj = d["rodzaj"] as string, Nazwa = d.TryGetValue("nazwa", out var n) ? n as string : "", Notatka = d.TryGetValue("notatka", out var o) ? o as string : "", Wart = Convert.ToDouble(d["wart"], CultureInfo.InvariantCulture), Wart2 = d.TryGetValue("wart2", out var w2) && w2 != null ? Convert.ToDouble(w2, CultureInfo.InvariantCulture) : 0, Wart3 = d.TryGetValue("wart3", out var w3) && w3 != null ? Convert.ToDouble(w3, CultureInfo.InvariantCulture) : 0 };
            }
            catch (Exception) { return null; }
        }
        internal static Dictionary<string, object> Do(Wpis w) => new Dictionary<string, object> { ["id"] = w.Id, ["ts"] = w.Ts.ToString("yyyy-MM-ddTHH:mm:ss"), ["rodzaj"] = w.Rodzaj, ["nazwa"] = w.Nazwa ?? "", ["notatka"] = w.Notatka ?? "", ["wart"] = Math.Round(w.Wart, 1), ["wart2"] = Math.Round(w.Wart2, 1), ["wart3"] = Math.Round(w.Wart3, 1) };
        static void Zapisz()
        {
            try { string t; lock (lista) t = Dane.Json.Serialize(lista.OrderBy(x => x.Ts).Select(Do).ToList()); File.WriteAllText(Plik + ".tmp", t, new UTF8Encoding(false)); if (File.Exists(Plik)) File.Replace(Plik + ".tmp", Plik, null); else File.Move(Plik + ".tmp", Plik); }
            catch (Exception ex) { Dane.Log("zapis wpisów: " + ex.Message); }
        }
        internal static void Dodaj(Wpis w) { if (lista == null) Wczytaj(); lock (lista) { if (lista.Any(x => x.Id == w.Id)) return; lista.Add(w); } Zapisz(); Siec.Zmiana(); }
        internal static int Dolacz(IEnumerable<Wpis> nowe) { if (lista == null) Wczytaj(); int n = 0; lock (lista) foreach (var w in nowe) if (!Stary(w) && !lista.Any(x => x.Id == w.Id || (x.Ts == w.Ts && x.Rodzaj == w.Rodzaj))) { lista.Add(w); n++; } if (n > 0) Zapisz(); return n; }
        internal static void Usun(Wpis w) { if (lista == null) Wczytaj(); lock (lista) lista.RemoveAll(x => x.Id == w.Id); Zapisz(); Lustro.Usun("w:" + w.Id); }   // usunięty znika też na moich komputerach
        // 🏠 lustro: wpisy z innego komputera (bez usuniętych) i usunięcia stamtąd; true = coś się zmieniło
        internal static bool Scal(List<Wpis> obce, Func<string, bool> usuniety)
        {
            if (lista == null) Wczytaj(); bool zm = false;
            lock (lista)
            {
                zm |= lista.RemoveAll(x => usuniety("w:" + x.Id)) > 0;
                foreach (var w in obce) if (!Stary(w) && !usuniety("w:" + w.Id) && !lista.Any(x => x.Id == w.Id || (x.Ts == w.Ts && x.Rodzaj == w.Rodzaj))) { lista.Add(w); zm = true; }
            }
            if (zm) Zapisz(); return zm;
        }
        // porządki 90 dni: insulina i glukometr jak odczyty glukozy; waga i ciśnienie zostają (wykresy roku i całości, mało danych)
        static bool Stary(Wpis x) => x.Ts < DateTime.Now.AddDays(-Dane.DniHistorii) && x.Rodzaj != "waga" && x.Rodzaj != "cisnienie";
        internal static void Przytnij() { if (lista == null) Wczytaj(); int n; lock (lista) n = lista.RemoveAll(Stary); if (n > 0) Zapisz(); }
        internal static bool Insulina(Wpis w) => w.Rodzaj == "szybka" || w.Rodzaj == "dluga";
    }

    static class Rozsz { internal static T Tap<T>(this T o, Action<T> a) { a(o); return o; } }

    sealed partial class App
    {
        static (double td, double tp) Dzialanie(string nazwa, string rodzaj)
        {
            if (Dane.Get("dzialanie-" + (nazwa ?? "").ToLowerInvariant()) is string z && z.Split(';') is var a && a.Length == 2 && Liczba(a[0], out var td) && Liczba(a[1], out var tp) && td > 0) return (td, tp);
            return Logika.Domyslne(nazwa, rodzaj);
        }
        // w oknie głównym: insulina szybka aktywna (suma) i insulina długa – do kiedy działa
        void AktywnaPokaz()
        {
            if (aktTxt == null) return; var teraz = DateTime.Now; var l = Wpisy.Wszystkie.Where(Wpisy.Insulina).ToList(); aktTxt.Inlines.Clear();
            void Dodaj(string t, Brush k) { if (aktTxt.Inlines.Count > 0) aktTxt.Inlines.Add(new System.Windows.Documents.Run("   ·   ") { Foreground = Dim }); aktTxt.Inlines.Add(new System.Windows.Documents.Run(t) { Foreground = k }); }
            double ios = 0; DateTime koniec = teraz;
            foreach (var w in l.Where(x => x.Rodzaj == "szybka")) { var (td, tp) = Dzialanie(w.Nazwa, w.Rodzaj); double h = (teraz - w.Ts).TotalHours; if (h < 0 || h >= td) continue; ios += w.Wart * Pozostalo(h, td, tp); if (w.Ts.AddHours(td) > koniec) koniec = w.Ts.AddHours(td); }
            if (ios >= 0.05) Dodaj(T("💉 Insulina szybka aktywna: ") + ios.ToString("0.0", Kul) + T(" j. · działa do ") + koniec.ToString("HH:mm"), KSzybka);
            if (l.Where(x => x.Rodzaj == "dluga").OrderByDescending(x => x.Ts).FirstOrDefault() is Wpis d)
            {
                var (td, tp) = Dzialanie(d.Nazwa, d.Rodzaj); var k = d.Ts.AddHours(td);
                if (k > teraz) Dodaj("💉 " + d.Nazwa + T(" działa do ") + (k.Date == teraz.Date ? k.ToString("HH:mm") : k.Date == teraz.Date.AddDays(1) ? T("jutra ") + k.ToString("HH:mm") : k.ToString("dd.MM HH:mm")) + T(" (zostało ok. ") + Math.Round(100 * Pozostalo((teraz - d.Ts).TotalHours, td, tp)) + " %)", KDluga);
            }
            aktTxt.Visibility = aktTxt.Inlines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ⚙ czas działania insulin – tabela wartości orientacyjnych do zmiany na własne (ustala lekarz / doświadczenie)
        void CzasDzialania()
        {
            var w = new Window { Title = T("Czas działania insulin") + " – Velivo Glucose Monitor", Owner = win != null && win.IsVisible ? win : null, WindowStartupLocation = win != null && win.IsVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), ShowInTaskbar = false };
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16), Width = 620 };
            sp.Children.Add(Txt(T("⏳ Czas działania insulin"), 16, Fg, true));
            var op = Txt(T("Na start wartości orientacyjne (średnie z charakterystyk produktów). Działanie zależy od dawki, miejsca wstrzyknięcia i organizmu – wpisz swoje, np. ustalone z lekarzem. Program tylko szacuje, ile insuliny jeszcze działa – to nie jest zalecenie dawkowania."), 12, Dim); op.Margin = new Thickness(0, 4, 0, 10); sp.Children.Add(op);
            var nag = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var (t, s) in new[] { (T("Insulina"), 200.0), (T("Działa łącznie (h)"), 140.0), (T("Najmocniej po (h)"), 140.0), ("", 120.0) }) { var tb = Txt(t, 11.5, Dim); tb.Width = s; nag.Children.Add(tb); } sp.Children.Add(nag);
            var pola = new List<(string n, TextBox a, TextBox b)>();
            var nazwy = DzialanieDomyslne.Keys.Concat(Wpisy.Wszystkie.Where(Wpisy.Insulina).Select(x => x.Nazwa)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var lista = new StackPanel();
            foreach (var n in nazwy)
            {
                var (td, tp) = Dzialanie(n, Wpisy.Dlugie.Contains(n) ? "dluga" : "szybka"); var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                var nt = Txt(n, 13, Fg); nt.Width = 200; nt.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(nt);
                var a = Pole(td.ToString("0.#", Kul), 70); a.Margin = new Thickness(0, 0, 70, 0); var b = Pole(tp > 0 ? tp.ToString("0.#", Kul) : "", 70); b.Margin = new Thickness(0, 0, 70, 0); r.Children.Add(a); r.Children.Add(b);
                var uw = Txt(tp > 0 ? "" : n.Equals("Levemir", StringComparison.OrdinalIgnoreCase) ? T("zależy od dawki: ok. 12–24 h") : T("bez wyraźnego szczytu"), 11.5, Dim); uw.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(uw);
                lista.Children.Add(r); pola.Add((n, a, b));
            }
            sp.Children.Add(new ScrollViewer { Content = lista, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var blad = Txt("", 12.5, Hi); blad.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(blad);
            var pr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            pr.Children.Add(Przycisk(T("Zapisz"), () =>
            {
                foreach (var (n, a, b) in pola)
                {
                    if (!Liczba(a.Text, out var td) || td < 1 || td > 72) { blad.Text = n + T(": czas działania 1–72 h"); a.Focus(); return; }
                    double tp = 0; if (b.Text.Trim().Length > 0 && (!Liczba(b.Text, out tp) || tp < 0 || tp >= td / 2)) { blad.Text = n + T(": szczyt musi być krótszy niż połowa czasu działania (albo puste – bez szczytu)"); b.Focus(); return; }
                    var dom = Domyslne(n, Wpisy.Dlugie.Contains(n) ? "dluga" : "szybka");
                    Dane.Put("dzialanie-" + n.ToLowerInvariant(), Math.Abs(td - dom.td) < 0.01 && Math.Abs(tp - dom.tp) < 0.01 ? null : td.ToString(CultureInfo.InvariantCulture) + ";" + tp.ToString(CultureInfo.InvariantCulture));
                }
                w.Close(); Pokazuj(); if (hist != null) HistPokaz();
            }, true));
            pr.Children.Add(Przycisk(T("Wartości orientacyjne"), () => { foreach (var (n, a, b) in pola) { var d = Domyslne(n, Wpisy.Dlugie.Contains(n) ? "dluga" : "szybka"); a.Text = d.Item1.ToString("0.#", Kul); b.Text = d.Item2 > 0 ? d.Item2.ToString("0.#", Kul) : ""; } }, false, T("Przywraca średnie wartości z charakterystyk produktów")));
            pr.Children.Add(Przycisk(T("Anuluj"), () => w.Close()));
            sp.Children.Add(pr); w.Content = sp; w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); }; w.ShowDialog();
        }

        static readonly Brush KSzybka = B(0xFB, 0x92, 0x3C), KDluga = B(0x60, 0xA5, 0xFA), KGluk = B(0xE8, 0x79, 0xF9), Zielony = B(0x2E, 0x7D, 0x4F), ZielonyH = B(0x38, 0x95, 0x5E);
        static string Jedn2(double j) => j.ToString("0.#", Kul) + T(" j.");
        static string RodzajWpisu(Wpis w) => w.Rodzaj == "sensor" ? T("📡 sensor") : w.Rodzaj == "szybka" ? T("💉 insulina szybka") : w.Rodzaj == "dluga" ? T("💉 insulina długa") : w.Rodzaj == "glukometr" ? T("📟 glukometr") : w.Rodzaj == "waga" ? T("⚖ waga") : T("❤ ciśnienie");
        static Brush KolorWpisu(Wpis w) => w.Rodzaj == "sensor" ? (w.Nazwa == "awaria" ? Bad : Tq) : w.Rodzaj == "szybka" ? KSzybka : w.Rodzaj == "dluga" ? KDluga : w.Rodzaj == "glukometr" ? KGluk : Fg;
        static string OpisWpisu(Wpis w) => w.Rodzaj == "sensor" ? (w.Nazwa == "awaria" ? T("Sensor: awaria / odklejony") : T("Nowy sensor")) : w.Rodzaj == "glukometr" ? T("Glukometr: ") + Fmt(w.Wart) + " " + Jedn : w.Rodzaj == "waga" ? T("Waga: ") + w.Wart.ToString("0.0", Kul) + " kg" : w.Rodzaj == "cisnienie" ? T("Ciśnienie: ") + w.Wart.ToString("0") + "/" + w.Wart2.ToString("0") + " mmHg" + (w.Wart3 > 0 ? T(", tętno ") + w.Wart3.ToString("0") : "") : (w.Nazwa ?? "") + " " + Jedn2(w.Wart);

        // znaczniki wpisów na wykresie: ▼ insulina szybka, ■ insulina długa (przy osi czasu, z dawką), ◯ glukometr na swojej wartości
        static void ZnacznikiWpisow(Canvas c, DateTime od, DateTime doT, Func<DateTime, double> X, Func<double, double> Y, double dol, Action<Wpis> usun)
        {
            foreach (var w in Wpisy.Wszystkie.Where(x => x.Ts >= od && x.Ts <= doT && (Wpisy.Insulina(x) || x.Rodzaj == "glukometr" || x.Rodzaj == "sensor")))   // waga i ciśnienie – w dzienniku i raporcie (inna skala niż glukoza)
            {
                double x = X(w.Ts); FrameworkElement el; string tip = (w.Rodzaj == "szybka" ? T("💉 Insulina szybka: ") : w.Rodzaj == "dluga" ? T("💉 Insulina długa: ") : "") + OpisWpisu(w) + " · " + w.Ts.ToString("HH:mm") + (string.IsNullOrEmpty(w.Notatka) ? "" : "\n" + w.Notatka) + "\n" + T("kliknij – popraw albo usuń");
                if (w.Rodzaj == "sensor")
                {   // 📡 start nowego sensora / awaria: pionowa linia przez cały wykres i napis u góry
                    var k = KolorWpisu(w); c.Children.Add(new Line { X1 = x, X2 = x, Y1 = 0, Y2 = dol, Stroke = k, StrokeThickness = 1.6, StrokeDashArray = new DoubleCollection { 4, 3 }, IsHitTestVisible = false });
                    var t = Txt(w.Nazwa == "awaria" ? T("⚠ awaria sensora") : T("📡 nowy sensor"), 11.5, k, true); t.Margin = new Thickness(4, 1, 4, 1);
                    el = new Border { Child = t, Background = new SolidColorBrush(Color.FromArgb(0xC8, 0x14, 0x16, 0x24)), CornerRadius = new CornerRadius(4) }; Canvas.SetLeft(el, x + 3); Canvas.SetTop(el, 2);
                    tip = OpisWpisu(w) + " · " + w.Ts.ToString("dd.MM HH:mm") + (string.IsNullOrEmpty(w.Notatka) ? "" : "\n" + w.Notatka) + "\n" + T("kliknij – usuń znacznik");
                }
                else if (w.Rodzaj == "glukometr")
                {
                    el = new Ellipse { Width = 13, Height = 13, Fill = Brushes.White, Stroke = KGluk, StrokeThickness = 3 }; Canvas.SetLeft(el, x - 6.5); Canvas.SetTop(el, Y(w.Wart) - 6.5);
                    var t = Txt(Fmt(w.Wart), 11.5, KGluk, true); t.IsHitTestVisible = false; Canvas.SetLeft(t, x + 9); Canvas.SetTop(t, Y(w.Wart) - 18); c.Children.Add(t);
                }
                else
                {
                    var k = w.Rodzaj == "szybka" ? KSzybka : KDluga; var (td, _) = Dzialanie(w.Nazwa, w.Rodzaj);
                    double xk = Math.Min(X(doT), X(w.Ts.AddHours(td)));   // malejący pasek działania: od podania do końca działania (wg ustawień)
                    if (xk - x > 2) { var c1 = ((SolidColorBrush)k).Color; c.Children.Add(new Rectangle { Width = xk - x, Height = 4, RadiusX = 2, RadiusY = 2, IsHitTestVisible = false, Fill = new LinearGradientBrush(Color.FromArgb(0xC0, c1.R, c1.G, c1.B), Color.FromArgb(0x14, c1.R, c1.G, c1.B), 0) }.Tap(r => { Canvas.SetLeft(r, x); Canvas.SetTop(r, dol - 3); })); }
                    el = w.Rodzaj == "szybka" ? new Polygon { Points = new PointCollection { new Point(0, 0), new Point(16, 0), new Point(8, 15) }, Fill = k } : (FrameworkElement)new Rectangle { Width = 15, Height = 15, RadiusX = 3, RadiusY = 3, Fill = k };
                    Canvas.SetLeft(el, x - (w.Rodzaj == "szybka" ? 8 : 7.5)); Canvas.SetTop(el, dol - 17);
                    var t = Txt(Jedn2(w.Wart) + " · " + w.Ts.ToString("HH:mm"), 11.5, k, true); t.IsHitTestVisible = false; t.Width = 90; t.TextAlignment = TextAlignment.Center; Canvas.SetLeft(t, x - 45); Canvas.SetTop(t, dol - 34); c.Children.Add(t);
                }
                el.Cursor = Cursors.Hand; el.ToolTip = tip; var ww = w;
                if (usun != null) el.MouseRightButtonUp += (s, e) => { e.Handled = true; usun(ww); };
                if (usun != null && Application.Current is App ae) el.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (ww.Rodzaj == "sensor") usun(ww); else ae.EdytujWpis(ww); };   // ✏ klik = popraw albo usuń
                c.Children.Add(el);
            }
            PasekPrzypomnien(c, od, doT, X, dol - 52, x => true);   // wszystkie Twoje przypomnienia (także ciśnienie i ważenie) – w pasku, osobno od wartości glukozy
        }

        // ⏰ pasek przypomnień (propozycja zaakceptowana 2026-12-20): wąski pas przy dole wykresu, kropka o godzinie dawki w kolorze stanu –
        //    ikona rodzaju (💉 💊 ❤ ⚖ 📟 📡, inne ⏰) w kolorze stanu: zielony przyjęte, żółty ustawione, czerwony po czasie bez potwierdzenia, szary przekreślony pominięte, turkus odłożone;
        //    bez napisów (właściciel: „bez opisu, by nie śmiecić”) – najechanie pokazuje, co to za przypomnienie; kliknięcie – Przyjęte / Pomiń / Zmień
        static void PasekPrzypomnien(Canvas c, DateTime od, DateTime doT, Func<DateTime, double> X, double y, Func<Przyp, bool> ktore)
        {
            if (!(Application.Current is App app)) return;
            var lista = app.Przypomnienia().Where(x => x.Wl && ktore(x)).ToList(); if (lista.Count == 0) return;
            var pas = new Rectangle { Width = Math.Max(0, X(doT) - X(od)), Height = 18, RadiusX = 4, RadiusY = 4, Fill = new SolidColorBrush(Color.FromArgb(0x0E, 255, 255, 255)), IsHitTestVisible = false };
            Canvas.SetLeft(pas, X(od)); Canvas.SetTop(pas, y - 9); c.Children.Add(pas);
            var zn = Txt("⏰", 10.5, Dim); zn.ToolTip = T("Przypomnienia"); Canvas.SetLeft(zn, X(od) - 19); Canvas.SetTop(zn, y - 8); c.Children.Add(zn);   // znak paska na lewym marginesie, poza wykresem
            var znaki = new List<(double x, Przyp p, DateTime occ, Brush k, bool pom, string opis)>();
            for (var d = od.Date; d <= doT.Date; d = d.AddDays(1))
                foreach (var p in lista.Where(x => Dzis(x, d)))
                    foreach (var g in Godziny(p))
                    {
                        var occ = d + g; if (occ < od || occ > doT || (p.Start != null && DateTime.TryParse(p.Start, out var st0) && occ < st0)) continue;
                        var st = Stan(p, occ); bool przy = st != null && st.Length > 1 && st[1] == "p", pom = st != null && !przy, odl = !przy && !pom && Odlozone(p, occ) > DateTime.Now, po = !przy && !pom && !odl && occ <= DateTime.Now;
                        var k = przy ? Ok : pom ? Dim : odl ? Tq : po ? Bad : Hi;
                        string stan = przy ? T("przyjęta") + (st.Length > 2 ? T(" o ") + st[2] : "") + " ✓" : pom ? (st.Length > 1 && st[1] == "s" ? T("pominięta") : T("od jutra")) : odl ? T("odłożone do ") + Odlozone(p, occ).ToString("HH:mm") : po ? T("czeka na potwierdzenie (spóźnione)") : T("ustawione");
                        znaki.Add((X(occ), p, occ, k, pom, Ikona(p.Rodzaj) + " " + (NazwaP(p) + " " + p.Dawka).Trim() + " · " + occ.ToString("dd.MM HH:mm") + " – " + stan));
                    }
            // przypomnienia o tej samej porze (bliżej niż szerokość ikony) - obok siebie, każde klikalne osobno; najechanie pokazuje wszystkie z grupy
            znaki.Sort((a, b) => a.x.CompareTo(b.x));
            for (int a = 0; a < znaki.Count;)
            {
                int e = a + 1; while (e < znaki.Count && znaki[e].x - znaki[e - 1].x < 16) e++;
                var gr = znaki.GetRange(a, e - a); double srodek = gr.Average(z => z.x);
                var tip = string.Join("\n", gr.Select(z => z.opis)) + "\n" + T("Kliknij – potwierdź, pomiń albo zmień przypomnienie");
                for (int n = 0; n < gr.Count; n++)
                {
                    var z = gr[n];
                    var el = new Grid { Width = 16, Height = 18, Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = tip };
                    el.Children.Add(new TextBlock { Text = Ikona(z.p.Rodzaj), FontSize = 13, Foreground = z.k, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });   // ikona rodzaju w kolorze stanu, opis tylko po najechaniu
                    if (z.pom) el.Children.Add(new Line { X1 = 2, Y1 = 15, X2 = 14, Y2 = 3, Stroke = z.k, StrokeThickness = 1.6 });
                    var pp = z.p; var oc = z.occ; el.MouseLeftButtonUp += (s2, e2) => { e2.Handled = true; app.PrzypOkno(pp, oc, oc < DateTime.Now, true); };
                    Canvas.SetLeft(el, srodek - gr.Count * 8 + n * 16); Canvas.SetTop(el, y - 9); c.Children.Add(el);
                }
                a = e;
            }
        }

        // ⏰ okienko „Najbliższe przypomnienia” w lewej kolumnie (makieta 2026-12-20): spóźnione niepotwierdzone na górze (czerwone), potem 4 najbliższe
        //    nadchodzące (żółte – dziś, fioletowe – kolejne dni), przy pierwszym „za X h Y min”; klik – okienko przypomnienia, „wszystkie ›” – okno Przypomnienia
        StackPanel najbl;
        void NajblizszePokaz()
        {
            if (najbl == null) return;
            najbl.Children.Clear(); var teraz = DateTime.Now;
            var gora = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var wsz = Txt(T("wszystkie ›"), 11.5, Dim); wsz.Cursor = Cursors.Hand; wsz.MouseLeftButtonUp += (s, e) => Przypomnienia_Okno(); wsz.MouseEnter += (s, e) => wsz.Foreground = Fg; wsz.MouseLeave += (s, e) => wsz.Foreground = Dim;
            DockPanel.SetDock(wsz, Dock.Right); gora.Children.Add(wsz); gora.Children.Add(Txt(T("⏰ Najbliższe przypomnienia"), 12.5, Dim)); najbl.Children.Add(gora);
            var spoz = new List<(Przyp p, DateTime o)>(); var nadch = new List<(Przyp p, DateTime o)>();
            foreach (var p in Przypomnienia().Where(x => x.Wl))
                for (int dz = 0; dz < 8; dz++)
                {
                    var d = DateTime.Today.AddDays(dz); if (!Dzis(p, d)) continue;
                    foreach (var g in Godziny(p))
                    {
                        var occ = d + g; if (p.Start != null && DateTime.TryParse(p.Start, out var st0) && occ < st0) continue;
                        if (occ > teraz) nadch.Add((p, occ));
                        else if (dz == 0 && !Zrobione(p, occ) && Odlozone(p, occ) <= teraz) spoz.Add((p, occ));
                    }
                }
            var lista = spoz.OrderBy(x => x.o).Concat(nadch.OrderBy(x => x.o).Take(4)).ToList();
            if (lista.Count == 0)
            {
                var r0 = new StackPanel { Orientation = Orientation.Horizontal }; var t0 = Txt(T("Brak ustawionych przypomnień"), 12.5, Dim); t0.VerticalAlignment = VerticalAlignment.Center; t0.Margin = new Thickness(0, 0, 10, 0); r0.Children.Add(t0);
                r0.Children.Add(Chip(T("＋ Dodaj"), false, () => Przypomnienia_Okno())); najbl.Children.Add(r0); return;
            }
            bool pierwsze = true;
            foreach (var (p, o) in lista)
            {
                bool sp = o <= teraz, dzis = o.Date == DateTime.Today; var k = sp ? Bad : dzis ? Hi : Acc;
                var r = new DockPanel { Margin = new Thickness(0, 3, 0, 3), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = T("Kliknij – potwierdź, pomiń albo zmień przypomnienie") };
                var kr = new Ellipse { Width = 8, Height = 8, Fill = k, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(kr, Dock.Left); r.Children.Add(kr);
                var gz = Txt((dzis ? "" : o.Date == DateTime.Today.AddDays(1) ? T("jutro ") : o.ToString("ddd ", KulturaDat)) + o.ToString("HH:mm"), 13.5, sp ? Bad : Fg, true); gz.MinWidth = 48; gz.Margin = new Thickness(0, 0, 10, 0); gz.TextWrapping = TextWrapping.NoWrap; DockPanel.SetDock(gz, Dock.Left); r.Children.Add(gz);
                string za = "";
                if (!sp && pierwsze) { var z = o - teraz; za = z.TotalHours >= 1 ? T("za ") + (int)z.TotalHours + " h " + z.Minutes + " min" : T("za ") + Math.Max(1, (int)Math.Ceiling(z.TotalMinutes)) + " min"; pierwsze = false; }
                var nz = Txt(Ikona(p.Rodzaj) + " " + ((string.IsNullOrWhiteSpace(p.Nazwa) ? p.Dawka : NazwaP(p)) ?? "") + (sp ? T(" · czeka!") : ""), 13, sp ? Bad : Fg); nz.TextWrapping = TextWrapping.NoWrap; nz.TextTrimming = TextTrimming.CharacterEllipsis; nz.VerticalAlignment = VerticalAlignment.Center;
                if (za.Length > 0) { var zt = Txt(za, 11.5, Dim); zt.Margin = new Thickness(8, 0, 0, 0); zt.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(zt, Dock.Right); r.Children.Add(zt); }
                r.Children.Add(nz);
                var pp = p; var oo = o; r.MouseEnter += (s, e) => r.Background = new SolidColorBrush(Color.FromArgb(0x18, 255, 255, 255)); r.MouseLeave += (s, e) => r.Background = Brushes.Transparent;
                r.MouseLeftButtonUp += (s, e) => PrzypOkno(pp, oo, oo < DateTime.Now, true);
                najbl.Children.Add(r);
            }
        }

        void UsunWpis(Wpis w)
        {
            if (MessageBox.Show(T("Usunąć wpis: ") + OpisWpisu(w) + " · " + w.Ts.ToString("dd.MM HH:mm") + "?", "Velivo Glucose Monitor", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Wpisy.Usun(w); Pokazuj(); if (hist != null) HistPokaz(); WcPokaz();
        }

        // ✏ poprawa wpisu z wykresu (właściciel: „pomyliłem się i nie mogę nic z tym zrobić”): wartość, data i godzina, notatka; 🗑 usuń.
        //    Poprawiony = nowy wpis + stary usunięty (lustro na moich komputerach przenosi oba bez sprzeczności)
        void EdytujWpis(Wpis w, Window wl = null)
        {
            wl ??= win != null && win.IsVisible ? win : null;
            var o = new Window { Title = T("Popraw wpis") + " – Velivo Glucose Monitor", Owner = wl, WindowStartupLocation = wl != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI") };
            try { o.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16), MinWidth = 460 };
            sp.Children.Add(Txt(T("✏ Popraw wpis") + " · " + RodzajWpisu(w), 16, Fg, true));
            bool gl = w.Rodzaj == "glukometr", cis = w.Rodzaj == "cisnienie", ins = Wpisy.Insulina(w);
            var wart = Pole(gl ? (MgDl ? w.Wart : w.Wart / 18.018).ToString(MgDl ? "0" : "0.0", Kul) : w.Wart.ToString(w.Rodzaj == "waga" ? "0.0" : "0.#", Kul), 80);
            var w2 = Pole(cis ? w.Wart2.ToString("0") : "", 60); var w3 = Pole(cis && w.Wart3 > 0 ? w.Wart3.ToString("0") : "", 60);
            var data = Pole(w.Ts.ToString("dd.MM.yyyy"), 100); var godz = Pole(w.Ts.ToString("HH:mm"), 60); var not = Pole(w.Notatka, 240);
            var r = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            StackPanel Kol(string l, params UIElement[] e) { var k = new StackPanel { Margin = new Thickness(0, 0, 16, 6) }; k.Children.Add(Txt(l, 11.5, Dim)); var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) }; foreach (var x in e) h.Children.Add(x); k.Children.Add(h); return k; }
            r.Children.Add(cis ? Kol(T("Ciśnienie skurczowe / rozkurczowe (mmHg)"), wart, Txt(" / ", 13, Dim), w2, Txt(T("  tętno "), 12.5, Dim), w3)
                : Kol(ins ? T("Dawka (jednostki)") : gl ? T("Wynik glukometru (") + Jedn + ")" : T("Waga (kg)"), wart));
            r.Children.Add(Kol(T("Data"), DataPole(data))); r.Children.Add(Kol(T("Godzina"), GodzPole(godz))); r.Children.Add(Kol(T("Notatka (opcjonalnie)"), not));
            sp.Children.Add(r);
            var blad = Txt("", 12.5, Bad); blad.TextWrapping = TextWrapping.Wrap; sp.Children.Add(blad);
            var pr = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            pr.Children.Add(Przycisk(T("Zapisz"), () =>
            {
                bool ok = Liczba(wart.Text, out var v) && v > 0 && (gl ? (MgDl ? v <= 600 : v <= 33) : w.Rodzaj == "waga" ? v >= 2 && v <= 400 : cis ? v >= 50 && v <= 300 : v <= 300);
                if (!ok) { blad.Text = gl ? T("Wpisz wynik glukometru, np. 6,1") : w.Rodzaj == "waga" ? T("Wpisz wagę w kg, np. 78,5") : cis ? T("Wpisz ciśnienie, np. 125 / 80") : T("Wpisz dawkę w jednostkach, np. 6"); wart.Focus(); return; }
                double v2 = 0, v3 = 0;
                if (cis && (!Liczba(w2.Text, out v2) || v2 < 30 || v2 >= v)) { blad.Text = T("Wpisz ciśnienie rozkurczowe (niższe), np. 80"); w2.Focus(); return; }
                if (cis && w3.Text.Trim().Length > 0 && (!Liczba(w3.Text, out v3) || v3 < 20 || v3 > 250)) { blad.Text = T("Tętno – np. 72 (albo zostaw puste)"); w3.Focus(); return; }
                if (!DataZ(data.Text, out var d)) { blad.Text = T("Wpisz datę, np. 16.12.2026"); data.Focus(); return; }
                if (!Godzina(godz.Text, out var g)) { blad.Text = T("Wpisz godzinę, np. 22:15"); godz.Focus(); return; }
                Wpisy.Dodaj(new Wpis { Id = Guid.NewGuid().ToString("N"), Ts = d.Date + g, Rodzaj = w.Rodzaj, Nazwa = w.Nazwa, Notatka = not.Text.Trim(), Wart = gl ? (MgDl ? v : v * 18.018) : v, Wart2 = v2, Wart3 = v3 });
                Wpisy.Usun(w); o.Close(); Pokazuj(); if (hist != null) HistPokaz(); WcPokaz();
            }, true));
            pr.Children.Add(Przycisk(T("🗑 Usuń"), () =>
            {
                if (MessageBox.Show(o, T("Usunąć wpis: ") + OpisWpisu(w) + " · " + w.Ts.ToString("dd.MM HH:mm") + "?", "Velivo Glucose Monitor", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                Wpisy.Usun(w); o.Close(); Pokazuj(); if (hist != null) HistPokaz(); WcPokaz();
            }, false, null, B(0x7F, 0x1D, 0x1D), B(0x99, 0x1B, 0x1B)));
            pr.Children.Add(Przycisk(T("Anuluj"), () => o.Close()));
            sp.Children.Add(pr); o.Content = sp; o.ShowDialog();
        }

        static Border Chip(string t, bool on, Action a)
        {
            var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 10, 6), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, Background = on ? B(0x4C, 0x38, 0x8C) : Seg, Child = Txt(t, 12.5, on ? Brushes.White : Fg) };
            if (!on) { b.MouseEnter += (s, e) => b.Background = BtnH; b.MouseLeave += (s, e) => b.Background = Seg; }
            b.MouseLeftButtonUp += (s, e) => a(); return b;
        }
        static TextBox Pole(string v, double w) => new TextBox { Text = v ?? "", Width = w, Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(7, 5, 7, 5), FontSize = 14 };
        static void PoprawGodzine(TextBox t) => t.LostKeyboardFocus += (s, e) => { if (Godzina(t.Text, out var g)) t.Text = new DateTime(g.Ticks).ToString("HH:mm"); };
        static bool Liczba(string s, out double v) => double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        // ＋ Nowy wpis: rodzaj, insulina z listy (pamięta ostatnią), dawka / wynik, data i godzina (📅 kalendarz, 🕒 zegarek), notatka
        void NowyWpis(string rodzaj = null, string nazwa = null, double? dawka = null)
        {
            var wl = wc != null && wc.IsActive ? wc : win != null && win.IsVisible ? win : null;   // z okna Waga i ciśnienie - nad nim
            var w = new Window { Title = T("Nowy wpis") + " – Velivo Glucose Monitor", Owner = wl, WindowStartupLocation = wl != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), ShowInTaskbar = false };
            try { w.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            string rodz = rodzaj ?? Dane.Get("wpis-rodzaj") ?? "szybka", wyb = nazwa;
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16), Width = 640 };
            var rh = new Border(); var lista = new WrapPanel(); var inna = Pole("", 160); inna.Visibility = Visibility.Collapsed;
            var dawk = Pole(dawka is double dd ? dd.ToString("0.#", CultureInfo.InvariantCulture) : "", 80); var dawkL = Txt("", 11.5, Dim); var jL = Txt("", 13, Dim);
            var rozkW = Pole("", 60); var tetno = Pole("", 60); var rozk = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom }; rozk.Children.Add(rozkW); var tl = Txt(T("  tętno "), 12.5, Dim); tl.VerticalAlignment = VerticalAlignment.Center; rozk.Children.Add(tl); rozk.Children.Add(tetno);
            var godz = Pole(DateTime.Now.ToString("HH:mm"), 70); PoprawGodzine(godz); var data = Pole(DateTime.Today.ToString("dd.MM.yyyy"), 100); var godzL = Txt(T("Data i godzina"), 11.5, Dim); var not = Pole("", 260); var blad = Txt("", 12.5, Hi);   // waga i ciśnienie – dowolna data (dawne pomiary)
            void Pokaz()
            {
                var rr = new[] { "szybka", "dluga", "glukometr", "waga", "cisnienie", "sensor" };
                rh.Child = Wybor(new[] { T("💉 Insulina szybka"), T("💉 Insulina długa"), T("📟 Glukometr"), T("⚖ Waga"), T("❤ Ciśnienie"), T("📡 Sensor") }, Array.IndexOf(rr, rodz), i => { rodz = rr[i]; wyb = null; dawk.Text = rozkW.Text = tetno.Text = ""; blad.Text = ""; Pokaz(); });
                lista.Children.Clear(); bool ins = Wpisy.Insulina(new Wpis { Rodzaj = rodz });
                rozk.Visibility = rodz == "cisnienie" ? Visibility.Visible : Visibility.Collapsed;
                if (ins)
                {
                    var znane = rodz == "szybka" ? Wpisy.Szybkie : Wpisy.Dlugie; wyb ??= Dane.Get("wpis-" + rodz + "-nazwa") ?? znane[0];
                    bool wlasna = !znane.Contains(wyb);
                    foreach (var n in znane) { var nn = n; lista.Children.Add(Chip(n, n == wyb && !wlasna, () => { wyb = nn; Pokaz(); })); }
                    lista.Children.Add(Chip(T("＋ inna…"), wlasna, () => { wyb = inna.Text.Trim().Length > 0 ? inna.Text.Trim() : " "; Pokaz(); inna.Focus(); }));
                    inna.Visibility = wlasna ? Visibility.Visible : Visibility.Collapsed; if (wlasna && inna.Text.Trim().Length == 0 && wyb.Trim().Length > 0) inna.Text = wyb;
                }
                else inna.Visibility = Visibility.Collapsed;
                lista.Visibility = ins ? Visibility.Visible : Visibility.Collapsed;
                if (rodz == "sensor")
                {   // 📡 znacznik na wykresie: nowy sensor (sam dochodzi z LibreLinkUp, tu – ręcznie) albo awaria / odklejony
                    if (wyb != "start" && wyb != "awaria") wyb = "awaria";
                    lista.Children.Add(Chip(T("⚠ awaria – odkleił się / błąd"), wyb == "awaria", () => { wyb = "awaria"; Pokaz(); }));
                    lista.Children.Add(Chip(T("📡 nowy sensor założony"), wyb == "start", () => { wyb = "start"; Pokaz(); }));
                    lista.Visibility = Visibility.Visible;
                }
                dawk.Visibility = dawkL.Visibility = jL.Visibility = rodz == "sensor" ? Visibility.Collapsed : Visibility.Visible;
                if (rodz == "dluga" && dawka == null && dawk.Text.Trim().Length == 0 && Dane.Get("wpis-dluga-dawka") is string sd) dawk.Text = sd;   // insulina długa – stała dawka podpowiadana (ostatnio zapisana)
                dawkL.Text = ins ? T("Dawka (jednostki)") : rodz == "glukometr" ? T("Wynik glukometru (") + Jedn + ")" : rodz == "waga" ? T("Waga (kg)") : T("Ciśnienie skurczowe / rozkurczowe (mmHg)"); jL.Text = ins ? T(" j.") : rodz == "glukometr" ? " " + Jedn : rodz == "waga" ? " kg" : " /";
            }
            sp.Children.Add(Txt(T("＋ Nowy wpis"), 16, Fg, true)); rh.Margin = new Thickness(0, 10, 0, 6); sp.Children.Add(rh);
            sp.Children.Add(lista); sp.Children.Add(inna);
            var cz = Przycisk(T("⏳ Czas działania insulin…"), CzasDzialania, false, T("Ile godzin działa każda insulina – wartości orientacyjne, możesz wpisać swoje")); cz.HorizontalAlignment = HorizontalAlignment.Left; cz.Padding = new Thickness(10, 4, 10, 4); cz.Margin = new Thickness(0, 2, 0, 4); sp.Children.Add(cz);
            var r = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            StackPanel Kol(UIElement l, params UIElement[] e) { var s = new StackPanel { Margin = new Thickness(0, 0, 16, 6) }; s.Children.Add(l); var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) }; foreach (var x in e) { if (x is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(x); } s.Children.Add(h); return s; }
            r.Children.Add(Kol(dawkL, dawk, jL, rozk)); r.Children.Add(Kol(godzL, DataPole(data), new Border { Width = 10 }, GodzPole(godz))); r.Children.Add(Kol(Txt(T("Notatka (opcjonalnie)"), 11.5, Dim), not));
            sp.Children.Add(r); blad.Margin = new Thickness(0, 4, 0, 0); sp.Children.Add(blad);
            var przy = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            void Zapisz()
            {
                if (rodz == "sensor")
                {
                    if (!Godzina(godz.Text, out var gs)) { blad.Text = T("Wpisz godzinę, np. 22:15"); godz.Focus(); return; }
                    if (!DataZ(data.Text, out var ds) || ds.Year < 1990 || ds > DateTime.Today.AddDays(1)) { blad.Text = T("Wpisz datę, np. 16.12.2026"); data.Focus(); return; }
                    Wpisy.Dodaj(new Wpis { Id = Guid.NewGuid().ToString("N"), Ts = ds.Date + gs, Rodzaj = "sensor", Nazwa = wyb == "start" ? "start" : "awaria", Notatka = not.Text.Trim() });
                    Dane.Put("wpis-rodzaj", rodz); w.Close(); Pokazuj(); if (hist != null) HistPokaz(); SensorPokaz(); WidzetPokaz(); TrayIkona(); return;
                }
                bool ok = Liczba(dawk.Text, out var v) && v > 0 && (rodz == "glukometr" ? (MgDl ? v <= 600 : v <= 33) : rodz == "waga" ? v >= 2 && v <= 400 : rodz == "cisnienie" ? v >= 50 && v <= 300 : v <= 300);
                if (!ok) { blad.Text = rodz == "glukometr" ? T("Wpisz wynik glukometru, np. 6,1") : rodz == "waga" ? T("Wpisz wagę w kg, np. 78,5") : rodz == "cisnienie" ? T("Wpisz ciśnienie, np. 125 / 80") : T("Wpisz dawkę w jednostkach, np. 6"); dawk.Focus(); return; }
                double v2 = 0, v3 = 0;
                if (rodz == "cisnienie" && (!Liczba(rozkW.Text, out v2) || v2 < 30 || v2 >= v)) { blad.Text = T("Wpisz ciśnienie rozkurczowe (niższe), np. 80"); rozkW.Focus(); return; }
                if (rodz == "cisnienie" && tetno.Text.Trim().Length > 0 && (!Liczba(tetno.Text, out v3) || v3 < 20 || v3 > 250)) { blad.Text = T("Tętno – np. 72 (albo zostaw puste)"); tetno.Focus(); return; }
                if (!Godzina(godz.Text, out var g)) { blad.Text = T("Wpisz godzinę, np. 22:15"); godz.Focus(); return; }
                if (!DataZ(data.Text, out var dd) || dd.Year < 1990 || dd > DateTime.Today.AddDays(1)) { blad.Text = T("Wpisz datę, np. 16.12.2026"); data.Focus(); return; }
                var ts = dd.Date + g;   // dowolna data i godzina – także dawne pomiary i zaplanowane na później
                bool ins2 = rodz == "szybka" || rodz == "dluga"; string n = !ins2 ? "" : (inna.Visibility == Visibility.Visible ? inna.Text.Trim() : wyb);
                if (ins2 && string.IsNullOrWhiteSpace(n)) { blad.Text = T("Wpisz nazwę insuliny"); inna.Focus(); return; }
                if (rodz == "dluga" && NiedawnaDluga(ts) is Wpis byl && MessageBox.Show(w, byl.Nazwa + T(" był już przyjęty ") + byl.Ts.ToString("HH:mm") + " (" + Jedn2(byl.Wart) + T("). Zapisać kolejną dawkę insuliny długiej?"), "Velivo Glucose Monitor", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                Wpisy.Dodaj(new Wpis { Id = Guid.NewGuid().ToString("N"), Ts = ts, Rodzaj = rodz, Nazwa = n, Notatka = not.Text.Trim(), Wart = rodz == "glukometr" ? (MgDl ? v : v * 18.018) : v, Wart2 = v2, Wart3 = v3 });
                Dane.Put("wpis-rodzaj", rodz); if (ins2) Dane.Put("wpis-" + rodz + "-nazwa", n); if (rodz == "dluga") Dane.Put("wpis-dluga-dawka", v.ToString("0.#", CultureInfo.InvariantCulture));
                w.Close(); Pokazuj(); if (hist != null) HistPokaz(); WcPokaz(); PrzypOdswiez();
            }
            przy.Children.Add(Przycisk(T("Zapisz"), Zapisz, true)); przy.Children.Add(Przycisk(T("Anuluj"), () => w.Close()));
            sp.Children.Add(przy);
            var ostP = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };   // ostatnie wpisy – 🗑 usuwa pomyłkę
            void Ostatnie()
            {
                ostP.Children.Clear(); var l = Wpisy.Wszystkie.OrderByDescending(x => x.Ts).Take(6).ToList(); if (l.Count == 0) return;
                ostP.Children.Add(Txt(T("Ostatnie wpisy"), 11.5, Dim));
                foreach (var x in l)
                {
                    var xx = x; var r2 = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                    var k = Przycisk("🗑", () => { UsunWpis(xx); Ostatnie(); }, false, T("Usuń ten wpis (pomyłka)")); k.Padding = new Thickness(8, 3, 8, 3); k.Margin = new Thickness(0); DockPanel.SetDock(k, Dock.Right); r2.Children.Add(k);
                    var tt = Txt(x.Ts.ToString("dd.MM HH:mm") + "   " + OpisWpisu(x) + (string.IsNullOrEmpty(x.Notatka) ? "" : " · " + x.Notatka), 12.5, KolorWpisu(x)); tt.VerticalAlignment = VerticalAlignment.Center; r2.Children.Add(tt); ostP.Children.Add(r2);
                }
            }
            Ostatnie(); sp.Children.Add(ostP);
            w.Content = sp; Pokaz();
            w.KeyDown += (s, e) => { if (e.Key == Key.Enter) Zapisz(); else if (e.Key == Key.Escape) w.Close(); };
            w.Loaded += (s, e) => dawk.Focus(); w.ShowDialog();
        }

        // ---------- ⏰ przypomnienia o lekach i insulinie ----------
        sealed class Przyp { public string Id, Rodzaj, Nazwa, Dawka, Godz, Dni = "1111111", Start; public int CoDni, Powtorz = 10; public bool Wl = true; public string Zrobione, Odlozone, Zm; }   // Godz: jedna albo kilka godzin „08:00,20:00”; Dni: Pn..Nd; CoDni > 0 = co N dni od Start; Zrobione: potwierdzone dawki „rrrr-mm-dd gg:mm;…”; Odlozone: „dawka|do kiedy”
        static string PlikPrzyp => System.IO.Path.Combine(Dane.Dir, "przypomnienia.json");
        List<Przyp> przyp; readonly Dictionary<string, Window> przypOkna = new Dictionary<string, Window>(); readonly Dictionary<string, DateTime> przypDzwonek = new Dictionary<string, DateTime>(); DateTime przypSpr; Window przypWin; readonly DateTime przypStart = DateTime.Now;
        internal bool PrzypominaTeraz => przypOkna.Count > 0;

        List<Przyp> Przypomnienia()
        {
            if (przyp != null) return przyp;
            przyp = new List<Przyp>();
            try
            {
                if (File.Exists(PlikPrzyp)) foreach (var d in Dane.Json.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(PlikPrzyp)) ?? new List<Dictionary<string, object>>())
                    {
                        { var p0 = PrzypZ(d); przyp.Add(p0); przypSyg[p0.Id] = PrzypSyg(p0); }   // wczytane - bez nowego czasu zmiany
                    }
            }
            catch (Exception ex) { Dane.Log("przypomnienia: " + ex.Message); }
            return przyp;
        }
        static Przyp PrzypZ(Dictionary<string, object> d)
        {
            string S(string k) => d.TryGetValue(k, out var v) ? v as string : null; int I(string k, int def) => d.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : def;
            return new Przyp { Id = S("id") ?? Guid.NewGuid().ToString("N"), Rodzaj = S("rodzaj") ?? "lek", Nazwa = S("nazwa") ?? "", Dawka = S("dawka") ?? "", Godz = S("godz") ?? "08:00", Dni = S("dni") ?? "1111111", Start = S("start"), CoDni = I("coDni", 0), Powtorz = I("powtorz", 10), Wl = !d.TryGetValue("wl", out var wl) || !(wl is bool b) || b, Zrobione = S("zrobione"), Odlozone = S("odlozone"), Zm = S("zm") };
        }
        static Dictionary<string, object> PrzypDo(Przyp p) => new Dictionary<string, object> { ["id"] = p.Id, ["rodzaj"] = p.Rodzaj, ["nazwa"] = p.Nazwa, ["dawka"] = p.Dawka, ["godz"] = p.Godz, ["dni"] = p.Dni, ["start"] = p.Start, ["coDni"] = p.CoDni, ["powtorz"] = p.Powtorz, ["wl"] = p.Wl, ["zrobione"] = p.Zrobione, ["odlozone"] = p.Odlozone, ["zm"] = p.Zm };
        // ustawienia przypomnienia (bez stanu dawek) - zmiana = nowy czas zmiany „zm” (lustro: nowsza zmiana wygrywa)
        static string PrzypSyg(Przyp p) => string.Join("|", p.Rodzaj, p.Nazwa, p.Dawka, p.Godz, p.Dni, p.Start, p.CoDni, p.Powtorz, p.Wl);
        readonly Dictionary<string, string> przypSyg = new Dictionary<string, string>();

        void ZapiszPrzyp()
        {
            try
            {
                foreach (var p in przyp) { var sg = PrzypSyg(p); if (!przypSyg.TryGetValue(p.Id, out var o) || o != sg) { p.Zm = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture); przypSyg[p.Id] = sg; } }
                var t = Dane.Json.Serialize(przyp.Select(PrzypDo).ToList());
                File.WriteAllText(PlikPrzyp + ".tmp", t, new UTF8Encoding(false)); if (File.Exists(PlikPrzyp)) File.Replace(PlikPrzyp + ".tmp", PlikPrzyp, null); else File.Move(PlikPrzyp + ".tmp", PlikPrzyp);
                Siec.Zmiana();   // 🏠 lustro: zmiana od razu do moich komputerów
            }
            catch (Exception ex) { Dane.Log("zapis przypomnień: " + ex.Message); }
        }
        static bool Dzis(Przyp p, DateTime d) => Logika.Dzis(p.Dni, p.Start, p.CoDni, d);
        // godziny przypomnienia (jedno przypomnienie może mieć kilka, np. Levemir 08:00 i 20:00); każda dawka potwierdzana osobno
        static List<TimeSpan> Godziny(Przyp p) => Logika.Godziny(p.Godz);
        static string GodzTekst(Przyp p) => string.Join(", ", Godziny(p).Select(g => new DateTime(g.Ticks).ToString("HH:mm")));
        static string[] Stan(Przyp p, DateTime occ) => Logika.Stan(p.Zrobione, occ);
        static bool Zrobione(Przyp p, DateTime occ) => Stan(p, occ) != null;
        static void Zrob(Przyp p, DateTime occ, string jak) => p.Zrobione = Logika.Zrob(p.Zrobione, occ, jak, DateTime.Now);
        static DateTime Odlozone(Przyp p, DateTime occ) { foreach (var x in (p.Odlozone ?? "").Split(';')) { var a = x.Split('|'); if (a.Length == 2 && a[0] == Klucz(occ) && DateTime.TryParse(a[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d; } return DateTime.MinValue; }
        static void Odloz(Przyp p, DateTime occ, DateTime doKiedy) => p.Odlozone = Klucz(occ) + "|" + doKiedy.ToString("s", CultureInfo.InvariantCulture);
        static IEnumerable<DateTime> DawkiDzis(Przyp p) => Dzis(p, DateTime.Today) ? Godziny(p).Select(g => DateTime.Today + g) : Enumerable.Empty<DateTime>();
        static DateTime? Nastepne(Przyp p) { for (int k = 0; k < 400; k++) { var d = DateTime.Today.AddDays(k); if (!Dzis(p, d)) continue; foreach (var g in Godziny(p)) if (d + g > DateTime.Now || (k == 0 && !Zrobione(p, d + g))) return d + g; } return null; }
        // nazwy domyślne przypomnień zapisane zawsze po polsku, pokazywane w języku programu (Twoje nazwy, np. Munjaro – bez zmian)
        static readonly string[] NazwyDomyslne = { "Wymiana sensora", "Pomiar glukometrem", "Pomiar ciśnienia", "Ważenie" };
        static string DomyslnaPL(string n) => NazwyDomyslne.FirstOrDefault(d => Velivo.Jezyk.Jest(d, n?.Trim()));
        static string NazwaP(Przyp p) => DomyslnaPL(p.Nazwa) is string d ? T(d) : p.Nazwa;
        static string Ikona(string r) => r == "cisnienie" ? "❤" : r == "waga" ? "⚖" : r == "szybka" || r == "dluga" ? "💉" : r == "lek" ? "💊" : r == "glukometr" ? "📟" : r == "sensor" ? "📡" : "⏰";
        static string RodzajTekst(string r) => r == "cisnienie" ? T("pomiar ciśnienia") : r == "waga" ? T("ważenie") : r == "szybka" ? T("insulina szybka") : r == "dluga" ? T("insulina długa") : r == "lek" ? T("lek") : r == "glukometr" ? T("pomiar glukometrem") : r == "sensor" ? T("wymiana sensora") : T("inne");
        static double? Jednostki(string s) { var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"\d+([.,]\d+)?"); return m.Success && Liczba(m.Value, out var v) ? v : (double?)null; }
        // insulina długa podana w ostatnich 8 godzinach – pytanie przed drugą dawką (dwie dawki na dobę, np. 08:00 i 20:00, nie są blokowane)
        static Wpis NiedawnaDluga(DateTime ts) => Wpisy.Wszystkie.Where(x => x.Rodzaj == "dluga" && Math.Abs((x.Ts - ts).TotalHours) < 8).OrderByDescending(x => x.Ts).FirstOrDefault();

        // co 15 s z zegara programu: dawki z dzisiaj, których godzina minęła, nie są potwierdzone ani odłożone (także te, które przypadły, gdy komputer był wyłączony)
        void PrzypSprawdz()
        {
            if (DateTime.Now - przypSpr < TimeSpan.FromSeconds(15) || DateTime.Now - przypStart < TimeSpan.FromSeconds(90)) return; przypSpr = DateTime.Now;   // 90 s po starcie: lustro zdąży przynieść to, co zrobione na innym komputerze
            List<Wpis> wsz = null; bool zrob = false;
            foreach (var p in Przypomnienia().ToList())
                foreach (var occ in p == przypWyb ? Enumerable.Empty<DateTime>() : DawkiDzis(p))   // przypomnienie w trakcie zmiany nie dzwoni (wpisywane godziny nie są jeszcze zapisane)
                {
                    string k = p.Id + "|" + Klucz(occ);
                    if (p.Wl && occ <= DateTime.Now && (p.Rodzaj == "glukometr" || p.Rodzaj == "cisnienie" || p.Rodzaj == "waga") && !Zrobione(p, occ)
                        && (wsz ??= Wpisy.Wszystkie).FirstOrDefault(w => w.Rodzaj == p.Rodzaj && w.Ts >= occ.AddMinutes(-60) && w.Ts <= DateTime.Now) is Wpis wz)
                    { p.Zrobione = Logika.Zrob(p.Zrobione, occ, "p", wz.Ts); zrob = true; }   // ✓ pomiar już wpisany (też na innym komputerze) – przypomnienie wykonane samo
                    if (!p.Wl || DateTime.Now < occ || Zrobione(p, occ)) { if (przypOkna.TryGetValue(k, out var o0) && (!p.Wl || Zrobione(p, occ))) o0.Close(); continue; }
                    if (DateTime.Now < Odlozone(p, occ)) { if (przypOkna.TryGetValue(k, out var o1)) o1.Close(); continue; }   // odłożone (też na innym komputerze) – okienko i znak w widżecie znikają do tej pory
                    if (!przypDzwonek.TryGetValue(k, out var ost) || DateTime.Now - ost >= TimeSpan.FromMinutes(Math.Max(1, p.Powtorz))) { przypDzwonek[k] = DateTime.Now; PrzypOkno(p, occ, DateTime.Now - occ > TimeSpan.FromMinutes(30)); }
                }
            if (zrob) { ZapiszPrzyp(); PrzypOdswiez(); Rysuj(); WcPokaz(); WidzetPokaz(); }
        }

        // okienko przypomnienia na wierzchu przy zegarze + dźwięk; bez reakcji powtórka co „Powtarzaj co” minut, widżet miga
        void PrzypOkno(Przyp p, DateTime occ, bool spoznione, bool zWykresu = false)   // zWykresu: kliknięte ⏰ na wykresie - bez dźwięku, dawka z godziną przypomnienia
        {
            if (!zWykresu && Dane.Get("alarm-dzwiek") != "0") System.Media.SystemSounds.Exclamation.Play();
            Przyp P0() => Przypomnienia().FirstOrDefault(x => x.Id == p.Id) ?? p;   // zawsze bieżące przypomnienie z listy (po „Anuluj” albo lustrze lista jest wczytana od nowa)
            string k = p.Id + "|" + Klucz(occ), godz = occ.ToString("HH:mm");
            if (przypOkna.TryGetValue(k, out var jest)) { jest.Topmost = false; jest.Topmost = true; jest.Activate(); WidzetPokaz(); return; }
            var wa = SystemParameters.WorkArea;
            var w = new Window { Title = T("Przypomnienie") + " – Velivo Glucose Monitor", Width = 420, SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.ToolWindow, ResizeMode = ResizeMode.NoResize, Topmost = true, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), ShowInTaskbar = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = wa.Right - 440, Top = wa.Bottom - 230 - 20 * przypOkna.Count };
            var sp = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };
            var g = new StackPanel { Orientation = Orientation.Horizontal }; var ik = Txt("⏰", 30); ik.Margin = new Thickness(0, 0, 12, 0); g.Children.Add(ik);
            var op = new StackPanel(); op.Children.Add(Txt(godz + " · " + Ikona(p.Rodzaj) + " " + (NazwaP(p) + " " + p.Dawka).Trim(), 17, Fg, true));
            op.Children.Add(Txt(RodzajTekst(p.Rodzaj) + (ost?.Mg is double mg && !Stary ? T(" · glukoza teraz ") + Fmt(mg) + " " + Jedn : ""), 12.5, Dim));
            var stn = Stan(P0(), occ);   // stan dawki z bieżącej listy: przyjęta / pominięta / czeka
            if (stn != null && stn.Length > 1 && stn[1] == "p") op.Children.Add(Txt(T("✓ Przyjęta") + (stn.Length > 2 ? T(" o ") + stn[2] : ""), 12.5, Ok));
            else if (stn != null) op.Children.Add(Txt(stn.Length > 1 && stn[1] == "s" ? T("Pominięta") : T("Od jutra"), 12.5, Dim));
            else if (spoznione) op.Children.Add(Txt(T("Nie potwierdzone – przypomnienie z ") + godz, 12.5, Hi));
            g.Children.Add(op); sp.Children.Add(g);
            var pr = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            void Zamknij(Action a) { a(); ZapiszPrzyp(); przypOkna.Remove(k); przypDzwonek.Remove(k); w.Close(); WidzetPokaz(); PrzypOdswiez(); Rysuj(); }
            pr.Children.Add(Przycisk(p.Rodzaj == "glukometr" || p.Rodzaj == "cisnienie" || p.Rodzaj == "waga" ? T("✓ Wpisz pomiar") : T("✓ Przyjęte"), () =>
            {
                if (p.Rodzaj == "glukometr" || p.Rodzaj == "cisnienie" || p.Rodzaj == "waga") { var rp = p.Rodzaj; Zamknij(() => Zrob(P0(), occ, "p")); NowyWpis(rp); return; }   // pomiar: od razu okno wpisu, wynik na swoim wykresie
                if (p.Rodzaj == "szybka" || p.Rodzaj == "dluga")
                {
                    if (p.Rodzaj == "dluga" && NiedawnaDluga(zWykresu && occ < DateTime.Now ? occ : DateTime.Now) is Wpis byl && MessageBox.Show(w, byl.Nazwa + T(" był już przyjęty ") + byl.Ts.ToString("HH:mm") + " (" + Jedn2(byl.Wart) + T("). Zapisać kolejną dawkę insuliny długiej?"), "Velivo Glucose Monitor", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                    if (Jednostki(p.Dawka) is double j && j > 0) { Wpisy.Dodaj(new Wpis { Id = Guid.NewGuid().ToString("N"), Ts = zWykresu && occ < DateTime.Now ? occ : DateTime.Now, Rodzaj = p.Rodzaj, Nazwa = p.Nazwa, Wart = j, Notatka = T("z przypomnienia") }); Pokazuj(); if (hist != null) HistPokaz(); }
                    else { Zamknij(() => Zrob(P0(), occ, "p")); NowyWpis(p.Rodzaj, p.Nazwa); return; }
                }
                Zamknij(() => Zrob(P0(), occ, "p"));
            }, false, T("Zapisuje przyjęcie (insulina od razu trafia na wykres)"), Zielony, ZielonyH));
            pr.Children.Add(Przycisk(T("⏱ Za ") + p.Powtorz + T(" min"), () => Zamknij(() => Odloz(P0(), occ, DateTime.Now.AddMinutes(p.Powtorz)))));
            if (p.Rodzaj == "glukometr" || p.Rodzaj == "cisnienie" || p.Rodzaj == "waga") pr.Children.Add(Przycisk(T("✓ Już zrobione"), () => Zamknij(() => Zrob(P0(), occ, "p")), false, T("Pomiar był już zrobiony (np. wpisany na innym komputerze) – bez nowego wpisu")));
            pr.Children.Add(Przycisk(T("Pomiń tę dawkę"), () => Zamknij(() => Zrob(P0(), occ, "s"))));
            if (zWykresu) pr.Children.Add(Przycisk(T("✏ Zmień albo usuń przypomnienie"), () => { w.Close(); przypOkna.Remove(k); Przypomnienia_Okno(); przypWyb = p; PrzypOdswiez(); }));
            sp.Children.Add(pr); w.Content = sp;
            w.Closed += (s, e) => { przypOkna.Remove(k); WidzetPokaz(); };   // zamknięte krzyżykiem = przypomni znowu po czasie powtórki
            w.Tag = p; przypOkna[k] = w; w.Show(); WidzetPokaz();   // Tag: przypomnienie - widżet pokazuje ikonę jego rodzaju
        }

        // ⏰ okno listy przypomnień (16:9): po lewej lista, po prawej edycja zaznaczonego
        Przyp przypWyb; string przypGodzStare = "";   // godziny przypomnienia przed zmianą – pominięte zostają tylko nowo dodane godziny, które dziś już minęły
        void Przypomnienia_Okno()
        {
            if (przypWin != null) { przypWin.Activate(); return; }
            var wa = SystemParameters.WorkArea;
            przypWin = new Window { Title = T("Przypomnienia") + " – Velivo Glucose Monitor", Width = Math.Min(1120, wa.Width - 20), Height = Math.Min(630, wa.Height - 20), MinWidth = 900, MinHeight = 520, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            try { przypWin.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glukoza.ico"))); } catch (Exception) { }
            przypWin.Closed += (s, e) => { przypWin = null; przypWyb = null; };
            PrzypOdswiez(); przypWin.Show();
        }
        void PrzypOdswiez()
        {
            NajblizszePokaz(); if (przypWin == null) return;
            var g = new Grid { Margin = new Thickness(14) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430) });
            // lista
            var l = new DockPanel(); var gora = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(gora, Dock.Top);
            var dod = Przycisk(T("＋ Dodaj przypomnienie"), () => { przypWyb = new Przyp { Id = Guid.NewGuid().ToString("N"), Rodzaj = "dluga", Nazwa = Dane.Get("wpis-dluga-nazwa") ?? "Lantus", Godz = "22:00", Start = DateTime.Today.ToString("yyyy-MM-dd") }; przypGodzStare = ""; PrzypOdswiez(); }, false, null, Zielony, ZielonyH); dod.Margin = new Thickness(0);
            DockPanel.SetDock(dod, Dock.Right); gora.Children.Add(dod); gora.Children.Add(Txt(T("⏰ Przypomnienia"), 16, Fg, true)); l.Children.Add(gora);
            var op = Txt(T("O podanej godzinie program pokaże okienko przy zegarze z dźwiękiem i będzie przypominać, dopóki nie klikniesz „Przyjęte”. Działa, gdy program jest uruchomiony – nie zastępuje przypomnień w telefonie."), 12, Dim); op.Margin = new Thickness(0, 8, 0, 0); DockPanel.SetDock(op, Dock.Bottom); l.Children.Add(op);
            var lst = new StackPanel();
            foreach (var p in Przypomnienia().OrderBy(x => Godziny(x).FirstOrDefault()))
            {
                var pp = p; var r = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
                var row = new Border { Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(8), Background = p == przypWyb ? B(0x4C, 0x38, 0x8C) : Brushes.Transparent, Cursor = Cursors.Hand, Child = r };
                if (p != przypWyb) { row.MouseEnter += (s, e) => row.Background = BtnH; row.MouseLeave += (s, e) => row.Background = Brushes.Transparent; }
                row.MouseLeftButtonUp += (s, e) => { przypWyb = pp; przypGodzStare = pp.Godz ?? ""; PrzypOdswiez(); };
                var sw = Przelacznik(p.Wl, v => { pp.Wl = v; ZapiszPrzyp(); PrzypOdswiez(); }); DockPanel.SetDock(sw, Dock.Right); r.Children.Add(sw);
                var dni = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }; DockPanel.SetDock(dni, Dock.Right);
                if (p.CoDni > 0) dni.Children.Add(Txt(T("następne: ") + (Nastepne(p)?.ToString("dd.MM") ?? "–"), 12, Dim));
                else { var nz = DniNazwy(); for (int i = 0; i < 7; i++) dni.Children.Add(new Border { Width = 24, Height = 22, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 3, 0), Background = p.Dni[i] == '1' ? Acc : Seg, Child = new TextBlock { Text = nz[i], FontSize = 10.5, Foreground = p.Dni[i] == '1' ? Brushes.White : Dim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); }
                r.Children.Add(dni);
                var t = Txt(string.Join("\n", Godziny(p).Select(x => new DateTime(x.Ticks).ToString("HH:mm"))), Godziny(p).Count > 1 ? 16 : 20, p.Wl ? Fg : Dim, true); t.Width = 70; t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, Dock.Left); r.Children.Add(t);
                var o = new StackPanel(); o.Children.Add(Txt(Ikona(p.Rodzaj) + " " + (NazwaP(p) + " " + p.Dawka).Trim(), 14, p.Wl ? Fg : Dim, true));
                var podp = new TextBlock { FontSize = 12, Foreground = Dim, TextWrapping = TextWrapping.Wrap }; podp.Inlines.Add(RodzajTekst(p.Rodzaj) + " · " + (p.CoDni > 0 ? T("co ") + p.CoDni + T(" dni") : p.Dni == "1111111" ? T("codziennie") : p.Dni == "1111100" ? T("dni robocze") : T("wybrane dni")));
                foreach (var occ in DawkiDzis(p))   // stan każdej dzisiejszej dawki: ustawione → czeka na potwierdzenie → przyjęta / pominięta
                {
                    var st = Stan(p, occ); string tx; Brush k;
                    if (st != null && st.Length > 1 && st[1] == "p") { tx = T(": przyjęta") + (st.Length > 2 ? T(" o ") + st[2] : "") + " ✓"; k = Ok; }
                    else if (st != null && st.Length > 1 && st[1] == "s") { tx = T(": pominięta"); k = Dim; }
                    else if (st != null) { tx = T(": od jutra"); k = Dim; }
                    else if (!p.Wl) { tx = T(": wyłączone"); k = Dim; }
                    else if (occ > DateTime.Now) { tx = T(": ustawione"); k = Fg; }
                    else { tx = T(": czeka na potwierdzenie"); k = Hi; }
                    podp.Inlines.Add(new System.Windows.Documents.Run("\n" + occ.ToString("HH:mm") + tx) { Foreground = k });
                }
                o.Children.Add(podp); r.Children.Add(o); lst.Children.Add(row);
            }
            if (lst.Children.Count == 0) lst.Children.Add(Txt(T("Nie masz jeszcze przypomnień. Kliknij „＋ Dodaj przypomnienie”."), 13, Dim));
            l.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = lst });
            g.Children.Add(Karta(l, new Thickness(14, 12, 14, 10)));
            // edycja
            var ed = new StackPanel();
            if (przypWyb == null) ed.Children.Add(Txt(T("Kliknij przypomnienie na liście, żeby je zmienić, albo dodaj nowe."), 13, Dim));
            else PrzypEdycja(ed, przypWyb);
            var ek = Karta(ed, new Thickness(16, 12, 16, 12)); ek.Margin = new Thickness(12, 0, 0, 0); Grid.SetColumn(ek, 1); g.Children.Add(ek);
            przypWin.Content = g;
        }
        static string[] DniNazwy() => new[] { T("Pn"), T("Wt"), T("Śr"), T("Cz"), T("Pt"), T("So"), T("Nd") };
        static Border Przelacznik(bool on, Action<bool> zmien)
        {
            var kolko = new Ellipse { Width = 14, Height = 14, Fill = Brushes.White, HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(3) };
            var b = new Border { Width = 38, Height = 20, CornerRadius = new CornerRadius(10), Background = on ? Acc : B(0x3A, 0x3F, 0x55), Child = kolko, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = on ? T("Włączone – kliknij, aby wyłączyć") : T("Wyłączone – kliknij, aby włączyć") };
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; zmien(!on); }; return b;
        }
        void PrzypEdycja(StackPanel ed, Przyp p)
        {
            bool nowe = !Przypomnienia().Contains(p);
            ed.Children.Add(Txt(nowe ? T("Nowe przypomnienie") : T("Zmiana przypomnienia"), 15, Fg, true));
            var rodzaje = new[] { "dluga", "szybka", "lek", "glukometr", "cisnienie", "waga", "sensor", "inne" };
            var rw = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            string NazwaDomyslna(string rr) => rr == "szybka" || rr == "dluga" ? Dane.Get("wpis-" + rr + "-nazwa") ?? (rr == "szybka" ? Wpisy.Szybkie[0] : Wpisy.Dlugie[0]) : rr == "sensor" ? T("Wymiana sensora") : rr == "glukometr" ? T("Pomiar glukometrem") : rr == "cisnienie" ? T("Pomiar ciśnienia") : rr == "waga" ? T("Ważenie") : "";
            foreach (var r in rodzaje) { var rr = r; rw.Children.Add(Chip(Ikona(r) + " " + RodzajTekst(r), p.Rodzaj == r, () => { if (p.Rodzaj != rr && (string.IsNullOrWhiteSpace(p.Nazwa) || DomyslnaPL(p.Nazwa) != null || rr == "szybka" || rr == "dluga")) p.Nazwa = NazwaDomyslna(rr); p.Rodzaj = rr; PrzypOdswiez(); })); }   // Twoja nazwa (np. Munjaro) zostaje przy zmianie rodzaju – podmieniana tylko nazwa domyślna
            ed.Children.Add(rw);
            TextBox Wiersz(string n, string v, double w) { ed.Children.Add(Txt(n, 11.5, Dim)); var t = Pole(v, w); t.Margin = new Thickness(0, 3, 0, 5); t.HorizontalAlignment = HorizontalAlignment.Left; ed.Children.Add(t); return t; }
            var nazwa = Wiersz(p.Rodzaj == "szybka" || p.Rodzaj == "dluga" ? T("Insulina (nazwa)") : T("Nazwa (np. Metformina)"), NazwaP(p), 380);
            if (p.Rodzaj == "szybka" || p.Rodzaj == "dluga") { var lw = new WrapPanel { Margin = new Thickness(0, -4, 0, 6) }; foreach (var n in p.Rodzaj == "szybka" ? Wpisy.Szybkie : Wpisy.Dlugie) { var nn = n; lw.Children.Add(Chip(n, nazwa.Text == n, () => { p.Nazwa = nn; nazwa.Text = nn; PrzypOdswiez(); })); } ed.Children.Add(lw); }
            var dawka = Wiersz(p.Rodzaj == "szybka" || p.Rodzaj == "dluga" ? T("Dawka (np. 18 j.) – „Przyjęte” zapisze ją na wykresie") : T("Dawka / opis (opcjonalnie)"), p.Dawka, 180);
            nazwa.TextChanged += (s, e) => p.Nazwa = nazwa.Text; dawka.TextChanged += (s, e) => p.Dawka = dawka.Text;   // wpisany tekst przetrwa kliknięcie dnia / rodzaju (okno buduje się od nowa)
            ed.Children.Add(Txt(T("Godziny przyjmowania (np. 8 i 20 – każda dawka potwierdzana osobno)"), 11.5, Dim));
            var gw = new WrapPanel { Margin = new Thickness(0, 3, 0, 5) }; var surowe = (p.Godz ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList(); if (surowe.Count == 0) surowe.Add("");
            var pola = new List<TextBox>();
            void Zbierz() => p.Godz = string.Join(",", pola.Select(x => Godzina(x.Text, out var g2) ? new DateTime(g2.Ticks).ToString("HH:mm") : x.Text.Trim()).Where(x => x.Length > 0));
            for (int i = 0; i < surowe.Count; i++)
            {
                int ii = i; var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 4) };
                var tb = Pole(surowe[i], 70); PoprawGodzine(tb); tb.TextChanged += (s, e) => Zbierz(); pola.Add(tb); h.Children.Add(GodzPole(tb));
                if (surowe.Count > 1) { var x = Przycisk("✕", () => { pola.RemoveAt(ii); Zbierz(); PrzypOdswiez(); }, false, T("Usuń tę godzinę")); x.Padding = new Thickness(8, 3, 8, 3); x.Margin = new Thickness(4, 0, 0, 0); h.Children.Add(x); }
                gw.Children.Add(h);
            }
            var plus = Przycisk(T("＋ kolejna godzina"), () => { Zbierz(); var gs = Godziny(p); var nowa = TimeSpan.FromHours(8); if (gs.Count > 0) { var luki = gs.Select((g, n) => (g, d: (n + 1 < gs.Count ? gs[n + 1] : gs[0] + TimeSpan.FromDays(1)) - g)).OrderByDescending(x => x.d).First(); nowa = TimeSpan.FromMinutes(Math.Round((luki.g + TimeSpan.FromTicks(luki.d.Ticks / 2)).TotalMinutes / 15) * 15 % 1440); } p.Godz = string.Join(",", new[] { p.Godz, new DateTime(nowa.Ticks).ToString("HH:mm") }.Where(x => !string.IsNullOrEmpty(x))); PrzypOdswiez(); }, false, T("Dodaje kolejną porę dnia w połowie najdłuższej przerwy (np. 8:00 → 20:00) – zmień ją na swoją")); plus.Padding = new Thickness(10, 4, 10, 4); gw.Children.Add(plus);
            ed.Children.Add(gw);
            ed.Children.Add(Txt(T("Kiedy"), 11.5, Dim));
            var dniW = new WrapPanel { Margin = new Thickness(0, 3, 0, 5) }; var nz = DniNazwy();
            var coDni = Pole(p.CoDni > 0 ? p.CoDni.ToString() : "14", 50);
            coDni.TextChanged += (s, e) => { if (int.TryParse(coDni.Text.Trim(), out var n) && n >= 1 && n <= 365 && p.CoDni > 0) p.CoDni = n; };
            if (p.CoDni == 0) for (int i = 0; i < 7; i++) { int ii = i; dniW.Children.Add(Chip(nz[i], p.Dni[i] == '1', () => { var a = p.Dni.ToCharArray(); a[ii] = a[ii] == '1' ? '0' : '1'; if (a.Contains('1')) p.Dni = new string(a); PrzypOdswiez(); })); }
            dniW.Children.Add(Chip(p.CoDni > 0 ? T("co N dni ✓") : T("co N dni"), p.CoDni > 0, () => { p.CoDni = p.CoDni > 0 ? 0 : 14; p.Start ??= DateTime.Today.ToString("yyyy-MM-dd"); PrzypOdswiez(); }));
            if (p.CoDni > 0) { var h = new StackPanel { Orientation = Orientation.Horizontal }; h.Children.Add(Txt(T("co "), 13, Fg)); h.Children.Add(coDni); h.Children.Add(Txt(T(" dni, od dziś"), 13, Fg)); dniW.Children.Add(h); }
            ed.Children.Add(dniW);
            ed.Children.Add(Txt(T("Powtarzaj, dopóki nie potwierdzę, co"), 11.5, Dim)); var pw = new Border { Margin = new Thickness(0, 3, 0, 6), HorizontalAlignment = HorizontalAlignment.Left };
            int[] op = { 5, 10, 15, 30 }; pw.Child = Wybor(op.Select(x => x + " min").ToArray(), Array.IndexOf(op, p.Powtorz), i => { p.Powtorz = op[i]; PrzypOdswiez(); }); ed.Children.Add(pw);
            var blad = Txt("", 12.5, Hi); blad.VerticalAlignment = VerticalAlignment.Center; blad.Margin = new Thickness(8, 0, 0, 0);   // błąd obok przycisków – okno nie rośnie w dół
            var pr = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            pr.Children.Add(Przycisk(T("Zapisz"), () =>
            {
                Zbierz(); if (pola.Any(x => !Godzina(x.Text, out _)) || Godziny(p).Count == 0) { blad.Text = T("Wpisz godzinę, np. 22 albo 22:30"); return; }
                if (string.IsNullOrWhiteSpace(nazwa.Text)) { blad.Text = T("Wpisz nazwę"); return; }
                if (p.CoDni > 0) { if (!int.TryParse(coDni.Text.Trim(), out var n) || n < 1 || n > 365) { blad.Text = T("Wpisz liczbę dni, np. 14"); return; } if (n != p.CoDni) p.Start = DateTime.Today.ToString("yyyy-MM-dd"); p.CoDni = n; p.Start ??= DateTime.Today.ToString("yyyy-MM-dd"); }
                p.Godz = GodzTekst(p).Replace(" ", ""); p.Nazwa = DomyslnaPL(nazwa.Text) ?? nazwa.Text.Trim(); p.Dawka = dawka.Text.Trim(); p.Odlozone = null;
                var stare = Godziny(new Przyp { Godz = przypGodzStare });
                foreach (var occ in DawkiDzis(p)) if (occ <= DateTime.Now && !stare.Contains(occ.TimeOfDay)) Zrob(p, occ, "u");   // nowo dodana godzina, która dziś już minęła – od jutra (bez fałszywego „nie potwierdzone”); czekające dawki zostają
                if (!Przypomnienia().Contains(p)) Przypomnienia().Add(p);
                ZapiszPrzyp(); przypWyb = null; PrzypOdswiez(); Rysuj();
            }, true));
            if (!nowe) pr.Children.Add(Przycisk(T("🗑 Usuń"), () => { if (MessageBox.Show(przypWin, T("Usunąć przypomnienie: ") + GodzTekst(p) + " " + NazwaP(p) + "?", "Velivo Glucose Monitor", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return; Przypomnienia().Remove(p); Lustro.Usun("p:" + p.Id); foreach (var kk in przypOkna.Keys.Where(x => x.StartsWith(p.Id + "|")).ToList()) przypOkna[kk].Close(); ZapiszPrzyp(); przypWyb = null; PrzypOdswiez(); Rysuj(); }));
            pr.Children.Add(Przycisk(T("Anuluj"), () => { przypWyb = null; przyp = null; PrzypOdswiez(); }));
            pr.Children.Add(blad); ed.Children.Add(pr);
        }

        // 📡 sensor: dzień pracy i czas do końca (data uruchomienia z LibreLinkUp, długość pracy 14 albo 15 dni – ustawia użytkownik); powiadomienie dobę i godzinę przed końcem
        DateTime? SensorStart => DateTime.TryParse(Dane.Get("sensor-start"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;
        static int SensorDniPracy => Dane.Get("sensor-dni") == "15" ? 15 : 14;
        // 📡 stan dla widżetu i ikony przy zegarze, gdy nie ma świeżego odczytu: "rozgrzewa" (nowy sensor, pierwsza godzina, bez Twojego wpisu awarii), inaczej "awaria" – awaria sensora lub brak połączenia; null – zwykły odczyt
        string SensorBezOdczytu => !Stary ? null : SensorAwaria == null && SensorStart is DateTime s0 && DateTime.Now - s0 < TimeSpan.FromMinutes(60) && DateTime.Now >= s0 ? "rozgrzewa" : "awaria";
        // ⚠ awaria sensora (Twój wpis, np. odkleił się): od niej do założenia nowego odliczanie końca pracy i jego powiadomienia stoją
        DateTime? SensorAwaria
        {
            get
            {
                var a = Wpisy.Wszystkie.Where(x => x.Rodzaj == "sensor").OrderBy(x => x.Ts).LastOrDefault();
                return a != null && a.Nazwa == "awaria" && (SensorStart is not DateTime st || a.Ts > st) ? a.Ts : (DateTime?)null;
            }
        }
        void SensorPokaz()
        {
            if (sensorTxt == null) return;
            if (SensorStart is not DateTime st) { sensorTxt.Text = T("Dane sensora pojawią się po pierwszym odczycie"); if (sensorPasek?.Parent is Border tb0) tb0.Visibility = Visibility.Collapsed; return; }
            if (SensorAwaria is DateTime aw) { sensorTxt.Text = T("⚠ Awaria sensora od ") + aw.ToString("dd.MM HH:mm") + T(" – czekam na nowy sensor"); sensorTxt.Foreground = Bad; if (sensorPasek?.Parent is Border tb1) tb1.Visibility = Visibility.Collapsed; return; }
            var koniec = SensorKoniec(st, SensorDniPracy); var zost = koniec - DateTime.Now; int dzien = SensorDzien(st, SensorDniPracy, DateTime.Now);
            sensorTxt.Text = zost <= TimeSpan.Zero ? T("Sensor zakończył pracę ") + koniec.ToString("dd.MM HH:mm") + T(" – załóż nowy")
                : T("Dzień ") + dzien + T(" z ") + SensorDniPracy + T(" · do ") + koniec.ToString("dd.MM HH:mm") + " (" + (zost.TotalDays >= 1 ? (int)zost.TotalDays + T(" dni ") + zost.Hours + " h" : zost.Hours + " h " + zost.Minutes + " min") + ")";
            var k = zost <= TimeSpan.FromHours(2) ? Bad : zost <= TimeSpan.FromDays(1) ? Hi : Ok; sensorTxt.Foreground = k == Ok ? Dim : k;
            if (sensorPasek?.Parent is Border tor) { tor.Visibility = Visibility.Visible; sensorPasek.Background = k; sensorPasek.Width = Math.Max(0, tor.ActualWidth > 0 ? tor.ActualWidth : 290) * Math.Max(0, Math.Min(1, (DateTime.Now - st).TotalDays / SensorDniPracy)); if (tor.ActualWidth == 0) tor.Loaded += (s, e) => SensorPokaz(); }
        }
        DateTime sensorOdsw;
        // 📡 koniec pracy sensora: okienko 2 dni wcześniej, dzień wcześniej, w dniu końca i po końcu – każde wraca co godzinę, dopóki użytkownik nie kliknie „Wiem, OK”
        Window sensorOkno; DateTime sensorZamkniete;
        // 📡 nowy sensor z LibreLinkUp: znacznik na wykresie w chwili uruchomienia, z numerem seryjnym; jeden na sensor (to samo id na moich komputerach),
        //    usunięty przez Ciebie nie wraca
        void SensorWpis(string sn, DateTime start)
        {
            var id = "sensor-" + sn;
            if (start < DateTime.Now.AddDays(-Dane.DniHistorii) || Lustro.CzyUsuniety("w:" + id) || Wpisy.Wszystkie.Any(x => x.Id == id)) return;
            Wpisy.Dodaj(new Wpis { Id = id, Ts = start, Rodzaj = "sensor", Nazwa = "start", Notatka = T("nr ") + sn }); Pokazuj(); if (hist != null) HistPokaz();
        }
        // potwierdzony etap końca sensora („Wiem, OK”) - okienko nie wraca, krążek na widżecie gaśnie; następny etap znowu
        string SensorWiemId(DateTime st, int etap) => st.ToString("s") + "|" + SensorDniPracy + "|" + etap;
        void SensorAlarm()
        {
            if (DateTime.Now - sensorOdsw < TimeSpan.FromMinutes(1)) return; sensorOdsw = DateTime.Now; SensorPokaz(); WidzetPokaz(); NajblizszePokaz();
            if (SensorStart is not DateTime st || SensorAwaria != null) return;   // po awarii – bez powiadomień o końcu pracy
            int etap = SensorEtap(st, SensorDniPracy, DateTime.Now); string id = SensorWiemId(st, etap);
            if (etap == 0 || Dane.Get("sensor-wiem") == id || sensorOkno != null || DateTime.Now - sensorZamkniete < TimeSpan.FromHours(1)) return;
            var koniec = SensorKoniec(st, SensorDniPracy); var zost = koniec - DateTime.Now;
            string tekst = etap == 4 ? T("Sensor zakończył pracę ") + koniec.ToString("dd.MM HH:mm") + T(" – załóż nowy, odczyty nie przychodzą")
                : etap == 3 ? T("Sensor kończy pracę dziś o ") + koniec.ToString("HH:mm") + T(" – załóż nowy")
                : (etap == 2 ? T("Sensor kończy pracę jutro o ") : T("Sensor kończy pracę za 2 dni – ")) + koniec.ToString(etap == 2 ? "HH:mm" : "dd.MM HH:mm") + T(" – przygotuj nowy");
            if (Dane.Get("alarm-dzwiek") != "0") System.Media.SystemSounds.Asterisk.Play();
            var wa = SystemParameters.WorkArea;
            var w = new Window { Title = T("Sensor") + " – Velivo Glucose Monitor", Width = 420, SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.ToolWindow, ResizeMode = ResizeMode.NoResize, Topmost = true, Background = Velivo.VelivoTlo.Tlo(), Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), ShowInTaskbar = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = wa.Right - 440, Top = wa.Bottom - 400 };
            var sp = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };
            var g = new StackPanel { Orientation = Orientation.Horizontal }; var ik = Txt("📡", 28); ik.Margin = new Thickness(0, 0, 12, 0); g.Children.Add(ik);
            var op = new StackPanel(); op.Children.Add(Txt(tekst, 15, etap >= 3 ? Bad : Hi, true)); ((TextBlock)op.Children[0]).TextWrapping = TextWrapping.Wrap; ((TextBlock)op.Children[0]).MaxWidth = 330;
            if (etap < 4) op.Children.Add(Txt(T("Zostało: ") + (zost.TotalDays >= 1 ? (int)zost.TotalDays + T(" dni ") + zost.Hours + " h" : zost.Hours + " h " + zost.Minutes + " min"), 12.5, Dim));
            g.Children.Add(op); sp.Children.Add(g);
            var pr = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            pr.Children.Add(Przycisk(T("✓ Wiem, OK"), () => { Dane.Put("sensor-wiem", id); w.Close(); WidzetPokaz(); }, false, T("Ten komunikat nie wróci – następny przy kolejnym etapie (dzień wcześniej, w dniu końca)"), Zielony, ZielonyH));
            sp.Children.Add(pr); w.Content = sp;
            w.Closed += (s, e) => { sensorOkno = null; if (Dane.Get("sensor-wiem") != id) sensorZamkniete = DateTime.Now; };   // zamknięte krzyżykiem = wróci za godzinę
            sensorOkno = w; w.Show();
        }
    }
}
