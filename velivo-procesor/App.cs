using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VelivoProcesor
{
    // ZASADA (właściciel 2026-11-23): Velivo Procesor nigdy nie pogarsza wydajności bardziej, niż wymaga wybrany tryb - nie zmienia ustawień bez potrzeby,
    // bez zbędnych zapisów, bez dodatkowych procesów pomiarowych, bez obciążania procesora monitoringiem, bez zmienionych ustawień po awarii; przywracanie transakcyjne.
    // ⚙ Velivo Procesor - CPU Manager w rodzinie Velivo (dokumentacja/makieta-velivo-procesor.html): w zasobniku, co 1 s pomiar i decyzja,
    // okno ze stanem, trybami, „dlaczego”, wykresem, zapamiętanymi programami i ustawieniami. Zamknięcie = ustawienia Windows wracają.
    static class Program
    {
        static readonly string ExePath = System.Reflection.Assembly.GetEntryAssembly().Location;
        [STAThread]
        static void Main(string[] args)
        {
            // 🐞 każda awaria do pliku (folder danych: bledy.txt) - przyczyna widoczna bez Podglądu zdarzeń
            AppDomain.CurrentDomain.UnhandledException += (o, e) => { try { System.IO.Directory.CreateDirectory(Silnik.Dir); System.IO.File.AppendAllText(System.IO.Path.Combine(Silnik.Dir, "bledy.txt"), DateTime.Now + " " + e.ExceptionObject + Environment.NewLine + Environment.NewLine); } catch (Exception) { } };
            if (args.Contains("--przywroc")) { new Silnik().PrzywrocWindows(); return; }   // deinstalator
            if (args.Contains("--zadanie")) { Zadanie(); return; }   // uruchomione jako administrator tylko po to
            // 🔑 jest zadanie z uprawnieniami (sterowanie mocą AMD, czujniki), a ta kopia ruszyła bez nich (zwykły start z Windows / skrót - po instalacji wraca) - uruchamiam zadanie;
            //    gdy w 10 s nie ruszy (wyłączone, usunięte) - ta kopia działa dalej jak dotąd
            if (args.Contains("--czekaj"))   // pakiet ze sklepu: kopia z uprawnieniami czeka, aż zwykła się zamknie
                for (int i = 0; i < 40; i++) { bool jest; try { jest = Mutex.TryOpenExisting(@"Local\VelivoProcesor", out var m0); m0?.Dispose(); } catch (UnauthorizedAccessException) { jest = true; } if (!jest) break; Thread.Sleep(250); }
            if (!Silnik.Admin() && ZadanieJest())
                try
                {
                    using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/run /tn \"Velivo Procesor\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(5000);
                    for (int i = 0; i < 20; i++)
                    {
                        Thread.Sleep(500);
                        bool jest; try { jest = Mutex.TryOpenExisting(@"Local\VelivoProcesor", out var m); m?.Dispose(); } catch (UnauthorizedAccessException) { jest = true; }   // kopia administratora - zwykła nie ma dostępu, ale wie, że działa
                        if (jest) { if (!args.Contains("--zasobnik")) { Thread.Sleep(1500); try { using (var ev = EventWaitHandle.OpenExisting(@"Local\VelivoProcesor.Pokaz")) ev.Set(); } catch (Exception) { } } return; }
                    }
                }
                catch (Exception) { }
            // znacznik jednej kopii i sygnał „pokaż okno” dostępne też dla zwykłej kopii, gdy działa kopia z uprawnieniami administratora (kliknięcie ikony w menu Start)
            var ms = new System.Security.AccessControl.MutexSecurity(); ms.AddAccessRule(new System.Security.AccessControl.MutexAccessRule(new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.AuthenticatedUserSid, null), System.Security.AccessControl.MutexRights.Synchronize | System.Security.AccessControl.MutexRights.Modify, System.Security.AccessControl.AccessControlType.Allow));
            ms.AddAccessRule(new System.Security.AccessControl.MutexAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, System.Security.AccessControl.MutexRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            Mutex one0; bool first;
            try { one0 = new Mutex(true, @"Local\VelivoProcesor", out first, ms); } catch (UnauthorizedAccessException) { return; }   // działa kopia z uprawnieniami (starsza wersja - bez dostępu dla zwykłej kopii)
            using (var one = one0)
            {
                if (!first) { try { using (var ev = EventWaitHandle.OpenExisting(@"Local\VelivoProcesor.Pokaz")) ev.Set(); } catch (Exception) { } return; }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var o = new Okno(args.Contains("--zasobnik") && Velivo.StartZWindows.Zminimalizowany("VelivoProcesor"));
                app.Startup += (s, e) => o.Start();
                app.Run();
            }
        }

        // 🔑 sterowanie mocą AMD (PawnIO) wymaga administratora: zadanie Windows „Velivo Procesor” uruchamia program przy logowaniu z najwyższymi uprawnieniami (jedno „Tak”)
        static void Zadanie()
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/create /tn \"Velivo Procesor\" /tr \"\\\"" + ExePath + "\\\" --zasobnik\" /sc onlogon /rl highest /f") { UseShellExecute = false, CreateNoWindow = true };
                using (var p = Process.Start(psi)) p.WaitForExit(10000);
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) k?.DeleteValue("VelivoProcesor", false);   // start z Windows przejmuje zadanie
            }
            catch (Exception) { }
        }
        internal static bool ZadanieJest()
        {
            if (Velivo.StartZWindows.Spakowany) return false;   // pakiet ze sklepu: bez zadania z najwyższymi uprawnieniami (program z pakietu startuje przez zadanie startowe pakietu)
            try { using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/query /tn \"Velivo Procesor\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); return p.ExitCode == 0; } }
            catch (Exception) { return false; }
        }
        internal static void ZadanieUtworz()
        {
            if (Velivo.StartZWindows.Spakowany)   // pakiet ze sklepu: jedno „Tak” = ta sesja z uprawnieniami (allowElevation); po ponownym uruchomieniu Windows – znowu przyciskiem
            {
                try { if (Process.Start(new ProcessStartInfo(ExePath, "--czekaj") { UseShellExecute = true, Verb = "runas" }) != null) Zakoncz?.Invoke(); } catch (Exception) { }   // „Nie” w oknie Windows - nic
                return;
            }
            try { Process.Start(new ProcessStartInfo(ExePath, "--zadanie") { UseShellExecute = true, Verb = "runas" })?.WaitForExit(15000); } catch (Exception) { return; }   // „Nie” w oknie Windows - nic
            if (!ZadanieJest()) return;
            // ta kopia się kończy, a za 2 s zadanie uruchamia program z uprawnieniami (wcześniej druga kopia zobaczyłaby tę i od razu się zamknęła)
            try { Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & schtasks /run /tn \"Velivo Procesor\"") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception) { }
            Zakoncz?.Invoke();
        }
        internal static Action Zakoncz;
        internal static bool Autostart
        {
            get => Velivo.StartZWindows.Wlaczony("VelivoProcesor") || ZadanieJest();
            set => Velivo.StartZWindows.Ustaw("VelivoProcesor", value ? "\"" + ExePath + "\" --zasobnik" : null);
        }
    }

    sealed partial class Okno
    {
        static readonly Brush Bg = Velivo.VelivoTlo.Tlo(), Card = Velivo.VelivoTlo.Karta, Line = Velivo.VelivoTlo.Linia, Fg = Velivo.VelivoTlo.Tekst, Dim = Velivo.VelivoTlo.Szary,
            Tq = B(0x22, 0xB8, 0xD8), Vi = B(0xA7, 0x8B, 0xFA), Ok = B(0x4A, 0xDE, 0x80), Warn = B(0xF5, 0xB5, 0x44), Hot = B(0xF8, 0x71, 0x71), On = B(0x2E, 0x1A, 0x4D);
        static SolidColorBrush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        readonly bool ukryty; readonly Silnik s = new Silnik();
        Window win; System.Windows.Forms.NotifyIcon tray; Pomiar ost = new Pomiar();
        TextBlock tCichy, tCpu, tGpu, tTemp, tGhz, tDysk, tStan, tWhy, tInfo, tPb, tSub, tAll; Button bAdmin; Border[] kafle = new Border[6]; Border warn; TextBlock tWarn1, tWarn2; StackPanel warnRow1, warnRow2; string warnProg; Canvas wykres; StackPanel lista;
        readonly double[] hCpu = new double[120], hTemp = new double[120], hRd = new double[120], hWr = new double[120]; readonly int[] hTryb = new int[120], hPb = new int[120]; readonly bool[] hAuto = new bool[120]; int hPos;

        public Okno(bool zasobnik) { ukryty = zasobnik; }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern uint RegisterWindowMessage(string n);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ChangeWindowMessageFilter(uint msg, uint flag);

        public void Start()
        {
            if (s.Get("autostart-ustawiony") == null) { if (!Program.Autostart) Program.Autostart = true; s.Put("autostart-ustawiony", 1); }   // domyślnie start z Windows (wyłączenie w oknie zostaje)
            Zbuduj();
            // 🖥 start z Windows jako administrator: Windows (UIPI) blokuje wtedy komunikat „pasek zadań gotowy” - ikona dodana przed paskiem nigdy się nie pojawiała; przepuszczony = ikona dodaje się sama
            try { ChangeWindowMessageFilter(RegisterWindowMessage("TaskbarCreated"), 1); } catch (Exception) { }
            tray = new System.Windows.Forms.NotifyIcon { Icon = Ikona(), Visible = true, Text = Tr("Velivo Procesor") };
            tray.MouseClick += (a, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Pokaz(); };
            // pasek zadań zajęty przy logowaniu (dodanie ikony po cichu odrzucone, bez komunikatu „gotowy”) - ikona dodawana jeszcze raz po 15 s i po minucie
            int ponow = 0; var tp = new System.Windows.Forms.Timer { Interval = 15000 };
            tp.Tick += (a, e) => { try { tray.Visible = false; tray.Visible = true; } catch (Exception) { } if (++ponow == 1) tp.Interval = 45000; else tp.Dispose(); }; tp.Start();
            tray.ContextMenuStrip = MenuZasobnik();
            Velivo.CentrumZasobnik.Podlacz(tray, false);   // własna ikona przy zegarze zawsze (tryb i temperatura widać od razu), menu także z Centrum
            var es = new System.Security.AccessControl.EventWaitHandleSecurity(); es.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.AuthenticatedUserSid, null), System.Security.AccessControl.EventWaitHandleRights.Synchronize | System.Security.AccessControl.EventWaitHandleRights.Modify, System.Security.AccessControl.AccessControlType.Allow));
            es.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User, System.Security.AccessControl.EventWaitHandleRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VelivoProcesor.Pokaz", out _, es);
            new Thread(() => { while (ev.WaitOne()) win.Dispatcher.BeginInvoke(new Action(Pokaz)); }) { IsBackground = true }.Start();
            Microsoft.Win32.SystemEvents.SessionEnding += (a, e) => Koniec(false);
            Program.Zakoncz = () => Koniec(true);
            EkranSluchaj();
            { var t0 = s.Get("tryb", "auto"); s.SuwakW11(t0 != "pauza" && t0 != "windows"); }   // 🎚 suwak „Tryb zasilania” Windows 11 na czas sterowania
            // 💡 ikona: kolor obciążenia + dioda dysku (co 125 ms, w wątku okna - tylko zmiana obrazka, gdy stan się zmienia)
            dioda.Dysk(s.Get("dioda", "*"));
            var dt = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
            dt.Tick += (a, e) => { try { var ic = dioda.Krok(ost.Cpu, System.Windows.Forms.SystemInformation.SmallIconSize.Width); if (ic != null && tray.Visible) tray.Icon = ic; } catch (Exception) { } };
            dt.Start();
            // 🖥 układ ikon pulpitu: zapis 1 min po starcie i co 10 min, tylko gdy się zmienił (do przywrócenia po awarii ekranu)
            var pu = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            pu.Tick += (a, e) => { pu.Interval = TimeSpan.FromMinutes(10); try { Pulpit.Zapamietaj(false); } catch (Exception) { } };
            pu.Start();
            new Thread(Petla) { IsBackground = true, Name = "Velivo Procesor", Priority = ThreadPriority.AboveNormal }.Start();
            foreach (var k in new[] { "cpu", "gpu" }) if (s.Get(WidKlucz(k)) == "1" && (k != "gpu" || Nv.Otworz())) Widzet(k, true);   // 📈 widżety wracają po ponownym uruchomieniu
            if (!ukryty) Pokaz();
        }

        // co 1 s: pomiar, decyzja, okno (bez pracy w wątku okna - przełączenie trybu i moc AMD w tle)
        void Petla()
        {
            while (true)
            {
                try
                {
                    var p = s.Zmierz(); p.ProgCpu = pb.RdzenProcesu(p.Pid); p.Zlecona = pb.Zlecona; var t = s.Decyduj(p); ost = p;
                    // ⚖ ProBalance i 🎮 tryb gry działają w każdym trybie (także Wstrzymaj / Windows - te dotyczą tylko zasilania procesora): ciężkiemu programowi nic zbędnego nie przeszkadza
                    if (++petlaN % 2 == 0) pb.Krok(s.Get("probalance", "1") == "1" || TrybGry.Wlaczony, p.Cpu, p.Pid, s.PriorytetDla, s.BezPbDla, TrybGry.Wlaczony);
                    // 🎚 Studio: komputer i ekran nie zasną, dopóki działa program w trybie Studio (wołane z tego samego, stałego wątku)
                    bool st = s.StudioProg != null && s.Get("tryb") != "windows";
                    if (st != uspienieBlok) { uspienieBlok = st; SetThreadExecutionState(st ? 0x80000003u : 0x80000000u); }
                    Centrum(p);
                    s.ZapiszZapisy();   // ↺ co Velivo zmieniło - na dysku najwyżej co minutę (po awarii przywracanie dalej wie, co jest jego)
                    Goraco(p); TrybGry.Krok(p, s.Get("tryb-gry", "1") == "1");
                    hCpu[hPos] = p.Cpu; hTemp[hPos] = p.Temp; hRd[hPos] = p.DyskOdczyt; hWr[hPos] = p.DyskZapis; hTryb[hPos] = (int)t; hAuto[hPos] = s.Auto; hPb[hPos] = pb.Liczba; hPos = (hPos + 1) % hCpu.Length;
                    win.Dispatcher.BeginInvoke(new Action(() => { Odswiez(); aiOdswiez?.Invoke(); }));   // 🤖 okno AI - tylko gdy otwarte
                }
                catch (Exception) { }
                Thread.Sleep(1000);
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
        bool uspienieBlok;
        readonly Dioda dioda = new Dioda();
        int petlaN; readonly ProBalance pb = new ProBalance();
        System.IO.MemoryMappedFiles.MemoryMappedFile mmf;
        // 🧩 stan dla Velivo Centrum (jak poziom Audio Balance): czas + tekst „Auto · Cichy · 54 °C”
        void Centrum(Pomiar p)
        {
            try
            {
                if (mmf == null) mmf = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(@"Local\Velivo.Procesor.Stan", 512);
                string tryb = s.Get("tryb", "auto");
                string t = (tryb == "pauza" ? "wstrzymany" : tryb == "windows" ? Tr("ustawienia Windows") : (tryb == "auto" ? Tr("Auto · ") : "") + Silnik.Nazwa(s.Obecny)) + (p.Temp > 0 ? " · " + p.Temp.ToString("0") + " °C" : "") + " · " + p.Cpu.ToString("0") + " %";
                var b = System.Text.Encoding.UTF8.GetBytes(t); if (b.Length > 400) Array.Resize(ref b, 400);
                using (var v = mmf.CreateViewAccessor()) { v.Write(0, b.Length); v.WriteArray(16, b, 0, b.Length); v.Write(8, (long)GetTickCount64()); }
            }
            catch (Exception) { }
        }

        // 🖥 ekran wyłączony (pilot, uśpienie monitora): Windows daje znać WM_POWERBROADCAST / GUID_CONSOLE_DISPLAY_STATE (0 wył., 1 wł., 2 przyciemniony)
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
        void EkranSluchaj()
        {
            try
            {
                var h = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle(); var g = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
                RegisterPowerSettingNotification(h, ref g, 0);
                System.Windows.Interop.HwndSource.FromHwnd(h)?.AddHook((IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
                {
                    if (msg == 0x218 && (int)wp == 0x8013)
                    {   // POWERBROADCAST_SETTING: GUID (16 B), długość (4 B), wartość
                        var gg = (Guid)System.Runtime.InteropServices.Marshal.PtrToStructure(lp, typeof(Guid));
                        if (gg == g) s.EkranWyl = System.Runtime.InteropServices.Marshal.ReadInt32(lp, 20) == 0;
                    }
                    else if (msg == 0x218 && ((int)wp == 0x12 || (int)wp == 0x7)) ThreadPool.QueueUserWorkItem(_ => s.PoWybudzeniu());   // 🔥 po wybudzeniu: limity AMD i plan od nowa
                    return IntPtr.Zero;
                });
            }
            catch (Exception) { }
        }

        System.Drawing.Icon Ikona()
        {
            try { var f = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "procesor.ico"); if (File.Exists(f)) return new System.Drawing.Icon(f, System.Windows.Forms.SystemInformation.SmallIconSize); } catch (Exception) { }   // ten sam obraz co na pulpicie, w rozmiarze zasobnika (DPI)
            return System.Drawing.SystemIcons.Application;
        }

        System.Windows.Forms.ContextMenuStrip MenuZasobnik()
        {
            var m = new System.Windows.Forms.ContextMenuStrip();
            var stan = new System.Windows.Forms.ToolStripMenuItem(Tr("Velivo Procesor")) { Enabled = false }; m.Items.Add(stan);
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            foreach (var (k, n) in new[] { ("auto", Tr("🧠 Auto – sam wybiera")), ("cichy", Tr("🌙 Cichy")), ("zrownowazony", Tr("⚖ Zrównoważony")), ("turbo", Tr("🚀 Turbo")), ("pauza", Tr("⏸ Wstrzymaj (steruje inny program)")) })
            { var it = new System.Windows.Forms.ToolStripMenuItem(n); it.Click += (a, e) => Wybierz(k); it.Tag = k; m.Items.Add(it); }
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var pbIt = new System.Windows.Forms.ToolStripMenuItem(Tr("⚖ ProBalance – programy w tle nie przycinają")); pbIt.Click += (a, e) => PbUstaw(s.Get("probalance", "1") != "1"); m.Items.Add(pbIt);
            var grIt = new System.Windows.Forms.ToolStripMenuItem(Tr("🎮 Tryb gry – w trakcie gry system spokojniej")) { ToolTipText = Tr("Gra na pełnym ekranie: programy w tle w trybie wydajności 🍃 i z niższym priorytetem, indeksowanie Windows wstrzymane, kopia i porządki Serwera filmów czekają – po grze wszystko wraca") };
            grIt.Click += (a, e) => s.Put("tryb-gry", s.Get("tryb-gry", "1") == "1" ? "0" : "1"); m.Items.Add(grIt);
            m.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var wiIt = new System.Windows.Forms.ToolStripMenuItem(Tr("📈 Widżet z wykresem na pulpicie")) { ToolTipText = Tr("Wykres „Ostatnie 2 minuty” w małym okienku na pulpicie – przeciągnij, gdzie chcesz; prawy przycisk na widżecie – ustawienia") };
            wiIt.Click += (a, e) => Widzet("cpu", !WidzetWidac("cpu")); m.Items.Add(wiIt);
            var wgIt = new System.Windows.Forms.ToolStripMenuItem(Tr("📈 Widżet z wykresem karty graficznej")) { ToolTipText = Tr("Wykres „Ostatnie 5 minut” karty (zegar, temperatura, pobór mocy) w małym okienku na pulpicie") };
            wgIt.Click += (a, e) => Widzet("gpu", !WidzetWidac("gpu")); m.Items.Add(wgIt);
            var puIt = new System.Windows.Forms.ToolStripMenuItem(Tr("🖥 Ikony pulpitu")) { ToolTipText = Tr("Położenie i wielkość ikon na pulpicie – zapis co 10 minut (gdy się zmienią) i przywrócenie po bałaganie, np. po awarii karty graficznej") };
            puIt.DropDownItems.Add("…");   // menu wypełniane przy otwarciu (zapisane układy)
            puIt.DropDownOpening += (a, e) =>
            {
                puIt.DropDownItems.Clear();
                puIt.DropDownItems.Add(Tr("📌 Zapamiętaj układ teraz"), null, (a2, e2) => PulpitAkcja(() => { var n = Pulpit.Zapamietaj(true); return n == null ? Tr("Na pulpicie nie widać ikon – nic nie zapisano.") : Tr("Zapamiętano układ ikon: ") + n; }));
                var l = Pulpit.Lista();
                if (l.Count == 0) puIt.DropDownItems.Add(new System.Windows.Forms.ToolStripMenuItem(Tr("(brak zapisanych układów)")) { Enabled = false });
                else puIt.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
                foreach (var u in l)
                {
                    var uu = u;
                    puIt.DropDownItems.Add((u.Reczny ? "📌 " : "↺ ") + Tr("Przywróć układ z ") + u.Czas.ToString("dd.MM HH:mm") + " · " + u.Ikony.Count + Tr(" ikon"), null, (a2, e2) => PulpitAkcja(() => Pulpit.Przywroc(uu)));
                }
            };
            m.Items.Add(puIt);
            m.Items.Add(Tr("🪟 Otwórz okno"), null, (a, e) => Pokaz());
            m.Items.Add(Tr("🤖 Jak myśli AI"), null, (a, e) => OknoAi());
            var mini = new System.Windows.Forms.ToolStripMenuItem(Tr("Uruchamiaj zminimalizowany")); m.Opening += (s, e) => mini.Checked = Velivo.StartZWindows.Zminimalizowany("VelivoProcesor"); mini.Click += (s, e) => Velivo.StartZWindows.UstawZminimalizowany("VelivoProcesor", !Velivo.StartZWindows.Zminimalizowany("VelivoProcesor")); m.Items.Add(mini);
            m.Items.Add(Tr("↺ Przywróć ustawienia domyślne Windows"), null, (a, e) => Domyslne());
            m.Items.Add(Tr("✕ Zamknij Velivo Procesor (ustawienia Windows wracają)"), null, (a, e) => Koniec(true));
            m.Opening += (a, e) =>
            {
                stan.Text = Tr("Velivo Procesor") + " · " + (s.Get("tryb") == "pauza" ? Tr("wstrzymany") : s.Get("tryb") == "windows" ? Tr("ustawienia Windows") : (s.Auto ? Tr("Auto · ") : "") + Silnik.Nazwa(s.Obecny)) + (ost.Temp > 0 ? " · " + ost.Temp.ToString("0") + " °C" : "");
                foreach (var it in m.Items.OfType<System.Windows.Forms.ToolStripMenuItem>()) if (it.Tag is string k) it.Checked = s.Get("tryb", "auto") == k;
                pbIt.Checked = s.Get("probalance", "1") == "1"; wiIt.Checked = WidzetWidac("cpu"); wgIt.Checked = WidzetWidac("gpu"); wgIt.Visible = Nv.Otworz();   // wykres karty - tylko NVIDIA (historia z biblioteki karty)
                grIt.Checked = s.Get("tryb-gry", "1") == "1"; grIt.Text = Tr("🎮 Tryb gry – w trakcie gry system spokojniej") + (TrybGry.Wlaczony ? Tr(" (teraz: ") + TrybGry.Gra + ")" : "");
            };
            return m;
        }

        void Wybierz(string k) { s.Put("tryb", k); tInfo.Text = ""; s.SuwakW11(k != "pauza" && k != "windows"); if (k != "pauza") s.Ponow(); Odswiez(); }   // komunikat po ↺ Windows już nieaktualny
        CheckBox pbBox;
        void PbUstaw(bool on) { s.Put("probalance", on ? "1" : "0"); if (pbBox != null) pbBox.IsChecked = on; Odswiez(); }
        void Domyslne()
        {
            if (MessageBox.Show(win.IsVisible ? win : null, Tr("Przywrócić plan zasilania Windows do ustawień domyślnych?\n\nVelivo Procesor przestanie sterować procesorem, dopóki nie wybierzesz trybu."), Tr("Velivo Procesor"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var r = s.DomyslneWindows(); tInfo.Text = r; Odswiez();
        }
        void Koniec(bool zamknij)
        {
            try { pb.PrzywrocWszystkie(); TrybGry.Koniec(); s.SuwakW11(false); s.PrzywrocWindows(); s.ZapiszNauke(); } catch (Exception) { }
            if (!zamknij) return;
            try { tray.Visible = false; tray.Dispose(); } catch (Exception) { }
            Application.Current.Shutdown();
        }
        void Pokaz() { win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); win.Dispatcher.BeginInvoke(new Action(Odswiez), System.Windows.Threading.DispatcherPriority.Loaded); }   // napisy po ułożeniu okna: wykres zna już swoją szerokość

        // ---------- okno ----------
        static TextBlock T(string t, double size = 13, Brush c = null, FontWeight? w = null) => new TextBlock { Text = t, FontSize = size, Foreground = c ?? Fg, FontWeight = w ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        static Border Box(UIElement c, Thickness? m = null) => new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 8, 10, 8), Margin = m ?? new Thickness(4), Child = c };
        static Button Btn(string t, Action a, string tip = null)
        {
            var b = new Button { Content = t, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 4, 6, 0), Foreground = Fg, Background = Card, BorderBrush = Line, Cursor = Cursors.Hand, ToolTip = tip };
            b.Template = Szablon(); b.Click += (s, e) => a(); return b;
        }
        static ControlTemplate Szablon()
        {   // własny wygląd: zwykły przycisk Windows robi się biały po najechaniu (tekst niewidoczny)
            var t = new ControlTemplate(typeof(Button)); var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }); bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); bd.AppendChild(cp); t.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hov.Setters.Add(new Setter(Control.BorderBrushProperty, Tq)); t.Triggers.Add(hov);
            return t;
        }

        void Zbuduj()
        {
            win = new Window { Title = Tr("Velivo Procesor"), Width = Math.Min(s.GetD("okno-w", 800), SystemParameters.WorkArea.Width), Height = Math.Min(s.GetD("okno-h", 820), SystemParameters.WorkArea.Height), MinWidth = 560, Background = Bg, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            Velivo.VelivoTlo.Podpis(win);   // ✍ podpis autora
            try { win.Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "procesor.ico"))); } catch (Exception) { }
            win.Closing += (a, e) => { e.Cancel = true; win.Hide(); };
            win.Closing += (a, e) => { if (win.WindowState == WindowState.Normal) { s.Put("okno-w", Math.Round(win.Width)); s.Put("okno-h", Math.Round(win.Height)); } };   // rozmiar zapamiętany przy chowaniu (domyślnie mieści wszystko: 800 × 820)   // ✕ chowa do zasobnika - program steruje dalej
            var root = new StackPanel { Margin = new Thickness(10) };
            var head = new DockPanel { Margin = new Thickness(4, 0, 4, 6) };
            tStan = T("", 13, Ok); DockPanel.SetDock(tStan, Dock.Right); head.Children.Add(tStan);
            head.Children.Add(T(Tr("⚙ Velivo Procesor"), 18, Fg, FontWeights.SemiBold));
            root.Children.Add(head);
            tSub = T("", 11, Dim); root.Children.Add(tSub);
            // kafelki pomiarów
            var k = new Kafelki(5); root.Children.Add(k.Panel);
            tCpu = k.Add(Tr("PROCESOR")); tGpu = k.Add(Tr("KARTA GRAFICZNA")); { var kg = (Border)((FrameworkElement)tGpu.Parent).Parent; kg.Cursor = Cursors.Hand; kg.ToolTip = Tr("Kliknij: karta graficzna – szczegóły (każda karta), profile i limity (karty NVIDIA)"); kg.MouseLeftButtonUp += (a, e) => OknoGpu(); } tTemp = k.Add(Tr("TEMPERATURA")); tGhz = k.Add(Tr("ZEGAR")); tDysk = k.Add(Tr("DYSK (I/O)"));
            // tryby
            var tr = new Grid { Margin = new Thickness(0, 4, 0, 0) }; for (int i = 0; i < 6; i++) tr.ColumnDefinitions.Add(new ColumnDefinition());
            var opisy = new[] { ("auto", "🧠", "Auto", Tr("sam wybiera")), ("cichy", "🌙", Tr("Cichy"), Tr("do ") + s.CichyGhz.ToString("0.0") + " GHz"), ("zrownowazony", "⚖", Tr("Zrównoważony"), Tr("zwykła praca")), ("turbo", "🚀", "Turbo", Tr("pełna moc")), ("pauza", "⏸", Tr("Wstrzymaj"), Tr("steruje inny program")), ("windows", "↺", "Windows", Tr("ustawienia domyślne")) };
            for (int i = 0; i < 6; i++)
            {
                var (key, ic, n, o) = opisy[i]; var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(new TextBlock { Text = ic, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Fg });
                sp.Children.Add(new TextBlock { Text = n, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Fg, FontWeight = FontWeights.SemiBold });
                var to = new TextBlock { Text = o, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Dim }; sp.Children.Add(to); if (key == "cichy") tCichy = to;
                var b = Box(sp); b.Cursor = Cursors.Hand; b.Padding = new Thickness(6, 10, 6, 10); kafle[i] = b;
                b.ToolTip = key == "pauza" ? Tr("Velivo nie zmienia zasilania procesora – zostaje to, co ustawił inny program (Armoury Crate, Vantage…). ProBalance i tryb gry dalej uspokajają programy w tle. Wybierz tryb, aby znów sterował zasilaniem.") : key == "auto" ? Tr("Program sam wybiera tryb: temperatura, wczytywanie, obciążenie, gry na karcie graficznej, zapamiętane programy, spoczynek") : key == "windows" ? Tr("Przywraca plan zasilania Windows do ustawień domyślnych; Velivo przestaje sterować zasilaniem (ProBalance i tryb gry działają dalej)") : Tr("Zawsze ten tryb");
                b.MouseLeftButtonUp += (a, e) => { if (key == "windows") Domyslne(); else Wybierz(key); };
                Grid.SetColumn(b, i); tr.Children.Add(b);
            }
            root.Children.Add(tr);
            // ⚠ inny program też steruje procesorem / obce zmiany ustawień (makieta-procesor-konflikty.html) - widoczne tylko przy konflikcie
            warn = new Border { Background = B(0x2A, 0x1A, 0x1F), BorderBrush = B(0x5B, 0x2A, 0x33), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(4), Visibility = Visibility.Collapsed };
            var ws = new StackPanel(); ws.Children.Add(T(Tr("⚠ Inny program też steruje procesorem"), 13, Warn, FontWeights.SemiBold));
            DockPanel WRow(out TextBlock t, out StackPanel bp) { var d = new DockPanel { Margin = new Thickness(0, 4, 0, 0) }; bp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(bp, Dock.Right); d.Children.Add(bp); t = T("", 12, Fg); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); return d; }
            var r1 = WRow(out tWarn1, out warnRow1); var r2 = WRow(out tWarn2, out warnRow2); ws.Children.Add(r1); ws.Children.Add(r2);
            warnRow1.Children.Add(Btn(Tr("⏸ Wstrzymaj Velivo"), () => Wybierz("pauza"), Tr("Velivo przestaje sterować – steruje tamten program")));
            warnRow1.Children.Add(Btn(Tr("Nie pokazuj dla tego programu"), () => { if (warnProg == null) return; s.Put("konflikty-cisza", ((s.Get("konflikty-cisza") ?? "") + "|" + warnProg).Trim('|')); Odswiez(); }, Tr("Ostrzeżenie o tym programie znika (Ustawienia – „Pokaż znowu”)")));
            warnRow2.Children.Add(Btn(Tr("Co to znaczy?"), () => MessageBox.Show(win, Tr("Inny program (np. narzędzie producenta laptopa) zmienia te same ustawienia zasilania, które ustawia Velivo Procesor. Gdy oba sterują naraz, nadpisują się nawzajem: zegar skacze, wentylator raz cicho, raz głośno.\n\nVelivo nie zapisuje ich w kółko (bez walki). Wyłącz sterowanie w tamtym programie albo wstrzymaj Velivo Procesor (⏸)."), Tr("Velivo Procesor"), MessageBoxButton.OK, MessageBoxImage.Information)));
            foreach (Button bb in warnRow1.Children.OfType<Button>().Concat(warnRow2.Children.OfType<Button>())) bb.Margin = new Thickness(6, 0, 0, 0);
            warn.Child = ws; root.Children.Add(warn);
            var why = new Border { Background = B(0x0E, 0x21, 0x40), BorderBrush = B(0x1E, 0x3A, 0x66), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(4) };
            tWhy = T("", 13, B(0xCF, 0xE3, 0xFF)); tWhy.VerticalAlignment = VerticalAlignment.Center;
            // 🤖 wejście do okna AI - duży przycisk w pasku decyzji (makieta-velivo-procesor-4.html), własny wygląd i podświetlenie
            var ai = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(10, 0, 0, 0), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Background = new LinearGradientBrush(Color.FromRgb(0x7C, 0x3A, 0xED), Color.FromRgb(0x06, 0xB6, 0xD4), 0), BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = Tr("🤖 Jak myśli AI"), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13 }, ToolTip = Tr("Głosy, przewidywanie, nauka programów – co i dlaczego wybiera Auto") };
            ai.MouseEnter += (a, e) => ai.BorderBrush = Brushes.White; ai.MouseLeave += (a, e) => ai.BorderBrush = Brushes.Transparent; ai.MouseLeftButtonUp += (a, e) => OknoAi();
            why.Padding = new Thickness(12, 6, 6, 6); var wd = new DockPanel(); DockPanel.SetDock(ai, Dock.Right); wd.Children.Add(ai); wd.Children.Add(tWhy); why.Child = wd; root.Children.Add(why);
            // wykres i programy
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition());
            var gw = new StackPanel(); gw.Children.Add(T(Tr("📈 Ostatnie 2 minuty"), 13, Fg, FontWeights.SemiBold)); wykres = new Canvas { Height = 142, ClipToBounds = true, Margin = new Thickness(0, 6, 0, 4), Background = Brushes.Transparent }; gw.Children.Add(wykres);
            wykres.MouseMove += (a, e) => { wykresKursor = e.GetPosition(wykres).X; RysujWykres(); }; wykres.MouseLeave += (a, e) => { wykresKursor = -1; RysujWykres(); };
            gw.Children.Add(Legenda());
            var bw = Box(gw); Grid.SetColumn(bw, 0); g.Children.Add(bw);
            var gp = new StackPanel(); var gh = new DockPanel();
            tAll = T(Tr("⤢ Wszystkie"), 12, Tq); tAll.Cursor = Cursors.Hand; tAll.ToolTip = Tr("Pełna lista programów – sortowanie i szukanie"); tAll.MouseLeftButtonUp += (a, e) => Wszystkie();
            DockPanel.SetDock(tAll, Dock.Right); gh.Children.Add(tAll);
            gh.Children.Add(T(Tr("🎮 Programy (zapamiętane)"), 13, Fg, FontWeights.SemiBold)); gp.Children.Add(gh);
            lista = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            var sv = new ScrollViewer { Content = new Border { BorderBrush = Sep, BorderThickness = new Thickness(0, 1, 0, 0), Child = lista }, Height = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            sv.Height = 112; sv.MouseDoubleClick += (a, e) => Wszystkie(); gp.Children.Add(sv);
            gp.Children.Add(T(Tr("śr. / szczyt – sam program, % jednego rdzenia · 🎚 Studio · ⬆⬇ priorytet · ⚖✕ bez ProBalance · prawy przycisk – ustawienia"), 11, Dim)); var bp = Box(gp); Grid.SetColumn(bp, 1); g.Children.Add(bp);
            root.Children.Add(g);
            // ustawienia
            var us = new StackPanel(); us.Children.Add(T(Tr("⚙ Ustawienia"), 13, Fg, FontWeights.SemiBold));
            // dwie kolumny z grupami (makieta-velivo-procesor-4.html): Działanie | Granice
            var sg = new Grid(); sg.ColumnDefinitions.Add(new ColumnDefinition()); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) }); sg.ColumnDefinitions.Add(new ColumnDefinition()); us.Children.Add(sg);
            var miejsca = new Dictionary<string, (int R, int C, int Span)> { ["g1"] = (0, 0, 3), ["auto"] = (1, 0, 1), ["pbBox"] = (1, 2, 1), ["tPb"] = (2, 2, 1), ["kOst"] = (3, 0, 1), ["kSuw"] = (3, 2, 1), ["cisza"] = (4, 0, 3), ["ciszaB"] = (5, 0, 3), ["g2"] = (6, 0, 3), ["s1"] = (7, 0, 1), ["s2"] = (7, 2, 1), ["dd"] = (8, 0, 1) };
            for (int i = 0; i < 9; i++) sg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            int suwN = 0;
            void Siatka(UIElement e, string k = null) { k = k ?? (++suwN == 1 ? "s1" : "s2"); var m = miejsca[k]; Grid.SetRow(e, m.R); Grid.SetColumn(e, m.C); Grid.SetColumnSpan(e, m.Span); sg.Children.Add(e); }
            TextBlock Grupa(string t) { var x = T(t, 10.5, Dim); x.Margin = new Thickness(0, 8, 0, 0); return x; }
            Siatka(Grupa(Tr("DZIAŁANIE")), "g1"); Siatka(Grupa("GRANICE"), "g2");
            var auto = new CheckBox { Content = Tr("Start z Windows"), Foreground = Fg, IsChecked = Program.Autostart, Margin = new Thickness(0, 6, 0, 0) };
            auto.Click += (a, e) => Program.Autostart = auto.IsChecked == true; Siatka(auto, "auto");
            pbBox = new CheckBox { Content = Tr("⚖ ProBalance – tło nie przycina"), Foreground = Fg, IsChecked = s.Get("probalance", "1") == "1", Margin = new Thickness(0, 6, 0, 0),
                ToolTip = Tr("Gdy procesor jest mocno zajęty, program w tle, który zjada dużo procesora, dostaje na chwilę niższy priorytet. Wraca sam, gdy się uspokoi albo przejdziesz do niego. System, dźwięk i programy Velivo – nigdy.") };
            pbBox.Click += (a, e) => PbUstaw(pbBox.IsChecked == true); Siatka(pbBox, "pbBox");
            tPb = T("", 11, Dim); tPb.Margin = new Thickness(22, 0, 0, 0); Siatka(tPb, "tPb");
            // ⚠ inne programy sterujące procesorem
            var kOst = new CheckBox { ToolTip = Tr("Armoury Crate, Lenovo Vantage, MSI Center, Dell, Omen, Ryzen Controller, UXTU, ThrottleStop, Intel XTU, Process Lasso, CPU Manager – dwa programy naraz nadpisują sobie ustawienia"), Content = Tr("⚠ Ostrzegaj o innych programach"), Foreground = Fg, IsChecked = s.Get("konflikty-ostrzegaj", "1") == "1", Margin = new Thickness(0, 6, 0, 0) };
            ((CheckBox)kOst).Content = new TextBlock { Text = (string)kOst.Content, TextWrapping = TextWrapping.Wrap, Foreground = Fg };
            kOst.Click += (a, e) => { s.Put("konflikty-ostrzegaj", kOst.IsChecked == true ? "1" : "0"); warnSig = null; Odswiez(); }; Siatka(kOst, "kOst");
            var kSuw = new CheckBox { Content = Tr("🎚 Suwak „Tryb zasilania” Windows 11"), Foreground = Fg, IsChecked = s.Get("suwak-w11", "1") == "1", Margin = new Thickness(0, 6, 0, 0),
                ToolTip = Tr("Gdy steruje Velivo: suwak „Tryb zasilania” Windows 11 na „Zrównoważony” (po zamknięciu wraca jak był). Suwak Windows 11 zmienia oszczędzanie i boost niezależnie od planu – przy „Najlepsza wydajność” tryb Cichy nie byłby cichy") };
            kSuw.Click += (a, e) => { s.Put("suwak-w11", kSuw.IsChecked == true ? "1" : "0"); var t1 = s.Get("tryb", "auto"); s.SuwakW11(kSuw.IsChecked == true && t1 != "pauza" && t1 != "windows"); }; Siatka(kSuw, "kSuw");
            var cisza = T("", 11, Dim); cisza.Margin = new Thickness(22, 2, 0, 0); Siatka(cisza, "cisza");
            var ciszaB = Btn(Tr("Pokaż znowu wszystkie ostrzeżenia"), () => { s.Put("konflikty-cisza", ""); cisza.Text = ""; warnSig = null; Odswiez(); }); ciszaB.HorizontalAlignment = HorizontalAlignment.Left; ciszaB.Margin = new Thickness(22, 2, 0, 0); Siatka(ciszaB, "ciszaB");
            void CiszaPokaz() { var c = (s.Get("konflikty-cisza") ?? "").Trim('|'); cisza.Text = c.Length > 0 ? Tr("Wyciszone ostrzeżenia: ") + c.Replace("|", ", ") : ""; ciszaB.Visibility = c.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
            CiszaPokaz(); win.Activated += (a, e) => CiszaPokaz();
            // 💡 dioda dysku przy zegarze: który dysk (albo wyłączona)
            var dd = new DockPanel { Margin = new Thickness(0, 6, 0, 0), ToolTip = Tr("Czerwona kropka na ikonie przy zegarze mruga, gdy dysk czyta albo zapisuje (jak dioda w obudowie)") };
            var dl = T(Tr("💡 Dioda dysku"), 12, Fg); dl.Width = 120; DockPanel.SetDock(dl, Dock.Left); dd.Children.Add(dl);
            var dc = new ComboBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Left };
            var opcje = new List<(string Klucz, string Nazwa)> { ("*", Tr("Wszystkie dyski")) };
            foreach (var di in System.IO.DriveInfo.GetDrives()) { try { if (di.DriveType == System.IO.DriveType.Fixed || di.DriveType == System.IO.DriveType.Removable) opcje.Add((di.Name.Substring(0, 2), di.Name.Substring(0, 2) + (di.IsReady && di.VolumeLabel.Length > 0 ? " " + di.VolumeLabel : ""))); } catch (Exception) { } }
            opcje.Add(("", Tr("Wyłączona")));
            foreach (var o in opcje) dc.Items.Add(o.Nazwa);
            dc.SelectedIndex = Math.Max(0, opcje.FindIndex(o => o.Klucz == s.Get("dioda", "*")));
            dc.SelectionChanged += (a, e) => { var k = opcje[Math.Max(0, dc.SelectedIndex)].Klucz; s.Put("dioda", k); dioda.Dysk(k); };
            dd.Children.Add(dc); Siatka(dd, "dd");
            Siatka(Suwak(Tr("🌙 Najniższy zegar"), "cichy-ghz", 0.6, Math.Max(1.0, s.BazaMhz / 1000), 1.4, 0.1, v => v.ToString("0.0") + " GHz", Tr("Cichy stoi na nim, inne tryby nie schodzą niżej. Także poniżej zegara bazowego – mniej ciepła i hałasu w spoczynku")));
            Siatka(Suwak(Tr("🌡 Temperatura graniczna"), "temp-limit", 70, 98, 90, 1, v => v.ToString("0") + " °C", s.AmdE != null ? Tr("AMD: przy tej temperaturze procesor sam zwalnia (Turbo – dokładnie ta; Zrównoważony najwyżej fabryczna; Cichy 5 °C niżej). Procesor przyjmuje najwyżej swoje maksimum") : Tr("Powyżej – Cichy. Program zwalnia też wcześniej, gdy temperatura szybko rośnie")));
            bAdmin = Btn(s.AmdE != null ? Tr("🔑 Włącz sterowanie mocą AMD i odczyt temperatury (jedno „Tak” administratora)") : Tr("🔑 Włącz odczyt temperatury z procesora (jedno „Tak” administratora)"), Program.ZadanieUtworz,
                Tr("Odczyt czujników (i moc AMD przez PawnIO) wymaga uprawnień administratora. Program będzie startował z Windows przez zadanie z najwyższymi uprawnieniami – bez pytania przy każdym starcie."));
            bAdmin.HorizontalAlignment = HorizontalAlignment.Left; bAdmin.Visibility = Visibility.Collapsed; us.Children.Add(bAdmin);
            tInfo = T("", 12, Warn); us.Children.Add(tInfo);
            root.Children.Add(Box(us));
            win.Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Odswiez();
        }

        UIElement Suwak(string n, string key, double min, double max, double def, double step, Func<double, string> fmt, string tip)
        {
            var d = new DockPanel { Margin = new Thickness(0, 6, 0, 0), ToolTip = tip };
            var val = T(fmt(s.GetD(key, def)), 12, Fg); val.Width = 56; DockPanel.SetDock(val, Dock.Right); d.Children.Add(val);
            var lab = T(n, 12, Fg); lab.Width = 150; DockPanel.SetDock(lab, Dock.Left); d.Children.Add(lab);
            var sl = new Slider { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, s.GetD(key, def))), TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            sl.ValueChanged += (a, e) => { val.Text = fmt(sl.Value); s.Put(key, sl.Value); s.Ponow(); if (key == "cichy-ghz" && tCichy != null) tCichy.Text = Tr("do ") + sl.Value.ToString("0.0") + " GHz"; };   // nowa wartość od razu (pętla stosuje w ciągu sekundy)
            d.Children.Add(sl); return d;
        }

        string listaSig = "", warnSig; int gpuTempN; double gpuTempInne = -1;
        void Odswiez()
        {
            var p = ost; string tryb = s.Get("tryb", "auto");
            if (tray != null) tray.Text = (Tr("Velivo Procesor") + " · " + (tryb == "windows" ? "Windows" : Silnik.Nazwa(s.Obecny)) + (p.Temp > 0 ? " · " + p.Temp.ToString("0") + " °C" : "") + " · " + p.Cpu.ToString("0") + " %");
            WidzetyRysuj();   // 📈 widżety na pulpicie - także przy schowanym oknie
            if (!win.IsVisible) return;   // schowane okno nie rysuje ani nie liczy napisów (bez pracy w tle)
            tCpu.Text = p.Cpu.ToString("0") + " %"; tGpu.Text = p.Gpu >= 0 ? p.Gpu.ToString("0") + " %" : "–";
            var nv = Nv.Ost; var kgL = (TextBlock)((StackPanel)tGpu.Parent).Children[0];   // 🎮 karta NVIDIA: temperatura i profil na kafelku (ostatni odczyt z pętli pomiarów)
            if (nv == null && ++gpuTempN % 5 == 1) gpuTempInne = GpuWin.Temp();   // inna karta (AMD, Intel, w procesorze) - temperatura z Windows co 5 s
            if (nv == null) { if (gpuTempInne > 0) tGpu.Text += " · " + gpuTempInne.ToString("0") + "°"; kgL.Text = GpuWin.Apu ? Tr("GRAFIKA W PROCESORZE") : Tr("KARTA GRAFICZNA"); }
            if (nv != null && nv.Temp >= 0) { tGpu.Text += " · " + nv.Temp.ToString("0") + "°"; kgL.Text = Tr("KARTA · ") + (Nv.Teraz.Length > 0 ? Nv.Teraz : "–"); ((Border)((StackPanel)tGpu.Parent).Parent).ToolTip = Tr("Karta ") + Nv.Nazwa + Tr(": użycie, temperatura; ") + Nv.Teraz + (Nv.Powod_.Length > 0 ? " – " + Nv.Powod_ : "") + Tr("\nKliknij: szczegóły, profile, wykres"); }
            tTemp.Text = p.Temp > 0 ? p.Temp.ToString("0") + " °C" : "–"; tTemp.Foreground = p.Temp >= s.TempLimit ? Hot : p.Temp >= s.TempLimit - 15 ? Warn : Fg;
            tTemp.ToolTip = p.Temp > 0 ? Tr("Źródło: ") + s.TempZrodlo : Tr("Temperatura nieznana – w Ustawieniach „🔑 Włącz odczyt temperatury” (czujniki wymagają uprawnień administratora) albo uruchom LibreHardwareMonitor");
            tGhz.Text = p.Ghz > 0 ? p.Ghz.ToString("0.00") + " GHz" : "–";
            // 💽 dysk: odczyt + zapis wszystkich dysków (MB/s) - ten sam pomiar, którym Auto wykrywa wczytywanie i kopiowanie
            tDysk.Text = p.DyskMBs.ToString(p.DyskMBs < 10 ? "0.0" : "0") + " MB/s"; tDysk.Foreground = p.DyskMBs > 15 || p.DyskKol >= 2 ? Warn : Fg;
            tDysk.ToolTip = Tr("Odczyt i zapis wszystkich dysków: ") + p.DyskMBs.ToString("0.0") + Tr(" MB/s · kolejka operacji: ") + p.DyskKol.ToString("0.#") + Tr(" · zajętość: ") + p.Dysk.ToString("0") + Tr(" %\nŻółte – dysk pracuje (ponad 15 MB/s albo 2+ operacje w kolejce): Auto nie zwalnia wtedy do Cichego.");
            bool studio = s.StudioProg != null && tryb != "windows";
            tStan.Text = (tryb == "pauza" ? Tr("⏸ wstrzymany") : tryb == "windows" ? Tr("● ustawienia Windows") : "● " + (tryb == "auto" ? Tr("Auto · ") : "") + Silnik.Nazwa(s.Obecny) + (studio ? " · 🎚 Studio" : "") + (p.Bateria ? Tr(" · bateria") : "")) + (TrybGry.Wlaczony ? Tr(" · 🎮 tryb gry") : "");
            tStan.ToolTip = TrybGry.Wlaczony ? Tr("🎮 Tryb gry: ") + TrybGry.Gra + Tr(" na pełnym ekranie – programy w tle spokojniej (🍃)") + (TrybGry.SzukanieWstrzymane ? Tr(", indeksowanie Windows wstrzymane") : Silnik.Admin() ? "" : Tr(", indeksowanie Windows działa dalej (wstrzymanie wymaga zgody administratora)")) + Tr(", kopia i porządki czekają do końca gry") : null;   // tylko to, co naprawdę zrobione
            tWhy.Text = "💡 " + s.Dlaczego + (s.Auto && s.Get("tryb") == "auto" ? (s.ZAi ? Tr(" · decyduje: AI") : Tr(" · decyduje: zasady") + (s.Glosow < 2 ? Tr(" (AI jeszcze się uczy – ") + s.Glosow + Tr(" z 4 głosów)") : "")) : "") + (studio ? " 🎚 Studio (" + s.StudioProg + ", " + Silnik.Nazwa(s.Obecny) + Tr("): wszystkie rdzenie czuwają, zegar od razu w górę") + (s.Obecny == Tryb.Turbo ? Tr(", stale pełny zegar") : Tr(" (bez stałego pełnego zegara – chłodniej i ciszej)")) + Tr(", priorytet Wysoki, komputer nie zaśnie. Po zamknięciu programu wszystko wraca.") : "") + (s.Blad.Length > 0 ? "  ⚠ " + s.Blad : "");
            tSub.Text = "  " + s.ProcesorNazwa + (s.Hybrydowy ? Tr(" · rdzenie wydajne + oszczędne (sterowane oba rodzaje)") : "") + (s.BazaMhz > 0 ? Tr(" · zegar bazowy ") + (s.BazaMhz / 1000).ToString("0.0") + " GHz" : "") + (s.Amd ? (s.AmdDziala ? Tr(" · moc AMD: PawnIO ✓") : s.AmdE == null ? Tr(" · moc AMD: brak modułu PawnIO") : Silnik.Admin() ? Tr(" · moc AMD: PawnIO nie odpowiada – próbuję co minutę") + (s.AmdE?.Powod.Length > 0 ? " (" + s.AmdE.Powod + ")" : "") : Tr(" · moc AMD: wymaga zgody administratora")) : "")
                + Tr(" · temperatura: ") + (p.Temp > 0 ? s.TempZrodlo + " ✓" : Tr("brak")) + (s.AmdDziala ? "\n  🔥 " + s.AmdE.Opis : s.TempE?.Hamuje != null ? "\n  🔥 Intel: " + s.TempE.Hamuje : "");
            tSub.ToolTip = s.AmdDziala ? Tr("Silnik AMD: ") + s.AmdE.Fabryczne + Tr(". Cichy – bez skoków mocy i granica temperatury 5 °C niżej; Zrównoważony – moc długotrwała do fabrycznej średniej (sam zmniejsza, gdy gorąco); Turbo – na maxa: moc bez praktycznego limitu (co najmniej 45 W, procesor sam przycina do swojego maksimum), granica temperatury z suwaka „Temperatura graniczna”. Prąd zawsze fabryczny (chroni procesor i zasilanie).") : null;
            bAdmin.Visibility = !Silnik.Admin() && petlaN > 5 && (p.Temp <= 0 || s.TempZrodlo.StartsWith(Tr("czujnik płyty")) || s.AmdE != null && !s.AmdDziala) ? Visibility.Visible : Visibility.Collapsed;
            var keys = new[] { "auto", "cichy", "zrownowazony", "turbo", "pauza", "windows" };
            for (int i = 0; i < 6; i++)
            {
                bool wyb = keys[i] == tryb, teraz = tryb == "auto" && i - 1 == (int)s.Obecny;
                kafle[i].Background = wyb ? (keys[i] == "pauza" ? B(0x3A, 0x2A, 0x0A) : On) : Card; kafle[i].BorderBrush = wyb ? (keys[i] == "pauza" ? Warn : Vi) : teraz ? Tq : Line; kafle[i].BorderThickness = new Thickness(wyb || teraz ? 2 : 1);
            }
            tPb.Text = s.Get("probalance", "1") == "1" ? "ProBalance: " + (pb.Opis.Length > 0 ? pb.Opis : "czuwa") : Tr("ProBalance wyłączony");
            // ⚠ konflikty (co 5 s: lista procesów i odczyt ustawień - lekkie)
            if (petlaN % 5 == 0 || warnSig == null)
            {
                var inne = s.Get("konflikty-ostrzegaj", "1") == "1" ? s.InneSterujace() : new List<string>(); int obce = s.ObceZmiany();
                warnProg = inne.FirstOrDefault();
                tWarn1.Text = inne.Count > 0 ? Tr("Działa ") + string.Join(", ", inne) + Tr(" – ustawia własne profile mocy. Dwa programy naraz nadpisują sobie ustawienia (skoki zegara, wentylator).") : "";
                tWarn2.Text = obce >= 3 ? Tr("Ustawienia zasilania zmienił ktoś inny ") + obce + Tr(" razy w ostatniej minucie – nie zapisuję ich w kółko (bez walki).") : "";
                ((FrameworkElement)tWarn1.Parent).Visibility = inne.Count > 0 && tryb != "pauza" ? Visibility.Visible : Visibility.Collapsed;
                ((FrameworkElement)tWarn2.Parent).Visibility = obce >= 3 && tryb != "pauza" ? Visibility.Visible : Visibility.Collapsed;
                warn.Visibility = (inne.Count > 0 || obce >= 3) && tryb != "pauza" && tryb != "windows" ? Visibility.Visible : Visibility.Collapsed; warnSig = "";
            }
            Rysuj(wykres, wykresKursor);
            var pr = s.ProgramyDane().OrderByDescending(x => x.Zawsze || x.StudioOn || x.Prio != 0).ThenByDescending(x => x.N).ToList();
            tAll.Text = Tr("⤢ Wszystkie (") + pr.Count + ")";
            var sig = string.Join("|", pr.Take(30).Select(x => x.Prog + x.TrybOpis + x.Sr.ToString("0") + x.Szczyt.ToString("0") + x.Prio + x.StudioOn + x.BezPbOn));
            if (sig != listaSig && !menuOtwarte)
            {
                listaSig = sig; lista.Children.Clear();
                if (pr.Count == 0) lista.Children.Add(T(Tr("Program uczy się – po kilku minutach pracy pojawią się tu Twoje programy."), 12, Dim));
                foreach (var x in pr.Take(30)) lista.Children.Add(Wiersz(x));
            }
            if (wszWin != null && wszWin.IsVisible && !wszWin.IsMouseOver && !menuOtwarte && petlaN % 5 == 0) WszystkieOdswiez();
        }

        // ---------- programy: wiersz listy, menu, pełna lista ----------
        static readonly Brush Sep = Velivo.VelivoTlo.Linia, Hov = Velivo.VelivoTlo.Najechane, Sel = Velivo.VelivoTlo.Zaznaczone;
        string wybrany; bool menuOtwarte;   // program z otwartym menu (podświetlony); lista nie przebudowuje się pod otwartym menu
        UIElement Wiersz(Silnik.ProgInfo x)
        {
            var d = new DockPanel { Background = x.Prog == wybrany ? Sel : Brushes.Transparent, LastChildFill = true };
            var pas = new Border { Width = 3, Background = x.Prog == wybrany ? Vi : Brushes.Transparent }; DockPanel.SetDock(pas, Dock.Left); d.Children.Add(pas);
            var opis = x.Zawsze ? x.TrybOpis.Replace(" (zawsze)", "") + Tr(" · zawsze") : x.TrybOpis + (x.N > 0 ? " · " + x.Sr.ToString("0") + " % / " + x.Szczyt.ToString("0") + " %" : "");
            var o = new TextBlock { Text = opis, FontSize = 12, Foreground = Dim, Margin = new Thickness(8, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(o, Dock.Right); d.Children.Add(o);
            var nz = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
            nz.Children.Add(new TextBlock { Text = x.Prog, FontSize = 12, Foreground = Fg, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 170, VerticalAlignment = VerticalAlignment.Center });
            void Ik(string t, string tip) => nz.Children.Add(new TextBlock { Text = t, FontSize = 12, Foreground = Fg, Margin = new Thickness(5, 0, 0, 0), ToolTip = tip, VerticalAlignment = VerticalAlignment.Center });
            if (x.StudioOn) Ik("🎚", Tr("Tryb Studio – muzyka i nagrywanie bez trzasków"));
            if (x.Prio > 0) Ik("⬆", Tr("Priorytet Wysoki")); else if (x.Prio < 0) Ik("⬇", Tr("Priorytet Niski"));
            if (x.BezPbOn) Ik("⚖✕", Tr("ProBalance nie uspokaja tego programu"));
            d.Children.Add(nz);
            var b = new Border { Child = d, BorderBrush = Sep, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 4, 0, 4), CornerRadius = new CornerRadius(4) };
            b.MouseEnter += (a, e) => { if (x.Prog != wybrany) d.Background = Hov; };
            b.MouseLeave += (a, e) => { if (x.Prog != wybrany) d.Background = Brushes.Transparent; };
            b.ContextMenu = MenuProgramu(x.Prog);
            b.ContextMenuOpening += (a, e) => { wybrany = x.Prog; d.Background = Sel; pas.Background = Vi; };   // podświetlony, póki menu otwarte
            return b;
        }

        // menu jednego programu albo kilku zaznaczonych w pełnej liście (zmiana dla wszystkich naraz)
        ContextMenu MenuProgramu(string prog, IList<string> zazn = null)
        {
            var progi = zazn != null && zazn.Count > 1 ? zazn.ToList() : new List<string> { prog };
            var cm = new ContextMenu();
            cm.Opened += (a, e) => menuOtwarte = true;
            cm.Closed += (a, e) => { menuOtwarte = false; wybrany = null; listaSig = ""; Odswiez(); };
            void Zmien(Action a) { a(); s.ZapiszNauke(); listaSig = ""; Odswiez(); WszystkieOdswiez(); }
            cm.Items.Add(new MenuItem { Header = progi.Count > 1 ? Tr("Zaznaczone programy: ") + progi.Count : prog, IsEnabled = false });
            cm.Items.Add(new Separator());
            bool z = s.Reczne.TryGetValue(prog, out var rt);
            var mt = new MenuItem { Header = Tr("Tryb") };
            bool stp; lock (s.Studio) stp = s.Studio.Contains(prog);
            foreach (Tryb t in Enum.GetValues(typeof(Tryb)))
            {
                var tt = t; var mi = new MenuItem { Header = Tr("Zawsze: ") + Silnik.Nazwa(t) + (stp && t == Tryb.Turbo ? Tr(" – miks, dużo wtyczek") : stp && t == Tryb.Zrownowazony ? Tr(" – nagrywanie, ciszej") : ""), IsChecked = z && rt == t };
                if (stp && t == Tryb.Cichy) { mi.IsEnabled = false; mi.Header = Tr("Zawsze: Cichy – niedostępny w trybie Studio (trzaski)"); }
                mi.Click += (a, e) => Zmien(() => { lock (s.Studio) foreach (var g in progi) if (!(tt == Tryb.Cichy && s.Studio.Contains(g))) s.Reczne[g] = tt; }); mt.Items.Add(mi);
            }
            var ml = new MenuItem { Header = Tr("Ucz się sam"), IsChecked = !z, IsEnabled = !stp, ToolTip = stp ? Tr("W trybie Studio tryb jest stały – najpierw wyłącz Studio") : null }; ml.Click += (a, e) => Zmien(() => { lock (s.Studio) foreach (var g in progi) if (!s.Studio.Contains(g)) s.Reczne.Remove(g); }); mt.Items.Add(ml);
            cm.Items.Add(mt);
            int pr = s.PriorytetDla(prog);   // obowiązujący (w Studio bez wyboru - Wysoki)
            var mp = new MenuItem { Header = Tr("Priorytet") };
            foreach (var (v, n) in new[] { (1, Tr("⬆ Wysoki")), (0, Tr("Normalny (bez zmian)")), (-1, Tr("⬇ Niski")) })
            { var mi = new MenuItem { Header = n + (v == 1 && stp && !s.Priorytet.ContainsKey(prog) ? " (Studio)" : ""), IsChecked = pr == v }; mi.Click += (a, e) => Zmien(() => { lock (s.Studio) foreach (var g in progi) { if (v == 0 && !s.Studio.Contains(g)) s.Priorytet.Remove(g); else s.Priorytet[g] = v; } }); mp.Items.Add(mi); }   // Normalny w Studio zapisany wprost (inaczej Studio daje Wysoki)
            cm.Items.Add(mp);
            cm.Items.Add(new Separator());
            bool st; lock (s.Studio) st = s.Studio.Contains(prog);
            var ms = new MenuItem { Header = Tr("🎚 Tryb Studio (muzyka, nagrywanie, bez trzasków)"), IsChecked = st, ToolTip = Tr("Gdy program działa: Turbo albo Zrównoważony (menu Tryb), wszystkie rdzenie czuwają, zegar od razu w górę, priorytet Wysoki, komputer nie zaśnie. Po zamknięciu programu wszystko wraca.") };
            ms.Click += (a, e) => Zmien(() => { lock (s.Studio) foreach (var g in progi) { if (st) s.Studio.Remove(g); else { s.Studio.Add(g); if (!(s.Reczne.TryGetValue(g, out var r0) && r0 == Tryb.Zrownowazony)) s.Reczne[g] = Tryb.Turbo; } } });   // Studio: domyślnie Turbo, można zmienić na Zrównoważony
            cm.Items.Add(ms);
            bool bp = s.BezPbDla(prog);
            var mb = new MenuItem { Header = Tr("⚖ Nie uspokajaj w ProBalance"), IsChecked = bp }; mb.Click += (a, e) => Zmien(() => { lock (s.Studio) foreach (var g in progi) { if (bp) s.BezPb.Remove(g); else s.BezPb.Add(g); } });
            cm.Items.Add(mb);
            cm.Items.Add(new Separator());
            var mz = new MenuItem { Header = progi.Count > 1 ? Tr("🗑 Zapomnij zaznaczone (") + progi.Count + ")" : Tr("🗑 Zapomnij program"), ToolTip = Tr("Usuwa to, czego program się nauczył, i wszystkie ustawienia tego programu") };
            mz.Click += (a, e) => { foreach (var g in progi) s.Zapomnij(g); listaSig = ""; Odswiez(); WszystkieOdswiez(); };
            cm.Items.Add(mz);
            return cm;
        }

        // ⤢ pełna lista programów: kolumny z sortowaniem (klik w nagłówek, zapamiętane), szukanie, poszerzanie kolumn, to samo menu
        Window wszWin; ListView wszLv; TextBox wszSzukaj;
        void Wszystkie()
        {
            if (wszWin != null) { wszWin.Show(); wszWin.Activate(); WszystkieOdswiez(); return; }
            wszWin = new Window { Title = Tr("Velivo Procesor – programy"), Width = 900, Height = 560, Background = Bg, Owner = win, WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = win.Icon };
            wszWin.Closing += (a, e) => { e.Cancel = true; wszWin.Hide(); };
            var root = new DockPanel { Margin = new Thickness(10) };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var h = T(Tr("klik w nagłówek – sortowanie · prawy przycisk – ustawienia programu"), 11, Dim); h.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(h, Dock.Right); top.Children.Add(h);
            wszSzukaj = new TextBox { Width = 260, Background = Card, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg, Padding = new Thickness(6, 3, 6, 3), ToolTip = Tr("🔍 Szukaj programu") };
            wszSzukaj.TextChanged += (a, e) => WszystkieOdswiez(); top.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { T("🔍 ", 13, Fg), wszSzukaj } });
            DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            var gv = new GridView { ColumnHeaderContainerStyle = NaglowekStyl() };
            foreach (var (n, prop, sort, wid) in new[] { (Tr("Program"), "Prog", "Prog", 170.0), (Tr("Tryb"), "TrybOpis", "TrybOpis", 150), (Tr("Średnio"), "SrT", "Sr", 65), (Tr("Szczyt"), "SzczytT", "Szczyt", 65), (Tr("Karta"), "KartaT", "Karta", 55), (Tr("Czas pracy"), "CzasT", "N", 80), (Tr("Priorytet"), "PrioT", "Prio", 85), ("Studio", "StudioT", "StudioOn", 60), ("ProBalance", "PbT", "BezPbOn", 80) })
            {
                var hd = new GridViewColumnHeader { Content = n, Tag = sort }; hd.Click += (a, e) => Sortuj((string)hd.Tag);
                gv.Columns.Add(new GridViewColumn { Header = hd, DisplayMemberBinding = new System.Windows.Data.Binding(prop), Width = wid });
            }
            wszLv = new ListView { View = gv, Background = Card, Foreground = Fg, BorderBrush = Line, ItemContainerStyle = WierszStyl(), SelectionMode = SelectionMode.Extended };   // Ctrl / Shift - kilka naraz
            ScrollViewer.SetHorizontalScrollBarVisibility(wszLv, ScrollBarVisibility.Disabled);   // kolumny mieszczą się w oknie - bez białego paska w bok
            wszLv.PreviewMouseRightButtonDown += (a, e) =>
            {
                var it = ItemsControl.ContainerFromElement(wszLv, e.OriginalSource as DependencyObject) as ListViewItem;
                if (it?.DataContext is Silnik.ProgInfo x)
                {   // prawy przycisk na zaznaczonym - menu dla wszystkich zaznaczonych; na innym - tylko on
                    if (!it.IsSelected) { wszLv.SelectedItems.Clear(); it.IsSelected = true; }
                    wszLv.ContextMenu = MenuProgramu(x.Prog, wszLv.SelectedItems.OfType<Silnik.ProgInfo>().Select(y => y.Prog).ToList());
                    e.Handled = true; wszLv.ContextMenu.PlacementTarget = wszLv; wszLv.ContextMenu.IsOpen = true;
                }
                else wszLv.ContextMenu = null;
            };
            root.Children.Add(wszLv);
            wszWin.Content = root; WszystkieOdswiez(); wszWin.Show();
        }
        void Sortuj(string kol)
        {
            var (k, malej) = SortTeraz(); malej = k == kol ? !malej : kol != "Prog" && kol != "TrybOpis";   // liczby od największej, nazwy od A
            s.Put("lista-sort", kol + (malej ? ":d" : ":a")); WszystkieOdswiez();
        }
        (string, bool) SortTeraz() { var a = (s.Get("lista-sort") ?? "N:d").Split(':'); return (a[0], a.Length > 1 && a[1] == "d"); }
        void WszystkieOdswiez()
        {
            if (wszLv == null) return;
            var q = wszSzukaj.Text.Trim(); var (k, malej) = SortTeraz();
            var dane = s.ProgramyDane().Where(x => q.Length == 0 || x.Prog.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            var pi = typeof(Silnik.ProgInfo).GetProperty(k) ?? typeof(Silnik.ProgInfo).GetProperty("N");
            dane = malej ? dane.OrderByDescending(x => pi.GetValue(x)) : dane.OrderBy(x => pi.GetValue(x));
            var zazn = new HashSet<string>(wszLv.SelectedItems.OfType<Silnik.ProgInfo>().Select(x => x.Prog));   // zaznaczenie (także kilku) zostaje po odświeżeniu
            var l = dane.ToList(); wszLv.ItemsSource = l; foreach (var x in l) if (zazn.Contains(x.Prog)) wszLv.SelectedItems.Add(x);
            wszWin.Title = Tr("Velivo Procesor – programy (") + l.Count + ")";
            foreach (var c in ((GridView)wszLv.View).Columns) { var hd = (GridViewColumnHeader)c.Header; var n = ((string)hd.Content).TrimEnd(' ', '▲', '▼'); hd.Content = n + ((string)hd.Tag == k ? (malej ? " ▼" : " ▲") : ""); }
        }
        // wiersz tabeli: własny wygląd (zwykły Windows - jasnoniebieskie zaznaczenie z białym tekstem), zaznaczony fioletem, pod myszą jaśniej, cienka linia
        static Style WierszStyl()
        {
            var t = new ControlTemplate(typeof(ListViewItem)); var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BorderBrushProperty, Sep); bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1)); bd.SetValue(Border.PaddingProperty, new Thickness(0, 4, 0, 4)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.AppendChild(new FrameworkElementFactory(typeof(GridViewRowPresenter))); t.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hov.Setters.Add(new Setter(Border.BackgroundProperty, Hov, "bd")); t.Triggers.Add(hov);
            var sel = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; sel.Setters.Add(new Setter(Border.BackgroundProperty, Sel, "bd")); t.Triggers.Add(sel);
            var st = new Style(typeof(ListViewItem)); st.Setters.Add(new Setter(Control.TemplateProperty, t)); st.Setters.Add(new Setter(Control.ForegroundProperty, Fg)); return st;
        }
        // nagłówek kolumny: ciemny, z uchwytem PART_HeaderGripper (bez niego kolumn nie da się poszerzać)
        static Style NaglowekStyl()
        {
            var t = new ControlTemplate(typeof(GridViewColumnHeader)); var g = new FrameworkElementFactory(typeof(Grid));
            var bd = new FrameworkElementFactory(typeof(Border)); bd.SetValue(Border.BackgroundProperty, Bg); bd.SetValue(Border.BorderBrushProperty, Line); bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 1, 1)); bd.SetValue(Border.PaddingProperty, new Thickness(8, 5, 8, 5));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); bd.AppendChild(cp); g.AppendChild(bd);
            var th = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.Thumb), "PART_HeaderGripper"); th.SetValue(FrameworkElement.WidthProperty, 6.0); th.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            th.SetValue(FrameworkElement.CursorProperty, Cursors.SizeWE); th.SetValue(UIElement.OpacityProperty, 0.0); g.AppendChild(th); t.VisualTree = g;
            var st = new Style(typeof(GridViewColumnHeader)); st.Setters.Add(new Setter(Control.TemplateProperty, t)); st.Setters.Add(new Setter(Control.ForegroundProperty, Dim)); st.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left)); st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand)); return st;
        }

        static readonly Brush Zielony = B(0x4A, 0xDE, 0x80), Zolty = B(0xFA, 0xCC, 0x15), Czerwony = B(0xF8, 0x71, 0x71);
        static Brush KolorTrybu(int t) => t == (int)Tryb.Turbo ? Czerwony : t == (int)Tryb.Zrownowazony ? Zolty : Zielony;
        // 🔥 ostrzeżenie: procesor albo karta długo (5 min) przy granicy temperatury mimo zwalniania - dymek przy zegarze, najwyżej raz na 30 min dla każdego
        int gorCpu, gorGpu; DateTime dymCpu, dymGpu;
        void Goraco(Pomiar p)
        {
            void Dymek(ref DateTime ost, string tytul, string tekst)
            {
                if ((DateTime.Now - ost).TotalMinutes < 30) return; ost = DateTime.Now;
                win.Dispatcher.BeginInvoke(new Action(() => { try { tray.ShowBalloonTip(10000, tytul, tekst, System.Windows.Forms.ToolTipIcon.Warning); } catch (Exception) { } }));
            }
            gorCpu = p.Temp > 0 && p.Temp >= s.TempLimit - 2 ? gorCpu + 1 : 0;
            if (gorCpu >= 300) Dymek(ref dymCpu, Tr("Procesor gorący od 5 minut"), Tr("Procesor ma ") + p.Temp.ToString("0") + Tr(" °C (granica ") + s.TempLimit.ToString("0") + Tr(" °C), mimo zwalniania. Sprawdź wentylację – otwory wentylacyjne, kurz, laptop na miękkim podłożu."));
            var nv = Nv.Ost; double gr = Nv.Profil(s) == "auto" ? s.GetD("gpu-temp", 80) + 3 : 87;
            gorGpu = nv != null && nv.Temp >= gr ? gorGpu + 1 : 0;
            if (gorGpu >= 300) Dymek(ref dymGpu, Tr("Karta graficzna gorąca od 5 minut"), Tr("Karta ma ") + nv.Temp.ToString("0") + " °C" + (Nv.Profil(s) == "auto" ? Tr(" – powyżej Twojej granicy ") + s.GetD("gpu-temp", 80).ToString("0") + Tr(" °C, choć Auto zwalnia") : "") + Tr(". Sprawdź wentylację albo wybierz niższą granicę w oknie karty."));
        }

        // makieta-procesor-wykres-2min.html: osie (lewa % procesora, prawa °C), siatka, oś czasu; liczby tylko po najechaniu kursorem
        double wykresKursor = -1;
        // legenda wykresu: każdy opis w kolorze swojej linii (okno i widżet)
        TextBlock Legenda()
        {
            var lg = T("", 11, Dim);
            foreach (var (t, c) in new (string, Brush)[] { (Tr("procesor: "), null), (Tr("Cichy"), Zielony), (" / ", null), (Tr("Zrównoważony"), Zolty), (" / ", null), ("Turbo", Czerwony), (" · ", null), (Tr("tryb Auto"), Vi), (" · ", null), (Tr("temperatura"), Warn), (" · ", null), ("ProBalance", Ok), (" · ", null), ("odczyt", B(0x38, 0xBD, 0xF8)), (" / ", null), (Tr("zapis dysku"), B(0xF4, 0x72, 0xB6)), (Tr(" · najedź kursorem – wartości"), null) })   // krótko - miejsce na pasek dysku bez powiększania okna
                lg.Inlines.Add(c == null ? new System.Windows.Documents.Run(t) : new System.Windows.Documents.Run(t) { Foreground = c });
            return lg;
        }
        void RysujWykres() => Rysuj(wykres, wykresKursor);
        // mini = widżet: sam wykres bez podpisów osi (wartości, skala i czas w okienku po najechaniu)
        void Rysuj(Canvas cv, double kur, bool mini = false)
        {
            cv.Children.Clear(); double W = Math.Max(120, cv.ActualWidth); int n = hCpu.Length;
            double x0 = mini ? 22 : 42, y0 = mini ? 5 : 9, h = mini ? 58 : 74, dH = mini ? 24 : 30; double w = W - x0 - (mini ? 28 : 32), d0 = y0 + h + (mini ? 5 : 8), dm = d0 + dH / 2;   // miejsce na podpisy osi; 💽 pasek dysku pod wykresem (makieta-procesor-wykres-dysk.html, A)
            double X(int i) => x0 + w * i / (n - 1);
            bool osie;   // widżet: tylko liczby osi po lewej i prawej (bez czasu i podpisów)
            TextBlock Os(string t, double x, double y, int wyr) { var b = T(t, mini ? 8.5 : 9.5, Dim); b.TextWrapping = TextWrapping.NoWrap; b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); Canvas.SetLeft(b, wyr < 0 ? x - b.DesiredSize.Width : wyr == 0 ? x - b.DesiredSize.Width / 2 : x); Canvas.SetTop(b, y - b.DesiredSize.Height / 2); if (!mini || osie) cv.Children.Add(b); return b; }
            var siatka = B(0x20, 0x28, 0x38);
            osie = true; for (int k = 0; k <= 4; k++) { double y = y0 + k * h / 4; cv.Children.Add(new Line { X1 = x0, X2 = x0 + w, Y1 = y, Y2 = y, Stroke = siatka }); Os((100 - k * 25).ToString(), x0 - 4, y, -1); Os((100 - k * 25) + "°", x0 + w + 4, y, 1); } osie = false;
            cv.Children.Add(new Line { X1 = x0 + w / 2, X2 = x0 + w / 2, Y1 = y0, Y2 = y0 + h, Stroke = siatka });
            Os(Tr("−2 min"), x0, d0 + dH + 10, 1); Os("−1 min", x0 + w / 2, d0 + dH + 10, 0); Os(Tr("teraz"), x0 + w, d0 + dH + 10, -1);
            // 💽 dysk: odczyt w górę, zapis w dół od środka paska, każdy własną skalą (największy z 2 minut)
            Brush cR = B(0x38, 0xBD, 0xF8), cW = B(0xF4, 0x72, 0xB6);
            double mr = Math.Max(1, hRd.Max()), mw = Math.Max(1, hWr.Max());
            cv.Children.Add(new Rectangle { Width = w, Height = dH, Fill = B(0x0F, 0x12, 0x19) }); Canvas.SetLeft(cv.Children[cv.Children.Count - 1], x0); Canvas.SetTop(cv.Children[cv.Children.Count - 1], d0);
            cv.Children.Add(new Line { X1 = x0, X2 = x0 + w, Y1 = dm, Y2 = dm, Stroke = siatka });
            Polygon Pole(double[] a, double mx, int kier, Brush c) { var pg = new Polygon { Fill = c, Opacity = 0.75 }; pg.Points.Add(new Point(x0, dm)); for (int i = 0; i < n; i++) pg.Points.Add(new Point(X(i), dm + kier * (dH / 2 - 1) * a[(hPos + i) % n] / mx)); pg.Points.Add(new Point(x0 + w, dm)); return pg; }
            cv.Children.Add(Pole(hRd, mr, -1, cR)); cv.Children.Add(Pole(hWr, mw, 1, cW));
            { var o = Os("odczyt", x0 - 4, d0 + 6, -1); o.Foreground = cR; o = Os("zapis", x0 - 4, d0 + dH - 6, -1); o.Foreground = cW; }
            double rT = hRd[(hPos + n - 1) % n], wT = hWr[(hPos + n - 1) % n];   // po prawej: teraz (skala paska - największy z 2 minut, w okienku pod kursorem)
            osie = true; { var o = Os(rT.ToString(rT < 10 ? "0.0" : "0"), x0 + w + 4, d0 + 6, 1); o.Foreground = cR; o = Os(wT.ToString(wT < 10 ? "0.0" : "0"), x0 + w + 4, d0 + dH - 6, 1); o.Foreground = cW; } osie = false; Os("MB/s", x0 + w + 4, dm, 1);
            // linie zbierane jako punkty, rysowane na końcu jako gładkie krzywe (bez kantów)
            var linie = new List<Polyline>();
            Polyline L(Brush c, double th) { var pl = new Polyline { Stroke = c, StrokeThickness = th }; linie.Add(pl); return pl; }
            // ⚖ ProBalance: pionowa linia w chwili, gdy uspokoił program w tle (jak Process Lasso)
            for (int i = 1; i < n; i++)
            {
                int c = hPb[(hPos + i) % n], c0 = hPb[(hPos + i - 1) % n]; if (c <= c0) continue;
                cv.Children.Add(new Line { X1 = X(i), X2 = X(i), Y1 = y0, Y2 = y0 + h, Stroke = Ok, StrokeThickness = 1, Opacity = 0.8 });
            }
            var lt = L(Warn, 1); lt.StrokeDashArray = new DoubleCollection { 3, 2 };
            // procesor: jedna linia w kolorze trybu w danej chwili (zielona Cichy, żółta Zrównoważony, czerwona Turbo) - odcinki stykają się w punktach
            Polyline lc = null; int tr0 = -1;
            for (int i = 0; i < n; i++)
            {
                int j = (hPos + i) % n; var pt = new Point(X(i), y0 + h - hCpu[j] / 100 * h);
                if (hTryb[j] != tr0) { var prev = lc; tr0 = hTryb[j]; lc = L(KolorTrybu(tr0), 2); if (prev != null && prev.Points.Count > 0) lc.Points.Add(prev.Points[prev.Points.Count - 1]); }
                lc.Points.Add(pt);
                if (hTemp[j] > 0) lt.Points.Add(new Point(X(i), y0 + h - Math.Min(100, hTemp[j]) / 100 * h));
            }
            // 🧠 fiolet: tryb wybrany przez automatykę (schodki: dół Cichy, środek Zrównoważony, góra Turbo) - tylko gdy działało Auto
            Polyline lm = null;
            for (int i = 0; i < n; i++)
            {
                int j = (hPos + i) % n; if (!hAuto[j]) { lm = null; continue; }
                if (lm == null) { lm = L(Vi, 1.5); lm.Opacity = 0.85; }
                lm.Points.Add(new Point(X(i), y0 + h - 6 - hTryb[j] * (h - 12) / 2));
            }
            foreach (var pl in linie)
                if (pl.Points.Count > 1)
                    cv.Children.Add(new System.Windows.Shapes.Path { Data = Gladka(pl.Points, y0, y0 + h), Stroke = pl.Stroke, StrokeThickness = pl.StrokeThickness, StrokeDashArray = pl.StrokeDashArray, Opacity = pl.Opacity,
                        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            // 🖱 kursor: pionowa linia i okienko z wartościami z tamtej chwili
            if (kur < x0 || kur > x0 + w) { if (mini) InfoMini(cv, null, 0); return; }   // okienko chowane tylko, gdy kursor zszedł (wcześniej co ruch: zamknij-otwórz = mruganie)
            int hi = (int)Math.Round((kur - x0) * (n - 1) / w), jh = (hPos + hi) % n, sek = n - 1 - hi; double xk = X(hi);
            cv.Children.Add(new Line { X1 = xk, X2 = xk, Y1 = y0, Y2 = d0 + dH, Stroke = Fg, StrokeDashArray = new DoubleCollection { 3, 2 } });
            var tb = T("", 11.5, Fg, FontWeights.SemiBold); tb.TextWrapping = TextWrapping.NoWrap;
            void Wiersz(Brush c, string t) { tb.Inlines.Add(new System.Windows.Documents.Run("\n● ") { Foreground = c }); tb.Inlines.Add(new System.Windows.Documents.Run(t)); }
            tb.Inlines.Add(new System.Windows.Documents.Run(sek == 0 ? Tr("teraz") : "−" + (sek / 60) + ":" + (sek % 60).ToString("00") + " min") { Foreground = Dim, FontWeight = FontWeights.Normal });
            Wiersz(KolorTrybu(hTryb[jh]), Tr("procesor ") + hCpu[jh].ToString("0") + " %");
            if (hTemp[jh] > 0) Wiersz(Warn, hTemp[jh].ToString("0") + " °C");
            Wiersz(cR, Tr("odczyt dysku ") + hRd[jh].ToString(hRd[jh] < 10 ? "0.0" : "0") + " MB/s"); Wiersz(cW, Tr("zapis dysku ") + hWr[jh].ToString(hWr[jh] < 10 ? "0.0" : "0") + " MB/s");
            Wiersz(Vi, Tr("tryb ") + Silnik.Nazwa((Tryb)hTryb[jh]) + (hAuto[jh] ? " (Auto)" : ""));
            if (hi > 0 && hPb[jh] > hPb[(hPos + hi - 1) % n]) Wiersz(Ok, Tr("ProBalance uspokoił program w tle"));
            var bx = new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 3, 7, 4), Child = tb };
            bx.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (mini) { InfoMini(cv, bx, xk); return; }
            Canvas.SetLeft(bx, xk + 10 + bx.DesiredSize.Width > x0 + w ? xk - 10 - bx.DesiredSize.Width : xk + 10); Canvas.SetTop(bx, y0 + 2); cv.Children.Add(bx);
        }
        // 📈 widżety na pulpicie: te same wykresy co w oknach - „Ostatnie 2 minuty” (procesor) i „Ostatnie 5 minut” (karta NVIDIA); z legendą i wartościami
        //    po najechaniu, przeciągane, pozycja i „na wierzchu” zapamiętane osobno dla każdego, odświeżane co sekundę także przy schowanym oknie
        sealed class Wid { public Window W; public Action Rys; }
        readonly Dictionary<string, Wid> widzety = new Dictionary<string, Wid>();
        const double WidW = 250, WidH = 104;
        // okienko z wartościami w widżecie: osobne okienko pod widżetem (w małym widżecie nie mieści się), bx = null - schowaj
        static void InfoMini(Canvas cv, FrameworkElement bx, double xk)
        {
            var pp = cv.Tag as System.Windows.Controls.Primitives.Popup;
            if (bx == null) { if (pp != null) pp.IsOpen = false; return; }
            if (pp == null) cv.Tag = pp = new System.Windows.Controls.Primitives.Popup { PlacementTarget = cv, Placement = System.Windows.Controls.Primitives.PlacementMode.Relative, AllowsTransparency = true, StaysOpen = true, IsHitTestVisible = false };
            pp.Child = bx; bx.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double ph = bx.DesiredSize.Height;
            // nigdy na widżecie ani pod kursorem: pod widżetem, a gdy brak miejsca (pasek zadań) - nad nim
            var w = Window.GetWindow(cv); bool pod = w == null || w.Top + w.ActualHeight + ph + 10 <= SystemParameters.WorkArea.Bottom;
            pp.HorizontalOffset = Math.Max(0, Math.Min(xk - bx.DesiredSize.Width / 2, cv.ActualWidth - bx.DesiredSize.Width));
            pp.VerticalOffset = pod ? cv.ActualHeight + 8 : -ph - 8;
            if (!pp.IsOpen) pp.IsOpen = true;
        }
        static string WidKlucz(string k) => k == "cpu" ? "widzet" : "widzet-" + k;
        bool WidzetWidac(string k) => widzety.TryGetValue(k, out var x) && x.W.IsVisible;
        // czynność na ikonach pulpitu z wynikiem słowami (dymek przy zegarze); błąd - powód, nie cisza
        void PulpitAkcja(Func<string> f)
        {
            string w; try { w = f(); } catch (Exception ex) { w = Tr("Nie udało się odczytać pulpitu Windows: ") + ex.Message; }
            try { tray.ShowBalloonTip(6000, Tr("Ikony pulpitu"), w, System.Windows.Forms.ToolTipIcon.Info); } catch (Exception) { }
        }

        void WidzetyRysuj() { foreach (var x in widzety.Values) if (x.W.IsVisible) x.Rys(); }
        void Widzet(string k, bool on)
        {
            var p = WidKlucz(k); s.Put(p, on ? "1" : "0");
            if (!on) { if (widzety.TryGetValue(k, out var z)) z.W.Hide(); return; }
            if (!widzety.TryGetValue(k, out var wd))
            {
                var sp = new StackPanel(); double kur = -1; Canvas cv; double W;
                // sam wykres, bez tytułu i legendy (właściciel: co jest co - pokazuje okienko po najechaniu kursorem)
                // oba tej samej wielkości (makieta-procesor-widzety-magnes.html) - przyklejone tworzą równy pasek
                cv = new Canvas { Height = WidH - 8, ClipToBounds = true, Background = Brushes.Transparent }; sp.Children.Add(cv); W = WidW;
                wd = new Wid(); widzety[k] = wd;
                wd.Rys = () => { if (k == "gpu") RysujGpu(cv, kur, true); else Rysuj(cv, kur, true); };
                cv.MouseMove += (a, e) => { kur = e.GetPosition(cv).X; wd.Rys(); }; cv.MouseLeave += (a, e) => { kur = -1; wd.Rys(); }; cv.SizeChanged += (a, e) => wd.Rys();
                sp.Effect = Velivo.VelivoTlo.WidzetCien(); var bx = new Border { Background = Velivo.VelivoTlo.WidzetTlo, BorderBrush = Velivo.VelivoTlo.WidzetRamka, BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(9), Padding = new Thickness(0, 3, 0, 3), Child = sp };   // 🪟 przezroczysty
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                bool okX = double.TryParse(s.Get(p + "-x"), System.Globalization.NumberStyles.Float, ci, out var x), okY = double.TryParse(s.Get(p + "-y"), System.Globalization.NumberStyles.Float, ci, out var y);
                var wa = SystemParameters.WorkArea;
                bool jest = okX && okY && x > SystemParameters.VirtualScreenLeft - 100 && x < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 50 && y > SystemParameters.VirtualScreenTop - 20 && y < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 50;
                var w = wd.W = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Width = W, Height = WidH,
                    Topmost = s.Get(p + "-wierzch", "1") == "1", Title = k == "gpu" ? Tr("Velivo Procesor – wykres karty") : Tr("Velivo Procesor – wykres"), Content = bx, WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = jest ? x : wa.Right - W - 16, Top = jest ? y : wa.Top + 16 + (k == "gpu" ? 260 : 0) };
                w.IsVisibleChanged += (a, e) => { if (!w.IsVisible) InfoMini(cv, null, 0); };   // schowany widżet - bez wiszącego okienka z wartościami
                // 🧲 przeciąganie z magnesem (wspólny dla wszystkich widżetów Velivo - src/WidzetMagnes.cs)
                Velivo.WidzetMagnes.Podlacz(w, (l, t) => { s.Put(p + "-x", l.ToString(ci)); s.Put(p + "-y", t.ToString(ci)); }, () => { if (k == "gpu") OknoGpu(); else Pokaz(); });
                WidzetWOrbicie.Podlacz(w);
                // 🖱 rolka: przezroczystość 25–100 % (zapamiętana osobno dla każdego widżetu)
                w.Opacity = double.TryParse(s.Get(p + "-przezr"), System.Globalization.NumberStyles.Float, ci, out var op) ? Math.Max(0.25, Math.Min(1, op)) : 1;
                bx.MouseWheel += (a, e) => { w.Opacity = Math.Round(Math.Max(0.25, Math.Min(1, w.Opacity + (e.Delta > 0 ? 0.05 : -0.05))), 2); s.Put(p + "-przezr", w.Opacity.ToString(ci)); e.Handled = true; };
                var cm = new ContextMenu();   // podpowiedź w menu, nie jako dymek nad wykresem (mrugał przy każdym ruchu myszki)
                cm.Items.Add(new MenuItem { Header = Tr("Przeciągnij – przesuń (przykleja się) · rolka – przezroczystość · dwuklik – ") + (k == "gpu" ? Tr("okno karty") : Tr("okno programu")), IsEnabled = false });
                cm.Items.Add(new Separator());
                MenuItem Mi(string h, Action a2) { var i = new MenuItem { Header = h }; i.Click += (o, e) => a2(); cm.Items.Add(i); return i; }
                var top = Mi(Tr("Zawsze na wierzchu"), () => { w.Topmost = !w.Topmost; s.Put(p + "-wierzch", w.Topmost ? "1" : "0"); }); top.IsCheckable = true;
                cm.Opened += (o, e) => top.IsChecked = w.Topmost;
                if (k == "gpu") Mi(Tr("🎮 Otwórz okno karty graficznej"), OknoGpu); else Mi(Tr("🪟 Otwórz okno Velivo Procesor"), Pokaz);
                Mi(Tr("✕ Schowaj widżet"), () => Widzet(k, false));
                bx.ContextMenu = cm;
            }
            wd.W.Show(); wd.Rys();
        }
        // krzywa przez punkty (Catmull-Rom → Béziera): gładkie przejścia zamiast kantów, bez wychodzenia poza wykres
        static Geometry Gladka(PointCollection p, double gora, double dol)
        {
            var f = new PathFigure { StartPoint = p[0] }; var seg = new PolyBezierSegment();
            Point Y(Point q) => new Point(q.X, Math.Max(gora, Math.Min(dol, q.Y)));
            for (int i = 0; i < p.Count - 1; i++)
            {
                Point p0 = p[Math.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Math.Min(p.Count - 1, i + 2)];
                seg.Points.Add(Y(new Point(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6)));
                seg.Points.Add(Y(new Point(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6)));
                seg.Points.Add(p2);
            }
            f.Segments.Add(seg); var g = new PathGeometry(); g.Figures.Add(f); g.Freeze(); return g;
        }

        // cztery kafelki pomiarów
        sealed class Kafelki
        {
            public readonly Grid Panel = new Grid(); int i;
            public Kafelki(int n) { for (int k = 0; k < n; k++) Panel.ColumnDefinitions.Add(new ColumnDefinition()); }
            public TextBlock Add(string n)
            {
                var sp = new StackPanel(); sp.Children.Add(T(n, 10, Dim)); var v = T("–", 20, Fg, FontWeights.SemiBold); sp.Children.Add(v);
                var b = Box(sp); Grid.SetColumn(b, i++); Panel.Children.Add(b); return v;
            }
        }
    }
}
