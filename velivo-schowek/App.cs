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

    sealed class Okno
    {
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
        static readonly Brush Bg = B(0x11, 0x14, 0x1C), Card = B(0x1B, 0x21, 0x30), Field = B(0x0F, 0x13, 0x1B), Line = B(0x2A, 0x32, 0x40), Fg = B(0xE8, 0xEB, 0xF0), Dim = B(0x9A, 0xA3, 0xB2),
            Accent = B(0x6A, 0x3B, 0xE0), Hover = B(0x23, 0x2A, 0x37), Ok = B(0x86, 0xEF, 0xAC), Bad = B(0xFC, 0xA5, 0xA5), Blue = B(0x9C, 0xC3, 0xFF), Warn = B(0xFC, 0xD3, 0x4D);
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
            Foldery.Dymek = (t, d) => win.Dispatcher.BeginInvoke(new Action(() => { if (Ustawienia.Dymki) Dymek(t, d); }));
            Schowek.Dymek = (t, d) => Dymek(t, d); Schowek.Zmiana = () => win.Dispatcher.BeginInvoke(new Action(ListaSchowka));
            Parowanie.Pytaj = (n, kod, odp) => win.Dispatcher.BeginInvoke(new Action(() => PytajKod(n, kod, odp)));
            Parowanie.Wynik = (t, ok) => win.Dispatcher.BeginInvoke(new Action(() => { Dymek(ok ? "🔗 Parowanie" : "🔗 Parowanie – nie udało się", t); MessageBox.Show(win.IsVisible ? win : null, t, "Velivo Schowek"); }));
            Siec.PoZmianie = (u, f) => Foldery.Popchnij();
            Siec.Start(Foldery.Ogloszenie, c => Foldery.Obsluz(c, Schowek.Przyszlo));
            Foldery.Start(); Obserwuj();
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
            if (++tik % 8 == 0) { tray.Text = Stan().Item1.Length > 60 ? Stan().Item1.Substring(0, 60) : Stan().Item1; if (win.IsVisible) Odswiez();
                foreach (var z in Foldery.Zaproszenia()) if (zgloszone.Add(z.Id)) Dymek("📨 " + z.Od.Nazwa + " udostępnia folder „" + z.Nazwa + "”", "Kliknij, aby wybrać, gdzie ma być na tym komputerze.");   // raz na folder, także przy schowanym oknie
            }   // co 1 s
        }
        int tik;
        // stan słowami (tytuł, opis, kolor)
        (string, string, Brush) Stan()
        {
            if (!Siec.MaKlucz) return ("Velivo Schowek · komputery niesparowane", "Sparuj ten komputer z pozostałymi (przycisk poniżej) – bez tego nic nie przechodzi.", Bad);
            if (Foldery.Wstrzymane) return ("Velivo Schowek · wstrzymane", "Synchronizacja wstrzymana – kliknij „Wznów”.", Dim);
            var tr = Foldery.Trwa.Values.ToList();
            if (tr.Count > 0) { long r = tr.Sum(x => x.Rozmiar), z = tr.Sum(x => x.Zrobione); return ("Synchronizuję – " + tr.Count + (tr.Count == 1 ? " plik" : " pliki") + ", " + Foldery.Wielkosc(r), (r > 0 ? (z * 100 / r) + " %" : "") + " · " + string.Join(", ", tr.Select(x => (x.Wysylam ? "do " : "z ") + x.Kto).Distinct()), Blue); }
            if (!Foldery.Problemy.IsEmpty) return ("Velivo Schowek · wymaga uwagi", Foldery.Problemy.Values.First(), Bad);
            int n = Siec.WSieci.Count(); return ("Velivo Schowek · zsynchronizowane", n == 0 ? "Inne moje komputery: żaden nie jest teraz w sieci." : "Moje komputery w sieci: " + string.Join(", ", Siec.WSieci.Select(u => u.Nazwa)), Ok);
        }

        System.Windows.Forms.ContextMenuStrip Menu()
        {
            var m = new System.Windows.Forms.ContextMenuStrip();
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
            m.Opening += (a, e) => { st.Text = Stan().Item1; ws.Checked = Ustawienia.Wspolny; pa.Text = Foldery.Wstrzymane ? "▶ Wznów synchronizację" : "⏸ Wstrzymaj synchronizację"; au.Checked = Program.Autostart; };
            return m;
        }
        static void Uruchom(string f) { try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception) { } }

        // 💬 dymek przy zegarze w stylu Velivo (6 s; kliknięcie otwiera okno)
        void Dymek(string t1, string t2)
        {
            var sp = new StackPanel(); sp.Children.Add(Txt(t1, 13.5, Fg, true)); sp.Children.Add(Txt(t2, 12, Dim));
            var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, Width = 360, SizeToContent = SizeToContent.Height, ShowActivated = false,
                Content = new Border { Background = B(0x20, 0x25, 0x30), BorderBrush = B(0x33, 0x3B, 0x4A), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(13, 10, 13, 10), Child = sp, Cursor = Cursors.Hand }, Opacity = 0 };
            w.MouseLeftButtonUp += (a, e) => { w.Close(); Pokaz(); };
            w.Loaded += (a, e) => { var wa = SystemParameters.WorkArea; w.Left = wa.Right - w.ActualWidth - 12; w.Top = wa.Bottom - w.ActualHeight - 12; w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200))); };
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
        static Button Btn(string t, Action a, Brush bg = null, string tip = null) { var b = new Button { Content = t, Padding = new Thickness(13, 7, 13, 7), Margin = new Thickness(0, 0, 6, 6), Foreground = Fg, Background = bg ?? Hover, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Template = Szablon(), ToolTip = tip }; b.Click += (s, e) => a(); return b; }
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
            win = new Window { Title = "Velivo Schowek", Width = Math.Min(900, wa.Width - 40), Height = Math.Min(720, wa.Height - 40), MinWidth = 600, MinHeight = 420, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), FontSize = 13 };
            try { using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(Program.ExePath)) win.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); } catch (Exception) { }
            win.Closing += (a, e) => { e.Cancel = true; win.Hide(); };
            var root = new DockPanel { Margin = new Thickness(16) };
            var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            top.Children.Add(Txt("📋 Velivo Schowek – moje komputery razem", 18, null, true));
            top.Children.Add(Txt("Wspólne foldery (te same pliki na każdym moim komputerze) i wspólny schowek (Ctrl+C tu – Ctrl+V tam). Tylko moje sparowane komputery, wszystko szyfrowane. Na razie w sieci domowej.", 12, Dim));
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
            var kg = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -8, 8) }; kStan = Kafel(); kPliki = Kafel(); kDroga = Kafel(); kg.Children.Add(kStan); kg.Children.Add(kPliki); kg.Children.Add(kDroga); top.Children.Add(kg);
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
            btn.Children.Add(Btn("🗑 Kosz (30 dni)", () => { Directory.CreateDirectory(Foldery.KoszDir); Uruchom(Foldery.KoszDir); }, null, "Usunięte i poprzednie wersje plików – przywrócisz, przenosząc z powrotem"));
            btn.Children.Add(Btn("⏸ Wstrzymaj / ▶ Wznów", () => { Foldery.Wstrzymane = !Foldery.Wstrzymane; if (!Foldery.Wstrzymane) Foldery.Popchnij(); Odswiez(); }));
            btn.Children.Add(Btn("🔄 Sprawdź teraz", () => { Foldery.Popchnij(); Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie(), true); }));
            var sp = new StackPanel();
            foldery = new StackPanel(); sp.Children.Add(foldery);
            sp.Children.Add(Txt("W drodze i ostatnio", 13, Dim, true)); transfery = new StackPanel(); sp.Children.Add(transfery);
            d.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return d;
        }
        UIElement ZakSchowek()
        {
            var d = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(bar, Dock.Top); d.Children.Add(bar);
            var ch = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(ch, Dock.Right); bar.Children.Add(ch);
            foreach (var (k, n) in new[] { ("all", "Wszystko"), ("t", "Tekst"), ("png", "Obrazy") })
            { var c = new Border { Tag = k, CornerRadius = new CornerRadius(13), Padding = new Thickness(11, 4, 11, 4), Margin = new Thickness(6, 0, 0, 0), Cursor = Cursors.Hand, Background = Hover, Child = Txt(n, 12) }; c.MouseLeftButtonUp += (a, e) => { filtr = k; foreach (Border x in ch.Children) x.Background = (string)x.Tag == filtr ? Accent : Hover; ListaSchowka(); }; ch.Children.Add(c); }
            ((Border)ch.Children[0]).Background = Accent;
            szukaj = new TextBox { Background = Field, Foreground = Fg, CaretBrush = Fg, BorderBrush = Line, Padding = new Thickness(8, 5, 8, 5), ToolTip = "Szukaj w historii" }; szukaj.TextChanged += (a, e) => ListaSchowka(); bar.Children.Add(szukaj);
            var foot = new WrapPanel(); DockPanel.SetDock(foot, Dock.Bottom); d.Children.Add(foot);
            foot.Children.Add(Txt("Kliknij – trafia do schowka (Ctrl+V) · 📌 – zostaje na stałe · Ctrl+Shift+V – szybki wybór przy kursorze   ", 11.5, Dim));
            foot.Children.Add(Btn("🧹 Wyczyść historię (bez przypiętych)", () => { if (MessageBox.Show(win, "Wyczyścić historię schowka na tym komputerze (przypięte zostają)?", "Velivo Schowek", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Schowek.Wyczysc(); }));
            schLista = new StackPanel(); d.Children.Add(new ScrollViewer { Content = schLista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            ListaSchowka(); return d;
        }
        UIElement ZakUstawienia()
        {
            var sp = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            CheckBox Cb(string t, string opis, Func<bool> get, Action<bool> set) { var c = new CheckBox { IsChecked = get(), Foreground = Fg, Margin = new Thickness(0, 6, 0, 0), Content = new StackPanel { Children = { Txt(t, 13), Txt(opis, 11.5, Dim) } } }; c.Click += (a, e) => set(c.IsChecked == true); sp.Children.Add(c); return c; }
            Cb("Wspólny schowek z moimi komputerami", "Ctrl+C tutaj – wpis w historii pozostałych komputerów; obcy nigdy.", () => Ustawienia.Wspolny, v => Ustawienia.Wspolny = v);
            Cb("Od razu w schowku Windows na drugim komputerze", "Wyłączone – wpis tylko w historii, wklejasz z okna albo Ctrl+Shift+V.", () => Ustawienia.OdRazu, v => Ustawienia.OdRazu = v);
            Cb("Obrazy też", "Zrzuty ekranu i skopiowane obrazy (PNG).", () => Ustawienia.Obrazy, v => Ustawienia.Obrazy = v);
            Cb("Dymki przy zegarze", "Zakończona synchronizacja, przyszło ze schowka, konflikt, brak miejsca.", () => Ustawienia.Dymki, v => Ustawienia.Dymki = v);
            Cb("Uruchamiaj z Windows", "Działa w tle przy zegarze.", () => Program.Autostart, v => Program.Autostart = v);
            sp.Children.Add(Txt("\n🔗 Parowanie komputerów", 13.5, Fg, true));
            sp.Children.Add(Txt("Komputery sparowane w Velivo nie potrzebują tego. Bez Velivo albo bez parowania: na komputerze w grupie „Sparuj nowy komputer”, na nowym „Dołącz” – i potwierdź ten sam kod na obu.", 11.5, Dim));
            var pw = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            pw.Children.Add(Btn("🔗 Sparuj nowy komputer", () => { Parowanie.Otworz(); MessageBox.Show(win, "Parowanie otwarte na 3 minuty – na nowym komputerze kliknij „➕ Dołącz do moich komputerów” i potwierdź kod na obu.", "Velivo Schowek"); }));
            pw.Children.Add(Btn("➕ Dołącz do moich komputerów", () => Parowanie.Dolacz(), Accent)); sp.Children.Add(pw);
            sp.Children.Add(Txt("\nHasła z menedżerów haseł są pomijane (Windows je oznacza) – nie trafiają do historii ani do innych komputerów.", 11.5, Dim));
            sp.Children.Add(Txt("Dziennik: " + Path.Combine(Log.Dir, "dziennik.log"), 11.5, Dim));
            return new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        void Odswiez()
        {
            var (t, d, c) = Stan(); hT.Text = t; hT.Foreground = c; hD.Text = d; Kafelki();
            var tr = Foldery.Trwa.Values.ToList(); long r = tr.Sum(x => x.Rozmiar), z = tr.Sum(x => x.Zrobione);
            kolko.Visibility = tr.Count > 0 ? Visibility.Visible : Visibility.Collapsed; pasekTlo.Visibility = tr.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            pasek.Width = r > 0 ? Math.Max(8, pasekTlo.ActualWidth * z / r) : 0;
            // urządzenia
            urz.Children.Clear();
            urz.Children.Add(Chip("💻 " + Siec.MojaNazwa + " (ten)", Siec.MaKlucz ? "✓ działa" : "niesparowany", Siec.MaKlucz ? Ok : Bad));
            foreach (var u in Siec.Urzadzenia.Values.OrderBy(x => x.Nazwa))
            {
                bool on = (DateTime.UtcNow - u.Widziany).TotalSeconds < 50; var tu = tr.Where(x => x.Kto == u.Nazwa).ToList();
                urz.Children.Add(Chip("🖥 " + u.Nazwa, !on ? "wyłączony – dostanie zmiany po włączeniu" : tu.Count > 0 ? (tu[0].Wysylam ? "⬇ pobiera " : "⬆ wysyła ") + (tu.Sum(x => x.Rozmiar) > 0 ? tu.Sum(x => x.Zrobione) * 100 / tu.Sum(x => x.Rozmiar) : 0) + " %" : "✓ w sieci", on ? (tu.Count > 0 ? Blue : Ok) : Dim, on ? 1 : 0.6));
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
                row.Children.Add(bp); row.Children.Add(Txt("📨 " + od.Nazwa + " udostępnia folder „" + n + "”", 13, Warn, true));
                zapr.Children.Add(new Border { Background = B(0x1D, 0x1A, 0x10), BorderBrush = B(0x5A, 0x4A, 0x1A), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 2), Margin = new Thickness(0, 0, 0, 6), Child = row });
            }
            }
            // foldery
            List<Folder> fl; lock (Foldery.Zamek) fl = Foldery.Lista.ToList();
            var sF = string.Join("|", fl.Select(f => { Foldery.Problemy.TryGetValue(f.Id, out var a1); Foldery.Problemy.TryGetValue("miejsce|" + f.Id, out var a2); a2 += string.Concat(Foldery.Problemy.Where(kv => kv.Key.StartsWith("pol|" + f.Id + "|")).Select(kv => kv.Value)); var i1 = Foldery.Indeks(f); int c1; lock (Foldery.Zamek) c1 = i1.Count; return f.Id + f.Sciezka + f.Wstrzymany + a1 + a2 + c1 + tr.Count(x => x.Folder == f.Nazwa) + string.Join(",", Siec.WSieci.Where(u => u.Foldery.Any(y => y["id"] as string == f.Id)).Select(u => u.Nazwa)); })) + zapr.Children.Count;
            if (sF != sigF) { sigF = sF; foldery.Children.Clear();
            if (fl.Count == 0 && zapr.Children.Count == 0) foldery.Children.Add(Txt("Nie ma jeszcze wspólnego folderu. Kliknij „➕ Dodaj wspólny folder…” – może to być folder, który już ma pliki.", 12.5, Dim));
            foreach (var f in fl)
            {
                var idx = Foldery.Indeks(f); int n; long b; lock (Foldery.Zamek) { n = idx.Values.Count(x => !x.D); b = idx.Values.Where(x => !x.D).Sum(x => x.S); }
                var kto = Siec.WSieci.Where(u => u.Foldery.Any(y => y["id"] as string == f.Id)).Select(u => u.Nazwa).ToList();
                var tf = tr.Where(x => x.Folder == f.Nazwa).ToList(); Foldery.Problemy.TryGetValue(f.Id, out var pr); Foldery.Problemy.TryGetValue("miejsce|" + f.Id, out var pm);
                if (pr == null) pr = Foldery.Problemy.Where(kv => kv.Key.StartsWith("pol|" + f.Id + "|")).Select(kv => kv.Value).FirstOrDefault();
                var row = new DockPanel(); var bp = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(bp, Dock.Right);
                bp.Children.Add(Btn("📂 Otwórz", () => Uruchom(f.Sciezka)));
                var wiecej = Btn("⋯", () => { }); wiecej.Click += (a, e) => MenuFolderu(f, wiecej); bp.Children.Add(wiecej);
                row.Children.Add(bp);
                var tx = new StackPanel(); tx.Children.Add(Txt("📁 " + f.Nazwa + "   " + n + " plików · " + Foldery.Wielkosc(b), 13.5, Fg, true));
                tx.Children.Add(Txt(f.Sciezka + " · " + (kto.Count > 0 ? "razem z: " + string.Join(", ", kto) : "inne komputery z tym folderem – teraz poza siecią"), 11.5, Dim));
                var stan = f.Wstrzymany ? ("⏸ wstrzymany", Dim) : pr != null ? ("⚠ " + pr, Bad) : pm != null ? ("💽 " + pm, Bad) : tf.Count > 0 ? ("⇅ synchronizuję " + tf.Count + " plików", Blue) : ("✓ aktualny", Ok);
                tx.Children.Add(Txt(stan.Item1, 12, stan.Item2)); row.Children.Add(tx);
                foldery.Children.Add(new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 2), Margin = new Thickness(0, 0, 0, 6), Child = row });
            }
            }
            // w drodze i ostatnio (bez przycisków - co sekundę)
            transfery.Children.Clear();
            foreach (var x in tr)
            {
                var g = new DockPanel { Margin = new Thickness(0, 4, 0, 0) }; var pct = x.Rozmiar > 0 ? x.Zrobione * 100 / x.Rozmiar : 0;
                var pr2 = Txt((x.Wysylam ? "⬆ do " : "⬇ z ") + x.Kto + " · " + pct + " % · " + Foldery.Wielkosc(x.Zrobione) + " z " + Foldery.Wielkosc(x.Rozmiar), 12, Blue); DockPanel.SetDock(pr2, Dock.Right); g.Children.Add(pr2);
                g.Children.Add(Txt("📦 " + x.P, 12.5)); transfery.Children.Add(new Border { Background = Card, CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 6, 10, 6), Child = g });
            }
            foreach (var e in Foldery.Ostatnie.Reverse().Take(12)) transfery.Children.Add(Txt(e, 12, Dim));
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
            if (tr.Count == 0) KafelTxt(kDroga, "Nic w drodze", Dim, Foldery.Ostatnie.Count > 0 ? "ostatnio: " + Foldery.Ostatnie.Reverse().First() : "pliki i schowek przesyłane od razu po zmianie");
            else { var eta = predkosc > 1 ? TimeSpan.FromSeconds((r2 - z) / predkosc) : TimeSpan.Zero; KafelTxt(kDroga, tr.Count + " w drodze", Blue, Foldery.Wielkosc(r2 - z) + " zostało · " + (predkosc > 1 ? Foldery.Wielkosc((long)predkosc) + "/s · ok. " + (eta.TotalMinutes >= 1 ? (int)eta.TotalMinutes + " min" : (int)eta.TotalSeconds + " s") : "liczę prędkość…")); }
        }
        static Border Chip(string t, string d, Brush c, double op = 1) => new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 8, 0), Opacity = op, Child = new StackPanel { Children = { Txt(t, 12.5), Txt(d, 11, c) } } };

        void MenuFolderu(Folder f, Button b)
        {
            var cm = new ContextMenu { PlacementTarget = b };
            void Mi(string h, Action a) { var i = new MenuItem { Header = h }; i.Click += (o, e) => a(); cm.Items.Add(i); }
            Mi(f.Wstrzymany ? "▶ Wznów ten folder" : "⏸ Wstrzymaj ten folder", () => { f.Wstrzymany = !f.Wstrzymany; Foldery.Zapisz(); Foldery.Popchnij(); Odswiez(); });
            Mi("📂 Zmień miejsce na tym komputerze…", () =>
            {
                var p = WybierzMiejsce(f.Nazwa); if (p != null) { f.Sciezka = p; Foldery.ZapomnijIndeks(f); Foldery.Problemy.TryRemove(f.Id, out _); Foldery.Zapisz(); Obserwuj(); Foldery.Popchnij(); sigF = null; Odswiez(); }
            });
            Mi("✕ Przestań udostępniać (pliki zostają)", () =>
            {
                if (MessageBox.Show(win, "Przestać synchronizować folder „" + f.Nazwa + "” na tym komputerze?\n\nPliki zostają na dysku, pozostałe komputery dalej mają swoje kopie.", "Velivo Schowek", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                lock (Foldery.Zamek) Foldery.Lista.Remove(f); Foldery.Odrzuc(f.Id); Foldery.ZapomnijIndeks(f); Foldery.Zapisz(); Obserwuj(); Odswiez();
            });
            cm.IsOpen = true;
        }

        void DodajFolder()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Folder, który ma być taki sam na moich komputerach (może mieć już pliki)" })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                if (Foldery.NiedozwolonyRoot(d.SelectedPath) is string zly) { MessageBox.Show(win, zly.Replace(" (⋯ → Zmień miejsce)", ""), "Velivo Schowek"); return; }
                var f = new Folder { Id = Guid.NewGuid().ToString("N"), Nazwa = Path.GetFileName(d.SelectedPath.TrimEnd('\\')), Sciezka = d.SelectedPath };
                lock (Foldery.Zamek) { if (Foldery.Lista.Any(x => string.Equals(x.Sciezka, f.Sciezka, StringComparison.OrdinalIgnoreCase))) return; Foldery.Lista.Add(f); }
                Foldery.Zapisz(); Obserwuj(); Foldery.Popchnij(); Siec.Ogloszenie("jestem", null, Foldery.Ogloszenie()); Odswiez();
                Dymek("📁 Folder „" + f.Nazwa + "” jest wspólny", "Na moich pozostałych komputerach pojawi się pytanie, gdzie go zapisać.");
            }
        }
        // 📨 folder z innego komputera: miejsce, podsumowanie (nic nie jest usuwane), potem łączenie
        async void Przyjmij(string id, string n, Siec.Urz od)
        {
            var path = WybierzMiejsce(n); if (path == null) return;
            var f = new Folder { Id = id, Nazwa = n, Sciezka = path };
            hD.Text = "Liczę, co się stanie…";
            string pods; try { pods = await Task.Run(() => Foldery.Podsumowanie(f, od)); } catch (Exception ex) { Foldery.ZapomnijIndeks(f); MessageBox.Show(win, "Nie udało się sprawdzić folderu na " + od.Nazwa + ": " + ex.Message, "Velivo Schowek"); return; }
            if (MessageBox.Show(win, "Folder „" + n + "” → " + path + "\n\n" + pods + "\n\nPołączyć?", "Velivo Schowek", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) { Foldery.ZapomnijIndeks(f); return; }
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
            else ic = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(6), Background = Field, Margin = new Thickness(0, 0, 9, 0), Child = new TextBlock { Text = w.Tekst.StartsWith("http") ? "🔗" : "📝", FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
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
                Content = new Border { Background = B(0x14, 0x18, 0x21), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Child = sp } };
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
                if (Directory.Exists(src)) Kopiuj(src, dst); else File.Copy(src, dst);
                MessageBox.Show("✓ „" + nazwa + "” jest w folderze „" + f.Nazwa + "” – pójdzie na moje pozostałe komputery.", "Velivo Schowek");
            }
            catch (Exception ex) { MessageBox.Show("Nie udało się skopiować: " + ex.Message, "Velivo Schowek"); }
            Application.Current.Shutdown();
        }
        static void Kopiuj(string s, string d) { Directory.CreateDirectory(d); foreach (var f in Directory.GetFiles(s)) File.Copy(f, Path.Combine(d, Path.GetFileName(f))); foreach (var k in Directory.GetDirectories(s)) Kopiuj(k, Path.Combine(d, Path.GetFileName(k))); }
    }
}
