using System;
using System.Threading;
using System.Windows.Threading;

namespace VelivoOrbit
{
    // 🚀 na czas otwierania programu Orbit schodzi mu z drogi (właściciel 2026-12-27: „niech programy się ładują jak najszybciej to możliwe”): oddaje pierwszeństwo procesora, a planety, tło, kokpit i filmy w kulach stoją.
    // Trwa do okna programu i chwilę po nim, bo program wtedy jeszcze się wczytuje; gdy okna nie ma, najwyżej 10 s
    sealed partial class Okno
    {
        const int LadujeNaj = 10000, LadujeNajmniej = 2500, LadujePoOknie = 1500; static int ladujeDo; int ladujeOd; DispatcherTimer ladujeZ;
        internal static bool Laduje { get { int d = Volatile.Read(ref ladujeDo); return d != 0 && unchecked(Environment.TickCount - d) < 0; } }
        void UstapProgramowi()
        {
            ladujeOd = Environment.TickCount; Volatile.Write(ref ladujeDo, unchecked(ladujeOd + LadujeNaj) | 1); UstawWaznosc();
            if (ladujeZ == null) { ladujeZ = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; ladujeZ.Tick += Dziennik.Pewnie(() => { if (Laduje) return; ladujeZ.Stop(); UstawWaznosc(); }); } ladujeZ.Start();
        }
        // okno już jest
        void ProgramJest() { if (!Laduje) return; int teraz = Environment.TickCount; Volatile.Write(ref ladujeDo, unchecked(teraz + Math.Max(LadujePoOknie, LadujeNajmniej - (teraz - ladujeOd))) | 1); }
        // nic się nie otworzy
        void NieLaduje() => Volatile.Write(ref ladujeDo, 0);
        void UstawWaznosc() => Waznosc.Ustaw(!Laduje && !Przestrzen.CudzyPelnyEkran() && !ZProcesorem.Gra);
    }
}
