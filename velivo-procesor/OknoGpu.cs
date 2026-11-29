using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace VelivoProcesor
{
    // 🎮 okno „Karta graficzna” (klik w kafelek KARTA GRAFICZNA): odczyt NVIDIA i limit mocy, gdy karta pozwala; odświeżane co sekundę tylko, gdy otwarte.
    sealed partial class Okno
    {
        Window gpuWin;

        void OknoGpu()
        {
            if (gpuWin != null) { gpuWin.Activate(); return; }
            gpuWin = new Window { Title = "Velivo Procesor – karta graficzna", Width = 640, SizeToContent = SizeToContent.Height, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = win.IsVisible ? win : null, Icon = win.Icon, ResizeMode = ResizeMode.NoResize };
            var root = new StackPanel { Margin = new Thickness(14) };
            root.Children.Add(T("🎮 Karta graficzna", 18, Fg, FontWeights.SemiBold));
            if (!Nv.Otworz())
            {
                root.Children.Add(T("Nie znaleziono karty NVIDIA: " + Nv.Brak + ".\nUstawienia są tylko dla kart NVIDIA (przez ich sterownik). Kafelek dalej pokazuje użycie każdej karty z Windows.", 12.5, Dim));
                gpuWin.Content = root; gpuWin.Closed += (a, e) => gpuWin = null; gpuWin.Show(); return;
            }
            root.Children.Add(T(Nv.Nazwa + " · odczyt z oficjalnej biblioteki sterownika NVIDIA", 12, Dim));
            var k1 = new Kafelki(3); root.Children.Add(k1.Panel);
            var tU = k1.Add("UŻYCIE"); var tT = k1.Add("TEMPERATURA"); var tM = k1.Add("POBÓR MOCY");
            var k2 = new Kafelki(3); root.Children.Add(k2.Panel);
            var tZ = k2.Add("ZEGAR"); var tZp = k2.Add("ZEGAR PAMIĘCI"); var tP = k2.Add("PAMIĘĆ KARTY");
            // 🌙 limit zegara rdzenia (działa też na laptopach) i ⚡ limit mocy (tylko gdy karta pozwala)
            var ci = CultureInfo.InvariantCulture;
            Slider Sekcja(string tytul, out TextBlock opis, out TextBlock wynik, out StackPanel przyciski, out Border ramka)
            {
                var p = new StackPanel(); ramka = Box(p); root.Children.Add(ramka);
                p.Children.Add(T(tytul, 13.5, Fg, FontWeights.SemiBold)); opis = T("", 12, Dim); p.Children.Add(opis);
                var sl = new Slider { Margin = new Thickness(0, 6, 0, 0), IsSnapToTickEnabled = true }; p.Children.Add(sl);
                przyciski = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(przyciski);
                wynik = T("", 12, Dim); p.Children.Add(wynik); return sl;
            }
            void Wynik(TextBlock t, string r, string ok) { t.Foreground = r.Length == 0 ? Zielony : Czerwony; t.Text = r.Length == 0 ? "✓ " + ok : "Nie ustawiono: " + r + "."; }
            Action odsw = null;   // przyciski powyżej Odczytaj - wołają ją przez to pole
            var slZ = Sekcja("🎛 Profil karty", out var tZop, out var tZw, out var rowZ, out _); slZ.TickFrequency = 15;
            var pr = new Grid { Margin = new Thickness(-4, 6, -4, 0) }; var pb = new Border[Nv.Profile.Length];
            ((StackPanel)tZop.Parent).Children.Insert(1, pr);
            for (int i = 0; i < Nv.Profile.Length; i++)
            {
                var (key, nazwa, czesc) = Nv.Profile[i]; pr.ColumnDefinitions.Add(new ColumnDefinition());
                var b = Box(T(nazwa, 12.5, Fg, FontWeights.SemiBold)); ((TextBlock)b.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)b.Child).TextWrapping = TextWrapping.NoWrap; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(4, 8, 4, 8);
                b.ToolTip = key == "auto" ? "Steruje na bieżąco co sekundę: program potrzebuje mocy – zegar w górę od razu, karta ma zapas – w dół; gorąca karta – wolniej. Zapamiętany profil programu = najwyżej tyle." : key == "wlasny" ? "Własny limit zegara z suwaka" : key == "wydajny" ? "Bez limitu – pełna moc karty" : "Karta najwyżej " + (czesc * 100).ToString("0") + " % zegara maksymalnego";
                b.MouseLeftButtonUp += (a2, e2) => { s.Put("gpu-profil", key); tZw.Text = ""; odsw(); };
                Grid.SetColumn(b, i); pr.Children.Add(b); pb[i] = b;
            }
            rowZ.Children.Add(Btn("Ustaw", () => { s.Put("gpu-zegar-mhz", slZ.Value.ToString(ci)); s.Put("gpu-profil", "wlasny"); tZw.Foreground = Zielony; tZw.Text = "✓ Własny: najwyżej " + slZ.Value.ToString("0") + " MHz."; }, "Własny profil: karta nie przekroczy wybranego zegara"));
            // 🌡 Auto: docelowa temperatura i 🔗 karta razem z procesorem
            var au = new StackPanel(); root.Children.Add(Box(au));
            au.Children.Add(T("🌡 Auto – temperatura i procesor", 13.5, Fg, FontWeights.SemiBold));
            var tTc = T("", 12, Dim); au.Children.Add(tTc);
            var slT = new Slider { Minimum = 65, Maximum = 87, Value = s.GetD("gpu-temp", 80), IsSnapToTickEnabled = true, TickFrequency = 1, Margin = new Thickness(0, 6, 0, 2), ToolTip = "Auto nie pozwoli karcie przekroczyć tej temperatury – niżej = ciszej, trochę mniej klatek" };
            slT.ValueChanged += (a2, e2) => { s.Put("gpu-temp", slT.Value.ToString(ci)); odsw?.Invoke(); }; au.Children.Add(slT);
            var cbP = new CheckBox { Content = T("🔗 Karta razem z procesorem: gdy procesor jest w trybie 🌙 Cichy albo laptop na baterii – karta najwyżej jak 🌙 Cichy", 12, Fg), IsChecked = s.Get("gpu-z-procesorem", "1") == "1", Margin = new Thickness(0, 4, 0, 0) };
            cbP.Click += (a2, e2) => { s.Put("gpu-z-procesorem", cbP.IsChecked == true ? "1" : "0"); odsw?.Invoke(); }; au.Children.Add(cbP);
            // 📈 wykres z ostatnich 5 minut
            var wk = new StackPanel(); root.Children.Add(Box(wk));
            wk.Children.Add(T("📈 Ostatnie 5 minut", 13.5, Fg, FontWeights.SemiBold));
            // makieta-procesor-wykres-karty.html, wariant C: kafelki z liczbami (teraz, najmniej, najwięcej) + wykres, każda linia własną skalą; najechanie myszą - wartości z tamtej chwili
            Brush cZ = B(0x7C, 0x9C, 0xFF), cT = B(0xFB, 0x92, 0x3C), cM = Zielony;
            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) }; wk.Children.Add(chips);
            TextBlock Chip(string n, Brush c)
            {
                var sp = new StackPanel(); sp.Children.Add(T(n, 11.5, c)); var v = T("–", 12, Fg); sp.Children.Add(v);
                chips.Children.Add(new Border { BorderBrush = c, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 0, 8, 4), Child = sp, Opacity = 0.95 }); return v;
            }
            var chZ = Chip("Zegar", cZ); var chT = Chip("Temperatura", cT); var chM = Chip("Pobór mocy", cM);
            var cv = new Canvas { Height = 96, ClipToBounds = true, Background = B(0x0F, 0x12, 0x19), Cursor = System.Windows.Input.Cursors.Cross, ToolTip = null }; wk.Children.Add(cv);
            System.Windows.Shapes.Polyline Lin(Brush c) { var l = new System.Windows.Shapes.Polyline { Stroke = c, StrokeThickness = 1.4 }; cv.Children.Add(l); return l; }
            var lZ = Lin(cZ); var lT = Lin(cT); var lM = Lin(cM);
            var kres = new System.Windows.Shapes.Line { Stroke = Fg, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 2 }, Visibility = Visibility.Collapsed }; cv.Children.Add(kres);
            var hint = new Border { Background = B(0x1B, 0x21, 0x33), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 3, 7, 3), Visibility = Visibility.Collapsed }; var hintT = T("", 11.5, Fg); hint.Child = hintT; cv.Children.Add(hint);
            var os = new Grid(); for (int k = 0; k < 6; k++) { os.ColumnDefinitions.Add(new ColumnDefinition()); var o = T(k == 5 ? "teraz" : "−" + (5 - k) + " min", 10.5, Dim); o.HorizontalAlignment = k == 0 ? HorizontalAlignment.Left : k == 5 ? HorizontalAlignment.Right : HorizontalAlignment.Center; Grid.SetColumn(o, k); os.Children.Add(o); }
            wk.Children.Add(os);
            wk.Children.Add(T("Najedź myszą na wykres – pionowa linia i dokładne wartości z tamtej chwili.", 11, Dim));
            double hoverX = -1;
            cv.MouseMove += (a2, e2) => { hoverX = e2.GetPosition(cv).X; Wykres(); };
            cv.MouseLeave += (a2, e2) => { hoverX = -1; Wykres(); };
            void Wykres()
            {
                double w = cv.ActualWidth, h = cv.Height; int n = Math.Min(Nv.HIle, Nv.HN); if (w <= 0) return;
                double V(double[] a, int i) => a[(Nv.HPos - n + i + Nv.HN * 2) % Nv.HN];   // i = 0 … n-1, najstarszy pierwszy
                double X(int i) => w - (n - 1 - i) * w / (Nv.HN - 1);   // „teraz” zawsze przy prawej krawędzi
                (double lo, double hi) Skala(double[] a, double zap) { double lo = double.MaxValue, hi = double.MinValue; for (int i = 0; i < n; i++) { lo = Math.Min(lo, V(a, i)); hi = Math.Max(hi, V(a, i)); } if (n == 0) return (0, 1); return (lo - zap, Math.Max(hi + zap, lo - zap + 1)); }
                void R(System.Windows.Shapes.Polyline l, double[] a, (double lo, double hi) sk) { var pts = new PointCollection(n); for (int i = 0; i < n; i++) pts.Add(new Point(X(i), h - 4 - (h - 8) * (V(a, i) - sk.lo) / (sk.hi - sk.lo))); l.Points = pts; }
                R(lZ, Nv.HZeg, Skala(Nv.HZeg, 30)); R(lT, Nv.HTemp, Skala(Nv.HTemp, 3)); R(lM, Nv.HMoc, Skala(Nv.HMoc, 3));
                string Ch(double[] a, string j) { if (n == 0) return "–"; double lo = double.MaxValue, hi = 0; for (int i = 0; i < n; i++) { lo = Math.Min(lo, V(a, i)); hi = Math.Max(hi, V(a, i)); } return V(a, n - 1).ToString("0") + j + "   najmniej " + lo.ToString("0") + " · najwięcej " + hi.ToString("0"); }
                chZ.Text = Ch(Nv.HZeg, " MHz"); chT.Text = Ch(Nv.HTemp, " °C"); chM.Text = Ch(Nv.HMoc, " W");
                int hi2 = n > 0 && hoverX >= 0 ? (int)Math.Round((n - 1) - (w - hoverX) * (Nv.HN - 1) / w) : -1;
                if (hi2 < 0 || hi2 >= n) { kres.Visibility = hint.Visibility = Visibility.Collapsed; return; }
                double x = X(hi2); kres.X1 = kres.X2 = x; kres.Y1 = 0; kres.Y2 = h; kres.Visibility = Visibility.Visible;
                int sek = n - 1 - hi2; hintT.Inlines.Clear();
                hintT.Inlines.Add(new System.Windows.Documents.Run((sek == 0 ? "teraz" : "−" + (sek / 60) + ":" + (sek % 60).ToString("00") + " min") + "\n"));
                hintT.Inlines.Add(new System.Windows.Documents.Run(V(Nv.HZeg, hi2).ToString("0") + " MHz") { Foreground = cZ }); hintT.Inlines.Add(new System.Windows.Documents.Run(" · ") { Foreground = Dim });
                hintT.Inlines.Add(new System.Windows.Documents.Run(V(Nv.HTemp, hi2).ToString("0") + " °C") { Foreground = cT }); hintT.Inlines.Add(new System.Windows.Documents.Run(" · ") { Foreground = Dim });
                hintT.Inlines.Add(new System.Windows.Documents.Run(V(Nv.HMoc, hi2).ToString("0") + " W") { Foreground = cM });
                hint.Visibility = Visibility.Visible; hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(hint, x + 10 + hint.DesiredSize.Width > w ? x - 10 - hint.DesiredSize.Width : x + 10); Canvas.SetTop(hint, 4);
            }
            // zapamiętany profil programu (dla Auto)
            var ap = new StackPanel(); root.Children.Add(Box(ap));
            ap.Children.Add(T("🧠 Profil dla programu (Auto nie przekroczy go)", 13.5, Fg, FontWeights.SemiBold));
            var tAp = T("", 12, Dim); ap.Children.Add(tAp);
            var apRow = new StackPanel { Orientation = Orientation.Horizontal }; ap.Children.Add(apRow);
            foreach (var (key, nazwa, _) in Nv.Profile) if (key != "auto" && key != "wlasny") { var k0 = key; apRow.Children.Add(Btn(nazwa, () => { if (Nv.Prog.Length > 0) Nv.AppSet(s, Nv.Prog, k0); odsw(); }, "Zapamiętaj ten profil dla ostatnio używanego programu")); }
            apRow.Children.Add(Btn("Zapomnij", () => { if (Nv.Prog.Length > 0) { Nv.AppSet(s, Nv.Prog, null); Nv.Zapomnij(s, Nv.Prog); } odsw(); }, "Usuwa zapamiętany profil i nauczony zegar tego programu – Auto uczy się od nowa"));
            var tApL = T("", 12, Dim); ap.Children.Add(tApL);
            var slW = Sekcja("⚡ Limit mocy karty", out var tWop, out var tWw, out var rowW, out var ramkaW); slW.TickFrequency = 1;
            rowW.Children.Add(Btn("Ustaw", () => { var r = Nv.UstawLimit(slW.Value); if (r.Length == 0) s.Put("gpu-limit-w", slW.Value.ToString(ci)); Wynik(tWw, r, "Ustawiono " + slW.Value.ToString("0") + " W – program ustawia go znowu po ponownym uruchomieniu komputera."); }, "Ustawia wybrany limit mocy karty"));
            rowW.Children.Add(Btn("Fabryczny", () => { var d = Nv.Odczyt().LimitDom; if (d <= 0) return; var r = Nv.UstawLimit(d); if (r.Length == 0) s.Put("gpu-limit-w", ""); Wynik(tWw, r, "Przywrócono limit fabryczny."); }, "Przywraca limit mocy ustawiony przez producenta"));
            if (!Silnik.Admin()) rowZ.Children.Add(Btn("🔑 Zgoda administratora", Program.ZadanieUtworz, "Zmiana ustawień karty wymaga uprawnień administratora (jedno „Tak”)"));
            root.Children.Add(T("Niższy limit = chłodniejsza i cichsza karta, trochę mniej klatek. Pamięci karty nie da się dołożyć z RAM-u (Windows sam pożycza RAM, gdy brakuje – w Menedżerze zadań „Udostępniona pamięć GPU”).", 11.5, Dim));
            bool init = false;
            void Odczytaj()
            {
                var st = Nv.Odczyt();
                string F(double v, string f, string j) => v >= 0 ? v.ToString(f) + j : "–";
                tU.Text = F(st.Uzycie, "0", " %"); tT.Text = F(st.Temp, "0", " °C"); tM.Text = F(st.Moc, "0", " W");
                tZ.Text = F(st.Zegar, "0", " MHz"); tZp.Text = F(st.ZegarPam, "0", " MHz"); tP.Text = st.PamMax > 0 ? (st.PamUz / 1024).ToString("0.0") + " / " + (st.PamMax / 1024).ToString("0.0") + " GB" : "–";
                if (!init)
                {
                    init = true;
                    double.TryParse(s.Get("gpu-zegar-mhz"), NumberStyles.Float, ci, out var zz);
                    if (st.ZegarMax > 0) { slZ.Minimum = 300; slZ.Maximum = st.ZegarMax; slZ.Value = zz > 0 ? zz : st.ZegarMax; }
                    else { pr.Visibility = Visibility.Collapsed; tZop.Text = "Sterownik nie podaje zegara tej karty – profili nie da się ustawić."; }
                    if (st.LimitMin > 0) { slW.Minimum = Math.Ceiling(st.LimitMin); slW.Maximum = Math.Floor(st.LimitMax); slW.Value = Math.Round(st.Limit); }
                    else ramkaW.Visibility = Visibility.Collapsed;   // laptopy: limit mocy zablokowany przez producenta - sekcji nie ma
                }
                var prof = Nv.Profil(s);
                for (int i = 0; i < pb.Length; i++) { bool on = Nv.Profile[i].Key == prof; pb[i].BorderBrush = on ? Zielony : Line; pb[i].Background = on ? B(0x16, 0x2B, 0x22) : Card; }
                bool wl = prof == "wlasny"; slZ.Visibility = rowZ.Visibility = wl && st.ZegarMax > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (st.ZegarMax > 0) tZop.Text = "Teraz: " + Nv.Teraz + (Nv.Powod_.Length > 0 ? " – " + Nv.Powod_ : "") + ". Limit zegara: " + (prof == "auto" ? "zmienia się co sekundę" : Nv.Cel(s, Nv.Biezacy ?? prof, st.ZegarMax) is double c && c > 0 ? c.ToString("0") + " MHz" : "brak") + " (karta fabrycznie do " + st.ZegarMax.ToString("0") + " MHz)." + (wl ? " Suwak: " + slZ.Value.ToString("0") + " MHz – kliknij Ustaw." : "")
                    + (!Silnik.Admin() ? " Zmiany wymagają zgody administratora (🔑)." : "");
                if (Nv.Blad.Length > 0) { tZw.Foreground = Czerwony; tZw.Text = "Nie ustawiono: " + Nv.Blad + "."; }
                tTc.Text = "Karta najwyżej " + slT.Value.ToString("0") + " °C – powyżej Auto zwalnia, wentylator ciszej (teraz " + F(st.Temp, "0", " °C") + ").";
                Wykres();
                var apps = Nv.Apps(s); var zp = Nv.AppGet(s, Nv.Prog); var nz = Nv.Nauczone(s, Nv.Prog);
                tAp.Text = Nv.Prog.Length == 0 ? "Uruchom program (grę), wróć tutaj i wybierz dla niego profil." : "Ostatni program: " + Nv.Prog + " – " + (zp != null ? "zapamiętany: " + Nv.Nazwa_(zp) : "bez zapamiętanego profilu (Auto do pełnej mocy)") + ".";
                var sb = new System.Text.StringBuilder(); foreach (var kv in apps) sb.Append((sb.Length > 0 ? " · " : "Zapamiętane: ") + kv.Key + " – " + Nv.Nazwa_(kv.Value)); tApL.Text = sb.ToString() + (nz > 0 ? (sb.Length > 0 ? "\n" : "") + "🧠 Auto nauczył się dla " + Nv.Prog + ": ok. " + nz.ToString("0") + " MHz – przy następnym uruchomieniu zaczyna od razu od tego zegara." : "");
                if (st.LimitMin > 0) tWop.Text = "Wybrane: " + slW.Value.ToString("0") + " W (teraz " + F(st.Limit, "0", " W") + ", fabrycznie " + F(st.LimitDom, "0", " W") + ", zakres karty " + slW.Minimum.ToString("0") + "–" + slW.Maximum.ToString("0") + " W).";
            }
            odsw = Odczytaj; Odczytaj();
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (a, e) => Odczytaj(); tm.Start();
            gpuWin.Closed += (a, e) => { tm.Stop(); gpuWin = null; };
            gpuWin.Content = root; gpuWin.Show();
        }
    }
}
