using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🌌 przestrzeń programów: okno programu wypełnia ekran nad naszą listwą, jego pasek tytułu chowa się za górną krawędzią, pasek Windows zostaje pod listwą.
    // Samych programów nie zmieniamy (żadnych stylów ani wstrzykiwania) - tylko miejsce i rozmiar okna; pierwotne miejsce jest zapisane i wraca przy zamknięciu, także po awarii.
    sealed class Przestrzen : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Prostokat { internal int L, T, R, B; internal int W => R - L; internal int H => B - T; }
        [StructLayout(LayoutKind.Sequential)] struct Miejsce { internal int Dl, Fl, Jak, MinX, MinY, MaxX, MaxY; internal Prostokat P; }
        [StructLayout(LayoutKind.Sequential)] struct Monitor { internal int Dl; internal Prostokat Caly, Roboczy; internal int Fl; }
        delegate void Zdarzenie(IntPtr hook, uint co, IntPtr h, int ob, int dz, uint watek, uint czas);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint od, uint do_, IntPtr mod, Zdarzenie f, uint pid, uint watek, uint fl);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint jak);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Prostokat r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref long punkt);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref Miejsce m);
        [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref Miejsce m);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wys, uint fl);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint fl);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref Monitor i);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool AdjustWindowRectExForDpi(ref Prostokat r, int st, bool menu, int ex, uint dpi);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Prostokat r, int cb);

        const int Podpis = 0x00C00000, Rozciagane = 0x00040000;
        const uint BezZ = 0x4, BezAktywacji = 0x10, NieCzekaj = 0x4000;
        internal static string Plik = Path.Combine(Dziennik.Folder, "okna.json"); readonly string plik; readonly bool druga;   // druga = przestrzeń drugiego ekranu, z własnym zapisem
        // pierwotne miejsce okna: uchwyt i proces (po ponownym starcie uchwyt mógłby należeć do kogoś innego)
        public sealed class Zapis { public long H { get; set; } public bool Gora { get; set; } public uint Pid { get; set; } public int[] M { get; set; } }

        readonly Zdarzenie zd, zdP; readonly IntPtr hook, hookP, nasze; readonly Func<string, bool> wolne; readonly Dictionary<IntPtr, Zapis> stare = new Dictionary<IntPtr, Zapis>(); readonly uint pid; readonly DispatcherTimer potem = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        int schowany;   // program schował okno i nic nie jest na wierzchu - wycinanie zrzutu robi tak na chwilę, zanim położy swoją nakładkę
        int pustych;   // ile razy z rzędu nic nie było na wierzchu - zwykle to tylko chwila między oknami
        readonly DispatcherTimer czuwa = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; IntPtr widziane;
        IntPtr lewe, prawe, czeka; int listwa; double skala = 1;
        IntPtr teraz; internal IntPtr Ostatni { get { return IsWindowVisible(ostatni) ? ostatni : IntPtr.Zero; } } IntPtr ostatni;   // program sprzed powrotu do kręgów
        internal IntPtr Teraz { get => teraz; private set { teraz = value; Luzem = IntPtr.Zero; if (value != IntPtr.Zero) ostatni = value; } }   // program na wierzchu; 0 = kręgi albo pełny ekran
        // duży program na wierzchu, którego okna nie ustawiamy (zwykłe okno na życzenie, uruchomiony jako administrator, ekran powitalny, własna ramka): bez oprawy, ale z naszą listwą - inaczej wyszedłby pasek Windows
        internal IntPtr Luzem { get; private set; }
        internal IntPtr Biezacy => Teraz != IntPtr.Zero ? Teraz : Luzem;
        internal event Action Zmiana, Pusto, Znika; internal event Action<string> Nieposluszne;

        // nasze = okno kręgów, listwaPx = wysokość listwy w punktach ekranu; wolneOkna = programy, którym użytkownik zostawił zwykłe okno
        internal Przestrzen(IntPtr nasze, Func<string, bool> wolneOkna, Func<string, double[]> stoi, Func<string, bool> wOknie, int nrEkranu = 1)
        {
            druga = nrEkranu > 1; plik = druga ? Path.Combine(Path.GetDirectoryName(Plik), "okna-" + nrEkranu + ".json") : Plik; this.nasze = nasze; wolne = wolneOkna; this.stoi = stoi; this.wOknie = wOknie; GetWindowThreadProcessId(nasze, out pid); PoAwarii(plik); if (!druga) for (int i = 2; i <= 8; i++) PoAwarii(Path.Combine(Path.GetDirectoryName(Plik), "okna-" + i + ".json"));   // także ekranu, którego już nie ma
            zd = (a, b, h, ob, d, e, f) => { if (ob == 0) try { Wyszlo(h); } catch (Exception ex) { Dziennik.Blad(ex, "okno na wierzchu"); } }; burza.Tick += Dziennik.Pewnie(PoBurzy); hook = SetWinEventHook(3, 3, IntPtr.Zero, zd, 0, 0, 0); zdP = (a, b, h, ob, d, e, f) => { if (ob != 0 || d != 0) return; try { if (Zauwazone != null && (GetWindowLong(h, -20) & 8) != 0 && GetWindowTextLength(h) == 6) Zauwazone(h); UlozOkienko(h); Pokazalo(h); } catch (Exception ex) { Dziennik.Blad(ex, "pokazane okno"); } }; hookP = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, zdP, 0, 0, 0);   // 3 = inne okno na wierzchu
            czuwa.Tick += Dziennik.Pewnie(() => { if (Teraz != IntPtr.Zero && (wlasne.ContainsKey(Teraz) && proby.ContainsKey(Teraz) || MaleNaWierzchu(Teraz))) Pilnuj(); PilnujTla(); if (razem?.IsEnabled != true && Zakryte().Any()) PilnujObu(); PilnujGranicy(); UlozOkienka(); if (gosc != IntPtr.Zero && IsIconic(gosc) && GetForegroundWindow() == gosc) { gosc = IntPtr.Zero; if (oba != null) WrocNaPulpity(); } Tyk?.Invoke(); if (Teraz != IntPtr.Zero && IsWindowVisible(Teraz) && !IsIconic(Teraz) && !oporne.Contains(Teraz) && !MojEkran(Teraz)) { Uciekl?.Invoke(Teraz); return; } if (!druga) Podniesienie(); CoZaslania(); if ((GetAsyncKeyState(1) & 0x8001) != 0) BoczneMyszy.Klikniete = Environment.TickCount; var h = GetForegroundWindow(); if (h != widziane || Teraz == IntPtr.Zero && h != nasze && !Nakladka(h) && (Nadaje(h) || h != Luzem && Duze(h)) && !PelnyEkran(h)) Zmienilo(h); PasekPodKregi(); if (Biezacy == IntPtr.Zero || IsWindowVisible(Biezacy)) schowany = 0; else if (!Nakladka(h) && (h != IntPtr.Zero || !IsWindow(Biezacy) || ++schowany > 3)) { GetWindowThreadProcessId(h, out var q); if (Pulpit(h) || q == pid) { if (!ZostajeDruga()) Pusto?.Invoke(); } else { Teraz = IntPtr.Zero; Zmiana?.Invoke(); } } }); czuwa.Start();   // zapas, gdy Windows nie zgłosi zmiany; także okno, które dopiero po chwili stało się zwykłym oknem (ekran powitalny programu)
            potem.Tick += (s, e) => { var h = GetForegroundWindow(); if (h == IntPtr.Zero && ++pustych < 5) return; potem.Stop(); pustych = 0; if (Pulpit(h) && (Biezacy != IntPtr.Zero || h != IntPtr.Zero) && !ZostajeDruga()) Pusto?.Invoke(); };
        }
        internal void Listwa(int px, double sk) { listwa = px; skala = sk; Popraw(); }
        internal double Skala => skala;

        static string Klasa(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
        // prawdziwy pasek Windows na wierzch - ikony przy zegarze innych programów mieszkają tylko w nim; schodzi, gdy użytkownik kliknie w kręgi
        internal static bool PasekNaWierzch() { var h = WTle.Pasek(); return h != IntPtr.Zero && SetForegroundWindow(h) && SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13 | NieCzekaj); }
        // narzędzie, które na chwilę kładzie się na całym ekranie (wycinanie zrzutu, zakreślacz): nasza oprawa i listwa zostają pod nim. Gry i filmy na pełnym ekranie nie są przezroczyste - to nie one
        static readonly HashSet<string> _zrzuty = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SnippingTool.exe", "ScreenClippingHost.exe", "ScreenSketch.exe", "ShareX.exe", "Greenshot.exe", "Lightshot.exe", "Flameshot.exe", "PicPick.exe", "Snagit32.exe", "SnagitCapture.exe" };
        internal static bool DoZrzutow(string prog) { try { return _zrzuty.Contains(Path.GetFileName(prog)); } catch (ArgumentException) { return false; } }   // pasek nagrywania i wycinania nie jest otwartym programem
        static bool Nakladka(IntPtr h)
        {
            if (h == IntPtr.Zero || przypiete.Contains(h)) return false; int ex = GetWindowLong(h, -20); if ((ex & 0x8) == 0) return false; if (DoZrzutow(Win.Program(h))) return true;
            if ((ex & (0x80000 | 0x80 | 0x200000)) == 0 || !GetWindowRect(h, out var r)) return false; var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; return GetMonitorInfo(MonitorFromWindow(h, 2), ref m) && r.L <= m.Caly.L && r.T <= m.Caly.T && r.R >= m.Caly.R && r.B >= m.Caly.B;
        }
        // gra albo film innego programu na całym ekranie; zwykłe zmaksymalizowane okno (z paskiem tytułu), pulpit i nakładki do zrzutów to nie to
        internal static bool ZajmujeEkran(IntPtr h, Prostokat r) { var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; return GetMonitorInfo(MonitorFromWindow(h, 2), ref m) && r.L <= m.Caly.L && r.T <= m.Caly.T && r.R >= m.Caly.R && r.B >= m.Caly.B; }
        internal static bool CudzyPelnyEkran()
        {
            var h = GetForegroundWindow(); if (h == IntPtr.Zero || Pulpit(h) || Nakladka(h) || !IsWindowVisible(h) || IsIconic(h) || (GetWindowLong(h, -16) & Podpis) == Podpis && IsZoomed(h) || !GetWindowRect(h, out var r)) return false;
            if (!ZajmujeEkran(h, r)) return false; GetWindowThreadProcessId(h, out uint pid); return pid != ja;
        }
        static readonly uint ja = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        internal static bool NakladkaTeraz => Nakladka(GetForegroundWindow()); internal static IntPtr Wierzch() => GetForegroundWindow();
        // czy okno a leży nad oknem b
        internal static bool Nad(IntPtr a, IntPtr b) { var h = b; for (int i = 0; i < 300 && (h = Sasiad(h, 3)) != IntPtr.Zero; i++) if (h == a) return true; return false; }
        // klawiatura ekranowa i podobne: nad kręgi i programy, bez oprawy, bez przestawiania i bez zabierania klawiatury; przy wyjściu wracają do zwykłego położenia
        readonly HashSet<IntPtr> podniesione = new HashSet<IntPtr>();
        void Podniesienie() { foreach (var h in Win.Pomocnicze()) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); podniesione.Add(h); } }
        internal event Action Tyk;   // co 0,4 s
        [DllImport("user32.dll", EntryPoint = "GetWindow")] static extern IntPtr Sasiad(IntPtr h, uint co);
        // pasek Windows sam wraca na wierzch - wsuwamy go z powrotem pod naszą listwę; nie wtedy, gdy ktoś właśnie z niego korzysta (menu Start, ikony przy zegarze)
        internal void PasekPodListwe(IntPtr listwa)
        {
            if (NakladkaTeraz) return; var pasek = MojPasek(); if (pasek == IntPtr.Zero || !IsWindowVisible(pasek)) return; if (KosmosTu >= 0) { PasekPodKregi(nasze, pasek); return; } if (!Nad(pasek, listwa) || KtosZPaska()) return;
            SetWindowPos(pasek, listwa, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj);
        }
        // Orbit zajmuje cały ekran, ale nie jest filmem ani grą: bez tego znaku Windows ucisza wszystkie powiadomienia (poczta, Komunikator, „zapisz zrzut”). Stawiany, zanim okno się pokaże
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr w);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        internal static void ZwykleOkno(IntPtr h) => SetProp(h, "NonRudeHWND", new IntPtr(1));
        // true = Windows mimo to uważa, że coś zajmuje cały ekran, i ucisza powiadomienia
        internal static bool Uciszone(IntPtr nasze) => GetForegroundWindow() == nasze && SHQueryUserNotificationState(out var s) == 0 && (s == 2 || s == 3);
        // gdy Windows bierze okno zajmujące cały ekran za grę albo film, programy (Velivo Komunikator) nie pokazują przy nim swoich okienek z wiadomością (zgłoszenie właściciela 2026-12-28). Okno niższe o jeden punkt nie jest już pełnym ekranem
        internal static void NizszeOPunkt(IntPtr h, bool tak) { if (!GetWindowRect(h, out var r)) return; SetWindowPos(h, IntPtr.Zero, r.L, r.T, r.W, r.H + (tak ? -1 : 1), 0x4 | BezAktywacji | NieCzekaj); }
        // zwykłego okna pasek Windows sam nie ustępuje, więc chowamy go pod kręgi, gdy to one są na wierzchu; gdy ktoś korzysta z paska, na wierzchu jest pasek i nic nie ruszamy
        internal static void PasekPodKregi(IntPtr nasze, bool zawsze = false) => PasekPodKregi(nasze, WTle.Pasek(), zawsze);
        static void PasekPodKregi(IntPtr nasze, IntPtr pasek, bool zawsze = false) { if (pasek != IntPtr.Zero && IsWindowVisible(pasek) && (zawsze || !KtosZPaska()) && Nad(pasek, nasze)) SetWindowPos(pasek, nasze, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); }
        // także pod małe okno nad kręgami (powiadomienie, pytanie, ekran powitalny) i gdy po zamknięciu programu nikt nie jest na wierzchu; przy grze albo filmie na całym ekranie pasek chowa sam Windows
        void PasekPodKregi() { if (Biezacy != IntPtr.Zero || NakladkaTeraz || IsIconic(nasze)) return; var h = GetForegroundWindow(); if (h != nasze && !Pulpit(h) && PelnyEkran(h)) return; PasekPodKregi(nasze, MojPasek()); }
        // na drugim ekranie Windows ma osobny pasek
        IntPtr MojPasek() { if (!druga) return WTle.Pasek(); foreach (var k in new[] { "Shell_SecondaryTrayWnd", "Shell_TrayWnd" }) { var h = IntPtr.Zero; while ((h = Win.Nastepne(h, k)) != IntPtr.Zero) { GetWindowThreadProcessId(h, out var p); if (p != pid && MonitorFromWindow(h, 2) == MonitorFromWindow(nasze, 2)) return h; } } return IntPtr.Zero; }
        // ktoś właśnie korzysta z paska: menu Start, ikony przy zegarze, jego menu
        static bool KtosZPaska() { var k = Klasa(GetForegroundWindow()); return k == "Shell_TrayWnd" || k == "Shell_SecondaryTrayWnd" || k == "Windows.UI.Core.CoreWindow" || k.Contains("Xaml") || k == "NotifyIconOverflowWindow" || k == "#32768"; }
        // pasek wraca na swoje miejsce: przy wyjściu z Orbita i w trybie zwykłych okien
        internal static void PasekOddaj() { var pasek = WTle.Pasek(); if (pasek != IntPtr.Zero) SetWindowPos(pasek, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); }
        internal static void PasekOddajProgramowi() { var h = GetForegroundWindow(); if (!Pulpit(h) && !NaCalymEkranie(h)) PasekOddaj(); }
        static bool NaCalymEkranie(IntPtr h) { var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; return !IsZoomed(h) && GetWindowRect(h, out var r) && GetMonitorInfo(MonitorFromWindow(h, 2), ref m) && r.L <= m.Caly.L && r.T <= m.Caly.T && r.R >= m.Caly.R && r.B >= m.Caly.B; }
        internal static bool PasekMaKlawiature() { var k = Klasa(GetForegroundWindow()); return k == "Shell_TrayWnd" || k == "Shell_SecondaryTrayWnd"; }
        internal static bool WindowsNaWierzchu() { var h = GetForegroundWindow(); return Pulpit(h) || Klasa(h) == "Shell_TrayWnd"; }
        static bool Pulpit(IntPtr h) { if (h == IntPtr.Zero) return true; var k = Klasa(h); return k == "Progman" || k == "WorkerW"; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(long p, uint fl);
        // ekran, na którym ktoś właśnie klika
        internal static Prostokat EkranMyszy() { GetCursorPos(out var p); var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; GetMonitorInfo(MonitorFromPoint(p, 1), ref m); return m.Caly; }
        internal Prostokat Ekran() { var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; GetMonitorInfo(MonitorFromWindow(nasze, 2), ref m); return m.Caly; }
        // wysokość paska Windows na dole naszego ekranu (listwa ma go całego zasłonić); 0 = schowany albo przy innej krawędzi
        internal int PasekWindows() { var h = MojPasek(); var e = Ekran(); return h != IntPtr.Zero && IsWindowVisible(h) && GetWindowRect(h, out var r) && r.B >= e.B && r.T > e.T + e.H / 2 && r.W > e.W / 2 && r.L >= e.L && r.R <= e.R ? e.B - r.T : 0; }

        // „obraz w obrazie” i podobne: małe okno, które program sam trzyma na wierzchu, zostaje takie, a to, co się ogląda, gra dalej pod nim (właściciel 2026-12-27: „w orbit od razu otwiera na dużym oknie i zastępuje to, co oglądam”).
        // Nasza pinezka i program zawsze na wierzchu w wielkości nadanej przez Orbit to nie to
        bool MaleNaWierzchu(IntPtr h)
        {
            if ((GetWindowLong(h, -20) & 0x8) == 0 || przypiete.Contains(h) || IsIconic(h) || IsZoomed(h) || !GetWindowRect(h, out var r)) return false; var e = Ekran(); return r.W < 0.7 * e.W && r.H < 0.7 * e.H && !(nadane.TryGetValue(h, out var n) && n.w == r.W && n.h == r.H);
        }
        // stawiane w rogu nad paskiem Windows, a nasze Stery są wyższe: raz podnosimy je nad nie, dalej przestawia je już tylko użytkownik
        readonly HashSet<IntPtr> maleNad = new HashSet<IntPtr>();
        // Widżety Velivo (znacznik z src/WidzetMagnes.cs) stoją najniżej na górnej krawędzi Sterów, której nie widać, a nie na pasku Windows (właściciel 2026-12-30). Upuszczony niżej podnosi się na nią sam
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
        internal void WidzetyNadStery()
        {
            if (listwa <= 0 || FilmNaCalymEkranie || MyszWcisnieta) return; var e = Ekran(); int linia = LiniaSterow;
            foreach (var (h, r) in Widzety()) if (r.B > linia && r.T < e.B && r.H < linia - e.T && MojEkran(h)) PrzestawOkno(h, r.L, linia - r.H);
        }
        internal int LiniaSterow => Ekran().B - listwa;
        internal List<(IntPtr h, Prostokat r)> Widzety() { var l = new List<(IntPtr, Prostokat)>(); foreach (var h in Win.Widzety(JestWidzetem)) if (GetWindowRect(h, out var r)) l.Add((h, r)); return l; }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int w);
        internal static int PozaEkranami => GetSystemMetrics(76) + GetSystemMetrics(78) + 300; internal static bool MyszWcisnieta => (GetAsyncKeyState(1) & 0x8000) != 0; internal static System.Windows.Point Mysz() { GetCursorPos(out long p); return new System.Windows.Point((int)(p & 0xFFFFFFFF), (int)(p >> 32)); }
        // widżet, który sam staje na wskazanym miejscu (velivo-procesor/WidzetWOrbicie.cs); innym przesuwa się okno
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string n); [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); static readonly uint _miejsceW = RegisterWindowMessage("VelivoWidzetMiejsce"), _wierzchW = RegisterWindowMessage("VelivoWidzetWierzch");
        static bool SamStaje(IntPtr h) => GetProp(h, "VelivoWidzetMiejsce") != IntPtr.Zero;
        // false = Windows nie pozwala, bo program działa jako administrator
        internal static bool PrzestawOkno(IntPtr h, int x, int y) => SamStaje(h) ? PostMessage(h, _miejsceW, new IntPtr(x), new IntPtr(y)) : SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, 0x1 | BezZ | BezAktywacji | NieCzekaj);
        internal static bool NaWierzchuZawsze(IntPtr h) => (GetWindowLong(h, -20) & 8) != 0; internal static bool Wierzch(IntPtr h, bool tak) => SamStaje(h) ? PostMessage(h, _wierzchW, new IntPtr(tak ? 1 : 2), IntPtr.Zero) : SetWindowPos(h, new IntPtr(tak ? -1 : -2), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); internal static bool JestWidzetem(IntPtr h) => GetProp(h, "VelivoWidzet") != IntPtr.Zero;
        internal static void PrzestawSwoje(IntPtr h, int x, int y, int w, int wys) => SetWindowPos(h, IntPtr.Zero, x, y, w, wys, BezZ | BezAktywacji);
        // widżet wychodzi nad ramkę, a gdy Windows na to nie pozwala, ramka wsuwa się pod niego
        internal static void PodOkno(IntPtr h, IntPtr nad, bool uparty) { if (uparty || !NaWierzchuZawsze(nad) || !Wierzch(nad, true)) SetWindowPos(h, nad, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); }
        internal static void NarzedzieBezKlawiatury(IntPtr h) { ZwykleOkno(h); SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000080); }
        void NadStery(IntPtr h) { maleNad.RemoveWhere(x => !IsWindow(x)); int dol = Ekran().B - listwa - (int)(8 * skala); if (maleNad.Add(h) && GetWindowRect(h, out var r) && r.B > dol && r.H < dol - Ekran().T) SetWindowPos(h, IntPtr.Zero, r.L, dol - r.H, 0, 0, 0x1 | BezZ | BezAktywacji | NieCzekaj); }
        // okienko bez paska tytułu, które należy do innego widocznego okna: obraz w obrazie Odtwarzacza (nie ma znaku „zawsze na wierzchu”, więc Orbit rozciągał je na cały ekran, właściciel 2026-12-27: „PiP się otwiera dalej na pełnym oknie i muszę zmniejszać”). Zostaje takie, jakie jest
        static bool Okienko(IntPtr h, int st) { if ((st & Podpis) == Podpis) return false; var w = Sasiad(h, 4); return w != IntPtr.Zero && IsWindowVisible(w); }   // 4 = właściciel okna
        // zwykłe okno programu na naszym ekranie, z którym można coś zrobić; pytania programów (bez rozciąganej ramki, z właścicielem) zostają swojej wielkości
        bool Nadaje(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindowVisible(h)) return false; GetWindowThreadProcessId(h, out var p); if (p == pid || oporne.Contains(h)) return false;
            int st = GetWindowLong(h, -16), ex = GetWindowLong(h, -20); if ((ex & 0x08000080) != 0 || (st & Rozciagane) == 0 && !Samodzielne(h, st) || MaleNaWierzchu(h) || Okienko(h, st)) return false;
            if (!MojEkran(h)) return false;   // każdy ekran ma swoją przestrzeń
            var k = Klasa(h); return k != "Shell_TrayWnd" && k != "Windows.UI.Core.CoreWindow" && !Pulpit(h) && !Zwykle(h);
        }
        // ---------- wielkość okna ----------
        // program zawsze zaczyna na całym ekranie, żeby pasował do tunelu (właściciel 2026-12-27: „niech każde na początku startuje zawsze jak wcześniej na pełnym ekranie”); swoją wielkość dostaje strzałkami w oprawie, a okno o stałej wielkości (instalator) ma ją od razu, na środku. Para dalej dzieli ekran na pół
        readonly Dictionary<IntPtr, (int w, int h)> wlasne = new Dictionary<IntPtr, (int, int)>(), nadane = new Dictionary<IntPtr, (int, int)>(); readonly HashSet<IntPtr> przyjete = new HashSet<IntPtr>();   // wielkość treści, ostatnio nadana wielkość całego okna i okna, które ją przyjęły
        // okno o stałej wielkości, ale samodzielne i większe niż zwykłe pytanie: instalator, kreator. Pytania programów (z widocznym właścicielem) zostają pytaniami
        bool Samodzielne(IntPtr h, int st) { if ((st & Podpis) != Podpis || !GetWindowRect(h, out var r) || r.W < 320 * skala || r.H < 240 * skala) return false; var w = Sasiad(h, 4); return w == IntPtr.Zero || !IsWindowVisible(w); }   // 4 = właściciel okna
        // miejsce okna w swojej wielkości: 0-1 wolnego pola w poziomie i pionie, 0,5 = środek; przeciągnięte zostaje zapamiętane dla programu. Zawsze całe na ekranie i nad Sterami, więc nie da się go zgubić
        readonly Func<string, bool> wOknie;   // programy, które użytkownik ustawił w oknie, tak samo się otwierają
        readonly Func<string, double[]> stoi; readonly Dictionary<IntPtr, (double x, double y)> gdzie = new Dictionary<IntPtr, (double, double)>();
        internal Prostokat Przesun(IntPtr h, int l, int t) { var e = PoleCale(); var p = Pole(h); double U(int a, int od, int ile) => ile <= 0 ? 0.5 : Math.Max(0, Math.Min(1, (a - od) / (double)ile)); gdzie[h] = (U(l, e.L, e.W - p.W), U(t, e.T, e.H - p.H)); Postaw(h); return Pole(h); }
        internal double[] Stoi(IntPtr h) => !gdzie.TryGetValue(h, out var g) ? null : rozmiar.TryGetValue(h, out var r) ? new[] { g.x, g.y, r.w, r.h } : new[] { g.x, g.y };
        // ---------- zmiana wielkości za brzeg oprawy (właściciel 2026-12-27: „nie tylko przesuwania okien, ramek, ale też zmianę rozmiaru”) ----------
        // wielkość nadana ręką jako część pola; pamiętana razem z miejscem i wraca, gdy program znowu dostanie swoją wielkość
        internal const int Lewy = 1, Gorny = 2, Prawy = 4, Dolny = 8; readonly Dictionary<IntPtr, (double w, double h)> rozmiar = new Dictionary<IntPtr, (double, double)>();
        [StructLayout(LayoutKind.Sequential)] struct Granice { internal int R1, R2, MaxW, MaxH, X, Y, MinW, MinH, NajW, NajH; } [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref Granice g, uint jak, uint ms, out IntPtr wynik);
        // najmniejsza i największa wielkość treści, jaką dopuszcza sam program; bez odpowiedzi w 0,1 s - tylko nasza najmniejsza
        internal (int minW, int minH, int maxW, int maxH) Dopuszcza(IntPtr h)
        {
            var e = PoleCale(); int mw = (int)(320 * skala), mh = (int)(160 * skala), xw = e.W, xh = e.H; var g = new Granice { MinW = 0, MinH = 0, NajW = 32000, NajH = 32000 };
            if (SendMessageTimeout(h, 0x24, IntPtr.Zero, ref g, 0x2, 100, out _) != IntPtr.Zero) { var b = Brzegi(h); mw = Math.Max(mw, g.MinW - b.L - b.R); mh = Math.Max(mh, g.MinH - b.T - b.B); if (g.NajW > 0) xw = Math.Min(xw, g.NajW - b.L - b.R); if (g.NajH > 0) xh = Math.Min(xh, g.NajH - b.T - b.B); }
            return (Math.Min(mw, e.W), Math.Min(mh, e.H), Math.Max(Math.Min(mw, e.W), xw), Math.Max(Math.Min(mh, e.H), xh));
        }
        // p - gdzie mają być brzegi; przeciwny brzeg stoi w miejscu
        internal Prostokat Rozciagnij(IntPtr h, Prostokat p, int bok, (int minW, int minH, int maxW, int maxH) g)
        {
            var e = PoleCale(); p.L = Math.Max(p.L, e.L); p.T = Math.Max(p.T, e.T); p.R = Math.Min(p.R, e.R); p.B = Math.Min(p.B, e.B); int w = Math.Max(g.minW, Math.Min(g.maxW, p.W)), wy = Math.Max(g.minH, Math.Min(g.maxH, p.H));
            if ((bok & Lewy) != 0) p.L = p.R - w; else p.R = p.L + w; if ((bok & Gorny) != 0) p.T = p.B - wy; else p.B = p.T + wy; wlasne[h] = (w, wy); rozmiar[h] = (w / (double)e.W, wy / (double)e.H); nadane.Remove(h); przyjete.Remove(h); return Przesun(h, p.L, p.T);
        }
        // dookoła okna w swojej wielkości ma być Kosmos albo jego tło, a nie inne otwarte programy
        // co widać dookoła okna: program na cały ekran, z którego użytkownik właśnie się przełączył, z naszą ramką, a po wyjściu z Kosmosu - Kosmos (właściciel 2026-12-27: „czasami okno w tle, jak przełączam się na inne, pozostaje bez naszego”)
        IntPtr tlo; internal Func<bool> WidacDookola = () => false; bool TloDobre(IntPtr h) => h != IntPtr.Zero && h != Teraz && stare.ContainsKey(h) && !wlasne.ContainsKey(h) && !przypiete.Contains(h) && !Dzielone(h) && IsWindowVisible(h) && !IsIconic(h) && !PelnyEkranFilm(h);
        internal IntPtr Tlo => Teraz != IntPtr.Zero && Wlasna(Teraz) && WidacDookola() && TloDobre(tlo) ? tlo : IntPtr.Zero;
        // film na całym ekranie, nad którym otwarto program w swojej wielkości, zostaje pod nim (2026-12-27: Audio Balance z menu odtwarzacza - Kosmos wsuwał się pomiędzy i zasłaniał film)
        // Tak samo program, z którego otwarto to okno: leży na nim w swojej wielkości, jak w Windows (właściciel 2026-12-27: „skoro windows może okno na okno nakładać, to dlaczego orbit nie może”)
        IntPtr film, zNiego; internal bool PodCaly => PelnyEkranFilm(FilmPod); internal IntPtr FilmPod => film != IntPtr.Zero && film != Teraz && Teraz != IntPtr.Zero && Wlasna(Teraz) && stare.ContainsKey(film) && IsWindowVisible(film) && !IsIconic(film) && (film == zNiego || PelnyEkranFilm(film)) ? film : IntPtr.Zero;
        internal void KosmosPod(IntPtr h) { if (!Wlasna(h)) return; var t = h == Teraz ? Tlo : IntPtr.Zero; if (h == Teraz && FilmPod != IntPtr.Zero) t = FilmPod; // Windows podnosi cudze okno z opóźnieniem. Kosmos nad nim zostaje więc na miejscu: wsunięty od razu pod okno, które jeszcze leży nisko, odsłaniał na chwilę inny program z paskiem Windows (nagranie właściciela 2026-12-27)
            if (t != IntPtr.Zero) SetWindowPos(t, h, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); else if (!IsIconic(nasze) && !Nad(nasze, h)) SetWindowPos(nasze, h, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); }
        // polecenia dla cudzych okien idą bez czekania, więc spóźnione „na wierzch” wysuwało program nad Kosmos już po przełączeniu; sprawdzane co 0,4 s
        IntPtr tloBylo;
        void PilnujTla()
        {
            if (Teraz == IntPtr.Zero || !Wlasna(Teraz) || !IsWindowVisible(Teraz) || Nakladka(GetForegroundWindow())) { tloBylo = IntPtr.Zero; return; } var t = FilmPod != IntPtr.Zero ? FilmPod : Tlo; var pod = t != IntPtr.Zero ? t : nasze; bool zle = t == IntPtr.Zero && tloBylo != IntPtr.Zero; tloBylo = t; NadKregi(Teraz);
            if (zle || !IsIconic(pod) && stare.Keys.Any(x => x != Teraz && x != pod && !przypiete.Contains(x) && IsWindowVisible(x) && !IsIconic(x) && Nad(x, pod))) KosmosPod(Teraz); if (zle) Zmiana?.Invoke();
        }

        // ---------- przypięte na wierzchu ----------
        // okno z pinezką stoi nad wszystkim i nie zmienia tego, co jest pod nim: kliknięte zostawia program albo Kosmos za sobą (właściciel 2026-12-27)
        static readonly HashSet<IntPtr> przypiete = new HashSet<IntPtr>();
        internal bool Przypnij(IntPtr h)
        {
            if (!Nadaje(h) || Dzielone(h) || !stare.TryGetValue(h, out var z)) return false; if (!wlasne.ContainsKey(h)) Wielkosc(h, false); if (!wlasne.ContainsKey(h)) return false;
            z.Gora = (GetWindowLong(h, -20) & 0x8) == 0; Zapisz(); przypiete.Add(h); NaWierzch(h); if (ostatni == h) ostatni = IntPtr.Zero; return true;
        }
        internal void Odepnij(IntPtr h) { if (!przypiete.Remove(h) || !stare.TryGetValue(h, out var z)) return; if (z.Gora) SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); z.Gora = false; Zapisz(); }
        internal void NaWierzch(IntPtr h) => SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj);
        internal bool Jest(IntPtr h) => stare.ContainsKey(h) && IsWindow(h);
        internal void Dopasuj(IntPtr h) { if (Nadaje(h) && !IsIconic(h)) Postaw(h); }
        internal bool Ustawialne(IntPtr h) => !oporne.Contains(h);
        internal bool Stala(IntPtr h) => (GetWindowLong(h, -16) & Rozciagane) == 0;
        internal bool Wlasna(IntPtr h) => !Dzielone(h) && (wlasne.ContainsKey(h) || Oporne(h));
        // uruchomione jako administrator: Windows nie da go przestawić, więc oprawa staje wokół niego tam, gdzie samo stoi
        bool Oporne(IntPtr h) => oporne.Contains(h) && IsWindowVisible(h) && !IsIconic(h) && !Duze(h) && (GetWindowLong(h, -16) & Podpis) == Podpis && (GetWindowLong(h, -20) & 0x08000080) == 0 && MojEkran(h) && !Zwykle(h) && (!Stala(h) || Samodzielne(h, GetWindowLong(h, -16)));
        (int, int) Przytnij(int w, int h) { var e = PoleCale(); return (Math.Max(Math.Min(200, e.W), Math.Min(e.W, w)), Math.Max(Math.Min(120, e.H), Math.Min(e.H, h))); }
        void Dobierz(IntPtr h, Miejsce m) { if (Stala(h)) { var b = Brzegi(h); wlasne[h] = Przytnij(m.P.W - b.L - b.R, m.P.H - b.T - b.B); } }
        // strzałki w oprawie
        // ---------- miejsca zapamiętane w zestawach (Zestawy.cs) ----------
        internal (IntPtr a, IntPtr b, bool pion) ParaTeraz => oba == null && Para ? (lewe, prawe, pion) : default;
        internal double[] WPolu(IntPtr h) { if (!wlasne.ContainsKey(h) || Dzielone(h)) return null; var e = PoleCale(); var p = Pole(h); double U(int a, int od, int ile) => ile <= 0 ? 0.5 : Math.Max(0, Math.Min(1, (a - od) / (double)ile)); return new[] { U(p.L, e.L, e.W - p.W), U(p.T, e.T, e.H - p.H), p.W / (double)Math.Max(1, e.W), p.H / (double)Math.Max(1, e.H) }; }
        internal void UstawWPolu(IntPtr h, double[] m, bool okno)
        {
            if (!Nadaje(h) || !stare.ContainsKey(h) && !Postaw(h)) return; if (m?.Length == 4) { gdzie[h] = (m[0], m[1]); if (!Stala(h)) { rozmiar[h] = (m[2], m[3]); var e = PoleCale(); wlasne[h] = Przytnij((int)Math.Round(e.W * m[2]), (int)Math.Round(e.H * m[3])); } }
            else if (!Stala(h)) { if (okno) SwojaWielkosc(h); else wlasne.Remove(h); } nadane.Remove(h); przyjete.Remove(h); proby.Remove(h); Postaw(h);
        }
        // zwykłe okno Windows: część ekranu, na którym stoi; na cały ekran zostaje bez zmian
        static Prostokat EkranZOknem(IntPtr h) { var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; GetMonitorInfo(MonitorFromWindow(h, 2), ref m); return m.Caly; }
        internal static double[] NaMonitorze(IntPtr h) { if (IsZoomed(h) || IsIconic(h) || !GetWindowRect(h, out var r)) return null; var e = EkranZOknem(h); double w = Math.Max(1, e.W), wy = Math.Max(1, e.H); return new[] { (r.L - e.L) / w, (r.T - e.T) / wy, r.W / w, r.H / wy }; }
        internal static void PostawNaMonitorze(IntPtr h, double[] m) { if (m?.Length != 4) return; if (IsZoomed(h) || IsIconic(h)) ShowWindowAsync(h, 9); var e = EkranZOknem(h); bool stala = (GetWindowLong(h, -16) & Rozciagane) == 0; SetWindowPos(h, IntPtr.Zero, e.L + (int)Math.Round(m[0] * e.W), e.T + (int)Math.Round(m[1] * e.H), (int)Math.Round(m[2] * e.W), (int)Math.Round(m[3] * e.H), BezZ | BezAktywacji | NieCzekaj | (stala ? 0x1u : 0)); }
        internal void Wielkosc(IntPtr h, bool caly)
        {
            if (Stala(h) || !Nadaje(h)) return; nadane.Remove(h); przyjete.Remove(h); proby.Remove(h); if (caly) wlasne.Remove(h); else SwojaWielkosc(h);
            Postaw(h); KosmosPod(h); Zmiana?.Invoke();
        }
        void SwojaWielkosc(IntPtr h)
        {
            if (rozmiar.TryGetValue(h, out var ro)) { var pc = PoleCale(); wlasne[h] = Przytnij((int)Math.Round(pc.W * ro.w), (int)Math.Round(pc.H * ro.h)); } else { if (!stare.TryGetValue(h, out var z)) return; var m = new Miejsce { Jak = 1, P = new Prostokat { L = z.M[6], T = z.M[7], R = z.M[8], B = z.M[9] } }; var e = PoleCale(); var b = Brzegi(h); int w = m.P.W - b.L - b.R, wy = m.P.H - b.T - b.B; wlasne[h] = w >= 0.9 * e.W && wy >= 0.9 * e.H ? ((int)(e.W * 0.68), (int)(e.H * 0.76)) : Przytnij(w, wy); }
        }
        bool PelnyEkran(IntPtr h) { if (stare.ContainsKey(h) || IsZoomed(h) || !GetWindowRect(h, out var r)) return false; var e = Ekran(); return r.L <= e.L && r.T <= e.T && r.R >= e.R && r.B >= e.B; }

        // Dwa okna potrafią odbierać sobie wierzch kilkadziesiąt razy na sekundę (przeglądarka i okienko dodatku tłumaczącego). Cała praca po każdej takiej zmianie zatrzymywała Orbita, aż Windows go zamykał (dziennik właściciela 2026-12-28).
        // Powyżej ośmiu zmian na sekundę Orbit patrzy więc cztery razy na sekundę, co jest na wierzchu, a gdy się uspokoi, wraca do zwykłej pracy
        readonly DispatcherTimer burza = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; readonly Queue<int> zmiany = new Queue<int>(); int wBurzy;
        void Wyszlo(IntPtr h)
        {
            if (!druga) Zastoj.NaWierzchu(h == nasze ? "Kosmos" : Path.GetFileName(Win.Program(h)) + " [" + Klasa(h) + "]"); if (burza.IsEnabled) { wBurzy++; return; }
            int t = Environment.TickCount; zmiany.Enqueue(t); while (unchecked(t - zmiany.Peek()) > 1000) zmiany.Dequeue(); if (zmiany.Count > 8) { zmiany.Clear(); wBurzy = 0; burza.Start(); return; } Zmienilo(h);
        }
        void PoBurzy() { if (koniec) { burza.Stop(); return; } if (wBurzy < 2) burza.Stop(); wBurzy = 0; var h = GetForegroundWindow(); if (h != widziane) Zmienilo(h); }
        void Zmienilo(IntPtr h)
        {
            if (h != IntPtr.Zero && !IsWindowVisible(h)) { widziane = IntPtr.Zero; return; }   // schowane - gdy program pokaże je znowu, ma być zauważone jak nowe
            // to, co dzieje się na innym ekranie, nie rusza naszego: ani kliknięcie tam, ani zamknięcie tamtego programu, po którym na wierzchu zostaje sam pulpit Windows
            if (Pulpit(h)) { var n = Biezacy != IntPtr.Zero ? Biezacy : nasze; if (naInnym && IsWindowVisible(n) && !IsIconic(n)) { widziane = h; return; } } else if (naInnym = h != nasze && !MojEkran(h)) { widziane = h; potem.Stop(); NaInnym?.Invoke(h); return; }
            var przed = widziane; widziane = h; potem.Stop(); if (przypiete.Contains(h) || przypiete.Contains(GetAncestor(h, 3))) return; GetWindowThreadProcessId(h, out var p); if (h == nasze) { if (ZostajeDruga()) return; if (OrbitTylkoChwile()) return; Teraz = IntPtr.Zero; Zmiana?.Invoke(); return; }
            if (p == pid) return;   // nasza listwa i menu
            if (Nakladka(h)) return;   // zrzut ekranu, lupa… - nic nie ruszamy i nie zabieramy klawiatury
            { var kl = Klasa(h); if (kl == "Shell_TrayWnd" || kl == "Shell_SecondaryTrayWnd" || kl == "Windows.UI.Core.CoreWindow" || kl == "XamlExplorerHostIslandWindow" || kl == "NotifyIconOverflowWindow" || kl == "TopLevelWindowForOverflowXamlIsland") { if (!druga && kl == "Windows.UI.Core.CoreWindow") KlawiszWindows.Slad(h, przed); return; } }   // menu Start, Alt+Tab, wycinanie ekranu - tylko na chwilę nad programem
            if (PoGosciu(h)) return;
            if (Pulpit(h)) { if (ZostajeDruga()) return; if (Biezacy != IntPtr.Zero && !IsWindowVisible(Biezacy)) Znika?.Invoke(); potem.Start(); return; }   // program zamknięty albo „pokaż pulpit” - chwila na następne okno, potem kręgi zamiast pulpitu Windows
            var g = GetAncestor(h, 3); if (g != IntPtr.Zero && g != h && Nadaje(g)) { if (g == Teraz) { Zmiana?.Invoke(); return; } h = g; }   // pytanie programu - na wierzchu jest jego program
            // film na całym ekranie z własną warstwą nad obrazem (odtwarzacz): kliknięta jest warstwa, a na wierzchu jest film
            { var f = stare.ContainsKey(h) ? h : g; if (f != IntPtr.Zero && stare.ContainsKey(f) && !oporne.Contains(f) && PelnyEkranFilm(f)) { if (Teraz != f) { Teraz = f; tlo = film = IntPtr.Zero; NadKregi(f); } Zmiana?.Invoke(); return; } }
            if (!PelnyEkran(h) && NalezyDo(h) is IntPtr sw && sw != IntPtr.Zero) { if (sw == Teraz) { Zmiana?.Invoke(); return; } h = sw; }
            // zwinięty program oddaje swoją połowę Kosmosowi, a nie następnemu oknu, które Windows sam wtedy wyciąga (właściciel 2026-12-29)
            if (oba != null && h != Teraz && Strona(Teraz) >= 0 && IsIconic(Teraz) && stare.ContainsKey(h)) { Pusto?.Invoke(); return; }
            if (MaleNaWierzchu(h)) NadStery(h);
            if (!Nadaje(h)) { if (PelnyEkran(h)) { pelne = h; Teraz = IntPtr.Zero; Zmiana?.Invoke(); } else if (Duze(h) || oba != null && Oporne(h)) Obok(h); else if (Oporne(h)) { Teraz = h; Zmiana?.Invoke(); } return; }
            if (PelnyEkran(h)) { pelne = h; Teraz = IntPtr.Zero; Zmiana?.Invoke(); return; }   // film w przeglądarce na cały ekran
            Pokaz(h);
        }
        // Windows oddaje klawiaturę nowemu programowi z opóźnieniem i przez chwilę ma ją jeszcze Orbit. Przy dwóch pulpitach wyglądało to jak kliknięcie w Kosmos: połowa zamieniała się z powrotem w Kosmos, a praca przeskakiwała na drugi pulpit (dziennik właściciela 2026-12-29)
        int pokazaneO;
        bool OrbitTylkoChwile()
        {
            if (oba == null || Teraz == IntPtr.Zero || !WOba(Teraz)) return false; if (IsIconic(Teraz)) { Pusto?.Invoke(); return true; }
            if (KosmosTu < 0) { Win.WezKlawiature(Teraz); return true; }   // na obu połowach są programy: w Orbita nie da się kliknąć
            if (unchecked(Environment.TickCount - pokazaneO) > 600) return false; widziane = IntPtr.Zero; return true;
        }
        // drugie okno tego samego programu leżące na jego głównym oknie (przezroczysta warstwa na filmie, menu, chwilowa zmiana ramki) nie zabiera mu oprawy (właściciel 2026-12-27: „otworzyłem menu prawym klikiem w odtwarzaczu i obramowanie nasze znikło”)
        IntPtr NalezyDo(IntPtr h)
        {
            if (Nadaje(h) || MaleNaWierzchu(h) || !GetWindowRect(h, out var r)) return IntPtr.Zero; GetWindowThreadProcessId(h, out var p); int z = (int)(24 * skala);
            bool Moje(IntPtr g) { if (!stare.ContainsKey(g) || przypiete.Contains(g) || oporne.Contains(g) || !IsWindowVisible(g) || IsIconic(g)) return false; GetWindowThreadProcessId(g, out var pg); return pg == p && (g == h || GetWindowRect(g, out var c) && r.L >= c.L - z && r.T >= c.T - z && r.R <= c.R + z && r.B <= c.B + z); }
            return Teraz != IntPtr.Zero && Moje(Teraz) ? Teraz : stare.Keys.FirstOrDefault(Moje);
        }
        // okno programu na naszym ekranie, które zasłania większą jego część; małe (powiadomienie, pytanie) zostawiają kręgi widoczne
        bool Duze(IntPtr h) { if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) || Pulpit(h) || Klasa(h) == "Shell_TrayWnd" || (GetWindowLong(h, -20) & 0x08000080) != 0) return false; GetWindowThreadProcessId(h, out var p); if (p == pid || !MojEkran(h) || !GetWindowRect(h, out var r)) return false; var e = Ekran(); return (double)r.W * r.H >= 0.45 * e.W * e.H; }
        void Obok(IntPtr h) { if (oba != null) { NadPulpitami(h); return; } Teraz = IntPtr.Zero; ostatni = Luzem = h; Dlaczego(h); NadKregi(h); Zmiana?.Invoke(); }
        // klawiatura w programie nie zawsze znaczy, że jego okno wyszło nad kręgi
        void NadKregi(IntPtr h) { if (Nad(nasze, h)) SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); }
        // powód raz na program do dziennika - żeby przy „nie ma oprawy” nie trzeba było zgadywać
        readonly HashSet<string> opisane = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Dlaczego(IntPtr h) { var s = Win.Program(h); if (!opisane.Add(s)) return; int st = GetWindowLong(h, -16), ex = GetWindowLong(h, -20); Dziennik.Uwaga("bez oprawy: " + Path.GetFileName(s) + " - " + (oporne.Contains(h) ? "uruchomiony jako administrator" : Zwykle(h) ? "zwykłe okno wybrane w Orbicie" : (st & Rozciagane) == 0 ? "okno o stałej wielkości" : "inny rodzaj okna") + " (styl " + st.ToString("X8") + " " + ex.ToString("X8") + ")"); }
        // ---------- okno otwarte z innego programu ----------
        // program działający w tle pokazuje okno na prośbę innego (Audio Balance z menu odtwarzacza), a Windows nie daje mu wyjść na wierzch, więc zostawało pod filmem (nagranie właściciela 2026-12-27: „Otwarte” rośnie, a okna nie widać).
        // Podnosimy je tylko zaraz po kliknięciu użytkownika w programie, który jest na wierzchu; okna otwierane same z siebie nie przerywają
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        static bool PoKliknieciu(int ms) { int k = BoczneMyszy.Klikniete; return k != 0 && unchecked(Environment.TickCount - k) < ms; }
        internal Action<IntPtr> Zauwazone;   // małe okno na wierzchu z sześcioliterowym tytułem: okienko wiadomości Velivo Komunikatora
        void Pokazalo(IntPtr h) { if (Teraz == IntPtr.Zero || h == Teraz || !PoKliknieciu(5000) || GetAncestor(h, 2) != h || GetWindowTextLength(h) == 0 || !Nadaje(h)) return; var byl = Teraz; var z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); NaProsbe(h, byl); }); z.Start(); }
        // okno już było otwarte pod spodem i Windows tylko błysnął jego ikoną: liczy się dla naszych programów, bo komunikatory błyskają przy każdej wiadomości
        internal void Prosi(IntPtr h) { if (Teraz == IntPtr.Zero || h == Teraz || !PoKliknieciu(1500)) return; var n = Path.GetFileName(Win.Program(h)); if (n.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase) && n.IndexOf("Komunikator", StringComparison.OrdinalIgnoreCase) < 0) NaProsbe(h, Teraz); }
        void NaProsbe(IntPtr h, IntPtr byl)
        {
            if (Teraz != byl || !Nadaje(h) || IsIconic(h) || przypiete.Contains(h)) return; GetWindowThreadProcessId(h, out var p); GetWindowThreadProcessId(byl, out var pb); GetWindowThreadProcessId(GetForegroundWindow(), out var pw); if (p == pb || pw != pb) return; zNiego = byl; Win.WezKlawiature(h); Pokaz(h); if (Teraz == h && !wlasne.ContainsKey(h)) Wielkosc(h, false);
        }
        // mysz rusza się nad programem, a trafia w inne okno: raz do dziennika, w które (właściciel 2026-12-27: pasek odtwarzacza po jakimś czasie nie reagował na ruch myszki, po ponownym uruchomieniu wszystko wróciło)
        [DllImport("user32.dll")] static extern bool GetCursorPos(out long p); [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(long p); long myszBylo; IntPtr zaslania; int zaslaniaIle;
        void CoZaslania()
        {
            if (Teraz == IntPtr.Zero || !GetCursorPos(out var m) || m == myszBylo) return; myszBylo = m; int x = (int)m, y = (int)(m >> 32); if (!GetWindowRect(Teraz, out var r) || x < r.L || x >= r.R || y < r.T || y >= r.B) return; var pole = PelnyEkranFilm(Teraz) ? r : Pole(Teraz); if (x < pole.L || x >= pole.R || y < pole.T || y >= pole.B) return;
            var h = GetAncestor(WindowFromPoint(m), 2); if (h == IntPtr.Zero) return; GetWindowThreadProcessId(h, out var p); GetWindowThreadProcessId(Teraz, out var pt); if (p == pt) { zaslania = IntPtr.Zero; return; } if (h != zaslania) { zaslania = h; zaslaniaIle = 0; } if (++zaslaniaIle != 5) return;   // 5 x 0,4 s ruchu, więc nie zwykły dymek
            var s = "mysz nad " + Path.GetFileName(Win.Program(Teraz)) + " trafia w " + (p == pid ? "okno Orbita " + Win.Tytul(h) : Path.GetFileName(Win.Program(h))) + " [" + Klasa(h) + "] styl " + GetWindowLong(h, -16).ToString("X8") + " " + GetWindowLong(h, -20).ToString("X8"); if (opisane.Count < 300 && opisane.Add(s)) Dziennik.Uwaga(s);
        }
        // kręgi na wierzch także wtedy, gdy Windows nie oddał nam klawiatury (na chwilę nad wszystkim, potem zwykłe okno)
        internal void Kregi() { SetWindowPos(nasze, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); SetWindowPos(nasze, new IntPtr(-2), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); widziane = nasze; pelne = Teraz = IntPtr.Zero; Zmiana?.Invoke(); PasekPodKregi(nasze, MojPasek()); }
        // okno, które wyszło spod kręgów na prośbę Orbita; to, czego nie wolno ustawiać (zwykłe okno, drugi monitor), tylko wychodzi na wierzch
        internal void Podnies(IntPtr h) { if (Nadaje(h)) Pokaz(h); else SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | NieCzekaj); }
        internal void Pokaz(IntPtr h)
        {
            if (!IsWindowVisible(h)) return; if (przypiete.Contains(h)) { NaWierzch(h); return; } if (!Nadaje(h)) { if (Duze(h) || oba != null && Oporne(h)) Obok(h); return; }   // ma swoje zwykłe okno - sama listwa, bez przestawiania
            if (czeka != IntPtr.Zero && czeka != h) { var c = czeka; czeka = IntPtr.Zero; ZapomnijPare(); if (IsWindow(c)) Zestaw(c, h, czekaPion); else { lewe = prawe = IntPtr.Zero; Dziennik.Uwaga("obok siebie: pierwszy program już zamknięty"); } } else if (WlasciweOkno(h)) Zestaw(obokL, h, obokPion);
            WrocDoPary(h); UstalGranice();
            if (oba != null)
            {
                int s = Strona(h); if (s < 0) KoniecOba(); else { var bylo = oba[s]; var przedtem = Teraz; bool kosmos = kosmosNa[s]; kosmosNa[s] = false; UzupelnijOba(); if (!oba[s].Contains(h)) oba[s] = new List<IntPtr> { h }; Teraz = h; UstalGranice(); pokazaneO = Environment.TickCount; tlo = film = IntPtr.Zero; if (Postaw(h)) { UstawOba(h); if (KosmosTu >= 0) SetWindowPos(nasze, h, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); Zmiana?.Invoke(); return; } oba[s] = bylo; kosmosNa[s] = kosmos; Teraz = przedtem; najmniej.Remove(h); UstalGranice(); NadPulpitami(h); return; }
            }
            var przed = Teraz; Teraz = h; if (przed == IntPtr.Zero) film = IntPtr.Zero; else if (przed != h) { if (stare.ContainsKey(przed) && (przed == zNiego || PelnyEkranFilm(przed))) film = przed; else if (!Wlasna(przed)) film = IntPtr.Zero; } if (przed == IntPtr.Zero) tlo = IntPtr.Zero; else if (przed != h && TloDobre(przed)) tlo = przed; if (!Postaw(h)) { if (Duze(h)) Obok(h); else if (Oporne(h)) { KosmosPod(h); Zmiana?.Invoke(); } else { Teraz = IntPtr.Zero; Zmiana?.Invoke(); } return; } if (h == lewe || h == prawe) { var d = h == lewe ? prawe : lewe; if (IsWindowVisible(d)) { Postaw(d); Razem(h, new List<IntPtr> { d }); } }
            NadKregi(h); KosmosPod(h); Zmiana?.Invoke();
        }

        // para: następny otwarty program stanie po prawej albo - w pionie - pod spodem (wybór przy „Obok”, właściciel 2026-12-23)
        bool pion, czekaPion;
        internal bool Para => lewe != IntPtr.Zero && prawe != IntPtr.Zero && IsWindowVisible(lewe) && IsWindowVisible(prawe);
        internal bool WParze(IntPtr h) => oba == null && Para && (h == lewe || h == prawe);
        internal bool Pion => pion;
        internal void Obroc() { if (!Para) return; pion = !pion; Postaw(lewe); Postaw(prawe); Zmiana?.Invoke(); }   // przełącznik na pasku: obok siebie <-> jeden nad drugim
        // program, z którym się pracuje na tej połowie
        internal IntPtr OknoStrony(int s) => oba == null ? IntPtr.Zero : oba[s].Contains(Teraz) ? Teraz : oba[s].FirstOrDefault();
        internal void CzekajNaDrugi(IntPtr h, bool wPionie) { czeka = h; czekaPion = wPionie; }
        // Drugi program pokazuje czasem najpierw okno startowe albo poboczne i to ono zajmowało miejsce w parze, a główne otwierało się na cały ekran (nagranie właściciela 2026-12-29). Przez pół minuty następne okno tego samego programu przejmuje więc to miejsce
        IntPtr obokL, obokP; uint obokPid; int obokOd; bool obokPion;
        void Zestaw(IntPtr a, IntPtr b, bool wPionie)
        {
            if (obokP == IntPtr.Zero) obokOd = Environment.TickCount; GetWindowThreadProcessId(b, out obokPid); obokL = lewe = a; obokP = prawe = b; obokPion = pion = wPionie;
            Dziennik.Uwaga("obok siebie: " + Path.GetFileName(Win.Program(a)) + " i " + Path.GetFileName(Win.Program(b)) + " [" + Klasa(b) + "]"); UstalGranice(); Postaw(a);
        }
        bool WlasciweOkno(IntPtr h)
        {
            if (obokP == IntPtr.Zero || oba != null || h == obokL || h == obokP || unchecked(Environment.TickCount - obokOd) > 30000 || !IsWindowVisible(obokL) || IsIconic(obokL)) return false; GetWindowThreadProcessId(h, out var p); return p == obokPid;
        }
        internal bool Czeka => czeka != IntPtr.Zero;
        internal void NieCzekajNaDrugi() => czeka = IntPtr.Zero;
        // z pary zostaje drugi program; zero = nie było pary
        internal IntPtr Rozlacz(IntPtr h) { if (!WParze(h)) return IntPtr.Zero; var d = h == lewe ? prawe : lewe; lewe = prawe = IntPtr.Zero; return d; }
        // program z „Obok” wysłany na inny pulpit: drugi zostaje sam na całym miejscu
        internal void WyjdzZPary(IntPtr h) { if (!WParze(h)) { if (h == paraL || h == paraP) ZapomnijPare(); return; } var d = Rozlacz(h); ZapomnijPare(); Postaw(d); if (Teraz == d) Zmiana?.Invoke(); }
        // Program zwinięty z „Obok” wraca na swoje miejsce, a drugi czeka nieruszony na swojej połowie (właściciel 2026-12-29: „powinien wracać na swoje miejsce obok”). Pamięć znika z „Tylko ten”, nową parą i zamknięciem jednego z nich
        IntPtr paraL, paraP; bool paraPion; readonly Dictionary<IntPtr, int> zwinietePary = new Dictionary<IntPtr, int>(); (IntPtr h, (int w, int h) moja, bool byla, (int w, int h) dawna, bool bylo, (double x, double y) gdzie) czekaPary;
        internal IntPtr ZwinZPary(IntPtr h)
        {
            if (!WParze(h)) { if (h == paraL || h == paraP) { zwinietePary[h] = Environment.TickCount; nadane.Remove(h); } return IntPtr.Zero; } var d = h == lewe ? prawe : lewe; var p = Pole(d); bool byla = wlasne.TryGetValue(d, out var dawna), bylo = gdzie.TryGetValue(d, out var g0); ZapomnijPare(); paraL = lewe; paraP = prawe; paraPion = pion; zwinietePary[h] = Environment.TickCount; Rozlacz(h);
            if (!Stala(d)) { var e = PoleCale(); czekaPary = (d, (p.W, p.H), byla, dawna, bylo, g0); wlasne[d] = (p.W, p.H); gdzie[d] = (e.W > p.W ? (p.L - e.L) / (double)(e.W - p.W) : 0, e.H > p.H ? (p.T - e.T) / (double)(e.H - p.H) : 0); nadane.Remove(d); przyjete.Remove(d); proby.Remove(d); }
            return d;
        }
        void ZapomnijPare()
        {
            obokL = obokP = paraL = paraP = IntPtr.Zero; zwinietePary.Clear(); var c = czekaPary; czekaPary = default; if (c.h == IntPtr.Zero || !wlasne.TryGetValue(c.h, out var w) || w != c.moja) return; if (c.byla) wlasne[c.h] = c.dawna; else wlasne.Remove(c.h); if (c.bylo) gdzie[c.h] = c.gdzie; else gdzie.Remove(c.h); nadane.Remove(c.h); przyjete.Remove(c.h); proby.Remove(c.h);
        }
        void WrocDoPary(IntPtr h)
        {
            if (paraL == IntPtr.Zero || h != paraL && h != paraP || oba != null) return; if (Para || !IsWindow(paraL) || !IsWindow(paraP)) { ZapomnijPare(); return; } if (zwinietePary.TryGetValue(h, out var od)) { if (unchecked(Environment.TickCount - od) < 700) return; zwinietePary.Remove(h); } var d = h == paraL ? paraP : paraL; if (zwinietePary.ContainsKey(d) || !IsWindowVisible(d) || IsIconic(d) || przypiete.Contains(d) || !Nadaje(d)) return;
            var (l, p, pi) = (paraL, paraP, paraPion); ZapomnijPare(); lewe = l; prawe = p; pion = pi;
        }
        internal void Sam() { ZapomnijPare(); lewe = prawe = IntPtr.Zero; if (Teraz != IntPtr.Zero) Postaw(Teraz); Zmiana?.Invoke(); }

        // ---------- dwa pulpity obok siebie (makieta zatwierdzona 2026-12-28) ----------
        // każda połowa pokazuje jedno, ostatnie okno swojego pulpitu; reszta czeka w rzędzie pod spodem. Para zostaje zapamiętana i wraca, gdy znowu widać jeden pulpit
        List<IntPtr>[] oba; readonly List<IntPtr>[] naStronie = { new List<IntPtr>(), new List<IntPtr>() }; internal bool Oba => oba != null; internal bool WOba(IntPtr h) => oba != null && (oba[0].Contains(h) || oba[1].Contains(h)); bool Dzielone(IntPtr h) => WOba(h) || WParze(h);
        internal Func<IntPtr, int> Strona = h => -1; internal Func<int, List<IntPtr>> OknaStrony = s => new List<IntPtr>();   // 0 = lewa połowa, 1 = prawa, -1 = inny pulpit
        internal void DwaPulpity() { kosmosNa[0] = kosmosNa[1] = false; oba = new[] { new List<IntPtr>(), new List<IntPtr>() }; UzupelnijOba(); }
        // Każda połowa może pokazywać Kosmos zamiast okien: gdy nic na niej nie jest otwarte albo gdy ktoś go tam kliknął; druga zostaje, jak była (właściciel 2026-12-28: „na drugim pustym powinien być drugi pulpit z Orbit”, „dwa niezależne”)
        readonly bool[] kosmosNa = new bool[2]; internal Func<int> Pracuje = () => 0; bool WidacNa(int s) => oba != null && (kosmosNa[s] || oba[s].Count == 0);
        internal bool DwaKosmosy => WidacNa(0) && WidacNa(1);
        internal int KosmosTu => DwaKosmosy ? Pracuje() : WidacNa(0) ? 0 : WidacNa(1) ? 1 : -1;   // na której połowie jest Orbit; przy dwóch Kosmosach na tej, na której się pracuje
        internal void PolowaDlaKosmosu(int s) { if (oba == null) return; foreach (var h in oba[s]) { nadane.Remove(h); proby.Remove(h); } oba[s].Clear(); kosmosNa[s] = true; }
        internal void KoniecOba() { kosmosNa[0] = kosmosNa[1] = false; if (oba == null) return; przesuniecie = 0; najmniej.Clear(); foreach (var h in oba[0].Concat(oba[1])) { nadane.Remove(h); proby.Remove(h); } oba = null; }
        // duże okno programu bez paska tytułu Windows, z nazwą i właścicielem: wtyczka w programie muzycznym (nagranie właściciela 2026-12-29: Arturia w Studio Pro). Menu i podpowiedzi są małe albo zawsze na wierzchu
        bool Wtyczka(IntPtr h, Prostokat r) => (GetWindowLong(h, -16) & Podpis) != Podpis && (GetWindowLong(h, -20) & 0x08000008) == 0 && r.W >= 400 * skala && r.H >= 300 * skala && GetWindowTextLength(h) > 0 && Sasiad(h, 4) is IntPtr w && w != IntPtr.Zero && IsWindowVisible(w);
        // Okienko szersze niż połowa wychodzi poza ramkę swojego programu: ramka schodzi wtedy pod nie, zamiast przecinać je w środku
        internal IntPtr Wystaje()
        {
            if (oba == null) return IntPtr.Zero; var nisko = IntPtr.Zero; foreach (var h in Win.Widoczne()) { if (h == Teraz || WOba(h) || !ulozone.Contains(h) || !GetWindowRect(h, out var r) || !MojEkran(h)) continue; if (Enumerable.Range(0, 2).All(s => { var e = Polowa(s); return r.L < e.L - 2 || r.R > e.R + 2; }) && !Nad(nasze, h)) nisko = h; }
            return nisko;   // najniższe z nich, żeby ramka nie przecinała żadnego
        }
        internal bool KosmosNa(int s) => WidacNa(s);
        // Okienka programów (powitanie, pytanie, „Zapisz jako”) Windows stawia na środku ekranu, czyli na granicy pulpitów. Każde raz trafia na środek połowy swojego programu, a dalej decyduje użytkownik (właściciel 2026-12-29: „Total Commander powinien być tylko na oknie po lewo”)
        internal Func<IntPtr, int> StronaOtwieranego = h => -1; readonly HashSet<IntPtr> ulozone = new HashSet<IntPtr>();
        void UlozOkienka() { if (oba == null) { ulozone.Clear(); return; } ulozone.RemoveWhere(h => !IsWindow(h)); foreach (var h in Win.Widoczne()) UlozOkienko(h); }
        void UlozOkienko(IntPtr h)
        {
            if (oba == null || ulozone.Contains(h) || GetAncestor(h, 2) != h || !IsWindowVisible(h) || IsIconic(h) || stare.ContainsKey(h) || przypiete.Contains(h) || oporne.Contains(h) || !GetWindowRect(h, out var r) || !((GetWindowLong(h, -16) & Podpis) == Podpis && (GetWindowLong(h, -20) & 0x08000080) == 0 || Wtyczka(h, r)) || !MojEkran(h) || Nadaje(h) || Zwykle(h)) return;
            GetWindowThreadProcessId(h, out var p); if (p == pid) return; var gl = GetAncestor(h, 3); int s = -1; if (gl != IntPtr.Zero && gl != h && WOba(gl)) s = oba[0].Contains(gl) ? 0 : 1;
            bool Jego(IntPtr x) { GetWindowThreadProcessId(x, out var px); return px == p; } if (s < 0) { if (WOba(Teraz) && Jego(Teraz)) s = oba[0].Contains(Teraz) ? 0 : 1; else if (oba[0].Any(Jego)) s = 0; else if (oba[1].Any(Jego)) s = 1; else s = StronaOtwieranego(h); }
            if (s < 0) return; ulozone.Add(h); var e = Polowa(s); if (r.L >= e.L && r.R <= e.R) return; e.T += (int)(58 * skala); bool zmienne = (GetWindowLong(h, -16) & Rozciagane) != 0; int w = zmienne ? Math.Min(r.W, (int)(0.94 * e.W)) : r.W, wy = zmienne ? Math.Min(r.H, (int)(0.94 * e.H)) : r.H; var c = Ekran();
            SetWindowPos(h, IntPtr.Zero, Math.Max(c.L, Math.Min(c.R - w, w <= e.W ? e.L + (e.W - w) / 2 : s == 0 ? e.L : e.R - w)), Math.Max(c.T, e.T + (e.H - wy) / 2), w, wy, BezZ | BezAktywacji | NieCzekaj);
        }
        bool Pokazywalne(IntPtr h) => IsWindow(h) && IsWindowVisible(h) && !IsIconic(h) && !przypiete.Contains(h) && Nadaje(h);
        // zamknięte, zwinięte i przeniesione wypadają, a na ich miejsce wchodzi następne okno tego pulpitu; true = coś się zmieniło
        internal bool UzupelnijOba()
        {
            if (oba == null) return false; bool inne = false; for (int s = 0; s < 2; s++) { var l = OknaStrony(s); if (!l.SequenceEqual(naStronie[s])) { naStronie[s].Clear(); naStronie[s].AddRange(l); inne = true; } bool zwiniety = oba[s].Any(h => IsWindow(h) && IsIconic(h)); if (oba[s].RemoveAll(h => !Pokazywalne(h) || Strona(h) != s) > 0) { inne = true; if (zwiniety && oba[s].Count == 0) kosmosNa[s] = true; } if (oba[s].Count == 0 && !kosmosNa[s]) { var n = l.FirstOrDefault(Pokazywalne); if (n != IntPtr.Zero) { oba[s] = new List<IntPtr> { n }; inne = true; } } }
            return inne;
        }
        // zamknięte okno przy dwóch pulpitach: na wierzchu zostaje następne z tego samego, a gdy go nie ma - z drugiego
        bool ZostajeDruga()
        {
            if (oba == null || Teraz == IntPtr.Zero || IsWindowVisible(Teraz)) return false; int s = oba[1].Contains(Teraz) ? 1 : 0; UzupelnijOba(); var n = oba[s].Concat(oba[1 - s]).FirstOrDefault(); if (n == IntPtr.Zero) return false; potem.Stop(); Win.WezKlawiature(n); Pokaz(n); return Teraz == n;
        }
        // Okno, którego Windows nie da ustawić (program uruchomiony jako administrator, zwykłe okno na życzenie), nie mieści się w połowie: stoi nad oboma pulpitami w swojej wielkości, a one czekają pod nim bez zmian (nagranie właściciela 2026-12-29: po takim programie oba pulpity znikały)
        IntPtr gosc;
        void NadPulpitami(IntPtr h) { if (Nad(nasze, h)) Win.WezKlawiature(h); if (gosc == h) return; gosc = h; Dlaczego(h); Zmiana?.Invoke(); }
        // takie okno zamknięte albo zwinięte: wraca program, w którym się pracowało, a nie następne okno, które Windows sam wyciąga
        bool PoGosciu(IntPtr h)
        {
            if (gosc == IntPtr.Zero || h == gosc) return false; bool zeszlo = !IsWindowVisible(gosc) || IsIconic(gosc); gosc = IntPtr.Zero; return zeszlo && oba != null && !WOba(h) && (Pulpit(h) || stare.ContainsKey(h)) && WrocNaPulpity();
        }
        bool WrocNaPulpity()
        {
            var n = Teraz != IntPtr.Zero && IsWindowVisible(Teraz) && !IsIconic(Teraz) ? Teraz : KosmosTu >= 0 ? nasze : IntPtr.Zero; if (n == IntPtr.Zero) return false; Win.WezKlawiature(n); return true;
        }
        void UstawOba(IntPtr naGorze) { var l = oba[0].Concat(oba[1]).Where(h => h != naGorze).ToList(); Postaw(naGorze); Razem(naGorze, l.Where(Postaw).ToList()); }
        // okna, które widać razem: drugie tuż pod tym na wierzchu. Na sam wierzch Windows wpuszcza tylko program, w którym się pracuje, więc drugi zostawał za Kosmosem i był czarny (nagrania właściciela 2026-12-29)
        void Razem(IntPtr naGorze, List<IntPtr> inne) { NadKregi(naGorze); foreach (var h in inne) SetWindowPos(h, naGorze, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); PilnujObu(); }
        // Windows podnosi cudze okno z opóźnieniem, czasem dopiero po sekundzie. Czekamy i ponawiamy; Kosmos schodzi dopiero po dwóch sekundach, bo zepchnięty za wcześnie odsłaniał przypadkowe programy i wszystko się mieszało (dziennik właściciela 2026-12-29)
        const int ProbRazem = 20; System.Windows.Threading.DispatcherTimer razem; int razemNr; string widacTeraz = ""; internal event Action Odsloniete;
        void PilnujObu()
        {
            if (razem == null) { razem = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; razem.Tick += Dziennik.Pewnie(() => { bool dalej = ++razemNr <= ProbRazem + 2 && WyniesObie(); var w = string.Join(",", Dzielone(Teraz) ? Widoczne.Where(Odslonieta) : new IntPtr[0]); if (w != widacTeraz) { widacTeraz = w; Odsloniete?.Invoke(); } if (dalej) return; razem.Stop(); OpiszRazem(); }); } razemNr = 0; WyniesObie(); razem.Stop(); razem.Start();
        }
        // true, gdy na miejscu tego okna widać je, a nie coś, co leży między nim a Kosmosem: tylko wtedy Kosmos ma tam otwór
        internal bool Odslonieta(IntPtr h)
        {
            if (!IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out var r)) return false; var x = h; for (int i = 0; i < 300 && (x = Sasiad(x, 3)) != IntPtr.Zero; i++)
            {
                if (x == nasze) return true; if (!IsWindowVisible(x) || IsIconic(x) || WOba(x) || !Nadaje(x) || !GetWindowRect(x, out var c)) continue; if (Math.Min(r.R, c.R) - Math.Max(r.L, c.L) > 40 && Math.Min(r.B, c.B) - Math.Max(r.T, c.T) > 40) return false;
            }
            return true;
        }
        // przy Kosmosie na jednej połowie program z drugiej leży tuż pod nim
        internal void TuzPodKosmosem(IntPtr h) { if (!Odslonieta(h) && !IsIconic(h)) SetWindowPos(h, nasze, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); }
        // do dziennika: gdzie okna, które mają stać razem, naprawdę stoją i czy nic ich nie zakrywa
        string opisRazem = "";
        void OpiszRazem()
        {
            if (koniec || Teraz == IntPtr.Zero || !Dzielone(Teraz)) return; var t = string.Join(", ", Widoczne.Select(h => { GetWindowRect(h, out var r); var p = Pole(h); return Path.GetFileName(Win.Program(h)) + " " + r.L + "," + r.T + " " + r.W + "x" + r.H + " (miejsce " + p.L + "," + p.T + " " + p.W + "x" + p.H + ")" + (Nad(nasze, h) ? " POD KOSMOSEM" : "") + (IsIconic(h) ? " zwinięte" : ""); }));
            if (t != opisRazem) { opisRazem = t; Dziennik.Uwaga((oba == null ? "obok siebie: " : "dwa pulpity, okna: ") + t); }
        }
        // okna, które mają być widoczne, a leżą pod Kosmosem
        IEnumerable<IntPtr> Zakryte() => koniec || Teraz == IntPtr.Zero || KosmosTu >= 0 || !Dzielone(Teraz) ? Enumerable.Empty<IntPtr>() : Widoczne.Where(x => Nad(nasze, x));
        // true: patrzeć dalej
        bool WyniesObie()
        {
            var z = Zakryte().ToList(); if (z.Count == 0) return razemNr < 5;
            if (razemNr >= ProbRazem) { if (oba == null) return true; var h = z[0] == Teraz ? z[z.Count - 1] : z[0]; SetWindowPos(nasze, h, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); Dziennik.Uwaga("dwa okna: Kosmos zszedł pod " + Path.GetFileName(Win.Program(h))); return true; }
            NadKregi(Teraz); foreach (var h in z) if (h != Teraz) SetWindowPos(h, Teraz, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); return true;
        }
        internal IReadOnlyList<IntPtr> NaPulpicieStrony(int s) => naStronie[s]; internal IReadOnlyList<IntPtr> WidoczneStrony(int s) => oba[s]; bool Rzad(int s) => naStronie[s].Count > oba[s].Count && oba[s].Count > 0;
        // ---------- granica między pulpitami ----------
        // Zwykle na środku. Program, którego nie da się tak zwęzić (Studio Pro), dostaje tyle, ile potrzebuje, a drugi pulpit resztę (właściciel 2026-12-29: „niech dopasowuje”). Liczą się wszystkie otwarte okna pulpitu, także zwinięte, więc granica nie skacze przy przełączaniu; wraca na środek, gdy taki program się zamknie
        int przesuniecie; readonly Dictionary<IntPtr, (int mowi, int widac, int kiedy)> najmniej = new Dictionary<IntPtr, (int, int, int)>(); internal int Granica { get { var e = Ekran(); return e.L + e.W / 2 + (oba == null || DwaKosmosy ? 0 : przesuniecie); } }
        // true = granica stoi teraz gdzie indziej
        bool UstalGranice()
        {
            bool para = oba == null && Para && !pion; if (oba == null && !para) { if (paraL == IntPtr.Zero) przesuniecie = 0; najmniej.Clear(); return false; } var strony = para ? new[] { new List<IntPtr> { lewe }, new List<IntPtr> { prawe } } : oba; foreach (var h in najmniej.Keys.Where(h => !IsWindow(h)).ToList()) najmniej.Remove(h);
            foreach (var h in strony[0].Concat(strony[1]).Where(h => !IsIconic(h)))
            {
                // pytamy co 5 s: po schowaniu panelu w programie da się go czasem bardziej zwęzić i granica może wrócić
                int teraz = Environment.TickCount; if (!najmniej.TryGetValue(h, out var n0) || unchecked(teraz - n0.kiedy) > 5000) { int mowi = Stala(h) && GetWindowRect(h, out var rs) ? rs.W - Brzegi(h).L - Brzegi(h).R : Dopuszcza(h).minW; n0 = (mowi, mowi == n0.mowi ? n0.widac : 0, teraz); najmniej[h] = n0; }
                // nie powiedział o swojej najmniejszej szerokości, ale po kilku próbach dalej jest szerszy
                if (proby.TryGetValue(h, out var t) && t.ile > 2 && unchecked(teraz - t.od) > 600 && !IsHungAppWindow(h) && !IsZoomed(h) && GetWindowRect(h, out var r)) { var b = Brzegi(h); int w = r.W - b.L - b.R; if (w > Pole(h).W + 2 && w > n0.widac) najmniej[h] = (n0.mowi, w, n0.kiedy); }
            }
            int P(double x) => (int)Math.Round(x * skala); var e = Ekran(); int Trzeba(int s) => (para ? strony[s] : naStronie[s].Concat(oba[s])).Select(h => najmniej.TryGetValue(h, out var n) ? Math.Max(n.mowi, n.widac) : 0).DefaultIfEmpty(0).Max() + P(para ? 18 : 36);
            int sr = e.W / 2, lewa = Trzeba(0), prawa = e.W - Trzeba(1), c = lewa > prawa ? (lewa + prawa) / 2 : Math.Min(Math.Max(sr, lewa), prawa); c = Math.Max((int)(0.32 * e.W), Math.Min((int)(0.68 * e.W), c)) - sr; if (c == przesuniecie) return false; przesuniecie = c; foreach (var h in strony[0].Concat(strony[1])) { nadane.Remove(h); proby.Remove(h); } return true;
        }
        void PilnujGranicy() { if (!UstalGranice()) return; if (oba == null) { Postaw(lewe); Postaw(prawe); } else if (WOba(Teraz)) UstawOba(Teraz); else foreach (var h in oba[0].Concat(oba[1]).ToList()) Postaw(h); Zmiana?.Invoke(); }
        // cała połowa razem z nazwą pulpitu i rzędem okien
        internal Prostokat Polowa(int s) { int P(double x) => (int)Math.Round(x * skala); var e = Ekran(); e.B -= listwa + P(6); e.T += P(8); int c = Granica; if (s == 0) { e.L += P(8); e.R = c - P(4); } else { e.L = c + P(4); e.R -= P(8); } return e; }
        Prostokat PoleOba(IntPtr h)
        {
            int P(double x) => (int)Math.Round(x * skala); int s = oba[0].Contains(h) ? 0 : 1; var e = Polowa(s); e.L += P(12); e.R -= P(12); e.T += P(58 + 42); e.B -= P(Rzad(s) ? 72 : 14); return e;
        }

        // miejsce na oprawę: 12 po bokach, 46 u góry na tytuł (zasłania też pasek tytułu Windows), 8 nad listwą
        Prostokat PoleCale() { int P(double x) => (int)Math.Round(x * skala); var e = Ekran(); e.B -= listwa + P(8); e.T += P(46); e.L += P(12); e.R -= P(12); return e; }
        internal Prostokat Pole(IntPtr h)
        {
            int P(double x) => (int)Math.Round(x * skala); if (WOba(h)) return PoleOba(h); var e = PoleCale(); bool wraca = oba == null && !Para && zwinietePary.ContainsKey(h) && !zwinietePary.ContainsKey(h == paraL ? paraP : paraL) && IsWindow(h == paraL ? paraP : paraL), wPionie = wraca ? paraPion : pion, pierwszy = h == (wraca ? paraL : lewe); if (!wraca && !WParze(h))
            {
                if (Oporne(h) && GetWindowRect(h, out var r)) { var b = Brzegi(h); return new Prostokat { L = r.L + b.L, T = r.T + b.T, R = r.R - b.R, B = r.B - b.B }; } if (!wlasne.TryGetValue(h, out var w)) return e;
                if (!gdzie.TryGetValue(h, out var g0)) g0 = (0.5, 0.5); int x = e.L + (int)((e.W - w.w) * g0.x), y = e.T + (int)((e.H - w.h) * g0.y); return new Prostokat { L = x, T = y, R = x + w.w, B = y + w.h };
            }
            if (wPionie) { int g = e.T + (e.H - P(46)) / 2; if (pierwszy) e.B = g; else e.T = g + P(46); return e; } int s = e.L + e.W / 2 + przesuniecie; if (pierwszy) e.R = s - P(6); else e.L = s + P(6); return e;
        }
        internal IEnumerable<IntPtr> Widoczne => Teraz == IntPtr.Zero ? new IntPtr[0] : WOba(Teraz) ? oba[0].Concat(oba[1]) : WParze(Teraz) ? new[] { lewe, prawe } : new[] { Teraz };

        // ---------- kilka ekranów ----------
        bool naInnym; IntPtr pelne; readonly Dictionary<IntPtr, (int od, bool tu)> wDrodze = new Dictionary<IntPtr, (int, bool)>();   // okno przenoszone na inny ekran: Windows przestawia je dopiero po chwili
        static readonly Dictionary<IntPtr, Zapis> przeniesione = new Dictionary<IntPtr, Zapis>();   // pierwotne miejsca okien, które zmieniają ekran
        bool MojEkran(IntPtr h) { if (wDrodze.TryGetValue(h, out var d)) { if (unchecked(Environment.TickCount - d.od) < 2500) return d.tu; wDrodze.Remove(h); } return MonitorFromWindow(h, 2) == MonitorFromWindow(nasze, 2); }
        internal bool Tu(IntPtr h) => stare.ContainsKey(h) || MojEkran(h);
        internal event Action<IntPtr> NaInnym;   // okno na innym ekranie wyszło na wierzch
        internal event Action<IntPtr> Uciekl;   // okno przeszło na inny ekran bez nas (Win+Shift+strzałka)
        // gra albo film, którego nie ustawiamy, na całym ekranie
        internal bool PelneObce => pelne != IntPtr.Zero && Biezacy == IntPtr.Zero && IsWindowVisible(pelne) && !IsIconic(pelne) && MojEkran(pelne) && PelnyEkran(pelne);
        // oddaje okno innemu ekranowi razem z jego pierwotnym miejscem, przeniesionym tak samo
        internal void Wypusc(IntPtr h, Prostokat cel)
        {
            var e = Ekran(); if (!stare.ContainsKey(h)) Zapamietaj(h, out _); if (stare.TryGetValue(h, out var z)) { var m = z.M; int w = Math.Min(m[8] - m[6], cel.W), wy = Math.Min(m[9] - m[7], cel.H); m[6] = cel.L + Math.Max(0, Math.Min(cel.W - w, m[6] - e.L)); m[7] = cel.T + Math.Max(0, Math.Min(cel.H - wy, m[7] - e.T)); m[8] = m[6] + w; m[9] = m[7] + wy; przeniesione[h] = z; }
            var drugi = Rozlacz(h); Zapomnij(h); wDrodze[h] = (Environment.TickCount, false); Zapisz(); if (ostatni == h) ostatni = IntPtr.Zero; if (tlo == h) tlo = IntPtr.Zero; if (film == h) film = IntPtr.Zero; if (h != Biezacy) return; Teraz = IntPtr.Zero; if (drugi != IntPtr.Zero && IsWindowVisible(drugi)) { Teraz = drugi; Postaw(drugi); } Zmiana?.Invoke();
        }
        // zwykłe okno z innego ekranu na nasz: ta sama wielkość, a miejsce tak samo daleko od rogu
        internal void NaMoj(IntPtr h)
        {
            var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref m) || !GetWindowRect(h, out var r)) return; var e = Ekran(); bool caly = IsZoomed(h); if (caly) ShowWindowAsync(h, 4); int w = Math.Min(caly ? e.W * 2 / 3 : r.W, e.W), wy = Math.Min(caly ? e.H * 2 / 3 : r.H, e.H - listwa), l = e.L + Math.Max(0, Math.Min(e.W - w, r.L - m.Caly.L)), t = e.T + Math.Max(0, Math.Min(e.H - listwa - wy, r.T - m.Caly.T)); SetWindowPos(h, IntPtr.Zero, l, t, w, wy, BezZ | BezAktywacji | NieCzekaj);
        }
        internal void Przyjmij(IntPtr h, bool wlasna) { wDrodze[h] = (Environment.TickCount, true); Pokaz(h); if (wlasna && Teraz == h && !wlasne.ContainsKey(h)) Wielkosc(h, false); }
        // na ekranie bez Orbita okno staje jak zwykłe okno Windows
        internal static void PostawZwykle(IntPtr h) { if (!przeniesione.TryGetValue(h, out var z)) return; przeniesione.Remove(h); Przywroc(z); }
        // ekran odłączony: jego okna Windows przenosi sam, a pierwotne miejsca czekają na nie
        internal void Rozwiaz() { foreach (var x in stare) if (IsWindow(x.Key)) przeniesione[x.Key] = x.Value; stare.Clear(); }

        // pytanie programu na wierzchu (okno z właścicielem albo bez rozciąganej ramki): jego treść bez paska Windows - dostaje małą oprawę
        internal bool Pytanie(out IntPtr h, out Prostokat tresc)
        {
            h = GetForegroundWindow(); tresc = new Prostokat(); if (Teraz == IntPtr.Zero || h == Teraz || stare.ContainsKey(h) || Pulpit(h) || !IsWindowVisible(h)) return false; GetWindowThreadProcessId(h, out var p); if (p == pid || GetAncestor(h, 3) != Teraz) return false;
            if ((GetWindowLong(h, -16) & Podpis) != Podpis || !GetWindowRect(h, out var r)) return false; var b = Brzegi(h); if (b.T == 0) return false; tresc = new Prostokat { L = r.L + Math.Max(1, b.L), T = r.T + b.T, R = r.R - Math.Max(1, b.R), B = r.B - Math.Max(1, b.B) }; return tresc.W > 40 && tresc.H > 20;
        }

        // okno zapisu na cały ekran zasłania program, o który pyta; raz dostaje rozsądną wielkość na środku, a dalej decyduje użytkownik (Windows pamięta ją na następny raz)
        readonly HashSet<IntPtr> zmniejszone = new HashSet<IntPtr>();
        internal void ZmniejszPytanie(IntPtr h)
        {
            if (oba != null || zmniejszone.Contains(h)) return; zmniejszone.RemoveWhere(x => !IsWindow(x)); zmniejszone.Add(h); if ((GetWindowLong(h, -16) & Rozciagane) == 0 || IsZoomed(h) || !GetWindowRect(h, out var r)) return; var e = PoleCale(); if (r.W < 0.88 * e.W || r.H < 0.8 * e.H) return;
            int w = (int)(0.64 * e.W), wy = (int)(0.74 * e.H); SetWindowPos(h, IntPtr.Zero, e.L + (e.W - w) / 2, e.T + (e.H - wy) / 2, w, wy, BezZ | BezAktywacji | NieCzekaj);
        }

        readonly HashSet<IntPtr> oporne = new HashSet<IntPtr>();   // uruchomione jako administrator - Windows nie pozwala ich przestawiać
        readonly Dictionary<IntPtr, (int x, int y, int w, int wy, int ile, int od)> proby = new Dictionary<IntPtr, (int, int, int, int, int, int)>();
        // gdzie okno stało, zanim je ruszyliśmy: tam wróci
        bool Zapamietaj(IntPtr h, out Miejsce m)
        {
            m = new Miejsce { Dl = Marshal.SizeOf(typeof(Miejsce)) }; if (!GetWindowPlacement(h, ref m)) return false; GetWindowThreadProcessId(h, out var p);
            if (przeniesione.TryGetValue(h, out var pz) && pz.Pid == p) { stare[h] = pz; przeniesione.Remove(h); } else stare[h] = new Zapis { H = h.ToInt64(), Pid = p, M = new[] { m.Fl, m.Jak, m.MinX, m.MinY, m.MaxX, m.MaxY, m.P.L, m.P.T, m.P.R, m.P.B } }; return true;
        }
        // false = tego okna nie wolno nam ustawiać
        bool Postaw(IntPtr h)
        {
            if (!stare.ContainsKey(h))
            {
                if (!Zapamietaj(h, out var m)) return true; Zapisz(); Przejscia(h, false); if (stoi(Win.Program(h)) is double[] s0) { gdzie[h] = (s0[0], s0[1]); if (s0.Length == 4) rozmiar[h] = (s0[2], s0[3]); } Dobierz(h, m); if (!Stala(h) && wOknie(Win.Program(h))) SwojaWielkosc(h);
            }
            if (!IsWindowVisible(h)) return true; if (IsZoomed(h) && przyjete.Contains(h)) wlasne.Remove(h); if (IsIconic(h) || IsZoomed(h)) ShowWindowAsync(h, 9);   // okna, które program sam schował, nigdy nie pokazujemy za niego - zostałoby czarne (2026-12-23, Przeglądarka)
            var b = Brzegi(h); if (wlasne.ContainsKey(h) && !Dzielone(h) && !IsIconic(h) && nadane.TryGetValue(h, out var na) && GetWindowRect(h, out var te))
            {
                // program sam zmienił wielkość swojego okna (następny krok instalatora): idziemy za nim, zamiast wracać do poprzedniej
                if (te.W == na.w && te.H == na.h) przyjete.Add(h); else if (przyjete.Remove(h)) wlasne[h] = Przytnij(te.W - b.L - b.R, te.H - b.T - b.B);
            }
            var c = Pole(h); int x = c.L - b.L, y = c.T - b.T, w = c.W + b.L + b.R, wy = c.H + b.T + b.B; nadane[h] = (w, wy);
            if (GetWindowRect(h, out var r) && r.L == x && r.T == y && r.W == w && r.H == wy) { proby.Remove(h); return true; }
            // program, który sam ogranicza swoją wielkość, zostaje taki, jaki chce być - po kilku próbach nie szarpiemy się z nim co 2 s
            int ile = proby.TryGetValue(h, out var t) && t.x == x && t.y == y && t.w == w && t.wy == wy ? t.ile + 1 : 1, od = ile > 1 ? t.od : Environment.TickCount; proby[h] = (x, y, w, wy, ile, od);
            // nie przyjął naszej wielkości (ma swoją najmniejszą albo największą): oprawa idzie za prawdziwym oknem, zamiast stać w środku niego (właściciel 2026-12-27, Narzędzie Wycinanie). Pełnego ekranu próbujemy dłużej, bo program może się jeszcze wczytywać
            if (ile > 1 && unchecked(Environment.TickCount - od) > (wlasne.ContainsKey(h) ? 700 : 8000) && !IsHungAppWindow(h) && !Dzielone(h) && !IsIconic(h) && !IsZoomed(h) && r.W > 0 && (r.W != w || r.H != wy)) { var s = Przytnij(r.W - b.L - b.R, r.H - b.T - b.B); if (!wlasne.TryGetValue(h, out var s1) || s1 != s) { wlasne[h] = s; proby.Remove(h); return Postaw(h); } }
            if (ile > 5) return true;
            if (SetWindowPos(h, IntPtr.Zero, x, y, w, wy, BezZ | BezAktywacji | NieCzekaj) || Marshal.GetLastWin32Error() != 5) return true;
            Zapomnij(h); oporne.Add(h); Zapisz(); Nieposluszne?.Invoke(Win.Program(h)); return false;   // 5 = brak dostępu
        }

        // ile okna ma wystawać poza pole: niewidoczne brzegi do rozciągania i pasek tytułu (tylko prawdziwy pasek Windows; menu programu zostaje widoczne)
        Prostokat Brzegi(IntPtr h)
        {
            var b = new Prostokat(); if (!GetWindowRect(h, out var r)) return b; bool minimalne = IsIconic(h) || IsZoomed(h);
            // okno w trakcie przesuwania ma przez chwilę dwa różne położenia - liczą się tylko pomiary, między którymi się nie ruszyło
            try { for (int i = 0; i < 4 && !minimalne; i++) { bool ma = DwmGetWindowAttribute(h, 9, out var w, Marshal.SizeOf(typeof(Prostokat))) == 0 && w.W > 0; var r0 = r; if (!GetWindowRect(h, out r)) return b; if (r.L != r0.L || r.T != r0.T || r.R != r0.R || r.B != r0.B) continue; if (!ma || w.L - r.L > 24 * skala || r.R - w.R > 24 * skala || r.B - w.B > 24 * skala || w.L < r.L || w.R > r.R) break; b.L = Math.Max(0, w.L - r.L); b.R = Math.Max(0, r.R - w.R); b.B = Math.Max(0, r.B - w.B); break; } } catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException) { }
            int st = GetWindowLong(h, -16); if ((st & Podpis) != Podpis) return b;
            var a = new Prostokat(); try { var dpi = GetDpiForWindow(h); if (!AdjustWindowRectExForDpi(ref a, st, false, GetWindowLong(h, -20), dpi == 0 ? 96 : dpi)) return b; } catch (EntryPointNotFoundException) { return b; }   // Windows sprzed 1607 - pasek zostaje
            if (b.L == 0 && minimalne) { b.L = b.R = b.B = Math.Max(0, a.R - 1); }
            long p = 0; if (!ClientToScreen(h, ref p)) return b; int gora = (int)(p >> 32) - r.T; if (minimalne || gora >= -a.T - 2) b.T = -a.T;   // własny pasek programu (przeglądarki) jest w środku okna - nie ma czego chować
            return b;
        }
        // po zmianie listwy, rozdzielczości albo pary
        internal void Popraw() { if (Teraz != IntPtr.Zero && WOba(Teraz)) UstawOba(Teraz); else if (Teraz != IntPtr.Zero && Nadaje(Teraz)) { Postaw(Teraz); if (WParze(Teraz)) Postaw(Teraz == lewe ? prawe : lewe); } }
        // program sam zmienił rozmiar po starcie (wczytał swoje okno) - ustawiamy jeszcze raz, wołane co 2 s tylko dla tego na wierzchu
        internal void Pilnuj()
        {
            foreach (var h in stare.Keys.Where(x => !IsWindow(x)).ToList()) { Zapomnij(h); oporne.RemoveWhere(x => !IsWindow(x)); Zapisz(); if (h == lewe || h == prawe) { var d = h == lewe ? prawe : lewe; lewe = prawe = IntPtr.Zero; if (d == Teraz) Postaw(d); } }
            if (Teraz != IntPtr.Zero && stare.ContainsKey(Teraz) && IsWindowVisible(Teraz) && MaleNaWierzchu(Teraz)) { var ma = Teraz; Zapomnij(ma); Zapisz(); NadStery(ma); Teraz = IntPtr.Zero; Zmiana?.Invoke(); return; }   // odtwarzacz sam przeszedł w małe okienko
            if (oba != null && Teraz == IntPtr.Zero && UzupelnijOba()) Zmiana?.Invoke();   // na drugiej połowie coś zamknięto, gdy pracuje się w Kosmosie
            if (oba != null && Teraz != IntPtr.Zero && IsIconic(Teraz) && Strona(Teraz) >= 0) { Pusto?.Invoke(); return; }
            if (oba != null && Teraz != IntPtr.Zero && !ZostajeDruga() && UzupelnijOba()) { if (WOba(Teraz)) UstawOba(Teraz); Zmiana?.Invoke(); }
            if (Teraz == IntPtr.Zero || PelnyEkranFilm(Teraz)) return; foreach (var h in Widoczne.ToList()) if (Nadaje(h) && !IsIconic(h)) Postaw(h);
        }
        bool PelnyEkranFilm(IntPtr h) { if ((GetWindowLong(h, -16) & Podpis) == Podpis || !GetWindowRect(h, out var r)) return false; var e = Ekran(); return r.L <= e.L && r.T <= e.T && r.R >= e.R && r.B >= e.B; }
        internal bool FilmNaCalymEkranie => Biezacy != IntPtr.Zero && PelnyEkranFilm(Biezacy);

        // ---------- powrót do zwykłego Windows ----------
        // przy zamykaniu i zwijaniu Windows wygasza okno razem ze swoim paskiem tytułu, już bez naszej ramki; w Orbicie to okno po prostu znika
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int cb);
        static void Przejscia(IntPtr h, bool tak) { int w = tak ? 0 : 1; try { DwmSetWindowAttribute(h, 3, ref w, 4); } catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException) { } }
        static void Przywroc(Zapis z)
        {
            var h = new IntPtr(z.H); if (!IsWindow(h) || z.M == null || z.M.Length != 10) return; GetWindowThreadProcessId(h, out var p); if (p != z.Pid) return; Przejscia(h, true); if (z.Gora) SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj);
            var a = z.M; var m = new Miejsce { Dl = Marshal.SizeOf(typeof(Miejsce)), Fl = 4, Jak = !IsWindowVisible(h) ? 0 : a[1] == 2 ? 2 : a[1] == 3 ? 3 : 4, MinX = a[2], MinY = a[3], MaxX = a[4], MaxY = a[5], P = new Prostokat { L = a[6], T = a[7], R = a[8], B = a[9] } }; 
            if (SetWindowPlacement(h, ref m)) return;
            if (m.Jak != 4 && m.Jak != 0) ShowWindowAsync(h, m.Jak); SetWindowPos(h, IntPtr.Zero, a[6], a[7], a[8] - a[6], a[9] - a[7], BezZ | BezAktywacji | NieCzekaj);   // druga droga, gdy Windows odmówi pierwszej; 4 = bez zabierania klawiatury; na odpowiedź programu nigdy nie czekamy (Fl 4)
        }
        void Zapisz() { try { if (stare.Count == 0) { File.Delete(plik); return; } Directory.CreateDirectory(Path.GetDirectoryName(plik)); File.WriteAllText(plik, new JavaScriptSerializer().Serialize(stare.Values.ToList())); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "okna.json"); } }
        static void PoAwarii(string plik) { try { if (!File.Exists(plik)) return; foreach (var z in new JavaScriptSerializer().Deserialize<List<Zapis>>(File.ReadAllText(plik)) ?? new List<Zapis>()) Przywroc(z); File.Delete(plik); } catch (Exception ex) { Dziennik.Blad(ex, "okna.json"); } }
        // zwykłe okno na zawsze (cały program) albo tylko raz: to jedno okno, dopóki nie zostanie zamknięte (właściciel 2026-12-27: „do odwołania albo raz”)
        static readonly HashSet<IntPtr> raz = new HashSet<IntPtr>(); static readonly HashSet<string> razNastepne = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal static List<IntPtr> TylkoRaz() => raz.Where(IsWindow).ToList(); internal static List<string> CzekajaRaz() => razNastepne.ToList();
        internal bool Zwykle(IntPtr h) { if (raz.Contains(h)) return true; var s = Win.KluczOkna(h); if (razNastepne.Count > 0 && !stare.ContainsKey(h) && razNastepne.Remove(s)) { raz.RemoveWhere(x => !IsWindow(x)); raz.Add(h); return true; } return wolne(s); }
        internal void Raz(IntPtr h, bool tak) { if (tak) raz.Add(h); else raz.Remove(h); } internal void RazNastepne(string prog, bool tak) { if (tak) razNastepne.Add(prog); else razNastepne.Remove(prog); } internal bool CzekaRaz(string prog) => razNastepne.Contains(prog);
        internal void Oddaj(IntPtr h) { if (!stare.TryGetValue(h, out var z)) return; var drugi = Rozlacz(h); Zapomnij(h); Przywroc(z); Zapisz(); if (Teraz != h) return; Teraz = widziane = IntPtr.Zero; if (drugi != IntPtr.Zero && IsWindowVisible(drugi)) Postaw(drugi); Zmiana?.Invoke(); }
        void Zapomnij(IntPtr h) { stare.Remove(h); wlasne.Remove(h); nadane.Remove(h); przyjete.Remove(h); proby.Remove(h); gdzie.Remove(h); rozmiar.Remove(h); przypiete.Remove(h); }
        bool koniec;
        public void Dispose() { if (koniec) return; koniec = true; burza.Stop(); czuwa.Stop(); potem.Stop(); UnhookWinEvent(hook); UnhookWinEvent(hookP); foreach (var h in podniesione) if (IsWindow(h)) SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); foreach (var z in stare.Values) Przywroc(z); stare.Clear(); if (druga) { var pa = MojPasek(); if (pa != IntPtr.Zero) SetWindowPos(pa, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); } else { przypiete.Clear(); foreach (var z in przeniesione.Values) Przywroc(z); przeniesione.Clear(); } Zapisz(); GC.KeepAlive(zd); GC.KeepAlive(zdP); }
    }
}
