using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoOrbit
{
    // 😴 to, co w Windows zbędne przy Orbicie, pracuje wolniej w tle (właściciel 2026-12-25, wybrał wszystkie trzy grupy): menu Start z wyszukiwarką, widżety oraz telefon, Copilot i Teams z zamkniętym oknem.
    // Nic nie jest zamykane ani zatrzymywane: tylko niższy priorytet i tryb wydajności Windows 11 - bez praw administratora. Program wyjęty na wierzch budzi się od razu (najwyżej 0,4 s),
    // a po wyjściu z Orbita, na pulpicie Windows i przy zwykłych oknach wszystko wraca. Programu z priorytetem wybranym przez kogoś innego (użytkownik, Velivo Procesor) nie rusza, a gdy ktoś zmieni go później - oddaje mu program razem z trybem wydajności
    static class Usypianie
    {
        static readonly HashSet<string> Zawsze = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "StartMenuExperienceHost.exe", "SearchHost.exe", "SearchApp.exe", "Widgets.exe", "WidgetService.exe", "WidgetBoard.exe" };
        static readonly HashSet<string> BezOkna = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PhoneExperienceHost.exe", "YourPhone.exe", "Copilot.exe", "ms-teams.exe", "msteams.exe" };
        const string Przegladarka = "msedgewebview2.exe";   // widżety, wyszukiwarka i Teams rysują się w takich procesach; bierzemy tylko ich własne

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Wpis { public uint Ile, Uzycie, Pid; public IntPtr Sterta; public uint Modul, Watki, Rodzic; public int Baza; public uint Fl; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Plik; }
        [StructLayout(LayoutKind.Sequential)] struct Oszczedzanie { public uint Wersja, Co, Stan; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint co, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr s, ref Wpis w);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr s, ref Wpis w);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint prawa, bool dziedzicz, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint p);
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int co, ref Oszczedzanie o, int ile);
        delegate bool Kazde(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(Kazde f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int ile);
        const uint Zwykly = 0x20, Nizszy = 0x4000;

        // śpiące: numer procesu -> otwarty uchwyt (dopóki jest otwarty, Windows nie da tego numeru innemu programowi)
        static readonly Dictionary<uint, IntPtr> spia = new Dictionary<uint, IntPtr>(); static readonly object kl = new object(); static Timer zegar; static bool dziala; static uint wyjety;
        static readonly string Znacznik = Path.Combine(Dziennik.Folder, "usypianie");   // zostaje po awarii - wtedy następny start najpierw wszystko budzi
        internal static int Ile { get { lock (kl) return spia.Count; } }

        internal static void Ustaw(bool tak)
        {
            lock (kl)
            {
                if (dziala == tak) return; dziala = tak; if (!tak) { zegar?.Dispose(); zegar = null; foreach (var x in spia) { Obudz(x.Value); CloseHandle(x.Value); } spia.Clear(); Usun(); return; }
                zegar = new Timer(_ => { try { Przejrzyj(); } catch (Exception ex) { Dziennik.Blad(ex, "usypianie"); } }, null, 5000, 20000);   // pierwszy raz po starcie, gdy Windows już wstanie
            }
        }
        // co 0,4 s, gdy Orbit prowadzi okna: użytkownik wyjął śpiące na wierzch
        internal static void NaWierzchu() { GetWindowThreadProcessId(GetForegroundWindow(), out var pid); if (pid == wyjety || !Monitor.TryEnter(kl)) return; try { wyjety = pid; if (spia.TryGetValue(pid, out var h)) { Obudz(h); CloseHandle(h); spia.Remove(pid); } } finally { Monitor.Exit(kl); } }   // trwa przegląd = następnym razem; okno na niego nie czeka

        internal static void Przejrzyj()
        {
            var l = new List<Wpis>(); var s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1)) return; try { var w = new Wpis { Ile = (uint)Marshal.SizeOf(typeof(Wpis)) }; if (Process32FirstW(s, ref w)) do l.Add(w); while (Process32NextW(s, ref w)); } finally { CloseHandle(s); }
            var zOknem = new HashSet<uint>(); Kazde f = (h, x) => { if (IsWindowVisible(h) && GetWindowTextLength(h) > 0 && !Ukryte(h)) { GetWindowThreadProcessId(h, out var p); zOknem.Add(p); } return true; }; EnumWindows(f, IntPtr.Zero); GetWindowThreadProcessId(GetForegroundWindow(), out var teraz);
            var maSpac = new HashSet<uint>(l.Where(x => x.Pid != teraz && (Zawsze.Contains(x.Plik) || BezOkna.Contains(x.Plik) && !zOknem.Contains(x.Pid))).Select(x => x.Pid)); foreach (var x in l.Where(x => x.Plik.Equals(Przegladarka, StringComparison.OrdinalIgnoreCase)))
            {
                // własny proces przeglądarki: ktoś z jego przodków śpi
                uint r = x.Rodzic; for (int i = 0; i < 4 && r != 0; i++) { if (maSpac.Contains(r)) { maSpac.Add(x.Pid); break; } var p = l.FirstOrDefault(y => y.Pid == r); if (p.Plik == null || !p.Plik.Equals(Przegladarka, StringComparison.OrdinalIgnoreCase)) break; r = p.Rodzic; }
            }
            lock (kl)
            {
                if (!dziala) return; foreach (var x in spia.Where(x => !maSpac.Contains(x.Key) || GetPriorityClass(x.Value) != Nizszy).ToList()) { Obudz(x.Value); CloseHandle(x.Value); spia.Remove(x.Key); } bool poAwarii = spia.Count == 0 && File.Exists(Znacznik);
                foreach (var pid in maSpac.Where(p => !spia.ContainsKey(p)))
                {
                    var h = OpenProcess(0x1000 | 0x0200, false, pid); if (h == IntPtr.Zero) continue; var pr = GetPriorityClass(h); if (pr != Zwykly && !(poAwarii && pr == Nizszy) || !SetPriorityClass(h, Nizszy)) { CloseHandle(h); continue; } Oszczedzaj(h, true); spia[pid] = h;
                }
                if (spia.Count > 0 && !File.Exists(Znacznik)) try { Directory.CreateDirectory(Dziennik.Folder); File.WriteAllText(Znacznik, ""); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "usypianie"); }
            }
        }
        static bool Ukryte(IntPtr h) { try { return DwmGetWindowAttribute(h, 14, out var v, 4) == 0 && v != 0; } catch (DllNotFoundException) { return false; } }
        static void Obudz(IntPtr h) { if (GetPriorityClass(h) == Nizszy) SetPriorityClass(h, Zwykly); Oszczedzaj(h, false); }
        // Windows 10 tego nie zna - zostaje sam priorytet
        static void Oszczedzaj(IntPtr h, bool tak) { var o = new Oszczedzanie { Wersja = 1, Co = tak ? 1u : 0u, Stan = tak ? 1u : 0u }; try { SetProcessInformation(h, 4, ref o, Marshal.SizeOf(typeof(Oszczedzanie))); } catch (EntryPointNotFoundException) { } }
        static void Usun() { try { File.Delete(Znacznik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "usypianie"); } }
    }
}
