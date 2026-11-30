using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VelivoFirewall
{
    // 🛡 Velivo Firewall (makieta dokumentacja/makieta-firewall.html): dostęp programów do internetu - lista programów, blokada jednym kliknięciem,
    // menu po prawym przycisku (z Shift) na .exe / skrócie / folderze. Zmiany w zaporze wymagają administratora: zadanie „Velivo Firewall” uruchamia program
    // przy logowaniu z najwyższymi uprawnieniami (jedno „Tak”), bez niego Windows pyta przy każdej zmianie.
    static class Program
    {
        internal static readonly string ExePath = System.Reflection.Assembly.GetEntryAssembly().Location;
        internal const string Zad = "Velivo Firewall";
        static string Kolejka => Path.Combine(Zapora.Dir, "polecenia");
        [STAThread]
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (o, e) => { try { Directory.CreateDirectory(Zapora.Dir); File.AppendAllText(Path.Combine(Zapora.Dir, "bledy.txt"), DateTime.Now + " " + e.ExceptionObject + Environment.NewLine + Environment.NewLine); } catch (Exception) { } };
            if (args.Length >= 2 && args[0] == "--wykonaj") { Environment.Exit(Wykonaj(args[1])); return; }   // proces z uprawnieniami administratora: plik z listą
            if (args.Contains("--zadanie")) { Zadanie(); return; }
            if (args.Contains("--przywroc")) { Przywroc(); return; }   // deinstalator: blokady Velivo usuwane (stare „BLOCKED_*” zostają)
            // 🖱 menu po prawym przycisku: polecenie do kolejki - wykonuje je działający program (z uprawnieniami: bez pytania Windows)
            if (args.Length >= 2 && (args[0] == "--blokuj" || args[0] == "--odblokuj"))
            {
                try { Directory.CreateDirectory(Kolejka); File.WriteAllLines(Path.Combine(Kolejka, DateTime.UtcNow.Ticks + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".txt"), new[] { args[0] == "--blokuj" ? "z" : "o", args[1] }); } catch (Exception) { return; }
                if (Dziala()) { Sygnal(@"Local\VelivoFirewall.Polecenie"); return; }
                args = new[] { "--zasobnik" };   // program nie działa - startuje w zasobniku i przy starcie wykona kolejkę
            }
            // zadanie z uprawnieniami istnieje, a ta kopia ruszyła bez nich (skrót, Centrum, menu) - uruchamiam zadanie i daję znak
            if (!Zapora.Admin() && ZadanieJest())
                try
                {
                    using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/run /tn \"" + Zad + "\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(5000);
                    for (int i = 0; i < 20; i++)
                    {
                        Thread.Sleep(500);
                        if (Dziala()) { Thread.Sleep(800); if (!args.Contains("--zasobnik")) Sygnal(@"Local\VelivoFirewall.Pokaz"); else Sygnal(@"Local\VelivoFirewall.Polecenie"); return; }
                    }
                }
                catch (Exception) { }
            var ms = new System.Security.AccessControl.MutexSecurity();
            ms.AddAccessRule(new System.Security.AccessControl.MutexAccessRule(new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.AuthenticatedUserSid, null), System.Security.AccessControl.MutexRights.Synchronize, System.Security.AccessControl.AccessControlType.Allow));
            ms.AddAccessRule(new System.Security.AccessControl.MutexAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, System.Security.AccessControl.MutexRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            Mutex one0; bool first;
            try { one0 = new Mutex(true, @"Local\VelivoFirewall", out first, ms); } catch (UnauthorizedAccessException) { Sygnal(@"Local\VelivoFirewall.Pokaz"); return; }
            using (var one = one0)
            {
                if (!first) { Sygnal(args.Contains("--zasobnik") ? @"Local\VelivoFirewall.Polecenie" : @"Local\VelivoFirewall.Pokaz"); return; }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var o = new Okno(args.Contains("--zasobnik"));
                app.Startup += (s, e) => o.Start();
                app.Run();
            }
        }
        static bool Dziala() { try { bool j = Mutex.TryOpenExisting(@"Local\VelivoFirewall", out var m); m?.Dispose(); return j; } catch (UnauthorizedAccessException) { return true; } }
        static void Sygnal(string n) { try { using (var ev = EventWaitHandle.OpenExisting(n)) ev.Set(); } catch (Exception) { } }
        // znak dla kopii z uprawnieniami administratora - dostęp także dla zwykłej kopii (skrót, menu po prawym przycisku)
        internal static EventWaitHandle Zdarzenie(string n)
        {
            var es = new System.Security.AccessControl.EventWaitHandleSecurity();
            es.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.AuthenticatedUserSid, null), System.Security.AccessControl.EventWaitHandleRights.Modify | System.Security.AccessControl.EventWaitHandleRights.Synchronize, System.Security.AccessControl.AccessControlType.Allow));
            es.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, System.Security.AccessControl.EventWaitHandleRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            return new EventWaitHandle(false, EventResetMode.AutoReset, n, out _, es);
        }
        // polecenia z kolejki (najstarsze najpierw): (blokuj?, ścieżka)
        internal static List<(bool Z, string P)> Pobierz()
        {
            var l = new List<(bool, string)>();
            try
            {
                foreach (var f in Directory.GetFiles(Kolejka, "*.txt").OrderBy(x => x))
                {
                    try { var t = File.ReadAllLines(f); if (t.Length >= 2) l.Add((t[0] == "z", t[1])); } catch (Exception) { }
                    try { File.Delete(f); } catch (Exception) { }
                }
            }
            catch (Exception) { }
            return l;
        }

        // zmiana w zaporze: z uprawnieniami od razu, bez nich - ten sam program jako administrator (jedno okno Windows na całą zmianę)
        internal static string Zmien(List<string> sciezki, bool blokuj, out int ok)
        {
            ok = 0; if (sciezki.Count == 0) return null;
            if (Zapora.Admin()) { ok = Wykonaj(sciezki, blokuj, out var bl); return bl; }
            var f = Path.Combine(Path.GetTempPath(), "velivo-firewall-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllLines(f, new[] { blokuj ? "z" : "o" }.Concat(sciezki));
                using (var p = Process.Start(new ProcessStartInfo(ExePath, "--wykonaj \"" + f + "\"") { UseShellExecute = true, Verb = "runas" }))
                {
                    p.WaitForExit(120000);
                    if (!p.HasExited) return "Zmiana trwa za długo – sprawdź stan za chwilę.";
                    int bledy = Math.Min(p.ExitCode, sciezki.Count); ok = sciezki.Count - bledy;
                    return bledy == 0 ? null : bledy + " z " + sciezki.Count + " nie udało się zmienić.";
                }
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return "Bez zgody administratora nic nie zmieniono."; }
            catch (Exception ex) { return "Nie udało się: " + ex.Message; }
            finally { try { File.Delete(f); } catch (Exception) { } }
        }
        static int Wykonaj(string plik)
        {
            try { var t = File.ReadAllLines(plik); var l = t.Skip(1).Where(x => x.Trim().Length > 0).ToList(); return l.Count - Wykonaj(l, t[0] == "z", out _); } catch (Exception) { return 999; }   // kod wyjścia = liczba nieudanych
        }
        static int Wykonaj(List<string> sciezki, bool blokuj, out string blad)
        {
            blad = null; int ok = 0;
            Dictionary<string, Zapora.Bl> jest;
            try { jest = Zapora.Blokady(); } catch (Exception ex) { blad = "Zapora Windows nie odpowiada: " + ex.GetBaseException().Message; return 0; }
            var zap = Zapora.Zapisane();
            foreach (var p in sciezki)
            {
                try { if (blokuj) Zapora.Zablokuj(p, jest); else Zapora.Odblokuj(p, jest); ok++; if (blokuj) zap.Add(p); else zap.RemoveWhere(x => Zapora.Norm(x) == Zapora.Norm(p)); }
                catch (Exception ex) { blad = ex.GetBaseException().Message; }
            }
            Zapora.Zapisz(zap);
            // wynik z zapory, nie z braku wyjątku: liczą się tylko programy, które teraz naprawdę są (nie)zablokowane
            try { var po = Zapora.Blokady(); ok = sciezki.Count(p => (po.TryGetValue(Zapora.Norm(p), out var b) && b.Blokuje) == blokuj); } catch (Exception) { }
            if (ok < sciezki.Count) blad = (sciezki.Count - ok) + " z " + sciezki.Count + " nie udało się zmienić" + (blad != null ? " (" + blad + ")" : "") + ".";
            return ok;
        }
        static void Przywroc()
        {
            if (!Zapora.Admin()) { try { Process.Start(new ProcessStartInfo(ExePath, "--przywroc") { UseShellExecute = true, Verb = "runas" })?.WaitForExit(60000); } catch (Exception) { } return; }
            try { var jest = Zapora.Blokady(); var l = jest.Where(kv => kv.Value.Nazwy.Any(n => !n.StartsWith("BLOCKED_"))).Select(kv => kv.Key).ToList(); foreach (var p in l) { var b = new Zapora.Bl(); b.Nazwy.AddRange(jest[p].Nazwy.Where(n => !n.StartsWith("BLOCKED_"))); Zapora.Odblokuj(p, new Dictionary<string, Zapora.Bl> { [p] = b }); } } catch (Exception) { }
        }

        // 🔑 zadanie przy logowaniu z najwyższymi uprawnieniami - zmiany bez pytania Windows (jak w Velivo Procesor)
        static void Zadanie()
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/create /tn \"" + Zad + "\" /tr \"\\\"" + ExePath + "\\\" --zasobnik\" /sc onlogon /rl highest /f") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(10000);
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) k?.DeleteValue("VelivoFirewall", false);
            }
            catch (Exception) { }
        }
        internal static bool ZadanieJest()
        {
            try { using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/query /tn \"" + Zad + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); return p.ExitCode == 0; } }
            catch (Exception) { return false; }
        }
        internal static Action Zakoncz;
        internal static void ZadanieUtworz()
        {
            try { Process.Start(new ProcessStartInfo(ExePath, "--zadanie") { UseShellExecute = true, Verb = "runas" })?.WaitForExit(15000); } catch (Exception) { return; }
            if (!ZadanieJest()) return;
            try { Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & schtasks /run /tn \"" + Zad + "\"") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception) { }
            Zakoncz?.Invoke();
        }
        internal static bool Autostart
        {
            get => Velivo.StartZWindows.Wlaczony("VelivoFirewall") || ZadanieJest();
            set => Velivo.StartZWindows.Ustaw("VelivoFirewall", value ? "\"" + ExePath + "\" --zasobnik" : null);
        }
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
            Accent = B(0x6A, 0x3B, 0xE0), Hover = Velivo.VelivoTlo.Najechane, Ok = B(0x86, 0xEF, 0xAC), Bad = B(0xFC, 0xA5, 0xA5), RedBg = B(0x99, 0x1B, 0x1B), GreenBg = B(0x14, 0x53, 0x2D),
            PillB = B(0x3B, 0x14, 0x14), PillA = B(0x14, 0x32, 0x1F), Sel = Velivo.VelivoTlo.Zaznaczone, Red = B(0xDC, 0x26, 0x26), Off = B(0x3A, 0x42, 0x52);

        readonly bool ukryty; Window win; System.Windows.Forms.NotifyIcon tray;
        List<Program_> programy = new List<Program_>(); Dictionary<string, Zapora.Bl> blokady = new Dictionary<string, Zapora.Bl>();
        readonly Dictionary<string, ImageSource> ikony = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        ListBox lista; TextBox szukaj; TextBlock tStatus; Border kZap, kBlok, kProg; StackPanel chips; Border admin; string filtr = "all", sort = "nazwa"; bool sortMalejaco, zajety;
        static string ListaPlik => Path.Combine(Zapora.Dir, "programy.txt");
        static string RecznePlik => Path.Combine(Zapora.Dir, "reczne.txt");
        static string UkrytePlik => Path.Combine(Zapora.Dir, "ukryte.txt");

        public Okno(bool zasobnik) { ukryty = zasobnik; }

        public void Start()
        {
            // domyślnie start z Windows - raz (wybór z instalatora albo późniejsze wyłączenie zostaje)
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo\Firewall")) if (k.GetValue("autostart-ustawiony") == null) { if (!Program.Autostart) Program.Autostart = true; k.SetValue("autostart-ustawiony", "1"); } } catch (Exception) { }
            Zbuduj();
            tray = new System.Windows.Forms.NotifyIcon { Icon = Ikona(), Visible = true, Text = "Velivo Firewall" };
            tray.MouseClick += (a, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); };
            var m = new System.Windows.Forms.ContextMenuStrip { Renderer = new Ciemne(), BackColor = System.Drawing.Color.FromArgb(43, 43, 43), ForeColor = System.Drawing.Color.FromArgb(232, 235, 240), ShowImageMargin = false, Font = new System.Drawing.Font("Segoe UI", 9.5f) };   // kolory Velivo, nie domyślne podświetlenie Windows
            m.Items.Add("🛡 Pokaż Velivo Firewall", null, (a, e) => Pokaz());
            m.Items.Add("🧱 Otwórz Zaporę Windows", null, (a, e) => Uruchom("wf.msc"));
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            m.Items.Add("Zakończ (blokady zostają w Zaporze Windows)", null, (a, e) => Koniec());
            tray.ContextMenuStrip = m;
            Velivo.CentrumZasobnik.Podlacz(tray);
            Program.Zakoncz = Koniec;
            var ev = Program.Zdarzenie(@"Local\VelivoFirewall.Pokaz");
            new Thread(() => { while (ev.WaitOne()) win.Dispatcher.BeginInvoke(new Action(Pokaz)); }) { IsBackground = true }.Start();
            var evp = Program.Zdarzenie(@"Local\VelivoFirewall.Polecenie");
            new Thread(() => { while (evp.WaitOne()) win.Dispatcher.BeginInvoke(new Action(Polecenia)); }) { IsBackground = true }.Start();
            WczytajListe();
            if (programy.Count == 0 || (DateTime.Now - Skanowano).TotalDays > 7) Skanuj(); else Odswiez();
            Polecenia();
            if (!ukryty) Pokaz();
        }
        void Koniec() { try { tray.Visible = false; tray.Dispose(); } catch (Exception) { } Application.Current.Shutdown(); }
        static void Uruchom(string f, string a = null) { try { Process.Start(new ProcessStartInfo(f, a ?? "") { UseShellExecute = true }); } catch (Exception) { } }
        void Pokaz() { if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Show(); win.Activate(); Odswiez(); }

        static System.Drawing.Icon Ikona() { try { return System.Drawing.Icon.ExtractAssociatedIcon(Program.ExePath); } catch (Exception) { return System.Drawing.SystemIcons.Shield; } }

        // ---------- polecenia z menu po prawym przycisku (kolejka) ----------
        async void Polecenia()
        {
            if (zajety) { var r = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; r.Tick += (a, e) => { r.Stop(); Polecenia(); }; r.Start(); return; }   // trwa inna zmiana - za chwilę
            var l = Program.Pobierz(); if (l.Count == 0) return;
            foreach (var g in l.GroupBy(x => x.Z))
            {
                var sc = g.SelectMany(x => Zapora.Rozwiaz(x.P)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (sc.Count == 0) { Dymek("⚠ Nie znaleziono programu .exe", string.Join(", ", g.Select(x => Path.GetFileName(x.P))), Bad); continue; }
                zajety = true; int ok = 0;
                var err = await Task.Run(() => Program.Zmien(sc, g.Key, out ok)); zajety = false;
                if (g.Key) DodajReczne(sc);
                Odswiez();
                var co = sc.Count == 1 ? Path.GetFileName(sc[0]) : sc.Count + " programów";
                int n = blokady.Count(kv => kv.Value.Blokuje);
                if (err == null) Dymek(g.Key ? "🚫 Zablokowano internet: " + co : "✓ Odblokowano internet: " + co, "Zablokowanych programów: " + n, g.Key ? Bad : Ok);
                else Dymek("⚠ " + co, err, Bad);
            }
        }
        // małe okienko z wynikiem przy zegarze (6 s; kliknięcie otwiera program)
        void Dymek(string t1, string t2, Brush c)
        {
            var sp = new StackPanel(); sp.Children.Add(Txt(t1, 14, c, true)); sp.Children.Add(Txt(t2, 12, Dim));
            var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, Width = 360, SizeToContent = SizeToContent.Height, ShowActivated = false,
                Content = new Border { Background = Bg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Child = sp, Cursor = Cursors.Hand } };
            w.MouseLeftButtonUp += (a, e) => { w.Close(); Pokaz(); };
            w.Loaded += (a, e) => { var wa = SystemParameters.WorkArea; w.Left = wa.Right - w.ActualWidth - 12; w.Top = wa.Bottom - w.ActualHeight - 12; };
            w.Show();
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; t.Tick += (a, e) => { t.Stop(); try { w.Close(); } catch (Exception) { } }; t.Start();
        }

        // ---------- lista programów ----------
        static DateTime Skanowano { get { try { return File.GetLastWriteTime(ListaPlik); } catch (Exception) { return DateTime.MinValue; } } }
        void WczytajListe()
        {
            programy = new List<Program_>();
            try { foreach (var l in File.ReadAllLines(ListaPlik)) { var c = l.Split('\t'); if (c.Length >= 3) programy.Add(new Program_ { Sciezka = c[0], Nazwa = c[1], Zrodlo = c[2] }); } } catch (Exception) { }
        }
        static HashSet<string> Zbior(string f) { try { return new HashSet<string>(File.ReadAllLines(f).Where(x => x.Trim().Length > 0), StringComparer.OrdinalIgnoreCase); } catch (Exception) { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); } }
        static void Zapisz(string f, IEnumerable<string> l) { try { Directory.CreateDirectory(Zapora.Dir); File.WriteAllLines(f, l); } catch (Exception) { } }
        void DodajReczne(IEnumerable<string> sc) { var r = Zbior(RecznePlik); var u = Zbior(UkrytePlik); foreach (var p in sc) { r.Add(p); u.Remove(p); } Zapisz(RecznePlik, r); Zapisz(UkrytePlik, u); }

        void Skanuj()
        {
            if (zajety) return; zajety = true; tStatus.Foreground = Dim; tStatus.Text = "Szukam programów na komputerze…";
            var t = new Thread(() =>
            {
                List<Program_> l = null; string err = null;
                try { l = Skan.Wszystkie(s => win.Dispatcher.BeginInvoke(new Action(() => tStatus.Text = "Szukam programów: " + s))); } catch (Exception ex) { err = ex.Message; }
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    zajety = false;
                    if (l != null) { programy = l; Zapisz(ListaPlik, l.Select(p => p.Sciezka + "\t" + p.Nazwa.Replace('\t', ' ') + "\t" + p.Zrodlo)); }
                    Odswiez(); tStatus.Foreground = err == null ? Ok : Bad; tStatus.Text = err == null ? "✓ Znaleziono " + programy.Count + " programów." : "Nie udało się przeszukać: " + err;
                }));
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); t.Start();   // skróty .lnk (WScript.Shell)
        }

        sealed class Wiersz { public string Sciezka, Nazwa, Zrodlo; public bool Zabl, Stara; }
        List<Wiersz> Wiersze()
        {
            var ukr = Zbior(UkrytePlik);
            var d = new Dictionary<string, Wiersz>();
            foreach (var p in programy) if (!ukr.Contains(p.Sciezka)) d[Zapora.Norm(p.Sciezka)] = new Wiersz { Sciezka = p.Sciezka, Nazwa = p.Nazwa, Zrodlo = p.Zrodlo };
            foreach (var p in Zbior(RecznePlik)) { var k = Zapora.Norm(p); if (!d.ContainsKey(k) && File.Exists(p)) d[k] = new Wiersz { Sciezka = p, Nazwa = Skan.Opis(p, null), Zrodlo = "dodany ręcznie" }; }
            foreach (var kv in blokady)   // każda blokada widoczna, także programu spoza listy
            {
                if (!d.TryGetValue(kv.Key, out var w)) { var sp = kv.Value.Sciezka; d[kv.Key] = w = new Wiersz { Sciezka = sp, Nazwa = File.Exists(sp) ? Skan.Opis(sp, null) : Path.GetFileName(sp) + " (pliku już nie ma)", Zrodlo = "blokada w zaporze" }; }
                w.Zabl = kv.Value.Blokuje; w.Stara = kv.Value.Nazwy.Any(n => n.StartsWith("BLOCKED_"));
            }
            return d.Values.ToList();
        }

        // stan z zapory (w tle - setki reguł), potem lista
        void Odswiez()
        {
            Task.Run(() => { try { return (Zapora.Blokady(), Zapora.Stan(), (string)null); } catch (Exception ex) { return (new Dictionary<string, Zapora.Bl>(), Zapora.Stan(), ex.GetBaseException().Message); } })
                .ContinueWith(t => win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    blokady = t.Result.Item1; var st = t.Result.Item2;
                    Kafel(kZap, st.Dziala ? "Włączona" : "Nie działa", st.Dziala ? Ok : Bad, st.Opis);
                    int n = blokady.Count(kv => kv.Value.Blokuje);
                    var zn = Zapora.Zapisane().Where(p => File.Exists(p) && !(blokady.TryGetValue(Zapora.Norm(p), out var b) && b.Blokuje)).ToList();
                    if (zn.Count > 0) Kafel(kBlok, n + " · " + zn.Count + " zniknęło", Bad, "zniknęły blokady (reset zapory, nowy komputer, zmiana poza Velivo) – kliknij, aby zablokować znowu", () => Zmien(zn, true));
                    else Kafel(kBlok, n.ToString(), n > 0 ? Bad : Dim, "zablokowanych programów");
                    Kafel(kProg, Wiersze().Count.ToString(), Fg, "programów na liście" + (Skanowano > DateTime.MinValue.AddYears(1) ? " · szukano " + Kiedy(Skanowano) : ""));
                    admin.Visibility = Zapora.Admin() ? Visibility.Collapsed : Visibility.Visible;
                    Lista();
                    if (t.Result.Item3 != null) { tStatus.Foreground = Bad; tStatus.Text = "Zapora Windows nie odpowiada: " + t.Result.Item3; }
                })));
        }
        static string Kiedy(DateTime d) { var x = DateTime.Now - d; return x.TotalHours < 1 ? "przed chwilą" : x.TotalDays < 1 ? (int)x.TotalHours + " godz. temu" : (int)x.TotalDays + " dni temu"; }

        void Lista()
        {
            if (lista == null) return;
            var q = (szukaj.Text ?? "").Trim();
            IEnumerable<Wiersz> w = Wiersze();
            if (filtr == "z") w = w.Where(x => x.Zabl); else if (filtr == "i") w = w.Where(x => !x.Zabl);
            if (q.Length > 0) w = w.Where(x => (x.Nazwa + " " + x.Sciezka).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
            Func<Wiersz, string> klucz = sort == "plik" ? (x => Path.GetFileName(x.Sciezka)) : sort == "stan" ? (x => (x.Zabl ? "0" : "1") + x.Nazwa) : sort == "sciezka" ? (x => x.Sciezka) : (Func<Wiersz, string>)(x => x.Nazwa);
            w = sortMalejaco ? w.OrderByDescending(klucz, StringComparer.CurrentCultureIgnoreCase) : w.OrderBy(klucz, StringComparer.CurrentCultureIgnoreCase);
            var zazn = new HashSet<string>(lista.SelectedItems.OfType<ListBoxItem>().Select(i => i.Tag as string));
            lista.Items.Clear();
            foreach (var x in w)
            {
                var it = new ListBoxItem { Content = Rzad(x), Tag = x.Sciezka };
                lista.Items.Add(it); if (zazn.Contains(x.Sciezka)) it.IsSelected = true;
            }
            foreach (var c in chips.Children.OfType<Border>()) c.Background = (string)c.Tag == filtr ? Accent : Hover;
            Ikony();
        }

        static Grid Kolumny()
        {
            var g = new Grid();
            foreach (var wd in new[] { new GridLength(56), new GridLength(2.2, GridUnitType.Star), new GridLength(1.4, GridUnitType.Star), new GridLength(130), new GridLength(3, GridUnitType.Star) })
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = wd });
            return g;
        }
        static void Kol(Grid g, UIElement e, int c) { Grid.SetColumn(e, c); g.Children.Add(e); }
        FrameworkElement Rzad(Wiersz x)
        {
            var g = Kolumny(); g.Margin = new Thickness(0, 5, 0, 5);
            var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.White, HorizontalAlignment = x.Zabl ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(2, 0, 2, 0) };
            var sw = new Border { Width = 34, Height = 18, CornerRadius = new CornerRadius(9), Background = x.Zabl ? Red : Off, Child = knob, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = x.Zabl ? "Kliknij – przywróć internet temu programowi" : "Kliknij – zablokuj internet temu programowi" };
            sw.MouseLeftButtonDown += (a, e) => e.Handled = true;
            sw.MouseLeftButtonUp += (a, e) => { e.Handled = true; Zmien(new List<string> { x.Sciezka }, !x.Zabl); };
            Kol(g, sw, 0);
            var nm = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var img = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 7, 0), Tag = x.Sciezka }; if (ikony.TryGetValue(x.Sciezka, out var ic)) img.Source = ic;
            nm.Children.Add(img);
            var tn = new TextBlock { Foreground = Fg, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }; tn.Inlines.Add(new System.Windows.Documents.Run(x.Nazwa));
            if (x.Zrodlo == "dodany ręcznie" || x.Stara) tn.Inlines.Add(new System.Windows.Documents.Run(x.Stara ? "  (stary skrypt)" : "  (dodany ręcznie)") { Foreground = Dim, FontSize = 11 });
            nm.Children.Add(tn); nm.ToolTip = x.Nazwa + "\nSkąd na liście: " + x.Zrodlo + (x.Stara ? "\nBlokada z dawnego skryptu FirewallManager (reguła BLOCKED_…) – działa tak samo; odblokowanie usuwa ją." : "");
            Kol(g, nm, 1);
            Kol(g, new TextBlock { Text = Path.GetFileName(x.Sciezka), Foreground = Fg, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }, 2);
            var pill = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 2, 9, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Background = x.Zabl ? PillB : PillA,
                Child = new TextBlock { Text = x.Zabl ? "🚫 bez internetu" : "✓ ma internet", Foreground = x.Zabl ? Bad : Ok, FontSize = 11.5, FontWeight = FontWeights.SemiBold } };
            Kol(g, pill, 3);
            Kol(g, new TextBlock { Text = Path.GetDirectoryName(x.Sciezka) + "\\", Foreground = Dim, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, ToolTip = x.Sciezka }, 4);
            // prawy przycisk: folder, ścieżka, usuń z listy
            var cm = Menu_();
            void Mi(string h, Action a) { var i = new MenuItem { Header = h, Style = PozycjaMenu() }; i.Click += (o, e) => a(); cm.Items.Add(i); }
            Mi(x.Zabl ? "✓ Przywróć internet" : "🚫 Zablokuj internet", () => Zmien(new List<string> { x.Sciezka }, !x.Zabl));
            Mi("📂 Otwórz folder programu", () => Uruchom("explorer.exe", "/select,\"" + x.Sciezka + "\""));
            Mi("📋 Kopiuj ścieżkę", () => { try { Clipboard.SetText(x.Sciezka); } catch (Exception) { } });
            if (!x.Zabl) Mi("🙈 Usuń z listy (nie blokuje – tylko chowa)", () => { var u = Zbior(UkrytePlik); u.Add(x.Sciezka); Zapisz(UkrytePlik, u); var r = Zbior(RecznePlik); r.Remove(x.Sciezka); Zapisz(RecznePlik, r); Lista(); });
            g.ContextMenu = cm; g.Background = Brushes.Transparent;
            return g;
        }
        // ikony programów w tle (raz na ścieżkę)
        void Ikony()
        {
            var brak = lista.Items.OfType<ListBoxItem>().Select(i => i.Tag as string).Where(p => !ikony.ContainsKey(p)).ToList();
            if (brak.Count == 0) return;
            Task.Run(() =>
            {
                var w = new Dictionary<string, ImageSource>();
                foreach (var p in brak)
                {
                    ImageSource s = null;
                    try { if (File.Exists(p)) using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(p)) { s = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); } } catch (Exception) { }
                    w[p] = s;
                }
                return w;
            }).ContinueWith(t => win.Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var kv in t.Result) ikony[kv.Key] = kv.Value;
                foreach (var it in lista.Items.OfType<ListBoxItem>()) if (it.Content is Grid g && g.Children[1] is StackPanel sp && sp.Children[0] is Image im && im.Source == null && ikony.TryGetValue((string)it.Tag, out var s)) im.Source = s;
            })));
        }

        async void Zmien(List<string> sc, bool blokuj)
        {
            if (zajety || sc.Count == 0) return; zajety = true;
            tStatus.Foreground = Dim; tStatus.Text = (blokuj ? "Blokuję" : "Przywracam internet") + "… " + (Zapora.Admin() ? "" : "(Windows zapyta o zgodę administratora)");
            int ok = 0; var err = await Task.Run(() => Program.Zmien(sc, blokuj, out ok)); zajety = false;
            var co = sc.Count == 1 ? Path.GetFileName(sc[0]) : sc.Count + " programów";
            tStatus.Foreground = err == null ? Ok : Bad;
            tStatus.Text = err ?? (blokuj ? "✓ Zablokowano internet: " + co : "✓ Przywrócono internet: " + co) + " – stan poniżej odczytany z Zapory Windows.";
            Odswiez();
        }

        // ---------- okno ----------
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
        static TextBlock Txt(string t, double size = 13, Brush c = null, bool bold = false) => new TextBlock { Text = t, FontSize = size, Foreground = c ?? Fg, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        static ControlTemplate Szablon()
        {
            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center); bd.AppendChild(cp);
            t.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hov.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "bd")); t.Triggers.Add(hov);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4)); t.Triggers.Add(off);
            return t;
        }
        static Button Btn(string t, Action a, Brush bg = null, string tip = null)
        {
            var b = new Button { Content = t, Padding = new Thickness(13, 7, 13, 7), Margin = new Thickness(0, 0, 6, 6), Foreground = Fg, Background = bg ?? Hover, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Template = Szablon(), ToolTip = tip };
            b.Click += (s, e) => a(); return b;
        }
        static Border NowyKafel()
        {
            var k = new Border { Background = Card, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 8, 0) };
            k.MouseLeftButtonUp += (a, e) => (k.Tag as Action)?.Invoke(); return k;
        }
        static void Kafel(Border k, string big, Brush c, string small, Action klik = null)
        {
            var sp = new StackPanel(); sp.Children.Add(Txt(big, 18, c, true));
            var t = Txt(small, 11.5, Dim); if (klik != null) t.TextDecorations = TextDecorations.Underline;
            k.Tag = klik; k.Cursor = klik != null ? Cursors.Hand : null;
            sp.Children.Add(t); k.Child = sp;
        }
        List<string> Zaznaczone() => lista.SelectedItems.OfType<ListBoxItem>().Select(i => i.Tag as string).ToList();

        void Zbuduj()
        {
            var wa = SystemParameters.WorkArea;
            win = new Window { Title = "Velivo Firewall", Width = Math.Min(1000, wa.Width - 40), Height = Math.Min(720, wa.Height - 40), MinWidth = 640, MinHeight = 420, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Bg, Foreground = Fg, FontFamily = new FontFamily("Segoe UI"), FontSize = 13 };
            try { win.Icon = Imaging.CreateBitmapSourceFromHIcon(Ikona().Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); } catch (Exception) { }
            win.Closing += (a, e) => { e.Cancel = true; win.Hide(); };   // zamknięcie = do zasobnika (jak inne programy Velivo)
            var dock = new DockPanel { Margin = new Thickness(16) };
            var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); dock.Children.Add(top);
            top.Children.Add(Txt("🛡 Velivo Firewall – dostęp programów do internetu", 18, null, true));
            top.Children.Add(Txt("Lista programów na komputerze i czy mogą łączyć się z internetem. Zablokowany program nie wyśle ani nie odbierze nic przez sieć (reguła Zapory Windows dla tego jednego pliku, oba kierunki). Stan odczytany z Zapory Windows.", 12, Dim));
            admin = new Border { Background = B(0x1D, 0x1A, 0x10), BorderBrush = B(0x5A, 0x4A, 0x1A), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
            var ad = new DockPanel(); var adB = Btn("🔑 Zgódź się raz", Program.ZadanieUtworz, Accent, "Velivo Firewall będzie startować z Windows z uprawnieniami administratora (zadanie Windows) – bez pytania przy każdej zmianie"); adB.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(adB, Dock.Right); ad.Children.Add(adB); ad.Children.Add(Txt("🔑 Zmiany w Zaporze Windows wymagają zgody administratora – teraz Windows zapyta przy każdej zmianie. Jedno „Tak” wystarczy na zawsze.", 12, B(0xE8, 0xD9, 0xA8)));
            admin.Child = ad; top.Children.Add(admin);
            var tiles = new UniformGrid { Columns = 3, Margin = new Thickness(0, 10, -8, 10) }; kZap = NowyKafel(); kBlok = NowyKafel(); kProg = NowyKafel();
            tiles.Children.Add(kZap); tiles.Children.Add(kBlok); tiles.Children.Add(kProg); top.Children.Add(tiles);
            Kafel(kZap, "…", Dim, "sprawdzam Zaporę Windows"); Kafel(kBlok, "…", Dim, "zablokowanych programów"); Kafel(kProg, "…", Dim, "programów na liście");
            // szukanie i filtr
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            chips = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(chips, Dock.Right);
            foreach (var (k, n, tip) in new[] { ("all", "Wszystkie", "Wszystkie programy"), ("z", "🚫 Zablokowane", "Tylko programy bez internetu"), ("i", "✓ Z internetem", "Tylko programy, które mają internet") })
            {
                var c = new Border { Tag = k, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand, Background = Hover, ToolTip = tip, Child = Txt(n, 12), VerticalAlignment = VerticalAlignment.Center };
                c.MouseLeftButtonUp += (a, e) => { filtr = k; Lista(); }; chips.Children.Add(c);
            }
            bar.Children.Add(chips);
            szukaj = new TextBox { Background = Field, Foreground = Fg, CaretBrush = Fg, BorderBrush = Line, Padding = new Thickness(8, 6, 8, 6), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Szukaj programu, pliku albo ścieżki" };
            var hint = Txt("🔍 Szukaj programu, pliku albo ścieżki…", 13, Dim); hint.IsHitTestVisible = false; hint.Margin = new Thickness(11, 7, 0, 0);
            szukaj.TextChanged += (a, e) => { hint.Visibility = szukaj.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Lista(); };
            var sg = new Grid(); sg.Children.Add(szukaj); sg.Children.Add(hint); bar.Children.Add(sg);
            top.Children.Add(bar);
            // przyciski i stan na dole
            var foot = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(foot, Dock.Bottom); dock.Children.Add(foot);
            var btns = new WrapPanel();
            btns.Children.Add(Btn("🚫 Zablokuj zaznaczone", () => Zmien(Zaznaczone(), true), RedBg, "Zaznaczone programy nie będą mieć internetu"));
            btns.Children.Add(Btn("✓ Odblokuj zaznaczone", () => Zmien(Zaznaczone(), false), GreenBg, "Zaznaczone programy znów mają internet"));
            btns.Children.Add(Btn("📁 Zablokuj folder…", ZablokujFolder, null, "Wszystkie programy (.exe) w wybranym folderze i jego podfolderach"));
            btns.Children.Add(Btn("➕ Zablokuj program spoza listy…", DodajPlik, null, "Wybierz plik .exe albo skrót – trafi na listę i zostanie zablokowany (np. program przenośny)"));
            btns.Children.Add(Btn("🔄 Przeskanuj", Skanuj, null, "Szukaj programów od nowa (zainstalowane, menu Start, Program Files)"));
            var wiecej = Btn("⋯ Więcej", () => { }, Accent, "Odblokuj wszystkie, start z Windows, Zapora Windows");
            wiecej.Click += (a, e) => MenuWiecej(wiecej); btns.Children.Add(wiecej);
            foot.Children.Add(btns);
            tStatus = Txt("Kliknij przełącznik albo zaznacz kilka (Ctrl / Shift) i użyj przycisków. Prawy przycisk na wierszu: otwórz folder, kopiuj ścieżkę, usuń z listy.", 12, Dim);
            foot.Children.Add(tStatus);
            // nagłówek kolumn (klik = sortowanie) i lista
            var mid = new DockPanel();
            var head = Kolumny(); head.Margin = new Thickness(8, 0, 8, 4); DockPanel.SetDock(head, Dock.Top);
            int ci = 0;
            foreach (var (n, k) in new[] { ("Blokada", ""), ("Program", "nazwa"), ("Plik", "plik"), ("Stan", "stan"), ("Ścieżka", "sciezka") })
            {
                var h = Txt(n, 12, Dim, true); if (k != "") { h.Cursor = Cursors.Hand; h.ToolTip = "Kliknij – sortuj"; h.MouseLeftButtonUp += (a, e) => { sortMalejaco = sort == k && !sortMalejaco; sort = k; Lista(); }; }
                Kol(head, h, ci++);
            }
            mid.Children.Add(head);
            lista = new ListBox { Background = Card, BorderThickness = new Thickness(0), Foreground = Fg, SelectionMode = SelectionMode.Extended, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            ScrollViewer.SetHorizontalScrollBarVisibility(lista, ScrollBarVisibility.Disabled);
            var st = new Style(typeof(ListBoxItem));
            var tpl = new ControlTemplate(typeof(ListBoxItem));
            var bd = new FrameworkElementFactory(typeof(Border), "bd"); bd.SetValue(Border.PaddingProperty, new Thickness(8, 0, 8, 0)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.BorderBrushProperty, B(0x1D, 0x23, 0x30)); bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); tpl.VisualTree = bd;
            var tSel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; tSel.Setters.Add(new Setter(Border.BackgroundProperty, Sel, "bd")); tpl.Triggers.Add(tSel);
            var tHov = new MultiTrigger(); tHov.Conditions.Add(new Condition(UIElement.IsMouseOverProperty, true)); tHov.Conditions.Add(new Condition(ListBoxItem.IsSelectedProperty, false)); tHov.Setters.Add(new Setter(Border.BackgroundProperty, Hover, "bd")); tpl.Triggers.Add(tHov);
            st.Setters.Add(new Setter(Control.TemplateProperty, tpl)); st.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            lista.ItemContainerStyle = st;
            mid.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = Card, Padding = new Thickness(0, 4, 0, 4), Child = lista });
            dock.Children.Add(mid);
            win.Content = dock;
        }

        void MenuWiecej(Button b)
        {
            var cm = Menu_(); cm.PlacementTarget = b; cm.Placement = PlacementMode.Top;
            void Mi(string h, Action a, bool? chk = null) { var i = new MenuItem { Header = (chk == true ? "✓ " : chk == false ? "    " : "") + h, Style = PozycjaMenu() }; i.Click += (o, e) => a(); cm.Items.Add(i); }
            Mi("✓ Odblokuj WSZYSTKIE programy…", () =>
            {
                var l = blokady.Where(kv => kv.Value.Blokuje).Select(kv => kv.Value.Sciezka).ToList();
                if (l.Count == 0) { tStatus.Foreground = Dim; tStatus.Text = "Nie ma zablokowanych programów."; return; }
                if (MessageBox.Show(win, "Przywrócić internet wszystkim " + l.Count + " zablokowanym programom?", "Velivo Firewall", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) Zmien(l, false);
            });
            cm.Items.Add(new Separator { Background = B(0x46, 0x46, 0x4C), Margin = new Thickness(8, 4, 8, 4) });
            Mi("Uruchamiaj z Windows", () => { Program.Autostart = !Program.Autostart; }, Program.Autostart);
            if (!Zapora.Admin()) Mi("🔑 Zgoda administratora na zawsze (bez pytania przy każdej zmianie)", Program.ZadanieUtworz);
            cm.Items.Add(new Separator { Background = B(0x46, 0x46, 0x4C), Margin = new Thickness(8, 4, 8, 4) });
            Mi("🧱 Otwórz Zaporę Windows (zaawansowane)", () => Uruchom("wf.msc"));
            Mi("📂 Folder danych Velivo Firewall", () => { Directory.CreateDirectory(Zapora.Dir); Uruchom(Zapora.Dir); });
            cm.IsOpen = true;
        }

        void ZablokujFolder()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Folder – wszystkie programy (.exe) w nim i w podfolderach stracą internet" })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                var l = Zapora.Rozwiaz(d.SelectedPath);
                if (l.Count == 0) { tStatus.Foreground = Bad; tStatus.Text = "W tym folderze nie ma programów .exe."; return; }
                if (MessageBox.Show(win, "Zablokować internet " + l.Count + " programom z folderu:\n" + d.SelectedPath + "?", "Velivo Firewall", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                DodajReczne(l); Zmien(l, true);
            }
        }
        void DodajPlik()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Programy i skróty (*.exe;*.lnk)|*.exe;*.lnk", Multiselect = true, Title = "Wybierz program do zablokowania", DereferenceLinks = false };
            if (d.ShowDialog(win) != true) return;
            var l = d.FileNames.SelectMany(Zapora.Rozwiaz).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (l.Count == 0) { tStatus.Foreground = Bad; tStatus.Text = "Nie znaleziono programu .exe (skrót bez celu?)."; return; }
            DodajReczne(l); Zmien(l, true);
        }
    }
}
