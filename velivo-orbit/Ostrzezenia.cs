using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // ⚠ co się dzieje z komputerem (zatwierdzone 2026-12-27): mało miejsca, słaba bateria, podłączony dysk, brak internetu, program nie odpowiada, pobrany plik, nowe zdjęcie dnia. Każde raz; czerwone znika samo, gdy kłopot minie
    static class Komputerowe
    {
        [DllImport("kernel32.dll")] internal static extern uint GetLogicalDrives();
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint dostep, uint dzielenie, IntPtr b, uint jak, uint fl, IntPtr w);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint kod, int[] we, int ileWe, byte[] wy, int ileWy, out int zwrot, IntPtr o);
        [StructLayout(LayoutKind.Sequential)] struct Zasilanie { public byte Siec, Bateria, Procent, Oszczedza; public int Zycie, Cale; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Zasilanie z);
        internal sealed class Dysk { internal string L, Nazwa; internal long Wolne, Razem; }

        // podstawiane w próbach
        internal static Func<uint> Litery = GetLogicalDrives; internal static Func<IntPtr, bool> Wisi = IsHungAppWindow;
        // ile procesora zużył dotąd program tego okna, w sekundach; null = Windows nie mówi (gra z ochroną, program administratora)
        internal static Func<IntPtr, double?> CzasPracy = h => { try { using (var p = Process.GetProcessById(Win.Pid(h))) return p.TotalProcessorTime.TotalSeconds; } catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { return null; } };
        internal static Func<string, Dysk> Przenosny = CzytajPrzenosny; internal static Func<List<Dysk>> Stale = CzytajStale; internal static Func<(int proc, bool prad, int minut)> Prad = CzytajPrad;
        static (int, bool, int) CzytajPrad() => GetSystemPowerStatus(out var z) && (z.Bateria & 128) == 0 && z.Bateria != 255 && z.Procent <= 100 ? (z.Procent, z.Siec == 1, z.Zycie > 0 ? z.Zycie / 60 : -1) : (-1, true, -1);
        static Dysk Czytaj(DriveInfo d) { try { return d.IsReady ? new Dysk { L = d.Name.Substring(0, 2), Nazwa = d.VolumeLabel ?? "", Wolne = d.AvailableFreeSpace, Razem = d.TotalSize } : null; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; } }
        // pendrive, karta albo dysk na USB; zwykłe dyski, sieciowe i RAM-dysk się nie liczą
        static Dysk CzytajPrzenosny(string l)
        {
            var d = new DriveInfo(l); if (d.DriveType != DriveType.Removable && !(d.DriveType == DriveType.Fixed && Usb(l))) return null; for (int i = 0; i < 6; i++) { var x = Czytaj(d); if (x != null) return x; Thread.Sleep(700); } return null;   // świeżo podłączony potrzebuje chwili
        }
        static bool Usb(string l) { using (var h = CreateFile(@"\\.\" + l, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { var b = new byte[1024]; return !h.IsInvalid && DeviceIoControl(h, 0x2D1400, new[] { 0, 0, 0 }, 12, b, b.Length, out _, IntPtr.Zero) && BitConverter.ToInt32(b, 28) == 7; } }
        static List<Dysk> CzytajStale() => DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).Select(Czytaj).Where(d => d != null).ToList();
        // małe dyski (RAM-dysk, partycje odzyskiwania) bywają pełne celowo
        internal static long Prog(Dysk d) => d.Razem < 32L << 30 ? 0 : Math.Min(d.Razem / 20, 20L << 30);
    }

    sealed partial class Okno
    {
        const string ZDysk = "M4,6 H20 V18 H4 Z M7,15 H7.1 M10,15 H14", ZBateria = "M2.5,7.5 H18.5 V16.5 H2.5 Z M21.4,10.6 V13.4 M5,10 V14", ZUsb = "M12,21 V4 M9,7 L12,3 L15,7 M12,17 L6,13 V10 M12,14 L18,11 V8", ZBezSieci = "M2.5,9.5 C8,4 16,4 21.5,9.5 M5.5,13 C9.5,9.5 14.5,9.5 18.5,13 M9,16.5 C11,15 13,15 15,16.5 M12,20 V20.1 M4,20.5 L20,3.5", ZWisi = "M5,5 H19 V19 H5 Z M9,9 L15,15 M15,9 L9,15", ZPtaszek = "M5,13 L10,18 L19,7", ZPobrane = "M12,4 V15 M7,10.5 L12,15.5 L17,10.5 M5,20 H19", ZObraz = "M4,5 H20 V19 H4 Z M4,16 L9,11 L13,15 L16,12 L20,16 M9,8.5 V8.6";
        const uint CzerO = 0xFFFF6B81; DispatcherTimer ostrzega; FileSystemWatcher pobrane; int tykO; readonly HashSet<string> trwaO = new HashSet<string>(); uint liteyByly; readonly Dictionary<string, string> usb = new Dictionary<string, string>(); readonly Dictionary<IntPtr, int> wisi = new Dictionary<IntPtr, int>(); DateTime? bezSieciOd; bool bezSieciPodane; readonly DateTime startO = DateTime.Now; internal static int SekundBezSieci = 12;

        internal void PrzelaczOstrzezenia() { U.Ostrzezenia = !U.Ostrzezenia; Zapisz(); if (U.Ostrzezenia) StartOstrzezen(); else KoniecOstrzezen(); }
        void StartOstrzezen()
        {
            if (!U.Ostrzezenia || ostrzega != null) return; liteyByly = Komputerowe.Litery(); ThreadPool.QueueUserWorkItem(_ => { var l = LiteryZ(liteyByly).Where(x => { try { return Komputerowe.Przenosny(x) != null; } catch (Exception ex) { Dziennik.Blad(ex, "dyski"); return false; } }).ToList(); Dispatcher.BeginInvoke(new Action(() => { foreach (var x in l) usb[x] = x; })); });
            ostrzega = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) }; ostrzega.Tick += Dziennik.Pewnie(Ostrzegaj); ostrzega.Start(); PilnujPobranych(); DzienKosmosu.Swieze = z => Dispatcher.BeginInvoke(new Action(() => NoweZdjecieDnia(z.T[0])));
        }
        internal void KoniecOstrzezen() { ostrzega?.Stop(); ostrzega = null; pobrane?.Dispose(); pobrane = null; foreach (var k in trwaO.ToList()) Minelo(k); wisi.Clear(); pracowalo.Clear(); bezSieciOd = null; bezSieciPodane = false; }
        static IEnumerable<string> LiteryZ(uint m) => Enumerable.Range(0, 26).Where(i => (m >> i & 1) != 0).Select(i => (char)('A' + i) + ":");
        // klucz: to samo ostrzeżenie nie powtarza się, dopóki trwa
        internal void Ostrzez(string klucz, Meldunki r, string znak, uint barwa, string tytul, string opis, string guzik = null, Action a = null)
        {
            if (klucz != null && !trwaO.Add(klucz)) return; var p = new Powiadomienie { Program = "Orbit", Tytul = tytul, Tresc = opis, Znak = znak, Barwa = barwa, Guzik = guzik, A = a, Czas = DateTime.Now, Nowe = true, Klucz = klucz }; DoSkrzynki(p); SkrzynkaZmieniona();
            Melduj(r, tytul, opis, guzik == null ? null : Tr(guzik), a == null ? (Action)null : () => { Przeczytane(p); a(); }, PanelWindows.Obraz(znak, barwa), klucz);
        }
        // kłopot minął: meldunek odjeżdża sam, a na liście zostaje ślad
        internal void Minelo(string klucz) { if (!trwaO.Remove(klucz)) return; BezMeldunku(klucz); foreach (var p in Skrzynka.Where(x => x.Klucz == klucz)) { p.Nowe = false; p.Klucz = null; p.A = null; } SkrzynkaZmieniona(); }

        internal void Ostrzegaj()
        {
            tykO++; Podlaczone(); Bateria(); Internet(); if (tykO % 2 == 0) Wiszace(); if (tykO == 10 || tykO % 100 == 0) ThreadPool.QueueUserWorkItem(_ => { try { var l = Komputerowe.Stale(); Dispatcher.BeginInvoke(new Action(() => MaloMiejsca(l))); } catch (Exception ex) { Dziennik.Blad(ex, "miejsce na dysku"); } });
        }
        internal void MaloMiejsca(List<Komputerowe.Dysk> l)
        {
            if (ostrzega == null) return; foreach (var d in l) { long prog = Komputerowe.Prog(d); var k = "miejsce:" + d.L; if (d.Wolne < prog) { var li = d.L; bool sys = Environment.SystemDirectory.StartsWith(li, StringComparison.OrdinalIgnoreCase); Ostrzez(k, Meldunki.Blad, ZDysk, CzerO, Tr("Mało miejsca na dysku ") + li, Tr("Zostało ") + KoszWindows.Rozmiar(d.Wolne) + Tr(" z ") + KoszWindows.Rozmiar(d.Razem), sys ? "Zwolnij miejsce" : "Pokaż", sys ? (Action)(() => Strona("storagesense")) : () => OtworzZarzadce(li + "\\")); } else if (d.Wolne > prog * 3 / 2) Minelo(k); }
        }
        void Podlaczone()
        {
            uint m = Komputerowe.Litery(); if (m == liteyByly) return; uint nowe = m & ~liteyByly, znikly = liteyByly & ~m; liteyByly = m;
            foreach (var l in LiteryZ(znikly)) if (usb.TryGetValue(l, out var n)) { usb.Remove(l); Minelo("usb:" + l); Minelo("miejsce:" + l); Ostrzez(null, Meldunki.Nowe, ZUsb, Zol, Tr("Odłączono: ") + n, ""); }
            foreach (var l in LiteryZ(nowe)) ThreadPool.QueueUserWorkItem(_ => { Komputerowe.Dysk d = null; try { d = Komputerowe.Przenosny(l); } catch (Exception ex) { Dziennik.Blad(ex, "nowy dysk"); } if (d == null) return; Dispatcher.BeginInvoke(new Action(() => { if (ostrzega == null) return; var n = d.Nazwa == "" ? l : d.Nazwa + " (" + l + ")"; usb[l] = n; Ostrzez("usb:" + l, Meldunki.Gotowe, ZUsb, Ziel, Tr("Podłączono: ") + n, Tr("Wolne ") + KoszWindows.Rozmiar(d.Wolne) + Tr(" z ") + KoszWindows.Rozmiar(d.Razem), "Otwórz", () => OtworzZarzadce(l + "\\")); })); });
        }
        void Bateria()
        {
            var (p, prad, min) = Komputerowe.Prad(); if (p < 0) return; if (prad || p > 25) { Minelo("bateria"); Minelo("bateria10"); return; } var ile = min > 0 ? Tr("Starczy na około ") + (min < 60 ? min + " min" : min / 60 + Tr(" godz. ") + min % 60 + " min") : Tr("Podłącz zasilacz, kiedy możesz");
            if (p <= 10) { Minelo("bateria"); Ostrzez("bateria10", Meldunki.Blad, ZBateria, CzerO, Tr("Bateria prawie pusta: ") + p + "%", min > 0 ? ile : Tr("Podłącz zasilacz teraz")); } else if (p <= 20 && !trwaO.Contains("bateria10")) Ostrzez("bateria", Meldunki.Nowe, ZBateria, Zol, Tr("Słaba bateria: ") + p + "%", ile, "Oszczędzaj", () => Strona("batterysaver"));
        }
        // krótkie zaniki (uśpienie, przełączenie sieci) nikogo nie obchodzą
        internal static Func<bool> JestSiec = () => Kacik.Internet != Kacik.Siec.Brak;
        void Internet()
        {
            if (JestSiec()) { if (bezSieciPodane) { int m = Math.Max(1, (int)Math.Round((DateTime.Now - bezSieciOd.Value).TotalMinutes)); Minelo("internet"); Ostrzez(null, Meldunki.Gotowe, ZPtaszek, Ziel, Tr("Internet wrócił"), Tr("Nie było go: ") + (m < 60 ? m + " min" : m / 60 + Tr(" godz. ") + m % 60 + " min")); } bezSieciOd = null; bezSieciPodane = false; return; }
            if (bezSieciOd == null) bezSieciOd = DateTime.Now; if (bezSieciPodane || (DateTime.Now - bezSieciOd.Value).TotalSeconds < SekundBezSieci) return; bezSieciPodane = true; Ostrzez("internet", Meldunki.Blad, ZBezSieci, CzerO, Tr("Nie ma internetu"), Tr("Od ") + bezSieciOd.Value.ToString("HH:mm"), "Sprawdź", () => OtworzTemat("Internet i sieć"));
        }
        // gra i program, który właśnie coś wczytuje, też nie odpowiadają Windows, a działają (właściciel 2026-12-28: „ale ona działała”): takie dostają 2 minuty, reszta pół
        readonly Dictionary<IntPtr, double?> pracowalo = new Dictionary<IntPtr, double?>();
        bool Wczytuje(IntPtr h, string prog) { pracowalo.TryGetValue(h, out var byl); var t = pracowalo[h] = Komputerowe.CzasPracy(h); return Gramy(RzeczProgramu(prog)) || t == null || byl != null && t - byl > 0.3; }
        void Wiszace()
        {
            var okna = Win.Dzialajace().SelectMany(x => x.Value.Select(h => (h, prog: x.Key))).Where(x => !x.prog.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)).ToList(); foreach (var h in wisi.Keys.ToList()) if (!Win.Istnieje(h) || !Komputerowe.Wisi(h)) { wisi.Remove(h); pracowalo.Remove(h); Minelo("wisi:" + h); }
            foreach (var (h, prog) in okna) if (Komputerowe.Wisi(h)) { wisi.TryGetValue(h, out int n); wisi[h] = ++n; bool wczytuje = Wczytuje(h, prog); if (n < (wczytuje ? 12 : 3) || trwaO.Contains("wisi:" + h)) continue; var na = RzeczProgramu(prog) is Rzecz r ? Krotka(r.Nazwa) : Path.GetFileNameWithoutExtension(prog); Ostrzez("wisi:" + h, Meldunki.Blad, ZWisi, CzerO, na + Tr(" nie odpowiada"), Tr("Poczekaj albo go zamknij"), "Zamknij", () => Pytanie(Tr("Zamknąć mimo to? Niezapisane rzeczy w tym programie przepadną."), Tr("Zamknij program"), () => Dobij(h, na))); }
        }
        void Dobij(IntPtr h, string nazwa)
        {
            if (!Win.Istnieje(h) || !Komputerowe.Wisi(h)) { Powiedz(nazwa + Tr(" znów odpowiada")); return; } int pid = Win.Pid(h); ThreadPool.QueueUserWorkItem(_ => { string b = null; try { using (var p = Process.GetProcessById(pid)) p.Kill(); } catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { } catch (System.ComponentModel.Win32Exception ex) { b = ex.Message; } Dispatcher.BeginInvoke(new Action(() => Powiedz(b == null ? nazwa + Tr(": zamknięty") : Tr("Nie udało się zamknąć: ") + b))); });
        }

        // przeglądarka pobiera do pliku z własną końcówką, a po skończeniu zmienia nazwę
        static readonly string[] _wTrakcie = { ".crdownload", ".part", ".opdownload", ".partial", ".download" }; internal static string FolderPobranych = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        void PilnujPobranych()
        {
            try
            {
                if (!Directory.Exists(FolderPobranych)) return; pobrane = new FileSystemWatcher(FolderPobranych) { NotifyFilter = NotifyFilters.FileName }; pobrane.Renamed += (s, e) =>
                {
                    bool W(string n) => _wTrakcie.Any(k => n.EndsWith(k, StringComparison.OrdinalIgnoreCase)); if (e.OldName == null || e.Name == null || !W(e.OldName) || W(e.Name)) return; long ile = -1; try { ile = new FileInfo(e.FullPath).Length; } catch (IOException) { }
                    Dispatcher.BeginInvoke(new Action(() => { if (ostrzega != null) Ostrzez(null, Meldunki.Gotowe, ZPobrane, Ziel, Tr("Pobrano: ") + Path.GetFileName(e.FullPath), ile < 0 ? "" : KoszWindows.Rozmiar(ile), "Pokaż", () => PokazWZarzadcy(FolderPobranych, e.FullPath)); }));
                };
                pobrane.Error += (s, e) => Dziennik.Blad(e.GetException(), "pobrane"); pobrane.EnableRaisingEvents = true;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pobrane"); }
        }
        internal void NoweZdjecieDnia(string tytul) { if (ostrzega != null && U.Nowosci) Ostrzez(null, Meldunki.Nowe, ZObraz, Zol, Tr("Nowe zdjęcie dnia"), tytul, "Pokaż", OtworzZdjecieDnia); }
    }
}
