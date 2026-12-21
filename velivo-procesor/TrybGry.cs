using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoProcesor
{
    // 🎮 tryb gry: gra na pełnym ekranie (okno na cały monitor i karta graficzna pracuje) - przez czas gry Velivo trzyma znak Local\Velivo.Gra,
    // a Velivo Kopia, kopia w Velivo i porządki Serwera filmów czekają do końca gry (KopiaSkladniki.TrybGry). Po wyjściu z gry wszystko wraca samo.
    // Cały system spokojniej: programy w tle, które pracują, dostają tryb wydajności 🍃 i niższy priorytet (ProBalance, gra = true), indeksowanie Windows Search
    // wstrzymane (usługa WSearch, tylko gdy działała i program ma uprawnienia administratora) - po grze wszystko wraca. Nic nie jest zamykane ani wyłączane na stałe.
    // Film / strona na pełnym ekranie to nie gra (karta prawie nie pracuje). Wejście po 5 s, wyjście po 10 s - bez skakania przy Alt+Tab.
    static class TrybGry
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MonInfo i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MonInfo { public int Size; public Rect Mon, Work; public uint Flags; }

        static Mutex znak; static int tak, nie;
        public static bool Wlaczony => znak != null;
        public static string Gra = "";

        static bool PelnyEkran()
        {
            var h = GetForegroundWindow(); if (h == IntPtr.Zero) return false;
            var cn = new StringBuilder(64); GetClassName(h, cn, 64); var c = cn.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;   // pulpit, pasek zadań
            if (!GetWindowRect(h, out var r)) return false;
            var mi = new MonInfo { Size = Marshal.SizeOf(typeof(MonInfo)) };
            if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) return false;
            return r.L <= mi.Mon.L && r.T <= mi.Mon.T && r.R >= mi.Mon.R && r.B >= mi.Mon.B;
        }

        // co sekundę z pętli pomiarów
        public static void Krok(Pomiar p, bool wlaczone)
        {
            bool gra = wlaczone && PelnyEkran() && p.Gpu >= 30;
            if (gra) { tak++; nie = 0; } else { nie++; tak = 0; }
            if (znak == null && tak >= 5) { try { znak = new Mutex(false, @"Local\Velivo.Gra"); Gra = p.Program; Szukanie(false); } catch (Exception) { } }
            else if (znak != null && (nie >= 10 || !wlaczone)) Koniec();
        }
        // koniec gry albo zamknięcie programu - indeksowanie wraca (programy w tle przywraca ProBalance)
        public static void Koniec() { if (znak == null) return; znak.Dispose(); znak = null; Gra = ""; Szukanie(true); }
        public static bool SzukanieWstrzymane => szukanieWstrzymane; static bool szukanieWstrzymane;
        static void Szukanie(bool wznow)
        {
            try
            {
                using (var sc = new System.ServiceProcess.ServiceController("WSearch"))
                {
                    if (!wznow && Silnik.Admin() && sc.Status == System.ServiceProcess.ServiceControllerStatus.Running) { sc.Stop(); szukanieWstrzymane = true; }
                    else if (wznow && szukanieWstrzymane) { szukanieWstrzymane = false; sc.Start(); }
                }
            }
            catch (Exception) { }
        }
    }
}
