using System;
using Velivo;
using VelivoSaveVault;

namespace VelivoGamingMachine
{
    // 🎮 Velivo Gaming Machine: zapisy gier (Save Vault), RAM-dysk, shadery i kontroler w jednym oknie. Każda część ma swoje zakładki i ustawienia; dane i kopie te same co w osobnych programach.
    static class Program
    {
        const string Pid = "VelivoGamingMachine";
        [STAThread]
        static int Main(string[] a)
        {
            var k = VelivoRamDysk.Program.Polecenie(a); if (k != null) return k.Value;
            Rama.Uruchom(a, "Velivo.GamingMachine", Pid, Zbuduj, "SaveVault", "RamDysk"); return 0;
        }
        // w wersji ze sklepu nie ma RAM-dysku i shaderów: zmieniają AppData i rejestr, na co Microsoft nie dał uprawnienia (2026-12-31)
        static Rama Zbuduj(bool ukryte)
        {
            var r = new Rama(Pid, "Velivo Gaming Machine", "Gaming Machine", "Velivo Labs", "gamingmachine.ico"); Rama.Pozycja(r.Menu, Tr("Otwórz"), r.Pokaz); Rama.Linia(r.Menu);
            r.Czesc = Tr("Zapisy gier"); new Okno().Podlacz(r); if (!StartZWindows.Spakowany) { r.Czesc = Tr("RAM-dysk"); new VelivoRamDysk.Okno().Podlacz(r); } r.Czesc = Tr("Kontroler"); new KontrolerOkno().Podlacz(r); r.Gotowe(ukryte); return r;
        }
    }
}
