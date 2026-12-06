using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Velivo
{
    // 🎮 Pilot: 📅 Program TV (siatka), przełączenie o godzinie, nagrywanie, archiwum, ⏰ plany i 🎲 „Co dziś obejrzeć”.
    // Telefon tylko pokazuje i wysyła polecenia - robi to komputer tymi samymi funkcjami co okno TV i Kanapa (SwitchAt, RecordProgramme, PlayArchive, losowanie).
    public partial class MainWindow
    {
        List<IptvChannel> _pilotEpgCh = new List<IptvChannel>(); string _pilotEpgKey;

        // wersja programu TV na komputerze: zmienia się, gdy komputer wczyta nowy program (wg własnego harmonogramu) albo zmienią się plany/nagrania - telefon odświeża swoją kopię tylko wtedy
        int PilotEpgVer()
        {
            int h = _iptvEpg == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_iptvEpg);
            foreach (var j in IptvSt.Jobs) h = h * 31 + (j.Id ?? "").GetHashCode();
            return h;
        }

        // wersja listy dla telefonu: TV = program TV + ulubione kanały, filmy = biblioteka + ulubione (zapis pliku na komputerze)
        int PilotLibVer(bool tv)
        {
            if (tv) return PilotEpgVer() * 31 + string.Join("|", IptvSt.Fav).GetHashCode();
            long t = 0; try { t = System.IO.File.GetLastWriteTimeUtc(LibraryFile).Ticks ^ (System.IO.File.Exists(PlaylistsFile) ? System.IO.File.GetLastWriteTimeUtc(PlaylistsFile).Ticks : 0); } catch (Exception) { }
            return t.GetHashCode();
        }

        List<Dictionary<string, object>> _pilotSink;   // odpowiedź przez TCP (cała lista naraz) zamiast pakietów UDP
        void PilotSend(string phoneId, Dictionary<string, object> o)
        {
            if (_pilotSink != null) { o["to"] = phoneId; _pilotSink.Add(o); return; }
            if (_lanTx == null || _lanEncryptionKey == null || !_pilotClients.TryGetValue(phoneId, out var c)) return;
            o["to"] = phoneId;
            var pkt = new LanStatePacket { t = "pilot-list", id = _lanId, device = _lanDeviceName, profile = SelectedProfileName, ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), hash = "" };
            EncryptLanBlob(pkt, JsonSerializer.SerializeToUtf8Bytes(o));
            var b = JsonSerializer.SerializeToUtf8Bytes(pkt);
            _lanTx.Send(b, b.Length, c.Ep);
        }

        static bool PilotCanArchive(IptvChannel ch, EpgItem p) =>
            ch.CatchupDays > 0 && !string.IsNullOrEmpty(ch.Catchup) && ch.Catchup != "disabled" && p.Start < DateTime.Now && p.Start >= DateTime.Now.AddDays(-ch.CatchupDays);

        IptvJob PilotJobFor(IptvChannel ch, EpgItem p) =>
            IptvSt.Jobs.FirstOrDefault(j => j.Url == ch.Url && !j.Film && LocalOf(j.Start) >= p.Start.AddMinutes(-Math.Max(1, IptvSt.RecBefore + 1)) && LocalOf(j.Start) < p.Stop);

        void PilotGuide(string phoneId, LanPilotCmd cmd)
        {
            if (cmd.op == "img") { PilotImg(phoneId, cmd.q ?? ""); return; }
            if (cmd.op == "epg")   // siatka: v = fav / tv, g = grupa, q = dzień (0 dziś, 1 jutro…), n = strona (po 12 kanałów - jeden pakiet UDP)
            {
                var all = KnownPlaylist()?.Channels ?? new List<IptvChannel>();
                if (_iptvEpg == null) { LoadIptvInBackground(() => { }); PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "epg", ["wait"] = true }); return; }   // program TV wczytuje się - telefon zapyta ponownie
                var groups = all.Select(c => c.Group ?? "").Where(g => g.Length > 0).Distinct().OrderBy(g => g, StringComparer.CurrentCultureIgnoreCase).ToList();
                string ekey = cmd.v + "|" + cmd.g + "|" + cmd.s;
                if (cmd.n < 1 || ekey != _pilotEpgKey)   // kolejne strony - lista kanałów już policzona
                {
                    _pilotEpgCh = cmd.v == "fav"
                        ? IptvSt.Fav.Select(u => all.FirstOrDefault(c => c.Url == u) ?? (_iptvPlaying.TryGetValue(u, out var c1) ? c1 : null)).Where(c => c != null).ToList()
                        : all.Where(c => string.IsNullOrEmpty(cmd.g) || c.Group == cmd.g).ToList();
                    _pilotEpgCh = _pilotEpgCh.Where(c => EpgFor(_iptvEpg, c)?.Count > 0).ToList();   // tylko kanały z programem
                    if (cmd.s == "name") _pilotEpgCh = _pilotEpgCh.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                    else if (cmd.s == "name-desc") _pilotEpgCh = _pilotEpgCh.OrderByDescending(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                    _pilotEpgKey = ekey;
                }
                int.TryParse(cmd.q ?? "0", out int day);
                var d0 = DateTime.Today.AddDays(day); var d1 = d0.AddDays(1);
                var from = day == 0 ? DateTime.Now.AddHours(-2) : d0;
                int page = Math.Max(0, (int)cmd.n), total = _pilotEpgCh.Count;
                var chans = new List<object[]>();
                for (int i = page * 12; i < Math.Min(total, page * 12 + 12); i++)
                {
                    var ch = _pilotEpgCh[i];
                    var progs = (EpgFor(_iptvEpg, ch) ?? new List<EpgItem>()).Where(p => p.Stop > from && p.Start < d1).Take(30).Select(p =>
                    {
                        var j = PilotJobFor(ch, p);
                        string flag = j == null ? "" : j.Kind == "rec" ? "rec" : "plan";
                        return new object[] { UnixMs(p.Start), UnixMs(p.Stop), p.Title ?? "", flag };
                    }).ToList();
                    chans.Add(new object[] { i, ch.Name ?? "", PilotLogoKey(ch), progs });
                }
                PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "epg", ["page"] = page, ["total"] = total, ["groups"] = groups, ["t0"] = UnixMs(from), ["t1"] = UnixMs(d1), ["now"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), ["chans"] = chans, ["epgv"] = PilotEpgVer() });
                return;
            }
            if (cmd.op == "epg-act")   // v = info / play / switch / rec / arch, n = kanał (z siatki), q = początek programu (ms)
            {
                int i = (int)cmd.n; long.TryParse(cmd.q ?? "", out long st);
                if (_iptvEpg == null) return;
                if (!string.IsNullOrEmpty(cmd.g) && (i < 0 || i >= _pilotEpgCh.Count || _pilotEpgCh[i].Name != cmd.g))   // telefon z zapisanej siatki - kanał po nazwie
                {
                    var all = KnownPlaylist()?.Channels ?? new List<IptvChannel>(); var hit = all.FirstOrDefault(c => c.Name == cmd.g);
                    if (hit != null) { _pilotEpgCh = all.Where(c => c.Group == hit.Group).ToList(); i = _pilotEpgCh.IndexOf(hit); _pilotEpgKey = null; }
                }
                if (i < 0 || i >= _pilotEpgCh.Count) return;
                var ch = _pilotEpgCh[i];
                var p = (EpgFor(_iptvEpg, ch) ?? new List<EpgItem>()).FirstOrDefault(x => UnixMs(x.Start) == st);
                if (cmd.v == "play")
                {
                    foreach (var x in _pilotEpgCh) _iptvPlaying[x.Url] = x;
                    if (_kanapa != null) _kanapa.Close();
                    PlayVideos(_pilotEpgCh.Select(x => x.Url).ToArray(), i);
                    return;
                }
                if (p == null) return;
                if (cmd.v == "info")
                {
                    var job = PilotJobFor(ch, p);
                    PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "epg-info", ["ch"] = i, ["start"] = st, ["stop"] = UnixMs(p.Stop), ["title"] = p.Title ?? "", ["chName"] = ch.Name ?? "",
                        ["desc"] = string.Join(" · ", new[] { p.Sub, p.Year, p.Cats.Count > 0 ? string.Join(", ", p.Cats.Take(3)) : null }.Where(x => !string.IsNullOrWhiteSpace(x))) + (string.IsNullOrWhiteSpace(p.Desc) ? "" : "\n" + (p.Desc.Length > 800 ? p.Desc.Substring(0, 800) + "…" : p.Desc)),
                        ["arch"] = PilotCanArchive(ch, p), ["job"] = job?.Kind ?? "", ["jobId"] = job?.Id ?? "" });
                    return;
                }
                if (cmd.v == "switch") SwitchAt(ch, p);
                else if (cmd.v == "rec") RecordProgramme(ch, p);
                else if (cmd.v == "arch" && PilotCanArchive(ch, p)) { if (_kanapa != null) _kanapa.Close(); PlayArchive(ch, p); }
                PilotPlans(phoneId);
                return;
            }
            if (cmd.op == "plan-del")   // ✕ usuń zaplanowane przełączenie / nagrywanie (trwające nagrywanie też się kończy - jak w oknie TV)
            {
                var j = IptvSt.Jobs.FirstOrDefault(x => x.Id == cmd.q);
                if (j != null) { IptvSt.Jobs.Remove(j); SaveIptv(IptvSt); _iptvJobsChanged?.Invoke(); IptvTick(); }
            }
            if (cmd.op == "plans" || cmd.op == "plan-del") { PilotPlans(phoneId); return; }
            if (cmd.op == "rand")   // 🎲 g = gatunek, q = "1" tylko nieobejrzane, s = długość (krotki / sredni / dlugi)
            {
                List<LibraryVideo> pool;
                try { var recD = TvRecDirs(); int bib = WybranaBib(); pool = LoadLibrary().Where(v => v.Peer == null && !string.IsNullOrEmpty(v.Path) && WBibliotece(v, bib, recD)).ToList(); } catch (Exception ex) { App.LogError(ex); pool = new List<LibraryVideo>(); }
                var genres = pool.SelectMany(v => MetaFor(v.Path)?.Genres ?? new List<string>()).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(g => g, StringComparer.CurrentCultureIgnoreCase).ToList();
                var rnd = new Random();
                var cand = pool.Where(v =>
                {
                    var m = MetaFor(v.Path);
                    if (cmd.q == "1" && (v.Done || SeenFraction(v) > 0.9)) return false;
                    if (!string.IsNullOrEmpty(cmd.g) && !(m?.Genres ?? new List<string>()).Contains(cmd.g, StringComparer.CurrentCultureIgnoreCase)) return false;
                    long min = v.Len / 60000;
                    if (cmd.s == "krotki" && (min <= 0 || min > 95)) return false;
                    if (cmd.s == "sredni" && (min <= 95 || min > 130)) return false;
                    if (cmd.s == "dlugi" && min <= 130) return false;
                    return true;
                }).GroupBy(v => { var m = MetaFor(v.Path); return !string.IsNullOrEmpty(m?.Id) ? "j:" + m.Id : "p:" + v.Path.ToLowerInvariant(); }).Select(g => g.First())
                  .OrderBy(_ => rnd.Next()).Take(3).ToList();
                _pilotFilms = cand;   // ▶ Oglądaj i ☆ działają tymi samymi poleceniami co lista filmów
                var favs = LoadPlaylists().Named.TryGetValue(PilotFavList, out var fl) ? new HashSet<string>(fl, StringComparer.OrdinalIgnoreCase) : new HashSet<string>();
                var items = cand.Select((v, i) =>
                {
                    var m = MetaFor(v.Path);
                    var sub = string.Join(" · ", new[] { m?.Year > 0 ? m.Year.ToString() : null, m?.Rating > 0 ? "★ " + m.Rating.ToString("0.0") : null,
                        v.Len > 0 ? (v.Len / 3600000 > 0 ? v.Len / 3600000 + " h " : "") + (v.Len / 60000 % 60) + " min" : null, m?.Genres?.Count > 0 ? string.Join(", ", m.Genres.Take(2)) : null }.Where(x => x != null));
                    var ov = m?.Overview ?? ""; if (ov.Length > 400) ov = ov.Substring(0, 400) + "…";
                    return new object[] { i, ShownTitle(v, m), sub, favs.Contains(v.Path), PilotPosterKey(m) is var pk && pk.Length > 0 ? pk : PilotPoster(m), m?.Id ?? "", m?.Year ?? 0, ResumeAt(v.Pos, v.Len), ov };
                }).ToList();
                if (_jfConfCache == null) try { _jfConfCache = LoadJellyfinConf(); } catch (Exception) { }
                PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "rand", ["genres"] = genres, ["items"] = items, ["pool"] = pool.Count,
                    ["keys"] = JfServers(_jfConfCache).Select(c => new[] { PilotJfBase(c), c.Key }).ToList() });
            }
        }

        // 🖼 obrazki dla Pilota z dysku komputera (logo kanałów i plakaty są już pobrane) - telefon niczego nie pobiera z internetu
        internal static string PilotLogoKey(IptvChannel ch) => string.IsNullOrWhiteSpace(ch?.Logo) ? "" : "pc:L:" + ch.Logo;
        internal static string PilotPosterKey(MovieInfo m) => m?.Poster != null && System.IO.File.Exists(System.IO.Path.Combine(PosterDir, m.Poster)) ? "pc:P:" + m.Poster : "";
        static byte[] PilotJpeg(string file, int h)
        {
            try
            {
                var b = new BitmapImage();
                using (var fs = System.IO.File.OpenRead(file)) { b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = h; b.StreamSource = fs; b.EndInit(); }
                b.Freeze();
                var enc = new JpegBitmapEncoder { QualityLevel = 80 }; enc.Frames.Add(BitmapFrame.Create(b));
                using (var ms = new System.IO.MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
            }
            catch (Exception) { return null; }
        }
        async void PilotImg(string phoneId, string key) { try { PilotSend(phoneId, await PilotImgBuild(key)); } catch (Exception ex) { App.LogError(ex); } }
        async Task<Dictionary<string, object>> PilotImgBuild(string key)
        {
            string file = null; int h = 96;
            if (key.StartsWith("L:"))
            {
                var url = key.Substring(2);
                if (!url.Contains("://")) file = url;
                else { await GetLogo(url); file = LogoFile(url); }   // pobiera tylko, gdy komputer jeszcze nie ma
            }
            else if (key.StartsWith("P:")) { var n = System.IO.Path.GetFileName(key.Substring(2)); file = System.IO.Path.Combine(PosterDir, n); h = 300; }
            byte[] jpg = null;
            if (file != null && System.IO.File.Exists(file))
            {
                jpg = await Task.Run(() => PilotJpeg(file, h));
                if (_pilotSink == null && jpg != null && jpg.Length > 45000) jpg = await Task.Run(() => PilotJpeg(file, h * 2 / 3));   // UDP: jeden pakiet
            }
            return new Dictionary<string, object> { ["kind"] = "img", ["key"] = "pc:" + key, ["b"] = jpg == null ? "" : Convert.ToBase64String(jpg) };
        }

        // 🔌 Pilot przez TCP (port 41916): telefon pyta jednym połączeniem, komputer oddaje całą listę naraz (wszystkie strony), skompresowaną i zaszyfrowaną kluczem grupy.
        // Duże pakiety UDP (30–50 KB) w Wi-Fi rozpadają się na dziesiątki kawałków – zgubienie jednego = cała strona przepada (stąd zacinanie i przerwy).
        const int PilotTcpPort = 41916;
        System.Net.Sockets.TcpListener _pilotTcp;
        void EnsurePilotTcp()
        {
            if (_pilotTcp != null || !Edycja.Premium) return;   // 💎 Pilot - Premium
            try
            {
                var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Any, PilotTcpPort); l.Start(); _pilotTcp = l;
                _ = Task.Run(async () => { while (true) { System.Net.Sockets.TcpClient c; try { c = await l.AcceptTcpClientAsync(); } catch (Exception) { return; } _ = Task.Run(() => PilotTcpServe(c)); } });
            }
            catch (System.Net.Sockets.SocketException) { }   // port 41916 ma inny program Velivo na tym komputerze (Odtwarzacz) - on obsłuży listy
            catch (Exception ex) { App.LogError(ex); }
        }
        static async Task<byte[]> PilotReadExact(System.IO.Stream s, int n)
        {
            var b = new byte[n]; int o = 0;
            while (o < n) { int r = await s.ReadAsync(b, o, n - o); if (r <= 0) return null; o += r; }
            return b;
        }
        static readonly byte[] PilotTcpAd = System.Text.Encoding.ASCII.GetBytes("velivo-pilot-tcp");
        async Task PilotTcpServe(System.Net.Sockets.TcpClient c)
        {
            using (c)
            {
                try
                {
                    c.NoDelay = true; c.ReceiveTimeout = 10000; c.SendTimeout = 30000;
                    var ns = c.GetStream();
                    var lb = await PilotReadExact(ns, 4); if (lb == null) return;
                    int len = (lb[0] << 24) | (lb[1] << 16) | (lb[2] << 8) | lb[3];
                    if (len <= 0 || len > 65536) return;
                    var body = await PilotReadExact(ns, len); if (body == null) return;
                    var pkt = JsonSerializer.Deserialize<LanStatePacket>(body);
                    if (pkt == null || pkt.t != "pilot" || _lanEncryptionKey == null) return;
                    var cmd = DecryptLanBlob<LanPilotCmd>(pkt);   // tylko sparowany telefon (klucz grupy)
                    if (cmd == null || cmd.to != _lanId) return;
                    cmd.op = cmd.op ?? "";
                    var replies = new List<Dictionary<string, object>>();
                    if (cmd.op == "pc-icon") replies.Add(new Dictionary<string, object> { ["kind"] = "pc-icon", ["v"] = cmd.v ?? "", ["png"] = PcAppIcon(cmd.v ?? "") ?? "" });   // 🖼 ikona ulubionej aplikacji
                    else if (cmd.op == "pc-apps") replies.Add(new Dictionary<string, object> { ["kind"] = "pc-apps", ["items"] = PcApps().Select(x => new[] { x.Name, x.Path }).ToList() });   // ⭐ aplikacje z menu Start - do ulubionych kafelków w telefonie
                    else if (cmd.op != "img" && cmd.op != "list" && cmd.op != "bib" && cmd.op != "info" && !cmd.op.StartsWith("play-") && !cmd.op.StartsWith("fav-") && cmd.op != "epg" && cmd.op != "epg-act" && cmd.op != "plans" && cmd.op != "plan-del" && cmd.op != "rand")
                    {
                        var cep = c.Client.RemoteEndPoint as System.Net.IPEndPoint;
                        await Dispatcher.InvokeAsync(() => { var ep0 = _pilotClients.TryGetValue(pkt.id, out var known) ? known.Item1 : cep == null ? null : new System.Net.IPEndPoint(cep.Address, LanPort); if (ep0 != null) ReceivePilot(pkt, cmd, ep0); });   // sterowanie (pauza, głośność…) - ta sama obsługa co UDP
                    }
                    else if (cmd.op == "img") replies.Add(await Dispatcher.Invoke(() => { _pilotSink = replies; try { return PilotImgBuild(cmd.q ?? ""); } finally { _pilotSink = null; } }));
                    else await Dispatcher.InvokeAsync(() =>
                    {
                        _pilotSink = replies;
                        try
                        {
                            var ep = c.Client.RemoteEndPoint as System.Net.IPEndPoint;
                            if (!_pilotClients.ContainsKey(pkt.id) && ep != null) _pilotClients[pkt.id] = (new System.Net.IPEndPoint(ep.Address, LanPort), DateTime.UtcNow);
                            bool paged = cmd.op == "list" || cmd.op == "epg"; int size = cmd.op == "list" ? 100 : 12;
                            for (int guard = 0; guard < 2000; guard++)   // wszystkie strony od razu
                            {
                                int before = replies.Count;
                                if (cmd.op == "list" || cmd.op == "bib" || cmd.op == "play-tv" || cmd.op == "play-film" || cmd.op == "fav-tv" || cmd.op == "fav-film" || cmd.op == "info") PilotLists(pkt.id, cmd);
                                else PilotGuide(pkt.id, cmd);
                                if (!paged || replies.Count == before) break;
                                var last = replies[replies.Count - 1];
                                if (!last.TryGetValue("total", out var t) || !(t is int total) || ((int)cmd.n + 1) * size >= total) break;
                                cmd.n = cmd.n + 1;
                            }
                        }
                        finally { _pilotSink = null; }
                    });
                    var json = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["r"] = replies });
                    byte[] zip;
                    using (var ms = new System.IO.MemoryStream()) { using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Fastest, true)) gz.Write(json, 0, json.Length); zip = ms.ToArray(); }
                    var nonce = System.Security.Cryptography.RandomNumberGenerator.GetBytes(12); var tag = new byte[16]; var cipher = new byte[zip.Length];
                    using (var g = new System.Security.Cryptography.AesGcm(_lanEncryptionKey, 16)) g.Encrypt(nonce, zip, cipher, tag, PilotTcpAd);
                    int n = 28 + cipher.Length;
                    var outb = new byte[4 + n]; outb[0] = (byte)(n >> 24); outb[1] = (byte)(n >> 16); outb[2] = (byte)(n >> 8); outb[3] = (byte)n;
                    Buffer.BlockCopy(nonce, 0, outb, 4, 12); Buffer.BlockCopy(tag, 0, outb, 16, 16); Buffer.BlockCopy(cipher, 0, outb, 32, cipher.Length);
                    await ns.WriteAsync(outb, 0, outb.Length);
                }
                catch (Exception) { }
            }
        }

        // ⏰ plany: przełączenia i nagrania (te same co w oknie TV)
        void PilotPlans(string phoneId)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var items = IptvSt.Jobs.Where(j => j.Kind == "rec" || j.Kind == "switch").OrderBy(j => j.Start)
                .Select(j => new object[] { j.Id, j.Kind, j.Channel ?? "", j.Title ?? "", j.Start, j.Stop, j.Kind == "rec" && _recording.ContainsKey(j.Id) }).ToList();
            PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "plans", ["items"] = items, ["now"] = now, ["epgv"] = PilotEpgVer(), ["libtv"] = PilotLibVer(true), ["libfilm"] = PilotLibVer(false) });
        }
    }
}
