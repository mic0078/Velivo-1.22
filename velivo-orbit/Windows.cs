using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoOrbit
{
    // 🪟 rozmowa z Windows: co teraz działa, uruchamianie, przejście do programu, zamykanie, kosz
    static class Win
    {
        delegate bool Okna(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(Okna f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr r, IntPtr po, string kl, string t);
        internal static IntPtr Nastepne(IntPtr po, string klasa) => FindWindowEx(IntPtr.Zero, po, klasa, null);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool d, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int cb);
        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernacja, bool wymus, bool bezBudzenia);
        internal static void Uspij() => ThreadPool.QueueUserWorkItem(_ => SetSuspendState(false, false, false));
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Operacja { internal IntPtr H; internal uint Co; internal string Skad, Dokad; internal ushort Fl; internal bool Przerwano; internal IntPtr Mapa; internal string Tytul; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref Operacja o);

        // okna programów użytkownika: plik programu -> okna (bez okien pomocniczych i ukrytych aplikacji sklepu)
        internal static Dictionary<string, List<IntPtr>> Dzialajace()
        {
            var w = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase); uint ja = (uint)Process.GetCurrentProcess().Id;
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0 || GetWindow(h, 4) != IntPtr.Zero || (GetWindowLong(h, -20) & 0x80) != 0) return true;
                try { if (DwmGetWindowAttribute(h, 14, out var ukryte, 4) == 0 && ukryte != 0) return true; } catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException) { }
                GetWindowThreadProcessId(h, out var pid); if (pid == ja) return true;
                var s = Program(h); if (s != "" && !((GetWindowLong(h, -20) & 0x8) != 0 && Przestrzen.DoZrzutow(s))) { if (!w.TryGetValue(s, out var o)) w[s] = o = new List<IntPtr>(); o.Add(h); }
                return true;
            }, IntPtr.Zero);
            return w;
        }
        static bool Widac(IntPtr h, int ex)
        {
            if (!IsWindowVisible(h) || (ex & 0x80) != 0) return false; GetWindowThreadProcessId(h, out var pid); if (pid == _ja) return false;
            try { return DwmGetWindowAttribute(h, 14, out var ukryte, 4) != 0 || ukryte == 0; } catch (Exception ex2) when (ex2 is DllNotFoundException || ex2 is EntryPointNotFoundException) { return true; }
        }
        static readonly uint _ja = (uint)Process.GetCurrentProcess().Id;
        // okna, które program mógł właśnie otworzyć - także te bez miejsca na pasku zadań (mają niewidocznego właściciela)
        internal static List<IntPtr> Widzety(Func<IntPtr, bool> to) { var l = new List<IntPtr>(); EnumWindows((h, p) => { if (IsWindowVisible(h) && to(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
        internal static List<IntPtr> Otwarte() { var l = new List<IntPtr>(); EnumWindows((h, p) => { int ex = GetWindowLong(h, -20); var w = GetWindow(h, 4); if (GetWindowTextLength(h) > 0 && (ex & 0x08000008) == 0 && (w == IntPtr.Zero || !IsWindowVisible(w)) && Widac(h, ex)) l.Add(h); return true; }, IntPtr.Zero); return l; }
        // okna pomocnicze: celowo nie zabierają klawiatury (klawiatura ekranowa) i nie są „zawsze na wierzchu”
        // widoczne okna z nazwą albo paskiem tytułu, także te bez miejsca na pasku Windows; od wierzchu
        internal static List<IntPtr> Widoczne() { var l = new List<IntPtr>(); EnumWindows((h, p) => { if (IsWindowVisible(h) && !IsIconic(h) && ((GetWindowLong(h, -16) & 0xC00000) == 0xC00000 || GetWindowTextLength(h) > 0)) l.Add(h); return true; }, IntPtr.Zero); return l; }
        internal static List<IntPtr> Pomocnicze() { var l = new List<IntPtr>(); EnumWindows((h, p) => { int ex = GetWindowLong(h, -20); if ((ex & 0x08000008) == 0x08000000 && GetWindowTextLength(h) > 0 && Widac(h, ex)) l.Add(h); return true; }, IntPtr.Zero); return l; }
        // plik programu, do którego należy okno; "" = Windows nie pozwala sprawdzić
        internal static string Program(IntPtr h)
        {
            GetWindowThreadProcessId(h, out var pid); return PlikProcesu(pid);
        }
        // aplikacje ze sklepu mają wspólny plik okna, więc każdą rozróżnia jej identyfikator; inaczej dwie zapisywały się jako jedna
        internal static string KluczOkna(IntPtr h) { var s = Program(h); if (!s.EndsWith("\\applicationframehost.exe", StringComparison.OrdinalIgnoreCase)) return s; var a = Aumid(h); return a == "" ? s : "app:" + a; }
        // program ze sklepu poznaje się po identyfikatorze, nie po pliku: ma go okno albo proces. "" = zwykły program
        internal static string Aumid(IntPtr h)
        {
            try
            {
                var g = new Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"); if (SHGetPropertyStoreForWindow(h, ref g, out var s) == 0 && s != null) { var k = new KluczW { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), P = 5 }; if (s.GetValue(ref k, out var v) == 0) try { if (v.Vt == 31) { var t = Marshal.PtrToStringUni(v.P); if (!string.IsNullOrEmpty(t)) return t; } } finally { PropVariantClear(ref v); } }
                GetWindowThreadProcessId(h, out var pid); var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return ""; try { int n = 512; var b = new StringBuilder(n); return GetApplicationUserModelId(p, ref n, b) == 0 ? b.ToString() : ""; } finally { CloseHandle(p); }
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is EntryPointNotFoundException) { return ""; }
        }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KluczW { internal Guid F; internal int P; }
        [StructLayout(LayoutKind.Sequential)] struct WartoscW { internal short Vt, R1, R2, R3; internal IntPtr P, P2; }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IWlasciwosci { void A1(); void A2(); [PreserveSig] int GetValue(ref KluczW k, out WartoscW v); }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid g, out IWlasciwosci s);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref WartoscW v);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref int n, StringBuilder b);
        internal static string PlikProcesu(uint pid)
        {
            var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return "";
            try { var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(p); }
        }
        [StructLayout(LayoutKind.Sequential)] struct Zasil { internal byte Prad, Flaga, Procent, Rez; internal int Czas, Pelny; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Zasil z);
        // ile procent baterii i czy jest prąd; −1 = komputer bez baterii
        internal static (int procent, bool prad) Prad() => GetSystemPowerStatus(out var z) && z.Flaga != 255 && (z.Flaga & 128) == 0 && z.Procent <= 100 ? (z.Procent, z.Prad == 1) : (-1, false);
        internal static string Plik(string s) => s.Substring(s.LastIndexOfAny(new[] { '\\', '/' }) + 1);   // jak Path.GetFileName, ale adres skrótu z niedozwolonym znakiem nie jest błędem
        internal static bool Zwiniete(IntPtr h) => IsIconic(h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
        internal static void Zwin(IntPtr h) { if (IsWindowVisible(h)) ShowWindowAsync(h, 7); }   // 7 = bez wyciągania na wierzch następnego programu
        [StructLayout(LayoutKind.Sequential)] struct Ramka { internal int L, T, R, B; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Ramka r);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);
        // przeglądarki przestają rysować okno, którego nie widać ani kawałka: 4 punkty wystają spod programu, który stanie nad nim (przywrócone wraca dokładnie na miejsce)
        internal static void Uchyl(IntPtr h) { if (GetWindowRect(h, out var r)) SetWindowPos(h, IntPtr.Zero, r.L - 4, r.T, 0, 0, 0x1 | 0x4 | 0x10 | 0x4000); }
        internal static void Rozwin(IntPtr h) => ShowWindowAsync(h, 4);   // 4 = na swoje miejsce, bez zabierania klawiatury
        internal static int Pid(IntPtr h) { GetWindowThreadProcessId(h, out var p); return (int)p; }
        internal static bool Istnieje(IntPtr h) => IsWindowVisible(h);   // także zwinięte; schowane przez sam program nie
        internal static bool Widoczne(IntPtr h) => IsWindowVisible(h) && !IsIconic(h);
        internal static string Tytul(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        internal static IntPtr NaWierzchu() => GetForegroundWindow();
        internal static bool MaKlawiature(IntPtr h) => GetForegroundWindow() == h;
        // Windows potrafi odmówić oddania klawiatury, gdy uzna, że ostatnie kliknięcie nie było u nas. Pusty ruch myszy (zero punktów) robi z nas ostatniego, i wtedy oddaje
        [StructLayout(LayoutKind.Sequential)] struct RuchMyszy { internal int Typ; internal MyszWe M; } [StructLayout(LayoutKind.Sequential)] struct MyszWe { internal int X, Y; internal uint Dane, Co, Czas; internal IntPtr Extra; }
        [DllImport("user32.dll")] static extern uint SendInput(uint ile, RuchMyszy[] co, int rozmiar);
        internal static bool WezKlawiature(IntPtr h) { if (MaKlawiature(h)) return true; Zastoj.Slad("klawiatura dla " + Plik(Program(h))); if (SetForegroundWindow(h) && MaKlawiature(h)) return true; SendInput(1, new[] { new RuchMyszy() }, Marshal.SizeOf(typeof(RuchMyszy))); SetForegroundWindow(h); return MaKlawiature(h); }
        // na wierzchu jest już jakiś program (nie Orbit, nie pulpit i nie chwila przerwy między oknami)
        internal static bool InnyNaWierzchu()
        {
            var h = GetForegroundWindow(); if (h == IntPtr.Zero || !IsWindowVisible(h)) return false; GetWindowThreadProcessId(h, out var pid); if (pid == (uint)Process.GetCurrentProcess().Id) return false;
            var k = new StringBuilder(64); GetClassName(h, k, 64); var n = k.ToString(); return n != "Progman" && n != "WorkerW" && n != "Shell_TrayWnd";
        }
        // Orbit jest na wierzchu, więc może oddać to prawo każdemu programowi (-1), także temu, który już działa w tle
        internal static void PozwolNaWierzch() => AllowSetForegroundWindow(-1);
        // tylko okno, które jest otwarte: schowanego przez sam program nie wolno pokazać za niego (byłoby czarne) - takie otwiera się programem
        // ShowWindow czeka, aż cudzy program odpowie: zajęty Claude albo odtwarzacz zatrzymywał całe okno Orbita, aż Windows proponował je zamknąć (właściciel 2026-12-27). Prosimy więc bez czekania, a chwila zapasu jest po to, żeby zwykły program był już rozwinięty, gdy liczymy mu miejsce
        internal static void Pokaz(IntPtr h)
        {
            if (!IsWindowVisible(h)) return; Zastoj.Krok("pokazywanie " + Plik(Program(h))); if (IsIconic(h)) { ShowWindowAsync(h, 9); for (int i = 0; i < 20 && IsIconic(h) && !IsHungAppWindow(h); i++) Thread.Sleep(10); } SetForegroundWindow(h);
        }
        // jak krzyżyk: program sam pyta o niezapisane. Okna programu uruchomionego jako administrator Windows nie daje zamknąć zwykłemu programowi - wtedy pyta Okno (właściciel 2026-12-25: Velivo Procesor)
        internal static void Zamknij(IEnumerable<IntPtr> l) { Dzwiek.Graj("zamkniecie"); var nie = l.Where(h => !Wyslij(h)).ToList(); if (nie.Count > 0) Odmowa?.Invoke(nie); }
        internal static Action<List<IntPtr>> Odmowa; internal static Func<IntPtr, bool> Wyslij = h => PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero) || Marshal.GetLastWin32Error() != 5;
        internal static bool Jest(IntPtr h) => IsWindowVisible(h);
        // osobne uruchomienie Orbita z uprawnieniami (okno zgody Windows) zamyka dokładnie te okna i się kończy; null = zrobione
        internal static Func<List<IntPtr>, string> ZamknijZaZgoda = l =>
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Paczka.Jest ? Sluza.Kopia() : Paczka.Ja, "--zamknij " + string.Join(" ", l.Select(h => h.ToInt64()))) { UseShellExecute = true, Verb = "runas" })) return p == null || p.WaitForExit(15000) && p.ExitCode == 0 ? null : Tr("Windows nie pozwolił zamknąć tego programu"); }
            catch (System.ComponentModel.Win32Exception ex) { if (ex.NativeErrorCode != 1223) Dziennik.Blad(ex, "zamykanie za zgodą"); return Tr(ex.NativeErrorCode == 1223 ? "Bez zgody program zostaje otwarty" : "Windows nie pozwolił zamknąć tego programu"); }
        };
        internal static int ZamknijTe(IEnumerable<string> l) { int k = 0; foreach (var s in l) if (!long.TryParse(s, out var n) || !Wyslij(new IntPtr(n))) k = 1; return k; }

        // uruchamia Windows (osobny wątek: skrót do wyłączonego dysku sieciowego nie zatrzymuje kręgów); wynik: null = dobrze, "" = użytkownik zrezygnował, inaczej powód
        static readonly object _srodowisko = new object();
        internal static void Uruchom(string co, bool admin, Action<string> wynik, string arg = null, string strony = null)
        {
            var t = new Thread(() =>
            {
                string p = null;
                try
                {
                    bool powloka = co.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
                    if (strony == null && Paczka.PrzezPulpit(co, arg, admin ? "runas" : "")) { wynik(null); return; }
                    // polecenie dla silnika stron programu za osłoną: zmienna trafia tylko do niego
                    lock (_srodowisko) try { if (strony != null) Environment.SetEnvironmentVariable(SilnikStron.Zmienna, strony); using (Process.Start(new ProcessStartInfo(powloka ? "explorer.exe" : co, powloka ? co : arg ?? "") { UseShellExecute = true, Verb = admin ? "runas" : "" })) { } } finally { if (strony != null) Environment.SetEnvironmentVariable(SilnikStron.Zmienna, null); }
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { p = ""; }
                catch (Exception ex) { Dziennik.Blad(ex, "otwieranie"); p = ex.Message; }
                wynik(p);
            }) { IsBackground = true, Name = "Velivo-otwieranie" };
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // do kosza Windows - zawsze do odzyskania; null = zrobione
        // s: jedna ścieżka albo kilka rozdzielonych znakiem 0
        internal static string Usun(string s, bool doKosza, IntPtr okno = default(IntPtr))
        {
            var o = new Operacja { H = okno, Co = 3, Skad = s + "\0", Fl = (ushort)((doKosza ? 0x40 | 0x4000 : 0) | 0x10 | 0x400 | 0x4) };   // bez okien Windows (pytanie zadaje Velivo); wyjątek 0x4000: rzecz za duża do kosza - wtedy Windows ostrzega, że zniknie na zawsze
            int k = SHFileOperation(ref o); return k == 0 && !o.Przerwano ? null : Tr(doKosza ? "Windows nie pozwolił przenieść tego do kosza" : "Windows nie pozwolił tego usunąć");
        }
    }
}
