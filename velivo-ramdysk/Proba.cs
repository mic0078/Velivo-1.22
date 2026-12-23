using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using VelivoSaveVault;

namespace VelivoRamDysk
{
    // 🧪 PRÓBA (właściciel 2026-12-23): gra buduje shadery od zera w RAM albo, dla porównania, w pustym folderze na dysku. Na czas gry przekierowania pamięci shaderów prowadzą do pustych folderów;
    // po wyjściu z gry wracają na miejsce, a nowe shadery dochodzą do właściwego folderu. Możliwe bez restartu tylko dlatego, że shadery są już przekierowane. Steam pominięty (trzyma swój folder otwarty).
    // Stan zapisany PRZED przełączeniem: po zaniku prądu albo zamknięciu programu przekierowania cofa następne uruchomienie.
    sealed partial class Shadery
    {
        sealed class Zmiana { public string Link, Wlasciwy, Tymczasowy; public bool Niski; }
        static string PlikProby => Path.Combine(Ram.Dane, "shadery-proba.json"); static string PlikWynikow => Path.Combine(Ram.Dane, "shadery-proby.txt");
        volatile bool probaTrwa, probaStop; internal bool Proba => probaTrwa; internal void ProbaStop() => probaStop = true;
        // null = można; inaczej powód słowami
        internal string ProbaPowod()
        {
            if (Praca != null || !Gotowe) return Tr("Poczekaj, aż program skończy pracę ze shaderami."); if (plan.Count > 0) return Tr("Shadery czekają na ponowne uruchomienie komputera. Zrób je najpierw."); var l = DoProby(); if (l.Count == 0) return Tr("Najpierw przenieś shadery do wybranego folderu.");
            var brak = l.Where(c => doScalenia.ContainsKey(c.Sciezka)).Select(c => doScalenia[c.Sciezka].Substring(0, 2)).FirstOrDefault(); return brak == null ? null : Tr("Część shaderów czeka jeszcze na przeniesienie z dysku ") + brak + Tr(". Podłącz go i otwórz tę zakładkę ponownie.");
        }
        List<Cache> DoProby() => Lista.Where(c => c.Przeniesiony && !c.BrakCelu && c.Cel != null && !c.Nazwa.StartsWith("Steam")).ToList();

        static List<Zmiana> WczytajProbe() => (Json.StrList(Json.Get(Json.LoadObj(PlikProby), "foldery"))).Select(x => x.Split('|')).Where(x => x.Length == 4).Select(x => new Zmiana { Link = x[0], Wlasciwy = x[1], Tymczasowy = x[2], Niski = x[3] == "1" }).ToList();
        // przekierowania z powrotem na właściwe foldery, potem nowe shadery (bez nadpisywania istniejących); zwraca liczbę plików, których nie dało się przenieść, bo coś je jeszcze trzyma
        int CofnijProbe(bool czekaj)
        {
            var l = WczytajProbe(); if (l.Count == 0) return 0; int zostalo = 0;
            foreach (var z in l) { var cel = FileX.IsReparse(z.Link) ? Lacze.Cel(z.Link) : null; if (cel != null && cel.Equals(z.Wlasciwy, StringComparison.OrdinalIgnoreCase)) continue; if (cel != null) FileX.RemoveLink(z.Link); if (!FileX.IsReparse(z.Link) && !Lacze.Utworz(z.Link, z.Wlasciwy)) throw new IOException(Tr("Nie udało się przywrócić przekierowania: ") + z.Link); }
            foreach (var z in l.Where(x => Directory.Exists(x.Tymczasowy) && Directory.Exists(x.Wlasciwy)))
            {
                for (int i = 0; ; i++) { Scal(z.Tymczasowy, z.Wlasciwy); zostalo = Nieprzeniesione(z.Tymczasowy, z.Wlasciwy); if (zostalo == 0 || !czekaj || i >= 5) break; Thread.Sleep(3000); }
                if (zostalo > 0) Log(Tr("Pliki trzymane jeszcze przez inny program, gra zbuduje je od nowa: ") + zostalo, Waga.Uwaga); FileX.DeleteTree(z.Tymczasowy);
            }
            foreach (var g in l.Select(x => Path.GetDirectoryName(x.Tymczasowy)).Distinct()) try { if (Directory.Exists(g)) Directory.Delete(g); } catch (Exception) { }
            File.Delete(PlikProby); return zostalo;
        }
        // to, co gra miała już wcześniej (ten sam podfolder albo plik), Scal celowo pomija - tego nie liczę
        static int Nieprzeniesione(string z, string doo)
        {
            int n = 0; foreach (var d in FileX.SafeDirs(z)) if (!Directory.Exists(Path.Combine(doo, Path.GetFileName(d)))) FileX.Walk(d, -1, f => n++, null);
            var sa = new HashSet<string>(FileX.SafeFiles(doo).Select(Path.GetFileNameWithoutExtension), StringComparer.OrdinalIgnoreCase); return n + FileX.SafeFiles(z).Count(f => !sa.Contains(Path.GetFileNameWithoutExtension(f)));
        }
        internal void ProbaKoniecProgramu() { if (!probaTrwa) return; probaStop = true; lock (zamek) try { CofnijProbe(false); } catch (Exception ex) { log.Write(ex.Message); } }

