using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 〰 zawartość listwy, jedna dla obu miejsc: na dole kręgów i pod programem (Listwa). Kręgi, otwarte, programy, szukanie, koła programów, głośność, sieć, bateria, godzina
    sealed class Pasek : Border
    {
        internal const double Wys = 62; const double D = 46;
        readonly Okno o; readonly bool dom; readonly FrameworkElement szukanie; readonly StackPanel lewa, prawa, kola; readonly Dictionary<IntPtr, Kolo> bylo = new Dictionary<IntPtr, Kolo>(); readonly Dictionary<string, Kolo> czekaja = new Dictionary<string, Kolo>();   // czekaja - ulubione, które teraz nie działają
        TextBlock godzina; StackPanel znaki; string znakiJakie; Button czas, otwarte, programy, kregi; Kolo hi; internal FrameworkElement Historia1 => hi.IsVisible ? hi : (FrameworkElement)kregi; internal FrameworkElement Zegar1 => czas; internal LampkiSterow Lampki { get; private set; } string lampkiCo; Kacik kacik; string stan = ""; double szer; readonly PodgladListwy podglad;
        Przestrzen P => o.P;

        // dom = na kręgach; inaczej pod programem, wtedy klik w kręgi, otwarte i programy najpierw do nich wraca
        internal Pasek(Okno o, bool dom, FrameworkElement szukanie)
        {
            this.o = o; this.dom = dom; podglad = new PodgladListwy(o); this.szukanie = szukanie; BorderThickness = new Thickness(0, 1, 0, 0); SetResourceReference(BorderBrushProperty, "Linia"); szukanie.Margin = new Thickness(8, 0, 0, 0); szukanie.VerticalAlignment = VerticalAlignment.Center; StackPanel S() => new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; lewa = S(); prawa = S(); kola = S(); kola.HorizontalAlignment = HorizontalAlignment.Left; kola.Margin = new Thickness(4, 0, 0, 0);
            var g = new Grid { Margin = new Thickness(14, 0, 14, 0) }; foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); Grid.SetColumn(kola, 1); Grid.SetColumn(prawa, 2); g.Children.Add(lewa); g.Children.Add(kola); g.Children.Add(prawa); Child = g; Buduj();
        }
        void Kregi(Action a) { if (!dom) o.DoKregow(); a(); }
        Button Guzik(string t, Action a, string opis, bool mieta = false) { var b = Okno.Przycisk(t, 15, a, mieta); b.Height = 44; b.Padding = new Thickness(14, 0, 14, 1); b.Margin = new Thickness(lewa.Children.Count == 0 ? 0 : 8, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; b.ToolTip = Listwa.Dymek(opis); lewa.Children.Add(b); return b; }
        // od nowa także po zmianie wyglądu jasny/ciemny
        internal void Buduj()
        {
            podglad.Schowaj(); kacik?.Koniec(); lewa.Children.Clear(); prawa.Children.Clear(); kola.Children.Clear(); bylo.Clear(); czekaja.Clear(); stan = ""; Lampki = null; lampkiCo = null;
            kregi = Guzik(Tr("Kosmos"), o.DoKregow, Tr("Wraca na początek. Nic się nie zamyka"), true); if (!dom && !o.U.ZnaPowrot)
            {
                if (o.Anim && !o.U.RuchStoi) kregi.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.45, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(8) });   // pulsuje przez chwilę po wejściu do programu, dopóki ktoś raz nie wróci - nie bez końca, bo to obciąża komputer
                kregi.Click += (s, e) => { if (o.U.ZnaPowrot) return; o.U.ZnaPowrot = true; o.U.Zapisz(); kregi.BeginAnimation(OpacityProperty, null); };
            }
            hi = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; hi.Sama(Kolo.Rysunek("u-ostatnio"), Tr("Ostatnie miejsca"), 33); hi.ToolTip = Listwa.Dymek(Tr("Ostatnie miejsca")); hi.Click += (s, e) => Kregi(o.OstatnieMiejsca);
            otwarte = Guzik("", () => Kregi(o.Otwarte), Tr("Otwarte programy i pulpity")); otwarte.MaxWidth = 122; programy = Guzik(Tr("Programy"), () => Kregi(o.Programy), Tr("Wszystkie programy od A do Z")); lewa.Children.Add(hi); lewa.Children.Add(szukanie);   // historia za napisami, tuż przed wyszukiwaniem (właściciel 2026-12-25)
            kacik = new Kacik(44, t => Kregi(() => o.OtworzTemat(t))); godzina = Kolo.T("", 17); czas = Okno.Przycisk("", 17, () => Kregi(() => o.Kalendarz(DateTime.Today)), false); znaki = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; znakiJakie = null; var gz = new StackPanel { Orientation = Orientation.Horizontal }; gz.Children.Add(znaki); gz.Children.Add(godzina); czas.Content = gz; czas.Height = 48; czas.Padding = new Thickness(12, 0, 12, 1); czas.VerticalAlignment = VerticalAlignment.Center; czas.BorderBrush = czas.Background = Brushes.Transparent; czas.ToolTip = Listwa.Dymek(Tr("Kalendarz")); System.Windows.Automation.AutomationProperties.SetName(czas, Tr("Kalendarz"));
            Szerokosc(szer);
        }
        internal void Koniec() { podglad.Schowaj(); kacik.Koniec(); }
        internal void Szerokosc(double w) { szer = w; if (w <= 0) return; hi.Visibility = w < 800 ? Visibility.Collapsed : Visibility.Visible; szukanie.Width = w < 800 ? 138 : Math.Min(340, 150 + (w - 700) * 0.15); programy.Visibility = w < 1000 ? Visibility.Collapsed : Visibility.Visible; Odswiez(); }
        // gdzie jestem na kręgach
        internal void Zaznacz(bool poczatek, bool naOtwartych, bool naProgramach) { void M(Button b, bool t) => b.SetResourceReference(BorderBrushProperty, t ? "Mieta" : "Linia"); M(kregi, poczatek); M(otwarte, naOtwartych); M(programy, naProgramach); }
        // kółko myszy nad „Pod ręką” zmienia głośność; wartość widać chwilę zamiast godziny
        // 🗂 zarządca plików obok drążka (właściciel 2026-12-25); podczas kopiowania dookoła biegnie postęp, także gdy pracujesz w innym programie
        PierscienPostepu postep; Kolo pliki;
        FrameworkElement Pliki()
        {
            pliki = new Kolo(44, Kolo.TloProgram, Kolo.Linia); pliki.Sama(Kolo.Rysunek("zarzadca"), Tr("Zarządca plików"), 31); pliki.Click += (s, e) => Kregi(() => o.OtworzZarzadce()); postep = new PierscienPostepu(20, 4) { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var g = new Grid { Width = 44, Height = 44, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(pliki); g.Children.Add(postep); Postep(o.PostepKopii); return g;
        }
        // 🕳 kosz pod ręką także na planetach i w folderach
        internal ObrazDziury Dziura { get; private set; } internal Kolo DziuraK { get; private set; }
        internal void Postep(double p) { if (postep == null) return; postep.Visibility = p < 0 ? Visibility.Collapsed : Visibility.Visible; postep.P = Math.Max(0, p); var t = p < 0 ? Tr("Zarządca plików: kopiuj i przenoś") : Tr("Kopiowanie: ") + (int)(p * 100) + "%"; if (pliki.Dymek1 != t) { pliki.Dymek1 = t; pliki.ToolTip = Listwa.Dymek(t); } }
        internal void Glosnosc(int v) => godzina.Text = v + "%";

        // ustawiony minutnik, alarm i przypomnienie: ikony przy godzinie, szczegóły w dymku
        void Znaki()
        {
            var l = Okno.Ustawione(DateTime.Now); var jakie = string.Join("\n", l.Select(x => x.Opis)); if (jakie == znakiJakie) return; znakiJakie = jakie; znaki.Children.Clear();
            foreach (var x in l) znaki.Children.Add(new Image { Source = Kolo.Rysunek(x.Rys), Width = 20, Height = 20, Margin = new Thickness(0, 0, 6, 0) }); czas.ToolTip = Listwa.Dymek(jakie == "" ? Tr("Kalendarz") : jakie);
        }
        internal void Odswiez()
        {
            if (szer <= 0) return; var t = DateTime.Now.ToString("HH:mm"); if (godzina.Text != t) godzina.Text = t; Znaki(); kacik.Odswiez(); IntPtr biezacy = P?.Biezacy ?? IntPtr.Zero;
            var l = o.OtwarteTutaj().OrderBy(x => bylo.ContainsKey(x.h) ? 0 : 1).ToList(); var kolej = bylo.Keys.Where(h => l.Any(x => x.h == h)).Concat(l.Select(x => x.h)).Distinct().ToList();   // stałe miejsca: nowe dochodzą z prawej
            // ulubione stoją zawsze pierwsze i na swoich miejscach: działające jako swoje okna, reszta czeka na kliknięcie; dalej pozostałe działające
            var ul = o.NaListwie(); var wpisy = new List<(IntPtr h, Rzecz r)>(); foreach (var r in ul) { var ok = kolej.Where(h => o.ToSamo(r, l.First(x => x.h == h).prog)).ToList(); if (ok.Count == 0) wpisy.Add((IntPtr.Zero, r)); foreach (var h in ok) wpisy.Add((h, r)); } wpisy = wpisy.Concat(kolej.Where(h => !dom || !o.NaOrbicie(h)).Select(h => (h, (Rzecz)null))).GroupBy(x => x.h != IntPtr.Zero ? x.h.ToString() : x.Item2.Id).Select(x => x.First()).ToList();
            var no = o.NapisOtwarte(l.Count); if (Okno.Napis(otwarte).Text != no) Okno.Napis(otwarte).Text = no;
            var lam = szer < 1100 ? new List<string>() : o.LampkiCo(); var lamS = string.Join(",", lam); if (lamS != lampkiCo) { lampkiCo = lamS; if (Lampki != null) prawa.Children.Remove(Lampki); Lampki = null; if (lam.Count > 0) { var x = Lampki = new LampkiSterow(lam); x.IsVisibleChanged += (s, e) => o.RuszKokpit(); x.MouseLeftButtonUp += (s, e) => { e.Handled = true; x.PokazIle(); }; x.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(o.MenuLampek); }; } }
            string nowy = o.U.Dziura + lamS + "@" + string.Join("|", wpisy.Select(x => x.h != IntPtr.Zero ? x.h.ToString() : x.r.Id)) + "#" + biezacy + (P?.Para ?? false) + (P?.Pion ?? false) + (P?.Czeka ?? false) + szer + "," + znaki.Children.Count + "," + kacik.Children.Count + no.Length; if (nowy == stan) { Tytuly(); return; } stan = nowy;

            prawa.Children.Clear(); void Dodaj(string n, Action a) { var b = Okno.Przycisk(n, 15, a, false); b.Height = 44; b.Margin = new Thickness(0, 0, 8, 0); prawa.Children.Add(b); }
            if (!dom && P.Teraz != IntPtr.Zero && P.WParze(P.Teraz)) { var op = Tr(P.Pion ? "Ustaw obok siebie" : "Ustaw jeden nad drugim"); var ob = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; ob.Sama(Kolo.Rysunek(P.Pion ? "obok-poziom" : "obok-pion"), op, 30); ob.ToolTip = Listwa.Dymek(op); ob.Click += (s, e) => { Dzwiek.Graj("odlozenie"); P.Obroc(); }; prawa.Children.Add(ob); }
            if (!dom && P.Teraz != IntPtr.Zero) Dodaj(P.Para && P.WParze(P.Teraz) ? Tr("Tylko ten") : Tr("Obok"), () => { if (P.Para && P.WParze(P.Teraz)) P.Sam(); else o.Obok(P.Teraz); }); if (!dom && biezacy != IntPtr.Zero) Dodaj(Tr("Zamknij"), () => Win.Zamknij(new[] { biezacy }));
            if (Lampki != null) prawa.Children.Add(Lampki);
            var pr = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; pr.Sama(Kolo.Rysunek("joystick"), Tr("Pod ręką"), 32); pr.ToolTip = Listwa.Dymek(Tr("Pod ręką: głośność, jasność, Wi-Fi i inne")); pr.Click += (s, e) => o.PodReka(P?.Biezacy ?? IntPtr.Zero); pr.MouseWheel += (s, e) => o.GlosniejCiszej(e.Delta > 0 ? 4 : -4); prawa.Children.Add(pr); postep = null; if (szer >= (dom ? 800 : 900)) prawa.Children.Add(Pliki()); Dziura = null; DziuraK = null; if (o.DziuraWSterach && szer >= (dom ? 860 : 960)) { (DziuraK, Dziura) = ObrazDziury.Kula(50, Tr("Kosz")); DziuraK.Margin = new Thickness(0, 0, 4, 0); DziuraK.VerticalAlignment = VerticalAlignment.Center; o.PodlaczDziure(DziuraK, () => Kregi(o.OtworzKosz)); prawa.Children.Add(DziuraK); o.DziuraStoi(); } prawa.Children.Add(kacik); prawa.Children.Add(czas);
            var wy = new Kolo(44, Kolo.TloProgram, Kolo.Linia) { VerticalAlignment = VerticalAlignment.Center }; wy.Sama(Kolo.Rysunek("wylacz"), Tr("Wyłączanie"), 33); wy.ToolTip = Listwa.Dymek(Tr("Uśpij, wyłącz, uruchom ponownie albo wyloguj")); wy.Click += (s, e) => Kregi(o.Wylaczanie); if (dom || szer >= 900) prawa.Children.Add(wy);   // na wąskim ekranie pod programem brakuje miejsca - zostaje w Kosmosie

            // tyle kół, ile naprawdę zostaje miejsca; program na wierzchu jest zawsze widoczny
            var bez = new Size(double.PositiveInfinity, double.PositiveInfinity); lewa.Measure(bez); prawa.Measure(bez); int Miesci() => Math.Max(1, (int)((szer - 44 - lewa.DesiredSize.Width - prawa.DesiredSize.Width) / (D + 10))); int ile = Miesci(); if (wpisy.Count > ile && Lampki != null) { prawa.Children.Remove(Lampki); prawa.Measure(bez); ile = Miesci(); }   // programy są ważniejsze niż lampki
            if (wpisy.Count > ile) { var na = wpisy.FindIndex(x => x.h == biezacy && x.h != IntPtr.Zero); var w = wpisy.Take(ile).ToList(); if (na >= ile) w[ile - 1] = wpisy[na]; wpisy = w; }
            kola.Children.Clear(); var stareK = new Dictionary<IntPtr, Kolo>(bylo); bylo.Clear();
            foreach (var (h, r) in wpisy)
            {
                if (h == IntPtr.Zero)
                {
                    if (!czekaja.TryGetValue(r.Id, out var c)) { c = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0), R = r, Srodek = new Point(o.ActualWidth / 2, o.ActualHeight / 2) }; var ck = c; c.Sama(r.Ikona, r.Nazwa, D * 0.6); if (r.Ikona == null) o.DajIkone(r, z => ck.Obraz(z)); c.ToolTip = Listwa.Dymek(r.Nazwa); c.Click += (s, e) => o.Otworz(r, ck.Srodek); c.MouseRightButtonUp += (s, e) => { e.Handled = true; Kregi(() => o.Menu(ck, ck.Srodek)); }; czekaja[r.Id] = c; }
                    kola.Children.Add(c); continue;
                }
                var prog = l.First(x => x.h == h).prog; bool teraz = h == biezacy || P != null && P.WParze(h) && P.WParze(P.Teraz); bool swieze = !stareK.TryGetValue(h, out var k);
                if (swieze) { var uch = h; k = new Kolo(D, Kolo.TloProgram, Kolo.Linia) { Margin = new Thickness(5, 0, 5, 0) }; var n = System.IO.Path.GetFileNameWithoutExtension(prog); k.Sama(o.IkonaProgramu(prog, i => { if (i != null) k.Obraz(i); }), n, D * 0.6); k.Click += (s, e) => { if (!dom) P?.NieCzekajNaDrugi(); o.IdzDo(uch); }; k.MouseRightButtonUp += (s, e) => { e.Handled = true; o.MenuOkna(uch, prog); }; podglad.Podlacz(k, uch, prog); }
                k.BorderBrush = Kolo.Mieta; k.Tag = teraz ? 3.5 : 1.2; bylo[h] = k; kola.Children.Add(k); if (swieze && o.Anim) k.Wplyn(new Point(k.Srodek.X, k.Srodek.Y + 30), false, 0);
            }
            Tytuly();
        }
        void Tytuly() { foreach (var x in bylo) { System.Windows.Automation.AutomationProperties.SetName(x.Value, Win.Tytul(x.Key)); } }
    }
}
