using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Windows.Threading;

namespace Velivo
{
    // 🎮 Velivo Pilot: telefon (sparowany przez synchronizację LAN – ten sam klucz, ta sama ochrona) steruje odtwarzaczem tego komputera.
    // Telefon wysyła „pilot” (polecenie albo „ping”), komputer odpowiada „pilot-st” (stan odtwarzacza) – wprost na adres telefonu,
    // zaszyfrowane kluczem grupy; dopóki telefon ma otwarty Pilot (ping co kilka sekund), stan idzie co sekundę i od razu po każdej zmianie.
    public partial class MainWindow
    {
        internal sealed class LanPilotCmd { public string to { get; set; } public string op { get; set; } public string v { get; set; } public double n { get; set; } public string q { get; set; } public string g { get; set; } public string s { get; set; } }

        Func<object> _vlcPilotState;                    // stan odtwarzacza (null = odtwarzacz zamknięty) – ustawia VlcPlayer
        Action<string, string, double> _vlcPilotCmd;    // polecenie dla odtwarzacza – ustawia VlcPlayer
        readonly Dictionary<string, (IPEndPoint Ep, DateTime Seen)> _pilotClients = new Dictionary<string, (IPEndPoint, DateTime)>();
        DispatcherTimer _pilotTimer;

        void ReceivePilot(LanStatePacket pkt, LanPilotCmd cmd, IPEndPoint remote)
        {
            if (cmd == null || remote == null || (cmd.to != _lanId && cmd.to != "*")) return;
            _pilotClients[pkt.id] = (remote, DateTime.UtcNow);   // odpowiedź na ten sam adres i port, z którego telefon wysłał
            EnsurePilotTcp();   // listy przez TCP (port 41916)
            if (cmd.to == _lanId && (cmd.op == "list" || cmd.op == "bib" || cmd.op == "play-tv" || cmd.op == "play-film" || cmd.op == "fav-tv" || cmd.op == "fav-film" || cmd.op == "info"))   // 📺🎬 listy i włączanie z telefonu (odtwarzacz nie musi być otwarty)
            {
                try { PilotLists(pkt.id, cmd); } catch (Exception ex) { App.LogError(ex); }
            }
            else if (cmd.to == _lanId && (cmd.op == "epg" || cmd.op == "epg-act" || cmd.op == "plans" || cmd.op == "plan-del" || cmd.op == "rand" || cmd.op == "img"))   // 📅 program TV, plany, nagrywanie, 🎲 losowanie
            {
                try { PilotGuide(pkt.id, cmd); } catch (Exception ex) { App.LogError(ex); }
            }
            else if (cmd.op == "media")   // 🎬 telefon otworzył Jellyfin - adres i klucz z tego komputera, sam (sparowany telefon)
            {
                LanPeerInfo p; try { _lanPeers.TryGetValue(pkt.id, out p); } catch (Exception) { p = null; }
                if (p != null) SendMediaConfToPhone(p, true);
                return;
            }
            else if (cmd.to == _lanId && (cmd.op ?? "").StartsWith("pc-"))   // 🖱 sterowanie komputerem (mysz, pisanie, głośność, wyłącz…) - odtwarzacz nie musi być otwarty
            {
                try { PilotPc(cmd, pkt.id); } catch (Exception ex) { App.LogError(ex); }
            }
            else if (cmd.op != "ping" && cmd.to == _lanId)   // polecenie tylko do jednego, wybranego komputera
            {
                try { _vlcPilotCmd?.Invoke(cmd.op ?? "", cmd.v, cmd.n); } catch (Exception ex) { App.LogError(ex); }
                var t1 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                t1.Tick += (s, e) => { t1.Stop(); SendPilotState(pkt.id); };
                t1.Start();
            }
            SendPilotState(pkt.id);
            if (_pilotTimer == null)
            {
                _pilotTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _pilotTimer.Tick += (s, e) =>
                {
                    foreach (var k in _pilotClients.Where(c => DateTime.UtcNow - c.Value.Seen > TimeSpan.FromSeconds(30)).Select(c => c.Key).ToList()) _pilotClients.Remove(k);   // pilot zamknięty
                    if (_pilotClients.Count == 0) { _pilotTimer.Stop(); _pilotTimer = null; return; }
                    foreach (var k in _pilotClients.Keys.ToList()) SendPilotState(k);
                };
                _pilotTimer.Start();
            }
        }

