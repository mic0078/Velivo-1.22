using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Velivo
{
    // Synchronizacja LAN w czasie rzeczywistym dla aktywnego profilu (ustawienia, zakladki, sesja, reguly prywatnosci).
    public partial class MainWindow
    {
        sealed class LanPeerInfo
        {
            public string Id;
            public string Device;
            public string Address;
            public string Profile;
            public string LastType;
            public long LastStamp;
            public DateTime LastSeenUtc;
            public DateTime LanUtc;   // ostatni pakiet z sieci domowej (nie przez internet)
        }

        sealed class LanStatePacket
        {
            public string t { get; set; }      // hello/state
            public string id { get; set; }     // sender id
            public string device { get; set; } // nazwa komputera
            public string profile { get; set; }
            public long ts { get; set; }
            public string key { get; set; }    // MAC pakietu hello
            public string hash { get; set; }   // HMAC stanu do odrzucania duplikatow
            public string nonce { get; set; }
            public string tag { get; set; }
            public string data { get; set; }
            public string pairId { get; set; }
            public string pub { get; set; }
            public string proof { get; set; }
            public string kind { get; set; }   // "phone" - Velivo na Androida (puste - komputer)
            public int part { get; set; }      // media-give: numer kawalka
            public int parts { get; set; }     // media-give: liczba kawalkow
        }

        sealed class LanSyncPayload
        {
            public string settings { get; set; }
            public string bookmarks { get; set; }
            public string session { get; set; }
            public string sessionActive { get; set; }
            public string privacy { get; set; }
            public string profiles { get; set; }
            public string extensions { get; set; }
            public string passwords { get; set; }
            public long changed { get; set; }
            public string pinned { get; set; }             // karty przypiete (adresy); null = starsza wersja bez tej funkcji
            public string banks { get; set; }              // wszystkie profile bankowe (plik -> zawartosc)
            public string bank { get; set; }               // tryb bankowy: haslo (skrot), klucze, karty zaszyfrowane; null = starsza wersja
            public string jellyfin { get; set; }           // serwery Jellyfin (adres + klucz) - inny komputer pyta, czy dodać; null = starsza wersja albo brak
            public Dictionary<string, long> stamps { get; set; }   // 🔄 czas zmiany każdego ustawienia osobno (jak Chrome); null = starsza wersja - wtedy całość wg „changed”
            public string bookmarksDeleted { get; set; }   // usuniete zakladki (url<TAB>czas), zeby usuniecie dzialalo na obu   // kiedy dane na nadawcy ostatnio zmienil uzytkownik (ms UTC); nowsze wygrywa
        }

        static readonly HashSet<string> LanSettingsBlockedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "lanSync",
            "vlcLectorDir",   // folder lektora (np. RAM-dysk Z:) - ustawienie tego komputera, nie przychodzi z innego (synchronizacja kasowała go na NUCBOX)
            "askedDefault",
            "playerSalt",
            "audioOut",
            "cacheDir",          // wlasny folder na smieci - sciezka istnieje tylko na tym komputerze
            "cacheMb",           // rozmiar pamieci podrecznej zalezy od dysku tego komputera
            "torrentDir",        // strefa torrentow - folder na tym komputerze
            "readVoice",         // glos czytania - glosy zainstalowane w Windows sa rozne na kazdym komputerze
            "readerSize",        // rozmiar okna zalezy od ekranu komputera          // glosniki to urzadzenie konkretnego komputera
            "lastDlDir",         // folder (np. dysk Z:) istnieje tylko na tym komputerze
            "lanSyncSilent",
            "vlcLocalName",      // nazwa biblioteki filmow tego komputera - kazdy komputer ma wlasna
            "lanSyncKey",
            "quickAccessTab",
            "language",          // jezyk interfejsu wybiera kazdy komputer sam
            "videoDir",
            "floatBounds",          // foldery sa rozne na kazdym komputerze
        };

        const int LanPort = 41919;
        // 🧩 jeden stały identyfikator komputera (wszystkie programy Velivo, także po ponownym uruchomieniu) - telefon (Pilot) i inne komputery
        //    wysyłają polecenia na identyfikator; losowany przy każdym starcie i inny w każdym programie odcinał „włącz film / kanał” z telefonu
        string _lanId = StalyLanId();
        static string StalyLanId()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Velivo"))
                {
                    if (k.GetValue("LanId") is string id && id.Length == 32) return id;
                    var nowy = Guid.NewGuid().ToString("N"); k.SetValue("LanId", nowy); return nowy;
                }
            }
            catch (Exception) { return Guid.NewGuid().ToString("N"); }
        }
        readonly string _lanDeviceName = Environment.MachineName;
        CancellationTokenSource _lanCts;
        UdpClient _lanRx;
        UdpClient _lanTx;
        DispatcherTimer _lanTick;
        string _lastLanFingerprint = "";
        string _lanFilesStamp;   // czas zapisu i rozmiar plikow ze stanem - bez zmian = nie liczymy odcisku od nowa

        // Tani odcisk "czy cokolwiek sie zmienilo": czas zapisu i rozmiar plikow, z ktorych sklada sie stan LAN.
        // Pozwala co 2 s nie czytac wszystkich plikow, nie serializowac hasel i nie liczyc SHA-256, gdy nic sie nie zmienilo.
        string LanFilesStamp()
        {
            var sb = new StringBuilder();
            var files = new List<string>
            {
                Path.Combine(DataDir, "ustawienia.txt"), Path.Combine(DataDir, "zakladki.txt"), BookmarkTombstonesFile,
                Path.Combine(DataDir, "prywatnosc.txt"), ProfilesFile, ExtensionsSyncListFile, PinnedFile, PasswordVaultFile,
            };   // bez plikow sesji: zmieniaja sie przy kazdej nawigacji, a nie sa czescia odcisku
            try
            {
                if (Directory.Exists(DataDir))
                {
                    files.AddRange(Directory.GetFiles(DataDir, "bank*.json"));
                    files.AddRange(Directory.GetFiles(DataDir, "bank*" + BankTombstoneExt));
                }
            }
            catch (Exception) { }
            foreach (var f in files)
            {
                try { var fi = new FileInfo(f); sb.Append(fi.Exists ? fi.LastWriteTimeUtc.Ticks + ":" + fi.Length : "-").Append('|'); }
                catch (Exception) { sb.Append("?|"); }
            }
            return sb.ToString();
        }

        // Znacznik "kiedy moje dane ostatnio zmienil uzytkownik" (nie import z sieci) - zapisany na dysku,
        // zeby po ponownym uruchomieniu komputer nie udawal, ze ma najnowsze dane.
        static string LanChangeFile { get { return Path.Combine(DataDir, "lan-zmiana.txt"); } }
        long _lanLocalChanged = -1;
        string _lanLocalChangedFp = "";
        DateTime _lanLastPushBack = DateTime.MinValue;

        void LoadLanChange()
        {
            if (_lanLocalChanged >= 0) return;
            _lanLocalChanged = 0;
            try
            {
                var lines = File.Exists(LanChangeFile) ? File.ReadAllLines(LanChangeFile) : new string[0];
                if (lines.Length < 2)
                {
                    // pierwsze uruchomienie z ta funkcja (np. swieza instalacja) albo uszkodzony plik: obecne dane NIE sa
                    // "nowa zmiana" - znacznik 0, zeby nie nadpisaly danych z drugiego komputera
                    SaveLanChange(0, LanContentFingerprint());
                    return;
                }
                long.TryParse(lines[0], out _lanLocalChanged); _lanLocalChangedFp = lines[1];
                // odcisk z poprzedniej wersji (inny sklad: bank, cacheDir/cacheMb) - przeliczamy go bez podbijania znacznika,
                // inaczej kazdy komputer po aktualizacji uznalby sie za "zmieniony teraz" i nadpisal drugi
                if (lines.Length < 3 || lines[2] != LanContentFingerprintVersion)
                    SaveLanChange(LanFingerprintMatchesOldVersion(_lanLocalChangedFp) ? _lanLocalChanged : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), LanContentFingerprint());   // niezapisana prawdziwa zmiana - teraz
            }
            catch (Exception) { }
        }

        // Odcisk TRESCI do znacznika zmian: zakladki, hasla, prywatnosc, profile, dodatki i ustawienia - bez kart
        // (zmieniaja sie ciagle) i bez ustawien samej synchronizacji (wlaczenie sync to nie jest zmiana danych).
        // Bez trybu bankowego: ma wlasny znacznik zmian (BankConfig.Changed) - otwarcie banku na jednym komputerze
        // nie moze robic go "nowszym" dla ustawien, prywatnosci, profili i dodatkow drugiego komputera.
        const string LanContentFingerprintVersion = "2";   // zmiana skladu LanContentFingerprint = nowa wersja (migracja w LoadLanChange)

        string LanContentFingerprint() { return LanContentFingerprint(LanSettingsBlockedKeys, false); }

        // withBank / inny zestaw kluczy - tylko do rozpoznania odcisku zapisanego przez starsza wersje (migracja)
        string LanContentFingerprint(ICollection<string> blockedKeys, bool withBank)
        {
            var settings = string.Join("\n", ReadTextOrEmpty(Path.Combine(DataDir, "ustawienia.txt")).Split('\n')
                .Where(l => { int i = l.IndexOf('='); return i <= 0 || !blockedKeys.Contains(l.Substring(0, i).Trim()); }));
            return Sha256(settings + "\n--\n" + ReadTextOrEmpty(Path.Combine(DataDir, "zakladki.txt")) + "\n--\n" +
                ReadTextOrEmpty(Path.Combine(DataDir, "prywatnosc.txt")) + "\n--\n" + ReadProfilesRegistry() + "\n--\n" +
                ReadTextOrEmpty(ExtensionsSyncListFile) + "\n--\n" + (_lanLegacyNoKeyMode ? "[]" : ExportPasswordsForSync()) + "\n--\n" + ReadTextOrEmpty(PinnedFile) +
                (withBank ? BankSyncTerm() : ""));
        }

        // Odcisk zapisany przez starsza wersje = obecne dane (w obecnym albo starym skladzie: z trybem bankowym, bez nowszych blokad kluczy)?
        bool LanFingerprintMatchesOldVersion(string stored)
        {
            if (LanContentFingerprint() == stored) return true;
            foreach (var added in new[] { new[] { "cacheDir", "cacheMb" }, new[] { "cacheDir", "cacheMb", "readVoice" } })
            {
                var old = new HashSet<string>(LanSettingsBlockedKeys.Where(k => !added.Contains(k, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase);
                if (LanContentFingerprint(old, true) == stored) return true;
            }
            return false;
        }

        // "Pusty" komputer: bez zakladek i bez hasel - jego dane nigdy nie nadpisuja pelnych
        static bool LanStateLooksEmpty(string bookmarks, string passwords)
        {
            return string.IsNullOrWhiteSpace(bookmarks) && (string.IsNullOrWhiteSpace(passwords) || passwords.Trim() == "[]");
        }

        void SaveLanChange(long stamp, string fingerprint)
        {
            _lanLocalChanged = stamp; _lanLocalChangedFp = fingerprint ?? "";
            try { Directory.CreateDirectory(DataDir); File.WriteAllLines(LanChangeFile, new[] { stamp.ToString(CultureInfo.InvariantCulture), _lanLocalChangedFp, LanContentFingerprintVersion }); } catch (Exception) { }
        }
        byte[] _lanEncryptionKey;
        byte[] _lanAuthenticationKey;
        bool _lanLegacyNoKeyMode;
        bool _lanApplying;
        DateTime _lanStartedUtc = DateTime.MinValue;
        DateTime _lastHello = DateTime.MinValue;
        readonly Dictionary<string, LanPeerInfo> _lanPeers = new Dictionary<string, LanPeerInfo>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, long> _lanPeerStamps = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _lanDeviceProfile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, DateTime> _lanProfilePrompted = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> _lanLog = new List<string>();
        DateTime _lanLastRxUtc;
        DateTime _lanLastTxUtc;
        int _lanPacketsRx;
        int _lanPacketsTx;
        int _lanErrors;

        Window _lanDiagWindow;
        TextBlock _lanDiagStatus;
        TextBlock _lanDiagCounters;
        ListBox _lanDiagPeers;
        ListBox _lanDiagLog;
        DispatcherTimer _lanDiagTimer;

        static string ReadTextOrEmpty(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : ""; }
            catch (Exception) { return ""; }
        }

        static string Sha256(string text)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? ""));
            return Convert.ToHexString(bytes);
        }

        // Tryb bankowy w odcisku tylko, gdy jest ustawiony (starsze wersje bez trybu bankowego licza to samo co dawniej)
        string BankSyncTerm()
        {
            if (_lanLegacyNoKeyMode) return "";
            var main = ReadTextOrEmpty(BankFileFor(""));
            var all = ExportBanksForSync();
            if (all.Length == 0) return "";
            // tylko profil glowny -> ten sam odcisk co wczesniej (zgodnosc ze starsza wersja)
            return BankProfiles().Count == 1 && main.Length > 0 ? "\n--bank--\n" + main : "\n--banks--\n" + all;
        }

        // Odcisk do porownania z drugim komputerem: tylko to, co synchronizacja faktycznie przenosi. Ustawienia
        // lokalne komputera (jezyk, foldery, glos, rozmiary okien - LanSettingsBlockedKeys) sa na kazdym inne;
        // liczone w odcisku sprawialy, ze odciski nigdy sie nie zgadzaly i komputery odsylaly sobie stan co 3 s.
        static string SharedLanSettings(string settingsText)
        {
            return string.Join("\n", (settingsText ?? "").Split('\n')
                .Select(l => l.Trim())
                .Where(l => { if (l.Length == 0) return false; int i = l.IndexOf('='); return i <= 0 || !LanSettingsBlockedKeys.Contains(l.Substring(0, i).Trim()); })
                .OrderBy(l => l, StringComparer.Ordinal));
        }

        string CurrentLanFingerprint()
        {
            var settings = SharedLanSettings(ReadTextOrEmpty(Path.Combine(DataDir, "ustawienia.txt")));
            var bookmarks = ReadTextOrEmpty(Path.Combine(DataDir, "zakladki.txt"));
            var privacy = ReadTextOrEmpty(Path.Combine(DataDir, "prywatnosc.txt"));
            var profiles = ReadProfilesRegistry();
            var extensions = ReadTextOrEmpty(ExtensionsSyncListFile);
            var passwords = _lanLegacyNoKeyMode ? "[]" : ExportPasswordsForSync(); // bez sparowania pakiet jest jawny - bez hasel
            // otwarte karty (sesja) nie sa synchronizowane - kazdy komputer ma swoje
            return Sha256(settings + "\n--\n" + bookmarks + "\n--\n" + ReadTextOrEmpty(BookmarkTombstonesFile) + "\n--\n" + privacy + "\n--\n" + profiles + "\n--\n" + extensions + "\n--\n" + passwords + "\n--\n" + ReadTextOrEmpty(PinnedFile) + BankSyncTerm());
        }

        static string FilterLanSettingsForImport(string settingsText)
        {
            if (settingsText == null) return null;
            var lines = settingsText
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(line =>
                {
                    int separator = line.IndexOf('=');
                    if (separator <= 0) return true;
                    var key = line.Substring(0, separator).Trim();
                    return !LanSettingsBlockedKeys.Contains(key);
                });
            return string.Join(Environment.NewLine, lines);
        }

        static string MergeLanSettingsForImport(string remoteSettings, string localSettingsPath)
        {
            var remote = FilterLanSettingsForImport(remoteSettings);
            var localOnly = ReadTextOrEmpty(localSettingsPath)
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(line =>
                {
                    int separator = line.IndexOf('=');
                    return separator > 0 && LanSettingsBlockedKeys.Contains(line.Substring(0, separator).Trim());
                });
            return string.Join(Environment.NewLine, new[] { remote }.Concat(localOnly).Where(x => !string.IsNullOrEmpty(x)));
        }

        static byte[] DeriveLanKeyMaterial(string key)
        {
            return Rfc2898DeriveBytes.Pbkdf2(key, Encoding.UTF8.GetBytes("Velivo LAN sync v1"), 250000, HashAlgorithmName.SHA256, 64);
        }

        void InitializeLanKeys()
        {
            var material = DeriveLanKeyMaterial(_settings.LanSyncKey.Trim());
            _lanEncryptionKey = new byte[32];
            _lanAuthenticationKey = new byte[32];
            Buffer.BlockCopy(material, 0, _lanEncryptionKey, 0, 32);
            Buffer.BlockCopy(material, 32, _lanAuthenticationKey, 0, 32);
            CryptographicOperations.ZeroMemory(material);
        }

        static byte[] LanAssociatedData(LanStatePacket pkt)
        {
            var header = string.Join("\n", pkt.t ?? "", pkt.id ?? "", pkt.device ?? "", pkt.profile ?? "",
                pkt.ts.ToString(CultureInfo.InvariantCulture), pkt.hash ?? "");
            return Encoding.UTF8.GetBytes(header);
        }

        string LanHelloMac(LanStatePacket pkt)
        {
            using (var hmac = new HMACSHA256(_lanAuthenticationKey))
                return Convert.ToBase64String(hmac.ComputeHash(LanAssociatedData(pkt)));
        }

        bool VerifyLanHello(LanStatePacket pkt)
        {
            if (_lanAuthenticationKey == null || string.IsNullOrWhiteSpace(pkt.key)) return false;
            try
            {
                var supplied = Convert.FromBase64String(pkt.key);
                using (var hmac = new HMACSHA256(_lanAuthenticationKey))
                {
                    var expected = hmac.ComputeHash(LanAssociatedData(pkt));
                    return supplied.Length == expected.Length && CryptographicOperations.FixedTimeEquals(supplied, expected);
                }
            }
            catch (FormatException) { return false; }
        }

        string LanFingerprintMac(string fingerprint)
        {
            using (var hmac = new HMACSHA256(_lanAuthenticationKey))
                return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(fingerprint ?? "")));
        }

        void EncryptLanState(LanStatePacket pkt, LanSyncPayload payload)
        {
            // Stan (zakladki, sesja, hasla) szybko przekracza limit pakietu UDP - kompresujemy go przed szyfrowaniem.
            var plain = CompressLanPayload(JsonSerializer.SerializeToUtf8Bytes(payload));
            try
            {
                var nonce = RandomNumberGenerator.GetBytes(12);
                var cipher = new byte[plain.Length];
                var tag = new byte[16];
                using (var gcm = new AesGcm(_lanEncryptionKey, 16))
                    gcm.Encrypt(nonce, plain, cipher, tag, LanAssociatedData(pkt));
                pkt.nonce = Convert.ToBase64String(nonce);
                pkt.tag = Convert.ToBase64String(tag);
                pkt.data = Convert.ToBase64String(cipher);
            }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }

        LanSyncPayload DecryptLanState(LanStatePacket pkt)
        {
            if (_lanEncryptionKey == null || string.IsNullOrWhiteSpace(pkt.nonce) ||
                string.IsNullOrWhiteSpace(pkt.tag) || string.IsNullOrWhiteSpace(pkt.data)) return null;
            var nonce = Convert.FromBase64String(pkt.nonce);
            var tag = Convert.FromBase64String(pkt.tag);
            var cipher = Convert.FromBase64String(pkt.data);
            if (nonce.Length != 12 || tag.Length != 16 || cipher.Length == 0 || cipher.Length > LanStateTcpLimit) return null;   // wiekszy niz UDP przychodzi tylko TCP
            var plain = new byte[cipher.Length];
            try
            {
                using (var gcm = new AesGcm(_lanEncryptionKey, 16))
                    gcm.Decrypt(nonce, cipher, tag, plain, LanAssociatedData(pkt));
                var json = DecompressLanPayload(plain);
                try { return JsonSerializer.Deserialize<LanSyncPayload>(json); }
                finally { if (!ReferenceEquals(json, plain)) CryptographicOperations.ZeroMemory(json); }
            }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }

        static byte[] CompressLanPayload(byte[] json)
        {
            try
            {
                using (var output = new MemoryStream())
                {
                    using (var gzip = new GZipStream(output, CompressionLevel.Optimal, true)) gzip.Write(json, 0, json.Length);
                    return output.ToArray();
                }
            }
            finally { CryptographicOperations.ZeroMemory(json); }
        }

        // Starsze wersje wysylaja czysty JSON (zaczyna sie od '{'), nowe - GZip (naglowek 1F 8B).
        static byte[] DecompressLanPayload(byte[] data)
        {
            if (data.Length < 2 || data[0] != 0x1f || data[1] != 0x8b) return data;
            using (var input = new MemoryStream(data, false))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[8192];
                int read;
                while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    if (output.Length > 8 * 1024 * 1024) throw new InvalidDataException("Stan LAN po rozpakowaniu jest za duży.");
                }
                return output.ToArray();
            }
        }

        bool ShouldShowLanToast()
        {
            return _settings != null && !_settings.LanSyncSilent;
        }

        void LanLog(string line)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(() => LanLog(line))); return; }   // wpis z tła (historia w tle)
            string msg = DateTime.Now.ToString("HH:mm:ss") + "  " + line;
            _lanLog.Add(msg);
            if (_lanLog.Count > 250) _lanLog.RemoveRange(0, _lanLog.Count - 250);
            RefreshLanDiagnosticsUi();
        }

        // 🧩 Odtwarzacz / Przeglądarka nie mają komunikatora - nie zajmują jego portów (błąd 10048 co 15 s u drugiego programu)
        void KomStartWar(bool old = true) { if (Wariant.MaKomunikator) KomStartOwn(old); }

        void StartLanSync()
        {
            if (Wariant.Klawiatura) return;   // ⌨ sama klawiatura nie uzywa sieci - nie zajmuje sieci domowej (prowadzi ja Przegladarka / Odtwarzacz / pelne Velivo)
            StopLanSync(); KomVelivoProwadzi(); if (_komWKomunikatorze) KomPrzejmijPotem();
            if (_settings == null || !_settings.LanSync) { KomStartWar(); return; }   // 💬 komunikator dziala i bez synchronizacji
            if (!LanLeadTake()) { KomStartWar(false); return; }   // 🧩 sieć domową na tym komputerze prowadzi już inny program Velivo (Odtwarzacz / Przeglądarka / pełne) - przejmiemy po jego zamknięciu
            KomStopOld(); KomStartWar(false);   // 💬 komunikator na własnym porcie; 41919 zajmie synchronizacja (pakiety komunikatora przekazuje dalej)
            var kluczDysk = AppSettings.KluczZDysku(DataDir); if (AppSettings.IsLanSyncKeyStrong(kluczDysk)) _settings.LanSyncKey = kluczDysk;   // 🔑 przejmując sieć domową – klucz z dysku (parowanie mógł zrobić inny program Velivo, np. Serwer filmów, który potem oddał sieć Odtwarzaczowi)
            bool hasKey = AppSettings.IsLanSyncKeyStrong(_settings.LanSyncKey);
            _lanLegacyNoKeyMode = !hasKey;
            _lanCts = new CancellationTokenSource();
            try
            {
                if (hasKey) InitializeLanKeys();
                _lanRx = new UdpClient(AddressFamily.InterNetwork).BezResetu();
                _lanRx.Client.ExclusiveAddressUse = false;
                _lanRx.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _lanRx.Client.Bind(new IPEndPoint(IPAddress.Any, LanPort));
                _lanRx.EnableBroadcast = true;
                _lanTx = new UdpClient(AddressFamily.InterNetwork);
                _lanTx.EnableBroadcast = true;
                StartQuickAccessLanListener(_lanCts.Token);
                LanFirewallCheck();
                _ = Task.Run(() => LanListenLoop(_lanCts.Token));
                if (!KomOddany) { KomLoad(); KomStartResend(); if (_komContacts.Count > 0) { KomAnnounce(); KomEnsureTray(); } }
                _lanStartedUtc = DateTime.UtcNow;

                // dane wysylane po zmianie plikow (obserwator), a nie skanowanie co 2 s; zegar tylko przypomina "jestem"
                // i co 5 min sprawdza na wszelki wypadek (zgubione zdarzenie pliku)
                StartLanWatch();
                _lanTick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                _lanTick.Tick += (s, e) =>
                {
                    if (_lanApplying) return;
                    if (!Wariant.Pelne && ++_lanFilmyCheck % 3 == 0 && LanFilmyObok()) { StopLanSync(); LanOddajPorty(); LanLeadWait(); return; }   // 🧩 co 9 s: wystartował program, któremu ten oddaje sieć (LanFilmyObok)
                    ExpireLanPairings();
                    if (_lanLegacyNoKeyMode)
                    {
                        // przed sparowaniem: tylko informacja "jestem, mozna mnie sparowac" - zadnych danych uzytkownika
                        if (DateTime.UtcNow - _lastAnnounce > TimeSpan.FromSeconds(10)) LanBroadcastAnnounce();
                        return;
                    }
                    if (_lanAuthenticationKey != null && DateTime.UtcNow - _lastHello > TimeSpan.FromSeconds(12)) LanBroadcastHello();
                    if (DateTime.UtcNow - _lanLastCheck > TimeSpan.FromMinutes(5)) { _lanDirty = _qaDirty = true; _lanLastCheck = DateTime.UtcNow; }
                    LanSendDirty();
                };
                _lanTick.Start();
                LanLog(hasKey
                    ? L.T("LAN sync uruchomiona na porcie ") + LanPort + " (profil: " + SelectedProfileName + ")."
                    : L.T("LAN sync czeka na sparowanie – dane nie są wysyłane (profil: ") + SelectedProfileName + ").");
                if (hasKey)
                {
                    LanBroadcastHello();
                    LanBroadcastState(true);
                    BroadcastQuickAccessLan();
                }
                else
                {
                    LanBroadcastAnnounce();
                }
            }
            catch (Exception ex) { _lanErrors++; App.LogError(ex); StopLanSync(); LanLog(L.T("Błąd startu LAN sync: ") + ex.Message); KomStartWar(); }
        }

        // 🛡 zapora Windows: program prowadzący sieć domową przyjmuje połączenia od moich komputerów (Szybki Dostęp, pliki, filmy, Pilot) -
        // gdy reguły nie ma (instalacja bez zapory, inny plik programu, blokada z okienka Windows), program sam ją zakłada (jedno „Tak” Windows, najwyżej co 6 h)
        DateTime _lanFwAsked;
        void LanFirewallCheck()
        {
            if (DateTime.UtcNow - _lanFwAsked < TimeSpan.FromHours(6)) return;
            _lanFwAsked = DateTime.UtcNow;
            _ = Task.Run(() =>
            {
                if (KomFirewallOk(LanPort)) return;
                LanLog(L.T("Zapora Windows blokuje Velivo w sieci domowej – otwieram ją. Windows zapyta o zgodę: kliknij „Tak”."));
                var me = Environment.ProcessPath.Replace("'", "''"); var name = Path.GetFileName(me) + " - Velivo";   // ta sama nazwa co reguła instalatora
                var ps = "$p='" + me + "'; Get-NetFirewallApplicationFilter -Program $p -ErrorAction SilentlyContinue | Get-NetFirewallRule | Where-Object { $_.Direction -eq 'Inbound' -and $_.Action -eq 'Block' } | Remove-NetFirewallRule; " +
                         "Remove-NetFirewallRule -DisplayName '" + name + "' -ErrorAction SilentlyContinue; New-NetFirewallRule -DisplayName '" + name + "' -Direction Inbound -Program $p -Action Allow -Profile Any";
                try
                {
                    using var pr = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(ps)))
                        { UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden });
                    pr?.WaitForExit(60000);
                }
                catch (Exception) { }   // brak zgody - komunikat niżej
                LanLog(KomFirewallOk(LanPort) ? L.T("Zapora Windows przepuszcza Velivo w sieci domowej.")
                    : L.T("Zapora Windows nadal blokuje Velivo – inne komputery nie dostaną z tego Szybkiego Dostępu, plików ani filmów (zapytam ponownie za kilka godzin)."));
            });
        }

        // --- wysylanie po zmianie: obserwator plikow danych i Szybkiego Dostepu ---
        FileSystemWatcher _lanWatchData, _lanWatchQa;
        DispatcherTimer _lanDebounce;
        volatile bool _lanDirty, _qaDirty;
        DateTime _lanLastCheck = DateTime.UtcNow;

        void StartLanWatch()
        {
            StopLanWatch();
            _lanDebounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _lanDebounce.Tick += (s, e) => { _lanDebounce.Stop(); LanSendDirty(); };
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ustawienia.txt", "zakladki.txt", "prywatnosc.txt",
                Path.GetFileName(BookmarkTombstonesFile), Path.GetFileName(ProfilesFile), Path.GetFileName(ExtensionsSyncListFile), Path.GetFileName(PinnedFile), Path.GetFileName(PasswordVaultFile) };
            try
            {
                if (Directory.Exists(DataDir))
                {
                    _lanWatchData = new FileSystemWatcher(DataDir) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                    FileSystemEventHandler h = (s, e) => { var n = e.Name ?? ""; if (names.Contains(n) || n.StartsWith("bank", StringComparison.OrdinalIgnoreCase)) LanMarkDirty(false); };
                    _lanWatchData.Changed += h; _lanWatchData.Created += h; _lanWatchData.Deleted += h; _lanWatchData.Renamed += (s, e) => h(s, e);
                    _lanWatchData.EnableRaisingEvents = true;
                }
                if (Directory.Exists(QuickAccessDataDir))
                {
                    _lanWatchQa = new FileSystemWatcher(QuickAccessDataDir) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.DirectoryName };
                    FileSystemEventHandler q = (s, e) => { if (!string.Equals(Path.GetFileName(e.Name ?? ""), "z-sieci.json", StringComparison.OrdinalIgnoreCase)) LanMarkDirty(true); };
                    _lanWatchQa.Changed += q; _lanWatchQa.Created += q; _lanWatchQa.Deleted += q; _lanWatchQa.Renamed += (s, e) => q(s, e);
                    _lanWatchQa.EnableRaisingEvents = true;
                }
            }
            catch (Exception ex) { App.LogError(ex); }   // bez obserwatora - zostaje sprawdzanie co 5 min
        }

        void LanMarkDirty(bool qa)
        {
            if (qa) _qaDirty = true; else _lanDirty = true;
            _qaNetZmiana = true;   // poza domem - przez internet (QuickAccessInternet.cs)
            Dispatcher.BeginInvoke(new Action(() => { if (_lanDebounce == null) return; _lanDebounce.Stop(); _lanDebounce.Start(); }));
        }

        // wysyla tylko to, co sie zmienilo; podczas ogladania (TV, film) czeka - obraz sie nie przycina
        void LanSendDirty()
        {
            if (_lanApplying || _lanLegacyNoKeyMode || _lanEncryptionKey == null) return;   // zmiany wychodzą od razu także w trakcie filmu / TV (mały pakiet po zmianie; wcześniej czekały do końca oglądania - przeglądarki się nie zgrywały)
            if (_lanDirty) { _lanDirty = false; LanBroadcastState(false); }
            if (_qaDirty) { _qaDirty = false; BroadcastQuickAccessLan(); }
            QaNetSprawdz();
        }

        void StopLanWatch()
        {
            try { _lanWatchData?.Dispose(); } catch (Exception) { }
            try { _lanWatchQa?.Dispose(); } catch (Exception) { }
            _lanWatchData = _lanWatchQa = null;
            try { _lanDebounce?.Stop(); } catch (Exception) { }
            _lanDebounce = null;
        }

        // 🧩 jeden program Velivo na komputerze prowadzi sieć domową (port 41919 z ReuseAddress słyszą wszystkie - bez tego podwójne odpowiedzi telefonom);
        // pozostałe co minutę sprawdzają, czy prowadzący się zamknął, i przejmują
        Mutex _lanLead; DispatcherTimer _lanLeadWait; int _lanFilmyCheck;
        bool LanLeadTake()
        {
            if (LanFilmyObok()) { LanLeadWait(); return false; }   // synchronizację przeglądarek prowadzi Przeglądarka albo pełne Velivo
            if (_lanLead != null) return true;
            var m = new Mutex(false, @"Local\Velivo.SiecDomowa");
            bool got;
            try { got = m.WaitOne(0); } catch (AbandonedMutexException) { got = true; }
            if (got) { _lanLead = m; _lanLeadWait?.Stop(); LanLokStop(); LanParujSluchaj(); return true; }
            m.Dispose();
            LanLeadWait();
            return false;
        }
        // 🧩 programy Velivo są równe: sieć domową prowadzi ten, który wystartował pierwszy, drugi przejmuje po jego zamknięciu (żaden nie jest „główny”).
        // Jedyny wyjątek wynika z możliwości: przeglądarki synchronizuje program z przeglądarką; Pilota obsługuje Odtwarzacz obok (PilotLokDalej).
        // 🧩 kto oddaje sieć domową (synchronizację): przeglądarki synchronizuje program z przeglądarką - pełne Velivo, potem Przeglądarka;
        // Odtwarzacz i Serwer filmów prowadzą tylko, gdy żadnej przeglądarki Velivo nie ma (Pilot z telefonu działa wtedy przez Velivo/Odtwarzacz)
        static bool LanFilmyObok() => Wariant.Pelne ? false
            : Wariant.Przegladarka ? ProcesDziala("Velivo")
            : Wariant.Serwer ? ProcesDziala("Velivo") || ProcesDziala("VelivoPrzegladarka") || ProcesDziala("VelivoOdtwarzacz")
            : ProcesDziala("Velivo") || ProcesDziala("VelivoPrzegladarka");
        static bool ProcesDziala(string nazwa)
        {
            var ps = System.Diagnostics.Process.GetProcessesByName(nazwa);
            foreach (var p in ps) p.Dispose();
            return ps.Length > 0;
        }
        // 🤝 parowanie z dowolnego programu Velivo: nieprowadzący prosi prowadzącego (on ma gniazdo sieci domowej) o okno parowania
        static readonly EventWaitHandle LanParuj = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Velivo.Paruj");
        bool _lanParujWatek;
        void LanParujSluchaj()
        {
            if (_lanParujWatek) return; _lanParujWatek = true;
            new Thread(() => { while (true) { LanParuj.WaitOne(); if (_lanLead != null) Dispatcher.BeginInvoke(new Action(() => BeginLanPairing())); } }) { IsBackground = true, Name = "Velivo parowanie" }.Start();
        }
        // ustawienia z dysku (po synchronizacji) - w programie, który odebrał dane, i w pozostałych programach Velivo na tym komputerze
        void LanWczytajUstawienia(bool oldFullLists)
        {
            _settings = AppSettings.Load(DataDir);
            SetWindowTheme(_settings.WindowTheme);
            ApplySettingsToAllTabs();
            UpdateDarkButton();
            ApplyBrowserTheme();
            LoadSitePrivacyRules();
            UpdatePrivacyButton();
            // filtr reklam (ok. 100 tys. regul) przebudowujemy tylko, gdy zmienila sie lista filtrow - jak w Ustawieniach
            if (oldFullLists != _settings.FullFilterLists) { if (_settings.FullFilterLists) StartFilterLists(); else _ = RebuildBlocker(); }
            _ = ApplyExtensionsSyncListAsync();
        }
        // 🧩 sieć domową prowadzi inny program Velivo: co 3 s sprawdzam, czy zapisał dane z innych komputerów, i wczytuję je (zakładki, ustawienia)
        DispatcherTimer _lanDane; string _lanDaneZnak;
        void LanDaneSluchaj()
        {
            if (_lanDane != null) return;
            _lanDaneZnak = VelivoWspolne.Get("dane-zmiana");
            _lanDane = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _lanDane.Tick += (s, e) =>
            {
                LanKomputeryWczytaj();   // komputery w sieci od programu, który prowadzi sieć
                var z = VelivoWspolne.Get("dane-zmiana"); if (z == _lanDaneZnak) return; _lanDaneZnak = z;
                if (_lanLead != null || _settings == null) return;   // sam prowadzę - już wczytane
                LoadBookmarks(); LanWczytajUstawienia(_settings.FullFilterLists);
                if (_lanLok != null && AppSettings.IsLanSyncKeyStrong(_settings.LanSyncKey)) InitializeLanKeys();   // nowy klucz grupy po parowaniu - Pilot i filmy obok dalej się odczytują
            };
            _lanDane.Start();
        }
        void LanLeadWait()
        {
            LanDaneSluchaj();
            if (_lanLeadWait == null || !_lanLeadWait.IsEnabled) LanLog(L.T("Sieć domową prowadzi inny program Velivo na tym komputerze – przejmę ją, gdy się zamknie."));
            if (_lanLeadWait == null)
            {
                _lanLeadWait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };   // przejęcie do 15 s po zamknięciu prowadzącego
                _lanLeadWait.Tick += (s, e) => { if (_lanLead == null && _settings != null && _settings.LanSync && !LanFilmyObok()) StartLanSync(); else LanLokStart(); };   // 🔑 co 15 s także odbiór od prowadzącego – po parowaniu zrobionym w innym programie Velivo
            }
            _lanLeadWait.Start();
            LanLokStart();
        }
        // 🧩 porty Pilota (41916) i filmów w sieci (41917) wolne dla programu, który przejmuje sieć domową (trwające połączenia zostają)
        void LanOddajPorty()
        {
            try { _pilotTcp?.Stop(); } catch (Exception) { }
            _pilotTcp = null;
            try { _filmServer?.Stop(); } catch (Exception) { }
            _filmServer = null;
        }
        // 🧩 programy Velivo na jednym komputerze bez programu „głównego”: sieć domową (port 41919) prowadzi jeden - ten, który akurat działa
        // (Przeglądarka, Odtwarzacz, Serwer filmów albo pełne Velivo). Pozostałe programy z filmami słuchają na 127.0.0.1, prowadzący podaje im
        // listę komputerów (siec-komputery.json) i przekazuje ich pakiety: filmy (biblioteki, „Odtwórz na”, „Oglądaj razem”) i Pilota.
        // Odpowiadają wprost (własne gniazdo wysyłania); prowadzący przestaje wtedy wysyłać stan Pilota telefonowi.
        UdpClient _lanLok; DispatcherTimer _lanLokGra; string _lanLokZnak;
        static string LanLokKlucz(string pid) => "lan-lok-" + pid;
        void LanLokStart()
        {
            if (_lanLok == null && _settings != null && !AppSettings.IsLanSyncKeyStrong(_settings.LanSyncKey)) { var k = AppSettings.KluczZDysku(DataDir); if (AppSettings.IsLanSyncKeyStrong(k)) _settings.LanSyncKey = k; }   // 🔑 klucz z parowania w programie prowadzącym sieć (np. Przeglądarka) – bez niego Odtwarzacz nie odbierał Pilota
            if (Wariant.Pelne || Wariant.Klawiatura || _lanLok != null || _lanRx != null || _settings == null || !AppSettings.IsLanSyncKeyStrong(_settings.LanSyncKey)) return;
            try
            {
                InitializeLanKeys(); _lanLegacyNoKeyMode = false;
                var u = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)).BezResetu(); _lanLok = u;
                _lanTx ??= new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };   // odpowiedzi wprost do komputerów i telefonu
                int lokPort = ((IPEndPoint)u.Client.LocalEndPoint).Port; _lanLokZnak = null; _lanKomputeryCzas = default;   // lista komputerów od nowa z pliku prowadzącego
                void Ogłoś() { var z = Environment.ProcessId + "|" + lokPort + "|" + (_vlcPilotState != null ? "1" : "0"); if (z != _lanLokZnak) { if (_lanLokZnak != null) _pilotClients.Clear(); _lanLokZnak = z; VelivoWspolne.Put(LanLokKlucz(Wariant.Pid), z); } }   // odtwarzacz otwarty/zamknięty: telefon zapisze się od nowa przy najbliższym pakiecie (do 3 s) - bez dwóch stanów naraz
                Ogłoś();
                _lanLokGra = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _lanLokGra.Tick += (s, e) => Ogłoś(); _lanLokGra.Start();   // zapis tylko przy zmianie
                _ = Task.Run(async () =>
                {
                    while (_lanLok == u)
                    {
                        try
                        {
                            var r = await u.ReceiveAsync(); var b = r.Buffer; int nl = Array.IndexOf(b, (byte)'\n');
                            if (nl < 0 || nl > 80) continue;
                            var h = Encoding.ASCII.GetString(b, 0, nl).Split(' ');   // „VPL1 adres port”
                            if (h.Length != 3 || h[0] != "VPL1" || !IPAddress.TryParse(h[1], out var ip) || !int.TryParse(h[2], out var port)) continue;
                            await HandleLanPacketAsync(b.AsSpan(nl + 1).ToArray(), new IPEndPoint(ip, port), false);
                        }
                        catch (ObjectDisposedException) { return; }
                        catch (Exception ex) { if (_lanLok != u) return; App.LogError(ex); }
                    }
                });
            }
            catch (Exception ex) { App.LogError(ex); }
        }
        void LanLokStop()
        {
            var u = _lanLok; if (u == null) return;
            _lanLok = null; try { u.Dispose(); } catch (Exception) { }
            _lanLokGra?.Stop(); _lanLokGra = null;
            try { VelivoWspolne.Put(LanLokKlucz(Wariant.Pid), ""); } catch (Exception) { }
            if (_lanRx == null) { try { _lanTx?.Dispose(); } catch (Exception) { } _lanTx = null; }
        }
        // port programu obok (0 = nie działa); gra = ma otwarty odtwarzacz; czy proces żyje - najwyżej co 5 s
        readonly Dictionary<string, (int Pid, int Port, DateTime At)> _lanLokZywe = new Dictionary<string, (int, int, DateTime)>();
        int LanLokPort(string pid, out bool gra)
        {
            gra = false;
            var v = VelivoWspolne.Get(LanLokKlucz(pid))?.Split('|');
            if (v == null || v.Length < 2 || !int.TryParse(v[0], out var p) || !int.TryParse(v[1], out var port)) return 0;
            gra = v.Length > 2 && v[2] == "1";
            lock (_lanLokZywe)
            {
                if (_lanLokZywe.TryGetValue(pid, out var z) && z.Pid == p && DateTime.UtcNow - z.At < TimeSpan.FromSeconds(5)) return z.Port == port ? port : 0;
                int ok = 0;
                try { using (var pr = System.Diagnostics.Process.GetProcessById(p)) if (!pr.HasExited && pr.ProcessName.Equals(pid, StringComparison.OrdinalIgnoreCase)) ok = port; } catch (Exception) { }
                _lanLokZywe[pid] = (p, ok, DateTime.UtcNow);
                return ok;
            }
        }
        bool LanLokWyslij(int port, byte[] buffer, IPEndPoint remote)
        {
            if (port == 0 || _lanTx == null || remote == null) return false;
            var head = Encoding.ASCII.GetBytes("VPL1 " + remote.Address + " " + remote.Port + "\n");
            var b = new byte[head.Length + buffer.Length]; head.CopyTo(b, 0); buffer.CopyTo(b, head.Length);
            try { _lanTx.Send(b, b.Length, new IPEndPoint(IPAddress.Loopback, port)); return true; } catch (Exception) { return false; }
        }
        // 🎮 Pilot: do programu, w którym gra film; gdy nigdzie nie gra - tu, jeśli ten program ma filmy, inaczej do Odtwarzacza (sterowanie Windows działa w każdym)
        bool PilotLokDalej(byte[] buffer, IPEndPoint remote, string telefon)
        {
            if (_lanRx == null) return false;   // pakiet już przekazany do mnie
            int port = LanLokPort("VelivoOdtwarzacz", out var tamGra);
            if (port == 0 || (Wariant.MaFilmy && !(tamGra && _vlcPilotState == null))) return false;
            try { _pilotTcp?.Stop(); } catch (Exception) { }
            _pilotTcp = null;   // listy Pilota (TCP 41916) obsłuży Odtwarzacz
            if (!LanLokWyslij(port, buffer, remote)) return false;
            Dispatcher.BeginInvoke(new Action(() => _pilotClients.Remove(telefon)));   // stan wysyła teraz Odtwarzacz - ten program przestaje
            return true;
        }
        // 🎬 filmy w sieci: prowadzący bez filmów (Przeglądarka) oddaje je Odtwarzaczowi, a gdy go nie ma - Serwerowi filmów;
        // prowadzący z filmami (pełne Velivo) oddaje tylko odpowiedzi na prośby, których sam nie wysłał (zadał je Odtwarzacz / Serwer obok)
        bool FilmLokDalej(byte[] buffer, IPEndPoint remote, LanFilmMsg odp = null)
        {
            if (_lanRx == null || (Wariant.MaFilmy && (odp == null || FilmMojaOdpowiedz(odp)))) return false;
            foreach (var pid in new[] { "VelivoOdtwarzacz", "VelivoSerwer" })
            {
                if (pid == Wariant.Pid) continue;
                int port = LanLokPort(pid, out _); if (port == 0) continue;
                if (!Wariant.MaFilmy) { try { _filmServer?.Stop(); } catch (Exception) { } _filmServer = null; }   // port filmów 41917 dla programu z filmami
                if (LanLokWyslij(port, buffer, remote)) return true;
            }
            return false;
        }
        // odpowiedź na moją prośbę (albo nie odpowiedź) - zostaje tu
        bool FilmMojaOdpowiedz(LanFilmMsg m)
        {
            try
            {
                switch (m.kind)
                {
                    case "lib": return m.req == null || _libRequests.ContainsKey(m.req);
                    case "folders": return m.items == null || m.req == null || _folderOdp.ContainsKey(m.req);
                    case "upst": case "upok": return m.req == null || _wysylki.ContainsKey(m.req);
                    default: return true;
                }
            }
            catch (Exception) { return true; }   // lista zmieniana w tej chwili - zostaje tu
        }
        // lista komputerów w sieci domowej dla programów obok (prowadzący zapisuje, pozostałe czytają) - „Odtwórz na”, biblioteki innych komputerów, „Wyślij do”
        static string LanKomputeryPlik => Path.Combine(DataDir, "siec-komputery.json");
        static readonly JsonSerializerOptions LanKomputeryJson = new JsonSerializerOptions { IncludeFields = true };
        DateTime _lanKomputeryZapis, _lanKomputeryCzas;
        void LanKomputeryZapisz(bool teraz)
        {
            if (_lanRx == null || (!teraz && DateTime.UtcNow - _lanKomputeryZapis < TimeSpan.FromSeconds(10))) return;
            _lanKomputeryZapis = DateTime.UtcNow;
            List<LanPeerInfo> lista; try { lista = _lanPeers.Values.ToList(); } catch (Exception) { return; }
            _ = Task.Run(() => { try { VelivoData.SafeWrite(LanKomputeryPlik, JsonSerializer.Serialize(lista, LanKomputeryJson)); } catch (Exception) { } });
        }
        void LanKomputeryWczytaj()
        {
            if (_lanRx != null) return;   // sam prowadzę - lista z sieci
            try
            {
                var f = LanKomputeryPlik; if (!File.Exists(f)) return;
                var t = File.GetLastWriteTimeUtc(f); if (t == _lanKomputeryCzas) return; _lanKomputeryCzas = t;
                var lista = JsonSerializer.Deserialize<List<LanPeerInfo>>(File.ReadAllText(f), LanKomputeryJson);
                if (lista == null) return;
                _lanPeers.Clear(); foreach (var p in lista) if (p?.Id != null && p.Id != _lanId) _lanPeers[p.Id] = p;
            }
            catch (Exception) { }
        }
        void LanLeadFree()
        {
            if (_lanLead == null) return;
            try { _lanLead.ReleaseMutex(); } catch (Exception) { }
            _lanLead.Dispose(); _lanLead = null;
        }

        void StopLanSync()
        {
            LanLokStop();   // pośrednik lokalny (127.0.0.1) - wraca w LanLeadWait, gdy dalej nie prowadzę sieci
            LanLeadFree();
            StopLanWatch();
            try { _lanTick?.Stop(); } catch (Exception) { }
            _lanTick = null;
            try { _lanCts?.Cancel(); } catch (Exception) { }
            _lanCts = null;
            StopQuickAccessLanListener();
            try { _lanRx?.Dispose(); } catch (Exception) { }
            try { _lanTx?.Dispose(); } catch (Exception) { }
            _lanRx = null;
            _lanTx = null;
            _lanPeers.Clear();
            _lanPeerStamps.Clear();
            _lanDeviceProfile.Clear();
            _lanProfilePrompted.Clear();
            if (_lanEncryptionKey != null) CryptographicOperations.ZeroMemory(_lanEncryptionKey);
            if (_lanAuthenticationKey != null) CryptographicOperations.ZeroMemory(_lanAuthenticationKey);
            _lanEncryptionKey = null;
            _lanAuthenticationKey = null;
            _lanLegacyNoKeyMode = false;
            ClearLanPairings();
            LanLog("LAN sync zatrzymana.");
        }

        async Task LanListenLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var res = await _lanRx.ReceiveAsync(ct);
                    if (res.Buffer == null || res.Buffer.Length == 0 || res.Buffer.Length > 60000) continue;
                    if (KomUdp(res.Buffer, res.RemoteEndPoint)) continue;   // 💬 komunikator (Komunikator.cs)
                    await HandleLanPacketAsync(res.Buffer, res.RemoteEndPoint, false);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    _lanErrors++;
                    App.LogError(ex);
                    await Dispatcher.InvokeAsync(() => LanLog(L.T("Błąd odbioru LAN: ") + ex.Message));
                    try { await Task.Delay(500, ct); } catch (Exception) { }
                }
            }
        }

        // Jeden pakiet LAN - z UDP albo (gdy stan jest za duzy na UDP) z polaczenia TCP od sparowanego komputera.
        // Pakiet jest sprawdzany tak samo w obu przypadkach (szyfrowanie i uwierzytelnienie parowaniem).
        async Task HandleLanPacketAsync(byte[] buffer, IPEndPoint remote, bool viaTcp)
        {
            var msg = Encoding.UTF8.GetString(buffer);
            var pkt = JsonSerializer.Deserialize<LanStatePacket>(msg);
            Guid senderId;
            if (pkt == null || pkt.id == _lanId || !Guid.TryParseExact(pkt.id, "N", out senderId)) return;
            if (viaTcp && pkt.t != "state") return;   // TCP tylko dla zaszyfrowanego stanu za duzego na UDP
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (pkt.ts < now - 300000 || pkt.ts > now + 300000)
            {
                var skewed = pkt;
                await Dispatcher.InvokeAsync(() => LogLanClockSkew(skewed.device ?? skewed.id, skewed.ts - now));
                return;
            }

            // telefon nigdy nie wysyla stanu (ustawien) - takie pakiety od telefonu odrzucamy; telefon dodaje tylko przez "phone-add" (z pytaniem)
            if (pkt.kind == "phone" && (pkt.t == "state" || pkt.t == "state-plain" || pkt.t == "announce")) return;
            if (pkt.t == "media-ask")   // Filmy i TV bez parowania - zawsze z pytaniem do wlasciciela komputera
            {
                await Dispatcher.InvokeAsync(() => { try { HandleMediaAsk(pkt, remote.Address.ToString()); } catch (Exception ex) { App.LogError(ex); } });
                return;
            }
            if (pkt.t != null && pkt.t.StartsWith("pair-", StringComparison.Ordinal))
            {
                await Dispatcher.InvokeAsync(() => HandleLanPairPacket(pkt, remote.Address.ToString()));
                return;
            }

            if (pkt.t == "hello" || pkt.t == "state" || pkt.t == "state-plain" || pkt.t == "announce")
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    var device = string.IsNullOrWhiteSpace(pkt.device) ? pkt.id : pkt.device.Trim();
                    string previousProfile;
                    bool profileChanged = _lanDeviceProfile.TryGetValue(device, out previousProfile) &&
                        !string.Equals(previousProfile, NormalizeProfileName(pkt.profile ?? "domyslny"), StringComparison.OrdinalIgnoreCase);
                    TryPromptProfileSwitch(pkt, !_lanPeers.ContainsKey(pkt.id), profileChanged);
                    // niesparowany komputer (np. po czystej instalacji) widzi drugi Velivo - proponujemy polaczenie
                    if (_lanLegacyNoKeyMode) OfferLanPairing(pkt);
                });
            }

            LanSyncPayload state = null;
            LanHistoryPayload hist = null;
            LanTabPayload sentTab = null;
            LanPhoneAdd phoneAdd = null;
            LanKbSync kbSync = null;
            LanFilmMsg film = null;
            LanPilotCmd pilot = null;
            if (pkt.t == "rekey")   // nowy klucz grupy - tylko zaszyfrowany obecnym kluczem
            {
                if (_lanLegacyNoKeyMode) return;
                LanRekey rk;
                try { rk = DecryptLanBlob<LanRekey>(pkt); }
                catch (Exception) { return; }
                var rp = pkt;
                await Dispatcher.InvokeAsync(() => HandleLanRekey(rp, rk));
                return;
            }
            if (pkt.t == "dom")   // 🌍 adresy moich serwerów w domu (QuickAccessInternet.cs)
            {
                if (_lanLegacyNoKeyMode) return;
                try { LanSerweryPrzyjmij(pkt, remote); } catch (Exception) { }   // nie od sparowanego komputera
                return;
            }
            if (pkt.t == "film")   // filmy w sieci (LanVideo.cs) - tylko sparowane, zaszyfrowane
            {
                if (FilmLokDalej(buffer, remote)) return;   // ten program nie ma filmów - do Odtwarzacza / Serwera filmów obok
                if (_lanLegacyNoKeyMode) return;
                try { film = DecryptLanBlob<LanFilmMsg>(pkt); }
                catch (CryptographicException) { return; }
                catch (FormatException) { return; }
                catch (JsonException) { return; }
                catch (InvalidDataException) { return; }
                if (film == null) return;
                if (Wariant.MaFilmy && FilmLokDalej(buffer, remote, film)) return;   // odpowiedź dla Odtwarzacza / Serwera obok
            }
            else if (pkt.t == "pilot")   // 🎮 Velivo Pilot z telefonu (Pilot.cs) - tylko sparowane, zaszyfrowane
            {
                if (PilotLokDalej(buffer, remote, pkt.id)) return;   // film gra w Odtwarzaczu obok - Pilot do niego
                if (_lanLegacyNoKeyMode) return;
                try { pilot = DecryptLanBlob<LanPilotCmd>(pkt); }
                catch (Exception) { return; }
                if (pilot == null) return;
            }
            else if (pkt.t == "tab")
            {
                if (_lanLegacyNoKeyMode) return;
                try { sentTab = DecryptLanBlob<LanTabPayload>(pkt); }
                catch (CryptographicException) { return; }
                catch (FormatException) { return; }
                catch (JsonException) { return; }
                catch (InvalidDataException) { return; }
                if (sentTab == null) return;
            }
            else if (pkt.t == "phone-add")   // telefon dodaje zakladki i hasla (LanPhone.cs) - tylko sparowane, zaszyfrowane
            {
                if (_lanLegacyNoKeyMode) return;
                try { phoneAdd = DecryptLanBlob<LanPhoneAdd>(pkt); }
                catch (CryptographicException) { return; }
                catch (FormatException) { return; }
                catch (JsonException) { return; }
                catch (InvalidDataException) { return; }
                if (phoneAdd == null) return;
            }
            else if (pkt.t == "kb")   // 🔄 nauka klawiatury z telefonu (LanPhone.cs) - tylko sparowane, zaszyfrowane
            {
                if (_lanLegacyNoKeyMode) return;
                try { kbSync = DecryptLanBlob<LanKbSync>(pkt); }
                catch (CryptographicException) { return; }
                catch (FormatException) { return; }
                catch (JsonException) { return; }
                catch (InvalidDataException) { return; }
                if (kbSync == null) return;
            }
            else if (pkt.t == "hist")
            {
                if (_lanLegacyNoKeyMode) return;
                try { hist = DecryptLanHistory(pkt); }
                catch (CryptographicException) { return; }
                catch (FormatException) { return; }
                catch (JsonException) { return; }
                catch (InvalidDataException) { return; }
                if (hist == null) return;
            }
            else if (pkt.t == "hello")
            {
                if (_lanLegacyNoKeyMode) return;
                if (!VerifyLanHello(pkt)) { LanRekeyStraggler(pkt); return; }   // dawny klucz (wyłączony przy zmianie) - dostaje obecny
            }
            else if (pkt.t == "state")
            {
                if (_lanLegacyNoKeyMode) return;
                try { state = DecryptLanState(pkt); }
                catch (CryptographicException) { return; }
                catch (FormatException) { return; }
                catch (JsonException) { return; }
                catch (InvalidDataException) { return; }
                if (state == null) return;
            }
            else return;   // announce i jawne state-plain (starsze wersje): tylko propozycja parowania, danych nie przyjmujemy

            _lanPacketsRx++;
            _lanLastRxUtc = DateTime.UtcNow;
            bool isNewPeer = false;
            bool profileChanged = false;
            await Dispatcher.InvokeAsync(() =>
            {
                isNewPeer = TouchLanPeer(pkt, remote, out profileChanged);
                if (remote != null && !string.Equals(pkt.profile ?? "", SelectedProfileName, StringComparison.OrdinalIgnoreCase))   // stan przez internet nigdy nie przełącza profilu (pytanie z pustego komputera przełączało na pusty „Domyślny”)
                    TryPromptProfileSwitch(pkt, isNewPeer, profileChanged);
            });

            if (!string.Equals(pkt.profile ?? "", SelectedProfileName, StringComparison.OrdinalIgnoreCase)) return;

            if (pkt.t == "film")
            {
                var fm = film; var fp = pkt;
                await Dispatcher.InvokeAsync(() => ReceiveLanFilm(fp, fm));
                return;
            }
            if (pkt.t == "pilot")
            {
                var pc = pilot; var pp = pkt; var ep = remote;
                await Dispatcher.InvokeAsync(() => ReceivePilot(pp, pc, ep));
                return;
            }
            if (pkt.t == "kb")
            {
                var kb = kbSync; var kp = pkt;
                await Dispatcher.InvokeAsync(() => { try { ReceiveKbSync(kp, kb); } catch (Exception ex) { App.LogError(ex); } });
                return;
            }
            if (pkt.t == "phone-add")
            {
                var pa = phoneAdd; var pp = pkt;
                await Dispatcher.InvokeAsync(() => ReceivePhoneAdd(pp, pa));
                return;
            }
            if (pkt.t == "tab")
            {
                var st = sentTab; var sp = pkt;
                await Dispatcher.InvokeAsync(() => ReceiveLanTab(sp, st));
                return;
            }
            if (pkt.t == "hist")
            {
                var h = hist;
                await Dispatcher.InvokeAsync(() => ApplyLanHistory(h));
                return;
            }
            if (pkt.t == "hello")
            {
                if (remote != null) await Dispatcher.InvokeAsync(() => LanSerweryWyslij(pkt.id, remote, pkt.kind == "phone"));
                await Dispatcher.InvokeAsync(() => { LanBroadcastState(isNewPeer); LanBroadcastHistory(isNewPeer); if (isNewPeer) LanMarkDirty(true); });
                return;
            }
            if (pkt.t == "state" || pkt.t == "state-plain")
            {
                var statePacket = pkt;
                var statePayload = state;
                await Dispatcher.InvokeAsync(() => ApplyLanState(statePacket, statePayload));
            }
        }

        bool TouchLanPeer(LanStatePacket pkt, IPEndPoint ep, out bool profileChanged)
        {
            profileChanged = false;
            bool isNew = false;
            LanPeerInfo p;
            if (!_lanPeers.TryGetValue(pkt.id, out p))
            {
                p = new LanPeerInfo { Id = pkt.id };
                _lanPeers[pkt.id] = p;
                LanLog(L.T("Wykryto urządzenie: ") + pkt.id.Substring(0, 8));
                isNew = true;
            }
            var normalizedProfile = NormalizeProfileName(pkt.profile ?? "domyslny");
            if (!string.IsNullOrWhiteSpace(p.Profile) && !string.Equals(p.Profile, normalizedProfile, StringComparison.OrdinalIgnoreCase))
                profileChanged = true;

            var device = string.IsNullOrWhiteSpace(pkt.device) ? pkt.id : pkt.device.Trim();
            string oldDeviceProfile;
            if (_lanDeviceProfile.TryGetValue(device, out oldDeviceProfile) && !string.Equals(oldDeviceProfile, normalizedProfile, StringComparison.OrdinalIgnoreCase))
                profileChanged = true;
            _lanDeviceProfile[device] = normalizedProfile;

            p.Device = pkt.kind == "phone" && !device.StartsWith("📱", StringComparison.Ordinal) ? "📱 " + device : device;   // telefon widoczny jako 📱 (lista urzadzen, "Wyslij do")
            if (ep != null && pkt.kind == "phone" && ep.Port != LanPort) p.Address = "?";   // 🌍 Pilot przez mój serwer (KomunikatorPilot.cs): telefon w domu nadaje zawsze z portu 41919 - adres serwera to nie telefon, nic tam nie wysyłam
            else if (ep != null || p.Address == null) p.Address = ep != null ? ep.Address + ":" + ep.Port : "?";   // stan przez internet (bez adresu) nie zamazuje adresu w sieci domowej - inaczej Szybki Dostęp i pliki między komputerami stawały
            if (ep != null && (pkt.kind != "phone" || ep.Port == LanPort)) p.LanUtc = DateTime.UtcNow;
            p.Profile = normalizedProfile;
            p.LastType = pkt.t ?? "?";
            p.LastStamp = pkt.ts;
            p.LastSeenUtc = DateTime.UtcNow;
            LanKomputeryZapisz(isNew);   // lista dla programów Velivo obok
            RefreshLanDiagnosticsUi();
            return isNew;
        }

        void TryPromptProfileSwitch(LanStatePacket pkt, bool isNewPeer, bool profileChanged)
        {
            if (pkt.kind == "phone") return;   // telefon nigdy nie zmienia profilu komputera (i nie wywoluje pytan z dzwiekiem)
            var target = NormalizeProfileName(pkt.profile ?? "domyslny");
            if (string.Equals(target, SelectedProfileName, StringComparison.OrdinalIgnoreCase)) return;

            // Podczas dolaczania pytamy tylko dolaczajaca maszyne. Dla stalej pracy pytamy po wykryciu zmiany trybu na peerze.
            bool joiningPrompt = isNewPeer && (DateTime.UtcNow - _lanStartedUtc) < TimeSpan.FromSeconds(45);
            if (!joiningPrompt && !profileChanged) return;

            var device = string.IsNullOrWhiteSpace(pkt.device) ? pkt.id : pkt.device.Trim();
            if (string.Equals(device, _lanDeviceName, StringComparison.OrdinalIgnoreCase)) return;

            var key = device + "|" + target;
            DateTime last;
            if (_lanProfilePrompted.TryGetValue(key, out last) && DateTime.UtcNow - last < TimeSpan.FromMinutes(2)) return;
            _lanProfilePrompted[key] = DateTime.UtcNow;

            string mode = joiningPrompt ? L.T("Dołączyłeś do sieci z innym trybem pracy.") : L.T("Wykryto zmianę trybu pracy na innym urządzeniu.");
            var ans = MessageBox.Show(this,
                mode + L.T("\n\nUrządzenie: ") + device +
                L.T("\nWykryty profil: ") + target +
                L.T("\nAktualny profil: ") + SelectedProfileName +
                L.T("\n\nPrzełączyć się na profil \"") + target + L.T("\", aby zachować synchronizację LAN?"),
                "Synchronizacja LAN", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ans == MessageBoxResult.Yes)
                SwitchProfile(target);
        }

        void LanBroadcastHello()
        {
            if (_lanRx == null || _lanTx == null || _lanAuthenticationKey == null) return;   // synchronizację wysyła tylko program, który prowadzi sieć domową
            _lastHello = DateTime.UtcNow;
            var pkt = new LanStatePacket
            {
                t = "hello",
                id = _lanId,
                device = _lanDeviceName,
                profile = SelectedProfileName,
                ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };
            pkt.key = LanHelloMac(pkt);
            LanSend(pkt);
        }

        DateTime _lastAnnounce;

        // Jedyny pakiet wysylany przed sparowaniem: identyfikator, nazwa komputera i profil - bez ustawien, zakladek, kart i hasel.
        void LanBroadcastAnnounce()
        {
            if (_lanRx == null || _lanTx == null || !_lanLegacyNoKeyMode) return;
            _lastAnnounce = DateTime.UtcNow;
            LanSend(new LanStatePacket
            {
                t = "announce",
                id = _lanId,
                device = _lanDeviceName,
                profile = SelectedProfileName,
                ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            });
        }

        // wyslij = false: sam pakiet z bieżącym stanem (synchronizacja przez internet, QuickAccessInternet.cs) - bez wysyłania i bez oznaczania zmian jako wysłane
        LanStatePacket LanBroadcastState(bool force, bool wyslij = true)
        {
            if (_lanRx == null || _lanTx == null || _lanApplying) return null;   // inne programy Velivo obok: dane z plików wysyła prowadzący
            // bez sparowania nie wysylamy zadnych danych (dawniej jawny pakiet state-plain) - tylko LanBroadcastAnnounce
            if (_lanLegacyNoKeyMode || _lanEncryptionKey == null || _lanAuthenticationKey == null) return null;
            // nic sie nie zmienilo od ostatniego wyslania - pomijamy czytanie plikow i liczenie odcisku (co 2 s)
            var filesStamp = LanFilesStamp();
            if (!force && _lastLanFingerprint.Length > 0 && filesStamp == _lanFilesStamp) return null;
            if (wyslij) _lanFilesStamp = filesStamp;
            var settings = ReadTextOrEmpty(Path.Combine(DataDir, "ustawienia.txt"));
            var bookmarks = ReadTextOrEmpty(Path.Combine(DataDir, "zakladki.txt"));
            var session = ReadTextOrEmpty(Path.Combine(DataDir, "sesja.txt"));
            var sessionActive = ReadTextOrEmpty(Path.Combine(DataDir, "sesja.txt.aktywna"));
            var privacy = ReadTextOrEmpty(Path.Combine(DataDir, "prywatnosc.txt"));
            var profiles = ReadProfilesRegistry();
            var extensions = ReadTextOrEmpty(ExtensionsSyncListFile);
            var passwords = _lanLegacyNoKeyMode ? "[]" : ExportPasswordsForSync(); // bez sparowania pakiet jest jawny - bez hasel

            var fingerprint = CurrentLanFingerprint();
            // dane rozne od ostatnio zapamietanych = zmiana zrobiona tu, przez uzytkownika -> nowy znacznik czasu
            LoadLanChange();
            var contentFp = LanContentFingerprint();
            if (contentFp != _lanLocalChangedFp) SaveLanChange(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), contentFp);
            if (!force && fingerprint == _lastLanFingerprint) return null;
            // pulsujemy tylko, gdy wysylamy rzeczywista zmiane (nie przy okresowym przypomnieniu tego samego stanu)
            if (wyslij && fingerprint != _lastLanFingerprint) TrayPulse(2);
            if (wyslij) _lastLanFingerprint = fingerprint;

            var pkt = new LanStatePacket
            {
                t = _lanLegacyNoKeyMode ? "state-plain" : "state",
                id = _lanId,
                device = _lanDeviceName,
                profile = SelectedProfileName,
                ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                hash = _lanLegacyNoKeyMode ? Sha256(fingerprint) : LanFingerprintMac(fingerprint),
            };
            var payload = new LanSyncPayload
            {
                settings = settings,
                bookmarks = bookmarks,
                session = session,
                sessionActive = sessionActive,
                privacy = privacy,
                profiles = profiles,
                extensions = extensions,
                passwords = passwords,
                changed = _lanLocalChanged,
                stamps = LanStampsNow(LanUnits(settings, privacy, profiles, extensions, ReadTextOrEmpty(PinnedFile))),
                bookmarksDeleted = ReadTextOrEmpty(BookmarkTombstonesFile),
                pinned = ReadTextOrEmpty(PinnedFile),
                bank = _lanLegacyNoKeyMode ? null : ReadTextOrEmpty(BankFileFor("")),   // tylko w zaszyfrowanym pakiecie
                banks = _lanLegacyNoKeyMode ? null : ExportBanksForSync(),               // wszystkie profile bankowe
                jellyfin = _lanLegacyNoKeyMode ? null : JellyfinForSync(),               // klucze Jellyfin tylko w zaszyfrowanym pakiecie
            };
            if (_lanLegacyNoKeyMode)
            {
                pkt.data = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(payload));
            }
            else
            {
                EncryptLanState(pkt, payload);
            }
            if (!wyslij) return pkt;
            LanSend(pkt);
            LanSendNet(pkt);
            return pkt;
        }

        // 🌍 synchronizacja przez internet: ten sam zaszyfrowany stan (klucz z powiązania komputerów - serwer go nie odczyta) do moich komputerów
        // poza domem, przez serwer (pośrednika), tymi samymi drogami co wiadomości; w domu wystarcza zwykła synchronizacja
        void LanSendNet(LanStatePacket pkt)
        {
            if (pkt.t != "state") return;
            var json = JsonSerializer.Serialize(pkt);
            if (!_komLoaded) return;
            var r = KomSyncOut(json); if (r != null) LanLog(r);
        }

        void LanSend(LanStatePacket pkt)
        {
            if (_lanTx == null) return;
            try
            {
                var data = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(pkt));
                if (data.Length > 60000 && pkt.t == "state")
                {
                    // zaszyfrowany stan (np. z trybem bankowym) jest za duzy na jeden pakiet UDP - wysylamy go TCP do sparowanych komputerow
                    SendLanStateOverTcp(data);
                    return;
                }
                if (data.Length > 60000)
                {
                    _lanErrors++;
                    LanLog(L.T("Nie wysłano pakietu LAN: przekracza limit UDP (") + data.Length.ToString("N0") + " B).");
                    return;
                }
                foreach (var target in LanTargets())
                    _ = _lanTx.SendAsync(data, data.Length, new IPEndPoint(target, LanPort));
                LanSlowly(_lanTx, data, LanSweep(pkt.t), LanPort);
                _lanPacketsTx++;
                _lanLastTxUtc = DateTime.UtcNow;
                RefreshLanDiagnosticsUi();
            }
            catch (Exception ex) { _lanErrors++; App.LogError(ex); LanLog(L.T("Błąd nadawania LAN: ") + ex.Message); }
        }

        const int LanStateTcpLimit = 8 * 1024 * 1024;
        int _lanTcpReceiving;   // ile duzych stanow LAN jest wlasnie odbieranych przez TCP

        // Stan za duzy na UDP: ten sam zaszyfrowany pakiet idzie TCP (port LAN, sluchacz Szybkiego Dostepu)
        // do komputerow widzianych w ostatnich 30 s. Odbiorca sprawdza go tak samo jak pakiet UDP.
        void SendLanStateOverTcp(byte[] data)
        {
            if (data.Length > LanStateTcpLimit)
            {
                _lanErrors++;
                LanLog(L.T("Nie wysłano pakietu LAN: przekracza limit UDP (") + data.Length.ToString("N0") + " B).");
                return;
            }
            var token = _lanCts != null ? _lanCts.Token : CancellationToken.None;
            var header = JsonSerializer.SerializeToUtf8Bytes(new QuickAccessLanHeader { Type = "lan-state", Id = _lanId, Length = data.Length });
            int sent = 0;
            foreach (var peer in _lanPeers.Values.Where(peer => DateTime.UtcNow - peer.LastSeenUtc < TimeSpan.FromSeconds(30)).ToList())
            {
                int separator = (peer.Address ?? "").LastIndexOf(':');
                IPAddress address;
                if (separator <= 0 || !IPAddress.TryParse(peer.Address.Substring(0, separator), out address)) continue;
                _ = SendLanStateTcpAsync(address, header, data, token);
                sent++;
            }
            if (sent == 0) return;
            _lanPacketsTx++;
            _lanLastTxUtc = DateTime.UtcNow;
            RefreshLanDiagnosticsUi();
        }

        async Task SendLanStateTcpAsync(IPAddress address, byte[] header, byte[] data, CancellationToken token)
        {
            try
            {
                using (var client = new TcpClient(AddressFamily.InterNetwork))
                {
                    using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        connectTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                        await client.ConnectAsync(address, LanPort, connectTimeout.Token);
                    }
                    using (var stream = client.GetStream())
                    {
                        var length = BitConverter.GetBytes(header.Length);
                        await stream.WriteAsync(length, 0, length.Length, token);
                        await stream.WriteAsync(header, 0, header.Length, token);
                        await stream.WriteAsync(data, 0, data.Length, token);
                    }
                }
            }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested || ex is OperationCanceledException or SocketException) return;   // urządzenie wyłączone / nie odpowiada w 5 s - to nie błąd Velivo
                _lanErrors++;
                App.LogError(ex);
                await Dispatcher.InvokeAsync(() => LanLog(L.T("Błąd nadawania LAN: ") + ex.Message));
            }
        }

        async Task ReceiveLanStateTcpAsync(NetworkStream stream, QuickAccessLanHeader header, IPEndPoint remote, CancellationToken token)
        {
            if (!Guid.TryParseExact(header.Id, "N", out _) || header.Id == _lanId || header.Length <= 60000 || header.Length > LanStateTcpLimit) return;
            // duze dane (do 8 MB) przyjmujemy tylko od komputera, ktory w ostatnich 30 s przyslal poprawnie podpisany pakiet
            // (sparowany) i z tego samego adresu - id jest jawne w pakietach, wiec samo id nie wystarcza; tresc i tak jest potem
            // sprawdzana kluczem. Najwyzej 2 odbiory naraz - obcy komputer nie zajmie pamieci wieloma polaczeniami.
            bool known = false;
            await Dispatcher.InvokeAsync(() =>
            {
                LanPeerInfo peer;
                known = _lanEncryptionKey != null && remote != null && _lanPeers.TryGetValue(header.Id, out peer) &&
                    DateTime.UtcNow - peer.LastSeenUtc < TimeSpan.FromSeconds(30) &&
                    (peer.Address ?? "").StartsWith(remote.Address + ":", StringComparison.Ordinal);
            });
            if (!known) return;
            if (Interlocked.Increment(ref _lanTcpReceiving) > 2) { Interlocked.Decrement(ref _lanTcpReceiving); return; }
            byte[] data;
            try
            {
                data = new byte[header.Length];
                int got = 0;
                using (var total = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    total.CancelAfter(TimeSpan.FromMinutes(3));   // calosc: 8 MB w 3 min = ok. 370 kb/s - wystarczy nawet dla slabego Wi-Fi (licznik nie zalezy od zegara systemowego)
                    while (got < data.Length)
                    {
                        using (var idle = CancellationTokenSource.CreateLinkedTokenSource(total.Token))
                        {
                            idle.CancelAfter(TimeSpan.FromSeconds(15));   // limit BEZCZYNNOSCI: wolne lacze dziala, zawieszone polaczenie nie
                            int n;
                            try { n = await stream.ReadAsync(data, got, data.Length - got, idle.Token); }
                            catch (OperationCanceledException) { return; }
                            if (n <= 0) return;
                            got += n;
                        }
                    }
                }
            }
            finally { Interlocked.Decrement(ref _lanTcpReceiving); }
            await HandleLanPacketAsync(data, remote, true);
        }

        void ApplyLanState(LanStatePacket pkt, LanSyncPayload state)
        {
            // dane przyjmujemy tylko z zaszyfrowanego i uwierzytelnionego pakietu od sparowanego komputera
            if (pkt == null || pkt.t != "state" || _lanLegacyNoKeyMode || _lanEncryptionKey == null) return;
            long lastStamp;
            if (_lanPeerStamps.TryGetValue(pkt.id, out lastStamp) && pkt.ts <= lastStamp) return;
            if (!string.IsNullOrEmpty(state?.jellyfin)) JellyfinFromSync(state.jellyfin, string.IsNullOrWhiteSpace(pkt.device) ? "?" : pkt.device.Trim());   // poza odciskiem - także przy reszcie bez zmian
            var localFingerprint = CurrentLanFingerprint();
            var localHash = LanFingerprintMac(localFingerprint);
            if (string.Equals(pkt.hash, localHash, StringComparison.Ordinal))
            {
                _lanPeerStamps[pkt.id] = pkt.ts;
                return;
            }
            if (state == null || state.settings == null || state.bookmarks == null || state.session == null ||
                state.sessionActive == null || state.privacy == null || state.profiles == null ||
                state.extensions == null || state.passwords == null)
            {
                LanLog(L.T("Odrzucono niekompletny stan synchronizacji."));
                return;
            }
            TrayPulse(3);   // przyszly NOWE dane z drugiego komputera - ikonka w zasobniku lagodnie pulsuje

            // Kto ma nowsze dane? Wczesniej oba komputery przyjmowaly stan od siebie nawzajem w tej samej chwili
            // i dane zamienialy sie miejscami. Teraz przyjmujemy tylko nowsze; przy remisie decyduje identyfikator.
            LoadLanChange();
            var localContent = LanContentFingerprint();
            if (localContent != _lanLocalChangedFp) SaveLanChange(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), localContent);
            bool localEmpty = LanStateLooksEmpty(ReadTextOrEmpty(Path.Combine(DataDir, "zakladki.txt")), _lanLegacyNoKeyMode ? "[]" : ExportPasswordsForSync());
            bool incomingEmpty = LanStateLooksEmpty(state.bookmarks, state.passwords);
            // Ustawienia (oraz prywatnosc, profile, dodatki): wygrywa nowsza zmiana. Pusty komputer zawsze przyjmuje.
            bool incomingNewer =
                (localEmpty && !incomingEmpty) ? true :
                (!localEmpty && incomingEmpty) ? false :
                state.changed > _lanLocalChanged ||
                (state.changed == _lanLocalChanged && string.CompareOrdinal(pkt.id, _lanId) < 0);

            try
            {
                _lanApplying = true;
                Directory.CreateDirectory(DataDir);

                // Zakladki i hasla: LACZONE z obu komputerow (nic nie ginie); usuniecia przenosza sie przez liste usunietych.
                var localBookmarks = ReadTextOrEmpty(Path.Combine(DataDir, "zakladki.txt"));
                var mergedBookmarks = MergeBookmarksText(localBookmarks, state.bookmarks, state.bookmarksDeleted);
                bool bookmarksChanged = mergedBookmarks != localBookmarks;
                if (bookmarksChanged) File.WriteAllText(Path.Combine(DataDir, "zakladki.txt"), mergedBookmarks);
                ImportPasswordsFromSync(state.passwords, true);
                // tryb bankowy: niezaleznie od ustawien - kazdy profil bankowy ma wlasny znacznik zmian
                if (!string.IsNullOrEmpty(state.banks)) ApplySyncedBanks(state.banks);
                else if (!string.IsNullOrEmpty(state.bank)) ApplySyncedBank(state.bank);

                if (state.stamps != null)
                    incomingNewer = LanApplyUnits(pkt, state, localEmpty && !incomingEmpty, !localEmpty && incomingEmpty);   // 🔄 każde ustawienie osobno: wygrywa nowsza zmiana tej jednej rzeczy
                else
                {   // starsza wersja na drugim komputerze - całość ustawień wg jednego znacznika „changed” (jak dotąd)
                    if (incomingNewer)
                    {
                        var settingsPath = Path.Combine(DataDir, "ustawienia.txt");
                        bool oldFullLists = _settings.FullFilterLists;
                        File.WriteAllText(settingsPath, MergeLanSettingsForImport(state.settings, settingsPath));
                        File.WriteAllText(Path.Combine(DataDir, "prywatnosc.txt"), state.privacy);
                        WriteProfilesRegistry(state.profiles);
                        WriteIfNotEmpty(ExtensionsSyncListFile, state.extensions);
                        LanWczytajUstawienia(oldFullLists);
                        if (state.pinned != null) ApplySyncedPinnedTabs(state.pinned);
                        SaveLanChange(state.changed, LanContentFingerprint());   // przyjete dane maja czas nadawcy
                        LanStampsTake(state.changed);
                    }
                    else SaveLanChange(_lanLocalChanged, LanContentFingerprint()); // polaczenie zakladek/hasel to nie zmiana ustawien
                }

                if (bookmarksChanged) LoadBookmarks();
                if (bookmarksChanged || incomingNewer) VelivoWspolne.Put("dane-zmiana", DateTime.UtcNow.Ticks.ToString());   // 🧩 inne programy Velivo na tym komputerze wczytają dane od nowa
                _lanPeerStamps[pkt.id] = pkt.ts;
                var after = CurrentLanFingerprint();
                var sentHash = LanFingerprintMac(after);
                if (!string.Equals(sentHash, pkt.hash, StringComparison.Ordinal) && DateTime.UtcNow - _lanLastPushBack > TimeSpan.FromSeconds(3))
                {
                    // mamy cos, czego drugi komputer nie ma (nowsze ustawienia albo dodatkowe zakladki) - odsylamy
                    _lanLastPushBack = DateTime.UtcNow;
                    _lastLanFingerprint = "";
                }
                else _lastLanFingerprint = after;
                if (incomingNewer || bookmarksChanged)
                {
                    if (ShouldShowLanToast()) ShowToast(L.T("🌐 Zsynchronizowano z Velivo w sieci lokalnej."), null);
                    TrayPulse(3);
                    LanLog(L.T("Zsynchronizowano z ") + pkt.id.Substring(0, 8) + (incomingNewer ? L.T(" (ustawienia przyjęte)") : " (ustawienia tu nowsze)") + (bookmarksChanged ? L.T(", zakładki połączone.") : "."));
                }
            }
            catch (Exception ex) { _lanErrors++; App.LogError(ex); LanLog(L.T("Błąd importu LAN: ") + ex.Message); }
            finally { _lanApplying = false; }
        }

        // ---------- 🔄 ustawienia jak w Chrome: każde osobno ----------
        // Jednostka = jedno ustawienie z ustawienia.txt („s:klucz”, bez ustawień tego komputera - LanSettingsBlockedKeys) albo cały zbiór:
        // prywatność stron, profile, dodatki, przypięte karty. Każda ma własny czas ostatniej zmiany na TYM komputerze (lan-zmiany.txt:
        // klucz, skrót wartości, czas). Przy wymianie wygrywa nowsza zmiana każdej jednostki osobno - zmiana wyszukiwarki na jednym komputerze
        // i motywu na drugim zostają obie. Starsza wersja po drugiej stronie (bez „stamps”) - całość jak dotąd.
        string LanStampsFile => Path.Combine(DataDir, "lan-zmiany.txt");
        Dictionary<string, (string H, long T)> _lanStamps;
        readonly Dictionary<string, (string H, long T)> _lanTaken = new Dictionary<string, (string H, long T)>(StringComparer.Ordinal);   // ostatnio przyjęta wartość każdej jednostki (skrót, czas nadawcy)

        static Dictionary<string, string> LanUnits(string settings, string privacy, string profiles, string extensions, string pinned)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var line in (settings ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = line.IndexOf('='); if (i <= 0) continue;
                var k = line.Substring(0, i).Trim();
                if (!LanSettingsBlockedKeys.Contains(k)) d["s:" + k] = line.Substring(i + 1);
            }
            d["privacy"] = privacy ?? ""; d["profiles"] = profiles ?? ""; d["extensions"] = extensions ?? "";
            if (pinned != null) d["pinned"] = pinned;
            return d;
        }

        void LoadLanStamps()
        {
            if (_lanStamps != null) return;
            _lanStamps = new Dictionary<string, (string H, long T)>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(LanStampsFile)) return;
                foreach (var line in File.ReadAllLines(LanStampsFile))
                {
                    var p = line.Split('\t');
                    if (p.Length == 3 && p[0].Length > 0 && long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t)) _lanStamps[p[0]] = (p[1], t);
                }
            }
            catch (Exception) { }
        }

        void SaveLanStamps()
        {
            try { VelivoData.SafeWrite(LanStampsFile, string.Join("\n", _lanStamps.Select(kv => kv.Key + "\t" + kv.Value.H + "\t" + kv.Value.T.ToString(CultureInfo.InvariantCulture)))); }
            catch (Exception ex) { App.LogError(ex); }
        }

        // czasy zmian obecnych jednostek; zmieniona tu wartość = zmiana użytkownika teraz. Pierwszy raz (brak pliku): czas całości „changed”
        // (świeża instalacja = 0 - nie nadpisuje danych drugiego komputera); nowe ustawienie z nowej wersji programu = 0 (wartość domyślna, nie zmiana)
        Dictionary<string, long> LanStampsNow(Dictionary<string, string> units)
        {
            bool first = !File.Exists(LanStampsFile);
            LoadLanStamps(); LoadLanChange();
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), start = Math.Max(0, _lanLocalChanged);
            bool zmiana = first;
            foreach (var kv in units)
            {
                var h = Sha256(kv.Value);
                if (_lanStamps.TryGetValue(kv.Key, out var e)) { if (e.H != h) { _lanStamps[kv.Key] = (h, now); zmiana = true; } }
                else { _lanStamps[kv.Key] = (h, first ? start : 0); zmiana = true; }
            }
            if (zmiana) SaveLanStamps();
            return units.Keys.ToDictionary(k => k, k => _lanStamps[k].T, StringComparer.Ordinal);
        }

        Dictionary<string, string> LanUnitsLocal(string settings = null) => LanUnits(settings ?? ReadTextOrEmpty(Path.Combine(DataDir, "ustawienia.txt")), ReadTextOrEmpty(Path.Combine(DataDir, "prywatnosc.txt")), ReadProfilesRegistry(), ReadTextOrEmpty(ExtensionsSyncListFile), ReadTextOrEmpty(PinnedFile));

        // pierwsza synchronizacja: „zachowaj z tego komputera” (czas = teraz) albo „weź z drugiego” (-1 - wygrywa każda jego wartość)
        void LanStampsAll(long t)
        {
            LanStampsNow(LanUnitsLocal());
            foreach (var k in _lanStamps.Keys.ToList()) _lanStamps[k] = (_lanStamps[k].H, t);
            SaveLanStamps();
        }

        // całość przyjęta od starszej wersji (jeden znacznik) - przyjęte wartości dostają czas nadawcy, nie „zmieniono tu teraz”
        void LanStampsTake(long t)
        {
            LoadLanStamps();
            foreach (var kv in LanUnitsLocal())
            {
                var h = Sha256(kv.Value);
                if (!_lanStamps.TryGetValue(kv.Key, out var e) || e.H != h) _lanStamps[kv.Key] = (h, t);
            }
            SaveLanStamps();
        }

        // przyjęcie stanu nowej wersji: tylko jednostki, w których drugi komputer ma nowszą zmianę (remis - mniejszy identyfikator, jak dotąd)
        bool LanApplyUnits(LanStatePacket pkt, LanSyncPayload state, bool takeAll, bool takeNone)
        {
            var settingsPath = Path.Combine(DataDir, "ustawienia.txt");
            var localSettings = ReadTextOrEmpty(settingsPath);
            var localUnits = LanUnitsLocal(localSettings);
            var mine = LanStampsNow(localUnits);
            var incoming = LanUnits(state.settings, state.privacy, state.profiles, state.extensions, state.pinned);
            var won = new List<string>();
            if (!takeNone)
                foreach (var kv in incoming)
                {
                    if (localUnits.TryGetValue(kv.Key, out var lv) && lv == kv.Value) continue;
                    long inc = state.stamps.TryGetValue(kv.Key, out var it) ? it : 0, my = mine.TryGetValue(kv.Key, out var mt) ? mt : -1;
                    if (_lanTaken.TryGetValue(kv.Key, out var tk) && tk.H == Sha256(kv.Value) && inc <= tk.T) continue;   // już przyjęte - zapisane tu po swojemu (przypięte karty, profile), nie przyjmuję w kółko
                    if (takeAll || inc > my || (inc == my && string.CompareOrdinal(pkt.id, _lanId) < 0)) won.Add(kv.Key);
                }
            if (won.Count == 0) { SaveLanChange(_lanLocalChanged, LanContentFingerprint()); return false; }
            bool oldFullLists = _settings.FullFilterLists;
            var sWon = won.Where(k => k.StartsWith("s:", StringComparison.Ordinal)).ToDictionary(k => k.Substring(2), k => incoming[k], StringComparer.OrdinalIgnoreCase);
            if (sWon.Count > 0)
            {
                var lines = localSettings.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < lines.Count; i++)
                {
                    int sep = lines[i].IndexOf('='); if (sep <= 0) continue;
                    var k = lines[i].Substring(0, sep).Trim();
                    if (sWon.TryGetValue(k, out var v)) { lines[i] = k + "=" + v; done.Add(k); }
                }
                lines.AddRange(sWon.Where(kv => !done.Contains(kv.Key)).Select(kv => kv.Key + "=" + kv.Value));
                File.WriteAllText(settingsPath, string.Join(Environment.NewLine, lines));
            }
            if (won.Contains("privacy")) File.WriteAllText(Path.Combine(DataDir, "prywatnosc.txt"), state.privacy);
            if (won.Contains("profiles")) WriteProfilesRegistry(state.profiles);
            if (won.Contains("extensions")) WriteIfNotEmpty(ExtensionsSyncListFile, state.extensions);
            LanWczytajUstawienia(oldFullLists);
            if (won.Contains("pinned")) ApplySyncedPinnedTabs(state.pinned);
            var after = LanUnitsLocal();
            foreach (var k in won)   // przyjęta wartość ma czas nadawcy - nie jest zmianą tutaj; skrót z tego, co naprawdę zapisane (inaczej „zmiana tutaj” i odsyłanie w kółko)
            {
                long t = state.stamps.TryGetValue(k, out var st) ? st : 0;
                _lanTaken[k] = (Sha256(incoming[k]), t);
                _lanStamps[k] = (Sha256(after.TryGetValue(k, out var av) ? av : ""), t);
            }
            SaveLanStamps();
            SaveLanChange(Math.Max(_lanLocalChanged, state.changed), LanContentFingerprint());   // dla starszej wersji Velivo po drugiej stronie: całość nie starsza niż przyjęte
            LanLog(L.T("Ustawienia przyjęte z drugiego komputera: ") + won.Count + L.T(" (każde osobno – nowsza zmiana wygrywa)."));
            return true;
        }

        // ---------- laczenie zakladek ----------
        static string BookmarkTombstonesFile { get { return Path.Combine(DataDir, "zakladki-usuniete.txt"); } }

        static Dictionary<string, long> ParseTombstones(string text)
        {
            var d = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var line in (text ?? "").Split('\n'))
            {
                var p = line.TrimEnd('\r').Split('\t');
                long t;
                if (p.Length >= 2 && p[0].Length > 0 && long.TryParse(p[1], out t) && (!d.ContainsKey(p[0]) || d[p[0]] < t)) d[p[0]] = t;
            }
            return d;
        }

        // Suma zakladek z obu komputerow (kolejnosc lokalna, nowe na koncu) minus usuniete na ktorymkolwiek.
        string MergeBookmarksText(string local, string incoming, string incomingDeleted)
        {
            var tomb = ParseTombstones(ReadTextOrEmpty(BookmarkTombstonesFile));
            foreach (var kv in ParseTombstones(incomingDeleted))
                if (!tomb.ContainsKey(kv.Key) || tomb[kv.Key] < kv.Value) tomb[kv.Key] = kv.Value;
            // usuniecie przechowujemy 90 dni
            long cutoff = DateTimeOffset.UtcNow.AddDays(-90).ToUnixTimeMilliseconds();
            var keep = tomb.Where(kv => kv.Value > cutoff).ToList();
            try { File.WriteAllLines(BookmarkTombstonesFile, keep.Select(kv => kv.Key + "\t" + kv.Value)); } catch (Exception) { }
            var dead = new HashSet<string>(keep.Select(kv => kv.Key), StringComparer.Ordinal);

            var lines = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in (local ?? "").Replace("\r", "").Split('\n').Concat((incoming ?? "").Replace("\r", "").Split('\n')))
            {
                var url = line.Split('\t')[0];
                if (url.Length == 0 || dead.Contains(url) || !seen.Add(url)) continue;
                lines.Add(line);
            }
            return lines.Count == 0 ? "" : string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        readonly HashSet<string> _lanPairOffered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Drugi komputer z tym samym profilem, ale bez sparowania: nic sie nie synchronizuje (tylko pakiet announce)
        // Proponujemy pelne polaczenie - szyfrowane, z haslami i Szybkim Dostepem.
        // Pyta tylko jeden z dwoch komputerow (mniejszy identyfikator), zeby nie wyslaly dwoch ofert naraz;
        // drugi dostaje zwykle okno potwierdzenia parowania z kodem.
        void OfferLanPairing(LanStatePacket pkt)
        {
            if (!_lanLegacyNoKeyMode || pkt == null || string.IsNullOrEmpty(pkt.id)) return;
            if (!string.Equals(NormalizeProfileName(pkt.profile ?? "domyslny"), SelectedProfileName, StringComparison.OrdinalIgnoreCase)) return;
            // oba niesparowane: pyta tylko jeden (mniejszy identyfikator); drugi sparowany (hello/state) - pytamy zawsze my
            if ((pkt.t == "state-plain" || pkt.t == "announce") && string.CompareOrdinal(_lanId, pkt.id) > 0) return;
            if (!_lanPairOffered.Add(pkt.id)) return;
            var device = string.IsNullOrWhiteSpace(pkt.device) ? pkt.id.Substring(0, 8) : pkt.device.Trim();
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var ans = MessageBox.Show(this,
                    L.T("W sieci jest drugi Velivo:\n\nUrządzenie: ") + device + L.T("\nProfil: ") + SelectedProfileName +
                    L.T("\n\nPołączyć oba komputery i synchronizować wszystko – ustawienia, zakładki, karty, hasła i Szybki Dostęp?") +
                    L.T("\n\nNa obu ekranach pojawi się ten sam krótki kod do porównania. Dane będą szyfrowane."),
                    "Synchronizacja LAN", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ans == MessageBoxResult.Yes) BeginLanPairing();
            }));
        }

        readonly Dictionary<string, DateTime> _lanClockSkewLogged = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        // Pakiety z komputera z zegarem przesunietym o ponad 5 minut sa odrzucane (ochrona przed powtorkami).
        // Wczesniej dzialo sie to po cichu i synchronizacja "po prostu nie dzialala".
        void LogLanClockSkew(string device, long skewMs)
        {
            DateTime last;
            if (_lanClockSkewLogged.TryGetValue(device ?? "", out last) && DateTime.UtcNow - last < TimeSpan.FromMinutes(5)) return;
            _lanClockSkewLogged[device ?? ""] = DateTime.UtcNow;
            LanLog(L.T("Odrzucono pakiety z ") + device + L.T(": zegar różni się o ") + Math.Round(Math.Abs(skewMs) / 60000.0) +
                L.T(" min. Ustaw automatyczny czas w Windows na obu komputerach."));
        }

        // 255.255.255.255 Windows wysyla tylko jedna karta sieciowa (czesto VPN / Hyper-V / VirtualBox),
        // wiec inne komputery w LAN nie dostawaly pakietow. Wysylamy tez na adres rozgloszeniowy kazdej aktywnej karty IPv4.
        // rozgłoszenie + bezpośrednio: znane komputery (ostatnie 10 min) i - przy parowaniu oraz co 10 min przy „hello” (nie w trakcie odtwarzania) - każdy adres sieci /24.
        // Router bywa nie przepuszcza rozgłoszeń między Wi-Fi a kablem (HP na Wi-Fi 5G nie słyszał Ryzena na kablu) - pakiet wprost do adresu dochodzi.
        DateTime _lanSweepAt;
        List<IPAddress> LanTargets()
        {
            var list = LanBroadcastTargets();
            try { foreach (var p in _lanPeers.Values.ToList()) if (DateTime.UtcNow - p.LastSeenUtc < TimeSpan.FromMinutes(10) && IPAddress.TryParse(p.Address, out var pa) && !list.Contains(pa)) list.Add(pa); } catch (Exception) { }   // lista zmieniana w innym wątku - bez niej tylko rozgłoszenie
            return list;
        }
        // adresy sieci /24 do szukania (parowanie, co 10 min przy „hello”) - wysyłane POMAŁU przez LanSlowly, nie razem z resztą
        List<IPAddress> LanSweep(string t)
        {
            var list = new List<IPAddress>();
            bool sweep = t != null && (t.StartsWith("pair-", StringComparison.Ordinal) || (t == "hello" && !PlayerBusy && DateTime.UtcNow - _lanSweepAt > TimeSpan.FromMinutes(10)));
            if (!sweep) return list;
            if (t == "hello") _lanSweepAt = DateTime.UtcNow;
            try
            {
                foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || nic.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        var ip = ua.Address.GetAddressBytes(); var mask = ua.IPv4Mask.GetAddressBytes();
                        if (ip[0] == 169 && ip[1] == 254) continue;   // adres bez sieci (Bluetooth, wirtualne karty)
                        if (mask.Length != 4 || mask[0] != 255 || mask[1] != 255 || mask[2] != 255) continue;   // tylko sieci domowe /24 i mniejsze (254 adresy)
                        for (int h = 1; h < 255; h++) { if (h == ip[3]) continue; var a = new IPAddress(new byte[] { ip[0], ip[1], ip[2], (byte)h }); if (!list.Contains(a)) list.Add(a); }
                    }
                }
            }
            catch (Exception) { }
            return list;
        }

        static List<IPAddress> LanBroadcastTargets()
        {
            var list = new List<IPAddress> { IPAddress.Broadcast };
            try
            {
                foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up ||
                        nic.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        var ip = ua.Address.GetAddressBytes();
                        var mask = ua.IPv4Mask.GetAddressBytes();
                        if (mask.Length != 4 || (mask[0] == 255 && mask[1] == 255 && mask[2] == 255 && mask[3] == 255)) continue;
                        var bcast = new byte[4];
                        for (int i = 0; i < 4; i++) bcast[i] = (byte)(ip[i] | ~mask[i]);
                        var addr = new IPAddress(bcast);
                        if (!list.Contains(addr)) list.Add(addr);
                    }
                }
            }
            catch (Exception) { }
            return list;
        }

        void NotifyLanStateChanged()
        {
            if (_lanApplying) return;
            LanBroadcastState(false);
        }

        static string ReadProfilesRegistry()
        {
            try
            {
                var list = GetKnownProfiles();
                return string.Join("\n", list);
            }
            catch (Exception) { return "domyslny"; }
        }

        static void WriteProfilesRegistry(string data)
        {
            try
            {
                var lines = (data ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(NormalizeProfileName)
                    .Where(x => x.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (!lines.Contains("domyslny")) lines.Insert(0, "domyslny");
                SaveKnownProfiles(lines);
            }
            catch (Exception) { }
        }

        void OpenLanDiagnosticsPanel()
        {
            if (_lanDiagWindow != null) { _lanDiagWindow.Activate(); return; }

            _lanDiagStatus = new TextBlock { Margin = new Thickness(8, 8, 8, 2), FontWeight = FontWeights.SemiBold };
            _lanDiagCounters = new TextBlock { Margin = new Thickness(8, 0, 8, 8) };
            _lanDiagPeers = new ListBox { Margin = new Thickness(8), Height = 180 };
            _lanDiagLog = new ListBox { Margin = new Thickness(8) };

            var ping = SmallButton(L.T("Odśwież teraz"), () => { LanBroadcastHello(); LanBroadcastState(true); });
            var clear = SmallButton(L.T("Wyczyść log"), () => { _lanLog.Clear(); RefreshLanDiagnosticsUi(); });
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 8, 8) };
            bar.Children.Add(ping); bar.Children.Add(clear);

            var root = new DockPanel();
            DockPanel.SetDock(_lanDiagStatus, Dock.Top);
            DockPanel.SetDock(_lanDiagCounters, Dock.Top);
            DockPanel.SetDock(bar, Dock.Top);
            root.Children.Add(_lanDiagStatus);
            root.Children.Add(_lanDiagCounters);
            root.Children.Add(bar);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var tPeers = new TextBlock { Text = L.T("Wykryte urządzenia"), Margin = new Thickness(8, 0, 8, 2), FontWeight = FontWeights.SemiBold };
            var tLog = new TextBlock { Text = L.T("Log synchronizacji"), Margin = new Thickness(8, 6, 8, 2), FontWeight = FontWeights.SemiBold };
            Grid.SetRow(tPeers, 0); Grid.SetRow(_lanDiagPeers, 1); Grid.SetRow(tLog, 2); Grid.SetRow(_lanDiagLog, 3);
            grid.Children.Add(tPeers); grid.Children.Add(_lanDiagPeers); grid.Children.Add(tLog); grid.Children.Add(_lanDiagLog);
            root.Children.Add(grid);

            _lanDiagWindow = new Window
            {
                Title = L.T("Diagnostyka synchronizacji LAN"),
                Width = 760,
                Height = 560,
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = root
            };
            _lanDiagWindow.Closed += (s, e) =>
            {
                _lanDiagTimer?.Stop();
                _lanDiagTimer = null;
                _lanDiagWindow = null;
            };

            _lanDiagTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _lanDiagTimer.Tick += (s, e) => RefreshLanDiagnosticsUi();
            _lanDiagTimer.Start();
            RefreshLanDiagnosticsUi();
            _lanDiagWindow.Show();
        }

        void RefreshLanDiagnosticsUi()
        {
            if (_lanDiagWindow == null || _lanDiagStatus == null) return;
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(RefreshLanDiagnosticsUi)); return; }   // wysyłanie w tle - okno diagnostyki tylko z wątku okna („Wątek wywołujący nie może uzyskać dostępu…”)

            var now = DateTime.UtcNow;
            var active = _lanPeers.Values.Where(p => now - p.LastSeenUtc < TimeSpan.FromSeconds(20)).OrderByDescending(p => p.LastSeenUtc).ToList();

            if (_settings == null || !_settings.LanSync)
                _lanDiagStatus.Text = L.T("Status: synchronizacja LAN wyłączona");
            else if (_lanRx == null && _lanLead == null && _lanLeadWait != null)
                _lanDiagStatus.Text = L.T("Status: synchronizację prowadzi inny program Velivo na tym komputerze (Odtwarzacz albo Velivo) – zmiany z tego programu idą przez niego");
            else if (_lanRx == null)
                _lanDiagStatus.Text = L.T("Status: synchronizacja LAN nieaktywna");
            else if (active.Count == 0)
                _lanDiagStatus.Text = L.T("Status: aktywna, ale brak połączonych urządzeń");
            else
                _lanDiagStatus.Text = L.T("Status: połączono z ") + active.Count + L.T(" urządzeniem/urządzeniami");

            _lanDiagCounters.Text = L.T("Profil: ") + SelectedProfileName +
                                    "   |   RX: " + _lanPacketsRx +
                                    "   TX: " + _lanPacketsTx +
                                    L.T("   Błędy: ") + _lanErrors +
                                    "   |   Ostatni RX: " + (_lanLastRxUtc == default ? "-" : _lanLastRxUtc.ToLocalTime().ToString("HH:mm:ss")) +
                                    L.T("   Ostatni TX: ") + (_lanLastTxUtc == default ? "-" : _lanLastTxUtc.ToLocalTime().ToString("HH:mm:ss"));

            _lanDiagPeers.Items.Clear();
            foreach (var p in active)
            {
                int ago = Math.Max(0, (int)(now - p.LastSeenUtc).TotalSeconds);
                var device = string.IsNullOrWhiteSpace(p.Device) ? "?" : p.Device;
                _lanDiagPeers.Items.Add(p.Id.Substring(0, Math.Min(8, p.Id.Length)) + "   " + device + "   " + p.Address + "   profil=" + p.Profile + "   typ=" + p.LastType + "   " + ago + " s temu");
            }
            if (active.Count == 0) _lanDiagPeers.Items.Add(L.T("Brak aktywnych peerów."));

            _lanDiagLog.Items.Clear();
            foreach (var l in _lanLog.TakeLast(120).Reverse()) _lanDiagLog.Items.Add(l);
        }
    }
}
