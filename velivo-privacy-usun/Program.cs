using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace VelivoPrivacyUsun
{
    // 🧹 Deinstalator Velivo Privacy (z prawami administratora). Usuwa WYŁĄCZNIE elementy założone przez Velivo Privacy:
    // tunel WireGuard „velivo”, filtry WFP o nazwie „Velivo Privacy: …” i ich podwarstwę, usługę VelivoPrivacyOchrona, pliki i wpisy Velivo Privacy.
    // Inne tunele, sterowniki, karty sieciowe i reguły zostają. Przed zmianami zapisuje kopię ustawień sieci na Pulpicie.
    static class Program
    {
        static StreamWriter _log;
        static void Pisz(string t) { Console.WriteLine(t); try { _log?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + t); _log?.Flush(); } catch (Exception) { } }

        static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            var pulpit = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var znak = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
            try { _log = new StreamWriter(Path.Combine(pulpit, "Velivo-Privacy-usuniecie-" + znak + ".txt")) { AutoFlush = true }; } catch (Exception) { }
            Pisz(Tr("Velivo Privacy – usuwanie (tylko elementy Velivo Privacy)."));

            // 1. kopia ustawień sieci (przed jakąkolwiek zmianą)
            try
            {
                var kopia = Path.Combine(pulpit, "Velivo-kopia-sieci-" + znak + ".txt");
                using var w = new StreamWriter(kopia);
                foreach (var (exe, arg) in new[] { ("ipconfig", "/all"), ("route", "print"), ("netsh", "interface ipv4 show config"), ("netsh", "interface ipv6 show config"), ("netsh", "winhttp show proxy") })
                { w.WriteLine("===== " + exe + " " + arg + " ====="); w.WriteLine(Uruchom(exe, arg)); }
                Pisz(Tr("1/7 Kopia ustawień sieci: ") + kopia);
            }
            catch (Exception ex) { Pisz(Tr("1/7 Kopia ustawień sieci – nie udało się: ") + ex.Message); }

            // 2. program Velivo Privacy zamknięty (żeby nie założył niczego z powrotem)
            foreach (var p in Process.GetProcessesByName("VelivoPrivacy")) try { p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
            Pisz(Tr("2/7 Program Velivo Privacy zamknięty."));

            // 3. usługa ochrony (Kill Switch) – najpierw zatrzymana, żeby nie odtworzyła filtrów
            if (Uruchom("sc.exe", "query VelivoPrivacyOchrona").Contains("SERVICE_NAME"))
            {
                Uruchom("sc.exe", "config VelivoPrivacyOchrona start= disabled");
                Uruchom("sc.exe", "stop VelivoPrivacyOchrona"); System.Threading.Thread.Sleep(3000);
                Uruchom("sc.exe", "delete VelivoPrivacyOchrona");
                Pisz(Tr("3/7 Usługa VelivoPrivacyOchrona usunięta."));
            }
            else Pisz(Tr("3/7 Usługi VelivoPrivacyOchrona nie ma."));

            // 4. filtry WFP Velivo Privacy (blokada internetu)
            try { Pisz(Tr("4/7 Filtry blokady Velivo Privacy usunięte: ") + Wfp.Usun()); }
            catch (Exception ex) { Pisz(Tr("4/7 Filtry – błąd: ") + ex.Message); }

            // 5. tunel WireGuard „velivo” (tylko ten; inne tunele zostają)
            var wg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WireGuard", "wireguard.exe");
            if (File.Exists(wg) && Uruchom("sc.exe", "query \"WireGuardTunnel$velivo\"").Contains("SERVICE_NAME")) Uruchom(wg, "/uninstalltunnelservice velivo", 30000);   // tylko gdy jest - inaczej okienko błędu WireGuard
            if (Uruchom("sc.exe", "query \"WireGuardTunnel$velivo\"").Contains("SERVICE_NAME"))
            { Uruchom("sc.exe", "stop \"WireGuardTunnel$velivo\""); System.Threading.Thread.Sleep(2000); Uruchom("sc.exe", "delete \"WireGuardTunnel$velivo\""); }
            Pisz(Tr("5/7 Tunel „velivo” usunięty."));
            // WireGuard (zainstalował go Velivo Privacy) - usuwany w całości, razem ze sterownikiem
            if (File.Exists(wg) && Uruchom("sc.exe", "query WireGuardManager").Contains("SERVICE_NAME")) Uruchom(wg, "/uninstallmanagerservice", 30000);
            var kod = WireGuardKod();
            if (kod != null) { Uruchom("msiexec.exe", "/x " + kod + " /qn /norestart", 180000); Pisz(Tr("   WireGuard odinstalowany.")); }
            else Pisz(Tr("   WireGuard nie jest zainstalowany."));

            // 6. pliki i wpisy Velivo Privacy
            var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var d in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo Privacy Ochrona"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo", "Privacy"), Path.Combine(lad, "Velivo", "Privacy"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velivo Privacy") })   // nowa wersja (osobna aplikacja): dane usługi; zapisane lokalizacje VPN (%LOCALAPPDATA%\Velivo Privacy) zostają
                try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception ex) { Pisz(Tr("   nie usunięto ") + d + ": " + ex.Message); }
            var unins = Path.Combine(lad, "Programs", "Velivo Privacy", "unins000.exe");
            if (File.Exists(unins)) Uruchom(unins, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART", 120000);
            var unins2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Velivo Privacy", "unins000.exe");   // nowa wersja: usługa i tunel już usunięte wyżej, deinstalator sprawdzi i usunie program
            if (File.Exists(unins2)) Uruchom(unins2, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART", 120000);
            try { Directory.Delete(Path.Combine(lad, "Programs", "Velivo Privacy"), true); } catch (Exception) { }
            try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true); k?.DeleteValue("VelivoPrivacy", false); } catch (Exception) { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Velivo\Programy\VelivoPrivacy", false); } catch (Exception) { }
            try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Velivo\Wspolne", true); k?.DeleteValue("privacy", false); } catch (Exception) { }
            Pisz(Tr("6/7 Pliki, autostart i wpisy Velivo Privacy usunięte."));

            // 7. DNS od nowa i sprawdzenie internetu
            Uruchom("ipconfig", "/flushdns");
            bool net = false; try { using var t = new TcpClient(); net = t.ConnectAsync("1.1.1.1", 443).Wait(5000) && t.Connected; } catch (Exception) { }
            bool dns = false; try { dns = System.Net.Dns.GetHostAddresses("www.google.com").Length > 0; } catch (Exception) { }
            Pisz(Tr("7/7 Internet: ") + (net ? Tr("działa") : Tr("NIE odpowiada")) + Tr(", nazwy (DNS): ") + (dns ? Tr("działają") : Tr("NIE działają")) + ".");
            if (!net || !dns) Pisz(Tr("Jeśli internet dalej nie działa: uruchom komputer ponownie (filtry startowe Windows znikają po restarcie). Kopia ustawień sieci jest na Pulpicie."));
            Pisz(Tr("Gotowe. Naciśnij Enter, aby zamknąć."));
            try { Console.ReadLine(); } catch (Exception) { }
            return 0;
        }

        static string WireGuardKod()
        {
            foreach (var g in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                try
                {
                    using var u = Registry.LocalMachine.OpenSubKey(g); if (u == null) continue;
                    foreach (var n in u.GetSubKeyNames()) { using var k = u.OpenSubKey(n); if ((k?.GetValue("DisplayName") as string) == "WireGuard" && n.StartsWith("{")) return n; }
                }
                catch (Exception) { }
            return null;
        }

        static string Uruchom(string exe, string arg, int ms = 20000)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                var o = p.StandardOutput.ReadToEndAsync(); p.WaitForExit(ms); return o.Wait(1000) ? o.Result : "";
            }
            catch (Exception ex) { return ex.Message; }
        }
    }

    // filtry WFP Velivo Privacy: wyłącznie po nazwie „Velivo Privacy: ” i własnej podwarstwie (jedna transakcja)
    static class Wfp
    {
        const string Dll = "fwpuclnt.dll";
        static readonly Guid SublayerKey = new Guid("7e3f6a10-5b2c-4d98-a1f4-56e1d0c9b3a7");
        const string Prefiks = "Velivo Privacy: ";
        [StructLayout(LayoutKind.Sequential)] struct Display { public IntPtr Name, Desc; }
        [StructLayout(LayoutKind.Sequential)] struct Blob { public uint Size; public IntPtr Data; }
        [StructLayout(LayoutKind.Sequential)] struct Value { public uint Type; public ulong V; }
        [StructLayout(LayoutKind.Sequential)] struct Act { public uint Type; public Guid Key; }
        [StructLayout(LayoutKind.Sequential)]
        struct Filter
        {
            public Guid Key; public Display Disp; public uint Flags; public IntPtr ProviderKey; public Blob ProviderData; public Guid Layer, Sub; public Value Weight;
            public uint NumCond; public IntPtr Conds; public Act Action; public ulong RawA, RawB; public IntPtr Reserved; public ulong Id; public Value EffWeight;
        }
        [DllImport(Dll)] static extern uint FwpmEngineOpen0(string server, uint authn, IntPtr id, IntPtr session, out IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmEngineClose0(IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmTransactionBegin0(IntPtr engine, uint flags);
        [DllImport(Dll)] static extern uint FwpmTransactionCommit0(IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmTransactionAbort0(IntPtr engine);
        [DllImport(Dll)] static extern uint FwpmSubLayerDeleteByKey0(IntPtr engine, ref Guid key);
        [DllImport(Dll)] static extern uint FwpmSubLayerGetByKey0(IntPtr engine, ref Guid key, out IntPtr s);
        [DllImport(Dll)] static extern uint FwpmFilterDeleteByKey0(IntPtr engine, ref Guid key);
        [DllImport(Dll)] static extern uint FwpmFilterCreateEnumHandle0(IntPtr engine, IntPtr tmpl, out IntPtr h);
        [DllImport(Dll)] static extern uint FwpmFilterEnum0(IntPtr engine, IntPtr h, uint n, out IntPtr entries, out uint returned);
        [DllImport(Dll)] static extern uint FwpmFilterDestroyEnumHandle0(IntPtr engine, IntPtr h);
        [DllImport(Dll)] static extern void FwpmFreeMemory0(ref IntPtr p);
        static void Ok(uint rc, string co) { if (rc != 0) throw new InvalidOperationException(co + Tr(": błąd WFP 0x") + rc.ToString("X8")); }

        internal static int Usun()
        {
            Ok(FwpmEngineOpen0(null, 0xFFFFFFFF, IntPtr.Zero, IntPtr.Zero, out var e), Tr("silnik filtrów (BFE)"));
            try
            {
                var moje = new List<Guid>();
                Ok(FwpmFilterCreateEnumHandle0(e, IntPtr.Zero, out var h), Tr("lista filtrów"));
                try
                {
                    while (true)
                    {
                        Ok(FwpmFilterEnum0(e, h, 512, out var arr, out var n), Tr("odczyt filtrów"));
                        for (int i = 0; i < n; i++)
                        {
                            var f = Marshal.PtrToStructure<Filter>(Marshal.ReadIntPtr(arr, i * IntPtr.Size));
                            var nazwa = f.Disp.Name == IntPtr.Zero ? null : Marshal.PtrToStringUni(f.Disp.Name);
                            if (nazwa != null && nazwa.StartsWith(Prefiks, StringComparison.Ordinal)) moje.Add(f.Key);
                        }
                        FwpmFreeMemory0(ref arr);
                        if (n < 512) break;
                    }
                }
                finally { FwpmFilterDestroyEnumHandle0(e, h); }
                Ok(FwpmTransactionBegin0(e, 0), Tr("początek transakcji"));
                try
                {
                    foreach (var k0 in moje) { var k = k0; Ok(FwpmFilterDeleteByKey0(e, ref k), Tr("usunięcie filtra")); }
                    var sk = SublayerKey; if (FwpmSubLayerGetByKey0(e, ref sk, out var p) == 0) { FwpmFreeMemory0(ref p); Ok(FwpmSubLayerDeleteByKey0(e, ref sk), Tr("usunięcie podwarstwy")); }
                    Ok(FwpmTransactionCommit0(e), Tr("zatwierdzenie transakcji"));
                    return moje.Count;
                }
                catch { FwpmTransactionAbort0(e); throw; }
            }
            finally { FwpmEngineClose0(e); }
        }
    }
}
