using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace VelivoProcesor
{
    // ⚖ ProBalance (jak w Process Lasso): gdy procesor jest mocno zajęty (w trybie gry - zawsze), programy W TLE, które zjadają dużo procesora, dostają na chwilę
    // niższy priorytet i tryb wydajności Windows 11 (EcoQoS: niższy zegar, mniej ciepła) - program, z którym pracujesz (okno na wierzchu),
    // nie przycina się. Wszystko wraca, gdy program się uspokoi, trafi na wierzch, procesor odpocznie albo ProBalance zostanie wyłączony / program zamknięty.
    // Tylko programy z priorytetem Normalny, bez systemu, dźwięku i programów Velivo. Do tego ⬆⬇ priorytet wybrany dla programu (profil), też cofany.
    // Pomiar co 2 s z otwartych raz uchwytów - bez kosztu.
    sealed class ProBalance
    {
        const uint QueryLimited = 0x1000, SetInfo = 0x0200;
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long c, out long e, out long k, out long u);
        [DllImport("kernel32.dll")] static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint pc);
        [StructLayout(LayoutKind.Sequential)] struct Throttle { public uint Version, ControlMask, StateMask; }
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int cls, ref Throttle info, int size);
        const uint Normal = 0x20, BelowNormal = 0x4000, High = 0x80;

        static readonly HashSet<string> Pomin = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "Idle", "System", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "dwm", "explorer", "audiodg", "fontdrvhost", "ctfmon",
          "MsMpEng", "SearchHost", "ShellExperienceHost", "StartMenuExperienceHost", "TextInputHost", "sihost", "taskhostw", "RuntimeBroker", "vlc", "obs64", "obs32" };

        // 🛠 praca zlecona przez Ciebie: programy uruchomione z okna na wierzchu albo z terminala / środowiska programisty (budowa, kompilacja, eksport)
        // to NIE są „programy w tle” - ProBalance ich nie hamuje (wcześniej kompilator i dotnet dostawały niższy priorytet i niższy zegar - budowa trwała wielokrotnie dłużej)
        static readonly HashSet<string> Zlecajace = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "powershell", "pwsh", "cmd", "WindowsTerminal", "OpenConsole", "conhost", "devenv", "Code", "rider64", "idea64", "studio64", "bash", "wsl" };
        static readonly HashSet<string> Narzedzia = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "cl", "link", "MSBuild", "dotnet", "VBCSCompiler", "csc", "java", "ISCC", "gradle", "node", "python", "ffmpeg", "HandBrakeCLI", "7z" };
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Pe32 { public int Size, Usage, Pid; public IntPtr Heap; public int Module, Threads, Parent, Base, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref Pe32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref Pe32 e);
        static Dictionary<int, (int Parent, string Name)> Drzewo()
        {
            var d = new Dictionary<int, (int, string)>(); var h = CreateToolhelp32Snapshot(2, 0); if (h == IntPtr.Zero || h == new IntPtr(-1)) return d;
            try { var e = new Pe32 { Size = Marshal.SizeOf<Pe32>() }; if (Process32FirstW(h, ref e)) do { d[e.Pid] = (e.Parent, System.IO.Path.GetFileNameWithoutExtension(e.Exe ?? "")); } while (Process32NextW(h, ref e)); }
            finally { CloseHandle(h); }
            return d;
        }
        static bool Zlecony(int id, string n, int fg, Dictionary<int, (int Parent, string Name)> d)
        {
            if (Narzedzia.Contains(n)) return true;
            for (int i = 0, p = id; i < 12 && d.TryGetValue(p, out var x) && x.Parent > 4 && x.Parent != p; i++)
            { p = x.Parent; if (p == fg || d.TryGetValue(p, out var y) && Zlecajace.Contains(y.Name)) return true; }
            return false;
        }

        sealed class Proc { public IntPtr H; public string Name; public long Czas; public int Wysoko, Spokoj; public bool Obnizony, Eco, Zlec; public uint Profil, Oryg; public double Ost = -1; }
        readonly Dictionary<int, Proc> procs = new Dictionary<int, Proc>();
        readonly int rdzenie = Environment.ProcessorCount; long ostTick; int spokojCalosc;
        public string Opis = ""; public int Liczba;   // co teraz robi - słowami do okna; ile programów w tle uspokojonych (wykres)

        // co 2 s: cpu = obciążenie całego procesora (%), fg = proces okna na wierzchu, prio(nazwa) = 1 Wysoki / -1 Niski / 0 bez zmian, bezPb(nazwa) = nie uspokajać
        public void Krok(bool wlaczony, double cpu, int fg, Func<string, int> prio, Func<string, bool> bezPb, bool gra = false)
        {
            long now = Stopwatch.GetTimestamp(); double dt = ostTick == 0 ? 0 : (now - ostTick) / (double)Stopwatch.Frequency; ostTick = now;
            var zywe = new HashSet<int>(); var drzewo = Drzewo();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    int id = p.Id; string n; try { n = p.ProcessName; } catch (Exception) { continue; }
                    if (id <= 4 || Pomin.Contains(n) || n.StartsWith("Velivo", StringComparison.OrdinalIgnoreCase)) continue;
                    zywe.Add(id);
                    if (!procs.TryGetValue(id, out var x))
                    {
                        var h = OpenProcess(QueryLimited | SetInfo, false, id);
                        x = new Proc { H = h, Name = n }; procs[id] = x;   // bez uprawnień (inny użytkownik, system) - H = 0, pomijany
                    }
                    if (x.H == IntPtr.Zero) continue;
                    // ⬆⬇ priorytet z profilu programu (wraca, gdy profil usunięty)
                    int pr = prio(n); uint chce = pr > 0 ? High : pr < 0 ? BelowNormal : 0;
                    if (chce != 0)
                    {
                        if (x.Obnizony) Przywroc(x);
                        uint jest = GetPriorityClass(x.H);
                        if (jest != chce) { if (x.Profil == 0) x.Oryg = jest; if (SetPriorityClass(x.H, chce)) x.Profil = chce; }
                    }
                    else if (x.Profil != 0) { if (GetPriorityClass(x.H) == x.Profil) SetPriorityClass(x.H, x.Oryg == 0 ? Normal : x.Oryg); x.Profil = 0; }
                    if (!GetProcessTimes(x.H, out _, out _, out var k, out var u)) continue;
                    long t = k + u; double proc = dt > 0 && x.Czas > 0 ? (t - x.Czas) / 1e7 / dt / rdzenie * 100 : 0; x.Czas = t; if (dt > 0) x.Ost = proc;   // % całego procesora
                    x.Zlec = id != fg && Zlecony(id, n, fg, drzewo);
                    if (!wlaczony || chce != 0 || bezPb(n)) { if (x.Obnizony) Przywroc(x); continue; }
                    bool tlo = id != fg && !x.Zlec;
                    if (x.Obnizony)
                    {
                        x.Spokoj = proc < 3 ? x.Spokoj + 1 : 0;
                        if (!tlo || !gra && (x.Spokoj >= 3 || spokojCalosc >= 3)) Przywroc(x);   // na wierzchu, spokojny 6 s albo procesor odpoczywa; w trakcie gry zostaje uspokojony do końca gry
                    }
                    else if (tlo && (gra ? proc > 2 : cpu > 60 && proc > 10))   // 🎮 w trakcie gry - każdy program w tle, który pracuje (jak tryb wydajności 🍃 w Menedżerze zadań)
                    {
                        if (++x.Wysoko >= 2 && GetPriorityClass(x.H) == Normal && SetPriorityClass(x.H, BelowNormal)) { x.Obnizony = true; x.Spokoj = 0; x.Eco = Eco(x.H, true); }
                    }
                    else x.Wysoko = 0;
                }
            }
            spokojCalosc = cpu < 35 ? spokojCalosc + 1 : 0;
            foreach (var id in procs.Keys.Where(i => !zywe.Contains(i)).ToList()) { if (procs[id].H != IntPtr.Zero) CloseHandle(procs[id].H); procs.Remove(id); }
            var ob = procs.Values.Where(x => x.Obnizony).ToList(); var nazwy = ob.Select(x => x.Name).Distinct().ToList();
            Liczba = nazwy.Count;
            Opis = !wlaczony ? Tr("wyłączony") : nazwy.Count == 0 ? Tr("czuwa – nic nie przeszkadza")
                : Tr("w tle uspokojone: ") + string.Join(", ", nazwy.Take(4)) + (nazwy.Count > 4 ? Tr(" i ") + (nazwy.Count - 4) + Tr(" inne") : "") + (ob.Any(x => x.Eco) ? Tr(" (tryb wydajności Windows + niższy priorytet)") : Tr(" (niższy priorytet)"));
        }

        // 🍃 programy teraz uspokojone (tryb wydajności / niższy priorytet) - znaczek w oknie „Jak myśli AI”
        public HashSet<string> Uspokojone()
        {   // z wątku okna, a lista zmienia się w pętli pomiarów - przy zmianie w trakcie odczytu pusto (za sekundę od nowa)
            try { return new HashSet<string>(procs.Values.ToList().Where(x => x.Obnizony).Select(x => x.Name), StringComparer.OrdinalIgnoreCase); }
            catch (Exception) { return new HashSet<string>(); }
        }
        // 🎓 do nauki programów: obciążenie samego procesu na wierzchu w % jednego rdzenia (program liczący jednym wątkiem = 100 % - jemu też pomaga Turbo); -1 = nieznane
        // razem z pracą, którą ten program zlecił (budowa z terminala: kompilator, pakowanie jednym rdzeniem) - najbardziej obciążony z nich; wcześniej AI widziało tylko
        // samo okno terminala (prawie 0 %) i wybierało Cichy, który zwalniał właśnie ten jeden pracujący rdzeń
        public double Zlecona => RdzenProcesu(-1);   // sama praca zlecona, bez okna na wierzchu
        public double RdzenProcesu(int pid)
        {
            double m = procs.TryGetValue(pid, out var x) && x.Ost >= 0 ? x.Ost : -1;
            try { foreach (var z in procs.Values.ToList()) if (z.Zlec && z.Ost > m) m = z.Ost; } catch (Exception) { }
            return m < 0 ? -1 : Math.Min(100, m * rdzenie);
        }

        // tryb wydajności Windows 11 (EcoQoS): włączony = niższy zegar dla programu; wyłączony = Windows decyduje jak zwykle. Windows 10 - nic (zostaje sam priorytet)
        static bool Eco(IntPtr h, bool on)
        {
            var st = new Throttle { Version = 1, ControlMask = on ? 1u : 0u, StateMask = on ? 1u : 0u };
            try { return SetProcessInformation(h, 4, ref st, Marshal.SizeOf(typeof(Throttle))); } catch (Exception) { return false; }
        }
        void Przywroc(Proc x) { if (GetPriorityClass(x.H) == BelowNormal) SetPriorityClass(x.H, Normal); if (x.Eco) Eco(x.H, false); x.Obnizony = false; x.Eco = false; x.Wysoko = 0; }
        public void PrzywrocWszystkie()
        {
            foreach (var x in procs.Values.Where(x => x.H != IntPtr.Zero))
                try { if (x.Obnizony) Przywroc(x); if (x.Profil != 0) { if (GetPriorityClass(x.H) == x.Profil) SetPriorityClass(x.H, x.Oryg == 0 ? Normal : x.Oryg); x.Profil = 0; } } catch (Exception) { }
        }
    }
}
