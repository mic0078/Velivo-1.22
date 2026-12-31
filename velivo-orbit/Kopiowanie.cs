using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    enum GdyJest { Zastap, Pomin, Oba }

    // 📦 kopiowanie i przenoszenie plików (właściciel 2026-12-25: „przede wszystkim szybkie i działające”). Nowy folder z wieloma małymi plikami kopiuje Robocopy z Windows, kilka naraz; pojedyncze i duże pliki - CopyFileEx, z postępem co do bajtu.
    // Bezpieczeństwo ważniejsze od szybkości: po Robocopy każdy plik jest sprawdzany i w razie potrzeby kopiowany ponownie; zastępowany plik znika dopiero, gdy nowy jest cały; przy przenoszeniu oryginały kasowane są na samym końcu i tylko te, których kopia ma tę samą wielkość; przerwanie niczego nie kasuje
    sealed class Kopiowanie
    {
        internal readonly string[] Skad; internal readonly string Dokad; internal readonly bool Przenies; readonly GdyJest gdy;
        internal long Razem, Zrobione; internal volatile int Plikow, Gotowych, Pominietych; internal volatile string Teraz = "", TerazDo; internal volatile bool Stop, Liczy = true, Koniec, Konczy;
        internal readonly List<string> Nieudane = new List<string>(); internal string Blad; internal readonly Stopwatch Czas = new Stopwatch(); internal readonly HashSet<string> Powstalo = new HashSet<string>(StringComparer.OrdinalIgnoreCase); internal readonly List<(string z, string d)> Przeniesione = new List<(string, string)>();   // Powstalo: gotowe w celu; Przeniesione: skąd dokąd, bo układ Orbita idzie za plikiem
        internal Kopiowanie(IEnumerable<string> skad, string dokad, bool przenies, GdyJest gdy) { Skad = skad.Select(Czysta).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); Dokad = Czysta(dokad); Przenies = przenies; this.gdy = gdy; }

        sealed class Plik { internal string Z, Do; internal long Dl; internal DateTime Kiedy; internal bool Jest; }
        sealed class Folder { internal string Z, Do; internal DateTime Kiedy; }
        sealed class Galaz { internal string Z, Do; internal bool Nowy; internal List<Plik> Pliki = new List<Plik>(); internal List<Folder> Foldery = new List<Folder>(); internal bool Ominiete, Robo; }

        // „D:\” zostaje z ukośnikiem, reszta bez
        internal static string Czysta(string s) { s = s.Replace('/', '\\'); return s.Length > 3 ? s.TrimEnd('\\') : s.Length == 2 ? s + "\\" : s; }
        // długie ścieżki
        static string L(string s) => s.StartsWith(@"\\?\", StringComparison.Ordinal) ? s : s.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + s.Substring(2) : s.Length > 2 && s[1] == ':' ? @"\\?\" + s : s;
        internal static bool Jest(string p) => GetFileAttributes(L(p)) != uint.MaxValue;
        static bool JestFolder(string p) { var a = GetFileAttributes(L(p)); return a != uint.MaxValue && (a & 0x10) != 0; }
        static string Nazwa(string p) => p.Substring(p.LastIndexOf('\\') + 1);
        static string W(string f, string n) => f.EndsWith("\\", StringComparison.Ordinal) ? f + n : f + "\\" + n;
        static string Rodzic(string p) { int i = p.LastIndexOf('\\'); return i < 0 ? "" : Czysta(p.Substring(0, i)); }

        // co z tego już leży w celu pod tą samą nazwą (pytanie przed kopiowaniem); kopia obok samego siebie nie pyta, dostaje nową nazwę
        internal static List<string> Zajete(IEnumerable<string> skad, string dokad) { var d = Czysta(dokad); return skad.Select(Czysta).Where(s => !Rodzic(s).Equals(d, StringComparison.OrdinalIgnoreCase) && Jest(W(d, Nazwa(s)))).Select(Nazwa).ToList(); }
        // null = wolno; inaczej powód słowami
        internal static string Wolno(IEnumerable<string> skad, string dokad, bool przenies)
        {
            var d = Czysta(dokad); if (!JestFolder(d)) return Tr("Tego folderu już nie ma"); var pr = Paczka.Prywatne(przenies ? skad.Concat(new[] { d }).ToArray() : new[] { d }); if (pr != null) return pr; foreach (var s0 in skad)
            {
                var s = Czysta(s0); if (s.Length <= 3) return Tr("Całego dysku nie da się tak skopiować. Zaznacz to, co na nim leży"); if (!Jest(s)) return Tr("Tego już nie ma: ") + Nazwa(s);
                if ((d + "\\").StartsWith(s + "\\", StringComparison.OrdinalIgnoreCase) && JestFolder(s)) return Tr("Folderu nie da się włożyć do niego samego: ") + Nazwa(s); if (przenies && Rodzic(s).Equals(d, StringComparison.OrdinalIgnoreCase)) return Tr("To już tu leży: ") + Nazwa(s);
            }
            return null;
        }
        internal static string WolnaNazwa(string folder, string nazwa)
        {
            var p = W(folder, nazwa); if (!Jest(p)) return p; int k = JestFolder(p) ? -1 : nazwa.LastIndexOf('.'); string a = k > 0 ? nazwa.Substring(0, k) : nazwa, b = k > 0 ? nazwa.Substring(k) : ""; for (int i = 2; ; i++) { p = W(folder, a + " (" + i + ")" + b); if (!Jest(p)) return p; }
        }

        internal void Wykonaj()
        {
            uint bylo = SetThreadExecutionState(0x80000001); try   // komputer nie zasypia w połowie
            {
                var g = new List<Galaz>(); foreach (var s in Skad) { if (Stop) return; var x = Przejrzyj(s); if (x != null) g.Add(x); }
                Razem = g.Sum(x => x.Pliki.Sum(p => p.Dl)); Plikow = g.Sum(x => x.Pliki.Count); Liczy = false; Czas.Start(); if (Stop) return;
                if (g.Count > 0 && GetDiskFreeSpaceEx(L(Dokad), out var wolne, out _, out _) && (ulong)Razem > wolne && !g.All(x => Przenies && TenSamDysk(x.Z, Dokad))) { Blad = Tr("Za mało miejsca. Brakuje: ") + KoszWindows.Rozmiar((long)((ulong)Razem - wolne)); return; }
                foreach (var x in g) { if (Stop) break; Zrob(x); }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "kopiowanie"); Blad = ex.Message; }
            finally { SetThreadExecutionState(bylo | 0x80000000); Czas.Stop(); Teraz = ""; Koniec = true; }
        }

        Galaz Przejrzyj(string s)
        {
            var a = GetFileAttributes(L(s)); if (a == uint.MaxValue) { Nie(s, Tr("Tego już nie ma")); return null; } string cel = W(Dokad, Nazwa(s)); bool tuSamo = Rodzic(s).Equals(Dokad, StringComparison.OrdinalIgnoreCase); if (tuSamo || gdy == GdyJest.Oba) cel = WolnaNazwa(Dokad, Nazwa(s));
            var g = new Galaz { Z = s, Do = cel, Nowy = !Jest(cel) }; if ((a & 0x10) == 0) { var i = new FileInfo(L(s)); g.Pliki.Add(new Plik { Z = s, Do = cel, Dl = i.Length, Kiedy = i.LastWriteTimeUtc, Jest = !g.Nowy }); return g; }
            Wglab(g, s, cel); return g;
        }
        void Wglab(Galaz g, string z, string d)
        {
            if (Stop) return; g.Foldery.Add(new Folder { Z = z, Do = d, Kiedy = Directory.GetLastWriteTimeUtc(L(z)) }); bool jestCel = !g.Nowy && Jest(d); IntPtr h = FindFirstFileEx(L(z) + (z.EndsWith("\\", StringComparison.Ordinal) ? "*" : "\\*"), 1, out var f, 0, IntPtr.Zero, 2); if (h == new IntPtr(-1)) { int e = Marshal.GetLastWin32Error(); if (e != 2) { Nie(z, Slowami(e)); g.Ominiete = true; } return; }
            var pod = new List<string>(); try
            {
                do
                {
                    if (f.Nazwa == "." || f.Nazwa == "..") continue; string p = W(z, f.Nazwa); bool lacze = (f.Atrybuty & 0x400) != 0 && (f.Rez0 == 0xA0000003 || f.Rez0 == 0xA000000C);   // łącza do innych miejsc zostają - kopiowanie w głąb mogłoby się nie skończyć
                    if (lacze) { g.Ominiete = true; Pominietych++; continue; } if ((f.Atrybuty & 0x10) != 0) { pod.Add(p); continue; }
                    var c = W(d, f.Nazwa); g.Pliki.Add(new Plik { Z = p, Do = c, Dl = (long)f.DlG << 32 | f.DlD, Kiedy = DateTime.FromFileTimeUtc((long)f.ZapisG << 32 | f.ZapisD), Jest = jestCel && Jest(c) });
                } while (!Stop && FindNextFile(h, out f));
            }
            finally { FindClose(h); }
            foreach (var p in pod) Wglab(g, p, W(d, Nazwa(p)));
        }

        static bool TenSamDysk(string a, string b) => Dysk(a).Equals(Dysk(b), StringComparison.OrdinalIgnoreCase);
        static string Dysk(string p) { var s = new System.Text.StringBuilder(520); return GetVolumePathName(L(p), s, 520) ? s.ToString() : p.Substring(0, Math.Min(3, p.Length)); }

        void Zrob(Galaz g)
        {
            // na tym samym dysku przeniesienie to tylko zmiana miejsca wpisu - chwila, bez względu na wielkość
            if (Przenies && g.Nowy && TenSamDysk(g.Z, Dokad)) { Teraz = Nazwa(g.Z); TerazDo = g.Do; if (MoveFileEx(L(g.Z), L(g.Do), 0)) { Interlocked.Add(ref Zrobione, g.Pliki.Sum(p => p.Dl)); Gotowych += g.Pliki.Count; Gotowe(g); return; } int e = Marshal.GetLastWin32Error(); if (e != 17) { Nie(g.Z, Slowami(e)); return; } }
            TerazDo = g.Do; bool folder = g.Foldery.Count > 0; var dobre = new List<Plik>(); var bylo = g.Nowy;
            if (folder && g.Nowy && g.Pliki.Count >= DuzoPlikow && g.Pliki.Sum(p => p.Dl) / g.Pliki.Count < 32 << 20 && Robocopy != null) Szybko(g);
            foreach (var f in g.Foldery) { if (Stop) break; if (!JestFolder(f.Do) && !CreateDirectory(L(f.Do), IntPtr.Zero)) { int e = Marshal.GetLastWin32Error(); if (e != 183 || !JestFolder(f.Do)) Nie(f.Z, Slowami(e == 183 ? 80 : e)); } }
            foreach (var p in g.Pliki)
            {
                if (Stop) break; if (p.Jest && gdy == GdyJest.Pomin) { Pominietych++; Gotowych++; Interlocked.Add(ref Zrobione, p.Dl); g.Ominiete = true; continue; }
                if (g.Robo && Gotowy(p)) { Interlocked.Add(ref Zrobione, p.Dl); Gotowych++; dobre.Add(p); continue; } if (Jeden(p)) { dobre.Add(p); Gotowych++; } else g.Ominiete = true;
            }
            if (!Stop && (!Przenies || !g.Nowy) && Jest(g.Do)) lock (Powstalo) Powstalo.Add(g.Do);
            if (!Stop) for (int i = g.Foldery.Count - 1; i >= 0; i--) try { if (bylo) Directory.SetLastWriteTimeUtc(L(g.Foldery[i].Do), g.Foldery[i].Kiedy); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            if (!Przenies || Stop) return; Konczy = true;
            foreach (var p in dobre) { if (przestawione.Contains(p.Z)) continue; var i = new FileInfo(L(p.Do)); if (!i.Exists || i.Length != p.Dl) { Nie(p.Z, Tr("Kopia się nie zgadza, oryginał zostaje")); continue; } if (!Usun(p.Z)) Nie(p.Z, Tr("Skopiowane, ale oryginału nie dało się usunąć")); }
            for (int i = g.Foldery.Count - 1; i >= 0; i--) { var z = L(g.Foldery[i].Z); if (RemoveDirectory(z) || Marshal.GetLastWin32Error() != 5) continue; var a = GetFileAttributes(z); SetFileAttributes(z, 0x80); if (!RemoveDirectory(z)) SetFileAttributes(z, a); }   // pusty znika, niepusty zostaje sam z siebie
            Konczy = false; if (g.Nowy && !Jest(g.Z)) Gotowe(g);
        }
        void Gotowe(Galaz g) { lock (Powstalo) Powstalo.Add(g.Do); if (Przenies) Przeniesione.Add((g.Z, g.Do)); }
        internal static long Wolne(string p) => GetDiskFreeSpaceEx(L(p), out var w, out _, out _) ? (long)w : -1;
        static bool Usun(string p) { if (DeleteFile(L(p))) return true; if (Marshal.GetLastWin32Error() != 5) return false; SetFileAttributes(L(p), 0x80); return DeleteFile(L(p)); }

        bool Jeden(Plik p)
        {
            Teraz = Nazwa(p.Z); long od = Interlocked.Read(ref Zrobione); bool stop = false; if (p.Jest && JestFolder(p.Do)) { Nie(p.Z, Slowami(80)); return false; }
            // na tym samym dysku przy przenoszeniu do istniejącego folderu wystarczy przestawić plik
            if (Przenies && TenSamDysk(p.Z, Dokad)) { if (p.Jest) SetFileAttributes(L(p.Do), 0x80); if (MoveFileEx(L(p.Z), L(p.Do), p.Jest ? 1u : 0u)) { Interlocked.Add(ref Zrobione, p.Dl); przestawione.Add(p.Z); return true; } }
            string cel = p.Jest ? p.Do + ".~velivo" : p.Do; Postep po = (razem, juz, a1, a2, s, pow, h1, h2, d) => { Interlocked.Exchange(ref Zrobione, od + juz); return Stop ? 1u : 0u; };
            bool ok = CopyFileEx(L(p.Z), L(cel), po, IntPtr.Zero, ref stop, p.Dl >= 1L << 29 ? 0x1000u : 0u); int e = ok ? 0 : Marshal.GetLastWin32Error(); if (!ok && e == 87 && p.Dl >= 1L << 29) { ok = CopyFileEx(L(p.Z), L(cel), po, IntPtr.Zero, ref stop, 0); e = ok ? 0 : Marshal.GetLastWin32Error(); }   // nie każdy dysk sieciowy umie kopiować z pominięciem pamięci podręcznej
            GC.KeepAlive(po); if (ok && p.Jest) { SetFileAttributes(L(p.Do), 0x80); ok = MoveFileEx(L(cel), L(p.Do), 1 | 8); if (!ok) e = Marshal.GetLastWin32Error(); }
            if (ok) { Interlocked.Exchange(ref Zrobione, od + p.Dl); return true; } Interlocked.Exchange(ref Zrobione, od); if (p.Jest) DeleteFile(L(cel)); if (!Stop) Nie(p.Z, Slowami(e)); return false;
        }
        readonly HashSet<string> przestawione = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // ---------- Robocopy: osiem plików naraz, dlatego wiele małych idzie kilka razy szybciej ----------
        const int DuzoPlikow = 64;
        static readonly string Robocopy = ZnajdzRobocopy();
        static string ZnajdzRobocopy() { var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "robocopy.exe"); return File.Exists(p) ? p : null; }
        void Szybko(Galaz g)
        {
            long od = Interlocked.Read(ref Zrobione); int bylo = Gotowych; Teraz = Nazwa(g.Z); try
            {
                using (var p = new Process { StartInfo = new ProcessStartInfo(Robocopy, "\"" + g.Z + "\" \"" + g.Do + "\" /E /MT:8 /COPY:DAT /DCOPY:DAT /R:0 /W:0 /XJ /BYTES /NP /NDL /NC /NJH /NJS") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, WorkingDirectory = Environment.SystemDirectory } })
                {
                    p.OutputDataReceived += (s, e) => { var l = e.Data?.Trim(); if (string.IsNullOrEmpty(l)) return; int k = l.IndexOf('\t'); if (k < 1 || !long.TryParse(l.Substring(0, k).Trim(), out var dl)) return; if (Interlocked.Add(ref Zrobione, dl) > od + g.Pliki.Sum(x => x.Dl)) Interlocked.Add(ref Zrobione, -dl); else Gotowych++; Teraz = Nazwa(l.Substring(k).Trim()); };
                    g.Robo = true; p.Start(); p.BeginOutputReadLine(); while (!p.WaitForExit(100)) if (Stop) { try { p.Kill(); } catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { } p.WaitForExit(3000); break; }
                    if (!Stop) p.WaitForExit();   // dopiero to czeka na ostatnie wiersze
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { Dziennik.Blad(ex, "robocopy"); }
            if (Stop) { foreach (var x in g.Pliki) if (Jest(x.Do) && !Gotowy(x)) DeleteFile(L(x.Do)); return; }   // niedokończone znikają, całe zostają
            Interlocked.Exchange(ref Zrobione, od); Gotowych = bylo;   // liczymy od nowa, już po sprawdzeniu każdego pliku
        }
        static bool Gotowy(Plik p) { var i = new FileInfo(L(p.Do)); return i.Exists && i.Length == p.Dl && Math.Abs((i.LastWriteTimeUtc - p.Kiedy).TotalSeconds) <= 2; }

        // ---------- co poszło nie tak, słowami ----------
        void Nie(string p, string czemu) { lock (Nieudane) Nieudane.Add(Nazwa(p) + " – " + czemu); }
        internal static string Slowami(int e)
        {
            switch (e)
            {
                case 2: case 3: return Tr("Tego już nie ma"); case 5: return Tr("Windows nie pozwala"); case 19: return Tr("Ten dysk jest tylko do odczytu"); case 21: case 1167: return Tr("Dysk został odłączony");
                case 32: case 33: return Tr("Używa tego inny program"); case 39: case 112: return Tr("Na dysku zabrakło miejsca"); case 53: case 59: case 64: case 67: return Tr("Nie ma połączenia z tamtym komputerem"); case 80: case 183: return Tr("Taka nazwa już tu jest");
                case 123: return Tr("Tej nazwy nie da się użyć"); case 206: return Tr("Nazwa jest za długa"); case 223: return Tr("Plik jest za duży na ten dysk"); case 23: case 1117: return Tr("Dysk zgłasza błąd odczytu");
                default: return new System.ComponentModel.Win32Exception(e).Message;
            }
        }
        // zmiana nazwy na dysku; null = udało się
        internal static string ZmienNazwe(string p, string nowa)
        {
            p = Czysta(p); var pr = Paczka.Prywatne(p); if (pr != null) return pr; nowa = nowa.Trim().TrimEnd('.', ' '); if (nowa.Length == 0) return Tr("Wpisz nazwę"); if (nowa.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return Tr("Tych znaków nie może być w nazwie: ") + "\\ / : * ? \" < > |";
            var c = W(Rodzic(p), nowa); if (c == p) return null; if (!c.Equals(p, StringComparison.OrdinalIgnoreCase) && Jest(c)) return Slowami(183); return MoveFileEx(L(p), L(c), 0) ? null : Slowami(Marshal.GetLastWin32Error());
        }

        delegate uint Postep(long razem, long juz, long a, long b, uint strumien, uint powod, IntPtr h1, IntPtr h2, IntPtr dane);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Znalezione { internal uint Atrybuty, TwD, TwG, DoD, DoG, ZapisD, ZapisG, DlG, DlD, Rez0, Rez1; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Nazwa; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] internal string Krotka; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CopyFileEx(string z, string d, Postep p, IntPtr dane, ref bool stop, uint flagi);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string z, string d, uint flagi);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteFile(string p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateDirectory(string p, IntPtr z);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool RemoveDirectory(string p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFileAttributes(string p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetFileAttributes(string p, uint a);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetVolumePathName(string p, System.Text.StringBuilder s, int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceEx(string p, out ulong wolne, out ulong razem, out ulong w);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileEx(string p, int poziom, out Znalezione z, int rodzaj, IntPtr f, int flagi);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextFile(IntPtr h, out Znalezione z);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint s);
    }
}
