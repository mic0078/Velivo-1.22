using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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

        // 🚀 start z Windows: wybór użytkownika (domyślnie włączony) w HKCU\Software\Velivo Privacy, wpis Run zakłada i zdejmuje sam program (konto użytkownika, nie instalator
        // z prawami administratora); wyłączenie w Menedżerze zadań (StartupApproved) też jest wyborem użytkownika - menu pokazuje prawdę
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Zatw = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", Nazwa = "VelivoPrivacy";
        static bool WylaczonyWMenedzerze() { try { using var k = Registry.CurrentUser.OpenSubKey(Zatw); return k?.GetValue(Nazwa) is byte[] b && b.Length > 0 && (b[0] & 1) == 1; } catch (Exception) { return false; } }
        internal static bool Autostart
        {
            get { try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Velivo Privacy"); return (k?.GetValue("autostart") as int? ?? 1) == 1 && !WylaczonyWMenedzerze(); } catch (Exception) { return true; } }
            set
            {
                try { using var k = Registry.CurrentUser.CreateSubKey(@"Software\Velivo Privacy"); k.SetValue("autostart", value ? 1 : 0, RegistryValueKind.DWord); } catch (Exception) { }
                try
                {
                    using var r = Registry.CurrentUser.CreateSubKey(Run);
                    if (value) r.SetValue(Nazwa, "\"" + Environment.ProcessPath + "\" --zasobnik"); else r.DeleteValue(Nazwa, false);
                    if (value) { using var z = Registry.CurrentUser.OpenSubKey(Zatw, true); z?.DeleteValue(Nazwa, false); }   // zdjęte „wyłączone” z Menedżera zadań - inaczej Windows dalej by go pomijał
                }
                catch (Exception) { }
            }
        }

        // „Uruchamiaj zminimalizowany” (domyślnie tak): przy starcie z Windows bez okna; uruchomienie ręczne zawsze otwiera okno
        static bool Mini
        {
            get { try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Velivo Privacy"); return (k?.GetValue("zminimalizowany") as int? ?? 1) == 1; } catch (Exception) { return true; } }
            set { try { using var k = Registry.CurrentUser.CreateSubKey(@"Software\Velivo Privacy"); k.SetValue("zminimalizowany", value ? 1 : 0, RegistryValueKind.DWord); } catch (Exception) { } }
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Contains("--ochrona")) { System.ServiceProcess.ServiceBase.Run(new OchronaUsluga()); return; }   // 🧱 Kill Switch: ta sama aplikacja jako usługa (bez okien)
            if (args.Length > 0 && (args[0] == "--zainstaluj" || args[0] == "--odinstaluj" || args[0] == "--odblokuj"))
            {
                bool zSkrotu = args[0] == "--odblokuj" && !Zarzadzanie.JestAdmin;   // menu Start „odblokuj internet” - wynik słowami (instalator i okno mają własne komunikaty)
                var kod = Zarzadzanie.Uruchom(args);
                if (zSkrotu) MessageBox.Show(kod == 0 ? Tr("✅ Blokada Velivo Privacy zdjęta – internet działa bez Kill Switcha. Włączysz go znowu w oknie programu.") : kod == 5 ? Tr("Blokady nie zdjęto – Windows nie dostał zgody administratora.") : Tr("❌ Nie udało się zdjąć blokady (kod ") + kod + Tr("). Uruchom komputer ponownie – blokada Velivo Privacy nie przetrwa restartu."), "Velivo Privacy");
                Environment.Exit(kod); return;
            }
            using var one = new Mutex(true, @"Local\VelivoPrivacy", out bool first);
            if (!first) { try { EventWaitHandle.OpenExisting(@"Local\VelivoPrivacy.Pokaz").Set(); } catch (Exception) { } return; }
            try { Posrednik.Start(); } catch (Exception ex) { MessageBox.Show("Port " + Posrednik.Port + Tr(" jest zajęty – Velivo Privacy nie może działać.\n") + ex.Message, "Velivo Privacy"); return; }
            if (!Posrednik.Wlaczona) Znak(false);   // bez adresu pośrednika telewizja zawsze wprost (stary znacznik z próby)
            Autostart = Autostart;   // wpis Run zgodny z wyborem (pierwszy start = włączony; ścieżka programu po aktualizacji / przeniesieniu)
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var okno = new Okno();
            var pokaz = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoPrivacy.Pokaz");
            new Thread(() => { while (true) { pokaz.WaitOne(); app.Dispatcher.BeginInvoke(new Action(okno.Pokaz)); } }) { IsBackground = true }.Start();
            var ikona = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath), Text = "Velivo Privacy", Visible = true };
            ikona.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) okno.Pokaz(); };
            var menu = new System.Windows.Forms.ContextMenuStrip { Renderer = new Velivo.CiemneMenu(), BackColor = System.Drawing.Color.FromArgb(43, 43, 43), ForeColor = System.Drawing.Color.FromArgb(232, 235, 240), ShowImageMargin = false, ShowCheckMargin = true, Font = new System.Drawing.Font("Segoe UI", 9.5f) };
            menu.Items.Add(Tr("Otwórz"), null, (s, e) => okno.Pokaz());
            var auto = new System.Windows.Forms.ToolStripMenuItem(Tr("Uruchamiaj z Windows")) { ToolTipText = Tr("Velivo Privacy startuje po włączeniu komputera jako ikona przy zegarze (VPN i Kill Switch działają bez tego – robi to usługa Windows).") };
            auto.Click += (s, e) => { Autostart = !Autostart; auto.Checked = Autostart; };
            menu.Opening += (s, e) => auto.Checked = Autostart;   // stan także po zmianie w Menedżerze zadań
            menu.Items.Add(auto);
            var mini = new System.Windows.Forms.ToolStripMenuItem(Tr("Uruchamiaj zminimalizowany")); mini.Click += (s, e) => Mini = !Mini; menu.Opening += (s, e) => mini.Checked = Mini; menu.Items.Add(mini);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(Tr("Zamknij (telewizja Velivo wraca na zwykłe łącze; VPN i Kill Switch działają dalej)"), null, (s, e) => { Znak(false); ikona.Visible = false; app.Shutdown(); });
            ikona.ContextMenuStrip = menu;
            if (!args.Contains("--zasobnik") || !Mini) okno.Pokaz();
            app.Run();
        }
    }

    // 🛡 okno 16:9 (1120×630, wariant B z makiety): u góry pasek stanu z przyciskiem VPN, pod nim trzy kolumny - Lokalizacja | Ochrona | Prędkość i narzędzia,
    // na dole jedna linia komunikatu. Rozmiar stały, nic poza ekranem; przewija się tylko lista krajów w swojej ramce.
    sealed class Okno : Window
    {
        readonly TextBox adres = new TextBox(); readonly TextBlock stan = new TextBlock(), stanMaly = new TextBlock(), wynik = new TextBlock(), ruch = new TextBlock();
        readonly CheckBox wl = new CheckBox(), dom = new CheckBox(), tvd = new CheckBox(), ks = new CheckBox(), tele = new CheckBox();
        readonly TextBlock teleStan = new TextBlock(); bool _teleBusy;
        Border vpnBtn;
        readonly TextBlock ksStan = new TextBlock(); int _tik; bool _ksBusy, _zajety;
        readonly TextBlock vVpn = new TextBlock(), vDom = new TextBlock(), mVpn = new TextBlock(), mDom = new TextBlock();
        readonly TextBlock ipVpn = new TextBlock(), ipDom = new TextBlock(), gVpn = new TextBlock(), gDom = new TextBlock();
        bool? _bylVpn; bool _ipTrwa; DateTime _ipKiedy;
        static string PlikDomu => System.IO.Path.Combine(Vpn.Dir, "adres-domu.txt");   // ostatni prawdziwy adres (gdy Kill Switch nie wypuszcza ruchu poza VPN)

        // 🌐 adres przez VPN i prawdziwy (zwykłym łączem): przy otwarciu, po zmianie stanu VPN, po kliknięciu kafelka i co 10 min
        async Task OdswiezIp()
        {
            if (_ipTrwa) return; _ipTrwa = true; _ipKiedy = DateTime.UtcNow;
            try
            {
                ipVpn.Text = ipDom.Text = "…"; gVpn.Text = gDom.Text = "sprawdzam";
                bool v = Vpn.Dziala;
                var vpn = v ? await Predkosc.Adres(null) : new Predkosc.Wynik("–", Tr("VPN wyłączony"));
                Predkosc.Wynik d;
                if (v && await KillSwitch.Aktywny())
                {
                    string z = null; try { z = System.IO.File.ReadAllText(PlikDomu); } catch (Exception) { }
                    var p = (z ?? "").Split('|'); d = new Predkosc.Wynik(p[0].Length > 0 ? p[0] : "–", (p.Length > 1 ? p[1] + " · " : "") + Tr("ostatnio znany (Kill Switch nie wypuszcza ruchu poza VPN)"));
                }
                else
                {
                    var zr = v ? Posrednik.AdresDomu() : null;
                    d = v && zr == null ? new Predkosc.Wynik("–", Tr("brak zwykłej karty sieciowej")) : await Predkosc.Adres(zr);
                    if (d.Mb != "–") try { System.IO.Directory.CreateDirectory(Vpn.Dir); System.IO.File.WriteAllText(PlikDomu, d.Mb + "|" + d.Opis); } catch (Exception) { }
                }
                ipVpn.Text = vpn.Mb; gVpn.Text = vpn.Opis; ipDom.Text = d.Mb; gDom.Text = d.Opis;
                if (v && vpn.Mb != "–" && vpn.Mb == d.Mb) { gVpn.Text = Tr("⚠ TEN SAM co prawdziwy – ruch nie idzie przez VPN"); gVpn.Foreground = VelivoTlo.K(0xFF, 0xFC, 0xD3, 0x4D); } else gVpn.Foreground = VelivoTlo.Szary;
            }
            finally { _ipTrwa = false; }
        }
        readonly StackPanel kol1 = new StackPanel();
        readonly WrapPanel lok = new WrapPanel(), miasta = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        readonly UniformGrid kraje = new UniformGrid { Columns = 2 };
        readonly UniformGrid mtu = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 10) };
        readonly TextBox szukaj = Pole();
        System.Collections.Generic.List<Mullvad.Kraj> _kraje = new System.Collections.Generic.List<Mullvad.Kraj>();
        static readonly Brush Zielony = VelivoTlo.K(0xFF, 0x3D, 0xDC, 0x97);

        void Info(string t) { wynik.Text = t.Replace("\n", "  ·  "); wynik.ToolTip = t; }

        async Task OdswiezKs()
        {
            if (_ksBusy) return;
            try
            {
                var s = await KillSwitch.Stan(); var (t, d) = KillSwitch.Opis(s); ksStan.Text = t; ks.IsChecked = d;
                if (!_teleBusy) Tele(s);
            }
            catch (Exception) { }
        }

        // 🙈 stan blokady telemetrii słowami (z tego samego zapytania o stan usługi)
        void Tele(System.Text.Json.Nodes.JsonObject s)
        {
            if ((bool?)s?["brak"] == true || s?["tele"] == null) { tele.IsChecked = false; teleStan.Text = Tr("⚪ Wyłączona – Windows wysyła dane diagnostyczne jak zwykle"); return; }
            bool wlt = (bool?)s["tele"] == true, ok = (bool?)s["teleOk"] == true; var ed = (string)s["edycja"] ?? "";
            tele.IsChecked = wlt;
            teleStan.Text = !wlt ? Tr("⚪ Wyłączona – Windows wysyła dane diagnostyczne jak zwykle")
                : ok ? Tr("🟢 Zablokowana – usługa telemetrii i zadania zbierania danych wyłączone") + (ed.StartsWith("Enterprise") || ed.StartsWith("Education") ? "" : Tr(" (w Windows ") + (ed.Length > 0 ? ed : "Home/Pro") + Tr(" zasady schodzą do „wymaganych”, ale bez usługi nic nie wychodzi)"))
                : Tr("🟠 Windows cofnął część blokady (aktualizacja?) – usługa ochrony ustawi ją ponownie w ciągu godziny");
        }

        async Task PrzelaczTele()
        {
            bool b = tele.IsChecked == true; _teleBusy = true;
            try
            {
                var st = await KillSwitch.Stan();
                if ((bool?)st?["brak"] == true || (string)st?["wersja"] != Ochrona.Wersja)
                {
                    if (MessageBox.Show(this, Tr("Blokadę telemetrii ustawia usługa ochrony Velivo Privacy, a ona nie działa albo jest w starszej wersji – naprawić ją teraz?\nWindows zapyta o zgodę administratora."), "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { tele.IsChecked = !b; return; }
                    Info(Tr("Naprawiam usługę ochrony…"));
                    if (!await KillSwitch.ZainstalujUsluge()) { tele.IsChecked = !b; Info(Tr("❌ Usługa ochrony nie ruszyła (brak zgody administratora albo program nie jest w Program Files – zainstaluj go ponownie). Nic nie zmieniono.")); return; }
                }
                Info(b ? Tr("Blokuję telemetrię Windows…") : Tr("Przywracam ustawienia Windows sprzed blokady…"));
                var r = await KillSwitch.Telemetria(b);
                Info(r.ok ? (b ? Tr("✅ Telemetria Windows zablokowana. Wyłączenie przełącznika (albo odinstalowanie) przywróci dokładnie to, co było.") : Tr("⚪ Ustawienia Windows przywrócone do stanu sprzed blokady."))
                          : Tr("❌ Nie wszystko się udało: ") + r.tekst);
            }
            catch (Exception ex) { Info("❌ " + ex.Message); }
            finally { _teleBusy = false; await OdswiezKs(); }
        }

        async Task PrzelaczKs()
        {
            _ksBusy = true;
            try
            {
                if (ks.IsChecked == true)
                {
                    if (!Vpn.Dziala) { ks.IsChecked = false; Info(Tr("❌ Najpierw włącz VPN – bez działającego tunelu Kill Switch zablokowałby internet od razu.")); return; }
                    if (!Ochrona.UslugaJest() || (string)(await KillSwitch.Stan())?["wersja"] != Ochrona.Wersja)
                    {
                        if (MessageBox.Show(this, Tr("Usługa ochrony (Kill Switch) nie działa albo jest w starszej wersji – naprawić ją teraz?\nWindows zapyta o zgodę administratora."), "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { ks.IsChecked = false; return; }
                        Info(Tr("Naprawiam usługę ochrony…"));
                        if (!await KillSwitch.ZainstalujUsluge()) { ks.IsChecked = false; Info(Tr("❌ Usługa ochrony nie ruszyła (brak zgody administratora albo program nie jest zainstalowany w Program Files – zainstaluj go ponownie). Nic nie zostało zablokowane.")); return; }
                    }
                    var r = await KillSwitch.Zastosuj();
                    Info(r.ok ? Tr("✅ Kill Switch włączony.") : Tr("❌ Kill Switch: ") + r.tekst);
                }
                else
                {
                    if (MessageBox.Show(this, Tr("Wyłączyć Kill Switch?\nGdy VPN się zerwie, internet pójdzie z Twojego adresu domowego."), "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { ks.IsChecked = true; return; }
                    var r = await KillSwitch.Wylacz();
                    Info(r.ok ? Tr("⚪ Kill Switch wyłączony.") : "❌ " + r.tekst);
                }
            }
            catch (Exception ex) { Info("❌ " + ex.Message); }
            finally { _ksBusy = false; await OdswiezKs(); }
        }

        // awaryjnie: usuwa tylko filtry Velivo (jedno „Tak” w Windows) - działa także, gdy usługa jest uszkodzona
        async Task Odblokuj()
        {
            if (MessageBox.Show(this, Tr("Zdjąć blokadę internetu Velivo Privacy?\nUsunięte zostaną wyłącznie filtry Velivo (inne reguły Zapory zostają). Kill Switch będzie wyłączony."), "Velivo Privacy", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            Info(Tr("Zdejmuję blokadę…"));
            var kod = await Task.Run(() => Zarzadzanie.Uruchom(new[] { "--odblokuj" }));
            Info(kod == 0 ? Tr("✅ Blokada zdjęta (usunięto tylko filtry Velivo).") : Tr("❌ Nie udało się (brak zgody administratora? kod ") + kod + ").");
            await OdswiezKs();
        }

        // adres widziany z zewnątrz po IPv4 i IPv6
        async Task<string> SprawdzWyciek()
        {
            async Task<string> Pobierz(string url) { try { using var c = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(8) }; return (await c.GetStringAsync(url)).Trim(); } catch (Exception) { return null; } }
            var v4 = await Pobierz("https://api.ipify.org"); var v6 = await Pobierz("https://api6.ipify.org");
            return "IPv4: " + (v4 ?? Tr("brak odpowiedzi")) + "   |   IPv6: " + (v6 ?? Tr("brak (nic nie wycieka albo brak IPv6)")) + Tr("   – Twój adres domowy w tym miejscu oznacza wyciek.");
        }

        void Lokalizacje()
        {
            lok.Children.Clear(); var akt = Vpn.Aktywna;
            foreach (var n0 in Vpn.Lokalizacje)
            {
                var n = n0;
                var b = Przycisk((n == akt ? "📍 " : "") + n, async () =>
                {
                    if (n == Vpn.Aktywna && Vpn.Dziala) return;
                    try { Info(await Vpn.Wybierz(n, Postep)); } catch (Exception ex) { Info("❌ " + ex.Message); }
                    Lokalizacje(); _ = OdswiezIp();
                }, 13, n == akt);
                b.ToolTip = Tr("Kliknij – przełącz. Prawy przycisk – usuń z listy.");
                b.MouseRightButtonUp += (s, e) => { if (n != Vpn.Aktywna && MessageBox.Show(this, Tr("Usunąć lokalizację „") + n + "”?", "Velivo Privacy", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { Vpn.Usun(n); Lokalizacje(); } };
                lok.Children.Add(b);
            }
            if (lok.Children.Count == 0) lok.Children.Add(T(Tr("(brak – wybierz kraj albo „Darmowy WARP”)"), 12, VelivoTlo.Szary));
            Mtu();
        }

        // 📏 MTU wybranej lokalizacji (zaznaczone = obecne); zmiana przy włączonym VPN włącza go od nowa
        void Mtu()
        {
            mtu.Children.Clear(); var akt = Vpn.Aktywna;
            if (string.IsNullOrEmpty(akt) || !Vpn.Lokalizacje.Contains(akt)) { mtu.Children.Add(T(Tr("(brak lokalizacji)"), 12, VelivoTlo.Szary)); return; }
            var ob = Vpn.Mtu(akt);
            foreach (var (w, opis, tip) in new (int?, string, string)[] { (1280, "1280", Tr("Najbezpieczniej – hotele, sieci komórkowe, IPv6")), (1380, "1380", Tr("Pośrednio")), (1420, "1420", Tr("Najszybciej – standard WireGuard")), (null, Tr("domyśl."), Tr("Domyślne silnika WireGuard")) })
            {
                var b = Przycisk(opis, async () =>
                {
                    if (w == Vpn.Mtu(akt)) return;
                    try
                    {
                        Info(await Vpn.UstawMtu(akt, w, Postep));
                        if (Vpn.Dziala && await KillSwitch.Aktywny()) { var k = await KillSwitch.Zastosuj(); if (!k.ok) Info(wynik.ToolTip + Tr("  ⚠ Kill Switch: ") + k.tekst); }   // nowy tunel - odświeżenie
                    }
                    catch (Exception ex) { Info("❌ " + ex.Message); }
                    Mtu();
                }, 13, w == ob);
                b.ToolTip = tip + Tr(" (lokalizacja „") + akt + "”)"; b.Margin = new Thickness(0, 0, 6, 0); ((TextBlock)b.Child).HorizontalAlignment = HorizontalAlignment.Center;
                mtu.Children.Add(b);
            }
        }

        void Postep(string t) => Dispatcher.Invoke(() => Info(t));

        internal static TextBlock T(string t, double r = 14, Brush k = null) => new TextBlock { Text = t, FontSize = r, Foreground = k ?? VelivoTlo.Tekst, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        internal static Border Przycisk(string t, Action a, double r = 14, bool wybrany = false)
        {
            var tlo = wybrany ? VelivoTlo.Zaznaczone : VelivoTlo.Karta;
            var b = new Border { Background = tlo, BorderBrush = wybrany ? Zielony : VelivoTlo.Linia, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(0, 0, 6, 6), Cursor = System.Windows.Input.Cursors.Hand, Child = T(t, r) };
            ((TextBlock)b.Child).Margin = new Thickness(0); ((TextBlock)b.Child).TextWrapping = TextWrapping.NoWrap; ((TextBlock)b.Child).TextTrimming = TextTrimming.CharacterEllipsis;
            b.MouseEnter += (s, e) => b.Background = VelivoTlo.Najechane; b.MouseLeave += (s, e) => b.Background = tlo;
            b.MouseLeftButtonUp += (s, e) => a();
            return b;
        }
        static TextBox Pole() => new TextBox { FontSize = 14, Padding = new Thickness(5), Background = VelivoTlo.Pole, Foreground = VelivoTlo.Tekst, CaretBrush = VelivoTlo.Tekst, BorderBrush = VelivoTlo.Linia, Margin = new Thickness(0, 0, 0, 8) };
        static Border Karta(string tytul, UIElement tresc, Thickness margines)
        {
            var d = new DockPanel(); var t = T(tytul, 16); t.FontWeight = FontWeights.Bold; DockPanel.SetDock(t, Dock.Top); d.Children.Add(t); d.Children.Add(tresc);
            return new Border { Background = VelivoTlo.Karta, BorderBrush = VelivoTlo.Linia, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12), Margin = margines, Child = d };
        }
        static CheckBox Pole(CheckBox c, string t, string tip) { c.Content = T(t, 14); ((TextBlock)c.Content).Margin = new Thickness(0); c.Foreground = VelivoTlo.Tekst; c.Margin = new Thickness(0, 0, 0, 9); c.ToolTip = tip; return c; }
        static Grid Kafel(string tytul, TextBlock wartosc, TextBlock maly)
        {
            var g = new StackPanel(); g.Children.Add(T(tytul, 12, VelivoTlo.Szary)); ((TextBlock)g.Children[0]).Margin = new Thickness(0);
            wartosc.FontSize = 22; wartosc.FontWeight = FontWeights.Bold; wartosc.Foreground = VelivoTlo.Tekst; wartosc.Text = "–"; g.Children.Add(wartosc);
            maly.FontSize = 11; maly.Foreground = VelivoTlo.Szary; maly.TextWrapping = TextWrapping.Wrap; g.Children.Add(maly);
            var k = new Grid(); k.Children.Add(new Border { Background = VelivoTlo.Pole, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 10, 8), Child = g });
            return k;
        }

        internal Okno()
        {
            Title = "Velivo Privacy"; Width = 1120; Height = 630; ResizeMode = ResizeMode.CanMinimize; Background = VelivoTlo.Tlo(); WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Velivo.VelivoTlo.Podpis(this);   // ✍ podpis autora
            try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "privacy.ico"))); } catch (Exception) { }
            Resources[typeof(ScrollBar)] = new Style(typeof(ScrollBar)) { Setters = { new Setter(Control.TemplateProperty, SzablonPaska()), new Setter(FrameworkElement.WidthProperty, 10.0) } };
            var root = new Grid { Margin = new Thickness(18, 14, 18, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ---- pasek stanu
            var pasek = new Grid();
            pasek.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); pasek.ColumnDefinitions.Add(new ColumnDefinition()); pasek.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tarcza = T("🛡", 26); tarcza.Margin = new Thickness(0, 0, 14, 0); tarcza.VerticalAlignment = VerticalAlignment.Center; pasek.Children.Add(tarcza);
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(st, 1);
            stan.FontSize = 20; stan.FontWeight = FontWeights.Bold; stan.TextTrimming = TextTrimming.CharacterEllipsis; st.Children.Add(stan);
            stanMaly.FontSize = 13; stanMaly.Foreground = VelivoTlo.Szary; stanMaly.TextTrimming = TextTrimming.CharacterEllipsis; st.Children.Add(stanMaly);
            pasek.Children.Add(st);
            vpnBtn = Przycisk(Tr("🟢 Włącz VPN"), async () =>
            {
                try
                {
                    if (Vpn.Dziala && await KillSwitch.Aktywny())
                    {
                        var d = MessageBox.Show(this, Tr("Kill Switch jest włączony – po wyłączeniu VPN internet będzie ZABLOKOWANY.\n\nTak – wyłącz też Kill Switch (internet wróci na adres domu)\nNie – wyłącz tylko VPN (internet stanie, dopóki nie włączysz VPN)\nAnuluj – nic nie zmieniaj"), "Velivo Privacy", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                        if (d == MessageBoxResult.Cancel) return;
                        if (d == MessageBoxResult.Yes) { var k = await KillSwitch.Wylacz(); if (!k.ok) { Info(Tr("❌ Nie udało się wyłączyć Kill Switcha: ") + k.tekst); return; } }
                    }
                    Info(Vpn.Dziala ? await Vpn.Wylacz(Postep) : await Vpn.Wlacz(Postep));
                    if (Vpn.Dziala && await KillSwitch.Aktywny()) { var k = await KillSwitch.Zastosuj(); if (!k.ok) Info(wynik.ToolTip + Tr("  ⚠ Kill Switch: ") + k.tekst); }   // nowy tunel - odświeżenie (adresy dostawcy, endpoint)
                }
                catch (Exception ex) { Info("❌ " + ex.Message); }
            }, 16);
            vpnBtn.Padding = new Thickness(22, 10, 22, 10); vpnBtn.Margin = new Thickness(12, 0, 0, 0); vpnBtn.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(vpnBtn, 2); pasek.Children.Add(vpnBtn);
            root.Children.Add(new Border { Background = VelivoTlo.Karta, BorderBrush = VelivoTlo.Linia, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 10), Margin = new Thickness(0, 0, 0, 12), Child = pasek });

            // ---- trzy kolumny
            var kol = new Grid(); Grid.SetRow(kol, 1);
            for (int i = 0; i < 3; i++) kol.ColumnDefinitions.Add(new ColumnDefinition());

            // 1. Lokalizacja
            var d1 = new DockPanel();
            var dol = new StackPanel(); DockPanel.SetDock(dol, Dock.Bottom);
            var tm = T(Tr("Moje lokalizacje"), 13, VelivoTlo.Szary); tm.Margin = new Thickness(0, 8, 0, 4); dol.Children.Add(tm);
            dol.Children.Add(new ScrollViewer { Content = lok, MaxHeight = 78, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var rl = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            rl.Children.Add(Przycisk(Tr("✨ Darmowy WARP"), async () =>
            {
                try { var w = await Vpn.Utworz(dom.IsChecked == true, Postep); Lokalizacje(); Info(w.StartsWith("✅") ? await Vpn.Wlacz(Postep) : w); } catch (Exception ex) { Info("❌ " + ex.Message); }
            }, 13));
            ((Border)rl.Children[0]).ToolTip = Tr("Program sam zakłada darmowe połączenie Cloudflare WARP (bez opłat i e-maila) – zawsze najbliższy kraj.");
            rl.Children.Add(Przycisk(Tr("📄 Plik .conf"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = "WireGuard (*.conf)|*.conf" };
                if (d.ShowDialog(this) == true) try { Info(Vpn.Wczytaj(d.FileName, dom.IsChecked == true)); Lokalizacje(); } catch (Exception ex) { Info("❌ " + ex.Message); }
            }, 13));
            ((Border)rl.Children[1]).ToolTip = Tr("Plik WireGuard od dowolnego dostawcy VPN albo z własnego serwera.");
            dol.Children.Add(rl);
            d1.Children.Add(dol);
            d1.Children.Add(kol1);
            var k1 = Karta(Tr("🌍 Lokalizacja"), d1, new Thickness(0, 0, 7, 0)); kol.Children.Add(k1);

            // 2. Ochrona
            var p2 = new StackPanel();
            ks.Click += async (s, e) => await PrzelaczKs();
            p2.Children.Add(Pole(ks, Tr("Kill Switch – blokuj internet, gdy VPN padnie"), Tr("Gdy VPN się zerwie, internet zostaje zablokowany (nie przechodzi na adres domowy). Blokadę trzyma usługa Velivo Privacy – działa, dopóki usługa działa; restart Windows, zatrzymanie usługi i odinstalowanie zawsze ją zdejmują.")));
            ksStan.FontSize = 12; ksStan.Foreground = VelivoTlo.Szary; ksStan.TextWrapping = TextWrapping.Wrap; ksStan.Margin = new Thickness(24, -4, 0, 10); p2.Children.Add(ksStan);
            dom.IsChecked = true;
            p2.Children.Add(Pole(dom, Tr("Sieć domowa wprost (NUCBOX, synchronizacja, drukarka)"), Tr("Urządzenia w domu (192.168.x, 10.x) poza VPN. Dotyczy lokalizacji dodawanych od teraz.")));
            tvd.IsChecked = Vpn.TvDom;
            tvd.Click += (s, e) => { Vpn.TvDom = tvd.IsChecked == true; Info(Vpn.Dziala ? Tr("Zmiana zadziała po ponownym włączeniu VPN (Wyłącz → Włącz).") : Tr("Zapisane.")); };
            p2.Children.Add(Pole(tvd, Tr("Telewizja Velivo łączem domu, poza VPN"), Tr("Dostawca telewizji widzi adres domu, jak u reszty domowników; reszta internetu ukryta. Odznaczone – telewizja też przez VPN.")));
            wl.IsChecked = Posrednik.Wlaczona;
            p2.Children.Add(Pole(wl, Tr("Telewizja przez pośrednika SOCKS5"), Tr("Tylko telewizja Velivo przez Twój serwer pośredniczący (SOCKS5): dostawca widzi adres pośrednika. Reszta internetu bez zmian. Program zamknięty – telewizja zwykłym łączem.")));
            adres.Text = Posrednik.Adres ?? ""; adres.FontSize = 14; adres.Padding = new Thickness(5); adres.Background = VelivoTlo.Pole; adres.Foreground = VelivoTlo.Tekst; adres.CaretBrush = VelivoTlo.Tekst; adres.BorderBrush = VelivoTlo.Linia; adres.Margin = new Thickness(24, 0, 0, 8);
            adres.ToolTip = Tr("host:port albo login:hasło@host:port"); p2.Children.Add(adres);
            var rp = new WrapPanel { Margin = new Thickness(24, 0, 0, 0) };
            rp.Children.Add(Przycisk(Tr("💾 Zapisz"), Zapisz, 13));
            rp.Children.Add(Przycisk(Tr("🔎 Co widzi dostawca"), async () => { Info(Tr("Sprawdzam…")); Info(await Posrednik.Sprawdz(adres.Text.Trim())); }, 13));
            p2.Children.Add(rp);
            ruch.FontSize = 12; ruch.Foreground = VelivoTlo.Szary; ruch.TextWrapping = TextWrapping.Wrap; ruch.Margin = new Thickness(24, 2, 0, 0); p2.Children.Add(ruch);
            tele.Click += async (s, e) => await PrzelaczTele();
            var pt = Pole(tele, Tr("Blokuj telemetrię Windows"), Tr("Wyłącza wysyłanie danych diagnostycznych do Microsoft: usługa telemetrii (DiagTrack), zadania zbierania danych (program poprawy jakości, spis programów, opinie) i zasady danych diagnostycznych. Bez pliku hosts i blokad adresów – aktualizacje Windows i Sklep działają. Wyłączenie przełącznika albo odinstalowanie programu przywraca dokładnie stan sprzed blokady."));
            pt.Margin = new Thickness(0, 14, 0, 9); p2.Children.Add(pt);
            teleStan.FontSize = 12; teleStan.Foreground = VelivoTlo.Szary; teleStan.TextWrapping = TextWrapping.Wrap; teleStan.Margin = new Thickness(24, -4, 0, 0); p2.Children.Add(teleStan);
            var k2 = Karta(Tr("🧱 Ochrona"), p2, new Thickness(7, 0, 7, 0)); Grid.SetColumn(k2, 1); kol.Children.Add(k2);

            // 3. Prędkość i narzędzia
            var d3 = new DockPanel();
            var g3 = new StackPanel();
            var kafle = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 8) };
            var kv = Kafel(Tr("Przez VPN"), vVpn, mVpn); kv.Margin = new Thickness(0, 0, 4, 0); kafle.Children.Add(kv);
            var kd = Kafel(Tr("Bez VPN (zwykłe łącze)"), vDom, mDom); kd.Margin = new Thickness(4, 0, 0, 0); kafle.Children.Add(kd);
            g3.Children.Add(kafle);
            var zm = Przycisk(Tr("🚀 Zmierz prędkość"), async () =>
            {
                if (_zajety) return; _zajety = true;
                try
                {
                    var (v, d) = await Predkosc.Zmierz(Postep);
                    vVpn.Text = v.Mb; mVpn.Text = v.Opis; vDom.Text = d.Mb; mDom.Text = d.Opis; Info(Tr("Pomiar zakończony (Cloudflare, do 8 s i 200 MB na pomiar)."));
                }
                catch (Exception ex) { Info("❌ " + ex.Message); }
                finally { _zajety = false; }
            });
            zm.ToolTip = Tr("Pobieranie i opóźnienie: przez VPN i zwykłym łączem – widać, ile zabiera VPN."); ((TextBlock)zm.Child).HorizontalAlignment = HorizontalAlignment.Center; zm.Margin = new Thickness(0, 0, 0, 10);
            g3.Children.Add(zm);
            var tmtu = T(Tr("📏 MTU (wielkość paczki w tunelu)"), 13, VelivoTlo.Szary); tmtu.Margin = new Thickness(0, 0, 0, 4); tmtu.ToolTip = Tr("Większe = szybciej, mniejsze = pewniej w trudnych sieciach. Zmiana przy włączonym VPN włącza go od nowa."); g3.Children.Add(tmtu);
            g3.Children.Add(mtu);
            var tip = T(Tr("🌐 Adres w internecie (kliknij – sprawdź od nowa)"), 13, VelivoTlo.Szary); tip.Margin = new Thickness(0, 0, 0, 4); g3.Children.Add(tip);
            var adresy = new UniformGrid { Columns = 2, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = Tr("Przez VPN – to widzą strony i programy. Prawdziwy – Twój adres domowy (widać go tylko poza VPN).") };
            var av = Kafel(Tr("Przez VPN"), ipVpn, gVpn); av.Margin = new Thickness(0, 0, 4, 0); adresy.Children.Add(av);
            var ad = Kafel(Tr("Prawdziwy (dom)"), ipDom, gDom); ad.Margin = new Thickness(4, 0, 0, 0); adresy.Children.Add(ad);
            ipVpn.FontSize = ipDom.FontSize = 16;
            adresy.MouseLeftButtonUp += async (s, e) => await OdswiezIp();
            g3.Children.Add(adresy);
            var nz = new WrapPanel(); DockPanel.SetDock(nz, Dock.Bottom);
            nz.Children.Add(Przycisk(Tr("🧪 Sprawdź wyciek"), async () => { Info(Tr("Sprawdzam adres IPv4 i IPv6…")); Info(await SprawdzWyciek()); }, 13));
            nz.Children.Add(Przycisk(Tr("🆘 Odblokuj internet"), async () => await Odblokuj(), 13));
            ((Border)nz.Children[1]).ToolTip = Tr("Zdejmuje blokadę Kill Switcha (tylko filtry Velivo) – także, gdy usługa jest uszkodzona.");
            d3.Children.Add(nz); d3.Children.Add(g3);
            var k3 = Karta(Tr("🚀 Prędkość i narzędzia"), d3, new Thickness(7, 0, 0, 0)); Grid.SetColumn(k3, 2); kol.Children.Add(k3);
            root.Children.Add(kol);

            // ---- komunikat
            wynik.FontSize = 13; wynik.Foreground = VelivoTlo.K(0xFF, 0xFC, 0xD3, 0x4D); wynik.TextTrimming = TextTrimming.CharacterEllipsis; wynik.Margin = new Thickness(4, 8, 4, 0); Grid.SetRow(wynik, 2);
            root.Children.Add(wynik);
            Content = root;

            szukaj.TextChanged += (s, e) => Kraje();
            Lokalizacje(); Kolumna1(); _ = OdswiezKs(); _ = WczytajKraje();
            var zegar = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            zegar.Tick += (s, e) => { Odswiez(); if (++_tik % 5 == 0) _ = OdswiezKs(); }; zegar.Start(); Odswiez();
            Closing += (s, e) => { e.Cancel = true; Hide(); };   // zamknięcie okna = program dalej przy zegarze (telewizja gra)
        }

        // Thumb musi być właściwością Track, czego FrameworkElementFactory nie umie - szablon z tekstu (jak Echo Sync): cienki, ciemny pasek zamiast jasnego systemowego
        static ControlTemplate SzablonPaska() => (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate TargetType='ScrollBar' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
            "<Grid Background='Transparent'><Track x:Name='PART_Track' Orientation='{TemplateBinding Orientation}'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
            "<Border x:Name='k' CornerRadius='4' Background='#70FFFFFF' Margin='2'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='k' Property='Background' Value='#B0FFFFFF'/></Trigger></ControlTemplate.Triggers>" +
            "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid>" +
            "<ControlTemplate.Triggers><Trigger Property='Orientation' Value='Vertical'><Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='True'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

        // 🌍 kolumna 1: bez konta Mullvad - pole numeru konta; z kontem - szukanie, kraje (przewijane w ramce) i miasta
        void Kolumna1()
        {
            kol1.Children.Clear();
            if (!Mullvad.MaKonto)
            {
                kol1.Children.Add(T(Tr("Wybór kraju i miasta daje Mullvad (płatny VPN na WireGuard, ok. 5 € miesięcznie, bez e-maila). Wpisz numer konta Mullvad (16 cyfr, mullvad.net → Konto) – ten komputer zajmie jedno z 5 urządzeń na koncie. Bez konta: „✨ Darmowy WARP” niżej (zawsze najbliższy kraj)."), 13, VelivoTlo.Szary));
                var konto = Pole(); kol1.Children.Add(konto);
                kol1.Children.Add(Przycisk(Tr("💾 Zapisz konto Mullvad"), async () =>
                {
                    if (_zajety) return; _zajety = true;
                    try { Info(await Mullvad.Zaloguj(konto.Text, Postep)); if (Mullvad.MaKonto) { Kolumna1(); await WczytajKraje(); } }
                    finally { _zajety = false; }
                }, 13));
                return;
            }
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            (szukaj.Parent as Panel)?.Children.Remove(szukaj); szukaj.ToolTip = Tr("Szukaj kraju albo miasta"); g.Children.Add(szukaj);
            var wy = Przycisk("👤", () =>
            {
                if (MessageBox.Show(this, Tr("Konto Mullvad: ") + Mullvad.Konto + Tr("\n\nUsunąć zapisany numer konta i klucz z tego komputera?\nUrządzenie zostaje na koncie Mullvad – usuniesz je na mullvad.net (Konto → Urządzenia)."), "Velivo Privacy", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                Mullvad.Wyloguj(); Kolumna1();
            }, 13);
            wy.ToolTip = Tr("Konto Mullvad ") + Mullvad.Konto + Tr(" – kliknij, żeby wylogować"); wy.Margin = new Thickness(6, 0, 0, 8); Grid.SetColumn(wy, 1); g.Children.Add(wy);
            kol1.Children.Add(g);
            var lista = new StackPanel(); (kraje.Parent as Panel)?.Children.Remove(kraje); (miasta.Parent as Panel)?.Children.Remove(miasta);
            lista.Children.Add(kraje); lista.Children.Add(miasta);
            kol1.Children.Add(new ScrollViewer { Content = lista, Height = 210, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        }

        async Task WczytajKraje()
        {
            if (!Mullvad.MaKonto) return;
            try { _kraje = await Mullvad.Lista(); }
            catch (Exception ex) { Info(Tr("❌ Lista krajów niedostępna: ") + ex.Message + (await KillSwitch.Aktywny() && !Vpn.Dziala ? Tr(" (Kill Switch blokuje internet – włącz VPN)") : "")); }
            Kraje();
        }

        void Kraje()
        {
            kraje.Children.Clear(); miasta.Children.Clear();
            var f = szukaj.Text.Trim();
            foreach (var k0 in _kraje.Where(x => f.Length == 0 || x.Nazwa.Contains(f, StringComparison.CurrentCultureIgnoreCase) || x.Miasta.Any(m => m.Nazwa.Contains(f, StringComparison.CurrentCultureIgnoreCase))))
            {
                var k = k0;
                var b = Przycisk(k.Kod.ToUpperInvariant() + "  " + k.Nazwa, () => Miasta(k), 13, Vpn.Aktywna.StartsWith("Mullvad – " + k.Nazwa + ","));
                b.ToolTip = k.Nazwa + " – " + string.Join(", ", k.Miasta.Select(m => m.Nazwa));
                kraje.Children.Add(b);
            }
            if (_kraje.Count == 0) kraje.Children.Add(T(Tr("Pobieram listę krajów…"), 12, VelivoTlo.Szary));
        }

        void Miasta(Mullvad.Kraj k)
        {
            miasta.Children.Clear();
            if (k.Miasta.Count == 1) { _ = Polacz(k, k.Miasta[0]); return; }
            var t = T("📍 " + k.Nazwa + Tr(" – miasto:"), 13, VelivoTlo.Szary); t.Width = 300; miasta.Children.Add(t);
            foreach (var m0 in k.Miasta) { var m = m0; miasta.Children.Add(Przycisk(m.Nazwa, async () => await Polacz(k, m), 13)); }
        }

        async Task Polacz(Mullvad.Kraj k, Mullvad.Miasto m)
        {
            if (_zajety) return; _zajety = true;
            try
            {
                var w = await Mullvad.Polacz(k, m, dom.IsChecked == true, Postep);
                if (Vpn.Dziala && await KillSwitch.Aktywny()) { var r = await KillSwitch.Zastosuj(); if (!r.ok) w += Tr("  ⚠ Kill Switch: ") + r.tekst; }
                Info(w); Lokalizacje(); Kraje(); _ = OdswiezIp();
            }
            catch (Exception ex) { Info("❌ " + ex.Message); }
            finally { _zajety = false; }
        }

        void Zapisz()
        {
            var a = adres.Text.Trim();
            if (a.Length > 0) try { Posrednik.Uri(a, out _); } catch (Exception) { Info(Tr("❌ Nieprawidłowy adres – wpisz np. 1.2.3.4:1080")); return; }
            Posrednik.Adres = a;
            bool on = wl.IsChecked == true && a.Length > 0; wl.IsChecked = on;
            Program.Znak(on); _tv = null;
            Info(on ? Tr("✅ Zapisane – telewizja Velivo idzie przez pośrednika. Przełącz kanał, żeby zadziałało od razu.") : Tr("Zapisane – telewizja Velivo idzie wprost (dostawca widzi adres domu)."));
        }

        bool? _tv;
        void Odswiez()
        {
            bool on = wl.IsChecked == true && Posrednik.Wlaczona;
            bool v = Vpn.Dziala;
            if (v != _bylVpn || (DateTime.UtcNow - _ipKiedy).TotalMinutes > 10) { _bylVpn = v; _ = OdswiezIp(); }   // VPN włączony / wyłączony / nowa lokalizacja (tunel na chwilę znika) - adresy od nowa
            bool tv = on || v && Vpn.TvDom; if (tv != _tv) { _tv = tv; Program.Znak(tv); }   // VPN: telewizja Velivo przez ten program, łączem domu
            ((TextBlock)vpnBtn.Child).Text = v ? Tr("⚪ Wyłącz VPN") : Tr("🟢 Włącz VPN");
            stan.Text = v ? Tr("🟢 VPN włączony – ") + Vpn.Aktywna : Vpn.MaConf ? Tr("⚪ VPN wyłączony – komputer pod adresem domu") : Tr("⚪ VPN: wybierz kraj albo „Darmowy WARP”");
            stan.Foreground = v ? Zielony : VelivoTlo.Tekst;
            stanMaly.Text = (ks.IsChecked == true ? Tr("Kill Switch: włączony") : Tr("Kill Switch: wyłączony")) + Tr("  ·  Telewizja Velivo: ") + (on ? Tr("przez pośrednika") : tv ? Tr("łączem domu") : v ? Tr("przez VPN") : Tr("zwykłym łączem"))
                + (vVpn.Text.Length > 1 ? Tr("  ·  Ostatni pomiar: ") + vVpn.Text + Tr(" przez VPN") : "");
            ruch.Text = Posrednik.Wlaczona || Interlocked.Read(ref Posrednik.Bajty) > 0 ? Tr("Przez pośrednika: ") + (Interlocked.Read(ref Posrednik.Bajty) / 1048576.0).ToString("0.0") + " MB" + (Posrednik.Ostatni.Length > 0 ? " · " + Posrednik.Ostatni : "") : "";
        }

        internal void Pokaz() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    }
}