        // folder całej gry: ponad „Binaries\Win64” i podobnymi; proces z tego folderu = gra działa (Steam często włącza ją drugi raz sam)
        static string FolderGry(string exe) { var d = Path.GetDirectoryName(exe); for (int i = 0; i < 4 && d != null && new[] { "win64", "win32", "wingdk", "x64", "x86", "binaries", "bin", "retail", "shipping" }.Contains(Path.GetFileName(d).ToLowerInvariant()); i++) d = Path.GetDirectoryName(d); return d; }
        static bool Dziala(string folder, string exe) { foreach (var p in Process.GetProcesses()) using (p) try { var s = Okna.Sciezka(p.Id); if (s != null && (s.Equals(exe, StringComparison.OrdinalIgnoreCase) || folder.Length > 3 && FileX.PathEqualsOrUnder(s, folder))) return true; } catch (Exception) { } return false; }

        // null = wynik w „wynik”; inaczej powód
        internal string ProbaStart(string exe, bool wRam, string ramdysk, out string wynik)
        {
            wynik = null; var folder = FolderGry(exe); List<Zmiana> l; if (Dziala(folder, exe)) return Tr("Ta gra już działa. Zamknij ją i spróbuj jeszcze raz.");
            lock (zamek)
            {
                if (ProbaPowod() is string p0) return p0; if (wRam && ramdysk == null) return Tr("Nie ma dysku w RAM"); var co = DoProby();
                string Baza(Cache c) => wRam ? ramdysk + "\\Velivo Shadery proba" : Path.Combine(Path.GetPathRoot(c.Cel), "Velivo Shadery proba"); foreach (var g in co.Select(Baza).Distinct()) { if (new DriveInfo(g.Substring(0, 1)).AvailableFreeSpace < 2L << 30) return Tr("Za mało miejsca na próbę, potrzeba 2 GB na dysku ") + g.Substring(0, 2); if (Directory.Exists(g)) FileX.DeleteTree(g); }
                l = co.Select(c => new Zmiana { Link = c.Sciezka, Wlasciwy = c.Cel, Tymczasowy = Path.Combine(Baza(c), c.Folder), Niski = c.Niski }).ToList(); FileX.EnsureDir(Ram.Dane);
                if (!Json.Save(PlikProby, new Dictionary<string, object> { ["foldery"] = l.Select(z => (object)(z.Link + "|" + z.Wlasciwy + "|" + z.Tymczasowy + "|" + (z.Niski ? "1" : "0"))).ToList() })) return Tr("nie da się zapisać ustawień programu");
                probaTrwa = true; probaStop = false;
                foreach (var z in l)
                {
                    Directory.CreateDirectory(z.Tymczasowy); if (z.Niski) Okna.Cicho("icacls.exe", "\"" + z.Tymczasowy + "\" /setintegritylevel (OI)(CI)L", 10000);
                    if (!FileX.RemoveLink(z.Link) || !Lacze.Utworz(z.Link, z.Tymczasowy)) { try { CofnijProbe(false); } finally { probaTrwa = false; } return Tr("Windows nie pozwolił przełączyć folderu: ") + z.Link; }
                }
            }
            try
            {
                var od = DateTime.UtcNow; Log(Tr("Próba shaderów: ") + Path.GetFileName(exe) + (wRam ? Tr(" – w RAM") : Tr(" – na dysku")), Waga.Info); Stan(Tr("Próba: czekam na grę")); Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })?.Dispose();
                var pom = new Pomiar(new[] { exe.Substring(0, 2), l[0].Wlasciwy.Substring(0, 2) }); var zegar = Stopwatch.StartNew(); double start = -1, ostatnio = 0; long byl = 0, najpierw = 0; var probki = new List<(double t, long razem, double cpu, double dysk)>();
                while (!probaStop)
                {
                    Thread.Sleep(1000); double t = zegar.Elapsed.TotalSeconds; bool gra = Dziala(folder, exe); if (gra) { if (start < 0) { start = t; pom.Czytaj(out _, out _); } ostatnio = t; } else if (start < 0) { if (t > 600) return Tr("Gra się nie uruchomiła w ciągu 10 minut. Wszystko wróciło na miejsce."); continue; } else if (t - ostatnio > 12) break; else continue;
                    long razem = 0; foreach (var z in l) FileX.Walk(z.Tymczasowy, -1, f => { try { razem += f.Length; } catch (IOException) { } }, null); if (probki.Count == 0) najpierw = razem; pom.Czytaj(out var cpu, out var dysk); probki.Add((t - start, razem, cpu, dysk));
                    if (razem / (1 << 20) != byl / (1 << 20)) { byl = razem; Stan(Tr("Próba trwa, nowe shadery: ") + K.Mb(razem)); }
                }
                if (start < 0) return Tr("Próba przerwana. Wszystko wróciło na miejsce."); wynik = Raport(Path.GetFileName(folder.Length > 3 ? folder : exe), wRam, probki, pom.Ile > 0, () => { Stan(Tr("Próba: sprawdzam, gdzie gra pisała")); return GdziePisala(folder, od, l.Select(z => z.Tymczasowy).ToList()); }); return null;
            }
            catch (Exception ex) { return ex.Message; }
            finally { Stan(Tr("Próba: przenoszę nowe shadery na miejsce")); lock (zamek) { try { CofnijProbe(true); } catch (Exception ex) { Log(ex.Message, Waga.Blad); } probaTrwa = false; Praca = null; } }
        }
        void Stan(string t) { if (Praca == t) return; Praca = t; ekran.Odswiez(); }

        // budowanie = sekundy, w których przybywało shaderów (co najmniej 256 KB); koniec = 95 % całości
        internal static string Raport(string gra, bool wRam, List<(double t, long razem, double cpu, double dysk)> p, bool jestDysk, Func<List<KeyValuePair<string, long>>> szukaj)
        {
            if (p.Count == 0) return Tr("Gra działała za krótko, żeby coś zmierzyć."); long calosc = p.Max(x => x.razem); if (calosc < 1 << 20) { var slady = szukaj(); return gra + (wRam ? Tr(" – w RAM") : Tr(" – na dysku")) + "\n" + Tr("Gra działała: ") + Math.Round(p.Last().t) + " s · " + Tr("nowe shadery sterownika: ") + K.Mb(calosc) + "\n" + (slady.Count == 0 ? Tr("Nie zapisała też nic większego u siebie. Może skończyć budowanie dopiero w trakcie gry.") : Tr("Zapisywała za to tutaj:") + "\n" + string.Join("\n", slady.Select(x => K.Mb(x.Value) + " · " + x.Key))); }
            double koniec = p.First(x => x.razem >= calosc * 0.95).t; var b = new List<(double cpu, double dysk)>(); for (int i = 1; i < p.Count; i++) if (p[i].razem - p[i - 1].razem >= 256 << 10) b.Add((p[i].cpu, p[i].dysk)); if (b.Count == 0) b.Add((p[0].cpu, p[0].dysk));
            double cpu = b.Average(x => x.cpu), dysk = b.Average(x => x.dysk); string L(double x) => Math.Round(x).ToString("0"); var w = gra + (wRam ? Tr(" – w RAM") : Tr(" – na dysku")) + "\n" + Tr("Nowe shadery: ") + K.Mb(calosc) + "\n" + Tr("Gotowe po: ") + L(koniec) + " s\n" + Tr("Podczas budowania procesor: ") + L(cpu) + "%" + (jestDysk ? Tr(", dysk: ") + L(dysk) + "%" : "") + "\n";
            return w + (jestDysk && dysk >= 70 && dysk > cpu ? Tr("Hamował głównie dysk.") : cpu >= 70 ? Tr("Hamował głównie procesor.") : Tr("Ani dysk, ani procesor nie były zajęte do końca."));
        }
        // poprzedni wynik tej samej gry w drugim trybie, żeby od razu porównać
        internal static string ZapiszWynik(string wynik, bool wRam)
        {
            var gra = wynik.Split('\n')[0]; string drugi = null; try { var inny = gra.Replace(wRam ? Tr(" – w RAM") : Tr(" – na dysku"), wRam ? Tr(" – na dysku") : Tr(" – w RAM")); if (inny != gra) drugi = (FileX.TryRead(PlikWynikow) ?? "").Split(new[] { "\r\n\r\n" }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault(x => x.Split('\n').Length > 1 && x.Split('\n')[1].Trim() == inny); File.AppendAllText(PlikWynikow, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n" + wynik.Replace("\n", "\r\n") + "\r\n\r\n"); } catch (Exception) { }
            return drugi == null ? null : string.Join("\n", drugi.Replace("\r", "").Split('\n').Skip(1));
        }

        internal static bool Zmierzone(string wynik) => wynik.Contains(Tr("Gotowe po: "));

        // gdzie gra pisała: pliki zapisane od jej uruchomienia w folderze gry i w miejscach, w których gry trzymają dane; same nazwy i rozmiary. Szukane tylko, gdy w pamięci shaderów nic nie przybyło
        static readonly HashSet<string> Obce = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "User Data", "Mozilla", "Opera Software", "Velivo", "Temp", "INetCache", "Windows Defender", "CrashDumps", "Package Cache", "USOShared", "ConnectedDevicesPlatform", "IndexedDB" };
        static List<KeyValuePair<string, long>> GdziePisala(string gra, DateTime od, List<string> pomin)
        {
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); var suma = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); var byly = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Idz(DirectoryInfo d, bool folderGry)
            {
                if (!byly.Add(d.FullName) || pomin.Contains(d.FullName, StringComparer.OrdinalIgnoreCase)) return; FileSystemInfo[] w; try { w = d.GetFileSystemInfos(); } catch (Exception) { return; }
                foreach (var x in w) if (x is DirectoryInfo p) { if ((p.Attributes & FileAttributes.ReparsePoint) == 0 && (folderGry || !Obce.Contains(p.Name))) Idz(p, folderGry); } else if (x.LastWriteTimeUtc >= od) { suma.TryGetValue(d.FullName, out var s); suma[d.FullName] = s + ((FileInfo)x).Length; }
            }
            if (gra.Length > 3) Idz(new DirectoryInfo(gra), true);
            foreach (var d in new[] { la, la + "Low", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games") }.Where(Directory.Exists)) Idz(new DirectoryInfo(d), false);
            long naj = suma.Count == 0 ? 0 : suma.Values.Max(); return suma.Where(x => x.Value >= 2 << 20 && x.Value >= naj / 20).OrderByDescending(x => x.Value).Take(4).ToList();
        }

        // zajętość procesora i dysków w procentach od poprzedniego odczytu; bez uprawnień administratora
        sealed class Pomiar
        {
            [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long wolny, out long jadro, out long uzytk);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string n, uint dostep, uint wspol, IntPtr sa, uint tryb, uint flagi, IntPtr wzor);
            [DllImport("kernel32.dll")] static extern bool DeviceIoControl(SafeFileHandle h, uint kod, IntPtr we, int weDl, byte[] wy, int wyDl, out int ile, IntPtr o);
            readonly string[] litery; readonly long[] w, r; long cw, cr; internal int Ile;
            internal Pomiar(IEnumerable<string> l) { litery = l.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(); w = new long[litery.Length]; r = new long[litery.Length]; Czytaj(out _, out _); }
            internal void Czytaj(out double cpu, out double dysk)
            {
                cpu = dysk = 0; if (GetSystemTimes(out var a, out var k, out var u)) { long dw = a - cw, dr = k + u - cr; cw = a; cr = k + u; if (dr > 0) cpu = Math.Max(0, Math.Min(100, 100.0 * (dr - dw) / dr)); }
                Ile = 0; for (int i = 0; i < litery.Length; i++)
                    using (var h = CreateFile(@"\\.\" + litery[i], 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                    {   // DISK_PERFORMANCE: bezczynność od 32. bajtu, czas odczytu od 56.
                        var b = new byte[128]; if (h.IsInvalid || !DeviceIoControl(h, 0x70020, IntPtr.Zero, 0, b, b.Length, out var n, IntPtr.Zero) || n < 64) continue; Ile++; long id = BitConverter.ToInt64(b, 32), cz = BitConverter.ToInt64(b, 56), di = id - w[i], dc = cz - r[i]; w[i] = id; r[i] = cz; if (dc > 0) dysk = Math.Max(dysk, Math.Max(0, Math.Min(100, 100.0 * (dc - di) / dc)));
                    }
            }
        }
    }
}
