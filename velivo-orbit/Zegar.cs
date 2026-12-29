using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🕰 po kliknięciu zegara (w środku i na listwie): kalendarz z przypomnieniami, alarmy, minutnik, stoper. Makieta właściciela z 2026-12-23
    sealed partial class Okno
    {
        const int ZKalendarz = 0, ZAlarmy = 1, ZMinutnik = 2, ZStoper = 3; static readonly (string rys, string nazwa)[] _zegary = { ("p-kalendarz", "Kalendarz"), ("o-zegar", "Alarmy"), ("z-minutnik", "Minutnik"), ("z-stoper", "Stoper") };
        int zegarKtory; DateTime zMiesiac, zDzien; bool windowsNie; readonly DispatcherTimer zegarZywy = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }, budzikZ = new DispatcherTimer(); Action zegarOdswiez; DateTime budzikOd = DateTime.Now;
        readonly Stopwatch stoper = new Stopwatch(); readonly List<TimeSpan> okrazenia = new List<TimeSpan>(); int minutnikIle = 10 * 60; double minutnikZostalo;   // zostało: zatrzymany w połowie
        static CultureInfo Ku => CultureInfo.GetCultureInfo(Tr("pl-PL")); static string Duza(string s) => s == "" ? s : char.ToUpper(s[0]) + s.Substring(1);

        // cztery kółka na dole obwódki kuli, na każdej kuli (makieta A, właściciel 2026-12-29: „na każdej kuli”). Gdy zasłoniłyby planetę, zostaje jedno z kalendarzem, a gdy i ono się nie mieści, żadne
        internal const string NaObwodce = "obw:"; void KolkaCzasu(Point c, double d, Tarcza t, double rPlanety, Func<string, double, Brush, Kolo> dodaj)
        {
            double s = Math.Max(32, Math.Min(46, d * 0.074)), r = d / 2 + 7 * Math.Max(0.72, Math.Min(1.25, d / 612)), krok = (s + 7) / r; Point P(double i) => new Point(c.X + r * Math.Sin(i * krok), c.Y + r * Math.Cos(i * krok));
            bool Miesci(Point p) => p.Y + s / 2 <= pole.ActualHeight - 3 && (t.Punkty == null || t.Punkty.All(q => (q - p).Length >= rPlanety + s / 2 + 3)); int ile = Enumerable.Range(0, 4).All(i => Miesci(P(i - 1.5))) ? 4 : Miesci(P(0)) ? 1 : 0;
            for (int i = 0; i < ile; i++)
            {
                int nr = i; var n = ile == 1 ? Tr("Kalendarz, alarmy, minutnik i stoper") : Tr(_zegary[i].nazwa); var k = dodaj(NaObwodce + i, s, Kolo.TloProgram); k.Sama(Kolo.Rysunek(_zegary[i].rys), n, s * 0.62); k.ToolTip = Listwa.Elipsa(n); ToolTipService.SetInitialShowDelay(k, 250); Panel.SetZIndex(k, 4); k.Postaw(pole, P(ile == 1 ? 0 : i - 1.5)); k.Click += (q, e) => { if (nr == ZKalendarz) Kalendarz(DateTime.Today); else Zegar(nr); };
            }
        }
        internal void Kalendarz(DateTime m) { Zrobil(Rada.Zegar); zMiesiac = new DateTime(m.Year, m.Month, 1); zDzien = m.Date; Zegar(ZKalendarz); PierwszyRaz("czas", true); }
        void Zegar(int ktory, bool dzwiek = true) => Tarczka(ktory, dzwiek, ktory == ZAlarmy ? EkranAlarmow : ktory == ZMinutnik ? EkranMinutnika : ktory == ZStoper ? EkranStopera : (Action<StackPanel, double>)EkranKalendarza);
        // duża kula z treścią i cztery kule dookoła; na wąskim oknie cztery stoją w rzędzie pod spodem
        void Tarczka(int ktory, bool dzwiek, Action<StackPanel, double> tresc)
        {
            if (dzwiek) Dzwiek.Graj("menu"); Nakladka(); zegarKtory = ktory; zegarOdswiez = null; zegarZywy.Stop(); double W = Ekran.ActualWidth, H = Ekran.ActualHeight, s = Math.Min(620, Math.Min(W, H) * 0.88); bool boki = W >= s + 2 * 130; double d = boki ? Math.Min(150, Math.Min((W - s) / 2 - 24, H * 0.24)) : Math.Min(92, W / 4.6); if (!boki) s = Math.Min(W * 0.96, H - d - 34); var c = boki ? Srodek() : new Point(W / 2, s / 2 + 8);
            var dy = Dysk(c, s, "", 12); var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dy.Child = sp;
            for (int i = 0; i < 4; i++) { int nr = i; var k = new Kolo(d, Kolo.TloMenu, i == ktory ? Kolo.Mieta : Kolo.Linia, i == ktory ? 3.5 : 1) { Klucz = "z:" + i }; k.Tresc(Kolo.Rysunek(_zegary[i].rys), Tr(_zegary[i].nazwa), d * 0.52, Math.Max(11.5, d * 0.115), d * 0.84); k.Click += (q, e) => { if (nr == ZKalendarz) Kalendarz(DateTime.Today); else Zegar(nr); }; double g = Math.Min(28, (W - s) / 8); k.Postaw(nakladka, boki ? new Point(i < 2 ? c.X - s / 2 - g - d / 2 : c.X + s / 2 + g + d / 2, c.Y + (i % 2 == 0 ? -1 : 1) * s * 0.21) : new Point(W / 2 + (i - 1.5) * (d + 6), H - d / 2 - 8)); }
            tresc(sp, s); var pierwszy = Potomne<Button>(sp).FirstOrDefault(b => b.Tag as string == "glowny"); pierwszy?.Focus(); if (zegarOdswiez != null) { zegarOdswiez(); zegarZywy.Start(); }
        }
        static IEnumerable<T> Potomne<T>(DependencyObject o) where T : DependencyObject { foreach (var x in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) { if (x is T t) yield return t; foreach (var y in Potomne<T>(x)) yield return y; } }
        StackPanel Rzad(StackPanel sp, double g) { var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, g, 0, 0) }; sp.Children.Add(r); return r; }
        Button Guz(StackPanel r, double s, string t, Action a, bool mi = false) { var b = Przycisk(t, Math.Max(12.5, s * 0.026), a, mi); b.Margin = new Thickness(3, 0, 3, 0); if (s < 480) b.Padding = new Thickness(11, 3, 11, 4); if (mi) b.Tag = "glowny"; r.Children.Add(b); return b; }
        TextBlock Tyt(StackPanel sp, double s, string t) { var x = Kolo.T(t, s * 0.05); sp.Children.Add(x); return x; }

        // ---------- kalendarz ----------
        static List<Budzik> Dnia(DateTime d) => Budziki.Lista.Where(b => b.Rodzaj == "przypomnienie" && b.Chwila.Date == d).OrderBy(b => b.Chwila).ToList();
        void EkranKalendarza(StackPanel sp, double s)
        {
            var ku = Ku; double d = s * 0.078; int od = ((int)zMiesiac.DayOfWeek + 6) % 7, dni = DateTime.DaysInMonth(zMiesiac.Year, zMiesiac.Month); Tyt(sp, s, Duza(ku.DateTimeFormat.GetMonthName(zMiesiac.Month)) + " " + zMiesiac.Year); var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, s * 0.008, 0, 0) }; sp.Children.Add(g);
            for (int i = 0; i < 7; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(d * 1.08) }); var n = Kolo.T(ku.DateTimeFormat.GetShortestDayName((DayOfWeek)((i + 1) % 7)), Math.Max(11, s * 0.025), FontWeights.Normal, Kolo.Szary); Grid.SetColumn(n, i); g.Children.Add(n); } int ty = (od + dni + 6) / 7; for (int i = 0; i <= ty; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 0 ? GridLength.Auto : new GridLength(ty > 5 ? d * 0.88 : d) });
            for (int i = 1; i <= dni; i++)
            {
                var dz = zMiesiac.AddDays(i - 1); bool dzis = dz == DateTime.Today, wyb = dz == zDzien, ma = Dnia(dz).Count > 0; double k = Math.Min(d, ty > 5 ? d * 0.88 : d) * 0.94; var t = Kolo.T(i.ToString(), s * 0.031, dzis || ma ? FontWeights.Bold : FontWeights.Normal, dzis ? Kolo.Ciemny : null); t.VerticalAlignment = VerticalAlignment.Center; var gr = new Grid(); gr.Children.Add(t); if (ma) gr.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = dzis ? Kolo.Ciemny : Zolty, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, k * 0.08) });
                var b = Przycisk("", 12, () => { zDzien = dz; Zegar(ZKalendarz, false); }, false); b.Content = gr; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch; b.Padding = new Thickness(0); b.Width = b.Height = k; b.Background = dzis ? Kolo.Mieta : Brushes.Transparent; b.BorderBrush = wyb && !dzis ? Zolty : Brushes.Transparent; System.Windows.Automation.AutomationProperties.SetName(b, dz.ToString("d MMMM", ku)); Grid.SetColumn(b, (od + i - 1) % 7); Grid.SetRow(b, (od + i - 1) / 7 + 1); g.Children.Add(b);
            }
            var l = Dnia(zDzien); for (int i = 0; i < Math.Min(2, l.Count); i++) { var x = l[i]; bool reszta = i == 1 && l.Count > 2; var b = Guz(Rzad(sp, 1), s, (i == 0 ? zDzien.ToString("d MMMM", ku) + ": " : "") + x.Nazwa + ", " + x.Chwila.ToString("HH:mm") + (reszta ? "  +" + (l.Count - 2) : ""), () => { if (reszta) Krag(Srodek(), zDzien.ToString("d MMMM", ku), l.Select(y => (y.Chwila.ToString("HH:mm") + " " + y.Nazwa, (Action)(() => EdytujPrzypomnienie(y)))).ToList(), true, l.Select(y => "p-kalendarz").ToArray()); else EdytujPrzypomnienie(x); }); b.Background = b.BorderBrush = Brushes.Transparent; b.Padding = new Thickness(8, 1, 8, 2); b.MaxWidth = s * 0.7; Napis(b).Foreground = Zolty; }
            Guz(Rzad(sp, 4), s, Tr("Dodaj przypomnienie"), () => EdytujPrzypomnienie(null), true); var r = Rzad(sp, 6); Guz(r, s, Tr("Wcześniej"), () => { zMiesiac = zMiesiac.AddMonths(-1); zDzien = zMiesiac; Zegar(ZKalendarz, false); }); Guz(r, s, Tr("Wróć"), ZamknijNakladke); Guz(r, s, Tr("Później"), () => { zMiesiac = zMiesiac.AddMonths(1); zDzien = zMiesiac; Zegar(ZKalendarz, false); });
        }
        static Brush Zolty => PanelWindows.Barwa(Zol);
        static readonly int[] _wczesniej = { 0, 10, 60, 24 * 60 };
        internal static string IleWczesniej(int m) => Tr(m == 0 ? "o tej godzinie" : m == 10 ? "10 minut wcześniej" : m == 60 ? "godzinę wcześniej" : "dzień wcześniej");
        void EdytujPrzypomnienie(Budzik b)
        {
            var dz = b?.Chwila.Date ?? zDzien; int g = b?.Chwila.Hour ?? (dz == DateTime.Today ? Math.Min(23, DateTime.Now.Hour + 1) : 12), m = b?.Chwila.Minute ?? 0, w1 = b?.Wczesniej ?? 0; string nazwa = b?.Nazwa ?? "";
            Tarczka(ZKalendarz, true, (sp, s) =>
            {
                Tyt(sp, s, Duza(dz.ToString("dddd, d MMMM", Ku))); var po = Pole(sp, s, nazwa, Tr("O czym przypomnieć?")); Godzina2(sp, s, g, m, (x, y) => { g = x; m = y; }); Button wb = null; wb = Guz(Rzad(sp, s * 0.02), s, Tr("Przypomnij: ") + IleWczesniej(w1), () => { w1 = _wczesniej[(Array.IndexOf(_wczesniej, w1) + 1) % _wczesniej.Length]; Napis(wb).Text = Tr("Przypomnij: ") + IleWczesniej(w1); });
                var r = Rzad(sp, s * 0.02); Guz(r, s, Tr("Zapisz"), () =>
                {
                    var c = dz.AddHours(g).AddMinutes(m); if (po.Text.Trim() == "") { Powiedz(Tr("Wpisz, o czym przypomnieć")); po.Focus(); return; } if (c.AddMinutes(-w1) <= DateTime.Now) { Powiedz(Tr("Ta chwila już minęła. Wybierz późniejszą.")); return; }
                    var n = b ?? new Budzik { Rodzaj = "przypomnienie" }; n.Nazwa = po.Text.Trim(); n.Chwila = c; n.Wczesniej = w1; n.Wlaczony = true; if (b == null) Budziki.Lista.Add(n); zDzien = dz; ZapiszBudzik(n, true); Zegar(ZKalendarz, false); Zrobione(Tr("Przypomnę: ") + n.Nazwa + ", " + c.AddMinutes(-w1).ToString("d.MM HH:mm"));
                }, true); if (b != null) Guz(r, s, Tr("Usuń"), () => { Budziki.Lista.Remove(b); ZapiszBudzik(b, false); Zegar(ZKalendarz, false); }); Guz(r, s, Tr("Wróć"), () => Zegar(ZKalendarz, false)); po.Dispatcher.BeginInvoke(new Action(() => { po.Focus(); po.SelectAll(); }), DispatcherPriority.Input);
            });
        }

        // ---------- alarmy ----------
        static string DniSlowami(int d) { if (d == 127) return Tr("codziennie"); if (d == 31) return Tr("pon–pią"); if (d == 96) return Tr("sob, nie"); var ku = Ku; return string.Join(", ", Enumerable.Range(0, 7).Where(i => (d >> i & 1) != 0).Select(i => ku.DateTimeFormat.GetShortestDayName((DayOfWeek)((i + 1) % 7)))); }
        static string KiedyAlarm(Budzik b) { if (b.Dni != 0) return DniSlowami(b.Dni); int r = (b.Chwila.Date - DateTime.Today).Days; return b.Chwila <= DateTime.Now ? Tr("raz") : r == 0 ? Tr("dzisiaj") : r == 1 ? Tr("jutro") : b.Chwila.ToString("d MMMM", Ku); }
        void EkranAlarmow(StackPanel sp, double s)
        {
            Tyt(sp, s, Tr("Alarmy")); var l = Budziki.Lista.Where(b => b.Rodzaj == "alarm").OrderBy(b => b.Chwila.TimeOfDay).ToList(); var li = new StackPanel(); foreach (var b in l) li.Children.Add(WierszAlarmu(b, s)); if (l.Count == 0) li.Children.Add(Kolo.T(Tr("Nie ma jeszcze żadnego alarmu"), s * 0.03, FontWeights.Normal, Kolo.Szary));
            sp.Children.Add(new ScrollViewer { Content = li, MaxHeight = s * 0.4, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Margin = new Thickness(0, s * 0.02, 0, 0), Focusable = false }); if (l.Count > 3) sp.Children.Add(Kolo.T(Tr("Kółko myszy pokazuje pozostałe"), Math.Max(11.5, s * 0.022), FontWeights.Normal, Kolo.Szary));
            Guz(Rzad(sp, s * 0.03), s, Tr("Dodaj alarm"), () => EdytujAlarm(null), true); var t = Kolo.T(Tr(windowsNie ? "Windows nie przyjął alarmu, więc zadzwoni tylko, gdy Orbit działa" : "Zadzwoni także, gdy Orbit jest zamknięty, i może wybudzić uśpiony komputer"), Math.Max(12, s * 0.024), FontWeights.Normal, windowsNie ? PanelWindows.Barwa(Pom) : Kolo.Szary); t.MaxWidth = s * 0.6; t.Margin = new Thickness(0, s * 0.018, 0, 0); sp.Children.Add(t); Guz(Rzad(sp, s * 0.022), s, Tr("Wróć"), ZamknijNakladke);
        }
        FrameworkElement WierszAlarmu(Budzik b, double s)
        {
            bool jest = b.Wlaczony && b.Nastepny(DateTime.Now) != DateTime.MaxValue; double h = Math.Max(44, s * 0.105); var g = new Grid { Width = s * 0.72, Height = h, Margin = new Thickness(0, 0, 0, s * 0.014) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var tl = new Border { Background = Kolo.Wiersz, CornerRadius = new CornerRadius(h / 2) }; Grid.SetColumnSpan(tl, 2); g.Children.Add(tl);
            var w1 = new StackPanel { Orientation = Orientation.Horizontal }; var go = Kolo.T(b.Chwila.ToString("HH:mm"), s * 0.052, null, jest ? null : Kolo.Szary); w1.Children.Add(go); var op = Kolo.T(KiedyAlarm(b) + (b.Nazwa == "" ? "" : ", " + b.Nazwa), Math.Max(12, s * 0.026), FontWeights.Normal, jest ? null : Kolo.Szary); op.Margin = new Thickness(s * 0.03, 0, 0, 0); op.VerticalAlignment = VerticalAlignment.Center; w1.Children.Add(new Przewijany(op, s * 0.33));
            var e = Przycisk("", 12, () => EdytujAlarm(b), false); e.Content = w1; e.HorizontalContentAlignment = HorizontalAlignment.Left; e.Background = e.BorderBrush = Brushes.Transparent; e.Padding = new Thickness(s * 0.03, 0, 0, 0); System.Windows.Automation.AutomationProperties.SetName(e, b.Chwila.ToString("HH:mm") + " " + op.Text); g.Children.Add(e);
            double pw = s * 0.09, ph = s * 0.05; var pr = new Grid { Width = pw, Height = ph }; pr.Children.Add(new Border { CornerRadius = new CornerRadius(ph / 2), Background = jest ? Kolo.Mieta : Kolo.Tor }); pr.Children.Add(new Ellipse { Width = ph * 0.74, Height = ph * 0.74, Fill = Brushes.White, HorizontalAlignment = jest ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(ph * 0.13, 0, ph * 0.13, 0) });
            var p = Przycisk("", 12, () => { b.Wlaczony = !jest; if (b.Wlaczony && b.Dni == 0) b.Chwila = NajblizszaGodzina(b.Chwila.Hour, b.Chwila.Minute); ZapiszBudzik(b, b.Wlaczony); Zegar(ZAlarmy, false); }, false); p.Content = pr; p.Padding = new Thickness(6); p.Background = p.BorderBrush = Brushes.Transparent; p.Margin = new Thickness(0, 0, s * 0.02, 0); p.VerticalAlignment = VerticalAlignment.Center; System.Windows.Automation.AutomationProperties.SetName(p, Tr(jest ? "Wyłącz" : "Włącz") + " " + b.Chwila.ToString("HH:mm")); Grid.SetColumn(p, 1); g.Children.Add(p); return g;
        }
        static DateTime NajblizszaGodzina(int g, int m) { var c = DateTime.Today.AddHours(g).AddMinutes(m); return c > DateTime.Now ? c : c.AddDays(1); }
        void EdytujAlarm(Budzik b)
        {
            int g = b?.Chwila.Hour ?? 7, m = b?.Chwila.Minute ?? 0, dn = b?.Dni ?? 0; string nazwa = b?.Nazwa ?? ""; Tarczka(ZAlarmy, true, (sp, s) =>
            {
                Tyt(sp, s, Tr(b == null ? "Nowy alarm" : "Alarm")); Godzina2(sp, s, g, m, (x, y) => { g = x; m = y; }); var rd = Rzad(sp, s * 0.02); var ku = Ku; var op = Kolo.T("", Math.Max(12, s * 0.025), FontWeights.Normal, Kolo.Szary); void Op() => op.Text = dn == 0 ? Tr("Zadzwoni raz. Wybierz dni, żeby powtarzać.") : Tr("Powtarza się: ") + DniSlowami(dn);
                for (int i = 0; i < 7; i++) { int bit = 1 << i; var q = new Kolo(Math.Max(36, s * 0.085), Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(2, 0, 2, 0), Klucz = "d:" + i }; q.Sam(ku.DateTimeFormat.GetShortestDayName((DayOfWeek)((i + 1) % 7)), Math.Max(12, s * 0.025)); q.Click += (z, e) => { dn ^= bit; Kolor(); Op(); }; void Kolor() { bool t = (dn & bit) != 0; q.Background = t ? Kolo.Mieta : Kolo.TloProgram; ((TextBlock)q.Content).Foreground = t ? Kolo.Ciemny : Kolo.Napis; } Kolor(); rd.Children.Add(q); }
                Op(); op.Margin = new Thickness(0, s * 0.012, 0, 0); sp.Children.Add(op); var po = Pole(sp, s, nazwa, Tr("Nazwa, jeśli chcesz")); var r = Rzad(sp, s * 0.02);
                Guz(r, s, Tr("Zapisz"), () => { var n = b ?? new Budzik(); n.Nazwa = po.Text.Trim(); n.Dni = dn; n.Chwila = dn == 0 ? NajblizszaGodzina(g, m) : DateTime.Today.AddHours(g).AddMinutes(m); n.Wlaczony = true; if (b == null) Budziki.Lista.Add(n); ZapiszBudzik(n, true); Zegar(ZAlarmy, false); var za = n.Nastepny(DateTime.Now) - DateTime.Now; Zrobione(Tr("Alarm zadzwoni za ") + (za.TotalHours >= 24 ? (int)za.TotalDays + Tr(" dni ") : "") + za.Hours + Tr(" godz. ") + za.Minutes + Tr(" min")); }, true);
                if (b != null) Guz(r, s, Tr("Usuń"), () => { Budziki.Lista.Remove(b); ZapiszBudzik(b, false); Zegar(ZAlarmy, false); }); Guz(r, s, Tr("Wróć"), () => Zegar(ZAlarmy, false));
            });
        }
        // godzina i minuta: strzałki, kółko myszy albo wpisanie z klawiatury
        void Godzina2(StackPanel sp, double s, int g, int m, Action<int, int> ustaw)
        {
            var r = Rzad(sp, s * 0.01); int[] v = { g, m }; void Jedno(int nr, int mod, int krok)
            {
                var k = new StackPanel(); var t = new TextBox { Text = v[nr].ToString("00"), FontSize = s * 0.11, FontWeight = FontWeights.Bold, FontFamily = Kolo.Czcionka, Foreground = Kolo.Napis, CaretBrush = Kolo.Mieta, Background = Brushes.Transparent, BorderThickness = new Thickness(0), TextAlignment = TextAlignment.Center, Width = s * 0.2, MaxLength = 2, Padding = new Thickness(0) }; System.Windows.Automation.AutomationProperties.SetName(t, Tr(nr == 0 ? "Godzina" : "Minuta"));
                void Daj(int x) { v[nr] = ((x % mod) + mod) % mod; t.Text = v[nr].ToString("00"); ustaw(v[0], v[1]); } void Kr(string z, int o) { var b = Przycisk("", 12, () => Daj(krok == 1 ? v[nr] + o : (o > 0 ? v[nr] / krok + 1 : (v[nr] + krok - 1) / krok - 1) * krok), false); b.Width = s * 0.1; b.Height = Math.Max(26, s * 0.052); b.Content = new Path { Data = Geometry.Parse(z), Fill = Kolo.Napis, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; b.Padding = new Thickness(0); b.HorizontalAlignment = HorizontalAlignment.Center; System.Windows.Automation.AutomationProperties.SetName(b, Tr(o > 0 ? "Później" : "Wcześniej")); k.Children.Add(b); }
                Kr("M0,8L7,0L14,8z", 1); k.Children.Add(t); Kr("M0,0L7,8L14,0z", -1); t.PreviewTextInput += (q, e) => e.Handled = !e.Text.All(char.IsDigit); t.GotKeyboardFocus += (q, e) => t.Dispatcher.BeginInvoke(new Action(t.SelectAll), DispatcherPriority.Input); t.TextChanged += (q, e) => { if (int.TryParse(t.Text, out int x) && x >= 0 && x < mod) { v[nr] = x; ustaw(v[0], v[1]); } }; t.LostKeyboardFocus += (q, e) => Daj(v[nr]); k.MouseWheel += (q, e) => { e.Handled = true; Daj(v[nr] + (e.Delta > 0 ? 1 : -1)); }; k.Background = Brushes.Transparent; r.Children.Add(k);
            }
            Jedno(0, 24, 1); var dw = Kolo.T(":", s * 0.1); dw.VerticalAlignment = VerticalAlignment.Center; dw.Margin = new Thickness(0, 0, 0, s * 0.02); r.Children.Add(dw); Jedno(1, 60, 5);
        }
        TextBox Pole(StackPanel sp, double s, string bylo, string podpowiedz)
        {
            var x = new TextBox { Text = bylo, MaxLength = 60, FontSize = Math.Max(14, s * 0.03), FontFamily = Kolo.Czcionka, TextAlignment = TextAlignment.Center, Foreground = Kolo.Napis, CaretBrush = Kolo.Mieta, Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(x, podpowiedz); var po = Kolo.T(podpowiedz, Math.Max(13, s * 0.027), FontWeights.Normal, Kolo.Szary); po.VerticalAlignment = VerticalAlignment.Center; po.IsHitTestVisible = false; void P() => po.Visibility = x.Text == "" ? Visibility.Visible : Visibility.Collapsed; P(); x.TextChanged += (q, e) => P(); var g = new Grid(); g.Children.Add(po); g.Children.Add(x);
            double h = Math.Max(38, s * 0.076); sp.Children.Add(new Border { Width = s * 0.58, Height = h, CornerRadius = new CornerRadius(h / 2), Background = Kolo.TloPola, BorderBrush = Kolo.PoleBrzeg, BorderThickness = new Thickness(1.5), Margin = new Thickness(0, s * 0.022, 0, 0), Padding = new Thickness(14, 0, 14, 0), Child = g }); return x;
        }

        // ---------- minutnik ----------
        static Budzik Minutnik1 => Budziki.Lista.FirstOrDefault(b => b.Rodzaj == "minutnik" && b.Wlaczony && b.Chwila > DateTime.Now);
        void EkranMinutnika(StackPanel sp, double s)
        {
            Tyt(sp, s, Tr("Minutnik")); double d = s * 0.42, gr = s * 0.024; var g = new Grid { Width = d + gr, Height = d + gr, Margin = new Thickness(0, s * 0.015, 0, s * 0.02) }; sp.Children.Add(g); g.Children.Add(new Ellipse { Stroke = Kolo.Tor, StrokeThickness = gr }); var luk = new Path { Stroke = Kolo.Mieta, StrokeThickness = gr, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; g.Children.Add(luk); var w1 = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var t = Kolo.T("", s * 0.09); w1.Children.Add(t); w1.Children.Add(Kolo.T(Tr("z ") + CzasSlowami(minutnikIle), Math.Max(12, s * 0.025), FontWeights.Normal, Kolo.Szary)); g.Children.Add(w1);
            bool idzie = Minutnik1 != null; var r = Rzad(sp, 0); foreach (int m in new[] { 1, 5, 10, 30 }) { int mm = m; var b = Guz(r, s, m + Tr(" min"), () => { StopMinutnik(); minutnikIle = mm * 60; minutnikZostalo = 0; Zegar(ZMinutnik, false); }); if (minutnikIle == m * 60) b.BorderBrush = Kolo.Mieta; }
            Guz(r, s, Tr("Inny"), () => { int gg = minutnikIle / 3600, mi = minutnikIle / 60 % 60; Tarczka(ZMinutnik, true, (sp2, s2) => { Tyt(sp2, s2, Tr("Ile ma odliczać?")); sp2.Children.Add(Kolo.T(Tr("godziny i minuty"), Math.Max(12, s2 * 0.026), FontWeights.Normal, Kolo.Szary)); Godzina2(sp2, s2, gg, mi, (x, y) => { gg = x; mi = y; }); var r2 = Rzad(sp2, s2 * 0.03); Guz(r2, s2, Tr("Gotowe"), () => { if (gg * 60 + mi == 0) { Powiedz(Tr("Ustaw przynajmniej minutę")); return; } StopMinutnik(); minutnikIle = (gg * 60 + mi) * 60; minutnikZostalo = 0; Zegar(ZMinutnik, false); }, true); Guz(r2, s2, Tr("Wróć"), () => Zegar(ZMinutnik, false)); }); });
            var r3 = Rzad(sp, s * 0.018); if (idzie) Guz(r3, s, Tr("Zatrzymaj"), () => { minutnikZostalo = Math.Max(1, (Minutnik1?.Chwila - DateTime.Now)?.TotalSeconds ?? 0); StopMinutnik(); Zegar(ZMinutnik, false); }, true); else Guz(r3, s, Tr(minutnikZostalo > 0 ? "Dalej" : "Zacznij"), () => { StartMinutnik(minutnikZostalo > 0 ? minutnikZostalo : minutnikIle); Zegar(ZMinutnik, false); }, true);
            if (idzie || minutnikZostalo > 0) Guz(r3, s, Tr("Od nowa"), () => { StopMinutnik(); minutnikZostalo = 0; Zegar(ZMinutnik, false); }); Guz(Rzad(sp, s * 0.018), s, Tr("Wróć"), ZamknijNakladke);
            zegarOdswiez = () => { var b = Minutnik1; if (b == null && idzie) { Zegar(ZMinutnik, false); return; } double z = b != null ? Math.Max(0, (b.Chwila - DateTime.Now).TotalSeconds) : minutnikZostalo > 0 ? minutnikZostalo : minutnikIle; var ts = TimeSpan.FromSeconds(Math.Ceiling(z)); var n = ts.TotalHours >= 1 ? (int)ts.TotalHours + ts.ToString(@"\:mm\:ss") : ts.ToString(@"mm\:ss"); if (t.Text != n) t.Text = n; double cz = Math.Min(0.9999, z / Math.Max(1, minutnikIle)), a = cz * 2 * Math.PI, R = d / 2, C = (d + gr) / 2; var f = new PathFigure { StartPoint = new Point(C, C - R) }; f.Segments.Add(new ArcSegment(new Point(C + R * Math.Sin(a), C - R * Math.Cos(a)), new Size(R, R), 0, cz > 0.5, SweepDirection.Clockwise, true)); luk.Data = new PathGeometry(new[] { f }); };
        }
        static string CzasSlowami(int s) => s % 3600 == 0 ? s / 3600 + Tr(" godz.") : s > 3600 ? s / 3600 + Tr(" godz. ") + s / 60 % 60 + Tr(" min") : s / 60 + Tr(" min");
        void StartMinutnik(double sek) { StopMinutnik(); minutnikZostalo = 0; var b = new Budzik { Rodzaj = "minutnik", Chwila = DateTime.Now.AddSeconds(Math.Ceiling(sek)) }; Budziki.Lista.Add(b); ZapiszBudzik(b, true); }
        void StopMinutnik() { foreach (var b in Budziki.Lista.Where(b => b.Rodzaj == "minutnik").ToList()) { Budziki.Lista.Remove(b); ZapiszBudzik(b, false); } }

        // ---------- stoper ----------
        static string Czas(TimeSpan t) => (t.TotalHours >= 1 ? (int)t.TotalHours + ":" : "") + t.ToString(@"mm\:ss") + CultureInfo.GetCultureInfo(Tr("pl-PL")).NumberFormat.NumberDecimalSeparator + t.Milliseconds / 100;
        void EkranStopera(StackPanel sp, double s)
        {
            Tyt(sp, s, Tr("Stoper")); var t = Kolo.T("", s * 0.14); t.TextWrapping = TextWrapping.NoWrap; sp.Children.Add(t); int n = okrazenia.Count; for (int i = n - 1; i >= Math.Max(0, n - 3); i--) { var g = new Grid { Width = s * 0.46 }; var a = Kolo.T(Tr("Okrążenie ") + (i + 1), s * 0.031, FontWeights.Normal, Kolo.Szary); a.HorizontalAlignment = HorizontalAlignment.Left; var b = Kolo.T(Czas(okrazenia[i]), s * 0.033); b.HorizontalAlignment = HorizontalAlignment.Right; g.Children.Add(a); g.Children.Add(b); sp.Children.Add(g); }
            bool idzie = stoper.IsRunning; var r = Rzad(sp, s * 0.035); Guz(r, s, Tr(idzie ? "Zatrzymaj" : stoper.ElapsedTicks > 0 ? "Dalej" : "Zacznij"), () => { if (idzie) stoper.Stop(); else stoper.Start(); Zegar(ZStoper, false); }, true); if (idzie) Guz(r, s, Tr("Okrążenie"), () => { okrazenia.Add(stoper.Elapsed - okrazenia.Aggregate(TimeSpan.Zero, (x, y) => x + y)); Zegar(ZStoper, false); });
            if (stoper.ElapsedTicks > 0) Guz(Rzad(sp, s * 0.018), s, Tr("Wyzeruj"), () => { stoper.Reset(); okrazenia.Clear(); Zegar(ZStoper, false); }); Guz(Rzad(sp, s * 0.018), s, Tr("Wróć"), ZamknijNakladke); zegarOdswiez = () => t.Text = Czas(stoper.Elapsed);
        }

        // ---------- dzwonienie ----------
        void ZapiszBudzik(Budzik b, bool jest) { if (!Budziki.Zapisz()) Powiedz(Tr("Nie udało się zapisać alarmu – sprawdź miejsce na dysku.")); Budziki.WWindows(b, jest, ok => { if (jest) Dispatcher.BeginInvoke(new Action(() => { bool nie = !ok; if (windowsNie == nie) return; windowsNie = nie; if (nakladka.Visibility == Visibility.Visible && zegarKtory == ZAlarmy && zegarOdswiez == null && Potomne<TextBox>(nakladka).Count() == 0 && nakladka.Children.OfType<Kolo>().Any(k => k.Klucz == "z:1")) Zegar(ZAlarmy, false); })); }); NastawBudzik(); }
        void StartBudzikow() { Budziki.Wczytaj(); budzikOd = DateTime.Now; Budziki.Sprzataj(budzikOd); zegarZywy.Tick += Dziennik.Pewnie(() => { if (zegarOdswiez == null || nakladka.Visibility != Visibility.Visible || !nakladka.Children.OfType<Kolo>().Any(k => k.Klucz == "z:0")) { zegarZywy.Stop(); return; } zegarOdswiez(); }); budzikZ.Tick += Dziennik.Pewnie(SprawdzBudziki); Microsoft.Win32.SystemEvents.PowerModeChanged += PoWybudzeniu; NastawBudzik(); }
        void PoWybudzeniu(object s, Microsoft.Win32.PowerModeChangedEventArgs e) { if (e.Mode == Microsoft.Win32.PowerModes.Resume) Dispatcher.BeginInvoke(new Action(SprawdzBudziki)); }
        // zegar śpi do najbliższego alarmu, najwyżej pół minuty - zmiana godziny w Windows niczego nie przegapi
        void NastawBudzik() { budzikZ.Stop(); if (zamyka) return; OdswiezZnaki(); dolny.Odswiez(); var t = DateTime.Now; var n = Budziki.Lista.Select(b => b.Nastepny(t)).DefaultIfEmpty(DateTime.MaxValue).Min(); if (n == DateTime.MaxValue) { budzikOd = t; return; } budzikZ.Interval = TimeSpan.FromMilliseconds(Math.Max(50, Math.Min(30000, (n - t).TotalMilliseconds + 30))); budzikZ.Start(); }
        internal Action<Budzik> Zadzwon = null;   // podmieniane w próbie
        void SprawdzBudziki()
        {
            var t = DateTime.Now; if (t < budzikOd) budzikOd = t; var l = Budziki.Lista.Select(b => (b, n: b.Nastepny(budzikOd))).Where(x => x.n <= t).ToList(); budzikOd = t;
            foreach (var (b, n) in l) { bool swieze = (t - n).TotalMinutes < 15; if (b.Dni == 0 && b.Rodzaj != "przypomnienie") { b.Wlaczony = false; Budziki.Zapisz(); } if (b.Rodzaj == "minutnik") Budziki.Lista.Remove(b); if (swieze || b.Rodzaj == "przypomnienie") Dzwon(b); } if (l.Count > 0) Budziki.Zapisz(); NastawBudzik();
        }
        void Dzwon(Budzik b) { if (Zadzwon != null) { Zadzwon(b); return; } new OknoAlarmu(b, m => Drzemka(b, m)).Show(); }
        void Drzemka(Budzik b, int m) { var d = new Budzik { Rodzaj = "minutnik", Nazwa = b.Nazwa != "" ? b.Nazwa : Tr(b.Rodzaj == "alarm" ? "Alarm" : b.Rodzaj == "minutnik" ? "Minutnik" : "Przypomnienie"), Chwila = DateTime.Now.AddMinutes(m) }; Budziki.Lista.Add(d); ZapiszBudzik(d, true); }

        // uruchomione przez Harmonogram zadań Windows, gdy Orbit jest zamknięty: tylko kula alarmu
        internal static int SamAlarm(string id)
        {
            Budziki.Wczytaj(); var b = Budziki.Lista.FirstOrDefault(x => x.Id == id); if (b == null) return 0; var u = Uklad.Wczytaj(); var ap = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; Kolo.Wyglad(u.Jasny); if (b.Dni == 0 && b.Rodzaj != "przypomnienie") { b.Wlaczony = false; Budziki.Zapisz(); }
            var o = new OknoAlarmu(b, m => { var d = new Budzik { Rodzaj = "minutnik", Nazwa = b.Nazwa, Chwila = DateTime.Now.AddMinutes(m) }; Budziki.Lista.Add(d); Budziki.Zapisz(); Budziki.WWindows(d, true, null); }); ap.Run(o); Budziki.Poczekaj(); return 0;
        }
    }
}
