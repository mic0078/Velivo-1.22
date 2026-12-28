using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace VelivoOrbit
{
    // 🔢 stały numer pliku na dysku NTFS: nie zmienia się przy zmianie nazwy ani przy przenoszeniu w obrębie dysku, także razem z całym folderem. Skrót Windows pamięta tylko ścieżkę i gubi program; Orbit pyta dysk po numerze i od razu dostaje nową ścieżkę, bez szukania (właściciel 2026-12-28: „może da się to właśnie jakoś ominąć”).
    // Numer usuniętego pliku nie wraca do innego: jego część to licznik użyć miejsca. Na innych dyskach (FAT, sieć) numery nie są stałe, więc ich nie ma
    static class NumerPliku
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Dane { internal uint At; internal long T1, T2, T3; internal uint Dysk, RozmiarG, RozmiarD, Ile, NrG, NrD; }
        [StructLayout(LayoutKind.Sequential)] struct Opis { internal int Dl, Typ; internal long Nr, Reszta; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string n, uint dostep, uint wspolnie, IntPtr s, uint jak, uint fl, IntPtr w); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] static extern bool GetFileInformationByHandle(IntPtr h, out Dane d);
        [DllImport("kernel32.dll")] static extern IntPtr OpenFileById(IntPtr dysk, ref Opis o, uint dostep, uint wspolnie, IntPtr s, uint fl); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetFinalPathNameByHandle(IntPtr h, StringBuilder s, uint n, uint fl);
        const uint Wspolnie = 7, Kopia = 0x02000000; static readonly IntPtr Zly = new IntPtr(-1);
        static readonly Dictionary<string, bool> _ntfs = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        internal static Func<string, bool> Staly = k => { var d = new DriveInfo(k); return d.DriveType != DriveType.Network && d.IsReady && d.DriveFormat == "NTFS"; };   // w próbach podstawiane
        static bool Ntfs(string k) { lock (_ntfs) { if (_ntfs.TryGetValue(k, out var b)) return b; try { b = Staly(k); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { return false; } return _ntfs[k] = b; } }

        // „C:\|123” albo "", gdy numeru nie ma
        internal static string Daj(string p)
        {
            if (p == null || p.Length < 4 || p[1] != ':' || p[2] != '\\' || !Ntfs(p.Substring(0, 3))) return ""; var h = CreateFile(p, 0, Wspolnie, IntPtr.Zero, 3, Kopia, IntPtr.Zero); if (h == Zly) return "";
            try { return GetFileInformationByHandle(h, out var d) ? p.Substring(0, 3) + "|" + (((long)d.NrG << 32) | d.NrD) : ""; } finally { CloseHandle(h); }
        }
        // null = nie ma już takiego pliku albo leży w koszu
        internal static string Gdzie(string nr)
        {
            int i = nr?.IndexOf('|') ?? -1; if (i != 3 || !long.TryParse(nr.Substring(4), out var n)) return null; var k = nr.Substring(0, 3); if (!Ntfs(k)) return null; var dysk = CreateFile(k, 0, Wspolnie, IntPtr.Zero, 3, Kopia, IntPtr.Zero); if (dysk == Zly) return null;
            try
            {
                var o = new Opis { Dl = Marshal.SizeOf(typeof(Opis)), Nr = n }; var h = OpenFileById(dysk, ref o, 0, Wspolnie, IntPtr.Zero, Kopia); if (h == Zly) return null; try { var s = new StringBuilder(2048); uint ile = GetFinalPathNameByHandle(h, s, (uint)s.Capacity, 0); if (ile == 0 || ile >= s.Capacity) return null; var p = s.ToString(); if (p.StartsWith(@"\\?\", StringComparison.Ordinal)) p = p.Substring(4); return p.Length > 3 && p[1] == ':' && p.IndexOf(@"\$Recycle.Bin\", StringComparison.OrdinalIgnoreCase) < 0 ? p : null; } finally { CloseHandle(h); }
            }
            finally { CloseHandle(dysk); }
        }
    }
}
