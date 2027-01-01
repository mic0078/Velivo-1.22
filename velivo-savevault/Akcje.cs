using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace VelivoSaveVault
{
    // jedna pozycja listy w oknie: gra z kopią i / albo pilnowany folder
    sealed class Pozycja
    {
        public string Nazwa, Typ, Zrodlo, Baza; public int Plikow, Wersji, Czeka; public long Rozmiar, Historia; public DateTime Ostatnia, Dodana; public bool Pilnowana, JestZrodlo, Wlasny, Nowa, Pominieta, Powtorka; public Ocena.Wynik Ocena;
        public string Kopia => Path.Combine(Baza, "current");
        public string Starsze => Path.Combine(Baza, "history");
    }
    sealed class Plik { public string Rel, Pelna; public long Rozmiar; public DateTime Data; public int Wersji; }
    sealed class Paczka { public string Gra, Typ, Baza; public int Plikow; public long Rozmiar; public bool Jest; public Ocena.Wynik Ocena; }

    // czynności z okna: lista gier, dodawanie, usuwanie, przywracanie wybranych plików, paczka ZIP, przejęcie po Gaming Machine
    sealed partial class Silnik
    {
        // ---------- stary Gaming Machine (C:\Scripts): jego ustawienia i pamięć gier przechodzą raz, oryginały zostają ----------
        const string StaryFolder = @"C:\Scripts";
        internal volatile bool StaryDziala; internal volatile bool Przeszukane;
        void PrzejmijStare()
        {
            if (File.Exists(UserConfigFile) || !File.Exists(Path.Combine(StaryFolder, Path.GetFileName(UserConfigFile)))) return;
            try
            {
                FileX.EnsureDir(Dane);
                foreach (var p in new[] { ManifestFile, SeenFile, ChosenMarker, UserConfigFile }) { var z = Path.Combine(StaryFolder, Path.GetFileName(p)); if (File.Exists(z)) File.Copy(z, p, true); }   // ustawienia na końcu: ich brak = przejęcie jeszcze raz
                Log(Tr("Ustawienia i lista gier przejęte z Gaming Machine"), Waga.Dobrze);
            }
            catch (Exception ex) { Log(Tr("Nie udało się przejąć ustawień Gaming Machine: ") + ex.Message, Waga.Blad); }
        }
        // dwa programy nie mogą prowadzić tej samej kopii: dopóki stary działa z włączonym Save Vault, kopie robi on
        void SprawdzStary()
        {
            var l = Process.GetProcessesByName("GamingMachine"); bool jest = l.Length > 0; foreach (var p in l) p.Dispose();
            if (jest) jest = Json.Bool(Json.Get(Json.LoadObj(Path.Combine(StaryFolder, "gamingmachine.json")), "vault"), true);
            if (jest == StaryDziala) return;
            StaryDziala = jest; Log(jest ? Tr("Kopie robi teraz stary Gaming Machine – ten program czeka") : Tr("Stary Gaming Machine już nie robi kopii – przejmuję"), Waga.Uwaga);
            if (!jest) _lastFullSweepUtc = DateTime.UtcNow - TimeSpan.FromSeconds(PollEverySec);
            ekran.Stan();
        }

        // ---------- postęp pracy: okno czyta go samo kilka razy na sekundę, silnik na nie nie czeka ----------
        internal sealed class Praca { public string Rodzaj, Co, Nazwa, Plik; public int Nr, Ile, Plikow; public long Bajtow; public DateTime Od = DateTime.UtcNow; }
        internal volatile Praca Postep; internal readonly System.Collections.Concurrent.ConcurrentQueue<Pozycja> Gotowe = new System.Collections.Concurrent.ConcurrentQueue<Pozycja>();
        const int NajWpisow = 5;   // plików jednej gry w dzienniku - przy pierwszej kopii są ich tysiące, dalej sama liczba
        internal bool Szuka => _discoverRunning;
        // przerwij / wznów / zatrzymaj: sprawdzane między plikami i co 128 KB dużego pliku; niedokończony plik nie rusza kopii (plik tymczasowy znika)
        internal volatile bool Przerwane; volatile bool stop;
        internal volatile int Zostalo;   // gier po „Zatrzymaj”, do czasu wznowienia
        internal void Zatrzymaj() { if (Postep != null) stop = true; }
        void Sprawdz() { while (Przerwane && !stop && Started) Thread.Sleep(100); if (stop || !Started) throw new OperationCanceledException(Tr("Zatrzymane")); }
        void KoniecPracy() { Postep = null; Przerwane = false; stop = false; }
        void Przelej(Stream z, Stream d, bool licz) { var buf = new byte[1 << 17]; int n; while ((n = z.Read(buf, 0, buf.Length)) > 0) { Sprawdz(); d.Write(buf, 0, n); if (licz) Bajty(n); } }
        void Krok(string co, int nr, int ile, string nazwa) { Sprawdz(); var p = Postep; Postep = new Praca { Rodzaj = co, Co = co, Nr = nr, Ile = ile, Nazwa = nazwa, Plikow = p?.Rodzaj == co ? p.Plikow : 0, Bajtow = p?.Rodzaj == co ? p.Bajtow : 0, Od = p?.Od ?? DateTime.UtcNow }; }
        // samo porównywanie z kopią to jeszcze nie kopiowanie - napis zmienia się dopiero przy pierwszym zmienionym pliku gry
        void Kopiuje() { var p = Postep; if (p != null) p.Co = Tr("Kopiuję zapisy"); }
        void NazwaPliku(string n) { Sprawdz(); var p = Postep; if (p != null) p.Plik = n; }
        void PlikGotowy() { var p = Postep; if (p != null) p.Plikow++; }
        void Bajty(long n) { var p = Postep; if (p != null) p.Bajtow += n; }
        // gra skończona - wiersz na liście zmienia się od razu, bez czekania na resztę
        void GraGotowa(string baza, Src s) { if (!ekran.Widac) return; var p = new Pozycja { Nazwa = s.Game, Typ = s.Type, Zrodlo = s.Dir, Baza = baza, Pilnowana = true }; Policz(p); Gotowe.Enqueue(p); }

        // ---------- zgoda: które znalezione foldery kopiować ----------
        static string ZgodaFile => Path.Combine(Dane, "vault_zgoda.json");
        readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _zgoda = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>(); List<Src> _nowe = new List<Src>();
        static string Klucz(string d) => d.TrimEnd('\\').ToLowerInvariant();
        internal int NoweIle { get { lock (_lk) return _nowe.Count; } }
        void WczytajZgode() { var o = Json.LoadObj(ZgodaFile); if (o != null) foreach (var k in o.Keys) _zgoda[k] = true; }
        // zatwierdzony albo podfolder folderu, który użytkownik dodał jako „każdy podfolder osobno”
        bool Zgodny(string d) { if (_zgoda.ContainsKey(Klucz(d))) return true; lock (_lk) return GameRootDirs.Concat(WorkRootDirs).Concat(UserRootDirs).Any(r => FileX.PathEqualsOrUnder(d, r)); }
        void Zatwierdz(IEnumerable<string> foldery) { foreach (var d in foldery) _zgoda[Klucz(d)] = true; FileX.EnsureDir(Dane); Json.Save(ZgodaFile, _zgoda.Keys.ToDictionary(k => k, k => (object)true)); }
        internal List<Paczka> DoWyboru()
        {
            List<Src> l; lock (_lk) l = new List<Src>(_nowe);
            return l.Select(s => { var p = new Paczka { Gra = s.Game, Typ = s.Type, Baza = s.Dir, Jest = Directory.Exists(CurDir(s)), Ocena = s.Type == "game" ? ocena.Daj(s.Dir) : null }; long max = (s.Type == "game" ? MaxFileMB : MaxFileMBWork) * 1048576L; EnumSourceFiles(s.Dir, ExFor(s.Type), f => { if (f.Length <= max) { p.Plikow++; p.Rozmiar += f.Length; } }); return p; })
                .Where(p => p.Plikow > 0).OrderByDescending(p => p.Rozmiar).ToList();
        }
        // zaznaczone są kopiowane od teraz, odznaczone trafiają na listę pomijanych (Dodaj → pomijane) i nie wracają
        internal void Wybrane(List<Paczka> tak, List<Paczka> nie)
        {
            Enqueue(() =>
            {
                // uczą tylko poprawki: wybór inny niż podpowiedź
                foreach (var x in tak.Where(x => x.Ocena?.NieGra == true)) ocena.Ucz(x.Baza, true); foreach (var x in nie.Where(x => x.Ocena != null && !x.Ocena.NieGra)) ocena.Ucz(x.Baza, false);
                Zatwierdz(tak.Select(x => x.Baza)); if (nie.Count > 0) AddExclusion(nie.Select(x => x.Baza).ToArray());
                lock (_lk) { var t = new HashSet<string>(tak.Select(x => Klucz(x.Baza))); Sources.AddRange(_nowe.Where(s => t.Contains(Klucz(s.Dir)))); _nowe.Clear(); }
                Log(Tr("Kopiowane na Twoje życzenie: ") + tak.Count + " · " + Tr("pomijane: ") + nie.Count, Waga.Dobrze); BuildWatchers(); Zostalo = 0; SyncSaves(true); ekran.Odswiez();
            });
        }

        // ptaszek na głównej liście. Wybór zapisuje się od razu (nie czeka w kolejce za trwającą kopią), sama kopia idzie w tle; przy pomijaniu istniejąca kopia zostaje
        readonly List<Src> _pominiete = new List<Src>(); readonly HashSet<string> _reczne = new HashSet<string>();
        internal void Kopiowanie(List<Pozycja> l, bool on)
        {
            l = l.Where(p => p.Zrodlo != null && !p.Wlasny && (on ? !p.Pilnowana : !p.Pominieta)).ToList(); if (l.Count == 0) return; var f = new HashSet<string>(l.Select(p => Klucz(p.Zrodlo))); bool szukaj = false;
            if (on) { OdblokujFolder(l.Select(p => p.Zrodlo).ToArray()); Zatwierdz(l.Select(p => p.Zrodlo)); }
            else { lock (_lk) _reczne.UnionWith(GameExtraDirs.Concat(WorkExtraDirs).Concat(UserExtraDirs).Select(Klucz).Where(f.Contains)); AddExclusion(l.Select(p => p.Zrodlo).ToArray()); }
            lock (_lk)
            {
                if (on)
                {
                    var zKopia = l.Where(p => p.Plikow > 0).Select(p => new Src(p.Nazwa, p.Zrodlo, p.Typ));   // nazwa znana z istniejącej kopii
                    var znane = _nowe.Concat(_pominiete).Concat(zKopia).Where(s => f.Contains(Klucz(s.Dir))).GroupBy(s => Klucz(s.Dir)).Select(g => g.First()).ToList(); Sources.AddRange(znane.Where(s => !Sources.Any(x => Klucz(x.Dir) == Klucz(s.Dir)))); szukaj = znane.Count < l.Count;   // pominięte przed uruchomieniem programu: właściwą nazwę gry znajdzie przeszukanie
                    foreach (var k in f) { _dirtyDirs[k] = true; _dirtyAll.Add(k); }
                }
                else { _pominiete.AddRange(Sources.Concat(_nowe).Where(s => f.Contains(Klucz(s.Dir)))); Sources.RemoveAll(s => f.Contains(Klucz(s.Dir))); }
                _nowe.RemoveAll(s => f.Contains(Klucz(s.Dir))); if (on) _pominiete.RemoveAll(s => f.Contains(Klucz(s.Dir)));
            }
            // folder dodany kiedyś ręcznie (albo pominięty przed uruchomieniem programu) wraca na listę dodanych - samo przeszukanie mogłoby go nie znaleźć
            if (on) foreach (var p in l.Where(x => x.Pominieta)) { bool znany; lock (_lk) znany = !_reczne.Remove(Klucz(p.Zrodlo)) && Sources.Any(s => Klucz(s.Dir) == Klucz(p.Zrodlo)); if (!znany) AddToUserConfig(p.Zrodlo, p.Typ, false); }
            if (on && l.Count == 1 && l[0].Typ == "game") ocena.Ucz(l[0].Zrodlo, true);   // zaznaczenie wszystkiego naraz niczego nie uczy
            Log((on ? Tr("Kopiowane na Twoje życzenie: ") : Tr("Pomijane: ")) + (l.Count == 1 ? l[0].Nazwa : l.Count.ToString()), on ? Waga.Dobrze : Waga.Uwaga);
            Enqueue(() => { BuildWatchers(); if (szukaj) StartDiscovery(); else if (on) SyncSaves(false); ekran.Odswiez(); });
        }

        // ---------- lista w oknie (liczona poza wątkiem okna) ----------
        internal bool MiejsceWybrane => LocationChosen();
        internal bool KopieDostepne => Directory.Exists(Path.GetPathRoot(VaultRoot));
        internal List<KeyValuePair<string, string>> Braki { get { lock (_lk) return _braki.Concat(_odrzucone.Where(x => !ExcludedDirs.Any(e => FileX.PathEqualsOrUnder(x.Key, e)))).ToList(); } }
        // „SilentHill2\Saved” → „SilentHill2”: sam folder zapisów nie mówi, która to gra
        static string NazwaFolderu(string d)
        {
            var x = d.TrimEnd('\\'); while (InList(SaveDirNames, Path.GetFileName(x)) && Path.GetDirectoryName(x) is string g && !MiejsceOgolne(g)) x = g; return Path.GetFileName(x);
        }
        // pominięty folder wrócił na dysk albo zniknął (np. zapisy wgrane ręcznie): lista w oknie ma to pokazać
        int _pominietychNaDysku = -1;
        void SprawdzPominiete() { if (!ekran.Widac) return; string[] w; lock (_lk) w = ExcludedDirs.ToArray(); int n = w.Count(Directory.Exists), byl = _pominietychNaDysku; _pominietychNaDysku = n; if (byl >= 0 && n != byl) ekran.Odswiez(); }
        internal List<Pozycja> Lista()
        {
            List<Src> zr, nowe, pom; List<string> wykl, ukryte; lock (_lk) { zr = new List<Src>(Sources); nowe = new List<Src>(_nowe); pom = new List<Src>(_pominiete); wykl = new List<string>(ExcludedDirs); ukryte = new List<string>(UkryteDirs); }
            var l = new List<Pozycja>(); var mam = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in VaultGameFolders())
            {
                var p = new Pozycja { Nazwa = g.Game, Typ = g.Type, Zrodlo = g.Dir, Baza = g.Base };
                var s = zr.FirstOrDefault(x => x.Type == g.Type && FileX.SanitizeName(x.Game).Equals(g.Folder, StringComparison.OrdinalIgnoreCase)); if (s != null) { p.Pilnowana = true; p.Zrodlo = s.Dir; }
                else p.Nowa = nowe.Any(x => x.Type == g.Type && FileX.SanitizeName(x.Game).Equals(g.Folder, StringComparison.OrdinalIgnoreCase));
                p.Pominieta = !p.Pilnowana && !p.Nowa && p.Zrodlo != null && wykl.Any(x => FileX.PathEqualsOrUnder(p.Zrodlo, x)); mam.Add(g.Base); if (!p.Pilnowana && p.Zrodlo != null) p.Powtorka = zr.Any(x => Klucz(x.Dir) == Klucz(p.Zrodlo)); if (p.Powtorka) p.Nowa = p.Pominieta = false; Policz(p); if (p.Wlasny) p.Nowa = p.Pominieta = false; l.Add(p);
            }
            foreach (var s in zr) { var b = Path.GetDirectoryName(CurDir(s)); if (mam.Add(b)) { var p = new Pozycja { Nazwa = s.Game, Typ = s.Type, Zrodlo = s.Dir, Baza = b, Pilnowana = true }; Policz(p); l.Add(p); } }
            foreach (var s in nowe) { var b = Path.GetDirectoryName(CurDir(s)); if (mam.Add(b)) l.Add(new Pozycja { Nazwa = s.Game, Typ = s.Type, Zrodlo = s.Dir, Baza = b, Nowa = true, JestZrodlo = true, Dodana = DateTime.MaxValue }); }
            var jest = new HashSet<string>(l.Where(x => x.Zrodlo != null).Select(x => Klucz(x.Zrodlo)));
            foreach (var d in wykl) if (jest.Add(Klucz(d)) && !DaneVelivo(d) && Directory.Exists(d)) { var s = pom.FirstOrDefault(x => Klucz(x.Dir) == Klucz(d)) ?? new Src(NazwaFolderu(d), d, "game"); l.Add(new Pozycja { Nazwa = s.Game, Typ = s.Type, Zrodlo = d, Baza = Path.GetDirectoryName(CurDir(s)), Pominieta = true, JestZrodlo = true }); }
            foreach (var p in l) if (p.Typ == "game" && !p.Wlasny) p.Ocena = ocena.Daj(p.Zrodlo);
            return l.Where(x => (x.Plikow + x.Czeka > 0 || x.Nowa || x.Pominieta) && (x.Zrodlo == null || !ukryte.Any(u => FileX.PathEqualsOrUnder(x.Zrodlo, u)))).ToList();
        }
        // dane samych programów Velivo (klucze, ustawienia, rozmowy) to nie zapisy gry: nie wracają na miejsce ze starej kopii i nie da się ich stąd usunąć
        internal static bool DaneVelivo(string d) => d != null && FileX.PathEqualsOrUnder(d, Path.GetDirectoryName(Dane));
        void Policz(Pozycja p)
        {
            var kopia = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase); int n = p.Kopia.Length;
            if (Directory.Exists(p.Kopia)) FileX.Walk(p.Kopia, -1, f => { if (f.Name.EndsWith(".gsvtmp")) return; kopia[f.FullName.Substring(n).TrimStart('\\')] = f; p.Plikow++; p.Rozmiar += f.Length; if (f.LastWriteTime > p.Ostatnia) p.Ostatnia = f.LastWriteTime; }, null);
            if (p.Plikow > 0) { p.Wersji = 1; p.Dodana = Directory.GetCreationTime(p.Baza); }   // dodana = od kiedy ma kopię; znaleziona i niewybrana jest najświeższa
            if (Directory.Exists(p.Starsze))
            {
                var ile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                FileX.Walk(p.Starsze, -1, f => { p.Historia += f.Length; var k = Path.Combine(f.DirectoryName, BezStempla(f.Name)); ile.TryGetValue(k, out var x); ile[k] = x + 1; }, null);
                if (ile.Count > 0) p.Wersji = ile.Values.Max() + 1;
            }
            p.Wlasny = DaneVelivo(p.Zrodlo); p.JestZrodlo = p.Zrodlo != null && Directory.Exists(p.Zrodlo); if (!p.JestZrodlo || !p.Pilnowana) return;
            int m = p.Zrodlo.TrimEnd('\\').Length; long max = (p.Typ == "game" ? MaxFileMB : MaxFileMBWork) * 1048576L;
            EnumSourceFiles(p.Zrodlo, ExFor(p.Typ), f => { if (f.Length > max) return; if (!kopia.TryGetValue(f.FullName.Substring(m).TrimStart('\\'), out var k) || !TenSam(k, f)) p.Czeka++; });
        }
        // „AutoSave.dat.20261222_160500_123.bak” → „AutoSave.dat” (także .przed-przywroceniem i .przed-importem)
        static readonly Regex Stempel = new Regex(@"\.\d{8}_\d{6}_\d{3}(\.przed-(przywroceniem|importem))?\.bak$", RegexOptions.Compiled);
        static string BezStempla(string n) => Stempel.Replace(n, "");
        internal static List<Plik> Pliki(Pozycja p)
        {
            var l = new List<Plik>(); if (!Directory.Exists(p.Kopia)) return l; int n = p.Kopia.Length;
            FileX.Walk(p.Kopia, -1, f => { if (!f.Name.EndsWith(".gsvtmp")) l.Add(new Plik { Rel = f.FullName.Substring(n).TrimStart('\\'), Pelna = f.FullName, Rozmiar = f.Length, Data = f.LastWriteTime }); }, null);
            foreach (var x in l) x.Wersji = Wersje(p, x.Rel).Count + 1;
            return l.OrderByDescending(x => x.Data).ToList();
        }
        internal static List<FileInfo> Wersje(Pozycja p, string rel)
        {
            var d = Path.Combine(p.Starsze, Path.GetDirectoryName(rel) ?? ""); var nazwa = Path.GetFileName(rel);
            try { return Directory.Exists(d) ? new DirectoryInfo(d).GetFiles(nazwa + ".*.bak").Where(f => BezStempla(f.Name).Equals(nazwa, StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => f.LastWriteTime).ToList() : new List<FileInfo>(); } catch (Exception) { return new List<FileInfo>(); }
        }

        // ---------- kopia i przywracanie na życzenie ----------
        internal void KopiujWszystko() => Enqueue(() => { Zostalo = 0; SyncSaves(true); ekran.Odswiez(); });
        internal void Kopiuj(Pozycja p)
        {
            lock (_lk) { var k = p.Zrodlo.ToLowerInvariant().TrimEnd('\\'); _dirtyDirs[k] = true; _dirtyAll.Add(k); }
            Enqueue(() => { SyncSaves(false); ekran.Odswiez(); });
        }
        internal void PrzywrocWszystko() => Enqueue(InvokeRestoreEverything);
        // pliki: ścieżka w grze → skąd; obecny plik trafia najpierw do starszych wersji
        internal void Przywroc(Pozycja p, List<KeyValuePair<string, string>> pliki, string cel)
        {
            Enqueue(() =>
            {
                bool reka = Prywatne(cel); PrzygotujMiejsce(new[] { cel }); int ok = 0, zle = 0, nr = 0; foreach (var f in pliki) { Krok(Tr("Przywracam zapisy"), ++nr, pliki.Count, p.Nazwa); if (RestoreOneFile(f.Value, Path.Combine(cel, f.Key), p.Starsze, f.Key)) ok++; else zle++; }
                Postep = null;
                if (p.Zrodlo != null && !reka) { _fileSnapshot.Remove(p.Zrodlo.ToLowerInvariant()); MarkSeen(p.Zrodlo.ToLowerInvariant()); }
                Log(Tr(reka ? "Przygotowano do przeniesienia: " : "Przywrócono: ") + p.Nazwa + " · " + Tr("plików: ") + ok + " → " + Dokad(cel), zle == 0 ? Waga.Dobrze : Waga.Uwaga);
                if (reka && ok > 0) PokazPrzygotowane(); ekran.Komunikat(Tr("Przywracanie"), (ok > 0 ? reka ? Tr(JakPrzeniesc) : Tr("Przywrócone pliki: ") + ok : "") + (zle > 0 ? "\n" + Tr("Nie udało się (szczegóły w Dzienniku): ") + zle : "")); ekran.Odswiez();
            });
        }

        // ---------- dodawanie ----------
        // zapisy programu ze skrótu: foldery o podobnej nazwie z plikami zapisu
        internal List<string> SzukajZapisow(string exe)
        {
            string katalog = Path.GetDirectoryName(exe), produkt = ""; try { produkt = FileVersionInfo.GetVersionInfo(exe).ProductName ?? ""; } catch (Exception) { }
            string Same(string t) => Regex.Replace(t ?? "", "[^a-zA-Z0-9]", "").ToLowerInvariant();
            var slowa = new[] { Path.GetFileNameWithoutExtension(exe), Path.GetFileName(katalog), produkt }.Select(Same).Where(k => k.Length >= 3).Distinct().ToList();
            string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            HashSet<string> ext; lock (_lk) ext = new HashSet<string>(SaveFileExt, StringComparer.OrdinalIgnoreCase);
            var l = new List<string>();
            foreach (var r in new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Path.Combine(up, @"AppData\LocalLow"), docs, Path.Combine(docs, "My Games"), Path.Combine(up, "Saved Games"), katalog }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
                FileX.Walk(r, 2, null, d =>
                {
                    var n = Same(d.Name); if (n.Length < 3 || !slowa.Any(k => n.Contains(k) || k.Contains(n))) return;
                    bool jest = false; FileX.Walk(d.FullName, 3, f => { if (!jest) jest = ext.Contains(f.Extension) || Regex.IsMatch(Path.GetFileNameWithoutExtension(f.Name), "save|slot|profile|autosave", RegexOptions.IgnoreCase); }, null);
                    if (jest) l.Add(d.FullName);
                });
            return l.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        internal bool Objety(string d) { lock (_lk) return Sources.Any(s => FileX.PathEqualsOrUnder(d, s.Dir) || FileX.PathEqualsOrUnder(s.Dir, d)); }
        internal bool Glowny(string d, string typ) { lock (_lk) return (typ == "user" ? UserRootDirs : typ == "work" ? WorkRootDirs : GameRootDirs).Contains(d, StringComparer.OrdinalIgnoreCase); }
        // glowny: każdy podfolder to osobna pozycja
        internal bool Dodaj(string folder, string typ, bool glowny)
        {
            OdblokujFolder(folder); if (!VaultEnabled[typ]) { VaultEnabled[typ] = true; Ustaw(typ == "work" ? "VaultWorkEnabled" : "VaultUserEnabled", true); }   // dodanie folderu włącza jego rodzaj
            if (!AddToUserConfig(folder, typ, glowny)) return false;
            var nowe = glowny ? FileX.SafeDirs(folder).ToList() : new List<string> { folder }; Zatwierdz(nowe);   // dodane ręcznie = zgoda
            lock (_lk)
            {
                if (glowny) { var l = typ == "user" ? UserRootDirs : typ == "work" ? WorkRootDirs : GameRootDirs; if (!l.Contains(folder, StringComparer.OrdinalIgnoreCase)) l.Add(folder); }
                foreach (var d in nowe) if (!Sources.Any(s => s.Dir.Equals(d, StringComparison.OrdinalIgnoreCase))) Sources.Add(new Src(Path.GetFileName(d.TrimEnd('\\')), d, typ));
            }
            Log(Tr("Dodano: ") + folder, Waga.Dobrze);
            Enqueue(() => { BuildWatchers(); StartDiscovery(); });   // po przeszukaniu (kilka sekund) pierwsza kopia robi się sama, pod właściwą nazwą
            return true;
        }
        // folder dodany ręcznie wraca, nawet gdy był kiedyś pomijany
        void OdblokujFolder(params string[] foldery)
        {
            var j = LoadCfgObj(); var l = Json.StrList(Json.Get(j, "ExcludedDirs")); int n = l.RemoveAll(x => foldery.Any(d => FileX.PathEqualsOrUnder(x, d) || FileX.PathEqualsOrUnder(d, x))); if (n == 0) return; var u = Json.StrList(Json.Get(j, "HiddenDirs")).Where(x => l.Contains(x, StringComparer.OrdinalIgnoreCase)).ToList(); j["HiddenDirs"] = u.ToArray();
            j["ExcludedDirs"] = l.ToArray(); SaveCfgObj(j); lock (_lk) { ExcludedDirs = l; UkryteDirs = u; }
        }
        internal static readonly string[] Listy = { "GameExtraDirs", "WorkExtraDirs", "UserExtraDirs", "GameRootDirs", "WorkRootDirs", "UserRootDirs", "ExcludedDirs" };
        internal List<KeyValuePair<string, string>> Reczne() { var j = LoadCfgObj(); return Listy.SelectMany(k => Json.StrList(Json.Get(j, k)).Select(d => new KeyValuePair<string, string>(k, d))).Where(x => x.Key != "GameExtraDirs" || Directory.Exists(x.Value)).ToList(); }
        internal void UsunZListy(string lista, string folder) { RemoveCfgEntry(lista, folder); if (lista == "ExcludedDirs") { RemoveCfgEntry("HiddenDirs", folder); ocena.Zapomnij(folder); } else CofnijZgode(folder); Enqueue(StartDiscovery); }
        internal void Pomijaj(string folder)
        {
            AddExclusion(folder); lock (_lk) { Sources.RemoveAll(x => FileX.PathEqualsOrUnder(x.Dir, folder)); _nowe.RemoveAll(x => FileX.PathEqualsOrUnder(x.Dir, folder)); }
            Log(Tr("Pomijany folder: ") + folder, Waga.Uwaga); Enqueue(() => { _fileSnapshot.Remove(folder.ToLowerInvariant()); BuildWatchers(); ekran.Odswiez(); });
        }
        internal void UstawMuzyke(bool on) { ProjektyMuzyczne = on; Ustaw("MusicProjects", on); Enqueue(BuildDawWatchers); }
        internal void Przeszukaj() { Przeszukane = false; Enqueue(StartDiscovery); ekran.Stan(); }

        // ---------- usuwanie: kopia i / albo zapisy w grze ----------
        // druga kopia tego samego folderu pod inną nazwą: jej usunięcie nie może zatrzymać kopiowania gry
        bool Powtorka(Pozycja p) { lock (_lk) return Sources.Any(s => Klucz(s.Dir) == Klucz(p.Zrodlo) && !Path.GetDirectoryName(CurDir(s)).Equals(p.Baza, StringComparison.OrdinalIgnoreCase)); }
        internal void Usun(Pozycja p, bool kopia, bool gra)
        {
            Enqueue(() =>
            {
                bool powtorka = kopia && p.Zrodlo != null && Powtorka(p); if (kopia && p.Zrodlo != null && !powtorka) { AddExclusion(p.Zrodlo); lock (_lk) { _pominiete.Add(new Src(p.Nazwa, p.Zrodlo, p.Typ)); Sources.RemoveAll(x => x.Dir.Equals(p.Zrodlo, StringComparison.OrdinalIgnoreCase)); _nowe.RemoveAll(x => x.Dir.Equals(p.Zrodlo, StringComparison.OrdinalIgnoreCase)); } }   // inaczej kopia wróciłaby po chwili
                if (kopia) { FileX.DeleteTree(p.Baza); Log(p.Nazwa + (Directory.Exists(p.Baza) ? Tr(": nie całą kopię dało się usunąć") : Tr(": kopia usunięta")), Waga.Uwaga); }
                if (gra && Prywatne(p.Zrodlo)) { Okna.Folder(p.Zrodlo); ekran.Komunikat(p.Nazwa, Tr("Wersja ze sklepu nie może usuwać plików w ukrytym folderze AppData. Otworzył się folder z zapisami gry. Możesz je tam usunąć.")); }
                else if (gra && p.Zrodlo != null) { FileX.DeleteTree(p.Zrodlo); Log(p.Nazwa + (Directory.Exists(p.Zrodlo) ? Tr(": nie wszystkie zapisy w grze dało się usunąć") : Tr(": zapisy w grze usunięte")), Waga.Uwaga); }
                if (p.Zrodlo != null) _fileSnapshot.Remove(p.Zrodlo.ToLowerInvariant());
                BuildWatchers(); ekran.Odswiez();
            });
        }

        // ---------- wykluczanie na stałe ----------
        // folder nie jest szukany, kopiowany ani pokazywany na liście; cofnięcie: Dodaj → „Usuń z listy” przy tym folderze
        internal void Wyklucz(string folder, List<Pozycja> objete, bool usunKopie)
        {
            foreach (var p in objete.Where(x => x.Typ == "game")) ocena.Ucz(p.Zrodlo, false);
            Pomijaj(folder); var j = LoadCfgObj(); var l = Json.StrList(Json.Get(j, "HiddenDirs")); if (!l.Contains(folder, StringComparer.OrdinalIgnoreCase)) l.Add(folder); j["HiddenDirs"] = l.ToArray(); SaveCfgObj(j);
            lock (_lk) { UkryteDirs = l; _pominiete.RemoveAll(x => FileX.PathEqualsOrUnder(x.Dir, folder)); }
            CofnijZgode(folder); Enqueue(() => { if (usunKopie) foreach (var p in objete.Where(x => x.Plikow > 0)) { FileX.DeleteTree(p.Baza); Log(p.Nazwa + (Directory.Exists(p.Baza) ? Tr(": nie całą kopię dało się usunąć") : Tr(": kopia usunięta")), Waga.Uwaga); } ekran.Odswiez(); });
        }
        void CofnijZgode(string folder) { var l = _zgoda.Keys.Where(k => FileX.PathEqualsOrUnder(k, folder)).ToList(); if (l.Count == 0) return; foreach (var k in l) _zgoda.TryRemove(k, out _); Zatwierdz(new string[0]); }
        // folder wyżej, gdy to jeszcze ten sam program (nie AppData, Dokumenty, dysk ani folder ze wszystkimi grami)
        internal static string Nadrzedny(string d)
        {
            var g = Path.GetDirectoryName(d.TrimEnd('\\')); if (g == null || MiejsceOgolne(g)) return null; var n = Path.GetFileName(g); string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return InList(new[] { "My Games", "Saved Games", "common", "Games", "Gry", "GOG Games", "Epic Games", "Packages", "userdata", "Steam", "Documents", "Dokumenty", "VirtualStore" }, n) || FileX.PathEqualsOrUnder(up, g) || g.Equals(Path.Combine(up, "AppData"), StringComparison.OrdinalIgnoreCase) || g.Equals(Path.Combine(up, @"AppData\LocalLow"), StringComparison.OrdinalIgnoreCase) ? null : g;
        }

        // ---------- czy to w ogóle gra ----------
        internal readonly Ocena ocena = new Ocena(); List<KeyValuePair<string, string>> _odrzucone = new List<KeyValuePair<string, string>>();
        // każdy znaleziony folder dostaje ocenę; na listę nie trafiają tylko te, które na pewno nie są grą i nikt ich nie wybrał (są w „Czego brakuje?”)
        void Oceniaj(List<Src> src, HashSet<string> znane, List<string> recznie)
        {
            var zapisy = new HashSet<string>(StringComparer.OrdinalIgnoreCase); lock (_lk) zapisy.UnionWith(SaveFileExt); var nie = new List<KeyValuePair<string, string>>();
            foreach (var x in src.Where(x => x.Type == "game").ToList())
            {
                ocena.Zbadaj(x.Dir, x.Game, x.Game.Split(new[] { " - " }, StringSplitOptions.None).Concat(x.Dir.Split('\\')).Any(n => znane.Contains(SameZnaki(n))), zapisy); var o = ocena.Daj(x.Dir); if (!o.Pewne || Zgodny(x.Dir) || InList(recznie, x.Dir)) continue; src.Remove(x); nie.Add(new KeyValuePair<string, string>(x.Dir, o.Powod));
            }
            bool nowe; lock (_lk) { nowe = nie.Any(x => !_odrzucone.Any(y => y.Key == x.Key)); _odrzucone = nie; } if (nowe) Log(Tr("Pominięte, bo to nie gry: ") + string.Join(", ", nie.Select(x => x.Key)), Waga.Cicho);
        }

        // ---------- ustawienia ----------
        internal void Ustaw(string klucz, object v) { SetCfgValues(new Dictionary<string, object> { [klucz] = v }); }
        internal void ZmienMiejsce(string typ, string folder)
        {
            if (typ == "work") WorkVaultRoot = folder; else if (typ == "user") UserVaultRoot = folder; else VaultRoot = folder;
            Ustaw(typ == "work" ? "WorkVaultRoot" : typ == "user" ? "UserVaultRoot" : "VaultRoot", folder); Log(Tr("Miejsce kopii: ") + folder, Waga.Info); Enqueue(StartDiscovery);
        }
        internal void UstawMiejsce(string folder) { SaveVaultLocation(folder); StartDiscovery(); }
        // folder kopii (albo folder, w którym leżą) nie może być źródłem - kopia kopiowałaby samą siebie
        // Wersja ze sklepu: bez uprawnienia unvirtualizedResources (Microsoft go nie daje, 2026-12-31) Windows odłożyłby zapis z AppData do prywatnego folderu paczki, a gra by go nie zobaczyła.
        // Dlatego takie pliki czekają obok kopii w tym samym układzie folderów, a użytkownik sam przeciąga je w Eksploratorze
        internal static Func<bool> ZeSklepu = () => Velivo.StartZWindows.Spakowany;   // w próbach podstawiane
        static string Profil => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        internal static bool Prywatne(string p) => ZeSklepu() && p != null && FileX.PathEqualsOrUnder(p, Path.Combine(Profil, "AppData"));
        internal string Przygotowane => Path.Combine(Path.GetDirectoryName(VaultRoot.TrimEnd('\\')) ?? VaultRoot, "Velivo - zapisy do przeniesienia");
        string Dokad(string cel) => Prywatne(cel) ? Path.Combine(Przygotowane, cel.Substring(Profil.TrimEnd('\\').Length + 1)) : cel;
        void PrzygotujMiejsce(IEnumerable<string> cele) { if (cele.Any(Prywatne)) FileX.DeleteTree(Przygotowane); }   // stare przygotowane pliki nie mogą wrócić razem z nowymi
        const string JakPrzeniesc = "Część zapisów trzeba jeszcze przenieść. Wersja ze sklepu nie może sama włożyć ich do ukrytego folderu AppData.\n\n1. Zamknij grę.\n2. Otworzyły się dwa foldery. Z „Velivo - zapisy do przeniesienia” przeciągnij folder AppData do drugiego okna.\n3. Gdy Windows zapyta, wybierz „Zamień pliki w miejscu docelowym”.";
        void PokazPrzygotowane() { Okna.Folder(Profil); Okna.Folder(Przygotowane); }
        internal static bool WKopii(Silnik s, string d) => FileX.PathEqualsOrUnder(d, s.Przygotowane) || new[] { s.VaultRoot, s.WorkVaultRoot, s.UserVaultRoot }.Any(r => FileX.PathEqualsOrUnder(d, r) || FileX.PathEqualsOrUnder(r, d));
        internal static bool RamDysk(string folder) { var r = RamDrive.Letter(); return r != null && folder.StartsWith(r, StringComparison.OrdinalIgnoreCase); }
        internal static List<DriveInfo> Dyski() { var l = new List<DriveInfo>(); foreach (var d in DriveInfo.GetDrives()) try { if (d.IsReady && d.DriveType == DriveType.Fixed && !RamDysk(d.Name)) l.Add(d); } catch (Exception) { } return l; }

        // sam udział sieciowy (dwie części nazwy) i sam dysk nie mają folderu nadrzędnego
        static bool DrugaDostepna(string f) => Directory.Exists(f) || Directory.Exists(Path.GetDirectoryName(f.TrimEnd('\\')) ?? f);
        // null = można tam robić drugą kopię; inaczej powód słowami
        internal string ProbaDrugiej(string f)
        {
            if (!Regex.IsMatch(f, @"^([A-Za-z]:\\|\\\\[^\\]+\\[^\\]+)")) return Tr("Wpisz pełną ścieżkę, na przykład D:\\Kopia albo ") + @"\\komputer\folder"; if (RamDysk(f)) return Tr("To jest dysk w pamięci RAM. Jego zawartość znika po wyłączeniu komputera."); if (WKopii(this, f)) return Tr("Tu leży pierwsza kopia. Wybierz inne miejsce, najlepiej na innym dysku.");
            try { Directory.CreateDirectory(f); var p = Path.Combine(f, ".velivo-proba"); File.WriteAllText(p, ""); File.Delete(p); return null; }
            catch (Exception ex) { return Tr("W tym folderze nie da się zapisywać: ") + ex.Message + (f.StartsWith(@"\\") ? " " + Tr("Jeśli komputer wymaga hasła, otwórz najpierw ten folder w Eksploratorze i zaloguj się.") : ""); }
        }

        // druga kopia: tylko nowe i nowsze pliki, nic nie usuwa
        int SkopiujNowsze(string z, string cel)
        {
            int n = 0, m = z.TrimEnd('\\').Length; Exception blad = null;
            FileX.Walk(z, -1, f =>
            {
                if (blad != null && !Directory.Exists(cel)) return;   // drugi komputer zniknął w trakcie
                var d = new FileInfo(Path.Combine(cel, f.FullName.Substring(m).TrimStart('\\'))); if (f.Name.EndsWith(".gsvtmp") || (d.Exists && d.LastWriteTimeUtc.AddSeconds(2) >= f.LastWriteTimeUtc)) return;
                try { NazwaPliku(f.Name); Directory.CreateDirectory(d.DirectoryName); File.Copy(f.FullName, d.FullName, true); n++; Bajty(f.Length); PlikGotowy(); } catch (Exception ex) when (!(ex is OperationCanceledException)) { blad = ex; }
            }, null);
            if (blad != null) throw new IOException(blad.Message, blad);
            return n;
        }

        // ---------- paczka ZIP (ten sam układ co w Gaming Machine) ----------
        internal List<Paczka> DoPaczki() => new[] { (VaultRoot, "game"), (WorkVaultRoot, "work"), (UserVaultRoot, "user") }.Where(x => VaultEnabled[x.Item2]).SelectMany(x => Paczki(x.Item1, x.Item2)).ToList();
        static IEnumerable<Paczka> Paczki(string root, string typ)
        {
            foreach (var d in FileX.SafeDirs(root))
            {
                var c = Path.Combine(d, "current"); if (!Directory.Exists(c)) continue;
                var p = new Paczka { Gra = Path.GetFileName(d), Typ = typ, Baza = d }; FileX.Walk(c, -1, f => { p.Plikow++; p.Rozmiar += f.Length; }, null); yield return p;
            }
        }
        static readonly string[] Meta = { "_origin.json", "_ZRODLO.txt" };
        internal void ZapiszZip(List<Paczka> gry, string plik, bool starsze)
        {
            Enqueue(() =>
            {
                var tmp = plik + ".tmp";
                try
                {
                    int bledy = 0, nr = 0; var spis = new List<object>();
                    using (var fs = new FileStream(tmp, FileMode.Create)) using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                    {
                        foreach (var g in gry)
                        {
                            Krok(Tr("Zapisuję do ZIP"), ++nr, gry.Count, g.Gra); var pre = g.Typ + "/" + g.Gra + "/"; bledy += DodajFolder(zip, Path.Combine(g.Baza, "current"), pre + "current/"); if (starsze && Directory.Exists(Path.Combine(g.Baza, "history"))) bledy += DodajFolder(zip, Path.Combine(g.Baza, "history"), pre + "history/");
                            foreach (var m in Meta) if (File.Exists(Path.Combine(g.Baza, m))) zip.CreateEntryFromFile(Path.Combine(g.Baza, m), pre + m);
                            spis.Add(new Dictionary<string, object> { ["Game"] = g.Gra, ["Type"] = g.Typ, ["Files"] = g.Plikow });
                        }
                        using (var w = new StreamWriter(zip.CreateEntry("_vault_archive.json").Open(), FileX.Utf8Bom))
                            w.Write(Json.Serialize(new Dictionary<string, object> { ["Format"] = "GameSaveVault-Archive/1", ["Utworzono"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), ["Komputer"] = Environment.MachineName, ["ZHistoria"] = starsze, ["Gry"] = spis }));
                    }
                    Postep = null; File.Delete(plik); File.Move(tmp, plik); var roz = FileX.FormatSize(new FileInfo(plik).Length); Log("ZIP: " + plik + " · " + roz, bledy == 0 ? Waga.Dobrze : Waga.Uwaga);
                    ekran.Komunikat("ZIP", Tr("Zapisane gry: ") + gry.Count + " · " + roz + "\n" + plik + (bledy > 0 ? "\n" + Tr("Plików, których nie dało się odczytać: ") + bledy : ""));
                }
                catch (OperationCanceledException) { File.Delete(tmp); throw; }
                catch (Exception ex) { Postep = null; try { File.Delete(tmp); } catch (Exception) { } Log("ZIP: " + ex.Message, Waga.Blad); ekran.Komunikat("ZIP", Tr("Nie udało się zapisać: ") + ex.Message); }
            });
        }
        int DodajFolder(ZipArchive zip, string dir, string pre)
        {
            int zle = 0, n = dir.TrimEnd('\\').Length;
            FileX.Walk(dir, -1, f =>
            {
                try { using (var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { var e = zip.CreateEntry(pre + f.FullName.Substring(n).TrimStart('\\').Replace('\\', '/')); e.LastWriteTime = f.LastWriteTime; using (var es = e.Open()) { NazwaPliku(f.Name); Przelej(fs, es, true); } PlikGotowy(); } }
                catch (IOException) { zle++; } catch (UnauthorizedAccessException) { zle++; }
            }, null);
            return zle;
        }
        // rozpakowanie do folderu tymczasowego; null - to nie jest paczka Save Vault
        internal List<Paczka> OtworzZip(string plik, string tmp)
        {
            ZipFile.ExtractToDirectory(plik, tmp); if (!File.Exists(Path.Combine(tmp, "_vault_archive.json"))) return null;
            var l = new[] { "game", "work", "user" }.SelectMany(t => Paczki(Path.Combine(tmp, t), t)).ToList(); foreach (var p in l) p.Jest = Directory.Exists(Path.Combine(RootForType(p.Typ), p.Gra, "current")); return l;
        }
        internal void WczytajZip(List<Paczka> gry, string tmp)
        {
            Enqueue(() =>
            {
                int zle = 0, nr = 0;
                try
                {
                    foreach (var g in gry)
                    {
                        Krok(Tr("Wczytuję z ZIP"), ++nr, gry.Count, g.Gra);
                        var b = Path.Combine(RootForType(g.Typ), g.Gra);
                        foreach (var cz in new[] { "current", "history" })
                        {
                            var z = Path.Combine(g.Baza, cz); if (!Directory.Exists(z)) continue; int n = z.Length;
                            FileX.Walk(z, -1, f =>
                            {
                                var rel = f.FullName.Substring(n).TrimStart('\\'); var d = Path.Combine(b, cz, rel);
                                try
                                {
                                    Directory.CreateDirectory(Path.GetDirectoryName(d));
                                    if (File.Exists(d)) { if (cz == "history") return; var h = Path.Combine(b, "history", rel + "." + File.GetLastWriteTime(d).ToString("yyyyMMdd_HHmmss_fff") + ".przed-importem.bak"); Directory.CreateDirectory(Path.GetDirectoryName(h)); File.Copy(d, h, true); }
                                    NazwaPliku(f.Name); File.Copy(f.FullName, d, true); Bajty(f.Length); PlikGotowy();
                                }
                                catch (Exception ex) when (!(ex is OperationCanceledException)) { zle++; Log("ZIP: " + rel + " – " + ex.Message, Waga.Blad); }
                            }, null);
                        }
                        foreach (var m in Meta) { var z = Path.Combine(g.Baza, m); if (File.Exists(z) && !File.Exists(Path.Combine(b, m))) File.Copy(z, Path.Combine(b, m)); }
                    }
                }
                catch (Exception ex) when (!(ex is OperationCanceledException)) { zle++; Log("ZIP: " + ex.Message, Waga.Blad); }
                finally { Postep = null; FileX.DeleteTree(tmp); }
                ekran.Komunikat("ZIP", Tr("Wczytane gry: ") + gry.Count + (zle > 0 ? "\n" + Tr("Nie udało się (szczegóły w Dzienniku): ") + zle : "") + "\n" + Tr("Są w kopii. Żeby wróciły do gier, wybierz grę i kliknij Przywróć.")); ekran.Odswiez();
            });
        }
    }
}
