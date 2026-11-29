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
            var lg = T("", 11.5, Dim); lg.Inlines.Add(new System.Windows.Documents.Run("━ zegar ") { Foreground = B(0x7C, 0x9C, 0xFF) }); lg.Inlines.Add(new System.Windows.Documents.Run("━ temperatura ") { Foreground = B(0xFB, 0x92, 0x3C) }); lg.Inlines.Add(new System.Windows.Documents.Run("━ pobór mocy") { Foreground = Zielony }); wk.Children.Add(lg);
            var cv = new System.Windows.Controls.Canvas { Height = 70, ClipToBounds = true, Margin = new Thickness(0, 4, 0, 0) }; wk.Children.Add(cv);
            System.Windows.Shapes.Polyline Lin(Brush c) { var l = new System.Windows.Shapes.Polyline { Stroke = c, StrokeThickness = 1.4 }; cv.Children.Add(l); return l; }
            var lZ = Lin(B(0x7C, 0x9C, 0xFF)); var lT = Lin(B(0xFB, 0x92, 0x3C)); var lM = Lin(Zielony);
            void Wykres()
            {
                double w = cv.ActualWidth; if (w <= 0) return;
                void R(System.Windows.Shapes.Polyline l, double[] h, double mx) { var pts = new PointCollection(Nv.HN); for (int i = 0; i < Nv.HN; i++) pts.Add(new Point(i * w / (Nv.HN - 1), 69 - 67 * Math.Min(1, h[(Nv.HPos + i) % Nv.HN] / mx))); l.Points = pts; }
                double mz = 1, mm = 1; foreach (var v in Nv.HZeg) mz = Math.Max(mz, v); foreach (var v in Nv.HMoc) mm = Math.Max(mm, v);
                R(lZ, Nv.HZeg, mz); R(lT, Nv.HTemp, 100); R(lM, Nv.HMoc, mm);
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
