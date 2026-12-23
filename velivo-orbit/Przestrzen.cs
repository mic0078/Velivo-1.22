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
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kl, string t);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint fl);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref Monitor i);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool AdjustWindowRectExForDpi(ref Prostokat r, int st, bool menu, int ex, uint dpi);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Prostokat r, int cb);

        const int Podpis = 0x00C00000, Rozciagane = 0x00040000;
        const uint BezZ = 0x4, BezAktywacji = 0x10, NieCzekaj = 0x4000;
        internal static string Plik = Path.Combine(Dziennik.Folder, "okna.json");
        // pierwotne miejsce okna: uchwyt i proces (po ponownym starcie uchwyt mógłby należeć do kogoś innego)
        public sealed class Zapis { public long H { get; set; } public uint Pid { get; set; } public int[] M { get; set; } }

        readonly Zdarzenie zd; readonly IntPtr hook, nasze; readonly Func<string, bool> wolne; readonly Dictionary<IntPtr, Zapis> stare = new Dictionary<IntPtr, Zapis>(); readonly uint pid; readonly DispatcherTimer potem = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        readonly DispatcherTimer czuwa = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; IntPtr widziane;
        IntPtr lewe, prawe, czeka; int listwa; double skala = 1;
        IntPtr teraz; internal IntPtr Ostatni { get { return IsWindow(ostatni) ? ostatni : IntPtr.Zero; } } IntPtr ostatni;   // program sprzed powrotu do kręgów
        internal IntPtr Teraz { get => teraz; private set { teraz = value; if (value != IntPtr.Zero) ostatni = value; } }   // program na wierzchu; 0 = kręgi albo pełny ekran
        internal event Action Zmiana, Pusto; internal event Action<string> Nieposluszne;

        // nasze = okno kręgów, listwaPx = wysokość listwy w punktach ekranu; wolneOkna = programy, którym użytkownik zostawił zwykłe okno
        internal Przestrzen(IntPtr nasze, Func<string, bool> wolneOkna)
        {
            this.nasze = nasze; wolne = wolneOkna; GetWindowThreadProcessId(nasze, out pid); PoAwarii();
            zd = (a, b, h, ob, d, e, f) => { if (ob == 0) Zmienilo(h); }; hook = SetWinEventHook(3, 3, IntPtr.Zero, zd, 0, 0, 0);   // 3 = inne okno na wierzchu
            czuwa.Tick += (s, e) => { var h = GetForegroundWindow(); if (h != widziane) Zmienilo(h); if (Teraz != IntPtr.Zero && !IsWindow(Teraz)) { GetWindowThreadProcessId(h, out var q); if (Pulpit(h) || q == pid) Pusto?.Invoke(); } }; czuwa.Start();   // zapas, gdy Windows nie zgłosi zmiany; samo porównanie uchwytu
            potem.Tick += (s, e) => { potem.Stop(); var h = GetForegroundWindow(); if (Pulpit(h) && (Teraz != IntPtr.Zero || h != IntPtr.Zero)) Pusto?.Invoke(); };
        }
        internal void Listwa(int px, double sk) { listwa = px; skala = sk; Popraw(); }
        internal double Skala => skala;

        static string Klasa(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
        // prawdziwy pasek Windows na wierzch - ikony przy zegarze innych programów mieszkają tylko w nim; schodzi, gdy użytkownik kliknie w kręgi
        internal static bool PasekNaWierzch() { var h = FindWindow("Shell_TrayWnd", null); return h != IntPtr.Zero && SetForegroundWindow(h) && SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
        internal static bool WindowsNaWierzchu() { var h = GetForegroundWindow(); return Pulpit(h) || Klasa(h) == "Shell_TrayWnd"; }
        static bool Pulpit(IntPtr h) { if (h == IntPtr.Zero) return true; var k = Klasa(h); return k == "Progman" || k == "WorkerW"; }
        internal Prostokat Ekran() { var m = new Monitor { Dl = Marshal.SizeOf(typeof(Monitor)) }; GetMonitorInfo(MonitorFromWindow(nasze, 2), ref m); return m.Caly; }
        // wysokość paska Windows na dole naszego ekranu (listwa ma go całego zasłonić); 0 = schowany albo przy innej krawędzi
        internal int PasekWindows() { var h = FindWindow("Shell_TrayWnd", null); var e = Ekran(); return h != IntPtr.Zero && IsWindowVisible(h) && GetWindowRect(h, out var r) && r.B >= e.B && r.T > e.T + e.H / 2 && r.W > e.W / 2 && r.L >= e.L && r.R <= e.R ? e.B - r.T : 0; }

        // zwykłe okno programu na naszym ekranie, z którym można coś zrobić; pytania programów (bez rozciąganej ramki, z właścicielem) zostają swojej wielkości
        bool Nadaje(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindowVisible(h)) return false; GetWindowThreadProcessId(h, out var p); if (p == pid) return false;
            int st = GetWindowLong(h, -16), ex = GetWindowLong(h, -20); if ((st & Rozciagane) == 0 || (ex & 0x80) != 0) return false;
            if (MonitorFromWindow(h, 2) != MonitorFromWindow(nasze, 2)) return false;   // drugi monitor zostaje taki, jaki jest
            var k = Klasa(h); return k != "Shell_TrayWnd" && k != "Windows.UI.Core.CoreWindow" && !Pulpit(h) && !wolne(Win.Program(h));
        }
        bool PelnyEkran(IntPtr h) { if (stare.ContainsKey(h) || IsZoomed(h) || !GetWindowRect(h, out var r)) return false; var e = Ekran(); return r.L <= e.L && r.T <= e.T && r.R >= e.R && r.B >= e.B; }

        void Zmienilo(IntPtr h)
        {
            widziane = h; potem.Stop(); GetWindowThreadProcessId(h, out var p); if (h == nasze) { Teraz = IntPtr.Zero; Zmiana?.Invoke(); return; }
            if (p == pid) return;   // nasza listwa i menu
            if (Pulpit(h)) { potem.Start(); return; }   // program zamknięty albo „pokaż pulpit” - chwila na następne okno, potem kręgi zamiast pulpitu Windows
            var g = GetAncestor(h, 3); if (g != IntPtr.Zero && g != h && Nadaje(g)) { if (g == Teraz) { Zmiana?.Invoke(); return; } h = g; }   // pytanie programu - na wierzchu jest jego program
            if (!Nadaje(h)) { if (PelnyEkran(h) || wolne(Win.Program(h))) { Teraz = IntPtr.Zero; Zmiana?.Invoke(); } return; }
            if (PelnyEkran(h)) { Teraz = IntPtr.Zero; Zmiana?.Invoke(); return; }   // film w przeglądarce na cały ekran
            Pokaz(h);
        }
        // kręgi na wierzch także wtedy, gdy Windows nie oddał nam klawiatury (na chwilę nad wszystkim, potem zwykłe okno)
        internal void Kregi() { SetWindowPos(nasze, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); SetWindowPos(nasze, new IntPtr(-2), 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji); widziane = nasze; Teraz = IntPtr.Zero; Zmiana?.Invoke(); }
        internal void Pokaz(IntPtr h)
        {
            if (czeka != IntPtr.Zero && czeka != h) { lewe = IsWindow(czeka) ? czeka : IntPtr.Zero; prawe = lewe == IntPtr.Zero ? IntPtr.Zero : h; czeka = IntPtr.Zero; if (lewe != IntPtr.Zero) Postaw(lewe); }
            Teraz = h; Postaw(h); if (h == lewe || h == prawe) { var d = h == lewe ? prawe : lewe; if (IsWindow(d)) { Postaw(d); SetWindowPos(d, h, 0, 0, 0, 0, 0x1 | 0x2 | BezAktywacji | NieCzekaj); } }
            Zmiana?.Invoke();
        }

        // para obok siebie: następny otwarty program stanie po prawej
        internal bool Para => lewe != IntPtr.Zero && prawe != IntPtr.Zero && IsWindow(lewe) && IsWindow(prawe);
        internal bool WParze(IntPtr h) => Para && (h == lewe || h == prawe);
        internal void CzekajNaDrugi() { if (Teraz != IntPtr.Zero) czeka = Teraz; }
        internal bool Czeka => czeka != IntPtr.Zero;
        internal void NieCzekajNaDrugi() => czeka = IntPtr.Zero;
        internal void Sam() { lewe = prawe = IntPtr.Zero; if (Teraz != IntPtr.Zero) Postaw(Teraz); Zmiana?.Invoke(); }

        // miejsce na oprawę: 12 po bokach, 46 u góry na tytuł (zasłania też pasek tytułu Windows), 8 nad listwą
        internal Prostokat Pole(IntPtr h) { int P(double x) => (int)Math.Round(x * skala); var e = Ekran(); e.B -= listwa + P(8); e.T += P(46); e.L += P(12); e.R -= P(12); if (!WParze(h)) return e; int s = e.L + e.W / 2; if (h == lewe) e.R = s - P(6); else e.L = s + P(6); return e; }
        internal IEnumerable<IntPtr> Widoczne => Teraz == IntPtr.Zero ? new IntPtr[0] : WParze(Teraz) ? new[] { lewe, prawe } : new[] { Teraz };

        // pytanie programu na wierzchu (okno z właścicielem albo bez rozciąganej ramki): jego treść bez paska Windows - dostaje małą oprawę
        internal bool Pytanie(out IntPtr h, out Prostokat tresc)
        {
            h = GetForegroundWindow(); tresc = new Prostokat(); if (Teraz == IntPtr.Zero || h == Teraz || stare.ContainsKey(h) || Pulpit(h) || !IsWindowVisible(h)) return false; GetWindowThreadProcessId(h, out var p); if (p == pid || GetAncestor(h, 3) != Teraz) return false;
            if ((GetWindowLong(h, -16) & Podpis) != Podpis || !GetWindowRect(h, out var r)) return false; var b = Brzegi(h); if (b.T == 0) return false; tresc = new Prostokat { L = r.L + Math.Max(1, b.L), T = r.T + b.T, R = r.R - Math.Max(1, b.R), B = r.B - Math.Max(1, b.B) }; return tresc.W > 40 && tresc.H > 20;
        }

        void Postaw(IntPtr h)
        {
            if (!stare.ContainsKey(h))
            {
                var m = new Miejsce { Dl = Marshal.SizeOf(typeof(Miejsce)) }; if (!GetWindowPlacement(h, ref m)) return; GetWindowThreadProcessId(h, out var p);
                stare[h] = new Zapis { H = h.ToInt64(), Pid = p, M = new[] { m.Fl, m.Jak, m.MinX, m.MinY, m.MaxX, m.MaxY, m.P.L, m.P.T, m.P.R, m.P.B } }; Zapisz();
            }
            if (IsIconic(h) || IsZoomed(h)) ShowWindowAsync(h, 9);
            var c = Pole(h); var b = Brzegi(h); int x = c.L - b.L, y = c.T - b.T, w = c.W + b.L + b.R, wy = c.H + b.T + b.B;
            if (GetWindowRect(h, out var r) && r.L == x && r.T == y && r.W == w && r.H == wy) return;
            if (!SetWindowPos(h, IntPtr.Zero, x, y, w, wy, BezZ | BezAktywacji | NieCzekaj)) { stare.Remove(h); Zapisz(); Nieposluszne?.Invoke(Win.Program(h)); }   // program uruchomiony jako administrator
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
        internal void Popraw() { if (Teraz != IntPtr.Zero && Nadaje(Teraz)) { Postaw(Teraz); if (WParze(Teraz)) Postaw(Teraz == lewe ? prawe : lewe); } }
        // program sam zmienił rozmiar po starcie (wczytał swoje okno) - ustawiamy jeszcze raz, wołane co 2 s tylko dla tego na wierzchu
        internal void Pilnuj()
        {
            foreach (var h in stare.Keys.Where(x => !IsWindow(x)).ToList()) { stare.Remove(h); Zapisz(); if (h == lewe || h == prawe) { var d = h == lewe ? prawe : lewe; lewe = prawe = IntPtr.Zero; if (d == Teraz) Postaw(d); } }
            if (Teraz == IntPtr.Zero || PelnyEkranFilm(Teraz)) return; foreach (var h in Widoczne.ToList()) if (Nadaje(h) && !IsIconic(h)) Postaw(h);
        }
        bool PelnyEkranFilm(IntPtr h) { if ((GetWindowLong(h, -16) & Podpis) == Podpis || !GetWindowRect(h, out var r)) return false; var e = Ekran(); return r.L <= e.L && r.T <= e.T && r.R >= e.R && r.B >= e.B; }
        internal bool FilmNaCalymEkranie => Teraz != IntPtr.Zero && PelnyEkranFilm(Teraz);

        // ---------- powrót do zwykłego Windows ----------
        static void Przywroc(Zapis z)
        {
            var h = new IntPtr(z.H); if (!IsWindow(h) || z.M == null || z.M.Length != 10) return; GetWindowThreadProcessId(h, out var p); if (p != z.Pid) return;
            var a = z.M; var m = new Miejsce { Dl = Marshal.SizeOf(typeof(Miejsce)), Fl = IsHungAppWindow(h) ? 4 : 0, Jak = a[1] == 2 ? 2 : a[1] == 3 ? 3 : 4, MinX = a[2], MinY = a[3], MaxX = a[4], MaxY = a[5], P = new Prostokat { L = a[6], T = a[7], R = a[8], B = a[9] } }; 
            if (SetWindowPlacement(h, ref m)) return;
            if (m.Jak != 4) ShowWindowAsync(h, m.Jak); SetWindowPos(h, IntPtr.Zero, a[6], a[7], a[8] - a[6], a[9] - a[7], BezZ | BezAktywacji | NieCzekaj);   // druga droga, gdy Windows odmówi pierwszej; 4 = bez zabierania klawiatury; na zawieszony program nie czekamy (Fl 4)
        }
        void Zapisz() { try { if (stare.Count == 0) { File.Delete(Plik); return; } Directory.CreateDirectory(Path.GetDirectoryName(Plik)); File.WriteAllText(Plik, new JavaScriptSerializer().Serialize(stare.Values.ToList())); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "okna.json"); } }
        static void PoAwarii() { try { if (!File.Exists(Plik)) return; foreach (var z in new JavaScriptSerializer().Deserialize<List<Zapis>>(File.ReadAllText(Plik)) ?? new List<Zapis>()) Przywroc(z); File.Delete(Plik); } catch (Exception ex) { Dziennik.Blad(ex, "okna.json"); } }
        internal void Oddaj(IntPtr h) { if (!stare.TryGetValue(h, out var z)) return; stare.Remove(h); Przywroc(z); Zapisz(); }
        bool koniec;
        public void Dispose() { if (koniec) return; koniec = true; czuwa.Stop(); potem.Stop(); UnhookWinEvent(hook); foreach (var z in stare.Values) Przywroc(z); stare.Clear(); Zapisz(); GC.KeepAlive(zd); }
    }
}
