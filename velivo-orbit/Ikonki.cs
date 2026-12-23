using System;
using System.IO;
using System.Runtime.InteropServices;

namespace VelivoOrbit
{
    // 🫥 ikony ze zwykłego pulpitu znikają na czas pracy Orbita (właściciel 2026-12-23) i wracają przy wyjściu. Pliki zostają nietknięte, tapeta też.
    // Chowamy samą listę ikon, nie ustawienie Windows „Pokaż ikony pulpitu”: po nowym zalogowaniu ikony są zawsze.
    // Znacznik na dysku mówi, że schował je Orbit - także ten, którego ktoś zamknął na siłę; ikon wyłączonych przez użytkownika nie włączamy
    static class Ikonki
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr r, IntPtr po, string kl, string t);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
        internal static string Znacznik = Path.Combine(Dziennik.Folder, "pulpit-ukryty");

        // zwykle w „Progman”, przy ruchomych tapetach w jednym z okien „WorkerW”
        internal static IntPtr Lista()
        {
            foreach (var kl in new[] { "Progman", "WorkerW" })
                for (var h = Win.Nastepne(IntPtr.Zero, kl); h != IntPtr.Zero; h = Win.Nastepne(h, kl))
                {
                    var w = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null); if (w == IntPtr.Zero) continue;
                    var l = FindWindowEx(w, IntPtr.Zero, "SysListView32", null); if (l != IntPtr.Zero) return l;
                }
            return IntPtr.Zero;
        }
        static bool Widac(IntPtr l) => (GetWindowLong(l, -16) & 0x10000000) != 0;
        // wołane co chwilę, gdy Orbit jest na wierzchu: przy starcie z Windows pulpit powstaje dopiero po nas, a po awarii Eksploratora - od nowa
        internal static void Ukryj()
        {
            var l = Lista(); if (l == IntPtr.Zero || !Widac(l)) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(Znacznik)); File.WriteAllText(Znacznik, ""); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pulpit"); return; }   // bez znacznika nie byłoby wiadomo, że mają wrócić
            ShowWindowAsync(l, 0);
        }
        internal static void Pokaz()
        {
            if (!File.Exists(Znacznik)) return; var l = Lista(); if (l != IntPtr.Zero) ShowWindowAsync(l, 8);
            try { File.Delete(Znacznik); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pulpit"); }
        }
    }
}
