using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

namespace VelivoOrbit
{
    // 📡 liczby do kokpitu prosto z Windows, bez praw administratora. Osobny wątek działa tylko wtedy, gdy kokpit widać, i czyta tylko to, co jest włączone
    static class Pomiary
    {
        internal const int Procesor = 1, Pamiec = 2, Grafika = 4, Siec = 8, Dzwiek = 16, Bateria = 32, Dyski = 64, Nasza = 128;   // Nasza: ile karty graficznej bierze sam Orbit, co 2 s
        // -1 = nie wiadomo albo ten komputer tego nie ma
        internal static volatile float Cpu = -1, Ram = -1, Gpu = -1, Bat = -1, Pobiera, Wysyla, Glosno; internal static volatile bool Laduje; internal static volatile float GpuNasz = -1; internal static volatile int GpuNr;
        internal sealed class Dysk { internal string L; internal long R = -1, W, R0, W0; internal int Od; internal volatile float CzytaMB, PiszeMB; internal volatile int Odczyt = Environment.TickCount - 60000, Zapis = Environment.TickCount - 60000; }   // kiedy ostatnio coś było czytane i zapisywane
        internal static volatile Dysk[] Lista = LitereDyskow().Select(l => new Dysk { L = l }).ToArray();
        internal static readonly bool JestBateria = CzytajBaterie();

        static volatile int co; static Thread watek; static readonly AutoResetEvent rusz = new AutoResetEvent(false);
        internal static bool Dziala => (co & ~Nasza) != 0;   // liczby do pokazania; pomiar własnego zużycia się nie liczy
        internal static void Start(int ktore)
        {
            if (co == ktore) return; bool stal = co == 0; co = ktore; if (ktore == 0) return; if (watek == null) { watek = new Thread(Petla) { IsBackground = true, Name = "Velivo-kokpit", Priority = ThreadPriority.BelowNormal }; watek.SetApartmentState(ApartmentState.MTA); watek.Start(); }
            if (stal) rusz.Set();
        }
        internal static void Stop() => co = 0;

        static void Petla()
        {
            int nr = 0;
            while (true)
            {
                if (co == 0) { Zapomnij(); nr = 0; rusz.WaitOne(); }
                int c = co; try { Raz(c, nr); } catch (Exception ex) { if (!zgloszone) { zgloszone = true; Dziennik.Blad(ex, "kokpit - pomiar"); } }
                int krok = co == Nasza ? 42 : (co & Dzwiek) != 0 ? 1 : 2; nr = krok == 1 ? nr + 1 : (nr & ~1) + krok; rusz.WaitOne(TaktMs * krok);   // same lampki nie potrzebują co 50 ms
            }
        }
        // jeden takt = 50 ms: dźwięk co takt, dyski co 2, procesor co 4, sieć co 6, grafika co 14 (licznik Windows jest najdroższy), pamięć co sekundę
        const int TaktMs = 50; static bool zgloszone;
        static void Raz(int c, int nr)
        {
            if ((c & Dyski) != 0 && nr % 2 == 0) { if (nr > 0 && nr % 100 == 0) NoweDyski(); foreach (var d in Lista) CzytajDysk(d); }
            if ((c & Dzwiek) != 0) Glosno = CzytajDzwiek(nr);
            if ((c & Procesor) != 0 && nr % 4 == 0) CzytajProcesor(); if ((c & Siec) != 0 && nr % 6 == 0) CzytajSiec(nr % 120 == 0); if ((c & Grafika) != 0 && nr % 14 == 0 || (c & Nasza) != 0 && (c == Nasza || nr % 42 == 0)) CzytajGrafike();
            if (nr % 20 != 0) return; if ((c & Pamiec) != 0) { var m = new MemStat { Len = (uint)Marshal.SizeOf(typeof(MemStat)) }; Ram = GlobalMemoryStatusEx(ref m) ? m.Load : -1; }
            if ((c & Bateria) != 0 && nr % 100 == 0) CzytajBaterie();
        }
        // po przerwie pierwszy odczyt jest tylko punktem odniesienia - inaczej wyszłaby średnia z całej przerwy
        static void Zapomnij() { cpuJest = false; siecCzas = 0; karty = null; Glosno = Pobiera = Wysyla = 0; miernik = null; foreach (var d in Lista) d.R = -1; if (pdh != IntPtr.Zero) { PdhCloseQuery(pdh); pdh = IntPtr.Zero; } }

