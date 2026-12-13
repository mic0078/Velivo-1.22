using System;
using System.Collections.Generic;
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
            gpuWin = new Window { Title = Tr("Velivo Procesor – karta graficzna"), Width = 680, SizeToContent = SizeToContent.Height, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = win.IsVisible ? win : null, Icon = win.Icon, ResizeMode = ResizeMode.NoResize };
            var root = new StackPanel { Margin = new Thickness(14) };
            root.Children.Add(T(Tr("🎮 Karta graficzna"), 18, Fg, FontWeights.SemiBold));
            if (!Nv.Otworz())
            {   // 🎮 każda inna karta (AMD, Intel, grafika w procesorze): odczyt z Windows, sterowanie słowami - co robi Velivo, a czego się nie da
                root.Children.Add(T((GpuWin.Nazwa.Length > 0 ? GpuWin.Nazwa : Tr("Karta graficzna")) + Tr(" · odczyt z Windows (to samo co w Menedżerze zadań)"), 12, Dim));
                var u1 = new Kafelki(3); root.Children.Add(u1.Panel); var uU = u1.Add(Tr("UŻYCIE (GRAFIKA)")); var uW = u1.Add(Tr("DEKODOWANIE WIDEO")); var uT = u1.Add(Tr("TEMPERATURA"));
                var u2 = new Kafelki(2); root.Children.Add(u2.Panel); var uD = u2.Add(Tr("PAMIĘĆ KARTY – UŻYWANE Z PRZYDZIELONEJ")); var uS = u2.Add(Tr("POŻYCZONA Z RAM – UŻYWANE Z MOŻLIWEJ"));
                var opis = T("", 12.5, Fg); root.Children.Add(Box(opis));
                opis.Text = GpuWin.Apu
                    ? (s.AmdE != null ? Tr("🔗 Grafika w procesorze: grafika i rdzenie dzielą jeden budżet mocy całego układu. Velivo Procesor ustawia moc całego układu (Auto), a podział między grafikę i rdzenie robi sam procesor. Gdy grafika pracuje (gra, film), Auto nie schodzi do Cichego – cały układ ma pełny budżet.")
                                      : Tr("🔗 Grafika w procesorze: grafika i rdzenie dzielą moc i chłodzenie procesora – tryby Velivo Procesor (Cichy / Zrównoważony / Turbo) działają na oba naraz. Gdy grafika pracuje, Auto nie schodzi do Cichego."))
                    : Tr("Sterowanie mocą i zegarem tej karty: jeszcze nie ma (dziś tylko karty NVIDIA). Karty AMD Radeon mają oficjalną bibliotekę producenta – do dodania, gdy będzie karta do sprawdzenia.");
                root.Children.Add(T(Tr("Pamięć: ile karta teraz używa z przydzielonej (przy grafice w procesorze – ustawienie BIOS, np. 4 GB) oraz ile pożyczyła z RAM (Windows pozwala do połowy RAM). Temperatura pokazuje się, gdy sterownik karty ją podaje."), 11.5, Dim));
                void Uni()
                {
                    var p = ost; string F(double v, string f, string j) => v >= 0 ? v.ToString(f) + j : "–";
                    uU.Text = F(p.Gpu, "0", " %"); uW.Text = F(p.GpuWideo, "0", " %"); var t = GpuWin.Temp(); uT.Text = F(t, "0", " °C");
                    string Z(double mb, double max) => mb < 0 ? "–" : (mb / 1024).ToString("0.0") + (max > 0 ? Tr(" z ") + (max / 1024).ToString("0.0") : "") + " GB";
                    uD.Text = Z(p.GpuDedMB, GpuWin.PamiecMB); uS.Text = Z(p.GpuWspMB, GpuWin.WspolnaMaxMB);
                }
                Uni(); var ut = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; ut.Tick += (a, e) => Uni(); ut.Start();
                gpuWin.Content = root; gpuWin.Closed += (a, e) => { ut.Stop(); gpuWin = null; }; gpuWin.Show(); return;
            }
            root.Children.Add(T(Nv.Nazwa + Tr(" · odczyt z oficjalnej biblioteki sterownika NVIDIA"), 12, Dim));
            var k1 = new Kafelki(3); root.Children.Add(k1.Panel);
            var tU = k1.Add(Tr("UŻYCIE")); var tT = k1.Add(Tr("TEMPERATURA")); var tM = k1.Add(Tr("POBÓR MOCY"));
            var k2 = new Kafelki(3); root.Children.Add(k2.Panel);
            var tZ = k2.Add(Tr("ZEGAR")); var tZp = k2.Add(Tr("ZEGAR PAMIĘCI")); var tP = k2.Add(Tr("PAMIĘĆ KARTY"));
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
            void Wynik(TextBlock t, string r, string ok) { t.Foreground = r.Length == 0 ? Zielony : Czerwony; t.Text = r.Length == 0 ? "✓ " + ok : Tr("Nie ustawiono: ") + r + "."; }
            Action odsw = null;   // przyciski powyżej Odczytaj - wołają ją przez to pole
            var slZ = Sekcja(Tr("🎛 Profil karty"), out var tZop, out var tZw, out var rowZ, out _); slZ.TickFrequency = 15;
            var pr = new Grid { Margin = new Thickness(-4, 6, -4, 0) }; var pb = new Border[Nv.Profile.Length];
            ((StackPanel)tZop.Parent).Children.Insert(1, pr);
            for (int i = 0; i < Nv.Profile.Length; i++)
            {
                var (key, nazwa, czesc) = Nv.Profile[i]; pr.ColumnDefinitions.Add(new ColumnDefinition());
                var b = Box(T(nazwa, 12, Fg, FontWeights.SemiBold)); b.Margin = new Thickness(3); ((TextBlock)b.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)b.Child).TextWrapping = TextWrapping.NoWrap; b.Cursor = System.Windows.Input.Cursors.Hand; b.Padding = new Thickness(2, 8, 2, 8);
                b.ToolTip = key == "auto" ? Tr("Steruje na bieżąco co sekundę: program potrzebuje mocy – zegar w górę od razu, karta ma zapas – w dół; gorąca karta – wolniej. Zapamiętany profil programu = najwyżej tyle.") : key == "wlasny" ? Tr("Własny limit zegara z suwaka") : key == "wydajny" ? Tr("Bez limitu – pełna moc karty") : Tr("Karta najwyżej ") + (czesc * 100).ToString("0") + Tr(" % zegara maksymalnego");
                b.MouseLeftButtonUp += (a2, e2) => { s.Put("gpu-profil", key); tZw.Text = ""; odsw(); };
                Grid.SetColumn(b, i); pr.Children.Add(b); pb[i] = b;
            }
            rowZ.Children.Add(Btn(Tr("Ustaw"), () => { s.Put("gpu-zegar-mhz", slZ.Value.ToString(ci)); s.Put("gpu-profil", "wlasny"); tZw.Foreground = Zielony; tZw.Text = Tr("✓ Własny: najwyżej ") + slZ.Value.ToString("0") + " MHz."; }, Tr("Własny profil: karta nie przekroczy wybranego zegara")));
            // 🌡 Auto: docelowa temperatura i 🔗 karta razem z procesorem
            var au = new StackPanel(); root.Children.Add(Box(au));
            au.Children.Add(T(Tr("🌡 Auto – temperatura i procesor"), 13.5, Fg, FontWeights.SemiBold));
            var tTc = T("", 12, Dim); au.Children.Add(tTc);
            var slT = new Slider { Minimum = 55, Maximum = 87, Value = s.GetD("gpu-temp", 80), IsSnapToTickEnabled = true, TickFrequency = 1, Margin = new Thickness(0, 6, 0, 2), ToolTip = Tr("Auto nie pozwoli karcie przekroczyć tej temperatury – niżej = ciszej, trochę mniej klatek") };
            slT.ValueChanged += (a2, e2) => { s.Put("gpu-temp", slT.Value.ToString(ci)); odsw?.Invoke(); }; au.Children.Add(slT);
            var cbP = new CheckBox { Content = T(Tr("🔗 Karta i procesor dzielą chłodzenie: gdy procesor jest w trybie 🌙 Cichy albo laptop na baterii – karta też najwyżej jak 🌙 Cichy; gdy procesor w Turbo potrzebuje mocy, a karta ma zapas – karta zwalnia i oddaje mu chłodzenie"), 12, Fg), IsChecked = s.Get("gpu-z-procesorem", "1") == "1", Margin = new Thickness(0, 4, 0, 0) };
            cbP.Click += (a2, e2) => { s.Put("gpu-z-procesorem", cbP.IsChecked == true ? "1" : "0"); odsw?.Invoke(); }; au.Children.Add(cbP);
            // 📈 wykres z ostatnich 5 minut
            var wk = new StackPanel(); root.Children.Add(Box(wk));
            var tyt = GpuTytul(); wk.Children.Add(tyt);
            var cv = new Canvas { Height = 150, ClipToBounds = true, Margin = new Thickness(0, 6, 0, 0) }; wk.Children.Add(cv);
            double hoverX = -1;   // kursor nad wykresem (−1 = nie)
            cv.Background = Brushes.Transparent;   // zdarzenia myszy także nad pustym miejscem
            cv.MouseMove += (a2, e2) => { hoverX = e2.GetPosition(cv).X; Wykres(); };
            cv.MouseLeave += (a2, e2) => { hoverX = -1; Wykres(); };
            void Wykres() => RysujGpu(cv, hoverX);

            // zapamiętany profil programu (dla Auto)
            var ap = new StackPanel(); root.Children.Add(Box(ap));
            ap.Children.Add(T(Tr("🧠 Profil dla programu (Auto nie przekroczy go)"), 13.5, Fg, FontWeights.SemiBold));
            var tAp = T("", 12, Dim); ap.Children.Add(tAp);
            var apRow = new StackPanel { Orientation = Orientation.Horizontal }; ap.Children.Add(apRow);
            foreach (var (key, nazwa, _) in Nv.Profile) if (key != "auto" && key != "wlasny") { var k0 = key; apRow.Children.Add(Btn(nazwa, () => { if (Nv.Prog.Length > 0) Nv.AppSet(s, Nv.Prog, k0); odsw(); }, Tr("Zapamiętaj ten profil dla ostatnio używanego programu"))); }
            apRow.Children.Add(Btn(Tr("Zapomnij"), () => { if (Nv.Prog.Length > 0) { Nv.AppSet(s, Nv.Prog, null); Nv.Zapomnij(s, Nv.Prog); } odsw(); }, Tr("Usuwa zapamiętany profil i nauczony zegar tego programu – Auto uczy się od nowa")));
            var tApL = T("", 12, Dim); ap.Children.Add(tApL);
            var slW = Sekcja(Tr("⚡ Limit mocy karty"), out var tWop, out var tWw, out var rowW, out var ramkaW); slW.TickFrequency = 1;
            rowW.Children.Add(Btn(Tr("Ustaw"), () => { var r = Nv.UstawLimit(slW.Value); if (r.Length == 0) s.Put("gpu-limit-w", slW.Value.ToString(ci)); Wynik(tWw, r, Tr("Ustawiono ") + slW.Value.ToString("0") + Tr(" W – program ustawia go znowu po ponownym uruchomieniu komputera.")); }, Tr("Ustawia wybrany limit mocy karty")));
            rowW.Children.Add(Btn(Tr("Fabryczny"), () => { var d = Nv.Odczyt().LimitDom; if (d <= 0) return; var r = Nv.UstawLimit(d); if (r.Length == 0) s.Put("gpu-limit-w", ""); Wynik(tWw, r, Tr("Przywrócono limit fabryczny.")); }, Tr("Przywraca limit mocy ustawiony przez producenta")));
            if (!Silnik.Admin()) rowZ.Children.Add(Btn(Tr("🔑 Zgoda administratora"), Program.ZadanieUtworz, Tr("Zmiana ustawień karty wymaga uprawnień administratora (jedno „Tak”)")));
            root.Children.Add(T(Tr("Niższy limit = chłodniejsza i cichsza karta, trochę mniej klatek. Pamięci karty nie da się dołożyć z RAM-u (Windows sam pożycza RAM, gdy brakuje – w Menedżerze zadań „Udostępniona pamięć GPU”)."), 11.5, Dim));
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
                    else { pr.Visibility = Visibility.Collapsed; tZop.Text = Tr("Sterownik nie podaje zegara tej karty – profili nie da się ustawić."); }
                    if (st.LimitMin > 0) { slW.Minimum = Math.Ceiling(st.LimitMin); slW.Maximum = Math.Floor(st.LimitMax); slW.Value = Math.Round(st.Limit); }
                    else ramkaW.Visibility = Visibility.Collapsed;   // laptopy: limit mocy zablokowany przez producenta - sekcji nie ma
                }
                var prof = Nv.Profil(s);
                for (int i = 0; i < pb.Length; i++) { bool on = Nv.Profile[i].Key == prof; pb[i].BorderBrush = on ? Zielony : Line; pb[i].Background = on ? B(0x16, 0x2B, 0x22) : Card; }
                bool wl = prof == "wlasny"; slZ.Visibility = rowZ.Visibility = wl && st.ZegarMax > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (st.ZegarMax > 0)
                {   // trzy linie: co jest wybrane, co Auto teraz robi i dlaczego, na czym karta naprawdę pracuje
                    double lim = prof == "auto" ? (Nv.AutoMhz >= st.ZegarMax ? 0 : Nv.AutoMhz) : Nv.Cel(s, Nv.Biezacy ?? prof, st.ZegarMax);
                    tZop.Text = Tr("Wybrane: ") + Nv.Nazwa_(prof) + (wl ? Tr(" (suwak: ") + slZ.Value.ToString("0") + Tr(" MHz – kliknij Ustaw)") : "")
                        + (prof == "auto" && Nv.Powod_.Length > 0 ? Tr("\nCo robi Auto: ") + Nv.Powod_ : "")
                        + Tr("\nKarta może najwyżej: ") + (lim > 0 ? lim.ToString("0") + " MHz" : Tr("pełna moc")) + Tr(" (fabrycznie do ") + st.ZegarMax.ToString("0") + Tr(" MHz) · pracuje teraz na ") + F(st.Zegar, "0", " MHz")
                        + (lim > 0 && st.Zegar >= 0 && st.Zegar < lim - 100 ? Tr(" – niżej niż limit, bo nie potrzebuje więcej") : "")
                        + (!Silnik.Admin() ? Tr("\nZmiany wymagają zgody administratora (🔑).") : "");
                }
                if (Nv.Blad.Length > 0) { tZw.Foreground = Czerwony; tZw.Text = Tr("Nie ustawiono: ") + Nv.Blad + "."; }
                tTc.Text = Tr("Karta najwyżej ") + slT.Value.ToString("0") + Tr(" °C – powyżej Auto zwalnia, wentylator ciszej (teraz ") + F(st.Temp, "0", " °C") + ").";
                Wykres();
                var apps = Nv.Apps(s); var zp = Nv.AppGet(s, Nv.Prog); var nz = Nv.Nauczone(s, Nv.Prog);
                tAp.Text = Nv.Prog.Length == 0 ? Tr("Uruchom program (grę), wróć tutaj i wybierz dla niego profil.") : Tr("Ostatni program: ") + Nv.Prog + " – " + (zp != null ? Tr("zapamiętany: ") + Nv.Nazwa_(zp) : Tr("bez zapamiętanego profilu (Auto do pełnej mocy)")) + ".";
                var sb = new System.Text.StringBuilder(); foreach (var kv in apps) sb.Append((sb.Length > 0 ? " · " : Tr("Zapamiętane: ")) + kv.Key + " – " + Nv.Nazwa_(kv.Value)); tApL.Text = sb.ToString() + (nz > 0 ? (sb.Length > 0 ? "\n" : "") + Tr("🧠 Auto nauczył się dla ") + Nv.Prog + Tr(": ok. ") + nz.ToString("0") + Tr(" MHz – przy następnym uruchomieniu zaczyna od razu od tego zegara.") : "");
                if (st.LimitMin > 0) tWop.Text = Tr("Wybrane: ") + slW.Value.ToString("0") + Tr(" W (teraz ") + F(st.Limit, "0", " W") + Tr(", fabrycznie ") + F(st.LimitDom, "0", " W") + Tr(", zakres karty ") + slW.Minimum.ToString("0") + "–" + slW.Maximum.ToString("0") + " W).";
            }
            odsw = Odczytaj; Odczytaj();
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (a, e) => Odczytaj(); tm.Start();
            gpuWin.Closed += (a, e) => { tm.Stop(); gpuWin = null; };
            gpuWin.Content = root; gpuWin.Show();
        }

        // 📈 wykres karty z ostatnich 5 minut (makieta-procesor-wykres-karty.html, wariant B): okno karty i widżet na pulpicie
        static readonly Brush GzZ = B(0x7C, 0x9C, 0xFF), GzT = B(0xFB, 0x92, 0x3C);
        TextBlock GpuTytul()
        {
            Brush cZ = GzZ, cT = GzT, cM = Zielony;
            var tyt = T("", 13.5, Fg, FontWeights.SemiBold); tyt.Inlines.Add(new System.Windows.Documents.Run(Tr("📈 Ostatnie 5 minut ")));
            foreach (var (n, c) in new[] { (Tr("━ zegar"), cZ), (Tr("━ temperatura"), cT), (Tr("━ pobór mocy"), cM) }) { tyt.Inlines.Add(new System.Windows.Documents.Run(" " + n) { Foreground = c, FontSize = 12 }); }
            tyt.Inlines.Add(new System.Windows.Documents.Run(Tr("   lewa oś: °C i W, prawa: MHz · najedź kursorem – wartości")) { Foreground = Dim, FontSize = 11, FontWeight = FontWeights.Normal });
            return tyt;
        }
        void RysujGpu(Canvas cv, double hoverX, bool mini = false)
        {
            Brush cZ = GzZ, cT = GzT, cM = Zielony;
            double W = cv.ActualWidth; if (W <= 0) return; cv.Children.Clear();
            double x0 = mini ? 22 : 30, y0 = mini ? 5 : 6, h = mini ? 86 : 118; double w = W - x0 - (mini ? 30 : 46); int n = Math.Min(Nv.HIle, Nv.HN);
            double zmax = Math.Max(1000, Math.Ceiling((Nv.Ost?.ZegarMax > 0 ? Nv.Ost.ZegarMax : 2000) / 100) * 100), zmin = 300;
            bool osie = false;   // widżet: tylko liczby osi po lewej i prawej
            TextBlock Napis(string t, Brush c, double x, double y, bool prawo = false, double size = 10, bool gr = false) { var b = T(t, mini ? 8.5 : size, c, gr ? FontWeights.SemiBold : FontWeights.Normal); b.TextWrapping = TextWrapping.NoWrap; b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(b, prawo ? x - b.DesiredSize.Width : x); Canvas.SetTop(b, y - b.DesiredSize.Height / 2); if (!mini || osie) cv.Children.Add(b); return b; }
            void Kreska(double xa, double ya, double xb, double yb) => cv.Children.Add(new System.Windows.Shapes.Line { X1 = xa, Y1 = ya, X2 = xb, Y2 = yb, Stroke = B(0x20, 0x28, 0x38), StrokeThickness = 1 });
            osie = true; for (int k = 0; k <= 4; k++) { double y = y0 + k * h / 4; Kreska(x0, y, x0 + w, y); Napis((100 - k * 25).ToString(), Dim, x0 - 4, y, true); Napis((zmax - k * (zmax - zmin) / 4).ToString("0"), Dim, x0 + w + 4, y); } osie = false;
            for (int k = 0; k <= 5; k++) { double x = x0 + k * w / 5; if (k > 0 && k < 5) Kreska(x, y0, x, y0 + h); var o = Napis(k == 5 ? Tr("teraz") : "−" + (5 - k) + " min", Dim, x, y0 + h + 12); Canvas.SetLeft(o, x - (k == 0 ? 0 : k == 5 ? o.DesiredSize.Width : o.DesiredSize.Width / 2)); }
            if (n == 0) { if (mini) InfoMini(cv, null, 0); return; }
            double V(double[] a, int i) => a[(Nv.HPos - n + i + Nv.HN * 2) % Nv.HN];   // i = 0 … n-1, najstarszy pierwszy
            double X(int i) => x0 + w - (n - 1 - i) * w / (Nv.HN - 1);   // „teraz” zawsze przy prawej krawędzi
            double Y(double v, double lo, double hi) => y0 + h - h * Math.Max(0, Math.Min(1, (v - lo) / (hi - lo)));
            void Linia(double[] a, Brush c, double lo, double hi) { var pts = new PointCollection(n); for (int i = 0; i < n; i++) pts.Add(new Point(X(i), Y(V(a, i), lo, hi))); cv.Children.Add(new System.Windows.Shapes.Polyline { Points = pts, Stroke = c, StrokeThickness = 1.5 }); }
            Linia(Nv.HZeg, cZ, zmin, zmax); Linia(Nv.HTemp, cT, 0, 100); Linia(Nv.HMoc, cM, 0, 100);
            // 🖱 wartości tylko po najechaniu kursorem: pionowa linia i okienko z liczbami z tamtej chwili
            if (hoverX < x0 || hoverX > x0 + w) { if (mini) InfoMini(cv, null, 0); return; }
            int hi = (int)Math.Round((n - 1) - (x0 + w - hoverX) * (Nv.HN - 1) / w); if (hi < 0 || hi >= n) { if (mini) InfoMini(cv, null, 0); return; }
            double xk = X(hi); cv.Children.Add(new System.Windows.Shapes.Line { X1 = xk, X2 = xk, Y1 = y0, Y2 = y0 + h, Stroke = Fg, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 2 } });
            int sek = n - 1 - hi; var tb = T("", 12, Fg, FontWeights.SemiBold); tb.TextWrapping = TextWrapping.NoWrap;
            tb.Inlines.Add(new System.Windows.Documents.Run((sek == 0 ? Tr("teraz") : "−" + (sek / 60) + ":" + (sek % 60).ToString("00") + " min") + "\n") { Foreground = Dim, FontWeight = FontWeights.Normal });
            foreach (var (a, c, j) in new[] { (Nv.HZeg, cZ, " MHz"), (Nv.HTemp, cT, " °C"), (Nv.HMoc, cM, " W") }) { tb.Inlines.Add(new System.Windows.Documents.Run("● ") { Foreground = c }); tb.Inlines.Add(new System.Windows.Documents.Run(V(a, hi).ToString("0") + j + (j == " W" ? "" : "\n"))); }
            var bx = new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 3, 7, 4), Child = tb };
            bx.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (mini) { InfoMini(cv, bx, xk); return; }
            Canvas.SetLeft(bx, xk + 10 + bx.DesiredSize.Width > x0 + w ? xk - 10 - bx.DesiredSize.Width : xk + 10); Canvas.SetTop(bx, y0 + 4); cv.Children.Add(bx);
        }
    }
}
