using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace VelivoProcesor
{
    // 🎮 okno „Karta graficzna” (klik w kafelek KARTA GRAFICZNA): odczyt NVIDIA i limit mocy, gdy karta pozwala; odświeżane co sekundę tylko, gdy otwarte.
    sealed partial class Okno
    {
        Window gpuWin;

        void OknoGpu()
        {
            if (gpuWin != null) { gpuWin.Activate(); return; }
            gpuWin = new Window { Title = "Velivo Procesor – karta graficzna", Width = 560, SizeToContent = SizeToContent.Height, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = win.IsVisible ? win : null, Icon = win.Icon, ResizeMode = ResizeMode.NoResize };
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
            var slZ = Sekcja("🌙 Limit zegara karty", out var tZop, out var tZw, out var rowZ, out _); slZ.TickFrequency = 15;
            rowZ.Children.Add(Btn("Ustaw", () => { var r = Nv.UstawZegar(slZ.Value); if (r.Length == 0) s.Put("gpu-zegar-mhz", slZ.Value.ToString(ci)); Wynik(tZw, r, "Karta najwyżej " + slZ.Value.ToString("0") + " MHz – chłodniej i ciszej. Program ustawia to znowu po ponownym uruchomieniu komputera."); }, "Karta nie przekroczy wybranego zegara"));
            rowZ.Children.Add(Btn("Bez limitu", () => { var r = Nv.UstawZegar(0); if (r.Length == 0) s.Put("gpu-zegar-mhz", ""); Wynik(tZw, r, "Bez limitu zegara – karta pracuje jak fabrycznie."); }, "Usuwa limit zegara karty"));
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
                    else { slZ.Visibility = rowZ.Visibility = Visibility.Collapsed; tZop.Text = "Sterownik nie podaje zegara tej karty – limitu zegara nie da się ustawić."; }
                    if (st.LimitMin > 0) { slW.Minimum = Math.Ceiling(st.LimitMin); slW.Maximum = Math.Floor(st.LimitMax); slW.Value = Math.Round(st.Limit); }
                    else ramkaW.Visibility = Visibility.Collapsed;   // laptopy: limit mocy zablokowany przez producenta - sekcji nie ma
                }
                if (st.ZegarMax > 0) tZop.Text = "Wybrane: najwyżej " + slZ.Value.ToString("0") + " MHz (karta fabrycznie do " + st.ZegarMax.ToString("0") + " MHz, teraz " + F(st.Zegar, "0", " MHz") + "). Przesuń suwak i kliknij Ustaw.";
                if (st.LimitMin > 0) tWop.Text = "Wybrane: " + slW.Value.ToString("0") + " W (teraz " + F(st.Limit, "0", " W") + ", fabrycznie " + F(st.LimitDom, "0", " W") + ", zakres karty " + slW.Minimum.ToString("0") + "–" + slW.Maximum.ToString("0") + " W).";
            }
            Odczytaj();
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (a, e) => Odczytaj(); tm.Start();
            gpuWin.Closed += (a, e) => { tm.Stop(); gpuWin = null; };
            gpuWin.Content = root; gpuWin.Show();
        }
    }
}