        // ---------- procesor, pamięć, bateria ----------
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long wolny, out long jadro, out long programy); static long cW, cR; static bool cpuJest;
        static void CzytajProcesor() { if (!GetSystemTimes(out var w, out var j, out var p)) return; long r = j + p, dr = r - cR, dw = w - cW; if (cpuJest && dr > 0) Cpu = (float)Math.Max(0, Math.Min(100, 100.0 * (dr - dw) / dr)); cR = r; cW = w; cpuJest = true; }
        [StructLayout(LayoutKind.Sequential)] struct MemStat { public uint Len, Load; public ulong Total, Avail, PageT, PageA, VirtT, VirtA, Ext; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStat m);
        [StructLayout(LayoutKind.Sequential)] struct Zasilanie { public byte Siec, Bateria, Procent, Oszczedza; public int Zycie, Cale; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Zasilanie z);
        static bool CzytajBaterie() { bool jest = GetSystemPowerStatus(out var z) && (z.Bateria & 128) == 0 && z.Bateria != 255 && z.Procent <= 100; Bat = jest ? z.Procent : -1; Laduje = jest && z.Siec == 1; return jest; }

        // ---------- sieć: megabajty na sekundę ----------
        static long sO, sW; static int siecCzas; static List<NetworkInterface> karty;
        internal static List<NetworkInterface> Karty()
        {
            var l = new List<NetworkInterface>(); foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                // tylko prawdziwe karty: VPN i karty wirtualne niosą to samo drugi raz
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 && n.NetworkInterfaceType != NetworkInterfaceType.Ethernet && n.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet && n.NetworkInterfaceType != NetworkInterfaceType.Wwanpp && n.NetworkInterfaceType != NetworkInterfaceType.Wwanpp2) continue;
                var op = n.Description; if (op.IndexOf("virtual", StringComparison.OrdinalIgnoreCase) >= 0 || op.IndexOf("wireguard", StringComparison.OrdinalIgnoreCase) >= 0 || op.IndexOf("tap-", StringComparison.OrdinalIgnoreCase) >= 0 || op.IndexOf("wintun", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                l.Add(n);
            }
            return l;
        }
        // spis kart co 6 s, same liczniki kilka razy na sekundę; inne karty = nowy punkt odniesienia, bez skoku
        static void CzytajSiec(bool nowe)
        {
            if (nowe || karty == null) { var l = Karty(); if (karty == null || !l.Select(x => x.Id).SequenceEqual(karty.Select(x => x.Id))) siecCzas = 0; karty = l; }
            long o = 0, w = 0; foreach (var n in karty) { var s = n.GetIPStatistics(); o += s.BytesReceived; w += s.BytesSent; }
            int t = Environment.TickCount; double sek = unchecked(t - siecCzas) / 1000.0; if (siecCzas != 0 && sek > 0.05) { Pobiera = (float)Math.Max(0, (o - sO) / sek / 1e6); Wysyla = (float)Math.Max(0, (w - sW) / sek / 1e6); } sO = o; sW = w; siecCzas = t == 0 ? 1 : t;
        }