        // filmy jak w Kanapie: wybrana biblioteka, każdy film raz (Pilot i polecenia Velivo Asystenta)
        List<LibraryVideo> PilotBiblioteka()
        {
            var recD = TvRecDirs(); int bib = WybranaBib();
            return LoadLibrary().Where(v => !string.IsNullOrEmpty(v.Path) && WBibliotece(v, bib, recD))
                .GroupBy(v => { var m = MetaFor(v.Path); return !string.IsNullOrEmpty(m?.Id) ? "j:" + m.Id : "t:" + ShownTitle(v, m).ToLowerInvariant() + "|" + (m?.Year ?? 0); })
                .Select(g => g.OrderByDescending(v => v.Last).ThenBy(v => v.Peer != null).First()).ToList();
        }

        // listy dla Pilota: te same dane co Kanapa (kanały ze znanej listy TV, biblioteka bez powtórek), po 100 pozycji (jeden pakiet UDP)
        const string PilotFavList = "⭐ Ulubione";
        List<IptvChannel> _pilotTv = new List<IptvChannel>();
        List<LibraryVideo> _pilotFilms = new List<LibraryVideo>();
        string _pilotFilmsKey; List<string> _pilotFilmGroups = new List<string>();
        string _pilotResume;   // „wznow” / „poczatek” wybrane na telefonie dla najbliższego filmu

