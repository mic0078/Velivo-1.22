using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoRamSilnik
{
    // Pamięć dysku: adresy zarezerwowane na cały rozmiar, prawdziwa pamięć brana po 64 KB dopiero przy zapisie i oddawana, gdy Windows skasuje pliki (UNMAP).
    // Skasowane miejsce zawsze czyta się jako zera - nie widać w nim dawnych danych.
    sealed unsafe class Pamiec : IDisposable
    {
        internal const int Strona = 65536, Kawalek = 4096;
        [DllImport("kernel32.dll", SetLastError = true)] static extern byte* VirtualAlloc(byte* a, UIntPtr n, uint typ, uint ochrona);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualFree(byte* a, UIntPtr n, uint typ);
        [DllImport("kernel32.dll")] static extern void RtlZeroMemory(byte* a, UIntPtr n);

        internal readonly long Rozmiar; readonly byte* baza; internal readonly byte* Zera; readonly ushort[] uzyte; readonly object zamek = new object(); int stron;   // uzyte: 16 kawałków po 4 KB w każdej stronie; 0 = strona nie zajmuje pamięci
        internal long Zajete => (long)Volatile.Read(ref stron) * Strona;

        internal Pamiec(long rozmiar)
        {
            Rozmiar = rozmiar / Strona * Strona; uzyte = new ushort[Rozmiar / Strona]; baza = VirtualAlloc(null, (UIntPtr)(ulong)Rozmiar, 0x2000, 1); Zera = VirtualAlloc(null, (UIntPtr)Strona, 0x3000, 2);
            if (baza == null || Zera == null) throw new Win32Exception();
        }
        // miejsce na zapis; false = w komputerze zabrakło pamięci
        internal bool Przygotuj(long od, long ile)
        {
            lock (zamek)
                for (long s = od / Strona; s <= (od + ile - 1) / Strona; s++)
                {
                    if (uzyte[s] == 0) { if (VirtualAlloc(baza + s * Strona, (UIntPtr)Strona, 0x1000, 4) == null) return false; stron++; }
                    uzyte[s] |= Maska(s, od, ile, false);
                }
            return true;
        }
        internal byte* Adres(long od) => baza + od;
        // ciągły odcinek do odczytu od podanego miejsca; puste strony - ze strony zer
        internal byte* Czytaj(long od, int ile, out int dlugosc)
        {
            long s = od / Strona; int w = (int)(od % Strona); dlugosc = Math.Min(ile, Strona - w); if (uzyte[s] == 0) return Zera + w;
            while (dlugosc < ile && uzyte[++s] != 0) dlugosc = Math.Min(ile, dlugosc + Strona); return baza + od;
        }
        // ile bajtów od tego miejsca ma ten sam stan (zajęte albo zwolnione), z dokładnością do 4 KB
        internal long Odcinek(long od, out bool zajety)
        {
            long k = od / Kawalek, n = Rozmiar / Kawalek; bool Z(long i) => (uzyte[i / 16] >> (int)(i % 16) & 1) != 0; zajety = Z(k); long j = k + 1; while (j < n) { if (j % 16 == 0 && uzyte[j / 16] == (zajety ? 0xFFFF : 0)) j += 16; else if (Z(j) == zajety) j++; else break; } return Math.Min(j, n) * Kawalek - od;
        }
        internal void Zwolnij(long od, long ile)
        {
            if (ile <= 0) return;
            lock (zamek)
                for (long s = od / Strona; s <= (od + ile - 1) / Strona; s++)
                {
                    if (uzyte[s] == 0) continue; ushort zostaje = (ushort)(uzyte[s] & ~Maska(s, od, ile, true));
                    if (zostaje == 0) { VirtualFree(baza + s * Strona, (UIntPtr)Strona, 0x4000); uzyte[s] = 0; stron--; continue; }
                    long a = Math.Max(od, s * Strona), b = Math.Min(od + ile, (s + 1) * Strona); RtlZeroMemory(baza + a, (UIntPtr)(ulong)(b - a)); uzyte[s] = zostaje;
                }
        }
        // kawałki strony objęte zakresem: przy zapisie każdy ruszony, przy zwalnianiu tylko całe
        static ushort Maska(long s, long od, long ile, bool cale)
        {
            long a = Math.Max(od - s * Strona, 0), b = Math.Min(od + ile - s * Strona, Strona); int p = (int)(cale ? (a + Kawalek - 1) / Kawalek : a / Kawalek), k = (int)(cale ? b / Kawalek : (b + Kawalek - 1) / Kawalek);
            return k <= p ? (ushort)0 : (ushort)(((1 << k) - 1) & ~((1 << p) - 1));
        }
        public void Dispose() { VirtualFree(baza, UIntPtr.Zero, 0x8000); VirtualFree(Zera, UIntPtr.Zero, 0x8000); }
    }
}
