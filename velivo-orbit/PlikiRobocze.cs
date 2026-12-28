using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using static Velivo.Jezyk;

namespace VelivoOrbit
{
    // 💾 pliki robocze tam, gdzie wskaże użytkownik, na przykład na RAM-dysku (właściciel 2026-12-27: „by użytkownik w orbit sam wskazywał miejsce, gdzie ma trzymać swoje pliki tymczasowe”).
    // Pracuje stamtąd wszystko, co Orbit czyta z dysku w trakcie: obrazki ikon, zdjęcia dnia oraz kopie własnej muzyki i teł. Ustawienia i ulubione Orbit trzyma cały czas w pamięci, a każdą zmianę od razu zapisuje w zwykłym folderze, więc zanik prądu niczego nie zabiera.
    // RAM-dysk bywa pusty po włączeniu komputera i pojawia się później niż Orbit, dlatego: miejsce sprawdza osobny wątek, do tego czasu wszystko idzie ze zwykłego folderu, a ikony, muzyka i tła mają swoje oryginały na zwykłym dysku i same wracają. Wybór należy do komputera, więc nie wchodzi do zapisanych ustawień
    static class PlikiRobocze
    {
        internal const string Nazwa = "Velivo Orbit"; internal static string Plik = Path.Combine(Dziennik.Folder, "robocze.txt"); internal static int Co = 5000;
        static readonly object _kl = new object(); static volatile string folder; static string wybrane; static Timer zegar;
        // null = zwykły folder
        internal static string Folder => folder; internal static string Wybrane { get { lock (_kl) return wybrane; } }
        internal static void Start() { try { if (File.Exists(Plik)) lock (_kl) wybrane = File.ReadAllText(Plik, Encoding.UTF8).Trim(); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pliki robocze"); } Czekaj(0); }
        static void Czekaj(int za) { lock (_kl) { if (string.IsNullOrEmpty(wybrane)) return; if (zegar == null) zegar = new Timer(_ => Szukaj(), null, Timeout.Infinite, Timeout.Infinite); zegar.Change(za, Timeout.Infinite); } }
        static void Szukaj()
        {
            string w1 = Wybrane; if (string.IsNullOrEmpty(w1) || folder != null) return; string f = Gotowe(w1, out _); if (f == null) { Czekaj(Co); return; }
            lock (_kl) { if (wybrane != w1) return; folder = f; } Dopelnij(Path.Combine(Dziennik.Folder, "dzien"));
        }
        // folder gotowy do pisania albo null i powód
        static string Gotowe(string w1, out string blad)
        {
            blad = null; try { if (!Directory.Exists(w1)) { blad = Tr("Tego miejsca teraz nie ma"); return null; } var f = Path.Combine(w1, Nazwa); Directory.CreateDirectory(Path.Combine(f, "ikony")); var p = Path.Combine(f, "proba.tmp"); File.WriteAllText(p, "x"); File.Delete(p); return f; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { blad = ex.Message; return null; }
        }
        // odłączony albo pełny dysk: dalej ze zwykłego folderu, a po chwili nowa próba
        internal static bool Zawiodl() { if (folder == null) return false; folder = null; Czekaj(Co); return true; }
        // własna muzyka i tła: szybka kopia, gdy jest cała i świeża, inaczej oryginał
        internal static string Szybki(string p)
        {
            var f = folder; if (f == null || string.IsNullOrEmpty(p)) return p; foreach (var skad in new[] { WlasnePliki.Muzyka, WlasnePliki.Tla }) if (WlasnePliki.Nasz(p, skad)) { var k = Path.Combine(f, Path.GetFileName(skad), Path.GetFileName(p)); if (TaSama(p, k)) return k; Dopelnij(); return p; } return p;
        }
        static bool TaSama(string p, string k) { try { var a = new FileInfo(p); var b = new FileInfo(k); return a.Exists && b.Exists && a.Length == b.Length && Math.Abs((a.LastWriteTimeUtc - b.LastWriteTimeUtc).TotalSeconds) < 3; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { return false; } }
        // ---------- ciche kopiowanie ----------
        // właściciel 2026-12-27: „niech robi w tle po cichu bez przeciążenia kompa”, „zupełnie nie będzie miało wpływu na system i na orbit”. Osobny wątek w trybie tła Windows (najniższe pierwszeństwo procesora, dysku i pamięci), po kawałku z przerwami, najwyżej ok. 15 MB na sekundę; po starcie Orbita czeka pół minuty, a przy otwieraniu programu, grze i pełnym ekranie stoi
        const int Kawalek = 256 << 10; internal static int Przerwa = 16, PoStarcie = 30000; static int kopiuje, jeszcze; static readonly int start = Environment.TickCount; internal static Func<bool> Zajete = () => Okno.Laduje || Przestrzen.CudzyPelnyEkran() || ZProcesorem.Gra;
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread(); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr w, int p);
        static void Dopelnij(string przenies = null)
        {
            Volatile.Write(ref jeszcze, 1); if (Interlocked.CompareExchange(ref kopiuje, 1, 0) != 0) return;
            new Thread(() =>
            {
                Thread.BeginThreadAffinity(); try
                {
                    SetThreadPriority(GetCurrentThread(), 0x10000); int czekaj = PoStarcie - unchecked(Environment.TickCount - start); if (czekaj > 0) Thread.Sleep(Math.Min(czekaj, PoStarcie)); if (przenies != null && folder is string f) { Spokoj(); Przenies(przenies, Path.Combine(f, "dzien")); }
                    while (Interlocked.Exchange(ref jeszcze, 0) != 0) Kopie();
                }
                catch (Exception ex) { Dziennik.Blad(ex, "pliki robocze"); } finally { Thread.EndThreadAffinity(); Volatile.Write(ref kopiuje, 0); }
            }) { IsBackground = true, Name = "Velivo-kopie", Priority = ThreadPriority.Lowest }.Start();
        }
        static void Spokoj() { while (Zajete()) Thread.Sleep(1000); }
        // to, czego brakuje; kopie skasowanych znikają. Zawsze zostaje wolne miejsce dla innych programów, więc duży film zostaje na zwykłym dysku
        static void Kopie()
        {
            var f = folder; if (f == null) return; foreach (var skad in new[] { WlasnePliki.Muzyka, WlasnePliki.Tla })
            {
                var d = Path.Combine(f, Path.GetFileName(skad)); if (Directory.Exists(d)) foreach (var k in Directory.GetFiles(d)) if (!File.Exists(Path.Combine(skad, Path.GetFileName(k)))) Skasuj(k); if (!Directory.Exists(skad)) continue; Directory.CreateDirectory(d);
                foreach (var p in Directory.GetFiles(skad))
                {
                    var k = Path.Combine(d, Path.GetFileName(p)); if (folder != f) return; if (p.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || TaSama(p, k)) continue; var dysk = new DriveInfo(Path.GetPathRoot(f)); if (dysk.AvailableFreeSpace - new FileInfo(p).Length < Math.Max(200L << 20, Math.Min(5L << 30, dysk.TotalSize / 5))) continue;
                    var t = k + ".tmp"; if (!Kopiuj(p, t, f)) { Skasuj(t); return; } File.SetLastWriteTimeUtc(t, File.GetLastWriteTimeUtc(p)); Skasuj(k); File.Move(t, k);
                }
            }
        }
        static bool Kopiuj(string p, string t, string f)
        {
            var b = new byte[Kawalek]; int n; using (var a = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1)) using (var c = new FileStream(t, FileMode.Create, FileAccess.Write, FileShare.None, 1)) while ((n = a.Read(b, 0, b.Length)) > 0) { c.Write(b, 0, n); Thread.Sleep(Przerwa); Spokoj(); if (folder != f) return false; } return true;
        }
        static void Skasuj(string p) { try { File.Delete(p); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } }   // właśnie gra
        // null = zwykłe miejsce. Zwraca powód, gdy się nie da; wołane poza oknem
        internal static string Zmien(string nowe)
        {
            string f = null; if (nowe != null && (f = Gotowe(nowe, out var blad)) == null) return blad; string stary; lock (_kl) { stary = folder; if (stary != null && f != null && stary.Equals(f, StringComparison.OrdinalIgnoreCase)) return null; }
            try { Directory.CreateDirectory(Dziennik.Folder); if (nowe == null) File.Delete(Plik); else File.WriteAllText(Plik, nowe, new UTF8Encoding(false)); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pliki robocze"); return ex.Message; }
            lock (_kl) { wybrane = nowe; folder = f; } Przenies(Path.Combine(stary ?? Dziennik.Folder, "dzien"), Path.Combine(f ?? Dziennik.Folder, "dzien")); if (stary != null) Sprzatnij(stary); Dopelnij(); return null;
        }
        // tylko nasze pliki; folder znika, gdy nic innego w nim nie ma
        static void Sprzatnij(string f)
        {
            try { foreach (var (p, wzor) in new[] { ("ikony", "*.png"), ("dzien", "*.jpg"), (@"dzien\galeria", "*.jpg"), ("dzien", "spis.json"), ("muzyka", "*"), ("tla", "*") }) { var d = Path.Combine(f, p); if (Directory.Exists(d)) foreach (var x in Directory.GetFiles(d, wzor)) Skasuj(x); } foreach (var d in new[] { Path.Combine(f, "ikony"), Path.Combine(f, "dzien"), Path.Combine(f, "muzyka"), Path.Combine(f, "tla"), f }) if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pliki robocze"); }
        }
        // nieprzeniesione zdjęcie pobierze się samo
        static void Przenies(string skad, string dokad)
        {
            try { Directory.CreateDirectory(dokad); if (!Directory.Exists(skad)) return; var l = new List<string>(Directory.GetFiles(skad, "*.jpg")); l.AddRange(Directory.GetFiles(skad, "spis.json")); foreach (var p in l) { File.Copy(p, Path.Combine(dokad, Path.GetFileName(p)), true); File.Delete(p); } }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Dziennik.Blad(ex, "pliki robocze"); }
        }
    }

    sealed partial class Okno
    {
        // przy plikach roboczych poza zwykłym miejscem: przed zamknięciem mówi, że zapisuje, i sprawdza, czy zapis naprawdę jest na dysku (właściciel 2026-12-27). Zamykany Windows nie czeka na nikogo, a zapis i tak jest po każdej zmianie
        bool zapisSprawdzony; internal bool KonczyWindows;
        bool ZapisPrzedKoncem()
        {
            if (zapisSprawdzony || KonczyWindows || string.IsNullOrEmpty(PlikiRobocze.Wybrane)) return true; bool ok = U.Zapisz() && U.NaDysku(); void Koniec() { zapisSprawdzony = true; Close(); }
            if (!ok) { Melduj(Meldunki.Blad, Tr("Ustawienia niezapisane"), Tr("Sprawdź miejsce na dysku"), Tr("Zamknij mimo to"), Koniec); return false; }
            Melduj(Meldunki.Gotowe, Tr("Ustawienia i ulubione zapisane"), Tr("Są w folderze Orbita, po włączeniu wrócą same")); var z = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) }; z.Tick += Dziennik.Pewnie(() => { z.Stop(); Koniec(); }); z.Start(); zapisSprawdzony = true; return false;
        }
        string StanRoboczych() { var w1 = PlikiRobocze.Wybrane; return string.IsNullOrEmpty(w1) ? Tr("zwykłe miejsce") : w1 + (PlikiRobocze.Folder == null ? " · " + Tr("czekam na dysk") : ""); }
        void MiejsceRoboczych()
        {
            bool nasze = string.IsNullOrEmpty(PlikiRobocze.Wybrane); void Ustaw(string gdzie) { Powiedz(Tr("Przenoszę pliki robocze…")); ThreadPool.QueueUserWorkItem(_ => { string b; try { b = PlikiRobocze.Zmien(gdzie); } catch (Exception ex) { Dziennik.Blad(ex, "pliki robocze"); b = ex.Message; } Dispatcher.BeginInvoke(new Action(() => { if (b == null) Melduj(Meldunki.Gotowe, Tr("Pliki robocze przeniesione"), StanRoboczych()); else Melduj(Meldunki.Blad, Tr("Nie da się tu trzymać plików roboczych"), b); if (w.T == Typ.Dostosuj) Rysuj(null, false); })); }); }
            void Wskaz() => Wejdz(new Widok { T = Typ.Folder, Tytul = Tr("Gdzie trzymać pliki robocze?"), Kazdy = true, Cel = true, Nowy = true, Tak = Tr("Trzymaj tutaj"), Wybor = f => { if (!f.Folder) return; while (droga.Count > 0 && w.Kazdy) w = droga.Pop(); Rysuj(null, true); Ustaw(f.Otworz); } }, null);
            // najpierw jasne wyjaśnienie, dopiero potem wybór (właściciel 2026-12-27)
            if (nasze) { Pytanie(Tr("Orbit może trzymać obrazki oraz kopie muzyki i teł na innym dysku. Warto, gdy jest szybszy, na przykład RAM-dysk.\nUstawienia i ulubione zostają bezpieczne w folderze Orbita. Gdy tamten dysk zniknie, nic nie przepadnie."), Tr("Wybierz miejsce"), Wskaz); return; }
            Wybierz(Tr("Gdzie trzymać pliki robocze?"), -1, new List<(string, Action)> { (Tr("Wróć do zwykłego miejsca"), () => Ustaw(null)), (Tr("Wskaż inny dysk albo folder"), Wskaz) }, "komputer", "pliki"); Zrobione(Tr("Teraz: ") + StanRoboczych());
        }
    }
}
