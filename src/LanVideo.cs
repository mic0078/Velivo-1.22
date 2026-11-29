using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Velivo
{
    // Filmy w sieci lokalnej (dodatek "odtwarzacz filmow" + sparowana synchronizacja LAN):
    // - "Odtworz na: <komputer>" - film z tej biblioteki gra na drugim Velivo,
    // - "Ogladaj razem z: <komputer>" - oba komputery startuja razem; pauza i przewijanie na jednym dzieje sie tez na drugim,
    // - biblioteka drugiego komputera - lista jego filmow; ogladasz tutaj (strumieniowo albo wprost z dysku sieciowego NAS).
    // Bezpieczenstwo: polecenia ida zaszyfrowanym kanalem LAN (tylko sparowane komputery tego profilu). Film udostepnia maly
    // serwer tylko pod losowym kluczem na ten jeden plik, tylko adresowi sparowanego komputera i najwyzej 12 h - bez listy plikow,
    // bez dostepu do innych sciezek. Serwer startuje dopiero przy pierwszym udostepnieniu (Windows zapyta wtedy o zapore).
    public partial class MainWindow
    {
        const int LanVideoPort = LanPort - 2;   // 41917 - 41920-41929 to pośrednik komunikatora (np. NUCBOX na 41921)

        sealed class LanFilmMsg
        {
            public string to { get; set; }
            public string kind { get; set; }      // play / together / ctl / libreq / lib / prog / want
            public string session { get; set; }   // ogladanie razem
            public string req { get; set; }       // zapytanie o biblioteke
            public string id { get; set; }        // film w bibliotece wlasciciela (skrot sciezki)
            public string url { get; set; }       // strumien z komputera wlasciciela
            public string unc { get; set; }       // sciezka sieciowa (NAS) - drugi komputer otwiera wprost, gdy ja widzi
            public string sub { get; set; }       // napisy (strumien)
            public string title { get; set; }
            public long pos { get; set; }
            public long len { get; set; }
            public bool done { get; set; }
            public bool fv { get; set; }          // fav: ulubiony tak / nie
            public string usr { get; set; }       // 👥 osoba na serwerze (libreq / prog / fav); brak = właściciel (biblioteka serwera)
            public List<string> osoby { get; set; }   // lib: osoby serwera („Kto ogląda?”)
            public long startAt { get; set; }     // wspolny start (unix ms)
            public string act { get; set; }       // ctl: play / pause / seek / leave
            public List<LanFilmItem> items { get; set; }
            public int off { get; set; }          // biblioteka w kilku paczkach: od ktorej pozycji
            public bool more { get; set; }        // sa jeszcze dalsze paczki
            public LibraryVideo prefs { get; set; }   // ustawienia filmu: glosnosc, lektor, napisy, sciezka dzwieku
        }

        sealed class LanFilmItem
        {
            public string i { get; set; }   // id
            public string t { get; set; }   // tytul
            public long l { get; set; }     // dlugosc
            public long p { get; set; }     // miejsce
            public bool d { get; set; }     // obejrzany
            public bool fv { get; set; }    // ❤ ulubiony - wspólny, zapisany na serwerze
            public long w { get; set; }     // ostatnio ogladany
            public string u { get; set; }   // strumien
            public string n { get; set; }   // sciezka sieciowa (NAS)
            public string s { get; set; }   // napisy
            public string fn { get; set; }  // nazwa pliku (dopasowanie informacji o filmie, np. z Jellyfin)
            public LibraryVideo f { get; set; }   // ustawienia filmu
            public MovieInfo m { get; set; }   // opis, obsada, gatunek, rok (jak w Jellyfin) - z biblioteki tamtego komputera
            public bool sv { get; set; }      // 🎞 film z folderu Velivo Serwer filmów (Kanapa → Moje serwery pokazuje tylko te)
            public string pu { get; set; }    // plakat: adres na serwerze filmów tamtego komputera (tylko dla tego komputera, 12 h)
        }

        // film z innego komputera w playliscie odtwarzacza (klucz = adres strumienia albo sciezka NAS)
        sealed class RemoteFilm { public string PeerId, Id, Title, Sub; public long Pos, Len; public LibraryVideo Prefs; }

        // ustawienia filmu do przeslania (bez sciezki - drugi komputer jej nie potrzebuje)
        internal static LibraryVideo PrefsOf(LibraryVideo v)
        {
            return v == null ? null : new LibraryVideo { Vol = v.Vol, LVol = v.LVol, LRate = v.LRate, LDuck = v.LDuck, LVoice = v.LVoice, LSteps = v.LSteps, Spu = v.Spu, Audio = v.Audio };
        }

        internal static void ApplyPrefs(LibraryVideo target, LibraryVideo p)
        {
            if (target == null || p == null) return;
            if (p.Vol != null) target.Vol = p.Vol; if (p.LVol != null) target.LVol = p.LVol; if (p.LRate != null) target.LRate = p.LRate;
            if (p.LDuck != null) target.LDuck = p.LDuck; if (p.LVoice != null) target.LVoice = p.LVoice; if (p.LSteps != null) target.LSteps = p.LSteps;
            if (p.Spu != null) target.Spu = p.Spu; if (p.Audio != null) target.Audio = p.Audio;
        }
        readonly Dictionary<string, RemoteFilm> _remoteFilms = new Dictionary<string, RemoteFilm>(StringComparer.OrdinalIgnoreCase);

        // tekst napisow (plik albo pobrane z drugiego komputera): UTF-8, a gdy to nie UTF-8 - Windows-1250 (stare polskie SRT)
        internal static string SubtitleText(byte[] bytes)
        {
            try { return new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException) { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(1250).GetString(bytes); }
        }

        internal static string FilmId(string path)
        {
            using (var sha = SHA256.Create())
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes((path ?? "").ToLowerInvariant()))).Substring(0, 16);
        }

        // ---------- serwer filmow (tylko udostepnione pliki, tylko sparowany adres) ----------

        sealed class FilmShare { public string Path, PeerIp; public DateTime Until; }
        readonly ConcurrentDictionary<string, FilmShare> _filmShares = new ConcurrentDictionary<string, FilmShare>();
        TcpListener _filmServer;

        string ShareFilm(string path, LanPeerInfo peer)
        {
            if (path == null || !File.Exists(path) || peer == null) return null;
            var peerIp = PeerIp(peer);
            if (peerIp == null) return null;
            if (!EnsureFilmServer()) return null;
            foreach (var old in _filmShares.Where(x => x.Value.Until < DateTime.UtcNow).Select(x => x.Key).ToList()) _filmShares.TryRemove(old, out _);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            _filmShares[token] = new FilmShare { Path = path, PeerIp = peerIp, Until = DateTime.UtcNow.AddHours(12) };
            var me = LocalIpFor(peerIp);
            return me == null ? null : "http://" + me + ":" + LanVideoPort + "/v/" + token + "/" + Uri.EscapeDataString(Path.GetFileName(path));
        }

        static string PeerIp(LanPeerInfo p)
        {
            var a = p?.Address ?? ""; int c = a.LastIndexOf(':');
            var ip = c > 0 ? a.Substring(0, c) : a;
            return IPAddress.TryParse(ip, out _) ? ip : null;
        }

        // adres tego komputera widziany przez drugi (wlasciwa karta sieciowa)
        static string LocalIpFor(string peerIp)
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(IPAddress.Parse(peerIp), 9);
                    return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
                }
            }
            catch (Exception) { return null; }
        }

        bool EnsureFilmServer()
        {
            if (_filmServer != null) return true;
            try
            {
                var l = new TcpListener(IPAddress.Any, LanVideoPort);
                l.Start();
                _filmServer = l;
                _ = Task.Run(() => FilmServerLoop(l));
                return true;
            }
            catch (Exception ex) { App.LogError(ex); ShowToast(L.T("🎬 Nie udało się udostępnić filmu w sieci (port zajęty albo zablokowany)"), null); return false; }
        }

        async Task FilmServerLoop(TcpListener l)
        {
            while (true)
            {
                TcpClient c;
                try { c = await l.AcceptTcpClientAsync(); } catch (Exception) { return; }
                _ = Task.Run(() => ServeFilm(c));
            }
        }

        // zakres "bytes=a-b" -> (od, do) w granicach pliku; null = caly plik
        internal static (long From, long To)? ParseRange(string header, long size)
        {
            if (string.IsNullOrEmpty(header) || !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase) || size <= 0) return null;
            var r = header.Substring(6).Split(',')[0].Trim().Split('-');
            if (r.Length != 2) return null;
            long a, b;
            if (r[0].Length == 0) { if (!long.TryParse(r[1], out b) || b <= 0) return null; return (Math.Max(0, size - b), size - 1); }   // ostatnie N bajtow
            if (!long.TryParse(r[0], out a) || a >= size) return null;
            if (r[1].Length == 0 || !long.TryParse(r[1], out b) || b >= size) b = size - 1;
            return b < a ? ((long, long)?)null : (a, b);
        }

        async Task ServeFilm(TcpClient c)
        {
            using (c)
            {
                try
                {
                    c.ReceiveTimeout = 15000; c.SendTimeout = 30000;
                    var ns = c.GetStream();
                    var head = new StringBuilder(); var buf = new byte[1];
                    while (head.Length < 8192 && !head.ToString().EndsWith("\r\n\r\n"))
                    {
                        if (await ns.ReadAsync(buf, 0, 1) != 1) return;
                        head.Append((char)buf[0]);
                    }
                    var lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
                    var first = lines[0].Split(' ');
                    string range = lines.Skip(1).Where(x => x.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)).Select(x => x.Substring(6).Trim()).FirstOrDefault();
                    var remoteIp = ((IPEndPoint)c.Client.RemoteEndPoint).Address.MapToIPv4().ToString();
                    var parts = first.Length >= 2 ? first[1].Split('/') : new string[0];   // /v/<klucz>/<nazwa>
                    FilmShare share = null;
                    bool ok = first.Length >= 2 && (first[0] == "GET" || first[0] == "HEAD") && parts.Length >= 3 && parts[1] == "v"
                        && _filmShares.TryGetValue(parts[2], out share) && share.Until > DateTime.UtcNow && share.PeerIp == remoteIp && File.Exists(share.Path);
                    if (!ok)
                    {
                        var no = Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        await ns.WriteAsync(no, 0, no.Length);
                        return;
                    }
                    using (var fs = new FileStream(share.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, true))
                    {
                        long size = fs.Length;
                        var rg = ParseRange(range, size);
                        long from = rg?.From ?? 0, to = rg?.To ?? size - 1, count = Math.Max(0, to - from + 1);
                        var hdr = (rg != null ? "HTTP/1.1 206 Partial Content\r\nContent-Range: bytes " + from + "-" + to + "/" + size + "\r\n" : "HTTP/1.1 200 OK\r\n")
                            + "Content-Type: application/octet-stream\r\nAccept-Ranges: bytes\r\nContent-Length: " + count + "\r\nConnection: close\r\n\r\n";
                        var hb = Encoding.ASCII.GetBytes(hdr);
                        await ns.WriteAsync(hb, 0, hb.Length);
                        if (first[0] == "HEAD") return;
                        fs.Position = from;
                        var data = new byte[1 << 16];
                        while (count > 0)
                        {
                            int n = await fs.ReadAsync(data, 0, (int)Math.Min(data.Length, count));
                            if (n <= 0) break;
                            await ns.WriteAsync(data, 0, n);
                            count -= n;
                        }
                    }
                }
                catch (Exception) { }   // przewiniecie / zamkniecie odtwarzacza zrywa polaczenie - to normalne
            }
        }

        // ---------- dyski sieciowe: Z:\film.mkv -> \\nas\filmy\film.mkv (drugi komputer moze miec inna litere) ----------

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);

        static string NetworkPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                if (path.StartsWith(@"\\")) return path;
                var root = Path.GetPathRoot(path);
                if (root == null || root.Length < 2 || root[1] != ':') return null;
                var sb = new StringBuilder(512); int len = sb.Capacity;
                if (WNetGetConnection(root.Substring(0, 2), sb, ref len) != 0) return null;   // dysk lokalny
                return sb.ToString().TrimEnd('\\') + "\\" + path.Substring(root.Length);
            }
            catch (Exception) { return null; }
        }

        // ---------- wysylanie ----------

        internal readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<string>> _peerOsoby = new System.Collections.Concurrent.ConcurrentDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        void SendFilmMsg(LanPeerInfo peer, LanFilmMsg m)
        {
            if (peer != null && NetIdx(peer.Id) is int ni) { if (m.kind == "fav") NetFav(ni, m.id, m.fv); if (m.kind == "prog") NetPostep(ni, m.id, m.pos, m.len, m.done, m.act == "unwatch"); return; }   // 🌍 przez internet: tylko postęp / obejrzany
            if (_lanTx == null || _lanEncryptionKey == null || peer == null) return;
            m.to = peer.Id;
            if (m.usr == null && (m.kind == "libreq" || m.kind == "prog" || m.kind == "fav")) m.usr = GetPref("kanapa-osoba-" + peer.Device);   // 👥 osoba wybrana w Kanapie dla tego serwera
            var pkt = new LanStatePacket { t = "film", id = _lanId, device = _lanDeviceName, profile = SelectedProfileName, ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), hash = "" };
            EncryptLanBlob(pkt, JsonSerializer.SerializeToUtf8Bytes(m));
            LanSend(pkt);
        }

        LanPeerInfo PeerById(string id) { return NetIdx(id) != null ? new LanPeerInfo { Id = id } : SendTargets().FirstOrDefault(p => p.Id == id); }

        // film z biblioteki tego komputera dla drugiego: strumien + sciezka NAS + napisy
        LanFilmMsg FilmFor(LibraryVideo v, LanPeerInfo peer, string kind)
        {
            var sub = FindSubtitleFor(v.Path);
            return new LanFilmMsg
            {
                kind = kind, id = FilmId(v.Path), title = v.Title, pos = v.Done ? 0 : v.Pos, len = v.Len, done = v.Done,
                url = ShareFilm(v.Path, peer), unc = NetworkPath(v.Path), sub = sub != null ? ShareFilm(sub, peer) : null, prefs = PrefsOf(v),
            };
        }

        // "Odtworz na" / "Ogladaj razem" z biblioteki tego komputera
        void PlayFilmOn(LibraryVideo v, LanPeerInfo peer, bool together)
        {
            if (NetIdx(peer.Id) != null) return;   // serwer przez internet nie odtwarza na sobie
            if (together && !PremiumOk(L.T("👥 Oglądaj razem"))) return;
            // 🎞 film z serwera Jellyfin (pliku nie ma na tym komputerze) - drugi komputer bierze go z Jellyfin; wcześniej nic się nie działo
            var jf = File.Exists(v.Path) ? null : JellyfinStreamUrl(v.Path);
            if (!File.Exists(v.Path) && jf == null) { ShowToast(L.T("🎬 Nie ma tego filmu na tym komputerze ani w Jellyfin"), null); return; }
            var m = jf != null ? new LanFilmMsg { kind = together ? "together" : "play", id = FilmId(v.Path), title = v.Title, pos = v.Done ? 0 : v.Pos, len = v.Len, done = v.Done, url = jf, prefs = PrefsOf(v) }
                : FilmFor(v, peer, together ? "together" : "play");
            if (m.url == null && m.unc == null) { ShowToast(L.T("🎬 Nie udało się udostępnić filmu w sieci"), null); return; }
            if (together)
            {
                m.session = Guid.NewGuid().ToString("N");
                m.startAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 3000;   // obu komputerom 3 s na wczytanie
                _together = new TogetherSession { PeerId = peer.Id, Session = m.session };
                var path = v.Path;
                StartAt(m.startAt, () => PlayVideos(new[] { path }, 0));   // miejsce startu: wznowienie z biblioteki (to samo, co wyslane)
            }
            SendFilmMsg(peer, m);
            ShowToast((together ? L.T("👥 Oglądacie razem z: ") : L.T("📺 Film gra na: ")) + peer.Device, null);
        }

        void StartAt(long unixMs, Action act)
        {
            var wait = Math.Max(0, unixMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, wait)) };
            t.Tick += (s, e) => { t.Stop(); act(); };
            t.Start();
        }

        // ---------- ogladanie razem ----------

        sealed class TogetherSession { public string PeerId, Session; }
        TogetherSession _together;
        TogetherSession _lastTogether;   // ostatnie wspolne ogladanie - mozna do niego wrocic
        Action<string, long> _vlcRemoteCtl;   // ustawia odtwarzacz (z drugiego komputera), bez odsylania

        // wyjscie ze wspolnego ogladania tylko tutaj - drugi komputer oglada dalej sam
        void LeaveTogether()
        {
            if (_together == null) return;
            TogetherSend("leave", 0);
            _lastTogether = _together; _together = null;
        }

        void TogetherSend(string act, long pos)
        {
            var t = _together; if (t == null) return;
            var p = PeerById(t.PeerId); if (p == null) return;
            SendFilmMsg(p, new LanFilmMsg { kind = "ctl", session = t.Session, act = act, pos = pos });
        }

        // ---------- biblioteka drugiego komputera ----------

        readonly Dictionary<string, TaskCompletionSource<List<LanFilmItem>>> _libRequests = new Dictionary<string, TaskCompletionSource<List<LanFilmItem>>>();

        readonly Dictionary<string, Tuple<TaskCompletionSource<List<LanFilmItem>>, bool[]>> _libMore = new Dictionary<string, Tuple<TaskCompletionSource<List<LanFilmItem>>, bool[]>>();

        // cala wspolna biblioteka drugiego komputera - w kilku paczkach (jedna paczka LAN miesci ok. 200-300 filmow)
        async Task<List<LanFilmItem>> RequestLibrary(LanPeerInfo peer)
        {
            if (NetIdx(peer.Id) is int ni)   // 🌍 mój serwer przez internet
            { try { var l = await NetLista(ni); PeerInfo(l); return l; } catch (Exception) { return null; } }
            var all = new List<LanFilmItem>();
            for (int page = 0; page < 60; page++)
            {
                var req = Guid.NewGuid().ToString("N");
                var tcs = new TaskCompletionSource<List<LanFilmItem>>();
                var more = new bool[1];
                _libRequests[req] = tcs; _libMore[req] = Tuple.Create(tcs, more);
                SendFilmMsg(peer, new LanFilmMsg { kind = "libreq", req = req, off = all.Count });
                var done = await Task.WhenAny(tcs.Task, Task.Delay(6000));
                _libRequests.Remove(req); _libMore.Remove(req);
                if (done != tcs.Task) return page == 0 ? null : all;   // nie odpowiada - to, co juz przyszlo
                all.AddRange(tcs.Task.Result);
                if (!more[0] || tcs.Task.Result.Count == 0) break;   // starsza wersja Velivo odpowiada jedna paczka bez "more"
            }
            return all;
        }

        // wspolna biblioteka (cache na minute - kolejne paczki nie sprawdzaja dyskow od nowa)
        Tuple<DateTime, List<LibraryVideo>> _sharedCache;
        List<LibraryVideo> SharedForPeers()
        {
            var c = _sharedCache;
            if (c != null && DateTime.Now - c.Item1 < TimeSpan.FromMinutes(1)) return c.Item2;
            var l = LoadLibrary().Where(v => Wariant.Serwer ? SerwerUdostepnia(v) : IsShared(v) && File.Exists(v.Path)).GroupBy(v => v.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(v => v.Last).First()).OrderByDescending(x => x.Last).ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).ToList();   // prywatna biblioteka nie wychodzi z komputera   // serwer: też filmy z Jellyfin
            _sharedCache = Tuple.Create(DateTime.Now, l);
            return l;
        }

        // jedna paczka: od pozycji off, ile zmiesci sie w pakiecie LAN (limit ok. 60 KB - do ok. 120 KB tekstu przed kompresja)
        internal static List<LibraryVideo> LibraryPage(List<LibraryVideo> shared, int off, out bool more, Func<LibraryVideo, int> extra = null)
        {
            var page = new List<LibraryVideo>(); int size = 0, i = Math.Max(0, off);
            for (; i < shared.Count; i++)
            {
                var v = shared[i];
                size += 280 + Math.Min(90, v.Title.Length) + v.Path.Length * 3 + (extra?.Invoke(v) ?? 0);
                if (size > 120000 && page.Count > 0) break;
                page.Add(v);
            }
            more = i < shared.Count;
            return page;
        }

        List<LanFilmItem> LibraryFor(LanPeerInfo peer, int off, out bool more)
        {
            // 🎞 jak serwer Jellyfin: z filmem idą jego informacje (opis skrócony, obsada, gatunek) i plakat przez serwer filmów
            MovieInfo Info(LibraryVideo v)
            {
                var mi = LookupMeta(Meta, v.Path); if (mi == null) return null;
                var ov = mi.Overview ?? ""; if (ov.Length > 700) ov = ov.Substring(0, 700) + "…";
                return new MovieInfo { Name = mi.Name, Original = mi.Original, Year = mi.Year, Overview = ov, Rating = mi.Rating, Age = mi.Age, Director = mi.Director, Genres = (mi.Genres ?? new List<string>()).Take(4).ToList(), People = (mi.People ?? new List<string>()).Take(12).ToList(), Poster = mi.Poster, Pl = PlTekst(v.Path) };
            }
            var ulub = SrvUlub();   // ❤ raz na stronę (było: odczyt ustawień dla każdego filmu)
            return LibraryPage(SharedForPeers(), off, out more, v => { var mi = Info(v); return mi == null ? 0 : 200 + (mi.Overview?.Length ?? 0) * 2 + string.Join(",", mi.People).Length * 2; }).Select(v =>
            {
                var mi = Info(v); string pu = null;
                if (mi?.Poster != null) { var pf = Path.Combine(PosterDir, mi.Poster); if (File.Exists(pf)) pu = ShareFilm(pf, peer); }
                if (mi != null) mi.Poster = null;   // nazwa pliku tutaj nic tamtemu komputerowi nie mówi
                return new LanFilmItem
                {
                    i = FilmId(v.Path), fv = ulub.Contains(FilmId(v.Path)), t = v.Title.Length > 90 ? v.Title.Substring(0, 90) : v.Title, l = v.Len, p = v.Done ? 0 : v.Pos, d = v.Done, w = v.Last,
                    n = NetworkPath(v.Path), f = PrefsOf(v), fn = Path.GetFileName(v.Path), m = mi, pu = pu,
                    u = File.Exists(v.Path) ? null : JellyfinStreamUrl(v.Path), sv = NaSerwerze(v),   // film z Jellyfin serwera - strumień wprost z Jellyfin
                };
            }).ToList();
        }

        // informacje o filmach z biblioteki innego komputera: do bazy informacji pod kluczem filmu (lokalny Jellyfin / ręczne wpisy mają pierwszeństwo),
        // plakat pobierany raz do folderu plakatów („peer-<id>.jpg”) z serwera filmów tamtego komputera
        void PeerInfo(List<LanFilmItem> items)
        {
            var nowe = items.Where(x => x.m != null).ToList(); if (nowe.Count == 0) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var x in nowe)
                {
                    var key = PeerFilmKey(x); var old = LookupMeta(Meta, key);
                    if (old != null && old.Id != null) continue;   // ten film zna lokalny Jellyfin
                    var pf = "peer-" + x.i + ".jpg"; x.m.Poster = File.Exists(Path.Combine(PosterDir, pf)) ? pf : old?.Poster;
                    Meta[MetaKey(key)] = x.m;   // ten sam klucz, którego szuka LookupMeta
                }
                _libRefresh?.Invoke();
            }));
            var doPobrania = nowe.Where(x => x.pu != null && !File.Exists(Path.Combine(PosterDir, "peer-" + x.i + ".jpg"))).ToList();
            if (doPobrania.Count == 0) return;
            _ = Task.Run(async () =>
            {
                using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                    foreach (var x in doPobrania)
                        try { var b = await http.GetByteArrayAsync(x.pu); Directory.CreateDirectory(PosterDir); File.WriteAllBytes(Path.Combine(PosterDir, "peer-" + x.i + ".jpg"), b); var xx = x; await Dispatcher.InvokeAsync(() => { if (Meta.TryGetValue(MetaKey(PeerFilmKey(xx)), out var mi) && mi.Id == null) mi.Poster = "peer-" + xx.i + ".jpg"; }); }
                        catch (Exception) { }
                await Dispatcher.InvokeAsync(() => _libRefresh?.Invoke());
            });
        }

        // klucz filmu z innego komputera do informacji z Jellyfin
        static string PeerFilmKey(LanFilmItem x) { return x.n ?? ("velivo:" + x.i + "\\" + (x.fn ?? x.i)); }

        // wspolna biblioteka innych komputerow bez powtorzen (ten sam plik na dwoch komputerach - raz), posortowana
        List<KeyValuePair<LanPeerInfo, LanFilmItem>> PeerQueue(string how)
        {
            return SortFilms(_peerFilms.GroupBy(p => (p.Value.fn ?? p.Value.t ?? p.Value.i).ToLowerInvariant()).Select(g => g.OrderByDescending(p => p.Value.w).First()), p => p.Value.t, p => LookupMeta(Meta, PeerFilmKey(p.Value)), how);
        }

        // wybrany film z biblioteki drugiego komputera: prosimy o strumien (klucz powstaje dopiero teraz, na ten jeden film)
        void WantRemoteFilm(LanPeerInfo peer, LanFilmItem item, bool together)
        {
            if (together && !PremiumOk(L.T("👥 Oglądaj razem"))) return;
            if (NetIdx(peer.Id) is int ni)   // 🌍 przez internet: film przez lokalnego pośrednika (szyfrowane połączenie z serwerem)
            {
                if (together) { ShowToast(L.T("Oglądanie razem działa tylko w sieci domowej."), null); return; }
                var url = NetProxyUrl(ni, "f/" + item.i); _remoteFilms[url] = new RemoteFilm { PeerId = peer.Id, Id = item.i, Title = item.t, Pos = item.p, Len = item.l, Prefs = item.f };
                PlayVideos(new[] { url }, 0); return;
            }
            if (!together && item.u != null && item.u.Contains("/Videos/")) { _remoteFilms[item.u] = new RemoteFilm { PeerId = peer.Id, Id = item.i, Title = item.t, Pos = item.p, Len = item.l, Prefs = item.f }; PlayVideos(new[] { item.u }, 0); return; }   // film z Jellyfin serwera - wprost z Jellyfin
            if (!together && item.n != null && File.Exists(item.n))   // NAS widoczny tutaj - wprost z dysku sieciowego, z ustawieniami filmu
            {
                _remoteFilms[item.n] = new RemoteFilm { PeerId = peer.Id, Id = item.i, Title = item.t, Pos = item.p, Len = item.l, Prefs = item.f };
                PlayVideos(new[] { item.n }, 0); return;
            }
            SendFilmMsg(peer, new LanFilmMsg { kind = "want", id = item.i, act = together ? "together" : "play" });
            ShowToast(L.T("🎬 Łączę z: ") + peer.Device + "…", null);
        }

        // ---------- odbior ----------

        readonly Dictionary<string, DateTime> _filmSeen = new Dictionary<string, DateTime>();
        void ReceiveLanFilm(LanStatePacket pkt, LanFilmMsg m)
        {
            if (m == null || m.to != _lanId) return;
            if (Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - pkt.ts) > 120000) return;   // stare / powtorzone polecenie
            var peer = PeerById(pkt.id);
            if (peer == null) return;
            // ten sam pakiet przychodzi kilka razy (rozgłoszenie + wprost do komputera) - raz; inaczej film startował od nowa i dymek „Film z:” 4 razy
            var once = pkt.id + "|" + pkt.ts + "|" + m.kind + "|" + m.req + "|" + m.act;
            lock (_filmSeen) { var now = DateTime.UtcNow; foreach (var o in _filmSeen.Where(x => now - x.Value > TimeSpan.FromMinutes(3)).Select(x => x.Key).ToList()) _filmSeen.Remove(o); if (_filmSeen.ContainsKey(once)) return; _filmSeen[once] = now; }
            switch (m.kind)
            {
                case "libreq":   // lista w tle - wylaczony NAS nie moze zawiesic okna
                    _ = Task.Run(() => { var u = Wariant.Serwer ? NetUserByName(m.usr) : null; var items = LibraryFor(peer, m.off, out var more).Where(x => u == null || x.n == null || UserWidzi(u, x.n)).Select(x => UserItem(u, x)).ToList(); var os = Wariant.Serwer ? NetUserNames() : null; Dispatcher.BeginInvoke(new Action(() => SendFilmMsg(peer, new LanFilmMsg { kind = "lib", req = m.req, items = items, more = more, osoby = os }))); });
                    break;
                case "lib":
                    if (m.req != null && _libMore.TryGetValue(m.req, out var mr)) mr.Item2[0] = m.more;
                    if (m.items != null) PeerInfo(m.items);
                    if (m.osoby != null) _peerOsoby[peer.Device] = m.osoby;   // 👥 „Kto ogląda?” w Kanapie   // opisy i plakaty filmów tamtego komputera - jak z Jellyfin
                    if (m.req != null && _libRequests.TryGetValue(m.req, out var tcs)) tcs.TrySetResult(m.items ?? new List<LanFilmItem>());
                    break;
                case "want":   // drugi komputer chce obejrzec film z tej biblioteki
                {
                    var v = LoadLibrary().FirstOrDefault(x => FilmId(x.Path) == m.id && (Wariant.Serwer ? SerwerUdostepnia(x) : IsShared(x)) && File.Exists(x.Path));   // serwer filmów - tylko filmy z jego folderów
                    if (v != null) PlayFilmOn(v, peer, m.act == "together");
                    break;
                }
                case "play":
                case "together":
                    if (!VlcInstalled) { ShowToast("🎬 " + peer.Device + L.T(" wysłał film – zainstaluj dodatek „odtwarzacz filmów”, aby go obejrzeć"), null); return; }
                    var key = m.unc != null && File.Exists(m.unc) ? m.unc : m.url;   // NAS widoczny tutaj - wprost z dysku sieciowego
                    if (key == null || !(key.StartsWith(@"\\") || key.StartsWith("http://"))) return;
                    _remoteFilms[key] = new RemoteFilm { PeerId = peer.Id, Id = m.id, Title = m.title, Sub = key.StartsWith("http") ? m.sub : null, Pos = m.pos, Len = m.len, Prefs = m.prefs };
                    if (m.kind == "together") _together = new TogetherSession { PeerId = peer.Id, Session = m.session };
                    StartAt(m.kind == "together" ? m.startAt : 0, () => PlayVideos(new[] { key }, 0));
                    if (m.kind == "play" && _skokPo.Id != null && _skokPo.Id == m.id) { SkokPo(_skokPo.Pos); _skokPo = default; }   // ▶ film przeniesiony na serwer - dalej od tego samego miejsca
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    ShowToast((m.kind == "together" ? L.T("👥 Oglądacie razem z: ") : L.T("📺 Film z: ")) + peer.Device + " – " + m.title, null);
                    break;
                case "ctl":
                    if (m.act == "join" && _together == null && _lastTogether != null && _lastTogether.Session == m.session && _lastTogether.PeerId == peer.Id) _together = _lastTogether;   // druga osoba wraca
                    if (_together == null || _together.Session != m.session || _together.PeerId != peer.Id) return;
                    if (m.act == "leave") { _lastTogether = _together; _together = null; ShowToast(L.T("👋 Przestał oglądać razem: ") + peer.Device, null); }   // dalej bez synchronizacji
                    if (m.act == "join") ShowToast(L.T("👥 Dołączył ponownie: ") + peer.Device, null);
                    _vlcRemoteCtl?.Invoke(m.act, m.pos);
                    break;
                case "srvdel":   // ➖ / 🗑 Kanapa na moim drugim komputerze: usuń film z biblioteki tego serwera („dysk” - także plik do Kosza, jak w Jellyfin)
                {
                    var v = LoadLibrary().FirstOrDefault(x => FilmId(x.Path) == m.id && (Wariant.Serwer ? SerwerUdostepnia(x) : IsShared(x)));
                    if (v != null) SerwerUsunTeraz(v.Path, m.act == "dysk");
                    break;
                }
                case "folders": case "upload": case "upst": case "upok":   // 🗄 film na serwer (FilmNaSerwer.cs)
                    FilmSerwerMsg(m, peer); break;
                case "fav":   // ❤ ulubiony z drugiego komputera - wspólna lista serwera (osoba - jej własna)
                    if (!(Wariant.Serwer && UserFav(NetUserByName(m.usr), m.id, m.fv))) SrvUlubSet(m.id, m.fv); break;
                case "prog":   // postep ogladania filmu z tej biblioteki na drugim komputerze
                {
                    if (Wariant.Serwer && UserProg(NetUserByName(m.usr), m.id, m.pos, m.len, m.done, m.act == "unwatch")) return;   // osoba - własny postęp
                    var l = LoadLibrary(); var v = l.Where(x => FilmId(x.Path) == m.id).OrderBy(x => IsShared(x) ? 0 : 1).FirstOrDefault();   // licznik wspolnej biblioteki
                    if (v == null) return;
                    ApplyPrefs(v, m.prefs);   // glosnosc, lektor, napisy ustawione na drugim komputerze
                    if (m.done) { v.Done = true; v.Pos = 0; v.Last = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); if (m.len > 0) v.Len = m.len; }
                    else RecordProgress(v, m.pos, m.len, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    SaveLibrary(l); _libRefresh?.Invoke();
                    break;
                }
            }
        }

        // postep filmu z innego komputera - zapisuje sie w jego bibliotece
        void SendRemoteProgress(RemoteFilm rf, long pos, long len, bool done)
        {
            var p = PeerById(rf.PeerId);
            if (p == null || rf.Id == null) return;
            SendFilmMsg(p, new LanFilmMsg { kind = "prog", id = rf.Id, pos = pos, len = len, done = done, prefs = PrefsOf(rf.Prefs) });
        }
    }
}