        void PilotLists(string phoneId, LanPilotCmd cmd)
        {
            if (cmd.op == "bib") { if (cmd.n >= 1 && cmd.n <= 4) { SetPref("biblioteka-wybor", ((int)cmd.n).ToString()); _pilotFilmsKey = null; _kanapaLib?.Invoke(); } return; }   // 📚 wybór biblioteki z telefonu - ten sam co w Kanapie
            string q = (cmd.q ?? "").Trim();
            if (_jfConfCache == null) try { _jfConfCache = LoadJellyfinConf(); } catch (Exception) { }   // plakaty i klucz Jellyfin
            // telefon mógł wybrać z listy zapisanej u siebie (bez pytania komputera) - numer na liście komputera może nie pasować: szukamy po nazwie
            bool tvOp = cmd.op == "play-tv" || cmd.op == "fav-tv" || (cmd.op == "info" && cmd.v == "tv"), filmOp = cmd.op == "play-film" || cmd.op == "fav-film" || (cmd.op == "info" && cmd.v == "film");
            string want = cmd.op == "info" ? null : cmd.v;
            if (tvOp && want != null && ((int)cmd.n < 0 || (int)cmd.n >= _pilotTv.Count || _pilotTv[(int)cmd.n].Name != want))
            {
                var all = KnownPlaylist()?.Channels ?? new List<IptvChannel>();
                var hit = all.FirstOrDefault(c => c.Name == want);
                if (hit != null) { _pilotTv = all.Where(c => c.Group == hit.Group).ToList(); cmd.n = _pilotTv.IndexOf(hit); }
            }
            if (filmOp && want != null && ((int)cmd.n < 0 || (int)cmd.n >= _pilotFilms.Count || ShownTitle(_pilotFilms[(int)cmd.n], MetaFor(_pilotFilms[(int)cmd.n].Path)) != want))
            {
                var hit = LoadLibrary().FirstOrDefault(v => !string.IsNullOrEmpty(v.Path) && ShownTitle(v, MetaFor(v.Path)) == want);
                if (hit != null) { _pilotFilms = new List<LibraryVideo> { hit }; cmd.n = 0; _pilotFilmsKey = null; }
            }
            if ((cmd.op == "play-tv" || cmd.op == "play-film") && !VlcInstalled)   // ten program nie ma odtwarzacza filmów (Klawiatura, Przeglądarka bez VLC) - telefon dostaje powód zamiast ciszy
            {
                PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "info", ["title"] = "🎬 " + _lanDeviceName, ["text"] = Wariant.Nazwa + L.T(" na tym komputerze nie ma odtwarzacza filmów. Zainstaluj Velivo Odtwarzacz albo pełne Velivo (albo odtwarzacz filmów w instalatorze Przeglądarki) i spróbuj ponownie.") });
                return;
            }
            if (cmd.op == "play-tv")
            {
                int i = (int)cmd.n;
                if (i < 0 || i >= _pilotTv.Count || _pilotTv[i].Name != cmd.v) return;
                foreach (var x in _pilotTv) _iptvPlaying[x.Url] = x;
                if (_kanapa != null) _kanapa.Close();
                PlayVideos(_pilotTv.Select(x => x.Url).ToArray(), i);   // poprzedni / następny = kanały tej samej listy
                return;
            }
            if (cmd.op == "info")   // ℹ opis: film (Jellyfin) albo co teraz i co dalej na kanale (program TV)
            {
                int i = (int)cmd.n; string head = "", text = "";
                IptvChannel ich = cmd.v == "tv" && i >= 0 && i < _pilotTv.Count ? _pilotTv[i] : null;
                LibraryVideo ivid = cmd.v == "film" && i >= 0 && i < _pilotFilms.Count ? _pilotFilms[i] : null;
                if (cmd.v == "now" && _playIndex >= 0 && _playIndex < _playlist.Count)   // przytrzymanie tytułu na ekranie pilota: to, co teraz gra
                {
                    var cur = _playlist[_playIndex];
                    if (_iptvPlaying.TryGetValue(cur, out var c0)) ich = c0;
                    else ivid = FindEntry(LoadLibrary(), cur, null) ?? new LibraryVideo { Path = cur, Title = System.IO.Path.GetFileNameWithoutExtension(cur) };
                }
                if (ich != null)
                {
                    var ch = ich; head = ch.Name;
                    try
                    {
                        var epg = _iptvEpg == null ? null : EpgFor(_iptvEpg, ch);
                        var now = epg == null ? null : EpgAt(epg, DateTime.Now);
                        var next = now == null || epg == null ? null : EpgAt(epg, now.Stop.AddSeconds(30));
                        text = now == null ? L.T("Brak programu TV dla tego kanału.") :
                            L.T("Teraz") + " " + now.Start.ToString("HH:mm") + "–" + now.Stop.ToString("HH:mm") + ": " + now.Title + (string.IsNullOrWhiteSpace(now.Desc) ? "" : "\n\n" + now.Desc) +
                            (next != null ? "\n\n" + L.T("Potem") + " " + next.Start.ToString("HH:mm") + ": " + next.Title : "");
                    }
                    catch (Exception) { }
                }
                else if (ivid != null)
                {
                    var v = ivid; var m = MetaFor(v.Path); head = ShownTitle(v, m);
                    var parts = new List<string>();
                    if (m?.Year > 0) parts.Add(m.Year.ToString());
                    if (m?.Rating > 0) parts.Add("★ " + m.Rating.ToString("0.0"));
                    if (m?.Genres?.Count > 0) parts.Add(string.Join(", ", m.Genres.Take(3)));
                    if (v.Len > 0) parts.Add((int)(v.Len / 60000) + L.T(" min"));
                    if (!string.IsNullOrEmpty(m?.Age)) parts.Add(m.Age);
                    var ov = m?.Overview ?? ""; if (ov.Length > 1500) ov = ov.Substring(0, 1500) + "…";
                    text = string.Join(" · ", parts) + "\n\n" + (string.IsNullOrWhiteSpace(ov) ? L.T("Brak opisu – uzupełnij dane filmu w bibliotece (Jellyfin).") : ov);
                }
                PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = "info", ["title"] = head, ["text"] = text });
                return;
            }
            if (cmd.op == "fav-tv")   // ⭐ ulubione kanały - te same co w odtwarzaczu i Kanapie
            {
                int i = (int)cmd.n;
                if (i < 0 || i >= _pilotTv.Count || _pilotTv[i].Name != cmd.v) return;
                var u = _pilotTv[i].Url; if (!IptvSt.Fav.Remove(u)) IptvSt.Fav.Add(u); SaveIptv(IptvSt);
                return;
            }
            if (cmd.op == "fav-film")   // ⭐ ulubione filmy - lista „⭐ Ulubione” jak w odtwarzaczu
            {
                int i = (int)cmd.n;
                if (i < 0 || i >= _pilotFilms.Count || ShownTitle(_pilotFilms[i], MetaFor(_pilotFilms[i].Path)) != cmd.v) return;
                var p = LoadPlaylists(); if (!p.Named.TryGetValue(PilotFavList, out var l)) p.Named[PilotFavList] = l = new List<string>();
                var path = _pilotFilms[i].Path; if (l.RemoveAll(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)) == 0) l.Add(path);
                SavePlaylists(p);
                return;
            }
            if (cmd.op == "play-film")
            {
                int i = (int)cmd.n;
                if (i < 0 || i >= _pilotFilms.Count || ShownTitle(_pilotFilms[i], MetaFor(_pilotFilms[i].Path)) != cmd.v) return;
                if (_kanapa != null) _kanapa.Close();
                _pilotResume = cmd.s == "wznow" || cmd.s == "poczatek" ? cmd.s : null;   // wybór z telefonu - komputer nie pyta
                PlayVideos(new[] { _pilotFilms[i].Path }, 0);
                return;
            }
            int page = Math.Max(0, (int)cmd.n);
            var items = new List<object[]>(); var groups = new List<string>(); int total;
            if (cmd.v == "tv" || cmd.v == "fav")
            {
                var all = KnownPlaylist()?.Channels ?? new List<IptvChannel>();
                if (_iptvEpg == null) LoadIptvInBackground(() => { });   // „co teraz leci” przy następnym odświeżeniu listy
                if (cmd.v == "fav") _pilotTv = IptvSt.Fav.Select(u => _iptvPlaying.TryGetValue(u, out var c1) ? c1 : all.FirstOrDefault(c => c.Url == u)).Where(c => c != null).ToList();
                else
                {
                    groups = all.Select(c => c.Group ?? "").Where(g => g.Length > 0).Distinct().OrderBy(g => g, StringComparer.CurrentCultureIgnoreCase).ToList();
                    _pilotTv = all.Where(c => (string.IsNullOrEmpty(cmd.g) || c.Group == cmd.g) && (q.Length == 0 || (c.Name ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
                }
                if (cmd.s == "name") _pilotTv = _pilotTv.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                else if (cmd.s == "name-desc") _pilotTv = _pilotTv.OrderByDescending(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                total = _pilotTv.Count;
                for (int i = page * 100; i < Math.Min(total, page * 100 + 100); i++)
                {
                    var ch = _pilotTv[i]; string now = null;
                    try { now = _iptvEpg == null ? null : EpgAt(EpgFor(_iptvEpg, ch), DateTime.Now)?.Title; } catch (Exception) { }
                    items.Add(new object[] { i, ch.Name ?? "", now ?? ch.Group ?? "", IptvSt.Fav.Contains(ch.Url), PilotLogoKey(ch) });   // logo kanału (adres z listy TV)
                }
            }
            else
            {
                var favs = new HashSet<string>(LoadPlaylists().Named.TryGetValue(PilotFavList, out var fl0) ? fl0 : new List<string>(), StringComparer.OrdinalIgnoreCase);
                string fkey = cmd.v + "|" + cmd.g + "|" + q + "|" + cmd.s + "|" + WybranaBib();
                if (page > 0 && fkey == _pilotFilmsKey) { groups = _pilotFilmGroups; total = _pilotFilms.Count; }   // kolejne strony - lista już policzona (komputer nie liczy całej biblioteki dla każdej strony)
                else
                {
                    var lib = PilotBiblioteka();
                    groups = lib.SelectMany(v => MetaFor(v.Path)?.Genres ?? new List<string>()).Distinct().OrderBy(g => g, StringComparer.CurrentCultureIgnoreCase).ToList();
                    IEnumerable<LibraryVideo> sel = lib;
                    if (cmd.v == "cont") sel = lib.Where(v => v.Pos > 0 && !v.Done && v.Last > 0).OrderByDescending(v => v.Last);
                    else
                    {
                        if (cmd.v == "ffav") sel = sel.Where(v => favs.Contains(v.Path));
                        if (!string.IsNullOrEmpty(cmd.g)) sel = sel.Where(v => MetaFor(v.Path)?.Genres?.Contains(cmd.g) == true);
                        if (q.Length > 0) sel = sel.Where(v => ShownTitle(v, MetaFor(v.Path)).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
                        Func<LibraryVideo, string> t = v => ShownTitle(v, MetaFor(v.Path));
                        sel = cmd.s == "new" ? sel.OrderByDescending(v => v.Added) : cmd.s == "year" ? sel.OrderByDescending(v => MetaFor(v.Path)?.Year ?? 0)
                            : cmd.s == "rating" ? sel.OrderByDescending(v => MetaFor(v.Path)?.Rating ?? 0) : cmd.s == "last" ? sel.OrderByDescending(v => v.Last)
                            : cmd.s == "name-desc" ? sel.OrderByDescending(t, StringComparer.CurrentCultureIgnoreCase) : sel.OrderBy(t, StringComparer.CurrentCultureIgnoreCase);   // sortowanie jak w Kanapie
                    }
                    _pilotFilms = sel.ToList(); total = _pilotFilms.Count; _pilotFilmsKey = fkey; _pilotFilmGroups = groups;
                }
                for (int i = page * 100; i < Math.Min(total, page * 100 + 100); i++)
                {
                    var v = _pilotFilms[i]; var m = MetaFor(v.Path);
                    var sub = string.Join(" · ", new[] { m?.Year > 0 ? m.Year.ToString() : null, m?.Rating > 0 ? "★ " + m.Rating.ToString("0.0") : null,
                        v.Done ? "✓" : v.Len > v.Pos && v.Pos > 0 ? "▶ " + (int)((v.Len - v.Pos) / 60000) + " min" : null }.Where(x => x != null));
                    items.Add(new object[] { i, ShownTitle(v, m), sub, favs.Contains(v.Path), PilotPosterKey(m) is var pk && pk.Length > 0 ? pk : PilotPoster(m), m?.Id ?? "", m?.Year ?? 0, ResumeAt(v.Pos, v.Len) });   // [7] miejsce przerwania - telefon pyta: wznów / od początku   // plakat z Jellyfin, id i rok - telefon bierze plakat i opis z własnej biblioteki
                }
            }
            PilotSend(phoneId, new Dictionary<string, object> { ["kind"] = cmd.v, ["page"] = page, ["total"] = total, ["groups"] = groups, ["items"] = items, ["libv"] = cmd.v == "tv" || cmd.v == "fav" ? PilotLibVer(true) : PilotLibVer(false), ["bibs"] = BibNazwy().Skip(1).ToList(), ["bib"] = WybranaBib(), ["keys"] = JfServers(_jfConfCache).Select(c => new[] { PilotJfBase(c), c.Key }).ToList() });
        }

        static string PilotJfBase(JellyfinConf c) => (string.IsNullOrEmpty(c.Lan) ? c.Url : c.Lan).TrimEnd('/');   // w domu adres domowy (router nie zawraca ruchu)
        string PilotPoster(MovieInfo m)
        {
            if (string.IsNullOrEmpty(m?.Id)) return "";
            var c = JfServers(_jfConfCache).FirstOrDefault(x => JfSame(x.Url, m.Srv)) ?? JfServers(_jfConfCache).FirstOrDefault();
            return c == null ? "" : PilotJfBase(c) + "/Items/" + m.Id + "/Images/Primary?maxHeight=300&quality=80";
        }

        // czysty tytuł dla pilota: kanał albo film (bez napisów okna), pamiętany dla bieżącego pliku
        string _pilotNameFor; (string Kind, string Name) _pilotName;
        (string Kind, string Name) PilotNowName()
        {
            try
            {
                if (_playIndex < 0 || _playIndex >= _playlist.Count) return ("", "");
                var cur = _playlist[_playIndex];
                if (_iptvPlaying.TryGetValue(cur, out var ch)) return ("tv", ch.Name ?? "");
                if (_pilotNameFor != cur)
                {
                    var v = FindEntry(LoadLibrary(), cur, null) ?? new LibraryVideo { Path = cur, Title = System.IO.Path.GetFileNameWithoutExtension(cur) };
                    _pilotName = ("film", ShownTitle(v, MetaFor(v.Path))); _pilotNameFor = cur;
                }
                return _pilotName;
            }
            catch (Exception) { return ("", ""); }
        }

        string PilotNowOnTv()
        {
            try
            {
                if (_playIndex < 0 || _playIndex >= _playlist.Count || !_iptvPlaying.TryGetValue(_playlist[_playIndex], out var ch) || _iptvEpg == null) return "";
                var p = EpgAt(EpgFor(_iptvEpg, ch), DateTime.Now);
                return p == null ? "" : p.Start.ToString("HH:mm") + "–" + p.Stop.ToString("HH:mm") + "  " + p.Title;
            }
            catch (Exception) { return ""; }
        }

        // 🌍 adresy moich serwerów w domu (nazwa:port) - telefon zapamiętuje je w domu i przez nie steruje spoza domu
        static List<string> _pilotDom; static DateTime _pilotDomAt;
        List<string> PilotSerwery()
        {
            if (_pilotDom != null && DateTime.UtcNow - _pilotDomAt < TimeSpan.FromMinutes(1)) return _pilotDom;
            var l = new List<string>(); int port = VelivoWspolne.SerwerPort(); var host = VelivoWspolne.Get("Dom") ?? VelivoWspolne.Get("IpDomu");
            if (port > 0 && !string.IsNullOrEmpty(host)) l.Add(host + ":" + port);
            l.AddRange(_komContacts.Where(c => c.Dom && !string.IsNullOrEmpty(c.Relay)).Select(c => c.Relay));
            _pilotDomAt = DateTime.UtcNow; return _pilotDom = l.Distinct().Take(6).ToList();
        }

        void SendPilotState(string phoneId)
        {
            if (_lanTx == null || _lanEncryptionKey == null || !_pilotClients.TryGetValue(phoneId, out var c)) return;
            object st = null;
            try { st = _vlcPilotState?.Invoke(); } catch (Exception) { }
            var pv = PcVolume();
            var payload = new Dictionary<string, object> { ["to"] = phoneId, ["st"] = st, ["pcv"] = pv.Vol, ["pcm"] = pv.Mute, ["dom"] = PilotSerwery() };   // 🔊 głośność główna komputera dla zakładki Komputer
            var pkt = new LanStatePacket { t = "pilot-st", id = _lanId, device = _lanDeviceName, profile = SelectedProfileName, ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), hash = "" };
            try
            {
                EncryptLanBlob(pkt, JsonSerializer.SerializeToUtf8Bytes(payload));
                var bytes = JsonSerializer.SerializeToUtf8Bytes(pkt);
                _lanTx.Send(bytes, bytes.Length, c.Ep);
            }
            catch (Exception) { }
        }
    }
}
