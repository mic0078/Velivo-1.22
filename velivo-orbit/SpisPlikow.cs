using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoOrbit
{
    // 📇 spis plików do szukania w Ładowni (właściciel 2026-12-28: „Buduj Ładownię”). Powstaje dopiero, gdy ktoś wejdzie do Ładowni, i odświeża się najwyżej co kilka godzin: jeden wątek o najniższej ważności, także dla dysku, z przerwą na grę i film na całym ekranie.
    // Leży w pliku, a nie w pamięci: szukanie czyta go od początku do końca, więc nieużywany nie zajmuje niczego. Folderów systemu i programów w nim nie ma. Tylko nazwy, daty i wielkości, nigdy treść; zostaje na tym komputerze
    static class SpisPlikow
    {
        internal sealed class Plik1 { internal string Nazwa, Folder; internal long Dl; internal DateTime Kiedy; internal bool Katalog; internal int Ocena; internal string Sciezka => Path.Combine(Folder, Nazwa); }

        internal static string Miejsce = Path.Combine(Dziennik.Folder, "spis"); const string Swieze = "swieze"; const int Najwiecej = 1000000;
        internal static Func<bool> Czekaj = () => false;   // gra albo film na całym ekranie
        internal static Func<List<(string korzen, bool siec)>> Dyski = ZwykleDyski; internal static Func<string[]> Moje = ZwykleMoje; internal static double GodzinDysk = 6, GodzinSiec = 24, MinutMoje = 10;
        static readonly object _kl = new object(); static bool pracuje, pracujeSiec; static volatile string teraz; static volatile bool stop;
        internal static string Teraz => teraz;   // dysk, który właśnie jest przeglądany; null = nic
        internal static event Action Postep;

        static List<(string, bool)> ZwykleDyski() => DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Ram || d.DriveType == DriveType.Removable || d.DriveType == DriveType.Network).Select(d => (d.Name, d.DriveType == DriveType.Network)).ToList();
        internal static string Pobrane() => Foldery.Rozwin("{374DE290-123F-4565-9164-39C4925E467B}");
        static string[] ZwykleMoje() { string F(Environment.SpecialFolder x) => Environment.GetFolderPath(x); return new[] { F(Environment.SpecialFolder.DesktopDirectory), Pobrane(), F(Environment.SpecialFolder.MyDocuments), F(Environment.SpecialFolder.MyPictures), F(Environment.SpecialFolder.MyMusic), F(Environment.SpecialFolder.MyVideos) }.Where(x => x.Length > 3 && x[1] == ':').Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); }
        static string Nazwa(string korzen) => Path.Combine(Miejsce, new string(korzen.Where(char.IsLetterOrDigit).ToArray()) + ".txt");
        static bool Stary(string f, double godzin) => !File.Exists(f) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalHours > godzin;

        // wołane przy wejściu do Ładowni; nic nie robi, gdy spis jest świeży
        internal static void Odswiez()
        {
            stop = false; lock (_kl) { if (!pracuje) { pracuje = true; Watek(false); } if (!pracujeSiec) { pracujeSiec = true; Watek(true); } }
        }
        internal static void Koniec() => stop = true;
        static void Watek(bool siec) => new Thread(() =>
        {
            bool zrobione = false; SetThreadPriority(GetCurrentThread(), 0x10000);   // także kolejka dysku: wszystko inne ma pierwszeństwo
            try
            {
                Directory.CreateDirectory(Miejsce); if (!siec && Stary(Nazwa(Swieze), MinutMoje / 60)) { Przejrzyj(Swieze, Moje(), 0); zrobione = true; } var l = Dyski(); foreach (var (d, s) in l) if (!stop && s == siec && Stary(Nazwa(d), s ? GodzinSiec : GodzinDysk)) { Przejrzyj(d, new[] { d }, s ? 3 : 0); zrobione = true; }
                if (!siec) { var maja = new HashSet<string>(l.Select(x => Nazwa(x.korzen)).Concat(new[] { Nazwa(Swieze) }), StringComparer.OrdinalIgnoreCase); foreach (var f in Directory.GetFiles(Miejsce, "*.txt")) if (!maja.Contains(f) && Stary(f, 24 * 60)) File.Delete(f); }   // dysk, którego nie ma od dwóch miesięcy
            }
            catch (Exception ex) { Dziennik.Blad(ex, "spis plików"); }
            finally { lock (_kl) { if (siec) pracujeSiec = false; else pracuje = false; } teraz = null; if (zrobione) Postep?.Invoke(); }
        }) { IsBackground = true, Name = "Velivo-spis", Priority = ThreadPriority.Lowest }.Start();

        static readonly HashSet<string> _bez = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "$RECYCLE.BIN", "System Volume Information", "Windows", "Program Files", "Program Files (x86)", "ProgramData", "AppData", "Recovery", "MSOCache", "PerfLogs", "node_modules", "WindowsApps", "Windows.old", "__pycache__", "obj" };
        static readonly HashSet<string> _smieci = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".dll", ".sys", ".tmp", ".cache", ".pdb", ".obj", ".o", ".lib", ".pyc", ".class", ".lock", ".etl", ".mui", ".cat", ".manifest", ".map", ".db-wal", ".db-shm", ".crdownload", ".part" };
        static void Przejrzyj(string nazwa, string[] skad, int przerwa)
        {
            var cel = Nazwa(nazwa); var t = cel + ".nowy"; teraz = nazwa == Swieze ? "" : nazwa.Substring(0, Math.Min(2, nazwa.Length)); Postep?.Invoke(); int ile = 0, ost = Environment.TickCount; bool caly = true, jest = false;
            try
            {
                using (var w = new StreamWriter(new FileStream(t, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, 65536), new UTF8Encoding(false)))
                {
                    var stos = new Stack<string>(skad.Reverse()); while (stos.Count > 0)
                    {
                        if (stop || ile > Najwiecej) { caly = !stop; break; } while (!stop && Czekaj()) Thread.Sleep(1500); if (przerwa > 0) Thread.Sleep(przerwa);
                        var f = stos.Pop(); bool pisane = false; foreach (var (n, a, tag, dl, kiedy) in Zawartosc(f))
                        {
                            jest = true; bool kat = (a & 0x10) != 0; if ((a & 0x6) != 0 || n[0] == '.' || n[0] == '~') continue;
                            if (kat) { if (tag == 0xA0000003 || tag == 0xA000000C || _bez.Contains(n)) continue; stos.Push(Path.Combine(f, n)); }   // 0xA… = odnośnik do innego folderu, żeby nie chodzić w kółko
                            else if (_smieci.Contains(Rozszerzenie(n))) continue;
                            if (!pisane) { pisane = true; w.Write('>'); w.WriteLine(f); } w.Write(kat ? "/" : ""); w.Write(n); w.Write('|'); w.Write(dl); w.Write('|'); w.WriteLine(kiedy / 600000000); ile++;
                        }
                        if (unchecked(Environment.TickCount - ost) > 1500) { ost = Environment.TickCount; w.Flush(); Postep?.Invoke(); }
                    }
                }
                if (caly && jest) { File.Delete(cel); File.Move(t, cel); } else File.Delete(t);   // odłączony dysk albo przerwana praca: zostaje poprzedni spis
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "spis plików"); }
        }
        internal static string Rozszerzenie(string n) { int i = n.LastIndexOf('.'); return i < 0 ? "" : n.Substring(i); }

        // ---------- szukanie ----------
        // najlepsze i najnowsze pierwsze; jeszcze = false przerywa, bo ktoś pisze dalej
        internal static (List<Plik1> l, int wszystkich) Szukaj(CzegoSzukam q, Func<bool> jeszcze, bool literowki = false)
        {
            var w = new List<Plik1>(); int ile = 0; var byly = new HashSet<string>(StringComparer.OrdinalIgnoreCase); if (q.Puste) return (w, 0); var pliki = new List<string>(); try { if (Directory.Exists(Miejsce)) { var d = Directory.GetFiles(Miejsce); pliki = d.Where(x => x.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)).Concat(d.Where(x => x.EndsWith(".nowy", StringComparison.OrdinalIgnoreCase) && !d.Contains(x.Substring(0, x.Length - 5), StringComparer.OrdinalIgnoreCase))).OrderBy(x => Path.GetFileName(x).StartsWith(Swieze, StringComparison.Ordinal) ? 0 : 1).ToList(); } } catch (IOException) { }
            foreach (var p in pliki)
            {
                bool swieze = Path.GetFileName(p).StartsWith(Swieze, StringComparison.Ordinal); if (q.Dysk != null && !swieze && !Path.GetFileName(p).StartsWith(q.Dysk.Substring(0, 1), StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (var r = new StreamReader(new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 17, FileOptions.SequentialScan), Encoding.UTF8))
                    {
                        string f = "", s; int zFolderu = 0, nr = 0; bool tu = true; while ((s = r.ReadLine()) != null)
                        {
                            if ((++nr & 1023) == 0 && !jeszcze()) return (w, ile); if (s.Length == 0) continue; if (s[0] == '>') { f = s.Substring(1); tu = q.Dysk == null || f.StartsWith(q.Dysk, StringComparison.OrdinalIgnoreCase); zFolderu = tu ? q.Pasuje(f.Length > 3 ? f.Substring(3) : "", literowki) : 0; continue; } if (!tu) continue;
                            int b = s.LastIndexOf('|'), a = b < 1 ? -1 : s.LastIndexOf('|', b - 1); if (a < 1) continue; bool kat = s[0] == '/'; var n = kat ? s.Substring(1, a - 1) : s.Substring(0, a); if (!q.Rodzaj(kat, kat ? "" : Rozszerzenie(n))) continue; if (!long.TryParse(s.Substring(b + 1), out long min)) continue;
                            var kiedy = min <= 0 ? DateTime.MinValue : DateTime.FromFileTimeUtc(min * 600000000).ToLocalTime(); if (!q.Czas(kiedy)) continue; int zNazwy = q.Pasuje(n, literowki); if ((zNazwy | zFolderu) != q.Komplet || kat && q.Komplet > 0 && zNazwy == 0) continue;
                            if (!byly.Add(f + "\\" + n)) continue; ile++; long.TryParse(s.Substring(a + 1, b - a - 1), out long dl); w.Add(new Plik1 { Nazwa = n, Folder = f, Dl = dl, Kiedy = kiedy, Katalog = kat, Ocena = Bity(zNazwy) }); if (w.Count > 12000) { Uloz(w); w.RemoveRange(6000, w.Count - 6000); }
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }   // spis właśnie się wymienia
            }
            Uloz(w); return (w, ile);
        }
        static void Uloz(List<Plik1> w) => w.Sort((x, y) => x.Ocena != y.Ocena ? y.Ocena.CompareTo(x.Ocena) : y.Kiedy.CompareTo(x.Kiedy));
        static int Bity(int x) { int n = 0; for (; x != 0; x &= x - 1) n++; return n; }

        // ---------- zawartość folderu prosto z Windows: nazwa, wielkość i data za jednym razem ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Znaleziony { internal uint Atr; internal uint U1, U2, D1, D2, Zl, Zh; internal uint DlH, DlL, Tag, R; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Nazwa; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] internal string Krotka; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileEx(string p, int poziom, out Znaleziony z, int op, IntPtr f, int fl);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool FindNextFile(IntPtr h, out Znaleziony z);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr h, int p);
        internal static IEnumerable<(string n, uint a, uint tag, long dl, long kiedy)> Zawartosc(string f)
        {
            var dl = f.StartsWith(@"\\", StringComparison.Ordinal) ? f : @"\\?\" + f; var h = FindFirstFileEx(Path.Combine(dl, "*"), 1, out var z, 0, IntPtr.Zero, 2); if (h == new IntPtr(-1)) yield break;
            try { do { if (z.Nazwa == "." || z.Nazwa == ".." || string.IsNullOrEmpty(z.Nazwa)) continue; yield return (z.Nazwa, z.Atr, (z.Atr & 0x400) != 0 ? z.Tag : 0, ((long)z.DlH << 32) | z.DlL, ((long)z.Zh << 32) | z.Zl); } while (FindNextFile(h, out z)); } finally { FindClose(h); }
        }
    }
}
