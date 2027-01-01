using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace VelivoSaveVault
{
    enum Waga { Cicho, Info, Dobrze, Uwaga, Blad }

    // okno widziane z silnika: pytania blokuja watek roboczy (kopie stoja, dopoki uzytkownik nie odpowie)
    interface IEkran
    {
        void Odswiez();
        void Stan();
        bool Widac { get; }
        void Dziennik(string tekst, Waga w);
        string GdzieKopie(string propozycja);
        bool UsunacTezKopie(List<(string Gra, string Plik)> pliki);
        string Pytanie(string tytul, string opis, List<string> lista, string tak, string nie, string anuluj);   // Yes / No / Cancel
        void Komunikat(string tytul, string tekst);
    }

    sealed class Src
    {
        public string Game, Dir, Type;
        public Src(string g, string d, string t) { Game = g; Dir = d; Type = t ?? "game"; }
    }

    sealed class VaultGame
    {
        public string Game, Folder, Base, Cur, Hist, Dir, Type;
    }

    sealed class KnownRoot
    {
        public string Path, Mode, Prefix;
        public KnownRoot(string p, string m, string pre) { Path = p; Mode = m; Prefix = pre; }
    }

    sealed partial class Silnik
    {
        // 🎮 Save Vault: wykrywanie zapisow gier, kopia na biezaco, starsze wersje, usuniecia, przywracanie, projekty muzyczne.
        // Cala praca idzie jednym watkiem roboczym: kopia czeka na czas przywracania i pytan bez osobnych flag.
        // ------------------------------------------------------------ pliki
        internal static readonly string Dane = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Velivo", "Save Vault");
        List<KeyValuePair<string, string>> _braki = new List<KeyValuePair<string, string>>();   // foldery, ktore wygladaja na zapisy, a nie maja kopii (np. plik)
        static readonly string ManifestFile = Path.Combine(Dane, "vault_manifest.json");
        static readonly string UserConfigFile = Path.Combine(Dane, "vault_user_config.json");
        static readonly string SeenFile = Path.Combine(Dane, "vault_seen.json");
        static readonly string ChosenMarker = Path.Combine(Dane, "vault_location.txt");
        public static readonly string LogFile = Path.Combine(Dane, "vault_activity.log");

        // ------------------------------------------------------ konfiguracja
        public string VaultRoot, WorkVaultRoot, UserVaultRoot;
        public int KeepVersions = 10, MaxFileMB = 200, MaxFileMBWork = 2048;
        public int PollEverySec = 1800, RediscoverMin = 30, SettleSeconds = 45;
        // Watcher widzi zmiany natychmiast, ale sama synchronizacja "na zmiane" nie odpala sie
        // czesciej niz co tyle sekund - bez tego kazdy takt heartbeatu (4 s) probowalby kopiowac.
        public int OnChangeMinIntervalSec = 300;
        public bool MirrorToNuc = false;
        public string NucPath = "";
        public string SyncMode = "onchange";      // onchange | 1min | 5min
        public bool SyncDeletions = true;
        public string DeletionPolicy = "keep";    // keep | mirror | ask
        public bool AutoDetectGames = true;
        public int Sortowanie;   // lista gier: 0 najnowsze, 1 ostatnio dodane, 2 nazwa A–Z
        public bool ProjektyMuzyczne = false;     // projekty i nagrania z programow muzycznych - tylko na zyczenie
        public readonly Dictionary<string, bool> VaultEnabled = new Dictionary<string, bool> { { "game", true }, { "work", false }, { "user", false } };   // praca i obserwowane dopiero na zyczenie

        List<string> SaveFileExt = new List<string> { ".sav", ".save", ".savegame", ".profile", ".slot", ".savedata", ".bt", ".aws", ".sl2", ".ess",
            ".es3", ".sgd", ".sgm", ".dsav", ".psav", ".saves", ".savgame", ".gamesave", ".rvdata2", ".rxdata", ".lsd", ".srm", ".st0", ".sl3", ".co2", ".dat0" };
        List<string> GameExtraDirs, WorkExtraDirs = new List<string>(), GameRootDirs = new List<string>(), WorkRootDirs = new List<string>();
        List<string> UserExtraDirs = new List<string>(), UserRootDirs = new List<string>(), ExcludedDirs = new List<string>(), UkryteDirs = new List<string>(), GameInstallDirs = new List<string>();

        static readonly string[] ExcludeExt = { ".log", ".tmp", ".dmp", ".dll", ".exe", ".pak", ".mp4", ".bik", ".bk2", ".cache", ".ico", "CrashReportClient.ini" };   // rozszerzenia i całe nazwy; ini = zgłaszanie awarii Unreal, przy każdym starcie gry w nowym folderze
        static readonly string[] ExcludeExtWork = { ".log", ".tmp", ".dmp", ".cache" };
        static readonly string[] ExcludeDirs = { "crashreports", "Logs", "Crashes", "Backup", "Cache", "GPUCache", "Unity", "il2cpp_cache", "Diagnostics" };
        static readonly string[] SaveDirNames = { "save", "saves", "savegame", "savegames", "savedata", "saved", "savefiles", "savegamedata", "savegamesfolder" };
        static readonly string[] LocalLowDeny = { "Microsoft", "Google", "Mozilla", "Adobe", "Temp", "Packages", "ConnectedDevicesPlatform", "Apple Computer", "Intel", "NVIDIA", "NVIDIA Corporation", "AMD", "D3DSCache" };
        static readonly string[] ScanDenyTop = { "Discord", "Mozilla", "Google", "Microsoft", "Microsoft Corporation", "Packages", "Spotify", "Adobe",
            "Steam", "Steinberg", "Native Instruments", "iZotope", "PreSonus", "Novation", "Splice", "audacity",
            // programy i instrumenty muzyczne: brzmienia i presety to nie zapisy gier
            "Arturia", "Ableton", "Image-Line", "Bitwig", "Bitwig Studio", "REAPER", "Cockos", "Avid", "Cakewalk", "MAGIX", "Propellerhead Software", "Reason Studios", "Korg", "Roland", "Roland Cloud", "Akai", "Akai Professional", "AIR Music Technology", "Focusrite", "Line 6",
            "Waves", "Waves Audio", "FabFilter", "Spectrasonics", "Toontrack", "u-he", "Xfer", "Xfer Records", "Plugin Alliance", "Softube", "Universal Audio", "IK Multimedia", "East West", "Slate Digital", "Eventide", "Soundtoys", "Valhalla DSP, LLC", "Celemony", "Celemony Software GmbH", "Antares",
            "UVI", "UVISoundBanks", "Vienna Symphonic Library", "Spitfire", "Spitfire Audio", "Kilohearts", "Cableguys", "Cherry Audio", "Applied Acoustics Systems", "XLN Audio", "Positive Grid", "Syncrosoft", "eLicenser", "PACE", "PACE Anti-Piracy", "VST3 Presets", "VstPlugins", "VSTPlugIns",
            "Velivo", "VirtualStore", "Package Cache", "Packages", "Temp", "Programs", "ConnectedDevicesPlatform", "GOG.com", "D3DSCache", "NVIDIA", "NVIDIA Corporation", "Comms" };
        const int ScanDepth = 3;
        const int HeartbeatSec = 4;

        // DAW guard: projekty zawsze, audio tylko przy dzialajacym DAW.
        static readonly string[] DawProcPatterns = { "Cubase*", "Studio One*", "Studio Pro*", "Bitwig*", "Ableton*", "FL64*", "FL" };
        static readonly string[] DawProjectExt = { ".cpr", ".bak", ".song", ".bwproject", ".als", ".flp", ".rpp", ".npr" };
        static readonly string[] DawAudioExt = { ".wav", ".aif", ".aiff", ".flac", ".mp3", ".ogg", ".mid" };
        static readonly string[] DawDenyParts = { "\\mesaves\\", "\\$recycle.bin\\", "\\torrenty\\", "\\filmy", "\\system volume information\\",
            "\\windowsapps\\", "\\zdjecia google\\", "\\appdata\\local\\temp\\", "\\cache\\" };
        const int DawSettleSec = 25;

        readonly List<KnownRoot> KnownGameRoots = new List<KnownRoot>();

        // ---------------------------------------------------------------- stan
        readonly object _lk = new object();
        List<Src> Sources = new List<Src>();
        List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        List<FileSystemWatcher> _dawWatchers = new List<FileSystemWatcher>();
        readonly Dictionary<string, DateTime> _dawPending = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        DateTime _dawCacheTime = DateTime.MinValue;
        bool _dawCache;
        volatile bool _syncPending;
        int _hbCounter;
        readonly HashSet<string> _bigWarned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _autoSeenExe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, DateTime> _autoSzukane = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, DateTime> _autoPendingExe = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        DateTime _lastSyncUtc = DateTime.MinValue, _lastFullSweepUtc = DateTime.MinValue;
        readonly Dictionary<string, Dictionary<string, string>> _fileSnapshot = new Dictionary<string, Dictionary<string, string>>();
        Dictionary<string, bool> _delPending = new Dictionary<string, bool>();
        readonly Dictionary<string, DateTime> _lastActivity = new Dictionary<string, DateTime>();
        readonly HashSet<string> _restoreDeclined = new HashSet<string>();
        Dictionary<string, bool> _dirtyDirs = new Dictionary<string, bool>();
        Dictionary<string, bool> _reconcileDirty = new Dictionary<string, bool>();
        // Konkretne pliki zgłoszone przez watcher (per zródło) - pozwalaja SyncSaves doczytać TYLKO
        // je zamiast przeczesywać cały folder gry przy każdej drobnej zmianie (jak indeks AllwaySync).
        Dictionary<string, HashSet<string>> _dirtyFiles = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        // źródła, dla których zdarzenie było niejednoznaczne (folder, usunięcie) - wracają do pełnego skanu.
        HashSet<string> _dirtyAll = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int _reconcileRun;
        bool _fsGate;
        readonly HashSet<string> _seenGames = new HashSet<string>();
        bool _transcodeWas;
        int _discoverRuns;
        List<Src> _discoverResult;
        volatile bool _discoverRunning, _discoverAgain;
        List<string> _gameRootsCache;
        DateTime _lastRegExport = DateTime.MinValue;
        public int TotalCopied;
        public string LastSync = "-";
        public int GamesCount { get { lock (_lk) return Sources.Count; } }
        public int WatcherCount { get { lock (_lk) return _watchers.Count; } }
        public DateTime LastFullSweepUtc { get { return _lastFullSweepUtc; } }

        readonly FileLog _fileLog = new FileLog(LogFile, 2 * 1024 * 1024);
        readonly IEkran ekran;
        public bool Started { get; private set; }

        // --------------------------------------------------- watek roboczy
        readonly Queue<Action> _work = new Queue<Action>();
        readonly object _workLock = new object();
        volatile bool _workerBusy;
        Thread _worker;
        System.Threading.Timer _heartbeat;

        public Silnik(IEkran ekran)
        {
            this.ekran = ekran;
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string ra = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string pub = Environment.GetEnvironmentVariable("PUBLIC") ?? @"C:\Users\Public";
            GameExtraDirs = new List<string> { Path.Combine(la, "THE BROTHERHOOD"), Path.Combine(ra, "SyberiaTWB") };
            KnownGameRoots.Add(new KnownRoot(Path.Combine(la, @"Ubisoft Game Launcher\savegames"), "grandkids", "Ubisoft"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "Electronic Arts"), "children", "EA"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "Rockstar Games"), "children", "Rockstar"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "Telltale Games"), "children", "Telltale"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "Square Enix"), "children", "SquareEnix"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "Larian Studios"), "children", "Larian"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "Paradox Interactive"), "children", "Paradox"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "The Creative Assembly"), "children", "CA"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(ra, "Goldberg SteamEmu Saves"), "children", "Goldberg"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(ra, "SmartSteamEmu"), "children", "SSE"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(ra, "CreamAPI"), "children", "CreamAPI"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(pub, @"Documents\OnlineFix"), "children", "OnlineFix"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(pub, @"Documents\EMPRESS"), "children", "EMPRESS"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(ra, "EMPRESS"), "children", "EMPRESS"));
            foreach (string grp in new string[] { "CODEX", "RELOADED", "PLAZA", "SKIDROW", "HOODLUM", "DARKSiDERS", "TENOKE", "RUNE", "FLT" })
                KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, grp), "children", grp));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "CPY_SAVES"), "children", "CPY"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "ALI213"), "children", "ALI213"));
            KnownGameRoots.Add(new KnownRoot(Path.Combine(docs, "3DMGAME"), "children", "3DM"));

            // emulatory: zapisy i karty pamieci w folderach emulatora
            foreach (var e in new[] { (docs, @"Dolphin Emulator\GC"), (docs, @"Dolphin Emulator\Wii\title"), (ra, @"Dolphin Emulator\GC"), (ra, @"Dolphin Emulator\Wii\title"), (docs, @"PCSX2\memcards"), (docs, @"PCSX2\sstates"), (docs, @"PPSSPP\PSP\SAVEDATA"), (docs, @"DuckStation\memcards"), (la, @"DuckStation\memcards"),
                (ra, @"RetroArch\saves"), (ra, @"RetroArch\states"), (ra, @"Ryujinx\bis\user\save"), (ra, @"yuzu\nand\user\save"), (ra, @"Citra\sdmc"), (ra, @"Cemu\mlc01\usr\save"), (ra, @"xemu\xemu") })
                KnownGameRoots.Add(new KnownRoot(Path.Combine(e.Item1, e.Item2), "self", e.Item2.Split('\\')[0]));

            string drive = VaultDrive();
            VaultRoot = drive + @"\MeSaves\GameSaves";
            WorkVaultRoot = drive + @"\MeSaves\WorkSaves";
            UserVaultRoot = drive + @"\MeSaves\Obserwowane";
        }

        // =====================================================================
        //  START / STOP
        // =====================================================================
        public void Start()
        {
            if (Started) return;
            Started = true;
            if (_worker == null)
            {
                _worker = new Thread(WorkerLoop);
                _worker.IsBackground = true;
                _worker.Name = "Vault";
                _worker.Start();
            }

            Log(Tr("Program uruchomiony"), Waga.Info);
            Enqueue(delegate
            {
                PrzejmijStare(); SprawdzStary();
                LoadSeen(); WczytajZgode();
                SyncUserConfig();
                InitializeVaultLocation();
                Log(Tr("Kopie gier: ") + VaultRoot, Waga.Cicho);
                StartDiscovery();
                BuildDawWatchers();
                Log(Tr("Kiedy kopiować: ") + ModeText(), Waga.Cicho);
                Log(Tr("Usunięte w grze: ") + (SyncDeletions ? PolicyText() : Tr("nie sprawdzam")), Waga.Cicho);
                // Punkt odniesienia dla siatki bezpieczenstwa i straznika zaglodzenia.
                _lastFullSweepUtc = DateTime.UtcNow;
                _lastSyncUtc = DateTime.UtcNow;
                ekran.Stan();
                _heartbeat = new System.Threading.Timer(delegate { if (QueueEmpty) Enqueue(Heartbeat); }, null, HeartbeatSec * 1000, HeartbeatSec * 1000);
            });
        }

        public void Stop()
        {
            if (!Started) return;
            try { if (_heartbeat != null) _heartbeat.Dispose(); } catch (Exception) { }
            ClearWatchers();
            lock (_lk) { foreach (FileSystemWatcher w in _dawWatchers) { try { w.EnableRaisingEvents = false; w.Dispose(); } catch (Exception) { } } _dawWatchers.Clear(); }
            Started = false;
        }

        internal void Enqueue(Action a)
        {
            lock (_workLock) { _work.Enqueue(a); Monitor.Pulse(_workLock); }
        }

        bool QueueEmpty { get { lock (_workLock) return _work.Count == 0 && !_workerBusy; } }

        void WorkerLoop()
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            while (true)
            {
                Action a;
                lock (_workLock)
                {
                    while (_work.Count == 0) Monitor.Wait(_workLock);
                    a = _work.Dequeue();
                    _workerBusy = true;
                }
                try { a(); }
                catch (OperationCanceledException ex) { Log(ex.Message, Waga.Uwaga); ekran.Odswiez(); }
                catch (Exception ex) { Log(Tr("Błąd: ") + ex.Message, Waga.Blad); }
                finally { KoniecPracy(); _workerBusy = false; }
            }
        }

        void Log(string msg, Waga w)
        {
            _fileLog.Write(msg);
            ekran.Dziennik(msg, w);
        }

        // =====================================================================
        //  DYSK SKARBCA / RAM-DYSK
        // =====================================================================
        // Pierwszy staly dysk niesystemowy alfabetycznie - deterministycznie (wolne miejsce sie zmienia).
        static string VaultDrive()
        {
            string sys = Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";
            string ram = RamDrive.Letter();
            List<string> cand = new List<string>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                    string l = d.Name.Substring(0, 2).ToUpperInvariant();
                    if (l.Equals(sys, StringComparison.OrdinalIgnoreCase)) continue;
                    if (ram != null && l == ram) continue;
                    cand.Add(l);
                }
            }
            catch (Exception) { }
            cand.Sort(StringComparer.OrdinalIgnoreCase);
            return cand.Count > 0 ? cand[0] : sys;
        }

        public string RootForType(string t)
        {
            if (t == "work") return WorkVaultRoot;
            if (t == "user") return UserVaultRoot;
            return VaultRoot;
        }

        // Kazda sciezka "<dysk>:\Users\<ktokolwiek>\reszta" -> profil AKTUALNEGO uzytkownika.
        static readonly Regex UserPathRx = new Regex(@"^[A-Za-z]:\\Users\\[^\\]+(\\.*)?$", RegexOptions.Compiled);
        static string LocalUserPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            Match m = UserPathRx.Match(p);
            if (m.Success) return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + m.Groups[1].Value;
            return p;
        }
        static List<string> LocalUserPaths(object o)
        {
            List<string> r = new List<string>();
            foreach (string s in Json.StrList(o))
            {
                string v = LocalUserPath(s);
                if (!r.Contains(v, StringComparer.OrdinalIgnoreCase)) r.Add(v);
            }
            return r;
        }

        // =====================================================================
        //  KONFIGURACJA UZYTKOWNIKA
        // =====================================================================
        Dictionary<string, object> LoadCfgObj()
        {
            return Json.LoadObj(UserConfigFile) ?? new Dictionary<string, object>();
        }

        void SaveCfgObj(Dictionary<string, object> j)
        {
            Json.Save(UserConfigFile, j);
        }

        void SyncUserConfig()
        {
            try
            {
                if (!File.Exists(UserConfigFile))
                {
                    Dictionary<string, object> n = new Dictionary<string, object>();
                    n["_README"] = "Edytuj listy ponizej. 'RootDirs' to foldery takie jak 'My Games', gdzie program czyta ich ZAWARTOSC. 'ExcludedDirs' = foldery TRWALE pominiete (uzyte przez 'Usun z backupu').";
                    n["SaveFileExt"] = SaveFileExt.ToArray();
                    n["GameExtraDirs"] = GameExtraDirs.ToArray();
                    n["WorkExtraDirs"] = new string[0];
                    n["GameRootDirs"] = new string[0];
                    n["WorkRootDirs"] = new string[0];
                    n["UserExtraDirs"] = new string[0];
                    n["UserRootDirs"] = new string[0];
                    n["ExcludedDirs"] = new string[0];
                    n["GameInstallDirs"] = new string[0];
                    n["SyncMode"] = "onchange";
                    n["SyncDeletions"] = true;
                    FileX.EnsureDir(Dane);
                    SaveCfgObj(n);
                    return;
                }
                Dictionary<string, object> u = Json.LoadObj(UserConfigFile);
                if (u == null) return;
                object v;
                lock (_lk)
                {
                    if ((v = Json.Get(u, "SaveFileExt")) != null) SaveFileExt = Json.StrList(v).Select(x => x.ToLowerInvariant()).ToList();
                    if ((v = Json.Get(u, "GameExtraDirs")) != null) GameExtraDirs = LocalUserPaths(v);
                    if ((v = Json.Get(u, "WorkExtraDirs")) != null) WorkExtraDirs = LocalUserPaths(v);
                    if ((v = Json.Get(u, "GameRootDirs")) != null) GameRootDirs = LocalUserPaths(v);
                    if ((v = Json.Get(u, "WorkRootDirs")) != null) WorkRootDirs = LocalUserPaths(v);
                    if ((v = Json.Get(u, "UserExtraDirs")) != null) UserExtraDirs = LocalUserPaths(v);
                    if ((v = Json.Get(u, "UserRootDirs")) != null) UserRootDirs = LocalUserPaths(v);
                    if ((v = Json.Get(u, "ExcludedDirs")) != null) ExcludedDirs = LocalUserPaths(v);
                    UkryteDirs = LocalUserPaths(Json.Get(u, "HiddenDirs"));
                    if ((v = Json.Get(u, "GameInstallDirs")) != null) { GameInstallDirs = LocalUserPaths(v); _gameRootsCache = null; }
                }
                string sm = Json.Str(Json.Get(u, "SyncMode"));
                if (sm == "onchange" || sm == "1min" || sm == "5min") SyncMode = sm;
                if (Json.Get(u, "SyncDeletions") != null) SyncDeletions = Json.Bool(Json.Get(u, "SyncDeletions"), true);
                string dp = Json.Str(Json.Get(u, "DeletionPolicy"));
                if (dp == "keep" || dp == "mirror" || dp == "ask") DeletionPolicy = dp;
                if (Json.Int(Json.Get(u, "KeepVersions"), 0) > 0) KeepVersions = Json.Int(Json.Get(u, "KeepVersions"), 10);
                if (Json.Int(Json.Get(u, "MaxFileMB"), 0) > 0) MaxFileMB = Json.Int(Json.Get(u, "MaxFileMB"), 200);
                if (Json.Int(Json.Get(u, "MaxFileMBWork"), 0) > 0) MaxFileMBWork = Json.Int(Json.Get(u, "MaxFileMBWork"), 2048);
                if (Json.Int(Json.Get(u, "PollEverySec"), 0) > 0) PollEverySec = Json.Int(Json.Get(u, "PollEverySec"), 1800);
                if (Json.Int(Json.Get(u, "RediscoverMin"), 0) > 0) RediscoverMin = Json.Int(Json.Get(u, "RediscoverMin"), 30);
                if (Json.Int(Json.Get(u, "SettleSeconds"), 0) > 0) SettleSeconds = Json.Int(Json.Get(u, "SettleSeconds"), 45);
                if (Json.Int(Json.Get(u, "OnChangeMinIntervalSec"), 0) > 0) OnChangeMinIntervalSec = Json.Int(Json.Get(u, "OnChangeMinIntervalSec"), 300);
                if (Json.Get(u, "MirrorToNuc") != null) MirrorToNuc = Json.Bool(Json.Get(u, "MirrorToNuc"), false);
                if (Json.Str(Json.Get(u, "NucPath")).Length > 0) NucPath = Json.Str(Json.Get(u, "NucPath"));
                if (Json.Str(Json.Get(u, "VaultRoot")).Length > 0) VaultRoot = LocalUserPath(Json.Str(Json.Get(u, "VaultRoot")));
                if (Json.Str(Json.Get(u, "WorkVaultRoot")).Length > 0) WorkVaultRoot = LocalUserPath(Json.Str(Json.Get(u, "WorkVaultRoot")));
                if (Json.Str(Json.Get(u, "UserVaultRoot")).Length > 0) UserVaultRoot = LocalUserPath(Json.Str(Json.Get(u, "UserVaultRoot")));
                if (Json.Get(u, "VaultWorkEnabled") != null) VaultEnabled["work"] = Json.Bool(Json.Get(u, "VaultWorkEnabled"), true);
                if (Json.Get(u, "VaultUserEnabled") != null) VaultEnabled["user"] = Json.Bool(Json.Get(u, "VaultUserEnabled"), true);
                ProjektyMuzyczne = Json.Bool(Json.Get(u, "MusicProjects"), false);
                Sortowanie = Json.Int(Json.Get(u, "GameSort"), 0);
                if (Json.Get(u, "AutoDetectGames") != null) AutoDetectGames = Json.Bool(Json.Get(u, "AutoDetectGames"), true);
                VaultEnabled["game"] = true; // nigdy nie do wylaczenia
            }
            catch (Exception) { }
        }

        // Zmienia pojedyncze pola konfiguracji, reszta pliku zostaje nietknieta.
        void SetCfgValues(Dictionary<string, object> vals)
        {
            Dictionary<string, object> j = LoadCfgObj();
            foreach (KeyValuePair<string, object> kv in vals) j[kv.Key] = kv.Value;
            SaveCfgObj(j);
        }

        bool AddToUserConfig(string dir, string type, bool asRoot)
        {
            try
            {
                Dictionary<string, object> j = LoadCfgObj();
                string prop = asRoot ? (type == "work" ? "WorkRootDirs" : type == "user" ? "UserRootDirs" : "GameRootDirs")
                                     : (type == "work" ? "WorkExtraDirs" : type == "user" ? "UserExtraDirs" : "GameExtraDirs");
                List<string> arr = Json.StrList(Json.Get(j, prop));
                if (!arr.Contains(dir, StringComparer.OrdinalIgnoreCase)) arr.Add(dir);
                j[prop] = arr.ToArray();
                SaveCfgObj(j);
                return true;
            }
            catch { return false; }
        }

        void AddExclusion(params string[] dirs)
        {
            try
            {
                Dictionary<string, object> j = LoadCfgObj();
                List<string> ex = Json.StrList(Json.Get(j, "ExcludedDirs"));
                var nowe = new HashSet<string>(dirs, StringComparer.OrdinalIgnoreCase); ex.AddRange(nowe.Except(ex, StringComparer.OrdinalIgnoreCase).ToList());
                j["ExcludedDirs"] = ex.ToArray();
                foreach (string k in new string[] { "GameExtraDirs", "WorkExtraDirs" })
                {
                    if (!j.ContainsKey(k)) continue;
                    j[k] = Json.StrList(j[k]).Where(x => !nowe.Contains(x)).ToArray();
                }
                SaveCfgObj(j);
                lock (_lk)
                {
                    ExcludedDirs = ex; GameExtraDirs.RemoveAll(nowe.Contains); WorkExtraDirs.RemoveAll(nowe.Contains);
                }
            }
            catch (Exception) { }
        }

        void RemoveCfgEntry(string list, string dir)
        {
            try
            {
                Dictionary<string, object> j = LoadCfgObj();
                if (j.ContainsKey(list)) j[list] = Json.StrList(j[list]).Where(x => x != dir).ToArray();
                SaveCfgObj(j);
                Log(Tr("Usunięto z listy: ") + dir, Waga.Uwaga);
            }
            catch (Exception ex) { Log(Tr("Nie udało się zmienić listy: ") + ex.Message, Waga.Blad); }
        }

        // =====================================================================
        //  LOKALIZACJA SKARBCA - ustalana RAZ
        // =====================================================================
        bool LocationChosen()
        {
            Dictionary<string, object> j = Json.LoadObj(UserConfigFile);
            if (j != null && Json.Str(Json.Get(j, "VaultRoot")).Length > 0) return true;
            return File.Exists(ChosenMarker);
        }

        void SaveVaultLocation(string parent)
        {
            if (string.IsNullOrEmpty(parent)) return;
            VaultRoot = Path.Combine(parent, "GameSaves");
            WorkVaultRoot = Path.Combine(parent, "WorkSaves");
            UserVaultRoot = Path.Combine(parent, "Obserwowane");
            bool ok = true;
            try
            {
                Dictionary<string, object> v = new Dictionary<string, object>();
                v["VaultRoot"] = VaultRoot; v["WorkVaultRoot"] = WorkVaultRoot; v["UserVaultRoot"] = UserVaultRoot;
                SetCfgValues(v);
            }
            catch { ok = false; }
            // Znacznik ZAWSZE - nawet gdy JSON zawiodl, drugi raz nie zapytamy.
            try { File.WriteAllText(ChosenMarker, parent, FileX.Utf8Bom); } catch (Exception) { }
            Log(Tr("Miejsce kopii: ") + parent + (ok ? "" : Tr(" (ustawień nie udało się zapisać)")), Waga.Info);
        }

        void InitializeVaultLocation()
        {
            if (LocationChosen()) return;
            string ram = RamDrive.Letter();
            string best = null; int bestN = 0;
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                    if (ram != null && d.Name.StartsWith(ram, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (string k in FileX.SafeDirs(d.Name))
                    {
                        string gs = Path.Combine(k, "GameSaves");
                        if (!Directory.Exists(gs)) continue;
                        int n = FileX.SafeDirs(gs).Count(g => Directory.Exists(Path.Combine(g, "current")));
                        if (n > bestN) { bestN = n; best = k; }
                    }
                }
            }
            catch (Exception) { }
            if (best != null)
            {
                SaveVaultLocation(best);
                Log(Tr("Znalazłem istniejące kopie zapisów i używam ich dalej: ") + best, Waga.Dobrze);
                return;
            }
            if (Okna.PelnyEkran()) return;
            string chosen = ekran.GdzieKopie(Path.GetDirectoryName(VaultRoot));
            SaveVaultLocation(chosen ?? Path.GetDirectoryName(VaultRoot));
        }

        // =====================================================================
        //  WYKRYWANIE ZRODEL
        // =====================================================================
        const string Pojedyncza = "|"; List<string> _pojedyncze = new List<string>();
        static bool MiejsceOgolne(string d)
        {
            d = d.TrimEnd('\\'); if (d.Length < 3) return true;
            return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.Windows, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData }.Select(Environment.GetFolderPath)
                .Concat(new[] { d.Substring(0, 2) + @"\Program Files", d.Substring(0, 2) + @"\Program Files (x86)" }).Any(x => x.Length > 0 && x.TrimEnd('\\').Equals(d, StringComparison.OrdinalIgnoreCase));
        }
        List<string> GameInstallRoots()
        {
            if (_gameRootsCache != null) return _gameRootsCache;
            List<string> outp = new List<string>();
            try
            {
                string steam = SteamPath();
                if (steam != null)
                {
                    foreach (string lib in SteamLibraries(steam))
                    {
                        string c = Path.Combine(lib, @"steamapps\common");
                        if (Directory.Exists(c)) outp.Add(c);
                    }
                }
            }
            catch (Exception) { }
            foreach (string key in new string[] { @"SOFTWARE\WOW6432Node\GOG.com\GalaxyClient\paths", @"SOFTWARE\GOG.com\GalaxyClient\paths" })
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(key))
                    {
                        string v = k != null ? k.GetValue("client") as string : null;
                        if (!string.IsNullOrEmpty(v) && Directory.Exists(Path.Combine(v, "Games"))) outp.Add(Path.Combine(v, "Games"));   // same gry GOG są w spisie w rejestrze
                    }
                }
                catch (Exception) { }
            }
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher"))
                {
                    string ad = k != null ? k.GetValue("AppDataPath") as string : null;
                    if (!string.IsNullOrEmpty(ad) && Directory.Exists(Path.Combine(ad, "Manifests")))
                    {
                        foreach (string m in Directory.GetFiles(Path.Combine(ad, "Manifests"), "*.item"))
                        {
                            Dictionary<string, object> j = Json.LoadObj(m);
                            string il = Json.Str(Json.Get(j, "InstallLocation"));
                            if (il.Length > 0 && Directory.Exists(il)) outp.Add(il.Replace('/', '\\').TrimEnd('\\') + Pojedyncza);
                        }
                    }
                }
            }
            catch (Exception) { }
            outp.AddRange(InneBiblioteki());
            lock (_lk) foreach (string d in GameInstallDirs) if (Directory.Exists(d)) outp.Add(d);
            List<string> clean = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // gra znana ze spisu sklepu: biblioteką jest folder obok niej, chyba że to miejsce ogólne (dysk, Program Files) - wtedy liczy się tylko sama gra, nie wszystkie programy obok
            var same = new List<string>();
            foreach (string s in outp)
            {
                string d = s; if (string.IsNullOrEmpty(d)) continue;
                if (d.EndsWith(Pojedyncza)) { var gra = d.Substring(0, d.Length - 1); d = Path.GetDirectoryName(gra); if (d == null || MiejsceOgolne(d)) { if (!same.Contains(gra, StringComparer.OrdinalIgnoreCase)) same.Add(gra); continue; } }
                if (seen.Add(d.TrimEnd('\\'))) clean.Add(d);
            }
            _pojedyncze = same; _gameRootsCache = clean;
            return clean;
        }

        // Mniej typowe miejsca: wspolne dane komputera, zapisy starych gier z Program Files (VirtualStore), drugi folder Dokumenty (OneDrive).
        static IEnumerable<string> DziwneMiejsca(string docs)
        {
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), od = Environment.GetEnvironmentVariable("OneDrive");
            var l = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments), Path.Combine(up, "Documents") };
            foreach (var p in new[] { "Program Files (x86)", "Program Files", "ProgramData", "Windows" }) l.Add(Path.Combine(la, "VirtualStore", p));
            if (!string.IsNullOrEmpty(od)) { l.Add(Path.Combine(od, "Documents")); l.Add(Path.Combine(od, "Dokumenty")); }
            return l.Where(x => x.Length > 0 && !x.TrimEnd('\\').Equals(docs.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
        }

        // Biblioteki gier spoza Steam: spis GOG i Ubisoft w rejestrze oraz foldery o typowych nazwach na kazdym dysku.
        static IEnumerable<string> InneBiblioteki()
        {
            var l = new List<string>();
            foreach (var (klucz, pole) in new[] { (@"SOFTWARE\WOW6432Node\GOG.com\Games", "path"), (@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs", "InstallDir") })
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(klucz))
                        foreach (var g in k?.GetSubKeyNames() ?? new string[0]) using (var x = k.OpenSubKey(g)) if (x?.GetValue(pole) is string d && d.Length > 3) l.Add(d.Replace('/', '\\').TrimEnd('\\') + Pojedyncza);
                }
                catch (Exception) { }
            foreach (var d in Dyski())
                foreach (var n in new[] { "Games", "Gry", "GOG Games", "Epic Games", "EA Games", "Origin Games", "Ubisoft Games", "XboxGames", @"Steam\steamapps\common", @"SteamLibrary\steamapps\common", @"Games\SteamLibrary\steamapps\common" }) l.Add(Path.Combine(d.Name, n));
            return l.Where(x => !string.IsNullOrEmpty(x) && x.Length > 3 && Directory.Exists(x.Replace(Pojedyncza, "")));
        }

        static readonly HashSet<string> NieGry = new HashSet<string> { "steamworksshared", "common", "launcher", "galaxyclient", "directxredist", "steamcontrollerconfigs" };
        static string SameZnaki(string t) => Regex.Replace(t ?? "", "[^\\p{L}\\p{Nd}]", "").ToLowerInvariant();

        static string SteamPath()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    string s = k != null ? k.GetValue("SteamPath") as string : null;
                    return string.IsNullOrEmpty(s) ? null : s.Replace('/', '\\');
                }
            }
            catch { return null; }
        }

        static readonly Regex VdfPath = new Regex("\"path\"\\s+\"(.+?)\"", RegexOptions.Compiled);
        static List<string> SteamLibraries(string steam)
        {
            List<string> libs = new List<string> { steam };
            string lf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            try
            {
                if (File.Exists(lf))
                    foreach (string ln in File.ReadAllLines(lf))
                    {
                        Match m = VdfPath.Match(ln);
                        if (m.Success) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                    }
            }
            catch (Exception) { }
            return libs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static bool HasAnyFile(string dir)
        {
            bool found = false;
            try
            {
                foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) { found = true; break; }
            }
            catch
            {
                FileX.Walk(dir, -1, delegate(FileInfo f) { found = true; }, null);
            }
            return found;
        }

        static string FirstSeg(string full, string root)
        {
            string rel = full.Substring(Math.Min(full.Length, root.Length)).TrimStart('\\');
            int i = rel.IndexOf('\\');
            return i < 0 ? rel : rel.Substring(0, i);
        }

        static bool InList(IEnumerable<string> list, string v)
        {
            foreach (string s in list) if (string.Equals(s, v, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        List<Src> GetSaveSources()
        {
            List<Src> src = new List<Src>();
            string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            List<string> gameRoots, workRoots, userRoots, gExtra, wExtra, uExtra;
            List<string> saveExt;
            lock (_lk)
            {
                gameRoots = new List<string> { Path.Combine(up, "Saved Games"), Path.Combine(docs, "My Games") };
                gameRoots.AddRange(GameRootDirs);
                workRoots = new List<string>(WorkRootDirs);
                userRoots = new List<string>(UserRootDirs);
                gExtra = new List<string>(GameExtraDirs);
                wExtra = new List<string>(WorkExtraDirs);
                uExtra = new List<string>(UserExtraDirs);
                saveExt = new List<string>(SaveFileExt);
            }

            // === FOLDERY GLOWNE - kazdy podfolder to osobna gra ===
            foreach (string root in gameRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(root)) continue;
                foreach (string sub in FileX.SafeDirs(root))
                {
                    // Wrapper wydawcy ("Nightdive Studios\The Thing"): bez wlasnych plikow, podfoldery
                    // nie-numeryczne i KAZDY z nich ma swoje podfoldery -> kazdy podfolder to gra.
                    string[] own = FileX.SafeFiles(sub);
                    string[] kids = FileX.SafeDirs(sub);
                    bool allGameFolders = kids.Length > 0 && kids.All(k => FileX.SafeDirs(k).Length > 0);
                    bool wrapper = own.Length == 0 && !kids.Any(k => Regex.IsMatch(Path.GetFileName(k), @"^\d+$")) && allGameFolders;
                    if (wrapper) foreach (string cd in kids) src.Add(new Src(Path.GetFileName(sub) + " - " + Path.GetFileName(cd), cd, "game"));
                    else src.Add(new Src(Path.GetFileName(sub), sub, "game"));
                }
            }
            foreach (string root in workRoots.Distinct(StringComparer.OrdinalIgnoreCase))
                if (Directory.Exists(root)) foreach (string sub in FileX.SafeDirs(root)) src.Add(new Src(Path.GetFileName(sub), sub, "work"));
            foreach (string root in userRoots.Distinct(StringComparer.OrdinalIgnoreCase))
                if (Directory.Exists(root)) foreach (string sub in FileX.SafeDirs(root)) src.Add(new Src(Path.GetFileName(sub), sub, "user"));

            // === Unity LocalLow ===
            string low = Path.Combine(up, @"AppData\LocalLow");
            if (Directory.Exists(low))
                foreach (string company in FileX.SafeDirs(low))
                {
                    if (InList(LocalLowDeny, Path.GetFileName(company))) continue;
                    foreach (string g in FileX.SafeDirs(company)) src.Add(new Src(Path.GetFileName(company) + " - " + Path.GetFileName(g), g, "game"));
                }

            // === SYGNATUROWE ===
            List<string> sigRoots = new List<string> {
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                docs, Environment.GetFolderPath(Environment.SpecialFolder.Desktop) };
            List<string> installRoots = GameInstallRoots();
            sigRoots.AddRange(installRoots);
            sigRoots.AddRange(DziwneMiejsca(docs)); sigRoots.AddRange(_pojedyncze);
            HashSet<string> extSet = new HashSet<string>(saveExt, StringComparer.OrdinalIgnoreCase);
            foreach (string root0 in sigRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string root = root0;
                if (!Directory.Exists(root)) continue;
                bool jedna = _pojedyncze.Contains(root);
                FileX.Walk(root, jedna ? ScanDepth - 1 : ScanDepth, delegate(FileInfo f)
                {
                    if (!extSet.Contains(f.Extension)) return;
                    string seg = jedna ? Path.GetFileName(root) : FirstSeg(f.FullName, root);
                    if (!InList(ScanDenyTop, seg)) src.Add(new Src(seg, f.DirectoryName, "game"));
                },
                delegate(DirectoryInfo d)
                {
                    if (!InList(SaveDirNames, d.Name)) return;
                    string seg = jedna ? Path.GetFileName(root) : FirstSeg(d.FullName, root);
                    if (!InList(ScanDenyTop, seg)) src.Add(new Src(seg, d.FullName, "game"));
                });
            }

            // === Steam Cloud: "Steam - <gra>" z manifestow ===
            try
            {
                string steam = SteamPath();
                if (steam != null)
                {
                    Dictionary<string, string> names = new Dictionary<string, string>();
                    Regex rxName = new Regex("\"name\"\\s+\"(.+?)\"");
                    foreach (string lib in SteamLibraries(steam))
                    {
                        string sa = Path.Combine(lib, "steamapps");
                        if (!Directory.Exists(sa)) continue;
                        foreach (string acf in Directory.GetFiles(sa, "appmanifest_*.acf"))
                        {
                            string aid = Path.GetFileNameWithoutExtension(acf).Replace("appmanifest_", "");
                            try
                            {
                                foreach (string ln in File.ReadLines(acf))
                                {
                                    Match m = rxName.Match(ln);
                                    if (m.Success) { names[aid] = m.Groups[1].Value; break; }
                                }
                            }
                            catch (Exception) { }
                        }
                    }
                    string ud = Path.Combine(steam, "userdata");
                    foreach (string user in FileX.SafeDirs(ud))
                        foreach (string app in FileX.SafeDirs(user))
                        {
                            string remote = Path.Combine(app, "remote");
                            if (!Directory.Exists(remote)) continue;
                            string aid = Path.GetFileName(app);
                            if (aid == "7" || aid == "760") continue;
                            bool real = false;
                            FileX.Walk(remote, -1, delegate(FileInfo f)
                            {
                                if (!Regex.IsMatch(f.Name, @"^(sharedconfig|personalization|localconfig)\.vdf$", RegexOptions.IgnoreCase)) real = true;
                            }, null);
                            if (!real) continue;
                            string nm;
                            string gname = names.TryGetValue(aid, out nm)
                                ? "Steam - " + Regex.Replace(Regex.Replace(nm, "[<>:\"/\\\\|?*]", " "), @"\s+", " ").Trim()
                                : "Steam_" + aid;
                            src.Add(new Src(gname, remote, "game"));
                        }
                }
            }
            catch (Exception) { }

            // === Zapisy z crackow (Steam-emu) ===
            try
            {
                foreach (string root in installRoots.Concat(_pojedyncze))
                {
                    FileX.Walk(root, 5, null, delegate(DirectoryInfo d)
                    {
                        if (!d.Name.Equals("remote", StringComparison.OrdinalIgnoreCase)) return;
                        Match m = Regex.Match(d.FullName, @"^(.*)\\3DMGAME\\[^\\]+\\remote$", RegexOptions.IgnoreCase);
                        if (m.Success) src.Add(new Src("3DM - " + Path.GetFileName(m.Groups[1].Value), d.FullName, "game"));
                    });
                }
                string crackCloud = @"C:\Users\Public\Documents\Steam";
                if (Directory.Exists(crackCloud))
                {
                    Dictionary<string, string> crackNames = new Dictionary<string, string>();
                    foreach (string gr in installRoots.Concat(_pojedyncze))
                    {
                        FileX.Walk(gr, 4, delegate(FileInfo f)
                        {
                            try
                            {
                                if (f.Name.Equals("steam_emu.ini", StringComparison.OrdinalIgnoreCase))
                                {
                                    foreach (string ln in File.ReadLines(f.FullName))
                                    {
                                        Match m = Regex.Match(ln, @"^\s*AppId\s*=\s*(\d+)", RegexOptions.IgnoreCase);
                                        if (m.Success) { crackNames[m.Groups[1].Value] = Path.GetFileName(f.DirectoryName); break; }
                                    }
                                }
                                else if (f.Name.Equals("steam_appid.txt", StringComparison.OrdinalIgnoreCase))
                                {
                                    string line = File.ReadLines(f.FullName).FirstOrDefault();
                                    if (line != null && Regex.IsMatch(line.Trim(), @"^\d+$")) crackNames[line.Trim()] = Path.GetFileName(f.DirectoryName);
                                }
                            }
                            catch (Exception) { }
                        }, null);
                    }
                    foreach (string group in FileX.SafeDirs(crackCloud))
                        foreach (string appDir in FileX.SafeDirs(group))
                        {
                            string aid = Path.GetFileName(appDir);
                            if (!Regex.IsMatch(aid, @"^\d+$")) continue;
                            bool real = false;
                            FileX.Walk(appDir, -1, delegate(FileInfo f)
                            {
                                if (!Regex.IsMatch(f.Name, @"^(achievements|leaderboards|stats|user_stats)\.(ini|bin)$", RegexOptions.IgnoreCase) &&
                                    !f.Name.StartsWith("steam_", StringComparison.OrdinalIgnoreCase)) real = true;
                            }, null);
                            if (!real) continue;
                            string nm;
                            src.Add(new Src(Path.GetFileName(group) + " - " + (crackNames.TryGetValue(aid, out nm) ? nm : aid), appDir, "game"));
                        }
                }
            }
            catch (Exception) { }

            // === ZNANE LOKALIZACJE ===
            foreach (KnownRoot k in KnownGameRoots)
            {
                if (!Directory.Exists(k.Path)) continue;
                string pfx = string.IsNullOrEmpty(k.Prefix) ? "" : k.Prefix + " - ";
                try
                {
                    if (k.Mode == "self") src.Add(new Src(pfx + Path.GetFileName(k.Path), k.Path, "game"));
                    else if (k.Mode == "grandkids")
                    {
                        foreach (string l1 in FileX.SafeDirs(k.Path))
                            foreach (string l2 in FileX.SafeDirs(l1))
                                if (HasAnyFile(l2)) src.Add(new Src(pfx + Path.GetFileName(l2), l2, "game"));
                    }
                    else
                    {
                        foreach (string cd in FileX.SafeDirs(k.Path))
                            if (HasAnyFile(cd)) src.Add(new Src(pfx + Path.GetFileName(cd), cd, "game"));
                    }
                }
                catch (Exception) { }
            }

            // === Xbox / Game Pass: Packages\<pakiet>\SystemAppData\wgs ===
            try
            {
                string pkgRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
                foreach (string pkg in FileX.SafeDirs(pkgRoot))
                {
                    string wgs = Path.Combine(pkg, @"SystemAppData\wgs");
                    if (!Directory.Exists(wgs) || !HasAnyFile(wgs)) continue;
                    src.Add(new Src("Xbox - " + Path.GetFileName(pkg).Split('_')[0], wgs, "game"));
                }
            }
            catch (Exception) { }

            // === Zainstalowane gry: folder nazwany jak gra, gdy nic w nim jeszcze nie znaleziono (zapisy bez typowych nazw i rozszerzen) ===
            var gry = new HashSet<string>(installRoots.SelectMany(FileX.SafeDirs).Concat(_pojedyncze).Select(x => SameZnaki(Path.GetFileName(x))).Where(x => x.Length >= 5 && !NieGry.Contains(x)));
            if (gry.Count > 0)
                foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), docs }.Concat(DziwneMiejsca(docs)).Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var korzen = root;
                    FileX.Walk(korzen, 1, null, d =>
                    {
                        if (!gry.Contains(SameZnaki(d.Name)) || InList(ScanDenyTop, FirstSeg(d.FullName, korzen)) || installRoots.Concat(_pojedyncze).Any(i => FileX.PathEqualsOrUnder(d.FullName, i))) return;
                        if (src.Any(x => FileX.PathEqualsOrUnder(x.Dir, d.FullName) || FileX.PathEqualsOrUnder(d.FullName, x.Dir)) || !HasAnyFile(d.FullName)) return;
                        src.Add(new Src(d.Name, d.FullName, "game"));
                    });
                }

            // === Reczne z konfiguracji ===
            foreach (string e in gExtra) if (Directory.Exists(e)) src.Add(new Src(Path.GetFileName(e.TrimEnd('\\')), e, "game"));
            foreach (string e in wExtra) if (Directory.Exists(e)) src.Add(new Src(Path.GetFileName(e.TrimEnd('\\')), e, "work"));
            foreach (string e in uExtra) if (Directory.Exists(e)) src.Add(new Src(Path.GetFileName(e.TrimEnd('\\')), e, "user"));

            // === Lepkie nazewnictwo: Dir z folderem w skarbcu wraca ZAWSZE pod ta sama nazwa ===
            Dictionary<string, string> prev = new Dictionary<string, string>();
            foreach (object o in Json.Arr(Json.Load(ManifestFile)))
            {
                Dictionary<string, object> pm = Json.Obj(o);
                string d = Json.Str(Json.Get(pm, "Dir")), g = Json.Str(Json.Get(pm, "Game"));
                if (d.Length > 0 && g.Length > 0) prev[d.ToLowerInvariant().TrimEnd('\\')] = BezPowtorzen(g);
            }
            foreach (Src s in src)
            {
                string g;
                if (prev.TryGetValue(s.Dir.ToLowerInvariant().TrimEnd('\\'), out g) && g != s.Game) s.Game = g;
            }

            // wybrane wcześniej zostają, nawet gdy dzisiejsze szukanie samo by ich nie wzięło; reszta musi wyglądać na zapisy gry
            foreach (object o in Json.Arr(Json.Load(ManifestFile)))
            {
                var pm = Json.Obj(o); string d = Json.Str(Json.Get(pm, "Dir")), g = Json.Str(Json.Get(pm, "Game")), t = Json.Str(Json.Get(pm, "Type"));
                if (d.Length > 0 && g.Length > 0 && VaultEnabled.ContainsKey(t) && _zgoda.ContainsKey(Klucz(d)) && Directory.Exists(d) && !src.Any(x => FileX.PathEqualsOrUnder(d, x.Dir))) src.Add(new Src(BezPowtorzen(g), d, t));
            }
            src.RemoveAll(x => WKopii(this, x.Dir) || DaneVelivo(x.Dir));   // kopia i dane Velivo nigdy nie sa zrodlem
            Oceniaj(src, gry, gExtra);

            // === Dedup + usuniecie zagniezdzonych ===
            List<Src> uniq = new List<Src>();
            HashSet<string> seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Src s in src) if (seenDirs.Add(s.Dir.TrimEnd('\\'))) uniq.Add(s);
            uniq.Sort((a, b) => string.Compare(a.Dir, b.Dir, StringComparison.OrdinalIgnoreCase));
            List<Src> result = new List<Src>();
            foreach (Src s in uniq)
            {
                string sl = s.Dir.ToLowerInvariant();
                bool nested = false;
                foreach (Src o in uniq)
                {
                    if (o == s) continue;
                    if (sl.StartsWith(o.Dir.ToLowerInvariant().TrimEnd('\\') + "\\")) { nested = true; break; }
                }
                if (!nested) result.Add(s);
            }
            return result;
        }

        void StartDiscovery()
        {
            if (_discoverRunning) { _discoverAgain = true; return; }   // lista zmieniona w trakcie szukania - zaraz po nim jeszcze raz
            SyncUserConfig(); _gameRootsCache = null;   // nowe biblioteki i dyski
            _discoverRuns++;
            bool doCov = _discoverRuns % 4 == 1;
            _discoverRunning = true;
            Thread t = new Thread(delegate()
            {
                List<Src> res = null;
                try
                {
                    res = GetSaveSources();
                    List<string> excl;
                    lock (_lk) excl = ExcludedDirs.Select(x => x.ToLowerInvariant().TrimEnd('\\')).ToList();
                    res = res.Where(s => !excl.Any(e => FileX.PathEqualsOrUnder(s.Dir, e))).ToList();
                    if (doCov) WriteCoverage(res);
                }
                catch (Exception ex) { Log(Tr("Szukanie zapisów: ") + ex.Message, Waga.Blad); }
                if (!_discoverAgain) lock (_lk) _discoverResult = res ?? new List<Src>();
                _discoverRunning = false;
                if (_discoverAgain) { _discoverAgain = false; Enqueue(StartDiscovery); }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.Lowest;
            t.Name = "VaultDiscovery";
            t.Start();
        }

        void WriteCoverage(List<Src> sources)
        {
            try
            {
                List<string> covered = sources.Select(s => s.Dir.ToLowerInvariant().TrimEnd('\\')).ToList();
                SortedDictionary<string, string> cand = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] skip = { ".log", ".tmp", ".exe", ".dll", ".ini", ".txt", ".png", ".jpg", ".json", ".xml", ".lnk", ".meta", ".css", ".js", ".html" };
                Regex rx = new Regex(@"^(save|slot|autosave|quicksave|gamesave|continue)", RegexOptions.IgnoreCase);
                foreach (string root0 in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
                {
                    string root = root0;
                    if (!Directory.Exists(root)) continue;
                    FileX.Walk(root, 3, delegate(FileInfo f)
                    {
                        try
                        {
                            if (!rx.IsMatch(Path.GetFileNameWithoutExtension(f.Name))) return;
                            if (f.Length <= 512 || f.Length >= 50L * 1048576) return;
                            if (InList(skip, f.Extension)) return;
                            string dir = f.DirectoryName.ToLowerInvariant().TrimEnd('\\');
                            foreach (string c in covered) if (dir == c || dir.StartsWith(c + "\\")) return;
                            if (InList(ScanDenyTop, FirstSeg(f.DirectoryName, root))) return;
                            cand[f.DirectoryName] = f.Name;
                        }
                        catch (Exception) { }
                    }, null);
                }
                lock (_lk) _braki = cand.Concat(_braki.Where(b => !cand.ContainsKey(b.Key) && Directory.Exists(b.Key) && !covered.Any(c => FileX.PathEqualsOrUnder(b.Key, c)))).ToList();   // podpatrzone zostaja
            }
            catch (Exception) { }
        }

        // „Gra (x) (x) (x)” → „Gra (x)”: do 2026-12-23 ten sam dopisek dokładał się przy każdym szukaniu
        static readonly Regex Powtorzenia = new Regex(@"( \([^()]*\))\1+", RegexOptions.Compiled);
        internal static string BezPowtorzen(string n) => Powtorzenia.Replace(n, "$1");

        // Kilka roznych zrodel z TA SAMA nazwa pisaloby do jednego folderu kopii i nadpisywalo sie. Dopisek zawsze rozroznia foldery (gdy koncowki sciezek sa takie same: miejscem, w ktorym sie roznia, np. dyskiem),
        // a folder, do ktorego nalezy istniejaca kopia, zachowuje nazwe - wiec nazwa juz sie nie zmienia.
        List<Src> ResolveNameCollisions(List<Src> sources)
        {
            string[] generic = { "saved", "saves", "savegame", "savegames", "savedata", "savefiles", "save", "storage", "remote" };
            List<Src> outp = new List<Src>(); var zajete = new HashSet<string>(sources.GroupBy(s => FileX.SanitizeName(s.Game), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() == 1).Select(g => g.Key), StringComparer.OrdinalIgnoreCase);
            foreach (var g in sources.GroupBy(s => FileX.SanitizeName(s.Game), StringComparer.OrdinalIgnoreCase))
            {
                var items = g.ToList(); if (items.Count == 1) { outp.Add(items[0]); continue; }
                string dom = Json.Str(Json.Get(Json.LoadObj(Path.Combine(RootForType(items[0].Type), g.Key, "_origin.json")), "Dir")); var wlasciciel = items.FirstOrDefault(s => dom.Length > 0 && FileX.PathEqualsOrUnder(s.Dir, dom) && FileX.PathEqualsOrUnder(dom, s.Dir));
                if (wlasciciel != null) { outp.Add(wlasciciel); zajete.Add(g.Key); items.Remove(wlasciciel); }
                var segs = g.ToDictionary(s => s, s => { var p = s.Dir.Split('\\').Where(x => x.Length > 0).Select(x => x.TrimEnd(':')).ToList(); while (p.Count > 1 && InList(generic, p[p.Count - 1])) p.RemoveAt(p.Count - 1); p.Reverse(); return p; });
                string Koniec(Src s, int k) => string.Join(" - ", segs[s].Take(k).Reverse()); int naj = segs.Values.Max(x => x.Count), rozne = 1; while (rozne < naj && segs.Keys.Select(s => Koniec(s, rozne)).Distinct(StringComparer.OrdinalIgnoreCase).Count() < segs.Count) rozne++;
                foreach (var s in items)
                {
                    string dop = rozne <= 4 ? Koniec(s, rozne) : segs[s].Count >= rozne ? segs[s][rozne - 1] : Koniec(s, 1), nazwa = dop.Length == 0 || dop.Equals(s.Game, StringComparison.OrdinalIgnoreCase) ? s.Game : s.Game + " (" + dop + ")";
                    if (nazwa.Length > 100 || !zajete.Add(FileX.SanitizeName(nazwa))) { nazwa = s.Game.Substring(0, Math.Min(80, s.Game.Length)).Trim() + " [" + (StableHash(s.Dir.ToLowerInvariant()) % 100000) + "]"; zajete.Add(FileX.SanitizeName(nazwa)); }
                    outp.Add(new Src(nazwa, s.Dir, s.Type));
                }
                Log(items[0].Game + Tr(": kilka folderów o tej samej nazwie – każdy ma osobną kopię"), Waga.Uwaga);
            }
            return outp;
        }

        static uint StableHash(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h;
        }

        bool PollDiscovery()
        {
            List<Src> incoming;
            lock (_lk)
            {
                if (_discoverResult == null) return false;
                incoming = _discoverResult;
                _discoverResult = null;
            }
            Przeszukane = true;
            List<string> excl;
            lock (_lk) excl = ExcludedDirs.ToList();
            incoming = incoming.Where(s => !excl.Any(e => FileX.PathEqualsOrUnder(s.Dir, e))).ToList();
            // OCHRONA: pusty wynik NIE kasuje listy zrodel (zatrzymalby caly backup na 30+ min).
            if (incoming.Count == 0 && GamesCount + NoweIle > 0)
            {
                Log(Tr("Szukanie nic nie znalazło – zostaje poprzednia lista"), Waga.Uwaga);
                return true;
            }
            incoming = incoming.Where(s => s.Type == "game" || VaultEnabled[s.Type]).ToList();
            incoming = ResolveNameCollisions(incoming);
            // nic bez zgody: znalezione foldery czekaja na wybor w oknie, kopiowane sa tylko zatwierdzone
            var nowe = incoming.Where(s => !Zgodny(s.Dir)).ToList();
            incoming = incoming.Where(s => Zgodny(s.Dir)).ToList();
            lock (_lk) { Sources = incoming; _nowe = nowe; }
            if (nowe.Count > 0) Log(Tr("Znalezione, czekają na Twój wybór: ") + nowe.Count, Waga.Info);
            BuildWatchers();
            try
            {
                List<object> man = new List<object>();
                foreach (Src s in incoming)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["Game"] = s.Game; d["Dir"] = s.Dir; d["Type"] = s.Type; d["Root"] = RootForType(s.Type);
                    man.Add(d);
                }
                Json.Save(ManifestFile, man);
            }
            catch (Exception) { }
            if ((DateTime.Now - _lastRegExport).TotalHours >= 6) { _lastRegExport = DateTime.Now; ExportGameRegistry(); }
            Log(Tr("Pilnowane gry i foldery: ") + GamesCount, Waga.Info);
            ekran.Odswiez();
            try { OfferRestoreFromBackup(); } catch (Exception ex) { Log(Tr("Przywracanie: ") + ex.Message, Waga.Blad); }
            return true;
        }

        // Klucze rejestru gier Unity (HKCU\Software\<firma>) - czesc gier trzyma tam postep.
        void ExportGameRegistry()
        {
            try
            {
                string low = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow");
                if (!Directory.Exists(low) || !LocationChosen()) return;
                string regDir = Path.Combine(VaultRoot, "_Registry");
                foreach (string c in FileX.SafeDirs(low))
                {
                    string company = Path.GetFileName(c);
                    if (InList(LocalLowDeny, company)) continue;
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\" + company))
                    {
                        if (k == null) continue;
                    }
                    FileX.EnsureDir(regDir);
                    Okna.Cicho("reg.exe", "export " + "\"HKCU\\Software\\" + company + "\"" + " " + "\"" + Path.Combine(regDir, FileX.SanitizeName(company) + ".reg") + "\"" + " /y", 20000);
                }
            }
            catch (Exception) { }
        }

        // =====================================================================
        //  WATCHERY
        // =====================================================================
        void ClearWatchers()
        {
            lock (_lk)
            {
                foreach (FileSystemWatcher w in _watchers) { try { w.EnableRaisingEvents = false; w.Dispose(); } catch (Exception) { } }
                _watchers = new List<FileSystemWatcher>();
            }
        }

        void NoteActivity(string path)
        {
            _syncPending = true;
            if (string.IsNullOrEmpty(path)) return;
            string pl = path.ToLowerInvariant();
            lock (_lk)
            {
                foreach (Src s in Sources)
                {
                    string sl = s.Dir.ToLowerInvariant().TrimEnd('\\');
                    if (pl == sl || pl.StartsWith(sl + "\\"))
                    {
                        _lastActivity[sl] = DateTime.UtcNow;
                        // Sync przyrostowy: tylko zmienione zrodla zamiast pelnego skanu wszystkich gier.
                        _dirtyDirs[sl] = true;
                        _reconcileDirty[sl] = true;
                        NoteExactFile(sl, path);
                        break;
                    }
                }
            }
        }

        // Watcher najczesciej wskazuje KONKRETNY plik - zapamietujemy go, zeby SyncSaves mógł doczytać
        // tylko jego stan zamiast przeczesywać cale zrodlo. Gdy nie da sie ustalic, ze to pojedynczy
        // plik (folder, usuniecie, zmiana nazwy), zrodlo wraca do pelnego skanu - bezpieczniejszy wariant.
        // Wywolywane juz w obrebie lock(_lk) z NoteActivity.
        void NoteExactFile(string sl, string path)
        {
            if (_dirtyAll.Contains(sl)) return;
            bool isFile;
            try { isFile = File.Exists(path); } catch { isFile = false; }
            if (!isFile) { _dirtyAll.Add(sl); _dirtyFiles.Remove(sl); return; }
            HashSet<string> set;
            if (!_dirtyFiles.TryGetValue(sl, out set)) { set = new HashSet<string>(StringComparer.OrdinalIgnoreCase); _dirtyFiles[sl] = set; }
            set.Add(path);
        }

        void BuildWatchers()
        {
            ClearWatchers();
            List<string> dirs = new List<string>();
            lock (_lk)
            {
                dirs.AddRange(Sources.Select(s => s.Dir));
                dirs.AddRange(GameRootDirs); dirs.AddRange(WorkRootDirs); dirs.AddRange(UserRootDirs);
            }
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games"));
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games"));
            List<FileSystemWatcher> list = new List<FileSystemWatcher>();
            foreach (string d in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (!Directory.Exists(d)) continue;
                    FileSystemWatcher w = new FileSystemWatcher(d);
                    w.IncludeSubdirectories = true;
                    // DirectoryName - konieczne, by wykrywac zmiane nazwy FOLDERU.
                    w.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size;
                    w.InternalBufferSize = 65536;
                    w.Changed += delegate(object s, FileSystemEventArgs e) { NoteActivity(e.FullPath); };
                    w.Created += delegate(object s, FileSystemEventArgs e) { NoteActivity(e.FullPath); };
                    w.Deleted += delegate(object s, FileSystemEventArgs e) { NoteActivity(e.FullPath); };
                    w.Renamed += delegate(object s, RenamedEventArgs e)
                    {
                        NoteActivity(e.FullPath);
                        string o = e.OldFullPath, n = e.FullPath;
                        Enqueue(delegate { HandleRename(o, n); });
                    };
                    w.EnableRaisingEvents = true;
                    list.Add(w);
                }
                catch (Exception) { }
            }
            // instalowanie gier: nowy folder w bibliotece - program zna nazwe gry, zanim powstana jej pierwsze zapisy
            foreach (string d in (_gameRootsCache ?? new List<string>()).ToList())
                try
                {
                    var w = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.DirectoryName };
                    w.Created += (o, e) => Log(Tr("Nowa gra w bibliotece: ") + e.Name, Waga.Info);
                    w.EnableRaisingEvents = true; list.Add(w);
                }
                catch (Exception) { }
            lock (_lk) _watchers = list;
        }

        // =====================================================================
        //  DAW GUARD
        // =====================================================================
        bool DawRunning()
        {
            if ((DateTime.UtcNow - _dawCacheTime).TotalSeconds < 5) return _dawCache;
            bool run = false;
            try
            {
                foreach (Process p in Process.GetProcesses())
                {
                    string n = p.ProcessName;
                    p.Dispose();
                    if (run) continue;
                    foreach (string pat in DawProcPatterns)
                    {
                        bool m = pat.EndsWith("*") ? n.StartsWith(pat.TrimEnd('*'), StringComparison.OrdinalIgnoreCase) : n.Equals(pat, StringComparison.OrdinalIgnoreCase);
                        if (m) { run = true; break; }
                    }
                }
            }
            catch (Exception) { }
            _dawCache = run;
            _dawCacheTime = DateTime.UtcNow;
            return run;
        }

        void NoteDawFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string pl = path.ToLowerInvariant();
            foreach (string d in DawDenyParts) if (pl.Contains(d)) return;
            foreach (string d in new[] { VaultRoot, WorkVaultRoot, UserVaultRoot }) if (FileX.PathEqualsOrUnder(path, d)) return;
            string ext = Path.GetExtension(pl);
            bool isProj = InList(DawProjectExt, ext), isAudio = InList(DawAudioExt, ext);
            if (!isProj && !isAudio) return;
            // audio tylko przy dzialajacym DAW - flaga lapana TERAZ
            if (!isProj && !DawRunning()) return;
            lock (_dawPending) _dawPending[path] = DateTime.UtcNow;
        }

        void BuildDawWatchers()
        {
            List<string> roots = new List<string> {
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), @"D:\" };
            List<FileSystemWatcher> list = new List<FileSystemWatcher>();
            if (!ProjektyMuzyczne) roots.Clear();
            foreach (string r in roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    FileSystemWatcher w = new FileSystemWatcher(r);
                    w.IncludeSubdirectories = true;
                    w.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size;
                    w.InternalBufferSize = 65536;
                    w.Changed += delegate(object s, FileSystemEventArgs e) { NoteDawFile(e.FullPath); };
                    w.Created += delegate(object s, FileSystemEventArgs e) { NoteDawFile(e.FullPath); };
                    w.Renamed += delegate(object s, RenamedEventArgs e) { NoteDawFile(e.FullPath); };
                    w.EnableRaisingEvents = true;
                    list.Add(w);
                }
                catch (Exception) { }
            }
            lock (_lk) { foreach (var w in _dawWatchers) { w.EnableRaisingEvents = false; w.Dispose(); } _dawWatchers = list; }
            if (!ProjektyMuzyczne) lock (_dawPending) _dawPending.Clear();
        }

        void FlushDawPending()
        {
            List<string> ready = new List<string>();
            DateTime now = DateTime.UtcNow;
            lock (_dawPending)
            {
                if (_dawPending.Count == 0) return;
                foreach (KeyValuePair<string, DateTime> kv in _dawPending.ToList())
                    if ((now - kv.Value).TotalSeconds >= DawSettleSec) { ready.Add(kv.Key); _dawPending.Remove(kv.Key); }
            }
            string dawRoot = Path.Combine(WorkVaultRoot, "_DAW_Przechwycone");
            foreach (string path in ready)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    FileInfo fi = new FileInfo(path);
                    if (fi.Length > MaxFileMBWork * 1048576L) continue;
                    string pl = path.ToLowerInvariant();
                    bool covered = false;
                    lock (_lk) foreach (Src s in Sources) if (pl.StartsWith(s.Dir.ToLowerInvariant().TrimEnd('\\') + "\\")) { covered = true; break; }
                    if (covered) continue;
                    string parent = Path.GetFileName(Path.GetDirectoryName(path));
                    if (string.IsNullOrEmpty(parent)) parent = "_root";
                    string destDir = Path.Combine(dawRoot, FileX.SanitizeName(parent));
                    FileX.EnsureDir(destDir);
                    string dest = Path.Combine(destDir, fi.Name);
                    if (File.Exists(dest))
                    {
                        FileInfo ex = new FileInfo(dest);
                        if (ex.Length == fi.Length && ex.LastWriteTimeUtc == fi.LastWriteTimeUtc) continue;
                    }
                    File.Copy(path, dest, true);
                    try { File.SetLastWriteTimeUtc(dest, fi.LastWriteTimeUtc); } catch (Exception) { }
                    string info = Path.Combine(destDir, "_ZRODLO.txt");
                    string have = FileX.TryRead(info) ?? "";
                    if (!have.Contains(fi.FullName)) File.AppendAllText(info, fi.FullName + "\r\n", FileX.Utf8Bom);
                    TotalCopied++;
                    Log(Tr("Projekt muzyczny: ") + parent + "\\" + fi.Name, Waga.Dobrze);
                }
                catch (Exception ex) { Log(Tr("Nie skopiowano: ") + path + " – " + ex.Message, Waga.Blad); }
            }
        }

        // =====================================================================
        //  AUTO-ROZPOZNAWANIE GIER (pelny ekran = gra)
        // =====================================================================
        void NoteFullscreenExe()
        {
            if (!AutoDetectGames) return;
            try
            {
                int pid = Okna.ProcesNaWierzchu();
                if (pid <= 0 || pid == Okna.Ja) return;
                string exe = Okna.Sciezka(pid);
                if (string.IsNullOrEmpty(exe) || _autoSeenExe.Contains(exe) || _autoPendingExe.ContainsKey(exe)) return;
                if (_autoSzukane.TryGetValue(exe, out var kiedy) && (DateTime.UtcNow - kiedy).TotalMinutes < 10) return;   // wyskakiwanie z gry na chwile
                string pn = Path.GetFileNameWithoutExtension(exe);
                if (Okna.NieGra(exe)) return;
                DateTime od; try { using (var p = Process.GetProcessById(pid)) od = p.StartTime.ToUniversalTime(); } catch (Exception) { od = DateTime.UtcNow.AddMinutes(-2); }
                _autoPendingExe[exe] = od;
                Log(Tr("Nowa gra: ") + pn + Tr(" – poszukam jej zapisów po wyjściu z niej"), Waga.Info);
            }
            catch (Exception) { }
        }

        static string GameRootFromExe(string exe)
        {
            string d = Path.GetDirectoryName(exe);
            string[] climb = { "win64", "win32", "x64", "x86", "binaries", "bin", "shipping", "retail", "game" };
            for (int i = 0; i < 4 && d != null; i++)
            {
                if (InList(climb, Path.GetFileName(d))) d = Path.GetDirectoryName(d); else break;
            }
            return d;
        }

        List<string> ResolveGameSaveDirs(string exe)
        {
            List<string> found = new List<string>();
            if (!File.Exists(exe)) return found;
            string company = null, product = null;
            try { FileVersionInfo vi = FileVersionInfo.GetVersionInfo(exe); company = vi.CompanyName; product = vi.ProductName; } catch (Exception) { }
            string exeName = Path.GetFileNameWithoutExtension(exe);
            string gameRoot = GameRootFromExe(exe);
            string rootLeaf = gameRoot != null ? Path.GetFileName(gameRoot) : null;
            List<string> names = new List<string>();
            foreach (string n in new string[] { product, exeName, rootLeaf })
                if (!string.IsNullOrWhiteSpace(n) && !InList(names, n.Trim())) names.Add(n.Trim());
            string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string[] bases = { Path.Combine(up, @"AppData\LocalLow"), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), docs, Path.Combine(docs, "My Games"), Path.Combine(up, "Saved Games") };
            foreach (string b in bases)
            {
                if (!Directory.Exists(b)) continue;
                try
                {
                    if (!string.IsNullOrWhiteSpace(company))
                    {
                        string cd = Path.Combine(b, company.Trim());
                        if (Directory.Exists(cd))
                        {
                            foreach (string n in names) { string p = Path.Combine(cd, n); if (Directory.Exists(p)) found.Add(p); }
                            if (FileX.SafeFiles(cd).Length > 0) found.Add(cd);
                        }
                    }
                    foreach (string n in names) { string p = Path.Combine(b, n); if (Directory.Exists(p)) found.Add(p); }
                }
                catch (Exception) { }
            }
            if (gameRoot != null && Directory.Exists(gameRoot))
            {
                HashSet<string> ext;
                lock (_lk) ext = new HashSet<string>(SaveFileExt, StringComparer.OrdinalIgnoreCase);
                FileX.Walk(gameRoot, 2, delegate(FileInfo f) { if (ext.Contains(f.Extension)) found.Add(f.DirectoryName); },
                                        delegate(DirectoryInfo d) { if (InList(SaveDirNames, d.Name)) found.Add(d.FullName); });
            }
            return found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        void FlushAutoDetect()
        {
            if (!AutoDetectGames || _autoPendingExe.Count == 0) return;
            string exe = _autoPendingExe.Keys.First(), gra = Path.GetFileName(exe); DateTime od = _autoPendingExe[exe];
            _autoPendingExe.Remove(exe); _autoSzukane[exe] = DateTime.UtcNow;
            List<string> dirs = ResolveGameSaveDirs(exe);
            var podpatrzone = Podpatrz(exe, od, out var niepewne);
            foreach (string d in podpatrzone) if (!dirs.Contains(d, StringComparer.OrdinalIgnoreCase)) dirs.Add(d);
            List<string> covered, excl;
            lock (_lk)
            {
                covered = Sources.Select(s => s.Dir).ToList();
                excl = ExcludedDirs.ToList();
                foreach (var n in niepewne) if (!covered.Any(c => FileX.PathEqualsOrUnder(n.Key, c)) && !_braki.Any(b => b.Key.Equals(n.Key, StringComparison.OrdinalIgnoreCase))) { _braki = _braki.Concat(new[] { n }).ToList(); Log(gra + Tr(": możliwe zapisy, zobacz „Czego brakuje?”: ") + n.Key, Waga.Uwaga); }
            }
            if (dirs.Count == 0) { Log(gra + Tr(": nie znalazłem folderu z zapisami"), Waga.Cicho); return; }   // nastepnym razem poszuka jeszcze raz
            _autoSeenExe.Add(exe);
            // folder w folderze - wystarczy gorny; folder kopii nigdy nie jest zrodlem
            dirs = dirs.Where(d => !dirs.Any(x => x != d && FileX.PathEqualsOrUnder(d, x))).ToList();
            List<string> fresh = dirs.Where(d => !covered.Any(c => FileX.PathEqualsOrUnder(d, c)) && !excl.Any(c => FileX.PathEqualsOrUnder(d, c)) && !WKopii(this, d)).ToList();
            if (fresh.Count == 0) { Log(gra + Tr(": zapisy mają już kopię"), Waga.Cicho); return; }
            foreach (string d in fresh)
            {
                AddToUserConfig(d, "game", false);
                Log(gra + Tr(": znalazłem folder z zapisami ") + d, Waga.Dobrze);
            }
            SyncUserConfig();
            StartDiscovery();
        }

        // Podpatrywanie: pliki zapisane od uruchomienia gry. Pewne sa te, ktore wygladaja na zapisy (rozszerzenie, nazwa pliku albo folderu)
        // i nie naleza do znanych programow; pliki z folderu nazwanego jak gra, ale bez cech zapisu, ida do "Czego brakuje?".
        static readonly Regex WygladaNaZapis = new Regex(@"save|slot|autosave|quick|profile|progress|checkpoint|career|player|world", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex NieZapis = new Regex(@"cache|log|crash|temp|tmp|shader|telemetry|analytics|webview|cef|browser|screenshot|report|dump|update|download", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly string[] NiePliki = { ".log", ".tmp", ".dmp", ".lock", ".etl", ".mdmp", ".txt", ".png", ".jpg", ".exe", ".dll", ".pak", ".lnk", ".url", ".html", ".js" };
        List<string> Podpatrz(string exe, DateTime od, out List<KeyValuePair<string, string>> niepewne)
        {
            string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), gra = GameRootFromExe(exe);
            string produkt = null, firma = null; try { var v = FileVersionInfo.GetVersionInfo(exe); produkt = v.ProductName; firma = v.CompanyName; } catch (Exception) { }
            var nazwy = new[] { Path.GetFileNameWithoutExtension(exe), produkt, firma, gra == null ? null : Path.GetFileName(gra) }.Select(SameZnaki).Where(x => x.Length >= 4).Distinct().ToList();
            HashSet<string> ext; lock (_lk) ext = new HashSet<string>(SaveFileExt, StringComparer.OrdinalIgnoreCase);
            var pewne = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var inne = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var korzenie = new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.Combine(up, @"AppData\LocalLow"), Path.Combine(up, "Saved Games"), docs, gra }
                .Concat(DziwneMiejsca(docs)).Where(x => !string.IsNullOrEmpty(x) && x.TrimEnd('\\').Length > 3 && Directory.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var k in korzenie)
            {
                var korzen = k; bool wGrze = korzen == gra;
                FileX.Walk(korzen, 6, f =>
                {
                    if (f.LastWriteTimeUtc < od || f.Length == 0 || f.Length > MaxFileMB * 1048576L || InList(NiePliki, f.Extension)) return;
                    string dir = f.DirectoryName, wzgl = dir.Substring(Math.Min(dir.Length, korzen.TrimEnd('\\').Length)); if (wzgl.Length == 0 && !wGrze) return;   // luzny plik w Dokumentach nie dodaje calych Dokumentow
                    if (NieZapis.IsMatch(wzgl) || (!wGrze && InList(ScanDenyTop, FirstSeg(dir, korzen)))) return;
                    bool cecha = ext.Contains(f.Extension) || WygladaNaZapis.IsMatch(Path.GetFileNameWithoutExtension(f.Name)) || dir.Split('\\').Any(x => InList(SaveDirNames, x));
                    bool swoj = wGrze || wzgl.Split('\\').Select(SameZnaki).Any(x => x.Length >= 4 && nazwy.Any(n => n.Contains(x) || x.Contains(n)));
                    if (cecha && swoj && wzgl.Length > 0) pewne.Add(dir); else if (swoj || ext.Contains(f.Extension)) inne[dir] = f.Name;
                }, null);
            }
            niepewne = inne.Where(x => !pewne.Any(p => FileX.PathEqualsOrUnder(x.Key, p))).Take(10).ToList();
            return pewne.Where(d => !pewne.Any(x => x != d && FileX.PathEqualsOrUnder(d, x))).ToList();
        }

        // =====================================================================
        //  HEARTBEAT (co 4 s, na watku roboczym)
        // =====================================================================
        void Heartbeat()
        {
            _hbCounter++;
            if (_hbCounter % 5 == 0) SprawdzStary();
            SprawdzPominiete();
            // Transcode guard: TYLKO ffmpeg. Sam dzialajacy serwer Jellyfin nie oznacza transkodowania
            // - wliczanie go blokowalo backup permanentnie.
            bool transcode = false;
            try { Process[] ff = Process.GetProcessesByName("ffmpeg"); transcode = ff.Length > 0; foreach (Process p in ff) p.Dispose(); } catch (Exception) { }
            if (transcode && !_transcodeWas) Log(Tr("Trwa konwersja filmu (ffmpeg) – kopie poczekają"), Waga.Uwaga);
            else if (!transcode && _transcodeWas) Log(Tr("Konwersja skończona – kopie robią się dalej"), Waga.Cicho);
            _transcodeWas = transcode;

            if (_hbCounter % 5 == 0)
            {
                _fsGate = Okna.PelnyEkran();
                if (_fsGate) NoteFullscreenExe();
            }
            bool gameOn = _fsGate || transcode;

            // Reconcile PRZED jakimkolwiek syncem w tym ticku.
            if (SyncDeletions && !gameOn && _hbCounter % (16 / HeartbeatSec) == 0) ReconcileDeletions();

            if (PollDiscovery()) SyncSaves(true);

            if (!StaryDziala) try { FlushDawPending(); } catch (Exception ex) { Log(Tr("Projekty muzyczne: ") + ex.Message, Waga.Blad); }
            if (!gameOn) { try { FlushAutoDetect(); } catch (Exception ex) { Log(Tr("Szukanie gry: ") + ex.Message, Waga.Blad); } }

            DateTime now = DateTime.UtcNow;
            // Straznik zaglodzenia: 2x PollEverySec bez pelnego skanu -> skan mimo gry/transkodowania.
            bool starved = _lastFullSweepUtc != DateTime.MinValue && (now - _lastFullSweepUtc).TotalSeconds >= 2 * PollEverySec;
            if (starved) Log(Tr("Dawno nie było pełnego sprawdzenia – robię je teraz"), Waga.Uwaga);

            if (SyncMode == "onchange")
            {
                // Obserwacja jest na zywo (watcher lapie zmiany od razu), ale wlasciwa synchronizacja
                // czeka co najmniej OnChangeMinIntervalSec od poprzedniej - bez tego kazdy takt
                // heartbeatu (4 s) probowalby kopiowac przy aktywnym zapisie gry.
                bool minelOdstep = (now - _lastSyncUtc).TotalSeconds >= OnChangeMinIntervalSec;
                if (_syncPending && (minelOdstep || starved))
                {
                    if (!transcode || starved) { _syncPending = false; SyncSaves(false); }
                }
                if ((now - _lastFullSweepUtc).TotalSeconds >= PollEverySec && ((!gameOn && !transcode) || starved)) SyncSaves(true);
            }
            else
            {
                int every = SyncMode == "1min" ? 60 : 300;
                if ((now - _lastSyncUtc).TotalSeconds >= every)
                {
                    if (!transcode || starved) { _syncPending = false; SyncSaves(true); }
                }
            }

            int rediscoverTicks = (int)Math.Ceiling(RediscoverMin * 60.0 / HeartbeatSec);
            if (_hbCounter >= rediscoverTicks)
            {
                _hbCounter = 0;
                if (!gameOn) StartDiscovery();
            }
        }

        // =====================================================================
        //  SYNC
        // =====================================================================
        string _powod;   // dlaczego ostatni plik się nie skopiował; null = zajęty przez inny program
        bool CopySafe(string src, string dst)
        {
            // Zapis ATOMOWY: temp + podmiana. Blad (plik zajety przez gre) nie psuje istniejacej kopii.
            string tmp = dst + ".gsvtmp";
            try
            {
                using (FileStream fin = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (FileStream fout = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    Przelej(fin, fout, true);
                if (File.Exists(dst)) File.Replace(tmp, dst, null, true); else File.Move(tmp, dst);
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { int kod = ex.HResult & 0xFFFF; _powod = ex is IOException && (kod == 32 || kod == 33) ? null : ex.Message; return false; }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }

        // Rozmiar taki sam, tylko data inna (Steam Cloud, autosave-tick bez zmiany danych) - bez tego
        // kazde "dotkniecie" pliku robilo zbedna kopie do historii i podbijalo mtime w "current",
        // co wywolywalo petle z zewnetrznym synchronizatorem obserwujacym ten sam folder (np. Echo Sync).
        static bool SameContent(string a, string b)
        {
            try
            {
                using (FileStream fa = File.OpenRead(a))
                using (FileStream fb = File.OpenRead(b))
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                {
                    byte[] ha = sha.ComputeHash(fa);
                    sha.Initialize();
                    byte[] hb = sha.ComputeHash(fb);
                    return ha.SequenceEqual(hb);
                }
            }
            catch { return false; }
        }

        void RotateHistory(string histDir, string rel)
        {
            string dir = Path.Combine(histDir, Path.GetDirectoryName(rel) ?? "");
            if (!Directory.Exists(dir)) return;
            try
            {
                FileInfo[] old = new DirectoryInfo(dir).GetFiles(Path.GetFileName(rel) + ".*.bak").Where(f => BezStempla(f.Name).Equals(Path.GetFileName(rel), StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(f => f.LastWriteTime).Skip(KeepVersions).ToArray();
                foreach (FileInfo o in old) { try { o.Delete(); } catch (Exception) { } }
            }
            catch (Exception) { }
        }

        static string[] ExFor(string type) { return (type == "work" || type == "user") ? ExcludeExtWork : ExcludeExt; }

        void EnumSourceFiles(string dir, string[] exExt, Action<FileInfo> onFile)
        {
            FileX.Walk(dir, -1, delegate(FileInfo f)
            {
                if (InList(exExt, f.Extension) || InList(exExt, f.Name)) return;
                string parent = f.Directory != null ? f.Directory.Name : "";
                if (InList(ExcludeDirs, parent)) return;
                onFile(f);
            }, null);
        }

        // rel(lower) -> rel albo rozmiar; wspolny odczyt dla reconcile i oceny przywracania
        Dictionary<string, FileInfo> RelMap(string baseDir, string[] exExt)
        {
            Dictionary<string, FileInfo> map = new Dictionary<string, FileInfo>();
            if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir)) return map;
            int bl = baseDir.TrimEnd('\\').Length;
            long max = MaxFileMB * 1048576L;
            EnumSourceFiles(baseDir, exExt, delegate(FileInfo f)
            {
                if (f.Name.EndsWith(".gsvtmp")) return;
                if (f.Length > max) return;
                string rel = f.FullName.Substring(bl).TrimStart('\\');
                map[rel.ToLowerInvariant()] = f;
            });
            return map;
        }

        public string CurDir(Src s) { return Path.Combine(Path.Combine(RootForType(s.Type), FileX.SanitizeName(s.Game)), "current"); }

        // 'add' = zrodlo puste; 'replace' = zrodlo ma pliki, ale inne niz kopia; null = nic do przywracania
        string RestoreCandidateMode(string srcDir, string vaultCur, string[] exExt, out int count)
        {
            count = 0;
            Dictionary<string, FileInfo> arc = RelMap(vaultCur, exExt);
            if (arc.Count == 0) return null;
            count = arc.Count;
            Dictionary<string, FileInfo> src = RelMap(srcDir, exExt);
            if (src.Count == 0) return "add";
            foreach (KeyValuePair<string, FileInfo> kv in arc)
            {
                FileInfo sf;
                if (!src.TryGetValue(kv.Key, out sf)) return "replace";
                if (sf.Length != kv.Value.Length) return "replace";
            }
            return null;
        }

        void WriteSourceInfo(string destBase, Src s)
        {
            try
            {
                string info = Path.Combine(destBase, "_ZRODLO.txt");
                string ex = FileX.TryRead(info);
                if (ex != null && ex.Contains(s.Dir)) return;
                string typ = s.Type == "work" ? "praca / program" : s.Type == "user" ? "obserwowany (uzytkownik)" : "gra";
                string[] lines = {
                    "=== VELIVO - informacja o zrodle backupu ===", "",
                    "Gra / program          : " + s.Game,
                    "Typ                    : " + typ,
                    "ORYGINALNA LOKALIZACJA : " + s.Dir,
                    "Kopia zapasowa (tutaj) : " + Path.Combine(destBase, "current"),
                    "Komputer / uzytkownik  : " + Environment.MachineName + " \\ " + Environment.UserName,
                    "Zapisano               : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"), "",
                    "PRZYWRACANIE:",
                    "Skopiuj zawartosc folderu 'current' z powrotem do ORYGINALNEJ LOKALIZACJI powyzej.",
                    "Program pamieta te lokalizacje - wybierz gre w oknie i kliknij Przywroc." };
                FileX.EnsureDir(destBase);
                File.WriteAllLines(info, lines, FileX.Utf8Bom);
                Dictionary<string, object> o = new Dictionary<string, object>();
                o["Game"] = s.Game; o["Type"] = s.Type; o["Dir"] = s.Dir;
                Json.Save(Path.Combine(destBase, "_origin.json"), o);
            }
            catch (Exception) { }
        }

        public void SyncSaves(bool fullSweep)
        {
            if (StaryDziala) return;
            int nr = 0, ile = 0;
            _lastSyncUtc = DateTime.UtcNow;
            if (fullSweep) _lastFullSweepUtc = DateTime.UtcNow;
            bool zatrzymane = Zostalo > 0; if (zatrzymane) fullSweep = false;   // po „Zatrzymaj” same nowe zapisy; reszta dopiero po „Wznów”
            try
            {
                // Dopoki uzytkownik nie potwierdzil lokalizacji - zadnych folderow w tymczasowym miejscu.
                if (!LocationChosen()) { Log(Tr("Nie wybrano jeszcze miejsca na kopie"), Waga.Uwaga); return; }
                FileX.EnsureDir(VaultRoot);
                if (VaultEnabled["work"]) FileX.EnsureDir(WorkVaultRoot);
                if (VaultEnabled["user"]) FileX.EnsureDir(UserVaultRoot);
                List<Src> sources;
                Dictionary<string, bool> dirty;
                Dictionary<string, HashSet<string>> dirtyFilesSnap;
                HashSet<string> dirtyAllSnap;
                lock (_lk)
                {
                    if (Sources.Count == 0) return;
                    sources = new List<Src>(Sources);
                    dirty = _dirtyDirs;
                    _dirtyDirs = new Dictionary<string, bool>();
                    dirtyFilesSnap = _dirtyFiles;
                    _dirtyFiles = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                    dirtyAllSnap = _dirtyAll;
                    _dirtyAll = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                }
                if (!fullSweep)
                {
                    sources = sources.Where(delegate(Src s)
                    {
                        if (dirty.ContainsKey(s.Dir.ToLowerInvariant().TrimEnd('\\'))) return true;
                        return !zatrzymane && !Directory.Exists(CurDir(s)); // nowe zrodlo bez kopii = pierwszy backup od razu
                    }).ToList();
                    if (sources.Count == 0) return;
                }
                nr = 0; ile = sources.Count;
                int copied = 0, failed = 0, tooBig = 0;
                foreach (Src s in sources)
                {
                    int przed = copied, bledy = failed; Krok(Tr("Sprawdzam zmiany"), ++nr, sources.Count, s.Game);
                    string root = RootForType(s.Type);
                    string[] exExt = ExFor(s.Type);
                    string destBase = Path.Combine(root, FileX.SanitizeName(s.Game));
                    string curBase = Path.Combine(destBase, "current");
                    string histBase = Path.Combine(destBase, "history");
                    string dlSeen = s.Dir.ToLowerInvariant();

                    // Brama "oswojenia": swiezy system + puste zrodlo + kopia ma zapisy -> NIE nadpisuj kopii.
                    if (!_seenGames.Contains(dlSeen))
                    {
                        int cnt;
                        string mode = RestoreCandidateMode(s.Dir, curBase, exExt, out cnt);
                        if (mode == "add") continue;
                        MarkSeen(dlSeen);
                    }
                    long maxBytes = ((s.Type == "work" || s.Type == "user") ? MaxFileMBWork : MaxFileMB) * 1048576L;
                    int srcLen = s.Dir.TrimEnd('\\').Length;
                    List<FileInfo> files = new List<FileInfo>();
                    Action<FileInfo> wez = delegate(FileInfo f)
                    {
                        if (f.Length <= maxBytes) { files.Add(f); return; }
                        if (_bigWarned.Add(f.FullName))
                        {
                            tooBig++;
                            Log(s.Game + Tr(": pominięty za duży plik ") + f.Name + " (" + FileX.FormatSize(f.Length) + ")", Waga.Uwaga);
                        }
                    };
                    string sl = s.Dir.ToLowerInvariant().TrimEnd('\\');
                    HashSet<string> exactFiles = null;
                    bool szybko = !fullSweep && !dirtyAllSnap.Contains(sl) && dirtyFilesSnap.TryGetValue(sl, out exactFiles) && exactFiles.Count > 0;
                    if (szybko)
                    {
                        // Watcher wskazal DOKLADNE pliki - stat tylko ich, bez przeczesywania calego zrodla.
                        foreach (string p in exactFiles)
                        {
                            FileInfo f;
                            try { f = new FileInfo(p); } catch { continue; }
                            if (!f.Exists) continue;   // zniknal miedzy zdarzeniem a synchronizacja - nastepny takt to zauwazy
                            if (InList(exExt, f.Extension) || InList(exExt, f.Name)) continue;
                            string parent = f.Directory != null ? f.Directory.Name : "";
                            if (InList(ExcludeDirs, parent)) continue;
                            wez(f);
                        }
                    }
                    else EnumSourceFiles(s.Dir, exExt, wez);
                    foreach (FileInfo f in files)
                    {
                        string rel = f.FullName.Substring(srcLen).TrimStart('\\');
                        string dst = Path.Combine(curBase, rel);
                        FileInfo di = new FileInfo(dst);
                        if (di.Exists && di.Length == f.Length)
                        {
                            if (di.LastWriteTimeUtc == f.LastWriteTimeUtc) continue;
                            if (SameContent(dst, f.FullName))
                            {
                                try { File.SetLastWriteTimeUtc(dst, f.LastWriteTimeUtc); } catch (Exception) { }
                                continue;
                            }
                        }
                        FileX.EnsureDir(Path.GetDirectoryName(dst));
                        bool odlozona = true;   // bez odlozonej starszej wersji nie nadpisuje
                        if (di.Exists)
                        {
                            string stamp = di.LastWriteTime.ToString("yyyyMMdd_HHmmss_fff");
                            string hp = Path.Combine(histBase, rel + "." + stamp + ".bak");
                            try { Directory.CreateDirectory(Path.GetDirectoryName(hp)); File.Copy(dst, hp, true); RotateHistory(histBase, rel); odlozona = true; }
                            catch (Exception ex) { odlozona = false; Log(s.Game + Tr(": nie udało się odłożyć starszej wersji, kopia bez zmian: ") + ex.Message, Waga.Blad); }
                        }
                        Kopiuje(); NazwaPliku(f.Name);
                        if (odlozona && CopySafe(f.FullName, dst))
                        {
                            try { File.SetLastWriteTimeUtc(dst, f.LastWriteTimeUtc); } catch (Exception) { }
                            copied++; TotalCopied++;
                            if (copied - przed <= NajWpisow) Log(s.Game + ": " + rel, Waga.Dobrze); PlikGotowy();
                        }
                        else
                        {
                            // Plik zajety przez gre / blad I/O: log + zrodlo wraca na liste brudnych -> ponowienie.
                            failed++;
                            lock (_lk) _dirtyDirs[s.Dir.ToLowerInvariant().TrimEnd('\\')] = true;
                            _syncPending = true;
                            if (failed - bledy <= NajWpisow) Log(s.Game + (_powod == null ? Tr(": plik zajęty, spróbuję ponownie: ") + rel : Tr(": nie udało się skopiować: ") + rel + " – " + _powod), Waga.Uwaga);
                        }
                    }
                    if (Directory.Exists(destBase)) WriteSourceInfo(destBase, s);
                    if (copied - przed > NajWpisow) Log(s.Game + Tr(": razem skopiowanych plików ") + (copied - przed), Waga.Dobrze);
                    if (copied > przed || failed > bledy) GraGotowa(destBase, s);
                }
                if (MirrorToNuc && !string.IsNullOrEmpty(NucPath))
                {
                    try
                    {
                        if (DrugaDostepna(NucPath))
                        {
                            Krok(Tr("Robię drugą kopię"), 0, 0, NucPath);
                            int n = SkopiujNowsze(VaultRoot, NucPath);
                            Log(Tr("Druga kopia gotowa, nowych plików: ") + n, Waga.Cicho);
                        }
                        else Log(Tr("Miejsce drugiej kopii jest niedostępne: ") + NucPath, Waga.Uwaga);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException)) { Log(Tr("Druga kopia nie powiodła się: ") + ex.Message, Waga.Uwaga); }
                }
                LastSync = DateTime.Now.ToString("HH:mm:ss");
                if (copied > 0) Log(Tr("Skopiowane pliki: ") + copied, Waga.Info);
                if (failed > 0) Log(Tr("Pliki nieskopiowane, do ponowienia: ") + failed, Waga.Uwaga);
                if (tooBig > 0) Log(Tr("Pominięte za duże pliki: ") + tooBig, Waga.Uwaga);
                Postep = null; if (copied > 0) ekran.Odswiez(); else ekran.Stan();
            }
            catch (OperationCanceledException)
            {
                // reszta gier czeka na „Wznów” (gra, która zapisze postęp, jest kopiowana dalej)
                Zostalo = Math.Max(Zostalo, ile - nr + 1);
                Log(Tr("Kopiowanie zatrzymane, zostało gier: ") + Zostalo, Waga.Uwaga); Postep = null; ekran.Odswiez();
            }
            catch (Exception ex) { Log(Tr("Kopia nie powiodła się: ") + ex.Message, Waga.Blad); }
            finally { KoniecPracy(); }
        }

        // =====================================================================
        //  RECONCILE USUNIEC (zrodlo -> kopia, zrodlo jest prawda)
        // =====================================================================
        class DelItem { public string Dl, Key, Rel, Game, ArcPath, SrcPath, Type; }

        void ReconcileDeletions()
        {
            if (!SyncDeletions || StaryDziala) return;
            List<Src> sources;
            Dictionary<string, bool> recDirty;
            lock (_lk)
            {
                if (Sources.Count == 0) return;
                sources = new List<Src>(Sources);
                recDirty = _reconcileDirty;
                _reconcileDirty = new Dictionary<string, bool>();
            }
            try
            {
                List<DelItem> srcDeleted = new List<DelItem>();
                Dictionary<string, object[]> perSource = new Dictionary<string, object[]>();
                _reconcileRun++;
                bool full = _reconcileRun % 10 == 0; // co 10. przebieg pelny skan-siatka
                foreach (Src s in sources)
                {
                    string dlTrim = s.Dir.ToLowerInvariant().TrimEnd('\\');
                    if (!full && !recDirty.ContainsKey(dlTrim)) continue;
                    string[] exExt = ExFor(s.Type);
                    string cur = CurDir(s);
                    string dl = s.Dir.ToLowerInvariant();
                    // Gate uspokojenia: aktywnosc < SettleSeconds temu = trwa zapis, nie oceniamy.
                    DateTime la;
                    lock (_lk) { if (_lastActivity.TryGetValue(dlTrim, out la) && (DateTime.UtcNow - la).TotalSeconds < SettleSeconds) continue; }
                    Dictionary<string, FileInfo> srcMap = RelMap(s.Dir, exExt);
                    Dictionary<string, FileInfo> arcMap = RelMap(cur, exExt);
                    perSource[dl] = new object[] { srcMap, arcMap };
                    Dictionary<string, string> snap;
                    if (!_fileSnapshot.TryGetValue(dl, out snap)) continue; // pierwszy cykl = baseline
                    foreach (string k in snap.Keys.ToList())
                    {
                        if (arcMap.ContainsKey(k) && !srcMap.ContainsKey(k))
                        {
                            string rel = arcMap[k].FullName.Substring(cur.TrimEnd('\\').Length).TrimStart('\\');
                            srcDeleted.Add(new DelItem { Dl = dl, Key = k, Rel = rel, Game = s.Game, ArcPath = arcMap[k].FullName, SrcPath = Path.Combine(s.Dir, rel), Type = s.Type });
                        }
                    }
                }

                // Potwierdzenie dwucyklowe: zapisy atomowe gier (temp+rename) trwaja ms i znikaja z listy.
                Dictionary<string, bool> prevPending = _delPending;
                _delPending = new Dictionary<string, bool>();
                Dictionary<string, Dictionary<string, string>> retain = new Dictionary<string, Dictionary<string, string>>();
                List<DelItem> confirmed = new List<DelItem>();
                foreach (DelItem d in srcDeleted)
                {
                    string id = d.Dl + "|" + d.Key;
                    if (prevPending.ContainsKey(id))
                    {
                        if (!File.Exists(d.SrcPath) && File.Exists(d.ArcPath)) confirmed.Add(d);
                    }
                    else
                    {
                        _delPending[id] = true;
                        if (!retain.ContainsKey(d.Dl)) retain[d.Dl] = new Dictionary<string, string>();
                        retain[d.Dl][d.Key] = d.Rel;
                    }
                }
                srcDeleted = confirmed;
                HashSet<string> delArcKeys = new HashSet<string>();

                if (srcDeleted.Count > 0 && DeletionPolicy == "ask" && Okna.PelnyEkran())
                {
                    // Gra na pelnym ekranie - zadnych okien, pytanie po wyjsciu z gry.
                    foreach (DelItem d in srcDeleted)
                    {
                        _delPending[d.Dl + "|" + d.Key] = true;
                        if (!retain.ContainsKey(d.Dl)) retain[d.Dl] = new Dictionary<string, string>();
                        retain[d.Dl][d.Key] = d.Rel;
                    }
                    srcDeleted = new List<DelItem>();
                }
                if (srcDeleted.Count > 0)
                {
                    string decision = DeletionPolicy == "keep" ? "Keep" : DeletionPolicy == "mirror" ? "Mirror" : ekran.UsunacTezKopie(srcDeleted.Select(d => (d.Game, d.Rel)).ToList()) ? "Mirror" : "Keep";
                    if (decision == "Mirror")
                    {
                        foreach (DelItem d in srcDeleted)
                        {
                            try { if (File.Exists(d.ArcPath)) File.Delete(d.ArcPath); } catch (Exception) { }
                            delArcKeys.Add(d.Dl + "|" + d.Key);
                            Log(d.Game + Tr(": usunięto też z kopii ") + d.Rel, Waga.Uwaga);
                        }
                    }
                    else
                    {
                        foreach (DelItem d in srcDeleted) delArcKeys.Add(d.Dl + "|" + d.Key);
                        Log(Tr("Pliki usunięte w grze zostały w kopii: ") + srcDeleted.Count, Waga.Info);
                    }
                }

                foreach (KeyValuePair<string, object[]> ps in perSource)
                {
                    Dictionary<string, FileInfo> srcMap = (Dictionary<string, FileInfo>)ps.Value[0];
                    Dictionary<string, FileInfo> arcMap = (Dictionary<string, FileInfo>)ps.Value[1];
                    Dictionary<string, string> ns = new Dictionary<string, string>();
                    foreach (string k in srcMap.Keys)
                    {
                        if (delArcKeys.Contains(ps.Key + "|" + k)) continue;
                        if (arcMap.ContainsKey(k)) ns[k] = k;
                    }
                    Dictionary<string, string> r;
                    if (retain.TryGetValue(ps.Key, out r)) foreach (KeyValuePair<string, string> kv in r) ns[kv.Key] = kv.Value;
                    _fileSnapshot[ps.Key] = ns;
                }
                HashSet<string> live = new HashSet<string>(sources.Select(s => s.Dir.ToLowerInvariant()));
                foreach (string dl in _fileSnapshot.Keys.ToList()) if (!live.Contains(dl)) _fileSnapshot.Remove(dl);
            }
            catch (Exception ex) { Log(Tr("Sprawdzanie usuniętych: ") + ex.Message, Waga.Blad); }
        }

        // Zmiana nazwy w zrodle -> przemianuj odpowiednik w kopii (bez kopiowania od nowa).
        void HandleRename(string oldPath, string newPath)
        {
            try
            {
                if (string.IsNullOrEmpty(oldPath) || string.IsNullOrEmpty(newPath)) return;
                string ol = oldPath.ToLowerInvariant();
                List<Src> sources;
                lock (_lk) sources = new List<Src>(Sources);
                foreach (Src s in sources)
                {
                    string d = s.Dir.TrimEnd('\\');
                    string dl = d.ToLowerInvariant();
                    string root = RootForType(s.Type);
                    if (ol == dl)
                    {
                        string newName = Path.GetFileName(newPath);
                        string arcOld = Path.Combine(root, FileX.SanitizeName(s.Game));
                        string arcNew = Path.Combine(root, FileX.SanitizeName(newName));
                        if (Directory.Exists(arcOld) && !Directory.Exists(arcNew)) { try { Directory.Move(arcOld, arcNew); } catch (Exception) { } }
                        string oldKey = s.Dir.ToLowerInvariant();
                        lock (_lk) { s.Dir = newPath; s.Game = newName; }
                        Dictionary<string, string> sn;
                        if (_fileSnapshot.TryGetValue(oldKey, out sn)) { _fileSnapshot[newPath.ToLowerInvariant()] = sn; _fileSnapshot.Remove(oldKey); }
                        Log(Tr("Zmieniona nazwa folderu: ") + newName, Waga.Info);
                        return;
                    }
                    if (ol.StartsWith(dl + "\\"))
                    {
                        string relOld = oldPath.Substring(d.Length).TrimStart('\\');
                        string relNew = newPath.Substring(d.Length).TrimStart('\\');
                        string cur = CurDir(s);
                        string aOld = Path.Combine(cur, relOld), aNew = Path.Combine(cur, relNew);
                        // Tylko folder i tylko na wolne miejsce. Gry zapisuja przez zmiane nazwy (zapis -> zapis.bak, nowy -> zapis):
                        // przenoszenie plikow w kopii gubilo wtedy starsze wersje. Nowa nazwe skopiuje zwykla kopia, stara zostaje.
                        if (Directory.Exists(aOld) && !Directory.Exists(aNew) && Directory.Exists(newPath) && !Directory.Exists(oldPath))
                        {
                            try
                            {
                                Directory.CreateDirectory(Path.GetDirectoryName(aNew)); Directory.Move(aOld, aNew);
                                Log(s.Game + Tr(": zmieniona nazwa ") + relOld + " → " + relNew, Waga.Info);
                            }
                            catch (Exception ex) { Log(Tr("Zmieniona nazwa folderu: ") + ex.Message, Waga.Uwaga); }
                        }
                        return;
                    }
                }
            }
            catch (Exception) { }
        }

        // =====================================================================
        //  OSWOJONE GRY
        // =====================================================================
        void LoadSeen()
        {
            _seenGames.Clear();
            Dictionary<string, object> o = Json.LoadObj(SeenFile);
            if (o != null) foreach (string k in o.Keys) _seenGames.Add(k);
        }

        void MarkSeen(string dirLower)
        {
            if (string.IsNullOrEmpty(dirLower) || !_seenGames.Add(dirLower)) return;
            Dictionary<string, object> h = new Dictionary<string, object>();
            foreach (string k in _seenGames) h[k] = true;
            Json.Save(SeenFile, h);
        }

        // =====================================================================
        //  PRZYWRACANIE
        // =====================================================================
        // Gry i ORYGINALNE lokalizacje odczytane ze skarbca (przetrwa reinstalacje Windows).
        public List<VaultGame> VaultGameFolders()
        {
            List<VaultGame> outp = new List<VaultGame>();
            List<Src> sources;
            lock (_lk) sources = new List<Src>(Sources);
            foreach (string[] rt in new string[][] { new string[] { VaultRoot, "game" }, new string[] { WorkVaultRoot, "work" }, new string[] { UserVaultRoot, "user" } })
            {
                if (!Directory.Exists(rt[0])) continue;
                foreach (string d in FileX.SafeDirs(rt[0]))
                {
                    if (Path.GetFileName(d) == "_Registry") continue;
                    string cur = Path.Combine(d, "current");
                    if (!Directory.Exists(cur)) continue;
                    string dir = null, type = rt[1], game = Path.GetFileName(d);
                    string oj = Path.Combine(d, "_origin.json");
                    Dictionary<string, object> o = Json.LoadObj(oj);
                    if (o != null)
                    {
                        if (Json.Str(Json.Get(o, "Dir")).Length > 0) dir = LocalUserPath(Json.Str(Json.Get(o, "Dir")));
                        if (Json.Str(Json.Get(o, "Type")).Length > 0) type = Json.Str(Json.Get(o, "Type"));
                        if (Json.Str(Json.Get(o, "Game")).Length > 0) game = Json.Str(Json.Get(o, "Game"));
                    }
                    // _ZRODLO.txt ma KAZDA gra (57/57), _origin.json tylko nowsze (33/57).
                    if (dir == null)
                    {
                        string info = FileX.TryRead(Path.Combine(d, "_ZRODLO.txt"));
                        if (info != null)
                            foreach (string ln in info.Split('\n'))
                            {
                                Match m = Regex.Match(ln, @"ORYGINALNA LOKALIZACJA\s*:\s*(.+?)\s*$");
                                if (m.Success) { dir = LocalUserPath(m.Groups[1].Value.Trim()); break; }
                                Match t = Regex.Match(ln, @"Typ\s*:\s*(.+?)\s*$");
                                if (t.Success)
                                {
                                    string tv = t.Groups[1].Value.Trim().ToLowerInvariant();
                                    if (tv.StartsWith("prac")) type = "work"; else if (tv.StartsWith("obserw")) type = "user";
                                }
                            }
                    }
                    if (dir == null)
                    {
                        Src hit = sources.FirstOrDefault(s => FileX.SanitizeName(s.Game) == Path.GetFileName(d));
                        if (hit != null) { dir = hit.Dir; type = hit.Type; }
                    }
                    // Samonaprawa: lokalizacja znana, a _origin.json brak -> dopisz.
                    if (dir != null && !File.Exists(oj))
                    {
                        Dictionary<string, object> no = new Dictionary<string, object>();
                        no["Game"] = game; no["Type"] = type; no["Dir"] = dir;
                        Json.Save(oj, no);
                    }
                    VaultGame vg = new VaultGame();
                    vg.Game = game; vg.Folder = Path.GetFileName(d); vg.Base = d; vg.Cur = cur; vg.Hist = Path.Combine(d, "history"); vg.Dir = dir; vg.Type = type;
                    outp.Add(vg);
                }
            }
            return outp.OrderBy(g => g.Game, StringComparer.OrdinalIgnoreCase).ToList();
        }

        class RestoreCand { public Src M; public string Vault; public int Count; public string Mode; }

        List<RestoreCand> RestoreCandidates()
        {
            List<Src> all = new List<Src>();
            HashSet<string> seen = new HashSet<string>();
            foreach (object o in Json.Arr(Json.Load(ManifestFile)))
            {
                Dictionary<string, object> m = Json.Obj(o);
                string d = Json.Str(Json.Get(m, "Dir"));
                if (d.Length == 0 || !seen.Add(d.ToLowerInvariant().TrimEnd('\\'))) continue;
                all.Add(new Src(Json.Str(Json.Get(m, "Game")), d, Json.Str(Json.Get(m, "Type"), "game")));
            }
            foreach (VaultGame v in VaultGameFolders())
            {
                if (v.Dir == null || DaneVelivo(v.Dir) || !seen.Add(v.Dir.ToLowerInvariant().TrimEnd('\\'))) continue;
                all.Add(new Src(v.Game, v.Dir, v.Type));
            }
            List<RestoreCand> outp = new List<RestoreCand>();
            foreach (Src m in all)
            {
                string vaultCur = CurDir(m);
                int cnt;
                string mode = RestoreCandidateMode(m.Dir, vaultCur, ExFor(m.Type), out cnt);
                if (mode == null) continue;
                outp.Add(new RestoreCand { M = m, Vault = vaultCur, Count = cnt, Mode = mode });
            }
            return outp;
        }

        int RestoreCands(List<RestoreCand> list)
        {
            int ok = 0; PrzygotujMiejsce(list.Select(x => x.M.Dir));
            foreach (RestoreCand t in list)
            {
                try
                {
                    string cel = Dokad(t.M.Dir); FileX.EnsureDir(cel);
                    int bl = t.Vault.TrimEnd('\\').Length;
                    FileX.Walk(t.Vault, -1, delegate(FileInfo f)
                    {
                        string d = Path.Combine(cel, f.FullName.Substring(bl).TrimStart('\\'));
                        try { FileX.EnsureDir(Path.GetDirectoryName(d)); File.Copy(f.FullName, d, true); } catch (Exception) { }
                    }, null);
                    _fileSnapshot.Remove(t.M.Dir.ToLowerInvariant());
                    Log(Tr(Prywatne(t.M.Dir) ? "Przygotowano do przeniesienia: " : "Przywrócono: ") + t.M.Game + " → " + cel, Waga.Dobrze);
                    ok++;
                }
                catch (Exception ex) { Log(Tr("Nie przywrócono: ") + t.M.Game + " – " + ex.Message, Waga.Blad); }
            }
            return ok;
        }

        // Automatycznie: pyta TYLKO o gry nieoswojone na tym systemie, z PUSTYM, ale istniejacym zrodlem.
        void OfferRestoreFromBackup()
        {
            if (Okna.PelnyEkran()) return;
            List<RestoreCand> all = RestoreCandidates().Where(delegate(RestoreCand c)
            {
                string dl = c.M.Dir.ToLowerInvariant();
                return !_seenGames.Contains(dl) && !_restoreDeclined.Contains(dl);
            }).ToList();
            // Zrodlo z plikami = prawda - oswajamy, backup je skopiuje.
            foreach (RestoreCand c in all.Where(x => x.Mode == "replace")) MarkSeen(c.M.Dir.ToLowerInvariant());
            // Odinstalowana gra ma folder USUNIETY - nie nekamy; po reinstalacji folder wroci i zapytamy.
            List<RestoreCand> cands = all.Where(x => x.Mode == "add" && Directory.Exists(x.M.Dir)).ToList();
            if (cands.Count == 0) return;
            List<string> items = cands.Select(c => c.M.Game + " · " + Tr("plików: ") + c.Count).ToList();
            string r = ekran.Pytanie(Tr("Znalazłem zapisy w kopii"), Tr("Te gry nie mają tu zapisów, a są w kopii. Przywrócić postęp?"), items, Tr("Przywróć"), Tr("Nie pytaj o te gry"), Tr("Przypomnij później"));
            if (r == "Yes")
            {
                int n = RestoreCands(cands);
                foreach (RestoreCand c in cands.Where(x => !Prywatne(x.M.Dir))) MarkSeen(c.M.Dir.ToLowerInvariant());
                int reka = cands.Count(x => Prywatne(x.M.Dir)); if (reka > 0) PokazPrzygotowane();
                ekran.Komunikat(Tr("Przywracanie"), (n > reka ? Tr("Przywrócone gry: ") + (n - reka) + "\n\n" : "") + (reka > 0 ? Tr(JakPrzeniesc) : ""));
            }
            else if (r == "No")
            {
                foreach (RestoreCand c in cands) { _restoreDeclined.Add(c.M.Dir.ToLowerInvariant()); MarkSeen(c.M.Dir.ToLowerInvariant()); }
                Log(Tr("Nie przywracam starych zapisów i nie pytam więcej, gier: ") + cands.Count, Waga.Cicho);
            }
        }

        // Przywraca WSZYSTKIE gry ze skarbca do lokalizacji zapisanych w _ZRODLO.txt / _origin.json.
        // Pomija pliki identyczne (rozmiar + data); nadpisywane trafiaja najpierw do historii.
        void InvokeRestoreEverything()
        {
            List<VaultGame> games = VaultGameFolders();
            if (games.Count == 0) { ekran.Komunikat(Tr("Przywracanie"), Tr("Nie ma jeszcze żadnej kopii.")); return; }
            List<VaultGame> known = new List<VaultGame>();
            List<string> items = new List<string>();
            int unknown = 0;
            foreach (VaultGame g in games)
            {
                if (g.Dir == null) { unknown++; continue; }
                if (DaneVelivo(g.Dir)) continue;
                Dictionary<string, FileInfo> arc = RelMap(g.Cur, new string[0]);
                if (arc.Count == 0) continue;
                Dictionary<string, FileInfo> src = RelMap(g.Dir, new string[0]);
                int diff = arc.Count(delegate(KeyValuePair<string, FileInfo> kv)
                {
                    FileInfo sf;
                    return !src.TryGetValue(kv.Key, out sf) || !TenSam(sf, kv.Value);
                });
                if (diff == 0) continue;
                known.Add(g);
                items.Add(g.Game + " · " + Tr("plików: ") + diff + " → " + g.Dir);
            }
            int unk = unknown;
            if (known.Count == 0)
            {
                ekran.Komunikat(Tr("Przywracanie"), Tr("Wszystkie zapisy są już na swoich miejscach.") + (unk > 0 ? "\n" + Tr("Gry bez znanego miejsca: ") + unk : ""));
                return;
            }
            string r = ekran.Pytanie(Tr("Przywrócić wszystko na miejsca?"), Tr("Zapisy tych gier różnią się od kopii. Obecne pliki trafią najpierw do starszych wersji.") + (unk > 0 ? " " + Tr("Pominięte gry bez znanego miejsca: ") + unk : ""), items, Tr("Przywróć wszystko"), null, Tr("Anuluj"));
            if (r != "Yes") return;
            int gamesOk = 0, filesOk = 0, fail = 0;
            int nr = 0; PrzygotujMiejsce(known.Select(x => x.Dir)); bool reka = false;
            foreach (VaultGame g in known)
            {
                Krok(Tr("Przywracam zapisy"), ++nr, known.Count, g.Game);
                Dictionary<string, FileInfo> src = RelMap(g.Dir, new string[0]);
                int bl = g.Cur.TrimEnd('\\').Length, before = fail;
                FileX.Walk(g.Cur, -1, delegate(FileInfo f)
                {
                    string rel = f.FullName.Substring(bl).TrimStart('\\');
                    FileInfo sf;
                    if (src.TryGetValue(rel.ToLowerInvariant(), out sf) && TenSam(sf, f)) return;
                    if (RestoreOneFile(f.FullName, Path.Combine(g.Dir, rel), g.Hist, rel)) { if (!Prywatne(g.Dir)) filesOk++; } else fail++;
                }, null);
                if (Prywatne(g.Dir)) { reka = true; Log(Tr("Przygotowano do przeniesienia: ") + g.Game + " → " + Dokad(g.Dir), Waga.Dobrze); continue; }
                _fileSnapshot.Remove(g.Dir.ToLowerInvariant());
                MarkSeen(g.Dir.ToLowerInvariant());
                if (fail == before) gamesOk++;
                Log(Tr("Przywrócono: ") + g.Game + " → " + g.Dir, Waga.Dobrze);
            }
            Postep = null; int fo = filesOk, go = gamesOk, fl = fail;
            if (reka) PokazPrzygotowane(); ekran.Komunikat(Tr("Przywracanie"), (go > 0 || !reka ? Tr("Przywrócone pliki: ") + fo + " · " + Tr("gry: ") + go : "") + (reka ? "\n" + Tr(JakPrzeniesc) : "") + (fl > 0 ? "\n" + Tr("Nie udało się (szczegóły w Dzienniku): ") + fl : "")); ekran.Odswiez();
        }

        // ZIP i dyski FAT zapisuja czas co 2 s
        static bool TenSam(FileInfo a, FileInfo b) => a.Length == b.Length && Math.Abs((a.LastWriteTimeUtc - b.LastWriteTimeUtc).TotalSeconds) <= 2;

        // Przywraca pliki; istniejacy plik w celu trafia najpierw do historii.
        bool RestoreOneFile(string srcFile, string target, string histBase, string rel)
        {
            try
            {
                if (File.Exists(target) && !string.IsNullOrEmpty(histBase))
                {
                    string stamp = File.GetLastWriteTime(target).ToString("yyyyMMdd_HHmmss_fff");
                    string hp = Path.Combine(histBase, rel + "." + stamp + ".przed-przywroceniem.bak");
                    FileX.EnsureDir(Path.GetDirectoryName(hp));
                    File.Copy(target, hp, true);
                }
                target = Dokad(target); FileX.EnsureDir(Path.GetDirectoryName(target));
                File.Copy(srcFile, target, true);
                NazwaPliku(Path.GetFileName(target)); Bajty(new FileInfo(target).Length); PlikGotowy();
                return true;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Log(Tr("Nie przywrócono: ") + rel + " – " + ex.Message, Waga.Blad);
                return false;
            }
        }

        // =====================================================================
        //  RAPORT
        // =====================================================================
        public void Raport()
        {
            Enqueue(() =>
            {
                try
                {
                    var l = new List<string> { "VELIVO SAVE VAULT – " + Tr("raport kopii zapisów"), Environment.MachineName + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"), "" };
                    var gry = Lista(); long razem = 0;
                    foreach (var typ in new[] { ("game", Tr("Gry"), VaultRoot), ("work", Tr("Praca"), WorkVaultRoot), ("user", Tr("Obserwowane"), UserVaultRoot) })
                    {
                        l.Add("== " + typ.Item2 + " · " + typ.Item3);
                        foreach (var g in gry.Where(x => x.Typ == typ.Item1))
                        {
                            l.Add("  " + g.Nazwa + " · " + (g.Plikow == 0 ? Tr("jeszcze bez kopii") : Tr("plików: ") + g.Plikow + " · " + FileX.FormatSize(g.Rozmiar) + " · " + g.Ostatnia.ToString("yyyy-MM-dd HH:mm")));
                            if (g.Zrodlo != null) l.Add("      " + g.Zrodlo);
                            razem += g.Rozmiar;
                        }
                        l.Add("");
                    }
                    l.Add(Tr("Razem: ") + FileX.FormatSize(razem));
                    var plik = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), Tr("Raport kopii zapisów ") + DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".txt");
                    File.WriteAllLines(plik, l, FileX.Utf8Bom); Okna.Otworz(plik); Log(Tr("Raport: ") + plik, Waga.Info);
                }
                catch (Exception ex) { Log(Tr("Raport nie powstał: ") + ex.Message, Waga.Blad); }
            });
        }

        public string ModeText() => SyncMode == "1min" ? Tr("co 1 minutę") : SyncMode == "5min" ? Tr("co 5 minut") : Tr("od razu po zmianie");
        public string PolicyText() => DeletionPolicy == "mirror" ? Tr("usuń też z kopii") : DeletionPolicy == "ask" ? Tr("pytaj") : Tr("zostaw w kopii");
    }
}
