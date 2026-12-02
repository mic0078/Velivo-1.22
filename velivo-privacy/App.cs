using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Velivo;

namespace VelivoPrivacy
{
    // 🛡 Velivo Privacy - osobna aplikacja: pośrednik SOCKS5 dla telewizji Velivo (Velivo TV, Odtwarzacz). Włączona = znak w HKCU\Software\Velivo\Wspolne\privacy,
    // Velivo gra wtedy tylko przez localhost:41940 (program zamknięty albo pośrednik nie odpowiada = obraz staje, nic wprost z adresu domu).
    static class Program
    {
        const string Wspolne = @"Software\Velivo\Wspolne";
        internal static void Znak(bool wl) { try { using var k = Registry.CurrentUser.CreateSubKey(Wspolne); k.SetValue("privacy", wl ? "1" : "0"); } catch (Exception) { } }

        [STAThread]
        static void Main(string[] args)
        {
            using var one = new Mutex(true, @"Local\VelivoPrivacy", out bool first);
            if (!first) { try { EventWaitHandle.OpenExisting(@"Local\VelivoPrivacy.Pokaz").Set(); } catch (Exception) { } return; }
            try { Posrednik.Start(); } catch (Exception ex) { MessageBox.Show("Port " + Posrednik.Port + " jest zajęty – Velivo Privacy nie może działać.\n" + ex.Message, "Velivo Privacy"); return; }
            try { using var k = Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Programy\VelivoPrivacy"); k.SetValue("Exe", Environment.ProcessPath); k.SetValue("Nazwa", "Velivo Privacy"); k.SetValue("Wersja", "1.24"); } catch (Exception) { }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var okno = new Okno();
            var pokaz = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoPrivacy.Pokaz");
            new Thread(() => { while (true) { pokaz.WaitOne(); app.Dispatcher.BeginInvoke(new Action(okno.Pokaz)); } }) { IsBackground = true }.Start();
            var ikona = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = "Velivo Privacy", Visible = true };
            ikona.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) okno.Pokaz(); };
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Otwórz", null, (s, e) => okno.Pokaz());
            menu.Items.Add("Zamknij (telewizja przez pośrednika stanie; VPN działa dalej)", null, (s, e) => { ikona.Visible = false; app.Shutdown(); });
            ikona.ContextMenuStrip = menu;
            if (!args.Contains("--zasobnik")) okno.Pokaz();
            app.Run();
        }
    }

    sealed class Okno : Window
    {
        readonly TextBox adres = new TextBox(); readonly TextBlock stan = new TextBlock(), wynik = new TextBlock(), ruch = new TextBlock();
        readonly CheckBox wl = new CheckBox(), dom = new CheckBox();
        Border vpnBtn;
        readonly WrapPanel lok = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };

        void Lokalizacje()
        {
            lok.Children.Clear(); var akt = Vpn.Aktywna;
            foreach (var n0 in Vpn.Lokalizacje)
            {
                var n = n0; Border b = null;
                b = Przycisk((n == akt ? "📍 " : "") + n, async () =>
                {
                    if (n == Vpn.Aktywna && Vpn.Dziala) return;
                    Action<string> pp = t => Dispatcher.Invoke(() => wynik.Text = t);
                    try { wynik.Text = await Vpn.Wybierz(n, pp); } catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
                    Lokalizacje();
                });
                b.Margin = new Thickness(0, 0, 8, 8);
                if (n == akt) { b.Background = VelivoTlo.Zaznaczone; b.MouseLeave += (s, e) => b.Background = VelivoTlo.Zaznaczone; }
                b.MouseRightButtonUp += (s, e) => { if (n != Vpn.Aktywna && MessageBox.Show(this, "Usunąć lokalizację „" + n + "”?", "Velivo Privacy", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { Vpn.Usun(n); Lokalizacje(); } };
                lok.Children.Add(b);
            }
            if (lok.Children.Count == 0) lok.Children.Add(T("(brak – kliknij „✨ Utwórz darmowy VPN” albo „📄 Wczytaj plik .conf”)", 13, VelivoTlo.Szary));
        }

        static TextBlock T(string t, double r = 14, Brush k = null) => new TextBlock { Text = t, FontSize = r, Foreground = k ?? VelivoTlo.Tekst, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        static Border Przycisk(string t, Action a)
        {
            var b = new Border { Background = VelivoTlo.Karta, BorderBrush = VelivoTlo.Linia, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0), Cursor = System.Windows.Input.Cursors.Hand, Child = T(t, 14) };
            ((TextBlock)b.Child).Margin = new Thickness(0);
            b.MouseEnter += (s, e) => b.Background = VelivoTlo.Najechane; b.MouseLeave += (s, e) => b.Background = VelivoTlo.Karta;
            b.MouseLeftButtonUp += (s, e) => a();
            return b;
        }

        internal Okno()
        {
            Title = "Velivo Privacy"; Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.CanMinimize; Background = VelivoTlo.Tlo(); WindowStartupLocation = WindowStartupLocation.CenterScreen;
            try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "privacy.ico"))); } catch (Exception) { }
            var p = new StackPanel { Margin = new Thickness(18) };
            p.Children.Add(T("🛡 Velivo Privacy", 22));
            p.Children.Add(T("Telewizja Velivo (Velivo TV, Odtwarzacz) idzie przez Twojego pośrednika SOCKS5 – dostawca widzi adres pośrednika, nie Twój domowy. Reszta internetu bez zmian. Gdy pośrednik nie odpowiada albo ten program jest zamknięty – obraz staje, nic nie idzie z Twojego adresu.", 13, VelivoTlo.Szary));
            p.Children.Add(T("Pośrednik (SOCKS5): host:port albo login:hasło@host:port", 13));
            adres.Text = Posrednik.Adres ?? ""; adres.FontSize = 15; adres.Padding = new Thickness(6); adres.Background = VelivoTlo.Pole; adres.Foreground = VelivoTlo.Tekst; adres.CaretBrush = VelivoTlo.Tekst; adres.BorderBrush = VelivoTlo.Linia; adres.Margin = new Thickness(0, 0, 0, 10);
            p.Children.Add(adres);
            wl.Content = T("Telewizja przez pośrednika (włączone)", 14); ((TextBlock)wl.Content).Margin = new Thickness(0); wl.Foreground = VelivoTlo.Tekst; wl.IsChecked = Posrednik.Wlaczona; wl.Margin = new Thickness(0, 0, 0, 12);
            p.Children.Add(wl);
            p.Children.Add(T("🌍 Cały komputer (VPN)", 18));
            p.Children.Add(T("Każdy program i Windows pod adresem VPN – w domu i poza nim. „✨ Utwórz darmowy VPN” – program sam zakłada darmowe połączenie Cloudflare WARP (bez opłat i e-maila). Albo wczytaj plik .conf (WireGuard) z innego VPN.", 13, VelivoTlo.Szary));
            dom.Content = T("Sieć domowa wprost (NUCBOX, synchronizacja, drukarka)", 14); ((TextBlock)dom.Content).Margin = new Thickness(0); dom.Foreground = VelivoTlo.Tekst; dom.IsChecked = true; dom.Margin = new Thickness(0, 0, 0, 10);
            p.Children.Add(dom);
            var tvd = new CheckBox { Content = T("📺 Dostawca telewizji widzi adres domu (jak reszta domowników) – reszta internetu ukryta", 14), Foreground = VelivoTlo.Tekst, IsChecked = Vpn.TvDom, Margin = new Thickness(0, 0, 0, 10) };
            ((TextBlock)tvd.Content).Margin = new Thickness(0);
            tvd.Click += (s, e) => { Vpn.TvDom = tvd.IsChecked == true; wynik.Text = Vpn.Dziala ? "Zmiana zadziała po ponownym włączeniu VPN (Wyłącz → Włącz)." : "Zapisane."; };
            p.Children.Add(tvd);
            var rv = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            rv.Children.Add(Przycisk("✨ Utwórz darmowy VPN", async () =>
            {
                Action<string> pp = t => Dispatcher.Invoke(() => wynik.Text = t);
                try { var w = await Vpn.Utworz(dom.IsChecked == true, pp); Lokalizacje(); wynik.Text = w.StartsWith("✅") ? await Vpn.Wlacz(pp) : w; } catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            }));
            rv.Children.Add(Przycisk("📄 Wczytaj plik .conf", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = "WireGuard (*.conf)|*.conf" };
                if (d.ShowDialog(this) == true) try { wynik.Text = Vpn.Wczytaj(d.FileName, dom.IsChecked == true); Lokalizacje(); } catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            }));
            rv.Children.Add(vpnBtn = Przycisk("🟢 Włącz VPN", async () =>
            {
                Action<string> pp = t => Dispatcher.Invoke(() => wynik.Text = t);
                try { wynik.Text = Vpn.Dziala ? await Vpn.Wylacz(pp) : await Vpn.Wlacz(pp); } catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            }));
            p.Children.Add(rv);
            p.Children.Add(T("🗺 Lokalizacja VPN – kliknij, żeby przełączyć (prawy przycisk: usuń). Kraj zależy od pliku: WARP = najbliższy, inne kraje – plik .conf z VPN w tym kraju.", 13, VelivoTlo.Szary));
            p.Children.Add(lok);
            Lokalizacje();
            var rz = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            rz.Children.Add(Przycisk("💾 Zapisz", Zapisz));
            rz.Children.Add(Przycisk("🔎 Sprawdź, co widzi dostawca", async () => { wynik.Text = "Sprawdzam…"; wynik.Text = await Posrednik.Sprawdz(adres.Text.Trim()); }));
            p.Children.Add(rz);
            wynik.Foreground = VelivoTlo.Tekst; wynik.TextWrapping = TextWrapping.Wrap; wynik.Margin = new Thickness(0, 0, 0, 10); p.Children.Add(wynik);
            stan.FontSize = 15; stan.Margin = new Thickness(0, 0, 0, 6); p.Children.Add(stan);
            ruch.Foreground = VelivoTlo.Szary; ruch.TextWrapping = TextWrapping.Wrap; p.Children.Add(ruch);
            Content = p;
            var zegar = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            zegar.Tick += (s, e) => Odswiez(); zegar.Start(); Odswiez();
            Closing += (s, e) => { e.Cancel = true; Hide(); };   // zamknięcie okna = program dalej przy zegarze (telewizja gra)
        }

        void Zapisz()
        {
            var a = adres.Text.Trim();
            if (a.Length > 0) try { Posrednik.Uri(a, out _); } catch (Exception) { wynik.Text = "❌ Nieprawidłowy adres – wpisz np. 1.2.3.4:1080"; return; }
            Posrednik.Adres = a;
            bool on = wl.IsChecked == true && a.Length > 0; wl.IsChecked = on;
            Program.Znak(on);
            wynik.Text = on ? "✅ Zapisane – telewizja Velivo idzie przez pośrednika. Przełącz kanał, żeby zadziałało od razu." : "Zapisane – telewizja Velivo idzie wprost (dostawca widzi adres domu).";
        }

        void Odswiez()
        {
            bool on = wl.IsChecked == true && Posrednik.Wlaczona;
            bool v = Vpn.Dziala;
            ((TextBlock)vpnBtn.Child).Text = v ? "⚪ Wyłącz VPN" : "🟢 Włącz VPN";
            stan.Text = (v ? "🟢 VPN włączony – cały komputer ukryty\n" : Vpn.MaConf ? "⚪ VPN wyłączony\n" : "⚪ VPN: brak pliku .conf\n") + (on ? "🟢 Włączone – dostawca nie widzi Twojego adresu" : "⚪ Telewizja przez pośrednika: wyłączone");
            stan.Foreground = on || v ? new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x97)) : VelivoTlo.Szary;
            ruch.Text = "Przesłane przez pośrednika: " + (Interlocked.Read(ref Posrednik.Bajty) / 1048576.0).ToString("0.0") + " MB" + (Posrednik.Ostatni.Length > 0 ? "\nOstatnio: " + Posrednik.Ostatni : "");
        }

        internal void Pokaz() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    }
}
