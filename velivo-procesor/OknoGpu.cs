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
            // limit mocy
            var lim = new StackPanel(); root.Children.Add(Box(lim));
            lim.Children.Add(T("⚡ Limit mocy karty", 13.5, Fg, FontWeights.SemiBold));
            var tLim = T("", 12, Dim); lim.Children.Add(tLim);
            var sl = new Slider { Margin = new Thickness(0, 6, 0, 0), IsSnapToTickEnabled = true, TickFrequency = 1, Visibility = Visibility.Collapsed }; lim.Children.Add(sl);
            var row = new StackPanel { Orientation = Orientation.Horizontal }; lim.Children.Add(row);
            var tWyn = T("", 12, Dim); lim.Children.Add(tWyn);
            void Zastosuj(double w, bool dom)
            {
                var r = Nv.UstawLimit(w);
                if (r.Length == 0) { s.Put("gpu-limit-w", dom ? "" : w.ToString(CultureInfo.InvariantCulture)); tWyn.Foreground = Zielony; tWyn.Text = dom ? "✓ Przywrócono limit fabryczny." : "✓ Ustawiono " + w.ToString("0") + " W – program ustawia go znowu po ponownym uruchomieniu komputera."; }
                else { tWyn.Foreground = Czerwony; tWyn.Text = "Nie ustawiono: " + r + "."; }
            }
            var bUst = Btn("Ustaw", () => Zastosuj(sl.Value, false), "Ustawia wybrany limit mocy karty");
            var bDom = Btn("Fabryczny", () => { var d = Nv.Odczyt().LimitDom; if (d > 0) Zastosuj(d, true); }, "Przywraca limit mocy ustawiony przez producenta");
            row.Children.Add(bUst); row.Children.Add(bDom);
            if (!Silnik.Admin()) row.Children.Add(Btn("🔑 Zgoda administratora", Program.ZadanieUtworz, "Zmiana limitu mocy wymaga uprawnień administratora (jedno „Tak”)"));
            root.Children.Add(T("Mniejszy limit = chłodniejsza i cichsza karta, trochę mniej klatek. Podkręcania zegarów i zwiększania pamięci karty nie ma – NVIDIA nie daje na to oficjalnej drogi, a pamięci karty nie da się dołożyć z RAM-u (Windows sam pożycza RAM, gdy brakuje – w Menedżerze zadań „Udostępniona pamięć GPU”).", 11.5, Dim));
            bool suwak = false;
            void Odczytaj()
            {
                var st = Nv.Odczyt();
                string F(double v, string f, string j) => v >= 0 ? v.ToString(f) + j : "–";
                tU.Text = F(st.Uzycie, "0", " %"); tT.Text = F(st.Temp, "0", " °C"); tM.Text = F(st.Moc, "0", " W");
                tZ.Text = F(st.Zegar, "0", " MHz"); tZp.Text = F(st.ZegarPam, "0", " MHz"); tP.Text = st.PamMax > 0 ? (st.PamUz / 1024).ToString("0.0") + " / " + (st.PamMax / 1024).ToString("0.0") + " GB" : "–";
                if (st.LimitMin > 0)
                {
                    if (!suwak) { suwak = true; sl.Minimum = Math.Ceiling(st.LimitMin); sl.Maximum = Math.Floor(st.LimitMax); sl.Value = Math.Round(st.Limit); sl.Visibility = Visibility.Visible; sl.ValueChanged += (a, e) => tLim.Text = "Wybrane: " + sl.Value.ToString("0") + " W (teraz " + Nv.Odczyt().Limit.ToString("0") + " W, zakres karty " + sl.Minimum.ToString("0") + "–" + sl.Maximum.ToString("0") + " W)"; }
                    if (!sl.IsMouseCaptureWithin) tLim.Text = "Teraz " + F(st.Limit, "0", " W") + " (fabrycznie " + F(st.LimitDom, "0", " W") + ", zakres karty " + sl.Minimum.ToString("0") + "–" + sl.Maximum.ToString("0") + " W). Przesuń suwak i kliknij Ustaw.";
                }
                else { tLim.Text = "Ta karta nie pozwala zmieniać limitu mocy (laptopy zwykle mają go zablokowanego przez producenta)." + (st.Limit > 0 ? " Teraz: " + st.Limit.ToString("0") + " W." : ""); bUst.Visibility = bDom.Visibility = Visibility.Collapsed; }
            }
            Odczytaj();
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (a, e) => Odczytaj(); tm.Start();
            gpuWin.Closed += (a, e) => { tm.Stop(); gpuWin = null; };
            gpuWin.Content = root; gpuWin.Show();
        }
    }
}
