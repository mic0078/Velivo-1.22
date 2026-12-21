using System;
using System.IO;
using System.Runtime.InteropServices;

namespace VelivoProcesor
{
    // 🌡 temperatura procesora wprost z procesora przez PawnIO (ten sam podpisany sterownik co moc AMD i LibreHardwareMonitor) - bez zewnętrznych programów:
    // Intel (moduł IntelMSR): MSR_TEMPERATURE_TARGET (0x1A2) - TjMax, IA32_PACKAGE_THERM_STATUS (0x1B1) - ile stopni do TjMax; temperatura = TjMax − odczyt.
    // AMD Zen (moduł AMDFamily17, gdy silnik mocy AMD nie działa - np. Ryzen stacjonarny): rejestr SMN 0x59800 (Tctl) jak w LibreHardwareMonitor.
    // Wymaga uprawnień administratora.
    sealed class PawnTemp
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string n, uint acc, uint share, IntPtr sec, uint disp, uint fl, IntPtr tmpl);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr dev, uint code, byte[] inB, uint inSz, byte[] outB, uint outSz, out uint ret, IntPtr ovl);
        const uint IoLoad = 0xA1B22084, IoExec = 0xA1B22104;
        readonly string dir; readonly bool amd; IntPtr dev = IntPtr.Zero; int tjMax; DateTime probaAt = DateTime.MinValue; bool instalowany;
        public string Powod = "";
        public PawnTemp(string pawnDir, bool amdProc) { dir = pawnDir; amd = amdProc; }
        public static string Modul(bool amdProc) => amdProc ? "AMDFamily17.bin" : "IntelMSR.bin";

        static readonly System.Threading.Mutex pci = new System.Threading.Mutex(false, @"Global\Access_PCI");   // SMN (AMD) - wspólny z innymi programami PawnIO
        ulong? Czytaj(string fn, uint idx)
        {
            var inB = new byte[40]; var nb = System.Text.Encoding.ASCII.GetBytes(fn); Array.Copy(nb, inB, nb.Length);
            BitConverter.GetBytes((ulong)idx).CopyTo(inB, 32); var outB = new byte[8];
            bool mam = false;
            if (amd) try { mam = pci.WaitOne(2000); } catch (System.Threading.AbandonedMutexException) { mam = true; }
            try { return DeviceIoControl(dev, IoExec, inB, (uint)inB.Length, outB, 8, out _, IntPtr.Zero) ? BitConverter.ToUInt64(outB, 0) : (ulong?)null; }
            finally { if (mam) pci.ReleaseMutex(); }
        }
        bool Otworz()
        {
            if ((DateTime.UtcNow - probaAt).TotalSeconds < 60) return false; probaAt = DateTime.UtcNow;   // nieudana próba - następna za minutę
            if (!Silnik.Admin()) { Powod = Tr("temperatura z procesora wymaga uprawnień administratora"); return false; }
            dev = CreateFile(@"\\?\GLOBALROOT\Device\PawnIO", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (dev == new IntPtr(-1))
            {
                int e = Marshal.GetLastWin32Error(); dev = IntPtr.Zero;
                if ((e == 2 || e == 3) && !instalowany) { instalowany = true; Powod = AmdSilnik.Instaluj(dir); if (Powod.Length == 0) { probaAt = DateTime.MinValue; return Otworz(); } }
                else Powod = Tr("PawnIO: błąd ") + e;
                return false;
            }
            try
            {
                var blob = File.ReadAllBytes(Path.Combine(dir, Modul(amd)));
                if (!DeviceIoControl(dev, IoLoad, blob, (uint)blob.Length, null, 0, out _, IntPtr.Zero)) { Powod = Tr("PawnIO: moduł ") + Modul(amd) + Tr(" nie wczytał się – procesor nieobsługiwany (błąd ") + Marshal.GetLastWin32Error() + ")"; Zamknij(); return false; }
                if (!amd) { var t = Czytaj("ioctl_read_msr", 0x1A2); tjMax = t.HasValue ? (int)((t.Value >> 16) & 0xFF) : 0; if (tjMax < 60 || tjMax > 125) tjMax = 100; }   // brak odczytu - typowe TjMax Intela
                Powod = ""; return true;
            }
            catch (Exception ex) { Powod = "PawnIO: " + ex.Message; Zamknij(); return false; }
        }
        void Zamknij() { if (dev != IntPtr.Zero) CloseHandle(dev); dev = IntPtr.Zero; }

        // 🔥 Intel: co hamuje procesor (MSR_CORE_PERF_LIMIT_REASONS 0x64F – jak ThrottleStop); null = procesor / moduł nie podaje (wtedy nic nie pokazujemy)
        public string Hamuje;
        static readonly (int Bit, string Opis)[] Powody = { (1, "temperatura"), (0, Tr("PROCHOT – płyta zgłasza przegrzanie")), (5, Tr("średnia temperatura")), (6, Tr("zasilanie na płycie (VR) – temperatura")), (7, Tr("zasilanie na płycie (VR) – prąd")),
            (8, Tr("prąd procesora (EDP)")), (10, Tr("limit mocy długotrwałej (PL1)")), (11, Tr("limit mocy chwilowej (PL2)")), (12, Tr("najwyższe turbo dla tylu rdzeni")) };
        void CzytajHamulce()
        {
            if (amd) return;
            var v = Czytaj("ioctl_read_msr", 0x64F); if (!v.HasValue) { Hamuje = null; return; }
            var l = new System.Collections.Generic.List<string>(); foreach (var (b, o) in Powody) if ((v.Value >> b & 1) != 0) l.Add(o);
            Hamuje = l.Count == 0 ? Tr("procesor ma zapas") : Tr("hamuje: ") + string.Join(", ", l);
        }

        // -1 = brak odczytu
        public double Temp()
        {
            if (dev == IntPtr.Zero && !Otworz()) return -1;
            CzytajHamulce();
            var v = Czytaj(amd ? "ioctl_read_smn" : "ioctl_read_msr", amd ? 0x59800u : 0x1B1u); if (!v.HasValue) { Zamknij(); return -1; }
            double t;
            if (amd) { t = ((v.Value >> 21) & 0x7FF) * 0.125; if ((v.Value & 0x80000) != 0) t -= 49; }   // Tctl; zakres z przesunięciem −49 °C
            else { if ((v.Value & 0x80000000UL) == 0) return -1; t = tjMax - (int)((v.Value >> 16) & 0x7F); }   // bit 31 = odczyt ważny
            return t > 0 && t < 125 ? t : -1;
        }
    }
}
