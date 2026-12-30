using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // długa lista w kuli: istnieją tylko wiersze, które widać, więc kilkaset programów otwiera się tak samo szybko jak dziesięć
    sealed class Spis : ScrollViewer
    {
        static readonly DependencyProperty Miejsce = DependencyProperty.Register("Miejsce", typeof(double), typeof(Spis), new PropertyMetadata(0.0, (d, e) => ((Spis)d).ScrollToVerticalOffset((double)e.NewValue)));
        readonly Canvas c = new Canvas(); readonly int ile; readonly double rh, wys; readonly Func<int, FrameworkElement> zrob; readonly Dictionary<int, FrameworkElement> sa = new Dictionary<int, FrameworkElement>(); readonly double krok; double cel;
        internal event Action<int, int> Widac;   // pierwszy i ostatni widoczny wiersz
        internal Spis(int ile, double rh, double w, double h, double od, Func<int, FrameworkElement> zrob, double krok = 3)
        {
            this.krok = krok; this.ile = ile; this.rh = rh; this.zrob = zrob; wys = h; Width = c.Width = w; Height = h; c.Height = ile * rh; Content = c; VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; FocusVisualStyle = null; Focusable = false; HorizontalAlignment = HorizontalAlignment.Center;
            if (ile * rh > h) { var m = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var (p, a) in krok < 3 ? new[] { (0.0, 0), (0.008, 255), (0.985, 255), (1.0, 0) } : new[] { (0.0, 0), (0.035, 255), (0.93, 255), (1.0, 0) }) m.GradientStops.Add(new GradientStop(Color.FromArgb((byte)a, 0, 0, 0), p)); m.Freeze(); OpacityMask = m; }
            cel = Ogranicz(od); Rysuj(cel); if (cel > 0) Loaded += (s, e) => ScrollToVerticalOffset(cel); ScrollChanged += (s, e) => { if (e.VerticalChange != 0) Rysuj(VerticalOffset); };
        }
        double Ogranicz(double y) => Math.Max(0, Math.Min(ile * rh - wys, y));
        internal double Teraz => cel;
        void Rysuj(double y)
        {
            int a = Math.Max(0, (int)(y / rh) - 1), b = Math.Min(ile - 1, (int)((y + wys) / rh) + 1); foreach (var i in sa.Keys.Where(i => i < a || i > b).ToList()) { c.Children.Remove(sa[i]); sa.Remove(i); }
            for (int i = a; i <= b; i++) if (!sa.ContainsKey(i)) { var e = zrob(i); e.Width = c.Width; e.Height = rh - 3; Canvas.SetTop(e, i * rh); c.Children.Add(e); sa[i] = e; }
            Widac?.Invoke(Math.Min(ile - 1, (int)Math.Round(y / rh)), Math.Min(ile - 1, (int)((y + wys * 0.93) / rh)));
        }
        internal void Zglos() => Rysuj(cel);
        // to, co widać, od nowa (program ruszył albo się zamknął)
        internal void Odnow() { sa.Clear(); c.Children.Clear(); Rysuj(VerticalOffset); }
        internal void DoWiersza(int i) => Do(i * rh); internal void DoMiejsca(double y) { cel = Ogranicz(y); BeginAnimation(Miejsce, null); ScrollToVerticalOffset(cel); }   // suwak: od razu, bez dojeżdżania
        internal void Przesun(double wierszy) => Do(cel + wierszy * rh);
        // wiersz wybrany kontrolerem w całości na widoku, z jednym zapasowym
        internal void Odslon(FrameworkElement e) { double y = Canvas.GetTop(e); if (y < cel + rh) Do(y - rh); else if (y + 2 * rh > cel + wys * 0.95) Do(y + 2 * rh - wys * 0.95); }
        void Do(double y) { y = Ogranicz(y); if (Math.Abs(y - cel) < 0.5) return; cel = y; BeginAnimation(Miejsce, new DoubleAnimation(VerticalOffset, y, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); }
        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) { e.Handled = true; Przesun(e.Delta < 0 ? krok : -krok); }
        // strzałki i Tab z klawiatury przewijają listę same (BringIntoView) - pamiętamy, dokąd doszła
        protected override void OnPreviewKeyDown(KeyEventArgs e) { base.OnPreviewKeyDown(e); if (e.Key == Key.Tab || e.Key == Key.Up || e.Key == Key.Down) { BeginAnimation(Miejsce, null); cel = VerticalOffset; } }
    }

    // 🔤 wszystkie programy naraz: lista od A do Z w dużej kuli, litery krążą dookoła, z boku najczęściej używane i nowe. Ta sama lista służy do wybierania, gdy coś dodajemy
    sealed partial class Okno
    {
        Spis spis; Point srodekTarczy;
        bool Alfabet => w.T == Typ.Dodaj || w.T == Typ.Miejsce && w.Id == "programy" && w.Lit == null && !WKaflach && (JakTu() == Orbity || !MiejsceNaUklad);
        internal void Programy() { if (w.T != Typ.Miejsce || w.Id != "programy") OtworzMiejsce("programy"); }

        // litera, pod którą się szuka: Łódź pod Ł leży zaraz za L, więc jedna kula na obie; cyfry i znaki pod #
        internal static string Litera(string n)
        {
            foreach (var z in n) if (char.IsLetterOrDigit(z)) { if (char.IsDigit(z)) return "#"; var c = char.ToUpper(z, CultureInfo.CurrentCulture); if (c == 'Ł') return "L"; var d = c.ToString().Normalize(System.Text.NormalizationForm.FormD); return d.Substring(0, char.IsSurrogate(d[0]) && d.Length > 1 ? 2 : 1); }
            return "#";
        }
        internal static List<(string litera, T x)> Alfabetycznie<T>(IEnumerable<T> l, Func<T, string> nazwa) => l.Select(x => (litera: Litera(nazwa(x)), x)).OrderBy(x => x.litera == "#" ? 0 : 1).ThenBy(x => x.litera, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => nazwa(x.x), StringComparer.CurrentCultureIgnoreCase).ToList();
        internal static string Kiedy(Rzecz r, DateTime teraz) { if (r.Ile <= 0 || r.Ostatnio.Year < 2000) return ""; int d = (teraz.Date - r.Ostatnio.Date).Days; return d < 0 ? "" : (teraz - r.Ostatnio).TotalMinutes < 10 ? Tr("przed chwilą") : d == 0 ? Tr("dzisiaj") : d == 1 ? Tr("wczoraj") : ""; }

        void RysujProgramy(double W, double H, Point? skad, bool rozwin)
        {
            var l = Alfabetycznie(Punkty().Where(x => x.R != null), x => Krotka(x.R.Nazwa)); var litery = l.Select(x => x.litera).Distinct().ToList(); bool wybor = w.T == Typ.Dodaj; double skala = new[] { 0.9, 1, 1.12 }[Math.Max(0, Math.Min(2, U.Wielkosc))];
            // miejsce: kula z listą i liter obwód, z prawej dwie kolumny kół, gdy się mieszczą
            double calosc = Math.Min(H, W) - 10, lit = Math.Max(26, Math.Min(46, calosc * 0.062)); if (litery.Count > 0) lit = Math.Min(lit, Math.PI * (calosc - lit) / (litery.Count * 1.1)); double D = calosc - 2 * lit - 16, promien = calosc / 2 - lit / 2; double pk = Math.Min(150, (H - 120) / 3.3); bool bok = l.Count > 8 && W >= calosc + 2 * pk + 100;
            double bokW = bok ? 2 * pk + 84 : 0; var c = new Point((W - bokW) / 2, H / 2); srodekTarczy = c; Tlo(promien, promien, c, D); srSrodka = D;

            var g = new Grid(); tarczaSrodka.Child = g; var gora = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, D * 0.052, 0, 0) }; var ty = Kolo.T(w.Tytul, Math.Max(16, D * 0.036)); gora.Children.Add(new Przewijany(ty, D * 0.44));
            gora.Children.Add(Kolo.T(czyta && l.Count == 0 ? Tr("Czytam…") : l.Count == 0 ? Tr("Tu jeszcze nic nie ma") : wybor ? Tr("Kliknij program, żeby go dodać") : l.Count + Tr(" na tym komputerze"), Math.Max(12.5, D * 0.021), FontWeights.Normal, Kolo.Szary)); g.Children.Add(gora);
            var dol = new List<Czynnosc>(); void P(string t, Action a, bool m) => dol.Add(new Czynnosc { T = t, A = a, Mieta = m });
            if (wybor) { P(Tr("Z dysku"), () => ZDysku(w.Id), false); if (PlanetaNaFolder(w.Id)) P(Tr("Folder ze skrótami"), () => WskazFolderSkrotow(w.Id), false); P(Tr("Gotowe"), Wstecz, true); } else { P(Tr("Zestawy"), OtworzZestawy, false); P(Tr("Zarządca programów"), OtworzProgramy, false); if (MiejsceNaUklad && l.Count > 2) P(Tr("Układ"), ZmienUklad, false); if (droga.Count > 1) P(Tr("Wstecz"), Wstecz, false); P(Tr("Początek"), DoSrodka, true); }
            double pd = Math.Max(13, Math.Min(16, D * 0.023)); var lu = Luki(pole, c, D * 0.445, GrubLuku(pd), pd, dol, (D * 0.36, D * 0.33)); if (lu == null) { var sd = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, D * 0.05) }; lu = Prosto(sd, D, pd, dol); g.Children.Add(sd); } poczatek = lu[lu.Count - 1];

            double rh = Math.Max(42, Math.Min(58, D * 0.074)) * skala; var teraz = DateTime.Now; var kule = new List<Kolo>();
            spis = new Spis(l.Count, rh, D * 0.72, D * 0.66, w.Obrot, i => Wiersz(l[i].x, i == 0 || l[i - 1].litera != l[i].litera ? l[i].litera : "", rh, teraz, wybor)) { VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(spis); var ten = w; var s = spis;
            for (int i = 0; i < litery.Count; i++)
            {
                double a = 2 * Math.PI * i / litery.Count - Math.PI / 2; var z = litery[i]; int wiersz = l.FindIndex(x => x.litera == z); var k = new Kolo(lit, Kolo.TloMiejsce, Kolo.Linia) { Klucz = "l:" + z }; k.Sam(z, lit * 0.42); System.Windows.Automation.AutomationProperties.SetName(k, z); k.Click += (q, e) => { Dzwiek.Graj("wiecej", wiersz % 8); s.DoWiersza(wiersz); }; k.Postaw(pole, new Point(c.X + promien * Math.Cos(a), c.Y + promien * Math.Sin(a))); kule.Add(k);
            }
            if (l.Count > 0) { s.Widac += (a, b) => { ten.Obrot = (int)s.Teraz; var tu = new HashSet<string>(); for (int i = a; i <= b; i++) tu.Add("l:" + l[i].litera); foreach (var k in kule) { bool m = tu.Contains(k.Klucz); k.BorderBrush = m ? Kolo.Mieta : Kolo.Linia; k.Tag = m ? 3.0 : 1.0; } }; s.Zglos(); }

            if (bok)
            {
                double x0 = c.X + calosc / 2 + 60, y = H / 2 - (3 * pk + 104) / 2; void Dzial(string t, List<Punkt> co)
                {
                    if (co.Count == 0) return; var n = Kolo.T(t, 18); n.TextWrapping = TextWrapping.NoWrap; Canvas.SetLeft(n, x0); Canvas.SetTop(n, y); pole.Children.Add(n); y += 34;
                    for (int i = 0; i < co.Count; i++) { var x = co[i]; double d = pk - 10; var k = new Kolo(d, Kolo.TloProgram, Kolo.Linia) { Klucz = "b:" + t + x.R.Id, R = x.R }; k.Tresc(x.R.Ikona, Krotka(x.R.Nazwa), d * 0.42, Math.Max(12.5, d * 0.105), d * 0.8); k.Postaw(pole, new Point(x0 + pk / 2 + i % 2 * (pk + 14), y + pk / 2 + i / 2 * pk)); Podlacz(k, () => x.A(k.Srodek)); Obwod(k); ChceIkone(x.R); kule.Add(k); }
                    y += (co.Count + 1) / 2 * pk + 18;
                }
                Dzial(Tr("Najczęściej używane"), l.Select(x => x.x).Where(x => x.R.Ile > 0).OrderByDescending(x => x.R.Ile).ThenByDescending(x => x.R.Ostatnio).Take(4).ToList());
                Dzial(Tr("Nowe na komputerze"), l.Select(x => x.x).Where(x => (teraz - x.R.Dodano).TotalDays < 30).OrderByDescending(x => x.R.Dodano).Take(2).ToList());
            }
            foreach (var k in kule) { bool bylo = gdzie.ContainsKey(k.Klucz); gdzie[k.Klucz] = k.Srodek; if (rozwin && !bylo) k.Wplyn(skad ?? c, false, 0); }
        }
        FrameworkElement Wiersz(Punkt x, string litera, double rh, DateTime teraz, bool wybor)
        {
            var r = x.R; double pismo = Math.Max(14, Math.Min(18, rh * 0.33)), io = rh * 0.62; var g = new Grid(); foreach (var sz in new[] { new GridLength(rh * 0.5), new GridLength(io + 12), new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = sz });
            void D(FrameworkElement e, int k) { e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, k); g.Children.Add(e); }
            if (litera != "") D(Kolo.T(litera, pismo, null, Kolo.Mieta), 0); var ob = new Kolo(io, Kolo.Pusty, Kolo.Pusty) { IsHitTestVisible = false, Focusable = false, HorizontalAlignment = HorizontalAlignment.Left, WSieci = r.Siec }; ob.Sama(r.Ikona, Krotka(r.Nazwa), io); if (r.Ikona == null) DajIkone(r, i => ob.Obraz(i)); D(ob, 1);
            var n = Kolo.T(Krotka(r.Nazwa).Split('\n')[0], pismo); n.HorizontalAlignment = HorizontalAlignment.Left; D(new Przewijany(n), 2);
            bool otwarty = Dziala(r); var kiedy = otwarty ? Tr("działa") : Kiedy(r, teraz); if (kiedy != "") { var t = Kolo.T(kiedy, pismo * 0.82, FontWeights.Normal, otwarty ? Kolo.Mieta : Kolo.Szary); t.Margin = new Thickness(10, 0, 4, 0); D(t, 3); }
            var b = Przycisk("", pismo, () => { }, false); b.Content = g; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Background = b.BorderBrush = Brushes.Transparent; b.Padding = new Thickness(8, 0, 8, 0); System.Windows.Automation.AutomationProperties.SetName(b, r.Nazwa.Split('\n')[0]);
            // wiersz zachowuje się jak koło: klik, „Układaj” i menu prawego przycisku te same co wszędzie
            Kolo Kolem() => new Kolo(10, Kolo.Pusty, Kolo.Pusty) { R = r, Srodek = b.TranslatePoint(new Point(b.ActualWidth / 2, b.ActualHeight / 2), pole) };
            b.Click += (s, e) => { if (uklada) KlikUkladania(Kolem()); else x.A(Kolem().Srodek); }; b.MouseRightButtonUp += (s, e) => { e.Handled = true; Menu(Kolem(), e.GetPosition(Ekran)); }; b.Tag = (Func<Kolo>)Kolem;
            if (wybor || r.Id.StartsWith("sys:", StringComparison.Ordinal)) return b; bool jest = U.WSkrotach(r); var op = Tr(jest ? "Na księżyc" : "Dodaj do ulubionych"); var gw = new Kolo(Math.Min(34, rh * 0.68), Kolo.Pusty, Kolo.Pusty) { Opacity = jest ? 1 : 0, ToolTip = Listwa.Dymek(op), Focusable = false }; gw.Sama(PanelWindows.Obraz(PanelWindows.Gwiazda, jest ? Ziel : Zol), op, gw.D * 0.62); gw.Click += (s, e) => { e.Handled = true; DoSkrotow(r); }; D(gw, 4);
            if (!jest) { b.MouseEnter += (s, e) => gw.Opacity = 1; b.MouseLeave += (s, e) => gw.Opacity = 0; } return b;
        }
    }
}
