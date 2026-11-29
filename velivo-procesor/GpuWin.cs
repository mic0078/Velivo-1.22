using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace VelivoProcesor
{
    // 🎮 karta graficzna każdego producenta przez Windows (D3DKMT - to, z czego korzysta Menedżer zadań): nazwa i temperatura (WDDM 2.4+, gdy sterownik ją podaje).
    // Użycie i pamięć - liczniki „GPU Engine” / „GPU Adapter Memory” w Silnik.Zmierz. Sterowanie mocą karty - tylko NVIDIA (Nvidia.cs);
    // AMD z grafiką w procesorze - moc całego układu ustawia silnik AMD (PawnIO), grafika i rdzenie dzielą ją same.
    static class GpuWin
    {
        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref Enum2 e);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref Query q);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint h);
        [StructLayout(LayoutKind.Sequential)] struct Enum2 { public uint Num; public IntPtr Adapters; }
        [StructLayout(LayoutKind.Sequential)] struct Query { public uint Adapter; public int Typ; public IntPtr Dane; public uint Rozmiar; }
        [StructLayout(LayoutKind.Sequential)] struct Perf { public uint Indeks; public ulong MemF, MemMax, MemMaxOC, MemBw, PcieBw; public uint Wentylator, Moc, Temp; public byte Stan; }
        const int AdapterInfoSize = 20, PerfDataTyp = 62;

        static string nazwa; static bool? apu;
        public static string Nazwa { get { if (nazwa == null) Wykryj(); return nazwa; } }
        public static bool Apu { get { if (apu == null) Wykryj(); return apu == true; } }
        static void Wykryj()
        {
            nazwa = ""; apu = false;
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                {
                    var l = s.Get().Cast<System.Management.ManagementObject>().Select(o => o["Name"] as string ?? "").Where(n => n.Length > 0 && n.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                    nazwa = l.FirstOrDefault(n => n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf(" RX ", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0) ?? l.FirstOrDefault() ?? "";
                    apu = l.Count > 0 && l.All(n => n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf(" RX ", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) < 0);   // same grafiki wbudowane
                }
            }
            catch (Exception) { }
        }

        // najwyższa temperatura spośród kart, które ją podają; -1 = żadna nie podaje
        public static double Temp()
        {
            double best = -1;
            try
            {
                var e = new Enum2(); if (D3DKMTEnumAdapters2(ref e) != 0 || e.Num == 0) return -1;
                e.Adapters = Marshal.AllocHGlobal((int)e.Num * AdapterInfoSize);
                try
                {
                    if (D3DKMTEnumAdapters2(ref e) != 0) return -1;
                    for (int i = 0; i < e.Num; i++)
                    {
                        uint h = (uint)Marshal.ReadInt32(e.Adapters, i * AdapterInfoSize);
                        var perf = new Perf(); var buf = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Perf)));
                        try
                        {
                            Marshal.StructureToPtr(perf, buf, false);
                            var q = new Query { Adapter = h, Typ = PerfDataTyp, Dane = buf, Rozmiar = (uint)Marshal.SizeOf(typeof(Perf)) };
                            if (D3DKMTQueryAdapterInfo(ref q) == 0) { perf = (Perf)Marshal.PtrToStructure(buf, typeof(Perf)); double t = perf.Temp / 10.0; if (t > 0 && t < 125) best = Math.Max(best, t); }
                        }
                        finally { Marshal.FreeHGlobal(buf); D3DKMTCloseAdapter(ref h); }
                    }
                }
                finally { Marshal.FreeHGlobal(e.Adapters); }
            }
            catch (Exception) { }
            return best;
        }
    }
}
