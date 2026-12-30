using System;
using System.Linq;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🌀 program, który ma tylko okno, dostaje tunel w samym oknie, a dookoła widać Kosmos (właściciel 2026-12-27: „jak użytkownik ustawił dla programu tylko okno, tunel był tylko w naszym oknie, a nie na całym ekranie”).
    // Działający: tam, gdzie jego okno stoi. Dopiero otwierany: tam, gdzie stał ostatnio. Powrót do Kosmosu jest bez tunelu (właściciel 2026-12-30).
    // Strzałki w ramce ustawiają też, jak program się otwiera: w oknie albo na cały ekran (U.WOknie); nieustawiony otwiera się na cały ekran
    sealed partial class Okno
    {
        // ile sekund zwykle otwiera się ten program (procent w tunelu); pierwszy raz: zwykły czas dla programu albo gry
        static string KluczCzasu(Rzecz r) => r.Cel != "" ? r.Cel.ToLowerInvariant() : r.Id; double TypowyCzas(string k, bool gra) => U.CzasyOtwierania.TryGetValue(k, out var s) ? s : gra ? 25 : 5;
        void ZapamietajCzas(string k, double s) { if (k == null || s > 180) return; s = Math.Max(0.5, s); U.CzasyOtwierania[k] = Math.Round(U.CzasyOtwierania.TryGetValue(k, out var b) ? 0.6 * b + 0.4 * s : s, 2); if (U.CzasyOtwierania.Count > 200) U.CzasyOtwierania.Remove(U.CzasyOtwierania.Keys.First(x => x != k)); Zapisz(); }
        int RogOkna => (int)Math.Round(28 * (przestrzen?.Skala ?? 1));
        bool ZwykleOknoWindows(IntPtr h) => przestrzen?.Zwykle(h) != false;
        // null = na cały ekran
        Przestrzen.Prostokat? OknoTunelu(IntPtr h)
        {
            var e = PoleOkna(); Przestrzen.Prostokat r; if (ZwykleOknoWindows(h)) { if (Win.Zwiniete(h) || !Win.Widoczne(h) || !GetWindowRect(h, out r)) return null; }
            else { if (!przestrzen.Jest(h) || !przestrzen.Wlasna(h)) return null; int P(double v) => (int)Math.Round(v * przestrzen.Skala); r = przestrzen.Pole(h); r = new Przestrzen.Prostokat { L = r.L - P(8), T = r.T - P(46), R = r.R + P(8), B = r.B + P(8) }; }
            return Dobre(r, e);
        }
        Przestrzen.Prostokat? OknoTunelu(Rzecz r)
        {
            if (!r.Program) return null; var e = PoleOkna(); var c = U.OknaTunelu.TryGetValue(r.Cel.ToLowerInvariant(), out var d) ? d : U.OknaTunelu.FirstOrDefault(x => ToSamo(r, x.Key)).Value;
            // ma się otworzyć w oknie, ale Orbit nie widział jeszcze, gdzie: tunel w oknie na środku, nie na całym ekranie
            if (c?.Length != 4) { if (!U.WOknie.Any(x => x == r.Cel.ToLowerInvariant() || ToSamo(r, x))) return null; c = new[] { 0.2, 0.14, 0.8, 0.82 }; }
            return Dobre(new Przestrzen.Prostokat { L = e.L + (int)(c[0] * e.W), T = e.T + (int)(c[1] * e.H), R = e.L + (int)(c[2] * e.W), B = e.T + (int)(c[3] * e.H) }, e);
        }
        // okno zmaksymalizowane, na innym monitorze albo za małe na tunel: jak dotąd, na cały ekran
        static Przestrzen.Prostokat? Dobre(Przestrzen.Prostokat r, Przestrzen.Prostokat e)
        {
            r = new Przestrzen.Prostokat { L = Math.Max(e.L, r.L), T = Math.Max(e.T, r.T), R = Math.Min(e.R, r.R), B = Math.Min(e.B, r.B) }; return r.W < 240 || r.H < 200 || r.W > e.W * 0.94 && r.H > e.H * 0.86 ? (Przestrzen.Prostokat?)null : r;
        }
        // tylko programy, które następnym razem też otworzą się w oknie; reszta ma tunel na cały ekran
        void ZapamietajTunel(IntPtr h)
        {
            var prog = Win.Program(h).ToLowerInvariant(); if (prog == "" || EkranOkna(h) != null) return; double[] c = null; if ((ZwykleOknoWindows(h) || przestrzen.Jest(h) && (przestrzen.Stala(h) || U.WOknie.Contains(prog))) && OknoTunelu(h) is Przestrzen.Prostokat q)
            { var e = PoleOkna(); c = new[] { (q.L - e.L) / (double)e.W, (q.T - e.T) / (double)e.H, (q.R - e.L) / (double)e.W, (q.B - e.T) / (double)e.H }.Select(x => Math.Round(x, 4)).ToArray(); }
            U.OknaTunelu.TryGetValue(prog, out var bylo); if (c == null ? bylo == null : bylo != null && bylo.SequenceEqual(c)) return; if (c == null) U.OknaTunelu.Remove(prog); else U.OknaTunelu[prog] = c; Zapisz();
        }
        // po otwarciu; program sam się jeszcze ustawia, więc trzy sekundy po pokazaniu okna
        DispatcherTimer pamietaZ;
        void PamietajOkno(Rzecz r)
        {
            pamietaZ?.Stop(); int n = 0, jest = 0; var t = pamietaZ = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += Dziennik.Pewnie(() =>
            {
                if (++n > 20 || zamyka) { t.Stop(); return; } var h = przestrzen?.Biezacy ?? IntPtr.Zero; if (h == IntPtr.Zero && Win.InnyNaWierzchu()) h = Gotowosc.NaWierzchu(); if (h == IntPtr.Zero || !ToSamo(r, Win.Program(h))) h = OknoDo(r);
                if (h == IntPtr.Zero || !Win.Widoczne(h) || Win.Zwiniete(h) || ++jest < 3) return; t.Stop(); ZapamietajTunel(h);
                // skrót często uruchamia inny plik niż ten, do którego należy okno: miejsce znamy wtedy pod oboma
                string cel = r.Cel.ToLowerInvariant(), prog = Win.Program(h).ToLowerInvariant(); if (cel == "" || cel == prog) return; if (U.OknaTunelu.TryGetValue(prog, out var c)) U.OknaTunelu[cel] = c; else if (!U.OknaTunelu.Remove(cel)) return; Zapisz();
            }); t.Start();
        }
    }
}