        // ---------- dyski z literkami: liczniki Windows, bez budzenia uśpionego dysku i bez trzymania go otwartego (pendrive da się bezpiecznie wyjąć) ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DyskLicznik { public long Czytane, Pisane, CzasR, CzasW, Spokoj; public uint IleR, IleW, Kolejka, Dzielone; public long Czas; public uint Nr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 8)] public string Kto; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint dostep, uint wspolne, IntPtr s, uint jak, uint fl, IntPtr w);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint co, IntPtr we, uint ileWe, out DyskLicznik wy, uint ileWy, out uint ile, IntPtr o);
        static void CzytajDysk(Dysk d)
        {
            using (var h = CreateFile(@"\\.\" + d.L + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid || !DeviceIoControl(h, 0x70020, IntPtr.Zero, 0, out var l, (uint)Marshal.SizeOf(typeof(DyskLicznik)), out _, IntPtr.Zero)) return;
                if (d.R >= 0) { if (l.Czytane > d.R) d.Odczyt = Environment.TickCount; if (l.Pisane > d.W) d.Zapis = Environment.TickCount; } bool nowy = d.R < 0; d.R = l.Czytane; d.W = l.Pisane; int t = Environment.TickCount; double s = unchecked(t - d.Od) / 1000.0; if (nowy) { d.Od = t; d.R0 = d.R; d.W0 = d.W; d.CzytaMB = d.PiszeMB = 0; } else if (s >= 0.5) { d.CzytaMB = (float)Math.Max(0, (d.R - d.R0) / s / 1e6); d.PiszeMB = (float)Math.Max(0, (d.W - d.W0) / s / 1e6); d.Od = t; d.R0 = d.R; d.W0 = d.W; }
            }
        }
        static List<string> LitereDyskow() { try { return DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed || x.DriveType == DriveType.Removable).Select(x => x.Name.Substring(0, 1)).ToList(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return new List<string>(); } }
        internal static event Action InneDyski;
        static void NoweDyski() { var l = LitereDyskow(); var s = Lista; if (l.SequenceEqual(s.Select(x => x.L))) return; Lista = l.Select(x => s.FirstOrDefault(y => y.L == x) ?? new Dysk { L = x }).ToArray(); InneDyski?.Invoke(); }

        // ---------- dźwięk: jak głośno gra teraz to wyjście, z którego słychać ----------
        static Func<float> miernik;
        static float CzytajDzwiek(int nr) { if (miernik == null || nr % 100 == 0) miernik = Sterowanie.Miernik(); return miernik?.Invoke() ?? 0; }

        // ---------- karta graficzna: licznik Windows „GPU Engine”, ten sam, który pokazuje Menedżer zadań ----------
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string s, IntPtr u, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr q, string p, IntPtr u, out IntPtr c);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr c, uint f, ref uint bajty, out uint ile, IntPtr b);
        [StructLayout(LayoutKind.Sequential)] struct Pozycja { public IntPtr Nazwa; public uint Stan; public double V; }
        static readonly string ja = "pid_" + System.Diagnostics.Process.GetCurrentProcess().Id + "_"; static IntPtr pdh, licznik; static bool bezGrafiki;
        static void CzytajGrafike()
        {
            if (bezGrafiki) return; if (pdh == IntPtr.Zero) { if (PdhOpenQuery(null, IntPtr.Zero, out pdh) != 0) { pdh = IntPtr.Zero; bezGrafiki = true; return; } if (PdhAddEnglishCounter(pdh, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out licznik) != 0) { PdhCloseQuery(pdh); pdh = IntPtr.Zero; bezGrafiki = true; return; } PdhCollectQueryData(pdh); return; }
            if (PdhCollectQueryData(pdh) != 0) return; uint b = 0; PdhGetFormattedCounterArray(licznik, 0x200, ref b, out var n, IntPtr.Zero); if (b == 0) return; var m = Marshal.AllocHGlobal((int)b);
            try
            {
                if (PdhGetFormattedCounterArray(licznik, 0x200, ref b, out n, m) != 0) return; var silniki = new Dictionary<string, double>(); var nasze = new Dictionary<string, double>(); int r = Marshal.SizeOf(typeof(Pozycja));
                // każdy program ma swój wpis; sumujemy je dla jednego silnika karty i bierzemy najbardziej zajęty silnik
                for (int i = 0; i < n; i++) { var p = (Pozycja)Marshal.PtrToStructure(m + i * r, typeof(Pozycja)); if (p.Stan > 1 || p.V <= 0) continue; var na = Marshal.PtrToStringUni(p.Nazwa) ?? ""; int k = na.IndexOf("luid", StringComparison.Ordinal); if (k < 0) continue; bool moj = na.StartsWith(ja, StringComparison.Ordinal); na = na.Substring(k); if (moj) { nasze.TryGetValue(na, out var mv); nasze[na] = mv + p.V; } silniki.TryGetValue(na, out var v); silniki[na] = v + p.V; }
                Gpu = (float)Math.Min(100, silniki.Count == 0 ? 0 : silniki.Values.Max()); GpuNasz = (float)Math.Min(100, nasze.Count == 0 ? 0 : nasze.Values.Max()); GpuNr++;
            }
            finally { Marshal.FreeHGlobal(m); }
        }
    }
}
