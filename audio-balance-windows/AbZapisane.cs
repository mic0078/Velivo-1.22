using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Velivo
{
    // 📋 Zapisane ustawienia (makieta dokumentacja/makieta-audiobalance-zapisane.html, zatwierdzona 2026-12-21): każdy film, kanał i program
    //    ma własne ustawienia dźwięku – zapisują się same, gdy zmieniasz je w trakcie, i wracają, gdy znowu gra; okno z listą i wszystkimi parametrami.
    //    Jedno miejsce zamiast dawnych trzech (cele SI, kompresor dla programu, bardzo ciche dla programu) – przenoszone przy pierwszym starcie.
    sealed class ZapisWpis
    {
        public string Ost { get; set; } = "";   // ostatnio grało (yyyy-MM-ddTHH:mm:ss)
        public bool Wl { get; set; } = true;     // „Stosuj, gdy gra”
        public Dictionary<string, string> U { get; set; } = new Dictionary<string, string>();   // tylko to, co zapisane dla tego źródła
    }

    sealed partial class AbMain
    {
        static string PlikZapisanych => Path.Combine(App.DataDir, "zapisane-ustawienia.json");
        static readonly string[] KluczeZrodla = { "full-auto", "profil", "sila", "dialogi", "cel", "eq", "eq-db", "eq-nazwa", "cichy", "kompresor", "kompresor-nazwa" };
        Dictionary<string, ZapisWpis> zapisane = new Dictionary<string, ZapisWpis>(StringComparer.OrdinalIgnoreCase);
        string zrodlo, wczytane;   // co gra (📺 kanał / 🎬 film z Odtwarzacza Velivo albo program) · wpis wczytany ręcznie („Wczytaj teraz”) do zmiany źródła
        bool odswiezanie, ogolneWymus;   // przestawianie suwaków po zmianie źródła nie jest „zmianą użytkownika” · zapis do ustawień ogólnych z okna
        readonly List<Action> odswiez = new List<Action>();   // kontrolki głównego okna – pokazują ustawienia, które teraz działają
        Action zapOdswiez; TextBlock zapTxt;

        // ustawienia, które teraz działają: wczytane ręcznie albo grającego źródła (gdy „Stosuj, gdy gra”)
        ZapisWpis Akt { get { var k = wczytane ?? zrodlo; return k != null && zapisane.TryGetValue(k, out var w) && (w.Wl || wczytane != null) ? w : null; } }
        // gdzie trafia Twoja zmiana: do grającego (albo wczytanego) źródła; ogólne – gdy nic nie gra, źródło ma wyłączone „Stosuj” albo zmieniasz ogólne z okna
        string ZapisDla() { if (ogolneWymus) return null; if (wczytane != null) return wczytane; return zrodlo != null && (!zapisane.TryGetValue(zrodlo, out var w) || w.Wl) ? zrodlo : null; }
        ZapisWpis Wpis(string k) { if (!zapisane.TryGetValue(k, out var w)) zapisane[k] = w = new ZapisWpis { Ost = DateTime.Now.ToString("s", CultureInfo.InvariantCulture) }; return w; }
        void PutZrodlo(string zr, string k, string v) { var w = Wpis(zr); bool bylAuto = Wart(w, "full-auto") == "1"; w.U[k] = v; if (k != "full-auto") w.U["full-auto"] = "0"; if (bylAuto && k != "full-auto") Dispatcher.CurrentDispatcher.BeginInvoke(new Action(Apply));   /* 🎛 własne ustawienie = MANUAL dla tego źródła (FULL AUTO nie nadpisze Twojego kompresora); bez własnych – tryb ogólny */ if (k == "profil" || k == "sila" || k == "eq" || k == "eq-nazwa") ProfilSi(); ZapiszZapisane(); ZapStan(); zapOdswiez?.Invoke(); }
        void PutOgolne(string k, string v) { ogolneWymus = true; try { Put(k, v); } finally { ogolneWymus = false; } }

        void ZapisaneWczytaj()
        {
            try
            {
                if (File.Exists(PlikZapisanych)) { zapisane = new Dictionary<string, ZapisWpis>(JsonSerializer.Deserialize<Dictionary<string, ZapisWpis>>(File.ReadAllText(PlikZapisanych)) ?? new Dictionary<string, ZapisWpis>(), StringComparer.OrdinalIgnoreCase); return; }
                // pierwszy start: dawne zapisy dla programów / filmów / kanałów → jedno miejsce
                var cele = Path.Combine(App.DataDir, "si-cele.json");
                if (File.Exists(cele) && JsonSerializer.Deserialize<Dictionary<string, float>>(File.ReadAllText(cele)) is { } dc)
                    foreach (var kv in dc) Wpis(kv.Key).U["cel"] = kv.Value.ToString(CultureInfo.InvariantCulture);
                foreach (var ln in (Ogolne("kompresor-zrodla") ?? "").Split('\n')) { var i = ln.IndexOf('\u001F'); if (i > 0) Wpis(ln.Substring(0, i)).U["kompresor"] = ln.Substring(i + 1); }
                foreach (var src in (Ogolne("cichy-zrodla") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)) Wpis(src).U["cichy"] = "1";
                set.Remove("kompresor-zrodla"); set.Remove("cichy-zrodla");
                Directory.CreateDirectory(App.DataDir); File.WriteAllText(SetFile, JsonSerializer.Serialize(set));
                ZapiszZapisane(); File.Delete(cele);
                if (zapisane.Count > 0) App.LogInfo("📋 Zapisane ustawienia: przeniesiono " + zapisane.Count + " wpisów (cele SI, kompresor, bardzo ciche)");
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        void ZapiszZapisane()
        {
            try { Directory.CreateDirectory(App.DataDir); File.WriteAllText(PlikZapisanych + ".tmp", JsonSerializer.Serialize(zapisane)); File.Move(PlikZapisanych + ".tmp", PlikZapisanych, true); }
            catch (Exception ex) { App.LogError(ex); }
        }

        // ▶ inne źródło gra: jego ustawienia (albo ogólne) od razu w dźwięku i w kontrolkach okna
        void ZrodloZmiana(string nowe)
        {
            zrodlo = nowe; wczytane = null;
            if (nowe != null && zapisane.TryGetValue(nowe, out var w)) { w.Ost = DateTime.Now.ToString("s", CultureInfo.InvariantCulture); ZapiszZapisane(); }
            Stosuj();
        }
        void Stosuj()
        {
            bool fa = eng.Auto.On; Apply(); if (eng.Auto.On && !fa) eng.Auto.Reset();   // 🤖 to źródło ma FULL AUTO, poprzednie MANUAL - FULL AUTO zaczyna od nowa (jak po kliknięciu)
            odswiezanie = true;
            try { foreach (var a in odswiez) a(); MainWindow._abPreUi?.Invoke(eng.Proc.Pre.Params, Get("kompresor-nazwa")); }
            catch (Exception ex) { App.LogError(ex); }
            finally { odswiezanie = false; }
            ZapStan(); zapOdswiez?.Invoke();
        }
        // pasek pod nagłówkiem głównego okna: dla czego zapisują się Twoje zmiany
        void ZapStan()
        {
            if (zapTxt == null) return;
            var k = wczytane ?? zrodlo; var a = Akt;
            zapTxt.Text = k == null ? L.T("📋 Nic nie gra – zmiany dotyczą ustawień ogólnych · Zapisane ustawienia…")
                : a != null ? L.T("📋 Ustawienia dla: ") + Nazwa(k) + L.T(" – Twoje zmiany zapisują się tylko dla niego · Zapisane ustawienia…")
                : zapisane.ContainsKey(k) ? L.T("📋 Gra: ") + Nazwa(k) + L.T(" – jego ustawienia wyłączone, działają ogólne · Zapisane ustawienia…")
                : L.T("📋 Gra: ") + Nazwa(k) + L.T(" – zmienisz coś, a zapisze się tylko dla niego · Zapisane ustawienia…");
        }
        // 💾 z panelu SI i z okna: wszystkie obecne ustawienia dźwięku zapisane dla tego, co gra
        void ZapiszTerazGra()
        {
            if (zrodlo == null) { Toast(L.T("Nic teraz nie gra – włącz film, kanał albo muzykę.")); return; }
            var w = Wpis(zrodlo); foreach (var k in KluczeZrodla) if (!w.U.ContainsKey(k) && Get(k) is string v) w.U[k] = v;
            w.U["full-auto"] = "0"; w.Wl = true; ZapiszZapisane(); Stosuj(); Toast(L.T("📋 Zapisano ustawienia dla: ") + Nazwa(zrodlo));
        }

        static string Typ(string k) => k.StartsWith("📺") ? "kanal" : k.StartsWith("🎬") ? "film" : "program";
        static string Ikona(string k) => Typ(k) == "kanal" ? "📺" : Typ(k) == "film" ? "🎬" : "🎵";
        static string Nazwa(string k) => Typ(k) == "program" ? k : k.Substring(2).Trim();
        static string TypTekst(string k) => Typ(k) == "kanal" ? L.T("Kanał TV · Odtwarzacz Velivo") : Typ(k) == "film" ? L.T("Film · Odtwarzacz Velivo") : L.T("Dźwięk · program");

        // wartość i jej opis (wpis albo ogólne; ogólne puste = domyślne programu)
        string Wart(ZapisWpis w, string k) => w != null && w.U.TryGetValue(k, out var v) ? v : Ogolne(k) ?? Dom(k);
        string Dom(string k) => k switch { "full-auto" => "0", "cel" => CelDef.ToString(CultureInfo.InvariantCulture), "sila" => SilaDef, "profil" => "auto", "dialogi" => "0", "eq" => "0", "eq-db" => EqDef, "cichy" => "1", "cichy-db" => CichyDbDef.ToString(CultureInfo.InvariantCulture), "cichy-prog" => CichyProgDef.ToString(CultureInfo.InvariantCulture), _ => null };
        bool Inne(ZapisWpis w, string k) => w != null && w.U.TryGetValue(k, out var v) && v != (Ogolne(k) ?? Dom(k));
        static string Cel(string v) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? (f >= -0.5 ? "Auto" : f.ToString("0", CultureInfo.CurrentCulture) + " LUFS") : "–";
        string Sila(ZapisWpis w) { var p = Wart(w, "profil"); return p == "off" ? L.T("wyrównywanie wył.") : p == "limit" ? L.T("tylko szczyty") : Wart(w, "sila") switch { "light" => L.T("Lekko"), "strong" => L.T("Noc"), _ => L.T("Normalnie") }; }
        static string Tryb(string v) => v == "1" ? L.T("🤖 FULL AUTO") : L.T("🎛 MANUAL");
        static string Dialogi(string v) => v == "2" ? L.T("mocno") : v == "1" ? L.T("średnio") : L.T("wył.");
        string Cichy(ZapisWpis w) => Wart(w, "full-auto") == "1" ? L.T("🤖 dobiera FULL AUTO") : Wart(w, "cichy") == "1" ? L.T("wł. · +") + D(Wart(w, "cichy-db")) + L.T(" dB poniżej ") + D(Wart(w, "cichy-prog")) : L.T("wył.");
        static string D(string v) => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d.ToString("0.#", CultureInfo.CurrentCulture) : "–";
        DynParams Komp(ZapisWpis w) { var s = Wart(w, "kompresor"); return string.IsNullOrWhiteSpace(s) ? MainWindow.AbPreStartDef() : DynParams.Load(s); }
        string EqNazwa(ZapisWpis w) { var n = Wart(w, "eq-nazwa") ?? ""; return n.StartsWith("u:") ? "★ " + n.Substring(2) : EqRodzaje.FirstOrDefault(x => x.k == n).n ?? L.T("własne"); }
        static double[] EqZ(string s) { var c = (s ?? "").Split(','); var g = new double[10]; for (int i = 0; i < 10 && i < c.Length; i++) double.TryParse(c[i], NumberStyles.Float, CultureInfo.InvariantCulture, out g[i]); return g; }

        // 🪟 okna pamiętają położenie i wielkość (okno-<nazwa>: x;y;szer;wys); poza ekranem (inny monitor odłączony) – zwykłe miejsce
        void Pamietaj(Window w, string n, bool rozmiar)
        {
            var z = (Ogolne("okno-" + n) ?? "").Split(';').Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
            if (z.Length == 4 && !z.Any(double.IsNaN) && z[0] + Math.Min(z[2], 200) > SystemParameters.VirtualScreenLeft + 40 && z[0] < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40
                && z[1] >= SystemParameters.VirtualScreenTop - 10 && z[1] < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40)
            {
                w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = z[0]; w.Top = z[1];
                if (rozmiar && z[2] >= 400 && z[3] >= 300) { w.SizeToContent = SizeToContent.Manual; w.Width = Math.Max(w.MinWidth, z[2]); w.Height = Math.Max(w.MinHeight, z[3]); }
            }
            void Zapisz() { if (!w.IsLoaded) return; var r = w.WindowState == WindowState.Normal ? new Rect(w.Left, w.Top, w.ActualWidth, w.ActualHeight) : w.RestoreBounds; if (r.IsEmpty || double.IsNaN(r.Left)) return;
                PutOgolne("okno-" + n, string.Join(";", new[] { r.Left, r.Top, r.Width, r.Height }.Select(d => Math.Round(d).ToString(CultureInfo.InvariantCulture)))); }
            w.Closing += (s, e) => Zapisz(); w.IsVisibleChanged += (s, e) => { if (!w.IsVisible) Zapisz(); };   // zamknięcie, ✕ do zasobnika, „Do zasobnika”
        }

        // ▶ Odtwarzacz Velivo (ten sam potok co Velivo Asystent): „graj” filmu / kanału, „stan”, „pilot” – w tle, okno się nie zacina
        static string Odtwarzacz(string linia)
        {
            try
            {
                using (var p = new System.IO.Pipes.NamedPipeClientStream(".", "Velivo.Odtwarzacz.Asystent", System.IO.Pipes.PipeDirection.InOut))
                {
                    p.Connect(1500);
                    var w = new StreamWriter(p, new System.Text.UTF8Encoding(false)) { AutoFlush = true }; var r = new StreamReader(p, new System.Text.UTF8Encoding(false));
                    w.WriteLine(linia); return r.ReadLine() ?? "";
                }
            }
            catch (Exception) { return null; }   // Velivo / Odtwarzacz nie działa albo starsza wersja bez tych poleceń
        }
        async void Odtworz(string k, Window o)
        {
            try
            {
                if (Typ(k) == "program") { MessageBox.Show(o, Nazwa(k) + L.T(" – to dźwięk z programu. Włącz go w tym programie, a ustawienia wrócą same."), "Velivo Audio Balance"); return; }
                var od = await System.Threading.Tasks.Task.Run(() => Odtwarzacz("graj\u001f" + (Typ(k) == "kanal" ? "tv" : "film") + "\u001f" + Nazwa(k)));
                if (od == null) MessageBox.Show(o, L.T("Odtwarzacz Velivo nie odpowiada – uruchom Velivo albo Velivo Odtwarzacz (najnowsza wersja)."), "Velivo Audio Balance");
                else if (od != "ok") MessageBox.Show(o, L.T("Nie znalazłem w Odtwarzaczu Velivo: ") + Nazwa(k) + L.T(" – mógł zniknąć z biblioteki albo z listy kanałów."), "Velivo Audio Balance");
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        // ⏯ jeden przycisk: pauza / wznowienie w Odtwarzaczu Velivo, który ma otwarty film; gdy działa kilka programów Velivo z odtwarzaczem,
        //    potok łączy z dowolnym – „pusta odpowiedź” = ten program nic nie gra, próba z następnym (do 4); żaden nie gra – klawisz multimediów Windows
        async void OdtwarzajPauza()
        {
            try
            {
                string wyn = null;
                for (int i = 0; i < 4 && wyn != "ok"; i++) { wyn = await System.Threading.Tasks.Task.Run(() => Odtwarzacz("pilot\u001fplay\u001f\u001f0")); if (wyn == null) break; if (wyn != "ok") await System.Threading.Tasks.Task.Delay(120); }
                if (wyn != "ok") { keybd_event(0xB3, 0, 0, UIntPtr.Zero); keybd_event(0xB3, 0, 2, UIntPtr.Zero); }
                App.LogInfo("⏯ Odtwarzaj / pauza: " + (wyn == "ok" ? "Odtwarzacz Velivo" : wyn == null ? "Velivo nie odpowiada – klawisz multimediów" : "w Velivo nic nie gra – klawisz multimediów"));
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        Window zapWin;
        void OknoZapisanych()
        {
            if (zapWin != null) { zapWin.Activate(); return; }
            double sw = Math.Min(1280, SystemParameters.WorkArea.Width - 20), sh = Math.Min(720, SystemParameters.WorkArea.Height - 20);
            var o = zapWin = new Window { Title = L.T("Zapisane ustawienia – Velivo Audio Balance"), Width = sw, Height = sh, MinWidth = 1000, MinHeight = 600, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            o.Resources.MergedDictionaries.Add(AbStyl.Res); Velivo.VelivoTlo.Podpis(o);
            try { o.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/audiobalance.ico")); } catch (Exception) { }
            o.Closed += (s, e) => { zapWin = null; zapOdswiez = null; };
            o.KeyDown += (s, e) => { if (e.Key == Key.Escape) o.Close(); };
            string wyb = wczytane ?? zrodlo; bool ogolne = wyb == null, roznice = false; string filtr = "", typF = null, sort = Ogolne("zapisane-sort") ?? "ost";
            var Zolty = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4A)); var Ziel = new SolidColorBrush(Color.FromRgb(0x3F, 0xD6, 0x8A));
            var g = new Grid { Margin = new Thickness(18, 16, 18, 16) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(410) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            // ◀ lewa kolumna: nagłówek, szukanie, filtry, lista, przyciski
            var lewa = new DockPanel(); g.Children.Add(lewa);
            var nag = new StackPanel(); nag.Children.Add(T(L.T("📋 Zapisane ustawienia"), 22, Fg, true)); var op = T(L.T("Twoje ustawienia dla każdego filmu, kanału i programu. Gdy znowu gra – wracają same. Żółte = inne niż ogólne."), 12.5, Dim); op.TextWrapping = TextWrapping.Wrap; nag.Children.Add(op);
            var kn = Card(nag); DockPanel.SetDock(kn, Dock.Top); lewa.Children.Add(kn);
            var szuk = new TextBox { Background = new SolidColorBrush(Color.FromArgb(0xA6, 0x0C, 0x0E, 0x1A)), Foreground = Fg, CaretBrush = Fg, BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), Padding = new Thickness(8, 5, 8, 5), FontSize = 13, Margin = new Thickness(0, 0, 0, 8), ToolTip = L.T("🔍 Szukaj po nazwie filmu, kanału albo programu") };
            DockPanel.SetDock(szuk, Dock.Top); lewa.Children.Add(szuk);
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(chips, Dock.Top); lewa.Children.Add(chips);
            var sortP = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var sl0 = T(L.T("Sortuj:"), 12.5, Dim); sl0.VerticalAlignment = VerticalAlignment.Center; sl0.Margin = new Thickness(0, 0, 8, 0); DockPanel.SetDock(sl0, Dock.Left); sortP.Children.Add(sl0);
            var sortC = new ComboBox { ToolTip = L.T("Kolejność listy – to, co teraz gra, jest zawsze na górze. Wybór zapamiętany.") };
            foreach (var (k, n) in new[] { ("ost", L.T("ostatnio grane")), ("nazwa", L.T("nazwa A–Z")), ("zmiany", L.T("najwięcej zmian")), ("rodzaj", L.T("rodzaj: filmy, kanały, dźwięk")) }) sortC.Items.Add(new ComboBoxItem { Content = n, Tag = k });
            sortC.SelectedItem = sortC.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == sort) ?? sortC.Items[0];
            sortP.Children.Add(sortC); DockPanel.SetDock(sortP, Dock.Top); lewa.Children.Add(sortP);
            var dol = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(dol, Dock.Bottom); lewa.Children.Add(dol);
            var lista = new StackPanel(); lewa.Children.Add(new Border { Background = Card2, CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = lista } });
            // ▶ prawa kolumna: nagłówek wpisu, Głośność, Kompresor, Korektor, przyciski
            var prawa = new DockPanel(); Grid.SetColumn(prawa, 2); g.Children.Add(prawa);
            var naglP = new DockPanel(); var kp = Card(naglP); DockPanel.SetDock(kp, Dock.Top); prawa.Children.Add(kp);
            var przyc = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(przyc, Dock.Bottom); prawa.Children.Add(przyc);
            var tresc = new Grid(); tresc.ColumnDefinitions.Add(new ColumnDefinition()); tresc.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) }); tresc.ColumnDefinitions.Add(new ColumnDefinition());
            tresc.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); tresc.RowDefinitions.Add(new RowDefinition());
            prawa.Children.Add(tresc);

            Button Chip(string t, bool on, Action a) { var b = Mk(t, a); b.Padding = new Thickness(10, 4, 10, 4); b.Margin = new Thickness(0, 0, 6, 0); if (on) b.Background = Acc; return b; }
            IEnumerable<KeyValuePair<string, ZapisWpis>> Widoczne() => zapisane.Where(x => (typF == null || Typ(x.Key) == typF) && (filtr.Length == 0 || Nazwa(x.Key).IndexOf(filtr, StringComparison.CurrentCultureIgnoreCase) >= 0))
                .OrderByDescending(x => x.Key == zrodlo).ThenBy(x => sort == "nazwa" ? Nazwa(x.Key) : sort == "rodzaj" ? Typ(x.Key) + Nazwa(x.Key) : "", StringComparer.CurrentCultureIgnoreCase)
                .ThenByDescending(x => sort == "zmiany" ? x.Value.U.Count : 0).ThenByDescending(x => x.Value.Ost);   // ▶ to, co gra – zawsze na górze; potem wybrane sortowanie (zapamiętane)
            string Kiedy(string s) { if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return ""; return d.Date == DateTime.Today ? L.T("ostatnio dziś ") + d.ToString("HH:mm") : d.Date == DateTime.Today.AddDays(-1) ? L.T("wczoraj ") + d.ToString("HH:mm") : d.ToString("dd.MM HH:mm"); }
            string Zmiany(int n) => n + (n == 1 ? L.T(" zmiana") : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 10 || n % 100 >= 20) ? L.T(" zmiany") : L.T(" zmian"));
            void Lewa()
            {
                chips.Children.Clear();
                chips.Children.Add(Chip(L.T("Wszystkie ") + zapisane.Count, typF == null, () => { typF = null; Lewa(); }));
                foreach (var (t, n) in new[] { ("film", L.T("🎬 Filmy ")), ("kanal", L.T("📺 Kanały ")), ("program", L.T("🎵 Dźwięk ")) }) { var tt = t; chips.Children.Add(Chip(n + zapisane.Keys.Count(k => Typ(k) == tt), typF == tt, () => { typF = tt; Lewa(); })); }
                lista.Children.Clear();
                foreach (var kv in Widoczne())
                {
                    var k = kv.Key; bool gra = k == zrodlo, sel = !ogolne && k == wyb;
                    var r = new DockPanel(); var ik = T(Ikona(k), 18); ik.Width = 28; ik.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ik, Dock.Left); r.Children.Add(ik);
                    FrameworkElement znak = gra ? new Border { BorderBrush = Ziel, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center, Child = T(L.T("▶ gra"), 11, Ziel) }
                        : T(kv.Value.Wl ? "⚙" : "⏸", 13, kv.Value.Wl ? Zolty : Dim);
                    if (!gra) { znak.VerticalAlignment = VerticalAlignment.Center; znak.ToolTip = kv.Value.Wl ? L.T("Ma własne ustawienia – wracają, gdy gra") : L.T("Własne ustawienia wyłączone – działają ogólne"); }
                    DockPanel.SetDock(znak, Dock.Right); r.Children.Add(znak);
                    var n = new StackPanel(); n.Children.Add(T(Nazwa(k), 13.5)); n.Children.Add(T(Kiedy(kv.Value.Ost) + " · " + Zmiany(kv.Value.U.Count), 11.5, Dim)); r.Children.Add(n);
                    var b = new Border { Child = r, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand,
                        Background = sel ? new SolidColorBrush(Color.FromArgb(0x5A, 0x7C, 0x5C, 0xFF)) : new SolidColorBrush(Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF)), BorderBrush = sel ? Zolty : Brushes.Transparent, BorderThickness = new Thickness(1.5) };
                    b.MouseEnter += (s, e) => { if (!(k == wyb && !ogolne)) b.Background = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)); };
                    b.MouseLeave += (s, e) => { if (!(k == wyb && !ogolne)) b.Background = new SolidColorBrush(Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF)); };
                    b.MouseLeftButtonUp += (s, e) => { wyb = k; ogolne = false; Calosc(); };
                    b.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { e.Handled = true; Odtworz(k, o); } };   // ▶ dwuklik – odtwarza ten film / kanał
                    b.ToolTip = Typ(k) == "program" ? L.T("Kliknij – ustawienia. Dźwięk z programu – odtwarzasz go w tym programie.") : L.T("Kliknij – ustawienia · dwuklik – odtwórz w Odtwarzaczu Velivo");
                    lista.Children.Add(b);
                }
                if (lista.Children.Count == 0) { var p = T(zapisane.Count == 0 ? L.T("Jeszcze nic nie zapisano. Zmień ustawienie, gdy gra film, kanał albo muzyka – zapisze się samo dla niego. Albo kliknij „＋ Zapisz to, co teraz gra”.") : L.T("Nic nie pasuje do szukania."), 12.5, Dim); p.TextWrapping = TextWrapping.Wrap; p.Margin = new Thickness(6); lista.Children.Add(p); }
            }
            Grid Tabela(string tytul, IEnumerable<(string nazwa, string wartosc, bool inna, string og)> wiersze)
            {
                var t = new Grid(); t.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) }); t.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
                t.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var h = T(tytul, 14, Fg, true); h.Margin = new Thickness(0, 0, 0, 6); Grid.SetColumnSpan(h, 2); t.Children.Add(h);
                int r = 1;
                foreach (var (nz, wt, inna, og) in wiersze)
                {
                    if (roznice && !inna) continue;
                    t.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var a = T(nz, 13, Dim); a.Margin = new Thickness(0, 5, 6, 5); Grid.SetRow(a, r); t.Children.Add(a);
                    var v = new TextBlock { FontSize = 13, Margin = new Thickness(0, 5, 0, 5), TextWrapping = TextWrapping.Wrap };
                    v.Inlines.Add(new System.Windows.Documents.Run(wt) { Foreground = inna ? Zolty : Fg, FontWeight = inna ? FontWeights.SemiBold : FontWeights.Normal });
                    if (inna && og != null) v.Inlines.Add(new System.Windows.Documents.Run(L.T("  ogólne ") + og) { Foreground = Dim, FontSize = 11.5 });
                    Grid.SetRow(v, r); Grid.SetColumn(v, 1); t.Children.Add(v);
                    var linia = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(0, 0, 0, 1) }; Grid.SetRow(linia, r); Grid.SetColumnSpan(linia, 2); t.Children.Add(linia);
                    r++;
                }
                if (r == 1) { t.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var p = T(L.T("bez różnic – jak ogólne"), 12.5, Dim); Grid.SetRow(p, 1); Grid.SetColumnSpan(p, 2); t.Children.Add(p); }
                return t;
            }
            void Prawa()
            {
                var w = ogolne ? null : zapisane.TryGetValue(wyb ?? "", out var x) ? x : null;
                if (!ogolne && w == null) ogolne = true;
                naglP.Children.Clear(); tresc.Children.Clear(); przyc.Children.Clear();
                var ik = T(ogolne ? "⚙" : Ikona(wyb), 30); ik.Margin = new Thickness(0, 0, 14, 0); ik.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ik, Dock.Left); naglP.Children.Add(ik);
                if (!ogolne)
                {
                    var wl = new CheckBox { Style = AbStyl.Sw, IsChecked = w.Wl, VerticalAlignment = VerticalAlignment.Center, ToolTip = L.T("Włączone: te ustawienia wracają same, gdy gra. Wyłączone: zostają zapisane, ale działają ogólne.") };
                    wl.Click += (s, e) => { w.Wl = wl.IsChecked == true; ZapiszZapisane(); Stosuj(); };
                    var sp0 = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; sp0.Children.Add(wl); var wt = T(L.T("Stosuj, gdy gra"), 13.5); wt.Margin = new Thickness(8, 0, 0, 0); wt.VerticalAlignment = VerticalAlignment.Center; sp0.Children.Add(wt);
                    DockPanel.SetDock(sp0, Dock.Right); naglP.Children.Add(sp0);
                }
                var ns = new StackPanel(); ns.Children.Add(T(ogolne ? L.T("Ustawienia ogólne") : Nazwa(wyb), 22, Fg, true));
                string st = ogolne ? L.T("Działają dla wszystkiego, co nie ma własnych ustawień (albo ma je wyłączone).")
                    : TypTekst(wyb) + " · " + L.T("zapisane ") + Kiedy(w.Ost).Replace(L.T("ostatnio "), "") + (wyb == zrodlo ? (Akt == w ? L.T(" · teraz gra – ustawienia działają") : L.T(" · teraz gra – działają ogólne")) : wyb == wczytane ? L.T(" · wczytane ręcznie – działają teraz") : "");
                ns.Children.Add(T(st, 12.5, Dim)); naglP.Children.Add(ns);
                bool pal = Akt == w && w != null && wyb == zrodlo; double siAdj = eng.Proc.SiAktywna ? eng.Proc.SiAdj : 0;
                var glo = Tabela(L.T("🎯 Głośność"), new[]
                {
                    (L.T("Tryb"), Tryb(Wart(w, "full-auto")), Inne(w, "full-auto"), Tryb(Ogolne("full-auto") ?? "0")),
                    (L.T("Cel LUFS"), Cel(Wart(w, "cel")), Inne(w, "cel"), Cel(Ogolne("cel") ?? Dom("cel"))),
                    (L.T("Siła"), Sila(w), Inne(w, "sila") || Inne(w, "profil"), Sila(null)),
                    (L.T("Bardzo ciche nagrania"), Cichy(w), Inne(w, "cichy"), Cichy(null)),
                    (L.T("Wyraźne dialogi"), Dialogi(Wart(w, "dialogi")), Inne(w, "dialogi"), Dialogi(Ogolne("dialogi") ?? "0")),
                    (L.T("Poprawka SI (nauka)"), ogolne || pal ? (Math.Abs(siAdj) >= 0.05 ? siAdj.ToString("+0.0;-0.0", CultureInfo.CurrentCulture) + " dB" : "0 dB") : L.T("widać, gdy gra"), false, (string)null),
                    (L.T("Wtyczki VST3"), (Vst3.Active ? L.T("wł.") : L.T("wył.")) + L.T(" (wspólne)"), false, (string)null),
                });
                var kp2 = Komp(w); var ko = Komp(null); bool auto = Wart(w, "full-auto") == "1";
                string Pk(DynParams p) => p.ThresholdDb.ToString("0", CultureInfo.CurrentCulture) + " dB · " + p.Ratio.ToString("0.#", CultureInfo.CurrentCulture) + ":1";
                var kom = Tabela(L.T("🎚 Kompresor"), new[]
                {
                    (L.T("Zestaw"), (auto ? L.T("🤖 dobiera FULL AUTO · Twój zapisany: ") : "") + (kp2.IsEnabled ? "" : L.T("wył. · ")) + (Wart(w, "kompresor-nazwa") ?? L.T("Własny")), Inne(w, "kompresor") || Inne(w, "kompresor-nazwa"), Ogolne("kompresor-nazwa") ?? L.T("domyślny")),
                    (L.T("Próg / stosunek"), (kp2.AutoThreshold ? L.T("auto · ") : "") + Pk(kp2), Inne(w, "kompresor") && (kp2.ThresholdDb != ko.ThresholdDb || kp2.Ratio != ko.Ratio), Pk(ko)),
                    (L.T("Atak / powrót"), kp2.AttackMs.ToString("0", CultureInfo.CurrentCulture) + " / " + kp2.ReleaseMs.ToString("0", CultureInfo.CurrentCulture) + " ms", Inne(w, "kompresor") && (kp2.AttackMs != ko.AttackMs || kp2.ReleaseMs != ko.ReleaseMs), ko.AttackMs.ToString("0") + " / " + ko.ReleaseMs.ToString("0") + " ms"),
                    (L.T("Kolano · podbicie"), kp2.KneeDb.ToString("0.#", CultureInfo.CurrentCulture) + " dB · " + kp2.MakeupGainDb.ToString("+0.#;-0.#;0", CultureInfo.CurrentCulture) + " dB", Inne(w, "kompresor") && (kp2.KneeDb != ko.KneeDb || kp2.MakeupGainDb != ko.MakeupGainDb), ko.KneeDb.ToString("0.#") + " dB · " + ko.MakeupGainDb.ToString("+0.#;-0.#;0") + " dB"),
                    (L.T("Mix"), kp2.MixPercent.ToString("0", CultureInfo.CurrentCulture) + " %", Inne(w, "kompresor") && kp2.MixPercent != ko.MixPercent, ko.MixPercent.ToString("0") + " %"),
                    (L.T("Ekspander"), kp2.ExpanderThresholdDb.ToString("0", CultureInfo.CurrentCulture) + " dB · " + kp2.ExpanderRatio.ToString("0.#", CultureInfo.CurrentCulture) + ":1", Inne(w, "kompresor") && (kp2.ExpanderThresholdDb != ko.ExpanderThresholdDb || kp2.ExpanderRatio != ko.ExpanderRatio), ko.ExpanderThresholdDb.ToString("0") + " dB · " + ko.ExpanderRatio.ToString("0.#") + ":1"),
                    (L.T("Wykrywanie"), kp2.DetectionMode == DynDetection.Peak ? L.T("Peak (szczyty)") : L.T("RMS (dialogi, muzyka)"), Inne(w, "kompresor") && kp2.DetectionMode != ko.DetectionMode, ko.DetectionMode == DynDetection.Peak ? L.T("Peak (szczyty)") : L.T("RMS (dialogi, muzyka)")),
                    (L.T("Próg automatyczny"), kp2.AutoThreshold ? L.T("wł. · +") + kp2.AutoOffsetDb.ToString("0.#", CultureInfo.CurrentCulture) + " dB" : L.T("wył."), Inne(w, "kompresor") && (kp2.AutoThreshold != ko.AutoThreshold || kp2.AutoOffsetDb != ko.AutoOffsetDb), ko.AutoThreshold ? L.T("wł.") : L.T("wył.")),
                    (L.T("Automatyczne podbicie"), kp2.AutoMakeup ? L.T("wł.") : L.T("wył."), Inne(w, "kompresor") && kp2.AutoMakeup != ko.AutoMakeup, ko.AutoMakeup ? L.T("wł.") : L.T("wył.")),
                });
                var c1 = Card(glo); c1.Margin = new Thickness(0, 0, 0, 10); tresc.Children.Add(c1);
                var c2 = Card(kom); c2.Margin = new Thickness(0, 0, 0, 10); Grid.SetColumn(c2, 2); tresc.Children.Add(c2);
                // 🎛 korektor: nazwa brzmienia i 10 pasm (słupki od linii 0 dB w górę / w dół)
                var eqS = new StackPanel(); var eh = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
                bool eqOn = Wart(w, "eq") == "1", eqInne = Inne(w, "eq") || Inne(w, "eq-db") || Inne(w, "eq-nazwa");
                eh.Inlines.Add(new System.Windows.Documents.Run(L.T("🎛 Korektor – ")) { Foreground = Fg });
                eh.Inlines.Add(new System.Windows.Documents.Run(eqOn ? EqNazwa(w) : L.T("wył.")) { Foreground = eqInne ? Zolty : Fg });
                if (eqInne) eh.Inlines.Add(new System.Windows.Documents.Run(L.T("  (ogólne: ") + ((Ogolne("eq") ?? "0") == "1" ? EqNazwa(null) : L.T("wył.")) + ")") { Foreground = Dim, FontSize = 11.5 });
                eqS.Children.Add(eh);
                var eqG = new Grid { Height = 120, Opacity = eqOn ? 1 : 0.45 }; var db = EqZ(Wart(w, "eq-db"));
                for (int i = 0; i < 10; i++)
                {
                    eqG.ColumnDefinitions.Add(new ColumnDefinition()); var col = new Grid(); col.RowDefinitions.Add(new RowDefinition()); col.RowDefinitions.Add(new RowDefinition()); col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
                    double hgt = Math.Max(2, Math.Abs(db[i]) / 12 * 50);
                    var bar = new Border { Width = 14, Height = hgt, CornerRadius = new CornerRadius(3), Background = new LinearGradientBrush(Color.FromRgb(0x2E, 0xC4, 0xC4), Color.FromRgb(0x7C, 0x5C, 0xFF), 90), VerticalAlignment = db[i] >= 0 ? VerticalAlignment.Bottom : VerticalAlignment.Top, ToolTip = AbProcessor.EqFreq[i] + " Hz: " + db[i].ToString("+0;-0;0") + " dB" };
                    Grid.SetRow(bar, db[i] >= 0 ? 0 : 1); col.Children.Add(bar);
                    double fq = AbProcessor.EqFreq[i]; var lab = T(fq >= 1000 ? (fq / 1000) + "k" : fq.ToString(), 10, Dim); lab.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetRow(lab, 2); col.Children.Add(lab);
                    Grid.SetColumn(col, i); eqG.Children.Add(col);
                }
                var zero = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(0, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) }; Grid.SetColumnSpan(zero, 10); eqG.Children.Add(zero);
                eqS.Children.Add(eqG);
                var c3 = Card(eqS); c3.Margin = new Thickness(0); Grid.SetRow(c3, 1); Grid.SetColumnSpan(c3, 3); tresc.Children.Add(c3);
                if (ogolne) { przyc.Children.Add(Mk(L.T("📄 Kopiuj na inne…"), () => Kopiuj(null), L.T("Ustawienia ogólne jako własne dla wybranych filmów, kanałów i programów."))); return; }
                var wcz = Mk(L.T("✓ Wczytaj teraz"), () => { wczytane = wyb == zrodlo ? null : wyb; if (!w.Wl && wyb == zrodlo) { w.Wl = true; ZapiszZapisane(); } Stosuj(); }, L.T("Te ustawienia działają od razu – do zmiany tego, co gra.")); wcz.Background = new SolidColorBrush(Color.FromRgb(0x2F, 0x8F, 0x5B));
                przyc.Children.Add(wcz);
                przyc.Children.Add(Mk(L.T("✏ Zmień w oknie Audio Balance"), () => { wczytane = wyb == zrodlo ? null : wyb; if (!w.Wl && wyb == zrodlo) { w.Wl = true; ZapiszZapisane(); } Stosuj(); Show(); }, L.T("Otwiera zwykłe suwaki – każda zmiana zapisuje się dla: ") + Nazwa(wyb)));
                var por = Mk(roznice ? L.T("⇄ Pokaż wszystko") : L.T("⇄ Porównaj z ogólnymi"), () => { roznice = !roznice; Prawa(); }, L.T("Tylko to, co różni się od ustawień ogólnych.")); if (roznice) por.Background = Acc; przyc.Children.Add(por);
                przyc.Children.Add(Mk(L.T("📄 Kopiuj na inne…"), () => Kopiuj(wyb), L.T("Te ustawienia także dla innych filmów, kanałów, programów albo jako ogólne.")));
                var us = Mk(L.T("🗑 Usuń"), () =>
                {
                    if (!Pytaj(L.T("Usunąć zapisane ustawienia?"), Nazwa(wyb) + L.T(" – gdy znowu zagra, zadziałają ustawienia ogólne."), L.T("🗑 Usuń"), o)) return;
                    zapisane.Remove(wyb); if (wczytane == wyb) wczytane = null; ZapiszZapisane(); wyb = zrodlo; ogolne = wyb == null || !zapisane.ContainsKey(wyb); Stosuj();
                }, L.T("Usuwa własne ustawienia tego źródła (z pytaniem)."));
                Grozny(us); przyc.Children.Add(us);
            }
            // 📄 kopiowanie: wybrane wpisy (i ustawienia ogólne) dostają ustawienia źródła; z ogólnych – wszystkie klucze jako własne
            void Kopiuj(string zr)
            {
                var d = new Window { Title = L.T("Kopiuj na inne"), Owner = o, Width = 520, Height = 480, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI") };
                d.Resources.MergedDictionaries.Add(AbStyl.Res);
                var sp = new DockPanel { Margin = new Thickness(16) };
                var hd = T(L.T("Kopiuj ustawienia „") + (zr == null ? L.T("Ustawienia ogólne") : Nazwa(zr)) + L.T("” na:"), 15, Fg, true); hd.TextWrapping = TextWrapping.Wrap; hd.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(hd, Dock.Top); sp.Children.Add(hd);
                var bt = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right }; DockPanel.SetDock(bt, Dock.Bottom); sp.Children.Add(bt);
                var ls = new StackPanel(); var boxy = new List<(CheckBox c, string k)>();
                if (zr != null) { var c0 = new CheckBox { Content = L.T("⚙ Ustawienia ogólne (dla wszystkiego bez własnych)"), Foreground = Fg, Margin = new Thickness(0, 3, 0, 3) }; boxy.Add((c0, null)); ls.Children.Add(c0); }
                var cel = new List<string>(zapisane.Keys.Where(k => k != zr)); if (zrodlo != null && zrodlo != zr && !zapisane.ContainsKey(zrodlo)) cel.Insert(0, zrodlo);
                foreach (var k in cel) { var c = new CheckBox { Content = Ikona(k) + " " + Nazwa(k) + (k == zrodlo ? L.T(" (teraz gra)") : ""), Foreground = Fg, Margin = new Thickness(0, 3, 0, 3) }; boxy.Add((c, k)); ls.Children.Add(c); }
                if (boxy.Count == 0) ls.Children.Add(T(L.T("Nie ma innych zapisanych – włącz inny film, kanał albo program."), 12.5, Dim));
                sp.Children.Add(new Border { Background = Card2, CornerRadius = new CornerRadius(10), Padding = new Thickness(10), Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = ls } });
                bt.Children.Add(Mk(L.T("Anuluj"), d.Close));
                var ok = Mk(L.T("✓ Kopiuj"), () =>
                {
                    var src = zr == null ? KluczeZrodla.Where(k => Ogolne(k) != null).ToDictionary(k => k, k => Ogolne(k)) : new Dictionary<string, string>(zapisane[zr].U);
                    foreach (var (c, k) in boxy.Where(x => x.c.IsChecked == true))
                        if (k == null) foreach (var kv in src) PutOgolne(kv.Key, kv.Value);
                        else { var t = Wpis(k); foreach (var kv in src) t.U[kv.Key] = kv.Value; }
                    ZapiszZapisane(); d.Close(); Stosuj();
                });
                ok.Background = new SolidColorBrush(Color.FromRgb(0x2F, 0x8F, 0x5B)); bt.Children.Add(ok);
                d.Content = sp; d.ShowDialog();
            }
            void Calosc() { Lewa(); Prawa(); }
            szuk.TextChanged += (s, e) => { filtr = szuk.Text.Trim(); Lewa(); };
            sortC.SelectionChanged += (s, e) => { if (sortC.SelectedItem is ComboBoxItem it) { sort = (string)it.Tag; PutOgolne("zapisane-sort", sort); Lewa(); } };
            var zap = Mk(L.T("＋ Zapisz to, co teraz gra"), () => { if (zrodlo == null) { MessageBox.Show(o, L.T("Nic teraz nie gra – włącz film, kanał albo muzykę."), "Velivo Audio Balance"); return; } ZapiszTerazGra(); if (zrodlo != null) { wyb = zrodlo; ogolne = false; } Calosc(); }, L.T("Wszystkie obecne ustawienia dźwięku zapisane dla filmu, kanału albo programu, który teraz gra."));
            dol.Children.Add(zap);
            dol.Children.Add(Mk(L.T("⚙ Ustawienia ogólne"), () => { ogolne = true; Calosc(); }, L.T("Ustawienia dla wszystkiego, co nie ma własnych.")));
            dol.Children.Add(Mk(L.T("⏯ Odtwarzaj / pauza"), () => OdtwarzajPauza(), L.T("Jednym przyciskiem: zatrzymuje albo wznawia to, co gra – Odtwarzacz Velivo, a inne programy (muzyka, przeglądarka) klawiszem multimediów Windows.")));
            zapOdswiez = () => { if (wyb == null && zrodlo != null && zapisane.ContainsKey(zrodlo)) { wyb = zrodlo; ogolne = false; } Calosc(); };
            Calosc();
            o.Content = g; Pamietaj(o, "zapisane", true); o.Show();
        }
    }
}
