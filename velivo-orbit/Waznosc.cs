using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VelivoOrbit
{
    // ⬆ Orbit ma pierwszeństwo przed zwykłymi programami (właściciel 2026-12-25: „niech będzie ważniejszy”), żeby reagował od razu także na zajętym komputerze.
    // Przy grze i filmie na całym ekranie wraca do zwykłego. Priorytetu, który zmienił ktoś inny (użytkownik, Velivo Procesor), nie rusza
    static class Waznosc
    {
        [StructLayout(LayoutKind.Sequential)] struct Oszczedzanie { public uint Wersja, Co, Stan; }
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int co, ref Oszczedzanie o, int ile);
        static readonly Process ja = Process.GetCurrentProcess(); static ProcessPriorityClass nasza = ProcessPriorityClass.Normal; static bool bylo; internal static bool Wazny => nasza == ProcessPriorityClass.AboveNormal;
        internal static void Ustaw(bool wazny)
        {
            try
            {
                // Windows 11 potrafi zwolnić program, który uzna za „w tle” - Orbita nie wolno, bo to on jest pulpitem
                if (!bylo) { bylo = true; var o = new Oszczedzanie { Wersja = 1, Co = 1, Stan = 0 }; try { SetProcessInformation(ja.Handle, 4, ref o, Marshal.SizeOf(typeof(Oszczedzanie))); } catch (EntryPointNotFoundException) { } }
                var ma = wazny ? ProcessPriorityClass.AboveNormal : ProcessPriorityClass.Normal; if (ma == nasza) return; ja.Refresh(); if (ja.PriorityClass != nasza) return; ja.PriorityClass = ma; nasza = ma;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { Dziennik.Blad(ex, "priorytet"); nasza = wazny ? ProcessPriorityClass.AboveNormal : ProcessPriorityClass.Normal; }
        }
    }
}
