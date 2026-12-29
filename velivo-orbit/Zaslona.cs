using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 🌌 zasłona przy starcie z Windows (właściciel 2026-12-29: „nie pokazywać pulpitu, to zamula”): staje jako pierwsza rzecz w programie, zanim wczyta się cała reszta, w kolorach Orbita, i schodzi, gdy Kosmos jest już narysowany.
    // Zwykłe okno Windows na własnym wątku, bez WPF, więc jest po ułamku sekundy. Gdyby Orbit się zaciął, schodzi sama po 20 s, a po awarii znika razem z programem
    static class Zaslona
    {
        [StructLayout(LayoutKind.Sequential)] struct Wierzcholek { internal int X, Y; internal ushort R, G, B, A; }
        [StructLayout(LayoutKind.Sequential)] struct Trojkat { internal uint A, B, C; }
        [StructLayout(LayoutKind.Sequential)] struct Wiadomosc { internal IntPtr H; internal uint M; internal IntPtr W, L; internal uint Czas; internal int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct Ramka { internal int L, T, R, B; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(uint ex, string kl, string t, uint st, int x, int y, int w, int h, IntPtr r, IntPtr m, IntPtr i, IntPtr p);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr po, int x, int y, int w, int wy, uint fl);
        [DllImport("user32.dll")] static extern bool PeekMessage(out Wiadomosc m, IntPtr h, uint od, uint do_, uint fl); [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref Wiadomosc m); [DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int DrawText(IntPtr dc, string t, int n, ref Ramka r, uint f);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc); [DllImport("gdi32.dll")] static extern int SetBkMode(IntPtr dc, int m); [DllImport("gdi32.dll")] static extern uint SetTextColor(IntPtr dc, uint k);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFont(int h, int w, int e, int o, int gr, uint i, uint u, uint s, uint zn, uint d, uint c, uint q, uint p, string n);
        [DllImport("msimg32.dll")] static extern bool GradientFill(IntPtr dc, Wierzcholek[] v, int n, Trojkat[] t, int m, uint f);

        static readonly uint[] Jasna = { 0xD3E5F7, 0xE6D9F5, 0xD3EFE1 }, Ciemna = { 0x1E3A5F, 0x4B2A6B, 0x24553F };   // barwy z Kolo.BarwyVelivo i VelivoTlo.Tlo
        static volatile bool koniec; static long PoMs = -1;   // PoMs - po ilu milisekundach od uruchomienia programu stanęła
        static readonly string Pomiar = Path.Combine(Dziennik.Folder, "start.txt"); static bool byla;

        // ustawienia czytane jako tekst, bo ich pełny odczyt trwa dłużej niż sama zasłona
        internal static void Postaw()
        {
            string u = ""; try { if (File.Exists(Uklad.Plik)) u = File.ReadAllText(Uklad.Plik, Encoding.UTF8); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            if (u.Contains("\"StartWTle\":true")) return; bool jasny = !u.Contains("\"Jasny\":false"); byla = true; new Thread(() => { try { Praca(jasny); } catch (Exception ex) { Dziennik.Blad(ex, "zasłona"); } }) { IsBackground = true, Name = "Velivo-zaslona", Priority = ThreadPriority.AboveNormal }.Start();
        }
        static void Praca(bool jasny)
        {
            int w = GetSystemMetrics(0), h = GetSystemMetrics(1); IntPtr ekran = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(ekran), obraz = CreateCompatibleBitmap(ekran, w, h), bylo = SelectObject(dc, obraz); ReleaseDC(IntPtr.Zero, ekran); Maluj(dc, w, h, jasny); SelectObject(dc, bylo); DeleteDC(dc);
            // na wierzchu, bez paska zadań i bez zabierania klawiatury: STATIC z obrazem Windows rysuje sam
            var o = CreateWindowEx(0x08000088, "STATIC", null, 0x8000000E, 0, 0, w, h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (o == IntPtr.Zero) { DeleteObject(obraz); return; }
            var stary = SendMessage(o, 0x172, IntPtr.Zero, obraz); if (stary != IntPtr.Zero && stary != obraz) DeleteObject(stary); SetWindowPos(o, new IntPtr(-1), 0, 0, w, h, 0x50); UpdateWindow(o); PoMs = OdStartu(); var z = Stopwatch.StartNew(); bool napis = false;
            while (!koniec && z.ElapsedMilliseconds < 20000)
            {
                while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1)) DispatchMessage(ref m); SetWindowPos(o, new IntPtr(-1), 0, 0, 0, 0, 0x13);   // pasek zadań i pulpit Windows powstają już po nas i też chcą być na wierzchu
                if (!napis && z.ElapsedMilliseconds > 2500) { napis = true; Napisz(o, w, h, jasny); } Thread.Sleep(40);
            }
            DestroyWindow(o); DeleteObject(obraz);
        }
        // to samo przejście kolorów po skosie co tapeta Orbita, rozpięte między rogami
        static void Maluj(IntPtr dc, int w, int h, bool jasny)
        {
            var k = jasny ? Jasna : Ciemna; Wierzcholek V(double x, double y) { double t = (x + y) / 2, q = t < 0.6 ? t / 0.6 : (t - 0.6) / 0.4; uint k1 = k[t < 0.6 ? 0 : 1], k2 = k[t < 0.6 ? 1 : 2]; ushort M(int p) => (ushort)((((k1 >> p) & 255) * (1 - q) + ((k2 >> p) & 255) * q) * 257); return new Wierzcholek { X = (int)Math.Round(x * w), Y = (int)Math.Round(y * h), R = M(16), G = M(8), B = M(0) }; }
            const int N = 10; var v = new Wierzcholek[(N + 1) * (N + 1)]; var t3 = new Trojkat[2 * N * N]; for (int y = 0, i = 0; y <= N; y++) for (int x = 0; x <= N; x++) v[i++] = V((double)x / N, (double)y / N);
            for (int y = 0, i = 0; y < N; y++) for (int x = 0; x < N; x++) { uint p = (uint)(y * (N + 1) + x); t3[i++] = new Trojkat { A = p, B = p + 1, C = p + N + 1 }; t3[i++] = new Trojkat { A = p + 1, B = p + N + 2, C = p + N + 1 }; } GradientFill(dc, v, v.Length, t3, t3.Length, 2);
        }
        static void Napisz(IntPtr o, int w, int h, bool jasny)
        {
            var dc = GetDC(o); var f = CreateFont(-Math.Max(18, h / 42), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI"); var b = SelectObject(dc, f); SetBkMode(dc, 1); SetTextColor(dc, jasny ? 0x50242Au : 0xFFF2F4u); var r = new Ramka { R = w, B = h }; DrawText(dc, Tr("Chwileczkę…"), -1, ref r, 0x25); SelectObject(dc, b); DeleteObject(f); ReleaseDC(o, dc);
        }
        static long OdStartu() { using (var p = Process.GetCurrentProcess()) return (long)(DateTime.Now - p.StartTime).TotalMilliseconds; }

        // Kosmos jest narysowany. W start.txt zostaje pomiar ostatniego startu
        internal static void Zdejmij()
        {
            if (!byla) return; byla = false; koniec = true; long kosmos = OdStartu(); ThreadPool.QueueUserWorkItem(_ =>
            {
                string pulpit = "?"; try { using (var ja = Process.GetCurrentProcess()) foreach (var p in Process.GetProcessesByName("explorer")) using (p) if (p.SessionId == ja.SessionId) { pulpit = (ja.StartTime - p.StartTime).TotalSeconds.ToString("0.0"); break; } } catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
                try { File.WriteAllText(Pomiar, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\nzasłona po: " + PoMs + " ms\r\nKosmos po: " + kosmos + " ms\r\nOrbit ruszył " + pulpit + " s po pulpicie Windows\r\n", Encoding.UTF8); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pomiar startu"); }
            });
        }
    }
}
