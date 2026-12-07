using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Velivo;

namespace VelivoPrivacy
{
    // 🛡 Velivo Privacy - całkowicie osobna aplikacja (własny instalator, własne dane, poza pakietem i Centrum Velivo): VPN WireGuard, Kill Switch,
    // a z wyboru użytkownika telewizja Velivo przez ten program (znak w HKCU\Software\Velivo\Wspolne\privacy - Odtwarzacz gra wtedy przez localhost:41935).
    static class Program
    {
        const string Wspolne = @"Software\Velivo\Wspolne";
        internal static void Znak(bool wl) { try { using var k = Registry.CurrentUser.CreateSubKey(Wspolne); k.SetValue("privacy", wl ? "1" : "0"); } catch (Exception) { } }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Contains("--ochrona")) { System.ServiceProcess.ServiceBase.Run(new OchronaUsluga()); return; }   // 🧱 Kill Switch: ta sama aplikacja jako usługa (bez okien)
            if (args.Length > 0 && (args[0] == "--zainstaluj" || args[0] == "--odinstaluj" || args[0] == "--odblokuj"))
            {
                bool zSkrotu = args[0] == "--odblokuj" && !Zarzadzanie.JestAdmin;   // menu Start „odblokuj internet” - wynik słowami (instalator i okno mają własne komunikaty)
                var kod = Zarzadzanie.Uruchom(args);
                if (zSkrotu) MessageBox.Show(kod == 0 ? "✅ Blokada Velivo Privacy zdjęta – internet działa bez Kill Switcha. Włączysz go znowu w oknie programu." : kod == 5 ? "Blokady nie zdjęto – Windows nie dostał zgody administratora." : "❌ Nie udało się zdjąć blokady (kod " + kod + "). Uruchom komputer ponownie – blokada Velivo Privacy nie przetrwa restartu.", "Velivo Privacy");
                Environment.Exit(kod); return;
            }
            using var one = new Mutex(true, @"Local\VelivoPrivacy", out bool first);
            if (!first) { try { EventWaitHandle.OpenExisting(@"Local\VelivoPrivacy.Pokaz").Set(); } catch (Exception) { } return; }
            try { Posrednik.Start(); } catch (Exception ex) { MessageBox.Show("Port " + Posrednik.Port + " jest zajęty – Velivo Privacy nie może działać.\n" + ex.Message, "Velivo Privacy"); return; }
            if (!Posrednik.Wlaczona) Znak(false);   // bez adresu pośrednika telewizja zawsze wprost (stary znacznik z próby)
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var okno = new Okno();
            var pokaz = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoPrivacy.Pokaz");
            new Thread(() => { while (true) { pokaz.WaitOne(); app.Dispatcher.BeginInvoke(new Action(okno.Pokaz)); } }) { IsBackground = true }.Start();
            var ikona = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = "Velivo Privacy", Visible = true };
            ikona.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) okno.Pokaz(); };
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Otwórz", null, (s, e) => okno.Pokaz());
            menu.Items.Add("Zamknij (telewizja Velivo wraca na zwykłe łącze; VPN i Kill Switch działają dalej)", null, (s, e) => { Znak(false); ikona.Visible = false; app.Shutdown(); });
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
        readonly CheckBox ks = new CheckBox(); readonly TextBlock ksStan = new TextBlock(); int _tik; bool _ksBusy;

        async Task OdswiezKs()
        {
            if (_ksBusy) return;
            try { var (t, d) = await KillSwitch.Opis(); ksStan.Text = t; ks.IsChecked = d; } catch (Exception) { }
        }

        async Task PrzelaczKs()
        {
            _ksBusy = true;
            try
            {
                if (ks.IsChecked == true)
                {
                    if (!Vpn.Dziala) { ks.IsChecked = false; wynik.Text = "❌ Najpierw włącz VPN – bez działającego tunelu Kill Switch zablokowałby internet od razu."; return; }
                    if (!Ochrona.UslugaJest() || (string)(await KillSwitch.Stan())?["wersja"] != Ochrona.Wersja)
                    {
                        if (MessageBox.Show(this, "Usługa ochrony (Kill Switch) nie działa albo jest w starszej wersji – naprawić ją teraz?\nWindows zapyta o zgodę administratora.", "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { ks.IsChecked = false; return; }
                        wynik.Text = "Naprawiam usługę ochrony…";
                        if (!await KillSwitch.ZainstalujUsluge()) { ks.IsChecked = false; wynik.Text = "❌ Usługa ochrony nie ruszyła (brak zgody administratora albo program nie jest zainstalowany w Program Files – zainstaluj go ponownie). Nic nie zostało zablokowane."; return; }
                    }
                    var r = await KillSwitch.Zastosuj();
                    wynik.Text = r.ok ? "✅ Kill Switch włączony." : "❌ Kill Switch: " + r.tekst;
                }
                else
                {
                    if (MessageBox.Show(this, "Wyłączyć Kill Switch?\nGdy VPN się zerwie, internet pójdzie z Twojego adresu domowego (Virgin Media).", "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { ks.IsChecked = true; return; }
                    var r = await KillSwitch.Wylacz();
                    wynik.Text = r.ok ? "⚪ Kill Switch wyłączony." : "❌ " + r.tekst;
                }
            }
            catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            finally { _ksBusy = false; await OdswiezKs(); }
        }

        // awaryjnie: usuwa tylko filtry Velivo (jedno „Tak” w Windows) - działa także, gdy usługa jest uszkodzona
        async Task Odblokuj()
        {
            if (MessageBox.Show(this, "Zdjąć blokadę internetu Velivo Privacy?\nUsunięte zostaną wyłącznie filtry Velivo (inne reguły Zapory zostają). Kill Switch będzie wyłączony.", "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            wynik.Text = "Zdejmuję blokadę…";
            var kod = await Task.Run(() => Zarzadzanie.Uruchom(new[] { "--odblokuj" }));
            wynik.Text = kod == 0 ? "✅ Blokada zdjęta (usunięto tylko filtry Velivo)." : "❌ Nie udało się (brak zgody administratora? kod " + kod + ").";
            await OdswiezKs();
        }

        // adres widziany z zewnątrz po IPv4 i IPv6 (przy wycieku zobaczysz tu swój adres Virgin Media)
        async Task<string> SprawdzWyciek()
        {
            async Task<string> Pobierz(string url) { try { using var c = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(8) }; return (await c.GetStringAsync(url)).Trim(); } catch (Exception) { return null; } }
            var v4 = await Pobierz("https://api.ipify.org"); var v6 = await Pobierz("https://api6.ipify.org");
            return "IPv4: " + (v4 ?? "brak odpowiedzi") + "   |   IPv6: " + (v6 ?? "brak (nic nie wycieka albo brak IPv6)") + "\nAdres Cloudflare WARP zaczyna się zwykle od 104.28 / 2a09 – adres Virgin Media (np. 81.111…) oznacza wyciek.";
        }
        readonly WrapPanel lok = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        readonly WrapPanel mtu = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };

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
            Mtu();
        }

        // 📏 MTU wybranej lokalizacji (zaznaczone = obecne); zmiana przy włączonym VPN włącza go od nowa
        void Mtu()
        {
            mtu.Children.Clear(); var akt = Vpn.Aktywna;
            if (string.IsNullOrEmpty(akt) || !Vpn.Lokalizacje.Contains(akt)) return;
            var ob = Vpn.Mtu(akt);
            mtu.Children.Add(T("📏 MTU („" + akt + "”):", 14)); ((TextBlock)mtu.Children[0]).Margin = new Thickness(0, 7, 10, 0);
            foreach (var (w, opis) in new (int?, string)[] { (1280, "1280 – najbezpieczniej"), (1380, "1380"), (1420, "1420 – najszybciej"), (null, "domyślne") })
            {
                var b = Przycisk(opis, async () =>
                {
                    if (w == Vpn.Mtu(akt)) return;
                    Action<string> pp = t => Dispatcher.Invoke(() => wynik.Text = t);
                    try
                    {
                        wynik.Text = await Vpn.UstawMtu(akt, w, pp);
                        if (Vpn.Dziala && await KillSwitch.Aktywny()) { var k = await KillSwitch.Zastosuj(); if (!k.ok) wynik.Text += "  ⚠ Kill Switch: " + k.tekst; }   // nowy tunel - odświeżenie
                    }
                    catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
                    Mtu();
                });
                b.Margin = new Thickness(0, 0, 8, 8);
                if (w == ob) { b.Background = VelivoTlo.Zaznaczone; b.MouseLeave += (s, e) => b.Background = VelivoTlo.Zaznaczone; }
                mtu.Children.Add(b);
            }
        }

        internal static TextBlock T(string t, double r = 14, Brush k = null) => new TextBlock { Text = t, FontSize = r, Foreground = k ?? VelivoTlo.Tekst, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        internal static Border Przycisk(string t, Action a)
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
            p.Children.Add(T("Z wyboru: telewizja Velivo (Odtwarzacz, Velivo) przez Twojego pośrednika SOCKS5 – dostawca widzi adres pośrednika, nie Twój domowy. Reszta internetu bez zmian. Gdy ten program jest zamknięty, telewizja idzie zwykłym łączem.", 13, VelivoTlo.Szary));
            p.Children.Add(T("Pośrednik (SOCKS5): host:port albo login:hasło@host:port", 13));
            adres.Text = Posrednik.Adres ?? ""; adres.FontSize = 15; adres.Padding = new Thickness(6); adres.Background = VelivoTlo.Pole; adres.Foreground = VelivoTlo.Tekst; adres.CaretBrush = VelivoTlo.Tekst; adres.BorderBrush = VelivoTlo.Linia; adres.Margin = new Thickness(0, 0, 0, 10);
            p.Children.Add(adres);
            wl.Content = T("Telewizja przez pośrednika (włączone)", 14); ((TextBlock)wl.Content).Margin = new Thickness(0); wl.Foreground = VelivoTlo.Tekst; wl.IsChecked = Posrednik.Wlaczona; wl.Margin = new Thickness(0, 0, 0, 12);
            p.Children.Add(wl);
            p.Children.Add(T("🌍 Cały komputer (VPN)", 18));
            p.Children.Add(T("Każdy program i Windows pod adresem VPN – w domu i poza nim. „✨ Utwórz darmowy VPN” – program sam zakłada darmowe połączenie Cloudflare WARP (bez opłat i e-maila). Albo wczytaj plik .conf (WireGuard) z innego VPN.", 13, VelivoTlo.Szary));
            dom.Content = T("Sieć domowa wprost (NUCBOX, synchronizacja, drukarka)", 14); ((TextBlock)dom.Content).Margin = new Thickness(0); dom.Foreground = VelivoTlo.Tekst; dom.IsChecked = true; dom.Margin = new Thickness(0, 0, 0, 10);
            p.Children.Add(dom);
            var tvd = new CheckBox { Content = T("📺 Telewizja Velivo łączem domu, poza VPN (dostawca widzi adres domu jak u reszty domowników; reszta internetu ukryta). Odznaczone – telewizja też przez VPN.", 14), Foreground = VelivoTlo.Tekst, IsChecked = Vpn.TvDom, Margin = new Thickness(0, 0, 0, 10) };
            ((TextBlock)tvd.Content).Margin = new Thickness(0);
            tvd.Click += (s, e) => { Vpn.TvDom = tvd.IsChecked == true; wynik.Text = Vpn.Dziala ? "Zmiana zadziała po ponownym włączeniu VPN (Wyłącz → Włącz)." : "Zapisane."; };
            p.Children.Add(tvd);
            var rv = new WrapPanel { Margin = new Thickness(0, 0, 0, 2) };
            rv.Children.Add(Przycisk("✨ Utwórz darmowy VPN", async () =>
            {
                Action<string> pp = t => Dispatcher.Invoke(() => wynik.Text = t);
                try { var w = await Vpn.Utworz(dom.IsChecked == true, pp); Lokalizacje(); wynik.Text = w.StartsWith("✅") ? await Vpn.Wlacz(pp) : w; } catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            }));
            rv.Children.Add(Przycisk("🌍 Kraje", () => new OknoKrajow(this, () => dom.IsChecked == true, t => { wynik.Text = t; Lokalizacje(); }).Show()));
            rv.Children.Add(Przycisk("📄 Wczytaj plik .conf", () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = "WireGuard (*.conf)|*.conf" };
                if (d.ShowDialog(this) == true) try { wynik.Text = Vpn.Wczytaj(d.FileName, dom.IsChecked == true); Lokalizacje(); } catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            }));
            rv.Children.Add(vpnBtn = Przycisk("🟢 Włącz VPN", async () =>
            {
                Action<string> pp = t => Dispatcher.Invoke(() => wynik.Text = t);
                try
                {
                    if (Vpn.Dziala && await KillSwitch.Aktywny())
                    {
                        var d = MessageBox.Show(this, "Kill Switch jest włączony – po wyłączeniu VPN internet będzie ZABLOKOWANY.\n\nTak – wyłącz też Kill Switch (internet wróci na adres domu)\nNie – wyłącz tylko VPN (internet stanie, dopóki nie włączysz VPN)\nAnuluj – nic nie zmieniaj", "Velivo Privacy", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                        if (d == MessageBoxResult.Cancel) return;
                        if (d == MessageBoxResult.Yes) { var k = await KillSwitch.Wylacz(); if (!k.ok) { wynik.Text = "❌ Nie udało się wyłączyć Kill Switcha: " + k.tekst; return; } }
                    }
                    wynik.Text = Vpn.Dziala ? await Vpn.Wylacz(pp) : await Vpn.Wlacz(pp);
                    if (Vpn.Dziala && await KillSwitch.Aktywny()) { var k = await KillSwitch.Zastosuj(); if (!k.ok) wynik.Text += "  ⚠ Kill Switch: " + k.tekst; }   // nowy tunel - odświeżenie (adresy dostawcy, endpoint)
                }
                catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
            }));
            foreach (FrameworkElement x in rv.Children) x.Margin = new Thickness(0, 0, 8, 8);   // wąskie okno - przyciski przechodzą do drugiego wiersza
            p.Children.Add(rv);
            p.Children.Add(T("🗺 Lokalizacja VPN – kliknij, żeby przełączyć (prawy przycisk: usuń). Darmowy WARP = zawsze najbliższy kraj; wybór kraju i miasta – „🌍 Kraje” (Mullvad) albo plik .conf z VPN w danym kraju. Pod listą: MTU wybranej lokalizacji, a „🚀 Zmierz prędkość” porówna łącze z VPN i bez.", 13, VelivoTlo.Szary));
            p.Children.Add(lok);
            p.Children.Add(mtu);
            Lokalizacje();
            p.Children.Add(T("🧱 Kill Switch", 18));
            p.Children.Add(T("Gdy VPN się zerwie, internet zostaje ZABLOKOWANY (nie przechodzi na Twój adres domowy). Wyjątki tylko: sieć domowa (jeśli zaznaczona wyżej), serwery dostawcy TV (jeśli zaznaczone) i zestawienie tunelu. Blokadę trzyma usługa Velivo Privacy – działa tylko, dopóki usługa działa: po restarcie Windows wraca kilka sekund po starcie, a zatrzymanie usługi albo odinstalowanie programu zawsze ją zdejmuje (nic nie zostaje w Windows).", 13, VelivoTlo.Szary));
            ks.Content = T("Blokuj internet, gdy VPN nie działa", 14); ((TextBlock)ks.Content).Margin = new Thickness(0); ks.Foreground = VelivoTlo.Tekst; ks.Margin = new Thickness(0, 0, 0, 10);
            ks.Click += async (s, e) => await PrzelaczKs();
            p.Children.Add(ks);
            var rk = new WrapPanel { Margin = new Thickness(0, 0, 0, 0) };
            rk.Children.Add(Przycisk("🧪 Sprawdź wyciek", async () => { wynik.Text = "Sprawdzam adres IPv4 i IPv6…"; wynik.Text = await SprawdzWyciek(); }));
            bool mierze = false;
            rk.Children.Add(Przycisk("🚀 Zmierz prędkość", async () =>
            {
                if (mierze) return; mierze = true;
                try { wynik.Text = await Predkosc.Zmierz(t => Dispatcher.Invoke(() => wynik.Text = t)); }
                catch (Exception ex) { wynik.Text = "❌ " + ex.Message; }
                finally { mierze = false; }
            }));
            rk.Children.Add(Przycisk("🆘 Odblokuj internet", async () => await Odblokuj()));
            foreach (FrameworkElement x in rk.Children) x.Margin = new Thickness(0, 0, 8, 8);
            p.Children.Add(rk);
            ksStan.FontSize = 14; ksStan.TextWrapping = TextWrapping.Wrap; ksStan.Foreground = VelivoTlo.Tekst; ksStan.Margin = new Thickness(0, 0, 0, 10); p.Children.Add(ksStan);
            _ = OdswiezKs();
            var rz = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            rz.Children.Add(Przycisk("💾 Zapisz", Zapisz));
            rz.Children.Add(Przycisk("🔎 Sprawdź, co widzi dostawca", async () => { wynik.Text = "Sprawdzam…"; wynik.Text = await Posrednik.Sprawdz(adres.Text.Trim()); }));
            p.Children.Add(rz);
            wynik.Foreground = VelivoTlo.Tekst; wynik.TextWrapping = TextWrapping.Wrap; wynik.Margin = new Thickness(0, 0, 0, 10); p.Children.Add(wynik);
            stan.FontSize = 15; stan.Margin = new Thickness(0, 0, 0, 6); p.Children.Add(stan);
            ruch.Foreground = VelivoTlo.Szary; ruch.TextWrapping = TextWrapping.Wrap; p.Children.Add(ruch);
            Content = p;
            var zegar = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            zegar.Tick += (s, e) => { Odswiez(); if (++_tik % 5 == 0) _ = OdswiezKs(); }; zegar.Start(); Odswiez();
            Closing += (s, e) => { e.Cancel = true; Hide(); };   // zamknięcie okna = program dalej przy zegarze (telewizja gra)
        }

        void Zapisz()
        {
            var a = adres.Text.Trim();
            if (a.Length > 0) try { Posrednik.Uri(a, out _); } catch (Exception) { wynik.Text = "❌ Nieprawidłowy adres – wpisz np. 1.2.3.4:1080"; return; }
            Posrednik.Adres = a;
            bool on = wl.IsChecked == true && a.Length > 0; wl.IsChecked = on;
            Program.Znak(on); _tv = null;
            wynik.Text = on ? "✅ Zapisane – telewizja Velivo idzie przez pośrednika. Przełącz kanał, żeby zadziałało od razu." : "Zapisane – telewizja Velivo idzie wprost (dostawca widzi adres domu).";
        }

        bool? _tv;
        void Odswiez()
        {
            bool on = wl.IsChecked == true && Posrednik.Wlaczona;
            bool v = Vpn.Dziala;
            bool tv = on || v && Vpn.TvDom; if (tv != _tv) { _tv = tv; Program.Znak(tv); }   // VPN: telewizja Velivo przez ten program, łączem domu
            ((TextBlock)vpnBtn.Child).Text = v ? "⚪ Wyłącz VPN" : "🟢 Włącz VPN";
            stan.Text = (v ? "🟢 VPN włączony – cały komputer ukryty\n" : Vpn.MaConf ? "⚪ VPN wyłączony\n" : "⚪ VPN: brak pliku .conf\n") + (on ? "🟢 Włączone – dostawca nie widzi Twojego adresu" : tv ? "🟢 Telewizja Velivo łączem domu – dostawca widzi adres domu" : "⚪ Telewizja przez pośrednika: wyłączone");
            stan.Foreground = on || v ? new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x97)) : VelivoTlo.Szary;
            ruch.Text = "Przesłane przez pośrednika: " + (Interlocked.Read(ref Posrednik.Bajty) / 1048576.0).ToString("0.0") + " MB" + (Posrednik.Ostatni.Length > 0 ? "\nOstatnio: " + Posrednik.Ostatni : "");
        }

        internal void Pokaz() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    }
}
