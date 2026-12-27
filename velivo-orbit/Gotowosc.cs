using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoOrbit
{
    // ⏳ kiedy program naprawdę jest gotowy (właściciel 2026-12-25: tunel „dopóki aplikacja nie pokaże swojego okna, nie przełączy się w tryb pełnoekranowy, nie jak startuje, lecz jak się faktycznie uruchomi”).
    // Obrazek startowy bez ramki to jeszcze nie program; okno musi odpowiadać i przestać się zmieniać, a gra zająć cały ekran. Pytanie do użytkownika odsłania ekran od razu
    sealed class Gotowosc
    {
        internal struct Okno { internal IntPtr H; internal Przestrzen.Prostokat P; internal bool Ramka, CalyEkran, Pytanie, Odpowiada; }
        readonly bool gra; IntPtr h; Przestrzen.Prostokat p; double od; bool bylo;
        internal Gotowosc(bool gra) { this.gra = gra; }
        // t: sekundy od kliknięcia. true = można pokazać
        internal bool Krok(Okno? teraz, double t)
        {
            if (teraz == null) { h = IntPtr.Zero; return !bylo && t > (gra ? 45 : 15); }
            var o = teraz.Value; bylo = true; if (o.H != h || o.P.L != p.L || o.P.T != p.T || o.P.R != p.R || o.P.B != p.B || !o.Odpowiada) { h = o.H; p = o.P; od = t; }
            if (o.Pytanie) return true; return t - od >= (o.CalyEkran ? 0.5 : !o.Ramka ? 6 : gra ? 7 : 0.6);
        }

        // osobny wątek: pytanie cudzego okna, czy odpowiada, może potrwać
        static int nr;
        internal static void Czekaj(bool gra, double najdluzej, Action gotowe)
        {
            int ja = Interlocked.Increment(ref nr); var byly = new HashSet<IntPtr>(Win.Otwarte()); new Thread(() =>
            {
                try { var g = new Gotowosc(gra); var z = Stopwatch.StartNew(); while (ja == Volatile.Read(ref nr) && z.Elapsed.TotalSeconds < najdluzej && !g.Krok(Teraz(byly), z.Elapsed.TotalSeconds)) Thread.Sleep(100); }
                catch (Exception ex) { Dziennik.Blad(ex, "czekanie na okno"); }
                if (ja == Volatile.Read(ref nr)) gotowe();
            }) { IsBackground = true, Name = "Velivo-gotowosc", Priority = ThreadPriority.BelowNormal }.Start();
        }
        static Okno? Teraz(HashSet<IntPtr> byly)
        {
            var h = Win.InnyNaWierzchu() ? GetForegroundWindow() : Win.Otwarte().FirstOrDefault(x => !byly.Contains(x)); if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return null; int st = GetWindowLong(h, -16); var k = new StringBuilder(64); GetClassName(h, k, 64);
            return new Okno { H = h, P = r, Ramka = (st & 0x00C00000) == 0x00C00000 || (st & 0x00070000) != 0, CalyEkran = Przestrzen.ZajmujeEkran(h, r), Pytanie = k.ToString() == "#32770", Odpowiada = SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 2, 200, out _) != IntPtr.Zero };
        }
        internal static IntPtr NaWierzchu() => GetForegroundWindow();         [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Przestrzen.Prostokat r); [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint jak, uint ms, out IntPtr wynik);
    }
}
