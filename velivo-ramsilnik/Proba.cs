using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VelivoRamSilnik
{
    // 🧪 Próba silnika: tymczasowy dysk 2 GB w RAM, pomiar obok SSD i ImDisk, na końcu wszystko znika i wraca, jak było. Wynik w pliku i na ekranie.
    static class Program
    {
        const string Prefiks = "iqn.2026-12.pl.velivo:"; static readonly StringBuilder wynik = new StringBuilder(); static Silnik silnik; static string sprzatanie; static readonly object zamek = new object(); static bool przerwane;
        delegate bool Zamkniecie(int typ); static readonly Zamkniecie zamkniecie = t => { przerwane = true; Sprzataj(); return false; };
        [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(Zamkniecie f, bool dodaj);
        [StructLayout(LayoutKind.Sequential)] sealed class Pamiec2 { public uint Dl = 64, Zajete; public ulong Ram, Wolny, a, b, c, d, e; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Pamiec2 p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int QueryDosDevice(string nazwa, StringBuilder cel, int n);

        static void Pisz(string t) { Console.WriteLine(t); lock (wynik) wynik.AppendLine(t); }
        static int Main(string[] a)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (a.Length == 3 && a[0] == "--serwer") { silnik = new Silnik(long.Parse(a[2]) << 20, Prefiks + "proba", "VELIVOTEST01", int.Parse(a[1])) { Dziennik = Console.WriteLine }; Console.WriteLine("port " + silnik.Port); while (true) { Thread.Sleep(1000); Console.WriteLine("MB " + (silnik.Pamiec.Zajete >> 20)); } }   // sam silnik - do testów zgodności
            if (a.Length == 2 && a[0] == "--pomiar") { Pisz(Pomiar.Naglowek); Pisz(new Pomiar(a[1]).Wiersz("test")); return 0; }
            Console.Title = "Velivo RAM-dysk – próba silnika"; Pisz("Velivo RAM-dysk – próba własnego silnika (bez ImDisk)   " + DateTime.Now.ToString("yyyy-MM-dd HH:mm")); Pisz("Windows " + Environment.OSVersion.Version + ", procesor: " + Environment.ProcessorCount + " wątków"); int kod = 0;
            try { Proba(); } catch (Exception ex) { kod = 1; Pisz(""); Pisz("NIE UDAŁO SIĘ: " + ex.Message); }
            finally { Sprzataj(); }
            var plik = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "RAM-dysk", "proba-silnika.txt"); Directory.CreateDirectory(Path.GetDirectoryName(plik)); File.WriteAllText(plik, wynik.ToString(), Encoding.UTF8);
            Console.WriteLine(); Console.WriteLine("Wynik zapisany: " + plik); Console.WriteLine("Naciśnij Enter, żeby zamknąć."); Console.ReadLine(); return kod;
        }

        static void Proba()
        {
            var m = new Pamiec2(); GlobalMemoryStatusEx(m); if (m.Wolny < 4UL << 30) throw new InvalidOperationException("za mało wolnej pamięci RAM. Zamknij kilka programów (potrzeba 4 GB wolnych)."); Pisz("RAM: " + (m.Ram >> 30) + " GB, wolne " + (m.Wolny >> 30) + " GB"); Pisz("");
            SetConsoleCtrlHandler(zamkniecie, true); usluga = PS("$s=Get-Service MSiSCSI; $s.Status.ToString()+'|'+$s.StartType.ToString()").Trim().Split('|'); if (usluga.Length != 2) throw new InvalidOperationException("w tym Windows nie ma usługi iSCSI.");
            Console.WriteLine("1/4 Uruchamiam silnik i podłączam dysk..."); var z = Stopwatch.StartNew(); var lit = Podlacz(2, 8); Pisz("Dysk " + lit + ": podłączony i sformatowany w " + (z.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s"); Pisz("Pusty dysk 2 GB zajmuje w RAM: " + (silnik.Pamiec.Zajete >> 20) + " MB"); Pisz("Windows ustalił: " + silnik.Ustalenia); Pisz("");

            Console.WriteLine("2/4 Mierzę własny silnik..."); Pisz(Pomiar.Naglowek); var praca = new StringBuilder(); long pol = 0, bajty = 0, cz = 0; var zeg = Stopwatch.StartNew();
            // ile z tego czasu pracował silnik, a ile Windows
            void Etap(string n) { long p = silnik.Licznik.Sum(), b = silnik.Bajty, c = silnik.Praca; praca.AppendLine(string.Format("  {0,-22} poleceń {1,7}, średnio {2,4} KB, silnik zajęty {3:0.00} s z {4:0.00} s", n, p - pol, (b - bajty) / 1024 / Math.Max(1, p - pol), (c - cz) / (double)Stopwatch.Frequency, zeg.Elapsed.TotalSeconds)); pol = p; bajty = b; cz = c; zeg.Restart(); }
            Etap(""); praca.Clear(); Pisz(new Pomiar(lit + ":\\").Wiersz("Silnik Velivo", () => silnik.Pamiec.Zajete, Etap));
            Console.WriteLine("3/4 Mierzę dla porównania ImDisk i SSD..."); try { PomiarImDisk(); } catch (Exception ex) { Pisz("ImDisk: pomiar się nie udał – " + ex.Message); }
            var ssd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "RAM-dysk"); Directory.CreateDirectory(ssd); Pisz(new Pomiar(ssd).Wiersz("Dysk " + ssd.Substring(0, 2))); Pisz("Dane sprawdzone przy odczycie: zgadzają się wszędzie."); Pisz(""); Pisz("Praca silnika:"); Pisz(praca.ToString().TrimEnd());
            string ochrona; try { ochrona = PS("(Get-MpComputerStatus).RealTimeProtectionEnabled").Trim() == "True" ? "włączona" : "wyłączona"; } catch (Exception) { ochrona = "nieznana"; } Pisz("Ochrona Defendera w czasie rzeczywistym: " + ochrona); Pisz("");

            Console.WriteLine("4/4 Sprawdzam, czy skasowane pliki oddają RAM..."); if (Zwrot(lit, "sposób 1")) return;
            foreach (var w in new[] { new byte[] { 0, 8 }, new byte[] { 2, 128 }, new byte[] { 0, 128 } }) { if (przerwane) return; Sprzataj(); var jak = w[0] == 0 ? w[1] == 8 ? "sposób 2 (jak SSD, 4 KB)" : "sposób 4 (jak SSD, 64 KB)" : "sposób 3 (64 KB)"; try { lit = Podlacz(w[0], w[1]); if (Zwrot(lit, jak)) return; } catch (Exception ex) { Pisz("Oddawanie RAM, " + jak + ": " + ex.Message); } }
        }
        // ImDisk: dysk, który już jest w komputerze, i taki sam świeży 2 GB na czas pomiaru
        static string imDysk;
        static void PomiarImDisk()
        {
            var exe = Path.Combine(Environment.SystemDirectory, "imdisk.exe"); string S(string l) { var sb = new StringBuilder(260); return QueryDosDevice(l, sb, 260) > 0 ? sb.ToString() : "?"; } string E(DriveInfo d) { try { return d.VolumeLabel ?? ""; } catch (Exception) { return ""; } }
            // dysk, którego właściciel już używa; rozpoznany po sterowniku, nazwie albo folderach programu RAM-dysk
            var jest = DriveInfo.GetDrives().Where(d => d.IsReady && !E(d).StartsWith("VELIVO")).ToList(); var im = jest.FirstOrDefault(d => S(d.Name.Substring(0, 2)).IndexOf("ImDisk", StringComparison.OrdinalIgnoreCase) >= 0) ?? jest.FirstOrDefault(d => VelivoSaveVault.DyskModel.Aim(d.Name)) ?? jest.FirstOrDefault(d => { var e = E(d).ToLowerInvariant(); return e.Contains("ramdisk") || e.Contains("ram disk") || e.Contains("imdisk") || Directory.Exists(d.Name + "BrowserRAM"); });
            if (im != null) { var n = (VelivoSaveVault.DyskModel.Aim(im.Name) ? "AIM " : "ImDisk ") + im.Name.Substring(0, 2); if (im.AvailableFreeSpace < 700L << 20) Pisz(n + ": za mało wolnego miejsca na pomiar (potrzeba 700 MB, jest " + (im.AvailableFreeSpace >> 20) + " MB)"); else Pisz(new Pomiar(im.Name).Wiersz(n)); }
            Pisz("  (dyski widziane przez próbę: " + string.Join(", ", jest.Select(d => d.Name.Substring(0, 2) + " " + S(d.Name.Substring(0, 2)) + " [" + VelivoSaveVault.DyskModel.Nazwa(d.Name) + "]")) + (jest.Any(d => d.Name[0] == 'Z') ? "" : ", Z: " + S("Z:")) + ")");
            if (!File.Exists(exe)) { if (im == null) Pisz("Nie znalazłem dysku RAM z AIM Toolkit ani z ImDisk"); return; }
            var lit = WolnaLitera() + ":"; imDysk = lit; var p = ImDisk(exe, "-a -t vm -s 2G -m " + lit + " -p \"/fs:ntfs /v:PROBA /q /y\""); for (int i = 0; i < 40 && !Directory.Exists(lit + "\\"); i++) Thread.Sleep(250);
            try { if (!Directory.Exists(lit + "\\")) throw new InvalidOperationException("dysk się nie pojawił (" + p + ")"); Pisz(new Pomiar(lit + "\\").Wiersz("ImDisk nowy")); } finally { UsunImDisk(); }
        }
        static string ImDisk(string exe, string arg) { using (var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })) { var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync(); if (!p.WaitForExit(60000)) { p.Kill(); return "brak odpowiedzi"; } return (o.Result + " " + e.Result).Trim().Replace("\r\n", " "); } }
        // tylko dysk utworzony przez tę próbę
        static void UsunImDisk() { var l = Interlocked.Exchange(ref imDysk, null); if (l != null) ImDisk(Path.Combine(Environment.SystemDirectory, "imdisk.exe"), "-D -m " + l); }
        static bool Zwrot(char lit, string jak)
        {
            var k = new long[256]; var plik = lit + ":\\velivo-zwrot.bin"; var tr = new byte[1 << 20]; new Random(3).NextBytes(tr); using (var f = new FileStream(plik, FileMode.Create)) { for (int i = 0; i < 300; i++) f.Write(tr, 0, tr.Length); f.Flush(true); } long pelny = silnik.Pamiec.Zajete; Array.Copy(silnik.Licznik, k, 256); File.Delete(plik);
            for (int i = 0; i < 20 && silnik.Pamiec.Zajete > pelny / 3; i++) Thread.Sleep(250); long samo = silnik.Pamiec.Zajete; string odp = "przyjęte"; try { PS("Optimize-Volume -DriveLetter " + lit + " -ReTrim"); } catch (Exception ex) { odp = ex.Message.Split('\r', '\n')[0]; } Thread.Sleep(500); long po = silnik.Pamiec.Zajete; bool ok = po < pelny / 3;
            Pisz("Oddawanie RAM, " + jak + ": plik 300 MB, zajęte " + (pelny >> 20) + " MB → po skasowaniu " + (samo >> 20) + " MB → po poleceniu Windows " + (po >> 20) + " MB (" + odp + ")  " + (ok ? "DZIAŁA" : "NIE DZIAŁA"));
            Pisz("  polecenia: " + string.Join(" ", Enumerable.Range(0, 256).Where(i => silnik.Licznik[i] > k[i]).Select(i => i.ToString("X2") + "×" + (silnik.Licznik[i] - k[i]))) + (silnik.Nieznane == "" ? "" : ", nieznane: " + silnik.Nieznane)); return ok;
        }

        static char WolnaLitera() { var c = "RVWXYQP".FirstOrDefault(x => !Directory.Exists(x + ":\\") && QueryDosDevice(x + ":", new StringBuilder(260), 260) == 0); return c != 0 ? c : throw new InvalidOperationException("brak wolnej litery dysku."); }
        static string[] usluga;
        static char Podlacz(byte rodzaj, byte ziarno)
        {
            var id = Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant(); var nazwa = Prefiks + "proba-" + id.ToLowerInvariant(); var lit = WolnaLitera();
            silnik = new Silnik(2L << 30, nazwa, id, 0, rodzaj, ziarno) { Dziennik = t => Pisz("silnik: " + t) };
            // tylko dysk tej próby: numer seryjny, iSCSI, pusty i dokładnie ten rozmiar - żaden inny nie może zostać sformatowany
            string dysk = "Get-Disk | Where-Object { $_.SerialNumber -and $_.SerialNumber.Trim() -eq '" + id + "' -and $_.BusType -eq 'iSCSI' -and $_.Size -eq " + silnik.Pamiec.Rozmiar + " }";
            sprzatanie = "$ErrorActionPreference='SilentlyContinue'; $d=@(" + dysk + "); if($d.Count -eq 1){ $d[0] | Set-Disk -IsOffline $true }; Disconnect-IscsiTarget -NodeAddress '" + nazwa + "' -Confirm:$false; Get-IscsiTargetPortal | Where-Object { $_.TargetPortalAddress -eq '127.0.0.1' -and $_.TargetPortalPortNumber -eq " + silnik.Port + " } | Remove-IscsiTargetPortal -Confirm:$false; "
                + (usluga[0] == "Running" ? "" : "Stop-Service MSiSCSI -Force; ") + (usluga[1] == "Disabled" ? "Set-Service MSiSCSI -StartupType Disabled; " : "") + "exit 0";
            PS((usluga[1] == "Disabled" ? "Set-Service MSiSCSI -StartupType Manual; " : "") + "Start-Service MSiSCSI; New-IscsiTargetPortal -TargetPortalAddress 127.0.0.1 -TargetPortalPortNumber " + silnik.Port + " | Out-Null; Connect-IscsiTarget -NodeAddress '" + nazwa + "' -TargetPortalAddress 127.0.0.1 -TargetPortalPortNumber " + silnik.Port + " -IsPersistent $false | Out-Null;"
                + "$d=@(); for($i=0;$i -lt 40 -and $d.Count -ne 1;$i++){ $d=@(" + dysk + "); if($d.Count -ne 1){ Start-Sleep -Milliseconds 250 } }; if($d.Count -ne 1){ throw 'Windows nie pokazał dysku.' }; $n=$d[0].Number; if($d[0].IsOffline){ Set-Disk -Number $n -IsOffline $false }; if($d[0].IsReadOnly){ Set-Disk -Number $n -IsReadOnly $false };"
                + "$d=@(" + dysk + "); if($d.Count -ne 1 -or $d[0].Number -ne $n -or $d[0].PartitionStyle -ne 'RAW'){ throw 'To nie jest pusty dysk tej próby.' }; Initialize-Disk -Number $n -PartitionStyle GPT; $p=New-Partition -DiskNumber $n -UseMaximumSize; $p | Format-Volume -FileSystem NTFS -NewFileSystemLabel 'VELIVO RAM' -Confirm:$false | Out-Null; $p | Add-PartitionAccessPath -AccessPath '" + lit + ":\\'");
            for (int i = 0; i < 40 && !Directory.Exists(lit + ":\\"); i++) Thread.Sleep(250); if (!Directory.Exists(lit + ":\\")) throw new InvalidOperationException("dysk nie dostał litery."); return lit;
        }
        static void Sprzataj()
        {
            lock (zamek)
            {
                UsunImDisk(); var p = sprzatanie; sprzatanie = null; if (p != null) { Console.WriteLine("Odłączam dysk i sprzątam..."); try { PS(p); } catch (Exception ex) { Pisz("Sprzątanie: " + ex.Message + " (po ponownym uruchomieniu komputera nic nie zostanie)"); } } silnik?.Dispose(); silnik = null;
            }
        }
        // Windows PowerShell z systemu; polecenie zakodowane, więc bez kłopotów z cudzysłowami
        static string PS(string polecenie)
        {
            var kod = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; $ErrorActionPreference='Stop'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; try { " + polecenie + " } catch { [Console]::Out.Write('BLAD:' + $_.Exception.Message); exit 1 }"));
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + kod) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 }))
            {
                var t = p.StandardOutput.ReadToEndAsync(); if (!p.WaitForExit(90000)) { p.Kill(); throw new TimeoutException("Windows nie odpowiada na polecenie dysku."); } var o = t.Result; if (p.ExitCode != 0) throw new InvalidOperationException(o.Contains("BLAD:") ? o.Substring(o.IndexOf("BLAD:") + 5).Trim() : "błąd " + p.ExitCode); return o;
            }
        }
    }

    // pomiar z pominięciem pamięci podręcznej Windows (jak programy do testu dysków) i drobne pliki tak, jak zapisuje je przeglądarka
    sealed unsafe class Pomiar
    {
        const int MB = 1 << 20, Rozmiar = 512; readonly string kat;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string n, uint dostep, uint wspol, IntPtr sa, uint tryb, uint flagi, IntPtr wzor);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(IntPtr h, byte* b, int n, out int ile, NativeOverlapped* o);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(IntPtr h, byte* b, int n, out int ile, NativeOverlapped* o);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern byte* VirtualAlloc(byte* a, UIntPtr n, uint typ, uint ochrona);
        [DllImport("kernel32.dll")] static extern bool VirtualFree(byte* a, UIntPtr n, uint typ);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long wolny, out long jadro, out long program);
        internal const string Naglowek = "                zapis    odczyt   zapis 4x odczyt 4x | drobne 4 KB (na s)  | 2000 małych plików | procesor\r\n                MB/s     MB/s     MB/s     MB/s      | zapis     odczyt    | zapis    odczyt    | przy 4x";
        internal Pomiar(string k) { kat = Path.Combine(k, "velivo-proba-" + Guid.NewGuid().ToString("N")); }

        static void Porcja(IntPtr h, byte* b, int n, long od, bool pisz) { var o = new NativeOverlapped { OffsetLow = (int)od, OffsetHigh = (int)(od >> 32) }; if (!(pisz ? WriteFile(h, b, n, out int ile, &o) : ReadFile(h, b, n, out ile, &o)) || ile != n) throw new Win32Exception(); }
        static IntPtr Otworz(string p) { var h = CreateFile(p, 0xC0000000, 3, IntPtr.Zero, 4, 0x20000000, IntPtr.Zero); if (h == new IntPtr(-1)) throw new Win32Exception(); return h; }
        // treść wynika z miejsca w pliku, więc każdy odczyt daje się sprawdzić
        static void Wzor(ulong* b, int n, long od) { ulong x = (ulong)od * 0x9E3779B97F4A7C15 + 1; for (int i = 0; i < n / 8; i++) { x ^= x << 13; x ^= x >> 7; x ^= x << 17; b[i] = x; } }
        static void Wymagaj(byte* a, byte* w, int n) { for (int i = 0; i < n / 8; i++) if (((ulong*)a)[i] != ((ulong*)w)[i]) throw new InvalidDataException("DANE SIĘ NIE ZGADZAJĄ – odczytane co innego, niż zapisane!"); }

        double Ciagly(string p, int od, int ile, bool pisz)
        {
            var b = VirtualAlloc(null, (UIntPtr)(2 * MB), 0x3000, 4); var h = Otworz(p); var z = new Stopwatch();
            try { for (int i = od; i < od + ile; i++) { long m = (long)i * MB; Wzor((ulong*)(pisz ? b : b + MB), MB, m); z.Start(); Porcja(h, b, MB, m, pisz); z.Stop(); if (!pisz) Wymagaj(b, b + MB, MB); } } finally { CloseHandle(h); VirtualFree(b, UIntPtr.Zero, 0x8000); }
            return ile / z.Elapsed.TotalSeconds;
        }
        // cztery wątki naraz: liczony cały czas, dlatego wzór przygotowany wcześniej, a zgodność sprawdza przebieg pojedynczy
        double Rownolegle(string p, bool pisz)
        {
            var bledy = new Exception[4]; var gotowe = new CountdownEvent(4); var start = new ManualResetEvent(false); var w = new Thread[4];
            for (int t = 0; t < 4; t++) { int nr = t; w[t] = new Thread(() => { var b = VirtualAlloc(null, (UIntPtr)(8 * MB), 0x3000, 4); IntPtr h = new IntPtr(-1); int od = nr * Rozmiar / 4; try { h = Otworz(p); for (int i = 0; i < 8; i++) Wzor((ulong*)(b + i * MB), MB, (long)(od + i) * MB); gotowe.Signal(); start.WaitOne(); for (int i = 0; i < Rozmiar; i++) Porcja(h, b + i % 8 * MB, MB, (long)(od + i % 8) * MB, pisz); } catch (Exception ex) { bledy[nr] = ex; if (!start.WaitOne(0)) gotowe.Signal(); } finally { CloseHandle(h); VirtualFree(b, UIntPtr.Zero, 0x8000); } }); w[t].Start(); }
            gotowe.Wait(); var z = Stopwatch.StartNew(); start.Set(); foreach (var x in w) x.Join(); z.Stop(); var bl = bledy.FirstOrDefault(x => x != null); if (bl != null) throw bl; return 4.0 * Rozmiar / z.Elapsed.TotalSeconds;
        }
        double Losowo(string p, bool pisz)
        {
            var b = VirtualAlloc(null, (UIntPtr)8192, 0x3000, 4); var h = Otworz(p); var r = new Random(7); int n = 0; var z = Stopwatch.StartNew();
            try { while (z.ElapsedMilliseconds < 2000) { Porcja(h, b, 4096, (long)r.Next(Rozmiar * 256) * 4096, pisz); n++; } } finally { CloseHandle(h); VirtualFree(b, UIntPtr.Zero, 0x8000); } return n / z.Elapsed.TotalSeconds;
        }
        internal string Wiersz(string nazwa, Func<long> ram = null, Action<string> etap = null)
        {
            try
            {
                Directory.CreateDirectory(kat); var p = Path.Combine(kat, "duzy.bin"); double zap = Ciagly(p, 0, Rozmiar, true), odc = Ciagly(p, 0, Rozmiar, false); etap?.Invoke("duży plik"); GetSystemTimes(out long w1, out long j1, out long u1); double zap4 = Rownolegle(p, true), odc4 = Rownolegle(p, false); GetSystemTimes(out long w2, out long j2, out long u2); double cpu = 100.0 * (1 - (w2 - w1) / (double)Math.Max(1, j2 - j1 + u2 - u1));
                etap?.Invoke("4 naraz"); double dz = Losowo(p, true), dod = Losowo(p, false); etap?.Invoke("drobne 4 KB"); var tr = new byte[16384]; new Random(1).NextBytes(tr); var z = Stopwatch.StartNew(); for (int i = 0; i < 2000; i++) File.WriteAllBytes(Path.Combine(kat, "f" + i), tr); double mz = z.Elapsed.TotalSeconds; etap?.Invoke("małe pliki, zapis"); z.Restart(); for (int i = 0; i < 2000; i++) if (!File.ReadAllBytes(Path.Combine(kat, "f" + i)).SequenceEqual(tr)) throw new InvalidDataException("DANE SIĘ NIE ZGADZAJĄ w małym pliku!"); double mo = z.Elapsed.TotalSeconds; etap?.Invoke("małe pliki, odczyt");
                return string.Format("{0,-14}{1,7:0}  {2,7:0}  {3,7:0}  {4,7:0}    | {5,-9:0} {6,-9:0} | {7,-8:0.00} {8:0.00} s    | {9:0}%", nazwa, zap, odc, zap4, odc4, dz, dod, mz, mo, cpu) + (ram == null ? "" : "   (w RAM zajęte " + (ram() >> 20) + " MB)");
            }
            finally { try { Directory.Delete(kat, true); } catch (IOException) { } }
        }
    }
}
