using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Velivo
{
    // okno i zasobnik programu Velivo Audio Balance for Windows
    sealed partial class AbMain : IDisposable
    {
        static readonly string SetFile = Path.Combine(App.DataDir, "ustawienia.json");
        Dictionary<string, string> set = new Dictionary<string, string>();
        internal AbEngine Eng => eng;
        internal string Get(string k) => KluczeZrodla.Contains(k) && Akt is { } a && a.U.TryGetValue(k, out var z) ? z : Ogolne(k);   // 📋 zapisane ustawienia grającego źródła wygrywają z ogólnymi
        // 🤖 tryb ogólny (po starcie, gdy nic nie gra i dla wszystkiego bez zapisanych ustawień) to FULL AUTO, chyba że wybierzesz MANUAL albo „⭐ Ustaw jako domyślne” (właściciel 2026-12-21; do 22.12 program po starcie pokazywał MANUAL i −18)
        string Ogolne(string k) => k == "full-auto" ? Ogolne("full-auto-zrodla") ?? "1" : set.TryGetValue(k, out var v) ? v : null;
        // 👤 profil dla SI: Twój profil, siła i wybrany korektor – SI uczy się osobno dla każdego zestawu (zmiana = od razu poprawka nauczona dla niego)
        void ProfilSi() { if (eng?.Si != null) eng.Si.Profil = (Get("profil") ?? "auto") + "/" + (Get("sila") ?? SilaDef) + "/" + (EqWl ? eqProfil ?? EqTeraz : "bez-eq") + (FullAuto ? "/auto" : ""); }   // brzmienie przełączone samo przez Velivo Sonic nie zmienia profilu SI – tylko Twój wybór
        internal void Put(string k, string v) { if (odswiezanie) return; if (KluczeZrodla.Contains(k) && !eqAutoTrwa && ZapisDla() is string zr) { PutZrodlo(zr, k, v); return; } set[k == "full-auto" ? "full-auto-zrodla" : k] = v; if (k == "profil" || k == "sila" || k == "eq" || k == "eq-nazwa") ProfilSi(); try { Directory.CreateDirectory(App.DataDir); File.WriteAllText(SetFile, JsonSerializer.Serialize(set)); } catch (Exception ex) { App.LogError(ex); } }

        readonly AbEngine eng = new AbEngine();
        Window win; System.Windows.Forms.NotifyIcon tray; DispatcherTimer tm; EventWaitHandle showEv;
        static readonly Brush Bg = Velivo.VelivoTlo.Tlo(), Fg = new SolidColorBrush(Color.FromRgb(0xE6, 0xE8, 0xF0)), Dim = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xB4)),
            BtnBg = new SolidColorBrush(Color.FromRgb(0x24, 0x27, 0x34)), Acc = new SolidColorBrush(Color.FromRgb(0x7C, 0x5C, 0xFF)), Ok = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)), Bad = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));

        internal static void SignalShow() { try { using var ev = EventWaitHandle.OpenExisting("VelivoAudioBalance.Pokaz"); ev.Set(); } catch (Exception) { } }

        public AbMain(bool hidden)
        {
            try { if (File.Exists(SetFile)) set = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SetFile)) ?? set; } catch (Exception ex) { App.LogError(ex); }
            ZapisaneWczytaj();   // 📋 zapisane ustawienia filmów, kanałów i programów (przy pierwszym starcie przenosi dawne cele SI, kompresor i bardzo ciche dla programów)
            foreach (var w in zapisane.Values) w.U.TryAdd("full-auto", set.TryGetValue("full-auto", out var st) ? st : "0");   // dawne wpisy bez zapisanego trybu działają tak jak dotąd
            AbPremium.Init(Get, Put);   // ⭐ przed Apply - ustawienia Premium zależą od licencji
            MainWindow.Host = this;   // wspólny kod kompresora i bardzo cichych (Configure przy starcie) czyta ustawienia przez Host - musi być ustawiony przed Apply
            try { File.Delete(Path.Combine(App.DataDir, "lektor-wyjscie.txt")); } catch (Exception) { }   // dawna droga lektora z pominięciem kabla - przy filtrze lektor gra zwyczajnie
            Apply();
            BuildWindow(); widget = new AbWidget(this); BuildTray();
            premOst = AbPremium.Ma; PremiumKontrola();   // ⭐ pasek i kłódki od razu (wersja z instalatora - wszystko odblokowane)
            if (Get("widzet") == "1") widget.Show();   // widżet wraca na pulpit po ponownym uruchomieniu
            showEv = new EventWaitHandle(false, EventResetMode.AutoReset, "VelivoAudioBalance.Pokaz");
            var zamknijEv = new EventWaitHandle(false, EventResetMode.AutoReset, "VelivoAudioBalance.Zamknij");   // 🔚 instalator (aktualizacja) prosi o zamknięcie - porządnie, nie do zasobnika
            new Thread(() => { while (showEv != null) { try { int i = WaitHandle.WaitAny(new WaitHandle[] { showEv, zamknijEv }, 1000); if (i == 0) win.Dispatcher.BeginInvoke(new Action(Show)); else if (i == 1) { win.Dispatcher.BeginInvoke(new Action(Exit)); return; } } catch (Exception) { return; } } }) { IsBackground = true }.Start();
            if (Get("wlaczony") != "0") StartEngine();
            if ((!AbEngine.FiltrZainstalowany() || FiltrDoWpiecia()) && Get("filtr-odmowa") != "1" && FiltrInstalator != null) FiltrWlacz();   // 🎚 samo: Velivo Sonic (zgoda w oknie Windows - wybór użytkownika)
            if (!hidden || !eng.Running) Show();
            if (AbPremium.Sklep) AbPremium.Sprawdz().ContinueWith(_ => win.Dispatcher.BeginInvoke(new Action(() => { premOst = !AbPremium.Ma; PremiumKontrola(); })));   // licencja ze sklepu w tle
        }

        // 🎚 Velivo Sonic: instalator filtra (z prawami administratora) wpina go we wszystkie prawdziwe wyjścia; po wpięciu Audio Balance bierze dźwięk z filtra
        const string SonicStrona = "https://mic0078.github.io/Velivo-1.22/velivo-sonic.html";   // strona Velivo Sonic (gdy pobranie się nie uda)
        const string SonicPlik = "https://github.com/mic0078/Velivo-1.22/releases/latest/download/Velivo-Sonic-Setup-1.24.exe";   // oficjalne wydanie Velivo (GitHub, https)
        bool sonicTrwa;
        // 🎚 Store Edition: na prośbę użytkownika - pobranie instalatora Velivo Sonic, instalacja (jedno „Tak” Windows), Audio Balance od nowa już z silnikiem
        async void SonicZainstaluj()
        {
            if (sonicTrwa) return; sonicTrwa = true;
            void Napis(string t, Brush b) { status.Text = t; status.Foreground = b; status.Visibility = Visibility.Visible; }
            try
            {
                Napis(L.T("● Pobieram Velivo Sonic…"), Dim);
                var plik = Path.Combine(Path.GetTempPath(), "Velivo-Sonic-Setup-1.24.exe");
                using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(3) })
                {
                    var b = await http.GetByteArrayAsync(SonicPlik);
                    if (b.Length < 500_000 || b[0] != (byte)'M' || b[1] != (byte)'Z') throw new IOException(L.T("pobrany plik nie jest instalatorem"));
                    await File.WriteAllBytesAsync(plik, b);
                }
                Napis(L.T("● Instaluję Velivo Sonic – odpowiedz „Tak” w oknie Windows…"), Dim);
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(plik, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = true });
                if (p != null) await System.Threading.Tasks.Task.Run(() => p.WaitForExit());
                if (p == null || p.ExitCode != 0 || !AbEngine.FiltrZainstalowany()) { Napis(L.T("● Velivo Sonic nie został zainstalowany – kliknij tutaj, aby spróbować ponownie"), Bad); return; }
                Put("sonic-swiezo", "1");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath ?? "", "--restart") { UseShellExecute = false });
                Exit();
            }
            catch (System.ComponentModel.Win32Exception) { Napis(L.T("● Velivo Sonic nie został zainstalowany – kliknij tutaj, aby spróbować ponownie"), Bad); }   // „Nie” w oknie Windows
            catch (Exception ex)
            {
                App.LogError(ex); Napis(L.T("● Nie udało się pobrać Velivo Sonic – otwieram stronę pobierania"), Bad);
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SonicStrona) { UseShellExecute = true }); } catch (Exception) { }
            }
            finally { sonicTrwa = false; }
        }
        static string FiltrInstalator => new[] { Path.Combine(AppContext.BaseDirectory, "VelivoApoInstalator.exe"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo", "APO", "VelivoApoInstalator.exe") }.FirstOrDefault(File.Exists);
        // 🎚 nowa wersja filtra obok programu (po aktualizacji) albo filtr jeszcze nic nie zapisał - wpięcie od nowa samo, raz na wersję
        static string FiltrObok => Path.Combine(AppContext.BaseDirectory, "VelivoApo.dll");
        string FiltrZnak() { try { return File.GetLastWriteTimeUtc(FiltrObok).Ticks.ToString(); } catch (Exception) { return ""; } }
        bool FiltrDoWpiecia()
        {
            try
            {
                if (!File.Exists(FiltrObok)) return false;
                var pf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo", "APO", "VelivoApo.dll");
                if (!File.Exists(pf) || !File.ReadAllBytes(pf).SequenceEqual(File.ReadAllBytes(FiltrObok))) return true;
                var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "APO", "filtr.log");
                return !File.Exists(log) && Get("filtr-proba") != FiltrZnak();
            }
            catch (Exception) { return false; }
        }
        void FiltrWlacz()
        {
            var f = FiltrInstalator; Put("filtr-proba", FiltrZnak());
            if (f == null) { SonicZainstaluj(); return; }   // 🎚 Store Edition (sklep): silnik Velivo Sonic osobnym instalatorem - pobranie i instalacja po kliknięciu
            try
            {
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f, "--wszystkie") { UseShellExecute = true, Verb = "runas" });
                status.Text = L.T("● Wpinam Velivo Sonic…"); status.Foreground = Dim;
                System.Threading.Tasks.Task.Run(() => p?.WaitForExit()).ContinueWith(_ => win.Dispatcher.BeginInvoke(new Action(() => { Put("filtr-odmowa", ""); StartEngine(); })));
            }
            catch (Exception) { Put("filtr-odmowa", "1"); Status(); status.Text = L.T("● Filtr Velivo nie został włączony (odmowa w oknie Windows) – możesz go włączyć przyciskiem niżej"); status.Foreground = Dim; }
        }
        // 🗑 Velivo Sonic wypięty ze wszystkich głośników (ten sam pomocnik co przy wpinaniu, jedno „Tak” administratora) - także wersja ze sklepu, której odinstalowanie filtra nie usuwa
        void FiltrUsun()
        {
            var f = FiltrInstalator; if (f == null) return;
            if (!Pytaj(L.T("Usunąć Velivo Sonic?"), L.T("Velivo Sonic zostanie wypięty ze wszystkich głośników i słuchawek. Dźwięk Windows wróci do stanu sprzed instalacji, a Audio Balance przestanie go poprawiać.\n\nWindows zapyta raz o zgodę administratora. Włączysz go z powrotem przyciskiem „Włącz Velivo Sonic”."), L.T("🗑 Usuń"))) return;
            try
            {
                var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f, "--usun-wszystkie") { UseShellExecute = true, Verb = "runas" });
                status.Text = L.T("● Usuwam Velivo Sonic…"); status.Foreground = Dim;
                System.Threading.Tasks.Task.Run(() => p?.WaitForExit()).ContinueWith(_ => win.Dispatcher.BeginInvoke(new Action(() => { Put("filtr-odmowa", "1"); App.LogInfo("Velivo Sonic usunięty z głośników"); eng.Stop(); StartEngine(); })));   // bez samoczynnego wpinania przy następnym starcie
            }
            catch (Exception) { Status(); }   // odmowa w oknie Windows - nic się nie zmienia
        }
        // pytanie w oknie Velivo (zamiast szarego okna Windows): tytuł, opis, przycisk czynności i Anuluj
        bool Pytaj(string tytul, string tekst, string ok, Window wl = null, bool grozny = true, string nie = null)
        {
            var w = new Window { Title = "Velivo Audio Balance", Owner = wl ?? win, Topmost = (wl ?? win)?.Topmost == true, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var p = new StackPanel { Margin = new Thickness(18), MaxWidth = 440 };
            p.Children.Add(new TextBlock { Text = tytul, Foreground = Fg, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            p.Children.Add(new TextBlock { Text = tekst, Foreground = Fg, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
            bool res = false; var bw = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, HorizontalAlignment = HorizontalAlignment.Right };   // oba przyciski tej samej wielkości
            if (nie != "") { var bn = Mk(nie ?? L.T("Anuluj"), () => w.Close()); bn.Margin = new Thickness(0, 0, 4, 0); bw.Children.Add(bn); }   // "" = tylko informacja, jeden przycisk
            var by = Mk(ok, () => { res = true; w.Close(); }); if (grozny) Grozny(by); by.Margin = new Thickness(4, 0, 0, 0); bw.Children.Add(by); p.Children.Add(bw);
            w.Content = p; w.ShowDialog(); return res;
        }
        static void Grozny(Button b) { b.Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x2A, 0x34)); if (b.Content is TextBlock t) t.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0xDC)); }   // czynność nieodwracalna - przygaszona czerwień
        // ⭐ Premium: stan na pasku i kłódki na kartach; przy zmianie (koniec próby, zakup) ustawienia od nowa
        TextBlock premTxt; Button premBtn; readonly System.Collections.Generic.List<UIElement> zamki = new System.Collections.Generic.List<UIElement>(); bool premOst; DateTime premAt;
        void PremiumKontrola()
        {
            bool ma = AbPremium.Ma;
            if (premTxt != null)
            {
                premTxt.Text = AbPremium.Proba ? string.Format(L.T("⭐ Premium – próba: zostało {0} dni"), AbPremium.DniZostalo) : "";
                premTxt.Visibility = premTxt.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                premBtn.Visibility = AbPremium.Platne && AbPremium.Sklep && !AbPremium.Kupione ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (var z in zamki) z.Visibility = ma ? Visibility.Collapsed : Visibility.Visible;
            if (ma != premOst) { premOst = ma; if (!ma && eng.Rec != null) ToggleRec(); Apply(); }
        }
        // karta Premium: zasłona z kłódką, opisem i zakupem (ukryta, gdy Premium jest)
        void Zamek(Border karta, string tytul, string opis)
        {
            var tresc = karta.Child; karta.Child = null;
            var z = new Border { Background = new SolidColorBrush(Color.FromArgb(0xC8, 0x0E, 0x10, 0x1A)), CornerRadius = new CornerRadius(10), Margin = new Thickness(-12), Visibility = Visibility.Collapsed };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20) };
            sp.Children.Add(new TextBlock { Text = tytul, Foreground = Fg, FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = opis, Foreground = Dim, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 10) });
            var b = Mk(L.T("⭐ Kup Premium"), PremiumOkno); Zloty(b); b.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(b);
            z.Child = sp; karta.Child = new Grid { Children = { tresc, z } }; zamki.Add(z);
        }
        static void Zloty(Button b) { b.Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xB4, 0x29)); if (b.Content is TextBlock t) { t.Foreground = new SolidColorBrush(Color.FromRgb(0x1B, 0x13, 0x00)); t.FontWeight = FontWeights.SemiBold; } }
        // okno zakupu: co daje Premium i zakup w Microsoft Store
        void PremiumOkno()
        {
            if (!AbPremium.Platne || !AbPremium.Sklep) return;
            var w = new Window { Title = "Velivo Audio Balance Premium", Owner = win, Topmost = win?.Topmost == true, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var p = new StackPanel { Margin = new Thickness(18), MaxWidth = 480 };
            p.Children.Add(new TextBlock { Text = "⭐ Velivo Audio Balance Premium", Foreground = Fg, FontSize = 16, FontWeight = FontWeights.SemiBold });
            p.Children.Add(new TextBlock { Text = AbPremium.Proba ? string.Format(L.T("Próba – zostało {0} dni. Jednorazowy zakup – na zawsze, bez subskrypcji."), AbPremium.DniZostalo) : L.T("Jednorazowy zakup – na zawsze, bez subskrypcji."), Foreground = Dim, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) });
            foreach (var t in new[] { L.T("🤖 FULL AUTO i 🧠 SI Velivo Sonic"), L.T("🗜 Kompresor wstępny i wtyczki VST3"), L.T("🎛 Korektor 10-pasmowy i bardzo ciche nagrania"), L.T("⏺ Nagrywanie i poprawianie plików") })
                p.Children.Add(new TextBlock { Text = "• " + t, Foreground = Fg, FontSize = 13, Margin = new Thickness(0, 2, 0, 2) });
            var info = new TextBlock { Foreground = Ostrz, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed }; p.Children.Add(info);
            var bw = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var bn = Mk(L.T("Później"), () => w.Close()); bn.Margin = new Thickness(0, 0, 8, 0); bw.Children.Add(bn);
            Button bk = null;
            bk = Mk(L.T("Kup w Microsoft Store"), async () =>
            {
                bk.IsEnabled = false; var h = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                var r = await AbPremium.Kup(h); bk.IsEnabled = true;
                if (r == null) { w.Close(); PremiumKontrola(); Toast(L.T("⭐ Dziękujemy – Premium włączone")); return; }
                if (r.Length > 0) { info.Text = r; info.Visibility = Visibility.Visible; }
            }); Zloty(bk); bw.Children.Add(bk); p.Children.Add(bw);
            w.Content = p;
            w.Loaded += async (s, e) => { var c = await AbPremium.Cena(new System.Windows.Interop.WindowInteropHelper(w).Handle); if (!string.IsNullOrEmpty(c) && bk.Content is TextBlock tb) tb.Text = L.T("Kup w Microsoft Store") + " – " + c; };
            w.ShowDialog();
        }
        void StartEngine()
        {
            eng.Start();
            Status();
        }

        // ustawienia → silnik
        internal void Toast(string t) { status.Text = t; status.Foreground = Ok; }
        // okienko z polem tekstowym (nazwa ustawienia) - nad oknem, z którego wywołane
        internal string Ask(string text, string def, Window owner)
        {
            var w = new Window { Title = "Velivo Audio Balance", Owner = owner ?? win, Topmost = (owner ?? win)?.Topmost == true, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var p = new StackPanel { Margin = new Thickness(14), MinWidth = 300 }; p.Children.Add(T(text));
            var tb = new TextBox { Text = def ?? "", Margin = new Thickness(0, 4, 0, 10) }; p.Children.Add(tb);
            string res = null; var bw = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            bw.Children.Add(Mk("OK", () => { res = tb.Text; w.Close(); })); bw.Children.Add(Mk(L.T("Anuluj"), () => w.Close())); p.Children.Add(bw);
            w.Content = p; w.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); }; w.ShowDialog(); return res;
        }
        // domyślne po instalacji i po „↺ Domyślne” (wybór właściciela 2027-01-01, zrzut): siła Normalnie, cel −18 LUFS także w FULL AUTO, korektor włączony (Muzyka), bardzo ciche nagrania +6 dB poniżej −39 LUFS; kompresor – MainWindow.AbPreStartDef
        const string SilaDef = "normal", EqDef = "3,2,0,-1,-1,0,1,2,3,3", EqNazwaDef = "muzyka"; const float CelDef = -18, CelAutoDef = -18; const double CichyDbDef = 6, CichyProgDef = -39;   // cele MANUAL i FULL AUTO są niezależne, tylko na starcie takie same
        string EqTeraz => Get("eq-nazwa") ?? (Get("eq-db") == null ? EqNazwaDef : "");   // nazwa brzmienia korektora; "" = własne
        bool EqWl => (Get("eq") ?? "1") == "1";
        // rodzaje brzmienia korektora (31 Hz … 16 kHz, dB); domyślne = Muzyka (EqDef)
        static (string k, string n, double[] g)[] EqRodzaje => new[] {   // właściwość - nazwy w bieżącym języku programu
            ("plasko", L.T("Płasko"), new double[10]),
            ("muzyka", L.T("Muzyka"), new double[] { 3, 2, 0, -1, -1, 0, 1, 2, 3, 3 }),
            ("dialogi", L.T("Dialogi"), new double[] { -4, -3, -1, 0, 2, 4, 4, 2, 0, -1 }),
            ("mowa", L.T("Wiadomości / mowa"), new double[] { -6, -5, -3, -1, 1, 3, 4, 3, 0, -2 }),
            ("kino", L.T("Kino"), new double[] { 4, 3, 1, 0, -1, 0, 1, 2, 2, 1 }),
            ("noc", L.T("Noc (mniej basu, czytelny głos)"), new double[] { -4, -3, -2, -1, 0, 2, 3, 2, 0, -2 }),
            ("bas", L.T("Bas"), new double[] { 6, 5, 3, 1, 0, 0, 0, 0, 0, 0 }),
            ("mniej-basu", L.T("Mniej basu"), new double[] { -6, -5, -3, -1, 0, 0, 0, 0, 0, 0 }),
            ("soprany", L.T("Więcej sopranów"), new double[] { 0, 0, 0, 0, 0, 1, 2, 3, 4, 4 }),
            ("rock", L.T("Rock"), new double[] { 4, 3, 1, -1, -2, -1, 1, 3, 4, 4 }),
            ("pop", L.T("Pop"), new double[] { -1, 1, 3, 4, 2, 0, -1, 0, 1, 2 }),
            ("klasyczna", L.T("Klasyczna"), new double[] { 2, 1, 0, 0, 0, 0, -1, 0, 2, 3 }),
            ("jazz", L.T("Jazz"), new double[] { 3, 2, 1, 2, -1, -1, 0, 1, 2, 3 }),
            ("elektronika", L.T("Elektronika"), new double[] { 5, 4, 1, 0, -2, 1, 0, 2, 4, 5 }),
            ("laptop", L.T("Głośniki laptopa"), new double[] { -6, -4, -1, 1, 2, 2, 3, 2, 1, 0 }),
            ("sluchawki", L.T("Słuchawki"), new double[] { 2, 1, 0, 0, -1, 0, 1, 1, 0, -1 }) };
        double[] EqDb() { var c = (Get("eq-db") ?? EqDef).Split(','); var g = new double[10]; for (int i = 0; i < 10 && i < c.Length; i++) double.TryParse(c[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out g[i]); return g; }
        // 🎛 korektor 10 pasm (jak w Velivo): włącznik, suwaki ±12 dB, presety
        FrameworkElement EqPanel()
        {
            var p = new StackPanel();
            var on = new CheckBox { Style = AbStyl.Sw, IsChecked = EqWl, ToolTip = L.T("Korektor włączony") };
            on.Click += (s, e) => { Put("eq", on.IsChecked == true ? "1" : "0"); eng.Proc.EqOn = on.IsChecked == true; }; p.Children.Add(Head(L.T("🎛 Korektor (EQ)"), on));
            var grid = new Grid(); var cur = EqDb(); var sl = new Slider[10]; bool eqSet = false; ComboBox rodz = null;
            for (int i = 0; i < 10; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                double fq = AbProcessor.EqFreq[i]; var sp = new StackPanel();
                sl[i] = new Slider { Orientation = Orientation.Vertical, Minimum = -12, Maximum = 12, Value = cur[i], Height = 84, HorizontalAlignment = HorizontalAlignment.Center, TickFrequency = 1, IsSnapToTickEnabled = true, ToolTip = fq + " Hz" };
                var vt = T(cur[i].ToString("+0;-0;0"), 10, Fg); vt.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(vt); var sli = sl[i]; sli.ValueChanged += (s2, e2) => vt.Text = sli.Value.ToString("+0;-0;0");
                sp.Children.Add(sl[i]); var lab = T(fq >= 1000 ? (fq / 1000) + "k" : fq.ToString(), 10, Dim); lab.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(lab);
                Grid.SetColumn(sp, i); grid.Children.Add(sp);
                sl[i].ValueChanged += (s, e) => { var g = sl.Select(x => x.Value).ToArray(); eng.Proc.SetEq(g); Put("eq-db", string.Join(",", g.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)))); if (!eqSet && rodz != null) { Put("eq-nazwa", ""); rodz.SelectedIndex = -1; } };   // suwak ruszony ręcznie - własne brzmienie
            }
            p.Children.Add(grid);
            // 🎚 rodzaje brzmienia - jedna lista (okno nie rośnie); wybór zapamiętany, ręczny suwak = „własne”
            rodz = new ComboBox { Margin = new Thickness(0, 6, 0, 0), ToolTip = L.T("Rodzaj brzmienia – ustawia wszystkie suwaki korektora. Ręczna zmiana suwaka = własne brzmienie.") };
            // 💾 własne brzmienia użytkownika (eq-wlasne: „nazwa|dB,dB,…” rozdzielone „;”) – na liście pod wbudowanymi
            Dictionary<string, double[]> Wlasne()
            {
                var d = new Dictionary<string, double[]>();
                foreach (var w in (Get("eq-wlasne") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var c = w.Split('|'); if (c.Length != 2) continue; var v = c[1].Split(','); if (v.Length != 10) continue; var g = new double[10];
                    for (int i = 0; i < 10; i++) double.TryParse(v[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out g[i]);
                    d[c[0]] = g;
                }
                return d;
            }
            void ZapiszWlasne(Dictionary<string, double[]> d) => Put("eq-wlasne", string.Join(";", d.Select(x => x.Key + "|" + string.Join(",", x.Value.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture))))));
            Button usun = null; bool budowa = false;
            void Lista(string wybor)
            {
                budowa = true; rodz.Items.Clear();
                foreach (var (k, nm, g) in EqRodzaje) rodz.Items.Add(new ComboBoxItem { Content = nm, Tag = k });
                foreach (var n in Wlasne().Keys.OrderBy(x => x)) rodz.Items.Add(new ComboBoxItem { Content = "★ " + n, Tag = "u:" + n });
                rodz.SelectedItem = rodz.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == wybor);
                usun.IsEnabled = wybor != null && wybor.StartsWith("u:"); budowa = false;
            }
            rodz.SelectionChanged += (s, e) =>
            {
                if (budowa || !(rodz.SelectedItem is ComboBoxItem it)) return; var k = (string)it.Tag;
                var g = k.StartsWith("u:") ? (Wlasne().TryGetValue(k.Substring(2), out var w) ? w : null) : EqRodzaje.First(x => x.k == k).g; if (g == null) return;
                eqSet = true; for (int i = 0; i < 10; i++) sl[i].Value = g[i]; eqSet = false; if (!eqAutoTrwa) eqProfil = k; Put("eq-nazwa", k); usun.IsEnabled = k.StartsWith("u:");
                if (!eqAutoTrwa) SiEqZapamietaj(k);   // 👤 Twój wybór – Velivo Sonic zapamiętuje go dla tego, co teraz gra
            };
            // 🎚 Velivo Sonic przełącza brzmienie samo (Twój wcześniejszy wybór): płynnie w ok. 1 s, potem suwaki i lista
            eqAuto = k =>
            {
                var g = k.StartsWith("u:") ? (Wlasne().TryGetValue(k.Substring(2), out var w) ? w : null) : EqRodzaje.FirstOrDefault(x => x.k == k).g; if (g == null) return;
                var od = sl.Select(x => x.Value).ToArray(); int krok = 0; var tm2 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                tm2.Tick += (s, e) =>
                {
                    krok++; double f = Math.Min(1, krok / 20.0); eng.Proc.SetEq(od.Select((v, i) => v + (g[i] - v) * f).ToArray());
                    if (f < 1) return; tm2.Stop(); eqJedzie = null;
                    eqAutoTrwa = true; var it = rodz.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == k); if (it != null) rodz.SelectedItem = it; eqAutoTrwa = false;
                };
                tm2.Start();
            };
            var zap = Mk("💾", () =>
            {
                var n = Ask(L.T("Nazwa brzmienia:"), L.T("Moje brzmienie"), win)?.Replace("|", " ").Replace(";", " ").Trim(); if (string.IsNullOrEmpty(n)) return;
                var d = Wlasne(); d[n] = sl.Select(x => x.Value).ToArray(); ZapiszWlasne(d); Put("eq-nazwa", "u:" + n); Lista("u:" + n);
            }, L.T("Zapisz jako… – obecne ustawienie suwaków jako Twoje brzmienie (na liście ze znakiem ★)."));
            usun = Mk("🗑", () =>
            {
                if (!(rodz.SelectedItem is ComboBoxItem it) || !((string)it.Tag).StartsWith("u:")) return; var n = ((string)it.Tag).Substring(2);
                if (MessageBox.Show(win, L.T("Usunąć brzmienie „") + n + "”?", "Velivo Audio Balance", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                var d = Wlasne(); d.Remove(n); ZapiszWlasne(d); Put("eq-nazwa", ""); Lista("");
            }, L.T("Usuń – wybrane Twoje brzmienie z listy (suwaki zostają)."));
            Lista(EqTeraz);
            p.Children.Add(rodz);
            odswiez.Add(() => { on.IsChecked = EqWl; var g = EqDb(); eqSet = true; for (int i = 0; i < 10; i++) sl[i].Value = g[i]; eqSet = false; Lista(EqTeraz); });   // 📋 inne źródło / wczytane ustawienia
            // ⚡ szybkie brzmienia jednym kliknięciem; ★ Moje = kolejne Twoje zapisane brzmienie
            var szyb = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; var kaf = new List<(Button b, string k)>();
            foreach (var (k, nm) in new[] { ("muzyka", L.T("Muzyka")), ("kino", L.T("Kino")), ("dialogi", L.T("Dialogi")), ("noc", L.T("Noc")), ("u:", L.T("★ Moje")) })
            {
                var kk = k; var b = Mk(nm, () =>
                {
                    var cel = kk;
                    if (kk == "u:") { var m = Wlasne().Keys.OrderBy(x => x).ToList(); if (m.Count == 0) { MessageBox.Show(win, L.T("Nie masz jeszcze swoich brzmień – ustaw suwaki i kliknij „💾” (Zapisz jako…)."), "Velivo Audio Balance"); return; } var teraz = EqTeraz; int i = m.FindIndex(x => "u:" + x == teraz); cel = "u:" + m[(i + 1) % m.Count]; }
                    rodz.SelectedItem = rodz.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == cel);
                }, kk == "u:" ? L.T("Twoje zapisane brzmienia – każde kliknięcie przełącza na kolejne.") : null);
                b.Margin = new Thickness(0, 0, 5, 5); b.Padding = new Thickness(9, 4, 9, 4); kaf.Add((b, kk)); szyb.Children.Add(b);
            }
            foreach (var b in new[] { zap, usun }) { b.Margin = new Thickness(0, 0, 5, 5); b.Padding = new Thickness(8, 4, 8, 4); szyb.Children.Add(b); }   // 💾 / 🗑 w tym samym rzędzie - karta nie rośnie
            void Kafle() { var t = EqTeraz; foreach (var (b, k) in kaf) b.Background = (k == "u:" ? t.StartsWith("u:") : k == t) ? Acc : BtnBg; }
            rodz.SelectionChanged += (s, e) => Kafle(); Kafle(); p.Children.Add(szyb);
            // 📈 krzywa brzmienia: kształt korektora od basu do sopranów, zmienia się z suwakami; wypełnia resztę karty (okno nie rośnie)
            var kr = new Canvas { MinHeight = 40, Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1A, 0x25)), ClipToBounds = true, Margin = new Thickness(0, 4, 0, 0), ToolTip = L.T("Krzywa brzmienia: nad linią przerywaną – podbite, pod nią – ścięte.") };
            var zero = new System.Windows.Shapes.Line { Stroke = new SolidColorBrush(Color.FromRgb(0x3A, 0x41, 0x57)), StrokeDashArray = new DoubleCollection { 3, 3 } };
            var lin = new System.Windows.Shapes.Polyline { Stroke = new SolidColorBrush(Color.FromRgb(0x2D, 0xD4, 0xBF)), StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round };
            var lb = T(L.T("bas"), 9, Dim); var ls = T(L.T("soprany"), 9, Dim);
            kr.Children.Add(zero); kr.Children.Add(lin); kr.Children.Add(lb); kr.Children.Add(ls);
            void Krzywa()
            {
                double w = kr.ActualWidth, h = kr.ActualHeight; if (w < 10 || h < 10) return; double sr = (h - 12) / 2, sk = sr / 12;
                zero.X1 = 0; zero.X2 = w; zero.Y1 = zero.Y2 = sr + 2; var pts = new PointCollection();
                for (int i = 0; i < 10; i++) pts.Add(new Point(8 + i * (w - 16) / 9, sr + 2 - sl[i].Value * sk)); lin.Points = pts;
                Canvas.SetLeft(lb, 4); Canvas.SetTop(lb, h - 13); Canvas.SetRight(ls, 4); Canvas.SetTop(ls, h - 13);
            }
            kr.SizeChanged += (s, e) => Krzywa(); foreach (var x in sl) x.ValueChanged += (s, e) => Krzywa();
            var o = new Grid(); o.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); o.RowDefinitions.Add(new RowDefinition());
            o.Children.Add(p); Grid.SetRow(kr, 1); o.Children.Add(kr); return o;
        }
        // 🎵 poprawianie własnych plików (dla muzyka): WAV / MP3 / FLAC / M4A → „(Audio Balance).wav” 32-bit 48 kHz, te same ustawienia co dźwięk Windows
        Window filesWin; AbOdsluch od; Dictionary<string, string> lastSnap; readonly Stack<Dictionary<string, string>> hist = new Stack<Dictionary<string, string>>(); bool undoing;
        void ShowFiles()
        {   // 🎵 osobne okno (właściciel): poprawianie plików niezależnie od okna podglądu
            if (filesWin != null) { filesWin.Show(); filesWin.Activate(); return; }
            filesWin = new Window { Title = L.T("Velivo Audio Balance – popraw pliki"), Width = Math.Min(1100, SystemParameters.WorkArea.Width - 60), SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize, Background = Bg, Foreground = Fg, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI"), Icon = win.Icon };
            filesWin.Resources.MergedDictionaries.Add(AbStyl.Res);
            var c = Card(FilePanel()); c.Margin = new Thickness(14); filesWin.Content = c;
            filesWin.Closed += (s, e) => { filesWin = null; od?.Dispose(); od = null; }; Pamietaj(filesWin, "pliki", false); filesWin.Show();
        }
        FrameworkElement FilePanel()
        {
            var p = new StackPanel(); var st = T(L.T("Wynik: plik „nazwa (Audio Balance).wav” obok oryginału – WAV 32-bit, 48 kHz, bez strat. Te same ustawienia co wyżej (bez wtyczek VST3)."), 11, Dim);
            Button b = null, dirB = null; bool busy = false;
            b = Mk(L.T("📂 Wybierz pliki (dźwięk i wideo)…"), async () =>
            {
                if (busy) return;
                var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = L.T("Dźwięk i wideo") + "|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.wma;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.3gp|*.*|*.*" };
                if (Directory.Exists(Get("plik-z") ?? "")) dlg.InitialDirectory = Get("plik-z");   // ostatni folder z utworami
                if (dlg.ShowDialog(filesWin ?? win) != true) return;
                Put("plik-z", Path.GetDirectoryName(dlg.FileNames[0]));
                busy = true; string lastOut = null; int ok = 0;
                // 💾 gdzie zapisać: jeden utwór - okno „Zapisz jako” (nazwa i miejsce), kilka - folder; ostatnie miejsce zapamiętane
                string outDir = Get("plik-do"); string single = null;
                if (dlg.FileNames.Length == 1)
                {
                    var sd = new Microsoft.Win32.SaveFileDialog { Filter = "WAV 32-bit float 48 kHz|*.wav", FileName = AbPlik.DefaultName(dlg.FileNames[0]), InitialDirectory = Directory.Exists(outDir ?? "") ? outDir : Path.GetDirectoryName(dlg.FileNames[0]) };
                    if (sd.ShowDialog(filesWin ?? win) != true) { busy = false; return; }
                    single = sd.FileName; Put("plik-do", Path.GetDirectoryName(single)); DirTxt();
                }
                foreach (var f in dlg.FileNames)
                {
                    var name = Path.GetFileName(f);
                    var dst = single ?? Path.Combine(Directory.Exists(outDir ?? "") ? outDir : Path.GetDirectoryName(f), AbPlik.DefaultName(f));
                    try { lastOut = await AbPlik.Process(f, dst, Configure, x => win.Dispatcher.BeginInvoke(new Action(() => st.Text = "⏳ " + name + "  " + (int)(x * 100) + " %"))); ok++; }
                    catch (Exception ex) { App.LogError(ex); st.Text = "✖ " + name + ": " + ex.Message; st.Foreground = Bad; }
                }
                busy = false;
                if (ok > 0) { st.Text = L.T("✔ Gotowe: ") + ok + " / " + dlg.FileNames.Length; st.Foreground = Ok; try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + lastOut + "\""); } catch (Exception) { } }
            }, L.T("Poprawia wybrane utwory tymi samymi ustawieniami co dźwięk Windows i zapisuje obok oryginału."));
            // 🎧 słuchasz → podoba się → 💾 eksport (właściciel): utwór gra przez Audio Balance z bieżącymi ustawieniami, eksport zapisuje dokładnie to brzmienie
            p.Children.Add(Head(L.T("🎧 Odsłuch i eksport")));
            var nameT = T(L.T("Otwórz utwór, posłuchaj i zmieniaj ustawienia w głównym oknie – słyszysz od razu. Gdy brzmi dobrze: Eksportuj."), 11, Dim);
            var fala = new AbFala { Margin = new Thickness(0, 6, 0, 4) }; var tt = T("", 11, Dim);   // 〰 fala jak w Audacity
            fala.Seek = t => { if (od != null) { od.Pos = TimeSpan.FromSeconds(t); fala.SetPlay(t); } };
            Button play = null, exp = null, undo = null;
            var open = Mk(L.T("📂 Otwórz utwór lub film…"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Dźwięk i wideo") + "|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.wma;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.3gp|*.*|*.*" };
                if (Directory.Exists(Get("plik-z") ?? "")) d.InitialDirectory = Get("plik-z");
                if (d.ShowDialog(filesWin ?? win) != true) return;
                Put("plik-z", Path.GetDirectoryName(d.FileName));
                od?.Dispose(); od = null;
                try { od = new AbOdsluch(d.FileName); fala.Load(d.FileName); lastSnap = SoundKeys.ToDictionary(k => k, k => Get(k)); hist.Clear(); undo.IsEnabled = false; od.Toggle(); nameT.Text = "🎵 " + Path.GetFileName(d.FileName); nameT.Foreground = Fg; play.IsEnabled = exp.IsEnabled = true; }
                catch (Exception ex) { App.LogError(ex); nameT.Text = "✖ " + ex.Message; nameT.Foreground = Bad; }
                if (!eng.Running) nameT.Text += L.T("  (uwaga: Windows nie gra przez Audio Balance – słyszysz bez poprawek, eksport i tak je zastosuje)");
            });
            play = Mk("⏯", () => od?.Toggle(), L.T("Odtwarzaj / pauza")); play.IsEnabled = false;
            var stop = Mk("⏹", () => od?.Stop(), L.T("Stop"));
            exp = Mk(L.T("💾 Eksportuj…"), async () =>
            {
                if (od == null || busy) return; var src = od.File;
                var sd = new Microsoft.Win32.SaveFileDialog { Filter = "WAV 32-bit float 48 kHz|*.wav", FileName = AbPlik.DefaultName(src), InitialDirectory = Directory.Exists(Get("plik-do") ?? "") ? Get("plik-do") : Path.GetDirectoryName(src) };
                if (sd.ShowDialog(filesWin ?? win) != true) return;
                Put("plik-do", Path.GetDirectoryName(sd.FileName)); DirTxt(); busy = true;
                try { var o2 = await AbPlik.Process(src, sd.FileName, Configure, x => win.Dispatcher.BeginInvoke(new Action(() => st.Text = "⏳ " + L.T("Eksport ") + (int)(x * 100) + " %"))); st.Text = L.T("✔ Zapisano: ") + Path.GetFileName(o2); st.Foreground = Ok; try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + o2 + "\""); } catch (Exception) { } }
                catch (Exception ex) { App.LogError(ex); st.Text = "✖ " + ex.Message; st.Foreground = Bad; }
                busy = false;
            }, L.T("Zapisuje utwór z bieżącymi poprawkami do WAV 32-bit, 48 kHz (wybierasz nazwę i miejsce).")); exp.IsEnabled = false;
            // 🅰🅱 oryginał / po poprawkach (jak porównanie w Audacity) i ↺ cofnięcie ustawień do chwili otwarcia utworu; plik źródłowy nigdy nie jest zmieniany
            Button ab = null; ab = Mk(L.T("🅰🅱 Oryginał"), () => { ToggleBypass(); SetText(ab, eng.Proc.Bypass ? L.T("🅰🅱 Słyszysz ORYGINAŁ") : L.T("🅰🅱 Oryginał")); ab.Background = eng.Proc.Bypass ? Bad : BtnBg; },
                L.T("Przełącza: oryginał bez poprawek ↔ po poprawkach (porównanie)."));
            // ↶ cofanie krok po kroku (jak Ctrl+Z w Audacity): każda zmiana ustawień w czasie odsłuchu trafia na stos, „Cofnij” wraca do poprzedniej
            undo = Mk(L.T("↶ Cofnij"), () =>
            {
                if (hist.Count == 0) return; var prev = hist.Pop(); undoing = true;
                foreach (var kv in prev) { if (kv.Value == null) set.Remove(kv.Key); else Put(kv.Key, kv.Value); }
                lastSnap = prev; Apply(); undoing = false;
                st.Text = L.T("↶ Cofnięto do poprzednich ustawień (zostało kroków: ") + hist.Count + ")"; st.Foreground = Ok; undo.IsEnabled = hist.Count > 0;
            }, L.T("Cofa ostatnią zmianę ustawień (krok po kroku, także Ctrl+Z). Oryginalny plik nigdy nie jest zmieniany – eksport to zawsze nowy plik.")); undo.IsEnabled = false;
            (filesWin ?? win).PreviewKeyDown += (s2, e2) => { if (e2.Key == System.Windows.Input.Key.Z && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control) { undo.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); e2.Handled = true; } };
            // ⏺ eksport na żywo: utwór od początku przez Audio Balance (z wtyczkami VST3 i wszystkimi zmianami w trakcie), nagranie dokładnie tego, co słychać, do końca utworu
            Button live = null; live = Mk(L.T("⏺ Eksport na żywo (z VST)…"), () =>
            {
                if (od == null) return;
                if (eng.Rec != null) { var r0 = eng.Rec; eng.Rec = null; r0.Dispose(); od.Stop(); SetText(live, L.T("⏺ Eksport na żywo (z VST)…")); st.Text = L.T("✔ Zapisano: ") + Path.GetFileName(r0.Path); st.Foreground = Ok; return; }
                if (!eng.Running) { st.Text = L.T("Najpierw musi działać dźwięk (Windows gra przez Audio Balance)"); st.Foreground = Bad; return; }
                var sd = new Microsoft.Win32.SaveFileDialog { Filter = "WAV 32-bit float 48 kHz|*.wav", FileName = AbPlik.DefaultName(od.File), InitialDirectory = Directory.Exists(Get("plik-do") ?? "") ? Get("plik-do") : Path.GetDirectoryName(od.File) };
                if (sd.ShowDialog(filesWin ?? win) != true) return; Put("plik-do", Path.GetDirectoryName(sd.FileName)); DirTxt();
                if (od.Playing) od.Toggle(); od.Pos = TimeSpan.Zero;
                eng.Rec = new AbRecorder(Path.GetDirectoryName(sd.FileName), sd.FileName); od.HookEnd(); var me = od;
                me.Ended += () => win.Dispatcher.BeginInvoke(new Action(() => { if (eng.Rec != null && od == me) { var r1 = eng.Rec; eng.Rec = null; r1.Dispose(); SetText(live, L.T("⏺ Eksport na żywo (z VST)…")); st.Text = L.T("✔ Zapisano: ") + Path.GetFileName(r1.Path); st.Foreground = Ok; try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + r1.Path + "\""); } catch (Exception) { } } }));
                od.Toggle(); SetText(live, L.T("⏹ Zatrzymaj eksport")); st.Text = L.T("⏺ Eksport na żywo – gra od początku; zmiany ustawień i wtyczek słychać i zapisują się. Inne dźwięki Windows też się nagrają – wycisz je."); st.Foreground = Ok;
            }, L.T("Gra utwór od początku przez Audio Balance z wtyczkami VST3 i zapisuje dokładnie to, co słyszysz (trwa tyle, co utwór)."));
            var prow = new WrapPanel(); prow.Children.Add(open); prow.Children.Add(play); prow.Children.Add(stop); prow.Children.Add(ab); prow.Children.Add(undo); prow.Children.Add(exp); prow.Children.Add(live);
            p.Children.Add(nameT); p.Children.Add(prow); p.Children.Add(fala); p.Children.Add(tt);
            var ptm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            ptm.Tick += (s2, e2) => {
                if (lastSnap != null && !undoing) { var now = SoundKeys.ToDictionary(k => k, k => Get(k)); if (now.Any(kv => lastSnap[kv.Key] != kv.Value)) { hist.Push(lastSnap); lastSnap = now; undo.IsEnabled = true; } }   // zmiana ustawień → krok do cofnięcia
                if (od == null) return; fala.SetPlay(od.Pos.TotalSeconds); tt.Text = od.Pos.ToString(@"m\:ss") + " / " + od.Len.ToString(@"m\:ss"); };
            ptm.Start(); p.Unloaded += (s2, e2) => { ptm.Stop(); od?.Dispose(); od = null; };
            p.Children.Add(new Border { Height = 1, Background = Dim, Opacity = 0.3, Margin = new Thickness(0, 10, 0, 10) });
            p.Children.Add(Head(L.T("🎵 Wiele plików naraz"), b)); p.Children.Add(st);
            // 📁 gdzie zapisywać (zapamiętane) i 💾 ustawienia poprawek do pliku na dysku (własne zestawy, przenoszenie na inny komputer)
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            void DirTxt() { var d = Get("plik-do"); SetText(dirB, "📁 " + (Directory.Exists(d ?? "") ? L.T("Zapisuj do: ") + d : L.T("Zapisuj obok oryginału"))); }
            dirB = Mk("", () =>
            {
                var fd = new Microsoft.Win32.OpenFolderDialog { Title = L.T("Folder na poprawione utwory") };
                if (Directory.Exists(Get("plik-do") ?? "")) fd.InitialDirectory = Get("plik-do");
                if (fd.ShowDialog(filesWin ?? win) == true) Put("plik-do", fd.FolderName); else if (MessageBox.Show(filesWin ?? win, L.T("Zapisywać obok oryginału?"), "Velivo Audio Balance", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Put("plik-do", "");
                DirTxt();
            }, L.T("Folder na poprawione utwory – zapamiętany. Bez wyboru: obok oryginału.")); DirTxt(); row.Children.Add(dirB);
            row.Children.Add(Mk(L.T("💾 Zapisz ustawienia…"), SaveSettingsFile, L.T("Zapisuje wszystkie poprawki dźwięku (wyrównanie, kompresor, korektor, dialogi, cel) do pliku na dysku.")));
            row.Children.Add(Mk(L.T("📂 Wczytaj ustawienia…"), LoadSettingsFile, L.T("Wczytuje zapisany zestaw poprawek z pliku.")));
            p.Children.Add(row);
            return p;
        }
        static readonly string[] SoundKeys = { "cel-auto", "profil", "sila", "dialogi", "cel", "eq", "eq-db", "cichy", "cichy-db", "cichy-prog", "kompresor", "kompresor-nazwa", "kompresor-wlasne", "eq-nazwa" };
        void SaveSettingsFile()
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = L.T("Ustawienia Audio Balance") + "|*.vab.json", FileName = L.T("Moje poprawki") + ".vab.json" };
            if (Directory.Exists(Get("ust-dir") ?? "")) d.InitialDirectory = Get("ust-dir");
            if (d.ShowDialog(filesWin ?? win) != true) return;
            try { var o = SoundKeys.Where(k => Get(k) != null).ToDictionary(k => k, k => Get(k)); File.WriteAllText(d.FileName, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true })); Put("ust-dir", Path.GetDirectoryName(d.FileName)); Toast(L.T("✔ Zapisano: ") + Path.GetFileName(d.FileName)); }
            catch (Exception ex) { App.LogError(ex); Toast(ex.Message); }
        }
        void LoadSettingsFile()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Ustawienia Audio Balance") + "|*.vab.json|*.*|*.*" };
            if (Directory.Exists(Get("ust-dir") ?? "")) d.InitialDirectory = Get("ust-dir");
            if (d.ShowDialog(filesWin ?? win) != true) return;
            try
            {
                var o = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(d.FileName));
                foreach (var k in SoundKeys) if (o.TryGetValue(k, out var v)) Put(k, v);
                Put("ust-dir", Path.GetDirectoryName(d.FileName)); Apply();
                MessageBox.Show(filesWin ?? win, L.T("Wczytano. Okno odświeży suwaki po ponownym otwarciu programu – dźwięk już działa z nowymi ustawieniami."), "Velivo Audio Balance");
            }
            catch (Exception ex) { App.LogError(ex); Toast(ex.Message); }
        }
        // 🔈 bardzo ciche nagrania (makieta zatwierdzona): włącznik, suwak dodatkowego podbicia ponad limit wyrównania LUFS, ile teraz
        TextBlock quietNow, quietLvl;
        FrameworkElement QuietPanel()
        {
            var p = new StackPanel();
            var on = new CheckBox { Style = AbStyl.Sw, IsChecked = MainWindow.AbQuietGlobal, ToolTip = L.T("Wszędzie – dla każdego programu") };
            on.Click += (s, e) => { Put("cichy", on.IsChecked == true ? "1" : "0"); eng.Proc.QuietOn = MainWindow.AbQuietGlobal; };
            odswiez.Add(() => on.IsChecked = MainWindow.AbQuietGlobal);
            p.Children.Add(Head(L.T("🔈 Bardzo ciche nagrania"), on));
            p.Children.Add(T(L.T("Podciąga skrajnie cicho nagrane filmy do normalnej głośności – razem z wyrównaniem LUFS. Działa tylko, gdy całe nagranie jest dużo ciszej niż cel; limiter pilnuje szczytów."), 11, Dim));
            var g = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = L.T("Dodatkowe podbicie"), Foreground = Dim, VerticalAlignment = VerticalAlignment.Center });
            double v0 = double.TryParse(Get("cichy-db"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var q) ? Math.Min(12, q) : CichyDbDef;
            var sl = new Slider { Minimum = 0, Maximum = 12, Value = v0, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(sl, 1);
            var val = new TextBlock { Text = L.T("do +") + v0.ToString("0") + " dB", Foreground = Fg, VerticalAlignment = VerticalAlignment.Center };
            var pill = new Border { Background = BtnBg, CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 12, 0), Child = val }; Grid.SetColumn(pill, 2);
            quietNow = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0xD3, 0xC6)), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, MinWidth = 92, ToolTip = L.T("Ile program teraz dodaje ponad zwykłe wyrównanie. „mniej – szum”: nagranie ma szum tła – podbija tylko tyle, żeby szum został niesłyszalny.") }; Grid.SetColumn(quietNow, 3);
            sl.ValueChanged += (s, e) => { val.Text = L.T("do +") + sl.Value.ToString("0") + " dB"; Put("cichy-db", sl.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); Apply(); };
            odswiez.Add(() => sl.Value = double.TryParse(Get("cichy-db"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var o) ? Math.Min(12, o) : CichyDbDef);
            g.Children.Add(sl); g.Children.Add(pill); g.Children.Add(quietNow); p.Children.Add(g);
            // próg: od jakiego poziomu całe nagranie jest „bardzo ciche” (właściciel: np. −46 / −50 dB)
            var g2 = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); g2.ColumnDefinitions.Add(new ColumnDefinition()); g2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g2.Children.Add(new TextBlock { Text = L.T("Bardzo ciche, gdy"), Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, ToolTip = L.T("Nagranie (poziom z ostatnich ok. 30 s) cichsze niż ten próg dostaje dodatkowe podbicie. Wyżej = częściej, niżej = tylko skrajnie ciche.") });
            double b0 = double.TryParse(Get("cichy-prog"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qb) ? qb : CichyProgDef;
            var sl2 = new Slider { Minimum = -60, Maximum = -25, Value = b0, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(sl2, 1);
            var val2 = new TextBlock { Text = L.T("poniżej ") + b0.ToString("0") + " LUFS", Foreground = Fg, VerticalAlignment = VerticalAlignment.Center };
            var pill2 = new Border { Background = BtnBg, CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 12, 0), Child = val2 }; Grid.SetColumn(pill2, 2);
            quietLvl = new TextBlock { Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, MinWidth = 92, ToolTip = L.T("Zmierzony poziom tego, co teraz gra (ostatnie ok. 30 s)") }; Grid.SetColumn(quietLvl, 3);
            sl2.ValueChanged += (s, e) => { val2.Text = L.T("poniżej ") + sl2.Value.ToString("0") + " LUFS"; Put("cichy-prog", sl2.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); Apply(); };
            odswiez.Add(() => sl2.Value = double.TryParse(Get("cichy-prog"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var o) ? o : CichyProgDef);
            g2.Children.Add(sl2); g2.Children.Add(pill2); g2.Children.Add(quietLvl); p.Children.Add(g2);
            return p;
        }
        void Apply()
        {
            Configure(eng.Proc);
            eng.Proc.Bypass = BezZmian;
            eng.OpozMost = (int.TryParse(Get("opoznienie-ms"), out var om) && (om == 10 || om == 20 || om == 30 || om == 50) ? om : 20) * AbProcessor.Fs / 1000;
            zakresMark?.Invoke();
            ProfilSi();
            eng.Auto.On = FullAuto; eng.Si.Proc = eng.Proc; if (Get("si") != "0" && AbPremium.Ma) eng.Si.Start(); else eng.Si.Stop();   // SI tylko, gdy zaznaczone „SI steruje dźwiękiem” - FULL AUTO działa wtedy bez rozpoznania treści (poziom z całości)   // 🧠 SI - domyślnie włączona (tylko pomiar)
        }
        // ⏸/▶ przetwarzanie całego dźwięku Windows (filtr Velivo Sonic) - włączone albo dźwięk bez zmian
        bool BezZmian => Get("obejscie") == "1";
        bool FullAuto => Get("full-auto") == "1" && AbPremium.Ma;   // 🤖 FULL AUTO / MANUAL - ten sam wybór w trybie A i B (jeden silnik)
        float CelAuto => float.TryParse(Get("cel-auto"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : CelAutoDef;   // 🎯 cel FULL AUTO, niezależny od celu MANUAL; jego zmiana nie wyłącza FULL AUTO - kompresor, podbicie i reszta same się do niego dostosowują
        Action zakresMark;
        void Przetwarzanie(bool on) { Put("obejscie", on ? "0" : "1"); App.LogInfo(on ? "Przetwarzanie włączone" : "Bez przetwarzania – dźwięk Windows bez zmian"); Apply(); }
        UIElement ZakresPrzelacznik()
        {
            var seg = new StackPanel { Orientation = Orientation.Horizontal };
            var bm = Mk(L.T("⏸ Bez przetwarzania"), () => Przetwarzanie(false), L.T("Dźwięk Windows gra bez zmian – do porównania."));
            var ba = Mk(L.T("▶ Przetwarzanie"), () => Przetwarzanie(true), L.T("Audio Balance poprawia cały dźwięk Windows: przeglądarka, odtwarzacz, gry, inne programy."));
            var fa = Mk(L.T("🤖 FULL AUTO"), () => { if (!AbPremium.Ma) { PremiumOkno(); return; } Put("full-auto", "1"); eng.Auto.Reset(); Apply(); }, L.T("Silnik sam dobiera głośność (LUFS), kompresor i podbicie cichych nagrań do każdego filmu. Twoje ręczne ustawienia zostają zapisane i wracają w MANUAL."));
            var fm = Mk(L.T("🎛 MANUAL"), () => { Put("full-auto", "0"); Apply(); }, L.T("Twoje ustawienia: cel LUFS, kompresor, korektor, bardzo ciche nagrania - dokładnie jak dotąd."));
            foreach (var b in new[] { bm, ba, fa, fm }) { b.Margin = new Thickness(b == fa ? 12 : 0, 0, 3, 0); b.Padding = new Thickness(10, 4, 10, 4); b.FontWeight = FontWeights.SemiBold; seg.Children.Add(b); }
            zakresMark = () => { bool z = BezZmian, a = FullAuto; bm.Background = z ? new SolidColorBrush(Color.FromRgb(0x5A, 0x62, 0x70)) : Brushes.Transparent; ba.Background = z ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(0x2E, 0x9F, 0x6E));
                fa.Background = a ? Acc : Brushes.Transparent; fm.Background = a ? Brushes.Transparent : Acc; fa.Opacity = fm.Opacity = z ? 0.45 : 1; };   // bez przetwarzania FULL AUTO / MANUAL nic nie robią - przygaszone
            zakresMark();
            return new Border { Background = Seg, CornerRadius = new CornerRadius(9), Padding = new Thickness(3, 3, 0, 3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), Child = seg };
        }
        // te same ustawienia dla dowolnego procesora (dźwięk Windows albo poprawiany plik)
        internal void Configure(AbProcessor p)
        {
            p.Profile = AbProfile.ByName(Get("profil") ?? "auto", Get("sila") ?? SilaDef);
            p.Target = p == eng.Proc && FullAuto ? CelAuto : float.TryParse(Get("cel"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : CelDef;
            p.Dialog = int.TryParse(Get("dialogi"), out var d) ? d : 0;
            p.Volume = 1; p.CeilingDb = -1; p.FilmLong = false;   // dźwięk Windows jak kanał TV - poziom z ostatnich ok. 30 s (zmiana programu, reklamy)
            p.EqOn = EqWl && AbPremium.Ma; p.SetEq(EqDb());
            p.QuietOn = AbPremium.Ma && MainWindow.AbQuietGlobal; p.QuietMaxDb = double.TryParse(Get("cichy-db"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qd) ? Math.Min(12, qd) : CichyDbDef;
            p.QuietBelow = double.TryParse(Get("cichy-prog"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var qp) ? qp : CichyProgDef;
            p.Pre.Params = p == eng.Proc ? MainWindow.AbPreTeraz() : MainWindow.AbPreDef();   // dźwięk Windows: własne ustawienia grającego programu albo domyślny (zmiana innego ustawienia nie może ich kasować); plik - domyślny
            if (!AbPremium.Ma) { var bez = p.Pre.Params.Clone(); bez.IsEnabled = false; p.Pre.Params = bez; }   // ⭐ kompresor - Premium; Twoje ustawienia zostają zapisane
            Vst3.Zablokowane = !AbPremium.Ma;
        }

        TextBlock filtrTxt, sonicSt; Button sonicUsun; string lraTytul;
        TextBlock status, velivoTxt; AbLive live; Border setupBox;
        // własny wygląd przycisku: tekst zawsze czytelny (zwykły szablon Windows robi biały przycisk po najechaniu)
        static readonly ControlTemplate BtnTpl = MkTpl();
        static ControlTemplate MkTpl()
        {
            var t = new ControlTemplate(typeof(Button)); var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp); t.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hov.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82, "bd")); t.Triggers.Add(hov);
            var pr = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true }; pr.Setters.Add(new Setter(UIElement.OpacityProperty, 0.65, "bd")); t.Triggers.Add(pr);
            var dis = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; dis.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4, "bd")); t.Triggers.Add(dis);
            return t;
        }
        Button Mk(string text, Action a, string tip = null) { var b = new Button { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Fg }, Template = BtnTpl, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(12, 6, 12, 6), Background = BtnBg, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = tip }; b.Click += (s, e) => a(); return b; }
        static void SetText(Button b, string t) { if (b.Content is TextBlock tb) tb.Text = t; }
        Border Card(UIElement c) => new Border { Background = Card2, CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10), Child = c };
        static readonly Brush Card2 = new SolidColorBrush(Color.FromRgb(0x1B, 0x1E, 0x2A));
        TextBlock T(string s, double size = 12, Brush c = null, bool bold = false) => new TextBlock { Text = s, FontSize = size, Foreground = c ?? Fg, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
        // wybór jako jeden pasek z podświetloną opcją (makieta)
        Grid Choice(string label, (string key, string text, string tip)[] items, Func<string> cur, Action<string> pick)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = label, Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            var seg = new StackPanel { Orientation = Orientation.Horizontal }; var box = new Border { Background = Seg, CornerRadius = new CornerRadius(8), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left, Child = seg };
            Grid.SetColumn(box, 1); g.Children.Add(box);
            var bs = new List<(Button b, string k)>();
            void Mark() { foreach (var (b, k) in bs) b.Background = k == cur() ? Acc : Brushes.Transparent; }
            odswiez.Add(Mark);   // 📋 inne źródło / wczytane ustawienia - zaznaczenie od nowa
            foreach (var (k, t, tip) in items) { var kk = k; var b = Mk(t, () => { pick(kk); Mark(); }, tip); b.Margin = new Thickness(0); b.Padding = new Thickness(9, 4, 9, 4); bs.Add((b, kk)); seg.Children.Add(b); }
            Mark(); return g;
        }
        static readonly Brush Ostrz = new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D));
        static readonly Brush Seg = new SolidColorBrush(Color.FromRgb(0x22, 0x26, 0x34));
        Grid Head(string text, UIElement right = null)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 10) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = text, Foreground = Fg, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            if (right is FrameworkElement r) { r.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(r, 1); g.Children.Add(r); }
            return g;
        }

        void BuildWindow()
        {
            win = new Window { Title = "Velivo Audio Balance for Windows " + typeof(App).Assembly.GetName().Version?.ToString(2) + " By MichAel", Width = Math.Min(1300, SystemParameters.WorkArea.Width - 20), MinWidth = 1000, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanResize, Background = Bg, Foreground = Fg, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI") };
            Velivo.VelivoTlo.Podpis(win);   // ✍ podpis autora
            win.Resources.MergedDictionaries.Add(AbStyl.Res);
            try { win.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/audiobalance.ico")); } catch (Exception) { }
            var root = new StackPanel { Margin = new Thickness(14, 10, 14, 12) };
            // górny pasek w jednej linii: nazwa, stan, nagrywanie, pliki, widżet, zasobnik
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10), LastChildFill = true };
            var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            try { title.Children.Add(new Image { Source = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/audiobalance.ico")), Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0) }); } catch (Exception) { }
            title.Children.Add(new TextBlock { Text = "Velivo Audio Balance", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Fg, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            DockPanel.SetDock(title, Dock.Left); top.Children.Add(title);
            var zp = ZakresPrzelacznik(); DockPanel.SetDock(zp, Dock.Left); top.Children.Add(zp);   // 🎬/🔊 wariant A z makiety: obok nazwy, zawsze widoczny
            var rightTop = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            recBtn = Mk(L.T("⏺ Nagrywaj"), () => { if (!AbPremium.Ma && eng.Rec == null) PremiumOkno(); else ToggleRec(); }, L.T("Nagrywa dźwięk po poprawkach do pliku WAV najwyższej jakości (32-bit, 48 kHz, stereo) w folderze Muzyka\\Velivo Audio Balance.")); recBtn.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(recBtn);
            var fb = Mk(L.T("🎵 Popraw pliki…"), () => { if (AbPremium.Ma) ShowFiles(); else PremiumOkno(); }, L.T("Osobne okno: poprawianie Twoich utworów (WAV, MP3, FLAC, M4A) i zapis na dysk.")); fb.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(fb);
            premTxt = new TextBlock { Foreground = Ostrz, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }; rightTop.Children.Add(premTxt);
            premBtn = Mk(L.T("⭐ Kup Premium"), PremiumOkno, L.T("FULL AUTO i SI, kompresor i VST3, korektor, bardzo ciche nagrania, nagrywanie i pliki – jednorazowy zakup w Microsoft Store.")); Zloty(premBtn); premBtn.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(premBtn);
            var zb = Mk(L.T("📋 Zapisane"), OknoZapisanych, L.T("Zapisane ustawienia dla filmów, kanałów i programów – lista i wszystkie parametry.")); zb.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(zb);
            var wg = Mk(L.T("📌 Widżet"), () => widget.Toggle(), L.T("Mały widżet z animowanymi słupkami na pulpicie (wł./wył.).")); wg.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(wg);
            var tr = Mk(L.T("Do zasobnika"), () => win.Hide()); tr.Margin = new Thickness(0, 0, 6, 0); rightTop.Children.Add(tr);
            var ex = Mk(L.T("Zakończ"), Exit, L.T("Zamyka program – dźwięk Windows gra dalej, bez poprawek.")); ex.Margin = new Thickness(0); rightTop.Children.Add(ex);
            DockPanel.SetDock(rightTop, Dock.Right); top.Children.Add(rightTop);
            status = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MinWidth = 270, Margin = new Thickness(0, 0, 12, 0) };
            top.Children.Add(status);
            status.Cursor = System.Windows.Input.Cursors.Hand; status.MouseLeftButtonUp += (s2, e2) => { if (!eng.Proc.Bypass && !eng.FiltrStan.StartsWith("✅")) FiltrWlacz(); };   // stan z czynnością: filtr niewpięty albo nie przekazuje dźwięku - kliknięcie wpina go
            root.Children.Add(top);
            velivoTxt = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0xD3, 0xC6)), FontSize = 12, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed }; root.Children.Add(velivoTxt);
            zapTxt = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4A)), FontSize = 12, Margin = new Thickness(0, 0, 0, 8), Cursor = System.Windows.Input.Cursors.Hand, TextWrapping = TextWrapping.Wrap, ToolTip = L.T("Kliknij – okno Zapisane ustawienia: lista filmów, kanałów i programów z własnymi ustawieniami.") };
            zapTxt.MouseLeftButtonUp += (s2, e2) => OknoZapisanych(); root.Children.Add(zapTxt); ZapStan();   // 📋 dla czego zapisują się Twoje zmiany
            filtrTxt = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D)), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = L.T("Kliknij: wepnij Velivo Sonic od nowa we wszystkie głośniki i słuchawki (jedno „Tak” w Windows, bez restartu)") }; root.Children.Add(filtrTxt);   // 🎚 stan filtra w całości (nagłówek jest ucinany)
            filtrTxt.MouseLeftButtonUp += (s2, e2) => FiltrWlacz();   // alarm z czynnością: kliknięcie wpina filtr od nowa
            // 🎚 Velivo Sonic jeszcze nie wpięty - jeden przycisk
            var sp = new StackPanel();
            sp.Children.Add(T(L.T("🎚 Zalecane: Velivo Sonic – wpina się w Twoje głośniki i słuchawki, cały dźwięk Windows przechodzi przez Audio Balance, bez przełączania urządzeń. Gdy Audio Balance jest wyłączone, dźwięk gra bez zmian (nigdy cisza)."), 12));
            var fw = new WrapPanel(); fw.Children.Add(Mk(L.T("🎚 Włącz Velivo Sonic (zalecane)"), () => FiltrWlacz(), L.T("Wpina Velivo Sonic we wszystkie głośniki i słuchawki. Windows zapyta raz o zgodę administratora.")));
            sp.Children.Add(fw);
            setupBox = new Border { Background = BtnBg, CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 10), Child = sp };
            root.Children.Add(setupBox);
            // dwie kolumny (makieta): lewa – podgląd, pod nim ustawienia i korektor obok siebie; prawa – kompresor, pod nim wtyczki VST3
            var cols = new Grid();
            cols.ColumnDefinitions.Add(new ColumnDefinition()); cols.ColumnDefinitions.Add(new ColumnDefinition());
            live = new AbLive(eng, Fg, Dim);
            var c1 = Card(live.Root); c1.Margin = new Thickness(0, 0, 0, 10);
            var sets = new StackPanel(); sets.Children.Add(Head(L.T("⚙ Ustawienia")));
            sets.Children.Add(Choice(L.T("Wyrównywanie"), new[] { ("off", L.T("Wył."), (string)null), ("auto", "Auto", L.T("Wyrównywanie odczuwalnej głośności.")), ("limit", L.T("Tylko szczyty"), L.T("Tylko ograniczanie głośnych szczytów.")) },
                () => Get("profil") ?? "auto", v => { Put("profil", v); Apply(); }));
            sets.Children.Add(Choice(L.T("Siła wyrównania"), new[] { ("light", L.T("Lekko"), L.T("Wyrównuje głośność delikatnie – zostaje więcej naturalnej dynamiki.")), ("normal", L.T("Normalnie"), L.T("Wyrównuje głośność w zwykłym stopniu (zalecane).")), ("strong", L.T("Noc"), L.T("Wyrównuje głośność najmocniej – cichy szept i głośny wybuch prawie tak samo głośne.")) }, () => Get("sila") ?? SilaDef, v => { Put("sila", v); MainWindow.AbSilaKompresor(v); Apply(); }));   // tryb ustawia też kompresor
            sets.Children.Add(Choice(L.T("Wyraźne dialogi"), new[] { ("0", L.T("Wył."), (string)null), ("1", L.T("Średnio"), L.T("Mowa średnio podbita, gdy przykrywa ją muzyka lub efekty.")), ("2", L.T("Mocno"), L.T("Mowa mocno podbita, gdy przykrywa ją muzyka lub efekty.")) }, () => Get("dialogi") ?? "0", v => { Put("dialogi", v); Apply(); }));
            var tgt = celCombo = new ComboBox { ToolTip = L.T("Poziom docelowy – do jakiej głośności wyrównywać.") };
            foreach (var v in new float[] { 0, -14, -16, -18, -20, -23, -24, -27 }) tgt.Items.Add(new ComboBoxItem { Content = v == 0 ? "Auto" : v.ToString("0") + (v == -24 ? " LKFS" : " LUFS") + (v == -14 ? L.T(" – streaming") : v == -23 ? " – EBU R128" : v == -24 ? " – ATSC A/85" : v == -27 ? L.T(" – Netflix (dialogi)") : "") + (v == CelDef ? L.T(" (zalecane)") : ""), Tag = v });   // 📏 profile standardów (nazwa = norma, liczba = cel)
            var cur = FullAuto ? CelAuto.ToString(System.Globalization.CultureInfo.InvariantCulture) : Get("cel") ?? CelDef.ToString(System.Globalization.CultureInfo.InvariantCulture); tgt.SelectedItem = tgt.Items.Cast<ComboBoxItem>().FirstOrDefault(i => ((float)i.Tag).ToString(System.Globalization.CultureInfo.InvariantCulture) == cur) ?? tgt.Items[0];
            tgt.SelectionChanged += (s, e) => { if (!celUst && tgt.SelectedItem is ComboBoxItem it) { Put(FullAuto ? "cel-auto" : "cel", ((float)it.Tag).ToString(System.Globalization.CultureInfo.InvariantCulture)); eng.Si.CelZmieniony(eng.Si.Program); Apply(); } };   // 👤 cel zapisany dla tego, co teraz gra (📋 Zapisane ustawienia); SI uczy się od nowa względem niego
            { var g = new Grid { Margin = new Thickness(0, 0, 0, 8) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) }); g.ColumnDefinitions.Add(new ColumnDefinition());
              var cl = new TextBlock { Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, LineHeight = 13 }; cl.Inlines.Add(new System.Windows.Documents.Run(L.T("Cel (LUFS)"))); celSi = new System.Windows.Documents.Run { Foreground = Acc, FontSize = 10 }; cl.Inlines.Add(celSi); g.Children.Add(cl); Grid.SetColumn(tgt, 1); g.Children.Add(tgt); sets.Children.Add(g); }   // 🧠 pod nazwą: ile SI teraz koryguje (okno nie rośnie)
            var auto = new CheckBox { Content = L.T("Start z Windows"), Foreground = Fg, IsChecked = Autostart, ToolTip = L.T("Uruchamiaj razem z Windows (w zasobniku)") };
            auto.Click += (s, e) => Autostart = auto.IsChecked == true;
            var si = new CheckBox { Content = L.T("🧠 SI steruje dźwiękiem"), Foreground = Fg, IsChecked = Get("si") != "0", Margin = new Thickness(0, 2, 0, 0), ToolTip = L.T("Na tym komputerze, nic nie wysyła. Rozpoznaje mowę, muzykę, efekty i ciszę i według tego prowadzi głośność (tylko gdy jest pewna).") };
            si.Click += (s, e) => { Put("si", si.IsChecked == true ? "1" : "0"); eng.Si.Odblokuj(); Apply(); };
            var chk = new StackPanel { Margin = new Thickness(104, 2, 0, 0) }; chk.Children.Add(auto); chk.Children.Add(si); sets.Children.Add(chk);   // każdy przełącznik w swoim wierszu – nic nie jest ucięte
            { var oc = Choice(L.T("Opóźnienie"), new[] { ("10", "10 ms", L.T("Najszybciej – do mocnego komputera.")), ("20", "20 ms", L.T("Domyślne – szybko. Gdy komputer nie nadąża, wybierz 30 ms.")), ("30", "30 ms", L.T("Optymalne – zapas na chwilowe obciążenie komputera.")), ("50", "50 ms", L.T("Najwięcej zapasu – do słabszego komputera. Odtwarzacz Velivo sam przesuwa obraz.")) },
                () => Get("opoznienie-ms") ?? "20", v => { Put("opoznienie-ms", v); Apply(); }); oc.Margin = new Thickness(0, 8, 0, 0); sets.Children.Add(oc); }

            var lower = new Grid(); lower.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }); lower.ColumnDefinitions.Add(new ColumnDefinition());
            var c2 = Card(sets); c2.Margin = new Thickness(0, 0, 10, 0); var c4 = Card(EqPanel()); Zamek(c4, L.T("🔒 Korektor – Premium"), L.T("Korektor 10-pasmowy z 16 brzmieniami")); c4.Margin = new Thickness(0); Grid.SetColumn(c4, 1);
            lower.Children.Add(c2); lower.Children.Add(c4);
            var left = new StackPanel { Margin = new Thickness(0, 0, 10, 0) }; left.Children.Add(c1); left.Children.Add(lower);
            { var qc = Card(QuietPanel()); Zamek(qc, L.T("🔒 Bardzo ciche nagrania – Premium"), L.T("Podbicie bardzo cicho nagranych filmów")); qc.Margin = new Thickness(0, 10, 0, 0); left.Children.Add(qc); } cols.Children.Add(left);
            // 🎚 kompresor wstępny i 🎛 VST3 z Velivo (ten sam kod)
            MainWindow.AbPreNoSrc = true; MainWindow.AbPreApps = true; var mw = new MainWindow();   // własne ustawienia kompresora dla filmu / kanału / programu – w 📋 Zapisanych ustawieniach (jedno miejsce dla wszystkiego)
            var comp = new StackPanel(); var cp = mw.AbPrePanel(Fg, Dim, (t, a2) => Mk(t, a2));
            if (cp is Expander exq) { exq.Header = new TextBlock { Text = L.T("🎚 Kompresor wstępny"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Fg }; }
            comp.Children.Add(cp);
            // 🗂 Wtyczki VST3 i SI w jednej karcie z zakładkami (okno mieści się bez przewijania), wybrana zakładka zapamiętana
            var vstBody = mw.VstPanel(win, Fg, Dim, (t, a2) => Mk(t, a2)); var siBody = (StackPanel)SiPanel(); siBody.Children.RemoveAt(0);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal };
            Button tV = null, tS = null;
            tV = Mk(L.T("🎛 Wtyczki VST3"), () => Tab(false), L.T("Twoje wtyczki VST3 przed Audio Balance.")); tS = Mk(L.T("🧠 Velivo Sonic SI"), () => Tab(true), L.T("Co SI słyszy, czego się nauczyła i jak reaguje."));
            void Tab(bool si) { Put("zakladka", si ? "si" : "vst"); vstBody.Visibility = si ? Visibility.Collapsed : Visibility.Visible; siBody.Visibility = si ? Visibility.Visible : Visibility.Collapsed; tV.Background = si ? Brushes.Transparent : Acc; tS.Background = si ? Acc : Brushes.Transparent; }
            foreach (var b in new[] { tV, tS }) { b.Margin = new Thickness(0, 0, 3, 0); b.Padding = new Thickness(10, 4, 10, 4); b.FontWeight = FontWeights.SemiBold; tabs.Children.Add(b); }
            var vst = new StackPanel(); var naglowek = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            naglowek.Children.Add(new Border { Background = Seg, CornerRadius = new CornerRadius(9), Padding = new Thickness(3, 3, 0, 3), VerticalAlignment = VerticalAlignment.Center, Child = tabs });
            sonicSt = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 10, 0) }; naglowek.Children.Add(sonicSt);   // 🗑 za zakładką SI: stan Velivo Sonic i usunięcie go z głośników (obie wersje - ze sklepu i z instalatora)
            sonicUsun = Mk(L.T("🗑 Usuń Velivo Sonic"), FiltrUsun, L.T("Wypina silnik z głośników Windows – dźwięk wraca jak przed instalacją.")); Grozny(sonicUsun); sonicUsun.VerticalAlignment = VerticalAlignment.Center; sonicUsun.Padding = new Thickness(10, 4, 10, 4); sonicUsun.Margin = new Thickness(0, 3, 0, 3);   /* ta sama wysokość co zakładki obok (ich ramka ma 3 px odstępu) */ naglowek.Children.Add(sonicUsun);
            vst.Children.Add(naglowek);
            vst.Children.Add(vstBody); vst.Children.Add(siBody); Tab(Get("zakladka") == "si");
            var right = new Grid(); foreach (var rh in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) right.RowDefinitions.Add(new RowDefinition { Height = rh });   // 📐 karta wtyczek / SI wypełnia, przyciski zawsze na dole – równo z lewą kolumną
            var c3 = Card(comp); Zamek(c3, L.T("🔒 Kompresor – Premium"), L.T("Kompresor jak w studiu i ustawienia dla programów")); c3.Margin = new Thickness(0, 0, 0, 10); right.Children.Add(c3); var c5 = Card(vst); Zamek(c5, L.T("🔒 Wtyczki VST3 i SI – Premium"), L.T("Twoje wtyczki VST3 i SI Velivo Sonic, która rozpoznaje mowę, muzykę i efekty")); c5.Margin = new Thickness(0); Grid.SetRow(c5, 1); right.Children.Add(c5);
            {   // 📋 zapisane i domyślne – jedna linia (makieta właściciela 2026-12-21: wysoka karta nie mieściła się w oknie)
                var zg = new Grid(); foreach (var sz in new[] { 1.25, 1, 1, 1 }) zg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(sz, GridUnitType.Star) });
                var zBtn = new[] {
                    Mk(L.T("💾 Zapisz to, co gra"), ZapiszTerazGra, L.T("Wszystkie obecne ustawienia dźwięku zapisane dla filmu, kanału albo programu, który teraz gra – wrócą same, gdy znowu zagra.")),
                    Mk(L.T("📋 Zapisane…"), OknoZapisanych, L.T("Lista filmów, kanałów i programów z własnymi ustawieniami – z wszystkimi parametrami.")),
                    Mk(L.T("↺ Domyślne"), () => PrzywrocDomyslne(false), L.T("Korektor, suwaki i kompresor jak po instalacji. Zapisane ustawienia filmów, kanałów i programów zostają.")),
                    Mk(L.T("↺ Reset"), () => PrzywrocDomyslne(true), L.T("Wszystko jak po instalacji – także zapisane ustawienia filmów, kanałów i programów zostaną usunięte.")) };
                Grozny(zBtn[3]);
                for (int zi = 0; zi < 4; zi++) { zBtn[zi].Margin = new Thickness(zi == 0 ? 0 : 4, 0, zi == 3 ? 0 : 4, 0); Grid.SetColumn(zBtn[zi], zi); zg.Children.Add(zBtn[zi]); }
                var cz = Card(zg); cz.Padding = new Thickness(10, 8, 10, 8); cz.Margin = new Thickness(0, 10, 0, 0); Grid.SetRow(cz, 2); right.Children.Add(cz);
            }
            Grid.SetColumn(right, 1); cols.Children.Add(right);
            void Fill() { double free = right.DesiredSize.Height - (left.DesiredSize.Height - live.Extra); if (free > live.Extra + 2) live.Extra = free; }   // kolumny równej wysokości; tylko rośnie – przełączanie Wtyczki / SI nie przesuwa przycisków (właściciel 2026-12-21)
            right.LayoutUpdated += (s3, e3) => Fill();
            root.Children.Add(cols);
            win.Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = SystemParameters.WorkArea.Height - 40 };
            // po pierwszym ułożeniu stała wysokość: przy SizeToContent każda zmiana liczby na wskaźnikach przeliczała układ całego okna (zacięcia przy przesuwaniu)
            win.ContentRendered += (s, e) => { if (win.SizeToContent != SizeToContent.Manual) { var h = win.ActualHeight; win.SizeToContent = SizeToContent.Manual; win.Height = h; } };
            win.Closing += (s, e) => { if (!exiting) { e.Cancel = true; win.Hide(); } };   // ✕ = do zasobnika (dźwięk dalej przetwarzany)
            Pamietaj(win, "glowne", true);
            tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };   // 10×/s - ikona w zasobniku płynnie (jak w Velivo)
            tm.Tick += (s, e) => Tick(); tm.Start();
            Status();
        }

        // 🧠 panel SI: co słyszy teraz, czego się nauczyła o programach, jak reaguje
        TextBlock siTeraz, siProg, siInne, siReak, siNauka; long siOdsw;
        UIElement SiPanel()
        {
            var p = new StackPanel(); p.Children.Add(Head(L.T("🎚 Velivo Sonic – co słyszy i czego się nauczył")));
            TextBlock T(Brush b, double sz = 12) { var t = new TextBlock { Foreground = b, FontSize = sz, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) }; p.Children.Add(t); return t; }
            siTeraz = T(Fg, 13); siProg = T(Fg); siInne = T(Dim, 11);
            siReak = T(Dim, 11); siNauka = T(Dim, 11);
            var z = Mk(L.T("🗑 Zapomnij naukę"), () => { if (MessageBox.Show(win, L.T("Usunąć wszystko, czego SI się nauczyła (programy, filmy, kanały, rozpoznawanie)? Twoje 📋 zapisane ustawienia zostają."), "Velivo Audio Balance", MessageBoxButton.YesNo) == MessageBoxResult.Yes) eng.Si.Zapomnij(); }, L.T("Usuwa całą naukę SI: statystyki i model rozpoznawania. Twoje 📋 zapisane ustawienia zostają."));
            p.Children.Add(z);
            p.Children.Add(Mk(L.T("💾 Zapisz te ustawienia jako domyślne dla wszystkich"), JakoDomyslne, L.T("To, co ustawione teraz, działa dla wszystkiego, co nie ma własnych ustawień. Zapisane osobno dla programów, filmów i kanałów zostają bez zmian.")));
            eng.Si.Wczytaj(); return p;
        }
        static double SiCzas(double[] a) => a[1] + a[2] + a[3] + a[4];   // sekundy słuchania (bez poprawki i poziomu z nauki)
        static string SiProc(double[] a)
        {
            double s = a[1] + a[2] + a[3] + a[4]; if (s < 1) return L.T("jeszcze za mało");
            string P(int i, string n) => n + " " + Math.Round(100 * a[i] / s) + " %";
            return P(2, "🗣 " + L.T("mowa")) + " · " + P(3, "🎵 " + L.T("muzyka")) + " · " + P(4, "💥 " + L.T("efekty")) + " · " + P(1, L.T("cisza"));
        }
        System.Windows.Documents.Run celSi;
        // 🎚 Velivo Sonic: Twoje brzmienie korektora dla programu i rodzaju treści (mowa / muzyka / efekty) – klucz „program|rodzaj”
        Action<string> eqAuto; bool eqAutoTrwa; string eqJedzie, eqProfil; AbSi.Rodzaj siEqR = AbSi.Rodzaj.Brak; long siEqOd;   // eqJedzie: przejście w toku (bez ponownego startu co odświeżenie)
        Dictionary<string, string> SiEq() { try { return JsonSerializer.Deserialize<Dictionary<string, string>>(Get("si-eq") ?? "{}") ?? new(); } catch (Exception) { return new(); } }
        void SiEqZapamietaj(string k)
        {
            var si = eng.Si; var r = si.Teraz; if (si.Program == null || si.Pewnosc < si.Prog || r == AbSi.Rodzaj.Brak || r == AbSi.Rodzaj.Cisza) return;
            var d = SiEq(); d[si.Program + "|" + r] = k; Put("si-eq", JsonSerializer.Serialize(d)); si.Brzmienie = null;
        }
        void SiEqSteruj()
        {   // ta sama treść stale ≥ 10 s + Twój zapamiętany wybór dla niej = płynne przełączenie (bez przeskakiwania co chwilę)
            var si = eng.Si; var r = si.Pewnosc >= si.Prog ? si.Teraz : AbSi.Rodzaj.Brak; long t = Environment.TickCount64;
            if (r != siEqR) { siEqR = r; siEqOd = t; return; }
            if (eqAuto == null || !EqWl || r == AbSi.Rodzaj.Brak || r == AbSi.Rodzaj.Cisza || si.Program == null || t - siEqOd < 10000 || !eng.Proc.SiAktywna) return;
            if (!SiEq().TryGetValue(si.Program + "|" + r, out var k) || k == EqTeraz || k == eqJedzie) return;
            eqJedzie = k;
            si.Brzmienie = k.StartsWith("u:") ? "★ " + k.Substring(2) : EqRodzaje.FirstOrDefault(x => x.k == k).n ?? k;
            App.LogInfo("Velivo Sonic: brzmienie „" + si.Brzmienie + "” dla treści " + r + " (Twój wybór)"); eqAuto(k);
        }
        ComboBox celCombo; bool celUst;
        // 🎯 lista „Cel” pokazuje cel, który naprawdę działa (także zapamiętany dla programu / filmu / kanału), bez zapisywania go od nowa
        void CelPokaz()
        {
            if (celCombo == null) return; var t = eng.Proc.Target;
            if (celCombo.SelectedItem is ComboBoxItem c && (float)c.Tag == t) return;
            var it = celCombo.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (float)i.Tag == t); if (it == null) return;
            celUst = true; try { celCombo.SelectedItem = it; } finally { celUst = false; }
        }
        // 📉 diagnostyka: duże ściszenie w krótkim czasie trafia do dziennika z powodem (SI, cel, kompresor) - przyczyna widoczna bez zgadywania
        readonly Queue<(long T, double K)> sciszHist = new Queue<(long, double)>(); long sciszOst, sciszLog;
        void SciszenieLog()
        {
            long t = Environment.TickCount64; if (t - sciszOst < 500) return; sciszOst = t;
            var p = eng.Proc; double k = AbEngine.Korekta(p); if (double.IsNaN(k) || double.IsInfinity(k)) return;
            sciszHist.Enqueue((t, k)); while (sciszHist.Count > 0 && t - sciszHist.Peek().T > 15000) sciszHist.Dequeue();
            double mx = sciszHist.Max(x => x.K);
            if (mx - k < 8 || t - sciszLog < 120000) return; sciszLog = t;
            App.LogInfo("📉 Ściszenie o " + (mx - k).ToString("0.0") + " dB w 15 s (korekta " + mx.ToString("+0.0;-0.0") + " → " + k.ToString("+0.0;-0.0") + " dB) – wejście " + L3(p.In.ShortTerm) + " LUFS, wyjście " + L3(p.Out.ShortTerm) + " LUFS – SI: " + (p.SiAktywna ? eng.Si.Opis : "wyłączona") + ", SI cel " + p.SiAdj.ToString("+0.0;-0.0") + " dB, cel " + p.EffTarget.ToString("0.0") + " LUFS, kompresor " + (p.Pre.Teraz.IsEnabled ? p.Pre.CurrentGainReductionDb.ToString("0.0") + " dB" : "wył.") + ", program: " + (eng.Si.Program ?? "–"));
        }

        static string L3(double v) => double.IsInfinity(v) || double.IsNaN(v) ? "–" : v.ToString("0.0");
        void SiTick()
        {
            SciszenieLog();
            CelPokaz();
            SiEqSteruj();
            if (celSi != null) { var pz = eng.Proc; bool k = pz.SiAktywna && Math.Abs(pz.SiAdj) >= 0.1; celSi.Text = k ? "\n🧠 SI " + pz.SiAdj.ToString("+0.0;-0.0") + " dB → " + pz.EffTarget.ToString("0.0") : "";
              if (celSi.Parent is TextBlock ct) ct.ToolTip = k ? L.T("SI koryguje Twój cel o ") + pz.SiAdj.ToString("+0.0;-0.0") + L.T(" dB (z pomiaru dialogu na wyjściu) – teraz obowiązuje ") + pz.EffTarget.ToString("0.0") + L.T(" LUFS. Ręczna zmiana celu zeruje tę poprawkę.") : null; }
            var si = eng.Si; string bylo = si.Program; var zr = MainWindow.AbPreZrodlo; var ty = zr != null && zr.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase) ? si.Tytul() : null; si.Program = ty != null ? ty : zr;   // 🎓 w Odtwarzaczu Velivo – osobno każdy film i kanał
            if (ty != null && ty != lraTytul) { if (lraTytul != null) { eng.Proc.NewLra(); eng.Auto.NowyMaterial(); } lraTytul = ty; }   // 📏 inny film / kanał w Odtwarzaczu: LRA od zera (pauza i brak tytułu nie zerują)
            if (si.Program != bylo) ZrodloZmiana(si.Program);   // 👤 zmiana programu: jego zapamiętany cel albo ogólny
            if (siTeraz == null || Environment.TickCount64 - siOdsw < 1000) return; siOdsw = Environment.TickCount64;
            siTeraz.Text = si.Opis.Length > 0 ? L.T("Teraz – ") + si.Opis : si.Wlaczona ? L.T("Teraz – SI czeka na dźwięk") : L.T("Teraz – SI wyłączona");
            var pr = si.Program; double[] a = null; var inne = new List<string>();
            lock (si.Wiedza)
            {
                if (pr != null) si.Wiedza.TryGetValue(pr, out a);
                foreach (var kv in si.Wiedza.OrderByDescending(x => SiCzas(x.Value)).Take(4)) if (kv.Key != pr) inne.Add(kv.Key + " (" + Math.Round(SiCzas(kv.Value) / 60) + L.T(" min): ") + SiProc(kv.Value));
            }
            siProg.Text = pr == null ? L.T("Nic nie gra – SI czeka na dźwięk.") : L.T("Program: ") + pr + (a == null ? L.T(" – SI dopiero zaczyna słuchać.") : " – " + L.T("słuchała ") + Math.Round(SiCzas(a) / 60) + L.T(" min: ") + SiProc(a));
            var pp = eng.Proc; double md = pp.SiMowaDb;
            siReak.Text = si.Wlaczona && !pp.SiAktywna ? L.T("Jak reaguje: czeka na dźwięk.") : !pp.SiAktywna ? L.T("Jak reaguje: SI wyłączona – dźwięk jak bez SI.") : L.T("Jak reaguje: mowa → dialog trzymany na celu (teraz ") + (double.IsNaN(md) ? "–" : md.ToString("0.0") + " LUFS") + L.T("), cisza → wzmocnienie stoi, muzyka po dialogach → bez podciągania, efekty → szybsze ściszanie. Poprawka z nauki dla tego programu: ") + pp.SiAdj.ToString("+0.0;-0.0;0.0") + " dB." + (Akt is { } ak && ak.U.TryGetValue("cel", out var tc) ? L.T(" Twój cel dla tego: ") + Cel(tc) + "." : "") + L.T(" Działa od pewności ") + si.Prog + " %.";
            siNauka.Text = si.Probki == 0 ? L.T("Nauka rozpoznawania: czeka na film z napisami w Odtwarzaczu Velivo (napis = ktoś mówi).") : L.T("Nauka rozpoznawania z napisów: ") + si.Probki + L.T(" próbek · trafność: model ") + (double.IsNaN(si.TrafModel) ? "–" : (100 * si.TrafModel).ToString("0") + " %") + L.T(", reguły ") + (double.IsNaN(si.TrafReguly) ? "–" : (100 * si.TrafReguly).ToString("0") + " %") + L.T(" · rozpoznaje: ") + (si.ModelLepszy ? L.T("nauczony model") : L.T("reguły (model jeszcze się uczy)"));
            siInne.Text = inne.Count == 0 ? "" : L.T("Inne programy:") + "\n" + string.Join("\n", inne);
        }

        void Tick()
        {
            widget?.Tick(); SiTick();
            if (++sonicTik >= 50) { sonicTik = 0; if (eng.Filtr && !AbEngine.FiltrZainstalowany()) { Status(); SonicSprawdz(); } }   // co 5 s: silnik odinstalowany w trakcie pracy - widać od razu, nie dopiero po ponownym uruchomieniu
            if (eng.Rec is { } rr && recBtn != null) SetText(recBtn, "⏹ " + TimeSpan.FromSeconds(rr.Frames / (double)AbProcessor.Fs).ToString(@"h\:mm\:ss"));   // czas nagrania
            { var ic = AbIcon.Frame(eng.Aktywny ? eng.Proc.Out.Momentary : double.NegativeInfinity); if (tray != null && !ReferenceEquals(tray.Icon, ic)) try { tray.Icon = ic; } catch (Exception) { } }   // animowane słupki w zasobniku
            if (quietNow != null && win.IsVisible) { bool qa = eng.Proc.AutoQuiet >= 0; var qn = eng.Aktywny && (qa || eng.Proc.QuietOn) ? eng.Proc.QuietNow : 0; var qt = !qa && !eng.Proc.QuietOn ? L.T("wyłączone") : (qa ? "🤖 " : "") + L.T("teraz: +") + qn.ToString("0") + " dB" + (eng.Proc.QuietOn && eng.Proc.QuietNoise ? L.T(" (mniej – szum)") : ""); if (quietNow.Text != qt) quietNow.Text = qt; } if (quietLvl != null && win.IsVisible) { var lv = eng.Proc.QuietLevel; var lt = eng.Running && lv > -70 ? (eng.Proc.SiAktywna && !double.IsNaN(eng.Proc.SiMowaDb) ? L.T("dialog: ") : L.T("nagranie: ")) + lv.ToString("0") + " LUFS" : ""; if (quietLvl.Text != lt) quietLvl.Text = lt; }
            Odswiez();   // także w zasobniku - znak „przetwarzam” dla Velivo (grający program sprawdzany w tle, co 2 s)
        }

        void Status()
        {
            bool wpiety = AbEngine.FiltrZainstalowany() && AbEngine.FiltrWpiety();
            setupBox.Visibility = wpiety ? Visibility.Collapsed : Visibility.Visible;
            if (sonicSt != null) { sonicSt.Text = wpiety ? L.T("● wpięty") : L.T("● niewpięty"); sonicSt.Foreground = wpiety ? Ok : Dim; sonicUsun.IsEnabled = wpiety && FiltrInstalator != null; }
            if (!wpiety) { status.Text = L.T("● Velivo Sonic nie jest wpięty – kliknij, aby włączyć"); status.ToolTip = status.Text; status.Foreground = Ostrz; }
            else if (eng.Running && eng.Filtr) status.Text = "";   // działa – bez napisu (właściciel 2026-12-21); problem pokazuje Odswiez
            else { status.Text = L.T("● Zatrzymany"); status.Foreground = Bad; }
            status.Visibility = status.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            Odswiez();
            if (tray != null) tray.Text = eng.Running ? "Velivo Audio Balance for Windows – " + L.T("działa") : "Velivo Audio Balance for Windows – " + L.T("zatrzymany");
        }

        volatile bool devBusy, velivoOn; volatile string appNow; string appCand; int appCandN; Mutex busyMx; int delayShown = -1; DateTime devAt = DateTime.MinValue;
        void Odswiez()
        {
            if (!devBusy && (DateTime.UtcNow - devAt).TotalSeconds >= 2)
            {   // pytanie Windows o sesje dźwięku trwa długo - w tle, okno i słupki się nie zatrzymują
                devAt = DateTime.UtcNow; devBusy = true;
                // program zmienia się dopiero, gdy gra najgłośniej ~8 s - dwa programy naraz nie przełączają ustawień co 2 s (falowanie)
                System.Threading.Tasks.Task.Run(() => { try { var (d, _) = AbEngine.DefaultOutput(); velivoOn = VelivoRunning();
                    if (d != null && eng.Running) { var app = AbEngine.PlayingApp(d, out var sesV); eng.SesVol = app != null ? Math.Clamp(sesV, 0f, 1f) : 1f; if (app != null && app != appNow) { if (app == appCand) appCandN++; else { appCand = app; appCandN = 1; } if (appCandN >= 4) { App.LogInfo("Program, który gra: " + (appNow ?? "–") + " → " + app + " (ustawienia kompresora tego programu)"); appNow = app; eng.Proc.NewSource(); eng.Auto.NowyMaterial(); win.Dispatcher.BeginInvoke(new Action(() => MainWindow.AbPreApplyFor(app, false)));   /* nowy program - 30 s szybkiego dopasowania poziomu */ } } else appCandN = 0; } } catch (Exception ex) { App.LogError(ex); } finally { devBusy = false; } });
            }
            // znak dla Velivo: gdy cały dźwięk Windows idzie przez ten program, Audio Balance w Velivo się wyłącza (nie poprawia drugi raz)
            if ((DateTime.UtcNow - premAt).TotalSeconds >= 60) { premAt = DateTime.UtcNow; PremiumKontrola(); }   // ⭐ koniec próby w trakcie pracy
            if (eng.Proc.Bypass != BezZmian) eng.Proc.Bypass = BezZmian;   // 🎬 stan przetwarzania liczony przy każdym odświeżeniu - napis i dźwięk zawsze zgodne
            bool proc = eng.Running && !eng.Proc.Bypass;   // „Bez przetwarzania” - Velivo może wtedy poprawiać sam
            if (proc && busyMx == null) busyMx = new Mutex(true, "VelivoAudioBalance.Przetwarza");
            if (proc && eng.DelayMs != delayShown) { delayShown = eng.DelayMs; try { File.WriteAllText(Path.Combine(App.DataDir, "opoznienie-ms.txt"), delayShown.ToString()); } catch (Exception ex) { App.LogError(ex); } }   // dla Velivo: obraz równo z dźwiękiem
            else if (!proc && busyMx != null) { try { busyMx.ReleaseMutex(); } catch (Exception) { } busyMx.Dispose(); busyMx = null; }
            { var vt = velivoOn ? (proc ? L.T("🔗 Velivo Audio Balance wykryte – czeka, a ten program poprawia cały dźwięk (przeglądarka Velivo, odtwarzacz, inne programy); filmy w odtwarzaczu Velivo zgrane z obrazem, wskaźniki widać też w Velivo") : L.T("🔗 Velivo Audio Balance wykryte – poprawia dźwięk odtwarzacza Velivo samo (ten program teraz nie przetwarza całego dźwięku)")) : "";
              if (velivoTxt.Text != vt) { velivoTxt.Text = vt; velivoTxt.Visibility = vt.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }
            { var ft = eng.Running && !eng.Proc.Bypass && !eng.FiltrStan.StartsWith("✅") && eng.FiltrStan != L.T("Velivo Sonic gotowy – nic teraz nie gra") ? "🎚 " + eng.FiltrStan + L.T("  ▶ kliknij tutaj, aby wpiąć filtr od nowa") : "";   // pełny powód, gdy filtr jeszcze nie przekazuje dźwięku
              if (filtrTxt.Text != ft) { filtrTxt.Text = ft; filtrTxt.Visibility = ft.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
              if (eng.Running && AbEngine.FiltrWpiety())
              {   // stan słowami: przetwarza (z wynikiem LUFS), bez zmian albo powód, czemu filtr jeszcze nie przekazuje dźwięku
                bool ok = eng.FiltrStan.StartsWith("✅");
                var st = eng.Proc.Bypass || ok || eng.FiltrStan == L.T("Velivo Sonic gotowy – nic teraz nie gra") ? "" : "● " + eng.FiltrStan;   // 🔕 „działa” bez napisu – tylko problem (właściciel 2026-12-21)
                if (status.Text != st) { status.Text = st; status.ToolTip = st.Length > 0 ? st : null; status.Foreground = Ostrz; status.Visibility = st.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } } }
        }
        // 🔗 Velivo działa? (znak od Velivo) - wtedy jego Audio Balance czeka, a film w Velivo jest zgrany z opóźnieniem tego programu
        static bool VelivoRunning() { try { if (Mutex.TryOpenExisting(@"Local\VelivoAudioBalance.Velivo", out var m)) { m.Dispose(); return true; } } catch (UnauthorizedAccessException) { return true; } catch (Exception) { } return false; }
        static bool Autostart
        {
            get => StartZWindows.Wlaczony("VelivoAudioBalance");
            set => StartZWindows.Ustaw("VelivoAudioBalance", value ? "\"" + Environment.ProcessPath + "\" --zasobnik" : null);
        }

        void BuildTray()
        {
            tray = new System.Windows.Forms.NotifyIcon { Visible = true, Text = "Velivo Audio Balance for Windows" };
            tray.Icon = AbIcon.Frame(double.NegativeInfinity);   // słupki Audio Balance - rosną z głośnością (Tick)
            var m = new System.Windows.Forms.ContextMenuStrip();
            m.Items.Add(L.T("Pokaż"), null, (s, e) => Show());
            m.Items.Add(L.T("📌 Widżet na pulpicie (wł./wył.)"), null, (s, e) => win.Dispatcher.Invoke(widget.Toggle));
            var zm = new System.Windows.Forms.ToolStripMenuItem(L.T("⏸ Bez przetwarzania"), null, (s, e) => win.Dispatcher.Invoke(() => Przetwarzanie(BezZmian)));
            m.Items.Add(zm); m.Opening += (s, e) => zm.Checked = BezZmian;   // ✓ gdy dźwięk Windows gra bez zmian
            var mini = new System.Windows.Forms.ToolStripMenuItem(L.T("Uruchamiaj zminimalizowany")); m.Opening += (s, e) => mini.Checked = StartZWindows.Zminimalizowany("VelivoAudioBalance"); mini.Click += (s, e) => StartZWindows.UstawZminimalizowany("VelivoAudioBalance", !StartZWindows.Zminimalizowany("VelivoAudioBalance")); m.Items.Add(mini);
            m.Items.Add(L.T("✕ Zamknij ") + "Velivo Audio Balance", null, (s, e) => win.Dispatcher.Invoke(Exit));
            tray.ContextMenuStrip = m; tray.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) win.Dispatcher.Invoke(Show); };
            // 🧩 Velivo Centrum: ikona chowa się przy działającym Centrum (chyba że wybrano „też przy zegarze”), prawy przycisk w Centrum = to menu
            CentrumZasobnik.Podlacz(tray);
        }
        internal void ShowMain() => Show();
        internal void ToggleBypass() { Put("obejscie", Get("obejscie") == "1" ? "0" : "1"); Apply(); }
        AbWidget widget; Button recBtn;
        static string RecDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Velivo Audio Balance");
        void ToggleRec()
        {
            var r = eng.Rec;
            if (r == null)
            {
                if (!eng.Running) { Toast(L.T("Najpierw musi działać dźwięk (Windows gra przez Audio Balance)")); return; }
                try { eng.Rec = new AbRecorder(RecDir); recBtn.Background = Bad; } catch (Exception ex) { App.LogError(ex); Toast(L.T("Nie udało się zacząć nagrania: ") + ex.Message); }
                return;
            }
            eng.Rec = null; r.Dispose(); recBtn.Background = BtnBg; SetText(recBtn, L.T("⏺ Nagrywaj"));
            Toast(L.T("✔ Zapisano: ") + Path.GetFileName(r.Path) + " (" + TimeSpan.FromSeconds(r.Frames / (double)AbProcessor.Fs).ToString(@"h\:mm\:ss") + ")");
            try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + r.Path + "\""); } catch (Exception) { }
        }
        void Show()
        {
            Status(); win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate();
            SonicSprawdz();
        }
        // 🎚 Store Edition bez silnika: przy każdym uruchomieniu (raz) - proste pytanie (przy otwarciu okna i gdy silnik zniknie w trakcie, np. po odinstalowaniu); dalej napis w oknie (klik = pobierz i zainstaluj)
        int sonicTik; bool sonicPytano;   // raz na uruchomienie programu - póki silnika brak, pytanie wraca przy każdym starcie
        void SonicSprawdz()
        {
            if (!win.IsVisible) return;
            if (FiltrInstalator == null && !AbEngine.FiltrZainstalowany() && !sonicPytano)
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    sonicPytano = true;
                    if (Pytaj(L.T("Audio Balance potrzebuje silnika Velivo Sonic"), L.T("Bez niego program tylko mierzy dźwięk. Kliknij „Pobierz i zainstaluj” i odpowiedz „Tak” w oknie Windows – resztę program zrobi sam i uruchomi się od nowa.\n\nVelivo Sonic to autorski silnik dźwięku Velivo Labs – lekki (ok. 2 MB), bez wirtualnego kabla i dodatkowych urządzeń dźwięku. Jest bezpieczny: pobiera się z oficjalnego wydania Velivo, nie wysyła żadnych danych, a odinstalowanie przywraca dźwięk Windows sprzed instalacji. W każdej chwili, bez odinstalowywania, wrócisz do zwykłego dźwięku Windows przyciskiem „⏸ Bez przetwarzania”."), L.T("Pobierz i zainstaluj"), null, false, L.T("Później")))
                        SonicZainstaluj();
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            else if (Get("sonic-swiezo") == "1")
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Put("sonic-swiezo", "");
                    Pytaj(L.T("Velivo Sonic zainstalowany"), L.T("Audio Balance poprawia teraz cały dźwięk Windows – filmy, gry i muzykę."), L.T("OK"), null, false, "");
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        // ↺ ustawienia domyślne – przycisk w oknie i instalator (--domyslne): dźwięk jak po świeżej instalacji. Zostają: zapisane zestawy kompresora,
        //    lista wtyczek VST3 (łańcuch wyłączony), położenie i wygląd widżetu, foldery plików, start z Windows, Velivo Sonic
        static readonly string[] KluczeDzwieku = { "profil", "sila", "dialogi", "cel", "cel-auto", "obejscie", "eq", "eq-db", "eq-nazwa", "cichy", "cichy-db", "cichy-prog", "kompresor", "kompresor-nazwa", "opoznienie-ms", "wlaczony", "si", "full-auto-zrodla" };
        internal static void UstawieniaDomyslne(bool zapisaneTez = true)
        {
            try
            {
                var d = File.Exists(SetFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SetFile)) ?? new Dictionary<string, string>() : new Dictionary<string, string>();
                foreach (var k in KluczeDzwieku) d.Remove(k);
                if (zapisaneTez && File.Exists(PlikZapisanych)) File.Delete(PlikZapisanych);   // 📋 zapisane ustawienia filmów, kanałów i programów też wracają do domyślnych
                Directory.CreateDirectory(App.DataDir); File.WriteAllText(SetFile, JsonSerializer.Serialize(d));
                var vf = Path.Combine(App.DataDir, "vst3.json");
                if (File.Exists(vf) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(vf)) is System.Text.Json.Nodes.JsonObject o) { o["Active"] = false; File.WriteAllText(vf, o.ToJsonString()); }
                App.LogInfo("Przywrócono ustawienia domyślne dźwięku");
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        // ↩ wypięcie filtra z programu (wersja ze sklepu nie ma deinstalatora, który by to zrobił) - jak deinstalator: instalator filtra --usun-wszystkie
        void PrzywrocDomyslne(bool zapisaneTez)
        {
            if (!Pytaj(zapisaneTez ? L.T("Zresetować wszystko?") : L.T("Wczytać ustawienia domyślne?"),
                (zapisaneTez ? L.T("Wszystkie ustawienia dźwięku jak po instalacji – zapisane ustawienia filmów, kanałów i programów zostaną usunięte.") : L.T("Korektor, suwaki i kompresor jak po instalacji. Zapisane ustawienia filmów, kanałów i programów zostają."))
                + L.T(" Zostają: zestawy kompresora, lista wtyczek VST3 (wyłączone), widżet i start z Windows. Program uruchomi się ponownie – dźwięk gra dalej."), L.T("↺ Tak"))) return;
            UstawieniaDomyslne(zapisaneTez); try { set = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(SetFile)) ?? set; } catch (Exception ex) { App.LogError(ex); }   // zamykany program zapisuje już tylko to, co zostało (widżet, foldery)
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath ?? "", "--restart") { UseShellExecute = false }); } catch (Exception ex) { App.LogError(ex); return; }
            Exit();   // nowe okno pokazuje domyślne wartości we wszystkich panelach
        }

        bool exiting;
        void Exit()
        {
            if (eng.Rec is { } r0) { eng.Rec = null; r0.Dispose(); }   // nagranie zamknięte poprawnie (nagłówek WAV)
            exiting = true;
            Application.Current.Shutdown();
        }
        public void Dispose()
        {
            try { tm?.Stop(); } catch (Exception) { }
            eng.Dispose();
            var ev = showEv; showEv = null; try { ev?.Dispose(); } catch (Exception) { }
            try { if (tray != null) { tray.Visible = false; tray.Dispose(); } } catch (Exception) { }
        }
    }
}
