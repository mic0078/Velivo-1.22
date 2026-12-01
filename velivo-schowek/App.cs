using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace VelivoSchowek
{
    // 📋 Velivo Schowek (wersja próbna; makiety: makieta-schowek*.html): wspólne foldery moich komputerów, historia i wspólny schowek, ikona przy zegarze z animacją
    // w trakcie pracy, dymki, okno z animacją postępu. Tylko sieć domowa (poza domem przez serwer - jeszcze nie).
    static class Program
    {
        internal static readonly string ExePath = System.Reflection.Assembly.GetEntryAssembly().Location;
        [STAThread]
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (o, e) => Log.Pisz("BŁĄD: " + e.ExceptionObject);
            if (args.Length > 0 && args[0] == "--zapora") { Zapora(); return; }
            using (var one = new Mutex(true, @"Local\VelivoSchowek", out bool first))
            {
                if (args.Length >= 2 && args[0] == "--kopiuj")
                {   // 📋 Eksplorator: kopiuj na moje urządzenia - do kolejki działającego programu (nie działa - start w zasobniku)
                    try { Kopiuj.DoKolejki(args[1]); } catch (Exception) { return; }
                    if (!first) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\VelivoSchowek.Kopiuj")) ev.Set(); } catch (Exception) { } return; }
                    args = new[] { "--zasobnik" };
                }
                if (args.Length >= 2 && args[0] == "--wersje")
                {   // 🕘 Eksplorator: poprzednie wersje i usunięte tego pliku - Kosz Velivo z zaznaczoną najnowszą wersją (szukane po nazwie pliku)
                    try
                    {
                        var n = Path.GetFileName(args[1]); var w = Directory.Exists(Foldery.KoszDir) ? Directory.GetFiles(Foldery.KoszDir, n, SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTime).ToList() : new List<string>();
                        if (w.Count == 0) MessageBox.Show("W Koszu Velivo nie ma poprzednich wersji pliku „" + n + "” (trzymane 30 dni, tylko z wspólnych folderów).", "Velivo Schowek");
                        else Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + w[0] + "\"") { UseShellExecute = true });
                    }
                    catch (Exception) { }
                    return;
                }
                if (args.Length >= 2 && args[0] == "--wyslij")
                {   // 🖱 Eksplorator: „wyślij do wspólnego folderu” - kopiuje sam (działający program zobaczy nowy plik)
                    var app0 = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app0.Startup += (s, e) => Okno.Wyslij(args[1]); app0.Run(); return;
                }
                if (!first) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\VelivoSchowek.Pokaz")) ev.Set(); } catch (Exception) { } return; }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var o = new Okno(args.Contains("--zasobnik")); app.Startup += (s, e) => o.Start(); app.Run();
            }
        }
        // 🛡 zapora Windows: ten program przyjmuje połączenia od moich komputerów (jedno „Tak” przy instalacji)
        static void Zapora()
        {
            try
            {
                var pol = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")); var rules = pol.GetType().InvokeMember("Rules", System.Reflection.BindingFlags.GetProperty, null, pol, null);
                try { rules.GetType().InvokeMember("Remove", System.Reflection.BindingFlags.InvokeMethod, null, rules, new object[] { "Velivo Schowek" }); } catch (Exception) { }
                var r = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
                void S(string n, object v) => r.GetType().InvokeMember(n, System.Reflection.BindingFlags.SetProperty, null, r, new[] { v });
                S("Name", "Velivo Schowek"); S("ApplicationName", ExePath); S("Action", 1); S("Direction", 1); S("Enabled", true); S("Profiles", 0x7FFFFFFF); S("Grouping", "Velivo");
                rules.GetType().InvokeMember("Add", System.Reflection.BindingFlags.InvokeMethod, null, rules, new[] { r });
            }
            catch (Exception ex) { Log.Pisz("zapora: " + ex.Message); }
        }
        internal static bool Autostart { get => Velivo.StartZWindows.Wlaczony("VelivoSchowek"); set => Velivo.StartZWindows.Ustaw("VelivoSchowek", value ? "\"" + ExePath + "\" --zasobnik" : null); }
    }

    // ciemne menu zasobnika (jak w makiecie i menu Windows 11 w trybie ciemnym)
    sealed class Ciemne : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public Ciemne() : base(new Kolory()) { RoundedEdges = false; }
        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? System.Drawing.Color.FromArgb(232, 235, 240) : System.Drawing.Color.FromArgb(154, 163, 178); base.OnRenderItemText(e); }
        // tło pozycji rysowane samemu: tabela kolorów bywa pomijana i Windows rysował jasnoniebieskie podświetlenie z białym tekstem (nieczytelne po najechaniu)
        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            var r = new System.Drawing.Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            using (var b = new System.Drawing.SolidBrush(e.Item.Selected && e.Item.Enabled ? System.Drawing.Color.FromArgb(76, 56, 140) : System.Drawing.Color.FromArgb(43, 43, 43))) e.Graphics.FillRectangle(b, r);
        }
        protected override void OnRenderSeparator(System.Windows.Forms.ToolStripSeparatorRenderEventArgs e) { using (var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(70, 70, 76))) e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2); }
        protected override void OnRenderItemCheck(System.Windows.Forms.ToolStripItemImageRenderEventArgs e)
        {   // ✓ przy włączonych pozycjach (jasny na ciemnym)
            using (var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(134, 239, 172), 2)) { var r = e.ImageRectangle; e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; e.Graphics.DrawLines(p, new[] { new System.Drawing.Point(r.Left + 3, r.Top + r.Height / 2), new System.Drawing.Point(r.Left + r.Width / 2 - 1, r.Bottom - 4), new System.Drawing.Point(r.Right - 3, r.Top + 3) }); }
        }
        protected override void OnRenderImageMargin(System.Windows.Forms.ToolStripRenderEventArgs e) { using (var b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(43, 43, 43))) e.Graphics.FillRectangle(b, e.AffectedBounds); }
        sealed class Kolory : System.Windows.Forms.ProfessionalColorTable
        {
            static readonly System.Drawing.Color T = System.Drawing.Color.FromArgb(43, 43, 43), H = System.Drawing.Color.FromArgb(62, 62, 66), L = System.Drawing.Color.FromArgb(58, 58, 58);
            public override System.Drawing.Color ToolStripDropDownBackground => T; public override System.Drawing.Color MenuBorder => L; public override System.Drawing.Color MenuItemBorder => H;
            public override System.Drawing.Color MenuItemSelected => H; public override System.Drawing.Color MenuItemSelectedGradientBegin => H; public override System.Drawing.Color MenuItemSelectedGradientEnd => H;
            public override System.Drawing.Color SeparatorDark => L; public override System.Drawing.Color SeparatorLight => L;
            public override System.Drawing.Color ImageMarginGradientBegin => T; public override System.Drawing.Color ImageMarginGradientMiddle => T; public override System.Drawing.Color ImageMarginGradientEnd => T;
        }
    }

    sealed class Okno
    {
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
        static readonly Brush Bg = Velivo.VelivoTlo.Tlo(), Card = Velivo.VelivoTlo.Karta, Field = Velivo.VelivoTlo.Pole, Line = Velivo.VelivoTlo.Linia, Fg = Velivo.VelivoTlo.Tekst, Dim = Velivo.VelivoTlo.Szary,
            Accent = B(0x6A, 0x3B, 0xE0), Hover = Velivo.VelivoTlo.Najechane, Ok = B(0x86, 0xEF, 0xAC), Bad = B(0xFC, 0xA5, 0xA5), Blue = B(0x9C, 0xC3, 0xFF), Warn = B(0xFC, 0xD3, 0x4D);
        readonly bool ukryty; Window win; System.Windows.Forms.NotifyIcon tray; Nasluch nas;
        System.Drawing.Icon[] klatki; System.Drawing.Icon ikBaza, ikOk, ikPauza, ikBlad; int klatka; DateTime gotoweDo; bool bylaPraca;
        public Okno(bool zasobnik) { ukryty = zasobnik; }

        public void Start()
        {
            Siec.MojeId = Ustawienia.Id;
            if (Ustawienia.Get_("autostart-ustawiony") == null) { Program.Autostart = true; Ustawienia.Put("autostart-ustawiony", "1"); }
            Foldery.Wczytaj(); Schowek.Wczytaj(); Siec.WczytajKlucz();
            Zbuduj(); Ikony();
            tray = new System.Windows.Forms.NotifyIcon { Icon = ikBaza, Visible = true, Text = "Velivo Schowek" };
            tray.MouseClick += (a, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); };
            tray.ContextMenuStrip = Menu();
            Velivo.CentrumZasobnik.Podlacz(tray, false);
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoSchowek.Pokaz");
            new Thread(() => { while (ev.WaitOne()) win.Dispatcher.BeginInvoke(new Action(Pokaz)); }) { IsBackground = true }.Start();
            var evk = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoSchowek.Kopiuj");
            new Thread(() => { while (evk.WaitOne()) Kopiuj.Wykonaj(); }) { IsBackground = true }.Start();
            Foldery.Dymek = (t, d) => win.Dispatcher.BeginInvoke(new Action(() => { if (Ustawienia.Dymki) Dymek(t, d); }));
            Schowek.Dymek = (t, d) => Dymek(t, d); Schowek.Zmiana = () => win.Dispatcher.BeginInvoke(new Action(ListaSchowka));
            Parowanie.Pytaj = (n, kod, odp) => win.Dispatcher.BeginInvoke(new Action(() => PytajKod(n, kod, odp)));
            Parowanie.Wynik = (t, ok) => win.Dispatcher.BeginInvoke(new Action(() => { Dymek(ok ? "🔗 Parowanie" : "🔗 Parowanie – nie udało się", t); MessageBox.Show(win.IsVisible ? win : null, t, "Velivo Schowek"); }));
            Parowanie.Prosba = (n, skad, odp) => win.Dispatcher.BeginInvoke(new Action(() =>
            {   // 📱 prośba o dołączenie - na wierzchu (pytanie do właściciela nie może zginąć pod innymi oknami)
                Pokaz(); var w0 = new Window { Topmost = true, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Width = 0, Height = 0, AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent }; w0.Show();
                var r = MessageBox.Show(w0, "📱 " + n + " prosi o dołączenie do Twoich urządzeń Velivo – " + skad + ".\n\nTak – urządzenie będzie zaufane: pliki, schowek i synchronizacja zadziałają same, w domu i przez internet.\nNie – nic nie zostanie wysłane.\n\nZatwierdzić?", "Velivo – prośba o dołączenie", MessageBoxButton.YesNo, MessageBoxImage.Question);
                w0.Close(); odp(r == MessageBoxResult.Yes);
            }));
            Siec.PoZmianie = (u, f) => Foldery.Popchnij();
            Siec.Start(Foldery.Ogloszenie, c => Foldery.Obsluz(c, Schowek.Przyszlo));
            Foldery.Start(); Internet.Start(); Obserwuj(); Kopiuj.Wykonaj();   // kolejka z Eksploratora (program był zamknięty)
            nas = new Nasluch(() => Schowek.Nowy(), SzybkiWybor);
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) }; t.Tick += (a, e) => Tick(); t.Start();
            if (!ukryty) Pokaz();
        }
        void Pokaz() { win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); Odswiez(); }
        void Koniec() { try { tray.Visible = false; tray.Dispose(); } catch (Exception) { } Application.Current.Shutdown(); }

        // 👀 zmiany w folderach na bieżąco (Eksplorator, programy) - synchronizacja po chwili
        readonly List<FileSystemWatcher> obs = new List<FileSystemWatcher>();
        void Obserwuj()
        {
            foreach (var w in obs) w.Dispose(); obs.Clear();
            List<Folder> l; lock (Foldery.Zamek) l = Foldery.Lista.ToList();
            foreach (var f in l.Where(x => Directory.Exists(x.Sciezka)))
                try { var w = new FileSystemWatcher(f.Sciezka) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size }; FileSystemEventHandler h = (a, e) => { if (!e.FullPath.Contains(".velivo-tmp")) Foldery.Popchnij(); }; w.Created += h; w.Changed += h; w.Deleted += h; w.Renamed += (a, e) => Foldery.Popchnij(); w.EnableRaisingEvents = true; obs.Add(w); }
                catch (Exception ex) { Log.Pisz("obserwacja " + f.Sciezka + ": " + ex.Message); }
        }

        // ---------- ikona przy zegarze: spoczynek / praca (kręcący się pierścień) / gotowe (zielona kropka 5 s) / wstrzymane / problem ----------
        void Ikony()
        {
            System.Drawing.Bitmap Baza() { using (var i = new System.Drawing.Icon(System.Drawing.Icon.ExtractAssociatedIcon(Program.ExePath), 32, 32)) return i.ToBitmap(); }
            System.Drawing.Icon Ic(Action<System.Drawing.Graphics> d) { var b = new System.Drawing.Bitmap(32, 32); using (var g = System.Drawing.Graphics.FromImage(b)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using (var bz = Baza()) g.DrawImage(bz, 0, 0, 32, 32); d(g); } return System.Drawing.Icon.FromHandle(b.GetHicon()); }
            void Kropka(System.Drawing.Graphics g, System.Drawing.Color c) { using (var br = new System.Drawing.SolidBrush(c)) g.FillEllipse(br, 19, 19, 12, 12); using (var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(11, 13, 18), 2)) g.DrawEllipse(p, 19, 19, 12, 12); }
            ikBaza = Ic(g => { }); ikOk = Ic(g => Kropka(g, System.Drawing.Color.FromArgb(34, 197, 94))); ikPauza = Ic(g => Kropka(g, System.Drawing.Color.FromArgb(154, 163, 178)));
            ikBlad = Ic(g => { Kropka(g, System.Drawing.Color.FromArgb(239, 68, 68)); using (var f = new System.Drawing.Font("Segoe UI", 8, System.Drawing.FontStyle.Bold)) g.DrawString("!", f, System.Drawing.Brushes.White, 22, 18); });
            klatki = Enumerable.Range(0, 8).Select(i => Ic(g => { using (var p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(103, 232, 249), 3.5f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round }) g.DrawArc(p, 2, 2, 28, 28, i * 45, 110); })).ToArray();
        }
        System.Drawing.Icon ostIk;
        void Tick()
        {
            bool praca = Foldery.Pracuje || !Foldery.Trwa.IsEmpty;
            if (bylaPraca && !praca) gotoweDo = DateTime.Now.AddSeconds(5); bylaPraca = praca;
            var ic = Foldery.Wstrzymane ? ikPauza : !Foldery.Problemy.IsEmpty || !Siec.MaKlucz ? ikBlad : praca ? klatki[klatka++ % 8] : DateTime.Now < gotoweDo ? ikOk : ikBaza;
            if (ic != ostIk) { tray.Icon = ic; ostIk = ic; }
            if (tik % 4 == 0) Postep();   // co 0,5 s
            if (++tik % 8 == 0) { tray.Text = Stan().Item1.Length > 60 ? Stan().Item1.Substring(0, 60) : Stan().Item1; if (win.IsVisible) Odswiez();
                foreach (var u in Siec.Stare) if (stare.Add(u.Id)) Dymek("⚠ " + u.Nazwa + " ma starszą wersję Velivo Schowek", "Zainstaluj nową wersję na " + u.Nazwa + " – do tego czasu foldery i schowek z nim nie działają (nowe szyfrowanie: klucz jednorazowy na każde połączenie).");
                foreach (var z in Foldery.Zaproszenia()) if (zgloszone.Add(z.Id)) Dymek("📨 " + z.Od.Nazwa + (JestLustrem(z.Od, z.Id) ? " udostępnia lustro „" : " udostępnia folder „") + z.Nazwa + "”", "Kliknij, aby wybrać, gdzie ma być na tym komputerze.");   // raz na folder, także przy schowanym oknie
            }   // co 1 s
        }
        int tik; readonly HashSet<string> stare = new HashSet<string>();
        // 📤 dymek postępu przy zegarze: widać na pulpicie, że Schowek wysyła / pobiera pliki (nazwa, komputer, %, prędkość); po końcu znika, potem zwykły dymek „✅”
        Window pW; TextBlock pT1, pT2, pIk; Border pPas, pTlo; DateTime pOd; long pOst; DateTime pOstT; double pMbs;
        void Postep()
        {
            var tr = Foldery.Trwa.Values.Where(x => x.Rozmiar > 0).ToList();
            if (tr.Count == 0 || !Ustawienia.Dymki) { pOd = default; if (pW != null) { pW.Close(); pW = null; } return; }
            if (pOd == default) pOd = DateTime.Now;
            if (pW == null && (DateTime.Now - pOd).TotalSeconds < 1) return;   // drobny plik (ułamek sekundy) - bez migania, wystarczy dymek „✅”
            long r = tr.Sum(x => x.Rozmiar), z = Math.Min(r, tr.Sum(x => x.Zrobione)); bool wys = tr.Any(x => x.Wysylam), pob = tr.Any(x => !x.Wysylam);
            var teraz = DateTime.Now; if (pOstT != default && (teraz - pOstT).TotalSeconds > 0.3) { var v = (z - pOst) / (teraz - pOstT).TotalSeconds / 1048576; if (v >= 0) pMbs = pMbs == 0 ? v : pMbs * 0.7 + v * 0.3; } pOst = z; pOstT = teraz;
            if (pW == null)
            {
                pIk = new TextBlock { FontSize = 24, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(pIk, Dock.Left);
                pT1 = Txt("", 13.5, Fg, true); pT2 = Txt("", 12, Dim); pPas = new Border { Height = 5, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Background = new LinearGradientBrush(Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0x22, 0xB8, 0xD8), 0) };
                var tlo = pTlo = new Border { Height = 5, CornerRadius = new CornerRadius(3), Background = Line, Margin = new Thickness(0, 6, 0, 4), Child = pPas };
                var dp = new DockPanel(); dp.Children.Add(pIk); dp.Children.Add(new StackPanel { Children = { pT1, tlo, pT2 } });
                pW = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, Width = 360, SizeToContent = SizeToContent.Height, ShowActivated = false,
                    Content = new Border { Background = Bg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(13, 10, 13, 10), Child = dp, Cursor = Cursors.Hand, ToolTip = "Kliknij – otwórz Velivo Schowek" } };
                pW.MouseLeftButtonUp += (a, e) => Pokaz();
                pW.SizeChanged += (a, e) => { var wa = SystemParameters.WorkArea; pW.Left = wa.Right - pW.ActualWidth - 12; pW.Top = wa.Bottom - pW.ActualHeight - 12; };
                pW.Show();
            }
            var t0 = tr.OrderBy(x => x.Start).First(); var co = Path.GetFileName((t0.P ?? "").TrimEnd('/', '\\'));
            pIk.Text = wys && pob ? "⇅" : wys ? "📤" : "📥";
            pT1.Text = (wys && pob ? "Wysyłam i pobieram pliki" : wys ? "Wysyłam pliki" : "Pobieram pliki") + " – " + (r > 0 ? z * 100 / r : 0) + " %";
            pT2.Text = co + (t0.Wysylam ? " → " : " ← ") + t0.Kto + (tr.Count > 1 ? " i " + (tr.Count - 1) + " więcej" : "") + " · " + Foldery.Wielkosc(z) + " z " + Foldery.Wielkosc(r) + (pMbs > 0.05 ? " · " + pMbs.ToString("0.0") + " MB/s" : "");
            pPas.Width = pTlo.ActualWidth * (r > 0 ? (double)z / r : 0);
        }
        // stan słowami (tytuł, opis, kolor)
        (string, string, Brush) Stan()
        {
            if (!Siec.MaKlucz) return ("Velivo Schowek · komputery niesparowane", "Sparuj ten komputer z pozostałymi (przycisk poniżej) – bez tego nic nie przechodzi.", Bad);
            if (Foldery.Wstrzymane) return ("Velivo Schowek · wstrzymane", "Synchronizacja wstrzymana – kliknij „Wznów”.", Dim);
            var st = Siec.Stare.Select(u => u.Nazwa).ToList();
            if (st.Count > 0) return ("Velivo Schowek · zaktualizuj: " + string.Join(", ", st), "Na " + string.Join(", ", st) + " jest starsza wersja Velivo Schowek – zainstaluj nową, wtedy foldery i schowek znowu przejdą (nowe szyfrowanie).", Warn);
            var tr = Foldery.Trwa.Values.ToList();
            if (tr.Count > 0) { long r = tr.Sum(x => x.Rozmiar), z = tr.Sum(x => x.Zrobione); return ("Synchronizuję – " + tr.Count + (tr.Count == 1 ? " plik" : " pliki") + ", " + Foldery.Wielkosc(r), (r > 0 ? (z * 100 / r) + " %" : "") + " · " + string.Join(", ", tr.Select(x => (x.Wysylam ? "do " : "z ") + x.Kto).Distinct()), Blue); }
            if (!Foldery.Problemy.IsEmpty) return ("Velivo Schowek · wymaga uwagi", Foldery.Problemy.Values.First(), Bad);
            int n = Siec.WSieci.Count(); return ("Velivo Schowek · zsynchronizowane", n == 0 ? "Inne moje komputery: żaden nie jest teraz w sieci." : "Moje komputery w sieci: " + string.Join(", ", Siec.WSieci.Select(u => u.Nazwa)), Ok);
        }

        System.Windows.Forms.ContextMenuStrip Menu()
        {
            var m = new System.Windows.Forms.ContextMenuStrip { Renderer = new Ciemne(), BackColor = System.Drawing.Color.FromArgb(43, 43, 43), ForeColor = System.Drawing.Color.FromArgb(232, 235, 240), ShowImageMargin = false, ShowCheckMargin = true, Font = new System.Drawing.Font("Segoe UI", 9.5f) };   // ✓ widać, co włączone
            var st = new System.Windows.Forms.ToolStripMenuItem("Velivo Schowek") { Enabled = false }; m.Items.Add(st); m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            m.Items.Add("📋 Historia schowka…", null, (a, e) => { Pokaz(); zakladki.SelectedIndex = 1; });
            m.Items.Add("📁 Otwórz wspólny folder", null, (a, e) => { Folder f; lock (Foldery.Zamek) f = Foldery.Lista.FirstOrDefault(); if (f != null) Uruchom(f.Sciezka); else Pokaz(); });
            m.Items.Add("🪟 Otwórz okno", null, (a, e) => Pokaz()); m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var ws = new System.Windows.Forms.ToolStripMenuItem("Wspólny schowek z moimi urządzeniami"); ws.Click += (a, e) => Ustawienia.Wspolny = !Ustawienia.Wspolny; m.Items.Add(ws);
            var pa = new System.Windows.Forms.ToolStripMenuItem("⏸ Wstrzymaj synchronizację"); pa.Click += (a, e) => { Foldery.Wstrzymane = !Foldery.Wstrzymane; if (!Foldery.Wstrzymane) Foldery.Popchnij(); }; m.Items.Add(pa);
            m.Items.Add("🗑 Kosz (usunięte i poprzednie wersje – 30 dni)", null, (a, e) => { Directory.CreateDirectory(Foldery.KoszDir); Uruchom(Foldery.KoszDir); });
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var au = new System.Windows.Forms.ToolStripMenuItem("Uruchamiaj z Windows"); au.Click += (a, e) => Program.Autostart = !Program.Autostart; m.Items.Add(au);
            m.Items.Add("✕ Zamknij Velivo Schowek", null, (a, e) => Koniec());
            m.Opening += (a, e) => { st.Text = Stan().Item1 + " · " + (Siec.WSieci.Count() + 1) + " komputery"; ws.Checked = Ustawienia.Wspolny; pa.Text = Foldery.Wstrzymane ? "▶ Wznów synchronizację" : "⏸ Wstrzymaj synchronizację"; au.Checked = Program.Autostart; };
            return m;
        }
        static void Uruchom(string f) { try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception) { } }

        // 💬 dymek przy zegarze w stylu Velivo (6 s; kliknięcie otwiera okno)
        void Dymek(string t1, string t2)
        {
            string ik = null; var sp0 = t1.IndexOf(' '); if (sp0 > 0 && sp0 <= 3 && !char.IsLetterOrDigit(t1[0])) { ik = t1.Substring(0, sp0); t1 = t1.Substring(sp0 + 1); }   // emoji z początku - duża ikona po lewej (makieta)
            var tx = new StackPanel(); tx.Children.Add(Txt(t1, 13.5, Fg, true)); tx.Children.Add(Txt(t2, 12, Dim));
            var sp = new DockPanel(); if (ik != null) { var it = new TextBlock { Text = ik, FontSize = 24, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(it, Dock.Left); sp.Children.Add(it); } sp.Children.Add(tx);
            var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, Width = 360, SizeToContent = SizeToContent.Height, ShowActivated = false,
                Content = new Border { Background = Bg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(13, 10, 13, 10), Child = sp, Cursor = Cursors.Hand }, Opacity = 0 };
            w.MouseLeftButtonUp += (a, e) => { w.Close(); Pokaz(); };
            w.Loaded += (a, e) => { var wa = SystemParameters.WorkArea; w.Left = wa.Right - w.ActualWidth - 12; w.Top = wa.Bottom - w.ActualHeight - 12 - (pW != null && pW.IsVisible ? pW.ActualHeight + 8 : 0); w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200))); };
            w.Show();
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; tm.Tick += (a, e) => { tm.Stop(); try { w.Close(); } catch (Exception) { } }; tm.Start();
        }

        // ---------- okno ----------
        static TextBlock Txt(string t, double size = 13, Brush c = null, bool bold = false) => new TextBlock { Text = t, FontSize = size, Foreground = c ?? Fg, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        static ControlTemplate Szablon()
        {
            var t = new ControlTemplate(typeof(Button)); var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); bd.AppendChild(cp); t.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hov.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "bd")); t.Triggers.Add(hov);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4)); t.Triggers.Add(off); return t;
        }
        static Button Btn(string t, Action a, Brush bg = null, string tip = null) { var b = new Button { Content = t, Padding = new Thickness(13, 7, 13, 7), Margin = new Thickness(0, 0, 6, 6), Foreground = Fg, Background = bg ?? Hover, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Template = Szablon(), ToolTip = tip }; if (a != null) b.Click += (s, e) => a(); return b; }
        // pole tekstowe bez systemowego podświetlenia po najechaniu (biała / niebieska ramka Windows) - ramka Velivo, przy pisaniu kolor akcentu
        static ControlTemplate Pole()
        {
            var t = new ControlTemplate(typeof(TextBox)); var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var sv = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost"); sv.SetBinding(Control.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }); bd.AppendChild(sv); t.VisualTree = bd;
            var f = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "bd")); t.Triggers.Add(f);
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BorderBrushProperty, Velivo.VelivoTlo.Zaznaczone, "bd")); t.Triggers.Add(h); return t;
        }
        static ControlTemplate Przelacznik()
        {
            var t = new ControlTemplate(typeof(CheckBox)); var dp = new FrameworkElementFactory(typeof(DockPanel)); dp.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
            var tor = new FrameworkElementFactory(typeof(Border), "tor"); tor.SetValue(FrameworkElement.WidthProperty, 38.0); tor.SetValue(FrameworkElement.HeightProperty, 20.0); tor.SetValue(Border.CornerRadiusProperty, new CornerRadius(10)); tor.SetValue(Border.BackgroundProperty, B(0x3A, 0x42, 0x52)); tor.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top); tor.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 12, 0)); tor.SetValue(DockPanel.DockProperty, Dock.Left);
            var kn = new FrameworkElementFactory(typeof(Border), "kn"); kn.SetValue(FrameworkElement.WidthProperty, 14.0); kn.SetValue(FrameworkElement.HeightProperty, 14.0); kn.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); kn.SetValue(Border.BackgroundProperty, Brushes.White); kn.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left); kn.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 0, 3, 0));
            tor.AppendChild(kn); dp.AppendChild(tor); dp.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); t.VisualTree = dp;
            var on = new Trigger { Property = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, Value = true }; on.Setters.Add(new Setter(Border.BackgroundProperty, B(0x2F, 0x7D, 0xE1), "tor")); on.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "kn")); t.Triggers.Add(on);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55)); t.Triggers.Add(off);
            return t;
        }
        // menu w oknie w kolorach Velivo - podświetlenie fioletowe z jasnym tekstem (nigdy domyślne jasnoniebieskie Windows)
        static ContextMenu Menu_()
        {
            var t = new ControlTemplate(typeof(ContextMenu)); var bd = new FrameworkElementFactory(typeof(Border)); bd.SetValue(Border.BackgroundProperty, B(0x2B, 0x2B, 0x2B)); bd.SetValue(Border.BorderBrushProperty, B(0x3A, 0x3A, 0x3A)); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1)); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); bd.SetValue(Border.PaddingProperty, new Thickness(4));
            bd.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter))); t.VisualTree = bd;
            return new ContextMenu { Template = t, HasDropShadow = true };
        }
        static Style PozycjaMenu()
        {
            var st = new Style(typeof(MenuItem)); var t = new ControlTemplate(typeof(MenuItem));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); bd.SetValue(Border.PaddingProperty, new Thickness(12, 6, 16, 6)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.ContentSourceProperty, "Header"); bd.AppendChild(cp); t.VisualTree = bd;
            var hv = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true }; hv.Setters.Add(new Setter(Border.BackgroundProperty, B(0x4C, 0x38, 0x8C), "bd")); t.Triggers.Add(hv);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5)); t.Triggers.Add(off);
            st.Setters.Add(new Setter(Control.TemplateProperty, t)); st.Setters.Add(new Setter(Control.ForegroundProperty, Fg)); st.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            return st;
        }
        static Style StylZakladki()
        {
            var st = new Style(typeof(TabItem)); var t = new ControlTemplate(typeof(TabItem));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); bd.SetValue(Border.PaddingProperty, new Thickness(14, 6, 14, 6)); bd.SetValue(Border.MarginProperty, new Thickness(0, 0, 6, 0)); bd.SetValue(Border.BackgroundProperty, Hover);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.ContentSourceProperty, "Header"); bd.AppendChild(cp); t.VisualTree = bd;
            var sel = new Trigger { Property = TabItem.IsSelectedProperty, Value = true }; sel.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "bd")); t.Triggers.Add(sel);
            st.Setters.Add(new Setter(Control.TemplateProperty, t)); st.Setters.Add(new Setter(Control.ForegroundProperty, Fg)); st.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            return st;
        }
        static Border Kafel() => new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 8, 0) };

        TabControl zakladki; Border hero; TextBlock hT, hD; Border pasek, pasekTlo; FrameworkElement kolko; StackPanel urz, foldery, transfery, zapr, schLista; TextBox szukaj; WrapPanel parBox; string filtr = "all";
        void Zbuduj()
        {
            var wa = SystemParameters.WorkArea;
            win = new Window { Title = "Velivo Schowek", Width = Math.Min(900, wa.Width - 40), Height = Math.Min(760, wa.Height - 40), MinWidth = 600, MinHeight = 420, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), FontSize = 13 };
            try { using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(Program.ExePath)) win.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); } catch (Exception) { }
            win.Closing += (a, e) => { e.Cancel = true; win.Hide(); };
            var root = new DockPanel { Margin = new Thickness(16) };
            var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            top.Children.Add(Txt("📋 Velivo Schowek – moje komputery razem", 18, null, true));
            top.Children.Add(Txt("Wspólne foldery (te same pliki na każdym moim komputerze) i wspólny schowek (Ctrl+C tu – Ctrl+V tam). Tylko moje sparowane komputery, wszystko szyfrowane. W domu i poza domem (przez internet).", 12, Dim));
            // hero: stan z animacją (kręcący się pierścień, płynący pasek)
            hT = Txt("", 15.5, Fg, true); hD = Txt("", 12, Dim);
            var ring = new System.Windows.Shapes.Ellipse { Width = 34, Height = 34, StrokeThickness = 4, Stroke = new LinearGradientBrush(Color.FromRgb(0x7B, 0x3F, 0xE4), Color.FromRgb(0x22, 0xB8, 0xD8), 45), StrokeDashArray = new DoubleCollection { 6, 3 }, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform() };
            ((RotateTransform)ring.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever });
            kolko = ring; ring.Margin = new Thickness(0, 0, 12, 0);
            pasek = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = new LinearGradientBrush(Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0x06, 0xB6, 0xD4), 0), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            var blysk = new Border { Width = 60, Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent, 0), new GradientStop(Color.FromArgb(0x66, 255, 255, 255), 0.5), new GradientStop(Colors.Transparent, 1) }, 0), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TranslateTransform() };
            ((TranslateTransform)blysk.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-60, 600, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever });
            pasek.Child = new Grid { ClipToBounds = true, Children = { blysk } };
            pasekTlo = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Field, Margin = new Thickness(0, 8, 0, 0), Child = pasek };
            var hs = new StackPanel(); hs.Children.Add(hT); hs.Children.Add(hD); hs.Children.Add(pasekTlo);
            var hd = new DockPanel(); DockPanel.SetDock(ring, Dock.Left); hd.Children.Add(ring); hd.Children.Add(hs);
            hero = new Border { Background = Card, CornerRadius = new CornerRadius(9), Padding = new Thickness(12), Margin = new Thickness(0, 10, 0, 8), Child = hd }; top.Children.Add(hero);
            urz = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) }; top.Children.Add(new ScrollViewer { Content = urz, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });
            parBox = new WrapPanel(); top.Children.Add(parBox);
            // 📊 kafelki jak w makiecie: stan, pliki i miejsce, w drodze (prędkość, czas do końca)
            var kg = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -8, 8) }; kStan = Kafel(); kPliki = Kafel(); kDroga = Kafel(); kg.Children.Add(kStan); kg.Children.Add(kPliki); kg.Children.Add(kDroga); top.Children.Add(kg); top.Children.Add(KartaInternet());
            // 📤 strefa „przeciągnij – upuść – skopiowane” (makieta-schowek-przeciagnij.html): przerywana ramka, w trakcie przeciągania turkusowa „Puść – skopiuję na …”,
            //    pod nią postęp dla każdego komputera i „✓ skopiowano”; upuszczenie działa w całym oknie, kliknięcie = wybór plików
            strefaIk = new TextBlock { FontSize = 28, HorizontalAlignment = HorizontalAlignment.Center }; strefaT1 = Txt("", 14.5, Fg, true); strefaT1.TextAlignment = TextAlignment.Center; strefaT2 = Txt("", 12, Dim); strefaT2.TextAlignment = TextAlignment.Center;
            ramka = new System.Windows.Shapes.Rectangle { RadiusX = 12, RadiusY = 12, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 }, Stroke = B(0x3A, 0x42, 0x52), Fill = Field };
            var sg = new Grid { Cursor = Cursors.Hand, ToolTip = "Kliknij – wybierz pliki" }; sg.Children.Add(ramka); sg.Children.Add(new StackPanel { Margin = new Thickness(12, 12, 12, 12), Children = { strefaIk, strefaT1, strefaT2 } });
            sg.MouseLeftButtonUp += (a, e) => { var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Pliki do wspólnego folderu" }; if (d.ShowDialog(win) == true) Wyslij(d.FileNames); };
            top.Children.Add(sg); kopie = new StackPanel { Margin = new Thickness(0, 4, 0, 8) }; top.Children.Add(kopie);
            Strefa(null);
            win.AllowDrop = true;
            win.DragEnter += (a, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] pl) Strefa(pl); };
            win.DragLeave += (a, e) => Strefa(null);
            win.Drop += (a, e) => { Strefa(null); if (e.Data.GetData(DataFormats.FileDrop) is string[] pl) Wyslij(pl); };
            // 📨 zaproszenia nad zakładkami - widoczne na każdej zakładce
            zapr = new StackPanel(); top.Children.Add(zapr);
            zakladki = new TabControl { Background = Bg, BorderThickness = new Thickness(0), Margin = new Thickness(0, 6, 0, 0), ItemContainerStyle = StylZakladki() };
            zakladki.Items.Add(new TabItem { Header = "📁 Wspólne foldery", Content = ZakFoldery() });
            zakladki.Items.Add(new TabItem { Header = "📋 Schowek", Content = ZakSchowek() });
            zakladki.Items.Add(new TabItem { Header = "⚙ Ustawienia", Content = ZakUstawienia() });
            root.Children.Add(zakladki);
            win.Content = root;
        }

        UIElement ZakFoldery()
        {
            var d = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var btn = new WrapPanel(); DockPanel.SetDock(btn, Dock.Bottom); d.Children.Add(btn);
            btn.Children.Add(Btn("➕ Dodaj wspólny folder…", DodajFolder, Accent, "Wybierz folder (może mieć już pliki) – pojawi się na moich pozostałych komputerach"));
            btn.Children.Add(Btn("📂 Zmień miejsce na tym komputerze", () => { var f = Wybrany(); if (f != null) ZmienMiejsce(f); }, null, "Zaznaczony folder w inne miejsce na tym komputerze (zawartość łączona – nic nie jest usuwane)"));
            btn.Children.Add(Btn("✕ Przestań udostępniać (pliki zostają)", () => { var f = Wybrany(); if (f != null) Przestan(f); }, null, "Zaznaczony folder przestaje się synchronizować na tym komputerze – pliki zostają na dysku"));
            btn.Children.Add(Btn("📁 Otwórz", () => { var f = Wybrany(); if (f != null) Uruchom(f.Sciezka); }, null, "Otwórz zaznaczony folder w Eksploratorze (albo dwuklik na wierszu)"));
            btn.Children.Add(Btn("🗑 Kosz (30 dni)", () => { Directory.CreateDirectory(Foldery.KoszDir); Uruchom(Foldery.KoszDir); }, null, "Usunięte i poprzednie wersje plików – przywrócisz, przenosząc z powrotem"));
            btn.Children.Add(Btn("⏸ Wstrzymaj / ▶ Wznów", () => { Foldery.Wstrzymane = !Foldery.Wstrzymane; if (!Foldery.Wstrzymane) Foldery.Popchnij(); Odswiez(); }));
            btn.Children.Add(Btn("🔄 Sprawdź teraz", () => { Foldery.Popchnij(); Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie(), true); }));
            var sp = new StackPanel();
            var hd = new DockPanel { Margin = new Thickness(10, 0, 10, 4) }; var hr = Txt("na tym komputerze · stan", 11.5, Dim, true); DockPanel.SetDock(hr, Dock.Right); hd.Children.Add(hr); hd.Children.Add(Txt("Folder", 11.5, Dim, true)); sp.Children.Add(hd);
            foldery = new StackPanel(); sp.Children.Add(foldery);
            sp.Children.Add(Txt("Folder, który już ma pliki: Velivo łączy zawartość – niczego nie kasuje. Brakujące pliki dochodzą w obie strony; ten sam plik (ta sama suma) – nic się nie dzieje; ta sama nazwa, inna zawartość – zostają obie wersje („plik (NUCBOX …).jpg”). Na każdym komputerze sam wybierasz miejsce albo „nie na tym komputerze”. Kliknij wiersz – zaznacz, dwuklik – otwórz.", 11.5, Dim));
            sp.Children.Add(new Border { Height = 10 });
            sp.Children.Add(Txt("📄 Pliki – w drodze i ostatnio", 13.5, Fg, true)); transfery = new StackPanel(); sp.Children.Add(transfery);
            d.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return d;
        }
        UIElement ZakSchowek()
        {
            var d = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(bar, Dock.Top); d.Children.Add(bar);
            var ch = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(ch, Dock.Right); bar.Children.Add(ch);
            foreach (var (k, n) in new[] { ("all", "Wszystko"), ("t", "Tekst"), ("png", "Obrazy"), ("plik", "Pliki") })
            { var c = new Border { Tag = k, CornerRadius = new CornerRadius(13), Padding = new Thickness(11, 4, 11, 4), Margin = new Thickness(6, 0, 0, 0), Cursor = Cursors.Hand, Background = Hover, Child = Txt(n, 12) }; c.MouseLeftButtonUp += (a, e) => { filtr = k; foreach (Border x in ch.Children) x.Background = (string)x.Tag == filtr ? Accent : Hover; ListaSchowka(); }; ch.Children.Add(c); }
            ((Border)ch.Children[0]).Background = Accent;
            szukaj = new TextBox { Background = Field, Foreground = Fg, CaretBrush = Fg, BorderBrush = Line, Padding = new Thickness(8, 5, 8, 5), ToolTip = "Szukaj w historii" }; szukaj.TextChanged += (a, e) => ListaSchowka(); bar.Children.Add(szukaj);
            var foot = new WrapPanel(); DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot);
            foot.Children.Add(Btn("📤 Kopiuj na moje urządzenia…", () => { var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Pliki na moje pozostałe komputery (Pobrane\\Velivo Schowek i ich schowek)" }; if (d.ShowDialog(win) == true) foreach (var f in d.FileNames) { var ff = f; Task.Run(() => Kopiuj.Wyslij(ff)); } }, Accent, "Plik trafia do Pobranych na moich komputerach i do ich schowka – Ctrl+V wkleja go"));
            foot.Children.Add(Txt("Kliknij – trafia do schowka (Ctrl+V) · 📌 – zostaje na stałe · Ctrl+Shift+V – szybki wybór przy kursorze   ", 11.5, Dim));
            foot.Children.Add(Btn("🧹 Wyczyść historię (bez przypiętych)", () => { if (MessageBox.Show(win, "Wyczyścić historię schowka na tym komputerze (przypięte zostają)?", "Velivo Schowek", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Schowek.Wyczysc(); }));
            schLista = new StackPanel(); d.Children.Add(new ScrollViewer { Content = schLista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            ListaSchowka(); return d;
        }
        TextBlock netT;
        // 🌍 poza domem - w głównym oknie (stan sprawdzony połączeniem, adres domu, Zapisz i sprawdź)
        UIElement KartaInternet()
        {
            // zwarta karta: jedna linia ze stanem (lista folderów musi być widoczna), adres domu i szczegóły pod przyciskiem
            var sp = new StackPanel(); var gora = new DockPanel();
            var rozwin = Btn("⚙ Adres domu i szczegóły", null, null, "Pokaż / schowaj adres domu, „Zapisz i sprawdź” i powód, gdy coś nie działa"); rozwin.Padding = new Thickness(10, 3, 10, 3); rozwin.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(rozwin, Dock.Right); gora.Children.Add(rozwin);
            var tyt = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Fg, Text = "🌍 Poza domem:  ", VerticalAlignment = VerticalAlignment.Center, ToolTip = "Każdy komputer w domu sam otwiera sobie port w routerze (41940–41949). Laptop poza domem łączy się sam – adresy dostał, gdy był w domu. Wszystko szyfrowane kluczem moich komputerów; obcy nic nie odczyta." }; DockPanel.SetDock(tyt, Dock.Left); gora.Children.Add(tyt);
            netT = Txt("", 12, Fg); netT.TextWrapping = TextWrapping.NoWrap; netT.TextTrimming = TextTrimming.CharacterEllipsis; netT.VerticalAlignment = VerticalAlignment.Center; gora.Children.Add(netT); sp.Children.Add(gora);
            var szcz = new StackPanel { Visibility = Visibility.Collapsed }; sp.Children.Add(szcz);
            rozwin.Click += (a, e) => szcz.Visibility = szcz.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            var domP = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; var domL = Txt("Adres domu (nazwa):  ", 12.5); DockPanel.SetDock(domL, Dock.Left); domL.VerticalAlignment = VerticalAlignment.Center; domP.Children.Add(domL);
            var dom = new TextBox { Text = Ustawienia.Get_("dom") ?? "", Background = Field, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(6, 3, 6, 3), Width = 260, Template = Pole(), ToolTip = "Nazwa domu z No-IP / DDNS, np. n5plus.ddns.net – wpisz na jednym komputerze, pozostałe dostaną ją same. Puste – adres IP z routera." };
            var wynik = Txt("", 12, Dim); Button zap = null;
            async void ZapiszDom()
            {
                var t = dom.Text; var cz = Internet.Czysty(t);
                if (cz == null) { wynik.Text = "❌ „" + t + "” to nie jest nazwa domu – wpisz samą nazwę, np. n5plus.ddns.net (bez http:// i bez portu)."; wynik.Foreground = Bad; return; }   // błędny wpis - nie zapisuję
                Internet.Dom = cz; dom.Text = cz; Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie());
                wynik.Text = "Sprawdzam…"; wynik.Foreground = Dim; zap.IsEnabled = false;
                try { var (ok, tx) = await Task.Run(() => Internet.Sprawdz(cz)); wynik.Text = "Zapisano. " + tx; wynik.Foreground = ok ? Ok : tx.StartsWith("⚠") ? Warn : Bad; }
                catch (Exception ex) { wynik.Text = "Zapisano. ❌ Nie udało się sprawdzić: " + ex.Message; wynik.Foreground = Bad; }
                finally { zap.IsEnabled = true; }
            }
            zap = Btn("💾 Zapisz i sprawdź", ZapiszDom, Accent, "Zapisuje nazwę domu i sprawdza, czy przez nią z internetu dochodzi się do tego komputera"); dom.KeyDown += (a, e) => { if (e.Key == Key.Enter) ZapiszDom(); };
            zap.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(zap, Dock.Right); domP.Children.Add(zap); domP.Children.Add(dom); domP.HorizontalAlignment = HorizontalAlignment.Left; szcz.Children.Add(domP); szcz.Children.Add(wynik);
            domL.ToolTip = dom.ToolTip;
            if (dom.Text.Trim().Length > 0) sp.Loaded += async (a, e) => { if (wynik.Text.Length > 0) return; wynik.Text = "Sprawdzam zapisany adres…"; var t0 = dom.Text; try { var (ok0, tx0) = await Task.Run(() => Internet.Sprawdz(t0)); wynik.Text = tx0; wynik.Foreground = ok0 ? Ok : tx0.StartsWith("⚠") ? Warn : Bad; } catch (Exception ex) { wynik.Text = "❌ Nie udało się sprawdzić: " + ex.Message; wynik.Foreground = Bad; } };   // po otwarciu okna - wynik bez klikania
            return new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 8), Child = sp };
        }
        UIElement ZakUstawienia()
        {
            var sp = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            // przełączniki jak w makiecie (niebieski = włączone)
            CheckBox Cb(string t, string opis, Func<bool> get, Action<bool> set) { var c = new CheckBox { IsChecked = get(), Foreground = Fg, Margin = new Thickness(0, 8, 0, 0), Template = Przelacznik(), Cursor = Cursors.Hand, Content = new StackPanel { Children = { Txt(t, 13), Txt(opis, 11.5, Dim) } } }; c.Click += (a, e) => set(c.IsChecked == true); sp.Children.Add(c); return c; }
            Cb("Wspólny schowek z moimi komputerami", "Ctrl+C tutaj – wpis w historii pozostałych komputerów; obcy nigdy.", () => Ustawienia.Wspolny, v => Ustawienia.Wspolny = v);
            Cb("Od razu w schowku Windows na drugim komputerze", "Wyłączone – wpis tylko w historii, wklejasz z okna albo Ctrl+Shift+V.", () => Ustawienia.OdRazu, v => Ustawienia.OdRazu = v);
            Cb("Obrazy też", "Zrzuty ekranu i skopiowane obrazy (PNG).", () => Ustawienia.Obrazy, v => Ustawienia.Obrazy = v);
            Cb("Dymki przy zegarze", "Zakończona synchronizacja, przyszło ze schowka, konflikt, brak miejsca.", () => Ustawienia.Dymki, v => Ustawienia.Dymki = v);
            Cb("Uruchamiaj z Windows", "Działa w tle przy zegarze.", () => Program.Autostart, v => Program.Autostart = v);
            var ph = Cb("Pomijaj hasła", "Z menedżerów haseł i pól hasła (Windows je oznacza) – nie trafiają do historii ani do innych komputerów. Zawsze włączone.", () => true, v => { }); ph.IsEnabled = false;
            // 🌍 poza domem: stan routera słowami (odświeżany razem z oknem) i nazwa domu (opcjonalna - gdy dom zmieni adres IP)
            sp.Children.Add(Txt("🗓 Historia schowka: 30 dni · 📌 przypięte zawsze · 🧹 czyszczenie w zakładce Schowek.", 12, Dim));
            sp.Children.Add(Txt("\n🔗 Parowanie komputerów", 13.5, Fg, true));
            sp.Children.Add(Txt("Komputery sparowane w Velivo nie potrzebują tego. Bez Velivo albo bez parowania: na komputerze w grupie „Sparuj nowy komputer”, na nowym „Dołącz” – i potwierdź ten sam kod na obu.", 11.5, Dim));
            var pw = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            pw.Children.Add(Btn("🔗 Sparuj nowy komputer", () => { Parowanie.Otworz(); MessageBox.Show(win, "Parowanie otwarte na 3 minuty – na nowym komputerze kliknij „➕ Dołącz do moich komputerów” i potwierdź kod na obu.", "Velivo Schowek"); }));
            pw.Children.Add(Btn("➕ Dołącz do moich komputerów", () => Parowanie.Dolacz(), Accent)); sp.Children.Add(pw);
            sp.Children.Add(Txt("Dziennik: " + Path.Combine(Log.Dir, "dziennik.log"), 11.5, Dim));
            return new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        void Odswiez()
        {
            if (netT != null) { var ile = Siec.WSieci.Count(u => u.PrzezInternet); netT.Text = "Ten komputer: " + Internet.Stan + (ile > 0 ? " · przez internet połączone: " + string.Join(", ", Siec.WSieci.Where(u => u.PrzezInternet).Select(u => u.Nazwa)) : ""); netT.Foreground = Internet.Stan.StartsWith("✅") ? Ok : Internet.Otwarty ? Warn : Dim; netT.ToolTip = netT.Text; }
            var (t, d, c) = Stan(); hT.Text = t; hT.Foreground = c; hD.Text = d; Kafelki(); Kopie(); if (ramka.Fill != B(0x14, 0x2A, 0x33) && !win.IsMouseOver) Strefa(null);
            var tr = Foldery.Trwa.Values.ToList(); long r = tr.Sum(x => x.Rozmiar), z = tr.Sum(x => x.Zrobione);
            kolko.Visibility = tr.Count > 0 ? Visibility.Visible : Visibility.Collapsed; pasekTlo.Visibility = tr.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            pasek.Width = r > 0 ? Math.Max(8, pasekTlo.ActualWidth * z / r) : 0;
            // urządzenia
            // komputery: kafelki połączone linią - w trakcie przesyłania kropki biegną od wysyłającego do pobierającego (jak w makiecie)
            var lista = Siec.Urzadzenia.Values.OrderBy(x => x.Nazwa).ToList();
            var sU = string.Join("|", lista.Select(u => u.Nazwa + ((DateTime.UtcNow - u.Widziany).TotalSeconds < 50) + tr.Any(x => x.Kto == u.Nazwa) + tr.Where(x => x.Kto == u.Nazwa).Select(x => x.Wysylam).FirstOrDefault())) + Siec.MaKlucz;
            if (sU != sigU)
            {
                sigU = sU; urz.Children.Clear(); chipy.Clear();
                urz.Children.Add(Chip("💻 " + Siec.MojaNazwa + " (ten)", "", Ok, 1, Siec.MojaNazwa));
                foreach (var u in lista)
                {
                    bool on = (DateTime.UtcNow - u.Widziany).TotalSeconds < 50; var tu = tr.Where(x => x.Kto == u.Nazwa).ToList();
                    urz.Children.Add(Lacznik(on && tu.Count > 0, tu.Count > 0 && !tu[0].Wysylam));
                    urz.Children.Add(Chip("🖥 " + u.Nazwa, "", Ok, on ? 1 : 0.6, u.Nazwa));
                }
            }
            if (chipy.TryGetValue(Siec.MojaNazwa, out var ja)) { var wys = tr.Where(x => x.Wysylam).ToList(); var pob = tr.Where(x => !x.Wysylam).ToList(); ja.Text = !Siec.MaKlucz ? "niesparowany" : pob.Count > 0 ? "⬇ pobiera" : wys.Count > 0 ? "⬆ wysyła" : "✓ działa"; ja.Foreground = !Siec.MaKlucz ? Bad : tr.Count > 0 ? Blue : Ok; }
            foreach (var u in lista)
                if (chipy.TryGetValue(u.Nazwa, out var tb))
                {
                    bool on = (DateTime.UtcNow - u.Widziany).TotalSeconds < 50; var tu = tr.Where(x => x.Kto == u.Nazwa).ToList(); long rr = tu.Sum(x => x.Rozmiar), zz = tu.Sum(x => x.Zrobione);
                    tb.Text = !on ? "wyłączony – dostanie zmiany po włączeniu" : tu.Count > 0 ? (tu[0].Wysylam ? "⬇ pobiera " : "⬆ wysyła ") + (rr > 0 ? zz * 100 / rr : 0) + " %" : "✓ aktualny"; if (on && u.PrzezInternet) tb.Text += " · 🌍 przez internet"; tb.Foreground = !on ? Dim : tu.Count > 0 ? Blue : Ok;
                    if (u.W < Siec.Wersja && (DateTime.UtcNow - u.Widziany).TotalSeconds < 50) { tb.Text = "⚠ starsza wersja – zaktualizuj Schowek"; tb.Foreground = Bad; }
                }
            // parowanie (przyciski przebudowywane tylko przy zmianie - inaczej kliknięcie w trakcie przebudowy ginie)
            var sP = Siec.MaKlucz + "|" + Siec.Urzadzenia.IsEmpty; if (sP != sigP) { sigP = sP; parBox.Children.Clear();
            if (!Siec.MaKlucz || Siec.Urzadzenia.IsEmpty)   // niesparowany albo nie widać żadnego mojego komputera - parowanie na wierzchu
            {
                parBox.Children.Add(Btn("🔗 Sparuj nowy komputer", () => { Parowanie.Otworz(); MessageBox.Show(win, "Parowanie otwarte na 3 minuty.\n\nNa nowym komputerze w Velivo Schowek kliknij „➕ Dołącz do moich komputerów”. Na obu ekranach pojawi się ten sam 6-cyfrowy kod – potwierdź go na obu.", "Velivo Schowek"); }, null, "Ten komputer jest w grupie (albo pierwszy) – przyjmie nowy komputer po potwierdzeniu kodu"));
                parBox.Children.Add(Btn("➕ Dołącz do moich komputerów", () => { Parowanie.Dolacz(); hD.Text = "Szukam komputera z otwartym parowaniem…"; }, Accent, "Na komputerze, który już jest w grupie, najpierw kliknij „🔗 Sparuj nowy komputer”"));
                parBox.Children.Add(Txt(Siec.MaKlucz ? "   Nie widzę żadnego mojego komputera. Jeśli są włączone – sparuj je tutaj (kod na obu ekranach)." : "   Komputery sparowane w Velivo (sieć domowa) – nie trzeba parować drugi raz.", 11.5, Dim));
            }
            }
            // zaproszenia
            var zl = Foldery.Zaproszenia(); var sZ = string.Join("|", zl.Select(x => x.Id));
            if (sZ != sigZ) { sigZ = sZ; zapr.Children.Clear();
            foreach (var (id, n, od) in zl)
            {
                var row = new DockPanel(); var bp = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(bp, Dock.Right);
                bp.Children.Add(Btn("📂 Przyjmij – wybierz miejsce…", () => Przyjmij(id, n, od), Accent)); bp.Children.Add(Btn("Nie na tym komputerze", () => { Foldery.Odrzuc(id); Odswiez(); }));
                row.Children.Add(bp); row.Children.Add(Txt(JestLustrem(od, id) ? "📨 " + od.Nazwa + " udostępnia lustro „" + n + "” – tu będzie jego kopia" : "📨 " + od.Nazwa + " udostępnia folder „" + n + "”", 13, Warn, true));
                zapr.Children.Add(new Border { Background = B(0x1D, 0x1A, 0x10), BorderBrush = B(0x5A, 0x4A, 0x1A), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 2), Margin = new Thickness(0, 0, 0, 6), Child = row });
            }
            }
            // foldery
            List<Folder> fl; lock (Foldery.Zamek) fl = Foldery.Lista.ToList();
            var sF = string.Join("|", fl.Select(f => { Foldery.Problemy.TryGetValue(f.Id, out var a1); Foldery.Problemy.TryGetValue("miejsce|" + f.Id, out var a2); a2 += string.Concat(Foldery.Problemy.Where(kv => kv.Key.StartsWith("pol|" + f.Id + "|")).Select(kv => kv.Value)); var i1 = Foldery.Indeks(f); int c1; lock (Foldery.Zamek) c1 = i1.Count; Foldery.Problemy.TryGetValue("lustro|" + f.Id, out var a3); return f.Id + f.Sciezka + f.Wstrzymany + a1 + a2 + a3 + f.Zrodlo + f.Ostatnio / TimeSpan.TicksPerMinute + Siec.WSieci.Any(u => u.Id == f.Zrodlo) + c1 + tr.Count(x => x.Folder == f.Nazwa) + string.Join(",", Siec.WSieci.Where(u => u.Foldery.Any(y => y["id"] as string == f.Id)).Select(u => u.Nazwa)); })) + zapr.Children.Count + wybranyId + string.Concat(tr.Select(x => x.Folder + (x.Rozmiar > 0 ? x.Zrobione * 20 / x.Rozmiar : 0)));
            if (sF != sigF) { sigF = sF; foldery.Children.Clear();
            if (fl.Count == 0 && zapr.Children.Count == 0) foldery.Children.Add(Txt("Nie ma jeszcze wspólnego folderu. Kliknij „➕ Dodaj wspólny folder…” – może to być folder, który już ma pliki.", 12.5, Dim));
            foreach (var f in fl)
            {
                var idx = Foldery.Indeks(f); int n; long b; lock (Foldery.Zamek) { n = idx.Values.Count(x => !x.D); b = idx.Values.Where(x => !x.D).Sum(x => x.S); }
                var kto = Siec.WSieci.Where(u => u.Foldery.Any(y => y["id"] as string == f.Id)).Select(u => u.Nazwa).ToList();
                var tf = tr.Where(x => x.Folder == f.Nazwa).ToList(); Foldery.Problemy.TryGetValue(f.Id, out var pr); Foldery.Problemy.TryGetValue("miejsce|" + f.Id, out var pm);
                if (pr == null) pr = Foldery.Problemy.Where(kv => kv.Key.StartsWith("pol|" + f.Id + "|")).Select(kv => kv.Value).FirstOrDefault();
                if (pr == null) Foldery.Problemy.TryGetValue("lustro|" + f.Id, out pr);
                var zrU = f.Lustro && !f.JestemZrodlem ? Siec.Urzadzenia.Values.FirstOrDefault(u => u.Id == f.Zrodlo) : null; bool zrOn = zrU != null && (DateTime.UtcNow - zrU.Widziany).TotalSeconds < 50;
                var stan = f.Wstrzymany ? ("⏸ wstrzymany", Dim) : pr != null ? ("⚠ " + pr, Bad) : pm != null ? ("💽 " + pm, Bad) : tf.Count > 0 ? ("⬇ " + (tf.Sum(x => x.Rozmiar) > 0 ? tf.Sum(x => x.Zrobione) * 100 / tf.Sum(x => x.Rozmiar) : 0) + " %", Blue)
                    : f.JestemZrodlem ? ("✓ źródło – obserwuję", Ok) : f.Lustro && !zrOn ? ("⏸ źródło wyłączone – kopia " + (f.Ostatnio > 0 ? "z " + Kiedy(new DateTime(f.Ostatnio, DateTimeKind.Utc).ToLocalTime()) : "jeszcze niepobrana"), Warn) : ("✓ aktualny", Ok);
                var row = new DockPanel();
                var pr2 = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Dim, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 }; pr2.Inlines.Add(f.Sciezka + " · "); pr2.Inlines.Add(new System.Windows.Documents.Run(stan.Item1) { Foreground = stan.Item2, FontWeight = FontWeights.SemiBold });
                DockPanel.SetDock(pr2, Dock.Right); row.Children.Add(pr2);
                var nm = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; nm.Inlines.Add(new System.Windows.Documents.Run((f.Lustro ? "🪞 " : "📁 ") + f.Nazwa) { FontWeight = FontWeights.SemiBold, Foreground = Fg });
                if (f.Lustro)
                {   // „lustro z NUCBOX → ten komputer, LAPTOP”
                    string N(string id) => id == Siec.MojeId ? "ten komputer" : Siec.Urzadzenia.TryGetValue(id, out var uu) ? uu.Nazwa : "?";
                    var cel = new List<string>(); if (!f.JestemZrodlem) cel.Add("ten komputer"); cel.AddRange(Siec.WSieci.Where(u => u.Id != f.Zrodlo && u.Foldery.Any(y => y["id"] as string == f.Id)).Select(u => u.Nazwa));
                    nm.Inlines.Add(new System.Windows.Documents.Run("  · lustro z ") { Foreground = Dim, FontSize = 12 }); nm.Inlines.Add(new System.Windows.Documents.Run(N(f.Zrodlo)) { FontWeight = FontWeights.SemiBold, Foreground = Fg, FontSize = 12 });
                    nm.Inlines.Add(new System.Windows.Documents.Run(" → ") { Foreground = B(0x22, 0xB8, 0xD8), FontSize = 13 }); nm.Inlines.Add(new System.Windows.Documents.Run(cel.Count > 0 ? string.Join(", ", cel) : "cele teraz poza siecią") { Foreground = Fg, FontSize = 12 });
                    nm.Inlines.Add(new System.Windows.Documents.Run(" · " + n + " plików, " + Foldery.Wielkosc(b)) { Foreground = Dim, FontSize = 12 });
                }
                else nm.Inlines.Add(new System.Windows.Documents.Run("  · 🔁 w obie strony · " + (kto.Count + 1) + (kto.Count == 0 ? " komputer (inne teraz poza siecią)" : " komputery: " + Siec.MojaNazwa + ", " + string.Join(", ", kto)) + " · " + n + " plików, " + Foldery.Wielkosc(b)) { Foreground = Dim, FontSize = 12 });
                row.Children.Add(nm);
                var fid = f.Id; var bd = new Border { Background = fid == wybranyId ? B(0x22, 0x30, 0x4A) : Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 9, 10, 9), Margin = new Thickness(0, 0, 0, 6), Child = row, Cursor = Cursors.Hand, ToolTip = pr ?? pm ?? f.Sciezka };
                bd.MouseLeftButtonUp += (a, e) => { wybranyId = fid; sigF = null; Odswiez(); };
                bd.MouseLeftButtonDown += (a, e) => { if (e.ClickCount == 2) Uruchom(f.Sciezka); };
                var cm = Menu_(); void Mi(string h, Action ac) { var mi = new MenuItem { Header = h, Style = PozycjaMenu() }; mi.Click += (o, e) => ac(); cm.Items.Add(mi); }
                Mi("📁 Otwórz", () => Uruchom(f.Sciezka)); Mi(f.Wstrzymany ? "▶ Wznów ten folder" : "⏸ Wstrzymaj ten folder", () => { f.Wstrzymany = !f.Wstrzymany; Foldery.Zapisz(); Foldery.Popchnij(); sigF = null; Odswiez(); });
                Mi("🗑 Kosz (30 dni)", () => { var k = Path.Combine(Foldery.KoszDir, f.Nazwa); Directory.CreateDirectory(k); Uruchom(k); });
                if (f.Lustro && !f.JestemZrodlem) Mi("🪞 Zamień kierunek – ten komputer źródłem…", () => Kierunek(f, Siec.MojeId));
                if (f.Lustro) Mi("🔁 Zrób z tego wspólny folder (w obie strony)…", () => Kierunek(f, null)); else Mi("🪞 Zrób lustro – ten komputer źródłem…", () => Kierunek(f, Siec.MojeId));
                Mi("📂 Zmień miejsce na tym komputerze…", () => ZmienMiejsce(f)); Mi("✕ Przestań udostępniać (pliki zostają)", () => Przestan(f)); bd.ContextMenu = cm;
                foldery.Children.Add(bd);
            }
            }
            // 📄 tabela plików jak w makiecie: w drodze (z paskiem) i ostatnie - Plik | Wielkość | Zmieniony | Skąd | Stan
            transfery.Children.Clear();
            transfery.Children.Add(Rzad(Txt("Plik", 11.5, Dim, true), Txt("Wielkość", 11.5, Dim, true), Txt("Zmieniony", 11.5, Dim, true), Txt("Skąd", 11.5, Dim, true), Txt("Stan", 11.5, Dim, true), false));
            foreach (var x in tr)
            {
                var pct = x.Rozmiar > 0 ? x.Zrobione * 100 / x.Rozmiar : 0;
                var st = new StackPanel(); st.Children.Add(Pill((x.Wysylam ? "⬆ wysyłam do " : "⬇ pobieram z ") + x.Kto + " " + pct + " %", B(0x1E, 0x2A, 0x4A), Blue));
                st.Children.Add(new Border { Height = 5, Width = 140, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(3), Background = Field, Margin = new Thickness(0, 3, 0, 0), Child = new Border { Height = 5, Width = 140 * pct / 100.0, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(3), Background = B(0x38, 0xBD, 0xF8) } });
                transfery.Children.Add(Rzad(Txt(Ikona(x.P) + " " + x.P, 12.5), Txt(Foldery.Wielkosc(x.Rozmiar), 12.5), Txt("teraz", 12.5), Txt(x.Wysylam ? Siec.MojaNazwa : x.Kto, 12.5), st, true));
            }
            foreach (var zd in Foldery.Ostatnie.Reverse().Take(15))
                transfery.Children.Add(Rzad(Txt(Ikona(zd.Plik) + " " + zd.Plik, 12.5), Txt(Foldery.Wielkosc(zd.Rozmiar), 12.5), Txt(Kiedy(zd.Czas), 12.5), Txt(zd.Skad, 12.5),
                    zd.Stan == "konflikt" ? Pill("⚠ zmieniony na 2 komputerach – obie wersje zostały", B(0x3A, 0x2E, 0x10), Warn) : zd.Stan == "kosz" ? Pill("🗑 usunięty – w Koszu 30 dni", B(0x23, 0x2A, 0x37), Dim) : Pill("✓ wszędzie", B(0x14, 0x32, 0x1F), Ok), true));
            if (tr.Count == 0 && Foldery.Ostatnie.IsEmpty) transfery.Children.Add(Txt("Jeszcze nic nie przesłano – wrzuć plik do wspólnego folderu.", 12, Dim));

        }
        TextBlock strefaIk, strefaT1, strefaT2; System.Windows.Shapes.Rectangle ramka; StackPanel kopie;
        // stan strefy: null - zwykły (albo „przeciągnij kolejne”, gdy coś leci), pliki - przeciągane nad oknem
        // strefa: upuszczone pliki idą DO WSPÓLNEGO FOLDERU (kopia na tym komputerze - synchronizacja zaniesie je na moje komputery); przy kilku folderach - pytanie, do którego
        List<Folder> Docelowe() { lock (Foldery.Zamek) return Foldery.Lista.Where(f => !f.Wstrzymany && Directory.Exists(f.Sciezka) && (!f.Lustro || f.JestemZrodlem)).ToList(); }   // kopia lustra (cel) - nie: lustro cofnęłoby plik do Kosza
        void Strefa(string[] pl)
        {
            var fl = Docelowe(); var cel = fl.Count == 1 ? "do wspólnego folderu „" + fl[0].Nazwa + "”" : fl.Count > 1 ? "do wspólnego folderu (zapytam, do którego – są " + fl.Count + ")" : "na moje komputery (Pobrane\\Velivo Schowek) – nie ma jeszcze wspólnego folderu";
            if (pl != null)
            {
                long b = 0; int n = 0; foreach (var p in pl) try { if (Directory.Exists(p)) foreach (var f in Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories)) { n++; b += new FileInfo(f).Length; } else { n++; b += new FileInfo(p).Length; } } catch (Exception) { }
                strefaIk.Text = "📥"; strefaT1.Text = "Puść – skopiuję " + cel; strefaT2.Text = n + (n == 1 ? " plik" : n < 5 ? " pliki" : " plików") + " · " + Foldery.Wielkosc(b); strefaT2.Foreground = B(0xBF, 0xEF, 0xFF);
                ramka.Stroke = B(0x22, 0xB8, 0xD8); ramka.Fill = B(0x14, 0x2A, 0x33); return;
            }
            bool leci = Foldery.Trwa.Values.Any(x => x.Folder == "Schowek" && x.Wysylam);
            strefaIk.Text = "📤"; strefaT1.Text = leci ? "Przeciągnij kolejne – dołączą do kolejki" : "Przeciągnij tutaj pliki lub foldery";
            var kto = Siec.WSieci.Select(u => u.Nazwa).ToList();
            strefaT2.Text = "skopiuję " + cel + (fl.Count > 0 ? " – trafią na: " + (kto.Count > 0 ? string.Join(", ", kto) : "moje komputery, gdy się włączą") : "") + " · albo kliknij, aby wybrać"; strefaT2.Foreground = Dim;
            ramka.Stroke = B(0x3A, 0x42, 0x52); ramka.Fill = Field;
        }
        void Wyslij(string[] pl)
        {
            var fl = Docelowe();
            if (fl.Count == 0) { if (!Siec.WSieci.Any()) { Dymek("⚠ Nie skopiowano", "Nie ma wspólnego folderu, a żaden z moich komputerów nie jest teraz w sieci."); return; } foreach (var f in pl) { var ff = f; Task.Run(() => Kopiuj.Wyslij(ff)); } return; }
            var cel = fl.Count == 1 ? fl[0] : WybierzFolder(fl, pl.Length == 1 ? Path.GetFileName(pl[0].TrimEnd('\\')) : pl.Length + " elementów");
            if (cel == null) return;
            Task.Run(() => DoFolderu(cel, pl));
        }
        // okienko wyboru folderu (kolory Velivo) - przy kilku wspólnych folderach
        Folder WybierzFolder(List<Folder> fl, string co)
        {
            Folder wyb = null; var w = new Window { Title = "Velivo Schowek", SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = win, Background = Bg, ShowInTaskbar = false };
            var sp = new StackPanel { Margin = new Thickness(16), MinWidth = 380 }; sp.Children.Add(Txt("📁 Do którego wspólnego folderu?", 15, Fg, true)); sp.Children.Add(Txt(co, 12, Dim)); sp.Children.Add(new Border { Height = 8 });
            foreach (var f in fl) { var ff = f; var b = Btn("📁 " + f.Nazwa + "   ·   " + f.Sciezka, () => { wyb = ff; w.Close(); }); b.HorizontalContentAlignment = HorizontalAlignment.Left; sp.Children.Add(b); }
            sp.Children.Add(Btn("Anuluj", () => w.Close())); w.Content = sp; w.ShowDialog(); return wyb;
        }
        // kopia do wspólnego folderu z postępem (wiersz pod strefą); synchronizacja zaniesie ją na moje komputery
        void DoFolderu(Folder f, string[] pl)
        {
            var ok = new List<string>();
            foreach (var src in pl)
            {
                var nazwa = Path.GetFileName(src.TrimEnd('\\'));
                try
                {
                    var pliki = new List<(string Z, string Do)>(); var dst0 = Path.Combine(f.Sciezka, nazwa); int i = 2;
                    while (File.Exists(dst0) || Directory.Exists(dst0)) dst0 = Path.Combine(f.Sciezka, Path.GetFileNameWithoutExtension(nazwa) + " (" + i++ + ")" + Path.GetExtension(nazwa));
                    if (Directory.Exists(src)) { var root = Path.GetFullPath(src).TrimEnd('\\'); foreach (var x in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) pliki.Add((x, Path.Combine(dst0, x.Substring(root.Length + 1)))); }
                    else pliki.Add((src, dst0));
                    var tr = new Transfer { Folder = "Schowek", P = nazwa, Kto = "„" + f.Nazwa + "”", Rozmiar = pliki.Sum(x => new FileInfo(x.Z).Length), Wysylam = true }; var key = "d|" + dst0; Foldery.Trwa[key] = tr; Foldery.Pracuje = true;
                    try
                    {
                        var b = new byte[1 << 20];
                        foreach (var (z, d) in pliki)
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(d));
                            using (var a = new FileStream(z, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20)) using (var o = new FileStream(d + ".part", FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) { int r; while ((r = a.Read(b, 0, b.Length)) > 0) { o.Write(b, 0, r); tr.Zrobione += r; } }   // .part - synchronizacja nie bierze niedokończonego pliku
                            File.SetLastWriteTimeUtc(d + ".part", File.GetLastWriteTimeUtc(z)); File.Move(d + ".part", d);
                        }
                    }
                    finally { Foldery.Trwa.TryRemove(key, out _); Foldery.Pracuje = !Foldery.Trwa.IsEmpty; }
                    ok.Add(nazwa); Kopiuj.Gotowe.Enqueue(Tuple.Create(nazwa, "„" + f.Nazwa + "”", true));
                }
                catch (Exception ex) { Log.Pisz("do folderu " + f.Nazwa + ": " + ex.Message); Kopiuj.Gotowe.Enqueue(Tuple.Create(nazwa, "„" + f.Nazwa + "” – " + ex.Message, false)); }
            }
            Foldery.Popchnij();
            if (ok.Count > 0) win.Dispatcher.BeginInvoke(new Action(() => Dymek("✅ Skopiowano do „" + f.Nazwa + "”", string.Join(", ", ok.Take(3)) + (ok.Count > 3 ? " i " + (ok.Count - 3) + " więcej" : "") + " – synchronizacja zaniesie na: " + (Siec.WSieci.Any() ? string.Join(", ", Siec.WSieci.Select(u => u.Nazwa)) : "moje komputery, gdy się włączą"))));
        }
        // postęp kopiowania pod strefą: każdy plik → każdy komputer, potem „✓ skopiowano”
        void Kopie()
        {
            kopie.Children.Clear();
            Grid R(string l, UIElement r) { var g = new DockPanel { Margin = new Thickness(0, 0, 0, 0) }; DockPanel.SetDock(r, Dock.Right); g.Children.Add(r); g.Children.Add(Txt(l, 12.5)); return new Grid { Margin = new Thickness(0, 4, 0, 0), Children = { new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 7, 12, 7), Child = g } } }; }
            foreach (var x in Foldery.Trwa.Values.Where(x => x.Folder == "Schowek" && x.Wysylam).OrderBy(x => x.P))
            {
                var pct = x.Rozmiar > 0 ? x.Zrobione * 100 / x.Rozmiar : 0; var sek = (DateTime.Now - x.Start).TotalSeconds; var v = sek > 1 ? x.Zrobione / sek : 0;
                var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
                sp.Children.Add(new TextBlock { Text = "⬆ " + pct + " %" + (v > 0 ? " · " + Foldery.Wielkosc((long)v) + "/s" : ""), Foreground = Blue, FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Right });
                sp.Children.Add(new Border { Width = 150, Height = 5, CornerRadius = new CornerRadius(3), Background = Field, Margin = new Thickness(0, 3, 0, 0), Child = new Border { Width = 150 * pct / 100.0, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(3), Background = B(0x38, 0xBD, 0xF8) } });
                kopie.Children.Add(R(Ikona(x.P) + " " + x.P + " → " + x.Kto, sp));
            }
            foreach (var g in Kopiuj.Gotowe.Reverse().Take(4)) kopie.Children.Add(R(Ikona(g.Item1) + " " + g.Item1 + " → " + g.Item2, Txt(g.Item3 ? "✓ skopiowano" : "⚠ nie udało się", 12.5, g.Item3 ? Ok : Bad)));
        }
        string sigP, sigZ, sigF; Border kStan, kPliki, kDroga; readonly HashSet<string> zgloszone = new HashSet<string>();
        long ostZ; DateTime ostT = DateTime.Now; double predkosc;   // bajty/s - średnia krocząca
        static void KafelTxt(Border k, string big, Brush c, string small) { k.Child = new StackPanel { Children = { Txt(big, 17, c, true), Txt(small, 11.5, Dim) } }; }
        void Kafelki()
        {
            var (t, d, c) = Stan(); KafelTxt(kStan, t.Replace("Velivo Schowek · ", "").Replace("Synchronizuję – ", "Synchronizuję: "), c, d);
            List<Folder> fl; lock (Foldery.Zamek) fl = Foldery.Lista.ToList(); int n = 0; long b = 0; var dyski = new SortedDictionary<string, long>();
            foreach (var f in fl) { var i = Foldery.Indeks(f); lock (Foldery.Zamek) { n += i.Values.Count(x => !x.D); b += i.Values.Where(x => !x.D).Sum(x => x.S); } try { var r = Path.GetPathRoot(Path.GetFullPath(f.Sciezka)); if (!dyski.ContainsKey(r)) dyski[r] = new DriveInfo(r).AvailableFreeSpace; } catch (Exception) { } }
            KafelTxt(kPliki, n.ToString("N0") + " plików · " + Foldery.Wielkosc(b), Fg, fl.Count + (fl.Count == 1 ? " wspólny folder" : " wspólne foldery") + (dyski.Count > 0 ? " · wolne: " + string.Join(", ", dyski.Select(x => x.Key.TrimEnd('\\') + " " + Foldery.Wielkosc(x.Value))) : ""));
            var tr = Foldery.Trwa.Values.ToList(); long z = tr.Sum(x => x.Zrobione), r2 = tr.Sum(x => x.Rozmiar); var dt = (DateTime.Now - ostT).TotalSeconds;
            if (dt >= 1) { var v = Math.Max(0, (z - ostZ) / dt); predkosc = tr.Count == 0 ? 0 : predkosc <= 0 ? v : predkosc * 0.7 + v * 0.3; ostZ = z; ostT = DateTime.Now; }
            if (tr.Count == 0) KafelTxt(kDroga, "Nic w drodze", Dim, Foldery.Ostatnie.Count > 0 ? "ostatnio: " + Foldery.Ostatnie.Reverse().First().Plik + " (" + Foldery.Ostatnie.Reverse().First().Czas.ToString("HH:mm") + ")" : "pliki i schowek przesyłane od razu po zmianie");
            else { var eta = predkosc > 1 ? TimeSpan.FromSeconds((r2 - z) / predkosc) : TimeSpan.Zero; KafelTxt(kDroga, tr.Count + " w drodze", Blue, Foldery.Wielkosc(r2 - z) + " zostało · " + (predkosc > 1 ? Foldery.Wielkosc((long)predkosc) + "/s · ok. " + (eta.TotalMinutes >= 1 ? (int)eta.TotalMinutes + " min" : (int)eta.TotalSeconds + " s") : "liczę prędkość…")); }
        }
        static Grid Rzad(UIElement a, UIElement b, UIElement c, UIElement d, UIElement e, bool linia)
        {
            var g = new Grid { Margin = new Thickness(8, linia ? 0 : 6, 8, 0) };
            foreach (var w in new[] { new GridLength(3, GridUnitType.Star), new GridLength(90), new GridLength(100), new GridLength(130), new GridLength(2.3, GridUnitType.Star) }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            int i = 0; foreach (var x in new[] { a, b, c, d, e }) { if (x is TextBlock t) { t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 6, 8, 6); } Grid.SetColumn(x, i++); g.Children.Add(x); }
            if (linia) { var l = new Border { BorderBrush = B(0x1D, 0x23, 0x30), BorderThickness = new Thickness(0, 1, 0, 0) }; Grid.SetColumnSpan(l, 5); g.Children.Insert(0, l); }
            return g;
        }
        static Border Pill(string t, Brush bg, Brush fg) => new Border { Background = bg, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 4), Child = new TextBlock { Text = t, Foreground = fg, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } };
        static string Ikona(string p) { var e = Path.GetExtension(p).ToLowerInvariant(); return e == ".iso" || e == ".zip" || e == ".7z" || e == ".rar" ? "📦" : e == ".jpg" || e == ".png" || e == ".jpeg" || e == ".gif" || e == ".heic" ? "🖼" : e == ".txt" || e == ".md" ? "📝" : e == ".song" || e == ".wav" || e == ".mp3" || e == ".flac" ? "🎛" : e == ".mp4" || e == ".mkv" ? "🎞" : "📄"; }
        static string Kiedy(DateTime d) { var x = DateTime.Now - d; return x.TotalMinutes < 1 ? "przed chwilą" : x.TotalHours < 1 ? (int)x.TotalMinutes + " min temu" : d.Date == DateTime.Today ? "dziś " + d.ToString("HH:mm") : d.ToString("d MMM HH:mm"); }
        string sigU; readonly Dictionary<string, TextBlock> chipy = new Dictionary<string, TextBlock>();
        Border Chip(string t, string d, Brush c, double op, string klucz)
        {
            var sub = Txt(d, 11, c); sub.TextWrapping = TextWrapping.NoWrap; chipy[klucz] = sub;
            var tt = Txt(t, 12.5, Fg, true); tt.TextWrapping = TextWrapping.NoWrap;
            return new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 7, 12, 7), Opacity = op, MinWidth = 110, Child = new StackPanel { Children = { tt, sub } } };
        }
        // linia między komputerami: w trakcie przesyłania biegnące kropki (w stronę pobierającego)
        static FrameworkElement Lacznik(bool ruch, bool doMnie)
        {
            var l = new System.Windows.Shapes.Line { X1 = 0, X2 = 56, Y1 = 1, Y2 = 1, StrokeThickness = 2.5, Stroke = ruch ? B(0x38, 0xBD, 0xF8) : B(0x2A, 0x32, 0x40), StrokeDashArray = new DoubleCollection { 2, 2 }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), Width = 56, Height = 3 };
            if (ruch) l.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation(0, doMnie ? 4 : -4, TimeSpan.FromSeconds(0.35)) { RepeatBehavior = RepeatBehavior.Forever });
            return l;
        }

        string wybranyId;
        Folder Wybrany()
        {
            lock (Foldery.Zamek) { var f = Foldery.Lista.FirstOrDefault(x => x.Id == wybranyId) ?? (Foldery.Lista.Count == 1 ? Foldery.Lista[0] : null); if (f == null) MessageBox.Show(win, "Najpierw kliknij folder na liście.", "Velivo Schowek"); return f; }
        }
        // 🪞 kierunek: ten komputer źródłem albo wspólny folder - na wszystkich (nowszy kierunek wygrywa); pytanie, bo cele dostaną dokładną kopię
        void Kierunek(Folder f, string zrodlo)
        {
            var pyt = zrodlo == null ? "„" + f.Nazwa + "” ma być wspólnym folderem (zmiany w obie strony na każdym komputerze)?\n\nNic nie zostanie usunięte – brakujące pliki dojdą w obie strony."
                : "Ten komputer (" + Siec.MojaNazwa + ") ma być źródłem lustra „" + f.Nazwa + "”?\n\nPozostałe komputery staną się dokładną kopią tego folderu: to, czego tu nie ma, pójdzie u nich do Kosza (30 dni), a ich zmiany zostaną cofnięte do wersji stąd.";
            if (MessageBox.Show(win, pyt, "Velivo Schowek", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            lock (Foldery.Zamek) { f.Zrodlo = zrodlo; f.ZrodloOd = DateTime.UtcNow.Ticks; f.Cele = null; f.Wersja = DateTime.UtcNow.Ticks; }
            Foldery.Zapisz(); Foldery.Popchnij(); Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie()); sigF = null; Odswiez();
        }
        void ZmienMiejsce(Folder f) { var p = WybierzMiejsce(f.Nazwa); if (p != null) { f.Sciezka = p; Foldery.ZapomnijIndeks(f); Foldery.Problemy.TryRemove(f.Id, out _); Foldery.Zapisz(); Obserwuj(); Foldery.Popchnij(); sigF = null; Odswiez(); } }
        void Przestan(Folder f)
        {
            if (MessageBox.Show(win, "Przestać synchronizować folder „" + f.Nazwa + "” na tym komputerze?\n\nPliki zostają na dysku, pozostałe komputery dalej mają swoje kopie.", "Velivo Schowek", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            lock (Foldery.Zamek) Foldery.Lista.Remove(f); Foldery.Odrzuc(f.Id); Foldery.ZapomnijIndeks(f); Foldery.Zapisz(); Obserwuj(); sigF = null; Odswiez();
        }

        // 📁 nowy folder (makieta-schowek-lustro.html, 1): 🔁 wspólny (w obie strony) albo 🪞 lustro (ten komputer = źródło, wybrane cele)
        void DodajFolder()
        {
            var w = new Window { Title = "Velivo Schowek – nowy folder", SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = win, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), FontSize = 13, ShowInTaskbar = false };
            var sp = new StackPanel { Margin = new Thickness(16), Width = 540 };
            sp.Children.Add(Txt("📁 Nowy folder w Velivo Schowek", 16, Fg, true)); sp.Children.Add(Txt("Wybierz, jak folder ma działać. Możesz to zmienić później (prawy przycisk na folderze).", 12, Dim));
            bool lustro = false; string sciezka = null;
            Border Opcja(string t, string o) { var b = new Border { BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(11, 9, 11, 9), Margin = new Thickness(0, 6, 0, 0), Cursor = Cursors.Hand, Child = new StackPanel { Children = { Txt(t, 13.5, Fg, true), Txt(o, 12, Dim) } } }; sp.Children.Add(b); return b; }
            var oW = Opcja("🔁 Wspólny folder", "Te same pliki na każdym komputerze – zmiany w obie strony.");
            var oL = Opcja("🪞 Lustro (kopia lustrzana)", "Ten komputer to źródło (prawda). Cele są jego dokładną kopią: nowe i zmienione pliki dochodzą same, a to, czego nie ma w źródle, idzie do Kosza celu (30 dni).");
            var karta = new StackPanel(); sp.Children.Add(new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 12, 10), Margin = new Thickness(0, 10, 0, 0), Child = karta });
            Grid Pole(string etykieta, UIElement c) { var g = new Grid { Margin = new Thickness(0, 5, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var l = Txt(etykieta, 12.5, Dim); l.VerticalAlignment = VerticalAlignment.Top; l.Margin = new Thickness(0, 5, 0, 0); g.Children.Add(l); Grid.SetColumn(c as FrameworkElement, 1); g.Children.Add(c); karta.Children.Add(g); return g; }
            var sciezkaT = Txt("(wybierz folder)", 13, Fg); sciezkaT.TextWrapping = TextWrapping.NoWrap; sciezkaT.TextTrimming = TextTrimming.CharacterEllipsis;   // bez TextBox - bez systemowej ramki po najechaniu
            var wyb = Btn("Wybierz…", () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Folder, który ma być na moich komputerach (może mieć już pliki)" }) { if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return; if (Foldery.NiedozwolonyRoot(d.SelectedPath) is string zly) { MessageBox.Show(w, zly.Replace(" (⋯ → Zmień miejsce)", ""), "Velivo Schowek"); return; } sciezka = d.SelectedPath; sciezkaT.Text = sciezka; } });
            wyb.Margin = new Thickness(6, 0, 0, 0); var dp = new DockPanel(); DockPanel.SetDock(wyb, Dock.Right); dp.Children.Add(wyb); dp.Children.Add(new Border { Background = Field, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 4, 6, 4), Child = sciezkaT });
            var pFolder = Pole("Folder", dp);
            var pZr = Pole("Źródło (prawda)", new Border { Background = Field, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 4, 6, 4), Child = Txt("🖥 " + Siec.MojaNazwa + " (ten komputer)", 13) });
            // cele: moje komputery ze stanem słowami; własne pole zaznaczenia (bez szablonu Windows)
            var cele = new StackPanel(); var wybrane = new HashSet<string>();
            foreach (var u in Siec.Urzadzenia.Values.Where(x => x.Id != Siec.MojeId).OrderBy(x => x.Nazwa))
            {
                bool on = (DateTime.UtcNow - u.Widziany).TotalSeconds < 50; var id = u.Id; if (on) wybrane.Add(id);
                var znak = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 8, 0), Child = new TextBlock { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = B(0x01, 0x12, 0x22) } };
                void Rysuj() { bool z = wybrane.Contains(id); znak.Background = z ? B(0x22, 0xB8, 0xD8) : Brushes.Transparent; znak.BorderBrush = z ? B(0x22, 0xB8, 0xD8) : Dim; ((TextBlock)znak.Child).Text = z ? "✓" : ""; }
                Rysuj();
                var opis = Txt(!on ? "wyłączony – dostanie po włączeniu" : u.PrzezInternet ? "teraz poza domem – dostanie przez internet" : "miejsce wybierze na swoim komputerze", 11.5, Dim); opis.HorizontalAlignment = HorizontalAlignment.Right;
                var rz = new DockPanel { Margin = new Thickness(0, 3, 0, 3), Background = Brushes.Transparent, Cursor = Cursors.Hand }; DockPanel.SetDock(znak, Dock.Left); rz.Children.Add(znak); DockPanel.SetDock(opis, Dock.Right); rz.Children.Add(opis); rz.Children.Add(Txt("🖥 " + u.Nazwa, 13));
                rz.MouseLeftButtonUp += (a, e) => { if (!wybrane.Remove(id)) wybrane.Add(id); Rysuj(); };
                rz.MouseEnter += (a, e) => rz.Background = Hover; rz.MouseLeave += (a, e) => rz.Background = Brushes.Transparent;
                cele.Children.Add(rz);
            }
            if (cele.Children.Count == 0) cele.Children.Add(Txt("Nie znam jeszcze innych moich komputerów – sparuj je (⚙ Ustawienia). Lustro dostanie każdy mój komputer.", 12, Dim));
            var pCele = Pole("Cele (kopie)", cele);
            var przyciski = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; sp.Children.Add(przyciski);
            Button utworz = null;
            void Pokaz_() { oL.Background = lustro ? Velivo.VelivoTlo.Zaznaczone : Brushes.Transparent; oL.BorderBrush = lustro ? B(0x6E, 0x61, 0xC9) : Line; oW.Background = !lustro ? Velivo.VelivoTlo.Zaznaczone : Brushes.Transparent; oW.BorderBrush = !lustro ? B(0x6E, 0x61, 0xC9) : Line;
                pZr.Visibility = pCele.Visibility = lustro ? Visibility.Visible : Visibility.Collapsed; ((TextBlock)pFolder.Children[0]).Text = lustro ? "Folder źródła" : "Folder"; if (utworz != null) utworz.Content = lustro ? "🪞 Utwórz lustro" : "📁 Utwórz wspólny folder"; }
            oW.MouseLeftButtonUp += (a, e) => { lustro = false; Pokaz_(); }; oL.MouseLeftButtonUp += (a, e) => { lustro = true; Pokaz_(); };
            foreach (var (o, l_) in new[] { (oW, false), (oL, true) }) { var oo = o; var ll = l_; oo.MouseEnter += (a, e) => { if (lustro != ll) oo.Background = Hover; }; oo.MouseLeave += (a, e) => Pokaz_(); }   // najechanie: kolor Velivo, nie biały Windows
            utworz = Btn("", () =>
            {
                if (sciezka == null) { MessageBox.Show(w, "Najpierw wybierz folder (przycisk „Wybierz…”).", "Velivo Schowek"); return; }
                var f = new Folder { Id = Guid.NewGuid().ToString("N"), Nazwa = Path.GetFileName(sciezka.TrimEnd('\\')), Sciezka = sciezka, ZrodloOd = DateTime.UtcNow.Ticks };
                if (lustro) { f.Zrodlo = Siec.MojeId; f.Cele = wybrane.Count > 0 ? wybrane.ToList() : null; }
                lock (Foldery.Zamek) { if (Foldery.Lista.Any(x => string.Equals(x.Sciezka, f.Sciezka, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show(w, "Ten folder już jest w Velivo Schowek.", "Velivo Schowek"); return; } Foldery.Lista.Add(f); }
                w.Close();
                Foldery.Zapisz(); Obserwuj(); Foldery.Popchnij(); Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie()); Odswiez();
                Dymek(lustro ? "🪞 Lustro „" + f.Nazwa + "” utworzone" : "📁 Folder „" + f.Nazwa + "” jest wspólny", lustro ? "Ten komputer jest źródłem. Na wybranych komputerach pojawi się pytanie, gdzie zapisać kopię." : "Na moich pozostałych komputerach pojawi się pytanie, gdzie go zapisać.");
            }, Accent);
            przyciski.Children.Add(utworz); przyciski.Children.Add(Btn("Anuluj", () => w.Close()));
            Pokaz_(); w.Content = sp; w.ShowDialog();
        }
        static bool JestLustrem(Siec.Urz u, string id) => u.Foldery.Any(x => x["id"] as string == id && x.TryGetValue("z", out var z) && z is string);
        // 📨 folder z innego komputera: miejsce, podsumowanie (nic nie jest usuwane), potem łączenie
        async void Przyjmij(string id, string n, Siec.Urz od)
        {
            var path = WybierzMiejsce(n); if (path == null) return;
            var d0 = od.Foldery.FirstOrDefault(x => x["id"] as string == id); var zr = d0 != null && d0.TryGetValue("z", out var z0) ? z0 as string : null;
            var f = new Folder { Id = id, Nazwa = n, Sciezka = path, Zrodlo = zr, ZrodloOd = d0 != null && d0.TryGetValue("zt", out var zt0) && zt0 != null ? Convert.ToInt64(zt0) : 0 };
            hD.Text = "Liczę, co się stanie…";
            string pods; try { pods = await Task.Run(() => f.Lustro ? Foldery.PodsumowanieLustra(f, od) : Foldery.Podsumowanie(f, od)); } catch (Exception ex) { Foldery.ZapomnijIndeks(f); MessageBox.Show(win, "Nie udało się sprawdzić folderu na " + od.Nazwa + ": " + ex.Message, "Velivo Schowek"); return; }
            if (MessageBox.Show(win, (f.Lustro ? "Lustro „" : "Folder „") + n + "” → " + path + "\n\n" + pods + "\n\n" + (f.Lustro ? "Zrobić tu kopię lustrzaną?" : "Połączyć?"), "Velivo Schowek", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { Foldery.ZapomnijIndeks(f); return; }
            lock (Foldery.Zamek) Foldery.Lista.Add(f); Foldery.Zapisz(); Obserwuj(); Foldery.Popchnij(); Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie()); Odswiez();
        }

        // 📂 miejsce folderu z innego komputera: wybierasz, GDZIE (np. D:\\) - powstaje D:\\<nazwa>; wybrany folder o tej nazwie (z plikami) - zawartość łączona
        string WybierzMiejsce(string n)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Gdzie ma być folder „" + n + "” na tym komputerze? Wybierz miejsce (np. D:\\) – powstanie w nim folder „" + n + "”. Możesz też wskazać istniejący folder o tej nazwie – zawartość zostanie połączona." })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return null;
                var p = d.SelectedPath.TrimEnd('\\'); if (p.Length <= 2) p += "\\";
                if (!string.Equals(Path.GetFileName(p.TrimEnd('\\')), n, StringComparison.OrdinalIgnoreCase)) p = Path.Combine(p, n);
                if (Foldery.NiedozwolonyRoot(p) is string zly) { MessageBox.Show(win, zly, "Velivo Schowek"); return null; }
                Directory.CreateDirectory(p); return p;
            }
        }
        // 🔗 potwierdzenie kodu parowania - na obu komputerach
        void PytajKod(string n, string kod, Action<bool> odp)
        {
            Pokaz();
            var r = MessageBox.Show(win, "Parowanie z komputerem: " + n + "\n\nKod na tym ekranie:   " + kod + "\n\nCzy na " + n + " jest TEN SAM kod?\n\nTak – komputery będą widzieć swoje wspólne foldery i schowek.\nNie – inny kod oznacza obcy komputer w sieci; nic nie przejdzie.", "Velivo Schowek – potwierdź parowanie", MessageBoxButton.YesNo, MessageBoxImage.Question);
            odp(r == MessageBoxResult.Yes);
        }

        // ---------- schowek: lista i szybki wybór ----------
        void ListaSchowka()
        {
            if (schLista == null) return; schLista.Children.Clear(); var q = (szukaj?.Text ?? "").Trim();
            IEnumerable<Wpis_> l = Schowek.Historia.OrderByDescending(x => x.Pin).ThenByDescending(x => x.Czas);
            if (filtr != "all") l = l.Where(x => x.Typ == filtr);
            if (q.Length > 0) l = l.Where(x => (x.Tekst ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
            foreach (var w in l.Take(200)) schLista.Children.Add(Wiersz(w, true));
            if (schLista.Children.Count == 0) schLista.Children.Add(Txt("Pusto – skopiuj coś (Ctrl+C) na tym albo innym moim komputerze.", 12.5, Dim));
        }
        FrameworkElement Wiersz(Wpis_ w, bool pelny, Action po = null)
        {
            var row = new DockPanel { Background = Brushes.Transparent };
            FrameworkElement ic; if (w.Typ == "png") { var im = new Image { Width = 40, Height = 40, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 9, 0) }; try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 80; bi.UriSource = new Uri(Path.Combine(Schowek.ObrazyDir, w.Plik)); bi.EndInit(); im.Source = bi; } catch (Exception) { } ic = im; }
            else ic = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(6), Background = Field, Margin = new Thickness(0, 0, 9, 0), Child = new TextBlock { Text = w.Typ == "plik" ? "📄" : w.Tekst.StartsWith("http") ? "🔗" : "📝", FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
            if (pelny)
            {
                var pin = new TextBlock { Text = w.Pin ? "📌" : "📍", Opacity = w.Pin ? 1 : 0.35, FontSize = 15, Cursor = Cursors.Hand, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = w.Pin ? "Odepnij" : "Przypnij – zostaje na stałe" };
                pin.MouseLeftButtonUp += (a, e) => { e.Handled = true; Schowek.Przypnij(w); }; DockPanel.SetDock(pin, Dock.Right); row.Children.Add(pin);
                var del = new TextBlock { Text = "✕", Foreground = Dim, FontSize = 13, Cursor = Cursors.Hand, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Usuń z historii" };
                del.MouseLeftButtonUp += (a, e) => { e.Handled = true; Schowek.Usun(w); }; DockPanel.SetDock(del, Dock.Right); row.Children.Add(del);
            }
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = Schowek.Krotko(w.Tekst, pelny ? 120 : 45), Foreground = Fg, TextTrimming = TextTrimming.CharacterEllipsis });
            var wiek = DateTime.UtcNow - new DateTime(w.Czas, DateTimeKind.Utc);
            var sub = new TextBlock { FontSize = 11, Foreground = Dim }; sub.Inlines.Add(wiek.TotalMinutes < 1 ? "przed chwilą  " : wiek.TotalHours < 1 ? (int)wiek.TotalMinutes + " min temu  " : wiek.TotalDays < 1 ? (int)wiek.TotalHours + " godz. temu  " : new DateTime(w.Czas, DateTimeKind.Utc).ToLocalTime().ToString("d MMM HH:mm") + "  ");
            sub.Inlines.Add(new System.Windows.Documents.Run(" " + w.Zrodlo + " ") { Background = B(0x22, 0x30, 0x4A), Foreground = Blue }); t.Children.Add(sub);
            row.Children.Add(t);
            var bd = new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 6), Child = row, Cursor = Cursors.Hand, ToolTip = w.Typ == "png" ? "Kliknij – obraz do schowka" : w.Tekst.Length > 400 ? w.Tekst.Substring(0, 400) + "…" : w.Tekst };
            bd.MouseEnter += (a, e) => bd.Background = Hover; bd.MouseLeave += (a, e) => bd.Background = Card;
            bd.MouseLeftButtonUp += (a, e) => { Schowek.DoSchowka(w); if (po != null) po(); else hD.Text = "✓ W schowku – Ctrl+V"; };
            return bd;
        }
        // ⌨ Ctrl+Shift+V: ostatnie wpisy przy kursorze; wybór = do schowka i wklejenie w poprzednim oknie
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        Window szybki;
        void SzybkiWybor()
        {
            szybki?.Close(); var cel = GetForegroundWindow();
            var sp = new StackPanel(); int i = 0;
            var lista = Schowek.Historia.OrderByDescending(x => x.Pin).ThenByDescending(x => x.Czas).Take(9).ToList();
            if (lista.Count == 0) sp.Children.Add(Txt("Historia schowka jest pusta.", 12.5, Dim));
            var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, Width = 320, SizeToContent = SizeToContent.Height,
                Content = new Border { Background = Bg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Child = sp } };
            szybki = w;
            void Wybierz(Wpis_ x) { Schowek.DoSchowka(x); w.Close(); SetForegroundWindow(cel); Thread.Sleep(80); keybd_event(0x11, 0, 0, UIntPtr.Zero); keybd_event(0x56, 0, 0, UIntPtr.Zero); keybd_event(0x56, 0, 2, UIntPtr.Zero); keybd_event(0x11, 0, 2, UIntPtr.Zero); }
            foreach (var x in lista) { var xx = x; var r = Wiersz(x, false, () => Wybierz(xx)); var g = new Grid(); g.Children.Add(r); g.Children.Add(new TextBlock { Text = (++i).ToString(), Foreground = Dim, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 8, 0), IsHitTestVisible = false }); sp.Children.Add(g); }
            w.KeyDown += (a, e) => { if (e.Key == Key.Escape) w.Close(); else if (e.Key >= Key.D1 && e.Key <= Key.D9 && e.Key - Key.D1 < lista.Count) Wybierz(lista[e.Key - Key.D1]); };
            w.Deactivated += (a, e) => { try { w.Close(); } catch (Exception) { } };
            var mp = System.Windows.Forms.Control.MousePosition; var wa = SystemParameters.WorkArea;
            w.Loaded += (a, e) => { var m = PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice; var p = m.Transform(new Point(mp.X, mp.Y)); w.Left = Math.Min(p.X, wa.Right - w.ActualWidth - 8); w.Top = Math.Min(p.Y, wa.Bottom - w.ActualHeight - 8); };
            w.Show(); w.Activate();
        }

        // 🖱 Eksplorator → „wyślij do wspólnego folderu” (osobny krótki proces)
        internal static void Wyslij(string src)
        {
            try
            {
                Foldery.Wczytaj(); List<Folder> l = Foldery.Lista.Where(x => Directory.Exists(x.Sciezka)).ToList();
                if (l.Count == 0) { MessageBox.Show("Nie ma jeszcze wspólnego folderu – otwórz Velivo Schowek i dodaj go.", "Velivo Schowek"); Application.Current.Shutdown(); return; }
                var f = l[0];
                if (l.Count > 1)
                {   // kilka folderów - wybór
                    var sp = new StackPanel { Margin = new Thickness(14) }; sp.Children.Add(Txt("Do którego wspólnego folderu?", 14, null, true)); Folder wyb = null; Window w = null;
                    foreach (var x in l) { var xx = x; sp.Children.Add(Btn("📁 " + x.Nazwa + "   (" + x.Sciezka + ")", () => { wyb = xx; w.Close(); })); }
                    w = new Window { Title = "Velivo Schowek", SizeToContent = SizeToContent.WidthAndHeight, Background = Bg, Content = sp, WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true };
                    w.ShowDialog(); if (wyb == null) { Application.Current.Shutdown(); return; } f = wyb;
                }
                var nazwa = Path.GetFileName(src.TrimEnd('\\')); var dst = Path.Combine(f.Sciezka, nazwa); int i = 2;
                while (File.Exists(dst) || Directory.Exists(dst)) dst = Path.Combine(f.Sciezka, Path.GetFileNameWithoutExtension(nazwa) + " (" + i++ + ")" + Path.GetExtension(nazwa));
                if (Directory.Exists(src)) KopiujFolder(src, dst); else File.Copy(src, dst);
                MessageBox.Show("✓ „" + nazwa + "” jest w folderze „" + f.Nazwa + "” – pójdzie na moje pozostałe komputery.", "Velivo Schowek");
            }
            catch (Exception ex) { MessageBox.Show("Nie udało się skopiować: " + ex.Message, "Velivo Schowek"); }
            Application.Current.Shutdown();
        }
        static void KopiujFolder(string s, string d) { Directory.CreateDirectory(d); foreach (var f in Directory.GetFiles(s)) File.Copy(f, Path.Combine(d, Path.GetFileName(f))); foreach (var k in Directory.GetDirectories(s)) KopiujFolder(k, Path.Combine(d, Path.GetFileName(k))); }
    }
}
