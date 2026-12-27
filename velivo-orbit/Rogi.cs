using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoOrbit
{
    // 🔍 ile można zaokrąglić dany program, żeby niczego mu nie uciąć. Ogląda same narożniki obrazu okna: gładkie tło i proste pasy wolno zaokrąglić, przycisk, ikonę, suwak czy tekst - nie.
    // Obraz nie opuszcza pamięci i nie jest zapisywany; zostaje jedna liczba na program. Uczy się: mniejsze zaokrąglenie przyjmuje od razu, do większego wraca dopiero po wielu zgodnych pomiarach
    static class Rogi
    {
        internal const int Najwiecej = 28, Najmniej = 10;
        public sealed class Wiedza { public int R { get; set; } = Najwiecej; public int Zgodnych { get; set; } public int Mozna { get; set; } = Najwiecej; }

        [StructLayout(LayoutKind.Sequential)] struct Naglowek { internal int Size, Width, Height; internal short Planes, Bits; internal int Comp, SizeImage, Xp, Yp, Used, Imp; }
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint fl);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Przestrzen.Prostokat r);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Naglowek n, uint uz, out IntPtr bity, IntPtr s, uint o);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

        static int zajety;
        // w tle; wynik (promień w punktach niezależnych od skali) tylko wtedy, gdy obraz dało się odczytać
        internal static void Zmierz(IntPtr h, Przestrzen.Prostokat pole, double skala, Action<int> wynik)
        {
            if (Interlocked.Exchange(ref zajety, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(_ => { try { var r = Obejrzyj(h, pole, skala); if (r != null) wynik(r.Value); } catch (Exception ex) { Dziennik.Blad(ex, "rogi"); } finally { zajety = 0; } });
        }
        static int? Obejrzyj(IntPtr h, Przestrzen.Prostokat pole, double skala)
        {
            if (IsHungAppWindow(h) || !GetWindowRect(h, out var o)) return null; int w = o.W, wy = o.H, ox = pole.L - o.L, oy = pole.T - o.T, b = (int)Math.Ceiling(Najwiecej * skala), pas = b * 5 / 2; if (ox < 0 || oy < 0 || ox + pole.W > w || oy + pole.H > wy || pole.W < 2 * pas || pole.H < 2 * pas) return null;
            return Zdjecie(h, (dc, bity, sz, wys) =>
            {
                if (sz != w || wys != wy) return (int?)null; int naj = Najwiecej; bool obraz = false; var wiersz = new int[pas]; var t = new int[pas, pas];
                for (int k = 0; k < 4; k++)
                {
                    bool prawy = (k & 1) == 1, dolny = k > 1; for (int y = 0; y < pas; y++) { int yy = oy + (dolny ? pole.H - 1 - y : y), xx = ox + (prawy ? pole.W - pas : 0); Marshal.Copy(IntPtr.Add(bity, (int)(((long)yy * w + xx) * 4)), wiersz, 0, pas); for (int x = 0; x < pas; x++) { int c = wiersz[prawy ? pas - 1 - x : x] & 0xFFFFFF; t[y, x] = c; obraz |= c != 0; } }
                    naj = Math.Min(naj, Promien(t, skala));
                }
                return obraz ? naj : (int?)null;   // sama czerń = Windows nie dał obrazu (np. chroniony film)
            });
        }
        // obraz okna w pamięci na czas pracy f(dc, punkty, szerokość, wysokość); wynik domyślny, gdy Windows go nie dał
        internal static T Zdjecie<T>(IntPtr h, Func<IntPtr, IntPtr, int, int, T> f) { using (var p = new Plotno()) return NaPlotno(h, p) ? f(p.Dc, p.Bity, p.W, p.H) : default; }
        internal static bool NaPlotno(IntPtr h, Plotno p) => !IsHungAppWindow(h) && GetWindowRect(h, out var o) && p.Ustaw(o.W, o.H) && PrintWindow(h, p.Dc, 2);   // 2 = także programy rysujące kartą graficzną
        // miejsce na obraz w pamięci; przy tej samej wielkości używane ponownie, więc film nie zajmuje nowej pamięci co klatkę
        internal sealed class Plotno : IDisposable
        {
            internal IntPtr Dc, Bity; internal int W, H; IntPtr bmp, stara;
            internal bool Ustaw(int w, int h)
            {
                if (Dc != IntPtr.Zero && w == W && h == H) return true; Dispose(); if (w <= 0 || h <= 0) return false; var n = new Naglowek { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
                Dc = CreateCompatibleDC(IntPtr.Zero); bmp = CreateDIBSection(Dc, ref n, 0, out Bity, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) { DeleteDC(Dc); Dc = IntPtr.Zero; return false; } stara = SelectObject(Dc, bmp); W = w; H = h; return true;
            }
            public void Dispose() { if (Dc == IntPtr.Zero) return; SelectObject(Dc, stara); DeleteObject(bmp); DeleteDC(Dc); Dc = Bity = IntPtr.Zero; W = H = 0; }
        }

        // t[y, x] liczone od rogu do środka okna. Treść = punkt inny niż większość swojego wiersza i inny niż większość swojej kolumny (pasy i linie przy krawędzi treścią nie są)
        internal static int Promien(int[,] t, double skala)
        {
            int n = t.GetLength(0), b = Math.Min(n, (int)Math.Ceiling(Najwiecej * skala)); var wi = new int[b]; var ko = new int[b]; var p = new int[n];
            for (int i = 0; i < b; i++) { for (int j = 0; j < n; j++) p[j] = t[i, j]; wi[i] = Wiekszosc(p); for (int j = 0; j < n; j++) p[j] = t[j, i]; ko[i] = Wiekszosc(p); }
            for (int r = Najwiecej; r > Najmniej; r -= 2)
            {
                double R = r * skala, g = R - 1.5 * skala; bool tnie = false;   // 1,5 punktu zapasu od łuku
                for (int y = 0; y < R && y < b && !tnie; y++) for (int x = 0; x < R && x < b; x++) { double dx = R - x - 0.5, dy = R - y - 0.5; if (dx * dx + dy * dy < g * g) break; if (Inny(t[y, x], wi[y]) && Inny(t[y, x], ko[x])) { tnie = true; break; } }
                if (!tnie) return r;
            }
            return Najmniej;
        }
        static bool Inny(int a, int b) => Math.Abs((a >> 16) - (b >> 16)) > 28 || Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) > 28 || Math.Abs((a & 255) - (b & 255)) > 28;
        static int Wiekszosc(int[] p) { var d = new Dictionary<int, int>(); int naj = 0, k = p[0]; foreach (var c in p) { int z = c & 0xF0F0F0; d.TryGetValue(z, out var i); d[z] = ++i; if (i > naj) { naj = i; k = c; } } return k; }

        // true = zaokrąglenie się zmieniło
        internal static bool Naucz(Wiedza w, int r)
        {
            if (r < w.R) { w.R = w.Mozna = r; w.Zgodnych = 0; return true; } if (r == w.R) { w.Zgodnych = 0; w.Mozna = Najwiecej; return false; }
            w.Mozna = Math.Min(w.Mozna <= w.R ? Najwiecej : w.Mozna, r); if (++w.Zgodnych < 12) return false; w.R = w.Mozna; w.Zgodnych = 0; w.Mozna = Najwiecej; return true;
        }
    }
}
